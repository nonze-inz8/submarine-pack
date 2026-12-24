using System;using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine;
using NuclearOption.PhysicalHUD;
namespace Akula941;

[DefaultExecutionOrder(9000)]
public sealed class Hud:MonoBehaviour {
 static string warning; static float until;
 public static void ShowWarning(string text,float duration){warning=text;until=Time.time+duration;}
 SubController s;bool inside;PhysicalHUDRoot root;bool wasPhysical;
 readonly Dictionary<Behaviour,bool> hidden=new Dictionary<Behaviour,bool>();
 static readonly Color green=new Color(.42f,1,.64f), amber=new Color(1,.69f,.22f), white=new Color(.9f,.96f,1);
 Texture panel,ship,rocket,fish,wing;Canvas overlay;
 RectTransform strip;
 readonly List<RawImage> icons=new List<RawImage>();
 readonly List<Text> labels=new List<Text>();
 Font font;
 void Visible(bool v){if(overlay&&overlay.enabled!=v)overlay.enabled=v;}
 void Create(){
  var go=new GameObject("Leviathan / instruments",typeof(RectTransform),typeof(Canvas));
  DontDestroyOnLoad(go);
  overlay=go.GetComponent<Canvas>();overlay.renderMode=RenderMode.ScreenSpaceOverlay;overlay.sortingOrder=910;
  strip=new GameObject("Readout",typeof(RectTransform)).GetComponent<RectTransform>();strip.SetParent(go.transform,false);
  strip.anchorMin=strip.anchorMax=new Vector2(.5f,0);strip.pivot=new Vector2(.5f,0);strip.sizeDelta=new Vector2(960,90);
  font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
 }
 void Place(RectTransform tr,float x,float y,float w,float h){
  tr.anchorMin=tr.anchorMax=tr.pivot=Vector2.up;
  tr.anchoredPosition=new Vector2(x,-y);tr.sizeDelta=new Vector2(w,h);
 }
 T Slot<T>(List<T> slots,int index) where T:Graphic{
  if(index==slots.Count){
   var g=new GameObject("LV",typeof(RectTransform));g.transform.SetParent(strip,false);
   var item=g.AddComponent<T>();item.raycastTarget=false;slots.Add(item);
  }
  var v=slots[index];if(!v.enabled)v.enabled=true;return v;
 }
 static Hud instance;
 void Awake(){instance=this;}
 public static void BeforeMap(){
  if(instance && instance.s && DynamicMap.AllowedToOpen){instance.Restore();instance.s=null;}
 }
 public static void AfterMap(DynamicMap __instance){
  if(!DynamicMap.mapMaximized||!Plugin.IsLocalLeviathan(out var sub)||!sub)return;
  if(__instance.maximizedMapCanvas)__instance.maximizedMapCanvas.enabled=true;
  if(!__instance.gameObject.activeSelf)DynamicMap.EnableCanvas(true);
  if(__instance.mapImage){
   foreach(var canvas in __instance.mapImage.GetComponentsInParent<Canvas>(true))canvas.enabled=true;
  }
 }
 void OnDestroy(){Restore();instance=null;if(overlay)Destroy(overlay.gameObject);}
 float next;
 int ammo,total,open;bool tube,allowed,ready,cruise;
 string speed,current,target,weapon,amount,course;
 void Hide(Behaviour b){if(!b||hidden.ContainsKey(b))return;
  var map=DynamicMap.i;
  if(map&&b is Canvas&&(b==map.maximizedMapCanvas||b.transform.IsChildOf(map.transform)))return;
  hidden[b]=b.enabled;if(b.enabled)b.enabled=false;}
 void Mask(Component c){if(!c)return;foreach(var canvas in c.GetComponentsInChildren<Canvas>(true))Hide(canvas);}
 void Restore(){Visible(false);
  foreach(var e in hidden)if(e.Key)e.Key.enabled=e.Value;
  hidden.Clear();
  if(root&&wasPhysical&&(!HUDModeManager.i||HUDModeManager.i.IsPhysical3D))root.SetHUDActive(true);
  root=null;wasPhysical=false;
 }
 void OnDisable(){Restore();s=null;}
 void LateUpdate(){
  if(DynamicMap.mapMaximized||!Plugin.IsLocalLeviathan(out var v)||!v||!v.aircraft){
   if(s||hidden.Count>0||root)Restore();
   s=null;return;
  }
  bool cockpit=v.InCockpit&&!TubeLink.Active;
  if(s!=v||inside!=cockpit||root!=PhysicalHUDRoot.i){
   Restore();s=v;inside=cockpit;next=0;
   var f=FlightHud.i;
   if(f){Hide(R.Get<Canvas>(f,"canvas"));Mask(f);}
   Mask(HeadMountedDisplay.i);Hide(HeadMountedDisplay.i);Hide(HUDAppManager.i);
   root=PhysicalHUDRoot.i;wasPhysical=root&&root.gameObject.activeSelf;
   if(wasPhysical)root.SetHUDActive(false);
   if(inside)Mask(CombatHUD.i);
   ship=Plugin.ResSprite("h_"+v.Profile.id)?.texture;panel=Plugin.ResSprite("panel_"+v.Profile.id)?.texture;
   wing=Plugin.ResSprite("symbol_cruise")?.texture;rocket=Plugin.ResSprite("symbol_vls")?.texture;fish=Plugin.ResSprite("symbol_tube")?.texture;
  }
  if(inside)LiveScreens.Drive(s);
  if(TubeLink.Active||Time.timeScale==0||NuclearOption.UI.LeaderboardMenu.IsOpen()){Visible(false);next=0;return;}
  if(Time.unscaledTime<next)return;
  next=Time.unscaledTime+.1f;
  var p=s.Profile;var st=s.aircraft.weaponManager?.currentWeaponStation;
  var w=st?.WeaponInfo;var r=w&&w.weaponPrefab?w.weaponPrefab.GetComponent<FleetRound>():null;
  tube=r?r.tube:p.cells==0;cruise=r&&r.winged;
  total=0;ammo=0;open=0;
  if(st!=null)foreach(var m in st.Weapons)if(m){total++;if(m.ammo>0)ammo++;}
  var doors=tube?s.torpDoorT:s.doorT;
  if(doors!=null)foreach(var f in doors)if(f>.95f)open++;
  allowed=s.Permitted(w);ready=allowed&&ammo>0&&st!=null&&st.Ready();
  speed=(s.Speed*1.943844f).ToString("0.0");current=(-Mathf.Max(0,s.DeckDepth)).ToString("0");target=s.Submerged?(-s.depth).ToString("0"):"0";
  weapon=w&&!string.IsNullOrEmpty(w.shortName)?w.shortName:"EMPTY";amount=$"AMMO   {ammo} / {total}";
  course=$"HDG  {Mathf.RoundToInt(s.transform.eulerAngles.y)%360:000}°";
  Draw();
 }
 void Draw(){
   if(!overlay)Create();Visible(true);
   float scale=Mathf.Min(Screen.width*.93f/960f,Mathf.Max(.82f,Screen.height/1080f));
   strip.localScale=new Vector3(scale,scale,1);
   strip.anchoredPosition=new Vector2(0,12*scale);
   int imageIdx=0,b=0;
   var p=s.Profile;var c=p.tint;
   void Image(float x,float y,float w,float h,Color color,Texture t=null){
    var v=Slot(icons,imageIdx++);Place(v.rectTransform,x,y,w,h);v.color=color;v.texture=t?t:Texture2D.whiteTexture;
   }
   void Txt(float x,float y,float w,float h,int size,Color color,string str){
    var v=Slot(labels,b++);Place(v.rectTransform,x,y,w,h);
    v.font=font;v.fontStyle=FontStyle.Bold;v.fontSize=size;v.color=color;v.text=str;v.alignment=TextAnchor.MiddleCenter;
    v.horizontalOverflow=HorizontalWrapMode.Overflow;v.verticalOverflow=VerticalWrapMode.Overflow;
   }
 Image(0,0,960,90,Color.white,panel);
   Image(12,6,220,43,c,ship);
   Txt(3,48,238,19,14,c,p.title);
   Txt(3,65,238,18,12,white,course+"     "+(s.Submerged?"SUBMERGED":"SURFACE"));
   void Gauge(int x,string title,string val,string unit){
    Txt(x,7,106,18,13,white,title);
    Txt(x,22,106,42,29,c,val);
    Txt(x,62,106,19,12,white,unit);
   }
   Color wc=allowed?c:new Color(.42f,.48f,.52f,.72f);
   Color wt=allowed?white:new Color(.52f,.56f,.60f,.80f);
   Gauge(244,"SPEED",speed,"KTS");Gauge(350,"DEPTH",current,"METRES");Gauge(456,"ORDER",target,"METRES");
   Image(573,14,26,60,wc,tube?fish:cruise?wing:rocket);
   Txt(602,10,154,22,weapon.Length>16?12:14,wt,weapon);
   Txt(602,33,154,22,14,wc,amount);
   Txt(602,58,154,19,12,wt,(tube?"TUBES":"VLS")+"   /   "+s.PendingCount+" QUEUED");
   int cols=Mathf.Max(1,(total+1)/2);
   for(int i=0;i<total;i++){
    float bw=172f/cols;Image(771+bw*(i%cols),12+12*(i/cols),bw-2,8,i<ammo?wc:new Color(.16f,.24f,.3f));
   }
   void Tag(int x,int w,string label,bool ok){
    Color a=ok?green:amber;Image(x,39,w,19,new Color(a.r,a.g,a.b,.16f));Txt(x,39,w,19,12,a,label);
   }
   Tag(771,51,ready?"READY":ammo==0?"EMPTY":!allowed?"LOCK":"WAIT",ready);
   var mmInfo=s.aircraft.weaponManager?.currentWeaponStation?.WeaponInfo;
   bool isSubSlbm=mmInfo&&mmInfo.weaponPrefab&&mmInfo.weaponPrefab.TryGetComponent<MarineMissile>(out var mmc)&&mmc.hasWaterCap;
   Tag(825,52,allowed?"DEPTH":(isSubSlbm?"DEEP":"SURFACE"),allowed);
   Tag(880,63,open>0?"OPEN "+open:s.PendingCount>0?"MOVING":"CLOSED",open>0);
   string limitTxt=tube?"RESERVE   "+s.torpReserve:(!allowed?(isSubSlbm?"RISE < 55 M":"SURFACE TO FIRE"):(isSubSlbm?"MAX DEPTH   55 M":"SURFACE ONLY"));
   Txt(765,60,183,19,12,allowed?white:amber,limitTxt);
   if(s.defense!=null){
    var df=s.defense;
    bool isAdc=df.mode==DefenseMode.AcousticDecoy;
    // Compact Countermeasure Hotbar with live charge fill bar
    Image(0,-28,960,24,new Color(.02f,.05f,.07f,.88f));
    Image(6,-25,112,18,isAdc?new Color(c.r,c.g,c.b,.28f):new Color(.12f,.18f,.22f,.7f));
    Txt(6,-25,112,18,12,isAdc?green:white,$"ADC  x{df.adcAmmo}");
    Image(124,-25,112,18,!isAdc?new Color(c.r,c.g,c.b,.28f):new Color(.12f,.18f,.22f,.7f));
    Txt(124,-25,112,18,12,!isAdc?green:white,$"ATT  x{df.attAmmo}");
    // Charge bar background & animated fill
    float barX=248f, barW=340f;
    Image(barX,-23,barW,14,new Color(.10f,.17f,.22f,.92f));
    float frac=df.charging?Mathf.Clamp01(df.chargeTime/SubDefense.HoldDuration):0f;
    if(frac>0.005f)Image(barX,-23,barW*frac,14,frac>0.85f?green:amber);
    Txt(barX,-25,barW,18,11,df.charging?Color.black:white,df.charging?$"DEPLOYING {(isAdc?"ADC":"ATT")}  {frac*100f:0}%":"HOLD FLARE TO LAUNCH CM");
   }
   if(s.damage!=null&&(s.damage.BreachCount>0||s.damage.floodLevel>0.01f||s.damage.sinking)){
    var dm=s.damage;
    Color dc=dm.sinking||dm.floodLevel>0.5f?new Color(1f,.28f,.22f):amber;
    string dmgTxt=dm.sinking?$"CRITICAL — SINKING!  •  FLOOD {dm.floodLevel*100f:0}%":$"HULL {dm.hullIntegrity*100f:0}%  •  FLOOD {dm.floodLevel*100f:0}%  •  BREACH {dm.BreachCount}";
    Txt(596,-25,360,18,12,dc,dmgTxt);
   }
   if(s.acoustics!=null){
    var ac=s.acoustics;
    Image(0,-52,960,20,new Color(.02f,.05f,.07f,.86f));
    float nPct=ac.NoisePercent;
    Color nCol=nPct>75f?new Color(1f,.32f,.25f):(nPct>40f?amber:green);
    Txt(6,-52,92,20,11,white,$"NOISE  {nPct:0}%");
    float nBarX=104f, nBarW=240f;
    Image(nBarX,-47,nBarW,10,new Color(.10f,.17f,.22f,.92f));
    if(nPct>1f)Image(nBarX,-47,nBarW*Mathf.Clamp01(nPct/100f),10,nCol);
    float km=ac.DetectRangeMeters/1000f;
    Txt(354,-52,180,20,11,nCol,$"SONAR  {km:0.0} KM" + (ac.IsTransientActive?"  •  "+ac.transientLabel:""));
    string badge=ac.GetHudStatusBadge(out Color bCol);
    Image(710,-49,242,14,new Color(bCol.r,bCol.g,bCol.b,.20f));
    Txt(710,-52,242,20,11,bCol,badge);
   }
   if(until>Time.time)Txt(0,-82,960,30,17,amber,warning);
  for(int j=imageIdx;j<icons.Count;j++)icons[j].enabled=false;
   for(int j=b;j<labels.Count;j++)labels[j].enabled=false;
 }
}

