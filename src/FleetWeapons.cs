using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public enum RoundKind
{
	SLBM,
	SubsonicCruise,
	SprintingCruise,
	SupersonicAShM,
	Hypersonic,
	RocketTorpedo,
	TorpedoOnly
}

public static partial class Weapons
{
	private struct Spec
	{
		public RoundKind kind;

		public float cruiseSpeed;

		public float sprintSpeed;

		public float cruiseAlt;

		public float seaAlt;

		public float maxRange;

		public float accel;

		public float gLimit;

		public float yield;

		public float pierce;

		public bool nuclear;

		public float turnMul;

		public float cost;
	}

	private static Spec GetSpec(string id)
	{
		return id switch
		{
			// 6 Strategic SLBMs (Mach 6.8 - 7.6 reentry, multi-stage boost, nuclear warheads)
			"Bulava" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2320f, cruiseAlt = 22000f, maxRange = 260000f, accel = 135f, gLimit = 30f, yield = 380000f, pierce = 800f, nuclear = true, cost = 7.5f },
			"Trident_D5" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2480f, cruiseAlt = 25000f, maxRange = 280000f, accel = 145f, gLimit = 30f, yield = 475000f, pierce = 850f, nuclear = true, cost = 8.8f },
			"Sturgeon" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2240f, cruiseAlt = 23000f, maxRange = 260000f, accel = 125f, gLimit = 28f, yield = 550000f, pierce = 900f, nuclear = true, cost = 10.2f },
			"Trident_LE" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2500f, cruiseAlt = 25000f, maxRange = 290000f, accel = 148f, gLimit = 32f, yield = 460000f, pierce = 850f, nuclear = true, cost = 9.4f },
			"Sineva" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2280f, cruiseAlt = 23500f, maxRange = 270000f, accel = 130f, gLimit = 28f, yield = 420000f, pierce = 800f, nuclear = true, cost = 7.8f },
			"M51" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2420f, cruiseAlt = 24000f, maxRange = 275000f, accel = 142f, gLimit = 30f, yield = 410000f, pierce = 820f, nuclear = true, cost = 8.5f },
			"Orion_U" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2440f, cruiseAlt = 24000f, maxRange = 280000f, accel = 140f, gLimit = 30f, yield = 450000f, pierce = 840f, nuclear = true, cost = 9.2f },
			"Orion_S" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2440f, cruiseAlt = 24000f, maxRange = 280000f, accel = 140f, gLimit = 30f, yield = 450000f, pierce = 840f, nuclear = true, cost = 9.2f },
			"Ladoga_U" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2260f, cruiseAlt = 19500f, maxRange = 240000f, accel = 132f, gLimit = 28f, yield = 2400f, pierce = 750f, nuclear = false, cost = 1.35f },
			"Ladoga_S" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2260f, cruiseAlt = 19500f, maxRange = 240000f, accel = 132f, gLimit = 28f, yield = 2400f, pierce = 750f, nuclear = false, cost = 1.35f },
			"Bulava_U" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2460f, cruiseAlt = 24500f, maxRange = 280000f, accel = 145f, gLimit = 32f, yield = 440000f, pierce = 860f, nuclear = true, cost = 9.0f },
			"Trident_III" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2620f, cruiseAlt = 26000f, maxRange = 300000f, accel = 152f, gLimit = 34f, yield = 520000f, pierce = 900f, nuclear = true, cost = 10.8f },
			"Bark" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2360f, cruiseAlt = 24000f, maxRange = 275000f, accel = 138f, gLimit = 28f, yield = 600000f, pierce = 920f, nuclear = true, cost = 11.5f },
			"Compact" => new Spec { kind = RoundKind.SLBM, cruiseSpeed = 2180f, cruiseAlt = 18500f, maxRange = 210000f, accel = 140f, gLimit = 32f, yield = 2200f, pierce = 720f, nuclear = false, cost = 0.95f },

			// Subsonic Terrain-Hugging / Sea-Skimming Cruise Missiles (Mach 0.71 - 0.76)
			"Tomahawk" => new Spec { kind = RoundKind.SubsonicCruise, cruiseSpeed = 246f, cruiseAlt = 62f, seaAlt = 20f, maxRange = 220000f, accel = 58f, gLimit = 24f, yield = 860f, pierce = 280f, cost = 0.36f },
			"Tomahawk_V" => new Spec { kind = RoundKind.SubsonicCruise, cruiseSpeed = 260f, cruiseAlt = 56f, seaAlt = 14f, maxRange = 260000f, accel = 68f, gLimit = 28f, yield = 980f, pierce = 360f, cost = 0.48f },
			"Burevestnik" => new Spec { kind = RoundKind.SubsonicCruise, cruiseSpeed = 275f, cruiseAlt = 68f, seaAlt = 22f, maxRange = 500000f, accel = 64f, gLimit = 26f, yield = 250000f, pierce = 600f, nuclear = true, cost = 6.5f },
			"LRASM_SL" => new Spec { kind = RoundKind.SubsonicCruise, cruiseSpeed = 270f, cruiseAlt = 48f, seaAlt = 11f, maxRange = 220000f, accel = 72f, gLimit = 30f, yield = 900f, pierce = 420f, cost = 0.78f },
			"Kalibr" => new Spec { kind = RoundKind.SubsonicCruise, cruiseSpeed = 258f, cruiseAlt = 58f, seaAlt = 18f, maxRange = 240000f, accel = 62f, gLimit = 24f, yield = 920f, pierce = 310f, cost = 0.34f },
			"Harpoon" => new Spec { kind = RoundKind.SubsonicCruise, cruiseSpeed = 240f, cruiseAlt = 55f, seaAlt = 12f, maxRange = 140000f, accel = 68f, gLimit = 24f, yield = 620f, pierce = 260f, cost = 0.24f },

			// 3M54 Kalibr-NK / 3M54K Kalibr-PL: Mach 0.77 sea-skimming cruise -> detaches Airframe on final 28% (1.8-9 km) -> Mach 2.85 (965 m/s) terminal dart sprint!
			"Kalibr_NK" => new Spec { kind = RoundKind.SprintingCruise, cruiseSpeed = 262f, sprintSpeed = 965f, cruiseAlt = 70f, seaAlt = 19f, maxRange = 200000f, accel = 250f, gLimit = 55f, yield = 780f, pierce = 410f, cost = 0.52f },
			"Calibr_PL" => new Spec { kind = RoundKind.SprintingCruise, cruiseSpeed = 265f, sprintSpeed = 990f, cruiseAlt = 66f, seaAlt = 16f, maxRange = 210000f, accel = 265f, gLimit = 58f, yield = 840f, pierce = 440f, cost = 0.58f },

			// P-800 Oniks: Mach 2.3-2.4 (780-820 m/s) smooth supersonic sea-skimming / terrain-contouring ramjet
			"Oniks" => new Spec { kind = RoundKind.SupersonicAShM, cruiseSpeed = 820f, sprintSpeed = 780f, cruiseAlt = 65f, seaAlt = 18f, maxRange = 190000f, accel = 185f, gLimit = 52f, yield = 980f, pierce = 480f, cost = 0.68f },

			// 3M22 Zircon / Zircon-M: Solid booster to Mach 2 -> Scramjet climb -> Mach 8.0-8.8 stratocruise -> dense-air terminal dive!
			"Zircon" => new Spec { kind = RoundKind.Hypersonic, cruiseSpeed = 2580f, sprintSpeed = 1850f, cruiseAlt = 8200f, seaAlt = 25f, maxRange = 250000f, accel = 430f, gLimit = 95f, yield = 1450f, pierce = 720f, cost = 1.45f },
			"Zircon_M" => new Spec { kind = RoundKind.Hypersonic, cruiseSpeed = 2850f, sprintSpeed = 2050f, cruiseAlt = 8800f, seaAlt = 22f, maxRange = 290000f, accel = 460f, gLimit = 100f, yield = 1650f, pierce = 820f, cost = 1.85f },

			// Rocket-Assisted Anti-Submarine Torpedoes (91RE1, Sea Lance, Zapad tube-launched & RUM-139 VL-ASROC VLS-launched)
			"RE1" => new Spec { kind = RoundKind.RocketTorpedo, cruiseSpeed = 485f, sprintSpeed = 24.7f, cruiseAlt = 1600f, maxRange = 50000f, accel = 155f, gLimit = 20f, yield = 420f, pierce = 180f, turnMul = 1.35f, cost = 0.34f },
			"Sea_Lance" => new Spec { kind = RoundKind.RocketTorpedo, cruiseSpeed = 520f, sprintSpeed = 26.5f, cruiseAlt = 1800f, maxRange = 60000f, accel = 165f, gLimit = 22f, yield = 480f, pierce = 200f, turnMul = 1.45f, cost = 0.42f },
			"Zapad" => new Spec { kind = RoundKind.RocketTorpedo, cruiseSpeed = 460f, sprintSpeed = 25.0f, cruiseAlt = 1350f, maxRange = 42000f, accel = 155f, gLimit = 22f, yield = 440f, pierce = 190f, turnMul = 1.40f, cost = 0.28f },
			"ASROC" => new Spec { kind = RoundKind.RocketTorpedo, cruiseSpeed = 460f, sprintSpeed = 22.6f, cruiseAlt = 1400f, maxRange = 32000f, accel = 150f, gLimit = 20f, yield = 380f, pierce = 170f, turnMul = 1.45f, cost = 0.26f },

			// Underwater Torpedoes (exact real knots converted to m/s)
			"Mk48" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 28.3f, sprintSpeed = 32.4f, seaAlt = 7f, maxRange = 38000f, yield = 680f, turnMul = 1.05f, cost = 0.19f },
			"Mk48_8" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 29.5f, sprintSpeed = 34.5f, seaAlt = 7f, maxRange = 42000f, yield = 740f, turnMul = 1.15f, cost = 0.26f },
			"Fizik" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 25.7f, sprintSpeed = 33.4f, seaAlt = 7f, maxRange = 40000f, yield = 700f, turnMul = 1.05f, cost = 0.21f },
			"Fizik_3" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 27.5f, sprintSpeed = 35.5f, seaAlt = 7f, maxRange = 45000f, yield = 760f, turnMul = 1.15f, cost = 0.27f },
			"Kit" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 26.5f, sprintSpeed = 30.0f, seaAlt = 6.5f, maxRange = 50000f, yield = 1150f, turnMul = 0.88f, cost = 0.31f },
			"Wake" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 23.2f, sprintSpeed = 0f, seaAlt = 4.5f, maxRange = 24000f, yield = 780f, turnMul = 0.92f, cost = 0.11f },
			"Spearfish" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 28.3f, sprintSpeed = 41.2f, seaAlt = 6.5f, maxRange = 35000f, yield = 700f, turnMul = 1.12f, cost = 0.24f },
			"Seehecht" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 25.7f, sprintSpeed = 0f, seaAlt = 6f, maxRange = 38000f, yield = 640f, turnMul = 1.25f, cost = 0.16f },
			"Mk54" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 21.6f, sprintSpeed = 0f, seaAlt = 5.5f, maxRange = 15000f, yield = 380f, turnMul = 1.45f, cost = 0.085f },
			"Captor_SL" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 16.0f, sprintSpeed = 31.0f, seaAlt = 12f, maxRange = 45000f, yield = 520f, turnMul = 1.40f, cost = 0.14f },
			"Poseidon" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 51.4f, sprintSpeed = 0f, seaAlt = 16f, maxRange = 120000f, yield = 1200000f, nuclear = true, turnMul = 0.72f, cost = 14.0f },
			"Shkval" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 103.0f, sprintSpeed = 0f, seaAlt = 5f, maxRange = 15000f, yield = 560f, turnMul = 0.58f, cost = 0.25f },
			"Shkval_2" => new Spec { kind = RoundKind.TorpedoOnly, cruiseSpeed = 115.0f, sprintSpeed = 0f, seaAlt = 5f, maxRange = 18000f, yield = 620f, turnMul = 0.72f, cost = 0.34f },
			_ => new Spec { kind = RoundKind.SubsonicCruise, cruiseSpeed = 250f, cruiseAlt = 30f, seaAlt = 18f, maxRange = 120000f, accel = 60f, gLimit = 15f, yield = 600f, cost = 0.25f }
		};
	}

	private static void CopyNuclearWarheadEffects(Missile dst, Missile nukeDonor)
	{
		if (!dst || !nukeDonor)
		{
			return;
		}
		try
		{
			object srcWh = R.Get<object>(nukeDonor, "warhead");
			object dstWh = R.Get<object>(dst, "warhead");
			if (srcWh == null || dstWh == null)
			{
				return;
			}
			FieldInfo[] fields = srcWh.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fi in fields)
			{
				if (fi.FieldType == typeof(GameObject))
				{
					object val = fi.GetValue(srcWh);
					if (val != null)
					{
						fi.SetValue(dstWh, val);
					}
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("nuke warhead copy: " + ex.Message);
		}
	}

	public static void Prepare(Encyclopedia e)
	{
		enc = e;
		GameObject save = new GameObject("Leviathan • Ordnance");
		save.SetActive(value: false);
		Object.DontDestroyOnLoad(save);
		holder = save.transform;
		Pack wp = Fleet.Read("Arsenal");
		Pack marinePack = null;
		try
		{
			marinePack = Fleet.Read("Marine");
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("marine pack load: " + ex.Message);
		}
		Pack expPack = null;
		try
		{
			expPack = Fleet.Read("Expansion");
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("expansion pack load: " + ex.Message);
		}
		List<WeaponInfo> donors = (from w in Resources.FindObjectsOfTypeAll<WeaponInfo>()
			where w && w.weaponPrefab && w.weaponPrefab.GetComponent<Missile>() && w.weaponPrefab.GetComponent<MissileSeeker>() && w.weaponPrefab.GetComponent<Missile>().definition
			orderby w.name
			select w).ToList();
		WeaponInfo asm = donors.FirstOrDefault((WeaponInfo w) => w.name == "info_AShM1") ?? donors.FirstOrDefault((WeaponInfo w) => w.weaponPrefab.GetComponent<OpticalSeekerCruiseMissile>()) ?? donors.FirstOrDefault();
		WeaponInfo ballistic = (from w in donors
			where w.weaponPrefab.GetComponent<BallisticMissileGuidance>()
			orderby w.targetRequirements.maxRange descending
			select w).FirstOrDefault() ?? donors.FirstOrDefault((WeaponInfo w) => w.name == "info_rocket_MLRS1") ?? asm;
		WeaponInfo cruise = donors.FirstOrDefault((WeaponInfo w) => !w.nuclear && w.weaponPrefab.GetComponent<OpticalSeekerCruiseMissile>()) ?? asm;
		WeaponInfo nukeDonor = (from w in donors
			where w.nuclear && w.weaponPrefab && w.weaponPrefab.GetComponent<Missile>()
			orderby w.weaponPrefab.GetComponent<Missile>().GetYield() descending
			select w).FirstOrDefault() ?? ballistic;
		if (!asm)
		{
			throw new Exception("Missing stock missile prefabs");
		}
		Missile nukeMissile = nukeDonor ? nukeDonor.weaponPrefab.GetComponent<Missile>() : null;
		MarineRvRegistry.RegisterRvPrefabs(e, marinePack, ballistic, nukeMissile, holder);
		Plugin.Log.LogInfo($"Game flight profiles: {ballistic.name}, {cruise.name}, {asm.name}, nuke={nukeDonor?.name}");
		for (int i = 0; i < models.Length; i++)
		{
			var (id, label, L) = models[i];
			Spec spec = GetSpec(id);
			bool tube = spec.kind == RoundKind.TorpedoOnly || id == "RE1" || id == "Calibr_PL" || id == "Sea_Lance" || id == "Zapad" || id == "Captor_SL";
			WeaponInfo donor = ((spec.kind == RoundKind.SLBM) ? ballistic : ((tube || id == "Kalibr_NK" || id == "Calibr_PL" || id == "Harpoon" || id == "Oniks" || id == "Zircon" || id == "Zircon_M" || id == "LRASM_SL") ? asm : cruise));
			GameObject go = Object.Instantiate(donor.weaponPrefab, holder, worldPositionStays: false);
			go.name = "LV_" + id;
			HideRenderers(go);
			VLSBooster stockBooster = go.GetComponentInChildren<VLSBooster>(includeInactive: true);
			if (stockBooster)
			{
				Object.DestroyImmediate(stockBooster.gameObject);
			}
			Missile m = go.GetComponent<Missile>();
			WeaponInfo w = Object.Instantiate(donor);
			w.name = go.name + "_info";
			w.weaponName = label;
			w.shortName = label;
			w.description = BuildDescription(label, id, spec, tube);
			w.weaponPrefab = go;
			w.fireInterval = (tube ? 0.75f : ((spec.kind == RoundKind.SLBM) ? 0.9f : 0.55f));
			bool gateNuclear = spec.nuclear && id != "Poseidon";
			w.nuclear = gateNuclear;
			w.strategic = gateNuclear;
			w.costPerRound = spec.cost > 0f ? spec.cost : 0.25f;
			w.overHorizon = true;
			TargetRequirements req = w.targetRequirements;
			req.lineOfSight = false;
			req.minAlignment = -1f;
			req.minOwnerSpeed = 0f;
			req.minRange = (tube ? 0f : 180f);
			req.maxRange = spec.maxRange;
			req.minAltitude = -500f;
			req.maxAltitude = ((spec.kind == RoundKind.Hypersonic || spec.kind == RoundKind.SupersonicAShM) ? 16000f : 6000f);
			req.maxSpeed = ((spec.kind == RoundKind.Hypersonic) ? 1200f : 600f);
			w.targetRequirements = req;
			R.Set(m, "info", w);
			if (spec.nuclear && nukeMissile != null)
			{
				CopyNuclearWarheadEffects(m, nukeMissile);
				R.Set(m, "blastYield", spec.yield);
			}
			else if (spec.kind != RoundKind.TorpedoOnly)
			{
				R.Set(m, "blastYield", spec.yield);
			}
			if (spec.pierce > 0f)
			{
				R.Set(m, "pierceDamage", spec.pierce);
			}
			R.Set(m, "impactFuse", true);
			R.Set(m, "supersonicDrag", 0f);
			R.Set(m, "maxPitchSpeed", Mathf.Max(340f, spec.cruiseSpeed * 0.85f));
			// Disable stock proxyFuse and MissileSeeker so radar-emitting/jamming targets NEVER cause premature mid-air bursts!
			try { object pf = R.Get<object>(m, "proxyFuse"); if (pf != null) R.Set(pf, "enabled", false); } catch { }
			foreach (MissileSeeker sk in go.GetComponentsInChildren<MissileSeeker>(true)) sk.enabled = false;
			if (!spec.nuclear) w.airburstHeight = 0f;

			UnitDefinition def = Object.Instantiate(m.definition);
			def.name = (def.jsonKey = go.name);
			def.unitName = label;
			def.description = w.description;
			def.unitPrefab = go;
			def.length = L;
			m.definition = def;
			if (def is MissileDefinition md)
			{
				if (enc.missiles == null)
				{
					enc.missiles = new List<MissileDefinition>();
				}
				enc.missiles.Add(md);
			}
			NetworkIdentity net = go.GetComponent<NetworkIdentity>();
			if (net)
			{
				net.PrefabHash = Fnv.Hash("Leviathan/" + def.jsonKey, Plugin.Hashes);
			}
			Register(def);

			Transform visual = new GameObject("LV_Model").transform;
			visual.SetParent(go.transform, worldPositionStays: false);
			visual.localPosition = Vector3.back * (L * 0.5f);
			bool useMarine = marinePack != null && marinePack.groups.ContainsKey(id);
			bool useExp = !useMarine && expPack != null && expPack.groups.ContainsKey(id);
			Pack activePack = useMarine ? marinePack : (useExp ? expPack : wp);
			Transform[] a = activePack.Build(id, visual, go.layer);

			FleetRound r = go.AddComponent<FleetRound>();
			r.weaponId = id;
			r.kind = spec.kind;
			r.length = L;
			r.tube = tube;
			r.winged = !tube && spec.kind != RoundKind.SLBM;
			if (useMarine)
			{
				MarineMissile mm = go.AddComponent<MarineMissile>();
				mm.weaponId = id;
				mm.hasWaterCap = !id.EndsWith("_S");
				mm.isNuclear = spec.nuclear;
				mm.cruiseSpeed = spec.cruiseSpeed;
				mm.length = L;
				mm.nodes = a;
			}
			r.cruiseSpeed = spec.cruiseSpeed;
			r.sprintSpeed = spec.sprintSpeed;
			r.cruiseAlt = spec.cruiseAlt;
			r.seaAlt = spec.seaAlt;
			r.maxRange = spec.maxRange;
			r.accel = spec.accel;
			r.gLimit = spec.gLimit;
			r.isNuclear = spec.nuclear;
			r.burn = ((spec.kind == RoundKind.SLBM) ? 20.4f : Mathf.Max(m.GetThrustDuration(), 2.4f));

			List<Pack.Node> nodes = activePack.groups[id].nodes;
			r.foils = a.Where((Transform t) => t.name.StartsWith("Wing") || t.name.StartsWith("Delta") || t.name.StartsWith("Grid") || t.name.StartsWith("Tail") || t.name.StartsWith("Stab") || t.name.StartsWith("Fin") || t.name.StartsWith("Plane")).ToArray();
			r.fold = r.foils.Select((Transform t) => t.localRotation).ToArray();
			r.deployed = r.foils.Select(delegate(Transform t)
			{
				var pr = nodes[Array.IndexOf(a, t)].props;
				if (pr != null && pr.TryGetValue("oq", out string oq))
				{
					float[] q = oq.Split(',').Select((string x) => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
					return t.localRotation * new Quaternion(q[0], q[1], q[2], q[3]);
				}
				return t.localRotation;
			}).ToArray();
			r.foldPos = r.foils.Select((Transform t) => t.localPosition).ToArray();
			r.deployedPos = r.foils.Select(delegate(Transform t)
			{
				var pr = nodes[Array.IndexOf(a, t)].props;
				if (pr != null && pr.TryGetValue("op", out string op))
				{
					float[] p = op.Split(',').Select((string x) => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
					if (p.Length == 3)
					{
						return t.localPosition + new Vector3(p[0], p[1], p[2]);
					}
				}
				return t.localPosition;
			}).ToArray();
			r.rotors = a.Where((Transform t) => t.name.StartsWith("Rotor") || t.name.StartsWith("Screw_")).ToArray();

			// Stage ordering tailored to each weapon's real architecture:
			// - MarineMissile handles its own WaterCap / Stage / Fairing / MIRV warhead separation!
			// - Expansion SLBMs: Stage_A -> Interstage -> Stage_B (leaving Forebody!)
			// - Kalibr_NK / Calibr_PL: Booster / Aft -> Airframe
			// - 91RE1 / ASROC / Sea_Lance / Zapad: Booster / Aft -> Adapter -> Fairing_Bottom -> Fairing_Top
			r.stages = useMarine
				? new Transform[0]
				: a.Where((Transform t) => t.name.StartsWith("Stage_") || t.name == "Interstage" || t.name == "Booster" || t.name.StartsWith("Fairing_") || t.name == "Adapter" || (spec.kind == RoundKind.SprintingCruise && t.name == "Airframe") || ((spec.kind == RoundKind.RocketTorpedo || id == "Calibr_PL") && t.name == "Aft")).OrderBy(delegate(Transform t)
				{
					if (t.name == "Stage_A" || t.name == "Booster") return "0";
					if (t.name == "Interstage" || t.name == "Adapter") return "1";
					if (t.name == "Stage_B" || t.name == "Airframe" || t.name == "Aft") return "2";
					if (t.name.StartsWith("Fairing_")) return "3_" + t.name;
					return t.name;
				}).ToArray();
			r.ends = r.stages.Select((Transform t) => go.transform.InverseTransformPoint(t.position).z + (t.GetComponent<MeshFilter>()?.sharedMesh.bounds.max.z ?? 0f)).ToArray();

			if (spec.kind == RoundKind.TorpedoOnly)
			{
				Torpedo torp = go.AddComponent<Torpedo>();
				torp.speed = spec.cruiseSpeed;
				torp.sprintSpeed = spec.sprintSpeed;
				torp.sprintRange = ((id == "Spearfish") ? 4500f : ((id == "Captor_SL") ? 3500f : 3500f));
				torp.range = spec.maxRange;
				torp.tail = L * 0.5f;
				torp.runDepth = spec.seaAlt;
				torp.turnRateMul = ((spec.turnMul > 0f) ? spec.turnMul : 1f);
				torp.isNuclear = spec.nuclear;
				torp.isSupercavitating = (id == "Shkval" || id == "Shkval_2");
				if (!spec.nuclear)
				{
					R.Set(m, "blastYield", spec.yield * Mathf.Clamp(Plugin.TorpedoPower.Value, 0.1f, 10f));
				}
			}
			else if (spec.kind == RoundKind.RocketTorpedo)
			{
				// Attach dormant Torpedo component that activates when Inner_body splashes into the ocean!
				Torpedo torp2 = go.AddComponent<Torpedo>();
				torp2.airDropped = true;
				torp2.speed = spec.sprintSpeed;
				torp2.range = 16000f;
				torp2.tail = ((id == "RE1") ? 1.62f : 1.02f);
				torp2.wakeLocalZ = ((id == "RE1") ? 0.54f : 0.07f);
				torp2.runDepth = 6f;
				torp2.turnRateMul = spec.turnMul;
				torp2.enabled = false;
				R.Set(m, "blastYield", spec.yield * Mathf.Clamp(Plugin.TorpedoPower.Value, 0.1f, 10f));
			}

			HashSet<Transform> fx = new HashSet<Transform>();
			List<AudioSource> motorAudios = new List<AudioSource>();
			Array motors = R.Get<Array>(m, "motors");
			if (motors != null)
			{
				foreach (object motor in motors)
				{
					string[] array = new string[2] { "particleSystems", "trailEmitters" };
					foreach (string key in array)
					{
						Array set = R.Get<Array>(motor, key);
						if (set == null)
						{
							continue;
						}
						foreach (Component c in set)
						{
							if (c && c.transform != go.transform && c.transform.IsChildOf(go.transform))
							{
								fx.Add(c.transform);
							}
						}
					}
					Array auds = R.Get<Array>(motor, "audioSources");
					if (auds != null)
					{
						foreach (AudioSource au in auds)
						{
							if (au)
							{
								motorAudios.Add(au);
							}
						}
					}
				}
			}
			r.exhaust = fx.Where((Transform t) => !fx.Any((Transform p) => p != t && t.IsChildOf(p))).ToArray();
			r.motorAudio = motorAudios.ToArray();
			r.Shift((0f - L) * 0.5f);
			Plugin.Log.LogInfo($"Loaded {label} [{spec.kind} {spec.cruiseSpeed:F0} m/s] / FX {r.exhaust.Length} / stages {r.stages.Length}");
			Infos.Add(id, w);
		}
	}

	private static string BuildDescription(string label, string id, Spec spec, bool tube)
	{
		return spec.kind switch
		{
			RoundKind.SLBM => $"{label} — Three-stage strategic SLBM (Mach {spec.cruiseSpeed / 330f:F1} reentry, {(spec.nuclear ? $"{spec.yield * 0.001f:F0} kt nuclear MIRV" : $"{spec.yield:F0} kg conventional MIRV")})",
			RoundKind.Hypersonic => $"{label} — Scramjet hypersonic cruise missile (Mach 8.0 / {spec.cruiseSpeed:F0} m/s stratocruise & steep dive)",
			RoundKind.SupersonicAShM => $"{label} — Supersonic ramjet anti-ship missile (Mach 2.55 hi-lo / Mach 2.24 sea-skimming)",
			RoundKind.SprintingCruise => $"{label} — Subsonic cruise (Mach 0.77) + detachable Mach 2.85 ({spec.sprintSpeed:F0} m/s) terminal dart",
			RoundKind.SubsonicCruise => $"{label} — Terrain-following / sea-skimming cruise missile ({spec.cruiseSpeed:F0} m/s, {spec.seaAlt:F0} m sea-skim)",
			RoundKind.RocketTorpedo => $"{label} — Rocket-boosted ASW standoff torpedo (Mach {spec.cruiseSpeed / 340f:F1} ballistic delivery + {spec.sprintSpeed * 1.943844f:F0} kt homing torpedo)",
			_ => $"{label} — {(id == "Shkval" ? "Supercavitating underwater rocket" : (spec.nuclear ? "Autonomous nuclear mega-torpedo" : "Heavyweight homing torpedo"))} ({spec.cruiseSpeed * 1.943844f:F0}{(spec.sprintSpeed > spec.cruiseSpeed ? "-" + (spec.sprintSpeed * 1.943844f).ToString("F0") : "")} kt)"
		};
	}

	public static WeaponMount Bank(Fleet profile, Transform model, Transform[] vis, string id, bool tube, int block, List<int> ids)
	{
		string key = "LV_" + profile.id + (tube ? "_T" : "_V") + block + "_" + id;
		GameObject g = new GameObject(key);
		g.transform.SetParent(holder, worldPositionStays: false);
		WeaponInfo w = Infos[id];
		float half = w.weaponPrefab.GetComponent<FleetRound>().length * 0.5f;
		foreach (int n in ids)
		{
			Transform t = Pack.Find(vis, (tube ? "pt_torp_" : "pt_silo_") + (n + 1).ToString("D2"));
			if (!t)
			{
				throw new Exception("Missing socket " + key + " " + n);
			}
			Quaternion q = (tube ? t.localRotation : Quaternion.Euler(-90f, 0f, 0f));
			MountedMissile mm = Round(g.transform, (tube ? "aktube_" : "aksilo_") + n, w, model.InverseTransformPoint(t.position) - q * Vector3.forward * (half + 0.18f), q);
			mm.priority = block * 32 + ids.IndexOf(n);
			mm.Rearmable = false;
			R.Set(mm, "bayDoors", new BayDoor[0]);
			R.Set(mm, "rotaryTransform", null);
			R.Set(mm, "railDirection", MountedMissile.RailDirection.Forward);
			R.Set(mm, "deploySound", null);
			R.Set(mm, "railSpeed", tube ? 11f : 22f);
			R.Set(mm, "railDelay", 0f);
			R.Set(mm, "railLength", 0.01f);
			R.Set(mm, "deployParticles", null);
		}
		return NewMount(key, w.weaponName + "  x" + ids.Count, g, w, ids.Count, 0f, 0f);
	}
}

public sealed class FleetRound : MonoBehaviour
{
	public string weaponId = "";

	public RoundKind kind;

	public float length;

	public float burn;

	public float cruiseSpeed = 250f;

	public float sprintSpeed;

	public float cruiseAlt = 30f;

	public float seaAlt = 18f;

	public float maxRange = 150000f;

	public float accel = 75f;

	public float gLimit = 20f;

	public bool isNuclear;

	public bool tube;

	public bool winged;

	private DepartureMist mist;

	private bool clear;

	private bool ignited;

	private bool armed;

	private bool sprinting;

	private bool splashedTorp;
	public bool SplashedTorp => splashedTorp;

	private bool ejectSoundPlayed;

	private bool breachPlayed;

	private bool exhaustStopped;

	private Vector3 bearing;

	private Vector3 launchPos;

	private GlobalPosition fallbackGoal;

	private bool hasGoal;

	private float initialFlatRange;

	private float curSpeed;

	private float tubeExitTravel;

	private Transform tubeGuide;

	private bool closePassed;

	private float recedeTimer;

	private float jinkSeed;

	public Transform[] foils = Array.Empty<Transform>();

	public Transform[] rotors = Array.Empty<Transform>();

	public Transform[] stages = Array.Empty<Transform>();

	public Transform[] exhaust = Array.Empty<Transform>();

	public AudioSource[] motorAudio = Array.Empty<AudioSource>();

	public Quaternion[] fold = Array.Empty<Quaternion>();

	public Quaternion[] deployed = Array.Empty<Quaternion>();

	public Vector3[] foldPos = Array.Empty<Vector3>();

	public Vector3[] deployedPos = Array.Empty<Vector3>();

	public float[] ends = Array.Empty<float>();

	private Rigidbody body;

	private AudioSource flightSnd;

	private float age;

	private float flightAge;

	private int released;

	private readonly List<Collider> targetCols = new List<Collider>();

	private Unit cachedTarget;

	private static readonly Action<Missile> NativeDetectCollisions = AccessTools.MethodDelegate<Action<Missile>>(AccessTools.Method(typeof(Missile), "DetectCollisions"));

	private static readonly PropertyInfo TimeSinceSpawnProp = AccessTools.Property(typeof(Missile), "timeSinceSpawn");

	public void Shift(float z)
	{
		if (mist)
		{
			mist.Shift(z);
		}
		foreach (Transform t in exhaust)
		{
			if (t)
			{
				t.position = transform.TransformPoint(Vector3.forward * z);
			}
		}
	}

	private void OnEnable()
	{
		body = GetComponent<Rigidbody>();
		age = 0f;
		flightAge = 0f;
		clear = false;
		ignited = false;
		armed = false;
		sprinting = false;
		splashedTorp = false;
		ejectSoundPlayed = false;
		breachPlayed = false;
		exhaustStopped = false;
		mist = null;
		released = 0;
		bearing = Vector3.zero;
		hasGoal = false;
		initialFlatRange = 0f;
		curSpeed = 0f;
		tubeExitTravel = 0f;
		tubeGuide = null;
		closePassed = false;
		recedeTimer = 0f;
		cachedTarget = null;
		targetCols.Clear();
		jinkSeed = UnityEngine.Random.Range(0f, 100f);
		foreach (Transform t in stages)
		{
			if (t)
			{
				t.gameObject.SetActive(value: true);
			}
		}
		for (int i = 0; i < foils.Length; i++)
		{
			if (foils[i])
			{
				foils[i].localRotation = fold[i];
				if (i < foldPos.Length) foils[i].localPosition = foldPos[i];
			}
		}
		Shift((0f - length) * 0.5f);
	}

	public static bool StartTick(Missile __instance)
	{
		if (!__instance.TryGetComponent<FleetRound>(out var _))
		{
			return true;
		}
		return false;
	}

	public static bool FlightTick(Missile __instance)
	{
		return !__instance.TryGetComponent<FleetRound>(out var _);
	}

	public static bool MotorTick(Missile __instance)
	{
		if (!__instance.TryGetComponent<FleetRound>(out var r))
		{
			return true;
		}
		if (__instance.disabled)
		{
			return false;
		}
		// LV-14: Yield to MarineMissile during underwater cold launch so both never fight over rb.linearVelocity!
		if (__instance.TryGetComponent<MarineMissile>(out var mm) && mm.HoldingColdLaunch)
		{
			return false;
		}
		return r.Tick(__instance);
	}

	private Unit GetTarget(Missile m, out Vector3 tgtPos, out Vector3 tgtVel, out bool isNavalOrSub)
	{
		Unit tgt = R.Get<Unit>(m, "target");
		if (tgt == null && m.targetID.IsValid)
		{
			UnitRegistry.TryGetUnit(m.targetID, out tgt);
		}
		isNavalOrSub = false;
		if (tgt != null && !tgt.disabled)
		{
			Vector3 raw = tgt.transform.position;
			tgtVel = ((tgt.rb != null) ? tgt.rb.linearVelocity : Vector3.zero);
			float seaY = Datum.LocalSeaY;
			bool onOrUnderWater = tgt is Ship || tgt.GetComponent<SubController>() != null || raw.y <= seaY + 5f;
			isNavalOrSub = onOrUnderWater;
			if (kind != RoundKind.RocketTorpedo && onOrUnderWater && raw.y > seaY - 10f)
			{
				// Aim squarely at ship hull above waterline so high-speed sea-skimmers/divers don't clip water early
				raw.y = Mathf.Max(raw.y + Mathf.Clamp(tgt.maxRadius * 0.1f, 1.5f, 4.2f), seaY + 2.2f);
			}
			tgtPos = raw;
			fallbackGoal = raw.ToGlobalPosition();
			hasGoal = true;
			return tgt;
		}
		tgtVel = Vector3.zero;
		if (!hasGoal)
		{
			Vector3 fwd = ((bearing.sqrMagnitude > 0.1f) ? bearing : Vector3.forward);
			Vector3 guess = transform.position + fwd * 28000f;
			guess.y = Datum.LocalSeaY + 1.5f;
			if (Physics.Linecast(guess + Vector3.up * 4000f, guess - Vector3.up * 500f, out var hit, PhysicsLayers.StaticsMask))
			{
				guess.y = Mathf.Max(Datum.LocalSeaY + 1.5f, hit.point.y + 1.5f);
			}
			fallbackGoal = guess.ToGlobalPosition();
			hasGoal = true;
		}
		tgtPos = fallbackGoal.ToLocalPosition();
		isNavalOrSub = tgtPos.y <= Datum.LocalSeaY + 4f;
		return null;
	}

	private void ComputeInitialBearing(Missile m)
	{
		Vector3 tgtPos;
		Vector3 tgtVel;
		bool naval;
		Unit tgt = GetTarget(m, out tgtPos, out tgtVel, out naval);
		launchPos = transform.position;
		if (tgt != null || hasGoal)
		{
			Vector3 flat = Vector3.ProjectOnPlane(tgtPos - transform.position, Vector3.up);
			if (flat.sqrMagnitude > 25f)
			{
				initialFlatRange = flat.magnitude;
				bearing = flat.normalized;
				return;
			}
		}
		Vector3 bow = -transform.up;
		if (m.ownerID.TryGetUnit(out var owner) && owner)
		{
			bow = owner.transform.forward;
		}
		bearing = Vector3.ProjectOnPlane(bow, Vector3.up).normalized;
		if (bearing.sqrMagnitude < 0.1f)
		{
			bearing = Vector3.forward;
		}
		initialFlatRange = 28000f;
	}

	private void StartExhaustFx(Missile m)
	{
		exhaustStopped = false;
		foreach (Transform root in exhaust)
		{
			if (!root)
			{
				continue;
			}
			ParticleSystem[] componentsInChildren = root.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			foreach (ParticleSystem fx in componentsInChildren)
			{
				if (!fx.isPlaying)
				{
					fx.Play(withChildren: false);
				}
			}
			TrailEmitter[] componentsInChildren2 = root.GetComponentsInChildren<TrailEmitter>(includeInactive: true);
			for (int j = 0; j < componentsInChildren2.Length; j++)
			{
				componentsInChildren2[j].StartTrail();
			}
		}
		foreach (AudioSource au in motorAudio)
		{
			if (au && !au.isPlaying)
			{
				Plugin.Route(au);
				au.Play();
			}
		}
		if (flightSnd == null)
		{
			flightSnd = R.Get<AudioSource>(m, "flightSound");
		}
	}

	private void StopExhaustFx()
	{
		if (exhaustStopped)
		{
			return;
		}
		exhaustStopped = true;
		if (mist)
		{
			mist.StopMist();
		}
		foreach (Transform root in exhaust)
		{
			if (!root)
			{
				continue;
			}
			ParticleSystem[] componentsInChildren = root.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			for (int j = 0; j < componentsInChildren.Length; j++)
			{
				componentsInChildren[j].Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
			}
			TrailEmitter[] componentsInChildren2 = root.GetComponentsInChildren<TrailEmitter>(includeInactive: true);
			for (int k = 0; k < componentsInChildren2.Length; k++)
			{
				componentsInChildren2[k].StopTrail();
			}
		}
		foreach (AudioSource au in motorAudio)
		{
			if (au && au.isPlaying)
			{
				au.Stop();
			}
		}
	}

	private void UpdateFlightAudioAndSensors(Missile m, float dt)
	{
		float spd = body.linearVelocity.magnitude;
		m.speed = spd;
		try
		{
			TimeSinceSpawnProp?.SetValue(m, m.timeSinceSpawn + dt);
		}
		catch
		{
		}
		if (GameAssets.i != null && GameAssets.i.airDensityAltitude != null)
		{
			m.airDensity = GameAssets.i.airDensityAltitude.Evaluate(transform.position.GlobalY() * 0.001f);
		}
		if (flightSnd != null)
		{
			float num = Mathf.Clamp01((-50f + spd) / Mathf.Max(340f, cruiseSpeed * 0.75f));
			flightSnd.volume = Mathf.MoveTowards(flightSnd.volume, num, dt * 1.5f);
			flightSnd.pitch = 0.55f + 1.15f * num;
		}
		if (!exhaustStopped)
		{
			float p = ((kind == RoundKind.Hypersonic) ? 1.28f : ((kind == RoundKind.SupersonicAShM || sprinting) ? 1.12f : 0.96f));
			foreach (AudioSource au in motorAudio)
			{
				if (au && au.isPlaying)
				{
					au.pitch = p;
				}
			}
		}
	}

	private void DetachStage(int idx, Vector3 extraImpulse, bool playSepAudio = true)
	{
		if (idx < 0 || idx >= stages.Length)
		{
			return;
		}
		Transform t = stages[idx];
		if (!t || !t.gameObject.activeSelf)
		{
			return;
		}
		if (playSepAudio)
		{
			LaunchMix.PlayStageSep(t.position, kind == RoundKind.SLBM);
		}
		GameObject piece = Object.Instantiate(t.gameObject, t.position, t.rotation, Datum.origin);
		piece.transform.localScale = t.lossyScale;
		Rigidbody loose = piece.AddComponent<Rigidbody>();
		loose.linearVelocity = body.linearVelocity - transform.forward * 7f + extraImpulse;
		loose.angularVelocity = transform.right * 1.3f + transform.forward * 0.8f;
		loose.linearDamping = 0.35f;
		Object.Destroy(piece, 8f);
		t.gameObject.SetActive(value: false);
		Shift(ends[idx]);
	}

	private float SampleTerrainHeight(Vector3 pos)
	{
		float sea = Datum.LocalSeaY;
		if (Physics.Linecast(new Vector3(pos.x, sea + 4500f, pos.z), new Vector3(pos.x, sea - 10f, pos.z), out var hit, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
		{
			return Mathf.Max(sea, hit.point.y);
		}
		return sea;
	}

	private static readonly float[] TerrainScanDists = new float[11]
	{
		100f, 220f, 360f, 520f, 720f, 950f, 1200f, 1500f, 1850f, 2250f, 2700f
	};

	private bool HasClearLOS(Vector3 from, Vector3 to)
	{
		if (Physics.Linecast(from, to, out var hit, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
		{
			return Vector3.Distance(hit.point, to) < 35f;
		}
		return true;
	}

	private float ComputeTerrainClearPitch(Vector3 flatDir, float seaClearance, float landClearance, float maxScanDist)
	{
		float sea = Datum.LocalSeaY;
		Vector3 p = transform.position;
		float safeLand = Mathf.Max(landClearance, 55f);
		float h0 = SampleTerrainHeight(p);
		float reqHere = h0 + ((h0 > sea + 1.5f) ? safeLand : seaClearance);
		float maxPitchRad = Mathf.Clamp((reqHere - p.y) * 0.055f, -22f, 50f) * (MathF.PI / 180f);

		for (int i = 0; i < TerrainScanDists.Length; i++)
		{
			float d = TerrainScanDists[i];
			if (d > maxScanDist)
			{
				break;
			}
			float h = SampleTerrainHeight(p + flatDir * d);
			float reqY = h + ((h > sea + 1.5f) ? safeLand : seaClearance);
			float pitchRad = Mathf.Atan2(reqY - p.y, d);
			if (pitchRad > maxPitchRad)
			{
				maxPitchRad = pitchRad;
			}
		}

		Vector3 fwdDir = (body.linearVelocity.sqrMagnitude > 1f) ? body.linearVelocity.normalized : flatDir;
		float probeDist = Mathf.Max(350f, curSpeed * 1.4f);
		if (Physics.SphereCast(p, 5f, fwdDir, out _, probeDist, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
		{
			float minClimb = 38f * (MathF.PI / 180f);
			if (maxPitchRad < minClimb)
			{
				maxPitchRad = minClimb;
			}
		}

		return Mathf.Clamp(maxPitchRad, -22f * (MathF.PI / 180f), 50f * (MathF.PI / 180f));
	}

	private Vector3 ProNavSteer(Vector3 curVel, Vector3 toTarget, Vector3 targetVel, float navGain, float maxG, float alignWeight, float dt)
	{
		float spd = Mathf.Max(curVel.magnitude, 20f);
		Vector3 vHat = curVel / spd;
		float dist = Mathf.Max(toTarget.magnitude, 1f);
		Vector3 rHat = toTarget / dist;
		Vector3 vRel = targetVel - curVel;
		float vc = Mathf.Max(0f - Vector3.Dot(vRel, rHat), spd * 0.35f);
		Vector3 omega = Vector3.Cross(toTarget, vRel) / Mathf.Max(dist * dist, 36f);
		Vector3 aPn = navGain * vc * Vector3.Cross(omega, vHat);
		Vector3 aAlign = (rHat - vHat) * (spd * alignWeight);
		Vector3 aLat = Vector3.ProjectOnPlane(aPn + aAlign, vHat);
		float maxAcc = maxG * 9.81f;
		if (aLat.magnitude > maxAcc)
		{
			aLat = aLat.normalized * maxAcc;
		}
		Vector3 newDir = (curVel + aLat * dt).normalized;
		return newDir;
	}

	private bool CheckProximityOrHullHit(Missile m, Unit tgt, Vector3 prevPos, Vector3 nextPos)
	{
		if (!armed || m.disabled)
		{
			return false;
		}
		// Swept linecast against solid colliders (never owner)
		if (Physics.Linecast(prevPos, nextPos, out var hit, PhysicsLayers.OnlySolid.value, QueryTriggerInteraction.Ignore))
		{
			bool isOwner = m.ownerID.TryGetUnit(out var ow) && ow && hit.collider.transform.IsChildOf(ow.transform);
			if (!isOwner && hit.collider.sharedMaterial != GameAssets.i.WaterMaterial)
			{
				transform.position = hit.point - body.linearVelocity.normalized * 0.25f;
				body.MovePosition(transform.position);
				bool hitTerrain = hit.collider.sharedMaterial == GameAssets.i.terrainMaterial;
				m.Arm();
				m.Detonate(hit.normal, !hitTerrain, hitTerrain);
				return true;
			}
		}
		if (tgt != null && !tgt.disabled)
		{
			float centerDist = Vector3.Distance(nextPos, tgt.transform.position);
			if (centerDist < 220f)
			{
				if (cachedTarget != tgt)
				{
					cachedTarget = tgt;
					targetCols.Clear();
					tgt.GetComponentsInChildren(includeInactive: false, targetCols);
				}
				float minD = centerDist;
				for (int i = 0; i < targetCols.Count; i++)
				{
					Collider c = targetCols[i];
					if (c != null && c.enabled && !c.isTrigger && c.sharedMaterial != GameAssets.i.WaterMaterial)
					{
						Vector3 cp = c.ClosestPoint(nextPos);
						float d = Vector3.Distance(cp, nextPos);
						if (d < minD)
						{
							minD = d;
						}
					}
				}
				// Tight direct-impact fuse so surface missiles strike radar targets directly instead of exploding mid-air!
				bool receding = Vector3.Dot(tgt.transform.position - nextPos, body.linearVelocity) < 0f;
				float fuseR = isNuclear ? 22f : (receding ? 5.5f : ((curSpeed > 1200f) ? 4.0f : 2.2f));
				if (minD <= fuseR)
				{
					transform.position = nextPos;
					body.MovePosition(nextPos);
					m.Arm();
					m.Detonate(-body.linearVelocity.normalized, hitArmor: true, hitTerrain: false);
					return true;
				}
			}
		}
		return false;
	}

	private bool Tick(Missile m)
	{
		if (kind == RoundKind.TorpedoOnly)
		{
			age += Time.fixedDeltaTime;
			AnimateFoils();
			return false;
		}
		if (splashedTorp)
		{
			return false;
		}
		if (!body)
		{
			return true;
		}
		float dt = Time.fixedDeltaTime;
		for (int i = 0; i < rotors.Length; i++)
		{
			if (rotors[i])
			{
				rotors[i].Rotate(0f, 0f, dt * ((i == 0) ? 960f : (-960f)));
			}
		}
		if (!m.LocalSim)
		{
			age += dt;
			AnimateFoils();
			return false;
		}

		// =========================================================
		// PHASE 0: TUBE / SILO COLD EJECTION & WATER COLUMN ASCENT
		// =========================================================
		if (!clear)
		{
			if (bearing.sqrMagnitude < 0.1f)
			{
				ComputeInitialBearing(m);
			}
			float seaY = Datum.LocalSeaY;
			if (tube && (kind == RoundKind.RocketTorpedo || kind == RoundKind.SprintingCruise || kind == RoundKind.SubsonicCruise))
			{
				// Tube-launched missiles (91RE1, Sea Lance, Zapad, Calibr-PL): exit horizontal tube then pitch up to breach!
				if (!ejectSoundPlayed)
				{
					ejectSoundPlayed = true;
					LaunchMix.PlayTubeFire(transform.position, 0.95f);
				}
				if (tubeGuide == null && m.ownerID.TryGetUnit(out var src) && src && src.TryGetComponent<SubController>(out var ship))
				{
					float best = float.MaxValue;
					for (int k = 0; k < ship.torpDoors.Length; k++)
					{
						Transform pt = ship.Socket(k, tube: true);
						if (pt)
						{
							float err = (pt.position - pt.forward * (length * 0.5f + 0.18f) - body.position).sqrMagnitude;
							if (err < best)
							{
								best = err;
								tubeGuide = pt;
							}
						}
					}
				}
				if (tubeGuide != null && tubeExitTravel < length + 1.8f)
				{
					Rigidbody hull = tubeGuide.GetComponentInParent<Rigidbody>();
					Vector3 p = tubeGuide.position + tubeGuide.forward * (tubeExitTravel - length * 0.5f - 0.18f);
					body.useGravity = false;
					body.position = p;
					body.rotation = tubeGuide.rotation;
					body.linearVelocity = (hull ? hull.GetPointVelocity(p) : Vector3.zero) + tubeGuide.forward * 18f;
					tubeExitTravel += 18f * dt;
					age += dt;
					return false;
				}
				Vector3 breachDir = (bearing * 0.52f + Vector3.up * 0.85f).normalized;
				Vector3 curDir = ((body.linearVelocity.sqrMagnitude > 1f) ? body.linearVelocity.normalized : transform.forward);
				Vector3 nextDir = Vector3.RotateTowards(curDir, breachDir, 1.35f * dt, 0f);
				body.useGravity = false;
				body.angularVelocity = Vector3.zero;
				body.linearVelocity = nextDir * 24f;
				body.MoveRotation(Quaternion.LookRotation(nextDir, Vector3.up));
				if (transform.position.y < seaY + length * 0.5f + 1.2f)
				{
					age += dt;
					return false;
				}
			}
			else
			{
				// Vertical VLS / SLBM cold gas-steam generator ejection (realistic 22-25 m/s underwater!)
				if (!ejectSoundPlayed)
				{
					ejectSoundPlayed = true;
					LaunchMix.PlayColdEject(transform.position, Datum.origin, kind == RoundKind.SLBM);
				}
				float ejectSpd = ((kind == RoundKind.SLBM) ? 22f : 24.5f);
				if (!breachPlayed && transform.position.y >= seaY && launchPos.y < seaY - 1.5f)
				{
					breachPlayed = true;
					LaunchMix.PlayWaterBreach(transform.position);
				}
				if (transform.position.y < seaY + length * 0.5f + 1.6f || age < 0.22f)
				{
					body.useGravity = false;
					body.angularVelocity = Vector3.zero;
					body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, Vector3.up * ejectSpd, dt * 42f);
					age += dt;
					return false;
				}
			}

			if (!breachPlayed && launchPos.y < seaY + 1f)
			{
				breachPlayed = true;
				LaunchMix.PlayWaterBreach(transform.position);
			}
			clear = true;
			age = 0f;
			R.Set(m, "underwater", false);
		}

		// =========================================================
		// PHASE 1: POST-BREACH COLD-LAUNCH HOVER & MAIN IGNITION
		// =========================================================
		float coastTime = ((kind == RoundKind.SLBM) ? 0.52f : ((kind == RoundKind.Hypersonic || kind == RoundKind.SupersonicAShM) ? 0.24f : 0.20f));
		if (!ignited)
		{
			ComputeInitialBearing(m);
			if (age < coastTime)
			{
				// Realistic broach pause above water while gas-thrusters tip nose toward target azimuth
				float frac = Mathf.Clamp01(age / Mathf.Max(0.05f, coastTime));
				float tipDeg = ((kind == RoundKind.SLBM) ? 4f : ((kind == RoundKind.Hypersonic) ? 18f : 24f)) * frac;
				Vector3 tipDir = Vector3.RotateTowards(Vector3.up, bearing, tipDeg * (MathF.PI / 180f), 0f);
				body.useGravity = false;
				body.angularVelocity = Vector3.zero;
				body.linearVelocity += Vector3.down * (9.81f * dt);
				body.MoveRotation(Quaternion.LookRotation(tipDir, Vector3.Slerp(-bearing, Vector3.up, frac * 0.5f)));
				age += dt;
				return false;
			}
			ignited = true;
			flightAge = 0f;
			curSpeed = Mathf.Max(18f, body.linearVelocity.magnitude);
			bool highE = kind == RoundKind.Hypersonic || kind == RoundKind.SupersonicAShM || kind == RoundKind.RocketTorpedo;
			mist = DepartureMist.Begin(transform, length * 0.5f, winged, kind == RoundKind.SLBM, highE);
			StartExhaustFx(m);
		}

		age += dt;
		flightAge += dt;
		AnimateFoils();

		if (!armed && flightAge > 0.45f)
		{
			armed = true;
			m.SetTangible(tangible: true);
			if (kind != RoundKind.RocketTorpedo)
			{
				m.Arm();
			}
		}

		Vector3 prevPos = body.position;
		Vector3 tgtPos;
		Vector3 tgtVel;
		bool isNavalOrSub;
		Unit tgt = GetTarget(m, out tgtPos, out tgtVel, out isNavalOrSub);

		// Keep Missile.aimPoint updated for HUD/radar/native collision checks
		m.SetAimpoint(tgtPos.ToGlobalPosition(), tgtVel);

		switch (kind)
		{
		case RoundKind.SLBM:
			StepSLBM(m, tgt, tgtPos, tgtVel, dt);
			break;
		case RoundKind.Hypersonic:
			StepHypersonic(m, tgt, tgtPos, tgtVel, dt);
			break;
		case RoundKind.SupersonicAShM:
			StepOniks(m, tgt, tgtPos, tgtVel, dt);
			break;
		case RoundKind.SprintingCruise:
		case RoundKind.SubsonicCruise:
			StepCruise(m, tgt, tgtPos, tgtVel, isNavalOrSub, dt);
			break;
		case RoundKind.RocketTorpedo:
			if (StepRocketTorpedo(m, tgt, tgtPos, tgtVel, isNavalOrSub, dt))
			{
				return false;
			}
			break;
		}

		UpdateFlightAudioAndSensors(m, dt);

		Vector3 nextPos = prevPos + body.linearVelocity * dt;
		if (CheckProximityOrHullHit(m, tgt, prevPos, nextPos))
		{
			return false;
		}
		if (kind != RoundKind.RocketTorpedo)
		{
			R.Set(m, "underwater", WaterManager.IsUnderWater(transform.position));
			NativeDetectCollisions(m);
		}
		return false;
	}

	private void AnimateFoils()
	{
		if (age < 1.5f)
		{
			float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1.1f, age));
			for (int i = 0; i < foils.Length; i++)
			{
				if (foils[i])
				{
					foils[i].localRotation = Quaternion.Slerp(fold[i], deployed[i], u);
					if (i < foldPos.Length && i < deployedPos.Length)
						foils[i].localPosition = Vector3.Lerp(foldPos[i], deployedPos[i], u);
				}
			}
		}
	}

	// 1. STRATEGIC SLBMs (Bulava, Trident D5, Sturgeon, Trident LE, Sineva, M51.3)
	private void StepSLBM(Missile m, Unit tgt, Vector3 tgtPos, Vector3 tgtVel, float dt)
	{
		Vector3 toTgt = tgtPos - body.position;
		Vector3 flatTo = new Vector3(toTgt.x, 0f, toTgt.z);
		float flatDist = flatTo.magnitude;
		Vector3 flatDir = ((flatDist > 5f) ? (flatTo / flatDist) : bearing);

		// Scale burn duration & peak speed smoothly for close (<20 km) vs cross-map (40-180 km) targets
		float rangeScale = Mathf.Clamp01(Mathf.InverseLerp(4000f, 45000f, Mathf.Max(initialFlatRange, flatDist)));
		float effBurn = Mathf.Lerp(10.5f, 20.4f, rangeScale);
		float peakSpd = Mathf.Lerp(950f, cruiseSpeed, rangeScale);
		float apogee = Mathf.Clamp(Mathf.Max(initialFlatRange, flatDist) * 0.34f, 3800f, cruiseAlt);

		// 3-Stage separations spaced cleanly across boost phase (Stage_01 -> Stage_02 -> Stage_03 -> Nose_shell RV!)
		if (released < stages.Length)
		{
			float sepFrac = ((released == 0) ? 0.34f : ((released == 1) ? 0.68f : 1f));
			if (flightAge >= effBurn * sepFrac)
			{
				DetachStage(released, transform.right * ((released % 2 == 0) ? 2.2f : (-2.2f)));
				released++;
				if (released >= stages.Length)
				{
					StopExhaustFx();
				}
			}
		}

		float seaY = Datum.LocalSeaY;
		float alt = body.position.y - seaY;
		Vector3 curVel = body.linearVelocity;
		Vector3 desiredDir;

		if (flightAge < effBurn && flatDist > 2200f)
		{
			// Powered 3-stage gravity turn toward ballistic apogee
			float bFrac = Mathf.Clamp01(flightAge / effBurn);
			curSpeed = Mathf.MoveTowards(curSpeed, peakSpd, accel * (0.75f + 0.5f * bFrac) * dt);
			float pitchDeg = Mathf.Lerp(86f, 34f, Mathf.SmoothStep(0f, 1f, bFrac));
			if (alt > apogee * 0.85f)
			{
				pitchDeg = Mathf.Min(pitchDeg, 18f);
			}
			desiredDir = (flatDir * Mathf.Cos(pitchDeg * (MathF.PI / 180f)) + Vector3.up * Mathf.Sin(pitchDeg * (MathF.PI / 180f))).normalized;
			Vector3 newDir = Vector3.RotateTowards(curVel.normalized, desiredDir, 0.55f * dt, 0f);
			body.useGravity = false;
			body.linearVelocity = newDir * curSpeed;
			body.MoveRotation(Quaternion.LookRotation(newDir, Vector3.Slerp(-flatDir, Vector3.up, Mathf.Clamp01(bFrac * 1.4f))));
		}
		else
		{
			// Midcourse ballistic arc -> steep Mach 7-8 Proportional-Navigation reentry!
			StopExhaustFx();
			float tGo = Mathf.Clamp(toTgt.magnitude / Mathf.Max(curSpeed, 300f), 0f, 22f);
			Vector3 leadPos = tgtPos + tgtVel * tGo;
			if (tgt == null || leadPos.y < seaY)
			{
				leadPos.y = Mathf.Max(tgtPos.y, seaY + 1f);
			}
			Vector3 toLead = leadPos - body.position;
			// Arc cleanly over apogee before terminal plunge
			if (flatDist > apogee * 0.85f && alt < apogee * 0.92f && flightAge < effBurn + 12f)
			{
				float climbLeft = apogee - alt;
				Vector3 arcAim = toLead + Vector3.up * Mathf.Clamp(climbLeft * 1.25f, 0f, 12000f);
				desiredDir = ProNavSteer(curVel, arcAim, Vector3.zero, 3.2f, 14f, 0.9f, dt);
				curSpeed = Mathf.MoveTowards(curSpeed, peakSpd * 0.94f, 18f * dt);
			}
			else
			{
				// Hypersonic reentry plunge onto target!
				curSpeed = Mathf.MoveTowards(curSpeed, peakSpd * 1.04f, 45f * dt);
				desiredDir = ProNavSteer(curVel, toLead, tgtVel, 4.4f, gLimit, 2.2f, dt);
			}
			body.useGravity = false;
			body.angularVelocity = Vector3.zero;
			body.linearVelocity = desiredDir * curSpeed;
			body.MoveRotation(Quaternion.LookRotation(desiredDir, Vector3.up));
		}
	}

	// 2. 3M22 ZIRCON (Mach 8.0 / 2,580 m/s Scramjet Hypersonic Aeroballistic Missile)
	private void StepHypersonic(Missile m, Unit tgt, Vector3 tgtPos, Vector3 tgtVel, float dt)
	{
		// Stage 1 solid booster separates at 2.2s (~Mach 2.0) and scramjet lights off!
		const float boosterBurn = 2.2f;
		if (released == 0 && stages.Length > 0 && flightAge >= boosterBurn)
		{
			DetachStage(0, -transform.up * 2.5f);
			released = 1;
			LaunchMix.PlayScramjetLight(transform.position);
		}

		float seaY = Datum.LocalSeaY;
		float alt = body.position.y - seaY;
		Vector3 toTgt = tgtPos - body.position;
		Vector3 flatTo = new Vector3(toTgt.x, 0f, toTgt.z);
		float flatDist = flatTo.magnitude;
		Vector3 flatDir = ((flatDist > 5f) ? (flatTo / flatDist) : bearing);

		float tGo = Mathf.Clamp(toTgt.magnitude / Mathf.Max(curSpeed, 600f), 0f, 16f);
		Vector3 leadPos = tgtPos + tgtVel * tGo;
		Vector3 toLead = leadPos - body.position;
		float leadFlatDist = new Vector2(toLead.x, toLead.z).magnitude;

		// Dynamic stratocruise altitude scaled to shot range (280-750m for short <6 km shots; 1.8-8.2 km for medium/long-range shots)
		float targetCruiseAlt = ((initialFlatRange < 6000f) ? Mathf.Clamp(initialFlatRange * 0.12f, 280f, 750f) : Mathf.Clamp(initialFlatRange * 0.18f, 1800f, 8200f));
		float diveStartDist = Mathf.Max(alt * 2.65f + curSpeed * 1.45f, 6800f);

		Vector3 curVel = body.linearVelocity;
		Vector3 newDir;

		if (flightAge < boosterBurn)
		{
			// Phase 1: Solid booster kick from 24 m/s to 680 m/s (Mach 2.0) pitching onto target azimuth at ~48 deg climb
			float pitchDeg = ((initialFlatRange < 6000f) ? 20f : 44f);
			float u = Mathf.SmoothStep(0f, 1f, flightAge / boosterBurn);
			curSpeed = Mathf.Lerp(25f, 680f, u);
			Vector3 climbGoal = (flatDir * Mathf.Cos(pitchDeg * (MathF.PI / 180f)) + Vector3.up * Mathf.Sin(pitchDeg * (MathF.PI / 180f))).normalized;
			newDir = Vector3.Slerp(Vector3.up, climbGoal, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flightAge / 1.35f))).normalized;
		}
		else if (leadFlatDist > diveStartDist && leadFlatDist > initialFlatRange * 0.44f)
		{
			// Phase 2: Scramjet climb & Mach 8.0 (2,580 m/s) stratospheric cruise!
			curSpeed = Mathf.MoveTowards(curSpeed, cruiseSpeed, accel * dt);
			float altErr = targetCruiseAlt - alt;
			float climbAngle = Mathf.Clamp(altErr * 0.014f, -14f, 38f) * (MathF.PI / 180f);
			Vector3 leadFlatDir = ((leadFlatDist > 10f) ? new Vector3(toLead.x, 0f, toLead.z).normalized : flatDir);
			Vector3 cruiseGoal = (leadFlatDir * Mathf.Cos(climbAngle) + Vector3.up * Mathf.Sin(climbAngle)).normalized;
			newDir = Vector3.RotateTowards(curVel.normalized, cruiseGoal, 1.05f * dt, 0f);
		}
		else
		{
			// Phase 3: High-authority terminal dive with dense-air deceleration (2,580 m/s -> 1,850 m/s near sea level)
			float airFrac = Mathf.Clamp01(alt / 5500f);
			float termSpd = Mathf.Lerp(sprintSpeed, cruiseSpeed, airFrac);
			curSpeed = Mathf.MoveTowards(curSpeed, termSpd, 480f * dt);
			newDir = ProNavSteer(curVel, toLead, tgtVel, 5.2f, 95f, 4.2f, dt);
			if (leadFlatDist < 5500f && toLead.sqrMagnitude > 1f)
			{
				newDir = Vector3.RotateTowards(newDir, toLead.normalized, 0.95f * dt, 0f);
			}

			if (toTgt.magnitude < 550f)
			{
				closePassed = true;
			}
			if (closePassed && toTgt.magnitude > 80f && Vector3.Dot(toTgt, newDir) < -0.2f)
			{
				recedeTimer += dt;
				if (recedeTimer > 0.8f)
				{
					// Never orbit in a carousel if target was lost/dodged
					m.Arm();
					m.Detonate(newDir, hitArmor: false, hitTerrain: false);
					return;
				}
			}
		}

		// Hard ceiling safety (never climb past 10.5 km!)
		if (alt > 10500f && newDir.y > 0f)
		{
			newDir = new Vector3(newDir.x, 0f, newDir.z).normalized;
		}
		body.useGravity = false;
		body.angularVelocity = Vector3.zero;
		body.linearVelocity = newDir * curSpeed;
		body.MoveRotation(Quaternion.LookRotation(newDir, Vector3.up));
	}

	// 3. P-800 ONIKS (Mach 2.3-2.4 smooth supersonic sea-skimming / terrain-contouring ramjet)
	private void StepOniks(Missile m, Unit tgt, Vector3 tgtPos, Vector3 tgtVel, float dt)
	{
		const float boosterBurn = 2.05f;
		if (released == 0 && stages.Length > 0 && flightAge >= boosterBurn)
		{
			DetachStage(0, -transform.up * 2f);
			released = 1;
		}

		float seaY = Datum.LocalSeaY;
		Vector3 toTgt = tgtPos - body.position;
		Vector3 flatTo = new Vector3(toTgt.x, 0f, toTgt.z);
		float flatDist = flatTo.magnitude;
		Vector3 flatDir = ((flatDist > 5f) ? (flatTo / flatDist) : bearing);

		float tGo = Mathf.Clamp(toTgt.magnitude / Mathf.Max(curSpeed, 300f), 0f, 18f);
		Vector3 leadPos = tgtPos + tgtVel * tGo;
		Vector3 toLead = leadPos - body.position;
		Vector3 leadFlat = new Vector3(toLead.x, 0f, toLead.z);
		float leadFlatDist = leadFlat.magnitude;
		Vector3 leadFlatDir = ((leadFlatDist > 5f) ? (leadFlat / leadFlatDist) : flatDir);

		Vector3 curVel = body.linearVelocity;
		Vector3 newDir;

		if (flightAge < boosterBurn)
		{
			// Smooth pitch-over onto target bearing at +8 deg and supersonic booster kick to 560 m/s
			float pitchDeg = 8f;
			curSpeed = Mathf.Lerp(24f, 560f, Mathf.SmoothStep(0f, 1f, flightAge / boosterBurn));
			Vector3 pitchGoal = (leadFlatDir * Mathf.Cos(pitchDeg * (MathF.PI / 180f)) + Vector3.up * Mathf.Sin(pitchDeg * (MathF.PI / 180f))).normalized;
			newDir = Vector3.Slerp(Vector3.up, pitchGoal, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flightAge / 1.15f))).normalized;
		}
		else if (leadFlatDist > 3200f || (leadFlatDist >= 500f && !HasClearLOS(body.position, tgtPos)))
		{
			// Consistent Mach 2.4 (820 m/s) sea-skimming / terrain-contouring cruise
			curSpeed = Mathf.MoveTowards(curSpeed, cruiseSpeed, accel * dt);
			float climbRad = ComputeTerrainClearPitch(leadFlatDir, seaAlt, 65f, Mathf.Min(2700f, Mathf.Max(900f, leadFlatDist)));
			Vector3 horiz = leadFlatDir;
			bool overWater = SampleTerrainHeight(body.position) <= seaY + 1.5f;
			if (overWater && leadFlatDist > 3500f && leadFlatDist < 7000f)
			{
				// Mild anti-CIWS horizontal S-weave only over open sea
				float weave = Mathf.Sin((Time.time + jinkSeed) * 2.2f) * 0.055f;
				horiz = (leadFlatDir + Vector3.Cross(Vector3.up, leadFlatDir) * weave).normalized;
			}
			Vector3 goal = (horiz * Mathf.Cos(climbRad) + Vector3.up * Mathf.Sin(climbRad)).normalized;
			newDir = Vector3.RotateTowards(curVel.normalized, goal, 3.0f * dt, 0f);
			if (body.position.y < seaY + 5f && newDir.y < 0f)
			{
				newDir.y = 0.04f;
				newDir.Normalize();
			}
		}
		else
		{
			// Terminal 52G Pro-Nav strike locked tightly onto target lead point
			curSpeed = Mathf.MoveTowards(curSpeed, sprintSpeed, accel * dt);
			newDir = ProNavSteer(curVel, toLead, tgtVel, 4.8f, 52f, 3.6f, dt);
			if (toLead.sqrMagnitude > 1f)
			{
				newDir = Vector3.RotateTowards(newDir, toLead.normalized, 0.85f * dt, 0f);
			}
			if (body.position.y < seaY + 4f && leadPos.y >= seaY && newDir.y < 0f)
			{
				newDir.y = 0.02f;
				newDir.Normalize();
			}
			if (toTgt.magnitude < 400f)
			{
				closePassed = true;
			}
			if (closePassed && toTgt.magnitude > 60f && Vector3.Dot(toTgt, newDir) < -0.2f)
			{
				recedeTimer += dt;
				if (recedeTimer > 0.8f)
				{
					m.Arm();
					m.Detonate(newDir, hitArmor: false, hitTerrain: false);
					return;
				}
			}
		}

		body.useGravity = false;
		body.angularVelocity = Vector3.zero;
		body.linearVelocity = newDir * curSpeed;
		body.MoveRotation(Quaternion.LookRotation(newDir, Vector3.up));
	}

	// 4. TOMAHAWK, 3M14 KALIBR, UGM-84 HARPOON & 3M54 KALIBR-NK (Subsonic Cruise + Kalibr-NK Mach 2.85 Dart Sprint!)
	private void StepCruise(Missile m, Unit tgt, Vector3 tgtPos, Vector3 tgtVel, bool isNaval, float dt)
	{
		float boosterBurn = ((weaponId == "Harpoon") ? 1.8f : 2.25f);
		if (released == 0 && stages.Length > 0 && flightAge >= boosterBurn)
		{
			DetachStage(0, -transform.up * 1.8f);
			released = 1;
		}

		float seaY = Datum.LocalSeaY;
		Vector3 toTgt = tgtPos - body.position;
		Vector3 flatTo = new Vector3(toTgt.x, 0f, toTgt.z);
		float flatDist = flatTo.magnitude;
		Vector3 flatDir = ((flatDist > 5f) ? (flatTo / flatDist) : bearing);

		// 3M54 Kalibr-NK Stage 3 Supersonic Terminal Sprint (detaches Airframe & wings only on final 28% [1.8-9.0 km], ignites Forebody dart to Mach 2.85!)
		float sprintDist = Mathf.Clamp(initialFlatRange * 0.28f, 1800f, 9000f);
		if (kind == RoundKind.SprintingCruise && !sprinting && flightAge > boosterBurn + 2.6f && flatDist <= sprintDist)
		{
			sprinting = true;
			if (released < stages.Length)
			{
				DetachStage(released, -transform.up * 2.6f);
				released++;
			}
			LaunchMix.PlayIgnition(transform.position, slbm: false, highEnergy: true);
		}

		float targetSpd = (sprinting ? sprintSpeed : cruiseSpeed);
		float curSeaAlt = (sprinting ? 11f : seaAlt);
		float tGo = Mathf.Clamp(toTgt.magnitude / Mathf.Max(curSpeed, 180f), 0f, 25f);
		Vector3 leadPos = tgtPos + tgtVel * tGo;
		Vector3 toLead = leadPos - body.position;
		Vector3 leadFlat = new Vector3(toLead.x, 0f, toLead.z);
		float leadFlatDist = leadFlat.magnitude;
		Vector3 leadFlatDir = ((leadFlatDist > 5f) ? (leadFlat / leadFlatDist) : flatDir);

		Vector3 curVel = body.linearVelocity;
		Vector3 newDir;

		float terminalDist = (sprinting ? 2600f : 1650f);
		if (flightAge < boosterBurn)
		{
			// Smooth vertical-to-horizontal turnover directly onto target azimuth
			curSpeed = Mathf.Lerp(23f, cruiseSpeed * 0.96f, Mathf.SmoothStep(0f, 1f, flightAge / boosterBurn));
			Vector3 levelGoal = (leadFlatDir + Vector3.up * 0.08f).normalized;
			newDir = Vector3.Slerp(Vector3.up, levelGoal, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flightAge / (boosterBurn * 0.88f)))).normalized;
		}
		else if (leadFlatDist > terminalDist || (leadFlatDist >= 450f && !HasClearLOS(body.position, tgtPos)))
		{
			// Dense ridge-angle terrain-contouring / sea-skimming cruise (or Mach 2.85 wave-top sprint for Kalibr-NK!)
			curSpeed = Mathf.MoveTowards(curSpeed, targetSpd, accel * dt);
			float landClear = sprinting ? 85f : Mathf.Max(cruiseAlt, 60f);
			float climbRad = ComputeTerrainClearPitch(leadFlatDir, curSeaAlt, landClear, Mathf.Min(2700f, Mathf.Max(800f, leadFlatDist)));
			Vector3 goal = (leadFlatDir * Mathf.Cos(climbRad) + Vector3.up * Mathf.Sin(climbRad)).normalized;
			newDir = Vector3.RotateTowards(curVel.normalized, goal, 2.8f * dt, 0f);
			if (body.position.y < seaY + 5f && newDir.y < 0f)
			{
				newDir.y = 0.04f;
				newDir.Normalize();
			}
		}
		else
		{
			// Terminal strike: Tomahawk/Kalibr pop-up bunt dive on land targets; direct low sea-skim Pro-Nav on warships
			curSpeed = Mathf.MoveTowards(curSpeed, targetSpd, accel * dt);
			Vector3 terminalAim = isNaval ? toLead : (toLead + Vector3.up * 0.5f);
			if (!sprinting && !isNaval && leadFlatDist > 620f && leadFlatDist < 1600f)
			{
				terminalAim += Vector3.up * 85f;
			}
			newDir = ProNavSteer(curVel, terminalAim, tgtVel, sprinting ? 4.8f : 3.8f, gLimit, sprinting ? 3.2f : 2.4f, dt);
			if (sprinting && terminalAim.sqrMagnitude > 1f)
			{
				newDir = Vector3.RotateTowards(newDir, terminalAim.normalized, 0.9f * dt, 0f);
			}
			if (isNaval && body.position.y < seaY + 4f && newDir.y < 0f)
			{
				newDir.y = 0.02f;
				newDir.Normalize();
			}
			if (toTgt.magnitude < 300f)
			{
				closePassed = true;
			}
			if (closePassed && toTgt.magnitude > 60f && Vector3.Dot(toTgt, newDir) < -0.2f)
			{
				recedeTimer += dt;
				if (recedeTimer > 1.0f)
				{
					m.Arm();
					m.Detonate(newDir, hitArmor: false, hitTerrain: false);
					return;
				}
			}
		}

		Vector3 right = Vector3.Cross(Vector3.up, newDir).normalized;
		float bank = ((flightAge > boosterBurn) ? Mathf.Clamp(Vector3.Dot(right, curVel.normalized) * 45f, -32f, 32f) : 0f);
		Quaternion look = Quaternion.LookRotation(newDir, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
		body.useGravity = false;
		body.angularVelocity = Vector3.zero;
		body.linearVelocity = newDir * curSpeed;
		body.MoveRotation(look);
	}

	// 5. 91RE1 & RUM-139 VL-ASROC (Supersonic Ballistic Rocket Boost -> Fairing Split -> Active Homing Underwater Torpedo!)
	private bool StepRocketTorpedo(Missile m, Unit tgt, Vector3 tgtPos, Vector3 tgtVel, bool isNavalOrSub, float dt)
	{
		float seaY = Datum.LocalSeaY;
		// Booster separates at 2.3s, Adapter separates at 2.55s
		if (released == 0 && stages.Length > 0 && flightAge >= 2.3f)
		{
			DetachStage(0, -transform.up * 2f);
			released = 1;
			StopExhaustFx();
		}
		if (released == 1 && stages.Length > 1 && flightAge >= 2.55f)
		{
			DetachStage(1, transform.right * 1.5f, playSepAudio: false);
			released = 2;
		}

		float tGo = Mathf.Clamp(Vector3.Distance(body.position, tgtPos) / Mathf.Max(curSpeed, 220f), 0f, 20f);
		Vector3 predTgt = tgtPos + tgtVel * tGo;
		Vector3 splashPoint = predTgt;
		if (isNavalOrSub)
		{
			// Aim water entry ~380 m short of the enemy ship/submarine along approach vector so the dropped torpedo enters water cleanly
			Vector3 approach = Vector3.ProjectOnPlane(predTgt - launchPos, Vector3.up);
			if (approach.sqrMagnitude > 100f)
			{
				splashPoint = predTgt - approach.normalized * Mathf.Min(380f, approach.magnitude * 0.25f);
			}
			splashPoint.y = seaY;
		}

		Vector3 toSplash = splashPoint - body.position;
		Vector3 flatTo = new Vector3(toSplash.x, 0f, toSplash.z);
		float flatDist = flatTo.magnitude;
		Vector3 flatDir = ((flatDist > 5f) ? (flatTo / flatDist) : bearing);
		float apogee = Mathf.Clamp(initialFlatRange * 0.20f, 380f, cruiseAlt);
		float alt = body.position.y - seaY;

		// Split clamshell fairings (Fairing_Bottom & Fairing_Top) only on descent above water, exposing Inner_body torpedo!
		if (released == 2 && stages.Length >= 4 && flightAge > 2.8f && body.linearVelocity.y < 0f && (flatDist < 1200f || alt < 260f))
		{
			DetachStage(2, -transform.up * 4.5f);
			DetachStage(3, transform.up * 4.5f, playSepAudio: false);
			released = 4;
		}

		Vector3 curVel = body.linearVelocity;
		Vector3 newDir;
		if (flightAge < 2.3f)
		{
			curSpeed = Mathf.Lerp(24f, cruiseSpeed, Mathf.SmoothStep(0f, 1f, flightAge / 2.3f));
			float loftDeg = Mathf.Clamp(Mathf.Lerp(18f, 44f, initialFlatRange / 30000f), 18f, 44f);
			Vector3 goal = (flatDir * Mathf.Cos(loftDeg * (MathF.PI / 180f)) + Vector3.up * Mathf.Sin(loftDeg * (MathF.PI / 180f))).normalized;
			newDir = Vector3.Slerp(curVel.normalized, goal, Mathf.Clamp01(dt * 3.2f)).normalized;
		}
		else if (flatDist > apogee * 1.15f && alt < apogee * 0.85f && flightAge < 8f)
		{
			curSpeed = Mathf.MoveTowards(curSpeed, cruiseSpeed * 0.88f, 18f * dt);
			Vector3 arcGoal = (toSplash + Vector3.up * (apogee - alt)).normalized;
			newDir = Vector3.RotateTowards(curVel.normalized, arcGoal, 0.9f * dt, 0f);
		}
		else
		{
			curSpeed = Mathf.MoveTowards(curSpeed, 290f, 24f * dt);
			newDir = ProNavSteer(curVel, toSplash, Vector3.zero, 3.6f, gLimit, 2.0f, dt);
		}

		if (Vector3.Distance(body.position, tgtPos) < 250f)
		{
			closePassed = true;
		}
		if (closePassed && Vector3.Dot(tgtPos - body.position, newDir) < -0.2f && (recedeTimer += dt) > 0.7f)
		{
			m.Arm();
			m.Detonate(newDir, hitArmor: false, hitTerrain: false);
			return true;
		}

		body.useGravity = false;
		body.angularVelocity = Vector3.zero;
		body.linearVelocity = newDir * curSpeed;
		body.MoveRotation(Quaternion.LookRotation(newDir, Vector3.up));

		// Check water splashdown after boost!
		if (flightAge > 2.4f && body.position.y + body.linearVelocity.y * dt <= seaY + 0.6f)
		{
			float bedY = WaterNav.SampleSeabedY(body.position);
			bool overWater = float.IsNegativeInfinity(bedY) || bedY < seaY - 1.5f;
			if (overWater)
			{
				// Release any remaining fairings and drop Inner_body homing torpedo into the sea!
				while (released < stages.Length)
				{
					DetachStage(released, transform.up * ((released % 2 == 0) ? (-4f) : 4f), playSepAudio: false);
					released++;
				}
				StopExhaustFx();
				LaunchMix.PlayWaterBreach(body.position);
				splashedTorp = true;
				tube = true;
				R.Set(m, "impactFuse", false);
				R.Set(m, "underwater", false);
				Torpedo torp = GetComponent<Torpedo>();
				if (torp != null)
				{
					torp.ActivateAirDrop(body.linearVelocity);
					return true;
				}
			}
			// Hit land directly if fired onto land
			m.Arm();
			R.Set(m, "impactFuse", true);
			m.Detonate(Vector3.up, hitArmor: false, hitTerrain: true);
			return true;
		}
		return false;
	}
}
