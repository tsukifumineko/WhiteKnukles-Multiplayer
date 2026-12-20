using Steamworks;
using System.Linq;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
public partial class KnucklePanel {
 // The random stream must not depend on a transform that has already moved.
 static int LayoutKey(Transform t){
  unchecked{
   int h=runSeed;
   for(int i=0;t!=null&&i<64;i++,t=t.parent){
    foreach(char c in t.name)h=h*31+c;
    if(t.TryGetComponent<M_Level>(out var level))return h*31+level.GetLevelSeed();
    if(t.parent!=null)h=h*31+t.GetSiblingIndex();
   }
   return h;
  }
 }
 const int WorldChannel=27363;
 sealed class StaticPart{
  internal Transform t;
  internal MeshRenderer visual;
  internal Collider solid;
  internal bool pose;
 }
 readonly Dictionary<int,StaticPart> pieces=new Dictionary<int,StaticPart>();
 readonly Dictionary<int,byte[]> frames=new Dictionary<int,byte[]>();
 readonly Dictionary<ulong,float> requests=new Dictionary<ulong,float>();
 int roomKey;float scanAfter,nextPull,refreshParts;
 string frameRun="";
 M_Level indexedRoom;
 bool received;
 static int PathId(int parent,string name,int order){
  unchecked{foreach(char c in name)parent=parent*33+c;return parent*397+order;}
 }
 void IndexRoom(M_Level room){
  pieces.Clear();
  void Visit(Transform parent,int id,int depth){
   if(depth>48||pieces.Count>=WorldFrame.Limit)return;
   var counts=new Dictionary<string,int>();
   foreach(Transform t in parent){
    if(pieces.Count>=WorldFrame.Limit)break;
    string name=t.name;counts.TryGetValue(name,out int index);counts[name]=index+1;
    if(t.GetComponent<ClimberView>()!=null||t.GetComponent<Rigidbody>()!=null||t.GetComponent<Item_Object>()!=null||
       t.GetComponent<GameEntity>()!=null||t.GetComponent<UT_Spin>()!=null||
       t.GetComponent<Animator>()!=null||t.GetComponent<UT_SimpleAnimatorController>()!=null)continue;
    int key=PathId(id,name,index);
    int before=pieces.Count;
    if(t.childCount!=0)Visit(t,key,depth+1);
    var mesh=t.GetComponent<MeshRenderer>();
    var colliders=t.GetComponents<Collider>();
    bool hasSolid=false;
    for(int j=0;j<colliders.Length;j++){
     var c=colliders[j];if(c.isTrigger||c.attachedRigidbody!=null)continue;
     hasSolid=true;
     if(pieces.Count<WorldFrame.Limit)pieces[PathId(key,"#collider",j)]=new StaticPart{t=t,solid=c};
    }
    if(mesh==null&&!hasSolid&&before==pieces.Count)continue;

    if(pieces.Count<WorldFrame.Limit)pieces[key]=new StaticPart{t=t,visual=mesh,pose=true};
   }
  }
  Visit(room.transform,roomKey,0);
  Debug.Log("[KnucklePanel] Indexed "+pieces.Count+" static room parts in "+room.name);
 }
 byte[] CaptureRoom(){
  var nodes=new List<WorldFrame.Node>(pieces.Count);
  foreach(var pair in pieces){
   var p=pair.Value;var t=p.t;if(t==null)continue;
   var n=new WorldFrame.Node{key=pair.Key,flags=(byte)((t.gameObject.activeSelf?1:0)|(p.visual!=null&&p.visual.enabled?2:0)|(p.solid!=null&&p.solid.enabled?4:0))};
   if(p.pose){
    var v=t.localPosition;var a=t.localEulerAngles;var s=t.localScale;
    n.flags|=8;n.pose=new[]{v.x,v.y,v.z,a.x,a.y,a.z,s.x,s.y,s.z};
   }
   nodes.Add(n);
  }
  return WorldFrame.Pack(token,roomKey,nodes);
 }
 void ApplyFrame(List<WorldFrame.Node> nodes,float now){
  int changes=0,matched=0;
  foreach(var n in nodes){
   if(!pieces.TryGetValue(n.key,out var p)||p.t==null)continue;
   matched++;var t=p.t;
   if(!p.pose){
    if(p.solid==null)continue;
    bool enabled=(n.flags&4)!=0;
    if(p.solid.enabled!=enabled){p.solid.enabled=enabled;changes++;}
    continue;
   }
   if(p.pose&&n.pose!=null){
    var a=n.pose;var pos=new Vector3(a[0],a[1],a[2]);var scale=new Vector3(a[6],a[7],a[8]);
    var rot=Quaternion.Euler(a[3],a[4],a[5]);
    if((pos-t.localPosition).sqrMagnitude<10000&&scale.sqrMagnitude<10000&&
       (pos!=t.localPosition||scale!=t.localScale||Quaternion.Angle(rot,t.localRotation)>.05f)){
     t.localPosition=pos;t.localRotation=rot;t.localScale=scale;changes++;
    }
   }
   bool visible=(n.flags&2)!=0,on=(n.flags&1)!=0;
   if(p.visual!=null&&p.visual.enabled!=visible){p.visual.enabled=visible;changes++;}
   if(t.gameObject.activeSelf!=on){t.gameObject.SetActive(on);changes++;}
  }
  received=matched==nodes.Count&&matched==pieces.Count&&matched<WorldFrame.Limit;
  if(!received&&float.IsPositiveInfinity(refreshParts))refreshParts=now+4;
  if(changes!=0){
   Physics.SyncTransforms();geometry="--";sampleAt=now+.5f;
   Debug.Log("[KnucklePanel] Corrected "+changes+" room states, matched "+matched+"/"+nodes.Count);
  }
 }
 void LayoutTick(M_Level room,float now){
  if(frameRun!=epoch){
   frameRun=epoch;frames.Clear();requests.Clear();indexedRoom=null;pieces.Clear();received=false;
  }
  if(room!=null&&indexedRoom!=room){
   indexedRoom=room;roomKey=LayoutKey(room.transform);received=false;
   scanAfter=now+.8f;nextPull=scanAfter;refreshParts=scanAfter;pieces.Clear();
  }
  if(room!=null&&now>=refreshParts&&!CL_GameManager.IsLoading()){
   IndexRoom(room);refreshParts=float.PositiveInfinity;
  }
  if(room!=null&&now>=scanAfter&&pieces.Count>0){
   scanAfter=now+3;
   if(Master){
    var bytes=CaptureRoom();
    if(!frames.TryGetValue(roomKey,out var old)||!old.SequenceEqual(bytes)){
     if(frames.Count>=24&&!frames.ContainsKey(roomKey))frames.Remove(frames.Keys.First());
     frames[roomKey]=bytes;
     foreach(var id in allowed)SendFrame(id,bytes);
    }
    received=pieces.Count<WorldFrame.Limit;
   }else if(now>=nextPull){
    var query=token.Concat(BitConverter.GetBytes(roomKey)).ToArray();
    SendFrame(leaderId,query);nextPull=now+(received?12:3);
   }
  }
  for(int i=0;i<12&&SteamNetworking.IsP2PPacketAvailable(WorldChannel);i++){
   var msg=SteamNetworking.ReadP2PPacket(WorldChannel);if(!msg.HasValue)break;
   ulong from=msg.Value.SteamId.Value;var b=msg.Value.Data;
   if(!allowed.Contains(from)||b==null||b.Length<20)continue;
   if(Master){
    if(b.Length!=20||!b.Take(16).SequenceEqual(token)||(requests.TryGetValue(from,out float due)&&now<due))continue;
    requests[from]=now+1;
    if(frames.TryGetValue(BitConverter.ToInt32(b,16),out var cached))SendFrame(from,cached);
   }else if(from==leaderId&&room!=null&&pieces.Count>0&&BitConverter.ToInt32(b,16)==roomKey&&
      WorldFrame.Read(b,token,out var key,out var nodes)&&key==roomKey)ApplyFrame(nodes,now);
  }
 }
 static void SendFrame(ulong id,byte[] data)=>SteamNetworking.SendP2PPacket((SteamId)id,data,data.Length,WorldChannel,P2PSend.Reliable);
}
