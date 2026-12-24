using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Akula941;

public enum DefenseMode
{
	AcousticDecoy,
	AntiTorpedo
}

public class AcousticDecoy : MonoBehaviour
{
	public static readonly List<AcousticDecoy> Active = new List<AcousticDecoy>();
	private static Pack cmPack;

	public static Pack GetCmPack()
	{
		if (cmPack == null)
		{
			try { cmPack = Fleet.Read("CM"); } catch (Exception ex) { Plugin.WarnOnce("CM pack: " + ex.Message); }
		}
		return cmPack;
	}

	public Unit owner;
	private Vector3 targetStation;
	private GlobalPosition stationGPos;
	private bool arrived;
	private float age;
	private float maxLife = 65f;
	private ParticleSystem bubbles;
	private Transform rotor;
	private float nextPing;

	public static void Spawn(Vector3 launchPos, Unit owner, Vector3 interceptLocalPos)
	{
		GameObject go = new GameObject("LV_AcousticDecoy");
		go.transform.position = launchPos;
		Vector3 initDir = interceptLocalPos - launchPos;
		initDir.y = 0f;
		if (initDir.sqrMagnitude > 0.01f)
		{
			go.transform.rotation = Quaternion.LookRotation(initDir.normalized, Vector3.up);
		}
		var d = go.AddComponent<AcousticDecoy>();
		d.owner = owner;
		d.targetStation = interceptLocalPos;
		d.stationGPos = interceptLocalPos.ToGlobalPosition();
		Pack pk = GetCmPack();
		if (pk != null && pk.groups.ContainsKey("ADC"))
		{
			Transform vis = new GameObject("LV_AdcVis").transform;
			vis.SetParent(go.transform, false);
			vis.localPosition = new Vector3(0f, 0f, -0.6f);
			Transform[] nodes = pk.Build("ADC", vis, go.layer);
			foreach (Transform t in nodes)
			{
				if (t && t.name.StartsWith("Rotor")) { d.rotor = t; break; }
			}
		}
		d.SetupBubbles();
	}

	public static AcousticDecoy FindLure(Vector3 torpPos, float maxDist, Unit torpTarget)
	{
		AcousticDecoy best = null;
		float bestD = maxDist;
		for (int i = Active.Count - 1; i >= 0; i--)
		{
			AcousticDecoy d = Active[i];
			if (!d)
			{
				Active.RemoveAt(i);
				continue;
			}
			float dist = Vector3.Distance(torpPos, d.transform.position);
			if (dist > bestD)
			{
				continue;
			}
			if (d.owner == null || torpTarget == null || d.owner == torpTarget || dist < 160f)
			{
				bestD = dist;
				best = d;
			}
		}
		return best;
	}

	public void Consume()
	{
		Active.Remove(this);
		Destroy(gameObject);
	}

	private void OnEnable()
	{
		if (!Active.Contains(this))
		{
			Active.Add(this);
		}
	}

	private void OnDisable()
	{
		Active.Remove(this);
	}

	private void SetupBubbles()
	{
		try
		{
			GameObject bgo = new GameObject("LV_DecoyBubbles");
			bgo.transform.SetParent(transform, false);
			bubbles = bgo.AddComponent<ParticleSystem>();
			var main = bubbles.main;
			main.loop = true;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 3.0f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 1.1f);
			main.gravityModifier = -0.2f;
			main.maxParticles = 100;
			main.startColor = new Color(0.35f, 0.98f, 0.9f, 0.65f);
			var em = bubbles.emission;
			em.rateOverTime = 28f;
			var sh = bubbles.shape;
			sh.enabled = true;
			sh.shapeType = ParticleSystemShapeType.Sphere;
			sh.radius = 0.8f;
			var psr = bgo.GetComponent<ParticleSystemRenderer>();
			psr.sharedMaterial = AtlasBooster.SmokeMat();
			psr.shadowCastingMode = ShadowCastingMode.Off;
			bubbles.Play();
		}
		catch
		{
		}
	}

	private void FixedUpdate()
	{
		float dt = Time.fixedDeltaTime;
		age += dt;
		if (age >= maxLife)
		{
			Consume();
			return;
		}
		Vector3 stLocal = stationGPos.ToLocalPosition();
		if (!arrived)
		{
			transform.position = Vector3.MoveTowards(transform.position, stLocal, 22f * dt);
			if (Vector3.Distance(transform.position, stLocal) < 1.2f)
			{
				arrived = true;
			}
		}
		else
		{
			// Hover gently in place emitting acoustic signature
			float bob = Mathf.Sin(age * 1.4f) * 0.25f;
			transform.position = new Vector3(stLocal.x, Mathf.Min(stLocal.y + bob, Datum.LocalSeaY - 2.0f), stLocal.z);
		}
		if (rotor != null)
		{
			rotor.Rotate(0f, 0f, (arrived ? 320f : 900f) * dt);
		}
		if (Time.time >= nextPing)
		{
			nextPing = Time.time + 2.4f;
			LaunchMix.PlayTubeFire(transform.position, 1.65f);
		}
	}
}

public class AntiTorpedo : MonoBehaviour
{
	private Unit target;
	private Unit owner;
	private float speed = 34f;
	private float curSpeed = 16f;
	private float age;
	private float maxLife = 40f;
	private Vector3 velDir;
	private Transform rotor;

	public static void Spawn(Vector3 launchPos, Vector3 launchForward, Unit owner, Unit target)
	{
		GameObject go = new GameObject("LV_AntiTorpedo");
		go.transform.position = launchPos;
		Vector3 fwd = launchForward.sqrMagnitude > 0.01f ? launchForward.normalized : Vector3.forward;
		go.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
		var att = go.AddComponent<AntiTorpedo>();
		att.owner = owner;
		att.target = target;
		att.velDir = fwd;
		Pack pk = AcousticDecoy.GetCmPack();
		if (pk != null && pk.groups.ContainsKey("ATT"))
		{
			Transform vis = new GameObject("LV_AttVis").transform;
			vis.SetParent(go.transform, false);
			vis.localPosition = new Vector3(0f, 0f, -1.2f);
			Transform[] nodes = pk.Build("ATT", vis, go.layer);
			foreach (Transform t in nodes)
			{
				if (t && t.name.StartsWith("Rotor")) { att.rotor = t; break; }
			}
		}
		att.SetupWake();
	}

	private void SetupWake()
	{
		try
		{
			GameObject bgo = new GameObject("LV_ATTWake");
			bgo.transform.SetParent(transform, false);
			ParticleSystem ps = bgo.AddComponent<ParticleSystem>();
			var main = ps.main;
			main.loop = true;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
			main.maxParticles = 140;
			main.startColor = new Color(0.92f, 0.96f, 1f, 0.62f);
			var em = ps.emission;
			em.rateOverTime = 55f;
			var psr = bgo.GetComponent<ParticleSystemRenderer>();
			psr.sharedMaterial = AtlasBooster.SmokeMat();
			psr.shadowCastingMode = ShadowCastingMode.Off;
			ps.Play();
		}
		catch
		{
		}
	}

	private void FixedUpdate()
	{
		float dt = Time.fixedDeltaTime;
		age += dt;
		if (age >= maxLife)
		{
			Destroy(gameObject);
			return;
		}
		if (target == null || target.disabled)
		{
			// Auto-acquire nearest enemy torpedo ahead (allows targetless ATT launch!)
			target = FindNearestThreatTorp(transform.position, owner, 650f);
		}
		curSpeed = Mathf.MoveTowards(curSpeed, speed, 18f * dt);
		if (target != null && !target.disabled)
		{
			Vector3 toTgt = target.transform.position - transform.position;
			float dist = toTgt.magnitude;
			if (dist > 0.1f)
			{
				velDir = Vector3.RotateTowards(velDir, toTgt / dist, 95f * Mathf.Deg2Rad * dt, 0f);
			}
			if (dist <= 11f)
			{
				LaunchMix.PlayClips("att_intercept", transform.position, Datum.origin, 0.85f, 1.0f, 40f, 1800f, 2.5f, "76mmAutoloader", "SeaSpray");
				if (target.TryGetComponent<Torpedo>(out var torp))
				{
					torp.DetonateOnDecoy();
				}
				else
				{
					try
					{
						target.DisableUnit();
					}
					catch
					{
					}
				}
				Destroy(gameObject);
				return;
			}
		}
		Vector3 nextPos = transform.position + velDir * curSpeed * dt;
		nextPos.y = Mathf.Min(nextPos.y, Datum.LocalSeaY - 1.2f);
		transform.position = nextPos;
		transform.rotation = Quaternion.LookRotation(velDir, Vector3.up);
		if (rotor != null)
		{
			rotor.Rotate(0f, 0f, 1400f * dt);
		}
	}

	private static Unit FindNearestThreatTorp(Vector3 myPos, Unit myOwner, float range)
	{
		if (UnitRegistry.allUnits == null) return null;
		Unit best = null;
		float bestD = range;
		for (int i = 0; i < UnitRegistry.allUnits.Count; i++)
		{
			Unit u = UnitRegistry.allUnits[i];
			if (!u || u.disabled || u == myOwner) continue;
			if (myOwner != null && myOwner.NetworkHQ != null && u.NetworkHQ == myOwner.NetworkHQ) continue;
			if (!u.TryGetComponent<Torpedo>(out var trp) || !trp.enabled) continue;
			float d = Vector3.Distance(myPos, u.transform.position);
			if (d < bestD)
			{
				bestD = d;
				best = u;
			}
		}
		return best;
	}
}

public class SubDefense : MonoBehaviour
{
	public const float HoldDuration = 1.25f;

	public DefenseMode mode = DefenseMode.AcousticDecoy;
	public int adcAmmo = 12;
	public int attAmmo = 6;
	public float chargeTime;
	public bool charging;

	private int nextAdcIdx;
	private int nextAttIdx;
	private bool warnedNoTarget;
	private bool requireRelease;
	private SubController sub;

	private static MethodInfo getTargetListMi;
	private static bool targetListSearched;

	private void Start()
	{
		sub = GetComponent<SubController>();
	}

	private static Unit GetSelectedIncomingTorpedo(Unit ownerAc)
	{
		try
		{
			CombatHUD hud = SceneSingleton<CombatHUD>.i;
			if (!hud)
			{
				return null;
			}
			if (!targetListSearched)
			{
				targetListSearched = true;
				getTargetListMi = typeof(CombatHUD).GetMethod("GetTargetList", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			if (getTargetListMi != null && getTargetListMi.Invoke(hud, null) is IEnumerable<Unit> list)
			{
				Unit best = null;
				float bestD = float.MaxValue;
				foreach (Unit u in list)
				{
					if (!u || u.disabled || u == ownerAc)
					{
						continue;
					}
					if (ownerAc != null && ownerAc.NetworkHQ != null && u.NetworkHQ == ownerAc.NetworkHQ)
					{
						continue;
					}
					bool isTorp = u.TryGetComponent<Torpedo>(out var trp) && trp.enabled;
					bool isWaterMissile = (u is Missile) && u.transform.position.y <= Datum.LocalSeaY + 3f;
					if (!isTorp && !isWaterMissile)
					{
						continue;
					}
					float d = Vector3.Distance(ownerAc.transform.position, u.transform.position);
					if (d < bestD)
					{
						bestD = d;
						best = u;
					}
				}
				return best;
			}
		}
		catch
		{
		}
		return null;
	}

	private void Update()
	{
		if (sub == null || !Plugin.IsLocalLeviathan(out var localSub) || localSub != sub || TubeLink.Active || DynamicMap.mapMaximized || Time.timeScale <= 0f)
		{
			// LV-07: Cancel charge & require release whenever map/pause/TV interrupts input!
			charging = false;
			chargeTime = 0f;
			requireRelease = true;
			return;
		}
		var input = GameManager.playerInput;
		if (input == null)
		{
			return;
		}
		if (input.GetButtonDown("Next Countermeasure"))
		{
			mode = (mode == DefenseMode.AcousticDecoy) ? DefenseMode.AntiTorpedo : DefenseMode.AcousticDecoy;
			// LV-07: Reset charge when switching CM mode so held ADC doesn't fire ATT instantly!
			charging = false;
			chargeTime = 0f;
			requireRelease = true;
			Hud.ShowWarning(mode == DefenseMode.AcousticDecoy ? "CM: ACOUSTIC DECOY (ADC)" : "CM: ANTI-TORPEDO (ATT)", 1.6f);
		}

		bool held = input.GetButton("Countermeasures");
		if (!held)
		{
			charging = false;
			chargeTime = 0f;
			warnedNoTarget = false;
			requireRelease = false;
			return;
		}
		// LV-06: One continuous hold fires strictly ONE countermeasure!
		if (requireRelease)
		{
			return;
		}

		int ammo = (mode == DefenseMode.AcousticDecoy) ? adcAmmo : attAmmo;
		if (ammo <= 0)
		{
			if (!warnedNoTarget)
			{
				warnedNoTarget = true;
				Hud.ShowWarning(mode == DefenseMode.AcousticDecoy ? "NO DECOYS REMAINING" : "NO ATT REMAINING", 1.8f);
			}
			return;
		}

		Unit threat = GetSelectedIncomingTorpedo(sub.aircraft);
		charging = true;
		chargeTime += Time.deltaTime;
		if (chargeTime >= HoldDuration)
		{
			chargeTime = 0f;
			charging = false;
			requireRelease = true;
			Launch(threat);
		}
	}

	public bool LaunchAI(DefenseMode m, Unit threat)
	{
		if (sub == null)
		{
			sub = GetComponent<SubController>();
		}
		if (sub == null || sub.aircraft == null || sub.aircraft.disabled)
		{
			return false;
		}
		if (m == DefenseMode.AcousticDecoy && adcAmmo <= 0) return false;
		if (m == DefenseMode.AntiTorpedo && attAmmo <= 0) return false;
		DefenseMode prev = mode;
		mode = m;
		Launch(threat, quiet: true);
		mode = prev;
		return true;
	}

	private void Launch(Unit threat, bool quiet = false)
	{
		if (mode == DefenseMode.AcousticDecoy)
		{
			adcAmmo--;
			Transform port = PickPort(sub.adcPorts, ref nextAdcIdx);
			Vector3 spawnPos = port ? port.position : (transform.position + transform.right * 4f);
			Vector3 dir;
			float targetY;
			if (threat != null)
			{
				dir = threat.transform.position - transform.position;
				dir.y = 0f;
				if (dir.sqrMagnitude < 1f) dir = transform.forward;
				dir.Normalize();
				targetY = Mathf.Min(threat.transform.position.y, Datum.LocalSeaY - 2.5f);
			}
			else
			{
				dir = transform.forward;
				dir.y = 0f;
				dir.Normalize();
				targetY = Mathf.Min(transform.position.y, Datum.LocalSeaY - 3.0f);
			}
			float offsetDist = UnityEngine.Random.Range(35f, 48f);
			Vector3 station = transform.position + dir * offsetDist;
			station.y = targetY;
			AcousticDecoy.Spawn(spawnPos, sub.aircraft, station);
			LaunchMix.PlayTubeFire(spawnPos, 1.35f);
			if (!quiet && sub.IsLocalPlayer())
			{
				Hud.ShowWarning($"DECOY DEPLOYED ({adcAmmo} LEFT)", 2.0f);
			}
		}
		else
		{
			attAmmo--;
			Transform port = PickPort(sub.attPorts, ref nextAttIdx);
			Vector3 spawnPos = port ? port.position : (transform.position + transform.forward * 6f);
			Vector3 fwd = (threat != null) ? (threat.transform.position - spawnPos).normalized : transform.forward;
			AntiTorpedo.Spawn(spawnPos, fwd, sub.aircraft, threat);
			LaunchMix.PlayTubeFire(spawnPos, 1.15f);
			if (!quiet && sub.IsLocalPlayer())
			{
				Hud.ShowWarning($"ATT LAUNCHED ({attAmmo} LEFT)", 2.0f);
			}
		}
	}

	private static Transform PickPort(Transform[] ports, ref int idx)
	{
		if (ports == null || ports.Length == 0)
		{
			return null;
		}
		Transform p = ports[idx % ports.Length];
		idx = (idx + 1) % ports.Length;
		return p;
	}
}
