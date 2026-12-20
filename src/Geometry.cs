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
 readonly Dictionary<int,Transform> ladders=new Dictionary<int,Transform>();
 string layoutKey="",applied="";
 float layoutNext;
 void LayoutTick(M_Level room,float now){
  if(room==null||CL_GameManager.IsLoading())return;
  if(sampledRoom!=room||layoutKey==""){
   ladders.Clear();applied="";layoutNext=now+.8f;
   layoutKey="wk_geo_"+LayoutKey(room.transform).ToString("X8");
   foreach(var t in room.GetComponentsInChildren<Transform>(true)){
    if(t==room.transform||t.GetComponentInParent<Rigidbody>()!=null)continue;
    var name=t.name.ToLowerInvariant();
    if(!name.Contains("ladder")&&!name.Contains("stairs")&&!name.Contains("staircase"))continue;
    if(t.GetComponentInParent<Item_Object>()!=null||t.GetComponentInParent<UT_Spin>()!=null)continue;
    if(t.GetComponentInChildren<Collider>(true)==null)continue;
    ladders[LayoutKey(t)]=t;
    if(ladders.Count>=64)break;
   }
  }
  if(now<layoutNext||ladders.Count==0)return;
  layoutNext=now+2;
  if(Master){
   using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
   foreach(var pair in ladders){
    var t=pair.Value;if(t==null)continue;
    w.Write(pair.Key);WriteVec(w,t.localPosition);WriteVec(w,t.localEulerAngles);
    w.Write(t.gameObject.activeSelf);
   }
   var data=epoch+":"+Convert.ToBase64String(stream.ToArray());
   if(applied!=data&&live.SetData(layoutKey,data))applied=data;
   return;
  }
  string msg=live.GetData(layoutKey);
  if(string.IsNullOrEmpty(msg)||msg==applied||msg.Length>2600||!msg.StartsWith(epoch+":",StringComparison.Ordinal))return;
  applied=msg;
  byte[] bytes;
  try{bytes=Convert.FromBase64String(msg.Substring(epoch.Length+1));}catch(FormatException){return;}
  if(bytes.Length%29!=0)return;
  using var reader=new BinaryReader(new MemoryStream(bytes));
  for(int k=0;k<bytes.Length;k+=29){
   var id=reader.ReadInt32();var pos=ReadVec(reader);var angles=ReadVec(reader);bool on=reader.ReadBoolean();
   if(!ladders.TryGetValue(id,out var t)||t==null||!((pos-t.localPosition).sqrMagnitude<10000&&angles.sqrMagnitude<400000))continue;
   t.localPosition=pos;t.localEulerAngles=angles;
   if(t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);
  }
  geometry="--";sampleAt=now+.5f;
 }
}
