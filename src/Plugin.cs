using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Akula941;

[BepInPlugin("ddsd.leviathan", "Submarine Pack", "2.0.0")]
public class Plugin : BaseUnityPlugin
{
	public const string GUID = "ddsd.leviathan";

	public const string VERSION = "2.0.0";

	public static ManualLogSource Log;

	public static Pack pack;

	public static AudioClip ShipEngineClip;

	public static AudioClip ShipWaterClip;

	public static readonly HashSet<int> Hashes = new HashSet<int>();

	public static ConfigEntry<KeyCode> DepthUpKey;

	public static ConfigEntry<KeyCode> DepthDownKey;

	public static ConfigEntry<KeyCode> GearKeyFallback;

	public static ConfigEntry<KeyCode> TurnLeftKey;

	public static ConfigEntry<KeyCode> TurnRightKey;

	public static ConfigEntry<bool> HideHudInCockpit;

	public static ConfigEntry<bool> HideFlightHud;

	public static ConfigEntry<bool> PitchControlsDepth;

	public static ConfigEntry<float> DepthRate;

	public static ConfigEntry<float> SpeedScale;

	public static ConfigEntry<float> TorpedoPower;

	public static ConfigEntry<bool> NaturalFlight;

	public static ConfigEntry<bool> AISubmarinesEnabled;

	public static ConfigEntry<int> AISubmarinesPerFaction;

	public static ConfigEntry<string> AISubmarineLoadout;

	private static readonly HashSet<string> warned = new HashSet<string>();

	private static bool built;

	private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

	private static MethodInfo detMi;

	private static FieldInfo piField;

	private static MethodInfo getBtnDown;

	private static AudioMixerGroup sfxGroup;

	private static bool groupSearched;

	private static AudioClip launchClip;

	private static bool launchSearched;

	private static Dictionary<string, AudioClip> clipMap;

	public static bool BypassFire;

	private static bool aiDeploying;

	public static void Warn(string s)
	{
		ManualLogSource log = Log;
		if (log != null)
		{
			log.LogWarning((object)s);
		}
	}

	public static void WarnOnce(string s)
	{
		if (warned.Add(s))
		{
			ManualLogSource log = Log;
			if (log != null)
			{
				log.LogWarning((object)s);
			}
		}
	}

	public static bool KeyPressed(KeyCode k)
	{
		if ((int)k == 0)
		{
			return false;
		}
		try
		{
			return UnityInput.Current.GetKeyDown(k);
		}
		catch
		{
			return false;
		}
	}

	public static bool KeyHeld(KeyCode k)
	{
		if ((int)k == 0)
		{
			return false;
		}
		try
		{
			return UnityInput.Current.GetKey(k);
		}
		catch
		{
			return false;
		}
	}

	private void Awake()
	{
		Log = this.Logger;
		DepthUpKey = this.Config.Bind<KeyCode>("Keys", "DepthUp2", (KeyCode)113, "Hold to rise (submerged).");
		DepthDownKey = this.Config.Bind<KeyCode>("Keys", "DepthDown2", (KeyCode)101, "Hold to go deeper (submerged).");
		TurnLeftKey = this.Config.Bind<KeyCode>("Keys", "TurnLeft", (KeyCode)97, "Rudder left (in addition to the game's yaw / roll axes).");
		TurnRightKey = this.Config.Bind<KeyCode>("Keys", "TurnRight", (KeyCode)100, "Rudder right (in addition to the game's yaw / roll axes).");
		HideHudInCockpit = this.Config.Bind<bool>("Visual", "HideHudInCockpit", true, "Hide the game's flight HUD while looking from the control room.");
		HideFlightHud = this.Config.Bind<bool>("Visual", "HideFlightHud", true, "Hide the game's flight HUD (throttle, altitude, speed, compass, pitch ladder, HMD) while piloting Leviathan.");
		GearKeyFallback = this.Config.Bind<KeyCode>("Keys", "DiveSurfaceFallback", (KeyCode)0, "Extra dive / surface key (the game's Gear binding, G by default, always works).");
		PitchControlsDepth = this.Config.Bind<bool>("Controls", "PitchControlsDepth", false, "Submerged: the pitch axis changes the ordered depth (stick back = rise).");
		DepthRate = this.Config.Bind<float>("Controls", "DepthRate", 6f, "Ordered depth change speed, m/s.");
		TorpedoPower = this.Config.Bind<float>("Weapons", "TorpedoPower", 1f, "Torpedo warhead multiplier (1 = 2-3 hits sink a corvette, a lucky hit can do it alone). Needs a game restart.");
		SpeedScale = this.Config.Bind<float>("Controls", "SpeedScale", 1f, "Top speed multiplier (1 = class profile).");
		AISubmarinesEnabled = this.Config.Bind<bool>("AISubmarines", "Enabled", true, "Spawn AI-controlled submarines for each faction once per match.");
		AISubmarinesPerFaction = this.Config.Bind<int>("AISubmarines", "PerFaction", 2, new ConfigDescription("How many AI submarines to spawn per faction per match (0-6).", new AcceptableValueRange<int>(0, 6)));
		AISubmarineLoadout = this.Config.Bind<string>("AISubmarines", "Loadout", "Standard", new ConfigDescription("Weapon preset for AI submarines (non-nuclear only).", new AcceptableValueList<string>("Standard", "CruiseHeavy", "AntiShip", "TorpedoOnly", "BallisticConventional", "Random")));
		Harmony h = new Harmony("ddsd.leviathan");
 Try(()=>h.Patch(AccessTools.Method(typeof(CameraStateManager),"CheckOriginShift"),prefix:new HarmonyMethod(typeof(TubeLink),"CameraTick")),"tube camera");
  Try(()=>h.Patch(AccessTools.Method(typeof(PilotPlayerState),"PlayerThrottleAxis1Controls"),prefix:new HarmonyMethod(typeof(TubeLink),"HoldThrottle")),"hold throttle");
  Try(()=>h.Patch(AccessTools.Method(typeof(PilotPlayerState),"EnterState"),postfix:new HarmonyMethod(typeof(Plugin),"EnterStatePostfix")),"zero sub throttle");
  Try(()=>h.Patch(AccessTools.Method(typeof(AircraftSelectionMenu),"SpawnPreview"),postfix:new HarmonyMethod(typeof(Plugin),"PreviewPostfix")),"water preview");
  Try(()=>h.Patch(AccessTools.Method(typeof(DynamicMap),"Maximize"),prefix:new HarmonyMethod(typeof(Hud),"BeforeMap"),postfix:new HarmonyMethod(typeof(Hud),"AfterMap")),"map visibility");
  Try(()=>h.Patch(AccessTools.Method(typeof(Missile),"LocalStart"),prefix:new HarmonyMethod(typeof(FleetRound),"StartTick")),"water exit");
 Try(()=>h.Patch(AccessTools.Method(typeof(Aircraft),"SetGear",new[]{typeof(bool)}),prefix:new HarmonyMethod(typeof(Plugin),"OneToggle")),"gear switch");
 Try(()=>h.Patch(AccessTools.Method(typeof(WeaponStation),"LaunchMount"),prefix:new HarmonyMethod(typeof(Plugin),"SelectLiveMount")),"live cells");
		AswCombatPatches.PatchAll(h);
		HarmonyMethod val = new HarmonyMethod(typeof(Plugin), "EncPostfix", (Type[])null);
		val.priority = 200;
		val.after = new string[2] { "com.nikkorap.blueprinter", "ddsd.atlas8x8" };
		HarmonyMethod val2 = val;
		h.Patch((MethodBase)AccessTools.Method(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes, (Type[])null), (HarmonyMethod)null, val2, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Unit), "GetPrefabMass", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "MassPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "mass");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Airbase), "AddHangar", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "HangarPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "hangar");
		Try(() =>
		{
			HarmonyMethod hcs = new HarmonyMethod(typeof(Plugin), "HangarCanSpawnPrefix", (Type[])null) { priority = 800 };
			h.Patch((MethodBase)AccessTools.Method(typeof(Hangar), "CanSpawnAircraft", (Type[])null, (Type[])null), hcs, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "hangar canspawn");
		Try(() =>
		{
			HarmonyMethod sp = new HarmonyMethod(typeof(Plugin), "SpawnPrefix", (Type[])null) { priority = 800 };
			h.Patch((MethodBase)AccessTools.Method(typeof(Hangar), "SpawnAircraft", (Type[])null, (Type[])null), sp, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "spawn");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(FactionHQ), "DeployAIAircraft", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "AIPre", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, new HarmonyMethod(typeof(Plugin), "AIFin", (Type[])null), (HarmonyMethod)null);
		}, "ai");
		Try(() =>
		{
			HarmonyMethod acs = new HarmonyMethod(typeof(Plugin), "CanSpawnPrefix", (Type[])null) { priority = 800 };
			h.Patch((MethodBase)AccessTools.Method(typeof(Airbase), "CanSpawnAircraft", (Type[])null, (Type[])null), acs, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "canspawn");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(AeroPart), "CreateRB", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "CreateRBPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "createrb");
		Try(() =>
		{
			MethodInfo colMi = AccessTools.Method(typeof(UnitPart), "OnCollisionEnter", new[] { typeof(Collision) });
			if (colMi != null)
			{
				h.Patch(colMi, new HarmonyMethod(typeof(Plugin), "SubTerrainCollisionPrefix"));
				Log.LogInfo("patch: submarine terrain/seabed collision immunity enabled");
			}
		}, "sub terrain collision");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Aircraft), "SpawnEjectingPilot", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "EjectPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "eject");
		try
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Aircraft), "FilterInputs", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "NoFilterPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			Log.LogInfo((object)"patch: flight-assist input filter is off for the submarine (rudder returns to neutral)");
		}
		catch (Exception ex)
		{
			Log.LogWarning((object)("patch input filter failed: " + ex.Message));
		}
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(WeaponStation), "SafetyIsOn", (Type[])null, (Type[])null), (HarmonyMethod)null, new HarmonyMethod(typeof(Plugin), "SafetyPostfix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "safety");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Pilot), "TakeWaterDamage", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "WaterDamagePrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "drown");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Pilot), "SetStartingAiState", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "NoAiPilotStartPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "no ai pilot start");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Pilot), "CommandEjection", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "NoAiSubEjectPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "no ai sub eject");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Pilot), "Update", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "NoAiSubPilotUpdatePrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "no ai sub pilot update");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(Canopy), "Eject", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "NoAiSubCanopyPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "no ai sub canopy eject");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(PilotPlayerState), "PlayerAxisControls", (Type[])null, (Type[])null), (HarmonyMethod)null, new HarmonyMethod(typeof(Plugin), "AxisControlsPostfix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "axis controls");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(CameraStateManager), "LateUpdate", (Type[])null, (Type[])null), (HarmonyMethod)null, new HarmonyMethod(typeof(Plugin), "FogPostfix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "fog");
		Try(() =>
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(MountedMissile), "Fire", (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "FirePrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
		}, "fire queue");

 Try(()=>h.Patch(AccessTools.Method(typeof(Missile),"ServerFixedUpdate"),prefix:new HarmonyMethod(typeof(FleetRound),"FlightTick")),"loft flight");
 Try(()=>h.Patch(AccessTools.Method(typeof(Missile),"FixedUpdate"),prefix:new HarmonyMethod(typeof(FleetRound),"MotorTick")),"fleet outboard");
 		try
		{
			h.Patch((MethodBase)AccessTools.Method(typeof(StatusDisplay), "Initialize", (Type[])null, (Type[])null), (HarmonyMethod)null, new HarmonyMethod(typeof(Plugin), "StatusPostfix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			Log.LogInfo((object)"patch: damage panel silhouette -> submarine top view");
		}
		catch (Exception ex)
		{
			Log.LogWarning((object)("patch silhouette failed: " + ex.Message));
		}
		(string, string)[] array = new (string, string)[3]
		{
			("WeaponCMStatus","OnNextCountermeasure"), ("AoADisplay", "Refresh"),
			("VRSWarning", "Refresh")
		};
		for (int num2 = 0; num2 < array.Length; num2++)
		{
			var (t, m) = array[num2];
			Try(() =>
			{
				h.Patch((MethodBase)AccessTools.Method(AccessTools.TypeByName(t), m, (Type[])null, (Type[])null), new HarmonyMethod(typeof(Plugin), "MuteInstrumentPrefix", (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			}, "mute " + t);
		}
		((Component)this).gameObject.AddComponent<Hud>(); gameObject.AddComponent<TubeLink>();
		gameObject.AddComponent<SonarManager>(); gameObject.AddComponent<FactionSubDirector>();
		Log.LogInfo((object)("Leviathan submarine " + VERSION + " loaded"));
	}

	private static void Try(Action a, string n)
	{
		try
		{
			a();
		}
		catch (Exception ex)
		{
			Log.LogWarning((object)("patch " + n + " failed: " + ex.Message));
		}
	}

	private static void EncPostfix(Encyclopedia __instance)
	{
		if (built)
		{
			return;
		}
		built = true;
		DateTime now = DateTime.Now;
		try
		{
			Builder.Build(__instance);
			Log.LogInfo((object)$"Leviathan built in {(DateTime.Now - now).TotalSeconds:F1} s");
		}
		catch (Exception ex)
		{
			Log.LogError((object)("Leviathan build failed: " + ex));
			try
			{
				if ((Object)(object)Builder.Def != (Object)null)
				{
					__instance.aircraft.Remove(Builder.Def);
				}
			}
			catch
			{
			}
		}
	}

	public static Sprite ResSprite(string name)
	{
		if (sprites.TryGetValue(name, out var value))
		{
			return value;
		}
		try
		{
			using Stream stream = typeof(Plugin).Assembly.GetManifestResourceStream("Akula941." + name + ".png");
			if (stream == null)
			{
				Warn("icon missing " + name);
				return null;
			}
			byte[] array = new byte[stream.Length];
			stream.Read(array, 0, array.Length);
			Texture2D val = new Texture2D(2, 2, (TextureFormat)4, true)
			{
				name = "LV_" + name
			};
			ImageConversion.LoadImage(val, array);
			((Texture)val).wrapMode = (TextureWrapMode)1;
			value = Sprite.Create(val, new Rect(0f, 0f, (float)((Texture)val).width, (float)((Texture)val).height), new Vector2(0.5f, 0.5f), 100f);
			((Object)value).name = "LV_" + name;
			sprites[name] = value;
			return value;
		}
		catch (Exception ex)
		{
			Warn("icon " + name + ": " + ex.Message);
			return null;
		}
	}

	public static void Detonate(Missile m, bool hitTerrain = false)
	{
		try
		{
			if (!((Object)(object)m == (Object)null) && !((Unit)m).disabled)
			{
				try
				{
					m.Arm();
				}
				catch
				{
				}
				if (detMi == null)
				{
					detMi = typeof(Missile).GetMethod("Detonate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				ParameterInfo[] parameters = detMi.GetParameters();
				object[] array = new object[parameters.Length];
				int boolIdx = 0;
				for (int i = 0; i < parameters.Length; i++)
				{
					ref object reference = ref array[i];
					object obj;
					if (parameters[i].ParameterType == typeof(Vector3))
					{
						obj = hitTerrain ? Vector3.up : (((Object)(object)((Unit)m).rb != (Object)null) ? ((Unit)m).rb.velocity : Vector3.up);
					}
					else if (parameters[i].ParameterType == typeof(bool))
					{
						// Missile.Detonate(Vector3 normal, bool hitArmor, bool hitTerrain)
						obj = (boolIdx == 1) ? (object)hitTerrain : (object)(!hitTerrain);
						boolIdx++;
					}
					else
					{
						obj = null;
					}
					reference = obj;
				}
				detMi.Invoke(m, array);
			}
		}
		catch (Exception ex)
		{
			WarnOnce("detonate " + ex.Message);
		}
	}

	public static bool Ours(Unit u)
	{
		try
		{
			return (Object)(object)u != (Object)null && (Object)(object)u.definition != (Object)null && Fleet.Is(u.definition);
		}
		catch
		{
			return false;
		}
	}

	public static void Report(string text, float t)
	{
		Hud.ShowWarning(text, t);
		try
		{
			SceneSingleton<AircraftActionsReport>.i.ReportText(text, t);
		}
		catch
		{
			WarnOnce("report: " + text);
		}
	}

	public static bool GearPressed(){
   return (GameManager.playerInput!=null&&GameManager.playerInput.GetButtonDown("Gear"))||KeyPressed(GearKeyFallback.Value);
 }
 static bool OneToggle(Aircraft __instance){
  if(!Ours(__instance))return true;
  var sc=__instance.GetComponent<SubController>();if(!sc||!sc.IsLocalPlayer()||!GearPressed())return true;
  if(TubeLink.Active||sc.ResupplyLocked||sc.gearFrame==Time.frameCount)return false;
  sc.gearFrame=Time.frameCount;return true;
 }
 public static void Route(AudioSource a)
	{
		if ((Object)(object)a == (Object)null)
		{
			return;
		}
		if (!groupSearched)
		{
			groupSearched = true;
			try
			{
				Dictionary<AudioMixerGroup, int> dictionary = new Dictionary<AudioMixerGroup, int>();
				AudioSource[] array = Resources.FindObjectsOfTypeAll<AudioSource>();
				foreach (AudioSource val in array)
				{
					AudioMixerGroup val2 = (((Object)(object)val != (Object)null) ? val.outputAudioMixerGroup : null);
					if (!((Object)(object)val2 == (Object)null))
					{
						string text = ((Object)val2).name.ToLowerInvariant();
						if (!text.Contains("music") && !text.Contains("ui") && !text.Contains("voice") && !text.Contains("radio"))
						{
							dictionary[val2] = (dictionary.TryGetValue(val2, out var value) ? value : 0) + 1;
						}
					}
				}
				sfxGroup = dictionary.Keys.FirstOrDefault((AudioMixerGroup g) => ((Object)g).name.ToLowerInvariant().Contains("sfx") || ((Object)g).name.ToLowerInvariant().Contains("effect")) ?? (from kv in dictionary
					orderby kv.Value descending
					select kv.Key).FirstOrDefault();
				Log.LogInfo((object)("audio group: " + (((Object)(object)sfxGroup != (Object)null) ? ((Object)sfxGroup).name : "none") + " (" + string.Join(", ", dictionary.Keys.Select((AudioMixerGroup g) => ((Object)g).name).Distinct()) + ")"));
			}
			catch (Exception ex)
			{
				Warn("audio group " + ex.Message);
			}
			if ((Object)(object)sfxGroup == (Object)null)
			{
				groupSearched = false;
			}
		}
		if ((Object)(object)sfxGroup != (Object)null)
		{
			a.outputAudioMixerGroup = sfxGroup;
		}
	}

	public static AudioClip Clip(params string[] names)
	{
		if (clipMap == null)
		{
			clipMap = new Dictionary<string, AudioClip>();
			AudioClip[] array = Resources.FindObjectsOfTypeAll<AudioClip>();
			foreach (AudioClip val in array)
			{
				if ((Object)(object)val != (Object)null && !clipMap.ContainsKey(((Object)val).name))
				{
					clipMap[((Object)val).name] = val;
				}
			}
		}
		foreach (string text in names)
		{
			AudioClip val2 = Sfx.Get(text);
			if ((Object)(object)val2 != (Object)null)
			{
				return val2;
			}
			if (clipMap.TryGetValue(text, out var value) && (Object)(object)value != (Object)null)
			{
				return value;
			}
		}
		clipMap = null;
		return null;
	}

	public static AudioClip LaunchClip()
	{
		if (launchSearched)
		{
			return launchClip;
		}
		launchSearched = true;
		AudioClip[] array = Resources.FindObjectsOfTypeAll<AudioClip>();
		string[][] array2 = new string[5][]
		{
			new string[2] { "missile", "launch" },
			new string[2] { "rocket", "launch" },
			new string[1] { "launch" },
			new string[1] { "missile" },
			new string[1] { "rocket" }
		};
		foreach (string[] source in array2)
		{
			AudioClip[] array3 = array;
			foreach (AudioClip val in array3)
			{
				string n = ((Object)val).name.ToLowerInvariant();
				if (source.All((string x) => n.Contains(x)) && !n.Contains("warning") && !n.Contains("lock") && !n.Contains("alarm"))
				{
					launchClip = val;
					Log.LogInfo((object)("launch sound: " + ((Object)val).name));
					return val;
				}
			}
		}
		Log.LogInfo((object)"no launch sound clip found");
		return null;
	}

	private static void StatusPostfix(StatusDisplay __instance, Aircraft aircraft)
	{
		try
		{
			if ((Object)(object)aircraft == (Object)null || !Ours((Unit)(object)aircraft))
			{
				return;
			}
			Sprite sprite = ResSprite("u_map");
			if ((Object)(object)sprite == (Object)null)
			{
				return;
			}
			Image val = R.Get<Image>(__instance, "aircraftBackground");
			if ((Object)(object)val == (Object)null)
			{
				WarnOnce("damage panel: aircraftBackground not found");
				return;
			}
			RectTransform rectTransform = val.rectTransform;
			string oldSprite = (((Object)(object)val.sprite != (Object)null) ? ((Object)val.sprite).name : "none");
			Vector3 oldAngles = rectTransform.localEulerAngles;
			Vector2 oldSize = rectTransform.sizeDelta;
			val.sprite = sprite;
			val.color = Color.white;
			val.type = Image.Type.Simple;
			val.preserveAspect = true;
			rectTransform.pivot = new Vector2(0.5f, 0.5f);
			rectTransform.localRotation = Quaternion.identity;
			rectTransform.localScale = Vector3.one;
			rectTransform.rotation = Quaternion.identity;
			string parentName = (((Object)(object)rectTransform.parent != (Object)null) ? ((Object)rectTransform.parent).name : "none");
			Log.LogInfo((object)$"damage panel: submarine silhouette applied (old sprite '{oldSprite}', old rot {oldAngles}, size {oldSize}, parent '{parentName}')");
		}
		catch (Exception ex)
		{
			WarnOnce("damage silhouette: " + ex.Message);
		}
	}

	private static bool NoFilterPrefix(Aircraft __instance)
	{
		try
		{
			if ((Object)(object)__instance == (Object)null)
			{
				return true;
			}
			if (!Ours((Unit)(object)__instance))
			{
				return true;
			}
			if ((Object)(object)((Component)__instance).GetComponent<SubController>() != (Object)null)
			{
				if (!filterLogged)
				{
					filterLogged = true;
					Log.LogInfo((object)"flight-assist input filter disabled for the submarine (raw rudder input)");
				}
				return false;
			}
			return true;
		}
		catch
		{
			return true;
		}
	}

	private static bool filterLogged;

	private static bool MassPrefix(Unit __instance, ref float __result)
	{

 var sc=__instance?__instance.GetComponent<SubController>():null;
 if(!sc)return true;
 __result=sc.Profile.mass;
 		return false;
	}

	private static void SafetyPostfix(WeaponStation __instance, Aircraft __0, ref bool __result)
	{
		if ((Object)(object)__0 == (Object)null)
		{
			return;
		}
		try
		{
			SubController component = ((Component)__0).GetComponent<SubController>();
			if (!((Object)(object)component == (Object)null))
			{

 __result=(TubeLink.Active&&component==TubeLink.Ship)||__0.disabled || !component.Permitted(__instance.WeaponInfo);
 			}
		}
		catch
		{
		}
	}

	private static bool SelectLiveMount(WeaponStation __instance, Unit owner,ref int ___weaponIndex){
  if(!Ours(owner))return true;
  if(!(owner is Aircraft ac)||__instance.SafetyIsOn(ac))return false;
  var a=__instance.Weapons;int count=a.Count;
  for(int d=0;d<count;d++){
   int k=(Mathf.Max(0,___weaponIndex)+d)%count;
   if(a[k]&&a[k].ammo>0&&a[k].IsAttached()){___weaponIndex=k;return true;}
  }
  return false;
 }
 private static bool FirePrefix(MountedMissile __instance, object[] __args)
	{
		if (!BypassFire && TubeLink.Active && __instance && __instance.attachedUnit==TubeLink.Ship.aircraft)return false;
  if (BypassFire || (Object)(object)__instance == (Object)null)
		{
			return true;
		}
		try
		{
			string name = ((Object)((Component)__instance).gameObject).name;
			if (!name.StartsWith("aksilo_") && !name.StartsWith("aktube_"))
			{
				return true;
			}
			SubController componentInParent = __instance.attachedUnit?__instance.attachedUnit.GetComponent<SubController>():__instance.GetComponentInParent<SubController>(true);
			if ((Object)(object)componentInParent == (Object)null)
			{
				return true;
			}
			if (R.Get<bool>(__instance, "fired"))
			{
				return false;
			}
			return !componentInParent.QueueLaunch(__instance, __args);
		}
		catch (Exception ex)
		{
			WarnOnce("fire "+ex.Message);return false;
		}
	}

	private static bool IsAiSub(Aircraft ac)
	{
		if (ac == null || !Ours(ac))
		{
			return false;
		}
		if (ac.GetComponent<SubAIController>() != null)
		{
			return true;
		}
		try
		{
			return R.Get<Player>(ac, "Player") == null && !GameManager.IsLocalAircraft(ac);
		}
		catch
		{
			return false;
		}
	}

	private static bool EjectPrefix(Aircraft __instance, PilotIndex __0)
	{
		try
		{
			if (IsAiSub(__instance))
			{
				return false;
			}
			SubController component = ((Component)__instance).GetComponent<SubController>();
			if (!((Object)(object)component == (Object)null))
			{
				Pilot[] pilots = __instance.pilots;
				if (pilots != null && __0.InRange(pilots.Length) && !((Object)(object)pilots[__0.Index] == (Object)null))
				{
					((Component)pilots[__0.Index]).transform.position = component.ExitPoint(__0.Index);
					((Component)pilots[__0.Index]).transform.rotation = Quaternion.LookRotation(((Component)__instance).transform.forward, Vector3.up);
				}
			}
		}
		catch (Exception ex)
		{
			WarnOnce("eject " + ex.Message);
		}
		return true;
	}

	private static bool NoAiPilotStartPrefix(Pilot __instance)
	{
		try
		{
			if (__instance != null && __instance.aircraft != null && Ours(__instance.aircraft))
			{
				return false;
			}
		}
		catch
		{
		}
		return true;
	}

	private static bool NoAiSubEjectPrefix(Pilot __instance)
	{
		try
		{
			if (__instance != null && IsAiSub(__instance.aircraft))
			{
				return false;
			}
		}
		catch
		{
		}
		return true;
	}

	private static bool NoAiSubPilotUpdatePrefix(Pilot __instance)
	{
		try
		{
			if (__instance != null && IsAiSub(__instance.aircraft))
			{
				return false;
			}
		}
		catch
		{
		}
		return true;
	}

	private static bool NoAiSubCanopyPrefix(Canopy __instance)
	{
		try
		{
			if (__instance != null)
			{
				Aircraft ac = __instance.GetComponentInParent<Aircraft>();
				if (IsAiSub(ac))
				{
					return false;
				}
			}
		}
		catch
		{
		}
		return true;
	}

	private static bool WaterDamagePrefix(Pilot __instance)
	{
		try
		{
			Aircraft aircraft = __instance.aircraft;
			if ((Object)(object)aircraft != (Object)null && Ours((Unit)(object)aircraft) && !aircraft.HasEjected())
			{
				return false;
			}
		}
		catch
		{
		}
		return true;
	}

	private static readonly FieldInfo psPilotFi = AccessTools.Field(typeof(PilotPlayerState), "pilot");

	private static readonly FieldInfo psPlayerFi = AccessTools.Field(typeof(PilotPlayerState), "player");

	private static void AxisControlsPostfix(PilotPlayerState __instance)
	{
		try
		{
			Pilot pilot = psPilotFi?.GetValue(__instance) as Pilot;
			if ((Object)(object)pilot == (Object)null || (Object)(object)pilot.aircraft == (Object)null || !Ours((Unit)(object)pilot.aircraft))
			{
				return;
			}
			FlightHud fh = SceneSingleton<FlightHud>.i;
			if ((Object)(object)fh != (Object)null && (Object)(object)fh.virtualJoystickPos != (Object)null)
			{
				fh.virtualJoystickPos.transform.localPosition = Vector3.zero;
				if (fh.virtualJoystickPos.gameObject.activeSelf)
				{
					fh.virtualJoystickPos.gameObject.SetActive(false);
				}
			}
			ControlInputs ci = pilot.aircraft.GetInputs();
			Rewired.Player rp = psPlayerFi?.GetValue(__instance) as Rewired.Player;
			if (ci == null || rp == null)
			{
				return;
			}
			if (TubeLink.Active || DynamicMap.mapMaximized || RadialMenuMain.IsInUse() || NuclearOption.UI.LeaderboardMenu.IsOpen())
			{
				__instance.pitchInput = 0f;
				__instance.rollInput = 0f;
				__instance.yawInput = 0f;
			}
			else
			{
				__instance.pitchInput = Mathf.Clamp(rp.GetAxis("Pitch"), -1f, 1f);
				__instance.rollInput = Mathf.Clamp(rp.GetAxis("Roll"), -1f, 1f);
				__instance.yawInput = Mathf.Clamp(rp.GetAxis("Yaw"), -1f, 1f);
			}
			ci.pitch = __instance.pitchInput;
			ci.roll = __instance.rollInput;
			ci.yaw = __instance.yawInput;
		}
		catch (Exception ex)
		{
			WarnOnce("axis controls: " + ex.Message);
		}
	}

	private static Aircraft cachedLocalAc;

	private static SubController cachedLocalSub;

	private static bool cachedLocalIsOurs;

	private static bool hudApplied;

	public static bool IsLocalLeviathan(out SubController sub)
	{
		sub = null;
		try
		{
			if (!GameManager.GetLocalAircraft(out var ac))
			{
				cachedLocalAc = null;
				cachedLocalSub = null;
				cachedLocalIsOurs = false;
				return false;
			}
			if ((Object)(object)ac != (Object)(object)cachedLocalAc)
			{
				cachedLocalAc = ac;
				cachedLocalIsOurs = Ours((Unit)(object)ac);
				cachedLocalSub = (cachedLocalIsOurs ? ((Component)ac).GetComponent<SubController>() : null);
			}
			if (!cachedLocalIsOurs || (Object)(object)cachedLocalSub == (Object)null)
			{
				return false;
			}
			sub = cachedLocalSub;
			return !((Unit)ac).disabled;
		}
		catch
		{
			return false;
		}
	}

	private static void FogPostfix(CameraStateManager __instance)
	{
		try
		{
			
   TubeLink.CameraTick(__instance);
   Aircraft val = default;
			if (!GameManager.GetLocalAircraft(out val) || !Ours(val) || !__instance.IsUnderwater())
			{
				return;
			}
			SubController component = ((Component)val).GetComponent<SubController>();
			if ((Object)(object)component == (Object)null)
			{
				return;
			}
			float fogDensity;
			if ((Object)(object)component.viewPoint != (Object)null)
			{
				Vector3 val2 = ((Component)__instance).transform.position - component.viewPoint.position;
				if (val2.sqrMagnitude < 400f)
				{
					fogDensity = 0.0004f;
					goto IL_007d;
				}
			}
			fogDensity = 0.006f;
			goto IL_007d;
			IL_007d:
			RenderSettings.fogDensity = fogDensity;
		}
		catch
		{
		}
	}

	private static bool MuteInstrumentPrefix(MonoBehaviour __instance)
	{
		try
		{
			Aircraft componentInParent = ((Component)__instance).GetComponentInParent<Aircraft>();
			if ((Object)(object)componentInParent == (Object)null)
			{
				GameManager.GetLocalAircraft(out componentInParent);
			}
			return !Ours((Unit)(object)componentInParent);
		}
		catch
		{
			return true;
		}
	}

	private static bool CreateRBPrefix(AeroPart __instance)
	{
		return !Ours(((Object)(object)__instance != (Object)null) ? ((UnitPart)__instance).parentUnit : null);
	}

	private static bool SubTerrainCollisionPrefix(UnitPart __instance, Collision collision)
	{
		try
		{
			if (__instance != null && Ours(__instance.parentUnit))
			{
				// Ignore static terrain / seabed / shoreline collisions so subs never explode from grounding
				if (collision != null && collision.rigidbody == null)
				{
					return false;
				}
			}
		}
		catch
		{
		}
		return true;
	}

	private static void AIPre()
	{
		aiDeploying = true;
	}

	private static Exception AIFin(Exception __exception)
	{
		aiDeploying = false;
		return __exception;
	}

	private static bool CanSpawnPrefix(AircraftDefinition __0, ref bool __result)
	{
		if (aiDeploying && (Object)(object)__0 != (Object)null && Fleet.Is(__0))
		{
			__result = false;
			return false;
		}
		return true;
	}

	private static void HangarPrefix(Airbase __instance, Hangar __0)
	{
		try
		{
			if (!((Object)(object)Builder.Def == (Object)null) && !((Object)(object)__0 == (Object)null))
			{
				FieldInfo fieldInfo = AccessTools.Field(typeof(Hangar), "availableAircraft");
				if (fieldInfo.GetValue(__0) is AircraftDefinition[] array && !(__0.attachedUnit is Aircraft))
				{
					fieldInfo.SetValue(__0, array.Concat(Builder.Definitions).Distinct().ToArray());
				}
			}
		}
		catch (Exception ex)
		{
			WarnOnce("hangar: " + ex.Message);
		}
	}

	private static bool HangarCanSpawnPrefix(Hangar __instance, AircraftDefinition __0, ref bool __result)
	{
		if ((Object)(object)__0 == (Object)null || !Fleet.Is(__0))
		{
			return true;
		}
		try
		{
			if (!Spawn.Usable(__instance))
			{
				__result = false;
				return false;
			}
		}
		catch
		{
			__result = false;
			return false;
		}
		return true;
	}

	private static void EnterStatePostfix(PilotPlayerState __instance, Pilot pilot)
	{
		try
		{
			if (pilot == null || pilot.aircraft == null || !Ours(pilot.aircraft))
			{
				return;
			}
			R.Set(__instance, "simulatedThrottle", PlayerSettings.throttleUseNegative ? -1f : 0f);
			R.Set(__instance, "hasUsedThrottle", false);
			ControlInputs ci = pilot.aircraft.GetInputs();
			if (ci != null)
			{
				ci.throttle = 0f;
			}
		}
		catch (Exception ex)
		{
			WarnOnce("zero sub throttle: " + ex.Message);
		}
	}

	private static void PreviewPostfix(AircraftSelectionMenu __instance)
	{
		try
		{
			Aircraft ac = R.Get<Aircraft>(__instance, "previewAircraft");
			Airbase ab = R.Get<Airbase>(__instance, "airbase");
			CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
			CameraSelectionState sel = cam ? cam.selectionState : null;
			if (!ac || !ab || !cam || sel == null)
			{
				return;
			}
			Transform followProxy = R.Get<Transform>(sel, "followProxy");
			if (Ours(ac))
			{
				if (Spawn.FindWaterForAirbase(ab, out Vector3 waterPos, out float waterYaw))
				{
					SubController sc = ac.GetComponent<SubController>();
					float deck = sc ? sc.deckY : 5.6f;
					waterPos.y = Datum.LocalSeaY + SubController.SurfaceFreeboard - deck;
					Quaternion q = Quaternion.Euler(0f, waterYaw, 0f);
					if (sc)
					{
						sc.WaterPreview = true;
					}
					if (Datum.origin)
					{
						ac.transform.SetParent(Datum.origin, true);
					}
					ac.transform.SetPositionAndRotation(waterPos, q);
					if (ac.rb)
					{
						ac.rb.isKinematic = true;
						ac.rb.position = waterPos;
						ac.rb.rotation = q;
						ac.rb.linearVelocity = Vector3.zero;
					}
					if (sc && sc.cradle)
					{
						sc.cradle.SetActive(false);
					}
					Vector3 pivotPos = waterPos + Vector3.up * (deck + 4.5f);
					if (followProxy)
					{
						if (Datum.origin)
						{
							followProxy.SetParent(Datum.origin, true);
						}
						followProxy.SetPositionAndRotation(pivotPos, Quaternion.identity);
					}
					cam.cameraPivot.SetPositionAndRotation(pivotPos, Quaternion.identity);
					R.Set(sel, "fixedTarget", false);
					R.Set(sel, "target", ac.transform);
					R.Set(sel, "manualViewMode", false);
					R.Set(sel, "cameraSmoothingVel", 0f);
					R.Set(sel, "cameraDistance", 125f);
					R.Set(sel, "viewDistance", 125f);
					R.Set(sel, "cameraHeight", 0.18f);
					Vector3 camPos = pivotPos + (Quaternion.Euler(0f, waterYaw + 35f, 0f) * Vector3.forward + Vector3.up * 0.18f) * 140f;
					cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(pivotPos - camPos, Vector3.up));
				}
			}
			else
			{
				Vector3 basePivot = ab.aircraftSelectionTransform ? (ab.aircraftSelectionTransform.position + Vector3.up * 1.75f) : ab.transform.position;
				if (ab.aircraftSelectionTransform)
				{
					if (followProxy && ab.center)
					{
						followProxy.SetParent(ab.center, true);
						followProxy.SetPositionAndRotation(basePivot, Quaternion.identity);
					}
					cam.cameraPivot.position = basePivot;
				}
				R.Set(sel, "cameraSmoothingVel", 0f);
				R.Set(sel, "manualViewMode", false);
				if (ab.fixedCameraTransform != null)
				{
					R.Set(sel, "fixedTarget", true);
					R.Set(sel, "target", ab.fixedCameraTransform);
					ab.fixedCameraTransform.GetPositionAndRotation(out Vector3 fp, out Quaternion fr);
					cam.transform.SetPositionAndRotation(fp, fr);
				}
				else
				{
					R.Set(sel, "fixedTarget", false);
					R.Set(sel, "target", ac.transform);
					Vector3 retPos = basePivot + Vector3.forward * 28f + Vector3.up * 5f;
					cam.transform.SetPositionAndRotation(retPos, Quaternion.LookRotation(basePivot - retPos, Vector3.up));
				}
			}
		}
		catch (Exception ex)
		{
			WarnOnce("water preview: " + ex.Message);
		}
	}

	private static bool SpawnPrefix(Hangar __instance, Player player, AircraftDefinition definition, Loadout loadout, float fuelLevel, LiveryKey livery)
	{
		if ((Object)(object)definition == (Object)null || !Fleet.Is(definition))
		{
			return true;
		}
		try
		{
			return !Spawn.Do(__instance, player, definition, loadout, fuelLevel, livery);
		}
		catch (Exception ex)
		{
			Warn("spawn: " + ex);
			return true;
		}
	}
}
