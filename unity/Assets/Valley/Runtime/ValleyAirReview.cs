using UnityEngine;
using System.Collections;
using System;

namespace ValleyCamcorder
{
    // Only --match-review --air-review can drive this recorder.
    public sealed partial class ValleyStrategicView
    {
        internal bool OutsideReview;
        bool airPass,airDetailed;
        int airChecks;
        Action<string> airShot;
        static WaitForEndOfFrame tail=>new WaitForEndOfFrame();
        void VerifyAir(bool state,string title,string facts=""){
            airPass&=state;airChecks++;
            Debug.Log($"AIR CHECK {title} pass={state} t={roundTime:F2} {facts}");
        }
        IEnumerator Photo(string name){
            if(airShot==null)yield break;
            yield return tail;
            airShot("Air-"+name);
        }
        IEnumerator See(Airship s,string name,Vector3 eye,Vector3 focus,float lens=43){
            if(airShot==null||s==null||s.gone)yield break;
            var view=strategic&&strategic.enabled?strategic:player.view;
            var original=view.transform.localPosition;
            var turn=view.transform.localRotation;
            float prior=view.fieldOfView,near=view.nearClipPlane;
            // A temporary exterior photograph must not carry the first
            // person weapon and arm renderers out in front of the lens.
            var hidden=new System.Collections.Generic.List<Renderer>();
            void HideRig(Transform t){
                if(!t)return;
                foreach(var mesh in t.GetComponentsInChildren<Renderer>(true)){
                    if(mesh.forceRenderingOff)continue;
                    hidden.Add(mesh);mesh.forceRenderingOff=true;
                }
            }
            if(view==player.view){
                HideRig(player.Equipment.PresentationRoot);
                HideRig(player.hands.CurrentLeft.frame);HideRig(player.hands.CurrentRight.frame);
            }
            void Pose(UnityEngine.Rendering.ScriptableRenderContext context,Camera rendering){
                if(rendering!=view||s.gone)return;
                var at=s.Point(eye);
                view.fieldOfView=lens;view.nearClipPlane=.042f;
                view.transform.SetPositionAndRotation(at,Quaternion.LookRotation(s.Point(focus)-at));
            }
            OutsideReview=true;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=Pose;
            try{
                for(int i=0;i<2&&!s.gone;i++)yield return tail;
                if(!s.gone)airShot("Air-"+name);
            }finally{
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=Pose;
                foreach(var mesh in hidden)if(mesh)mesh.forceRenderingOff=false;
                view.transform.SetLocalPositionAndRotation(original,turn);
                view.fieldOfView=prior;view.nearClipPlane=near;
                OutsideReview=false;
                if(player.FlightView)player.ShowAirLens();
            }
            yield return null;
        }
        IEnumerator WaitAir(Func<bool> done,float limit){
            float time=Time.realtimeSinceStartup;
            while(!done()&&Time.realtimeSinceStartup-time<limit&&!MatchEnded)yield return null;
        }
        internal IEnumerator CheckAir(string kind,string home,Action<string> snapshot){
            airPass=true;airChecks=0;airShot=snapshot;airDetailed=!BattleRules.Has("--match-no-images");
            bool watch=kind is "fleet" or "relief" or "ten";
            if(watch){
                VerifyAir(SelectDeployment(home,"foot"),"observe");
            }else{
                bool opened;
                if(kind=="hangar"){
                    yield return Photo("Bays");
                    var port=Array.Find(sites,s=>s.label==home);
                    bool visible=CheckBayMap()&&port!=null&&port.airRect.width>0;
                    VerifyAir(visible,"HQ button",$"hq={home} bounds={port?.airRect}");
                    opened=visible&&PickAir(port.airRect.center)&&ticket==AirTicket.Buy&&Home==home;
                }else opened=Choose(home,false)&&ChooseFlight(null);
                if(kind is "duel" or "guard")VerifyAir(opened&&TogglePair()&&pairLaunch,"pair selected");
                if(kind=="cheap"){
                    int prior=player.CombatScore;
                    VerifyAir(opened&&!Deploy()&&player.CombatScore==prior&&ships.Count==0,"funds",$"before={prior} need={Rules.AirPrice}");
                    yield return Photo("Denied");
                    EndAirReview(kind);yield break;
                }
                VerifyAir(opened&&FlightError()==null,"ticket",$"error={FlightError()} price={Rules.AirPrice} wallet={player.CombatScore} hq={Home}");
                yield return Photo("Offer");
                VerifyAir(Deploy(),"confirm");
            }
            if(!airPass){EndAirReview(kind);yield break;}
            yield return WaitAir(()=>!Active,40);
            VerifyAir(!Active&&MatchLive&&player.view.enabled,"match",$"phase={State} map={ValleyBlock.Label} pilots={ships.Count}");
            if(airPass){
                player.EndPhone(false);
                if(watch)yield return WatchFleet(kind);
                else{
                    var s=Flying(PlayerTeam);
                    VerifyAir(s!=null&&s.LocalPilot&&player.FlightView,"helm");
                    if(s!=null&&s.LocalPilot){
                        bool outside=!layout.Contains(s.At)&&s.altitude>22&&Vector3.Dot(s.Bow,AirCentre-s.At)>0;
                        VerifyAir(outside&&player.CombatScore==InitialFunds-Rules.AirPrice&&s.toto==HomeRabbit&&
                            !s.DeckSpace(-2)==(s.Occupants>=Airship.Capacity)&&s.Platform&&Rules.AirPrice>=Rules.HighestMotor*5,
                            "airspace",$"pos={s.At:F2} name={s.Code} credit={player.CombatScore} agl={s.altitude:F1} outside={outside}");
                        yield return new WaitForSeconds(.7f);
                        if(kind=="hangar")yield return CheckHangar(s);
                        if(kind=="pilot")yield return CheckPilot(s);
                        if(kind=="tour")yield return AirPortrait(s);
                        if(kind=="rack")yield return RailSights();
                        if(kind=="duel")yield return CheckAirDuel(s);
            if(kind=="guard")yield return CheckCabin(s);
                        if(kind=="pier")yield return CheckPier(s);
                        if(kind=="board")yield return CheckBoarding(s);
                        if(kind=="impact")yield return CheckDamage(s);
                        if(kind=="edge")yield return CheckEdge(s);
                        if(kind=="shore"||kind=="drop")yield return CheckLowLanding(s,kind=="drop");
                        if(kind=="redeck")yield return CheckAirReturn(s);
                        if(kind=="intel")yield return CheckExposure(s);
                        if(kind=="vista")yield return CheckVista(s);
                        if(kind=="parcels")yield return CheckSummitParcels(s);
                        if(kind=="pinball")yield return CheckSurfaces(s);
                        if(kind=="limits")yield return CheckLimits(s);
                        if(kind=="clouds")yield return FlyClouds(s);
                        if(kind=="aid")yield return CheckRooftop(s);
                        if(kind=="witness")yield return CheckCrashSite(s);
                    }
                }
            }
            EndAirReview(kind);
        }
        // Only the parcel review changes the initial airship poses. The
        // real wind, canopy, cargo skin, inventory and landing handle the drop.
        IEnumerator CheckSummitParcels(Airship ship){
            if(!ValleyCitadel.Live){VerifyAir(false,"summit required");yield break;}
            var home=ValleyCitadel.Site.transform.position;
            var back=Quaternion.identity;
            var beyond=AirLimits(home+new Vector3(900,109,0))-Vector3.right*10;
            ship.PositionForTest(beyond,back);
            yield return Stick(new AirCommand{tool=3},.52f);
            int packs=ship.parcels;
            float timer=ship.supplyAt;
            yield return Stick(new AirCommand{tool=3,drop=true},.14f);
            VerifyAir(!ship.forecastReady&&ship.parcels==packs&&ship.supplyAt==timer&&drops.Count==0&&
                ship.warning=="NO LANDING","outlying cargo rejected",$"forecast={ship.forecast:F2} supplies={ship.parcels}");

            int checkedSites=0,checkedCrossings=0;
            foreach(var pin in sites){
                var p=pin.marker;
                p.y=ValleyCitadel.HeightAt(p.x,p.z);
                var high=p+Vector3.up*48;
                var low=p-Vector3.up*2;
                if(ValleyCitadel.GroundCrossing(high,low,out var point)&&
                   Mathf.Abs(point.y-ValleyCitadel.HeightAt(p.x,p.z))<.01f&&
                   !ValleyCitadel.GroundCrossing(high,high-Vector3.up,out _))checkedCrossings++;
                ship.PositionForTest(high,back);
                if(ship.PredictCargo(out var ground)&&ground.y>=ValleyCitadel.HeightAt(ground.x,ground.z)-.08f)checkedSites++;
                yield return null;
            }
            VerifyAir(checkedCrossings==sites.Length&&checkedSites==sites.Length&&sites.Length==9&&
                !ValleyCitadel.GroundCrossing(beyond,beyond-Vector3.up*220,out _),
                "landing grid",$"parcels={checkedSites} floor={checkedCrossings} posts={sites.Length}");

            ship.PositionForTest(home+new Vector3(46,125,-175),Quaternion.Euler(0,21,0));
            yield return Stick(new AirCommand{tool=3},.52f);
            yield return Stick(new AirCommand{tool=3,drop=true},.13f);
            VerifyAir(ship.medical&&drops.Count==1&&ship.parcels==packs+1&&ship.forecastReady&&
                ship.supplyAt>roundTime+148,"aid release",$"target={ship.forecast:F2}");
            if(drops.Count!=1)yield break;
            var kit=drops[0].drop;
            yield return WaitAir(()=>airDeliveries>0||drops.Count==0,53);
            if(airDeliveries==0){VerifyAir(false,"missing aid");yield break;}
            float gap=lastDelivery.y-ValleyCitadel.HeightAt(lastDelivery.x,lastDelivery.z);
            VerifyAir(!kit.inFlight&&kit.model&&airDeliveries==1&&parcelError<.38f&&gap>=-.08f&&
                player.Resupply.Find(lastDelivery,3,true)==kit,
                "aid delivery",$"landing={lastDelivery:F2} ground={gap:F3} error={parcelError:F3}");
            var focus=ship.Local(lastDelivery);
            yield return See(ship,"FirstAid",focus+new Vector3(2.4f,1.48f,-2),focus+Vector3.up*.26f,46);
        }
        // Compare genuine helm views at the top of the volume and near its
        // four corners. Never raise the camera's clipping distance in this test.
        IEnumerator CheckVista(Airship ship){
            var centre=AirCentre;centre.y=AirCeiling-1.5f;
            var sky=player.GetComponent<ValleyWeather>();
            if(sky)sky.SetSky(ValleyWeather.Sky.Fair);
            yield return Stick(new AirCommand{home=true},.25f);
            for(int step=0;step<13;step++){
                int degrees=step<8?45*step:step==12?0:45+90*(step-8);
                var level=Quaternion.Euler(0,degrees,0);
                var at=step<8||step==12?centre:AirLimits(centre+level*Vector3.forward*1200)-level*Vector3.forward*6;
                if(step==12)at.y-=58;
                ship.PositionForTest(at,level);
                ship.viewPitch=step==12?51:step>=8?12:7;
                ship.viewYaw=0;
                yield return Stick(default,.5f);
                bool pose=ship.LocalPilot&&player.FlightView&&Vector3.Dot(player.view.transform.forward,level*Vector3.forward)>(step==12?.47f:.85f);
                if(step==2&&BattleRules.Has("--ridge-review"))VerifyAir(CheckChorus(false,"deck"),"quiet at altitude");
                VerifyAir(pose,"horizon "+step,$"eye={player.view.transform.position:F1} dir={player.view.transform.forward:F2} far={player.view.farClipPlane:F0}");
                yield return Photo("Vista-"+step.ToString("00"));
            }
        }
        IEnumerator CheckHangar(Airship ship){
            int team=PlayerTeam;
            int funds=player.CombatScore;
            VerifyAir(LaunchAirship(0,HomeRabbit)==null&&ships.Count==1&&player.CombatScore==funds,"one active");
            yield return ReviewDepot("observer");
            yield return WaitAir(()=>ReadyToRedeploy,24);
            if(!ReadyToRedeploy||ship.gone){VerifyAir(false,"hangar unavailable");yield break;}
            yield return Photo("ShipAtHQ");
            var site=Array.Find(sites,s=>s.label==Home);
            VerifyAir(CheckBayMap()&&site!=null&&site.airRect.width>0&&PickAir(site.airRect.center)&&
                ticket==AirTicket.Deck&&DeploymentPrice==0,"deck shortcut");
            CancelFlight();
            float destroyedAt=roundTime;
            ship.Detonate();
            int limit=Rules.airReplacementSeconds;
            VerifyAir(airWrecks==1&&AirDelay(team)==limit&&limit==180&&AirDelay(team^1)==0,"rebuild",
                $"team={team} wait={limit} opposite={AirDelay(team^1)}");
            yield return Photo("ShipTimer");
            // Grant test credit to separate the lockout from a failed wallet check.
            player.account.balance=Rules.AirPrice;
            VerifyAir(PickAir(site.airRect.center)&&!AirSelected&&!ChooseFlight(null)&&
                !OfferFlight(0,true)&&LaunchAirship(0,HomeRabbit)==null&&player.CombatScore==Rules.AirPrice,
                "all paths locked");
            ToggleMapPause();
            int time=AirDelay(team);
            yield return new WaitForSecondsRealtime(1.23f);
            VerifyAir(MapPaused&&AirDelay(team)==time,"pause freezes rebuild");
            ToggleMapPause();
            // A short test exercises both boundaries. The soak test uses
            // the normal combat clock all the way through the replacement.
            bool soak=BattleRules.Has("--air-real-delay");
            if(soak){
                yield return WaitAir(()=>AirDelay(team)<=2,limit+45);
                VerifyAir(AirDelay(team)>0&&AirDelay(team)<=2&&!OfferFlight(0,true),"last seconds locked");
            }else airRebuild[team]=roundTime+1.35f;
            yield return Photo("LastSeconds");
            yield return WaitAir(()=>AirDelay(team)==0,8);
            if(soak)VerifyAir(roundTime-destroyedAt>=limit&&roundTime-destroyedAt<limit+.5f,
                "full interval",$"elapsed={roundTime-destroyedAt:F3}");
            yield return Photo("HangarReady");
            VerifyAir(AirDelay(team)==0&&PickAir(site.airRect.center)&&ticket==AirTicket.Buy&&
                FlightError()==null&&Deploy(),"next purchase");
            yield return WaitAir(()=>!Active,25);
            var replacement=Flying(team);
            VerifyAir(replacement!=null&&replacement!=ship&&replacement.LocalPilot&&player.FlightView&&
                ships.Count==1&&player.CombatScore==0&&LaunchAirship(0,HomeRabbit)==null,
                "single replacement",$"count={ships.Count} balance={player.CombatScore}");
        }
        void EndAirReview(string name){
            Debug.Log($"AIR RESULT {name} pass={airPass} checks={airChecks} map={(ValleyBlock.Citadel?"GYEJOK":ValleyBlock.Active?"UPPER":"VALLEY")} t={roundTime:F2} ricochets={airRicochets} contacts={airHits} panes={airPanes} supplies={airDeliveries} wrecks={airWrecks}");
            Application.Quit(airPass?0:1);
        }
        IEnumerator AirPortrait(Airship s){
            yield return Photo("Bridge");
            yield return See(s,"Bow",new(0,5,34),new(0,6.55f,0),46);
            yield return See(s,"Quarter",new(18,8,28),new(0,6.58f,0),46);
            yield return See(s,"Beam",new(33,6,0),new(0,6.53f,0),46);
            yield return See(s,"Stern",new(0,6,-33),new(0,6.5f,0),46);
            yield return See(s,"Gun",new(5,-7.6f,6.3f),new(0,-3.61f,1),43);
            yield return See(s,"Optics",new(2.8f,.21f,11.35f),new(0,-.64f,8.91f),37);
            yield return See(s,"Fan",new(5.49f,1.6f,-4.2f),new(4.3f,1.71f,.1f),42);
            yield return See(s,"Helm",new(1.31f,-1.36f,-1.88f),new(0,-1.67f,.31f),62);
            yield return See(s,"Deck",new(1.37f,.94f,-6),new(.34f,1.05f,.77f),66);
            player.airReview=new AirCommand{climb=1};
            yield return new WaitForSeconds(.83f);
            yield return See(s,"Throat",new(2.9f,4.46f,2.31f),new(0,6.55f,0),54);
            yield return See(s,"Burner",new(6.6f,6.04f,.42f),new(0,5.6f,0),42);
            yield return See(s,"Tapestry",new(0,11.5f,11),new(0,11.7f,4),63);
            player.airReview=default(AirCommand);
            int gap=0;
            for(int i=0;i<7;i++){
                float angle=i*Mathf.PI*2/7;
                Vector3 pos=new Vector3(.25f*Mathf.Cos(angle),5.72f,.25f*Mathf.Sin(angle));
                if(!Physics.Raycast(s.Point(pos),s.root.up,3.18f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))gap++;
            }
            VerifyAir(gap==7,"burner",$"gap={gap}/7");
            VerifyAir(s.SoundRunning&&s.skin.Count>10,"works",$"playing={s.SoundRunning} shapes={s.skin.Count}");
            yield return new WaitForSeconds(.66f);
            VerifyAir(receiver.count==4,"history",$"count={receiver.count}");
        }
        IEnumerator Stick(AirCommand cmd,float seconds){
            player.airReview=cmd;
            yield return new WaitForSeconds(seconds);
            player.airReview=default(AirCommand);
            yield return null;
        }
        IEnumerator FlyClouds(Airship s){
            var weather=GetComponent<ValleyWeather>();
            weather.SetSky(ValleyWeather.Sky.Whiteout);
            var p=s.At;
            p.y=AirCentre.y+58;
            s.PositionForTest(p,s.Level);
            yield return new WaitForSeconds(.62f);
            VerifyAir(s.Fog(s.Eye)<.01f&&s.Visibility>100,"below cloud");
            yield return Photo("BelowCloud");
            player.airReview=new AirCommand{climb=1};
            yield return WaitAir(()=>s.At.y>AirCentre.y+101,14);
            player.airReview=default(AirCommand);
            yield return new WaitForSeconds(1.42f);
            VerifyAir(s.Fog(s.Eye)>.94f&&s.Visibility<20,"sensor cloud",$"h={s.At.y:F1} fog={s.Fog(s.Eye):F2}");
            yield return Photo("InCloud");
            yield return WaitToStand();
            yield return new WaitForSeconds(.7f);
            VerifyAir(receiver.count==0&&!player.FlightView&&s.Fog(player.view.transform.position)>.93f,"deck cloud");
            yield return Photo("Mist");
            var r=player.flight;
            if(r==null||!r.Free)yield break;
            yield return WalkLocal(r,new Vector3(0,0,r.stairs*2.75f),4.82f);
            yield return WaitAir(()=>r.AtHelm,3.4f);
            player.airReview=new AirCommand{climb=-1};
            yield return WaitAir(()=>s.At.y<AirCentre.y+62,14);
            player.airReview=default(AirCommand);
            yield return new WaitForSeconds(1.53f);
            VerifyAir(s.Sight&&r.AtHelm&&s.Fog(s.Eye)<.01f&&s.Visibility>150,"clear again");
            yield return Photo("ClearAgain");
        }
        IEnumerator CheckPilot(Airship s){
            // Record only the output of this test instance in memory.
            // No OS capture or changes to the user's volume or mute state.
            ValleyMixTap tap=null;
            if(BattleRules.Has("--air-sound")){
                tap=player.view.gameObject.AddComponent<ValleyMixTap>();
                tap.StartTap(20);
            }
            yield return Photo("Cockpit");
            VerifyAir(receiver.count==4&&Mathf.Abs(player.view.aspect-1.5f)<.035f,"monitor",
                $"aspect={player.view.aspect:F2} exposures={receiver.count} physical={Vector3.Distance(player.view.transform.position,s.Eye):F3}");
            var start=s.At;var yaw=s.Yaw;
            yield return Stick(new AirCommand{zoom=.9f,look=new Vector2(.64f,-.046f)},.53f);
            yield return new WaitForSeconds(1.62f);
            VerifyAir(s.zoom>2.2f&&s.zoom<=12.001f&&Mathf.Abs(Mathf.DeltaAngle(yaw,s.Yaw))<.2f&&Mathf.Abs(s.viewYaw)>4,
                "zoom",$"ratio={s.zoom:F2} pan={s.viewYaw:F1} heading={s.Yaw:F1}");
            yield return Photo("Zoom");
            yield return Stick(new AirCommand{home=true},.15f);
            yield return Stick(new AirCommand{forward=1,climb=1},3.05f);
            VerifyAir(s.Flame&&s.rise>1,"fire on ascent");
            yield return Stick(new AirCommand{forward=.91f,turn=.6f},1.49f);
            VerifyAir(s.FansSteering,"fans yaw");
            yield return new WaitForSeconds(1.94f);
            VerifyAir(s.At.y-start.y>7&&Mathf.Abs(Mathf.DeltaAngle(yaw,s.Yaw))>7&&Vector3.Distance(start,s.At)>24&&Mathf.Abs(s.speed)<.2f,
                "engine",$"start={start:F1} stop={s.At:F1} turn={s.Yaw-yaw:F1} speed={s.speed:F2} cabin={s.Booth:F3}");
            yield return Stick(new AirCommand{forward=-1,climb=-1,fine=true},1.75f);
            VerifyAir(s.ReverseThrust,"reverse thrust");
            VerifyAir(s.speed<-.3f&&s.rise<-.45f&&s.speed>=-1.74f,"fine",$"speed={s.speed:F2} climb={s.rise:F2}");
            for(int i=0;i<42&&s.viewPitch<33;i++){
                player.airReview=new AirCommand{look=new Vector2(0,-1)};yield return null;
            }
            player.airReview=default(AirCommand);
            yield return new WaitForSeconds(.6f);
            yield return Stick(new AirCommand{photo=true,tool=1},.063f);
            yield return Photo("Shutter");
            yield return Stick(new AirCommand{photo=true,tool=1},.15f);
            float stamp=s.photoAt;
            VerifyAir(s.frames==1&&s.photoAt-roundTime>178,"photo",$"exposures={s.frames} ready={s.photoAt:F1}");
            yield return Stick(new AirCommand{tool=2},.92f);
            yield return Photo("Aim");
            yield return Stick(new AirCommand{tool=2,photo=true},.24f);
            yield return Photo("Recoil");
            VerifyAir(s.rounds==1&&s.cannonAt-roundTime>6,"ball",$"rounds={s.rounds} hold={s.hold} bore={s.Muzzle:F2} aim={s.reticle:F2}");
            yield return Stick(new AirCommand{tool=3},.35f);
            player.airReview=new AirCommand{change=true};yield return null;player.airReview=default(AirCommand);
            yield return new WaitForSeconds(.38f);
            yield return Photo("Cargo");
            yield return Stick(new AirCommand{drop=true},.125f);
            yield return Stick(new AirCommand{drop=true},.125f);
            VerifyAir(!s.medical&&s.parcels==1&&s.supplyAt-roundTime>148&&drops.Count>0,"chute",
                $"packed={drops.Count} forecast={s.forecast:F1} active={s.forecastReady}");
            yield return new WaitForSeconds(1.87f);
            if(drops.Count>0){
                var p=s.Local(drops[0].p);
                yield return See(s,"Silk",p+new Vector3(6,4,-6),p+Vector3.up*2,53);
            }
            yield return Stick(new AirCommand{tool=2},.22f);
            yield return Photo("Reload");
            VerifyAir(s.BeltProgress>.2f&&s.BeltProgress<1&&stamp==s.photoAt,"cooldown",$"ram={s.BeltProgress:F3}");
            yield return WaitAir(()=>s.BeltProgress>=1&&airDeliveries>=1,56);
            VerifyAir(s.BeltProgress>=1&&airHits>0&&airDeliveries>0&&parcelError<.65f,"travel",$"ready={s.BeltProgress:F3} hits={airHits} landed={airDeliveries} pad={lastDelivery:F2} error={parcelError:F2}");
            if(airDeliveries>0){
                var ground=s.Local(lastDelivery);
                yield return See(s,"Landing",ground+new Vector3(1.75f,1.55f,-1.9f),ground+Vector3.up*.24f,44);
            }
            yield return WalkHold(s,1);
            yield return WalkHold(s,-1);
            VerifyAir(s.photoAt==stamp&&s.rounds==1&&s.parcels==1,"persist");
            if(tap){
                bool signal=tap.HasSignal();
                VerifyAir(signal&&tap.Seconds>4,"pilot audio",$"recorded={tap.Seconds:F2}");
                Destroy(tap);
            }
        }
        IEnumerator WalkHold(Airship s,int side){
            var r=player.flight;
            if(r==null||!r.AtHelm){VerifyAir(false,"leave");yield break;}
            player.airReview=new AirCommand{exit=true};
            yield return WaitAir(()=>r.InPassage,3);
            player.airReview=default(AirCommand);
            foreach(float elapsed in new[]{.12f,.96f,1.64f,2.21f,2.57f,3.09f,3.46f,4.17f,5}){
                yield return WaitAir(()=>r.since>=elapsed||r.Free,6);
                if(side==1)yield return Photo("Up-"+Mathf.RoundToInt(elapsed*10));
            }
            VerifyAir(r.Free&&r.local.y>-.002f&&!player.FlightView,"deck",$"local={r.local:F2} track={r.walking:F2}");
            if(!r.Free)yield break;
            if(side!=r.stairs){
                yield return WalkLocal(r,new Vector3(1.38f,0,7.17f),2.3f);
                yield return WalkLocal(r,new Vector3(1.38f,0,-7.14f),7f);
                yield return WalkLocal(r,new Vector3(0,0,-7.14f),2.2f);
            }
            yield return Photo(side==1?"Forward":"Aft");
            yield return WalkLocal(r,new Vector3(0,0,side*2.77f),5.2f);
            yield return WaitAir(()=>r.AtHelm,3.44f);
            VerifyAir(r.AtHelm&&r.stairs==side&&player.FlightView,"returned",$"end={side} stair={r.stairs} p={r.local:F2} mode={r.mode}");
        }
        IEnumerator WalkLocal(AirRider r,Vector3 goal,float budget){
            float until=Time.time+budget;
            while(r.Free&&Time.time<until){
                var d=Vector3.ProjectOnPlane(goal-r.local,Vector3.up);
                if(d.magnitude<.136f)break;
                var f=Quaternion.Euler(0,-r.heading,0)*Vector3.ClampMagnitude(d*1.84f,1);
                player.rideControls=new ValleyPlayer.Controls{move=new Vector2(f.x,f.z)};
                yield return null;
            }
            player.rideControls=default;
            yield return new WaitForSeconds(.24f);
            if(r.Free)VerifyAir(Vector3.ProjectOnPlane(goal-r.local,Vector3.up).magnitude<.35f,"walk",$"p={r.local:F2} to={goal:F2} yaw={r.heading:F2}");
        }
    }
}
