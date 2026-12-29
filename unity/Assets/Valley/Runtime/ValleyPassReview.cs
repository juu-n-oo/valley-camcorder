using UnityEngine;
using System.Collections;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal int[] passCounter;
        internal int PassContacts=>melee?.Hits??0;
        internal bool PassSaw=>passSawTarget;
        internal int PassGear=>passWeapon;
        internal bool MeasureWand(out float leftGrip,out float rightBar){
            leftGrip=rightBar=0;
            if(!patrolBike||passWeapon!=1||passTime<.17f||passTime>.57f||
                saddleKit==null||!saddleKit.HoldingWand)return false;
            var bar=ValleyBicycle.Fit168?patrolBike.RiderGrip(-1):patrolBike.Steered(new Vector3(-.245f,.97f,.304f));
            leftGrip=Vector3.Distance(joints[8].TransformPoint(palmOffset),saddleKit.Grip(true).Point);
            rightBar=Vector3.Distance(joints[14].TransformPoint(palmOffset),bar);
            return true;
        }
        internal void StageCourseRole(int kind,ValleyBicycle bike,Vector3 start,Vector3 goal){
            cyclePreference=kind;passCounter=new int[4];wandCheck="waiting";
            ClearContact();
            Order(goal,BattleDuty.Intercept,.9f);
            StartCycling(bike,start);
        }
        internal void LeaveCourse(){
            if(patrolBike)ReleaseBike();
            ClearContact();passCounter=null;
        }
    }
    public sealed partial class ValleyStrategicView {
        internal bool PassReviewOK{get;private set;}
        ValleyCharacterDemo inspectingActor;
        bool OpenPass(Vector3 origin,Vector3 direction,float gap,out Vector3 target,out Vector3 finish){
            target=finish=default;
            var right=Vector3.Cross(Vector3.up,direction);
            var q=Quaternion.LookRotation(direction);
            var p=origin;
            for(int i=-1;i<gap+7;i+=2){
                if(!Survey(origin+direction*i,out var centre)||Mathf.Abs(p.y-centre.y)>.31f||
                    !layout.Contains(centre)||Restricted(centre,false)||!player.world.Map.Walkable(centre)||
                    player.world.Map.RiverAbove(centre+Vector3.up*.04f)||
                    Physics.CheckBox(centre+Vector3.up*1.16f,new Vector3(1.98f,.87f,1.04f),q,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
                p=centre;
            }
            finish=p;
            // Stage the melee target just off the wheel track. The rider
            // must still find the target, steer and make real weapon contact.
            return Survey(origin+direction*gap-right*(gap<10?.66f:.22f),out target)&&
                !ClosedToControl(origin+Vector3.up*.94f,target+Vector3.up*.76f)&&
                !Physics.CheckCapsule(target+Vector3.up*.32f,target+Vector3.up*1.13f,.235f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
        bool IsolatedRoad(Vector3 p){
            for(int k=0;k<members.Length;k++)if(Alive(k)&&(Where(k)-p).sqrMagnitude<38*38)return false;
            return true;
        }
        bool PassCamera(Vector3 point,Vector3 target,Vector3 axis,float lateral,Transform pilot=null,Transform rival=null,Transform cycle=null){
            var middle=Vector3.Lerp(point,target,.44f)+Vector3.up*.69f;
            var right=Vector3.Cross(Vector3.up,axis);
            float distance=Mathf.Clamp(Vector3.Distance(point,target)*.72f+2.5f,3.1f,14);
            for(int i=0;i<4;i++){
                var from=middle+right*lateral*distance*(i%2==0?1:-1)+axis*(i<2?.56f:-.54f)*distance+
                    Vector3.up*(i<2?1.35f:2.65f);
                if(LensInside(from)||!ClearReviewSight(from,point+Vector3.up*.75f,pilot,cycle)||!ClearReviewSight(from,target+Vector3.up*.65f,rival))continue;
                var q=Quaternion.LookRotation(middle-from);
                deskPitch=q.eulerAngles.x;deskYaw=q.eulerAngles.y;
                strategic.transform.SetPositionAndRotation(from,q);return true;
            }
            return false;
        }
        bool PassClose(ValleyCharacterDemo rider,ValleyBicycle cycle){
            var along=Vector3.ProjectOnPlane(cycle.Forward,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,along);
            var point=cycle.transform.position+Vector3.up*.92f+along*.18f;
            for(int i=0;i<4;i++){
                var from=point-right*(i<2?1.75f:1.35f)+along*(i%2==0?1.21f:-1.09f)+Vector3.up*(i<2?.36f:.61f);
                if(LensInside(from)||!ClearReviewSight(from,point,rider.Figure,cycle.transform))continue;
                var q=Quaternion.LookRotation(point-from);
                deskPitch=q.eulerAngles.x;deskYaw=q.eulerAngles.y;
                strategic.transform.SetPositionAndRotation(from,q);return true;
            }
            return false;
        }
        // Set only the line, equipment preference and a stationary opponent.
        // Update, Acquire, the weapon solver, colliders, damage and steering
        // all continue to run through their ordinary gameplay code.
        internal IEnumerator PassDrill(System.Action<string> save){
            PassReviewOK=false;
            if(!MatchLive||Rules.mode!=BattleKind.Conquest||Rules.npcs<5||!ValleyBicycle.Template){
                Debug.LogError("MATCH PASS requires Conquest, >=5 seats per team and bicycle assets");yield break;
            }
            var riders=new ValleyCharacterDemo[4];var opponents=new ValleyCharacterDemo[4];int a=0,b=0;
            for(int i=1;i<=Rules.Players;i++){
                var npc=Actor(i);
                if(!npc||!npc.ReviewObserver)continue;
                if(TeamOf(npc)==PlayerTeam){if(a<4)riders[a++]=npc;}
                else if(b<4)opponents[b++]=npc;
            }
            if(a<4||b<4){Debug.LogError($"MATCH PASS staging infantry={a}/{b}");yield break;}
            var old=aiStopped;var fov=strategic.fieldOfView;
            bool success=true;
            var image=new WaitForEndOfFrame();
            try{
                aiStopped=true;DeskCamera(2);strategic.fieldOfView=54;
                if(deskLens!=2){Debug.LogError("MATCH PASS spectator unavailable");yield break;}
                for(int role=0;role<4;role++){
                    int n=player.stations.Count;
                    var axis=layout.North;var origin=Vector3.zero;var target=origin;var goal=origin;
                    bool found=false;
                    float length=role==0?14:role==1?19:8;
                    for(int probe=0;probe<n+170&&!found;probe++){
                        if(probe%7==0)yield return null;
                        var seed=probe<n?player.stations[(probe+role*13)%n]:
                            zoneCentre+Quaternion.Euler(0,probe*137.51f,0)*axis*(8+(probe-n)*.8f);
                        if(!FindGround(seed,true,out origin)||!IsolatedRoad(origin))continue;
                        for(int j=0;j<12;j++){
                            axis=Quaternion.Euler(0,j*30,0)*layout.North;
                            if(!OpenPass(origin,axis,length,out target,out goal))continue;
                            if(!PassCamera(origin,target,axis,-1))continue;
                            found=true;break;
                        }
                    }
                    if(!found){Debug.LogError($"MATCH PASS no clear street role={role}");success=false;continue;}
                    var rider=riders[role];var rival=opponents[role];
                    var begin=rider.Figure.position;var before=rider.Figure.rotation;
                    var idle=rival.Figure.position;var face=rival.Figure.rotation;
                    int health=rival.Health,contact=rider.PassContacts;
                    var bike=Instantiate(ValleyBicycle.Template,origin+Vector3.up*.025f,Quaternion.LookRotation(-axis));
                    using var held=new FrozenLoadout(rival);
                    try{
                        bike.gameObject.SetActive(true);bike.KeepFinish();
                        rival.Figure.SetPositionAndRotation(target,Quaternion.LookRotation(-axis));
                        rider.StageCourseRole(role,bike,origin-Vector3.Cross(Vector3.up,axis)*.38f,goal);
                        inspectingActor=rider;
                        var r=Member(rider);r.lastPosition=rider.Position;
                        Member(rival).lastPosition=rival.Position;
                        Physics.SyncTransforms();
                        float until=roundTime+13,travel=0,minGap=100,top=0,near=0;
                        bool seen=false,ready=false,wind=false,fired=false,hit=false,kept=false;
                        int hits=bike.HardContacts;
                        int lowHp=health;
                        float released=-1,leftError=0,rightError=0,minimumUp=1,largestSteer=0;
                        int grips=0;bool gotGrip=false;
                        var previous=bike.transform.position;
                        while(MatchLive&&roundTime<until&&bike&&rider&&rider.patrolBike==bike&&!rider.Fallen&&bike.CanRide){
                            yield return null;
                            if(!bike||!rider||!rival||rider.patrolBike!=bike||rider.Fallen||!bike.CanRide)break;
                            var p=bike.transform.position;
                            minimumUp=Mathf.Min(minimumUp,bike.transform.up.y);
                            largestSteer=Mathf.Max(largestSteer,Mathf.Abs(bike.Steer));
                            // Interpolate the entire swept segment, including the interval
                            // following a captured frame. Looking at endpoints alone can
                            // report a clear miss while the bike crosses the target centre.
                            float forward=Vector3.Dot(p-origin,axis);
                            var step=Vector3.ProjectOnPlane(p-previous,Vector3.up);
                            var closest=previous+step*Mathf.Clamp01(Vector3.Dot(target-previous,step)/Mathf.Max(step.sqrMagnitude,1e-8f));
                            float gap=Vector3.ProjectOnPlane(closest-target,Vector3.up).magnitude;
                            previous=p;
                            top=Mathf.Max(top,bike.Speed);travel=Mathf.Max(travel,forward);
                            if(gap<minGap){minGap=gap;near=Vector3.Dot(target-closest,Vector3.Cross(Vector3.up,axis));}
                            seen|=rider.PassSaw;ready|=bike.Ready;
                            if(role==1&&rider.MeasureWand(out var palm,out var bar)){
                                grips++;leftError=Mathf.Max(leftError,palm);rightError=Mathf.Max(rightError,bar);
                            }
                            bool attempt=rider.passCounter[role]>0;
                            if(attempt&&released<0)released=roundTime;
                            lowHp=Mathf.Min(lowHp,rival.Health);
                            bool dealt=health>lowHp&&(role<2||rider.PassContacts>contact);
                            if(role==1&&grips>0&&!gotGrip&&!attempt&&save!=null&&PassClose(rider,bike)){
                                gotGrip=true;yield return image;save("03-Pass-1-Grip");
                            }else if(PassCamera(p,target,axis,-1,rider.Figure,rival.Figure,bike.transform)){
                                string frame=null;
                                if(!wind&&bike.Ready&&(role==0?rider.PassSaw:rider.PassGear==role)){wind=true;frame="Wind";}
                                if(!fired&&attempt){fired=true;frame="Release";}
                                if(!hit&&dealt){hit=true;frame="Contact";}
                                if(frame!=null&&save!=null){yield return image;save($"03-Pass-{role}-{frame}");}
                            }
                            if(forward>length+1.45f&&roundTime>=released+.55f||released>=0&&roundTime>released+(role==1?4.05f:3.6f)){
                                kept=bike.Pilot==rider&&bike.Ready&&!bike.Dismounting;break;
                            }
                        }
                        var c=rider.passCounter;
                        int damage=health-lowHp;
                        int contacts=rider.PassContacts-contact;
                        bool clear=bike.HardContacts==hits&&minGap>.25f&&near<-.25f;
                        bool gripOK=role!=1||grips>0&&leftError<.015f&&rightError<.055f;
                        bool pass=seen&&ready&&kept&&gripOK&&travel>1&&c[role]>0&&(save==null||fired||hit)&&
                            (role<2||clear&&contacts>0&&damage>0&&travel>length+.5f);
                        success&=pass;
                        float bodyUp=(bike.Body.rotation*Vector3.up).y;
                        Debug.Log($"MATCH PASS BANK role={role} visualMin={minimumUp:F3} bodyUp={bodyUp:F3} recovery={rider.tow==bike} nose={largestSteer:F1} coastTicks={rider.PassBrakes} steerTicks={rider.PassTurns}");
                        if(!pass)Debug.Log($"MATCH PASS TRACE role={role} hp={rider.Health} fallen={rider.Fallen} paired={rider.patrolBike==bike&&bike.Pilot==rider} exit={bike.Dismounting} rideable={bike.CanRide} service={bike.NeedsService} upMin={minimumUp:F2} up={bike.transform.up.y:F2} steering={largestSteer:F1} wand={rider.wandCheck} remaining={until-roundTime:F1} sinceRelease={(released<0?-1:roundTime-released):F1}");
                        Debug.Log($"MATCH PASS role={role} spot={origin} target={target} ready={ready} seen={seen} attempts={c[0]}/{c[1]}/{c[2]}/{c[3]} travel={travel:F2} gate={length:F2} near={minGap:F2} lateral={near:F2} peak={top:F2} hitCount={contacts} damage={damage} hard={bike.HardContacts-hits} clear={clear} mounted={kept} wandSamples={grips} leftGripM={leftError:F4} rightBarM={rightError:F4} frames={wind}/{fired}/{hit} pass={pass}");
                        if(save!=null){yield return image;save($"03-Pass-{role}-Exit");}
                    }finally{
                        inspectingActor=null;
                        if(rider){
                            rider.LeaveCourse();
                            if(!rider.Fallen)rider.Figure.SetPositionAndRotation(begin,before);
                        }
                        if(rival&&!rival.Fallen)rival.Figure.SetPositionAndRotation(idle,face);
                        if(bike)Destroy(bike.gameObject);
                        Physics.SyncTransforms();
                    }
                    yield return null;
                }
                PassReviewOK=success;
            }finally{
                inspectingActor=null;aiStopped=old;
                strategic.fieldOfView=fov;DeskCamera(0);
            }
        }
    }
}
