using UnityEngine;
namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        bool debugMatch,debugSites,debugRoute,debugOrders;
        int debugTeam,debugPost;
        string debugStatus;
        ValleyHouseArmor sampleCar;
        int deskLens;
        float deskPitch,deskYaw,deskSpeed=1;
        bool deskThird;
        internal bool MenuIntercept=>debugMatch||deskLens!=0;
        bool DeskEnabled=>BattleRules.Developer||Rules?.mode==BattleKind.Sandbox;
        void DeskCamera(int mode){
            if(mode==deskLens||Active||MatchEnded)return;
            if(mode==0){
                strategic.enabled=false;player.view.enabled=true;
                RestoreListenerAndFog();
                if(player.TryGetComponent<ValleyYunmi>(out var old))old.ThirdPerson=deskThird;
            }else{
                if(deskLens==0){
                    if(player.Car||player.Bicycle||player.Rewinding||player.PhoneActive||player.Health<=0){
                        debugStatus="RETURN TO FOOT";return;
                    }
                    if(player.TryGetComponent<ValleyYunmi>(out var rig)){deskThird=rig.ThirdPerson;rig.ThirdPerson=true;}
                    groundFog=RenderSettings.fogDensity;ownsFog=true;
                    player.view.enabled=false;strategic.enabled=true;
                    if(playerListener){playerListener.enabled=false;strategicListener.enabled=true;}
                }
                if(mode==1)PlaceOverview();
                else{
                    deskPitch=20;deskYaw=player.transform.eulerAngles.y;
                    var rotation=Quaternion.Euler(deskPitch,deskYaw,0);
                    var origin=player.transform.position+Vector3.up*1.04f;
                    var outside=origin-rotation*Vector3.forward*5;
                    strategic.transform.SetPositionAndRotation(BlockedLens(origin,outside)?origin:outside,rotation);
                }
            }
            deskLens=mode;
        }
        void DevInput(){
            if(!DeskEnabled||Home==null||!firstSpawn||MatchEnded||MapPaused||player.Paused)return;
            if(deskLens!=0&&player.Health<=0){DeskCamera(0);debugMatch=false;}
            if(Input.GetKeyDown(KeyCode.F10)||debugMatch&&Input.GetKeyDown(KeyCode.Escape)){
                debugMatch=!debugMatch;
                if(debugMatch){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
                else{
                    DeskCamera(0);
                    if(!Active){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
                }
            }
            if(debugMatch&&!Active&&MatchLive)player.Encounters(Mathf.Min(Time.deltaTime,.05f),true);
            if(deskLens!=2)return;
            if(Input.GetMouseButton(1)){
                deskPitch=Mathf.Clamp(deskPitch-Input.GetAxisRaw("Mouse Y")*2.4f,-88,88);
                deskYaw+=Input.GetAxisRaw("Mouse X")*2.4f;
            }
            var turn=Quaternion.Euler(deskPitch,deskYaw,0);
            float Axis(KeyCode a,KeyCode b)=>(Input.GetKey(a)?1:0)-(Input.GetKey(b)?1:0);
            var motion=turn*new Vector3(Axis(KeyCode.D,KeyCode.A),0,Axis(KeyCode.W,KeyCode.S))+
                Vector3.up*Axis(KeyCode.E,KeyCode.Q);
            var at=strategic.transform.position;
            var to=at+Vector3.ClampMagnitude(motion,1)*(Input.GetKey(KeyCode.LeftShift)?32:6)*Mathf.Min(.08f,Time.unscaledDeltaTime);
            if(layout.Contains(to)&&!BlockedLens(at,to))at=to;
            strategic.transform.SetPositionAndRotation(at,turn);
            ApplyFog();
        }
        void DevActor(bool add){
            for(int i=1;i<=Rules.Players;i++){
                var m=members[i];if(m.team!=debugTeam)continue;
                var actor=Actor(i);
                if(add&&(m.removed||m.dead)&&!actor){
                    m.removed=false;m.dead=true;m.respawnAt=roundTime;debugStatus="SPAWN "+i;return;
                }
                if(!add&&!m.removed&&actor&&!actor.armor&&!actor.patrolBike){
                    if(m.item>=0)DropCargo(m,actor.Position);
                    m.removed=true;m.dead=true;
                    actor.gameObject.SetActive(false);
                    Destroy(actor.gameObject);player.rivals[i-1]=null;
                    debugStatus="REMOVE "+i;return;
                }
            }
            if(add&&Rules.Players+Rules.teams<members.Length&&!Rules.Individual){
                int first=Rules.Players+1;Rules.npcs++;
                for(int i=first;i<=Rules.Players;i++){
                    var m=members[i];m.removed=i!=first;m.team=debugTeam;
                }
                debugStatus="SPAWN "+first;return;
            }
            debugStatus="NO FREE SLOT";
        }
        void DevMotor(bool add){
            if(!add){
                if(sampleCar&&sampleCar.Ready){sampleCar.Damage(50000,true);debugStatus="TEST CAR HIT";}
                else debugStatus="NO TEST CAR";
                return;
            }
            var h=basesByTeam[PlayerTeam];
            for(int i=0;i<12;i++){
                var d=Quaternion.Euler(0,30*i,0)*layout.North;
                if(!FindSpawn(h.point+d*9,out var pad)||!ValleyHouseArmor.Room(pad,d))continue;
                if(player.account!=null)player.account.balance+=ValleyPlayer.Price(houseProfile);
                sampleCar=player.IssueCombat(h.id,pad,d,houseProfile);
                if(sampleCar){debugStatus="TEST CAR";return;}
                if(player.account!=null)player.account.balance-=ValleyPlayer.Price(houseProfile);
                break;
            }
            debugStatus="STOCK OR SITE LOCKED";
        }
        void DebugBoard(){
            if(!DeskEnabled)return;
            var team=sides[debugTeam%sides.Length];
            var site=objectives.Count>0?objectives[debugPost%objectives.Count]:null;
            Block(new Rect(8,69,467,596),shadowBlue);
            TapeLine(new Rect(16,73,451,26),"F10  "+State+" / "+Rules.mode+" / "+team.name,18,Color.white);
            TapeLine(new Rect(16,101,451,26),$"T {team.tickets:F1}  S {team.points}  {TapeTime(timeLeft)}  {site?.id} {site?.progress:F2}",17,Color.white);
            int i=0;
            bool Tap(string label,bool on=false){
                int index=i++;
                return MatchKey(new Rect(16+index%3*152,133+index/3*37,145,33),label,on,15);
            }
            if(Tap("SIDE"))debugTeam=(debugTeam+1)%sides.Length;
            if(Tap("POST")&&site!=null)debugPost=(debugPost+1)%objectives.Count;
            if(Tap("RESTART"))Menu.Replay(1);
            if(!MatchEnded){
                if(Tap("TICKET +")){team.tickets+=10;lastCost="DEV +10";}
                if(Tap("TICKET -")){team.tickets=Mathf.Max(0,team.tickets-10);lastCost="DEV -10";}
                if(Tap("EMPTY")){team.tickets=0;lastCost="DEV ZERO";}
                if(Tap("PTS +"))team.points++;
                if(Tap("PTS -"))team.points--;
                if(Tap("PTS LIMIT"))team.points=Rules.target;
                if(Tap("TIME +"))timeLeft+=30;
                if(Tap("TIME -"))timeLeft=Mathf.Max(0,timeLeft-30);
                if(Tap("LAST SEC")){Rules.minutes=1;timeLeft=1;}
                if(Tap("CLAIM")&&site!=null){site.owner=site.lead=debugTeam;site.progress=1;SyncPost(site);}
                if(Tap("NEUTRAL")&&site!=null){site.owner=site.lead=-1;site.progress=0;SyncPost(site);}
                if(Tap("HALF")&&site!=null){site.lead=debugTeam;site.owner=-1;site.progress=.5f;SyncPost(site);}
                if(Tap("NPC +"))DevActor(true);
                if(Tap("NPC -"))DevActor(false);
                if(Tap("AI STOP",aiStopped))aiStopped=!aiStopped;
                if(Tap("ARMOR +"))DevMotor(true);
                if(Tap("ARMOR -"))DevMotor(false);
                if(Tap("OT")){State=BattlePhase.Overtime;overtime=0;}
                if(Tap("WIN"))Finish(PlayerTeam,BattleCause.Manual);
                if(Tap("LOSS"))Finish((PlayerTeam+1)%sides.Length,BattleCause.Manual);
                if(Tap("DRAW"))Finish(-1,BattleCause.Manual);
                if(Tap("END"))Finish(Leader(),BattleCause.Manual);
                if(Tap("FILM")){Rules.cinema=true;Finish(debugTeam,BattleCause.Manual);}
                if(Tap("OVERHEAD")){Finish(Leader(),BattleCause.Manual);filmTime=Rules.movieSeconds;}
                if(Tap("SPAWNS",debugSites))debugSites=!debugSites;
                if(Tap("NPC PLANS",debugOrders))debugOrders=!debugOrders;
                if(Tap("PATH",debugRoute)){
                    debugRoute=!debugRoute;filmStart=player.view.transform.position;
                    filmAim=player.view.transform.rotation;filmAnchor=player.transform.position+Vector3.up;
                    PlanExit();PlanVista();
                }
                if(Tap("ABORT"))Finish(-1,BattleCause.Withdrawn);
                if(Tap("ZONE",site!=null&&!site.disabled)&&site!=null&&Rules.mode==BattleKind.Sandbox){
                    site.disabled=!site.disabled;site.contested=false;SyncPost(site);nextStrategy=0;
                    foreach(var m in members)m.nextOrder=0;
                }
                if(Tap("SPEED "+deskSpeed+"X")){
                    deskSpeed=deskSpeed>=2?.25f:deskSpeed*2;Time.timeScale=deskSpeed;
                }
                if(Tap(deskLens==0?"AERIAL":deskLens==1?"FREE CAM":"GROUND",deskLens!=0))DeskCamera((deskLens+1)%3);
                if(deskLens==2)debugStatus="WASD   Q / E   RMB LOOK   SHIFT";

                if(MatchEnded)debugMatch=false;
            }
            TapeLine(new Rect(12,586,460,65),ResultSummary??(lastCost+"\n"+debugStatus),14,ValleyOsd.Cyan);
            if(Event.current.type!=EventType.Repaint)return;
            var lens=strategic.enabled?strategic:player.view;
            void Pin(Vector3 point,string label,Color color){
                var p=lens.WorldToViewportPoint(point);if(p.z<0)return;
                TapeLine(new Rect(960*p.x-70,720*(1-p.y)-14,140,28),label,16,color);
            }
            if(debugSites)foreach(var p in byLabel.Values)
                Pin(p.point,p.id+" r"+p.radius+" "+(CanSpawn(p.id)?"OK":"X"),TeamTint(p.owner));
            if(debugOrders)for(int j=1;j<=Rules.Players;j++)if(Alive(j))
                Pin(Where(j),members[j].duty+" "+members[j].task,TeamTint(members[j].team));
            if(debugRoute){
                void Leg(Vector3 a,Vector3 b){for(int k=0;k<16;k++)Pin(Vector3.Lerp(a,b,k/16f),"+",Color.yellow);}
                Leg(filmStart,filmThird);Leg(filmThird,filmClear);Leg(filmClear,filmVista);
            }
        }
    }
}
