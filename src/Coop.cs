using UnityEngine;
using System;
using System.Linq;
using System.IO;
using Steamworks;
using Steamworks.Data;
using HarmonyLib;
using System.Collections.Generic;
using System.Threading.Tasks;
using S=CL_SaveManager.SessionSave;
public partial class KnucklePanel {
 static Lobby session;
 static bool active,installed,resuming,coopScene;
 static ulong leaderId;
 static int members;
 static string epoch="",ack="",latest="",notice="";
 static float until,recoverUntil;
 static S diskState;
 static bool Master=>leaderId!=0&&leaderId==SteamClient.SteamId.Value;
 static void Notice(string s){notice=s;until=Time.realtimeSinceStartup+9;Debug.Log("[KnucklePanel] "+s);}
 static string Root=>Path.Combine(Application.persistentDataPath,"WhiteKnuckleCoop",SteamClient.SteamId.Value.ToString());
 [Serializable] class Disk{public int[] boxes;public string token,host,player,version,resources;public bool iron,hard;public S state;}
 static Disk Read(string token,ulong owner){
 if(!Guid.TryParseExact(token,"N",out _))return null;
 var f=Path.Combine(Root,token+".json");
 if(!File.Exists(f))return null;
 var d=JsonUtility.FromJson<Disk>(File.ReadAllText(f));
 return d!=null&&d.host==owner.ToString()&&d.token==token&&d.player==SteamClient.SteamId.Value.ToString()&&d.version==Application.version&&d.state!=null&&d.state.worldSeed!=0&&d.state.saveStates!=null&&d.state.playerSave!=null?d:null;
 }
 static void WriteDisk(string token){
 var d=new Disk{boxes=opened.ToArray(),token=token,host=leaderId.ToString(),player=SteamClient.SteamId.Value.ToString(),version=Application.version,iron=SettingsManager.settings.g_iron,hard=SettingsManager.settings.g_hard,resources=Stock(),state=CL_SaveManager.instance.SaveSession(false,false,false,"",false)};
 if(d.state==null||d.state.worldSeed!=WorldLoader.instance.seed)throw new IOException("Seed mismatch");
 Directory.CreateDirectory(Root);
 string f=Path.Combine(Root,token+".json");
 File.WriteAllText(f+".tmp",JsonUtility.ToJson(d));File.Move(f+".tmp",f);
 if(Read(token,leaderId)==null)throw new IOException("Invalid checkpoint");
 ack=token;session.SetMemberData("wk_ack4",token);
 Notice("Disk saved");
 }
 static void SaveDisk(bool __runOriginal){
 if(!__runOriginal||!active||!WorldReady()||!Master)return;
 try{
 string token=Guid.NewGuid().ToString("N");WriteDisk(token);
 if(!session.SetData("wk_disk4",epoch+":"+token+":"+WorldLoader.instance.seed))Notice("Saved on host only");
 latest=token;
 }catch(Exception e){Debug.LogException(e);Notice("Disk save failed");}
 }
 static void Prepare(Disk d){
 coopScene=true;loadingUntil=Time.realtimeSinceStartup+8;
 diskState=d?.state;CL_SaveManager.loadSessionSaveOnLoad=diskState!=null;
 if(d==null)return;
 UseSeed(diskState.worldSeed);SettingsManager.settings.g_iron=d.iron;SettingsManager.settings.g_hard=d.hard;
 RestoreStock(d.resources);if(d.boxes!=null)opened.UnionWith(d.boxes);
 }
 static bool Load(ref S __result){if(diskState==null)return true;__result=diskState;return false;}
 static void Loaded(){diskState=null;}
 static bool Protect(){return !coopScene;}
 static void Redirect(ref string __1){if(coopScene)__1="wk-coop-"+__1;}
 static bool Score(ref Task<ValueTuple<bool,Task>> __result){
 if(!coopScene)return true;__result=Task.FromResult((false,Task.CompletedTask));return false;
 }
 static string Previous(ulong id){
 try{if(Directory.Exists(Root))foreach(var f in new DirectoryInfo(Root).GetFiles("*.json").OrderByDescending(x=>x.LastWriteTimeUtc)){
 var t=Path.GetFileNameWithoutExtension(f.Name);try{if(Read(t,id)!=null)return t;}catch(Exception e){Debug.LogWarning(e.Message);}
 }}catch(Exception e){Debug.LogWarning(e.Message);}return "";
 }
 bool Begin(Lobby l){
 var d=resuming?Read(latest,l.Owner.Id.Value):null;
 if(resuming&&(d==null||l.Members.Any(x=>x.Id.Value!=l.Owner.Id.Value&&l.GetMemberData(x,"wk_has4")!=latest))){
 status="Every player needs a copy of this save";starting=false;return false;}
 if(!CheckRoster(l,out var roster)){
 canStart=false;status="Waiting for everyone to ready up";starting=false;return false;}
 var run=Guid.NewGuid().ToString("N");
 if(!l.SetData("wk_run6",run+":"+(d?.token??"")+":"+string.Join(",",roster.Select(x=>x.ToString())))){status="Steam unavailable";starting=false;return false;}
 ResetWorld();epoch=run;active=true;Prepare(d);
 runSeed=d?.state.worldSeed??UnityEngine.Random.Range(1,99999999);
 UseSeed(runSeed);return true;
 }
 static string offered="";
 static bool Join(int seed){
 if(session.Id.Value==0)return false;
 var parts=(session.GetData("wk_run6")??"").Split(':');
 if(parts.Length!=3||!Guid.TryParseExact(parts[0],"N",out _))return false;
 bool watch=!parts[2].Split(',').Contains(SteamClient.SteamId.Value.ToString())||played==parts[0];
 var d=Read(parts[1],leaderId);
 if(!watch&&parts[1]!=""&&(d==null||d.state.worldSeed!=seed)){syncText="Local save missing";return false;}
 syncText="Waiting for host map…";var map=ReadRoute(parts[0],seed);if(map==null)return false;
 ResetWorld();incoming=map;played=epoch=parts[0];active=true;observer=watch;Prepare(watch?null:d);return true;
 }
 static void Maintain(Lobby l,ulong owner,float now){
 session=l;
 if(leaderId!=owner){leaderId=owner;offered="";latest=owner!=0&&Master?Previous(owner):"";members=0;}
 if(owner==0){Disconnect();return;}
 int n=l.MemberCount;
 if(InMenu()&&Time.realtimeSinceStartup>=loadingUntil){
 active=false;observer=false;diskState=null;
 if(Master){if(offered!=latest&&l.SetData("wk_offer4",latest))offered=latest;}
 else{var t=l.GetData("wk_offer4")??"";if(t!=offered){l.SetMemberData("wk_has4",Read(t,owner)!=null?t:"-");offered=t;}}
 }else if(active&&WorldReady()){
 if(n<members&&Master)recoverUntil=now+3;
 if(now<recoverUntil&&Master){
 var p=ENT_Player.GetPlayer();var gm=CL_GameManager.gMan;
 if(p!=null&&!p.IsDead()&&gm!=null&&!CL_GameManager.IsLoading()&&!gm.isPaused){
 recoverUntil=0;
 if(p.IsMoveLocked()||p.IsInputLocked()){p.UnLock();p.UnlockInteraction();}
 if(Time.timeScale==0)Time.timeScale=1;
 }}
 if(observer){members=n;return;}
 if(!Master){
 var a=(l.GetData("wk_disk4")??"").Split(':');
 if(a.Length==3&&a[0]==epoch&&a[1]!=ack&&Guid.TryParseExact(a[1],"N",out _)&&a[2]==WorldLoader.instance.seed.ToString()){
 try{WriteDisk(a[1]);}catch(Exception e){ack=a[1];Debug.LogException(e);Notice("Local save failed");}}
 }else if(ack!=""&&now<until&&notice.StartsWith("Disk"))notice="Disk   /   players saved   "+l.Members.Count(x=>x.Id.Value==owner||l.GetMemberData(x,"wk_ack4")==ack)+" of "+n;
 WorldTick(l);
 }
 members=n;
 }
 static Harmony hooks;
 static void Hook(Type t,string name,string pre=null,string post=null){
 try{var m=AccessTools.Method(t,name)??throw new MissingMethodException(name);
 hooks.Patch(m,pre==null?null:new HarmonyMethod(typeof(KnucklePanel),pre),post==null?null:new HarmonyMethod(typeof(KnucklePanel),post));}
 catch(Exception e){Debug.LogError("[KnucklePanel] "+name+" "+e);}
 }
 static void Install(){
 if(installed)return;installed=true;hooks=new Harmony("wk.panel.coop6");
 UnityEngine.SceneManagement.SceneManager.activeSceneChanged+=(oldScene,newScene)=>{
 if(newScene.name=="Main-Menu"){
 active=observer=soloOffer=soloConfirmed=coopScene=false;diskState=null;loadingUntil=0;
 ResetWorld();
 }
 };
 Hook(typeof(App_SavePage),"AddSave",null,"SaveDisk");
 Hook(typeof(CL_SaveManager),"LoadSessionFromFile","Load");
 Hook(typeof(CL_SaveManager),"LoadSession",null,"Loaded");
 Hook(typeof(CL_SaveManager),"SaveSessionToFile","Redirect");
 Hook(typeof(CL_SaveManager),"DeleteSessionSave","Protect");
 Hook(AccessTools.TypeByName("SteamManager+SteamLeaderboardApi"),"PlaceScore","Score");
 Hook(typeof(WorldLoader),"Initialize","ApplyRunSeed");
 Hook(typeof(WorldLoader),"LoadUnload","StreamHeight");
 Hook(typeof(WorldLoader),"GetClosestLevelToPosition","StreamPosition");
 Hook(typeof(CL_GameManager),"GetSeededRandom","SharedRandom");
 Hook(typeof(M_Level),"Initialize","LevelTrace");
 Hook(typeof(UT_RandomTransform),"Randomize","RandomStart","RandomEnd");
 hooks.Patch(AccessTools.Method(typeof(UT_SPT_Spawner),"Spawn",new[]{typeof(string)}),new HarmonyMethod(typeof(KnucklePanel),"RandomStart"),new HarmonyMethod(typeof(KnucklePanel),"RandomEnd"));
 RouteHooks();FlipHooks();
 WorldHooks();
 var obj=new GameObject("WK checkpoint");UnityEngine.Object.DontDestroyOnLoad(obj);obj.AddComponent<DiskHUD>();
 Debug.Log("[KnucklePanel] Coop 6.0.5 ready (route HUD, ready gate)");
 }
 // The loader selects its active level from the local player's position even when
 // Camera.main follows a different climber. Do not move the dead player's body.
 static bool SpectatorPoint(out Vector3 point){
  point=default;
  if(!observer||!active||watching==0||!peers.TryGetValue(watching,out var peer)||
     peer.body==null||peer.dead||Time.unscaledTime-peer.last>=4)return false;
  point=peer.target;return true;
 }
 static void StreamHeight(ref float __0,bool __1){
  if(!__1&&SpectatorPoint(out var point))__0=point.y;
 }
 static void StreamPosition(ref Vector3 __0){
  if(!SpectatorPoint(out var point))return;
  var p=ENT_Player.GetPlayer();
  if(p!=null&&(__0-p.transform.position).sqrMagnitude<.0001f)__0=point;
 }
 public class DiskHUD:MonoBehaviour{
 Transform focus;
 void OnEnable(){Camera.onPreCull+=BeforeRender;}
 void OnDisable(){Camera.onPreCull-=BeforeRender;}
 void BeforeRender(Camera cam){
  if(!active||!observer||focus==null||cam==null||cam!=Camera.main||!WorldReady()||CL_GameManager.IsLoading())return;
  Follow(cam);
 }
 void Update(){
 if(active&&Master&&Input.GetKeyDown(KeyCode.F6))RequestRestart();
 if(soloOffer&&Input.GetKeyDown(KeyCode.F9)){soloConfirmed=true;soloOffer=false;}
 }
 void LateUpdate(){
 if(!observer||!active||!WorldReady()||CL_GameManager.IsLoading()||CL_GameManager.gMan==null){focus=null;return;}
 var p=ENT_Player.GetPlayer();
 bool paused=CL_GameManager.gMan.isPaused;
 if(!paused&&p!=null&&!p.IsMoveLocked()){p.Lock();p.LockInteraction();}
 focus=Watch(!paused&&Input.GetKeyDown(KeyCode.Tab));
 Follow(Camera.main);
 }
 void Follow(Camera cam){
 if(focus!=null&&cam!=null){
 var aim=focus.position+Vector3.up*.45f;
 var eye=aim-focus.forward*2.6f+Vector3.up*.8f;
 Vector3 delta=eye-aim;
 float radius=Mathf.Clamp(cam.nearClipPlane*1.5f,.14f,.42f);
 if(Physics.SphereCast(aim,radius,delta.normalized,out var hit,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
  eye=aim+delta.normalized*Mathf.Max(.08f,hit.distance-.05f);
 if((eye-aim).sqrMagnitude>.01f)cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
 }
 }
 }
 static bool leavingRun;
 static void BeforeMenu(){
  if(!active||driver==null)return;
  leavingRun=true;
  try{driver.ExitLobby();}finally{leavingRun=false;}
 }
 static void LeaveRun(){
  if(!active||CL_GameManager.gMan==null)return;
  var gm=CL_GameManager.gMan;
  BeforeMenu();
  if(gm.isPaused)gm.UnPause();
  Time.timeScale=1;CL_GameManager.gamemode=null;gm.LoadScene("Main-Menu",false);
 }
 static bool PauseKill(){
  if(!active||CL_GameManager.gMan==null||!CL_GameManager.gMan.isPaused)return true;
  LeaveRun();return false;
 }
 static bool PauseState(string __0)=>__0!="die"||PauseKill();
 void DrawRecovery(){
  bool prompt=soloOffer,paused=active&&CL_GameManager.gMan!=null&&CL_GameManager.gMan.isPaused;
  bool buttons=active&&(paused||fallen||restartUntil>Time.realtimeSinceStartup);
  bool watch=active&&observer;
  string info=Time.realtimeSinceStartup<until?notice:active?gateStatus:"";
  if(!prompt&&!buttons&&!watch&&string.IsNullOrEmpty(info))return;
  if(type==null)InitSkin();
  var old=GUI.matrix;var tint=GUI.color;int depth=GUI.depth;
  float scale=Mathf.Min(Screen.width/580f,Mathf.Clamp(Screen.height/1080f,.8f,1.5f));
  int h=14+(watch?51:0)+(buttons?46:0)+(string.IsNullOrEmpty(info)?0:32)+(prompt?32:0);
  try{
   GUI.depth=-90;
   GUI.matrix=Matrix4x4.TRS(new Vector3(Mathf.Round((Screen.width-540*scale)/2),Screen.height-h*scale-16,0),Quaternion.identity,new Vector3(scale,scale,1));
   HudPlate(0,0,540,h,0x3D3B3B);
   int y=7;
   if(watch){
    Text(15,y,155,39,"SPECTATING",21,paper,true);
    string target=watching==0?"NO LIVING PLAYERS":ShortLabel(new Friend((SteamId)watching).Name,24);
    Text(175,y,248,39,target,18,paper,false,1);
    HudPlate(437,y+5,88,30,0x891A19);Text(437,y+5,88,30,"TAB  >",15,paper,false,1);
    Fill(15,y+43,510,2,paper);y+=51;
   }
   if(prompt){Text(15,y,510,30,"F9   LEAVE SOLO WITHOUT SAVING AND JOIN HOST",15,paper,false,1);y+=32;}
   if(!string.IsNullOrEmpty(info)){Text(15,y,510,30,info,16,dim,false,1);y+=32;}
   if(buttons){
    if(Master&&Btn(15,y+3,250,38,restartUntil>Time.realtimeSinceStartup?"CONFIRM RESTART  [F6]":"RESTART  [F6]",1))RequestRestart();
    if(Btn(Master?275:145,y+3,250,38,"LEAVE RUN",2))LeaveRun();
   }
  }finally{GUI.matrix=old;GUI.color=tint;GUI.depth=depth;}
 }
 static Dictionary<int,int> used=new Dictionary<int,int>();
 static Dictionary<int,UT_ItemRecharger> stations=new Dictionary<int,UT_ItemRecharger>();
 static Dictionary<ulong,string> grants=new Dictionary<ulong,string>();
 static Dictionary<int,UT_Spin> spins=new Dictionary<int,UT_Spin>();
 static Dictionary<int,Component> beasts=new Dictionary<int,Component>();
 static Dictionary<ulong,string> hits=new Dictionary<ulong,string>();
 static Func<Vector3,Transform> nearest;
 static string request="",snapshot="",lastHit="";
 static Action refill;
 static bool applying;
 static float timeout;
 static int Key(Transform t){
 unchecked{int h=17;for(int i=0;i<8&&t!=null;i++,t=t.parent){
 foreach(char c in t.name)h=h*31+c;
 if(i<4)h=h*31+t.GetSiblingIndex();
 }return h;}
 }
 static string Stock()=>string.Join(",",used.Select(p=>p.Key+"="+p.Value));
 static void RestoreStock(string s){
 foreach(var row in (s??"").Split(',')){
 var a=row.Split('=');
 if(a.Length==2&&int.TryParse(a[0],out int k)&&int.TryParse(a[1],out int count)&&count>=0)used[k]=count;
 }}
 static void ResetWorld(){
 ClearRecovery();
 ClearRoute();
 ResetItems();
 used.Clear();stations.Clear();keys.Clear();spins.Clear();grants.Clear();beasts.Clear();hits.Clear();
 recoverUntil=0;huntEvents.Clear();supplies.Clear();opened.Clear();holders.Clear();grabbing=owners="";
 ResetGates();corrections.Clear();phaseData=null;
 request=snapshot=lastHit=ack="";refill=null;
 }
 static int runSeed;
 static int WorldKey(Transform t,bool item=false){
 unchecked{
 int h=runSeed;
 for(int i=0;t!=null&&i<64;i++,t=t.parent){
 foreach(char c in t.name)h=h*31+c;
 // Stop before the scene root, where local objects change sibling order.
 bool level=t.TryGetComponent<M_Level>(out var room);
 Vector3 v=item||level||t.parent==null?t.position:t.localPosition;
 int precision=item?20:100;
 h=h*31+Mathf.RoundToInt(v.x*precision);
 h=h*31+Mathf.RoundToInt(v.y*precision);
 h=h*31+Mathf.RoundToInt(v.z*precision);
 if(level)return h*31+room.GetLevelSeed();
 if(item)return h;
 }
 return h;
 }}
 static bool SharedRandom(Transform __0,ref PcgRandom __result){
 if(!active||runSeed==0||__0==null)return true;
 int hash=LayoutKey(__0);
 __result=new PcgRandom{inc=(ulong)(uint)hash*2+1,state=(ulong)(uint)runSeed};
 __result.Next();__result.Next();return false;
 }
 static void ApplyRunSeed(){
 if(active&&runSeed!=0)UseSeed(runSeed);
 }
 static void LevelTrace(M_Level __instance,int __0){
 if(active)Debug.Log("[KnucklePanel] World "+runSeed+" level "+__0+" "+__instance.name);
 }
 static void RandomStart(Component __instance,out UnityEngine.Random.State? __state){
 __state=null;if(!active||WorldLoader.instance==null)return;
 __state=UnityEngine.Random.state;UnityEngine.Random.InitState(LayoutKey(__instance.transform));
 if(__instance is UT_Spin spin)spins[Key(spin.transform)]=spin;
 }
 static void RandomEnd(UnityEngine.Random.State? __state){if(__state.HasValue)UnityEngine.Random.state=__state.Value;}
 static readonly AccessTools.FieldRef<UT_ItemRecharger,int> Uses=AccessTools.FieldRefAccess<UT_ItemRecharger,int>("currentUses");
 static Dictionary<UT_ItemRecharger,int> keys=new Dictionary<UT_ItemRecharger,int>();
 static int StationKey(UT_ItemRecharger s){
 if(!keys.TryGetValue(s,out var k))keys[s]=k=Key(s.transform);
 return k;
 }
 static void Station(UT_ItemRecharger __instance){
 if(!active)return;int k=StationKey(__instance);stations[k]=__instance;
 if(used.TryGetValue(k,out int n))Uses(__instance)=Math.Max(n,Uses(__instance));
 }
 static bool Charge(UT_ItemRecharger __instance,Item __0,string __1,string __2){
 if(observer)return false;
 if(!active||applying||__instance.maxUses<0)return true;
 Station(__instance);if(!__instance.CanRecharge())return false;
 int k=StationKey(__instance);
 if(Master){used[k]=Uses(__instance)+1;return true;}
 if(refill!=null)return false;
 request=epoch+":"+k+":"+Guid.NewGuid().ToString("N");
 refill=()=>{if(__instance==null||__0==null)return;
 int n=Uses(__instance);try{applying=true;Uses(__instance)=Math.Min(n,__instance.maxUses);AccessTools.Method(typeof(UT_ItemRecharger),"Recharge").Invoke(__instance,new object[]{__0,__1,__2});}finally{applying=false;Uses(__instance)=Math.Max(n,used.ContainsKey(k)?used[k]:n+1);}};
 timeout=Time.realtimeSinceStartup+8;session.SetMemberData("wk_req4",request);return false;
 }
 static readonly AccessTools.FieldRef<DEN_VentThing,bool> Caught=AccessTools.FieldRefAccess<DEN_VentThing,bool>("hasGrabbedTarget");
 static void Rescue(Component __instance,bool __result){
 if(!active||observer||!__result)return;
 session.SetMemberData("wk_hit4",epoch+":"+Key(__instance.transform)+":"+Time.frameCount);
 }
 static void Release(int k){
 if(!beasts.TryGetValue(k,out var c)||c==null)return;
 if(c is DEN_VentThing v&&Caught(v))v.DropTarget(true);
 if(c is DEN_Barnacle b&&(bool)AccessTools.Method(typeof(DEN_Barnacle),"IsPulling").Invoke(b,null))b.ReleaseGrapple();
 }
 static void Track(Component __instance){if(active)beasts[Key(__instance.transform)]=__instance;}
 static void Aim(AIGameEntity __instance){
 if(!active||members<2||nearest==null||(Time.frameCount+__instance.GetInstanceID())%10!=0)return;
 if(!Master)return; var t=nearest(__instance.transform.position);if(t==null)return;
 __instance.SetTarget(t);__instance.SetTargetPosition(t.position);
 }
 static void WorldTick(Lobby l){
 Phase(l);
 if(members>1&&beasts.Count!=0)Grabs(l);
 if(Master){
 foreach(var m in l.Members){
 ulong id=m.Id.Value;var h=l.GetMemberData(m,"wk_hit4")??"";
 if(id!=leaderId){BoxRequest(l.GetMemberData(m,"wk_box4"));CheckHunt(m,l);}
 if(h.StartsWith(epoch+":")&&(!hits.TryGetValue(id,out var old)||old!=h)&&int.TryParse(h.Split(':')[1],out int enemy)){
 hits[id]=h;l.SetData("wk_rescue4",h);lastHit=h;Release(enemy);}
 if(id==leaderId)continue;
 var r=l.GetMemberData(m,"wk_req4")??"";
 if(!r.StartsWith(epoch+":")||r.Length>84||(grants.TryGetValue(id,out var prev)&&prev==r)||!int.TryParse(r.Split(':')[1],out int k))continue;
 if(!stations.TryGetValue(k,out var st)||st==null){
 foreach(var s in UnityEngine.Object.FindObjectsByType<UT_ItemRecharger>(FindObjectsSortMode.None))Station(s);
 stations.TryGetValue(k,out st);}
 bool ok=st!=null&&st.maxUses>=0&&st.CanRecharge();
 if(ok)used[k]=++Uses(st);
 grants[id]=r;l.SetData("wk_grant4"+id,r+(ok?"+":"-"));
 }
 string data=epoch+":"+Stock();if(data!=snapshot&&l.SetData("wk_stock4",data))snapshot=data;
 }else{
 var h=l.GetData("wk_rescue4")??"";
 if(h!=lastHit&&h.StartsWith(epoch+":")&&int.TryParse(h.Split(':')[1],out int k)){lastHit=h;Release(k);}
 if(refill!=null){
 var g=l.GetData("wk_grant4"+SteamClient.SteamId.Value);
 if(g==request+"+"||g==request+"-"||Time.realtimeSinceStartup>timeout){
 var action=refill;refill=null;session.SetMemberData("wk_req4","-");
 if(g==request+"+")action();else Notice("No charge received");
 }}
 var data=l.GetData("wk_stock4")??"";
 if(data!=snapshot&&data.StartsWith(epoch+":")){snapshot=data;RestoreStock(data.Substring(epoch.Length+1));}
 }}
 static bool observer,soloOffer,soloConfirmed;
 static string played="";
 static bool Playing()=>!observer;
 static void Disconnect(){
 if(fallen&&WorldReady()&&!leavingRun){var p=ENT_Player.GetPlayer();if(p!=null)p.Revive();}ClearRecovery();
 if(active)ResetItems();
 if(observer){var p=ENT_Player.GetPlayer();if(p!=null){p.UnLock();p.UnlockInteraction();}}
 active=observer=soloOffer=soloConfirmed=false;leaderId=0;session=default;members=0;
 }
 static readonly Dictionary<ulong,string> huntEvents=new Dictionary<ulong,string>();
 static void HuntSignal(){
 if(active&&!observer&&!Master)session.SetMemberData("wk_hunt4",epoch+":"+Time.frameCount);
 }
 static void CheckHunt(Friend f,Lobby l){
 var value=l.GetMemberData(f,"wk_hunt4");
 if(string.IsNullOrEmpty(value)||!value.StartsWith(epoch+":")||(huntEvents.TryGetValue(f.Id.Value,out var last)&&last==value))return;
 var p=ENT_Player.GetPlayer();
 if(p!=null&&p.IsDead()&&nearest(p.transform.position)!=null){
 var face=UnityEngine.Object.FindFirstObjectByType<DEN_Face>();
 if(face!=null){DEN_Face.SetActive(true);DEN_Face.StartHunt();}
 }
 huntEvents[f.Id.Value]=value;
 }
 static void WorldHooks(){
 Hook(typeof(UT_GameStateController),"LoadMainMenu","BeforeMenu");
 Hook(typeof(UT_GameStateController),"KillPlayer","PauseKill");
 Hook(typeof(CL_GameManager),"ChangeState","PauseState");
 Hook(typeof(CL_GameManager),"Die","OnDefeat");
 Hook(typeof(UT_FaceController),"StartHunt",null,"HuntSignal");
 Hook(typeof(UT_SPT_Spawner),"Start",null,"IndexSupply");
 hooks.Patch(AccessTools.Method(typeof(UT_SPT_Spawner),"Spawn",new[]{typeof(string)}),new HarmonyMethod(typeof(KnucklePanel),"Supply"));
 Hook(typeof(ENT_Player),"Damage","Playing");Hook(typeof(Item_Object),"CanPickup","PickupAllowed");
 Hook(typeof(Item_Object),"Start",null,"RegisterItem");
 Hook(typeof(Item_Object),"OnPickup",null,"Picked");
 Hook(typeof(Item_Object),"OnPlaceInWorld",null,"Dropped");
 Hook(typeof(Inventory),"DropItemIntoWorld",null,"FromBag");
 Hook(typeof(Item),"PlaceInWorld",null,"PlacedItem");
 
 Hook(typeof(UT_Spin),"Update",null,"Smooth");
 Hook(typeof(UT_ItemRecharger),"CanRecharge","Station");
 Hook(typeof(UT_ItemRecharger),"Recharge","Charge");
 foreach(var t in new[]{typeof(UT_Spin),typeof(UT_RandomChildActivator)})Hook(t,"Start","RandomStart","RandomEnd");
 foreach(var t in new[]{typeof(DEN_Barnacle),typeof(DEN_VentThing)}){
 Hook(t,"Damage",null,"Rescue");Hook(t,t==typeof(DEN_Barnacle)?"Start":"Awake",null,"Track");}
 nearest=Nearest;
 Hook(typeof(DEN_Teeth),"Update","Aim");Hook(typeof(DEN_Face),"Update","Aim");
 Hook(typeof(UT_SimpleAnimatorController),"SetAnimatorBool","Gate");
 }
 static float nextPhase;
 static string phaseData;
 static Dictionary<UT_Spin,Quaternion> corrections=new Dictionary<UT_Spin,Quaternion>();
 static void Phase(Lobby l){
 if(members<2||spins.Count==0)return;
 if(Master){
 if(Time.unscaledTime<nextPhase)return;nextPhase=Time.unscaledTime+1.25f;
 var player=ENT_Player.GetPlayer();if(player==null)return;
 var pos=player.transform.position;
 var buf=new System.Text.StringBuilder(epoch);
 foreach(var kv in spins){
 if(kv.Value==null||!kv.Value.isActiveAndEnabled||(kv.Value.transform.position-pos).sqrMagnitude>22500)continue;
 var a=kv.Value.transform.localEulerAngles;
 buf.Append('|').Append(kv.Key).Append(',').Append(Mathf.RoundToInt(a.x*10)).Append(',').Append(Mathf.RoundToInt(a.y*10)).Append(',').Append(Mathf.RoundToInt(a.z*10));
 if(buf.Length>3000)break;
 }
 string data=buf.ToString();if(phaseData!=data&&l.SetData("wk_rot4",data))phaseData=data;
 }else{
 string data=l.GetData("wk_rot4");if(data==null||data==phaseData||!data.StartsWith(epoch+"|"))return;
 phaseData=data;
 foreach(var row in data.Split('|')){
 var a=row.Split(',');
 if(a.Length==4&&int.TryParse(a[0],out int k)&&spins.TryGetValue(k,out var s)&&s!=null&&int.TryParse(a[1],out int x)&&int.TryParse(a[2],out int y)&&int.TryParse(a[3],out int z)){
 corrections[s]=Quaternion.Inverse(s.transform.localRotation)*Quaternion.Euler(x*.1f,y*.1f,z*.1f);
 }}
 }}
 static void Smooth(UT_Spin __instance){
 if(!active||!corrections.TryGetValue(__instance,out var q))return;
 var delta=Quaternion.Slerp(Quaternion.identity,q,Time.deltaTime*6);
 __instance.transform.localRotation*=delta;
 if(Quaternion.Angle(q,Quaternion.identity)<.4f)corrections.Remove(__instance);else corrections[__instance]=Quaternion.Inverse(delta)*q;
 }
 // Only manually triggered, item-only tables belong to the shared supply pool.
 static Dictionary<int,UT_SPT_Spawner> supplies=new Dictionary<int,UT_SPT_Spawner>();
 static HashSet<int> opened=new HashSet<int>();
 static readonly AccessTools.FieldRef<UT_SPT_Spawner,bool> automatic=AccessTools.FieldRefAccess<UT_SPT_Spawner,bool>("spawnOnStart");
 static readonly AccessTools.FieldRef<UT_SPT_Spawner,SpawnTable> table=AccessTools.FieldRefAccess<UT_SPT_Spawner,SpawnTable>("spawnTable");
 static void IndexSupply(UT_SPT_Spawner __instance){
 if(!active||automatic(__instance))return;
 var t=table(__instance);
 if(t==null||t.spawnList==null||t.spawnList.Count==0)return;
 foreach(var a in t.spawnList){
 if(a==null||a.prefabs==null)return;
 foreach(var obj in a.prefabs)if(obj!=null&&obj.GetComponent<Item_Object>()==null)return;
 }
 int k=WorldKey(__instance.transform);
 supplies[k]=__instance;
 if(pendingBoxes.Remove(k))ReplayBox(k);
 }
 static bool Supply(UT_SPT_Spawner __instance,string __0){
 if(!active||automatic(__instance)||!string.IsNullOrEmpty(__0))return true;
 var k=WorldKey(__instance.transform);
 if(!supplies.ContainsKey(k))IndexSupply(__instance);
 if(!supplies.ContainsKey(k))return true;
 if(replaying)return opened.Add(k);
 if(observer||opened.Contains(k))return false;
 if(Master){if(!opened.Add(k))return false;BroadcastBox(k);return true;}
 session.SetMemberData("wk_box4",epoch+":"+k);return false;
 }
 static void BoxRequest(string text){
 if(text==null||!text.StartsWith(epoch+":")||!int.TryParse(text.Substring(epoch.Length+1),out var k)||opened.Contains(k))return;
 if(supplies.TryGetValue(k,out var s)&&s!=null&&s.isActiveAndEnabled)s.Spawn();
 }
 static readonly System.Reflection.MethodInfo Pulling=AccessTools.Method(typeof(DEN_Barnacle),"IsPulling");
 static Dictionary<int,ulong> holders=new Dictionary<int,ulong>();
 static string grabbing="",owners="";
 static void Grabs(Lobby l){
 var local="";
 foreach(var pair in beasts){
 var c=pair.Value;
 if(c==null||!c.gameObject.activeInHierarchy)continue;
 if((c is DEN_VentThing v&&Caught(v))||(c is DEN_Barnacle b&&(bool)Pulling.Invoke(b,null))){
 local=epoch+":"+pair.Key;break;}
 }
 if(local!=grabbing){grabbing=local;l.SetMemberData("wk_caught4",local==""?"-":local);}
 if(Master){
 var claims=new Dictionary<int,ulong>();
 foreach(var f in l.Members){
 var s=f.Id.Value==leaderId?local:l.GetMemberData(f,"wk_caught4");
 if(s==null||!s.StartsWith(epoch+":")||!int.TryParse(s.Substring(epoch.Length+1),out int k))continue;
 if(!claims.ContainsKey(k)||(holders.TryGetValue(k,out var old)&&old==f.Id.Value))claims[k]=f.Id.Value;
 }
 holders=claims;
 var msg=epoch+"|"+string.Join("|",claims.Select(x=>x.Key+":"+x.Value));
 if(msg!=owners&&l.SetData("wk_taken4",msg))owners=msg;
 }else{
 var s=l.GetData("wk_taken4");
 if(s!=null&&s!=owners&&s.StartsWith(epoch+"|")){
 owners=s;holders.Clear();
 foreach(var line in s.Split('|')){
 var a=line.Split(':');if(a.Length==2&&int.TryParse(a[0],out int k)&&ulong.TryParse(a[1],out var who))holders[k]=who;}
 }}
 if(local!=""&&int.TryParse(local.Substring(epoch.Length+1),out var id)&&holders.TryGetValue(id,out var user)&&user!=SteamClient.SteamId.Value)Release(id);
 }
}
