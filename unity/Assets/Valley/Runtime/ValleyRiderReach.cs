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
    // The child bike is scaled, whereas the detached first-person arm is
    // full size. Solve in world metres against the actual steered hardware
    // after wrist flexion. The palm, blade and every pad stay fixed.
    internal sealed class ValleyBarSleeve
    {
        readonly struct Tube
        {
            readonly Vector3 start,axis;
            readonly float square,radius;
            internal Tube(Transform t,Vector3 a,Vector3 b,float r)
            {
                start=t.TransformPoint(a);
                axis=t.TransformPoint(b)-start;
                square=axis.sqrMagnitude;
                radius=r*Mathf.Abs(t.lossyScale.y);
            }
            internal float Gap(Vector3 wrist,Vector3 arm,float length2)
            {
                var d=wrist-start;
                float b=Vector3.Dot(arm,axis),e=Vector3.Dot(axis,d),f=Vector3.Dot(arm,d);
                float det=length2*square-b*b;
                float u=det>1e-12f?Mathf.Clamp01((b*e-f*square)/det):0;
                float v=square>1e-10f?Mathf.Clamp01((e+b*u)/square):0;
                u=Mathf.Clamp01((b*v-f)/length2);
                // Conservative cross sections measured along Najin mesh 4
                // from the tucked carpal ring to the upper forearm.
                float width=.0255f+.0116f*Mathf.SmoothStep(0,1,u*1.72f);
                return (d+arm*u-axis*v).magnitude-radius-width;
            }
        }
        readonly Tube[] hull=new Tube[8];
        int n,age=-1;
        Vector3 stored;
        internal float Before,After,Shift;
        internal int Part;
        internal bool Current=>age==Time.frameCount;
        void Sample(ValleyBicycle bike)
        {
            n=0;
            // Street/Cycle meshes 5522, 5520, 5551+6604 and 5543.
            // Offsets are in each Blender part's imported local frame.
            // The lever rotates with braking and the horn can detach.
            var grip=bike.Part("left_grip");
            if(grip&&!grip.Detached)
                hull[n++]=new(grip.transform,new(-.054f,0,0),new(.054f,0,0),.0192f);
            var bar=bike.Part("steering");
            if(bar&&!bar.Detached)
                hull[n++]=new(bar.transform,new(.125f,.29f,.065f),new(.213f,.296f,.08f),.021f);
            var horn=bike.Part("horn");
            if(horn&&!horn.Detached){
                var t=horn.transform;
                hull[n++]=new(t,new(0,-.007f,0),new(0,.007f,0),.0326f);
                hull[n++]=new(t,new(0,.007f,0),new(0,.023f,0),.022f);
                hull[n++]=new(t,new(0,-.041f,.012f),new(0,-.016f,.008f),.0153f);
            }
            var lever=bike.Part("left_lever");
            if(lever&&!lever.Detached){
                var t=lever.transform;
                hull[n++]=new(t,new(0,0,0),new(.006f,-.014f,-.014f),.016f);
                hull[n++]=new(t,new(.005f,-.014f,-.014f),new(.033f,-.025f,-.031f),.0097f);
                hull[n++]=new(t,new(.033f,-.025f,-.031f),new(.086f,-.045f,-.026f),.0101f);
            }
        }
        float Margin(Vector3 wrist,Vector3 arm,out int part)
        {
            float d=1,length2=arm.sqrMagnitude;
            part=-1;
            for(int i=0;i<n;i++){
                float gap=hull[i].Gap(wrist,arm,length2);
                if(gap<d){d=gap;part=i;}
            }
            return d;
        }
        internal void Fit(ValleyBicycle bike,Transform hand,float dt,float upper,float lower,
                          ref Vector3 shoulder,ref Vector3 elbow)
        {
            Sample(bike);
            var wrist=hand.position;
            var from=elbow-wrist;
            if(from.sqrMagnitude<.001f)return;
            var origin=from.normalized;
            var previous=age>=0&&Time.frameCount-age<3?bike.transform.TransformDirection(stored):default;
            age=Time.frameCount;
            Before=After=Margin(wrist,from,out Part);
            Shift=0;
            if(Before>.008f&&previous.sqrMagnitude<.000002f){stored=default;return;}
            var clavicle=shoulder;
            var back=-hand.forward;
            float cone=Mathf.Min(.684f,Vector3.Dot(back,origin))-.00001f;
            float cost=float.PositiveInfinity;
            var best=from;
            int source=Part;
            float clearance=Before;
            // A continuous penalty on near misses starts the movement
            // before the hardware cuts the silhouette. Cap shoulder travel
            // and never increase a wrist angle that already exceeds 47°.
            void Consider(Vector3 unit){
                if(Vector3.Dot(unit,back)<cone)return;
                var candidate=unit*lower;
                float roll=Vector3.Distance(wrist+candidate,clavicle)-upper;
                if(Mathf.Abs(roll)>.086f)return;
                var change=candidate-from;
                float score=change.sqrMagnitude+.68f*roll*roll+.46f*(change-previous).sqrMagnitude;
                if(score>cost)return;
                float gap=Margin(wrist,candidate,out int index);
                if(gap<Mathf.Min(Before,0)-.0001f)return;
                float depth=Mathf.Max(0,.006f-gap);
                score+=78*depth*depth;
                if(score>=cost)return;
                cost=score;best=candidate;clearance=gap;source=index;
            }
            Consider(origin);
            Consider((from+previous*Mathf.Exp(-dt*12)).normalized);
            if(Before<.008f){
                // Search a small cone around the already fitted elbow.
                var x=Vector3.ProjectOnPlane(-bike.Right+Vector3.up*.32f,origin);
                if(x.sqrMagnitude<.001f)x=Vector3.ProjectOnPlane(bike.Forward,origin);
                x.Normalize();
                var y=Vector3.Cross(origin,x);
                for(int i=0;i<12;i++){
                    float roll=i*Mathf.PI/6;
                    var axis=x*Mathf.Cos(roll)+y*Mathf.Sin(roll);
                    for(int j=1;j<=6;j++){
                        float bend=j*7.5f*Mathf.Deg2Rad;
                        Consider(origin*Mathf.Cos(bend)+axis*Mathf.Sin(bend));
                    }
                }
                var centre=best.normalized;
                for(int j=0;j<8;j++){
                    float angle=j*Mathf.PI/4;
                    Consider((centre+.057f*(x*Mathf.Cos(angle)+y*Mathf.Sin(angle))).normalized);
                }
            }
            stored=bike.transform.InverseTransformDirection(best-from);
            Shift=stored.magnitude;
            After=clearance;Part=source;
            if(Shift<.00001f)return;
            elbow=wrist+best;
            shoulder=elbow+(clavicle-elbow).normalized*upper;
        }
    }


    public sealed partial class ValleyTape
    {
        // --weapon-cycle --cycle-utility only. Read the post-IK wrist from
        // the forearm midpoint independently of the hand/weapon rig.
        Vector3 lastUtilityElbow,lastUtilityWrist;
        float barBefore,barAfter,barShift;
        int barSamples,barFrame,elbowTick,wristTick;
        float handPeak,barPeak,propPeak,elbowStep,wristStep,lengthPeak,nearest,visor;
        int sampledUtility,missedUtility,heldUtility,breakUtility;
        bool ReviewUtilityPose(int id,bool third,int step){
            if(step==0){
                barBefore=barAfter=1;barShift=0;barSamples=barFrame=elbowTick=wristTick=0;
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
                if(!third&&left.barSweep!=null&&left.barSweep.Current){
                    var test=left.barSweep;barSamples++;
                    if(test.After<barAfter){barFrame=step;barAfter=test.After;}
                    barBefore=Mathf.Min(barBefore,test.Before);
                    barShift=Mathf.Max(barShift,test.Shift);
                }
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
                        if(de>elbowStep)elbowTick=step;
                        if(dw>wristStep)wristTick=step;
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
                if(!third&&ValleyMelee.IsWeapon(id)){
                    if(barSamples>0)Debug.Log($"RIDER BAR id={id} beforeMm={barBefore*1000:F2} afterMm={barAfter*1000:F2} shiftMm={barShift*1000:F2} frames={barSamples} worst={barFrame}");
                    else Debug.LogWarning($"RIDER BAR id={id} no 1P forearm samples");
                }
                pass&=sampledUtility==74&&missedUtility==0&&(!third||heldUtility>=32);
                Debug.Log($"RIDER CONTACT id={id} role={FieldUniform.Role} third={third} frames={sampledUtility} missing={missedUtility} held={heldUtility} wristMm={handPeak*1000:F2} barMm={barPeak*1000:F2} lengthMm={lengthPeak*1000:F2} propMm={propPeak*1000:F2} elbowStep={elbowStep:F4} wristStep={wristStep:F4} spikes={breakUtility} elbowTick={elbowTick} wristTick={wristTick} faceCentre={visor:F4} nearestBar={nearest:F4} pass={pass}");
            }
            return pass;
        }
    }
}
