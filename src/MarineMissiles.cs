using System;
using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public static class MarineRvRegistry
{
	public static MissileDefinition NukeRvDef;
	public static MissileDefinition ConvRvDef;

	public static void RegisterRvPrefabs(Encyclopedia enc, Pack marinePack, WeaponInfo ballisticDonor, Missile nukeDonor, Transform holder)
	{
		if (NukeRvDef != null && ConvRvDef != null)
		{
			return;
		}
		if (ballisticDonor == null || ballisticDonor.weaponPrefab == null)
		{
			return;
		}
		NukeRvDef = BuildOne(enc, marinePack, ballisticDonor, nukeDonor, holder, "LV_MIRV_RV_Nuke", "MIRV RV (NUC)", true, 120000f, 650f);
		ConvRvDef = BuildOne(enc, marinePack, ballisticDonor, null, holder, "LV_MIRV_RV_Conv", "MIRV RV", false, 1400f, 600f);
		Plugin.Log.LogInfo($"Marine MIRV RVs registered: nuke={(NukeRvDef != null)}, conv={(ConvRvDef != null)}");
	}

	private static MissileDefinition BuildOne(
		Encyclopedia enc,
		Pack marinePack,
		WeaponInfo donor,
		Missile nukeDonor,
		Transform holder,
		string key,
		string label,
		bool isNuclear,
		float yield,
		float pierce)
	{
		GameObject go = Object.Instantiate(donor.weaponPrefab, holder, false);
		go.name = key;
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
		{
			if (r is MeshRenderer || r is SkinnedMeshRenderer) r.enabled = false;
		}
		foreach (LODGroup l in go.GetComponentsInChildren<LODGroup>(true))
		{
			Object.DestroyImmediate(l);
		}
		VLSBooster b = go.GetComponentInChildren<VLSBooster>(true);
		if (b) Object.DestroyImmediate(b.gameObject);

		Missile m = go.GetComponent<Missile>();
		WeaponInfo w = Object.Instantiate(donor);
		w.name = key + "_info";
		w.weaponName = label;
		w.shortName = label;
		w.weaponPrefab = go;
		w.weaponIcon = AswWeapons.MakeWeaponIcon("slbm");
		w.nuclear = isNuclear;
		w.strategic = isNuclear;
		w.costPerRound = isNuclear ? 0.5f : 0.08f;
		R.Set(m, "info", w);
		R.Set(m, "blastYield", yield);
		R.Set(m, "pierceDamage", pierce);
		R.Set(m, "impactFuse", true);

		if (isNuclear && nukeDonor != null)
		{
			try
			{
				object srcWh = R.Get<object>(nukeDonor, "warhead");
				object dstWh = R.Get<object>(m, "warhead");
				if (srcWh != null && dstWh != null)
				{
					foreach (var fi in srcWh.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
					{
						if (fi.FieldType == typeof(GameObject))
						{
							object val = fi.GetValue(srcWh);
							if (val != null) fi.SetValue(dstWh, val);
						}
					}
				}
			}
			catch
			{
			}
		}

		// Attach real Warhead_01 mesh if present in Marine pack
		if (marinePack != null && marinePack.groups.TryGetValue("Ladoga_U", out var grp))
		{
			Transform vis = new GameObject("LV_RvVis").transform;
			vis.SetParent(go.transform, false);
			Transform[] built = marinePack.Build("Ladoga_U", vis, go.layer);
			foreach (Transform t in built)
			{
				if (!t) continue;
				bool keep = t.name == "Warhead_01";
				if (keep)
				{
					t.localPosition = Vector3.zero;
					t.localScale = Vector3.one;
				}
				else
				{
					t.gameObject.SetActive(false);
				}
			}
		}

		MirvRvMissile rv = go.AddComponent<MirvRvMissile>();
		rv.isNuclear = isNuclear;

		UnitDefinition def = Object.Instantiate(m.definition);
		def.name = (def.jsonKey = key);
		def.unitName = label;
		def.unitPrefab = go;
		def.length = 1.6f;
		m.definition = def;
		if (def is MissileDefinition md)
		{
			if (enc.missiles == null) enc.missiles = new List<MissileDefinition>();
			enc.missiles.Add(md);
		}
		NetworkIdentity net = go.GetComponent<NetworkIdentity>();
		if (net) net.PrefabHash = Fnv.Hash("Leviathan/RV/" + key, Plugin.Hashes);
		Weapons.Register(def);
		return def as MissileDefinition;
	}
}

public class MarineMissile : MonoBehaviour
{
	public string weaponId;
	public bool hasWaterCap;
	public bool isNuclear;
	public float cruiseSpeed = 2350f;
	public float length = 13.6f;
	public Transform[] nodes;

	public bool HoldingColdLaunch => !capsBlown;

	private Rigidbody rb;
	private Missile ms;
	private bool capsBlown;
	private bool fairingsSplit;
	private bool mirvDeployed;
	private int stageIdx;
	private float age;
	private float initialFlatDist;
	private Vector3 startLocal;
	private GlobalPosition fallbackTargetGPos;
	private bool hasFallbackTarget;
	private ParticleSystem bubbleTrail;

	private readonly List<Transform> waterCaps = new List<Transform>();
	private readonly List<Transform> stages = new List<Transform>();
	private readonly List<Transform> fairings = new List<Transform>();
	private readonly List<Transform> warheads = new List<Transform>();

	private void Start()
	{
		rb = GetComponent<Rigidbody>();
		ms = GetComponent<Missile>();
		if (nodes != null)
		{
			foreach (Transform t in nodes)
			{
				if (!t) continue;
				if (t.name.StartsWith("WaterCap_")) waterCaps.Add(t);
				else if (t.name.StartsWith("Stage_")) stages.Add(t);
				else if (t.name.StartsWith("Fairing_")) fairings.Add(t);
				else if (t.name.StartsWith("Warhead_")) warheads.Add(t);
			}
			stages.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
		}

		startLocal = transform.position;
		Unit tgt = GetTarget();
		if (tgt != null)
		{
			fallbackTargetGPos = tgt.transform.position.ToGlobalPosition();
			hasFallbackTarget = true;
			Vector3 f = tgt.transform.position - startLocal;
			f.y = 0f;
			initialFlatDist = f.magnitude;
		}
		else
		{
			initialFlatDist = 24000f;
		}

		if (hasWaterCap && transform.position.y < Datum.LocalSeaY + 3f)
		{
			capsBlown = false;
			StartBubbleTrail();
			SetMotorFx(false);
		}
		else
		{
			capsBlown = true;
		}
	}

	private Unit GetTarget()
	{
		try
		{
			// LV-16: Verify !disabled on all fallback paths!
			Unit u = R.Get<Unit>(ms, "target");
			if (u && !u.disabled) return u;
			if (ms && UnitRegistry.TryGetUnit(ms.targetID, out var r) && r && !r.disabled) return r;
		}
		catch
		{
		}
		return null;
	}

	private void SetMotorFx(bool on)
	{
		foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
		{
			if (ps == bubbleTrail) continue;
			if (on) ps.Play();
			else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		}
	}

	private void StartBubbleTrail()
	{
		try
		{
			GameObject go = new GameObject("LV_ColdLaunchBubbles");
			go.transform.SetParent(transform, false);
			go.transform.localPosition = Vector3.back * (length * 0.45f);
			bubbleTrail = go.AddComponent<ParticleSystem>();
			var main = bubbleTrail.main;
			main.loop = true;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.5f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4.5f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
			main.maxParticles = 300;
			main.startColor = new Color(0.9f, 0.96f, 1f, 0.65f);
			var em = bubbleTrail.emission;
			em.rateOverTime = 140f;
			var psr = go.GetComponent<ParticleSystemRenderer>();
			psr.sharedMaterial = AtlasBooster.SmokeMat();
			psr.shadowCastingMode = ShadowCastingMode.Off;
			bubbleTrail.Play();
		}
		catch
		{
		}
	}

	private void DetachPiece(Transform src, Vector3 impulse)
	{
		if (!src || !src.gameObject.activeSelf) return;
		GameObject piece = Object.Instantiate(src.gameObject, src.position, src.rotation, Datum.origin);
		piece.transform.localScale = src.lossyScale;
		Rigidbody prb = piece.AddComponent<Rigidbody>();
		prb.linearVelocity = (rb ? rb.linearVelocity : Vector3.zero) + impulse;
		prb.angularVelocity = new Vector3(UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-2f, 2f));
		prb.useGravity = true;
		Object.Destroy(piece, 6.5f);
		src.gameObject.SetActive(false);
	}

	private void FixedUpdate()
	{
		// LV-15: Only simulate on LocalSim owner!
		if (!rb || !ms || ms.disabled || !ms.LocalSim || mirvDeployed)
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		age += dt;
		float seaY = Datum.LocalSeaY;
		Vector3 pos = rb.position;
		float alt = pos.y - seaY;

		// Phase 1: Underwater cold launch pushed straight up by compressed gas pressure
		if (!capsBlown)
		{
			rb.linearVelocity = Vector3.up * 36f;
			rb.MoveRotation(Quaternion.LookRotation(Vector3.up, Vector3.forward));
			if (pos.y >= seaY + 4.0f)
			{
				// Phase 2: Surface breach! Blow off hermetic WaterCap_L / WaterCap_R and ignite 1st stage!
				capsBlown = true;
				if (bubbleTrail != null)
				{
					bubbleTrail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
				}
				for (int i = 0; i < waterCaps.Count; i++)
				{
					float side = waterCaps[i].name.EndsWith("_L") ? -1f : 1f;
					DetachPiece(waterCaps[i], transform.right * (side * 22f) + Vector3.up * 12f);
				}
				LaunchMix.PlayClips("marine_breach", pos, Datum.origin, 0.9f, 0.8f, 60f, 3500f, 3.0f, "SeaSpray", "R9_Launch_Naval");
				SetMotorFx(true);
			}
			return;
		}

		// Phase 3: Realistic aeroballistic stage separation (full missile stays visible on climb!)
		if (stageIdx == 0 && age > 14f && alt > 5000f && stages.Count > 0)
		{
			DetachPiece(stages[0], -transform.forward * 18f + Vector3.down * 6f);
			stageIdx = 1;
		}
		else if (stageIdx == 1 && age > 24f && alt > 11000f && stages.Count > 1)
		{
			DetachPiece(stages[1], -transform.forward * 16f + Vector3.down * 4f);
			stageIdx = 2;
		}

		Unit tgt = GetTarget();
		if (tgt != null)
		{
			fallbackTargetGPos = tgt.transform.position.ToGlobalPosition();
			hasFallbackTarget = true;
		}
		if (tgt == null && !hasFallbackTarget)
		{
			return;
		}

		Vector3 aimRef = (tgt != null) ? tgt.transform.position : fallbackTargetGPos.ToLocalPosition();
		Vector3 toTgt = aimRef - pos;
		Vector3 flat = new Vector3(toTgt.x, 0f, toTgt.z);
		float flatDist = flat.magnitude;

		float mirvDist = Mathf.Clamp(initialFlatDist * 0.35f, 4500f, 14000f);

		// Keep fairings closed over the warheads until just before MIRV deployment
		if (!fairingsSplit && alt > 2000f && flatDist < mirvDist * 1.15f)
		{
			fairingsSplit = true;
			for (int i = 0; i < fairings.Count; i++)
			{
				float side = fairings[i].name.EndsWith("_L") ? -1f : 1f;
				DetachPiece(fairings[i], transform.right * (side * 16f) + Vector3.up * 4f);
			}
		}

		// Phase 4: Deploy REAL map-tracked MIRV warheads and destroy the spent carrier booster!
		if (warheads.Count > 1 && rb.linearVelocity.y < 15f && flatDist < mirvDist && alt > 1500f)
		{
			DeployRealMirvs(tgt, aimRef);
		}
	}

	private void DeployRealMirvs(Unit primaryTarget, Vector3 fallbackAim)
	{
		// LV-13: Validate prerequisites BEFORE setting mirvDeployed or destroying the parent!
		MissileDefinition rvDef = isNuclear ? MarineRvRegistry.NukeRvDef : MarineRvRegistry.ConvRvDef;
		if (rvDef == null || NetworkSceneSingleton<Spawner>.i == null)
		{
			return;
		}

		Unit owner = null;
		if (!ms.ownerID.TryGetUnit(out owner) || owner == null)
		{
			Plugin.WarnOnce("MIRV deploy skipped: owner unit missing");
			return;
		}

		if (!fairingsSplit)
		{
			fairingsSplit = true;
			for (int i = 0; i < fairings.Count; i++)
			{
				float side = fairings[i].name.EndsWith("_L") ? -1f : 1f;
				DetachPiece(fairings[i], transform.right * (side * 16f) + Vector3.up * 4f);
			}
		}

		// Collect nearby enemy units within 2.5 km so warheads can spread across multiple targets!
		var nearbyTargets = new List<Unit>();
		Vector3 centerPos = (primaryTarget != null && !primaryTarget.disabled) ? primaryTarget.transform.position : fallbackAim;
		if (primaryTarget != null && !primaryTarget.disabled)
		{
			nearbyTargets.Add(primaryTarget);
		}
		if (owner.NetworkHQ != null && UnitRegistry.allUnits != null)
		{
			for (int i = 0; i < UnitRegistry.allUnits.Count && nearbyTargets.Count < warheads.Count; i++)
			{
				Unit u = UnitRegistry.allUnits[i];
				if (!u || u.disabled || u == primaryTarget || u.NetworkHQ == null || u.NetworkHQ == owner.NetworkHQ) continue;
				if (Vector3.Distance(u.transform.position, centerPos) <= 2500f)
				{
					nearbyTargets.Add(u);
				}
			}
		}

		int wc = warheads.Count;
		int spawnedCount = 0;
		float rvSpeed = Mathf.Clamp(cruiseSpeed * 0.80f, 1400f, 1950f);
		for (int i = 0; i < wc; i++)
		{
			Transform wh = warheads[i];
			if (!wh) continue;
			Unit assigned = (nearbyTargets.Count > 0) ? nearbyTargets[i % nearbyTargets.Count] : primaryTarget;
			float angle = (i / (float)wc) * Mathf.PI * 2f;
			float spread = (wc <= 3) ? 130f : 220f;
			Vector3 aimOffset = new Vector3(Mathf.Cos(angle) * spread, 0f, Mathf.Sin(angle) * spread);
			Vector3 aimPos = ((assigned != null && !assigned.disabled) ? assigned.transform.position : centerPos) + aimOffset;
			Vector3 spawnPos = wh.position + transform.right * (Mathf.Cos(angle) * 2.5f) + transform.up * (Mathf.Sin(angle) * 2.5f);
			Vector3 dir = (aimPos - spawnPos).normalized;
			Quaternion spawnRot = Quaternion.LookRotation(dir, Vector3.up);

			try
			{
				Missile spawned = NetworkSceneSingleton<Spawner>.i.SpawnMissile(rvDef, spawnPos, spawnRot, dir * rvSpeed, assigned, owner);
				if (spawned != null)
				{
					spawnedCount++;
					if (spawned.TryGetComponent<MirvRvMissile>(out var rv))
					{
						rv.Init(assigned, aimPos, owner, rvSpeed);
					}
				}
			}
			catch (Exception ex)
			{
				Plugin.WarnOnce("MIRV spawn: " + ex.Message);
			}
		}

		// LV-13: Only destroy the parent carrier if at least one warhead actually spawned!
		if (spawnedCount <= 0)
		{
			Plugin.WarnOnce("MIRV deploy produced 0 warheads; keeping carrier alive");
			return;
		}
		mirvDeployed = true;

		// Hide all remaining carrier visuals and destroy the spent booster immediately so only the warheads remain!
		foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
		{
			r.enabled = false;
		}
		SetMotorFx(false);
		try
		{
			ms.DisableUnit();
		}
		catch
		{
		}
		Object.Destroy(gameObject, 0.05f);
	}
}

public class MirvRvMissile : MonoBehaviour
{
	public bool isNuclear;
	private Missile ms;
	private Rigidbody rb;
	private Unit targetUnit;
	private Unit launchOwner;
	private GlobalPosition aimGPos;
	private float rvSpeed = 1750f;
	private float age;
	private ParticleSystem contrail;

	public void Init(Unit tgt, Vector3 localAim, Unit owner, float speed)
	{
		targetUnit = tgt;
		launchOwner = owner;
		aimGPos = localAim.ToGlobalPosition();
		rvSpeed = speed;
		if (ms != null)
		{
			if (owner != null) ms.NetworkownerID = owner.persistentID;
			if (tgt != null)
			{
				try { ms.SetTarget(tgt); } catch { }
			}
		}
	}

	private void OnEnable()
	{
		ms = GetComponent<Missile>();
		rb = GetComponent<Rigidbody>();
		try
		{
			if (ms != null)
			{
				ms.Arm();
				R.Set(ms, "impactFuse", true);
			}
		}
		catch
		{
		}
		StartContrail();
	}

	private void StartContrail()
	{
		try
		{
			GameObject go = new GameObject("LV_RvContrail");
			go.transform.SetParent(transform, false);
			go.transform.localPosition = new Vector3(0f, 0f, -0.9f);
			contrail = go.AddComponent<ParticleSystem>();
			var main = contrail.main;
			main.loop = true;
			main.simulationSpace = ParticleSystemSimulationSpace.Custom;
			main.customSimulationSpace = Datum.origin;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);
			main.startSpeed = 0.5f;
			main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
			main.maxParticles = 400;
			main.startColor = isNuclear ? new Color(1f, 0.78f, 0.35f, 0.72f) : new Color(0.95f, 0.97f, 1f, 0.6f);
			var em = contrail.emission;
			em.rateOverTime = 120f;
			var psr = go.GetComponent<ParticleSystemRenderer>();
			psr.sharedMaterial = AtlasBooster.SmokeMat();
			psr.shadowCastingMode = ShadowCastingMode.Off;
			contrail.Play();
		}
		catch
		{
		}
	}

	private void FixedUpdate()
	{
		if (!rb || !ms || ms.disabled || !ms.LocalSim)
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		age += dt;
		Vector3 tgt = (targetUnit && !targetUnit.disabled) ? targetUnit.transform.position : aimGPos.ToLocalPosition();
		Vector3 toTgt = tgt - rb.position;
		float dist = toTgt.magnitude;
		if (dist > 1f)
		{
			Vector3 dir = toTgt / dist;
			rb.linearVelocity = dir * rvSpeed;
			rb.MoveRotation(Quaternion.LookRotation(dir, Vector3.up));
		}
		if (dist <= rvSpeed * dt * 1.4f || rb.position.y <= Datum.LocalSeaY || age > 40f)
		{
			if (launchOwner != null) ms.NetworkownerID = launchOwner.persistentID;
			SubDamage.ApplyUnderwaterBlast(rb.position, isNuclear ? 420f : 38f, isNuclear ? 120000f : 1400f, isNuclear, launchOwner);
			Plugin.Detonate(ms, rb.position.y > Datum.LocalSeaY + 1f);
		}
	}
}
