using UnityEngine;

namespace ValleyCamcorder
{
    // Left-hand utility motion is driven by the same phase as the actual
    // hand and prop. Keep the saddle, pedals and steering bar authoritative.
    internal struct ValleyRiderReach
    {
        Vector3 trunk;
        float reach;
        internal void Reset(){trunk=default;reach=0;}
        internal void Step(ValleyPlayer rider,float dt,Vector3 pitch,ref Quaternion torso){
            Vector3 target=default;
            float effort=0;
            if(rider.CloseWeapon){
                var s=rider.melee.WeightShift;
                // A left-side draw loads the back shoulder first. Feed only
                // part of the standing weight transfer into the seated spine.
                target=new Vector3(Mathf.Abs(rider.melee.Twist)*3+s.z*49,
                    -rider.melee.Twist*16-s.x*128,s.x*75);
                effort=Mathf.Clamp01(-s.y*26+Mathf.Abs(s.z)*6);
            }else{
                float back=pitch.x*(1-pitch.y),cast=pitch.y*(1-pitch.z),settle=pitch.z;
                target=new Vector3(-4*back+4.5f*cast+3*settle,
                    -10*back+9*cast+7*settle,3*back-2.4f*cast-1.7f*settle);
                effort=Mathf.Clamp01(back+cast+settle);
            }
            float blend=1-Mathf.Exp(-dt*22);
            trunk=Vector3.Lerp(trunk,target,blend);
            reach=Mathf.Lerp(reach,effort,blend);
            if(trunk.sqrMagnitude>.0001f)torso=Quaternion.Euler(trunk)*torso;
        }

        internal void CounterTurn(ref Quaternion gaze){
            if(trunk.sqrMagnitude>.0001f)
                gaze=Quaternion.Euler(-.60f*trunk.x,-.73f*trunk.y,-.55f*trunk.z)*gaze;
        }

        // Rig coordinates. Use the available reach beside the head rather
        // than folding the wrist back through it on an uphill wind-up.
        internal Vector3 Clear(Vector3 wrist,Vector3 shoulder,Vector3 head,Vector3 bar){
            float beside=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.105f,.257f,wrist.z-head.z));
            float crown=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.19f,-.045f,wrist.y-head.y))*beside;
            float inset=Mathf.Clamp(wrist.x-shoulder.x+.044f+.088f*crown,0,.27f);
            wrist.x-=inset*beside;
            var delta=wrist-bar;
            float plane=delta.x*delta.x+delta.z*delta.z;
            if(plane<.0324f&&delta.y<.118f&&delta.y>-.22f){
                float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.005f,.0324f,plane));
                blend*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.22f,-.091f,delta.y));
                wrist.y+=blend*(.118f-delta.y);
            }
            return wrist;
        }

        internal Vector3 Pole(Vector3 wrist,Vector3 shoulder){
            float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.17f,.15f,wrist.y-shoulder.y));
            return new Vector3(-.89f-.16f*reach,-.68f+.57f*high,-.47f-.2f*reach);
        }
    }
    public sealed partial class ValleyTape
    {
        // --weapon-cycle --cycle-utility only. Read the post-IK wrist from
        // the forearm midpoint independently of the hand/weapon rig.
        Vector3 lastUtilityElbow,lastUtilityWrist;
        float handPeak,barPeak,propPeak,elbowStep,wristStep,lengthPeak,nearest,visor;
        int sampledUtility,missedUtility,heldUtility,breakUtility;
        bool ReviewUtilityPose(int id,bool third,int step){
            if(step==0){
                handPeak=barPeak=propPeak=elbowStep=wristStep=lengthPeak=0;
                nearest=visor=float.PositiveInfinity;
                sampledUtility=missedUtility=heldUtility=breakUtility=0;
            }
            if(step<2)return true;
            var body=player.GetComponent<ValleyNajin>();
            var bike=player.Bicycle;
            var j=body?body.LabJoints:null;
            var left=player.hands.CurrentLeft;
            bool present=bike&&body&&body.BodyVisible&&body.BicycleAnatomy!=null&&j!=null&&left!=null&&
                left.frame&&left.frame.gameObject.activeInHierarchy&&player.CycleWeapon;
            bool pass=present;
            if(present){
                var bar=ValleyCycleAnatomy.WorldPoint(bike,body.BicycleAnatomy.Right.Wrist);
                float b=Vector3.Distance(j[24].position*2-j[6].position,bar);
                barPeak=Mathf.Max(barPeak,b);
                pass&=b<.005f;
                if(third){
                    var elbow=j[4].position;
                    var wrist=j[23].position*2-elbow;
                    float h=Vector3.Distance(wrist,left.frame.position);
                    var shape=ValleyNajinAssets.Data.skeleton;
                    float scale=body.FieldBody.lossyScale.y;
                    float upper=Mathf.Abs(Vector3.Distance(j[3].position,elbow)-shape.upperArm*scale);
                    float lower=Mathf.Abs(Vector3.Distance(elbow,wrist)-shape.forearm*scale);
                    float error=Mathf.Max(upper,lower);
                    handPeak=Mathf.Max(handPeak,h);lengthPeak=Mathf.Max(lengthPeak,error);
                    pass&=h<.003f&&error<.003f;
                    var localElbow=bike.transform.InverseTransformPoint(elbow);
                    var localWrist=bike.transform.InverseTransformPoint(wrist);
                    if(sampledUtility>0){
                        float de=Vector3.Distance(localElbow,lastUtilityElbow);
                        float dw=Vector3.Distance(localWrist,lastUtilityWrist);
                        elbowStep=Mathf.Max(elbowStep,de);wristStep=Mathf.Max(wristStep,dw);
                        if(de>.105f||dw>.18f)breakUtility++;
                    }
                    lastUtilityElbow=localElbow;lastUtilityWrist=localWrist;
                    nearest=Mathf.Min(nearest,Vector3.Distance(wrist,ValleyCycleAnatomy.WorldPoint(bike,body.BicycleAnatomy.Left.Wrist)));
                    visor=Mathf.Min(visor,Vector3.Distance(left.PalmContact,j[2].position));
                    bool close=ValleyMelee.IsWeapon(id);
                    bool hold=close?step>=15&&player.CloseWeapon&&player.melee.id==id:
                        step>=9&&(step<38||step>=50)&&player.Equipment.Selected==id;
                    if(hold){
                        float offset=close?player.melee.ReviewFinalGrip(left):
                            Vector3.Distance(left.PalmContact,player.Equipment.MainHand.Point);
                        propPeak=Mathf.Max(propPeak,offset);heldUtility++;
                        pass&=offset<(close?.005f:.009f);
                    }
                }
                sampledUtility++;
            }
            if(!pass){
                if(++missedUtility<=2)Debug.LogWarning($"RIDER GAP id={id} third={third} step={step} present={present} wrist={handPeak:F4} bar={barPeak:F4} prop={propPeak:F4}");
            }
            if(step==75){
                pass&=sampledUtility==74&&missedUtility==0&&(!third||heldUtility>=32);
                Debug.Log($"RIDER CONTACT id={id} role={FieldUniform.Role} third={third} frames={sampledUtility} missing={missedUtility} held={heldUtility} wristMm={handPeak*1000:F2} barMm={barPeak*1000:F2} lengthMm={lengthPeak*1000:F2} propMm={propPeak*1000:F2} elbowStep={elbowStep:F4} wristStep={wristStep:F4} spikes={breakUtility} faceCentre={visor:F4} nearestBar={nearest:F4} pass={pass}");
            }
            return pass;
        }
    }
}
