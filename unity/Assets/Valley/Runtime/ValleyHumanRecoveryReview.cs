using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // Manual update in the opt-in review keeps AI from changing the pose being compared.
        internal void ReviewRiseStep(){
            if(Fallen)RecoverFall();
            else if(Rising)AdvanceStanding(Time.deltaTime);
        }
        internal bool ReviewRiseInterrupt(int sample){
            if(!Rising)return false;
            if(sample==0)ReactToImpact(Position+Vector3.up,Vector3.forward,.5f);
            else if(sample==1)AdvanceStanding(.04f,true);
            else if(sample==2)BlastHit(Position+Vector3.up*.85f,2,2,1);
            else BilliardHit(Position+Vector3.up,Vector3.left);
            if(Rising)return false;
            return sample==3?Fallen&&Health<=0&&!patrolCollider.enabled:
                Health>0&&patrolCollider.enabled&&Mathf.Abs(patrolCollider.height-2.04f)<.001f&&
                (patrolCollider.center-Vector3.up*1.02f).sqrMagnitude<.000001f;
        }
        internal Vector3[] ReviewBoneScales(){
            var scales=new Vector3[joints.Length];
            for(int i=0;i<scales.Length;i++)scales[i]=joints[i].lossyScale;
            return scales;
        }
        internal bool ReviewRestored(Vector3[] scales,out float maxError){
            maxError=0;
            for(int i=0;i<joints.Length;i++){
                int parent=recipe.bones[i].parent;
                if(joints[i].parent!=(parent<0?body:joints[parent])||!joints[i].gameObject.activeInHierarchy)return false;
                maxError=Mathf.Max(maxError,(scales[i]-joints[i].lossyScale).magnitude);
            }
            return maxError<.0005f&&skin.rootBone==joints[0]&&!skin.updateWhenOffscreen&&patrolCollider.enabled;
        }
    }

    public sealed partial class ValleyPlayer
    {
        // One-frame physics fixture. No visible geometry, input hook or persistent
        // collider. Both capsule tests use the same world mask as the live player.
        internal bool ReviewRiseClearance(){
            var saved=risingFromFall;
            var enabledBefore=body.enabled;
            bool wet=Swimming;
            var fixture=new GameObject("Recovery overhead test (query only)");
            var roof=fixture.AddComponent<BoxCollider>();
            roof.size=new Vector3(.89f,.054f,.89f);
            bool pass=true;
            try{
                body.enabled=false;
                roof.enabled=false;
                if(!Physics.Raycast(transform.position+Vector3.up*.29f,Vector3.down,out var floor,
                    .86f,interactionMask,QueryTriggerInteraction.Ignore))return false;
                Vector3 baseAt=floor.point;
                roof.enabled=true;
                for(int i=0;i<4;i++){
                    float y=i switch {0=>1.18f,1=>.94f,2=>.65f,_=>.365f};
                    fixture.transform.position=baseAt+Vector3.up*(y+roof.size.y*.5f);
                    Physics.SyncTransforms();
                    bool possible=RecoveryFootprint(baseAt+Vector3.up*.25f,out var point,out bool flat);
                    const float r=.24f*ValleyNajin.ChildScale;
                    bool full=possible&&!Physics.CheckCapsule(point+Vector3.up*(.045f+r),
                        point+Vector3.up*(.045f+1.73f*ValleyNajin.ChildScale-r),r-.002f,interactionMask,QueryTriggerInteraction.Ignore);
                    bool ok=possible==(i!=3)&&(!possible||flat==(i==2)&&Mathf.Abs(point.y-baseAt.y)<.025f)&&full==(i==0);
                    Debug.Log($"PLAYER CEILING height={y:F3} possible={possible} prone={flat} standing={full} delta={point.y-baseAt.y:F4} pass={ok}");
                    pass&=ok;
                }
                roof.enabled=false;
                for(int i=0;i<6;i++){
                    var keys=new Controls{jump=i==0,z=i==1,aim=i==4,move=i==5?Vector2.up:Vector2.zero};
                    Swimming=i==2;
                    risingFromFall=new RiseState{active=true,follow=true,health=i==3?Health+1:Health};
                    float h=1.73f*ValleyNajin.ChildScale;
                    FollowRise(.04f,keys,ref h);
                    var ok=i<4?!RisingFromFall:RisingFromFall&&RiseCamera==(i==5)&&h<=RiseLow+.001f;
                    var label=i switch{0=>"jump",1=>"prone",2=>"swimSignal",3=>"healthDrop",4=>"aim",_=>"forward"};
                    Debug.Log($"PLAYER RISE CONTROL case={label} phase={RiseProgress:F4} camera={RiseCamera} pass={ok}");
                    pass&=ok;
                }
                return pass;
            }finally{
                roof.enabled=false;
                Destroy(fixture);
                body.enabled=enabledBefore;
                risingFromFall=saved;
                Swimming=wet;
            }
        }
    }

    public sealed partial class ValleyTape
    {
        // Compare the colour buffer from the same camera in the same frame.
        // Scope to the centre to reject moving foliage at the image boundary.
        // Collect only after recovery, when the actor hierarchy is complete.
        static int RecoveryPixels(Camera cam,Transform figure){
            var rt=cam.targetTexture;
            var area=new Rect((rt.width-384)/2,(rt.height-512)/2,384,512);
            var old=RenderTexture.active;
            var sample=new Texture2D(384,512,TextureFormat.RGBA32,false);
            var renderers=figure.GetComponentsInChildren<Renderer>();
            var saved=new bool[renderers.Length];
            for(int i=0;i<saved.Length;i++)saved[i]=renderers[i].forceRenderingOff;
            try{
                RenderTexture.active=rt;
                sample.ReadPixels(area,0,0,false);
                var before=sample.GetPixels32();
                foreach(var r in renderers)r.forceRenderingOff=true;
                cam.Render();
                RenderTexture.active=rt;
                sample.ReadPixels(area,0,0,false);
                var after=sample.GetRawTextureData<Color32>();
                int changed=0;
                for(int i=0;i<before.Length;i++){
                    var p=before[i];var q=after[i];
                    if(Mathf.Abs(p.r-q.r)+Mathf.Abs(p.g-q.g)+Mathf.Abs(p.b-q.b)>32)changed++;
                }
                return changed;
            }finally{
                RenderTexture.active=old;
                for(int i=0;i<saved.Length;i++)if(renderers[i])renderers[i].forceRenderingOff=saved[i];
                Destroy(sample);
            }
        }

        // Exercise the actual ejection/recovery pipeline for all nine wardrobe profiles.
        // No vehicle asset or weapon is needed to throw the rig in this test.
        IEnumerator ReviewPlayerRecovery(string folder,Camera cam,Vector3 start,System.Action<bool> finish){
            var hero=player.GetComponent<ValleyNajin>();
            var wait=new WaitForEndOfFrame();
            var avatar=player.GetComponent<ValleyYunmi>();
            int passed=0;
            hero.ReviewSlide=false;
            bool clearance=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--rise-obstacles")>=0;
            var controller=player.GetComponent<CharacterController>();
            for(int profile=0;profile<9;profile++){
                if(player.BicycleFall||player.Health<=0||player.Rewinding)break;
                float pitch=profile%3==0?0:profile%3==1?9:-7;
                player.Warp(start,270,pitch);
                avatar.ThirdPerson=true;
                FieldUniform.ReviewDress(profile,player);
                yield return new WaitForSeconds(.25f);
                yield return wait;
                int Take(string phase,Transform figure,Vector3 centre,bool prone){
                    var offset=prone?new Vector3(1.19f,1.54f,.36f):new Vector3(-1.76f,.32f,.42f);
                    cam.transform.SetPositionAndRotation(centre+offset,Quaternion.LookRotation(-offset));
                    // The independent observer must see the whole body. The
                    // unmodified player camera is captured as RiseView first.
                    int parts=figure==hero.FieldBody?hero.ShowMirrorParts():0;
                    try{
                        cam.Render();
                        SaveIndexFrame(folder,$"Player-Rise-{profile}-{phase}",cam.targetTexture);
                        return RecoveryPixels(cam,figure);
                    }finally{if(parts!=0)hero.RestoreMirrorParts(parts);}
                }
                int before=Take("before",hero.FieldBody,player.transform.position+Vector3.up*.52f,false);
                var launch=player.transform.forward*.58f+Vector3.up*.41f;
                player.BicycleEject(null,launch,3,"wardrobe review");
                var fall=player.BicycleFall;
                if(!fall){Debug.LogError($"PLAYER RISE failed to start profile={profile}");break;}
                if(profile%3==2)fall.Breakfall(launch);
                bool external=profile%3!=1;
                avatar.ThirdPerson=external;
                int elapsed=0,down=0,hidden=0,anchors=0;
                foreach(var skin in fall.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    if(!skin.transform.parent.name.Equals("Najin skinned fall"))continue;
                    if(skin.rootBone&&skin.rootBone.IsChildOf(fall.Hips.transform))anchors++;
                }
                bool handPass=fall.ReleasedDigits==30&&fall.PalmSkew<.001f;
                Debug.Log($"PLAYER HAND FALL profile={profile} joints={fall.ReleasedDigits} skew={fall.PalmSkew:F6} pass={handPass}");
                var lens=player.view.transform;
                Vector3 priorEye=lens.position;
                Quaternion priorTurn=lens.rotation;
                while(player.BicycleFall&&elapsed<340){
                    priorEye=lens.position;
                    priorTurn=lens.rotation;
                    yield return wait;
                    elapsed++;
                    if(player.BicycleFall){
                        if(!fall||!fall.gameObject.activeInHierarchy||!fall.Hips)hidden++;
                        else if(elapsed==8)down=Take("ground",fall.transform,(fall.Head.position+fall.Hips.position)*.5f,true);
                    }else if(!hero.BodyVisible)hidden++;
                }
                int stages=0,samples=0;
                float low=controller.height;
                float eyeStep=0,angleStep=0,jump=0,hStep=0;
                var priorPelvis=hero.LabJoints[0].position;
                var priorHeight=low;
                while(samples<64){
                    var phase=player.RiseProgress;
                    int stage=phase<.2f?0:phase<.58f?1:phase<.8f?2:3;
                    if(!hero.BodyVisible)hidden++;
                    var pelvis=hero.LabJoints[0].position;
                    jump=Mathf.Max(jump,Vector3.Distance(pelvis,priorPelvis));
                    eyeStep=Mathf.Max(eyeStep,Vector3.Distance(lens.position,priorEye));
                    angleStep=Mathf.Max(angleStep,Quaternion.Angle(lens.rotation,priorTurn));
                    hStep=Mathf.Max(hStep,Mathf.Abs(priorHeight-controller.height));
                    priorPelvis=pelvis;priorEye=lens.position;priorTurn=lens.rotation;priorHeight=controller.height;
                    if(clearance&&profile==1&&phase>.31f&&phase<.68f)
                        SaveIndexFrame(folder,$"RiseView-1-handoff-{samples:D2}",null);
                    if((stages&(1<<stage))==0){
                        stages|=1<<stage;
                        if(profile<3){
                            SaveIndexFrame(folder,$"RiseView-{profile}-{stage}",null);
                            Take("phase-"+stage,hero.FieldBody,player.transform.position+Vector3.up*.51f,false);
                        }
                    }
                    samples++;
                    if(!player.RisingFromFall)break;
                    yield return wait;
                }
                bool smooth=!player.RisingFromFall&&avatar.ThirdPerson==external&&stages==15&&samples>6&&
                    low<=.81f&&controller.height>=1.03f&&hStep<.065f&&jump<.12f&&eyeStep<.95f&&angleStep<35&&
                    Mathf.Abs(player.RisePitch-pitch)<.4f;
                Debug.Log($"PLAYER MOTION profile={profile} third={external} ticks={samples} phases={stages} height={low:F3}/{controller.height:F3} heightStep={hStep:F4} pelvis={jump:F4} eye={eyeStep:F4} angle={angleStep:F2} pitch={player.RisePitch:F2} pass={smooth}");
                avatar.ThirdPerson=true;
                yield return null;yield return wait;
                int after=hero.BodyVisible?Take("after",hero.FieldBody,player.transform.position+Vector3.up*.52f,false):0;
                bool ok=smooth&&handPass&&!player.BicycleFall&&player.Health>0&&anchors>0&&hidden==0&&
                    before>=1000&&down>=Mathf.Max(1000,before/6)&&after>=Mathf.Max(1000,before/3);
                Debug.Log($"PLAYER RISE profile={profile} frames={elapsed} hidden={hidden} hipsAnchors={anchors} pixels={before}/{down}/{after} hp={player.Health} pass={ok}");
                if(ok)passed++;
            }
            Debug.Log($"PLAYER RISE total={passed}/9 pass={passed==9}");
            bool space=!clearance||player.ReviewRiseClearance();
            finish(passed==9&&space);
        }

        // --duel-review --fall-recovery. No capture camera or sampling in a normal match.
        IEnumerator ReviewRecovery(string folder){
            var start=ValleyManifest.Point(player.world.Map.spawn);
            player.Warp(start,270);
            bool interrupt=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--rise-interrupt")>=0;
            player.GetComponent<ValleyYunmi>().ThirdPerson=true;
            player.GetComponent<ValleyNajin>().ReviewSlide=true;
            var original=Time.captureDeltaTime;
            Time.captureDeltaTime=.04f;
            yield return new WaitForSeconds(.6f);
            var cam=new GameObject("Recovery review").AddComponent<Camera>();
            cam.CopyFrom(player.view);cam.enabled=false;
            cam.nearClipPlane=.025f;cam.fieldOfView=42;
            cam.rect=new Rect(0,0,1,1);
            cam.ResetProjectionMatrix();cam.ResetWorldToCameraMatrix();cam.ResetCullingMatrix();
            var rt=RenderTexture.GetTemporary(800,800,24);
            cam.targetTexture=rt;cam.aspect=1;
            bool pass=true;
            int recovered=0;
            try{
                for(int variant=0;variant<4;variant++){
                    bool rabbit=(variant&1)!=0;
                    var rules=SchoolRules.Current;
                    var style=variant<2?null:rules.Draw(170+variant,rules.storiesThrough);
                    if(style!=null)style.rabbit=rabbit;
                    var npc=player.Facilities.CreateAnimationDemo();
                    npc.enabled=false;
                    try{
                        var at=player.transform.position+player.transform.forward*2.92f;
                        if(!npc.GroundBelow(at+Vector3.up*1.3f,4,out var hit)){pass=false;Debug.LogError("RISE no ground");break;}
                        npc.BeginPatrol(hit.point,rabbit,player.transform,1,style);
                        npc.Figure.rotation=Quaternion.LookRotation(-player.transform.forward);
                        npc.exposure=ValleyExposure.Bind(player,npc,true);
                        var scales=npc.ReviewBoneScales();
                        int baseline=0;
                        void Shot(string tag){
                            var focus=npc.Position+Vector3.up*(npc.Fallen?.08f:npc.Rising?.42f:.71f);
                            var eye=focus+npc.Figure.rotation*new Vector3(.55f,.22f,1.98f);
                            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                            cam.Render();SaveIndexFrame(folder,$"Rise-{variant}-{tag}",rt);
                            if(!npc.Fallen&&!npc.Rising){
                                int pixels=RecoveryPixels(cam,npc.Figure);
                                if(tag=="before")baseline=pixels;
                                bool visible=pixels>=1000&&pixels>=baseline/4;
                                pass&=visible;
                                Debug.Log($"RISE PIXELS variant={variant} tag={tag} changed={pixels} baseline={baseline} pass={visible}");
                            }
                        }
                        Shot("before");
                        for(int round=0;round<3;round++){
                            var launch=npc.Figure.right*(round==1?-.36f:.25f)+Vector3.up*.28f;
                            npc.BikeCrash(launch,1.5f);
                            bool entered=npc.Fallen;
                            int samples=0;
                            float peak=0;
                            bool brace=false,stand=false;
                            for(int i=0;i<220&&(npc.Fallen||npc.Rising);i++){
                                yield return null;
                                if(i==39&&round==0)Shot("down");
                                bool active=npc.Rising;
                                var previous=npc.Pelvis.position;
                                npc.ReviewRiseStep();
                                if(active){
                                    samples++;
                                    peak=Mathf.Max(peak,Vector3.Distance(previous,npc.Pelvis.position));
                                }
                                if(npc.Rising&&round==0){
                                    if(!brace&&npc.RisePhase>.27f){brace=true;Shot("brace");}
                                    if(!stand&&npc.RisePhase>.61f){stand=true;Shot("stand");}
                                }
                            }
                            bool restored=npc.ReviewRestored(scales,out var error);
                            bool ok=entered&&!npc.Fallen&&!npc.Rising&&npc.Health>0&&restored&&samples>3&&peak<.15f;
                            pass&=ok;
                            Debug.Log($"RISE variant={variant} round={round} hp={npc.Health} entered={entered} fallen={npc.Fallen} scaleError={error:F6} steps={samples} peak={peak:F4} pass={ok}");
                            Shot(round.ToString());
                            if(!ok)break;
                            recovered++;
                            yield return null;
                        }
                        if(interrupt&&pass){
                            npc.BikeCrash(Vector3.up*.22f,1.4f);
                            for(int i=0;i<220&&(npc.Fallen||npc.Rising&&npc.RisePhase<.38f);i++){
                                yield return null;
                                npc.ReviewRiseStep();
                            }
                            bool cancelled=npc.ReviewRiseInterrupt(variant);
                            pass&=cancelled;
                            string test=variant switch {0=>"hit",1=>"waterSignal",2=>"blast",_=>"death"};
                            Debug.Log($"RISE CANCEL variant={variant} case={test} pass={cancelled}");
                        }
                    }finally{npc.gameObject.SetActive(false);Destroy(npc.gameObject);}
                }
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--player-recovery")>=0)
                    yield return ReviewPlayerRecovery(folder,cam,start,ok=>pass&=ok);
            }finally{
                cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(cam.gameObject);
                Time.captureDeltaTime=original;
            }
            Debug.Log($"RISE recovered={recovered}/12 pass={pass}");
            Application.Quit(pass&&recovered==12?0:1);
        }
    }
}
