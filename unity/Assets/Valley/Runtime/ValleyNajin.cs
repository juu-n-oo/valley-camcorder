using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ZULY00.FaceStamps;

namespace ValleyCamcorder
{
 // Contact, loading, passing and rising poses sampled from Blender.
 [Serializable] internal sealed class ValleyGait {
  public float[] lead,grips,contact,support,impulse,samples,turns,settle,drive,air,duck,leap,loaded,transfer,carryPose;
  static ValleyGait data,water;
  internal static void Grip(int index,out Vector3 pivot,out Vector3 delta,out Quaternion turn,out Vector3 thumb){
   data??=JsonUtility.FromJson<ValleyGait>(Resources.Load<TextAsset>("NajinPlayer/Gait22").text);
   var g=data.grips;
   int k=index*13;
   pivot=new(g[k],g[k+1],g[k+2]);
   delta=new(g[k+3],g[k+4],g[k+5]);
   turn=new(g[k+6],g[k+7],g[k+8],g[k+9]);
   thumb=new(g[k+10],g[k+11],g[k+12]);
  }
  internal static void PrepareSwimming(){
   water??=JsonUtility.FromJson<ValleyGait>(Resources.Load<TextAsset>("NajinPlayer/Swim25").text);
  }
  public static Vector3 Stroke(int side,int limb,float cycle,float dive){
   PrepareSwimming();
   var point=Vector3.Lerp(water.Sample(limb,cycle+(side<0?.5f:0)),water.Sample(2+limb,cycle),dive);
   point.x*=side;
   return point;
  }
  public static Vector3 At(int track,float cycle){
   data??=JsonUtility.FromJson<ValleyGait>(Resources.Load<TextAsset>("NajinPlayer/Gait22").text);
   return data.Sample(track,cycle);
  }
  public static float CarryLowering(float phase){
   data??=JsonUtility.FromJson<ValleyGait>(Resources.Load<TextAsset>("NajinPlayer/Gait22").text);
   float t=Mathf.Clamp01(phase)*32;
   int a=Mathf.Min((int)t,31);
   return Mathf.Lerp(data.settle[a],data.settle[a+1],t-a);
  }
  public static Vector3 Carry(float cycle)=>StrideCurve(cycle,false);
  public static Vector3 Drive(float cycle)=>StrideCurve(cycle,true);
  internal static Vector3 Flight(float step,bool jumping=false,bool transition=false){
   data??=JsonUtility.FromJson<ValleyGait>(Resources.Load<TextAsset>("NajinPlayer/Gait22").text);
   float t=Mathf.Clamp01(step)*32;
   int i=Mathf.Min(31,(int)t);
   var a=transition?data.transfer:jumping?data.leap:data.air;
   Vector3 Key(int k)=>new Vector3(a[k],a[k+1],a[k+2]);
   return Vector3.Lerp(Key(3*i),Key(3*i+3),t-i);
  }
  // Analytic damped response. Opposite torsion on alternating shots,
  // residual motion retained between shots and bounded in sustained bursts.
  internal struct ShotMotion {
   float speed,twistSpeed,twist,lag,response;
   int count;
   internal void Pulse(in ValleyGunFeel feel,bool singleBore=false){
    // Let the shoulder take the load slightly later than the moving action.
    response=12.8f+.34f*feel.rate;
    float strength=feel.shoulder*(singleBore?.77f:1);
    speed=Mathf.Min(72,Mathf.Max(0,speed)+strength*(49f/21)*response);
    float side=feel.turn.y*7.5f+feel.turn.z*3.2f;
    twistSpeed=Mathf.Clamp(twistSpeed+(side+((count++&1)==0?13:-11))*strength,-41,41);
   }
   public float Push {get;private set;}
   internal Vector3 Step(float dt){
    float Decay(float offset,ref float velocity,float w){
     float v=velocity+w*offset,e=Mathf.Exp(-w*dt);
     velocity=(velocity-w*v*dt)*e;
     return (offset+v*dt)*e;
    }
    float w=response>0?response:21;
    Push=Mathf.Min(1.36f,Decay(Push,ref speed,w));
    twist=Decay(twist,ref twistSpeed,w+2);
    lag=Mathf.Lerp(lag,Push,1-Mathf.Exp(-dt*(w-3)));
    return new Vector3(Push,twist,lag);
   }
  }
  // Horizontal angles are tracked in world space, including wrap through 360.
  // A short planted phase precedes each staggered foot recovery.
  internal struct LowTurn {
   float pelvis,lead,trail,time,originL,originR,target;
   bool ready,firstLeft;
   internal float Lag {get;private set;}
   internal void Step(float yaw,float dt,float weight,bool prone){
    if(!ready||weight<.02f||dt>.15f||Mathf.Abs(Mathf.DeltaAngle(pelvis,yaw))>108){
     ready=true;pelvis=lead=trail=yaw;Lag=0;time=0;return;
    }
    float delta=Mathf.DeltaAngle(pelvis,yaw);
    float cap=prone?25:32;
    pelvis=yaw-Mathf.Clamp(delta*Mathf.Exp(-dt*(prone?7:9)),-cap,cap);
    Lag=Mathf.DeltaAngle(yaw,pelvis)*weight;
    if(time<=0&&Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(lead,yaw)),Mathf.Abs(Mathf.DeltaAngle(trail,yaw)))>2){
     originL=lead;originR=trail;target=yaw;time=.001f;firstLeft=!prone||delta<0;
    }
    if(time<=0)return;
    time=Mathf.Min(1,time+dt/(prone?.37f:.315f));
    target=Mathf.LerpAngle(target,yaw,1-Mathf.Exp(-dt*16));
    float clock=time,goal=target;
    float Recover(float from,bool first){
     float t=first?Mathf.InverseLerp(.08f,.65f,clock):Mathf.InverseLerp(.39f,1,clock);
     float a=Mathf.LerpAngle(from,goal,Mathf.SmoothStep(0,1,t));
     return yaw+Mathf.Clamp(Mathf.DeltaAngle(yaw,a),-cap-7,cap+7);
    }
    lead=Recover(originL,firstLeft);trail=Recover(originR,!firstLeft);
    if(time>=1)time=0;
   }
   internal Quaternion Foot(bool left,float yaw,float weight,out float lift){
    float angle=Mathf.DeltaAngle(yaw,left?lead:trail);
    float t=left==firstLeft?Mathf.InverseLerp(.08f,.65f,time):Mathf.InverseLerp(.39f,1,time);
    lift=Mathf.Sin(Mathf.PI*t)*weight*Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(left?originL:originR,target))/17);
    return Quaternion.AngleAxis(angle*weight,Vector3.up);
   }
  }
  internal struct Momentum {
   float launch,brake;
   public Vector3 pose;
   public Vector3 GripCorrection {
    get {
     if(data==null)return Vector3.zero;
     float u=launch*50;
     int i=Mathf.Min(31,(int)u);
     var a=data.contact;
     int k=i*3;
     return Vector3.Lerp(new Vector3(a[k],a[k+1],a[k+2]),new Vector3(a[k+3],a[k+4],a[k+5]),u-i);
    }
   }
   public float LeadClearance {
    get {
     if(launch<=0||data==null)return 0;
     float u=launch*50;
     int i=Mathf.Min(31,(int)u);
     return Mathf.Lerp(data.lead[i],data.lead[i+1],u-i);
    }
   }
   public float SupportOffset {
    get {
     if(launch<=0||data==null)return 0;
     float u=launch*50;
     int i=Mathf.Min(31,(int)u);
     return Mathf.Lerp(data.support[i],data.support[i+1],u-i);
    }
   }
   public bool Sliding=>brake>0&&brake<.31f;
   public void Tick(float dt,float speed,float target,bool grounded){
    if(!grounded){this=default;return;}
    if(launch<=0&&speed<3.15f&&target>3.2f)launch=.001f;
    if(brake<=0&&speed>3.12f&&target<.25f)brake=.001f;
    if(launch>0)launch+=dt;
    if(brake>0)brake+=dt;
    if(launch>=.64f||brake>0)launch=0;
    if(brake>=.54f)brake=0;
    pose=Impulse(brake/.54f);
    pose.x=Impulse(launch/.64f).x;
   }
   static Vector3 Impulse(float t){
    if(t<=0)return Vector3.zero;
    data??=JsonUtility.FromJson<ValleyGait>(Resources.Load<TextAsset>("NajinPlayer/Gait22").text);
    float u=t*32;
    int i=Mathf.Min(31,(int)u);
    var a=data.impulse;
    Vector3 AtKey(int k)=>new Vector3(a[k],a[k+1],a[k+2]);
    return Vector3.Lerp(AtKey(i*3),AtKey(i*3+3),u-i);
   }
  }
  public static Vector3 LowStep(float cycle)=>StrideCurve(cycle,false,true);
  public static Vector3 Loaded(float cycle)=>StrideCurve(cycle,false,false,true);
  internal static Vector3 Guard(float cycle)=>StrideCurve(cycle,false,guard:true);
  static Vector3 StrideCurve(float cycle,bool effort,bool low=false,bool load=false,bool guard=false){
   data??=JsonUtility.FromJson<ValleyGait>(Resources.Load<TextAsset>("NajinPlayer/Gait22").text);
   var t=Mathf.Repeat(cycle,1)*32;
   Vector3 Frame(int f){
    int i=3*(f%32);var a=guard?data.carryPose:load?data.loaded:low?data.duck:effort?data.drive:data.turns;
    return new Vector3(a[i],a[i+1],a[i+2]);
   }
   return Vector3.Lerp(Frame((int)t),Frame((int)t+1),t-(int)t);
  }
  Vector3 Sample(int track,float cycle){
   var t=Mathf.Repeat(cycle,1)*32;
   Vector3 Frame(int f){
    int i=12*(f%32)+track*3;var a=samples;
    return new Vector3(a[i],a[i+1],a[i+2]);
   }
   return Vector3.Lerp(Frame((int)t),Frame((int)t+1),t-(int)t);
  }
 }
 // Shared bind data exported from Najin_STEP_BR_2DMatch_REVIEW_PENDING.blend.
 // The earlier player controller and articulated contact-hand solver remain in use.
 internal static class ValleyNajinAssets
 {
  [Serializable] internal sealed class Joint {public string name;public float[] at;public int parent;}
  [Serializable] internal sealed class PartData {public string name;public int[] meshes;}
  [Serializable] internal sealed class Skin {public int mesh,count;public string joints,weights;}
  [Serializable] internal sealed class Skeleton {public float upperArm,forearm,thigh,shin,hipHeight,headHeight,wristHeight,ankleOffset;}
  [Serializable] internal sealed class Recipe {public float[] faceMap;public bool canonical;public string source,sourceSha256,facialSupport;public Joint[] rig,handRig;public PartData[] parts;public Skin[] skins;public Skeleton skeleton;}
  static Recipe data;static Dictionary<int,Mesh> meshes;static Dictionary<int,Skin> skins;
  static Material face22,bodyLight,drawingLight,handLight,legLight,clothLight;
  internal static Material CyclePalm=>handLight?handLight:ValleyYunmi.Colour;
  static TextAsset definition;
  static TextAsset Definition=>definition?definition:(definition=Resources.Load<TextAsset>("NajinPlayer/Character"));
  internal static bool Available=>Definition;
  internal static Recipe Data {get {Load();return data;}}
  internal static Vector3 Point(float[] p)=>new(p[0],p[1],-p[2]);
  static void Load(){
   if(data!=null)return;
   data=JsonUtility.FromJson<Recipe>(Definition.text);
   meshes=new();skins=new();
   foreach(var m in Resources.LoadAll<Mesh>("NajinPlayer/Meshes"))meshes[int.Parse(m.name.Split('-')[1])]=m;
   foreach(var s in data.skins)skins[s.mesh]=s;
  }
  internal static Transform[] Bones(Transform root,Joint[] joints,bool hierarchy=false){
   var result=new Transform[joints.Length];
   for(int i=0;i<result.Length;i++){
    var t=new GameObject(joints[i].name).transform;
    t.SetParent(hierarchy&&joints[i].parent>=0?result[joints[i].parent]:root,false);
    t.localPosition=Point(joints[i].at)-(hierarchy&&joints[i].parent>=0?Point(joints[joints[i].parent].at):Vector3.zero);
    result[i]=t;
   }
   return result;
  }
  // The inside-leg seam transitions from two independently moving cuffs
  // to a common waistband. Avoid switching between thighs in one edge.
  // Generated once at bind. Preserve the outer silhouette and lining.
  static Mesh shortsSource;
  static BoneWeight[] shortsFit;
  static void EaseShorts(Mesh mesh,Vector3[] points,BoneWeight[] weights){
   if(shortsSource==meshes[10]&&shortsFit!=null&&shortsFit.Length==weights.Length){
    Array.Copy(shortsFit,weights,weights.Length);
    return;
   }
   static float Ease(float a,float b,float y)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,y));
   static float Weight(BoneWeight w,int id)=>
    (w.boneIndex0==id?w.weight0:0)+(w.boneIndex1==id?w.weight1:0)+
    (w.boneIndex2==id?w.weight2:0)+(w.boneIndex3==id?w.weight3:0);
   var load=new Vector2[points.Length];
   var relax=new float[points.Length];
   for(int i=0;i<points.Length;i++){
    Vector3 p=points[i];
    float x=Mathf.Abs(p.x);
    if(p.y<=.632f||p.y>=.829f){
     load[i]=new Vector2(Weight(weights[i],7),Weight(weights[i],9));
     continue;
    }
    float mask=(1-Ease(.048f,.086f,x))*Ease(.636f,.649f,p.y)*(1-Ease(.805f,.826f,p.y));
    float inner=1-Ease(.01f,.080f,x);
    float drape=1-Ease(.68f-.034f*inner,.812f-.035f*inner,p.y);
    float left=Mathf.Lerp(p.x<0?1:0,1-Ease(-.048f,.048f,p.x),Ease(.639f,.694f,p.y));
    float a=Mathf.Lerp(Weight(weights[i],7),left*drape,mask);
    float b=Mathf.Lerp(Weight(weights[i],9),(1-left)*drape,mask);
    // Carry the fabric over the lifted thigh instead of through it.
    // Share the front fold with the moving leg until the waist takes
    // the load. Keep the two cuff openings on their own moving thigh.
    // The side seams climb the hip more directly than the front panel.
    // Keep a broad bend at the waist under deep hip flexion.
    float sideSeam=Ease(.094f,.149f,x);
    float front=Ease(.063f,.138f,p.z)*(1-.5f*sideSeam);
    float over=1-Ease(.640f+.084f*front+.045f*sideSeam,.793f+.036f*front,p.y);
    float share=Mathf.Lerp(p.x<0?1:0,1-Ease(-.052f,.052f,p.x),Ease(.637f,.695f,p.y));
    float warp=.91f*Ease(.632f,.652f,p.y);
    a=Mathf.Lerp(a,over*share,warp);
    b=Mathf.Lerp(b,over*(1-share),warp);
    load[i]=new Vector2(a,b);
    relax[i]=.6f*Ease(.622f,.645f,p.y)*(1-Ease(.681f,.705f,p.y))*(1-Ease(.026f,.052f,x));
   }
   // Blend along the sewn surface, never across the gap between cuffs.
   // The closed manifold visits each directed edge once. Shorter edges
   // carry a larger load. Only the inner seam can change its weights.
   var triangles=mesh.triangles;
   var total=new Vector3[points.Length];
   for(int step=0;step<7;step++){
    for(int k=0;k<triangles.Length;k++){
     int i=triangles[k];
     if(relax[i]<=0)continue;
     int j=triangles[k%3==2?k-2:k+1];
     float inv=1/Mathf.Max(1e-6f,(points[i]-points[j]).sqrMagnitude);
     total[i].x+=inv*load[j].x;
     total[i].y+=inv*load[j].y;
     total[i].z+=inv;
    }
    for(int i=0;i<points.Length;i++){
     if(total[i].z<=0)continue;
     load[i]=Vector2.Lerp(load[i],new Vector2(total[i].x,total[i].y)/total[i].z,relax[i]);
     total[i]=default;
    }
   }
   for(int i=0;i<points.Length;i++){
    if(points[i].y<=.632f||points[i].y>=.829f)continue;
    float a=load[i].x,b=load[i].y;
    int u=7,v=9;
    if(a<b){(a,b)=(b,a);(u,v)=(v,u);}
    float c=Mathf.Max(0,1-a-b);
    int hip=0;
    if(c>a){(c,a)=(a,c);(hip,u)=(u,hip);}
    if(c>b){(c,b)=(b,c);(hip,v)=(v,hip);}
    weights[i]=new BoneWeight{boneIndex0=u,weight0=a,boneIndex1=v,weight1=b,boneIndex2=hip,weight2=c};
   }
   shortsSource=meshes[10];
   shortsFit=(BoneWeight[])weights.Clone();
  }
  // As the thigh comes forward, the front folds meet the waistband.
  // Lift a narrow ridge over the bend. Leave the centre seam, belt,
  // leg openings and the back panel under the seat on their own bones.
  internal const string FoldLeft="Left hip fold",FoldRight="Right hip fold";
  static void HipFolds(Mesh mesh,Vector3[] bind){
   static float Ease(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
   var offset=new Vector3[bind.Length];
   var form=new FormNormals(mesh,bind);
   for(int side=-1;side<=1;side+=2){
    for(int i=0;i<bind.Length;i++){
     var v=bind[i];
     float x=v.x*side;
     float weight=Ease(.010f,.055f,x)*Ease(.046f,.085f,v.z)*(1-Ease(.143f,.162f,x));
     float front=Ease(.082f,.137f,v.z);
     float rise=Mathf.Abs(v.y-(.774f+.031f*front));
     weight*=1-Ease(0,.021f,rise);
     offset[i]=weight*new Vector3(side*.009f*Ease(.075f,.145f,x),.005f,.007f*(.25f+.75f*front));
    }
    form.Add(side<0?FoldLeft:FoldRight,offset);
   }
  }
  // Build once per fitted mesh. Rotate the authored normals by the change
  // of each local area vector. Reuse the same topology for left/right
  // folds and all wind/contact shapes. Skinning does the per-frame work.
  sealed class FormNormals{
   readonly Mesh mesh;
   readonly Vector3[] bind,normals,rest,change;
   readonly int[] tri;
   internal FormNormals(Mesh mesh,Vector3[] bind){
    this.mesh=mesh;this.bind=bind;
    normals=mesh.normals;
    if(normals.Length!=bind.Length){mesh.RecalculateNormals();normals=mesh.normals;}
    tri=mesh.triangles;
    rest=new Vector3[bind.Length];change=new Vector3[bind.Length];
    for(int k=0;k<tri.Length;k+=3){
     int a=tri[k],b=tri[k+1],c=tri[k+2];
     var n=Vector3.Cross(bind[b]-bind[a],bind[c]-bind[a]);
     rest[a]+=n;rest[b]+=n;rest[c]+=n;
    }
   }
   internal void Add(string name,Vector3[] offset){
    Array.Clear(change,0,change.Length);
    for(int k=0;k<tri.Length;k+=3){
     int a=tri[k],b=tri[k+1],c=tri[k+2];
     if(offset[a].sqrMagnitude+offset[b].sqrMagnitude+offset[c].sqrMagnitude<=0)continue;
     var u=bind[b]-bind[a];var v=bind[c]-bind[a];
     var n=Vector3.Cross(u+(offset[b]-offset[a]),v+(offset[c]-offset[a]))-Vector3.Cross(u,v);
     change[a]+=n;change[b]+=n;change[c]+=n;
    }
    for(int i=0;i<bind.Length;i++){
     if(change[i].sqrMagnitude<=1e-16f){change[i]=default;continue;}
     // Small face triangles have area vectors below Vector3.Normalize's
     // absolute threshold. Scale both directions before rotating.
     var a=rest[i]*1e6f;var b=a+change[i]*1e6f;
     change[i]=a.sqrMagnitude>.0001f&&b.sqrMagnitude>.0001f
      ?Quaternion.FromToRotation(a,b)*normals[i]-normals[i]:default;
    }
    mesh.AddBlendShapeFrame(name,100,offset,change,null);
   }
  }
  static byte[] fitData;
  static readonly Dictionary<int,Vector3[]> armholes=new();
  static void FitArmhole(Mesh mesh,int id){
   if(armholes.Count==0){
    var bytes=Resources.Load<TextAsset>("NajinPlayer/Armhole").bytes;
    using var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(bytes,false));
    while(reader.BaseStream.Position<bytes.Length){
     int part=reader.ReadInt32();
     var samples=new Vector3[reader.ReadInt32()];
     for(int i=0;i<samples.Length;i++)samples[i]=new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
     armholes.Add(part,samples);
    }
    // Blender-authored edge corrections belong to the sleeveless pose
    // only. Leave the short-sleeve bind mesh and its lining untouched.
    var correction=Resources.Load<TextAsset>("NajinPlayer/ShoulderFacing");
    if(correction&&armholes.TryGetValue(7,out var top)){
     using var facing=new System.IO.BinaryReader(new System.IO.MemoryStream(correction.bytes,false));
     int vertices=facing.ReadInt32(),edits=facing.ReadInt32();
     if(vertices==top.Length){
      for(int k=0;k<edits;k++){
       int index=facing.ReadInt32();
       top[index].y+=facing.ReadSingle();
       top[index].z+=facing.ReadSingle();
      }
     }
    }
   }
   var offsets=armholes[id];
   if(id==1){
    // Both tops use a close underarm panel. Start inside its short-sleeve
    // silhouette and preserve the authored sleeveless endpoint exactly.
    const float lining=.42f;
    var rest=mesh.vertices;
    var remaining=new Vector3[rest.Length];
    for(int i=0;i<rest.Length;i++){
     rest[i]+=offsets[i]*lining;
     remaining[i]=offsets[i]*(1-lining);
    }
    mesh.vertices=rest;
    offsets=remaining;
   }
   Vector3[] restore=null;
   if(id==7){
    // The shirt and sleeve have separate joints. The outer row of the
    // turned-in seam occasionally faces the camera between the two. Light
    // that row with the shoulder cap, retaining the original sleeveless
    // normals as a delta for the existing wardrobe blend shape.
    var points=mesh.vertices;
    var normals=mesh.normals;
    restore=new Vector3[points.Length];
    for(int i=0;i<points.Length;i++){
     var p=points[i];
     if(p.y<=1.249f||Mathf.Abs(p.x)<=.081f)continue;
     var cap=new Vector3(Mathf.Sign(p.x)*.43f,.84f,14*(p.z-.022f)).normalized;
     if(Vector3.Dot(normals[i],cap)>=-.25f)continue;
     float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.081f,.094f,Mathf.Abs(p.x)))
      *Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.249f,1.266f,p.y))
      *Mathf.SmoothStep(1,0,Mathf.InverseLerp(.046f,.064f,Mathf.Abs(p.z-.018f)));
     if(weight<=0)continue;
     var next=Vector3.Slerp(normals[i],cap,weight).normalized;
     restore[i]=normals[i]-next;
     normals[i]=next;
    }
    mesh.normals=normals;
   }
   mesh.AddBlendShapeFrame("Uncovered shoulder",100,offsets,restore,null);
  }
  // At the bottom of the shoulder patch the shirt and torso must both
  // come gradually off the lumbar spine. Keep all authored pins higher up.
  static bool LowerChestRow(BoneWeight w,float y)=>y<1.11f&&w.weight2==0&&w.weight3==0&&
   (w.boneIndex0==15&&w.boneIndex1==1||w.boneIndex0==1&&w.boneIndex1==15);
  static BoneWeight ChestWeights(BoneWeight trunk,BoneWeight shoulder,float y){
   float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.02f,1.11f,y));
   if(t<=0)return trunk;
   if(t>=1)return shoulder;
   int a=trunk.boneIndex0,b=trunk.boneIndex1,c=shoulder.boneIndex0,d=shoulder.boneIndex1;
   float x=trunk.weight0*(1-t),z=trunk.weight1*(1-t),u=shoulder.weight0*t,v=shoulder.weight1*t;
   static void Order(ref float p,ref int first,ref float q,ref int second){
    if(p>=q)return;
    float amount=p;p=q;q=amount;
    int joint=first;first=second;second=joint;
   }
   Order(ref x,ref a,ref z,ref b);Order(ref u,ref c,ref v,ref d);
   Order(ref x,ref a,ref u,ref c);Order(ref z,ref b,ref v,ref d);
   Order(ref z,ref b,ref u,ref c);
   float normalise=1/Mathf.Max(.000001f,x+z+u+v);
   return new BoneWeight{boneIndex0=a,weight0=x*normalise,boneIndex1=b,weight1=z*normalise,
    boneIndex2=c,weight2=u*normalise,boneIndex3=d,weight3=v*normalise};
  }
  static void BuildSideHairContactShapes(Mesh mesh,Vector3[] vertices,FormNormals form){
   var colors=mesh.colors;
   for(int side=-1;side<=1;side+=2){
    var offsets=new Vector3[vertices.Length];
    for(int i=0;i<offsets.Length;i++){
     var point=vertices[i];
     // The painted lock mask also includes part of the rear scalp.
     // Only the front strands have trailing and lateral motion.
     if(colors[i].g<=colors[i].r||point.x*side<.070f||point.y>=1.37f||point.z<.015f)continue;
     // Wind and shoulder clearance used to peak in the same middle
     // ring. Spread the turn while preserving the pinned roots and
     // free ends. Lift slightly less than the sideways deflection.
     float t=Mathf.InverseLerp(1.37f,1.19f,point.y);
     float u=t*(1-t),spread=u*u*(1-2*t),ease=t*t*(3-2*t);
     float sideBend=ease+2.5f*spread,lift=ease+3.2f*spread;
     float width=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.070f,.095f,point.x*side));
     offsets[i]=new Vector3(side*.085f*sideBend,.053f*lift,-.022f*sideBend)*width;
    }
    form.Add(side<0?"Left sidelock clearance":"Right sidelock clearance",offsets);
   }
  }

  static void ApplyLook(Mesh mesh,int id,BoneWeight[] weights,bool fieldRig){
   if(fitData==null)fitData=Resources.Load<TextAsset>("NajinPlayer/Look21").bytes;
   using var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(fitData,false));
   Vector3 ReadPoint()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
   if(reader.ReadInt32()!=0x31324A4E)throw new System.IO.InvalidDataException("Najin Look21 header");
   while(reader.BaseStream.Position<fitData.Length){
    int part=reader.ReadInt32(),n=reader.ReadInt32(),count=reader.ReadInt32();
    if(part!=id){reader.BaseStream.Position+=count*(part==14?44:20);continue;}
    if(n!=mesh.vertexCount)throw new System.IO.InvalidDataException("Look21 bind mesh mismatch "+id);
    var verts=mesh.vertices;
    var trail=id==14?new Vector3[n]:null;var drift=id==14?new Vector3[n]:null;
    for(int i=0;i<count;i++){
     int v=reader.ReadInt32();verts[v]=ReadPoint();float pin=reader.ReadSingle();
     if(pin>=0&&(id==10||id==0))weights[v]=new BoneWeight{boneIndex0=verts[v].x<0?7:9,boneIndex1=0,weight0=pin,weight1=1-pin};
     else if(pin>=0&&(id==1||id==15))
      weights[v]=new BoneWeight{boneIndex0=2,boneIndex1=16,weight0=pin,weight1=1-pin};
     else if(pin>=0){
      bool left=id==2||id==4||id==7&&verts[v].x<0;
      var shoulder=new BoneWeight{boneIndex0=left?3:5,boneIndex1=left?17:18,weight0=pin,weight1=1-pin};
      weights[v]=id==7&&LowerChestRow(weights[v],verts[v].y)?
       ChestWeights(weights[v],shoulder,verts[v].y):shoulder;
     }
     if(id==14){
      trail[v]=ReadPoint();drift[v]=ReadPoint();
      // A hard depth cut in the authored wind mask split neighbouring
      // strands near the temple. Anchor the root by height instead.
      float y=verts[v].y;
      float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.370f,1.335f,y));
      // The curled end returns towards the cheek. Keep its section
      // together at the mean authored travel, preserving strand direction.
      if(y<1.197f&&Mathf.Abs(trail[v].z)>.04f){
       float tip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.197f,1.179f,y));
       blend*=Mathf.Lerp(1,Mathf.Clamp(.0696f/Mathf.Abs(trail[v].z),.85f,1.25f),tip);
      }
      trail[v]*=blend;drift[v]*=blend;
     }
    }
    mesh.vertices=verts;
    if(id==14){
     // The lower face has isolated seam vertices bound to the neck instead
     // of the skull. Ease out just that influence in the front jaw band.
     // Correct the common bind weights before both rendering and fall fitting.
     for(int v=0;v<verts.Length;v++){
      var w=weights[v];
      if(w.boneIndex0!=2||w.boneIndex1!=16||w.weight1<=0||w.weight2>0||w.weight3>0)continue;
      var p=verts[v];
      // The inner nape shares the rigid skull on both sides of its
      // pigment boundary. Keep the isolated scalp weights from folding
      // adjacent skin and hair triangles when the neck turns.
      float back=p.z-.016f;
      if(p.y>1.33f&&p.x*p.x+back*back<.06f*.06f){
       weights[v]=new BoneWeight{boneIndex0=2,weight0=1};
       continue;
      }
      // A few rear scalp rows jump between neck and skull at the hair tie.
      // Keep the adjustment behind the face UV falloff and clear of the
      // front locks. Only the original two-bone weights change at bind.
      if(p.z<-.040f&&p.y>1.285f&&Mathf.Abs(p.x)<.121f){
       float rear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.040f,.066f,-p.z))
        *Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.285f,1.326f,p.y))
        *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.078f,.121f,Mathf.Abs(p.x))));
       float neck=w.weight1*(1-rear);
       weights[v]=neck>.5f?new BoneWeight{boneIndex0=16,boneIndex1=2,weight0=neck,weight1=1-neck}:
        new BoneWeight{boneIndex0=2,boneIndex1=16,weight0=1-neck,weight1=neck};
       continue;
      }
      if(p.z<=.012f||p.y<=1.346f||p.y>=1.405f||Mathf.Abs(p.x)>=.120f)continue;
      float jaw=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.041f,p.z))
               *Mathf.SmoothStep(1,0,Mathf.InverseLerp(.09f,.120f,Mathf.Abs(p.x)))
               *Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.37f,1.405f,p.y));
      w.weight1*=1-jaw;
      w.weight0=1-w.weight1;
      weights[v]=w;
     }
     if(fieldRig){
      var form=new FormNormals(mesh,verts);
      form.Add("Sidelocks trailing",trail);
      form.Add("Sidelocks crosswind",drift);
      BuildSideHairContactShapes(mesh,verts,form);
     }else{
      mesh.AddBlendShapeFrame("Sidelocks trailing",100,trail,null,null);
      mesh.AddBlendShapeFrame("Sidelocks crosswind",100,drift,null,null);
     }
    }
    break;
   }
  }
  // Continue the last inner ring of Sleeves21 under the skin of the upper arm.
  static void FinishCuff(Mesh mesh,Vector3 shoulder){
   const int ring=40;
   int n=mesh.vertexCount;
   if(n!=20*ring)return;
   var v=mesh.vertices;var uv=mesh.uv;var col=mesh.colors;var tri=mesh.triangles;
   // The 20 authored rows share one axis. Taper only the cuff and its
   // lining, preserving the cap, fold detail and the original shoulder seam.
   for(int row=5;row<20;row++){
    Vector3 axis=Vector3.zero;
    int start=row*ring;
    for(int i=0;i<ring;i++)axis+=v[start+i]/ring;
    float fit=1-.16f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,9,row));
    for(int i=0;i<ring;i++)v[start+i]=axis+(v[start+i]-axis)*fit;
   }
   Vector3 centre=Vector3.zero;
   for(int i=n-ring;i<n;i++)centre+=v[i]/ring;
   Array.Resize(ref v,n+ring);Array.Resize(ref uv,n+ring);Array.Resize(ref col,n+ring);
   int t=tri.Length;
   Array.Resize(ref tri,t+6*ring);
   for(int i=0;i<ring;i++){
    int a=n-ring+i,b=n-ring+(i+1)%ring;
    v[n+i]=Vector3.Lerp(centre,shoulder,.2f)+(v[a]-centre)*.51f;
    uv[n+i]=uv[a];col[n+i]=col[a]*.46f;
    tri[t++]=a;tri[t++]=b;tri[t++]=a+ring;
    tri[t++]=b;tri[t++]=b+ring;tri[t++]=a+ring;
   }
   mesh.vertices=v;mesh.uv=uv;mesh.colors=col;mesh.triangles=tri;mesh.RecalculateNormals();
  }

  // Local player's two contact arms share a wrist lighting frame with the
  // full-body rig. A world-space origin keeps it independent of skinning roots.
  static readonly int WristL=Shader.PropertyToID("_NajinWristL"),WristR=Shader.PropertyToID("_NajinWristR");
  static readonly int ForeL=Shader.PropertyToID("_NajinForeL"),ForeR=Shader.PropertyToID("_NajinForeR");
  static readonly int PalmL=Shader.PropertyToID("_NajinPalmL"),PalmR=Shader.PropertyToID("_NajinPalmR");
  internal static void WristLight(bool left,Vector3 elbow,Vector3 wrist,Vector3 forward){
   var arm=wrist-elbow;
   var span=arm.magnitude;
   Shader.SetGlobalVector(left?WristL:WristR,new Vector4(wrist.x,wrist.y,wrist.z,span));
   var axis=span>.001f?arm/span:Vector3.zero;
   // Match the bounded turn of the carpal guide even during a bent reload.
   var palm=forward.sqrMagnitude>.001f?Vector3.RotateTowards(axis,forward,Mathf.PI*.25f,0):axis;
   Shader.SetGlobalVector(left?ForeL:ForeR,axis);
   Shader.SetGlobalVector(left?PalmL:PalmR,palm);
  }

  // Both mirrored hands use the same indexed bind geometry. Tint only the
  // original paint layer, preserving positions, weights and all IK contacts.
  static Color[] handTones;
  // The thumb web and metacarpals share the original bind positions.
  // Keep all distal phalanges fixed and apply the sparse Blender paint once.
  static BoneWeight[] carpalWeights;
  static Vector3[] fittedHandNormals;
  static void FinishCarpals(Mesh mesh,BoneWeight[] weights,uint signature){
   var source=Resources.Load<TextAsset>("NajinPlayer/HandCarpals");
   if(!source){Debug.LogWarning("Missing HandCarpals weights");return;}
   var raw=source.bytes;
   using var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(raw,false));
   if(raw.Length<16||reader.ReadUInt32()!=0x31524143u||reader.ReadInt32()!=weights.Length||
      reader.ReadUInt32()!=signature){Debug.LogWarning("HandCarpals bind order mismatch");return;}
   int count=reader.ReadInt32();
   if(count<0||count>weights.Length||16+22*count!=raw.Length){
    Debug.LogWarning("HandCarpals record count mismatch");return;
   }
   var corrected=(BoneWeight[])weights.Clone();
   int last=-1;
   for(int k=0;k<count;k++){
    int id=reader.ReadUInt16();
    var w=new BoneWeight{
     boneIndex0=reader.ReadByte(),boneIndex1=reader.ReadByte(),boneIndex2=reader.ReadByte(),boneIndex3=reader.ReadByte(),
     weight0=reader.ReadSingle(),weight1=reader.ReadSingle(),weight2=reader.ReadSingle(),weight3=reader.ReadSingle()};
    if(id<=last||id>=weights.Length||(w.boneIndex0|w.boneIndex1|w.boneIndex2|w.boneIndex3)>=data.handRig.Length||
       !(Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)<.0001f)){
     Debug.LogWarning("Invalid HandCarpals bone weight");return;
    }
    corrected[id]=w;last=id;
   }
   carpalWeights=corrected;
   Array.Copy(corrected,weights,weights.Length);
   // Look21 refits the heel of the hand after the source normals were baked.
   mesh.RecalculateNormals();
   fittedHandNormals=mesh.normals;
  }
  static void FinishPalm(Mesh mesh,BoneWeight[] weights){
   if(handTones!=null&&handTones.Length==mesh.vertexCount){
    mesh.colors=handTones;
    if(carpalWeights!=null){
     Array.Copy(carpalWeights,weights,weights.Length);
     mesh.normals=fittedHandNormals;
    }
    return;
   }
   var source=Resources.Load<TextAsset>("NajinPlayer/HandTone");
   if(!source)return;
   var raw=source.bytes;
   if(raw.Length!=12+mesh.vertexCount||BitConverter.ToUInt32(raw,0)!=0x31444E48u||
      BitConverter.ToInt32(raw,4)!=mesh.vertexCount){Debug.LogWarning("HandTone count mismatch");return;}
   uint signature=2166136261u;
   void Add(float x)=>signature=unchecked((signature^(uint)Mathf.RoundToInt(x*100000f))*16777619u);
   foreach(var p in mesh.vertices){Add(p.x);Add(p.y);Add(p.z);}
   if(signature!=BitConverter.ToUInt32(raw,8)){Debug.LogWarning("HandTone bind order mismatch");return;}
   var paint=mesh.colors;
   var detail=Resources.Load<TextAsset>("NajinPlayer/HandDetail")?.bytes;
   if(detail==null||detail.Length!=12+4*paint.Length||BitConverter.ToUInt32(detail,0)!=0x31444A4Eu||
      BitConverter.ToInt32(detail,4)!=paint.Length||BitConverter.ToUInt32(detail,8)!=signature){
    Debug.LogWarning("HandDetail bind order mismatch");detail=null;
   }
   for(int i=0;i<paint.Length;i++){
    float t=raw[12+i]/255f;
    if(detail!=null){
     int j=12+i*4;
     float nail=detail[j]/255f,edge=detail[j+1]/255f,fold=detail[j+2]/255f,crease=detail[j+3]/255f;
     // A matte warm nail bed, paler free margin and short flexion folds.
     var skin=paint[i]*new Color(1-.072f*fold-.052f*crease,1-.176f*fold-.094f*crease,1-.175f*fold-.112f*crease,1);
     skin=Color.Lerp(skin,skin*new Color(.97f,.872f,.906f,1),nail);
     skin=Color.Lerp(skin,new Color(1,.948f,.87f,1),edge*.63f);
     skin.a=1-nail;paint[i]=skin;
    }
    paint[i]*=new Color(1-.095f*t*t,1-.215f*t,1-.234f*t,1);
   }
   FinishCarpals(mesh,weights,signature);
   handTones=paint;
   mesh.colors=paint;
  }
  // Meshes 1 and 15 share the cervical weights but arrive with independent
  // colours and normals. Match both only between the collar and the jaw.
  static void BlendNeck(Mesh mesh){
   var points=mesh.vertices;var normals=mesh.normals;var skin=mesh.colors;
   for(int i=0;i<points.Length;i++){
    var p=points[i];
    if(p.y<=1.257f||Mathf.Abs(p.x)>=.061f)continue;
    float up=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.257f,1.316f,p.y));
    float weight=up*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.042f,.061f,Mathf.Abs(p.x))));
    float z=Mathf.Lerp(.041f,.016f,up);
    var radial=new Vector3(p.x,.004f,p.z-z);
    if(radial.sqrMagnitude>.00002f)
     normals[i]=Vector3.Slerp(normals[i],radial.normalized,.58f*weight*
      (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.318f,1.333f,p.y))));
    var tint=Color.Lerp(new Color(.949f,.776f,.657f),new Color(.876f,.648f,.539f),up);
    skin[i]=Color.Lerp(skin[i],tint,.84f*weight);
    // The upper rim overlaps the atlas from 1.336 to 1.345 m. Its source
    // normals already match the head there. Keep the original median tint
    // under the head edge, including during a deep turn.
    if(p.y>1.318f)skin[i]=Color.Lerp(skin[i],new Color(.885f,.662f,.551f),
     Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.318f,1.333f,p.y)));
   }
   mesh.colors=skin;mesh.normals=normals;
  }
  // The skinned position changes every frame; wet fabric, marks and grit
  // need a material coordinate which follows the same thread of cloth.
  // A positive x bias distinguishes this from an absent TEXCOORD3 channel.
  internal static Vector3 ClothAnchor(Vector3 p)=>new(3+p.x+.63f*p.z,p.y-.84f*p.z,p.y*ValleyNajin.ChildScale);
  static void BindClothAnchors(Mesh mesh){
   using var a=UnityEngine.Pool.ListPool<Vector3>.Get(out var points);
   using var b=UnityEngine.Pool.ListPool<Vector3>.Get(out var anchors);
   mesh.GetVertices(points);
   if(anchors.Capacity<points.Count)anchors.Capacity=points.Count;
   for(int i=0;i<points.Count;i++)anchors.Add(ClothAnchor(points[i]));
   mesh.SetUVs(3,anchors);
  }
  // Shared authoring data from tools/unity/najin_thigh.py. Look21 has a
  // deep inward turn on the medial side of both thighs. Refit just those
  // sections on the local clone, retaining the outer knee seam and pigment.
  static byte[] thighFit;
  static void FitThigh(Mesh mesh,Vector3[] leg,BoneWeight[] weights){
   thighFit??=Resources.Load<TextAsset>("NajinPlayer/ThighFit").bytes;
   using var input=new System.IO.BinaryReader(new System.IO.MemoryStream(thighFit,false));
   var indices=mesh.triangles;
   if(input.ReadInt32()!=0x3254474E||input.ReadInt32()!=leg.Length||input.ReadInt32()!=indices.Length/3)
    throw new System.IO.InvalidDataException("ThighFit bind mesh mismatch");
   int count=input.ReadInt32(),moved=input.ReadInt32(),faces=input.ReadInt32();
   if(moved<=0||moved>=count||count>leg.Length||faces<=0||faces>indices.Length/3||
      thighFit.Length!=24+count*20+faces*6)
    throw new System.IO.InvalidDataException("ThighFit size mismatch");
   var normals=mesh.normals;
   var inside=new bool[leg.Length];
   for(int i=0;i<count;i++){
    int v=input.ReadUInt16();
    leg[v]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
    normals[v]=new Vector3(input.ReadInt16(),input.ReadInt16(),input.ReadInt16()).normalized;
    // The final entries share their position with the lower leg. Its
    // three-joint transition is applied to all points near the knee below.
    if(i>=moved)continue;
    inside[v]=true;
    weights[v]=new BoneWeight{boneIndex0=leg[v].x<0?7:9,weight0=1};
   }
   // Find the original faces by vertex membership. Importers can reorder
   // triangles. The patch already uses Unity winding and covers both legs.
   for(int i=0;i<indices.Length;i+=3){
    if(!inside[indices[i]]&&!inside[indices[i+1]]&&!inside[indices[i+2]])continue;
    indices[i]=input.ReadUInt16();indices[i+1]=input.ReadUInt16();indices[i+2]=input.ReadUInt16();
   }
   if(input.BaseStream.Position!=thighFit.Length)
    throw new System.IO.InvalidDataException("ThighFit topology mismatch");
   mesh.vertices=leg;mesh.normals=normals;mesh.triangles=indices;
  }
  internal static void Surface(Transform node,int id,Transform[] bones,Joint[] bind,List<Mesh> owned,bool fieldRig=false){
   Load();
   bool sleeve=bind==data.rig && (id==8||id==9||id==32||id==33);
   var cloth=sleeve?Resources.LoadAll<Mesh>("NajinPlayer/Sleeves21"):null;
   var source=sleeve?Array.Find(cloth,m=>m.name==$"ValleyMesh-{id}-52"):meshes[id];
   var mesh=UnityEngine.Object.Instantiate(source);owned.Add(mesh);
   int crownEnd=0;
   if(sleeve&&id is 8 or 9){
    FinishCuff(mesh,Point(bind[id==8?3:5].at));
    crownEnd=mesh.vertexCount;
    // Only a full shirt has an armhole. The view arms have no torso
    // and their clavicle is not part of the first-person pose.
    if(!bones[0].parent.GetComponent<ValleyNajinViewArm>()){
     var inset=Array.Find(cloth,m=>m.name==$"ValleyMesh-{id+26}-52");
     if(inset){
      // One skin and one draw for the complete short sleeve.
      var joined=new Mesh{name=mesh.name};
      joined.CombineMeshes(new[]{new CombineInstance{mesh=mesh},new CombineInstance{mesh=inset}},true,false);
      owned.Remove(mesh);UnityEngine.Object.Destroy(mesh);mesh=joined;owned.Add(mesh);
     }
    }
   }
   var weights=new BoneWeight[mesh.vertexCount];
   if(sleeve){
    var arm=new BoneWeight{boneIndex0=id==8?3:id==9?5:id==32?7:9,weight0=1};
    var lining=new BoneWeight{boneIndex0=id==8?17:18,weight0=1};
    for(int v=0;v<weights.Length;v++)weights[v]=crownEnd>0&&v>=crownEnd?lining:arm;
   }else{
    var s=skins[id];var jb=Convert.FromBase64String(s.joints);var wb=Convert.FromBase64String(s.weights);
    var jj=new ushort[jb.Length/2];var ww=new float[wb.Length/4];
    Buffer.BlockCopy(jb,0,jj,0,jb.Length);Buffer.BlockCopy(wb,0,ww,0,wb.Length);
    for(int v=0;v<weights.Length;v++){int k=v*4;weights[v]=new BoneWeight{
     boneIndex0=jj[k],boneIndex1=jj[k+1],boneIndex2=jj[k+2],boneIndex3=jj[k+3],
     weight0=ww[k],weight1=ww[k+1],weight2=ww[k+2],weight3=ww[k+3]};}
    if(bind==data.rig||id==6)ApplyLook(mesh,id,weights,fieldRig);
    if(bind==data.handRig&&id==6)FinishPalm(mesh,weights);
    if(bind==data.rig&&id==0){
     // The 90 mm two-bone transition collapsed the back of the knee
     // on a sprint. Share the turn with the existing halfway joint,
     // which follows the live flexion, including the bicycle stroke.
     var leg=mesh.vertices;
     FitThigh(mesh,leg,weights);
     var tone=fieldRig?mesh.colors:null;
     var leftKnee=Point(bind[8].at);var rightKnee=Point(bind[10].at);
     var kneeY=leftKnee.y;
     const float blend=.120f;
     for(int i=0;i<leg.Length;i++){
      float offset=leg[i].y-kneeY;
      if(Mathf.Abs(offset)>=blend)continue;
      int thigh=leg[i].x<0?7:9,volume=thigh==7?29:30;
      if(tone!=null&&tone.Length==leg.Length){
       // A small, feathered tint on the front of the kneecap. Use bind
       // space so the colour stays attached during pedalling and crouches.
       var v=leg[i]-(thigh==7?leftKnee:rightKnee);
       float front=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.004f,.036f,v.z));
       float area=v.x*v.x/(.048f*.048f)+v.y*v.y/(.062f*.062f);
       float bloom=front*(1-Mathf.SmoothStep(0,1,area));
       tone[i]*=new Color(1+.009f*bloom,1-.023f*bloom,1-.034f*bloom,1);
      }
      int near=offset>0?thigh:thigh+1,far=offset>0?thigh+1:thigh;
      float mid=Mathf.SmoothStep(0,1,.5f-Mathf.Abs(offset)/(2*blend));
      float main=1-1.5f*mid;
      weights[i]=new BoneWeight{
       boneIndex0=main>=mid?near:volume,weight0=Mathf.Max(main,mid),
       boneIndex1=main>=mid?volume:near,weight1=Mathf.Min(main,mid),
       boneIndex2=far,weight2=.5f*mid};
     }
     if(tone!=null&&tone.Length==leg.Length)mesh.colors=tone;
    }
    if(bind==data.rig&&id==13){
     // The top 20 mm overlaps the rigid hair tie on the skull. Independent
     // motion there opens a gap and exposes the inside when the head turns.
     // Limit this to bind setup: the remaining links still follow StepHair.
     var tail=mesh.vertices;
     var strand=mesh.colors;
     float tie=Point(bind[11].at).y-.022f;
     float release=Point(bind[13].at).y+.082f;
     for(int v=0;v<tail.Length;v++){
      if(tail[v].y<=release)continue;
      float pin=Mathf.SmoothStep(0,1,Mathf.InverseLerp(release,tie,tail[v].y));
      // The short root on the face atlas has a warmer chestnut finish
      // than the vertex-painted tail. Feather the same tint into its
      // original strands, following bind height as the hair swings.
      if(strand.Length==tail.Length){
       strand[v].r*=1+.23f*pin;
       strand[v].g*=1+.17f*pin;
       strand[v].b*=1+.13f*pin;
      }
      var w=weights[v];
      if(pin>=1){weights[v]=new BoneWeight{boneIndex0=2,weight0=1};continue;}
      w.weight0*=1-pin;w.weight1*=1-pin;
      if(pin>=w.weight0){
       w.boneIndex2=w.boneIndex1;w.weight2=w.weight1;
       w.boneIndex1=w.boneIndex0;w.weight1=w.weight0;
       w.boneIndex0=2;w.weight0=pin;
      }else if(pin>w.weight1){
       w.boneIndex2=w.boneIndex1;w.weight2=w.weight1;
       w.boneIndex1=2;w.weight1=pin;
      }else{w.boneIndex2=2;w.weight2=pin;}
      weights[v]=w;
     }
     if(strand.Length==tail.Length)mesh.colors=strand;
    }
    if(bind==data.rig&&id==7){
     // Keep a little fabric over the waistband when the chest pitches
     // over the handlebars, without lowering the shoulder or collar.
     var skirt=mesh.vertices;
     for(int i=0;i<skirt.Length;i++){
      float hold=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.869f,.957f,skirt[i].y));
      skirt[i].y-=.033f*hold;
      // The loose side seam needs room for both the belt and crosswind.
      skirt[i].x*=1+.041f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.886f,.965f,skirt[i].y)));
      // Anchor the back hem to the belt. Bending over the handlebars
      // otherwise pulls the rear of the shirt through the shorts.
      var w=weights[i];
      if(skirt[i].y>=.98f||skirt[i].z>=.097f||w.weight2>0||
         !(w.boneIndex0==15&&w.boneIndex1==0||w.boneIndex0==0&&w.boneIndex1==15))continue;
      float back=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.021f,.097f,skirt[i].z));
      float hem=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.877f,.98f,skirt[i].y));
      float lumbar=(w.boneIndex0==15?w.weight0:w.weight1)*(1-.87f*back*hem);
      weights[i]=new BoneWeight{
       boneIndex0=lumbar>.5f?15:0,boneIndex1=lumbar>.5f?0:15,
       weight0=Mathf.Max(lumbar,1-lumbar),weight1=Mathf.Min(lumbar,1-lumbar)};
     }
     mesh.vertices=skirt;
    }
    if(bind==data.rig&&id==10){
     // Taper only the waistband under the shirt. Keep the bottom hem
     // and leg contours in register with their inner cloth rings.
     var waistband=mesh.vertices;
     for(int i=0;i<waistband.Length;i++)
      waistband[i].x*=1-.068f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.779f,.843f,waistband[i].y));
     mesh.vertices=waistband;
     EaseShorts(mesh,waistband,weights);
    }
    if(bind==data.rig&&id is 1 or 7)FitArmhole(mesh,id);
    if(bind==data.rig&&id is 1 or 15)BlendNeck(mesh);
    if(bind==data.rig&&id==1){
     // Follow the shirt's clavicle binding under the armhole. Retain the
     // neck transition and the existing hip weights outside the chest band.
     var points=mesh.vertices;
     for(int v=0;v<points.Length;v++){
      var p=points[v];
      if(p.y<1.02f||p.y>=1.256f)continue;
      float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.02f,1.11f,p.y))
             *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.218f,1.256f,p.y)));
      int shoulderBone=p.x<0?17:18;
      if(LowerChestRow(weights[v],p.y)){
       var follow=new BoneWeight{boneIndex0=shoulderBone,weight0=1};
       weights[v]=ChestWeights(weights[v],follow,p.y);
      }else if(p.y>1.218f){
       // The first fixed ring at 1.256 m is bound to the cervical bone.
       // Ease the shoulder's share into that same bone, not the chest
       // below it. Both sides of this strip now agree at the endpoints.
       weights[v]=w>=.5f?new BoneWeight{boneIndex0=shoulderBone,boneIndex1=16,weight0=w,weight1=1-w}:
        new BoneWeight{boneIndex0=16,boneIndex1=shoulderBone,weight0=1-w,weight1=w};
      }else weights[v]=new BoneWeight{boneIndex0=shoulderBone,boneIndex1=1,weight0=w,weight1=1-w};
     }
    }
    // Keep the authored arm volume through the cuff. Only trim the shoulder
    // where it would break through the cloth, preserving the wrist corrections.
    if(bind==data.rig&&id>=2&&id<=5){
     int upper=id==2||id==4?3:5;
     var baseAt=Point(bind[upper].at);
     var axis=(Point(bind[upper+1].at)-baseAt).normalized;
     var delta=source.vertices;
     var fitted=mesh.vertices;
     var bend=Point(bind[upper+1].at);
     int twist=upper==3?23:24;
     var downArm=(axis+(Point(bind[twist].at)-bend).normalized).normalized;
     for(int v=0;v<delta.Length;v++){
      var skin=Vector3.Lerp(fitted[v],delta[v],Mathf.InverseLerp(1.073f,1.093f,delta[v].y));
      float along=Vector3.Dot(skin-baseAt,axis);
      var centre=baseAt+axis*along;
      var radius=Mathf.Lerp(.018f,.038f,Mathf.InverseLerp(-.061f,-.026f,along));
      var inside=centre+Vector3.ClampMagnitude(skin-centre,radius);
      fitted[v]=Vector3.Lerp(inside,skin,Mathf.InverseLerp(.098f,.125f,along));
      // Hide the pointed seam allowance inside the deltoid while leaving
      // the distal upper arm, elbow and hand weights unchanged.
      if(id==2||id==3){
       float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.009f,.042f,along));
       skin=Vector3.Lerp(baseAt+Vector3.ClampMagnitude(skin-baseAt,.022f),skin,blend);
       // The cap swings with the humerus. Keep the proximal skin under
       // that cap even while the tucked sleeve pitches back on a sprint.
       // The bare-shoulder morph below still ends at the authored pose.
       float dome=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.044f,.016f,along));
       fitted[v]=Vector3.Lerp(fitted[v],baseAt,.49f*dome);
      }
      // Both mesh halves must use the same bend plane at the elbow seam.
      float axial=Vector3.Dot(fitted[v]-bend,downArm);
      // A narrow transition folds the inside of the elbow through itself
      // at sprint flexion. Distribute the half-angle bone across both sides.
      const float bendWidth=.080f;
      if(Mathf.Abs(axial)<bendWidth){
       // Ease the outside of the elbow into the long bones earlier.
       // Retain a flat derivative at the midpoint and both outer seams.
       float distance=Mathf.Abs(axial)/bendWidth;
       float release=Mathf.SmoothStep(0,1,Mathf.Min(distance/.16f,1));
       float middle=(1-distance)*(1-distance)*(1+(2-.5f*release)*distance);
       weights[v]=new BoneWeight{boneIndex0=upper==3?27:28,boneIndex1=axial<0?upper:upper+1,
         weight0=middle,weight1=1-middle};
      }
      delta[v]=skin-fitted[v];
     }
     mesh.vertices=fitted;
     mesh.RecalculateNormals();
     // The sleeveless blend changes the shoulder curvature. Retaining the
     // fitted sleeve normals leaves a dark band in glancing light.
     var restNormals=mesh.normals;
     var exposed=new Vector3[fitted.Length];
     for(int v=0;v<exposed.Length;v++)exposed[v]=fitted[v]+delta[v];
     mesh.vertices=exposed;
     mesh.RecalculateNormals();
     var normalDelta=mesh.normals;
     // Forearm 4/5 in the original double-sided skin have an inside-out
     // winding. Check the imported bind frame so a corrected asset also
     // works. Match the hand and cap lighting before smoothing the elbow.
     if(id is 4 or 5){
      int votes=0;
      var shaft=(Point(bind[twist].at)-bend).normalized;
      for(int k=0;k<fitted.Length;k+=37){
       var d=fitted[k]-bend;
       float span=Vector3.Dot(d,shaft);
       if(span<.065f||span>.148f)continue;
       float dot=Vector3.Dot(d-shaft*span,restNormals[k]);
       votes+=dot<-.006f?-1:dot>.006f?1:0;
      }
      if(votes<0)for(int k=0;k<fitted.Length;k++){
       restNormals[k]=-restNormals[k];
       normalDelta[k]=-normalDelta[k];
      }
     }
     for(int v=0;v<normalDelta.Length;v++){
      var offset=exposed[v]-baseAt;
      float along=Vector3.Dot(offset,axis);
      var radial=offset-axis*along;
      float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.036f,.084f,along));
      if(radial.sqrMagnitude>.000001f&&along>0)
       normalDelta[v]=Vector3.Slerp(normalDelta[v],radial.normalized,.82f*blend);
      var atJoint=fitted[v]-bend;
      float alongJoint=Vector3.Dot(atJoint,downArm);
      var outward=atJoint-downArm*alongJoint;
      if(outward.sqrMagnitude>.00015f&&Mathf.Abs(alongJoint)<.047f){
       float soften=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.006f,.047f,Mathf.Abs(alongJoint)));
       restNormals[v]=Vector3.Slerp(restNormals[v],outward.normalized,soften);
       normalDelta[v]=Vector3.Slerp(normalDelta[v],outward.normalized,soften);
      }
      normalDelta[v]-=restNormals[v];
     }
     mesh.vertices=fitted;
     mesh.normals=restNormals;
     mesh.AddBlendShapeFrame("Uncovered shoulder",100,delta,normalDelta,null);
    }
   }
   if(bind==data.rig&&(id is >=0 and <=12 or 32 or 33))BindClothAnchors(mesh);
   mesh.boneWeights=weights;var bp=new Matrix4x4[bind.Length];
   for(int i=0;i<bp.Length;i++)bp[i]=Matrix4x4.Translate(-Point(bind[i].at));mesh.bindposes=bp;
   if(bind==data.rig&&id is 2 or 3)node.name=id==2?"Left shoulder skin":"Right shoulder skin";
   var r=node.gameObject.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=mesh;r.bones=bones;r.rootBone=bones[0].parent;
   r.quality=SkinQuality.Bone4;r.updateWhenOffscreen=true;r.localBounds=new Bounds(new Vector3(0,.75f,0),Vector3.one*4);
   if(source.name.EndsWith("-62",StringComparison.Ordinal)){
    var map=data.faceMap;var points=mesh.vertices;var overlay=new List<Vector3>(points.Length);
    foreach(var p in points)overlay.Add(new Vector3(p.x*map[0]+map[2],1-(p.y*map[1]+map[3]),Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,-.02f,p.z))));
    mesh.SetUVs(1,overlay);
    if(!face22){
     face22=new Material(Resources.Load<Shader>("NajinPlayer/Face22"));
     face22.SetTexture("_BaseMap",Resources.Load<Texture2D>("NajinPlayer/Base22"));
     var clear=Resources.Load<Texture2D>("NazinFace/clear");
     face22.SetTexture("_EyesTex",clear);
     face22.SetTexture("_BrowsTex",clear);
     face22.SetTexture("_MouthTex",clear);
    }
    r.sharedMaterial=face22;r.shadowCastingMode=ShadowCastingMode.Off;
    node.gameObject.AddComponent<NazinFaceStampController>().Bind(r);
    return;
   }
   if(!bodyLight){
    bodyLight=new Material(ValleyYunmi.Colour){name="Najin lit body"};
    bodyLight.SetFloat("_DirectionalShade",1);
    drawingLight=new Material(ValleyYunmi.Drawing){name="Najin lit drawing"};
    drawingLight.SetFloat("_DirectionalShade",.68f);
    // Fabric already has a stitched edge. Strong grazing-angle ink on
    // individual folds produces subpixel black dashes around the neck.
    clothLight=new Material(bodyLight){name="Najin soft stitched fabric"};
    clothLight.SetFloat("_Contour",.13f);
    handLight=new Material(bodyLight){name="Najin soft hand and forearm"};
    handLight.SetFloat("_Contour",0);
    handLight.SetFloat("_ArmSkin",1);
    handLight.SetFloat("_DirectionalShade",.74f);
    legLight=new Material(bodyLight){name="Najin exposed legs"};
    legLight.SetFloat("_ArmSkin",2);
   }
   // Only the world body owns this silhouette. The view arms also
   // use the main skeleton, so the binding alone cannot distinguish them.
   bool casts=fieldRig&&bind==data.rig&&(id is 0 or 4 or 5 or >=7 and <=13);
   r.shadowCastingMode=casts?ShadowCastingMode.On:ShadowCastingMode.Off;
   bool exposedHand=bind==data.handRig||(bind==data.rig&&id is 2 or 3)||node.parent.name is "Najin arm_left" or "Najin arm_right";
   if(exposedHand)SmoothSkinSeams(mesh);
   bool fineEdge=bind==data.rig&&(id is 7 or 8 or 9 or 10 or 15 or 32 or 33);
   bool exposedLeg=fieldRig&&bind==data.rig&&id==0;
   r.sharedMaterial=exposedHand?handLight:exposedLeg?legLight:fineEdge?clothLight:source.name.EndsWith("-54",StringComparison.Ordinal)?drawingLight:bodyLight;
   if(bind==data.rig&&id is 11 or 12)IndexFit.SplitFootwear(r,mesh);
   if(bind==data.rig&&id is 7 or 8 or 9 or 10 or 32 or 33){
    var verts=mesh.vertices;var sweep=new Vector3[verts.Length];var cross=new Vector3[verts.Length];
    float hem=mesh.bounds.min.y;
    for(int j=0;j<verts.Length;j++){
     var p=verts[j];float sign=p.x<0?-1:1;
     float free=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.008f,id==7?.117f:.076f,p.y-hem));
     bool collar=id==7&&Mathf.Abs(p.x)<.105f&&p.y>1.15f;
     if(collar)free=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.15f,1.235f,p.y))*.38f;
     float fold=.84f+.16f*Mathf.Cos(p.x*61+p.z*48);
     float travel=free*fold*(id==7?.012f:id==10||id>=32?.009f:.013f);
     sweep[j]=new Vector3(sign*.22f,.29f,-1)*travel;
     cross[j]=new Vector3(.81f,sign*.25f,0)*travel;
    }
    mesh.AddBlendShapeFrame("Fabric trail",100,sweep,null,null);
    mesh.AddBlendShapeFrame("Fabric lateral",100,cross,null,null);
    if(id==10)HipFolds(mesh,verts);
   }
  }
  // The source has separate vertices on UV seams. Share their normals and
  // bone weights only on the exposed skin pieces.
  static void SmoothSkinSeams(Mesh mesh){
   var vertices=mesh.vertices;var normals=mesh.normals;var weights=mesh.boneWeights;
   var groups=new Dictionary<Vector3Int,List<int>>();
   for(int i=0;i<vertices.Length;i++){
    var key=Vector3Int.RoundToInt(vertices[i]*100000);
    if(!groups.TryGetValue(key,out var list))groups[key]=list=new();
    list.Add(i);
   }
   foreach(var list in groups.Values){
    if(list.Count<2)continue;
    var normal=Vector3.zero;
    var influences=new Dictionary<int,float>();
    foreach(int i in list){
     normal+=normals[i];var w=weights[i];
     Add(w.boneIndex0,w.weight0);Add(w.boneIndex1,w.weight1);
     Add(w.boneIndex2,w.weight2);Add(w.boneIndex3,w.weight3);
    }
    void Add(int bone,float value){
     if(value>0)influences[bone]=influences.GetValueOrDefault(bone)+value;
    }
    var ordered=new List<KeyValuePair<int,float>>(influences);
    ordered.Sort((a,b)=>b.Value.CompareTo(a.Value));
    int count=Mathf.Min(4,ordered.Count);
    float sum=0;for(int i=0;i<count;i++)sum+=ordered[i].Value;
    var blend=new BoneWeight();
    if(count>0){blend.boneIndex0=ordered[0].Key;blend.weight0=ordered[0].Value/sum;}
    if(count>1){blend.boneIndex1=ordered[1].Key;blend.weight1=ordered[1].Value/sum;}
    if(count>2){blend.boneIndex2=ordered[2].Key;blend.weight2=ordered[2].Value/sum;}
    if(count>3){blend.boneIndex3=ordered[3].Key;blend.weight3=ordered[3].Value/sum;}
    foreach(int i in list){if(normal.sqrMagnitude>.01f)normals[i]=normal.normalized;if(count>0)weights[i]=blend;}
   }
   mesh.normals=normals;mesh.boneWeights=weights;
  }
  // A single cached shadow shell follows the skull even when the face
  // overlay is hidden by the first-person camera. Each horizontal ring
  // encloses the authored head in twenty directions. Skip the narrow
  // hanging locks below the jaw and close the underside inside the collar.
  static Mesh headCaster;
  internal static Renderer HeadCaster(Transform skull,Mesh original){
   if(!headCaster){
    const int rows=12,sides=20;
    var vertices=original.vertices;
    var pivot=Point(data.rig[2].at);
    float low=pivot.y-.015f,top=low;
    foreach(var p in vertices)top=Mathf.Max(top,p.y);
    if(top<=low)return null;
    float angle=2*Mathf.PI/sides;
    float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
    var axes=new Vector3[sides];
    var extent=new float[rows*sides];
    for(int i=0;i<sides;i++)axes[i]=new Vector3(Mathf.Sin(i*angle),0,Mathf.Cos(i*angle));
    foreach(var p in vertices){
     if(p.y<low)continue;
     int row=Mathf.Min(rows-1,(int)((p.y-low)*rows/(top-low)));
     float x=p.x-pivot.x,z=p.z-pivot.z;
     int start=row*sides;
     for(int i=0;i<sides;i++){
      float reach=x*axes[i].x+z*axes[i].z;
      if(extent[start+i]<reach)extent[start+i]=reach;
     }
    }
    var shell=new Vector3[rows*sides+2];
    var triangles=new int[rows*sides*6];
    // A 1 mm bevel keeps lines meeting at the same source vertex from
    // making a collapsed edge at the tip of a lock.
    for(int i=0;i<extent.Length;i++)extent[i]+=.001f;
    int collar=rows*sides,crown=collar+1,write=0;
    shell[collar]=Point(data.rig[16].at)-pivot-Vector3.up*.034f;
    shell[crown]=Vector3.up*(top-pivot.y);
    void Tri(int a,int b,int d){
     triangles[write++]=a;triangles[write++]=b;triangles[write++]=d;
    }
    for(int row=0;row<rows;row++){
     float y=Mathf.Lerp(low,top,(row+.5f)/rows)-pivot.y;
     for(int i=0;i<sides;i++){
      int a=row*sides+i,b=row*sides+(i+1)%sides;
      // Intersect adjacent support lines in the horizontal plane.
      var axis=axes[i];
      var across=new Vector3(axis.z,0,-axis.x);
      var v=axis*extent[a]+across*((extent[b]-c*extent[a])/s);
      shell[a]=v+Vector3.up*y;
      if(row==0)Tri(collar,b,a);
      if(row<rows-1){
       Tri(a,b,a+sides);
       Tri(b,b+sides,a+sides);
      }else Tri(crown,a,b);
     }
    }
    headCaster=new Mesh{name="Najin head shadow"};
    headCaster.vertices=shell;
    headCaster.triangles=triangles;
    headCaster.RecalculateNormals();
    headCaster.RecalculateBounds();
   }
   var node=new GameObject("Najin head shadow");
   node.layer=skull.gameObject.layer;
   node.transform.SetParent(skull,false);
   node.AddComponent<MeshFilter>().sharedMesh=headCaster;
   var caster=node.AddComponent<MeshRenderer>();
   caster.sharedMaterial=bodyLight;
   caster.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
   caster.receiveShadows=false;
   return caster;
  }
  internal static Transform Part(string name,Transform parent,Transform[] bones,List<Mesh> owned,bool hand=false,bool fieldRig=false){
   Load();var root=new GameObject("Najin "+name).transform;root.SetParent(parent,false);
   foreach(var p in data.parts)if(p.name==name)foreach(int id in p.meshes){
    var node=new GameObject("Canonical surface").transform;node.SetParent(root,false);
    Surface(node,id,bones,hand?data.handRig:data.rig,owned,fieldRig);
   }
   return root;
  }
  internal static Transform Hand(Transform frame,List<Mesh> owned){
   var model=new GameObject("Najin canonical articulated hand").transform;model.SetParent(frame,false);
   var bones=Bones(model,Data.handRig,true);Part("hand",model,bones,owned,true);return model;
  }
 }

 [DefaultExecutionOrder(200)]
 public sealed partial class ValleyNajin : MonoBehaviour
 {
  internal ValleyYunmi owner;
  ValleyBicycle previousBike;
  SkinnedMeshRenderer sideHair;
  readonly Collider[] sideHairHits=new Collider[12];
  float floorRoll,kneel;
  // Both rigs keep their authored proportions. Only pose and contact targets change in vehicles.
  // Review-only A/B comparison. Normal play always uses the running track.
  internal static bool OldRunTrack;
  static readonly bool priorUphill=Array.IndexOf(Environment.GetCommandLineArgs(),"--stride-rise-198")>=0;
  internal const float ChildScale=.60f;
  internal const float WalkReach=.333f;
  internal const float PatrolScale=.795f*ChildScale;
  internal float ActorScale=>root?root.lossyScale.y:0;
  internal Transform FieldBody=>root;
  internal bool ReviewDrivingSleeves(int profile){
   bool ok=true;
   var fitted=root.Find("Patrol arms");
   for(int i=0;i<2;i++){
    var socket=i==0?player.hands.CurrentLeft:player.hands.CurrentRight;
    var elbow=bones[4+2*i].position;
    float gap=socket!=null?Vector3.Distance(2*bones[23+i].position-elbow,socket.frame.position):float.PositiveInfinity;
    bool visible=false;
    bool Shows(Transform part){
     if(!part||!part.gameObject.activeInHierarchy)return false;
     foreach(var r in part.GetComponentsInChildren<Renderer>())
      if(r.enabled&&!r.forceRenderingOff)return true;
     return false;
    }
    if(FieldUniform.Role==FieldRole.Najin)visible=Shows(freeUpper[i])&&Shows(parts[i==0?"arm_left":"arm_right"]);
    else if(fitted&&fitted.TryGetComponent<ValleyUniformArms>(out var kit)){
     var top=kit.links[i*3];var lower=kit.links[i*3+1];
     visible=Shows(top)&&Shows(lower);
     gap=Mathf.Max(gap,Vector3.Distance(lower.position,elbow));
    }
    bool pass=CabinJoin(i,profile)&&visible&&gap<.009f;
    Debug.Log($"SCOUT ARM profile={profile} side={i} visible={visible} wristAxisMm={1000*gap:F3} pass={pass}");
    ok&=pass;
   }
   return ok;
  }
  internal void ShoeRoots(out Transform left,out Transform right){
   parts.TryGetValue("shoe_left",out left);
   parts.TryGetValue("shoe_right",out right);
  }
  internal Transform[] LabJoints=>bones;
  internal Vector3? LabWind;
  internal bool LabHair=true,LabCloth=true;
  ValleyPlayer player;CharacterController controller;Transform root;Transform[] bones;
  readonly Transform[] freeUpper=new Transform[2];
  readonly Dictionary<string,Transform> parts=new();readonly List<Mesh> owned=new();
  readonly Dictionary<int,Vector3> planted=new();readonly Dictionary<int,bool> stance=new();
  bool brakeLeft,wasBraking;
  Vector3 last,worldVelocity,moveDirection=Vector3.forward;float strideMix,waterBlend,diveBlend,swimPitch,gaitBlend,phase,phaseRate,age,crouch,prone,seat,speed;
  readonly HashSet<int> releasedFoot=new();
  public Transform[] Joints=>bones;
  public ValleyCycleAnatomy.Frame BicycleAnatomy {get;private set;}
  ValleyRiderReach riderReach;
  public string Pose {get;private set;}="standing";
  public float MaxSegmentError {get;private set;}
  internal Vector3 ReviewAnkle(int side)=>bones[side<0?19:20].position;
  internal float ReviewPhase=>phase;
  internal float ReviewReach(bool left){
   var hand=left?player.hands.CurrentLeft:player.hands.CurrentRight;
   if(!hand.ContactActive)return -1;
   return Vector3.Distance(bones[left?3:5].position,hand.frame.position);
  }
  public float LeftFootTravel {get;private set;}
  public float RightFootTravel {get;private set;}
  public bool LeftContact=>player&&player.hands.CurrentLeft.ContactActive;
  internal NazinFaceStampController Face {get;private set;}
  internal bool FaceReviewOverride {get;set;}
  internal float? ReviewStepSeconds {get;set;}
  public bool RightContact=>player&&player.hands.CurrentRight.ContactActive;
  static Vector3 Rest(int i)=>ValleyNajinAssets.Point(ValleyNajinAssets.Data.rig[i].at);
  void Start(){
   player=GetComponent<ValleyPlayer>();controller=GetComponent<CharacterController>();last=transform.position;
   root=new GameObject("Kang Najin - shared first and third person body").transform;
   root.localScale=Vector3.one*ChildScale;
   bones=ValleyNajinAssets.Bones(root,ValleyNajinAssets.Data.rig);
   foreach(string n in new[]{"body","arm_left","arm_right","shirt","sleeve_left","sleeve_right","shorts","shoe_left","shoe_right","ponytail","head"})
    parts[n]=ValleyNajinAssets.Part(n,root,bones,owned,fieldRig:true);
   for(int k=0;k<2;k++){
    freeUpper[k]=ValleyNajinViewArm.UpperSkin(root,k==0?-1:1,bones,owned);
    freeUpper[k].gameObject.SetActive(false);
   }
   foreach(int id in new[]{32,33}){
    var hem=new GameObject("Shorts inner hem").transform;
    hem.SetParent(parts["shorts"],false);
    ValleyNajinAssets.Surface(hem,id,bones,ValleyNajinAssets.Data.rig,owned);
   }
   if(ValleyNajinAssets.Data.faceMap?.Length==4)ValleyNajinAssets.Part("neck_join21",parts["head"],bones,owned);
   torsoSurfaces=parts["body"].GetComponentsInChildren<SkinnedMeshRenderer>(true);
   Face=root.GetComponentInChildren<NazinFaceStampController>(true);
   if(Face)Face.PrepareFieldExpressions();
   sideHair=parts["head"].GetComponentInChildren<SkinnedMeshRenderer>(true);
   if(sideHair)headShadow=ValleyNajinAssets.HeadCaster(bones[2],sideHair.sharedMesh);
   breeze=FindAnyObjectByType<ValleySummerAmbience>();priorYaw=transform.eulerAngles.y;
   FitLayers();
   Redress();
   PoseBody(0);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--bake-on-impact")<0){
    int largest=0;
    foreach(var surface in FallSurfaces()){
     var data=ValleyRiderRagdoll.SurfaceFit.Prepare(surface);
     if(data==null)continue;
     fallFits[surface]=data;
     largest=Mathf.Max(largest,data.ActivePoints);
    }
    fallPoints=new Vector3[largest];
   }
  }
  Renderer[] headwear;
  Renderer headShadow;
  readonly List<(SkinnedMeshRenderer surface,int trail,int lateral,float side,bool sleeve,bool leg)> hems=new();
  readonly List<Transform> innerBody=new();
  ArmSurfaces armSurfaces;
  // The wardrobe and field actor share a deformation cage and a single
  // shoulder-to-wrist lighting frame, including during turntable rotation.
  internal sealed class ArmSurfaces {
   readonly Transform root;
   readonly Transform[] bones;
   readonly List<Mesh> owned;
   readonly Transform[] deltoid=new Transform[2];
   readonly Transform[][] shoulderGuide=new Transform[2][];
   readonly Renderer[] originalShoulder=new Renderer[2];
   static readonly float[] shoulderBind={-.060f,-.018f,.024f,.062f,.133f};
   SkinnedMeshRenderer BindShoulder(GameObject node,Mesh source,int side){
    var mesh=UnityEngine.Object.Instantiate(source);
    owned.Add(mesh);
    var guide=shoulderGuide[side]=new Transform[shoulderBind.Length];
    var bind=new Matrix4x4[guide.Length];
    for(int j=0;j<guide.Length;j++){
     guide[j]=new GameObject("Deltoid guide "+j).transform;
     guide[j].SetParent(node.transform,false);
     bind[j]=Matrix4x4.Translate(Vector3.down*shoulderBind[j]);
    }
    var points=mesh.vertices;
    var skin=new BoneWeight[points.Length];
    for(int v=0;v<points.Length;v++){
     float h=points[v].y;
     int j=0;
     while(j<guide.Length-2&&h>shoulderBind[j+1])j++;
     float w=Mathf.InverseLerp(shoulderBind[j],shoulderBind[j+1],h);
     skin[v]=new BoneWeight{boneIndex0=j,boneIndex1=j+1,weight0=1-w,weight1=w};
    }
    mesh.bindposes=bind;mesh.boneWeights=skin;
    var surface=node.AddComponent<SkinnedMeshRenderer>();
    surface.sharedMesh=mesh;surface.bones=guide;surface.rootBone=root;
    surface.localBounds=new Bounds(Vector3.up*1.15f,Vector3.one*1.8f);
    return surface;
   }
   readonly bool[] shoulderLit=new bool[2];
   readonly Renderer[][] shoulderSurfaces=new Renderer[2][];
   MaterialPropertyBlock shoulderLight;
   static readonly int ShoulderOrigin=Shader.PropertyToID("_ShoulderOrigin");
   static readonly int ShoulderAxis=Shader.PropertyToID("_ShoulderAxis");
   static readonly int ElbowDirection=Shader.PropertyToID("_ElbowDirection");
   void LightShoulder(int i,int joint,bool active){
    var start=bones[joint].position;
    FrameLight(shoulderSurfaces[i],shoulderLight,start,bones[joint+1].position,bones[i==0?23:24].position,active);
   }
   // Use a common radial normal on both sides of the upper-arm split
   // in the contact rig as well as the full body. Never clear wear or clipping.
   internal static void FrameLight(Renderer[] target,MaterialPropertyBlock block,Vector3 start,Vector3 elbow,Vector3 wrist,bool active){
    var axis=elbow-start;
    var origin=new Vector4(start.x,start.y,start.z,active?axis.magnitude:0);
    var lower=(wrist-elbow).normalized;
    var upper=axis.normalized;
    foreach(var surface in target){
     // Preserve each renderer's view clipping and surface state.
     surface.GetPropertyBlock(block);
     block.SetVector(ShoulderOrigin,origin);
     block.SetVector(ShoulderAxis,upper);
     block.SetVector(ElbowDirection,lower);
     surface.SetPropertyBlock(block);
    }
   }
   readonly Transform[] planted;
   internal ArmSurfaces(Transform root,Transform[] bones,List<Mesh> owned,Transform[] planted=null){
    this.planted=planted;
    this.root=root;this.bones=bones;this.owned=owned;
    // The shoulder bridge shares the upper arm's skin colour and follows
    // the clavicle without exposing the open proximal ring on raised arms.
    shoulderLight=new MaterialPropertyBlock();
    var shoulderMesh=Array.Find(Resources.LoadAll<Mesh>("NajinPlayer/Deltoid"),m=>m!=null);
    if(shoulderMesh)for(int i=0;i<2;i++){
     var node=new GameObject("Sleeveless deltoid");
     node.layer=root.gameObject.layer;
     var tr=deltoid[i]=node.transform;
     tr.SetParent(root,false);
     var surface=BindShoulder(node,shoulderMesh,i);
     var arm=root.Find(i==0?"Najin arm_left":"Najin arm_right").GetComponentsInChildren<SkinnedMeshRenderer>(true);
     surface.sharedMaterial=arm[0].sharedMaterial;
     surface.shadowCastingMode=ShadowCastingMode.Off;
     // The proximal patch is a child of the body, not the elbow mesh.
     var upper=root.Find("Najin body").Find(i==0?"Left shoulder skin":"Right shoulder skin");
     shoulderSurfaces[i]=new Renderer[arm.Length+(upper?2:1)+(planted!=null?1:0)];
     if(planted!=null)shoulderSurfaces[i][shoulderSurfaces[i].Length-1]=planted[i].GetComponent<SkinnedMeshRenderer>();
     if(upper)originalShoulder[i]=shoulderSurfaces[i][arm.Length+1]=upper.GetComponent<SkinnedMeshRenderer>();
     Array.Copy(arm,shoulderSurfaces[i],arm.Length);
     shoulderSurfaces[i][arm.Length]=surface;
    }
   }
   internal void Pose(bool plain,Vector3 hip,Quaternion torso){
    for(int i=0;i<2;i++){
     var deltoidPart=deltoid[i];if(!deltoidPart)continue;
     bool show=plain&&IndexFit.Clothes[1]!=0;
     // A short sleeve hides only the top of the arm. Keep both elbow surfaces
     // in the same lighting frame even when the deltoid patch is hidden.
     bool lit=plain||(planted!=null&&planted[i].gameObject.activeSelf);
     if(lit||shoulderLit[i])LightShoulder(i,i==0?3:5,lit);
     shoulderLit[i]=lit;
     if(deltoidPart.gameObject.activeSelf!=show)deltoidPart.gameObject.SetActive(show);
     if(originalShoulder[i])originalShoulder[i].enabled=!show;
     if(!show)continue;
     int u=i==0?3:5;
     var joint=bones[u].localPosition;
     var baseJoint=hip+torso*(Rest(u)-Rest(0));
     // A curved, continuous surface instead of overlapping the upper
     // arm with a separate ball. The final two guides follow the humerus.
     var axis=(bones[u+1].localPosition-joint).normalized;
     // Start inside the armhole beside the clavicle, then carry the
     // shoulder crest into the upper arm when reaching for a grip.
     float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.006f,.078f,Vector3.Distance(joint,baseJoint)));
     var inside=baseJoint+torso*new Vector3(i==0?.054f:-.054f,.043f+.006f*reach,.005f);
     var up=torso*Vector3.up;
     var start=Vector3.Lerp(inside,joint,.72f-.15f*reach)+up*.016f;
     // Above shoulder level the proximal rings must turn with the arm.
     // Otherwise the tangents reverse during a wave or swimming recovery.
     float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,.79f,Vector3.Dot(axis,up)));
     inside=Vector3.Lerp(inside,joint-axis*.060f,lift);
     start=Vector3.Lerp(start,joint-axis*.010f,lift);
     var end=joint+axis*.040f;
     var guide=shoulderGuide[i];
     var orient=Quaternion.FromToRotation(Vector3.up,axis);
     for(int j=0;j<guide.Length;j++){
      if(j>2){
       guide[j].localPosition=joint+axis*shoulderBind[j];
       guide[j].localRotation=orient;
       continue;
      }
      float t=(shoulderBind[j]+.060f)/.100f;
      var a=Vector3.Lerp(inside,start,t);
      var b=Vector3.Lerp(start,end,t);
      guide[j].localPosition=Vector3.Lerp(a,b,t);
      var tangent=Vector3.Slerp((b-a).normalized,axis,t);
      guide[j].localRotation=Quaternion.FromToRotation(axis,tangent)*orient;
     }
    }
   }
  }
  Transform pendant,bracelet,cap;
  Renderer worldBracelet;
  Vector2 fabric,fabricSpeed;
  SkinnedMeshRenderer foldSurface;
  int foldLeft,foldRight;
  void FitLayers(){
   foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
    var m=r.sharedMesh;if(!m)continue;
    int trail=m.GetBlendShapeIndex("Fabric trail");
    if(trail>=0){
     var parent=r.transform.parent;
     bool sleeve=parent==parts["sleeve_left"]||parent==parts["sleeve_right"];
     bool leg=parent==parts["shorts"];
     if(leg){
      int l=m.GetBlendShapeIndex(ValleyNajinAssets.FoldLeft),h=m.GetBlendShapeIndex(ValleyNajinAssets.FoldRight);
      if(l>=0&&h>=0){foldSurface=r;foldLeft=l;foldRight=h;}
     }
     float side=m.bounds.center.x<0?-1:1;
     hems.Add((r,trail,m.GetBlendShapeIndex("Fabric lateral"),side,sleeve,leg));
    }
   }
   void Lining(int joint,int model,Vector3 at){
    var lining=IndexFit.Add(bones[joint],"Inner skin",model,at);
    var part=lining.transform;
    if(model==14){
     // Fade the liner into the same lighting as the outer thigh and
     // align its centre to the leg, not to the offset hip pivot.
     lining.sharedMaterial=torsoSurfaces[0].sharedMaterial;
     part.localPosition+=new Vector3(joint==7?-.007f:.007f,0,-.008f);
     // The actual thigh already spans the full visible leg. Seat the
     // closed lining above the moving hem instead of extending another
     // rigid cylinder down into the knee's blend zone.
     part.localScale=new Vector3(.86f,.62f,.86f);
    }
    part.localRotation=Quaternion.identity;
    // This closed liner sits under both the skinned torso and the narrower
    // sleeveless armhole. Preserve its height while clearing the side seams.
    if(model==12)part.localScale=Vector3.Scale(part.localScale,new Vector3(.57f,1,.67f));
    if(model==13){
     // Direct the closed liner down the humerus in the authored bind
     // frame. A planar 11 degree roll left the distal ring 6 mm off-axis
     // in world space and cutting through the inside of a flexed elbow.
     var axis=(Rest(joint+1)-Rest(joint)).normalized;
     var right=Vector3.Cross(Vector3.forward,axis).normalized;
     part.localRotation=Quaternion.LookRotation(Vector3.Cross(right,axis),-axis);
     part.localScale=Vector3.Scale(part.localScale,new Vector3(.66f,.76f,.66f));
    }
    innerBody.Add(part);
   }
   armSurfaces=new ArmSurfaces(root,bones,owned,freeUpper);
   Lining(15,12,new Vector3(0,.021f,0));
   Lining(3,13,default);Lining(5,13,default);
   Lining(7,14,default);Lining(9,14,default);
  }
  void Drape(float dt,bool plain){
   foreach(var skin in innerBody)if(skin.gameObject.activeSelf!=plain)skin.gameObject.SetActive(plain);
   if(!plain)return;
   if(foldSurface){
    // The flexion belongs to the hip, independent of world slope, torso
    // lean and wind. One foot can push back while the other knee rises.
    var pelvic=Quaternion.Inverse(bones[0].localRotation);
    float Fold(int joint){
     float forward=(pelvic*bones[joint].localRotation*Vector3.down).z;
     return LabCloth?Mathf.SmoothStep(0,100,Mathf.InverseLerp(.19f,.67f,forward)):0;
    }
    foldSurface.SetBlendShapeWeight(foldLeft,Fold(7));
    foldSurface.SetBlendShapeWeight(foldRight,Fold(9));
   }
   if(dt<=0)return;
   var drive=root.InverseTransformDirection(worldVelocity)*Mathf.Clamp01(speed*.6f);
   var air=LabWind??(breeze&&!player.Underwater&&!player.Car?breeze.LocalBreeze:Vector3.zero);
   drive-=root.InverseTransformDirection(air)*.55f;
   float bounce=Mathf.Sin(phase*2-.5f)*gaitBlend;
   var target=Vector2.ClampMagnitude(new Vector2(drive.z*.135f+.26f*swing.x+.12f*bounce,-drive.x*.128f+.39f*swing.y),1);
   float soaked=player.exposure?player.exposure.surface.wet:0;
   fabric=Vector2.SmoothDamp(fabric,target*(1-.43f*soaked),ref fabricSpeed,.094f+.05f*soaked,15,dt);
   if(!LabCloth)fabric=fabricSpeed=Vector2.zero;
   foreach(var item in hems){
    // Opposite arm and leg phases, with a small delayed response at each cuff.
    float wet=item.leg&&player.exposure?player.exposure.LowerWet:soaked;
    float bias=LabCloth?item.side*gaitBlend*(1-.5f*wet):0;
    float wave=item.sleeve?-.21f*Mathf.Sin(phase-.37f):item.leg?.16f*Mathf.Sin(phase-.61f):.068f*Mathf.Sin(phase-.51f);
    float lateral=fabric.y+(item.sleeve?.075f:.035f)*bias*Mathf.Cos(phase-.45f);
    item.surface.SetBlendShapeWeight(item.trail,100*Mathf.Clamp(fabric.x+bias*wave,-.6f,1));
    if(item.lateral>=0)item.surface.SetBlendShapeWeight(item.lateral,100*Mathf.Clamp(lateral,-1,1));
   }
   if(pendant){
    pendant.localRotation=Quaternion.Euler(2.7f*bounce,6*locks.y,-5*fabric.y);
    pendant.localPosition=new Vector3(.004f*locks.y,.016f+.003f*bounce,.022f+.004f*Mathf.Abs(fabric.x));
   }
   if(bracelet){
    bracelet.localRotation=Quaternion.Euler(4*bounce,10*fabric.y+6*bounce,-10+3*locks.x);
    bracelet.localPosition=new Vector3(-.031f,-.146f+.006f*bounce,.007f);
   }
   if(cap){
    // Settle the brim with the forehead during the crouched entry.
    // Restore the authored rest angle on foot, never accumulate offsets.
    float seated=player.Car?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.19f,.5f,
     player.Car.RideStage(player.Car.Scout?player.Car.localSeat:null))):0;
    cap.localRotation=Quaternion.Euler(.64f*bounce+1.6f*seated,.93f*locks.y,.45f*fabric.y);
   }
  }
  SkinnedMeshRenderer[] torsoSurfaces;
  MaterialPropertyBlock collarBlock;
  static readonly int Collar=Shader.PropertyToID("_ViewCollar");
  void MaskCollar(bool hide){
   collarBlock??=new MaterialPropertyBlock();
   var centre=Vector3.Lerp(bones[16].position,bones[2].position,.40f);
   var mask=new Vector4(centre.x,centre.y,centre.z,hide?.155f:0);
   foreach(var r in torsoSurfaces){
    r.GetPropertyBlock(collarBlock);
    collarBlock.SetVector(Collar,mask);
    r.SetPropertyBlock(collarBlock);
   }
  }
  internal void Redress(){
   if(!root)return;
   IndexFit.Dress(root,bones);
   // A replacement kit has new joint anchors, even if the view did not change.
   DrawTorso(!cockpitHidden);
   var worn=new List<Renderer>(bones[2].GetComponentsInChildren<Renderer>(true));
   if(headShadow){
    worn.Remove(headShadow);
    headShadow.enabled=FieldUniform.Role==FieldRole.Najin;
   }
   cap=bones[2].Find("Index 3");bracelet=bones[4].Find("Index 4");
   worldBracelet=bracelet?bracelet.GetComponent<Renderer>():null;
   var necklace=pendant=bones[16].Find("Index 6");
   if(necklace)worn.Add(necklace.GetComponent<Renderer>());
   headwear=worn.ToArray();
   foreach(var arm in FindObjectsByType<ValleyNajinViewArm>(FindObjectsInactive.Include))arm.Redress();
  }
  void Headwear(bool visible){
   MaskCollar(!visible);
   if(headwear!=null)foreach(var r in headwear)if(r)r.enabled=visible;
  }
  ValleySummerAmbience breeze;
  Vector3 priorVelocity,hairOrigin;
  Vector2 swing,swingRate,locks,lockRate;
  readonly Vector2[] cascade=new Vector2[4];
  Quaternion lastHead;
  bool hairReady;
  float priorYaw;
  internal Vector2 HairDeflection=>swing;
  void StepHair(float dt,Vector3 motion,ValleyBicycle bike){
   if(dt<=0)return;
   var v=bike?bike.Body.linearVelocity:motion/dt;
   var head=bones[2].rotation;
   float yaw=root.eulerAngles.y;
   if(!hairReady||motion.sqrMagnitude>1||v.sqrMagnitude>625||dt>.15f||Quaternion.Angle(lastHead,head)>100){
    lastHead=head;priorVelocity=v=Vector3.zero;priorYaw=yaw;
    swing=swingRate=locks=lockRate=Vector2.zero;
    Array.Clear(cascade,0,4);hairReady=true;
   }
   var wind=LabWind??(breeze&&!player.Underwater?breeze.LocalBreeze:Vector3.zero);
   float soaked=player.exposure?player.exposure.HairSurface.wet:0;
   var force=root.InverseTransformDirection(wind*(1-.57f*soaked)-v-Vector3.ClampMagnitude((v-priorVelocity)/dt,26)*.173f);
   var rotation=(Quaternion.Inverse(lastHead)*head).eulerAngles;
   float turn=Mathf.Clamp((.76f*Mathf.DeltaAngle(0,rotation.y)+.24f*Mathf.DeltaAngle(priorYaw,yaw))/dt,-330,330);
   float nod=Mathf.Clamp(Mathf.DeltaAngle(0,rotation.x)/dt,-210,210);
   lastHead=head;priorYaw=yaw;priorVelocity=v;
   var goal=new Vector2(Mathf.Clamp(-force.z*.165f+.051f*force.y-.0013f*nod,-.32f,1),
    Mathf.Clamp(force.x*.18f+turn*.0036f,-1,1));
   // Integration in short substeps keeps the return swing stable at low frame rates.
   if(player.Underwater)goal.x=Mathf.Clamp(goal.x+.27f,-.15f,1);
   else goal*=1-.24f*soaked;
   int count=Mathf.CeilToInt(dt*120);
   float h=dt/count;
   for(int n=0;n<count;n++){
    swingRate+=((goal-swing)*145-swingRate*(player.Underwater?29:14+6*soaked))*h;
    swing+=swingRate*h;
    swing.x=Mathf.Clamp(swing.x,-.36f,1);swing.y=Mathf.Clamp(swing.y,-1,1);
    var fringe=new Vector2(goal.x,Mathf.Clamp(force.x*.13f-turn*.0029f,-1,1));
    lockRate+=((fringe-locks)*302-lockRate*(20+8*soaked))*h;
    locks+=lockRate*h;
    cascade[0]=swing;
    for(int i=1;i<4;i++)cascade[i]=Vector2.Lerp(cascade[i],cascade[i-1],1-Mathf.Exp(-h*(36-i*4)));
   }
   if(!LabHair){
    swing=swingRate=locks=lockRate=Vector2.zero;
    Array.Clear(cascade,0,cascade.Length);
   }
   if(sideHair&&sideHair.sharedMesh.GetBlendShapeIndex("Sidelocks trailing")>=0){
    sideHair.SetBlendShapeWeight(0,100*Mathf.Clamp(locks.x,-.18f,1));
    sideHair.SetBlendShapeWeight(1,100*Mathf.Clamp(locks.y,-.85f,.85f));
   }
  }
  internal static void UpdateSideHair(SkinnedMeshRenderer sideHair,Transform[] bones,Transform actor,
   Collider ignored,Collider[] hits,LayerMask environment,float dt,float stock=0){
   if(!sideHair)return;
   var head=bones[2];
   int countShapes=sideHair.sharedMesh.blendShapeCount;
   if(countShapes<4)return;
   float trail=sideHair.GetBlendShapeWeight(0)*.01f;
   float drift=sideHair.GetBlendShapeWeight(1)*.01f;
   for(int side=-1;side<=1;side+=2){
    // Mean cross-section of Look21 at y=1.20. Track the authored
    // trailing/crosswind offsets before the independent clearance shape,
    // so contact neither lags a turn nor feeds back into its own input.
    var tip=head.TransformPoint(new Vector3(
     side*(.1257f+.0309f*trail)+.0011f+.0225f*drift,
     -.1547f+.0225f*trail+side*.0028f*drift,.1023f+.00045f*side-.0675f*trail));
    int upper=side<0?3:5;
    var shoulder=bones[upper].position;
    var arm=bones[upper+1].position-shoulder;
    float reach=Mathf.Clamp(Vector3.Dot(tip-shoulder,arm)/Mathf.Max(arm.sqrMagnitude,.00001f),0,.55f);
    float contact=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.080f,Vector3.Distance(tip,shoulder+reach*arm)));
    if(side>0)contact=Mathf.Max(contact,stock);
    contact=Mathf.Max(contact,Mathf.Clamp01(-side*drift)*.44f);
    int count=Physics.OverlapSphereNonAlloc(tip,.035f,hits,environment,QueryTriggerInteraction.Ignore);
    for(int i=0;i<count;i++){
     var surface=hits[i];
     if(surface==ignored||surface.transform.IsChildOf(actor))continue;
     contact=1;
     break;
    }
    int index=countShapes-(side<0?2:1);
    float previous=sideHair.GetBlendShapeWeight(index);
    float weight=Mathf.Lerp(previous,100*contact,1-Mathf.Exp(-dt*24));
    if(Mathf.Abs(weight-previous)>.05f)sideHair.SetBlendShapeWeight(index,weight);
   }
  }

  internal readonly Dictionary<SkinnedMeshRenderer,ValleyRiderRagdoll.SurfaceFit> fallFits=new();
  internal Vector3[] fallPoints;
  internal SkinnedMeshRenderer[] FallSurfaces()=>root?
   root.GetComponentsInChildren<SkinnedMeshRenderer>(true):Array.Empty<SkinnedMeshRenderer>();

  internal float FarthestVisibleVertex(){
   if(!root)return float.NaN;
   float distance=0;
   var baked=new Mesh();
   var vertices=new List<Vector3>();
   foreach(var surface in root.GetComponentsInChildren<SkinnedMeshRenderer>()){
    surface.BakeMesh(baked,true);
    baked.GetVertices(vertices);
    foreach(var vertex in vertices)
     distance=Mathf.Max(distance,Vector3.Distance(surface.transform.TransformPoint(vertex),root.position));
   }
   Destroy(baked);
   return distance;
  }
  Vector3 caseLeft,caseRight;
  internal Vector3 CaseShoulder(float side){
   var local=side<0?caseLeft:caseRight;
   return local==Vector3.zero?Shoulder(side):transform.TransformPoint(local);
  }
  internal Vector3 Shoulder(float side){
   // This uses the previous solved local shoulder and the current player transform.
   // It follows translation/yaw before the contact hands are evaluated this frame.
   int i=side<0?3:5;
   return transform.TransformPoint(bones!=null?bones[i].localPosition:Rest(i));
  }
  internal static bool Crouched(CharacterController c)=>c&&c.height<1.60f*ChildScale;
  void Bone(int i,Vector3 p,Quaternion q){bones[i].SetLocalPositionAndRotation(p,q);bones[i].localScale=Vector3.one;}
  static Quaternion Delta(Vector3 from,Vector3 to)=>Quaternion.FromToRotation(from.normalized,to.normalized);
  void Limb(int i,int end,Vector3 a,Vector3 b){
   Bone(i,a,Delta(Rest(end)-Rest(i),b-a));
  }
  void Fore(int i,Vector3 restEnd,Vector3 a,Vector3 b){
   Bone(i,a,Delta(restEnd-Rest(i),b-a));
  }
  static Vector3 Reach(Vector3 a,Vector3 b,float max){
   return a+Vector3.ClampMagnitude(b-a,max-.002f);
  }
  // The bend plane becomes ambiguous when the pole and limb axis align.
  // Carry the previous bend through that interval, rotating only about the reach axis.
  internal struct BendPlane {
   Vector3 previous;
   int frame;
   internal Vector3 Resolve(Vector3 axis,Vector3 pole,float dt,float sill=0,float seated=0){
    var wanted=Vector3.ProjectOnPlane(pole.normalized,axis);
    var prior=Vector3.ProjectOnPlane(previous,axis);
    int now=Time.frameCount;
    if(prior.sqrMagnitude>.001f && now-frame<=2 && frame!=now){
     prior.Normalize();
     float confidence=Mathf.InverseLerp(.035f,.24f,wanted.magnitude);
     float angle=Vector3.SignedAngle(prior,wanted,axis);
     // Parallel transport the preceding plane. A late frame must not
     // flip a nearly straight knee or elbow through the opposite side.
     float limit=Mathf.Clamp(dt,0,.047f)*680*confidence;
     angle*=1-Mathf.Exp(-Mathf.Max(0,dt)*46);
     wanted=Quaternion.AngleAxis(Mathf.Clamp(angle,-limit,limit),axis)*prior;
    }
    if(wanted.sqrMagnitude<.00001f){
     wanted=prior.sqrMagnitude>.001f?prior:Vector3.Cross(axis,Mathf.Abs(axis.y)<.85f?Vector3.up:Vector3.right);
    }
    if(sill>0){
     // A high step can carry the ankle through the previous knee plane.
     // Constrain the pole on the IK circle, preserving both segment lengths.
     // Fade while the leg is near vertical where "up" has no stable projection.
     var lift=Vector3.ProjectOnPlane(Vector3.up,axis);
     float weight=sill*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.33f,lift.sqrMagnitude));
     if(weight>0){
      // Draw knees together after the trailing heel clears the step.
      float limit=Mathf.Lerp(180,Mathf.Lerp(46,15,seated),weight);
      float angle=Vector3.SignedAngle(lift,wanted,axis);
      if(Mathf.Abs(angle)>limit)wanted=Quaternion.AngleAxis(Mathf.Sign(angle)*limit,axis)*lift;
     }
    }
    frame=now;
    return previous=wanted.normalized;
   }
  }
  readonly BendPlane[] limbs=new BendPlane[4];
  Vector3 Knee(int index,float dt,Vector3 a,Vector3 b,Vector3 pole,float upper,float lower){
   var d=b-a;float length=Mathf.Clamp(d.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
   var axis=d.sqrMagnitude<1e-10f?Vector3.down:d.normalized;float x=(upper*upper-lower*lower+length*length)/(2*length);
   float sill=0,seated=0;
   if(index<2&&player.Car){
    var car=player.Car;
    float stage=car.RideStage(car.Scout?car.localSeat:null);
    sill=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.46f,stage));
    if(!car.Scout)seated=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.63f,.89f,stage));
   }
   var bend=limbs[index].Resolve(axis,pole,dt,sill,seated);
   return a+axis*x+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-x*x));
  }
  ValleyToeRelease leftToe,rightToe;
  internal Vector2 ReviewToeShift=>new(leftToe.applied,rightToe.applied);
  void ClearPlants(){
   planted.Clear();stance.Clear();releasedFoot.Clear();
   leftToe=rightToe=default;
  }
  Vector3 Plant(int side,Vector3 foot,bool on,bool carry,float angle,Vector3 front,out float anchored){
   anchored=0;
   ref var toe=ref (side<0?ref leftToe:ref rightToe);
   if(player.momentum.pose.y>.002f||speed<.12f||prone>.1f||seat>.1f||!player.FlightFeet){
    releasedFoot.Remove(side);planted.Remove(side);stance[side]=false;toe=default;return foot;
   }
   if(on){
    if(releasedFoot.Contains(side))return foot;
    if(!stance.TryGetValue(side,out bool was)||!was||!planted.ContainsKey(side)){
     float elapsed=Mathf.Repeat(angle,Mathf.PI*2)/Mathf.Max(.001f,phaseRate);
     planted[side]=root.TransformPoint(front)-worldVelocity*elapsed;
    }
    var held=root.InverseTransformPoint(planted[side]);held.y=foot.y;
    // Limited release also handles strafing and fast turns without knee overreach.
    float slip=Vector3.Distance(held,foot);
    if(slip>=.23f){releasedFoot.Add(side);toe=default;return foot;}
    // Transfer weight off the planted foot before releasing it on a turn.
    var release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.127f,.23f,slip));
    var contact=Vector3.Lerp(held,foot,release);
    anchored=1-release;
    if(carry)toe.Load(Vector3.Dot(contact-foot,moveDirection),root.TransformDirection(moveDirection));
    stance[side]=true;return contact;
   }
   if(carry){
    float flight=Mathf.InverseLerp(ReviewDuty,1,Mathf.Repeat(angle/(2*Mathf.PI),1));
    foot+=moveDirection*toe.Swing(flight,root.TransformDirection(moveDirection));
   }
   stance[side]=false;releasedFoot.Remove(side);return foot;
  }
  struct FootPlant{
   internal bool loaded;
   internal Vector3 point,normal;
   internal float pitch;
  }
  readonly RaycastHit[] soleHits=new RaycastHit[12];
  float GroundedAnkleHeight(Vector3 foot)=>GroundedAnkleHeight(foot,out _);
  float GroundedAnkleHeight(Vector3 foot,out Vector3 normal)=>GroundedAnkleHeight(foot,out normal,out _);
  float GroundedAnkleHeight(Vector3 foot,out Vector3 normal,out Collider floor){
   normal=Vector3.up;floor=null;
   var world=root.TransformPoint(foot);
   var origin=new Vector3(world.x,root.position.y+.42f,world.z);
   int count=Physics.RaycastNonAlloc(origin,Vector3.down,soleHits,.90f,player.interactionMask,QueryTriggerInteraction.Ignore);
   float closest=float.PositiveInfinity,height=foot.y;
   for(int i=0;i<count;i++){
    var hit=soleHits[i];
    if(hit.distance>=closest||hit.normal.y<=.55f)continue;
    var obstacle=hit.collider;
    if(obstacle==controller||obstacle is CapsuleCollider&&obstacle.GetComponentInParent<ValleyCharacterDemo>())continue;
    closest=hit.distance;
    floor=obstacle;
    normal=root.InverseTransformDirection(hit.normal);
    height=root.InverseTransformPoint(hit.point).y+foot.y;
   }
   return height;
  }

  float InclinedPitch(float raw,ValleyGrade grade){
   // The same contact angles bound the airborne shoe animation.
   float strike=1-.76f*grade.Up+.29f*grade.Down;
   float release=1+.11f*grade.Up-.18f*grade.Down;
   return raw*moveDirection.z*(raw<0?strike:release);
  }
  float SupportPitch(float step,float run,float rolling,ValleyGrade grade){
   // Keep the strike and release angles. In a forward run let toe-off
   // grow from the end of the heel catch, instead of rotating the entire
   // loaded forefoot over only the closing half of a very short contact.
   const float flat=.25f;
   float begin=Mathf.Lerp(player.DriveContacts?.51f:.56f,flat,rolling);
   float heel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(begin,1,step));
   float pitch=Mathf.Lerp(-9,-12,run)*(1-Mathf.SmoothStep(0,1,step/flat))+heel*Mathf.Lerp(19,29,run);
   return InclinedPitch(pitch,grade);
  }
  bool RollFoot(ref Vector3 foot,ref float surface,ref Vector3 normal,Collider floor,
                int side,float width,float pitch,float weight){
   if(weight<=0||!floor||floor.attachedRigidbody||normal.y<=.82904f)return false;
   var shift=ValleyOutsole.RollTravel(pitch,normal,FieldUniform.Role!=FieldRole.Najin,side>0)*weight;
   shift.x=side*Mathf.Clamp(side*(foot.x+shift.x),width,.24f)-foot.x;
   if(shift.sqrMagnitude<1e-10f)return true;
   var probe=new Vector3(foot.x+shift.x,0,foot.z+shift.z);
   float next=GroundedAnkleHeight(probe,out var nextNormal,out var target);
   // A ledge, moving support, stair or break in the plane cannot serve
   // as a continuation of the same rolling surface. Keep the old pose.
   if(!target||target.attachedRigidbody||nextNormal.y<=.82904f||
      Vector3.Dot(normal,nextNormal)<.99f||
      Mathf.Abs(Vector3.Dot(shift+Vector3.up*(next-surface),normal))*ChildScale>.003f)return false;
   foot+=shift;
   normal=nextNormal;
   surface=next;
   return true;
  }

  // An uphill strike is almost flat but toe-off still rolls strongly
  // forward. Place the whole stride about the midpoint of those two
  // horizontal offsets. Apply the same reference to both shoes before
  // planting, so the world-space stance anchor and the live roll remain
  // independent of pelvis motion and of changes in the measured slope.
  float UphillOrigin(float rolling,float run,ValleyGrade grade){
   if(priorUphill||rolling<=0||grade.Up<=0||grade.Measured<=0)return 0;
   // As in ValleyGrade.Follow: taper at the crest even while the filtered
   // climb effort persists. No correction on level or reverse travel.
   float climb=Mathf.Min(grade.Up,Mathf.InverseLerp(.022f,.292f,grade.Measured));
   if(climb<=0)return 0;
   var normal=(Vector3.up-moveDirection*grade.Measured).normalized;
   float strike=SupportPitch(0,run,rolling,grade);
   float release=SupportPitch(1,run,rolling,grade);
   bool uniform=FieldUniform.Role!=FieldRole.Najin;
   float Midpoint(bool right)=>.5f*(ValleyOutsole.RollTravel(strike,normal,uniform,right).z+
                                       ValleyOutsole.RollTravel(release,normal,uniform,right).z);
   float centre=uniform?Midpoint(false):.5f*(Midpoint(false)+Midpoint(true));
   return centre*rolling*climb;
  }

  float ContactDuty(float stride)=>Mathf.Clamp(stride*ChildScale/player.GaitStepDistance,.08f,player.DriveContacts?.56f:.32f);
  float forwardLoad,previousPace,strideEnvelope,stanceCompression;
  internal float ReviewDuty,ReviewLean;
  internal bool ReviewFootReverse;
  internal int ReviewStance;
  internal float ReviewLegError,ReviewPlantOffset;
  Vector3 MovingAnkle(Vector3 rest,float angle,float stride,float run,out bool supported,out float pitch){
   float u=Mathf.Repeat(angle/(Mathf.PI*2),1);
   // Stance distance is measured in world space, the rig in model space.
   // A planted shoe travels two half strides relative to the moving root.
   // Match the stance interval to that distance at both walking and running speed.
   float duty=ContactDuty(stride);
   supported=u<duty;
   float step=supported?u/duty:(u-duty)/(1-duty);
   float travel=supported?1-2*step:Mathf.SmoothStep(-1,1,step);
   var air=supported?Vector3.zero:ValleyGait.Flight(step);
   if(!supported){
    // Finish driving back after toe-off and sweep back just before contact.
    float toe=step*Mathf.Exp(-step*17),catchFoot=(1-step)*Mathf.Exp(-(1-step)*17);
    // Leave the toe trailing, recover the heel under the hip and sweep
    // backwards into the next plant. Avoid lifting the knee in a circle.
    travel=Mathf.Lerp(travel-2.2f*toe+2*catchFoot,air.z-3.6f*toe+3.2f*catchFoot,run);
   }
   if(player.DriveContacts&&!supported){
    // Carry a little more heel velocity out of the stance. The two tails
    // vanish at contact and have zero influence in the middle of the swing.
    float toe=step*Mathf.Exp(-step*22),catchFoot=(1-step)*Mathf.Exp(-(1-step)*21);
    travel+=Mathf.Lerp(-1.2f,-.84f,run)*toe+Mathf.Lerp(.94f,.72f,run)*catchFoot;
   }
   var grade=player.groundGrade;
   var foot=rest+moveDirection*(travel*stride+grade.Lead);
   // Sample terrain after world-space planting and lateral separation.
   pitch=supported?SupportPitch(step,run,0,grade):
       InclinedPitch(Mathf.Lerp(Mathf.Lerp(19,-9,Mathf.SmoothStep(0,1,step)),air.y,run),grade);
   float arch=supported?0:Mathf.Max(0,Mathf.Sin(step*Mathf.PI));
   float lift=0;
   if(!supported){
    float room=grade.Lift-run*(.032f*grade.Down+.040f*grade.Steep+.018f*grade.Up);
    lift=Mathf.Lerp(.050f*Mathf.Pow(arch,1.65f),air.x*.67f,run)+room*arch*arch;
    // Keep a slight bend as the leading shoe passes the hip. Lower the
    // heel into contact after the forward swing has begun to slow.
    float prepare=Mathf.InverseLerp(.69f,1,step);
    lift+=run*(.046f+.012f*grade.Down)*Mathf.SmoothStep(0,1,prepare*1.6f)
        *Mathf.SmoothStep(0,1,(1-prepare)*3.15f);
   }
   float clearance=ValleyOutsole.HeelLift(pitch,false,FieldUniform.Role!=FieldRole.Najin,rest.x>0);
   // The swing curve already carries heel lift. Combine it with the
   // rotated footprint without raising the thigh twice at maximum flexion.
   foot.y+=supported?clearance:Mathf.Sqrt(lift*lift+clearance*clearance);
   return foot;
  }
  // Called by the isolated human-lab inspector while this behaviour is disabled.
  // Advance the live rig exactly once before the inspector camera is positioned.
  internal bool LabRebased {get;private set;}
  internal void LabFrame(Vector3 initial,float pace,float seconds,float dt,bool seek){
   float travel=player.LabClock(pace,seconds);
   Vector3 at=ValleyHumanLab.TerrainPose(initial+transform.forward*travel,transform);
   Vector3 displacement=at-transform.position;
   // This inspector walks forward and wraps the scene at a full gait
   // cycle. A slow wrap is smaller than the normal teleport threshold.
   bool wrap=displacement.sqrMagnitude>.5f||Vector3.Dot(displacement,transform.forward)<-.02f;
   transform.position=at;
   last=at-transform.forward*(pace*dt);
   LabRebased=wrap&&!seek;
   if(seek){
    hairReady=false;
    hairOrigin=at;
   }else if(wrap){
    // Feed the same physical step to the ponytail as to the body.
    // Preserve its existing spring state across a continuous walk.
    hairOrigin=last;
   }
   if(seek||wrap){
    ClearPlants();
    moveDirection=Vector3.forward;
    strideMix=Mathf.InverseLerp(2.8f,5.05f,pace);
    gaitBlend=Mathf.Clamp01(pace/.75f);
    phase=player.FootClock*Mathf.PI;
   }
   ReviewStepSeconds=dt;
   LateUpdate();
  }
  void LateUpdate(){
   if(!inspectingStride)ApplyFrame();
  }
  void ApplyFrame(){
    using var frameTimer=new FieldTrace.Measurement("Najin.LateUpdate");
   if(!root||!player)return;
   bool filmLocked=player.StrategicView&&player.StrategicView.MatchEnded;
   if(!filmLocked&&!player.AirLocked&&player.PlaybackStarted&&!player.PhoneActive&&!player.Paused&&player.ViewKeyDown())owner.ThirdPerson=!owner.ThirdPerson;
   if(!filmLocked&&!player.AirLocked&&player.PlaybackStarted&&!player.PhoneActive&&!player.Paused&&Input.GetKeyDown(KeyCode.G))owner.Perform("wave");
   float dt=player.Paused?0:(ReviewStepSeconds??Mathf.Min(.06f,Time.deltaTime));age+=dt;owner.CanonicalStep(dt);
   if(player.BicycleFall||player.Rewinding||(player.StrategicView&&player.StrategicView.Active&&!player.StrategicView.Riding)){
    root.gameObject.SetActive(false);
    ExternalBodyFrame=false;
    recoveringLastFrame=false;
    if(player.BicycleFall)player.hands.HideOnFall();
    last=transform.position;
    return;
   }
   root.gameObject.SetActive(true);
   var motion=transform.position-last;last=transform.position;
            if(player.OnDeck){motion=player.AirStride(dt);ClearPlants();}
   if(player.RisingFromFall&&!recoveringLastFrame){
    motion=worldVelocity=Vector3.zero;
    ClearPlants();
    airborne=flightTime=landing=previousDrop=freeDrop=strideMix=gaitBlend=waterBlend=diveBlend=seat=0;
    prone=player.Prone?1:0;
    kneel=crouch=1-prone;
   }
   recoveringLastFrame=player.RisingFromFall;
   // GameplayFrame advances the controller by at most 45 ms. Dividing that
   // displacement by the longer pose timestep turns a sprint into a jog
   // on slow frames. Keep pose damping independent of the movement clock.
   float travelDt=ReviewStepSeconds.HasValue?dt:Mathf.Min(dt,.045f);
   var horizontal=Vector3.ProjectOnPlane(motion,Vector3.up);
   speed=travelDt>0?Mathf.Min(6,horizontal.magnitude/travelDt):0;
   if(motion.sqrMagnitude>1){speed=0;ClearPlants();gaitBlend=strideMix=0;}
   strideMix=Mathf.MoveTowards(strideMix,Mathf.InverseLerp(2.8f,5.05f,speed),dt*5);
   gaitBlend=Mathf.MoveTowards(gaitBlend,Mathf.Clamp01(speed/.75f),dt*7);
   phaseRate=speed>.07f?speed*Mathf.PI/player.GaitStepDistance:0;
   if(speed>.07f){
    phase=player.DriveContacts?player.FootClock*Mathf.PI:Mathf.Repeat(phase+phaseRate*travelDt,2*Mathf.PI);
    worldVelocity=horizontal/travelDt;
    var direction=transform.InverseTransformDirection(worldVelocity).normalized;
    // An exact reversal has no unique 3D rotation axis. Turn only about
    // the vertical so a backward step cannot pitch an ankle underground.
    float yaw=Mathf.Atan2(moveDirection.z*direction.x-moveDirection.x*direction.z,Vector3.Dot(moveDirection,direction));
    if(Mathf.Abs(yaw)<=dt*14)moveDirection=direction;
    else moveDirection=Quaternion.AngleAxis(Mathf.Sign(yaw)*dt*14*Mathf.Rad2Deg,Vector3.up)*moveDirection;
   }
   float alpha=1-Mathf.Exp(-dt*14);
   crouch=Mathf.Lerp(crouch,!player.Prone&&Crouched(controller)&&!player.Seated?1:0,alpha);
   if(player.RisingFromFall&&!player.Prone)crouch=Mathf.InverseLerp(1.73f*ChildScale,1.34f*ChildScale,controller.height);
   waterBlend=Mathf.Lerp(waterBlend,player.Swimming?1:0,alpha);
   diveBlend=Mathf.Lerp(diveBlend,player.Diving?1:0,1-Mathf.Exp(-dt*7));
   swimPitch=Mathf.Lerp(swimPitch,player.DivePitch,1-Mathf.Exp(-dt*6));
   prone=Mathf.Lerp(prone,player.Prone||player.Swimming?1:0,alpha);seat=Mathf.Lerp(seat,player.flight?.sitting??(player.Seated?1:0),alpha);
   if(player.lowEntry.Active){
    prone=player.lowEntry.dive?player.lowEntry.Lower:0;
    crouch=player.lowEntry.dive?0:player.lowEntry.Lower;
    gaitBlend*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.36f,player.lowEntry.Phase));
    ClearPlants();
   }
   if(player.Car){seat=player.Car.Scout?player.Car.SitInCar(player.Car.localSeat):player.Car.Sit;airborne=0;speed=0;gaitBlend=0;crouch=prone=waterBlend=0;}
   PoseBody(dt);
   if(!filmLocked&&dt>0&&player.CloseWeapon)player.melee.ResolveContact();
   if(!filmLocked)player.Equipment?.FinishLaunchPose();

   if(Face&&!FaceReviewOverride){
    var expression=player.BlastExposure>.08f?"surprised":player.Health<35?"tired":player.Equipment.Aiming?"determined":"neutral";
    if(player.ActivePhone?.PhoneFace is string reading&&player.BlastExposure<=.08f)expression=reading;
    if(Face.CurrentExpression!=expression)Face.SetExpression(expression);
    float lid=Mathf.Max(StepBlink(dt),player.ActivePhone?.PhoneBlink??0);
    var headCoat=player.exposure?player.exposure.HairSurface:default;
    Face.SetBlink(lid>.84f);
    Face.SetGaze(fixation,new Vector4(lid,headCoat.wet,headCoat.Grit,
        player.exposure?player.exposure.surface.charred:0));
   }
   if(filmLocked)return;
            if(player.FlightView){player.ShowAirLens();return;}
   if(player.Car){if(owner.ThirdPerson&&player.ScoutArmed)Camera();else player.Car.CameraPose(owner.ThirdPerson);CabinSleeves();return;}
   if((owner.ThirdPerson||player.RiseCamera)&&(!player.StrategicView||!player.StrategicView.Riding))Camera();
  }
  // A launch can still be seen by the overhead camera after the input
  // mode switches to first person. Choose the body from that camera's
  // actual clearance, without changing the player's input or reticle.
  internal bool ExternalBodyFrame {get;private set;}
  bool LaunchCameraOutside(){
   var field=player.StrategicView;
   if(!field||!field.Riding||!player.view||player.view.enabled)return false;
   var lens=field.OverviewCamera;
   return lens&&lens.isActiveAndEnabled&&
     (lens.transform.position-player.view.transform.position).sqrMagnitude>.28f*.28f;
  }
  bool cockpitHidden,recoveringLastFrame,cycleLap;
  float airborne,flightTime,landing,previousDrop,freeDrop;
  internal float ReviewAirborne=>airborne;
  // Angular velocity in degrees/s. Short and long responses separate chest and hip timing.
  internal struct TurnResponse {
   float last,rate,follow;
   bool ready;
   internal Vector2 Step(float yaw,float dt,bool free){
    float angle=Mathf.DeltaAngle(last,yaw);
    last=yaw;
    if(!ready||!free||dt<=0||dt>.15f||Mathf.Abs(angle)>65){
     ready=true;rate=follow=0;return Vector2.zero;
    }
    rate=Mathf.Lerp(rate,Mathf.Clamp(angle/dt,-300,300),1-Mathf.Exp(-dt*19));
    follow=Mathf.Lerp(follow,rate,1-Mathf.Exp(-dt*9));
    return new Vector2(rate*.022f,follow*.036f);
   }
  }
  TurnResponse turnResponse;
  ValleyGait.LowTurn lowTurn;
  float sightBlend;
  Transform sightRoot;
  readonly System.Collections.Generic.List<Renderer> sightParts=new();
  // Test the proposed face volume against receiver, stock and sight bounds.
  float FaceRoom(Vector3 head,Transform gun){
   if(!gun)return 0;
   if(gun!=sightRoot){sightRoot=gun;gun.GetComponentsInChildren<Renderer>(true,sightParts);}
   float d=1;
   foreach(var r in sightParts){
    if(!(r is MeshRenderer)||!r.enabled||!r.gameObject.activeInHierarchy)continue;
    d=Mathf.Min(d,r.bounds.SqrDistance(head));
   }
   return Mathf.Sqrt(d);
  }
  // The short lid closure follows an occasional fast refixation. Sequence
  // generation here must never consume randomness from AI or ballistics.
  float blinkAt=2.81f,blinkStart=-5f,blinkSequence=.19f;
  bool turningEyes;
  float StepBlink(float dt){
   if(dt>0&&age>=blinkAt){
    blinkSequence=Mathf.Repeat(blinkSequence+.618034f,1);
    blinkStart=age;
    blinkAt=age+2.55f+blinkSequence*2.87f;
   }
   float elapsed=age-blinkStart;
   if(elapsed<0||elapsed>=.195f)return 0;
   return elapsed<.067f?Mathf.SmoothStep(0,1,elapsed/.067f):
       1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.092f,.195f,elapsed));
  }
  float gazeYaw;
  bool trackingLook;
  Vector3 headAngles,headSpeed;
  Vector2 fixation,eyeSpeed;
  internal Vector2 ReviewGaze=>fixation;
  internal Vector3 ReviewHead=>headAngles;
  Quaternion LookMotion(float dt,float aim,float effort,float beat){
   float yaw=root.eulerAngles.y;
   if(dt<=0)return Quaternion.Euler(headAngles);
   float delta=trackingLook?Mathf.DeltaAngle(gazeYaw,yaw):0;
   gazeYaw=yaw;trackingLook=true;
   if(Mathf.Abs(delta)>55){
    fixation=eyeSpeed=Vector2.zero;headAngles=headSpeed=Vector3.zero;
    return Quaternion.identity;
   }
   var car=player.Car;
   float sweep=Mathf.Clamp(delta/dt,-320,320);
   if(Mathf.Abs(sweep)<75)turningEyes=false;
   else if(!turningEyes&&Mathf.Abs(sweep)>192){
    turningEyes=true;
    if(age-blinkStart>2.15f&&blinkAt-age<1.1f&&aim<.3f&&age>1.2f)blinkAt=age;
   }
   float pitch=car?car.pitch:player.LookElevation;
   float rest=(1-gaitBlend)*(1-waterBlend)*(1-aim)*(1-prone);
   float inspect=player.lifting?1:player.Equipment!=null&&player.Equipment.Busy?.78f:0;
   // Hold a point between glances instead of continually scanning in a sine wave.
   float cycle=age*.39f;
   float t=Mathf.Floor(cycle);
   float glance=Mathf.SmoothStep(0,1,Mathf.Clamp01((cycle-t)*16));
   float idleLook=Mathf.Lerp(Mathf.Sin(t*2.41f),Mathf.Sin((t+1)*2.41f),glance)*rest;
   idleLook*=1-.83f*inspect;
   float lateral=car?car.yaw*.72f:Mathf.Clamp(sweep*.072f,-19,19)+moveDirection.x*gaitBlend*7;
   float yawGoal=lateral+idleLook*7.5f;
   float nod=Mathf.Clamp(pitch*.47f,-22,26)+inspect*12+1.5f*rest*Mathf.Sin(age*2.12f)
      +effort*1.65f*Mathf.Sin(beat*2-.86f)+landing*3.4f;
   float limit=(1-.68f*aim)*(1-.62f*prone)*(1-.68f*waterBlend);
   if(car)limit*=Mathf.Lerp(.32f,.78f,seat);
   var goal=new Vector3(nod,yawGoal,Mathf.Clamp(-.18f*yawGoal+rest*1.75f*Mathf.Sin(age*1.23f),-5,5))*limit;
   // Feed handset attention through the existing neck and ponytail
   // dynamics, including the return to the player's normal line of sight.
   var handset=player.ActivePhone;
   if(handset!=null)goal=handset.ReadingAngle*limit;
   headAngles=Vector3.SmoothDamp(headAngles,goal,ref headSpeed,handset!=null?.069f:.126f,186,dt);
   // Eyes acquire a target before the neck settles. The iris never moves the lids.
   var look=new Vector2((yawGoal-headAngles.y)*.051f+.21f*idleLook,
      -(pitch-headAngles.x)*.026f-.38f*inspect+.08f*rest*Mathf.Sin(age*2.84f));
   if(handset!=null)look=handset.ReadingGaze;
   fixation=Vector2.SmoothDamp(fixation,Vector2.ClampMagnitude(look,1),ref eyeSpeed,.042f,28,dt);
   return Quaternion.Euler(headAngles);
  }
  float stancePhase,shoulderReady;
  readonly Vector3[] displayScales=new Vector3[3];
  readonly Transform[] displayParts=new Transform[3];
  readonly Vector3[] displayPositions=new Vector3[3];
  ValleyHands.Chain displayLeft,displayRight;
  internal float StockGap,DisplayFactor=1;
  internal Vector3 DisplayCorrection;
  // The on-foot hand and the view-model hand share a chain. Keep the
  // world-sized presentation scale scoped to the unoccupied pair.
  readonly Transform[] bareFrames=new Transform[2];
  readonly Vector3[] bareScale=new Vector3[2];
  void SizeBareHand(int i,Transform frame){
   if(!bareFrames[i]){
    bareFrames[i]=frame;bareScale[i]=frame.localScale;
   }
   float scale=frame.parent?Mathf.Abs(frame.parent.lossyScale.y):1;
   frame.localScale=bareScale[i]*(Mathf.Abs(root.lossyScale.y)/Mathf.Max(.001f,scale));
  }
  internal void RestoreDisplay(){
   for(int i=0;i<2;i++){
    if(bareFrames[i])bareFrames[i].localScale=bareScale[i];
    bareFrames[i]=null;
   }
   if(!displayParts[0])return;
   displayLeft.RestoreGrip();displayRight.RestoreGrip();
   for(int i=0;i<3;i++){
    if(displayParts[i]){
     displayParts[i].localScale=displayScales[i];
     displayParts[i].localPosition=displayPositions[i];
    }
    displayParts[i]=null;
   }
  }
  void FitDisplay(ValleyEquipment gear,ValleyHands.Chain l,ValleyHands.Chain r,Vector3 anchor,float factor){
   displayParts[0]=gear.PresentationRoot;
   displayParts[1]=l.frame;displayParts[2]=r.frame;
   displayLeft=l;displayRight=r;
   for(int i=0;i<3;i++){
    displayScales[i]=displayParts[i].localScale;
    displayPositions[i]=displayParts[i].localPosition;
   }
   var rig=displayParts[0];
   l.FitDisplay(anchor,factor,gear.SupportHand.HasValue?gear.FingerTargets(true):null,
    gear.Selected is 11 or 12 or 13 or 14 or 15 or >=18 and <=29 and not 25 or 35 or 36 or ValleyEagle.G11 or ValleyEagle.FFAR or ValleyEagle.Model700 or ValleyEagle.SCAR or ValleyEagle.TEC9,gear.Selected==15,gear.Selected is 1 or 2 or 3 or 32);
   r.FitDisplay(anchor,factor,gear.FingerTargets(false),refit:gear.Selected is 1 or 2 or 3 or 32);
   rig.position=anchor+(rig.position-anchor)*factor;
   rig.localScale*=factor;

   DisplayFactor=factor;
  }
  void PoseBody(float dt){
   var data=ValleyNajinAssets.Data;var s=data.skeleton;
   bool full=player.FlightView||owner&&owner.ThirdPerson||player.RiseExternal||LaunchCameraOutside()||
     player.Car&&(player.Car.Scout?!player.Car.localSeat.Settled:!player.Car.Ready);
   ExternalBodyFrame=full;
   var bike=player.Bicycle;if(bike&&bike!=previousBike){bike.visualRider.UseYunmiBody();previousBike=bike;}
   BicycleAnatomy=bike?ValleyCycleAnatomy.FromBike(bike):null;
   root.SetPositionAndRotation(bike?bike.transform.position:transform.position,bike?Quaternion.LookRotation(bike.Forward,bike.transform.up):transform.rotation);
   Vector3 CyclePoint(Vector3 q)=>root.InverseTransformPoint(ValleyCycleAnatomy.WorldPoint(bike,q));
   var shift=ValleyGait.Flight(strideMix,false,true);
   var grade=player.Car||bike||player.Seated||player.lifting||player.Swimming||
       player.Prone||player.lowEntry.Active||player.RisingFromFall?default:player.groundGrade;
   // The input can toggle the gait distance instantly, before the hips
   // accelerate. Ease only the reach envelope; keep cadence distance-locked.
   float run=shift.x;
   // At a walk a half cycle covers one world step. Convert it to rig
   // length before limiting reach. Blend back to the original fast envelope.
   float slowWalk=player.DriveContacts?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.28f,2.40f,speed)):0;
   float strideTarget=player.DriveContacts?
       Mathf.Min(player.GaitStepDistance*Mathf.Lerp(.58f,.56f/ChildScale,slowWalk),Mathf.Lerp(WalkReach,.318f,run)*grade.ReachScale):
       player.GaitStepDistance*Mathf.Lerp(.355f,.263f,run);
   strideEnvelope=speed<.12f||strideEnvelope<=0?strideTarget:Mathf.MoveTowards(strideEnvelope,strideTarget,dt*.64f);
   float stride=Mathf.Min(strideEnvelope,speed*(player.DriveContacts?Mathf.Lerp(.168f,.68f,slowWalk):.14f));
   float travel=gaitBlend;
   float cycle=phase/(2*Mathf.PI);
   var gait=Vector3.Lerp(ValleyGait.At(0,cycle),ValleyGait.At(1,cycle),run);
   var rest=ValleyGait.At(3,age/4.1f);
   var crawl=ValleyGait.At(2,cycle);
   float upright=(1-prone)*(1-seat)*(1-crouch);
   float idle=(1-travel)*upright;
   float lateral=Mathf.Abs(moveDirection.x);
   bool flying=!player.Car&&!player.FlightFeet&&!player.Swimming&&!bike&&!player.Seated;
   // A spawn, descending stair or controller step can be a few centimetres
   // above contact. Avoid treating that short settling motion as a jump.
   // Keep deliberate take-off and the apex on the same uninterrupted arc.
   if(flying&&player.flight!=null)freeDrop=.23f;
            else if(!flying)freeDrop=0;
   else if(controller.velocity.y>1.4f)freeDrop=.21f;
   else freeDrop=Mathf.Min(.21f,freeDrop+Mathf.Max(0,-controller.velocity.y)*dt);
   if(!flying&&airborne>.45f)landing=Mathf.Clamp01(-previousDrop*.22f);
   previousDrop=controller.velocity.y;
   airborne=Mathf.MoveTowards(airborne,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.087f,.194f,freeDrop)),dt*9);
   flightTime=flying?Mathf.Clamp01((5-controller.velocity.y)/10):0;
   landing=Mathf.MoveTowards(landing,0,dt*4);
   var leap=ValleyGait.Flight(flightTime,true)*airborne;
   float effort=run*travel*upright*(1-airborne)*(1-waterBlend);
   var loaded=ValleyGait.Loaded(cycle)*effort;
   float seatedHeight=player.Car?.14f:player.Seated?(player.Seated.kind=="cushion"?.16f:.52f):.52f;
   var hip=new Vector3(gait.y*.017f*travel+rest.x*.009f*idle,s.hipHeight-.022f*travel-.032f*run+gait.z*(.013f+.014f*run)*travel+rest.z*.003f*idle,0);
   var low=ValleyGait.LowStep(cycle);
   float bent=crouch*travel*(1-seat)*(1-prone);
   hip.y-=loaded.x+landing*.088f+(.028f*(1-run)+ValleyGait.Guard(cycle).z)*travel*upright*(1-airborne)*(1-waterBlend);
   float beat=phase-.46f;
   float push=Mathf.Cos(beat*2);
   hip.y-=effort*(.021f*push+.004f*Mathf.Sin(beat*4));
   hip.z+=effort*(.012f*Mathf.Sin(beat*2)-.013f);
   hip.x+=effort*.009f*Mathf.Cos(beat);
   float shiftWeight=Mathf.Sin(age*1.18f)*idle*(1-airborne)*(1-waterBlend);
   hip.x+=gait.y*effort*.017f+shiftWeight*.014f;
   hip=Vector3.Lerp(hip,new Vector3(gait.y*.024f*travel,.43f+low.z*.018f*travel,-.13f),crouch);
   hip=Vector3.Lerp(hip,new Vector3(0,seatedHeight,0),seat);
   hip=Vector3.Lerp(hip,new Vector3(crawl.y*.025f*travel,.235f+.01f*crawl.z*travel,0),prone);
   var stroke=player.StrokeCycle;
   float roll=Mathf.Sin(stroke*2*Mathf.PI)*(1-diveBlend);
   var waterTurn=Quaternion.Euler(swimPitch,0,roll*14);
   hip=Vector3.Lerp(hip,new Vector3(0,.53f+.023f*Mathf.Cos(stroke*4*Mathf.PI),-.19f),waterBlend);
   var floorStyle=player.ActivePistolFloorStyle;
   floorRoll=Mathf.Lerp(floorRoll,floorStyle==1?87:floorStyle==2?180:0,1-Mathf.Exp(-dt*12));
   var entry=player.lowEntry;
   kneel=Mathf.Lerp(kneel,(player.KneelingStyle||player.SlideKnee)&&speed<.14f?crouch:0,1-Mathf.Exp(-dt*12));
   float recovering=player.RiseBrace*(1-prone);
   if(recovering>0){
    kneel=Mathf.Max(kneel,recovering);
    hip+=new Vector3(.028f*player.RiseSide,-.058f,.062f)*recovering;
   }
   if(entry.Active){
    kneel=entry.dive?0:entry.Lower;
    hip.y+=(entry.dive?.117f:.037f)*entry.Float-.035f*entry.Brace;
    hip.z+=(entry.dive?.147f:.064f)*entry.Float;
   }
   var impulse=player.momentum.pose*upright*(1-airborne)*(1-waterBlend);
   if(!wasBraking&&impulse.z>0)brakeLeft=Vector3.Dot(bones[19].position-bones[20].position,root.forward)>0;
   wasBraking=impulse.z>0;
   hip.y-=impulse.y;
   hip.z+=impulse.x*.004f-impulse.y*.32f;
   float barLean=0;
   if(bike){
    hip=CyclePoint(BicycleAnatomy.Hip);
    // The bicycle reference uses a longer arm than this character. Roll
    // forward onto the saddle as the grips settle, retaining the recorded
    // hip motion and the push-off when a foot returns to the ground.
    var frame=BicycleAnatomy;
    float grasp=Mathf.SmoothStep(0,1,Mathf.Max(frame.Left.Grip,frame.Right.Grip));
    float sit=Mathf.Clamp01(frame.Pose.Seat);
    var centre=(CyclePoint(frame.Left.Wrist)+CyclePoint(frame.Right.Wrist))*.5f;
    float advance=Mathf.Clamp(centre.z-hip.z-.52f,0,.114f);
    hip+=new Vector3(Mathf.Clamp((centre.x-hip.x)*.64f,-.044f,.044f),-.047f*sit,advance)*grasp;
    barLean=Mathf.Lerp(0,Mathf.Clamp(39+74*(centre.z-hip.z-.46f),35,54),grasp);
   }
   hip.y-=player.LiftBend*.26f;
   var gear=player.Equipment;
   // The lead foot plants first. Transfer the weight before drawing the rear foot in.
   bool standing=!player.Car&&!bike&&!player.lifting&&!player.Seated&&!player.Swimming&&!entry.Active;
   bool aiming=standing&&gear!=null&&gear.Visible&&(gear.Selected<30||ValleyEagle.IsFirearm(gear.Selected))&&(gear.Aim>.06f||gear.FlagSelected&&!gear.Busy);
   bool guarding=standing&&player.CloseWeapon;
   // Retain a staggered, flexed base while a supported firearm is drawn.
   // Cycling the sights or firing from low ready must not close the feet.
   bool carrying=standing&&gear!=null&&gear.Visible&&gear.Draw>.65f&&
     (gear.Selected is 1 or 2 or 3||ValleyEagle.IsFirearm(gear.Selected));
   shoulderReady=Mathf.MoveTowards(shoulderReady,aiming||guarding?1:0,dt*4.6f);
   float alert=Mathf.Lerp(.68f,1,Mathf.SmoothStep(0,1,shoulderReady));
   float stanceTarget=(carrying||aiming||guarding)&&speed<.14f?1:0;
   stancePhase=standing?Mathf.MoveTowards(stancePhase,stanceTarget,dt*(stanceTarget>0?3.05f:4.1f)):0;
   float stable=upright*(1-airborne)*(1-waterBlend)*(1-travel);
   float lead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.54f,stancePhase));
   float rearStep=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1,stancePhase));
   float brace=stable*Mathf.SmoothStep(0,1,stancePhase)*alert;
   // Start the firing base during the approach. Fade into the split
   // stationary stance as each foot steps into place, not when speed
   // first crosses the stop threshold. Both planted-foot solvers must
   // sample the same lateral lane, including a crouched walking shot.
   float lowReady=carrying?crouch:0;
   float movingBase=standing?Mathf.Clamp01(Mathf.Max(shoulderReady,lowReady)*(1-run)*(1-prone)*(1-seat)*(1-airborne)*(1-waterBlend)):0;
   // A running landing is nearer the line of travel than the hip socket.
   // Keep the wide split stance for firing, braking and lateral movement.
   // Both the plant anchor and swing endpoint must use the same track.
   float unloadedWalk=.46f*(1-run)*travel*upright*(1-airborne)*(1-waterBlend)*(1-movingBase);
   float track=standing&&!OldRunTrack?(effort+unloadedWalk)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.97f,moveDirection.z))*
       (1-Mathf.Clamp01(impulse.z*6))*(1-Mathf.Clamp01(player.StrikeWeight*3)):0;
   float Lane(int sign)=>.046f*movingBase*(1-stable*(sign<0?lead:rearStep))-
       track*(.053f-.006f*grade.Down);
   float FootLimit(int sign)=>Mathf.Lerp(Mathf.Max(Mathf.Lerp(.054f,.076f,lateral)+.018f*effort,
       Mathf.Lerp(.054f,.115f,movingBase*(1-stable*(sign<0?lead:rearStep)))),.031f,track);
   float HeelPath(float angle){
    float old=(.016f+.008f*Mathf.Sin(angle))*effort;
    if(track<=0)return old;
    // Leave space for the returning shoe beside the opposite shin.
    // The excursion and both derivatives vanish on the support arc.
    float flight=Mathf.InverseLerp(ReviewDuty,1,Mathf.Repeat(angle/(2*Mathf.PI),1));
    float curve=4*flight*(1-flight);
    // The long trainer has a deeper padded collar than the uniform
    // boot. Clear its toe as the feet pass, not through the entire
    // recovery. Only the unloaded ankle moves off its footprint.
    float crest=curve*curve*curve;
    float margin=FieldUniform.Role==FieldRole.Najin?.074f:.055f;
    return Mathf.Lerp(old,crest*(.030f+margin*crest),track);
   }
   hip.y-=.019f*movingBase*(1-stable)*(1-crouch);
   var transfer=guarding?player.melee.WeightShift*stable:Vector3.zero;
   var bendHit=player.meleeLean!=0?player.MeleeBend:Vector2.zero;
   hip+=transfer+new Vector3(.035f*bendHit.x,-.04f*bendHit.magnitude,.035f*bendHit.y)*stable;
   float frontLift=Mathf.Sin(lead*Mathf.PI),backLift=Mathf.Sin(rearStep*Mathf.PI);
   hip+=new Vector3(.019f*frontLift-.023f*backLift,-.012f*(frontLift+backLift),0)*stable;
   hip+=new Vector3(-.016f,-.054f,.014f)*brace;
   ReviewDuty=ContactDuty(stride);
   float heelPhase=Mathf.Repeat(cycle,.5f)/ReviewDuty;
   float driveWeight=standing&&player.FlightFeet?upright*travel*(1-waterBlend)*(1-airborne):0;
   // The authored sway peaks near the middle of the swing. Shift the
   // pelvis toward the weight-bearing leg while its shoe is still planted,
   // retaining a little follow-through from the capture and the idle offset.
   float loadSide=-Mathf.Cos(phase-Mathf.PI*ReviewDuty);
   float gaitSide=gait.y*.017f*(travel+effort)+.009f*effort*Mathf.Cos(beat);
   float stepWeight=driveWeight*(1-Mathf.Clamp01(impulse.z*5));
   hip.x+=.64f*stepWeight*(loadSide*Mathf.Lerp(.021f,.017f,run)-gaitSide);
   float accel=dt>0?Mathf.Clamp((speed-previousPace)/(dt*14),-1,1):0;
   previousPace=speed;
   forwardLoad=Mathf.Lerp(forwardLoad,accel,1-Mathf.Exp(-dt*9));
   float pressure=Mathf.Clamp01(heelPhase);
   float launch=Mathf.Sin(pressure*Mathf.PI);
   // Never invert the flight curve in double support or insert a bounce
   // when a brief flight interval opens at the walk-to-jog transition.
   float floatPhase=ReviewDuty>=.5f?0:Mathf.Sin(Mathf.PI*Mathf.InverseLerp(1,.5f/ReviewDuty,heelPhase))
       *Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,.36f,ReviewDuty));
   float thrust=driveWeight*moveDirection.z;
   hip.z+=thrust*(.014f*Mathf.Sin((pressure-.5f)*2*Mathf.PI)+.023f*forwardLoad);
   // Absorb the landing before pushing off. Keep the thigh and shin within
   // reach at heel strike, then let the centre of mass rise in flight.
   float height=s.hipHeight-Mathf.Lerp(.075f,.080f,run)-.019f*launch+floatPhase*Mathf.Lerp(.027f,.068f,run);
   if(player.DriveContacts){
    // A smooth compression followed by unloading through the ankle. Ease
    // both ends of flight so there is no vertical velocity step at contact.
    float compression=Mathf.Sin(Mathf.PI*pressure);
    height=s.hipHeight-Mathf.Lerp(.086f,.094f,run)-(.020f+.008f*run-.012f*grade.Down)*compression*compression
      +Mathf.SmoothStep(0,1,floatPhase)*(Mathf.Lerp(.024f,.051f,run)-.014f*grade.Down*run);
   }
   hip.y=Mathf.Lerp(hip.y,height,stepWeight);
   var course=root.InverseTransformDirection(grade.Direction);
   float gradeWeight=(1-airborne)*(1-seat)*(1-prone)*(1-.62f*crouch)*(1-player.StrikeWeight);
   hip+=(course*grade.Shift-Vector3.up*grade.Sink(pressure))*gradeWeight;
   // A fast, level stride reaches the heel before the pelvis has crossed
   // it. Bring the pelvis forward and start flexion in terminal swing.
   // This eases the reach constraint without sliding either planted sole.
   // Cross-fade into the independent ascent and descent curves on ramps.
   if(player.DriveContacts&&stepWeight>0&&run>0&&track>0){
    float level=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.35f,grade.Weight));
    float q=Mathf.Repeat(cycle,.5f);
    float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.275f,.492f,q));
    float recovery=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.006f,.149f,q));
    float preload=(approach+recovery)*level*stepWeight*track*run;
    hip+=(moveDirection*.034f-Vector3.up*.041f)*preload;
   }
   if(player.DriveContacts&&grade.Down>.001f&&stepWeight>0){
    // The next heel touches the lower surface before the hip has passed
    // over it. Start transferring weight in the last swing instead of
    // dropping the pelvis on the first planted frame. The planted shoe
    // keeps the world-space contact from the sole solver.
    float q=Mathf.Repeat(cycle+.013f*run,.5f);
    float entering=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.203f,.485f,q));
    float leaving=Mathf.SmoothStep(1,0,q/Mathf.Lerp(.190f,.144f,run));
    float catchLoad=entering+leaving;
    // At shuffling speed the leading shoe stays close enough to the
    // hip to need little preparation, even on a steeper descent.
    float paceLoad=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1.15f,speed));
    float gradeLoad=Mathf.SmoothStep(0,1,grade.Down/.29f)*paceLoad*stepWeight*gradeWeight;
    float overHeel=(.043f+.011f*run+.020f*grade.Steep)*catchLoad;
    float drop=(.044f+.003f*run+.025f*grade.Steep)*catchLoad
      -Mathf.Lerp(.012f,.021f,run)*launch*launch
      +.015f*run*Mathf.SmoothStep(0,1,floatPhase);
    hip+=(course*overHeel-Vector3.up*drop)*gradeLoad;
   }
   float leanDrive=thrust*(Mathf.Lerp(2.6f,4.3f,run)+6*forwardLoad+1.7f*launch);
   ReviewLean=leanDrive;
   var torso=Quaternion.Euler(Mathf.Lerp((2+5*(1-run))*travel,20,crouch)*(1-seat)*(1-prone)+90*prone,
    -gait.x*(4+3*run)*travel*upright+rest.x*1.4f*idle,
    gait.y*1.8f*travel*upright+rest.y*.8f*idle+crawl.y*6*travel*prone);
   torso*=Quaternion.Euler(leanDrive+8*brace,16*brace,-1.8f*brace);
   if(recovering>0)torso*=Quaternion.Euler(31*recovering,8*player.RiseSide*recovering,-5*player.RiseSide*recovering);
   var drive=ValleyGait.Drive(cycle);
   float sprint=run*travel*upright;
   // The Blender pitch is the entire lean. Never add arm drive to the spine.
   float incline=shift.y*travel*upright*(1-waterBlend);
   float load=impulse.x-impulse.y*28+(ValleyGait.Loaded(cycle).y-2)*incline+landing*8;
   torso*=Quaternion.Euler(rest.z*1.1f*idle+load,-drive.y*3.5f*sprint-loaded.z+shiftWeight*1.7f,drive.y*3*sprint-shiftWeight*.85f);
   torso*=Quaternion.Euler((4.1f+1.8f*Mathf.Sin(beat*2-.27f))*effort,
      -4.5f*Mathf.Cos(beat-.31f)*effort,1.25f*Mathf.Sin(beat)*effort);
   torso*=Quaternion.Euler(-low.z*2*bent,-low.x*6*bent,gait.y*3*bent);
   var slopeLean=grade.Lean(torso*(Rest(16)-Rest(0)),course,run,pressure,
       gradeWeight*(aiming?.73f:1));
   torso=slopeLean*torso;
   var recoil=player.shotMotion.Step(dt)*(1-.36f*kneel-.60f*prone)*(1-waterBlend);
   hip.z-=.021f*recoil.x;
   torso*=Quaternion.Euler(-5.8f*recoil.x,2.35f*recoil.x+1.9f*recoil.y,2.6f*recoil.y);
   var lyingRotation=Quaternion.AngleAxis(floorRoll*prone,Vector3.forward);
   torso=Quaternion.AngleAxis(-player.CoverLean,Vector3.forward)*lyingRotation*torso;
   if(player.lifting)torso=Quaternion.Euler(50*player.LiftBend,0,0)*torso;
   if(bike)torso=Quaternion.Euler(Mathf.Max(Mathf.Max(22,barLean),BicycleAnatomy.Pose.Lean*Mathf.Rad2Deg)+bike.Motion.Transfer*5,0,0);
   float strikeTurn=player.CloseWeapon?player.melee.Twist:0;
   bool utility=bike&&(player.CycleMelee||player.CycleWand);
   if(bike)riderReach.Step(player,dt,utility&&!player.CloseWeapon?player.CyclePitch:default,ref torso);
   else{
    riderReach.Reset();
    if(player.CloseWeapon)torso=Quaternion.Euler(6*Mathf.Abs(strikeTurn)+transfer.z*78,strikeTurn*38,-transfer.x*63)*torso;
   }
   if(player.meleeLean!=0)torso=Quaternion.Euler(12*bendHit.y,3*bendHit.x,-14*bendHit.x)*torso;
   torso=Quaternion.Slerp(torso,waterTurn*Quaternion.Euler(85+5*diveBlend,0,0),waterBlend);
   if(entry.Active){
    float catchWeight=entry.Brace;
    torso*=Quaternion.Euler((entry.dive?21:12)*entry.Float-5*catchWeight,
       (entry.dive?-5:9)*entry.Float,(entry.dive?4:-6)*catchWeight);
   }
   var turn=turnResponse.Step(root.eulerAngles.y,dt,!bike&&!player.Car&&!player.lifting)*upright*(1-airborne)*(1-waterBlend);
   torso*=Quaternion.Euler(0,-turn.x,-turn.y*.19f*travel);
   float lowWeight=Mathf.Max(crouch,prone)*(1-waterBlend)*(1-seat)*(1-airborne)*(1-Mathf.Clamp01(Mathf.Abs(floorRoll)/40));
   if(player.Car||bike||entry.Active||player.lifting)lowWeight=0;
   float facingYaw=root.eulerAngles.y;
   lowTurn.Step(facingYaw,dt,lowWeight,prone>.5f);
   var pelvicTurn=Quaternion.Euler(0,lowTurn.Lag+10*brace+5.2f*effort*Mathf.Cos(beat)+13*strikeTurn*stable,
       -2.25f*effort*Mathf.Sin(beat)-transfer.x*48);
   pelvicTurn=Quaternion.Slerp(Quaternion.identity,slopeLean,.29f)*pelvicTurn;
   hip=Quaternion.Euler(0,lowTurn.Lag,0)*hip;
   // Shift over the supporting foot and counter-rotate the chest. The
   // ankle goal remains relative to the moving right hip in both cameras.
   float kickPhase=player.StrikePhase;
   float kickLoad=(!bike&&!player.Car)?Mathf.SmoothStep(0,1,player.StrikeWeight):0;
   float kickReach=Mathf.SmoothStep(0,1,(kickPhase-.145f)/.265f)*(1-Mathf.SmoothStep(0,1,(kickPhase-.59f)/.255f));
   if(kickLoad>0){
    float balance=kickLoad*(1-prone);
    hip+=new Vector3(-.029f,0,.094f)*balance;
    pelvicTurn=Quaternion.Euler(0,-19*balance,26*balance)*pelvicTurn;
    torso=Quaternion.Euler(-13*balance,9*balance,6*balance)*torso;
   }
   // Account for both soles before placing the spine. Slow walking and
   // stopping across a slope can load two feet on different levels.
   FootPlant leftPlant=default,rightPlant=default;
   float sink=0;
   bool quietFeet=speed<=.12f&&stancePhase<.001f;
   bool canYield=standing&&player.FlightFeet&&(speed>.12f||quietFeet)&&crouch<.0001f&&prone<.0001f&&seat<.0001f&&
       kneel<.0001f&&airborne<.0001f&&waterBlend<.0001f&&impulse.z<=.001f&&player.StrikeWeight<.0001f;
   bool carryToe=canYield&&!quietFeet&&player.DriveContacts;
   float rolling=0;
   if(carryToe&&run>0&&track>0&&!entry.Active&&!grade.OnTread&&!bike){
    // The instantaneous and filtered travel headings must both agree
    // with the body. Reverse steps, skid turns and strafing retain Plant.
    float heading=Mathf.Min(Vector3.Dot(root.forward,worldVelocity.normalized),
                            Vector3.Dot(root.forward,grade.Direction));
    rolling=run*track*(1-grade.Steep)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.99f,heading));
   }
   float uphillOrigin=UphillOrigin(rolling,run,grade);
   if(!carryToe)leftToe=rightToe=default;
   if(canYield)for(int side=-1;side<=1;side+=2){
    float a=phase+(side<0?0:Mathf.PI);
    if(!quietFeet&&Mathf.Repeat(a/(2*Mathf.PI),1)>=ReviewDuty)continue;
    var restSole=Rest(side<0?19:20);
    restSole.x+=side*Lane(side);
    restSole.z-=uphillOrigin;
    var foot=restSole;
    var plant=new FootPlant{loaded=true};
    if(!quietFeet){
     foot=MovingAnkle(restSole,a,stride,run,out _,out plant.pitch);
     foot.x+=side*HeelPath(a);
    }
    foot=Plant(side,foot,!quietFeet,carryToe,a,restSole+moveDirection*(stride+grade.Lead),out float anchored);
    float limit=FootLimit(side);
    foot.x=side*Mathf.Clamp(side*foot.x,limit,.24f);
    float surface=GroundedAnkleHeight(new Vector3(foot.x,0,foot.z),out plant.normal,out var supportFloor);
    if(rolling*anchored>0){
     float progress=Mathf.Repeat(a/(2*Mathf.PI),1)/ReviewDuty;
     float pitch=SupportPitch(progress,run,rolling*anchored,grade);
     if(RollFoot(ref foot,ref surface,ref plant.normal,supportFloor,side,limit,pitch,rolling*anchored)){
      bool uniform=FieldUniform.Role!=FieldRole.Najin;
      foot.y+=ValleyOutsole.HeelLift(pitch,false,uniform,side>0)-ValleyOutsole.HeelLift(plant.pitch,false,uniform,side>0);
      plant.pitch=pitch;
     }
    }
    foot.y=surface+foot.y/Mathf.Max(.82904f,plant.normal.y);
    plant.point=foot;
    if(side<0)leftPlant=plant;else rightPlant=plant;
    if(quietFeet&&plant.normal.y>.9999f&&Mathf.Abs(surface)<.012f)continue;
    var pivot=hip+pelvicTurn*lyingRotation*Quaternion.Euler(0,loaded.z*.7f,0)*(Rest(side<0?7:9)-Rest(0));
    var d=pivot-foot;
    float reach=s.thigh+s.shin-.006f;
    float excess=d.y-Mathf.Sqrt(Mathf.Max(0,reach*reach-d.x*d.x-d.z*d.z));
    sink=Mathf.Max(sink,Mathf.Min(excess,.078f+.064f*grade.Weight));
   }
   // Release through toe-off rather than snapping back to full height.
   stanceCompression=canYield?Mathf.MoveTowards(stanceCompression,sink,dt*(sink>stanceCompression?1.7f:.57f)):0;
   // On an abrupt ramp entrance release the pelvis slowly, but never let
   // a filtered descent pull the loaded foot back up towards the hip.
   if(grade.Weight>.04f)stanceCompression=Mathf.Max(stanceCompression,sink);
   hip.y-=stanceCompression;
   Vector3 CycleAnkleTarget(bool isLeft){
    var rider=BicycleAnatomy;
    var arm=isLeft?rider.Left:rider.Right;
    var up=ValleyCycleAnatomy.WorldDirection(bike,arm.ShoeMatrix.MultiplyVector(Vector3.up));
    return CyclePoint(isLeft?rider.Pose.Left:rider.Pose.Right)+root.InverseTransformDirection(up)*s.ankleOffset;
   }
   if(bike&&ValleyBicycle.Fit168){
    // Slide off the saddle onto the loaded leg at stops. Keep both crank
    // targets and both bone lengths; resolve reach once before the spine.
    var riderPose=BicycleAnatomy.Pose;
    float blendPedal=Mathf.SmoothStep(0,1,riderPose.Grip);
    float pedalLoad=Mathf.Clamp(riderPose.RightGround-riderPose.LeftGround,-1,1);
    hip+=new Vector3(.072f*pedalLoad,0,.04f*Mathf.Abs(pedalLoad))*blendPedal;
    var hipAxes=pelvicTurn*lyingRotation*Quaternion.Euler(0,loaded.z*.7f,0);
    float legReach=s.thigh+s.shin-.006f,excess=0;
    for(int leg=0;leg<2;leg++){
     var deltaHip=hip+hipAxes*(Rest(leg==0?7:9)-Rest(0))-CycleAnkleTarget(leg==0);
     float vertical=Mathf.Sqrt(Mathf.Max(0,legReach*legReach-deltaHip.x*deltaHip.x-deltaHip.z*deltaHip.z));
     excess=Mathf.Max(excess,deltaHip.y-vertical);
    }
    hip.y-=Mathf.Min(.17f,excess)*Mathf.SmoothStep(0,1,excess/.004f)*blendPedal;
   }
   var scoutSeat=player.Car&&player.Car.Scout?player.Car.localSeat:null;
   if(scoutSeat!=null){
    // The wide helmet and outer sleeve share the narrow space under the
    // side glass. Move the pelvis before the limbs, leaving foot and rim
    // targets fixed. Release the bias when changing seats or leaning out.
    float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.764f,scoutSeat.enter));
    settle*=scoutSeat.transfer*(1-scoutSeat.lean)*(1-scoutSeat.rise);
    var cabin=player.Car.transform;
    var inside=cabin.TransformVector(-scoutSeat.Side*.056f,0,0);
    hip+=root.InverseTransformVector(inside)*settle;
    // Feed the hip around the padded backrest while the shoulders still
    // face inward. Allow more headroom at the compact roof's A-pillar.
    float across=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.495f,scoutSeat.enter))*
     (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.685f,scoutSeat.enter)));
    float lowRoof=Mathf.InverseLerp(1.69f,1.55f,player.Car.Headroom);
    float through=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,.684f,scoutSeat.enter))*
     (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.727f,.918f,scoutSeat.enter)));
    // Before turning forward keep the leading shoulder and cap behind
    // the A-pillar. In back, pass below the rail and behind the B-pillar.
    // End this clearance arc before reaching for the wheel or leaning out.
    float crossing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,.60f,scoutSeat.enter))*
     (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,.77f,scoutSeat.enter)));
    float rear=player.Car.RearTub(scoutSeat);
    float aft=scoutSeat.index<2?.101f:.036f+.044f*rear;
    float down=.042f+.041f*lowRoof+.034f*rear;
    var slide=new Vector3(-scoutSeat.Side*.047f*crossing,-.048f*lowRoof*through-down*crossing,
     (scoutSeat.index<2?.062f:.014f)*across-aft*crossing);
    slide+=player.Car.EntryClearance(scoutSeat,FieldUniform.Role==FieldRole.Najin)*crossing;
    if(scoutSeat.index<2&&FieldUniform.Role==FieldRole.Najin&&cap&&cap.gameObject.activeSelf){
     // Keep the visor on the near side of the central passenger at
     // half entry. End the shift before settling or opening a window.
     float draw=player.Car.LowWindshield?.071f:.044f;
     slide+=new Vector3(scoutSeat.Side*draw,0,-.039f)*crossing;
    }
    if(rear>0){
     // Stow the tail and rear plate ahead of the rear wheel case.
     float rearSettle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.709f,scoutSeat.enter));
     slide+=new Vector3(-.052f*scoutSeat.Side,0,.061f)*rearSettle;
    }
    hip+=root.InverseTransformVector(cabin.TransformVector(slide))*scoutSeat.transfer*(1-scoutSeat.lean)*(1-scoutSeat.rise);
   }
   if(player.Car&&!player.Car.Scout){
    // Seat the pelvis before deriving the spine, knee and shoulder transforms.
    float settled=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.96f,player.Car.Board));
    hip+=new Vector3(.054f,.009f,.042f)*settled;
   }
   Bone(0,hip,pelvicTurn*Quaternion.Slerp(lyingRotation*Quaternion.Euler(90*prone+load*.8f*upright,loaded.z*.42f-turn.y,0),waterTurn*Quaternion.Euler(90,0,0),waterBlend));
   if(player.Car){
    float tuck=player.Car.BendIn(scoutSeat);
    float duck=scoutSeat!=null?16*Mathf.Sin(scoutSeat.rise*Mathf.PI):player.Car.ClearHeader(player.Car.Board);
    if(scoutSeat!=null&&scoutSeat.index<2&&player.Car.LowWindshield&&cap&&cap.gameObject.activeSelf&&FieldUniform.Role==FieldRole.Najin){
     // Clear the sloping glass with the brim as the driver straightens.
     duck-=12f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.595f,.758f,scoutSeat.enter))*(1-scoutSeat.lean)*(1-scoutSeat.rise);
    }
    torso=Quaternion.Euler(34*tuck+duck,0,player.Car.CrewRoll()*seat)*torso;
   }
   if(scoutSeat!=null&&scoutSeat.lean>0){
    var outside=root.InverseTransformDirection(player.Car.transform.right*scoutSeat.Side);
    hip-=outside*(.27f*scoutSeat.lean);
    torso=Quaternion.AngleAxis(28*scoutSeat.lean,Vector3.Cross(Vector3.up,outside))*torso;
   }
   foreach(int i in torsoBones){
    float weight=Mathf.InverseLerp(Rest(0).y,Rest(16).y,Rest(i).y);
    var spine=torso*Quaternion.Euler(0,(turn.x-turn.y)*(1-weight),0);
    spine=Quaternion.Euler(0,lowTurn.Lag*(1-weight)*.45f,0)*spine;
    // Let the lumbar spine share the pelvic counter-rotation. Keep chest
    // and clavicle anchors on their existing path so the hand solve and
    // both spine segment lengths are independent of this distribution.
    var spinePoint=hip+spine*(Rest(i)-Rest(0));
    if(i==15&&stepWeight>.001f)
     spine=Quaternion.Slerp(spine,bones[0].localRotation,.44f*stepWeight);
    Bone(i,spinePoint,spine);
   }
   Bone(31,hip+Vector3.up*(.10f*Mathf.Clamp01(crouch+seat*.8f)*(1-prone)),Quaternion.Euler(90*prone+load*.8f*upright,0,0));

   var headTurn=torso*Quaternion.Euler(-72*prone-8*crouch-18*recovering-.78f*load-1.6f*shift.z*upright-4*travel*(1-run)*upright,drive.y*2*sprint+turn.x*1.35f,turn.y*.12f*travel);headTurn=Quaternion.Slerp(headTurn,waterTurn*Quaternion.Euler(34+27*diveBlend,roll*17,0),waterBlend);
   headTurn*=Quaternion.Euler(-.50f*leanDrive-6*brace,-15*brace,1.3f*brace);
   headTurn*=Quaternion.Euler(4.7f*recoil.x-1.52f*recoil.z,-1.63f*recoil.x,-1.8f*recoil.y);
   if(bike)headTurn*=Quaternion.Euler(-.86f*barLean,0,0);
   // Share head pitch across the cervical chain while preserving neck length.
   var neck=hip+torso*(Rest(16)-Rest(0));
   headTurn*=Quaternion.Euler(-3.2f*effort,4.5f*effort*Mathf.Cos(beat-.31f),-1.1f*effort*Mathf.Sin(beat));
   if(bike){headTurn*=Quaternion.Euler(0,player.BikeLook*.86f,0);riderReach.CounterTurn(ref headTurn);}
   // Keep the gaze near the horizon. On a descent look slightly ahead of
   // the leading shoe while the torso gives way behind the support point.
   headTurn=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(slopeLean),.84f+.12f*grade.Down)*headTurn;
   var attention=LookMotion(dt,gear!=null?gear.Aim:0,effort,beat);
   var bend=Quaternion.Slerp(torso,headTurn,Mathf.Max(.42f*waterBlend+.38f*incline,.4f*grade.Weight))
      *Quaternion.Slerp(Quaternion.identity,attention,.36f);
   headTurn*=attention;
   // Translate both grips and the prop together, projecting into the intersection
   // of the two shoulder reach spheres before neck clearance and elbow IK.
   WristGap=PalmGap=CarryHeight=StockGap=0;DisplayFactor=1;
   Vector3 leadClavicle=default,mountClavicle=default;
   if(full&&gear!=null&&gear.Visible&&!player.Car&&!bike&&!player.Swimming&&!player.lifting){
    var leftGrip=player.hands.CurrentLeft;var rightGrip=player.hands.CurrentRight;
    // Discard view-space arm clamping before the full-body solve. Only locked
    // palms follow the contact point exactly during a handoff.
    if(leftGrip!=null)leftGrip.frame.position+=leftGrip.PalmError;
    if(rightGrip!=null)rightGrip.frame.position+=rightGrip.PalmError;
    Vector3 reachShift=default;
    var rightShoulder=hip+torso*(Rest(5)-Rest(0));
    float carry=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.76f,run))*(1-gear.Aim);
    if(entry.Active)carry=Mathf.Max(carry,(1-entry.Lower)*(1-gear.Aim));
    if(rightGrip!=null&&rightGrip.ContactActive&&rightGrip.GripLocked){
     var reach=root.InverseTransformPoint(rightGrip.frame.position)-rightShoulder;
     reachShift.y=-Mathf.Max(0,reach.y+.056f)*carry;
     reachShift.z=Mathf.Max(0,.25f-reach.z)*carry;
    }
    // Keep the rear sight beneath the eyes until ADS. Leave the authored elevation
    // intact when aiming uphill, rather than flattening the barrel in world space.
    var eye=neck+bend*(Rest(2)-Rest(16));
    if(gear.Action==""&&rightGrip!=null&&rightGrip.GripLocked){
     var rear=root.InverseTransformPoint(gear.AimAnchor)+reachShift;
     var sightDir=root.InverseTransformDirection(player.view.transform.forward);
     float rise=Mathf.Clamp(sightDir.y*(rear.z-eye.z),-.20f,.20f);
     float ceiling=eye.y+rise-Mathf.Lerp(.147f,.026f,gear.Aim)-.081f*carry;
     reachShift.y-=Mathf.Max(0,rear.y-ceiling);
     // Reserve cheek clearance for the stock, especially with a bulky hood.
     // Move the complete grip pair before constraining either wrist.
     if(prone>.01f&&gear.Selected==1){
      float sideRoom=FieldUniform.Role==FieldRole.Najin?.141f:.169f;
      reachShift.x+=Mathf.Clamp(sideRoom+eye.x-rear.x,0,.16f)*prone;
      reachShift.y-=Mathf.Clamp(rear.y-eye.y+.10f,0,.074f)*prone;
     }
    }
    // View models are authored at a different scale than the shared body.
    // Keep both palms in the same similarity transform as the stock.
    bool tube=gear.FlagSelected;
    var butt=Vector3.zero;
    bool stock=gear.ShoulderEnd(out butt);
    if(!stock&&gear.Selected is 13 or 25){
     stock=true;
     butt=gear.WeaponRoot.TransformPoint(0,0,gear.Selected==25?-.22f:-.13f);
    }
    // Keep a handgun, both palms and the magazine at one body scale.
    // The first-person camera uses a separate authored viewmodel scale.
    if(!stock&&!tube&&gear.Selected is (>=6 and <=9) or ValleyEagle.TEC9&&leftGrip!=null&&rightGrip!=null){
     FitDisplay(gear,leftGrip,rightGrip,rightGrip.frame.position,gear.Selected==ValleyEagle.TEC9?.625f:.635f);
    }
    var pocket=rightShoulder;
    float mount=0;
    if((stock||tube)&&rightGrip!=null&&leftGrip!=null){
     var id=gear.Selected;
     if(tube)butt=gear.WeaponRoot.TransformPoint(0,-.081f,-.245f);
     float factor=id switch{
      1=>.70f,3=>.78f,5=>.53f,10 or 11=>.576f,12 or 13=>.475f,
      ValleyEagle.FN2000=>.529f,ValleyEagle.SCAR=>.494f,ValleyEagle.MP7=>.572f,
      ValleyEagle.G11=>.484f,ValleyEagle.FFAR=>.525f,ValleyEagle.Model700=>.482f,
      14 or 15 or 28=>.426f,21 or 23 or 25=>.527f,35 or 36=>.485f,>=18 and <=29=>.492f,_=>.45f};
     FitDisplay(gear,leftGrip,rightGrip,butt,factor);
     var point=root.InverseTransformPoint(butt);
     mount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.34f,.96f,gear.Draw));
     var forward=root.InverseTransformDirection(gear.WeaponRoot.forward);
     // Bring the support shoulder forward as the stock settles. This
     // protraction is shared by the reach solver and the skinned shoulder.
     // Both arm segments keep their rest lengths throughout the transition.
     float shoulderLoad=tube?0:mount*(1-.64f*prone);
     float lifted=gear.Aim*(1-.28f*carry);
     leadClavicle=torso*new Vector3(.011f,.012f+.015f*lifted,.052f)*shoulderLoad;
     mountClavicle=torso*new Vector3(.004f,.014f+.031f*lifted,-.008f)*shoulderLoad;
     rightShoulder+=mountClavicle;
     pocket=rightShoulder;
     bool scanned=ValleyEagle.IsSeries(id)||ValleyEagle.IsServiceGun(id)||ValleyEagle.IsBeltGun(id)||id>=10&&id<=29&&id!=16&&id!=17;
     var cushion=FieldUniform.Role==FieldRole.Najin?.103f:.120f;
     if(scanned)cushion-=.021f;
     pocket+=tube?new Vector3(.134f,.091f,.005f):
      new Vector3(-.014f,-.055f+.070f*lifted,cushion);
     if(scanned&&lifted>.001f&&gear.Action==""){
      // Sight height is different for each scan and scope. Lift the whole
      // assembly a little, keeping the grip, stock and eye coupled.
      var line=root.InverseTransformPoint(gear.AimAnchor)-point;
      var slope=Mathf.Clamp(forward.y*(pocket.z+line.z-eye.z),-.16f,.16f);
      var gap=eye.y+slope-.034f-line.y-pocket.y;
      float raise=Mathf.Clamp(gap,-.009f,.037f)*lifted*(1-.7f*prone);
      pocket.y+=raise;
      mountClavicle.y+=raise*.64f;
      rightShoulder.y+=raise*.64f;
     }
     if(tube){
      pocket.x=Mathf.Max(pocket.x,FieldUniform.Role==FieldRole.Najin?.254f:.303f);
      mount*=Mathf.SmoothStep(.64f,1,gear.ReviewFlagCase.Cradle);
     }
     pocket-=forward*(.008f*recoil.x);
     var offset=pocket-point;
     reachShift=Vector3.Lerp(reachShift,offset,mount);
    }
    // Use the same clavicle allowance as the arm solve below. Otherwise
    // the support hand unnecessarily pulls the stock away from its pocket.
    float allowance=tube?.067f:(DisplayFactor<1?.089f:.065f)+.013f*prone;
    float span=s.upperArm+s.forearm+(stock||tube?allowance+(full&&!player.Car&&!bike?.011f:0)-.003f:.034f);
    for(int pass=0;pass<8;pass++)for(int i=0;i<2;i++){
     var grip=i==0?leftGrip:rightGrip;
     if(grip==null||!grip.ContactActive)continue;
     var shoulderPos=i==0?hip+torso*(Rest(3)-Rest(0))+leadClavicle:rightShoulder;
     var reach=root.InverseTransformPoint(grip.frame.position)+reachShift-shoulderPos;
     reachShift+=Vector3.ClampMagnitude(reach,span)-reach;
     if(mount>0){
      var at=root.InverseTransformPoint(butt)+reachShift;
      if(tube){
       reachShift.x+=Mathf.Max(0,pocket.x-at.x)*mount;
       reachShift.y+=Mathf.Max(0,pocket.y-at.y)*mount;
      }else reachShift.z+=Mathf.Max(0,pocket.z-at.z)*mount;
     }
    }
    var correction=root.TransformVector(reachShift);
    if(gear.AtCover&&rightGrip!=null&&rightGrip.ContactActive){
     // The display transform scales about the stock and seats it after
     // clearance IK. Preserve the muzzle plane after this second transform.
     correction+=gear.CoverShift(rightGrip.PalmContact+correction,gear.CarryEnd+correction,tube?.04f:.023f);
     reachShift=root.InverseTransformVector(correction);
    }
    if(mount>.99f)StockGap=Vector3.Distance(root.InverseTransformPoint(butt)+reachShift,pocket);
    gear.PresentationRoot.position+=correction;
    if(DisplayFactor<1)DisplayCorrection=correction;
    if(leftGrip!=null&&leftGrip.ContactActive){
     leftGrip.frame.position+=correction;
     if(leftGrip.GripLocked)PalmGap=(leftGrip.PalmError+correction).magnitude;
    }
    if(rightGrip!=null&&rightGrip.ContactActive){
     rightGrip.frame.position+=correction;
     if(rightGrip.GripLocked){
      PalmGap=Mathf.Max(PalmGap,(rightGrip.PalmError+correction).magnitude);
      CarryHeight=root.InverseTransformPoint(rightGrip.frame.position).y-neck.y;
     }
    }
   }
   float ads=gear!=null&&gear.Visible&&!player.Car&&!bike&&!player.Swimming&&!player.lifting?gear.Aim:0;
   float contactAim=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.96f,ads));
   sightBlend=Mathf.Lerp(sightBlend,contactAim,1-Mathf.Exp(-dt*(ads>sightBlend?16:24)));
   if(sightBlend>.001f&&ads>0){
    var offset=Rest(2)-Rest(16);
    var natural=neck+bend*offset;
    var to=root.InverseTransformPoint(gear.AimAnchor)-natural;
    float rollIn=Mathf.Clamp(to.x*23,-5,5)-3;
    var lean=Quaternion.Euler(14.5f-6*prone,0,rollIn)*bend;
    var trial=neck+lean*offset;
    float room=FaceRoom(root.TransformPoint(trial),gear.WeaponRoot)/ChildScale;
    float safe=sightBlend*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.186f,.267f,room));
    bend=Quaternion.Slerp(bend,lean,safe);
    headTurn=Quaternion.Euler(Mathf.Clamp(-to.y*13,-4,5)*safe,Mathf.Clamp(to.x*16,-4,4)*safe,rollIn*.76f*safe)*headTurn;
   }
   Bone(16,neck,bend);
   var head=neck+bend*(Rest(2)-Rest(16));
   Bone(2,head,headTurn);
   Pose=bike?"cycling":player.Swimming?"swim":player.Prone?(speed>.1f?"crawl":"prone"):player.Seated?"seated":crouch>.5f?(speed>.1f?"crouch_walk":"crouched"):run>.2f?"run":speed>.1f?"walk":"standing";
   MaxSegmentError=0;
   if(ReviewSlide){ReviewStance=0;ReviewLegError=ReviewPlantOffset=0;}
   for(int side=-1;side<=1;side+=2){
    bool left=side<0;int u=left?3:5,t=left?7:9,footidx=left?19:20;
    float a=phase+(left?0:Mathf.PI),step=Mathf.Sin(a);
    var restingFoot=Rest(footidx);
    restingFoot.x+=side*Lane(side);
    restingFoot.z-=uphillOrigin;
    bool landGait=!bike && player.FlightFeet && crouch<.1f && prone<.1f && seat<.1f && speed>.12f;
    var loadedFoot=left?leftPlant:rightPlant;
    bool supporting=loadedFoot.loaded||step>=0;
    float footPitch=loadedFoot.pitch;
    var ankle=loadedFoot.loaded?loadedFoot.point:landGait?MovingAnkle(restingFoot,a,stride,run,out supporting,out footPitch):
     restingFoot+moveDirection*(Mathf.Cos(a)*stride)+Vector3.up*(Mathf.Max(0,-step)*(.055f+run*.045f)*travel);
    ankle.x+=side*HeelPath(a);
    ankle=Vector3.Lerp(ankle,restingFoot+new Vector3(side*.068f,0,0),airborne)
        +new Vector3(0,leap.x*(left?1:.63f),leap.y*(left?1:-1));
    var lowFoot=ValleyGait.LowStep(a/(2*Mathf.PI));
    var readyFoot=new Vector3(restingFoot.x,restingFoot.y,.10f);
    var lowTarget=readyFoot+moveDirection*(stride*.58f*lowFoot.x);
    if(crouch>.01f&&player.FlightFeet)
     lowTarget.y=GroundedAnkleHeight(lowTarget)+Mathf.Max(0,lowFoot.y)*travel;
    ankle=Vector3.Lerp(ankle,lowTarget,crouch);
    ankle=Vector3.Lerp(ankle,new Vector3(Rest(footidx).x,player.Car?.31f:Rest(footidx).y,player.Car?.44f:.28f),seat);
    ankle=Vector3.Lerp(ankle,new Vector3(side*(.105f+.07f*Mathf.Max(0,-side*crawl.x)*travel),Rest(footidx).y,-.58f-side*crawl.x*.1f*travel),prone);
    var front=Vector3.Lerp(restingFoot+moveDirection*(stride+grade.Lead),readyFoot+moveDirection*(stride*.58f),crouch);
    if(kneel>.001f)ankle=Vector3.Lerp(ankle,new Vector3(Rest(footidx).x,Rest(footidx).y,left?.27f:-.44f),kneel);
    if(entry.Active){
     float split=entry.Float;
     ankle+=new Vector3(side*.039f*split,left?0:.086f*split,(entry.dive?-.24f:left?.164f:-.184f)*split);
    }
    if(impulse.z>.001f){
     var skid=restingFoot+new Vector3(side*.084f,0,left==brakeLeft?impulse.z:-impulse.z*.68f);
     skid.y=GroundedAnkleHeight(skid);
     ankle=Vector3.Lerp(ankle,skid,Mathf.Clamp01(impulse.z*6));
    }
    var cycleArm=bike?(left?BicycleAnatomy.Left:BicycleAnatomy.Right):null;
    if(bike){
     // The reference figure and this player have different leg lengths. Use
     // the pedal target and pitch before this player's own knee solve.
     if(ValleyBicycle.Fit168){
      ankle=CycleAnkleTarget(left);
     }else ankle=CyclePoint(cycleArm.Shoe)+Vector3.up*s.ankleOffset;
    }
    else if(!entry.Active&&!loadedFoot.loaded)ankle=Plant(side,ankle,supporting,carryToe,a,front,out _);
    if(!bike&&!entry.Active&&prone<.1f&&seat<.1f){
     // Keep each foot in its own lane, including the held contact after a reversal.
     float width=FootLimit(side);
     ankle.x=side*Mathf.Clamp(side*ankle.x,width,.24f);
    }
    Vector3 soleNormal=Vector3.up;
    float floorWeight=0;
    if(loadedFoot.loaded){
     ankle=loadedFoot.point;
     soleNormal=loadedFoot.normal;
     floorWeight=1;
    }else if(landGait){
     // Probe the solved contact rather than the unconstrained animation curve.
     // Keep the swing lift and avoid doubling the ground offset during a slide.
     var floorProbe=new Vector3(ankle.x,0,ankle.z);
     float influence=(1-crouch)*(1-airborne)*(1-Mathf.Clamp01(impulse.z*6));
     float groundY=GroundedAnkleHeight(floorProbe,out soleNormal,out var underSwing);
     float flight=Mathf.InverseLerp(ReviewDuty,1,Mathf.Repeat(a/(2*Mathf.PI),1));
     // The swing is unanchored. Match the offsets at the two limits and
     // blend each one away over the same arc as the existing toe release.
     if(!supporting&&rolling>0){
      float fade=Mathf.SmoothStep(1,0,Mathf.Min(flight,1-flight)/.36f);
      if(fade>0){
       float edgePitch=SupportPitch(flight<.5f?1:0,run,rolling,grade);
       RollFoot(ref ankle,ref groundY,ref soleNormal,underSwing,side,FootLimit(side),edgePitch,rolling*fade);
      }
     }
     ankle.y+=(groundY+ankle.y*(1/Mathf.Max(.82904f,soleNormal.y)-1))*influence;
     // Ease off at toe-off and realign before contact using the same probe.
     float unweight=Mathf.SmoothStep(0,1,flight*4)*Mathf.SmoothStep(0,1,(1-flight)*4);
     float release=unweight*(1-.80f*grade.Weight);
     if(release>.0001f&&soleNormal.y<.99997f){
      // An uphill launch can already be on a 14-degree floor before the
      // torso load has built up. At toe-off a tilted sole must not drop
      // farther than the space it has actually cleared above that plane.
      float rise=ValleyOutsole.HeelLift(footPitch,false,FieldUniform.Role!=FieldRole.Najin,!left);
      float room=Mathf.Max(0,(ankle.y-groundY)*soleNormal.y-restingFoot.y-rise);
      // Max ankle-to-vertex radius is .281 m (.246 in uniform). Allow for
      // the arc/chord difference up to the 34 degree shoe rotation limit.
      float drop=release*.29f*Mathf.Sqrt(2*(1-soleNormal.y));
      release*=room/Mathf.Sqrt(room*room+drop*drop);
     }
     floorWeight=influence*(1-release);
    }else if(standing&&player.FlightFeet&&speed<=.12f&&crouch<.01f&&prone<.01f&&
             seat<.01f&&kickLoad<.01f&&impulse.z<.001f&&stancePhase<.001f){
     float groundY=GroundedAnkleHeight(new Vector3(ankle.x,0,ankle.z),out soleNormal);
     floorWeight=1-airborne;
     ankle.y+=floorWeight*(groundY+restingFoot.y*(1/Mathf.Max(.82904f,soleNormal.y)-1));
    }
    if(scoutSeat!=null&&scoutSeat.lean>0)
     ankle=Vector3.Lerp(ankle,root.InverseTransformPoint(player.Car.Foot(scoutSeat,side)),scoutSeat.lean);
    if(player.Car){
     var car=player.Car;
     float stage=car.RideStage(scoutSeat);
     float place=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,.89f,stage));
     if(scoutSeat!=null)place*=scoutSeat.transfer*(1-scoutSeat.lean)*(1-scoutSeat.rise);
     var goal=Vector3.Lerp(root.TransformPoint(ankle),car.RestFoot(scoutSeat,side),place);
     ankle=root.InverseTransformPoint(stage<1?car.Toe(scoutSeat,side,goal):goal);
    }
    var footTurn=lowTurn.Foot(left,facingYaw,lowWeight,out var toeLift);
    ankle=footTurn*ankle+Vector3.up*(toeLift*Mathf.Lerp(left?.071f:.026f,.022f,prone));
    // The split firing stance may still be fading on the first stride.
    // Do not translate a shoe twice or replace its terrain rotation with
    // the small remaining stance weight after it has been planted.
    float footSet=loadedFoot.loaded?0:(left?lead:rearStep)*stable*alert;
    if(footSet>.0001f){
     ankle+=new Vector3(side*.067f,0,left?.112f:-.101f)*footSet;
     var stepFloor=GroundedAnkleHeight(new Vector3(ankle.x,restingFoot.y,ankle.z),out soleNormal);
     floorWeight=Mathf.Max(floorWeight,footSet);
     ankle.y+=Mathf.Clamp(stepFloor-ankle.y,-.095f,.095f)*footSet+.032f*(left?frontLift:backLift)*stable;
     float alongNormal=1/Mathf.Max(.82904f,soleNormal.y);
     if(soleNormal.y<.99997f)
      ankle.y+=restingFoot.y*(alongNormal-1)*footSet;
     if(landGait&&soleNormal.y<.99997f){
      float heel=ValleyOutsole.HeelLift(footPitch,false,FieldUniform.Role!=FieldRole.Najin,!left);
      ankle.y=Mathf.Max(ankle.y,stepFloor+restingFoot.y*(alongNormal-1)+heel*alongNormal);
     }
    }
    var h=hip+pelvicTurn*lyingRotation*Quaternion.Euler(0,loaded.z*.7f,0)*(Rest(t)-Rest(0));
    bool kicking=!left&&kickLoad>0;
    if(kicking){
     // Lift the knee first. At contact the sole points out, never down
     // through the supporting leg. Both upper and lower link lengths stay fixed.
     float chamber=Mathf.SmoothStep(0,1,player.StrikeWeight*1.46f);
     var guard=h+new Vector3(.134f,-.13f,.255f);
     var axis=Vector3.Slerp(new Vector3(-.039f,.8660254f,.5f),new Vector3(.27f,.17f,.95f),prone);
     var heel=h+axis.normalized*(s.thigh+s.shin-.0035f);
     ankle=Vector3.Lerp(Vector3.Lerp(ankle,guard,chamber),heel,kickReach);
     floorWeight*=1-chamber;
    }
    var terrainTarget=ankle;
    if(landGait&&!supporting&&!kicking&&!entry.Active&&impulse.z<.001f){
     // Keep a reserve of knee flexion in the last part of reach. The
     // swing contracts along the leg axis, fading out at both contacts.
     // A planted sole never receives this adjustment.
     var line=ankle-h;
     float reserve=s.thigh+s.shin-.025f;
     if(line.sqrMagnitude>reserve*reserve){
      float length=line.magnitude;
      float excess=length-reserve;
      float tAir=Mathf.InverseLerp(ReviewDuty,1,Mathf.Repeat(a/(2*Mathf.PI),1));
      float blend=Mathf.SmoothStep(0,1,Mathf.Min(tAir,1-tAir)/.025f);
      ankle-=line*(blend*excess*excess/((excess+.014f)*length));
     }
    }
    ankle=Reach(h,ankle,s.thigh+s.shin);
    ankle=Reach(h,Vector3.Lerp(ankle,h+waterTurn*ValleyGait.Stroke(side,1,stroke,diveBlend),waterBlend),s.thigh+s.shin);
    var kneePole=Vector3.Slerp(Vector3.forward+Vector3.right*side*(.06f+.16f*lateral*travel+.08f*effort+.24f*airborne+.18f*footSet),Vector3.down,prone);
    if(player.Car){
     float phaseIn=player.Car.RideStage(scoutSeat);
     float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.436f,phaseIn))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,.73f,phaseIn)));
     if(!player.Car.Scout)lift=Mathf.Max(lift,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.86f,phaseIn)));
     kneePole+=Vector3.up*lift*1.36f;
     if(left&&!player.Car.Scout&&phaseIn>.34f&&phaseIn<.845f)
      kneePole+=root.InverseTransformDirection(player.Car.OutsideKnee(phaseIn));
     if(scoutSeat!=null&&scoutSeat.index<2&&scoutSeat.Side==side&&player.Car.TightFrontDoor){
      // Outside knee sweeps toward the open door before the shin.
      float free=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.47f,phaseIn))*
       (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.515f,.61f,phaseIn)));
      kneePole-=root.InverseTransformDirection(player.Car.transform.forward)*(.34f*free);
     }
     if(scoutSeat!=null&&scoutSeat.index>=2&&scoutSeat.Side==side){
      // Bias the trailing shin toward the open aperture, not the leading jamb.
      var aft=root.InverseTransformDirection(-player.Car.transform.forward);
      kneePole+=aft*(.46f*lift);
     }
    }
    kneePole=Quaternion.Slerp(pelvicTurn,footTurn,.56f)*kneePole;
    if(track>0&&!kicking){
     // Bend along the course, even as the pelvis counter-rotates above a
     // planted foot. Projecting the old flared pole into the heel plane
     // sent the knee outwards most strongly on a high recovery.
     var sagittal=Vector3.Cross(ankle-h,Vector3.right);
     kneePole=Vector3.Lerp(kneePole,sagittal.normalized+Vector3.right*(side*.022f),track);
    }
    if(kicking){
     // A fixed forward pole would flip as the heel passes hip height.
     var arch=Vector3.Cross(ankle-h,Vector3.right).normalized+Vector3.right*.13f;
     kneePole=Vector3.Slerp(kneePole,arch,Mathf.SmoothStep(0,1,player.StrikeWeight*1.92f));
    }
    var knee=Knee(left?0:1,dt,h,ankle,Vector3.Lerp(kneePole,waterTurn*new Vector3(side*.85f*diveBlend,-1,0),waterBlend),s.thigh,s.shin);
    if(ReviewSlide){
     ReviewLegError=Mathf.Max(ReviewLegError,Mathf.Max(Mathf.Abs(Vector3.Distance(h,knee)-s.thigh),
      Mathf.Abs(Vector3.Distance(knee,ankle)-s.shin)));
     if(landGait&&supporting&&!entry.Active&&floorWeight>.8f){
      ReviewStance|=left?1:2;
      ReviewPlantOffset=Mathf.Max(ReviewPlantOffset,Vector3.Distance(terrainTarget,ankle)*ChildScale);
     }
    }
    Limb(t,t+1,h,knee);Fore(t+1,Rest(footidx),knee,ankle);
    var shoe=Quaternion.Euler(landGait?footPitch:90*prone-Mathf.Max(0,-step)*14*run*(1-crouch-seat-prone),0,0);
    if(bike)shoe=Quaternion.LookRotation(root.InverseTransformDirection(ValleyCycleAnatomy.WorldDirection(bike,cycleArm.ShoeMatrix.MultiplyVector(Vector3.forward))),root.InverseTransformDirection(ValleyCycleAnatomy.WorldDirection(bike,cycleArm.ShoeMatrix.MultiplyVector(Vector3.up))));
    shoe=Quaternion.Slerp(shoe,waterTurn*Quaternion.Euler(127,side*20*diveBlend,0),waterBlend);
    shoe=footTurn*Quaternion.Euler(0,(left?-6:23)*footSet,0)*shoe;
    if(kicking)shoe=Quaternion.Slerp(shoe,Quaternion.Euler(15*kickLoad-(119-38*prone)*kickReach,8*kickLoad,-6*kickLoad),Mathf.SmoothStep(0,1,kickLoad*1.7f));
    if(floorWeight>.001f&&soleNormal.y<.99997f){
     var slope=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,soleNormal),34);
     shoe=Quaternion.Slerp(Quaternion.identity,slope,floorWeight)*shoe;
    }
    Bone(footidx,ankle,shoe);Bone(footidx+2,ankle+shoe*(Rest(footidx+2)-Rest(footidx)),shoe);
    int volume=left?29:30;Bone(volume,knee,Quaternion.Slerp(bones[t].localRotation,bones[t+1].localRotation,.5f));
    int twist=left?25:26;Bone(twist,Vector3.Lerp(knee,ankle,.5f),bones[t+1].localRotation);
    float moved=Vector3.Distance(ankle,Rest(footidx));if(left)LeftFootTravel=moved;else RightFootTravel=moved;
    var shoulder=hip+torso*(Rest(u)-Rest(0))+(left?leadClavicle:mountClavicle);var restWrist=Rest(u+1)+(Rest(u+1)-Rest(u)).normalized*s.forearm;
    if(player.ActivePhone is ValleyPhone reading)
     shoulder+=torso*new Vector3(-side*.004f,reading.ShoulderLift,reading.ShoulderReach*(left?.86f:1));
    // The exact wrist comes from the source; the forearm midpoint is also exported.
    restWrist=Rest(left?23:24)*2-Rest(u+1);
    var wrist=hip+torso*(restWrist-Rest(0))+new Vector3(side*.018f*lateral*travel,.005f*rest.z+run*.118f,
     side*gait.x*travel*(.10f+.065f*run)*moveDirection.z+.134f*run);
    wrist=Vector3.Lerp(wrist,new Vector3(side*.13f,seatedHeight+.05f,.23f),seat);
    wrist=Vector3.Lerp(wrist,new Vector3(side*.16f,.065f+Mathf.Max(0,side*crawl.y)*.044f*travel,.72f+side*crawl.x*.108f*travel),prone);
    var hand=left?player.hands.CurrentLeft:player.hands.CurrentRight;
    if(player.lifting){
     var grip=player.lifting.At(new Vector3(left?.16f:-.16f,.96f,.31f));
     wrist=Vector3.Lerp(wrist,root.InverseTransformPoint(grip),player.LiftGrip);
    }
    bool contact=bike||!player.lifting&&hand!=null&&hand.ContactActive&&!player.HandsFreeInWater;
    bool waving=!contact&&side>0&&owner.CanonicalGesture=="wave";
    bool bare=full&&standing&&!contact&&player.hands.CurrentLeft!=null&&player.hands.CurrentRight!=null&&
     !guarding&&!player.hands.CurrentLeft.ContactActive&&!player.hands.CurrentRight.ContactActive&&
     !player.Prone;
    // All free field hands use the same body scale. Only Najin has the
    // relaxed pose keyed to the fitted shirt and narrower shoulders.
    float relax=bare&&!waving&&FieldUniform.Role==FieldRole.Najin?Mathf.SmoothStep(0,1,idle)*(1-airborne)*(1-landing)*(1-waterBlend):0;
    if(!contact&&!waving)wrist+=new Vector3(side*.024f,.024f+side*.009f,.056f+side*.017f)*idle;
    if(!contact&&!waving&&!bike&&!player.Car){
     float free=upright*(1-airborne)*(1-waterBlend);
     float swing=side*Mathf.Sin(a-.38f)*travel*moveDirection.z;
     shoulder+=torso*new Vector3(0,.004f*rest.z*idle+.006f*swing*side,.012f*swing*side)*free;
     wrist+=new Vector3(.0014f*turn.y,0,side*.003f*turn.y);
    }
    // A free palm beside the one-handed toy has a shorter forward
    // stroke. Leave both the firing hand and any reload grip untouched.
    float besideGrip=full&&standing&&left&&!contact&&!waving&&carrying&&
     gear.Selected==2&&player.hands.CurrentRight?.ContactActive==true?
     sprint*(1-gear.Aim)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,.97f,gear.Draw)):0;
    if(!contact&&!waving&&sprint>0){
     // Contralateral arm arc. Keep a soft elbow on the return stroke.
     // Start counter-swing when the opposite knee drives through. The
     // wrist changes direction after the shoulder, before heel contact.
     float pumpPhase=a+.43f*track;
     float arc=-Mathf.Cos(pumpPhase+.28f)*moveDirection.z;
     arc+=.075f*Mathf.Sin(2*pumpPhase-.37f)*moveDirection.z;
     float reachBack=Mathf.Max(0,-arc),forwardDrive=Mathf.Max(0,arc);
     shoulder+=new Vector3(0,.009f*forwardDrive,.022f*arc)*sprint;
     var pump=shoulder+new Vector3(side*(.055f-.067f*forwardDrive+.027f*reachBack),
        -.188f+.120f*forwardDrive-.048f*reachBack+.014f*Mathf.Sin(2*pumpPhase-.43f),
        .121f+.164f*arc-.052f*reachBack+.019f*Mathf.Sin(pumpPhase-.59f));
     wrist=Vector3.Lerp(wrist,pump,sprint);
    }
    if(!contact&&!waving&&!guarding&&grade.Weight>.001f){
     // Free arms drive in opposition on the climb and separate a little
     // while braking. Grips, reloads and interaction targets stay in charge.
     float arc=-Mathf.Cos(a+.23f+.43f*track)*moveDirection.z;
     wrist+=new Vector3(side*grade.Down*(.052f+.014f*launch),
      grade.Down*.028f+grade.Up*.034f*Mathf.Max(0,arc),
      grade.Up*arc*.041f+grade.Down*.026f)*gradeWeight;
    }
    if(besideGrip>0){
     // Keep the return stroke. As the forearm comes forward, pass
     // below the receiver rather than opening the palm across the sight.
     float leadArm=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.303f,wrist.z-shoulder.z));
     wrist+=new Vector3(side*.044f,-.073f,-.061f)*(leadArm*besideGrip);
    }
    if(guarding&&left&&!contact&&!waving){
     var balancePalm=shoulder+new Vector3(-.087f+.044f*strikeTurn,
         -.203f+.105f*Mathf.Abs(strikeTurn),.209f+.112f*strikeTurn-transfer.z);
     wrist=Vector3.Lerp(wrist,balancePalm,brace);
    }
    if(!contact&&!waving&&airborne>0)
     wrist=Vector3.Lerp(wrist,shoulder+new Vector3(side*.28f,-.11f,.17f),airborne)+Vector3.up*leap.z;
    if(relax>0){
     // Let the shoulder settle first, with the hand loose just beyond the
     // trouser seam. Preserve a shallow bend instead of locking the elbow.
     float breath=Mathf.Sin(age*1.61f+.39f*side);
     shoulder+=torso*new Vector3(0,-.006f+.0014f*breath,.002f)*relax;
     float lateralRest=.095f+.002f*breath;
     float reachRest=.032f+.004f*side+.003f*breath;
     float span=s.upperArm+s.forearm-.0048f-.0008f*breath;
     float descent=Mathf.Sqrt(Mathf.Max(0,span*span-lateralRest*lateralRest-reachRest*reachRest));
     wrist=Vector3.Lerp(wrist,shoulder+torso*new Vector3(side*lateralRest,-descent,reachRest),relax);
    }
    if(waving)wrist=shoulder+new Vector3(.08f,.28f,.12f);
    bool handlebar=bike&&!(player.CycleWeapon&&(left||player.CycleService));
    if(handlebar){
     wrist=CyclePoint(cycleArm.Wrist);
     // The grip is fixed to the bar. Use the remaining clavicle glide
     // before constraining reach, with a little room for elbow flexion.
     var toBar=wrist-shoulder;
     float extension=Mathf.Max(0,toBar.magnitude-(s.upperArm+s.forearm-.010f));
     shoulder+=toBar.normalized*Mathf.Min(.115f,extension);
    }else if(contact)wrist=root.InverseTransformPoint(hand.frame.position);
    bool working=full&&left&&utility&&!handlebar;
    var initialWrist=wrist;
    if(working)wrist=riderReach.Clear(wrist,shoulder,head,CyclePoint(cycleArm.Wrist));
    float freeStroke=contact?0:waterBlend;
    wrist=Vector3.Lerp(wrist,shoulder+waterTurn*ValleyGait.Stroke(side,0,stroke,diveBlend),freeStroke);
    if(left)caseLeft=shoulder;else caseRight=shoulder;
    bool casePose=!player.PhoneActive&&player.Equipment!=null&&player.Equipment.FlagSelected;
    if(contact&&!handlebar){
     var toWrist=wrist-shoulder;
     // The first frames of a dive can precede the prone blend. Reserve a small
     // amount of clavicle travel for a locked grip even during that transition.
     float limit=casePose?.067f:(DisplayFactor<1?.089f:.065f)+.013f*prone;
     if(full&&!player.Car&&!bike){
      // Running with the weapon seated can reach the constraint before
      // the dive starts. The clamp uses only the glide actually required.
      limit+=.027f;
     }
     shoulder+=toWrist.normalized*Mathf.Clamp(toWrist.magnitude-s.upperArm-s.forearm+.003f,0,limit);
    }
    ValleyHouseArmor.SteeringHold wheel=default;
    if(player.Car&&!player.ScoutArmed){
     contact=false;
     wheel=player.Car.SteeringFor(scoutSeat,side,hand,root.TransformPoint(shoulder),
       (s.upperArm+s.forearm+.072f)*ChildScale);
     var gripAt=wheel.Attach(player.Car.HandTarget(left?-1:1));
     wrist=Vector3.Lerp(shoulder+new Vector3(side*.07f,-.34f,.21f),root.InverseTransformPoint(gripAt),Mathf.SmoothStep(0,1,player.Car.RideStage(scoutSeat)*12));
     if(wheel.Active){
      var reach=wrist-shoulder;
      shoulder+=reach.normalized*Mathf.Clamp(reach.magnitude-s.upperArm-s.forearm+.004f,0,.082f);
     }
    }
    // Use the same world-space reach for both views. A hand on a grip
    // remains owned by the item, so only the available palm takes a stroke.
    float plant=!contact&&!bike&&!player.Car&&!player.Swimming&&!player.lifting&&!waving?
       prone*player.CrawlCamera:0;
    Vector3 groundUp=Vector3.up,groundPoint=default;
    float liftHand=0;
    if(plant>0){
     float progress=Mathf.Repeat(player.CrawlCycle+(left?.5f:0),1);
     float recover=Mathf.Clamp01((progress-.46f)/.54f);
     liftHand=Mathf.Sin(recover*Mathf.PI);
     float across=progress<.46f?.108f-progress*.475f:Mathf.Lerp(-.1105f,.108f,Mathf.SmoothStep(0,1,recover));
     var reach=root.TransformPoint(new Vector3(side*(full?.211f+.046f*liftHand:.165f+.020f*liftHand),.10f,full?.793f:.718f))
           +root.TransformDirection(moveDirection)*across*(full?1:.61f);
     if(player.CrawlGround(reach,out groundPoint,out groundUp)){
      var hit=root.InverseTransformPoint(groundPoint+groundUp*(.023f+.049f*liftHand));
      wrist=Vector3.Lerp(wrist,hit,plant);
      var line=wrist-shoulder;
      shoulder+=line.normalized*Mathf.Clamp(line.magnitude-s.upperArm-s.forearm+.005f,0,.073f)*plant;
     }else plant=0;
    }
    bool cap=full&&!bike&&left&&contact&&casePose&&!player.Car&&(gear.ReviewFlagCase.State is ValleyFlagCase.Stage.Equipping or ValleyFlagCase.Stage.Unequip);
    bool carried=false;
    if(cap){
     carried=gear.ReviewFlagCase.PocketLid(root,hip,torso,hand);
     wrist=root.InverseTransformPoint(hand.frame.position);
    }
    // Preserve the complete hand-to-object transform across both the
    // wind-up clearance and the subsequent anatomical reach projection.
    var requested=working?initialWrist:wrist;
    if(full&&FieldUniform.Role!=FieldRole.Najin&&!contact&&!bike&&!player.Car&&prone<.2f&&freeStroke<.2f){
     var local=Quaternion.Inverse(torso)*(wrist-hip);
     local.x=side*Mathf.Max(.286f,local.x*side);
     wrist=hip+torso*local;
    }
    wrist=Reach(shoulder,wrist,s.upperArm+s.forearm);
    if(cap){
     var lidDelta=root.TransformVector(wrist-requested);
     hand.frame.position+=lidDelta;
     if(carried)gear.ReviewFlagCase.FollowLid(lidDelta);
     requested=root.InverseTransformPoint(hand.frame.position);
    }
    if(contact&&!bike&&player.CloseWeapon&&!left&&!player.PhoneActive){
     // Keep grip, fingers and collision sweep in the same solved wrist frame.
     var correction=root.TransformVector(wrist-requested);
     hand.frame.position+=correction;
     player.melee.root.position+=correction;
     requested=root.InverseTransformPoint(hand.frame.position);
    }
    if(contact&&!bike)WristGap=Mathf.Max(WristGap,Vector3.Distance(wrist,requested));
    if(full&&bike&&!handlebar){
     var adjust=root.TransformVector(wrist-requested);
     hand.frame.position+=adjust;
     if(left&&player.CloseWeapon)player.melee.root.position+=adjust;
     else if(working&&gear.WeaponRoot)gear.WeaponRoot.position+=adjust;
     else if(left){
      player.Equipment.PresentationRoot.position+=adjust;
      if(player.CycleService)player.hands.CurrentRight.frame.position+=adjust;
     }
    }
    var pole=Vector3.Lerp(new Vector3(side*.7f,-.30f,-.45f),new Vector3(side*.26f,-.58f,-.92f),!bike&&!contact?run*upright:0);
    if(!contact)pole=Vector3.Lerp(pole,new Vector3(side*.31f,-.59f,-.87f),effort);
    if(contact&&carrying&&upright>.01f){
     // Carry weight below the wrists. This rotates the bend plane only.
     float tuckWeight=stable*Mathf.SmoothStep(0,1,stancePhase);
     var down=torso*new Vector3(side*(left?.30f:.36f),-.86f,-.39f);
     pole=Vector3.Lerp(pole,down,tuckWeight*.78f);
    }
    if(contact&&casePose&&left)pole=Vector3.Lerp(pole,new Vector3(-.36f,-.86f,.51f),gear.ReviewFlagCase.Cradle);
    if(contact)pole=Vector3.Lerp(pole,new Vector3(side*(.54f+drive.y*.12f),-.84f,-.73f),effort);
    pole=Vector3.Lerp(pole,waterTurn*new Vector3(side,.38f-.50f*diveBlend,-.27f),freeStroke);
    if(player.Car&&!player.ScoutArmed)
     pole=Vector3.Lerp(new Vector3(side*.12f,-1,.22f),new Vector3(side*.15f,-.95f,-.48f),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,.86f,player.Car.RideStage(scoutSeat))));
    pole=Vector3.Lerp(pole,new Vector3(side*.77f,-.39f,-.26f),plant);
    if(full&&contact&&!bike&&!player.Car&&!casePose&&!player.CloseWeapon){
     // Rotate the bend plane away from the ribs on cross-body reaches.
     // Leave the wrist target and both segment lengths unchanged.
     var acrossBody=Quaternion.Inverse(torso)*(wrist-shoulder);
     float tuck=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.216f,-side*acrossBody.x));
     pole+=torso*Vector3.right*(side*.32f*tuck);
    }
    if(scoutSeat!=null&&!player.ScoutArmed&&scoutSeat.Side==side){
     float inward=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.86f,scoutSeat.enter));
     // While facing across the car the outer elbow points towards the
     // hinge. Tuck it across the ribs before the cuff reaches the jamb.
     float hinge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.465f,scoutSeat.enter))*
      (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.69f,scoutSeat.enter)));
     float pad=Mathf.InverseLerp(.655f,.552f,player.Car.OuterElbow);
     pole.x-=side*((.19f+.095f*pad)*inward+.26f*hinge)*(1-scoutSeat.lean)*(1-scoutSeat.rise);
    }
    if(full&&contact&&player.PhoneActive)
     pole=torso*new Vector3(side*.39f,-1,-.57f);
    if(working)pole=riderReach.Pole(wrist,shoulder);
    if(relax>0)pole=Vector3.Slerp(pole,torso*new Vector3(side*.09f,-.1f,-1),relax);
    var elbow=Knee(left?2:3,dt,shoulder,wrist,pole,s.upperArm,s.forearm);
    if(!full&&plant>0){
     // Keep the planted wrist fixed and lead the forearm out of the lower
     // frame. Preserve both link lengths even during the recovery stroke.
     var along=new Vector3(side*.51f,.025f-liftHand*.25f,-1).normalized;
     var upper=new Vector3(side*.21f,.09f,-1).normalized;
     float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(plant*1.7f));
     var back=Vector3.Slerp((shoulder-elbow).normalized,upper,blend);
     elbow=wrist+Vector3.Slerp((elbow-wrist).normalized,along,blend)*s.forearm;
     shoulder=elbow+back*s.upperArm;
    }
    int barBit=left?1:2;
    barView&=~barBit;
    if(!full&&handlebar&&FieldUniform.Role==FieldRole.Najin){
     // The world shoulder belongs to the hidden shirt. Render its isolated
     // arm skin through the elbow, anchored to the unchanged bar wrist.
     barView|=barBit;
     int k=left?0:4;
     var upperTurn=Delta(Rest(u+1)-Rest(u),elbow-shoulder);
     var lowerTurn=Delta(restWrist-Rest(u+1),wrist-elbow);
     barArmSwap[k]=new(shoulder,upperTurn);
     barArmSwap[k+1]=new(elbow,lowerTurn);
     barArmSwap[k+2]=new((elbow+wrist)*.5f,lowerTurn);
     barArmSwap[k+3]=new(elbow,Quaternion.Slerp(upperTurn,lowerTurn,.5f));
     ValleyUniformArms.SleeveFromBelow(player.view.transform,root,side,wrist,ref elbow,ref shoulder);
    }
    Limb(u,u+1,shoulder,elbow);Fore(u+1,restWrist,elbow,wrist);
    int helper=left?27:28;Bone(helper,elbow,Quaternion.Slerp(bones[u].localRotation,bones[u+1].localRotation,.5f));
    Bone(left?23:24,Vector3.Lerp(elbow,wrist,.5f),bones[u+1].localRotation);
    if(!contact&&hand!=null){
     var f=Vector3.Slerp((wrist-elbow).normalized,Vector3.forward,prone*(1-freeStroke));
     if(!player.Car||player.ScoutArmed){
      var forward=root.TransformDirection(f);
      var palmUp=root.TransformDirection(Vector3.Slerp(waving?Vector3.forward:new Vector3(-side,.05f,.10f),Vector3.down,prone));
      var grasp=player.Car?.84f:player.lifting?.76f:waving?0:Mathf.Lerp(.23f,.634f+.046f*Mathf.Sin(a-.83f),run*travel*(1-prone)*(1-seat));
      if(plant>0){
       forward=Vector3.Slerp(forward,Vector3.ProjectOnPlane(root.forward+side*.095f*root.right,groundUp).normalized-groundUp*(.07f+.21f*liftHand),plant);
       palmUp=Vector3.Slerp(palmUp,-groundUp,plant);
       grasp=Mathf.Lerp(grasp,.069f+.24f*liftHand,plant);
      }
      if(besideGrip>0)grasp=Mathf.Lerp(grasp,.76f+.036f*Mathf.Sin(a-.56f),besideGrip);
      if(bare)SizeBareHand(left?0:1,hand.frame);
      if(relax>0){
       // Keep the wrist nearly straight; the existing digit controller
       // closes little and ring fingers first and leaves the thumb loose.
       forward=Vector3.Slerp(forward,root.TransformDirection(torso*new Vector3(.027f*side,-1,.122f)),.62f*relax);
       palmUp=Vector3.Slerp(palmUp,root.TransformDirection(torso*new Vector3(-side,0,-.18f)),relax);
       grasp=Mathf.Lerp(grasp,.423f+.013f*Mathf.Sin(age*1.61f+.39f*side),relax);
      }
      hand.FullBodyPose(root.TransformPoint(wrist),forward,palmUp,grasp,dt);
      hand.GroundPads(groundPoint,groundUp,plant*(1-liftHand));
     }
     if(player.Car&&!player.ScoutArmed){
      var palm=player.Car.PalmUp(scoutSeat,side);
      float grip=player.Car.GripBlend(scoutSeat,side);
      var towards=Vector3.Slerp(root.TransformDirection(f),player.Car.transform.forward,.42f);
      if(wheel.Active)wheel.Aim(ref towards,ref palm);
      hand.FullBodyPose(root.TransformPoint(wrist),towards,palm,grip,dt);
      if(wheel.Active)wheel.Close(hand);
     }
     if(waving)hand.ActingPose("wave",1,dt);
    }
    if(player.Car&&hand!=null)
     // A driving hand belongs to the solved world arm. A short view cuff
     // floating in front of a hidden upper arm ends in midair when panning.
     player.Car.CoverWrist(left,contact?hand.sleeveElbow:root.TransformPoint(elbow),hand.frame,player.ScoutArmed&&!full&&hand.frame.gameObject.activeInHierarchy);
    string arm=left?"arm_left":"arm_right",sleeve=left?"sleeve_left":"sleeve_right";
    // The shoulder launcher uses the view rig like other handheld items.
    // At contact the same chain must own the forearm, wrist and palm.
    bool bodyArm=full||handlebar||!contact;
    // Both rigs have an Index 4. Keep the band with the wrist which owns
    // the pose. Restoring it in a mirror must not activate a removed item.
    if(left&&worldBracelet&&worldBracelet.enabled!=bodyArm)worldBracelet.enabled=bodyArm;
    if(bodyArm)ValleyNajinAssets.WristLight(left,root.TransformPoint(elbow),root.TransformPoint(wrist),hand!=null?hand.frame.forward:Vector3.zero);
    freeUpper[left?0:1].gameObject.SetActive((barView&barBit)!=0||
     bodyArm&&!full&&!bike&&!player.Swimming&&FieldUniform.Role==FieldRole.Najin&&(player.Car?!player.ScoutArmed:player.Prone||prone>.15f));
    parts[arm].gameObject.SetActive(bodyArm);parts[sleeve].gameObject.SetActive(bodyArm&&(full||!player.Prone));
    MaxSegmentError=Mathf.Max(MaxSegmentError,Mathf.Abs(Vector3.Distance(h,knee)-s.thigh),Mathf.Abs(Vector3.Distance(knee,ankle)-s.shin),
     Mathf.Abs(Vector3.Distance(shoulder,elbow)-s.upperArm),Mathf.Abs(Vector3.Distance(elbow,wrist)-s.forearm));
   }
   StepHair(dt,transform.position-hairOrigin,bike);hairOrigin=transform.position;
   // Keep the free ponytail links behind the upper body and above nearby surfaces.
   var tail=Matrix4x4.TRS(head,Quaternion.Slerp(headTurn,torso,prone),Vector3.one);
   for(int i=11;i<15;i++){
    var delta=Rest(i)-Rest(i==11?2:i-1);
    if(i==11){var tie=head+headTurn*delta;tail.SetColumn(3,new Vector4(tie.x,tie.y,tie.z,1));}else tail*=Matrix4x4.Translate(delta);
    var wave=cascade[i-11];
    // Distribute the bend instead of rotating the entire tail at the
    // hair tie. Reduce root twist while retaining the trailing curl.
    float pitchBend=i==11?18:i==12?8:7;
    float rollBend=i==11?13:i==13?6:7;
    tail*=Matrix4x4.Rotate(Quaternion.Euler(wave.x*pitchBend,0,wave.y*rollBend));
    Vector3 at=tail.GetColumn(3);
    if(i>11){
     var upper=bones[1].localPosition;
     var relative=Quaternion.Inverse(torso)*(at-upper);
     if(relative.y>-.33f&&relative.y<.22f&&Mathf.Abs(relative.x)<.155f)
      relative.z=Mathf.Min(relative.z,-.122f);
     at=upper+torso*relative;
     Vector3 from=bones[i-1].position,to=root.TransformPoint(at),path=to-from;
     if(path.sqrMagnitude>.0001f&&Physics.SphereCast(from,.027f,path.normalized,out var obstacle,
      path.magnitude,player.interactionMask,QueryTriggerInteraction.Ignore)&&obstacle.collider!=controller)
      at=root.InverseTransformPoint(from+path.normalized*Mathf.Max(0,obstacle.distance-.008f));
     tail.SetColumn(3,new Vector4(at.x,at.y,at.z,1));
    }
    Bone(i,at,tail.rotation);
   }
   if(full)UpdateSideHair(sideHair,bones,transform,controller,sideHairHits,player.interactionMask,dt,gear!=null&&gear.Visible&&gear.Selected==1?prone:0);
   bool lowView=!full&&!player.Car&&!bike&&!player.Swimming&&(player.Prone||prone>.15f);
   bool hideTorso=(player.Car||bike||player.RiseCamera)&&!full||lowView;
   bool lap=!full&&(bike||player.Car);
   if(cockpitHidden!=hideTorso||cycleLap!=lap){
    cockpitHidden=hideTorso;cycleLap=lap;
    DrawTorso(!hideTorso);
   }
   Headwear(full);
   if(headShadow){
    bool cast=FieldUniform.Role==FieldRole.Najin&&!hideTorso;
    if(headShadow.enabled!=cast)headShadow.enabled=cast;
   }
   if(FieldUniform.Role!=FieldRole.Najin){
    var rig=root.Find("Patrol arms");
    if(rig){
     bool crawling=!full&&player.Prone&&player.CrawlCamera>.001f;
     var uniformArms=rig.GetComponent<ValleyUniformArms>();
     uniformArms.MatchWrists(player.hands.CurrentLeft?.frame,player.hands.CurrentRight?.frame);
     float bootWeight=bike?1:player.Car?1-Mathf.SmoothStep(0,1,player.Car.RideStage(scoutSeat)*4):(1-prone)*(1-seat);
     uniformArms.FitSneakers(bootWeight);
     uniformArms.ShowFrontCover(full||gear==null||!gear.Visible);
     if(bike)PoseBarSleeves(uniformArms,full);
     else if(!full&&player.Car&&!player.ScoutArmed)uniformArms.Pose(bones,true,false,true);
     else uniformArms.Pose(bones,full||crawling,false,crawling,
      crawling&&player.hands.CurrentLeft.ContactActive,crawling&&player.hands.CurrentRight.ContactActive,
      player.Car&&!player.ScoutArmed?seat:0);
    }
   }
   bool plain=full&&FieldUniform.Role==FieldRole.Najin;
   Drape(dt,plain);
   armSurfaces.Pose(plain,hip,torso);
   parts["head"].gameObject.SetActive(plain);parts["ponytail"].gameObject.SetActive(plain);
   if(player.Car&&!player.ScoutArmed||full||player.HandsFreeInWater)player.hands.HideViewArms();
  }
  // Bear and Rabbit replace both base arms with the uniform. The steering
  // hand has no view sleeve of its own. Keep that side rendered through the
  // solved wrist even when the camera omits the head, collar and chest.
  void PoseBarSleeves(ValleyUniformArms kit,bool full){
   kit.Pose(bones,true,false,true,!full&&player.CycleWeapon,!full&&player.CycleService,
    cycleEye:full?null:player.view.transform);
  }
  internal bool ReviewBarSleeve(out float gap){
   gap=float.PositiveInfinity;
   if(!player.Bicycle||BicycleAnatomy==null)return false;
   if(!owner.ThirdPerson){
    bool visible=BarLegsVisible();
    Debug.Log($"BAR-LAP role={FieldUniform.Role} ok={visible}");
    if(!visible)return false;
   }
   var end=2*bones[24].position-bones[6].position;
   gap=Vector3.Distance(end,ValleyCycleAnatomy.WorldPoint(player.Bicycle,BicycleAnatomy.Right.Wrist));
   if(FieldUniform.Role==FieldRole.Najin){
    if(!parts["arm_right"].gameObject.activeInHierarchy)return false;
    if(owner.ThirdPerson)return true;
    var camera=player.view;
    var upper=camera.WorldToViewportPoint(bones[5].position);
    bool tucked=(upper.z<=camera.nearClipPlane||upper.y<0||upper.x>1||upper.x<0||upper.y>1)&&freeUpper[1].gameObject.activeInHierarchy;
    Debug.Log($"BAR-HEM role=Najin shoulder={upper:F3} elbow={camera.WorldToViewportPoint(bones[6].position):F3} wristMm={gap*1000:F3} ok={tucked}");
    return tucked;
   }
   var kit=root.Find("Patrol arms")?.GetComponent<ValleyUniformArms>();
   if(!kit||!kit.links[4]||!kit.links[4].gameObject.activeInHierarchy)return false;
   var skin=kit.links[4].GetComponentInChildren<Renderer>();
   bool hidden=true;
   if(!owner.ThirdPerson){
    var eye=player.view;
    var seam=eye.WorldToViewportPoint(kit.links[3].position);
    var hinge=eye.WorldToViewportPoint(kit.links[4].position);
    var cuff=kit.links[4].TransformPoint(Vector3.down*.294f);
    float mm=Vector3.Distance(cuff,end)*1000;
    hidden=(seam.z<=eye.nearClipPlane||seam.y<0||seam.x>1||seam.x<0||seam.y>1)&&mm<1;
    Debug.Log($"BAR-HEM role={FieldUniform.Role} shoulder={seam:F3} elbow={hinge:F3} wristMm={mm:F3} ok={hidden}");
   }
   return hidden&&skin&&skin.enabled&&!skin.forceRenderingOff;
  }
  static readonly string[] MirrorParts={"head","ponytail","arm_left","arm_right","sleeve_left","sleeve_right"};
  void DrawTorso(bool show){
   for(int i=0;i<bones.Length;i++){
    bool leg=i is 0 or 7 or 8 or 9 or 10 or 19 or 20;
    if(bones[i]&&bones[i].Find("Patrol uniform") is Transform uniform)
     uniform.gameObject.SetActive(show||cycleLap&&leg);
   }
   // The first canonical surface is both legs and a small collar loop,
   // already masked by MaskCollar. The three other surfaces supply the
   // chest and upper arms, which have separate first-person replacements.
   var body=parts["body"];
   bool legsOnly=!show&&cycleLap&&FieldUniform.Role==FieldRole.Najin;
   for(int i=1;i<4&&i<body.childCount;i++)body.GetChild(i).gameObject.SetActive(!legsOnly);
   body.gameObject.SetActive(show||legsOnly);
   parts["shirt"].gameObject.SetActive(show);
  }
  bool BarLegsVisible(){
   if(FieldUniform.Role==FieldRole.Najin){
    var legs=torsoSurfaces[0];
    return legs&&legs.enabled&&!legs.forceRenderingOff&&legs.gameObject.activeInHierarchy
     &&!torsoSurfaces[1].gameObject.activeInHierarchy&&!parts["shirt"].gameObject.activeInHierarchy;
   }
   for(int i=7;i<=10;i++){
    var part=bones[i].Find("Patrol uniform");
    if(!part||!part.gameObject.activeInHierarchy)return false;
   }
   return !bones[1].Find("Patrol uniform")||!bones[1].Find("Patrol uniform").gameObject.activeInHierarchy;
  }
  readonly UnityEngine.Pose[] barArmSwap=new UnityEngine.Pose[8];
  int barView;
  void SwapBarJoints(int mask){
   for(int i=0;i<2;i++){
    if((mask&(1<<i))==0)continue;
    SwapBone(3+2*i,4*i);SwapBone(4+2*i,4*i+1);
    SwapBone(23+i,4*i+2);SwapBone(27+i,4*i+3);
   }
   void SwapBone(int at,int slot){
    var bone=bones[at];
    var other=barArmSwap[slot];
    barArmSwap[slot]=new(bone.localPosition,bone.localRotation);
    bone.SetLocalPositionAndRotation(other.position,other.rotation);
   }
  }
  internal int ShowMirrorParts()
  {
   int changed=0;
   if(BodyVisible&&(player.Bicycle||player.Car)&&barView!=0){SwapBarJoints(barView);changed|=barView<<14;}
   if(BodyVisible&&worldBracelet&&worldBracelet.gameObject.activeInHierarchy&&!worldBracelet.enabled){
    worldBracelet.enabled=true;changed|=4096;
   }
   if(BodyVisible&&cockpitHidden){DrawTorso(true);changed|=256;}
   if(BodyVisible&&FieldUniform.Role!=FieldRole.Najin){
    // The first-person arm replacements are suppressed by the reflection
    // camera. Restore the equipped uniform rather than Najin's bare sleeves.
    var arms=root.Find("Patrol arms");
    if(arms&&arms.TryGetComponent<ValleyUniformArms>(out var fitted)){
     if(!arms.gameObject.activeSelf){
      fitted.Pose(bones,true,tuck:player.Car&&!player.ScoutArmed?seat:0);
      fitted.ShowFrontCover(true);
      changed|=64;
     }else if(!ExternalBodyFrame&&player.Car&&barView!=0){
      fitted.Pose(bones,true,false,true);
      changed|=65536;
     }else if(!ExternalBodyFrame&&player.Bicycle){
      PoseBarSleeves(fitted,true);
      changed|=8192;
     }else if(!ExternalBodyFrame&&player.Prone&&player.CrawlCamera>.001f){
      // Crawling normally omits the limbs replaced by the view arms.
      fitted.Pose(bones,true,false,true);
      changed|=512;
     }
    }
    // A fall recovery or an entry is filmed from outside even when the
    // user prefers first person. Never hide its mask after this reflection.
    if(!ExternalBodyFrame){Headwear(true);changed|=128;}
    return changed;
   }
   if(BodyVisible)
    for(int i=0;i<freeUpper.Length;i++){
     if(!freeUpper[i]||!freeUpper[i].gameObject.activeSelf)continue;
     freeUpper[i].gameObject.SetActive(false);
     changed|=1024<<i;
    }
   if(BodyVisible)
    for(int i=0;i<MirrorParts.Length;i++)
     if(parts.TryGetValue(MirrorParts[i],out var part)&&part&&!part.gameObject.activeSelf)
     {
      changed|=1<<i;
      part.gameObject.SetActive(true);
     }
   if((changed&1)!=0)Headwear(true);
   return changed;
  }
  internal void RestoreMirrorParts(int changed)
  {
   if((changed&49152)!=0)SwapBarJoints((changed>>14)&3);
   if((changed&65536)!=0)PoseDriverUniform();
   if((changed&4096)!=0&&worldBracelet)worldBracelet.enabled=false;
   if((changed&256)!=0)DrawTorso(false);
   if((changed&8192)!=0){
    var arms=root.Find("Patrol arms");
    if(arms&&arms.TryGetComponent<ValleyUniformArms>(out var kit))PoseBarSleeves(kit,false);
   }
   if((changed&512)!=0){
    var arms=root.Find("Patrol arms");
    if(arms&&arms.TryGetComponent<ValleyUniformArms>(out var fitted))
     fitted.Pose(bones,true,false,true,player.hands.CurrentLeft.ContactActive,player.hands.CurrentRight.ContactActive);
   }
   for(int i=0;i<freeUpper.Length;i++)
    if((changed&(1024<<i))!=0&&freeUpper[i])freeUpper[i].gameObject.SetActive(true);
   if((changed&64)!=0){
    var arms=root.Find("Patrol arms");
    if(arms&&arms.TryGetComponent<ValleyUniformArms>(out var fitted)){
     fitted.ShowFrontCover(player.Equipment==null||!player.Equipment.Visible);
     arms.gameObject.SetActive(false);
    }
   }
   if((changed&129)!=0)Headwear(false);
   for(int i=0;i<MirrorParts.Length;i++)
    if((changed&(1<<i))!=0)parts[MirrorParts[i]].gameObject.SetActive(false);
  }
  internal bool BodyVisible=>root&&root.gameObject.activeInHierarchy;
  internal bool ThirdPersonView=>owner&&owner.ThirdPerson&&!player.BicycleFall;
  internal Vector2 ThirdPersonReticleOffset {get;private set;}

  static readonly int[] torsoBones={1,15,16,17,18};
  readonly Transform[] attachments=new Transform[3];
  readonly Vector3[] positions=new Vector3[3];
  readonly Quaternion[] rotations=new Quaternion[3];
  internal int HairAngle;
  internal int ReviewClubSide;
  internal Transform ReviewDuelPeer;
  internal bool ReviewSlide,ReviewOverhead,ReviewGrip,ReviewLetters,ReviewReverse,ReviewProfile;
  internal int ReviewSocket;
  internal float WristGap,PalmGap,CarryHeight;
  void Camera(){
   attachments[0]=player.Equipment.PresentationRoot;
   attachments[1]=player.hands.CurrentLeft.frame;
   attachments[2]=player.hands.CurrentRight.frame;
   for(int i=0;i<attachments.Length;i++){positions[i]=attachments[i].position;rotations[i]=attachments[i].rotation;}
   var view=player.view.transform;var focus=root.TransformPoint(bones[1].localPosition+Vector3.up*.18f);
   if(HairAngle!=0){
    var face=bones[2].position;
    var look=face-root.up*.075f-root.forward*.092f;
    var eye=look+root.right*(HairAngle==1?.09f:.831f)+root.forward*(HairAngle==1?.903f:-.193f);
    view.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
   }
   else if(ReviewSlide){
    var center=transform.position+Vector3.up*.493f;
    var offset=ReviewFootReverse?
      -transform.right*1.35f+Vector3.up*.625f+transform.forward*.62f:
      transform.right*1.77f+Vector3.up*.192f+transform.forward*.59f;
    if(ReviewOverhead)offset=-transform.right*1.17f+Vector3.up*1.24f+transform.forward*.73f;
    if(ReviewGrip&&player.hands.CurrentRight!=null){
     center=player.hands.CurrentRight.PalmContact+transform.forward*.055f;
     if(player.Equipment.SupportHand.HasValue&&player.hands.CurrentLeft!=null)
      center=Vector3.Lerp(center,player.hands.CurrentLeft.PalmContact,.45f);
     offset=transform.right*(ReviewOverhead?-.46f:.46f)+Vector3.up*.075f+transform.forward*.19f;
    }
    if(ReviewSocket!=0){
     var hand=ReviewSocket==2?player.hands.CurrentLeft:player.hands.CurrentRight;
     var weapon=player.Equipment.WeaponRoot;
     if(hand!=null&&weapon){
      center=(hand.PalmContact*3+hand.DigitPad(0)+hand.DigitPad(2)+hand.DigitPad(4))/6;
      var side=ReviewSocket==2?-1:1;
      offset=ReviewSocket==3?
       -weapon.up*.114f+weapon.forward*.076f-weapon.right*.032f:
       weapon.right*(side*.114f)+weapon.forward*.036f-weapon.up*.014f;
     }
    }
    if(ReviewLetters){
     var weapon=player.Equipment.WeaponRoot;
     var id=player.Equipment.Selected;
     float axial=id switch{5=>-.445f,6=>.086f,8=>.15f,10=>-.046f,11=>-.076f,14=>.098f,15=>.156f,20=>.108f,23 or 24=>-.03f,25=>-.175f,_=>.056f};
     float elevation=id switch{5=>0,8 or 15=>.068f,25=>.033f,23 or 24=>.045f,_=>.056f};
     center=weapon.TransformPoint(0,elevation,axial);
     var mark=weapon.Find("Lettering")??weapon.Find("Action/Lettering")??weapon.Find("Pump/Lettering");
     if(mark)center=mark.GetComponent<MeshRenderer>().bounds.center;
     float zoom=id==5?.165f:id==10?.085f:id==25?.098f:id is 23 or 24 or 28?.041f:id>=12?.057f:.11f;
     offset=weapon.right*(id is 10 or 15 or 23 or 24 or 25 or 28?zoom:-zoom)+weapon.up*(id==15?.019f:id>=12?.043f:id==11?.036f:0);
     // A high viewpoint puts the charging knob between the camera and both markings.
     if(id is 23 or 24)offset=weapon.right*.052f-weapon.up*.007f;
     if(ReviewProfile){
      var stock=weapon.Find(id==25?"Khaki":"Stock");
      var nose=weapon.Find("Bore");
      if(stock&&nose){
       var bounds=stock.GetComponent<MeshRenderer>().bounds;
       bounds.Encapsulate(nose.GetComponent<MeshRenderer>().bounds);
       center=bounds.center;
       offset=(weapon.right+weapon.up*.275f)*(bounds.size.magnitude*.81f);
       if(ReviewReverse){
        center=weapon.TransformPoint(0,.038f,id==21?.219f:id==25?.22f:.245f);
        offset=(weapon.right-weapon.up*.28f)*.112f;
       }
      }
     }else if(ReviewReverse){
      offset-=weapon.right*(2*Vector3.Dot(weapon.right,offset));
      if(id==9){
       center=weapon.TransformPoint(0,.049f,.066f);
       offset=weapon.right*.122f;
      }
     }
     if(!ReviewProfile&&id>=7&&player.Equipment.eagle?.ReviewStamp is MeshRenderer letters&&letters){
      var bounds=letters.localBounds;
      var local=bounds.center;
      var side=Mathf.Abs(local.x)>.0001f?Mathf.Sign(local.x):-1;
      if(ReviewReverse)side=-side;
      local.x=0;
      center=letters.transform.TransformPoint(local);
      float width=letters.transform.TransformVector(Vector3.forward*bounds.size.z).magnitude;
      // Leave enough distance for the near plane even at child scale.
      // A very short legend formerly put the review camera inside the receiver.
      float sideDist=letters.transform.TransformVector(Vector3.right*(Mathf.Abs(bounds.center.x)+bounds.extents.x)).magnitude;
      float slope=sideDist+Mathf.Max(player.view.nearClipPlane+.026f,width*1.27f+.011f);
      offset=weapon.right*(side*slope)+weapon.up*(slope*.105f);
     }
    }
    if(ReviewLetters&&player.Equipment.Selected==5&&!ReviewReverse)
     offset-=player.Equipment.WeaponRoot.forward*.122f;
    if(ReviewDuelPeer){
     // The pelvis follows the physical fall even after the actor stops.
     var delta=ReviewDuelPeer.position-center;
     center+=delta*.5f;
     float retreat=Mathf.Max(0,delta.magnitude-.55f);
     offset=transform.right*(2.03f+retreat)+Vector3.up*(.34f+retreat*.38f)+transform.forward*.24f;
    }
    if(ReviewClubSide>0&&player.CloseWeapon){
     var item=player.melee.root;
     if(ReviewClubSide<=2){
      center=item.position+item.forward*.111f;
      offset=(ReviewClubSide==1?item.right:item.up)*.33f;
     }else{
      center=item.position+item.rotation*player.melee.HandleCenter;
      offset=(ReviewClubSide==3?-item.right+item.up*.17f:item.up-item.right*.22f)*.226f;
     }
     view.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset,item.forward));
    }else view.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset));
   }
   else if(player.ScoutArmed)player.Car.ScoutView(true);
   else if(player.Bicycle)player.BicycleOrbit(view,focus);
   else if(!owner.ThirdPerson&&player.RiseCamera)player.RiseView(view,focus,false);
   else if(player.lifting){
    var center=player.transform.position+Vector3.up*.76f+player.transform.forward*.28f;
    var ray=player.transform.right*2.05f-player.transform.forward*1.42f+Vector3.up*1.06f;
    float distance=ray.magnitude;
    if(Physics.SphereCast(center,.13f,ray.normalized,out var wall,distance,
        Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore)&&
        !wall.transform.IsChildOf(player.transform)&&!wall.transform.IsChildOf(player.lifting.transform))
     distance=Mathf.Clamp(wall.distance-.12f,.8f,distance);
    view.SetPositionAndRotation(center+ray.normalized*distance,Quaternion.LookRotation(-ray));
   }
   else{
    var forward=view.forward;
    var shoulder=-root.right*.46f;
    var at=focus+shoulder-forward*2.6f+Vector3.up*.26f;
    var travel=at-focus;
    if(Physics.SphereCast(focus,.12f,travel.normalized,out var hit,travel.magnitude,
     Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore))
     at=focus+travel.normalized*Mathf.Max(.30f,hit.distance-.12f);
    var lookAt=focus+root.right*Vector3.Dot(at-focus,root.right);
    view.SetPositionAndRotation(at,Quaternion.LookRotation(lookAt-at));
    if(player.RiseCamera)player.RiseView(view,focus,true);
   }
   for(int i=0;i<attachments.Length;i++)attachments[i].SetPositionAndRotation(positions[i],rotations[i]);
   ThirdPersonReticleOffset=player.Equipment.ProjectThirdPersonAim();
  }
  void OnDestroy(){if(root)Destroy(root.gameObject);foreach(var m in owned)if(m)Destroy(m);}
 }

 // Contact arms use the same shoulder, elbow volume joint and source skin as the body.
 internal sealed class ValleyNajinViewArm : MonoBehaviour
 {
  Transform[] bones;List<Mesh> owned=new();int u=5,l=6;
  float twistAngle;
  internal Transform ViewElbow=>bones[l];
  internal bool CheckViewWrist(Vector3 wrist,out float gapMm){
   gapMm=wristGuide?1000*Vector3.Distance(wristGuide.position,wrist):-1;
   if(!gameObject.activeInHierarchy||contactSkin==null||contactSkin.Length<2||!wristGuide)return false;
   foreach(var r in contactSkin)if(!r||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy)return false;
   return true;
  }
  Transform wristGuide,carpalFold;
  Vector3[] heelOutline;
  // Keep the extreme points of the actual end of this sleeve. A curved
  // left cuff and a right cuff can present a different edge at the same
  // flexion. Build once per view arm, no per-frame mesh reads or baking.
  static Vector3[] HeelOutline(Vector3[] points,Vector3 center,Vector3 axis){
   var tips=new List<Vector3>();
   foreach(var p in points)if(Vector3.Dot(p-center,axis)>-.020f)tips.Add(p-center);
   var edge=new HashSet<Vector3>();
   if(tips.Count==0)return Array.Empty<Vector3>();
   var side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
   for(int i=0;i<16;i++){
    var radial=Quaternion.AngleAxis(i*22.5f,axis)*side;
    for(int j=0;j<=4;j++){
     float a=j*11.25f*Mathf.Deg2Rad;
     var normal=axis*Mathf.Cos(a)+radial*Mathf.Sin(a);
     float far=float.NegativeInfinity;
     Vector3 rim=default;
     foreach(var tip in tips){
      float amount=Vector3.Dot(tip,normal);
      if(amount>far){far=amount;rim=tip;}
     }
     edge.Add(rim);
    }
   }
   var result=new Vector3[edge.Count];edge.CopyTo(result);return result;
  }
  void BindViewWrist(SkinnedMeshRenderer surface){
   // Only the view rig owns this extra joint. The world rig, digits and
   // hand mesh retain their original bind poses and contact coordinates.
   var mesh=surface.sharedMesh;
   var joints=surface.bones;
   var bind=mesh.bindposes;
   var weights=mesh.boneWeights;
   var vertices=mesh.vertices;
   Vector3 Rest(int i)=>ValleyNajinAssets.Point(ValleyNajinAssets.Data.rig[i].at);
   var wrist=2*Rest(u==3?23:24)-Rest(l);
   var axis=(wrist-Rest(l)).normalized;
   int guide=joints.Length;
   carpalFold=new GameObject("Wrist flexion").transform;
   carpalFold.SetParent(transform,false);carpalFold.localPosition=wrist;
   wristGuide=new GameObject("Carpal transition").transform;
   wristGuide.SetParent(carpalFold,false);
   Array.Resize(ref joints,guide+1);joints[guide]=wristGuide;
   Array.Resize(ref bind,guide+1);bind[guide]=Matrix4x4.Translate(-wrist);
   for(int i=0;i<vertices.Length;i++){
    var d=vertices[i]-wrist;
    float along=Vector3.Dot(d,axis);
    if(along<=-.055f)continue;
    float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.055f,-.003f,along));
    // Tuck the last ring inside the palm heel, not through the knuckles.
    var radial=d-axis*along;
    vertices[i]-=radial*(.14f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.018f,-.002f,along)));
    vertices[i]+=axis*(.004f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.015f,-.001f,along)));
    weights[i]=w>=.5f?new BoneWeight{boneIndex0=guide,boneIndex1=l,weight0=w,weight1=1-w}:
                       new BoneWeight{boneIndex0=l,boneIndex1=guide,weight0=1-w,weight1=w};
   }
   heelOutline=HeelOutline(vertices,wrist,axis);
   mesh.vertices=vertices;mesh.bindposes=bind;mesh.boneWeights=weights;surface.bones=joints;
  }
  internal void Redress()=>IndexFit.Dress(transform,bones,true);
  internal static Transform UpperSkin(Transform parent,float side,Transform[] bones,List<Mesh> owned){
   var upper=new GameObject("Upper arm").transform;upper.SetParent(parent,false);
   ValleyNajinAssets.Surface(upper,side<0?2:3,bones,ValleyNajinAssets.Data.rig,owned);
   var upperMesh=upper.GetComponent<SkinnedMeshRenderer>().sharedMesh;
   var pins=upperMesh.boneWeights;
   for(int i=0;i<pins.Length;i++)pins[i]=new BoneWeight{boneIndex0=side<0?3:5,weight0=1};
   upperMesh.boneWeights=pins;
   return upper;
  }
  internal static ValleyNajinViewArm Create(Transform parent,float side){
   var arm=new GameObject("Najin continuous contact arm").AddComponent<ValleyNajinViewArm>();arm.transform.SetParent(parent,false);
   arm.u=side<0?3:5;arm.l=arm.u+1;
   arm.bones=ValleyNajinAssets.Bones(arm.transform,ValleyNajinAssets.Data.rig);
   var skin=ValleyNajinAssets.Part(side<0?"arm_left":"arm_right",arm.transform,arm.bones,arm.owned);
   arm.BindViewWrist(skin.GetComponentInChildren<SkinnedMeshRenderer>());
   // Contact arms omit the torso, which normally supplies the upper arm.
   UpperSkin(skin,side,arm.bones,arm.owned);
   arm.contactSkin=skin.GetComponentsInChildren<SkinnedMeshRenderer>(true);
   arm.contactLight=new MaterialPropertyBlock();
   ValleyNajinAssets.Part(side<0?"sleeve_left":"sleeve_right",arm.transform,arm.bones,arm.owned);IndexFit.Dress(arm.transform,arm.bones,true);arm.gameObject.SetActive(false);return arm;
  }
  Renderer[] contactSkin;
  MaterialPropertyBlock contactLight;
  bool crawlLit;
  internal void Pose(Vector3 shoulder,Vector3 elbow,Vector3 wrist,Quaternion handRotation,bool active,float dt,bool crawling=false){
   bool lit=active&&crawling;
   if(lit||crawlLit)ValleyNajin.ArmSurfaces.FrameLight(contactSkin,contactLight,shoulder,elbow,wrist,lit);
   crawlLit=lit;
   if(active)ValleyNajinAssets.WristLight(u==3,elbow,wrist,handRotation*Vector3.forward);
   // All weighted bones, including hips and neck, must follow the contact shoulder.
   Vector3 Rest(int i)=>ValleyNajinAssets.Point(ValleyNajinAssets.Data.rig[i].at);
   transform.SetPositionAndRotation(shoulder-Rest(u),Quaternion.identity);transform.localScale=Vector3.one;
   var restWrist=Rest(u==3?23:24)*2-Rest(l);
   bones[u].SetPositionAndRotation(shoulder,Quaternion.FromToRotation(Rest(l)-Rest(u),elbow-shoulder));
   bones[l].SetPositionAndRotation(elbow,Quaternion.FromToRotation(restWrist-Rest(l),wrist-elbow));
   var axis=(wrist-elbow).normalized;
   var towards=Quaternion.FromToRotation(axis,handRotation*Vector3.forward);
   var turn=Quaternion.RotateTowards(Quaternion.identity,towards,45);
   // Let the flesh bunch along the forearm during wrist flexion. Preserve
   // the hand, palm contacts, wrist pivot and radius in both radial axes.
   // Only the last 55 mm of forearm skin have weights on this joint.
   // First remove swing: projecting the bent palm straight onto
   // the forearm loses its roll as the two axes approach a right
   // angle. Follow the same branch through the signed-angle seam.
   var forearmUp=Vector3.ProjectOnPlane(bones[l].forward,axis);
   var handUp=Quaternion.Inverse(towards)*(handRotation*Vector3.up);
   if(handUp.sqrMagnitude>.0025f&&forearmUp.sqrMagnitude>.0025f){
    float roll=Vector3.SignedAngle(forearmUp,handUp,axis);
    if(gameObject.activeSelf&&Mathf.Abs(roll)>151&&Mathf.Abs(twistAngle)>18)
     roll=Mathf.Sign(twistAngle)*Mathf.Abs(roll);
    float wanted=Mathf.Clamp(roll,-52,52);
    twistAngle=gameObject.activeSelf?Mathf.MoveTowards(twistAngle,wanted,dt*300):wanted;
   }
   // Carry pronation through the cuff instead of untwisting the
   // terminal ring against the forearm's existing 40% twist joint.
   var guideRotation=turn*Quaternion.AngleAxis(twistAngle*.80f,axis)*bones[l].rotation;
   var direction=Quaternion.Inverse(guideRotation)*axis;
   const float overlap=.00625f;
   float reach=overlap;
   foreach(var point in heelOutline)reach=Mathf.Max(reach,Vector3.Dot(point,direction));
   var basis=Quaternion.FromToRotation(Vector3.forward,axis);
   carpalFold.SetPositionAndRotation(wrist,basis);
   carpalFold.localScale=new Vector3(1,1,overlap/reach);
   wristGuide.localRotation=Quaternion.Inverse(basis)*guideRotation;
   bones[u==3?23:24].SetPositionAndRotation((elbow+wrist)*.5f+axis*.003f,
    Quaternion.AngleAxis(twistAngle*.40f,axis)*bones[l].rotation);
   bones[u==3?27:28].SetPositionAndRotation(elbow,Quaternion.Slerp(bones[u].rotation,bones[l].rotation,.5f));
   bones[1].SetPositionAndRotation(shoulder-(Rest(u)-Rest(1)),Quaternion.identity);
   gameObject.SetActive(active);
  }
  void OnDestroy(){foreach(var m in owned)if(m)Destroy(m);}
 }
}
