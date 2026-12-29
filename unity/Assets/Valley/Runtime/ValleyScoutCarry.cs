using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        float GlassCrown=>design==4?.316f:design==7?.203f:design==3?.082f:.167f;

        // Same arched glazing profile used by the front skin in Cabin().
        // The passenger is near the curved outer quarter at 35-45 degrees.
        float GlassAt(float x,float y)
        {
            var h=fit.s;
            float v=Mathf.InverseLerp(h[5]-.045f,h[9]+.022f,y);
            float t=Mathf.Clamp01(Mathf.Abs(x)*2/Mathf.Lerp(1.625f,1.503f,v));
            return Mathf.Lerp(h[4]-.042f,GlassCrown,v)-.107f*t*t;
        }

        // S4's grille and bonnet stand above the inner dash by 16 cm in
        // donor coordinates. Use the live body stations before child scaling.
        Vector3 PassengerEye(Place s, Vector3 eye)
        {
            if(fit==null)return eye;
            float seated=PhaseRide(.77f,1,s.enter)*PhaseRide(.72f,1,s.transfer);
            float inSeat=seated*(1-PhaseRide(0,.84f,s.lean))*(1-PhaseRide(0,.9f,s.rise));
            float front=inSeat*(1-PhaseRide(53,100,Mathf.Abs(s.pan)));
            if(front<=0)return eye;
            Vector3 p=transform.InverseTransformPoint(eye);
            float room=Mathf.Max(0,fit.s[9]-.148f-p.y);
            float rise=Mathf.Min(room,Mathf.Max(.054f,fit.s[5]+.248f-p.y));
            // Arm crosses in front of the chest when facing the B pillar.
            // Rotate around a small torso arc to clear the passenger door.
            float side=PhaseRide(-4,43,s.pan);
            p+=new Vector3(-.066f-.094f*side,rise,-.093f+.019f*side)*front;
            return transform.TransformPoint(p);
        }

        // Fold at the elbows in the small front bay. Work on the rigid
        // assembly before hands, ejection, optics and live projectile sampling.
        // At full ADS the only travel is along the *swayed* sight line, so
        // both sights remain on the current reticle. No mesh rescaling.
        internal void FoldPassengerGrip(Transform arm,ValleyEquipment gear,Transform eye,Vector3 sight,
            float draw,float aim,bool longArm)
        {
            var seat=localSeat;
            if(fit==null||seat==null||seat.index!=1||!seat.Inside||!seat.Settled)return;
            float settled=PhaseRide(.18f,.93f,draw);
            if(settled<=0)return;
            var pivot=gear.MainHand.Point;
            var here=transform.InverseTransformPoint(pivot);
            var at=transform.InverseTransformPoint(eye.position);
            float sighted=PhaseRide(.08f,.996f,aim);
            var dir=Vector3.Lerp(eye.forward,sight,sighted).normalized;
            var axis=transform.InverseTransformDirection(dir);
            float reach=Vector3.Dot(pivot-eye.position,dir);
            float angle=PhaseRide(9,44,Mathf.Abs(seat.pan));
            float gap=at.y-here.y;
            float lift=Mathf.Clamp((gap-(longArm?.177f:.143f))*SizeFactor,0,.060f);
            float carry=(1-sighted)*(1-PhaseRide(16,54,seat.tilt));
            var offset=carry*(transform.up*lift-transform.right*(.009f*angle));
            float rail=Mathf.Min(.716f,fit.s[3]-.088f);
            float retract=0;
            void Allow(Vector3 local,float reserve,float width)
            {
                local+=transform.InverseTransformVector(offset);
                // A moving palm reaches the dash under the bottom of the
                // pane. Also account for the centre switch beside the driver.
                float x=Mathf.Abs(local.x);
                float near=DashboardZ-.119f;
                float cowl=Mathf.Min(fit.s[4]-.122f,near);
                float z=GlassAt(x+width,local.y+.074f);
                float limit=Mathf.Lerp(cowl,z,PhaseRide(DashboardY+.07f,DashboardY+.22f,local.y));
                float bySwitch=(1-PhaseRide(.125f,.255f,x))*(1-PhaseRide(DashboardY+.112f,DashboardY+.27f,local.y));
                limit=Mathf.Lerp(limit,Mathf.Min(limit,.368f),bySwitch);
                if(axis.z>.12f)retract=Mathf.Max(retract,(local.z+reserve-limit)/axis.z);
                if(axis.x>.12f)retract=Mathf.Max(retract,(local.x+width-rail)/axis.x);
            }
            Allow(here,longArm?.158f:.144f,.095f);
            // FBX support contacts are evaluated in the current pose. The
            // launcher set has not updated its procedural support hand yet.
            if(gear.Selected>=6&&gear.SupportHand is ValleyHandContact brace&&brace.Weight>.03f)
                Allow(transform.InverseTransformPoint(brace.Point),.122f,.077f);
            float nearest=longArm?.206f:.156f;
            float move=Mathf.Min(Mathf.Max(0,reach-nearest),retract*SizeFactor);
            offset-=dir*move;
            arm.position+=offset*settled;
        }
    }
}
