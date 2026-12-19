using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
public static class KnucklePreloader {
 public static IEnumerable<string> TargetDLLs => new string[0];
 public static void Patch(AssemblyDefinition assembly) {}
 public static void Initialize(){
  try{Prepare(BepInEx.Paths.PluginPath,BepInEx.Paths.ManagedPath,BepInEx.Paths.BepInExAssemblyDirectory);}
  catch(Exception e){Console.Error.WriteLine("[KnucklePanel] "+e);}
 }
 static string Hash(string file){
  using var sha=SHA256.Create();
  using var input=File.OpenRead(file);
  return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
 }
 public static void Prepare(string root,params string[] dirs){
  var src=Directory.GetFiles(root,"WKMultiPlayerMod.dll.original",SearchOption.AllDirectories).SingleOrDefault();
  if(src==null){Console.WriteLine("[KnucklePanel] Missing WKMultiPlayerMod.dll.original");return;}
  if(Hash(src)!="81a989aa23d50289403739a92a91d294947e6c5401f3021cf506d23ec268b6bc")throw new InvalidDataException("Expected Multi-Knuckles v1.0d");
  var panel=Directory.GetFiles(root,"KnucklePanel.dll",SearchOption.AllDirectories).Single();
  var output=Path.Combine(Path.GetDirectoryName(src),"WKMultiPlayerMod.dll");
  var stamp=output+".knucklepanel";
  if(Directory.GetFiles(root,"WKMultiPlayerMod.dll",SearchOption.AllDirectories).Any(x=>x!=output))throw new IOException("Remove duplicate mod installations");
  if(File.Exists(output)){
   if(!File.Exists(stamp)||File.ReadAllText(stamp)!=Hash(output))throw new IOException("Existing DLL left untouched");
   return;
  }
  using var resolver=new DefaultAssemblyResolver();
  foreach(var dir in dirs)resolver.AddSearchDirectory(dir);
  using var m=ModuleDefinition.ReadModule(src,new ReaderParameters{AssemblyResolver=resolver});
  using var helper=ModuleDefinition.ReadModule(panel);
var bind=m.ImportReference(helper.GetType("KnucklePanel").Methods.Single(x=>x.Name=="Bind"));
var ui=m.GetTypes().Single(t=>t.FullName=="WKMPMod.UI.UI_Manager");
var body=ui.Methods.Single(f=>f.Name=="OnSceneLoaded").Body.Instructions;
var point=body.Single(i=>i.Offset==0x5a);
point.OpCode=OpCodes.Ldfld;point.Operand=ui.Fields.Single(f=>f.Name=="_mpButton");
point.Next.OpCode=OpCodes.Nop;point.Next.Next.Operand=bind;
Console.WriteLine(m.Assembly.Name.Name);
var str=m.GetMemberReferences().First(x=>x.FullName=="System.String System.Object::ToString()");
foreach(var t in m.GetTypes()){
if(t.Name=="Patch_Item_Object_Pickup")foreach(var a in t.CustomAttributes)for(int j=0;j<a.ConstructorArguments.Count;j++){var v=a.ConstructorArguments[j];if(v.Value as string=="Pickup"){a.ConstructorArguments[j]=new CustomAttributeArgument(v.Type,"OnPickup");Console.WriteLine("Pickup fixed");}}
foreach(var f in t.Methods.Where(x=>x.HasBody)){foreach(var i in f.Body.Instructions)if(i.Operand is MethodReference mr&&mr.FullName=="System.String System.Exception::get_Message()")i.Operand=str;}}
var sw=m.GetTypes().Single(t=>t.Name=="MPSteamworks");
var cb=sw.Methods.Single(f=>f.Name=="HandleLobbyCreated").Body;
var start=cb.Instructions.First();
var cp=cb.GetILProcessor();
foreach(var ins in new[]{cp.Create(OpCodes.Ldarg_1),cp.Create(OpCodes.Ldc_I4_1),cp.Create(OpCodes.Bne_Un_S,start),cp.Create(OpCodes.Ret)})cp.InsertBefore(start,ins);
var priv=m.GetMemberReferences().Single(x=>x.FullName=="System.Boolean Steamworks.Data.Lobby::SetPrivate()");
var create=sw.NestedTypes.Single(t=>t.Name.StartsWith("<CreateRoomAsync>")).Methods.Single(f=>f.Name=="MoveNext");
create.Body.Instructions.Single(i=>i.Operand is MethodReference r && r.Name=="SetPublic").Operand=priv;
var hm=m.GetTypes().Single(t=>t.FullName.Contains("MPCore/<Host>d__42")).Methods.Single(f=>f.Name=="MoveNext");
var clip=hm.Body.Instructions.Single(i=>i.Operand is MethodReference r && r.Name=="CopyToClipboard");
clip.OpCode=OpCodes.Pop;clip.Operand=null;
var display=ui.Methods.Single(f=>f.Name=="DisplayMessage").Body;
var dp=display.GetILProcessor();
foreach(var ins in display.Instructions.Where(i=>i.OpCode==OpCodes.Ldfld||i.OpCode==OpCodes.Ldsfld).ToArray()){
var next=ins.Next;
foreach(var check in new[]{dp.Create(OpCodes.Dup),dp.Create(OpCodes.Brtrue_S,next),dp.Create(OpCodes.Pop),dp.Create(OpCodes.Ret)})dp.InsertBefore(next,check);
}
MethodReference Bridge(string name)=>m.ImportReference(helper.GetType("KnucklePanel").Methods.Single(x=>x.Name==name));
foreach(var typ in m.GetTypes())foreach(var method in typ.Methods.Where(x=>x.HasBody)){
 foreach(var i in method.Body.Instructions){
 if(i.Operand is not MethodReference mr)continue;
 string dest=(mr.DeclaringType.Name,mr.Name) switch{
 ("Item","GetFirstDataStringByType")=>"ItemValue",
 ("WorldLoader","GetCurrentLevelParentRoot")=>"ParentRoot",
 ("CL_GameManager","SetGameFlag")=>"GameFlag",
 ("CL_GameManager","SetGamemode") when method.Name=="LoadGameMode"=>"ApplyMode",
 _=>null};
 if(dest!=null){
 var target=Bridge(dest);
 if(target.Parameters.Count!=mr.Parameters.Count+(mr.HasThis?1:0))throw new Exception(mr.Name);
 i.OpCode=OpCodes.Call;i.Operand=target;
 }
 }
 if(method.Name=="HandleWorldInitRequest"){
 var block=method.Body.GetILProcessor();var first=method.Body.Instructions.First();
 foreach(var i in new[]{block.Create(OpCodes.Call,Bridge("WorldReady")),block.Create(OpCodes.Brtrue_S,first),block.Create(OpCodes.Ret)})block.InsertBefore(first,i);
 }
 if(typ.Name=="MPGameModeManager"&&method.Name=="LoadGameMode"){
 foreach(var i in method.Body.Instructions.Where(x=>x.Offset>=0x91&&x.Offset<0x9e)){
 i.OpCode=i.Offset==0x91?OpCodes.Ldloc_1:i.Offset==0x99?OpCodes.Call:OpCodes.Nop;
 i.Operand=i.Offset==0x99?Bridge("UseSeed"):null;
 }
 }
}
void Prepend(MethodDefinition md,params Instruction[] code){
 var writer=md.Body.GetILProcessor();var old=md.Body.Instructions[0];
 foreach(var op in code)writer.InsertBefore(old,op);
}
var local=m.GetTypes().Single(t=>t.Name=="MPLocalNet");
foreach(var f in local.Methods.Where(x=>x.Name is "IsLocalPeerId" or "GetLocalPlayerNumber")){
 Prepend(f,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,Bridge("IsLocalNumber")),Instruction.Create(OpCodes.Brtrue,f.Body.Instructions.First()),Instruction.Create(f.Name=="IsLocalPeerId"?OpCodes.Ldc_I4_0:OpCodes.Ldc_I4_M1),Instruction.Create(OpCodes.Ret));
}
var handlers=m.GetTypes().Single(t=>t.Name=="MPPacketHandlers");
var receive=handlers.Methods.Single(x=>x.Name=="HandleWorldInit");
var setStatus=(MethodReference)receive.Body.Instructions.Single(i=>i.Operand is MethodReference mr&&mr.Name=="SetStatus").Operand;
Prepend(receive,Instruction.Create(OpCodes.Call,Bridge("CanReceive")),Instruction.Create(OpCodes.Brtrue,receive.Body.Instructions.First()),Instruction.Create(OpCodes.Ret));
var tick=sw.Methods.Single(x=>x.Name=="Update");
Prepend(tick,Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldfld,sw.Fields.Single(x=>x.Name=="_currentLobby")),Instruction.Create(OpCodes.Call,Bridge("SyncLobby")),Instruction.Create(OpCodes.Brfalse,tick.Body.Instructions.First()),Instruction.Create(OpCodes.Ldc_I4_1),Instruction.Create(OpCodes.Ldc_I4_1),Instruction.Create(OpCodes.Call,setStatus));
var manager=m.GetTypes().Single(t=>t.Name=="MPGameModeManager");
var load=manager.Methods.Single(f=>f.Name=="LoadGameMode");
var fields=manager.NestedTypes.Single(t=>t.Name=="GameModeData").Fields;
var startLoad=load.Body.Instructions.First();
var loadIL=load.Body.GetILProcessor();
foreach(var n in new[]{"gameModeName","seed","isIron","isHard"}){
 loadIL.InsertBefore(startLoad,Instruction.Create(OpCodes.Ldarg_0));
 loadIL.InsertBefore(startLoad,Instruction.Create(OpCodes.Ldfld,fields.Single(x=>x.Name==n)));
}
loadIL.InsertBefore(startLoad,Instruction.Create(OpCodes.Call,Bridge("LoadCampaign")));
loadIL.InsertBefore(startLoad,Instruction.Create(OpCodes.Brfalse,startLoad));
foreach(var i in load.Body.Instructions.Where(i=>i.Offset>=0x11&&i.Offset<0x1c).ToList()){
 if(i.OpCode==OpCodes.Ldarg_0)loadIL.InsertBefore(startLoad,Instruction.Create(OpCodes.Ldarg_0));
 else loadIL.InsertBefore(startLoad,Instruction.Create(i.OpCode,(MethodReference)i.Operand));
}
loadIL.InsertBefore(startLoad,Instruction.Create(OpCodes.Ret));
var rp=m.GetTypes().Single(t=>t.Name=="RPContainer");
var init=rp.Methods.Single(f=>f.Name=="Initialize");
var hook=init.Body.Instructions.Single(i=>i.Offset==0x6c);
var iw=init.Body.GetILProcessor();
foreach(var prop in new[]{"get_PlayerObject","get_PlayerId","get_PlayerName"}){
 iw.InsertBefore(hook,Instruction.Create(OpCodes.Ldarg_0));
 iw.InsertBefore(hook,Instruction.Create(OpCodes.Call,rp.Methods.Single(f=>f.Name==prop)));
}
foreach(var field in new[]{"_remotePlayer","_remoteLeftHand","_remoteRightHand","_remoteTag"}){
 iw.InsertBefore(hook,Instruction.Create(OpCodes.Ldarg_0));
 iw.InsertBefore(hook,Instruction.Create(OpCodes.Ldfld,rp.Fields.Single(f=>f.Name==field)));
}
iw.InsertBefore(hook,Instruction.Create(OpCodes.Call,Bridge("Dress")));
var pit=m.GetTypes().Single(t=>t.Name=="Adapter_Piton");
foreach(var fun in pit.Methods.Where(f=>new[]{"WriteState","CreateRemote","ApplyState"}.Contains(f.Name))){
 var proc=fun.Body.GetILProcessor();
 var inst=fun.Body.Instructions;
 if(fun.Name=="WriteState"){
 var name=inst.First(x=>x.Operand is MethodReference a&&a.Name=="StripCloneSuffix");
 proc.InsertAfter(name,Instruction.Create(OpCodes.Call,Bridge("AnchorName")));
 proc.InsertAfter(name,Instruction.Create(OpCodes.Ldloc_1));
 }else{
 var name=inst.First(x=>x.Operand is MethodReference a&&a.Name=="GetString");
 proc.InsertAfter(name,Instruction.Create(OpCodes.Call,Bridge("ParseAnchor")));
 if(fun.Name=="CreateRemote"){
 var parent=inst.First(x=>x.Operand is MethodReference a&&a.Name=="set_parent");
 proc.InsertAfter(parent,Instruction.Create(OpCodes.Call,Bridge("AnchorSpawn")));
 proc.InsertAfter(parent,Instruction.Create(OpCodes.Dup));
 }else{
 var pose=inst.First(x=>x.Operand is MethodReference a&&a.Name=="SetPositionAndRotation");
 pose.OpCode=OpCodes.Call;pose.Operand=Bridge("AnchorUpdate");
 }}}
var hostTick=m.GetTypes().Single(t=>t.Name=="HostTickLoop").Methods.Single(f=>f.Name=="Update");
var flush=hostTick.Body.Instructions.First(x=>x.Operand is MethodReference a&&a.Name=="FlushHost");
hostTick.Body.GetILProcessor().InsertAfter(flush,Instruction.Create(OpCodes.Ret));
Prepend(hostTick,Instruction.Create(OpCodes.Call,Bridge("SkipSnapshot")),Instruction.Create(OpCodes.Brfalse,hostTick.Body.Instructions.First()),Instruction.Create(OpCodes.Ret));
ui.Methods.Single(f=>f.Name=="CreateMenuButton").Body.Instructions.Single(i=>i.Operand as string=="MULTI PLAY").Operand="MULTIPLAYER";
var initLoop=m.GetTypes().Single(t=>t.Name.StartsWith("<InitHandshakeRoutine>")).Methods.Single(f=>f.Name=="MoveNext");
Prepend(initLoop,Instruction.Create(OpCodes.Call,Bridge("HostOwnsRoom")),Instruction.Create(OpCodes.Brfalse,initLoop.Body.Instructions.First()),Instruction.Create(OpCodes.Ldc_I4_0),Instruction.Create(OpCodes.Ret));
  var temp=output+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   m.Write(temp);
   using(var check=ModuleDefinition.ReadModule(temp)){
    if(!check.AssemblyReferences.Any(r=>r.Name=="KnucklePanel"))throw new InvalidDataException();
   }
   File.WriteAllText(stamp,Hash(temp));
   File.Move(temp,output);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
