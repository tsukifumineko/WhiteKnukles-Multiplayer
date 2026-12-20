using System;
using System.IO;
using System.Collections.Generic;
internal static class WorldFrame {
 internal const int Limit=12000;
 internal struct Node{
  internal int key;
  internal byte flags;
  internal float[] pose;
 }
 internal static byte[] Pack(byte[] token,int room,List<Node> nodes){
  if(nodes.Count>Limit||token.Length!=16)throw new InvalidDataException();
  using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
  w.Write(token);w.Write(room);w.Write(nodes.Count);
  foreach(var node in nodes){
   if(((node.flags&8)!=0)!=(node.pose!=null)||node.pose!=null&&node.pose.Length!=9)throw new InvalidDataException();
   w.Write(node.key);w.Write(node.flags);
   if(node.pose!=null)foreach(float f in node.pose)w.Write(f);
  }
  return stream.ToArray();
 }
 internal static bool Read(byte[] data,byte[] token,out int room,out List<Node> nodes){
  room=0;nodes=null;
  if(data==null||token==null||token.Length!=16||data.Length<24||data.Length>Limit*41+24)return false;
  for(int i=0;i<16;i++)if(data[i]!=token[i])return false;
  using var r=new BinaryReader(new MemoryStream(data));
  r.BaseStream.Position=16;
  room=r.ReadInt32();int count=r.ReadInt32();
  if(count<0||count>Limit||count*5>data.Length-24)return false;
  var result=new List<Node>(count);var unique=new HashSet<int>();
  for(int i=0;i<count;i++){
   if(r.BaseStream.Position+5>data.Length)return false;
   var n=new Node{key=r.ReadInt32(),flags=r.ReadByte()};
   if(!unique.Add(n.key)||n.flags>15)return false;
   if((n.flags&8)!=0){
    if(r.BaseStream.Position+36>data.Length)return false;
    n.pose=new float[9];
    for(int j=0;j<9;j++){
     float v=r.ReadSingle();if(!(Math.Abs(v)<100000))return false;n.pose[j]=v;
    }
   }
   result.Add(n);
  }
  if(r.BaseStream.Position!=data.Length)return false;
  nodes=result;return true;
 }
}
