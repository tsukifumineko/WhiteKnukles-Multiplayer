using System;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;

[BepInPlugin("tsukifumineko.whiteknukles.multiplayer","WhiteKnukles Multiplayer","6.0.5")]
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
 sealed class Rally {
  public Vector3 point;
  public HashSet<ulong> arrived=new HashSet<ulong>();
 }
 static readonly Dictionary<int,Rally> rallies=new Dictionary<int,Rally>();
 static readonly HashSet<int> released=new HashSet<int>();
 static readonly HashSet<ulong> players=new HashSet<ulong>();
 static float nextGateCheck;
 static string gateStatus="";
 static void ResetGates(){
  gates.Clear();rallies.Clear();released.Clear();players.Clear();gateStatus="";nextGateCheck=0;
 }
 static bool Gate(UT_SimpleAnimatorController __instance,string __0){
  if(!active||string.IsNullOrEmpty(__0)||!WorldReady()||CL_GameManager.IsLoading())return true;
  var path=(__instance.name+" "+__instance.transform.parent?.name+" "+__0).ToLowerInvariant();
  if(!path.Contains("gate")&&!path.Contains("hatch")&&!path.Contains("airlock")&&!path.Contains("silo"))return true;
  if(!__0.EndsWith(":true",StringComparison.OrdinalIgnoreCase)&&!__0.EndsWith(":false",StringComparison.OrdinalIgnoreCase))return true;
  var t=__instance.transform;
  int key=LayoutKey(t);
  if(released.Contains(key))return true;
  if(!Master&&session.GetData("wk_door"+key.ToString("X8"))==epoch){released.Add(key);return true;}
  // Ignore setup calls made before anyone approaches this door.
  var near=Nearest(t.position);
  if(!rallies.ContainsKey(key)&&(near==null||(near.position-t.position).sqrMagnitude>36))return true;
  if(!rallies.ContainsKey(key))rallies[key]=new Rally{point=t.position};
  Reach(t);
  if(!Master&&!reached.Contains(key))AskGate(key,t.position);
  gates[__instance]=__0;return false;
 }
 static void CheckGates(){
  if(!active||token==null||Time.unscaledTime<nextGateCheck)return;
  nextGateCheck=Time.unscaledTime+.25f;
  if(players.Count==0){
   var data=(session.GetData("wk_run6")??"").Split(':');
   if(data.Length==3&&data[0]==epoch)foreach(var s in data[2].Split(','))if(ulong.TryParse(s,out ulong id))players.Add(id);
  }
  players.RemoveWhere(id=>id!=Steamworks.SteamClient.SteamId.Value&&!allowed.Contains(id));
  gateStatus="";
  foreach(var entry in rallies){
   var key=entry.Key;var rally=entry.Value;
   if(released.Contains(key))continue;
   string field="wk_door"+key.ToString("X8");
   if(!Master){
    if(session.GetData(field)==epoch)released.Add(key);
    else gateStatus="WAITING FOR TEAM";
    continue;
   }
   var local=ENT_Player.GetPlayer();int total=0,here=0;
   if(!observer&&local!=null&&!local.IsDead()){
    total++;
    if((local.transform.position-rally.point).sqrMagnitude<=36)rally.arrived.Add(leaderId);
    if(rally.arrived.Contains(leaderId))here++;
   }
   foreach(ulong id in players){
    if(id==leaderId||!allowed.Contains(id))continue;
    if(peers.TryGetValue(id,out var peer)&&peer.dead)continue;
    total++;
    if(peer!=null&&Time.unscaledTime-peer.last<4&&(peer.target-rally.point).sqrMagnitude<=36)rally.arrived.Add(id);
    if(rally.arrived.Contains(id))here++;
   }
   if(RunChecks.CanRelease(players.Count,total,here)&&session.SetData(field,epoch))released.Add(key);
   else gateStatus="WAITING FOR TEAM   "+here+" / "+total;
  }
  if(gates.Count==0)return;
  foreach(var pair in new List<KeyValuePair<UT_SimpleAnimatorController,string>>(gates)){
   if(pair.Key!=null&&!released.Contains(LayoutKey(pair.Key.transform)))continue;
   gates.Remove(pair.Key);
   if(pair.Key!=null)pair.Key.SetAnimatorBool(pair.Value);
  }
 }
}
