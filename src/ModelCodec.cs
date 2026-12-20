using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

// No Unity calls here. Import and simplify on a worker, upload only baked geometry.
internal static class ModelCodec {
 internal const int Limit=21000*27;
 struct Point {
  public float x,y,z;
  public int rgb;
  public Point(float a,float b,float c,int color=-1){x=a;y=b;z=c;rgb=color;}
 }
 struct Face {
  public int a,b,c,color,ta,tb,tc;
  public Face(int i,int j,int k,int rgb,int u=-1,int v=-1,int w=-1){a=i;b=j;c=k;color=rgb;ta=u;tb=v;tc=w;}
 }
 static float Number(string s){
  var x=float.Parse(s,NumberStyles.Float,CultureInfo.InvariantCulture);
  if(!(Math.Abs(x)<=1000000))throw new FormatException();return x;
 }
 static int RGB(string[] f,int i){
  float r=Number(f[i]),g=Number(f[i+1]),b=Number(f[i+2]);
  int scale=Math.Max(r,Math.Max(g,b))>1?1:255;
  int Byte(float x)=>Math.Max(0,Math.Min(255,(int)(x*scale+.5f)));
  return Byte(r)<<16|Byte(g)<<8|Byte(b);
 }
 static string[] Fields(string line){
  if(line.Length>16384)throw new FormatException();
  int h=line.IndexOf('#');if(h>=0)line=line.Substring(0,h);
  return line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
 }
 static Dictionary<string,int> Palette(string path){
  var colors=new Dictionary<string,int>();string key=null;
  var mtl=Path.ChangeExtension(path,".mtl");
  if(File.Exists(mtl)&&new FileInfo(mtl).Length<=1048576){
   foreach(var line in File.ReadLines(mtl)){
    var f=Fields(line);
    if(f.Length>=2&&f[0]=="newmtl")key=f[1];
    if(f.Length>=4&&key!=null&&f[0]=="Kd")colors[key]=RGB(f,1);
   }
  }
  return colors;
 }
 static int Index(string s,int count){
  int slash=s.IndexOf('/');int i=int.Parse(slash<0?s:s.Substring(0,slash),CultureInfo.InvariantCulture);
  i=i<0?count+i:i-1;if(i<0||i>=count)throw new FormatException();return i;
 }
 internal static byte[] Bake(string path,Func<float,float,int> sample=null){
  var uv=new List<int>();
  int Tex(string field){
   if(sample==null)return -1;
   int slash=field.IndexOf('/');
   if(slash<0||slash+1>=field.Length||field[slash+1]=='/')return -1;
   return uv[Index(field.Substring(slash+1),uv.Count)];
  }
  if(!path.EndsWith(".obj",StringComparison.OrdinalIgnoreCase)||new FileInfo(path).Length>134217728)throw new IOException();
  var palette=Palette(path);int color=0x9ca6af;
  var points=new List<Point>();var faces=new List<Face>();
  float x0=1e7f,y0=x0,z0=x0,x1=-x0,y1=-x0,z1=-x0;
  foreach(string line in File.ReadLines(path)){
   var f=Fields(line);if(f.Length<2)continue;
   if(f[0]=="vt"&&sample!=null&&f.Length>=3){
    if(uv.Count>=3000000)throw new FormatException();
    uv.Add(sample(Number(f[1]),Number(f[2])));
   }else if(f[0]=="usemtl"){
    if(!palette.TryGetValue(f[1],out color)){
     uint h=0;foreach(char ch in f[1])h=unchecked(h*31+ch);
     color=0x505050+(int)(h&0x7f7f7f);
    }
   }else if(f[0]=="v"&&f.Length>=4){
    if(points.Count>=1500000)throw new FormatException();
    var p=new Point(Number(f[1]),Number(f[2]),Number(f[3]),f.Length>=7?RGB(f,4):-1);
    points.Add(p);x0=Math.Min(x0,p.x);y0=Math.Min(y0,p.y);z0=Math.Min(z0,p.z);
    x1=Math.Max(x1,p.x);y1=Math.Max(y1,p.y);z1=Math.Max(z1,p.z);
   }else if(f[0]=="f"&&f.Length>=4){
    int a=Index(f[1],points.Count),b=Index(f[2],points.Count),ta=Tex(f[1]),tb=Tex(f[2]);
    for(int j=3;j<f.Length;j++){
     if(faces.Count>=2600000)throw new FormatException();
     int c=Index(f[j],points.Count);int tc=Tex(f[j]);faces.Add(new Face(a,b,c,color,ta,tb,tc));b=c;tb=tc;
    }
   }
  }
  if(faces.Count==0||y1-y0<.00001f)throw new FormatException();
  float size=Math.Max(x1-x0,Math.Max(y1-y0,z1-z0));
  float scale=Math.Min(1.8f/(y1-y0),2f/size);
  var indices=new int[points.Count];
  List<Face> selected=faces;
  if(faces.Count>21000){
   // Weld vertices in progressively coarser cells. Keep original surface points.
   for(int grid=100;grid>=4;grid=grid*4/5){
    var cells=new Dictionary<int,int>();
    for(int i=0;i<points.Count;i++){
     var p=points[i];int Cell(float f)=>(int)(f/size*grid);
     int cell=Cell(p.x-x0)|(Cell(p.y-y0)<<8)|(Cell(p.z-z0)<<16);
     if(!cells.TryGetValue(cell,out int k))cells[cell]=k=i;
     indices[i]=k;
    }
    selected=new List<Face>();var unique=new HashSet<ulong>();
    foreach(var f in faces){
     int a=indices[f.a],b=indices[f.b],c=indices[f.c];
     if(a==b||b==c||a==c)continue;
     int l=Math.Min(a,Math.Min(b,c)),r=Math.Max(a,Math.Max(b,c));
     if(!unique.Add(((ulong)l<<42)|((ulong)(a+b+c-l-r)<<21)|(uint)r))continue;
     selected.Add(new Face(a,b,c,f.color,f.ta,f.tb,f.tc));if(selected.Count>21000)break;
    }
    if(selected.Count<=21000)break;
   }
  }
  if(selected.Count<1||selected.Count>21000)throw new FormatException();
  using var m=new MemoryStream();using var w=new BinaryWriter(m);
  void Write(int i,int fallback,int tex){
   var p=points[i];int rgb=tex>=0?tex:p.rgb<0?fallback:p.rgb;
   short Q(float v,float lo,float hi)=>(short)Math.Round((v-(lo+(hi-lo)*.5f))*scale*16000);
   w.Write(Q(p.x,x0,x1));w.Write(Q(p.y,y0,y1));w.Write(Q(p.z,z0,z1));
   w.Write((byte)(rgb>>16));w.Write((byte)(rgb>>8));w.Write((byte)rgb);
  }
  foreach(var f in selected){Write(f.a,f.color,f.ta);Write(f.b,f.color,f.tb);Write(f.c,f.color,f.tc);}
  return m.ToArray();
 }
 internal static bool Valid(byte[] data)=>data!=null&&data.Length>=27&&data.Length<=Limit&&data.Length%27==0;
}
