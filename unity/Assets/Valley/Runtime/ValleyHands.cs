using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal readonly struct ValleyHandContact
    {
        public readonly Vector3 Point;
        public readonly Quaternion Rotation;
        public readonly float Weight;
        public readonly bool Anchored;
        public readonly Vector3? IndexPad;

        public ValleyHandContact(Vector3 point,Quaternion rotation,float weight,bool anchored,Vector3? indexPad=null)
        {
            Point=point;
            Rotation=rotation;
            Weight=weight;
            Anchored=anchored;
            IndexPad=indexPad;
        }
    }

    [DefaultExecutionOrder(210)]
    public sealed class ValleyHands : MonoBehaviour
    {
        readonly System.Collections.Generic.List<Mesh> canonicalMeshes=new();
        void OnDestroy(){foreach(var mesh in canonicalMeshes)if(mesh)Destroy(mesh);}

        // Transport the previous palm normal through a pole instead of rebuilding
        // the frame from a near-zero cross product. Anchored contacts still win.
        internal static Quaternion PalmFrame(Quaternion last,Vector3 forward,Vector3 up,float dt,bool reset=false)
        {
            if(forward.sqrMagnitude<1e-8f)return last;
            forward.Normalize();
            var carried=Quaternion.FromToRotation(last*Vector3.forward,forward)*last;
            var normal=Vector3.ProjectOnPlane(up.normalized,forward);
            if(normal.sqrMagnitude<1e-6f)return carried;
            var target=Quaternion.LookRotation(forward,normal);
            if(reset)return target;
            var confidence=Mathf.InverseLerp(.025f,.22f,normal.magnitude);
            return Quaternion.RotateTowards(carried,target,Mathf.Max(0,dt)*420f*confidence);
        }

        [Serializable]
        public sealed class Chain
        {
            public Transform frame, model, upper, forearm;
            internal Vector3 sleeveElbow;
            internal ValleyBarSleeve barSweep;
            // Review-only: final palm versus forearm direction, and wrist
            // endpoint mismatch from the authored lower arm length. A hidden
            // view sleeve is not a measured zero.
            internal float ReviewWristBend=>najinArm&&najinArm.gameObject.activeInHierarchy?
                Vector3.Angle(frame.forward,frame.position-sleeveElbow):-1f;
            internal float ReviewSleeveGapMm=>najinArm&&najinArm.gameObject.activeInHierarchy?
                Mathf.Abs(Vector3.Distance(sleeveElbow,frame.position)-LowerLength)*1000f:-1f;
            internal ValleyYunmiViewArm viewArm;
            internal ValleyNajinViewArm najinArm;
            internal bool ContactActive {get;private set;}
            internal bool GripLocked {get;private set;}
            Vector3 savedGrip;
            float digitScale=1;
            internal void RestoreGrip(){gripPoint=savedGrip;digitScale=1;}
            internal void FollowPropAtEnd(){if(GripLocked&&ContactActive&&frame)gripPoint=PalmContact;}
            // A locked palm and a rigid prop move together. Reuse only the local
            // phalange rotations, never the wrist, elbow, shoulder or world pose.
            sealed class GripPose {
                readonly Vector3[] localPads=new Vector3[5];
                readonly Quaternion[] bones=new Quaternion[15];
                int slot;
                float size;
                internal bool Apply(Chain chain,Vector3[] pads){
                    if(slot==0||slot!=chain.gripSlot||size!=chain.digitScale)return false;
                    var local=chain.frame.worldToLocalMatrix;
                    for(int i=0;i<5;i++)
                        if((local.MultiplyPoint3x4(pads[i])-localPads[i]).sqrMagnitude>1.44e-8f)return false;
                    for(int k=0;k<15;k++)chain.digits[k/3].bones[k%3].localRotation=bones[k];
                    return true;
                }
                internal void Save(Chain chain,Vector3[] pads){
                    slot=0;
                    if(chain.PadDistance(pads)>.00265f||chain.JointOverlap()>.00015f)return;
                    var local=chain.frame.worldToLocalMatrix;
                    for(int i=0;i<5;i++){
                        if(chain.digits[i]==null)return;
                        localPads[i]=local.MultiplyPoint3x4(pads[i]);
                    }
                    for(int k=0;k<15;k++)bones[k]=chain.digits[k/3].bones[k%3].localRotation;
                    size=chain.digitScale;
                    slot=chain.gripSlot;
                }
            }
            readonly GripPose heldPose=new(), displayPose=new();
            bool triedFrontGrip;
            internal float FrontGripGainMm {get;private set;}
            Transform backstrap;
            float backstrapWeight,thumbSweep;
            internal void SetBackstrap(ValleyEquipment tool,bool active){
                backstrap=null;
                if(!active||!GripLocked||digits[4]==null||tool.Draw<.9f||tool.FittedGrip(false)!=null)return;
                int id=tool.Selected;
                if(tool.ToyRearGrip){
                    backstrap=tool.WeaponRoot;
                    backstrapWeight=Mathf.SmoothStep(0,1,(tool.Draw-.90f)*10);
                    // Cross behind the grip instead of through the side wall.
                    thumbSweep=3;
                    WrapBackstrap();
                    return;
                }
                if(id is not (6 or 9 or 10 or 18 or 20 or 21 or 22 or 23 or 24 or 26 or 27 or 29))return;
                backstrap=tool.WeaponRoot;
                backstrapWeight=(1-tool.eagle.OperatingGrip)*Mathf.SmoothStep(0,1,(tool.Draw-.90f)*10);
                thumbSweep=id switch{6=>.32f,9=>.025f,10=>.065f,_=>.11f};
                WrapBackstrap();
            }
            void WrapBackstrap(){
                if(!backstrap||backstrapWeight<=0)return;
                WrapThumb((backstrap.forward-backstrap.right*(side*thumbSweep)).normalized,
                    -backstrap.forward+backstrap.up*.32f,false);
            }
            void WrapThumb(Vector3 tangent,Vector3 rear,bool mirrored){
                var thumb=digits[4];
                var a=thumb.bones[0];
                var b=thumb.bones[1];
                var c=thumb.bones[2];
                Vector3 goal=thumb.Pad,basePoint=a.position;
                float first=Vector3.Distance(basePoint,b.position),second=Vector3.Distance(b.position,c.position);
                float end=Vector3.Distance(c.position,goal);
                // Aim the distal joint down the outside of the grip. Reach the
                // joint with the two proximal bones, keeping the knuckle aft.
                Vector3 wrist=goal-tangent*end;
                Vector3 delta=wrist-basePoint;
                float length=delta.magnitude;
                if(length>first+second-.0001f){
                    Vector3 toTip=goal-basePoint;
                    float span=toTip.magnitude;
                    if(span<1e-6f||end<1e-6f)return;
                    float max=first+second-.0001f;
                    float angle=Mathf.Acos(Mathf.Clamp((span*span+end*end-max*max)/(2*span*end),-1,1));
                    tangent=Vector3.RotateTowards(toTip/span,tangent,angle,0);
                    wrist=goal-tangent*end;
                    delta=wrist-basePoint;
                    length=delta.magnitude;
                }
                if(length<Mathf.Abs(first-second)+.0001f||length>first+second+.0001f)return;
                Vector3 axis=delta/length;
                float projection=(first*first+length*length-second*second)/(2*length);
                Vector3 pole=Vector3.ProjectOnPlane(rear,axis).normalized;
                Vector3 knuckle=basePoint+axis*projection+pole*Mathf.Sqrt(Mathf.Max(0,first*first-projection*projection));
                if(mirrored){
                    // The left hand has a negative parent scale. Turn in each
                    // bone's own frame so the thumb curls behind the handle.
                    static void AimLink(Transform joint,Vector3 from,Vector3 to){
                        var oldAxis=joint.InverseTransformVector(from-joint.position);
                        var newAxis=joint.InverseTransformVector(to-joint.position);
                        joint.localRotation*=Quaternion.FromToRotation(oldAxis,newAxis);
                    }
                    AimLink(a,b.position,knuckle);
                    AimLink(b,c.position,wrist);
                    AimLink(c,thumb.Pad,goal);
                    return;
                }
                a.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(b.position-basePoint,knuckle-basePoint),backstrapWeight)*a.rotation;
                b.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(c.position-b.position,wrist-b.position),backstrapWeight)*b.rotation;
                c.rotation=Quaternion.FromToRotation(thumb.Pad-c.position,goal-c.position)*c.rotation;
            }
            int gripSlot;
            bool restingGrip;
            ValleyScanGrip gripSurface;
            Quaternion gripOrientation;
            ValleyScanGrip.Motion serviceMotion;
            float gripBlend,serviceBlend;
            internal void SurfacePose(ValleyEquipment tool,bool support){
                gripSurface=tool.FittedGrip(support);
                if(gripSurface==null)return;
                serviceMotion=gripSurface.Mirrored?default:tool.eagle.ServiceMotion(tool.Selected,support);
                gripBlend=serviceMotion.Active?1:tool.eagle.RestingHand(support);
                serviceBlend=serviceMotion.Active?serviceMotion.Amount:0;
                var basis=tool.eagle.GripSpace(support).rotation;
                gripOrientation=serviceBlend>0?Quaternion.SlerpUnclamped(basis,tool.eagle.root.rotation,serviceBlend):basis;
            }
            // A crossed pair from the previous animation can trap a finger
            // on the wrong side of a ledge or cassette. Start all five from the
            // calibrated open hand, with the same hinge limits as Settle.
            bool FoldRow(Vector3[] pads,Quaternion? front=null){
                for(int i=0;i<5;i++)if(digits[i]==null)return false;
                for(int i=0;i<5;i++){
                    var digit=digits[i];
                    digit.bones[0].localRotation=digit.rest[0];
                    digit.FoldToRadius(pads[i],i==4,0);
                }
                if(front is Quaternion basis)
                    WrapThumb(basis*(Vector3.forward+Vector3.right).normalized,
                        basis*(-Vector3.forward+Vector3.up*.32f),true);
                return PadDistance(pads)<.00065f&&JointOverlap()<.00015f;
            }
            float lastCarrierRefit=-1;
            internal bool Hold(Vector3[] pads,float weight,ValleyEquipment tool,bool support){
                if(gripSlot<=0||!GripLocked||!ContactActive||pads==null||weight<(gripSurface!=null?.998f:.99999f))return false;
                restingGrip=true;
                bool tap=support&&tool.TouchSample>0&&!serviceMotion.Active;
                if(!serviceMotion.Active&&!tap&&heldPose.Apply(this,pads))return true;
                bool front=support&&(gripSlot is 1 or 3)&&tool.FrontFit>=.9999f&&tool.CartridgeClasp<=.001f;
                if(front&&FoldRow(pads,tool.FrontBasis)){
                    heldPose.Save(this,pads);
                    return true;
                }
                if(support&&(gripSlot==2&&(tool.PistolBrace||tool.PistolCartridgeGrip>.998f)||
                    gripSlot==3&&tool.CartridgeClasp>.998f&&tool.GroundCarrier)&&FoldRow(pads)){
                    heldPose.Save(this,pads);
                    return true;
                }
                var fit=gripSurface;
                if(fit!=null && gripBlend>.9999f){
                    var q=gripOrientation;
                    bool follow=(fit.Mirrored||fit.ClosePose||tool.Selected==9)&&!serviceMotion.Active&&!support&&tool.eagle.Press>0;
                    Vector3 first=default,second=default,last=default;
                    if(follow)fit.PressedLinks(tool.eagle.Press,out first,out second,out last);
                    for(int i=0;i<5;i++){
                        var d=digits[i];
                        if(d==null)continue;
                        for(int k=0;k<3;k++){
                            var link=d.bones[k];
                            var end=k<2?d.bones[k+1].position:d.Pad;
                            var local=serviceMotion.Active?serviceMotion.Link(i,k):fit.Link(i,k);
                            if(serviceMotion.Active&&serviceBlend<1)
                                local=Vector3.SlerpUnclamped(fit.Link(i,k),local,serviceBlend);
                            var tangent=q*local;
                            if(follow&&i==0)tangent=q*(k==0?first:k==1?second:last);
                            else if(!serviceMotion.Active&&!support&&i==0&&tool.eagle.Press>0)
                                tangent-=q*Vector3.forward*(.0032f*tool.eagle.Press*(k==0?.12f:k==1?.34f:.54f));
                            link.rotation=Quaternion.FromToRotation(end-link.position,tangent)*link.rotation;
                        }
                    }
                    // A free IK restart can fold the middle link through the
                    // receiver while reporting zero endpoint error. Preserve the
                    // assembled wrap through its trigger motion.
                    if(tap&&digits[0]!=null){
                        // Stay on the outside of the housing. Only the index
                        // leaves the authored wrap. Never cache this transient.
                        var finger=digits[0];
                        for(int k=0;k<2;k++){
                            var joint=finger.bones[k];
                            var ray=finger.Pad-joint.position;
                            var tip=pads[0]-joint.position;
                            var swing=Quaternion.FromToRotation(ray,tip);
                            joint.rotation=Quaternion.RotateTowards(Quaternion.identity,swing,k==0?9.5f:1.5f)*joint.rotation;
                        }
                    }
                    if(fit.Mirrored)FollowLeftGrip(pads);
                    if(!serviceMotion.Active&&!tap)heldPose.Save(this,pads);
                    return true;
                }
                else Contacts(pads,false,weight);
                SeparatePads();
                Settle(pads);
                // Re-open a trapped row together on the two moving toy
                // carriers. Reject a worse or more crowded wrap. Limit
                // retries on a hand that cannot reach during a transition.
                if(support&&(gripSlot is 2 or 3)&&tool.CartridgeClasp>.998f&&
                    (tool.PostureTime<lastCarrierRefit||tool.PostureTime-lastCarrierRefit>=.12f)&&
                    PadDistance(pads)>.005f){
                    lastCarrierRefit=tool.PostureTime;
                    RefitRow(pads);
                }
                // The middle finger can get trapped behind its neighbours
                // as the wide toy handle comes up. Retry all five together
                // once on draw. RefitRow rejects a worse or crowded result.
                if(support&&!triedFrontGrip&&(gripSlot is 1 or 3||gripSlot==2&&tool.PistolBrace)&&tool.Aim<.02f&&!tool.Busy){
                    float miss=PadDistance(pads);
                    if(miss>.005f){
                        triedFrontGrip=true;
                        RefitRow(pads);
                        FrontGripGainMm=(miss-PadDistance(pads))*1000;
                    }
                }
                heldPose.Save(this,pads);
                return true;
            }
            readonly Vector3[] fittedPads=new Vector3[5];
            internal Vector3 DisplayPad(int i)=>fittedPads[i];
            internal void FitDisplay(Vector3 anchor,float factor,Vector3[] pads,bool foreEnd=false,bool fixedRow=false,bool refit=false){
                savedGrip=gripPoint;
                var centre=anchor+(PalmContact-anchor)*factor;
                // Carry the calibrated wrap through the same similarity
                // transform as the magazine, fore-end, butt and trigger.
                float size=gripSurface!=null?factor:Mathf.Max(.60f,factor);
                digitScale=size;
                frame.localScale*=size;
                frame.position+=centre-PalmContact;
                if(pads!=null){
                    for(int i=0;i<5;i++)fittedPads[i]=anchor+(pads[i]-anchor)*factor;
                    // The four supporting fingertips share a continuous fore-end.
                    // Preserve finger pitch when the prop scales more than the hand.
                    if(foreEnd&&GripLocked&&size>factor){
                        var axis=fittedPads[0]-fittedPads[3];
                        float width=axis.magnitude;
                        if(width>.009f&&width<.06f){
                            var dir=axis/width;
                            // Order the contacts in the reflected hand's own direction.
                            var row=digits[0].bones[0].position-digits[3].bones[0].position;
                            float sign=Vector3.Dot(row,dir)<0?-1:1;
                            float pitch=Mathf.Max(width/3,(fixedRow?.019f:.0188f)*size);
                            // Slide the whole row along the fore-end to meet the little
                            // finger's shorter reach without compressing the knuckles.
                            var little=fittedPads[3]-dir*(1.5f*(sign*pitch-width/3));
                            float drift=fixedRow?0:Mathf.Clamp(Vector3.Dot(digits[3].bones[0].position-little,dir),-.005f,.005f);
                            for(int j=0;j<4;j++)fittedPads[j]+=dir*((1.5f-j)*(sign*pitch-width/3)+drift);
                        }
                    }
                    if(GripLocked&&!(restingGrip&&gripBlend>.9999f)&&!(restingGrip&&displayPose.Apply(this,fittedPads))){
                        // A display hand at the same scale can still retain the
                        // previous draw frame's incomplete finger curl.
                        if(size>factor)Contacts(fittedPads,false);
                        SeparatePads();
                        Settle(fittedPads);
                        if(refit&&PadDistance(fittedPads)>.0025f)RefitRow(fittedPads);
                        if(restingGrip)displayPose.Save(this,fittedPads);
                    }
                }
                if(GripLocked&&pads!=null)WrapBackstrap();
                gripPoint=anchor+(gripPoint-anchor)*factor;
            }
            internal Vector3 PalmError=>GripLocked&&ContactActive?gripPoint-frame.TransformPoint(contactOffset):Vector3.zero;
            Vector3 gripPoint;
            public float side;
            public bool female;
            float UpperLength=>ValleyNajinAssets.Available?ValleyNajinAssets.Data.skeleton.upperArm:.325f;
            float LowerLength=>ValleyNajinAssets.Available?ValleyNajinAssets.Data.skeleton.forearm:.296f;
            static readonly string[] DigitNames={"Index","Middle","Ring","Little","Thumb"};
            static readonly Vector3[] ClosedAngles={new(43,68,35),new(51,79,44),new(57,83,47),
                new(63,85,52),new(25,37,41)};
            // Full fists close into the palm; physical grips retain their contact angles.
            static readonly Vector3[] FistAngles={new(84,102,66),new(86,104,68),new(88,102,66),new(88,98,62),new(43,52,55)};
            // Transfer only rotation targets to the duplicate. Never alter
            // the live weapon hand or retain its joint references after ejection.
            internal int ReleaseFallingHand(Transform clone,(Transform part,Quaternion pose)[] goals,int next){
                Transform Copy(Transform source){
                    if(!source)return null;
                    if(source==model)return clone;
                    var parent=Copy(source.parent);
                    if(!parent)return null;
                    var index=source.GetSiblingIndex();
                    return index<parent.childCount?parent.GetChild(index):null;
                }
                for(int i=0;i<digits.Length;i++){
                    var d=digits[i];
                    if(d==null)continue;
                    var angle=i==4?new Vector3(14,12,10):new Vector3(12+3*i,19+4*i,9+2*i);
                    for(int j=0;j<3;j++){
                        var part=Copy(d.bones[j]);
                        if(!part)continue;
                        var bend=Quaternion.AngleAxis(angle[j],d.flex[j]);
                        if(i==4&&j==0)bend=Quaternion.AngleAxis(17,d.opposition)*bend;
                        goals[next++]=(part,d.rest[j]*bend);
                    }
                }
                return next;
            }
            readonly Digit[] digits=new Digit[DigitNames.Length];
            readonly float[,] actingAngles=new float[5,3];
            readonly float[] actingSpreads=new float[5];
            float actingOpposition;
            bool actingReady;
            Vector3 damp;
            Transform carryView;
            Quaternion lastView,localWristRotation;
            readonly Collider[] elbowHits=new Collider[12];
            float elbowAngle;
            ValleyNajin.BendPlane elbowPlane;
            Transform actorRoot;
            // The carried mesh is a child of the player and the world sweep
            // deliberately ignores it. Reserve the central receiver separately
            // so the forearm cannot cut through it as the gun crosses the chest.
            // The wrist itself remains free to meet the authored grip.
            bool viewSolve;
            float receiverLength,receiverRadius;
            Vector3 receiverStart,receiverAxis;
            internal bool ReviewRestart {get;private set;}
            internal float ReviewReceiverMm=>receiverLength>0?
                (Mathf.Sqrt(ReceiverSquare(sleeveElbow,frame.position))-receiverRadius)*1000:float.PositiveInfinity;
            void PrepareSleeve(Transform eye,bool active,bool gripping){
                receiverLength=0;
                viewSolve=active&&najinArm&&!fixedShoulder&&actorRoot&&
                    eye.GetComponentInParent<ValleyYunmi>() is ValleyYunmi viewer&&!viewer.ThirdPerson;
                if(!viewSolve||!gripping||!actorRoot.TryGetComponent<ValleyPlayer>(out var wearer)||
                   wearer.Bicycle||wearer.Car||wearer.Swimming||wearer.CloseWeapon)return;
                var tool=wearer.Equipment;
                if(tool==null||!tool.Visible||!tool.GroundGun||tool.Draw<.92f||tool.Observing)return;
                int id=tool.Selected;
                var end=tool.CarryEnd;
                receiverAxis=id>=6?tool.eagle.BoreForward:tool.WeaponRoot.forward;
                var span=Vector3.Dot(end-tool.MainHand.Point,receiverAxis);
                if(span<.075f)return;
                receiverLength=span+(id>=11?.072f:.032f);
                receiverStart=end-receiverAxis*receiverLength;
                receiverRadius=id>=11?.054f:.049f;
            }
            float ReceiverSquare(Vector3 elbow,Vector3 wrist){
                // Closest points between two finite segments. The receiver
                // direction has unit length. Both end caps are included.
                var arm=(wrist-elbow)*.78f;
                var delta=elbow-receiverStart;
                float a=arm.sqrMagnitude,b=Vector3.Dot(arm,receiverAxis);
                float c=Vector3.Dot(delta,arm),d=Vector3.Dot(delta,receiverAxis);
                float den=a-b*b;
                float along=den>.0000001f?Mathf.Clamp01((d*b-c)/den):0;
                float onAxis=Mathf.Clamp(d+b*along,0,receiverLength);
                if(a>.0000001f)along=Mathf.Clamp01((b*onAxis-c)/a);
                return (delta+arm*along-receiverAxis*onAxis).sqrMagnitude;
            }
            bool Blocked(Vector3 elbow,Vector3 wrist){
                if(receiverLength>0&&ReceiverSquare(elbow,wrist)<receiverRadius*receiverRadius)return true;
                int count=Physics.OverlapCapsuleNonAlloc(elbow,Vector3.Lerp(elbow,wrist,viewSolve?.845f:.73f),.042f,
                    elbowHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++){
                    var tr=elbowHits[i].transform;
                    if(!tr.IsChildOf(actorRoot)&&!tr.IsChildOf(frame))return true;
                }
                return false;
            }
            // Shell insertion fixes the palm out in front of a swept grip.
            // As it crosses the heel, lead the forearm around the right wall
            // instead of taking the shortest path through the handle.
            void AroundGrip(Transform receiver,ref Vector3 shoulder,ref Vector3 elbow){
                var wrist=frame.position;
                var p=receiver.InverseTransformPoint(wrist);
                float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.080f,.040f,p.x))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.132f,-.080f,p.y))*serviceBlend;
                if(open<.001f)return;
                var ray=(elbow-wrist).normalized;
                var right=receiver.right;
                float edge=.32f*open+.22f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.048f,.023f,p.x));
                if(Vector3.Dot(ray,right)>=edge)return;
                var plane=Vector3.ProjectOnPlane(ray,right);
                if(plane.sqrMagnitude<.001f)plane=-receiver.forward;
                var path=right*edge+plane.normalized*Mathf.Sqrt(1-edge*edge);
                var guided=Vector3.Lerp(ray,path,open).normalized;
                guided=Vector3.RotateTowards(-frame.forward,guided,64*Mathf.Deg2Rad,0);
                // Keep the lateral clearance while letting the elbow follow
                // the palm around the grip. A turn about this axis cannot
                // change the elbow's side of the prop or shorten the sleeve.
                var outside=wrist+guided*LowerLength;
                var from=Vector3.ProjectOnPlane(guided,right);
                var toward=Vector3.ProjectOnPlane(-frame.forward,right);
                if(Vector3.Dot(from,toward)>.01f){
                    float bend=Vector3.Angle(guided,-frame.forward);
                    float turn=Vector3.SignedAngle(from,toward,right);
                    float follow=.68f*open*Mathf.SmoothStep(0,1,Mathf.InverseLerp(36,51,bend));
                    guided=Quaternion.AngleAxis(turn*follow,right)*guided;
                }
                var next=wrist+guided*LowerLength;
                if(Blocked(next,wrist)){
                    if((outside-next).sqrMagnitude<1e-8f||Blocked(outside,wrist))return;
                    next=outside;
                }
                if((shoulder-next).sqrMagnitude<1e-6f)return;
                shoulder=next+(shoulder-next).normalized*UpperLength;
                elbow=next;
            }
            // Close cover can turn the fore-end back across the body.
            // Solve from the fixed palm outward, with the hidden view
            // shoulder free to slide. Keep the elbow on its length sphere.
            internal int FoldStatus {get;private set;}
            void FoldSleeve(Transform view,ref Vector3 shoulder,ref Vector3 elbow){
                var wrist=frame.position;
                var back=-frame.forward;
                var previous=elbow-wrist;
                float bend=Vector3.Angle(previous,back);
                if(bend<=47||!actorRoot||!actorRoot.TryGetComponent<ValleyPlayer>(out var wearer)||
                   wearer.Equipment==null||
                   wearer.Bicycle||wearer.Car||wearer.Swimming||
                   view.GetComponentInParent<ValleyYunmi>() is not ValleyYunmi avatar||avatar.ThirdPerson)return;
                // A near antipodal wrist has no stable shortest arc. Lead
                // with the chest side of the elbow before that singularity.
                var around=Vector3.ProjectOnPlane(previous.normalized,back);
                var inward=-view.forward+view.right*(side*.48f)-view.up*.12f;
                var fallback=Vector3.ProjectOnPlane(inward,back);
                if(fallback.sqrMagnitude<.001f)fallback=Vector3.ProjectOnPlane(view.up,back);
                float mix=Mathf.SmoothStep(0,1,Mathf.InverseLerp(90,149,bend));
                var pole=Vector3.Slerp(around.sqrMagnitude<1e-7f?fallback.normalized:around.normalized,
                    fallback.normalized,mix);
                var plane=Vector3.ProjectOnPlane(pole,back);
                if(plane.sqrMagnitude<1e-6f)plane=fallback;
                bool folded=wearer.Equipment.AtCover&&!wearer.Equipment.Busy;
                float wanted=Mathf.Lerp(47,36,Mathf.SmoothStep(0,1,Mathf.InverseLerp(47,92,bend)));
                if(!folded){
                    // Restrict the free-shoulder correction in ordinary
                    // service poses. Ease it in, including during release.
                    float arc=Mathf.Min(28,bend-40)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(47,65,bend));
                    wanted=bend-arc;
                }
                float limit=wanted*Mathf.Deg2Rad;
                var candidate=(back*Mathf.Cos(limit)+plane.normalized*Mathf.Sin(limit)).normalized;
                float lower=LowerLength;
                float rise=Mathf.Clamp((actorRoot.position.y+.049f-wrist.y)/lower,-1,1);
                // The crouched camera can share the step's height. Correct
                // the floor constraint before the nonalloc collision query.
                if(candidate.y<rise){
                    var horizontal=Vector3.ProjectOnPlane(candidate,Vector3.up);
                    if(horizontal.sqrMagnitude<1e-6f)horizontal=-wearer.transform.forward;
                    candidate=horizontal.normalized*Mathf.Sqrt(Mathf.Max(0,1-rise*rise))+Vector3.up*rise;
                }
                float best=Vector3.Dot(previous.normalized,back);
                Vector3 point=elbow;
                FoldStatus=1;
                void TryElbow(Vector3 direction,int status){
                    float score=Vector3.Dot(direction,back);
                    if(score<=best+.0001f||direction.y<rise-.0001f)return;
                    var proposed=wrist+direction*lower;
                    if(Blocked(proposed,wrist))return;
                    best=score;point=proposed;FoldStatus=status;
                }
                TryElbow(candidate,2);
                // A plane-clamped candidate can have the wrong bearing near
                // a riser. Take the nearest feasible bearing on the horizontal
                // circle, then try the two arcs leading away from the wall.
                // Every trial is on the elbow sphere, with the palm fixed.
                if(folded&&best<.54f){
                    var flat=Vector3.ProjectOnPlane(back,Vector3.up);
                    if(flat.sqrMagnitude>.0001f&&rise>back.y+.26f){
                        float y=Mathf.Clamp(Mathf.Max(rise,back.y+.08f),rise,1);
                        TryElbow(flat.normalized*Mathf.Sqrt(1-y*y)+Vector3.up*y,3);
                    }
                    var retreat=-wearer.transform.forward+wearer.transform.right*(side*.26f);
                    for(int i=0;i<2&&best<.54f;i++){
                        var pull=retreat+Vector3.up*(i==0?.87f:.23f);
                        var guide=Vector3.RotateTowards(back,pull.normalized,(i==0?47:61)*Mathf.Deg2Rad,0);
                        if(guide.y<rise){
                            var h=Vector3.ProjectOnPlane(guide,Vector3.up);
                            if(h.sqrMagnitude<1e-6f)continue;
                            guide=h.normalized*Mathf.Sqrt(Mathf.Max(0,1-rise*rise))+Vector3.up*rise;
                        }
                        TryElbow(guide,4+i);
                    }
                }
                if(FoldStatus==1)return;
                var lead=shoulder-point;
                if(lead.sqrMagnitude<1e-6f)lead=-view.forward;
                shoulder=point+lead.normalized*UpperLength;
                elbow=point;
            }
            Vector3 localWrist;
            Vector3 palmOffset=new(0,0,.122f);
            Vector3 contactOffset;
            float closing, closingSpeed, indexPressure;
            readonly float[] fingerDrive=new float[5];
            internal Vector3 PalmContact => frame.TransformPoint(contactOffset);
            internal bool fixedShoulder;
            Vector3 palmRoll;

            // Offsets in the calibrated palm frame. Unwind before the hand
            // leaves for a feed gate, magazine or bolt, without moving the pad.
            internal void ShapeGrip(int slot,bool support,float dt){
                if(slot!=gripSlot){triedFrontGrip=false;FrontGripGainMm=0;}
                gripSlot=slot;
                backstrap=null;
                restingGrip=false;
                gripSurface=null;
                serviceMotion=default;
                gripBlend=0;
                // Per-grip wrist poses sampled with fixed contacts and joint separation.
                Vector3 goal=support?slot switch{
                    1=>new(0,4,24),3=>new(2,-2,2),5=>new(-8,0,0),
                    10=>new(8,-20,8),11=>new(-12,12,32),
                    12=>new(-4,16,32),13=>new(-20,8,36),
                    14=>new(-16,-26,22),15=>new(0,4,24),
                    25=>default,21 or 26=>new(-12,24,12),28=>new(-12,24,24),
                    29=>new(-12,24,12),>=18 and <=27=>new(-4,24,20),
                    31=>new(-20,0,20),32=>new(12,12,0),_=>default
                }:slot switch{
                    1=>new(-12,-10,-12),2=>new(-12,0,-12),3=>new(-12,-12,-12),
                    5=>new(-8,0,0),7=>new(0,-8,0),
                    8=>new(12,-12,12),11=>new(0,-12,0),13=>new(-8,-12,0),
                    12=>new(12,-12,0),14=>new(-20,-32,12),
                    15=>new(-12,-32,-4),25=>new(12,0,0),28=>new(8,-12,2),
                    >=18 and <=29 or 35 or 36=>new(0,0,12),30=>new(-36,8,-20),
                    31=>new(-20,8,-20),32=>new(-14,6,8),_=>default
                };
                palmRoll=Vector3.Lerp(palmRoll,goal,1-Mathf.Exp(-dt*(slot==0?40:25)));
            }
            float ShoulderTravel => fixedShoulder?.048f: side<0 ? .14f : .092f;

            // The detached view arm can have its origin well behind the
            // camera. Match the normal view shoulder during the return flank.
            internal float InspectionLift;
            internal Vector3 MeleeShoulder(Transform view)=>Shoulder(view);
            Vector3 Shoulder(Transform view,float cassette=0) {
                var najin=frame.GetComponentInParent<ValleyNajin>();
                if(fixedShoulder&&najin)return najin.CaseShoulder(side);
                if(najin && view.GetComponentInParent<ValleyYunmi>() is ValleyYunmi avatar && !avatar.ThirdPerson){
                    var offset=view.TransformVector(new Vector3(side*.19f,-.24f,.035f));
                    var player=najin.GetComponent<ValleyPlayer>();
                    // The weapon can pivot independently of a downward glance.
                    // Follow it with the view shoulders before solving the elbow.
                    if(player&&player.Equipment!=null)offset=player.Equipment.CrawlPivot*offset;
                    return view.position+offset;
                }
                var seat=najin?najin.Shoulder(side):view.TransformPoint(new Vector3(side*.22f,-.303f,-.077f));
                if(cassette>0&&najinArm){
                    // The view-model hand can live outside the actor hierarchy.
                    // Starting from the generic, rearward shoulder clamps the
                    // wrist. The third-person pass then moves the whole hand
                    // back to the cassette after its fingers have been solved.
                    var wearer=najin?najin:view.GetComponentInParent<ValleyNajin>();
                    var source=view.TransformPoint(new Vector3(side*.19f,-.24f,.035f));
                    if(wearer&&wearer.owner&&wearer.owner.ThirdPerson)
                        source=Vector3.Lerp(wearer.transform.position,wearer.Shoulder(side),ValleyNajin.ChildScale);
                    seat=Vector3.Lerp(seat,source,cassette);
                }
                if(InspectionLift<=0)return seat;
                var raised=view.TransformPoint(new Vector3(side*.19f,-.24f,.035f));
                return seat+Vector3.ClampMagnitude(raised-seat,.086f)*InspectionLift;
            }

            // Rotate the rigid prop about the other hand until this wrist
            // intersects the arm's reach sphere. Stop before the new angle
            // hides the far side of the barrel. Any residual uses translation.
            internal Quaternion FitReachTurn(Transform view,Vector3 pivot,ValleyHandContact contact,float cap)
            {
                var arm=contact.Point-contact.Rotation*Vector3.Scale(contactOffset,frame.localScale)-pivot;
                var gap=Shoulder(view)-pivot;
                float reach=UpperLength+LowerLength+ShoulderTravel-.013f;
                float ab=arm.magnitude*gap.magnitude;
                if(ab<1e-6f||(arm-gap).sqrMagnitude<=reach*reach)return Quaternion.identity;
                float cosine=(arm.sqrMagnitude+gap.sqrMagnitude-reach*reach)/(2*ab);
                float limit=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg;
                float angle=Mathf.Clamp(Vector3.Angle(arm,gap)-limit,0,cap);
                return Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(arm,gap),angle);
            }

            internal Vector3 GripReachCorrection(Transform view,ValleyHandContact contact,float reserve=0)
            {
                var wrist=contact.Point-contact.Rotation*Vector3.Scale(contactOffset,frame.localScale);
                var reach=wrist-Shoulder(view);
                return -reach.normalized*Mathf.Max(0,reach.magnitude-(UpperLength+LowerLength+ShoulderTravel-.013f-reserve));
            }

            sealed class Digit
            {
                public readonly Transform[] bones;
                public readonly Quaternion[] rest=new Quaternion[3];
                public readonly Vector3[] flex=new Vector3[3];
                public readonly Vector3[] normal=new Vector3[3];
                public readonly float[] angle=new float[3];
                public Vector3 opposition,tip;

                public Digit(Transform[] bones,Transform frame,Transform index,bool thumb)
                {
                    this.bones=bones;
                    var direction=Vector3.up;
                    for(var joint=0;joint<3;joint++)
                    {
                        var node=bones[joint];
                        rest[joint]=node.localRotation;
                        if(joint<2) direction=node.InverseTransformVector(bones[joint+1].position-node.position).normalized;
                        normal[joint]=node.InverseTransformVector(frame.up).normalized;
                        flex[joint]=Vector3.Cross(direction,normal[joint]).normalized;
                        if(thumb && joint==0)
                        {
                            var towardIndex=node.InverseTransformVector(index.position-node.position);
                            opposition=Vector3.Cross(direction,towardIndex).normalized;
                        }
                    }
                    tip=bones[2].InverseTransformVector(bones[2].TransformVector(direction).normalized*Vector3.Distance(bones[1].position,bones[2].position)*.78f);
                }

                public Vector3 Pad => bones[2].TransformPoint(tip);

                public float DishOverlap(ValleyFixture dish)
                {
                    float overlap=0;
                    for(int segment=0;segment<3;segment++)
                    {
                        var a=bones[segment].position;
                        var b=segment<2?bones[segment+1].position:Vector3.LerpUnclamped(a,Pad,1.24f);
                        float radius=segment==0?.008f:segment==1?.006f:.005f;
                        for(int sample=0;sample<=4;sample++)
                            overlap=Mathf.Max(overlap,dish.DishPenetration(Vector3.Lerp(a,b,sample*.25f),radius));
                    }
                    return overlap;
                }

                // Solve the distance first. Near full extension, angular CCD alone
                // converges slowly and can leave an air gap even on a reachable grip.
                public void FoldToRadius(Vector3 point,bool thumb,int variant)
                {
                    var root=bones[0];
                    var goal=root.InverseTransformVector(point-root.position);
                    float lo=0,hi=1;
                    for(int k=0;k<11;k++){
                        float t=(lo+hi)*.5f;
                        float bend=variant==1?t*t:variant==2?Mathf.Sqrt(t):t;
                        float middle=Mathf.Lerp(2,thumb?58:102,bend);
                        float end=Mathf.Lerp(2,thumb?76:77,t);
                        if(!thumb)end=Mathf.Min(end,10+.68f*middle);
                        bones[1].localRotation=rest[1]*Quaternion.AngleAxis(middle,flex[1]);
                        bones[2].localRotation=rest[2]*Quaternion.AngleAxis(end,flex[2]);
                        if(root.InverseTransformVector(Pad-root.position).sqrMagnitude>goal.sqrMagnitude)lo=t;
                        else hi=t;
                    }
                    var swing=Quaternion.FromToRotation(root.InverseTransformVector(Pad-root.position),goal);
                    root.localRotation=Quaternion.RotateTowards(rest[0],root.localRotation*swing,thumb?75:90);
                }

                public void ReachPad(Vector3 point,bool thumb,int iterations,ValleyFixture dish=null)
                {
                    for(var pass=0;pass<iterations;pass++)for(var joint=2;joint>=0;joint--)
                    {
                        var node=bones[joint];
                        // Solve in bone coordinates: the approved FBX has 100x bone
                        // units and the left hand inherits a reflected parent.
                        var now=node.InverseTransformVector(Pad-node.position);
                        var goal=node.InverseTransformVector(point-node.position);
                        if(now.sqrMagnitude<.000000001f||goal.sqrMagnitude<.000000001f)continue;
                        var before=node.localRotation;
                        float overlap=dish?DishOverlap(dish):0;
                        if(joint==0)
                        {
                            var turn=Quaternion.FromToRotation(now,goal);
                            node.localRotation*=Quaternion.RotateTowards(Quaternion.identity,turn,thumb ? 11 : 8);
                            var relative=Quaternion.Inverse(rest[joint])*node.localRotation;
                            node.localRotation=rest[joint]*Quaternion.RotateTowards(Quaternion.identity,relative,thumb?75:90);
                        }
                        else
                        {
                            var axis=flex[joint];
                            var delta=Vector3.SignedAngle(Vector3.ProjectOnPlane(now,axis),Vector3.ProjectOnPlane(goal,axis),axis);
                            // Flexion is signed. Keep the distal hinge coupled to the middle
                            // phalanx while allowing the thumb IP to oppose independently.
                            var relative=Quaternion.Inverse(rest[joint])*node.localRotation;
                            float angle=2*Mathf.Atan2(Vector3.Dot(new Vector3(relative.x,relative.y,relative.z),axis),relative.w)*Mathf.Rad2Deg;
                            angle=Mathf.DeltaAngle(0,angle);
                            float limit=thumb?(joint==1?58:76):joint==1?102:
                                Mathf.Min(77,10+.68f*Quaternion.Angle(rest[1],bones[1].localRotation));
                            delta=Mathf.Clamp(angle+delta,2,limit)-angle;
                            node.localRotation*=Quaternion.AngleAxis(Mathf.Clamp(delta,-11,11),axis);
                        }
                        if(dish && DishOverlap(dish)>Mathf.Max(.0007f,overlap))
                        {
                            node.localRotation=Quaternion.Slerp(before,node.localRotation,.33f);
                            if(DishOverlap(dish)>Mathf.Max(.0007f,overlap))
                                node.localRotation=before;
                        }
                    }
                }

                public void FollowButton(Vector3 point,float pressure)
                {
                    if((point-bones[0].position).sqrMagnitude>.127f*.127f) return;
                    for(var joint=2;joint>=0;joint--)
                    {
                        var node=bones[joint];
                        var axis=node.TransformDirection(flex[joint]);
                        var current=Vector3.ProjectOnPlane(bones[2].TransformPoint(tip)-node.position,axis);
                        var goal=Vector3.ProjectOnPlane(point-node.position,axis);
                        if(current.sqrMagnitude<.000001f || goal.sqrMagnitude<.000001f) continue;
                        var delta=Mathf.Clamp(Vector3.SignedAngle(current,goal,axis),-13f,17f)*pressure;
                        node.localRotation*=Quaternion.AngleAxis(delta,flex[joint]);
                    }
                }
            }

            public void Calibrate()
            {
                var nodes=model.GetComponentsInChildren<Transform>(true);
                var wrist=nodes.FirstOrDefault(t=>t.name=="Wrist");
                var index=nodes.FirstOrDefault(t=>t.name=="Index.MCP") ?? nodes.FirstOrDefault(t=>t.name.StartsWith("Index",StringComparison.OrdinalIgnoreCase));
                var little=nodes.FirstOrDefault(t=>t.name=="Little.MCP") ?? nodes.FirstOrDefault(t=>t.name.StartsWith("Little",StringComparison.OrdinalIgnoreCase));
                if (wrist != null && index != null && little != null)
                {
                    var forward=model.InverseTransformDirection((index.position+little.position)*.5f-wrist.position);
                    var across=model.InverseTransformDirection(index.position-little.position);
                    if (forward.sqrMagnitude>.001f && across.sqrMagnitude>.0001f)
                        model.localRotation=Quaternion.Inverse(Quaternion.LookRotation(forward,Vector3.Cross(forward,across)));
                    model.position+=frame.position-wrist.position;
                    palmOffset=frame.InverseTransformPoint(Vector3.Lerp(wrist.position,(index.position+little.position)*.5f,.73f));
                }
                contactOffset=palmOffset+Vector3.up*(female ? .0105f : .016f);
                for(var digit=0;digit<digits.Length;digit++)
                {
                    var label=DigitNames[digit];
                    var joints=new Transform[3];
                    for(var i=0;i<joints.Length;i++)
                        joints[i]=female ? nodes.FirstOrDefault(t=>t.name==label+"."+(label=="Thumb" ? new[]{"CMC","MCP","IP"}[i] : new[]{"MCP","PIP","DIP"}[i])) :
                            nodes.FirstOrDefault(t=>t.name.StartsWith(label,StringComparison.OrdinalIgnoreCase) && t.name.EndsWith((i+1).ToString("00"),StringComparison.Ordinal));
                    if(index && joints.All(joint=>joint)) digits[digit]=new Digit(joints,frame,index,label=="Thumb");
                }
                foreach(var part in model.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode=ShadowCastingMode.Off;
                upper.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                forearm.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                float handSize=female ? 1f : .84f;
                frame.localScale=new Vector3(side<0 ? -handSize : handSize,handSize,handSize);
            }

            internal void Drive(Transform view,Vector3 contact,float grasp,float blend,float dt,bool active,
                ValleyHandContact? held=null,float trigger=-1,bool pinch=false,bool fittedHilt=false,float cassette=0,float tubeReturn=0,float foldReach=0,float frontFit=0,float ledgeWeight=0)
            {
                ContactActive=active;
                var localIdle = new Vector3(side*.29f,-.47f,.33f);
                var shoulder=Shoulder(view,cassette);
                // During a swap, integrate the free hand in view space. A fast
                // camera turn must not be interpreted as reaching across the body.
                bool carrying=active&&held.HasValue&&najinArm;
                if(carrying&&carryView==view&&frame.gameObject.activeSelf){
                    damp=(view.rotation*Quaternion.Inverse(lastView))*damp;
                    frame.SetPositionAndRotation(view.TransformPoint(localWrist),view.rotation*localWristRotation);
                }
                carryView=carrying?view:null;
                var goal=Vector3.Lerp(view.TransformPoint(localIdle),contact,blend);
                var approach=(goal-shoulder).normalized;
                var controlUp=view.up*.28f-view.right*side*.93f;
                var desiredRotation=PalmFrame(frame.rotation,approach,controlUp,dt,!frame.gameObject.activeSelf || Vector3.Distance(frame.position,goal)>1.1f);
                if(held.HasValue)
                    desiredRotation=Quaternion.Slerp(desiredRotation,held.Value.Rotation,blend);
                var lockWeight=held.HasValue && held.Value.Anchored
                    ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,.98f,blend)) : 0;
                var anchored=lockWeight>=1;
                GripLocked=anchored;gripPoint=goal;
                bool reset=active && !frame.gameObject.activeSelf || Vector3.Distance(frame.position,goal)>1.1f;
                ReviewRestart=reset;
                frame.rotation=reset || anchored ? desiredRotation :
                    Quaternion.Slerp(frame.rotation,desiredRotation,1-(1-lockWeight)*Mathf.Exp(-dt*19));
                // With the clear tube clasped, the palm and the five pads
                // share its tangent frame. Rotating the palm alone can put
                // the middle joints through the wall even with perfect tips.
                float tubeFit=active&&najinArm&&side<0&&held.HasValue?tubeReturn:0;
                if(anchored&&najinArm&&!fittedHilt&&tubeFit<1){
                    // Predict the elbow for the current palm anchor. Rotate about the
                    // contact point so correcting a folded wrist doesn't slide the palm.
                    for(int pass=0;pass<6;pass++){
                        var line=goal-frame.TransformVector(contactOffset)-shoulder;
                        var dir=line.normalized;
                        float distance=Mathf.Clamp(line.magnitude,.101f,UpperLength+LowerLength-.004f);
                        float foot=(UpperLength*UpperLength-LowerLength*LowerLength+distance*distance)/(2*distance);
                        var bend=Vector3.ProjectOnPlane(-view.up+view.right*side*.54f,dir).normalized;
                        var distal=dir*(distance-foot)-bend*Mathf.Sqrt(Mathf.Max(.0001f,UpperLength*UpperLength-foot*foot));
                        float excess=Vector3.Angle(frame.forward,distal)-36;
                        if(excess<.1f)break;
                        var delta=Quaternion.FromToRotation(frame.forward,distal);
                        frame.rotation=Quaternion.RotateTowards(Quaternion.identity,delta,excess*.8f)*frame.rotation;
                    }
                }
                if(tubeFit>0)frame.rotation=Quaternion.Slerp(frame.rotation,desiredRotation,tubeFit);
                if(!fittedHilt&&held.HasValue&&lockWeight>0&&palmRoll.sqrMagnitude>.001f)
                    frame.rotation*=Quaternion.Euler(palmRoll*lockWeight);
                // The two molded front handles carry a complete palm frame.
                // Leave wrist relief to the existing shoulder and elbow solve.
                if(frontFit>0&&anchored&&najinArm&&side<0)
                    frame.rotation=Quaternion.Slerp(frame.rotation,desiredRotation,frontFit);
                if(gripBlend>0 && lockWeight>0 && digits[0]!=null && digits[3]!=null && digits[4]!=null){
                    Vector3 knuckle=digits[3].bones[0].position;
                    Quaternion axes=Quaternion.LookRotation(digits[0].bones[0].position-knuckle,
                        digits[4].bones[0].position-knuckle);
                    var correction=gripOrientation*(serviceMotion.Active?Quaternion.SlerpUnclamped(gripSurface.PalmAxes,serviceMotion.Axes,serviceBlend):gripSurface.PalmAxes)*Quaternion.Inverse(axes);
                    frame.rotation=Quaternion.Slerp(Quaternion.identity,correction,gripBlend*lockWeight)*frame.rotation;
                }
                var palm=frame.TransformVector(held.HasValue ? contactOffset : palmOffset);
                var reach=goal-palm-shoulder;
                if(held.HasValue)
                {
                    // A small shoulder roll preserves full palm contact at the
                    // foregrip without stretching either visible arm segment.
                    shoulder+=reach.normalized*Mathf.Clamp(reach.magnitude-(UpperLength+LowerLength-.008f),0,ShoulderTravel+foldReach)*blend;
                    reach=goal-palm-shoulder;
                }
                if(tubeFit>0){
                    // Preserve the rigid hand-to-tube offset through the
                    // reach limit. Take the residual at the concealed view
                    // shoulder before solving the two fixed-length links.
                    float span=Mathf.Clamp(reach.magnitude,.105f,UpperLength+LowerLength-.008f);
                    var slide=Vector3.ClampMagnitude(reach-reach.normalized*span,.060f)*tubeFit;
                    shoulder+=slide;
                    reach-=slide;
                }
                float crawlOut=0;
                bool crawlPose=false;
                if(anchored&&active&&najinArm&&view.GetComponentInParent<ValleyPlayer>() is ValleyPlayer crawler
                    &&crawler.Prone&&crawler.CrawlCamera>0&&!crawler.Swimming&&!crawler.Car
                    &&crawler.GetComponent<ValleyYunmi>() is ValleyYunmi viewer&&!viewer.ThirdPerson){
                    crawlPose=true;
                    crawlOut=crawler.Equipment.Busy?0:crawler.CrawlCamera*(1-crawler.Equipment.Aim)*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(13,53,crawler.LookElevation));
                    // The hidden view shoulder can slide as the palm clears the terrain.
                    // Keep the physical upper and lower lengths and the visible grip fixed.
                    var direction=reach.sqrMagnitude>1e-8f?reach.normalized:view.forward;
                    var solved=direction*Mathf.Clamp(reach.magnitude,.103f,UpperLength+LowerLength-.007f);
                    shoulder+=reach-solved;
                    reach=solved;
                }
                var target=shoulder+Vector3.ClampMagnitude(reach,UpperLength+LowerLength-.004f);
                if(reset || anchored || active && blend>.99f && !held.HasValue)
                {
                    frame.position=target;
                    damp=Vector3.zero;
                }
                else
                {
                    frame.position=Vector3.Lerp(Vector3.SmoothDamp(frame.position,target,ref damp,.055f,15,dt),target,lockWeight);
                    damp*=1-lockWeight;
                }
                // Damping can leave the hand outside the reachable interval on a fast turn.
                var axis=frame.position-shoulder;
                if(najinArm&&active){
                    var dir=axis.sqrMagnitude>1e-8f?axis.normalized:view.forward;
                    axis=dir*Mathf.Clamp(axis.magnitude,.101f,UpperLength+LowerLength-.003f);
                    frame.position=shoulder+axis;
                }
                var length=Mathf.Clamp(axis.magnitude,.101f,UpperLength+LowerLength-.003f);
                axis=axis.sqrMagnitude<1e-10f?view.forward:axis.normalized;
                var projection=(UpperLength*UpperLength-LowerLength*LowerLength+length*length)/(2*length);
                if(reset)elbowPlane=default;
                // As the eye dips the elbow leaves the centre via the side of
                // the frame, on the same IK circle. Keep the palm and shoulder
                // targets unchanged and run the usual cover checks afterwards.
                var guide=-view.up+view.right*side*.54f;
                if(crawlOut>0)guide=Vector3.Slerp(guide,view.right*side-view.up*.18f,crawlOut);
                var pole=elbowPlane.Resolve(axis,guide,dt);
                // Rotate the elbow on its IK circle so wall avoidance cannot stretch either bone.
                var pivot=shoulder+axis*projection;
                var radial=pole*Mathf.Sqrt(Mathf.Max(.0001f,UpperLength*UpperLength-projection*projection));
                float avoid=0;
                bool feasible=false;
                if(active&&!actorRoot)actorRoot=view.GetComponentInParent<ValleyPlayer>()?.transform??view;
                PrepareSleeve(view,active,held.HasValue&&!fittedHilt);
                if(active&&axis.sqrMagnitude>.99f){
                    feasible=!Blocked(pivot+radial,frame.position);
                    if(!feasible){
                        avoid=elbowAngle;
                        float preferred=Mathf.Abs(elbowAngle)>5?Mathf.Sign(elbowAngle):side;
                        for(int j=0;j<8;j++){
                            float angle=(1+j/2)*16*preferred*(j%2==0?1:-1);
                            if(Blocked(pivot+Quaternion.AngleAxis(angle,axis)*radial,frame.position))continue;
                            avoid=angle;feasible=true;break;
                        }
                    }
                }
                elbowAngle=reset||!active?avoid:Mathf.Lerp(elbowAngle,avoid,1-Mathf.Exp(-dt*(avoid==0?12:28)));
                var elbow=pivot+Quaternion.AngleAxis(elbowAngle,axis)*radial;
                // A smooth interpolation between two clear poses can pass
                // through a corner. Recover the closest clear point on the
                // same bend circle without changing a link or the palm.
                if(viewSolve&&feasible&&Mathf.Abs(elbowAngle-avoid)>.35f&&Blocked(elbow,frame.position)){
                    float occupied=elbowAngle,clear=avoid;
                    for(int j=0;j<3;j++){
                        float test=(occupied+clear)*.5f;
                        if(Blocked(pivot+Quaternion.AngleAxis(test,axis)*radial,frame.position))occupied=test;
                        else clear=test;
                    }
                    elbowAngle=clear;
                    elbow=pivot+Quaternion.AngleAxis(elbowAngle,axis)*radial;
                }
                // For a moulded toy the palm roll also follows the initial
                // wrist limit. Keep its seat and fingers fixed while giving
                // the hidden shoulder enough room to straighten the sleeve.
                float shoulderFit=fittedHilt?lockWeight:gripSurface!=null?gripBlend:
                    gripSlot is >=1 and <=3 ? lockWeight:0;
                // Keep following the sleeve as the fingers let go instead of
                // dropping the elbow correction on the grip-lock boundary.
                shoulderFit=Mathf.Max(shoulderFit,tubeFit);
                // The phone, rim grips and tube launcher also rotate the
                // hand after the first bend limit. Keep the palm planted.
                bool rigidObject=viewSolve&&anchored&&shoulderFit<=.001f&&!fittedHilt;
                if(rigidObject)shoulderFit=lockWeight;
                if(active&&najinArm&&(anchored||tubeFit>0)&&!fixedShoulder&&shoulderFit>.001f){
                    // The scanned grip and service pose may turn the hand after
                    // the initial wrist limit. Roll the hidden view shoulder to
                    // meet the final palm. Keep the gun, fingertips and both
                    // segment lengths unchanged, including during magazine swaps.
                    var distal=frame.position-elbow;
                    float bend=Vector3.Angle(distal,frame.forward);
                    // The off hand under the short carrier is already locked to
                    // five pads. Bring the elbow in line with that hand without
                    // rotating the wrist or moving the fingers off the ledge.
                    float wristGoal=rigidObject?37f:29f;
                    if(ledgeWeight>0&&side<0&&gripSlot==2)
                        wristGoal-=11*ledgeWeight*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(38,53,bend)));
                    if(bend>wristGoal&&view.GetComponentInParent<ValleyYunmi>() is ValleyYunmi shooter&&!shooter.ThirdPerson){
                        float slack=Mathf.SmoothStep(0,1,Mathf.InverseLerp(wristGoal,wristGoal+13,bend));
                        // At the previous roll limit all three guesses could
                        // miss, snapping the wrist back to its uncorrected angle.
                        // Bound the arc geometrically before the one cover query.
                        // A mounted swing takes the left wrist across the
                        // bars. Follow the fixed hilt farther with the hidden
                        // shoulder while keeping both arm segments rigid.
                        bool acrossBars=fittedHilt&&side<0;
                        float allowance=acrossBars?.126f:Mathf.Lerp(.092f,ShoulderTravel,tubeFit);
                        float arc=Mathf.Min(acrossBars?69f:Mathf.Lerp(57,87,tubeFit),bend-wristGoal)*Mathf.Deg2Rad*slack*shoulderFit;
                        float low=0,high=arc;
                        var start=distal.normalized;
                        var end=frame.forward;
                        var relaxed=elbow;
                        float forearm=LowerLength,upperArm=UpperLength;
                        for(int pass=0;pass<6;pass++){
                            float test=pass==0?arc:(low+high)*.5f;
                            var point=frame.position-Vector3.RotateTowards(start,end,test,0)*forearm;
                            if(Mathf.Abs(Vector3.Distance(shoulder,point)-upperArm)>allowance){
                                high=test;
                            }else{
                                low=test;relaxed=point;
                                if(pass==0)break;
                            }
                        }
                        if(low>0&&!Blocked(relaxed,frame.position)){
                            shoulder=relaxed+(shoulder-relaxed).normalized*upperArm;
                            elbow=relaxed;
                        }
                    }
                }
                if(active&&najinArm&&anchored&&gripSlot==12&&side>0&&serviceMotion.Active&&actorRoot&&
                   actorRoot.TryGetComponent<ValleyPlayer>(out var loader)&&loader.Equipment?.Selected==12&&
                   view.GetComponentInParent<ValleyYunmi>() is ValleyYunmi first&&!first.ThirdPerson)
                    AroundGrip(loader.Equipment.WeaponRoot,ref shoulder,ref elbow);
                FoldStatus=0;
                if(active&&najinArm&&anchored&&!fixedShoulder&&Vector3.Dot(frame.position-elbow,frame.forward)<LowerLength*.683f)
                    FoldSleeve(view,ref shoulder,ref elbow);
                if(active&&najinArm&&!anchored){
                    // Limit the free wrist too, before palm contact takes over.
                    var distal=frame.position-elbow;
                    var turn=Quaternion.FromToRotation(frame.forward,distal);
                    var limit=Quaternion.RotateTowards(turn,Quaternion.identity,36);
                    frame.rotation=(tubeFit>0?Quaternion.Slerp(limit,Quaternion.identity,tubeFit):limit)*frame.rotation;
                }
                if(active&&najinArm&&fittedHilt&&side<0&&actorRoot&&actorRoot.TryGetComponent<ValleyPlayer>(out var mounted)&&
                   mounted.Bicycle&&mounted.CycleMelee&&view.GetComponentInParent<ValleyYunmi>() is ValleyYunmi seated&&!seated.ThirdPerson){
                    barSweep??=new ValleyBarSleeve();
                    barSweep.Fit(mounted.Bicycle,frame,dt,UpperLength,LowerLength,ref shoulder,ref elbow);
                }
                Segment(upper,shoulder,elbow,female ? 1f : .53f);
                sleeveElbow=elbow;
                Segment(forearm,elbow,frame.position,female ? 1f : .67f);
                if(viewArm)viewArm.Pose(shoulder,elbow,frame.position,active);
                if(najinArm)najinArm.Pose(shoulder,elbow,frame.position,frame.rotation,active,dt,crawlPose);
                if(carrying){
                    lastView=view.rotation;
                    localWrist=view.InverseTransformPoint(frame.position);
                    localWristRotation=Quaternion.Inverse(lastView)*frame.rotation;
                }
                // When released, FullBodyPose owns this hand. Two opposing
                // flexion targets in one frame flatten the running grasp.
                if(active&&(!fittedHilt||gripSlot==0)){
                    BendFingers(grasp,trigger,held,dt,pinch);
                    SeparatePads();
                }
                frame.gameObject.SetActive(active);
                upper.gameObject.SetActive(active);
                forearm.gameObject.SetActive(active);
            }

            internal void GroundPads(Vector3 surface,Vector3 normal,float load){
                if(load<.001f)return;
                for(int d=0;d<digits.Length;d++){
                    var finger=digits[d];if(finger==null)continue;
                    var pad=finger.Pad;
                    float gap=Vector3.Dot(pad-surface,normal);
                    float settle=Mathf.SmoothStep(0,1,Mathf.Clamp01(load*1.35f-.07f*d));
                    finger.FollowButton(pad+normal*Mathf.Clamp(.006f-gap,-.013f,.019f),settle);
                }
            }
            internal void SteeringCurl(Vector4[] angles,float weight)
            {
                for(int i=0;i<5;i++){
                    var d=digits[i];
                    if(d==null)continue;
                    var fit=angles[i];
                    for(int j=0;j<3;j++){
                        var curl=Quaternion.AngleAxis(fit[j],d.flex[j]);
                        if(j==0&&i!=4)curl=Quaternion.AngleAxis(fit.w,d.normal[0])*curl;
                        var goal=d.rest[j]*curl;
                        var joint=d.bones[j];
                        joint.localRotation=weight>=1?goal:Quaternion.Slerp(joint.localRotation,goal,weight);
                    }
                }
            }

            internal void FullBodyPose(Vector3 wrist,Vector3 forward,Vector3 palmUp,float grasp,float dt)
            {
                frame.SetPositionAndRotation(wrist,PalmFrame(frame.rotation,forward,palmUp,dt,!frame.gameObject.activeSelf));
                BendFingers(grasp,-1,null,dt);
                SeparatePads();
                frame.gameObject.SetActive(true);model.gameObject.SetActive(true);
                upper.gameObject.SetActive(false);forearm.gameObject.SetActive(false);
                if(viewArm)viewArm.gameObject.SetActive(false);
                if(najinArm)najinArm.gameObject.SetActive(false);
            }

            void BendFingers(float grasp,float trigger,ValleyHandContact? held,float dt,bool pinch=false)
            {
                closing=Mathf.SmoothDamp(closing,grasp,ref closingSpeed,.061f,15,dt);
                indexPressure=Mathf.Lerp(indexPressure,Mathf.Max(0,trigger),1-Mathf.Exp(-dt*34));
                for(var i=0;i<digits.Length;i++)
                {
                    var digit=digits[i];
                    if(digit==null) continue;
                    // Ring and little fingers settle first. The thumb rolls in
                    // separately and the distal joints follow the knuckles.
                    var thumb=i==4;
                    var start=thumb ? .34f : .14f-i*.043f;
                    var curl=Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,.90f,closing));
                    if(pinch)
                    {
                        // The index meets the thumb while the other fingers fold into the palm.
                        curl*=i==0?.56f:i==4?.81f:1f;
                    }
                    // Flexors close from the little finger inwards. The index
                    // leads on release. Isolate the trigger and pinch pair.
                    float response=pinch&&(i==0||thumb)?47:thumb?26:curl>fingerDrive[i]?24+4*i:39-4*i;
                    fingerDrive[i]=Mathf.Lerp(fingerDrive[i],curl,1-Mathf.Exp(-response*dt));
                    curl=fingerDrive[i];
                    if(trigger>=0 && i==0) curl=Mathf.Lerp(.32f,.80f,indexPressure);
                    for(var joint=0;joint<3;joint++)
                    {
                        var follow=joint==0 ? curl : Mathf.SmoothStep(0,1,Mathf.InverseLerp(joint*.09f,1,curl));
                        var angle=Mathf.Lerp(joint==0 ? 4 : 7,ClosedAngles[i][joint],follow);
                        // The fingertip follows the moving PIP, including when releasing the grip.
                        if(!thumb&&joint==2)angle=Mathf.Lerp(7,ClosedAngles[i].z,Mathf.InverseLerp(7,ClosedAngles[i].y,digit.angle[1]));
                        digit.angle[joint]=Mathf.Lerp(digit.angle[joint],angle,1-Mathf.Exp(-dt*(joint==0 ? 29 : 23-joint)));
                        var bend=Quaternion.AngleAxis(digit.angle[joint],digit.flex[joint]);
                        if(joint==0)
                        {
                            if(thumb) bend=Quaternion.AngleAxis((pinch?49:33)*curl,digit.opposition)*bend;
                            else
                            {
                                var spread=(1-curl)*(1.35f-i)*4.5f;
                                bend=Quaternion.AngleAxis(spread,digit.normal[joint])*bend;
                            }
                        }
                        digit.bones[joint].localRotation=digit.rest[joint]*bend;
                    }
                    if(trigger>=0 && i==0 && held?.IndexPad is Vector3 pad)
                        digit.FollowButton(pad,Mathf.Lerp(.36f,.86f,indexPressure));
                }
            }

            // Five independent digit curves follow the reference acting silhouettes.
            static void ActingPreset(string name,out Vector4 curls,out float thumb,
                out Vector4 spread,out float opposition)
            {
                switch(name)
                {
                    case "wave": curls=new(.04f,.02f,.06f,.10f);thumb=.08f;spread=new(0.12f,0.03f,-0.06f,-0.14f);opposition=.04f;break;
                    case "think": curls=new(.07f,.68f,.83f,.91f);thumb=.42f;spread=new(0.035f,0,-0.025f,-0.045f);opposition=.45f;break;
                    case "splayed": curls=new(.06f,.02f,.05f,.09f);thumb=.14f;spread=new(0.19f,0.06f,-0.09f,-0.24f);opposition=-.12f;break;
                    case "cover_mouth": curls=new(.20f,.25f,.30f,.35f);thumb=.38f;spread=new(0.025f,0,-0.015f,-0.025f);opposition=.48f;break;
                    case "open_palm": curls=new(.06f,.08f,.11f,.15f);thumb=.12f;spread=new(0.1f,0.025f,-0.045f,-0.11f);opposition=.10f;break;
                    case "finger_gun": curls=new(.015f,.93f,.95f,.96f);thumb=.05f;spread=new(0.035f,0,-0.01f,-0.025f);opposition=-.45f;break;
                    case "fist": curls=new(.98f,1,1,1);thumb=.81f;spread=Vector4.zero;opposition=.90f;break;
                    case "clasp": curls=new(.72f,.80f,.84f,.88f);thumb=.52f;spread=new(0.02f,0,-0.01f,-0.025f);opposition=.52f;break;
                    default: curls=new(.19f,.25f,.33f,.40f);thumb=.24f;spread=new(0.045f,0.01f,-0.02f,-0.05f);opposition=.26f;break;
                }
            }

            internal void ActingPose(string pose,float amount,float dt)
            {
                amount=Mathf.Clamp01(amount);
                if(amount<.001f){actingReady=false;return;}
                ActingPreset(pose,out var curl,out var thumb,out var spread,out var opposition);
                var follow=1-Mathf.Exp(-Mathf.Max(0,dt)*21);
                if(!actingReady)
                {
                    for(int i=0;i<5;i++)for(int j=0;j<3;j++)
                        actingAngles[i,j]=digits[i]?.angle[j]??0;
                    Array.Clear(actingSpreads,0,actingSpreads.Length);
                    actingOpposition=0;actingReady=true;
                }
                actingOpposition=Mathf.Lerp(actingOpposition,45*opposition*amount,follow);
                for(int i=0;i<5;i++)
                {
                    var digit=digits[i];if(digit==null)continue;
                    var closing=i==4?thumb:curl[i];
                    actingSpreads[i]=Mathf.Lerp(actingSpreads[i],i==4?0:spread[i]*Mathf.Rad2Deg*amount,follow);
                    for(int j=0;j<3;j++)
                    {
                        var degrees=pose=="fist"?FistAngles[i][j]:ClosedAngles[i][j];
                        var angle=Mathf.Lerp(digit.angle[j],degrees*closing,amount);
                        actingAngles[i,j]=Mathf.Lerp(actingAngles[i,j],angle,follow);
                        var turn=Quaternion.AngleAxis(actingAngles[i,j],digit.flex[j]);
                        if(j==0)
                            turn=Quaternion.AngleAxis(i==4?actingOpposition:actingSpreads[i],
                                i==4?digit.opposition:digit.normal[j])*turn;
                        digit.bones[j].localRotation=digit.rest[j]*turn;
                    }
                }
                SeparatePads();
            }

            internal void PointIndex(Vector3 pad)
            {
                var digit=digits[0];if(digit==null)return;
                for(var i=0;i<3;i++)digit.bones[i].localRotation=digit.rest[i]*Quaternion.AngleAxis(7,digit.flex[i]);
                digit.ReachPad(pad,false,18);
                SeparatePads();
            }
            internal void Visible(bool active)
            {
                frame.gameObject.SetActive(active);upper.gameObject.SetActive(active);forearm.gameObject.SetActive(active);if(viewArm)viewArm.gameObject.SetActive(active);if(najinArm)najinArm.gameObject.SetActive(active);if(!active)ContactActive=false;
            }
            readonly Quaternion[] savedFold=new Quaternion[15];
            float PadDistance(Vector3[] targets){
                float worst=0;
                for(int j=0;j<5;j++)worst=Mathf.Max(worst,Vector3.Distance(DigitPad(j),targets[j]));
                return worst;
            }
            // A single blocked finger cannot pass its neighbour. Try a simultaneous
            // fold from the open hand, committing only a closer, uncrowded solution.
            void RefitRow(Vector3[] targets){
                for(int i=0;i<5;i++)if(digits[i]==null)return;
                float before=PadDistance(targets),overlap=JointOverlap();
                for(int k=0;k<15;k++){
                    var d=digits[k/3];
                    int j=k%3;
                    savedFold[k]=d.bones[j].localRotation;
                    d.bones[j].localRotation=d.rest[j]*Quaternion.AngleAxis(ClosedAngles[k/3][j]*.36f,d.flex[j]);
                }
                Contacts(targets,false);
                SeparatePads();
                Settle(targets);
                if(PadDistance(targets)>=before||JointOverlap()>overlap+.00001f){
                    for(int k=0;k<15;k++)digits[k/3].bones[k%3].localRotation=savedFold[k];
                }
            }
            internal Vector3 BraceReach(Vector3[] pads){
                // Find the nearest wrist shift satisfying the finger reach
                // limits. During inspection the wrist limit may change even
                // while the switch and moulding stay fixed in prop space.
                if(pads==null)return Vector3.zero;
                var shift=Vector3.zero;
                for(int i=3;i>=0;i--){
                    var d=digits[i];
                    if(d==null)continue;
                    var baseJoint=d.bones[0].position;
                    var middle=d.bones[1].position;
                    var end=d.bones[2].position;
                    float span=Vector3.Distance(baseJoint,middle)+Vector3.Distance(middle,end)+Vector3.Distance(end,d.Pad);
                    var arm=pads[i]-baseJoint-shift;
                    shift+=arm-Vector3.ClampMagnitude(arm,Mathf.Max(0,span-.00075f));
                }
                return Vector3.ClampMagnitude(shift,.009f);
            }
            internal Vector3 ReviewThumb(int segment)=>digits[4].bones[segment].position;
            internal Vector3 ReviewBone(int finger,int segment)=>digits[finger]?.bones[segment].position??PalmContact;
            internal Transform ReviewJoint(int digit,int bone)=>digits[digit]?.bones[bone];
            internal Vector3 DigitPad(int digit)=>digits[digit]?.Pad ?? PalmContact;
            // Distal pads have finite width even when two IK targets coincide.
            // Preserve the index contact. Spread the other fingers
            // from their knuckles, without stretching their phalanges.
            // Review-only search. Keep every authored contact fixed and rotate the
            // wrist around the palm. Restore the complete pose before rendering.
            internal Vector3 ReviewWrist(Vector3[] targets,out float peak){
                var start=frame.rotation;
                var position=frame.position;
                var anchor=PalmContact;
                var pose=new Quaternion[15];
                for(int k=0;k<15;k++)pose[k]=digits[k/3].bones[k%3].localRotation;
                void Restore(){
                    frame.SetPositionAndRotation(position,start);
                    for(int k=0;k<15;k++)digits[k/3].bones[k%3].localRotation=pose[k];
                }
                float Worst(){
                    float gap=JointOverlap()*2;
                    for(int j=0;j<5;j++)gap=Mathf.Max(gap,Vector3.Distance(DigitPad(j),targets[j]));
                    return gap;
                }
                peak=Worst();
                float score=peak;
                var best=palmRoll;
                var basis=start*Quaternion.Inverse(Quaternion.Euler(palmRoll));
                try{
                    for(int step=8;step>=2&&peak>.00027f;step/=2){
                        var center=best;
                        for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++)for(int c=-1;c<=1;c++){
                            var candidate=center+new Vector3(a,b,c)*step;
                            if(candidate.sqrMagnitude>42*42||(candidate-palmRoll).sqrMagnitude>18*18)continue;
                            Restore();
                            frame.rotation=basis*Quaternion.Euler(candidate);
                            frame.position+=anchor-PalmContact;
                            Contacts(targets,false);
                            SeparatePads();
                            Settle(targets);
                            float gap=Worst();
                            float cost=gap+.000009f*(candidate-palmRoll).magnitude;
                            if(cost<score){score=cost;peak=gap;best=candidate;}
                        }
                    }
                    return best;
                }finally{Restore();}
            }

            internal float PadOverlap()
            {
                float depth=0;
                for(int i=0;i<5;i++)for(int j=i+1;j<5;j++)
                    if(digits[i]!=null&&digits[j]!=null)
                        depth=Mathf.Max(depth,.011f*digitScale-Vector3.Distance(digits[i].Pad,digits[j].Pad));
                return depth;
            }

            // Also test phalanges. A pair of clear tips can still cross at the middle joint.
            static Vector3 SampleDigit(Digit d,int k){
                if(k==4)return d.Pad;
                if(k==3)return (d.bones[2].position+d.Pad)*.5f;
                if(k==2)return d.bones[2].position;
                if(k==1)return (d.bones[1].position+d.bones[2].position)*.5f;
                return d.bones[1].position;
            }

            static float Closest(Digit a,Digit b,out int ia,out int ib){
                ia=ib=4;
                // The solver changes bones between trials, never within a pair test.
                // Read each transform once and keep all 25 distances in the same order.
                var endA=a.Pad;
                var endB=b.Pad;
                float distance=(endA-endB).sqrMagnitude;
                if(distance>.055f*.055f)return distance;
                var a1=a.bones[1].position;var a2=a.bones[2].position;
                var b1=b.bones[1].position;var b2=b.bones[2].position;
                System.ReadOnlySpan<Vector3> rowA=stackalloc Vector3[5]{a1,(a1+a2)*.5f,a2,(a2+endA)*.5f,endA};
                System.ReadOnlySpan<Vector3> rowB=stackalloc Vector3[5]{b1,(b1+b2)*.5f,b2,(b2+endB)*.5f,endB};
                for(int k=0;k<=4;k++){
                    var p=rowA[k];
                    for(int j=0;j<=4;j++){
                        var d=(p-rowB[j]).sqrMagnitude;
                        if(d<distance){distance=d;ia=k;ib=j;}
                    }
                }
                return distance;
            }

            // The left palm is mirrored. Rotate in each link's own space to
            // respect that reflection, including when the wrist turns over.
            // Every finger starts from its bind rotations on every pass.
            internal void SeatHilt(Vector3 center,Quaternion turn,Vector3[] bends,Vector3[] tips){
                for(int i=0;i<5;i++){
                    var digit=digits[i];
                    if(digit==null)continue;
                    for(int j=0;j<3;j++){
                        var joint=digit.bones[j];
                        joint.localRotation=digit.rest[j];
                        var end=j<2?digit.bones[j+1].position:digit.Pad;
                        var target=j<2?center+turn*(bends[i*2+j]*.001f):tips[i];
                        var from=joint.InverseTransformVector(end-joint.position);
                        var to=joint.InverseTransformVector(target-joint.position);
                        joint.localRotation*=Quaternion.FromToRotation(from,to);
                    }
                }
            }

            // A round handle permits slight tangential travel. Keep the grip radius
            // fixed, preserve digit order and reject candidates that crowd a neighbour.
            internal void WrapHandle(Vector3[] targets, Vector3 center, Vector3 axis){
                Settle(targets);
                for(int i=0;i<5;i++){
                    var d=digits[i];
                    if(d==null)continue;
                    var original=targets[i];
                    float best=(d.Pad-original).sqrMagnitude;
                    const float tolerance=.00028f;
                    if(best<tolerance*tolerance)continue;
                    var offset=original-center;
                    var slide=Vector3.Dot(d.Pad-original,axis)>=0?.0035f:-.0035f;
                    var arc=Vector3.Dot(d.Pad-original,Vector3.Cross(axis,offset))>=0?14f:-14f;
                    for(int k=0;k<8;k++){
                        float spin=k==0||k==5?0:k==1||k==2||k==6?arc:-arc;
                        float shift=k==0||k==2||k==4?slide:k<5?0:-slide;
                        Vector3 point=center+Quaternion.AngleAxis(spin,axis)*offset+axis*shift;
                        var a=d.bones[0].localRotation;
                        var b=d.bones[1].localRotation;
                        var c=d.bones[2].localRotation;
                        float allowed=Mathf.Max(1e-9f,Crowding(i));
                        d.FoldToRadius(point,i==4,k%3);
                        d.ReachPad(point,i==4,8);
                        float error=(d.Pad-point).sqrMagnitude;
                        if(error<best&&Crowding(i)<=allowed){
                            targets[i]=point;
                            best=error;
                            if(best<tolerance*tolerance)break;
                        }else{
                            d.bones[0].localRotation=a;
                            d.bones[1].localRotation=b;
                            d.bones[2].localRotation=c;
                        }
                    }
                }
            }

            internal void Settle(Vector3[] targets){
                if(targets==null)return;
                // Choose a feasible fold before aiming the base joint. The same
                // fingertip can be reached by several folds, some crossing a neighbour.
                for(int pass=0;pass<2;pass++)for(int n=0;n<5;n++){
                    int i=pass==0?n:4-n;
                    var d=digits[i];
                    if(d==null)continue;
                    var point=targets[i];
                    float best=(d.Pad-point).sqrMagnitude;
                    float tolerance=.00038f*digitScale;
                    if(best<tolerance*tolerance||pass>0&&best<.000001f*digitScale*digitScale)continue;
                    var a=d.bones[0].localRotation;
                    var b=d.bones[1].localRotation;
                    var c=d.bones[2].localRotation;
                    float allowed=Mathf.Max(1e-9f,Crowding(i));
                    for(int trial=0;trial<9;trial++){
                        d.bones[0].localRotation=a;
                        d.bones[1].localRotation=b;
                        d.bones[2].localRotation=c;
                        if(trial>=6)d.FoldToRadius(point,i==4,trial-6);
                        else if(trial>0){
                            float curl=trial==1?.45f:trial==2?.93f:trial==3?.14f:trial==4?.67f:.31f;
                            for(int j=0;j<3;j++)d.bones[j].localRotation=d.rest[j]*Quaternion.AngleAxis(ClosedAngles[i][j]*curl,d.flex[j]);
                        }
                        if(i==4&&trial>0&&trial<6){
                            float opposition=trial==1?27:trial==2?42:trial==3?-18:trial==4?12:52;
                            d.bones[0].localRotation*=Quaternion.AngleAxis(opposition,d.opposition);
                        }
                        if(trial<6)d.ReachPad(point,i==4,trial<4?18:28);
                        var x=d.bones[0].localRotation;
                        var y=d.bones[1].localRotation;
                        var z=d.bones[2].localRotation;
                        for(int step=4;step>0;step--){
                            float t=step*.25f;
                            d.bones[0].localRotation=Quaternion.Slerp(a,x,t);
                            d.bones[1].localRotation=Quaternion.Slerp(b,y,t);
                            d.bones[2].localRotation=Quaternion.Slerp(c,z,t);
                            float error=(d.Pad-point).sqrMagnitude;
                            if(error>=best)continue;
                            float crowd=Crowding(i);
                            if(crowd>allowed){
                                // Swivel the curved finger around its own root-to-pad ray.
                                // The tip stays in place as the middle joint clears its neighbour.
                                var pivot=d.bones[0];
                                var ray=pivot.InverseTransformVector(d.Pad-pivot.position).normalized;
                                var start=pivot.localRotation;
                                for(int k=1;k<=6&&crowd>allowed;k++){
                                    float swing=((k+1)/2)*8*(k%2==0?-1:1);
                                    var angle=start*Quaternion.AngleAxis(swing,ray);
                                    if(Quaternion.Angle(angle,d.rest[0])>(i==4?75:90))continue;
                                    pivot.localRotation=angle;
                                    crowd=Crowding(i);
                                }
                                if(crowd>allowed)continue;
                                error=(d.Pad-point).sqrMagnitude;
                                if(error>=best)continue;
                            }
                            best=error;allowed=Mathf.Max(1e-9f,crowd);
                            a=d.bones[0].localRotation;b=d.bones[1].localRotation;c=d.bones[2].localRotation;
                            break;
                        }
                        if(best<tolerance*tolerance)break;
                    }
                    d.bones[0].localRotation=a;d.bones[1].localRotation=b;d.bones[2].localRotation=c;
                }
            }
            internal float JointOverlap(){
                float depth=0;
                for(int i=1;i<5;i++)for(int j=0;j<i;j++)
                    if(digits[i]!=null&&digits[j]!=null)
                        depth=Mathf.Max(depth,.011f*digitScale-Mathf.Sqrt(Closest(digits[i],digits[j],out _,out _)));
                return depth;
            }

            // A moving trigger translates a pad along its rail; rotating
            // the mirrored links alone cannot follow the last millimetres.
            // Keep each phalanx the same length, correct only the local
            // remainder and reject a pose that worsens neighbouring contact.
            void FollowLeftGrip(Vector3[] pads){
                for(int i=0;i<5;i++){
                    var d=digits[i];
                    if(d==null)continue;
                    var tip=d.Pad;
                    float initial=(tip-pads[i]).sqrMagnitude;
                    if(initial<=.0004f*.0004f||initial>.006f*.006f)continue;
                    var a=d.bones[0];var b=d.bones[1];var c=d.bones[2];
                    var qa=a.localRotation;var qb=b.localRotation;var qc=c.localRotation;
                    float crowd=Crowding(i);
                    d.ReachPad(pads[i],i==4,3);
                    a.localRotation=Quaternion.RotateTowards(qa,a.localRotation,4);
                    b.localRotation=Quaternion.RotateTowards(qb,b.localRotation,5);
                    c.localRotation=Quaternion.RotateTowards(qc,c.localRotation,4);
                    if((d.Pad-pads[i]).sqrMagnitude>=initial||Crowding(i)>crowd+1e-9f){
                        a.localRotation=qa;b.localRotation=qb;c.localRotation=qc;
                    }
                }
            }
            float Crowding(int i){
                float score=0;
                for(int j=0;j<5;j++){
                    if(i==j||digits[j]==null)continue;
                    float depth=Mathf.Max(0,.0112f*digitScale-Mathf.Sqrt(Closest(digits[i],digits[j],out _,out _)));
                    score+=depth*depth;
                }
                return score;
            }
            static readonly Vector3[] axes={Vector3.right,Vector3.up,Vector3.forward};
            void RelaxKnuckles(){
                for(int pass=0;pass<3;pass++){
                    bool changed=false;
                    for(int i=4;i>=1;i--){
                        var d=digits[i];
                        if(d==null)continue;
                        float best=Crowding(i);
                        if(best<1e-8f)continue;
                        var root=d.bones[0];
                        var start=root.localRotation;
                        var choice=start;
                        for(int angle=3;angle<=15&&best>1e-8f;angle+=3){
                            foreach(var axis in axes)for(int sign=-1;sign<=1;sign+=2){
                                var candidate=start*Quaternion.AngleAxis(sign*angle,axis);
                                float limit=Mathf.Max(i==4?80:96,Quaternion.Angle(start,d.rest[0])+3);
                                if(Quaternion.Angle(candidate,d.rest[0])>limit)continue;
                                root.localRotation=candidate;
                                float score=Crowding(i);
                                if(score<best){choice=candidate;best=score;changed=true;}
                            }
                        }
                        root.localRotation=choice;
                        if(best>1e-8f){
                            var middle=d.bones[1];
                            var original=middle.localRotation;
                            var selected=original;
                            for(int delta=2;delta<=12&&best>1e-8f;delta+=2)
                                for(int sign=-1;sign<=1;sign+=2){
                                    middle.localRotation=original*Quaternion.AngleAxis(sign*delta,d.flex[1]);
                                    float score=Crowding(i);
                                    if(score<best){selected=middle.localRotation;best=score;changed=true;}
                                }
                            middle.localRotation=selected;
                        }
                    }
                    if(!changed||JointOverlap()<.0002f)break;
                }
            }

            internal void SeparatePads()
            {
                for(int step=0;step<8;step++){
                    bool changed=false;
                    for(int i=1;i<5;i++){
                        var d=digits[i];
                        if(d==null)continue;
                        var root=d.bones[0];
                        for(int j=0;j<i;j++){
                            var neighbor=digits[j];
                            if(neighbor==null)continue;
                            var distance=Closest(d,neighbor,out int k,out int l);
                            if(distance>=.011f*.011f*digitScale*digitScale)continue;
                            var from=SampleDigit(d,k);
                            var other=SampleDigit(neighbor,l);
                            var delta=from-other;
                            var spread=(root.position-neighbor.bones[0].position).normalized;
                            var direction=delta.sqrMagnitude<1e-8f?spread:delta.normalized;
                            var goal=other+direction*(.0113f*digitScale);
                            var turn=Quaternion.FromToRotation(from-root.position,goal-root.position);
                            var previous=root.localRotation;
                            var goalWorld=Quaternion.RotateTowards(Quaternion.identity,turn,5f)*root.rotation;
                            root.localRotation=Quaternion.RotateTowards(d.rest[0],
                                Quaternion.Inverse(root.parent.rotation)*goalWorld,i==4?75:90);
                            if(Closest(d,neighbor,out _,out _)<=distance||
                                (d.Pad-neighbor.Pad).sqrMagnitude<Mathf.Min(distance,.011f*.011f*digitScale*digitScale))
                                root.localRotation=previous;
                            else changed=true;
                        }
                    }
                    if(!changed)break;
                }
                // If several joints crowd the same finger, resolve them together.
                // Keep the anchored index fixed and choose the smallest useful rotation.
                if(JointOverlap()>.0002f)RelaxKnuckles();

            }

            internal void Contacts(Vector3[] targets,bool pinch,float weight=1)
            {
                if(targets==null || weight<=0)return;
                if(pinch)for(var finger=1;finger<=3;finger++)for(var joint=0;joint<3;joint++)
                    digits[finger].bones[joint].localRotation=digits[finger].rest[joint]*Quaternion.AngleAxis(ClosedAngles[finger][joint]*.64f,digits[finger].flex[joint]);
                for(var i=0;i<5;i++){
                    var digit=digits[i];
                    if(digit==null||pinch&&i!=0&&i!=4)continue;
                    // Fingers arrive in sequence rather than closing as a rigid clamp.
                    float delay=i==4?.135f:i==0?.085f:(3-i)*.024f;
                    float amount=pinch?weight:Mathf.SmoothStep(0,1,Mathf.InverseLerp(delay,1,weight));
                    digit.ReachPad(Vector3.Lerp(digit.Pad,targets[i],amount),i==4,pinch?16:12);
                }
            }

            internal int FixtureContactCount { get; private set; }
            internal float FixturePenetration { get; private set; }

            internal void WrapFixture(ValleyFixture item,Vector3 anchor,bool pinch,float weight)
            {
                FixtureContactCount=0;
                FixturePenetration=0;
                var dish=item.RimGrip||item.RoundGrip?item:null;
                var up=item.transform.up;
                var radial=Vector3.ProjectOnPlane(frame.position-item.transform.position,up).normalized;
                if(radial.sqrMagnitude<.01f)radial=item.transform.right*side;
                var around=Vector3.Cross(up,radial)*side;
                float probe=Mathf.Max(.18f,item.size.magnitude*.65f);
                for(int i=0;i<digits.Length;i++)
                {
                    var digit=digits[i];
                    if(digit==null || pinch&&i!=0&&i!=4)continue;
                    bool thumb=i==4;
                    var normal=thumb?radial:pinch?-radial:(around-radial*.36f).normalized;
                    // Sample separate rows. The thumb opposes the index on a narrow
                    // object and rests higher than the wrapping fingers on a handle.
                    float height=pinch?0:thumb?.022f:.016f-i*.019f;
                    Vector3 pad;
                    if(item.RimGrip)
                        pad=item.RimPad(i);
                    else if(item.RoundGrip)
                        pad=item.RoundPad(i);
                    else
                    {
                        var row=anchor+up*height;
                        if(!item.GripSurface(row+normal*probe,-normal,probe+.12f,out var surface))continue;
                        pad=surface+normal*(viewSolve?.005f:.002f);
                    }
                    if(dish && digit.DishOverlap(dish)>.001f)
                    {
                        // Start from the clear open pose when an early closing
                        // keyframe would already put a joint inside the dish.
                        for(int joint=0;joint<3;joint++)
                            digit.bones[joint].localRotation=digit.rest[joint];
                    }
                    digit.ReachPad(Vector3.Lerp(digit.Pad,pad,weight),thumb,10,dish);
                    if(dish)FixturePenetration=Mathf.Max(FixturePenetration,digit.DishOverlap(dish));
                    if(Vector3.Distance(digit.Pad,pad)<.020f)FixtureContactCount++;
                }
            }

            internal Vector3 ThumbTip => digits[4].bones[2].TransformPoint(digits[4].tip);
            internal void BicycleDigits(Vector3 thumb,float press,Vector3 lever,float brake,float dt)
            {
                var digit=digits[4];
                digit.ReachPad(thumb,true,8);
                if(brake>.01f)for(var i=0;i<2;i++)
                    digits[i].FollowButton(lever+frame.right*(i==0?-.006f:.012f),brake*.85f);
            }

            static void Segment(Transform segment, Vector3 from, Vector3 to, float thickness)
            {
                var line=from-to;
                segment.SetPositionAndRotation(from,Quaternion.LookRotation(line,Vector3.up));
                segment.localScale=new Vector3(thickness,thickness,line.magnitude);
            }
        }

        public Transform view;
        public Chain left, right;
        public int ArticulatedJoints { get; private set; }
        public Chain femaleLeft,femaleRight;
        public bool FemaleWeaponHands {get;private set;}
        static readonly int thumbR=Shader.PropertyToID("_ThumbContactR"),thumbL=Shader.PropertyToID("_ThumbContactL");
        static readonly int palmR=Shader.PropertyToID("_PalmShadeRight"),palmL=Shader.PropertyToID("_PalmShadeLeft");
        static readonly Vector4 noContact=new(0,0,0,1);
        static void ClearContactShade(){
            Shader.SetGlobalVector(thumbR,noContact);Shader.SetGlobalVector(thumbL,noContact);
            Shader.SetGlobalVector(palmR,noContact);Shader.SetGlobalVector(palmL,noContact);
        }
        internal void HideViewArms(){
            static void Hide(Chain chain){
                if(chain==null)return;
                if(chain.upper.gameObject.activeSelf)chain.upper.gameObject.SetActive(false);
                if(chain.forearm.gameObject.activeSelf)chain.forearm.gameObject.SetActive(false);
                if(chain.viewArm&&chain.viewArm.gameObject.activeSelf)chain.viewArm.gameObject.SetActive(false);
                if(chain.najinArm&&chain.najinArm.gameObject.activeSelf)chain.najinArm.gameObject.SetActive(false);
            }
            Hide(left);Hide(right);Hide(femaleLeft);Hide(femaleRight);
        }
        public float LoadingIndexError {get;private set;}
        public float LoadingThumbError {get;private set;}
        internal Chain CurrentLeft=>FemaleWeaponHands?femaleLeft:left;
        internal Chain CurrentRight=>FemaleWeaponHands?femaleRight:right;
        internal Chain WeaponLeft=>femaleLeft ?? left;
        internal Chain WeaponRight=>femaleRight ?? right;

        void Awake()
        {
            if(ValleyNajinAssets.Available){
                var owned=canonicalMeshes;
                Chain Canonical(Chain old){
                    var frame=new GameObject(old.side<0?"Najin left hand":"Najin right hand").transform;frame.SetParent(old.frame.parent,false);
                    var model=ValleyNajinAssets.Hand(frame,owned);
                    var chain=new Chain{frame=frame,model=model,upper=Instantiate(old.upper,old.upper.parent),forearm=Instantiate(old.forearm,old.forearm.parent),side=old.side,female=true};
                    chain.upper.GetComponent<Renderer>().enabled=false;chain.forearm.GetComponent<Renderer>().enabled=false;
                    chain.Calibrate();chain.Visible(false);old.Visible(false);return chain;
                }
                left=Canonical(left);right=Canonical(right);femaleLeft=left;femaleRight=right;
                ArticulatedJoints=16;return;
            }
            left.Calibrate();
            right.Calibrate();
            var yunmi=Resources.Load<GameObject>("ValleyHands/yunmi-hand-right");
            var approved=yunmi?yunmi:Resources.Load<GameObject>("ValleyHands/female-weapon-hand-right");
            if(approved){femaleLeft=FemaleChain(left,approved);femaleRight=FemaleChain(right,approved);}
            if(yunmi){left.Visible(false);right.Visible(false);left=femaleLeft;right=femaleRight;}
            ArticulatedJoints=right.model.GetComponentsInChildren<Transform>(true).Count(t=>
              t.name=="Wrist" || t.name.Contains(".MCP") || t.name.Contains(".PIP") || t.name.Contains(".DIP") || t.name.Contains(".CMC") || t.name.Contains(".IP") || t.name.EndsWith("01",StringComparison.Ordinal) ||
              t.name.EndsWith("02",StringComparison.Ordinal) || t.name.EndsWith("03",StringComparison.Ordinal));
        }

        Chain FemaleChain(Chain source,GameObject approved)
        {
            var frame=new GameObject(source.side<0 ? "Female weapon hand left" : "Female weapon hand right").transform;
            frame.SetParent(source.frame.parent,false);
            var model=Instantiate(approved,frame).transform;model.localPosition=Vector3.zero;model.localRotation=Quaternion.identity;model.localScale=Vector3.one;
            var materials=source.model.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r=>r.sharedMaterials).ToArray();
            var skin=materials.FirstOrDefault(m=>m&&m.name.Contains("Skin",StringComparison.OrdinalIgnoreCase)) ?? materials.First();
            var nail=materials.FirstOrDefault(m=>m&&m.name.Contains("Solid",StringComparison.OrdinalIgnoreCase)) ?? skin;
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>approved.name.Contains("yunmi")?ValleyYunmi.Skin:m&&m.name.Contains("nail",StringComparison.OrdinalIgnoreCase)?nail:skin).ToArray();
                renderer.updateWhenOffscreen=false;
            }
            var upper=Instantiate(source.upper,source.upper.parent);var forearm=Instantiate(source.forearm,source.forearm.parent);
            upper.name="Yunmi upper sleeve";forearm.name="Yunmi forearm sleeve";
            if(approved.name.Contains("yunmi")){upper.GetComponent<Renderer>().sharedMaterial=ValleyYunmi.Colour;forearm.GetComponent<Renderer>().sharedMaterial=ValleyYunmi.Colour;}
            var chain=new Chain{frame=frame,model=model,upper=upper,forearm=forearm,side=source.side,female=true};
            chain.Calibrate();chain.Visible(false);return chain;
        }

        bool femaleSleevesReady;
        // Construct the skinned forearms with the character while the stage
        // is loading. A newly created renderer must not be visible to the
        // aerial camera, and no gesture, gait or hand blend is advanced here.
        internal void PrepareSleeves(ValleyGearAssets assets){
            if(femaleSleevesReady||!ValleyNajinAssets.Available)return;
            FitSleeves(assets);
            left.Visible(false);
            right.Visible(false);
        }

        void FitSleeves(ValleyGearAssets assets)
        {
            if(ValleyNajinAssets.Available){
                if(!femaleSleevesReady){foreach(var chain in new[]{left,right})chain.najinArm=ValleyNajinViewArm.Create(chain.upper.parent,chain.side);femaleSleevesReady=true;}
                return;
            }
            if(femaleSleevesReady||femaleLeft==null||assets.Data.femaleUpper<0||assets.Data.femaleUpper==assets.Data.femaleForearm)return;
            foreach(var chain in new[]{femaleLeft,femaleRight})
            {
                var upper=chain.upper;var forearm=chain.forearm;
                chain.upper=assets.NewPart(assets.Data.femaleUpper,upper.parent,"Female upper sleeve");
                chain.forearm=assets.NewPart(assets.Data.femaleForearm,forearm.parent,"Female forearm sleeve");
                chain.upper.GetComponent<Renderer>().sharedMaterial=upper.GetComponent<Renderer>().sharedMaterial;
                chain.forearm.GetComponent<Renderer>().sharedMaterial=forearm.GetComponent<Renderer>().sharedMaterial;
                chain.upper.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                chain.forearm.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                chain.Visible(false);upper.gameObject.SetActive(false);forearm.gameObject.SetActive(false);
                chain.viewArm=ValleyYunmiViewArm.Create(chain.upper.parent,ValleyYunmi.ViewArmMesh);
                if(chain.viewArm){chain.upper.GetComponent<Renderer>().enabled=false;chain.forearm.GetComponent<Renderer>().enabled=false;}
                Destroy(upper.gameObject);Destroy(forearm.gameObject);
            }
            femaleSleevesReady=true;
        }

        void UseFemale(bool active)
        {
            active&=femaleLeft!=null&&femaleRight!=null;
            // Both selectors point to the same canonical pair on the live
            // rig. Hiding that pair once per frame reset the elbow plane,
            // the palm frame and the sleeve twist even on a steady hold.
            if(active==FemaleWeaponHands&&ReferenceEquals(left,femaleLeft)&&ReferenceEquals(right,femaleRight)&&
               view.GetComponentInParent<ValleyYunmi>() is ValleyYunmi avatar&&!avatar.ThirdPerson)return;
            FemaleWeaponHands=active;
            if(active){left.Visible(false);right.Visible(false);}
            else {femaleLeft?.Visible(false);femaleRight?.Visible(false);}
        }

        internal void HoldPhone(Transform phone,Vector3[] tips,float dt,ValleyGearAssets gear)
        {
            FitSleeves(gear);
            UseFemale(true);
            CurrentRight.Visible(false);
            float roll=Mathf.InverseLerp(-.122f,.003f,phone.InverseTransformPoint(tips[4]).x);
            var palm=phone.TransformPoint(-.107f-.031f*roll,-.217f,-.016f-.029f*roll);
            var rotation=Quaternion.LookRotation(phone.TransformDirection(new Vector3(.7f,.68f,.16f)),-phone.forward);
            // Rotate around the left edge so the index through little fingers stay behind the keypad.
            rotation=Quaternion.AngleAxis(-24*roll,phone.up)*rotation;
            CurrentLeft.Drive(view,palm,.52f,1,dt,true,new ValleyHandContact(palm,rotation,1,true));
            CurrentLeft.Contacts(tips,false);
        }

        // Some general-purpose props have their authored control inside
        // the solid. Point the reach at the near face of the same local
        // hitboxes used by WrapFixture, even while pickup disables physics.
        // The authored dish rims, handles and interaction switches keep
        // their own sockets. The fingertips still wrap the original rows.
        Vector3 FixturePalm(ValleyFixture item,Vector3 point,Vector3 approach,bool pinch,float weight){
            var toward=view.TransformPoint(new Vector3(approach.sqrMagnitude<.01f?.18f:0,-.23f,.02f))-point;
            if(toward.sqrMagnitude<.0001f)return point;
            var dir=(toward.normalized+approach*.78f).normalized;
            float probe=Mathf.Max(.22f,item.size.magnitude+.035f);
            if(!item.GripSurface(point+dir*probe,-dir,probe+.03f,out var face))return point;
            float depth=Vector3.Dot(face-point,dir)+(pinch?.018f:.011f);
            // A separate handle across open air must not pull the arm
            // off the intended contact when a fixture has multiple boxes.
            if(depth<=0||depth>.125f)return point;
            return point+dir*(Mathf.Min(depth,.087f)*weight);
        }

        float swimHandBlend,ledgeEase;

        public void Drive(ValleyFixture item,float progress,float grasp,ValleyEquipment tool,bool swim,float gait,float dt,bool riding=false)
        {
            if(!riding)HideCycleHands();
            bool enabled = item != null && progress>.03f;
            bool handle=!enabled && tool.Visible;
            if(!handle||riding)ClearContactShade();
            swimHandBlend=Mathf.MoveTowards(swimHandBlend,swim&&!enabled&&!handle?1:0,dt*4);
            bool stroke=!enabled && !handle && swimHandBlend>.001f;
            FitSleeves(tool.Assets);
            if(!enabled&&!swim&&view.GetComponentInParent<ValleyPlayer>() is ValleyPlayer wielder&&wielder.CloseWeapon){
                UseFemale(true);
                (riding?CurrentRight:CurrentLeft).Visible(false);
                wielder.melee.Hands(riding?CurrentLeft:CurrentRight,view,dt,riding,gait);
                return;
            }
            UseFemale(handle);
            bool useLeft=enabled && item.kind=="door";
            var mainChain=riding?CurrentLeft:useLeft ? left : FemaleWeaponHands ? femaleRight : right;
            var supportChain=riding?CurrentRight:useLeft ? right : FemaleWeaponHands ? femaleLeft : left;
            bool scanned=handle&&tool.FittedGrip(false)!=null;
            bool belt=handle&&!riding&&ValleyEagle.IsBeltGun(tool.Selected);
            // On the bike the right hand belongs to the steering animation.
            // Do not run a second hidden support-arm IK and shade the gun
            // against a nonexistent right palm between loading operations.
            bool freeSupport=!riding||handle&&tool.Action.Length>0;
            if(!freeSupport)supportChain.Visible(false);
            bool cycleWand=handle&&riding&&tool.Selected==30;
            bool fittedWand=cycleWand&&tool.eagle.kit.RiderGrip;
            int shape=handle&&(scanned||belt||!riding&&(!tool.Busy||tool.ToyFeeding)||cycleWand&&tool.eagle.kit.HoldingWand)&&!tool.LoadingCar?tool.Selected:0;
            mainChain.ShapeGrip(shape,false,dt);
            // A busy toy clears its fixed handle shape. Keep a separate
            // grip key while the support hand is on the moving cassette.
            bool carrier=handle&&!riding&&(tool.Selected is 2 or 3)&&tool.CartridgeClasp>.998f;
            supportChain.ShapeGrip(riding?0:carrier?tool.Selected:shape,true,dt);
            if(scanned){
                mainChain.SurfacePose(tool,false);
                if(!riding)supportChain.SurfacePose(tool,true);
            }
            // Reserve the world shoulder for the third-person cradle. The
            // view arms must originate below the eye during a quick turn.
            mainChain.fixedShoulder=supportChain.fixedShoulder=handle&&tool.FlagSelected&&
                view.GetComponentInParent<ValleyYunmi>() is ValleyYunmi avatar&&avatar.ThirdPerson;
            if(riding&&handle&&tool.RifleServiceHand is ValleyHandContact feed){
                // Leave the stock in the left hand. Only the right hand visits the feed gate.
                var grip=tool.MainHand;
                mainChain.Drive(view,grip.Point,.94f,tool.Draw,dt,true,grip);
                var gate=tool.RifleDoorPad??tool.WeaponRoot.TransformPoint(new Vector3(.075f,.055f,.24f));
                var weight=tool.RifleServiceWeight;
                var point=Vector3.Lerp(gate+tool.WeaponRoot.right*.035f,feed.Point,weight);
                var rightGrip=new ValleyHandContact(point,feed.Rotation,1,true,feed.IndexPad);
                bool pinchFeed=weight>.95f&&tool.LoadingCar&&!tool.LoadingPush;
                supportChain.Drive(view,point,.45f,tool.Draw,dt,true,rightGrip,-1,pinchFeed);
                if(pinchFeed)supportChain.Contacts(tool.FingerTargets(false),true);
                else if(tool.RifleDoorPad is Vector3 latch)supportChain.PointIndex(latch);
                else if(tool.LoadingPush)supportChain.PointIndex(tool.LoadingPushPoint);
                return;
            }
            ValleyHandContact? main=handle ? (tool.RifleServiceHand ?? tool.MainHand) : null;
            if(main.HasValue&&FemaleWeaponHands)
            {
                var grip=tool.FitPalm(main.Value,false);
                // Keep the loading pinch and door targets on the prop while the wrist clears the housing.
                var shift=tool.ServiceOffset(false);
                if(tool.RifleServiceHand.HasValue)shift*=Mathf.Lerp(1,.5f,tool.RifleServiceWeight);
                main=new ValleyHandContact(grip.Point+shift,grip.Rotation,grip.Weight,grip.Anchored,grip.IndexPad);
            }
            var anchor=enabled ? item.Contact : main?.Point ?? Stroke(1,gait);
            var wide=enabled && item.portable && !item.small ? Mathf.Clamp(item.size.x*.30f,.16f,.31f) : 0;
            var across=enabled ? item.transform.right : view.right;
            bool pinch=enabled && item.portable && item.small && Mathf.Min(item.size.x,item.size.z)<.065f
                && !item.RimGrip && !item.RoundGrip && item.kind is not ("cup" or "flask");
            if(enabled && item.RimGrip)
                main=new ValleyHandContact(anchor,Quaternion.LookRotation(item.transform.forward,-across),1,true);
            else if(enabled && item.RoundGrip)
                main=new ValleyHandContact(anchor,Quaternion.LookRotation(item.transform.forward,-across),1,true);
            float service=handle?tool.RifleServiceWeight:0;
            bool loadingPinch=service>.95f&&tool.LoadingCar&&!tool.LoadingPush;
            float release=cycleWand?tool.eagle.kit.CastRelease:service;
            float foldReach=handle?tool.FoldReach:0;
            bool brace=handle&&shape==2&&!riding&&tool.PistolBrace&&tool.ToyRearGrip;
            ledgeEase=brace?Mathf.MoveTowards(ledgeEase,tool.AtCover?0:1,dt*6.5f):0;
            var lead=anchor+across*wide;
            var otherPalm=anchor-across*wide;
            if(enabled&&item.portable&&!item.RimGrip&&!item.RoundGrip&&progress>.45f&&
               view.GetComponentInParent<ValleyYunmi>() is ValleyYunmi observer&&!observer.ThirdPerson){
                float touch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.93f,progress));
                lead=FixturePalm(item,lead,wide>0?across:Vector3.zero,pinch,touch);
                if(wide>0)otherPalm=FixturePalm(item,otherPalm,-across,false,touch);
            }
            mainChain.Drive(view,lead,handle ? Mathf.Lerp(.91f,cycleWand?.12f:.40f,release) : stroke ? .40f : grasp,
                handle ? tool.Draw : stroke ? swimHandBlend : progress,dt,enabled || handle || stroke,main,handle && service<.01f ? tool.Trigger : -1,pinch||loadingPinch,fittedHilt:fittedWand,foldReach:foldReach);
            if(enabled && item.kind=="carLock" && progress>.98f) mainChain.PointIndex(anchor);
            if(useLeft && tool.DoorRetention && tool.Visible)
            {
                var retained=tool.MainHand;
                supportChain.Drive(view,retained.Point,.91f,tool.Draw,dt,true,retained);
                supportChain.Contacts(tool.FingerTargets(false),false);
            }
            else if(handle && freeSupport && tool.SupportHand is ValleyHandContact support){
                if(FemaleWeaponHands){
                    var grip=tool.FitPalm(support,true);
                    support=new ValleyHandContact(grip.Point+tool.ServiceOffset(true),grip.Rotation,grip.Weight,grip.Anchored,grip.IndexPad);
                }
                // Start the third-person pass from the actual shoulder on
                // both carriers. A late palm correction would move all five
                // already-solved fingers into the side of the clear tube.
                float clasp=!riding&&tool.Selected==2?tool.PistolCartridgeGrip:
                    tool.Selected==3&&tool.CartridgeClasp>0&&tool.GroundCarrier?tool.CartridgeClasp:0;
                supportChain.Drive(view,support.Point,tool.PistolCartridgeGrip>.001f||clasp>.001f ? .42f : support.Anchored ? .91f : .76f,
                    tool.Draw*support.Weight,dt,true,support,cassette:clasp,
                    tubeReturn:clasp>0&&tool.Selected==3?tool.TubeReturn:0,foldReach:foldReach,
                    frontFit:clasp<=.001f?tool.FrontFit:0,
                    ledgeWeight:clasp<=.001f?Mathf.SmoothStep(0,1,ledgeEase):0);
            }
            else if(stroke)
                supportChain.Drive(view,Stroke(-1,gait),.40f,swimHandBlend,dt,true);
            else if(freeSupport)
                supportChain.Drive(view,otherPalm,grasp,progress,dt,enabled && wide>0);
            // The whole prop follows the reachable palms, including magazine and slide.
            // Re-solve after moving it: wrist limits can change the reachable interval.
            bool caseInView=handle&&tool.FlagSelected&&!mainChain.fixedShoulder;
            bool caseService=caseInView&&(tool.Observing||tool.Action==nameof(ValleyFlagCase.Stage.Reload));
            // The long receiver and raised feed cover can exceed the reach of
            // the view arm. Move the whole assembly into range, then solve
            // both palms again. Only allow translation along the sight in ADS.
            if(handle&&(!riding||cycleWand&&tool.eagle.kit.HoldingWand)&&tool.Draw>=(scanned?.98f:.999f)&&(caseService||belt||tool.Selected>=6&&tool.Selected<32)){
                for(int iteration=0;iteration<4;iteration++){
                    var hold=tool.MainHand;
                    var delta=mainChain.PalmContact-hold.Point;
                    if(tool.SupportHand is ValleyHandContact other&&other.Anchored&&other.Weight>=.999f){
                        var off=supportChain.PalmContact-other.Point;
                        if(off.sqrMagnitude>delta.sqrMagnitude)delta=off;
                    }
                    if(delta.sqrMagnitude<.00000025f)break;
                    // Keep the sight on the camera axis. Bring the receiver closer
                    // instead of dragging the reticle towards the support shoulder.
                    if(tool.Aim>.01f&&!caseService)delta=Vector3.Lerp(delta,-view.forward*delta.magnitude,tool.Aim);
                    // The hand solve can push the tip back through a side
                    // wall. Constrain the rigid pair before moving the hands.
                    if(tool.AtCover&&tool.FoldView){
                        delta+=tool.CoverShift(hold.Point+delta,tool.CarryEnd+delta,.035f);
                        if(delta.sqrMagnitude<.00000025f)break;
                    }
                    tool.WeaponRoot.position+=delta;
                    hold=tool.MainHand;
                    mainChain.Drive(view,hold.Point,.91f,1,dt,true,hold,tool.Trigger,fittedHilt:fittedWand,foldReach:foldReach);
                    if(tool.SupportHand is ValleyHandContact second)
                        supportChain.Drive(view,second.Point,.91f,second.Weight,dt,true,second,foldReach:foldReach);
                }
            }
            if(enabled && item.portable)
            {
                float touch=Mathf.SmoothStep(0,1,Mathf.Min(Mathf.InverseLerp(.50f,.95f,progress),Mathf.InverseLerp(.12f,.58f,grasp)));
                if(touch>0)
                {
                    mainChain.WrapFixture(item,anchor+across*wide,pinch,touch);
                    for(int attempt=0;main.HasValue&&mainChain.FixturePenetration>.002f&&attempt<3;attempt++)
                    {
                        // If keeping the fingers outside needs extra clearance,
                        // let the wrist and forearm retreat together.
                        var hold=main.Value;
                        var cleared=hold.Point+across*(.007f+mainChain.FixturePenetration*1.6f);
                        main=new ValleyHandContact(cleared,hold.Rotation,1,true);
                        mainChain.Drive(view,cleared,grasp,progress,dt,true,main);
                        mainChain.WrapFixture(item,anchor,pinch,touch);
                    }
                    if(wide>0)supportChain.WrapFixture(item,anchor-across*wide,false,touch);
                }
            }
            bool mainSettled=false,supportSettled=false;
            if(FemaleWeaponHands)
            {
                bool molded=shape is >=1 and <=3&&!riding&&tool.Draw>.9999f;
                bool rigid=shape>0&&!tool.FlagSelected&&(scanned?tool.Draw>.98f:
                    (tool.Trigger<=.001f&&tool.Draw>.9999f)||(molded&&tool.Trigger>=.999f));
                float draw=Mathf.SmoothStep(0,1,tool.Draw);
                if(fittedWand&&tool.eagle.kit.HoldingWand){
                    tool.eagle.kit.PoseWand(mainChain);
                    mainSettled=true;
                }
                else if(loadingPinch)
                {
                    var targets=tool.FingerTargets(false);
                    mainChain.Contacts(targets,true);
                    LoadingIndexError=Vector3.Distance(mainChain.DigitPad(0),targets[0]);
                    LoadingThumbError=Vector3.Distance(mainChain.DigitPad(4),targets[4]);
                }
                else if(tool.RifleDoorPad is Vector3 doorPad) mainChain.PointIndex(doorPad);
                else if(service>.95f&&tool.LoadingPush) mainChain.PointIndex(tool.LoadingPushPoint);
                else if(service<.99f&&!tool.LoadingCar){
                    var targets=tool.FingerTargets(false);
                    float weight=draw*(1-service);
                    mainSettled=rigid&&mainChain.Hold(targets,weight,tool,false);
                    if(!mainSettled)mainChain.Contacts(targets,false,weight);
                }

                if(tool.FlagSelected&&tool.SupportHand?.IndexPad is Vector3 flagPad){
                    // Resolve a small residual at the wrist, then re-solve the arm and fingertip.
                    var palm=tool.SupportHand.Value;
                    if(caseInView&&freeSupport){
                        var offset=supportChain.BraceReach(tool.FingerTargets(true));
                        if(offset.sqrMagnitude>.00000016f){
                            palm=new ValleyHandContact(palm.Point+offset,palm.Rotation,1,true,flagPad);
                            supportChain.Drive(view,palm.Point,.72f,1,0,true,palm);
                        }
                    }
                    for(int pass=0;pass<4;pass++){
                        supportChain.PointIndex(flagPad);
                        var error=flagPad-supportChain.DigitPad(0);
                        FlagButtonGap=error.magnitude;
                        if(FlagButtonGap<.0015f||pass==3)break;
                        palm=new ValleyHandContact(palm.Point+Vector3.ClampMagnitude(error,.046f),
                            palm.Rotation,1,true,flagPad);
                        supportChain.Drive(view,palm.Point,.72f,1,0,true,palm);
                    }
                }
                if(freeSupport&&tool.SupportHand.HasValue)
                {
                    float grip=tool.RifleRearGripWeight;
                    float contact=1-Mathf.Sin(Mathf.PI*grip);
                    float weight=tool.PistolCartridgeGrip>.001f?tool.PistolCartridgeGrip:draw*contact;
                    var targets=tool.FingerTargets(true);
                    supportSettled=(rigid||molded||carrier)&&supportChain.Hold(targets,weight,tool,true);
                    if(!supportSettled)supportChain.Contacts(targets,false,weight);
                }
            }
            if(handle){
                if(!mainSettled){
                    mainChain.SeparatePads();
                    if((shape>0||caseInView)&&(shape>3||tool.Trigger<=.001f||tool.Trigger>=.999f)&&tool.Draw>.99f)mainChain.Settle(tool.FingerTargets(false));
                }
                mainChain.SetBackstrap(tool,!riding);
                if(freeSupport&&!supportSettled&&tool.SupportHand.HasValue){
                    supportChain.SeparatePads();
                    if((shape>0||caseInView&&tool.SupportHand?.IndexPad!=null)&&tool.Draw>.99f)
                        supportChain.Settle(tool.FingerTargets(true));
                }
                bool supportVisible=freeSupport&&tool.SupportHand.HasValue;
                Shader.SetGlobalVector(palmR,(Vector4)mainChain.PalmContact);
                Shader.SetGlobalVector(palmL,supportVisible?(Vector4)supportChain.PalmContact:noContact);
                Shader.SetGlobalVector(thumbR,(Vector4)mainChain.DigitPad(4));
                Shader.SetGlobalVector(thumbL,supportVisible?(Vector4)supportChain.DigitPad(4):noContact);
            }
        }

        internal float FlagButtonGap {get;private set;}
        public float BicycleRightThumbError {get;private set;}
        public float BicycleLeftGripError {get;private set;}
        public float BicycleRightGripError {get;private set;}
        public float BicycleWristCalibrationError {get;private set;}
        internal void BicyclePose(ValleyBicycle bike,float dt,float blend)
        {
            cycleBike=bike;
            var rider=bike.Rider;
            bool combat=rider&&rider.CycleWeapon;
            // Najin moves the camera after IK. Only refresh bar contacts in that later pass.
            if(combat){
                if(dt>0||rider.GetComponent<ValleyYunmi>()?.ThirdPerson!=true)
                    Drive(null,0,0,rider.Equipment,false,0,dt,true);
                if(!rider.CycleService)CurrentRight.Visible(false);
            }else{UseFemale(false);left.Visible(false);right.Visible(false);}
            var anatomy=ValleyCycleAnatomy.FromBike(bike);BicycleWristCalibrationError=0;
            cycleLeft??=ValleyCycleHand.Create(transform,1);cycleRight??=ValleyCycleHand.Create(transform,-1);
            for(int k=0;k<2;k++){
                var arm=k==0?anatomy.Left:anatomy.Right;
                var hand=arm.Side>0?cycleLeft:cycleRight;
                if(combat&&(arm.Side>0||rider.CycleService)){hand.gameObject.SetActive(false);continue;}
                hand.gameObject.SetActive(true);
                hand.Pose(bike,arm,bike.HornPressure,bike.SirenPressure,bike.Brake);
                var error=Vector3.Distance(hand.PalmSurface,ValleyCycleAnatomy.WorldPoint(bike,arm.PalmContact));
                if(arm.Side>0)BicycleLeftGripError=error;else {
                    BicycleRightGripError=error;
                    BicycleRightThumbError=bike.SirenPressure>.98f?Vector3.Distance(hand.Pad(4),bike.Steered(new Vector3(-.218f,1.060f,.298f))):0;
                }
            }
            if(!combat||rider.GetComponent<ValleyYunmi>()?.ThirdPerson==true)HideViewArms();
        }
        internal void HideOnFall(){
            ClearContactShade();
            HideCycleHands();HideForThirdPerson();HideViewArms();
        }
        ValleyBicycle cycleBike;
        void LateUpdate(){if(cycleBike&&cycleBike.Rider)BicyclePose(cycleBike,0,1);else if(cycleBike||cycleLeft&&cycleLeft.gameObject.activeSelf||cycleRight&&cycleRight.gameObject.activeSelf)HideCycleHands();}
        ValleyCycleHand cycleLeft,cycleRight;
        internal void HideCycleHands(){cycleBike=null;if(cycleLeft)cycleLeft.gameObject.SetActive(false);if(cycleRight)cycleRight.gameObject.SetActive(false);}

        internal void HideForThirdPerson(){left.Visible(false);right.Visible(false);femaleLeft?.Visible(false);femaleRight?.Visible(false);}

        Vector3 Stroke(float side,float phase)
        {
            var motion=phase+(side>0 ? Mathf.PI : 0);
            var swing=Mathf.Sin(motion);
            var stretch=.5f-.5f*Mathf.Cos(motion);
            return view.TransformPoint(new Vector3(side*(.26f-.08f*stretch+.05f*swing),
                -.37f+.13f*Mathf.Max(0,swing),.32f+.25f*stretch));
        }

        internal void Brace(float time,float amount,float dt)
        {
            UseFemale(false);
            for(int side=-1;side<=1;side+=2)
            {
                var phase=time*(side<0 ? 9.8f : 8.3f)+side;
                var reach=view.TransformPoint(new Vector3(side*(.24f+.11f*Mathf.Sin(phase)),
                    -.36f+.18f*Mathf.Cos(phase*.72f),.47f+.12f*Mathf.Sin(phase*.86f)));
                var arm=side<0 ? left : right;
                arm.Drive(view,reach,.28f+.24f*Mathf.Sin(phase),amount,dt,amount>.04f);
            }
        }
    }
}
