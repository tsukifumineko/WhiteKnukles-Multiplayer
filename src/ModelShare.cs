using System;
using System.IO;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

public partial class KnucklePanel {
 const int ModelChannel=27362, BlockSize=12288;
 static readonly Dictionary<ulong,int> progress=new Dictionary<ulong,int>();
 static readonly Dictionary<ulong,MemoryStream> receiving=new Dictionary<ulong,MemoryStream>();
 static readonly Dictionary<ulong,byte[]> avatars=new Dictionary<ulong,byte[]>();
 static byte[] sending;
 static float nextModel;
 static string sharedKey;
 internal static byte[] Avatar(ulong user)=>avatars.TryGetValue(user,out var data)?data:null;
 static void ClearModels(){
  progress.Clear();receiving.Clear();avatars.Clear();sending=null;sharedKey=null;
 }
 static void ModelTick(float now){
  // Separate, paced reliable traffic keeps the pose channel available.
  for(int n=0;n<4&&SteamNetworking.IsP2PPacketAvailable(ModelChannel);n++){
   var msg=SteamNetworking.ReadP2PPacket(ModelChannel);if(!msg.HasValue)break;
   var from=msg.Value.SteamId.Value;var b=msg.Value.Data;
   if(!allowed.Contains(from)||avatars.ContainsKey(from)||b==null||b.Length<21||b.Length>BlockSize+20)continue;
   int i=0;while(i<16&&token[i]==b[i])i++;if(i!=16)continue;
   int length=BitConverter.ToInt32(b,16);
   if(length<27||length>ModelCodec.Limit||length%27!=0)continue;
   if(!receiving.TryGetValue(from,out var buffer))receiving[from]=buffer=new MemoryStream(length);
   if(buffer.Capacity!=length||buffer.Length+b.Length-20>length)continue;
   buffer.Write(b,20,b.Length-20);
   if(buffer.Length==length){avatars[from]=buffer.ToArray();receiving.Remove(from);buffer.Dispose();}
  }
  if(now<nextModel||!Looks.share||!Looks.choice.StartsWith("obj"))return;
  nextModel=now+.06f;
  if(sharedKey!=Looks.choice){
   sharedKey=Looks.choice;sending=null;
   try{sending=Looks.Geometry(Looks.files[sharedKey]);}catch(Exception e){Debug.LogWarning(e.Message);}
  }
  if(!ModelCodec.Valid(sending))return;
  foreach(ulong user in allowed){
   progress.TryGetValue(user,out var offset);if(offset>=sending.Length)continue;
   int size=Math.Min(BlockSize,sending.Length-offset);var packet=new byte[20+size];
   Buffer.BlockCopy(token,0,packet,0,16);Buffer.BlockCopy(BitConverter.GetBytes(sending.Length),0,packet,16,4);
   Buffer.BlockCopy(sending,offset,packet,20,size);
   if(SteamNetworking.SendP2PPacket((SteamId)user,packet,packet.Length,ModelChannel,P2PSend.Reliable))progress[user]=offset+size;
  }
 }
}
