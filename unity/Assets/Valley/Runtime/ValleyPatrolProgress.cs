using UnityEngine;

namespace ValleyCamcorder {
    // Collected only for an opt-in natural match. Time is active simulation time,
    // summed across living infantry. Measure actual displacement, never requested speed.
    internal sealed class PatrolLedger {
        internal double foot,aim,low,held,service,lift,delayed,stalledAim,stalledLow,prone,route;
        internal int episodes,rises,shifts,returns,radio,opened,unpins,clearAfter,trapped;
        internal int stepDenied,bodyDenied,zoneDenied,apart,firstPin;
        internal int meshChecks,meshApart,touching,ahead,unsupported,slope,ledge;
        internal int lowContacts,lowBlocked,liftTests,liftPads,lowSteps,perched,dropSteps,fromCars,fromStones,stairPasses,trafficCalls,trafficApart,trafficClear;
        internal int allyCalls,allyClear;
        internal int hullStops,emptyHulls,flightRetry,flightStarts,flightTests,flightHolds;
        internal int pickupReleases;
        internal string firstStop;
        internal int ramps,rampClear,rejoined,longWait,approachReleases;
        internal float farEntry;
        internal int strideScans,cachedStrides,closeStrides;
        internal int noPad,steepPad,farPad,movingPad,unsafePad,loosePad,tightPad,shortPad;
        internal int sameTop,braked,highLift,noCeiling,badArc,badLaunch,edgeDenials,peelSteps;
        internal float highestClearance;
        internal Vector3 firstAt;
        internal string baseName,nearName;
        internal int invalid,recognition,cone,smoke,line,canopy,bore,cycles;
        internal int longShots,longHits,longKills,one,pairs,humanHits;
        internal int openWatch;
        internal double scopedTime,confirmedTime,confirmedLong;
        internal int braced,leading,highSight;
        internal int nearShots,midShots,farShots,nearHits,midHits,farHits;
        internal int called,cases,planted,thrown,vehicleHits,piercing,rocket;
        internal int scoutCalls,remoteSignals;
        internal float farthest;
        internal float worst,worstAt;
        internal int worstId=-1;
        internal Vector3 worstPosition,worstGoal;
        internal ValleyCharacterDemo.MatchState state;
        internal ValleyCharacterDemo.FireStop reason;
        internal string phase;
        internal void Report(int round,int side){
            double share=100*delayed/System.Math.Max(.001,foot);
            Debug.Log($"MATCH IDLE round={round} side={side} threshold=4.0 drift=0.65 footSec={foot:F1} aimSec={aim:F1} lowSec={low:F1} postSec={held:F1} serviceSec={service:F1} liftSec={lift:F1} idleSec={delayed:F1} idlePct={share:F3} stalledAimSec={stalledAim:F1} stalledLowSec={stalledLow:F1} proneSec={prone:F1} routeSec={route:F1} episodes={episodes} worst={worst:F2} at={worstAt:F1} id={worstId} state={state} phase={phase??"-"} stop={reason} pos={worstPosition:F2} goal={worstGoal:F2}");
            Debug.Log($"MATCH FOOTPATH round={round} side={side} recovery={unpins} noExit={trapped} movedAfter5s={clearAfter} stepDenied={stepDenied} bodyDenied={bodyDenied} zoneDenied={zoneDenied} apart={apart} lowContacts={lowContacts} lowBlocked={lowBlocked} sameTop={sameTop} braked={braked} highLift={highLift} clearY={highestClearance:F3} headBlocked={noCeiling} badLaunch={badLaunch} badArc={badArc} approachReleases={approachReleases} entryM={farEntry:F2} areaScans={strideScans} reused={cachedStrides} closeSteps={closeStrides} edgeStops={edgeDenials} rim={peelSteps} liftTests={liftTests} liftPads={liftPads} lowSteps={lowSteps} perched={perched} dropSteps={dropSteps} parked={fromCars} uneven={fromStones} stairPasses={stairPasses} traffic={trafficCalls} trafficApart={trafficApart} trafficClear={trafficClear} allyCalls={allyCalls} allyClear={allyClear} hullStops={hullStops} emptyHulls={emptyHulls} flightRetry={flightRetry} flightStarts={flightStarts} flightTests={flightTests} flightHolds={flightHolds} meshChecks={meshChecks} meshApart={meshApart} touching={touching} ahead={ahead} noSupport={unsupported} slope={slope} ledge={ledge} firstStop={firstStop??"-"} ramps={ramps} rampClear={rampClear} rejoined={rejoined} pickupReleases={pickupReleases} waits8s={longWait} firstPin={firstPin} at={firstAt:F2} bed={baseName??"-"} near={nearName??"-"}");
            Debug.Log($"MATCH FIRELANE round={round} side={side} rises={rises} shifts={shifts} resume={returns} shotAfter={opened} reportsSkipped={radio} checks={cycles} invalid={invalid} recognise={recognition} cone={cone} smoke={smoke} line={line} canopy={canopy} muzzle={bore}");
            Debug.Log($"MATCH MARKSMAN round={round} side={side} minRange=50 shots={longShots} hits={longHits} kills={longKills} oneHit={one} twoHits={pairs} vsPlayer={humanHits} furthest={farthest:F1} aim50_85={nearShots} aim85_115={midShots} aim115plus={farShots} hit50_85={nearHits} hit85_115={midHits} hit115plus={farHits} steady={braced} leading={leading} aboveCover={highSight} footSec={scopedTime:F1} verifiedSec={confirmedTime:F1} verified50Sec={confirmedLong:F1} openWatch={openWatch}");
            Debug.Log($"MATCH COUNTER round={round} side={side} called={called} case={cases} planted={planted} thrown={thrown} cannon={piercing} rocket={rocket} hullContacts={vehicleHits} scoutCalls={scoutCalls} remoteSignals={remoteSignals}");
        }
    }

    internal sealed partial class ValleyCharacterDemo {
        internal enum FireStop { None, Target, Identify, Cone, Smoke, Obstacle, Leaves, Muzzle, Shield, Aim }
        FireStop denied;
        float deniedAt=-10;
        PatrolLedger ledger;
        internal void NoteOpenWatch(){if(ledger!=null)ledger.openWatch++;}
        float keepHigh,sideUntil,advanceUntil,nextReport,nextShift,aimDelay;
        Vector3 sidePoint,focusPoint;
        int shiftAttempt,previousThrows;
        float motionAge,stillAge,lastMoveSample=-10,recoveredUntil;
        bool trackingFeet;

        // 2.04, 1.54 and .68 are local capsule heights. A prone actor is shorter
        // than the old fixed .704 m target. Follow the live motion and centre offset.
        Vector3 FootCentre {
            get {
                if(lowAim<=0||!lowCollider||!patrolCollider||patrolBike||Swimming)
                    return Position+Vector3.up*.704f;
                var centre=patrolCollider.center;
                centre.y=patrolCollider.height*Mathf.Lerp(.72f,attackEntry.dive?.53f:.65f,lowAim);
                return body.TransformPoint(centre);
            }
        }
        Vector3 SightOrigin(Vector3 at){
            if(airPassenger!=null&&airPassenger.Free)
                return at+Vector3.up*(.91f+.071f*airPassenger.brace);
            if(lowAim<=0||!lowCollider||!patrolCollider||patrolBike||Swimming)return at+Vector3.up*.91f;
            var centre=patrolCollider.center;
            centre.y=patrolCollider.height*Mathf.Lerp(.93f,attackEntry.dive?.79f:.87f,lowAim);
            return at+body.TransformVector(centre);
        }
        float VisibleRise(Vector3 target)=>ExposedRise(opponent,target);
        float ExposedRise(ValleyCharacterDemo candidate,Vector3 target){
            // For the two parallel gunwales the normal waist-to-chest
            // test may end inside the far rail. Sample the exposed cap of
            // the standing actor's real collider, never above the player.
            var seat=candidate?candidate.airPassenger:guide.flight;
            if(seat!=null&&seat.Free&&seat.Aboard&&!seat.Inside){
                Collider shape=candidate?(Collider)candidate.patrolCollider:guide.DeckCollider;
                if(shape&&shape.enabled){
                    float capY=Mathf.Min(seat.World.y+.974f,shape.bounds.max.y-.056f);
                    return Mathf.Clamp(capY-target.y,0,.46f);
                }
            }
            if(candidate&&!candidate.armor&&!candidate.patrolBike&&!candidate.Swimming&&candidate.patrolCollider){
                float cap=candidate.patrolCollider.height*candidate.ActorScale;
                return Mathf.Clamp(cap*.875f-(target.y-candidate.Position.y),0,.22f);
            }
            float floor=candidate?candidate.Position.y:visitor.position.y;
            return Mathf.Clamp((target.y-floor)*.58f,0,.46f);
        }
        bool DenyShot(FireStop reason){
            denied=reason;deniedAt=Time.time;
            if(reason!=FireStop.Muzzle)blockedTriggers++;
            if(ledger!=null)switch(reason){
                case FireStop.Target: ledger.invalid++;break;
                case FireStop.Identify: ledger.recognition++;break;
                case FireStop.Cone: ledger.cone++;break;
                case FireStop.Smoke: ledger.smoke++;break;
                case FireStop.Obstacle: ledger.line++;break;
                case FireStop.Leaves: ledger.canopy++;break;
                case FireStop.Muzzle: ledger.bore++;break;
            }
            return false;
        }
        bool BoreClear(Vector3 from,Vector3 to){
            if(!Physics.Linecast(from,to,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return true;
            if(!guide.Teams||arena||!guide.StrategicView.Managed)return false;
            if(hit.collider!=patrolCollider)return DenyShot(FireStop.Muzzle);
            // A bent wrist can put the stock ray through our capsule. A wall,
            // another body or a fixture behind it must still stop the weapon.
            int n=FullSight(from,to-from,Physics.DefaultRaycastLayers,out var hits);
            for(int i=0;i<n;i++)if(hits[i].collider!=patrolCollider)return DenyShot(FireStop.Muzzle);
            return true;
        }

        bool ReceiveReport(){
            if(!guide.Teams||!guide.StrategicView.Managed||arena||patrolBike||armor)return true;
            // A relay may redirect our search briefly. It cannot renew personal
            // contact, lock out route repair or postpone our own orders forever.
            if(Time.time<nextReport||Time.time-seenInPerson<1.2f){
                if(ledger!=null)ledger.radio++;
                return false;
            }
            nextReport=Time.time+7.5f+.33f*(rosterOrder%5);
            return true;
        }
        bool KeptHigh=>Time.time<keepHigh||CounterHigh;
        bool ReturningToOrder=>Time.time<advanceUntil&&raidGoal.HasValue;
        // Preserve a short history of real footsteps. Reversing only requests
        // velocity. The usual ground and body sweeps still gate every stride.
        readonly Vector3[] walked=new Vector3[9];
        static readonly float[] divertAngles={78,-78,112,-112,49,-49,147,-147,180,24,-24};
        int walkEnd,walkCount,retrace,veerIndex,detourAttempt;
        Vector3 blockedAt,blockedHeading,veerStart,veerDirection;
        float unpinUntil,nextUnpin,confirmEscape;
        bool Retracing=>unpinUntil>0;
        void ClearTrail(){
            if(doorsBack!=null)doorsBack.active=false;
            walkCount=walkEnd=retrace=veerIndex=detourAttempt=0;
            unpinUntil=nextUnpin=confirmEscape=0;
            trafficScan=clearStrideUntil=checkStrideAfter=0;
            waitingCar=null;lanePriority=false;
            topSurface=null;nextTopCheck=0;brakeForDrop=false;
        }
        // FloorMove can reserve a lodge staircase tens of metres before
        // arrival. Keep the route, but do not suspend ordinary ground recovery
        // while a walker is still approaching the first tread from outside.
        float EntryDistance(Vector3 at){
            var field=guide?guide.field:null;
            if(field==null||firstStep<0||firstStep>=field.Flights*18||
               stepDirection==0||landingIndex<landingCount||groundGrade.OnTread||
               firstStep%18!=(stepDirection>0?0:17))return -1;
            return DistanceXZ(at,field.Tread(firstStep));
        }
        bool OnFlightOrLanding(Vector3 at)=>firstStep>=0&&EntryDistance(at)<=2.4f;
        void TrackGround(Vector3 at,bool busy,bool mayYield){
            // A reserved first tread is not proof of actual stair contact.
            // Try an alternative only after ground movement has stalled.
            if(TracingDoors){
                if(!busy&&Time.time<unpinUntil&&WantsDoorExit(at))return;
                EndRetrace();
            }
            if(!busy&&!Retracing&&stillAge>=1.15f&&PlanDoorExit(at))return;
            if(LocalFloorStep||OnFlightOrLanding(at)||hurdleTime>0||!raidGoal.HasValue||
               !guide.StrategicView.MatchLive||Time.time<clearOfCharge){
                if(walkCount>0||Retracing)ClearTrail();
                return;
            }
            float now=Time.time;
            if(!busy&&stillAge>1.2f&&!RoomAssault&&RecoverStorey(at,raidGoal.Value)){
                ClearTrail();return;
            }
            if(confirmEscape>0&&now>=confirmEscape){
                if(ledger!=null&&(at-blockedAt).sqrMagnitude>=2.5f*2.5f)ledger.clearAfter++;
                confirmEscape=0;
            }
            if(Retracing){
                if(now<unpinUntil&&(!busy||(lanePriority&&mayYield)))return;
                EndRetrace();
            }
            if(walkCount>0){
                var delta=walked[(walkEnd+walked.Length-1)%walked.Length]-at;
                if(delta.sqrMagnitude>1.45f*1.45f||Mathf.Abs(delta.y)>.48f)walkCount=0;
                else if(delta.sqrMagnitude>=.39f*.39f)RememberStep(at);
            }
            if(walkCount==0)RememberStep(at);
            if(mayYield&&(busy||lowAim>.1f)&&patrolVelocity.sqrMagnitude<.09f&&
               guide.StrategicView.HasMotorTraffic&&ClearOccupiedLane(at,now,true,Vector3.zero))return;
            if(busy||now<nextUnpin||lowAim>.1f||attackEntry.Active||
               Time.time<sideUntil||Time.time<workingLatchUntil){
                topSurface=null;return;
            }
            if(stillAge<.58f&&now<nextTopCheck)return;
            var goal=RoomAssault?roomMarker:TakingLane?counterGoal:raidGoal.Value;
            var axis=Vector3.ProjectOnPlane(goal-at,Vector3.up);
            if(axis.sqrMagnitude<1f){topSurface=null;return;}
            if(now>=nextTopCheck&&StillOnTop(at,axis,now)){
                BeginRetrace(at,axis,now,false,true);
                if(ledger!=null)ledger.sameTop++;
                return;
            }
            if(stillAge<.58f)return;
            if(ClearOccupiedLane(at,now,false,axis))return;
            if(stillAge>=2.6f+.07f*(rosterOrder%5))BeginRetrace(at,axis,now,LowContact(at));
        }
        void BeginRetrace(Vector3 at,Vector3 axis,float now,bool lift,bool brake=false){
            if((at-blockedAt).sqrMagnitude>9)detourAttempt=0;
            if(ledger!=null){stoppedBy=null;footStop=FootStop.None;stopRange=-1;}
            blockedAt=at;blockedHeading=axis.normalized;
            retrace=Mathf.Min(walkCount,6);veerIndex=0;veerDirection=Vector3.zero;
            brakeForDrop=brake;
            perchKind=lift||brake?PerchKind.None:LowPerch(at);
            if(steppingOff&&ledger!=null)ledger.perched++;
            liftProbe=lift||steppingOff?0:-1;
            unpinUntil=now+2.55f;detourAttempt++;
            path.Clear();remainingNodes=0;lastPlan=-1;retry=stationary=retreatTime=0;
            escapeUntil=coverUntil=0;idleMarch=0;
            if(ledger!=null){
                ledger.unpins++;
                if(firstStep>=0){
                    float gap=EntryDistance(at);
                    if(gap>2.4f){
                        ledger.approachReleases++;
                        ledger.farEntry=Mathf.Max(ledger.farEntry,gap);
                    }
                }
                confirmEscape=now+5;
            }
        }
        void RememberStep(Vector3 at){
            walked[walkEnd]=at;walkEnd=(walkEnd+1)%walked.Length;
            walkCount=Mathf.Min(walkCount+1,walked.Length);
        }
        void EndRetrace(){
            if(doorsBack!=null)doorsBack.active=false;
            unpinUntil=0;walkCount=0;nextUnpin=Time.time+2.8f;
            topSurface=null;brakeForDrop=false;
            waitingCar=null;lanePriority=false;
            stationary=retreatTime=retry=0;footScan=0;lastPlan=-1;
            path.Clear();remainingNodes=0;
        }
        float trafficScan;
        ValleyHouseArmor waitingCar;
        static bool Halted(ValleyHouseArmor car)=>car&&car.Hull>0&&!car.Leaving&&
            (car.Ready||!car.Human&&!car.npc)&&Mathf.Abs(car.Speed)<.22f;
        // A firing stance or a guard order counts as productive work. It
        // must not reset a confirmed traffic contact with a friendly driver.
        bool lanePriority;
        bool ClearOccupiedLane(Vector3 at,float now,bool contactOnly,Vector3 axis){
            if(now<trafficScan||now<nextUnpin)return false;
            trafficScan=now+(contactOnly?.55f:.37f);
            if(!ShouldYield(at,contactOnly,out var car,out var away,out bool close))return false;
            if(close){
                keepHigh=Mathf.Max(keepHigh,now+1.65f);
                if(lowAim>.1f||lowCollider)return false;
            }
            BeginRetrace(at,close?away:axis,now,false);
            waitingCar=car;lanePriority=close;retrace=0;liftProbe=-1;
            if(close)unpinUntil=now+1.4f;
            veerDirection=away;veerStart=at;
            if(ledger!=null){ledger.trafficCalls++;if(close)ledger.allyCalls++;}
            return true;
        }
        bool ShouldYield(Vector3 at,bool contactOnly,out ValleyHouseArmor stopped,out Vector3 outwards,out bool close){
            stopped=null;outwards=default;close=false;
            if(!patrolCollider)return false;
            float scale=ActorScale;
            var mid=at+Vector3.up*(.74f*scale);
            float touch=patrolCollider.radius*scale+.035f;
            int n=Physics.OverlapCapsuleNonAlloc(at+Vector3.up*(.60f*scale),at+Vector3.up*(1.58f*scale),
                .25f*scale+.17f,walkBox,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==walkBox.Length)return false;
            for(int i=0;i<n;i++){
                if(walkBox[i] is not BoxCollider box)continue;
                var car=box.GetComponentInParent<ValleyHouseArmor>();
                if(!Halted(car))continue;
                var t=car.transform;
                var p=t.InverseTransformPoint(mid);
                float x=Mathf.Abs(p.x),z=Mathf.Abs(p.z);
                if(p.y<-.1f||p.y>2.5f||x>1.60f||z>2.50f)continue;
                close=car.FriendlyDriver(this)&&(box.ClosestPoint(mid)-mid).sqrMagnitude<touch*touch;
                if(contactOnly&&!close)continue;
                // Step away from the nearer end and across the traffic lane.
                // A bumper contact must first increase longitudinal clearance.
                var exit=t.right*(Mathf.Abs(p.x)<.025f?((rosterOrder&1)==0?1:-1):Mathf.Sign(p.x));
                if(z-1.83f>x-.936f)exit+=t.forward*Mathf.Sign(p.z);
                outwards=Vector3.ProjectOnPlane(exit,Vector3.up).normalized;
                stopped=car;
                return true;
            }
            return false;
        }
        bool SeparatingCar(BoxCollider box,ValleyHouseArmor car,Vector3 from,Vector3 dir){
            if(!Halted(car)||lowCollider||!patrolCollider||Mathf.Abs(dir.y)>.01f||
               (Position-from).sqrMagnitude>.0004f||dir.sqrMagnitude<.99f)return false;
            // On a sloped road the nearest exterior plane is not vertical.
            // Check the actual capsule, not the zero-distance sweep normal.
            // Accept only a shallow, monotonically separating translation.
            var t=box.transform;
            if(Physics.ComputePenetration(patrolCollider,from,body.rotation,box,t.position,t.rotation,
               out var away,out float depth)){
                if(depth>ActorScale*patrolCollider.radius+.022f||Mathf.Abs(away.y)>.53f||
                   Vector3.Dot(away,dir)<.40f)return false;
            }else{
                // A route probe is a little wider than the actual body. When
                // only the probe touches, both cap centres must already be on
                // the same outer side of a face and moving farther away.
                var a=t.InverseTransformPoint(from+Vector3.up*(ActorScale*.25f))-box.center;
                var b=t.InverseTransformPoint(from+Vector3.up*(ActorScale*1.79f))-box.center;
                var d=t.InverseTransformDirection(dir);
                var half=box.size*.5f;
                if(!(Mathf.Min(a.x,b.x)>=half.x&&d.x>.40f||
                     Mathf.Max(a.x,b.x)<=-half.x&&d.x<-.40f||
                     Mathf.Min(a.z,b.z)>=half.z&&d.z>.40f||
                     Mathf.Max(a.z,b.z)<=-half.z&&d.z<-.40f))return false;
            }
            if(ledger!=null)ledger.trafficApart++;
            return true;
        }
        // A sweep that starts in contact reports a zero-distance hit facing
        // backwards even when moving out. For an upright stationary box
        // the horizontal separating plane proves the entire path departs.
        bool LeavingBox(Collider obstacle,Vector3 from,Vector3 dir){
            if(!Retracing||obstacle is not BoxCollider box||box.attachedRigidbody)return false;
            var car=box.GetComponentInParent<ValleyHouseArmor>();
            if(car)return SeparatingCar(box,car,from,dir);
            if(box.transform.up.x!=0||box.transform.up.z!=0)return false;
            var sample=from;sample.y=box.bounds.center.y;
            var away=sample-box.ClosestPoint(sample);away.y=0;
            if(away.sqrMagnitude<.000025f||Vector3.Dot(dir,away.normalized)<.28f)return false;
            if(ledger!=null)ledger.apart++;
            return true;
        }
        // A rock cell can contain several disconnected non-convex stones.
        // A starting overlap gives us neither a contact point nor a useful
        // normal. Measure the free radius at the real feet, then sweep that
        // radius continuously, expanding it on every short outward segment.
        // We must also test the same mesh again on every segment: another
        // face in that one collider could be blocking the way out.
        static readonly RaycastHit[] separationHits=new RaycastHit[16];
        bool LeavingMesh(Collider obstacle,Vector3 at,Vector3 lower,Vector3 upper,
                         float radius,Vector3 dir,float length){
            if(!Retracing||obstacle is not MeshCollider mesh||mesh.attachedRigidbody||
               length<=0||length>.24f||Mathf.Abs(dir.y)>.01f||dir.sqrMagnitude<.99f||
               (at-Position).sqrMagnitude>.0004f||!patrolCollider||lowCollider||Swimming)return false;
            if(ledger!=null)ledger.meshChecks++;
            var tr=mesh.transform;
            if(Physics.ComputePenetration(patrolCollider,at,body.rotation,mesh,tr.position,tr.rotation,
               out var push,out float depth)&&(depth>=patrolCollider.radius*ActorScale||
               push.y<.62f&&Vector3.Dot(push,dir)<.08f))return false;
            int mask=1<<mesh.gameObject.layer;
            bool ball=upper==lower;
            bool Free(Vector3 offset,float width){
                int hits=ball?
                    Physics.OverlapSphereNonAlloc(lower+offset,width,walkBox,mask,QueryTriggerInteraction.Ignore):
                    Physics.OverlapCapsuleNonAlloc(lower+offset,upper+offset,width,walkBox,mask,QueryTriggerInteraction.Ignore);
                if(hits==walkBox.Length)return false;
                for(int i=0;i<hits;i++)if(walkBox[i]==mesh)return false;
                return true;
            }
            // Never cross a surface or start with the axis inside the wall.
            float safe=radius*.36f,limit=radius;
            if(!Free(Vector3.zero,safe))return false;
            for(int i=0;i<7;i++){
                float probe=(safe+limit)*.5f;
                if(Free(Vector3.zero,probe))safe=probe;
                else limit=probe;
            }
            int slices=Mathf.CeilToInt(length/.04f);
            float stride=length/slices;
            for(int j=0;j<slices;j++){
                var start=dir*(j*stride);
                int count=ball?
                    Physics.SphereCastNonAlloc(lower+start,safe,dir,separationHits,stride,mask,QueryTriggerInteraction.Ignore):
                    Physics.CapsuleCastNonAlloc(lower+start,upper+start,safe,dir,separationHits,stride,mask,QueryTriggerInteraction.Ignore);
                if(count==separationHits.Length)return false;
                for(int i=0;i<count;i++)if(separationHits[i].collider==mesh)return false;
                safe=Mathf.Min(radius,limit+(j+1)*stride*.16f);
                if(!Free(dir*((j+1)*stride),safe))return false;
            }
            if(ledger!=null)ledger.meshApart++;
            return true;
        }
        enum FootStop { None, Full, Sweep, Surface, Support, Slope, Bank, Height, Body, Zone }
        bool recoveryProbe;
        Collider stoppedBy;
        FootStop footStop;
        float stopRange;
        bool DenyFoot(FootStop kind,Collider obstacle=null,float range=-1){
            if(!recoveryProbe)return false;
            stoppedBy=obstacle;footStop=kind;stopRange=range;
            if(kind is FootStop.Sweep or FootStop.Body){
                if(range<=0)ledger.touching++;else ledger.ahead++;
            }else if(kind==FootStop.Height)ledger.ledge++;
            else if(kind==FootStop.Slope)ledger.slope++;
            else if(kind==FootStop.Support)ledger.unsupported++;
            return false;
        }
        string StopSample()=>footStop+"@"+(stoppedBy?stoppedBy.name.Replace(' ','_'):"-")+
                             "/"+stopRange.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);
        // Diagnostic samples are taken only on crossing eight seconds,
        // never from the per-frame movement loop in a normal game.
        internal static string SupportShape(RaycastHit hit){
            var c=hit.collider;
            if(!c)return "-";
            var fixture=c.GetComponentInParent<ValleyFixture>();
            var car=c.GetComponentInParent<ValleyHouseArmor>();
            string kind=car?"vehicle":fixture?fixture.kind:"-";
            return $"{c.GetType().Name}/{kind}/{c.bounds.size:F2}/{hit.normal.y:F2}";
        }
        void RecordLongWait(Vector3 at){
            if(ledger==null||++ledger.longWait>12)return;
            var goal=raidGoal??lastSeen;
            var pin=FloorActive?floorTrip.Leg.pin:goal;
            ValleyTower.TryLocate(at,out int house,out int floor,out string room);
            string bed=GroundBelow(at+Vector3.up*.55f,1.12f,out var support)?support.collider.name:"-";
            FieldFrameReport.Trace($"MATCH WAIT8 id={MatchSlot+1} t={guide.StrategicView.MatchTime:F1} phase={ApproachPhase} state={State} pos={at:F2} start={home:F2} order={goal:F2} pin={pin:F2} address={house}/{floor}/{room} bed={bed} shape={SupportShape(support)} steps={failedFoot} intent={(intent?1:0)} shield={(shield?1:0)} paths={path.Count} plans={Plans} tread={firstStep} entryM={EntryDistance(at):F2} hops={hops} launch={lastFlightClock:F2} edge={StopSample()} redirects={detourAttempt}");
        }
        void RecordNoExit(Vector3 at){
            if(ledger==null||++ledger.trapped!=1)return;
            ledger.firstPin=MatchSlot+1;ledger.firstAt=at;ledger.firstStop=StopSample();
            if(GroundBelow(at+Vector3.up*.55f,1.12f,out var support))
                ledger.baseName=support.collider.name;
            int n=Physics.OverlapCapsuleNonAlloc(at+Vector3.up*.27f,at+Vector3.up*.90f,.19f,
                walkBox,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var other=walkBox[i];
                if(!other||other==patrolCollider||other.GetComponentInParent<ValleyCharacterDemo>())continue;
                ledger.nearName=other.name+"@"+other.transform.parent?.name;break;
            }
        }
        bool RecoveryStride(Vector3 at,Vector3 dir,float reach){
            recoveryProbe=ledger!=null;
            bool step=ClearStep(at,dir,reach,out var y);
            bool open=step&&Passage(at,dir,reach+.035f);
            recoveryProbe=false;
            if(!open){
                if(ledger!=null){if(step)ledger.bodyDenied++;else ledger.stepDenied++;}
                return false;
            }
            var point=at+dir*reach;point.y=y;
            var map=guide.world.Map;
            bool valid=map.Walkable(point)&&!map.UnsafeBank(point)&&
                !guide.StrategicView.Restricted(point,Opposition);
            if(!valid&&ledger!=null){ledger.zoneDenied++;stoppedBy=null;footStop=FootStop.Zone;stopRange=-1;}
            return valid;
        }
        // A down-step beside a sloping rock can leave the shin already
        // touching a lip. A forward cast then rejects even a step away.
        // Only start a vertical take-off from a low, fixed surface.
        float liftFraction;
        int liftProbe=-1;
        static readonly float[] liftAngles={0,45,-45,90,-90,135,-135,180,22.5f,-22.5f,67.5f,-67.5f,112.5f,-112.5f,157.5f,-157.5f};
        static bool LowSolid(Collider c)=>c is MeshCollider&&!c.attachedRigidbody&&
            !c.GetComponentInParent<ValleyHouseArmor>()&&!c.GetComponentInParent<ValleyBicycle>();
        bool HurdleRoom(Vector3 feet,float scale,bool needLow=false){
            int n=Physics.OverlapCapsuleNonAlloc(feet+Vector3.up*(scale*.38f),feet+Vector3.up*(scale*1.79f),
                scale*.285f,walkBox,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==walkBox.Length)return false;
            bool seen=false;
            for(int i=0;i<n;i++){
                var c=walkBox[i];
                if(c==patrolCollider)continue;
                if(!needLow||!LowSolid(c))return false;
                seen=true;
            }
            return !needLow||seen;
        }
        bool LowContact(Vector3 at){
            float scale=ActorScale;
            if(lowCollider||hurdleSettle>0||patrolVelocity.sqrMagnitude>.04f||
               !HurdleRoom(at,scale,true))return false;
            if(ledger!=null)ledger.lowContacts++;
            if(FindReleaseHeight(at,scale))return true;
            if(ledger!=null)ledger.lowBlocked++;
            return false;
        }
        enum PerchKind { None, LowProp, BrokenGround, Parked }
        PerchKind perchKind;
        bool steppingOff=>perchKind!=PerchKind.None;
        // A reachable prop top may have no legal walking step down. Use
        // geometry, not scene names. Ignore moving vehicles and loose pieces.
        Collider topSurface;
        Vector3 topOrigin;
        float enteredTop,nextTopCheck;
        bool brakeForDrop;
        // A one-metre prop lets a walker move far enough to reset the usual
        // idle timer on every turn. Look at the actual support independently.
        bool StillOnTop(Vector3 at,Vector3 axis,float now)=>WatchSolidTop(at,axis,now);
        static PerchKind CompactTop(Collider c){
            var size=c.bounds.size;
            if(size.x>7f||size.z>7f)return PerchKind.None;
            if(c.GetComponentInParent<ValleyHouseArmor>()||
               c.GetComponentInParent<ValleyBicycle>())return PerchKind.None;
            var fixture=c.GetComponentInParent<ValleyFixture>();
            if(fixture&&fixture.kind is "carBody" or "carLid" or "carDoor" or "carCabin" or "carTrim")return PerchKind.Parked;
            // A roof can be much thinner than the drop to the pavement.
            if(c.TryGetComponent<ValleyLotPiece>(out var panel)&&panel.parent&&panel.slot==0)
                return PerchKind.Parked;
            return size.y>.33f&&size.y<.86f&&size.x<3.1f&&size.z<3.1f?
                PerchKind.LowProp:PerchKind.None;
        }
        PerchKind LowPerch(Vector3 at){
            if(lowCollider||hurdleSettle>0||patrolVelocity.sqrMagnitude>.04f||
               !GroundBelow(at+Vector3.up*.13f,.23f,out var bed)||bed.normal.y<.62f||
               Mathf.Abs(bed.point.y-at.y)>.06f||bed.collider.attachedRigidbody||
               bed.collider.GetComponentInParent<ValleyHouseArmor>()||
               bed.collider.GetComponentInParent<ValleyBicycle>()||!HurdleRoom(at,ActorScale))
                return PerchKind.None;
            var shape=CompactTop(bed.collider);
            if(shape!=PerchKind.None)return shape;
            var fixture=bed.collider.GetComponentInParent<ValleyFixture>();
            // Several small stones can share one large collider. Only
            // consider a shallow hop when a previous walk failed, and when
            // a real near-edge probe finds a step or an unwalkable slope.
            if(detourAttempt<1||fixture||bed.collider is not MeshCollider)return PerchKind.None;
            for(int i=0;i<6;i++){
                var test=at+Quaternion.AngleAxis(i*60,Vector3.up)*blockedHeading*.43f;
                if(GroundBelow(test+Vector3.up*.48f,1.03f,out var edge)&&edge.collider==bed.collider&&
                   (edge.normal.y<.62f||Mathf.Abs(edge.point.y-at.y)>.34f))return PerchKind.BrokenGround;
            }
            return PerchKind.None;
        }
        bool ReachableDrop(float drop)=>perchKind switch{
            PerchKind.Parked=>drop>=.25f&&drop<=1.45f,
            PerchKind.BrokenGround=>drop>=-.20f&&drop<=.58f,
            PerchKind.LowProp=>drop>=.35f&&drop<=.58f,
            _=>drop>=-.40f&&drop<=.58f
        };
        bool StableApron(Vector3 at,Vector3 ahead){
            var side=Vector3.Cross(Vector3.up,ahead);
            for(int i=-1;i<=1;i++){
                var location=at+ahead*.20f+side*(i*.15f);
                if(!GroundBelow(location+Vector3.up*.25f,.5f,out var pad)||pad.normal.y<.74f||
                   Mathf.Abs(pad.point.y-at.y)>.14f||pad.collider.attachedRigidbody||
                   guide.world.Map.UnsafeBank(pad.point)||guide.world.Map.RiverAbove(pad.point+Vector3.up*.055f))
                    return false;
            }
            return true;
        }
        bool LiftPathClear(float scale){
            var previous=HurdlePoint(liftFraction);
            bool clear=HurdleRoom(previous,scale);
            if(!clear&&(!sideRelease||steppingOff||!ClearTorso(previous,scale)))return false;
            var first=previous;
            bool separating=!clear;
            float rise=first.y-hurdleFrom.y;
            if(separating){
                float change=hurdleTo.y-hurdleFrom.y;
                rise=hurdlePeak+change*.5f+change*change/(16*hurdlePeak);
            }
            float interval=(1-liftFraction)/16;
            for(int i=1;i<=16;i++){
                var next=HurdlePoint(Mathf.Lerp(liftFraction,1,i/16f));
                var delta=next-previous;
                bool open=HurdleRoom(next,scale);
                if(!clear){
                    // The chord underestimates the crest by at most p*dt².
                    if(!RisingAway(first,previous,next,scale,hurdlePeak*interval*interval))return false;
                    clear=open;
                }else{
                    if(!open)return false;
                    int n=Physics.CapsuleCastNonAlloc(previous+Vector3.up*(scale*.38f),previous+Vector3.up*(scale*1.79f),
                        scale*.285f,delta.normalized,sweep,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    if(n==sweep.Length)return false;
                    for(int j=0;j<n;j++)if(sweep[j].collider!=patrolCollider)return false;
                }
                previous=next;
            }
            return clear&&(!separating&&rise<=1.41f*scale||LeadingCap(hurdleFrom,scale,rise));
        }
        bool TryLowStep(Vector3 at){
            // One heading per decision. Do not stall a crowded frame on a
            // weighty mesh, or start from a different pose than the one tested.
            if(liftProbe<0)return false;
            if((at-blockedAt).sqrMagnitude>.000004f||lowCollider||attackEntry.Active){
                liftProbe=-1;return false;
            }
            int n=liftProbe++;
            if(liftProbe==liftAngles.Length*3)liftProbe=-1;
            // On a newly proved rock seam, try all three existing arcs
            // along the separating normal before rotating away from it.
            if(!steppingOff&&sideRelease&&prioritizeRelease)
                n=(n%3)*liftAngles.Length+n/3;
            float angle=liftAngles[n%liftAngles.Length];
            float length=n<liftAngles.Length?1.15f:n<2*liftAngles.Length?1.54f:.81f;
            var bearing=!steppingOff&&sideRelease&&releaseBearing.sqrMagnitude>.9f?
                releaseBearing:blockedHeading;
            var dir=Quaternion.AngleAxis(angle,Vector3.up)*bearing;
            if(perchKind==PerchKind.Parked)length=n<liftAngles.Length?1.23f:n<2*liftAngles.Length?1.78f:2.23f;
            else if(!steppingOff&&sideRelease)length=n<liftAngles.Length?1.15f:n<2*liftAngles.Length?.84f:1.27f;
            var tip=at+dir*length;
            var map=guide.world.Map;
            if(ledger!=null)ledger.liftTests++;
            if(!GroundBelow(tip+Vector3.up*1.12f,perchKind==PerchKind.Parked?2.69f:1.92f,out var h)){
                if(footTrial!=null)footTrial.noPad++;
                return true;
            }
            if(h.normal.y<.72f){if(footTrial!=null)footTrial.steepPad++;return true;}
            if(!ReachableDrop(at.y-h.point.y)){if(footTrial!=null)footTrial.farPad++;return true;}
            if(h.collider.attachedRigidbody||RoadHurdle(h.collider,true)||
               steppingOff&&CompactTop(h.collider)==PerchKind.Parked){
                if(footTrial!=null)footTrial.movingPad++;
                return true;
            }
            if(!map.Walkable(h.point)||map.UnsafeBank(h.point)||map.InRange(h.point)||
               map.RiverAbove(h.point+Vector3.up*.055f)||guide.StrategicView.Restricted(h.point,Opposition)){
                if(footTrial!=null)footTrial.unsafePad++;
                return true;
            }
            if(!ValleyPlayer.StableFooting(h.point)){if(footTrial!=null)footTrial.loosePad++;return true;}
            float scale=ActorScale;
            if(!HurdleRoom(h.point,scale)){if(footTrial!=null)footTrial.tightPad++;return true;}
            if((steppingOff||at.y-h.point.y>.4f)&&!StableApron(h.point,dir)){
                if(footTrial!=null)footTrial.shortPad++;
                return true;
            }
            if(ledger!=null)ledger.liftPads++;
            hurdleFrom=at;hurdleTo=h.point;
            if(steppingOff){
                liftFraction=0;hurdleApproach=0;
                hurdlePeak=Mathf.Min(1.54f*scale,.28f+.41f*Mathf.Max(0,at.y-h.point.y));
            }else if(!PlanRelease(scale,h.point.y-at.y,n/liftAngles.Length)){
                if(ledger!=null)ledger.badLaunch++;
                liftFraction=0;return true;
            }
            hurdleSpan=Mathf.Sqrt(8*hurdlePeak/9.81f);
            if(hurdlePeak>1.56f*scale||1.5f*length>(1-liftFraction)*hurdleSpan*5.1f){
                if(ledger!=null)ledger.badLaunch++;
                liftFraction=0;return true;
            }
            if(!LiftPathClear(scale)){
                if(ledger!=null)ledger.badArc++;
                liftFraction=0;return true;
            }
            if(!BookFlight()){liftFraction=0;return true;}
            if(ledger!=null){
                if(steppingOff)ledger.dropSteps++;else ledger.lowSteps++;
                if(!steppingOff&&sideRelease)ledger.peelSteps++;
                if(perchKind==PerchKind.Parked)ledger.fromCars++;
                if(perchKind==PerchKind.BrokenGround)ledger.fromStones++;
            }
            EndRetrace();liftProbe=-1;
            hurdleTime=.001f;hurdleSettle=plantTime=0;hops++;
            return true;
        }
        // Initial deployment and the first step after a dismount may start
        // against rough stone. Check the torso once, before any sideways drift.
        bool checkEntryContact=true;
        void InspectEntry(Vector3 at,bool visible){
            checkEntryContact=false;
            if(visible||!guide||!guide.Teams||arena||!guide.StrategicView.Managed||!raidGoal.HasValue||
               GuardSlot>=0||LocalFloorStep||OnFlightOrLanding(at)||Swimming||InTransit||armor||patrolBike||
               shield||tow||usingFixture||RoomAssault&&firstStep<0||attackEntry.Active||lowAim>.1f||
               patrolVelocity.sqrMagnitude>.04f||Time.time<nextUnpin)return;
            var axis=Vector3.ProjectOnPlane(raidGoal.Value-at,Vector3.up);
            if(axis.sqrMagnitude>=1&&CoreMeshContact(at)&&LowContact(at))
                BeginRetrace(at,axis,Time.time,true);
        }
        // Start with the nearest exit. A door or pillar can block that
        // line, so try either diagonal before giving up. Retain the same
        // capsule, terrain and forbidden-zone tests on every small stride.
        static readonly float[] clearHullAngles={0,30,-30,52,-52,65,-65};
        bool ClearHullStep(Vector3 at,out Vector3 velocity){
            velocity=Vector3.zero;
            if(!Halted(waitingCar)||!waitingCar.FriendlyDriver(this))return false;
            var p=waitingCar.transform.InverseTransformPoint(at+Vector3.up*(.74f*ActorScale));
            if(Mathf.Abs(p.x)>1.61f||(Mathf.Abs(p.z)>2.55f&&(at-veerStart).sqrMagnitude>1.15f)){
                if(ledger!=null){ledger.trafficClear++;ledger.allyClear++;}
                return false;
            }
            if(!RecoveryStride(at,veerDirection,.14f)){
                float sign=(rosterOrder&1)==0?1:-1;
                bool found=false;
                for(int i=0;i<clearHullAngles.Length&&!found;i++){
                    var dir=Quaternion.AngleAxis(clearHullAngles[i]*sign,Vector3.up)*blockedHeading;
                    if(!RecoveryStride(at,dir,.065f))continue;
                    veerDirection=dir;found=true;
                }
                if(!found)return false;
            }
            velocity=veerDirection*1.76f;
            return true;
        }

        bool RetraceStep(Vector3 at,float dt,bool visible,out Vector3 velocity){
            velocity=Vector3.zero;
            if(TracingDoors){
                if(FollowDoors(at,dt,visible,out velocity))return true;
                EndRetrace();return false;
            }
            if(checkEntryContact&&!Retracing&&raidGoal.HasValue)InspectEntry(at,visible);
            if(!Retracing)return false;
            if(Time.time>=unpinUntil||(visible&&!lanePriority)||InTransit||Swimming||patrolBike||usingFixture||
               OnFlightOrLanding(at)||LocalFloorStep||remaining<=0){
                EndRetrace();return false;
            }
            if(brakeForDrop){
                // Leave the usual acceleration, collision and floor checks in
                // charge of stopping. Sample the arc from the stopped position.
                if(patrolVelocity.sqrMagnitude>.025f*.025f){
                    State=MatchState.Chase;cooldown-=dt*guide.opponentTempo;
                    return true;
                }
                brakeForDrop=false;
                if(footTrial!=null)trialBrakes++;
                if(!topSurface||!GroundBelow(at+Vector3.up*.13f,.23f,out var surface)||
                   !SameTop(topSurface,surface.collider)||(perchKind=LowPerch(at))==PerchKind.None){
                    if(footTrial!=null)trialLost++;
                    EndRetrace();return false;
                }
                blockedAt=at;retrace=0;liftProbe=0;
                if(ledger!=null){ledger.perched++;ledger.braked++;}
            }
            if(TryLowStep(at)){
                State=MatchState.Chase;cooldown-=dt*guide.opponentTempo;
                return true;
            }
            while(retrace>0){
                var prev=walked[(walkEnd+walked.Length-1)%walked.Length];
                var step=Vector3.ProjectOnPlane(prev-at,Vector3.up);
                if(step.sqrMagnitude<.22f*.22f){
                    walkEnd=(walkEnd+walked.Length-1)%walked.Length;retrace--;continue;
                }
                if(step.sqrMagnitude>1.15f*1.15f||Mathf.Abs(prev.y-at.y)>.46f||
                   !RecoveryStride(at,step.normalized,.14f)){
                    retrace=0;break;
                }
                velocity=step.normalized*Mathf.Min(1.82f,step.magnitude*4.8f);
                break;
            }
            if(lanePriority){
                if(!ClearHullStep(at,out velocity)){EndRetrace();return false;}
            }
            else if(retrace==0){
                if(veerDirection.sqrMagnitude>.5f&&(at-veerStart).sqrMagnitude>1.5f*1.5f){
                    if(waitingCar&&ledger!=null){
                        var p=waitingCar.transform.InverseTransformPoint(at);
                        if(Mathf.Abs(p.x)>1.32f||Mathf.Abs(p.z)>2.24f)ledger.trafficClear++;
                    }
                    EndRetrace();return false;
                }
                // Alternate close and full probes in a pocket. A clear short
                // step can expose a turn hidden by the previous long probe.
                bool shortStep=(detourAttempt&1)==0;
                if(veerDirection.sqrMagnitude<.5f||!RecoveryStride(at,veerDirection,shortStep?.085f:.17f)){
                    veerDirection=Vector3.zero;
                    int sign=((rosterOrder+detourAttempt)&1)==0?1:-1;
                    // Spread a difficult search over decisions, including on a
                    // crowded spawn lane. Never open a passage by moving a body.
                    for(int j=0;j<3&&veerIndex<divertAngles.Length;j++){
                        float offset=((detourAttempt-1)%3)*11f;
                        var dir=Quaternion.AngleAxis(sign*(divertAngles[veerIndex++]+offset),Vector3.up)*blockedHeading;
                        if(!RecoveryStride(at,dir,shortStep?.07f:.14f))continue;
                        if(detourAttempt==1&&veerIndex<7&&!Landing(at,at+dir*.44f,out _))continue;
                        veerDirection=dir;veerStart=at;break;
                    }
                    if(veerDirection.sqrMagnitude<.5f&&veerIndex==divertAngles.Length){
                        RecordNoExit(at);
                        EndRetrace();return false;
                    }
                }
                velocity=veerDirection*1.83f;
            }
            velocity*=paceScale*(1-.7f*flinch);
            State=MatchState.Chase;cooldown-=dt*guide.opponentTempo;
            return true;
        }

        void ResetFootProgress(){
            doorRetry=0;
            watchedPickup=null;pickupWait=0;
            ResetVehicleOrder();trackingFeet=false;checkEntryContact=true;sideUntil=advanceUntil=keepHigh=nextReport=nextShift=recoveredUntil=0;
            ClearTrail();aimDelay=motionAge=stillAge=0;shiftAttempt=0;deniedAt=-10;denied=FireStop.None;
            stoppedBy=null;footStop=FootStop.None;stopRange=-1;recoveryProbe=false;
        }
        void WatchFoot(float dt){
            var map=guide.StrategicView;
            ledger=footTrial??map.EconomyReview?.Infantry(this);
            if(!armed||armor||patrolBike||Swimming||InTransit||InExchange||arena||Fallen||Health<=0||
               !isActiveAndEnabled||dt<=0||guide.TalkingToRival||map.Rules.mode==BattleKind.Tag){
                if(trackingFeet)ResetFootProgress();
                return;
            }
            float now=Time.time;
            bool reset=!trackingFeet||now-lastMoveSample>1f;
            bool shot=!reset&&Throws!=previousThrows;
            var at=Position;
            bool moved=reset||(at-focusPoint).sqrMagnitude>.65f*.65f;
            if(moved||shot){
                focusPoint=at;motionAge=stillAge=0;
                if(shot&&now<recoveredUntil&&ledger!=null)ledger.opened++;
                if(shot){aimDelay=0;recoveredUntil=0;shiftAttempt=0;denied=FireStop.None;}
            }
            previousThrows=Throws;lastMoveSample=now;trackingFeet=true;
            bool aim=State==MatchState.Attack;
            bool lift=FloorActive&&floorTrip.Leg.kind==FloorStep.Call&&floorTrip.cab is CabStep.Wait or CabStep.Ride;
            bool service=State is MatchState.Interrupted or MatchState.Refill or MatchState.Tag||
                lift||hurdleTime>0||Time.time<workingLatchUntil||usingFixture||tow||disarmed>0||
                refillPhase>0||patrolEagle!=null&&patrolEagle.kick>0||BusyDevice||
                patrolCase&&!patrolCase.Holstered&&patrolCase.Busy;
            bool held=!aim&&(GuardSlot>=0||AtLookout||coverDoor&&now<coverUntil||
                raidGoal.HasValue&&!RoomAssault&&(raidGoal.Value-at).sqrMagnitude<=taskRange*taskRange);
            bool ready=aim&&!service&&cooldown<=0&&remaining>0&&!attackEntry.Active&&flinch<=.45f;
            if(ready&&!shot)aimDelay+=dt;
            else aimDelay=0;
            if(held||service||aim&&!ready)stillAge=0;
            else if(!moved&&!shot)stillAge+=dt;
            if(!moved&&!shot)motionAge+=dt;
            if(ledger!=null){
                var l=ledger;
                l.foot+=dt;
                if(Sharpshooter){
                    l.scopedTime+=dt;
                    if(!VehicleOnly&&RecognisedContact&&personalSightAt==observedAt&&now-personalSightAt<=.25f){
                        l.confirmedTime+=dt;
                        if((previousContact-at).sqrMagnitude>=50*50)l.confirmedLong+=dt;
                    }
                }
                if(aim)l.aim+=dt;
                if(lowAim>.5f)l.low+=dt;
                if(lift)l.lift+=dt;
                if(service)l.service+=dt;
                else if(held)l.held+=dt;
                if(stillAge>4){
                    double over=Mathf.Min(dt,stillAge-4);
                    if(stillAge-dt<=4)l.episodes++;
                    if(stillAge>8&&stillAge-dt<=8)RecordLongWait(at);
                    l.delayed+=over;
                    if(aim)l.stalledAim+=over;else l.route+=over;
                    if(lowAim>.5f){l.stalledLow+=over;if(attackEntry.dive)l.prone+=over;}
                    if(stillAge>l.worst){
                        l.worst=stillAge;l.worstAt=map.MatchTime;l.worstId=MatchSlot+1;l.worstPosition=at;
                        l.state=State;l.worstGoal=raidGoal??lastSeen;l.phase=ApproachPhase;
                        l.reason=!aim?FireStop.None:shield?FireStop.Shield:now-deniedAt<.5f?denied:FireStop.Aim;
                    }
                }
            }
            if(intent||watchedPickup)WatchPickup(at,dt,held||service||aim||shot||GuardSlot>=0||shield);
            bool canYield=!service&&!shield&&!intent&&GuardSlot<0&&!attackEntry.Active&&
                !RoomAssault&&!TakingLane&&now>=sideUntil;
            TrackGround(at,held||service||aim||shot||GuardSlot>=0||shield||intent,canYield);
            if(Retracing||!ready||now<nextShift||sideUntil>now)return;
            // Give the identification delay and slide time to finish. Stand before
            // abandoning a usable low post. Never grant sight or a shot here.
            if(aimDelay>.62f&&lowAim>.3f&&!KeptHigh){
                keepHigh=now+3.6f;recoveredUntil=now+4;
                if(ledger!=null)ledger.rises++;
            }
            if(aimDelay<1.32f+.06f*(rosterOrder%4)||motionAge<.6f)return;
            if(shield)DropShield();
            coverUntil=0;tankTarget=null;aimDelay=0;keepHigh=now+3.6f;nextShift=now+1.85f;
            recoveredUntil=now+5;
            if(firstStep<0&&!LocalFloorStep&&FindSideLane(at)){
                if(ledger!=null)ledger.shifts++;
                return;
            }
            advanceUntil=now+1.9f;
            if(ledger!=null)ledger.returns++;
        }

        static readonly int[] laneAngles={42,-42,78,-78,119,-119,165};
        bool FindSideLane(Vector3 at){
            var axis=Vector3.ProjectOnPlane(lastSeen-at,Vector3.up);
            if(axis.sqrMagnitude<.01f)return false;
            axis.Normalize();
            int sign=((rosterOrder+shiftAttempt++)&1)==0?1:-1;
            bool found=false;
            foreach(int angle in laneAngles){
                var dir=Quaternion.AngleAxis(angle*sign,Vector3.up)*axis;
                float reach=Mathf.Abs(angle)<90?1.65f:1.2f;
                if(!ClearStep(at,dir,reach,out var y)||!Passage(at,dir,reach)||
                   !Landing(at,at+dir*(reach*.5f),out _)||!Landing(at,at+dir*reach,out _))continue;
                var test=at+dir*reach;test.y=y;
                if(!found){found=true;sidePoint=test;}
                if(!SightLine(test+Vector3.up*.71f,lastSeen+Vector3.up*.62f,out _))continue;
                sidePoint=test;break;
            }
            if(found)sideUntil=Time.time+1.16f;
            return found;
        }
        bool LeaveBlockedLane(Vector3 at,float dt,bool close,out Vector3 velocity){
            velocity=Vector3.zero;
            if(Time.time>=sideUntil)return false;
            var step=Vector3.ProjectOnPlane(sidePoint-at,Vector3.up);
            if(close||step.sqrMagnitude<.16f||firstStep>=0||LocalFloorStep||Swimming||patrolBike||
               !ClearStep(at,step.normalized,.18f,out _)||!Passage(at,step.normalized,.18f)){
                sideUntil=0;
                return false;
            }
            State=MatchState.Chase;cooldown-=dt*guide.opponentTempo;
            velocity=step.normalized*2.25f*paceScale;
            return true;
        }

        // A separate reproducibility check. Never set in a natural match.
        PatrolLedger footTrial;
        internal void TrialPose(Pose pose,Vector3? objective,BattleDuty role,float radius,PatrolLedger sample){
            footTrial=ledger=sample;
            trialJoins=trialBrakes=trialLost=0;
            doorsBack=null;doorRetry=0;
            ClearTrail();checkEntryContact=true;trackingFeet=false;stillAge=aimDelay=0;
            hurdleTime=liftFraction=hurdleSettle=0;liftProbe=-1;
            body.SetPositionAndRotation(pose.position,pose.rotation);
            patrolVelocity=plannedVelocity=Vector3.zero;
            remainingNodes=0;path.Clear();lastPlan=-1;footScan=0;
            stationary=idleMarch=retreatTime=escapeUntil=coverUntil=retry=0;
            ResetFloorTrip();ClearContact();
            if(objective.HasValue)Order(objective.Value,role,radius);
            else raidGoal=null;
            Physics.SyncTransforms();
        }
        internal int TrialDirections(Vector3 start){
            int free=0;
            for(int i=0;i<24;i++){
                var dir=Quaternion.Euler(0,i*15f,0)*Vector3.forward;
                if(ClearStep(start,dir,.065f,out _)&&Passage(start,dir,.10f))free++;
            }
            return free;
        }
        // Independent replay guard. Sweep an inner column between consecutive
        // observed poses, including vertical changes, against all solid layers.
        internal Collider CoreMeshContact(Vector3 at){
            float scale=ActorScale;
            int n=Physics.OverlapCapsuleNonAlloc(at+Vector3.up*(.62f*scale),at+Vector3.up*(1.70f*scale),
                .072f*scale,walkBox,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==walkBox.Length)return null;
            for(int i=0;i<n;i++)if(walkBox[i]!=patrolCollider&&LowSolid(walkBox[i]))return walkBox[i];
            return null;
        }
        internal string TrialCrossed(Vector3 from,Vector3 delta,Collider contact=null){
            float scale=ActorScale;
            var lower=from+Vector3.up*(.62f*scale);
            var upper=from+Vector3.up*(1.70f*scale);
            float radius=.072f*scale;
            int n=Physics.OverlapCapsuleNonAlloc(lower+delta,upper+delta,radius,walkBox,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==walkBox.Length)return "overflow";
            for(int i=0;i<n;i++)if(walkBox[i]!=patrolCollider&&walkBox[i]!=contact)return walkBox[i].name;
            float distance=delta.magnitude;
            if(distance<.00001f)return null;
            // When placed in contact, require vertical separation before
            // any horizontal travel. The leading cap must have free space.
            int hits=contact?
                Physics.SphereCastNonAlloc(upper,radius,delta/distance,sweep,distance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore):
                Physics.CapsuleCastNonAlloc(lower,upper,radius,delta/distance,sweep,distance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(hits==sweep.Length)return "overflow";
            for(int i=0;i<hits;i++)if(sweep[i].collider!=patrolCollider)return sweep[i].collider.name;
            return null;
        }
    }
    public sealed partial class ValleyStrategicView {
        internal bool FootProbePass { get; private set; }
        internal System.Collections.IEnumerator ReviewFootProbe(string specification){
            FootProbePass=false;
            var parts=(specification??"").Split(',');
            var v=new float[6];
            bool valid=parts.Length is 3 or 6;
            for(int i=0;valid&&i<parts.Length;i++)
                valid=float.TryParse(parts[i],System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out v[i])&&
                    !float.IsNaN(v[i])&&!float.IsInfinity(v[i]);
            var start=new Vector3(v[0],v[1],v[2]);
            var goal=parts.Length==6?new Vector3(v[3],v[4],v[5]):start+Vector3.forward*16;
            var direction=Vector3.ProjectOnPlane(goal-start,Vector3.up);
            bool follow=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--match-foot-follow")>=0;
            if(!valid||direction.sqrMagnitude<16||follow&&direction.sqrMagnitude<36||
               !layout.Contains(start)||!MatchLive){
                Debug.LogError("MATCH FOOT PROBE needs x,y,z[,goalX,goalY,goalZ] in the active map");yield break;
            }
            ValleyCharacterDemo actor=null;
            for(int i=1;i<=Rules.Players;i++){
                var unit=Actor(i);
                if(!Alive(i)||!unit||!unit.ReviewObserver||!unit.MayClimb||unit.FloorActive||
                   unit.GuardSlot>=0||members[i].team!=PlayerTeam)continue;
                actor=unit;break;
            }
            if(!actor){Debug.LogError("MATCH FOOT PROBE needs a local infantry NPC");yield break;}
            var m=Member(actor);
            var prior=new Pose(actor.Figure.position,actor.Figure.rotation);
            var priorGoal=actor.raidGoal;
            var priorRole=m.duty;
            float priorRadius=actor.taskRange;
            bool stopped=aiStopped,freeze=skipCapture;
            var inspector=inspectingActor;
            var report=new PatrolLedger();
            try{
                aiStopped=true;skipCapture=true;inspectingActor=actor;
                actor.TrialPose(new Pose(start,Quaternion.LookRotation(direction)),goal,BattleDuty.Capture,.32f,report);
                m.lastPosition=start;
                int initial=actor.TrialDirections(start);
                string bed=actor.GroundBelow(start+Vector3.up*.55f,1.12f,out var floor)?floor.collider.name:"-";
                var startTouch=actor.CoreMeshContact(start);
                bool capGeometry=ValleyCharacterDemo.TrialCapGeometry();
                string profile=actor.TrialClearance(start,startTouch);
                var witness=BattleRules.Has("--match-foot-witness")?
                    new ValleyCharacterDemo.FootWitness(actor,start,startTouch):null;
                bool separated=!startTouch;
                string crossed=actor.TrialCrossed(start,Vector3.zero,startTouch);
                bool continuous=true,clearedOnGround=false;
                var air=BattleRules.Has("--match-foot-flight")?new ValleyCharacterDemo.LandingReview():null;
                float began=Time.time,maxStep=0,travel=0,drift=0,advance=0;
                float clearAt=separated?0:-1,clearHeight=0,firstEscape=-1,maxRise=0;
                int frames=0;
                var prev=start;
                while(MatchLive&&actor&&actor.ReviewObserver&&Time.time-began<15&&
                      (drift<3||follow&&(drift<6||advance<2||!clearedOnGround))){
                    yield return null;
                    if(!actor)break;
                    air?.Step(actor);
                    witness?.Add(actor,Time.time-began);
                    var delta=actor.Position-prev;
                    float movement=delta.magnitude;
                    if(movement>.06f+Mathf.Max(.016f,Time.deltaTime)*7)continuous=false;
                    if(crossed==null&&movement>0){
                        if(!separated&&(delta.y<-.00001f||
                           Vector3.ProjectOnPlane(actor.Position-start,Vector3.up).sqrMagnitude>.000001f))
                            crossed="drift-before-clear";
                        else crossed=actor.TrialCrossed(prev,delta,separated?null:startTouch);
                        if(!separated&&!actor.CoreMeshContact(actor.Position)){
                            separated=true;clearAt=Time.time-began;clearHeight=actor.Position.y-start.y;
                        }
                    }
                    maxStep=Mathf.Max(maxStep,movement);travel+=movement;frames++;
                    prev=actor.Position;drift=Vector3.ProjectOnPlane(prev-start,Vector3.up).magnitude;
                    advance=direction.magnitude-Vector3.ProjectOnPlane(goal-prev,Vector3.up).magnitude;
                    maxRise=Mathf.Max(maxRise,prev.y-start.y);
                    if(firstEscape<0&&drift>=2.5f)firstEscape=Time.time-began;
                    if(drift>=(follow?6:2.5f))clearedOnGround=
                        actor.GroundBelow(prev+Vector3.up*.12f,.28f,out var finishFloor)&&
                        finishFloor.normal.y>=.62f&&Mathf.Abs(finishFloor.point.y-prev.y)<.15f;
                }
                witness?.Finish(actor,Time.time-began,startTouch);
                if(witness!=null&&actor)actor.DoorWitness();
                if(startTouch)Debug.Log($"MATCH FOOT CONTACT start={start:F3} surface={startTouch.name} {profile}");
                if(report.liftTests>0)Debug.Log($"MATCH FOOT PADS attempts={report.liftTests} noFloor={report.noPad} steep={report.steepPad} height={report.farPad} moving={report.movingPad} zone={report.unsafePad} support={report.loosePad} occupied={report.tightPad} apron={report.shortPad} eligible={report.liftPads} launch={report.badLaunch} arc={report.badArc}");
                FootProbePass=(air==null||air.Check())&&capGeometry&&MatchLive&&actor&&actor.ReviewObserver&&actor.MayClimb&&
                    continuous&&separated&&crossed==null&&drift>=2.5f&&bed!="-"&&
                    (!follow||drift>=6&&advance>=2&&clearedOnGround);
                Debug.Log($"MATCH FOOT PROBE pass={FootProbePass} from={start:F3} goal={goal:F2} bed={bed} shape={ValleyCharacterDemo.SupportShape(floor)} initialFree={initial}/24 elapsed={Time.time-began:F2} frames={frames} finish={prev:F3} drift={drift:F2} travel={travel:F2} maxStep={maxStep:F3} continuous={continuous} capGeometry={capGeometry} follow={follow} advance={advance:F2} grounded={clearedOnGround} firstEscape={firstEscape:F2} maxRise={maxRise:F3} clearAfter={clearAt:F3} clearHeight={clearHeight:F3} startTouch={(startTouch?startTouch.name:"-")} separated={separated} lowContacts={report.lowContacts} lowBlocked={report.lowBlocked} sameTop={report.sameTop} braked={report.braked} highLift={report.highLift} clearY={report.highestClearance:F3} headBlocked={report.noCeiling} badLaunch={report.badLaunch} badArc={report.badArc} approachReleases={report.approachReleases} entryM={report.farEntry:F2} areaScans={report.strideScans} reused={report.cachedStrides} closeSteps={report.closeStrides} edgeStops={report.edgeDenials} rim={report.peelSteps} liftTests={report.liftTests} liftPads={report.liftPads} lowSteps={report.lowSteps} perched={report.perched} dropSteps={report.dropSteps} parked={report.fromCars} uneven={report.fromStones} crossed={crossed??"-"} recovery={report.unpins} noExit={report.trapped} firstStop={report.firstStop??"-"} meshChecks={report.meshChecks} meshApart={report.meshApart} top={actor?.PerchReview()} touch={report.touching} ahead={report.ahead} ledge={report.ledge} slope={report.slope} unsupported={report.unsupported} zone={report.zoneDenied}");
            }finally{
                if(actor){
                    actor.TrialPose(prior,priorGoal,priorRole,priorRadius,null);
                    m.lastPosition=actor.Position;m.nextOrder=0;
                }
                inspectingActor=inspector;aiStopped=stopped;skipCapture=freeze;
            }
        }
    }
}
