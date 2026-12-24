using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public static class ProjectileCam
{
	private static Camera cam;

	private static RenderTexture rt;

	private static Missile follow;

	private static float followLost;

	private static Vector3 expectAt;

	private static float expectUntil;

	private static bool expectTorp;

	private static Material[] mats;

	private static Texture[] orig;

	private static bool showing;

	private static string label = "";

	private static int mode = 0;

	private static readonly string[] Modes = new string[1] { "CHASE" };

	private static readonly List<Missile> flying = new List<Missile>();

	private static Material lineMat;

	private static byte[] font;

	private static void Prune()
	{
		flying.RemoveAll((Missile m) => (Object)(object)m == (Object)null || ((Unit)m).disabled || !((Component)m).gameObject.activeInHierarchy);
	}

	public static void Cycle(int d)
	{
		Prune();
		if (flying.Count == 0)
		{
			Plugin.Report("WEAPON CAM: no weapon in flight", 1.5f);
			return;
		}
		int num = (((Object)(object)follow != (Object)null) ? flying.IndexOf(follow) : (-1));
		num = (((num >= 0) ? (num + d) : 0) % flying.Count + flying.Count) % flying.Count;
		follow = flying[num];
		label = (((Object)(object)((Unit)follow).definition != (Object)null) ? ((Unit)follow).definition.unitName : "WEAPON");
	}

	public static void Expect(SubController s, Vector3 at, bool torp)
	{
		expectAt = at;
		expectUntil = Time.time + 2.5f;
		expectTorp = torp;
	}

	private static void Bind()
	{
		if (mats != null)
		{
			return;
		}
		Pack pack = Plugin.pack;
		if (pack == null)
		{
			mats = new Material[0];
			return;
		}
		List<Material> list = new List<Material>();
		for (int i = 0; i < pack.mats.Count; i++)
		{
			if (pack.mats[i].name == "HC8_life_support")
			{
				list.Add(pack.GetMat(i));
			}
		}
		mats = list.ToArray();
		orig = new Texture[mats.Length];
		for (int j = 0; j < mats.Length; j++)
		{
			orig[j] = mats[j].GetTexture("_BaseMap");
		}
	}

	private static void Show(bool on)
	{
		if (on != showing)
		{
			showing = on;
			Bind();
			for (int i = 0; i < mats.Length; i++)
			{
				Texture val = (Texture)(on ? ((object)rt) : ((object)orig[i]));
				mats[i].SetTexture("_BaseMap", val);
				mats[i].SetTexture("_MainTex", val);
				mats[i].SetTexture("_EmissionMap", val);
			}
			if ((Object)(object)cam != (Object)null)
			{
				((Behaviour)cam).enabled = on;
			}
		}
	}

	private static void Overlay(ScriptableRenderContext ctx, Camera c)
	{
		if ((Object)(object)c != (Object)(object)cam || (Object)(object)follow == (Object)null || (Object)(object)rt == (Object)null)
		{
			return;
		}
		try
		{
			if ((Object)(object)lineMat == (Object)null)
			{
				lineMat = new Material(Shader.Find("Hidden/Internal-Colored"))
				{
					hideFlags = (HideFlags)61
				};
				lineMat.SetInt("_ZTest", 8);
				lineMat.SetInt("_ZWrite", 0);
				lineMat.SetInt("_Cull", 0);
			}
			if (font == null)
			{
				using Stream stream = typeof(Plugin).Assembly.GetManifestResourceStream("Akula941.font8x14.bin");
				font = new byte[stream.Length];
				stream.Read(font, 0, font.Length);
			}
			RenderTexture active = RenderTexture.active;
			RenderTexture.active = rt;
			GL.PushMatrix();
			GL.LoadPixelMatrix(0f, (float)((Texture)rt).width, (float)((Texture)rt).height, 0f);
			lineMat.SetPass(0);
			Rigidbody component = ((Component)follow).GetComponent<Rigidbody>();
			float num;
			if (!((Object)(object)component != (Object)null))
			{
				num = 0f;
			}
			else
			{
				Vector3 velocity = component.velocity;
				num = velocity.magnitude;
			}
			float num2 = num;
			bool flag = (Object)(object)((Component)follow).GetComponent<Torpedo>() != (Object)null;
			Unit val = null;
			try
			{
				val = R.Get<Unit>(follow, "target");
			}
			catch
			{
			}
			Color c2 = new Color(0.35f, 1f, 0.6f, 1f);
			Color c3 = new Color(1f, 0.55f, 0.1f, 1f);
			float localSeaY = Datum.LocalSeaY;
			float y = ((Component)follow).transform.position.y;
			Text(8, 6, label.ToUpperInvariant(), c2, 2);
			Prune();
			int num3 = flying.IndexOf(follow);
			if (flying.Count > 0)
			{
				string text = $"{num3 + 1}/{flying.Count}";
				Text(((Texture)rt).width - 8 - text.Length * 16, 40, text, c3, 2);
			}
			Text(8, 40, flag ? $"SPD {num2 * 1.944f:F0} kn" : $"SPD {num2:F0} m/s  M {num2 / 340f:F2}", c2, 2);
			Text(8, 72, flag ? $"DEPTH {Mathf.Max(0f, localSeaY - y):F0} m" : $"ALT {y - localSeaY:F0} m", c2, 2);
			if ((Object)(object)val != (Object)null && !val.disabled)
			{
				Vector3 position = ((Component)val).transform.position;
				float num4 = Vector3.Distance(position, ((Component)follow).transform.position);
				Text(8, ((Texture)rt).height - 58, "RNG " + ((num4 > 2000f) ? ((num4 / 1000f).ToString("F1") + " km") : (num4.ToString("F0") + " m")), c3, 2);
				Text(8, ((Texture)rt).height - 30, $"TGO {((num2 > 1f) ? (num4 / num2) : 0f):F0} s", c3, 2);
				Vector3 val2 = cam.WorldToScreenPoint(position);
				if (val2.z > 0f)
				{
					float x = val2.x;
					float num5 = (float)((Texture)rt).height - val2.y;
					float num6 = Mathf.Clamp(4000f / Mathf.Max(50f, val2.z), 10f, 90f);
					Box(x - num6, num5 - num6, num6 * 2f, num6 * 2f, c3, 3f);
					Text((int)(x - num6), (int)(num5 + num6 + 4f), val.unitName ?? "TGT", c3, 1);
				}
			}
			else
			{
				Text(8, ((Texture)rt).height - 30, "NO TARGET", c3, 2);
			}
			GL.PopMatrix();
			RenderTexture.active = active;
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("weapon cam overlay " + ex.Message);
		}
	}

	private static void Quad(float x, float y, float w, float h)
	{
		GL.Vertex3(x, y, 0f);
		GL.Vertex3(x + w, y, 0f);
		GL.Vertex3(x + w, y + h, 0f);
		GL.Vertex3(x, y + h, 0f);
	}

	private static void Box(float x, float y, float w, float h, Color c, float t)
	{
		GL.Begin(7);
		GL.Color(c);
		Quad(x, y, w, t);
		Quad(x, y + h - t, w, t);
		Quad(x, y, t, h);
		Quad(x + w - t, y, t, h);
		GL.End();
	}

	private static void Text(int x, int y, string s, Color c, int sc)
	{
		if (string.IsNullOrEmpty(s) || font == null)
		{
			return;
		}
		GL.Begin(7);
		GL.Color(new Color(0f, 0f, 0f, 0.6f));
		Quad(x - 3, y - 2, s.Length * 8 * sc + 6, 14 * sc + 4);
		GL.Color(c);
		int num = x;
		for (int i = 0; i < s.Length; i++)
		{
			int num2 = s[i] - 32;
			if (num2 < 0 || num2 >= 95)
			{
				num2 = 31;
			}
			for (int j = 0; j < 14; j++)
			{
				byte b = font[num2 * 14 + j];
				if (b == 0)
				{
					continue;
				}
				for (int k = 0; k < 8; k++)
				{
					if ((b & (1 << k)) != 0)
					{
						Quad(num + k * sc, y + j * sc, sc, sc);
					}
				}
			}
			num += 8 * sc;
		}
		GL.End();
	}

	private static void Make()
	{
		if (!((Object)(object)cam != (Object)null))
		{
			RenderPipelineManager.endCameraRendering += Overlay;
			rt = new RenderTexture(512, 384, 16)
			{
				name = "AK_weaponcam"
			};
			rt.Create();
			GameObject val = new GameObject("AK_weapon_camera");
			Object.DontDestroyOnLoad((Object)val);
			cam = val.AddComponent<Camera>();
			cam.targetTexture = rt;
			cam.fieldOfView = 45f;
			cam.nearClipPlane = 0.5f;
			cam.farClipPlane = 30000f;
			((Behaviour)cam).enabled = false;
			cam.depth = -10f;
		}
	}

	private static bool IsTracked(Missile m)
	{
		try
		{
			if ((Object)(object)((Component)m).GetComponent<AtlasBooster>() != (Object)null || (Object)(object)((Component)m).GetComponent<Torpedo>() != (Object)null)
			{
				return true;
			}
			UnitDefinition definition = ((Unit)m).definition;
			return (Object)(object)definition != (Object)null && definition.jsonKey != null && definition.jsonKey.StartsWith("LV_");
		}
		catch
		{
			return false;
		}
	}

	public static void Drive(SubController s)
	{
		try
		{
			Vector3 val4;
			if (Time.time < expectUntil)
			{
				float num = 6400f;
				Missile val = null;
				Missile val2 = follow;
				follow = null;
				Missile[] array = Object.FindObjectsOfType<Missile>();
				foreach (Missile val3 in array)
				{
					if (!((Object)(object)val3 == (Object)null) && !((Unit)val3).disabled && IsTracked(val3) && !flying.Contains(val3))
					{
						val4 = ((Component)val3).transform.position - expectAt;
						float sqrMagnitude = val4.sqrMagnitude;
						if (sqrMagnitude < num)
						{
							num = sqrMagnitude;
							val = val3;
						}
					}
				}
				follow = val ?? val2;
				if ((Object)(object)val != (Object)null)
				{
					expectUntil = 0f;
					Make();
					label = (((Object)(object)((Unit)follow).definition != (Object)null) ? ((Unit)follow).definition.unitName : "WEAPON");
					if (!flying.Contains(follow))
					{
						flying.Add(follow);
					}
				}
			}
			if ((Object)(object)follow != (Object)null && (((Unit)follow).disabled || !((Component)follow).gameObject.activeInHierarchy))
			{
				Prune();
				follow = ((flying.Count > 0) ? flying[flying.Count - 1] : null);
				if ((Object)(object)follow != (Object)null)
				{
					label = (((Object)(object)((Unit)follow).definition != (Object)null) ? ((Unit)follow).definition.unitName : "WEAPON");
				}
				else
				{
					followLost = Time.time + 3f;
				}
			}
			Transform transform;
			Vector3 val5;
			if ((Object)(object)follow != (Object)null)
			{
				transform = ((Component)follow).transform;
				Rigidbody component = ((Component)follow).GetComponent<Rigidbody>();
				if ((Object)(object)component != (Object)null)
				{
					val4 = component.velocity;
					if (val4.sqrMagnitude > 4f)
					{
						val4 = component.velocity;
						val5 = val4.normalized;
						goto IL_0227;
					}
				}
				val5 = transform.forward;
				goto IL_0227;
			}
			if (Time.time > followLost)
			{
				Show(on: false);
			}
			return;
			IL_0227:
			Vector3 val6 = val5;
			float num2 = (((Object)(object)((Component)follow).GetComponent<Torpedo>() != (Object)null) ? 14f : 28f);
			Unit val7 = null;
			try
			{
				val7 = R.Get<Unit>(follow, "target");
			}
			catch
			{
			}
			Vector3 val8 = Vector3.Cross(Vector3.up, val6);
			if (val8.sqrMagnitude < 0.001f)
			{
				val8 = Vector3.right;
			}
			val8.Normalize();
			switch (mode)
			{
			case 1:
				cam.fieldOfView = 30f;
				((Component)cam).transform.position = transform.position + val6 * 4f;
				((Component)cam).transform.rotation = Quaternion.LookRotation(((Object)(object)val7 != (Object)null) ? (((Component)val7).transform.position - ((Component)cam).transform.position) : val6, Vector3.up);
				break;
			case 2:
				cam.fieldOfView = 45f;
				((Component)cam).transform.position = Vector3.Lerp(((Component)cam).transform.position, transform.position + val8 * (num2 * 1.3f) + Vector3.up * 3f, 0.5f);
				((Component)cam).transform.rotation = Quaternion.LookRotation(transform.position - ((Component)cam).transform.position, Vector3.up);
				break;
			case 3:
				cam.fieldOfView = 40f;
				if ((Object)(object)val7 != (Object)null)
				{
					Vector3 position = ((Component)val7).transform.position;
					val4 = Vector3.ProjectOnPlane(position - transform.position, Vector3.up);
					Vector3 normalized = val4.normalized;
					((Component)cam).transform.position = position + normalized * 120f + Vector3.up * 45f;
					((Component)cam).transform.rotation = Quaternion.LookRotation(transform.position - ((Component)cam).transform.position, Vector3.up);
					break;
				}
				goto default;
			default:
				cam.fieldOfView = 45f;
				((Component)cam).transform.position = Vector3.Lerp(((Component)cam).transform.position, transform.position - val6 * num2 + Vector3.up * (num2 * 0.25f), 0.5f);
				((Component)cam).transform.rotation = Quaternion.LookRotation(transform.position + val6 * 20f - ((Component)cam).transform.position, Vector3.up);
				break;
			}
			Show(on: true);
		}
		catch (Exception ex)
		{
			Plugin.WarnOnce("weapon cam " + ex.Message);
		}
	}
}
