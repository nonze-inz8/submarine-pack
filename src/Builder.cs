using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public static class Builder
{
	

	

	public static GameObject Template;

	public static AircraftDefinition Def;

	public static AircraftDefinition Donor;

	private static readonly HashSet<string> Kill = new HashSet<string>
	{
		"Downwash", "ConstantSpeedProp", "Transmission", "TurbineEngine", "PropStrikeDetector", "LandingGear", "VaporEffect", "GearDoor", "GearPart", "FlareEjector", "PropBlade",
		"ControlSurface"
	};


 public static readonly List<AircraftDefinition> Definitions=new List<AircraftDefinition>();
 public static void Build(Encyclopedia enc){
  Weapons.Prepare(enc);
  try{AswWeapons.RegisterAll(enc);}catch(Exception ex){Plugin.Log.LogError("ASW registration: "+ex);}
  for(int ix=0;ix<Fleet.All.Length;ix++){
   try{BuildType(enc,ix);}catch(Exception ex){Plugin.Log.LogError(Fleet.Get(ix).id+" registration: "+ex);}
   finally{Plugin.pack=null;}
  }
  Plugin.Log.LogInfo("Fleet registered: "+Definitions.Count+"/5");
 }
 static Fleet profile;
 static void BuildType(Encyclopedia enc,int ix){
 profile=Fleet.Get(ix);
 		if ((Object)(object)enc == (Object)null)
		{
			enc = Encyclopedia.i;
		}
		if ((Object)(object)enc == (Object)null || enc.aircraft == null)
		{
			throw new Exception("Encyclopedia not ready");
		}
		if (enc.aircraft.Any((AircraftDefinition d) => (Object)(object)d != (Object)null && ((UnitDefinition)d).jsonKey == profile.key))
		{
			return;
		}
		Donor = enc.aircraft.FirstOrDefault((AircraftDefinition d) => (Object)(object)d != (Object)null && ((UnitDefinition)d).jsonKey == "COIN");
		if ((Object)(object)Donor == (Object)null || (Object)(object)((UnitDefinition)Donor).unitPrefab == (Object)null)
		{
			throw new Exception("CI-22 (COIN) donor not found");
		}

 Plugin.pack=Fleet.Read(profile.id);
 		Pack pack = Plugin.pack;
		GameObject val = new GameObject("Leviathan_TemplateHolder");
		val.SetActive(false);
		Object.DontDestroyOnLoad((Object)(object)val);
		((Object)val).hideFlags = (HideFlags)61;
		GameObject val2 = Object.Instantiate<GameObject>(((UnitDefinition)Donor).unitPrefab, val.transform);
		((Object)val2).name = profile.key;
		val2.transform.localPosition = Vector3.zero;
		val2.transform.localRotation = Quaternion.identity;
		val2.transform.localScale = Vector3.one;
		Template = val2;
		Aircraft component = val2.GetComponent<Aircraft>();
		Transform transform = val2.transform;
		Strip(val2, component);
		Rigidbody component2 = val2.GetComponent<Rigidbody>();
		if ((Object)(object)component2 != (Object)null)
		{
			component2.mass = profile.mass;
			component2.useGravity = false;
			component2.drag = 0f;
			component2.angularDrag = 0.3f;
			component2.interpolation = (RigidbodyInterpolation)1;
		}
		Transform transform2 = new GameObject("akula_model")
		{
			layer = val2.layer
		}.transform;
		transform2.SetParent(transform, false);
		Transform[] array = pack.Build("akula", transform2, val2.layer);
		SubController subController = val2.AddComponent<SubController>();
		subController.damage = val2.AddComponent<SubDamage>();
		subController.defense = val2.AddComponent<SubDefense>();
		subController.acoustics = val2.AddComponent<SubAcoustics>();
		SetupAnimated(array, subController, transform);

 subController.fleetIndex=ix;
 subController.room=Pack.Find(array,"ControlRoom")?.gameObject;
 subController.frame=Pack.Find(array,"Frame")?.gameObject;
 if(subController.frame)subController.frame.SetActive(false);
 if(subController.room){
   var rr=subController.room.GetComponent<MeshRenderer>();
   var mm=rr.sharedMaterials;
   for(int j=0;j<mm.Length;j++){
    var original=mm[j];var mat=mm[j]=Object.Instantiate(original);mat.name=original.name;mat.EnableKeyword("_EMISSION");
    var tint=mat.GetColor("_BaseColor");var old=mat.GetColor("_EmissionColor");
    mat.SetColor("_EmissionColor",old+tint*.38f);
   }
   rr.sharedMaterials=mm;rr.shadowCastingMode=ShadowCastingMode.Off;
   subController.room.SetActive(false);
  }
  subController.torpReserve=profile.cells==0?0:SubController.MaxTorpReserve;
 		Pack.Group obj = pack.groups["akula"];
		Plugin.Log.LogInfo((object)$"model: {obj.nodes.Count} nodes, {pack.meshes.Count} meshes, {pack.mats.Count} materials");
		SetupColliders(val2, subController);
		UnitPart rootPart = SetupParts(val2);component.cockpit=rootPart;
		SetupCrew(val2, component, array, subController);
		SetupSensors(val2, component, array);
		ShipSounds(enc);
		int num2 = SetupWeapons(component, array, rootPart, subController, transform2);
		FuelTank[] componentsInChildren = val2.GetComponentsInChildren<FuelTank>(true);
		FuelTank[] array3 = componentsInChildren;
		for (int num = 0; num < array3.Length; num++)
		{
			R.Set(array3[num], "fuelCapacity", 5000f / (float)Math.Max(1, componentsInChildren.Length));
		}
		AircraftParameters val5 = Object.Instantiate<AircraftParameters>(Donor.aircraftParameters);
		((Object)val5).name = profile.key+"_parameters";
		val5.aircraftName = profile.title;
		val5.rankRequired = 0;
		val5.maxSpeed = profile.submerged;
		val5.takeoffSpeed = 1f;
		val5.takeoffDistance = 1f;
		val5.verticalLanding = false;
		val5.groundTurningRadius = 400f;
		val5.DefaultFuelLevel = 1f;
		val5.HUDExtras = null;

 var hps=component.weaponManager.hardpointSets;
 StandardLoadout Preset(string name,int mode){
  var x=new Loadout();
  foreach(var hp in hps){
   var opts=hp.weaponOptions;
   WeaponMount pick=null;
   if(mode==0 && opts.Count>0)pick=opts.FirstOrDefault(o=>o&&o.info&&!o.info.nuclear)??opts[0];
   else if(mode==1 && opts.Count>0)pick=opts[0];
   x.mounts.Add(mode<0 || !pick?Loadout.Mount.Empty:new Loadout.Mount(pick));
  }
  x.DebugCopyRuntimeToInspector();
  return new StandardLoadout{Name=name,FuelRatio=1,loadout=x};
 }
 val5.StandardLoadouts=new[]{Preset("Conventional patrol",0),Preset("Strategic nuclear",1),Preset("Empty bays",-1)};
 val5.DefaultPlayerLoadout=val5.StandardLoadouts[0].loadout.Clone();
 		AircraftDefinition val8 = Object.Instantiate<AircraftDefinition>(Donor);
		((Object)val8).name = profile.key;
		((UnitDefinition)val8).jsonKey = profile.key;
		((UnitDefinition)val8).WorkshopTag = profile.title;
		((UnitDefinition)val8).unitName = profile.title;
		((UnitDefinition)val8).code = profile.code;

 val8.description=profile.title+"   /   "+profile.cells+" VLS  •  "+profile.tubes+" tubes.   G surface/dive   Q / E depth   A / D steer.";
 val8.length=profile.length;val8.width=profile.beam;val8.height=profile.beam+8;
 val8.value=740+profile.cells*4;val8.radarSize=profile.rcs;
 		((UnitDefinition)val8).spawnOffset = Vector3.zero;
		try
		{
			SetSub(val8, "typeIdentity", "surface", 1f);
			SetSub(val8, "typeIdentity", "air", 0f);
		}
		catch
		{
		}
		((UnitDefinition)val8).unitPrefab = val2;
		val8.aircraftParameters = val5;
		val8.aircraftInfo = new AircraftInfo
		{
			emptyWeight = profile.mass,
			maxSpeed = profile.submerged*3.6f,
			stallSpeed = 0f,
			maneuverability = 0.05f,
			maxWeight = profile.mass*1.15f
		};
		CopyShipIcons(enc, val8);
		Sprite val9 = Plugin.ResSprite("u_sub");
		if ((Object)(object)val9 != (Object)null)
		{
			((UnitDefinition)val8).friendlyIcon = val9;
			((UnitDefinition)val8).hostileIcon = val9;
		}
		Sprite val10 = Plugin.ResSprite("u_map");
		if ((Object)(object)val10 != (Object)null)
		{
			((UnitDefinition)val8).mapIcon = val10;
		}
		((Unit)component).definition = (UnitDefinition)(object)val8;
		NetworkIdentity component3 = val2.GetComponent<NetworkIdentity>();
		component3.PrefabHash = Fnv.Hash("Leviathan/"+profile.key, Plugin.Hashes);
		enc.aircraft.Add(val8);
		try
		{
			((UnitDefinition)val8).CacheMass();
		}
		catch (Exception ex4)
		{
			Plugin.Warn("CacheMass " + ex4.Message);
		}
		Register(enc, (UnitDefinition)(object)val8);
		try
		{
			AccessTools.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache").SetValue(enc, null);
		}
		catch
		{
		}
		try
		{
			enc.SortByValue();
		}
		catch
		{
		}
		Def = val8;
		Plugin.Log.LogInfo((object)$"Leviathan registered: {num2} silo weapon options, hash {component3.PrefabHash}");

 Definitions.Add(val8);
 }
 	private static void Register(Encyclopedia enc, UnitDefinition d)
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

	private static void CopyShipIcons(Encyclopedia enc, AircraftDefinition def)
	{
		try
		{
			UnitDefinition val = null;
			FieldInfo[] fields = typeof(Encyclopedia).GetFields();
			foreach (FieldInfo fieldInfo in fields)
			{
				if (!(fieldInfo.GetValue(enc) is IEnumerable enumerable) || fieldInfo.FieldType == typeof(string))
				{
					continue;
				}
				foreach (object item in enumerable)
				{
					UnitDefinition val2 = (UnitDefinition)((item is UnitDefinition) ? item : null);
					if (val2 != null && (Object)(object)val2.friendlyIcon != (Object)null && (Object)(object)val2.unitPrefab != (Object)null && (Object)(object)val2.unitPrefab.GetComponent<Ship>() != (Object)null)
					{
						val = val2;
						break;
					}
				}
				if ((Object)(object)val != (Object)null)
				{
					break;
				}
			}
			if (!((Object)(object)val == (Object)null))
			{
				((UnitDefinition)def).friendlyIcon = val.friendlyIcon;
				((UnitDefinition)def).hostileIcon = val.hostileIcon;
				((UnitDefinition)def).mapIcon = val.mapIcon;
				((UnitDefinition)def).iconSize = val.iconSize;
				((UnitDefinition)def).mapIconSize = val.mapIconSize;
				Plugin.Log.LogInfo((object)("icons from " + val.jsonKey));
			}
		}
		catch (Exception ex)
		{
			Plugin.Warn("icons " + ex.Message);
		}
	}

	private static void Strip(GameObject tpl, Aircraft ac)
	{
		for (int i = 0; i < 3; i++)
		{
			Component[] componentsInChildren = tpl.GetComponentsInChildren<Component>(true);
			foreach (Component val in componentsInChildren)
			{
				if (!((Object)(object)val == (Object)null) && (Kill.Contains(((object)val).GetType().Name) || val is Collider || val is LODGroup))
				{
					try
					{
						Object.DestroyImmediate((Object)(object)val);
					}
					catch
					{
					}
				}
			}
		}
		Renderer[] componentsInChildren2 = tpl.GetComponentsInChildren<Renderer>(true);
		foreach (Renderer val2 in componentsInChildren2)
		{
			if (val2 is MeshRenderer || val2 is SkinnedMeshRenderer)
			{
				val2.enabled = false;
			}
		}
		R.Set(ac, "cockpitRenderers", new Renderer[0]);
		R.Set(ac, "exteriorRenderers", new Renderer[0]);
		foreach (Transform item in tpl.transform)
		{
			Transform val3 = item;
			if (!((Object)val3).name.StartsWith("cockpit") && !((Object)val3).name.StartsWith("akula") && !((Object)(object)((Component)val3).GetComponentInChildren<Pilot>(true) != (Object)null) && !((Object)(object)((Component)val3).GetComponentInChildren<TargetCam>(true) != (Object)null))
			{
				val3.localScale = Vector3.one * 0.01f;
			}
		}
		Light[] componentsInChildren3 = tpl.GetComponentsInChildren<Light>(true);
		foreach (Light obj2 in componentsInChildren3)
		{
			obj2.range = Mathf.Min(obj2.range, 0.5f);
		}
		AudioSource[] componentsInChildren4 = tpl.GetComponentsInChildren<AudioSource>(true);
		for (int j = 0; j < componentsInChildren4.Length; j++)
		{
			componentsInChildren4[j].volume = 0f;
		}
		PowerSupply component = tpl.GetComponent<PowerSupply>();
		if ((Object)(object)component != (Object)null)
		{
			R.Set(component, "powerSources", new GameObject[1] { tpl });
		}
	}

	private static Quaternion Q(string s)
	{
		string[] array = s.Split(',', StringSplitOptions.None);
		return new Quaternion(float.Parse(array[0], CultureInfo.InvariantCulture), float.Parse(array[1], CultureInfo.InvariantCulture), float.Parse(array[2], CultureInfo.InvariantCulture), float.Parse(array[3], CultureInfo.InvariantCulture));
	}

	private static Vector3 V(string s)
	{
		string[] array = s.Split(',', StringSplitOptions.None);
		return new Vector3(float.Parse(array[0], CultureInfo.InvariantCulture), float.Parse(array[1], CultureInfo.InvariantCulture), float.Parse(array[2], CultureInfo.InvariantCulture));
	}

	private static void SetupAnimated(Transform[] vis, SubController sub, Transform root)
	{
		Pack.Group obj = Plugin.pack.groups["akula"];
		List<Transform> list = new List<Transform>();
		List<Quaternion> list2 = new List<Quaternion>();
		List<Quaternion> list3 = new List<Quaternion>();
		List<Transform> tDoors = new List<Transform>();
		List<Quaternion> tBase = new List<Quaternion>();
		List<Quaternion> tOpen = new List<Quaternion>();
		List<Transform> list4 = new List<Transform>();
		List<Vector3> list5 = new List<Vector3>();
		List<Vector3> list6 = new List<Vector3>();
		for (int i = 0; i < obj.nodes.Count; i++)
		{
			Pack.Node node = obj.nodes[i];
			Transform val = vis[i];
			string value2;
			if (node.name.StartsWith("SiloDoor_") && node.name.EndsWith("_hinge") && node.props.TryGetValue("oq", out var value))
			{
				list.Add(val);
				list2.Add(val.localRotation);
				list3.Add(val.localRotation * Q(value));
			}
			else if (node.name.StartsWith("TorpDoor_") && node.name.EndsWith("_hinge") && node.props.TryGetValue("oq", out var tVal))
			{
				tDoors.Add(val);
				tBase.Add(val.localRotation);
				tOpen.Add(val.localRotation * Q(tVal));
			}
			else if (node.name.StartsWith("Mast_") && node.props.TryGetValue("op", out value2))
			{
				list4.Add(val);
				list5.Add(val.localPosition);
				list6.Add(val.localPosition + V(value2));
			}
		}
		sub.doors = list.ToArray();
		sub.doorBase = list2.ToArray();
		sub.doorOpen = list3.ToArray();
		sub.torpDoors = tDoors.ToArray();
		sub.torpDoorBase = tBase.ToArray();
		sub.torpDoorOpen = tOpen.ToArray();
		sub.masts = list4.ToArray();
		sub.mastBase = list5.ToArray();
		sub.mastUp = list6.ToArray();

 sub.screws=vis.Where(t=>t.name.StartsWith("Screw_")).ToArray();
 sub.screwBase=sub.screws.Select(t=>t.localRotation).ToArray();
 sub.rudders=vis.Where(t=>t.name.StartsWith("Rudder")).ToArray();
 sub.rudderBase=sub.rudders.Select(t=>t.localRotation).ToArray();
 sub.planes=vis.Where(t=>t.name.Contains("Plane")).ToArray();
 sub.planeBase=sub.planes.Select(t=>t.localRotation).ToArray();
 sub.adcPorts=vis.Where(t=>t.name.StartsWith("pt_adc_")).OrderBy(t=>t.name).ToArray();
 sub.attPorts=vis.Where(t=>t.name.StartsWith("pt_att_")).OrderBy(t=>t.name).ToArray();
 		sub.crewExit = Pack.Find(vis, "pt_crew_exit");
		Transform val2 = Pack.Find(vis, "Hull");
		if ((Object)(object)val2 != (Object)null)
		{
			Bounds val3 = Pack.LocalBounds(val2, root);
			sub.deckY = 5.57f;
			sub.keelY = val3.min.y;
			sub.bowZ = val3.max.z;
			sub.sternZ = val3.min.z;
			Plugin.Log.LogInfo((object)$"hull bounds {val3.min} .. {val3.max}");
		}
		Plugin.Log.LogInfo((object)$"animated: {list.Count} silo doors, {tDoors.Count} torp doors, {list4.Count} masts, {sub.screws.Length} screws");

 sub.deckY=profile.deck;sub.sailTopY=sub.crewExit?root.InverseTransformPoint(sub.crewExit.position).y:14;
 }
 	private static void Box(GameObject go, Vector3 c, Vector3 s)
	{
		BoxCollider val = go.AddComponent<BoxCollider>();
		val.center = c;
		val.size = s;
	}


 private static void SetupColliders(GameObject tpl,SubController sub){
  float w=profile.beam,L=sub.bowZ-sub.sternZ;
  float a=Mathf.Min(w*.435f,6.5f);
  for(int i=0;i<9;i++){
   float size=i==0?.4f:i==1?.7f:i==8?.68f:i==7?.94f:1;
   Box(tpl,new Vector3(0,0,sub.sternZ+(i+.5f)*L/9),new Vector3(w*.94f*size,2*a*size,L/9));
  }
  Vector3 p=sub.crewExit?tpl.transform.InverseTransformPoint(sub.crewExit.position):Vector3.up*14;
  Box(tpl,new Vector3(0,(profile.deck+p.y)*.5f,p.z),new Vector3(w*.29f,Mathf.Max(3,p.y-profile.deck),L*.094f));
 }
 	private static UnitPart SetupParts(GameObject tpl)
	{
		UnitPart root = tpl.GetComponent<UnitPart>();
		HashSet<UnitPart> hashSet = new HashSet<UnitPart>(from p in tpl.GetComponentsInChildren<UnitPart>(true)
			where (Object)(object)p != (Object)null && (Object)(object)p != (Object)(object)root
			select p);
		MonoBehaviour[] componentsInChildren = tpl.GetComponentsInChildren<MonoBehaviour>(true);
		foreach (MonoBehaviour val in componentsInChildren)
		{
			if ((Object)(object)val == (Object)null)
			{
				continue;
			}
			UnitPart val2 = (UnitPart)(object)((val is UnitPart) ? val : null);
			if (val2 == null || !hashSet.Contains(val2))
			{
				try
				{
					Remap(val, hashSet, root, 0);
				}
				catch (Exception ex)
				{
					Plugin.Warn("remap " + ((object)val).GetType().Name + ": " + ex.Message);
				}
			}
		}
		foreach (UnitPart item in hashSet)
		{
			try
			{
				Object.DestroyImmediate((Object)(object)item);
			}
			catch
			{
			}
		}
		tpl.GetComponent<Unit>().partLookup = new List<UnitPart> { root };
		root.id=new DamageableIndex(0);
		FieldInfo fieldInfo = R.F(((object)root).GetType(), "joints");
		if (fieldInfo != null)
		{
			try
			{
				fieldInfo.SetValue(root, fieldInfo.FieldType.IsArray ? Array.CreateInstance(fieldInfo.FieldType.GetElementType(), 0) : Activator.CreateInstance(fieldInfo.FieldType));
			}
			catch
			{
			}
		}
		Aircraft component = tpl.GetComponent<Aircraft>();
		FieldInfo fieldInfo2 = R.F(typeof(Aircraft), "controlSurfaces");
		if (fieldInfo2 != null)
		{
			try
			{
				fieldInfo2.SetValue(component, fieldInfo2.FieldType.IsArray ? Array.CreateInstance(fieldInfo2.FieldType.GetElementType(), 0) : Activator.CreateInstance(fieldInfo2.FieldType));
			}
			catch
			{
			}
		}
		root.mass = profile.mass;
		root.hitPoints = 5000f+profile.beam*120;
		R.Set(root, "criticalPart", true);
		R.Set(root, "structuralThreshold", 0f);
		R.Set(root, "integrityThreshold", -1000000f);
		SetSub(root, "impactDamage", "threshold", 150f);
		SetSub(root, "impactDamage", "multiplier", 0f);
		SetSub(root, "armorProperties", "pierceArmor", 400f);
		SetSub(root, "armorProperties", "blastArmor", 450f);
		SetSub(root, "armorProperties", "fireArmor", 300f);
		SetSub(root, "armorProperties", "pierceTolerance", 20f);
		SetSub(root, "armorProperties", "blastTolerance", 10f);
		SetSub(root, "armorProperties", "overpressureLimit", 60f);
		UnitPart val3 = root;
		AeroPart val4 = (AeroPart)(object)((val3 is AeroPart) ? val3 : null);
		if (val4 != null)
		{
			R.Set(val4, "wingArea", 0f);
			val4.dragArea = 0f;
			R.Set(val4, "streamlining", 0f);
		}
		return root;
	}

	private static void SetupCrew(GameObject tpl, Aircraft ac, Transform[] vis, SubController sub)
	{
		Transform transform = tpl.transform;
		Transform val = Pack.Find(vis, "CAM_pilot");
		Transform val2 = Pack.Find(vis, "CAM_copilot");
		Transform transform2 = new GameObject("akula_view")
		{
			layer = tpl.layer
		}.transform;
		transform2.SetParent(transform, false);
		transform2.position = (((Object)(object)val != (Object)null) ? val.position : transform.TransformPoint(new Vector3(0.6f, -1.8f, -6.2f)));
		transform2.rotation = transform.rotation;
		sub.viewPoint = transform2;
		((Unit)ac).cockpitViewPoint = transform2;
		Pilot[] componentsInChildren = tpl.GetComponentsInChildren<Pilot>(true);
		Transform[] array = new Transform[2] { val, val2 };
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			Transform val3 = ((i < array.Length) ? array[i] : null);
			if ((Object)(object)val3 == (Object)null)
			{
				val3 = val;
			}
			if (!((Object)(object)val3 == (Object)null))
			{
				((Component)componentsInChildren[i]).transform.position = val3.position + transform.TransformDirection(new Vector3(0f, -0.8f, -0.1f));
				((Component)componentsInChildren[i]).transform.rotation = transform.rotation;
			}
		}
	}

	private static void SetupSensors(GameObject tpl, Aircraft ac, Transform[] vis)
	{
		
  var sc=tpl.GetComponent<SubController>();
  var eye=new GameObject("LV_MastHead").transform;eye.SetParent(tpl.transform,false);
  eye.localPosition=sc.crewExit?tpl.transform.InverseTransformPoint(sc.crewExit.position)+Vector3.up*2:new Vector3(0,sc.sailTopY+1,0);
  if(ac.targetCam){ac.targetCam.transform.position=eye.position;ac.targetCam.transform.rotation=tpl.transform.rotation;}
  var radar=tpl.GetComponentInChildren<Radar>(true);
  if(!radar)radar=eye.gameObject.AddComponent<Radar>();
  radar.SetAttachedUnit(ac);
  radar.RadarParameters=new RadarParams(profile.id=="Columbia"?33000:profile.id=="Borei"?30000:profile.id=="Akula"?22500:profile.id=="Ohio"?25000:27000,8,1,.8f,.006f);
  R.Set(radar,"radarCone",0f);R.Set(radar,"jamTolerance",1f);
  R.Set(radar,"checkInterval",1.6f);R.Set(radar,"alertCheckInterval",.85f);
  R.Set(radar,"rotators",Array.CreateInstance(R.F(typeof(TargetDetector),"rotators").FieldType.GetElementType(),0));
  foreach(var detector in tpl.GetComponentsInChildren<TargetDetector>(true)){
   R.Set(detector,"scanner",eye);R.Set(detector,"visualRange",detector==radar?0f:14000f);
  }
  sc.head=eye;sc.sensors=tpl.GetComponentsInChildren<TargetDetector>(true);
 }
 private static int SetupWeapons(Aircraft ac, Transform[] vis, UnitPart rootPart, SubController sub, Transform model)
	{
		WeaponManager weaponManager = ac.weaponManager;
		if ((Object)(object)weaponManager == (Object)null)
		{
			Plugin.Warn("no WeaponManager on donor");
			return 0;
		}
		Type pylonT = AccessTools.Inner(typeof(Hardpoint), "HardpointPylon");
		List<HardpointSet> list = new List<HardpointSet>();

 for(int bay=0;bay<profile.blocks+2;bay++){
  bool tube=bay>=profile.blocks; int b=tube?bay-profile.blocks:bay;
  int count=tube?profile.tubes/2:profile.cells/profile.blocks;
  var ids=new List<int>();
  for(int j=0;j<count;j++){
    int n=b*count+j;
    if(!tube && profile.id=="Akula")n=(n/2)+15*(n%2);
    ids.Add(n);
  }
  var options=new List<WeaponMount>();
  foreach(string id in tube?profile.underwater:profile.options){
    if(!Weapons.Infos.ContainsKey(id))continue;
    options.Add(Weapons.Bank(profile,model,vis,id,tube,b,ids));
  }
  if(options.Count==0)throw new Exception("No compatible mounts in bank "+bay);
  list.Add(new HardpointSet{
   name=(tube?"Torpedo bank ":"VLS bank ")+(b+1)+"   /   "+count,
   weaponOptions=options,hardpoints=new List<Hardpoint>{HP("watch_"+bay,Vector3.zero)},
   precludingHardpointSets=new List<byte>(),SymmetryWithPrev=false});
 }
 weaponManager.hardpointSets=list.ToArray();
 return list.Count;
 		Hardpoint HP(string name, Vector3 localPosition)
		{
			Transform transform = new GameObject(name)
			{
				layer = ((Component)model).gameObject.layer
			}.transform;
			transform.SetParent(model, false);
			transform.localPosition = localPosition;
			transform.localRotation = Quaternion.identity;
			Hardpoint val3 = new Hardpoint
			{
				transform = transform,
				part = rootPart,
				bayDoors = new BayDoor[0],
				BuiltInWeapons = new Weapon[0],
				BuiltInTurrets = new Turret[0],
				doorOpenDuration = 0f
			};
			if (pylonT != null)
			{
				R.Set(val3, "pylonOptions", Array.CreateInstance(pylonT, 0));
			}
			return val3;
		}
	}

	private static void ShipSounds(Encyclopedia enc)
	{
		try
		{
			List<AudioClip> list = new List<AudioClip>();
			FieldInfo[] fields = typeof(Encyclopedia).GetFields();
			foreach (FieldInfo fieldInfo in fields)
			{
				if (!(fieldInfo.GetValue(enc) is IEnumerable enumerable) || fieldInfo.FieldType == typeof(string))
				{
					continue;
				}
				foreach (object item in enumerable)
				{
					UnitDefinition val = (UnitDefinition)((item is UnitDefinition) ? item : null);
					if (val == null || !((Object)(object)val.unitPrefab != (Object)null) || !((Object)(object)val.unitPrefab.GetComponent<Ship>() != (Object)null))
					{
						continue;
					}
					AudioSource[] componentsInChildren = val.unitPrefab.GetComponentsInChildren<AudioSource>(true);
					foreach (AudioSource val2 in componentsInChildren)
					{
						if ((Object)(object)val2.clip != (Object)null && !list.Contains(val2.clip))
						{
							list.Add(val2.clip);
						}
					}
				}
			}
			Plugin.Log.LogInfo((object)("ship clips: " + string.Join(", ", list.Select((AudioClip c) => ((Object)c).name))));
			Plugin.ShipWaterClip = list.FirstOrDefault((AudioClip c) =>
			{
				string text = ((Object)c).name.ToLowerInvariant();
				return text.Contains("water") || text.Contains("wave") || text.Contains("wake") || text.Contains("hull") || text.Contains("sea");
			});
			Plugin.ShipEngineClip = list.FirstOrDefault((AudioClip c) =>
			{
				string text = ((Object)c).name.ToLowerInvariant();
				return (text.Contains("engine") || text.Contains("turbine") || text.Contains("diesel") || text.Contains("ship")) && (Object)(object)c != (Object)(object)Plugin.ShipWaterClip;
			});
		}
		catch (Exception ex)
		{
			Plugin.Warn("ship sounds " + ex.Message);
		}
	}

	private static void SetSub(object o, string field, string sub, object v)
	{
		FieldInfo fieldInfo = R.F(o.GetType(), field);
		if (fieldInfo == null)
		{
			Plugin.Warn("no " + field);
			return;
		}
		object value = fieldInfo.GetValue(o);
		if (value != null)
		{
			FieldInfo fieldInfo2 = R.F(value.GetType(), sub);
			if (fieldInfo2 == null)
			{
				Plugin.Warn("no " + field + "." + sub);
				return;
			}
			fieldInfo2.SetValue(value, v);
			fieldInfo.SetValue(o, value);
		}
	}

	private static bool IsPartType(Type t)
	{
		return typeof(UnitPart).IsAssignableFrom(t);
	}

	private static void Remap(object o, HashSet<UnitPart> dead, UnitPart root, int depth)
	{
		if (o == null || depth > 3)
		{
			return;
		}
		Type type = o.GetType();
		while (type != null && type != typeof(MonoBehaviour) && type != typeof(object))
		{
			FieldInfo[] fields = type.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fieldInfo in fields)
			{
				Type fieldType = fieldInfo.FieldType;
				if (IsPartType(fieldType))
				{
					object value = fieldInfo.GetValue(o);
					UnitPart val = (UnitPart)((value is UnitPart) ? value : null);
					if ((Object)(object)val != (Object)null && dead.Contains(val))
					{
						fieldInfo.SetValue(o, fieldType.IsInstanceOfType(root) ? root : null);
					}
				}
				else if (fieldType.IsArray && IsPartType(fieldType.GetElementType()))
				{
					if (!(fieldInfo.GetValue(o) is Array array))
					{
						continue;
					}
					List<object> list = new List<object>();
					foreach (object item in array)
					{
						UnitPart val2 = (UnitPart)((item is UnitPart) ? item : null);
						if ((Object)(object)val2 != (Object)null && dead.Contains(val2))
						{
							if (fieldType.GetElementType().IsInstanceOfType(root) && !list.Contains(root))
							{
								list.Add(root);
							}
						}
						else if ((Object)(object)val2 != (Object)null && !list.Contains(val2))
						{
							list.Add(val2);
						}
					}
					Array array2 = Array.CreateInstance(fieldType.GetElementType(), list.Count);
					for (int j = 0; j < list.Count; j++)
					{
						array2.SetValue(list[j], j);
					}
					fieldInfo.SetValue(o, array2);
				}
				else if (fieldType.IsGenericType && fieldType.GetGenericTypeDefinition() == typeof(List<>) && IsPartType(fieldType.GetGenericArguments()[0]))
				{
					if (!(fieldInfo.GetValue(o) is IList list2))
					{
						continue;
					}
					for (int num = list2.Count - 1; num >= 0; num--)
					{
						object obj = list2[num];
						UnitPart val3 = (UnitPart)((obj is UnitPart) ? obj : null);
						if ((Object)(object)val3 == (Object)null || dead.Contains(val3))
						{
							list2.RemoveAt(num);
						}
					}
				}
				else
				{
					if (!fieldType.IsClass || !(fieldType != typeof(string)) || typeof(Object).IsAssignableFrom(fieldType) || typeof(Delegate).IsAssignableFrom(fieldType))
					{
						continue;
					}
					if (fieldType.IsArray)
					{
						Type elementType = fieldType.GetElementType();
						if (!elementType.IsClass || typeof(Object).IsAssignableFrom(elementType) || !(elementType != typeof(string)))
						{
							continue;
						}
						foreach (object item2 in (fieldInfo.GetValue(o) as Array) ?? new object[0])
						{
							Remap(item2, dead, root, depth + 1);
						}
					}
					else if (fieldType.IsGenericType && fieldType.GetGenericTypeDefinition() == typeof(List<>))
					{
						Type type2 = fieldType.GetGenericArguments()[0];
						if (!type2.IsClass || typeof(Object).IsAssignableFrom(type2) || !(type2 != typeof(string)))
						{
							continue;
						}
						foreach (object item3 in (fieldInfo.GetValue(o) as IList) ?? new object[0])
						{
							Remap(item3, dead, root, depth + 1);
						}
					}
					else if (fieldType.IsSerializable)
					{
						Remap(fieldInfo.GetValue(o), dead, root, depth + 1);
					}
				}
			}
			type = type.BaseType;
		}
	}
}
