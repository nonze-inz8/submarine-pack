using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Akula941;

public class CargoResupply : MonoBehaviour
{
	public const float MaxBaseDist = 12000f;

	public const float SpawnInterval = 18f;

	public bool Active { get; private set; }

	public int TotalSorties { get; private set; }

	public int SpawnedSorties { get; private set; }

	public int DeliveredSorties { get; private set; }

	public Airbase TargetBase { get; private set; }

	public float NearestBaseDist { get; private set; } = float.MaxValue;

	public string NearestBaseName { get; private set; } = "NONE";

	private SubController sub;

	private float nextBaseScan;

	private float nextSpawnAt;

	private readonly List<CargoHeloMission> activeHelos = new List<CargoHeloMission>();

	private static AircraftDefinition uh90Def;

	private static bool uh90Searched;

	private void Awake()
	{
		sub = ((Component)this).GetComponent<SubController>();
	}

	private static AircraftDefinition FindUh90()
	{
		if (uh90Searched)
		{
			return uh90Def;
		}
		uh90Searched = true;
		try
		{
			Encyclopedia enc = Encyclopedia.i;
			if ((Object)(object)enc != (Object)null && enc.aircraft != null)
			{
				string[] keys = new string[5] { "utilityhelo", "uh-90", "uh90", "ibis", "helo" };
				foreach (string k in keys)
				{
					uh90Def = enc.aircraft.FirstOrDefault((AircraftDefinition d) =>
						(Object)(object)d != (Object)null &&
						(Object)(object)((UnitDefinition)d).unitPrefab != (Object)null &&
						(((UnitDefinition)d).jsonKey.ToLowerInvariant().Contains(k) || ((UnitDefinition)d).unitName.ToLowerInvariant().Contains(k)));
					if ((Object)(object)uh90Def != (Object)null)
					{
						break;
					}
				}
				if ((Object)(object)uh90Def != (Object)null)
				{
					Plugin.Log.LogInfo((object)$"[cargo] UH-90 donor found: {((UnitDefinition)uh90Def).jsonKey} ({((UnitDefinition)uh90Def).unitName})");
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.Warn("find UH-90: " + ex.Message);
		}
		return uh90Def;
	}

	public void RefreshBase()
	{
		if (Time.time < nextBaseScan && (Object)(object)TargetBase != (Object)null)
		{
			NearestBaseDist = Vector3.Distance(((Component)this).transform.position, ((Component)TargetBase).transform.position);
			return;
		}
		nextBaseScan = Time.time + 1.5f;
		TargetBase = null;
		NearestBaseDist = float.MaxValue;
		NearestBaseName = "NONE";
		try
		{
			FactionHQ myHq = ((Object)(object)sub != (Object)null && (Object)(object)sub.aircraft != (Object)null) ? ((Unit)sub.aircraft).NetworkHQ : null;
			Airbase[] all = Object.FindObjectsOfType<Airbase>();
			Vector3 pos = ((Component)this).transform.position;
			foreach (Airbase ab in all)
			{
				if ((Object)(object)ab == (Object)null || ab.disabled)
				{
					continue;
				}
				if ((Object)(object)myHq != (Object)null && (Object)(object)ab.CurrentHQ != (Object)(object)myHq)
				{
					continue;
				}
				float d = Vector3.Distance(pos, ((Component)ab).transform.position);
				if (d < NearestBaseDist)
				{
					NearestBaseDist = d;
					TargetBase = ab;
					NearestBaseName = string.IsNullOrEmpty(ab.SavedAirbase.DisplayName) ? ((Object)ab).name : ab.SavedAirbase.DisplayName;
				}
			}
		}
		catch
		{
		}
	}

	public int ComputeRequiredSorties(out int missingItems, out int totalItems)
	{
		missingItems = 0;
		totalItems = 0;
		if ((Object)(object)sub == (Object)null)
		{
			return 0;
		}
		foreach (MountedMissile m in sub.Mounts)
		{
			if ((Object)(object)m == (Object)null)
			{
				continue;
			}
			totalItems++;
			if (R.Get<bool>(m, "fired"))
			{
				missingItems++;
			}
		}
		totalItems += SubController.MaxTorpReserve + SubController.MaxSamReserve + SubController.MaxSiloReserve;
		missingItems += Mathf.Max(0, SubController.MaxTorpReserve - sub.torpReserve);
		missingItems += Mathf.Max(0, SubController.MaxSamReserve - sub.samReserve);
		missingItems += Mathf.Max(0, SubController.MaxSiloReserve - sub.siloReserve);

		if (missingItems <= 0)
		{
			return 0;
		}
		float frac = (float)missingItems / Mathf.Max(1f, (float)totalItems);
		return Mathf.Clamp(Mathf.CeilToInt(frac * 5f), 1, 5);
	}

	public bool CanStart(out string reason, out int sorties)
	{
		RefreshBase();
		sorties = ComputeRequiredSorties(out _, out _);
		if (Active)
		{
			reason = "RESUPPLY IN PROGRESS";
			return false;
		}
		if ((Object)(object)sub == (Object)null || (Object)(object)sub.aircraft == (Object)null || ((Unit)sub.aircraft).disabled)
		{
			reason = "SUBMARINE DISABLED";
			return false;
		}
		if (!sub.FullySurfaced)
		{
			reason = "SURFACE FIRST (PRESS G)";
			return false;
		}
		if ((Object)(object)TargetBase == (Object)null || NearestBaseDist > MaxBaseDist)
		{
			reason = $"MOVE CLOSER TO FRIENDLY BASE (<{MaxBaseDist / 1000f:F0} km)";
			return false;
		}
		if (sorties <= 0)
		{
			reason = "AMMO & RESERVES FULL";
			return false;
		}
		reason = "READY";
		return true;
	}

	public void StartResupply()
	{
		if (!CanStart(out var reason, out var sorties))
		{
			Plugin.Report(reason, 3f);
			return;
		}
		Active = true;
		TotalSorties = sorties;
		SpawnedSorties = 0;
		DeliveredSorties = 0;
		nextSpawnAt = Time.time + 0.5f;
		sub.ResupplyLocked = true;
		Plugin.Report($"UH-90 CARGO REQUESTED ({TotalSorties} SORTIES) - HOLDING POSITION", 4f);
		Plugin.Log.LogInfo((object)$"[cargo] started {TotalSorties} UH-90 sorties from '{NearestBaseName}' ({NearestBaseDist:F0} m)");
	}

	public void AbortResupply()
	{
		if (!Active)
		{
			return;
		}
		Active = false;
		if ((Object)(object)sub != (Object)null)
		{
			sub.ResupplyLocked = false;
		}
		foreach (CargoHeloMission h in activeHelos)
		{
			if ((Object)(object)h != (Object)null)
			{
				h.OrderRtb();
			}
		}
		Plugin.Report("RESUPPLY ABORTED - UH-90 RETURNING TO BASE", 4f);
		Plugin.Log.LogInfo((object)"[cargo] resupply aborted; airborne helicopters ordered RTB");
	}

	public void OnCrateDelivered()
	{
		if (!Active || (Object)(object)sub == (Object)null)
		{
			return;
		}
		DeliveredSorties++;
		sub.DeliverCargoFraction(DeliveredSorties, TotalSorties);
		if (DeliveredSorties >= TotalSorties)
		{
			Active = false;
			sub.ResupplyLocked = false;
			Plugin.Report("RESUPPLY COMPLETE - ALL WEAPONS & RESERVES FULL", 4.5f);
			Plugin.Log.LogInfo((object)"[cargo] all sorties delivered, submarine unlocked");
		}
		else
		{
			Plugin.Report($"UH-90 CARGO DELIVERED ({DeliveredSorties}/{TotalSorties})", 3f);
		}
	}

	private void Update()
	{
		activeHelos.RemoveAll((CargoHeloMission h) => (Object)(object)h == (Object)null);
		if (!Active)
		{
			return;
		}
		if ((Object)(object)sub == (Object)null || (Object)(object)sub.aircraft == (Object)null || ((Unit)sub.aircraft).disabled)
		{
			AbortResupply();
			return;
		}
		if (SpawnedSorties < TotalSorties && Time.time >= nextSpawnAt)
		{
			SpawnedSorties++;
			nextSpawnAt = Time.time + SpawnInterval;
			SpawnCargoHelo(SpawnedSorties);
		}
	}

	private void SpawnCargoHelo(int sortieIndex)
	{
		try
		{
			Vector3 basePos = ((Object)(object)TargetBase != (Object)null)
				? (((Component)TargetBase).transform.position + Vector3.up * 24f)
				: (((Component)this).transform.position + Vector3.forward * 4500f + Vector3.up * 40f);
			// Offset each helo slightly at base so spawns never overlap
			basePos += new Vector3((sortieIndex - 3) * 14f, 0f, (sortieIndex % 2 == 0 ? 12f : -12f));

			GameObject go = BuildHeloVisual(basePos, ((Component)this).transform.position - basePos);
			CargoHeloMission m = go.AddComponent<CargoHeloMission>();
			m.Init(this, sub, basePos, sortieIndex);
			activeHelos.Add(m);
			Plugin.Log.LogInfo((object)$"[cargo] spawned UH-90 sortie {sortieIndex}/{TotalSorties} at {basePos}");
		}
		catch (Exception ex)
		{
			Plugin.Warn("[cargo] spawn helo: " + ex.Message);
		}
	}

	private static GameObject BuildHeloVisual(Vector3 pos, Vector3 lookDir)
	{
		lookDir.y = 0f;
		Quaternion rot = (lookDir.sqrMagnitude > 1f) ? Quaternion.LookRotation(lookDir.normalized) : Quaternion.identity;
		AircraftDefinition def = FindUh90();
		if ((Object)(object)def != (Object)null && (Object)(object)((UnitDefinition)def).unitPrefab != (Object)null)
		{
			GameObject clone = Object.Instantiate<GameObject>(((UnitDefinition)def).unitPrefab, pos, rot);
			((Object)clone).name = "LV_UH90_Cargo";
			// Strip gameplay/network/physics scripts so our smooth mission controller flies it cleanly
			foreach (Component c in clone.GetComponentsInChildren<Component>(true))
			{
				if ((Object)(object)c == (Object)null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer || c is Light)
				{
					continue;
				}
				try
				{
					Object.DestroyImmediate((Object)(object)c);
				}
				catch
				{
				}
			}
			return clone;
		}

		// Clean procedural fallback helicopter body if UH-90 prefab wasn't found
		GameObject fb = new GameObject("LV_UH90_Cargo");
		fb.transform.position = pos;
		fb.transform.rotation = rot;
		GameObject fuse = GameObject.CreatePrimitive((PrimitiveType)3);
		Object.DestroyImmediate((Object)(object)fuse.GetComponent<Collider>());
		fuse.transform.SetParent(fb.transform, false);
		fuse.transform.localScale = new Vector3(2.8f, 2.4f, 11f);
		((Renderer)fuse.GetComponent<Renderer>()).sharedMaterial = ProcMesh.Paint(new Color(0.24f, 0.27f, 0.23f));
		return fb;
	}
}

public class CargoHeloMission : MonoBehaviour
{
	private enum State
	{
		Takeoff,
		Inbound,
		HoverDrop,
		RtbClimb,
		RtbCruise,
		Landing
	}

	private CargoResupply mgr;

	private SubController sub;

	private Vector3 homePos;

	private int sortieIdx;

	private State state;

	private float stateT;

	private Vector3 vel;

	private readonly List<Transform> rotors = new List<Transform>();

	private AudioSource rotorAudio;

	private bool dropped;

	public void Init(CargoResupply manager, SubController targetSub, Vector3 basePos, int idx)
	{
		mgr = manager;
		sub = targetSub;
		homePos = basePos;
		sortieIdx = idx;
		state = State.Takeoff;
		stateT = 0f;

		// Find rotor transforms to spin realistically
		foreach (Transform tr in ((Component)this).GetComponentsInChildren<Transform>(true))
		{
			string n = ((Object)tr).name.ToLowerInvariant();
			if (n.Contains("rotor") || n.Contains("blade") || n.Contains("prop") || n.Contains("hub"))
			{
				rotors.Add(tr);
			}
		}

		// Helicopter rotor/engine 3D audio
		try
		{
			AudioClip clip = Plugin.Clip("lancet_motor_loop", "sub_engine");
			if ((Object)(object)clip != (Object)null)
			{
				rotorAudio = ((Component)this).gameObject.AddComponent<AudioSource>();
				Plugin.Route(rotorAudio);
				rotorAudio.clip = clip;
				rotorAudio.loop = true;
				rotorAudio.pitch = 0.52f;
				rotorAudio.volume = 0.55f;
				rotorAudio.spatialBlend = 1f;
				rotorAudio.minDistance = 40f;
				rotorAudio.maxDistance = 3000f;
				rotorAudio.Play();
			}
		}
		catch
		{
		}
	}

	public void OrderRtb()
	{
		if (state == State.Takeoff || state == State.Inbound || state == State.HoverDrop)
		{
			state = State.RtbClimb;
			stateT = 0f;
		}
	}

	private Vector3 DropHoverPoint()
	{
		if ((Object)(object)sub == (Object)null)
		{
			return homePos + Vector3.up * 50f;
		}
		// Hover cleanly above Leviathan's flat missile deck (24 m above deck)
		return ((Component)sub).transform.TransformPoint(new Vector3(0f, sub.deckY + 24f, 32f));
	}

	private void Update()
	{
		float dt = Time.deltaTime;
		stateT += dt;

		// Spin rotors
		for (int i = 0; i < rotors.Count; i++)
		{
			if ((Object)(object)rotors[i] != (Object)null)
			{
				rotors[i].Rotate(Vector3.up, 720f * dt, (Space)1);
			}
		}

		Vector3 pos = ((Component)this).transform.position;
		Vector3 targetPos = pos;
		float maxSpd = 68f;

		switch (state)
		{
		case State.Takeoff:
			targetPos = homePos + Vector3.up * 55f;
			maxSpd = 18f;
			if (Vector3.Distance(pos, targetPos) < 6f || stateT > 4.5f)
			{
				state = State.Inbound;
				stateT = 0f;
			}
			break;

		case State.Inbound:
		{
			Vector3 dropPt = DropHoverPoint();
			Vector3 flat = dropPt - pos;
			flat.y = 0f;
			float hDist = flat.magnitude;
			float cruiseY = Mathf.Max(Datum.LocalSeaY + 68f, dropPt.y + 32f);
			targetPos = (hDist > 260f) ? new Vector3(dropPt.x, cruiseY, dropPt.z) : dropPt;
			maxSpd = Mathf.Lerp(10f, 72f, Mathf.Clamp01(hDist / 260f));
			if (Vector3.Distance(pos, dropPt) < 8f)
			{
				state = State.HoverDrop;
				stateT = 0f;
			}
			break;
		}

		case State.HoverDrop:
			targetPos = DropHoverPoint();
			maxSpd = 12f;
			if (!dropped && stateT >= 2.2f)
			{
				dropped = true;
				SpawnParachuteCrate(pos - Vector3.up * 3.5f);
			}
			if (stateT >= 4.2f)
			{
				state = State.RtbClimb;
				stateT = 0f;
			}
			break;

		case State.RtbClimb:
			targetPos = pos + Vector3.up * 45f;
			maxSpd = 22f;
			if (stateT >= 3.0f)
			{
				state = State.RtbCruise;
				stateT = 0f;
			}
			break;

		case State.RtbCruise:
		{
			Vector3 rtbPt = homePos + Vector3.up * 55f;
			Vector3 flat = rtbPt - pos;
			flat.y = 0f;
			float hDist = flat.magnitude;
			targetPos = (hDist > 220f) ? new Vector3(rtbPt.x, Mathf.Max(Datum.LocalSeaY + 75f, rtbPt.y), rtbPt.z) : rtbPt;
			maxSpd = Mathf.Lerp(12f, 75f, Mathf.Clamp01(hDist / 240f));
			if (hDist < 22f)
			{
				state = State.Landing;
				stateT = 0f;
			}
			break;
		}

		case State.Landing:
			targetPos = homePos - Vector3.up * 12f;
			maxSpd = 10f;
			if (Vector3.Distance(pos, targetPos) < 5f || stateT > 7f)
			{
				Object.Destroy((Object)(object)((Component)this).gameObject);
				return;
			}
			break;
		}

		Vector3 toTgt = targetPos - pos;
		Vector3 wantVel = (toTgt.sqrMagnitude > 0.25f) ? (toTgt.normalized * Mathf.Min(maxSpd, toTgt.magnitude * 1.4f)) : Vector3.zero;
		vel = Vector3.MoveTowards(vel, wantVel, 26f * dt);
		((Component)this).transform.position = pos + vel * dt;

		// Realistic helicopter pitch-forward during flight & level flare on hover
		Vector3 horiz = new Vector3(vel.x, 0f, vel.z);
		if (horiz.sqrMagnitude > 4f)
		{
			Quaternion yawQ = Quaternion.LookRotation(horiz.normalized, Vector3.up);
			float pitch = Mathf.Clamp(horiz.magnitude * 0.22f, 0f, 14f);
			Quaternion wantQ = yawQ * Quaternion.Euler(pitch, 0f, 0f);
			((Component)this).transform.rotation = Quaternion.Slerp(((Component)this).transform.rotation, wantQ, dt * 3.5f);
		}
		else
		{
			Vector3 fwd = ((Component)this).transform.forward;
			fwd.y = 0f;
			if (fwd.sqrMagnitude > 0.01f)
			{
				((Component)this).transform.rotation = Quaternion.Slerp(((Component)this).transform.rotation, Quaternion.LookRotation(fwd.normalized, Vector3.up), dt * 3f);
			}
		}
	}

	private void SpawnParachuteCrate(Vector3 at)
	{
		try
		{
			GameObject crate = new GameObject("LV_CargoCrate");
			crate.transform.position = at;

			// Olive military munitions pallet
			GameObject box = GameObject.CreatePrimitive((PrimitiveType)3);
			Object.DestroyImmediate((Object)(object)box.GetComponent<Collider>());
			box.transform.SetParent(crate.transform, false);
			box.transform.localScale = new Vector3(2.2f, 1.4f, 3.2f);
			((Renderer)box.GetComponent<Renderer>()).sharedMaterial = ProcMesh.Paint(new Color(0.26f, 0.30f, 0.22f));

			// White cargo parachute canopy above the crate
			GameObject chute = GameObject.CreatePrimitive((PrimitiveType)0);
			Object.DestroyImmediate((Object)(object)chute.GetComponent<Collider>());
			chute.transform.SetParent(crate.transform, false);
			chute.transform.localPosition = new Vector3(0f, 4.8f, 0f);
			chute.transform.localScale = new Vector3(5.2f, 2.2f, 5.2f);
			((Renderer)chute.GetComponent<Renderer>()).sharedMaterial = ProcMesh.Paint(new Color(0.90f, 0.90f, 0.86f));

			CargoCrateDrop drop = crate.AddComponent<CargoCrateDrop>();
			drop.Init(mgr, sub);
		}
		catch
		{
		}
	}
}

public class CargoCrateDrop : MonoBehaviour
{
	private CargoResupply mgr;

	private SubController sub;

	private float swaySeed;

	private float t;

	private bool landed;

	public void Init(CargoResupply manager, SubController targetSub)
	{
		mgr = manager;
		sub = targetSub;
		swaySeed = Random.value * 20f;
	}

	private void Update()
	{
		float dt = Time.deltaTime;
		t += dt;
		if (landed)
		{
			return;
		}
		float deckY = ((Object)(object)sub != (Object)null) ? (((Component)sub).transform.position.y + sub.deckY + 0.8f) : (Datum.LocalSeaY + 1f);
		Vector3 pos = ((Component)this).transform.position;
		pos.y -= 6.5f * dt;
		if ((Object)(object)sub != (Object)null)
		{
			Vector3 deckPt = ((Component)sub).transform.TransformPoint(new Vector3(0f, sub.deckY + 0.8f, 32f));
			pos.x = Mathf.MoveTowards(pos.x, deckPt.x, 3.5f * dt);
			pos.z = Mathf.MoveTowards(pos.z, deckPt.z, 3.5f * dt);
		}
		((Component)this).transform.position = pos;
		((Component)this).transform.rotation = Quaternion.Euler(Mathf.Sin(t * 2.5f + swaySeed) * 6f, t * 18f, Mathf.Cos(t * 2.1f + swaySeed) * 6f);

		if (pos.y <= deckY || t > 12f)
		{
			landed = true;
			if ((Object)(object)mgr != (Object)null)
			{
				mgr.OnCrateDelivered();
			}
			Object.Destroy((Object)(object)((Component)this).gameObject, 0.8f);
		}
	}
}
