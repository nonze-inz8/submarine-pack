using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Akula941;

public enum SubAIState
{
	Patrol,
	TorpedoAttack,
	SurfaceStrike,
	Evade,
	Loiter
}

public class FactionSubDirector : MonoBehaviour
{
	private Mission lastMission;
	private readonly HashSet<FactionHQ> spawnedFactions = new HashSet<FactionHQ>();
	private readonly Dictionary<FactionHQ, int> retryCounts = new Dictionary<FactionHQ, int>();
	private readonly List<(FactionHQ hq, Vector3 pos)> spawnedThisMatch = new List<(FactionHQ, Vector3)>();
	private float missionReadyAt;
	private float nextCheck;

	private void Update()
	{
		var nm = NetworkManagerNuclearOption.i;
		if (nm == null || !nm.Server.Active)
		{
			return;
		}

		Mission cur = null;
		try
		{
			cur = MissionManager.CurrentMission;
		}
		catch
		{
		}

		if (cur != lastMission)
		{
			lastMission = cur;
			spawnedFactions.Clear();
			retryCounts.Clear();
			spawnedThisMatch.Clear();
			missionReadyAt = Time.time + 12f;
			nextCheck = missionReadyAt;
			return;
		}

		if (cur == null || Time.time < missionReadyAt || Time.time < nextCheck)
		{
			return;
		}
		nextCheck = Time.time + 5f;

		if (Builder.Definitions.Count == 0 || !Plugin.AISubmarinesEnabled.Value || Plugin.AISubmarinesPerFaction.Value <= 0)
		{
			return;
		}

		var hqs = FactionRegistry.GetAllHQs();
		if (hqs == null || hqs.Count == 0)
		{
			return;
		}

		int fIdx = 0;
		foreach (FactionHQ hq in hqs)
		{
			int curIdx = fIdx++;
			if (hq == null || spawnedFactions.Contains(hq))
			{
				continue;
			}

			List<(Airbase ab, Vector3 pos, float yaw)> spawns = FindCoastalSpawns(hq);
			if (spawns.Count == 0)
			{
				int tries = retryCounts.TryGetValue(hq, out int t) ? t + 1 : 1;
				retryCounts[hq] = tries;
				if (tries >= 10)
				{
					spawnedFactions.Add(hq);
					Plugin.Log.LogInfo($"[SubAI] No deep coastal water found for faction {hq.faction?.factionName ?? curIdx.ToString()} — skipping AI subs for this match.");
				}
				continue;
			}

			// Mark immediately so strictly 2 AI subs spawn ONCE per match per faction — zero respawns!
			spawnedFactions.Add(hq);
			Vector3 enemyCenter = ComputeEnemyCenter(hq);
			spawns.Sort((a, b) => Vector3.Distance(a.pos, enemyCenter).CompareTo(Vector3.Distance(b.pos, enemyCenter)));
			SpawnPairForFaction(hq, curIdx, spawns, enemyCenter);
		}
	}

	private static Vector3 ComputeEnemyCenter(FactionHQ ownHQ)
	{
		Vector3 sum = Vector3.zero;
		int count = 0;
		try
		{
			foreach (Airbase ab in Object.FindObjectsByType<Airbase>(FindObjectsSortMode.None))
			{
				if (ab != null && ab.CurrentHQ != null && ab.CurrentHQ != ownHQ)
				{
					sum += ab.transform.position;
					count++;
				}
			}
			if (count == 0)
			{
				var allHQs = FactionRegistry.GetAllHQs();
				if (allHQs != null)
				{
					foreach (FactionHQ other in allHQs)
					{
						if (other == null || other == ownHQ || other.factionUnits == null) continue;
						for (int i = 0; i < other.factionUnits.Count; i++)
						{
							if (other.factionUnits[i].TryGetUnit(out Unit u) && u != null && !u.disabled)
							{
								sum += u.transform.position;
								count++;
							}
						}
					}
				}
			}
		}
		catch
		{
		}
		return count > 0 ? (sum / count) : Vector3.zero;
	}

	private static List<(Airbase ab, Vector3 pos, float yaw)> FindCoastalSpawns(FactionHQ hq)
	{
		var results = new List<(Airbase, Vector3, float)>();
		var seen = new HashSet<Airbase>();
		try
		{
			var bases = R.Get<System.Collections.IEnumerable>(hq, "airbasesUnsorted")
				?? R.Get<System.Collections.IEnumerable>(hq, "airbasesSorted");
			if (bases != null)
			{
				foreach (object obj in bases)
				{
					if (obj is Airbase ab && ab != null && seen.Add(ab) && Spawn.FindWaterForAirbase(ab, out Vector3 p, out float y))
					{
						results.Add((ab, p, y));
					}
				}
			}
			foreach (Airbase ab in Object.FindObjectsByType<Airbase>(FindObjectsSortMode.None))
			{
				if (ab != null && ab.CurrentHQ == hq && seen.Add(ab) && Spawn.FindWaterForAirbase(ab, out Vector3 p, out float y))
				{
					results.Add((ab, p, y));
				}
			}
		}
		catch
		{
		}
		return results;
	}

	private static float ProbeDepthStatic(Vector3 worldXZ)
	{
		float bed = WaterNav.SampleSeabedY(worldXZ);
		return float.IsNegativeInfinity(bed) ? 200f : (Datum.LocalSeaY - bed);
	}

	private static float PickOpenWaterYaw(Vector3 pos, float baseYaw)
	{
		float[] offsets = { 0f, 45f, -45f, 90f, -90f, 180f };
		float bestYaw = baseYaw;
		float bestDepth = -1f;
		for (int i = 0; i < offsets.Length; i++)
		{
			float y = baseYaw + offsets[i];
			Vector3 dir = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
			float d = Mathf.Min(ProbeDepthStatic(pos + dir * 450f), ProbeDepthStatic(pos + dir * 900f));
			if (d > bestDepth)
			{
				bestDepth = d;
				bestYaw = y;
			}
		}
		return bestYaw;
	}

	private float ScoreSpawnCandidate(FactionHQ ownHQ, Vector3 pos, Vector3 enemyCenter, List<Vector3> chosenSoFar)
	{
		float distEnemy = Vector3.Distance(pos, enemyCenter);
		// Prefer tactical frontline range (12–35 km from enemy center) rather than right on top of enemy or far edge
		float score = 0f;
		if (distEnemy >= 12000f && distEnemy <= 35000f)
		{
			score += 100f - Mathf.Abs(distEnemy - 22000f) * 0.002f;
		}
		else if (distEnemy < 12000f)
		{
			score -= (12000f - distEnemy) * 0.015f;
		}
		else
		{
			score -= (distEnemy - 35000f) * 0.003f;
		}

		// Strongly keep away from already-spawned enemy submarines (>= 12 km separation)
		for (int i = 0; i < spawnedThisMatch.Count; i++)
		{
			if (spawnedThisMatch[i].hq != ownHQ)
			{
				float d = Vector3.Distance(pos, spawnedThisMatch[i].pos);
				if (d < 12000f)
				{
					score -= 1000f + (12000f - d) * 0.08f;
				}
			}
		}

		// Keep away from enemy airbases (>= 8 km)
		foreach (Airbase ab in Object.FindObjectsByType<Airbase>(FindObjectsSortMode.None))
		{
			if (ab != null && ab.CurrentHQ != null && ab.CurrentHQ != ownHQ)
			{
				float d = Vector3.Distance(pos, ab.transform.position);
				if (d < 8000f)
				{
					score -= 600f + (8000f - d) * 0.05f;
				}
			}
		}

		// Prefer distinct locations for the faction's two submarines (>= 2 km apart)
		for (int i = 0; i < chosenSoFar.Count; i++)
		{
			float d = Vector3.Distance(pos, chosenSoFar[i]);
			if (d < 2000f)
			{
				score -= 400f;
			}
			else
			{
				score += Mathf.Min(d * 0.001f, 25f);
			}
		}
		return score;
	}

	private void SpawnPairForFaction(FactionHQ hq, int factionIndex, List<(Airbase ab, Vector3 pos, float yaw)> spawns, Vector3 enemyCenter)
	{
		string fName = (hq.faction != null && !string.IsNullOrEmpty(hq.faction.factionName))
			? hq.faction.factionName.ToUpperInvariant()
			: "";

		bool isPala = fName.Contains("PALA") || fName.Contains("PRIMEVA") || (string.IsNullOrEmpty(fName) && factionIndex == 0);
		int desiredCount = Mathf.Clamp(Plugin.AISubmarinesPerFaction.Value, 0, 6);
		if (desiredCount <= 0) return;
		string[] pool = isPala
			? new[] { "LVT_Borei", "LVT_Leviathan", "LVT_Belgorod" }
			: new[] { "LVT_Ohio", "LVT_Columbia" };
		string[] keys = new string[desiredCount];
		for (int k = 0; k < desiredCount; k++) keys[k] = pool[k % pool.Length];

		var usedBaseIndices = new HashSet<int>();
		var chosenPositions = new List<Vector3>();

		for (int i = 0; i < keys.Length; i++)
		{
			AircraftDefinition def = Builder.Definitions.FirstOrDefault(d => d != null && d.jsonKey == keys[i]);
			if (def == null || def.unitPrefab == null)
			{
				continue;
			}

			int bestIdx = -1;
			float bestScore = float.NegativeInfinity;
			for (int s = 0; s < spawns.Count; s++)
			{
				if (usedBaseIndices.Contains(s)) continue;
				float sc = ScoreSpawnCandidate(hq, spawns[s].pos, enemyCenter, chosenPositions);
				if (sc > bestScore)
				{
					bestScore = sc;
					bestIdx = s;
				}
			}

			Vector3 pos;
			float yaw;
			string baseLabel;
			if (bestIdx >= 0)
			{
				usedBaseIndices.Add(bestIdx);
				pos = spawns[bestIdx].pos;
				yaw = spawns[bestIdx].yaw;
				baseLabel = spawns[bestIdx].ab != null ? spawns[bestIdx].ab.name : ("base" + bestIdx);
			}
			else
			{
				Vector3 p0 = chosenPositions.Count > 0 ? chosenPositions[0] : spawns[0].pos;
				Vector3 toEnemy = enemyCenter - p0;
				toEnemy.y = 0f;
				Vector3 dir = (toEnemy.sqrMagnitude > 100f) ? toEnemy.normalized : (Quaternion.Euler(0f, spawns[0].yaw, 0f) * Vector3.forward);
				Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
				Vector3 candidate = p0 + right * 2400f - dir * 600f;
				if (Spawn.FindWaterNear(candidate, out Vector3 altPos, out float altYaw)
					&& Vector3.Distance(altPos, p0) > 900f)
				{
					pos = altPos;
					yaw = altYaw;
				}
				else
				{
					pos = p0 + right * 1800f;
					yaw = spawns[0].yaw;
				}
				baseLabel = (spawns[0].ab != null ? spawns[0].ab.name : "base0") + "+offset";
			}

			chosenPositions.Add(pos);
			spawnedThisMatch.Add((hq, pos));
			yaw = PickOpenWaterYaw(pos, yaw);

			SubController scPrefab = def.unitPrefab.GetComponent<SubController>();
			float deck = scPrefab ? scPrefab.deckY : 7.5f;
			pos.y = Datum.LocalSeaY + SubController.SurfaceFreeboard - deck;

			Loadout loadout = BuildConventionalLoadout(def);
			string callsign = $"{(isPala ? "PALA" : "BDF")}-SUB-{i + 1}";

			try
			{
				Spawner sp = NetworkSceneSingleton<Spawner>.i;
				if (sp == null)
				{
					return;
				}
				Aircraft ac = sp.SpawnAircraft(
					null,
					def.unitPrefab,
					loadout,
					1f,
					default(LiveryKey),
					pos.ToGlobalPosition(),
					Quaternion.Euler(0f, yaw, 0f),
					Vector3.zero,
					null,
					hq,
					callsign,
					1f,
					0.5f);

				if (ac != null)
				{
					SubAIController ai = ac.gameObject.GetComponent<SubAIController>();
					if (ai == null)
					{
						ai = ac.gameObject.AddComponent<SubAIController>();
					}
					SubController sc = ac.GetComponent<SubController>();
					if (sc != null)
					{
						sc.ai = ai;
						ai.Bind(sc, hq, pos.ToGlobalPosition());
					}
					Plugin.Log.LogInfo($"[SubAI] Spawned {callsign} ({def.jsonKey}) for {hq.faction?.factionName ?? "?"} near {baseLabel} at {pos} yaw {yaw:F0}");
				}
			}
			catch (Exception ex)
			{
				Plugin.Warn($"[SubAI] Spawn failed for {callsign}: {ex.Message}");
			}
		}
	}

	private static readonly string[] BannedAiWeapons =
	{
		"Bulava", "Bulava_U", "Sineva", "Trident_D5", "Trident_LE", "Trident_III", "Bark", "M51", "Sturgeon",
		"Orion_U", "Orion_S", "Ladoga_U", "Ladoga_S", "Poseidon", "Burevestnik", "Zircon", "Zircon_M"
	};

	private static Loadout BuildConventionalLoadout(AircraftDefinition def)
	{
		Loadout loadout = new Loadout();
		try
		{
			Aircraft ac = def.unitPrefab.GetComponent<Aircraft>();
			if (ac == null || ac.weaponManager == null || ac.weaponManager.hardpointSets == null)
			{
				return loadout;
			}
			string mode = Plugin.AISubmarineLoadout != null ? Plugin.AISubmarineLoadout.Value : "Standard";
			if (mode == "Random")
			{
				string[] modes = { "Standard", "CruiseHeavy", "AntiShip", "TorpedoOnly", "BallisticConventional" };
				mode = modes[Random.Range(0, modes.Length)];
			}
			var hps = ac.weaponManager.hardpointSets;
			int vlsIdx = 0;
			int tubeIdx = 0;

			for (int i = 0; i < hps.Length; i++)
			{
				var opts = hps[i].weaponOptions;
				if (opts == null || opts.Count == 0)
				{
					loadout.mounts.Add(Loadout.Mount.Empty);
					continue;
				}

				bool isTube = hps[i].name != null && hps[i].name.IndexOf("Torpedo", StringComparison.OrdinalIgnoreCase) >= 0;
				WeaponMount pick = null;

				if (isTube)
				{
					string[] pref = mode switch
					{
						"AntiShip" => (tubeIdx == 0)
							? new[] { "Kit", "Calibr_PL", "Fizik_3", "Mk48_8", "Fizik", "Mk48" }
							: new[] { "Calibr_PL", "Kit", "Shkval_2", "Spearfish", "Fizik_3", "Mk48_8" },
						"TorpedoOnly" => (tubeIdx == 0)
							? new[] { "Fizik_3", "Mk48_8", "Kit", "Fizik", "Mk48", "Spearfish" }
							: new[] { "Shkval_2", "Sea_Lance", "Zapad", "Captor_SL", "RE1", "Mk54" },
						_ => (tubeIdx == 0)
							? new[] { "Fizik_3", "Mk48_8", "Fizik", "Mk48", "Spearfish", "RE1", "Mk54" }
							: new[] { "Calibr_PL", "Sea_Lance", "Zapad", "RE1", "Mk54", "Fizik", "Mk48" }
					};
					pick = PickByPreference(opts, pref);
					tubeIdx++;
				}
				else if (mode == "TorpedoOnly")
				{
					loadout.mounts.Add(Loadout.Mount.Empty);
					vlsIdx++;
					continue;
				}
				else
				{
					string[] pref = mode switch
					{
						"CruiseHeavy" => new[] { "Tomahawk_V", "Kalibr", "Tomahawk", "Kalibr_NK", "LRASM_SL" },
						"AntiShip" => new[] { "LRASM_SL", "Oniks", "Harpoon", "Kalibr_NK", "Tomahawk_V" },
						"BallisticConventional" => new[] { "Compact", "Kalibr_NK", "Tomahawk_V", "Oniks", "Kalibr" },
						_ => (vlsIdx == 0)
							? new[] { "Kalibr_NK", "Kalibr", "Tomahawk_V", "Tomahawk" }
							: (vlsIdx == 1)
								? new[] { "LRASM_SL", "Oniks", "Harpoon", "Kalibr_NK", "Tomahawk_V" }
								: new[] { "Tomahawk_V", "Tomahawk", "Compact", "Kalibr_NK", "Kalibr", "Oniks" }
					};
					pick = PickByPreference(opts, pref);
					vlsIdx++;
				}

				if (pick == null)
				{
					pick = opts.FirstOrDefault(o => o != null && o.info != null && !o.info.nuclear && !IsBanned(o)) ?? opts[0];
				}
				loadout.mounts.Add(pick != null ? new Loadout.Mount(pick) : Loadout.Mount.Empty);
			}
			loadout.DebugCopyRuntimeToInspector();
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("[SubAI] BuildConventionalLoadout: " + ex.Message);
		}
		return loadout;
	}

	private static bool IsBanned(WeaponMount wm)
	{
		if (wm == null) return true;
		string n = wm.name ?? "";
		string sn = (wm.info != null && wm.info.shortName != null) ? wm.info.shortName : "";
		for (int i = 0; i < BannedAiWeapons.Length; i++)
		{
			string b = BannedAiWeapons[i];
			if (n.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0
				|| sn.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}
		}
		return false;
	}

	private static WeaponMount PickByPreference(List<WeaponMount> opts, string[] prefs)
	{
		for (int p = 0; p < prefs.Length; p++)
		{
			string token = prefs[p];
			for (int i = 0; i < opts.Count; i++)
			{
				WeaponMount wm = opts[i];
				if (wm == null || wm.info == null || wm.info.nuclear || IsBanned(wm))
				{
					continue;
				}
				if ((wm.name != null && wm.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
					|| (wm.info.shortName != null && wm.info.shortName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0))
				{
					return wm;
				}
			}
		}
		return null;
	}
}

public class SubAIController : MonoBehaviour
{
	public SubAIState State { get; private set; } = SubAIState.Patrol;
	public float DesiredThrottle { get; private set; } = 0.45f;
	public float DesiredSteer { get; private set; }
	public float DesiredDepth { get; private set; } = 50f;
	public bool WantSubmerged { get; private set; } = true;

	private SubController sub;
	private FactionHQ hq;
	private GlobalPosition homeGPos;
	private GlobalPosition waypointGPos;
	private bool hasWaypoint;

	private PathfindingAgent pathfinder;
	private Transform keel;
	private readonly Dictionary<PersistentID, float> targetCooldowns = new Dictionary<PersistentID, float>();

	private float nextThink;
	private float waypointRefreshAt;
	private float nextStrikeAt;
	private float nextTorpAt;
	private float nextCmAt;
	private float evadeUntil;
	private float evadeHeading;
	private float strikeAbortAt;
	private int salvoFired;
	private Unit currentTarget;

	private static MethodInfo fireMi;

	public void Bind(SubController sc, FactionHQ factionHQ, GlobalPosition home)
	{
		sub = sc;
		hq = factionHQ;
		homeGPos = home;
		// Stabilize briefly on the surface for 2 seconds before diving
		WantSubmerged = false;
		DesiredDepth = Random.Range(42f, 62f);
		DesiredThrottle = 0.25f;
		nextStrikeAt = Time.time + Random.Range(35f, 65f);
		nextTorpAt = Time.time + 8f;
		nextThink = Time.time + 2.0f;

		// Create keel transform and native PathfindingAgent (same sea-lane system as ShipAI!)
		try
		{
			if (keel == null)
			{
				GameObject kgo = new GameObject("LV_SubKeel");
				kgo.transform.SetParent(transform, false);
				kgo.transform.localPosition = new Vector3(0f, sub.keelY, 0f);
				keel = kgo.transform;
			}
			if (sub.aircraft != null)
			{
				pathfinder = new PathfindingAgent(sub.aircraft);
			}
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("[SubAI] PathfindingAgent init: " + ex.Message);
		}

		// Prevent vanilla aircraft Pilot AI from fighting the submarine or ejecting
		try
		{
			if (sub.aircraft != null && sub.aircraft.pilots != null)
			{
				for (int i = 0; i < sub.aircraft.pilots.Length; i++)
				{
					Pilot p = sub.aircraft.pilots[i];
					if (p != null)
					{
						R.Set(p, "currentState", null);
						p.enabled = false;
					}
				}
			}
		}
		catch
		{
		}
	}

	private void Start()
	{
		if (sub == null)
		{
			sub = GetComponent<SubController>();
			if (sub != null)
			{
				sub.ai = this;
				if (hq == null && sub.aircraft != null)
				{
					hq = sub.aircraft.NetworkHQ;
				}
			}
		}
	}

	private void Update()
	{
		if (sub == null || sub.Preview || sub.aircraft == null || sub.aircraft.disabled)
		{
			DesiredThrottle = 0f;
			DesiredSteer = 0f;
			return;
		}
		var nm = NetworkManagerNuclearOption.i;
		if (nm != null && !nm.Server.Active)
		{
			return;
		}

		if (Time.time >= nextThink)
		{
			nextThink = Time.time + 0.5f;
			Think();
		}

		UpdateSteeringAndDepthSafety();
	}

	private void Think()
	{
		if (hq == null)
		{
			hq = sub.aircraft.NetworkHQ;
			if (hq == null) return;
		}

		Vector3 myPos = transform.position;
		float now = Time.time;

		bool hasTorpAmmo = HasAmmo(wantTube: true);
		bool hasVlsAmmo = HasAmmo(wantTube: false);

		// Scan immediate threats
		Unit incomingThreat = FindNearestIncomingThreat(myPos, 2200f);
		bool hullBreached = sub.damage != null && (sub.damage.BreachCount > 0 || sub.damage.floodLevel > 0.12f);
		bool detectedNearShip = sub.acoustics != null && sub.acoustics.IsSonarDetected && FindNearestEnemyShipOrSub(myPos, 3800f, out _) != null;

		if (incomingThreat != null || hullBreached || (detectedNearShip && State != SubAIState.TorpedoAttack))
		{
			if (State != SubAIState.Evade)
			{
				State = SubAIState.Evade;
				evadeUntil = now + 22f;
				float awayYaw = (incomingThreat != null)
					? Mathf.Atan2(myPos.x - incomingThreat.transform.position.x, myPos.z - incomingThreat.transform.position.z) * Mathf.Rad2Deg
					: (transform.eulerAngles.y + (Random.value > 0.5f ? 90f : -90f));
				evadeHeading = awayYaw + Random.Range(-25f, 25f);
			}
			WantSubmerged = true;
			DesiredDepth = 85f;
			DesiredThrottle = 0.72f;

			if (incomingThreat != null && now >= nextCmAt && sub.defense != null)
			{
				nextCmAt = now + 12f;
				DefenseMode dm = (Random.value > 0.45f) ? DefenseMode.AcousticDecoy : DefenseMode.AntiTorpedo;
				if (!sub.defense.LaunchAI(dm, incomingThreat))
				{
					sub.defense.LaunchAI(dm == DefenseMode.AcousticDecoy ? DefenseMode.AntiTorpedo : DefenseMode.AcousticDecoy, incomingThreat);
				}
			}
			return;
		}

		if (State == SubAIState.Evade)
		{
			if (now < evadeUntil)
			{
				WantSubmerged = true;
				DesiredDepth = 78f;
				DesiredThrottle = 0.65f;
				return;
			}
			State = SubAIState.Patrol;
		}

		if (!hasTorpAmmo && !hasVlsAmmo)
		{
			State = SubAIState.Loiter;
			WantSubmerged = true;
			DesiredDepth = 60f;
			DesiredThrottle = 0.35f;
			EnsurePatrolWaypoint(myPos);
			return;
		}

		// Handle active SurfaceStrike salvo
		if (State == SubAIState.SurfaceStrike)
		{
			float nearestEnemyDist;
			Unit danger = FindNearestEnemyShipOrSub(myPos, 5500f, out nearestEnemyDist);
			if (danger != null || now > strikeAbortAt || !hasVlsAmmo || salvoFired >= 3)
			{
				// Dive immediately after launching salvo (or if enemy gets too close)
				State = SubAIState.Evade;
				evadeUntil = now + 22f;
				evadeHeading = transform.eulerAngles.y + (Random.value > 0.5f ? 95f : -95f);
				nextStrikeAt = now + Random.Range(50f, 80f);
				salvoFired = 0;
				WantSubmerged = true;
				DesiredDepth = 78f;
				DesiredThrottle = 0.75f;
				return;
			}

			WantSubmerged = false;
			DesiredThrottle = 0.25f;
			if (sub.FullySurfaced && now >= nextTorpAt)
			{
				Unit vlsTgt = (currentTarget != null && !currentTarget.disabled && Vector3.Distance(myPos, currentTarget.transform.position) <= 28000f)
					? currentTarget
					: FindBestMissileTarget(myPos, 8000f, 28000f);
				if (vlsTgt != null && TryFireStation(wantTube: false, vlsTgt))
				{
					salvoFired++;
					nextTorpAt = now + 2.8f;
				}
				else
				{
					// Nothing valid in smart range right now -> dive back down
					strikeAbortAt = now;
				}
			}
			return;
		}

		// Check TorpedoAttack opportunity (submerged ship/sub engagement 1.5 - 9.5 km with clear water line)
		if (hasTorpAmmo)
		{
			Unit torpTgt = FindNearestEnemyShipOrSub(myPos, 9500f, out float torpDist);
			if (torpTgt != null && torpDist >= 1500f && HasClearTorpedoWater(myPos, torpTgt.transform.position))
			{
				State = SubAIState.TorpedoAttack;
				currentTarget = torpTgt;
				WantSubmerged = true;
				DesiredDepth = 45f;
				DesiredThrottle = 0.55f;

				Vector3 toTgt = torpTgt.transform.position - myPos;
				toTgt.y = 0f;
				float brg = Mathf.Atan2(toTgt.x, toTgt.z) * Mathf.Rad2Deg;
				float off = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, brg));
				if (off < 28f && now >= nextTorpAt)
				{
					if (TryFireStation(wantTube: true, torpTgt))
					{
						nextTorpAt = now + 5.5f;
						salvoFired++;
						if (salvoFired >= 2)
						{
							salvoFired = 0;
							State = SubAIState.Evade;
							evadeUntil = now + 24f;
							evadeHeading = transform.eulerAngles.y + (Random.value > 0.5f ? 80f : -80f);
						}
					}
				}
				return;
			}
		}

		// Check SurfaceStrike opportunity (smart tactical range 8 - 28 km only; otherwise stay submerged & close in!)
		if (hasVlsAmmo && now >= nextStrikeAt)
		{
			Unit danger = FindNearestEnemyShipOrSub(myPos, 6500f, out _);
			if (danger == null)
			{
				Unit vlsTgt = FindBestMissileTarget(myPos, 8000f, 28000f);
				if (vlsTgt != null)
				{
					State = SubAIState.SurfaceStrike;
					currentTarget = vlsTgt;
					salvoFired = 0;
					strikeAbortAt = now + 45f;
					nextTorpAt = now + 1f;
					WantSubmerged = false;
					DesiredThrottle = 0.25f;
					return;
				}
			}
		}

		// Default: Patrol quietly under water
		State = SubAIState.Patrol;
		WantSubmerged = true;
		DesiredDepth = 52f;
		DesiredThrottle = 0.48f;
		EnsurePatrolWaypoint(myPos);
	}

	private void SetSeaLaneDestination(GlobalPosition destGPos)
	{
		waypointGPos = destGPos;
		hasWaypoint = true;
		waypointRefreshAt = Time.time + Random.Range(75f, 110f);
		try
		{
			var seaLanes = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.seaLanes : null;
			if (pathfinder != null && seaLanes != null)
			{
				pathfinder.Pathfind(seaLanes, destGPos, keel);
			}
		}
		catch
		{
		}
	}

	private void EnsurePatrolWaypoint(Vector3 myPos)
	{
		float now = Time.time;
		if (hasWaypoint && now < waypointRefreshAt)
		{
			Vector3 wp = waypointGPos.ToLocalPosition();
			wp.y = myPos.y;
			if (Vector3.Distance(myPos, wp) > 3000f)
			{
				return;
			}
		}

		// Pick meaningful frontline naval destinations (enemy ships or enemy coastal airbases)
		Vector3 goal = Vector3.zero;
		bool foundGoal = false;
		Unit enemyShip = FindBestMissileTarget(myPos, 10000f, 95000f);
		if (enemyShip != null)
		{
			Vector3 dir = enemyShip.transform.position - myPos;
			dir.y = 0f;
			if (dir.sqrMagnitude > 100f)
			{
				float standoff = Mathf.Clamp(dir.magnitude * 0.55f, 8000f, 24000f);
				goal = myPos + dir.normalized * standoff;
				foundGoal = true;
			}
		}
		if (!foundGoal)
		{
			try
			{
				foreach (Airbase ab in Object.FindObjectsByType<Airbase>(FindObjectsSortMode.None))
				{
					if (ab != null && ab.CurrentHQ != null && ab.CurrentHQ != hq
						&& Spawn.FindWaterForAirbase(ab, out Vector3 enemyWater, out _))
					{
						Vector3 dir = enemyWater - myPos;
						dir.y = 0f;
						if (dir.magnitude > 12000f)
						{
							goal = enemyWater - dir.normalized * 12000f;
							foundGoal = true;
							break;
						}
					}
				}
			}
			catch
			{
			}
		}
		if (!foundGoal)
		{
			float ang = Random.Range(0f, 360f);
			goal = homeGPos.ToLocalPosition() + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * Random.Range(8000f, 18000f);
		}

		if (Spawn.FindWaterNear(goal, out Vector3 safeWp, out _))
		{
			SetSeaLaneDestination(safeWp.ToGlobalPosition());
		}
		else
		{
			SetSeaLaneDestination(goal.ToGlobalPosition());
		}
	}

	private void UpdateSteeringAndDepthSafety()
	{
		Vector3 myPos = transform.position;
		float desiredHdg = transform.eulerAngles.y;
		Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;

		if (State == SubAIState.Evade)
		{
			desiredHdg = evadeHeading;
		}
		else if (State == SubAIState.TorpedoAttack && currentTarget != null && !currentTarget.disabled)
		{
			Vector3 to = currentTarget.transform.position - myPos;
			if (to.sqrMagnitude > 1f)
			{
				desiredHdg = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
			}
		}
		else if (hasWaypoint)
		{
			Vector3 steerDir = waypointGPos.ToLocalPosition() - myPos;
			try
			{
				if (pathfinder != null)
				{
					SteeringInfo? sp = pathfinder.GetShipSteerpoint(myPos.ToGlobalPosition(), fwd, Mathf.Max(8f, sub.Speed), false, keel);
					if (sp.HasValue && sp.Value.steerVector.sqrMagnitude > 0.01f)
					{
						steerDir = sp.Value.steerVector;
					}
				}
			}
			catch
			{
			}
			if (steerDir.sqrMagnitude > 1f || (steerDir.x * steerDir.x + steerDir.z * steerDir.z) > 0.001f)
			{
				desiredHdg = Mathf.Atan2(steerDir.x, steerDir.z) * Mathf.Rad2Deg;
			}
		}

		float yawErr = Mathf.DeltaAngle(transform.eulerAngles.y, desiredHdg);
		float steer = Mathf.Clamp(yawErr / 30f, -1f, 1f);

		// Multi-range bridge-safe grounding / coast avoidance (350 m, 800 m, 1400 m ahead)
		float seaY = Datum.LocalSeaY;
		float curWaterDepth = ProbeWaterDepth(myPos, seaY);
		if (WantSubmerged && curWaterDepth > 18f)
		{
			DesiredDepth = Mathf.Clamp(Mathf.Min(DesiredDepth, curWaterDepth - 14f), 18f, 220f);
		}
		else if (curWaterDepth < 20f)
		{
			DesiredDepth = 18f;
			// Escape toward the deepest compass direction
			float bestEscYaw = transform.eulerAngles.y;
			float bestEscD = -1f;
			for (int i = 0; i < 8; i++)
			{
				float a = i * 45f;
				Vector3 dVec = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
				float d = ProbeWaterDepth(myPos + dVec * 500f, seaY);
				if (d > bestEscD)
				{
					bestEscD = d;
					bestEscYaw = a;
				}
			}
			float escErr = Mathf.DeltaAngle(transform.eulerAngles.y, bestEscYaw);
			DesiredSteer = escErr >= 0f ? 1f : -1f;
			DesiredThrottle = 0.25f;
			return;
		}

		float d350 = ProbeWaterDepth(myPos + fwd * 350f, seaY);
		float d800 = ProbeWaterDepth(myPos + fwd * 800f, seaY);
		float d1400 = ProbeWaterDepth(myPos + fwd * 1400f, seaY);
		float minAhead = Mathf.Min(d350, Mathf.Min(d800, d1400));

		if (minAhead < 34f)
		{
			float[] scanAngles = { 25f, -25f, 55f, -55f, 90f, -90f, 130f, -130f, 180f };
			float bestAngle = 90f;
			float bestScore = -1f;
			for (int i = 0; i < scanAngles.Length; i++)
			{
				Vector3 dir = Quaternion.Euler(0f, scanAngles[i], 0f) * fwd;
				float score = Mathf.Min(ProbeWaterDepth(myPos + dir * 450f, seaY), ProbeWaterDepth(myPos + dir * 1100f, seaY));
				if (score > bestScore)
				{
					bestScore = score;
					bestAngle = scanAngles[i];
				}
			}
			steer = bestAngle >= 0f ? 1f : -1f;
			if (d350 < 22f)
			{
				DesiredThrottle = Mathf.Min(DesiredThrottle, 0.15f);
			}
		}

		DesiredSteer = steer;
	}

	private float ProbeWaterDepth(Vector3 worldXZ, float seaY)
	{
		if (sub.SampleSeabed(worldXZ, out float floorY))
		{
			return seaY - floorY;
		}
		return 200f;
	}

	private bool HasAmmo(bool wantTube)
	{
		if (sub.aircraft == null || sub.aircraft.weaponStations == null)
		{
			return false;
		}
		var stations = sub.aircraft.weaponStations;
		for (int i = 0; i < stations.Count; i++)
		{
			WeaponStation ws = stations[i];
			if (ws == null || ws.WeaponInfo == null || ws.WeaponInfo.weaponPrefab == null)
			{
				continue;
			}
			FleetRound r = ws.WeaponInfo.weaponPrefab.GetComponent<FleetRound>();
			if (r == null || r.tube != wantTube)
			{
				continue;
			}
			if (ws.Weapons != null)
			{
				for (int j = 0; j < ws.Weapons.Count; j++)
				{
					if (ws.Weapons[j] != null && ws.Weapons[j].ammo > 0 && !R.Get<bool>(ws.Weapons[j], "fired"))
					{
						return true;
					}
				}
			}
		}
		return false;
	}

	private bool TryFireStation(bool wantTube, Unit target)
	{
		if (target == null || target.disabled || sub.aircraft == null || sub.aircraft.weaponStations == null)
		{
			return false;
		}
		var stations = sub.aircraft.weaponStations;
		for (int i = 0; i < stations.Count; i++)
		{
			WeaponStation ws = stations[i];
			if (ws == null || ws.WeaponInfo == null || ws.WeaponInfo.weaponPrefab == null)
			{
				continue;
			}
			FleetRound r = ws.WeaponInfo.weaponPrefab.GetComponent<FleetRound>();
			if (r == null || r.tube != wantTube)
			{
				continue;
			}
			if (!sub.Permitted(ws.WeaponInfo))
			{
				continue;
			}
			if (ws.Weapons == null)
			{
				continue;
			}
			for (int j = 0; j < ws.Weapons.Count; j++)
			{
				MountedMissile mm = ws.Weapons[j] as MountedMissile;
				if (mm == null || mm.ammo <= 0 || R.Get<bool>(mm, "fired"))
				{
					continue;
				}
				try
				{
					if (fireMi == null)
					{
						fireMi = HarmonyLib.AccessTools.Method(typeof(MountedMissile), "Fire", null, null);
					}
					if (fireMi == null)
					{
						return false;
					}
					ParameterInfo[] ps = fireMi.GetParameters();
					object[] args = new object[ps.Length];
					Rigidbody rb = sub.GetComponent<Rigidbody>();
					Vector3 vel = rb ? rb.linearVelocity : Vector3.zero;
					for (int k = 0; k < ps.Length; k++)
					{
						Type pt = ps[k].ParameterType;
						if (pt == typeof(Unit))
						{
							// First Unit param is owner, second is target
							int unitIdx = 0;
							for (int m = 0; m < k; m++) if (ps[m].ParameterType == typeof(Unit)) unitIdx++;
							args[k] = (unitIdx == 0) ? (object)sub.aircraft : (object)target;
						}
						else if (pt == typeof(Vector3))
						{
							args[k] = vel;
						}
						else if (pt == typeof(WeaponStation))
						{
							args[k] = ws;
						}
						else if (pt == typeof(GlobalPosition))
						{
							args[k] = target.GlobalPosition();
						}
						else if (pt == typeof(float))
						{
							args[k] = 0f;
						}
						else if (pt == typeof(bool))
						{
							args[k] = false;
						}
						else
						{
							args[k] = null;
						}
					}
					fireMi.Invoke(mm, args);
					targetCooldowns[target.persistentID] = Time.time + 45f;
					return true;
				}
				catch (Exception ex)
				{
					Plugin.WarnOnce("[SubAI] TryFireStation: " + ex.Message);
					return false;
				}
			}
		}
		return false;
	}

	private static bool HasClearTorpedoWater(Vector3 fromPos, Vector3 toPos)
	{
		float seaY = Datum.LocalSeaY;
		for (int i = 1; i <= 2; i++)
		{
			float f = i / 3f;
			Vector3 p = Vector3.Lerp(fromPos, toPos, f);
			float bed = WaterNav.SampleSeabedY(p);
			if (!float.IsNegativeInfinity(bed) && bed > seaY - 4f)
			{
				return false;
			}
		}
		return true;
	}

	private bool IsValidEnemy(Unit u)
	{
		// Strictly exclude neutral/grey objects (NetworkHQ == null) and friendly units
		return u != null && !u.disabled && u.NetworkHQ != null && u.NetworkHQ != hq;
	}

	private float CooldownMultiplier(Unit u)
	{
		if (u != null && targetCooldowns.TryGetValue(u.persistentID, out float until) && Time.time < until)
		{
			return 0.25f;
		}
		return 1.0f;
	}

	private Unit FindNearestIncomingThreat(Vector3 myPos, float maxDist)
	{
		Unit best = null;
		float bestD = maxDist;
		var allHQs = FactionRegistry.GetAllHQs();
		if (allHQs == null) return null;
		foreach (FactionHQ otherHQ in allHQs)
		{
			if (otherHQ == null || otherHQ == hq || otherHQ.factionUnits == null) continue;
			for (int i = 0; i < otherHQ.factionUnits.Count; i++)
			{
				if (!otherHQ.factionUnits[i].TryGetUnit(out Unit u) || !IsValidEnemy(u)) continue;
				bool isTorp = u.TryGetComponent<Torpedo>(out var trp) && trp.enabled;
				bool isAsw = u.GetComponent<AswRound>() != null;
				if (!isTorp && !isAsw) continue;
				float d = Vector3.Distance(myPos, u.transform.position);
				if (d < bestD)
				{
					bestD = d;
					best = u;
				}
			}
		}
		return best;
	}

	private Unit FindNearestEnemyShipOrSub(Vector3 myPos, float maxDist, out float bestDist)
	{
		Unit best = null;
		bestDist = maxDist;
		float bestScore = 0f;
		if (hq == null || hq.trackingDatabase == null) return null;
		foreach (var kv in hq.trackingDatabase)
		{
			TrackingInfo ti = kv.Value;
			if (ti == null || !ti.TryGetUnit(out Unit u) || !IsValidEnemy(u)) continue;
			bool isShip = u is Ship;
			bool isSub = u.GetComponent<SubController>() != null;
			if (!isShip && !isSub) continue;
			float d = Vector3.Distance(myPos, u.transform.position);
			if (d > maxDist) continue;
			// Strongly prefer surface ships over enemy subs unless an enemy sub is very close (< 6 km)
			float typeWeight = isShip ? 2.5f : (d < 6000f ? 1.3f : 0.7f);
			float score = typeWeight * (1.2f - (d / maxDist) * 0.6f) * CooldownMultiplier(u);
			if (score > bestScore)
			{
				bestScore = score;
				bestDist = d;
				best = u;
			}
		}
		return best;
	}

	private Unit FindBestMissileTarget(Vector3 myPos, float minDist, float maxDist)
	{
		Unit best = null;
		float bestScore = 0f;
		if (hq == null || hq.trackingDatabase == null) return null;
		foreach (var kv in hq.trackingDatabase)
		{
			TrackingInfo ti = kv.Value;
			if (ti == null || !ti.TryGetUnit(out Unit u) || !IsValidEnemy(u)) continue;
			bool isShip = u is Ship;
			bool isGroundOrBuilding = (u is GroundVehicle) || (u is Building);
			if (!isShip && !isGroundOrBuilding) continue;
			float d = Vector3.Distance(myPos, u.transform.position);
			if (d < minDist || d > maxDist) continue;
			if (isShip && d > 26000f && maxDist <= 28000f) continue;
			// Strongly prefer surface ships (2.5x) and frontline vehicles/buildings (1.5x), diversify with cooldowns
			float typeWeight = isShip ? 2.5f : 1.5f;
			float sc = typeWeight * (1.2f - (d / maxDist) * 0.5f) * CooldownMultiplier(u);
			if (sc > bestScore)
			{
				bestScore = sc;
				best = u;
			}
		}
		return best;
	}
}
