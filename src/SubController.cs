using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Random = UnityEngine.Random;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public class SubController : MonoBehaviour, IEngine
{

 public Transform head;
 public TargetDetector[] sensors;
 bool obscured;
 public int gearFrame=-1;public int fleetIndex;
 public GameObject room,frame;
 public Fleet Profile=>Fleet.Get(fleetIndex);
 public void SetCockpitSounds(bool enabled){SetInteriorSounds(enabled);}
 public bool Permitted(WeaponInfo w){
  if(!w || !w.weaponPrefab)return false;
  if(w.weaponPrefab.TryGetComponent<MarineMissile>(out var mm)){
   return mm.hasWaterCap ? DeckDepth <= 55f : DeckDepth <= 3f;
  }
  if(!w.weaponPrefab.TryGetComponent<FleetRound>(out var r))return false;
  if(r.tube)return true;
  return DeckDepth <= 3f;
 }
 	private class Pending
	{
		public MountedMissile mm;public Transform loaded;

		public object[] args;

		public int door;

		public float launchAt;

		public bool tube;

		public bool mast;

		public bool subLaunch;

		public List<Unit> slbmTargets;

		public Vector3 slbmAim;
	}

	public float deckY = 5.57f;

	public float sailTopY = 14.94f;

	public float keelY = -10.9f;

	public float bowZ = 85f;

	public float sternZ = -88f;

	public Transform viewPoint;

	public Transform crewExit;

	public Transform[] doors;

	public Quaternion[] doorBase;

	public Quaternion[] doorOpen;

	public Transform[] torpDoors;

	public Transform[] adcPorts;

	public Transform[] attPorts;

	[NonSerialized]
	public SubDamage damage;

	[NonSerialized]
	public SubDefense defense;

	[NonSerialized]
	public SubAcoustics acoustics;

	[NonSerialized]
	public SubAIController ai;

	public Quaternion[] torpDoorBase;

	public Quaternion[] torpDoorOpen;

	public Transform[] masts;

	public Vector3[] mastBase;

	public Vector3[] mastUp;

	public Transform[] screws;

	public Transform[] rudders;

	public Transform[] planes;

	public GameObject cradle;

	public Transform camScreen;

	public Transform btnLeft;

	public Transform btnRight;

	public Quaternion[] screwBase;

	public Quaternion[] rudderBase;

	public Quaternion[] planeBase;

	public const float SurfaceFreeboard = 1.55f;

	public const float MinDepth = 18f;

	public const float MaxDepth = 320f;

	public const float VmaxSurf = 18.52f;

	public const float VmaxSub = 20.6f;

	public const float VmaxRev = 6.2f;

	public const float DoorTime = 3.2f;

	public const float TorpDoorTime = 2.0f;

	public const int MaxTorpReserve = 16;

	public const int MaxSamReserve = 12;

	public const int MaxSiloReserve = 10;

	[NonSerialized]
	public Aircraft aircraft;

	[NonSerialized]
	public float depth = 30f;

	[NonSerialized]
	public float mastT;

	[NonSerialized]
	public float throttleCmd;

	[NonSerialized]
	public float steerCmd;

	[NonSerialized]
	public float[] doorT;

	[NonSerialized]
	public float[] torpDoorT;

	[NonSerialized]
	public bool obstacleAhead;

	[NonSerialized]
	public float obstacleDist;

	[NonSerialized]
	public float bottomClear = 999f;

	public readonly List<float> depthLog = new List<float>();

	private Rigidbody rb;

	private ControlInputs inputs;

	private float baseRcs = -1f;

	private float launchRevealUntil;

	private float launchRevealRcsFrac;

	private float spin;

	private float planeAng;

	private float rudderAng;

	private float rpm = 20f;

	private float nextWarn;

	private float startedAt;

	private float nextLog;

	private float nextSteerLog;

	private float nextYawKillLog;

	private bool headingHold;

	private float holdHeading;

	private bool lastGearDeployed;


	private float nextHud;

	private float nextPing;

	private bool spawnSnapped;

	private bool abandoned;

	private bool hudHidden;

	private readonly List<Pending> pending = new List<Pending>();

	private float[] doorCloseAt;

	private bool[] doorSubOpen;

	private float[] torpDoorCloseAt;

	[NonSerialized]
	public List<Unit> NextSlbmTargets;

	[NonSerialized]
	public Vector3 NextSlbmAim;

	private float lastSilo;

	private float lastTube;

	public int torpReserve = 16;

	public int samReserve = 12;

	public int siloReserve = 10;

	[NonSerialized]
	public Vector3 home;

	private GlobalPosition homeGPos;

	private bool homeSet;

	private float nextReload;

	private float nextResupply;

	private readonly Dictionary<MountedMissile, float> emptySince = new Dictionary<MountedMissile, float>();

	private readonly List<MountedMissile> mounts = new List<MountedMissile>();

	private float mountsAt;

	public const float TubeReload = 20f;

	public const float MastReload = 10f;

	public const float SiloReload = 25f;

	public const float SlbmReload = 30f;

	private static MethodInfo rearmMi;

	private float shipAt;

	private bool shipNear;

	private static MethodInfo fireMi;

	private AudioSource engineSrc;

	private AudioSource waterSrc;

	private AudioSource interiorSrc;

	private Vector3 bScaleL;

	private Vector3 bScaleR;

	private bool bInit;

	[NonSerialized]
	public bool WaterPreview;

	public bool Preview
	{
		get
		{
			try
			{
				return (Object)(object)aircraft != (Object)null && !((Unit)aircraft).networked;
			}
			catch
			{
				return false;
			}
		}
	}

	public bool Submerged
	{
		get
		{
			if ((Object)(object)aircraft != (Object)null)
			{
				return aircraft.gearDeployed;
			}
			return false;
		}
	}

	public float SeaY => Datum.LocalSeaY;

	public float DeckDepth
	{
		get
		{
			return SeaY - (((Component)this).transform.position.y + deckY);
		}
	}

	public float Speed
	{
		get
		{
			if (!((Object)(object)rb != (Object)null))
			{
				return 0f;
			}
			return Vector3.Dot(rb.velocity, ((Component)this).transform.forward);
		}
	}

	public float VertSpeed
	{
		get
		{
			if (!((Object)(object)rb != (Object)null))
			{
				return 0f;
			}
			return rb.velocity.y;
		}
	}

	public float Rpm => rpm;

	public bool FullySurfaced
	{
		get
		{
			if (!Submerged && DeckDepth < 0.6f && !abandoned && (Object)(object)aircraft != (Object)null)
			{
				return !((Unit)aircraft).disabled;
			}
			return false;
		}
	}

	public bool InCockpit { get; private set; }

	public int PendingCount => pending.Count;

	public List<MountedMissile> Mounts
	{
		get
		{
			if (Time.time > mountsAt)
			{
				mountsAt = Time.time + 1f;
				mounts.Clear();
				GetComponentsInChildren(true,mounts);
			}
			return mounts;
		}
	}

	public bool AtBase { get; private set; }

	[NonSerialized]
	public bool ResupplyLocked;

	[NonSerialized]
	public CargoResupply Cargo;

	Transform IEngine.transform => ((Component)this).transform;

	public event Action OnEngineDisable;

	public event Action OnEngineDamage;

	private void Awake()
	{
		aircraft = ((Component)this).GetComponent<Aircraft>();
		rb = ((Component)this).GetComponent<Rigidbody>();
		// LV-10: Rebind NonSerialized component references on every cloned instance!
		damage = GetComponent<SubDamage>();
		defense = GetComponent<SubDefense>();
		acoustics = GetComponent<SubAcoustics>();
		ai = GetComponent<SubAIController>();
		doorT = new float[(doors != null) ? doors.Length : 0];
		torpDoorT = new float[(torpDoors != null) ? torpDoors.Length : 0];
		try
		{
			if ((Object)(object)aircraft != (Object)null && aircraft.engines != null && !aircraft.engines.Contains((IEngine)(object)this))
			{
				aircraft.engines.Add((IEngine)(object)this);
			}
		}
		catch
		{
		}
	}

	private void Start()
	{
		startedAt = Time.time;
		if ((Object)(object)rb != (Object)null)
		{
			rb.useGravity = false;
			rb.drag = 0f;
			rb.angularDrag = 0.3f;
			rb.maxAngularVelocity = 1.0f;
		}
		UnregisterAero();
		if (Preview)
		{
			if ((Object)(object)rb != (Object)null)
			{
				rb.isKinematic = true;
			}
			if (WaterPreview)
			{
				Vector3 wp = ((Component)this).transform.position;
				wp.y = SeaY + SurfaceFreeboard - deckY;
				((Component)this).transform.position = wp;
				if ((Object)(object)rb != (Object)null)
				{
					rb.position = wp;
				}
			}
			else
			{
				Transform transform = ((Component)this).transform;
				transform.position += Vector3.up * (0f - keelY + 3f);
				if ((Object)(object)rb != (Object)null)
				{
					rb.position = ((Component)this).transform.position;
				}
			}
			if ((Object)(object)cradle != (Object)null)
			{
				cradle.SetActive(!WaterPreview);
			}
		}
		else
		{
			if ((Object)(object)cradle != (Object)null)
			{
				cradle.SetActive(false);
			}
			throttleCmd = 0f;
			steerCmd = 0f;
			if (inputs == null && aircraft != null)
			{
				inputs = aircraft.GetInputs();
			}
			if (inputs != null)
			{
				inputs.throttle = 0f;
			}
			if ((Object)(object)rb != (Object)null)
			{
				rb.linearVelocity = Vector3.zero;
				rb.angularVelocity = Vector3.zero;
			}
			SetupAudio();
		}
		Plugin.Log.LogInfo((object)$"Leviathan spawned: mass {(((Object)(object)rb != (Object)null) ? rb.mass : 0f):F0} kg, y {((Component)this).transform.position.y:F1}, sea {SeaY:F1}");
	}

	private void UnregisterAero()
	{
		try
		{
			MethodInfo method = typeof(AeroPart).GetMethod("UnregisterFromJob", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			AeroPart[] componentsInChildren = ((Component)this).GetComponentsInChildren<AeroPart>(true);
			foreach (AeroPart obj in componentsInChildren)
			{
				method?.Invoke(obj, null);
			}
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("unregister aero: " + ex.Message);
		}
	}

	private bool Authority()
	{
		try
		{
			return (Object)(object)aircraft != (Object)null && ((Unit)aircraft).LocalSim;
		}
		catch
		{
			return false;
		}
	}

	public bool IsLocalPlayer()
	{
		try
		{
			return (Object)(object)aircraft != (Object)null && GameManager.IsLocalAircraft(aircraft);
		}
		catch
		{
			return false;
		}
	}

	private void FixedUpdate()
	{
		if ((Object)(object)rb == (Object)null || (Object)(object)aircraft == (Object)null || Preview || !Authority() || rb.isKinematic)
		{
			return;
		}
		if (inputs == null)
		{
			inputs = aircraft.GetInputs();
		}
		rb.useGravity = false;
		float fixedDeltaTime = Time.fixedDeltaTime;
		bool disabled = ((Unit)aircraft).disabled;
		bool flag = false;
		try
		{
			flag = aircraft.HasEjected();
		}
		catch
		{
		}
		abandoned = disabled & flag;
		bool flag2 = disabled && !flag;
		if (aircraft.gearDeployed != lastGearDeployed)
		{
			lastGearDeployed = aircraft.gearDeployed;
			steerCmd = 0f;
			headingHold = false;
			holdHeading = ((Component)this).transform.eulerAngles.y;
			Vector3 angularVelocityGear = rb.angularVelocity;
			angularVelocityGear.y = 0f;
			rb.angularVelocity = angularVelocityGear;
			Plugin.Log.LogInfo((object)$"[gear] {(lastGearDeployed ? "submerged" : "surfaced")}: rudder reset to neutral, yaw rate cleared");
		}
		if (!spawnSnapped)
		{
			spawnSnapped = true;
			if (Time.time - startedAt < 8f)
			{
				Vector3 position = rb.position;
				if (Bottom(out float fy) && SeaY - fy < 16f && Spawn.FindWaterNear(position, out Vector3 safePos, out float safeYaw))
				{
					position = safePos;
					Quaternion safeRot = Quaternion.Euler(0f, safeYaw, 0f);
					rb.rotation = safeRot;
					((Component)this).transform.rotation = safeRot;
					Plugin.Log.LogInfo((object)$"Leviathan relocated from shallow/land (depth {SeaY - fy:F1} m) to deep water {safePos}");
				}
				position.y = SeaY + SurfaceFreeboard - deckY;
				rb.position = position;
				((Component)this).transform.position = position;
				rb.velocity = Vector3.zero;
				rb.angularVelocity = Vector3.zero;
			}
			try
			{
				if (!disabled && aircraft.gearDeployed)
				{
					aircraft.SetGear(false);
				}
			}
			catch
			{
			}
		}
		bool link=TubeLink.Active&&TubeLink.Ship==this;
  bool flag3 = IsLocalPlayer()&&!link&&!DynamicMap.mapMaximized;
		bool flag4 = flag3 && ((Plugin.KeyHeld(Plugin.DepthUpKey.Value)||Plugin.KeyHeld(KeyCode.Minus)||Plugin.KeyHeld(KeyCode.KeypadMinus)) || (Plugin.KeyHeld(Plugin.DepthDownKey.Value)||Plugin.KeyHeld(KeyCode.Equals)||Plugin.KeyHeld(KeyCode.KeypadPlus)));
		float num = 0f;
		float num2 = 0f;
		float num3 = 0f;
		float num4 = 0f;
		if (ai != null && ai.enabled && !disabled)
		{
			num = Mathf.Clamp01(ai.DesiredThrottle);
			num2 = Mathf.Clamp(ai.DesiredSteer, -1f, 1f);
			num3 = 0f;
			num4 = 0f;
			depth = Mathf.Clamp(ai.DesiredDepth, 18f, 320f);
			if (aircraft.gearDeployed != ai.WantSubmerged)
			{
				try { aircraft.SetGear(ai.WantSubmerged); } catch { }
			}
		}
		else if (inputs != null && !disabled)
		{
			num = Mathf.Clamp01(inputs.throttle);
			num2 = inputs.roll + (flag4 ? 0f : inputs.yaw);
			num3 = Mathf.Clamp(inputs.pitch, -1f, 1f);
			num4 = Mathf.Clamp01(inputs.brake);
		}
		if (flag3 && !disabled && (ai == null || !ai.enabled))
		{
			if (Plugin.KeyHeld(Plugin.TurnLeftKey.Value))
			{
				num2--;
			}
			if (Plugin.KeyHeld(Plugin.TurnRightKey.Value))
			{
				num2++;
			}
		}
		if(link){num=TubeLink.Throttle;num2=num3=num4=0;if(inputs!=null)inputs.throttle=num;}
  num2 = Mathf.Clamp(num2, -1f, 1f);
		if (ResupplyLocked)
		{
			num = 0f;
			num2 = 0f;
			num3 = 0f;
			num4 = 1f;
		}
		throttleCmd = num;
		steerCmd = Mathf.MoveTowards(steerCmd, num2, fixedDeltaTime * 2.8f);
		bool flag5 = Submerged && !abandoned && !ResupplyLocked;
		if (flag5)
		{
			float num5 = 0f;
			if (flag3)
			{
				if ((Plugin.KeyHeld(Plugin.DepthUpKey.Value)||Plugin.KeyHeld(KeyCode.Minus)||Plugin.KeyHeld(KeyCode.KeypadMinus)))
				{
					num5--;
				}
				if ((Plugin.KeyHeld(Plugin.DepthDownKey.Value)||Plugin.KeyHeld(KeyCode.Equals)||Plugin.KeyHeld(KeyCode.KeypadPlus)))
				{
					num5++;
				}
			}
			if (Plugin.PitchControlsDepth.Value && Mathf.Abs(num3) > 0.08f)
			{
				num5 += 0f - num3;
			}
			depth = Mathf.Clamp(depth + num5 * Plugin.DepthRate.Value * fixedDeltaTime, 18f, 320f);
		}
		float num6 = (flag5 ? (SeaY - depth - deckY) : (SeaY + SurfaceFreeboard - deckY));
		if (flag2)
		{
			num6 = ((Component)this).transform.position.y - 40f;
		}
		if (Bottom(out var floorY))
		{
			bottomClear = ((Component)this).transform.position.y + keelY - floorY;
			float minRootY = floorY + 1.0f - keelY;
			if (!flag2 && num6 < minRootY)
			{
				num6 = minRootY;
				if (flag5)
				{
					depth = Mathf.Clamp(SeaY - deckY - minRootY, 18f, 320f);
				}
			}
			if (!flag2 && rb.position.y < minRootY)
			{
				Vector3 lifted = rb.position;
				lifted.y = minRootY;
				rb.position = lifted;
				((Component)this).transform.position = lifted;
				if (rb.linearVelocity.y < 0f)
				{
					Vector3 lv = rb.linearVelocity;
					lv.y = 0f;
					rb.linearVelocity = lv;
				}
			}
		}
		float y = ((Component)this).transform.position.y;
		float y2 = rb.velocity.y;
		float num8 = Mathf.Clamp((num6 - y) * 0.22f, flag2 ? (-1.2f) : (-3.5f), 3.5f);
		if (damage != null && damage.floodLevel > 0.15f)
		{
			num8 -= damage.floodLevel * (damage.sinking ? 3.8f : 1.85f);
		}
		float num9 = Mathf.Clamp((num8 - y2) * 0.9f, -1.4f, 1.4f);
		rb.AddForce(Vector3.up * num9, (ForceMode)5);
		Vector3 val = Vector3.ProjectOnPlane(((Component)this).transform.forward, Vector3.up);
		Vector3 normalized = val.normalized;
		Vector3 val2 = Vector3.Cross(Vector3.up, normalized);
		Vector3 val3 = Vector3.ProjectOnPlane(rb.velocity, Vector3.up);
		float num10 = Vector3.Dot(val3, normalized);
		float num11 = Vector3.Dot(val3, val2);
		float num12 = (Submerged ? Profile.submerged : Profile.surface) * Plugin.SpeedScale.Value * 1.12f;
		if (damage != null && damage.floodLevel > 0.05f)
		{
			num12 *= Mathf.Clamp(1f - damage.floodLevel * 0.55f, 0.25f, 1f);
		}
		float num13 = ((num4 > 0.05f) ? ((0f - VmaxRev) * num4) : (num * num12));
		if (abandoned | flag2)
		{
			num13 = 0f;
		}
		float num14 = Mathf.Clamp((num13 - num10) * 0.11f, -0.72f, 0.68f);
		float num15 = (0f - num11) * 0.65f;
		rb.AddForce(normalized * num14 + val2 * num15, (ForceMode)5);
		float num16 = Mathf.Clamp01(Mathf.Abs(num10) / 5f);
		bool flag6 = num10 < -0.3f;
		float num17;
		if (Mathf.Abs(steerCmd) < 0.03f)
		{
			headingHold = true;
			num17 = 0f;
		}
		else
		{
			headingHold = false;

 num17=steerCmd*Profile.yaw*Mathf.Lerp(.18f,1,num16)*(flag6?-.57f:1f)*Mathf.Deg2Rad;
 		}
		Vector3 angularVelocity = rb.angularVelocity;
		float num18 = ((Mathf.Abs(steerCmd) < 0.05f) ? 3.2f : 1.8f);
		float num19 = Mathf.Clamp((num17 - angularVelocity.y) * num18, -0.18f, 0.18f);
		float num20 = Mathf.Clamp((0f - num8) * 1.4f, -6f, 6f);
		if (damage != null)
		{
			num20 += damage.floodTrimDeg;
		}
		if (flag2)
		{
			num20 = 12f;
		}
		Vector3 eulerAngles = ((Component)this).transform.eulerAngles;
		float num21 = Mathf.DeltaAngle(0f, eulerAngles.x);
		float num22 = Mathf.DeltaAngle(0f, eulerAngles.z);
		float num23 = Mathf.Clamp(angularVelocity.y * 57.29578f * 0.65f * (Submerged ? (-1f) : 1f), -3f, 3f);
		if (damage != null)
		{
			num23 += damage.floodListDeg;
		}
		Vector3 val4 = ((Component)this).transform.InverseTransformDirection(angularVelocity);
		float num24 = (num20 - num21) * ((float)Math.PI / 180f) * 0.15f - val4.x * 0.8f;
		float num25 = (num23 - num22) * ((float)Math.PI / 180f) * 0.15f - val4.z * 0.8f;
		rb.AddTorque(((Component)this).transform.right * num24 + ((Component)this).transform.forward * num25 + Vector3.up * num19, (ForceMode)5);
		if (Time.time > nextWarn - 3.5f)
		{
			Vector3 val5 = ((Component)this).transform.TransformPoint(new Vector3(0f, (keelY + deckY) * 0.5f, bowZ));
			RaycastHit val6 = default;
			obstacleAhead = flag5 && Mathf.Abs(num10) > 0.5f && Physics.SphereCast(val5, 9f, normalized * Mathf.Sign(num10 + 0.01f), out val6, 600f, -1, (QueryTriggerInteraction)1) && !IsSelf(val6.collider);
			obstacleDist = (obstacleAhead ? val6.distance : 0f);
			if ((obstacleAhead & flag3) && Time.time > nextWarn)
			{
				nextWarn = Time.time + 4f;
				Plugin.Report($"OBSTACLE AHEAD {obstacleDist:F0} m - RISE ({Plugin.DepthUpKey.Value})", 3.5f);
			}
		}
	}

	private bool IsSelf(Collider c)
	{
		if ((Object)(object)c != (Object)null)
		{
			return ((Component)c).transform.IsChildOf(((Component)this).transform);
		}
		return false;
	}

	readonly RaycastHit[] seabed=new RaycastHit[24];
	internal bool SampleSeabed(Vector3 worldXZ, out float floorY)
	{
		float y = SampleFloorAt(worldXZ);
		if (y == float.NegativeInfinity)
		{
			floorY = 0f;
			return false;
		}
		floorY = y;
		return true;
	}
	private float SampleFloorAt(Vector3 worldXZ)
	{
		return WaterNav.SampleSeabedY(worldXZ, transform);
	}
	private bool Bottom(out float floorY)
	{
		floorY = float.NegativeInfinity;
		Transform tr = ((Component)this).transform;
		float beamHalf = (Profile != null ? Profile.beam : 14f) * 0.45f;
		float num = SampleFloorAt(tr.position);
		num = Mathf.Max(num, SampleFloorAt(tr.TransformPoint(new Vector3(0f, 0f, bowZ * 0.85f))));
		num = Mathf.Max(num, SampleFloorAt(tr.TransformPoint(new Vector3(0f, 0f, sternZ * 0.85f))));
		num = Mathf.Max(num, SampleFloorAt(tr.TransformPoint(new Vector3(-beamHalf, 0f, 0f))));
		num = Mathf.Max(num, SampleFloorAt(tr.TransformPoint(new Vector3(beamHalf, 0f, 0f))));
		if (num == float.NegativeInfinity)
		{
			return false;
		}
		floorY = num;
		return true;
	}

	public bool DoorBusy(int i)
	{
		if (doorT != null && i >= 0 && i < doorT.Length)
		{
			return doorT[i] > 0.02f;
		}
		return false;
	}

	public bool QueueLaunch(MountedMissile mm, object[] args)
	{
		foreach (Pending item in this.pending)
		{
			if ((Object)(object)item.mm == (Object)(object)mm)
			{
				return true;
			}
		}
		bool flag = ((Object)((Component)mm).gameObject).name.StartsWith("aktube_");
		bool flag2 = ((Object)((Component)mm).gameObject).name.StartsWith("akmast_");

 if(!Permitted(mm.info))return true;
 bool isSlbm=!flag&&!flag2;
 string[] nameParts=mm.name.Split('_');
 if(nameParts.Length<2||!int.TryParse(nameParts[1],out int num) || num<0 || num>=(flag?torpDoors:doors).Length){Plugin.WarnOnce("Invalid hatch "+mm.name);return true;}
 		float time = Time.time;
		Pending pending = new Pending
		{
			mm = mm,
			args = (object[])args.Clone(),
			door = num,
			tube = flag,
			mast = flag2,
			subLaunch = isSlbm
		};
		if (flag2)
		{
			pending.launchAt = time + 0.6f;
		}
		else if (flag)
		{
			pending.launchAt = Mathf.Max(time + TorpDoorTime + 0.35f, lastTube + 1.6f);
			lastTube = pending.launchAt;
			Vector3 sndPos = (num >= 0 && torpDoors != null && num < torpDoors.Length && (Object)(object)torpDoors[num] != (Object)null)
				? torpDoors[num].position
				: ((Component)this).transform.TransformPoint(new Vector3(0f, -3f, bowZ - 6f));
			if(torpDoorT[num]<.01f)LaunchMix.PlayHatchOpen(sndPos,transform,true,TorpDoorTime);
		}
		else
		{
			pending.launchAt = Mathf.Max(time + 3.2f + 0.5f, lastSilo + 2.4f);
			lastSilo = pending.launchAt;
			if (num >= 0)
			{
				if(doorT[num]<.01f)LaunchMix.PlayHatchOpen(doors[num].position,transform,false,3.2f);
			}
		}
		// Mount transforms can move after rearming. Align with this exact door before showing the round.
   Align(mm,num,flag);
   var display=mm.info.weaponPrefab.transform.Find("LV_Model");
   if(display)pending.loaded=Object.Instantiate(display,mm.transform,false);
   this.pending.Add(pending);
		try
		{
			R.Set(mm, "ammo", 0);
		}
		catch
		{
		}
		return true;
	}

	public Transform Socket(int n,bool tube){
   var model=transform.Find("akula_model");
   return model?model.Find((tube?"pt_torp_":"pt_silo_")+(n+1).ToString("D2")):null;
  }
  void Align(MountedMissile mm,int n,bool tube){
   var pt=Socket(n,tube);if(!pt||!mm.info.weaponPrefab.TryGetComponent<FleetRound>(out var round))return;
   Quaternion q=tube?pt.rotation:transform.rotation*Quaternion.Euler(-90,0,0);
   mm.transform.SetPositionAndRotation(pt.position-q*Vector3.forward*(round.length*.5f+.18f),q);
  }
  private int NearestTorpDoor(Vector3 p)
	{
		if (torpDoors == null || torpDoors.Length == 0)
		{
			return -1;
		}
		int result = -1;
		float num = float.MaxValue;
		for (int i = 0; i < torpDoors.Length; i++)
		{
			if (!((Object)(object)torpDoors[i] == (Object)null))
			{
				float sqrMagnitude = (torpDoors[i].position - p).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = i;
				}
			}
		}
		return result;
	}

	private int NearestDoor(Vector3 p)
	{
		if (doors == null)
		{
			return -1;
		}
		int result = -1;
		float num = float.MaxValue;
		for (int i = 0; i < doors.Length; i++)
		{
			if (!((Object)(object)doors[i] == (Object)null))
			{
				Vector3 val = doors[i].position - p;
				val.y = 0f;
				float sqrMagnitude = val.sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = i;
				}
			}
		}
		return result;
	}

	private void RecomputeLaunchTimers(bool tube)
	{
		float maxT = Time.time;
		for (int i = 0; i < pending.Count; i++)
		{
			if (pending[i].tube == tube && !pending[i].mast && pending[i].launchAt > maxT)
			{
				maxT = pending[i].launchAt;
			}
		}
		if (tube) lastTube = maxT;
		else lastSilo = maxT;
	}

	private void RunLaunches()
	{
		if (this.pending.Count == 0)
		{
			return;
		}
		float time = Time.time;
		for (int num = this.pending.Count - 1; num >= 0; num--)
		{
			Pending pending = this.pending[num];
			if ((Object)(object)pending.mm == (Object)null)
			{
				if(pending.loaded)Object.Destroy(pending.loaded.gameObject);this.pending.RemoveAt(num);
			}
			else if (!((Object)(object)aircraft != (Object)null) || ((Unit)aircraft).disabled || (!pending.tube && !pending.subLaunch && !FullySurfaced) || (!Permitted(pending.mm.info)))
			{
				try
				{
					pending.mm.ammo=1;Refresh(pending.mm);
				}
				catch
				{
				}
				if(pending.loaded)Object.Destroy(pending.loaded.gameObject);
				this.pending.RemoveAt(num);
				// LV-05: Recompute lastSilo/lastTube from remaining queued items so cancellations never block future launches!
				RecomputeLaunchTimers(pending.tube);
			}
			else if (!(time < pending.launchAt)
				&& (!pending.tube || pending.door < 0 || torpDoorT == null || pending.door >= torpDoorT.Length || !(torpDoorT[pending.door] < 0.96f))
				&& (pending.tube || pending.door < 0 || !(doorT[pending.door] < 0.98f)))
			{
				if(pending.loaded)Object.Destroy(pending.loaded.gameObject);this.pending.RemoveAt(num);
				try
				{
					Align(pending.mm,pending.door,pending.tube);
     pending.mm.ammo=1;
					ParameterInfo[] parameters = AccessTools_Fire().GetParameters();
					for (int i = 0; i < parameters.Length && i < pending.args.Length; i++)
					{
						if (parameters[i].ParameterType == typeof(Vector3) && (Object)(object)rb != (Object)null)
						{
							pending.args[i] = rb.velocity;
						}
					}
					if (pending.subLaunch)
					{
						launchRevealUntil = Mathf.Max(launchRevealUntil, time + 18f);
						launchRevealRcsFrac = Mathf.Max(launchRevealRcsFrac, 0.65f);
						acoustics?.NotifyMissileLaunch(underwaterSlbm: true);
					}
					else if (pending.tube)
					{
						launchRevealUntil = Mathf.Max(launchRevealUntil, time + 10f);
						launchRevealRcsFrac = Mathf.Max(launchRevealRcsFrac, 0.15f);
						acoustics?.NotifyTorpedoLaunch();
					}
					else
					{
						launchRevealUntil = Mathf.Max(launchRevealUntil, time + 18f);
						launchRevealRcsFrac = Mathf.Max(launchRevealRcsFrac, 0.65f);
						acoustics?.NotifyMissileLaunch(underwaterSlbm: false);
					}
					Plugin.BypassFire = true;
					AccessTools_Fire().Invoke(pending.mm, pending.args);
				}
				catch (Exception ex)
				{
					if(pending.mm.GetAmmoLoaded()>0){pending.mm.ammo=1;Refresh(pending.mm);} Plugin.Warn("launch: " + ex);
				}
				finally
				{
					Plugin.BypassFire = false;
				}
				if (pending.tube && pending.door >= 0 && torpDoorCloseAt != null && pending.door < torpDoorCloseAt.Length)
				{
					torpDoorCloseAt[pending.door] = time + 4.0f;
				}
				else if (!pending.tube && pending.door >= 0)
				{
					doorCloseAt[pending.door] = time + 6f;
					if (pending.subLaunch && doorSubOpen != null && pending.door < doorSubOpen.Length)
					{
						doorSubOpen[pending.door] = true;
					}
				}
			}
		}
	}

	public float ReloadProgress(MountedMissile m, float dur)
	{
		if (!emptySince.TryGetValue(m, out var value))
		{
			return 0f;
		}
		return Mathf.Clamp01((Time.time - value) / dur);
	}

	static void Refresh(MountedMissile m){
  var st=R.Get<WeaponStation>(m,"weaponStation");
  if(st!=null){st.AccountAmmo();st.Updated();}
 }
 static bool Rearm(MountedMissile m){
  var st=R.Get<WeaponStation>(m,"weaponStation");if(st==null)return false;
  m.Rearm(1,st);Refresh(m);
  return true;
 }
 private void Reload()
	{
		if (((Unit)aircraft).disabled || Preview)
		{
			return;
		}
		if (!homeSet && Time.time - startedAt > 3f)
		{
			homeSet = true;
			home = ((Component)this).transform.position;
			// LV-08: Store home in GlobalPosition so AtBase survives floating-origin shifts!
			homeGPos = home.ToGlobalPosition();
		}
		float time = Time.time;
		if (time < nextReload)
		{
			return;
		}
		nextReload = time + 0.5f;
		int atBase;
		if (homeSet && FullySurfaced && Mathf.Abs(Speed) < 1.5f)
		{
			float distHome = FastMath.Distance(transform.position.ToGlobalPosition(), homeGPos);
			atBase = ((distHome < 2500f) ? 1 : 0);
		}
		else
		{
			atBase = 0;
		}
		bool nearBase = FullySurfaced && Mathf.Abs(Speed)<2.5f && NearFriendlyBase();
		bool nearShip = FullySurfaced && Mathf.Abs(Speed)<2.5f && NearFriendlyShip();
		bool resupHere = FullySurfaced && Mathf.Abs(Speed) < 2.5f && (atBase != 0 || nearBase || nearShip);
		AtBase = resupHere;
		bool flag = resupHere;
		foreach (MountedMissile mount in Mounts)
		{
			if ((Object)(object)mount == (Object)null)
			{
				continue;
			}
			bool flag2 = R.Get<bool>(mount, "fired");
			bool flag3 = false;
			foreach (Pending item in pending)
			{
				if ((Object)(object)item.mm == (Object)(object)mount)
				{
					flag3 = true;
					break;
				}
			}
			if (!flag2 | flag3)
			{
				emptySince.Remove(mount);
				continue;
			}
			if (!emptySince.ContainsKey(mount))
			{
				emptySince[mount] = time;
			}
			string name = ((Object)((Component)mount).gameObject).name;
			bool isTube = name.StartsWith("aktube_");
			bool isMast = name.StartsWith("akmast_");

 bool isSlbm=!isTube&&!isMast;
 			bool isNukeTorp = Profile.cells==0 || isTube && (Object)(object)((Weapon)mount).info != (Object)null && (Object)(object)((Weapon)mount).info.weaponPrefab != (Object)null && ((Weapon)mount).info.weaponPrefab.GetComponent<Torpedo>() is Torpedo tp && tp.isNuclear;
			float num = isNukeTorp ? 40f : (isTube ? TubeReload : (isMast ? MastReload : (isSlbm ? SlbmReload : SiloReload)));
			if (time - emptySince[mount] < num)
			{
				continue;
			}
			// Realistic reload rules:
			// - Conventional torpedoes: reload from onboard torpReserve (max 16) anywhere, or unlimited at base/tender
			// - Nuclear torpedoes & SLBMs: reload ONLY at base or alongside a friendly supply ship while surfaced
			// - Sail SAMs: reload from onboard samReserve (max 12) anywhere, or at base/tender
			// - Standard deck silos: reload from onboard siloReserve (max 10) when surfaced, or at base/tender
			if (isNukeTorp && (!flag || !FullySurfaced))
			{
				continue;
			}
			if (isTube && !isNukeTorp && torpReserve <= 0 && !flag)
			{
				continue;
			}
			if (isMast && samReserve <= 0 && !flag)
			{
				continue;
			}
			if (isSlbm && (!flag || !FullySurfaced))
			{
				continue;
			}
			if (!isTube && !isMast && !isSlbm && ((!flag && siloReserve <= 0) || !FullySurfaced))
			{
				continue;
			}
			try
			{
				// LV-09: Only consume reserve & clear timer when Rearm actually succeeded!
				if (Rearm(mount))
				{
					if (isTube && !isNukeTorp && !flag)
					{
						torpReserve--;
					}
					else if (isMast && !flag)
					{
						samReserve--;
					}
					else if (!isTube && !isMast && !isSlbm && !flag)
					{
						siloReserve--;
					}
					emptySince.Remove(mount);
					Sound("hydraulic_stop_clunk", ((Component)mount).transform.position, 0.7f, 2f);
				}
			}
			catch (Exception ex)
			{
				Plugin.WarnOnce("rearm " + ex.Message);
			}
		}
		if (flag && time > nextResupply)
		{
			nextResupply = time + 15f;
			if (Profile.cells>0 && torpReserve < MaxTorpReserve)
			{
				torpReserve++;
			}
			if (samReserve < MaxSamReserve)
			{
				samReserve++;
			}
			if (siloReserve < MaxSiloReserve)
			{
				siloReserve++;
			}
		}
	}

	private float baseAt;

	private bool baseNear;

	private bool NearFriendlyBase()
	{
		if (Time.time < baseAt)
		{
			return baseNear;
		}
		baseAt = Time.time + 3f;
		baseNear = false;
		try
		{
			Airbase[] all = Object.FindObjectsOfType<Airbase>();
			Vector3 pos = ((Component)this).transform.position;
			FactionHQ myHq = ((Unit)aircraft).NetworkHQ;
			foreach (Airbase ab in all)
			{
				if ((Object)(object)ab != (Object)null && !ab.disabled && ((Object)(object)myHq == (Object)null || (Object)(object)ab.CurrentHQ == (Object)(object)myHq))
				{
					Vector3 d = ((Component)ab).transform.position - pos;
					d.y = 0f;
					if (d.sqrMagnitude < 16000000f) // within 4 km of friendly base
					{
						baseNear = true;
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private bool NearFriendlyShip()
	{
		if (Time.time < shipAt)
		{
			return shipNear;
		}
		shipAt = Time.time + 5f;
		shipNear = false;
		try
		{
			Ship[] array = Object.FindObjectsOfType<Ship>();
			foreach (Ship val in array)
			{
				if ((Object)(object)val != (Object)null && !((Unit)val).disabled && (Object)(object)((Unit)val).NetworkHQ == (Object)(object)((Unit)aircraft).NetworkHQ)
				{
					Vector3 val2 = ((Component)val).transform.position - ((Component)this).transform.position;
					if (val2.sqrMagnitude < 2250000f && Mathf.Abs(Speed) < 1.5f && FullySurfaced)
					{
						shipNear = true;
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static MethodInfo AccessTools_Fire()
	{
		return fireMi ?? (fireMi = AccessTools.Method(typeof(MountedMissile), "Fire", (Type[])null, (Type[])null));
	}

	private void Sound(string clip, Vector3 at, float vol, float len)
	{
		try
		{
			AudioClip val = Plugin.Clip(clip);
			if ((Object)(object)val == (Object)null)
			{
				return;
			}
			GameObject val2 = new GameObject("AK_snd");
			val2.transform.position = at;
			val2.transform.SetParent(((Component)this).transform, true);
			AudioSource val3 = val2.AddComponent<AudioSource>();
			Plugin.Route(val3);
			val3.clip = val;
			val3.spatialBlend = (InCockpit ? 0.6f : 1f);
			val3.volume = vol;
			val3.minDistance = 20f;
			val3.maxDistance = 1500f;
			val3.loop = len > val.length;
			val3.Play();
			Object.Destroy((Object)(object)val2, len);
			if (clip == "hydraulic_pump_loop")
			{
				AudioClip val4 = Plugin.Clip("hydraulic_stop_clunk");
				if ((Object)(object)val4 != (Object)null)
				{
					AudioSource val5 = val2.AddComponent<AudioSource>();
					Plugin.Route(val5);
					val5.clip = val4;
					val5.spatialBlend = val3.spatialBlend;
					val5.volume = vol;
					val5.minDistance = 20f;
					val5.maxDistance = 1500f;
					val5.PlayDelayed(Mathf.Max(0f, len - 0.4f));
				}
			}
		}
		catch
		{
		}
	}

	private AudioSource Loop(AudioClip c, Vector3 local, float minD, float maxD)
	{
		if ((Object)(object)c == (Object)null)
		{
			return null;
		}
		GameObject val = new GameObject("AK_loop_" + ((Object)c).name);
		val.transform.SetParent(((Component)this).transform, false);
		val.transform.localPosition = local;
		AudioSource val2 = val.AddComponent<AudioSource>();
		Plugin.Route(val2);
		val2.clip = c;
		val2.loop = true;
		val2.spatialBlend = 1f;
		val2.minDistance = minD;
		val2.maxDistance = maxD;
		val2.rolloffMode = (AudioRolloffMode)0;
		val2.dopplerLevel = 0.2f;
		val2.volume = 0f;
		val2.time = Random.value * c.length * 0.9f;
		val2.Play();
		return val2;
	}

	private void SetupAudio()
	{
		try
		{
			engineSrc = Loop(Plugin.ShipEngineClip ?? Plugin.Clip("sub_engine"), new Vector3(0f, -2f, sternZ + 20f), 60f, 3000f);
			waterSrc = Loop(Plugin.ShipWaterClip ?? Plugin.Clip("sea_wash"), new Vector3(0f, deckY, bowZ - 25f), 50f, 2500f);
			interiorSrc = Loop(Plugin.Clip("sub_interior"), ((Object)(object)viewPoint != (Object)null) ? ((Component)this).transform.InverseTransformPoint(viewPoint.position) : Vector3.zero, 3f, 40f);
			if ((Object)(object)interiorSrc != (Object)null)
			{
				interiorSrc.spatialBlend = 0f;
			}
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("audio " + ex.Message);
		}
	}

	private void UpdateAudio(float dt)
	{
		float num = Mathf.Abs(Speed);
		float num2 = Mathf.Clamp01(num / 17f);
		bool disabled = ((Unit)aircraft).disabled;
		if ((Object)(object)engineSrc != (Object)null)
		{
			float num3 = (disabled ? 0f : ((InCockpit ? 0.35f : 0.75f) * (0.35f + 0.65f * Mathf.Max(num2, throttleCmd))));
			engineSrc.volume = Mathf.MoveTowards(engineSrc.volume, num3, dt * 0.5f);
			engineSrc.pitch = 0.75f + 0.45f * num2;
		}
		if ((Object)(object)waterSrc != (Object)null)
		{
			float num4 = (InCockpit ? 0.15f : 0.85f) * Mathf.Clamp01(num / 6f) * ((Submerged && DeckDepth > 2f) ? 0.55f : 1f);
			waterSrc.volume = Mathf.MoveTowards(waterSrc.volume, num4, dt * 0.6f);
			waterSrc.pitch = 0.85f + 0.3f * num2;
		}
		if ((Object)(object)interiorSrc != (Object)null)
		{
			interiorSrc.volume = Mathf.MoveTowards(interiorSrc.volume, (InCockpit && !disabled) ? 0.35f : 0f, dt * 0.8f);
		}
		 }
 private void Update()
	{
		if ((Object)(object)aircraft == (Object)null)
		{
			return;
		}
		float deltaTime = Time.deltaTime;
		if (doorT == null || doorT.Length != ((doors != null) ? doors.Length : 0))
		{
			doorT = new float[(doors != null) ? doors.Length : 0];
		torpDoorT = new float[(torpDoors != null) ? torpDoors.Length : 0];
		}
		if (doorCloseAt == null || doorCloseAt.Length != doorT.Length)
		{
			doorCloseAt = new float[doorT.Length];
			doorSubOpen = new bool[doorT.Length];
		}
		if (torpDoorT == null || torpDoorT.Length != ((torpDoors != null) ? torpDoors.Length : 0))
		{
			torpDoorT = new float[(torpDoors != null) ? torpDoors.Length : 0];
		}
		if (torpDoorCloseAt == null || torpDoorCloseAt.Length != torpDoorT.Length)
		{
			torpDoorCloseAt = new float[torpDoorT.Length];
		}
		UpdateView();
		RunLaunches();
		Reload();
		AnimateDoors(deltaTime);
bool flag2 = !aircraft.gearDeployed && !((Unit)aircraft).disabled;
		mastT = Mathf.MoveTowards(mastT, ((flag2 || DeckDepth < 22f) && !((Unit)aircraft).disabled) ? 1f : 0f, deltaTime / 6f);
		if (masts != null)
		{
			for (int j = 0; j < masts.Length; j++)
			{
				if ((Object)(object)masts[j] != (Object)null)
				{
					masts[j].localPosition = Vector3.Lerp(mastBase[j], mastUp[j], Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(mastT * 1.5f - (float)j * 0.05f)));
				}
			}
		}
		if(head && sensors!=null){
    bool mask=mastT<.75f || head.position.y<SeaY+.4f || aircraft.disabled;
    if(obscured!=mask){
      foreach(var t in sensors)if(t)t.activated=!mask;
      obscured=mask;
    }
    if(mask)foreach(var t in sensors)if(t&&t.activated)t.activated=false;
   }
   float speed = Speed;
		rpm = Mathf.Lerp(rpm, Mathf.Abs(speed) * 7f + throttleCmd * 20f, deltaTime * 0.5f);
		spin = Mathf.Repeat(spin+Mathf.Sign(speed)*rpm*6*deltaTime,360);
		if (screws != null)
		{
			for (int k = 0; k < screws.Length; k++)
			{
				if ((Object)(object)screws[k] != (Object)null)
				{
					screws[k].localRotation = screwBase[k] * Quaternion.AngleAxis((float)((k == 0) ? 1 : (-1)) * spin, Vector3.forward);
				}
			}
		}
		float num = steerCmd;
		float vertSpeed = VertSpeed;
		if (!Authority())
		{
			try
			{
				if (inputs == null)
				{
					inputs = aircraft.GetInputs();
				}
				if (inputs != null)
				{
					num = Mathf.Clamp(inputs.yaw + inputs.roll, -1f, 1f);
				}
			}
			catch
			{
			}
		}
		rudderAng = Mathf.MoveTowards(rudderAng, num * 25f, 15f * deltaTime);
		planeAng = Mathf.MoveTowards(planeAng, Mathf.Clamp((0f - vertSpeed) * 8f, -20f, 20f), 10f * deltaTime);
		if (rudders != null)
		{
			for (int l = 0; l < rudders.Length; l++)
			{
				if ((Object)(object)rudders[l] != (Object)null)
				{
					rudders[l].localRotation = rudderBase[l] * Quaternion.AngleAxis(0f - rudderAng, Vector3.up);
				}
			}
		}
		if (planes != null)
		{
			for (int m = 0; m < planes.Length; m++)
			{
				if ((Object)(object)planes[m] != (Object)null)
				{
					planes[m].localRotation = planeBase[m] * Quaternion.AngleAxis(planeAng, Vector3.right);
				}
			}
		}
		try
		{
			if (baseRcs < 0f && Time.time - startedAt > 2f)
			{
				baseRcs = Profile.rcs;
			}
			if (baseRcs > 0f)
			{
				ref float rCS = ref ((Unit)aircraft).RCS;
				float rcsFrac;
				if (DeckDepth > 12f)
				{
					// Deep submerged: effectively invisible to normal air/ground/ship radars
					rcsFrac = 0.0005f;
				}
				else if (DeckDepth > 2f)
				{
					// Periscope depth: weak mast/sail return at short range
					rcsFrac = 0.18f;
				}
				else
				{
					// Surfaced: full ship-sized radar cross-section
					rcsFrac = 1f;
				}
				if (acoustics != null && Time.time < acoustics.satRevealUntil)
				{
					float rem = acoustics.satRevealUntil - Time.time;
					float revealDecay = Mathf.Clamp01(rem / 18f);
					rcsFrac = Mathf.Max(rcsFrac, 0.65f * revealDecay);
				}
				else if (Time.time < launchRevealUntil)
				{
					float rem = launchRevealUntil - Time.time;
					float revealDecay = Mathf.Clamp01(rem / 18f);
					rcsFrac = Mathf.Max(rcsFrac, launchRevealRcsFrac * revealDecay);
				}
				else
				{
					launchRevealRcsFrac = 0f;
				}
				rCS = baseRcs * rcsFrac;
			}
		}
		catch
		{
		}
		if (Time.time > nextLog)
		{
			nextLog = Time.time + 10f;
			depthLog.Add(Mathf.Max(0f, DeckDepth));
			if (depthLog.Count > 90)
			{
				depthLog.RemoveAt(0);
			}
		}
		if (!Preview)
		{
			UpdateAudio(deltaTime);
			if (!IsLocalPlayer() || ((Unit)aircraft).disabled)
			{
				return;
			}
			HandleGear();
		}
		else if (WaterPreview)
		{
			Vector3 wp = ((Component)this).transform.position;
			wp.y = SeaY + SurfaceFreeboard - deckY;
			((Component)this).transform.position = wp;
			if ((Object)(object)rb != (Object)null)
			{
				rb.position = wp;
			}
		}
	}

	internal void AnimateDoors(float deltaTime){float time = Time.time;
		for (int i = 0; i < doorT.Length; i++)
		{
			if (time >= doorCloseAt[i] && doorSubOpen != null && i < doorSubOpen.Length)
			{
				doorSubOpen[i] = false;
			}
			bool allowSub = doorSubOpen != null && i < doorSubOpen.Length && doorSubOpen[i];
			bool flag = time < doorCloseAt[i] && (!aircraft.gearDeployed || allowSub);
			foreach (Pending item in pending)
			{
				if (!item.tube && item.door == i)
				{
					flag = true;
					break;
				}
			}
			if(!flag && doorT[i]>=1f && doors[i])LaunchMix.PlayHatchClose(doors[i].position,transform,false);
   doorT[i] = Mathf.MoveTowards(doorT[i], flag ? 1f : 0f, deltaTime / 3.2f);
			if ((Object)(object)doors[i] != (Object)null)
			{
				doors[i].localRotation = Quaternion.Slerp(doorBase[i], doorOpen[i], Mathf.SmoothStep(0f, 1f, doorT[i]));
			}
		}
		for (int i = 0; i < torpDoorT.Length; i++)
		{
			bool tOpen = time < torpDoorCloseAt[i];
			foreach (Pending item in pending)
			{
				if (item.tube && item.door == i)
				{
					tOpen = true;
					break;
				}
			}
			if(!tOpen && torpDoorT[i]>=1f && torpDoors[i])LaunchMix.PlayHatchClose(torpDoors[i].position,transform,true);
   torpDoorT[i] = Mathf.MoveTowards(torpDoorT[i], tOpen ? 1f : 0f, deltaTime / TorpDoorTime);
			if ((Object)(object)torpDoors[i] != (Object)null)
			{
				torpDoors[i].localRotation = Quaternion.Slerp(torpDoorBase[i], torpDoorOpen[i], Mathf.SmoothStep(0f, 1f, torpDoorT[i]));
			}
		}
		}
private void UpdateView(){
   var cm=CameraStateManager.i;
   bool inCockpit=!TubeLink.Active && cm && cm.currentState==cm.cockpitState && cm.followingUnit==aircraft && IsLocalPlayer() && !aircraft.disabled;
   InCockpit = inCockpit;

 if(room && room.activeSelf!=inCockpit)room.SetActive(inCockpit);
 }
 private void OnDisable(){if(room)room.SetActive(false);}
 	public void DeliverCargoFraction(int delivered, int total)
	{
		try
		{
			float frac = Mathf.Clamp01((float)delivered / Mathf.Max(1f, (float)total));
			if (delivered >= total)
			{
				torpReserve = MaxTorpReserve;
				samReserve = MaxSamReserve;
				siloReserve = MaxSiloReserve;
			}
			else
			{
				torpReserve = Mathf.Min(MaxTorpReserve, torpReserve + Mathf.CeilToInt((float)(MaxTorpReserve - torpReserve) / Mathf.Max(1f, (float)(total - delivered + 1))));
				samReserve = Mathf.Min(MaxSamReserve, samReserve + Mathf.CeilToInt((float)(MaxSamReserve - samReserve) / Mathf.Max(1f, (float)(total - delivered + 1))));
				siloReserve = Mathf.Min(MaxSiloReserve, siloReserve + Mathf.CeilToInt((float)(MaxSiloReserve - siloReserve) / Mathf.Max(1f, (float)(total - delivered + 1))));
			}
			List<MountedMissile> empty = new List<MountedMissile>();
			foreach (MountedMissile m in Mounts)
			{
				if ((Object)(object)m != (Object)null && R.Get<bool>(m, "fired"))
				{
					empty.Add(m);
				}
			}
			int toRearm = (delivered >= total) ? empty.Count : Mathf.CeilToInt((float)empty.Count / Mathf.Max(1f, (float)(total - delivered + 1)));
			for (int i = 0; i < toRearm && i < empty.Count; i++)
			{
				try
				{
					Rearm(empty[i]);
					emptySince.Remove(empty[i]);
				}
				catch
				{
				}
			}
			Sound("hydraulic_stop_clunk", ((Component)this).transform.TransformPoint(new Vector3(0f, deckY, 32f)), 0.9f, 2f);
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("deliver cargo: " + ex.Message);
		}
	}

	private void HandleGear()
	{
		if (!TubeLink.Active && !DynamicMap.mapMaximized && Plugin.GearPressed())
		{
			if (ResupplyLocked)
			{
				Plugin.Report("RESUPPLY IN PROGRESS - ABORT ON MAP TO DIVE", 3f);
				return;
			}
			bool flag=gearFrame==Time.frameCount?aircraft.gearDeployed:!aircraft.gearDeployed;
			try
			{
				aircraft.SetGear(flag);
			}
			catch (Exception ex)
			{
				Plugin.Warn("SetGear " + ex.Message);
			}
			Plugin.Report(flag ? $"DIVING - DEPTH {depth:F0} m ({Plugin.DepthUpKey.Value} up / {Plugin.DepthDownKey.Value} down)" : "SURFACING", 3f);
		}
	}

	private void LateUpdate()
	{
		try
		{
			if (!((Object)(object)aircraft == (Object)null) && Authority())
			{
				if ((int)aircraft.gearState == 4)
				{
					aircraft.SetGear((LandingGear.GearState)2);
				}
				else if ((int)aircraft.gearState == 3)
				{
					aircraft.SetGear((LandingGear.GearState)1);
				}
			}
		}
		catch
		{
		}
	}

	public Vector3 ExitPoint(int i)
	{
		Vector3 val = (((Object)(object)crewExit != (Object)null) ? crewExit.position : ((Component)this).transform.TransformPoint(new Vector3(0f, sailTopY + 0.2f, -10f)));
		val += ((Component)this).transform.right * ((i % 2 == 0) ? (-1.2f) : 1.2f) + ((Component)this).transform.forward * (0.8f * (float)(i / 2));
		if (val.y < SeaY + 0.5f)
		{
			val.y = SeaY + 0.5f;
		}
		return val;
	}

	public float GetThrust()
	{
		if (!((Object)(object)rb != (Object)null))
		{
			return 0f;
		}
		return rb.mass * 0.2f;
	}

	public float GetMaxThrust()
	{
		if (!((Object)(object)rb != (Object)null))
		{
			return 1f;
		}
		return rb.mass * 0.25f;
	}

	public float GetRPM()
	{
		return rpm;
	}

	public float GetRPMRatio()
	{
		return Mathf.Clamp01(rpm / 160f);
	}

	public void SetInteriorSounds(bool interior)
	{
	}

	private void KeepEvents()
	{
		OnEngineDisable?.Invoke();
		OnEngineDamage?.Invoke();
	}
}
