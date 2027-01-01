using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        float stumbleTime,drowningTime,fallenTime=-1,fallRoll,fallYaw,fallHeight,recoverStart;
        bool recoveryReleased;
        public bool Incapacitated => stumbleTime>0 || drowningTime>0 || Rewinding;
        float exposureStart,exposureEnd;
        internal float BlastExposure => exposureStart*Mathf.Clamp01((exposureEnd-life)/.34f);

        internal void HitByBlast(Vector3 at,float exposure,bool fatal=false,int? damageOverride=null,bool traffic=false)
        {
            if(Car&&Car.Hull>0)return;
            if(Staging||StrategicView&&StrategicView.Riding||Health<=0 || exposure<.035f) return;
            // A shock through intact planks can injure the pilot,
            // but must not start the on-foot tumble inside the console.
            if(!traffic&&flight!=null){
                float transfer=flight.CabinTransmission(at);
                if(transfer<1){
                    exposureStart=exposure*transfer;exposureEnd=life+.34f;
                    Damage(Mathf.RoundToInt(transfer*(damageOverride??Mathf.RoundToInt(12+45*exposure))),at-transform.position);
                    return;
                }
            }
            if(!traffic&&exposure>.25f&&this.exposure)this.exposure.Ignite();
            if(BicycleFall){
                Damage(fatal?Health:damageOverride??Mathf.RoundToInt(12+45*exposure),at-view.transform.position);
                var hip=BicycleFall.Hips;
                hip.AddForce(((hip.position-at).normalized+Vector3.up*.5f)*exposure*9,ForceMode.VelocityChange);
                return;
            }
            if(Bicycle) { Damage(fatal ? Health : damageOverride??Mathf.RoundToInt(exposure*35),at-view.transform.position); Bicycle.Eject(3+exposure*9,traffic?"collision":"blast",at); return; }
            if(!traffic){
                exposureStart=exposure;
                exposureEnd=life+.34f;
            }
            if(seated)
            {
                seated.Occupy(false);
                seated=null;
                body.enabled=true;
            }
            Damage(fatal ? Health : damageOverride??Mathf.RoundToInt(12+45*exposure),at-view.transform.position);
            if(Health<=0) ReleaseHeld(.49f);
            InterruptInteraction();
            Swimming=Diving=Prone=false;
            moveVelocity=Vector3.ProjectOnPlane(transform.position-at,Vector3.up);
            if(moveVelocity.sqrMagnitude<.01f) moveVelocity=-transform.forward;
            moveVelocity=moveVelocity.normalized*Mathf.Lerp(3.5f,10.6f,exposure);
            vertical=Mathf.Lerp(2.25f,5.5f,exposure);
            if(ValleyNajinAssets.Available && (fatal || exposure>=.25f))
            {
                if(held)ReleaseHeld(.49f);
                BeginPhysicalFall(null,moveVelocity+Vector3.up*vertical,traffic?"collision":"blast");
                return;
            }
            fallHeight=stance;
            fallRoll=Random.Range(51f,84f)*(Random.value<.5f ? -1 : 1);
            fallYaw=Random.Range(-76f,76f);
            fallenTime=-1;
            stumbleTime=.0001f;
        }

        internal ValleyCharacterDemo killer;
        internal float holdRespawn;
        const float SpectateDuration=4f;
        float replayAge;
        internal int MapCountdown=>Mathf.Max(0,Mathf.CeilToInt(SpectateDuration-replayAge));
        internal bool AutoMapOpened{get;private set;}
        float deathFov;
        Vector3 deathFrom;
        internal void RunOver(ValleyCharacterDemo source,Vector3 location,float speed,bool traffic=false){
            if(Health<=0||Rewinding)return;
            HitByBlast(location,Mathf.Clamp01(speed/8),speed>=7.3f,Mathf.RoundToInt(speed*speed*1.9f),traffic);
            if(Health<=0)killer=source;
        }
        internal void Spectate(float dt,bool heldKey){
            rewindTime+=dt;
            float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(rewindTime/.85f));
            var target=(killer?killer.Position:transform.position)+Vector3.up*1.12f;
            var offset=Vector3.ProjectOnPlane(deathFrom-target,Vector3.up).normalized;
            if(offset.sqrMagnitude<.01f)offset=-transform.forward;
            var direction=offset*3.7f+Vector3.up*.92f;
            if(Physics.Linecast(target,target+direction,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                direction=direction.normalized*Mathf.Max(.5f,hit.distance-.18f);
            var camera=view.transform;
            camera.position=Vector3.Lerp(deathFrom,target+direction,t);
            if((target-camera.position).sqrMagnitude>.001f)
                camera.rotation=Quaternion.Slerp(camera.rotation,Quaternion.LookRotation(target-camera.position),1-Mathf.Exp(-dt*12));
            view.fieldOfView=Mathf.Lerp(deathFov,34,t);
            holdRespawn=heldKey?Mathf.Clamp01(holdRespawn+dt):0;
            // Keep the Space shortcut. The optional killer-camera jump to
            // .85 s must not shorten the actual replay or map countdown.
            bool managed=StrategicView&&StrategicView.MatchLive&&!StrategicView.Active;
            if(managed)replayAge+=dt;
            if(holdRespawn>=1||managed&&replayAge>=SpectateDuration){
                AutoMapOpened=holdRespawn<1;
                view.fieldOfView=deathFov;
                holdRespawn=0;killer=null;
                Respawn();
            }
        }
        float deathAge;
        bool ShowFallBeforeReplay(float dt,bool grounded){
            deathAge+=dt;
            return grounded&&deathAge>=.42f;
        }

        bool AdvanceRecovery(float dt)
        {
            if(Rewinding)
            {
                Spectate(dt,rideTest?rideControls.jump:Input.GetKey(KeyCode.Space));
                return true;
            }
            if(stumbleTime>0)
            {
                StepFall(dt);
                return true;
            }
            if(Health>0) return false;
            if(drowningTime>0 || Underwater) StepDrowning(dt);
            else if(ValleyNajinAssets.Available&&!seated){
                BeginPhysicalFall(null,moveVelocity+Vector3.up*vertical,"down");
            }
            else if(ShowFallBeforeReplay(dt,true))EnterRewind();
            return true;
        }

        void StepFall(float dt)
        {
            stumbleTime+=dt;
            var position=transform.position;
            if(fallenTime<0)
            {
                body.height=Mathf.MoveTowards(body.height,.54f,dt*5.6f);
                body.center=Vector3.up*(body.height*.5f+.02f);
                body.stepOffset=.14f;
                vertical-=11.46f*dt;
                var offset=(moveVelocity+Vector3.up*vertical)*dt;
                if(!world.Map.Walkable(position+offset)) {offset.x=offset.z=0;moveVelocity=Vector3.zero;}
                var flags=body.Move(offset);
                if((flags&CollisionFlags.Sides)!=0) moveVelocity*=-.22f;
                if(vertical<0 && (flags&CollisionFlags.Below)!=0)
                {
                    var landing=-vertical;
                    fallenTime=0;
                    moveVelocity=Vector3.zero;
                    sound.WorldCue("floor-land",position,Mathf.Clamp(landing*.12f,.26f,.83f));
                    if(Health>0) Damage(Mathf.RoundToInt(Mathf.Clamp(landing*1.45f,3,13)));
                    if(Health<=0) ReleaseHeld(.46f);
                }
            }
            else fallenTime+=dt;
            var recover=fallenTime<0 || Health<=0 ? 0 : Ease(Mathf.InverseLerp(.14f,.74f,fallenTime));
            var fall=Ease(stumbleTime/.31f)*(1-recover);
            var rest=fallenTime<0 ? Mathf.Lerp(fallHeight,.48f,Ease(stumbleTime/.38f)) : .34f;
            stance=Mathf.Lerp(rest,1.62f,recover);
            view.transform.localPosition=Vector3.up*stance;
            view.transform.localRotation=Quaternion.Euler(pitch+fall*15,fallYaw*fall,fallRoll*fall);
            Equipment.Advance(dt,false,false,false,false,0,0,0);
            hands.Brace(stumbleTime,fall,dt);
            last=transform.position;
            if(Health<=0 && ShowFallBeforeReplay(dt,fallenTime>=0)) EnterRewind();
            else if(recover>=1)
            {
                stumbleTime=0;
                recoverAt=Mathf.Max(recoverAt,life+.25f);
                vertical=-2;
                hands.Brace(stumbleTime,0,dt);
            }
        }

        void StepDrowning(float dt)
        {
            if(drowningTime==0)
            {
                InterruptInteraction();
                Water.Bubbles(view.transform.position+view.transform.forward*.38f,19);
            }
            drowningTime+=dt;
            var age=drowningTime;
            var lurch=Ease(age/.58f)*(1-.48f*Ease(Mathf.InverseLerp(1.63f,2.71f,age)));
            var head=view.transform;
            if(age>=.62f && !recoveryReleased)
            {
                ReleaseHeld(.25f);
                sound.Cue("drown");
                Water.Bubbles(head.position+head.forward*.37f-Vector3.up*.15f,22);
            }
            if(body.enabled) body.Move(Vector3.down*(.27f+.14f*Mathf.Sin(age*7.13f))*dt);
            head.localPosition=new Vector3(Mathf.Sin(age*4.9f)*.11f*lurch,.86f,Mathf.Cos(age*4.3f)*.12f*lurch);
            head.localRotation=Quaternion.Euler(pitch+lurch*(29*Mathf.Sin(age*5.7f)+12),
                lurch*(32*Mathf.Sin(age*4.1f)+8*Mathf.Sin(age*11.9f)),lurch*35*Mathf.Sin(age*5));
            sound.WaterDepth(.42f);
            if(age>.62f) Equipment.Advance(dt,false,false,false,false,0,0,0);
            hands.Brace(age,lurch,dt);
            if(age>=3.10f) EnterRewind();
        }

        void ReleaseHeld(float speed)
        {
            if(recoveryReleased) return;
            recoveryReleased=true;
            if(held) held.Toss(view.transform.forward*speed+Vector3.down*.40f);
            else if(Equipment.Visible) Equipment.Toss(view.transform.forward*speed-Vector3.right*.24f);
            held=null;
        }

        void InterruptInteraction()
        {
            if(task) task.Release();
            task=null;
            gesture=held ? Gesture.Carry : Gesture.Idle;
            Equipment.Cancel();
            Resupply.Cancel();
            Prompt="";
            drawAfterPlacement=false;
        }

        void EnterRewind()
        {
            ReleaseHeld(.30f);
            InterruptInteraction();
            stumbleTime=drowningTime=0;
            rewindTime=.0001f;replayAge=0;AutoMapOpened=false;
            sound.WaterDepth(0);
            deathFov=view.fieldOfView;deathFrom=view.transform.position;holdRespawn=0;
            if(killer){
                // Keep the falling body out of the sightline. Pick a clear side once per cut.
                var target=killer.Position+Vector3.up*1.12f;
                var toward=Vector3.ProjectOnPlane(deathFrom-target,Vector3.up).normalized;
                if(toward.sqrMagnitude<.01f)toward=-transform.forward;
                foreach(float angle in new[]{58f,-58f,105f,-105f,0f}){
                    var candidate=target+Quaternion.AngleAxis(angle,Vector3.up)*toward*3.7f+Vector3.up*.92f;
                    if(Physics.Linecast(target,candidate,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    deathFrom=candidate;
                    break;
                }
                rewindTime=.85f;
                Spectate(0,false);
                view.transform.LookAt(killer.Position+Vector3.up*1.12f);
            }
        }
    }
}
