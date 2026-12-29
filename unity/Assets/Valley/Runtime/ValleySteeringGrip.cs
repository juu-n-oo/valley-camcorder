using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // HouseArmor/HelmTrim is a polyline torus. Dimensions are in vehicle space;
        // the world-scaled hand is calibrated from the canonical Najin hand rig.
        const float SteeringRadius=.209f,SteeringTube=.036f;
        // MCP/PIP/DIP flexion and lateral spread. The thumb opposes the other
        // fingers from the driver side of the rim. Pre-fit once, no per-frame CCD.
        static readonly Vector4[] rimCurl={
            new(24.7f,24,28.7f,-2.1f),new(28,30.9f,35.4f,-.5f),
            new(27,30.4f,33.8f,.6f),new(14.7f,20.4f,23.5f,4.6f),new(-7.9f,65,1,0)
        };
        internal readonly struct SteeringHold
        {
            readonly float weight;
            readonly Vector3 along,inward;
            internal readonly Vector3 wrist;
            internal bool Active=>weight>0;
            internal SteeringHold(float blend,Transform wheel,Vector3 radius,float scale){
                weight=blend;
                along=wheel.forward;
                inward=-radius;
                wrist=wheel.position+radius*(SteeringRadius*scale+.033f)-along*.084f;
            }
            internal Vector3 Attach(Vector3 from)=>Vector3.Lerp(from,wrist,weight);
            internal void Aim(ref Vector3 forward,ref Vector3 up){
                forward=Vector3.Slerp(forward,along,weight);
                up=Vector3.Slerp(up,inward,weight);
            }
            internal void Close(ValleyHands.Chain hand){
                // The wrist frame must rotate with the wheel even if this frame
                // has an unusually large yaw step or a second camera pass.
                if(weight>.999f)hand.frame.rotation=Quaternion.LookRotation(along,inward);
                hand.SteeringCurl(rimCurl,weight);
            }
        }
        // Solve the reachable arc on the wrist circle. Keeping the old point
        // and clamping the arm alone leaves the hand suspended inside the hub.
        // Reserve 6 mm of the shoulder allowance and feather slip across 20 deg.
        static Vector3 SlideOnRim(Vector3 radial,Vector3 normal,Vector3 offset,float r,float reach){
            var p=offset-normal*Vector3.Dot(offset,normal);
            float d2=p.sqrMagnitude;
            if(d2<1e-9f)return radial;
            float d=Mathf.Sqrt(d2);
            p/=d;
            float threshold=(offset.sqrMagnitude+r*r-reach*reach)/(2*r*d);
            float dot=Mathf.Clamp(Vector3.Dot(radial,p),-1,1);
            if(threshold<=-1||dot>=threshold+.175f)return radial;
            float limit=Mathf.Acos(Mathf.Clamp(threshold,-1,1));
            float angle=Mathf.Acos(dot);
            float band=Mathf.Min(10*Mathf.Deg2Rad,Mathf.Min(limit,Mathf.PI-limit));
            float delta=angle-limit;
            if(delta<=-band)return radial;
            float shift=delta>=band?delta:(delta+band)*(delta+band)/(4*band);
            float sign=Vector3.Dot(normal,Vector3.Cross(radial,p))>=0?1:-1;
            return Quaternion.AngleAxis(sign*shift*Mathf.Rad2Deg,normal)*radial;
        }
        SteeringHold lastWheelLeft,lastWheelRight;
        internal SteeringHold SteeringFor(Place s,int side,ValleyHands.Chain hand,Vector3 shoulder,float reach){
            if(side<0)lastWheelLeft=default;else lastWheelRight=default;
            if(!helm||hand==null||!hand.female||Scout&&(s==null||s.index!=0))return default;
            float blend=PhaseRide(.79f,.975f,RideStage(s));
            if(s!=null){
                if(s.Side==side&&s.glass>0&&s.glass<1)return default;
                blend*=PhaseRide(.79f,.99f,s.transfer)*(1-PhaseRide(0,.2f,Mathf.Max(s.rise,s.lean)));
            }
            if(blend<=0)return default;
            // Stay clear of the horizontal spoke and the steep S3/S7 windscreen.
            float angle=(Scout&&(design==3||design==7)?-25:24)*Mathf.Deg2Rad;
            var radial=helm.right*(Mathf.Cos(angle)*side)+helm.up*Mathf.Sin(angle);
            var axle=helm.forward;
            var offset=shoulder-(helm.position-axle*.084f);
            radial=SlideOnRim(radial,axle,offset,SteeringRadius*SizeFactor+.033f,reach);
            var hold=new SteeringHold(blend,helm,radial,SizeFactor);
            if(side<0)lastWheelLeft=hold;else lastWheelRight=hold;
            return hold;
        }

        // Review-only signed distance in metres, including the approximate pad radius.
        internal bool ReviewWheel(string stage,ValleyHands.Chain hand,int sign){
            if(!helm||hand==null||!hand.frame.gameObject.activeInHierarchy)return false;
            float Gap(Vector3 p,float radius){
                var q=helm.InverseTransformPoint(p);
                float d=Mathf.Sqrt(q.x*q.x+q.y*q.y)-SteeringRadius;
                return (Mathf.Sqrt(d*d+q.z*q.z)-SteeringTube)*SizeFactor-radius;
            }
            float scale=hand.frame.lossyScale.y;
            float max=0,into=0;
            Vector4 tips=default;
            float thumb=0;
            for(int i=0;i<5;i++){
                float radius=(i==4?.006f:i<2?.0056f:.005f)*scale;
                var pad=hand.DigitPad(i);
                float e=Gap(pad,radius);
                if(i==4)thumb=e;else tips[i]=e;
                max=Mathf.Max(max,Mathf.Abs(e));
                for(int j=0;j<3;j++){
                    var a=hand.ReviewBone(i,j);
                    var b=j<2?hand.ReviewBone(i,j+1):pad;
                    for(int k=1;k<=4;k++)into=Mathf.Max(into,-Gap(Vector3.Lerp(a,b,k*.25f),radius));
                }
            }
            var hold=sign<0?lastWheelLeft:lastWheelRight;
            float wrist=Vector3.Distance(hold.wrist,hand.frame.position);
            bool pass=hold.Active&&max<.004f&&into<.003f&&wrist<.002f;
            Debug.Log($"WHEEL stage={stage} side={sign} angle={Steer*62:F1} scale={scale:F3} tipMm={tips*1000:F2} thumbMm={thumb*1000:F2} intoMm={into*1000:F2} wristMm={wrist*1000:F2} pass={pass}");
            return pass;
        }
    }
}
