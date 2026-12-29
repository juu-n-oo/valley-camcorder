using UnityEngine;
namespace ValleyCamcorder
{
 // A severed stem or mast can slide while it tips. The visible instance and
 // its solid capsule share one moving base. Never disable contact on foot.
 internal sealed class ValleyFallen : MonoBehaviour
 {
  internal static int Live;
  void OnEnable(){Live++;}
  void OnDisable(){Live--;}
  internal bool settled;
  internal float radius,span;
  internal Vector3 slide;
  internal void Press(Vector3 delta)
  {
   if(settled||delta.sqrMagnitude<1e-10f)return;
   slide+=delta;
   transform.position+=delta;
  }
 }

 internal sealed partial class ValleyHouseArmor
 {
  // Clip the fallen centre line against the wheelbase. Use the height of
  // the portion under the treads, not the top of a distant, uphill tip.
  static bool Interval(float start,float d,float half,ref float lo,ref float hi)
  {
   if(Mathf.Abs(d)<.0001f)return Mathf.Abs(start)<=half;
   float a=(-half-start)/d,b=(half-start)/d;
   lo=Mathf.Max(lo,Mathf.Min(a,b));hi=Mathf.Min(hi,Mathf.Max(a,b));
   return lo<=hi;
  }
  readonly Collider[] fallenArea=new Collider[14];
  float liftOver;
  bool FallenSupport(ref Vector3 at,ref Quaternion q,float scale,float dt,Vector3 travel)
  {
   if(ValleyFallen.Live==0&&liftOver<.0001f)return true;
   var flat=Quaternion.Euler(0,q.eulerAngles.y,0);
   var inv=Quaternion.Inverse(flat);
   float max=tracks?.88f:.39f;
   float gap=.51f*scale+.26f;
   float ra=.93f*scale,rz=1.83f*scale;
   int n=Physics.OverlapBoxNonAlloc(at+Vector3.up*.44f,new(ra+gap,1.21f,rz+gap),
    fallenArea,flat,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   float top=0,nose=0;
   bool clear=true;
   for(int j=0;j<n;j++){
    var c=fallenArea[j];
    if(!c||!c.TryGetComponent<ValleyFallen>(out var fall))continue;
    float radius=fall.radius;
    var a=inv*(c.transform.position-at);
    var line=inv*c.transform.up*fall.span;
    float lo=0,hi=1;
    if(!Interval(a.x,line.x,ra+radius,ref lo,ref hi)||!Interval(a.z,line.z,rz+radius+gap,ref lo,ref hi))continue;
    var low=a+line*lo;var high=a+line*hi;
    float z=low.z*high.z<=0?0:Mathf.Abs(low.z)<Mathf.Abs(high.z)?low.z:high.z;
    float margin=Mathf.Abs(z)-rz-radius;
    float rise=Mathf.Max(low.y,high.y)+radius;
    if(rise<0||Mathf.Min(low.y,high.y)-radius>2.72f*scale)continue;
    if(!fall.settled&&(rise>max||Mathf.Abs(c.transform.up.y)>.24f)){
     if(margin<.035f&&travel.sqrMagnitude>.00000001f){
      var approach=inv*travel;
      if(z*approach.z>=0)fall.Press(travel+flat*new Vector3(0,0,Mathf.Sign(approach.z)*Mathf.Min(.22f,.035f-margin)));
     }
     continue;
    }
    if(rise>max){
     if(margin<0&&z*(inv*travel).z>0)clear=false;
     continue;
    }
    float contact=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(margin/gap));
    float load=(rise+.018f)*contact;
    if(load>top){
     top=load;
     nose=Mathf.Clamp(z/(rz+.06f),-1,1)*load*.2f;
    }
   }
   // The centre rides over the obstacle before the rear comes down. Keep
   // the suspension load separate from ordinary road and stair elevation.
   liftOver=Mathf.Max(top,Mathf.MoveTowards(liftOver,top,dt*3.1f));
   at.y+=liftOver;
   if(Mathf.Abs(nose)>.001f){
    q*=Quaternion.Euler(-Mathf.Atan2(nose,rz)*Mathf.Rad2Deg*Mathf.Clamp01(dt*12),0,0);
    at.y+=Mathf.Abs(nose)*.26f;
   }
   return clear;
  }
 }
}
