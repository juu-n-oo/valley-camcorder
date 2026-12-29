using UnityEngine;
namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // Reserve a distinct belt pocket so mounting never converts a remote
        // charge on foot into a wand, or refills a pocket on re-boarding.
        ValleyThrowKit saddleKit;
        Transform saddleRig;
        int passWeapon,passStyle,passSerial;
        float passTime,nextSweep,nextLob,handBack;
        Vector3 passMark,passBearing;
        bool passSawTarget;

        void EndPass(){
            if(saddleRig&&saddleRig.gameObject.activeSelf)saddleKit.Hide();
            if(passWeapon>=2)melee?.Hide();
            passWeapon=0;passTime=handBack=0;passSawTarget=false;
        }
        void SeePass(bool clear,Vector3 offset){
            passSawTarget=clear&&!windowBetween&&patrolBike&&patrolBike.Ready&&!patrolBike.Dismounting;
            if(!passSawTarget)return;
            var f=patrolBike.Forward;
            float facing=Vector3.Dot(f,offset.normalized);
            // Fire only ahead of the bars. At close range allow side-by-side
            // contact without asking the steering arm to cross the stem.
            mountedAim=offset.sqrMagnitude>(VanguardRole>=2?24f:2.25f)&&facing>.29f&&Mathf.Abs(patrolBike.Steer)<24;
        }

        Vector3 RideApproach(Vector3 forward,Vector3 offset){
            // Aim to pass *beside* the other character, not run into them.
            if(!passSawTarget||offset.sqrMagnitude>12*12||tankTarget||windowBetween)return offset;
            var side=Vector3.Cross(Vector3.up,forward);
            float distance=offset.magnitude;
            float clearance=VanguardRole>=2?.79f:1.59f;
            float lateral=Mathf.Max(clearance,Vector3.Dot(offset,side)+clearance);
            var pass=offset+side*Mathf.Min(lateral,clearance*1.25f);
            if(distance<2.3f)pass+=forward*(2.3f-distance);
            return pass;
        }

        bool WandLane(Vector3 point){
            if((guide.transform.position-point).sqrMagnitude<38&&!guide.Staging&&guide.Allied(this))return false;
            foreach(var ally in guide.rivals){
                if(!ally||ally==this||ally.Fallen||ally.Health<=0||(ally.Position-point).sqrMagnitude>38)continue;
                if(!guide.CanHit(this,ally))return false;
            }
            var start=joints[6].position;
            var peak=Vector3.Lerp(start,point,.5f)+Vector3.up*1.28f;
            return !Physics.Linecast(start,peak,guide.interactionMask,QueryTriggerInteraction.Ignore);
        }

        bool PlanPass(){
            if(!passSawTarget||Time.time<handBack||flinch>.42f||refillPhase>0||State==MatchState.Refill)return false;
            var target=VisibleTarget;
            var delta=target-joints[6].position;
            var f=patrolBike.Forward;
            float along=Vector3.Dot(delta,f);
            if(along<-.12f||Mathf.Abs(delta.y)>3.8f)return false;
            float speed=Mathf.Max(0,patrolBike.Speed);
            int role=VanguardRole;
            int tool=role>=2?role:2+((passSerial+squadSlot)&1);
            float lead=Mathf.Clamp(Vector3.Dot(patrolBike.Body.linearVelocity-observedVelocity,f)*.315f,0,3.7f);
            float gap=delta.magnitude;
            float strike=(tool==3?1.13f:.84f);
            if(gap<strike+lead&&Time.time>=nextSweep&&!tankTarget&&Mathf.Abs(delta.y)<.91f&&
                Mathf.Abs(Vector3.Dot(body.right,delta))<strike+.24f&&ReadyToShoot(joints[6].position,target)){
                passWeapon=tool;
                passStyle=(passSerial+++(role&1))%4;
                passTime=.0001f;
                nextSweep=Time.time+1.02f;
            }else if(Time.time>=nextLob&&mountedAim&&speed<12&&gap-speed*.60f>=8.4f&&
                gap<=19+Mathf.Min(speed*.6f,4)&&along>.69f*gap&&
                (role==1||role!=0&&(Throws>0||remaining<=1))&&
                (saddleKit==null||saddleKit.Ready)&&ReadyToShoot(joints[6].position,target)&&WandLane(target)){
                if(!saddleRig){
                    saddleRig=new GameObject("Left saddle pocket").transform;
                    saddleRig.SetParent(transform,false);
                    saddleRig.localScale=Vector3.one/transform.lossyScale.x;
                    saddleKit=new ValleyThrowKit(guide,saddleRig,30,this);
                }
                saddleRig.gameObject.SetActive(true);
                passWeapon=1;
                passTime=0;
                nextLob=Time.time+(role==1?7:14);
            }else return false;
            passMark=target;
            passBearing=f;
            drawRide=0;
            if(matchProp)matchProp.gameObject.SetActive(false);
            if(patrolEagle!=null&&patrolEagle.Visible)patrolEagle.Hide();
            if(throwRig&&throwRig.gameObject.activeSelf)explosives.Hide();
            return true;
        }

        void PassGrip(float pressure){
            for(int d=0;d<4;d++)if(patrolDigits[d]){
                float curl=Mathf.Lerp(4,53+3*d,pressure);
                patrolDigits[d].localRotation=Quaternion.Euler(-curl,0,0);
            }
        }
        // Roll from the torso while the other arm compensates at the bar.
        void PassTwist(float angle){
            var wrist=joints[14];var where=wrist.position;var turn=wrist.rotation;
            var swivel=Quaternion.AngleAxis(angle,body.up);
            joints[3].rotation=swivel*joints[3].rotation;
            joints[5].rotation=Quaternion.AngleAxis(-.67f*angle,body.up)*joints[5].rotation;
            ReachMatch(12,where,body.right-body.up);
            wrist.rotation=turn;
        }
        void PassWand(float dt){
            bool start=passTime==0;
            passTime+=dt;
            // After losing sight, finish the gesture toward the last point
            // actually seen. Never steer an airborne prop or peek through walls.
            if(passSawTarget&&Time.time-observedAt<.2f)passMark=VisibleTarget;
            var hand=joints[8];
            var shoulder=joints[6].position;
            var away=Vector3.RotateTowards(passBearing,Vector3.ProjectOnPlane(passMark-shoulder,Vector3.up).normalized,.79f,0);
            var turn=Quaternion.LookRotation(away,body.up);
            saddleRig.SetPositionAndRotation(shoulder+turn*new Vector3(.115f,-.041f,-.14f),turn);
            var origin=saddleRig.TransformPoint(-.129f,.025f,.438f);
            var travel=passMark-origin;
            var drift=patrolBike.Body.linearVelocity;
            float duration=Mathf.Clamp(travel.magnitude/(13+Mathf.Max(0,Vector3.Dot(drift,away))),.64f,1.56f);
            var lead=Vector3.ClampMagnitude(observedVelocity*duration*.60f,1.7f);
            var release=(travel+lead)*(1+.006f*travel.magnitude)/duration-Physics.gravity*(.5f*duration);
            var velocity=drift+Vector3.ClampMagnitude(release-drift,16.5f);
            if(saddleKit.Step(dt,start,false,false,velocity,Time.time*4)){
                VanguardAttack(1);
                if(guide.sound)guide.sound.Cheek(guide,this);
                Throws++;FieldTrace.Note(this,"wandPass");
                cooldown=Mathf.Max(cooldown,.52f);
            }
            var pitch=saddleKit.CyclePitch;
            PassTwist(-7*pitch.x+9*(pitch.y+pitch.z));
            var aim=turn*Quaternion.Euler(-66+12*pitch.x-28*pitch.y,8,-7+14*pitch.x);
            var oldPalm=hand.TransformPoint(palmOffset);
            var grip=saddleKit.Grip(true).Point;
            float draw=Mathf.SmoothStep(0,1,passTime/.165f);
            var target=Vector3.Lerp(oldPalm,grip,draw);
            var wrist=Quaternion.Slerp(hand.rotation,aim,draw);
            ReachMatch(6,target-wrist*Vector3.Scale(hand.lossyScale,palmOffset),-body.right-body.up);
            hand.rotation=wrist;
            saddleRig.position+=hand.TransformPoint(palmOffset)-grip;
            PassGrip(pitch.z>0?Mathf.Lerp(.94f,.04f,Mathf.Clamp01(pitch.z*3)):1);
            if(!saddleKit.Busy){
                saddleKit.Hide();passWeapon=0;handBack=Time.time+.26f;
            }
        }
        void PassBlade(float dt){
            var tool=melee??=new ValleyMelee(guide,this);
            float before=passTime;
            passTime=Mathf.Min(1,passTime+dt/(passWeapon==2?.71f:passStyle>=2?.80f:.625f));
            tool.Patrol(passWeapon==2?ValleyMelee.Club:ValleyMelee.Yedo,passTime,passStyle);
            if(tool.Active&&tool.root){
                if(before<.29f&&passTime>=.29f){
                    VanguardAttack(passWeapon);
                    if(guide.sound)guide.sound.Cheek(guide,this);FieldTrace.Note(this,passWeapon==2?"clubPass":"bladePass");
                }
                PassTwist(-23*tool.Twist);
                var palm=joints[8];var shoulder=joints[6].position;
                var direction=Vector3.RotateTowards(body.forward,(passMark-shoulder).normalized,1.16f,0);
                var frame=Quaternion.LookRotation(direction,body.up);
                tool.Pose(shoulder,frame,-1,.48f*ActorScale,passTime*6,out var goal,out var turn);
                var grasp=Quaternion.LookRotation(turn*Vector3.down,turn*Vector3.right);
                var sweep=Mathf.Sin(passTime*Mathf.PI);
                var reach=Mathf.SmoothStep(0,1,Mathf.Min(passTime,1-passTime)*5.6f);
                // Keep the hand outside the left lever through the draw and release.
                goal+=(-body.right*.071f+body.up*.060f)*sweep;
                ReachMatch(6,Vector3.Lerp(palm.position,goal,reach),-body.right-body.up);
                palm.rotation=Quaternion.Slerp(palm.rotation,grasp,reach);
                tool.root.SetPositionAndRotation(palm.TransformPoint(palmOffset)-turn*tool.HandleCenter,turn);
                PassGrip(reach);
                tool.Contact(true);
            }
            if(passTime>=1){
                tool.Hide();passWeapon=0;passTime=0;
                handBack=Time.time+.12f;cooldown=Mathf.Max(cooldown,.17f);
            }
        }
        bool Skirmish(float dt){
            if(!patrolBike||!patrolBike.Ready||patrolBike.Dismounting||Swimming||disarmed>0||
                !guide.BattleLive||Health<=0||!guide.Teams||!guide.StrategicView.Managed){
                if(passWeapon!=0)EndPass();
                return false;
            }
            if(passWeapon==0&&(dt<=0||!PlanPass()))return false;
            RidePose();
            if(passWeapon==1)PassWand(dt);
            else PassBlade(dt);
            return true;
        }
    }
}
