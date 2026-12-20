internal static class RunChecks {
 internal static bool SameGeometry(bool valid,string branch,string slot,string geo,string otherBranch,string otherSlot,string otherGeo)
  =>valid&&slot!="--"&&geo.Length==8&&geo!="--------"&&geo==otherGeo&&branch==otherBranch&&slot==otherSlot;
 internal static bool CanRelease(int roster,int living,int arrived)=>roster>0&&living>0&&living==arrived;
 internal static bool CanReach(bool dead,float age,float distanceSquared)
  =>!dead&&age>=0&&age<4&&distanceSquared>=0&&distanceSquared<=16;
 internal static bool CanTake(bool spectator,bool claimed,ulong holder,ulong local)
  =>!spectator&&(!claimed||holder==local);
}
