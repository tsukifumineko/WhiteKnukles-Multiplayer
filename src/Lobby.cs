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
 const string SyncKey="wk_campaign_v2";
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
 public static bool HostOwnsRoom()=>SteamClient.IsValid&&Master;
 public static bool CanReceive(){return (InMenu()||soloConfirmed)&&Time.realtimeSinceStartup>=loadingUntil;}
 public static bool LoadCampaign(string name,int? seed,bool iron,bool hard){
 if(name!="GM_Campaign"||!seed.HasValue||seed.Value==0||(!InMenu()&&!soloConfirmed))return false;
 if(!CanReceive())return true;
 var mode=Campaign();
 if(mode==null)return false;
 if(!Join(seed.Value))return true;
 soloConfirmed=soloOffer=false;Time.timeScale=1;
 UseSeed(seed.Value);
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
 var cfg=SettingsManager.settings;
 string v=leader+":"+roomId+":"+WorldLoader.instance.seed+":"+(cfg.g_iron?"1":"0")+":"+(cfg.g_hard?"1":"0");
 if(v!=published&&lobby.SetData(SyncKey,v)){
 published=v;Debug.Log("[KnucklePanel] Campaign ready in Steam, seed="+WorldLoader.instance.seed);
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
 if(string.IsNullOrEmpty(lobby.GetData("wk_run4"))){syncText="Host needs Coop 4";return false;}
 syncText="Loading campaign…";
 if(LoadCampaign("GM_Campaign",seed,iron,hard))return true;
 syncText="Campaign not found. Check your game version.";
 }catch(Exception e){syncText="Sync failed. Retrying in 3 seconds.";syncNext=now+3;Debug.LogException(e);}
 return false;
 }
 static M_Gamemode Campaign(){
 return Resources.FindObjectsOfTypeAll<M_Gamemode>().FirstOrDefault(x=>x!=null&&x.name=="GM_Campaign"&&x.gamemodeScene=="Game-Main");
 }
 public static string ItemValue(Item item,string key,bool flag){return item.GetFirstDataStringByType(key,flag).ToString();}
 public static Transform ParentRoot(){return WorldLoader.GetCurrentLevelParentRoot();}
 public static void GameFlag(string key,bool a,string value,bool b,bool c){CL_GameManager.SetGameFlag(key,a,value,b,c);}
 public static bool WorldReady(){
 return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Game-Main"&&WorldLoader.instance!=null&&WorldLoader.instance.seed!=0;
 }
 public static void UseSeed(int seed){typeof(WorldLoader).GetField("presetSeed",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).SetValue(null,seed);}
 public static void ApplyMode(CL_GameManager gm,M_Gamemode mode){
 if(gm!=null&&CL_GameManager.gamemode!=null)gm.SetGamemode(mode);
 else CL_GameManager.gamemode=mode;
 }
 void StartRun(){
 if(!InMenu()||!starting)return;
 try{
 var lobby=(Lobby)current.GetValue(network.GetValue(core));
 if(lobby.Id.Value!=id||id==0||lobby.Owner.Id.Value!=SteamClient.SteamId.Value){status="Only the host can start the game.";starting=false;open=InMenu();return;}
 var mode=Campaign();
 if(mode==null){status="Open Play and return to unlock Campaign.";starting=false;open=InMenu();return;}
 if(!Begin(lobby))return;
 ClosePanel();
 CL_GameManager.gamemode=mode;
 Debug.Log("[KnucklePanel] Host starting campaign");
 UnityEngine.SceneManagement.SceneManager.LoadScene(mode.gamemodeScene);
 }catch(Exception e){Debug.LogException(e);open=InMenu();status="Could not start the campaign.";}
 starting=false;
 }
 bool open;
 string room="",status=""; float wait;
 object core; MethodInfo host,join;
 public static void Bind(GameObject obj){
 Install();
 var b=obj.GetComponent<Button>();
 var caption=obj.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
 if(caption!=null){float size=caption.fontSize;caption.fontSizeMin=size*.68f;caption.fontSizeMax=size;caption.enableAutoSizing=true;caption.textWrappingMode=TMPro.TextWrappingModes.NoWrap;}
 var p=obj.AddComponent<KnucklePanel>();
 var t=Type.GetType("WKMPMod.Core.MPCore, WKMultiPlayerMod",true);
 p.core=UnityEngine.Object.FindFirstObjectByType(t);
 var flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 p.host=t.GetMethod("Host",flags,null,new[]{typeof(string[])},null);
 p.join=t.GetMethod("Join",flags,null,new[]{typeof(string[])},null);
 p.leave=t.GetMethod("Leave",flags); p.network=t.GetField("_MPsteamworks",flags); p.current=p.network.FieldType.GetField("_currentLobby",flags); if(p.current==null||p.leave==null)throw new Exception("Lobby bindings missing");
 if(p.core==null||p.host==null||p.join==null)throw new Exception("MPCore not found");
 b.onClick=new Button.ButtonClickedEvent();
 b.onClick.AddListener(p.Toggle);
 b.onClick.Invoke();
 if(!p.open)throw new Exception("Listener failed");
 p.open=false;Debug.Log("[KnucklePanel] Campaign available: "+(Campaign()!=null));
 Debug.Log("[KnucklePanel] Multiplayer click tested; Host and Join ready");
 }
 MethodInfo leave; FieldInfo network,current;
 ulong last,id; string title=""; int count; float next;
 bool pending,friends=true,confirm; bool overlay;
 Friend[] list; int page;
 void Friends(){
 try{
 var lobby=(Lobby)current.GetValue(network.GetValue(core));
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
 void SwitchScene(UnityEngine.SceneManagement.Scene before,UnityEngine.SceneManagement.Scene after){ClosePanel();starting=false;}

 void Update(){
 if(!InMenu()){if(open)ClosePanel();return;}
 if(Time.unscaledTime<next)return;
 next=Time.unscaledTime+.55f;
 try{
 var net=network.GetValue(core);
 if(net==null||!SteamClient.IsValid)return;
 Lobby lobby=(Lobby)current.GetValue(net);
 ulong key=lobby.Id.Value;
 int size=key==0?0:lobby.MemberCount;
 if(size<1)key=0;
 if(key!=id){
 list=null;myReady=false;id=key; pending=false;confirm=false;status=id==0?"You left the lobby":"";

 }
 if(pending&&Time.unscaledTime>wait){pending=false;status="Steam could not join. Check your lobby ID and connection.";}
 if(id==0||!open)return;
 title=lobby.GetData("name");
 count=size;owner=lobby.Owner.Id.Value==SteamClient.SteamId.Value;
 captain=lobby.Owner.Id.Value;var team=lobby.Members.OrderByDescending(x=>x.Id.Value==captain).ToArray();
 crew=team.Select(x=>x.Name).ToArray();
 ready=team.Select(x=>lobby.GetMemberData(x,"wk_ready3")=="1").ToArray();
 overlay=SteamUtils.IsOverlayEnabled;
 if(last!=id){last=id;Debug.Log("[KnucklePanel] Active lobby, members="+count+" overlay="+overlay);}
 }catch(Exception e){status="Could not refresh the Steam lobby";Debug.LogException(e);next+=4;}
 }
 void Send(bool create){
 room=room.Trim();
 if(room.Length==0&&!create){status="Enter a lobby name or ID";return;}
 if(room.Length==0)room="White Knuckle";
 try{pending=true;wait=Time.unscaledTime+15;
 (create?host:join).Invoke(core,new object[]{create?new[]{room,friends?"friends":"public","8"}:new[]{room}});
 status=create?"Creating Steam lobby…":"Connecting…";}
 catch(Exception e){pending=false;Debug.LogException(e);status="Command failed. See Player.log";}
 }
 static Color Hex(int v){return new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255);}
 const int paper=0xFAFAFA,dim=0xB6B4AE,hot=0xDC292B,steel=0x101010,black=0x070707;
 GUIStyle type,edit;
 Texture2D plate,cover;
 bool[] ready=new bool[0];bool myReady;string[] crew=new string[0];ulong captain;
 void OnDestroy(){DropPreview();if(cover!=null)Destroy(cover);if(plate!=null)Destroy(plate);}
 void InitSkin(){
 if(type!=null)return;
 type=new GUIStyle(GUIStyle.none){alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,richText=false};
 edit=new GUIStyle(type){fontSize=21,padding=new RectOffset(14,14,0,0)};
 edit.normal.textColor=edit.focused.textColor=Hex(paper);
 plate=new Texture2D(640,556,TextureFormat.RGB24,false);
 var noise=new System.Random(3195790);var pix=new Color32[640*556];
 for(int y=0;y<556;y++)for(int x=0;x<640;x++){
 double edge=Math.Min(Math.Min(x,639-x),Math.Min(y,555-y));
 int v=edge<2?67:(int)((.45+.55*Math.Sin(Math.PI*y/556))*noise.Next(4,33));
 if((x+2*y)%157<2||x%128==0||y%96==0)v/=3;
 if(noise.Next(60)==0)v+=noise.Next(5,28);
 pix[y*640+x]=new Color32((byte)v,(byte)v,(byte)v,255);
 }
 cover=new Texture2D(304,556,TextureFormat.RGB24,false);
 var art=new Color32[304*556];
 for(int y=0;y<556;y++)for(int x=0;x<304;x++){
 // Perspective view up an industrial shaft
 double u=x-164,v=y-322,d=Math.Max(Math.Abs(u),Math.Abs(v)*.82)+1;
 double a=Math.Abs(u)>Math.Abs(v)*.82?v*.82/d:u/d;
 double ring=Math.Log(d)*4.2;ring-=Math.Floor(ring);
 double lit=Math.Min(1,Math.Max(0,(y-95)/142.0))*Math.Min(1,(556-y)/76.0);
 double light=155*Math.Exp(-d/110)+14;
 if(ring<.16||Math.Abs(a)>.92||Math.Abs(a-.55)<.048||Math.Abs(a+.55)<.048)light*=.14;
 if(ring>.94&&Math.Abs(a)<.9)light*=2;
 if(d<15)light=240;
 if(Math.Abs(u+52+Math.Sin(y*.009)*40)<2||Math.Abs(u-88+y*.115)<2)light=1;
 int r=(int)Math.Min(255,lit*light*noise.Next(40,140)/100);
 int b=(int)(r*(d<15?.83:.14))+noise.Next(0,9);
 art[y*304+x]=x<2||x>301||y<2||y>553?new Color32(74,74,74,255):new Color32((byte)Math.Max(r,b),(byte)b,(byte)b,255);
 }
 cover.SetPixels32(art);cover.Apply(false,true);
 plate.SetPixels32(pix);plate.Apply(false,true);
 }

 void Fill(float x,float y,float w,float h,int c){
 GUI.color=Hex(c);GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
 }
 void Text(int x,int y,int w,int h,string s,int size,int c=paper,bool bold=false,int align=0){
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
 int line=!active?0x373737:hover?0xEEEEEE:kind==1?0xAF1B1B:0x606060;
 Fill(x,y,w,h,line);Fill(x+2,y+2,w-4,h-4,hover?0x231011:black);
 if(kind==1||hover)for(int dx=4;dx<w-6;dx+=6)Fill(x+dx,y+h-4,3,1,line);
 Text(x+4,y,w-8,h,s.ToUpperInvariant(),kind==1?19:14,!active?0x777777:kind==2||hover?0xFF4444:paper,true,1);
 return GUI.Button(r,GUIContent.none,GUIStyle.none)&&active;
 }
 void OnGUI(){
 if(!InMenu()){if(open)ClosePanel();return;}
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
 float scale=Mathf.Min(Screen.width/988f,Screen.height/590f,Mathf.Max(1f,Screen.height/1080f));
 GUIUtility.ScaleAroundPivot(new Vector2(scale,scale),new Vector2(Screen.width*0.5f,Screen.height*0.5f));
 GUI.BeginGroup(new Rect(Mathf.Round((Screen.width-948)*0.5f),Mathf.Round((Screen.height-556)*0.5f),948,556));
 try{
 GUI.DrawTexture(new Rect(0,0,304,556),cover);
 Text(22,15,265,26,"WHITE KNUCKLE",18,paper,true);
 Text(22,42,265,22,"CO-OP    /    04",14,0xDE3939,true);
 Text(22,437,265,40,"CAMPAIGN",30,paper,true);
 Fill(22,488,260,2,0xAC1B1D);
 Text(22,500,265,34,id==0?"STEAM":count+" / 8     IN LOBBY",17,dim,true);
 GUI.BeginGroup(new Rect(308,0,640,556));
 try{Draw(0);}finally{GUI.EndGroup();}
 }finally{GUI.EndGroup();}
 if(!open){GUIUtility.keyboardControl=0;GUIUtility.hotControl=0;}
 }finally{GUI.color=old;GUI.matrix=matrix;GUI.depth=depth;}
 }
 void Draw(int n){
 GUI.color=Color.white;
 GUI.DrawTexture(new Rect(0,0,640,556),plate);
 Fill(28,89,584,2,paper);
 Text(28,16,360,22,"MULTIPLAYER",13,dim,true);
 Text(26,37,358,46,wardrobe?"APPEARANCE":list!=null?"STEAM FRIENDS":id==0?"MULTIPLAYER":"STEAM LOBBY",30,paper,true);
 if(Btn(518,27,42,38,"F8")||Btn(570,27,42,38,"×")){ClosePanel();return;}
 if(Btn(382,27,125,38,wardrobe?"‹ Back":"Appearance")){wardrobe=!wardrobe;status="";list=null;confirm=false;if(wardrobe){Looks.Scan();Preview();}else DropPreview();}
 if(wardrobe)Closet();
 else if(id!=0&&list!=null)ShowFriends();
 else if(id==0)Entry();
 else Room();
 Fill(0,504,640,52,black);Fill(28,526,7,7,status==""?0x9CCFA6:hot);
 Text(45,505,570,48,status!=""?status:wardrobe?"Install the same OBJ on each PC. Hands use your in-game selection.":id==0?"Steam   /   Enter the lobby name or ID to join":list!=null?"Steam   /   Choose a friend to invite":"Esc   /   Close       F8   /   Minimize",15,dim);
 }
 void Entry(){
 Text(28,116,584,28,"LOBBY NAME OR ID",14,dim,true);
 Fill(28,149,584,56,black);Fill(28,203,584,2,GUI.GetNameOfFocusedControl()=="room"?hot:0x55555B);
 GUI.SetNextControlName("room");room=GUI.TextField(new Rect(28,149,584,54),room,64,edit);
 if(room==""&&GUI.GetNameOfFocusedControl()!="room")Text(42,149,540,54,"White Knuckle",20,0x88888D);
 Text(28,233,584,26,"WHO CAN JOIN",14,dim,true);
 if(Btn(28,268,286,48,"Friends only",0,!pending))friends=true;
 if(Btn(326,268,286,48,"Public",0,!pending))friends=false;
 Fill(friends?28:326,313,286,3,hot);
 Text(28,324,580,32,"Privacy applies when you create a lobby.",15,dim);
 if(Btn(28,372,584,54,"CREATE LOBBY",1,!pending))Send(true);
 if(Btn(28,438,584,44,"Join lobby",0,!pending))Send(false);
 }
 void Room(){
 Text(28,102,405,36,string.IsNullOrEmpty(title)?"White Knuckle":title,23,paper,true);
 Text(434,105,178,30,owner?"HOST":"GUEST",14,hot,true,2);
 Fill(28,144,584,46,black);
 Text(42,144,36,46,"ID",14,dim,true);Text(81,144,330,46,id.ToString(),18);
 if(Btn(444,149,162,36,"Copy ID")){GUIUtility.systemCopyBuffer=id.ToString();status="ID copied";}
 Text(28,199,425,24,"PLAYERS",14,dim,true);Text(480,199,132,24,count+" / 8",15,paper,true,2);
 for(int j=0;j<Math.Min(crew.Length,8);j++){
 int x=28+j%2*298,y=228+j/2*24;
 Fill(x,y+8,6,6,j==0?hot:0x9CCFA6);
 Text(x+15,y,220,23,crew[j],16);
 if(j==0)Text(x+230,y,52,23,"HOST",12,hot,true,2);else if(j<ready.Length&&ready[j])Text(x+226,y,56,23,"READY",12,0x9CCFA6,true,2);
 }
 if(Btn(28,334,overlay?422:584,43,"Invite via Steam"))Friends();
 if(overlay&&Btn(462,334,150,43,"Overlay")){
 try{SteamFriends.OpenGameInviteOverlay((SteamId)id);status="Choose friends in the Steam overlay";}
 catch(Exception e){Debug.LogException(e);status="Overlay unavailable. Share the lobby ID instead.";}
 }
 if(!owner){
 if(Btn(28,391,584,54,syncText!=""?syncText:myReady?"Cancel ready":"Ready up",1,syncText=="")){
 try{var lobby=(Lobby)current.GetValue(network.GetValue(core));if(lobby.Id.Value==id){lobby.SetMemberData("wk_ready3",myReady?"0":"1");myReady=!myReady;status=myReady?"Waiting for the host to start":"";}}
 catch(Exception e){Debug.LogWarning(e.Message);}
 }
 }else if(Btn(28,391,latest==""?584:280,54,starting?"STARTING…":"START GAME",1,!starting)){
resuming=false;starting=true;ClosePanel();Invoke("StartRun",0f);
 }
 if(owner&&latest!=""&&Btn(320,391,292,54,"CONTINUE",1,!starting)){resuming=true;starting=true;Invoke("StartRun",0f);}
 if(Btn(28,455,286,36,confirm?"Cancel":"Minimize   F8")){if(confirm)confirm=false;else ClosePanel();}
 if(Btn(326,455,286,36,confirm?"Confirm leave":"Leave lobby",2)){
 if(confirm){leave.Invoke(core,new object[]{new string[0]});confirm=false;}else confirm=true;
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
 var lobby=(Lobby)current.GetValue(network.GetValue(core));
 status=lobby.Id.Value==id&&lobby.InviteFriend(f.Id)?"Invite requested for "+f.Name:"Steam declined the invitation.";
 }catch(Exception e){Debug.LogException(e);status="Could not send invitation";}
 }
 }
 }
}
