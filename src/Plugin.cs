using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Steamworks.Data;
using UnityEngine;

[BepInPlugin("tsukifumineko.whiteknukles.multiplayer","WhiteKnukles Multiplayer","5.0.0")]
[BepInDependency("shenxl.MultiPlayerMod")]
public sealed class MultiplayerPlugin:BaseUnityPlugin {
 void Awake(){KnucklePanel.Connect();}
}

public partial class KnucklePanel {
 static Type NetworkType(string name)=>Type.GetType("WKMPMod."+name+", WKMultiPlayerMod",true);
 static MethodInfo setStatus;
 static object[] initialized;
 static FieldInfo deadField;
 static readonly Dictionary<ClimberView,object> peers=new Dictionary<ClimberView,object>();
 static readonly Dictionary<UT_SimpleAnimatorController,string> gates=new Dictionary<UT_SimpleAnimatorController,string>();
 public static void Connect(){
  var coreType=NetworkType("Core.MPCore");
  var remote=NetworkType("RemotePlayers.RPContainer");
  deadField=AccessTools.Field(remote,"_isDead");
  setStatus=AccessTools.Method(coreType,"SetStatus");
  var statusType=setStatus.GetParameters()[0].ParameterType;
  initialized=new[]{Enum.ToObject(statusType,1),Enum.ToObject(statusType,1)};
  Install();
  Hook(NetworkType("UI.UI_Manager"),"HandleSceneInit",null,"OnMenu");
  Hook(NetworkType("NetWork.MPSteamworks"),"Update",null,"OnNetwork");
  Hook(remote,"Initialize",null,"OnRemote");
  Hook(NetworkType("Core.MPGameModeManager"),"LoadGameMode","BeforeMode");
 }
 static void OnMenu(GameObject ____mpButton){
  if(!InMenu()||____mpButton==null||____mpButton.GetComponent<KnucklePanel>()!=null)return;
  Bind(____mpButton);
 }
 static void OnNetwork(Lobby ____currentLobby){
  if(SyncLobby(____currentLobby))setStatus.Invoke(null,initialized);
 }
 // Let the base game mode loader apply the host's synchronized settings.
 static bool BeforeMode(object __0){
  if(__0==null||session.Id.Value==0||Master)return true;
  string run=session.GetData("wk_run5");
  if(string.IsNullOrEmpty(run))return true;
  if(active&&Time.realtimeSinceStartup<loadingUntil)return false;
  if(!InMenu())return active;
  if(!CanReceive())return false;
  var seed=AccessTools.Field(__0.GetType(),"seed")?.GetValue(__0);
  return seed is int value&&value!=0&&Join(value);
 }
 static void OnRemote(object __instance,bool __result,Component ____remoteLeftHand,Component ____remoteRightHand,Component ____remoteTag){
  if(!__result)return;
  var type=__instance.GetType();
  var obj=(GameObject)AccessTools.Property(type,"PlayerObject").GetValue(__instance);
  if(obj==null)return;
  Dress(obj,(ulong)AccessTools.Property(type,"PlayerId").GetValue(__instance),
   (string)AccessTools.Property(type,"PlayerName").GetValue(__instance),obj.transform,____remoteLeftHand,____remoteRightHand,____remoteTag);
  var view=obj.GetComponent<ClimberView>();
  if(view!=null)peers[view]=__instance;
 }
 internal static void Forget(ClimberView view){peers.Remove(view);}
 static bool Alive(KeyValuePair<ClimberView,object> pair)=>pair.Key!=null&&pair.Key.Body!=null&&pair.Key.isActiveAndEnabled&&!(deadField?.GetValue(pair.Value) is bool dead&&dead);
 static Transform Nearest(Vector3 point){
  var local=ENT_Player.GetPlayer();
  Transform best=local!=null&&!local.IsDead()&&!observer?local.transform:null;
  float distance=best==null?float.PositiveInfinity:(point-best.position).sqrMagnitude;
  foreach(var pair in peers){
   if(!Alive(pair))continue;
   var d=(pair.Key.Body.position-point).sqrMagnitude;
   if(d<distance){best=pair.Key.Body;distance=d;}
  }
  return best;
 }
 static bool Waiting(Vector3 point){
  var local=ENT_Player.GetPlayer();
  if(!observer&&local!=null&&!local.IsDead()&&local.transform.position.y<point.y+.25f)return true;
  foreach(var pair in peers)if(Alive(pair)&&pair.Key.Body.position.y<point.y+.25f)return true;
  return false;
 }
 static bool Gate(UT_SimpleAnimatorController __instance,string __0){
  if(!active||string.IsNullOrEmpty(__0))return true;
  var path=(__instance.name+" "+__0).ToLowerInvariant();
  if(!path.Contains("gate")&&!path.Contains("hatch")&&!path.Contains("airlock")&&!path.Contains("silo"))return true;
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
