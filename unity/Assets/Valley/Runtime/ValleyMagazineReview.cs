using System;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    // Data is read from the moving mesh and the stationary split, never from
    // the predicted FeedPose curve. All distances below are in prop space.
    internal readonly struct ValleyMagazineRead
    {
        internal readonly Transform receiver,frame;
        internal readonly Vector3 seam;
        internal readonly float phase,gap,drift,tilt,seat,depth,edge;
        internal readonly bool docked,returning,present,correct,held;
        internal ValleyMagazineRead(Transform receiver,Transform frame,Vector3 seam,
            Vector3 axis,Vector3 delta,Quaternion turn,float depth,float exposed,float edge,
            float phase,bool returning,bool docked,bool present,bool correct,bool held){
            this.receiver=receiver;this.frame=frame;this.seam=seam;
            this.depth=depth;this.phase=phase;this.returning=returning;
            this.docked=docked;this.present=present;this.correct=correct;this.held=held;
            gap=Vector3.Dot(delta,axis)/axis.sqrMagnitude;
            drift=(delta-gap*axis).magnitude;
            tilt=2*Mathf.Rad2Deg*Mathf.Atan2(new Vector3(turn.x,turn.y,turn.z).magnitude,Mathf.Abs(turn.w));
            seat=Mathf.Max(delta.magnitude,exposed);
            this.edge=edge;
        }
        internal bool AtMouth=>present&&edge<=.003f;
        internal bool Registered=>correct&&(!docked||!present||seat<.00010f&&tilt<.10f)
            &&(!AtMouth||drift<.00020f&&tilt<.20f&&gap>=-.00010f);
    }

    internal sealed partial class ValleyEagle
    {
        internal ValleyMagazineRead ReadMagazine(){
            if(!mag||!visibleBase)return default;
            var body=visibleBase.GetComponent<MeshRenderer>();
            if(!body)return default;
            var bounds=body.localBounds;
            var seam=bounds.center;
            var insert=insertView?insertView.localBounds:bounds;
            seam.y=field==18?.0214f:bounds.max.y;
            if(insertView){
                seam.x=insert.center.x;
                seam.z=insert.center.z-InsetSlope(WeaponId)*(insert.center.y-seam.y);
            }
            if(field==FFAR)seam=new Vector3(0,.000233f,Spec.well);
            if(field==G11)seam=new Vector3(0,.113f,.1155f);
            if(ServiceGun){
                // Measured centre of each slanted collar, independent of insert height.
                float y=field switch{FN2000=>-.029071f,SCAR=>-.018747f,MP7=>-.055697f,_=>-.012534f};
                seam=new Vector3(0,y,Spec.well);
            }
            float depth=field==G11?seam.z-insert.min.z:insert.max.y-seam.y;
            var q=mag.localRotation*visibleBase.localRotation;
            var d=mag.localPosition+mag.localRotation*visibleBase.localPosition;
            Vector3 Move(Vector3 point)=>d+q*point-point;
            var bottom=bounds.center;bottom.y=bounds.min.y;
            var lip=field==G11?seam-Vector3.forward*depth:seam+new Vector3(0,depth,depth*InsetSlope(WeaponId));
            var top=Move(lip);
            var row=Quaternion.Inverse(q)*Vector3.up;
            var edge=d.y+Vector3.Dot(insert.center,row)+
                Mathf.Abs(row.x)*insert.extents.x+Mathf.Abs(row.y)*insert.extents.y+Mathf.Abs(row.z)*insert.extents.z;
            float t=lastPhase;
            bool locked=t<=UnlatchAt(WeaponId)||t>=SeatAt(WeaponId);
            bool visible=body.enabled&&!body.forceRenderingOff&&visibleBase.gameObject.activeSelf&&mag.gameObject.activeSelf;
            bool registered=visible&&Mathf.Abs(depth-InsetDepth(WeaponId))<.0001f;
            if(field is 20 or 25){
                // Neither a fitted insert alone nor a body piece travelling
                // with the hand is sufficient. Check both painted sections.
                registered&=splitInsert&&fixedCollar&&fixedCollar.parent==root&&
                    fixedCollar.localPosition.sqrMagnitude<1e-10f&&
                    Quaternion.Angle(fixedCollar.localRotation,Quaternion.identity)<.01f&&
                    fixedCollar.gameObject.activeSelf&&visibleBase.parent==mag&&
                    insertView&&insertView.GetComponent<MeshFilter>().sharedMesh==splitInsert;
                if(allDetail&&!noDetail&&!npc)registered&=HasCloseMesh;
                if(HasCloseMesh){
                    bool Matches(Transform part,string suffix)=>part&&part.TryGetComponent<MeshFilter>(out var filter)
                        &&filter.sharedMesh&&filter.sharedMesh==Master(highSeams,closeName+suffix);
                    registered&=Matches(fixedCollar,"_Fixed")&&Matches(fixedCollar.Find("Recess"),"_Inside")
                        &&Matches(visibleBase,"_Box")&&Matches(visibleBase.Find("Recess Clip"),"_Floor");
                }
            }
            if(field!=18){
                var former=mag.Find("Mag");
                registered&=insertView&&insertView.forceRenderingOff==locked&&insertView.enabled&&
                    insertView.transform.parent==visibleBase&&insertView.transform.localPosition.sqrMagnitude<1e-10f&&
                    (!former||former.GetComponent<MeshRenderer>().forceRenderingOff);
            }
            if(field==G11){
                // The top carrier slides out forwards. Test the narrow tongue at
                // the rear of the channel, before the grip lifts to clear the rails.
                return new ValleyMagazineRead(root,visibleBase,seam,Vector3.forward,top,q,depth,
                    Move(bottom).magnitude,top.z-depth,t,t>.49f,locked,visible,registered,
                    t>=UnlatchAt(field)+.008f&&t<SeatAt(field)-.003f);
            }
            return new ValleyMagazineRead(root,visibleBase,seam,new Vector3(0,-1,-InsetSlope(WeaponId)),top,q,depth,
                Move(bottom).magnitude,seam.y-edge,t,t>.49f,locked,visible,registered,
                t>=UnlatchAt(WeaponId)+.008f&&t<SeatAt(WeaponId)-.003f&&!FreeHandOff);
        }
    }

    public sealed partial class ValleyEquipment
    {
        internal int ReviewMagazineStock{
            get{
                if(eagleSelected)return eagle.ammo+eagle.reserve;
                int count=Current.loaded.Count;
                foreach(var spare in Current.spares)count+=spare.Count;
                return count;
            }
        }
        // Read the physical parts, independently of the animation socket.
        // The green cassette has a moulded shoe. The clear cylinder overlaps
        // an annular seat. Their exposed outer faces must remain visible.
        internal sealed class RailSurvey {
            readonly bool side;
            readonly Transform root,mouth,lip;
            readonly Bounds receiver,carrier;
            readonly bool acquired;
            float drift,offAxis,smallestBorder=float.PositiveInfinity,fitMin=float.PositiveInfinity,fitMax=float.NegativeInfinity;
            int samples,seated,shown;
            static bool Surface(Transform part,int expected,bool nose,out Bounds bounds){
                bounds=default;
                if(!part||!part.TryGetComponent<MeshFilter>(out var filter))return false;
                var mesh=filter.sharedMesh;
                if(!mesh||!mesh.name.StartsWith("ValleyMesh-"+expected+"-",StringComparison.Ordinal))return false;
                if(!nose){bounds=mesh.bounds;return bounds.size.sqrMagnitude>1e-7f;}
                // A small cross-section at the front detent, clear of the
                // handle and moving roller. Do not measure the outer receiver.
                if(!mesh.isReadable)return false;
                int count=0;
                foreach(var p in mesh.vertices){
                    if(p.z<=.405f||p.z>=.448f||p.y>=-.042f||p.y<=-.0715f)continue;
                    if(count++==0)bounds=new Bounds(p,Vector3.zero);
                    else bounds.Encapsulate(p);
                }
                return count>4&&bounds.size.x>.15f;
            }
            internal RailSurvey(bool side,Transform root,Transform mouth,Transform lip){
                this.side=side;this.root=root;this.mouth=mouth;this.lip=lip;
                acquired=Surface(mouth,side?23:35,side,out receiver)&&
                    Surface(lip,side?29:43,false,out carrier);
            }
            Bounds InReceiver(Transform part,Bounds bounds){
                // Compose the two local transforms instead of subtracting
                // world positions near the far corner of the map.
                var m=Matrix4x4.identity;
                for(var t=part;t&&t!=root;t=t.parent)
                    m=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*m;
                var e=bounds.extents;
                var box=new Bounds(m.MultiplyPoint3x4(bounds.center),Vector3.zero);
                for(int i=0;i<8;i++)box.Encapsulate(m.MultiplyPoint3x4(bounds.center+
                    new Vector3((i&1)==0?-e.x:e.x,(i&2)==0?-e.y:e.y,(i&4)==0?-e.z:e.z)));
                return box;
            }
            internal void Sample(ValleyMagazineRead read,bool visible=false){
                if(!acquired||!read.present||!read.docked&&!read.AtMouth&&!visible)return;
                var seat=InReceiver(mouth,receiver);
                var moving=InReceiver(lip,carrier);
                ++samples;
                if(visible)++shown;
                // At rest the front edge ends 1 mm shy of the button centre.
                // The tube is concentric and enters the ring from below.
                var center=moving.center-seat.center;
                float transverse=side?Vector2.Distance(new Vector2(moving.min.y,moving.max.z),
                    new Vector2(seat.max.y,seat.center.z-.001f)):
                    new Vector2(center.x,center.z).magnitude;
                drift=Mathf.Max(drift,transverse);
                if(!read.docked)return;
                ++seated;
                float border=seat.extents.x-moving.extents.x-Mathf.Abs(center.x);
                smallestBorder=Mathf.Min(smallestBorder,border);
                offAxis=Mathf.Max(offAxis,Mathf.Abs(center.x));
                float fit=side?seat.center.z-moving.max.z:moving.max.y-seat.min.y;
                fitMin=Mathf.Min(fitMin,fit);fitMax=Mathf.Max(fitMax,fit);
            }
            internal bool Report(string tag){
                float nominal=side?.001f:.017f;
                bool ok=acquired&&seated>0&&samples>seated&&shown==4&&drift<.00020f&&
                    offAxis<.00010f&&smallestBorder>.001f&&
                    Mathf.Abs(fitMin-nominal)<.00020f&&Mathf.Abs(fitMax-nominal)<.00020f;
                Debug.Log($"MAG-RAIL tag={tag} side={side} geometry={acquired} samples={samples} locked={seated} shown={shown} transverseMm={drift*1000:F4} centerMm={offAxis*1000:F4} borderMm={smallestBorder*1000:F3} fitMm={fitMin*1000:F3}/{fitMax*1000:F3} pass={ok}");
                return ok;
            }
        }
        internal RailSurvey MeasureToyRails()=>new(selected==Pistol,Current.root,
            Current.shell[selected==Pistol?0:1],Current.cart[selected==Pistol?0:2]);

        internal ValleyMagazineRead MagazineRead(){
            if(eagleSelected)return eagle.ReadMagazine();
            if(flagSelected||selected==Rifle)return default;
            var gear=Current;
            var socket=gear.hip.At(0,CartridgePose);
            var tube=gear.magazine;
            var axis=selected==Pistol?Vector3.left:Vector3.down;
            bool moving=action!=null&&(Action=="inspect"||incoming!=null);
            bool willSeat=moving&&actionTime>=action.duration*.5f;
            bool locked=!moving||actionTime<=MarkTime("release")||actionTime>=MarkTime(Action=="inspect"?"seat":"mount");
            var travel=tube.localPosition-socket.at;
            var turn=tube.localRotation*Quaternion.Inverse(socket.turn);
            bool exists=tube.gameObject.activeSelf;
            // The authored side cassette briefly disappears INSIDE the
            // pocket during the handoff. Check its actual scale curve there.
            // At the socket we always require full size, even on the latch tick.
            float size=locked?socket.scale:action.At(actionTime,CartridgePose).scale;
            bool expected=size>.001f&&((moving&&incoming!=null&&actionTime>=PocketTime())||!gear.loaded.removed);
            float depth=selected==Pistol?.148f:.050f;
            var lower=selected==Pistol?Vector3.forward*.21f:Vector3.down*1.06f;
            float foot=(travel+turn*lower-lower).magnitude;
            // Exclude the distant inspection arc. Only a cassette on the
            // side rail or within the housing's projected radius can enter.
            float radial=Vector3.ProjectOnPlane(travel,axis).magnitude;
            float edge=Vector3.Dot(travel,axis)-depth;
            if(radial>(selected==Pistol?.051f:.081f))edge=radial;
            var seam=socket.at+axis*(selected==Pistol?.073f:.016f);
            return new ValleyMagazineRead(gear.root,tube,seam,axis,travel,turn,depth,foot,edge,BenchPhase,
                willSeat,locked,exists,expected==exists&&(!exists||Mathf.Abs(tube.localScale.x-size)<.0001f),CartridgeClasp>.98f);
        }
    }

    public sealed partial class ValleyTape
    {

        // Nearest points measured on the ORIGINAL exposed triangles, in mm.
        // Imported FBX meshes lack CPU data in a player. These independent
        // surface samples keep the test tied to the art. The short heel on
        // slots 6 and 9 leaves the last one/two fingers curled underneath.
        static float[] MagazinePads(int id)=>id switch{
            6=>new float[]{6.21f,-67.77f,7.08f,13.77f,-73.37f,5.69f,7.7f,-77.77f,8.64f,0,0,0,-16.91f,-66.35f,-39.28f},
            7=>new float[]{8.12f,-45.57f,-6.02f,8.12f,-59.74f,-10.89f,8.15f,-73.7f,-15.87f,7.9f,-81.65f,-25.69f,-8.13f,-44.68f,-38.87f},
            9=>new float[]{13.13f,-59.44f,-32.14f,12.42f,-64.43f,-30.91f,0,0,0,0,0,0,-11.45f,-61.32f,-63.82f},
            10=>new float[]{6.37f,-84.81f,12.71f,5.68f,-99.96f,13.41f,5.62f,-116.51f,13.58f,5.85f,-131.44f,13.4f,-8.54f,-85.84f,-25},
            11=>new float[]{6.36f,-95.53f,-4.04f,8.26f,-108.35f,-4.01f,8.55f,-123.12f,-3.95f,7.63f,-137.8f,-3.72f,-20.5f,-97.42f,-38.04f},
            18=>new float[]{1.21f,-39.24f,143.81f,2.09f,-55.05f,146.15f,1.38f,-68.57f,148.56f,2.35f,-79.5f,150.9f,-14,-44.37f,98.86f},
            20=>new float[]{7.13f,-32.46f,128.28f,7.15f,-47.26f,128.29f,7.15f,-62.23f,128.29f,7.05f,-77.37f,128.25f,-14.73f,-39.35f,86.66f},
            21=>new float[]{3.19f,-50.02f,150.06f,-1.12f,-67.14f,149.57f,-1.4f,-79.4f,156.89f,-2.81f,-88.03f,144.95f,-1.67f,-45.23f,116.71f},
            22=>new float[]{-14.76f,-33.56f,151.71f,-15.32f,-52.55f,148.4f,-15.22f,-62.92f,154.03f,-15.61f,-73.45f,141.76f,-13.47f,-34.28f,105.76f},
            23=>new float[]{-22.64f,-47.83f,158.26f,-22.93f,-58.91f,156.91f,-22.88f,-70.38f,152.34f,-22.97f,-83.82f,147.8f,-22.99f,-38.09f,117.23f},
            24=>new float[]{-13.51f,-38.01f,167.9f,-12.47f,-57.36f,165.93f,-13.84f,-68.54f,170.82f,-13.93f,-76.04f,158.85f,-13.52f,-41.61f,126.06f},
            25=>new float[]{1.77f,-111.24f,-105.85f,2.97f,-126.02f,-105.25f,4.02f,-141.09f,-104.63f,0,-158.92f,-103.46f,-1.21f,-123.48f,-132.37f},
            26=>new float[]{-31.77f,-4.63f,140.31f,-31.73f,-9.37f,144.68f,-31.28f,-14.44f,148.5f,-20.37f,-36.73f,150.55f,-32.05f,-8.96f,88.94f},
            27=>new float[]{-17.59f,-33.9f,156.17f,-17.54f,-44.68f,150.45f,-17.47f,-59.29f,144.6f,-17.56f,-72.11f,137.69f,-17.67f,-27.4f,105.15f},
            29=>new float[]{-15.71f,-21.26f,150.09f,-15.62f,-33.26f,145.37f,-15.58f,-47.57f,142.17f,-14.85f,-61.08f,132.64f,-16,-14.37f,97.14f},
            ValleyEagle.FN2000=>new float[]{3f,-53.98f,-96.92f,2f,-68.09f,-93.38f,1f,-81.97f,-89.86f,-0.01f,-94.5f,-91.66f,-8.64f,-56f,-147f},
            ValleyEagle.SCAR=>new float[]{1f,-52.99f,169.57f,0f,-67f,169f,-1f,-81f,167.97f,-2f,-92.97f,165.99f,-14.41f,-55f,85.01f},
            ValleyEagle.MP7=>new float[]{5f,-80.02f,28.93f,4f,-93.91f,32.39f,3f,-107.91f,36.29f,2.01f,-122.08f,40.76f,-11.73f,-82f,-16f},
            ValleyEagle.TEC9=>new float[]{8f,-68f,115.03f,7f,-82f,115.09f,6f,-96f,115.1f,5f,-110f,115.07f,-10.48f,-70f,83.01f},
            ValleyEagle.G11=>new float[]{-13,120,194,-13,120,208,-13,120,222,-12,120,236,17,122,197},
            ValleyEagle.FFAR=>new float[]{5,-23,-126,4,-37,-125,3,-51,-125,2,-65,-128,-16,-29,-210},
            _=>null
        };
        int CheckPads(ValleyMagazineRead read,float[] samples,out float target,out float actual,out float slip){
            target=actual=slip=0;
            if(samples==null||!read.frame||!read.held)return 0;
            bool support=player.Equipment.Selected!=ValleyEagle.G11;
            var hand=support?player.hands.CurrentLeft:player.hands.CurrentRight;
            var goals=player.Equipment.FingerTargets(support);
            if(hand==null||goals==null||!hand.ContactActive)return 0;
            int touched=0;
            var inverse=read.frame.worldToLocalMatrix;
            var weapon=player.Equipment.eagle;
            bool dual=weapon!=null&&weapon.CrossedClips;
            for(int i=0;i<5;i++){
                var match=new Vector3(samples[3*i],samples[3*i+1],samples[3*i+2]);
                if(match==Vector3.zero)continue;
                var want=inverse.MultiplyPoint3x4(goals[i])*1000;
                var at=inverse.MultiplyPoint3x4(hand.DigitPad(i))*1000;
                if(dual){
                    // At the crossing either physical box may carry each finger.
                    var other=weapon.SecondCarrier.worldToLocalMatrix;
                    var there=other.MultiplyPoint3x4(goals[i])*1000;
                    if((there-match).sqrMagnitude<(want-match).sqrMagnitude){
                        want=there;
                        at=other.MultiplyPoint3x4(hand.DigitPad(i))*1000;
                    }
                }
                target=Mathf.Max(target,Vector3.Distance(match,want));
                float mm=Vector3.Distance(at,match);
                actual=Mathf.Max(actual,mm);
                slip=Mathf.Max(slip,Vector3.Distance(at,want));
                if(mm<11)touched++;
            }
            return touched;
        }
        void LogCabMagazine(string stage){
            var gear=player.Equipment;
            var read=gear.MagazineRead();
            int contact=CheckPads(read,MagazinePads(gear.Selected),out var target,out var actual,out var slip);
            var left=player.hands.CurrentLeft;
            var right=player.hands.CurrentRight;
            float opposite=float.PositiveInfinity;
            if(left!=null&&right!=null){
                for(int i=0;i<4;i++)for(int j=0;j<4;j++)for(int k=0;k<3;k++){
                    var a=right.ReviewBone(j,k);
                    var b=k==2?right.DigitPad(j):right.ReviewBone(j,k+1);
                    var p=left.DigitPad(i)-a;
                    var edge=b-a;
                    var t=Mathf.Clamp01(Vector3.Dot(p,edge)/Mathf.Max(1e-9f,edge.sqrMagnitude));
                    opposite=Mathf.Min(opposite,(p-t*edge).magnitude*1000);
                }
            }
            Debug.Log($"MAG-CAB stage={stage} id={gear.Selected} t={read.phase:F4} gapMm={read.gap*1000:F3} driftMm={read.drift*1000:F3} tilt={read.tilt:F3} docked={read.docked} held={read.held} pads={contact} targetMm={target:F2} liveMm={actual:F2} slipMm={slip:F2} opposingMm={opposite:F2} fit={read.Registered}");
        }

        // Two close-ups on the same fixed receiver landmark. Columns are
        // approach, inside, latched and settled. No part or hand is hidden.
        sealed class MagazineSheet : IDisposable
        {
            const int W=416,H=312;
            readonly Camera watch;
            readonly RenderTexture target;
            readonly Texture2D sheet;
            readonly int rows;
            internal MagazineSheet(Camera view,bool addLeft,bool cross){
                rows=cross?6:addLeft?3:2;
                watch=new GameObject("Inspect mounted cassette").AddComponent<Camera>();
                target=RenderTexture.GetTemporary(W,H,24);
                sheet=new Texture2D(4*W,rows*H,TextureFormat.RGB24,false);
                watch.CopyFrom(view);watch.enabled=false;watch.useOcclusionCulling=false;
                watch.targetTexture=target;watch.rect=new Rect(0,0,1,1);
                watch.aspect=(float)W/H;watch.nearClipPlane=.006f;
                watch.fieldOfView=39;watch.ResetProjectionMatrix();
            }
            internal void Grab(int id,ValleyMagazineRead read,int column){
                var root=read.receiver;
                if(!root)return;
                var center=read.seam;
                center.y-=id==3?.082f:id==2?0:id>=18?.031f:.023f;
                float span=id is 2 or 3?.74f:id==27?.43f:id>=18||id>=10?.35f:.265f;
                var focus=root.TransformPoint(center);
                for(int row=0;row<rows;row++){
                    var toward=row==0?new Vector3(.98f,-.18f,.19f):new Vector3(.26f,-.96f,-.27f);
                    if(id==2)toward=row==0?new Vector3(-.92f,-.11f,.44f):new Vector3(-.23f,-.97f,.02f);
                    if(row==2)toward=id==2?new Vector3(-.83f,.30f,-.68f):new Vector3(-.91f,-.24f,.43f);
                    // A shoulder, the cuff or the side of the hood can fill a
                    // complete row during the return. Keep the original three
                    // views and inspect both forward diagonals from outside
                    // the hands as well. Never suppress the body or a prop.
                    if(row==3)toward=new Vector3(-.59f,-.31f,.84f);
                    if(row==4)toward=new Vector3(.46f,-.36f,.91f);
                    var aim=focus;
                    float distance=span;
                    if(row==5){
                        // Opposite the thumb, close enough to see the physical
                        // detent or the sleeve of the round socket. Keep all
                        // renderers on, including the two hands.
                        aim=root.TransformPoint(id==2?new Vector3(0,-.0445f,.404f):new Vector3(0,-.023f,.292f));
                        toward=id==2?new Vector3(.84f,.08f,.55f):new Vector3(.91f,-.24f,-.36f);
                        distance=id==2?.345f:.389f;
                    }
                    var offset=root.TransformVector(toward.normalized*distance);
                    var up=row!=1?root.up:root.forward;
                    watch.transform.SetPositionAndRotation(aim+offset,Quaternion.LookRotation(-offset,up));
                    var previous=RenderTexture.active;
                    try{
                        watch.Render();RenderTexture.active=target;
                        sheet.ReadPixels(new Rect(0,0,W,H),column*W,(rows-1-row)*H,false);
                    }finally{RenderTexture.active=previous;}
                }
            }
            internal bool Write(string folder,string label){
                sheet.Apply(false,false);
                if(!FrameHasRange(sheet))return false;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,label+".png"),sheet.EncodeToPNG());
                return true;
            }
            public void Dispose(){
                watch.targetTexture=null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(sheet);
                UnityEngine.Object.Destroy(watch.gameObject);
            }
        }


        void BeginMagazineCase(int id,int count,float dt){
            player.BenchBegin(id);
            player.Step(dt,new ValleyPlayer.Controls{slot=id});
            for(int i=0;i<55;i++)player.Step(dt,default);
            player.Equipment.BenchFill(count);
            player.Step(dt,default);
        }
        bool StopMagazine(int id){
            var gear=player.Equipment;
            const float dt=1f/30;
            BeginMagazineCase(id,1,dt);
            int stock=gear.ReviewMagazineStock;
            bool pass=gear.Visible&&gear.Selected==id;
            for(int i=0;i<3;i++){
                // At the pocket, on the way in (switch) and immediately
                // after the latch. Start each change from the previous stop.
                player.Step(dt,new ValleyPlayer.Controls{reload=true});
                bool seen=false;
                var read=gear.MagazineRead();
                for(int wait=0;wait<180&&gear.Busy;wait++){
                    bool hit=i==0?read.phase>.33f:i==1?read.returning&&!read.docked&&
                        read.present&&read.gap<read.depth+.022f:read.returning&&read.docked;
                    if(hit){seen=true;break;}
                    player.Step(read.returning?dt*.5f:dt,default);
                    read=gear.MagazineRead();
                }
                int before=gear.Ammo;
                if(i==1){
                    gear.Select(id==7?6:7);
                    seen&=gear.Selected!=id;
                    gear.Select(id);
                }else gear.Cancel();
                var immediate=gear.MagazineRead();
                bool reset=immediate.Registered&&immediate.docked&&immediate.present;
                for(int warm=0;warm<44;warm++)player.Step(dt,default);
                var fit=gear.MagazineRead();
                bool ok=seen&&reset&&gear.Selected==id&&!gear.Busy&&gear.Visible&&
                    gear.ReviewMagazineStock==stock&&gear.Ammo==before&&fit.Registered&&fit.present;
                pass&=ok;
                Debug.Log($"MAG-STOP id={id} pass={i} switched={i==1} hit={seen} t={read.phase:F4} immediateMm={immediate.seat*1000:F4} reset={reset} restoredMm={fit.seat*1000:F4} ammo={before}/{gear.Ammo} stock={stock}/{gear.ReviewMagazineStock} ok={ok}");
            }
            return pass;
        }

        IEnumerator ReviewMagazines(string folder,int only,bool save,bool third,bool everyPhoto){
            bool passed=true;
            yield return ReviewMagazineView(folder,only,save,third,everyPhoto,ok=>passed&=ok);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--magazine-both")>=0)
                yield return ReviewMagazineView(folder,only,save,!third,everyPhoto,ok=>passed&=ok);
            Application.Quit(passed?0:1);
        }

        IEnumerator ReviewMagazineView(string folder,int only,bool save,bool third,bool everyPhoto,Action<bool> finish){
            var avatar=player.GetComponent<ValleyYunmi>();
            var body=player.GetComponent<ValleyNajin>();
            var gear=player.Equipment;
            var end=new WaitForEndOfFrame();
            int count=0,tests=0,failures=0,frames=0,pictures=0;
            const float dt=1f/45;
            bool addLeft=Array.IndexOf(Environment.GetCommandLineArgs(),"--magazine-left")>=0;
            bool cross=Array.IndexOf(Environment.GetCommandLineArgs(),"--magazine-cross")>=0;
            bool traceHand=Array.IndexOf(Environment.GetCommandLineArgs(),"--magazine-track")>=0;
            bool toysOnly=only<=0&&Array.IndexOf(Environment.GetCommandLineArgs(),"--magazine-toys")>=0;
            bool serviceOnly=BattleRules.Has("--magazine-service");
            var audio=player.sound.Touch;
            bool wasThird=avatar.ThirdPerson;
            var retry=gear.ReviewInsertionRetry;
            void TubeFrame(Transform tube,string phase){
                var hand=player.hands.CurrentLeft;
                if(hand==null||!tube||!hand.frame)return;
                var wrist=hand.frame;
                float angle=hand.ReviewWristBend,join=hand.ReviewSleeveGapMm;
                if(third){
                    // The body rig owns the sleeve. Bone 23 is on the
                    // midpoint, not at the wrist and not in view space.
                    angle=join=-1;
                    var nodes=body?body.LabJoints:null;
                    if(nodes!=null&&nodes.Length>23&&nodes[4]&&nodes[23]){
                        var elbow=nodes[4].position;
                        var fore=2*(nodes[23].position-elbow);
                        angle=Vector3.Angle(fore,wrist.forward);
                        join=Vector3.Distance(elbow+fore,wrist.position)*1000;
                    }
                }
                var tangent=Quaternion.LookRotation(tube.right,-tube.forward);
                float twist=Quaternion.Angle(tangent,wrist.rotation);
                Debug.Log($"MAG-TUBE pose={phase} third={third} return={gear.TubeReturn:F4} turn={twist:F2} wrist={angle:F2} seamMm={join:F3}");
            }
            avatar.ThirdPerson=third;
            if(body)body.ReviewStepSeconds=dt;
            try{
                foreach(int id in BenchIds){
                    bool scanned=ValleyEagle.Detachable(id);
                    if(serviceOnly&&!ValleyEagle.IsServiceGun(id))continue;
                    if(!scanned&&id!=2&&id!=3||only>0&&only!=id||toysOnly&&id is not (2 or 3))continue;
                    ++count;
                    if(!StopMagazine(id))++failures;
                    for(int run=0;run<(scanned?2:3);run++){
                        bool empty=run==1,inspect=run==2;
                        BeginMagazineCase(id,empty?0:1,dt);
                        gear.ReviewInsertionRetry=empty;
                        var sites=MagazinePads(id);
                        var rail=scanned?null:gear.MeasureToyRails();
                        int stock=gear.ReviewMagazineStock,ammo=gear.Ammo;
                        bool photos=save&&(everyPhoto||only>0||run==0||!scanned);
                        using var sheet=photos?new MagazineSheet(player.view,addLeft,cross&&(id==2||id==3)):null;
                        var caption=$"Mag-{id:D2}-{(third?3:1)}-{(inspect?"inspect":empty?"empty":"partial")}";
                        int ticks=0,bad=0,locked=0,inside=0,carry=0,pads=0,columns=0,shows=0;
                        int contactViews=0;
                        float high=0,drift=0,tilt=0,seat=0,peakRetry=0,reach=0,tip=0,slip=0,depth=0;
                        bool ok=gear.Selected==id&&gear.Visible&&!gear.Busy;
                        int cues=audio.SeatCues,plays=audio.SeatPlays;
                        float soundAt=-1,soundGap=-1,displayGap=0;
                        bool together=false;
                        string sample="-";
                        Vector3 GripInView()=>player.view.transform.InverseTransformPoint(gear.MainHand.Point);
                        var before=GripInView();
                        player.Step(dt,new ValleyPlayer.Controls{reload=!inspect,inspect=inspect});
                        float openMm=Vector3.Distance(before,GripInView())*1000;
                        float closeMm=0;
                        int coverTicks=0;
                        ok&=gear.Busy;
                        while(gear.Busy&&ticks<620){
                            var read=gear.MagazineRead();
                            rail?.Sample(read);
                            if(soundAt<0&&audio.SeatCues!=cues){
                                soundAt=read.phase;soundGap=read.seat*1000;
                                together=read.docked&&read.present&&read.Registered&&audio.SeatSlot==id;
                                sample=audio.Sample(4);
                            }
                            if(!read.Registered){
                                if(bad==0)Debug.Log($"MAG-OFF tag={caption} t={read.phase:F4} mouth={read.AtMouth} locked={read.docked} expected={read.correct} gapMm={read.gap*1000:F3} driftMm={read.drift*1000:F3} tilt={read.tilt:F3} edgeMm={read.edge*1000:F3} seatMm={read.seat*1000:F3}");
                                bad++;
                            }
                            if(read.present){
                                depth=read.depth;
                                high=Mathf.Max(high,read.gap);
                                if(read.AtMouth){
                                    drift=Mathf.Max(drift,read.drift);
                                    tilt=Mathf.Max(tilt,read.tilt);
                                    if(read.returning&&!read.docked&&read.gap>.0001f&&read.gap<read.depth)inside++;
                                }
                                if(read.docked&&read.returning){
                                    seat=Mathf.Max(seat,read.seat);locked++;
                                }
                                if(read.held&&scanned){
                                    int hits=CheckPads(read,sites,out float goal,out float live,out float travel);
                                    if(hits>=2)pads++;
                                    carry++;reach=Mathf.Max(reach,goal);tip=Mathf.Max(tip,live);slip=Mathf.Max(slip,travel);
                                }
                            }
                            peakRetry=Mathf.Max(peakRetry,gear.RetryOffset);
                            // Render representative moments on BOTH camera
                            // paths even when disk output has been disabled.
                            // Camera inspection can make the axial projection
                            // negative far from the mouth. Only photograph
                            // the actual return, after the hand has lined up.
                            bool straight=!read.docked&&read.drift<.0002f&&read.tilt<.20f&&read.gap>.0001f;
                            bool next=read.present&&read.returning&&(columns==0?straight&&read.gap<=read.depth+.014f:
                                columns==1?straight&&read.gap<=read.depth*.50f:columns==2&&read.docked);
                            if(next){
                                // Save the contact in cassette space before the full-body
                                // pass. A common camera or prop shift must cancel out.
                                var probe=id==2?player.hands.CurrentLeft:null;
                                var palm=probe!=null?read.frame.InverseTransformPoint(probe.PalmContact):default;
                                var grip=probe!=null?read.frame.InverseTransformPoint(probe.PalmContact+probe.PalmError):default;
                                float clamp=probe!=null?probe.PalmError.magnitude*1000:0;
                                yield return end;
                                var displayed=gear.MagazineRead();
                                rail?.Sample(displayed,true);
                                if(id==3&&displayed.present)TubeFrame(displayed.frame,caption+"-"+columns);
                                if(!displayed.Registered||!displayed.present)bad++;
                                if(probe!=null&&displayed.present){
                                    float shift=Vector3.Distance(displayed.frame.TransformPoint(palm),probe.PalmContact)*1000;
                                    float offset=Vector3.Distance(displayed.frame.TransformPoint(grip),probe.PalmContact)*1000;
                                    float miss=0;
                                    var desired=gear.FingerTargets(true);
                                    if(desired!=null)for(int j=0;j<5;j++)
                                        miss=Mathf.Max(miss,Vector3.Distance(desired[j],probe.DigitPad(j))*1000);
                                    else miss=-1;
                                    displayGap=Mathf.Max(displayGap,shift);
                                    tip=Mathf.Max(tip,miss);
                                    bool detached=!probe.frame.GetComponentInParent<ValleyNajin>();
                                    bool fromEye=player.hands.view.GetComponentInParent<ValleyNajin>()!=null;
                                    Debug.Log($"MAG-ARM tag={caption} column={columns} detached={detached} viewBody={fromEye} clampMm={clamp:F3} shiftMm={shift:F3} palmMm={offset:F3} targetMm={miss:F3}");
                                }
                                if(!scanned&&player.hands.CurrentLeft!=null&&
                                    ToyPadSurface(id,caption+"-"+columns,true,player.hands.CurrentLeft,displayed.frame,true)&&displayed.held)
                                    ++contactViews;
                                if(scanned&&displayed.held){
                                    int touched=CheckPads(displayed,sites,out _,out float p,out float slipNow);
                                    displayGap=Mathf.Max(displayGap,slipNow);
                                    if(touched<2||p>11)Debug.Log($"MAG-VIEW tag={caption} column={columns} contact={touched} padsMm={p:F2} slipMm={slipNow:F2}");
                                }
                                if(photos){
                                    sheet.Grab(id,displayed,columns);
                                    if(columns==1&&(everyPhoto||only>0||id is 2 or 3 or 7 or 27))
                                        SaveIndexFrame(folder,caption+"-view",null);
                                }
                                if(traceHand&&!scanned)Debug.Log($"MAG-TRACK tag={caption}-{columns} tick={ticks} phase={read.phase:F5} held={displayed.held} gapMm={read.gap*1000:F3} key=True");
                                ++columns;++shows;
                                yield return null;
                                body?.RestoreDisplay();
                            }else if(traceHand&&!scanned&&read.Registered&&read.present&&read.held&&read.returning&&
                                !read.docked&&read.AtMouth&&read.gap>0&&read.gap<read.depth+.015f){
                                // A lock can hide contact errors one step before the
                                // latch. Check every rendered in-socket sample, using
                                // the actual skin and the same display pass as above.
                                yield return end;
                                var visible=gear.MagazineRead();
                                string key=$"{caption}-step{ticks:D3}";
                                if(id==3&&visible.present)TubeFrame(visible.frame,key);
                                bool measured=visible.Registered&&visible.present&&visible.held&&
                                    player.hands.CurrentLeft!=null&&ToyPadSurface(id,key,true,player.hands.CurrentLeft,visible.frame,true);
                                Debug.Log($"MAG-TRACK tag={key} tick={ticks} phase={read.phase:F5} held={visible.held} gapMm={read.gap*1000:F3} key=False measured={measured}");
                                if(!measured)bad++;
                                yield return null;
                                body?.RestoreDisplay();
                            }
                            float step=read.returning&&!read.docked&&read.present&&read.gap<read.depth+.055f?1f/120:dt;
                            if(gear.AtCover)++coverTicks;
                            var previous=GripInView();
                            player.Step(step,default);
                            if(!gear.Busy)closeMm=1000*Vector3.Distance(previous,GripInView());
                            ++ticks;
                        }
                        // A tiny residual on the latch frame could be erased
                        // by the following idle update. Require both to agree.
                        var exit=gear.MagazineRead();
                        for(int settle=0;settle<14;settle++)player.Step(dt,default);
                        yield return end;
                        var rest=gear.MagazineRead();
                        if(rail!=null){
                            rail.Sample(rest,true);
                            ok&=rail.Report(caption);
                            Debug.Log($"MAG-GRIP tag={caption} openMm={openMm:F2} closeMm={closeMm:F2} coverTicks={coverTicks}");
                        }
                        bool final=exit.Registered&&exit.present&&exit.docked&&rest.present&&rest.Registered&&rest.docked;
                        if(photos&&columns==3){
                            sheet.Grab(id,rest,3);
                            if(sheet.Write(folder,caption))++pictures;
                            else final=false;
                        }
                        int calls=audio.SeatCues-cues,submitted=audio.SeatPlays-plays;
                        bool sync=calls==1&&submitted==1&&together;
                        Debug.Log($"MAG-AUDIO tag={caption} events={calls} submitted={submitted} sample={sample} phase={soundAt:F4} lockMm={soundGap:F4} synced={sync}");
                        ok&=sync;
                        bool grasp=scanned?carry>0&&reach>0&&reach<7.5f&&pads>=.80f*carry:contactViews==3;
                        // Toy contacts are judged on rendered shell triangles
                        // at three poses. They do not use the path-pad counter.
                        string touches=scanned?$"{pads}/{carry}":$"{contactViews}/{shows}";
                        bool stockOk=gear.ReviewMagazineStock==stock&&gear.Ammo==(inspect?ammo:gear.Capacity);
                        ok&=grasp&&stockOk&&final&&bad==0&&high>depth&&inside>0&&locked>0&&shows==3&&
                            (scanned||!empty||peakRetry>.95f)&&gear.Selected==id&&gear.Visible&&!gear.Busy;
                        ++tests;frames+=ticks;if(!ok)++failures;
                        Debug.Log($"MAG-CHECK tag={caption} id={id} third={third} ticks={ticks} inside={inside} locked={locked} depthMm={depth*1000:F3} travelMm={high*1000:F2} driftMm={drift*1000:F4} tilt={tilt:F4} seatMm={seat*1000:F4} exitMm={exit.seat*1000:F4} idleMm={rest.seat*1000:F4} retry={peakRetry:F3} bad={bad} views={shows} targetsMm={reach:F2} padsMm={tip:F2} slipMm={slip:F2} shownSlipMm={displayGap:F2} touch={touches} basis={(scanned?"path":"surface")} surfaceViews={contactViews} grasp={grasp} stock={stockOk} final={final} ok={ok}");
                        yield return null;
                        body?.RestoreDisplay();
                    }
                }
            }finally{
                gear.ReviewInsertionRetry=retry;
                if(body)body.ReviewStepSeconds=null;
                avatar.ThirdPerson=wasThird;
            }
            Debug.Log($"MAG-CHECK END third={third} models={count} tests={tests} ticks={frames} sheets={pictures} failures={failures}");
            int expected=only>0?1:toysOnly?2:serviceOnly?4:23;
            finish(failures==0&&count==expected);
        }
    }
}
