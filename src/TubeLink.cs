using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using NuclearOption.UI;
using NuclearOption.MissionEditorScripts;

namespace Akula941;

// Tactical TV link restricted strictly to autonomous 2M39 Poseidon nuclear UUVs.
[DefaultExecutionOrder(8500)]
public sealed class TubeLink : MonoBehaviour
{
	private static readonly List<Torpedo> live = new List<Torpedo>();

	public static Torpedo View { get; private set; }

	public static SubController Ship { get; private set; }

	public static bool Active => View && Ship;

	public static float Throttle { get; private set; }

	private static bool nose;

	private static float pan;

	private static float tilt;

	private static float zoom = 66f;

	private static float orbitYaw;

	private static float orbitPitch = 14f;

	private static float orbitDist = 30f;

	private static float curOrbitYaw;

	private static float curOrbitPitch = 14f;

	private static float curOrbitDist = 30f;

	private static bool orbitInit;

	private static float oldFov;

	private static Camera lens;

	private static CursorLockMode previousLock;

	private static bool cursorVisible;

	private static bool altCursorHeld;

	private static bool rmbRotating;

	private static float refreshAt;

	private static int cameraFrame = -1;

	private static string readout;

	private static bool detonateArmed;

	private static float detonateArmUntil;

	private static Texture2D white;

	private static Texture torpIcon;

	private static Texture subIcon;

	private static GUIStyle lbl;

	private static GUIStyle lblBold;

	private static GUIStyle lblSmall;

	private static GUIStyle lblTitle;

	private static GUIStyle lblBadge;

	private static GUIStyle lblCenter;

	private static Rect leftPanelRect;

	private static Rect rightPanelRect;

	private static Rect bottomBarRect;

	private static readonly List<(Unit u, float dist)> detectedCache = new List<(Unit u, float dist)>();

	private static readonly HashSet<Unit> selectedCache = new HashSet<Unit>();

	private static float nextScanAt;

	private static float dispMaxDepth = 120f;

	private static MethodInfo getTargetListMi;

	private static bool targetListSearched;

	private static readonly Color BgPanel = new Color(0.025f, 0.055f, 0.078f, 0.92f);

	private static readonly Color BgBtn = new Color(0.051f, 0.106f, 0.141f, 0.95f);

	private static readonly Color BgBtnHover = new Color(0.078f, 0.173f, 0.212f, 0.98f);

	private static readonly Color BgBtnActive = new Color(0.055f, 0.196f, 0.220f, 0.98f);

	private static readonly Color BgDanger = new Color(0.20f, 0.07f, 0.08f, 0.96f);

	private static readonly Color BorderSubtle = new Color(0.18f, 0.34f, 0.40f, 0.85f);

	private static readonly Color MfdWhite = new Color(0.92f, 0.96f, 0.96f, 0.96f);

	private static readonly Color MfdMuted = new Color(0.64f, 0.78f, 0.82f, 0.90f);

	private static readonly Color MfdCyan = new Color(0.20f, 0.95f, 0.78f, 0.98f);

	private static readonly Color MfdGreen = new Color(0.22f, 0.92f, 0.50f, 0.98f);

	private static readonly Color MfdAmber = new Color(1.0f, 0.72f, 0.22f, 0.96f);

	private static readonly Color MfdRed = new Color(1.0f, 0.30f, 0.30f, 0.98f);

	private static bool Owned(Torpedo t, SubController s)
	{
		return t && t.isNuclear && t.isActiveAndEnabled && s && t.Available(s.aircraft);
	}

	public static void Add(Torpedo t)
	{
		if (t && t.isNuclear && !live.Contains(t))
		{
			live.Add(t);
		}
	}

	public static void Drop(Torpedo t)
	{
		live.Remove(t);
		if (View == t)
		{
			Leave();
		}
	}

	public static bool HoldThrottle() => !Active;

	private static bool IsPointerOverUi(Vector2 guiPos)
	{
		return leftPanelRect.Contains(guiPos) || rightPanelRect.Contains(guiPos) || bottomBarRect.Contains(guiPos);
	}

	private static void Leave()
	{
		if (!Ship && !lens && ReferenceEquals(View, null))
		{
			return;
		}
		if (lens)
		{
			lens.fieldOfView = oldFov;
		}
		lens = null;
		View = null;
		Ship = null;
		detonateArmed = false;
		rmbRotating = false;
		orbitInit = false;
		leftPanelRect = Rect.zero;
		rightPanelRect = Rect.zero;
		bottomBarRect = Rect.zero;
		Cursor.lockState = previousLock;
		Cursor.visible = cursorVisible;
		CursorManager.Refresh();
	}

	private void OnDisable()
	{
		Leave();
	}

	private static void InitOrbit(Torpedo t)
	{
		orbitYaw = t ? t.transform.eulerAngles.y : 0f;
		orbitPitch = 14f;
		orbitDist = t ? Mathf.Clamp(2f * t.tail + 16f, 24f, 44f) : 30f;
		curOrbitYaw = orbitYaw;
		curOrbitPitch = orbitPitch;
		curOrbitDist = orbitDist;
		orbitInit = true;
	}

	private static void Select(Torpedo t, SubController s)
	{
		if (!Owned(t, s))
		{
			return;
		}
		if (altCursorHeld)
		{
			altCursorHeld = false;
		}
		if (!Active)
		{
			Ship = s;
			Throttle = s.throttleCmd;
			previousLock = Cursor.lockState;
			cursorVisible = Cursor.visible;
			lens = CameraStateManager.i ? CameraStateManager.i.mainCamera : null;
			if (lens)
			{
				oldFov = lens.fieldOfView;
			}
			nose = false;
		}
		View = t;
		pan = 0f;
		tilt = 0f;
		zoom = 66f;
		InitOrbit(t);
		detonateArmed = false;
		rmbRotating = false;
		refreshAt = 0f;
		nextScanAt = 0f;
	}

	private static void Cycle(SubController s)
	{
		int n = live.Count;
		int start = View ? live.IndexOf(View) : n;
		for (int j = 1; j <= n; j++)
		{
			Torpedo cand = live[(start + n - j) % n];
			if (Owned(cand, s))
			{
				Select(cand, s);
				return;
			}
		}
		Hud.ShowWarning("NO POSEIDON IN WATER", 2f);
	}

	private static bool Blocked => DynamicMap.mapMaximized || !GameManager.flightControlsEnabled || Time.timeScale <= 0f || LeaderboardMenu.IsOpen() || InputFieldChecker.InsideInputField;

	private static void GatherSelectedTargets()
	{
		selectedCache.Clear();
		try
		{
			CombatHUD hud = SceneSingleton<CombatHUD>.i;
			if (!hud)
			{
				return;
			}
			if (!targetListSearched)
			{
				targetListSearched = true;
				getTargetListMi = typeof(CombatHUD).GetMethod("GetTargetList", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			if (getTargetListMi != null)
			{
				if (getTargetListMi.Invoke(hud, null) is IEnumerable<Unit> list)
				{
					foreach (Unit u in list)
					{
						if (u && !u.disabled)
						{
							selectedCache.Add(u);
						}
					}
				}
			}
		}
		catch
		{
		}
	}

	private static void RefreshContacts()
	{
		detectedCache.Clear();
		if (!Active || UnitRegistry.allUnits == null)
		{
			return;
		}
		GatherSelectedTargets();
		Unit locked = View.LockedTarget;
		Vector3 myPos = View.transform.position;
		Unit ownerAc = Ship ? Ship.aircraft : null;
		foreach (Unit u in UnitRegistry.allUnits)
		{
			if (!u || u.disabled || u == ownerAc || u.gameObject == View.gameObject)
			{
				continue;
			}
			bool isLocked = u == locked;
			bool isSelected = selectedCache.Contains(u);
			// Show ONLY player-selected or locked targets (never reveal unspotted ships!)
			if (!isLocked && !isSelected)
			{
				continue;
			}
			float d = Vector3.Distance(myPos, u.transform.position);
			detectedCache.Add((u, d));
		}
		detectedCache.Sort((a, b) => a.dist.CompareTo(b.dist));
	}

	private Unit FindClickedScreenTarget(Vector2 guiMouse, float H)
	{
		if (!lens)
		{
			return null;
		}
		Unit best = null;
		float bestPx = 26f;
		int maxCheck = Mathf.Min(12, detectedCache.Count);
		for (int i = 0; i < maxCheck; i++)
		{
			Unit u = detectedCache[i].u;
			if (!u || u.disabled)
			{
				continue;
			}
			Vector3 sp = lens.WorldToScreenPoint(u.transform.position);
			if (sp.z <= 1f)
			{
				continue;
			}
			Vector2 pt = new Vector2(sp.x, H - sp.y);
			float px = Vector2.Distance(guiMouse, pt);
			if (px < bestPx)
			{
				bestPx = px;
				best = u;
			}
		}
		return best;
	}

	private void Update()
	{
		if (!Plugin.IsLocalLeviathan(out SubController sub) || Blocked)
		{
			if (altCursorHeld)
			{
				altCursorHeld = false;
				CursorManager.Refresh();
			}
			if (!ReferenceEquals(View, null))
			{
				Leave();
			}
			return;
		}
		if (!ReferenceEquals(View, null) && (Ship != sub || !Owned(View, sub)))
		{
			Leave();
		}
		if (Plugin.KeyPressed(KeyCode.Y))
		{
			if (Active) Leave();
			else Cycle(sub);
			return;
		}
		if (Plugin.KeyPressed(KeyCode.U))
		{
			Cycle(sub);
		}
		if (!Active)
		{
			bool hasOwn = false;
			for (int i = 0; i < live.Count; i++)
			{
				if (Owned(live[i], sub))
				{
					hasOwn = true;
					break;
				}
			}
			if (hasOwn && Input.GetKey(KeyCode.LeftAlt))
			{
				altCursorHeld = true;
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
			else if (altCursorHeld)
			{
				altCursorHeld = false;
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
				try
				{
					CursorManager.Refresh();
				}
				catch
				{
				}
			}
			return;
		}
		if (detonateArmed && Time.unscaledTime > detonateArmUntil)
		{
			detonateArmed = false;
		}
		if (Plugin.KeyPressed(KeyCode.I))
		{
			nose = !nose;
			pan = 0f;
			tilt = 0f;
			if (!nose)
			{
				InitOrbit(View);
			}
		}
		if (Plugin.KeyPressed(KeyCode.O))
		{
			View.SwitchMode();
		}
		if (Plugin.KeyPressed(KeyCode.H))
		{
			View.ToggleHold();
		}
		if (Plugin.KeyHeld(KeyCode.LeftShift) || Plugin.KeyHeld(KeyCode.Equals) || Plugin.KeyHeld(KeyCode.KeypadPlus))
		{
			View.OrderSpeedKnots(View.OrderedKnots + 32f * Time.deltaTime);
		}
		if (Plugin.KeyHeld(KeyCode.LeftControl) || Plugin.KeyHeld(KeyCode.Minus) || Plugin.KeyHeld(KeyCode.KeypadMinus))
		{
			View.OrderSpeedKnots(View.OrderedKnots - 32f * Time.deltaTime);
		}

		float wheel = Input.mouseScrollDelta.y;
		if (Mathf.Abs(wheel) > 0.001f)
		{
			if (nose)
			{
				zoom = Mathf.Clamp(zoom - wheel * 5f, 20f, 85f);
			}
			else
			{
				orbitDist = Mathf.Clamp(orbitDist - wheel * 4f, View.tail + 8f, 120f);
			}
		}

		if (Input.GetMouseButton(1))
		{
			rmbRotating = true;
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
			float mx = Input.GetAxisRaw("Mouse X");
			float my = Input.GetAxisRaw("Mouse Y");
			if (nose)
			{
				pan = Mathf.Clamp(pan + mx * 2.6f, -80f, 80f);
				tilt = Mathf.Clamp(tilt - my * 2.2f, -65f, 65f);
			}
			else
			{
				if (!orbitInit)
				{
					InitOrbit(View);
				}
				orbitYaw = Mathf.Repeat(orbitYaw + mx * 3.2f, 360f);
				orbitPitch = Mathf.Clamp(orbitPitch - my * 2.4f, -65f, 75f);
			}
		}
		else
		{
			if (rmbRotating)
			{
				rmbRotating = false;
			}
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			if (nose)
			{
				pan = Mathf.Lerp(pan, 0f, Time.unscaledDeltaTime * 7f);
				tilt = Mathf.Lerp(tilt, 0f, Time.unscaledDeltaTime * 7f);
			}
		}

		Vector3 pos = Input.mousePosition;
		Vector2 mouse = new Vector2(pos.x, Screen.height - pos.y);
		if (!rmbRotating && !IsPointerOverUi(mouse) && Input.GetMouseButtonDown(0) && lens)
		{
			Unit clickedUnit = FindClickedScreenTarget(mouse, Screen.height);
			if (clickedUnit != null)
			{
				View.LockTarget(clickedUnit);
			}
			else
			{
				View.Point(lens.ScreenPointToRay(pos).direction);
			}
		}

		float yaw = (Plugin.KeyHeld(KeyCode.D) ? 1f : 0f) - (Plugin.KeyHeld(KeyCode.A) ? 1f : 0f);
		float dive = (Plugin.KeyHeld(KeyCode.S) ? 1f : 0f) - (Plugin.KeyHeld(KeyCode.W) ? 1f : 0f);
		if (yaw != 0f || dive != 0f)
		{
			View.Steer(yaw, dive, Time.deltaTime);
		}
		if (Time.unscaledTime >= nextScanAt)
		{
			RefreshContacts();
			nextScanAt = Time.unscaledTime + 0.35f;
		}
		dispMaxDepth = Mathf.MoveTowards(dispMaxDepth, View.MaxSafeDepth, 22f * Time.unscaledDeltaTime);
		if (Time.unscaledTime >= refreshAt)
		{
			readout = View.Telemetry();
			refreshAt = Time.unscaledTime + 0.1f;
		}
	}

	public static void CameraTick(CameraStateManager __instance)
	{
		if (!Active || DynamicMap.mapMaximized || !View.isActiveAndEnabled)
		{
			return;
		}
		if (cameraFrame == Time.frameCount)
		{
			return;
		}
		cameraFrame = Time.frameCount;
		Transform t = View.transform;
		Transform c = __instance.transform;
		if (nose)
		{
			Quaternion rot = t.rotation * Quaternion.Euler(tilt, pan, 0f);
			c.SetPositionAndRotation(t.position + t.forward * (View.tail + 0.6f), rot);
			if (lens)
			{
				lens.fieldOfView = zoom;
			}
		}
		else
		{
			if (!orbitInit)
			{
				InitOrbit(View);
			}
			float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f);
			curOrbitYaw = Mathf.LerpAngle(curOrbitYaw, orbitYaw, dt * 12f);
			curOrbitPitch = Mathf.Lerp(curOrbitPitch, orbitPitch, dt * 12f);
			curOrbitDist = Mathf.Lerp(curOrbitDist, orbitDist, dt * 10f);
			Vector3 focus = t.position + Vector3.up * 1.2f;
			Vector3 offset = Quaternion.Euler(curOrbitPitch, curOrbitYaw, 0f) * Vector3.back * curOrbitDist;
			Vector3 camPos = focus + offset;
			c.SetPositionAndRotation(camPos, Quaternion.LookRotation((t.position + t.forward * 2f) - camPos, Vector3.up));
			if (lens)
			{
				lens.fieldOfView = 62f;
			}
		}
	}

	private void MapLinks()
	{
		DynamicMap map = DynamicMap.i;
		if (live.Count == 0 || !map || !map.iconLayer || !Plugin.IsLocalLeviathan(out SubController sub) || !sub)
		{
			return;
		}
		Transform layer = map.iconLayer.transform;
		Canvas canvas = layer.GetComponentInParent<Canvas>();
		if (!canvas || !layer.gameObject.activeInHierarchy)
		{
			return;
		}
		Camera cam = (canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera;
		int n = 0;
		Color old = GUI.color;
		foreach (Torpedo t in live)
		{
			if (!Owned(t, sub))
			{
				continue;
			}
			Vector3 m = t.transform.position.ToGlobalPosition().AsVector3() * map.mapDisplayFactor;
			Vector2 loc = RectTransformUtility.WorldToScreenPoint(cam, layer.TransformPoint(new Vector3(m.x, m.z, 0f)));
			Rect rect = new Rect(loc.x - 19f, Screen.height - loc.y - 13f, 40f, 26f);
			GUI.color = MfdCyan;
			if (GUI.Button(rect, "P" + (++n).ToString("00")))
			{
				map.Minimize();
				Select(t, sub);
				break;
			}
			IReadOnlyList<GlobalPosition> wps = t.RouteWaypoints;
			if (wps != null && wps.Count > 0)
			{
				EnsureStyles();
				int start = Mathf.Clamp(t.RouteIndex, 0, wps.Count);
				for (int wi = start; wi < wps.Count; wi++)
				{
					Vector3 wm = wps[wi].AsVector3() * map.mapDisplayFactor;
					Vector2 wloc = RectTransformUtility.WorldToScreenPoint(cam, layer.TransformPoint(new Vector3(wm.x, wm.z, 0f)));
					Box(new Rect(wloc.x - 3f, Screen.height - wloc.y - 3f, 6f, 6f), new Color(MfdCyan.r, MfdCyan.g, MfdCyan.b, 0.90f));
				}
			}
		}
		GUI.color = old;
	}

	private static void EnsureStyles()
	{
		if (white == null)
		{
			white = new Texture2D(1, 1);
			white.SetPixel(0, 0, Color.white);
			white.Apply();
			torpIcon = Plugin.ResSprite("symbol_tube")?.texture;
		}
		if (lbl == null)
		{
			lbl = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
			lbl.normal.textColor = MfdWhite;
			lblBold = new GUIStyle(lbl) { fontSize = 12, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
			lblSmall = new GUIStyle(lbl) { fontSize = 10, fontStyle = FontStyle.Normal, wordWrap = false, clipping = TextClipping.Overflow };
			lblTitle = new GUIStyle(lblBold) { fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
			lblTitle.normal.textColor = MfdCyan;
			lblBadge = new GUIStyle(lblBold) { fontSize = 10, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
			lblCenter = new GUIStyle(lblBold) { fontSize = 11, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
		}
	}

	private static string ShortUnitName(Unit u, int maxLen)
	{
		string uname = u ? u.name : "TGT";
		try
		{
			if (u && u.definition != null && !string.IsNullOrEmpty(u.definition.unitName))
			{
				uname = u.definition.unitName;
			}
		}
		catch
		{
		}
		if (uname.Length > maxLen)
		{
			uname = uname.Substring(0, maxLen);
		}
		return uname;
	}

	private static void Box(Rect r, Color c)
	{
		Color old = GUI.color;
		GUI.color = c;
		GUI.DrawTexture(r, white);
		GUI.color = old;
	}

	private static void Frame(Rect r, Color c, float w)
	{
		Box(new Rect(r.x, r.y, r.width, w), c);
		Box(new Rect(r.x, r.yMax - w, r.width, w), c);
		Box(new Rect(r.x, r.y, w, r.height), c);
		Box(new Rect(r.xMax - w, r.y, w, r.height), c);
	}

	private static void DrawPanelBox(Rect r, Color accent)
	{
		Box(r, BgPanel);
		Frame(r, new Color(accent.r, accent.g, accent.b, 0.38f), 1f);
		// Corner tactical brackets
		float c = 9f;
		Box(new Rect(r.x, r.y, c, 2f), accent); Box(new Rect(r.x, r.y, 2f, c), accent);
		Box(new Rect(r.xMax - c, r.y, c, 2f), accent); Box(new Rect(r.xMax - 2f, r.y, 2f, c), accent);
		Box(new Rect(r.x, r.yMax - 2f, c, 2f), accent); Box(new Rect(r.x, r.yMax - c, 2f, c), accent);
		Box(new Rect(r.xMax - c, r.yMax - 2f, c, 2f), accent); Box(new Rect(r.xMax - 2f, r.yMax - c, 2f, c), accent);
	}

	private static bool GlassButton(Rect r, string text, bool active, bool danger, Color accent, Texture icon = null, string badge = null, Color? badgeColor = null)
	{
		Vector2 mp = Event.current.mousePosition;
		bool hover = r.Contains(mp);
		Color bg = danger
			? (hover ? new Color(0.36f, 0.09f, 0.10f, 0.98f) : BgDanger)
			: (active ? BgBtnActive : (hover ? BgBtnHover : BgBtn));
		Color brd = danger ? MfdRed : (active ? accent : (hover ? new Color(accent.r, accent.g, accent.b, 0.72f) : BorderSubtle));

		Box(r, bg);
		Frame(r, brd, 1f);
		if (active && !danger)
		{
			Box(new Rect(r.x + 1f, r.y + 3f, 3f, r.height - 6f), accent);
		}

		float x = r.x + (active ? 10f : 8f);
		if (icon != null)
		{
			Color old = GUI.color;
			GUI.color = active ? accent : MfdMuted;
			GUI.DrawTexture(new Rect(x, r.y + (r.height - 14f) * 0.5f, 18f, 14f), icon, ScaleMode.ScaleToFit);
			GUI.color = old;
			x += 23f;
		}

		if (!string.IsNullOrEmpty(badge))
		{
			float bw = Mathf.Max(26f, lblBadge.CalcSize(new GUIContent(badge)).x + 12f);
			Rect br = new Rect(r.xMax - bw - 7f, r.y + 4f, bw, r.height - 8f);
			Color bc = badgeColor ?? accent;
			Box(br, new Color(bc.r, bc.g, bc.b, 0.14f));
			Frame(br, new Color(bc.r, bc.g, bc.b, 0.85f), 1f);
			lblBadge.normal.textColor = bc;
			GUI.Label(br, badge, lblBadge);

			float textW = Mathf.Max(10f, br.x - x - 4f);
			lblBold.normal.textColor = danger ? MfdRed : (active ? MfdCyan : MfdWhite);
			GUI.Label(new Rect(x, r.y, textW, r.height), text, lblBold);
		}
		else
		{
			lblCenter.normal.textColor = danger ? MfdRed : (active ? MfdCyan : MfdWhite);
			GUI.Label(r, text, lblCenter);
		}

		return GUI.Button(r, GUIContent.none, GUIStyle.none);
	}

	private static float GlassSlider(Rect r, float orderedVal, float actualVal, float min, float max, Color accent)
	{
		Rect track = new Rect(r.x, r.y + r.height * 0.5f - 2.5f, r.width, 5f);
		Box(track, new Color(0.10f, 0.19f, 0.24f, 0.95f));
		float actualFrac = Mathf.InverseLerp(min, max, actualVal);
		Box(new Rect(track.x, track.y, track.width * actualFrac, track.height), new Color(accent.r, accent.g, accent.b, 0.55f));
		float ordFrac = Mathf.InverseLerp(min, max, orderedVal);
		float knobX = track.x + track.width * ordFrac - 3f;
		Box(new Rect(knobX, r.y + 1f, 6f, r.height - 2f), MfdWhite);
		return GUI.HorizontalSlider(r, orderedVal, min, max, GUIStyle.none, GUIStyle.none);
	}

	private void OnGUI()
	{
		if (DynamicMap.mapMaximized)
		{
			leftPanelRect = Rect.zero;
			rightPanelRect = Rect.zero;
			bottomBarRect = Rect.zero;
			MapLinks();
			return;
		}
		if (!Plugin.IsLocalLeviathan(out SubController sub) || Blocked)
		{
			leftPanelRect = Rect.zero;
			rightPanelRect = Rect.zero;
			bottomBarRect = Rect.zero;
			return;
		}
		EnsureStyles();
		float W = Screen.width;
		float H = Screen.height;

		var own = new List<Torpedo>();
		for (int i = 0; i < live.Count; i++)
		{
			if (Owned(live[i], sub))
			{
				own.Add(live[i]);
			}
		}

		if (!Active)
		{
			rightPanelRect = Rect.zero;
			bottomBarRect = Rect.zero;
			if (own.Count > 0)
			{
				DrawLeftPanel(sub, own, W, H, inSub: true);
			}
			else
			{
				leftPanelRect = Rect.zero;
			}
			return;
		}

		DrawOpticalOverlay(W, H);
		DrawLeftPanel(Ship, own, W, H, inSub: false);
		DrawRightPanel(W, H);
		DrawBottomBar(W, H);
	}

	private void DrawOpticalOverlay(float W, float H)
	{
		Color brk = new Color(MfdWhite.r, MfdWhite.g, MfdWhite.b, 0.45f);
		float m = 22f;
		float bl = 24f;
		Box(new Rect(m, m, bl, 1.5f), brk); Box(new Rect(m, m, 1.5f, bl), brk);
		Box(new Rect(W - m - bl, m, bl, 1.5f), brk); Box(new Rect(W - m - 1.5f, m, 1.5f, bl), brk);
		Box(new Rect(m, H - m - 1.5f, bl, 1.5f), brk); Box(new Rect(m, H - m - bl, 1.5f, bl), brk);
		Box(new Rect(W - m - bl, H - m - 1.5f, bl, 1.5f), brk); Box(new Rect(W - m - 1.5f, H - m - bl, 1.5f, bl), brk);

		float cx = W * 0.5f;
		float cy = H * 0.5f;
		Color ret = new Color(MfdCyan.r, MfdCyan.g, MfdCyan.b, 0.80f);
		Box(new Rect(cx - 20f, cy - 0.75f, 11f, 1.5f), ret);
		Box(new Rect(cx + 9f, cy - 0.75f, 11f, 1.5f), ret);
		Box(new Rect(cx - 0.75f, cy - 20f, 1.5f, 11f), ret);
		Box(new Rect(cx - 0.75f, cy + 9f, 1.5f, 11f), ret);

		if (!lens)
		{
			return;
		}

		Unit locked = View.LockedTarget;
		IReadOnlyList<GlobalPosition> wps = View.RouteWaypoints;
		if (wps != null && wps.Count > 0)
		{
			int start = Mathf.Clamp(View.RouteIndex, 0, wps.Count);
			int shown = 0;
			for (int wi = start; wi < wps.Count && shown < 8; wi++)
			{
				Vector3 wpLocal = wps[wi].ToLocalPosition();
				wpLocal.y = Datum.LocalSeaY - View.EffectiveDepth;
				Vector3 sp = lens.WorldToScreenPoint(wpLocal);
				if (sp.z <= 1f)
				{
					continue;
				}
				float sx = sp.x;
				float sy = H - sp.y;
				if (sx < 24f || sx > W - 24f || sy < 24f || sy > H - 118f)
				{
					continue;
				}
				Color wpCol = new Color(MfdCyan.r, MfdCyan.g, MfdCyan.b, 0.72f);
				Frame(new Rect(sx - 5f, sy - 5f, 10f, 10f), wpCol, 1.2f);
				lblSmall.normal.textColor = wpCol;
				GUI.Label(new Rect(sx + 8f, sy - 8f, 48f, 16f), $"WP{wi + 1}", lblSmall);
				shown++;
			}
		}
		int drawn = 0;
		for (int i = 0; i < detectedCache.Count && drawn < 10; i++)
		{
			Unit u = detectedCache[i].u;
			if (!u || u.disabled || u == locked)
			{
				continue;
			}
			Vector3 sp = lens.WorldToScreenPoint(u.transform.position);
			if (sp.z <= 1f)
			{
				continue;
			}
			float sx = sp.x;
			float sy = H - sp.y;
			if (sx < 20f || sx > W - 20f || sy < 20f || sy > H - 110f)
			{
				continue;
			}
			Frame(new Rect(sx - 7f, sy - 7f, 14f, 14f), MfdAmber, 1.3f);
			lblSmall.normal.textColor = MfdAmber;
			float distKm = detectedCache[i].dist * 0.001f;
			GUI.Label(new Rect(sx + 10f, sy - 9f, 160f, 18f), $"{ShortUnitName(u, 12)} {distKm:F1}km", lblSmall);
			drawn++;
		}

		if (locked && !locked.disabled)
		{
			Vector3 sp = lens.WorldToScreenPoint(locked.transform.position);
			if (sp.z > 0.5f)
			{
				float sx = Mathf.Clamp(sp.x, 30f, W - 30f);
				float sy = Mathf.Clamp(H - sp.y, 30f, H - 118f);
				Rect br = new Rect(sx - 13f, sy - 13f, 26f, 26f);
				Frame(br, MfdCyan, 2.0f);
				Box(new Rect(br.x - 4f, br.y - 4f, 7f, 2f), MfdCyan);
				Box(new Rect(br.x - 4f, br.y - 4f, 2f, 7f), MfdCyan);
				Box(new Rect(br.xMax - 3f, br.y - 4f, 7f, 2f), MfdCyan);
				Box(new Rect(br.xMax + 2f, br.y - 4f, 2f, 7f), MfdCyan);
				Box(new Rect(br.x - 4f, br.yMax + 2f, 7f, 2f), MfdCyan);
				Box(new Rect(br.x - 4f, br.yMax - 3f, 2f, 7f), MfdCyan);
				Box(new Rect(br.xMax - 3f, br.yMax + 2f, 7f, 2f), MfdCyan);
				Box(new Rect(br.xMax + 2f, br.yMax - 3f, 2f, 7f), MfdCyan);

				float distM = Vector3.Distance(View.transform.position, locked.transform.position);
				float distKm = distM * 0.001f;
				string etaTxt = View.Loitering ? "HOLD" : $"ETA {(distM / Mathf.Max(2f, View.SpeedKnots / 1.943844f)):F0}s";
				lblBold.normal.textColor = MfdCyan;
				GUI.Label(new Rect(sx + 18f, sy - 10f, 250f, 20f), $"LOCKED: {ShortUnitName(locked, 14)}  {distKm:F1}km  {etaTxt}", lblBold);
			}
		}
	}

	private void DrawLeftPanel(SubController sub, List<Torpedo> own, float W, float H, bool inSub)
	{
		if (subIcon == null && sub != null)
		{
			subIcon = Plugin.ResSprite("h_" + sub.Profile.id)?.texture;
		}
		int rows = (inSub ? 0 : 1) + own.Count;
		float fw = 256f;
		float hintH = inSub ? 18f : 0f;
		float fh = 32f + rows * 35f + hintH + 10f;
		float fx = 16f;
		float fy = H * 0.5f - fh * 0.5f;
		leftPanelRect = new Rect(fx, fy, fw, fh);

		DrawPanelBox(leftPanelRect, MfdCyan);

		lblTitle.normal.textColor = MfdCyan;
		GUI.Label(new Rect(fx + 12f, fy + 6f, 160f, 18f), "POSEIDON CONTROL", lblTitle);
		if (subIcon != null)
		{
			Color old = GUI.color;
			GUI.color = new Color(MfdCyan.r, MfdCyan.g, MfdCyan.b, 0.55f);
			GUI.DrawTexture(new Rect(fx + 190f, fy + 7f, 44f, 15f), subIcon, ScaleMode.ScaleToFit);
			GUI.color = old;
		}
		Box(new Rect(fx + 12f, fy + 25f, fw - 24f, 1.5f), new Color(MfdCyan.r, MfdCyan.g, MfdCyan.b, 0.85f));

		float y = fy + 32f;
		if (!inSub)
		{
			if (GlassButton(new Rect(fx + 10f, y, fw - 20f, 30f), "RETURN TO SUB", active: false, danger: false, MfdCyan, icon: null, badge: "Y", badgeColor: MfdCyan))
			{
				Leave();
				return;
			}
			y += 35f;
		}

		for (int i = 0; i < own.Count; i++)
		{
			Torpedo p = own[i];
			string badge = p.RoutePlanning ? "CALC" : (p.Loitering ? "HOLD" : (p.Manual ? "MAN" : "AUTO"));
			Color bCol = p.RoutePlanning ? MfdAmber : (p.Loitering ? MfdAmber : (p.Manual ? MfdCyan : MfdGreen));
			string label = $"P{i + 1:00}  {p.SpeedKnots:0}KT  {p.CurrentDepth:0}M";
			Rect btnR = new Rect(fx + 10f, y, fw - 20f, 30f);
			if (GlassButton(btnR, label, active: (!inSub && p == View), danger: false, MfdCyan, icon: torpIcon, badge: badge, badgeColor: bCol))
			{
				Select(p, sub);
			}
			y += 35f;
		}

		if (inSub)
		{
			lblSmall.normal.textColor = MfdMuted;
			GUI.Label(new Rect(fx + 12f, y - 1f, fw - 24f, 16f), "HOLD ALT TO CLICK  •  Y LINK", lblSmall);
		}
	}

	private void DrawRightPanel(float W, float H)
	{
		int tgtCount = Mathf.Min(5, detectedCache.Count);
		Unit locked = View.LockedTarget;
		bool hasLock = locked && !locked.disabled;
		if (tgtCount == 0 && !hasLock)
		{
			rightPanelRect = Rect.zero;
			return;
		}
		float mw = 224f;
		float mh = 32f + tgtCount * 28f + (hasLock ? 28f : 0f) + 8f;
		float mx = W - mw - 16f;
		float my = 28f;
		rightPanelRect = new Rect(mx, my, mw, mh);

		DrawPanelBox(rightPanelRect, hasLock ? MfdCyan : MfdAmber);
		lblTitle.normal.textColor = hasLock ? MfdCyan : MfdAmber;
		GUI.Label(new Rect(mx + 12f, my + 6f, mw - 24f, 18f), "SELECTED TARGETS", lblTitle);
		Box(new Rect(mx + 12f, my + 25f, mw - 24f, 1.5f), new Color((hasLock ? MfdCyan : MfdAmber).r, (hasLock ? MfdCyan : MfdAmber).g, (hasLock ? MfdCyan : MfdAmber).b, 0.85f));

		float ty = my + 32f;
		for (int i = 0; i < tgtCount; i++)
		{
			var item = detectedCache[i];
			bool isLocked = item.u == locked;
			float dKm = item.dist * 0.001f;
			if (GlassButton(new Rect(mx + 10f, ty, mw - 20f, 24f), ShortUnitName(item.u, 13), active: isLocked, danger: false, MfdCyan, icon: null, badge: $"{dKm:F1}km", badgeColor: isLocked ? MfdCyan : MfdAmber))
			{
				View.LockTarget(item.u);
			}
			ty += 28f;
		}
		if (hasLock)
		{
			if (GlassButton(new Rect(mx + 10f, ty, mw - 20f, 24f), "CLEAR LOCK", active: false, danger: false, MfdAmber))
			{
				View.ClearTarget();
			}
		}
	}

	private void DrawBottomBar(float W, float H)
	{
		float pw = 680f;
		float ph = 102f;
		float px = (W - pw) * 0.5f;
		float py = H - ph - 12f;
		bottomBarRect = new Rect(px, py, pw, ph);

		DrawPanelBox(bottomBarRect, MfdCyan);

		// Row 1: Telemetry
		lblTitle.normal.textColor = (View.RoutePlanning || View.Loitering) ? MfdAmber : MfdCyan;
		string state = View.RoutePlanning
			? $"PLOTTING ROUTE {View.RouteProgress * 100f:0}%"
			: (View.Loitering
				? "HOLD"
				: (View.Manual
					? "MANUAL"
					: (View.RouteCount > 0 && View.RouteIndex < View.RouteCount
						? $"AUTO • WP {View.RouteIndex + 1}/{View.RouteCount}"
						: "AUTO")));
		string topLine = $"{(nose ? "FPV" : "3RD")}  •  {View.Label}  •  {state}  •  {View.SpeedKnots:0} KT  •  {View.CurrentDepth:0.0} M  •  HDG {View.HeadingDeg:000}°";
		GUI.Label(new Rect(px + 14f, py + 7f, pw - 28f, 18f), topLine, lblTitle);

		// Row 2: Two-layer Speed & Dynamic Seabed Depth Sliders side-by-side
		float halfW = (pw - 44f) * 0.5f;
		float maxKt = Mathf.Round(View.MaxSpeed * 1.943844f);
		lblSmall.normal.textColor = MfdMuted;
		GUI.Label(new Rect(px + 14f, py + 27f, halfW, 16f), $"SPEED  {View.SpeedKnots:0} / {View.OrderedKnots:0} KT", lblSmall);
		float newKt = GlassSlider(new Rect(px + 14f, py + 43f, halfW, 15f), View.OrderedKnots, View.SpeedKnots, 0f, maxKt, MfdCyan);
		if (Mathf.Abs(newKt - View.OrderedKnots) > 0.25f)
		{
			View.OrderSpeedKnots(newKt);
		}

		float dx = px + 30f + halfW;
		float maxD = Mathf.Max(12f, dispMaxDepth);
		GUI.Label(new Rect(dx, py + 27f, halfW, 16f), $"DEPTH  {View.CurrentDepth:0} / {View.Ordered:0} M   (MAX {maxD:0} M)", lblSmall);
		float shownOrd = Mathf.Clamp(View.Ordered, 2f, maxD);
		Rect dSliderRect = new Rect(dx, py + 43f, halfW, 15f);
		bool prevChanged = GUI.changed;
		GUI.changed = false;
		float newD = GlassSlider(dSliderRect, shownOrd, View.CurrentDepth, 2f, maxD, MfdCyan);
		if (GUI.changed && Mathf.Abs(newD - shownOrd) > 0.25f)
		{
			View.OrderDepth(newD);
		}
		GUI.changed = prevChanged;

		// Row 3: 4 crisp minimal buttons
		float by = py + 64f;
		float bw = (pw - 28f - 24f) / 4f;
		if (GlassButton(new Rect(px + 14f, by, bw, 28f), nose ? "FPV" : "3RD", active: nose, danger: false, MfdCyan, icon: null, badge: "I", badgeColor: MfdCyan))
		{
			nose = !nose;
			pan = 0f;
			tilt = 0f;
			if (!nose) InitOrbit(View);
		}
		if (GlassButton(new Rect(px + 22f + bw, by, bw, 28f), View.Manual ? "MANUAL" : "AUTO", active: !View.Manual, danger: false, MfdGreen, icon: null, badge: "O", badgeColor: View.Manual ? MfdCyan : MfdGreen))
		{
			View.SwitchMode();
		}
		if (GlassButton(new Rect(px + 30f + bw * 2f, by, bw, 28f), View.Loitering ? "RESUME" : "HOLD POS", active: View.Loitering, danger: false, MfdAmber, icon: null, badge: "H", badgeColor: MfdAmber))
		{
			View.ToggleHold();
		}
		if (GlassButton(new Rect(px + 38f + bw * 3f, by, bw, 28f), detonateArmed ? "CONFIRM!" : "DETONATE", active: false, danger: true, MfdRed))
		{
			if (!detonateArmed)
			{
				detonateArmed = true;
				detonateArmUntil = Time.unscaledTime + 5f;
			}
			else
			{
				detonateArmed = false;
				View.ManualDetonate();
			}
		}
	}
}
