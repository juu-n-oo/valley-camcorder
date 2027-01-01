using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyHands
    {
        internal void BeginPhoneGrip(ValleyGearAssets gear)
        {
            FitSleeves(gear);
            UseFemale(true);
            CurrentLeft.CapturePhoneGrip();
            CurrentRight.CapturePhoneGrip();
        }

        internal void ReleasePhone()
        {
            CurrentLeft?.ReleasePhoneGrip();
            CurrentRight?.ReleasePhoneGrip();
        }

        public sealed partial class Chain
        {
            // Each pad is a real, fully weighted surface vertex of the
            // canonical hand. Freeze that point in distal bone space. An
            // MCP or IP origin would sink the finger into the plastic.
            struct PadSurface
            {
                internal Vector3 at,along,into;
                internal float scale;
                internal bool found;
            }

            PadSurface[] phonePads;
            Vector3 beforePhoneScale;
            bool pressingPhone;

            internal void CapturePhoneGrip()
            {
                if(pressingPhone)return;
                beforePhoneScale=frame.localScale;
                pressingPhone=true;
                ShapeGrip(0,false,0);
                carryView=null;
                if(phonePads!=null)return;
                phonePads=new PadSurface[5];
                for(int i=0;i<5;i++){
                    var f=digits[i];
                    if(f==null)continue;
                    var tip=f.tip.normalized;
                    var flesh=Vector3.ProjectOnPlane(f.normal[2],tip).normalized;
                    float a=(i==4?50:35)*Mathf.Deg2Rad;
                    phonePads[i]=new PadSurface{
                        at=f.tip,
                        along=tip*Mathf.Sin(a)-flesh*Mathf.Cos(a),
                        into=tip*Mathf.Cos(a)+flesh*Mathf.Sin(a),
                        scale=frame.InverseTransformVector(f.bones[2].TransformVector(Vector3.up)).magnitude
                    };
                }
                foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    var mesh=skin.sharedMesh;
                    if(!mesh||!mesh.isReadable)continue;
                    var joints=skin.bones;
                    var vertices=mesh.vertices;
                    var weights=mesh.boneWeights;
                    var bind=mesh.bindposes;
                    if(weights.Length!=vertices.Length)continue;
                    for(int i=0;i<5;i++){
                        if(digits[i]==null)continue;
                        int index=System.Array.IndexOf(joints,digits[i].bones[2]);
                        if(index<0||index>=bind.Length)continue;
                        ref var pad=ref phonePads[i];
                        float best=pad.found?Vector3.Dot(pad.at,pad.into):float.NegativeInfinity;
                        for(int j=0;j<weights.Length;j++){
                            if(weights[j].boneIndex0!=index||weights[j].weight0<.9999f)continue;
                            var at=bind[index].MultiplyPoint3x4(vertices[j]);
                            float depth=Vector3.Dot(at,pad.into);
                            if(depth<=best)continue;
                            pad.at=at;pad.found=true;best=depth;
                        }
                    }
                }
            }

            internal void ReleasePhoneGrip()
            {
                if(!pressingPhone)return;
                pressingPhone=false;
                if(frame)frame.localScale=beforePhoneScale;
                carryView=null;
                GripLocked=ContactActive=false;
                actingReady=false;
                for(int i=0;i<digits.Length;i++){
                    if(digits[i]==null)continue;
                    for(int j=0;j<3;j++)digits[i].bones[j].localRotation=digits[i].rest[j];
                }
            }

            // A reflected parent cannot be represented by a quaternion.
            // Apply each change of basis in the bone's own vector space.
            void TurnPad(Transform bone,Vector3 along,Vector3 into,Vector3 forward,Vector3 up)
            {
                var f=bone.InverseTransformVector(frame.TransformVector(forward));
                var u=bone.InverseTransformVector(frame.TransformVector(up));
                bone.localRotation*=Quaternion.LookRotation(f,u)*Quaternion.Inverse(Quaternion.LookRotation(along,into));
            }

            Vector3 SeatPad(int index,Vector3 point,Vector3 outward)
            {
                var digit=digits[index];
                if(digit==null)return frame.position;
                var pad=phonePads[index];
                var baseJoint=digit.bones[0];
                var middle=digit.bones[1];
                var distal=digit.bones[2];
                var start=frame.InverseTransformPoint(baseJoint.position);
                var goal=frame.InverseTransformPoint(point);
                var inward=frame.InverseTransformVector(-outward).normalized;
                var tangent=Vector3.ProjectOnPlane(goal-start,inward);
                if(tangent.sqrMagnitude<1e-8f)tangent=Vector3.ProjectOnPlane(Vector3.forward,inward);
                if(tangent.sqrMagnitude<1e-8f)tangent=Vector3.ProjectOnPlane(Vector3.right,inward);
                tangent.Normalize();
                var terminal=Quaternion.LookRotation(tangent,inward)*Quaternion.Inverse(Quaternion.LookRotation(pad.along,pad.into));
                var end=goal-terminal*(pad.at*pad.scale);
                var span=end-start;
                float distance=Mathf.Max(.00001f,span.magnitude);
                var axis=span/distance;
                var elbow=Vector3.ProjectOnPlane(-inward,axis).normalized;
                if(elbow.sqrMagnitude<.001f)elbow=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;
                if(elbow.sqrMagnitude<.001f)elbow=Vector3.ProjectOnPlane(Vector3.up,axis).normalized;
                var plane=Vector3.Cross(elbow,axis);
                float a=frame.InverseTransformVector(middle.position-baseJoint.position).magnitude;
                float b=frame.InverseTransformVector(distal.position-middle.position).magnitude;
                float stride=Mathf.Clamp((distance*distance+a*a-b*b)/(2*distance),-a,a);
                var first=axis*stride+elbow*Mathf.Sqrt(Mathf.Max(0,a*a-stride*stride));
                var second=span-first;
                TurnPad(baseJoint,middle.localPosition.normalized,digit.normal[0],first.normalized,Vector3.Cross(plane,first.normalized));
                TurnPad(middle,distal.localPosition.normalized,digit.normal[1],second.normalized,Vector3.Cross(plane,second.normalized));
                TurnPad(distal,pad.along,pad.into,tangent,inward);
                return distal.TransformPoint(pad.at);
            }

            void SleeveToPhone(Transform eye,bool external,float dt)
            {
                if(external){
                    if(upper.gameObject.activeSelf)upper.gameObject.SetActive(false);
                    if(forearm.gameObject.activeSelf)forearm.gameObject.SetActive(false);
                    if(najinArm&&najinArm.gameObject.activeSelf)najinArm.gameObject.SetActive(false);
                    if(viewArm&&viewArm.gameObject.activeSelf)viewArm.gameObject.SetActive(false);
                    return;
                }
                var wrist=frame.position;
                var shoulder=eye.TransformPoint(new Vector3(side*.17f,-.21f,-.078f));
                var axis=(wrist-shoulder).normalized;
                float a=UpperLength,b=LowerLength;
                float l=Mathf.Clamp(Vector3.Distance(wrist,shoulder),.08f,a+b-.002f);
                float along=(a*a+l*l-b*b)/(2*l);
                var bend=Vector3.ProjectOnPlane(eye.TransformDirection(new Vector3(.48f*side,-1,-.45f)),axis).normalized;
                var elbow=shoulder+axis*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                // Guide the sleeve to the wrist, without re-solving the
                // fingertips, even at the near reading position.
                var aft=Vector3.RotateTowards(-frame.forward,(elbow-wrist).normalized,.84f,0);
                sleeveElbow=wrist+aft*b;
                shoulder=sleeveElbow+(shoulder-sleeveElbow).normalized*a;
                Segment(upper,shoulder,sleeveElbow,1);
                Segment(forearm,sleeveElbow,wrist,1);
                if(viewArm)viewArm.Pose(shoulder,sleeveElbow,wrist,true);
                if(najinArm)najinArm.Pose(shoulder,sleeveElbow,wrist,frame.rotation,true,dt);
                if(!upper.gameObject.activeSelf)upper.gameObject.SetActive(true);
                if(!forearm.gameObject.activeSelf)forearm.gameObject.SetActive(true);
            }

            internal Vector3 PoseHandset(Transform phone,Transform eye,float scale,bool external,
                Vector3 key,Vector3 normal,float reach,float arch,Vector3 lidEdge,Vector3 rimNormal,float fold,
                Vector3 reply,float pause,float squeeze,float curl,float dt)
            {
                float units=.001f*scale;
                var x=phone.right*side;
                // Millimetres in the plane of the keypad. Its base is not
                // parallel to either face of the lid.
                var k=phone.TransformDirection(new Vector3(0,-.865f,-.502f).normalized);
                var d=phone.TransformDirection(new Vector3(0,-.502f,.865f).normalized);
                var o=phone.TransformPoint(0,0,.015f);
                Vector3 At(float right,float down,float back)=>o+(x*right+k*down+d*back)*units;
                float shut=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.68f,curl));
                var thumb=At(24+13*shut-squeeze,45+7*shut+side*2,-13-10*shut+2*squeeze);
                thumb=Vector3.Lerp(thumb,reply-d*(6*units),pause);
                thumb=Vector3.Lerp(thumb,key,reach)-d*(arch*5*units);
                var up=Vector3.Slerp(-d,normal,reach);
                // Small radial deviation and pronation follow the key.
                // The heel does not pivot in place through a fixed phone.
                float lateral=Mathf.Clamp(Vector3.Dot(thumb-o,x)/units,0,32);
                float row=Mathf.Clamp(Vector3.Dot(thumb-o,k)/units,12,90);
                float yaw=(23+.65f*lateral-.14f*Mathf.Abs(row-53))*(1-.63f*fold)*Mathf.Deg2Rad;
                float pitch=(18+.05f*(row-50))*Mathf.Deg2Rad;
                var forward=(d*Mathf.Cos(yaw)-x*Mathf.Sin(yaw))*Mathf.Cos(pitch)-k*Mathf.Sin(pitch);
                var palm=-x*Mathf.Cos(yaw)-d*Mathf.Sin(yaw);
                palm=Quaternion.AngleAxis(5*side,forward)*palm;
                var wrist=At(46+.18f*lateral,54+(row-53)*.29f,34-1.1f*squeeze)-forward*(90*units);
                float parentScale=frame.parent?Mathf.Abs(frame.parent.lossyScale.y):1;
                frame.localScale=new Vector3(side<0?-1:1,1,1)*(scale/Mathf.Max(.001f,parentScale));
                frame.SetPositionAndRotation(wrist,Quaternion.LookRotation(forward,palm));
                Vector3 shift=default;
                if(fold>0&&digits[4]!=null){
                    // Lift the right hand from the keypad. The thumb runs
                    // along the outer bead while the left hand keeps the
                    // lower housing still. Never sweep through the LCD.
                    var mount=lidEdge+(x*54+k*34-d*29)*units;
                    shift=(mount-digits[4].bones[0].position)*fold;
                    float free=Mathf.Sin(fold*Mathf.PI);
                    shift+=x*(16*units*free);
                    frame.position+=shift;
                    thumb=Vector3.Lerp(thumb,lidEdge,fold)+x*(19*units*free);
                    up=Vector3.Slerp(up,rimNormal,fold);
                }
                // Four separated contacts per side, behind the battery.
                // Raise the index off the thicker knuckle at the hinge.
                for(int i=0;i<4;i++){
                    float rowBack=(i==3?78:28+17*i)+.12f*(row-53);
                    float xBack=i==3?15:9;
                    var back=At(xBack,rowBack,15.95f);
                    if(fold>0){
                        float free=Mathf.SmoothStep(0,1,Mathf.Clamp01(fold*3.5f));
                        // Clear the battery before carrying these four
                        // fingers around the edge. Keep the rim hand
                        // outside the sweeping cover on the return too.
                        float lift=15*Mathf.Sin(Mathf.PI*Mathf.Clamp01(fold/.42f));
                        back+=shift+((x*18+d*8)*free+d*lift)*units;
                    }
                    SeatPad(i,back,d);
                }
                var skin=SeatPad(4,thumb,up);
                if(!frame.gameObject.activeSelf)frame.gameObject.SetActive(true);
                ContactActive=GripLocked=true;gripPoint=PalmContact;
                SleeveToPhone(eye,external,dt);
                return skin;
            }
        }
    }
}
