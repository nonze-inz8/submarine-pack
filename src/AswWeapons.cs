using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Mirage;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public enum AswKind
{
	ShipAsroc,
	AirTorpedo,
	AirRocketTorpedo,
	GlideTorpedo
}

public static class AswWeapons
{
	public static readonly HashSet<WeaponInfo> AllAswInfos = new HashSet<WeaponInfo>();
	public static readonly Dictionary<string, WeaponInfo> Infos = new Dictionary<string, WeaponInfo>();
	public static readonly Dictionary<string, WeaponMount> Mounts = new Dictionary<string, WeaponMount>();
	public static MissileDefinition VlAsrocDef;
	public static WeaponInfo VlAsrocInfo;

	private static Transform holder;
	private static Encyclopedia enc;

	private static readonly Dictionary<string, Sprite> IconCache = new Dictionary<string, Sprite>();

	public static Sprite MakeWeaponIcon(string shape)
	{
		if (IconCache.TryGetValue(shape, out Sprite cached) && cached != null)
		{
			return cached;
		}
		int w = 128;
		int h = 48;
		Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
		Color clear = new Color(0f, 0f, 0f, 0f);
		Color white = new Color(1f, 1f, 1f, 0.96f);
		Color[] px = new Color[w * h];
		for (int i = 0; i < px.Length; i++) px[i] = clear;

		void FillRect(int x0, int y0, int x1, int y1)
		{
			x0 = Mathf.Clamp(x0, 0, w - 1); x1 = Mathf.Clamp(x1, 0, w - 1);
			y0 = Mathf.Clamp(y0, 0, h - 1); y1 = Mathf.Clamp(y1, 0, h - 1);
			for (int y = y0; y <= y1; y++)
				for (int x = x0; x <= x1; x++)
					px[y * w + x] = white;
		}
		void FillEllipse(float cx, float cy, float rx, float ry)
		{
			for (int y = 0; y < h; y++)
				for (int x = 0; x < w; x++)
				{
					float dx = (x - cx) / rx;
					float dy = (y - cy) / ry;
					if (dx * dx + dy * dy <= 1f) px[y * w + x] = white;
				}
		}

		int mid = h / 2;
		switch (shape)
		{
		case "bomb":
			FillRect(22, mid - 7, 88, mid + 7);
			FillEllipse(88, mid, 16, 7);
			FillRect(12, mid - 14, 28, mid - 7);
			FillRect(12, mid + 7, 28, mid + 14);
			break;
		case "torp":
			FillRect(18, mid - 5, 98, mid + 5);
			FillEllipse(98, mid, 12, 5);
			FillRect(12, mid - 11, 20, mid + 11);
			FillRect(18, mid - 10, 28, mid - 5);
			FillRect(18, mid + 5, 28, mid + 10);
			break;
		case "glide":
			FillRect(20, mid - 5, 96, mid + 5);
			FillEllipse(96, mid, 12, 5);
			FillRect(50, mid - 19, 64, mid + 19);
			FillRect(16, mid - 12, 26, mid + 12);
			break;
		case "buoy":
			FillRect(28, mid - 5, 86, mid + 5);
			FillEllipse(88, mid, 10, 9);
			FillRect(98, mid - 1, 118, mid + 1);
			FillRect(14, mid - 2, 28, mid + 2);
			break;
		case "asroc":
			FillRect(14, mid - 6, 94, mid + 6);
			FillEllipse(94, mid, 16, 6);
			FillRect(14, mid - 14, 30, mid - 6);
			FillRect(14, mid + 6, 30, mid + 14);
			FillRect(50, mid - 10, 56, mid + 10);
			break;
		default: // "slbm"
			FillRect(14, mid - 7, 94, mid + 7);
			FillEllipse(94, mid, 20, 7);
			FillRect(12, mid - 11, 20, mid + 11);
			FillRect(42, mid - 8, 44, mid + 8);
			FillRect(68, mid - 8, 70, mid + 8);
			break;
		}

		tex.SetPixels(px);
		tex.Apply();
		Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
		IconCache[shape] = sp;
		return sp;
	}

	public static bool IsAswWeapon(WeaponInfo w)
	{
		return w != null && AllAswInfos.Contains(w);
	}

	public static void RegisterAll(Encyclopedia e)
	{
		enc = e;
		Pack pack = Fleet.Read("ASW");
		GameObject save = new GameObject("Leviathan • ASW Ordnance");
		save.SetActive(false);
		Object.DontDestroyOnLoad(save);
		holder = save.transform;

		List<WeaponInfo> donors = (from w in Resources.FindObjectsOfTypeAll<WeaponInfo>()
			where w && w.weaponPrefab && w.weaponPrefab.GetComponent<Missile>() && w.weaponPrefab.GetComponent<Missile>().definition
			orderby w.name
			select w).ToList();
		WeaponInfo missileDonor = donors.FirstOrDefault(w => w.weaponPrefab.GetComponent<MissileSeeker>() && !w.nuclear) ?? donors.FirstOrDefault();
		WeaponInfo bombDonor = donors.FirstOrDefault(w => w.bomb && !w.nuclear) ?? missileDonor;
		WeaponInfo glideDonor = donors.FirstOrDefault(w => w.glideBomb && !w.nuclear) ?? bombDonor;
		WeaponInfo nukeDonor = donors.FirstOrDefault(w => w.nuclear && w.weaponPrefab.GetComponent<Missile>()) ?? bombDonor;
		Missile nukeMissile = nukeDonor ? nukeDonor.weaponPrefab.GetComponent<Missile>() : null;

		if (!missileDonor)
		{
			throw new Exception("ASW: missing stock missile donor");
		}

		// Build 7 ASW weapons from Fleet_ASW.blend (prices in millions: 1.0f = $1M)
		// Only VL_ASROC is rocket-powered; HAAWC/Mk54/APR3M/PLAB250/B57/SSQ53F clone bombDonor with motors stripped!
		BuildTorpedoRound(pack, "VL_ASROC", "RUM-139 VL-ASROC", 4.96f, 638f, 0.26f, 28000f, AswKind.ShipAsroc, 23f, 1.6f, 480f, missileDonor, missileDonor.weaponIcon);
		BuildTorpedoRound(pack, "Mk54_Air", "MK 54 MAKO", 2.72f, 276f, 0.085f, 8000f, AswKind.AirTorpedo, 22.5f, 1.55f, 380f, bombDonor, bombDonor.weaponIcon);
		BuildTorpedoRound(pack, "APR3M_Orlan", "APR-3M ORLAN", 3.25f, 470f, 0.135f, 10000f, AswKind.AirRocketTorpedo, 34f, 1.45f, 440f, bombDonor, bombDonor.weaponIcon);
		BuildTorpedoRound(pack, "HAAWC", "HAAWC MK 54", 2.94f, 340f, 0.165f, 28000f, AswKind.GlideTorpedo, 22.5f, 1.55f, 400f, bombDonor, glideDonor.weaponIcon);
		BuildDepthBomb(pack, "PLAB250", "PLAB-250", 2.12f, 250f, 0.015f, 6000f, 8.5f, 9.5f, 1200f, 650f, 180f, false, bombDonor, null);
		BuildDepthBomb(pack, "B57", "B57 NDB", 3.0f, 230f, 2.80f, 6000f, 10f, 8.5f, 1200f, 45000f, 240f, true, bombDonor, nukeMissile);
		BuildSonobuoy(pack, "SSQ53F", "AN/SSQ-53F", 0.92f, 18f, 0.004f, 6000f, bombDonor);

		if (Infos.TryGetValue("VL_ASROC", out var vlInfo))
		{
			VlAsrocInfo = vlInfo;
			VlAsrocDef = vlInfo.weaponPrefab.GetComponent<Missile>().definition as MissileDefinition;
		}

		// Create aircraft WeaponMounts with VISIBLE models on pylons!
		CreateAircraftMount(pack, "ASW_PLAB250_1", "PLAB-250 (x1)", "PLAB250", 2.12f, 1, 20f);
		CreateAircraftMount(pack, "ASW_PLAB250_2", "PLAB-250 (x2)", "PLAB250", 2.12f, 2, 45f);
		CreateAircraftMount(pack, "ASW_PLAB250_4", "PLAB-250 (x4)", "PLAB250", 2.12f, 4, 90f);
		CreateAircraftMount(pack, "ASW_B57_1", "B57 NDB (x1)", "B57", 3.0f, 1, 25f);
		CreateAircraftMount(pack, "ASW_MK54_1", "MK 54 MAKO (x1)", "Mk54_Air", 2.72f, 1, 25f);
		CreateAircraftMount(pack, "ASW_APR3M_1", "APR-3M ORLAN (x1)", "APR3M_Orlan", 3.25f, 1, 30f);
		CreateAircraftMount(pack, "ASW_HAAWC_1", "HAAWC MK 54 (x1)", "HAAWC", 2.94f, 1, 35f);
		CreateAircraftMount(pack, "ASW_SSQ53F_4", "AN/SSQ-53F (x4)", "SSQ53F", 0.92f, 4, 25f);

		MountOnShips(e);
		MountOnAircraft(e);
		Plugin.Log.LogInfo($"ASW weapons registered: {Infos.Count} types, {Mounts.Count} aircraft mounts");
	}

	private static void HideRenderers(GameObject go)
	{
		foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
		{
			if (r is MeshRenderer || r is SkinnedMeshRenderer) r.enabled = false;
		}
		foreach (LODGroup l in go.GetComponentsInChildren<LODGroup>(true))
		{
			Object.DestroyImmediate(l);
		}
	}

	private static void StripRocketMotors(GameObject go)
	{
		try
		{
			Missile m = go.GetComponent<Missile>();
			if (m != null)
			{
				// LV-11: Use exact NO 0.35 field names (no Motor.duration, no Missile.proximityFuse/airburstHeight!)
				Array motors = R.Get<Array>(m, "motors");
				if (motors != null)
				{
					foreach (object motor in motors)
					{
						if (motor == null) continue;
						try { R.Set(motor, "thrust", 0f); } catch { }
						try { R.Set(motor, "burnTime", 0f); } catch { }
					}
				}
				object pf = R.Get<object>(m, "proxyFuse");
				if (pf != null)
				{
					try { R.Set(pf, "enabled", false); } catch { }
				}
			}
			foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
			{
				ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			}
			foreach (TrailEmitter te in go.GetComponentsInChildren<TrailEmitter>(true))
			{
				te.StopTrail();
				te.enabled = false;
			}
			foreach (TrailRenderer tr in go.GetComponentsInChildren<TrailRenderer>(true))
			{
				tr.emitting = false;
				tr.enabled = false;
			}
			foreach (AudioSource au in go.GetComponentsInChildren<AudioSource>(true))
			{
				au.volume = 0f;
				au.Stop();
			}
		}
		catch
		{
		}
	}

	private static void ConfigureAswInfo(WeaponInfo w, string label, float cost, float mass, float maxRange, bool isBomb, bool isNuclear, Sprite icon)
	{
		w.weaponName = label;
		w.shortName = label;
		w.description = isNuclear ? "Nuclear anti-submarine depth bomb." : "Anti-submarine warfare ordnance.";
		if (icon != null) w.weaponIcon = icon;
		w.airburstHeight = 0f;
		w.costPerRound = cost;
		w.massPerRound = mass;
		w.bomb = isBomb;
		w.missile = !isBomb;
		w.nuclear = isNuclear;
		w.strategic = isNuclear;
		w.overHorizon = true;
		w.effectiveness.antiSurface = 1f;
		w.effectiveness.antiAir = 0f;
		TargetRequirements req = w.targetRequirements;
		req.lineOfSight = false;
		req.minAlignment = -1f;
		req.minOwnerSpeed = 0f;
		req.minRange = 100f;
		req.maxRange = maxRange;
		req.minAltitude = -400f;
		req.maxAltitude = 20f;
		req.maxSpeed = 120f;
		w.targetRequirements = req;
		AllAswInfos.Add(w);
	}

	private static void RegisterPrefab(GameObject go, WeaponInfo w, string id, string label, float len)
	{
		Missile m = go.GetComponent<Missile>();
		R.Set(m, "info", w);
		UnitDefinition def = Object.Instantiate(m.definition);
		def.name = (def.jsonKey = go.name);
		def.unitName = label;
		def.description = w.description;
		def.unitPrefab = go;
		def.length = len;
		m.definition = def;
		if (def is MissileDefinition md)
		{
			if (enc.missiles == null) enc.missiles = new List<MissileDefinition>();
			enc.missiles.Add(md);
		}
		NetworkIdentity net = go.GetComponent<NetworkIdentity>();
		if (net) net.PrefabHash = Fnv.Hash("Leviathan/ASW/" + id, Plugin.Hashes);
		Weapons.Register(def);
	}

	private static void BuildTorpedoRound(Pack pack, string id, string label, float len, float mass, float cost, float maxRange, AswKind kind, float torpSpeed, float turnMul, float yield, WeaponInfo donor, Sprite icon)
	{
		GameObject go = Object.Instantiate(donor.weaponPrefab, holder, false);
		go.name = "LV_ASW_" + id;
		HideRenderers(go);
		Missile m = go.GetComponent<Missile>();
		WeaponInfo w = Object.Instantiate(donor);
		w.name = go.name + "_info";
		w.weaponPrefab = go;
		ConfigureAswInfo(w, label, cost, mass, maxRange, kind != AswKind.ShipAsroc, false, icon);
		StripRocketMotors(go);
		R.Set(m, "blastYield", yield * Mathf.Clamp(Plugin.TorpedoPower.Value, 0.1f, 10f));
		R.Set(m, "impactFuse", false);
		try { object pf = R.Get<object>(m, "proxyFuse"); if (pf != null) R.Set(pf, "enabled", false); } catch { }

		Transform visual = new GameObject("LV_Model").transform;
		visual.SetParent(go.transform, false);
		visual.localPosition = Vector3.back * (len * 0.5f);
		if (id == "HAAWC")
		{
			// Wing saddle in Fleet_ASW.blend sits on Blender +X (Unity -X); roll -90 deg so wings sit on TOP!
			visual.localRotation = Quaternion.Euler(0f, 0f, -90f);
		}
		Transform[] nodes = pack.Build(id, visual, go.layer);

		Torpedo torp = go.AddComponent<Torpedo>();
		torp.airDropped = true;
		torp.speed = torpSpeed;
		torp.range = 15000f;
		torp.tail = len * 0.45f;
		torp.runDepth = 10f;
		torp.turnRateMul = turnMul;
		torp.enabled = false;

		AswRound round = go.AddComponent<AswRound>();
		round.kind = kind;
		round.torpedo = torp;
		round.parts = nodes;
		if (kind == AswKind.GlideTorpedo && pack.groups.TryGetValue(id, out var grp))
		{
			var wf = new List<Transform>();
			var wFold = new List<Quaternion>();
			var wDep = new List<Quaternion>();
			for (int ni = 0; ni < nodes.Length && ni < grp.nodes.Count; ni++)
			{
				Transform t = nodes[ni];
				if (!t || !t.name.StartsWith("Wing_", StringComparison.OrdinalIgnoreCase)) continue;
				wf.Add(t);
				wFold.Add(t.localRotation);
				Quaternion dep = t.localRotation;
				var pr = grp.nodes[ni].props;
				if (pr != null && pr.TryGetValue("oq", out string oq))
				{
					float[] q = oq.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
					if (q.Length == 4) dep = t.localRotation * new Quaternion(q[0], q[1], q[2], q[3]);
				}
				wDep.Add(dep);
			}
			round.wingFoils = wf.ToArray();
			round.wingFold = wFold.ToArray();
			round.wingDeployed = wDep.ToArray();
		}

		RegisterPrefab(go, w, id, label, len);
		Infos[id] = w;
	}

	private static void BuildDepthBomb(Pack pack, string id, string label, float len, float mass, float cost, float maxRange, float proxRadius, float sinkSpeed, float maxDepth, float yield, float pierce, bool isNuclear, WeaponInfo donor, Missile nukeDonor)
	{
		GameObject go = Object.Instantiate(donor.weaponPrefab, holder, false);
		go.name = "LV_ASW_" + id;
		HideRenderers(go);
		Missile m = go.GetComponent<Missile>();
		WeaponInfo w = Object.Instantiate(donor);
		w.name = go.name + "_info";
		w.weaponPrefab = go;
		ConfigureAswInfo(w, label, cost, mass, maxRange, true, isNuclear, donor.weaponIcon);
		StripRocketMotors(go);
		R.Set(m, "blastYield", yield);
		R.Set(m, "pierceDamage", pierce);
		R.Set(m, "impactFuse", false);
		try { object pf = R.Get<object>(m, "proxyFuse"); if (pf != null) R.Set(pf, "enabled", false); } catch { }
		if (isNuclear && nukeDonor != null)
		{
			try
			{
				object srcWh = R.Get<object>(nukeDonor, "warhead");
				object dstWh = R.Get<object>(m, "warhead");
				if (srcWh != null && dstWh != null)
				{
					foreach (FieldInfo fi in srcWh.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
					{
						if (fi.FieldType == typeof(GameObject))
						{
							object v = fi.GetValue(srcWh);
							if (v != null) fi.SetValue(dstWh, v);
						}
					}
				}
			}
			catch
			{
			}
		}

		Transform visual = new GameObject("LV_Model").transform;
		visual.SetParent(go.transform, false);
		visual.localPosition = Vector3.back * (len * 0.5f);
		pack.Build(id, visual, go.layer);

		AswDepthBomb db = go.AddComponent<AswDepthBomb>();
		db.proximityRadius = proxRadius;
		db.sinkSpeed = sinkSpeed;
		db.maxDepth = maxDepth;
		db.blastYield = yield;
		db.isNuclear = isNuclear;

		RegisterPrefab(go, w, id, label, len);
		Infos[id] = w;
	}

	private static void BuildSonobuoy(Pack pack, string id, string label, float len, float mass, float cost, float maxRange, WeaponInfo donor)
	{
		GameObject go = Object.Instantiate(donor.weaponPrefab, holder, false);
		go.name = "LV_ASW_" + id;
		HideRenderers(go);
		Missile m = go.GetComponent<Missile>();
		WeaponInfo w = Object.Instantiate(donor);
		w.name = go.name + "_info";
		w.weaponPrefab = go;
		ConfigureAswInfo(w, label, cost, mass, maxRange, true, false, donor.weaponIcon);
		StripRocketMotors(go);
		R.Set(m, "blastYield", 0f);

		Transform visual = new GameObject("LV_Model").transform;
		visual.SetParent(go.transform, false);
		visual.localPosition = Vector3.back * (len * 0.5f);
		pack.Build(id, visual, go.layer);

		go.AddComponent<AswSonobuoy>();
		RegisterPrefab(go, w, id, label, len);
		Infos[id] = w;
	}

	private static GameObject FindMountedMissileDonor()
	{
		WeaponMount wm = null;
		if (Encyclopedia.WeaponLookup != null && !Encyclopedia.WeaponLookup.TryGetValue("Rocket2_4Pod", out wm))
		{
			Encyclopedia.WeaponLookup.TryGetValue("AAM2_single", out wm);
		}
		if (wm == null)
		{
			wm = Resources.FindObjectsOfTypeAll<WeaponMount>().FirstOrDefault(x => x && x.prefab && x.prefab.GetComponentInChildren<MountedMissile>(true));
		}
		MountedMissile mm = wm?.prefab?.GetComponentInChildren<MountedMissile>(true);
		return mm ? mm.gameObject : null;
	}

	private static void CreateAircraftMount(Pack aswPack, string key, string displayName, string infoId, float len, int count, float emptyMass)
	{
		if (!Infos.TryGetValue(infoId, out var info))
		{
			return;
		}
		GameObject railDonor = FindMountedMissileDonor();
		if (!railDonor)
		{
			return;
		}
		GameObject root = new GameObject(key);
		root.transform.SetParent(holder, false);
		root.SetActive(true);
		float spacing = (infoId == "SSQ53F") ? 0.24f : (infoId == "PLAB250" ? 0.72f : 0.62f);

		// Build sleek custom dark-gunmetal pylon adapter rack
		try
		{
			GameObject rack = GameObject.CreatePrimitive(PrimitiveType.Cube);
			rack.name = "LV_PylonRack";
			Collider rc = rack.GetComponent<Collider>();
			if (rc) Object.DestroyImmediate(rc);
			rack.transform.SetParent(root.transform, false);
			float rackW = (count == 1) ? 0.14f : (spacing * (count - 1) + 0.18f);
			rack.transform.localPosition = new Vector3(0f, -0.06f, 0f);
			rack.transform.localScale = new Vector3(rackW, 0.12f, Mathf.Clamp(len * 0.48f, 0.45f, 1.35f));
			MeshRenderer mr = rack.GetComponent<MeshRenderer>();
			if (mr)
			{
				Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
				Material mat = new Material(sh);
				Color gm = new Color(0.16f, 0.18f, 0.20f, 1f);
				mat.color = gm;
				if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", gm);
				if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.55f);
				mr.sharedMaterial = mat;
			}
		}
		catch
		{
		}

		for (int i = 0; i < count; i++)
		{
			GameObject round = Object.Instantiate(railDonor, root.transform, false);
			round.name = $"{key}_{i}";
			float ox = (count == 1) ? 0f : (i - (count - 1) * 0.5f) * spacing;
			round.transform.localPosition = new Vector3(ox, -0.06f, 0f);
			round.transform.localRotation = Quaternion.identity;
			HideRenderers(round);
			foreach (Collider c in round.GetComponentsInChildren<Collider>(true))
			{
				Object.DestroyImmediate(c);
			}
			// Build VISIBLE 3D model from Fleet_ASW pack onto the pylon round, HIDING parachutes/floats/wings!
			try
			{
				Transform vis = new GameObject("LV_MountVis").transform;
				vis.SetParent(round.transform, false);
				vis.localPosition = Vector3.zero;
				if (infoId == "HAAWC") vis.localRotation = Quaternion.Euler(0f, 0f, -90f);
				Transform[] built = aswPack.Build(infoId, vis, round.layer);
				bool hasBodyBounds = false;
				Bounds bodyBounds = default;
				foreach (Transform t in built)
				{
					if (!t) continue;
					string tn = t.name;
					if (tn.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Recovery", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Float", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Antenna", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Receiver", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Wing_L", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Wing_R", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						t.gameObject.SetActive(false);
						continue;
					}
					bool isMainBody = tn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Casing", StringComparison.OrdinalIgnoreCase) >= 0
						|| tn.IndexOf("Canister", StringComparison.OrdinalIgnoreCase) >= 0;
					if (!isMainBody)
					{
						continue;
					}
					MeshFilter mf = t.GetComponent<MeshFilter>();
					if (mf != null && mf.sharedMesh != null)
					{
						// LV-21: Transform all 8 AABB corners for accurate rotated bounds!
						Vector3 bMin = mf.sharedMesh.bounds.min;
						Vector3 bMax = mf.sharedMesh.bounds.max;
						for (int cx = 0; cx < 2; cx++)
							for (int cy = 0; cy < 2; cy++)
								for (int cz = 0; cz < 2; cz++)
								{
									Vector3 corner = new Vector3(cx == 0 ? bMin.x : bMax.x, cy == 0 ? bMin.y : bMax.y, cz == 0 ? bMin.z : bMax.z);
									Vector3 lp = vis.InverseTransformPoint(t.TransformPoint(corner));
									if (!hasBodyBounds) { bodyBounds = new Bounds(lp, Vector3.zero); hasBodyBounds = true; }
									else bodyBounds.Encapsulate(lp);
								}
					}
				}
				if (hasBodyBounds)
				{
					vis.localPosition = new Vector3(-bodyBounds.center.x, -0.06f - bodyBounds.max.y, -bodyBounds.center.z);
				}
				else
				{
					vis.localPosition = Vector3.back * (len * 0.5f);
				}
			}
			catch (Exception ex)
			{
				Plugin.WarnOnce($"ASW mount visual {key}: {ex.Message}");
			}
			MountedMissile mm = round.GetComponent<MountedMissile>();
			if (mm) mm.info = info;
		}

		WeaponMount m = ScriptableObject.CreateInstance<WeaponMount>();
		m.name = key;
		m.jsonKey = key;
		m.prefab = root;
		m.info = info;
		m.mountName = displayName;
		m.description = info.description;
		m.ammo = count;
		m.sortWeapons = false;
		m.turret = false;
		m.GearSafety = true;
		m.GroundSafety = true;
		m.emptyMass = emptyMass;
		m.mass = emptyMass + info.massPerRound * count;

		if (enc.weaponMounts == null) enc.weaponMounts = new List<WeaponMount>();
		enc.weaponMounts.Add(m);
		if (Encyclopedia.WeaponLookup == null) Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
		Encyclopedia.WeaponLookup[m.jsonKey] = m;
		if (enc.IndexLookup == null) enc.IndexLookup = new List<INetworkDefinition>();
		((INetworkDefinition)m).LookupIndex = enc.IndexLookup.Count;
		enc.IndexLookup.Add(m);
		Mounts[key] = m;
	}

	private static void MountOnShips(Encyclopedia e)
	{
		if (VlAsrocDef == null || VlAsrocInfo == null || e.ships == null)
		{
			return;
		}
		int count = 0;
		foreach (ShipDefinition sd in e.ships)
		{
			if (!sd || !sd.unitPrefab)
			{
				continue;
			}
			string nm = ((sd.jsonKey ?? "") + " " + (sd.unitName ?? "")).ToLowerInvariant();
			if (nm.Contains("barge") || nm.Contains("cargo") || nm.Contains("tanker"))
			{
				continue;
			}
			GameObject prefab = sd.unitPrefab;
			// Safe, non-invasive: never clone Turret/ShipPart onto Ship prefabs (causes Ship.ApplyPartsForce NRE / sinking!)
			if (prefab.GetComponent<ShipAswController>() != null)
			{
				continue;
			}
			bool bigShip = nm.Contains("destroyer") || nm.Contains("cruiser") || nm.Contains("dynamo");
			bool combatShip = bigShip || nm.Contains("corvette") || nm.Contains("frigate") || nm.Contains("shard") || prefab.GetComponentInChildren<MissileLauncher>(true) != null;
			if (!combatShip)
			{
				continue;
			}
			ShipAswController ctrl = prefab.AddComponent<ShipAswController>();
			ctrl.ammo = bigShip ? 8 : 4;
			ctrl.maxAmmo = ctrl.ammo;
			count++;
			Plugin.Log.LogInfo($"ASW: added ShipAswController (VL-ASROC x{ctrl.ammo}) on {sd.unitName}");
		}
		Plugin.Log.LogInfo($"ASW: upgraded {count} surface ships with safe VL-ASROC controller");
	}

	private static void MountOnAircraft(Encyclopedia e)
	{
		if (e.aircraft == null)
		{
			return;
		}
		int updated = 0;
		foreach (AircraftDefinition ad in e.aircraft)
		{
			if (!ad || !ad.unitPrefab || Fleet.Is(ad))
			{
				continue;
			}
			Aircraft ac = ad.unitPrefab.GetComponent<Aircraft>();
			if (!ac || !ac.weaponManager || ac.weaponManager.hardpointSets == null)
			{
				continue;
			}
			bool anyAdded = false;
			foreach (HardpointSet hp in ac.weaponManager.hardpointSets)
			{
				if (hp == null || hp.weaponOptions == null || hp.weaponOptions.Count == 0)
				{
					continue;
				}
				if (!string.IsNullOrEmpty(hp.name) && hp.name.ToLowerInvariant().Contains("wingtip"))
				{
					continue;
				}
				bool carriesOrdnance = false;
				bool carriesHeavy = false;
				bool carriesNuke = false;
				float maxMass = 0f;
				foreach (WeaponMount wm in hp.weaponOptions)
				{
					if (!wm || !wm.info) continue;
					if (wm.info.bomb || wm.info.missile) carriesOrdnance = true;
					if (wm.mass > maxMass) maxMass = wm.mass;
					if (wm.mass >= 450f) carriesHeavy = true;
					if (wm.info.nuclear) carriesNuke = true;
				}
				if (!carriesOrdnance)
				{
					continue;
				}
				void AddIf(string key)
				{
					if (Mounts.TryGetValue(key, out var wm) && !hp.weaponOptions.Contains(wm))
					{
						hp.weaponOptions.Add(wm);
						anyAdded = true;
					}
				}
				AddIf("ASW_PLAB250_1");
				AddIf("ASW_MK54_1");
				AddIf("ASW_SSQ53F_4");
				if (maxMass >= 320f)
				{
					AddIf("ASW_PLAB250_2");
					AddIf("ASW_APR3M_1");
				}
				if (carriesHeavy || maxMass >= 480f)
				{
					AddIf("ASW_HAAWC_1");
					AddIf("ASW_PLAB250_4");
				}
				if (carriesNuke || maxMass >= 650f)
				{
					AddIf("ASW_B57_1");
				}
			}
			if (anyAdded)
			{
				updated++;
			}
		}
		Plugin.Log.LogInfo($"ASW: added anti-submarine ordnance to {updated} aircraft");
	}
}

public class ShipAswController : MonoBehaviour
{
	public int ammo = 4;
	public int maxAmmo = 4;

	private Ship ship;
	private float nextScan;
	private float nextFire;
	private float reloadAt;

	private void Start()
	{
		ship = GetComponent<Ship>();
	}

	private void FixedUpdate()
	{
		// LV-12: Only run on server with valid Spawner; decrement ammo & play audio ONLY if SpawnMissile succeeds!
		if (!ship || ship.disabled || !ship.IsServer || AswWeapons.VlAsrocDef == null || NetworkSceneSingleton<Spawner>.i == null)
		{
			return;
		}
		if (ammo <= 0)
		{
			if (reloadAt <= 0f) reloadAt = Time.time + 30f;
			else if (Time.time >= reloadAt)
			{
				ammo = maxAmmo;
				reloadAt = 0f;
			}
			return;
		}
		if (Time.time < nextScan || Time.time < nextFire || ship.NetworkHQ == null)
		{
			return;
		}
		nextScan = Time.time + 1.5f;

		Unit bestTarget = null;
		float bestScore = 0f;
		Vector3 myPos = ship.transform.position;

		foreach (var kv in ship.NetworkHQ.trackingDatabase)
		{
			TrackingInfo ti = kv.Value;
			if (ti == null || !ti.TryGetUnit(out Unit u) || !u || u.disabled || u == ship || u.NetworkHQ == ship.NetworkHQ)
			{
				continue;
			}
			// LV-17: Require ENABLED Torpedo component so flying missiles/ASROC aren't misclassified!
			bool isTorp = u.TryGetComponent<Torpedo>(out var trp) && trp.enabled;
			bool isSub = u.GetComponent<SubController>() != null;
			if (!isTorp && !isSub)
			{
				continue;
			}
			float dist = Vector3.Distance(myPos, u.transform.position);
			if (isTorp && dist <= 6000f)
			{
				float sc = 2.0f - (dist / 6000f);
				if (sc > bestScore)
				{
					bestScore = sc;
					bestTarget = u;
				}
			}
			else if (isSub && dist <= 26000f)
			{
				float sc = 1.0f - (dist / 26000f) * 0.5f;
				if (sc > bestScore)
				{
					bestScore = sc;
					bestTarget = u;
				}
			}
		}

		if (bestTarget != null)
		{
			// Launch well clear of ship superstructure, masts, and antennas
			Vector3 launchPos = myPos + Vector3.up * 16f;
			Rigidbody srb = ship.GetComponent<Rigidbody>();
			Vector3 initVel = (srb ? srb.linearVelocity : Vector3.zero) + Vector3.up * 26f;
			Quaternion launchRot = Quaternion.LookRotation(Vector3.up, ship.transform.forward);
			try
			{
				Missile spawned = NetworkSceneSingleton<Spawner>.i.SpawnMissile(AswWeapons.VlAsrocDef, launchPos, launchRot, initVel, bestTarget, ship);
				if (spawned != null)
				{
					ammo--;
					nextFire = Time.time + 5.5f;
					if (spawned.TryGetComponent<AswRound>(out var ar))
					{
						ar.SetTarget(bestTarget);
					}
					LaunchMix.PlayClips("ship_asroc", launchPos, Datum.origin, 0.85f, 0.95f, 45f, 3000f, 2.8f, "RAM45BoatSoftLaunch", "R9_Launch_Naval");
				}
			}
			catch (Exception ex)
			{
				Plugin.WarnOnce("ship VL-ASROC spawn: " + ex.Message);
			}
		}
	}
}

public class AswRound : MonoBehaviour
{
	public AswKind kind;
	public Torpedo torpedo;
	public Transform[] parts;
	public Transform[] wingFoils = Array.Empty<Transform>();
	public Quaternion[] wingFold = Array.Empty<Quaternion>();
	public Quaternion[] wingDeployed = Array.Empty<Quaternion>();
	public Unit assignedTarget;
	public GlobalPosition fallbackTargetGPos;
	public bool hasFallbackTarget;

	private Rigidbody rb;
	private Missile ms;
	private bool splashed;
	public bool Splashed => splashed;
	private bool chuteDeployed;
	private bool wingsOpen;
	private bool jettisoned;
	private float age;

	public void SetTarget(Unit tgt)
	{
		assignedTarget = tgt;
		if (tgt != null)
		{
			fallbackTargetGPos = tgt.transform.position.ToGlobalPosition();
			hasFallbackTarget = true;
		}
	}

	private void Start()
	{
		rb = GetComponent<Rigidbody>();
		ms = GetComponent<Missile>();
		if (ms) { ms.SetTangible(false); R.Set(ms, "impactFuse", false); }
		if (torpedo) torpedo.enabled = false;
		// Hide parachutes initially — they only deploy on descent!
		SetPartsMatching(false, "Canopy", "Recovery");
		for (int i = 0; i < wingFoils.Length; i++)
		{
			if (wingFoils[i] && i < wingFold.Length) wingFoils[i].localRotation = wingFold[i];
		}
	}

	private Unit GetTarget()
	{
		if (assignedTarget != null && !assignedTarget.disabled)
		{
			return assignedTarget;
		}
		try
		{
			// LV-16: Always verify !disabled on all fallback paths!
			Unit u = R.Get<Unit>(ms, "target");
			if (u && !u.disabled) return u;
			if (ms && UnitRegistry.TryGetUnit(ms.targetID, out var r) && r && !r.disabled) return r;
		}
		catch
		{
		}
		return null;
	}

	private void SetPartsMatching(bool active, params string[] tokens)
	{
		if (parts == null) return;
		foreach (Transform t in parts)
		{
			if (!t) continue;
			for (int i = 0; i < tokens.Length; i++)
			{
				if (t.name.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
				{
					t.gameObject.SetActive(active);
					break;
				}
			}
		}
	}

	private void HidePartsMatching(params string[] tokens)
	{
		SetPartsMatching(false, tokens);
	}

	private void FixedUpdate()
	{
		if (splashed || !rb || !ms || ms.disabled || !ms.LocalSim)
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		age += dt;
		float seaY = Datum.LocalSeaY;
		Unit tgt = GetTarget();

		if (kind == AswKind.ShipAsroc)
		{
			rb.useGravity = false;
			Vector3 pos = rb.position;
			float alt = pos.y - seaY;
			bool hasGoal = (tgt != null) || hasFallbackTarget;
			Vector3 goalPos = (tgt != null) ? tgt.transform.position : (hasFallbackTarget ? fallbackTargetGPos.ToLocalPosition() : (pos + transform.forward * 2000f));
			if (age < 0.35f)
			{
				rb.linearVelocity = Vector3.up * Mathf.Lerp(22f, 70f, age / 0.35f);
				rb.MoveRotation(Quaternion.LookRotation(Vector3.up, Vector3.forward));
			}
			else if (!jettisoned && age < 100f)
			{
				Vector3 flat = goalPos - pos;
				flat.y = 0f;
				float flatDist = flat.magnitude;
				if (age >= 1.35f && alt >= 65f && ((!hasGoal && age > 3.5f) || flatDist < 480f))
				{
					jettisoned = true;
					HidePartsMatching("Booster", "Shell_");
					if (!chuteDeployed) { chuteDeployed = true; SetPartsMatching(true, "Canopy", "Recovery"); }
					Vector3 fDir = (flat.sqrMagnitude > 1f) ? flat.normalized : transform.forward;
					rb.linearVelocity = fDir * 25f + Vector3.down * 30f;
				}
				else
				{
					Vector3 fDir = (flat.sqrMagnitude > 1f) ? flat.normalized : Vector3.forward;
					float desiredAlt = Mathf.Clamp(flatDist * 0.06f, 90f, 320f);
					Vector3 aim = fDir * 280f + Vector3.up * Mathf.Clamp((desiredAlt - alt) * 1.1f, -120f, 110f);
					rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, aim, 160f * dt);
					if (rb.linearVelocity.sqrMagnitude > 1f)
					{
						rb.MoveRotation(Quaternion.LookRotation(rb.linearVelocity.normalized, Vector3.up));
					}
				}
			}
			else
			{
				if (!jettisoned)
				{
					jettisoned = true;
					HidePartsMatching("Booster", "Shell_");
					if (!chuteDeployed) { chuteDeployed = true; SetPartsMatching(true, "Canopy", "Recovery"); }
				}
				Vector3 v = rb.linearVelocity;
				v.y = Mathf.MoveTowards(v.y, -26f, 25f * dt);
				v.x *= Mathf.Exp(-1.2f * dt);
				v.z *= Mathf.Exp(-1.2f * dt);
				rb.linearVelocity = v;
			}
		}
		else if (kind == AswKind.GlideTorpedo)
		{
			if (age > 0.35f && !jettisoned)
			{
				wingsOpen = true;
				float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.15f, age));
				for (int i = 0; i < wingFoils.Length; i++)
				{
					if (wingFoils[i] && i < wingFold.Length && i < wingDeployed.Length)
						wingFoils[i].localRotation = Quaternion.Slerp(wingFold[i], wingDeployed[i], u);
				}
			}
			Vector3 pos = rb.position;
			float alt = pos.y - seaY;
			if (!jettisoned && tgt != null)
			{
				Vector3 flat = tgt.transform.position - pos;
				flat.y = 0f;
				if (flat.magnitude < 600f || alt < 260f)
				{
					jettisoned = true;
					HidePartsMatching("Wing_kit", "Clasp", "Tail_cover");
					if (!chuteDeployed) { chuteDeployed = true; SetPartsMatching(true, "Canopy", "Recovery"); }
				}
				else
				{
					Vector3 glideVel = flat.normalized * 165f + Vector3.down * 13f;
					rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, glideVel, 55f * dt);
					if (rb.linearVelocity.sqrMagnitude > 1f)
					{
						rb.MoveRotation(Quaternion.LookRotation(rb.linearVelocity.normalized, Vector3.up));
					}
				}
			}
			else
			{
				if (!chuteDeployed && (jettisoned || alt < 260f))
				{
					chuteDeployed = true;
					HidePartsMatching("Wing_kit", "Clasp", "Tail_cover");
					SetPartsMatching(true, "Canopy", "Recovery");
				}
				Vector3 v = rb.linearVelocity;
				v.y = Mathf.MoveTowards(v.y, -24f, 20f * dt);
				rb.linearVelocity = v;
			}
		}
		else
		{
			// AirTorpedo / AirRocketTorpedo: free fall briefly, then deploy parachute
			if (!chuteDeployed && age > 0.65f)
			{
				chuteDeployed = true;
				SetPartsMatching(true, "Canopy", "Recovery");
			}
			Vector3 v = rb.linearVelocity;
			if (chuteDeployed)
			{
				v.y = Mathf.MoveTowards(v.y, -24f, 18f * dt);
			}
			else
			{
				v.y -= 9.81f * dt;
			}
			rb.linearVelocity = v;
		}

		// Splashdown -> activate homing torpedo!
		if (rb.position.y <= seaY + 0.5f)
		{
			splashed = true;
			HidePartsMatching("Booster", "Shell_", "Wing_kit", "Clasp", "Tail_cover", "Canopy", "Recovery");
			LaunchMix.PlayClips("asw_splash", rb.position, Datum.origin, 0.72f, 0.95f, 30f, 1500f, 2.0f, "SeaSpray", "torpedo_launch");
			if (torpedo != null)
			{
				torpedo.ActivateAirDrop(rb.linearVelocity);
			}
			enabled = false;
		}
	}
}

public class AswDepthBomb : MonoBehaviour
{
	public float proximityRadius = 9f;
	public float sinkSpeed = 9.5f;
	public float maxDepth = 260f;
	public float blastYield = 650f;
	public bool isNuclear;

	private Rigidbody rb;
	private Missile ms;
	private bool underwater;
	private float underwaterTime;
	private bool detonated;

	private void Start()
	{
		rb = GetComponent<Rigidbody>();
		ms = GetComponent<Missile>();
		if (ms) { ms.SetTangible(false); R.Set(ms, "impactFuse", false); }
		// LV-22: Hide mounted rack hardware when falling in flight!
		foreach (Transform t in GetComponentsInChildren<Transform>(true))
		{
			if (!t) continue;
			string n = t.name;
			if (n.IndexOf("Pylon", StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("Rail", StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("Clip", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				t.gameObject.SetActive(false);
			}
		}
	}

	private void FixedUpdate()
	{
		if (detonated || !rb || !ms || ms.disabled || !ms.LocalSim)
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		float seaY = Datum.LocalSeaY;

		if (!underwater)
		{
			rb.useGravity = true;
			if (rb.position.y <= seaY)
			{
				underwater = true;
				underwaterTime = 0f;
				rb.isKinematic = false;
				LaunchMix.PlayClips("db_splash", rb.position, Datum.origin, 0.75f, 0.9f, 30f, 1400f, 2.0f, "SeaSpray");
				foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
				{
					ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
			return;
		}

		underwaterTime += dt;

		// Sinking physics
		rb.isKinematic = false;
		Vector3 v = rb.linearVelocity;
		v.x *= Mathf.Exp(-3.0f * dt);
		v.z *= Mathf.Exp(-3.0f * dt);
		v.y = Mathf.MoveTowards(v.y, -sinkSpeed, 12f * dt);
		rb.linearVelocity = v;
		rb.useGravity = false;

		Vector3 pos = rb.position;
		float depth = seaY - pos.y;

		// Detonate immediately if within 5-10 m of a submarine hull, or on seabed!
		bool trigger = depth >= maxDepth;
		if (!trigger)
		{
			for (int i = 0; i < SubDamage.All.Count; i++)
			{
				SubDamage sd = SubDamage.All[i];
				if (!sd) continue;
				float minD = Vector3.Distance(pos, sd.transform.position);
				var cols = sd.GetComponentsInChildren<Collider>(false);
				for (int c = 0; c < cols.Length; c++)
				{
					Collider col = cols[c];
					if (col != null && col.enabled && !col.isTrigger)
					{
						float cd = Vector3.Distance(col.ClosestPoint(pos), pos);
						if (cd < minD) minD = cd;
					}
				}
				if (minD <= proximityRadius)
				{
					trigger = true;
					break;
				}
			}
		}

		// Seabed check: detonate upon reaching the ocean floor
		if (!trigger)
		{
			float bedY = WaterNav.SampleSeabedY(pos);
			if (!float.IsNegativeInfinity(bedY) && pos.y <= bedY + 1.5f)
			{
				trigger = true;
			}
			else if (Physics.Raycast(pos, Vector3.down, 2.5f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
			{
				trigger = true;
			}
		}

		if (trigger)
		{
			detonated = true;
			Unit owner = null;
			ms.ownerID.TryGetUnit(out owner);
			SubDamage.ApplyUnderwaterBlast(pos, isNuclear ? 380f : 34f, blastYield, isNuclear, owner);
			LaunchMix.PlayClips("db_boom", pos, Datum.origin, 0.9f, isNuclear ? 0.55f : 0.78f, 60f, 3500f, 3.0f, "76mmAutoloader", "SeaSpray");
			Plugin.Detonate(ms);
		}
	}
}

public class AswSonobuoy : MonoBehaviour
{
	private Rigidbody rb;
	private Missile ms;
	private bool floating;
	private float nextScan;
	private float age;
	private static MethodInfo addTargetMi;
	private static bool addTargetSearched;

	private void SetDeployedParts(bool active)
	{
		foreach (Transform t in GetComponentsInChildren<Transform>(true))
		{
			if (!t) continue;
			string n = t.name;
			if (n.IndexOf("Float", StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("Antenna", StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0
				|| n.IndexOf("Receiver", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				t.gameObject.SetActive(active);
			}
		}
	}

	private void Start()
	{
		rb = GetComponent<Rigidbody>();
		ms = GetComponent<Missile>();
		SetDeployedParts(false);
	}

	private void FixedUpdate()
	{
		if (!rb || !ms || ms.disabled || !ms.LocalSim)
		{
			return;
		}
		float dt = Time.fixedDeltaTime;
		age += dt;
		if (age > 240f)
		{
			Destroy(gameObject);
			return;
		}
		float seaY = Datum.LocalSeaY;
		if (!floating && rb.position.y <= seaY)
		{
			floating = true;
			rb.isKinematic = true;
			rb.position = new Vector3(rb.position.x, seaY, rb.position.z);
			rb.rotation = Quaternion.identity;
			SetDeployedParts(true);
			LaunchMix.PlayClips("buoy_splash", rb.position, Datum.origin, 0.5f, 1.15f, 20f, 900f, 1.5f, "SeaSpray");
		}
		else if (!floating)
		{
			rb.useGravity = true;
		}
		if (floating && Time.time >= nextScan)
		{
			nextScan = Time.time + 3f;
			if (!ms.ownerID.TryGetUnit(out Unit owner) || owner == null || owner.NetworkHQ == null)
			{
				return;
			}
			for (int i = 0; i < SubDamage.All.Count; i++)
			{
				SubDamage sd = SubDamage.All[i];
				if (!sd) continue;
				SubController sc = sd.GetComponent<SubController>();
				if (!sc || !sc.aircraft || sc.aircraft.NetworkHQ == owner.NetworkHQ) continue;
				float buoyRange = 15000f;
				SubAcoustics sa = sc.acoustics;
				if (sa != null)
				{
					// Passive acoustic detection: 5 km for quiet subs, up to 15 km for loud/fast subs — NO warning to sub player!
					buoyRange = Mathf.Lerp(5000f, 15000f, Mathf.Clamp01(sa.NoisePercent / 100f));
				}
				if (Vector3.Distance(transform.position, sc.transform.position) <= buoyRange)
				{
					ReportContact(owner.NetworkHQ, sc.aircraft);
				}
			}
		}
	}

	private static void ReportContact(FactionHQ hq, Unit target)
	{
		// LV-04: Use real NO 0.35 FactionHQ.CmdUpdateTrackingInfo(PersistentID)!
		try
		{
			if (hq != null && target != null && !target.disabled)
			{
				hq.CmdUpdateTrackingInfo(target.persistentID);
			}
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("sonobuoy ReportContact: " + ex.Message);
		}
	}
}
