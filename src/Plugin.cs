using System;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;

[BepInPlugin("tsukifumineko.whiteknukles.multiplayer","WhiteKnukles Multiplayer","6.0.4")]
public sealed class MultiplayerPlugin:BaseUnityPlugin {
 void Awake(){gameObject.AddComponent<KnucklePanel>();}
}

public partial class KnucklePanel {
 static readonly Dictionary<ulong,Peer> peers=new Dictionary<ulong,Peer>();
 static readonly Dictionary<UT_SimpleAnimatorController,string> gates=new Dictionary<UT_SimpleAnimatorController,string>();
 void Start(){driver=this;Install();}
 static bool Alive(KeyValuePair<ulong,Peer> pair)=>pair.Value.body!=null&&!pair.Value.dead&&Time.unscaledTime-pair.Value.last<4f;
 static Transform Nearest(Vector3 point){
  var local=ENT_Player.GetPlayer();
  Transform best=local!=null&&!local.IsDead()&&!observer?local.transform:null;
  float distance=best==null?float.PositiveInfinity:(point-best.position).sqrMagnitude;
  foreach(var pair in peers){
   if(!Alive(pair))continue;
   var d=(pair.Value.body.position-point).sqrMagnitude;
   if(d<distance){best=pair.Value.body;distance=d;}
  }
  return best;
 }
 static bool Waiting(Vector3 point){
  var local=ENT_Player.GetPlayer();
  if(!observer&&local!=null&&!local.IsDead()&&local.transform.position.y<point.y+.25f)return true;
  foreach(var pair in peers)if(Alive(pair)&&pair.Value.body.position.y<point.y+.25f)return true;
  return false;
 }
 static bool Gate(UT_SimpleAnimatorController __instance,string __0){
  if(!active||string.IsNullOrEmpty(__0))return true;
  var path=(__instance.name+" "+__0).ToLowerInvariant();
  if(!path.Contains("gate")&&!path.Contains("hatch")&&!path.Contains("airlock")&&!path.Contains("silo"))return true;
  if(!path.Contains("silo"))Reach(__instance.transform);
  if(!__0.EndsWith(":true",StringComparison.OrdinalIgnoreCase)){gates.Remove(__instance);return true;}
  if(!Waiting(__instance.transform.position))return true;
  gates[__instance]=__0;return false;
 }
 static void CheckGates(){
  if(gates.Count==0)return;
  foreach(var pair in new List<KeyValuePair<UT_SimpleAnimatorController,string>>(gates)){
   if(pair.Key!=null&&Waiting(pair.Key.transform.position))continue;
   gates.Remove(pair.Key);
   if(pair.Key!=null)pair.Key.SetAnimatorBool(pair.Value);
  }
 }
}
