using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // Variation lives on the rendered pieces, not on a parent's bone scale.
        // The weapon, guard/helmet hit volumes, wheel grips and foot IK keep the
        // original chain lengths. Keep the authored costume in the school preview.
        readonly struct PatrolFit
        {
            readonly float chest,waist,arm,depth,hood;
            internal readonly float span,phase;
            static float Sample(ref uint x){
                x^=x<<13;x^=x>>17;x^=x<<5;
                return (x&65535)/32767.5f-1;
            }
            internal PatrolFit(SchoolLook style){
                uint rng=unchecked((uint)style.seed+0x9E3779B9u);
                float build=Sample(ref rng);
                float frame=.6f*build+.4f*Sample(ref rng);
                chest=(style.torso==0?.047f:.018f)*frame;
                waist=.036f*(.68f*frame+.32f*Sample(ref rng));
                arm=.036f*(.63f*build+.37f*Sample(ref rng));
                depth=(style.torso==0?.032f:.012f)*(.5f*build+.5f*Sample(ref rng));
                hood=style.helmet>0?0:.017f*Sample(ref rng);
                span=.024f*Sample(ref rng);
                phase=.5f+.5f*Sample(ref rng);
            }
            internal Vector3 Shape(int bone,int slot,bool paper){
                if(slot>=0||paper)return Vector3.one;
                return bone switch{
                    1=>new Vector3(1+waist,1,1+waist*.6f),
                    3=>new Vector3(1+chest,1,1+depth),
                    5=>Vector3.one*(1+hood),
                    6 or 12=>new Vector3(1+arm,1,1+arm*.73f),
                    9 or 15=>new Vector3(1+waist*.68f,1,1+waist*.55f),
                    _=>Vector3.one
                };
            }
        }
        PatrolFit fit;
        internal static readonly bool NaturalPatrol=System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),"--legacy-patrol-anatomy")<0;
        float leftRoll,rightRoll;
        internal Vector2 ReviewRoll=>new(leftRoll,rightRoll);
        internal Vector3 ReviewFit=>fit.Shape(3,-1,false);
        internal float ReviewTwistGap {get;private set;}
        internal bool recordTwist;
        void ReachThroughShoulder(float effort){
            if(!NaturalPatrol||!armed||Swimming||patrolBike||InExchange||tow||attackEntry.Active)return;
            // Move the glenoid before solving the hands. The support-side
            // shoulder slides forward while the stock shoulder stays back.
            float brace=Mathf.SmoothStep(0,1,effort);
            float lift=Mathf.Sin(refillPhase*Mathf.PI)*.016f;
            joints[6].localPosition+=new Vector3(-.005f*brace,.009f*brace+lift,.017f*brace+lift);
            joints[12].localPosition+=new Vector3(.004f*brace,.006f*brace,-.009f*brace);
        }
        // The source walking and running clips carry a parcel. Their arm
        // channels must not leave the two empty wrists hooked over its rim.
        void EmptyArmCycle(float move,float run,float beat,float dt){
            if(!NaturalPatrol||move<=.002f)return;
            float active=Mathf.SmoothStep(0,1,move);
            float relaxed=ValleyNajin.OldRunTrack?0:run;
            float strength=Mathf.Lerp(19,40,run)*(1+.15f*groundGrade.Up-.13f*groundGrade.Down);
            strength=Mathf.Lerp(strength,36+2*groundGrade.Up-4*groundGrade.Down,relaxed);
            float load=active*run;
            joints[3].localRotation*=Quaternion.Euler(4.2f*load,0,0);
            joints[5].localRotation*=Quaternion.Euler(-1.6f*load,0,0);
            // The clip bends at the waist but its chest is almost upright
            // on level ground. Tip the rib cage as one unit, leaving both
            // planted legs and the head's gaze independent.
            float lean=active*relaxed*(1-groundGrade.Weight)*(5.2f+.8f*Mathf.Sin(2*beat));
            joints[2].rotation=Quaternion.AngleAxis(lean,body.right)*joints[2].rotation;
            joints[5].rotation=Quaternion.AngleAxis(-.70f*lean,body.right)*joints[5].rotation;
            float cadence=beat-.14f+.54f*relaxed;
            float arc=Mathf.Cos(cadence)+.08f*Mathf.Sin(2*cadence);
            float follow=Mathf.Cos(cadence-.32f);
            float fingerRate=1-Mathf.Exp(-dt*18);
            for(int side=0;side<2;side++){
                int upper=6+side*6;
                float sign=side==0?-1:1;
                // Same-side arm travels back as the foot reaches forward.
                float trailing=arc*(-sign);
                float drive=follow*sign;
                float open=Mathf.Max(trailing,0);
                float roll=sign*(6+4*open+run*3+groundGrade.Down*(10+3*open));
                float pitch=Mathf.Lerp(5,14,run)+trailing*strength-6*groundGrade.Down;
                // The torso has already tipped toward the climb.
                // Keep the trailing humerus below horizontal, then close the
                // elbow as the hand comes up. The forearm lags the shoulder.
                float lead=Mathf.Max(-trailing,0);
                pitch-=relaxed*(open*(6+10*groundGrade.Up)-lead*(1.5f+4*groundGrade.Down));
                // Avoid adding the entire uphill body pitch a second time
                // to the arm arc. The elbows must still drive past the hip.
                pitch-=relaxed*(14f+14f*groundGrade.Up-15f*groundGrade.Down)+lean;
                roll-=relaxed*sign*(1.6f*open+5*groundGrade.Down);
                float flex=Mathf.Lerp(18+drive*7,73+drive*16,run);
                flex=Mathf.Lerp(flex,83+drive*13+5*groundGrade.Up-3*groundGrade.Down,relaxed);
                var shoulder=joints[upper];
                shoulder.localPosition+=active*new Vector3(sign*.005f,.008f*open,-.021f*trailing);
                shoulder.localRotation=Quaternion.Slerp(shoulder.localRotation,Quaternion.Euler(pitch,-sign*run*8,roll),active);
                var elbow=joints[upper+1];var wrist=joints[upper+2];
                // The thumb starts on the medial edge of this rig. Roll about
                // the forearm first, so a flexed elbow leads thumb-up.
                float turn=sign*(49+13*run+drive*5);
                var fore=Quaternion.Euler(-flex,sign*3,sign*2);
                fore*=Quaternion.AngleAxis(turn*.64f,Vector3.up);
                elbow.localRotation=Quaternion.Slerp(elbow.localRotation,fore,active);
                wrist.localRotation=Quaternion.Slerp(wrist.localRotation,Quaternion.Euler(-3+drive*4,turn*.36f,-sign*6),active);
                for(int d=0;d<4;d++){
                    var joint=patrolDigits[side*4+d];
                    if(!joint)continue;
                    float bend=23+3*d+run*(13+3*drive);
                    joint.localRotation=Quaternion.Slerp(joint.localRotation,Quaternion.Euler(bend,0,0),active*fingerRate);
                }
            }
        }
        void RollSleeves(float dt){
            if(!NaturalPatrol||!armed||dt<=0||!visitor||(body.position-visitor.position).sqrMagnitude>144)return;
            if(recordTwist)ReviewTwistGap=0;
            Roll(7,ref leftRoll);
            Roll(13,ref rightRoll);
            void Roll(int index,ref float angle){
                var forearm=joints[index];
                var hand=joints[index+1];
                if(hand.parent!=forearm)return;
                // Decompose twist about the actual elbow-to-wrist vector. A pure
                // roll about this line leaves the wrist in place. Restore palm
                // orientation so grip points, fingers and held props do not move.
                var axis=hand.localPosition.normalized;
                var delta=hand.localRotation*Quaternion.Inverse(Turn(poses,(index+3)*PoseWidth));
                float projection=axis.x*delta.x+axis.y*delta.y+axis.z*delta.z;
                float twist=Mathf.DeltaAngle(0,2*Mathf.Atan2(projection,delta.w)*Mathf.Rad2Deg);
                if(Mathf.Abs(twist)>151&&Mathf.Abs(angle)>8)twist=Mathf.Sign(angle)*Mathf.Abs(twist);
                float goal=Mathf.Clamp(.53f*twist,-40,40);
                if(!GrippingStock&&!(melee!=null&&melee.Active))goal*=.35f;
                angle=Mathf.MoveTowards(angle,Mathf.Lerp(angle,goal,1-Mathf.Exp(-dt*22)),dt*254);
                if(Mathf.Abs(angle)<.05f)return;
                var wrist=hand.rotation;
                var before=recordTwist?hand.TransformPoint(GripDatum):Vector3.zero;
                forearm.localRotation*=Quaternion.AngleAxis(angle,axis);
                hand.rotation=wrist;
                if(recordTwist)ReviewTwistGap=Mathf.Max(ReviewTwistGap,Vector3.Distance(before,hand.TransformPoint(GripDatum)));
            }
        }
        void AbsorbImpact(float dt){
            if(flinch<=0)return;
            flinch=Mathf.MoveTowards(flinch,0,dt*3.4f);
            var leanAxis=Vector3.Cross(Vector3.up,body.InverseTransformDirection(impactDirection));
            if(!patrolBike&&leanAxis.sqrMagnitude>.001f)
                joints[2].localRotation=Quaternion.AngleAxis(flinch*18,leanAxis)*joints[2].localRotation;
        }
    }
}
