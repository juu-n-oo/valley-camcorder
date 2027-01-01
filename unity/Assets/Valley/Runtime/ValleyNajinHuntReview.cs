using System;
using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Opt-in playtest only. Use live actors, camera, map and hit accounting
        // in an isolated encounter. No artificial score or side assignment.
        internal bool HuntReviewOK {get;private set;}
        // Freeze only the staged encounter. These selectors are also tested
        // in ordinary live sessions without the hunt flag.
        internal void StageHuntReview(){aiStopped=true;}
        static bool RedInk(Vector2 pos){
            var patch=new Texture2D(3,3,TextureFormat.RGB24,false);
            try{
                int x=Mathf.Clamp(Mathf.RoundToInt(pos.x)-1,0,Screen.width-3);
                int y=Mathf.Clamp(Mathf.RoundToInt(Screen.height-pos.y)-1,0,Screen.height-3);
                patch.ReadPixels(new Rect(x,y,3,3),0,0,false);
                int dots=0;
                foreach(var pixel in patch.GetPixels32())
                    if(pixel.r>165&&pixel.r>pixel.g*2&&pixel.r>pixel.b*2)dots++;
                return dots>=3;
            }finally{Destroy(patch);}
        }
        internal IEnumerator ReviewNajinHunt(Action<string> save){
            HuntReviewOK=false;
            aiStopped=false;
            if(!MatchLive||!SoloMission||!player.rideTest||!Alive(0)||player.Car||player.Bicycle||
                objectives.Count==0||Rules.friendlyFire||BattleRules.Has("--match-natural")){
                Debug.LogError("MATCH HUNT needs a fresh Najin deployment on foot with friendly fire off");
                yield break;
            }
            ValleyCharacterDemo bear=null,rabbit=null;
            int live=0;bool relations=true;
            for(int i=1;i<=Rules.Players;i++){
                var n=Actor(i);
                if(!Alive(i)||!n)continue;
                live++;
                relations&=!player.Allied(n)&&player.CanHit(null,n)&&Enemies(n,null)&&MatchCanHit(n,null)&&MapUnit(n);
                for(int j=1;j<i;j++)if(Alive(j)){
                    var other=Actor(j);
                    relations&=Enemies(other,n)==(members[i].team!=members[j].team);
                }
                if(!n.ReviewObserver||!n.MayClimb||n.FloorActive)continue;
                if(n.Rabbit)rabbit??=n;else bear??=n;
            }
            if(!bear||!rabbit||!relations||!Enemies(bear,rabbit)){
                Debug.LogError($"MATCH HUNT missing opponents live={live} bear={bear!=null} rabbit={rabbit!=null} relations={relations}");
                yield break;
            }
            var start=player.transform.position;
            float yaw=player.transform.eulerAngles.y;
            var local=members[0];
            int kills=local.frags,beforeBear=bearKills,beforeRabbit=rabbitKills;
            bool stopped=aiStopped,opened=OpenSurvey;
            bool rounds=BattleRules.Has("--hunt-rounds");
            var controls=player.rideControls;
            int secondary=player.gadgets[1];
            int labels=0,radar=0,atlas=0;
            var centers=new Vector2[2];
            bool printed=true;
            var eof=new WaitForEndOfFrame();
            void Marker(Transform unit,string label,bool red,Rect rect){
                if(label.StartsWith("ALLY",StringComparison.Ordinal))labels++;
                if(!red)return;
                int mask=unit==bear.transform?1:unit==rabbit.transform?2:0;
                if(mask!=0)centers[mask-1]=rect.center;
                if(label=="HUNT MAP")atlas|=mask;
                if(label=="HUNT RADAR")radar|=mask;
            }
            FriendlyOrder a=null,b=null;
            bool Place(Vector3 at,Vector3 axis,out Vector3 left,out Vector3 right){
                var delta=Vector3.Cross(Vector3.up,axis)*3.65f;
                left=right=default;
                if(Restricted(at,true)||Restricted(at,false)||
                    !RangePad(at+axis*5.35f-delta,bear.Opposition,out left)||
                    !RangePad(at+axis*5.35f+delta,rabbit.Opposition,out right))return false;
                bool Clear(Vector3 p){
                    var ray=p-at;float dist=ray.magnitude;
                    return Mathf.Abs(ray.y)<.55f&&!ClosedToControl(at+Vector3.up,p+Vector3.up)&&
                        !bear.CanopyBlocked(at+Vector3.up,p+Vector3.up)&&
                        !Physics.SphereCast(at+Vector3.up*.75f,.16f,ray/dist,out _,dist,
                           Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                }
                return Clear(left)&&Clear(right);
            }
            try{
                aiStopped=true;
                Vector3 spot=default,face=default,left=default,right=default;
                bool found=false;
                for(int i=0;i<120*objectives.Count&&!found;i++){
                    if(!OpenRange(bear,11,i,out spot,out var to))continue;
                    face=Vector3.ProjectOnPlane(to-spot,Vector3.up).normalized;
                    found=Place(spot,face,out left,out right);
                }
                if(!found){Debug.LogError("MATCH HUNT no clear lane");yield break;}
                player.Warp(spot,Quaternion.LookRotation(face).eulerAngles.y,3);
                local.lastPosition=spot;
                a=new FriendlyOrder(bear,Member(bear),left,Vector3.ProjectOnPlane(spot-left,Vector3.up).normalized,roundTime);
                b=new FriendlyOrder(rabbit,Member(rabbit),right,Vector3.ProjectOnPlane(spot-right,Vector3.up).normalized,roundTime);
                Physics.SyncTransforms();
                ReviewHudDraw+=Marker;
                yield return null;
                bool bearSaw=bear.ReviewAcquired(),rabbitSaw=rabbit.ReviewAcquired();
                yield return new WaitForSeconds(.55f);
                bool bearReady=bear.ReviewTrigger(),rabbitReady=rabbit.ReviewTrigger();
                yield return eof;save?.Invoke("03-Hunt");
                if(save!=null)printed=RedInk(centers[0])&&RedInk(centers[1]);
                OpenSurvey=true;
                yield return null;yield return eof;save?.Invoke("03-HuntMap");
                if(save!=null){
                    printed&=RedInk(centers[0])&&RedInk(centers[1]);
                    int red=0;
                    for(int i=0;i<enemyCount;i++)if(RedInk(enemyDots[i].center))red++;
                    printed&=enemyCount==live&&red==live;
                    Debug.Log($"MATCH HUNT ATLAS live={live} plotted={enemyCount} red={red} pass={printed}");
                }
                OpenSurvey=false;
                ReviewHudDraw-=Marker;
                int hp=player.Health;
                player.TakeToyHit(1,bear);bool received=player.Health==hp-1&&local.lastDamager==Member(bear).index;
                player.TakeToyHit(1,rabbit);received&=player.Health==hp-2&&local.lastDamager==Member(rabbit).index;
                int points=local.points,credits=player.CombatScore;
                int TeamFrags(){int sum=0;foreach(var side in sides)sum+=side.kills;return sum;}
                int total=TeamFrags();
                bool Hit(ValleyCharacterDemo n){
                    if(!player.CanHit(null,n))return false;
                    for(int k=0;k<2;k++)player.ProjectileContact(n,n.Position+Vector3.up*.82f,(n.Position-spot).normalized,1,null,true,null,26);
                    return n.Health==0&&Member(n).lastDamager==0;
                }
                bool one=false,two=false;
                if(rounds){
                    player.gadgets[1]=20;
                    yield return HuntShots(bear,"Bear",save,result=>one=result);
                }else one=Hit(bear);
                yield return null;yield return eof;
                one&=local.frags==kills+1&&bearKills==beforeBear+1&&rabbitKills==beforeRabbit;
                if(rounds)yield return HuntShots(rabbit,"Rabbit",save,result=>two=result);
                else two=Hit(rabbit);
                yield return null;yield return new WaitForSeconds(.3f);
                yield return eof;save?.Invoke("03-HuntScore");
                bool paid=local.points-points==2*Rules.killPoints&&player.CombatScore-credits==2*Rules.killPoints;
                bool clean=TeamFrags()==total&&inPost[0]<0&&local.frags==kills+2&&
                    rabbitKills==beforeRabbit+1&&bearKills==beforeBear+1;
                bool pins=printed&&labels==0&&(save==null||radar==3&&atlas==3);
                HuntReviewOK=relations&&pins&&bearSaw&&rabbitSaw&&bearReady&&rabbitReady&&received&&one&&two&&paid&&clean;
                Debug.Log($"MATCH HUNT live={live} hostile={relations} labels={labels} radar={radar} atlas={atlas} redPixels={printed} seen={bearSaw}/{rabbitSaw} aim={bearReady}/{rabbitReady} received={received} bear={one} rabbit={two} paid={paid} neutral={clean} kills={local.frags} pass={HuntReviewOK}");
            }finally{
                ReviewHudDraw-=Marker;
                player.rideControls=controls;
                player.gadgets[1]=secondary;
                OpenSurvey=opened;
                a?.Restore();b?.Restore();
                player.Warp(start-Vector3.up*.025f,yaw);
                local.lastPosition=start;
                aiStopped=stopped;
                Physics.SyncTransforms();
            }
            if(HuntReviewOK&&BattleRules.Has("--hunt-respawn"))yield return HuntReturn(save);
        }

        // Optional pass through the standard draw / sight / fire inputs and
        // projectile collisions. Don't inject contact, health or score here.
        IEnumerator HuntShots(ValleyCharacterDemo target,string label,Action<string> save,Action<bool> report){
            const int gun=20;
            var gear=player.Equipment;
            var eye=player.view;
            var seat=Member(target);
            int shots=members[0].shots,hits=members[0].hits,hp=target.Health;
            float until=Time.realtimeSinceStartup+12;
            if(gear.Selected!=gun||!gear.Visible){
                player.rideControls=new ValleyPlayer.Controls{slot=gun};
                yield return null;player.rideControls=default;
            }
            while((gear.Selected!=gun||gear.Draw<.99f||gear.Busy)&&Time.realtimeSinceStartup<until)yield return null;
            if(gear.Selected!=gun||gear.Draw<.99f||gear.Busy){
                Debug.LogError($"MATCH HUNT SHOTS {label} draw blocked slot={gear.Selected} draw={gear.Draw} busy={gear.Busy}");yield break;
            }
            if(!gear.Aiming){
                player.rideControls=new ValleyPlayer.Controls{aim=true};
                yield return null;player.rideControls=default;
            }
            while(gear.Aim<.995f&&Time.realtimeSinceStartup<until)yield return null;
            var camera=eye.transform;
            Vector3 Target()=>target.Position+Vector3.up*.80f;
            Vector2 Error(){
                var d=camera.InverseTransformDirection(Target()-camera.position);
                return new Vector2(Mathf.Atan2(d.x,d.z),Mathf.Atan2(d.y,d.z))*Mathf.Rad2Deg;
            }
            float rear=-1,front=-1,gap=-1;
            bool clear=false;
            for(int k=0;k<7&&target.Health>0&&gear.Aim>.99f;k++){
                for(int step=0;step<24;step++){
                    var drift=Error();
                    if(drift.sqrMagnitude<.0025f&&step>=4)break;
                    float gain=Mathf.Max(.1f,player.mouseGain)*Mathf.Lerp(1,.71f,gear.Aim);
                    player.rideControls=new ValleyPlayer.Controls{look=new Vector2(drift.x/2.14f,drift.y/2.07f)/gain};
                    yield return null;player.rideControls=default;
                }
                if(k==0){
                    yield return new WaitForEndOfFrame();
                    var prop=gear.eagle;
                    var marks=prop.OpticalMarks;
                    Vector2 Offset(Vector3 mark)=>Vector2.Scale((Vector2)eye.WorldToViewportPoint(prop.root.TransformPoint(mark))-Vector2.one*.5f,new Vector2(eye.pixelWidth,eye.pixelHeight));
                    var a=Offset(marks.rear);var b=Offset(marks.front);
                    rear=a.magnitude;front=b.magnitude;gap=(a-b).magnitude;
                    clear=!gear.ShowReticle&&prop.OpticalTrimVisible&&Mathf.Max(rear,front)<=2&&gap<=2;
                    save?.Invoke("03-HuntADS-"+label);
                    yield return null;
                }
                player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                yield return null;player.rideControls=default;
                yield return new WaitForSeconds(.44f);
            }
            shots=members[0].shots-shots;hits=members[0].hits-hits;
            bool fired=clear&&shots>0&&hits>0&&hp>0&&target.Health==0&&seat.lastDamager==0;
            Debug.Log($"MATCH HUNT SHOTS {label} id={gun} aim={gear.Aim:F3} rearPx={rear:F2} frontPx={front:F2} gapPx={gap:F2} fired={shots} hits={hits} hp={hp}/{target.Health} source={seat.lastDamager} pass={fired}");
            report(fired);
        }

        IEnumerator HuntReturn(Action<string> save){
            HuntReviewOK=false;
            var local=members[0];
            BattleMember foe=null;
            for(int i=1;i<=Rules.Players;i++){
                if(members[i].team==PlayerTeam&&Alive(i)&&Actor(i)){foe=members[i];break;}
            }
            if(foe==null)yield break;
            int frags=local.frags,losses=local.deaths,life=local.deployments,prior=foe.frags;
            var bank=sides[PlayerTeam];
            int previous=bank.deaths;
            bool stopped=aiStopped,paused=skipCapture;
            try{
                aiStopped=skipCapture=true;
                player.TakeToyHit(1000,Actor(foe.index));
                float until=Time.realtimeSinceStartup+65;
                while(!MatchEnded&&(stage!=Stage.Selecting||!CanDeploy(local))&&Time.realtimeSinceStartup<until)
                    yield return null;
                bool counted=foe.frags==prior+1&&local.deaths==losses+1&&bank.deaths==previous;
                if(!local.dead||stage!=Stage.Selecting||!CanDeploy(local)){
                    Debug.LogError($"MATCH HUNT RETURN blocked stage={stage} deaths={local.deaths} counted={counted}");
                    yield break;
                }
                int expected=0,plotted=0,red=0;
                bool checkMap=true;
                if(save!=null){
                    var positions=new Vector2[ValleyPlayer.PatrolCapacity];
                    void Track(Transform unit,string label,bool hostile,Rect dot){
                        if(hostile&&label=="HUNT DEPLOY")positions[plotted++]=dot.center;
                    }
                    ReviewHudDraw+=Track;
                    try{yield return new WaitForEndOfFrame();}
                    finally{ReviewHudDraw-=Track;}
                    save("03-HuntReturn");
                    for(int i=1;i<=Rules.Players;i++)if(Alive(i))expected++;
                    for(int i=0;i<plotted;i++)if(RedInk(positions[i]))red++;
                    checkMap=plotted==expected&&red==plotted&&expected>0;
                    Debug.Log($"MATCH HUNT DEPLOY live={expected} plotted={plotted} red={red} pass={checkMap}");
                }else yield return new WaitForEndOfFrame();
                if(!SelectDeployment(Home,"foot")||!ProbeLanding())yield break;
                until=Time.realtimeSinceStartup+60;
                while(Active&&!MatchEnded&&Time.realtimeSinceStartup<until)yield return null;
                bool dropped=!Active&&VerifyLanding()&&local.deployments==life+1&&Alive(0);
                player.EndPhone(false);
                yield return null;yield return new WaitForEndOfFrame();save?.Invoke("03-HuntAgain");
                HuntReviewOK=checkMap&&counted&&dropped&&local.frags==frags&&bearKills+rabbitKills==frags&&
                    SoloMission&&!player.Allied(Actor(foe.index));
                Debug.Log($"MATCH HUNT RETURN counted={counted} dropped={dropped} retained={local.frags}/{frags} life={local.deployments} pass={HuntReviewOK}");
            }finally{aiStopped=stopped;skipCapture=paused;}
        }
    }
}
