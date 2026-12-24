using System.Collections.Generic;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public static class WaterNav
{
	public static bool IsBridgeCollider(Collider c)
	{
		if (!c)
		{
			return false;
		}
		Transform t = c.transform;
		for (int depth = 0; depth < 4 && t != null; depth++)
		{
			string n = t.name;
			if (!string.IsNullOrEmpty(n) && n.IndexOf("bridge", System.StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}
			t = t.parent;
		}
		return false;
	}

	public static float SampleSeabedY(Vector3 worldXZ, Transform ignoreRoot = null)
	{
		float seaY = Datum.LocalSeaY;
		PhysicsMaterial waterMat = GameAssets.i != null ? GameAssets.i.WaterMaterial : null;

		// Pass 1: Cast down from just above sea level (BELOW bridge decks!) to get true seabed
		Vector3 lowOrigin = new Vector3(worldXZ.x, seaY + 1.5f, worldXZ.z);
		float bestY = float.NegativeInfinity;
		RaycastHit[] hits = Physics.RaycastAll(lowOrigin, Vector3.down, 2500f, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < hits.Length; i++)
		{
			Collider c = hits[i].collider;
			if (!c || c.attachedRigidbody != null) continue;
			if (waterMat != null && c.sharedMaterial == waterMat) continue;
			if (ignoreRoot != null && c.transform.IsChildOf(ignoreRoot)) continue;
			if (IsBridgeCollider(c)) continue;
			if (hits[i].point.y > bestY)
			{
				bestY = hits[i].point.y;
			}
		}
		if (bestY != float.NegativeInfinity)
		{
			return bestY;
		}

		// Pass 2: Origin was likely inside a tall hill/island — cast down from high altitude
		Vector3 highOrigin = new Vector3(worldXZ.x, seaY + 2500f, worldXZ.z);
		hits = Physics.RaycastAll(highOrigin, Vector3.down, 4000f, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < hits.Length; i++)
		{
			Collider c = hits[i].collider;
			if (!c || c.attachedRigidbody != null) continue;
			if (waterMat != null && c.sharedMaterial == waterMat) continue;
			if (ignoreRoot != null && c.transform.IsChildOf(ignoreRoot)) continue;
			if (IsBridgeCollider(c)) continue;
			if (hits[i].point.y > bestY)
			{
				bestY = hits[i].point.y;
			}
		}
		return bestY;
	}
}

public static class Spawn
{
	private static readonly Dictionary<Hangar, float> failed = new Dictionary<Hangar, float>();

	private static readonly Dictionary<Hangar, (GlobalPosition gpos, float yaw)> cache = new Dictionary<Hangar, (GlobalPosition, float)>();

	private static readonly Dictionary<Airbase, (GlobalPosition gpos, float yaw)> airbaseCache = new Dictionary<Airbase, (GlobalPosition, float)>();

	public static bool Usable(Hangar hg)
	{
		if ((Object)(object)hg != (Object)null)
		{
			Vector3 pos;
			float yaw;
			if (!(hg.attachedUnit is Ship))
			{
				return FindWater(hg, out pos, out yaw);
			}
			return true;
		}
		return false;
	}

	private static Transform ST(Hangar h)
	{
		return R.Get<Transform>(h, "spawnTransform");
	}

	private static bool Deep(Vector3 p, float minDepth)
	{
		float bed = WaterNav.SampleSeabedY(p);
		return !float.IsNegativeInfinity(bed) && bed <= Datum.LocalSeaY - minDepth;
	}

	public static bool FindWater(Hangar hg, out Vector3 pos, out float yaw)
	{
		pos = Vector3.zero;
		yaw = 0f;
		if ((Object)(object)hg == (Object)null || (Object)(object)ST(hg) == (Object)null)
		{
			return false;
		}
		if (cache.TryGetValue(hg, out (GlobalPosition, float) value))
		{
			pos = value.Item1.ToLocalPosition();
			pos.y = Datum.LocalSeaY;
			yaw = value.Item2;
			return true;
		}
		if (failed.TryGetValue(hg, out var value2) && Time.realtimeSinceStartup < value2)
		{
			return false;
		}
		Vector3 position = ST(hg).position;
		if (FindWaterNear(position, out pos, out yaw))
		{
			cache[hg] = (pos.ToGlobalPosition(), yaw);
			return true;
		}
		failed[hg] = Time.realtimeSinceStartup + 20f;
		return false;
	}

	public static bool FindWaterForAirbase(Airbase ab, out Vector3 pos, out float yaw)
	{
		pos = Vector3.zero;
		yaw = 0f;
		if ((Object)(object)ab == (Object)null)
		{
			return false;
		}
		if (airbaseCache.TryGetValue(ab, out (GlobalPosition, float) cached))
		{
			pos = cached.Item1.ToLocalPosition();
			pos.y = Datum.LocalSeaY;
			yaw = cached.Item2;
			return true;
		}
		try
		{
			if (ab.hangars != null)
			{
				for (int i = 0; i < ab.hangars.Count; i++)
				{
					Hangar hg = ab.hangars[i];
					if (hg != null && FindWater(hg, out pos, out yaw))
					{
						airbaseCache[ab] = (pos.ToGlobalPosition(), yaw);
						return true;
					}
				}
			}
			Hangar[] childHangars = ab.GetComponentsInChildren<Hangar>(true);
			for (int i = 0; i < childHangars.Length; i++)
			{
				Hangar hg = childHangars[i];
				if (hg != null && FindWater(hg, out pos, out yaw))
				{
					airbaseCache[ab] = (pos.ToGlobalPosition(), yaw);
					return true;
				}
			}
		}
		catch
		{
		}
		Vector3 origin = ab.aircraftSelectionTransform ? ab.aircraftSelectionTransform.position : ab.transform.position;
		if (FindWaterNear(origin, out pos, out yaw))
		{
			airbaseCache[ab] = (pos.ToGlobalPosition(), yaw);
			return true;
		}
		return false;
	}

	public static bool FindWaterNear(Vector3 origin, out Vector3 pos, out float yaw)
	{
		pos = Vector3.zero;
		yaw = 0f;
		for (float num = 500f; num <= 9000f; num += 500f)
		{
			for (int i = 0; i < 24; i++)
			{
				float num2 = (float)i * 15f;
				Vector3 val = Quaternion.Euler(0f, num2, 0f) * Vector3.forward;
				Vector3 val2 = origin + val * num;
				if (Deep(val2, 35f) && Deep(val2 + val * 85f, 35f) && Deep(val2 - val * 85f, 30f) && Deep(val2 + val * 150f, 35f) && Deep(val2 - val * 100f, 30f) && Deep(val2 + val * 400f, 35f))
				{
					pos = new Vector3(val2.x, Datum.LocalSeaY, val2.z);
					yaw = num2;
					return true;
				}
			}
		}
		return false;
	}

	public static bool Do(Hangar hg, Player player, AircraftDefinition def, Loadout loadout, float fuel, LiveryKey livery)
	{
		Transform val = ST(hg);
		Vector3 pos;
		float yaw;
		if (hg.attachedUnit is Ship || hg.attachedUnit is Aircraft)
		{
			Vector3 val2 = Vector3.ProjectOnPlane(-val.forward, Vector3.up);
			Vector3 normalized = val2.normalized;
			pos = val.position + normalized * 600f;
			pos.y = Datum.LocalSeaY;
			Quaternion val3 = Quaternion.LookRotation(-normalized);
			yaw = val3.eulerAngles.y;
		}
		else if (!FindWater(hg, out pos, out yaw))
		{
			Plugin.Warn("no deep water near " + ((Object)hg).name);
			return false;
		}
		SubController component = ((UnitDefinition)def).unitPrefab.GetComponent<SubController>();
		pos.y = Datum.LocalSeaY + 1.2f - (((Object)(object)component != (Object)null) ? component.deckY : 5.6f);
		Quaternion val4 = Quaternion.Euler(0f, yaw, 0f);
		Spawner i = NetworkSceneSingleton<Spawner>.i;
		GameObject unitPrefab = ((UnitDefinition)def).unitPrefab;
		GlobalPosition val5 = GlobalPositionExtensions.ToGlobalPosition(pos);
		Vector3 zero = Vector3.zero;
		Unit attachedUnit = hg.attachedUnit;
		Aircraft val6 = i.SpawnAircraft(player, unitPrefab, loadout, fuel, livery, val5, val4, zero, hg, (attachedUnit != null) ? attachedUnit.NetworkHQ : null, (string)null, 1f, 0.5f);
		if ((Object)(object)val6 == (Object)null)
		{
			return false;
		}
		if (loadout == null)
		{
			try
			{
				val6.Networkloadout = val6.weaponManager.SelectAIAircraftWeapons(hg.parentAirbase);
			}
			catch
			{
			}
		}
		R.Set(hg, "spawnedObject", ((Component)val6).gameObject);
		Plugin.Log.LogInfo((object)$"Leviathan spawned on the water at {pos} yaw {yaw:F0}");
		return true;
	}
}
