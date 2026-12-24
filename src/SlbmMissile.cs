using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Akula941;

public class SlbmMissile : MonoBehaviour
{
	public class LaunchOrder
	{
		public Unit owner;

		public List<Unit> targets = new List<Unit>();

		public Vector3 aimPoint;

		public float time;
	}

	private struct WarheadPlan
	{
		public Unit target;

		public Vector3 point;

		public bool usePoint;
	}

	private enum Phase
	{
		UnderwaterAscent,
		SurfaceCoast,
		MainBoost,
		Separating,
		Done
	}

	public const int WarheadCount = 10;

	public const float MaxSlbmDepth = 55f;

	public bool isNuclear;

	public GameObject warheadPrefab;

	public float tailOffset = 5.7f;

	public float missileLen = 11.4f;

	public float missileDiam = 1.65f;

	public float maxBoostSpeed = 2050f;

	public float boostAccel = 68f;

	private float curBoostSpd;

	private static readonly List<LaunchOrder> pendingOrders = new List<LaunchOrder>();

	private static Mesh fairingL;

	private static Mesh fairingR;

	private static Mesh shroudLMesh;

	private static Mesh shroudRMesh;

	private static Mesh noseCapMesh;

	private static Mesh debrisCone;

	private Missile ms;

	private Rigidbody rb;

	private Unit ownerUnit;

	private readonly List<Unit> selectedTargets = new List<Unit>();

	private Vector3 fallbackAimPoint;

	private Phase phase;

	private float t;

	private float phaseT;

	private Vector3 vInh;

	private Vector3 launchPos;

	private float initialRange;

	private float apogeeY;

	private bool passedApogee;

	private float splitDist;

	private Vector3 targetCentroid;

	private bool shroudJettisoned;

	private GameObject shroudLGo;

	private GameObject shroudRGo;

	private GameObject noseCapGo;

	private GameObject vanillaFx;

	private ParticleSystem bubblePlume;

	private Light flameGlow;

	private AudioSource motorSrc;

	private WarheadPlan[] plans;

	private int spawnedCount;

	private float nextSpawnAt;

	private float wobbleSeed;

	private bool hasBezier;

	private GlobalPosition bzP0;

	private GlobalPosition bzP1;

	private GlobalPosition bzP2;

	private GlobalPosition bzP3;

	private float bzU;

	private bool hasLastCentroid;

	private GlobalPosition lastCentroidGlobal;

	public bool HasBreached { get; private set; }

	public float Age => t;

	public static void EnqueueOrder(Unit owner, List<Unit> targets, Vector3 aimPoint)
	{
		float now = Time.time;
		pendingOrders.RemoveAll((LaunchOrder o) => now - o.time > 12f);
		LaunchOrder order = new LaunchOrder
		{
			owner = owner,
			aimPoint = aimPoint,
			time = now
		};
		if (targets != null)
		{
			for (int i = 0; i < targets.Count && order.targets.Count < WarheadCount; i++)
			{
				if ((Object)(object)targets[i] != (Object)null && !targets[i].disabled)
				{
					order.targets.Add(targets[i]);
				}
			}
		}
		pendingOrders.Add(order);
	}

	private void OnEnable()
	{
		t = 0f;
		phaseT = 0f;
		passedApogee = false;
		HasBreached = false;
		shroudJettisoned = false;
		spawnedCount = 0;
		plans = null;
		hasBezier = false;
		bzU = 0f;
		hasLastCentroid = false;
		wobbleSeed = Random.value * 100f;
		ms = ((Component)this).GetComponent<Missile>();
		rb = ((Component)this).GetComponent<Rigidbody>();
		Transform fxT = ((Component)this).transform.Find("SLBM_vanilla_fx");
		vanillaFx = ((Object)(object)fxT != (Object)null) ? ((Component)fxT).gameObject : null;
		if ((Object)(object)vanillaFx != (Object)null)
		{
			vanillaFx.SetActive(false);
		}
		CutDonorFx();
	}

	private void Start()
	{
		try
		{
			if ((Object)(object)ms != (Object)null && ms.ownerID.TryGetUnit(out var u))
			{
				ownerUnit = u;
				Collider[] myCols = ((Component)this).GetComponentsInChildren<Collider>(true);
				Collider[] ownerCols = ((Component)u).GetComponentsInChildren<Collider>(true);
				foreach (Collider mc in myCols)
				{
					if ((Object)(object)mc == (Object)null)
					{
						continue;
					}
					foreach (Collider oc in ownerCols)
					{
						if ((Object)(object)oc != (Object)null)
						{
							Physics.IgnoreCollision(mc, oc, true);
						}
					}
				}
			}
		}
		catch
		{
		}

		// Consume matching pending launch order (carries 1..10 selected targets)
		float now = Time.time;
		pendingOrders.RemoveAll((LaunchOrder o) => now - o.time > 12f);
		LaunchOrder matched = null;
		for (int i = 0; i < pendingOrders.Count; i++)
		{
			if ((Object)(object)ownerUnit == (Object)null || (Object)(object)pendingOrders[i].owner == (Object)(object)ownerUnit)
			{
				matched = pendingOrders[i];
				pendingOrders.RemoveAt(i);
				break;
			}
		}

		selectedTargets.Clear();
		if (matched != null)
		{
			selectedTargets.AddRange(matched.targets);
			fallbackAimPoint = matched.aimPoint;
		}

		if (selectedTargets.Count == 0 && (Object)(object)ms != (Object)null)
		{
			try
			{
				Unit mt = R.Get<Unit>(ms, "target");
				if ((Object)(object)mt != (Object)null && !mt.disabled)
				{
					selectedTargets.Add(mt);
				}
			}
			catch
			{
			}
		}

		if (fallbackAimPoint == Vector3.zero)
		{
			fallbackAimPoint = ((Component)this).transform.position + Vector3.forward * 45000f;
			fallbackAimPoint.y = Datum.LocalSeaY;
		}

		UpdateCentroid();
		Vector3 pos = ((Component)this).transform.position;
		launchPos = pos;
		Vector3 flat = targetCentroid - pos;
		flat.y = 0f;
		initialRange = Mathf.Max(5000f, flat.magnitude);
		// High strategic ballistic apogee above SAM ceiling (18 - 40 km: 25 km -> 18 km, 45 km -> 29 km, 65+ km -> 40 km)
		apogeeY = Datum.LocalSeaY + Mathf.Clamp(initialRange * 0.65f, 18000f, 40000f);
		splitDist = Mathf.Clamp(initialRange * 0.42f, 4500f, 45000f);

		vInh = ((Object)(object)rb != (Object)null) ? Vector3.ProjectOnPlane(rb.velocity, Vector3.up) : Vector3.zero;

		// Attach protective underwater launch shroud & nose cap (blown off after clearing water!)
		AttachLaunchShroud();

		// Orient straight vertical for silo cold-launch
		((Component)this).transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
		if ((Object)(object)rb != (Object)null)
		{
			rb.MoveRotation(((Component)this).transform.rotation);
			rb.angularVelocity = Vector3.zero;
		}

		bool underwater = pos.y < Datum.LocalSeaY - 1.2f;
		if (underwater)
		{
			phase = Phase.UnderwaterAscent;
			HasBreached = false;
			if ((Object)(object)rb != (Object)null)
			{
				rb.velocity = Vector3.up * 26f + vInh * 0.25f;
			}
			PlaySound("slbm_gas_eject", loop: false, 1f, 60f, 4500f);
			StartBubblePlume();
			Plugin.Log.LogInfo((object)$"[SLBM] {(isNuclear ? "BL-94N" : "BL-94")} submerged gas-ejection at depth {Datum.LocalSeaY - pos.y:F1} m, targets={selectedTargets.Count}, range={initialRange:F0} m, apogee={apogeeY:F0} m");
		}
		else
		{
			phase = Phase.SurfaceCoast;
			HasBreached = true;
			if ((Object)(object)rb != (Object)null)
			{
				rb.velocity = Vector3.up * 25f + vInh;
			}
			PlaySound("slbm_gas_eject", loop: false, 1f, 60f, 4500f);
			SpawnGasPuff(pos - Vector3.up * (tailOffset * 0.5f));
			Plugin.Log.LogInfo((object)$"[SLBM] {(isNuclear ? "BL-94N" : "BL-94")} surface cold-ejection, targets={selectedTargets.Count}, range={initialRange:F0} m, apogee={apogeeY:F0} m");
		}
	}

	private void AttachLaunchShroud()
	{
		try
		{
			if ((Object)(object)shroudLMesh == (Object)null)
			{
				shroudLMesh = ProcMesh.ShroudHalf("LV_shroud_L", missileLen * 0.70f, missileDiam, left: true);
				shroudRMesh = ProcMesh.ShroudHalf("LV_shroud_R", missileLen * 0.70f, missileDiam, left: false);
				noseCapMesh = ProcMesh.Build("LV_nosecap", ProcMesh.MakeShape(missileLen * 0.22f, missileDiam * 1.06f, ProcMesh.Style.Shell));
			}
			Material matShroud = ProcMesh.Paint(new Color(0.26f, 0.28f, 0.24f), 0.22f);
			Material matCap = ProcMesh.Paint(new Color(0.76f, 0.54f, 0.14f), 0.25f);

			shroudLGo = new GameObject("SLBM_shroud_L") { layer = ((Component)this).gameObject.layer };
			shroudLGo.transform.SetParent(((Component)this).transform, false);
			shroudLGo.transform.localPosition = new Vector3(0f, 0f, -missileLen * 0.06f);
			shroudLGo.AddComponent<MeshFilter>().sharedMesh = shroudLMesh;
			((Renderer)shroudLGo.AddComponent<MeshRenderer>()).sharedMaterial = matShroud;

			shroudRGo = new GameObject("SLBM_shroud_R") { layer = ((Component)this).gameObject.layer };
			shroudRGo.transform.SetParent(((Component)this).transform, false);
			shroudRGo.transform.localPosition = new Vector3(0f, 0f, -missileLen * 0.06f);
			shroudRGo.AddComponent<MeshFilter>().sharedMesh = shroudRMesh;
			((Renderer)shroudRGo.AddComponent<MeshRenderer>()).sharedMaterial = matShroud;

			noseCapGo = new GameObject("SLBM_nosecap") { layer = ((Component)this).gameObject.layer };
			noseCapGo.transform.SetParent(((Component)this).transform, false);
			noseCapGo.transform.localPosition = new Vector3(0f, 0f, missileLen * 0.43f);
			noseCapGo.AddComponent<MeshFilter>().sharedMesh = noseCapMesh;
			((Renderer)noseCapGo.AddComponent<MeshRenderer>()).sharedMaterials = new Material[3] { matCap, matShroud, matShroud };
		}
		catch
		{
		}
	}

	private void JettisonLaunchShroud()
	{
		if (shroudJettisoned)
		{
			return;
		}
		shroudJettisoned = true;
		try
		{
			Transform tr = ((Component)this).transform;
			PlaySound("slbm_mirv_sep", loop: false, 0.85f, 50f, 3500f);
			SpawnGasPuff(tr.position);

			void EjectPiece(GameObject go, Vector3 kickDir, float kickSpd)
			{
				if ((Object)(object)go == (Object)null)
				{
					return;
				}
				go.transform.SetParent(null, true);
				go.layer = PhysicsLayers.IgnoreCollisions;
				Rigidbody prb = go.AddComponent<Rigidbody>();
				prb.velocity = rb.velocity * 0.75f + kickDir * kickSpd;
				prb.angularVelocity = Random.onUnitSphere * Random.Range(4f, 9f);
				prb.drag = 0.25f;
				Object.Destroy((Object)(object)go, 12f);
			}

			EjectPiece(shroudLGo, -tr.right + Vector3.up * 0.15f, 22f);
			EjectPiece(shroudRGo, tr.right + Vector3.up * 0.15f, 22f);
			EjectPiece(noseCapGo, tr.up * 0.85f + tr.forward * 0.45f, 26f);
			shroudLGo = null;
			shroudRGo = null;
			noseCapGo = null;
			Plugin.Log.LogInfo((object)$"[SLBM] protective launch shroud jettisoned at y={tr.position.y:F1} m");
		}
		catch
		{
		}
	}

	private void UpdateCentroid()
	{
		Vector3 sum = Vector3.zero;
		int cnt = 0;
		for (int i = 0; i < selectedTargets.Count; i++)
		{
			if ((Object)(object)selectedTargets[i] != (Object)null && !selectedTargets[i].disabled)
			{
				sum += ((Component)selectedTargets[i]).transform.position;
				cnt++;
			}
		}
		if (cnt > 0)
		{
			targetCentroid = sum / (float)cnt;
			lastCentroidGlobal = targetCentroid.ToGlobalPosition();
			hasLastCentroid = true;
		}
		else
		{
			targetCentroid = hasLastCentroid ? lastCentroidGlobal.ToLocalPosition() : fallbackAimPoint;
		}
	}

	private void FixedUpdate()
	{
		if ((Object)(object)rb == (Object)null || rb.isKinematic || ((Object)(object)ms != (Object)null && ((Unit)ms).disabled))
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		t += dt;
		phaseT += dt;
		CutDonorFx();

		switch (phase)
		{
		case Phase.UnderwaterAscent:
			StepUnderwater(dt);
			break;
		case Phase.SurfaceCoast:
			StepSurfaceCoast(dt);
			break;
		case Phase.MainBoost:
			StepMainBoost(dt);
			break;
		case Phase.Separating:
			StepSeparating(dt);
			break;
		}
	}

	private void StepUnderwater(float dt)
	{
		// Gas-generator pressure pushes the shrouded missile vertically through the water column WITHOUT main engine thrust
		rb.AddForce(-Physics.gravity, (ForceMode)5);
		float climbSpd = Mathf.Lerp(28f, 24f, Mathf.Clamp01(phaseT / 2.2f));
		float wx = Mathf.Sin(t * 2.8f + wobbleSeed) * 0.02f;
		float wz = Mathf.Cos(t * 2.3f + wobbleSeed) * 0.02f;
		Vector3 upDir = new Vector3(wx, 1f, wz).normalized;
		vInh = Vector3.MoveTowards(vInh, Vector3.zero, 4.5f * dt);
		rb.velocity = upDir * climbSpd + vInh * 0.25f;
		rb.MoveRotation(Quaternion.LookRotation(upDir, Vector3.forward));
		rb.angularVelocity = Vector3.zero;

		Vector3 pos = ((Component)this).transform.position;
		if (pos.y + missileLen * 0.30f >= Datum.LocalSeaY)
		{
			HasBreached = true;
			phase = Phase.SurfaceCoast;
			phaseT = 0f;
			StopBubblePlume();
			SpawnBreachSplash(new Vector3(pos.x, Datum.LocalSeaY, pos.z));
			PlaySound("slbm_breach_splash", loop: false, 1f, 80f, 5000f);
			Plugin.Log.LogInfo((object)$"[SLBM] surface breach at t={t:F2} s");
		}
	}

	private void StepSurfaceCoast(float dt)
	{
		// Coast upward clear of the water/deck with NO main engine; blow off protective shroud sideways, then ignite!
		rb.AddForce(-Physics.gravity * 0.35f, (ForceMode)5);
		float spd = Mathf.Max(15f, 24f - 8.0f * phaseT);
		UpdateCentroid();
		Vector3 toTgt = targetCentroid - ((Component)this).transform.position;
		toTgt.y = 0f;
		Vector3 horizDir = (toTgt.sqrMagnitude > 1f) ? toTgt.normalized : Vector3.forward;
		float tilt = Mathf.Lerp(0f, 0.14f, Mathf.Clamp01(phaseT / 0.95f));
		Vector3 dir = (Vector3.up + horizDir * tilt).normalized;

		rb.velocity = dir * spd + vInh * 0.2f;
		rb.MoveRotation(Quaternion.LookRotation(dir));
		rb.angularVelocity = Vector3.zero;

		if (!shroudJettisoned && phaseT >= 0.42f)
		{
			JettisonLaunchShroud();
		}

		if (phaseT >= 1.05f)
		{
			phase = Phase.MainBoost;
			phaseT = 0f;
			curBoostSpd = Mathf.Clamp(rb.velocity.magnitude, 14f, 26f);
			IgniteMainStage();
		}
	}

	private void IgniteMainStage()
	{
		PlaySound("slbm_main_ignite", loop: false, 1f, 100f, 8000f);
		motorSrc = PlaySound("motor_rocket_heavy", loop: true, 0.95f, 90f, 7500f);

		// Activate real cloned vanilla Tusko-B rocket flame & Datum-safe TrailEmitter!
		if ((Object)(object)vanillaFx != (Object)null)
		{
			vanillaFx.SetActive(true);
			foreach (ParticleSystem ps in vanillaFx.GetComponentsInChildren<ParticleSystem>(true))
			{
				ps.Play(true);
			}
			foreach (TrailEmitter te in vanillaFx.GetComponentsInChildren<TrailEmitter>(true))
			{
				te.rb = rb;
				try
				{
					R.Set(te, "emitLifetime", 75f);
				}
				catch
				{
				}
				te.enabled = true;
				te.StartTrail();
			}
			foreach (Light l in vanillaFx.GetComponentsInChildren<Light>(true))
			{
				l.enabled = true;
			}
		}

		// Add warm nozzle light glow
		try
		{
			GameObject glowGo = new GameObject("SLBM_glow");
			glowGo.transform.SetParent(((Component)this).transform, false);
			glowGo.transform.localPosition = new Vector3(0f, 0f, -tailOffset - 2.5f);
			flameGlow = glowGo.AddComponent<Light>();
			flameGlow.type = (LightType)2;
			flameGlow.color = new Color(1f, 0.72f, 0.35f);
			flameGlow.range = 110f;
			flameGlow.intensity = 6f;
			flameGlow.shadows = (LightShadows)0;
		}
		catch
		{
		}

		Plugin.Log.LogInfo((object)$"[SLBM] main ballistic stage ignited at y={((Component)this).transform.position.y:F1} m (target apogee {apogeeY:F0} m)");
		InitBezier(((Component)this).transform.position, targetCentroid);
	}

	private void InitBezier(Vector3 pos, Vector3 targetPos)
	{
		Vector3 flat = targetPos - pos;
		flat.y = 0f;
		float range = Mathf.Max(5000f, flat.magnitude);
		Vector3 hDir = (flat.sqrMagnitude > 1f) ? flat.normalized : Vector3.forward;
		float H = Mathf.Max(16000f, apogeeY - Datum.LocalSeaY);
		Vector3 p0 = pos;
		Vector3 p1 = pos + hDir * (range * 0.12f) + Vector3.up * (H * 1.32f);
		Vector3 p2 = targetPos - hDir * (range * 0.25f) + Vector3.up * (H * 1.15f);
		Vector3 p3 = targetPos;
		bzP0 = p0.ToGlobalPosition();
		bzP1 = p1.ToGlobalPosition();
		bzP2 = p2.ToGlobalPosition();
		bzP3 = p3.ToGlobalPosition();
		bzU = 0f;
		hasBezier = true;
	}

	private static void EvalBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u, out Vector3 pos, out Vector3 tangent)
	{
		float om = 1f - u;
		float om2 = om * om;
		float u2 = u * u;
		pos = om2 * om * p0 + 3f * om2 * u * p1 + 3f * om * u2 * p2 + u2 * u * p3;
		tangent = 3f * om2 * (p1 - p0) + 6f * om * u * (p2 - p1) + 3f * u2 * (p3 - p2);
	}

	private void StepMainBoost(float dt)
	{
		rb.AddForce(-Physics.gravity, (ForceMode)5);
		UpdateCentroid();

		Vector3 pos = ((Component)this).transform.position;
		Vector3 toTgt = targetCentroid - pos;
		Vector3 flat = toTgt;
		flat.y = 0f;
		float hDist = flat.magnitude;
		float prog = Mathf.Clamp01(1f - hDist / Mathf.Max(4000f, initialRange));

		if (prog >= 0.48f || pos.y >= apogeeY * 0.94f)
		{
			passedApogee = true;
		}

		// Realistic multi-stage 40-ton SLBM acceleration:
		// 0..4s: slow heavy liftoff (18->28 m/s^2, ~2G), 4..18s: stage 1/2 buildup (28->68 m/s^2), 18s+: upper stage (68->92 m/s^2)
		float stageAcc;
		if (phaseT < 4f)
		{
			stageAcc = Mathf.Lerp(18f, 28f, phaseT / 4f);
		}
		else if (phaseT < 18f)
		{
			stageAcc = Mathf.Lerp(28f, 68f, (phaseT - 4f) / 14f);
		}
		else
		{
			stageAcc = Mathf.Lerp(68f, 92f, Mathf.Clamp01((phaseT - 18f) / 14f));
		}
		curBoostSpd = Mathf.MoveTowards(curBoostSpd, maxBoostSpeed, stageAcc * dt);
		float wantSpd = curBoostSpd;

		if (!hasBezier)
		{
			InitBezier(pos, targetCentroid);
		}
		Vector3 p0 = bzP0.ToLocalPosition();
		Vector3 p1 = bzP1.ToLocalPosition();
		Vector3 p2 = bzP2.ToLocalPosition();
		Vector3 p3 = targetCentroid;
		bzP3 = p3.ToGlobalPosition();
		EvalBezier(p0, p1, p2, p3, bzU, out _, out Vector3 tan);
		float du = (wantSpd * dt) / Mathf.Max(100f, tan.magnitude);
		bzU = Mathf.Clamp01(bzU + du);
		EvalBezier(p0, p1, p2, p3, bzU, out Vector3 curvePos, out Vector3 curveTan);
		if (bzU >= 0.48f)
		{
			passedApogee = true;
		}
		Vector3 toCurve = curvePos - pos;
		Vector3 corr = Vector3.ClampMagnitude(toCurve * 1.8f, wantSpd * 0.45f);
		Vector3 dir = (curveTan.normalized * wantSpd + corr).normalized;
		rb.velocity = dir * wantSpd;
		rb.MoveRotation(Quaternion.LookRotation(dir));
		rb.angularVelocity = Vector3.zero;

		if ((Object)(object)flameGlow != (Object)null)
		{
			flameGlow.intensity = Mathf.Lerp(4.2f, 7.2f, Mathf.PerlinNoise(Time.time * 24f, 0.7f));
		}

		// Trigger MIRV separation on the descending diagonal leg (bzU >= 0.62f, already aimed diagonally at target)
		bool readyToSplit = (bzU >= 0.62f && phaseT > 5f)
			|| (hDist <= 3800f && phaseT > 4.0f)
			|| (phaseT > 70f);

		if (readyToSplit)
		{
			BeginSeparation();
		}
	}

	private void BeginSeparation()
	{
		phase = Phase.Separating;
		phaseT = 0f;

		// Cut main stage exhaust & motor loop cleanly
		if ((Object)(object)vanillaFx != (Object)null)
		{
			foreach (TrailEmitter te in vanillaFx.GetComponentsInChildren<TrailEmitter>(true))
			{
				te.StopTrail();
				te.enabled = false;
			}
			foreach (ParticleSystem ps in vanillaFx.GetComponentsInChildren<ParticleSystem>(true))
			{
				ps.Stop(true, (ParticleSystemStopBehavior)1);
			}
			foreach (Light l in vanillaFx.GetComponentsInChildren<Light>(true))
			{
				l.enabled = false;
			}
		}
		if ((Object)(object)flameGlow != (Object)null)
		{
			Object.Destroy((Object)(object)((Component)flameGlow).gameObject);
			flameGlow = null;
		}
		if ((Object)(object)motorSrc != (Object)null)
		{
			motorSrc.Stop();
		}

		PlaySound("slbm_mirv_sep", loop: false, 1f, 80f, 6000f);
		SpawnSepFlash(((Component)this).transform.position);
		JettisonDebris();
		plans = BuildMirvPlan();
		spawnedCount = 0;
		nextSpawnAt = Time.time + 0.05f;

		Plugin.Log.LogInfo((object)$"[SLBM] MIRV separation at alt={((Component)this).transform.position.y:F0} m, deploying {WarheadCount} warheads ({(isNuclear ? "NUCLEAR" : "CONV")})");
		if ((Object)(object)ownerUnit != (Object)null && ownerUnit is Aircraft ac && GameManager.IsLocalAircraft(ac))
		{
			Plugin.Report(isNuclear ? "BL-94N MIRV SEPARATION - 10 NUCLEAR WARHEADS DEPLOYED" : "BL-94 MIRV SEPARATION - 10 WARHEADS DEPLOYED", 4f);
		}
	}

	private void StepSeparating(float dt)
	{
		rb.AddForce(-Physics.gravity * 0.5f, (ForceMode)5);
		if (rb.velocity.sqrMagnitude > 1f)
		{
			rb.MoveRotation(Quaternion.LookRotation(rb.velocity.normalized));
		}

		while (spawnedCount < WarheadCount && Time.time >= nextSpawnAt)
		{
			SpawnOneWarhead(spawnedCount);
			spawnedCount++;
			nextSpawnAt = Time.time + 0.06f;
		}

		if (spawnedCount >= WarheadCount && phaseT > 1.3f)
		{
			phase = Phase.Done;
			try
			{
				if ((Object)(object)ms != (Object)null && ms.IsServer && !((Unit)ms).disabled)
				{
					((Unit)ms).Networkdisabled = true;
				}
			}
			catch
			{
			}
			Object.Destroy((Object)(object)((Component)this).gameObject, 1.5f);
		}
	}

	private WarheadPlan[] BuildMirvPlan()
	{
		WarheadPlan[] res = new WarheadPlan[WarheadCount];
		List<Unit> living = new List<Unit>();
		for (int i = 0; i < selectedTargets.Count; i++)
		{
			if ((Object)(object)selectedTargets[i] != (Object)null && !selectedTargets[i].disabled)
			{
				living.Add(selectedTargets[i]);
			}
		}

		FactionHQ myHq = ((Object)(object)ms != (Object)null) ? ((Unit)ms).NetworkHQ : (((Object)(object)ownerUnit != (Object)null) ? ownerUnit.NetworkHQ : null);

		// 1 minor grid square on Nuclear Option map = 1000 m x 1000 m -> 3x3 squares = 3000 m x 3000 m (radius 1500 m)
		const float CoverageRadius = 1500f;

		if (living.Count == 1)
		{
			// 1 target selected: Warhead #0 hits primary; remaining warheads home onto closest GROUND/SHIP enemies within 1500 m (3x3 grid squares),
			// and any leftover warheads blanket the 3x3 grid square (250..1450 m)!
			Unit primary = living[0];
			Vector3 pPos = ((Component)primary).transform.position;
			res[0] = new WarheadPlan { target = (primary is Aircraft) ? null : primary, point = pPos, usePoint = true };

			List<Unit> nearby = FindNearbySurfaceEnemies(pPos, primary, myHq, CoverageRadius);
			int idx = 1;
			for (int j = 0; j < nearby.Count && idx < WarheadCount; j++, idx++)
			{
				res[idx] = new WarheadPlan
				{
					target = nearby[j],
					point = ((Component)nearby[j]).transform.position,
					usePoint = true
				};
			}

			int rem = WarheadCount - idx;
			for (int k = 0; k < rem; k++, idx++)
			{
				float ang = (float)k * (float)Math.PI * 2f / (float)Mathf.Max(1, rem) + 0.25f;
				float rad = (k < 4) ? Random.Range(280f, 680f) : Random.Range(880f, 1450f);
				Vector3 pt = pPos + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
				pt.y = SampleGroundY(pt, pPos.y);
				res[idx] = new WarheadPlan { target = null, point = pt, usePoint = true };
			}
		}
		else if (living.Count >= 2)
		{
			// 2..10 targets selected: first K warheads hit the exact K selected targets;
			// remaining warheads home onto any other surface enemies within 1500 m (3x3 grid squares), or blanket the area!
			int k = Mathf.Min(living.Count, WarheadCount);
			HashSet<Unit> used = new HashSet<Unit>();
			for (int i = 0; i < k; i++)
			{
				Unit u = living[i];
				used.Add(u);
				Vector3 upos = ((Component)u).transform.position;
				res[i] = new WarheadPlan
				{
					target = (u is Aircraft) ? null : u,
					point = upos,
					usePoint = true
				};
			}
			List<Unit> extraEnemies = new List<Unit>();
			foreach (Unit ne in FindNearbySurfaceEnemies(targetCentroid, null, myHq, CoverageRadius))
			{
				if (used.Add(ne))
				{
					extraEnemies.Add(ne);
				}
			}
			int eIdx = 0;
			int remStart = k + Mathf.Min(extraEnemies.Count, WarheadCount - k);
			int remTotal = Mathf.Max(1, WarheadCount - remStart);
			for (int i = k; i < WarheadCount; i++)
			{
				if (eIdx < extraEnemies.Count)
				{
					Unit eu = extraEnemies[eIdx++];
					res[i] = new WarheadPlan { target = eu, point = ((Component)eu).transform.position, usePoint = true };
				}
				else
				{
					int rk = i - remStart;
					float ang = (float)rk * (float)Math.PI * 2f / (float)remTotal + 0.4f;
					float rad = (rk < 3) ? Random.Range(320f, 720f) : Random.Range(900f, 1420f);
					Vector3 pt = targetCentroid + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
					pt.y = SampleGroundY(pt, targetCentroid.y);
					res[i] = new WarheadPlan { target = null, point = pt, usePoint = true };
				}
			}
		}
		else
		{
			// Untargeted launch: 3x3 grid square carpet pattern around fallbackAimPoint
			for (int i = 0; i < WarheadCount; i++)
			{
				float ang = (float)i * (float)Math.PI * 2f / (float)WarheadCount;
				float rad = (i == 0) ? 0f : ((i <= 4) ? 550f : 1320f);
				Vector3 pt = fallbackAimPoint + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
				pt.y = SampleGroundY(pt, Datum.LocalSeaY);
				res[i] = new WarheadPlan { target = null, point = pt, usePoint = true };
			}
		}

		return res;
	}

	private static List<Unit> FindNearbySurfaceEnemies(Vector3 center, Unit exclude, FactionHQ myHq, float radius)
	{
		List<Unit> found = new List<Unit>();
		try
		{
			List<Unit> raw = new List<Unit>();
			BattlefieldGrid.GetUnitsInRangeNonAlloc(center.ToGlobalPosition(), radius, raw);
			for (int i = 0; i < raw.Count; i++)
			{
				Unit u = raw[i];
				if ((Object)(object)u == (Object)null || (Object)(object)u == (Object)(object)exclude || u.disabled)
				{
					continue;
				}
				if ((Object)(object)myHq != (Object)null && (Object)(object)u.NetworkHQ == (Object)(object)myHq)
				{
					continue;
				}
				// Strictly surface/ground/ship targets only (NEVER airborne aircraft or missiles!)
				if (u is Scenery || u is Missile || u is Aircraft || u.speed > 35f)
				{
					continue;
				}
				if (Vector3.Distance(((Component)u).transform.position, center) <= radius)
				{
					found.Add(u);
				}
			}
			found.Sort((Unit a, Unit b) =>
				(((Component)a).transform.position - center).sqrMagnitude.CompareTo(
				(((Component)b).transform.position - center).sqrMagnitude));
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("slbm nearby scan: " + ex.Message);
		}
		return found;
	}

	private static float SampleGroundY(Vector3 xz, float fallbackY)
	{
		try
		{
			RaycastHit[] hits = Physics.RaycastAll(new Vector3(xz.x, 4000f, xz.z), Vector3.down, 8000f, -1, (QueryTriggerInteraction)1);
			float best = Datum.LocalSeaY;
			for (int i = 0; i < hits.Length; i++)
			{
				if ((Object)(object)hits[i].collider != (Object)null && (Object)(object)hits[i].collider.attachedRigidbody == (Object)null && hits[i].point.y > best)
				{
					best = hits[i].point.y;
				}
			}
			return best;
		}
		catch
		{
			return Mathf.Max(fallbackY, Datum.LocalSeaY);
		}
	}

	private void SpawnOneWarhead(int index)
	{
		if ((Object)(object)warheadPrefab == (Object)null || (Object)(object)ms == (Object)null || !ms.IsServer)
		{
			return;
		}
		try
		{
			WarheadPlan plan = plans[index];
			float ang = (float)index * (float)Math.PI * 2f / (float)WarheadCount;
			Transform tr = ((Component)this).transform;
			Vector3 radial = tr.right * Mathf.Cos(ang) + tr.up * Mathf.Sin(ang);
			Vector3 spawnPos = tr.position + radial * 1.15f + tr.forward * 1.2f;
			Vector3 initVel = rb.velocity * 0.96f + radial * Random.Range(14f, 24f) + tr.forward * Random.Range(-6f, 10f);
			Quaternion rot = (initVel.sqrMagnitude > 1f) ? Quaternion.LookRotation(initVel.normalized) : tr.rotation;

			// Spawn relative to parent missile so startOffsetFromOwner is small, then IMMEDIATELY assign player's submarine as ownerID for full kill credit & notifications!
			Missile child = NetworkSceneSingleton<Spawner>.i.SpawnMissile(warheadPrefab, spawnPos, rot, initVel, plan.target, (Unit)(object)ms);
			if ((Object)(object)child != (Object)null)
			{
				if ((Object)(object)ownerUnit != (Object)null)
				{
					child.NetworkownerID = ownerUnit.persistentID;
				}
				child.Arm();
				MirvWarhead rv = ((Component)child).GetComponent<MirvWarhead>();
				if ((Object)(object)rv != (Object)null)
				{
					rv.Assign(plan.target, plan.point, plan.usePoint, ownerUnit);
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("mirv spawn: " + ex.Message);
		}
	}

	private void JettisonDebris()
	{
		try
		{
			if ((Object)(object)fairingL == (Object)null)
			{
				fairingL = ProcMesh.FairingHalf("LV_fairing_L", missileLen * 0.28f, missileDiam * 1.02f, left: true);
				fairingR = ProcMesh.FairingHalf("LV_fairing_R", missileLen * 0.28f, missileDiam * 1.02f, left: false);
				debrisCone = ProcMesh.Build("LV_decoy_mesh", ProcMesh.MakeShape(1.1f, 0.32f, ProcMesh.Style.Shell));
			}

			Transform tr = ((Component)this).transform;
			Material matShell = ProcMesh.Paint(new Color(0.22f, 0.24f, 0.23f), 0.3f);
			Material matDark = ProcMesh.Paint(new Color(0.12f, 0.13f, 0.14f), 0.2f);

			for (int side = 0; side < 2; side++)
			{
				GameObject go = new GameObject("SLBM_fairing_" + side);
				go.layer = PhysicsLayers.IgnoreCollisions;
				Vector3 kickDir = (side == 0 ? tr.right : -tr.right);
				go.transform.position = tr.position + tr.forward * (missileLen * 0.35f) + kickDir * 0.7f;
				go.transform.rotation = tr.rotation;
				go.AddComponent<MeshFilter>().sharedMesh = (side == 0) ? fairingL : fairingR;
				((Renderer)go.AddComponent<MeshRenderer>()).sharedMaterial = matShell;
				Rigidbody drb = go.AddComponent<Rigidbody>();
				drb.velocity = rb.velocity * 0.92f + kickDir * Random.Range(28f, 45f);
				drb.angularVelocity = Random.onUnitSphere * Random.Range(3f, 7f);
				drb.drag = 0.08f;
				Object.Destroy((Object)(object)go, 22f);
			}

			for (int i = 0; i < 6; i++)
			{
				GameObject go = new GameObject("SLBM_debris_" + i);
				go.layer = PhysicsLayers.IgnoreCollisions;
				float ang = (float)i * (float)Math.PI * 2f / 6f + 0.4f;
				Vector3 kickDir = tr.right * Mathf.Cos(ang) + tr.up * Mathf.Sin(ang);
				go.transform.position = tr.position + kickDir * 0.8f - tr.forward * Random.Range(0f, 1.5f);
				go.transform.rotation = Random.rotation;
				go.AddComponent<MeshFilter>().sharedMesh = debrisCone;
				((Renderer)go.AddComponent<MeshRenderer>()).sharedMaterial = (i % 2 == 0) ? matDark : matShell;
				Rigidbody drb = go.AddComponent<Rigidbody>();
				drb.velocity = rb.velocity * Random.Range(0.86f, 0.95f) + kickDir * Random.Range(18f, 52f);
				drb.angularVelocity = Random.onUnitSphere * Random.Range(5f, 14f);
				drb.drag = 0.12f;
				Object.Destroy((Object)(object)go, 20f);
			}
		}
		catch
		{
		}
	}

	private bool IsOwnFx(Transform tr)
	{
		if ((Object)(object)vanillaFx != (Object)null && tr.IsChildOf(vanillaFx.transform))
		{
			return true;
		}
		return ((Object)tr).name.StartsWith("SLBM_");
	}

	private void CutDonorFx()
	{
		try
		{
			// Permanently kill donor MLRS TrailEmitters & ParticleSystems (prevents phantom smoke trails!)
			TrailEmitter[] tes = ((Component)this).GetComponentsInChildren<TrailEmitter>(true);
			foreach (TrailEmitter te in tes)
			{
				if (!IsOwnFx(((Component)te).transform))
				{
					te.StopTrail();
					te.enabled = false;
				}
			}
			ParticleSystem[] ps = ((Component)this).GetComponentsInChildren<ParticleSystem>(true);
			foreach (ParticleSystem p in ps)
			{
				if (!IsOwnFx(((Component)p).transform))
				{
					p.Stop(true, (ParticleSystemStopBehavior)0);
				}
			}
			TrailRenderer[] trs = ((Component)this).GetComponentsInChildren<TrailRenderer>(true);
			foreach (TrailRenderer tr in trs)
			{
				if (!IsOwnFx(((Component)tr).transform))
				{
					tr.emitting = false;
					tr.enabled = false;
				}
			}
		}
		catch
		{
		}
	}

	private AudioSource PlaySound(string clip, bool loop, float vol, float minD, float maxD)
	{
		try
		{
			AudioClip c = string.IsNullOrEmpty(clip) ? null : Plugin.Clip(clip.Split('|', StringSplitOptions.None));
			if ((Object)(object)c == (Object)null)
			{
				return null;
			}
			AudioSource a = ((Component)this).gameObject.AddComponent<AudioSource>();
			Plugin.Route(a);
			a.clip = c;
			a.loop = loop;
			a.spatialBlend = 1f;
			a.minDistance = minD;
			a.maxDistance = maxD;
			a.volume = vol;
			a.dopplerLevel = loop ? 0.8f : 0.3f;
			a.rolloffMode = (AudioRolloffMode)0;
			a.Play();
			return a;
		}
		catch
		{
			return null;
		}
	}

	private void StartBubblePlume()
	{
		try
		{
			GameObject go = new GameObject("SLBM_bubbles")
			{
				layer = ((Component)this).gameObject.layer
			};
			go.transform.SetParent(((Component)this).transform, false);
			go.transform.localPosition = new Vector3(0f, 0f, -tailOffset * 0.85f);
			bubblePlume = go.AddComponent<ParticleSystem>();
			bubblePlume.Stop(true, (ParticleSystemStopBehavior)0);

			ParticleSystem.MainModule main = bubblePlume.main;
			main.loop = true;
			main.playOnAwake = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 4.0f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 8f);
			main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 3.0f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.96f, 1f, 0.72f), new Color(0.72f, 0.88f, 0.96f, 0.48f));
			main.simulationSpace = (ParticleSystemSimulationSpace)2;
			main.customSimulationSpace = Datum.origin;
			main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.45f);
			main.maxParticles = 2500;

			ParticleSystem.EmissionModule em = bubblePlume.emission;
			em.rateOverTime = new ParticleSystem.MinMaxCurve(120f);

			ParticleSystem.ShapeModule sh = bubblePlume.shape;
			sh.enabled = true;
			sh.shapeType = (ParticleSystemShapeType)0;
			sh.radius = missileDiam * 0.65f;

			ParticleSystem.SizeOverLifetimeModule sz = bubblePlume.sizeOverLifetime;
			sz.enabled = true;
			sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe[2]
			{
				new Keyframe(0f, 0.6f),
				new Keyframe(1f, 2.5f)
			}));

			ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
			((Renderer)pr).sharedMaterial = AtlasBooster.SmokeMat();
			((Renderer)pr).shadowCastingMode = (ShadowCastingMode)0;
			((Renderer)pr).receiveShadows = false;
			bubblePlume.Play();
		}
		catch
		{
		}
	}

	private void StopBubblePlume()
	{
		if ((Object)(object)bubblePlume != (Object)null)
		{
			bubblePlume.transform.SetParent(Datum.origin, true);
			bubblePlume.Stop(false, (ParticleSystemStopBehavior)1);
			Object.Destroy((Object)(object)((Component)bubblePlume).gameObject, 5f);
			bubblePlume = null;
		}
	}

	private static void SpawnBreachSplash(Vector3 at)
	{
		try
		{
			GameObject go = new GameObject("SLBM_splash");
			go.transform.SetParent(Datum.origin, false);
			go.transform.position = at;
			ParticleSystem ps = go.AddComponent<ParticleSystem>();
			ps.Stop(true, (ParticleSystemStopBehavior)0);

			ParticleSystem.MainModule main = ps.main;
			main.duration = 0.6f;
			main.loop = false;
			main.playOnAwake = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 46f);
			main.startSize = new ParticleSystem.MinMaxCurve(2.8f, 6.8f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.98f, 1f, 0.85f), new Color(0.80f, 0.90f, 0.95f, 0.55f));
			main.simulationSpace = (ParticleSystemSimulationSpace)2;
			main.customSimulationSpace = Datum.origin;
			main.gravityModifier = new ParticleSystem.MinMaxCurve(2.2f);
			main.maxParticles = 400;

			ParticleSystem.EmissionModule em = ps.emission;
			em.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
			em.SetBursts(new ParticleSystem.Burst[1] { new ParticleSystem.Burst(0f, 180) });

			ParticleSystem.ShapeModule sh = ps.shape;
			sh.enabled = true;
			sh.shapeType = (ParticleSystemShapeType)4;
			sh.angle = 32f;
			sh.radius = 2.6f;
			go.transform.rotation = Quaternion.LookRotation(Vector3.up);

			ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
			col.enabled = true;
			Gradient g = new Gradient();
			g.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(new Color(0.85f, 0.92f, 0.96f), 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(0.88f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
			col.color = new ParticleSystem.MinMaxGradient(g);

			ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
			((Renderer)pr).sharedMaterial = AtlasBooster.SmokeMat();
			((Renderer)pr).shadowCastingMode = (ShadowCastingMode)0;
			((Renderer)pr).receiveShadows = false;
			ps.Play();
			Object.Destroy((Object)(object)go, 5f);
		}
		catch
		{
		}
	}

	private static void SpawnGasPuff(Vector3 at)
	{
		try
		{
			GameObject go = new GameObject("SLBM_gaspuff");
			go.transform.SetParent(Datum.origin, false);
			go.transform.position = at;
			ParticleSystem ps = go.AddComponent<ParticleSystem>();
			ps.Stop(true, (ParticleSystemStopBehavior)0);

			ParticleSystem.MainModule main = ps.main;
			main.duration = 0.4f;
			main.loop = false;
			main.playOnAwake = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 22f);
			main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.93f, 0.94f, 0.78f), new Color(0.78f, 0.80f, 0.82f, 0.45f));
			main.simulationSpace = (ParticleSystemSimulationSpace)2;
			main.customSimulationSpace = Datum.origin;
			main.maxParticles = 160;

			ParticleSystem.EmissionModule em = ps.emission;
			em.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
			em.SetBursts(new ParticleSystem.Burst[1] { new ParticleSystem.Burst(0f, 70) });

			ParticleSystem.ShapeModule sh = ps.shape;
			sh.enabled = true;
			sh.shapeType = (ParticleSystemShapeType)0;
			sh.radius = 1.6f;

			ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
			((Renderer)pr).sharedMaterial = AtlasBooster.SmokeMat();
			((Renderer)pr).shadowCastingMode = (ShadowCastingMode)0;
			((Renderer)pr).receiveShadows = false;
			ps.Play();
			Object.Destroy((Object)(object)go, 5f);
		}
		catch
		{
		}
	}

	private static void SpawnSepFlash(Vector3 at)
	{
		try
		{
			GameObject go = new GameObject("SLBM_sepflash");
			go.transform.SetParent(Datum.origin, false);
			go.transform.position = at;
			ParticleSystem ps = go.AddComponent<ParticleSystem>();
			ps.Stop(true, (ParticleSystemStopBehavior)0);

			ParticleSystem.MainModule main = ps.main;
			main.duration = 0.25f;
			main.loop = false;
			main.playOnAwake = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(20f, 55f);
			main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.96f, 0.98f, 1f, 0.85f), new Color(0.85f, 0.88f, 0.92f, 0.5f));
			main.simulationSpace = (ParticleSystemSimulationSpace)2;
			main.customSimulationSpace = Datum.origin;
			main.maxParticles = 120;

			ParticleSystem.EmissionModule em = ps.emission;
			em.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
			em.SetBursts(new ParticleSystem.Burst[1] { new ParticleSystem.Burst(0f, 60) });

			ParticleSystem.ShapeModule sh = ps.shape;
			sh.enabled = true;
			sh.shapeType = (ParticleSystemShapeType)0;
			sh.radius = 1.4f;

			ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
			((Renderer)pr).sharedMaterial = AtlasBooster.SmokeMat();
			((Renderer)pr).shadowCastingMode = (ShadowCastingMode)0;
			((Renderer)pr).receiveShadows = false;
			ps.Play();
			Object.Destroy((Object)(object)go, 3f);
		}
		catch
		{
		}
	}

	private void OnDestroy()
	{
		StopBubblePlume();
	}
}
