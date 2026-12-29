using UnityEngine;

namespace ValleyCamcorder
{
 // Stop each wind-blown streak at the first envelope it crosses. The
 // current position of the camera alone cannot protect a roof or balcony.
 internal sealed class ValleyEaves
 {
  struct Envelope
  {
   internal Bounds box;
   internal bool deck;
  }
  readonly Envelope[] nearby=new Envelope[32];
  ValleyQuarter source;
  int count;
  Vector3 anchor;
  Vector3 start;
  internal int Rejected {get;private set;}
  internal int Shortened {get;private set;}

  internal void Refresh(Vector3 eye){
   if(!ValleyQuarter.Live){source=null;count=0;return;}
   if(source==ValleyQuarter.Site&&(eye-anchor).sqrMagnitude<2)return;
   source=ValleyQuarter.Site;anchor=eye;count=0;
   start=source.transform.position;
   foreach(var a in ValleyTower.All){
    if(Mathf.Abs(a.zero.x-eye.x)>a.reach.x+20||Mathf.Abs(a.zero.z-eye.z)>a.reach.y+18)continue;
    if(count==nearby.Length)break;
    float height=a.first<0?6.2f:(a.top-a.first+1)*a.rise+.38f;
    var shell=new Bounds(a.zero+Vector3.up*(height*.5f-.68f),
     new Vector3(a.reach.x*2+.16f,height+1.36f,a.reach.y*2+.16f));
    nearby[count++]=new Envelope{box=shell,deck=a.first<0};
   }
  }

  static bool Ramp(float x,float z){
   // Orthogonal sky openings match the four ramp mouths in block_plan.
   return x>.05f&&x<7.95f&&z>146.05f&&z<163.95f||
    x> -29.95f&&x< -22.05f&&z>100.05f&&z<117.95f||
    x>12.05f&&x<15.95f&&z>156.05f&&z<165.95f||
    x> -13.95f&&x< -10.05f&&z>106.05f&&z<115.95f;
  }

  internal static bool UnderConcrete(Vector3 local){
   if(local.x<=-37||local.x>=34||local.z<=90||local.z>=179||Ramp(local.x,local.z))return false;
   float under=ValleyTower.StreetHeight(local.x,local.z)-local.y;
   return under>.34f&&under<4.01f;
  }

  float Deck(Vector3 p,Vector3 wind,float life){
   // Solve for the sloping street, then check both ends of the part of
   // the streak under the slab. A gust can carry a drop across a ramp wall.
   var local=p-start;
   float t=(local.y-ValleyTower.StreetHeight(local.x,local.z))/-wind.y;
   if(t>life+.11f)return life;
   var near=local+wind*t;
   t=Mathf.Clamp((local.y-ValleyTower.StreetHeight(near.x,near.z))/-wind.y,0,life);
   near=local+wind*t;
   if(t>=life)return life;
   if(near.x< -38||near.x>34||near.z<90||near.z>180){
    // A lateral gust can drift below grade through a retaining wall.
    // Crop at the first horizontal entry into the basement footprint.
    if(near.x>34||near.z>180)return life;
    float tx=near.x>=-38?t:(-38-local.x)/wind.x;
    float tz=near.z>=90?t:(90-local.z)/wind.z;
    float first=Mathf.Max(tx,tz);
    if(first>=life)return life;
    var entry=local+wind*first;
    if(entry.x>34||entry.z>180)return life;
    return first-.013f;
   }
   if(Ramp(near.x,near.z)){
    var last=local+wind*life;
    if(Ramp(last.x,last.z))return life;
    float high=life;
    for(int i=0;i<5;i++){
     float test=(t+high)*.5f;
     var next=local+wind*test;
     if(Ramp(next.x,next.z))t=test;
     else high=test;
    }
   }
   return t-.012f;
  }

  internal float Duration(Vector3 at,Vector3 wind,float limit){
   if(count==0)return limit;
   float speed=wind.magnitude;
   var ray=new Ray(at,wind);
   float t=limit;
   for(int i=0;i<count;i++){
    ref var obj=ref nearby[i];
    if(obj.deck){t=Deck(at,wind,t);if(t<.014f)break;continue;}
    if(obj.box.Contains(at)){t=0;break;}
    if(obj.box.IntersectRay(ray,out float enter))
     t=Mathf.Min(t,enter/speed-.017f);
    if(t<.014f)break;
   }
   if(t<.014f){Rejected++;return 0;}
   if(t<limit)Shortened++;
   return t;
  }
 }
}
