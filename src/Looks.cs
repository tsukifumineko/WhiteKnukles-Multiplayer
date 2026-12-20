using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Steamworks;
using Lobby=Steamworks.Data.Lobby;
using Object=UnityEngine.Object;
using Path=System.IO.Path;

public partial class KnucklePanel{
 public static void Dress(GameObject root,ulong id,string nick,Component body,Component left,Component right,Component tag){
  try{
   if(root==null||root.GetComponent<ClimberView>()!=null)return;
   root.AddComponent<ClimberView>().Init(id,nick,body,left,right,tag);
  }catch(Exception e){Debug.LogException(e);}
 }
 System.Threading.Tasks.Task<byte[]> baking;
 string modelPath;
 void FinishImport(){
  if(baking==null||!baking.IsCompleted)return;
  var task=baking;baking=null;
  try{
   var data=task.GetAwaiter().GetResult();
   Looks.SaveModel(modelPath,data);
   modelPage=Looks.files.Keys.ToList().IndexOf(Looks.choice)/4;
   if(wardrobe)Preview();
   status="Ready   /   "+(data.Length/27)+" triangles";
  }catch(Exception e){status=e is FormatException?"Invalid geometry or too many faces":"Cannot import. Check access and the 128 MB limit.";Debug.LogWarning("[Climber] Import: "+e.Message);}
 }
 bool wardrobe;string source="";int modelPage;
 GameObject dummy; Camera booth; RenderTexture portrait;
 void DropPreview(){
  if(booth!=null){booth.targetTexture=null;Destroy(booth.gameObject);}
  if(dummy!=null)Destroy(dummy);
  if(portrait!=null){portrait.Release();Destroy(portrait);}
  booth=null;dummy=null;portrait=null;
 }
 void Preview(){
  DropPreview();
  try{
   dummy=new GameObject("ClimberPreview");dummy.layer=30;dummy.transform.position=new Vector3(7000,-7000,7000);
   var actor=dummy.AddComponent<ClimberView>();actor.Init(0,"",dummy.transform,null,null,null);
   booth=new GameObject("WardrobeCamera").AddComponent<Camera>();booth.enabled=false;
   booth.transform.position=dummy.transform.position+new Vector3(.35f,.04f,4f);booth.transform.LookAt(dummy.transform);
   booth.clearFlags=CameraClearFlags.SolidColor;booth.backgroundColor=Hex(black);booth.cullingMask=1<<30;
   booth.orthographic=true;booth.orthographicSize=1.05f;booth.nearClipPlane=.1f;booth.farClipPlane=7;
   var key=booth.gameObject.AddComponent<Light>();key.type=LightType.Point;
   key.cullingMask=1<<30;key.range=9;key.intensity=5;key.shadows=LightShadows.None;
   portrait=new RenderTexture(396,436,24);booth.targetTexture=portrait;
  }catch(Exception e){Debug.LogException(e);DropPreview();}
 }
 float redraw;
 void LateUpdate(){
  if(booth==null||dummy==null||!wardrobe||Time.unscaledTime<redraw)return;
  redraw=Time.unscaledTime+.05f;
  dummy.transform.rotation=Quaternion.Euler(0,Mathf.Sin(Time.unscaledTime*.65f)*38,0);
  booth.Render();
 }
 void Closet(){
  Text(28,101,374,28,"MODEL   /   "+Looks.Label(Looks.choice),16,paper,true);
  Fill(414,103,198,208,black);
  if(portrait!=null)GUI.DrawTexture(new Rect(414,103,198,208),portrait,ScaleMode.ScaleToFit);
  int max=Math.Max(0,(Looks.files.Count-1)/4);
  modelPage=Mathf.Clamp(modelPage,0,max);
  for(int j=0;j<4;j++){
   int i=modelPage*4+j;if(i>=Looks.files.Count)break;
   var k=Looks.files.Keys.ElementAt(i);int y=139+42*j;
   if(Btn(28,y,374,37,Looks.Label(k))){
    try{Looks.Select(k);Preview();status="Selected   /   "+Looks.Label(k);}
    catch(Exception e){status="Could not select model";Debug.LogWarning(e.Message);}
   }
   if(k==Looks.choice)Fill(28,y,5,37,hot);
  }
  if(Btn(28,320,45,33,"‹",0,modelPage>0))modelPage--;
  Text(78,320,90,33,(modelPage+1)+" / "+(max+1),15,dim,true,1);
  if(Btn(172,320,45,33,"›",0,modelPage<max))modelPage++;
  if(Btn(230,320,172,33,"Refresh")){Looks.Scan();status="BepInEx/plugins/Models";}
  Text(28,359,584,32,"OBJ path   /   up to 128 MB",16,dim);
  Fill(28,392,584,42,black);GUI.SetNextControlName("path");
  source=GUI.TextField(new Rect(28,392,584,42),source,1024,edit);
  if(Btn(28,445,185,43,"Paste path"))source=GUIUtility.systemCopyBuffer??"";
  if(Btn(225,445,387,43,baking==null?"IMPORT OBJ":"OPTIMIZING…",1,baking==null)){
   modelPath=Looks.NormalizePath(source);var input=modelPath;
   if(!input.EndsWith(".obj",StringComparison.OrdinalIgnoreCase)){status="Paste the full path to an OBJ file";return;}
   if(!File.Exists(input)){status="OBJ not found. Check the path and file access.";return;}
   Func<float,float,int> sample;
   try{sample=Looks.LoadColors(input);}catch{status="Check the PNG file (2048 x 2048 max).";return;}
   baking=System.Threading.Tasks.Task.Run(()=>ModelCodec.Bake(input,sample));status="Preparing model…";source="";
  }
 }
}
static class Looks{
 public static bool share;
 public static bool show=PlayerPrefs.GetInt("wk.showNames",1)!=0;
 public static string choice="rust";public static readonly Dictionary<string,string> files=new Dictionary<string,string>();
 static string Root=>Path.Combine(Path.GetDirectoryName(typeof(Looks).Assembly.Location),"Models");
 static string pref=>Path.Combine(Root,"selected.txt");
 static string sent;static ulong last;
 public static Lobby current;
 public static string Label(string k)=>k=="weld"?"Welder   /   Leather":k=="med"?"Medic   /   Canvas":k=="radio"?"Signalman   /   Olive":k=="dive"?"Diver   /   Teal":k=="rig"?"Rigger   /   Red":k=="rust"?"Rescuer   /   Orange":k=="ice"?"Explorer   /   Blue":k=="hazard"?"Miner   /   Yellow":files.ContainsKey(k)?Path.GetFileNameWithoutExtension(files[k]):"Rescuer";
 public static void Scan(){
  files.Clear();foreach(var k in new[]{"rust","ice","hazard","weld","med","dive","radio","rig"})files[k]="";
  try{
   if(Directory.Exists(Root))foreach(var path in Directory.EnumerateFiles(Root).Where(p=>p.EndsWith(".obj",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".wkmesh",StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x).Take(100)){
    if(new FileInfo(path).Length<=4194304)files[Key(path)]=path;
   }
   if(File.Exists(pref)){var s=File.ReadAllText(pref).Trim();if(files.ContainsKey(s))choice=s;}
  }catch(Exception e){Debug.LogWarning(e.Message);}
  if(!files.ContainsKey(choice))choice="rust";
 }
 static string Key(string p){
  uint hash=2166136261;foreach(byte v in File.ReadAllBytes(p))hash=unchecked((hash^v)*16777619);
  return "obj"+hash.ToString("x8");
 }
 public static void Select(string key){
  if(key.StartsWith("obj")&&!ModelCodec.Valid(Geometry(files[key])))throw new FormatException();
  if(choice!=key)share=false;
  Directory.CreateDirectory(Root);File.WriteAllText(pref,key);choice=key;sent=null;
 }
 public static string NormalizePath(string path){
  path=path.Trim().Trim('"','\'');
  if(path.StartsWith("file://"))path=Uri.UnescapeDataString(path.Substring(7));
  if(path.StartsWith("/")&&Path.DirectorySeparatorChar=='\\')path="Z:"+path;
  return path;
 }
 public static Func<float,float,int> LoadColors(string path){
  string file=Path.ChangeExtension(path,".png");
  if(!File.Exists(file))return null;
  if(new FileInfo(file).Length>16777216)throw new IOException();
  byte[] bytes=File.ReadAllBytes(file);
  int Dim(int i)=>bytes[i]<<24|bytes[i+1]<<16|bytes[i+2]<<8|bytes[i+3];
  if(bytes.Length<33||Dim(0)!=unchecked((int)0x89504E47)||Dim(4)!=0x0d0a1a0a||Dim(12)!=0x49484452||Dim(16)<1||Dim(20)<1||Dim(16)>2048||Dim(20)>2048)throw new FormatException();
  var tex=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
  try{
   if(!ImageConversion.LoadImage(tex,bytes))throw new FormatException();
   int width=tex.width,height=tex.height;
   var pixels=tex.GetPixels32();
   int At(float x,int n){if(x<0||x>1)x-=(float)Math.Floor(x);return Math.Min(n-1,(int)(x*n));}
   return (u,v)=>{var c=pixels[At(v,height)*width+At(u,width)];return c.r<<16|c.g<<8|c.b;};
  }finally{Object.Destroy(tex);}
 }
 public static byte[] Geometry(string path)=>path.EndsWith(".wkmesh",StringComparison.OrdinalIgnoreCase)?File.ReadAllBytes(path):ModelCodec.Bake(path,LoadColors(path));
 public static void SaveModel(string path,byte[] data){
  if(!ModelCodec.Valid(data)||files.Count>=103)throw new FormatException();
  Directory.CreateDirectory(Root);
  var dest=Path.Combine(Root,Path.GetFileNameWithoutExtension(path)+".wkmesh");
  if(File.Exists(dest)&&!File.ReadAllBytes(dest).SequenceEqual(data))dest=Path.Combine(Root,Guid.NewGuid().ToString("N")+".wkmesh");
  if(!File.Exists(dest))File.WriteAllBytes(dest,data);
  string k=Key(dest);files[k]=dest;Select(k);
 }
 const BindingFlags all=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
 public static object Field(object obj,string field)=>obj?.GetType().GetField(field,all)?.GetValue(obj);
 public static string Hand(int side){
  try{
   var hand=CL_CosmeticManager.GetCosmeticInHand(side);
   if(hand==null)return "default";
   var data=Field(hand,"cosmeticData");var id=Field(data,"id") as string;
   int index=(int)(Field(hand,"currentPaletteId")??0);
   return (id??"default").Replace("|","")+"~"+index;
  }catch{return "default";}
 }
 public static void Sync(Lobby lobby){
  try{
   if(files.Count==0)Scan();
   current=lobby;
   if(last!=lobby.Id.Value){sent=null;last=lobby.Id.Value;}
   var value=choice+"|"+Hand(0)+"|"+Hand(1);
   if(value!=sent){lobby.SetMemberData("wk_look3",value);sent=value;Debug.Log("[Climber] Selected "+value);}
  }catch(Exception e){Debug.LogWarning(e.Message);}
 }
 public static string Read(ulong id){
  if(current.Id.Value==0||!SteamClient.IsValid)return "";
  return current.GetMemberData(new Friend((SteamId)id),"wk_look3")??"";
 }
}

class Shape{
 readonly List<Vector3> v=new List<Vector3>();
 readonly List<Color32> c=new List<Color32>();
 readonly List<int> t=new List<int>();
 static Color Ink(int n)=>new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,255);
 void Face(Vector3 a,Vector3 b,Vector3 d,Color col,Color colB,Color colD){
  int i=v.Count;if(i>=63000)throw new FormatException();
  var normal=Vector3.Cross(b-a,d-a).normalized;
  float k=.94f+.06f*normal.y;
  v.Add(a);v.Add(b);v.Add(d);
  foreach(var x in new[]{col,colB,colD})c.Add(new Color(x.r*k,x.g*k,x.b*k,1));
  t.Add(i);t.Add(i+1);t.Add(i+2);
 }
 void Tri(Vector3 a,Vector3 b,Vector3 d,int n){var ink=Ink(n);Face(a,b,d,ink,ink,ink);}
 public void Block(float x,float y,float z,float w,float h,float depth,int n,float taper=1,float angle=0,int sides=4){
  var center=new Vector3(x,y,z);var q=Quaternion.Euler(0,0,angle);
  var top=center+q*Vector3.up*h*.5f;var bottom=2*center-top;
  Vector3 Rim(int i){float a=(i+.5f)*2*Mathf.PI/sides;return q*new Vector3(Mathf.Cos(a)*w,0,Mathf.Sin(a)*depth)*(.5f/Mathf.Cos(Mathf.PI/sides));}
  for(int i=0;i<sides;i++){
   var a=Rim(i);var b=Rim(i+1);var A=top+a*taper;var B=top+b*taper;
   Tri(bottom+a,A,B,n);Tri(bottom+a,B,bottom+b,n);
   Tri(top,B,A,n);Tri(bottom,bottom+a,bottom+b,n);
  }
 }
 public Mesh Finish(){
  if(v.Count<3)throw new FormatException();
  var mesh=new Mesh();mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
 }
 public static Mesh Obj(byte[] data){
  if(!ModelCodec.Valid(data))throw new FormatException();
  using var reader=new BinaryReader(new MemoryStream(data,false));
  var shape=new Shape();
  Vector3 Point()=>new Vector3(reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16())/16000f;
  Color Tint()=>new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),255);
  for(int i=0;i<data.Length;i+=27){
   var a=Point();var ca=Tint();var b=Point();var cb=Tint();var c=Point();var cc=Tint();
   shape.Face(a,b,c,ca,cb,cc);
  }
  return shape.Finish();
 }
 public static int Suit(string k)=>k switch{
  "ice"=>0x476274,"hazard"=>0xB38A37,"weld"=>0x604635,"med"=>0xA49D83,
  "dive"=>0x385A57,"radio"=>0x5B6140,"rig"=>0x813735,_=>0xA74429
 };
 // Vertical sections with oval cross sections and a forward offset.
 void Shell(int tint,params (float y,float w,float d,float z)[] rows){
  const int count=10;
  Vector3 At(int i,int ring){
   var r=rows[ring];float a=(i+.5f)*2*Mathf.PI/count;
   return new Vector3(Mathf.Cos(a)*r.w*.5f,r.y,r.z+Mathf.Sin(a)*r.d*.5f);
  }
  int last=rows.Length-1;
  for(int i=0;i<count;i++){
   for(int j=0;j<last;j++){
    Tri(At(i,j),At(i,j+1),At(i+1,j+1),tint);
    Tri(At(i,j),At(i+1,j+1),At(i+1,j),tint);
   }
   Tri(new Vector3(0,rows[0].y,rows[0].z),At(i,0),At(i+1,0),tint);
   Tri(new Vector3(0,rows[last].y,rows[last].z),At(i+1,last),At(i,last),tint);
  }
 }
 void Bar(Vector3 a,Vector3 b,float radius,int color){
  var axis=b-a;var q=Quaternion.FromToRotation(Vector3.up,axis.normalized);
  Vector3 Rim(int i)=>q*new Vector3(Mathf.Cos(i*Mathf.PI/3)*radius,0,Mathf.Sin(i*Mathf.PI/3)*radius);
  for(int i=0;i<6;i++){
   var u=Rim(i);var v=Rim(i+1);
   Tri(a+u,b+u,b+v,color);Tri(a+u,b+v,a+v,color);
   Tri(b,b+v,b+u,color);Tri(a,a+u,a+v,color);
  }
 }
 public static Mesh Body(string k){
  var s=new Shape();int coat=Suit(k),black=0x191919,cloth=0x343334,metal=0x66625A,tape=0xC4AC76;
  bool suit=k=="dive"||k=="ice";
  s.Shell(cloth,(-.237f,.35f,.26f,0),(-.15f,.435f,.305f,0),(-.05f,.365f,.25f,0));
  s.Shell(coat,(-.115f,.41f,.32f,0),(-.056f,.392f,.299f,0),(.035f,.367f,.27f,0),
   (.25f,.49f,.338f,.009f),(.36f,.515f,.297f,.01f),(.446f,.307f,.25f,.024f));
  s.Shell(black,(.4f,.304f,.28f,.02f),(.49f,.26f,.244f,.035f),(.57f,.212f,.233f,.04f));
  s.Shell(suit?coat:cloth,(.492f,.157f,.2f,.059f),(.58f,.272f,.29f,.053f),(.72f,.29f,.302f,.04f),(.789f,.177f,.23f,.04f));
  s.Shell(k=="med"?0xA34534:coat,(.701f,.358f,.366f,.036f),(.765f,.33f,.346f,.027f),(.827f,.254f,.257f,.03f),(.852f,.121f,.14f,.025f));
  s.Block(0,.712f,.06f,.36f,.029f,.402f,black,1,0,10);
  s.Block(0,.748f,.218f,.114f,.082f,.06f,cloth);
  s.Block(0,.748f,.254f,.077f,.048f,.016f,0xD9CDA2);
  s.Block(0,.631f,.189f,.264f,.107f,.076f,black,1,0,8);
  if(k=="weld"){
   s.Block(0,.605f,.231f,.302f,.242f,.069f,0x36383B,1.12f,0,6);
   s.Block(0,.65f,.273f,.221f,.061f,.02f,black);
   s.Block(0,.65f,.285f,.176f,.031f,.01f,0x596D51);
  }else{
   s.Block(0,.63f,.23f,.218f,.065f,.016f,k=="hazard"?0x865526:0x34404A);
   s.Block(-.046f,.65f,.241f,.088f,.008f,.005f,0x839194);
   s.Block(0,.543f,.208f,.143f,.116f,.115f,cloth,.66f,0,6);
   for(int j=0;j<3;j++)s.Block(0,.517f+j*.019f,.269f,.075f,.008f,.012f,black);
  }
  s.Block(0,.153f,.164f,.023f,.491f,.036f,cloth);
  s.Block(0,-.053f,0,.443f,.078f,.331f,black,1,0,8);
  s.Block(0,-.053f,.173f,.097f,.066f,.025f,metal);
  s.Block(0,.177f,-.182f,.359f,.423f,.16f,cloth,1,0,8);
  for(int i=-1;i<=1;i+=2){
   s.Block(i*.121f,.184f,.153f,.052f,.47f,.042f,black,1,-i*10);
   s.Block(i*.139f,.283f,.178f,.059f,.082f,.025f,tape);
   s.Block(i*.137f,.162f,.18f,.061f,.047f,.03f,metal);
   s.Block(i*.175f,-.052f,.132f,.1f,.127f,.096f,0x494338);
   s.Block(i*.228f,.331f,0,.115f,.15f,.225f,coat,.78f,0,8);
   s.Block(i*.15f,.61f,.037f,.05f,.122f,.123f,black,1,0,8);
   if(k!="weld")s.Bar(new Vector3(i*.062f,.548f,.212f),new Vector3(i*.123f,.531f,.249f),.048f,metal);
   if(k=="dive"||k=="hazard"){
    s.Block(i*.091f,.192f,-.288f,.154f,.474f,.157f,k=="dive"?0x707775:coat,1,0,10);
    s.Block(i*.091f,.45f,-.288f,.066f,.059f,.07f,metal);
    for(int j=0;j<2;j++)s.Block(i*.091f,.052f+.26f*j,-.288f,.166f,.044f,.169f,black,1,0,10);
   }
  }
  if(k=="dive"){
   s.Bar(new Vector3(.11f,.53f,.24f),new Vector3(.227f,.305f,.21f),.025f,black);
   s.Bar(new Vector3(.227f,.305f,.21f),new Vector3(.217f,.419f,-.266f),.025f,black);
  }else if(k=="med"){
   s.Block(0,.181f,-.29f,.346f,.304f,.135f,0x722927);
   s.Block(0,.18f,-.365f,.19f,.054f,.014f,tape);
   s.Block(0,.18f,-.366f,.054f,.19f,.014f,tape);
   s.Block(0,.242f,.196f,.148f,.121f,.06f,0x862C25);
  }else if(k=="radio"){
   s.Block(0,.235f,-.297f,.32f,.376f,.121f,0x424736);
   s.Bar(new Vector3(.139f,.36f,-.29f),new Vector3(.207f,.857f,-.325f),.01f,black);
   for(int j=0;j<5;j++)s.Block(0,.16f+j*.025f,-.362f,.189f,.011f,.016f,black);
  }else if(k=="rig"||k=="rust"){
   for(int j=0;j<3;j++)for(int i=0;i<12;i++){
    Vector3 P(int a)=>new Vector3(Mathf.Cos(a*Mathf.PI/6)*(.128f-j*.023f),.212f+Mathf.Sin(a*Mathf.PI/6)*(.15f-j*.023f),-.285f);
    s.Bar(P(i),P(i+1),.014f,k=="rig"?tape:0x734A2A);
   }
   if(k=="rig")s.Bar(new Vector3(-.24f,-.1f,-.259f),new Vector3(.246f,.576f,-.289f),.024f,metal);
  }else if(k=="ice"){
   s.Block(0,.417f,.01f,.414f,.105f,.394f,0x837D71,1,0,10);
   s.Bar(new Vector3(-.223f,.384f,-.26f),new Vector3(.223f,.384f,-.26f),.087f,coat);
  }else if(k=="weld"){
   s.Block(0,.156f,.2f,.294f,.52f,.026f,0x513629,.8f);
  }
  return s.Finish();
 }
 public static Mesh Leg(){
  var s=new Shape();
  s.Block(0,-.158f,0,.166f,.339f,.229f,0x343333,1.17f,0,8);
  s.Block(0,-.333f,.066f,.15f,.152f,.14f,0x212023,.91f,0,8);
  s.Block(0,-.461f,0,.128f,.286f,.177f,0x363536,1.23f,0,8);
  s.Block(0,-.492f,0,.153f,.039f,.206f,0xA79369,1,0,8);
  s.Block(0,-.61f,.041f,.172f,.152f,.294f,0x201F1E,.83f,0,8);
  s.Block(0,-.677f,.043f,.183f,.048f,.304f,0x121315,1,0,8);return s.Finish();
 }
 public static Mesh Sleeve(int coat){
  var s=new Shape();s.Block(0,0,0,.113f,.98f,.124f,coat,1.27f,0,8);
  s.Block(0,-.211f,0,.134f,.089f,.14f,0xB9A77A,1,0,8);
  s.Block(0,-.414f,0,.13f,.182f,.139f,0x292727,1,0,8);return s.Finish();
 }
 public static Mesh Glove(int side){
  var s=new Shape();s.Block(0,0,0,.153f,.16f,.125f,0xBA7652,1,0,8);
  for(int i=0;i<4;i++)s.Block(-.059f+i*.039f,.097f,.018f,.036f,.105f,.092f,0xE2A076,1);
  s.Block(-side*.076f,.026f,.034f,.064f,.117f,.084f,0xE2A076,1,side*27);return s.Finish();
 }
}
class ClimberView:MonoBehaviour{
 public ulong Peer=>peer; public Transform Body=>body;
 ulong peer;string nickname,appearance;
 Transform body;Transform[] anchors=new Transform[2],legs=new Transform[2],arms=new Transform[4],hands=new Transform[2];
 GameObject rig; Renderer[] original;Vector3 previous;float sample,phase,motion;float height=1.8f;
 readonly List<Mesh> owned=new List<Mesh>();


 public void Init(ulong id,string nick,Component b,Component left,Component right,Component nametag){
  peer=id;nickname=nick??"";
  body=b!=null?b.transform:transform;
  anchors[0]=left!=null?left.transform:null;anchors[1]=right!=null?right.transform:null;
  original=GetComponentsInChildren<Renderer>(true);
  var cap=original.FirstOrDefault(r=>r.name=="Body"||r.transform==body);
  if(cap!=null&&cap.bounds.size.y>.8f&&cap.bounds.size.y<3f)height=cap.bounds.size.y;
  previous=body.position;
  Debug.Log("[Climber] Attached to "+gameObject.name);
 }
 static Material MakeInk(){
  var shader=Shader.Find("Hidden/Internal-Colored")??Shader.Find("Sprites/Default")??Shader.Find("UI/Default");
  if(shader==null)throw new InvalidOperationException("No vertex colour shader");
  var m=new Material(shader);
  m.SetInt("_Cull",0);m.SetInt("_ZWrite",1);m.SetInt("_ZTest",4);m.SetInt("_SrcBlend",1);m.SetInt("_DstBlend",0);
  if(m.HasProperty("_Color"))m.color=Color.white;
  m.renderQueue=2001;return m;
 }
 readonly List<Texture2D> fabrics=new List<Texture2D>();
 Material Fabric(Mesh mesh,bool custom){
  // The built-in opaque lighting shaders need UVs, while imported meshes use vertex colors.
  var shader=Shader.Find("Standard")??Shader.Find("Legacy Shaders/Diffuse")??Shader.Find("Legacy Shaders/VertexLit");
  if(shader==null||!shader.isSupported){
   Debug.LogWarning("[Climber] Lit shader unavailable");
   return MakeInk();
  }
  var material=new Material(shader);
  if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness",.09f);
  if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",0);
  if(material.HasProperty("_Color"))material.color=new Color(.88f,.87f,.85f,1);
  var colors=mesh.colors32;int count=colors.Length/3;
  int tile=custom?4:12,cols=Mathf.CeilToInt(Mathf.Sqrt(count)),width=cols*tile;
  var tex=new Texture2D(width,width,TextureFormat.RGBA32,false);
  fabrics.Add(tex);tex.filterMode=FilterMode.Point;tex.wrapMode=TextureWrapMode.Clamp;
  var pixels=new Color32[width*width];var uv=new Vector2[colors.Length];
  var rng=new System.Random(4907);
  for(int i=0;i<count;i++){
   int x=i%cols*tile,y=i/cols*tile,j=i*3;
   uv[j]=new Vector2(x+1.5f,y+1.5f)/width;
   uv[j+1]=new Vector2(x+tile-1.5f,y+1.5f)/width;
   uv[j+2]=new Vector2(x+1.5f,y+tile-1.5f)/width;
   Color a=colors[j],b=colors[j+1],c=colors[j+2];
   for(int v=0;v<tile;v++)for(int u=0;u<tile;u++){
    float f=Mathf.Clamp01((u-1f)/(tile-3)),g=Mathf.Clamp01((v-1f)/(tile-3));
    Color paint=a+(b-a)*f+(c-a)*g;
    if(!custom){
     float wear=rng.Next(100);
     paint*=wear<6?.57f:wear<17?.77f:wear>96?1.24f:1;
     if((u==1||v==1)&&wear>77)paint=Color.Lerp(paint,new Color(.47f,.42f,.34f),.25f);
    }
    paint.a=1;pixels[(y+v)*width+x+u]=paint;
   }
  }
  mesh.uv=uv;tex.SetPixels32(pixels);tex.Apply(false,true);material.mainTexture=tex;
  return material;
 }
 Transform Part(string name,Mesh mesh){
  owned.Add(mesh);
  var obj=new GameObject(name);obj.layer=body.gameObject.layer;
  obj.transform.SetParent(rig.transform,false);
  obj.AddComponent<MeshFilter>().sharedMesh=mesh;
  var renderer=obj.AddComponent<MeshRenderer>();
  var mat=name=="Hand"?MakeInk():Fabric(mesh,name=="Body mesh");
  mats.Add(mat);renderer.sharedMaterial=mat;
  renderer.receiveShadows=true;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
  renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.BlendProbes;
  return obj.transform;
 }
 static string FolderFor(string path,string key){
  if(!Directory.Exists(path))return null;
  foreach(var d in Directory.EnumerateDirectories(path)){
   if(Path.GetFileName(d).Equals(key,StringComparison.OrdinalIgnoreCase))return d;
   var info=Path.Combine(d,"cosmetic-handitem-settings.json");
   if(!File.Exists(info))continue;
   foreach(var line in File.ReadLines(info).Take(20)){
    var fields=line.Split('"');
    if(fields.Length<4||fields[1]!="id")continue;
    if(string.Equals(fields[3],key,StringComparison.OrdinalIgnoreCase))return d;
    break;
   }
  }
  return null;
 }
 static string PaletteFile(string folder,string key){
  if(!Directory.Exists(folder))return null;
  return Directory.GetFiles(folder,"*.png").FirstOrDefault(p=>Path.GetFileNameWithoutExtension(p).Equals(key,StringComparison.OrdinalIgnoreCase));
 }
 static Texture2D ReadPng(string path){
  if(path==null||!File.Exists(path)||new FileInfo(path).Length>2097152)return null;
  var t=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
  if(!ImageConversion.LoadImage(t,File.ReadAllBytes(path))){Destroy(t);return null;}return t;
 }
 static Mesh SpriteHand(string value,int sign){
  string[] parts=value.Split('~');string key=parts[0];if(key=="default"||key.Length==0)return null;
  var folder=FolderFor(Path.Combine(Application.dataPath,"Mods","Cosmetics","Hands"),key);
  if(folder==null)return null;
  string sprites=Path.Combine(folder,"Sprites");
  string path=PaletteFile(sprites,"HND_B1A1")??PaletteFile(sprites,"HND_B1A1_01")??PaletteFile(sprites,"HND_B2D1");
  if(path==null&&Directory.Exists(sprites))path=Directory.GetFiles(sprites,"HND_*.png").FirstOrDefault();
  var tex=ReadPng(path);if(tex==null)return null;
  Texture2D pal=null;
  try{
   string palette="";
   var dict=typeof(CL_CosmeticManager).GetField("cosmeticHandDict",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(null) as System.Collections.IDictionary;
   var cosmetic=dict!=null&&dict.Contains(key)?dict[key]:null;
   var palettes=Looks.Field(Looks.Field(cosmetic,"cosmeticData"),"palettes") as System.Collections.IList;
   if(palettes!=null&&palettes.Count>0){
    int idx=0;if(parts.Length>1)int.TryParse(parts[1],out idx);
    palette=Looks.Field(palettes[Mathf.Clamp(idx,0,palettes.Count-1)],"id") as string;
   }
   string pf=Path.Combine(folder,"Palettes");
   pal=ReadPng(PaletteFile(pf,palette)??PaletteFile(sprites,"pallete")??PaletteFile(sprites,"palette")??(Directory.Exists(pf)?Directory.GetFiles(pf,"*.png").OrderBy(p=>p).FirstOrDefault():null));
   var colors=pal!=null?pal.GetPixels32():null;var image=tex.GetPixels32();
   int w=tex.width,h=tex.height,step=Math.Max(1,(Math.Max(w,h)+127)/128);
   var vs=new List<Vector3>();var cs=new List<Color32>();var ts=new List<int>();
   for(int y=0;y<h;y+=step)for(int x=0;x<w;x+=step){
    Color32 c=image[y*w+x];if(c.a<100)continue;
    if(c.g==0&&c.b==0){
     if(colors!=null&&c.r<colors.Length){c=colors[c.r];if(c.a<100)continue;}
     else c=new Color32(c.r,(byte)(c.r*.8f),(byte)(c.r*.65f),255);
    }
    int i=vs.Count;float a=sign*x,b=sign*(x+step);
    vs.Add(new Vector3(a,y));vs.Add(new Vector3(b,y));vs.Add(new Vector3(b,y+step));vs.Add(new Vector3(a,y+step));
    for(int q=0;q<4;q++)cs.Add(c);
    ts.Add(i);ts.Add(i+1);ts.Add(i+2);ts.Add(i);ts.Add(i+2);ts.Add(i+3);
   }
   if(vs.Count==0)return null;
   Bounds bounds=new Bounds(vs[0],Vector3.zero);foreach(var v in vs)bounds.Encapsulate(v);
   for(int i=0;i<vs.Count;i++)vs[i]=(vs[i]-bounds.center)*(.34f/Mathf.Max(bounds.size.x,bounds.size.y));
   Debug.Log("[Climber] Using hand "+key+" / "+palette+" vertices="+vs.Count);var mesh=new Mesh();if(vs.Count>=65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(vs);mesh.SetColors(cs);mesh.SetTriangles(ts,0);mesh.RecalculateBounds();return mesh;
  }finally{Destroy(tex);if(pal!=null)Destroy(pal);}
 }
 Transform[] upper=new Transform[2],lower=new Transform[2],wrist=new Transform[2];
 Vector3[] baseArm=new Vector3[2],baseWrist=new Vector3[2];
 void BindArms(GameObject obj){
  var bones=obj.GetComponentsInChildren<Transform>(true);
  for(int i=0;i<2;i++){
   string side=i==0?".L":".R";
   upper[i]=bones.FirstOrDefault(b=>b.name=="UpperArm"+side);
   lower[i]=bones.FirstOrDefault(b=>b.name=="LowerArm"+side);
   wrist[i]=bones.FirstOrDefault(b=>b.name=="Hand"+side);
   if(upper[i]!=null&&lower[i]!=null&&wrist[i]!=null){
    baseArm[i]=lower[i].localPosition;baseWrist[i]=wrist[i].localPosition;
   }
  }
 }
 readonly Transform[] props=new Transform[2];
 readonly int[] shownKind=new int[2];
 readonly float[] retryProp=new float[2];
 // Copy only render geometry. Never instantiate a pickup, script or collider.
 static bool CopyGeometry(Item_Object source,Transform grip){
  var origin=source.transform;
  var nodes=new Dictionary<Transform,Transform>();
  Transform CopyNode(Transform src){
   if(nodes.TryGetValue(src,out var node))return node;
   node=new GameObject(src.name).transform;
   node.gameObject.layer=grip.gameObject.layer;
   node.SetParent(src==origin?grip:CopyNode(src.parent),false);
   if(src!=origin){node.localPosition=src.localPosition;node.localRotation=src.localRotation;}
   node.localScale=src.localScale;
   return nodes[src]=node;
  }
  Bounds box=default;bool any=false;
  foreach(var r in source.GetComponentsInChildren<Renderer>(true)){
   if(!r.enabled)continue;
   Mesh mesh=null;
   if(r is MeshRenderer&&r.TryGetComponent<MeshFilter>(out var f))mesh=f.sharedMesh;
   else if(r is SkinnedMeshRenderer skin)mesh=skin.sharedMesh;
   if(mesh==null||mesh.vertexCount==0)continue;
   var t=r.transform;
   while(t!=origin&&t.gameObject.activeSelf)t=t.parent;
   if(t!=origin)continue;
   var dst=CopyNode(r.transform);
   dst.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
   dst.gameObject.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
   var m=grip.worldToLocalMatrix*dst.localToWorldMatrix;
   var bounds=mesh.bounds;
   for(int k=0;k<8;k++){
    var v=m.MultiplyPoint3x4(bounds.center+Vector3.Scale(bounds.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));
    if(!any)box=new Bounds(v,Vector3.zero);else box.Encapsulate(v);
    any=true;
   }
  }
  float size=Mathf.Max(box.size.x,Mathf.Max(box.size.y,box.size.z));
  if(!any||!(size>.0001f)||float.IsInfinity(size))return false;
  nodes[origin].localPosition=-box.center;
  grip.localScale=Vector3.one*(Mathf.Clamp(size,.18f,1.05f)/size);
  return true;
 }
 void ShowProp(int i,int kind,Transform root,Vector3 end){
  var prop=props[i];
  if(shownKind[i]!=kind){
   if(prop!=null){prop.gameObject.SetActive(false);Destroy(prop.gameObject);}
   props[i]=prop=null;shownKind[i]=kind;retryProp[i]=0;
  }
  if(kind==0)return;
  if(prop==null){
   if(Time.unscaledTime<retryProp[i])return;
   retryProp[i]=Time.unscaledTime+2;
   try{
    var source=KnucklePanel.HeldSource(kind);if(source==null)return;
    prop=new GameObject("Held model").transform;
    prop.gameObject.layer=body.gameObject.layer;prop.SetParent(root,false);
    prop.gameObject.SetActive(false);
    if(!CopyGeometry(source,prop)){Destroy(prop.gameObject);return;}
    prop.localRotation=Quaternion.Euler(-12,i==0?-12:12,0);
    props[i]=prop;prop.gameObject.SetActive(true);
   }catch(Exception e){
    if(prop!=null)Destroy(prop.gameObject);
    Debug.LogWarning("[Climber] Held model: "+e.Message);return;
   }
  }
  prop.localPosition=end;
 }
 void Bend(int i,Vector3 target){
  var u=upper[i];var l=lower[i];var w=wrist[i];
  if(u==null||l==null||w==null)return;
  l.localPosition=baseArm[i];w.localPosition=baseWrist[i];
  Vector3 dir=target-u.position;float length=dir.magnitude;
  if(length<.001f)return;
  float a=Vector3.Distance(u.position,l.position),b=Vector3.Distance(l.position,w.position);
  if(a<.001f||b<.001f)return;
  float stretch=Mathf.Clamp(length/(a+b),1,1.65f);
  l.localPosition*=stretch;w.localPosition*=stretch;a*=stretch;b*=stretch;
  float d=Mathf.Clamp(length,Mathf.Abs(a-b)+.0001f,a+b-.0001f);
  float x=(a*a-b*b+d*d)/(2*d);dir/=length;
  var pole=Vector3.ProjectOnPlane(rig.transform.right*(i==0?-1:1)*.52f-rig.transform.forward*.6f-Vector3.up,dir).normalized;
  Vector3 joint=u.position+dir*x+pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
  u.rotation=Quaternion.FromToRotation(l.position-u.position,joint-u.position)*u.rotation;
  l.rotation=Quaternion.FromToRotation(w.position-l.position,target-l.position)*l.rotation;
 }
 readonly List<Material> mats=new List<Material>();
 void Clear(){
  foreach(var tex in fabrics)Destroy(tex);fabrics.Clear();
  foreach(var m in mats)Destroy(m);mats.Clear();Array.Clear(upper,0,2);
  if(rig!=null){rig.SetActive(false);Destroy(rig);}
  foreach(var mesh in owned)Destroy(mesh);owned.Clear();
  Array.Clear(props,0,2);Array.Clear(shownKind,0,2);
  Array.Clear(legs,0,2);Array.Clear(arms,0,4);Array.Clear(hands,0,2);
 }
 void OnDestroy(){Clear();if(nameCanvas!=null)Destroy(nameCanvas.gameObject);}
 void Rebuild(string raw){
  Clear();
  rig=new GameObject("WK_Climber");rig.transform.SetParent(transform,false);
  var parts=raw.Split('|');var model=parts[0];
  var shared=KnucklePanel.Avatar(peer);if(shared==null&&!Looks.files.ContainsKey(model))model="rust";
  bool custom=false;
  try{
   if(model.StartsWith("obj")){Part("Body mesh",Shape.Obj(shared??Looks.Geometry(Looks.files[model])));custom=true;}
  }catch(Exception e){Debug.LogWarning("[Climber] Model: "+e.Message);}
  if(!custom)Part("Climber",Shape.Body(model));
  for(int i=0;i<2;i++){
   int sign=i*2-1;
   if(!custom){
    legs[i]=Part("Boot",Shape.Leg());legs[i].localPosition=new Vector3(sign*.124f,-.176f,0);
    arms[i*2]=Part("Upper arm",Shape.Sleeve(Shape.Suit(model)));arms[i*2+1]=Part("Forearm",Shape.Sleeve(0x505664));
   }
   if(peer!=0)continue;
   Mesh glove=null;
   try{if(parts.Length==3)glove=SpriteHand(parts[1+i],sign);}catch(Exception e){Debug.LogWarning("[Climber] Hand: "+e.Message);}
   hands[i]=Part("Hand",glove??Shape.Glove(sign));
  }
  foreach(var r in original)if(r!=null)r.enabled=false;
  Debug.Log("[Climber] Rendered "+model+"; hands "+(parts.Length==3?parts[1]+", "+parts[2]:"default"));
 }
 static void Link(Transform link,Vector3 start,Vector3 end){
  if(link==null)return;
  link.localPosition=(start+end)*.5f;
  link.localRotation=Quaternion.FromToRotation(Vector3.up,start-end);
  link.localScale=new Vector3(1,(end-start).magnitude+.045f,1);
 }
 void LateUpdate(){
  if(body==null)return;
  if(Time.unscaledTime>=sample){
   sample=Time.unscaledTime+.8f;
   try{
    string raw=peer==0?Looks.choice+"|"+Looks.Hand(0)+"|"+Looks.Hand(1):Looks.Read(peer).Split('|')[0];
    var stamp=raw+(KnucklePanel.Avatar(peer)!=null?"#ready":"");if(appearance!=stamp){Rebuild(raw);appearance=stamp;}
    if(peer!=0&&SteamClient.IsValid){string n=new Friend((SteamId)peer).Name;if(!string.IsNullOrWhiteSpace(n))nickname=n.Replace('\n',' ').Replace('\r',' ');}
   }catch(Exception e){Debug.LogWarning("[Climber] "+e.Message);sample+=4;}
  }
  if(rig==null)return;
  foreach(var r in original)if(r!=null&&r.enabled)r.enabled=false;
  var root=rig.transform;
  root.position=body.position;
  root.rotation=Quaternion.Euler(0,body.eulerAngles.y,0);
  float unit=height/1.8f;var scale=transform.lossyScale;
  root.localScale=new Vector3(unit/Mathf.Max(.01f,Mathf.Abs(scale.x)),unit/Mathf.Max(.01f,Mathf.Abs(scale.y)),unit/Mathf.Max(.01f,Mathf.Abs(scale.z)));
  var delta=body.position-previous;previous=body.position;
  motion=Mathf.Lerp(motion,Mathf.Clamp01(delta.magnitude/Mathf.Max(.001f,Time.deltaTime)/2),Time.deltaTime*12);
  phase+=Mathf.Min(.4f,delta.magnitude*5);
  var cam=Camera.main;
  for(int i=0;i<2;i++){
   int sign=i*2-1;Vector3 shoulder=new Vector3(sign*.267f,.35f,0);
   if(legs[i]!=null)legs[i].localRotation=Quaternion.Euler(sign*Mathf.Sin(phase)*27*motion,0,sign*5);
   Vector3 end=anchors[i]!=null?root.InverseTransformPoint(anchors[i].position):Vector3.zero;
   int kind=KnucklePanel.HeldKind(peer,i);
   if(end.sqrMagnitude<.002f||end.sqrMagnitude>16)end=new Vector3(sign*.36f,.04f,.28f);
   // First-person hand transforms can be below the remote avatar's feet.
   if(kind!=0){
    end.x=sign*Mathf.Clamp(sign*end.x,.23f,.58f);
    end.y=Mathf.Clamp(end.y,.12f,.54f);
    end.z=Mathf.Clamp(end.z,.32f,.64f);
   }else if(end.y<-.32f){
    end=new Vector3(sign*.36f,-.14f,.26f);
   }
   end=shoulder+Vector3.ClampMagnitude(end-shoulder,kind!=0?.74f:1.15f);
   ShowProp(i,kind,root,end);
   var mid=(shoulder+end)*.5f+new Vector3(sign*.11f,-.12f,-.085f)*Mathf.Clamp01(1-(end-shoulder).magnitude*.7f);
   Link(arms[2*i],shoulder,mid);Link(arms[2*i+1],mid,end);
   Bend(i,root.TransformPoint(end));
   if(hands[i]!=null){hands[i].localPosition=end;if(peer==0)hands[i].rotation=Quaternion.Euler(0,180,0);else if(cam!=null)hands[i].rotation=cam.transform.rotation;}
  }
  if(peer!=0)UpdateLabel(cam);
 }
 Canvas nameCanvas;
 TMPro.TextMeshProUGUI nameLabel,shade;
 void OnDisable(){if(nameCanvas!=null)nameCanvas.enabled=false;}
 void UpdateLabel(Camera cam){
  var panel=KnucklePanel.HudOwner;
  Vector3 p=cam==null?Vector3.zero:cam.WorldToScreenPoint(body.position+Vector3.up*(height*.55f+.06f));
  if(!Looks.show||p.z<.15f||p.z>35||panel==null||string.IsNullOrWhiteSpace(nickname)){
   if(nameCanvas!=null)nameCanvas.enabled=false;
   return;
  }
  if(nameCanvas==null){
   nameCanvas=new GameObject("Climber callsign",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
   nameCanvas.renderMode=RenderMode.ScreenSpaceOverlay;
   nameCanvas.sortingOrder=4;
   TMPro.TextMeshProUGUI Label(Color color){
    var label=new GameObject("Nickname",typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
    label.transform.SetParent(nameCanvas.transform,false);
    label.rectTransform.anchorMin=label.rectTransform.anchorMax=Vector2.zero;
    label.rectTransform.pivot=new Vector2(.5f,0);
    label.rectTransform.sizeDelta=new Vector2(370,45);
    label.alignment=TMPro.TextAlignmentOptions.Center;
    label.raycastTarget=false;label.richText=false;label.color=color;
    label.enableAutoSizing=true;label.fontSizeMin=13;
    return label;
   }
   shade=Label(new Color(0,0,0,.95f));nameLabel=Label(Color.white);
  }
  if(nameLabel.text!=nickname||nameLabel.font==null){
   var face=panel.NameFace(nickname);
   if(face==null){nameCanvas.enabled=false;return;}
   shade.font=nameLabel.font=face;
   shade.text=nameLabel.text=nickname;
  }
  nameCanvas.enabled=true;
  nameLabel.fontSizeMax=shade.fontSizeMax=Mathf.Clamp(Screen.height/41f,19,34);
  nameLabel.rectTransform.anchoredPosition=new Vector2(Mathf.Round(p.x),Mathf.Round(p.y));
  shade.rectTransform.anchoredPosition=nameLabel.rectTransform.anchoredPosition+new Vector2(2,-2);
 }
}
