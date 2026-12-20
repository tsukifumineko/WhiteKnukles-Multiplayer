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
 string hudLobby="",hudPeople="",hudMap="",hudLocation="",hudState="",lastReport="",hudRun="";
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
  if(geometry!="--"||now<sampleAt||CL_GameManager.IsLoading())return geometry;
  // Sample large, stationary colliders once after entering a room. Ignore order.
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
  geometry=hashes.Count==0?"N/A":code.ToString("X8");
  Debug.Log("[KnucklePanel] Route "+mapCode+" room "+room.name+" geometry "+geometry);
  return geometry;
 }
 void HudTick(float now){
  if(Input.GetKeyDown(KeyCode.F7))hudMode=(hudMode+1)%3;
  if(now<hudNext&&hudRun==epoch)return;
  hudNext=now+.65f;
  if(hudRun!=epoch){hudRun=epoch;lastReport="";hudReady=false;}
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
   string geo=SceneCode(scene,now);
   string report=epoch+"|"+code+"|"+area+"|"+slot+"|"+ShortLabel(label,55)+"|"+seed+"|"+geo;
   if(lastReport!=report||now>=hudRetry){
    live.SetMemberData(ReportKey,report);lastReport=report;hudRetry=now+12;
   }
   int count=live.MemberCount,confirmed=0;bool bad=false,walls=false;
   hudRows.Clear();
   foreach(var member in live.Members){
    string msg=member.Id.Value==SteamClient.SteamId.Value?report:live.GetMemberData(member,ReportKey);
    var parts=(msg??"").Split('|');
    bool valid=parts.Length==7&&parts[0]==epoch&&parts[1]!="--------"&&parts[3]!="--"&&parts[5]!="--";
    bool mismatch=valid&&(parts[1]!=code||(parts[2]==area&&parts[3]==slot&&(parts[4]!=ShortLabel(label,55)||parts[5]!=seed)));
    if(valid&&parts[2]==area&&parts[3]==slot&&geo.Length==8&&parts[6].Length==8&&parts[6]!=geo)walls=true;
    if(mismatch)bad=true;else if(valid)confirmed++;
    string summary=valid?("#"+parts[3]+"   "+ShortLabel(parts[4],38)+"    /    "+ShortLabel(parts[1],8)+"   "+ShortLabel(parts[6],8)):"Waiting for map";
    hudRows.Add((member.Id.Value==leaderId?"HOST   ":"")+ShortLabel(member.Name,20)+"     "+summary);
   }
   hudLobby=ShortLabel(live.GetData("name"),30);if(hudLobby=="")hudLobby="White Knuckle";
   hudPeople="PLAYERS  "+count+" / 8";
   hudMap="SEED  "+runSeed+"    /    ROUTE  "+code+"    /    "+mapLength+" ROOMS    /    GEO  "+geo;
   hudLocation="ROOM  "+slot+(total>0?" / "+total:"")+"     "+ShortLabel(label,42)+(area==""?"":"    ·    "+area);
   hudState=Master&&!routeReady?"SENDING MAP":bad?"MISMATCH":walls?"CHECK GEO":count==1?"SOLO":confirmed==count?"MATCH  "+confirmed+"/"+count:"WAIT  "+confirmed+"/"+count;
   hudTint=bad||walls?0xFF5454:hudState.StartsWith("MATCH")?0x91E6AE:0xF5C370;
   if(!hudReady){
    var fonts=Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
    bodyFont=fonts.FirstOrDefault(x=>x!=null&&x.name.StartsWith("Ticketing"));
    headingFont=fonts.FirstOrDefault(x=>x!=null&&x.name.StartsWith("Oswald"))??bodyFont;
   }
   hudReady=true;
  }catch(Exception e){hudNext=now+4;Debug.LogWarning("[KnucklePanel] HUD "+e.Message);}
 }
 void DrawRunHud(){
  if(!active||!WorldReady()||!hudReady||hudRun!=epoch||hudMode==2||Event.current.type!=EventType.Repaint)return;
  int height=84+(hudMode==1?hudRows.Count*21:0);
  float scale=Mathf.Min(Screen.width/680f,Mathf.Clamp(Screen.height/1080f,.8f,1.5f));
  var old=GUI.matrix;var tint=GUI.color;int depth=GUI.depth;
  try{
   GUI.depth=-80;
   if(type==null)InitSkin();
   GUI.matrix=Matrix4x4.TRS(new Vector3(Mathf.Round((Screen.width-620*scale)/2),9,0),Quaternion.identity,new Vector3(scale,scale,1));
   GUI.color=new Color(.025f,.025f,.03f,.91f);
   GUI.DrawTexture(new Rect(0,0,620,height),Texture2D.whiteTexture);GUI.color=Color.white;
   Fill(0,0,4,height,hot);Fill(14,32,592,1,0x53504E);
   Text(16,3,278,27,hudLobby,18,paper,true);
   Text(298,4,126,25,hudPeople,14,dim,false,1);
   Text(432,4,131,25,hudState,16,hudTint,true,2);
   Text(572,4,34,25,"F7",13,dim,false,2);
   Text(16,34,590,24,hudLocation,15,paper);
   Text(16,57,590,22,hudMap,14,dim);
   if(hudMode==1)for(int i=0;i<hudRows.Count;i++)Text(16,81+i*21,590,21,hudRows[i],13,paper);
  }finally{GUI.matrix=old;GUI.color=tint;GUI.depth=depth;}
 }
}
