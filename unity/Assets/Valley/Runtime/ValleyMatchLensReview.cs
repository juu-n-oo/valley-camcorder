using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        bool verifyLens,reviewJump,reviewedGround;
        void CheckFilmGround(Vector3 eye){
            reviewedGround=true;
            if(filmOverhead||player.Car||player.Bicycle||player.Health<=0||player.Swimming||
               !player.TryGetComponent<ValleyNajin>(out var rig)||rig.LabJoints==null)return;
            var root=player.transform.position;
            var bones=rig.LabJoints;
            if(bones.Length<21||!bones[0]||!bones[1])return;
            foreach(int sign in new[]{-1,1}){
                var ankle=rig.ReviewAnkle(sign);
                // The navigation survey intentionally selects outdoor ground.
                // A foot on a mezzanine must instead use the nearest solid tread.
                Vector3 surface=default;
                float closest=float.PositiveInfinity;
                foreach(var foot in Physics.RaycastAll(ankle+Vector3.up*.23f,Vector3.down,6,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    var t=foot.collider.transform;
                    if(foot.normal.y<.52f||foot.distance>=closest||t.IsChildOf(player.transform)||
                       t.IsChildOf(player.view.transform)||rig.FieldBody&&t.IsChildOf(rig.FieldBody))continue;
                    closest=foot.distance;surface=foot.point;
                }
                bool valid=!float.IsPositiveInfinity(closest);
                var delta=ankle-eye;float distance=delta.magnitude;
                string obstruction="none";float nearest=distance;
                foreach(var hit in Physics.RaycastAll(eye,delta.normalized,distance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    var t=hit.collider.transform;
                    if(hit.distance>=nearest||t.IsChildOf(player.transform)||
                       t.IsChildOf(player.view.transform)||rig.FieldBody&&t.IsChildOf(rig.FieldBody))continue;
                    obstruction=t.name.Replace(' ','_');nearest=hit.distance;
                }
                Debug.Log($"MATCH FOOTING site={Home} side={sign} root={root} hip={bones[0].position} chest={bones[1].position} ankle={ankle} valid={valid} floor={surface} dy={(valid?ankle.y-surface.y:float.NaN):F4} eye={eye} obstruction={obstruction} blockedDepth={distance-nearest:F3} active={rig.FieldBody&&rig.FieldBody.gameObject.activeInHierarchy}");
            }
        }
        int lensSamples,lensInside,lensHits;
        Vector3 lensPoint,lensFirst;
        float lensPeak;
        void BeginLensReview(){
            verifyLens=ReviewMatch&&BattleRules.Has("--match-lens");
            reviewedGround=reviewJump=false;
            lensSamples=lensInside=lensHits=0;
            lensPeak=0;lensPoint=filmStart;lensFirst=default;
        }
        void CheckLensReview(Vector3 point,float p){
            if(ReviewMatch&&!reviewedGround&&p>=.29f&&p<.5f)CheckFilmGround(point);
            if(!verifyLens||filmSignal||!Rules.cinema)return;
            bool jump=filmCut&&!reviewJump&&p>=CutAt;
            if(jump)reviewJump=true;
            // No sweep across the masked transition. Both visible sides must be clear.
            if(filmBlack<.95f&&(!filmCut||reviewJump||roomPull)){
                bool inside=LensInside(point);
                bool crossed=!jump&&BlockedLens(lensPoint,point);
                if((inside||crossed)&&lensInside+lensHits==0)lensFirst=point;
                if(inside)lensInside++;
                if(crossed)lensHits++;
                if(!jump)lensPeak=Mathf.Max(lensPeak,(point-lensPoint).magnitude);
                lensSamples++;
            }
            lensPoint=point;
        }
        internal bool LensReviewOK(){
            if(!verifyLens||!Rules.cinema)return true;
            float gap=Vector3.Distance(strategic.transform.position,filmVista);
            bool pass=lensSamples>10&&lensInside==0&&lensHits==0&&gap<.05f&&reviewJump==filmCut;
            if(BattleRules.Has("--match-roof")){
                float gapDown=Physics.Raycast(filmThird,Vector3.down,out var top,500,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)?top.distance:-1f;
                pass&=filmOverhead&&filmCut&&gapDown>=15;
                Debug.Log($"MATCH ROOF ok={pass} standOff={gapDown:F3} departure={filmStart} resume={filmThird}");
            }
            Debug.Log($"MATCH LENS ok={pass} samples={lensSamples} inside={lensInside} crossed={lensHits} first={lensFirst} cut={filmCut} roomPull={roomPull} jump={reviewJump} peakStep={lensPeak:F2} residual={gap:F3}");
            return pass;
        }
        internal bool ReadyToRedeploy=>members[0].dead&&stage==Stage.Selecting&&CanDeploy(members[0]);
        internal bool ReviewShelter(){
            var mirror=player.world.GetComponent<ValleyGuestMirror>();
            if(!mirror||!mirror.ShelteredPad(out var floor,out float heading))return false;
            player.Warp(floor,heading);
            player.Step(1/60f,default);
            var eye=player.view.transform.position;
            bool ok=Physics.Raycast(eye,Vector3.up,out var hit,6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                hit.distance>.15f&&!hit.collider.transform.IsChildOf(player.transform)&&!LensInside(eye);
            if(ok&&BattleRules.Has("--match-roof")){
                DeskCamera(2);
                var pivot=eye+player.view.transform.forward*.42f;
                deskPitch=63;deskYaw=heading;
                strategic.transform.SetPositionAndRotation(pivot,Quaternion.Euler(deskPitch,deskYaw,0));
                ok=strategic.enabled&&!player.view.enabled&&!LensInside(pivot)&&
                    Physics.Raycast(pivot,Vector3.up,6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            }
            Debug.Log($"MATCH INTERIOR ok={ok} floor={floor} eye={eye} ceiling={hit.distance:F2} roof={hit.collider}");
            return ok;
        }
        internal bool ReviewScope(){
            const int id=19;
            const float dt=1f/60;
            player.BenchBegin(id);
            player.Step(dt,new ValleyPlayer.Controls{slot=id});
            for(int i=0;i<85;i++)player.Step(dt,default);
            player.Step(dt,new ValleyPlayer.Controls{aim=true});
            for(int i=0;i<60;i++)player.Step(dt,default);
            var gear=player.Equipment;
            bool pass=gear.Visible&&gear.Selected==id&&gear.UsingScope;
            Debug.Log($"MATCH SCOPE ok={pass} selected={gear.Selected} aligned={gear.ScopePosition:F3} fov={player.view.fieldOfView:F1}");
            return pass;
        }
    }

    // Uses rooms already registered by the actual map, without creating a test room.
    internal sealed partial class ValleyGuestMirror {
        internal bool ShelteredPad(out Vector3 at,out float yaw){
            foreach(var entry in rooms){
                if(!entry.surface)continue;
                var suite=entry.surface.transform;
                float depth=suite.name.StartsWith("geumseong")?7.4f:7.1f;
                for(int k=0;k<8;k++){
                    var p=suite.TransformPoint(2.55f+.65f*(k%4),.65f,-depth+2.75f+k/4);
                    if(!Physics.Raycast(p,Vector3.down,out var hit,1,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                       hit.normal.y<.9f||Mathf.Abs(hit.distance-.65f)>.25f)continue;
                    at=hit.point;
                    if(Physics.CheckCapsule(at+Vector3.up*.28f,at+Vector3.up*1.42f,.24f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                       !Physics.Raycast(at+Vector3.up*1.62f,Vector3.up,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    yaw=suite.eulerAngles.y-30;
                    return true;
                }
            }
            at=default;yaw=0;return false;
        }
    }
}
