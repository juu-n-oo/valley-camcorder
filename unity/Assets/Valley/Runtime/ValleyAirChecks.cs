using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class Airship
        {
            internal bool ClearTestPose(Vector3 p,Quaternion q)=>!Blocked(p,q);
            internal bool FansSteering=>turnLeft>turnRight+.35f&&turnRight>1&&
                Mathf.Abs(Mathf.DeltaAngle(fans[0].localEulerAngles.y,turnLeft))<.05f&&
                Mathf.Abs(Mathf.DeltaAngle(fans[1].localEulerAngles.y,turnRight))<.05f;
            internal bool ReverseThrust=>engine<-.156f&&Mathf.Abs(turnLeft)+Mathf.Abs(turnRight)<1;
            internal bool Flame=>fire.gameObject.activeInHierarchy&&throttle>.65f;
            internal bool TryLowBerth(float extra){
                foreach(var post in field.objectives){
                    if(post.disabled||post.locked||post.InBuilding)continue;
                    lookAt=post.point;
                    for(int i=0;i<54;i++){
                        var step=Quaternion.Euler(0,20*i,0)*Vector3.forward*(14+10*(i/18));
                        if(!GroundPoint(lookAt+step))continue;
                        var q=Quaternion.Euler(0,tangent,0);
                        var pad=berth+q*new Vector3(pierSide*5.71f,0,2.84f);
                        if(!Physics.Raycast(pad,Vector3.down,out var foot,6.45f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                            foot.normal.y<.92f||!field.layout.Contains(foot.point)||
                            !ValleyBlock.HasRoutes&&field.player.world.Map.RiverAbove(foot.point))continue;
                        var pos=berth+Vector3.up*extra;
                        if(extra>0&&Blocked(pos,q))continue;
                        PositionForTest(pos,q);
                        return true;
                    }
                }
                return false;
            }
            internal void PositionForTest(Vector3 p,Quaternion q){
                root.SetPositionAndRotation(p,q);
                speed=yawRate=rise=engine=0;velocity=Vector3.zero;
                Physics.SyncTransforms();
                altitude=Radar();
            }
        }
        IEnumerator WaitToStand(){
            if(player.FlightView){
                yield return Stick(new AirCommand{exit=true},.081f);
                yield return WaitAir(()=>player.flight!=null&&player.flight.Free,12);
            }
            VerifyAir(player.flight!=null&&player.flight.Free,"standing");
        }
        IEnumerator AtRail(AirRider r,float z,int side=1){
            r.heading=90*side;r.look=0;r.height=0;r.vertical=0;
            r.local=new Vector3(side*(AirRider.Width(z)-.488f),0,z);
            r.Carry();Physics.SyncTransforms();
            yield return new WaitForSeconds(.42f);
        }
        IEnumerator Leap(AirRider r){
            int k=r.attempts;
            player.rideControls=new ValleyPlayer.Controls{move=Vector2.up,jump=true,jumpHeld=true};
            yield return null;
            player.rideControls=default;
            yield return WaitAir(()=>r.attempts>k,1.3f);
            if(r.mode==AirRider.Move.Vault){
                yield return new WaitForSeconds(.073f);
                VerifyAir(!player.Equipment.Visible,"hands free",$"stowing={player.Equipment.Draw:F3}");
                yield return Photo("Plant");
                yield return new WaitForSeconds(.206f);
                yield return Photo("Arc-"+(r.seeking!=null?"ship":r.level.ToString()));
                yield return WaitAir(()=>Rider(0)==null||r.Free||r.mode==AirRider.Move.Drift,4);
            }
            Debug.Log($"AIR TOUCH attempts={r.attempts} house={r.house}/{r.level} mode={r.mode} crossing={r.crossing} pos={r.World:F2} yaw={r.heading:F2} deck={r.ship?.Code}");
        }
        IEnumerator CheckPier(Airship s){
            var r=player.flight;
            if(r==null)yield break;
            int f=int.TryParse(BattleRules.Param("--air-floor"),out var n)?Mathf.Clamp(n,2,15):9;
            int number=0;
            foreach(var a in ValleyTower.All){
                if(a.layout!="gallery"||a.top<f)continue;
                var forward=a.turn*Vector3.right;
                var pad=a.World(new Vector3(ValleyGallery.Span-2.84f,0,a.depth*.5f+6.31f),f);
                var q=Quaternion.LookRotation(forward);
                if(!s.ClearTestPose(pad,q))continue;
                number=a.number;
                s.PositionForTest(pad,q);
                yield return CheckApproach(s);
                yield return WaitToStand();
                yield return AtRail(r,2.84f);
                yield return See(s,"Dock",new(-16,10,-19),new(3,3,2.3f),55);
                yield return Photo("Sill");
                yield return Leap(r);
                yield return new WaitForSeconds(.33f);
                break;
            }
            var at=player.transform.position;
            bool ok=ValleyTower.TryLocate(at,out int b,out int actual,out var room)&&room=="Gallery"&&b==number&&actual==f;
            VerifyAir(number>0&&ok&&player.Health>0&&player.flight==null,"pier",$"to={number}/{f} now={b}/{actual}/{room} at={at:F2} hp={player.Health} status={r.crossing}");
            yield return Photo("Gallery");
        }
        IEnumerator KeepCourse(Airship a,Airship b){
            float until=Time.time+2.1f;
            while(!a.gone&&!b.gone&&Time.time<until&&player.flight?.ship!=b){
                a.speed=b.speed=10.4f;
                yield return null;
            }
        }
        IEnumerator CheckApproach(Airship s){
            yield return WaitAir(()=>s.laneOpen,1.21f);
            VerifyAir(s.LocalPilot&&s.dockName!=null&&s.laneOpen,"approach",
                $"subject={s.dockName} distance={s.dockGap} state={s.dockState}");
            yield return Photo("Approach");
        }
        IEnumerator CheckSightPicture(AirRider r,string name){
            var weapon=player.Equipment;
            yield return WaitAir(()=>weapon.Aim>.995f&&r.brace>.99f,2.3f);
            yield return new WaitForSeconds(.43f);
            yield return tail;
            var cam=player.view;
            Vector2 error;
            if(weapon.Selected<=3){
                var rear=cam.WorldToViewportPoint(weapon.RearSight);
                var front=cam.WorldToViewportPoint(weapon.FrontSight);
                error=new Vector2(Vector2.Distance(rear,Vector2.one*.5f),Vector2.Distance(front,Vector2.one*.5f));
                if(rear.z<.075f||front.z<=rear.z)error=Vector2.one;
            }else error=weapon.eagle.ReviewOptics(cam);
            var drift=weapon.ReviewTuck;
            VerifyAir(error.x<.012f&&error.y<.012f&&r.brace>.98f&&weapon.Aim>.99f,"rest sight",
                $"id={weapon.Selected} rear={error.x:F5} front={error.y:F5} yaw={drift.x:F3} tuck={drift.y:F4} eye={cam.transform.position.y-r.World.y:F3}");
            airShot?.Invoke("Air-"+name);
        }
        IEnumerator CheckAirDuel(Airship s){
            // No fixture ship, pose changes, free crew or synthetic
            // controls. Inspect the same two deployments chosen in the UI.
            var rival=Flying(PlayerTeam^1);
            VerifyAir(rival!=null&&rival.Duel&&s.Duel&&rival.GuidedAir&&rival.Occupants>0&&
                Actor(rival.pilot).wallet.balance==InitialFunds-Rules.AirPrice,"pair economy",
                $"npc={rival?.pilot} passengers={rival?.Occupants} funds={InitialFunds}");
            if(rival==null)yield break;
            int side=s.Local(rival.At).x>0?1:-1;
            var start=rival.At;
            float gap=Vector3.Distance(start,s.At);
            VerifyAir(ships.Count==2&&s.toto!=rival.toto&&Mathf.Abs(gap-11.48f)<.03f&&
                Mathf.Abs(s.At.y-start.y)<.05f&&s.ClearTestPose(s.At,s.Level)&&
                rival.ClearTestPose(start,rival.Level),"pair clearance",$"side={side} distance={gap:F3}");
            yield return CheckApproach(s);
            yield return See(s,"Pair",new(5.74f*side,6,32),new(5.74f*side,6.56f,0),49);
            yield return WaitAir(()=>s.Occupants>0,6);
            VerifyAir(s.Occupants>0,"both decks",$"friendly={s.Occupants} rival={rival.Occupants}");
            yield return WaitAir(()=>s.age>6,7);
            yield return See(s,"Broadside",new(5.74f*side,4.87f,10),new(5.74f*side,.63f,1.47f),67);
            float watch=7;
            bool cross=false,landing=false;
            while(!MatchEnded&&s.age<24&&!rival.gone&&!s.gone){
                bool trace=BattleRules.Developer&&s.age>=watch;
                if(trace)watch+=4;
                foreach(var member in crew){
                    if(member==null||member.index==0)continue;
                    if(trace&&member.Aboard&&member.Free&&Actor(member.index))
                        Debug.Log($"AIR LOOKOUT k={member.index} at={member.local:F2} yaw={member.heading:F1} "+
                            $"rest={member.brace:F1} {Actor(member.index).AirStationStatus()}");
                    if(member.mode==AirRider.Move.Vault&&member.seeking!=null)cross=true;
                    if(member.boardings>0&&member.Aboard&&member.ship.Hostile(member.index))landing=true;
                }
                if(s.age>19&&s.teamShots+rival.teamShots>0&&(landing||s.age>21))break;
                yield return null;
            }
            float moved=rival.gone?float.PositiveInfinity:Vector3.Distance(start,rival.At);
            VerifyAir(!s.gone&&!rival.gone&&rival.Manned&&moved<.51f,
                "pair hover",$"time={s.age:F1} distance={moved:F2} pilot={rival.pilot} crewed={rival.Manned} hull={rival.hull:F3}");
            VerifyAir(s.teamShots+rival.teamShots>0,"crew fire",$"own={s.teamShots} enemy={rival.teamShots}");
            Debug.Log($"AIR DUEL t={s.age:F1} shots={s.teamShots+rival.teamShots} boarding={cross} invader={landing}");
            yield return See(s,"Fight",new(3.91f*side,2.92f,-7.67f),new(side*5,.66f,-1.92f),77);
        }
        IEnumerator RailSights(){
            yield return WaitToStand();
            var r=player.flight;
            if(r==null||!r.Free)yield break;
            var gun=player.Equipment;
            int pos=0;
            foreach(int id in new[]{2,1,3,6,ValleyEagle.M60,ValleyEagle.Pecheneg}){
                yield return AtRail(r,2.93f,pos++%2==0?1:-1);
                gun.Select(id);
                yield return WaitAir(()=>gun.Visible&&!gun.Busy&&gun.Draw>.94f,4);
                if(!gun.Aiming){
                    player.rideControls=new ValleyPlayer.Controls{aim=true};
                    yield return null;player.rideControls=default;
                }
                VerifyAir(gun.Selected==id,"equip on rail",$"wanted={id} actual={gun.Selected}");
                yield return CheckSightPicture(r,"Rail-"+id);
                gun.StowImmediately();
            }
        }
        IEnumerator CheckBoarding(Airship s){
            var r=player.flight;if(r==null)yield break;
            Vector3 center=s.At;
            bool underway=BattleRules.Has("--air-underway");
            var flat=Quaternion.Euler(0,s.Yaw,0);
            s.PositionForTest(center,flat);
            var other=new Airship(this,PlayerTeam^1,-1,!s.toto,center+s.Starboard*11.48f,s.Yaw);
            ships.Add(other);other.Prepare();
            yield return CheckApproach(s);
            yield return WaitToStand();
            yield return AtRail(r,2.93f);
            VerifyAir(s.ClearTestPose(s.At,flat)&&other.ClearTestPose(other.At,flat),"side by side",$"distance={Vector3.Distance(s.At,other.At):F3}");
            yield return See(s,"Alongside",new(6,5,37),new(5.8f,6.49f,0),44);
            yield return See(s,"Gangway",new(5.74f,5,-11),new(5.74f,0,2.68f),64);
            var weapon=player.Equipment;
            yield return WaitAir(()=>weapon.Visible&&!weapon.Busy&&weapon.Draw>.92f,2.3f);
            player.rideControls=new ValleyPlayer.Controls{aim=true};
            yield return null;player.rideControls=default;
            yield return WaitAir(()=>r.brace>.96f&&weapon.Aiming,2.41f);
            VerifyAir(r.brace>.96f&&weapon.Aiming&&!player.AirLocked,"gun rest",
                $"weight={r.brace:F2} gear={weapon.Selected} ads={weapon.Aim:F2}");
            yield return CheckSightPicture(r,"Rail");
            // Both pilots are absent in this fixture. Maintain equal
            // headway during the leap without moving either transform.
            if(underway)player.StartCoroutine(KeepCourse(s,other));
            yield return Leap(r);
            yield return new WaitForSeconds(.32f);
            if(underway)VerifyAir(Vector3.Distance(center,s.At)>6&&r.ship==other,"underway",
                $"displacement={Vector3.Distance(center,s.At):F3}");
            VerifyAir(r.ship==other&&r.boardings==1&&player.flight==r&&r.Free&&other.Hostile(0)&&!other.LocalPilot&&player.Health>0,
                "boarding",$"from={s.Code} to={r.ship?.Code} hp={player.Health} pass={r.crossing}");
            yield return tail;
            var arm=player.hands.CurrentRight;
            var support=player.hands.CurrentLeft;
            float primary=arm.PalmError.magnitude,second=support.PalmError.magnitude;
            float gap=Vector3.Distance(arm.PalmContact,weapon.MainHand.Point);
            VerifyAir(weapon.Visible&&arm.ContactActive&&gap<.052f&&primary<.052f&&second<.052f,
                "return grip",$"grip={gap:F4} primary={primary:F4} support={second:F4} draw={weapon.Draw:F2} speed={other.speed:F2}");
            airShot?.Invoke("Air-Invade");
            if(r.ship==other){
                var initial=r.local;
                other.speed=5;
                yield return new WaitForSeconds(.84f);
                VerifyAir((player.transform.position-other.Point(r.local)).magnitude<.11f&&Vector3.Distance(initial,r.local)<.08f,
                    "follow",$"local={r.local:F2} initial={initial:F2} drift={Vector3.Distance(initial,r.local):F4}");
                yield return WalkLocal(r,new Vector3(-1.42f,0,2.36f),3);
                yield return WaitAir(()=>weapon.Visible&&!weapon.Busy,2);
                int before=weapon.Shots,loaded=weapon.Ammo;
                player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                yield return null;
                player.rideControls=new ValleyPlayer.Controls{triggerHeld=true};
                yield return WaitAir(()=>weapon.Shots>before,.82f);
                player.rideControls=default;
                VerifyAir(weapon.Shots>before&&weapon.Ammo<loaded&&r.ship==other&&r.Free,"infantry fire",
                    $"slot={weapon.Selected} shots={weapon.Shots-before} remaining={weapon.Ammo}/{loaded}");
                yield return Photo("Infantry");
                yield return WaitAir(()=>!weapon.Busy,2.5f);
                player.rideControls=new ValleyPlayer.Controls{reload=true};
                yield return null;player.rideControls=default;
                yield return WaitAir(()=>weapon.Ammo>=loaded,13);
                VerifyAir(weapon.Ammo>=loaded&&r.ship==other,"reload on deck",
                    $"ammo={weapon.Ammo} count={other.Occupants}");
                var here=r.local;
                player.rideControls=new ValleyPlayer.Controls{jump=true,jumpHeld=true};
                yield return null;player.rideControls=default;
                yield return new WaitForSeconds(.236f);
                VerifyAir(r.height>.125f&&!r.Grounded&&r.ship==other&&player.OnDeck,"jump aboard",$"y={r.height:F3}");
                yield return WaitAir(()=>r.Grounded,1.09f);
                VerifyAir(r.Grounded&&r.ship==other&&(r.local-here).magnitude<.08f&&player.Health>0,"land aboard");
            }
        }
        IEnumerator CheckLowLanding(Airship ship,bool high){
            bool usable=ship.TryLowBerth(high?9.25f:0f);
            VerifyAir(usable,high?"high site":"safe site",$"at={ship.At:F2} agl={ship.altitude:F2}");
            if(!usable)yield break;
            yield return WaitToStand();
            var r=player.flight;if(r==null)yield break;
            yield return AtRail(r,2.84f,ship.pierSide);
            yield return Photo("Shore");
            yield return Leap(r);
            yield return WaitAir(()=>player.flight==null||player.Health<=0,4.5f);
            var feet=player.transform.position;
            bool expected=high?player.Health>0&&player.Health<90:player.Health==100;
            bool safe=expected&&player.flight==null&&r.disembarks==1&&r.boardings==0&&
                !player.CombatBoundary.Active&&layout.Contains(feet)&&Vector3.Distance(feet,ship.At)<(high?20:12);
            VerifyAir(safe,high?"impact damage":"ground",$"feet={feet:F2} hp={player.Health} detached={player.flight==null} v={r.freeVelocity:F2}");
            if(!safe)yield break;
            player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
            yield return new WaitForSeconds(.56f);player.rideControls=default;
            float walked=Vector3.ProjectOnPlane(player.transform.position-feet,Vector3.up).magnitude;
            VerifyAir(walked>.16f&&player.Health>0&&!Active&&player.flight==null,"resume patrol",$"moved={walked:F3}");
            yield return Photo("Ground");
        }
        IEnumerator CheckEdge(Airship s){
            yield return WaitToStand();
            var r=player.flight;if(r==null)yield break;
            // A low exit separates the ten-second perimeter rule from
            // immediately fatal impact damage on a high-altitude jump.
            var anchor=s.At;
            bool low=false;
            for(int n=0;n<36;n++){
                var p=anchor+s.Starboard*((n%2==0?1:-1)*(n/2)*3.5f);
                var tip=p+s.Starboard*5-s.Bow*2.94f;
                p.y=tip.y=-110;
                float top=ValleyAirRim.Altitude(p,AirCeiling,0,s.root);
                float ground=ValleyAirRim.Altitude(tip,AirCeiling,0,s.root);
                if(Mathf.Min(top,ground)<-13||Mathf.Abs(top-ground)>6)continue;
                p.y=Mathf.Max(top,ground)+7.6f;
                if(layout.Contains(p)||layout.Contains(tip)||!s.ClearTestPose(p,s.Level))continue;
                s.PositionForTest(p,s.Level);low=true;break;
            }
            Debug.Log($"AIR PERIMETER low={low} altitude={s.altitude:F2}");
            yield return AtRail(r,-2.94f);
            VerifyAir(!player.CombatBoundary.Active&&!layout.Contains(player.transform.position),"above");
            yield return Leap(r);
            yield return WaitAir(()=>player.CombatBoundary.Active,3);
            float start=Time.time-player.CombatBoundary.Elapsed;
            yield return Photo("Warning");
            yield return new WaitForSeconds(2.1f);
            Debug.Log($"AIR AFTER VAULT flight={player.flight?.mode} pos={player.transform.position:F2} speed={r.freeVelocity:F2} warning={player.CombatBoundary.Elapsed:F2}");
            yield return WaitAir(()=>player.Health<=0||player.Rewinding,14);
            float duration=Time.time-start;
            VerifyAir(duration>=9.73f&&duration<10.4f&&player.Health<=0,"perimeter",$"elapsed={duration:F3} hp={player.Health}");
        }
        IEnumerator CheckDamage(Airship s){
            var origin=s.Eye;
            var axis=s.SightAxis;
            bool hit=Physics.Raycast(origin+axis*1.84f,-axis,out var h,2.14f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                ValleyAirSurface.Find(h.collider,out var q)&&q.ship==s&&q.part==AirPart.Camera;
            VerifyAir(hit,"glass",$"collider={h.collider?.name} location={h.point:F2}");
            s.Hit(AirPart.Envelope,s.Point(Vector3.up*9),s.Bow,-s.Bow,1,false,-1);
            s.Hit(AirPart.Hull,s.At,s.Bow,-s.Bow,3,false,-1);
            VerifyAir(s.lift<1&&s.hull==1,"fabric",$"lift={s.lift:F3}");
            yield return Photo("Last");
            player.airReview=new AirCommand{look=Vector2.right,forward=.41f};
            yield return new WaitForSeconds(.7f);
            s.Hit(AirPart.Camera,h.point,h.normal,-axis,2,false,-1);
            player.airReview=new AirCommand{tool=1,photo=true};
            float loss=s.age;
            yield return WaitAir(()=>s.age-loss>=.097f,2);
            yield return Photo("Tracking");
            yield return WaitAir(()=>s.age-loss>=.277f,2);
            yield return Photo("Echo");
            yield return WaitAir(()=>s.age-loss>=.63f,2);
            yield return Photo("NoSignal");
            yield return Stick(new AirCommand{tool=2,photo=true},.174f);
            yield return Stick(new AirCommand{tool=3,drop=true},.174f);
            VerifyAir(!s.Sight&&s.parcels==0&&s.rounds==0&&s.frames==0&&!s.forecastReady,"interlock");
            player.airReview=new AirCommand{fix=true};
            yield return new WaitForSeconds(1.7f);
            yield return Photo("Fix");
            yield return WaitAir(()=>s.signal,5);
            yield return new WaitForSeconds(.54f);
            yield return Photo("Sync");
            yield return WaitAir(()=>s.Sight&&!s.Broken,6);
            player.airReview=default(AirCommand);
            VerifyAir(s.Sight&&s.lift>=1,"recovery");
            yield return Photo("Recovered");
            s.Hit(AirPart.Turret,s.Muzzle,s.Bow,-s.Bow,4,true,-1);
            yield return Stick(new AirCommand{tool=2,photo=true},.19f);
            VerifyAir(s.turret==0&&s.hull==1&&s.Platform&&s.rounds==0,"cradle");
            yield return Photo("Disabled");
            s.Hit(AirPart.Hull,s.At,s.Bow,-s.Bow,3.33f,true,-1);
            s.Hit(AirPart.Envelope,s.Point(Vector3.up*8),s.Bow,-s.Bow,3.2f,true,-1);
            bool risk=s.dropping&&!s.Platform;
            player.airReview=new AirCommand{fix=true};
            yield return new WaitForSeconds(.57f);
            VerifyAir(risk&&s.repairing==AirPart.Envelope,"priority");
            yield return WaitAir(()=>!s.dropping&&!s.gone,4);
            VerifyAir(!s.gone&&s.Platform,"lift restored");
            yield return WaitAir(()=>s.turret>0||s.gone,9);
            VerifyAir(!s.gone&&s.hull>.28f&&s.turret>0,"motor repair");
            player.airReview=default(AirCommand);
            if(!s.gone){
                var position=basesByTeam[PlayerTeam].point+Vector3.up*47;
                s.PositionForTest(position,s.Level);
                s.Hit(AirPart.Hull,s.At,s.Bow,-s.Bow,6,true,-1);
                yield return new WaitForSeconds(1.52f);
                yield return Photo("Falling");
                yield return WaitAir(()=>s.gone,14);
                VerifyAir(s.gone&&airWrecks==1&&Flying(PlayerTeam)==null,"crash");
                yield return Photo("Wreck");
            }
        }
    }
}
