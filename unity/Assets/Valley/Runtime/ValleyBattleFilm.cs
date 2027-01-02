using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyForest {
        // Use nearby recipe crowns as soft obstacles. Leaves are GPU instances
        // without colliders, so the normal lens sweep only sees trunk geometry.
        internal int GatherEndCrowns(Vector3 centre,Vector4[] crowns){
            int n=0;
            foreach(var stand in stands){
                if(stand.bounds.SqrDistance(centre)>18*18)continue;
                foreach(int i in stand.indices){
                    var t=recipe[i];
                    var root=new Vector3(t.x,t.y,-t.z);
                    if((root-centre).sqrMagnitude>18*18||Down(t))continue;
                    crowns[n++]=new Vector4(t.x,t.y+t.height*.74f,-t.z,
                        Mathf.Clamp(t.height*t.width*.76f,.85f,6));
                    if(n==crowns.Length)return n;
                }
            }
            return n;
        }
    }
    public sealed partial class ValleyStrategicView {
        Vector3 filmStart,filmAnchor,filmThird,filmClear,filmVista;
        Quaternion filmAim,filmDown;
        float filmTime,filmFov,filmBlack,filmAspect,filmFloor,filmCeiling;
        bool filmOpen,filmSignal,filmCut,filmOverhead,filmWasThird,roomPull;
        Vector3 roomLens;
        float CutAt=>roomPull?.355f:.208f;
        DateTime finishedAt;
        readonly Transform[] endHold=new Transform[3];
        readonly Pose[] endPose=new Pose[3];
        Vector3 endPivot;
        void PrepareLowering(){
            var gear=player.Equipment;
            var hands=player.hands;
            if(filmOverhead||player.Rewinding||player.Health<=0||player.Car||player.Bicycle||
                player.Swimming||player.PhoneActive||gear==null||!gear.Visible||!gear.OwnsSelection||
                hands==null||hands.CurrentRight==null||!hands.CurrentRight.GripLocked||!hands.CurrentRight.ContactActive)return;
            endHold[0]=gear.PresentationRoot;
            endHold[1]=hands.CurrentRight.frame;
            var left=hands.CurrentLeft;
            endHold[2]=left!=null&&left.ContactActive?left.frame:null;
            for(int i=0;i<endHold.Length;i++)if(endHold[i])
                endPose[i]=new Pose(endHold[i].position,endHold[i].rotation);
            endPivot=hands.CurrentRight.PalmContact-(filmAim*Vector3.forward)*.15f;
        }
        void LowerGear(){
            if(!endHold[0])return;
            float blend=Smooth(filmTime/1.14f);
            float angle=player.Prone?6:player.Equipment.FlagSelected?14:24;
            var turn=Quaternion.AngleAxis(angle*blend,filmAim*Vector3.right);
            var settle=Vector3.down*(blend*(player.Prone?.016f:.102f));
            // Absolute poses prevent drift when the third-person solver rescales the grip.
            for(int i=0;i<endHold.Length;i++)if(endHold[i])
                endHold[i].SetPositionAndRotation(endPivot+settle+turn*(endPose[i].position-endPivot),turn*endPose[i].rotation);
            player.hands.CurrentRight?.FollowPropAtEnd();
            player.hands.CurrentLeft?.FollowPropAtEnd();
        }
        AudioSource deckStop;
        readonly List<(AudioSource source,float gain)> combatBus=new(48);
        readonly RaycastHit[] filmHits=new RaycastHit[24];
        internal float HudOpacity=>MatchEnded?1-Smooth(filmTime/.86f):debugMatch&&!MapPaused?0:1;
        internal float FilmTime=>filmTime;
        internal string Outcome=>cause==BattleCause.Withdrawn?"MATCH ABORTED":
            SoloMission?NajinOutcome:
            victor<0?"DRAW":victor==PlayerTeam?"VICTORY":
            Rules.mode==BattleKind.MultiFaction&&sides[PlayerTeam].outOfPlay?"TEAM ELIMINATED":"DEFEAT";
        internal string MatchReason=>cause switch {
            BattleCause.TargetScore=>"TARGET SCORE",BattleCause.FinalObjective=>"OBJECTIVE SECURED",
            BattleCause.TimeLimit=>"TIME LIMIT",BattleCause.Tickets=>"TICKETS EXHAUSTED",
            BattleCause.LastSurvivor=>"LAST STANDING",BattleCause.Sector=>"FINAL SECTOR",
            BattleCause.TerritoryHeld=>"TERRITORY HELD",BattleCause.Withdrawn=>"WITHDRAWAL",
            _=>cause.ToString().ToUpperInvariant()
        };
        void ResetPresentation(){
            foreach(var pair in combatBus)if(pair.source)pair.source.volume=pair.gain;
            combatBus.Clear();
            Array.Clear(endHold,0,endHold.Length);
            filmTime=filmBlack=0;filmOpen=filmSignal=filmOverhead=filmCut=roomPull=false;
            ResetBoard();
        }
        internal void Finish(int team,BattleCause reason){
            if(!Managed||resultLocked||members==null)return;
            if(deskPreview!=PreviewMode.Off)DeskCamera(0);
            double start=Time.realtimeSinceStartupAsDouble;
            victor=team>=0&&team<sides.Length?team:-1;
            cause=reason;resultLocked=true;debugMatch=false;State=BattlePhase.MatchEnd;
            if(ValleyCitadel.Live)ValleyCitadel.Site.Horizon?.Stop();
            timeline?.Observe(true); // Include commands that end the round between simulation ticks.
            finishedAt=ValleyRoundClock.Now;
            filmOverhead=Active||!player.view.enabled;
            var src=filmOverhead?strategic:player.view;
            filmStart=src.transform.position;
            filmAim=src.transform.rotation;
            filmFov=src.fieldOfView;
            filmAnchor=player.transform.position+Vector3.up*.84f;
            filmWasThird=player.GetComponent<ValleyYunmi>()?.ThirdPerson==true;
            PrepareLowering();
            if(player.PhoneActive)player.EndPhone(false);
            MapPaused=false;
            AudioListener.pause=false;Time.timeScale=1;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=false;
            double input=Time.realtimeSinceStartupAsDouble;
            foreach(var source in player.sound.GetComponentsInChildren<AudioSource>(true)){
                if(source.name is "Toy effects" or "Toy feeder motor" or "Toy booster motor" or "Blast sound"
                    or "Impact sound" or "Impact detail sound" or "Debris sound" or "Ground contact" or "Najin breathing"
                    or "Original camcorder rewind recording" or "Resupply recordings")combatBus.Add((source,source.volume));
            }
            double audioScan=Time.realtimeSinceStartupAsDouble;
            SnapshotUnits();
            double snapshot=Time.realtimeSinceStartupAsDouble;
            PlanVista();
            double vista=Time.realtimeSinceStartupAsDouble;
            PlanExit();
            BeginLensReview();
            double exit=Time.realtimeSinceStartupAsDouble;
            FinalLedger();
            if(ReviewMatch){
                double end=Time.realtimeSinceStartupAsDouble;
                Debug.Log($"MATCH END COST frame={Time.frameCount} total={(end-start)*1000:F3} controls={(input-start)*1000:F3} audio={(audioScan-input)*1000:F3} units={(snapshot-audioScan)*1000:F3} vista={(vista-snapshot)*1000:F3} exit={(exit-vista)*1000:F3} ledger={(end-exit)*1000:F3} sources={combatBus.Count} jitOrEntry={(ledgerEntry-exit)*1000:F3} calendar={(ledgerDate-ledgerEntry)*1000:F3} rank={(ledgerOrder-ledgerDate)*1000:F3} awards={(ledgerAwards-ledgerOrder)*1000:F3} summary={(ledgerSummary-ledgerAwards)*1000:F3} prefs={(end-ledgerSummary)*1000:F3}");
            }
            Debug.Log($"MATCH end mode={Rules.mode} result={Outcome} winner={victor} cause={reason} time={roundTime:F1}"+
                $" deaths={members[0].deaths} score={members[0].points} origin={filmStart} cut={filmCut} vista={filmVista} terrain={filmFloor:F1}..{filmCeiling:F1}");
            if(!Rules.cinema)filmTime=Rules.movieSeconds+3.55f;
        }
        bool BlockedLens(Vector3 a,Vector3 b){
            var d=b-a;
            if(d.sqrMagnitude<.0001f)return false;
            int count=Physics.SphereCastNonAlloc(a,.16f,d.normalized,filmHits,d.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var t=filmHits[i].collider.transform;
                if(!t.IsChildOf(player.transform)&&!t.IsChildOf(player.view.transform))return true;
            }
            return count==filmHits.Length;
        }
        readonly Collider[] filmColliders=new Collider[24];
        bool LensInside(Vector3 point){
            int n=Physics.OverlapSphereNonAlloc(point,.14f,filmColliders,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var t=filmColliders[i].transform;
                if(!t.IsChildOf(player.transform)&&!t.IsChildOf(player.view.transform))return true;
            }
            return n==filmColliders.Length;
        }
        // Probe all three segments of the *actual* motion. Even a clear vertical
        // exit can be interrupted by the next ridge on the way to the map centre.
        bool ClearAscent(){
            if(LensInside(filmThird)||BlockedLens(filmThird,filmClear))return false;
            if(!BlockedLens(filmClear,filmVista))return true;
            var above=new Vector3(filmThird.x,Mathf.Max(filmThird.y+20,filmCeiling+6),filmThird.z);
            if(BlockedLens(filmThird,above)||BlockedLens(above,filmVista))return false;
            filmClear=above;return true;
        }
        readonly Vector4[] endCrowns=new Vector4[96];
        int crownCount;
        float VisibleFoliage(){
            float overlap=CanopyLoss(filmThird,filmClear)+CanopyLoss(filmStart,filmThird)+
                2*CanopyLoss(filmAnchor,filmThird);
            for(int k=0;k<crownCount;k++){
                var t=endCrowns[k];
                float radius=t.w+1.45f;
                if(t.y+radius<filmThird.y||t.y-radius>filmClear.y)continue;
                var path=Vector3.Lerp(filmThird,filmClear,Mathf.InverseLerp(filmThird.y,filmClear.y,t.y));
                float x=path.x-t.x,z=path.z-t.z;
                overlap+=Mathf.Max(0,1-(x*x+z*z)/(radius*radius));
            }
            return overlap;
        }
        // A blocked ascent need not discard the close third-person shot.
        // Use only an unobstructed in-room segment. The jump across the roof
        // is masked later and never interpolated through a closed ceiling.
        bool PlanRoomLens(Vector3 forward){
            if(filmOverhead||player.Car||player.Bicycle||player.Health<=0||LensInside(filmStart))return false;
            for(int radius=0;radius<2;radius++)for(int i=0;i<7;i++){
                float yaw=(i%2==0?1:-1)*((i+1)/2)*26;
                var back=-(Quaternion.Euler(0,yaw,0)*forward);
                var candidate=filmAnchor+back*(radius==0?2.15f:1.48f)+Vector3.up*(radius==0?.72f:.46f);
                if((candidate-filmStart).sqrMagnitude<.16f||LensInside(candidate)||
                    BlockedLens(filmStart,candidate)||BlockedLens(filmAnchor,candidate)||
                    BlockedLens(filmAnchor-Vector3.up*.63f,candidate))continue;
                roomLens=candidate;return true;
            }
            return false;
        }
        void PlanExit(){
            filmCut=roomPull=false;
            crownCount=0;
            if(filmOverhead){
                filmThird=filmClear=filmStart;
                if(ClearAscent())return;
            }
            var forward=Vector3.ProjectOnPlane(filmAim*Vector3.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.1f)forward=layout.North;
            var forest=filmOverhead?null:FindAnyObjectByType<ValleyForest>();
            if(forest)crownCount=forest.GatherEndCrowns(filmAnchor,endCrowns);
            float lowest=float.PositiveInfinity;
            Vector3 bestThird=default,bestClear=default;
            bool indoors=!filmOverhead&&ValleyBlock.Active&&player&&
                ValleyTower.TryLocate(player.transform.position,out _,out _,out _);
            if(!filmOverhead&&!indoors&&!LensInside(filmStart))for(int i=0;i<9;i++){
                float yaw=(i%2==0?1:-1)*((i+1)/2)*28;
                var behind=-(Quaternion.Euler(0,yaw,0)*forward);
                filmThird=filmStart+behind*(player.Car?6:3.2f)+Vector3.up*(player.Car?2.9f:1.75f);
                filmClear=filmThird+Vector3.up*18+behind*3;
                float cost=VisibleFoliage()+Mathf.Abs(yaw)*.004f;
                if(cost>=lowest||BlockedLens(filmStart,filmThird)||BlockedLens(filmAnchor,filmThird)||!ClearAscent())continue;
                if(cost<.015f)return;
                lowest=cost;bestThird=filmThird;bestClear=filmClear;
            }
            if(!float.IsInfinity(lowest)){filmThird=bestThird;filmClear=bestClear;return;}
            // Fade through a closed cabin or ceiling. Find the roof over the
            // current lens when spectating, not the absent player's old location.
            filmCut=true;
            roomPull=PlanRoomLens(forward);
            var origin=filmOverhead?filmStart:filmAnchor;
            // Close spectator cameras can look almost straight down between
            // roofs. After a covered transition the old 3 m offset filled
            // the frame with a single slab. Reveal the same street in context.
            // In the estates the roof is a full block long. A camera three
            // metres above a high storey shows nothing but its waterproofing.
            // Cut to a corner view above the roofline, retaining the street
            // and facing the active part of the block as the camera rises.
            bool block=ValleyBlock.Active&&!filmOverhead;
            float standOff=block?34:filmOverhead?15:roomPull?8:3;
            var outward=block?Quaternion.AngleAxis(27,Vector3.up)*layout.North:forward;
            var top=origin-outward*standOff;
            top.y=Mathf.Max(filmCeiling+64,origin.y+256);
            float height=origin.y;
            if(Physics.Raycast(top,Vector3.down,out var hit,top.y-origin.y+4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                height=Mathf.Max(height,hit.point.y);
            float reveal=block?Mathf.Max(height,filmCeiling)+24f:height+(filmOverhead?19f:roomPull?11f:3.2f);
            filmThird=new Vector3(top.x,reveal,top.z);
            filmClear=filmThird+Vector3.up*20;
            if(!ClearAscent()){
                filmThird.y=Mathf.Max(top.y,filmCeiling+12);
                filmClear=filmThird;
            }
        }
        void PlanVista(){
            var nw=layout.northWest;
            var se=layout.southEast;
            filmFloor=float.PositiveInfinity;filmCeiling=float.NegativeInfinity;
            foreach(var entry in byLabel.Values){
                var pixel=layout.Pixel(entry.point);nw=Vector2.Min(nw,pixel);se=Vector2.Max(se,pixel);
                filmFloor=Mathf.Min(filmFloor,entry.point.y);filmCeiling=Mathf.Max(filmCeiling,entry.point.y);
            }
            if(ValleyBlock.Active)foreach(var a in ValleyTower.All){
                filmFloor=Mathf.Min(filmFloor,a.zero.y);
                filmCeiling=Mathf.Max(filmCeiling,a.zero.y+a.rise*(a.top-a.first+1)+2);
            }
            for(int y=0;y<=10;y++)for(int x=0;x<=10;x++){
                var pixel=new Vector2(Mathf.Lerp(nw.x,se.x,x*.1f),Mathf.Lerp(nw.y,se.y,y*.1f));
                var a=layout.World(pixel)+Vector3.up*480;
                if(!Physics.Raycast(a,Vector3.down,out var floor,1024,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                filmCeiling=Mathf.Max(filmCeiling,floor.point.y);filmFloor=Mathf.Min(filmFloor,floor.point.y);
            }
            var span=(se-nw)*layout.metresPerPixel;
            filmAspect=Mathf.Max(.25f,Screen.width/(float)Mathf.Max(1,Screen.height));
            float extent=Mathf.Max(span.y,span.x/filmAspect);
            float up=extent*.59f/Mathf.Tan(27*Mathf.Deg2Rad)+filmCeiling;
            filmVista=layout.World((se+nw)*.5f)+Vector3.up*up;
            filmDown=Quaternion.LookRotation(Vector3.down,layout.North);
            strategic.farClipPlane=Mathf.Max(strategic.farClipPlane,(up-filmFloor+span.magnitude)*1.35f);
        }
        void TakeLens(){
            if(filmOpen)return;
            filmOpen=true;
            if(!filmOverhead){
                if(player.TryGetComponent<ValleyYunmi>(out var avatar))avatar.ThirdPerson=true;
                strategic.rect=player.view.rect;
                strategic.enabled=true;player.view.enabled=false;
                if(playerListener){playerListener.enabled=false;strategicListener.enabled=true;}
                if(!ownsFog){ownsFog=true;groundFog=RenderSettings.fogDensity;}
            }
            State=BattlePhase.EndCinematic;
        }
        void PositionFilm(float p,bool preview){
            float pull=Smooth((p-.13f)/.165f);
            float rise=Smooth((p-.295f)/.247f);
            float cruise=Smooth((p-.542f)/.458f);
            float open=Smooth((p-.15f)/.34f);
            float cutAt=CutAt;
            bool roomBeat=roomPull&&p<cutAt;
            if(roomPull){
                pull=Smooth((p-.13f)/.136f);
                rise=Smooth((p-cutAt)/(.542f-cutAt));
            }
            filmBlack=filmCut?1-Smooth((Mathf.Abs(p-cutAt)-.011f)/.043f):0;
            var point=filmOverhead&&!filmCut?
                Vector3.Lerp(Vector3.Lerp(filmStart,filmClear,Smooth((p-.14f)/.402f)),filmVista,
                    filmClear==filmStart?Smooth((p-.14f)/.86f):cruise):
                Vector3.Lerp(Vector3.Lerp(filmCut?(p<cutAt?filmStart:filmThird):Vector3.Lerp(filmStart,filmThird,pull),
                    filmClear,rise),filmVista,cruise);
            if(roomBeat)point=Vector3.Lerp(filmStart,roomLens,pull);
            if(!preview){
                if(!filmOpen&&(filmOverhead||!filmCut||roomBeat||p>=cutAt))TakeLens();
                if(!filmOpen)return;
            }else if(filmCut&&!roomBeat&&p<cutAt){
                // A covered cut waits in the original lens until its masked frame.
                strategic.transform.SetPositionAndRotation(filmStart,filmAim);
                strategic.fieldOfView=filmFov;
                strategic.nearClipPlane=player.view.nearClipPlane;
                strategic.rect=player.view.rect;
                ApplyFog();
                return;
            }
            if(!filmOverhead){
                var source=player.view.rect;
                strategic.rect=new Rect(source.x*(1-open),source.y*(1-open),Mathf.Lerp(source.width,1,open),Mathf.Lerp(source.height,1,open));
            }
            if(!preview)CheckLensReview(point,p);
            var third=filmOverhead?filmAim:Quaternion.LookRotation(filmAnchor-filmThird,Vector3.up);
            if(filmOverhead&&filmCut&&p>=CutAt)
                third=Quaternion.LookRotation(filmStart-filmThird,Vector3.up);
            var look=filmOverhead?Quaternion.Slerp(third,filmDown,Smooth((p-.14f)/.75f)):
                Quaternion.Slerp(Quaternion.Slerp(filmAim,third,filmCut?1:pull),filmDown,Smooth((p-.275f)/.52f));
            if(roomBeat)look=Quaternion.Slerp(filmAim,Quaternion.LookRotation(filmAnchor-roomLens,Vector3.up),pull);
            strategic.transform.SetPositionAndRotation(point,look);
            // Clear scope magnification at the shoulder, or under the black
            // frame when no in-room pull is safe.
            strategic.fieldOfView=Mathf.Lerp(filmFov,54,roomPull?pull:filmCut&&!filmOverhead?1:Smooth((p-.13f)/.4f));
            float clip=Mathf.Lerp(.065f,1.6f,cruise);
            if(!filmOverhead&&crownCount!=0){
                float climb=point.y-filmAnchor.y;
                clip=Mathf.Max(clip,2.3f*Smooth((climb-3)/7)*(1-Smooth((climb-17)/14)));
            }
            strategic.nearClipPlane=clip;
            ApplyFog();
        }
        void AdvanceFilm(float delta){
            if(State==BattlePhase.Scoreboard||State==BattlePhase.Intermission)return;
            float dt=Mathf.Min(.075f,delta);
            filmTime+=dt;
            StopFleet(dt);
            if(filmTime<2.5f){
                float fade=1-Smooth(filmTime/1.85f);
                foreach(var pair in combatBus)if(pair.source)pair.source.volume=pair.gain*fade;
            }
            LowerGear();
            float duration=Rules.movieSeconds;
            float p=filmTime/duration;
            if(p<.13f)return;
            if(Input.GetKeyDown(KeyCode.Space)&&p>.29f&&!BattleRules.Audit){
                filmTime=duration+3.48f;p=filmTime/duration;
            }
            PositionFilm(p,false);
            if(!filmOpen)return;
            if(!filmSignal&&filmTime>=duration+3.5f){
                filmSignal=true;
                // The normal toy effects channel has already faded by the time the deck stops.
                if(player.sound){
                    var click=player.sound.ActionClip("Press");
                    if(click){
                        if(!deckStop){
                            deckStop=strategic.gameObject.AddComponent<AudioSource>();
                            deckStop.playOnAwake=false;deckStop.spatialBlend=0;
                        }
                        deckStop.pitch=.89f;
                        deckStop.PlayOneShot(click,.46f);
                    }
                }
                Debug.Log($"MATCH STOP mode={Rules.mode} t={roundTime:F1} calendar={finishedAt.Year:0000}-{finishedAt.Month:00}-{finishedAt.Day:00} {finishedAt.Hour:00}:{finishedAt.Minute:00}:{finishedAt.Second:00}");
            }
            if(filmTime>=duration+4.65f){
                State=BattlePhase.Scoreboard;
                if(pendingBattleSave){pendingBattleSave=false;PlayerPrefs.Save();}
                Cursor.visible=true;Cursor.lockState=CursorLockMode.None;
                Debug.Log("MATCH board "+Outcome);
            }
        }
    }
}
