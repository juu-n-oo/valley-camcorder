using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyEquipment
    {
        // Compare the small feed solver with full-rate free flight. These are
        // simulated game-space planes, not a prediction of later collisions.
        static float ToyPlaneError(Vector3 start,Vector3 spot,Vector3 v,float drag){
            var target=spot-start;
            float span=target.magnitude;
            Vector3 direction=target.normalized,point=Vector3.zero;
            for(int tick=0;tick<240;tick++){
                var step=ValleyFlight.Step(ref v,ValleyFlight.MaxStep,drag,Vector3.zero);
                float left=span-Vector3.Dot(point,direction);
                float along=Vector3.Dot(step,direction);
                if(left<=along&&along>0)
                    return 1000*Vector3.Distance(target,point+step*(left/along));
                point+=step;
            }
            return float.PositiveInfinity;
        }

        internal float ReviewTurn=>Current.roll*Mathf.Rad2Deg;
        internal Transform ReviewCard=>Current.shell[0].Find("Moulded marks and paper trim");
        internal bool ReviewToyPlane(){
            var model=Current.model;
            float lip=1000*Vector3.Distance(LastMuzzle,Current.railCar.position);
            float tangent=Vector3.Angle(LastLaunch,Current.railCar.forward);
            float live=toySurface&&!nearObstruction.HasValue?
                ToyPlaneError(LastMuzzle,toyMark,LastLaunch*model.speed,model.drag):-1;
            bool ok=lip<1&&tangent<.03f;
            Debug.Log($"TOY-PATH id={Selected} lipMm={lip:F4} tangent={tangent:F5} scenePlaneMm={live:F3} near={nearObstruction.HasValue} pass={ok}");
            foreach(float range in new float[]{3,10,20,model.reach}){
                var mark=sightRay.GetPoint(range);
                var point=ToyLead(LastMuzzle,mark,model.speed,model.drag);
                var launch=(point-LastMuzzle).normalized*model.speed;
                float corrected=ToyPlaneError(LastMuzzle,mark,launch,model.drag);
                float straight=ToyPlaneError(LastMuzzle,mark,ReviewRailAxis*model.speed,model.drag);
                bool aligned=corrected<10;
                ok&=aligned;
                Debug.Log($"TOY-PLANE id={Selected} rangeM={range:F1} straightMm={straight:F2} freeMm={corrected:F3} pass={aligned}");
            }
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        // Paired side view of the active hand and the same handle, in the
        // same frame as the ordinary first-person capture.
        void ToyHandView(string folder,string label,bool support,bool thumb=false){
            var gear=player.Equipment;
            var chain=support?player.hands.CurrentLeft:player.hands.CurrentRight;
            var aim=thumb?chain.DigitPad(4):Vector3.Lerp(chain.frame.position,chain.PalmContact,.73f);
            var cam=new GameObject("Toy grip detail").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(720,540,24);
            try{
                var gun=gear.WeaponRoot;
                var off=thumb?-gun.right*.184f-gun.up*.039f-gun.forward*.108f:
                    gun.right*(support?-.234f:.234f)-gun.up*.054f+gun.forward*.184f;
                cam.CopyFrom(player.view);
                cam.enabled=false;cam.useOcclusionCulling=false;cam.targetTexture=target;
                cam.rect=new Rect(0,0,1,1);cam.aspect=4f/3;cam.nearClipPlane=.006f;
                cam.fieldOfView=39;cam.ResetProjectionMatrix();
                cam.transform.SetPositionAndRotation(aim+off,Quaternion.LookRotation(-off,gun.up));
                cam.Render();
                SaveIndexFrame(folder,label+(thumb?"-thumb":support?"-left":"-right"),target);
            }finally{
                cam.targetTexture=null;
                RenderTexture.ReleaseTemporary(target);
                Destroy(cam.gameObject);
            }
        }

        // The old pad residual measured how closely the hand reached its
        // target, even if that target was in mid-air. Sample against the
        // actual posed toy shell and button faces as an independent check.
        static void ToyPadSurface(int id,string phase,bool support,ValleyHands.Chain hand,Transform prop,bool cassette=false){
            var tips=new Vector3[5];
            var distance=new float[5];
            for(int k=0;k<5;k++){
                tips[k]=hand.DigitPad(k);
                distance[k]=float.PositiveInfinity;
            }
            static float Edge(Vector3 offset,Vector3 segment){
                float f=Mathf.Clamp01(Vector3.Dot(offset,segment)/Mathf.Max(1e-18f,segment.sqrMagnitude));
                return (offset-segment*f).sqrMagnitude;
            }
            int surfaces=0,missing=0;
            var verts=new System.Collections.Generic.List<Vector3>();
            var faces=new System.Collections.Generic.List<int>();
            foreach(var part in prop.GetComponentsInChildren<MeshFilter>()){
                if(part.name!=(cassette?"Cartridge part":"Launcher part"))continue;
                var mesh=part.sharedMesh;
                if(!mesh||!mesh.isReadable){missing++;continue;}
                ++surfaces;
                var matrix=part.transform.localToWorldMatrix;
                mesh.GetVertices(verts);
                for(int i=0;i<verts.Count;i++)verts[i]=matrix.MultiplyPoint3x4(verts[i]);
                mesh.GetTriangles(faces,0);
                for(int i=0;i<faces.Count;i+=3){
                    var a=verts[faces[i]];var b=verts[faces[i+1]];var c=verts[faces[i+2]];
                    var ab=b-a;var bc=c-b;var ca=a-c;
                    var normal=Vector3.Cross(ab,-ca);
                    float area=normal.sqrMagnitude;
                    if(area<=1e-21f)continue;
                    for(int k=0;k<5;k++){
                        var p=tips[k];
                        var ap=p-a;
                        float d=Vector3.Dot(ap,normal);
                        float sq=d*d/area;
                        if(sq>=distance[k])continue;
                        if(Vector3.Dot(Vector3.Cross(ab,ap),normal)<0||
                           Vector3.Dot(Vector3.Cross(bc,p-b),normal)<0||
                           Vector3.Dot(Vector3.Cross(ca,p-c),normal)<0)
                            sq=Mathf.Min(Edge(ap,ab),Mathf.Min(Edge(p-b,bc),Edge(p-c,ca)));
                        distance[k]=Mathf.Min(distance[k],sq);
                    }
                }
            }
            float Mm(int k)=>1000*Mathf.Sqrt(distance[k]);
            string label=cassette?"MAG-SURFACE":"TOY-SURFACE";
            Debug.Log($"{label} id={id} pose={phase} left={support} count={surfaces} unreadable={missing} indexMm={Mm(0):F3} middleMm={Mm(1):F3} ringMm={Mm(2):F3} littleMm={Mm(3):F3} thumbMm={Mm(4):F3}");
        }

        bool ToyHandReadout(int id,string phase,bool support){
            var gear=player.Equipment;
            var hand=support?player.hands.CurrentLeft:player.hands.CurrentRight;
            var contact=support?gear.SupportHand:(ValleyHandContact?)gear.MainHand;
            if(!contact.HasValue||!contact.Value.Anchored)return support&&id==2;
            var targets=gear.FingerTargets(support);
            if(targets==null||targets.Length!=5)return false;
            if(phase is "hip" or "aim" or "home" or "card" or "flip")ToyPadSurface(id,phase,support,hand,gear.WeaponRoot);
            var point=contact.Value.Point;
            var grip=player.view.WorldToViewportPoint(point);
            float palm=1000*hand.PalmError.magnitude;
            float anchor=1000*Vector3.Distance(hand.PalmContact,point);
            float peak=0;int worst=0;
            for(int i=0;i<5;i++){
                float miss=1000*Vector3.Distance(hand.DigitPad(i),targets[i]);
                if(miss>peak){peak=miss;worst=i;}
            }
            float index=1000*Vector3.Distance(hand.DigitPad(0),targets[0]);
            float thumb=1000*Vector3.Distance(hand.DigitPad(4),targets[4]);
            float wrist=hand.ReviewWristBend,seam=hand.ReviewSleeveGapMm;
            float crowd=1000*hand.JointOverlap();
            // Separate a target outside the hand's reach from a finger that
            // could reach it but stops against a neighbour.
            var baseJoint=hand.ReviewBone(worst,0);
            var knuckle=hand.ReviewBone(worst,1);
            var distal=hand.ReviewBone(worst,2);
            float span=Vector3.Distance(baseJoint,knuckle)+Vector3.Distance(knuckle,distal)
                +Vector3.Distance(distal,hand.DigitPad(worst));
            float beyond=1000*Mathf.Max(0,Vector3.Distance(baseJoint,targets[worst])-span);
            bool ok=hand.ContactActive&&hand.GripLocked&&wrist>=0&&wrist<45&&seam>=0&&seam<1&&palm<5&&peak<15;
            Debug.Log($"TOY-HAND id={id} pose={phase} left={support} wrist={wrist:F3} sleeveMm={seam:F3} palmMm={palm:F3} mountMm={anchor:F3} worst={worst} tipMm={peak:F3} indexMm={index:F3} thumbMm={thumb:F3} crowdMm={crowd:F3} beyondMm={beyond:F3} refitMm={hand.FrontGripGainMm:F3} x={grip.x:F3} y={grip.y:F3} pass={ok}");
            return ok;
        }

        IEnumerator ReviewToySight(string folder,int only,bool save){
            var gear=player.Equipment;
            var body=player.GetComponent<ValleyNajin>();
            var camera=player.view;
            var frame=new WaitForEndOfFrame();
            const float dt=1f/60;
            int count=0,failed=0;
            if(body)body.ReviewStepSeconds=dt;
            try{
                bool inspect=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--toy-inspect")>=0;
                for(int id=1;id<=3;id++){
                    if(only!=0&&id!=only)continue;
                    player.BenchBegin(id);
                    player.Step(dt,new ValleyPlayer.Controls{slot=id});
                    for(int n=1;n<88;n++)player.Step(dt,default);
                    gear.BenchFill(gear.Capacity);
                    bool ok=gear.Visible&&gear.Selected==id&&!gear.Busy;
                    IEnumerator Snapshot(string phase,bool side,bool checkHands,bool sight){
                        yield return frame;
                        var label=$"Toy-{id:D2}-{phase}";
                        if(checkHands){
                            ok&=ToyHandReadout(id,phase,false);
                            if(id!=2)ok&=ToyHandReadout(id,phase,true);
                        }
                        if(sight){
                            var rear=camera.WorldToViewportPoint(gear.RearSight);
                            var front=camera.WorldToViewportPoint(gear.FrontSight);
                            float Pixels(Vector3 p)=>new Vector2((p.x-.5f)*camera.pixelWidth,(p.y-.5f)*camera.pixelHeight).magnitude;
                            float near=Pixels(rear),far=Pixels(front);
                            float marker=Vector2.Scale(gear.ReticleOffset,new Vector2(camera.pixelWidth,camera.pixelHeight)).magnitude;
                            bool aligned=rear.z>camera.nearClipPlane&&front.z>rear.z&&
                                near<1&&far<1&&marker<1;
                            ok&=aligned;
                            if(phase=="aim")aligned&=new SightScreen().Report(id,camera,gear.WeaponRoot,Vector2.one*.5f+gear.ReticleOffset);
                            Debug.Log($"TOY-AIM id={id} pose={phase} nearPx={near:F4} farPx={far:F4} markerPx={marker:F4} pass={aligned}");
                        }
                        if(save){
                            SaveIndexFrame(folder,label,null);
                            if(side){
                                ToyHandView(folder,label,false);
                                if(phase is "hip" or "aim" or "card")ToyHandView(folder,label,false,true);
                                if(id!=2)ToyHandView(folder,label,true);
                            }
                        }
                        yield return null;
                        body?.RestoreDisplay();
                    }
                    yield return Snapshot("hip",true,true,false);
                    if(inspect){
                        int loaded=gear.Ammo,total=gear.Total,discharged=gear.Shots;
                        var card=gear.ReviewCard;
                        var plate=card?card.GetComponent<MeshFilter>():null;
                        bool trim=plate&&plate.sharedMesh&&plate.sharedMesh.name==$"ValleyMesh-{id}-12";
                        var face=id==1?new Vector3(-.068f,.015f,.142f):id==2?
                            new Vector3(-.0745f,.011f,.539f):new Vector3(-.0685f,.067f,.785f);
                        float lo=float.PositiveInfinity,hi=float.NegativeInfinity,best=-1,bestPhase=0;
                        string sound="-";
                        int pictures=0;
                        for(int n=0;n<324;n++){
                            player.Step(dt,new ValleyPlayer.Controls{examine=n==0});
                            if(!gear.Observing)break;
                            float phase=gear.InspectPhase;
                            lo=Mathf.Min(lo,gear.ReviewTurn);hi=Mathf.Max(hi,gear.ReviewTurn);
                            if(trim){
                                var label=card.TransformPoint(face);
                                var screen=camera.WorldToViewportPoint(label);
                                var direction=(camera.transform.position-label).normalized;
                                float facing=Vector3.Dot(direction,-card.right);
                                if(screen.z>camera.nearClipPlane&&screen.x>.03f&&screen.x<.97f&&
                                    screen.y>.03f&&screen.y<.97f&&facing>best){best=facing;bestPhase=phase;}
                            }
                            if(phase>=.57f&&sound=="-")sound=player.sound.Touch.Sample(6);
                            if(pictures==0&&phase>=.216f){yield return Snapshot("card",true,true,false);pictures++;}
                            if(pictures==1&&phase>=.495f){yield return Snapshot("turn",false,false,false);pictures++;}
                            if(pictures==2&&phase>=.70f){yield return Snapshot("flip",false,true,false);pictures++;}
                        }
                        string expected=id==1?"TouchAxles":id==2?"TouchRunner":"TouchMarbles";
                        bool intact=loaded==gear.Ammo&&total==gear.Total&&discharged==gear.Shots;
                        bool read=trim&&pictures==3&&intact&&!gear.Observing&&hi-lo>.5f&&
                            (sound==expected+"0"||sound==expected+"1");
                        Debug.Log($"TOY-CARD id={id} trim={trim} frames={pictures} facing={best:F3} phase={bestPhase:F3} rollDeg={hi-lo:F2} clip={sound} intact={intact} pass={read}");
                        ok&=read;
                        for(int n=0;n<18;n++)player.Step(dt,default);
                    }
                    for(int n=0;n<46;n++){
                        player.Step(dt,new ValleyPlayer.Controls{aim=n==0});
                        if(n==2)yield return Snapshot("rise",false,false,false);
                    }
                    yield return Snapshot("aim",true,true,true);
                    int shots=gear.Shots,ammo=gear.Ammo;
                    bool fed=false;
                    var hand=player.hands.CurrentRight;
                    var local=gear.WeaponRoot;
                    Vector3 InGrip(Vector3 point)=>Quaternion.Inverse(local.rotation)*(point-local.position);
                    Vector3 pad=InGrip(hand.DigitPad(0)),goal=InGrip(gear.FingerTargets(false)[0]);
                    float travel=0,reach=0,miss=0;
                    int touching=0;
                    for(int n=0;n<80&&gear.Shots==shots;n++){
                        player.Step(dt,new ValleyPlayer.Controls{trigger=n==0});
                        fed|=gear.CarOnTrack;
                        var tip=InGrip(hand.DigitPad(0));
                        var next=InGrip(gear.FingerTargets(false)[0]);
                        travel=Mathf.Max(travel,1000*Vector3.Distance(tip,pad));
                        reach=Mathf.Max(reach,1000*Vector3.Distance(goal,next));
                        miss=Mathf.Max(miss,1000*Vector3.Distance(tip,next));
                        pad=tip;goal=next;
                        if(gear.Trigger>.99f)touching++;
                    }
                    Debug.Log($"TOY-TRIGGER id={id} stepMm={travel:F3} requestMm={reach:F3} tipMm={miss:F3} touching={touching}");
                    ok&=gear.Shots==shots+1&&gear.Ammo==ammo-1&&fed&&!gear.CarOnTrack&&touching>0;
                    if(gear.Shots==shots+1)ok&=gear.ReviewToyPlane();
                    yield return Snapshot("exit",false,true,true);
                    for(int n=1;n<=60;n++){
                        player.Step(dt,default);
                        if(n==2)yield return Snapshot("lift",false,true,true);
                    }
                    yield return Snapshot("home",false,true,true);
                    player.Step(dt,new ValleyPlayer.Controls{aim=true});
                    for(int n=1;n<54;n++)player.Step(dt,default);
                    ok&=gear.Aim<.01f&&gear.motion.Rotation.sqrMagnitude<1e-5f;
                    if(!ok)failed++;
                    count++;
                    Debug.Log($"TOY-REVIEW id={id} shots={gear.Shots-shots} pass={ok}");
                }
            }finally{
                if(body)body.ReviewStepSeconds=null;
            }
            Debug.Log($"TOY-REVIEW END count={count} failures={failed}");
            Application.Quit(failed==0&&count==(only==0?3:1)?0:1);
        }
    }
}
