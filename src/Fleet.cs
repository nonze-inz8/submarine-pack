using UnityEngine;
using System;
using System.Linq;
using System.Collections.Generic;
namespace Akula941;
public sealed class Fleet {
 public readonly string id,title,key,code,primary;
 public readonly float length,beam,mass,deck,surface,submerged,yaw,limit,rcs;
 public readonly int cells,blocks,tubes;
 public readonly Color tint;
 public readonly string[] options,underwater;
 Fleet(string id,string title,string code,float length,float beam,float tons,float deck,float surfaced,float submerged,float yaw,float limit,float rcs,int cells,int blocks,int tubes,string color,string options,string underwater){
  this.id=id;this.title=title;this.key=id=="Akula"?"LVT_Leviathan":"LVT_"+id;this.code=code;
  this.length=length;this.beam=beam;mass=tons*1000;this.deck=deck;surface=surfaced*.514444f;this.submerged=submerged*.514444f;this.yaw=yaw;this.limit=limit;this.rcs=rcs;this.cells=cells;this.blocks=blocks;this.tubes=tubes;UnityEngine.ColorUtility.TryParseHtmlString("#"+color,out var c);tint=c;
  this.options=options.Split(' ');this.underwater=underwater.Split(' ');primary=cells==0?this.underwater[0]:this.options[0];
 }
 public static readonly Fleet[] All={
 new Fleet("Borei","PROJECT 955  /  BOREI","B955",170,13.5f,24000,7.66f,15,29,2.3f,50,32,16,2,8,"18DDF4","Bulava Bulava_U Sineva Bark Compact Orion_U Ladoga_U Kalibr Kalibr_NK Oniks Zircon Zircon_M Burevestnik","Fizik Fizik_3 Kit Wake Shkval Shkval_2 Calibr_PL RE1 Zapad"),
 new Fleet("Ohio","SSBN-726  /  OHIO MK II","OHIO",170.688f,12.8f,19000,8.12f,15,25,1.95f,45,30,24,3,4,"F8B83F","Trident_D5 Trident_III M51 Compact Orion_U Ladoga_U Tomahawk Tomahawk_V LRASM_SL Harpoon ASROC","Mk48 Mk48_8 Mk54 Spearfish Seehecht Sea_Lance Captor_SL"),
 new Fleet("Akula","PROJECT 941  /  AKULA","A941",172.8f,23.3f,48000,7.59f,14,26,1.62f,55,46,20,2,6,"FF6547","Sturgeon Bulava Bulava_U Sineva Bark Compact Orion_U Ladoga_U Kalibr Oniks Zircon_M Burevestnik","Fizik Fizik_3 Kit Wake Shkval Shkval_2 Calibr_PL RE1 Zapad"),
 new Fleet("Columbia","SSBN-826  /  COLUMBIA","C826",170.688f,13.1f,20800,8.58f,16,25,2.52f,50,28,16,2,4,"39B5FF","Trident_LE Trident_D5 Trident_III M51 Compact Orion_U Ladoga_U Tomahawk Tomahawk_V LRASM_SL Harpoon ASROC","Mk48 Mk48_8 Mk54 Spearfish Seehecht Sea_Lance Captor_SL"),
 new Fleet("Belgorod","PROJECT 09852  /  BELGOROD","K329",184,18.2f,30000,6.25f,13,31,1.8f,100,39,0,0,6,"32F1C8","","Poseidon Fizik Fizik_3 Kit Shkval Shkval_2 Calibr_PL Zapad Wake")};
 public static Fleet Get(int i)=>All[Mathf.Clamp(i,0,4)];
 public static bool Is(UnitDefinition d){if(!d)return false;foreach(var f in All)if(f.key==d.jsonKey)return true;return false;}
 public static Pack Read(string id){
  using(var s=typeof(Plugin).Assembly.GetManifestResourceStream("Akula941."+id+".bin.gz")){
   if(s==null)throw new Exception("missing fleet pack "+id);
   return Pack.Load(s);
  }
 }
}
