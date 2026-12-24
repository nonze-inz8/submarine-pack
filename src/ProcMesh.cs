using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Akula941;

public static class ProcMesh
{
	public enum Style
	{
		Rocket,
		Sam,
		Cruise,
		Shorad,
		Shell,
		Slbm,
		MirvRv,
		CruiseKalibr,
		AntiShipOniks,
		HeavyAntiShipGranit,
		HypersonicZircon,
		TacticalBallistic,
		SamLong,
		SamDualStage,
		SamMedium,
		SamIrShort,
		LoiterPiranha,
		LoiterLancet,
		TorpFast,
		TorpHeavy,
		TorpShkval,
		TorpPoseidon
	}

	public class Fin
	{
		public float rootA;

		public float rootB;

		public float tipA;

		public float tipB;

		public float r0;

		public float span;

		public int count = 4;

		public float phase = 0.5f;
	}

	public class Shape
	{
		public List<Vector2> prof = new List<Vector2>();

		public List<int> acc = new List<int>();

		public int accentFrom = 9999;

		public List<Fin> fins = new List<Fin>();

		public float L;

		public float D;

		public bool cleanBody;

		public bool hasTwinBoosters;

		public bool hasScramjetDuct;

		public bool hasShroudRing;

		public bool hasTwinShroudRing;

		public bool hasNozzleCluster;

		public bool hasVTail;

		public bool hasDorsalSpine;

		public bool hasGimbalBall;

		public bool hasChines;
	}

	private static Shader lit;

	private static readonly Dictionary<string, Texture2D> weaponTexCache = new Dictionary<string, Texture2D>();

	private static void P(Shape s, float z, float r, bool accent = false)
	{
		s.prof.Add(new Vector2(z, Mathf.Max(0.001f, r)));
		s.acc.Add(accent ? 1 : 0);
	}

	private static void PD(Shape s, float z, float r)
	{
		s.prof.Add(new Vector2(z, Mathf.Max(0.001f, r)));
		s.acc.Add(2);
	}

	private static void Band(Shape s, float z, float r, float w, float h = 0.012f)
	{
		P(s, z, r);
		P(s, z, r * (1f + h), accent: true);
		P(s, z + w, r * (1f + h), accent: true);
		P(s, z + w, r, accent: true);
	}

	public static Shape MakeShape(float L, float D, Style st)
	{
		Shape s = new Shape
		{
			L = L,
			D = D
		};
		float r = D * 0.5f;
		float z0 = (0f - L) * 0.5f;
		float z1 = L * 0.5f;

		// Tail nozzle base (except torpedoes/UAVs which override or taper cleanly)
		bool isTorp = st == Style.TorpFast || st == Style.TorpHeavy || st == Style.TorpShkval || st == Style.TorpPoseidon;
		bool isUav = st == Style.LoiterPiranha || st == Style.LoiterLancet;
		if (isTorp)
		{
			PD(s, z0, 0.001f);
			PD(s, z0 + 0.015f * L, r * 0.25f);
			P(s, z0 + 0.06f * L, r * 0.42f, accent: true);
		}
		else if (isUav)
		{
			PD(s, z0, 0.001f);
			PD(s, z0 + 0.02f * L, r * 0.42f);
			P(s, z0 + 0.06f * L, r * 0.68f);
		}
		else
		{
			PD(s, z0 + 0.03f * L, 0.001f);
			PD(s, z0 + 0.012f * L, r * 0.35f);
			PD(s, z0, r * 0.62f);
			PD(s, z0 + 0.004f * L, r * 0.86f);
			P(s, z0 + 0.012f * L, r * 0.97f, accent: true);
			P(s, z0 + 0.025f * L, r);
		}

		float finBaseR = r;
		switch (st)
		{
		case Style.CruiseKalibr:
		{
			s.cleanBody = true;
			s.hasDorsalSpine = true;
			P(s, z0 + 0.03f * L, r * 0.84f, accent: true);
			P(s, z0 + 0.09f * L, r);
			Band(s, z0 + 0.14f * L, r, 0.01f * L);
			Band(s, z0 + 0.48f * L, r, 0.008f * L, 0.008f);
			Band(s, z0 + 0.78f * L, r, 0.008f * L, 0.01f);
			float noseZ = z1 - 0.16f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 14; i++)
			{
				float u = (float)i / 14f;
				float nr = r * Mathf.Sqrt(Mathf.Max(0.001f, 1f - Mathf.Pow(u, 1.9f)));
				P(s, noseZ + u * 0.16f * L, Mathf.Max(0.001f, nr), i > 11);
			}
			break;
		}
		case Style.AntiShipOniks:
		case Style.Cruise:
		{
			s.cleanBody = true;
			s.hasDorsalSpine = true;
			P(s, z0 + 0.04f * L, r * 0.82f, accent: true);
			P(s, z0 + 0.10f * L, r);
			Band(s, z0 + 0.16f * L, r, 0.01f * L);
			Band(s, z0 + 0.56f * L, r, 0.008f * L, 0.008f);
			// Axisymmetric supersonic ramjet nose cowl + protruding shock cone spike
			float cowlZ = z1 - 0.19f * L;
			P(s, cowlZ, r);
			P(s, z1 - 0.03f * L, r * 0.90f);
			P(s, z1 - 0.005f * L, r * 0.86f, accent: true);
			PD(s, z1 - 0.01f * L, r * 0.72f);
			PD(s, z1 - 0.06f * L, r * 0.56f);
			P(s, z1 - 0.055f * L, r * 0.40f, accent: true);
			for (int i = 1; i <= 8; i++)
			{
				float u = (float)i / 8f;
				P(s, z1 - 0.055f * L + u * 0.095f * L, r * 0.40f * (1f - u * 0.98f), accent: true);
			}
			break;
		}
		case Style.HeavyAntiShipGranit:
		{
			s.cleanBody = true;
			s.hasTwinBoosters = true;
			s.hasScramjetDuct = true;
			P(s, z0 + 0.04f * L, r * 0.92f, accent: true);
			P(s, z0 + 0.10f * L, r * 1.04f);
			Band(s, z0 + 0.22f * L, r * 1.04f, 0.012f * L);
			Band(s, z0 + 0.58f * L, r * 1.04f, 0.012f * L);
			float noseZ = z1 - 0.19f * L;
			P(s, noseZ, r * 1.04f);
			for (int i = 1; i <= 12; i++)
			{
				float u = (float)i / 12f;
				float nr = r * 1.04f * Mathf.Pow(Mathf.Max(0.001f, 1f - Mathf.Pow(u, 2.0f)), 0.48f);
				P(s, noseZ + u * 0.19f * L, Mathf.Max(0.001f, nr), i > 8);
			}
			break;
		}
		case Style.HypersonicZircon:
		{
			s.cleanBody = true;
			s.hasScramjetDuct = true;
			s.hasChines = true;
			P(s, z0 + 0.04f * L, r * 0.88f, accent: true);
			P(s, z0 + 0.11f * L, r);
			Band(s, z0 + 0.18f * L, r, 0.012f * L, 0.015f);
			Band(s, z0 + 0.54f * L, r, 0.01f * L, 0.012f);
			float noseZ = z1 - 0.24f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 14; i++)
			{
				float u = (float)i / 14f;
				float nr = r * Mathf.Pow(1f - u * 0.97f, 0.72f);
				P(s, noseZ + u * 0.24f * L, nr, i > 9);
			}
			break;
		}
		case Style.TacticalBallistic:
		case Style.Rocket:
		{
			s.cleanBody = true;
			Band(s, z0 + 0.10f * L, r, 0.015f * L, 0.018f);
			Band(s, z0 + 0.38f * L, r, 0.012f * L, 0.014f);
			Band(s, z0 + 0.68f * L, r, 0.012f * L, 0.016f);
			float noseZ = z1 - 0.22f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 14; i++)
			{
				float u = (float)i / 14f;
				float nr = r * (1f - u * 0.96f) * Mathf.Sqrt(1f - 0.25f * u * u);
				P(s, noseZ + u * 0.22f * L, Mathf.Max(0.001f, nr), i > 9);
			}
			break;
		}
		case Style.SamLong:
		case Style.Sam:
		{
			s.cleanBody = true;
			Band(s, z0 + 0.16f * L, r, 0.01f * L);
			Band(s, z0 + 0.52f * L, r, 0.008f * L, 0.008f);
			float noseZ = z1 - 0.20f * L;
			P(s, noseZ - 0.02f * L, r);
			P(s, noseZ, r * 1.015f, accent: true);
			for (int i = 1; i <= 14; i++)
			{
				float u = (float)i / 14f;
				P(s, noseZ + u * 0.20f * L, r * Mathf.Pow(1f - u * u, 0.60f), accent: true);
			}
			break;
		}
		case Style.SamDualStage:
		{
			s.cleanBody = true;
			float boosterEnd = z0 + 0.36f * L;
			Band(s, z0 + 0.10f * L, r, 0.012f * L);
			P(s, boosterEnd, r);
			P(s, boosterEnd + 0.02f * L, r * 0.78f, accent: true);
			float rUp = r * 0.76f;
			finBaseR = rUp;
			Band(s, boosterEnd + 0.03f * L, rUp, 0.015f * L);
			Band(s, z0 + 0.66f * L, rUp, 0.008f * L, 0.01f);
			float noseZ = z1 - 0.18f * L;
			P(s, noseZ, rUp);
			for (int i = 1; i <= 12; i++)
			{
				float u = (float)i / 12f;
				P(s, noseZ + u * 0.18f * L, rUp * Mathf.Pow(1f - u * u, 0.62f), accent: true);
			}
			break;
		}
		case Style.SamMedium:
		{
			s.cleanBody = true;
			Band(s, z0 + 0.14f * L, r, 0.01f * L);
			Band(s, z0 + 0.74f * L, r, 0.014f * L, 0.02f);
			float noseZ = z1 - 0.18f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 12; i++)
			{
				float u = (float)i / 12f;
				P(s, noseZ + u * 0.18f * L, r * Mathf.Pow(1f - u * u, 0.58f), i > 8);
			}
			break;
		}
		case Style.SamIrShort:
		case Style.Shorad:
		{
			s.cleanBody = true;
			Band(s, z0 + 0.12f * L, r, 0.012f * L);
			Band(s, z0 + 0.76f * L, r, 0.012f * L);
			float noseZ = z1 - 0.08f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 10; i++)
			{
				float u = (float)i / 10f;
				P(s, noseZ + u * 0.08f * L, r * Mathf.Sqrt(Mathf.Max(0.001f, 1f - u * u)), accent: true);
			}
			break;
		}
		case Style.LoiterPiranha:
		{
			s.cleanBody = true;
			s.hasVTail = true;
			s.hasGimbalBall = true;
			P(s, z0 + 0.15f * L, r * 0.85f);
			P(s, z0 + 0.30f * L, r * 1.10f);
			P(s, z1 - 0.22f * L, r * 1.05f);
			for (int i = 1; i <= 10; i++)
			{
				float u = (float)i / 10f;
				P(s, z1 - 0.22f * L + u * 0.22f * L, r * 1.05f * Mathf.Sqrt(Mathf.Max(0.001f, 1f - u * u)), i > 6);
			}
			break;
		}
		case Style.LoiterLancet:
		{
			s.cleanBody = true;
			s.hasGimbalBall = true;
			P(s, z0 + 0.18f * L, r * 0.88f);
			P(s, z0 + 0.45f * L, r);
			P(s, z1 - 0.20f * L, r * 0.96f);
			for (int i = 1; i <= 10; i++)
			{
				float u = (float)i / 10f;
				P(s, z1 - 0.20f * L + u * 0.20f * L, r * 0.96f * (1f - u * 0.95f), i > 6);
			}
			break;
		}
		case Style.TorpFast:
		{
			s.cleanBody = true;
			s.hasShroudRing = true;
			P(s, z0 + 0.14f * L, r * 0.82f);
			P(s, z0 + 0.22f * L, r);
			Band(s, z0 + 0.56f * L, r, 0.01f * L, 0.006f);
			float noseZ = z1 - 0.14f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 12; i++)
			{
				float u = (float)i / 12f;
				P(s, noseZ + u * 0.14f * L, r * Mathf.Sqrt(Mathf.Max(0.001f, 1f - u * u)), i > 6);
			}
			break;
		}
		case Style.TorpHeavy:
		{
			s.cleanBody = true;
			s.hasTwinShroudRing = true;
			P(s, z0 + 0.14f * L, r * 0.85f);
			P(s, z0 + 0.24f * L, r);
			Band(s, z0 + 0.48f * L, r, 0.012f * L, 0.008f);
			Band(s, z0 + 0.72f * L, r, 0.012f * L, 0.008f);
			float noseZ = z1 - 0.13f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 12; i++)
			{
				float u = (float)i / 12f;
				P(s, noseZ + u * 0.13f * L, r * Mathf.Pow(Mathf.Max(0.001f, 1f - u * u), 0.44f), i > 5);
			}
			break;
		}
		case Style.TorpShkval:
		{
			s.cleanBody = true;
			s.hasNozzleCluster = true;
			P(s, z0 + 0.08f * L, r * 0.92f, accent: true);
			P(s, z0 + 0.14f * L, r);
			Band(s, z0 + 0.52f * L, r, 0.012f * L, 0.01f);
			float noseZ = z1 - 0.24f * L;
			P(s, noseZ, r);
			P(s, z1 - 0.03f * L, r * 0.36f, accent: true);
			// Flat cavitator disc at nose tip
			P(s, z1, r * 0.38f, accent: true);
			P(s, z1, 0.001f, accent: true);
			break;
		}
		case Style.TorpPoseidon:
		{
			s.cleanBody = true;
			s.hasShroudRing = true;
			s.hasDorsalSpine = true;
			P(s, z0 + 0.14f * L, r * 0.86f);
			P(s, z0 + 0.24f * L, r);
			Band(s, z0 + 0.34f * L, r, 0.016f * L, 0.018f);
			Band(s, z0 + 0.56f * L, r, 0.014f * L, 0.016f);
			Band(s, z0 + 0.74f * L, r, 0.014f * L, 0.014f);
			float noseZ = z1 - 0.16f * L;
			P(s, noseZ, r);
			for (int i = 1; i <= 14; i++)
			{
				float u = (float)i / 14f;
				P(s, noseZ + u * 0.16f * L, r * Mathf.Pow(Mathf.Max(0.001f, 1f - u * u), 0.48f), i > 6);
			}
			break;
		}
		case Style.Slbm:
		{
			s.cleanBody = true;
			Band(s, z0 + 0.08f * L, r, 0.025f * L, 0.028f);
			Band(s, z0 + 0.36f * L, r, 0.018f * L, -0.022f);
			Band(s, z0 + 0.64f * L, r, 0.018f * L, -0.022f);
			Band(s, z0 + 0.76f * L, r, 0.02f * L, 0.02f);
			float shStart = z0 + 0.78f * L;
			P(s, shStart - 0.01f * L, r);
			P(s, shStart, r * 1.005f, accent: true);
			float shLen = z1 - shStart;
			for (int j = 1; j <= 14; j++)
			{
				float u = (float)j / 14f;
				float nr = r * Mathf.Pow(Mathf.Max(0.001f, 1f - Mathf.Pow(u, 2.25f)), 0.52f);
				P(s, shStart + u * shLen, Mathf.Max(0.06f * r, nr), j >= 11);
			}
			P(s, z1 + 0.015f * L, 0.03f * r, accent: true);
			break;
		}
		case Style.MirvRv:
		{
			s.cleanBody = true;
			P(s, z0 + 0.04f * L, r * 1.04f, accent: true);
			P(s, z0 + 0.09f * L, r);
			Band(s, z0 + 0.14f * L, r * 0.96f, 0.03f * L, 0.015f);
			for (int j = 1; j <= 12; j++)
			{
				float u = (float)j / 12f;
				float z = Mathf.Lerp(z0 + 0.18f * L, z1, u);
				float nr = Mathf.Lerp(r * 0.94f, r * 0.08f, Mathf.Pow(u, 0.92f));
				P(s, z, nr, j >= 9);
			}
			break;
		}
		default:
		{
			float num4 = z1 - 0.15f * L;
			P(s, num4, r);
			for (int i = 1; i <= 8; i++)
			{
				float num5 = (float)i / 8f;
				P(s, num4 + num5 * 0.15f * L, r * Mathf.Sqrt(1f - num5 * num5 * 0.98f), accent: true);
			}
			break;
		}
		}

		if (s.prof[s.prof.Count - 1].y > 0.002f)
		{
			P(s, s.prof[s.prof.Count - 1].x, 0.001f, accent: true);
		}

		switch (st)
		{
		case Style.CruiseKalibr:
			// 4 compact tail control fins (main wings fold out via DeployableWings)
			F(0.03f, 0.12f, 0.04f, 0.10f, r * 0.94f, D * 0.42f, 4, 0.5f);
			break;
		case Style.AntiShipOniks:
		case Style.Cruise:
			F(0.03f, 0.14f, 0.05f, 0.11f, r * 0.92f, D * 0.52f, 4, 0.5f);
			F(0.38f, 0.58f, 0.48f, 0.56f, r * 0.98f, D * 0.38f, 4, 0.5f);
			break;
		case Style.HeavyAntiShipGranit:
			F(0.03f, 0.14f, 0.05f, 0.11f, r * 0.96f, D * 0.48f, 4, 0.5f);
			break;
		case Style.HypersonicZircon:
			F(0.03f, 0.16f, 0.06f, 0.13f, r * 0.95f, D * 0.52f, 4, 0.5f);
			break;
		case Style.TacticalBallistic:
		case Style.Rocket:
			F(0.02f, 0.15f, 0.04f, 0.12f, r * 0.98f, D * 0.64f, 4, 0.5f);
			break;
		case Style.SamLong:
		case Style.Sam:
			F(0.02f, 0.15f, 0.05f, 0.11f, r * 0.98f, D * 0.62f, 4, 0.5f);
			break;
		case Style.SamDualStage:
			F(0.02f, 0.14f, 0.05f, 0.11f, r * 0.98f, D * 0.68f, 4, 0.5f);
			F(0.42f, 0.68f, 0.46f, 0.66f, finBaseR * 0.98f, D * 0.18f, 4, 0.5f);
			break;
		case Style.SamMedium:
			F(0.02f, 0.12f, 0.04f, 0.09f, r * 0.98f, D * 0.52f, 4, 0.5f);
			F(0.32f, 0.64f, 0.36f, 0.60f, r * 0.98f, D * 0.22f, 4, 0.5f);
			break;
		case Style.SamIrShort:
		case Style.Shorad:
			F(0.02f, 0.13f, 0.04f, 0.10f, r * 0.98f, D * 0.78f, 4, 0.5f);
			F(0.76f, 0.85f, 0.78f, 0.83f, r * 0.98f, D * 0.48f, 4, 0.5f);
			break;
		case Style.TorpFast:
		case Style.TorpHeavy:
			F(0.04f, 0.13f, 0.05f, 0.12f, r * 0.55f, D * 0.36f, 4, 0f);
			break;
		case Style.TorpShkval:
			F(0.06f, 0.15f, 0.07f, 0.13f, r * 0.96f, D * 0.34f, 4, 0.5f);
			break;
		case Style.TorpPoseidon:
			F(0.04f, 0.15f, 0.06f, 0.13f, r * 0.65f, D * 0.55f, 4, 0f);
			F(0.24f, 0.42f, 0.28f, 0.40f, r * 0.98f, D * 0.16f, 4, 0.5f);
			break;
		case Style.Slbm:
			F(0.02f, 0.10f, 0.03f, 0.09f, r * 0.98f, D * 0.09f, 4, 0.5f);
			break;
		case Style.MirvRv:
			F(0.02f, 0.10f, 0.03f, 0.08f, r * 0.96f, D * 0.14f, 4, 0.5f);
			break;
		}
		return s;

		void F(float a, float b, float ta, float tb, float r0, float span, int cnt = 4, float ph = 0.5f)
		{
			s.fins.Add(new Fin
			{
				rootA = z0 + a * L,
				rootB = z0 + b * L,
				tipA = z0 + ta * L,
				tipB = z0 + tb * L,
				r0 = r0,
				span = span,
				count = cnt,
				phase = ph
			});
		}
	}

	public static Mesh Build(string name, Shape s)
	{
		List<Vector3> verts = new List<Vector3>();
		List<Vector3> norms = new List<Vector3>();
		List<Vector2> uvs = new List<Vector2>();
		List<int> sub0 = new List<int>();
		List<int> sub1 = new List<int>();
		List<int> sub2 = new List<int>();
		const int Segs = 48;
		int stride = Segs + 1;
		float invL = 1f / Mathf.Max(0.01f, s.L);
		Vector3 tmp;

		for (int i = 0; i < s.prof.Count; i++)
		{
			Vector2 tan;
			if (i == 0)
			{
				tan = s.prof[1] - s.prof[0];
			}
			else if (i == s.prof.Count - 1)
			{
				tan = s.prof[i] - s.prof[i - 1];
			}
			else
			{
				tan = s.prof[i + 1] - s.prof[i - 1];
			}
			Vector2 n2 = new Vector2(0f - tan.y, tan.x).normalized;
			float vCoord = Mathf.Clamp01((s.prof[i].x + s.L * 0.5f) * invL);
			for (int j = 0; j <= Segs; j++)
			{
				float ang = (float)j * (float)Math.PI * 2f / (float)Segs;
				float ca = Mathf.Cos(ang);
				float sa = Mathf.Sin(ang);
				verts.Add(new Vector3(ca * s.prof[i].y, sa * s.prof[i].y, s.prof[i].x));
				tmp = new Vector3(ca * n2.y, sa * n2.y, n2.x);
				norms.Add(tmp.normalized);
				uvs.Add(new Vector2((float)j / (float)Segs, vCoord));
			}
		}

		for (int k = 0; k < s.prof.Count - 1; k++)
		{
			List<int> target = (s.acc[k + 1] == 2) ? sub2 : ((s.acc[k + 1] == 1) ? sub1 : sub0);
			for (int l = 0; l < Segs; l++)
			{
				int p0 = k * stride + l;
				int p1 = p0 + 1;
				int p2 = p0 + stride;
				int p3 = p2 + 1;
				target.Add(p0); target.Add(p1); target.Add(p2);
				target.Add(p1); target.Add(p3); target.Add(p2);
			}
		}

		float finHalf = Mathf.Max(0.008f, s.D * 0.035f);
		foreach (Fin fin in s.fins)
		{
			for (int m = 0; m < fin.count; m++)
			{
				float ang = ((float)m + fin.phase) * (float)Math.PI * 2f / (float)fin.count;
				Vector3 dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
				Vector3 a = dir * fin.r0 + Vector3.forward * fin.rootA;
				Vector3 b = dir * fin.r0 + Vector3.forward * fin.rootB;
				Vector3 ta = dir * (fin.r0 + fin.span) + Vector3.forward * fin.tipA;
				Vector3 tb = dir * (fin.r0 + fin.span) + Vector3.forward * fin.tipB;
				Vector3 side = Vector3.Cross(Vector3.forward, dir).normalized * finHalf * 0.5f;
				Vector3 sideTip = side * 0.45f;
				Quad(verts, norms, sub0, a + side, b + side, tb + sideTip, ta + sideTip);
				Quad(verts, norms, sub0, a - side, ta - sideTip, tb - sideTip, b - side);
				Quad(verts, norms, sub0, ta + sideTip, tb + sideTip, tb - sideTip, ta - sideTip);
				Quad(verts, norms, sub0, b + side, b - side, tb - sideTip, tb + sideTip);
				Quad(verts, norms, sub0, a - side, a + side, ta + sideTip, ta - sideTip);
			}
		}

		// Unique hull attachments per weapon type
		float hr = s.D * 0.5f;
		if (s.hasDorsalSpine)
		{
			float zA = -s.L * 0.34f;
			float zB = s.L * 0.24f;
			float hw = Mathf.Max(0.02f, s.D * 0.09f);
			float hh = Mathf.Max(0.016f, s.D * 0.08f);
			Box(verts, norms, sub0, new Vector3(0f, hr * 0.96f + hh * 0.4f, (zA + zB) * 0.5f), new Vector3(hw * 2f, hh, zB - zA));
		}

		if (s.hasScramjetDuct)
		{
			float ductLen = s.L * 0.38f;
			float ductW = s.D * 0.44f;
			float ductH = s.D * 0.28f;
			float ductZ = -s.L * 0.06f;
			Box(verts, norms, sub1, new Vector3(0f, -hr * 0.95f - ductH * 0.38f, ductZ), new Vector3(ductW, ductH, ductLen));
			// Dark intake mouth plate
			Box(verts, norms, sub2, new Vector3(0f, -hr * 0.95f - ductH * 0.38f, ductZ + ductLen * 0.502f), new Vector3(ductW * 0.82f, ductH * 0.72f, 0.02f));
		}

		if (s.hasChines)
		{
			float czA = -s.L * 0.28f;
			float czB = s.L * 0.28f;
			for (int sideSign = -1; sideSign <= 1; sideSign += 2)
			{
				Box(verts, norms, sub0, new Vector3((float)sideSign * hr * 0.98f, 0f, (czA + czB) * 0.5f), new Vector3(s.D * 0.16f, s.D * 0.07f, czB - czA));
			}
		}

		if (s.hasTwinBoosters)
		{
			float bLen = s.L * 0.34f;
			float bRad = s.D * 0.24f;
			float bZ = -s.L * 0.28f;
			for (int sideSign = -1; sideSign <= 1; sideSign += 2)
			{
				AddCylinder(verts, norms, sub1, new Vector3((float)sideSign * (hr + bRad * 0.65f), -hr * 0.15f, bZ), bRad, bLen, 16);
			}
		}

		if (s.hasShroudRing || s.hasTwinShroudRing)
		{
			AddRingShroud(verts, norms, sub1, -s.L * 0.44f, hr * 0.96f, hr * 0.80f, s.L * 0.08f, 24);
			if (s.hasTwinShroudRing)
			{
				AddRingShroud(verts, norms, sub1, -s.L * 0.48f, hr * 0.78f, hr * 0.62f, s.L * 0.05f, 24);
			}
		}

		if (s.hasNozzleCluster)
		{
			for (int i = 0; i < 8; i++)
			{
				float a = (float)i * (float)Math.PI * 2f / 8f;
				AddCylinder(verts, norms, sub2, new Vector3(Mathf.Cos(a) * hr * 0.56f, Mathf.Sin(a) * hr * 0.56f, -s.L * 0.48f), hr * 0.11f, s.L * 0.05f, 10);
			}
		}

		if (s.hasVTail)
		{
			float vtZ = -s.L * 0.40f;
			for (int sideSign = -1; sideSign <= 1; sideSign += 2)
			{
				Vector3 dir = new Vector3((float)sideSign * 0.75f, 0.66f, 0f).normalized;
				Vector3 a = dir * (hr * 0.7f) + Vector3.forward * (vtZ - s.L * 0.06f);
				Vector3 b = dir * (hr * 0.7f) + Vector3.forward * (vtZ + s.L * 0.06f);
				Vector3 ta = dir * (hr * 0.7f + s.D * 1.45f) + Vector3.forward * (vtZ - s.L * 0.08f);
				Vector3 tb = dir * (hr * 0.7f + s.D * 1.45f) + Vector3.forward * (vtZ + s.L * 0.01f);
				Vector3 side = Vector3.Cross(Vector3.forward, dir).normalized * 0.008f;
				Quad(verts, norms, sub0, a + side, b + side, tb + side, ta + side);
				Quad(verts, norms, sub0, a - side, ta - side, tb - side, b - side);
				Quad(verts, norms, sub0, ta + side, tb + side, tb - side, ta - side);
			}
		}

		if (s.hasGimbalBall)
		{
			Box(verts, norms, sub2, new Vector3(0f, -hr * 0.55f, s.L * 0.36f), new Vector3(s.D * 0.42f, s.D * 0.42f, s.D * 0.42f));
		}

		while (uvs.Count < verts.Count)
		{
			Vector3 v = verts[uvs.Count];
			uvs.Add(new Vector2(0.5f, Mathf.Clamp01((v.z + s.L * 0.5f) * invL)));
		}

		Mesh mesh = new Mesh
		{
			name = name
		};
		if (verts.Count > 65000)
		{
			mesh.indexFormat = (IndexFormat)1;
		}
		mesh.SetVertices(verts);
		mesh.SetNormals(norms);
		mesh.SetUVs(0, uvs);
		mesh.subMeshCount = 3;
		mesh.SetTriangles(sub0, 0);
		mesh.SetTriangles(sub1, 1);
		mesh.SetTriangles(sub2, 2);
		mesh.RecalculateBounds();
		return mesh;
	}

	private static void AddCylinder(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 center, float rad, float len, int segs)
	{
		float zA = center.z - len * 0.5f;
		float zB = center.z + len * 0.5f;
		int baseIdx = v.Count;
		for (int i = 0; i <= segs; i++)
		{
			float a = (float)i * (float)Math.PI * 2f / (float)segs;
			float ca = Mathf.Cos(a);
			float sa = Mathf.Sin(a);
			Vector3 norm = new Vector3(ca, sa, 0f);
			v.Add(new Vector3(center.x + ca * rad, center.y + sa * rad, zA));
			n.Add(norm);
			v.Add(new Vector3(center.x + ca * rad, center.y + sa * rad, zB));
			n.Add(norm);
		}
		for (int i = 0; i < segs; i++)
		{
			int p0 = baseIdx + i * 2;
			int p1 = p0 + 1;
			int p2 = p0 + 2;
			int p3 = p0 + 3;
			t.Add(p0); t.Add(p2); t.Add(p1);
			t.Add(p1); t.Add(p2); t.Add(p3);
		}
	}

	private static void AddRingShroud(List<Vector3> v, List<Vector3> n, List<int> t, float zCenter, float rOut, float rIn, float len, int segs)
	{
		float zA = zCenter - len * 0.5f;
		float zB = zCenter + len * 0.5f;
		for (int i = 0; i < segs; i++)
		{
			float a0 = (float)i * (float)Math.PI * 2f / (float)segs;
			float a1 = (float)(i + 1) * (float)Math.PI * 2f / (float)segs;
			Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
			Vector3 d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
			Vector3 oA0 = d0 * rOut + Vector3.forward * zA;
			Vector3 oA1 = d1 * rOut + Vector3.forward * zA;
			Vector3 oB0 = d0 * rOut + Vector3.forward * zB;
			Vector3 oB1 = d1 * rOut + Vector3.forward * zB;
			Vector3 iA0 = d0 * rIn + Vector3.forward * zA;
			Vector3 iA1 = d1 * rIn + Vector3.forward * zA;
			Vector3 iB0 = d0 * rIn + Vector3.forward * zB;
			Vector3 iB1 = d1 * rIn + Vector3.forward * zB;
			Quad(v, n, t, oA0, oA1, oB1, oB0);
			Quad(v, n, t, iA0, iB0, iB1, iA1);
			Quad(v, n, t, iB0, oB0, oB1, iB1);
			Quad(v, n, t, iA0, iA1, oA1, oA0);
		}
	}

	public static Mesh WingMesh(string name, float span, float rootChord, float tipChord, float sweep, float thickness)
	{
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<int> t = new List<int>();
		float s = Mathf.Sign(span);
		float absSpan = Mathf.Abs(span);
		float halfT = thickness * 0.5f;
		float tipT = halfT * 0.45f;

		Vector3 rLE = new Vector3(0f, 0f, rootChord * 0.5f);
		Vector3 rTE = new Vector3(0f, 0f, -rootChord * 0.5f);
		Vector3 tLE = new Vector3(s * absSpan, 0f, rootChord * 0.5f - sweep);
		Vector3 tTE = new Vector3(s * absSpan, 0f, rootChord * 0.5f - sweep - tipChord);

		Vector3 up = new Vector3(0f, halfT, 0f);
		Vector3 upTip = new Vector3(0f, tipT, 0f);

		if (s >= 0f)
		{
			Quad(v, n, t, rTE + up, rLE + up, tLE + upTip, tTE + upTip);
			Quad(v, n, t, rTE - up, tTE - upTip, tLE - upTip, rLE - up);
			Quad(v, n, t, rLE + up, rLE - up, tLE - upTip, tLE + upTip);
			Quad(v, n, t, rTE - up, rTE + up, tTE + upTip, tTE - upTip);
			Quad(v, n, t, tTE + upTip, tLE + upTip, tLE - upTip, tTE - upTip);
		}
		else
		{
			Quad(v, n, t, rTE + up, tTE + upTip, tLE + upTip, rLE + up);
			Quad(v, n, t, rTE - up, rLE - up, tLE - upTip, tTE - upTip);
			Quad(v, n, t, rLE - up, rLE + up, tLE + upTip, tLE - upTip);
			Quad(v, n, t, rTE + up, rTE - up, tTE - upTip, tTE + upTip);
			Quad(v, n, t, tTE - upTip, tLE - upTip, tLE + upTip, tTE + upTip);
		}

		List<Vector2> uv = new List<Vector2>(v.Count);
		for (int i = 0; i < v.Count; i++)
		{
			uv.Add(new Vector2(Mathf.Clamp01(Mathf.Abs(v[i].x) / Mathf.Max(0.01f, absSpan)), 0.5f));
		}

		Mesh m = new Mesh { name = name };
		m.SetVertices(v);
		m.SetNormals(n);
		m.SetUVs(0, uv);
		m.SetTriangles(t, 0);
		m.RecalculateBounds();
		return m;
	}

	public static Mesh IntakeScoopMesh(string name, float width, float height, float length)
	{
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<int> t = new List<int>();
		List<int> tDark = new List<int>();
		Box(v, n, t, Vector3.zero, new Vector3(width, height, length));
		Box(v, n, tDark, new Vector3(0f, 0f, length * 0.502f), new Vector3(width * 0.80f, height * 0.72f, 0.015f));
		List<Vector2> uv = new List<Vector2>(v.Count);
		for (int i = 0; i < v.Count; i++)
		{
			uv.Add(new Vector2(0.5f, 0.5f));
		}
		Mesh m = new Mesh { name = name };
		m.SetVertices(v);
		m.SetNormals(n);
		m.SetUVs(0, uv);
		m.subMeshCount = 2;
		m.SetTriangles(t, 0);
		m.SetTriangles(tDark, 1);
		m.RecalculateBounds();
		return m;
	}

	public static Mesh PropMesh(string name, float radius)
	{
		List<Vector3> v = new List<Vector3>();
		List<Vector3> n = new List<Vector3>();
		List<int> t = new List<int>();
		float bw = radius * 0.20f;
		float bt = radius * 0.05f;
		Box(v, n, t, Vector3.zero, new Vector3(radius * 2f, bw, bt));
		Box(v, n, t, Vector3.zero, new Vector3(bw * 0.9f, bw * 0.9f, radius * 0.25f));
		Mesh m = new Mesh { name = name };
		m.SetVertices(v);
		m.SetNormals(n);
		m.SetTriangles(t, 0);
		m.RecalculateBounds();
		return m;
	}

	private static void Box(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 c, Vector3 sz)
	{
		Vector3 val = sz * 0.5f;
		Vector3 val2 = new Vector3(val.x, 0f, 0f);
		Vector3 val3 = new Vector3(0f, val.y, 0f);
		Vector3 val4 = new Vector3(0f, 0f, val.z);
		Quad(v, n, t, c + val3 - val2 - val4, c + val3 - val2 + val4, c + val3 + val2 + val4, c + val3 + val2 - val4);
		Quad(v, n, t, c - val3 - val2 - val4, c - val3 + val2 - val4, c - val3 + val2 + val4, c - val3 - val2 + val4);
		Quad(v, n, t, c + val2 - val3 - val4, c + val2 + val3 - val4, c + val2 + val3 + val4, c + val2 - val3 + val4);
		Quad(v, n, t, c - val2 - val3 - val4, c - val2 - val3 + val4, c - val2 + val3 + val4, c - val2 + val3 - val4);
		Quad(v, n, t, c - val4 - val2 - val3, c - val4 - val2 + val3, c - val4 + val2 + val3, c - val4 + val2 - val3);
		Quad(v, n, t, c + val4 - val2 - val3, c + val4 + val2 - val3, c + val4 + val2 + val3, c + val4 - val2 + val3);
	}

	private static void Quad(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
	{
		Vector3 val = Vector3.Cross(b - a, c - a);
		Vector3 normalized = val.normalized;
		int count = v.Count;
		v.Add(a);
		v.Add(b);
		v.Add(c);
		v.Add(d);
		n.Add(normalized);
		n.Add(normalized);
		n.Add(normalized);
		n.Add(normalized);
		t.Add(count);
		t.Add(count + 1);
		t.Add(count + 2);
		t.Add(count);
		t.Add(count + 2);
		t.Add(count + 3);
	}

	public static Mesh Missile(string name, float L, float D, Style st)
	{
		return Build(name, MakeShape(L, D, st));
	}

	public static Material Paint(Color c, float smooth = 0.25f)
	{
		if ((Object)(object)lit == (Object)null)
		{
			lit = Shader.Find("Universal Render Pipeline/Lit");
		}
		Material val = new Material(lit);
		val.SetColor("_BaseColor", c);
		val.SetColor("_Color", c);
		val.SetFloat("_Smoothness", Mathf.Min(smooth, 0.35f));
		val.SetFloat("_Metallic", 0f);
		val.SetFloat("_EnvironmentReflections", 0f);
		val.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
		val.SetFloat("_Cull", 0f);
		return val;
	}

	public static Material PaintTextured(Texture2D tex, float smooth = 0.32f, float metallic = 0.16f)
	{
		if ((Object)(object)lit == (Object)null)
		{
			lit = Shader.Find("Universal Render Pipeline/Lit");
		}
		Material val = new Material(lit);
		val.SetColor("_BaseColor", Color.white);
		val.SetColor("_Color", Color.white);
		val.SetTexture("_BaseMap", (Texture)(object)tex);
		val.SetTexture("_MainTex", (Texture)(object)tex);
		val.SetFloat("_Smoothness", Mathf.Min(smooth, 0.55f));
		val.SetFloat("_Metallic", metallic);
		val.SetFloat("_EnvironmentReflections", 0f);
		val.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
		val.SetFloat("_Cull", 0f);
		return val;
	}

	private static float FastHash(int x, int y, int seed)
	{
		unchecked
		{
			int h = x * 374761393 + y * 668265263 + seed * 1442695041;
			h = (h ^ (h >> 13)) * 1274126177;
			return (float)((h ^ (h >> 16)) & 0xFF) * (1f / 255f);
		}
	}

	public static Texture2D WeaponTexture(string id, Color baseCol, Color accentCol, Style st)
	{
		if (weaponTexCache.TryGetValue(id, out Texture2D cached) && (Object)(object)cached != (Object)null)
		{
			return cached;
		}
		const int W = 1024;
		const int H = 2048;
		Texture2D tex = new Texture2D(W, H, (TextureFormat)4, true)
		{
			name = "LV_" + id + "_2K",
			wrapMode = (TextureWrapMode)0,
			filterMode = (FilterMode)1
		};
		Color32[] px = new Color32[W * H];
		byte bR = (byte)Mathf.Clamp((int)(baseCol.r * 255f), 0, 255);
		byte bG = (byte)Mathf.Clamp((int)(baseCol.g * 255f), 0, 255);
		byte bB = (byte)Mathf.Clamp((int)(baseCol.b * 255f), 0, 255);
		byte aR = (byte)Mathf.Clamp((int)(accentCol.r * 255f), 0, 255);
		byte aG = (byte)Mathf.Clamp((int)(accentCol.g * 255f), 0, 255);
		byte aB = (byte)Mathf.Clamp((int)(accentCol.b * 255f), 0, 255);

		int seed = id.GetHashCode();
		bool isSam = st == Style.SamLong || st == Style.SamDualStage || st == Style.SamMedium || st == Style.SamIrShort || st == Style.Sam || st == Style.Shorad;
		bool isTorp = st == Style.TorpFast || st == Style.TorpHeavy || st == Style.TorpShkval || st == Style.TorpPoseidon;
		bool isNukeTorp = isTorp && (id.EndsWith("N") || id == "PS2M");
		bool isHyper = st == Style.HypersonicZircon;

		for (int y = 0; y < H; y++)
		{
			float v = (float)y / (float)(H - 1);
			bool isSeamH = (y % 128 == 0) || (y % 128 == 1);
			bool isRivetRow = (y % 128 == 6) || (y % 128 == 122);
			bool isNoseCap = (isTorp && v > 0.87f) || (st == Style.SamIrShort && v > 0.91f) || (isHyper && v > 0.84f);
			bool isNozzle = v < 0.045f;
			bool isBand1 = (v > 0.14f && v < 0.165f) || (v > 0.72f && v < 0.755f);
			bool isNukeHazard = isNukeTorp && v > 0.64f && v < 0.69f;
			bool isNukeCrimson = isNukeTorp && v > 0.80f && v < 0.83f;
			bool isWarningBand = (v > 0.65f && v < 0.675f);
			bool isTelemetry = (st == Style.TacticalBallistic || st == Style.SamDualStage) && v > 0.25f && v < 0.30f;
			bool isHeatTile = isHyper && v > 0.45f && v < 0.84f;

			for (int x = 0; x < W; x++)
			{
				int r = bR;
				int g = bG;
				int b = bB;

				if (isNozzle)
				{
					r = 28; g = 29; b = 32;
				}
				else if (isNukeHazard)
				{
					float stripe = (((float)x / (float)W) * 12f + v * 18f) % 1f;
					if (stripe < 0.5f) { r = 228; g = 188; b = 28; }
					else { r = 22; g = 22; b = 25; }
				}
				else if (isNukeCrimson)
				{
					r = 194; g = 40; b = 32;
				}
				else if (isNoseCap)
				{
					if (st == Style.SamIrShort)
					{
						r = 16; g = 18; b = 24;
					}
					else if (isTorp)
					{
						r = 24; g = 26; b = 28;
					}
					else
					{
						r = 34; g = 34; b = 38;
					}
				}
				else if (isTelemetry)
				{
					bool blk = (((x >> 7) + ((y - 512) >> 5)) & 1) == 0;
					r = blk ? 215 : 26;
					g = blk ? 218 : 26;
					b = blk ? 210 : 28;
				}
				else if (isWarningBand)
				{
					if (isTorp)
					{
						r = aR; g = aG; b = aB;
					}
					else if (st == Style.HeavyAntiShipGranit || st == Style.TacticalBallistic)
					{
						r = 212; g = 110; b = 28;
					}
					else if (isSam)
					{
						r = 195; g = 45; b = 38;
					}
					else
					{
						r = 205; g = 168; b = 32;
					}
				}
				else if (isBand1)
				{
					r = aR; g = aG; b = aB;
				}
				else if (isHeatTile)
				{
					int tileTone = (((x >> 5) + (y >> 5)) & 1) == 0 ? 12 : -8;
					r = Mathf.Clamp(r + tileTone, 0, 255);
					g = Mathf.Clamp(g + tileTone, 0, 255);
					b = Mathf.Clamp(b + tileTone, 0, 255);
				}

				// Longitudinal seams (8 quadrants) and inspection hatch panels
				bool isSeamV = (x % 128 == 0) || (x % 128 == 1);
				if (isSeamH || isSeamV)
				{
					r = (r * 6) >> 3;
					g = (g * 6) >> 3;
					b = (b * 6) >> 3;
				}
				else if (isRivetRow && (x % 16 < 2))
				{
					r = Mathf.Min(255, r + 24);
					g = Mathf.Min(255, g + 24);
					b = Mathf.Min(255, b + 24);
				}

				// Crisp metallic/painted micro-grain
				int grain = (int)((FastHash(x >> 1, y >> 1, seed) - 0.5f) * 14f);
				r = Mathf.Clamp(r + grain, 0, 255);
				g = Mathf.Clamp(g + grain, 0, 255);
				b = Mathf.Clamp(b + grain, 0, 255);

				px[y * W + x] = new Color32((byte)r, (byte)g, (byte)b, 255);
			}
		}
		tex.SetPixels32(px);
		tex.Apply(true);
		weaponTexCache[id] = tex;
		return tex;
	}

	public static Texture2D SlbmTexture(bool nuclear)
	{
		const int w = 1024;
		const int h = 2048;
		Texture2D tex = new Texture2D(w, h, (TextureFormat)4, true)
		{
			name = nuclear ? "LV_BL94N_2K" : "LV_BL94_2K",
			wrapMode = (TextureWrapMode)0,
			filterMode = (FilterMode)1
		};
		Color32[] px = new Color32[w * h];
		Color baseCol = nuclear ? new Color(0.16f, 0.17f, 0.19f) : new Color(0.20f, 0.23f, 0.21f);
		Color stage2Col = nuclear ? new Color(0.19f, 0.20f, 0.22f) : new Color(0.24f, 0.27f, 0.24f);
		Color noseCol = nuclear ? new Color(0.13f, 0.13f, 0.15f) : new Color(0.28f, 0.30f, 0.27f);
		Color ringCol = new Color(0.42f, 0.44f, 0.46f);
		Color seamCol = new Color(0.08f, 0.09f, 0.09f);
		int seed = nuclear ? 9411 : 9400;

		for (int y = 0; y < h; y++)
		{
			float v = (float)y / (float)(h - 1);
			Color rowCol = (v < 0.36f) ? baseCol : ((v < 0.78f) ? stage2Col : noseCol);
			bool isRing = Mathf.Abs(v - 0.36f) < 0.012f || Mathf.Abs(v - 0.64f) < 0.012f || Mathf.Abs(v - 0.775f) < 0.012f;
			bool isSabot = v > 0.075f && v < 0.115f;
			bool isTelemetry = v > 0.24f && v < 0.285f;
			bool isSeamH = y % 128 == 0 || y % 128 == 1;
			bool isRivet = (y % 128 == 6) || (y % 128 == 122);

			for (int x = 0; x < w; x++)
			{
				float u = (float)x / (float)w;
				Color c = rowCol;
				if (isRing)
				{
					c = ringCol;
				}
				else if (isSabot)
				{
					c = new Color(0.10f, 0.10f, 0.11f);
				}
				else if (isTelemetry)
				{
					bool blk = (((int)(u * 8f) + (int)((v - 0.24f) * 44f)) & 1) == 0;
					c = blk ? new Color(0.84f, 0.85f, 0.82f) : new Color(0.11f, 0.11f, 0.12f);
				}
				else if (nuclear)
				{
					if (v > 0.70f && v < 0.745f)
					{
						float stripe = (u * 12f + v * 18f) % 1f;
						c = (stripe < 0.5f) ? new Color(0.88f, 0.74f, 0.12f) : new Color(0.09f, 0.09f, 0.10f);
					}
					else if (v > 0.85f && v < 0.885f)
					{
						c = new Color(0.76f, 0.16f, 0.12f);
					}
				}
				else
				{
					if (v > 0.70f && v < 0.735f)
					{
						c = new Color(0.82f, 0.48f, 0.14f);
					}
					else if (v > 0.85f && v < 0.875f)
					{
						c = new Color(0.78f, 0.80f, 0.76f);
					}
				}
				if (v > 0.94f)
				{
					c = new Color(0.08f, 0.08f, 0.09f);
				}

				if (isSeamH || (x % 128 == 0) || (x % 128 == 1))
				{
					c = Color.Lerp(c, seamCol, 0.55f);
				}
				else if (isRivet && (x % 16 < 2))
				{
					c = Color.Lerp(c, Color.white, 0.12f);
				}

				float grain = (FastHash(x >> 1, y >> 1, seed) - 0.5f) * 0.045f;
				c = new Color(Mathf.Clamp01(c.r + grain), Mathf.Clamp01(c.g + grain), Mathf.Clamp01(c.b + grain));
				px[y * w + x] = (Color32)c;
			}
		}
		tex.SetPixels32(px);
		tex.Apply(true);
		return tex;
	}

	public static Texture2D MirvTexture(bool nuclear)
	{
		int w = 256;
		int h = 512;
		Texture2D tex = new Texture2D(w, h, (TextureFormat)4, true)
		{
			name = nuclear ? "LV_RVN_tex" : "LV_RVC_tex",
			wrapMode = (TextureWrapMode)0,
			filterMode = (FilterMode)1
		};
		Color32[] px = new Color32[w * h];
		for (int y = 0; y < h; y++)
		{
			float v = (float)y / (float)(h - 1);
			for (int x = 0; x < w; x++)
			{
				Color c = Color.Lerp(new Color(0.24f, 0.25f, 0.27f), new Color(0.11f, 0.11f, 0.12f), Mathf.SmoothStep(0.55f, 0.92f, v));
				float tile = (FastHash(x >> 1, y >> 1, 777) - 0.5f) * 0.04f;
				c = new Color(Mathf.Clamp01(c.r + tile), Mathf.Clamp01(c.g + tile), Mathf.Clamp01(c.b + tile));
				if (x % 64 == 0)
				{
					c *= 0.82f;
				}
				if (v > 0.20f && v < 0.29f)
				{
					c = nuclear ? new Color(0.92f, 0.76f, 0.12f) : new Color(0.84f, 0.36f, 0.12f);
				}
				px[y * w + x] = (Color32)c;
			}
		}
		tex.SetPixels32(px);
		tex.Apply(true);
		return tex;
	}

	public static Mesh FairingHalf(string name, float L, float D, bool left)
	{
		List<Vector3> verts = new List<Vector3>();
		List<Vector3> norms = new List<Vector3>();
		List<int> tris = new List<int>();
		int segs = 12;
		int rings = 8;
		float rMax = D * 0.5f;
		float a0 = left ? (float)Math.PI * 0.5f : -(float)Math.PI * 0.5f;
		float a1 = a0 + (float)Math.PI;
		for (int i = 0; i <= rings; i++)
		{
			float u = (float)i / (float)rings;
			float z = (u - 0.5f) * L;
			float r = rMax * Mathf.Pow(Mathf.Max(0.001f, 1f - Mathf.Pow(u, 2.2f)), 0.52f);
			for (int j = 0; j <= segs; j++)
			{
				float a = Mathf.Lerp(a0, a1, (float)j / (float)segs);
				float ca = Mathf.Cos(a);
				float sa = Mathf.Sin(a);
				verts.Add(new Vector3(ca * r, sa * r, z));
				norms.Add(new Vector3(ca, sa, 0.25f).normalized);
			}
		}
		int stride = segs + 1;
		for (int i = 0; i < rings; i++)
		{
			for (int j = 0; j < segs; j++)
			{
				int p0 = i * stride + j;
				int p1 = p0 + 1;
				int p2 = p0 + stride;
				int p3 = p2 + 1;
				tris.Add(p0); tris.Add(p1); tris.Add(p2);
				tris.Add(p1); tris.Add(p3); tris.Add(p2);
			}
		}
		Mesh m = new Mesh { name = name };
		m.SetVertices(verts);
		m.SetNormals(norms);
		m.SetTriangles(tris, 0);
		m.RecalculateBounds();
		return m;
	}

	public static Mesh ShroudHalf(string name, float L, float D, bool left)
	{
		List<Vector3> verts = new List<Vector3>();
		List<Vector3> norms = new List<Vector3>();
		List<int> tris = new List<int>();
		int segs = 16;
		int rings = 6;
		float rOut = D * 0.56f;
		float a0 = left ? (float)Math.PI * 0.52f : -(float)Math.PI * 0.48f;
		float a1 = a0 + (float)Math.PI * 0.96f;
		for (int i = 0; i <= rings; i++)
		{
			float u = (float)i / (float)rings;
			float z = (u - 0.5f) * L;
			float r = (i == 0 || i == rings) ? (rOut * 0.96f) : rOut;
			for (int j = 0; j <= segs; j++)
			{
				float a = Mathf.Lerp(a0, a1, (float)j / (float)segs);
				float ca = Mathf.Cos(a);
				float sa = Mathf.Sin(a);
				verts.Add(new Vector3(ca * r, sa * r, z));
				norms.Add(new Vector3(ca, sa, 0f));
			}
		}
		int stride = segs + 1;
		for (int i = 0; i < rings; i++)
		{
			for (int j = 0; j < segs; j++)
			{
				int p0 = i * stride + j;
				int p1 = p0 + 1;
				int p2 = p0 + stride;
				int p3 = p2 + 1;
				tris.Add(p0); tris.Add(p1); tris.Add(p2);
				tris.Add(p1); tris.Add(p3); tris.Add(p2);
			}
		}
		Mesh m = new Mesh { name = name };
		m.SetVertices(verts);
		m.SetNormals(norms);
		m.SetTriangles(tris, 0);
		m.RecalculateBounds();
		return m;
	}

	public static Sprite Icon(Shape s, string name)
	{
		int num = 512;
		int num2 = 128;
		float num3 = 0f;
		foreach (Vector2 item in s.prof)
		{
			num3 = Mathf.Max(num3, item.y);
		}
		foreach (Fin fin in s.fins)
		{
			num3 = Mathf.Max(num3, fin.r0 + fin.span);
		}
		float num4 = Mathf.Min((float)(num - 24) / s.L, (float)(num2 - 16) / (2f * num3));
		bool[,] array = new bool[num, num2];
		for (int i = 0; i < num; i++)
		{
			float num5 = ((float)i - (float)num * 0.5f) / num4;
			float num6 = Radius(s, num5);
			for (int j = 0; j < num2; j++)
			{
				float num7 = Mathf.Abs((float)j - (float)num2 * 0.5f) / num4;
				bool flag = num7 <= num6;
				if (!flag)
				{
					foreach (Fin fin2 in s.fins)
					{
						if (!(num7 < fin2.r0) && !(num7 > fin2.r0 + fin2.span))
						{
							float num8 = (num7 - fin2.r0) / fin2.span;
							float num9 = Mathf.Lerp(fin2.rootA, fin2.tipA, num8);
							float num10 = Mathf.Lerp(fin2.rootB, fin2.tipB, num8);
							if (num5 >= num9 && num5 <= num10)
							{
								flag = true;
								break;
							}
						}
					}
				}
				array[i, j] = flag;
			}
		}
		Texture2D val = new Texture2D(num, num2, (TextureFormat)4, false)
		{
			name = name,
			filterMode = (FilterMode)1
		};
		Color32[] array2 = new Color32[num * num2];
		for (int k = 0; k < num2; k++)
		{
			for (int l = 0; l < num; l++)
			{
				byte b = 0;
				if (array[l, k])
				{
					bool flag2 = false;
					for (int m = -3; m <= 3; m++)
					{
						if (flag2)
						{
							break;
						}
						for (int n = -3; n <= 3; n++)
						{
							int num11 = l + n;
							int num12 = k + m;
							if (num11 < 0 || num12 < 0 || num11 >= num || num12 >= num2 || !array[num11, num12])
							{
								flag2 = true;
								break;
							}
						}
					}
					b = (byte)(flag2 ? byte.MaxValue : 40);
				}
				array2[k * num + l] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, b);
			}
		}
		val.SetPixels32(array2);
		val.Apply();
		return Sprite.Create(val, new Rect(0f, 0f, (float)num, (float)num2), new Vector2(0.5f, 0.5f), 100f);
	}

	public static Sprite GunIcon(float L, float r, string name)
	{
		Shape shape = new Shape
		{
			L = L,
			D = r * 2f
		};
		float num = (0f - L) / 2f;
		shape.prof.Add(new Vector2(num, 0.001f));
		shape.prof.Add(new Vector2(num, r * 3.2f));
		shape.prof.Add(new Vector2(num + L * 0.22f, r * 3.2f));
		shape.prof.Add(new Vector2(num + L * 0.22f, r * 1.6f));
		shape.prof.Add(new Vector2(num + L * 0.42f, r * 1.6f));
		shape.prof.Add(new Vector2(num + L * 0.42f, r));
		shape.prof.Add(new Vector2(L / 2f - L * 0.06f, r));
		shape.prof.Add(new Vector2(L / 2f - L * 0.06f, r * 1.8f));
		shape.prof.Add(new Vector2(L / 2f, r * 1.8f));
		shape.prof.Add(new Vector2(L / 2f, 0.001f));
		return Icon(shape, name);
	}

	private static float Radius(Shape s, float z)
	{
		List<Vector2> prof = s.prof;
		float num = -1f;
		for (int i = 0; i < prof.Count - 1; i++)
		{
			float num2 = Mathf.Min(prof[i].x, prof[i + 1].x);
			float num3 = Mathf.Max(prof[i].x, prof[i + 1].x);
			if (!(z < num2) && !(z > num3))
			{
				float num4 = prof[i + 1].x - prof[i].x;
				float num5 = ((Mathf.Abs(num4) < 1E-05f) ? Mathf.Max(prof[i].y, prof[i + 1].y) : Mathf.Lerp(prof[i].y, prof[i + 1].y, (z - prof[i].x) / num4));
				num = Mathf.Max(num, num5);
			}
		}
		return num;
	}
}
