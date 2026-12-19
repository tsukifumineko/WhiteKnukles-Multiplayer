using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Steamworks;
using Steamworks.Data;
using Debug=UnityEngine.Debug;

public partial class KnucklePanel {
 const int Channel=27361;
 const string Protocol="WhiteKnukles.6.0.1";
 static Lobby live;
 int attempt;
 bool listening;
 float refresh,transmit;
 static string wireEpoch="";
 static byte[] token;
 static readonly HashSet<ulong> allowed=new HashSet<ulong>();
 static bool replaying;
 sealed class Peer{
  internal Transform body,left,right;
  internal Vector3 target,l,r;
  internal Quaternion rotation;
  internal float last;
  internal uint seq;
  internal bool dead;
  internal Peer(ulong id){
   var obj=new GameObject("Co-op climber");body=obj.transform;
   left=new GameObject("Left").transform;right=new GameObject("Right").transform;
   left.SetParent(body,false);right.SetParent(body,false);
   Dress(obj,id,new Friend((SteamId)id).Name,body,left,right,null);
  }
  internal void Move(){
   if(body==null)return;
   if(Time.unscaledTime-last>4){body.gameObject.SetActive(false);return;}
   float a=1-Mathf.Exp(-Time.unscaledDeltaTime*17);
   body.position=Vector3.Lerp(body.position,target,a);
   body.rotation=Quaternion.Slerp(body.rotation,rotation,a);
   left.position=Vector3.Lerp(left.position,l,a);
   right.position=Vector3.Lerp(right.position,r,a);
  }
 }
 async void OpenLobby(bool create,string input){
  if(!SteamClient.IsValid){pending=false;status="Start the game through Steam";return;}
  if(live.Id.Value!=0){pending=false;return;}
  int ticket=++attempt;
  Lobby? result=null;
  try{
   if(create)result=await SteamMatchmaking.CreateLobbyAsync(8);
   else{
    if(!ulong.TryParse(input,out var key)){
     var found=await SteamMatchmaking.LobbyList.WithKeyValue("wk_protocol",Protocol).WithKeyValue("name",input).RequestAsync();
     if(found==null||found.Length!=1)throw new IOException("Use a lobby ID to join");
     key=found[0].Id.Value;
    }
    if(key==0)throw new IOException("Invalid ID");
    if(ticket!=attempt)return;
    result=await SteamMatchmaking.JoinLobbyAsync((SteamId)key);
   }
   if(!result.HasValue)throw new IOException("Steam could not open this lobby");
   var lobby=result.Value;
   if(ticket!=attempt){if(lobby.Id.Value!=live.Id.Value)lobby.Leave();return;}
   if(create){
    if(!lobby.SetData("wk_protocol",Protocol)||!lobby.SetData("name",input)||
       !(friends?lobby.SetFriendsOnly():lobby.SetPublic())||!lobby.SetJoinable(true))throw new IOException("Failed to configure Steam lobby");
   }else if(lobby.GetData("wk_protocol")!=Protocol)throw new IOException("All players need version 6.0.1");
   live=lobby;next=refresh=syncNext=0;status="";open=InMenu();
   SyncLobby(live);
  }catch(Exception e){
   if(result.HasValue&&result.Value.Id.Value!=live.Id.Value)result.Value.Leave();
   if(ticket==attempt){status=e.Message;Debug.LogWarning("[KnucklePanel] "+e);}
  }finally{if(ticket==attempt)pending=false;}
 }
 void Invited(Lobby lobby,SteamId sender){
  if(live.Id.Value!=0||pending)return;
  pending=true;wait=Time.unscaledTime+20;OpenLobby(false,lobby.Id.Value.ToString());
 }
 void Requested(SteamId user){
  if(live.Id.Value!=0&&live.Members.Any(f=>f.Id.Value==user.Value))SteamNetworking.AcceptP2PSessionWithUser(user);
 }
 static void RemovePeer(ulong id){
  if(peers.TryGetValue(id,out var p)&&p.body!=null)Destroy(p.body.gameObject);
  peers.Remove(id);
 }
 void ExitLobby(){
  attempt++;pending=false;
  if(SteamClient.IsValid){
   foreach(var id in allowed)SteamNetworking.CloseP2PSessionWithUser((SteamId)id);
   if(live.Id.Value!=0)live.Leave();
  }
  live=default;allowed.Clear();tracked=0;next=0;Disconnect();ClearWire();
 }
 void OnApplicationQuit(){
  if(listening){SteamFriends.OnGameLobbyJoinRequested-=Invited;SteamNetworking.OnP2PSessionRequest-=Requested;}
  ExitLobby();
 }
 static void ClearWire(){
  foreach(var id in peers.Keys.ToArray())RemovePeer(id);
  wireEpoch="";token=null;requestedState=false;sentState.Clear();
 }
 void TickNetwork(){
  if(!SteamClient.IsValid)return;
  if(!listening){
   SteamFriends.OnGameLobbyJoinRequested+=Invited;
   SteamNetworking.OnP2PSessionRequest+=Requested;listening=true;
   var args=Environment.GetCommandLineArgs();
   int i=Array.IndexOf(args,"+connect_lobby");
   if(i>=0&&i+1<args.Length&&ulong.TryParse(args[i+1],out _))OpenLobby(false,args[i+1]);
  }
  if(live.Id.Value==0)return;
  float now=Time.unscaledTime;
  if(now>=refresh){
   refresh=now+.65f;
   var ids=new HashSet<ulong>(live.Members.Select(f=>f.Id.Value));
   if(!ids.Remove(SteamClient.SteamId.Value)){ExitLobby();return;}
   foreach(var id in allowed.Except(ids).ToArray()){
    sentState.Remove(id);RemovePeer(id);SteamNetworking.CloseP2PSessionWithUser((SteamId)id);
   }
   allowed.Clear();allowed.UnionWith(ids);
  }
  SyncLobby(live);
  if(!active||!WorldReady()){if(token!=null)ClearWire();return;}
  if(epoch!=wireEpoch){
   ClearWire();
   if(!Guid.TryParseExact(epoch,"N",out var guid))return;
   token=guid.ToByteArray();wireEpoch=epoch;
  }
  for(int i=0;i<64&&SteamNetworking.IsP2PPacketAvailable(Channel);i++){
   var msg=SteamNetworking.ReadP2PPacket(Channel);
   if(!msg.HasValue)break;
   var p=msg.Value;
   if(allowed.Contains(p.SteamId.Value))Receive(p.SteamId.Value,p.Data);
  }
  foreach(var peer in peers.Values)peer.Move();
  if(observer||allowed.Count==0||now<transmit)return;
  transmit=now+.05f;
  var player=ENT_Player.GetPlayer();if(player==null)return;
  using var stream=new MemoryStream(80);using var w=new BinaryWriter(stream);
  w.Write(token);w.Write((byte)1);w.Write(++sequence);w.Write(player.IsDead());
  var t=player.transform;
  WriteVec(w,t.position);w.Write(t.eulerAngles.y);
  for(int i=0;i<2;i++){
   var hands=player.hands;
   var hand=hands!=null&&i<hands.Length?hands[i]?.handModel:null;
   WriteVec(w,hand!=null&&(hand.position-t.position).sqrMagnitude<300?hand.position:t.TransformPoint(new Vector3(i==0?-.35f:.35f,0,.2f)));
  }
  SendAll(stream.ToArray(),P2PSend.Unreliable);
 }
 static uint sequence;
 static void WriteVec(BinaryWriter w,Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
 static Vector3 ReadVec(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
 static void SendAll(byte[] data,P2PSend mode){
  foreach(var id in allowed)SteamNetworking.SendP2PPacket((SteamId)id,data,data.Length,Channel,mode);
 }
 static void BroadcastBox(int k){
  if(token==null)return;
  using var ms=new MemoryStream();using var w=new BinaryWriter(ms);
  w.Write(token);w.Write((byte)2);w.Write(k);SendAll(ms.ToArray(),P2PSend.Reliable);
 }
 static bool requestedState;
 static readonly HashSet<ulong> sentState=new HashSet<ulong>();
 static readonly HashSet<int> pendingBoxes=new HashSet<int>();
 static readonly Dictionary<int,Vector3> drops=new Dictionary<int,Vector3>();
 static void ReplayBox(int k){
  if(opened.Contains(k))return;
  if(!supplies.TryGetValue(k,out var box)||box==null){pendingBoxes.Add(k);return;}
  try{replaying=true;box.Spawn();}finally{replaying=false;}
 }
 static void SnapshotTo(ulong id){
  void Send(byte[] data)=>SteamNetworking.SendP2PPacket((SteamId)id,data,data.Length,Channel,P2PSend.Reliable);
  foreach(int k in opened)Send(token.Concat(new byte[]{2}).Concat(BitConverter.GetBytes(k)).ToArray());
  foreach(var pair in ownersByItem)Send(ItemPacket(pair.Key,pair.Value,true,Vector3.zero));
  foreach(var pair in drops)Send(ItemPacket(pair.Key,leaderId,false,pair.Value));
 }
 static void Receive(ulong sender,byte[] bytes){
  if(token==null||bytes==null||bytes.Length<17||bytes.Length>90)return;
  for(int i=0;i<16;i++)if(bytes[i]!=token[i])return;
  using var stream=new MemoryStream(bytes,false);using var r=new BinaryReader(stream);stream.Position=17;
  if(Master&&bytes[16]==4&&bytes.Length==17){
   if(sentState.Add(sender))SnapshotTo(sender);
   return;
  }
  if(!Master&&!requestedState&&sender==leaderId){
   var query=token.Concat(new byte[]{4}).ToArray();
   requestedState=SteamNetworking.SendP2PPacket((SteamId)sender,query,query.Length,Channel,P2PSend.Reliable);
  }
  if(bytes[16]==3&&bytes.Length==42){
   var key=r.ReadInt32();var who=r.ReadUInt64();bool taken=r.ReadBoolean();var point=ReadVec(r);
   if(!(point.sqrMagnitude<1e14f))return;
   if(Master&&sender==who)AcceptItem(key,sender,taken,point);
   else if(sender==leaderId)ApplyItem(key,who,taken,point);
   return;
  }
  if(bytes[16]==2&&sender==leaderId&&bytes.Length==21){
   int k=r.ReadInt32();
   ReplayBox(k);
   return;
  }
  if(bytes[16]!=1||bytes.Length!=62)return;
  uint seq=r.ReadUInt32();bool dead=r.ReadBoolean();var pos=ReadVec(r);float yaw=r.ReadSingle();var left=ReadVec(r);var right=ReadVec(r);
  if(!(pos.sqrMagnitude<1e14f&&Mathf.Abs(yaw)<=361&&(left-pos).sqrMagnitude<400&&(right-pos).sqrMagnitude<400))return;
  if(!peers.TryGetValue(sender,out var peer)||peer.body==null)peers[sender]=peer=new Peer(sender);
  else if(unchecked((int)(seq-peer.seq))<=0&&Time.unscaledTime-peer.last<4)return;
  peer.dead=dead;peer.seq=seq;peer.last=Time.unscaledTime;peer.target=pos;peer.rotation=Quaternion.Euler(0,yaw,0);
  peer.l=left;peer.r=right;
  peer.body.gameObject.SetActive(!dead);
  if((peer.body.position-pos).sqrMagnitude>9){peer.body.position=pos;peer.left.position=left;peer.right.position=right;}
 }
 // Map only world objects registered on this client. No remote prefab loading.
 static readonly Dictionary<int,Item_Object> items=new Dictionary<int,Item_Object>();
 static readonly Dictionary<Item_Object,int> itemKeys=new Dictionary<Item_Object,int>();
 static readonly Dictionary<int,ulong> ownersByItem=new Dictionary<int,ulong>();
 static readonly HashSet<int> hidden=new HashSet<int>();
 static readonly HashSet<int> heldHere=new HashSet<int>();
 static void RegisterItem(Item_Object __instance){
  if(!active||__instance==null||itemKeys.ContainsKey(__instance))return;
  var key=WorldKey(__instance.transform,true);
  if(items.TryGetValue(key,out var existing)&&existing!=null)return;
  items[key]=__instance;itemKeys[__instance]=key;
  if(drops.TryGetValue(key,out var point))__instance.transform.position=point;
  if(ownersByItem.ContainsKey(key)&&__instance.gameObject.activeSelf){
   hidden.Add(key);__instance.gameObject.SetActive(false);
  }
 }
 static bool PickupAllowed(Item_Object __instance){
  return !observer&&(!active||!itemKeys.TryGetValue(__instance,out int key)||!ownersByItem.ContainsKey(key));
 }
 static void Picked(Item_Object __instance){
  if(!active||observer||token==null||!itemKeys.TryGetValue(__instance,out var key))return;
  heldHere.Add(key);LocalItem(key,true,Vector3.zero);
 }
 static void Dropped(Item_Object __instance){
  if(!active||observer||token==null||!itemKeys.TryGetValue(__instance,out var key)||!heldHere.Contains(key))return;
  driver.StartCoroutine(SendDrop(__instance,key,wireEpoch));
 }
 static System.Collections.IEnumerator SendDrop(Item_Object obj,int key,string run){
  yield return null;
  if(obj==null||run!=wireEpoch||!active||!heldHere.Remove(key))yield break;
  LocalItem(key,false,obj.transform.position);
 }
 static KnucklePanel driver;
 static byte[] ItemPacket(int key,ulong who,bool taken,Vector3 position){
  using var m=new MemoryStream();using var w=new BinaryWriter(m);
  w.Write(token);w.Write((byte)3);w.Write(key);w.Write(who);w.Write(taken);WriteVec(w,position);
  return m.ToArray();
 }
 static void LocalItem(int key,bool taken,Vector3 position){
  var me=SteamClient.SteamId.Value;
  if(Master)AcceptItem(key,me,taken,position);
  else{
   var data=ItemPacket(key,me,taken,position);
   SteamNetworking.SendP2PPacket((SteamId)leaderId,data,data.Length,Channel,P2PSend.Reliable);
  }
 }
 static void AcceptItem(int key,ulong who,bool taken,Vector3 position){
  if(!items.TryGetValue(key,out var item)||item==null)return;
  if(ownersByItem.TryGetValue(key,out var owner)){if(taken||owner!=who)return;}
  else if(!taken)return;
  if(who!=leaderId){
   if(!peers.TryGetValue(who,out var peer)||peer.body==null||peer.dead)return;
   if((peer.target-(taken?item.transform.position:position)).sqrMagnitude>900)return;
  }
  ApplyItem(key,who,taken,position);
  SendAll(ItemPacket(key,who,taken,position),P2PSend.Reliable);
 }
 static void ApplyItem(int key,ulong who,bool taken,Vector3 position){
  if(taken){ownersByItem[key]=who;drops.Remove(key);}else{ownersByItem.Remove(key);drops[key]=position;}
  if(!items.TryGetValue(key,out var item)||item==null||who==SteamClient.SteamId.Value||heldHere.Contains(key))return;
  if(taken){
   if(item.gameObject.activeSelf){hidden.Add(key);item.gameObject.SetActive(false);}
  }else{
   item.transform.position=position;
   if(hidden.Remove(key))item.gameObject.SetActive(true);
  }
 }
 static void ResetItems(){
  foreach(var k in hidden)if(items.TryGetValue(k,out var item)&&item!=null)item.gameObject.SetActive(true);
  drops.Clear();pendingBoxes.Clear();hidden.Clear();heldHere.Clear();ownersByItem.Clear();items.Clear();itemKeys.Clear();
 }
}
