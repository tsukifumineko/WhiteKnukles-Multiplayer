using System;
using System.Collections.Generic;

internal static class ReadyGate {
 internal const string Key="wk_ready602";
 internal static string Round(ulong room,ulong host,string previous){
  if(room==0||host==0)return "";
  return room+"-"+host+"-"+(string.IsNullOrEmpty(previous)?"first":previous.Split(':')[0]);
 }
 internal static bool Allows(ulong host,int expected,ulong[] ids,Func<ulong,bool> ready){
  if(host==0||expected<1||ids.Length!=expected)return false;
  var seen=new HashSet<ulong>();
  foreach(ulong id in ids){
   if(id==0||!seen.Add(id)||id!=host&&!ready(id))return false;
  }
  return seen.Contains(host);
 }
}
