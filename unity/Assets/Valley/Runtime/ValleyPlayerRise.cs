using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        // Controls and the controller return immediately. Only the rise envelope
        // and camera inherit the previous pose; no input is queued or consumed.
        struct RiseState {
            internal bool active,follow,third;
            internal int health;
            internal float phase,side;
            internal Vector3 offset;
            internal Quaternion view;
        }
        RiseState risingFromFall;
        internal bool RisingFromFall=>risingFromFall.active;
        internal float RisePitch=>pitch;
        internal float RiseProgress=>risingFromFall.active?risingFromFall.phase:1;
        internal float RiseBrace=>risingFromFall.active?1-Mathf.SmoothStep(0,1,risingFromFall.phase/.63f):0;
        internal float RiseSide=>risingFromFall.side;
        internal bool RiseCamera=>risingFromFall.active&&risingFromFall.follow&&risingFromFall.phase<.66f;
        internal bool RiseExternal{
            get{
                if(!RiseCamera)return false;
                // Camera distance at impact can be a few centimetres against a
                // wall or metres in open space. Keep the complete body visible
                // until the remaining dolly reaches the head clearance shell.
                float remaining=1-Mathf.SmoothStep(0,1,risingFromFall.phase/.66f);
                var delta=transform.TransformPoint(risingFromFall.offset)-view.transform.position;
                return delta.sqrMagnitude*remaining*remaining>.28f*.28f;
            }
        }
        const float RiseLow=1.34f*ValleyNajin.ChildScale;

        bool RecoveryFootprint(Vector3 sample,out Vector3 foot,out bool flat){
            flat=false;foot=default;
            if(!ValleyNajinAssets.Available)return StandingPoint(sample,out foot);
            if(!world.Map.Walkable(sample)||!Physics.Raycast(sample+Vector3.up*.48f,Vector3.down,
                out var ground,1.12f,interactionMask,QueryTriggerInteraction.Ignore))return false;
            if(ground.normal.y<Mathf.Max(.5f,Mathf.Cos(body.slopeLimit*Mathf.Deg2Rad)))return false;
            var p=ground.point;
            // The ray starts above the pelvis. Under a low slab its first
            // downward hit can be the roof, not the player's supporting floor.
            if(p.y>sample.y+.08f&&Physics.Linecast(sample,p+Vector3.up*.012f,interactionMask,
                QueryTriggerInteraction.Ignore)){
                if(!Physics.Raycast(sample,Vector3.down,out ground,.88f,interactionMask,QueryTriggerInteraction.Ignore)
                   ||ground.normal.y<Mathf.Max(.5f,Mathf.Cos(body.slopeLimit*Mathf.Deg2Rad)))return false;
                p=ground.point;
            }
            if(world.Map.RiverAbove(p+Vector3.up*.30f))return false;
            bool Fits(float h,float radius){
                if(!Facilities.CanEnterTent(transform.position,p,h,false))return false;
                var a=p+Vector3.up*(.045f+radius);
                var b=p+Vector3.up*(.045f+h-radius);
                return !Physics.CheckCapsule(a,b,radius-.002f,interactionMask,QueryTriggerInteraction.Ignore);
            }
            // Move() retests the top cap as it grows, not just the final pose.
            if(!Fits(RiseLow,.24f*ValleyNajin.ChildScale)){
                if(!Fits(.72f*ValleyNajin.ChildScale,.17f*ValleyNajin.ChildScale))return false;
                flat=true;
            }
            foot=p;
            return true;
        }

        void ResumeFromGround(Vector3 foot,ValleyRiderRagdoll fall,bool flat){
            var eye=view.transform.position;
            var facing=view.transform.rotation;
            var shoulder=Vector3.Dot(fall.Head.position-fall.Hips.position,transform.right);
            float height=flat?.72f*ValleyNajin.ChildScale:RiseLow;
            body.stepOffset=flat?.14f:.32f;
            body.radius=(flat?.17f:.24f)*ValleyNajin.ChildScale;
            body.height=height;
            body.center=Vector3.up*(height*.5f+.02f);
            Warp(foot,yaw,pitch);
            Prone=flat;
            stance=height-.21f*ValleyNajin.ChildScale;
            view.transform.localPosition=Vector3.up*stance;
            if(!ValleyNajinAssets.Available)return;
            var avatar=GetComponent<ValleyYunmi>();
            risingFromFall=new RiseState {
                active=true,health=Health,side=shoulder>=0?1:-1,
                follow=avatar!=null,third=avatar&&avatar.ThirdPerson,
                offset=transform.InverseTransformPoint(eye),
                view=Quaternion.Inverse(Quaternion.Euler(pitch,yaw,0))*facing
            };
        }

        void FollowRise(float dt,Controls input,ref float target){
            ref var rise=ref risingFromFall;
            if(!rise.active)return;
            if(Health<rise.health||Health<=0||input.jump||input.z||Swimming||Diving||
               Car||Bicycle||BicycleFall||seated||Rewinding||Incapacitated){
                rise=default;return;
            }
            if(input.trigger||input.triggerHeld||input.aim||input.melee||input.interact||input.freeze)
                rise.follow=false;
            float seconds=input.move.sqrMagnitude>.015f||!rise.follow?.34f:.57f;
            rise.phase+=dt/seconds;
            if(rise.phase>=1){rise=default;return;}
            target=Mathf.Lerp(Mathf.Min(target,RiseLow),target,Mathf.SmoothStep(0,1,
                Mathf.InverseLerp(.19f,.92f,rise.phase)));
        }

        // Only called during the short transition. The origin tracks the current
        // heading, so a mouse turn never has to fight an old world rotation.
        internal void RiseView(Transform cameraRig,Vector3 chest,bool third){
            ref var rise=ref risingFromFall;
            if(!RiseCamera)return;
            if(rise.third!=third){rise.follow=false;return;}
            float t=Mathf.SmoothStep(0,1,rise.phase/.66f);
            Vector3 origin=transform.TransformPoint(rise.offset);
            Vector3 proposed=Vector3.Lerp(origin,cameraRig.position,t);
            // Pass just outside the shoulder instead of through the back
            // of the head. Spherecast both components as one camera move.
            if(!third)proposed+=(Vector3.up*.21f+transform.right*.23f)*(4*t*(1-t));
            Vector3 ray=proposed-chest;
            if(ray.sqrMagnitude>.0001f&&Physics.SphereCast(chest,.085f,ray.normalized,out var hit,
                ray.magnitude,interactionMask,QueryTriggerInteraction.Ignore))
                proposed=chest+ray.normalized*Mathf.Max(0,hit.distance-.025f);
            var look=Quaternion.Slerp(Quaternion.Euler(pitch,yaw,0)*rise.view,cameraRig.rotation,t);
            cameraRig.SetPositionAndRotation(proposed,look);
        }
    }
}
