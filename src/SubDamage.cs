using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Akula941;

public class SubDamage : MonoBehaviour
{
	public static readonly List<SubDamage> All = new List<SubDamage>();

	private sealed class Breach
	{
		public Vector3 localPos;
		public float severity;
		public GameObject decal;
		public ParticleSystem bubbles;
	}

	public float floodLevel;
	public float floodRate;
	public float floodListDeg;
	public float floodTrimDeg;
	public float hullIntegrity = 1f;
	public bool sinking;
	public int BreachCount => breaches.Count;

	private SubController sub;
	private UnitPart rootPart;
	private Collider[] cachedCols;
	private float maxHp = 5000f;
	private readonly List<Breach> breaches = new List<Breach>();
	private float extraBreachSeverity;
	private bool applyingBlast;
	private float lastHitAt;
	private float nextGroanAt;
	private bool fatalTriggered;

	private static Material crackMat;
	private static Texture2D crackTex;

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void Start()
	{
		sub = GetComponent<SubController>();
		rootPart = GetComponent<UnitPart>();
		cachedCols = GetComponentsInChildren<Collider>(includeInactive: false);
		if (rootPart != null)
		{
			maxHp = Mathf.Max(1000f, rootPart.hitPoints);
			rootPart.onApplyDamage += OnPartDamage;
		}
	}

	private void OnDestroy()
	{
		if (rootPart != null)
		{
			rootPart.onApplyDamage -= OnPartDamage;
		}
		All.Remove(this);
	}

	private void OnPartDamage(UnitPart.OnApplyDamage dmg)
	{
		if (rootPart == null)
		{
			return;
		}
		hullIntegrity = Mathf.Clamp01(dmg.hitPoints / Mathf.Max(1f, maxHp));
		if (applyingBlast)
		{
			// LV-03: ApplyUnderwaterBlast calls NotifyHit with the exact closest hull point
			if (hullIntegrity <= 0.12f) sinking = true;
			return;
		}
		float total = dmg.pierceDamage + dmg.blastDamage + dmg.fireDamage + dmg.impactDamage;
		if (total > 8f)
		{
			Vector3 randomHull = PickHullPoint(null);
			AddBreach(randomHull, Mathf.Clamp(total / 250f, 0.2f, 2.2f));
		}
		if (hullIntegrity <= 0.12f)
		{
			sinking = true;
		}
	}

	public void NotifyHit(Vector3 worldHitPos, float rawDamage, bool isBlast)
	{
		if (rawDamage <= 4f && !isBlast)
		{
			return;
		}
		float sev = Mathf.Clamp(rawDamage / (isBlast ? 180f : 120f), 0.15f, 2.8f);
		if (isBlast || rawDamage > 22f || Time.time - lastHitAt > 0.6f)
		{
			lastHitAt = Time.time;
			Vector3 lp = transform.InverseTransformPoint(worldHitPos);
			AddBreach(lp, sev);
		}
	}

	public static void ApplyUnderwaterBlast(Vector3 worldPos, float radius, float yield, bool isNuclear, Unit dealer)
	{
		float effRadius = Mathf.Max(radius, isNuclear ? 380f : 28f);
		for (int i = All.Count - 1; i >= 0; i--)
		{
			SubDamage sd = All[i];
			if (sd == null || !sd.isActiveAndEnabled)
			{
				continue;
			}
			float dist = Vector3.Distance(sd.transform.position, worldPos);
			// LV-20: Fast broad-phase reject before touching any colliders (zero GC alloc on distant blasts!)
			if (dist > effRadius + 130f)
			{
				continue;
			}
			Collider[] cols = sd.cachedCols;
			if (cols == null || cols.Length == 0)
			{
				cols = sd.cachedCols = sd.GetComponentsInChildren<Collider>(includeInactive: false);
			}
			Vector3 closest = sd.transform.position;
			float minDist = dist;
			for (int c = 0; c < cols.Length; c++)
			{
				Collider col = cols[c];
				if (col != null && col.enabled && !col.isTrigger)
				{
					Vector3 cp = col.ClosestPoint(worldPos);
					float cd = Vector3.Distance(cp, worldPos);
					if (cd < minDist)
					{
						minDist = cd;
						closest = cp;
					}
				}
			}
			if (minDist > effRadius)
			{
				continue;
			}
			float falloff = Mathf.Clamp01(1f - (minDist / effRadius));
			float shock = falloff * falloff;
			float blastDmg = (isNuclear ? Mathf.Min(yield, 45000f) * 0.25f : Mathf.Max(yield, 350f) * 1.45f) * shock;
			if (blastDmg < 5f)
			{
				continue;
			}
			if (sd.rootPart != null)
			{
				PersistentID dealerId = dealer ? dealer.persistentID : PersistentID.None;
				sd.applyingBlast = true;
				try
				{
					sd.rootPart.TakeDamage(blastDmg * 0.35f, blastDmg, 1f, 0f, 0f, dealerId);
				}
				finally
				{
					sd.applyingBlast = false;
				}
				sd.hullIntegrity = Mathf.Clamp01(sd.rootPart.hitPoints / Mathf.Max(1f, sd.maxHp));
			}
			sd.NotifyHit(closest, blastDmg, true);
			if (sd.sub != null && sd.sub.aircraft != null && GameManager.IsLocalAircraft(sd.sub.aircraft))
			{
				Hud.ShowWarning(isNuclear ? "NUCLEAR SHOCKWAVE — HULL BREACH!" : $"SHOCK DAMAGE {minDist:0}M — FLOODING!", 2.5f);
			}
		}
	}

	private Vector3 PickHullPoint(Vector3? preferredWorld)
	{
		if (preferredWorld.HasValue)
		{
			return transform.InverseTransformPoint(preferredWorld.Value);
		}
		float len = (sub != null) ? (sub.bowZ - sub.sternZ) : 140f;
		float z = UnityEngine.Random.Range(-len * 0.35f, len * 0.35f);
		float beam = (sub != null) ? sub.Profile.beam * 0.45f : 6f;
		float x = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * beam;
		float y = UnityEngine.Random.Range(-2.5f, 3.0f);
		return new Vector3(x, y, z);
	}

	private static Material GetCrackMaterial()
	{
		if (crackMat != null)
		{
			return crackMat;
		}
		int sz = 128;
		crackTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
		Color[] px = new Color[sz * sz];
		for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);
		System.Random rng = new System.Random(1337);
		// Draw dark jagged hull breach & radial fractures
		int cx = sz / 2;
		int cy = sz / 2;
		for (int y = 0; y < sz; y++)
		{
			for (int x = 0; x < sz; x++)
			{
				float dx = (x - cx) / (float)cx;
				float dy = (y - cy) / (float)cy;
				float r = Mathf.Sqrt(dx * dx + dy * dy);
				if (r < 0.24f)
				{
					float a = Mathf.Clamp01(1f - r / 0.26f);
					px[y * sz + x] = new Color(0.03f, 0.04f, 0.05f, a * 0.96f);
				}
			}
		}
		for (int arm = 0; arm < 7; arm++)
		{
			float ang = (arm / 7f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
			float x = cx;
			float y = cy;
			for (int step = 0; step < 48; step++)
			{
				int ix = Mathf.Clamp(Mathf.RoundToInt(x), 1, sz - 2);
				int iy = Mathf.Clamp(Mathf.RoundToInt(y), 1, sz - 2);
				float a = Mathf.Clamp01(1f - step / 50f);
				px[iy * sz + ix] = new Color(0.02f, 0.03f, 0.04f, Mathf.Max(px[iy * sz + ix].a, a * 0.92f));
				px[(iy + 1) * sz + ix] = new Color(0.08f, 0.11f, 0.14f, Mathf.Max(px[(iy + 1) * sz + ix].a, a * 0.6f));
				ang += ((float)rng.NextDouble() - 0.5f) * 0.45f;
				x += Mathf.Cos(ang) * 1.15f;
				y += Mathf.Sin(ang) * 1.15f;
			}
		}
		crackTex.SetPixels(px);
		crackTex.Apply();

		Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
		crackMat = new Material(sh);
		crackMat.color = Color.white;
		if (crackMat.HasProperty("_BaseMap")) crackMat.SetTexture("_BaseMap", crackTex);
		if (crackMat.HasProperty("_MainTex")) crackMat.SetTexture("_MainTex", crackTex);
		if (crackMat.HasProperty("_Surface")) crackMat.SetFloat("_Surface", 1f);
		crackMat.renderQueue = 3000;
		return crackMat;
	}

	private void AddBreach(Vector3 localPos, float severity)
	{
		if (breaches.Count >= 12)
		{
			// LV-26: Preserve extra severity so flooding keeps increasing past 12 visual breaches!
			extraBreachSeverity += severity;
			return;
		}
		float beam = (sub != null) ? sub.Profile.beam * 0.47f : 6f;
		float len = (sub != null) ? (sub.bowZ - sub.sternZ) * 0.42f : 60f;
		localPos.x = Mathf.Clamp(localPos.x, -beam, beam);
		localPos.z = Mathf.Clamp(localPos.z, -len, len);
		localPos.y = Mathf.Clamp(localPos.y, -4f, 4.5f);

		var b = new Breach { localPos = localPos, severity = severity };

		try
		{
			GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
			quad.name = "LV_HullBreach";
			Collider c = quad.GetComponent<Collider>();
			if (c) Destroy(c);
			quad.transform.SetParent(transform, false);
			quad.transform.localPosition = localPos + new Vector3(Mathf.Sign(localPos.x) * 0.12f, 0f, 0f);
			Vector3 outward = new Vector3(localPos.x, 0f, 0f);
			if (outward.sqrMagnitude < 0.01f) outward = Vector3.right;
			quad.transform.localRotation = Quaternion.LookRotation(-outward.normalized, Vector3.up);
			float size = Mathf.Clamp(1.8f + severity * 1.4f, 1.8f, 5.2f);
			quad.transform.localScale = new Vector3(size, size, 1f);
			MeshRenderer mr = quad.GetComponent<MeshRenderer>();
			if (mr)
			{
				mr.sharedMaterial = GetCrackMaterial();
				mr.shadowCastingMode = ShadowCastingMode.Off;
			}
			b.decal = quad;
		}
		catch
		{
		}

		try
		{
			GameObject bgo = new GameObject("LV_BreachBubbles");
			bgo.transform.SetParent(transform, false);
			bgo.transform.localPosition = localPos;
			ParticleSystem ps = bgo.AddComponent<ParticleSystem>();
			var main = ps.main;
			main.loop = true;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.8f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 1.05f);
			main.gravityModifier = -0.35f;
			main.maxParticles = 120;
			main.startColor = new Color(0.85f, 0.94f, 1f, 0.55f);
			var em = ps.emission;
			em.rateOverTime = 24f + severity * 18f;
			var sh = ps.shape;
			sh.enabled = true;
			sh.shapeType = ParticleSystemShapeType.Sphere;
			sh.radius = 0.6f + severity * 0.4f;
			var psr = bgo.GetComponent<ParticleSystemRenderer>();
			psr.sharedMaterial = AtlasBooster.SmokeMat();
			psr.shadowCastingMode = ShadowCastingMode.Off;
			ps.Play();
			b.bubbles = ps;
		}
		catch
		{
		}

		breaches.Add(b);
		float pressure = (sub != null) ? (1f + Mathf.Max(0f, sub.DeckDepth) / 80f) : 1f;
		floodRate += severity * 0.011f * pressure;
		floodListDeg = Mathf.Clamp(floodListDeg + Mathf.Sign(localPos.x) * severity * 3.8f, -24f, 24f);
		floodTrimDeg = Mathf.Clamp(floodTrimDeg - Mathf.Sign(localPos.z) * severity * 2.6f, -18f, 18f);

		if (Time.time >= nextGroanAt)
		{
			nextGroanAt = Time.time + 1.8f;
			LaunchMix.PlayClips("hull_breach", transform.TransformPoint(localPos), Datum.origin, 0.72f, 0.75f, 40f, 1800f, 2.5f, "Shipscrape", "SeaSpray");
		}
	}

	private void FixedUpdate()
	{
		if (sub == null || fatalTriggered || (sub.aircraft != null && !sub.aircraft.LocalSim))
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		float depth = Mathf.Max(0f, sub.DeckDepth);
		float pressure = 1f + depth / 80f;

		if (breaches.Count > 0 || extraBreachSeverity > 0f)
		{
			float totalSev = extraBreachSeverity;
			for (int i = 0; i < breaches.Count; i++)
			{
				totalSev += breaches[i].severity;
			}
			float incoming = totalSev * 0.0085f * pressure;
			// Bilge pumps can slowly recover light damage when near surface
			float pump = (breaches.Count <= 2 && depth < 15f) ? 0.022f : 0.006f;
			floodRate = incoming - pump;
			floodLevel = Mathf.Clamp01(floodLevel + floodRate * dt);
			if (floodLevel > 0.72f || hullIntegrity <= 0.12f)
			{
				sinking = true;
			}
			if (floodLevel <= 0.01f && breaches.Count <= 2 && depth < 15f)
			{
				floodListDeg = Mathf.MoveTowards(floodListDeg, 0f, dt * 1.2f);
				floodTrimDeg = Mathf.MoveTowards(floodTrimDeg, 0f, dt * 1.0f);
			}
		}

		if (sinking)
		{
			floodLevel = Mathf.Clamp01(floodLevel + dt * 0.045f);
			if (floodLevel >= 1f && !fatalTriggered)
			{
				fatalTriggered = true;
				try
				{
					if (sub.aircraft != null && !sub.aircraft.disabled)
					{
						sub.aircraft.DisableUnit();
					}
				}
				catch
				{
				}
			}
		}
	}
}
