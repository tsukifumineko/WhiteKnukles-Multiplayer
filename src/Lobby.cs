using Color=UnityEngine.Color;
using Color32=UnityEngine.Color32;
using Rect=UnityEngine.Rect;
using Steamworks;
using Steamworks.Data;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using System;
using System.Reflection;
public partial class KnucklePanel:MonoBehaviour{
 bool owner,starting;
 public static bool IsLocalNumber(ulong id){return id>76500000000000000UL&&id<=76500000000000000UL+int.MaxValue;}
 const string SyncKey="wk_campaign_v602";
 static float syncNext,seenAt,loadingUntil;
 static string seen="",published="",syncText="";
 static ulong tracked;
 public static bool ReadRun(string text,ulong ownerId,ulong lobbyId,out int seed,out bool iron,out bool hard){
 seed=0;iron=hard=false;
 if(string.IsNullOrEmpty(text)||ownerId==0||lobbyId==0||text.Length>100)return false;
 var p=text.Split(':');
 if(p.Length!=5||p[0]!=ownerId.ToString()||p[1]!=lobbyId.ToString()||
 !int.TryParse(p[2],out seed)||seed==0||(p[3]!="0"&&p[3]!="1")||(p[4]!="0"&&p[4]!="1"))return false;
 iron=p[3]=="1";hard=p[4]=="1";return true;
 }

 public static bool CanReceive(){return (InMenu()||soloConfirmed)&&Time.realtimeSinceStartup>=loadingUntil;}
 public static bool LoadCampaign(string name,int? seed,bool iron,bool hard){
 if(name!="GM_Campaign"||!seed.HasValue||seed.Value==0||(!InMenu()&&!soloConfirmed))return false;
 if(!CanReceive())return true;
 var mode=Campaign();
 if(mode==null)return false;
 if(!Join(seed.Value))return false;
 soloConfirmed=soloOffer=false;Time.timeScale=1;
 runSeed=seed.Value;UseSeed(runSeed);
 SettingsManager.settings.g_iron=iron;SettingsManager.settings.g_hard=hard;
 CL_GameManager.gamemode=mode;
 Debug.Log("[KnucklePanel] Guest loading campaign, seed="+seed.Value);
 UnityEngine.SceneManagement.SceneManager.LoadScene(mode.gamemodeScene);
 loadingUntil=Time.realtimeSinceStartup+8;
 return true;
 }
 public static bool SyncLobby(Lobby lobby){
 float now=Time.realtimeSinceStartup;
 if(now<syncNext)return false;
 syncNext=now+.5f;
 try{
 ulong roomId=lobby.Id.Value;
 if(roomId!=tracked){Disconnect();tracked=roomId;seen=published=syncText="";loadingUntil=0;}
 if(roomId==0||!SteamClient.IsValid){Disconnect();return false;}
 Looks.Sync(lobby);
 ulong leader=lobby.Owner.Id.Value;
 Maintain(lobby,leader,now);
 if(leader==0)return false;
 if(leader==SteamClient.SteamId.Value){
 if(!active||!WorldReady()||CL_GameManager.gamemode==null||CL_GameManager.gamemode.name!="GM_Campaign"){
 if(published!=""&&InMenu()&&lobby.DeleteData(SyncKey))published="";
 return false;
 }
 PublishRoute();if(!routeReady)return false;
 var cfg=SettingsManager.settings;
 string v=leader+":"+roomId+":"+runSeed+":"+(cfg.g_iron?"1":"0")+":"+(cfg.g_hard?"1":"0");
 if(v!=published&&lobby.SetData(SyncKey,v)){
 published=v;Debug.Log("[KnucklePanel] Campaign ready in Steam, seed="+runSeed);
 }
 return false;
 }
 if(!active&&WorldReady()&&!soloConfirmed){
 soloOffer=ReadRun(lobby.GetData(SyncKey),leader,roomId,out _,out _,out _);return false;}
 if(!CanReceive())return false;
 string data=lobby.GetData(SyncKey);
 if(!ReadRun(data,leader,roomId,out var seed,out var iron,out var hard)){seen=syncText="";return false;}
 if(seen!=data){seen=data;seenAt=now;syncText="Syncing world…";return false;}
 if(now-seenAt<3)return false;
 if(string.IsNullOrEmpty(lobby.GetData("wk_run6"))){syncText="Host needs version 6.0.5";return false;}
 syncText="Loading campaign…";
 if(LoadCampaign("GM_Campaign",seed,iron,hard))return true;
 if(syncText=="Loading campaign…")syncText="Campaign not found. Check your game version.";
 }catch(Exception e){syncText="Sync failed. Retrying in 3 seconds.";syncNext=now+3;Debug.LogException(e);}
 return false;
 }
 static M_Gamemode Campaign(){
 return Resources.FindObjectsOfTypeAll<M_Gamemode>().FirstOrDefault(x=>x!=null&&x.name=="GM_Campaign"&&x.gamemodeScene=="Game-Main");
 }
 public static bool WorldReady(){
 return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Game-Main"&&WorldLoader.instance!=null&&WorldLoader.instance.seed!=0;
 }
 public static void UseSeed(int seed){typeof(WorldLoader).GetField("presetSeed",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).SetValue(null,seed);}
 public static void ApplyMode(CL_GameManager gm,M_Gamemode mode){
 if(gm!=null&&CL_GameManager.gamemode!=null)gm.SetGamemode(mode);
 else CL_GameManager.gamemode=mode;
 }
 bool canStart;
 int readyGuests;
 static string CurrentRound(Lobby l)=>ReadyGate.Round(l.Id.Value,l.Owner.Id.Value,l.GetData("wk_run6"));
 static bool CheckRoster(Lobby l,out ulong[] ids){
  ulong host=l.Owner.Id.Value;
  string round=CurrentRound(l);
  ids=l.Members.Select(f=>f.Id.Value).ToArray();
  return round!=""&&host==SteamClient.SteamId.Value&&ReadyGate.Allows(host,l.MemberCount,ids,
   who=>l.GetMemberData(new Friend((SteamId)who),ReadyGate.Key)==round);
 }
 void StartRun(){
 if(!InMenu()||!starting)return;
 try{
 var lobby=live;
 if(lobby.Id.Value!=id||id==0||lobby.Owner.Id.Value!=SteamClient.SteamId.Value){status="Only the host can start the game.";starting=false;open=InMenu();return;}
 var mode=Campaign();
 if(mode==null){status="Open Play and return to unlock Campaign.";starting=false;open=InMenu();return;}
 if(!Begin(lobby)){open=true;next=0;return;}
 ClosePanel();
 CL_GameManager.gamemode=mode;
 Debug.Log("[KnucklePanel] Host starting campaign");
 UnityEngine.SceneManagement.SceneManager.LoadScene(mode.gamemodeScene);
 }catch(Exception e){Debug.LogException(e);open=InMenu();status="Could not start the campaign.";}
 starting=false;
 }
 bool open;
 string room="",status=""; float wait;
 ulong last,id; string title=""; int count; float next;
 bool pending,friends=true,confirm; bool overlay;
 Friend[] list; int page;
 void Friends(){
 try{
 var lobby=live;
 var inside=lobby.Members.Select(f=>f.Id.Value).ToArray();
 list=SteamFriends.GetFriends().Where(f=>!f.IsMe&&!inside.Contains(f.Id.Value)).OrderByDescending(f=>f.IsOnline).ThenBy(f=>f.Name).ToArray();
 page=0;status=list.Length==0?"No Steam friends available":"";
 }catch(Exception e){Debug.LogException(e);status="Could not load Steam friends";}
 }
 static bool InMenu(){return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Main-Menu";}
 void ClosePanel(){DropPreview();wardrobe=false;open=false;list=null;confirm=false;next=0;}
 void Toggle(){
 if(open||!InMenu()){ClosePanel();return;}
 open=true;next=0;
 }
 void OnDisable(){UnityEngine.SceneManagement.SceneManager.activeSceneChanged-=SwitchScene;ClosePanel();}
 void OnEnable(){UnityEngine.SceneManagement.SceneManager.activeSceneChanged+=SwitchScene;}
 void SwitchScene(UnityEngine.SceneManagement.Scene before,UnityEngine.SceneManagement.Scene after){if(after.name=="Main-Menu"&&before.name=="Game-Main")BeforeMenu();hudReady=false;menuRetry=0;ClosePanel();starting=false;}

 void Update(){
 FinishImport();TickNetwork();MenuUpdate();
 if(!InMenu()){if(open)ClosePanel();return;}
 if(Time.unscaledTime<next)return;
 next=Time.unscaledTime+.55f;
 try{
 if(!SteamClient.IsValid)return;
 Lobby lobby=live;
 ulong key=lobby.Id.Value;
 int size=key==0?0:lobby.MemberCount;
 if(size<1)key=0;
 if(key!=id){
 list=null;canStart=false;myReady=false;id=key; pending=false;confirm=false;status=id==0?"You left the lobby":"";

 }
 if(pending&&Time.unscaledTime>wait){attempt++;pending=false;status="Steam could not join. Check your lobby ID and connection.";}
 if(id==0||!open)return;
 title=lobby.GetData("name");
 count=size;owner=lobby.Owner.Id.Value==SteamClient.SteamId.Value;
 captain=lobby.Owner.Id.Value;var team=lobby.Members.OrderByDescending(x=>x.Id.Value==captain).ToArray();
 crew=team.Select(x=>x.Name).ToArray();
 string round=CurrentRound(lobby);
 ready=team.Select(x=>round!=""&&lobby.GetMemberData(x,ReadyGate.Key)==round).ToArray();
 readyGuests=ready.Skip(1).Count(v=>v);
 myReady=!owner&&team.Where((x,i)=>x.Id.Value==SteamClient.SteamId.Value&&ready[i]).Any();
 canStart=owner&&team.Length==size&&size>0&&team[0].Id.Value==captain&&readyGuests==size-1;
 if(canStart&&status=="Waiting for everyone to ready up")status="";
 overlay=SteamUtils.IsOverlayEnabled;
 if(last!=id){last=id;Debug.Log("[KnucklePanel] Active lobby, members="+count+" overlay="+overlay);}
 }catch(Exception e){canStart=false;status="Could not refresh the Steam lobby";Debug.LogException(e);next+=4;}
 }
 void Send(bool create){
 room=room.Trim();
 if(room.Length==0&&!create){status="Enter a lobby name or ID";return;}
 if(room.Length==0)room="White Knuckle";
 try{pending=true;wait=Time.unscaledTime+15;
 OpenLobby(create,room);
 status=create?"Creating Steam lobby…":"Connecting…";}
 catch(Exception e){pending=false;Debug.LogException(e);status="Command failed. See Player.log";}
 }
 static Color Hex(int v){return new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255);}
 const int paper=0xFAFAFA,dim=0xB6B4AE,hot=0xDC292B,steel=0x101010,black=0x070707;
 GUIStyle type,edit;
 Texture2D plate;bool joinTab;
 bool[] ready=new bool[0];bool myReady;string[] crew=new string[0];ulong captain;
 void OnDestroy(){FreeFonts();DropPreview();if(plate!=null)Destroy(plate);}
 void InitSkin(){
 if(type!=null)return;
 type=new GUIStyle(GUIStyle.none){alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,richText=false};
 edit=new GUIStyle(type){fontSize=21,padding=new RectOffset(14,14,0,0)};
 edit.normal.textColor=edit.focused.textColor=Hex(paper);
 const int W=580,H=335;
 plate=new Texture2D(W,H,TextureFormat.RGBA32,false);
 var noise=new System.Random(3195790);var pix=new Color32[W*H];
 for(int y=0;y<H;y++)for(int x=0;x<W;x++){
  double u=x-W*.5,v=y-H*.5;
  double dx=Math.Max(0,Math.Abs(u)-281),dy=Math.Max(0,Math.Abs(v)-159);
  double corner=dx*dx+dy*dy;
  if(corner>72)continue;
  double radius=Math.Sqrt(u*u+v*v);
  int grain=noise.Next(0,19);
  double streak=Math.Sin((x-y)*.34)+Math.Cos((x-y)*.09)+Math.Sin((x-y)*1.8);
  double fade=Math.Max(0,1-radius/302);
  int shade=(int)(fade*Math.Max(0,grain+streak*3+noise.Next(-6,7)));
  if(Math.Abs(radius-105)<2||Math.Abs(radius-100)<1||Math.Abs(radius-52)<2)shade+=11;
  if(radius<99&&radius>57&&Math.Cos(3*Math.Atan2(v,u))>.3)shade+=10;
  if(noise.Next(92)==0)shade+=noise.Next(8,28);
  if(corner>54)shade=48;
  byte c=(byte)shade;pix[y*W+x]=new Color32(c,c,c,255);
 }
 plate.SetPixels32(pix);plate.Apply(false,true);
 }

 void Fill(float x,float y,float w,float h,int c){
 GUI.color=Hex(c);GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
 }
 void Text(int x,int y,int w,int h,string s,int size,int c=paper,bool bold=false,int align=0){
 if(Event.current.type!=EventType.Repaint||GameText(x,y,w,h,s,size,c,bold,align))return;
 type.fontSize=size;type.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
 type.alignment=align==0?TextAnchor.MiddleLeft:align==1?TextAnchor.MiddleCenter:TextAnchor.MiddleRight;
 type.normal.textColor=Hex(c);
 GUI.Label(new Rect(x,y,w,h),(s??"").Replace('\n',' ').Replace('\r',' '),type);
 }
 void Slashes(int x,int y,int n,int color){
 for(int i=0;i<n;i++)for(int j=0;j<12;j++)Fill(x+12*i+(11-j)/2,y+j,6,1,color);
 }
 bool Btn(int x,int y,int w,int h,string s,int kind=0,bool active=true){
 Rect r=new Rect(x,y,w,h);bool hover=active&&r.Contains(Event.current.mousePosition);
 int line=!active?0x373737:hover?0xEEEEEE:kind==1?0x8B1010:0x484848;
 Fill(x,y,w,h,line);Fill(x+3,y+3,w-6,h-6,hover?0x231011:kind==1?0x100303:0x010101);
 Text(x+4,y,w-8,h,s.ToUpperInvariant(),kind==1?19:14,!active?0x777777:kind==2||hover?0xFF4444:paper,false,1);
 return GUI.Button(r,GUIContent.none,GUIStyle.none)&&active;
 }
 void OnGUI(){
 if(!InMenu()){if(open)ClosePanel();DrawRunHud();DrawRecovery();return;}
 var ev=Event.current;
 if(ev.type==EventType.KeyDown&&(ev.keyCode==KeyCode.F8||ev.keyCode==KeyCode.F9||(open&&ev.keyCode==KeyCode.Escape))){
 if(ev.keyCode==KeyCode.Escape)ClosePanel();else Toggle();
 GUIUtility.keyboardControl=0;GUIUtility.hotControl=0;ev.Use();return;
 }
 if(!open)return;
 var old=GUI.color;var matrix=GUI.matrix;var depth=GUI.depth;
 try{
 GUI.depth=-100;GUI.color=Color.white;InitSkin();
 GUI.color=new Color(0.01f,0.01f,0.02f,.63f);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
 float scale=Mathf.Min((Screen.width-32)/1160f,(Screen.height-36)/670f,Mathf.Max(1f,Screen.height/1080f));
 GUI.matrix=Matrix4x4.TRS(new Vector3(Mathf.Round((Screen.width-1160*scale)/2),Mathf.Round((Screen.height-670*scale)/2),0),Quaternion.identity,new Vector3(scale,scale,1));
 DrawPanel();
 if(!open){GUIUtility.keyboardControl=0;GUIUtility.hotControl=0;}
 }finally{GUI.color=old;GUI.matrix=matrix;GUI.depth=depth;}
 }
 void Check(int x,int y,string caption,bool selected,Action change){
  Fill(x,y,28,28,paper);Fill(x+2,y+2,24,24,black);
  if(selected)for(int j=-9;j<=9;j++){int r=(int)Math.Sqrt(100-j*j);Fill(x+14-r,y+14+j,2*r,1,paper);}
  Text(x+36,y-2,246,32,caption,18);
  if(GUI.Button(new Rect(x,y,282,30),GUIContent.none,GUIStyle.none))change();
 }
 void Tab(int pageId){
  list=null;confirm=false;status="";wardrobe=pageId==1;DropPreview();GUI.FocusControl(null);
  if(wardrobe){Looks.Scan();Preview();}else if(pageId==2)Friends();
 }
 void DrawPanel(){
  GUI.DrawTexture(new Rect(0,0,1160,670),plate);
  Text(45,34,550,70,"MULTIPLAYER",47);
  Text(612,34,502,70,wardrobe?"APPEARANCE":list!=null?"STEAM FRIENDS":id==0?"CONNECTION":"STEAM LOBBY",45,0x555555,false,2);
  Fill(44,110,1072,3,paper);
  bool invited=list!=null&&id!=0;
  if(!wardrobe&&!invited&&id==0)Entry();
  else{
   GUI.BeginGroup(new Rect(88,39,640,509));
   try{if(wardrobe)Closet();else if(invited)ShowFriends();else Room();}finally{GUI.EndGroup();}
   int x=765;
   Text(x,148,326,34,wardrobe?"Model settings":invited?"Invitations":"Session",24);
   if(wardrobe){
    Check(x,202,"Show names",Looks.show,()=>{Looks.show=!Looks.show;PlayerPrefs.SetInt("wk.showNames",Looks.show?1:0);PlayerPrefs.Save();});
    if(Looks.choice.StartsWith("obj"))Check(x,248,"Share mesh",Looks.share,()=>Looks.share=!Looks.share);
    Text(x,316,320,29,"Texture import",21);
    Text(x,354,320,26,"Use a UV-mapped OBJ and PNG",16,dim);
    Text(x,382,320,26,"with matching filenames.",16,dim);
    Text(x,424,320,26,"Climber.obj  +  Climber.png",17);
    Text(x,456,320,26,"Maximum PNG size   2048 x 2048",15,dim);
   }else{
    Text(x,203,320,28,invited?"Friends available":"Lobby visibility",17,dim);
    Text(x,238,320,29,invited?(list?.Length??0).ToString():live.GetData("wk_visibility")=="public"?"Public":"Friends only",21);
    Text(x,307,320,28,"Players ready",17,dim);
    Text(x,342,320,29,readyGuests+" / "+Math.Max(0,count-1)+" guests",21);
    Text(x,412,320,26,"F7    Route and player details",16,dim);
    Text(x,443,320,26,"F8    Minimize lobby",16,dim);
   }
  }
  Text(100,537,1000,34,status!=""?status:wardrobe?"Share mesh sends your model and colors to players in this run.":id==0?"Steam   /   All players need version 6.0.5":"Every guest must ready up before the campaign starts.",16,dim);
  if(Btn(100,586,201,56,"Lobby",!wardrobe&&!invited?1:0))Tab(0);
  if(Btn(313,586,201,56,"Appearance",wardrobe?1:0))Tab(1);
  if(Btn(526,586,201,56,"Friends",invited?1:0,id!=0))Tab(2);
  Fill(880,582,229,64,0x909090);
  if(Btn(884,586,221,56,"Close   F8"))ClosePanel();
 }
 void Entry(){
  if(Btn(350,136,222,46,"Create",!joinTab?1:0,!pending)){joinTab=false;status="";}
  if(Btn(584,136,222,46,"Join",joinTab?1:0,!pending)){joinTab=true;status="";}
  Text(136,198,312,36,joinTab?"Lobby name or ID":"Lobby name",22);
  Fill(136,251,306,42,GUI.GetNameOfFocusedControl()=="room"?paper:0x696969);Fill(138,253,302,38,black);
  GUI.SetNextControlName("room");room=GUI.TextField(new Rect(139,253,300,38),room,64,edit);
  if(room==""&&GUI.GetNameOfFocusedControl()!="room")Text(151,251,270,42,joinTab?"Enter name or ID":"White Knuckle",17,dim);
  if(joinTab&&Btn(136,310,306,43,"Paste ID"))room=ShortLabel(GUIUtility.systemCopyBuffer,64);
  Text(478,198,300,36,joinTab?"Steam":"Who can join",22);
  if(joinTab){
   Text(478,250,302,32,"Use the ID from the host.",17);
   Text(478,290,302,32,"Or accept a Steam invite.",17,dim);
  }else{
   Check(478,254,"Friends only",friends,()=>friends=true);
   Check(478,300,"Public",!friends,()=>friends=false);
  }
  Text(815,198,264,36,"Player",22);
  Check(815,254,"Show names",Looks.show,()=>{Looks.show=!Looks.show;PlayerPrefs.SetInt("wk.showNames",Looks.show?1:0);PlayerPrefs.Save();});
  Text(815,303,262,28,"Model",17,dim);
  Text(815,336,262,29,Looks.Label(Looks.choice),18);
  if(Btn(350,437,456,55,pending?"Connecting…":joinTab?"Join lobby":"Create lobby",1,!pending))Send(!joinTab);
 }
 void Room(){
 Text(28,102,405,36,string.IsNullOrEmpty(title)?"White Knuckle":title,23,paper,true);
 Text(434,105,178,30,owner?"HOST":"GUEST",14,hot,true,2);
 Fill(28,144,584,46,black);
 Text(42,144,36,46,"ID",14,dim,true);Text(81,144,330,46,id.ToString(),18);
 if(Btn(444,149,162,36,"Copy ID")){GUIUtility.systemCopyBuffer=id.ToString();status="ID copied";}
 Text(28,199,425,24,"PLAYERS     /     READY  "+readyGuests+" / "+Math.Max(0,count-1),14,dim,true);Text(480,199,132,24,count+" / 8",15,paper,true,2);
 for(int j=0;j<Math.Min(crew.Length,8);j++){
 int x=28+j%2*298,y=228+j/2*24;
 Fill(x,y+8,6,6,j==0?hot:j<ready.Length&&ready[j]?0x9CCFA6:0x777777);
 Text(x+15,y,220,23,crew[j],16);
 if(j==0)Text(x+230,y,52,23,"HOST",12,hot,true,2);else {bool ok=j<ready.Length&&ready[j];Text(x+226,y,56,23,ok?"READY":"WAIT",12,ok?0x9CCFA6:dim,true,2);}
 }
 if(Btn(28,334,overlay?422:584,43,"Invite via Steam"))Friends();
 if(overlay&&Btn(462,334,150,43,"Overlay")){
 try{SteamFriends.OpenGameInviteOverlay((SteamId)id);status="Choose friends in the Steam overlay";}
 catch(Exception e){Debug.LogException(e);status="Overlay unavailable. Share the lobby ID instead.";}
 }
 if(!owner){
 if(Btn(28,391,584,54,syncText!=""?syncText:myReady?"Cancel ready":"Ready up",1,syncText=="")){
 try{var lobby=live;if(lobby.Id.Value==id){lobby.SetMemberData(ReadyGate.Key,myReady?"-":CurrentRound(lobby));myReady=!myReady;next=0;status=myReady?"Waiting for the host to start":"";}}
 catch(Exception e){Debug.LogWarning(e.Message);}
 }
 }else if(Btn(28,391,latest==""?584:280,54,starting?"STARTING…":canStart?"START GAME":"WAITING  "+readyGuests+" / "+Math.Max(0,count-1),1,!starting&&canStart)){
resuming=false;starting=true;ClosePanel();Invoke("StartRun",0f);
 }
 if(owner&&latest!=""&&Btn(320,391,292,54,"CONTINUE",1,!starting&&canStart)){resuming=true;starting=true;Invoke("StartRun",0f);}
 if(Btn(28,455,286,36,confirm?"Cancel":"Minimize   F8")){if(confirm)confirm=false;else ClosePanel();}
 if(Btn(326,455,286,36,confirm?"Confirm leave":"Leave lobby",2)){
 if(confirm){ExitLobby();confirm=false;}else confirm=true;
 }
 }
 void ShowFriends(){
 if(Btn(28,111,135,39,"‹  Back")){list=null;status="";return;}
 if(Btn(173,111,154,39,"Refresh")){Friends();return;}
 if(Btn(430,111,44,39,"‹",0,page>0))page--;
 Text(475,111,92,39,(page+1)+" / "+Math.Max(1,(list.Length+3)/4),15,dim,true,1);
 if(Btn(568,111,44,39,"›",0,(page+1)*4<list.Length))page++;
 if(list.Length==0)Text(28,255,584,50,"No Steam friends available",19,dim,false,1);
 for(int j=0;j<4&&page*4+j<list.Length;j++){
 var f=list[page*4+j];int y=168+j*80;
 Fill(28,y,584,70,black);Fill(43,y+30,8,8,f.IsOnline?0x9CCFA6:0x727275);
 Text(66,y+6,335,32,f.Name,18,paper,true);
 Text(66,y+36,335,24,f.IsOnline?"Online":"Offline",14,dim);
 if(Btn(417,y+14,180,42,"Invite")){
 try{
 var lobby=live;
 status=lobby.Id.Value==id&&lobby.InviteFriend(f.Id)?"Invite requested for "+f.Name:"Steam declined the invitation.";
 }catch(Exception e){Debug.LogException(e);status="Could not send invitation";}
 }
 }
 }
}
