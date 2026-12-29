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
        float wandUntil,checkArcAt;
        Vector3 wandLanding;
        internal string wandCheck;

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
            // A close-pass rider stows the sidearm before starting a swing.
            // Keep shooting at a distant target or when the lane is blocked.
            bool close=VanguardRole>=2&&!tankTarget&&offset.sqrMagnitude<9*9&&
                (patrolBike.Speed>.75f||blockedRide<.7f)&&Mathf.Abs(offset.y)<1.25f;
            mountedAim=!close&&offset.sqrMagnitude>2.25f&&facing>.29f&&Mathf.Abs(patrolBike.Steer)<24;
        }

        Vector3 RideApproach(Vector3 forward,Vector3 offset){
            // Aim to pass *beside* the other character, not run into them.
            // Line up ranged passes before the target occupies a full lane
            // scan. A late dodge would combine a sharp turn with braking.
            if(!passSawTarget||offset.sqrMagnitude>(VanguardRole<2?22*22:12*12)||tankTarget||windowBetween)return offset;
            var side=Vector3.Cross(Vector3.up,forward);
            float distance=offset.magnitude;
            float clearance=VanguardRole>=2?.79f:1.59f;
            float lateral=Mathf.Max(clearance,Vector3.Dot(offset,side)+clearance);
            var pass=offset+side*Mathf.Min(lateral,clearance*1.25f);
            if(distance<2.3f)pass+=forward*(2.3f-distance);
            return pass;
        }

        bool WandLane(Vector3 point){
            if(Time.time<checkArcAt)return false;
            checkArcAt=Time.time+.083f;
            if(passCounter!=null)wandCheck="recognition";
            // The eye made the identification. The throwing hand then needs
            // its own clear path to the release point and above the road.
            if(!ReadyToShoot(Position+Vector3.up*.91f,point))return false;
            if(passCounter!=null)wandCheck="friendly";
            // Never select a crowded landing area, even with friendly fire on.
            // Use only the last visual report and the known friendly roster.
            var landing=point+Vector3.ClampMagnitude(observedVelocity*.68f,1.7f);
            if(!guide.Staging&&guide.Health>0&&guide.Allied(this)&&
                (guide.transform.position-landing).sqrMagnitude<38)return false;
            foreach(var ally in guide.rivals){
                if(!ally||ally==this||ally.Fallen||ally.Health<=0||guide.StrategicView.Enemies(this,ally))continue;
                if((ally.Position-landing).sqrMagnitude<38)return false;
            }
            // Reject a low roof or cross-beam on either half of the toss.
            // The released object still uses continuous collision queries.
            var drift=patrolBike.Body.linearVelocity;
            var shoulder=joints[6].position;
            var start=shoulder+drift*.60f+patrolBike.Forward*.298f-body.right*.014f-body.up*.016f;
            float duration=Mathf.Clamp(Vector3.Distance(start,landing)/
                (13+Mathf.Max(0,patrolBike.Speed)),.64f,1.56f);
            var peak=Vector3.Lerp(start,landing,.5f)-Physics.gravity*(.125f*duration*duration);
            bool Blocked(Vector3 a,Vector3 b,string phase){
                if(!ValleyThrown.CastFlight(a,.028f,b-a,guide.interactionMask,patrolBike,out var hit,body)||
                    IsPlayer(hit.collider))return false;
                if(passCounter!=null)wandCheck=phase+"-"+hit.collider.name;
                return true;
            }
            if(Blocked(shoulder,start,"arm")||Blocked(start,peak,"rise")||Blocked(peak,landing,"fall"))return false;
            if(passCounter!=null)wandCheck="clear";
            return true;
        }
        // Leave room to brake before riding over the last observed landing.
        // This is a local estimate, independent of the prop's actual flight.
        float WandPace(Vector3 at,Vector3 forward,float limit){
            if(Time.time>=wandUntil)return limit;
            var to=Vector3.ProjectOnPlane(wandLanding-at,Vector3.up);
            if(Vector3.Dot(to,forward)<=0||Mathf.Abs(Vector3.Dot(to,Vector3.Cross(Vector3.up,forward)))>=8.6f)return limit;
            float safe=Mathf.Sqrt(7.8f*Mathf.Max(0,to.magnitude-8.75f));
            return Mathf.Min(limit,safe);
        }

        static float SweepDuration(int tool,int style)=>tool==2?.71f:style>=2?.80f:.625f;
        bool PlanPass(){
            if(!passSawTarget||Time.time<handBack||flinch>.42f)return false;
            var target=VisibleTarget;
            var delta=target-joints[6].position;
            var f=patrolBike.Forward;
            float along=Vector3.Dot(delta,f);
            if(along<-.12f||Mathf.Abs(delta.y)>3.8f)return false;
            float speed=Mathf.Max(0,patrolBike.Speed);
            int role=VanguardRole;
            int tool=role>=2?role:2+((passSerial+squadSlot)&1);
            int style=(passSerial+(role&1))%4;
            float closing=Vector3.Dot(patrolBike.Body.linearVelocity-observedVelocity,f);
            float lead=Mathf.Clamp(closing*SweepDuration(tool,style)*.43f,0,3.7f);
            float gap=delta.magnitude;
            float reach=tool==3?.86f:.51f;
            float across=Mathf.Abs(Vector3.Dot(body.right,delta));
            // Trigger on time to pass the shoulder, not the 3D distance to a
            // lower waist. The weapon still has to make real swept contact.
            bool inReach=along<=lead+reach&&across<reach+.47f&&Mathf.Abs(delta.y)<1.35f;
            if(inReach&&Time.time>=nextSweep&&!tankTarget&&ReadyToShoot(joints[6].position,target)){
                passWeapon=tool;
                passStyle=style;passSerial++;
                passTime=.0001f;
                nextSweep=Time.time+1.02f;
                // Commit to the observed torso and its recent movement at
                // wind-up. No live homing or contact through a missed swing.
                target+=Vector3.up*Mathf.Clamp(-delta.y*.38f,0,.24f)+
                    Vector3.ClampMagnitude(observedVelocity*(SweepDuration(tool,style)*.48f),.75f);
                if(passCounter!=null)Debug.Log($"MATCH SWEEP tool={tool} along={along:F2} across={across:F2} dy={delta.y:F2} closing={closing:F2} lead={lead:F2} ammo={remaining}");
            }else if(refillPhase<=0&&State!=MatchState.Refill&&Time.time>=nextLob&&mountedAim&&speed<16&&gap-speed*.60f>=8.4f&&
                gap<=19+Mathf.Min(speed*.6f,5)&&along>.69f*gap&&
                (role==1||role>=2&&Throws>0&&gap>13||remaining<=1)&&
                (saddleKit==null||saddleKit.Ready)&&WandLane(target)){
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
            // Keep the steering wrist fixed. Limit torso twist to the arm's
            // available extension rather than letting the right palm slide off.
            var shoulder=joints[12].position;
            var pivot=joints[3].position;
            float reach=Vector3.Distance(shoulder,joints[13].position)+Vector3.Distance(joints[13].position,where);
            float allowed=Mathf.Max(reach-.002f,Vector3.Distance(shoulder,where));
            bool Fits(float yaw)=>(pivot+Quaternion.AngleAxis(yaw,body.up)*(shoulder-pivot)-where).sqrMagnitude<=allowed*allowed;
            if(!Fits(angle)){
                float lo=0,hi=1;
                for(int i=0;i<5;i++){
                    float t=.5f*(lo+hi);
                    if(Fits(angle*t))lo=t;else hi=t;
                }
                angle*=lo;
            }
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
                wandLanding=passMark+lead;
                var cue=ValleyThrowKit.Chimes;
                if(cue)wandUntil=Time.time+Mathf.Max(0,cue.length-.38f);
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
            passTime=Mathf.Min(1,passTime+dt/SweepDuration(passWeapon,passStyle));
            tool.Patrol(passWeapon==2?ValleyMelee.Club:ValleyMelee.Yedo,passTime,passStyle);
            if(tool.Active&&tool.root){
                if(before<.29f&&passTime>=.29f){
                    VanguardAttack(passWeapon);
                    if(guide.sound)guide.sound.Cheek(guide,this);FieldTrace.Note(this,passWeapon==2?"clubPass":"bladePass");
                }
                PassTwist(-23*tool.Twist);
                var palm=joints[8];var shoulder=joints[6].position;
                var direction=Vector3.RotateTowards(body.forward,(passMark-shoulder).normalized,1.38f,0);
                var frame=Quaternion.LookRotation(direction,body.up);
                float arm=.48f*ActorScale;
                tool.Pose(shoulder,frame,-1,arm,passTime*6,out var goal,out var turn);
                var sweep=Mathf.Sin(passTime*Mathf.PI);
                var reach=Mathf.SmoothStep(0,1,Mathf.Min(passTime,1-passTime)*5.6f);
                // Keep the hand outside the left lever through the draw and
                // release. Steer the wrist through the middle of the swing.
                goal+=(-body.right*.071f+body.up*.060f)*sweep;
                float align=Mathf.SmoothStep(0,1,(passTime-.29f)/.17f)*
                    (1-Mathf.SmoothStep(0,1,(passTime-.54f)/.16f));
                var arc=Quaternion.AngleAxis((passTime-.49f)*(passStyle==1?-116:116),body.up)*direction;
                var cut=Quaternion.FromToRotation(turn*Vector3.forward,arc)*turn;
                turn=Quaternion.Slerp(turn,cut,.93f*align);
                goal=Vector3.Lerp(goal,shoulder+arc*(arm*.91f)-body.right*.025f,align);
                var grasp=Quaternion.LookRotation(turn*Vector3.down,turn*Vector3.right);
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
