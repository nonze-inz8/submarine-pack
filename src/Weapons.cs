using System;
using System.Collections.Generic;
using System.Linq;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public static partial class Weapons
{
	public static readonly Dictionary<string, WeaponInfo> Infos = new Dictionary<string, WeaponInfo>();

	public const float SiloPitch = 4.0776f;

	private static Encyclopedia enc;

	private static Transform holder;

	private static Dictionary<string, WeaponInfo> allInfos;

	private static GameObject railDonor;

	public static WeaponInfo FindInfo(string name)
	{
		if (allInfos == null)
		{
			allInfos = new Dictionary<string, WeaponInfo>();
			WeaponInfo[] array = Resources.FindObjectsOfTypeAll<WeaponInfo>();
			foreach (WeaponInfo val in array)
			{
				if ((Object)(object)val != (Object)null && !allInfos.ContainsKey(((Object)val).name))
				{
					allInfos[((Object)val).name] = val;
				}
			}
		}
		allInfos.TryGetValue(name, out var value);
		if ((Object)(object)value == (Object)null)
		{
			Plugin.Warn("weapon info not found: " + name);
		}
		return value;
	}

	private static WeaponMount DonorMount(string key)
	{
		if (Encyclopedia.WeaponLookup != null && Encyclopedia.WeaponLookup.TryGetValue(key, out var value))
		{
			return value;
		}
		return Resources.FindObjectsOfTypeAll<WeaponMount>().FirstOrDefault((WeaponMount w) => (Object)(object)w != (Object)null && (w.jsonKey == key || ((Object)w).name == key || ((Object)(object)w.prefab != (Object)null && ((Object)w.prefab).name == key)));
	}

	public static void Register(UnitDefinition d)
	{
		if (Encyclopedia.Lookup == null)
		{
			Encyclopedia.Lookup = new Dictionary<string, UnitDefinition>();
		}
		Encyclopedia.Lookup[d.jsonKey] = d;
		if (enc.IndexLookup == null)
		{
			enc.IndexLookup = new List<INetworkDefinition>();
		}
		((INetworkDefinition)d).LookupIndex = enc.IndexLookup.Count;
		enc.IndexLookup.Add((INetworkDefinition)(object)d);
	}

	private static void Register(WeaponMount m)
	{
		if (enc.weaponMounts == null)
		{
			enc.weaponMounts = new List<WeaponMount>();
		}
		enc.weaponMounts.Add(m);
		if (Encyclopedia.WeaponLookup == null)
		{
			Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
		}
		Encyclopedia.WeaponLookup[m.jsonKey] = m;
		if (enc.IndexLookup == null)
		{
			enc.IndexLookup = new List<INetworkDefinition>();
		}
		((INetworkDefinition)m).LookupIndex = enc.IndexLookup.Count;
		enc.IndexLookup.Add((INetworkDefinition)(object)m);
	}

	private static void HideRenderers(GameObject go)
	{
		Renderer[] componentsInChildren = go.GetComponentsInChildren<Renderer>(true);
		foreach (Renderer val in componentsInChildren)
		{
			if (val is MeshRenderer || val is SkinnedMeshRenderer)
			{
				val.enabled = false;
			}
		}
		LODGroup[] componentsInChildren2 = go.GetComponentsInChildren<LODGroup>(true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			Object.DestroyImmediate((Object)(object)componentsInChildren2[i]);
		}
	}

	private static GameObject RailDonor()
	{
		if ((Object)(object)railDonor != (Object)null)
		{
			return railDonor;
		}
		WeaponMount val = DonorMount("Rocket2_4Pod");
		object obj;
		if (val == null)
		{
			obj = null;
		}
		else
		{
			GameObject prefab = val.prefab;
			obj = ((prefab != null) ? prefab.GetComponentInChildren<MountedMissile>(true) : null);
		}
		MountedMissile val2 = (MountedMissile)obj;
		if ((Object)(object)val2 == (Object)null)
		{
			WeaponMount val3 = DonorMount("AAM2_single");
			object obj2;
			if (val3 == null)
			{
				obj2 = null;
			}
			else
			{
				GameObject prefab2 = val3.prefab;
				obj2 = ((prefab2 != null) ? prefab2.GetComponentInChildren<MountedMissile>(true) : null);
			}
			val2 = (MountedMissile)obj2;
		}
		if ((Object)(object)val2 == (Object)null)
		{
			throw new Exception("no MountedMissile donor");
		}
		railDonor = ((Component)val2).gameObject;
		return railDonor;
	}

	private static MountedMissile Round(Transform parent, string name, WeaponInfo info, Vector3 pos, Quaternion rot)
	{
		GameObject val = Object.Instantiate<GameObject>(RailDonor(), parent, false);
		((Object)val).name = name;
		val.transform.localPosition = pos;
		val.transform.localRotation = rot;
		val.transform.localScale = Vector3.one;
		HideRenderers(val);
		Collider[] componentsInChildren = val.GetComponentsInChildren<Collider>(true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			Object.DestroyImmediate((Object)(object)componentsInChildren[i]);
		}
		MountedMissile component = val.GetComponent<MountedMissile>();
		((Weapon)component).info = info;
		return component;
	}

	private static WeaponMount NewMount(string key, string mountName, GameObject prefab, WeaponInfo info, int ammo, float emptyMass, float cost)
	{
		WeaponMount val = ScriptableObject.CreateInstance<WeaponMount>();
		((Object)val).name = key;
		val.jsonKey = key;
		val.prefab = prefab;
		val.info = info;
		val.mountName = "[LEVIATHAN] " + mountName;
		val.ammo = ammo;val.sortWeapons=false;val.description=mountName;
		val.turret = false;
		val.GearSafety = false;
		val.GroundSafety = false;
		val.emptyMass = emptyMass;
		val.mass = emptyMass + (((Object)(object)info != (Object)null) ? (info.massPerRound * (float)ammo) : 0f);
		val.drag = 0f;
		val.emptyDrag = 0f;
		val.RCS = 0f;
		val.emptyRCS = 0f;
		val.emptyCost = cost;
		val.colorable = false;
		val.dontAutomaticallyAddToEncyclopedia = true;
		Register(val);
		Plugin.Log.LogInfo((object)$"mount {key}: '{mountName}' ammo {ammo}");
		return val;
	}

}
