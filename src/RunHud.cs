using System;
using System.Linq;
using System.Collections.Generic;
using Steamworks;
using TMPro;
using UnityEngine;

public partial class KnucklePanel {
 const string ReportKey="wk_location602";
 float hudNext,hudRetry;
 int hudMode,hudTint;
 bool hudReady;
 string hudLobby="",hudPeople="",hudLocation="",hudState="",lastReport="",hudRun="";
 readonly List<string> hudRows=new List<string>();
 static string ShortLabel(string name,int max){
  string value=(name??"").Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Replace('|',' ').Trim();
  return value.Length>max?value.Substring(0,max-1)+"…":value;
 }
 M_Level sampledRoom;
 string geometry="--";
 float sampleAt;
 string SceneCode(M_Level room,float now){
  if(room==null)return "--";
  if(sampledRoom!=room){sampledRoom=room;sampleAt=now+1;geometry="--";}
  if(now<sampleAt||CL_GameManager.IsLoading())return geometry;
  // Sample large, stationary colliders periodically after entering a room. Ignore order.
  sampleAt=now+6;
  var hashes=new List<int>();
  foreach(var c in room.GetComponentsInChildren<Collider>(false)){
   if(!c.enabled||c.isTrigger||c.attachedRigidbody!=null)continue;
   var b=c.bounds;if(b.size.sqrMagnitude<1)continue;
   var p=room.transform.InverseTransformPoint(b.center);
   unchecked{
    int hash=17;
    void Add(float x){hash=hash*31+Mathf.RoundToInt(x*20);}
    Add(p.x);Add(p.y);Add(p.z);Add(b.size.x);Add(b.size.y);Add(b.size.z);
    hashes.Add(hash);
   }
  }
  hashes.Sort();uint code=17;
  foreach(int value in hashes)code=unchecked(code*16777619^(uint)value);
  var oldGeometry=geometry;
  geometry=hashes.Count==0?"N/A":code.ToString("X8");
  if(geometry!=oldGeometry)Debug.Log("[KnucklePanel] Route "+mapCode+" room "+room.name+" geometry "+geometry);
  return geometry;
 }
 internal static KnucklePanel HudOwner;
 string hudSlot="",hudArea="",hudSeed="",hudRoute="",hudRooms="",hudGeo="";
 void HudTick(float now){
  HudOwner=this;
  if(Input.GetKeyDown(KeyCode.F7))hudMode=(hudMode+1)%3;
  if(now<hudNext&&hudRun==epoch)return;
  hudNext=now+.65f;
  if(hudRun!=epoch){received=false;sampledRoom=null;hudRun=epoch;lastReport="";hudReady=false;}
  try{
   var loader=WorldLoader.instance;
   var branch=loader.GetCurrentBranch();
   var room=branch?.currentLevel;
   var scene=room?.GetLevel();
   string label=scene==null?"Loading":scene.name.Replace("(Clone)","");
   string area=ShortLabel(branch?.id,22);
   int pos=room==null?-1:branch.levelTracker?.IndexOf(room)??-1;
   int total=branch?.levelTracker?.Count??0;
   string slot=pos<0?"--":(pos+1).ToString("00");
   string code=mapCode.Length==0?"--------":mapCode;
   string seed=scene==null?"--":scene.GetLevelSeed().ToString();
   LayoutTick(scene,now);
   string geo=received?SceneCode(scene,now):"--";
   string report=epoch+"|"+code+"|"+area+"|"+slot+"|"+ShortLabel(label,55)+"|"+seed+"|"+geo;
   if(lastReport!=report||now>=hudRetry){
    live.SetMemberData(ReportKey,report);lastReport=report;hudRetry=now+12;
   }
   int count=live.MemberCount,confirmed=0,same=0;bool bad=false,walls=false;
   hudRows.Clear();
   foreach(var member in live.Members){
    string msg=member.Id.Value==SteamClient.SteamId.Value?report:live.GetMemberData(member,ReportKey);
    var parts=(msg??"").Split('|');
    bool valid=parts.Length==7&&parts[0]==epoch&&parts[1]!="--------"&&parts[3]!="--"&&parts[5]!="--";
    bool mismatch=valid&&(parts[1]!=code||(parts[2]==area&&parts[3]==slot&&(parts[4]!=ShortLabel(label,55)||parts[5]!=seed)));
    if(valid&&parts[2]==area&&parts[3]==slot&&geo.Length==8&&parts[6].Length==8&&parts[6]!=geo)walls=true;
    if(RunChecks.SameGeometry(valid&&!mismatch,area,slot,geo,parts[2],parts[3],parts[6]))same++;
    if(mismatch)bad=true;else if(valid)confirmed++;
    string summary=valid?("#"+parts[3]+"   "+ShortLabel(parts[4],38)+"    /    "+ShortLabel(parts[1],8)+"   "+ShortLabel(parts[6],8)):"Waiting for map";
    hudRows.Add((member.Id.Value==leaderId?"HOST   ":"")+ShortLabel(member.Name,20)+"     "+summary);
   }
   hudLobby=ShortLabel(live.GetData("name"),30);if(hudLobby=="")hudLobby="White Knuckle";
   hudPeople="PLAYERS  "+count+" / 8";
   hudSlot="ROOM  "+slot+(total>0?" / "+total:"");
   hudLocation=ShortLabel(label,42);hudArea=area;
   hudSeed=runSeed.ToString();hudRoute=code;hudRooms=mapLength.ToString();hudGeo=geo;
   hudState=Master&&!routeReady?"SENDING MAP":bad?"MISMATCH":walls?"CHECK GEO":count==1?"SOLO":same==count?"GEO MATCH":confirmed==count?"WAIT GEO":"WAIT  "+confirmed+"/"+count;
   hudTint=bad||walls?0xFF5454:hudState=="GEO MATCH"?0x91E6AE:0xF5C370;
   if(!hudReady||bodyFont==null){
    var fonts=Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
    gameFonts=fonts;
    bodyFont=fonts.FirstOrDefault(x=>x!=null&&x.name.StartsWith("Ticketing",StringComparison.OrdinalIgnoreCase))??bodyFont;
    headingFont=fonts.FirstOrDefault(x=>x!=null&&x.name.StartsWith("Oswald"))??headingFont??bodyFont;
    if(bodyFont==null)bodyFont=headingFont;
   }
   hudReady=true;
  }catch(Exception e){hudNext=now+4;Debug.LogWarning("[KnucklePanel] HUD "+e.Message);}
 }
 void HudPlate(int x,int y,int w,int h,int edge){
  Fill(x,y,w,h,edge);
  float span=Mathf.Min(1f,580f*h/(335f*w));
  GUI.DrawTextureWithTexCoords(new Rect(x+2,y+2,w-4,h-4),plate,new Rect(0,.5f-span/2,1,span));
 }
 internal TMP_FontAsset NameFace(string nick){
  bool Has(TMP_FontAsset font){
   if(font==null||font.characterLookupTable==null)return false;
   foreach(char c in nick)if(!font.characterLookupTable.ContainsKey(c))return false;
   return true;
  }
  if(Has(bodyFont))return bodyFont;
  if(Has(headingFont))return headingFont;
  foreach(var font in gameFonts)if(Has(font))return font;
  return bodyFont??headingFont;
 }
 void DrawRunHud(){
  if(!active||!WorldReady()||!hudReady||hudRun!=epoch||hudMode==2||Event.current.type!=EventType.Repaint)return;
  int height=106+(hudMode==1?6+hudRows.Count*23:0);
  float scale=Mathf.Min(Screen.width/704f,Mathf.Clamp(Screen.height/1080f,.8f,1.5f));
  var old=GUI.matrix;var tint=GUI.color;int depth=GUI.depth;
  try{
   GUI.depth=-80;
   if(type==null)InitSkin();
   GUI.matrix=Matrix4x4.TRS(new Vector3(Mathf.Round((Screen.width-660*scale)/2),Mathf.Max(12,Screen.height-Screen.safeArea.yMax+10),0),Quaternion.identity,new Vector3(scale,scale,1));
   HudPlate(0,0,660,height,0x383838);
   Text(16,4,283,31,hudLobby,22);
   Text(308,5,148,30,hudPeople,15,dim,false,1);
   HudPlate(464,7,132,25,hudTint==0xFF5454?hot:0x791313);
   Text(470,7,120,25,hudState,15,hudTint==0xF5C370?paper:hudTint,false,1);
   HudPlate(604,7,40,25,0x535353);
   Text(604,7,40,25,"F7",14,paper,false,1);
   Fill(16,37,628,2,paper);
   HudPlate(16,45,138,26,0x901616);
   Text(21,45,128,26,hudSlot,15,paper,false,1);
   Text(168,44,318,27,hudLocation,17);
   Text(490,44,154,27,hudArea,15,dim,false,2);
   Fill(16,77,628,1,0x444444);
   void Field(int x,int offset,int width,string key,string value){
    Text(x,79,offset,23,key,14,dim);
    Text(x+offset,79,width,23,value,14);
   }
   Field(16,44,108,"SEED",hudSeed);
   Field(192,54,93,"ROUTE",hudRoute);
   Field(363,54,62,"ROOMS",hudRooms);
   Field(514,36,94,"GEO",hudGeo);
   if(hudMode==1){
    Fill(16,105,628,1,0x901616);
    for(int i=0;i<hudRows.Count;i++)Text(16,108+i*23,628,23,hudRows[i],14,paper);
   }
  }finally{GUI.matrix=old;GUI.color=tint;GUI.depth=depth;}
 }
}
