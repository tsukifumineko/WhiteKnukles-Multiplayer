using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;
using HarmonyLib;
using Room=M_Level.LevelAssetHolder;

public partial class KnucklePanel {
 static string mapCode="";
 static int mapLength;
 static void RecordMap(List<M_Level.LevelAssetHolder> route){
  if(mapCode.Length!=0)return;
  unchecked{
   uint h=(uint)runSeed;
   void Add(string name){foreach(char c in name??"")h=(h^c)*16777619;h=(h^255)*16777619;}
   foreach(var room in route){
    Add(room.id);Add(room.region==null?"":room.region.name);Add(room.subregion==null?"":room.subregion.name);
   }
   mapCode=h.ToString("X8");mapLength=route.Count;
  }
 }
 const int ChunkSize=1800, MaxParts=24;
 static string routeBody;
 static bool routeReady;
 static int routePart;static float routeRetry;
 static List<Room> incoming;
 static void RouteHooks(){
  Hook(typeof(M_Gamemode),"GetGenerationList",null,"RouteList");
  Hook(typeof(WorldLoader),"IncrementSeed","SoloSeed");
 }
 static bool SoloSeed()=>!active;
 static void ClearRoute(){mapCode="";mapLength=0;routeBody=null;incoming=null;routePart=0;routeRetry=0;routeReady=false;}
 static string PackRoute(List<Room> rooms){
  if(rooms.Count<1||rooms.Count>512)throw new IOException("Invalid route size");
  using var m=new MemoryStream();using var w=new BinaryWriter(m);
  w.Write(runSeed);w.Write(rooms.Count);
  foreach(var room in rooms){
   w.Write(room.id);w.Write(room.region==null?"":room.region.name);
   w.Write(room.subregion==null?"":room.subregion.name);w.Write(room.isPausingGeneration);
  }
  w.Flush();using var compressed=new MemoryStream();
  using(var zip=new DeflateStream(compressed,CompressionMode.Compress,true)){
   m.Position=0;m.CopyTo(zip);
  }
  return Convert.ToBase64String(compressed.ToArray());
 }
 static void RouteList(List<Room> __result){
  if(!active||__result==null||__result.Count==0)return;
  try{
   if(Master){
    if(routeBody==null){routeBody=PackRoute(__result);PublishRoute();}
   }else if(incoming!=null){
    __result.Clear();__result.AddRange(incoming);incoming=null;
   }
   RecordMap(__result);
   Debug.Log("[KnucklePanel] Route "+runSeed+" "+string.Join(",",__result.Select(r=>r.id)));
  }catch(Exception e){Debug.LogException(e);}
 }
 static void PublishRoute(){
  if(routeReady||routeBody==null||!Master||Time.realtimeSinceStartup<routeRetry)return;
  routeRetry=Time.realtimeSinceStartup+2;
  int count=(routeBody.Length+ChunkSize-1)/ChunkSize;
  if(count>MaxParts){Notice("Campaign route too large");return;}
  for(int i=routePart;i<count;i++){
   int start=i*ChunkSize;
   if(!session.SetData("wk_rooms"+i,epoch+":"+routeBody.Substring(start,Math.Min(ChunkSize,routeBody.Length-start)))){
    Debug.LogWarning("[KnucklePanel] Steam rejected route part "+i+"/"+count);return;
   }
   routePart=i+1;
  }
  routeReady=session.SetData("wk_map",epoch+":"+count+":"+Application.version);
  Debug.Log("[KnucklePanel] Steam route ready="+routeReady+" parts="+count+" bytes="+routeBody.Length);
 }
 static List<Room> ReadRoute(string run,int seed){
  var meta=(session.GetData("wk_map")??"").Split(':');
  if(meta.Length!=3||meta[0]!=run||!int.TryParse(meta[1],out var n)||n<1||n>MaxParts)return null;
  if(meta[2]!=Application.version){syncText="Different game versions";return null;}
  var data=new System.Text.StringBuilder();
  for(int i=0;i<n;i++){
   var part=session.GetData("wk_rooms"+i);
   if(part==null||part.Length>ChunkSize+33||!part.StartsWith(run+":",StringComparison.Ordinal))return null;
   data.Append(part,33,part.Length-33);
  }
  using var raw=new MemoryStream(Convert.FromBase64String(data.ToString()));
  using var inflate=new DeflateStream(raw,CompressionMode.Decompress);
  using var m=new MemoryStream();var scratch=new byte[4096];
  for(int bytes;(bytes=inflate.Read(scratch,0,scratch.Length))>0;){
   if(m.Length+bytes>524288)return null;
   m.Write(scratch,0,bytes);
  }
  m.Position=0;
  using var r=new BinaryReader(m);
  if(r.ReadInt32()!=seed)return null;
  int count=r.ReadInt32();if(count<1||count>512)return null;
  var rooms=new List<Room>(count);
  for(int i=0;i<count;i++){
   var id=r.ReadString();var area=r.ReadString();var zone=r.ReadString();
   if(id.Length<1||id.Length>256||area.Length>256||zone.Length>256)return null;
   var template=CL_AssetManager.GetLevelAsset(id);
   if(template==null){syncText="Missing room: "+id;return null;}
   var room=(Room)AccessTools.Method(typeof(object),"MemberwiseClone").Invoke(template,null);
   room.region=area==""?null:CL_AssetManager.GetRegionAsset(area);
   room.subregion=zone==""?null:CL_AssetManager.GetSubregionAsset(zone);
   if((area!=""&&room.region==null)||(zone!=""&&room.subregion==null)){syncText="Missing campaign region";return null;}
   room.isPausingGeneration=r.ReadBoolean();rooms.Add(room);
  }
  return m.Position==m.Length?rooms:null;
 }
}
