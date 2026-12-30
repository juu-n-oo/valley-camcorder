using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        bool assignedGroundAdvance;
        float lastSolidTop;
        int trialJoins,trialBrakes,trialLost;

        // A lid, a roof and the painted side of a parked car can be three colliders.
        // Let a slow walker use the time already spent on connected, fixed pieces.
        static bool SameTop(Collider old,Collider next){
            if(!old||!next||old.attachedRigidbody||next.attachedRigidbody)return false;
            if(old==next)return true;
            var kind=CompactTop(old);
            if(kind==PerchKind.None||CompactTop(next)!=kind)return false;
            if(kind==PerchKind.Parked){
                var a=old.GetComponentInParent<ValleyLotPiece>();
                var b=next.GetComponentInParent<ValleyLotPiece>();
                if(a||b)return a&&b&&a.parent&&a.parent==b.parent;
                var car=old.GetComponentInParent<ValleyFixture>();
                var part=next.GetComponentInParent<ValleyFixture>();
                if(!car||!part)return false;
                if(car.distantShell!=null&&part.distantShell!=null)return car.distantShell==part.distantShell;
            }
            var bounds=old.bounds;
            bounds.Expand(new Vector3(.18f,.14f,.18f));
            return bounds.Intersects(next.bounds);
        }

        bool WatchSolidTop(Vector3 at,Vector3 axis,float now){
            nextTopCheck=now+.24f+.025f*(rosterOrder&3);
            if(lowCollider||hurdleSettle>0){topSurface=null;return false;}
            if(!GroundBelow(at+Vector3.up*.13f,.23f,out var bed)||
               Mathf.Abs(bed.point.y-at.y)>.06f||bed.normal.y<.62f||bed.collider.attachedRigidbody||
               CompactTop(bed.collider)==PerchKind.None){
                // A seam may break one sample. It can never authorize takeoff.
                if(now-lastSolidTop>.64f)topSurface=null;
                return false;
            }
            var kind=CompactTop(bed.collider);
            float span=kind==PerchKind.Parked?4.8f:1.75f;
            bool same=now-lastSolidTop<=.67f&&SameTop(topSurface,bed.collider)&&
                (topOrigin-at).sqrMagnitude<=span*span;
            if(same&&bed.collider!=topSurface&&footTrial!=null)trialJoins++;
            topSurface=bed.collider;lastSolidTop=now;
            if(!same){topOrigin=at;enteredTop=now;return false;}
            if(now-enteredTop<1.3f)return false;
            var ahead=at+axis.normalized*1.32f;
            if(!Landing(at,ahead,out var target))return true;
            // A clear step to a lower path remains preferable. On a roof the
            // next short step may still be on the exact same parked car.
            if(now-enteredTop<2.4f||!GroundBelow(target+Vector3.up*.14f,.30f,out var floor))return false;
            return SameTop(topSurface,floor.collider);
        }

        internal string PerchReview(){
            var next=RoomAssault?roomMarker:raidGoal??Position;
            return $"joins={trialJoins} brakes={trialBrakes} lost={trialLost} step={firstStep} rooms={RoomAssault} pin={next:F2}";
        }
    }
}