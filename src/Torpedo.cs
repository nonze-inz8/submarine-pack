using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public class Torpedo : MonoBehaviour
{
	public float speed = 26f;

	public float range = 25000f;

	public float tail = 3.6f;

	public string soundClip = "torpedo_launch";

	public float runDepth = 6f;

	public float sprintSpeed;

	public float sprintRange = 4000f;

	public float turnRateMul = 1f;

	public bool isNuclear;

	public bool isSupercavitating;

	public bool airDropped;

	public float wakeLocalZ = float.NaN;

	private Rigidbody rb;

	private Missile ms;

	private float t;

	private float run;

	private float v0 = 15f;

	private float curSpeed;

	private bool kicked;

	private bool ended;

	private bool sprinting;

	private ParticleSystem wake;

	private AudioSource motor;

	private Vector3 avoidDir;

	private float avoidUntil;

	private float nextProbe;

	private float floorY = float.NegativeInfinity;

	private Transform guide;

	private float travelled;

	private float heading;

	private float ordered;

	private bool free;

	private readonly RaycastHit[] nearHits = new RaycastHit[16];

	private readonly List<Collider> contacts = new List<Collider>();

	private Unit previous;

	public float orderedSpeed;

	private float curVertSpeed;

	private float desiredDepth = 16f;

	private int avoidSide;

	private Transform[] rotors;

	private readonly List<GlobalPosition> routeWaypoints = new List<GlobalPosition>();

	private int routeIdx;

	private Unit routeTarget;

	private GlobalPosition routeGoalGPos;

	private const int GridN = 52;

	private readonly float[] gridDepth = new float[GridN * GridN];

	private readonly bool[] nearShore = new bool[GridN * GridN];

	private int scanCursor;

	private GlobalPosition gridOriginGPos;

	private float gridCellSize = 300f;

	private int startGx;

	private int startGz;

	private int goalGx;

	private int goalGz;

	private bool routeFailed;

	private float planHoldHeading;

	public bool RoutePlanning { get; private set; }

	public float RouteProgress { get; private set; }

	public int RouteCount => routeWaypoints.Count;

	public int RouteIndex => routeIdx;

	public IReadOnlyList<GlobalPosition> RouteWaypoints => routeWaypoints;

	public float MaxSafeDepth { get; private set; } = 320f;

	public float EffectiveDepth => Mathf.Min(desiredDepth, MaxSafeDepth);

	public bool Manual { get; private set; }

	public float MaxSpeed => speed;

	public bool Loitering => isNuclear && orderedSpeed < 0.5f;

	public Unit LockedTarget => TargetUnit();

	public float SpeedKnots => curSpeed * 1.943844f;

	public float OrderedKnots => orderedSpeed * 1.943844f;

	public float CurrentDepth => Mathf.Max(0f, Datum.LocalSeaY - transform.position.y);

	public float HeadingDeg => transform.eulerAngles.y;

	public float Ordered => isNuclear ? desiredDepth : (Manual ? ordered : runDepth);

	public string Label => (ms && ms.definition) ? ms.definition.unitName : "TORPEDO";

	public bool Available(Aircraft ship)
	{
		return isNuclear && ms && ms.LocalSim && !ms.disabled && !ended && free && ms.ownerID.TryGetUnit(out var unit) && unit == ship;
	}

	public string Telemetry()
	{
		string state = Loitering ? "HOLD" : (Manual ? "MAN" : "AUTO");
		return $"{Label}  |  {state}  |  SPD {SpeedKnots:0} KT (SET {OrderedKnots:0})  |  DEPTH {CurrentDepth:0.0} M (SET {Ordered:0} M)  |  HDG {HeadingDeg:000}°";
	}

	public void OrderSpeedKnots(float kt)
	{
		float maxKt = speed * 1.943844f;
		orderedSpeed = Mathf.Clamp(kt, 0f, maxKt) / 1.943844f;
	}

	public void ToggleHold()
	{
		if (!isNuclear)
		{
			return;
		}
		if (Loitering)
		{
			orderedSpeed = speed * 0.5f;
		}
		else
		{
			orderedSpeed = 0f;
			ManualOn();
		}
	}

	public void LockTarget(Unit u)
	{
		if (!ms || !u || u.disabled)
		{
			return;
		}
		try
		{
			ms.SetTarget(u);
			R.Set(ms, "target", u);
		}
		catch
		{
		}
		Manual = false;
		avoidUntil = 0f;
		nextProbe = 0f;
		if (isNuclear && Loitering)
		{
			orderedSpeed = speed;
		}
		if (isNuclear)
		{
			RequestRoutePlan(u);
		}
	}

	public void ClearTarget()
	{
		if (!ms)
		{
			return;
		}
		try
		{
			ms.SetTarget(null);
			R.Set(ms, "target", null);
		}
		catch
		{
		}
		routeTarget = null;
		routeWaypoints.Clear();
		routeIdx = 0;
		RoutePlanning = false;
		RouteProgress = 0f;
		routeFailed = false;
	}

	public void ManualDetonate()
	{
		if (ended)
		{
			return;
		}
		ended = true;
		SelfDestruct();
	}

	public void DetonateOnDecoy()
	{
		if (ended)
		{
			return;
		}
		ended = true;
		SelfDestruct();
	}

	private void ManualOn()
	{
		if (!Manual)
		{
			Manual = true;
			heading = transform.eulerAngles.y;
			if (!isNuclear)
			{
				ordered = Mathf.Clamp(Datum.LocalSeaY - transform.position.y, 2f, 320f);
			}
		}
	}

	public void SwitchMode()
	{
		if (Manual)
		{
			Manual = false;
			avoidUntil = 0f;
			avoidSide = 0;
			nextProbe = 0f;
			if (isNuclear)
			{
				RequestRoutePlan(TargetUnit());
			}
		}
		else
		{
			ManualOn();
			RoutePlanning = false;
		}
	}

	public void OrderDepth(float metres)
	{
		if (isNuclear)
		{
			// Keep AUTO mode active while adjusting depth!
			desiredDepth = Mathf.Clamp(metres, 2f, 320f);
		}
		else
		{
			ManualOn();
			ordered = Mathf.Clamp(metres, 2f, MaxSafeDepth);
		}
	}

	public void Steer(float x, float y, float dt)
	{
		if (Mathf.Abs(x) > 0.01f)
		{
			ManualOn();
			heading = Mathf.Repeat(heading + x * 42f * dt, 360f);
		}
		if (Mathf.Abs(y) > 0.01f)
		{
			OrderDepth((isNuclear ? desiredDepth : ordered) + y * dt * 12f);
		}
	}

	public void Point(Vector3 dir)
	{
		ManualOn();
		if (dir.x * dir.x + dir.z * dir.z > 0.001f)
		{
			heading = Mathf.Atan2(dir.x, dir.z) * 57.29578f;
		}
		OrderDepth(Datum.LocalSeaY - transform.position.y - dir.y * 90f);
	}

	public void ActivateAirDrop(Vector3 entryVelocity)
	{
		airDropped = true;
		enabled = true;
		rb = GetComponent<Rigidbody>();
		ms = GetComponent<Missile>();
		ended = false;
		Manual = false;
		free = true;
		kicked = true;
		t = 1.35f;
		run = 0f;
		Vector3 flat = Vector3.ProjectOnPlane(entryVelocity, Vector3.up);
		if (flat.sqrMagnitude < 0.1f)
		{
			flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
		}
		if (flat.sqrMagnitude < 0.01f)
		{
			flat = Vector3.forward;
		}
		flat.Normalize();
		curSpeed = Mathf.Clamp(entryVelocity.magnitude * 0.18f, 18f, speed);
		v0 = curSpeed;
		if (rb)
		{
			rb.useGravity = false;
			rb.drag = 0f;
			rb.angularDrag = 0f;
			rb.angularVelocity = Vector3.zero;
			rb.position = new Vector3(rb.position.x, Mathf.Min(rb.position.y, Datum.LocalSeaY - 1.6f), rb.position.z);
			rb.velocity = flat * curSpeed + Vector3.down * 2.5f;
			rb.rotation = Quaternion.LookRotation(rb.velocity.normalized, Vector3.up);
		}
		CutDonorFx();
		SetupUnderwaterAudio(playTubePop: false);
		StartWake();
	}

	private void OnDisable()
	{
		TubeLink.Drop(this);
	}

	private void ExitTube(float dt)
	{
		if (!guide && ms.ownerID.TryGetUnit(out var src) && src && src.TryGetComponent<SubController>(out var ship))
		{
			float best = float.MaxValue;
			for (int i = 0; i < ship.torpDoors.Length; i++)
			{
				Transform pt = ship.Socket(i, tube: true);
				if (pt)
				{
					float error = (pt.position - pt.forward * (tail + 0.18f) - rb.position).sqrMagnitude;
					if (ship.torpDoorT != null && i < ship.torpDoorT.Length && ship.torpDoorT[i] < 0.94f)
					{
						error += 100f;
					}
					if (error < best)
					{
						guide = pt;
						best = error;
					}
				}
			}
		}
		if (guide)
		{
			Rigidbody hull = guide.GetComponentInParent<Rigidbody>();
			float exitSpd = isSupercavitating ? 21f : 17f;
			Vector3 pos = guide.position + guide.forward * (travelled - tail - 0.18f);
			rb.position = pos;
			rb.rotation = guide.rotation;
			rb.linearVelocity = (hull ? hull.GetPointVelocity(pos) : Vector3.zero) + guide.forward * exitSpd;
			travelled += exitSpd * dt;
			if (travelled < 2f * tail + 1.6f)
			{
				return;
			}
		}
		free = true;
		curSpeed = rb.linearVelocity.magnitude;
		if (isSupercavitating)
		{
			LaunchMix.PlayClips("shkval_ignite", transform.position, Datum.origin, 0.82f, 0.72f, 45f, 2400f, 2.8f, "ASHM_Launch", "torpedo_launch");
		}
		if (isNuclear)
		{
			TubeLink.Add(this);
			if (ms.ownerID.TryGetUnit(out var u) && GameManager.GetLocalAircraft(out var ac) && ac && ac == u)
			{
				Hud.ShowWarning("Y   /   POSEIDON LINK      U   /   CYCLE", 3f);
			}
			if (!Manual)
			{
				RequestRoutePlan(TargetUnit());
			}
		}
	}

	private bool Contact(Vector3 velocity, float dt)
	{
		int count = Physics.RaycastNonAlloc(rb.position, velocity.normalized, nearHits, tail + velocity.magnitude * dt, -1, QueryTriggerInteraction.Ignore);
		for (int j = 0; j < count; j++)
		{
			RaycastHit hit = nearHits[j];
			if (hit.rigidbody == rb || !hit.collider || hit.collider.sharedMaterial == GameAssets.i.WaterMaterial)
			{
				continue;
			}
			// Ignore overhead bridge colliders when passing underwater
			if (rb.position.y < Datum.LocalSeaY - 2f && WaterNav.IsBridgeCollider(hit.collider))
			{
				continue;
			}
			if (ms.ownerID.TryGetUnit(out var owner) && owner && hit.collider.transform.IsChildOf(owner.transform))
			{
				continue;
			}
			ended = true;
			SelfDestruct();
			return true;
		}
		return false;
	}

	private void OnEnable()
	{
		rb = GetComponent<Rigidbody>();
		ms = GetComponent<Missile>();
		if (airDropped && free)
		{
			return;
		}
		t = 0f;
		run = 0f;
		curSpeed = 0f;
		kicked = false;
		free = false;
		Manual = false;
		guide = null;
		travelled = 0f;
		nextProbe = 0f;
		avoidUntil = 0f;
		floorY = float.NegativeInfinity;
		ended = false;
		sprinting = false;
		orderedSpeed = speed;
		desiredDepth = runDepth;
		ordered = runDepth;
		avoidSide = 0;
		curVertSpeed = 0f;
		MaxSafeDepth = 320f;
		RoutePlanning = false;
		RouteProgress = 0f;
		routeWaypoints.Clear();
		routeIdx = 0;
		routeTarget = null;
		scanCursor = 0;
		routeFailed = false;
		var rList = new List<Transform>();
		foreach (Transform tr in GetComponentsInChildren<Transform>(includeInactive: true))
		{
			if (tr != null && tr.name.StartsWith("Rotor"))
			{
				rList.Add(tr);
			}
		}
		rotors = rList.ToArray();
		if (rb != null)
		{
			rb.useGravity = false;
			rb.drag = 0f;
			rb.angularDrag = 0f;
		}
		IgnoreOwnerCollisions();
	}

	private void IgnoreOwnerCollisions()
	{
		try
		{
			if (ms == null || !ms.ownerID.TryGetUnit(out var owner) || owner == null)
			{
				return;
			}
			Collider[] myCols = GetComponentsInChildren<Collider>(includeInactive: true);
			Collider[] ownerCols = owner.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider mc in myCols)
			{
				if (mc == null)
				{
					continue;
				}
				foreach (Collider oc in ownerCols)
				{
					if (oc != null)
					{
						Physics.IgnoreCollision(mc, oc, ignore: true);
					}
				}
			}
		}
		catch
		{
		}
	}

	private void SetupUnderwaterAudio(bool playTubePop)
	{
		try
		{
			if (motor == null)
			{
				AudioClip val = isSupercavitating ? Plugin.Clip("motor_rocket_fast", "sub_engine") : Plugin.Clip("sub_engine", "DestroyerEngine1");
				if (val != null)
				{
					motor = gameObject.AddComponent<AudioSource>();
					Plugin.Route(motor);
					motor.clip = val;
					motor.loop = true;
					motor.pitch = isSupercavitating ? 0.68f : (isNuclear ? 1.55f : 2.15f);
					motor.volume = isSupercavitating ? 0.62f : 0.46f;
					motor.spatialBlend = 1f;
					motor.minDistance = isSupercavitating ? 28f : 15f;
					motor.maxDistance = isSupercavitating ? 1600f : 900f;
					motor.Play();
				}
			}
			if (playTubePop)
			{
				float pitch = (tail > 7f) ? 0.78f : ((tail < 2f) ? 1.14f : 0.98f);
				LaunchMix.PlayTubeFire(transform.position + transform.forward * tail, pitch);
			}
		}
		catch
		{
		}
	}

	private void Start()
	{
		if (airDropped && !free)
		{
			return;
		}
		IgnoreOwnerCollisions();
		if (ms != null)
		{
			try
			{
				R.Set(ms, "supersonicDrag", 0f);
			}
			catch
			{
			}
		}
		if (!airDropped)
		{
			CutDonorFx();
			SetupUnderwaterAudio(playTubePop: true);
			StartWake();
		}
	}

	private void CutDonorFx()
	{
		ParticleSystem[] componentsInChildren = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
		foreach (ParticleSystem val in componentsInChildren)
		{
			if (!val.name.StartsWith("AK_"))
			{
				val.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			}
		}
		TrailRenderer[] componentsInChildren2 = GetComponentsInChildren<TrailRenderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].emitting = false;
		}
		TrailEmitter[] donorTe = GetComponentsInChildren<TrailEmitter>(includeInactive: true);
		for (int i = 0; i < donorTe.Length; i++)
		{
			donorTe[i].StopTrail();
			donorTe[i].enabled = false;
		}
		Light[] componentsInChildren3 = GetComponentsInChildren<Light>(includeInactive: true);
		for (int i = 0; i < componentsInChildren3.Length; i++)
		{
			componentsInChildren3[i].enabled = false;
		}
		AudioSource[] componentsInChildren4 = GetComponentsInChildren<AudioSource>(includeInactive: true);
		foreach (AudioSource val2 in componentsInChildren4)
		{
			if (val2 != motor)
			{
				val2.volume = 0f;
				val2.Stop();
			}
		}
	}

	private void StartWake()
	{
		if (wake != null)
		{
			return;
		}
		try
		{
			GameObject val = new GameObject("AK_wake")
			{
				layer = gameObject.layer
			};
			val.transform.SetParent(transform, worldPositionStays: false);
			float wz = float.IsNaN(wakeLocalZ) ? (0f - tail) : wakeLocalZ;
			val.transform.localPosition = new Vector3(0f, 0f, wz);
			wake = val.AddComponent<ParticleSystem>();
			wake.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = wake.main;
			main.loop = true;
			main.playOnAwake = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = new ParticleSystem.MinMaxCurve(isSupercavitating ? 2.6f : 2f, isSupercavitating ? 4.8f : 4f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, isSupercavitating ? 2.4f : 1.2f);
			main.startSize = new ParticleSystem.MinMaxCurve(isSupercavitating ? 0.45f : 0.16f, isSupercavitating ? 1.35f : 0.52f);
			main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.05f);
			main.maxParticles = isSupercavitating ? 1100 : 650;
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.96f, 1f, isSupercavitating ? 0.72f : 0.55f), new Color(0.82f, 0.92f, 1f, 0.28f));
			ParticleSystem.EmissionModule emission = wake.emission;
			emission.rateOverTime = new ParticleSystem.MinMaxCurve(isSupercavitating ? 280f : 95f);
			ParticleSystem.ShapeModule shape = wake.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = isSupercavitating ? 0.48f : 0.28f;
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = wake.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient val2 = new Gradient();
			val2.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(isSupercavitating ? 0.75f : 0.58f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = new ParticleSystem.MinMaxGradient(val2);
			ParticleSystemRenderer component = val.GetComponent<ParticleSystemRenderer>();
			component.sharedMaterial = AtlasBooster.SmokeMat();
			component.shadowCastingMode = ShadowCastingMode.Off;
			wake.Play();
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("wake " + ex.Message);
		}
	}

	private Unit TargetUnit()
	{
		try
		{
			Unit u = R.Get<Unit>(ms, "target");
			if (u != null)
			{
				return u;
			}
			if (ms != null && UnitRegistry.TryGetUnit(ms.targetID, out var reg))
			{
				return reg;
			}
			return null;
		}
		catch
		{
			return null;
		}
	}

	private static bool Static(RaycastHit h)
	{
		if (h.collider != null)
		{
			return h.collider.attachedRigidbody == null;
		}
		return false;
	}

	private bool Blocked(Vector3 from, Vector3 dir, float dist)
	{
		RaycastHit[] array = Physics.RaycastAll(from, dir, dist, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			if (Static(array[i]))
			{
				return true;
			}
		}
		return false;
	}

	private float SampleSeabedY(Vector3 worldXZ)
	{
		return WaterNav.SampleSeabedY(worldXZ);
	}

	private static readonly float[] NavSteps = new float[7] { 150f, 350f, 650f, 1050f, 1550f, 2100f, 2600f };

	private float NavigableDistance(Vector3 origin, Vector3 dir, float maxDist, float minWaterDepth)
	{
		float sea = Datum.LocalSeaY;
		// Cast below surface and bridge decks so bridges are never treated as shoreline
		Vector3 lineStart = new Vector3(origin.x, sea - 5.5f, origin.z);
		for (int i = 0; i < NavSteps.Length; i++)
		{
			float d = NavSteps[i];
			if (d > maxDist)
			{
				break;
			}
			Vector3 sample = origin + dir * d;
			Vector3 lineEnd = new Vector3(sample.x, sea - 5.5f, sample.z);
			if (Physics.Linecast(lineStart, lineEnd, out RaycastHit hit, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)
				&& !WaterNav.IsBridgeCollider(hit.collider))
			{
				return hit.distance;
			}
			float bed = SampleSeabedY(sample);
			if (!float.IsNegativeInfinity(bed) && bed > sea - minWaterDepth)
			{
				return d;
			}
			lineStart = lineEnd;
		}
		return maxDist;
	}

	private static readonly float[] NavAngles = new float[14] { 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f, 80f, -80f, 100f, -100f, 125f, -125f };

	private bool FindBestChannel(Vector3 position, Vector3 goalDir, float reqDepth, float minAcceptClear, out Vector3 bestDir, out int bestSide)
	{
		float bestScore = float.NegativeInfinity;
		float bestClear = 0f;
		bestDir = goalDir;
		bestSide = avoidSide;
		for (int i = 0; i < NavAngles.Length; i++)
		{
			float ang = NavAngles[i];
			int side = (ang >= 0f) ? 1 : -1;
			Vector3 cand = Quaternion.AngleAxis(ang, Vector3.up) * goalDir;
			float clearDist = NavigableDistance(position, cand, 2600f, reqDepth);
			float score = clearDist + Vector3.Dot(cand, goalDir) * 650f + ((side == avoidSide && avoidSide != 0) ? 320f : 0f);
			if (score > bestScore)
			{
				bestScore = score;
				bestClear = clearDist;
				bestDir = cand;
				bestSide = side;
			}
		}
		return bestClear >= minAcceptClear;
	}

	private void RequestRoutePlan(Unit target)
	{
		if (!isNuclear)
		{
			return;
		}
		if (target == null || target.disabled)
		{
			RoutePlanning = false;
			RouteProgress = 0f;
			routeTarget = null;
			routeWaypoints.Clear();
			routeIdx = 0;
			routeFailed = false;
			return;
		}
		Vector3 myPos = rb ? rb.position : transform.position;
		Vector3 tgtPos = target.transform.position;
		float seaY = Datum.LocalSeaY;
		Vector3 midXZ = new Vector3((myPos.x + tgtPos.x) * 0.5f, seaY, (myPos.z + tgtPos.z) * 0.5f);
		float flatDist = Vector2.Distance(new Vector2(myPos.x, myPos.z), new Vector2(tgtPos.x, tgtPos.z));
		float span = Mathf.Clamp(flatDist * 1.65f + 7000f, 12000f, 48000f);
		gridCellSize = span / GridN;
		Vector3 originLocal = new Vector3(midXZ.x - span * 0.5f, seaY, midXZ.z - span * 0.5f);
		gridOriginGPos = originLocal.ToGlobalPosition();
		routeTarget = target;
		routeGoalGPos = tgtPos.ToGlobalPosition();
		startGx = Mathf.Clamp(Mathf.FloorToInt((myPos.x - originLocal.x) / gridCellSize), 1, GridN - 2);
		startGz = Mathf.Clamp(Mathf.FloorToInt((myPos.z - originLocal.z) / gridCellSize), 1, GridN - 2);
		goalGx = Mathf.Clamp(Mathf.FloorToInt((tgtPos.x - originLocal.x) / gridCellSize), 1, GridN - 2);
		goalGz = Mathf.Clamp(Mathf.FloorToInt((tgtPos.z - originLocal.z) / gridCellSize), 1, GridN - 2);
		scanCursor = 0;
		RoutePlanning = true;
		RouteProgress = 0f;
		routeFailed = false;
		routeWaypoints.Clear();
		routeIdx = 0;
		planHoldHeading = transform.eulerAngles.y;
		avoidUntil = 0f;
		avoidSide = 0;
	}

	private void StepRoutePlanning()
	{
		Vector3 originLocal = gridOriginGPos.ToLocalPosition();
		float seaY = Datum.LocalSeaY;
		int total = GridN * GridN;
		int end = Mathf.Min(scanCursor + 45, total);
		for (int idx = scanCursor; idx < end; idx++)
		{
			int gx = idx % GridN;
			int gz = idx / GridN;
			float wx = originLocal.x + (gx + 0.5f) * gridCellSize;
			float wz = originLocal.z + (gz + 0.5f) * gridCellSize;
			float bed = SampleSeabedY(new Vector3(wx, seaY, wz));
			gridDepth[idx] = float.IsNegativeInfinity(bed) ? 320f : Mathf.Max(0f, seaY - bed);
		}
		scanCursor = end;
		RouteProgress = (float)scanCursor / total;
		if (scanCursor >= total)
		{
			SolveAStar(originLocal);
		}
	}

	private void SnapToNavigable(ref int gx, ref int gz, float minDepth)
	{
		if (gridDepth[gz * GridN + gx] >= minDepth)
		{
			return;
		}
		for (int r = 1; r <= 10; r++)
		{
			int bestX = gx;
			int bestZ = gz;
			float bestD = -1f;
			for (int dz = -r; dz <= r; dz++)
			{
				for (int dx = -r; dx <= r; dx++)
				{
					if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r)
					{
						continue;
					}
					int nx = gx + dx;
					int nz = gz + dz;
					if (nx < 0 || nz < 0 || nx >= GridN || nz >= GridN)
					{
						continue;
					}
					float d = gridDepth[nz * GridN + nx];
					if (d >= minDepth && d > bestD)
					{
						bestD = d;
						bestX = nx;
						bestZ = nz;
					}
				}
			}
			if (bestD >= minDepth)
			{
				gx = bestX;
				gz = bestZ;
				return;
			}
		}
	}

	private bool SegmentClearOnGrid(int ax, int az, int bx, int bz)
	{
		int steps = Mathf.Max(Mathf.Abs(bx - ax), Mathf.Abs(bz - az)) * 2;
		if (steps <= 0)
		{
			return true;
		}
		for (int s = 0; s <= steps; s++)
		{
			float tFrac = (float)s / steps;
			int cx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(ax, bx, tFrac)), 0, GridN - 1);
			int cz = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(az, bz, tFrac)), 0, GridN - 1);
			int ci = cz * GridN + cx;
			if (gridDepth[ci] < 8f || nearShore[ci])
			{
				return false;
			}
		}
		return true;
	}

	private void SolveAStar(Vector3 originLocal)
	{
		int total = GridN * GridN;
		for (int z = 0; z < GridN; z++)
		{
			for (int x = 0; x < GridN; x++)
			{
				bool shore = false;
				for (int dz = -1; dz <= 1 && !shore; dz++)
				{
					int nz = z + dz;
					if (nz < 0 || nz >= GridN) continue;
					for (int dx = -1; dx <= 1; dx++)
					{
						int nx = x + dx;
						if (nx < 0 || nx >= GridN) continue;
						if (gridDepth[nz * GridN + nx] < 6.5f)
						{
							shore = true;
							break;
						}
					}
				}
				nearShore[z * GridN + x] = shore;
			}
		}

		SnapToNavigable(ref startGx, ref startGz, 6.5f);
		SnapToNavigable(ref goalGx, ref goalGz, 6.5f);

		int startIdx = startGz * GridN + startGx;
		int goalIdx = goalGz * GridN + goalGx;
		float[] gScore = new float[total];
		float[] fScore = new float[total];
		int[] cameFrom = new int[total];
		bool[] closed = new bool[total];
		bool[] inOpen = new bool[total];
		for (int i = 0; i < total; i++)
		{
			gScore[i] = float.PositiveInfinity;
			fScore[i] = float.PositiveInfinity;
			cameFrom[i] = -1;
		}

		float pref = Mathf.Max(12f, desiredDepth * 0.60f);
		gScore[startIdx] = 0f;
		fScore[startIdx] = OctileDist(startGx, startGz, goalGx, goalGz) * gridCellSize;

		var heap = new List<int>(256);
		heap.Add(startIdx);
		inOpen[startIdx] = true;

		int[] dxs = { -1, 0, 1, -1, 1, -1, 0, 1 };
		int[] dzs = { -1, -1, -1, 0, 0, 1, 1, 1 };
		float[] dCosts = { 1.41421356f, 1f, 1.41421356f, 1f, 1f, 1.41421356f, 1f, 1.41421356f };

		bool found = false;
		while (heap.Count > 0)
		{
			int cur = heap[0];
			int lastIdx = heap.Count - 1;
			heap[0] = heap[lastIdx];
			heap.RemoveAt(lastIdx);
			if (heap.Count > 0)
			{
				HeapSiftDown(heap, fScore, 0);
			}
			if (closed[cur])
			{
				continue;
			}
			if (cur == goalIdx)
			{
				found = true;
				break;
			}
			closed[cur] = true;
			int cx = cur % GridN;
			int cz = cur / GridN;
			float cg = gScore[cur];

			for (int k = 0; k < 8; k++)
			{
				int nx = cx + dxs[k];
				int nz = cz + dzs[k];
				if (nx < 0 || nz < 0 || nx >= GridN || nz >= GridN)
				{
					continue;
				}
				int ni = nz * GridN + nx;
				if (closed[ni])
				{
					continue;
				}
				float d = gridDepth[ni];
				if (d < 6.5f)
				{
					continue;
				}
				float depthPenalty = (d < pref) ? (1f + 5f * (1f - d / pref)) : 1f;
				float shorePenalty = nearShore[ni] ? 3.5f : 1f;
				float tentG = cg + dCosts[k] * gridCellSize * depthPenalty * shorePenalty;
				if (tentG < gScore[ni])
				{
					cameFrom[ni] = cur;
					gScore[ni] = tentG;
					fScore[ni] = tentG + OctileDist(nx, nz, goalGx, goalGz) * gridCellSize;
					heap.Add(ni);
					HeapSiftUp(heap, fScore, heap.Count - 1);
					inOpen[ni] = true;
				}
			}
		}

		routeWaypoints.Clear();
		routeIdx = 0;
		RoutePlanning = false;
		RouteProgress = 1f;
		if (!found)
		{
			routeFailed = true;
			return;
		}

		var raw = new List<int>(128);
		int node = goalIdx;
		while (node != -1)
		{
			raw.Add(node);
			if (node == startIdx)
			{
				break;
			}
			node = cameFrom[node];
		}
		raw.Reverse();

		var smoothed = new List<int>(32);
		int anchor = 0;
		smoothed.Add(raw[0]);
		while (anchor < raw.Count - 1)
		{
			int ax = raw[anchor] % GridN;
			int az = raw[anchor] / GridN;
			int nextAnchor = anchor + 1;
			for (int probe = raw.Count - 1; probe > anchor + 1; probe--)
			{
				int bx = raw[probe] % GridN;
				int bz = raw[probe] / GridN;
				if (SegmentClearOnGrid(ax, az, bx, bz))
				{
					nextAnchor = probe;
					break;
				}
			}
			smoothed.Add(raw[nextAnchor]);
			anchor = nextAnchor;
		}

		for (int i = 1; i < smoothed.Count; i++)
		{
			int ci = smoothed[i];
			int gx = ci % GridN;
			int gz = ci / GridN;
			Vector3 wpLocal = new Vector3(
				originLocal.x + (gx + 0.5f) * gridCellSize,
				originLocal.y,
				originLocal.z + (gz + 0.5f) * gridCellSize);
			routeWaypoints.Add(wpLocal.ToGlobalPosition());
		}
		routeFailed = routeWaypoints.Count == 0;
	}

	private static float OctileDist(int ax, int az, int bx, int bz)
	{
		int dx = Mathf.Abs(bx - ax);
		int dz = Mathf.Abs(bz - az);
		return (dx + dz) + (1.41421356f - 2f) * Mathf.Min(dx, dz);
	}

	private static void HeapSiftUp(List<int> heap, float[] fScore, int i)
	{
		while (i > 0)
		{
			int p = (i - 1) >> 1;
			if (fScore[heap[i]] >= fScore[heap[p]])
			{
				break;
			}
			int tmp = heap[i];
			heap[i] = heap[p];
			heap[p] = tmp;
			i = p;
		}
	}

	private static void HeapSiftDown(List<int> heap, float[] fScore, int i)
	{
		int count = heap.Count;
		while (true)
		{
			int l = (i << 1) + 1;
			int r = l + 1;
			int smallest = i;
			if (l < count && fScore[heap[l]] < fScore[heap[smallest]]) smallest = l;
			if (r < count && fScore[heap[r]] < fScore[heap[smallest]]) smallest = r;
			if (smallest == i) break;
			int tmp = heap[i];
			heap[i] = heap[smallest];
			heap[smallest] = tmp;
			i = smallest;
		}
	}

	private void Probe(Vector3 flat, Vector3 goalDir, bool inTerminalAscent, bool followingRoute = false)
	{
		if (Time.time < nextProbe)
		{
			return;
		}
		nextProbe = Time.time + 0.3f;
		Vector3 position = rb ? rb.position : transform.position;
		float localSeaY = Datum.LocalSeaY;
		float bedHere = SampleSeabedY(position);
		float bed1 = SampleSeabedY(position + flat * 180f);
		float bed2 = SampleSeabedY(position + flat * 400f);
		floorY = Mathf.Max(bedHere, Mathf.Max(bed1, bed2));
		MaxSafeDepth = float.IsNegativeInfinity(floorY) ? 320f : Mathf.Clamp(localSeaY - floorY - 5f, 12f, 320f);
		if (Loitering || Manual || inTerminalAscent)
		{
			return;
		}
		if (followingRoute)
		{
			// Lightweight emergency-only shoreline bounce when following the global A* route
			float fwdBed = SampleSeabedY(position + flat * 160f);
			if (!float.IsNegativeInfinity(fwdBed) && fwdBed > localSeaY - 5f)
			{
				if (FindBestChannel(position, goalDir, 6.5f, 200f, out Vector3 emDir, out int emSide))
				{
					avoidDir = emDir;
					avoidSide = emSide;
					avoidUntil = Time.time + 1.2f;
				}
			}
			else if (Time.time >= avoidUntil)
			{
				avoidSide = 0;
			}
			return;
		}
		// Pass 1: Try hard to stay deep/undetected by routing around shallows & islands at preferred depth!
		float prefDepth = isNuclear ? Mathf.Max(10f, desiredDepth * 0.55f + 5f) : 6.5f;
		float checkGoalDist = isNuclear ? 2200f : 1600f;
		float checkFwdDist = isNuclear ? 1200f : 950f;
		float directPref = NavigableDistance(position, goalDir, checkGoalDist, prefDepth);
		float fwdPref = NavigableDistance(position, flat, checkFwdDist, prefDepth);
		if (directPref >= (isNuclear ? 1800f : 1200f) && fwdPref >= (isNuclear ? 1000f : 700f))
		{
			avoidUntil = 0f;
			avoidSide = 0;
			return;
		}
		if (directPref < (isNuclear ? 1600f : 1200f) || fwdPref < (isNuclear ? 900f : 700f))
		{
			float minAccept = isNuclear ? 1200f : 350f;
			if (FindBestChannel(position, goalDir, prefDepth, minAccept, out Vector3 deepDir, out int deepSide))
			{
				avoidDir = deepDir;
				avoidSide = deepSide;
				avoidUntil = Time.time + (isNuclear ? 1.8f : 1.6f);
				return;
			}
			// Pass 2: No deep channel available — fall back to finding the clearest shallow pass around land!
			if (FindBestChannel(position, goalDir, isNuclear ? 8f : 5.5f, 250f, out Vector3 shallowDir, out int shallowSide))
			{
				avoidDir = shallowDir;
				avoidSide = shallowSide;
				avoidUntil = Time.time + (isNuclear ? 1.8f : 1.6f);
			}
		}
	}

	private void FixedUpdate()
	{
		if (rb == null || rb.isKinematic || ended || !ms || !ms.LocalSim || ms.disabled)
		{
			return;
		}
		float fixedDeltaTime = Time.fixedDeltaTime;
		t += fixedDeltaTime;
		rb.useGravity = false;
		rb.drag = 0f;
		rb.angularDrag = 0f;
		rb.angularVelocity = Vector3.zero;
		if (!kicked)
		{
			kicked = true;
			v0 = (isSupercavitating ? 19f : 15f) + Mathf.Max(0f, Vector3.Dot(rb.velocity, transform.forward));
			curSpeed = v0;
			rb.velocity = transform.forward * v0;
		}
		if (!free)
		{
			ExitTube(fixedDeltaTime);
			return;
		}
		float localSeaY = Datum.LocalSeaY;
		Unit val4 = TargetUnit();
		if (sprintSpeed > speed && !sprinting && val4 != null && !val4.disabled)
		{
			Vector3 flatTgt = val4.transform.position - transform.position;
			flatTgt.y = 0f;
			if (flatTgt.magnitude <= sprintRange)
			{
				sprinting = true;
				LaunchMix.PlayTubeFire(transform.position, 0.82f);
			}
		}
		if (RoutePlanning)
		{
			StepRoutePlanning();
		}
		float targetSpeed = isNuclear
			? (RoutePlanning ? Mathf.Min(orderedSpeed, 8f) : orderedSpeed)
			: (sprinting ? sprintSpeed : speed);
		float accel = isSupercavitating ? 34f : (isNuclear ? 12f : (sprinting ? 14f : 8.5f));
		curSpeed = ((!isSupercavitating && t < 0.45f) ? v0 : Mathf.MoveTowards(curSpeed, targetSpeed, accel * fixedDeltaTime));
		ms.speed = curSpeed;
		if (motor != null)
		{
			float ratio = Mathf.Clamp01(curSpeed / Mathf.Max(20f, speed));
			motor.pitch = (isSupercavitating ? 0.62f : (isNuclear ? 1.05f : 1.95f)) + ratio * 0.45f;
			motor.volume = (Loitering && curSpeed < 0.5f) ? 0.08f : (isSupercavitating ? 0.62f : 0.46f);
		}
		float num = curSpeed;
		Vector3 val = rb.velocity;
		Vector3 val2 = ((val.sqrMagnitude > 1f) ? val.normalized : transform.forward);
		Vector3 val3 = Vector3.ProjectOnPlane(val2, Vector3.up);
		if (val3.sqrMagnitude < 0.0001f)
		{
			val3 = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
		}
		if (val3.sqrMagnitude < 0.0001f)
		{
			val3 = Vector3.forward;
		}
		val3.Normalize();
		float num2 = localSeaY - (isNuclear ? EffectiveDepth : runDepth);
		bool flag = false;
		if (Manual)
		{
			Probe(val3, val3, false);
			val3 = Vector3.RotateTowards(val3, Quaternion.Euler(0f, heading, 0f) * Vector3.forward, 42f * (MathF.PI / 180f) * fixedDeltaTime, 0f);
			num2 = localSeaY - (isNuclear ? EffectiveDepth : ordered);
		}
		else if (RoutePlanning && !Loitering)
		{
			Probe(val3, val3, true);
			val3 = Vector3.RotateTowards(val3, Quaternion.Euler(0f, planHoldHeading, 0f) * Vector3.forward, 18f * (MathF.PI / 180f) * fixedDeltaTime, 0f);
		}
		else if (!Loitering && t > (isSupercavitating ? 0.5f : 1.0f))
		{
			Vector3 val5 = val3;
			float num3 = isSupercavitating ? 6.5f : 10f;
			bool followingRoute = false;
			if (val4 != null && !val4.disabled)
			{
				Vector3 position = val4.transform.position;
				Rigidbody component = val4.GetComponent<Rigidbody>();
				Vector3 val6 = ((component != null) ? Vector3.ProjectOnPlane(component.velocity, Vector3.up) : Vector3.zero);
				Vector3 val7 = Vector3.ProjectOnPlane(position - transform.position, Vector3.up);
				float distFlat = val7.magnitude;
				float num4 = distFlat / Mathf.Max(8f, num);
				Vector3 val8 = val7 + val6 * Mathf.Min(num4, 55f);
				if (val8.sqrMagnitude > 4f)
				{
					val5 = val8.normalized;
				}
				if (isNuclear && !RoutePlanning && distFlat > 2500f)
				{
					float goalShift = Vector3.Distance(position, routeGoalGPos.ToLocalPosition());
					if (routeTarget != val4 || goalShift > 2200f || (routeWaypoints.Count == 0 && !routeFailed))
					{
						RequestRoutePlan(val4);
					}
				}
				bool surfaceShip = position.y >= localSeaY - 6f;
				if (!isNuclear && !surfaceShip)
				{
					num2 = Mathf.Clamp(position.y, localSeaY - 310f, localSeaY - 2f);
				}
				float neededClimb = surfaceShip ? Mathf.Max(0f, (localSeaY - 2.0f) - rb.position.y) : 0f;
				float attackDist = surfaceShip ? Mathf.Clamp(neededClimb * (Mathf.Max(12f, num) / 4.2f) + 420f, 500f, 2400f) : 420f;
				if (distFlat < attackDist)
				{
					flag = true;
					num3 = isSupercavitating ? 14f : 26f;
					num2 = surfaceShip
						? (localSeaY - 1.8f)
						: Mathf.Clamp(position.y, localSeaY - 310f, localSeaY - 1.5f);
					Vector3 myPos = rb.position;
					float centerDist = Vector3.Distance(position, myPos);
					float minHullDist = centerDist;
					if (previous != val4)
					{
						previous = val4;
						contacts.Clear();
						val4.GetComponentsInChildren(includeInactive: false, contacts);
					}
					for (int ci = 0; ci < contacts.Count; ci++)
					{
						Collider tc = contacts[ci];
						if (tc != null && tc.enabled && !tc.isTrigger)
						{
							float d = Vector3.Distance(tc.ClosestPoint(myPos), myPos);
							if (d < minHullDist)
							{
								minHullDist = d;
							}
						}
					}
					float hitHullDist = isNuclear ? 14f : 10f;
					float hitCenterDist = isNuclear ? 24f : 18f;
					if ((minHullDist < hitHullDist || centerDist < hitCenterDist) && Mathf.Abs(position.y - myPos.y) < 14f)
					{
						ended = true;
						SelfDestruct();
						return;
					}
				}
				else if (isNuclear && routeWaypoints.Count > 0 && routeIdx < routeWaypoints.Count)
				{
					float wpReach = Mathf.Max(gridCellSize * 0.85f, 320f);
					while (routeIdx < routeWaypoints.Count)
					{
						Vector3 toWp = routeWaypoints[routeIdx].ToLocalPosition() - rb.position;
						toWp.y = 0f;
						if (toWp.magnitude < wpReach)
						{
							routeIdx++;
							continue;
						}
						if (toWp.sqrMagnitude > 4f)
						{
							val5 = toWp.normalized;
							num3 = 28f;
							followingRoute = true;
						}
						break;
					}
				}
				if (isNuclear && !(val4 is Ship) && !float.IsNegativeInfinity(floorY) && floorY > localSeaY - 2.5f && distFlat < 1200f)
				{
					ended = true;
					SelfDestruct();
					return;
				}
			}
			Probe(val3, val5, flag, followingRoute);
			if (!isNuclear)
			{
				AcousticDecoy lure = AcousticDecoy.FindLure(rb.position, 450f, val4);
				if (lure != null)
				{
					Vector3 toLure = lure.transform.position - rb.position;
					float lureDist = toLure.magnitude;
					if (lureDist < 12f)
					{
						lure.Consume();
						DetonateOnDecoy();
						return;
					}
					Vector3 lureFlat = new Vector3(toLure.x, 0f, toLure.z);
					if (lureFlat.sqrMagnitude > 0.5f)
					{
						val5 = lureFlat.normalized;
						num3 = 38f;
					}
					num2 = Mathf.Clamp(lure.transform.position.y, localSeaY - 310f, localSeaY - 2f);
				}
			}
			if (!flag && Time.time < avoidUntil)
			{
				val5 = avoidDir;
				num3 = 34f;
			}
			val3 = Vector3.RotateTowards(val3, val5, num3 * turnRateMul * (MathF.PI / 180f) * fixedDeltaTime, 0f);
		}
		else if (Loitering)
		{
			Probe(val3, val3, false);
		}
		if (!float.IsNegativeInfinity(floorY))
		{
			num2 = Mathf.Max(num2, floorY + 4f);
		}
		num2 = Mathf.Min(num2, localSeaY - 1.5f);
		float depthErr = num2 - rb.position.y;
		float maxVert = flag
			? (isNuclear ? 6.2f : 7.0f)
			: (isNuclear ? (Loitering ? 1.5f : 2.8f) : (Manual ? 6f : 4.5f));
		float vAccel = flag
			? 3.2f
			: (Loitering ? 2.5f : (isNuclear ? 1.5f : 6.0f));
		if (!float.IsNegativeInfinity(floorY) && rb.position.y < floorY + 7f)
		{
			maxVert = Mathf.Max(maxVert, 6.0f);
			vAccel = Mathf.Max(vAccel, 4.0f);
		}
		float desiredVy = (Mathf.Abs(depthErr) < 0.08f) ? 0f : Mathf.Clamp(depthErr * (flag ? 1.2f : 0.55f), 0f - maxVert, maxVert);
		curVertSpeed = Mathf.MoveTowards(curVertSpeed, desiredVy, vAccel * fixedDeltaTime);
		if (Loitering && Mathf.Abs(depthErr) < 0.15f && Mathf.Abs(curVertSpeed) < 0.15f)
		{
			curVertSpeed = 0f;
		}
		Vector3 velocity = val3 * num;
		velocity.y = curVertSpeed;
		if (curSpeed > 0.4f && Contact(velocity, fixedDeltaTime))
		{
			return;
		}
		rb.velocity = velocity;
		Vector3 lookDir = (curSpeed > 0.4f && velocity.sqrMagnitude > 0.16f) ? velocity.normalized : val3;
		rb.MoveRotation(Quaternion.LookRotation(lookDir, Vector3.up));
		if (rotors != null && rotors.Length > 0)
		{
			float spinRate = (curSpeed / Mathf.Max(1f, speed)) * 1100f;
			for (int ri = 0; ri < rotors.Length; ri++)
			{
				if (rotors[ri] != null)
				{
					rotors[ri].Rotate(0f, 0f, ((ri == 0) ? 1f : -1f) * spinRate * fixedDeltaTime);
				}
			}
		}
		if (!Loitering)
		{
			run += num * fixedDeltaTime;
			if (run > range && !ended)
			{
				ended = true;
				SelfDestruct();
			}
		}
		if (wake != null)
		{
			ParticleSystem.EmissionModule emission = wake.emission;
			float rate = ((transform.position.y < localSeaY + 0.5f && curSpeed > 0.6f) ? (isSupercavitating ? 320f : (sprinting ? 220f : 95f)) : 0f);
			emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);
		}
	}

	private void SelfDestruct()
	{
		Unit dealer = null;
		if (ms != null)
		{
			ms.ownerID.TryGetUnit(out dealer);
		}
		SubDamage.ApplyUnderwaterBlast(transform.position, isNuclear ? 380f : 30f, isNuclear ? 45000f : 650f, isNuclear, dealer);
		if (ms != null && !ms.disabled)
		{
			Plugin.Detonate(ms);
			return;
		}
		Object.Destroy(gameObject);
	}
}
