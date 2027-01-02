using UnityEngine;
namespace ValleyCamcorder {
    public sealed partial class ValleyPlayer {
        internal void CallDeskActor(int slot)=>nextRival[slot]=0;
        internal ValleyHouseArmor RemoveDeskArmor(out bool occupied){
            occupied=false;
            if(!StrategicView||!StrategicView.CanEditRoster)return null;
            for(int i=combatIssued.Count-1;i>=0;i--){
                var issued=combatIssued[i];
                if(!issued.trial||issued.team!=StrategicView.PlayerTeam)continue;
                var car=issued.vehicle;
                if(!car||!car.gameObject.activeInHierarchy||car.Hull<=0||car.Scout)continue;
                if(car==Car||car.Human||car.Occupied||car.Board>0||car.Leaving){occupied=true;continue;}
                combatIssued.RemoveAt(i);return car;
            }
            return null;
        }
    }
    public sealed partial class ValleyStrategicView {
        bool debugMatch,debugSites,debugRoute,debugOrders,deskSnapshot;
        int debugTeam,debugPost;
        string debugStatus;
        int deskLens;
        internal bool ViewingFromDesk=>deskLens!=0&&MatchLive&&!Active&&strategic&&strategic.enabled&&
            player&&player.view&&!player.view.enabled;
        enum PreviewMode { Off, Film, Overhead }
        PreviewMode deskPreview;
        float previewStart;
        Pose savedDesk;
        Rect savedDeskRect;
        float savedFov,savedNear,savedFar;
        float deskPitch,deskYaw,deskSpeed=1;
        bool deskThird;
        int deskReleased=-1,deskZoneEnd=-1;
        internal bool MenuIntercept=>debugMatch||deskLens!=0||deskReleased>=0&&deskReleased==Time.frameCount;
        bool DeskEnabled=>BattleRules.Developer||Rules?.mode==BattleKind.Sandbox;
        // The F10 tour borrows the strategic camera only. The live clock,
        // squad orders and all result fields remain owned by the match.
        void DeskPath(){
            filmStart=player.view.transform.position;
            filmAim=player.view.transform.rotation;
            filmAnchor=player.transform.position+Vector3.up*.84f;
            filmFov=player.view.fieldOfView;
            filmOverhead=false;
            PlanVista();PlanExit();
        }
        void PreviewDesk(PreviewMode mode){
            if(!DeskEnabled||!MatchLive||Active)return;
            if(mode==deskPreview||mode==PreviewMode.Off){DeskCamera(0);return;}
            if(deskPreview==PreviewMode.Off){
                if(deskLens!=0)DeskCamera(0);
                savedDesk=new Pose(strategic.transform.position,strategic.transform.rotation);
                savedDeskRect=strategic.rect;
                savedFov=strategic.fieldOfView;
                savedNear=strategic.nearClipPlane;
                savedFar=strategic.farClipPlane;
                DeskCamera(2);
                if(deskLens!=2)return;
                DeskPath();
            }
            deskPreview=mode;previewStart=Time.unscaledTime;
            PositionFilm(mode==PreviewMode.Overhead?1:.13f,true);
        }
        void RestoreDeskPreview(){
            if(deskPreview==PreviewMode.Off)return;
            strategic.transform.SetPositionAndRotation(savedDesk.position,savedDesk.rotation);
            strategic.rect=savedDeskRect;
            strategic.fieldOfView=savedFov;
            strategic.nearClipPlane=savedNear;
            strategic.farClipPlane=savedFar;
            deskPreview=PreviewMode.Off;filmBlack=0;
            debugStatus=null;
        }
        void DeskCamera(int mode){
            if(mode==deskLens||Active||MatchEnded)return;
            if(mode==0){
                RestoreDeskPreview();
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
        bool ToggleSnapshot(){
            if(!DeskEnabled||!MatchEnded||State!=BattlePhase.Scoreboard||ResultSummary==null)return false;
            return deskSnapshot=!deskSnapshot;
        }
        void DevInput(){
            if(!DeskEnabled||Home==null||!firstSpawn)return;
            if(MatchEnded){
                if(State==BattlePhase.Scoreboard&&(Input.GetKeyDown(KeyCode.F10)||deskSnapshot&&Input.GetKeyDown(KeyCode.Escape)))
                    ToggleSnapshot();
                return;
            }
            if(MapPaused||player.Paused)return;
            if(deskLens!=0&&player.Health<=0){DeskCamera(0);debugMatch=false;}
            if(Input.GetKeyDown(KeyCode.F10)||debugMatch&&Input.GetKeyDown(KeyCode.Escape)){
                debugMatch=!debugMatch;
                if(!debugMatch)BookClose();
                if(debugMatch){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
                else{
                    deskReleased=Time.frameCount;
                    DeskCamera(0);
                    if(!Active){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
                }
            }
            if(debugMatch&&!Active&&MatchLive)player.Encounters(Mathf.Min(Time.deltaTime,.05f),true);
            if(bookOpen&&BookUpdate())return;
            if(deskLens!=2)return;
            if(deskPreview!=PreviewMode.Off){
                float p=.13f+(Time.unscaledTime-previewStart)/Rules.movieSeconds;
                if(deskPreview==PreviewMode.Overhead)ApplyFog();
                else if(p>=1.16f)DeskCamera(0);
                else PositionFilm(Mathf.Min(1,p),true);
                return;
            }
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
        int DevActor(bool add){
            if(!CanEditRoster||debugTeam<0||debugTeam>=sides.Length||sides[debugTeam].outOfPlay){
                debugStatus="SIDE LOCKED";return 0;
            }
            // Reuse the same participant so earned points, lives and wallet
            // never migrate to a different team. A new seat is one NPC only.
            for(int i=1;i<=Rules.Players;i++){
                var m=members[i];if(m.team!=debugTeam)continue;
                var actor=Actor(i);
                if(add){
                    if(!m.removed||actor)continue;
                    m.removed=false;
                    if(!CanDeploy(m,false)){m.removed=true;continue;}
                    return QueueActor(m);
                }
                if(!Alive(i)||!actor)continue;
                if(m.item>=0)DropCargo(m,actor.Position);
                CloseLife(m);m.removed=true;m.dead=true;inPost[i]=-1;
                if(pendingRival.index==i)pendingRival=default;
                actor.RetireFromMatch();actor.gameObject.SetActive(false);
                Destroy(actor.gameObject);player.rivals[i-1]=null;
                debugStatus="REMOVE "+i;return i;
            }
            if(add&&!Rules.Individual&&Rules.Players<ValleyPlayer.PatrolCapacity){
                Rules.extraNpcSlots++;
                var m=members[Rules.Players];m.team=debugTeam;m.removed=false;
                return QueueActor(m);
            }
            debugStatus=add?"NO FREE SLOT":"NO ACTIVE NPC";return 0;
        }
        int QueueActor(BattleMember m){
            m.respawnAt=roundTime;
            player.CallDeskActor(m.index-1);
            debugStatus="SPAWN "+m.index;
            return m.index;
        }
        internal bool CanEditRoster=>DeskEnabled&&debugMatch&&MatchLive&&!Active&&!MapPaused&&!player.Paused;
        ValleyHouseArmor DevMotor(bool add){
            if(!CanEditRoster)return null;
            if(!add){
                // Remove only an empty F10 test vehicle. Destruction effects
                // would hurt the driver, injure bystanders and bill a wreck.
                var car=player.RemoveDeskArmor(out bool occupied);
                if(!car){debugStatus=occupied?"EXIT TEST CAR":"NO TEST CAR";return null;}
                motorPool.Remove(car);
                car.gameObject.SetActive(false);Destroy(car.gameObject);
                debugStatus="REMOVED TEST CAR";return car;
            }
            var h=basesByTeam[PlayerTeam];
            if(!VehicleBay(h.id,null,2)||player.AvailableCombat(h.id)<1){
                debugStatus="STOCK OR SITE LOCKED";return null;
            }
            for(int i=0;i<24;i++){
                var d=Quaternion.Euler(0,30*i,0)*layout.North;
                if(!Survey(h.point+d*(i<12?9:14),out var pad)||(player.transform.position-pad).sqrMagnitude<16||
                    !ValleyHouseArmor.Room(pad,d))continue;
                var car=player.IssueCombat(h.id,pad,d,ArmorProfile,parkedTrial:true);
                if(!car)continue;
                debugStatus="PARKED AT "+h.id;return car;
            }
            debugStatus="NO CLEAR BAY";return null;
        }
        void DevPost(BattlePost alias,int team,float progress){
            var target=alias;
            if(IsLand){
                int k=CellAt(alias.point);
                target=k>=0?grid[k]:null;
            }
            if(target==null||target.home||target.disabled){debugStatus="NO ACTIVE POST";return;}
            target.lead=team;target.owner=progress>=1?team:-1;
            target.progress=progress;target.idle=0;target.contested=false;
            if(IsLand){
                target.value=0;
                RefreshGrid();
            }else{
                SyncPost(target);
                UpdateNetwork();
                CountFront();
            }
            nextStrategy=hudFresh=0;
            foreach(var m in members)m.nextOrder=0;
            debugStatus=target.id+"  UPDATED";
        }
        // A zero-second countdown expires on the next rules tick. A negative
        // value disables the countdown. Editing either leaves forced overtime.
        void DeskClock(float seconds,bool extra=false){
            if(!DeskEnabled||!debugMatch||!MatchLive)return;
            State=BattlePhase.Playing;
            overtime=abandoned=0;
            timeLeft=extra?0:seconds;
            if(Rules.mode is BattleKind.Tag or BattleKind.LastStanding)
                deskZoneEnd=seconds<0?-1:Mathf.Max(1,elapsedTicks+remainingTicks);
            if(extra)Extend();
            else{
                Rules.minutes=seconds<0?0:Mathf.Max(1,Rules.minutes);
                if(news=="OVERTIME")newsUntil=0;
            }
            hudFresh=0;
            debugStatus=extra?"OVERTIME":seconds<0?"COUNTDOWN OFF":"COUNTDOWN   "+TapeTime(Mathf.Ceil(timeLeft));
        }
        void DebugSnapshot(){
            // Draw the captured result in place of Board(). No replay button
            // or scoring control is active while this view owns the screen.
            Block(new Rect(0,0,960,99),ValleyOsd.Shade);
            TapeLine(new Rect(18,8,924,48),"F10   /   FINAL SNAPSHOT",35,ValleyOsd.Cyan);
            TapeLine(new Rect(11,58,938,32),boardSubhead,19,Color.white);
            Panel(new Rect(34,123,892,471),ValleyOsd.Shade,ValleyOsd.Cyan);
            int row=0;
            void Line(string s,Color ink,int font=20)=>TapeLine(new Rect(48,132+row++*41,864,37),s,font,ink);
            Line(finalResult,ValleyOsd.Yellow,25);
            Line(finalLine,Color.white,finalLine?.Length>56?15:19);
            Line(ranks[0]>0?$"PERSONAL RANK   {ranks[0]}    /    SCORE   {members[0].points}":"OBSERVER",Color.white);
            Line($"ROSTER   {boardRanks.Count}    /    FACTIONS   {sideRanks.Count}    /    AWARDS   {honors.Count}",ValleyOsd.Cyan);
            Line($"ALIVE   {finalUnits.Count}    /    VEHICLES   {finalCars.Count}    /    WRECKS   {wrecks.Count}",Color.white);
            Line($"CONTACTS   {skirmishes.Count}    /    TICKS   {elapsedTicks}    /    OT   {overtime:F1} S",Color.white);
            Line("TICKET CHANGE    /    "+(lastCost??"NONE"),Color.white);
            Line("CAMERA    /    "+(filmCut?"CUT":roomPull?"ROOM EXIT":"CONTINUOUS"),ValleyOsd.Cyan);
            Line($"START    {filmStart.x:F1}    {filmStart.y:F1}    {filmStart.z:F1}",Color.white);
            Line($"END    {filmVista.x:F1}    {filmVista.y:F1}    {filmVista.z:F1}",Color.white);
            Line("RESULT LOCKED    /    READ ONLY",ValleyOsd.Yellow);
            if(MatchKey(new Rect(309,634,342,51),"F10   /   BACK TO REPORT",false,21))ToggleSnapshot();
        }
        sealed class DeskPads {
            internal readonly (Vector3 point,bool exposed)[] points=new (Vector3,bool)[33];
            internal int total,visible,member,turn;
            internal float sampled;
        }
        readonly System.Collections.Generic.Dictionary<BattlePost,DeskPads> deskPads=new();
        Rect[] deskPins;
        bool deskLayersOnly;
        BattleMember DeskSubject(int side){
            if(side==PlayerTeam&&stage!=Stage.Observing)return members[0];
            for(int i=1;i<=Rules.Players;i++)if(members[i].team==side&&!members[i].removed)return members[i];
            return null;
        }
        DeskPads DeskGround(BattleMember subject,BattlePost post,ref bool budget){
            if(subject==null||!MatchCanSpawn(post.id,subject.team,subject.index==0))return null;
            int turn=subject.index*19+subject.deployments*9;
            bool cached=deskPads.TryGetValue(post,out var pads)&&pads.member==subject.index&&pads.turn==turn;
            if(cached&&Time.unscaledTime-pads.sampled<.6f)return pads;
            // At most one site's physics queries per repaint, only while
            // SPAWNS is open. Display legal fallbacks in yellow.
            if(!budget)return cached?pads:null;
            budget=false;
            if(pads==null)deskPads.Add(post,pads=new DeskPads());
            pads.total=pads.visible=0;pads.member=subject.index;pads.turn=turn;
            pads.sampled=Time.unscaledTime;
            for(int k=subject.index==0?-1:0;k<32;k++)if(SpawnPad(subject,post,turn,k,out var point,out bool exposed)){
                pads.points[pads.total++]=(point,exposed);
                if(exposed)pads.visible++;
            }
            return pads;
        }
        string DeskOrder(BattleMember m){
            string target="";
            int k=m.task;
            if(m.item>=0)target=" HQ";
            else if(m.aidTarget>=0)target=" #"+m.aidTarget;
            else if(m.tagPursuit>=0)target=" #"+m.tagPursuit;
            else if(k>=0){
                if(IsLand&&(uint)k<grid.Length)target=" "+grid[k]?.id;
                else if(Rules.Posts&&k<objectives.Count)target=" "+objectives[k].id;
                else if(Rules.mode==BattleKind.Escort)target=k==0?" CART":" AHEAD";
                else if(Rules.mode==BattleKind.CaptureTheFlag&&k<sides.Length)target=" "+sides[k].name;
                else if(Rules.mode==BattleKind.TreasureHunt)target=" T"+(k+1);
            }else if(m.duty is BattleDuty.Patrol or BattleDuty.Search&&(uint)m.searchSite<objectives.Count)
                target=" "+objectives[m.searchSite].id;
            var to=Actor(m.index).raidGoal;
            return "#"+m.index+" "+m.duty.ToString().ToUpperInvariant()+target+
                (to.HasValue?" "+Mathf.RoundToInt(Vector3.Distance(Where(m.index),to.Value))+"M":"");
        }
        void DebugBoard(){
            if(!DeskEnabled)return;
            if(BookPanel())return;
            var team=sides[debugTeam%sides.Length];
            var site=objectives.Count>0?objectives[debugPost%objectives.Count]:null;
            if(debugSites||debugOrders||debugRoute){
                if(Event.current.type==EventType.Repaint)DeskMarkers(team);
                if(MatchKey(new Rect(8,25,144,34),deskLayersOnly?"SHOW PANEL":"HIDE PANEL",false,15))
                    deskLayersOnly=!deskLayersOnly;
                if(deskLayersOnly)return;
            }else deskLayersOnly=false;
            Block(new Rect(8,69,467,596),shadowBlue);
            TapeLine(new Rect(16,73,451,26),"F10  "+State+" / "+Rules.mode+" / "+team.name,18,Color.white);
            int active=0,total=0;
            for(int k=1;k<=Rules.Players;k++)if(!members[k].removed&&members[k].team==team.id){
                total++;if(Alive(k))active++;
            }
            TapeLine(new Rect(16,101,451,26),$"T {team.tickets:F1}  S {team.points}  {(State==BattlePhase.Overtime?TapeTime(overtime):Rules.minutes==0?"OFF":TapeTime(Mathf.Ceil(timeLeft)))}  {site?.id} {site?.progress:F2}  NPC {active}/{total}",16,Color.white);
            int i=0;
            bool Tap(string label,bool on=false){
                int index=i++;
                return MatchKey(new Rect(16+index%3*152,133+index/3*37,145,33),label,on,15);
            }
            if(Tap("SIDE"))debugTeam=(debugTeam+1)%sides.Length;
            if(Tap("POST")&&site!=null)debugPost=(debugPost+1)%objectives.Count;
            if(Tap("RESTART")){Menu.Replay(0);return;}
            if(!MatchEnded){
                if(Tap("TICKET +")){team.ShiftTickets(10);lastCost="DEV +10";}
                if(Tap("TICKET -")){team.ShiftTickets(-10);lastCost="DEV -10";}
                if(Tap("EMPTY")){team.tickets=0;lastCost="DEV ZERO";}
                if(Tap("PTS +"))team.points++;
                if(Tap("PTS -"))team.points--;
                if(Tap("PTS LIMIT"))team.points=Rules.target;
                if(Tap("TIME +"))DeskClock(timeLeft+30);
                if(Tap("TIME -")){
                    if(Rules.minutes==0)debugStatus="USE TIME + TO START";
                    else DeskClock(Mathf.Max(0,timeLeft-30));
                }
                if(Tap("LAST SEC"))DeskClock(1);
                if(Tap("CLAIM")&&site!=null)DevPost(site,debugTeam,1);
                if(Tap("NEUTRAL")&&site!=null)DevPost(site,-1,0);
                if(Tap("HALF")&&site!=null)DevPost(site,debugTeam,.5f);
                if(Tap("NPC +"))DevActor(true);
                if(Tap("NPC -"))DevActor(false);
                if(Tap("AI STOP",aiStopped))aiStopped=!aiStopped;
                if(Tap("ARMOR +"))DevMotor(true);
                if(Tap("ARMOR -"))DevMotor(false);
                if(Tap("OT",State==BattlePhase.Overtime))DeskClock(0,true);
                if(Tap("WIN"))Finish(PlayerTeam,BattleCause.Manual);
                if(Tap("LOSS"))Finish((PlayerTeam+1)%sides.Length,BattleCause.Manual);
                if(Tap("DRAW"))Finish(-1,BattleCause.Manual);
                if(Tap("END"))Finish(Leader(),BattleCause.Manual);
                if(Tap("FILM",deskPreview==PreviewMode.Film))PreviewDesk(PreviewMode.Film);
                if(Tap("OVERHEAD",deskPreview==PreviewMode.Overhead))PreviewDesk(PreviewMode.Overhead);
                if(Tap("SPAWNS",debugSites))debugSites=!debugSites;
                if(Tap("NPC PLANS",debugOrders))debugOrders=!debugOrders;
                if(Tap("PATH",debugRoute)){
                    debugRoute=!debugRoute;
                    if(debugRoute&&deskPreview==PreviewMode.Off){
                        float far=strategic.farClipPlane;
                        DeskPath();
                        strategic.farClipPlane=far;
                    }
                }
                if(Tap("ABORT"))Finish(-1,BattleCause.Withdrawn);
                if(Tap("ZONE",site!=null&&!site.disabled)&&site!=null&&Rules.mode==BattleKind.Sandbox){
                    site.disabled=!site.disabled;site.contested=false;SyncPost(site);UpdateNetwork();CountFront();nextStrategy=hudFresh=0;
                    foreach(var m in members)m.nextOrder=0;
                }
                if(Tap("SPEED "+deskSpeed+"X")){
                    deskSpeed=deskSpeed>=2?.25f:deskSpeed*2;Time.timeScale=deskSpeed;
                }
                if(Tap(deskLens==0?"AERIAL":deskLens==1?"FREE CAM":"GROUND",deskLens!=0))DeskCamera((deskLens+1)%3);
                if(deskLens==2)debugStatus=deskPreview==PreviewMode.Off?"WASD   Q / E   RMB LOOK   SHIFT":"PREVIEW    /    GROUND TO RETURN";

                if(MatchEnded){BookClose();debugMatch=false;}
            }
            if(!MatchEnded&&MatchKey(new Rect(320,584,145,30),"CLOCK OFF",Rules.minutes==0&&State!=BattlePhase.Overtime,15))DeskClock(-1);
            TapeLine(new Rect(12,584,300,30),lastCost,14,ValleyOsd.Cyan);
            TapeLine(new Rect(12,618,460,32),debugStatus,14,ValleyOsd.Cyan);
        }
        void DeskMarkers(BattleSide team){
            var lens=strategic.enabled?strategic:player.view;
            int count=0;
            deskPins??=new Rect[80];
            void Pin(Vector3 point,string label,Color color){
                var p=lens.WorldToViewportPoint(point);
                if(p.z<=0||p.x<0||p.x>1||p.y<0||p.y>1)return;
                float x=960*p.x,y=720*(1-p.y);
                if(label=="+"){Block(new Rect(x-1.5f,y-1.5f,3,3),color);return;}
                float w=Mathf.Clamp(11+label.Length*9,76,245);
                for(int j=0;j<=12;j++){
                    float dy=(j%2==0?-1:1)*((j+1)/2)*22;
                    var r=new Rect(Mathf.Clamp(x-w*.5f,0,960-w),y+dy-11,w,21);
                    if(r.y<60||r.yMax>720)continue;
                    bool free=true;
                    for(int n=0;n<count;n++)if(deskPins[n].Overlaps(r)){free=false;break;}
                    if(!free)continue;
                    if(count<deskPins.Length)deskPins[count++]=r;
                    Block(r,shadowBlue);
                    if(j>0)Block(new Rect(x-1,y-1,3,3),color);
                    TapeLine(r,label,14,color);return;
                }
            }
            bool budget=true;
            var subject=debugSites?DeskSubject(team.id):null;
            if(debugSites){
                Block(new Rect(473,25,477,34),shadowBlue);
                TapeLine(new Rect(476,25,166,34),team.name+" SPAWNS",16,Color.white);
                TapeLine(new Rect(643,25,134,34),"CLEAR",16,ValleyOsd.Cyan);
                TapeLine(new Rect(780,25,166,34),"EXPOSED",16,ValleyOsd.Yellow);
            }
            if(debugSites)foreach(var p in byLabel.Values){
                Color ink=TeamTint(p.owner);
                bool allowed=subject!=null&&MatchCanSpawn(p.id,team.id,subject.index==0);
                var pads=allowed?DeskGround(subject,p,ref budget):null;
                if(pads!=null)for(int n=0;n<pads.total;n++){
                    var pad=pads.points[n];var sample=lens.WorldToViewportPoint(pad.point);
                    if(sample.z>0)Block(new Rect(960*sample.x-2,720*(1-sample.y)-2,4,4),pad.exposed?ValleyOsd.Yellow:ValleyOsd.Cyan);
                }
                string tag=!allowed?"CLOSED":pads==null?"...":pads.total==0?"BLOCKED":(pads.total-pads.visible)+" / "+pads.visible;
                Pin(p.point+Vector3.up*1.2f,p.id+"  "+tag,ink);
                if(p.home||p.disabled)continue;
                // Project the actual extent, including unequal map axes. Land
                // mode uses tile corners rather than the marker ellipse.
                var centre=lens.WorldToViewportPoint(p.point);
                if(centre.z<0||centre.x<-.1f||centre.x>1.1f||centre.y<-.1f||centre.y>1.1f)continue;
                var east=Vector3.Cross(Vector3.up,layout.North);
                int tile=IsLand?CellAt(p.point):-1;
                for(int n=0;n<40;n++){
                    Vector3 sample;
                    if(tile>=0){
                        var from=layout.northWest+new Vector2(tilePixels.x*(tile%tilesX),tilePixels.y*(tile/tilesX));
                        float t=(n%10)*.1f;
                        var uv=n<10?new Vector2(t,0):n<20?new Vector2(1,t):n<30?new Vector2(1-t,1):new Vector2(0,1-t);
                        sample=layout.World(from+Vector2.Scale(tilePixels,uv));sample.y=p.point.y;
                    }else{
                        float angle=n*(Mathf.PI/20);
                        sample=p.point+east*(p.EastExtent*Mathf.Cos(angle))+layout.North*(p.SouthExtent*Mathf.Sin(angle));
                    }
                    var dot=lens.WorldToViewportPoint(sample);
                    if(dot.z>0)Block(new Rect(960*dot.x-1,720*(1-dot.y)-1,2,2),ink);
                }
            }
            if(debugOrders)for(int j=1;j<=Rules.Players;j++)if(Alive(j))
                Pin(Where(j)+Vector3.up*1.52f,DeskOrder(members[j]),TeamTint(members[j].team));
            if(debugRoute){
                void Leg(Vector3 a,Vector3 b){for(int k=0;k<16;k++)Pin(Vector3.Lerp(a,b,k/16f),"+",Color.yellow);}
                Leg(filmStart,filmThird);Leg(filmThird,filmClear);Leg(filmClear,filmVista);
            }
        }
    }
}
