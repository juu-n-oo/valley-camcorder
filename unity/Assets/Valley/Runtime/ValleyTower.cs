using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
 // The public routes are exported by the Blender kit in the same frame as
 // the solid floors. Only the rigid placement and floor stride are repeated.
 // A lift landing is not an alias for a cabin. The latter is a moving floor.
 internal static class ValleyTower
 {
#pragma warning disable 0649
  [Serializable] internal sealed class Address
  {
   public int number,first,top;
   public string layout;
   public float yaw,rise,width,depth;
   public float[] at,gate,hall,post,inside,lift,threshold,flight,otherFlight;
   [NonSerialized] internal Vector3[] other;
   [NonSerialized] internal Vector3 zero;
   [NonSerialized] internal Quaternion turn,inv;
   [NonSerialized] internal Vector2 reach;
   [NonSerialized] internal Vector3[][] legs;

   internal bool Mount(Vector3 origin)
   {
    if(first>top||at?.Length!=3||gate?.Length!=3||hall?.Length!=3||
     post?.Length!=3||inside?.Length!=3||flight==null||flight.Length%3!=0||
     flight.Length<9||!(rise>0)||!(width>1)||!(depth>1))return false;
    zero=origin+ValleyQuarter.Point(at);
    turn=Quaternion.Euler(0,yaw,0);
    inv=Quaternion.Inverse(turn);
    reach=yaw%180==0?new(width*.5f,depth*.5f):new(depth*.5f,width*.5f);
    if(first<0&&otherFlight?.Length>0){
     if(otherFlight.Length<9||otherFlight.Length%3!=0)return false;
     other=new Vector3[otherFlight.Length/3];
     for(int i=0;i<other.Length;i++)
      other[i]=World(new Vector3(otherFlight[3*i],otherFlight[3*i+1],otherFlight[3*i+2]),first);
    }
    int count=first<0?1:top-first;
    legs=new Vector3[count][];
    for(int i=0;i<count;i++){
     var p=legs[i]=new Vector3[flight.Length/3];
     for(int k=0;k<p.Length;k++)
      p[k]=World(new Vector3(flight[3*k],flight[3*k+1],flight[3*k+2]),first+i);
    }
    return true;
   }

   internal Vector3[] DeckRoute(Vector3 street,Vector3 basement)
   {
    var main=legs[0];
    if(other==null)return main;
    // Crossing the deck involves parked cars. Give its approach a
    // little more weight and retain the main route on a near tie.
    float Cost(Vector3[] p)=>Vector3.Distance(street,p[^1])+1.35f*Vector3.Distance(basement,p[0]);
    return Cost(other)+1.2f<Cost(main)?other:main;
   }
   internal Vector3 World(Vector3 local,int floor)=>zero+turn*local+Vector3.up*((floor-first)*rise);
   internal Vector3 Node(float[] xyz,int floor)=>World(ValleyQuarter.Point(xyz),floor);
   internal bool Room(Vector3 feet,out int floor,out string room)
   {
    floor=0;room="Street";
    var d=feet-zero;
    if(Mathf.Abs(d.x)>reach.x||Mathf.Abs(d.z)>reach.y||first>=0&&(d.y<-.47f||d.y>rise*(top-first+1)-.12f))return false;
    var rel=inv*d;
    if(first<0){
     // The deck falls with the lane above it. Use the same interpolated
     // street plane as the columns, so an actor on the roof is never on B1.
     var r=feet-estate.transform.position;
     float grade=StreetHeight(r.x,r.z);
     if(r.y>grade-.51f||r.y<grade-4.35f)return false;
     floor=-1;room="Deck";return true;
    }
    float step=d.y/rise;
    floor=Mathf.Clamp(first+Mathf.FloorToInt(step+.12f),first,top);
    if(layout=="shop"){
     if(rel.x< -7.03f&&rel.z> -3.31f&&rel.z<3.98f)room="Stairs";
     else room="Shop";
     return true;
    }
    float cut=threshold[2];
    if(rel.z>=cut-.035f){
     if(layout!="gallery"&&Mathf.Abs(rel.x)>3.58f){floor=0;return false;}
     room=layout=="gallery"&&Mathf.Abs(rel.x)>3.49f?"Gallery":"Lobby";
     return true;
    }
    if(rel.x >= .20f && rel.x<=2.96f && rel.z>cut-2.72f){
     room="Lift";
     floor=Mathf.Clamp(first+Mathf.RoundToInt(step),first,top);
     return true;
    }
    if(rel.x> -3.45f && rel.x<.04f && rel.z>cut-4.05f){
     room="Stairs";return true;
    }
    if(number==314&&floor==1&&(Mathf.Abs(rel.x+8)<1.35f||Mathf.Abs(rel.x-7)<1.35f)){
     room="Gallery";return true;
    }
    floor=0;return false;
   }
  }
#pragma warning restore 0649
  static ValleyQuarter estate;
  static readonly Dictionary<int,Address> atlas=new();
  internal static Address[] All=>estate?estate.Sheet.towers:Array.Empty<Address>();
  internal static bool Mount(ValleyQuarter owner){
   atlas.Clear();
   estate=owner;
   if(owner.Sheet.towers==null)return false;
   foreach(var a in owner.Sheet.towers){
    if(!a.Mount(owner.transform.position)||atlas.ContainsKey(a.number)){
     Debug.LogError("Bad public route "+a.number);return false;
    }
    atlas.Add(a.number,a);
   }
   return atlas.Count>0;
  }
  internal static void Unmount(ValleyQuarter owner){
   if(estate==owner){estate=null;atlas.Clear();}
  }
  internal static Address Find(int building)=>estate&&atlas.TryGetValue(building,out var a)?a:null;
  internal static int Top(int building)=>Find(building)?.top??0;
  internal static IReadOnlyList<Vector3> Stairs(int building,int lower)
  {
   var a=Find(building);
   if(a==null||lower<a.first||lower-a.first>=a.legs.Length)return Array.Empty<Vector3>();
   return a.legs[lower-a.first];
  }
  internal static bool TryNode(int building,int floor,string kind,out Vector3 point)
  {
   point=default;
   var a=Find(building);
   if(a==null||floor<a.first||floor>a.top)return false;
   if(kind=="Stairs"){
    if(a.legs.Length==0)return false;
    int leg=floor-a.first;
    var route=a.legs[Mathf.Min(leg,a.legs.Length-1)];
    point=leg==a.legs.Length?route[^2]:route[1];
    return true;
   }
   var p=kind switch{
    "Entrance"=>a.gate,"Post"=>a.post,"Lift"=>a.lift,"Inside"=>a.inside,
    "Threshold"=>a.threshold,"Lobby"=>a.hall,_=>null
   };
   if(p?.Length!=3)return false;
   point=a.Node(p,kind=="Entrance"||kind=="Inside"?a.first:floor);
   return true;
  }

  internal static bool TryLocate(Vector3 feet,out int building,out int floor,out string room)
  {
   if(ValleyQuarter.Live&&estate==ValleyQuarter.Site){
    foreach(var a in estate.Sheet.towers)if(a.Room(feet,out floor,out room)){
     building=a.number;return true;
    }
   }
   building=floor=0;
   room="Street";return false;
  }
  // Keep block_plan.grade_at and all public approach probes in agreement.
  // The second terrace starts above the civic yard.
  internal static float StreetHeight(float x,float z){
   float t=Mathf.Clamp01((z-9)/246);
   float w=Mathf.Clamp01((-31-x)/61);
   float a=Mathf.Clamp01((z-41)/170);
   float b=Mathf.Clamp01((z-203)/42);
   return 9.5f+w*w*(3-2*w)*(.96f+4.48f*a*a*(3-2*a)+1.17f*b*b*(3-2*b))+t*t*(3-2*t)*1.7f+
    .24f*Mathf.Sin(.025f*z)+.22f*Mathf.Cos(.018f*x)+
    .024f*Mathf.Sin(.51f*x+.16f*z)+.012f*Mathf.Cos(.79f*x-.66f*z);
  }
 }
}
