using UnityEngine;
using System.Collections;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Trigger the ordinary charge routine on a moving deck.
        // A second blast over the neighbouring helm exercises the
        // NPC pressure path independently from the player response.
        IEnumerator CheckCabin(Airship ship){
            var rival=Flying(PlayerTeam^1);
            int k=rival?.pilot??-1;
            VerifyAir(rival!=null&&rival.GuidedAir&&k>0,"both helms");
            if(k<=0)yield break;
            int before=player.Health,then=Actor(k).Health;
            Vector3 start=ship.At,spot=new Vector3(-1.52f,0,1.27f);
            bool solid=Physics.Raycast(ship.Point(spot+Vector3.up*.5f),-ship.root.up,out var h,.68f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                ValleyAirSurface.Find(h.collider,out var panel)&&panel.ship==ship;
            VerifyAir(solid,"floor",$"hit={h.collider?.name}");
            if(!solid)yield break;
            float outside=ship.Driver.CabinTransmission(h.point+h.normal*.003f);
            float inside=ship.Driver.CabinTransmission(ship.Point(new Vector3(.69f,-1.63f,0)));
            VerifyAir(outside<.15f&&inside==1,"barrier",$"outside={outside:F3} inside={inside:F3}");
            var rack=ValleyAirKit.Node(ship.root,"Review / active kit",spot+Vector3.up*.6f);
            var kit=new ValleyThrowKit(player,rack,32);
            kit.Clear();
            bool started=kit.Place(h);
            VerifyAir(started,"begin installation");
            if(!started){Object.Destroy(rack.gameObject);yield break;}
            var anchor=ship.Local(h.point+h.normal*.003f);
            player.airReview=new AirCommand{forward=.55f,turn=-.33f};
            float deadline=ship.age+3.4f;
            while(ship.age<deadline&&kit.Active==0){
                kit.Step(Time.deltaTime,false,false,false,Vector3.zero,0);
                if(kit.Menu){kit.seconds=2;kit.Confirm();}
                yield return null;
            }
            if(kit.Active==0){
                kit.Abort();player.airReview=default(AirCommand);
                Object.Destroy(rack.gameObject);VerifyAir(false,"installer ended");yield break;
            }
            var device=kit.Charge(0);
            Object.Destroy(rack.gameObject);
            yield return new WaitForSeconds(.84f);
            player.airReview=default(AirCommand);
            float error=device?Vector3.Distance(ship.Local(device.transform.position),anchor):1000;
            float travel=Vector3.Distance(start,ship.At);
            VerifyAir(device&&error<.015f&&travel>2&&Mathf.Abs(ship.yawRate)>1,
                "deck mount",$"error={error:F5} travel={travel:F3} turn={ship.yawRate:F1}");
            yield return WaitAir(()=>!device,5);
            int life=player.Health;
            VerifyAir(!device&&life<before&&life>before-29&&ship.LocalPilot&&player.FlightView&&!player.Incapacitated,
                "sheltered pilot",$"before={before} after={life} helm={ship.Manned}");
            var blast=rival.Point(new Vector3(1.34f,.041f,1.15f));
            player.Facilities.FlagCaseBlast(blast,9.6f,218,22,armorPower:252);
            yield return new WaitForSeconds(.32f);
            var now=Actor(k);
            VerifyAir(now&&now.Health<then&&now.Health>then-29&&!now.Fallen&&rival.pilot==k&&
                rival.GuidedAir&&rival.hull<.28f&&rival.repairing==AirPart.Hull,
                "sheltered crew",$"before={then} after={now?.Health} hull={rival.hull:F3} pilot={rival.pilot} repair={rival.repairing}");
        }
        IEnumerator CheckCrashSite(Airship observer){
            var site=basesByTeam[PlayerTeam].point;
            var high=site+Vector3.up*47;
            var view=site+Vector3.up*54-Vector3.forward*56;
            observer.PositionForTest(view,Quaternion.identity);
            var other=new Airship(this,PlayerTeam^1,-1,!observer.toto,high,64);
            ships.Add(other);other.Prepare();
            Vector3 local=observer.Local(site);
            Vector3 eye=local+new Vector3(-15,25,-29);
            yield return See(observer,"BeforeImpact",eye+Vector3.up*31,local+Vector3.up*53,47);
            other.Hit(AirPart.Hull,other.At,other.Bow,-other.Bow,6,true,0);
            VerifyAir(other.dropping&&!other.Platform&&!other.DeckSpace(0),"no ticket");
            yield return WaitAir(()=>other.gone||other.altitude<17,13);
            if(!other.gone)yield return See(observer,"Down",eye+Vector3.up*12,local+Vector3.up*17,56);
            yield return WaitAir(()=>other.gone,5);
            VerifyAir(other.gone&&ships.Count==1&&observer.LocalPilot&&airWrecks==1&&torn.Count>=37,
                "external crash",$"pieces={torn.Count} ships={ships.Count} registered={airWrecks}");
            if(!other.gone)yield break;
            yield return See(observer,"Shock",eye,local+Vector3.up*8,51);
            yield return new WaitForSeconds(.48f);
            yield return See(observer,"Fragments",eye,local+Vector3.up*9,49);
            other.Detonate();
            yield return new WaitForSeconds(1.86f);
            VerifyAir(airWrecks==1&&Flying(PlayerTeam^1)==null&&observer.hull==1,"single explosion");
            yield return See(observer,"Smoke",eye+new Vector3(-12,4,-10),local+Vector3.up*13,53);
        }
        IEnumerator CheckAirReturn(Airship ship){
            yield return WaitAir(()=>ship.Occupants>=1&&roundTime>=6,21);
            int signed=ship.Occupants;
            VerifyAir(signed>0&&ship.LocalPilot,"complement",$"before={signed}");
            if(signed<=0)yield break;
            yield return Photo("BeforeRelief");
            yield return Stick(new AirCommand{tool=1,photo=true},.08f);
            float end=ship.photoAt;
            yield return ReviewDepot("observer");
            yield return WaitAir(()=>ReadyToRedeploy&&ship.GuidedAir,29);
            VerifyAir(ReadyToRedeploy&&ship.GuidedAir&&ReviewDepotOK&&!ship.gone,"replacement",
                $"state={stage} driver={ship.pilot} hands={ship.Occupants} relief={ship.reliefs}");
            int wallet=player.CombatScore;
            if(!ReadyToRedeploy||ship.gone)yield break;
            yield return Photo("DeckTicket");
            var booking=ChooseFlight(ship);
            VerifyAir(booking&&FlightError()==null&&DeploymentPrice==0,"deck quote",
                $"quote={DeploymentPrice} wallet={wallet} error={FlightError()}");
            if(!booking)yield break;
            yield return Photo("DeckSelected");
            VerifyAir(Deploy(),"deck request");
            yield return WaitAir(()=>!Active,19);
            yield return new WaitForSeconds(.58f);
            VerifyAir(!Active&&!player.FlightView&&player.OnDeck&&Rider(0)?.ship==ship&&
                player.Health>0&&player.view.enabled&&members[0].deployments==2&&player.CombatScore==wallet&&
                ship.photoAt==end&&ship.GuidedAir,"aboard",
                $"helm={ship.pilot} cooldown={ship.photoAt-roundTime:F2} seats={ship.Occupants} life={members[0].deployments} hp={player.Health} wallet={player.CombatScore} stage={stage}");
            yield return Photo("DeckLife");
            if(!player.OnDeck)yield break;
            var local=ship.Local(player.transform.position);
            var origin=ship.At;
            yield return WaitAir(()=>Vector3.Distance(origin,ship.At)>6,15);
            var now=ship.Local(player.transform.position);
            VerifyAir(Vector3.Distance(origin,ship.At)>6&&(local-now).magnitude<.18f&&!player.PhoneActive,
                "moving deck",$"moved={(ship.At-origin).magnitude:F2} shift={(local-now).magnitude:F4}");
        }
        IEnumerator CheckRooftop(Airship ship){
            bool roof=false;
            float min=0;
            int number=0;
            foreach(var tower in ValleyTower.All){
                if(tower.first<1||tower.top<8||tower.width<21)continue;
                var level=tower.World(Vector3.zero,tower.top+1);
                // Start above the actual authored roof, offset for the bay
                // in the stern. A wall, exterior sign or street won't pass.
                var at=level+tower.turn*new Vector3(-5,15,4);
                if(!ship.ClearTestPose(at,tower.turn))continue;
                ship.PositionForTest(at,tower.turn);
                if(!ship.PredictCargo(out var pad)||pad.y<level.y-.6f)continue;
                var on=tower.inv*(pad-level);
                if(Mathf.Abs(on.z)>tower.depth*.5f-.2f||Mathf.Abs(on.x)>tower.width*.5f-.2f)continue;
                number=tower.number;min=level.y-.6f;roof=true;break;
            }
            VerifyAir(roof,"roof target",$"tower={number} min={min:F2}");
            if(!roof)yield break;
            yield return Stick(new AirCommand{tool=3},.23f);
            yield return Stick(new AirCommand{drop=true},.092f);
            if(drops.Count==0){VerifyAir(false,"kit released");yield break;}
            var kit=drops[0].drop;
            var until=ship.supplyAt;
            VerifyAir(kit.aid&&kit.inFlight&&kit.model&&kit.model.GetComponent<MeshFilter>().sharedMesh&&
                until-roundTime>148&&ship.parcels==1,"kit released");
            player.airReview=new AirCommand{change=true};
            yield return null;
            player.airReview=default(AirCommand);
            yield return new WaitForSeconds(.12f);
            yield return Stick(new AirCommand{drop=true},.2f);
            VerifyAir(!ship.medical&&ship.parcels==1&&ship.supplyAt==until,"shared cooldown");
            yield return WaitAir(()=>drops.Count==0,14);
            VerifyAir(airDeliveries==1&&!kit.inFlight&&kit.model&&lastDelivery.y>=min&&parcelError<.38f,
                "roof arrival",$"at={lastDelivery:F3} deviation={parcelError:F3}");
            if(kit.inFlight||!kit.model)yield break;
            float elapsed=0;
            var supply=player.Resupply;
            var gained=supply.Treat(lastDelivery,68,.213f,ref elapsed);
            VerifyAir(gained==5&&supply.Find(lastDelivery,3,true)==kit&&
                supply.Find(lastDelivery-Vector3.up*3,3,true)==null,"healing",$"delta={gained}");
            yield return new WaitForSeconds(.51f);
            var aim=ship.Local(lastDelivery);
            yield return See(ship,"Rooftop",aim+new Vector3(1.31f,.95f,-1.45f),aim+Vector3.up*.16f,43);
        }
        // Optional field-by-field review. Record the actual framebuffer on the GPU,
        // then encode off the shutter's critical path. No synthetic frame stepping.
        IEnumerator RecordShutter(Airship ship){
            const int n=36;
            int w=Screen.width,h=Screen.height;
            var grab=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            int ph=480,pw=Mathf.RoundToInt(w*(ph/(float)h));
            var captures=new RenderTexture[n];
            var footage=new System.Text.StringBuilder("field,elapsed,real,stamp,sample,listener\n");
            int total=0,last=-1,sound=-1,end=-1;
            bool track=false;
            Texture2D still=null;
            var backup=RenderTexture.active;
            var monitor=player.view.gameObject.AddComponent<ValleyMixTap>();
            monitor.StartTap(4);
            try{
                for(int i=0;i<n;i++)captures[i]=RenderTexture.GetTemporary(pw,ph,0,RenderTextureFormat.ARGB32);
                // Read back the native back buffer in display orientation.
                Vector2 scale=SystemInfo.graphicsUVStartsAtTop?new Vector2(1,-1):Vector2.one;
                Vector2 shift=SystemInfo.graphicsUVStartsAtTop?Vector2.up:Vector2.zero;
                // Allocate before pressing the shutter, including both readback targets.
                yield return new WaitForSecondsRealtime(.38f);
                for(int j=0;j<2;j++){
                    yield return tail;
                    backup=RenderTexture.active;
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(grab);
                    Graphics.Blit(grab,captures[0],scale,shift);
                    RenderTexture.active=backup;
                }
                player.airReview=new AirCommand{tool=1,photo=true};
                double start=Time.realtimeSinceStartupAsDouble;
                AudioSource speaker=null;
                while(Time.realtimeSinceStartupAsDouble-start<3){
                    yield return tail;
                    backup=RenderTexture.active;
                    if(ship.frames==0)continue;
                    player.airReview=default;
                    if(!speaker){
                        foreach(var v in ship.root.GetComponentsInChildren<AudioSource>())
                            if(v.clip&&v.clip.name=="shutter"){speaker=v;break;}
                    }
                    float elapsed=ValleyAirReceiver.ExposureSeconds-ship.snapshotLeft;
                    if(speaker&&speaker.isPlaying){
                        sound=Mathf.Max(sound,speaker.timeSamples);
                        var c=speaker.clip;
                        track|=c.frequency==48000&&c.samples==28800&&c.channels==2&&
                            speaker.pitch==1&&speaker.spatialBlend==0&&!speaker.GetComponent<AudioLowPassFilter>().enabled;
                    }
                    int f=Mathf.FloorToInt(elapsed*60+.001f);
                    if(f==last)continue;
                    last=f;
                    if(ship.snapshotLeft<=0||f>=n){end=f;break;}
                    ScreenCapture.CaptureScreenshotIntoRenderTexture(grab);
                    Graphics.Blit(grab,captures[f],scale,shift);
                    RenderTexture.active=backup;
                    footage.AppendLine(System.FormattableString.Invariant($"{f},{elapsed:F4},{Time.realtimeSinceStartupAsDouble-start:F4},{Time.frameCount},{(speaker?speaker.timeSamples:0)},{monitor.Seconds:F5}"));
                    total++;
                }
                VerifyAir(track&&sound>21500&&end>=36&&total>=10,"DV shutter",$"direct={track} lastSample={sound} end={end} fields={total}");
                string folder=BattleRules.Param("--index-review");
                if(string.IsNullOrEmpty(folder)||!System.IO.Directory.Exists(folder))yield break;
                yield return new WaitForSecondsRealtime(.41f);
                VerifyAir(monitor.Seconds>1&&monitor.HasSignal(),"cockpit mix",$"time={monitor.Seconds:F3}");
                monitor.Flush(System.IO.Path.Combine(folder,"Shutter.wav"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"Shutter.csv"),footage.ToString());
                still=new Texture2D(pw,ph,TextureFormat.RGB24,false);
                foreach(var row in footage.ToString().Split('\n')){
                    if(!int.TryParse(row.Split(',')[0],out int frame))continue;
                    backup=RenderTexture.active;
                    RenderTexture.active=captures[frame];
                    still.ReadPixels(new Rect(0,0,pw,ph),0,0,false);
                    RenderTexture.active=backup;
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,$"Shutter-{frame:00}.png"),still.EncodeToPNG());
                    if((frame&1)==0)yield return null;
                }
            }finally{
                player.airReview=default;
                if(monitor)Destroy(monitor);
                if(still)Destroy(still);
                foreach(var texture in captures)if(texture)RenderTexture.ReleaseTemporary(texture);
                RenderTexture.ReleaseTemporary(grab);
            }
        }
        IEnumerator CheckExposure(Airship ship){
            Vector3 center=AirCentre;center.y=AirCeiling-34;
            ship.PositionForTest(center,Quaternion.identity);
            var away=center+Vector3.forward*51;
            var subject=new Airship(this,PlayerTeam^1,-1,!ship.toto,away,0);
            ships.Add(subject);subject.Prepare();
            yield return Stick(new AirCommand{home=true},.25f);
            yield return new WaitForSeconds(.69f);
            bool exposed=ship.InView(subject.At,subject.root);
            bool masked=!ship.InView(subject.Point(13*Vector3.forward-Vector3.up*1.82f));
            bool aside=!ship.InView(ship.Eye+ship.Starboard*72);
            VerifyAir(exposed&&masked&&aside,"exposure mask",$"subject={exposed} concealed={masked} off={aside} angle={ship.viewPitch}");
            yield return Photo("Scout");
            if(BattleRules.Has("--snapshot-film"))yield return RecordShutter(ship);
            else yield return Stick(new AirCommand{tool=1,photo=true},.05f);
            yield return new WaitForSeconds(.27f);
            yield return Photo("Tagged");
            VerifyAir(ship.reported==1&&ship.frames==1&&marks.Count==1,"register",$"reports={ship.reported} marks={marks.Count}");
            if(marks.Count!=1)yield break;
            var record=marks[0];
            float time=record.until-Rules.airIntelSeconds;
            bool friend=PhotoFor(PlayerTeam,subject.At+Vector3.right*5,out var aim);
            bool enemy=PhotoFor(subject.team,subject.At+Vector3.right*5,out _);
            VerifyAir(friend&&!enemy&&(aim-away).sqrMagnitude<.01f&&record.vehicle&&
                Mathf.Abs(ship.photoAt-record.until-60)<.01f,"faction",$"friend={friend} enemy={enemy} fix={aim:F1}");
            subject.PositionForTest(away+Vector3.right*19,Quaternion.identity);
            yield return Stick(new AirCommand{tool=1,photo=true},.27f);
            VerifyAir(marks.Count==1&&(marks[0].at-away).sqrMagnitude<.01f&&ship.frames==1,"frozen location");
            yield return Photo("StationaryFix");
            // Let the usual simulation clock expire the photo, without
            // altering the clock, lifetime or recharge on the vessel.
            float before=record.until-.93f;
            yield return WaitAir(()=>roundTime>=before,240);
            VerifyAir(marks.Count==1&&roundTime<record.until&&PhotoFor(PlayerTeam,away,out _),"before 120",
                $"elapsed={roundTime-time:F3} marks={marks.Count}");
            yield return WaitAir(()=>marks.Count==0,4);
            VerifyAir(marks.Count==0&&roundTime>=record.until&&roundTime-record.until<.17f&&
                !PhotoFor(PlayerTeam,away,out _)&&ship.photoAt>roundTime+59,"expired",
                $"elapsed={roundTime-time:F3} cooldown={ship.photoAt-roundTime:F3} marks={marks.Count}");
            yield return Photo("Expired");
        }
    }
}
