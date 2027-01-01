using UnityEngine;
using Berth=ValleyCamcorder.ValleyStrategicView.AirRider;
using Ship=ValleyCamcorder.ValleyStrategicView.Airship;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class AirRider
        {
            internal bool Inside=>!Free||Below||Stairs||relieving;
            internal float blocked,watchTime;
            Vector3 laneGoal;
            int passSide;
            public void ManStation(int side){
                if(station>=0&&Mathf.Sign(Airship.Berth(station).x)==side)return;
                float best=999;int next=-1;
                for(int k=0;k<12;k++){
                    var p=Airship.Berth(k);
                    if(Mathf.Sign(p.x)!=side)continue;
                    bool held=false;
                    foreach(var r in field.crew)if(r!=null&&r!=this&&r.ship==ship&&r.station==k){held=true;break;}
                    if(held)continue;
                    float score=(local-p).magnitude;
                    if(score<best){best=score;next=k;}
                }
                if(next>=0)station=next;
            }
            Vector3 Station(bool displace){
                if(station<0)return new Vector3(local.x,0,local.z);
                var p=Airship.Berth(station);
                float s=Mathf.Sign(p.x),f=Mathf.Sign(p.z);
                if(displace&&Vector3.Distance(p,ship.Lane())<2.15f)
                    return new Vector3(s*1.52f,0,p.z);
                if(shiftSign!=0&&ship.age<yieldUntil)p.z+=f*shiftSign*.42f;
                p.x=s*(Width(p.z)-.355f);
                return p;
            }
            Vector3 TakeControls(){
                var p=new Vector3(Mathf.Sign(local.x)*1.31f,0,stairs*7.18f);
                if(ladder==0&&Mathf.Abs(local.z-p.z)<.16f)ladder=1;
                if(ladder==1&&Mathf.Abs(local.x)<.09f)ladder=2;
                if(ladder==0){
                    if(Mathf.Abs(local.x)>1.48f)return new Vector3(p.x,0,local.z);
                    return p;
                }
                if(ladder==1)return new Vector3(0,0,p.z);
                return new Vector3(0,0,stairs*2.95f);
            }
            Vector3 Route(Vector3 pad){
                // Two open cross-aisles at the mast, inside both stair guards.
                float side=Mathf.Sign(local.x);
                if(local.x*pad.x<0||Mathf.Abs(local.x)<1.11f){
                    if(Mathf.Abs(local.z)>2.71f&&Mathf.Abs(local.x)>1.07f)
                        return new Vector3(side*1.64f,0,Mathf.Sign(local.z)*1.36f);
                    if(Mathf.Abs(local.z)>1.65f)
                        return new Vector3(local.x,0,Mathf.Sign(local.z)*1.36f);
                    return new Vector3(Mathf.Sign(pad.x)*1.49f,0,local.z);
                }
                if(Mathf.Abs(local.z-pad.z)>1.26f&&Mathf.Abs(local.x)>1.95f)
                    return new Vector3(side*1.54f,0,local.z);
                if(Mathf.Abs(local.z-pad.z)>.59f&&Mathf.Abs(local.x)<1.95f)
                    return new Vector3(side*1.54f,0,pad.z);
                return pad;
            }
            void ApproachRail(float dt,Vector3 pad,bool duty,bool cover,bool alert,Vector3 target){
                var route=relieving?pad:Route(pad);
                Vector3 delta=Vector3.ProjectOnPlane(route-local,Vector3.up);
                float range=delta.magnitude;
                Vector3 face=duty&&range<.28f?Vector3.right*Mathf.Sign(pad.x):
                    alert?ship.Local(target)-local:range>.14f?delta:Vector3.right*Mathf.Sign(pad.x);
                if(face.x*face.x+face.z*face.z>.0001f)
                    heading=Mathf.MoveTowardsAngle(heading,Mathf.Atan2(face.x,face.z)*Mathf.Rad2Deg,dt*236);
                var before=local;
                Vector3 walk=range>.055f?delta.normalized*Mathf.Min(duty||relieving?2.31f:1.53f,range/Mathf.Max(dt,.001f)):Vector3.zero;
                if(blocked>.35f&&!Stairs&&range>.12f){
                    var aside=Vector3.Cross(walk,Vector3.up).normalized*(passSide==0?1:passSide);
                    walk=.35f*walk+aside*1.16f;
                    if(blocked>.97f){passSide=passSide>0?-1:1;blocked=0;}
                }
                Walk(ship.Level*walk,dt,false,false,false,!duty&&!relieving&&(alert||cover));
                if(relieving&&InPassage)relieving=false;
                blocked=range>.1f&&(local-before).magnitude<dt*.18f?blocked+dt:Mathf.MoveTowards(blocked,0,dt*1.9f);
            }
            void Evacuate(float dt){
                // Seek a clear side lane. Let the same support and arc tests
                // used for regular disembarkation veto unsafe jumps.
                if(station<0)ManStation(local.x<0?-1:1);
                var exit=Station(false);
                if(station<0)exit=new Vector3((Width(2.87f)-.43f)*Mathf.Sign(local.x),0,2.87f);
                ApproachRail(dt,exit,true,false,false,default);
                if(!Free||!Grounded||ship.age<checkEdge||Mathf.Abs(local.x)<Width(local.z)-.653f||
                    !BetweenRopes(local.z)||Mathf.Abs(Mathf.DeltaAngle(heading,90*Mathf.Sign(local.x)))>22)return;
                checkEdge=ship.age+.2f;
                if(AttemptVault(Mathf.Sign(local.x),true))ship.launches++;
            }
            float lookAgain;
            Vector3 heard;
            bool boardingNoise;
            // Watch the bearing of an approaching hull, even if the
            // original station faced the other way. A deck landing also
            // gives a short sound cue. Neither cue allows a shot. Targets
            // must still pass the ordinary vision and muzzle checks.
            void Lookout(){
                if(ship.age<lookAgain)return;
                lookAgain=ship.age+.37f+.021f*(index%5);
                boardingNoise=false;
                bool visitor=ship.Hostile(index);
                float best=9*9;
                foreach(var other in field.crew){
                    if(other==null||other==this||other.ship!=ship||other.Inside||
                       !field.Alive(other.index)||ship.Hostile(other.index)==visitor)continue;
                    float span=(other.local-local).sqrMagnitude;
                    if(span>=best)continue;
                    best=span;heard=other.local;boardingNoise=true;
                }
                if(boardingNoise||visitor)return;
                foreach(var nearby in field.ships){
                    if(nearby==ship||!nearby.Platform||!nearby.Hostile(index))continue;
                    var delta=ship.Local(nearby.At);
                    if(Mathf.Abs(delta.x)<4||Mathf.Abs(delta.y)>11||
                       delta.sqrMagnitude>Mathf.Min(27*27,ship.Visibility*ship.Visibility))continue;
                    var from=World+Vector3.up*1.28f;
                    var to=nearby.At+Vector3.up*1.33f;
                    if(ValleyHouseArmor.Obscured(from,to))continue;
                    if(Physics.Linecast(from,to,out var wall,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                       (!ValleyAirSurface.Find(wall.collider,out var patch)||patch.ship!=nearby))continue;
                    ManStation(delta.x>0?1:-1);
                    break;
                }
            }
            internal void OnDuty(float dt,bool visible,Vector3 enemy){
                if(ship.dropping&&!Below&&!Stairs&&(ship.hull<=0||ship.altitude<19)){
                    Evacuate(dt);return;
                }
                if(relieving){
                    ApproachRail(dt,TakeControls(),false,false,false,default);
                    return;
                }
                if(visible&&ship.age>=watchTime&&ship.admit!=index){
                    var relative=ship.Local(enemy);
                    if(Mathf.Abs(relative.x)>2)ManStation(relative.x>0?1:-1);
                    watchTime=ship.age+1.35f;
                }
                bool next=ship.admit==index&&ship.approachReady&&ship.Manned&&ship.Platform;
                if(!next&&!visible)Lookout();
                var pad=next?ship.Lane():Station(ship.admit>=0);
                bool checkSound=!next&&!visible&&boardingNoise;
                // Turn inboard after landing instead of continuing to
                // face the ship just left. Keep the gap clear for others.
                if(station<0&&ship.Hostile(index)&&!next&&Mathf.Abs(local.x)>1.65f)
                    pad=new Vector3(Mathf.Sign(local.x)*1.58f,0,local.z);
                ApproachRail(dt,pad,next,true,!next&&(visible||checkSound),checkSound?ship.Point(heard):enemy);
                if(!Free||ship.age<checkEdge||!Grounded)return;
                bool aligned=Mathf.Abs(Mathf.DeltaAngle(heading,90*Mathf.Sign(local.x)))<12;
                if(!aligned)return;
                bool manual=ship.pilot==0&&!Assigned&&!ship.Hostile(index)&&ship.Manned&&
                    ship.velocity.magnitude<.7f&&ship.age>6&&ship.Occupants>1;
                if(!next&&!manual)return;
                if(next&&(pad-local).magnitude>.207f||Mathf.Abs(local.x)<Width(local.z)-.647f)return;
                checkEdge=ship.age+.38f;
                if(AttemptVault(Mathf.Sign(local.x),true)){
                    ship.launches++;acrossClock=0;
                }else{
                    if(window){
                        var point=window.ClosestPoint(World+Vector3.up*.89f);
                        if((point-World).sqrMagnitude<42)
                            field.player.Facilities.BreachImpact(window,point,ship.Starboard*Mathf.Sign(local.x),29);
                    }
                    if(!next)return;
                    if(BattleRules.Developer&&acrossClock==0)Debug.Log($"AIR WAIT {index} edge={local:F2} reason={crossing}");
                    if(++acrossClock>=3){ship.ShiftLane();acrossClock=0;}
                }
            }
        }
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal Berth airPassenger;
        internal bool leftDeck;
        int priorShots;
        internal string AirStationStatus()=>
            $"s={State} stop={denied} eye={SightOrigin(Position).y-Position.y:F2} "+
            $"aim={exposedHeight:F2} health={Health} shots={Throws} clip={remaining}";
        float heldBehind;
        internal void JoinAir(Berth berth){
            airPassenger=berth;leftDeck=false;
            firstStep=-1;roomUntil=0;hurdleTime=0;lowAim=0;overwatch=false;
            path.Clear();ResetFloorTrip();
            raidGoal=null;nextScan=0;idleMarch=0;State=MatchState.Search;
            groundGrade=default;patrolVelocity=plannedVelocity=default;
            HQWarning.Reset();priorShots=Throws;heldBehind=0;
            CarryAir(berth);
        }
        internal void LeaveAir(){
            leftDeck=airPassenger!=null&&!airPassenger.Aboard;
            airPassenger=null;
        }
        internal void CarryAir(Berth r){
            if(airPassenger!=r||Fallen||!body)return;
            body.SetPositionAndRotation(r.World,Quaternion.Euler(0,r.Course,0));
            checkPoint=r.World;
        }
        internal void AirLanding(Vector3 feet,float impact,bool assisted,int building,int storey){
            body.position=feet;groundGrade=default;checkPoint=feet;
            patrolVelocity=plannedVelocity=Vector3.zero;idleMarch=retry=stationary=0;
            path.Clear();lastPlan=-1;remainingNodes=0;firstStep=-1;
            hurdleSettle=.26f;State=MatchState.Search;cooldown=.34f;
            LeaveAir();
            if(!assisted&&impact>8.5f&&!guide.world.Map.RiverAbove(feet)){
                healthExact=Mathf.Max(0,healthExact-Mathf.RoundToInt((impact-8.5f)*5));
                if(Health<=0){Fall(feet,Vector3.down*6);return;}
            }
            if(building<=0)return;
            var a=ValleyTower.Find(building);
            if(a==null)return;
            int side=(a.inv*(feet-a.zero)).x<0?-1:1;
            PlanFloorTrip(building,storey,ValleyGallery.RunIn(a,storey,side),false);
        }
        void StepAirPatrol(float dt){
            var r=airPassenger;
            bool contact=false;
            State=MatchState.Search;
            memory=Mathf.Max(0,memory-dt);
            cooldown=Mathf.Max(0,cooldown-dt*guide.opponentTempo);
            lowAim=0;firstStep=-1;counter=ResponseToCar.None;
            if(r.mode==Berth.Move.Drift||r.mode==Berth.Move.Vault)r.Transfer(dt);
            else if(r.InPassage||r.AtHelm)r.Passage(dt);
            else if(r.Aboard){
                var vessel=r.ship;
                if(priorShots<Throws){vessel.teamShots+=Throws-priorShots;priorShots=Throws;heldBehind=0;}
                bool found=!r.Inside&&guide.BattleLive&&guide.StrategicView.MayAttack(this)&&Acquire(r.World);
                if(found&&(EnemyFeet-r.World).magnitude<Mathf.Min(vessel.Visibility,ScopedPatrol?SightLimit:115)&&
                    InField(EnemyFeet-r.World)&&CanSee(EnemyCentre)){
                    ObserveContact(EnemyFeet);memory=4;lastSeen=EnemyFeet;contact=true;
                    VehicleDecision(true,r.World);
                    State=MatchState.Attack;
                }
                if((found&&!contact||contact&&cooldown<=0)&&remaining>0){
                    heldBehind+=dt;
                    if(heldBehind>.9f){
                        heldBehind=0;r.yieldUntil=vessel.age+1.65f;r.shiftSign=r.shiftSign>0?-1:1;
                        nextScan=0;
                    }
                }
                if(!r.Inside&&remaining==0)State=MatchState.Refill;
                r.OnDuty(dt,contact,contact?EnemyCentre:default);
                if(!r.Free)State=MatchState.Search;
            }
            if(airPassenger==null)return;
            CarryAir(r);
            patrolVelocity=r.Aboard?r.ship.Level*r.travel:Vector3.zero;
        }
        bool AirDutyPose(){
            var r=airPassenger;
            if(r==null)return false;
            if(!r.Inside){
                if(r.brace>0)joints[1].position+=Vector3.up*(.071f*r.brace);
                if(Mathf.Abs(r.tilt)>.001f){
                    joints[1].position-=Vector3.up*(.067f*Mathf.Abs(r.tilt));
                    joints[2].rotation=Quaternion.AngleAxis(-8.9f*r.tilt,body.forward)*joints[2].rotation;
                }
                return false;
            }
            if(matchProp&&matchProp.gameObject.activeSelf)matchProp.gameObject.SetActive(false);
            if(patrolEagle!=null&&patrolEagle.Visible)patrolEagle.Hide();
            if(patrolCase&&!patrolCase.Holstered)patrolCase.HideImmediately();
            if(melee!=null&&melee.Active)melee.Hide();
            if(throwRig&&throwRig.gameObject.activeSelf)explosives.Hide();
            float sit=r.sitting;
            if(sit>.001f){
                joints[1].position+=(-body.up*.155f-body.forward*.036f)*sit;
                joints[2].rotation=Quaternion.AngleAxis(8*sit,body.right)*joints[2].rotation;
                for(int side=0;side<2;side++){
                    int arm=6+side*6;
                    float sign=side==0?-1:1;
                    var foot=body.position+body.forward*.296f+body.right*(sign*.097f)+body.up*.061f;
                    ReachMatch(arm+3,Vector3.Lerp(joints[arm+5].position,foot,sit),body.up+body.forward);
                    var stick=body.position+body.forward*.327f+body.right*(sign*.194f)+body.up*.598f;
                    ReachMatch(arm,Vector3.Lerp(joints[arm+2].position,stick,sit),body.right*sign-body.up);
                }
            }
            if(r.breach>.01f){
                joints[2].rotation=Quaternion.AngleAxis(29*r.breach,body.right)*joints[2].rotation;
                for(int side=0;side<2;side++){
                    int j=9+side*6;
                    joints[j].rotation=Quaternion.AngleAxis(-r.breach*(side==0?61:34),body.right)*joints[j].rotation;
                    joints[j+1].rotation=Quaternion.AngleAxis(76*r.breach,body.right)*joints[j+1].rotation;
                }
            }
            if((r.mode!=Berth.Move.Vault||r.HandPlant>.34f)&&r.RailHand(out var point,out _)){
                for(int side=0;side<2;side++){
                    float sign=side==0?-1:1;
                    if(r.mode==Berth.Move.Vault||r.stairs==sign)
                        ReachMatch(6+side*6,point+(r.mode==Berth.Move.Vault?body.right*(.157f*sign):default),
                            body.right*sign-body.up);
                }
            }
            return true;
        }
    }
}
