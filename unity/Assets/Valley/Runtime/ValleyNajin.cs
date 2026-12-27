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
   float speed,twistSpeed,twist,lag;
   int count;
   internal void Pulse(float strength){
    speed=Mathf.Min(72,Mathf.Max(0,speed)+strength*49);
    twistSpeed=Mathf.Clamp(twistSpeed+((count++&1)==0?27:-23)*strength,-41,41);
   }
   public float Push {get;private set;}
   internal Vector3 Step(float dt){
    float Decay(float offset,ref float velocity,float w){
     float v=velocity+w*offset,e=Mathf.Exp(-w*dt);
     velocity=(velocity-w*v*dt)*e;
     return (offset+v*dt)*e;
    }
    Push=Mathf.Min(1.36f,Decay(Push,ref speed,21));
    twist=Decay(twist,ref twistSpeed,23);
    lag=Mathf.Lerp(lag,Push,1-Mathf.Exp(-dt*18));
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
  static Material face22,bodyLight,drawingLight,handLight;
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
  static byte[] fitData;
  static readonly Dictionary<int,Vector3[]> armholes=new();
  static void FitArmhole(Mesh mesh,int id){
   if(armholes.Count==0){
    var bytes=Resources.Load<TextAsset>("NajinPlayer/Armhole").bytes;
    using var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(bytes,false));
    while(reader.BaseStream.Position<bytes.Length){
     int part=reader.ReadInt32();
     var offsets=new Vector3[reader.ReadInt32()];
     for(int i=0;i<offsets.Length;i++)offsets[i]=new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
     armholes.Add(part,offsets);
    }
   }
   mesh.AddBlendShapeFrame("Uncovered shoulder",100,armholes[id],null,null);
  }
  static void ApplyLook(Mesh mesh,int id,BoneWeight[] weights){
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
      weights[v]=new BoneWeight{boneIndex0=left?3:5,boneIndex1=left?17:18,weight0=pin,weight1=1-pin};
     }
     if(id==14){trail[v]=ReadPoint();drift[v]=ReadPoint();}
    }
    mesh.vertices=verts;
    if(id==14){
     mesh.AddBlendShapeFrame("Sidelocks trailing",100,trail,null,null);
     mesh.AddBlendShapeFrame("Sidelocks crosswind",100,drift,null,null);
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

  internal static void Surface(Transform node,int id,Transform[] bones,Joint[] bind,List<Mesh> owned){
   Load();
   bool sleeve=bind==data.rig && (id==8||id==9||id==32||id==33);
   var source=sleeve?Array.Find(Resources.LoadAll<Mesh>("NajinPlayer/Sleeves21"),
       m=>m.name==$"ValleyMesh-{id}-52"):meshes[id];
   var mesh=UnityEngine.Object.Instantiate(source);owned.Add(mesh);
   if(sleeve&&id is 8 or 9)FinishCuff(mesh,Point(bind[id==8?3:5].at));
   var weights=new BoneWeight[mesh.vertexCount];
   if(sleeve){
    var arm=new BoneWeight{boneIndex0=id==8?3:id==9?5:id==32?7:9,weight0=1};
    for(int v=0;v<weights.Length;v++)weights[v]=arm;
   }else{
    var s=skins[id];var jb=Convert.FromBase64String(s.joints);var wb=Convert.FromBase64String(s.weights);
    var jj=new ushort[jb.Length/2];var ww=new float[wb.Length/4];
    Buffer.BlockCopy(jb,0,jj,0,jb.Length);Buffer.BlockCopy(wb,0,ww,0,wb.Length);
    for(int v=0;v<weights.Length;v++){int k=v*4;weights[v]=new BoneWeight{
     boneIndex0=jj[k],boneIndex1=jj[k+1],boneIndex2=jj[k+2],boneIndex3=jj[k+3],
     weight0=ww[k],weight1=ww[k+1],weight2=ww[k+2],weight3=ww[k+3]};}
    if(bind==data.rig||id==6)ApplyLook(mesh,id,weights);
    if(bind==data.rig&&id is 1 or 7)FitArmhole(mesh,id);
    if(bind==data.rig&&id==1){
     // Follow the shirt's clavicle binding under the armhole. Retain the
     // neck transition and the existing hip weights outside the chest band.
     var points=mesh.vertices;
     for(int v=0;v<points.Length;v++){
      var p=points[v];
      if(p.y<1.02f||p.y>=1.256f)continue;
      float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.02f,1.11f,p.y))
             *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.218f,1.256f,p.y)));
      weights[v]=new BoneWeight{boneIndex0=p.x<0?17:18,boneIndex1=1,weight0=w,weight1=1-w};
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
      }
      // Both mesh halves must use the same bend plane at the elbow seam.
      float axial=Vector3.Dot(fitted[v]-bend,downArm);
      if(Mathf.Abs(axial)<.052f){
       float middle=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.004f,.052f,Mathf.Abs(axial)));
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
    handLight=new Material(bodyLight){name="Najin soft hand and forearm"};
    handLight.SetFloat("_Contour",0);
    handLight.SetFloat("_DirectionalShade",.74f);
   }
   r.shadowCastingMode=ShadowCastingMode.Off;
   bool exposedHand=bind==data.handRig||(bind==data.rig&&id is 2 or 3)||node.parent.name is "Najin arm_left" or "Najin arm_right";
   if(exposedHand)SmoothSkinSeams(mesh);
   r.sharedMaterial=exposedHand?handLight:source.name.EndsWith("-54",StringComparison.Ordinal)?drawingLight:bodyLight;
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
  internal static Transform Part(string name,Transform parent,Transform[] bones,List<Mesh> owned,bool hand=false){
   Load();var root=new GameObject("Najin "+name).transform;root.SetParent(parent,false);
   foreach(var p in data.parts)if(p.name==name)foreach(int id in p.meshes){
    var node=new GameObject("Canonical surface").transform;node.SetParent(root,false);
    Surface(node,id,bones,hand?data.handRig:data.rig,owned);
   }
   return root;
  }
  internal static Transform Hand(Transform frame,List<Mesh> owned){
   var model=new GameObject("Najin canonical articulated hand").transform;model.SetParent(frame,false);
   var bones=Bones(model,Data.handRig,true);Part("hand",model,bones,owned,true);return model;
  }
 }

 [DefaultExecutionOrder(200)]
 public sealed class ValleyNajin : MonoBehaviour
 {
  internal ValleyYunmi owner;
  ValleyBicycle previousBike;
  SkinnedMeshRenderer sideHair;
  readonly Collider[] sideHairHits=new Collider[12];
  float floorRoll,kneel;
  // Both rigs keep their authored proportions. Only pose and contact targets change in vehicles.
  internal const float ChildScale=.60f;
  internal const float PatrolScale=.795f*ChildScale;
  internal float ActorScale=>root?root.lossyScale.y:0;
  internal Transform FieldBody=>root;
  ValleyPlayer player;CharacterController controller;Transform root;Transform[] bones;
  readonly Transform[] freeUpper=new Transform[2];
  readonly Dictionary<string,Transform> parts=new();readonly List<Mesh> owned=new();
  readonly Dictionary<int,Vector3> planted=new();readonly Dictionary<int,bool> stance=new();
  bool brakeLeft,wasBraking;
  Vector3 last,worldVelocity,moveDirection=Vector3.forward;float strideMix,waterBlend,diveBlend,swimPitch,gaitBlend,phase,phaseRate,age,crouch,prone,seat,speed;
  readonly HashSet<int> releasedFoot=new();
  public Transform[] Joints=>bones;
  public ValleyCycleAnatomy.Frame BicycleAnatomy {get;private set;}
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
    parts[n]=ValleyNajinAssets.Part(n,root,bones,owned);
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
   sideHair=parts["head"].GetComponentInChildren<SkinnedMeshRenderer>(true);
   breeze=FindAnyObjectByType<ValleySummerAmbience>();priorYaw=transform.eulerAngles.y;
   BuildSideHairContactShapes();FitLayers();
   Redress();
   PoseBody(0);
  }
  Renderer[] headwear;
  readonly List<(SkinnedMeshRenderer surface,int trail,int lateral)> hems=new();
  readonly List<Transform> innerBody=new();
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
   var axis=bones[joint+1].position-start;
   var origin=new Vector4(start.x,start.y,start.z,active?axis.magnitude:0);
   var lower=(bones[i==0?23:24].position-bones[joint+1].position).normalized;
   foreach(var surface in shoulderSurfaces[i]){
    // Preserve each renderer's view clipping and surface state.
    surface.GetPropertyBlock(shoulderLight);
    shoulderLight.SetVector(ShoulderOrigin,origin);
    shoulderLight.SetVector(ShoulderAxis,axis.normalized);
    shoulderLight.SetVector(ElbowDirection,lower);
    surface.SetPropertyBlock(shoulderLight);
   }
  }
  Transform pendant,bracelet,cap;
  Vector2 fabric,fabricSpeed;
  void FitLayers(){
   foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
    var m=r.sharedMesh;if(!m)continue;
    int trail=m.GetBlendShapeIndex("Fabric trail");
    if(trail>=0)hems.Add((r,trail,m.GetBlendShapeIndex("Fabric lateral")));
   }
   void Lining(int joint,int model,Vector3 at,float angle){
    var part=IndexFit.Add(bones[joint],"Inner skin",model,at).transform;
    part.localRotation=Quaternion.Euler(0,0,angle);
    // This closed liner sits under both the skinned torso and the narrower
    // sleeveless armhole. Preserve its height while clearing the side seams.
    if(model==12)part.localScale=Vector3.Scale(part.localScale,new Vector3(.57f,1,.67f));
    if(model==13)part.localScale=Vector3.Scale(part.localScale,new Vector3(.84f,1,.84f));
    innerBody.Add(part);
   }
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
    var arm=parts[i==0?"arm_left":"arm_right"].GetComponentsInChildren<SkinnedMeshRenderer>(true);
    surface.sharedMaterial=arm[0].sharedMaterial;
    surface.shadowCastingMode=ShadowCastingMode.Off;
    // The proximal patch is a child of the body, not the elbow mesh.
    var upper=parts["body"].Find(i==0?"Left shoulder skin":"Right shoulder skin");
    shoulderSurfaces[i]=new Renderer[arm.Length+(upper?2:1)];
    if(upper)originalShoulder[i]=shoulderSurfaces[i][arm.Length+1]=upper.GetComponent<SkinnedMeshRenderer>();
    Array.Copy(arm,shoulderSurfaces[i],arm.Length);
    shoulderSurfaces[i][arm.Length]=surface;
   }
   Lining(15,12,new Vector3(0,.021f,0),0);
   Lining(3,13,default,-11);Lining(5,13,default,11);
   Lining(7,14,default,0);Lining(9,14,default,0);
  }
  void Drape(float dt,bool plain){
   foreach(var skin in innerBody)if(skin.gameObject.activeSelf!=plain)skin.gameObject.SetActive(plain);
   if(!plain||dt<=0)return;
   var drive=root.InverseTransformDirection(worldVelocity)*Mathf.Clamp01(speed*.6f);
   float bounce=Mathf.Sin(phase*2-.5f)*gaitBlend;
   var target=Vector2.ClampMagnitude(new Vector2(drive.z*.135f+.26f*swing.x+.12f*bounce,-drive.x*.128f+.39f*swing.y),1);
   fabric=Vector2.SmoothDamp(fabric,target,ref fabricSpeed,.094f,15,dt);
   foreach(var item in hems){
    float bias=item.surface.sharedMesh.bounds.center.x<0?-1:1;
    item.surface.SetBlendShapeWeight(item.trail,100*Mathf.Clamp(fabric.x+.14f*bias*gaitBlend*Mathf.Sin(phase),-.6f,1));
    item.surface.SetBlendShapeWeight(item.lateral,100*fabric.y);
   }
   if(pendant){
    pendant.localRotation=Quaternion.Euler(2.7f*bounce,6*locks.y,-5*fabric.y);
    pendant.localPosition=new Vector3(.004f*locks.y,.016f+.003f*bounce,.022f+.004f*Mathf.Abs(fabric.x));
   }
   if(bracelet){
    bracelet.localRotation=Quaternion.Euler(4*bounce,10*fabric.y+6*bounce,-10+3*locks.x);
    bracelet.localPosition=new Vector3(-.031f,-.146f+.006f*bounce,.007f);
   }
   if(cap)cap.localRotation=Quaternion.Euler(.64f*bounce,.93f*locks.y,.45f*fabric.y);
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
   if(cockpitHidden)foreach(var bone in bones)if(bone&&bone.Find("Patrol uniform") is Transform outfit)outfit.gameObject.SetActive(false);
   var worn=new List<Renderer>(bones[2].GetComponentsInChildren<Renderer>(true));
   cap=bones[2].Find("Index 3");bracelet=bones[4].Find("Index 4");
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
   var wind=breeze&&!player.Underwater?breeze.LocalBreeze:Vector3.zero;
   var force=root.InverseTransformDirection(wind-v-Vector3.ClampMagnitude((v-priorVelocity)/dt,26)*.173f);
   var rotation=(Quaternion.Inverse(lastHead)*head).eulerAngles;
   float turn=Mathf.Clamp((.76f*Mathf.DeltaAngle(0,rotation.y)+.24f*Mathf.DeltaAngle(priorYaw,yaw))/dt,-330,330);
   float nod=Mathf.Clamp(Mathf.DeltaAngle(0,rotation.x)/dt,-210,210);
   lastHead=head;priorYaw=yaw;priorVelocity=v;
   var goal=new Vector2(Mathf.Clamp(-force.z*.165f+.051f*force.y-.0013f*nod,-.32f,1),
    Mathf.Clamp(force.x*.18f+turn*.0036f,-1,1));
   // Integration in short substeps keeps the return swing stable at low frame rates.
   int count=Mathf.CeilToInt(dt*120);
   float h=dt/count;
   for(int n=0;n<count;n++){
    swingRate+=((goal-swing)*145-swingRate*(player.Underwater?29:14))*h;
    swing+=swingRate*h;
    swing.x=Mathf.Clamp(swing.x,-.36f,1);swing.y=Mathf.Clamp(swing.y,-1,1);
    var fringe=new Vector2(goal.x,Mathf.Clamp(force.x*.13f-turn*.0029f,-1,1));
    lockRate+=((fringe-locks)*302-lockRate*20)*h;
    locks+=lockRate*h;
    cascade[0]=swing;
    for(int i=1;i<4;i++)cascade[i]=Vector2.Lerp(cascade[i],cascade[i-1],1-Mathf.Exp(-h*(36-i*4)));
   }
   if(sideHair&&sideHair.sharedMesh.GetBlendShapeIndex("Sidelocks trailing")>=0){
    sideHair.SetBlendShapeWeight(0,100*Mathf.Clamp(locks.x,-.18f,1));
    sideHair.SetBlendShapeWeight(1,100*Mathf.Clamp(locks.y,-.85f,.85f));
   }
  }
  void BuildSideHairContactShapes(){
   if(!sideHair)return;
   var mesh=sideHair.sharedMesh;
   var vertices=mesh.vertices;
   var colors=mesh.colors;
   for(int side=-1;side<=1;side+=2){
    var offsets=new Vector3[vertices.Length];
    for(int i=0;i<offsets.Length;i++){
     var point=vertices[i];
     if(colors[i].g<=colors[i].r||point.x*side<.070f||point.y>=1.37f)continue;
     float influence=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.37f,1.19f,point.y))
      *Mathf.SmoothStep(0,1,Mathf.InverseLerp(.070f,.11f,point.x*side));
     offsets[i]=new Vector3(side*.085f,.055f,-.022f)*influence;
    }
    mesh.AddBlendShapeFrame(side<0?"Left sidelock clearance":"Right sidelock clearance",100,offsets,null,null);
   }
  }

  internal static void UpdateSideHair(SkinnedMeshRenderer sideHair,Transform[] bones,Transform actor,
   Collider ignored,Collider[] hits,LayerMask environment,float dt,float stock=0){
   if(!sideHair)return;
   var head=bones[2];
   for(int side=-1;side<=1;side+=2){
    var tip=head.TransformPoint(new Vector3(side*.122f,-.149f,.097f));
    var shoulder=bones[side<0?3:5].position;
    float contact=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.080f,Vector3.Distance(tip,shoulder)));
    if(side>0)contact=Mathf.Max(contact,stock);
    float drift=sideHair.GetBlendShapeWeight(1)*.01f;
    contact=Mathf.Max(contact,Mathf.Clamp01(-side*drift)*.44f);
    int count=Physics.OverlapSphereNonAlloc(tip,.035f,hits,environment,QueryTriggerInteraction.Ignore);
    for(int i=0;i<count;i++){
     var surface=hits[i];
     if(surface==ignored||surface.transform.IsChildOf(actor))continue;
     contact=1;
     break;
    }
    int index=sideHair.sharedMesh.blendShapeCount-(side<0?2:1);
    float previous=sideHair.GetBlendShapeWeight(index);
    float weight=Mathf.Lerp(previous,100*contact,1-Mathf.Exp(-dt*24));
    if(Mathf.Abs(weight-previous)>.05f)sideHair.SetBlendShapeWeight(index,weight);
   }
  }

  internal SkinnedMeshRenderer[] FallSurfaces()=>root?
   root.GetComponentsInChildren<SkinnedMeshRenderer>(true):Array.Empty<SkinnedMeshRenderer>();

  internal float FarthestVisibleVertex(){
   if(!root)return float.NaN;
   float distance=0;
   var baked=new Mesh();
   var vertices=new List<Vector3>();
   foreach(var surface in root.GetComponentsInChildren<SkinnedMeshRenderer>()){
    surface.BakeMesh(baked);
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
   internal Vector3 Resolve(Vector3 axis,Vector3 pole,float dt){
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
    frame=now;
    return previous=wanted.normalized;
   }
  }
  readonly BendPlane[] limbs=new BendPlane[4];
  Vector3 Knee(int index,float dt,Vector3 a,Vector3 b,Vector3 pole,float upper,float lower){
   var d=b-a;float length=Mathf.Clamp(d.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
   var axis=d.sqrMagnitude<1e-10f?Vector3.down:d.normalized;float x=(upper*upper-lower*lower+length*length)/(2*length);
   var bend=limbs[index].Resolve(axis,pole,dt);
   return a+axis*x+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-x*x));
  }
  Vector3 Plant(int side,Vector3 foot,bool on,float dt,float angle,Vector3 front){
   if(player.momentum.pose.y>.002f||speed<.12f||prone>.1f||seat>.1f||!controller.isGrounded){releasedFoot.Remove(side);planted.Remove(side);stance[side]=false;return foot;}
   var world=root.TransformPoint(foot);
   if(on){
    if(releasedFoot.Contains(side))return foot;
    if(!stance.TryGetValue(side,out bool was)||!was||!planted.ContainsKey(side)){
     float elapsed=Mathf.Repeat(angle,Mathf.PI*2)/Mathf.Max(.001f,phaseRate);
     planted[side]=root.TransformPoint(front)-worldVelocity*elapsed;
    }
    var held=root.InverseTransformPoint(planted[side]);held.y=foot.y;
    // Limited release also handles strafing and fast turns without knee overreach.
    float slip=Vector3.Distance(held,foot);
    if(slip>=.23f){releasedFoot.Add(side);return foot;}
    // Transfer weight off the planted foot before releasing it on a turn.
    var release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.127f,.23f,slip));
    stance[side]=true;return Vector3.Lerp(held,foot,release);
   }
   stance[side]=false;releasedFoot.Remove(side);return foot;
  }
  float GroundedAnkleHeight(Vector3 foot){
   var world=root.TransformPoint(foot);
   var origin=new Vector3(world.x,root.position.y+.42f,world.z);
   if(Physics.Raycast(origin,Vector3.down,out var hit,.90f,player.interactionMask,QueryTriggerInteraction.Ignore) &&
      hit.collider!=controller && hit.normal.y>.55f)
    return root.InverseTransformPoint(hit.point).y+foot.y;
   return foot.y;
  }

  float ContactDuty(float stride)=>Mathf.Clamp(stride*ChildScale/player.GaitStepDistance,.08f,.32f);
  float forwardLoad,previousPace;
  internal float ReviewDuty,ReviewLean;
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
   var foot=rest+moveDirection*(travel*stride);
   foot.y=GroundedAnkleHeight(foot);
   float heel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,1,step));
   float roll=supported?-9*(1-Mathf.SmoothStep(0,1,step*4))+heel*Mathf.Lerp(19,29,run):
       Mathf.Lerp(Mathf.Lerp(19,-9,Mathf.SmoothStep(0,1,step)),air.y,run);
   pitch=roll*moveDirection.z;
   if(!supported)foot.y+=Mathf.Lerp(.050f*Mathf.Pow(Mathf.Sin(step*Mathf.PI),1.65f),air.x*.67f,run);
   float rad=Mathf.Abs(pitch)*Mathf.Deg2Rad;
   foot.y+=Mathf.Max(0,(pitch>0?.146f:.063f)*Mathf.Sin(rad)-rest.y*(1-Mathf.Cos(rad)));
   return foot;
  }
  void LateUpdate(){
   if(!root||!player)return;
   if(player.PlaybackStarted&&!player.PhoneActive&&!player.Paused&&Input.GetKeyDown(KeyCode.V))owner.ThirdPerson=!owner.ThirdPerson;
   if(player.PlaybackStarted&&!player.PhoneActive&&!player.Paused&&Input.GetKeyDown(KeyCode.G))owner.Perform("wave");
   float dt=player.Paused?0:(ReviewStepSeconds??Mathf.Min(.06f,Time.deltaTime));age+=dt;owner.CanonicalStep(dt);
   if(player.BicycleFall||player.Rewinding||(player.StrategicView&&player.StrategicView.Active&&!player.StrategicView.Riding)){
    root.gameObject.SetActive(false);
    if(player.BicycleFall)player.hands.HideOnFall();
    last=transform.position;
    return;
   }
   root.gameObject.SetActive(true);
   var motion=transform.position-last;last=transform.position;
   speed=dt>0?Mathf.Min(6,Vector3.ProjectOnPlane(motion,Vector3.up).magnitude/dt):0;
   if(motion.sqrMagnitude>1){speed=0;planted.Clear();stance.Clear();releasedFoot.Clear();gaitBlend=strideMix=0;}
   strideMix=Mathf.MoveTowards(strideMix,Mathf.InverseLerp(2.8f,5.05f,speed),dt*5);
   gaitBlend=Mathf.MoveTowards(gaitBlend,Mathf.Clamp01(speed/.75f),dt*7);
   phaseRate=speed>.07f?speed*Mathf.PI/player.GaitStepDistance:0;
   if(speed>.07f){
    phase+=phaseRate*dt;worldVelocity=Vector3.ProjectOnPlane(motion,Vector3.up)/dt;
    var direction=transform.InverseTransformDirection(worldVelocity).normalized;
    moveDirection=Vector3.RotateTowards(moveDirection,direction,dt*14,0);
   }
   float alpha=1-Mathf.Exp(-dt*14);
   crouch=Mathf.Lerp(crouch,!player.Prone&&Crouched(controller)&&!player.Seated?1:0,alpha);
   waterBlend=Mathf.Lerp(waterBlend,player.Swimming?1:0,alpha);
   diveBlend=Mathf.Lerp(diveBlend,player.Diving?1:0,1-Mathf.Exp(-dt*7));
   swimPitch=Mathf.Lerp(swimPitch,player.DivePitch,1-Mathf.Exp(-dt*6));
   prone=Mathf.Lerp(prone,player.Prone||player.Swimming?1:0,alpha);seat=Mathf.Lerp(seat,player.Seated?1:0,alpha);
   if(player.lowEntry.Active){
    prone=player.lowEntry.dive?player.lowEntry.Lower:0;
    crouch=player.lowEntry.dive?0:player.lowEntry.Lower;
    gaitBlend*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.36f,player.lowEntry.Phase));
    planted.Clear();releasedFoot.Clear();
   }
   if(player.Car){seat=player.Car.Scout?player.Car.SitInCar(player.Car.localSeat):player.Car.Sit;airborne=0;speed=0;gaitBlend=0;crouch=prone=waterBlend=0;}
   PoseBody(dt);
   if(dt>0&&player.CloseWeapon)player.melee.ResolveContact();
   player.Equipment?.FinishLaunchPose();

   if(Face&&!FaceReviewOverride){
    var expression=player.BlastExposure>.08f?"surprised":player.Health<35?"tired":player.Equipment.Aiming?"determined":"neutral";
    if(Face.CurrentExpression!=expression)Face.SetExpression(expression);
    Face.SetBlink(Mathf.Repeat(age,4.1f)>3.98f);
    Face.SetGaze(fixation);
   }
   if(player.Car){if(owner.ThirdPerson&&player.ScoutArmed)Camera();else player.Car.CameraPose(owner.ThirdPerson);return;}
   if(owner.ThirdPerson&&(!player.StrategicView||!player.StrategicView.Riding))Camera();
  }
  bool cockpitHidden;
  float airborne,flightTime,landing,previousDrop;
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
  float gazeYaw;
  bool trackingLook;
  Vector3 headAngles,headSpeed;
  Vector2 fixation,eyeSpeed;
  internal Vector2 ReviewGaze=>fixation;
  internal Vector3 ReviewHead=>headAngles;
  Quaternion LookMotion(float dt,float aim,float effort,float beat){
   float yaw=root.eulerAngles.y;
   float delta=trackingLook?Mathf.DeltaAngle(gazeYaw,yaw):0;
   gazeYaw=yaw;trackingLook=true;
   if(dt<=0||Mathf.Abs(delta)>55){
    fixation=eyeSpeed=Vector2.zero;headAngles=headSpeed=Vector3.zero;
    return Quaternion.identity;
   }
   var car=player.Car;
   float sweep=Mathf.Clamp(delta/dt,-320,320);
   float pitch=car?car.pitch:player.LookElevation;
   float rest=(1-gaitBlend)*(1-waterBlend)*(1-aim)*(1-prone);
   float inspect=player.lifting?1:player.Equipment!=null&&player.Equipment.Busy?.78f:0;
   float idleLook=Mathf.Sin(age*1.57f)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.87f,Mathf.Sin(age*.86f)))*rest;
   float lateral=car?car.yaw*.72f:Mathf.Clamp(sweep*.072f,-19,19)+moveDirection.x*gaitBlend*7;
   float yawGoal=lateral+idleLook*7.5f;
   float nod=Mathf.Clamp(pitch*.47f,-22,26)+inspect*12+1.5f*rest*Mathf.Sin(age*2.12f)
      +effort*1.65f*Mathf.Sin(beat*2-.86f)+landing*3.4f;
   float limit=(1-.68f*aim)*(1-.62f*prone)*(1-.68f*waterBlend);
   if(car)limit*=Mathf.Lerp(.32f,.78f,seat);
   var goal=new Vector3(nod,yawGoal,Mathf.Clamp(-.18f*yawGoal+rest*1.75f*Mathf.Sin(age*1.23f),-5,5))*limit;
   headAngles=Vector3.SmoothDamp(headAngles,goal,ref headSpeed,.126f,186,dt);
   // Eyes acquire a target before the neck settles. The iris never moves the lids.
   var look=new Vector2((yawGoal-headAngles.y)*.051f+.21f*idleLook,
      -(pitch-headAngles.x)*.026f-.38f*inspect+.08f*rest*Mathf.Sin(age*2.84f));
   fixation=Vector2.SmoothDamp(fixation,Vector2.ClampMagnitude(look,1),ref eyeSpeed,.042f,28,dt);
   return Quaternion.Euler(headAngles);
  }
  float stancePhase;
  readonly Vector3[] displayScales=new Vector3[3];
  readonly Transform[] displayParts=new Transform[3];
  readonly Vector3[] displayPositions=new Vector3[3];
  ValleyHands.Chain displayLeft,displayRight;
  internal float StockGap,DisplayFactor=1;
  internal Vector3 DisplayCorrection;
  internal void RestoreDisplay(){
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
    gear.Selected is 11 or 12 or 13 or 14 or 15 or >=18 and <=29 and not 25,gear.Selected==15,gear.Selected is 1 or 2 or 3 or 32);
   r.FitDisplay(anchor,factor,gear.FingerTargets(false),refit:gear.Selected is 1 or 2 or 3 or 32);
   rig.position=anchor+(rig.position-anchor)*factor;
   rig.localScale*=factor;

   DisplayFactor=factor;
  }
  void PoseBody(float dt){
   var data=ValleyNajinAssets.Data;var s=data.skeleton;bool full=owner&&owner.ThirdPerson||player.Car&&(player.Car.Scout?!player.Car.localSeat.Settled:!player.Car.Ready);
   var bike=player.Bicycle;if(bike&&bike!=previousBike){bike.visualRider.UseYunmiBody();previousBike=bike;}
   BicycleAnatomy=bike?ValleyCycleAnatomy.FromBike(bike):null;
   root.SetPositionAndRotation(bike?bike.transform.position:transform.position,bike?Quaternion.LookRotation(bike.Forward,bike.transform.up):transform.rotation);
   Vector3 CyclePoint(Vector3 q)=>root.InverseTransformPoint(ValleyCycleAnatomy.WorldPoint(bike,q));
   var shift=ValleyGait.Flight(strideMix,false,true);
   float run=shift.x,stride=Mathf.Min(player.GaitStepDistance*Mathf.Lerp(.355f,.263f,shift.x),speed*.14f);
   float travel=gaitBlend;
   float cycle=phase/(2*Mathf.PI);
   var gait=Vector3.Lerp(ValleyGait.At(0,cycle),ValleyGait.At(1,cycle),run);
   var rest=ValleyGait.At(3,age/4.1f);
   var crawl=ValleyGait.At(2,cycle);
   float upright=(1-prone)*(1-seat)*(1-crouch);
   float idle=(1-travel)*upright;
   float lateral=Mathf.Abs(moveDirection.x);
   bool flying=!player.Car&&!controller.isGrounded&&!player.Swimming&&!bike&&!player.Seated;
   if(!flying&&airborne>.45f)landing=Mathf.Clamp01(-previousDrop*.22f);
   previousDrop=controller.velocity.y;
   airborne=Mathf.MoveTowards(airborne,flying?1:0,dt*9);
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
   if(bike)hip=CyclePoint(BicycleAnatomy.Hip);
   hip.y-=player.LiftBend*.26f;
   var gear=player.Equipment;
   // The lead foot plants first. Transfer the weight before drawing the rear foot in.
   bool standing=!player.Car&&!bike&&!player.lifting&&!player.Seated&&!player.Swimming&&!entry.Active;
   bool aiming=standing&&gear!=null&&gear.Visible&&gear.Selected<30&&(gear.Aim>.06f||gear.FlagSelected&&!gear.Busy);
   float stanceTarget=aiming&&speed<.14f?1:0;
   stancePhase=standing?Mathf.MoveTowards(stancePhase,stanceTarget,dt*(stanceTarget>0?3.05f:4.1f)):0;
   float stable=upright*(1-airborne)*(1-waterBlend)*(1-travel);
   float lead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.54f,stancePhase));
   float rearStep=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1,stancePhase));
   float brace=stable*Mathf.SmoothStep(0,1,stancePhase);
   float frontLift=Mathf.Sin(lead*Mathf.PI),backLift=Mathf.Sin(rearStep*Mathf.PI);
   hip+=new Vector3(.019f*frontLift-.023f*backLift,-.012f*(frontLift+backLift),0)*stable;
   hip+=new Vector3(-.016f,-.054f,.014f)*brace;
   ReviewDuty=ContactDuty(stride);
   float heelPhase=Mathf.Repeat(cycle,.5f)/ReviewDuty;
   float driveWeight=standing&&controller.isGrounded?upright*travel*(1-waterBlend)*(1-airborne):0;
   float accel=dt>0?Mathf.Clamp((speed-previousPace)/(dt*14),-1,1):0;
   previousPace=speed;
   forwardLoad=Mathf.Lerp(forwardLoad,accel,1-Mathf.Exp(-dt*9));
   float pressure=Mathf.Clamp01(heelPhase);
   float launch=Mathf.Sin(pressure*Mathf.PI);
   float floatPhase=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(1,.5f/ReviewDuty,heelPhase));
   float thrust=driveWeight*moveDirection.z;
   hip.z+=thrust*(.014f*Mathf.Sin((pressure-.5f)*2*Mathf.PI)+.023f*forwardLoad);
   // Absorb the landing before pushing off. Keep the thigh and shin within
   // reach at heel strike, then let the centre of mass rise in flight.
   float height=s.hipHeight-Mathf.Lerp(.075f,.080f,run)-.019f*launch+floatPhase*Mathf.Lerp(.027f,.068f,run);
   hip.y=Mathf.Lerp(hip.y,height,driveWeight*(1-Mathf.Clamp01(impulse.z*5)));
   float leanDrive=thrust*(Mathf.Lerp(2.6f,4.3f,run)+6*forwardLoad+1.7f*launch);
   ReviewLean=leanDrive;
   var torso=Quaternion.Euler(Mathf.Lerp((2+5*(1-run))*travel,20,crouch)*(1-seat)*(1-prone)+90*prone,
    -gait.x*(4+3*run)*travel*upright+rest.x*1.4f*idle,
    gait.y*1.8f*travel*upright+rest.y*.8f*idle+crawl.y*6*travel*prone);
   torso*=Quaternion.Euler(leanDrive+8*brace,16*brace,-1.8f*brace);
   var drive=ValleyGait.Drive(cycle);
   float sprint=run*travel*upright;
   // The Blender pitch is the entire lean. Never add arm drive to the spine.
   float incline=shift.y*travel*upright*(1-waterBlend);
   float load=impulse.x-impulse.y*28+(ValleyGait.Loaded(cycle).y-2)*incline+landing*8;
   torso*=Quaternion.Euler(rest.z*1.1f*idle+load,-drive.y*3.5f*sprint-loaded.z+shiftWeight*1.7f,drive.y*3*sprint-shiftWeight*.85f);
   torso*=Quaternion.Euler((4.1f+1.8f*Mathf.Sin(beat*2-.27f))*effort,
      -4.5f*Mathf.Cos(beat-.31f)*effort,1.25f*Mathf.Sin(beat)*effort);
   torso*=Quaternion.Euler(-low.z*2*bent,-low.x*6*bent,gait.y*3*bent);
   var recoil=player.shotMotion.Step(dt)*(1-.36f*kneel-.60f*prone)*(1-waterBlend);
   hip.z-=.021f*recoil.x;
   torso*=Quaternion.Euler(-5.8f*recoil.x,2.35f*recoil.x+1.9f*recoil.y,2.6f*recoil.y);
   var lyingRotation=Quaternion.AngleAxis(floorRoll*prone,Vector3.forward);
   torso=Quaternion.AngleAxis(-player.CoverLean,Vector3.forward)*lyingRotation*torso;
   if(player.lifting)torso=Quaternion.Euler(50*player.LiftBend,0,0)*torso;
   if(bike)torso=Quaternion.Euler(Mathf.Max(22,BicycleAnatomy.Pose.Lean*Mathf.Rad2Deg)+bike.Motion.Transfer*5,0,0);
   if(player.CloseWeapon)torso=Quaternion.Euler(7*Mathf.Abs(player.melee.Twist),player.melee.Twist*(bike?-22:38),0)*torso;
   if(Mathf.Abs(player.meleeLean)>.002f)torso=Quaternion.Euler(-8*Mathf.Abs(player.meleeLean),0,-14*player.meleeLean)*torso;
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
   var pelvicTurn=Quaternion.Euler(0,lowTurn.Lag+10*brace+5.2f*effort*Mathf.Cos(beat),-2.25f*effort*Mathf.Sin(beat));
   hip=Quaternion.Euler(0,lowTurn.Lag,0)*hip;
   Bone(0,hip,pelvicTurn*Quaternion.Slerp(lyingRotation*Quaternion.Euler(90*prone+load*.8f*upright,loaded.z*.42f-turn.y,0),waterTurn*Quaternion.Euler(90,0,0),waterBlend));
   var scoutSeat=player.Car&&player.Car.Scout?player.Car.localSeat:null;
   if(player.Car){
    float tuck=player.Car.BendIn(scoutSeat);
    torso=Quaternion.Euler(34*tuck+(scoutSeat!=null?16*Mathf.Sin(scoutSeat.rise*Mathf.PI):0),0,0)*torso;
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
    Bone(i,hip+spine*(Rest(i)-Rest(0)),spine);
   }
   Bone(31,hip+Vector3.up*(.10f*Mathf.Clamp01(crouch+seat*.8f)*(1-prone)),Quaternion.Euler(90*prone+load*.8f*upright,0,0));

   var headTurn=torso*Quaternion.Euler(-72*prone-8*crouch-.78f*load-1.6f*shift.z*upright-4*travel*(1-run)*upright,drive.y*2*sprint+turn.x*1.35f,turn.y*.12f*travel);headTurn=Quaternion.Slerp(headTurn,waterTurn*Quaternion.Euler(34+27*diveBlend,roll*17,0),waterBlend);
   headTurn*=Quaternion.Euler(-.50f*leanDrive-6*brace,-15*brace,1.3f*brace);
   headTurn*=Quaternion.Euler(4.7f*recoil.x-1.52f*recoil.z,-1.63f*recoil.x,-1.8f*recoil.y);
   // Share head pitch across the cervical chain while preserving neck length.
   var neck=hip+torso*(Rest(16)-Rest(0));
   headTurn*=Quaternion.Euler(-3.2f*effort,4.5f*effort*Mathf.Cos(beat-.31f),-1.1f*effort*Mathf.Sin(beat));
   if(bike)headTurn*=Quaternion.Euler(0,player.BikeLook*.86f,0);
   var attention=LookMotion(dt,gear!=null?gear.Aim:0,effort,beat);
   var bend=Quaternion.Slerp(torso,headTurn,.42f*waterBlend+.38f*incline)
      *Quaternion.Slerp(Quaternion.identity,attention,.36f);
   headTurn*=attention;
   // Translate both grips and the prop together, projecting into the intersection
   // of the two shoulder reach spheres before neck clearance and elbow IK.
   WristGap=PalmGap=CarryHeight=StockGap=0;DisplayFactor=1;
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
    var pocket=rightShoulder;
    float mount=0;
    if((stock||tube)&&rightGrip!=null&&leftGrip!=null){
     var id=gear.Selected;
     if(tube)butt=gear.WeaponRoot.TransformPoint(0,-.081f,-.245f);
     float factor=id switch{1=>.70f,3=>.78f,5=>.53f,10 or 11=>.52f,14 or 15 or 28=>.355f,_=>.39f};
     FitDisplay(gear,leftGrip,rightGrip,butt,factor);
     var point=root.InverseTransformPoint(butt);
     mount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.34f,.96f,gear.Draw));
     var forward=root.InverseTransformDirection(gear.WeaponRoot.forward);
     var cushion=FieldUniform.Role==FieldRole.Najin?.107f:.133f;
     pocket+=tube?new Vector3(.134f,.091f,.005f):
      new Vector3(-.017f,-.067f+.041f*gear.Aim,cushion);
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
     var shoulderPos=i==0?hip+torso*(Rest(3)-Rest(0)):rightShoulder;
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
    if(mount>.99f)StockGap=Vector3.Distance(root.InverseTransformPoint(butt)+reachShift,pocket);
    var correction=root.TransformVector(reachShift);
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
    var lean=Quaternion.Euler(10.5f-4*prone,0,rollIn)*bend;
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
   for(int side=-1;side<=1;side+=2){
    bool left=side<0;int u=left?3:5,t=left?7:9,footidx=left?19:20;
    float a=phase+(left?0:Mathf.PI),step=Mathf.Sin(a);
    var restingFoot=Rest(footidx);
    bool landGait=!bike && controller.isGrounded && crouch<.1f && prone<.1f && seat<.1f && speed>.12f;
    bool supporting=step>=0;
    float footPitch=0;
    var ankle=landGait?MovingAnkle(restingFoot,a,stride,run,out supporting,out footPitch):
     restingFoot+moveDirection*(Mathf.Cos(a)*stride)+Vector3.up*(Mathf.Max(0,-step)*(.055f+run*.045f)*travel);
    ankle.x+=side*(.016f+.008f*step)*effort;
    ankle=Vector3.Lerp(ankle,restingFoot+new Vector3(side*.068f,0,0),airborne)
        +new Vector3(0,leap.x*(left?1:.63f),leap.y*(left?1:-1));
    var lowFoot=ValleyGait.LowStep(a/(2*Mathf.PI));
    var readyFoot=new Vector3(restingFoot.x,restingFoot.y,.10f);
    var lowTarget=readyFoot+moveDirection*(stride*.58f*lowFoot.x);
    if(crouch>.01f&&controller.isGrounded)
     lowTarget.y=GroundedAnkleHeight(lowTarget)+Mathf.Max(0,lowFoot.y)*travel;
    ankle=Vector3.Lerp(ankle,lowTarget,crouch);
    ankle=Vector3.Lerp(ankle,new Vector3(Rest(footidx).x,player.Car?.31f:Rest(footidx).y,player.Car?.44f:.28f),seat);
    ankle=Vector3.Lerp(ankle,new Vector3(side*(.105f+.07f*Mathf.Max(0,-side*crawl.x)*travel),Rest(footidx).y,-.58f-side*crawl.x*.1f*travel),prone);
    var front=Vector3.Lerp(Rest(footidx)+moveDirection*stride,readyFoot+moveDirection*(stride*.58f),crouch);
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
    if(!bike&&!left)ankle=Vector3.Lerp(ankle,new Vector3(.11f,.85f,.73f),player.StrikeWeight);
    var cycleArm=bike?(left?BicycleAnatomy.Left:BicycleAnatomy.Right):null;
    if(bike)ankle=CyclePoint(cycleArm.Shoe)+Vector3.up*s.ankleOffset;else if(!entry.Active)ankle=Plant(side,ankle,supporting,dt,a,front);
    if(!bike&&!entry.Active&&prone<.1f&&seat<.1f){
     // Keep each foot in its own lane, including the held contact after a reversal.
     float width=Mathf.Lerp(.054f,.076f,lateral)+.018f*effort;
     ankle.x=side*Mathf.Clamp(side*ankle.x,width,.24f);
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
    float footSet=(left?lead:rearStep)*stable;
    if(footSet>.0001f){
     ankle+=new Vector3(side*.067f,0,left?.112f:-.101f)*footSet;
     var stepFloor=GroundedAnkleHeight(new Vector3(ankle.x,restingFoot.y,ankle.z));
     ankle.y+=Mathf.Clamp(stepFloor-ankle.y,-.095f,.095f)*footSet+.032f*(left?frontLift:backLift)*stable;
    }
    var h=hip+pelvicTurn*lyingRotation*Quaternion.Euler(0,loaded.z*.7f,0)*(Rest(t)-Rest(0));ankle=Reach(h,ankle,s.thigh+s.shin);
    ankle=Reach(h,Vector3.Lerp(ankle,h+waterTurn*ValleyGait.Stroke(side,1,stroke,diveBlend),waterBlend),s.thigh+s.shin);
    var kneePole=Vector3.Slerp(Vector3.forward+Vector3.right*side*(.06f+.16f*lateral*travel+.08f*effort+.24f*airborne+.18f*footSet),Vector3.down,prone);
    if(player.Car){
     float phaseIn=player.Car.RideStage(scoutSeat);
     float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.436f,phaseIn))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,.73f,phaseIn)));
     kneePole+=Vector3.up*lift*1.36f;
    }
    kneePole=Quaternion.Slerp(pelvicTurn,footTurn,.56f)*kneePole;
    var knee=Knee(left?0:1,dt,h,ankle,Vector3.Lerp(kneePole,waterTurn*new Vector3(side*.85f*diveBlend,-1,0),waterBlend),s.thigh,s.shin);
    Limb(t,t+1,h,knee);Fore(t+1,Rest(footidx),knee,ankle);
    var shoe=Quaternion.Euler(landGait?footPitch:90*prone-Mathf.Max(0,-step)*14*run*(1-crouch-seat-prone),0,0);
    if(bike)shoe=Quaternion.LookRotation(root.InverseTransformDirection(ValleyCycleAnatomy.WorldDirection(bike,cycleArm.ShoeMatrix.MultiplyVector(Vector3.forward))),root.InverseTransformDirection(ValleyCycleAnatomy.WorldDirection(bike,cycleArm.ShoeMatrix.MultiplyVector(Vector3.up))));
    shoe=Quaternion.Slerp(shoe,waterTurn*Quaternion.Euler(127,side*20*diveBlend,0),waterBlend);
    shoe=footTurn*Quaternion.Euler(0,(left?-6:23)*footSet,0)*shoe;
    Bone(footidx,ankle,shoe);Bone(footidx+2,ankle+shoe*(Rest(footidx+2)-Rest(footidx)),shoe);
    int volume=left?29:30;Bone(volume,knee,Quaternion.Slerp(bones[t].localRotation,bones[t+1].localRotation,.5f));
    int twist=left?25:26;Bone(twist,Vector3.Lerp(knee,ankle,.5f),bones[t+1].localRotation);
    float moved=Vector3.Distance(ankle,Rest(footidx));if(left)LeftFootTravel=moved;else RightFootTravel=moved;
    var shoulder=hip+torso*(Rest(u)-Rest(0));var restWrist=Rest(u+1)+(Rest(u+1)-Rest(u)).normalized*s.forearm;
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
    if(!contact&&!waving)wrist+=new Vector3(side*.024f,.024f+side*.009f,.056f+side*.017f)*idle;
    if(!contact&&!waving&&!bike&&!player.Car){
     float free=upright*(1-airborne)*(1-waterBlend);
     float swing=side*Mathf.Sin(a-.38f)*travel*moveDirection.z;
     shoulder+=torso*new Vector3(0,.004f*rest.z*idle+.006f*swing*side,.012f*swing*side)*free;
     wrist+=new Vector3(.0014f*turn.y,0,side*.003f*turn.y);
    }
    if(!contact&&!waving&&sprint>0){
     // Contralateral arm arc. Keep a soft elbow on the return stroke.
     float arc=-Mathf.Cos(a+.28f)*moveDirection.z;
     arc+=.075f*Mathf.Sin(2*a-.37f)*moveDirection.z;
     float reachBack=Mathf.Max(0,-arc),forwardDrive=Mathf.Max(0,arc);
     shoulder+=new Vector3(0,.009f*forwardDrive,.022f*arc)*sprint;
     var pump=shoulder+new Vector3(side*(.055f-.067f*forwardDrive+.027f*reachBack),
        -.188f+.120f*forwardDrive-.048f*reachBack+.014f*Mathf.Sin(2*a-.43f),
        .121f+.164f*arc-.052f*reachBack+.019f*Mathf.Sin(a-.59f));
     wrist=Vector3.Lerp(wrist,pump,sprint);
    }
    if(!contact&&!waving&&airborne>0)
     wrist=Vector3.Lerp(wrist,shoulder+new Vector3(side*.28f,-.11f,.17f),airborne)+Vector3.up*leap.z;
    if(waving)wrist=shoulder+new Vector3(.08f,.28f,.12f);
    bool handlebar=bike&&!(player.CycleWeapon&&(left||player.CycleService));
    if(handlebar)wrist=CyclePoint(cycleArm.Wrist);else if(contact)wrist=root.InverseTransformPoint(hand.frame.position);
    float freeStroke=contact?0:waterBlend;
    wrist=Vector3.Lerp(wrist,shoulder+waterTurn*ValleyGait.Stroke(side,0,stroke,diveBlend),freeStroke);
    if(left)caseLeft=shoulder;else caseRight=shoulder;
    bool casePose=player.Equipment!=null&&player.Equipment.FlagSelected;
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
    if(player.Car&&!player.ScoutArmed){
     contact=false;
     wrist=Vector3.Lerp(shoulder+new Vector3(side*.07f,-.34f,.21f),root.InverseTransformPoint(player.Car.HandTarget(left?-1:1)),Mathf.SmoothStep(0,1,player.Car.RideStage(scoutSeat)*12));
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
    var requested=wrist;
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
    if(contact&&!bike&&player.CloseWeapon&&!left){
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
     else if(left){
      player.Equipment.PresentationRoot.position+=adjust;
      if(player.CycleService)player.hands.CurrentRight.frame.position+=adjust;
     }
    }
    var pole=Vector3.Lerp(new Vector3(side*.7f,-.30f,-.45f),new Vector3(side*.26f,-.58f,-.92f),!bike&&!contact?run*upright:0);
    if(!contact)pole=Vector3.Lerp(pole,new Vector3(side*.31f,-.59f,-.87f),effort);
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
      hand.FullBodyPose(root.TransformPoint(wrist),forward,palmUp,grasp,dt);
      hand.GroundPads(groundPoint,groundUp,plant*(1-liftHand));
     }
     if(player.Car&&!player.ScoutArmed){
      var palm=player.Car.PalmUp(scoutSeat,side);
      float grip=player.Car.GripBlend(scoutSeat,side);
      var towards=Vector3.Slerp(root.TransformDirection(f),player.Car.transform.forward,.42f);
      hand.FullBodyPose(root.TransformPoint(wrist),towards,palm,grip,dt);
     }
     if(waving)hand.ActingPose("wave",1,dt);
    }
    if(player.Car&&hand!=null)
     player.Car.CoverWrist(left,contact?hand.sleeveElbow:root.TransformPoint(elbow),hand.frame,!full&&hand.frame.gameObject.activeInHierarchy);
    string arm=left?"arm_left":"arm_right",sleeve=left?"sleeve_left":"sleeve_right";
    bool bodyArm=full||handlebar||!contact||(!bike&&casePose);
    freeUpper[left?0:1].gameObject.SetActive(bodyArm&&!full&&!bike&&!player.Car&&!player.Swimming&&FieldUniform.Role==FieldRole.Najin&&(player.Prone||prone>.15f));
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
    tail*=Matrix4x4.Rotate(Quaternion.Euler(wave.x*(i==11?31:7),0,wave.y*(i==11?20:7)));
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
   bool hideTorso=player.Car&&!full||lowView;
   if(cockpitHidden!=hideTorso){
    cockpitHidden=hideTorso;
    foreach(var bone in bones)if(bone){
     var uniform=bone.Find("Patrol uniform");
     if(uniform)uniform.gameObject.SetActive(!hideTorso);
    }
    parts["body"].gameObject.SetActive(!hideTorso);
    parts["shirt"].gameObject.SetActive(!hideTorso);
   }
   Headwear(full);
   if(FieldUniform.Role!=FieldRole.Najin){
    var rig=root.Find("Patrol arms");
    if(rig){
     bool crawling=!full&&player.Prone&&player.CrawlCamera>.001f;
     var uniformArms=rig.GetComponent<ValleyUniformArms>();
     uniformArms.ShowFrontCover(full||gear==null||!gear.Visible);
     uniformArms.Pose(bones,full||crawling,false,crawling,
      crawling&&player.hands.CurrentLeft.ContactActive,crawling&&player.hands.CurrentRight.ContactActive);
    }
   }
   bool plain=full&&FieldUniform.Role==FieldRole.Najin;
   Drape(dt,plain);
   for(int i=0;i<2;i++){
    var deltoidPart=deltoid[i];if(!deltoidPart)continue;
    bool show=full&&plain&&IndexFit.Clothes[1]!=0;
    // A short sleeve hides only the top of the arm. Keep both elbow surfaces
    // in the same lighting frame even when the deltoid patch is hidden.
    if(plain||shoulderLit[i])LightShoulder(i,i==0?3:5,plain);
    shoulderLit[i]=plain;
    if(deltoidPart.gameObject.activeSelf!=show)deltoidPart.gameObject.SetActive(show);
    if(originalShoulder[i])originalShoulder[i].enabled=!show;
    if(!show)continue;
    int u=i==0?3:5;
    var joint=bones[u].localPosition;
    var baseJoint=hip+torso*(Rest(u)-Rest(0));
    // A curved, continuous surface instead of overlapping the upper
    // arm with a separate ball. The final two guides follow the humerus.
    var axis=(bones[u+1].localPosition-joint).normalized;
    var inside=baseJoint+torso*new Vector3(i==0?.034f:-.034f,.006f,0);
    var start=Vector3.Lerp(inside,joint,.76f);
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
   parts["head"].gameObject.SetActive(plain);parts["ponytail"].gameObject.SetActive(plain);
   if(player.Car&&!player.ScoutArmed||full||player.HandsFreeInWater||!bike&&player.Equipment!=null&&player.Equipment.FlagSelected)player.hands.HideViewArms();
  }
  static readonly string[] MirrorParts={"head","ponytail","arm_left","arm_right","sleeve_left","sleeve_right"};
  internal int ShowMirrorParts()
  {
   int changed=0;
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
   if((changed&1)!=0)Headwear(false);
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
  internal bool ReviewSlide,ReviewOverhead,ReviewGrip,ReviewLetters,ReviewReverse,ReviewProfile;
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
    var offset=transform.right*1.77f+Vector3.up*.192f+transform.forward*.59f;
    if(ReviewOverhead)offset=-transform.right*1.17f+Vector3.up*1.24f+transform.forward*.73f;
    if(ReviewGrip&&player.hands.CurrentRight!=null){
     center=player.hands.CurrentRight.PalmContact+transform.forward*.055f;
     if(player.Equipment.SupportHand.HasValue&&player.hands.CurrentLeft!=null)
      center=Vector3.Lerp(center,player.hands.CurrentLeft.PalmContact,.45f);
     offset=transform.right*(ReviewOverhead?-.46f:.46f)+Vector3.up*.075f+transform.forward*.19f;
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
    }
    if(ReviewLetters&&player.Equipment.Selected==5&&!ReviewReverse)
     offset-=player.Equipment.WeaponRoot.forward*.122f;
    if(ReviewClubSide>0&&player.CloseWeapon){
     var item=player.melee.root;
     center=item.position+item.forward*.111f;
     offset=(ReviewClubSide==1?item.right:item.up)*.33f;
     view.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset,item.forward));
    }else view.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset));
   }
   else if(player.ScoutArmed)player.Car.ScoutView(true);
   else if(player.Bicycle)player.BicycleOrbit(view,focus);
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
   // Contact arms omit the torso, which normally supplies the upper arm.
   UpperSkin(skin,side,arm.bones,arm.owned);
   ValleyNajinAssets.Part(side<0?"sleeve_left":"sleeve_right",arm.transform,arm.bones,arm.owned);IndexFit.Dress(arm.transform,arm.bones,true);arm.gameObject.SetActive(false);return arm;
  }
  internal void Pose(Vector3 shoulder,Vector3 elbow,Vector3 wrist,Quaternion handRotation,bool active,float dt){
   // All weighted bones, including hips and neck, must follow the contact shoulder.
   Vector3 Rest(int i)=>ValleyNajinAssets.Point(ValleyNajinAssets.Data.rig[i].at);
   transform.SetPositionAndRotation(shoulder-Rest(u),Quaternion.identity);transform.localScale=Vector3.one;
   var restWrist=Rest(u==3?23:24)*2-Rest(l);
   bones[u].SetPositionAndRotation(shoulder,Quaternion.FromToRotation(Rest(l)-Rest(u),elbow-shoulder));
   bones[l].SetPositionAndRotation(elbow,Quaternion.FromToRotation(restWrist-Rest(l),wrist-elbow));
   var axis=(wrist-elbow).normalized;
   var forearmUp=Vector3.ProjectOnPlane(bones[l].forward,axis);
   var handUp=Vector3.ProjectOnPlane(handRotation*Vector3.up,axis);
   if(handUp.sqrMagnitude>.0025f&&forearmUp.sqrMagnitude>.0025f){
    float wanted=Mathf.Clamp(Vector3.SignedAngle(forearmUp,handUp,axis),-52,52);
    twistAngle=gameObject.activeSelf?Mathf.MoveTowards(twistAngle,wanted,dt*300):wanted;
   }
   bones[u==3?23:24].SetPositionAndRotation((elbow+wrist)*.5f+axis*.003f,
    Quaternion.AngleAxis(twistAngle*.40f,axis)*bones[l].rotation);
   bones[u==3?27:28].SetPositionAndRotation(elbow,Quaternion.Slerp(bones[u].rotation,bones[l].rotation,.5f));
   bones[1].SetPositionAndRotation(shoulder-(Rest(u)-Rest(1)),Quaternion.identity);
   gameObject.SetActive(active);
  }
  void OnDestroy(){foreach(var m in owned)if(m)Destroy(m);}
 }
}
