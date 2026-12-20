using UnityEngine;
using Steamworks;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class KnucklePanel {
 static bool fallen;
 static ulong watching;
 static float restartUntil,scanGate,checkRestart;
 static string restartParent="";
 static M_Level gateRoom;
 static readonly List<Transform> exits=new List<Transform>();
 static readonly HashSet<int> reached=new HashSet<int>();
 static void ClearRecovery(){
  fallen=false;watching=0;restartUntil=scanGate=checkRestart=0;restartParent="";
  gateRoom=null;exits.Clear();reached.Clear();
 }
 // Keep the native Kill cleanup, but skip the single-player game-over transition.
 static bool OnDefeat(){
  if(!active||!WorldReady()||CL_GameManager.IsLoading()||CL_GameManager.gMan==null||CL_GameManager.gMan.isPaused||ENT_Player.GetPlayer()==null||!ENT_Player.GetPlayer().IsDead()||session.Id.Value==0||session.MemberCount<2)return true;
  fallen=observer=true;watching=0;
  Notice("Waiting for a teammate to reach a gate");
  return false;
 }
 static Transform Watch(bool cycle){
  ulong first=0,next=0;bool found=false;
  foreach(var pair in peers){
   if(!Alive(pair))continue;
   if(first==0)first=pair.Key;
   if(found&&next==0)next=pair.Key;
   if(pair.Key==watching)found=true;
  }
  if(!found||cycle)watching=next!=0?next:first;
  return watching==0?null:peers[watching].body;
 }
 static void ReturnAt(Vector3 pos){
  if(!fallen||!active||!WorldReady()||CL_GameManager.IsLoading())return;
  var p=ENT_Player.GetPlayer();if(p==null)return;
  p.Revive();p.Teleport(pos);p.ResetFallingHeight();p.ResetCameraInterpolation();
  p.UnlockInteraction();p.UnlockCamera();fallen=observer=false;watching=0;
  Notice("Revived at gate");
 }
 static void Reach(Transform gate){
  if(token==null||wireEpoch!=epoch||gate==null||!gate.gameObject.activeInHierarchy)return;
  int key=LayoutKey(gate);if(reached.Contains(key))return;
  var p=ENT_Player.GetPlayer();
  Transform near=!observer&&p!=null&&!p.IsDead()?p.transform:null;
  float best=near==null?float.MaxValue:(near.position-gate.position).sqrMagnitude;
  if(!Master){
   if(near==null||best>16)return;
   using var req=new System.IO.MemoryStream();using var writer=new System.IO.BinaryWriter(req);
   writer.Write(token);writer.Write((byte)7);writer.Write(key);WriteVec(writer,gate.position);
   var bytes=req.ToArray();
   if(SteamNetworking.SendP2PPacket((SteamId)leaderId,bytes,bytes.Length,Channel,P2PSend.Reliable))reached.Add(key);
   return;
  }
  foreach(var pair in peers)if(Alive(pair)){
   float dist=(pair.Value.target-gate.position).sqrMagnitude;
   if(dist<best){best=dist;near=pair.Value.body;}
  }
  if(near==null||best>16)return;
  GatePulse(key,near.position,gate.position);
 }
 static void GatePulse(int key,Vector3 position,Vector3 gatePoint){
  if(Master&&!rallies.ContainsKey(key))rallies[key]=new Rally{point=gatePoint};
  if(!Master||token==null||!reached.Add(key))return;
  Vector3 spawn=position+Vector3.up*.15f;
  using var m=new System.IO.MemoryStream();using var w=new System.IO.BinaryWriter(m);
  w.Write(token);w.Write((byte)6);WriteVec(w,spawn);
  SendAll(m.ToArray(),P2PSend.Reliable);ReturnAt(spawn);
 }
 static void RecoveryTick(float now){
  if(CL_GameManager.IsLoading()||CL_GameManager.gMan==null)return;
  ScanGates(now);
  CheckGates();
  if(!Master){
   if(now<checkRestart)return;checkRestart=now+.5f;
   var msg=(session.GetData("wk_restart")??"").Split(':');
   if(msg.Length!=3||msg[0]!=epoch||!int.TryParse(msg[2],out int seed)||
      !(session.GetData("wk_run6")??"").StartsWith(msg[1]+":",StringComparison.Ordinal)||!Join(seed))return;
   runSeed=seed;ReloadRun();return;
  }
  if(restartParent!=""&&routeReady&&session.SetData("wk_restart",restartParent+":"+epoch+":"+runSeed))restartParent="";
 }
 static void ScanGates(float now){
  if(now<scanGate)return;scanGate=now+.25f;
  var room=WorldLoader.instance.GetCurrentBranch()?.currentLevel?.GetLevel();
  if(room==null)return;
  if(room!=gateRoom){
   gateRoom=room;exits.Clear();
   foreach(var t in room.GetComponentsInChildren<Transform>(true)){
    string n=t.name.ToLowerInvariant();
    if(n=="gate"||n=="airlock"||n.StartsWith("gate(")||n.StartsWith("airlock(")||
      ((n.Contains("gate")||n.Contains("airlock")||n.Contains("hatch"))&&t.GetComponent<UT_SimpleAnimatorController>()!=null))exits.Add(t);
   }
  }
  foreach(var t in exits)Reach(t);
 }
 static void ReloadRun(){
  var gm=CL_GameManager.gMan;
  if(gm.isPaused)gm.UnPause();
  Time.timeScale=1;UseSeed(runSeed);ClearWire();gm.RestartScene();
 }
 static void RequestRestart(){
  if(!Master||!active||!WorldReady()||CL_GameManager.IsLoading())return;
  if(Time.realtimeSinceStartup>=restartUntil){restartUntil=Time.realtimeSinceStartup+5;Notice("Confirm restart within 5s  /  Current progress will be lost");return;}
  string previous=epoch,run=Guid.NewGuid().ToString("N");
  var roster=string.Join(",",session.Members.Select(f=>f.Id.Value.ToString()));
  if(!session.SetData("wk_run6",run+"::"+roster)){Notice("Steam unavailable");return;}
  ResetWorld();observer=false;epoch=run;restartParent=previous;
  runSeed=UnityEngine.Random.Range(1,99999999);Prepare(null);ReloadRun();
 }
}
