public partial class KnucklePanel {
 static void FlipHooks(){
  Hook(typeof(M_Gamemode),"GetGenerationList","FlipStart","FlipSync");
  Hook(typeof(M_GenerationBranch),"GetGenerationList","FlipStart","FlipSync");
 }
 static void FlipStart(ref PcgRandom __0,out ulong __state){__state=__0.state;}
 static void FlipSync(ref PcgRandom __0,ulong __state){
  if(active)__0.state=FlipState(__state,__0.inc);
 }
 static ulong FlipState(ulong before,ulong seed){
  unchecked{
   ulong x=before^(seed*0x9E3779B97F4A7C15UL+0xD1B54A32D192ED03UL);
   x=(x^(x>>30))*0xBF58476D1CE4E5B9UL;
   x=(x^(x>>27))*0x94D049BB133111EBUL;
   x^=x>>31;
   return x==0?1:x;
  }
 }
}
