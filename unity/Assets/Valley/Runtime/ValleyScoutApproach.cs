using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // A place in a parked scout is an invitation to walk. The actor
        // keeps normal combat, damage, ground checks and collision until
        // both feet are at the doorway. No seat is occupied on invitation.
        internal ValleyHouseArmor scoutWalk;
        float nextScoutWalk;
        internal bool WalkingBody=>body&&body.gameObject.activeInHierarchy&&patrolCollider&&patrolCollider.enabled;
        internal bool DoorWalker=>armed&&!arena&&CanScout&&WalkingBody&&guide&&guide.BattleLive&&ReadyAtRack&&
            !FloorActive&&!attackEntry.Active&&hurdleSettle<=0&&Time.time>=escapeUntil;
        internal bool CanInvite=>!scoutWalk&&Time.time>=nextScoutWalk&&DoorWalker;
        internal void LeftScout(){nextScoutWalk=Time.time+4;}
        internal void DoorRoute(ValleyHouseArmor car,bool start){
            if(start)scoutWalk=car;
            else{
                if(scoutWalk!=car)return;
                scoutWalk=null;nextScoutWalk=Time.time+2.5f;
            }
            decisionFrame=-100;plannedVelocity=default;
            if(!armor&&!patrolBike&&!FloorActive&&hurdleTime<=0){
                path.Clear();remainingNodes=0;retry=retreatTime=stationary=0;
            }
        }
        bool ApproachScout(Vector3 at,float dt,bool visible,out Vector3 desired){
            desired=default;
            var car=scoutWalk;
            if(!car)return false;
            if(car.walker!=this){DoorRoute(car,false);return false;}
            if(visible||!DoorWalker||!car.isActiveAndEnabled){
                car.CancelWalk(visible||BusyContact?"engaged":"interrupted");
                return false;
            }
            var pad=car.walkPad;
            float gap=DistanceXZ(at,pad);
            State=MatchState.Chase;
            cooldown=Mathf.Max(0,cooldown-dt*guide.opponentTempo);
            if(gap<.115f)return true;
            // Do not steer toward the driver's seat itself on the last step.
            // The same ClearStep and Passage gates apply at every distance.
            var heading=gap<.72f?Vector3.ProjectOnPlane(pad-at,Vector3.up).normalized:Route(at,pad,dt);
            float pace=Mathf.Min(3.72f,Mathf.Sqrt(Mathf.Max(.1f,8.4f*(gap-.065f))));
            desired=Vector3.ClampMagnitude(heading,1)*pace;
            return true;
        }
    }

    internal sealed partial class ValleyHouseArmor
    {
        // One walking reservation per parked car. This never reserves a
        // player door and cannot delay a human driver's request to move.
        internal ValleyCharacterDemo walker;
        internal Vector3 walkPad;
        Place walkDoor;
        Vector3 walkAnchor,previousFoot;
        Quaternion walkOrientation;
        float walkUntil,walkProgress,walkCheck,walkGap,walkStart,walkTime;
        int walkHealth;
        float walked,walkStride;
        int walkTicks;
        static readonly bool traceWalk=BattleRules.Has("--scout-walk");
        bool WalkPad(Place door,ValleyCharacterDemo actor,out Vector3 pad){
            var target=Threshold(door);
            return DoorLanding(target,door.Side,actor.transform,out pad,true)&&
                   Mathf.Abs(pad.y-target.y)<.31f&&owner.world.Map.Walkable(pad)&&
                   !ValleyCharacterDemo.ReservedFlight(null,pad,transform.rotation,.22f);
        }
        bool InviteWalker(Place door,ValleyCharacterDemo actor){
            if(!actor.CanInvite||!owner.StrategicView.CanMount(actor)||
               !WalkPad(door,actor,out var at))return false;
            var delta=at-actor.Position;
            if(delta.sqrMagnitude>144||Mathf.Abs(delta.y)>1.7f)return false;
            // Ignore the candidate's own body. A different hull, a solid wall
            // or the opposite side of this car is not a reachable shortcut.
            float length=delta.magnitude;
            if(length>.32f){
                int n=Physics.SphereCastNonAlloc(actor.Position+Vector3.up*.62f,.145f,
                    delta/length,samples,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if(n==samples.Length)return false;
                for(int j=0;j<n;j++)
                    if(!samples[j].transform.IsChildOf(actor.transform))return false;
            }
            walker=actor;walkDoor=door;walkPad=at;
            walkAnchor=transform.position;walkOrientation=transform.rotation;
            walkTime=Time.time;
            walkStart=walkGap=length;walkHealth=actor.Health;
            walkProgress=walkTime+1.42f;
            walkUntil=walkTime+Mathf.Clamp(length*.42f+1.54f,1.85f,6.2f);
            if(!places[0].human)walkUntil=Mathf.Min(walkUntil,boardingUntil+.12f);
            walkCheck=walkTime+.16f;
            previousFoot=actor.Position;walked=walkStride=0;walkTicks=0;
            actor.DoorRoute(this,true);
            WalkRecord("invite","walking");
            return true;
        }

        void WalkRecord(string phase,string reason){
            if(!traceWalk||!walker||!walker.Figure||walkDoor==null)return;
            float gap=Vector3.Distance(walker.Position,walkPad);
            float height=Mathf.Abs(walker.Position.y-walkPad.y);
            bool valid=phase!="board"||gap<=.2051f&&height<.1341f&&walker.WalkingBody&&
                walker.ReviewObserver&&walked+.04f>=walkStart-gap;
            FieldFrameReport.Trace($"SCOUT-WALK t={Time.time:F2} event={phase} slot={walker.MatchSlot+1} seat={walkDoor.index} model={design} start={walkStart:F3} gap={gap:F3} elapsed={Time.time-walkTime:F3} metres={walked:F3} maxStep={walkStride:F3} samples={walkTicks} height={height:F3} body={walker.WalkingBody} onFoot={walker.ReviewObserver} carrier={(bool)walker.armor} at={walker.Position:F2} door={walkPad:F2} reason={reason} pass={valid}");
        }
        void DoorRecord(Place seat,string phase){
            if(!traceWalk||!seat.actor)return;
            float drop=Vector3.Distance(seat.outside,Threshold(seat));
            FieldFrameReport.Trace($"SCOUT-DOOR t={Time.time:F2} event={phase} slot={seat.actor.MatchSlot+1} seat={seat.index} model={design} landing={drop:F3} speed={Speed:F2} pitch={transform.up.y:F3} at={seat.outside:F2}");
        }
        internal void CancelWalk(string reason){
            if(walkDoor==null)return;
            WalkRecord("cancel",reason);
            if(walker)walker.DoorRoute(this,false);
            walker=null;walkDoor=null;
            invite=Time.time+.53f;
        }
        void MeetWalker(){
            var actor=walker;var seat=walkDoor;
            var feet=actor.Position;
            WalkRecord("board","atDoor");
            actor.DoorRoute(this,false);
            walker=null;walkDoor=null;
            // Embark finally stows the weapon and disables the walking
            // capsule. Begin the existing animation at the actual foot pose.
            Embark(seat,actor);
            seat.outside=feet;seat.approached=true;
            invite=Time.time+.42f;
        }
        bool CheckWalk(Place driver,ValleyPlayer.Controls input){
            if(!owner.StrategicView||!driver.Taken||driver.exit||Flooded||Hull<=25||
               DropRequested||WaitingForPlayer||Time.time-lastHit<.8f||Threat||
               Mathf.Abs(Speed)>.13f||transform.up.y<.85f||
               driver.human&&(input.move.sqrMagnitude>.005f||input.interact||input.trigger||input.triggerHeld)){
                if(walkDoor!=null)CancelWalk(Threat?"threat":WaitingForPlayer?"player":"depart");
                return false;
            }
            if(walkDoor==null){
                if(Occupants<4&&(driver.human||Time.time<boardingUntil-.3f))Recruit();
                return walker&&!driver.human;
            }
            if(!walker||walker.scoutWalk!=this||!walker.DoorWalker||walker.Health<walkHealth||
               walkDoor.Taken||walkDoor==reservedDoor||!owner.StrategicView.CanMount(walker)){
                CancelWalk(walker&&walker.BusyContact?"engaged":"unavailable");return false;
            }
            float now=Time.time;
            if((transform.position-walkAnchor).sqrMagnitude>.08f*.08f||
               Mathf.Abs(Quaternion.Dot(transform.rotation,walkOrientation))<.9996f){
                CancelWalk("shifted");return false;
            }
            var feet=walker.Position;
            if(traceWalk){
                float stride=Vector3.Distance(feet,previousFoot);
                walked+=stride;walkStride=Mathf.Max(walkStride,stride);
                previousFoot=feet;walkTicks++;
            }
            float gap=Vector3.Distance(feet,walkPad);
            if(gap<walkGap-.095f){walkGap=gap;walkProgress=now+1.15f;}
            if(now>walkUntil||now>walkProgress||gap>walkGap+1.68f){
                CancelWalk(now>walkUntil?"expired":"stalled");return false;
            }
            bool arrive=gap<=.205f&&Mathf.Abs(feet.y-walkPad.y)<.134f;
            if(now>=walkCheck||arrive){
                walkCheck=now+.16f;
                if(!WalkPad(walkDoor,walker,out var fresh)||(fresh-walkPad).sqrMagnitude>.11f*.11f){
                    CancelWalk("blocked");return false;
                }
                walkPad=fresh;
                if(arrive&&(feet-fresh).sqrMagnitude<=.205f*.205f&&Mathf.Abs(feet.y-fresh.y)<.134f){
                    MeetWalker();return false;
                }
            }
            return !driver.human;
        }
    }
}
