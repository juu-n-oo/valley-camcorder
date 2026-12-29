using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyPlayer {
        internal void EachDeskBay(Action<string,Vector3> draw){
            foreach(var bay in bays){
                if(bay.site<0 || bay.site>=baseLabels.Count)continue;
                draw(baseLabels[bay.site],bay.point);
            }
        }
    }
    public sealed partial class ValleyStrategicView {
        // F10 only. No continuous spatial queries or overlay objects in normal play.
        bool bookOpen,bookReduced,bookNav,bookHits,bookWear,bookSpawns,bookWide;
        bool bookAnchorSet;
        Vector3 bookAnchor;
        RaycastHit bookTouch;
        bool bookHit;
        ValleyYardItem bookFocus;
        int bookPost,bookHour=-1,bookWalls,bookRoutes,bookBays;
        float bookWindow,bookFrame,bookWorst,bookMax,bookRate;
        int bookCount;
        string bookNote="";
        Collider[] bookLocal;
        Transform bookFollow;
        int bookMode;
        Camera BookLens=>strategic.enabled?strategic:player.view;
        void BookClose(){
            SetFloorDesk(false);
            bookOpen=bookReduced=false;
            bookFollow=null;bookMode=0;
            bookAnchorSet=bookHit=false;
            bookFocus=null;bookNote="";
            bookHour=-1;
        }
        bool BookView(int mode){
            if(!DeskEnabled||!debugMatch||!MatchLive||Active||!ValleyQuarter.Live)return false;
            if(deskPreview!=PreviewMode.Off)DeskCamera(0);
            bookFollow=null;bookMode=0;
            if(mode==0){
                DeskCamera(0);
                if(player.TryGetComponent<ValleyYunmi>(out var avatar))avatar.ThirdPerson=false;
                bookNote=player.Car?"CABIN":player.Bicycle?"HANDLEBARS":"PLAYER EYE";
                return true;
            }
            if(player.Car||player.Bicycle){bookNote="ON FOOT FOR FREE CAM";return false;}
            if(mode>=3){
                if(mode==3){
                    foreach(var pair in motorPool)if(pair.Key&&pair.Key.gameObject.activeInHierarchy){
                        bookFollow=pair.Key.transform;if(pair.Key.MatchDriverReady)break;
                    }
                }else{
                    foreach(var pair in wheelPool)if(pair.Key&&pair.Key.gameObject.activeInHierarchy){
                        bookFollow=pair.Key.transform;
                        if(pair.Key.Pilot||pair.Key.Rider)break;
                    }
                }
                if(!bookFollow){bookNote=mode==3?"NO VEHICLE IN PLAY":"NO CYCLE IN PLAY";return false;}
            }
            DeskCamera(mode==1?1:2);
            if(deskLens!=(mode==1?1:2)){bookNote="CAMERA UNAVAILABLE";bookFollow=null;return false;}
            bookMode=mode;
            bookNote=mode==1?"NORTH UP":mode==2?"WASD  Q E  RMB LOOK":mode==3?"CHASE CAR":"CHASE BIKE";
            return true;
        }
        // A bookmark repositions the observer only. Never warp a participant
        // into the enemy exclusion zone, a solid wall or a moving car.
        bool BookVisit(int index){
            var lot=ValleyQuarter.Site;
            var path=lot?lot.Sheet.shots:null;
            if(path==null||path.Length==0||!BookView(2))return false;
            bookPost=((index%path.Length)+path.Length)%path.Length;
            var shot=path[bookPost];
            Vector3 origin=lot.transform.TransformPoint(ValleyQuarter.Point(shot.at));
            for(int i=0;i<=96;i++){
                int ring=(i+11)/12;
                var seed=origin+Quaternion.Euler(0,i*30+ring*13,0)*Vector3.forward*(ring*.55f);
                if(!Physics.Raycast(seed+Vector3.up*.73f,Vector3.down,out var h,1.68f,player.interactionMask,QueryTriggerInteraction.Ignore)
                   ||h.normal.y<.7f||!h.collider.TryGetComponent<ValleySurface>(out var floor)
                   ||floor.bank is not ("asphalt" or "outdoorPath" or "terrain" or "indoorStone" or "outdoorStone"))continue;
                if(Physics.CheckCapsule(h.point+Vector3.up*.32f,h.point+Vector3.up*1.43f,.27f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                deskPitch=-4;deskYaw=shot.yaw;
                strategic.transform.SetPositionAndRotation(h.point+Vector3.up*1.26f,Quaternion.Euler(-4,shot.yaw,0));
                bookNote=$"SHOT {shot.time/60:00}:{shot.time%60:00}    +{Vector3.Distance(h.point,origin):F2} M";
                return true;
            }
            bookNote="BOOKMARK BLOCKED";
            return false;
        }
        bool BookUpdate(){
            if(!debugMatch||!MatchLive||!ValleyQuarter.Live){BookClose();return false;}
            TickFloorDesk();
            if(bookMode>=3&&deskLens==2){
                if(!bookFollow||!bookFollow.gameObject.activeInHierarchy){
                    bookFollow=null;bookMode=2;bookNote="CAMERA RELEASED";
                }else{
                    var car=bookMode==3;
                    var point=bookFollow.position+Vector3.up*(car?1.42f:.84f);
                    var forward=bookFollow.forward*(car?1:-1);
                    var aim=point+forward*.65f;
                    var at=point-forward*(car?6.1f:3.74f)+Vector3.up*(car?2.4f:1.43f);
                    if(BlockedLens(point,at))at=point+Vector3.up*(car?4.6f:3.3f)-forward*.68f;
                    var turn=Quaternion.LookRotation(aim-at);
                    deskYaw=turn.eulerAngles.y;deskPitch=Mathf.DeltaAngle(0,turn.eulerAngles.x);
                    strategic.transform.SetPositionAndRotation(at,turn);ApplyFog();
                }
            }
            float step=Time.unscaledDeltaTime;
            if(step>0){
                bookCount++;bookWindow+=step;bookWorst=Mathf.Max(bookWorst,step);
                if(bookWindow>=.75f){
                    bookRate=bookCount/bookWindow;
                    bookFrame=bookWindow*1000/bookCount;
                    bookMax=bookWorst*1000;
                    bookCount=0;bookWorst=bookWindow=0;
                }
            }
            return bookMode>=3;
        }
        readonly RaycastHit[] bookLevels=new RaycastHit[80];
        string BookGrade(Vector3 p){
            var col=ValleyQuarter.Site;
            var top=p;top.y=col.transform.position.y+96;
            float highest=float.NegativeInfinity;
            int n=Physics.RaycastNonAlloc(top,Vector3.down,bookLevels,135,player.interactionMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var h=bookLevels[i];
                if(h.transform.parent==col.transform&&h.collider is MeshCollider&&h.transform.name.StartsWith("Grade ",StringComparison.Ordinal))
                    highest=Mathf.Max(highest,h.point.y);
            }
            return float.IsNegativeInfinity(highest)?"NO GRADE":$"GRADE {highest:F2}   REL {p.y-highest:+0.0;-0.0;0.0}";
        }
        void BookProbe(){
            var eye=BookLens;
            bookHit=Physics.Raycast(eye.ViewportPointToRay(new Vector3(.5f,.5f,0)),out bookTouch,1550,
                player.interactionMask,QueryTriggerInteraction.Ignore);
            bookFocus=bookHit&&bookTouch.collider.TryGetComponent<ValleyYardContact>(out var link)?link.item:null;
        }
        void BookMark(){
            if(!bookHit){bookNote="AIM AT A SURFACE";return;}
            bookAnchorSet=true;bookAnchor=bookTouch.point;bookNote="MOVE TO SECOND POINT";
        }
        void BookDamage(){
            BookProbe();
            if(!bookFocus){bookNote="AIM AT A FITTING";return;}
            if(bookFocus.Load>=bookFocus.toughness){bookNote="RESTORE FIRST";return;}
            var pos=bookFocus.transform.position;
            if(bookHit&&bookTouch.collider.TryGetComponent<ValleyYardContact>(out var link)&&link.item==bookFocus)pos=bookTouch.point;
            // Use the gameplay strike handler so the openings, shard budget,
            // collision state and sounds have the same lifecycle as in a match.
            float ratio=bookFocus.Load/bookFocus.toughness;
            float goal=ratio<.01f?.14f:ratio<.34f?.44f:ratio<.71f?.79f:1;
            float energy=(goal-ratio)*bookFocus.toughness;
            bookFocus.Strike(player.Facilities,pos,BookLens.transform.forward*24,Mathf.Max(.016f,energy));
            bookNote=bookFocus.state.ToString().ToUpperInvariant();
        }
        static bool BookProject(Camera cam,Vector3 p,out Vector2 q){
            var v=cam.WorldToScreenPoint(p);
            var scale=Mathf.Min(Screen.width/960f,Screen.height/720f);
            q=new Vector2(480+(v.x-.5f*Screen.width)/scale,360+(.5f*Screen.height-v.y)/scale);
            return v.z>cam.nearClipPlane&&q.x>=0&&q.y>=0&&q.x<=960&&q.y<=720;
        }
        static void BookDot(Camera lens,Vector3 pos,Color c,float size=4){
            if(BookProject(lens,pos,out var q))
                Block(new Rect(q.x-size*.5f,q.y-size*.5f,size,size),c);
        }
        static void BookSegment(Camera lens,Vector3 a,Vector3 b,Color ink,float width=1.5f){
            if(!BookProject(lens,a,out var q)||!BookProject(lens,b,out var r))return;
            var dir=r-q;
            if(dir.sqrMagnitude<.1f)return;
            var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg,q);
            Block(new Rect(q.x,q.y-width*.5f,dir.magnitude,width),ink);
            GUI.matrix=old;
        }
        void BookWall(Camera lens,Collider hit,Color tint){
            if(!hit||!hit.enabled)return;
            // Preserve local axes of rotated fences. Curved colliders display
            // their conservative bounds, with the actual ray contact in white.
            var box=hit as BoxCollider;
            var size=box?box.size:hit.bounds.size;
            var at=box?box.center:hit.bounds.center;
            Vector3 Corner(int n){
                var point=at+Vector3.Scale(size,new Vector3((n&1)-.5f,((n>>1)&1)-.5f,((n>>2)&1)-.5f));
                return box?box.transform.TransformPoint(point):point;
            }
            for(int n=0;n<7;n++){
                var a=Corner(n);
                for(int e=1;e<8;e*=2)if((e&n)==0)BookSegment(lens,a,Corner(n|e),tint);
            }
            bookWalls++;
        }
        void BookTools(Camera lens){
            bookRoutes=bookWalls=bookBays=0;
            var look=bookHit?bookTouch.point:player.transform.position;
            var cyan=ValleyOsd.Cyan;var yellow=ValleyOsd.Yellow;
            if(bookSpawns){
                bool budget=true;
                foreach(var post in byLabel.Values){
                    var colour=TeamTint(post.owner);
                    var side=post.owner>=0?post.owner:PlayerTeam;
                    var subject=DeskSubject(side);
                    var pad=subject!=null?DeskGround(subject,post,ref budget):null;
                    if(pad!=null)for(int i=0;i<pad.total;i++){
                        var place=pad.points[i];
                        BookDot(lens,place.point,place.exposed?yellow:Color.white,4);
                    }
                    float u=post.EastExtent,v=post.SouthExtent;
                    var east=Vector3.Cross(Vector3.up,layout.North);
                    var start=post.point+Vector3.up*.3f;
                    for(int i=0;i<50;i++){
                        float a=i*Mathf.PI/25;
                        BookDot(lens,start+east*(u*Mathf.Cos(a))+layout.North*(v*Mathf.Sin(a)),colour,3);
                    }
                    if(BookProject(lens,start+Vector3.up*1.45f,out var q)){
                        var r=new Rect(q.x-36,q.y-10,72,20);
                        Block(r,shadowBlue);TapeLine(r,post.id,14,colour);
                    }
                }
                player.EachDeskBay((key,p)=>{
                    if(!byLabel.ContainsKey(key))return;
                    if(DepotLimit(key,false)>0){BookDot(lens,p+Vector3.right*.31f,cyan,6);bookBays++;}
                    if(DepotLimit(key,true)>0){BookDot(lens,p-Vector3.right*.31f,yellow,6);bookBays++;}
                });
            }
            if(bookNav&&streets!=null&&streets.Ready){
                // The route field displayed is the one actually read by AI.
                // Do not imply an unobstructed path across a live blocked gate.
                int n=0;
                var centre=layout.Pixel(look);
                for(int i=-5;i<=5;i++)for(int j=-5;j<=5;j++){
                    if(!streets.DeskCell(centre,i,j,bookWide,out var sample,out var open))continue;
                    var p=layout.World(sample);p.y=look.y;
                    if(!Physics.Raycast(p+Vector3.up*3.2f,Vector3.down,out var step,7.5f,
                       player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                    var spot=step.point+Vector3.up*.05f;
                    BookDot(lens,spot,open?cyan:new Color(.99f,.39f,.22f),5);
                    n++;
                }
                foreach(var gap in ValleyQuarter.Site.Openings)BookDot(lens,gap.center,yellow,7);
                bookRoutes=n;
            }
            if(bookHits){
                bookLocal??=new Collider[72];
                int n=Physics.OverlapSphereNonAlloc(look,7f,bookLocal,player.interactionMask,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n&&bookWalls<18;i++){
                    var c=bookLocal[i];
                    if(!c||c==bookTouch.collider||c.bounds.size.sqrMagnitude>2600)continue;
                    BookWall(lens,c,new Color(.19f,.93f,1,.55f));
                }
                if(bookHit)BookWall(lens,bookTouch.collider,yellow);
            }
            if(bookWear){
                int n=0;
                foreach(var item in ValleyQuarter.Site.fittings){
                    if(!item)continue;
                    var p=item.transform.position;
                    if(!BookProject(lens,p,out var cell))continue;
                    var tint=item.Load==0?cyan:item.Load<item.toughness?yellow:Color.red;
                    BookDot(lens,p,tint,item==bookFocus?9:4);
                    if((p-look).sqrMagnitude>80||n>=4||item==bookFocus)continue;
                    TapeLine(new Rect(cell.x-45,cell.y-23,90,21),$"{100*(1-item.Load/item.toughness):F0}%",13,tint);
                    n++;
                }
                if(bookFocus)foreach(var c in bookFocus.solids)BookWall(lens,c,yellow);
            }
            if(bookAnchorSet){
                BookDot(lens,bookAnchor,yellow,9);
                if(bookHit)BookSegment(lens,bookAnchor,bookTouch.point,Color.white,2);
            }
            if(bookHit)BookDot(lens,bookTouch.point,Color.white,3);
            Block(new Rect(467,359,8,2),cyan);Block(new Rect(485,359,8,2),cyan);
            Block(new Rect(479,347,2,8),cyan);Block(new Rect(479,365,2,8),cyan);
        }
        bool BookWeather(bool hour){
            var climate=GetComponent<ValleyWeather>();
            if(!climate||!climate.enabled)return false;
            if(hour){
                bookHour=(bookHour+1)%3;
                climate.DeskSun(bookHour,layout.North);
                bookNote=bookHour==0?"MORNING":bookHour==1?"MIDDAY":"EVENING";
            }else{
                // Clearing an aircraft view restores its own fog settings.
                // Set the weather on the ground, then reapply the survey lens.
                bool sky=deskLens!=0;
                if(sky)RenderSettings.fogDensity=groundFog;
                var rng=UnityEngine.Random.state;
                try{climate.SetSky((ValleyWeather.Sky)(((int)ValleyWeather.Today+1)%4));}
                finally{UnityEngine.Random.state=rng;}
                bookNote=ValleyWeather.Today.ToString().ToUpperInvariant();
                if(bookHour>=0)climate.DeskSun(bookHour,layout.North);
                if(sky){groundFog=RenderSettings.fogDensity;ApplyFog();}
            }
            return true;
        }
        bool BookPanel(){
            if(!DeskEnabled||!MatchLive||!ValleyQuarter.Live||Active||deskPreview!=PreviewMode.Off)return false;
            if(MatchKey(new Rect(785,68,164,31),bookOpen?"MATCH TOOLS":"MAP STUDIO",bookOpen,15)){
                if(bookOpen){DeskCamera(0);BookClose();return false;}
                bookOpen=true;
                bookNote="CENTRE TO INSPECT";
            }
            if(!bookOpen)return false;
            if(Event.current.type==EventType.Repaint){
                BookProbe();BookTools(BookLens);
                string hit=bookHit?bookTouch.collider.name.ToUpperInvariant():"SKY";
                if(hit.Length>23)hit=hit.Substring(0,23);
                var target=bookHit?bookTouch.point:BookLens.transform.position;
                var offset=target-bookAnchor;
                float heading=BookLens.transform.eulerAngles.y;
                var hh=bookHit?bookTouch.collider.bounds.size.y:0;
                string level=BookGrade(target);
                string distance=bookAnchorSet?$"L {offset.magnitude:F2}   XZ {new Vector2(offset.x,offset.z).magnitude:F2}   DH {offset.y:F2}":
                    bookHit?$"R {bookTouch.distance:F2} M   BOX H {hh:F2} M   SLOPE {Vector3.Angle(bookTouch.normal,Vector3.up):F0}":"AIM AT SURFACE";
                Block(new Rect(300,625,644,87),shadowBlue);
                TapeLine(new Rect(302,629,280,24),hit,16,ValleyOsd.Yellow);
                TapeLine(new Rect(578,629,364,24),distance,15,Color.white);
                TapeLine(new Rect(304,656,636,24),$"X {target.x:F2}   Y {target.y:F2}   Z {target.z:F2}   {level}   YAW {heading:F0}",14,Color.white);
                TapeLine(new Rect(304,681,636,24),$"{bookRate:F1} FPS    MEAN {bookFrame:F1} MS   MAX {bookMax:F1} MS   NPC {Rules.Players}   {motorPool.Count} CAR   {wheelPool.Count} BIKE",15,ValleyOsd.Cyan);
            }
            if(MatchKey(new Rect(10,34,130,30),bookReduced?"PANEL":"MINIMIZE",bookReduced,14))bookReduced=!bookReduced;
            if(bookReduced)return true;
            if(MatchKey(new Rect(148,34,137,30),bookTower?"STREET":"FLOORS",bookTower,14))SetFloorDesk(!bookTower);
            if(bookTower){PaintFloorDesk();return true;}
            var sheet=ValleyQuarter.Site.Sheet;
            var stops=sheet.shots;
            PaintDeskPanel();
            void PaintDeskPanel(){
                Block(new Rect(10,68,275,644),shadowBlue);
                TapeLine(new Rect(15,75,265,22),"UPPER / LOWER   F10",18,Color.white);
                TapeLine(new Rect(15,101,265,22),bookNote,14,ValleyOsd.Cyan);
                if(stops.Length>0){
                    var shot=stops[Mathf.Clamp(bookPost,0,stops.Length-1)];
                    TapeLine(new Rect(14,252,266,23),$"{shot.time/60:00}:{shot.time%60:00}   {shot.label}    {shot.confidence}",15,ValleyOsd.Yellow);
                }
                if(bookFocus){
                    TapeLine(new Rect(14,505,266,21),bookFocus.kind.ToUpperInvariant(),14,ValleyOsd.Cyan);
                    TapeLine(new Rect(14,528,266,20),$"{bookFocus.state.ToString().ToUpperInvariant()}   {Mathf.Max(0,bookFocus.toughness-bookFocus.Load):F1} / {bookFocus.toughness:F1}",15,Color.white);
                }else TapeLine(new Rect(14,512,266,26),"AIM AT A SITE OBJECT",14,Color.white);
                TapeLine(new Rect(14,619,265,22),$"LANES {bookRoutes}   BOX {bookWalls}   BAY {bookBays}",14,ValleyOsd.Cyan);
                TapeLine(new Rect(14,641,265,21),bookSpawns?"WHITE FOOT   CYAN B   GOLD C":"WASD   Q E   SHIFT   RMB",13,Color.white);
                TapeLine(new Rect(14,663,265,21),bookNav?"CYAN OPEN   RED SHUT":"SELECT VIEW / AIM TO READ",13,Color.white);
                TapeLine(new Rect(14,685,265,21),bookNav?"GOLD   CHANGED FOOTPRINT":"F10   BACK TO PLAY",13,ValleyOsd.Yellow);
            }
            bool Key(int x,int y,string text,bool on=false)=>MatchKey(new Rect(17+x*133,y,127,30),text,on,14);
            if(Key(0,130,"WALK",deskLens==0))BookView(0);
            if(Key(1,130,"OVERHEAD",deskLens==1))BookView(1);
            if(Key(0,164,"FREE CAM",deskLens==2&&bookMode==2))BookView(2);
            if(Key(1,164,"NPC PLANS",debugOrders))debugOrders=!debugOrders;
            if(debugOrders&&Event.current.type==EventType.Repaint){
                bool save=debugSites;debugSites=false;
                DeskMarkers(sides[debugTeam%sides.Length]);debugSites=save;
            }
            if(Key(0,198,"CAR CAM",bookMode==3))BookView(3);
            if(Key(1,198,"BIKE CAM",bookMode==4))BookView(4);
            if(Key(0,278,"PREV SHOT"))BookVisit(bookPost-1);
            if(Key(1,278,"NEXT SHOT"))BookVisit(bookPost+1);
            if(Key(0,312,"GO TO"))BookVisit(bookPost);
            if(Key(1,312,"SPAWNS",bookSpawns))bookSpawns=!bookSpawns;
            if(Key(0,346,"MARK A",bookAnchorSet))BookMark();
            if(Key(1,346,"CLEAR"))bookAnchorSet=false;
            if(Key(0,380,"ROUTES",bookNav))bookNav=!bookNav;
            if(Key(1,380,bookWide?"CAR LANES":"FOOT LANES",bookWide)){bookWide=!bookWide;bookNav=true;}
            if(Key(0,414,"COLLISION",bookHits))bookHits=!bookHits;
            if(Key(1,414,"HEALTH",bookWear))bookWear=!bookWear;
            if(Key(0,448,"HIT STAGE"))BookDamage();
            if(Key(1,448,"REPAIR ALL")){
                ValleyQuarter.Site.RestoreCourt();bookNote="COURT RESTORED";
            }
            if(Key(0,554,"WEATHER"))BookWeather(false);
            if(Key(1,554,"TIME OF DAY"))BookWeather(true);
            if(Key(0,588,aiStopped?"RUN NPC":"PAUSE NPC",aiStopped))aiStopped=!aiStopped;
            if(Key(1,588,"RESTART")){BookClose();Menu.Replay(0);}
            return true;
        }
        ValleyYardItem FrameFitting(ValleyQuarter lot){
            foreach(var item in lot.fittings){
                if(!item||item.kind!="Bin"||item.solids.Count==0||item.Load>0)continue;
                var target=item.solids[0].bounds.center;
                for(int k=0;k<12;k++){
                    var rot=Quaternion.Euler(0,k*30f,0);
                    var eye=target+Vector3.up*.84f+rot*Vector3.forward*1.98f;
                    var direction=target-eye;
                    if(Physics.CheckSphere(eye,.24f,player.interactionMask,QueryTriggerInteraction.Ignore)||
                       !Physics.Raycast(eye,direction.normalized,out var solid,direction.magnitude,player.interactionMask,QueryTriggerInteraction.Ignore)||
                       !solid.collider.TryGetComponent<ValleyYardContact>(out var link)||link.item!=item)continue;
                    var orient=Quaternion.LookRotation(direction);
                    deskYaw=orient.eulerAngles.y;deskPitch=Mathf.DeltaAngle(0,orient.eulerAngles.x);
                    strategic.transform.SetPositionAndRotation(eye,orient);
                    BookProbe();
                    if(bookFocus==item)return item;
                }
            }
            return null;
        }
        internal bool BookChecksPassed {get;private set;}
        internal IEnumerator ReviewBook(Action<string> save){
            BookChecksPassed=false;
            if(!DeskEnabled||!MatchLive||!ValleyQuarter.Live||Active||player.Health<=0){
                Debug.LogError("BOOK needs active district sandbox");yield break;
            }
            var lot=ValleyQuarter.Site;
            var wait=new WaitForEndOfFrame();
            bool savedAI=aiStopped;
            var before=player.transform.position;
            var sky=ValleyWeather.Today;
            int stops=0,points=0,conditions=0,bays=0,routes=0,boxes=0;
            bool ok=true;
            try{
                debugMatch=bookOpen=bookSpawns=true;
                aiStopped=true;
                ok&=BookView(1);
                yield return null;yield return null;yield return wait;
                save?.Invoke("Studio-HQ");
                bays=bookBays;
                float overhead=Vector3.Dot(BookLens.transform.forward,Vector3.down);
                ok&=overhead>.99f;
                bookSpawns=false;
                for(int i=0;i<lot.Sheet.shots.Length;i++){
                    if(!BookVisit(i)){Debug.LogWarning("BOOK unavailable "+lot.Sheet.shots[i].time);continue;}
                    stops++;
                    if(i%6!=1)continue;
                    bookNav=true;bookWide=(i/6%2==1);bookHits=bookWear=i%12==1;
                    deskPitch=16;
                    yield return null;yield return null;yield return wait;
                    if(bookHit){
                        points++;
                        BookMark();
                    }
                    routes=Mathf.Max(routes,bookRoutes);boxes=Mathf.Max(boxes,bookWalls);
                    save?.Invoke("Studio-Stop-"+lot.Sheet.shots[i].time);
                }
                // Select what the centre ray actually sees. In a row of bins a
                // neighbour may occlude the first bin in the placement list.
                bookAnchorSet=false;bookNav=false;bookHits=false;bookWear=true;
                bookFocus=null;
                var focus=FrameFitting(lot);
                if(!focus){ok=false;Debug.LogError("STUDIO no isolated target");}
                else{
                    yield return null;yield return wait;
                    BookProbe();
                    if(bookFocus!=focus){ok=false;Debug.LogError("STUDIO occluded target "+focus.key);}
                    save?.Invoke("Studio-Hit-Intact");
                    for(int i=0;i<4&&bookFocus==focus;i++){
                        var previous=focus.state;
                        BookDamage();
                        if(previous!=focus.state)conditions++;
                        yield return null;yield return wait;
                        Debug.Log($"STUDIO impact={i} target={focus.key} state={focus.state} hp={focus.toughness-focus.Load:F2}");
                        save?.Invoke("Studio-Hit-"+i);
                    }
                    ok&=focus.Load>=focus.toughness&&!focus.solids[0].enabled;
                    lot.RestoreCourt();ok&=focus.Load<=0&&focus.solids[0].enabled;
                    bookFocus=null;bookWear=false;
                }
                SetFloorDesk(true);
                bookAudit=1;bookAuditTotal=bookAuditGaps=0;
                for(int i=0;i<32&&bookAudit>0;i++)yield return null;
                bool pathCheck=bookAudit==0&&bookAuditTotal>250;
                foreach(int number in new[]{301,317,801,900}){
                    ChooseWing(0,number);
                    bookLanding=FocusWing.top;bookPath=true;
                    bool visit=VisitFloor(false);
                    pathCheck&=visit;
                    yield return null;yield return null;yield return wait;
                    Debug.Log($"STUDIO LEVEL building={number} floor={bookLanding} view={visit} lift={ValleyLift.Find(number)?.Status}");
                    save?.Invoke("Studio-Level-"+number);
                }
                SetFloorDesk(false);
                ok&=pathCheck;
                Debug.Log($"STUDIO HALLS sampled={bookAuditTotal} occupied={bookAuditGaps} camera={pathCheck}");
                ok&=BookVisit(0);
                for(int i=0;i<4;i++){
                    ok&=BookWeather(false);
                    if(i<3)ok&=BookWeather(true);
                    yield return null;yield return wait;
                    save?.Invoke("Studio-Light-"+i);
                }
                ok&=sky==ValleyWeather.Today;
                ok&=BookView(0);
                ok&=player.view.enabled&&!strategic.enabled&&
                    (before-player.transform.position).sqrMagnitude<1;
                ok&=stops==lot.Sheet.shots.Length&&bays>0&&points>0&&routes>0&&boxes>0&&conditions==4;
                Debug.Log($"STUDIO overhead={overhead:F3} climate={sky}/{ValleyWeather.Today} walk={player.view.enabled} strategic={strategic.enabled} shift={Vector3.Distance(before,player.transform.position):F3}");
                Debug.Log($"MAP STUDIO stops={stops}/{lot.Sheet.shots.Length} pads={bays} aim={points} cells={routes} volumes={boxes} strikes={conditions} pass={ok}");
                BookChecksPassed=ok;
            }finally{
                DeskCamera(0);BookClose();bookWear=bookSpawns=bookNav=bookHits=false;
                debugMatch=false;aiStopped=savedAI;
            }
        }
    }
}
