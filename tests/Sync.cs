using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Steamworks;
using R=M_Level.LevelAssetHolder;

// In-memory substitutes for the game catalog and Steam transport.
namespace UnityEngine {
 static class Time {public static float realtimeSinceStartup=>42;}
 static class Application {public static string version="test";}
 static class Debug {public static void Log(string v){} public static void LogWarning(string v)=>throw new Exception(v);public static void LogException(Exception e)=>throw e;}
}
namespace HarmonyLib { static class AccessTools {public static MethodInfo Method(Type t,string n)=>t.GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance);}}
class WorldLoader{}
class M_Gamemode{}
class Area {public string name;}
class M_Level {public class LevelAssetHolder {public string id;public Area region,subregion;public bool isPausingGeneration;}}
static class CL_AssetManager {
 public static R GetLevelAsset(string id)=>new R{id=id};
 public static Area GetRegionAsset(string id)=>new Area{name=id};
 public static Area GetSubregionAsset(string id)=>new Area{name=id};
}
class Lobby:Dictionary<string,string>{
 public string GetData(string k)=>this.GetValueOrDefault(k);
 public bool SetData(string k,string v){this[k]=v;return true;}
}
static class Looks {
 public static bool share=true;
 public static string choice="obj1";
 public static Dictionary<string,string> files=new(){{choice,""}};
 public static byte[] data=new byte[ModelCodec.Limit];
 public static byte[] Geometry(string path)=>data;
}
namespace Steamworks {
 public enum P2PSend {Reliable}
 public struct SteamId {public ulong Value;public static explicit operator SteamId(ulong x)=>new SteamId{Value=x};}
 static class SteamNetworking {
  static Queue<(SteamId SteamId,byte[] Data)> queue=new();
  public static bool IsP2PPacketAvailable(int c)=>queue.Count>0;
  public static (SteamId SteamId,byte[] Data)? ReadP2PPacket(int c)=>queue.Dequeue();
  public static bool SendP2PPacket(SteamId user,byte[] b,int length,int c,P2PSend mode){queue.Enqueue((user,b));return true;}
 }
}
public partial class KnucklePanel {
 static HashSet<ulong> allowed=new(){123};
 static byte[] token=Guid.NewGuid().ToByteArray();
 static Lobby session=new();
 static bool active=true,Master=true;
 static int runSeed=584945;
 static string epoch=Guid.NewGuid().ToString("N"),syncText="";
 static void Notice(string v)=>throw new Exception(v);
 static void Hook(Type t,string n,string a,string b=null){}
 static void Check(bool ok){if(!ok)throw new Exception("Test failed "+syncText);}
 static void Main(){
  Check(RunChecks.SameGeometry(true,"a","01","12345678","a","01","12345678"));
  Check(!RunChecks.SameGeometry(true,"a","01","12345678","a","02","12345678"));
  Check(!RunChecks.SameGeometry(true,"a","01","12345678","a","01","12345679"));
  Check(!RunChecks.SameGeometry(true,"a","01","--","a","01","--"));
  Check(!RunChecks.SameGeometry(false,"a","01","12345678","a","01","12345678"));
  Check(RunChecks.CanReach(false,.2f,15)&&!RunChecks.CanReach(true,.2f,15)&&!RunChecks.CanReach(false,6,1)&&!RunChecks.CanReach(false,.1f,20));
  Check(RunChecks.CanTake(false,true,1,1)&&!RunChecks.CanTake(false,true,1,2)&&!RunChecks.CanTake(true,false,0,1));
  System.Console.WriteLine("Geometry, gate distance, stale/dead peers and inventory ownership OK");
  var stamp=Guid.NewGuid().ToByteArray();
  var frame=new List<WorldFrame.Node>{
   new WorldFrame.Node{key=111,flags=11,pose=new float[]{-1,2,3,4,5,6,1,1,1}},
   new WorldFrame.Node{key=112,flags=4},new WorldFrame.Node{key=113,flags=0}};
  byte[] payload=WorldFrame.Pack(stamp,21,frame);
  Check(WorldFrame.Read(payload,stamp,out int level,out var parts)&&level==21&&parts.Count==3&&parts[0].pose[0]==-1&&parts[1].flags==4&&parts[2].flags==0);
  Check(!WorldFrame.Read(payload,Guid.NewGuid().ToByteArray(),out _,out _));
  for(int i=0;i<payload.Length;i++)Check(!WorldFrame.Read(payload.Take(i).ToArray(),stamp,out _,out _));
  frame.Add(frame[0]);Check(!WorldFrame.Read(WorldFrame.Pack(stamp,21,frame),stamp,out _,out _));
  frame.RemoveAt(3);frame[0].pose[2]=float.NaN;
  Check(!WorldFrame.Read(WorldFrame.Pack(stamp,21,frame),stamp,out _,out _));
  Check(!RunChecks.CanRelease(0,1,1)&&!RunChecks.CanRelease(3,3,2)&&RunChecks.CanRelease(3,2,2)&&!RunChecks.CanRelease(2,0,0));
  Console.WriteLine("Room frames, stale runs, partial packets, duplicate IDs, invalid poses and gate waiting OK");
  var team=new ulong[]{11,12,13};
  Check(!ReadyGate.Allows(11,3,team,x=>x==12));
  Check(ReadyGate.Allows(11,3,team,x=>x!=11));
  Check(!ReadyGate.Allows(11,4,team,x=>true));
  Check(!ReadyGate.Allows(11,3,new ulong[]{11,12,12},x=>true));
  Check(!ReadyGate.Allows(14,3,team,x=>true));
  Check(ReadyGate.Allows(11,1,new ulong[]{11},x=>false));
  Check(ReadyGate.Round(5,11,"")!=ReadyGate.Round(5,11,epoch+"::11,12"));
  Console.WriteLine("Ready gate, changed roster, duplicate, stale round and solo OK");
  var rooms=Enumerable.Range(0,170).Select(i=>new R{id="test_room_"+Guid.NewGuid().ToString("N")+i,region=new Area{name="a"},subregion=new Area{name="zone"+i},isPausingGeneration=i==169}).ToList();
  RouteList(rooms);
  Check(routeReady&&session.Count>2&&ReadRoute(epoch,42)==null);
  var saved=session["wk_rooms0"];session.Remove("wk_rooms0");
  Check(ReadRoute(epoch,runSeed)==null);session["wk_rooms0"]=saved;
  var expected=mapCode;Check(expected.Length==8);mapCode="";
  incoming=ReadRoute(epoch,runSeed);Master=false;
  var guest=new List<R>{new R{id="wrong"}};RouteList(guest);
  Check(PackRoute(guest)==PackRoute(rooms)&&mapCode==expected);
  guest.Reverse();mapCode="";RecordMap(guest);Check(mapCode!=expected);
  Console.WriteLine("Route, missing chunks, seed mismatch and room override OK");
  new Random(81).NextBytes(Looks.data);
  for(int i=1;i<60;i++)ModelTick(i);
  Check(Avatar(123).SequenceEqual(Looks.data));
  ClearModels();Check(Avatar(123)==null);
  Console.WriteLine("Full size avatar transfer and cleanup OK");
  string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".obj");
  try{
   File.WriteAllText(tmp,"v 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\nusemtl red\nf -4 -3 -2 -1");
   File.WriteAllText(Path.ChangeExtension(tmp,".mtl"),"newmtl red\nKd 1 0 0");
   var data=ModelCodec.Bake(tmp);Check(data.Length==54&&data[6]==255&&data[7]==0&&data[8]==0);
   File.WriteAllText(tmp,"v 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/-1");
   data=ModelCodec.Bake(tmp,(u,v)=>u==1?0x00ff00:v==1?0x0000ff:0xff0000);
   Check(data[6]==255&&data[16]==255&&data[26]==255);
   Console.WriteLine("UV color sampling and negative texture indices OK");
   File.WriteAllText(tmp,"v NaN 0 0");try{ModelCodec.Bake(tmp);Check(false);}catch(FormatException){}
   Console.WriteLine("OBJ indices, polygons, material colors, invalid input OK");
  }finally{File.Delete(tmp);File.Delete(Path.ChangeExtension(tmp,".mtl"));}
 }
}
