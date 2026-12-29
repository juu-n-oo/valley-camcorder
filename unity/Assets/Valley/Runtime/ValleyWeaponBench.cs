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
            clock=noticeUntil=rattleTime=swayX=swayY=0;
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
        internal static readonly int[] BenchIds={1,2,3,5,6,7,8,9,10,11,12,13,14,15,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34};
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
                Debug.Log($"COVER-ARM id={slot} mode={mode} step={step} wrist={left.frame.position:F4} elbow={left.sleeveElbow:F4} L={left.ReviewWristBend:F2} R={right.ReviewWristBend:F2}");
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
        IEnumerator ReviewCaseArms(string folder,bool save,int profile,bool flanks){
            var gear=player.Equipment;
            var tube=gear.ReviewFlagCase;
            var camera=player.view;
            var eof=new WaitForEndOfFrame();
            var start=player.transform.position;
            float yaw=player.transform.eulerAngles.y;
            const float dt=1f/30;
            int failures=0,cases=0;
            int previous=player.gadgets[0];
            foreach(int dress in profile>=0?new[]{profile}:new[]{0,1,3,6}){
                if(dress>8){failures++;break;}
                FieldUniform.ReviewDress(dress,player);
                player.Warp(start,yaw);
                player.gadgets[0]=6;
                player.BenchBegin(5);
                int initial=tube.Shots,mask=0,lost=0,pairs=0,images=0;
                float maxGap=0,maxBend=0;
                bool inspected=false,low=false,raised=false,prone=false,clear=false;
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
                bool ok=aspectMatch&&clear&&lost==0&&pairs>=100&&mask==126&&inspected&&low&&prone&&raised&&tube.Holstered&&tube.Shots==initial+1&&tube.Ammo==1;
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
                float grip=0,tip=0,steering=0,bend=0;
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
                    if(!third)bend=Mathf.Max(bend,left.ReviewWristBend);
                    if(close){
                        if(!player.CycleMelee||player.melee.id!=id)continue;
                        if(player.melee.Swinging){
                            if(n<51)primary=true;
                            else secondary=true;
                        }
                        if(n>=15){
                            grip=Mathf.Max(grip,player.melee.ReviewFinalGrip(left));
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
            foreach(int id in new[]{7,10,11,21,22,23,24,25}){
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
                    bool ok=gear.Selected==id&&fired==goal&&gear.eagle.shots==start+fired&&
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
            if(lab){
                // Keep the combat minimap and ammunition banner from hiding
                // the desk's weapon selector, mixer and scrub controls.
                shootingReview=true;
                var desk=gameObject.AddComponent<ValleyWeaponLab>();
                desk.Open(player,only==0?6:only);
                if(Has("--weapon-lab-check")){
                    yield return desk.Check(name=>SaveIndexFrame(folder,name,null));
                    if(Has("--lab-quarter"))yield return desk.CompareRates(folder,name=>SaveIndexFrame(folder,name,null));
                    if(Has("--lab-service"))yield return desk.CompareReloadRates(folder,name=>SaveIndexFrame(folder,name,null));
                    if(Has("--lab-mixer"))yield return desk.CheckMixer(name=>SaveIndexFrame(folder,name,null));
                    Application.Quit(desk.CheckPassed?0:1);yield break;
                }
                while(desk)yield return null;
                yield break;
            }
            int count=0,errors=0;
            float dt=1f/Mathf.Clamp(Option("--weapon-fps",30),20,240);
            bool fast=Has("--weapon-bench-fast");
            bool save=!Has("--weapon-bench-nopng");
            if(Has("--weapon-vitals")){yield return ReviewVitals();yield break;}
            if(Has("--weapon-cadence")){yield return ReviewCadence();yield break;}
            if(Has("--weapon-kick")){yield return ReviewStrikePose(folder,save);yield break;}
            if(Has("--weapon-case")){
                caseWidePreview=Has("--case-wide");
                try{yield return ReviewCaseArms(folder,save,Option("--case-profile",-1),Has("--handling-flanks"));}
                finally{caseWidePreview=false;}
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
            bool pass=audio.Loaded==30;
            foreach(int id in ids){
                FieldUniform.Wear((FieldRole)(id%3),player);
                bool melee=ValleyMelee.IsWeapon(id);
                bool gun=id is >=6 and <=29;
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
                float minRoll=float.PositiveInfinity,maxRoll=float.NegativeInfinity;
                for(float t=0;t<ValleyEquipment.Phrase(id).length+.06f;t+=dt){
                    float prev=gear.InspectPhase;
                    player.Step(dt,new ValleyPlayer.Controls{examine=t==0});
                    if(gear.Observing)n++;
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
                            var end=eye.WorldToViewportPoint(gear.CarryEnd);
                            bool optic=gear.eagle.InspectOptic(eye,out float recess,out bool crosses);
                            bool readable=optic&&recess>eye.nearClipPlane+.012f&&
                                body.x>.035f&&body.x<.965f&&body.y>.025f&&body.y<.965f;
                            Debug.Log($"HANDLING-FRAME id={id} phase={gear.InspectPhase:F4} palm={palm:F3} body={body:F3} muzzle={end:F3} optic={optic} nearMm={recess*1000:F1} centre={crosses} readable={readable}");
                        }
                        if(save)SaveIndexFrame(folder,$"Handling-{id:D2}-side{(prev<.4f?1:2)}",null);
                    }
                }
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
                    for(float t=0;t<6&&gear.Busy;t+=dt){
                        player.Step(dt,default);
                        if(scope)lowest=Mathf.Min(lowest,gear.ScopePosition);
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
                        for(float t=0;t<4&&gear.Busy;t+=dt){
                            progress=gear.BenchPhase;
                            if(progress>=(step==1?(id==19?.49f:id==15?.436f:.694f):.13f))break;
                            player.Step(dt,default);
                        }
                        bool change=step==2;
                        int old=id==1?gear.Ammo:gear.eagle.ammo;
                        int other=id==6?9:6;
                        int saved=player.gadgets[0];player.gadgets[0]=other;
                        player.Step(dt,new ValleyPlayer.Controls{trigger=!change,slot=change?other:0});
                        for(float t=0;t<6&&gear.Busy;t+=dt)player.Step(dt,default);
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