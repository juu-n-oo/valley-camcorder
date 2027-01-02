using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        // Diagnostic only. Test the actual oriented renderer box, not its
        // expanded world AABB. This bounds risk but cannot see through holes.
        internal bool InspectOptic(Camera eye,out float clearance,out bool centre){
            clearance=-1;centre=false;
            var lens=scannedScope?scannedScope:scopeBody;
            if(!lens||!lens.enabled||!lens.gameObject.activeInHierarchy)return false;
            var ray=eye.ViewportPointToRay(new Vector3(.5f,.5f,0));
            var local=lens.transform;
            var origin=local.InverseTransformPoint(ray.origin);
            var axis=local.InverseTransformVector(ray.direction);
            var box=lens.localBounds;
            clearance=Vector3.Distance(local.TransformPoint(box.ClosestPoint(origin)),ray.origin);
            centre=box.Contains(origin)||box.IntersectRay(new Ray(origin,axis));
            return true;
        }
        internal void ReviewFill(int count){
            ammo=Mathf.Clamp(count,0,Capacity);
            if(M30){Live=(1<<ammo)-1;fired=7^Live;}
        }
    }

    public sealed partial class ValleyEquipment
    {
        // A bench runs many player steps between two actual rendered
        // frames. Clean only the spent shots of the previous case, after
        // capturing its firing frame. Keep the prepared pool untouched.
        internal bool ReviewDirectRound(int id){
            foreach(var item in launched)
                if(item&&item.TryGetComponent<ValleyToyCar>(out var shot)&&shot.SourceWeapon==id&&shot.DirectPellet)
                    return true;
            return false;
        }
        internal void ReviewClearShots(){
            foreach(var item in launched)if(item){item.SetActive(false);Object.Destroy(item);}
            launched.Clear();
        }
        // Read the transforms at the displayed frame. The rotating launcher
        // may already point Muzzle at its next hole, so inspect the fired rim.
        internal Ray ReviewRenderedExit {
            get{
                if(eagleSelected)return new Ray(eagle.LastLip,eagle.BoreForward);
                var lip=CarryEnd;
                var start=Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.railStart));
                return new Ray(lip,lip-start);
            }
        }
        internal Vector3 CycleFocus=>trackFocus;
        internal Vector3 ReviewRailAxis=>eagleSelected?eagle.root.forward:
            Current.root.TransformVector(ValleyGearAssets.Point(Current.model.muzzle)-
                ValleyGearAssets.Point(Current.model.railStart)).normalized;
        internal float BenchPhase{
            get{
                if(eagleSelected)return eagle.reload;
                if(action==null)return 0;
                if(selected!=Rifle)return actionTime/Mathf.Max(.01f,action.duration);
                float until=MarkTime("load")-actionTime;
                if(float.IsInfinity(until))return 0;
                return until<=.12f?.7f:.15f;
            }
        }
        internal void BenchSelect(int id){
            StowImmediately();
            handId=0;observing=false;lookAt=strokeMix=returnPhase=0;
            pending=-1;flagSelected=false;
            ReviewInsertionRetry=false;
            if(ValleyMelee.IsWeapon(id))return;
            Select(id);
            if(pending>=0&&id<=3){
                Current.root.gameObject.SetActive(false);
                selected=pending;pending=-1;draw=0;
            }
            if(eagleSelected)eagle.Reset();
            if(flagSelected)flagCase.ResetAmmunition();
            if(!flagSelected&&!eagleSelected){
                Current.loaded=new Cartridge(Current.model.capacity,false);
                Current.spares.Clear();Current.reserve=18;
                if(selected!=Rifle)Current.spares.Add(new Cartridge(Current.model.capacity,true));
            }
        }
        internal void BenchFill(int value){
            if(eagleSelected)eagle.ReviewFill(value);
            else if(flagSelected)flagCase.ReviewLoad(value!=0);
            else Current.loaded=new Cartridge(Mathf.Clamp(value,0,Capacity),false);
        }
        // Lab replay and single-step must start at the same breathing phase
        // and the same carry state regardless of earlier previews.
        internal void FirstLiftAgain(int slot)=>pickedUp&=~(1UL<<slot);
        internal void SetLabStart(int slot,bool first){
            clock=noticeUntil=rattleTime=0;
            motion=default;
            groundedLast=groundValid=false;
            sway=toGround=0;
            ulong bit=1UL<<slot;
            if(first)pickedUp&=~bit;else pickedUp|=bit;
        }
    }
    public sealed partial class ValleyPlayer
    {
        internal void ResetVitalsSample(Vector3 spot){
            if(BicycleFall){
                BicycleFall.gameObject.SetActive(false);
                Destroy(BicycleFall.gameObject);
                BicycleFall=null;
            }
            body.enabled=true;
            RespawnAt(spot,0,0);
        }
        internal void BenchBegin(int id){
            ReviewEndurance();
            gadgets[1]=id;bareHands=bagSelected=false;melee?.Hide();
            SetDrawn(false,false);
            Equipment.BenchSelect(id);
        }
    }

    public sealed partial class ValleyTape
    {
        internal static readonly int[] BenchIds={1,2,3,5,6,7,8,9,10,11,12,13,14,15,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,ValleyEagle.FN2000,ValleyEagle.SCAR,ValleyEagle.MP7,ValleyEagle.TEC9,ValleyEagle.G11,ValleyEagle.FFAR,ValleyEagle.Model700};
        IEnumerator ReviewStrikePose(string folder,bool save){
            var visual=player.GetComponent<ValleyNajin>();
            var camera=player.view;
            var frame=new WaitForEndOfFrame();
            const float dt=1f/60;
            int failures=0,count=0;
            foreach(var role in new[]{FieldRole.Bear,FieldRole.Rabbit,FieldRole.Najin}){
                FieldUniform.Wear(role,player);
                foreach(int id in new[]{6,33,34}){
                    player.BenchBegin(id);
                    player.Step(dt,new ValleyPlayer.Controls{slot=id});
                    for(int i=0;i<96;i++)player.Step(dt,default);
                    yield return null;
                    bool shown=false;
                    float best=-1;
                    for(int i=0;i<40;i++){
                        player.Step(dt,new ValleyPlayer.Controls{melee=i==0});
                        if(i!=8&&i!=14&&i!=18&&i!=25&&i!=39)continue;
                        yield return frame;
                        var ankle=camera.WorldToViewportPoint(visual.Joints[20].position);
                        var toe=camera.WorldToViewportPoint(visual.Joints[22].position);
                        bool inside=toe.z>camera.nearClipPlane&&toe.y>.015f&&toe.y<.96f&&toe.x>.03f&&toe.x<.97f;
                        if(inside&&player.StrikeWeight>.72f){shown=true;best=Mathf.Max(best,toe.y);}
                        if(id==6&&inside){
                            Vector3 palm=camera.WorldToViewportPoint(player.Equipment.MainHand.Point);
                            Vector3 muzzle=camera.WorldToViewportPoint(player.Equipment.CarryEnd);
                            // Actual finger links versus the foot axis. The
                            // skeleton alone gives clearance, not a mesh test.
                            Vector3 heel=visual.Joints[20].position;
                            var foot=visual.Joints[22].position-heel;
                            float closest=float.PositiveInfinity,projected=1;
                            int side=-1;
                            for(int hand=0;hand<2;hand++){
                                var chain=hand==0?player.hands.CurrentRight:player.hands.CurrentLeft;
                                if(chain==null||!chain.frame||!chain.frame.gameObject.activeInHierarchy)continue;
                                for(int finger=0;finger<5;finger++)for(int j=0;j<4;j++){
                                    var p=j==3?chain.DigitPad(finger):chain.ReviewBone(finger,j);
                                    var s=p-heel;
                                    var axis=foot*Mathf.Clamp01(Vector3.Dot(s,foot)/Mathf.Max(1e-8f,foot.sqrMagnitude));
                                    var distance=(s-axis).magnitude;
                                    if(distance<closest){closest=distance;side=hand;}
                                    var v=camera.WorldToViewportPoint(p);
                                    if(v.z>camera.nearClipPlane&&v.y>0&&v.y<toe.y+.20f)
                                        projected=Mathf.Min(projected,v.x-toe.x);
                                }
                            }
                            Debug.Log($"STRIKE-HAND role={role} id={id} step={i} hand={side} footAxisMm={closest*1000:F2} toeToDigitX={projected:F4}");
                            Debug.Log($"STRIKE-CLEAR role={role} id={id} step={i} palm={palm:F3} muzzle={muzzle:F3} clearance={Mathf.Min(palm.x,muzzle.x)-toe.x:F3}");
                        }
                        Debug.Log($"STRIKE role={role} id={id} step={i} extension={player.StrikeWeight:F3} toe={toe:F3} ankle={ankle:F3} inView={inside}");
                        if(save)SaveIndexFrame(folder,$"Strike-{role}-{id}-{i:D2}",null);
                    }
                    bool ready=id==6?player.Equipment.Visible:player.CloseWeapon&&player.melee.id==id;
                    bool ok=shown&&ready&&player.StrikeWeight==0;
                    Debug.Log($"STRIKE CHECK role={role} id={id} ok={ok} height={best:F3} ready={ready}");
                    count++;if(!ok)failures++;
                }
            }
            Debug.Log($"STRIKE END count={count} fails={failures}");
            Application.Quit(failures==0?0:1);
        }
        // --arms-review --weapon-bench --weapon-case. Sample after LateUpdate:
        // the hands can have an active forearm during Step and lose it when
        // the full-body rig sets the final camera visibility mask.
        static bool CaseAperture(Camera camera,ValleyFlagCase tube,ValleyHands.Chain arm,int dress,int step){
            var root=tube.Root;
            var local=root.worldToLocalMatrix;
            // The sight post in flag_fittings.py is in imported asset coordinates.
            Vector3 At(float depth)=>camera.WorldToViewportPoint(root.TransformPoint(-.105f/.79f,.162f/.79f,depth));
            var rear=At(-.145f);var front=At(.385f);
            float Centre(Vector3 v)=>new Vector2((v.x-.5f)*camera.aspect,v.y-.5f).magnitude;
            int vertices=0,obstructed=0,through=0;
            float band=1,peak=0;
            Vector3 deepest=Vector3.zero;
            var mesh=new Mesh();
            try{
                foreach(var skin in arm.model.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    if(!skin.enabled||!skin.sharedMesh)continue;
                    skin.BakeMesh(mesh,true);
                    var matrix=skin.transform.localToWorldMatrix;
                    foreach(var vertex in mesh.vertices){
                        var world=matrix.MultiplyPoint3x4(vertex);
                        vertices++;
                        var screen=camera.WorldToViewportPoint(world);
                        if(screen.z>=camera.nearClipPlane&&Mathf.Abs(screen.x-.5f)*camera.aspect<.078f&&screen.y<.53f){
                            band=Mathf.Min(band,.5f-screen.y);
                            if(screen.y>.415f)obstructed++;
                        }
                        var p=local.MultiplyPoint3x4(world);
                        var q=new Vector3(.006f-Mathf.Abs(p.x+.105f/.79f),.051f-Mathf.Abs(p.y-.123f),.0205f-Mathf.Abs(p.z+.145f));
                        float depth=Mathf.Min(q.x,Mathf.Min(q.y,q.z));
                        if(depth>0){through++;if(depth>peak){peak=depth;deepest=p;}}
                    }
                }
            }finally{Object.Destroy(mesh);}
            float drift=Mathf.Max(Centre(rear),Centre(front));
            Debug.Log($"CASE-SKIN profile={dress} step={step} vertices={vertices} handMask={obstructed} clearH={band:F4} post={through} mm={790*peak:F3} drift={drift:F5} rear={rear:F4} front={front:F4} deepest={deepest:F5}");
            return vertices>0&&obstructed==0&&through==0&&drift<.005f&&rear.z>camera.nearClipPlane;
        }
        // An eye camera misses the forearms tucked below its lower edge.
        // Look down from behind their midpoint, not through the wall.
        // Paired diagnostic from the same pose. No input, physics or clip
        // advance between exposures. Keep wall geometry visible in both.
        void CompareFront(string folder,string key,bool clearOwner,ValleyEagle gun=null){
            var source=player.view;
            var watch=new GameObject("Presentation A-B").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(source.pixelWidth,source.pixelHeight,24);
            var restored=new System.Collections.Generic.List<MeshRenderer>();
            var hidden=new System.Collections.Generic.List<Renderer>();
            try{
                watch.CopyFrom(source);
                watch.enabled=false;
                watch.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
                watch.targetTexture=target;
                watch.rect=new Rect(0,0,1,1);watch.aspect=source.aspect;
                watch.projectionMatrix=source.projectionMatrix;
                watch.Render();SaveIndexFrame(folder,key+"-Base",target);
                if(clearOwner){
                    void Hide(Transform tree){
                        if(!tree)return;
                        foreach(var r in tree.GetComponentsInChildren<Renderer>()){
                            if(!r.enabled||r.forceRenderingOff)continue;
                            hidden.Add(r);r.forceRenderingOff=true;
                        }
                    }
                    Hide(player.transform);Hide(player.Equipment.WeaponRoot);
                    Hide(player.hands.CurrentLeft.frame);Hide(player.hands.CurrentRight.frame);
                }else gun.RevealReflection(restored);
                watch.Render();SaveIndexFrame(folder,key+(clearOwner?"-World":"-Extended"),target);
                Debug.Log($"FRONT-AB key={key} restored={restored.Count} hidden={hidden.Count} eye={source.transform.position:F4}");
            }finally{
                foreach(var r in hidden)if(r)r.forceRenderingOff=false;
                foreach(var r in restored)if(r)r.enabled=false;
                watch.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(watch.gameObject);
            }
        }

        void InspectFoldArms(string folder,int slot,int mode,int step){
            var left=player.hands.CurrentLeft;var right=player.hands.CurrentRight;
            var center=(left.sleeveElbow+right.sleeveElbow+left.frame.position+right.frame.position)*.25f;
            var watch=new GameObject("Tucked arm review").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(800,600,24);
            try{
                watch.CopyFrom(player.view);
                watch.enabled=false;watch.useOcclusionCulling=false;
                watch.rect=new Rect(0,0,1,1);watch.aspect=4f/3;
                watch.fieldOfView=57;watch.nearClipPlane=.006f;watch.targetTexture=target;
                var offset=player.transform.rotation*new Vector3(-.105f,.47f,-.34f);
                watch.transform.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset,Vector3.up));
                watch.Render();
                SaveIndexFrame(folder,$"CoverArm-{slot:D2}-{mode}-{step}",target);
                Debug.Log($"COVER-ARM id={slot} mode={mode} step={step} wrist={left.frame.position:F4} elbow={left.sleeveElbow:F4} L={left.ReviewWristBend:F2} R={right.ReviewWristBend:F2} capsuleMm={left.ReviewReceiverMm:F2}/{right.ReviewReceiverMm:F2}");
            }finally{
                watch.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(watch.gameObject);
            }
        }
        // --arm-section. Snapshot only the six service poses requested by
        // the offline grip test. No readable FBX or runtime mesh copy needed.
        static void SaveArmSection(string folder,ValleyHands.Chain arm,Transform receiver,int index,float phase){
            var skin=arm.najinArm?arm.najinArm.GetComponentInChildren<SkinnedMeshRenderer>():null;
            if(!skin||!skin.enabled||skin.forceRenderingOff){
                Debug.LogError($"SERVICE-SKIN missing forearm at {phase:F4}");return;
            }
            var baked=new Mesh();
            try{
                skin.BakeMesh(baked,true);
                var map=receiver.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                var points=baked.vertices;
                var faces=baked.triangles;
                var path=System.IO.Path.Combine(folder,$"Forearm-12-{index}.bin");
                using(var writer=new System.IO.BinaryWriter(System.IO.File.Create(path))){
                    writer.Write(phase);writer.Write(points.Length);writer.Write(faces.Length);
                    foreach(var v in points){
                        var p=map.MultiplyPoint3x4(v)*1000;
                        writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);
                    }
                    foreach(int i in faces)writer.Write(i);
                }
                Debug.Log($"SERVICE-SKIN phase={phase:F4} id=12 section={index} mesh={skin.sharedMesh.name} vertices={points.Length} indices={faces.Length}");
            }finally{Object.Destroy(baked);}
        }
        bool caseWidePreview;
        // Both suites use the real recording camera. Pair its viewport
        // (owned by Tape.LateUpdate) with its projection for this run only.
        IEnumerator ReviewViewport(bool wide,string suite,IEnumerator run){
            var eye=player.view;
            var previous=caseWidePreview;
            var rect=eye.rect;
            float aspect=eye.aspect;
            float wanted=wide?16f/9f:4f/3f;
            try{
                caseWidePreview=wide;
                eye.aspect=wanted;
                yield return new WaitForEndOfFrame();
                int w=eye.pixelWidth,h=eye.pixelHeight;
                float available=Mathf.Min(Screen.height,Screen.width/wanted);
                bool valid=h>0&&w>0&&Mathf.Abs(eye.aspect-wanted)<.006f&&
                    Mathf.Abs(w-available*wanted)<=2&&Mathf.Abs(h-available)<=2;
                Debug.Log($"BORE-VIEW suite={suite} wide={wide} screen={Screen.width}x{Screen.height} view={w}x{h} aspect={eye.aspect:F5} pass={valid}");
                if(!valid){Application.Quit(1);yield break;}
                while(true){
                    object next;
                    try{
                        if(!run.MoveNext())break;
                        next=run.Current;
                    }catch(System.Exception error){
                        Debug.LogException(error);
                        Application.Quit(1);
                        break;
                    }
                    yield return next;
                }
            }finally{
                caseWidePreview=previous;
                if(eye){
                    eye.rect=rect;
                    eye.ResetAspect();
                    if(!Mathf.Approximately(eye.aspect,aspect))eye.aspect=aspect;
                }
                (run as System.IDisposable)?.Dispose();
            }
        }

        // A wrist guide can remain aligned even if the skinned meshes part.
        // At each sampled pose, intersect short lines parallel to the palm
        // axis with both posed surfaces, at the centre and around a 14 mm ring.
        sealed class WristSection : System.IDisposable
        {
            // Match ValleyMarbleReview. The left hand has negative scale.
            // Apply it once via the joint hierarchy. Also compare a compensated
            // renderer bake to the weighted positions on the same wrist band.
            sealed class Bind
            {
                readonly Vector3[] points;
                readonly BoneWeight[] weights;
                readonly Matrix4x4[] rest,pose;
                readonly Transform[] joints;
                internal Bind(SkinnedMeshRenderer skin){
                    var surface=skin.sharedMesh;
                    points=surface.vertices;weights=surface.boneWeights;
                    rest=surface.bindposes;pose=new Matrix4x4[rest.Length];
                    joints=skin.bones;
                }
                internal void Update(Matrix4x4 wrist){
                    for(int i=0;i<pose.Length;i++)pose[i]=wrist*joints[i].localToWorldMatrix*rest[i];
                }
                internal Vector3 At(int i){
                    var v=points[i];var w=weights[i];
                    return pose[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0+
                           pose[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1+
                           pose[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2+
                           pose[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                }
            }
            readonly System.Collections.Generic.Dictionary<SkinnedMeshRenderer,Bind> binds=new();
            const int Samples=13;
            readonly Mesh mesh=new Mesh();
            readonly System.Collections.Generic.List<Vector3> vertices=new();
            readonly System.Collections.Generic.List<int> triangles=new();
            readonly Vector2[] cuts=new Vector2[Samples];
            readonly float[] arm=new float[Samples],palm=new float[Samples];
            public WristSection(){
                for(int i=1;i<Samples;i++){
                    float t=(i-1)*(Mathf.PI*2/(Samples-1));
                    cuts[i]=new Vector2(Mathf.Cos(t),Mathf.Sin(t))*.014f;
                }
            }
            public void Dispose()=>Object.Destroy(mesh);
            static SkinnedMeshRenderer Forearm(ValleyHands.Chain chain){
                foreach(var part in chain.najinArm.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    var bones=part.bones;
                    if(bones.Length>0&&bones[^1]&&bones[^1].name=="Carpal transition")return part;
                }
                return null;
            }
            void Slice(SkinnedMeshRenderer skin,Matrix4x4 wrist,bool sleeve,float[] result,out float bakeMm){
                bakeMm=-1;
                for(int i=0;i<Samples;i++)result[i]=sleeve?float.NegativeInfinity:float.PositiveInfinity;
                if(!skin||!skin.enabled||skin.forceRenderingOff||!skin.sharedMesh)return;
                if(!binds.TryGetValue(skin,out var bind))binds[skin]=bind=new Bind(skin);
                bind.Update(wrist);
                skin.BakeMesh(mesh,true);
                var pose=wrist*skin.transform.localToWorldMatrix;
                mesh.GetVertices(vertices);
                float error=0;
                for(int i=0;i<vertices.Count;i++){
                    var p=bind.At(i);
                    if(Mathf.Abs(p.z)<.036f&&p.x*p.x+p.y*p.y<.024f*.024f)
                        error=Mathf.Max(error,(pose.MultiplyPoint3x4(vertices[i])-p).sqrMagnitude);
                    vertices[i]=p;
                }
                bakeMm=1000*Mathf.Sqrt(error);
                mesh.GetTriangles(triangles,0);
                for(int t=0;t<triangles.Count;t+=3){
                    var a=vertices[triangles[t]];
                    var b=vertices[triangles[t+1]];
                    var c=vertices[triangles[t+2]];
                    if(a.z>.036f&&b.z>.036f&&c.z>.036f||a.z<-.036f&&b.z<-.036f&&c.z<-.036f)continue;
                    b-=a;c-=a;
                    float determinant=b.x*c.y-b.y*c.x;
                    if(Mathf.Abs(determinant)<1e-13f)continue;
                    for(int k=0;k<Samples;k++){
                        float x=cuts[k].x-a.x,y=cuts[k].y-a.y;
                        float u=(x*c.y-y*c.x)/determinant;
                        if(u<-.00001f||u>1.00001f)continue;
                        float v=(b.x*y-b.y*x)/determinant;
                        if(v<-.00001f||u+v>1.00001f)continue;
                        float z=a.z+u*b.z+v*c.z;
                        if(Mathf.Abs(z)>.036f)continue;
                        result[k]=sleeve?Mathf.Max(result[k],z):Mathf.Min(result[k],z);
                    }
                }
            }
            internal bool Connected(ValleyHands.Chain chain,int dress,int step,bool left){
                var frame=chain.frame;
                var wrist=Matrix4x4.TRS(frame.position,frame.rotation,Vector3.one).inverse;
                Slice(Forearm(chain),wrist,true,arm,out float sleeveBake);
                Slice(chain.model.GetComponentInChildren<SkinnedMeshRenderer>(),wrist,false,palm,out float handBake);
                int hits=0;
                float smallest=float.PositiveInfinity;
                for(int k=0;k<Samples;k++){
                    float overlap=arm[k]-palm[k];
                    if(float.IsInfinity(overlap)||float.IsNaN(overlap))continue;
                    hits++;
                    smallest=Mathf.Min(smallest,overlap);
                }
                bool connected=hits==Samples&&smallest>=0;
                Debug.Log($"CASE-SEAM profile={dress} step={step} left={left} samples={hits} centreMm={1000*(arm[0]-palm[0]):F3} minimumMm={smallest*1000:F3} sleeveBakeMm={sleeveBake:F3} handBakeMm={handBake:F3} pass={connected}");
                return connected;
            }
        }

        // The park has trees beside the review marker. Keep the ordinary
        // impact and interruption rules, but face a clearing when measuring
        // a complete reload. Use the nearest clear direction at the same spot.
        float CaseReviewHeading(float initial){
            var eye=player.view.transform.position;
            var origin=player.transform.position;
            origin.y+=Mathf.Clamp(eye.y-origin.y,1.15f,1.62f);
            var hits=new RaycastHit[24];
            float best=initial,span=-1;
            for(int i=0;i<48;i++){
                float yaw=initial+((i+1)/2)*(i%2==0?-7.5f:7.5f);
                float clear=12;
                for(int k=0;k<2;k++){
                    var ray=Quaternion.Euler(k*5, yaw,0)*Vector3.forward;
                    int count=Physics.SphereCastNonAlloc(origin,.32f,ray,hits,clear,
                        player.interactionMask,QueryTriggerInteraction.Ignore);
                    for(int j=0;j<count;j++)
                        if(!hits[j].collider.transform.IsChildOf(player.transform))
                            clear=Mathf.Min(clear,hits[j].distance);
                    if(clear<=span)break;
                }
                if(clear>span){span=clear;best=yaw;}
                if(span>=12)break;
            }
            Debug.Log($"CASE-SITE yaw={best:F1} clearM={span:F2}");
            return best;
        }
        IEnumerator ReviewCaseArms(string folder,bool save,int profile,bool flanks){
            var gear=player.Equipment;
            var tube=gear.ReviewFlagCase;
            var camera=player.view;
            var eof=new WaitForEndOfFrame();
            var start=player.transform.position;
            float yaw=CaseReviewHeading(player.transform.eulerAngles.y);
            const float dt=1f/30;
            int failures=0,cases=0;
            int previous=player.gadgets[0];
            foreach(int dress in profile>=0?new[]{profile}:new[]{0,1,3,6}){
                if(dress>8){failures++;break;}
                FieldUniform.ReviewDress(dress,player);
                // Redressing can replace skin or bone bindings on the renderer.
                using var seam=new WristSection();
                player.Warp(start,yaw);
                player.gadgets[0]=6;
                player.BenchBegin(5);
                int initial=tube.Shots,mask=0,lost=0,pairs=0,images=0;
                float maxGap=0,maxBend=0;
                bool inspected=false,low=false,raised=false,prone=false,clear=false;
                int joins=0,gaps=0,firstDrop=-1;
                float blast=0;
                float maxL=0,maxR=0;
                int stepL=0,stepR=0;
                bool Arm(ValleyHands.Chain chain,out float gap){
                    gap=-1;
                    return chain!=null&&chain.frame&&chain.frame.gameObject.activeInHierarchy&&
                        chain.ContactActive&&chain.najinArm&&chain.najinArm.CheckViewWrist(chain.frame.position,out gap)&&gap<1;
                }
                for(int n=0;n<=526;n++){
                    player.ReviewEndurance();
                    player.Step(dt,new ValleyPlayer.Controls{
                        slot=n==0?5:n==485?6:0,examine=n==65,aim=n==222,trigger=n==250,reload=n==275,
                        crouch=n>=395&&n<422,z=n==428||n==457,
                        move=n>=433&&n<450?new Vector2(.15f,.37f):default
                    });
                    bool frame=n is 8 or 15 or 26 or 40 or 59 or 109 or 164 or 240 or 254 or 284 or 312 or 333 or 367 or 410 or 447 or 477 or 496 or 507;
                    if(player.Incapacitated&&firstDrop<0)firstDrop=n;
                    blast=Mathf.Max(blast,player.BlastExposure);
                    if(!frame&&n%4!=0)continue;
                    yield return null;
                    yield return eof;
                    if(!gear.FlagSelected||!tube.Visible)continue;
                    var l=player.hands.CurrentLeft;var r=player.hands.CurrentRight;
                    bool left=Arm(l,out float lg),right=Arm(r,out float rg);
                    mask|=1<<(int)tube.State;
                    inspected|=gear.Observing;
                    low|=n>=406&&n<422&&ValleyNajin.Crouched(player.GetComponent<CharacterController>());
                    prone|=n>=434&&player.Prone;
                    raised|=n>470&&!player.Prone;
                    pairs++;
                    if(!left||!right)lost++;
                    maxGap=Mathf.Max(maxGap,Mathf.Max(lg,rg));
                    maxBend=Mathf.Max(maxBend,Mathf.Max(l.ReviewWristBend,r.ReviewWristBend));
                    if(gear.Observing||tube.State==ValleyFlagCase.Stage.Reload){
                        float lmm=l.PalmError.magnitude*1000,rmm=r.PalmError.magnitude*1000;
                        if(lmm>maxL){maxL=lmm;stepL=n;}
                        if(rmm>maxR){maxR=rmm;stepR=n;}
                    }
                    if(frame||((!left||!right)&&lost<=2)){
                        if(n is 59 or 109 or 164 or 240 or 254 or 447){
                            bool free=CaseAperture(camera,tube,l,dress,n);
                            if(n==240)clear=free;
                        }
                        if(left){joins++;if(!seam.Connected(l,dress,n,true))gaps++;}
                        if(right){joins++;if(!seam.Connected(r,dress,n,false))gaps++;}
                        var lp=camera.WorldToViewportPoint(l.frame.position);
                        var rp=camera.WorldToViewportPoint(r.frame.position);
                        Debug.Log($"CASE-PAIR profile={dress} step={n} stage={tube.State} L={left} R={right} mm={lg:F3}/{rg:F3} bend={l.ReviewWristBend:F1}/{r.ReviewWristBend:F1} palmMm={l.PalmError.magnitude*1000:F2}/{r.PalmError.magnitude*1000:F2} uvL={lp:F3} uvR={rp:F3}");
                        if(tube.Left.IndexPad is Vector3 pad){
                            var target=camera.WorldToViewportPoint(pad);
                            float err=1000*Vector3.Distance(l.DigitPad(0),pad);
                            var points=tube.GripPads();
                            float max=0;int digit=-1;
                            for(int j=0;j<5;j++){
                                float miss=1000*Vector3.Distance(r.DigitPad(j),points[j]);
                                if(miss>max){max=miss;digit=j;}
                            }
                            Vector3 Tip(int f)=>camera.WorldToViewportPoint(l.DigitPad(f));
                            Debug.Log($"CASE-PADS profile={dress} step={n} target={target:F4} gapMm={err:F3} solverMm={player.hands.FlagButtonGap*1000:F3} mainMm={max:F3} digit={digit} i={Tip(0):F4} m={Tip(1):F4} r={Tip(2):F4} p={Tip(3):F4} t={Tip(4):F4}");
                        }
                        if(tube.Left.IndexPad.HasValue&&tube.FeedPads() is Vector3[] mould){
                            float Error(int j)=>1000*Vector3.Distance(l.DigitPad(j),mould[j]);
                            Debug.Log($"CASE-BRACE profile={dress} step={n} thumb={Error(4):F2} middle={Error(1):F2} ring={Error(2):F2} little={Error(3):F2} crowdMm={1000*l.JointOverlap():F3} littlePos={tube.Root.InverseTransformPoint(l.DigitPad(3)):F5} littleMCP={tube.Root.InverseTransformPoint(l.ReviewBone(3,0)):F5} palm={tube.Root.InverseTransformPoint(l.PalmContact):F5}");
                        }
                        if(save){
                            string key=$"Case-{dress}-{n:D3}-{tube.State}";
                            SaveIndexFrame(folder,key,null);images++;
                            if(flanks&&dress==(profile<0?0:profile)&&(n is 109 or 240 or 333))
                                CaptureMechanism(folder,key,tube.Root,5,3);
                        }
                    }
                }
                Debug.Log($"CASE-REACH profile={dress} clear={clear} maxLmm={maxL:F3} atL={stepL} maxRmm={maxR:F3} atR={stepR}");
                bool aspectMatch=Mathf.Abs(camera.aspect-(caseWidePreview?16f/9f:4f/3f))<.006f;
                bool connected=joins>=30&&gaps==0;
                Debug.Log($"CASE-JOINS profile={dress} checked={joins} gaps={gaps} pass={connected}");
                Debug.Log($"CASE-IMPACT profile={dress} downAt={firstDrop} blast={blast:F3}");
                bool ok=aspectMatch&&clear&&connected&&firstDrop<0&&lost==0&&pairs>=100&&mask==126&&inspected&&low&&prone&&raised&&tube.Holstered&&tube.Shots==initial+1&&tube.Ammo==1;
                Debug.Log($"CASE-ARMS profile={dress} pairs={pairs} lost={lost} maxGapMm={maxGap:F3} maxBend={maxBend:F1} stages={mask} inspect={inspected} low={low} prone={prone} raised={raised} stowed={tube.Holstered} shots={tube.Shots-initial} ammo={tube.Ammo} images={images} aspect={camera.aspect:F3} ok={ok}");
                if(!ok)failures++;
                cases++;
                tube.ClearProjectiles();
            }
            player.gadgets[0]=previous;
            Debug.Log($"CASE-ARMS END cases={cases} failures={failures}");
            Application.Quit(failures==0?0:1);
        }
        // A separate test keeps the nine firing/reticle cases comparable.
        bool ReviewWandPath(){
            // Sweep through actual bike colliders. A clear coasting path
            // must exclude the rider yet still stop on the road below it.
            var bike=player.Bicycle;
            int tested=0,blocked=0,errors=0;
            const float radius=.028f;
            Physics.SyncTransforms();
            foreach(var part in bike.GetComponentsInChildren<Collider>()){
                if(!part.enabled||part.isTrigger)continue;
                var start=part.bounds.center+Vector3.up*(part.bounds.extents.y+.22f);
                float first=float.PositiveInfinity,road=float.PositiveInfinity;
                var delta=Vector3.down*5;
                foreach(var p in Physics.SphereCastAll(start,radius,Vector3.down,5,player.interactionMask,QueryTriggerInteraction.Ignore)){
                    if(p.collider.transform.IsChildOf(bike.transform))first=Mathf.Min(first,p.distance);
                    else road=Mathf.Min(road,p.distance);
                }
                if(first>=road)continue;
                tested++;
                bool hit=ValleyThrown.CastFlight(start,radius,delta,player.interactionMask,bike,out var kept);
                if(!float.IsPositiveInfinity(road))blocked++;
                if(hit?kept.collider.transform.IsChildOf(bike.transform)||Mathf.Abs(kept.distance-road)>.0001f:!float.IsPositiveInfinity(road))errors++;
                if(tested>=8)break;
            }
            bool pass=errors==0&&tested>0&&blocked>0;
            Debug.Log($"CYCLE-CAST self={tested} blocked={blocked} errors={errors} pass={pass}");
            return pass;
        }
        IEnumerator ReviewMountedItems(string folder,bool save){
            const float dt=1f/30;
            var eof=new WaitForEndOfFrame();
            var avatar=player.GetComponent<ValleyYunmi>();
            var gear=player.Equipment;
            int cases=0,failures=ReviewWandPath()?0:1;
            foreach(bool third in new[]{false,true})
            foreach(int id in new[]{30,33,34}){
                avatar.ThirdPerson=third;
                bool close=ValleyMelee.IsWeapon(id);
                bool primary=false,secondary=false,wind=false,release=false,returning=false;
                int shots=gear.Shots,stock=0,frames=0,failed=-1;
                float grip=0,tip=0,steering=0,bend=0,crowd=0;
                int gripStep=0,bendStep=0,barStep=-1;
                float barClearance=-1;
                int measured=0;
                player.gadgets[1]=id;
                for(int n=0;n<76;n++){
                    yield return null;
                    player.ReviewEndurance();
                    player.Step(dt,new ValleyPlayer.Controls{slot=n==0?id:0,trigger=n==20,
                        triggerHeld=n>=20&&n<30,aim=close&&n==51,sirenHeld=close&&n>=51&&n<59});
                    yield return eof;
                    if(!player.Bicycle)break;
                    bool rig=ReviewUtilityPose(id,third,n);
                    if(!rig&&failed<0)failed=n;
                    if(n==18)stock=gear.Ammo;
                    if(n<2)continue;
                    var left=player.hands.CurrentLeft;
                    frames++;
                    steering=Mathf.Max(steering,player.hands.BicycleRightGripError);
                    if(!third&&left.ReviewWristBend>bend){bend=left.ReviewWristBend;bendStep=n;}
                    if(close&&!third&&n>=15&&left.ContactActive&&left.ReviewWristBend>=0){
                        var bar=player.Bicycle.RiderGrip(1);
                        var along=left.frame.position-left.sleeveElbow;
                        float u=Mathf.Clamp01(Vector3.Dot(bar-left.sleeveElbow,along)/Mathf.Max(.00001f,along.sqrMagnitude));
                        float toBar=Vector3.Distance(bar,left.sleeveElbow+along*u);
                        if(barStep<0||toBar<barClearance){barClearance=toBar;barStep=n;}
                    }
                    if(close){
                        if(!player.CycleMelee||player.melee.id!=id)continue;
                        if(player.melee.Swinging){
                            if(n<51)primary=true;
                            else secondary=true;
                        }
                        if(n>=15){
                            var error=player.melee.ReviewFinalGrip(left);
                            if(error>grip){grip=error;gripStep=n;}
                            crowd=Mathf.Max(crowd,left.JointOverlap());
                            tip=Mathf.Max(tip,player.melee.PadError);measured++;
                        }
                    }else if(player.CycleWand){
                        var arc=player.CyclePitch;
                        wind|=arc.x>.8f;release|=arc.y>.65f;returning|=arc.z>.75f;
                        if(n>=10&&gear.eagle.kit.HoldingWand){
                            grip=Mathf.Max(grip,Vector3.Distance(left.PalmContact,gear.MainHand.Point));
                            var pads=gear.FingerTargets(false);
                            if(pads!=null){
                                for(int k=0;k<5;k++)tip=Mathf.Max(tip,Vector3.Distance(left.DigitPad(k),pads[k]));
                                measured++;
                            }
                        }
                    }
                    if(save&&(n is 16 or 25 or 31 or 36 or 39 or 45||close&&n==62))
                        SaveIndexFrame(folder,$"CycleItem-{id}-{(third?3:1)}-{n:D2}",null);
                }
                int rounds=gear.Shots-shots;
                bool effect=close?primary&&secondary&&rounds==0:wind&&release&&returning&&rounds==1&&stock==gear.Ammo+1;
                bool pass=effect&&failed<0&&frames==74&&measured>=32&&steering<.005f&&grip<(close?.005f:.009f);
                if(close)Debug.Log($"CYCLE-HILT id={id} third={third} gripStep={gripStep} bendStep={bendStep} crowdMm={crowd*1000:F3} barStep={barStep} barAxisMm={(barStep<0?-1:barClearance*1000):F2}");
                Debug.Log($"CYCLE-ITEM id={id} third={third} frames={frames} failed={failed} measured={measured} primary={primary} secondary={secondary} wind={wind} release={release} return={returning} shots={rounds} stock={stock}->{gear.Ammo} gripMm={grip*1000:F3} tipMm={tip*1000:F3} steerMm={steering*1000:F3} wrist={bend:F2} ok={pass}");
                cases++;if(!pass)failures++;
                if(!player.Bicycle){Application.Quit(1);yield break;}
                player.Step(dt,new ValleyPlayer.Controls{hand=true});
                for(int i=0;i<12;i++)player.Step(dt,default);
                if(player.CycleWeapon||player.CloseWeapon){Debug.LogError("CYCLE-ITEM failed to stow "+id);failures++;}
            }
            Debug.Log($"CYCLE-ITEM END count={cases} failures={failures}");
            Application.Quit(failures==0&&cases==6?0:1);
        }

        IEnumerator ReviewCycleAim(string folder,int only,bool save,bool flanks){
            var gear=player.Equipment;
            var camera=player.view;
            var avatar=player.GetComponent<ValleyYunmi>();
            var body=player.GetComponent<ValleyNajin>();
            if(!player.Bicycle&&!player.RestartRide(player.transform.position+Vector3.up*.03f,player.transform.forward)){
                Debug.LogError("CYCLE-AIM mount failed");Application.Quit(1);yield break;
            }
            var bike=player.Bicycle;
            bool recordSkin=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--cycle-skin")>=0;
            bike.LaunchFromHQ();
            bike.Body.linearVelocity=Vector3.zero;
            bike.Body.constraints=RigidbodyConstraints.FreezeAll;
            Physics.SyncTransforms();
            var eof=new WaitForEndOfFrame();
            const float dt=.025f;
            bool valid=true;
            int cases=0;
            player.gadgets[1]=6;
            for(int t=0;t<100&&!bike.Ready;t++)player.Step(dt,default);
            if(!bike.Ready){
                Debug.LogError("CYCLE-AIM bicycle not ready");
                Application.Quit(1);yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--cycle-utility")>=0){
                yield return ReviewMountedItems(folder,save);yield break;
            }
            player.Step(dt,new ValleyPlayer.Controls{slot=6});
            for(int t=0;t<25;t++)player.Step(dt,default);
            foreach(int id in BenchIds){
                if(ValleyEquipment.CycleAllowed(id))continue;
                player.gadgets[1]=id;
                player.Step(dt,new ValleyPlayer.Controls{slot=id});
                if(gear.Selected!=6||player.CloseWeapon||player.bagSelected){
                    Debug.LogError("CYCLE-AIM unexpected slot "+id);valid=false;
                }
            }
            foreach(int id in BenchIds){
                if(!ValleyEquipment.CycleAimAllowed(id)||only>0&&id!=only)continue;
                player.gadgets[1]=id;
                player.Step(dt,new ValleyPlayer.Controls{slot=id});
                for(int t=0;t<35;t++)player.Step(dt,default);
                for(int sample=0;sample<4;sample++){
                    // Resume during Update. Firing from the previous end-of-frame
                    // callback misses the current LateUpdate muzzle registration.
                    yield return null;
                    avatar.ThirdPerson=sample==3;
                    int exits=gear.ExitSamples;
                    float tilt=sample==1?-18:sample==2?-19:sample==3?37:0;
                    for(int t=0;t<10;t++)player.Step(dt,new ValleyPlayer.Controls{look=new Vector2(0,tilt*.1f)});
                    int before=gear.Shots,loaded=gear.Ammo;
                    // One press per sample. Holding until launch primes the next toy feed.
                    for(int t=0;t<82&&gear.Shots==before;t++)
                        player.Step(dt,new ValleyPlayer.Controls{trigger=t==0});
                    var start=gear.MainHand.Point;
                    var grip=camera.transform.InverseTransformPoint(start);
                    float barGap=Vector3.Distance(start,bike.RiderGrip(1));
                    var ray=id<=3?new Ray(gear.LastMuzzle,gear.LastLaunch):gear.eagle.LastShot;
                    var axis=gear.ReviewRailAxis;
                    var dot=Vector3.Dot(axis,ray.direction);
                    var screen=camera.WorldToViewportPoint(ray.GetPoint(12));
                    var fitted=gear.FittedGrip(false);
                    var digits=gear.FingerTargets(false);
                    float maxTip=0,tight=0,palmGap=0;int digit=-1;
                    if(fitted!=null&&digits!=null){
                        var palm=player.hands.CurrentLeft;
                        tight=palm.JointOverlap();
                        palmGap=palm.PalmError.magnitude;
                        for(int i=0;i<5;i++){
                            float error=Vector3.Distance(palm.DigitPad(i),digits[i]);
                            if(error>maxTip){maxTip=error;digit=i;}
                        }
                    }
                    var marker=gear.ReticleOffset;
                    var target=id<=3?gear.CycleFocus:gear.eagle.SightPoint;
                    float distance=Vector3.Distance(ray.origin,target);
                    float residual=Vector2.Distance(camera.WorldToViewportPoint(ray.GetPoint(distance)),Vector2.one*.5f+marker);
                    yield return eof;
                    var settled=id<=3?new Ray(gear.LastMuzzle,gear.LastLaunch):gear.eagle.LastShot;
                    var display=avatar.ThirdPerson?player.GetComponent<ValleyNajin>().ThirdPersonReticleOffset:gear.ReticleOffset;
                    var projected=camera.WorldToViewportPoint(settled.GetPoint(Vector3.Distance(settled.origin,target)));
                    float visual=Vector2.Distance(projected,Vector2.one*.5f+display);
                    float lip=Vector3.Distance(gear.CarryEnd,settled.origin);
                    float settledAxis=Vector3.Dot(gear.ReviewRailAxis,settled.direction);
                    valid&=bike.VerifyHoses(gear.WeaponRoot,id,sample,avatar.ThirdPerson);
                    if(id==10){
                        bool stock=gear.eagle.CheckWireStock(avatar.ThirdPerson);
                        Debug.Log($"WIRE-STOCK sample={sample} third={avatar.ThirdPerson} ok={stock}");
                        valid&=stock;
                    }
                    if(recordSkin&&fitted!=null){
                        var hand=player.hands.CurrentLeft;
                        HandSurface(folder,id,sample,1,gear.WeaponRoot,hand);
                        ValleyBicycle.ReviewCycleSurface(folder,gear.WeaponRoot,hand.PalmContact,id,sample);
                    }
                    bool sleeve=body.ReviewBarSleeve(out float wristGap);
                    bool ok=sleeve&&wristGap<.005f&&gear.Selected==id&&gear.Shots==before+1&&grip.x<-.08f&&barGap>.075f&&
                        dot>.999f&&residual<.003f&&screen.z>0&&visual<.003f&&projected.z>0&&
                        lip<.001f&&settledAxis>.999f&&(!avatar.ThirdPerson||gear.ExitSamples>exits&&gear.LastExitLipError<.001f);
                    Debug.Log($"CYCLE-AIM id={id} sample={sample} ok={ok} grip={grip:F3} marker={marker:F4} barMm={barGap*1000:F1} axis={dot:F5} delta={residual:F4} ammo={loaded}->{gear.Ammo} shots={gear.Shots-before} displayed={visual:F5} depth={projected.z:F2} lipMm={lip*1000:F3} aligned={settledAxis:F5} reflected={fitted!=null&&fitted.Mirrored} tipMm={maxTip*1000:F3} digit={digit} crowdMm={tight*1000:F3} palmMm={palmGap*1000:F3} exits={gear.ExitSamples-exits} registeredMm={(avatar.ThirdPerson?gear.LastExitLipError*1000:0):F3} sleeve={sleeve} barWristMm={wristGap*1000:F3} role={FieldUniform.Role}");
                    if(save)SaveIndexFrame(folder,$"CycleAim-{id:D2}-{sample}",null);
                    if(save&&sample==1&&flanks)
                        CaptureMechanism(folder,$"CycleAim-{id:D2}",gear.WeaponRoot,id,5);
                    valid&=ok;cases++;
                    if(sample==3)player.GetComponent<ValleyNajin>()?.RestoreDisplay();
                    for(int t=0;t<27;t++)player.Step(dt,default);
                }
                avatar.ThirdPerson=false;
            }
            valid&=cases>0;
            Debug.Log($"CYCLE-AIM END samples={cases} ok={valid}");
            Application.Quit(valid?0:1);
        }
        IEnumerator ReviewCadence(){
            var gear=player.Equipment;
            int failures=0,checks=0;
            foreach(int id in new[]{7,10,11,21,22,23,24,25,ValleyEagle.FAL,ValleyEagle.FN2000,ValleyEagle.SCAR,ValleyEagle.MP7,ValleyEagle.TEC9}){
                foreach(int hz in new[]{30,60,120,144}){
                    float dt=1f/hz;
                    player.BenchBegin(id);
                    player.Step(dt,new ValleyPlayer.Controls{slot=id});
                    for(int i=1;i<hz;i++)player.Step(dt,default);
                    gear.BenchFill(gear.Capacity);
                    int start=gear.eagle.shots;
                    int goal=gear.eagle.Automatic?Mathf.Min(gear.Capacity,1+Mathf.FloorToInt(1.000001f/gear.eagle.CadencePeriod)):1;
                    float latest=0;
                    // Include both t=0 and t=1 at every sampling rate.
                    for(int i=0;i<=hz;i++){
                        int before=gear.eagle.shots;
                        player.Step(dt,new ValleyPlayer.Controls{trigger=i==0,triggerHeld=true});
                        if(before!=gear.eagle.shots)latest=i*dt;
                    }
                    int fired=gear.eagle.shots-start;
                    for(int i=0;i<hz;i++)player.Step(dt,default);
                    float lag=latest-(goal-1)*gear.eagle.CadencePeriod;
                    bool single=id is ValleyEagle.FAL or ValleyEagle.TEC9;
                    bool ok=(!single||!gear.eagle.Automatic&&fired==1)&&gear.Selected==id&&fired==goal&&gear.eagle.shots==start+fired&&
                        gear.Ammo==gear.Capacity-goal&&gear.eagle.kick<=0&&Mathf.Abs(lag)<=dt+.00001f;
                    checks++;if(!ok)failures++;
                    Debug.Log($"CADENCE id={id} fps={hz} fired={fired}/{goal} residualMs={lag*1000:F3} ok={ok}");
                    yield return null;
                }
            }
            Debug.Log($"CADENCE END count={checks} failures={failures}");
            Application.Quit(failures==0?0:1);
        }
        // Review only. Exercise the same incoming callbacks as ValleyToyCar,
        // including real hit reactions and health depletion, independent of
        // player aim, projectile dispersion and medics in the larger match.
        IEnumerator ReviewVitals(){
            var rig=player.GetComponent<ValleyNajin>();
            var spot=player.transform.position;
            if(!player.PlaybackStarted||player.Paused){player.Pause(true);player.PlayTape(false);}
            player.animationTest=false;
            int passed=0,cases=0;
            foreach(int weapon in new[]{19,26,27,29})
            foreach(bool head in new[]{false,true}){
                player.ResetVitalsSample(spot);
                var foe=player.Facilities.CreateAnimationDemo();
                foe.BeginPatrol(spot+Vector3.forward*3,false,player.transform,1,SchoolRules.Current.Draw(342));
                foe.enabled=false;foe.ArmForMatch();
                foe.Figure.rotation=Quaternion.identity;
                for(int i=0;i<6;i++){player.Step(.02f,default);yield return null;}
                Physics.SyncTransforms();
                var direct=foe.Figure.GetComponent<CapsuleCollider>();
                var joints=rig?rig.Joints:null;
                bool ready=direct&&joints!=null&&joints.Length>2&&joints[2]&&player.BattleLive&&
                    player.Health==100&&foe.Health==100&&ValleyEquipment.IsSniper(weapon);
                if(!ready)Debug.LogError($"VITAL setup id={weapon} target={direct} rig={rig} live={player.BattleLive} player={player.Health} npc={foe.Health}");
                var axis=Vector3.forward;
                int count=head?1:2;
                bool hero=ready,npc=ready;
                // Exercise projectile callbacks in both directions.
                // The standing NPC fires before we evaluate its own responses.
                for(int hit=1;ready&&hit<=count;hit++){
                    int expected=head?0:100-50*hit;
                    var point=head?joints[2].position:player.GameCentre;
                    int before=player.Health;
                    player.ProjectileWound(13,foe,point,-axis,weapon);
                    hero&=player.Health==expected;
                    Debug.Log($"VITAL id={weapon} head={head} role=player hit={hit} hp={before}->{player.Health} expected={expected} pass={hero}");
                }
                for(int hit=1;ready&&hit<=count;hit++){
                    int expected=head?0:100-50*hit;
                    var point=foe.Figure.TransformPoint(Vector3.up*(head?1.70f:1.14f));
                    int before=foe.Health;
                    foe.ToyContact(point,axis,5f,direct,weapon);
                    npc&=foe.Health==expected;
                    Debug.Log($"VITAL id={weapon} head={head} role=npc hit={hit} hp={before}->{foe.Health} expected={expected} pass={npc}");
                }
                passed+=(hero?1:0)+(npc?1:0);cases+=2;
                foe.gameObject.SetActive(false);Destroy(foe.gameObject);
                yield return null;
            }
            player.ResetVitalsSample(spot);
            Debug.Log($"VITAL END count={cases} passed={passed} failures={cases-passed}");
            Application.Quit(cases==16&&passed==cases?0:1);
        }
        // Evaluate both settled grips throughout a reload. A passing pad
        // during a reach has no fixed target, so count it separately.
        struct ServiceContact
        {
            int frames,digit;
            float tip,tipAt,crowd,crowdAt,palm,bend,bendAt;
            internal void Read(ValleyHands.Chain hand,Vector3[] pads,float phase){
                ++frames;
                float turn=hand.ReviewWristBend;
                if(turn>bend){bend=turn;bendAt=phase;}
                float overlap=hand.JointOverlap();
                if(overlap>crowd){crowd=overlap;crowdAt=phase;}
                palm=Mathf.Max(palm,hand.PalmError.magnitude);
                for(int i=0;i<5;i++){
                    if(!hand.ReviewJoint(i,2))continue;
                    float gap=Vector3.Distance(hand.DigitPad(i),pads[i]);
                    if(gap>tip){tip=gap;digit=i;tipAt=phase;}
                }
            }
            internal void Report(int id,string hand,string goal,int free){
                if(frames==0&&goal=="part")return;
                Debug.Log($"SERVICE-GRIP id={id} hand={hand} goal={goal} frames={frames} free={free} palmMm={palm*1000:F3} tipMm={tip*1000:F3} digit={digit} tipAt={tipAt:F4} crowdMm={crowd*1000:F3} crowdAt={crowdAt:F4} bend={bend:F2} bendAt={bendAt:F4}");
            }
        }
        struct ServicePath
        {
            ServiceContact rest,part;
            int free;
            internal void Read(ValleyEquipment gear,ValleyHands.Chain hand,bool left){
                var target=left?gear.SupportHand:gear.MainHand;
                if(hand==null||!hand.GripLocked||!hand.ContactActive||!target.HasValue||target.Value.Weight<.998f){++free;return;}
                var motion=gear.eagle.ServiceMotion(gear.Selected,left);
                float blend=motion.Active?motion.Amount:1-gear.eagle.RestingHand(left);
                if(blend>.001f&&blend<.999f){++free;return;}
                var pads=gear.FingerTargets(left);
                if(pads==null||pads.Length<5){++free;return;}
                if(blend>.5f)part.Read(hand,pads,gear.eagle.reload);
                else rest.Read(hand,pads,gear.eagle.reload);
            }
            internal void Report(int id,string side){
                rest.Report(id,side,"rest",free);part.Report(id,side,"part",free);
            }
        }
        // Record the full pause on each flank. A centred receiver by
        // itself cannot tell us when the end of a long prop leaves the frame.
        struct FlankView
        {
            int frames,clipped;
            float tipMargin,tipAt,bodyMargin,bodyAt;
            static float Margin(Vector3 p)=>Mathf.Min(.5f-Mathf.Abs(p.x-.5f),.5f-Mathf.Abs(p.y-.5f));
            internal void Read(Camera eye,ValleyEquipment gear,float phase){
                var end=eye.WorldToViewportPoint(gear.CarryEnd);
                var body=eye.WorldToViewportPoint(gear.WeaponRoot.position);
                float tip=Margin(end),mid=Margin(body);
                if(frames==0||tip<tipMargin){tipMargin=tip;tipAt=phase;}
                if(frames==0||mid<bodyMargin){bodyMargin=mid;bodyAt=phase;}
                if(tip<0||mid<0||end.z<eye.nearClipPlane||body.z<eye.nearClipPlane)++clipped;
                ++frames;
            }
            internal void Report(int id,int side){
                Debug.Log($"HANDLING-FLANK id={id} side={side} frames={frames} clipped={clipped} tipMargin={tipMargin:F4} tipAt={tipAt:F4} bodyMargin={bodyMargin:F4} bodyAt={bodyAt:F4}");
            }
        }
        // A pair of math landmarks can line up even behind an opaque
        // cover. Test the posed triangles on the prop as well. This never
        // builds colliders or changes visibility in the working scene.
        sealed class SightScreen
        {
            readonly System.Collections.Generic.List<Vector3> points=new();
            readonly System.Collections.Generic.List<int> triangles=new();
            internal string Hit(Camera eye,Transform prop,Vector2 marker,float dy,out int missing){
                missing=0;
                var ray=eye.ViewportPointToRay(new Vector3(marker.x,marker.y+dy/eye.pixelHeight,0));
                float depth=float.PositiveInfinity;
                string seen="none";
                foreach(var part in prop.GetComponentsInChildren<MeshFilter>()){
                    var renderer=part.GetComponent<MeshRenderer>();
                    if(!renderer||!renderer.enabled||renderer.forceRenderingOff||
                        !renderer.sharedMaterial||renderer.sharedMaterial.renderQueue>2500)continue;
                    var mesh=part.sharedMesh;
                    if(!mesh)continue;
                    var pose=part.transform.worldToLocalMatrix;
                    var origin=pose.MultiplyPoint3x4(ray.origin);
                    var direction=pose.MultiplyVector(ray.direction);
                    if(!mesh.bounds.IntersectRay(new Ray(origin,direction)))continue;
                    if(!mesh.isReadable){missing++;continue;}
                    mesh.GetVertices(points);
                    for(int s=0;s<mesh.subMeshCount;s++){
                        if(mesh.GetTopology(s)!=MeshTopology.Triangles)continue;
                        mesh.GetTriangles(triangles,s);
                        for(int i=0;i<triangles.Count;i+=3){
                            var a=points[triangles[i]];
                            var b=points[triangles[i+1]]-a;
                            var c=points[triangles[i+2]]-a;
                            var q=Vector3.Cross(direction,c);
                            float det=Vector3.Dot(b,q);
                            if(Mathf.Abs(det)<1e-11f)continue;
                            var p=origin-a;
                            float u=Vector3.Dot(p,q)/det;
                            if(u<0||u>1)continue;
                            var r=Vector3.Cross(p,b);
                            float v=Vector3.Dot(r,direction)/det;
                            if(v<0||u+v>1)continue;
                            float z=Vector3.Dot(r,c)/det;
                            if(z<=0||z>=depth)continue;
                            depth=z;seen=part.name;
                        }
                    }
                }
                return seen.Replace(' ','_');
            }
            internal bool Report(int id,Camera eye,Transform prop,Vector2 marker){
                string centre=Hit(eye,prop,marker,0,out int a);
                string above=Hit(eye,prop,marker,3,out int b);
                Debug.Log($"SIGHT-MASK id={id} center={centre} up3={above} unreadable={Mathf.Max(a,b)} width={eye.pixelWidth} height={eye.pixelHeight}");
                return centre=="none"&&above=="none";
            }
        }

        // Read the real opaque parts, including the imported FBX meshes that
        // cannot be queried from the CPU. The reference removes only the gun
        // and restores every renderer in this same frame.
        bool SightWindow(int id,ValleyEquipment gear,Vector2 rear,Vector2 front){
            var parts=new System.Collections.Generic.List<Renderer>();
            foreach(var part in gear.WeaponRoot.GetComponentsInChildren<Renderer>())
                if(part.enabled&&!part.forceRenderingOff)parts.Add(part);
            Texture2D armed=null,plain=null,empty=null;
            var inlay=gear.eagle.FrontInlay;
            if(!inlay||!parts.Contains(inlay))return false;
            try{
                armed=RenderWorldReview();
                inlay.forceRenderingOff=true;
                plain=RenderWorldReview();
                foreach(var part in parts)part.forceRenderingOff=true;
                empty=RenderWorldReview();
                if(!FrameHasRange(armed)||!FrameHasRange(plain)||!FrameHasRange(empty)||armed.width!=empty.width||armed.height!=empty.height)
                    return false;
                int h=armed.height,r=Mathf.Min(armed.width/2,Mathf.CeilToInt(.12f*h));
                int side=2*r,left=armed.width/2-r,bottom=h/2-r;
                var a=armed.GetPixels(left,bottom,side,side);
                var baseMetal=plain.GetPixels(left,bottom,side,side);
                var b=empty.GetPixels(left,bottom,side,side);
                // Test the *visible* window and tip separately. A properly
                // seated blade occupies pixels below the zero, never above.
                float scale=h/900f;
                int covered=0,target=0,occluded=0,blade=0,axis=0;
                bool aperture=id is 11 or 12 or 18 or 20 or 21 or 28;
                int contrast=0;
                float stripeTop=float.PositiveInfinity;
                float tipGap=float.PositiveInfinity;
                for(int y=0;y<side;y++)for(int x=0;x<side;x++){
                    var d=a[y*side+x]-b[y*side+x];
                    float u=(left+x+.5f-armed.width*.5f)/scale,v=(bottom+y+.5f-h*.5f)/scale;
                    // Test a larger patch inside circular apertures. A clean
                    // centre pixel alone misses a squashed rim or a buried tip.
                    bool window=Mathf.Abs(u)<=(aperture?7:4)&&v>=1&&v<=(aperture?12:8);
                    if(Mathf.Abs(u)<=3&&v<0&&v>=-7){
                        var paint=a[y*side+x]-baseMetal[y*side+x];
                        if(Mathf.Abs(paint.r)+Mathf.Abs(paint.g)+Mathf.Abs(paint.b)>.08f){
                            contrast++;stripeTop=Mathf.Min(stripeTop,-v);
                        }
                    }
                    if(window)target++;
                    if(Mathf.Abs(d.r)+Mathf.Abs(d.g)+Mathf.Abs(d.b)<.105f)continue;
                    covered++;
                    if(window)occluded++;
                    if(Mathf.Abs(u)>1.5f)continue;
                    if(v>=.25f&&v<=5)axis++;
                    if(v<0&&v>=-7){blade++;tipGap=Mathf.Min(tipGap,-v);}
                }
                float visible=1f-(float)occluded/Mathf.Max(1,target);
                bool pass=covered>0&&target>0&&visible>=.95f&&axis==0&&blade>0&&tipGap<=2&&contrast>0&&stripeTop<=3&&
                    !gear.ShowReticle&&rear.magnitude<=2&&front.magnitude<=2&&(rear-front).magnitude<=2;
                Debug.Log($"SIGHT-WINDOW id={id} height={h} rearY={rear.y:F2} frontY={front.y:F2} visible={visible:F3} occluded={occluded}/{target} axis={axis} tipGap900={tipGap:F2} blade={blade} contrast={contrast} stripeTop={stripeTop:F2} witness={covered} dot={gear.ShowReticle} pass={pass}");
                return pass;
            }finally{
                foreach(var part in parts)if(part)part.forceRenderingOff=false;
                if(armed)Destroy(armed);
                if(plain)Destroy(plain);
                if(empty)Destroy(empty);
            }
        }
        // Compare the two flight laws at the same downrange plane and
        // confirm the actual new projectile selected the local BB law.
        static bool CheckPelletFlight(int id,ValleyEquipment gear){
            var profile=gear.eagle.PelletProfile;
            Vector3 Sample(bool playerBB){
                var p=Vector3.zero;
                var v=Vector3.forward*profile.speed;
                var wind=Vector3.right*2.1f;
                const float step=ValleyFlight.MaxStep;
                for(int i=0;i<300;i++){
                    var delta=playerBB?ValleyFlight.PlayerPellet(ref v,step,profile.drag,wind):
                        ValleyFlight.Step(ref v,step,profile.drag,wind);
                    if(p.z+delta.z>=40)return p+delta*((40-p.z)/delta.z);
                    p+=delta;
                }
                return p;
            }
            var before=Sample(false);var now=Sample(true);
            bool direct=gear.ReviewDirectRound(id);
            bool pass=direct&&now.z>=39.999f&&before.z>=39.999f&&now.y<0&&
                -now.y<-.3f*before.y&&now.x>0&&now.x<.45f*before.x;
            Debug.Log($"SIGHT-FLIGHT id={id} local={direct} range={now.z:F2} drop={-before.y:F3}->{-now.y:F3} drift={before.x:F3}->{now.x:F3} pass={pass}");
            return pass;
        }

        // Exercise the whole input path, including the ray actually sent
        // to Fire. Landmark tolerances do not substitute for a centred trace.
        bool CheckSightInput(int id,Camera eye,ValleyEquipment gear,float dt){
            var gun=gear.eagle;
            var viewport=new Vector2(eye.pixelWidth,eye.pixelHeight);
            float sight=0,front=0,rear=0,arc=0;
            float Error(Vector3 point){
                var p=eye.WorldToViewportPoint(point);
                return p.z<=eye.nearClipPlane?float.PositiveInfinity:
                    Vector2.Scale(new Vector2(p.x-.5f,p.y-.5f),viewport).magnitude;
            }
            var start=eye.transform.forward;
            for(int i=0;i<72;i++){
                player.ReviewEndurance();
                float sign=i>=24&&i<36?1:i>=36&&i<48?-1:0;
                player.Step(dt,new ValleyPlayer.Controls{look=new Vector2(.54f,-.23f)*sign});
                if(i<24)arc=Mathf.Max(arc,Vector3.Distance(start,eye.transform.forward)*Mathf.Rad2Deg);
                sight=Mathf.Max(sight,Error(gun.SightPoint));
                if(!gun.Scoped){
                    var marks=gun.OpticalMarks;
                    rear=Mathf.Max(rear,Error(gun.root.TransformPoint(marks.rear)));
                    front=Mathf.Max(front,Error(gun.root.TransformPoint(marks.front)));
                }
            }
            gear.BenchFill(gear.Capacity);
            int shots=gear.Shots,before=gear.Ammo;
            player.Step(dt,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
            var shot=gun.LastShot;
            var contact=shot.GetPoint(Mathf.Max(0,Vector3.Dot(gun.SightPoint-shot.origin,shot.direction)));
            float crossing=Error(contact);
            float gap=1000*Vector3.Distance(contact,gun.SightPoint);
            bool ok=gear.Selected==id&&gear.Aim>.99f&&gear.Shots==shots+1&&gear.Ammo==before-1&&
                sight<=.35f&&rear<=2&&front<=2&&crossing<=.35f&&gap<=.5f;
            if(BattleRules.Has("--sight-flight"))ok&=CheckPelletFlight(id,gear);
            Debug.Log($"SIGHT-INPUT id={id} scope={gun.Scoped} maxAimPx={sight:F3} rearPx={(gun.Scoped?-1:rear):F3} frontPx={(gun.Scoped?-1:front):F3} breathDeg={arc:F4} shotPx={crossing:F3} hitMm={gap:F4} shots={gear.Shots-shots} ammo={before}->{gear.Ammo} pass={ok}");
            return ok;
        }

        // Use normal player controls and read the projectile after the display
        // shoulder has settled, before the next physics step can add gravity.
        IEnumerator ReviewBoreLine(string folder,int only,bool save,bool third,bool prone,bool crouch,bool wallAll){
            var avatar=player.GetComponent<ValleyYunmi>();
            var body=player.GetComponent<ValleyNajin>();
            var gear=player.Equipment;
            var cam=player.view;
            var frame=new WaitForEndOfFrame();
            var panel=GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name="Bore clearance probe";
            panel.transform.localScale=new Vector3(3.6f,3,.05f);
            var plane=panel.GetComponent<BoxCollider>();
            var surface=panel.GetComponent<MeshRenderer>();
            var paint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paint.color=new Color(.56f,.53f,.46f);
            paint.SetFloat("_Smoothness",.12f);
            surface.sharedMaterial=paint;
            surface.enabled=plane.enabled=false;
            const float dt=1f/60;
            bool posts=BattleRules.Has("--weapon-line-edge");
            bool corners=BattleRules.Has("--weapon-line-corner");
            bool trace=BattleRules.Has("--line-trace");
            bool Cuts(BoxCollider box,Vector3 hand,Vector3 tip){
                if(!box||!box.enabled)return false;
                if((box.ClosestPoint(hand)-hand).sqrMagnitude<1e-10f||
                   (box.ClosestPoint(tip)-tip).sqrMagnitude<1e-10f)return true;
                var span=tip-hand;
                return box.Raycast(new Ray(hand,span),out _,span.magnitude);
            }
            float PalmMm(){
                var right=player.hands.CurrentRight;
                var left=player.hands.CurrentLeft;
                return 1000*Mathf.Max(right.PalmError.magnitude,left.PalmError.magnitude);
            }
            var sidePanel=corners?Instantiate(panel):null;
            var sidePlane=corners?sidePanel.GetComponent<BoxCollider>():null;
            var sideWall=corners?sidePanel.GetComponent<MeshRenderer>():null;
            if(corners)sidePanel.name="Bore lateral clearance probe";
            int count=0,blocked=0,errors=0,postsRun=0,postsCleared=0,sides=0,sideHits=0;
            int VisibleStations(Ray axis,Vector3 hand){
                float span=Vector3.Dot(axis.origin-hand,axis.direction);
                if(third||span<=0)return 0;
                int visible=0;
                for(int k=0;k<=96;k++){
                    var station=cam.WorldToViewportPoint(axis.GetPoint(-span*(k/96f)));
                    if(station.z>=cam.nearClipPlane&&station.x>0&&station.x<1&&station.y>0&&station.y<1)visible++;
                }
                return visible;
            }
            if(body)body.ReviewStepSeconds=dt;
            try{
                avatar.ThirdPerson=third;
                foreach(int id in BenchIds){
                    if(id==5||id>29&&!ValleyEagle.IsFirearm(id)||only>0&&id!=only)continue;
                    bool scope=id is 19 or 26 or 27 or 29;
                    bool photo=save&&(scope||only>0||id is 1 or 2 or 3 or 6 or 11 or 12 or 15);
                    int tests=scope||only>0||wallAll||id is 2 or 3 or 6 or 12?2:1;
                    if(posts&&(scope||only>0||id is 3 or 12))++tests;
                    int sideStart=tests;
                    if(corners&&(only>0||id is 12 or 26 or 27 or 29))tests+=2;
                    for(int trial=0;trial<tests;trial++){
                        bool wall=trial>0,corner=trial>=sideStart,post=!corner&&trial==2;
                        int flank=corner?(trial==sideStart?-1:1):0;
                        if(corners)sideWall.enabled=sidePlane.enabled=false;
                        gear.ReviewClearShots();
                        plane.transform.localScale=new Vector3(post?.31f:3.6f,3,.05f);
                        body?.RestoreDisplay();
                        surface.enabled=plane.enabled=false;
                        player.ReviewEndurance();
                        player.shotMotion=default;
                        player.BenchBegin(id);
                        player.Step(dt,new ValleyPlayer.Controls{slot=id,crouch=crouch});
                        Vector3 forward=player.transform.forward,baseAt=player.transform.position;
                        const float depth=.30f;
                        Vector3 outward=player.transform.right*flank;
                        float margin=flank<0?.59f:.50f;
                        if(corner){
                            // The short lateral wall ends behind the front
                            // panel. It stays outside the central sight ray.
                            sidePlane.transform.localScale=new Vector3(.05f,3,1.6f);
                            sidePlane.transform.SetPositionAndRotation(baseAt+Vector3.up*.93f+
                                outward*(margin+.025f)-forward*.45f,player.transform.rotation);
                            sideWall.enabled=sidePlane.enabled=true;
                        }
                        if(wall){
                            plane.transform.rotation=player.transform.rotation;
                            surface.enabled=plane.enabled=true;
                        }
                        float pitch=0,gripJump=0,upJump=0;
                        int hiddenSteps=0,steps=0,inside=0;
                        float palmPeak=0,restLipPeak=0;
                        Vector3 previousGrip=default;
                        for(int j=0;j<86;j++){
                            if(wall){
                                float at=Mathf.SmoothStep(1.8f,depth,Mathf.InverseLerp(24,66,j));
                                plane.transform.position=baseAt+Vector3.up*.93f+forward*(at+.025f);
                                Physics.SyncTransforms();
                            }
                            player.ReviewEndurance();
                            player.Step(dt,new ValleyPlayer.Controls{z=j==12&&prone!=player.Prone,crouch=crouch});
                            pitch=Mathf.Max(pitch,Mathf.Abs(gear.CoverPitchChange));
                            if(!third&&wall&&scope&&j>=24&&gear.Visible&&gear.Draw>.93f&&gear.FreeBore){
                                var point=gear.MainHand.Point;
                                var localGrip=cam.transform.InverseTransformPoint(point);
                                if(steps>0){
                                    gripJump=Mathf.Max(gripJump,1000*Vector3.Distance(localGrip,previousGrip));
                                    upJump=Mathf.Max(upJump,1000*Mathf.Abs(localGrip.y-previousGrip.y));
                                }
                                float stepMm=steps>0?1000*Vector3.Distance(localGrip,previousGrip):0;
                                previousGrip=localGrip;
                                var tip=gear.CarryEnd;
                                int visible=VisibleStations(gear.HipLine,point);
                                if(visible==0)++hiddenSteps;
                                float palm=PalmMm();
                                float lipGap=1000*Vector3.Distance(gear.HipLine.origin,tip);
                                bool cut=Cuts(plane,point,tip)||Cuts(sidePlane,point,tip);
                                if(cut)++inside;
                                palmPeak=Mathf.Max(palmPeak,palm);
                                restLipPeak=Mathf.Max(restLipPeak,lipGap);
                                if(trace){
                                    var localTip=cam.transform.InverseTransformPoint(tip);
                                    Debug.Log($"BORE-STEP id={id} post={post} side={flank} j={j} yaw={gear.ReviewTuck.x:F2} visible={visible} stepMm={stepMm:F2} gripMm={localGrip*1000:F2} tipMm={localTip*1000:F2} palmMm={palm:F3} lipMm={lipGap:F3} cut={cut}");
                                }
                                ++steps;
                            }
                        }
                        gear.BenchFill(gear.Capacity);
                        int shots=gear.Shots,exits=gear.ExitSamples;
                        string tag=$"Line-{id:D2}-{(third?3:1)}-{(corner?(flank<0?"left":"right"):post?"post":wall?"wall":"clear")}";
                        yield return frame;
                        // Count only stations of the actual bore between the
                        // receiver and lip inside the eye frustum. An opaque
                        // optic or stock can still be visible when this is zero.
                        var bore=gear.HipLine;
                        var restGrip=cam.transform.InverseTransformPoint(gear.MainHand.Point);
                        var gripUv=cam.WorldToViewportPoint(gear.MainHand.Point);
                        var tipUv=cam.WorldToViewportPoint(bore.origin);
                        int inView=VisibleStations(bore,gear.MainHand.Point);
                        if(steps>0)Debug.Log($"BORE-APPROACH id={id} post={post} flank={flank} hidden={hiddenSteps}/{steps} peakMm={gripJump:F2} verticalMm={upJump:F2} palmPeakMm={palmPeak:F3} lipPeakMm={restLipPeak:F3} cuts={inside}");
                        if(photo)SaveIndexFrame(folder,tag+"-rest",null);
                        yield return null;
                        body?.RestoreDisplay();
                        for(int i=0;i<110&&gear.Shots==shots;i++){
                            player.ReviewEndurance();
                            player.Step(dt,new ValleyPlayer.Controls{trigger=i==0,crouch=crouch});
                        }
                        yield return frame;
                        var line=gear.MeasuredExit;
                        float gripTravel=Vector3.Distance(restGrip,cam.transform.InverseTransformPoint(gear.MainHand.Point))*1000;
                        var marker=third&&body?body.ThirdPersonReticleOffset:gear.ReticleOffset;
                        Vector2 hud=MarkerBounds(cam.pixelRect,marker,gear.Aim,third).center;
                        var focus=gear.HipPoint;
                        float range=Vector3.Dot(focus-line.origin,line.direction);
                        Vector3 onRay=cam.WorldToViewportPoint(line.GetPoint(range));
                        Vector2 measured=new Vector2(cam.pixelRect.x+onRay.x*cam.pixelWidth,cam.pixelRect.y+(1-onRay.y)*cam.pixelHeight);
                        float offset=Vector2.Distance(hud,measured);
                        float hitGap=Vector3.Distance(line.GetPoint(range),focus)*1000;
                        float mask=Vector3.Dot(gear.CarryEnd-baseAt,forward)-depth;
                        float axis=gear.MeasuredExitAngle;
                        bool fired=gear.Selected==id&&gear.Shots-shots==1&&gear.ExitSamples>exits;
                        var rendered=gear.ReviewRenderedExit;
                        float rimMm=1000*Vector3.Distance(line.origin,rendered.origin);
                        float artDeg=Vector3.Angle(line.direction,rendered.direction);
                        bool clips=wall&&(Cuts(plane,gear.MainHand.Point,rendered.origin)||
                            Cuts(sidePlane,gear.MainHand.Point,rendered.origin));
                        bool fit=rimMm<1&&artDeg<.075f&&!clips&&restLipPeak<1&&inside==0;
                        Debug.Log($"BORE-FIT id={id} third={third} wall={wall} post={post} side={flank} firedRimMm={rimMm:F3} firedDeg={artDeg:F4} clips={clips} approachCuts={inside} palmMm={(third?-1:PalmMm()):F3} pass={fit}");
                        bool reg=gear.LastExitLipError<.001f&&axis<.075f&&fit;
                        bool guarded=gear.ExitBlocker==plane;
                        float stopped=depth-Vector3.Dot(gear.ExitResponse.origin-baseAt,forward);
                        float outgoing=Vector3.Dot(gear.ExitResponse.direction,forward);
                        bool resolved=guarded&&stopped>=0&&stopped<.06f&&outgoing<=.001f;
                        bool ok=fired&&reg&&pitch<.05f&&prone==player.Prone&&
                            (wall?resolved&&mask<.003f:!gear.ExitBlocker&&onRay.z>0&&range>0&&offset<1.5f&&hitGap<2);
                        bool crosses=wall&&plane.Raycast(line,out _,1.6f);
                        if(post){
                            // At the edge, either a real hit or a clear shot
                            // is possible. The straight exit ray decides.
                            ++postsRun;
                            if(!crosses&&!guarded)++postsCleared;
                            float separation=Vector3.Distance(gear.CarryEnd,plane.ClosestPoint(gear.CarryEnd));
                            ok=fired&&reg&&pitch<.05f&&prone==player.Prone&&separation>.003f&&
                                (crosses?resolved:!gear.ExitBlocker&&onRay.z>0&&range>0&&offset<1.5f&&hitGap<2);
                        }
                        if(corner){
                            ++sides;
                            bool frontal=plane.Raycast(line,out var ahead,1.6f);
                            bool side=sidePlane.Raycast(line,out var adjacent,1.6f);
                            bool hitSide=side&&(!frontal||adjacent.distance<ahead.distance);
                            if(hitSide){
                                ++sideHits;
                                guarded=gear.ExitBlocker==sidePlane;
                                stopped=margin-Vector3.Dot(gear.ExitResponse.origin-baseAt,outward);
                                outgoing=Vector3.Dot(gear.ExitResponse.direction,outward);
                            }
                            float sideGap=margin-Mathf.Max(Vector3.Dot(gear.CarryEnd-baseAt,outward),
                                Vector3.Dot(gear.MainHand.Point-baseAt,outward));
                            ok=fired&&reg&&pitch<.05f&&prone==player.Prone&&mask<.003f&&sideGap>.003f&&
                                (frontal||side)&&guarded&&stopped>=0&&stopped<.06f&&outgoing<=.001f;
                            Debug.Log($"BORE-CORNER id={id} third={third} side={flank} firstSide={hitSide} sideMm={sideGap*1000:F2} pass={ok}");
                        }
                        // A mathematically clear shot with just the end of
                        // a lens visible still fails the standing front test.
                        if(!third&&!prone&&!crouch&&wall&&!corner&&scope)ok&=inView>=5;
                        if(guarded)++blocked;
                        ++count;if(!ok)++errors;
                        Debug.Log($"BORE-LINE id={id} third={third} wall={wall} prone={player.Prone} crouch={crouch} fired={fired} shotDeg={axis:F4} lipMm={gear.LastExitLipError*1000:F3} rayMm={hitGap:F3} markerPx={offset:F3} hud={marker:F4} pitchDeg={pitch:F4} yawDeg={gear.ReviewTuck.x:F2} boreVisible97={(third?-1:inView)} flank={flank} gripMm={restGrip.x*1000:F1},{restGrip.y*1000:F1},{restGrip.z*1000:F1} gripUV={gripUv.x:F3},{gripUv.y:F3} tipUV={tipUv.x:F3},{tipUv.y:F3} gripTravelMm={gripTravel:F2} clearanceMm={-mask*1000:F2} wallHit={guarded} post={post} intersects={crosses} stoppedMm={(guarded?stopped*1000:0):F2} exitDot={(guarded?outgoing:0):F3} pass={ok}");
                        if(photo)SaveIndexFrame(folder,tag+"-shot",null);
                        yield return null;
                    }
                }
            }finally{
                if(sidePanel){sidePlane.enabled=false;Destroy(sidePanel);}
                plane.enabled=false;Destroy(panel);Destroy(paint);
                if(body)body.ReviewStepSeconds=null;
            }
            if(posts&&only<=0&&(postsRun==0||postsCleared==0))++errors;
            if(corners&&only<=0&&(sides!=8||sideHits==0))++errors;
            Debug.Log($"BORE-LINE END count={count} blocked={blocked} posts={postsRun} clearEdges={postsCleared} corners={sides} sideHits={sideHits} failed={errors}");
            Application.Quit(count>0&&errors==0?0:1);
        }

        // Measure the light ring on the rendered frame. Sample displaced
        // chords on both sides of each axis to miss the wires and HUD text.
        bool InspectLensPixels(int id,Camera eye){
            bool offscreen=BattleRules.Has("--review-surface");
            var image=offscreen?RenderWorldReview():ScreenCapture.CaptureScreenshotAsTexture();
            if(!image)return false;
            try{
                var pixels=image.GetPixels32();
                int w=image.width,h=image.height;
                var frame=offscreen?new Rect(0,0,w,h):eye.pixelRect;
                var centre=frame.center+Vector2.Scale(player.Equipment.ScopeDrift,frame.size);
                float height=frame.height;
                int width=Mathf.Max(2,Mathf.RoundToInt(.0058f*height));
                float Light(bool horizontal,int x,int y){
                    if(!horizontal)(x,y)=(y,x);
                    if(x<0||y<0||x>=w||y>=h)return 0;
                    var sample=pixels[y*w+x];return (sample.r+sample.g*2+sample.b)*.25f;
                }
                float confidence=float.PositiveInfinity;
                float Edge(bool horizontal,int sign){
                    float along=horizontal?centre.x:centre.y;
                    float cross=horizontal?centre.y:centre.x;
                    float best=-1;
                    int radial=0;
                    for(int r=(int)(height*.32f);r<height*.55f;r++){
                        float response=0;
                        for(int i=-7;i<=7;i++){
                            if(i==0)continue;
                            float across=height*.009f*i;
                            int x=Mathf.RoundToInt(along+sign*Mathf.Sqrt(r*r-across*across)-.5f);
                            int y=Mathf.RoundToInt(cross+across-.5f);
                            float flank=Mathf.Max(Light(horizontal,x-width,y),Light(horizontal,x+width,y));
                            response+=Mathf.Clamp(Light(horizontal,x,y)-flank,-12,32);
                        }
                        if(response>best){best=response;radial=r;}
                    }
                    confidence=Mathf.Min(confidence,best/14);
                    return radial;
                }
                float dx=Edge(true,-1)+Edge(true,1);
                float dy=Edge(false,-1)+Edge(false,1);
                bool pass=confidence>1&&Mathf.Abs(dx-dy)<=Mathf.Max(3,.009f*height)&&
                    Mathf.Abs(dx/height-.916f)<.018f&&Mathf.Abs(dy/height-.916f)<.018f;
                Debug.Log($"BORE-LENS id={id} surface={offscreen} screen={w}x{h} view={frame.width:F0}x{height:F0} widthPx={dx:F0} heightPx={dy:F0} ratio={dx/Mathf.Max(1,dy):F4} ridge={confidence:F2} pass={pass}");
                return pass;
            }finally{Destroy(image);}
        }

        struct ViewSleeveSample{
            int frames,restarted,guarded;
            float bend,step,proxy;
            Vector3 last;
            bool tracking;
            internal void Read(ValleyHands.Chain arm,Transform camera){
                if(!arm.ContactActive||arm.ReviewWristBend<0){tracking=false;return;}
                var ray=camera.InverseTransformDirection(arm.frame.position-arm.sleeveElbow).normalized;
                if(tracking){
                    if(arm.ReviewRestart)++restarted;
                    step=Mathf.Max(step,Vector3.Angle(last,ray));
                }
                tracking=true;last=ray;
                ++frames;
                bend=Mathf.Max(bend,arm.ReviewWristBend);
                float separation=arm.ReviewReceiverMm;
                if(float.IsFinite(separation)){
                    proxy=guarded++==0?separation:Mathf.Min(proxy,separation);
                }
            }
            internal void Report(int id,string hand){
                // This is a central capsule clearance, not a measurement
                // of skin vs triangles. An absent hand has no sample.
                Debug.Log($"SIGHT-ARM id={id} hand={hand} frames={frames} restarts={restarted} bend={bend:F2} step={step:F2} capsuleSamples={guarded} capsuleMm={(guarded>0?proxy:float.NaN):F2}");
            }
        }

        IEnumerator ReviewSights(string folder,int only,bool save){
            var gear=player.Equipment;
            var body=player.GetComponent<ValleyNajin>();
            var eye=player.view;
            var eof=new WaitForEndOfFrame();
            var probe=new SightScreen();
            bool input=BattleRules.Has("--sight-input")||BattleRules.Has("--sight-flight");
            bool toys=BattleRules.Has("--sight-launchers");
            const float dt=1f/60;
            int count=0,failures=0;
            if(body)body.ReviewStepSeconds=dt;
            try{
                foreach(int id in BenchIds){
                    if((id<6&&(!toys||id>3))||id>29&&!ValleyEagle.IsFirearm(id)||only!=0&&id!=only)continue;
                    gear.ReviewClearShots();
                    player.BenchBegin(id);
                    player.Step(dt,new ValleyPlayer.Controls{slot=id});
                    for(int i=0;i<84;i++){player.ReviewEndurance();player.Step(dt,default);}
                    var leftArm=new ViewSleeveSample();var rightArm=new ViewSleeveSample();
                    void ReadArms(){
                        leftArm.Read(player.hands.CurrentLeft,eye.transform);
                        rightArm.Read(player.hands.CurrentRight,eye.transform);
                    }
                    ReadArms();
                    for(int i=0;i<52;i++){
                        player.Step(dt,new ValleyPlayer.Controls{aim=i==0});
                        ReadArms();
                    }
                    yield return eof;
                    leftArm.Report(id,"left");rightArm.Report(id,"right");
                    ++count;
                    if(gear.Selected!=id||!gear.Visible||gear.Busy||gear.Aim<.99f){
                        ++failures;
                        Debug.Log($"SIGHT-PAIR id={id} selected={gear.Selected} aim={gear.Aim:F3} pass=False");
                        continue;
                    }
                    if(id<=3){
                        var back=eye.WorldToViewportPoint(gear.RearSight);
                        var tip=eye.WorldToViewportPoint(gear.FrontSight);
                        var mid=Vector2.one*.5f;
                        var area=new Vector2(eye.pixelWidth,eye.pixelHeight);
                        var nearPx=Vector2.Scale((Vector2)back-mid,area);
                        var farPx=Vector2.Scale((Vector2)tip-mid,area);
                        bool centered=!gear.ShowReticle&&back.z>eye.nearClipPlane&&tip.z>back.z&&nearPx.magnitude<=2&&
                            farPx.magnitude<=2&&(nearPx-farPx).magnitude<=2;
                        if(save)SaveIndexFrame(folder,$"Sight-{id:D2}",null);
                        Debug.Log($"SIGHT-RAIL id={id} rearPx={nearPx.magnitude:F3} frontPx={farPx.magnitude:F3} deltaPx={(nearPx-farPx).magnitude:F3} dot={gear.ShowReticle} pass={centered}");
                        if(!centered)failures++;
                        continue;
                    }
                    var gun=gear.eagle;
                    bool scope=gun.Scoped;
                    var expected=Vector2.one*.5f;
                    var optic=gun.OpticalMarks;
                    var rearMark=gun.root.TransformPoint(optic.rear);
                    var frontMark=gun.root.TransformPoint(optic.front);
                    var rear=eye.WorldToViewportPoint(rearMark);
                    var front=eye.WorldToViewportPoint(frontMark);
                    Vector2 Pixels(Vector2 mark)=>Vector2.Scale(mark-expected,new Vector2(eye.pixelWidth,eye.pixelHeight));
                    var a=Pixels(rear);var b=Pixels(front);
                    // Scoped overlays have no two mechanical landmarks.
                    // Report their visible centre separately from the prop.
                    bool ok=scope?gear.UsingScope&&gear.ScopePosition>.99f:
                        rear.z>eye.nearClipPlane&&front.z>rear.z&&a.magnitude<=2&&b.magnitude<=2&&(a-b).magnitude<=2;
                    if(!scope)ok&=probe.Report(id,eye,gun.root,expected)&&gun.OpticalTrimVisible;
                    else if(BattleRules.Has("--lens-geometry"))ok&=InspectLensPixels(id,eye);
                    if(!scope&&BattleRules.Has("--sight-window"))
                        ok&=SightWindow(id,gear,a,b);
                    if(save)SaveIndexFrame(folder,$"Sight-{id:D2}",null);
                    var drift=Pixels(expected+gun.SightDrift);
                    var target=eye.WorldToViewportPoint(gun.SightPoint);
                    float trace=Pixels(target).magnitude;
                    ok&=drift.magnitude<=.35f&&target.z>eye.nearClipPlane&&trace<=.35f;
                    if(input)ok&=CheckSightInput(id,eye,gear,dt);
                    Debug.Log($"SIGHT-PAIR id={id} scope={scope} aim={gear.Aim:F3} rearPx={(scope?-1:a.magnitude):F3} frontPx={(scope?-1:b.magnitude):F3} deltaPx={(scope?-1:(a-b).magnitude):F3} driftPx={drift.magnitude:F3} tracePx={trace:F3} pass={ok}");
                    if(!ok)++failures;
                }
            }finally{
                if(body)body.ReviewStepSeconds=null;
            }
            Debug.Log($"SIGHT-PAIR END count={count} failures={failures}");
            Application.Quit(failures==0&&count==(only==0?toys?27:24:1)?0:1);
        }

        IEnumerator ReviewHandling(string folder,bool lab){
            var argv=System.Environment.GetCommandLineArgs();
            int Option(string name,int fallback){
                int n=System.Array.IndexOf(argv,name);
                return n>=0&&n+1<argv.Length&&int.TryParse(argv[n+1],out int value)?value:fallback;
            }
            bool Has(string key)=>System.Array.IndexOf(argv,key)>=0;
            int only=Option("--weapon-slot",0);
            if(only!=0&&System.Array.IndexOf(BenchIds,only)<0){
                Debug.LogError("HANDLING Invalid slot "+only);Application.Quit(1);yield break;
            }
            player.valleyPopulation=0;player.enabled=false;
            player.rideTest=true;
            player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            var gear=player.Equipment;
            var audio=player.sound.Touch;
            audio.Trace=Has("--weapon-events");
            bool save=!Has("--weapon-bench-nopng");
            if(lab){
                // Keep the combat minimap and ammunition banner from hiding
                // the desk's weapon selector, mixer and scrub controls.
                shootingReview=true;
                var desk=gameObject.AddComponent<ValleyWeaponLab>();
                desk.Open(player,only==0?6:only);
                if(Has("--weapon-lab-check")){
                    // Permit a PCM-only timing pass. Synchronous image encoding
                    // can hold the main thread while the mixer keeps running.
                    void Capture(string name){if(save)SaveIndexFrame(folder,name,null);}
                    yield return desk.Check(Capture);
                    if(Has("--lab-quarter"))yield return desk.CompareRates(folder,Capture);
                    if(Has("--lab-recoil"))yield return desk.CompareRecoilRates(folder,Capture);
                    if(Has("--lab-service"))yield return desk.CompareReloadRates(folder,Capture);
                    if(Has("--lab-mixer"))yield return desk.CheckMixer(Capture);
                    Application.Quit(desk.CheckPassed?0:1);yield break;
                }
                while(desk)yield return null;
                yield break;
            }
            int count=0,errors=0;
            float dt=1f/Mathf.Clamp(Option("--weapon-fps",30),20,240);
            bool fast=Has("--weapon-bench-fast");
            if(Has("--series-review")){yield return ReviewSeriesArms(folder,only,save);yield break;}
            if(Has("--service-review")){yield return ReviewServiceArms(folder,only,save);yield break;}
            if(Has("--belt-review")){yield return ReviewBelts(folder,only,save);yield break;}
            if(Has("--mounted-mix")){yield return ReviewMountedMix(folder);yield break;}
            if(Has("--weapon-line")){
                yield return ReviewBoreLine(folder,only,save,Has("--weapon-line-third"),
                    Has("--line-prone"),Has("--line-crouch"),Has("--line-wall-all"));yield break;
            }
            if(Has("--weapon-vitals")){yield return ReviewVitals();yield break;}
            if(Has("--weapon-cadence")){yield return ReviewCadence();yield break;}
            if(Has("--weapon-marks")){yield return ReviewMarks(folder,only,dt,save);yield break;}
            if(Has("--weapon-readiness")){
                yield return ReviewReadiness(folder,only,dt,save,Has("--readiness-empty"),Has("--readiness-burst"));yield break;
            }
            if(Has("--weapon-mounted")){
                yield return ReviewPorts(folder,save);yield break;
            }
            if(Has("--weapon-magazines")){
                yield return ReviewMagazines(folder,only,save,Has("--magazine-third"),Has("--magazine-all-images"));yield break;
            }
            if(Has("--weapon-sights")){
                yield return ReviewViewport(Has("--sight-wide"),"sights",ReviewSights(folder,only,save));yield break;
            }
            if(Has("--weapon-toys")){
                yield return ReviewToySight(folder,only,save);yield break;
            }
            if(Has("--weapon-recoil")){
                yield return ReviewRecoil(folder,only,save,Has("--weapon-recoil-third"));yield break;
            }
            if(Has("--weapon-kick")){yield return ReviewStrikePose(folder,save);yield break;}
            if(Has("--weapon-case")){
                yield return ReviewViewport(Has("--case-wide"),"case",
                    ReviewCaseArms(folder,save,Option("--case-profile",-1),Has("--handling-flanks")));
                yield break;
            }
            if(Has("--weapon-cycle")||Has("--cycle-utility")){
                if(Has("--cycle-rabbit"))FieldUniform.Wear(FieldRole.Rabbit,player);
                if(Has("--cycle-bear"))FieldUniform.Wear(FieldRole.Bear,player);
                if(Has("--cycle-najin"))FieldUniform.Wear(FieldRole.Najin,player);
                yield return ReviewCycleAim(folder,only,save,Has("--handling-flanks"));yield break;}
            bool verify=Has("--weapon-service");
            var endFrame=new WaitForEndOfFrame();
            var ids=only!=0?new[]{only}:fast?new[]{1,6,9,12,15,19,27,33}:BenchIds;
            Debug.Log($"HANDLING START n={ids.Length} clips={audio.Loaded} dt={dt:F6}");
            bool pass=audio.Loaded==ValleyTouchAudio.SampleCount;
            foreach(int id in ids){
                FieldUniform.Wear((FieldRole)(id%3),player);
                bool melee=ValleyMelee.IsWeapon(id);
                bool gun=ValleyEagle.IsFirearm(id);
                bool scope=ValleyEquipment.IsSniper(id);
                player.BenchBegin(id);
                player.Step(dt,new ValleyPlayer.Controls{slot=id});
                for(float t=0;t<(id==5?3.3f:1.15f);t+=dt){
                    player.ReviewEndurance();
                    player.Step(dt,default);
                    if(save&&t<.155f&&t+dt>=.155f){yield return endFrame;SaveIndexFrame(folder,$"Handling-{id:D2}-draw",null);}
                }
                int before=gear.Ammo,budget=gear.Total,marks=audio.Played;
                bool valid=melee?player.CloseWeapon&&player.melee.id==id:gear.Selected==id&&gear.Visible;
                float rightGap=0,leftGap=0,maxWrist=0,bendPhase=0,leftBend=0,rightBend=0;
                int n=0;
                int worstDigit=-1,samples=0;
                float peak=0,worstPhase=0;
                void Measure(ValleyHands.Chain chain,bool left){
                    if(chain==null||!chain.GripLocked||!chain.ContactActive)return;
                    var pads=gear.FingerTargets(left);
                    if(pads==null||pads.Length<5)return;
                    for(int j=0;j<5;j++){
                        if(!chain.ReviewJoint(j,2))continue;
                        ++samples;
                        float delta=Vector3.Distance(chain.DigitPad(j),pads[j]);
                        if(delta>peak){peak=delta;worstPhase=gear.InspectPhase;worstDigit=j+(left?5:0);}
                    }
                }
                FlankView firstFlank=default,secondFlank=default;
                float minRoll=float.PositiveInfinity,maxRoll=float.NegativeInfinity;
                for(float t=0;t<ValleyEquipment.Phrase(id).length+.06f;t+=dt){
                    float prev=gear.InspectPhase;
                    player.Step(dt,new ValleyPlayer.Controls{examine=t==0});
                    if(gear.Observing)n++;
                    if(scope&&gear.Observing){
                        float poseAt=gear.InspectPhase;
                        if(poseAt>=.183f&&poseAt<=.372f)firstFlank.Read(player.view,gear,poseAt);
                        if(poseAt>=.629f&&poseAt<=.686f)secondFlank.Read(player.view,gear,poseAt);
                    }
                    if(id is 1 or 2){
                        minRoll=Mathf.Min(minRoll,gear.MagazineRoll);maxRoll=Mathf.Max(maxRoll,gear.MagazineRoll);
                    }
                    if(gun){
                        Measure(player.hands.CurrentRight,false);
                        if(gear.SupportHand.HasValue)Measure(player.hands.CurrentLeft,true);
                        rightGap=Mathf.Max(rightGap,Vector3.Distance(player.hands.CurrentRight.PalmContact,gear.MainHand.Point));
                        if(gear.SupportHand is ValleyHandContact l&&l.Weight>.99f)
                            leftGap=Mathf.Max(leftGap,Vector3.Distance(player.hands.CurrentLeft.PalmContact,l.Point));
                        float br=player.hands.CurrentRight.ReviewWristBend,bl=player.hands.CurrentLeft.ReviewWristBend;
                        if(Mathf.Max(bl,br)>maxWrist){
                            maxWrist=Mathf.Max(bl,br);bendPhase=gear.InspectPhase;
                        }
                        leftBend=Mathf.Max(leftBend,bl);rightBend=Mathf.Max(rightBend,br);
                    }
                    if(prev<.304f&&gear.InspectPhase>=.304f||prev<.662f&&gear.InspectPhase>=.662f){
                        yield return endFrame;
                        if(scope){
                            var eye=player.view;
                            var palm=eye.WorldToViewportPoint(gear.MainHand.Point);
                            var body=eye.WorldToViewportPoint(gear.WeaponRoot.position);
                            var support=player.hands.CurrentLeft;
                            var shoulder=eye.transform.InverseTransformPoint(support.MeleeShoulder(eye.transform));
                            var wrist=eye.transform.InverseTransformPoint(support.frame.position);
                            Debug.Log($"HANDLING-ORIGIN id={id} phase={gear.InspectPhase:F4} shoulder={shoulder:F4} wrist={wrist:F4} reachMm={1000*Vector3.Distance(wrist,shoulder):F2} lift={support.InspectionLift:F3}");
                            var end=eye.WorldToViewportPoint(gear.CarryEnd);
                            bool optic=gear.eagle.InspectOptic(eye,out float recess,out bool crosses);
                            bool readable=optic&&recess>eye.nearClipPlane+.012f&&
                                body.x>.035f&&body.x<.965f&&body.y>.025f&&body.y<.965f;
                            valid&=readable;
                            Debug.Log($"HANDLING-FRAME id={id} phase={gear.InspectPhase:F4} palm={palm:F3} body={body:F3} muzzle={end:F3} optic={optic} nearMm={recess*1000:F1} centre={crosses} readable={readable}");
                        }
                        if(save)SaveIndexFrame(folder,$"Handling-{id:D2}-side{(prev<.4f?1:2)}",null);
                    }
                }
                if(scope){firstFlank.Report(id,1);secondFlank.Report(id,2);}
                valid&=n>0&&!gear.Observing&&before==gear.Ammo&&budget==gear.Total&&audio.Played>marks;
                float lowest=1;bool fired=false;
                if(gun){
                    for(float t=0;t<ValleyEquipment.Phrase(id).length*.27f;t+=dt)
                        player.Step(dt,new ValleyPlayer.Controls{examine=t==0});
                    valid&=gear.Observing;
                    player.Step(dt,new ValleyPlayer.Controls{aim=true});
                    valid&=!gear.Observing;
                    for(float t=0;t<.55f;t+=dt)player.Step(dt,default);
                    if(save){yield return endFrame;SaveIndexFrame(folder,$"Handling-{id:D2}-aim",null);}
                    int spent=gear.eagle.shots;
                    player.Step(dt,new ValleyPlayer.Controls{trigger=true});
                    fired=gear.eagle.shots==spent+1;
                    valid&=fired;
                    float action=gear.eagle.kick;
                    // This bench compresses 50+ updates into a single frame.
                    // Leave a short real-time interval for the preceding
                    // muzzle particles before capturing the reload up close.
                    if(save&&Has("--handling-flanks"))yield return new WaitForSecondsRealtime(.43f);
                    for(float t=0;t<action+.11f;t+=dt){
                        player.Step(dt,default);
                        if(scope)lowest=Mathf.Min(lowest,gear.ScopePosition);
                    }
                    player.Step(dt,new ValleyPlayer.Controls{reload=true});
                    bool sampled=false;
                    int armSection=Has("--arm-section")?0:6;
                    ServicePath rightPath=default,leftPath=default;
                    for(float t=0;t<(gear.eagle.BeltFed?11:6)&&gear.Busy;t+=dt){
                        player.Step(dt,default);
                        if(scope)lowest=Mathf.Min(lowest,gear.ScopePosition);
                        if(verify&&gear.eagle.reload>0){
                            rightPath.Read(gear,player.hands.CurrentRight,false);
                            leftPath.Read(gear,player.hands.CurrentLeft,true);
                        }
                        if(id==12&&save&&gear.eagle.reload>0){
                            var fore=player.hands.CurrentRight;
                            var receiver=gear.WeaponRoot;
                            var wrist=receiver.InverseTransformPoint(fore.frame.position)*1000;
                            var elbow=receiver.InverseTransformPoint(fore.sleeveElbow)*1000;
                            if(armSection<6&&gear.eagle.reload>=.40f+.10f*armSection)
                                SaveArmSection(folder,fore,receiver,armSection++,gear.eagle.reload);
                            Debug.Log($"SERVICE-FORE id={id} phase={gear.eagle.reload:F5} wrist={wrist:F3} elbow={elbow:F3} angle={fore.ReviewWristBend:F3} lengthMm={fore.ReviewSleeveGapMm:F3}");
                        }
                        if(save&&!sampled&&gear.eagle.reload>=.5f){
                            sampled=true;yield return endFrame;SaveIndexFrame(folder,$"Handling-{id:D2}-service",null);
                            if(Has("--handling-flanks")){
                                CaptureMechanism(folder,$"Handling-{id:D2}-service",gear.WeaponRoot,id,5);
                                var chain=player.hands.CurrentRight;
                                var tips=gear.FingerTargets(false);
                                if(tips!=null&&tips.Length>=5&&chain!=null){
                                    if(gear.SupportHand is ValleyHandContact lead){
                                        var other=player.hands.CurrentLeft;
                                        float delta=Vector3.Distance(lead.Point,other.PalmContact);
                                        Debug.Log($"SERVICE-HAND id={id} held={other.GripLocked} gapMm={delta*1000:F3} bendL={other.ReviewWristBend:F2} bendR={chain.ReviewWristBend:F2} crowdMm={1000*Mathf.Max(chain.JointOverlap(),other.JointOverlap()):F3}");
                                    }
                                    for(int f=0;f<5;f++)Debug.Log($"SERVICE-TIP id={id} digit={f} locked={chain.GripLocked} contact={chain.ContactActive} deltaMm={1000*Vector3.Distance(tips[f],chain.DigitPad(f)):F3} point={gear.WeaponRoot.InverseTransformPoint(chain.DigitPad(f)):F4}");
                                }
                            }
                        }
                    }
                    if(verify){rightPath.Report(id,"R");leftPath.Report(id,"L");}
                    valid&=!gear.Busy&&gear.Ammo==before&&gear.Total==budget-1&&lowest>.92f;
                }
                if(verify&&(gun||id==1)){
                    foreach(int step in new[]{0,1,2}){
                        player.BenchBegin(id);player.Step(dt,new ValleyPlayer.Controls{slot=id});
                        for(float t=0;t<1.15f;t+=dt)player.Step(dt,default);
                        gear.BenchFill(0);
                        int total=gear.Total;
                        player.Step(dt,new ValleyPlayer.Controls{reload=true});
                        float progress=0;
                        for(float t=0;t<(ValleyEagle.IsBeltGun(id)?9:4)&&gear.Busy;t+=dt){
                            progress=gear.BenchPhase;
                            if(progress>=(step==1?(id==19?.49f:id==15?.436f:.694f):.13f))break;
                            player.Step(dt,default);
                        }
                        bool change=step==2;
                        int old=id==1?gear.Ammo:gear.eagle.ammo;
                        int other=id==6?9:6;
                        int saved=player.gadgets[0];player.gadgets[0]=other;
                        player.Step(dt,new ValleyPlayer.Controls{trigger=!change,slot=change?other:0});
                        for(float t=0;t<(ValleyEagle.IsBeltGun(id)?10:6)&&gear.Busy;t+=dt)player.Step(dt,default);
                        if(change){
                            player.Step(dt,new ValleyPlayer.Controls{slot=id});
                            for(float t=0;t<.8f;t+=dt)player.Step(dt,default);
                        }
                        player.gadgets[0]=saved;
                        bool singly=id is 1 or 12 or 13 or 14 or 15 or 19 or 28;
                        int expected=change?old:singly?step:gear.Capacity;
                        bool match=gear.Selected==id&&gear.Ammo==expected&&gear.Total==total&&!gear.Busy;
                        Debug.Log($"SERVICE id={id} case={step} ok={match} at={progress:F4} loaded={gear.Ammo}/{expected} total={gear.Total}/{total}");
                        valid&=match;
                    }
                }
                if(id is 1 or 2)Debug.Log($"DIECAST id={id} travelDeg={(maxRoll-minRoll)*Mathf.Rad2Deg:F2}");
                Debug.Log($"HANDLING id={id} ok={valid} frames={n} Lmm={leftGap*1000:F3} Rmm={rightGap*1000:F3} wrist={maxWrist:F1} bendL={leftBend:F2} bendR={rightBend:F2} bendPhase={bendPhase:F3} samples={samples} peakMm={peak*1000:F3} digit={worstDigit} phase={worstPhase:F3} shot={fired} minScope={lowest:F3} cues={audio.Played-marks}");
                count++;if(!valid)errors++;
                yield return null;
            }
            pass&=count==ids.Length&&errors==0&&audio.Missing==0;
            Debug.Log($"HANDLING END count={count} errors={errors} missing={audio.Missing} ok={pass} events={audio.Serial} steals={audio.Stolen}");
            Application.Quit(pass?0:1);
        }
    }
}