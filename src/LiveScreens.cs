using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akula941;

public static class LiveScreens
{
	private class Cv
	{
		public int w;

		public int h;

		public Color32[] px;

		public Texture2D tex;

		public Cv(int W, int H)
		{
			w = W;
			h = H;
			px = new Color32[W * H];
			tex = new Texture2D(W, H, (TextureFormat)4, false)
			{
				name = "AK_live",
				wrapMode = (TextureWrapMode)1,
				filterMode = (FilterMode)1
			};
		}

		public void Clear(Color32 c)
		{
			for (int i = 0; i < px.Length; i++)
			{
				px[i] = c;
			}
		}

		public void P(int x, int y, Color32 c)
		{
			if (x >= 0 && y >= 0 && x < w && y < h)
			{
				px[(h - 1 - y) * w + x] = c;
			}
		}

		public void Fill(int x, int y, int W, int H, Color32 c)
		{
			for (int i = Math.Max(0, y); i < Math.Min(h, y + H); i++)
			{
				for (int j = Math.Max(0, x); j < Math.Min(w, x + W); j++)
				{
					px[(h - 1 - i) * w + j] = c;
				}
			}
		}

		public void Rect(int x, int y, int W, int H, Color32 c, int t = 1)
		{
			Fill(x, y, W, t, c);
			Fill(x, y + H - t, W, t, c);
			Fill(x, y, t, H, c);
			Fill(x + W - t, y, t, H, c);
		}

		public void Line(float x0, float y0, float x1, float y1, Color32 c, int t = 1)
		{
			int num = (int)Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) + 1;
			for (int i = 0; i <= num; i++)
			{
				float num2 = (float)i / (float)num;
				int num3 = (int)Mathf.Lerp(x0, x1, num2);
				int num4 = (int)Mathf.Lerp(y0, y1, num2);
				if (t == 1)
				{
					P(num3, num4, c);
				}
				else
				{
					Fill(num3 - t / 2, num4 - t / 2, t, t, c);
				}
			}
		}

		public void Ring(float cx, float cy, float r, Color32 c)
		{
			int num = Mathf.Max(24, (int)(r * 4f));
			float x = cx + r;
			float y = cy;
			for (int i = 1; i <= num; i++)
			{
				float num2 = (float)i * (float)Math.PI * 2f / (float)num;
				float num3 = cx + Mathf.Cos(num2) * r;
				float num4 = cy + Mathf.Sin(num2) * r;
				Line(x, y, num3, num4, c);
				x = num3;
				y = num4;
			}
		}

		public void Text(int x, int y, string s, Color32 c, int sc = 1)
		{
			if (s == null || Font == null)
			{
				return;
			}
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
					byte b = Font[num2 * 14 + j];
					if (b == 0)
					{
						continue;
					}
					for (int k = 0; k < 8; k++)
					{
						if ((b & (1 << k)) != 0)
						{
							if (sc == 1)
							{
								P(num + k, y + j, c);
							}
							else
							{
								Fill(num + k * sc, y + j * sc, sc, sc, c);
							}
						}
					}
				}
				num += 8 * sc;
			}
		}

		public void Apply()
		{
			tex.SetPixels32(px);
			tex.Apply(false);
		}
	}

	private class Page
	{
		public string name;

		public Cv cv;

		public Action<Cv, SubController> draw;
	}

	private struct Ev
	{
		public string t;

		public string msg;

		public Color32 c;
	}

	private static byte[] Font;

	private static readonly Color32 BG = new Color32((byte)3, (byte)12, (byte)11, byte.MaxValue);

	private static readonly Color32 G = new Color32((byte)90, byte.MaxValue, (byte)160, byte.MaxValue);

	private static readonly Color32 G2 = new Color32((byte)34, (byte)120, (byte)80, byte.MaxValue);

	private static readonly Color32 G3 = new Color32((byte)14, (byte)46, (byte)34, byte.MaxValue);

	private static readonly Color32 AMB = new Color32(byte.MaxValue, (byte)186, (byte)60, byte.MaxValue);

	private static readonly Color32 RED = new Color32(byte.MaxValue, (byte)72, (byte)60, byte.MaxValue);

	private static readonly Color32 CY = new Color32((byte)100, (byte)220, byte.MaxValue, byte.MaxValue);

	private static readonly Color32 WH = new Color32((byte)225, (byte)240, (byte)235, byte.MaxValue);

	private static readonly Color32 BL = new Color32((byte)40, (byte)110, (byte)230, byte.MaxValue);

	private static readonly Color32 LEDBG = new Color32((byte)8, (byte)6, (byte)4, byte.MaxValue);

	private static readonly Color32 LED = new Color32(byte.MaxValue, (byte)150, (byte)30, byte.MaxValue);

	private static readonly Color32 LEDD = new Color32((byte)160, (byte)110, (byte)50, byte.MaxValue);

	private static readonly List<Page> pages = new List<Page>();

	private static bool inited;

	private static int cursor;
	private static SubController last;
	private static readonly List<Vector3> track = new List<Vector3>();

	private static float trackAt;

	private static void Init()
	{
		inited = true;
		try
		{
			using Stream stream = typeof(Plugin).Assembly.GetManifestResourceStream("Akula941.font8x14.bin");
			byte[] array = new byte[stream.Length];
			stream.Read(array, 0, array.Length);
			Font = array;
		}
		catch (Exception ex)
		{
			Plugin.Warn("font " + ex.Message);
		}

 for(int i=0;i<15;i++)pages.Add(new Page{name="MFD "+i,cv=new Cv(i<12?512:256,i<12?384:80)});
 }
 static float due;
 public static void Drive(SubController s){
  if(!s||!s.room)return;
  if(!inited)Init();
  if(s!=last){
   last=s;track.Clear();trackAt=0;cursor=0;due=0;
   int count=0;
   var renderer=s.room.GetComponent<MeshRenderer>();
   var ms=renderer.sharedMaterials;
   var block=new MaterialPropertyBlock();
   for(int i=0;i<ms.Length;i++){
    var m=ms[i];int idx=m.name.IndexOf("LIVE_");if(idx<0)continue;
    string name=m.name.Substring(idx+5);
    if(!int.TryParse(name.Split('_','(')[0],out int n))continue;
    if(name.Contains("strip"))n=12+n%3;
    var t=pages[n%15].cv.tex;
    m.EnableKeyword("_EMISSION");
    block.SetTexture("_BaseMap",t);block.SetTexture("_EmissionMap",t);block.SetTexture("_MainTex",t);
    block.SetColor("_BaseColor",Color.white*.15f);block.SetColor("_EmissionColor",Color.white*1.25f);
    renderer.SetPropertyBlock(block,i);count++;
   }
   Plugin.Log.LogInfo(s.Profile.id+" displays bound "+count);
  }
  if(Time.unscaledTime<due)return;due=Time.unscaledTime+.022f;
  int id=cursor++%15;var cv=pages[id].cv;
  try{Render(cv,s,id);cv.Apply();}catch(Exception ex){Plugin.WarnOnce("screen "+id+" "+ex.Message);}
 }
 static void Render(Cv c,SubController s,int id){
  var p=s.Profile;float d=Mathf.Max(0,s.DeckDepth);
  if(id==0){DrawShip(c,s);return;}
  if(id==1){DrawNav(c,s);return;}
  if(id==2){DrawDepth(c,s);return;}
  if(id>=12){DrawLed(c,s,id==12?"led_depth":id==13?"led_speed":"led_course");return;}
  var wm=s.aircraft.weaponManager;
  var st=wm?wm.currentWeaponStation:null;
  var w=st?.WeaponInfo;
  string title=id==3?"PROPULSION":id==4?"WEAPON STATUS":id==5?"DEPTH CONTROL":id==6?"SHIP STATUS":id==7?"HATCH INDICATION":id==8?"TRACK LIST":id==9?"HELM":id==10?"WATCH SUMMARY":"ATTITUDE";
  Frame(c,p.code+"  /  "+title,CY);
  c.Text(12,352,$"{Mode(s)}   HDG {Heading(s):000}   DP {d:F1} M   {s.Speed*1.944f:F1} KN",WH);
  void Row(int n,string key,string val){
   int y=33+n*43;c.Fill(9,y,494,40,G3);c.Text(16,y+12,key,WH);c.Text(192,y+6,val,G,val.Length>18?1:2);
  }
  if(id==3||id==9||id==11){
   float max=s.Submerged?p.submerged:p.surface;
   if(id==3){
    Gauge(c,130,122,89,Mathf.Abs(s.Speed)/max,"SPEED KN",$"{s.Speed*1.944f:F1}",CY);
    Gauge(c,382,122,89,s.Rpm/160,"SHAFT RPM",$"{s.Rpm:F0}",G);
    Bar(c,14,248,269,24,s.throttleCmd,AMB,"THROTTLE",$"{s.throttleCmd*100:F0}%");
    Bar(c,14,291,269,24,Mathf.Abs(s.Speed)/max,CY,"SPEED",$"{s.Speed*1.944f:F1} KN");
   }else if(id==9){
    Row(0,"HEADING",$"{Heading(s):000.0} DEG");Row(1,"RUDDER",$"{s.steerCmd*100:+0;-0;0} %");Row(2,"THROTTLE",$"{s.throttleCmd*100:F0} %");
    Row(3,"ORDERED DEPTH",s.Submerged?$"{s.depth:F0} M":"SURFACE");Row(4,"VERT SPEED",$"{s.VertSpeed:F2} M/S");Row(5,"PITCH",$"{Pitch(s):F1} DEG");Row(6,"ROLL",$"{Roll(s):F1} DEG");
   }else{
    Gauge(c,130,122,89,.5f+Pitch(s)/60,"PITCH",$"{Pitch(s):F1}",CY);
    Gauge(c,382,122,89,.5f+Roll(s)/60,"ROLL",$"{Roll(s):F1}",G);
    Row(5,"VERT SPEED",$"{s.VertSpeed:F2} M/S");Row(6,"YAW RATE",$"{s.aircraft.rb.angularVelocity.y*Mathf.Rad2Deg:F2} DEG/S");
   }
  }else if(id==4||id==10){
   Row(0,"SELECTED",w?w.weaponName:"NONE");Row(1,"RELEASE",!s.Permitted(w)?"INHIBIT":st!=null&&st.Ready()?"READY":"HOLD");
   int n=2;
   foreach(var bank in s.aircraft.weaponStations){
    if(n>6||!bank.WeaponInfo)break;
    Row(n++,bank.WeaponInfo.shortName,$"{bank.Ammo} / {bank.FullAmmo}");
   }
   if(n<=6)Row(n,"QUEUE",s.PendingCount.ToString());
  }else if(id==5){
   Row(0,"DEPTH",$"{d:F1} M");Row(1,"ORDER",s.Submerged?$"{s.depth:F1} M":"SURFACE");
   Row(2,"DIFFERENCE",$"{(s.Submerged?s.depth:0)-d:F1} M");Row(3,"CLEARANCE",s.bottomClear<900?$"{s.bottomClear:F1} M":"--");
   Row(4,"VERTICAL",$"{s.VertSpeed:F1} M/S");Row(5,"PITCH",$"{Pitch(s):F1} DEG");Row(6,"OBSTACLE",s.obstacleAhead?$"{s.obstacleDist:F0} M":"CLEAR");
  }else if(id==7){
   for(int k=0;k<2;k++){
    var ds=k==0?s.doorT:s.torpDoorT;
    c.Text(12,k==0?36:222,k==0?"VERTICAL / LID TRAVEL":"TUBES / LID TRAVEL",WH);
    if(ds==null)continue;
    for(int j=0;j<ds.Length;j++){
     int x=13+48*(j%10),y=(k==0?62:250)+48*(j/10);
     c.Rect(x,y,41,41,G2);c.Fill(x+2,y+38-(int)(ds[j]*36),37,(int)(ds[j]*36),G2);c.Text(x+11,y+13,(j+1).ToString("00"),ds[j]>.01f?AMB:G);
    }
   }
   c.Text(14,312,$"IN QUEUE  {s.PendingCount}",CY);
  }else if(id==8){
   var tl=wm?wm.GetTargetList():null;
   Row(0,"SELECTED TRACKS",(tl?.Count??0).ToString());
   if(tl!=null)for(int j=0;j<Math.Min(6,tl.Count);j++)if(tl[j])Row(1+j,"TRACK "+(j+1),tl[j].unitName??"--");
  }else{
   Row(0,"HULL",p.code);Row(1,"MODE",Mode(s));Row(2,"MAST",$"{s.mastT*100:F0} %");
   Row(3,"STRUCTURE",$"{s.GetComponent<UnitPart>().hitPoints:F0} HP");
   Row(4,"AT BASE",s.AtBase?"YES":"NO");Row(5,"TORP RESERVE",s.torpReserve.ToString());Row(6,"RCS",$"{s.aircraft.RCS:F2}");
  }
 }
 	private static void Frame(Cv c, string title, Color32 col)
	{
		c.Clear(BG);
		c.Fill(0, 0, c.w, 20, new Color32((byte)8, (byte)34, (byte)28, byte.MaxValue));
		c.Text(6, 3, title, col);
		c.Text(c.w - 72, 3, DateTime.Now.ToString("HH:mm:ss"), G2);
		c.Rect(0, 0, c.w, c.h, G2);
	}

	private static void Bar(Cv c, int x, int y, int w, int h, float v, Color32 col, string label, string val)
	{
		c.Text(x, y + (h - 14) / 2, label, WH);
		int num = x + 110;
		c.Rect(num, y, w, h, G2);
		c.Fill(num + 2, y + 2, (int)((float)(w - 4) * Mathf.Clamp01(v)), h - 4, col);
		c.Text(num + w + 6, y + (h - 14) / 2, val, col);
	}

	private static void Gauge(Cv c, float cx, float cy, float r, float v, string label, string val, Color32 col)
	{
		for (int i = 0; i <= 30; i++)
		{
			float num = (float)Math.PI / 180f * (225f - (float)i * 9f);
			c.P((int)(cx + Mathf.Cos(num) * r), (int)(cy - Mathf.Sin(num) * r), G2);
			if (i % 3 == 0)
			{
				c.Line(cx + Mathf.Cos(num) * r * 0.85f, cy - Mathf.Sin(num) * r * 0.85f, cx + Mathf.Cos(num) * r, cy - Mathf.Sin(num) * r, G2);
			}
		}
		float num2 = (float)Math.PI / 180f * (225f - Mathf.Clamp01(v) * 270f);
		c.Line(cx, cy, cx + Mathf.Cos(num2) * r * 0.8f, cy - Mathf.Sin(num2) * r * 0.8f, col, 3);
		c.Fill((int)cx - 3, (int)cy - 3, 6, 6, col);
		c.Text((int)(cx - (float)(label.Length * 4)), (int)(cy + r * 0.35f), label, WH);
		c.Text((int)(cx - (float)(val.Length * 4)), (int)(cy + r * 0.35f + 15f), val, col);
	}

	private static float Heading(SubController s)
	{
		Vector3 forward = ((Component)s).transform.forward;
		return (Mathf.Atan2(forward.x, forward.z) * 57.29578f + 360f) % 360f;
	}

	private static float Pitch(SubController s)
	{
		return 0f - Mathf.DeltaAngle(0f, ((Component)s).transform.eulerAngles.x);
	}

	private static float Roll(SubController s)
	{
		return Mathf.DeltaAngle(0f, ((Component)s).transform.eulerAngles.z);
	}

	private static string Mode(SubController s)
	{
		if (!((Unit)s.aircraft).disabled)
		{
			if (!s.Submerged)
			{
				if (!s.FullySurfaced)
				{
					return "SURFACING";
				}
				return "SURFACED";
			}
			return "SUBMERGED";
		}
		return "ABANDONED";
	}

	private static void DrawShip(Cv c, SubController s)
	{
		Frame(c, "SHIP CONTROL  -  ATTITUDE / DEPTH", G);
		float num = Heading(s);
		float num2 = Pitch(s);
		float num3 = Roll(s);
		float num4 = 150f;
		float num5 = 170f;
		float num6 = 110f;
		for (int i = (int)(num5 - num6); (float)i <= num5 + num6; i++)
		{
			for (int j = (int)(num4 - num6); (float)j <= num4 + num6; j++)
			{
				float num7 = (float)j - num4;
				float num8 = (float)i - num5;
				if (!(num7 * num7 + num8 * num8 > num6 * num6))
				{
					float num9 = num3 * ((float)Math.PI / 180f);
					float num10 = (0f - num7) * Mathf.Sin(num9) + num8 * Mathf.Cos(num9) - num2 * 4f;
					c.P(j, i, (num10 < 0f) ? new Color32((byte)10, (byte)50, (byte)80, byte.MaxValue) : new Color32((byte)45, (byte)32, (byte)14, byte.MaxValue));
				}
			}
		}
		c.Ring(num4, num5, num6, G);
		for (int k = -20; k <= 20; k += 5)
		{
			float num11 = num5 + ((float)k + num2) * 4f;
			int num12 = ((k % 10 == 0) ? 40 : 20);
			if (Mathf.Abs(num11 - num5) < num6 - 10f)
			{
				c.Line(num4 - (float)num12, num11, num4 + (float)num12, num11, WH);
			}
		}
		c.Line(num4 - 70f, num5, num4 - 25f, num5, AMB, 3);
		c.Line(num4 + 25f, num5, num4 + 70f, num5, AMB, 3);
		c.Fill((int)num4 - 3, (int)num5 - 3, 6, 6, AMB);
		c.Text(40, 290, $"PITCH {num2:+0.0;-0.0}  ROLL {num3:+0.0;-0.0}", G);
		c.Rect(20, 318, 270, 26, G2);
		for (int l = -60; l <= 60; l += 5)
		{
			_ = (num + (float)l + 360f) % 360f;
			float num13 = 155f + ((float)l - (num - Mathf.Floor(num / 5f) * 5f)) * 2.1f;
			if (!(num13 < 22f) && !(num13 > 288f))
			{
				Mathf.Round(num / 5f);
				c.Line(num13, 318f, num13, 326f, G);
			}
		}
		c.Fill(153, 312, 4, 8, AMB);
		c.Text(118, 330, $"HDG {num:000.0}", AMB);
		float num14 = Mathf.Max(0f, s.DeckDepth);
		int num15 = 300;
		c.Rect(num15, 28, 70, 316, G2);
		for (int m = -6; m <= 6; m++)
		{
			float num16 = Mathf.Round(num14 / 10f) * 10f + (float)m * 10f;
			if (!(num16 < 0f))
			{
				float num17 = 186f + (num16 - num14) * 2.4f;
				if (!(num17 < 32f) && !(num17 > 340f))
				{
					c.Line(num15, num17, num15 + 10, num17, G);
					c.Text(num15 + 14, (int)num17 - 7, ((int)num16).ToString().PadLeft(4), G);
				}
			}
		}
		if (s.Submerged)
		{
			float num18 = 186f + (s.depth - num14) * 2.4f;
			if (num18 > 32f && num18 < 340f)
			{
				c.Line(num15 - 6, num18, num15 + 70, num18, CY, 2);
				c.Text(num15 - 4, (int)num18 + 3, "ORD", CY);
			}
		}
		c.Fill(num15 + 2, 176, 66, 20, BG);
		c.Rect(num15 + 2, 176, 66, 20, AMB, 2);
		c.Text(num15 + 8, 179, $"{num14:F0} m", AMB);
		int num19 = 380;
		c.Rect(num19, 28, 126, 316, G2);
		string[,] array = new string[9, 2]
		{
			{
				"MODE",
				Mode(s)
			},
			{
				"SPEED",
				$"{s.Speed * 1.944f:F1} kn"
			},
			{
				"THROT",
				$"{s.throttleCmd * 100f:F0} %"
			},
			{
				"RUDDER",
				string.Format("{0} {1:F0}", (s.steerCmd < 0f) ? "L" : "R", Mathf.Abs(s.steerCmd * 25f))
			},
			{
				"V/S",
				$"{s.VertSpeed:+0.0;-0.0} m/s"
			},
			{
				"ORD DP",
				s.Submerged ? $"{s.depth:F0} m" : "--"
			},
			{
				"KEEL",
				(s.bottomClear < 900f) ? $"{s.bottomClear:F0} m" : "DEEP"
			},
			{
				"SHAFT",
				$"{s.Rpm:F0} RPM"
			},
			{ "MAST", $"{s.mastT*100:F0} %" }
		};
		for (int n = 0; n < array.GetLength(0); n++)
		{
			c.Text(num19 + 6, 36 + n * 34, array[n, 0], WH);
			c.Text(num19 + 6, 52 + n * 34, array[n, 1], n switch
			{
				8 => RED, 
				0 => s.Submerged ? CY : G, 
				_ => G, 
			});
		}
		c.Text(20, 356, s.obstacleAhead ? $"!! OBSTACLE AHEAD {s.obstacleDist:F0} m - RISE !!" : "DEPTH Q/E   RUDDER A/D   G DIVE/SURFACE", s.obstacleAhead ? RED : G2);
	}

	private static void DrawDepth(Cv c, SubController s)
	{
		Frame(c, "DEPTH / TRIM  HISTORY  (15 min)", CY);
		int num = 14;
		int num2 = 30;
		int num3 = 340;
		int num4 = 240;
		c.Rect(num, num2, num3, num4, G2);
		float num5 = 60f;
		foreach (float item in s.depthLog)
		{
			num5 = Mathf.Max(num5, item + 20f);
		}
		num5 = Mathf.Max(num5, s.depth + 20f);
		num5 = Mathf.Ceil(num5 / 50f) * 50f;
		for (int i = 0; i <= 5; i++)
		{
			int num6 = num2 + i * num4 / 5;
			c.Line(num, num6, num + num3, num6, G3);
			c.Text(num + 2, num6 + 1, $"{num5 * (float)i / 5f:F0}", G2);
		}
		List<float> depthLog = s.depthLog;
		float num7 = -1f;
		float y = -1f;
		for (int j = 0; j < depthLog.Count; j++)
		{
			float num8 = (float)(num + num3) - (float)(depthLog.Count - 1 - j) * ((float)num3 / 90f);
			float num9 = (float)num2 + depthLog[j] / num5 * (float)num4;
			if (num7 >= 0f)
			{
				c.Line(num7, y, num8, num9, G, 2);
			}
			num7 = num8;
			y = num9;
		}
		if (s.Submerged)
		{
			float num10 = (float)num2 + s.depth / num5 * (float)num4;
			c.Line(num, num10, num + num3, num10, CY);
			c.Text(num + num3 - 90, (int)num10 - 15, $"ORD {s.depth:F0}", CY);
		}

 c.Text(368,72,"DEPTH M",WH);c.Text(368,100,$"{Mathf.Max(0,s.DeckDepth):F1}",CY,2);
 c.Text(368,174,"V/S M/S",WH);c.Text(368,204,$"{s.VertSpeed:F1}",G,2);
 c.Text(14,306,$"TRIM {Pitch(s):F2}    HEEL {Roll(s):F2}    {Mode(s)}",G);
 }
 	private static void DrawNav(Cv c, SubController s)
	{
		Frame(c, "NAVIGATION", CY);
		Vector3 position = ((Component)s).transform.position;
		GlobalPosition val = default;
		try
		{
			val = GlobalPositionExtensions.ToGlobalPosition(position);
		}
		catch
		{
		}
		if (Time.time > trackAt)
		{
			trackAt = Time.time + 5f;
			track.Add(new Vector3(val.x, 0f, val.z));
			if (track.Count > 240)
			{
				track.RemoveAt(0);
			}
		}
		int num = 10;
		int num2 = 28;
		int num3 = 330;
		int num4 = 330;
		c.Rect(num, num2, num3, num4, G2);
		for (int i = 1; i < 6; i++)
		{
			c.Line(num + i * num3 / 6, num2, num + i * num3 / 6, num2 + num4, G3);
			c.Line(num, num2 + i * num4 / 6, num + num3, num2 + i * num4 / 6, G3);
		}
		float num5 = (float)num3 / 12000f;
		Vector3 val2 = new Vector3(val.x, 0f, val.z);
		Vector3 val3 = Vector3.zero;
		bool flag = false;
		foreach (Vector3 item in track)
		{
			Vector3 val4 = item - val2;
			Vector3 val5 = new Vector3((float)(num + num3 / 2) + val4.x * num5, 0f, (float)(num2 + num4 / 2) - val4.z * num5);
			if (flag)
			{
				c.Line(val3.x, val3.z, val5.x, val5.z, AMB, 2);
			}
			val3 = val5;
			flag = true;
		}
		float num6 = Heading(s) * ((float)Math.PI / 180f);
		float num7 = num + num3 / 2;
		float num8 = num2 + num4 / 2;
		c.Line(num7, num8, num7 + Mathf.Sin(num6) * 30f, num8 - Mathf.Cos(num6) * 30f, CY, 2);
		c.Fill((int)num7 - 3, (int)num8 - 3, 7, 7, CY);
		c.Text(num + 4, num2 + num4 - 16, "GRID 2 km   N UP", G2);
		int x = 348;
		string[,] array = new string[8, 2]
		{
			{
				"POS X",
				$"{val.x / 1000f:F2} km"
			},
			{
				"POS Z",
				$"{val.z / 1000f:F2} km"
			},
			{
				"COURSE",
				$"{Heading(s):000.0}"
			},
			{
				"SPEED",
				$"{s.Speed * 1.944f:F1} kn"
			},
			{
				"DEPTH",
				$"{Mathf.Max(0f, s.DeckDepth):F0} m"
			},
			{
				"KEEL",
				(s.bottomClear < 900f) ? $"{s.bottomClear:F0} m" : "DEEP"
			},
			{
				"TRACK",
				$"{track.Count * 5 / 60} min"
			},
			{
				"CLOCK",
				DateTime.Now.ToString("HH:mm")
			}
		};
		for (int j = 0; j < array.GetLength(0); j++)
		{
			c.Text(x, 32 + j * 40, array[j, 0], WH);
			c.Text(x, 48 + j * 40, array[j, 1], CY);
		}
	}

	private static void DrawLed(Cv c, SubController s, string n)
	{
		c.Clear(LEDBG);
		string s2;
		string s3;
		switch (n)
		{
		case "led_depth":
			s2 = "DEPTH m";
			s3 = $"{Mathf.Max(0f, s.DeckDepth):0000}";
			break;
		case "led_ordep":
			s2 = "ORD DEPTH";
			s3 = (s.Submerged ? $"{s.depth:0000}" : "----");
			break;
		case "led_speed":
			s2 = "SPEED kn";
			s3 = $"{Mathf.Abs(s.Speed) * 1.944f:00.0}";
			break;
		case "led_course":
			s2 = "COURSE";
			s3 = $"{Heading(s):000}";
			break;
		case "led_rpm":
			s2 = "SHAFT RPM";
			s3 = $"{s.Rpm:000}";
			break;
		case "led_pitch":
			s2 = "PITCH";
			s3 = $"{Pitch(s):+0.0;-0.0}";
			break;
		default:
			s2 = "TIME";
			s3 = DateTime.Now.ToString("HHmm");
			break;
		}
		c.Text(8, 4, s2, LEDD);
		c.Text(14, 22, s3, LED, 3);
	}

	static LiveScreens()
	{
	}
}
