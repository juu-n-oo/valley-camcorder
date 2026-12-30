using UnityEngine;

namespace ValleyCamcorder
{
    // The sign is rise per horizontal metre along the actual displacement.
    // A character crossing the same slope, turning in place or jumping does
    // not get the uphill sprint pose. No gravity is applied to a resting body.
    internal struct ValleyGrade
    {
        Vector3 direction;
        float effort,terrain,braking,tread,steepness;
        // Trunk pitch saturates on the playable paths. Keep shortening the
        // reach on still steeper ground to protect both legs through contact.
        internal float Steep=>steepness;
        internal float Up=>Mathf.Max(0,effort);
        internal float Down=>Mathf.Max(0,-effort);
        internal float Weight=>Mathf.Abs(effort);
        internal float Measured=>terrain;
        // Set only on the actor in a paired --grade-reference run.
        internal bool HoldLevelPitch;
        internal bool OnTread=>Mathf.Abs(tread)>.001f;
        internal Vector3 Direction=>direction;

        internal void Follow(Vector3 delta,float dt,Vector3 normal,bool supported,bool stairs=false)
        {
            if(dt<=0)return;
            if(!supported||normal.y<.61f||delta.sqrMagnitude>1||dt>.16f){
                this=default;
                return;
            }
            float rise=delta.y;
            delta.y=0;
            float distance=delta.magnitude;
            float speed=distance/dt;
            float target=0;
            if(speed>.08f){
                var course=delta/distance;
                // Retain the uphill side through a reversal while the lifted
                // foot and the chest rotate to the new direction of travel.
                float align=Vector3.Dot(direction,course);
                if(align<0){
                    direction=-direction;
                    effort=-effort;
                    braking=tread=0;
                }
                direction=direction.sqrMagnitude<.5f?course:
                    Vector3.Lerp(direction,course,1-Mathf.Exp(-dt*21)).normalized;
                terrain=-Vector3.Dot(normal,course)/normal.y;
                // A marked stair tread is level. Integrate its measured rise
                // over several contacts instead of converting a riser to a wall.
                float length=.23f+speed*.075f;
                tread=stairs?Mathf.Clamp((tread+rise/length)*Mathf.Exp(-distance/length),-.5f,.5f):0;
                if(stairs&&Mathf.Abs(tread)>Mathf.Abs(terrain))terrain=tread;
                float incline=Mathf.InverseLerp(.022f,.292f,Mathf.Abs(terrain));
                target=Mathf.Sign(terrain)*Mathf.Lerp(incline,Mathf.SmoothStep(0,1,incline),.52f);
                target*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.77f,speed));
            }else terrain=tread=0;
            float response=1-Mathf.Exp(-dt*(speed>.08f?10.5f:13));
            effort=Mathf.Lerp(effort,target,response);
            float steep=Mathf.InverseLerp(.28f,.58f,Mathf.Abs(terrain))*Mathf.Abs(target);
            steepness=Mathf.Lerp(steepness,steep,response);
            if(steepness<.0005f&&steep==0)steepness=0;
            if(Mathf.Abs(effort)<.0005f&&target==0)effort=0;
            braking=Mathf.Lerp(braking,Down,1-Mathf.Exp(-dt*(Down>braking?1.8f:7)));
        }

        // The leading foot takes over after the initial acceleration. Bound
        // the gain and relinquish it as soon as the input turns or stops.
        internal float Pace(Vector3 requested)
        {
            if(Weight<.001f||requested.sqrMagnitude<.04f)return 1;
            float alignment=Mathf.Clamp01(Vector3.Dot(direction,requested.normalized));
            return 1+alignment*(Down*(.155f-.088f*braking-Steep*(.012f+.047f*braking))
                -Up*(.115f+.075f*Steep));
        }
        internal float Drop(Vector3 motion)
        {
            if(terrain>=0||motion.sqrMagnitude<.000001f)return 0;
            return Mathf.Clamp(-terrain*Vector3.Dot(direction,motion),0,.16f);
        }
        internal float StepScale(float run)=>1-Up*Mathf.Lerp(.16f,.115f,run)-Down*Mathf.Lerp(.223f,.025f,run)-.09f*Steep;
        internal float ReachScale=>1-.145f*Up-.238f*Down-.135f*Steep;
        internal float Lead=>.022f*(Down-Up);
        internal float Shift=>.016f*(Up-Down);
        internal float Lift=>.054f*Up+.014f*Down;
        internal float Sink(float support)
        {
            // Offset the rear push relative to the early braking load. The
            // derivative vanishes as the other leg takes over the step.
            float down=Mathf.Sin(Mathf.PI*Mathf.Clamp01(support*1.17f));
            float up=Mathf.Sin(Mathf.PI*Mathf.Clamp01((support-.17f)/.83f));
            return Down*(.071f+.010f*down*down)+Up*(.041f-.013f*up*up)+.018f*Steep;
        }

        // Bend about the path's transverse axis, independently of view yaw.
        // The flat-ground clip already pitches forwards at speed. Measure its
        // inclination before adding the grade so the two do not stack blindly.
        internal Quaternion Lean(Vector3 spine,Vector3 axis,float run,float support,float amount,float posture=0)
        {
            if(HoldLevelPitch||Weight<.001f||amount<=0)return Quaternion.identity;
            float pitch=Mathf.Atan2(Vector3.Dot(spine,axis),spine.y)*Mathf.Rad2Deg;
            float pop=Mathf.Sin(Mathf.PI*Mathf.Clamp01(support));
            float target=Up>0?Mathf.Lerp(25,33,run)+1.9f*pop:-10+2.5f*run-2.3f*pop;
            float tilt=Mathf.Clamp(target+posture-pitch,-36,28)*Weight*amount;
            return Quaternion.AngleAxis(tilt,Vector3.Cross(Vector3.up,axis));
        }
    }

    // During acceleration the stride envelope may change under a planted
    // shoe. Carry the measured fore/aft difference through early swing. Save
    // a little more reach for a trailing shoe to avoid extending the knee.
    internal struct ValleyToeRelease{
        float offset,remaining;
        Vector3 course;
        internal float applied;
        internal void Load(float difference,Vector3 direction){
            offset=Mathf.Abs(difference)<.0005f?0:Mathf.Clamp(difference,-.040f,.052f);
            remaining=1;applied=0;course=direction;
        }
        internal float Swing(float flight,Vector3 direction){
            if(offset==0)return 0;
            float align=Mathf.InverseLerp(.70f,.99f,Vector3.Dot(course,direction));
            // Fade only once, even if a shorter step briefly increases support.
            remaining=Mathf.Min(remaining,Mathf.SmoothStep(1,0,flight/.36f)*Mathf.SmoothStep(0,1,align));
            applied=offset*remaining;
            if(remaining<=0)offset=0;
            return applied;
        }
    }

    // Lower convex profile of the two Blender shoes in ankle space. The
    // uniform on the player uses the patrol outsole under a taller ankle.
    // Rotation is measured relative to the support plane, not world up.
    internal static class ValleyOutsole
    {
        // Relative to a flat tread at the same stance anchor, advance
        // the ankle by integral(height d pitch) so the touching material
        // has zero tangential velocity. The height changes as contact moves
        // from heel through the sole to the toe. On a slope its normal
        // component also contributes to the horizontal displacement.
        internal static Vector3 RollTravel(float pitch,Vector3 normal,bool uniform,bool right){
            float h0=HeelLift(0,false,uniform,right);
            float hm=HeelLift(.5f*pitch,false,uniform,right);
            float h1=HeelLift(pitch,false,uniform,right);
            float arc=pitch*Mathf.Deg2Rad*(.16891f+(h0+4*hm+h1)/6);
            var along=Quaternion.FromToRotation(Vector3.up,normal)*Vector3.forward;
            var shift=along*arc+normal*(h1-h0);
            shift.y=0; // GroundedAnkleHeight supplies the height at the new position.
            return shift;
        }

        internal static float HeelLift(float pitch,bool patrol,bool uniform=false,bool right=false)
        {
            float rad=pitch*Mathf.Deg2Rad;
            float c=Mathf.Cos(rad),s=Mathf.Sin(rad);
            if(patrol||uniform){
                const float depth=.09024f;
                float tread=depth*c+(s>0?.084964f:-.000964f)*s;
                float rise=Mathf.Max(tread,.088f*c+(s>0?.224f:-.118f)*s)-depth;
                return uniform?.8f*rise+(.16891f-.8f*depth)*(c-1):rise;
            }
            // The two shoes have slightly different toe boxes. Each term is
            // the projection of one edge vertex (depth, forward distance)
            // onto the ground normal. Avoid per-frame vertex scans / arrays.
            float high;
            if(right){
                high=.168810f*c+.12615f*s;
                if(s<0){
                    high=Mathf.Max(high,.168457f*c-.05935f*s);
                    high=Mathf.Max(high,.168202f*c-.07302f*s);
                }else{
                    high=Mathf.Max(high,.168342f*c+.17865f*s);
                    high=Mathf.Max(high,.168065f*c+.18479f*s);
                    high=Mathf.Max(high,.167151f*c+.19368f*s);
                    high=Mathf.Max(high,.164341f*c+.20628f*s);
                    high=Mathf.Max(high,.159684f*c+.22372f*s);
                    high=Mathf.Max(high,.158508f*c+.22696f*s);
                    high=Mathf.Max(high,.157645f*c+.22824f*s);
                    high=Mathf.Max(high,.155247f*c+.23004f*s);
                }
            }else{
                high=.168911f*c+.13860f*s;
                if(s<0){
                    high=Mathf.Max(high,.168258f*c-.06970f*s);
                    high=Mathf.Max(high,.167989f*c-.07084f*s);
                }else{
                    high=Mathf.Max(high,.168299f*c+.18530f*s);
                    high=Mathf.Max(high,.167262f*c+.19594f*s);
                    high=Mathf.Max(high,.163602f*c+.21213f*s);
                    high=Mathf.Max(high,.159268f*c+.22775f*s);
                    high=Mathf.Max(high,.158202f*c+.23024f*s);
                    high=Mathf.Max(high,.156397f*c+.23203f*s);
                    high=Mathf.Max(high,.153995f*c+.23283f*s);
                }
            }
            return high-.16891f;
        }
    }
}
