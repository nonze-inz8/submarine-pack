using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public class MirvWarhead : MonoBehaviour
{
	public bool isNuclear;

	public float reentrySpeed = 1280f;

	public float turnRate = 26f;

	private Missile ms;

	private Rigidbody rb;

	private Unit assignedUnit;

	private Unit subOwner;

	private GlobalPosition globalTargetPoint;

	private bool hasPoint;

	private bool groundRefined;

	private float t;

	private ParticleSystem contrailPs;

	private Light glow;

	public float Age => t;

	public void Assign(Unit target, Vector3 localPoint, bool usePoint, Unit launchOwner = null)
	{
		assignedUnit = target;
		subOwner = launchOwner;
		globalTargetPoint = localPoint.ToGlobalPosition();
		hasPoint = usePoint;
		groundRefined = false;
		if ((Object)(object)ms != (Object)null)
		{
			if ((Object)(object)launchOwner != (Object)null)
			{
				ms.NetworkownerID = launchOwner.persistentID;
			}
			if ((Object)(object)target != (Object)null)
			{
				try
				{
					ms.SetTarget(target);
				}
				catch
				{
				}
			}
		}
	}

	private void OnEnable()
	{
		t = 0f;
		ms = ((Component)this).GetComponent<Missile>();
		rb = ((Component)this).GetComponent<Rigidbody>();
		ForceArm();
		CutDonorFx();
		StartDatumContrail();
	}

	private void Start()
	{
		ForceArm();
		CutDonorFx();
	}

	private void ForceArm()
	{
		if ((Object)(object)ms == (Object)null)
		{
			return;
		}
		try
		{
			ms.Arm();
			R.Set(ms, "impactFuse", true);
		}
		catch
		{
		}
	}

	private void CutDonorFx()
	{
		try
		{
			ParticleSystem[] ps = ((Component)this).GetComponentsInChildren<ParticleSystem>(true);
			foreach (ParticleSystem p in ps)
			{
				if (!((Object)p).name.StartsWith("RV_"))
				{
					p.Stop(true, (ParticleSystemStopBehavior)0);
				}
			}
			TrailEmitter[] tes = ((Component)this).GetComponentsInChildren<TrailEmitter>(true);
			foreach (TrailEmitter te in tes)
			{
				te.StopTrail();
				te.enabled = false;
			}
			TrailRenderer[] trs = ((Component)this).GetComponentsInChildren<TrailRenderer>(true);
			foreach (TrailRenderer tr in trs)
			{
				tr.emitting = false;
				tr.enabled = false;
			}
			AudioSource[] auds = ((Component)this).GetComponentsInChildren<AudioSource>(true);
			foreach (AudioSource a in auds)
			{
				a.volume = 0f;
				a.Stop();
			}
		}
		catch
		{
		}
	}

	private void StartDatumContrail()
	{
		try
		{
			// Datum.origin Custom simulation space ParticleSystem -> 100% immune to Floating Origin jumps!
			GameObject go = new GameObject("RV_contrail_ps")
			{
				layer = ((Component)this).gameObject.layer
			};
			go.transform.SetParent(((Component)this).transform, false);
			go.transform.localPosition = new Vector3(0f, 0f, -0.95f);

			contrailPs = go.AddComponent<ParticleSystem>();
			contrailPs.Stop(true, (ParticleSystemStopBehavior)0);

			ParticleSystem.MainModule main = contrailPs.main;
			main.loop = true;
			main.playOnAwake = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 1.0f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.97f, 1f, 0.42f), new Color(0.85f, 0.89f, 0.94f, 0.25f));
			main.simulationSpace = (ParticleSystemSimulationSpace)2;
			main.customSimulationSpace = Datum.origin;
			main.maxParticles = 1500;

			ParticleSystem.EmissionModule em = contrailPs.emission;
			em.rateOverTime = new ParticleSystem.MinMaxCurve(65f);

			ParticleSystem.SizeOverLifetimeModule sz = contrailPs.sizeOverLifetime;
			sz.enabled = true;
			sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe[2]
			{
				new Keyframe(0f, 0.55f),
				new Keyframe(1f, 2.2f)
			}));

			ParticleSystem.ColorOverLifetimeModule col = contrailPs.colorOverLifetime;
			col.enabled = true;
			Gradient g = new Gradient();
			g.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(new Color(0.86f, 0.88f, 0.92f), 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(0.45f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
			col.color = new ParticleSystem.MinMaxGradient(g);

			ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
			((Renderer)pr).sharedMaterial = AtlasBooster.SmokeMat();
			((Renderer)pr).shadowCastingMode = (ShadowCastingMode)0;
			((Renderer)pr).receiveShadows = false;
			contrailPs.Play();

			GameObject glowGo = new GameObject("RV_glow");
			glowGo.transform.SetParent(((Component)this).transform, false);
			glowGo.transform.localPosition = new Vector3(0f, 0f, 0.9f);
			glow = glowGo.AddComponent<Light>();
			glow.type = (LightType)2;
			glow.color = new Color(0.95f, 0.96f, 1f);
			glow.range = 16f;
			glow.intensity = 2.2f;
			glow.shadows = (LightShadows)0;
		}
		catch
		{
		}
	}

	private void DetonateNow(Vector3 atPos, bool hitTerrain)
	{
		if ((Object)(object)ms == (Object)null || ((Unit)ms).disabled)
		{
			return;
		}
		if ((Object)(object)subOwner != (Object)null)
		{
			ms.NetworkownerID = subOwner.persistentID;
		}
		ForceArm();
		if ((Object)(object)rb != (Object)null)
		{
			rb.position = atPos;
		}
		((Component)this).transform.position = atPos;
		Plugin.Detonate(ms, hitTerrain);
	}

	private void FixedUpdate()
	{
		if ((Object)(object)rb == (Object)null || rb.isKinematic || ((Object)(object)ms != (Object)null && ((Unit)ms).disabled))
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		t += dt;

		if (t < 0.8f)
		{
			CutDonorFx();
		}
		ForceArm();

		if (t > 0.35f && (Object)(object)ms != (Object)null && !ms.IsTangible())
		{
			try
			{
				ms.SetTangible(true);
			}
			catch
			{
			}
		}

		if ((Object)(object)assignedUnit == (Object)null && !hasPoint && (Object)(object)ms != (Object)null)
		{
			try
			{
				assignedUnit = R.Get<Unit>(ms, "target");
			}
			catch
			{
			}
		}

		Vector3 pos = ((Component)this).transform.position;
		Vector3 dest;
		bool validDest = false;
		Vector3 tgtVel = Vector3.zero;

		if ((Object)(object)assignedUnit != (Object)null && !assignedUnit.disabled)
		{
			dest = ((Component)assignedUnit).transform.position;
			globalTargetPoint = dest.ToGlobalPosition();
			hasPoint = true;
			validDest = true;
			Rigidbody trb = ((Component)assignedUnit).GetComponent<Rigidbody>();
			if ((Object)(object)trb != (Object)null)
			{
				tgtVel = trb.velocity;
			}
		}
		else if (hasPoint)
		{
			// Convert GlobalPosition -> current local Unity space (100% immune to Floating Origin shifts!)
			dest = globalTargetPoint.ToLocalPosition();
			validDest = true;
		}
		else
		{
			dest = pos + rb.velocity.normalized * 5000f;
		}

		rb.AddForce(-Physics.gravity * 0.65f, (ForceMode)5);
		float spd = rb.velocity.magnitude;
		float wantSpd = Mathf.MoveTowards(Mathf.Max(spd, 600f), reentrySpeed, 260f * dt);
		Vector3 dir = (spd > 1f) ? (rb.velocity / spd) : ((Component)this).transform.forward;

		if (validDest)
		{
			// Once close enough that terrain colliders are loaded, refine ground target Y so it is ALWAYS on the real ground!
			bool hasLiveUnit = (Object)(object)assignedUnit != (Object)null && !assignedUnit.disabled;
			if (!hasLiveUnit && !groundRefined)
			{
				Vector3 hDelta = dest - pos;
				hDelta.y = 0f;
				if (hDelta.sqrMagnitude < 4500f * 4500f)
				{
					groundRefined = true;
					float topY = Mathf.Max(pos.y + 500f, 5000f);
					if (Physics.Raycast(new Vector3(dest.x, topY, dest.z), Vector3.down, out RaycastHit gHit, topY + 2000f, PhysicsLayers.StaticsMask))
					{
						dest.y = Mathf.Max(gHit.point.y, Datum.LocalSeaY);
						globalTargetPoint = dest.ToGlobalPosition();
					}
					else
					{
						dest.y = Datum.LocalSeaY;
						globalTargetPoint = dest.ToGlobalPosition();
					}
				}
			}

			float dist = Vector3.Distance(pos, dest);
			float tGo = Mathf.Clamp(dist / Mathf.Max(wantSpd, 250f), 0f, 4f);
			// For ground-point warheads, aim slightly into the surface so they drive cleanly into the terrain collider (never airburst!)
			Vector3 aim = hasLiveUnit ? (dest + tgtVel * tGo) : (dest - Vector3.up * 12f);

			float altAgl = Mathf.Max(0f, pos.y - Datum.LocalSeaY);
			float atmFactor = Mathf.Lerp(1.6f, 0.7f, Mathf.Clamp01(altAgl / 15000f));
			float maxG = 16f * atmFactor;
			float gRate = Mathf.Clamp((maxG * 9.81f / Mathf.Max(200f, wantSpd)) * Mathf.Rad2Deg, 8f, Mathf.Max(8f, turnRate));
			float rate = (t < 0.35f) ? 6f : gRate;
			Vector3 toAim = aim - pos;
			if (toAim.sqrMagnitude > 1f)
			{
				Quaternion curQ = Quaternion.LookRotation(dir);
				Quaternion wantQ = Quaternion.LookRotation(toAim.normalized);
				Quaternion nextQ = Quaternion.RotateTowards(curQ, wantQ, rate * dt);
				dir = nextQ * Vector3.forward;
			}

			// Direct-hit fuse ONLY for live surface/ship unit targets (all ground-point warheads detonate strictly on terrain/water impact!)
			if (hasLiveUnit && t > 0.45f)
			{
				float fuseDist = Mathf.Max(14f, wantSpd * dt * 1.35f);
				bool passing = t > 1.2f && dist < 24f && Vector3.Dot(dest - pos, dir) < 0f;
				if (dist <= fuseDist || passing)
				{
					Vector3 boomPos = dest + Vector3.up * 0.5f;
					bool terrainHit = dest.y > Datum.LocalSeaY + 1.5f;
					DetonateNow(boomPos, terrainHit);
					return;
				}
			}
		}

		rb.velocity = dir * wantSpd;
		rb.MoveRotation(Quaternion.LookRotation(dir));
		rb.angularVelocity = Vector3.zero;

		if (t > 0.6f)
		{
			float stepDist = wantSpd * dt * 1.45f;
			int impactMask = (int)PhysicsLayers.StaticsMask | (int)PhysicsLayers.ShipsMask | (int)PhysicsLayers.DefaultMask;
			if (Physics.Linecast(pos, pos + dir * stepDist, out RaycastHit hit, impactMask))
			{
				Vector3 boomPos = hit.point + hit.normal * 0.4f;
				DetonateNow(boomPos, true);
				return;
			}
		}

		if (t > 0.8f && pos.y <= Datum.LocalSeaY + 1.2f)
		{
			Vector3 seaPos = new Vector3(pos.x, Datum.LocalSeaY + 0.4f, pos.z);
			DetonateNow(seaPos, false);
			return;
		}

		if (t > 120f)
		{
			DetonateNow(pos, false);
		}
	}

	private void OnDestroy()
	{
		try
		{
			if ((Object)(object)contrailPs != (Object)null)
			{
				contrailPs.transform.SetParent(Datum.origin, true);
				contrailPs.Stop(false, (ParticleSystemStopBehavior)1);
				Object.Destroy((Object)(object)((Component)contrailPs).gameObject, 3f);
			}
		}
		catch
		{
		}
	}
}
