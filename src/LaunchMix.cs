using UnityEngine;

namespace Akula941;

public static class LaunchMix
{
	public static AudioSource PlayClips(string tag, Vector3 at, Transform parent, float gain, float pitch, float minD, float maxD, float maxDur, params string[] candidates)
	{
		try
		{
			AudioClip clip = Plugin.Clip(candidates);
			if (!clip)
			{
				return null;
			}
			GameObject cue = new GameObject("LV / " + tag);
			cue.transform.position = at;
			if (parent)
			{
				cue.transform.SetParent(parent, true);
			}
			AudioSource a = cue.AddComponent<AudioSource>();
			a.playOnAwake = false;
			Plugin.Route(a);
			a.clip = clip;
			a.pitch = Mathf.Clamp(pitch, 0.4f, 2.2f);
			a.volume = Mathf.Clamp01(gain);
			a.dopplerLevel = 0.15f;
			a.minDistance = minD;
			a.maxDistance = maxD;
			a.spatialBlend = 0.92f;
			a.rolloffMode = AudioRolloffMode.Logarithmic;
			float life = (maxDur > 0f) ? maxDur : (clip.length / Mathf.Max(0.4f, a.pitch) + 0.25f);
			a.loop = maxDur > clip.length / Mathf.Max(0.4f, a.pitch) + 0.1f;
			a.Play();
			Object.Destroy(cue, life);
			return a;
		}
		catch (System.Exception ex)
		{
			Plugin.WarnOnce("LaunchMix " + ex.Message);
			return null;
		}
	}

	public static void PlayHatchOpen(Vector3 at, Transform parent, bool tube, float duration)
	{
		PlayClips("hatch_open", at, parent, tube ? 0.34f : 0.42f, tube ? 1.08f : 0.94f, 18f, 950f, duration, "hydraulic_pump_loop", "76mmAutoloader", "railgun_reload");
	}

	public static void PlayHatchClose(Vector3 at, Transform parent, bool tube)
	{
		PlayClips("hatch_close", at, parent, tube ? 0.26f : 0.32f, tube ? 1.05f : 0.86f, 16f, 800f, 0.9f, "76mmAutoloader", "RAM45BoatSoftLaunch");
	}

	public static void PlayColdEject(Vector3 at, Transform parent, bool slbm)
	{
		PlayClips("cold_eject", at, parent, slbm ? 0.72f : 0.58f, slbm ? 0.84f : 1.02f, 45f, 2600f, 3.2f, "RAM45BoatSoftLaunch", "cold_launch_vertical");
	}

	public static void PlayWaterBreach(Vector3 at)
	{
		PlayClips("breach_splash", at, Datum.origin, 0.75f, 0.92f, 55f, 2800f, 3.0f, "SeaSpray", "ShipBow", "ShipWake");
		GameObject water = GameAssets.i ? GameAssets.i.rotorStrike_water : null;
		if (water)
		{
			Object.Destroy(Object.Instantiate(water, new Vector3(at.x, Datum.LocalSeaY, at.z), Quaternion.LookRotation(Vector3.up, Vector3.forward)), 12f);
		}
	}

	public static void PlayIgnition(Vector3 at, bool slbm, bool highEnergy)
	{
		if (slbm)
		{
			PlayClips("slbm_ignite", at, Datum.origin, 0.98f, 0.82f, 180f, 6500f, 0f, "R9_Launch_Naval", "rocket_launch_heavy", "slbm_main_ignite");
			PlayClips("slbm_roar", at, Datum.origin, 0.72f, 0.88f, 150f, 5500f, 5.5f, "rocket_launch_heavy", "ASHM_Launch");
		}
		else if (highEnergy)
		{
			PlayClips("hyper_ignite", at, Datum.origin, 0.92f, 1.06f, 140f, 5200f, 0f, "ASHM_Launch", "R9_Launch_Naval", "sam_launch_fast");
			PlayClips("hyper_punch", at, Datum.origin, 0.68f, 1.18f, 120f, 4500f, 3.5f, "R9_Launch_Naval", "rocket_launch_heavy");
		}
		else
		{
			PlayClips("vls_ignite", at, Datum.origin, 0.85f, 0.96f, 120f, 4200f, 0f, "ASHM_Launch", "R9_Launch_Naval", "sam_launch_fast");
		}
	}

	public static void PlayScramjetLight(Vector3 at)
	{
		PlayClips("scramjet_light", at, Datum.origin, 0.88f, 1.24f, 150f, 5500f, 3.2f, "R9_Launch_Naval", "ASHM_Launch", "sam_launch_fast");
	}

	public static void PlayStageSep(Vector3 at, bool heavy)
	{
		PlayClips("stage_sep", at, Datum.origin, heavy ? 0.52f : 0.42f, heavy ? 1.15f : 1.38f, 65f, 2600f, 1.2f, "RAM45BoatSoftLaunch", "76mmAutoloader");
	}

	public static void PlayTubeFire(Vector3 at, float pitch)
	{
		PlayClips("tube_launch", at, Datum.origin, 0.78f, pitch, 35f, 1800f, 0f, "torpedo_launch", "RAM45BoatSoftLaunch");
		PlayClips("tube_pop", at, Datum.origin, 0.42f, pitch * 0.92f, 30f, 1400f, 1.6f, "RAM45BoatSoftLaunch", "SeaSpray");
	}
}

public sealed class DepartureMist : MonoBehaviour
{
	private Transform follow;

	private ParticleSystem ps;

	private float z;

	private float life;

	public static DepartureMist Begin(Transform missile, float tail, bool cruise, bool slbm = false, bool highEnergy = false)
	{
		Vector3 pos = missile.TransformPoint(Vector3.back * tail);
		LaunchMix.PlayIgnition(pos, slbm, highEnergy);
		GameObject go = new GameObject("LV / launch vapour")
		{
			layer = missile.gameObject.layer
		};
		go.transform.SetParent(Datum.origin, false);
		go.transform.position = pos;
		Object.Destroy(go, 14f);
		DepartureMist puff = go.AddComponent<DepartureMist>();
		puff.z = -tail;
		puff.follow = missile;
		puff.life = slbm ? 7.5f : (highEnergy ? 5.2f : 4.2f);
		try
		{
			ParticleSystem p = (puff.ps = go.AddComponent<ParticleSystem>());
			p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = p.main;
			main.loop = false;
			main.duration = puff.life;
			main.playOnAwake = false;
			main.maxParticles = 650;
			main.simulationSpace = ParticleSystemSimulationSpace.Custom;
			main.customSimulationSpace = Datum.origin;
			main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.2f);
			float minS = slbm ? 7.5f : (cruise ? 3.8f : 5.2f);
			float maxS = slbm ? 12.5f : (cruise ? 6.8f : 8.8f);
			main.startSize = new ParticleSystem.MinMaxCurve(minS, maxS);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.75f, 0.79f, 0.72f), new Color(0.96f, 0.97f, 0.99f, 0.86f));
			ParticleSystem.EmissionModule em = p.emission;
			em.rateOverTime = slbm ? 16f : 10f;
			em.rateOverDistance = slbm ? 0.45f : 0.34f;
			ParticleSystem.ShapeModule sh = p.shape;
			sh.enabled = true;
			sh.shapeType = ParticleSystemShapeType.Sphere;
			sh.radius = slbm ? 0.85f : 0.52f;
			ParticleSystem.SizeOverLifetimeModule size = p.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 3.5f));
			ParticleSystem.ColorOverLifetimeModule alpha = p.colorOverLifetime;
			alpha.enabled = true;
			Gradient grad = new Gradient();
			grad.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(new Color(0.85f, 0.88f, 0.92f), 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(0.95f, 0f),
				new GradientAlphaKey(0.52f, 0.25f),
				new GradientAlphaKey(0f, 1f)
			});
			alpha.color = grad;
			ParticleSystemRenderer renderer = p.GetComponent<ParticleSystemRenderer>();
			renderer.sharedMaterial = AtlasBooster.SmokeMat();
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			p.Play();
			p.Emit(slbm ? 48 : 34);
		}
		catch (System.Exception ex)
		{
			Plugin.WarnOnce("Launch vapour " + ex.Message);
		}
		return puff;
	}

	public void Shift(float offset)
	{
		z = offset;
	}

	public void StopMist()
	{
		life = 0f;
		if (ps)
		{
			ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
		}
	}

	private void LateUpdate()
	{
		life -= Time.deltaTime;
		if (!follow || !follow.gameObject.activeInHierarchy || life <= 0f)
		{
			if (ps)
			{
				ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
			}
			enabled = false;
			return;
		}
		transform.position = follow.TransformPoint(Vector3.forward * z);
	}
}
