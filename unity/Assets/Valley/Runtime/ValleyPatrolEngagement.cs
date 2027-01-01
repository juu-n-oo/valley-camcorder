using UnityEngine;

namespace ValleyCamcorder {
    // Solve the existing flight equation only when a shot is due. This predicts a
    // direction from a sighting, not a future transform. Flight, cover and damage
    // are still resolved by the ordinary projectile and its swept collision path.
    internal static class PatrolSight {
        internal static bool Aim(Vector3 offset,Vector3 lead,float speed,float drag,float boost,
                                 out Vector3 direction,out float flight,Vector3 recentWindChange=default,float gravity=ValleyToyCar.AirGravity,float maxTime=4.5f){
            direction=offset.normalized;
            flight=offset.magnitude/speed;
            if(flight<=.012f||flight>maxTime-.5f)return false;
            // Only a slope measured before the shot. Limit the extrapolation
            // as a gust can change direction before a long flight ends.
            var wind=ValleyFlight.Wind+recentWindChange*Mathf.Min(.52f,.35f*flight);
            for(int pass=0;pass<5;pass++){
                var v=direction*speed;
                Vector3 shift=Vector3.zero;
                float period=flight/10;
                for(int i=0;i<10;i++){
                    float burn=Mathf.Clamp(boost-i*period,0,period);
                    if(burn>0)shift+=ValleyFlight.Step(ref v,burn,drag,wind,gravity,thrust:5);
                    if(burn<period)shift+=ValleyFlight.Step(ref v,period-burn,drag,wind,gravity);
                }
                var error=offset+lead*flight-shift;
                if(error.sqrMagnitude<.0001f)return true;
                var rate=v-lead;
                float forward=Vector3.Dot(rate,direction);
                if(forward<speed*.16f)return false;
                float extra=Vector3.Dot(error,direction)/forward;
                direction=(direction+(error-rate*extra)/Mathf.Max(.65f,shift.magnitude)).normalized;
                flight+=extra;
                if(flight<.01f||flight>maxTime)return false;
                if(pass==4)return error.sqrMagnitude<.0625f;
            }
            return false;
        }
    }

    internal sealed partial class ValleyCharacterDemo {
        enum ResponseToCar { None, Recognising, Case, Place, Throw, Approach, Bypass }
        ResponseToCar counter;
        Vector3 counterGoal,armorNotice,chargePoint,caseFocus,ordnanceAim;
        float noticeUntil,sendAt,caseCheck,clearOfCharge,throwCommit;
        bool caseSolution;
        Vector3 placedAt,withdrawDir,remoteThrow;
        float closeForRemote;
        ValleyHouseArmor remoteSubject;
        ValleyThrown plantedTimer;
        float skirtSide;
        float remoteFlight;
        bool awaitingRemote;
        bool FootCombat=>guide&&guide.Teams&&guide.StrategicView.Managed&&!arena&&!armor&&!patrolBike&&!Swimming;
        internal ValleyHouseArmor IdentifiedCar=>opponent?opponent.armor:selectedPlayer?guide.Car:null;
        bool HasCase=>squadSlot%6==2&&(!patrolCase||patrolCase.Ammo+patrolCase.Reserve>0);
        bool HasCharge=>(squadSlot%6 is 1 or 2)&&Time.time>nextThrow&&(explosives==null||explosives.Ready);
        bool Capable=>HasCase||HasCharge;
        bool ShootingCase=>counter==ResponseToCar.Case;
        bool TakingLane=>counter is ResponseToCar.Approach or ResponseToCar.Bypass;
        bool EngagingCar=>counter is ResponseToCar.Recognising or ResponseToCar.Case or ResponseToCar.Throw or ResponseToCar.Place;
        bool BusyDevice=>explosives!=null&&explosives.Busy;
        bool UsingDevice=>counter is ResponseToCar.Throw or ResponseToCar.Place;
        bool VehicleOnly=>guide&&guide.Teams&&guide.StrategicView.Managed&&!arena&&IdentifiedCar;
        internal bool NoSmallArms=>VehicleOnly;
        bool CounterHigh=>EngagingCar||TakingLane||throwCommit>Time.time;
        bool HoldLongAim(Vector3 delta)=>ScopedPatrol&&delta.sqrMagnitude>=35*35&&!VehicleOnly&&
            !retake&&!RoomAssault&&firstStep<0;
        bool FilterShot=>NoSmallArms||EngagingCar;
        bool ScopedPatrol=>FootCombat&&Sharpshooter;
        float SightLimit=>ScopedPatrol?(directedScope||overwatch?162:140):115;
        float VehiclePriority{
            get {
                if(!guide.Teams||!guide.StrategicView.Managed)return !armor?1:armor.Scout?.65f:armor.MainIndex==0?.22f:armor.MainIndex==1?2.4f:5;
                if(armor)return armor.Scout?.72f:armor.MainIndex<=1?.26f:4;
                return !patrolBike&&Capable?.48f:5;
            }
        }
        void ResetVehicleOrder(){
            counter=ResponseToCar.None;
            noticeUntil=sendAt=caseCheck=clearOfCharge=throwCommit=0;
            remoteFlight=0;awaitingRemote=false;
            plantedTimer=null;skirtSide=0;
            closeForRemote=0;remoteSubject=null;
            caseSolution=false;lastVictim=-1;firstWound=-10;
            scopeBegan=fixTime=-10;followUntil=0;fixes=0;
        }

        // No live enemy reference leaves the spotter. A caller shares only the
        // last confirmed coordinate with nearby available allies.
        internal void ReportCar(Vector3 seen){
            if(Time.time<sendAt||!RecognisedContact||!guide.Teams||!guide.StrategicView.Managed||arena)return;
            sendAt=Time.time+2.6f;
            ValleyCharacterDemo gunner=null,sapper=null;
            float g=125*125,s=56*56;
            foreach(var mate in guide.rivals){
                if(!mate||mate==this||mate.Fallen||mate.Health<=0||mate.patrolBike||mate.Swimming||
                    mate.LocalFloorStep||mate.InTransit||mate.retake||guide.StrategicView.Enemies(this,mate))continue;
                float dist=(mate.Position-seen).sqrMagnitude;
                if(mate.armor){
                    if(dist<g&&mate.armor.CanRespond(mate)){
                        gunner=mate;g=dist;
                    }
                }else if(dist<s&&mate.Capable&&mate.State!=MatchState.Attack&&mate.Health>=35){
                    sapper=mate;s=dist;
                }
            }
            if(gunner)gunner.AcceptCarReport(seen);
            if(sapper)sapper.AcceptCarReport(seen);
        }
        void AcceptCarReport(Vector3 point){
            if(Time.time<noticeUntil&&(point-armorNotice).sqrMagnitude>14*14)return;
            if(Time.time>=noticeUntil&&ledger!=null){
                ledger.called++;
                if(armor&&armor.Scout)ledger.scoutCalls++;
            }
            armorNotice=point;noticeUntil=Time.time+6;
        }
        internal Vector3 RespondToCar(Vector3 fallback){
            if(Time.time>=noticeUntil||retake||LocalFloorStep||RoomAssault)return fallback;
            var offset=Vector3.ProjectOnPlane(armorNotice-Position,Vector3.up);
            if(offset.sqrMagnitude<9*9){noticeUntil=0;return fallback;}
            return armorNotice;
        }
        bool FriendsClear(Vector3 point,float radius){
            if(!guide.Staging&&guide.Allied(this)&&guide.Health>0&&(guide.GameCentre-point).sqrMagnitude<radius*radius)return false;
            foreach(var friend in guide.rivals){
                if(!friend||friend==this||friend.Health<=0||friend.Fallen||
                    (friend.Position-point).sqrMagnitude>=radius*radius)continue;
                if(!guide.StrategicView.Enemies(this,friend))return false;
            }
            return true;
        }
        Vector3 Egress(Vector3 at,Vector3 threat,float distance){
            var away=Vector3.ProjectOnPlane(at-threat,Vector3.up);
            if(away.sqrMagnitude<.01f)away=-body.forward;
            return at+away.normalized*distance;
        }
        // Only the planter knows the position of this live timer. Forecast
        // contact on the visible side of the vehicle, not at its centre.
        // A rocket sticks to the target during its own fuse delay.
        bool RisksTimer(Vector3 eye,Vector3 target,Vector3 lead,float flight=0){
            var timer=plantedTimer;
            if(!timer||timer.ShotFuse||!ValleyThrown.Live.Contains(timer))return false;
            float expires=timer.TimeLeft+ValleyThrown.TimerTail;
            if(expires<=0)return false;
            var device=timer.transform.position;
            var path=target-eye;
            float distance=path.magnitude;
            if(distance<.05f)return false;
            if(flight<=0)flight=distance/19;
            var contact=target;
            if(Physics.Raycast(eye,path/distance,out var h,distance,guide.interactionMask,QueryTriggerInteraction.Ignore)&&
               !h.transform.IsChildOf(body)){
                contact=h.point;
                flight*=h.distance/distance;
                bool riding=h.collider.GetComponentInParent<ValleyHouseArmor>()==IdentifiedCar||
                    (opponent?h.transform.IsChildOf(opponent.transform):h.transform.IsChildOf(guide.transform));
                if(!riding)lead=default;
            }
            // A direct touch can initiate the timer even before a rocket sticks.
            var track=contact-eye;
            float t=Mathf.Clamp01(Vector3.Dot(device-eye,track)/Mathf.Max(.0001f,track.sqrMagnitude));
            var closest=eye+track*t;
            float d=Vector3.Distance(closest,device);
            if(d<=ValleyThrown.TimerContact&&flight*t<expires){
                timer.counterProof?.Deferred(d,true);return true;
            }
            float delay=patrolCase?patrolCase.ImpactDelay:ValleyFlagCase.StandardDelay;
            if(flight+delay>=expires)return false;
            var projected=contact+lead*(flight+delay);
            float reach=ValleyThrown.ChainReach(patrolCase?patrolCase.BlastRadius:ValleyFlagCase.StandardRadius);
            if(!ValleyThrown.WaveReaches(projected,device,reach,guide.interactionMask,out d))return false;
            timer.counterProof?.Deferred(d,false);return true;
        }
        Vector3 SkirtTimer(Vector3 at){
            var radial=Vector3.ProjectOnPlane(at-chargePoint,Vector3.up);
            var tangent=Vector3.Cross(Vector3.up,radial.normalized);
            if(raidGoal.HasValue){
                var path=Vector3.ProjectOnPlane(raidGoal.Value-at,Vector3.up);
                float t=Mathf.Clamp01(-Vector3.Dot(radial,path)/Mathf.Max(.0001f,path.sqrMagnitude));
                if(path.sqrMagnitude>1&&(radial+path*t).sqrMagnitude>=12*12)return raidGoal.Value;
                if(skirtSide==0&&Mathf.Abs(Vector3.Dot(tangent,path))>.6f)
                    skirtSide=Mathf.Sign(Vector3.Dot(tangent,path));
            }
            if(skirtSide==0)skirtSide=(squadSlot/6)%2==0?1:-1;
            // This is an ordinary Route goal. Wall, footing, headquarters and
            // actor clearance checks still belong to the common movement code.
            return at+tangent*(skirtSide*3.5f)+radial.normalized*.38f;
        }
        void VehicleDecision(bool visible,Vector3 at){
            counter=ResponseToCar.None;
            if(!FootCombat||FloorCritical||firstStep>=0||tow||usingFixture||InExchange||disarmed>0||
               !guide.StrategicView.MayAttack(this))return;
            if(clearOfCharge>0&&(!plantedTimer||!ValleyThrown.Live.Contains(plantedTimer))){
                clearOfCharge=0;plantedTimer=null;
            }
            if(Time.time<clearOfCharge&&(at-chargePoint).sqrMagnitude<12*12){
                counterGoal=(at-chargePoint).sqrMagnitude<2.3f*2.3f?at+withdrawDir*3:Egress(at,chargePoint,4);
                counter=ResponseToCar.Bypass;
                return;
            }
            if(!visible){
                if(!retake&&!holdSector&&!RoomAssault&&!LocalFloorStep&&Time.time<noticeUntil&&Capable&&
                   (armorNotice-at).sqrMagnitude>10*10){
                    counterGoal=RespondToCar(raidGoal??at);
                    counter=ResponseToCar.Approach;
                }
                return;
            }
            var car=IdentifiedCar;
            if(!car||car.Hull<=0||!car.gameObject.activeInHierarchy)return;
            if(!RecognisedContact){counter=ResponseToCar.Recognising;return;}
            var target=VisibleTarget;
            ReportCar(target);
            var flat=Vector3.ProjectOnPlane(target-at,Vector3.up);
            float range=flat.magnitude;
            if(shield&&Capable)DropShield();
            if(throwCommit>Time.time&&BusyDevice){
                counter=squadSlot%6==2?ResponseToCar.Place:ResponseToCar.Throw;
                return;
            }
            bool closeCharge=HasCharge&&squadSlot%6==2&&!windowBetween&&Mathf.Abs(car.Speed)<1.35f&&
                Mathf.Abs(target.y-at.y)<2.1f&&!LocalFloorStep;
            if(closeCharge&&range>2.4f&&range<6.8f&&FriendsClear(at,10.2f)){
                counter=ResponseToCar.Place;
            }else if(closeCharge&&!retake&&range>=6.8f&&range<=(HasCase?8.5f:16f)&&
                     Mathf.Abs(car.Speed)<.65f&&FriendsClear(target-flat.normalized*5,10.2f)){
                // Only a slow target inside the launcher's minimum distance
                // (or a spent tube) justifies approaching on foot.
                counterGoal=target-flat.normalized*4.8f;
                counter=ResponseToCar.Approach;
            }else if(Time.time<closeForRemote&&car==remoteSubject&&range>13.8f&&range<21&&
                     !LocalFloorStep&&!retake&&!windowBetween){
                // The previous cast would have fallen short. Move to a
                // reachable throwing distance while the contact is visible.
                counterGoal=target-flat.normalized*11.5f;
                counter=ResponseToCar.Approach;
            }else if(HasCharge&&squadSlot%6==1&&range>8&&range<18.5f&&!windowBetween&&FriendsClear(target,6.3f)){
                counter=ResponseToCar.Throw;
            }else if(HasCase&&range>8.5f&&range<=30&&!windowBetween&&FriendsClear(target,6.2f)){
                if(RisksTimer(at+Vector3.up*.9f,target,Vector3.ClampMagnitude(observedVelocity,10))){
                    counterGoal=SkirtTimer(at);counter=ResponseToCar.Bypass;
                }else counter=ResponseToCar.Case;
            }else if(!LocalFloorStep&&!retake&&range<9){
                counterGoal=Egress(at,target,4.2f);
                counter=ResponseToCar.Bypass;
            }else if(!LocalFloorStep&&!retake&&Capable&&range>(HasCase?28:17)&&range<=76){
                counterGoal=target;
                counter=ResponseToCar.Approach;
            }else{
                // Everyone else keeps the issued objective instead of
                // emptying magazines into the vehicle's hull.
                counterGoal=raidGoal??Egress(at,target,3.5f);
                counter=ResponseToCar.Bypass;
            }
        }

        // Use the equipped launcher, ammunition, draw and reload animations.
        // Dropping sight during a launch cannot redirect a committed rocket.
        bool CounterPose(float dt){
            bool can=FootCombat&&!usingFixture&&!tow&&!shield&&disarmed<=0&&
                State is not (MatchState.Interrupted or MatchState.Tag or MatchState.Refill);
            bool live=ShootingCase&&can&&VehicleOnly&&Time.time-seenInPerson<.34f;
            bool servicing=patrolCase&&!patrolCase.Holstered&&(patrolCase.Busy||patrolCase.Servicing);
            if(can&&patrolEagle==null&&(UsingDevice||BusyDevice||signalAt>0&&Time.time>=signalAt)){
                if(patrolCase&&!patrolCase.Holstered)patrolCase.HideImmediately();
                matchProp.gameObject.SetActive(false);
                var chest=(joints[6].position+joints[12].position)*.5f;
                var p=UsingDevice?VisibleTarget:ordnanceAim;
                var turn=Quaternion.LookRotation(Vector3.RotateTowards(body.forward,(p-chest).normalized,1.2f,0),Vector3.up);
                if(ThrowPose(dt,chest,turn,p,UsingDevice&&State==MatchState.Attack))return true;
            }
            if(!live&&!(can&&servicing&&patrolEagle!=null&&!BusyDevice)){
                if(patrolEagle!=null&&patrolCase&&!patrolCase.Holstered)patrolCase.HideImmediately();
                return false;
            }
            if(!patrolCase)patrolCase=ValleyFlagCase.Issue(guide,this);
            if(patrolEagle!=null&&patrolEagle.Visible)patrolEagle.Hide();
            if(throwRig&&throwRig.gameObject.activeSelf)explosives.Hide();
            alert=Mathf.MoveTowards(alert,live?1:.48f,dt*4);
            CombatFootwork(dt,out _,out _);
            var target=live?VisibleTarget:body.position+Vector3.up*.8f+body.forward*12;
            CasePose(dt,target,true);
            return true;
        }
        void AimLauncher(float dt,Vector3 shoulder,Quaternion facing,Vector3 target,bool fire){
            if(patrolCase.State==ValleyFlagCase.Stage.Fire){
                patrolCase.PatrolStep(dt,shoulder,facing,caseFocus,false);
                return;
            }
            bool ready=fire&&ShootingCase&&VehicleOnly&&patrolCase.Ammo>0&&!patrolCase.Busy&&
                Time.time>=caseCheck&&RecognisedContact&&ReadyToShoot(shoulder,target);
            caseSolution=false;
            if(ready){
                caseCheck=Time.time+.17f;
                var origin=patrolCase.Muzzle;
                var v=Vector3.ClampMagnitude(observedVelocity,10);
                if(PatrolSight.Aim(target-origin,v,19,.0031f,.32f,out var dir,out float duration)&&
                    dir.y<.62f&&duration<=2.1f&&FriendsClear(target+v*(duration+.85f),6.3f)&&
                    !RisksTimer(origin,target,v,duration)&&BoreClear(origin,origin+dir*1.4f)){
                    caseFocus=origin+dir*(target-origin).magnitude;
                    caseSolution=true;
                }
            }
            patrolCase.PatrolStep(dt,shoulder,facing,caseSolution?caseFocus:target,caseSolution);
        }
        bool RemoteClear(){
            if(!FootCombat)return true;
            foreach(var shot in ValleyThrown.Live){
                if(shot&&shot.Waiting&&shot.OwnedCharge(guide,this)&&!FriendsClear(shot.transform.position,6.3f))return false;
            }
            return true;
        }
        bool PreparePlacement(Vector3 point,Vector3 threat){
            if(!FriendsClear(point,9.8f))return false;
            var away=Vector3.ProjectOnPlane(Position-threat,Vector3.up).normalized;
            if(away.sqrMagnitude<.9f)return false;
            for(int i=0;i<3;i++){
                var dir=Quaternion.AngleAxis(i==0?0:i==1?48:-48,Vector3.up)*away;
                if(!ClearStep(Position,dir,.34f,out _)||!Landing(Position,Position+dir*1.5f,out var pad)||
                    guide.StrategicView.Restricted(pad,Opposition))continue;
                placedAt=point;withdrawDir=dir;return true;
            }
            return false;
        }
        bool PrepareRemote(Vector3 target,Vector3 chest){
            // Commit once at the start of the swing. Keep the normal
            // throw speed; forecast the same drag and wind as ValleyThrown.
            var from=throwRig.TransformPoint(.12f,-.065f,.445f);
            float time=Mathf.Max(.55f,(target-chest).magnitude/13);
            float speed=((target-from)/time-Physics.gravity*(time*.5f)).magnitude;
            var lead=Vector3.ClampMagnitude(observedVelocity,8);
            if(!PatrolSight.Aim(target-from+lead*.6f,lead,speed,.019f,0,out var axis,out var t)||
               axis.y>.79f||t>2.4f||!BoreClear(chest,from)||!BoreClear(from,from+axis*.72f))return false;
            var point=target+lead*(.6f+t);
            if((point-chest).sqrMagnitude<7*7||!FriendsClear(point,6.4f))return false;
            remoteThrow=axis*speed;remoteFlight=t;ordnanceAim=point;return true;
        }
        void ThrowCommitted(int type){
            if(throwCommit<=0||Time.time>throwCommit)return;
            var device=explosives.Active>0?explosives.Charge(explosives.Active-1):null;
            if(device&&counterProof!=null)counterProof.Observe(device);
            if(type==2){
                plantedTimer=device;skirtSide=0;
                chargePoint=device?device.transform.position:placedAt;
                clearOfCharge=Time.time+8.8f;
                if(ledger!=null)ledger.planted++;
            }else{
                awaitingRemote=true;
                if(ledger!=null)ledger.thrown++;
            }
            throwCommit=0;
        }
        // Keep a short baseline between actual sightings. A report or a
        // change of opponent always discards it. This avoids frame-to-frame
        // velocity spikes on a staggered patrol and on the landing of a dive.
        Vector3 sightFix,measuredLead;
        Vector3 lastScopeWind,windChange;
        float lastWindTime;
        float scopeBegan=-10,fixTime=-10,followUntil;
        int fixes;
        bool FollowThrough=>ScopedPatrol&&Time.time<followUntil;
        void MeasureLead(Vector3 point,bool fresh){
            if(!ScopedPatrol||VehicleOnly)return;
            float now=Time.time,span=now-fixTime;
            if(fresh||span>.35f){
                scopeBegan=fixTime=now;sightFix=point;
                lastWindTime=Time.fixedTime;lastScopeWind=ValleyFlight.Wind;windChange=Vector3.zero;
                measuredLead=Vector3.zero;fixes=0;return;
            }
            if(span<.080f)return;
            float elapsed=Time.fixedTime-lastWindTime;
            if(elapsed>.04f){
                var wind=ValleyFlight.Wind;
                windChange=Vector3.ClampMagnitude((wind-lastScopeWind)/elapsed,2.5f);
                lastWindTime=Time.fixedTime;lastScopeWind=wind;
            }
            var sample=(point-sightFix)/span;
            sample.y=Mathf.Abs(sample.y)>2.2f?0:Mathf.Clamp(sample.y,-1.2f,1.2f);
            sightFix=point;fixTime=now;
            if(sample.sqrMagnitude>14*14){measuredLead=Vector3.zero;fixes=0;return;}
            if(sample.sqrMagnitude<.09f)sample=Vector3.zero;
            measuredLead=fixes==0?sample:Vector3.Lerp(measuredLead,sample,.76f);
            fixes++;
        }
        bool SettleSight(float rangeSq){
            if(rangeSq<45*45||!ScopedPatrol||tankTarget||VehicleOnly||retake||RoomAssault)return false;
            float held=Time.time-scopeBegan;
            // A running shooter can finish the initial slide or take a
            // second bearing. Never keep waiting for a stationary target.
            return held<.58f&&(held<.16f||fixes<1||attackEntry.Active||patrolVelocity.sqrMagnitude>.16f);
        }
        float ScopeSpread(bool steady){
            if(!steady)return .007f;
            if(overwatch)return .0014f;
            return Mathf.Lerp(.0021f,.00145f,Mathf.InverseLerp(.24f,.86f,Time.time-scopeBegan));
        }
        bool LongDirection(Vector3 muzzle,Vector3 target,out Vector3 heading){
            heading=Vector3.zero;
            if(!ScopedPatrol||tankTarget||VehicleOnly||(target-muzzle).sqrMagnitude<18*18)return false;
            var profile=patrolEagle.PelletProfile;
            // Only recent, personally observed motion from ObserveContact.
            var estimate=fixes>0&&Time.time-fixTime<=.16f?measuredLead:observedVelocity;
            var lead=Vector3.ClampMagnitude(estimate,10);
            return PatrolSight.Aim(target-muzzle,lead,profile.speed,profile.drag,0,out heading,out _,windChange);
        }
        // Link damage to actual shots, including misses in between. The array
        // exists only in --match-idle, and covers several shots still in flight.
        struct ScopeStamp {
            internal ValleyToyCar shot;
            internal int number;
        }
        ScopeStamp[] recentShots;
        int lastVictim=-1,lastLife,lastRound;
        float firstWound=-10;
        void TrackScopeShot(ValleyToyCar shot,float rangeSq){
            if(!shot)return;
            recentShots??=new ScopeStamp[8];
            recentShots[Throws&7]=new ScopeStamp{shot=shot,number=Throws+1};
            if(rangeSq<50*50)return;
            ledger.longShots++;
            if(patrolVelocity.sqrMagnitude<.09f)ledger.braced++;
            if(measuredLead.sqrMagnitude>.65f*.65f)ledger.leading++;
            if(exposedHeight>.001f)ledger.highSight++;
            if(rangeSq>=115*115)ledger.farShots++;
            else if(rangeSq>=85*85)ledger.midShots++;
            else ledger.nearShots++;
        }
        internal void ReviewDistanceHit(ValleyCharacterDemo victim,int before,int after,int weapon,
                                        float travelled,ValleyToyCar projectile){
            if(ledger==null||!ValleyEquipment.IsSniper(weapon)||after>=before||travelled<50||!projectile||
               (victim?!guide.StrategicView.Enemies(this,victim):guide.Allied(this)))return;
            var l=ledger;
            l.longHits++;l.farthest=Mathf.Max(l.farthest,travelled);
            if(travelled>=115)l.farHits++;
            else if(travelled>=85)l.midHits++;
            else l.nearHits++;
            if(!victim)l.humanHits++;
            int id=victim?victim.MatchSlot+1:0;
            int life=guide.StrategicView.Member(victim)?.deployments??-1;
            int round=0;
            if(recentShots!=null)foreach(var stamp in recentShots)
                if(stamp.shot==projectile){round=stamp.number;break;}
            if(after<=0){
                l.longKills++;
                if(before==100)l.one++;
                else if(before==50&&id==lastVictim&&life>=0&&life==lastLife&&lastRound>0&&
                        round==lastRound+1&&Time.time-firstWound<8)l.pairs++;
            }
            lastVictim=before==100&&after==50?id:-1;
            lastLife=life;lastRound=round;firstWound=Time.time;
        }
        internal void ReviewCarHit(){
            if(ledger!=null)ledger.vehicleHits++;
        }
        internal void ReviewCounterShot(int main){
            if(ledger==null)return;
            if(main==0)ledger.piercing++;
            else if(main==1)ledger.rocket++;
        }
    }

    internal sealed partial class ValleyHouseArmor {
        internal bool CanRespond(ValleyCharacterDemo actor){
            if(!actor||Hull<=45||Repairing||Flooded)return false;
            if(!Scout)return npc==actor&&Ready&&MainIndex<=1;
            return places[0].actor==actor&&places[0].Settled&&launched<2&&Occupants==1&&
                !WaitingForPlayer&&!DropRequested&&!AlliedPassenger;
        }
        // Match the two main feeds in Fly. The hull can only fire once its
        // physical turret limits and the safe standoff for a rocket are met.
        bool VehicleSight(Vector3 origin,ValleyHouseArmor rival,bool rocket,bool scout,out Vector3 aim){
            aim=default;
            var offset=rival.HullTarget-origin;
            if(rocket&&offset.sqrMagnitude<7.5f*7.5f)return false;
            var motion=rival.transform.forward*rival.Speed;
            var profile=ProjectileCurve(rocket,scout);
            if(scout&&offset.sqrMagnitude>profile.limit*profile.limit)return false;
            if(!PatrolSight.Aim(offset,motion,profile.speed,profile.drag,0,out var dir,out _,
                gravity:profile.gravity,maxTime:scout?7f:4.5f))return false;
            aim=origin+dir*offset.magnitude;
            if(scout)return true;
            var local=transform.InverseTransformDirection(dir);
            return Mathf.Abs(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg)<=28&&
                local.y>=-.157f&&local.y<=.359f;
        }
    }
}
