using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    // Slide 41 image101 background and dark trim, image104 selection highlight.
    internal static class ValleyOsd
    {
        internal static readonly Color Blue=new Color32(0,2,200,255);
        internal static readonly Color Shade=new Color32(1,0,69,255);
        internal static readonly Color Yellow=new Color32(234,248,85,255);
        internal static readonly Color Cyan=new Color32(134,240,221,255);
        internal static readonly Color Menu=new Color32(26,28,168,255);
    }

    // Registers the marked reference to two landmarks already present in the scene.
    // The screenshot supplies horizontal positions only.
    [Serializable]
    internal sealed class ValleyStrategicLayout
    {
        [Serializable] internal sealed class Anchor { public string landmark; public Vector2 pixel; }
        [Serializable] internal sealed class Point { public string id; public Vector2 pixel; public bool available;
            public int sector; public float radius,height,value,radiusEast,radiusSouth;
            public int bikeLimit,vehicleLimit;
            public string[] links; public bool noSupply,noParking; }
        public float metresPerPixel,countdown;
        public Vector2 northWest,southEast;
        public Anchor[] anchors;
        public Point[] points;
        public Vector2[] escortPath;

        Vector2 east,south,origin,pixelOrigin;
        internal Vector3 North=>new(-south.x,0,-south.y);
        internal bool Register(ValleyManifest map)
        {
            if(anchors?.Length!=2||points==null||metresPerPixel<=0||map.landmarks==null)return false;
            var a=Array.Find(map.landmarks,item=>item.id==anchors[0].landmark);
            var b=Array.Find(map.landmarks,item=>item.id==anchors[1].landmark);
            if(a==null||b==null)return false;
            var world=ValleyManifest.Point(a.at);
            var delta=ValleyManifest.Point(b.at)-world;
            var image=anchors[1].pixel-anchors[0].pixel;
            east=new Vector2(image.x*delta.x-image.y*delta.z,image.x*delta.z+image.y*delta.x).normalized;
            if(east.sqrMagnitude<.9f)return false;
            south=new Vector2(east.y,-east.x);
            origin=new(world.x,world.z);pixelOrigin=anchors[0].pixel;
            return true;
        }

        internal Vector3 World(Vector2 pixel)
        {
            var offset=(pixel-pixelOrigin)*metresPerPixel;
            var p=origin+east*offset.x+south*offset.y;
            return new(p.x,ValleyCitadel.Live?ValleyCitadel.HeightAt(p.x,p.y):0,p.y);
        }

        internal Vector2 Pixel(Vector3 world)
        {
            var offset=new Vector2(world.x,world.z)-origin;
            return pixelOrigin+new Vector2(Vector2.Dot(offset,east),Vector2.Dot(offset,south))/metresPerPixel;
        }

        internal bool Contains(Vector3 world)
        {
            var p=Pixel(world);
            return p.x>=northWest.x-.003f&&p.x<=southEast.x+.003f&&p.y>=northWest.y-.003f&&p.y<=southEast.y+.003f;
        }
    }

    public sealed partial class ValleyStrategicView : MonoBehaviour
    {
        [Min(.1f)] public float captureRadius=8, captureSeconds=15;
        internal float ControlRadius=>player&&player.Teams?captureRadius*1.5f:captureRadius;
        internal sealed class Occupation
        {
            public float balance;
            public int owner;
            public bool contested;
            public bool Step(bool friendly,bool hostile,float step)
            {
                contested=friendly&&hostile;
                if(contested)return false;
                int target=friendly?1:hostile?-1:owner;
                balance=Mathf.MoveTowards(balance,target,step);
                if(owner*balance<=0)owner=0;
                if(Mathf.Abs(balance)<1 || owner==target)return false;
                owner=target;
                return true;
            }
        }

        readonly System.Collections.Generic.Dictionary<string,Occupation> scores=new();
        readonly System.Collections.Generic.Dictionary<Transform,bool> participants=new();
        // Additional actors register on spawn and leave on death or despawn.
        public void SetParticipant(Transform actor,bool hostile,bool alive)
        {
            if(!actor||actor==player.transform)return;
            if(alive)participants[actor]=hostile;
            else participants.Remove(actor);
        }
        readonly ValleyCharacterDemo[] roster=new ValleyCharacterDemo[ValleyPlayer.PatrolCapacity];
        float nextOrders;
        internal bool Retaking {get;private set;}
        internal bool Secured {get;private set;}
        internal Vector3[] guardSites=new Vector3[5];
        internal void OrderRaids(){
            if(Managed){nextStrategy=0;return;}
            nextOrders=Time.time+2;
            Retaking=false;
            foreach(var site in sites)
                if(site.available&&site.counterSide==-1&&site.counterUntil>Time.time)Retaking=true;
            DispatchFront(GatherRaiders(false),1);
            int force=GatherRaiders(true);
            int held=0;
            foreach(var site in sites)
                if(site.available&&site.label.Length==1&&Score(site.label).owner==-1)
                    guardSites[held++]=site.marker;
            Secured=held==guardSites.Length;
            if(Secured){
                Retaking=false;
                for(int i=0;i<force;i++){roster[i].holdSector=false;roster[i].turnUntil=0;}
                // Reserve the five posts for infantry first, keeping mounted units mobile.
                // A dismount must not reshuffle the entire squad mid-route.
                int taken=0;
                for(int i=0;i<force;i++){
                    int prior=roster[i].GuardSlot;
                    if(prior>=0&&prior<force)taken|=1<<prior;
                }
                int slot=0;
                for(int pass=0;pass<2;pass++)
                    for(int i=0;i<force;i++){
                        var unit=roster[i];
                        if(unit.GuardSlot>=0&&unit.GuardSlot<force||(unit.patrolBike!=null)!=(pass==1))continue;
                        while((taken&(1<<slot))!=0)slot++;
                        unit.AssignGuard(slot++,guardSites);
                    }
                return;
            }
            for(int i=0;i<force;i++)roster[i].StandDown();
            DispatchFront(force,-1);
        }

        Rect SignalBounds(float scale,bool notice){
            float w=notice?Mathf.Min(Screen.width-8,400*scale):Mathf.Min(Screen.width-12,380*scale);
            float y=Screen.height*(notice?.18f:.245f);
            if(MatchLive){
                // The team strip uses a centred 960x720 canvas. Leave room
                // for its extra row and point awards, also in tall windows.
                float ui=Mathf.Min(Screen.width/960f,Screen.height/720f);
                float low=(Screen.height-720*ui)*.5f+148*ui;
                y=Mathf.Max(y,low+(notice?0:42*scale));
            }
            return new Rect((Screen.width-w)*.5f,y,w,(notice?38:54)*scale);
        }
        Rect RackBounds(float scale){
            float w=Mathf.Min(Screen.width-12,472*scale);
            return new Rect((Screen.width-w)*.5f,SignalBounds(scale,false).y,w,36*scale);
        }
        string OccupiedLabel(){
            if(player.InRange)return null;
            if(!Managed){
                foreach(var site in sites)if(site.available&&site.label.Length==1&&
                    (player.transform.position-site.marker).sqrMagnitude<=ControlRadius*ControlRadius)return site.label;
                return null;
            }
            // Share the actual control volume, floor and line-of-sight
            // verdict with the score tick. Territory uses its own tile HUD.
            int k=inPost[0];
            if(!MatchLive||!Rules.Posts||IsLand||(uint)k>=objectives.Count||!Alive(0))return null;
            var post=objectives[k];
            return !post.locked&&!post.disabled&&post.Contains(Where(0))?post.id:null;
        }
        void CaptureSignal(string label,float scale){
            var score=Score(label);
            bool secured=score.balance>=1;
            bool neutralizing=score.balance<0;
            float progress=neutralizing?1+score.balance:score.balance;
            var tint=score.contested?Color.white:ValleyOsd.Yellow;
            string status=score.contested?"CONTESTED":secured?"SECURED":neutralizing?"NEUTRALIZING":"CAPTURING";
            var box=SignalBounds(scale,false);
            float w=box.width;
            Panel(box,ValleyOsd.Shade,tint);
            Print(new Rect(box.x,box.y,w,40*scale),caption,21*scale,tint,
                label+"   "+status+"   "+Mathf.FloorToInt(progress*100)+"%");
            var old=GUI.color;
            GUI.color=ValleyOsd.Blue;
            var track=new Rect(box.x+12*scale,box.yMax-12*scale,w-24*scale,6*scale);
            GUI.DrawTexture(track,Texture2D.whiteTexture);
            track.width*=progress;
            GUI.color=tint;
            GUI.DrawTexture(track,Texture2D.whiteTexture);
            GUI.color=old;
        }
        float announcement;
        string message;
        internal string Home {get;private set;}
        internal string EnemyHome=>Home==null?null:Home=="NE HQ"?"SW HQ":"NE HQ";
        // The old valley radius covers stair cores on both sides of the
        // housing estate. Keep the spawn bays and their 13 m pads protected
        // without reserving any of the residential towers for just one side.
        // The west loop passes between two inhabited galleries. Keep the
        // whole exclusion disc on the road and its reserved forecourt.
        internal static float ProtectedRadius=>ValleyBlock.Active?14f:ValleyBlock.Citadel?17f:50f;
        internal bool Restricted(Vector3 at,bool hostile){
            if(Home==null||!RunningSession||Managed&&(Rules.Individual||Rules.mode is BattleKind.CaptureTheFlag or BattleKind.Tag or BattleKind.MultiFaction or BattleKind.Escort or BattleKind.TreasureHunt))return false;
            var delta=at-MarkerFor(hostile?Home:EnemyHome);
            return delta.x*delta.x+delta.z*delta.z<ProtectedRadius*ProtectedRadius;
        }
        internal bool CanSpawn(string id,bool hostile=false){
            if(Managed)return MatchCanSpawn(id,hostile?(PlayerTeam+1)%sides.Length:PlayerTeam,!hostile);
            if(id=="NAJIN")return RunningSession&&Solo&&!hostile;
            if(!RunningSession||!scores.TryGetValue(id,out var score))return false;
            if(Home==null)return !hostile&&(id=="SW HQ"||id=="NE HQ");
            if(id.Length>1)return id==(hostile?EnemyHome:Home);
            return score.owner==(hostile?-1:1);
        }
        internal Occupation Score(string id)=>scores[id];

        internal int ScoreGap(bool rabbit){
            int gap=0;
            foreach(var s in sites)if(s.available&&s.label.Length==1)
                gap+=Score(s.label).owner*(rabbit==HomeRabbit?-1:1);
            return gap;
        }
        void CreditSite(Site site,bool away,bool present,float radius2,ValleyPlayer.Credit reason){
            if(!away&&present)player.Award(player.account,HomeRabbit,reason);
            foreach(var n in player.rivals)
                if(n&&!n.Fallen&&n.Health>0&&n.Opposition==away&&(n.Position-site.marker).sqrMagnitude<=radius2)
                    player.Award(n.wallet,n.Rabbit,reason);
        }
        void CaptureSites(float dt)
        {
            if(Managed){announcement=Mathf.Max(0,announcement-dt);return;}
            if(!RunningSession||player.Paused&&!StagingBattle)return;
            announcement=Mathf.Max(0,announcement-dt);
            float radius2=ControlRadius*ControlRadius;
            foreach(var site in sites)
            {
                if(!site.available||site.label.Length!=1)continue;
                bool friendly=!Active&&!Solo&&player.Health>0&&!player.InRange&&
                    (player.transform.position-site.marker).sqrMagnitude<=radius2;
                bool present=friendly;
                int homeCount=friendly?1:0,awayCount=0;
                bool hostile=false,fast=friendly&&player.Car&&player.Car.Scout;
                foreach(var rival in player.rivals){
                    if(!rival||rival.Fallen||rival.Health<=0||(rival.Position-site.marker).sqrMagnitude>radius2)continue;
                    if(rival.Opposition){hostile=true;awayCount++;}else{friendly=true;homeCount++;}
                    if(rival.armor&&rival.armor.Scout)fast=true;
                }
                foreach(var entry in participants)
                {
                    if(!entry.Key||!entry.Key.gameObject.activeInHierarchy||
                        (entry.Key.position-site.marker).sqrMagnitude>radius2)continue;
                    if(entry.Value)hostile=true;else friendly=true;
                }
                if(player.rideTest)FieldTrace.AtPost(site.label[0],HomeRabbit,homeCount,awayCount,dt);
                if(friendly&&hostile&&Mathf.Abs(homeCount-awayCount)>=2){
                    friendly=homeCount>awayCount;hostile=!friendly;
                }
                int previous=Score(site.label).owner;
                var changed=Score(site.label).Step(friendly,hostile,dt*(fast?1.6f:1)*Mathf.Min(2,1+.28f*Mathf.Max(0,homeCount+awayCount-1))/Mathf.Max(.1f,captureSeconds*(player.Teams?.67f:1f)));
                if(previous!=0&&Score(site.label).owner!=previous){
                    CreditSite(site,previous>0,present,radius2,ValleyPlayer.Credit.Neutral);
                    site.counterSide=previous;site.counterUntil=Time.time+30;
                    nextOrders=0;
                }
                if(changed)CreditSite(site,hostile,present,radius2,ValleyPlayer.Credit.Capture);
                if(Secured&&Score(site.label).owner!=-1)nextOrders=0;
                if(!changed)continue;
                site.counterSide=hostile?1:-1;
                site.counterUntil=Time.time+90;
                nextOrders=0;
                player.Mobilize();
                FieldTrace.Record($"FRONT capture {site.label} side={Score(site.label).owner} time={Time.time:F1}");
                announcement=3;
                message=Solo?site.label+(hostile?" RABBIT":" BEAR"):site.label+(hostile?" LOST":" SECURED");
            }
            if(Time.time>=nextOrders)OrderRaids();
        }

        enum Stage { Inactive, Selecting, Countdown, Aligning, Descending, Riding, Ascending, Observing }
        sealed class Site
        {
            public string label;
            public Vector3 marker,ground;
            public Rect cycleRect,combatRect,planPin,airRect,airButton,cycleButton,combatButton;
            public int assigned,counterSide;
            public float counterUntil;
            public bool available;
        }
        ValleyPlayer player;
        ValleyStrategicLayout layout;
        Camera strategic;
        internal static Camera Overhead {get;private set;}
        AudioListener strategicListener,playerListener;
        Site[] sites;
        Site selected;
        Stage stage;
        bool fullscreen;
        float elapsed,overviewDatum,groundFog;
        bool ownsFog;
        Vector3 overview,from,overSite,eye;
        Quaternion down,fromRotation,eyeRotation;
        public bool Active=>stage!=Stage.Inactive;
        internal bool RunningSession {get;private set;}
        internal Camera OverviewCamera=>strategic;
        internal int AvailableSites=>sites==null?0:Array.FindAll(sites,item=>item.available).Length;
        internal Vector3 MarkerFor(string id){
            foreach(var site in sites)if(site.label==id)return site.marker;
            throw new ArgumentException("Unknown strategic point",nameof(id));
        }
        internal Vector3 SelectedGround=>selected?.ground??Vector3.zero;
        internal string Phase=>stage.ToString();

        internal bool Initialize(ValleyPlayer owner)
        {
            player=owner;
            var data=Resources.Load<TextAsset>("HwayangStrategic");
            if(!data)return false;
            layout=JsonUtility.FromJson<ValleyStrategicLayout>(data.text);
            if(!layout.Register(player.world.Map))return false;
            var cameraObject=new GameObject("Strategic valley camera");
            cameraObject.transform.SetParent(transform.parent,false);
            strategic=cameraObject.AddComponent<Camera>();
            Overhead=strategic;
            strategic.CopyFrom(player.view);
            strategic.rect=new Rect(0,0,1,1);
            strategic.nearClipPlane=.07f;
            strategic.farClipPlane=Mathf.Max(strategic.farClipPlane,2800);
            strategic.depth=player.view.depth+1;
            strategic.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            strategic.enabled=false;
            playerListener=player.view.GetComponent<AudioListener>();
            strategicListener=cameraObject.AddComponent<AudioListener>();
            strategicListener.enabled=false;
            return true;
        }

        internal bool StagingBattle=>Locked&&Active&&!Riding&&!MapPaused;
        internal bool Reserved(string site,bool combat)=>StagingBattle&&!Solo&&selected!=null&&
            selected.label==site&&(combat?houseSelected:cycleSelected);

        // Start once on selection. Changing the kit or closing the setup menu keeps the same match.
        void StartField(){
            if(!RunningSession||Home!=null||selected==null)return;
            Home=Solo?"SW HQ":selected.label;
            SelectHeadquarters();
            player.GetComponent<ValleyNajin>()?.Redress();
            deployedWings=0;nextRelief[0]=nextRelief[1]=Time.time+12;PrepareContact();
            player.SelectPatrolBase(selected.label);
            player.Mobilize();
            player.StageCombat(true);
            nextOrders=0;
        }

        internal bool Begin(bool useFullscreen)
        {
            if(!strategic||Active)return false;
            FieldStartup.Stamp("theatre");
            if(!player.OpenTheatre(out layout)){matchWarning="MAP REGISTRATION FAILED";return false;}
            if(Menu)Menu.FitViewDistance();
            strategic.farClipPlane=FieldDisplay.ViewDistance(Mathf.Max(2800,player.view.farClipPlane));
            FieldStartup.Stamp("sites");
            guardSites=new Vector3[Array.FindAll(layout.points,p=>p.available&&p.id.Length==1).Length];
            RefreshSites();
            if(AvailableSites==0){matchWarning= "NO SAFE DEPLOYMENT SITES";return false;}
            FieldStartup.Stamp("battleRules");
            if(!PrepareBattle())return false;
            FieldStartup.Stamp("climate");
            houseSelected=false;Home=null;selected=null;cycleSelected=blocked=false;
            ClearDrop();hasLastDrop=false;
            nextOrders=0;Retaking=Secured=false;
            foreach(var site in sites){scores[site.label]=new Occupation();site.counterUntil=0;site.counterSide=0;}
            player.BeginAccounts();
            RunningSession=true;fullscreen=useFullscreen;
            var climate=GetComponent<ValleyWeather>()??gameObject.AddComponent<ValleyWeather>();
            climate.Roll(player);
            if(Managed&&Rules.weather>=0&&Rules.weather<=2)climate.SetSky((ValleyWeather.Sky)Rules.weather);
            player.exposure=ValleyExposure.Bind(player,player,true);
            player.ResetPhone();ValleyRoundClock.Begin(climate);
            if(!FieldUniform.Chosen)FieldUniform.Wear(FieldRole.Bear,player);
            player.world.Map.StrategicBounds=layout;
            FieldStartup.Stamp("survey");
            EnableCamera();
            PlaceOverview();
            CaptureSurvey();
            Enter(Stage.Selecting);
            if(Solo)PickRole(FieldRole.Najin,true);else if(RandomInsertion)PrepareDrop();
            FieldStartup.Stamp("deployMap");
            return true;
        }

        internal void ReturnAfterDeath()
        {
            if(Active||!RunningSession)return;
            if(Managed&&members!=null&&player.Health<=0&&members[0].deployments>0&&!members[0].dead)
                Death(members[0]);
            if(deskLens!=0)DeskCamera(0);
            CancelFlight();
            BookClose();debugMatch=false;
            announcement=0;
            if(!Managed)foreach(var score in scores.Values)score.Step(false,false,2);
            from=player.view.transform.position;
            fromRotation=player.view.transform.rotation;
            EnableCamera();
            strategic.transform.SetPositionAndRotation(from,fromRotation);
            floorAscent=ValleyBlock.Active&&ValleyTower.TryLocate(player.transform.position,out _,out _,out _);
            Enter(Stage.Ascending);
            player.StageCombat(true);
        }

        void RefreshSites()
        {
            var boundsCenter=layout.World((layout.northWest+layout.southEast)*.5f);
            down=Quaternion.LookRotation(Vector3.down,layout.North);
            // The summit grades are well above y=0. Keep the orbit origin
            // midway between the two HQs, including after a screen resize.
            if(ValleyBlock.Citadel){
                var south=Array.Find(layout.points,p=>p.id=="SW HQ");
                var north=Array.Find(layout.points,p=>p.id=="NE HQ");
                if(south!=null&&north!=null){
                    var mid=(layout.World(south.pixel)+layout.World(north.pixel))*.5f;
                    boundsCenter+=layout.North*Vector3.Dot(mid-boundsCenter,layout.North);
                    boundsCenter.y=mid.y;
                }
            }
            overviewDatum=boundsCenter.y;
            overview=boundsCenter+Vector3.up*OverviewHeight();
            sites=Array.ConvertAll(layout.points,point=>
            {
                scores.TryAdd(point.id,new Occupation());
                var site=new Site{label=point.id,marker=layout.World(point.pixel)};
                if(FindGround(site.marker,false,out var surface))
                    site.marker.y=surface.y+.3f;
                if(point.available&&FindSpawn(site.marker,out site.ground))
                    site.available=true;
                return site;
            });
            AppendMatchSites();
        }

        float OverviewHeight()
        {
            float aspect=Mathf.Max(.4f,Screen.width/(float)Mathf.Max(1,Screen.height));
            float halfFov=strategic.fieldOfView*Mathf.Deg2Rad*.5f;
            var meters=(layout.southEast-layout.northWest)*layout.metresPerPixel;
            return Mathf.Max(meters.y,meters.x/aspect)*.55f/Mathf.Tan(halfFov)+66;
        }

        internal bool FindSpawn(Vector3 at,out Vector3 ground)
        {
            if(FindGround(at,true,out ground))return true;
            for(int ring=1;ring<=8;ring++)
                for(int step=0;step<16;step++)
                {
                    float radians=step*Mathf.PI/8;
                    var sample=at+new Vector3(Mathf.Cos(radians),0,Mathf.Sin(radians))*(ring*3);
                    if(layout.Contains(sample)&&FindGround(sample,true,out ground))return true;
                }
            return false;
        }

        RaycastHit[] landingHits=new RaycastHit[16];
        sealed class GroundDistance:System.Collections.Generic.IComparer<RaycastHit>{
            internal static readonly GroundDistance Shared=new GroundDistance();
            public int Compare(RaycastHit a,RaycastHit b)=>a.distance.CompareTo(b.distance);
        }
        bool FindGround(Vector3 at,bool walkable,out Vector3 ground)
        {
            ground=default;
            if(walkable&&ValleyCitadel.Live&&!ValleyCitadel.Spawnable(at))return false;
            var ray=new Vector3(at.x,350,at.z);
            int count;
            // A blocked launch can check thousands of positions. Keep the
            // original nearest-first rule, including every layer of a tall site.
            for(;;){
                count=Physics.RaycastNonAlloc(ray,Vector3.down,landingHits,500,player.interactionMask,QueryTriggerInteraction.Ignore);
                if(count<landingHits.Length)break;
                if(landingHits.Length>=128){
                    landingHits=Physics.RaycastAll(ray,Vector3.down,500,player.interactionMask,QueryTriggerInteraction.Ignore);
                    count=landingHits.Length;
                    Array.Resize(ref landingHits,Math.Max(128,count+8));
                    break;
                }
                Array.Resize(ref landingHits,landingHits.Length*2);
            }
            if(count>1)Array.Sort(landingHits,0,count,GroundDistance.Shared);
            for(int hitIndex=0;hitIndex<count;hitIndex++)
            {
                var hit=landingHits[hitIndex];
                if(hit.collider.transform.IsChildOf(player.transform)||hit.rigidbody)continue;
                if(!walkable){ground=hit.point;return true;}
                var surface=hit.collider.GetComponent<ValleySurface>();
                if(ValleyCitadel.Live&&(!surface||surface.bank!="terrain"))continue;
                if(!surface||surface.bank is not ("terrain" or "outdoorStone" or "outdoorPath" or "outdoorGravel" or "asphalt")||
                    hit.normal.y<.72f||player.world.Map.RiverAbove(hit.point+Vector3.up*.15f))continue;
                if(Physics.CheckCapsule(hit.point+Vector3.up*.40f,hit.point+Vector3.up*1.42f,.28f,
                    player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                // The final descent stays over the spawn. Reject low overhead obstructions.
                if(Physics.Raycast(hit.point+Vector3.up*1.9f,Vector3.up,23,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                ground=hit.point;
                return true;
            }
            return false;
        }

        void EnableCamera()
        {
            player.Pause(true);
            player.Equipment.StowImmediately();
            player.view.enabled=false;
            strategic.enabled=true;
            if(playerListener)
            {
                playerListener.enabled=false;
                strategicListener.enabled=true;
                AudioListener.pause=false;
            }
            groundFog=RenderSettings.fogDensity;
            ownsFog=true;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        void PlaceOverview()
        {
            strategic.transform.SetPositionAndRotation(overview,down);
            if(ownsFog)ApplyFog();
        }

        void Enter(Stage state){stage=state;elapsed=0;}
        static float Smooth(float t)=>Mathf.SmoothStep(0,1,t);

        internal bool Select(string id)
        {
            if(stage!=Stage.Selecting&&stage!=Stage.Countdown)return false;
            var candidate=RandomInsertion?dropTicket:id=="NAJIN"?selected:Array.Find(sites,site=>site.label==id);
            if(candidate==null||candidate.label!=id||!candidate.available||!CanSpawn(id))return false;
            // Legacy freeplay has HQ-only bicycle storage. A managed map may
            // explicitly grant one or two bicycle positions on a captured site.
            if(cycleSelected&&id.Length==1&&(!Managed||!EquipmentAllowed(id,1)||player.AvailableCycles(id)<=0))return false;
            selected=candidate;
            StartField();
            if(Managed&&!firstSpawn)State=BattlePhase.Countdown;
            ResetLanding();
            if(!cycleSelected&&!houseSelected&&!AirSelected)player.PrepareHandset();
            Enter(Stage.Countdown);
            return true;
        }

        internal bool ManualClock { get; set; }
        internal bool MapPaused {get;private set;}
        internal int PauseFrame {get;private set;}=-1;
        internal void ToggleMapPause(){
            if(!Active||!Menu||Menu.InDeploymentSetup)return;
            PauseFrame=Time.frameCount;
            MapPaused=!MapPaused;
            if(MapPaused){
                player.Pause(true);
                Time.timeScale=0;
                AudioListener.pause=true;
                Menu.OpenMapPause();
            }else{
                if(Riding)player.PlayTape(fullscreen);
                else if(StagingBattle)Time.timeScale=1;
                AudioListener.pause=false;
            }
        }
        void Update()
        {
            using var frameTimer=new FieldTrace.Measurement("StrategicView.Update");
            bool trace=!ReferenceEquals(EntryTrace,null)&&EntryTrace&&EntryTrace.enabled;
            double begin=trace?Time.realtimeSinceStartupAsDouble:0;
            MatchUpdate();CheckSurvey();
            double updates=trace?Time.realtimeSinceStartupAsDouble:0;
            if(MatchEnded)return;
            if(!ManualClock){
                if(stage!=Stage.Observing&&Active&&!MenuIntercept&&Input.GetKeyDown(KeyCode.Escape)&&!MapPaused&&PauseFrame!=Time.frameCount&&Menu&&!Menu.InDeploymentSetup)
                    ToggleMapPause();
                if(MapPaused||PauseFrame==Time.frameCount)return;
                if(stage==Stage.Selecting){
                    player.StageBicycles();
                    if(!MenuIntercept&&(Input.GetMouseButtonDown(0)||Input.GetMouseButton(0)&&!houseSelected&&!cycleSelected&&!AirSelected)){
                        var pointer=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y);
                        if(!PickAir(pointer)&&!PickCombat(pointer))PickCycle(pointer);
                    }
                }
                if(RunningSession&&(Active||!player.Paused))player.FleetTick(Managed&&!Active?Time.deltaTime:Time.unscaledDeltaTime);
                double fleetAt=trace?Time.realtimeSinceStartupAsDouble:0;
                Advance(Time.unscaledDeltaTime);
                if(trace)EntryTrace.Strategy(begin,updates,fleetAt,Time.realtimeSinceStartupAsDouble);
            }
        }

        internal void Advance(float dt)
        {
            if(MapPaused)return;
            if(StagingBattle&&(!Managed||MatchLive||State==BattlePhase.Countdown))player.Encounters(Mathf.Min(.05f,dt),true);
            if(!Active||StagingBattle){
                CaptureSites(dt);
                if(RunningSession&&(!player.Paused||StagingBattle))
                    foreach(var n in player.rivals)if(n)n.CheckHQ(this,Time.deltaTime);
                if(!Active)return;
            }
            elapsed+=dt;
            switch(stage)
            {
                case Stage.Riding:Chase(dt);break;
                case Stage.Selecting:
                    if(summitCamera)break;
                    overview.y=overviewDatum+OverviewHeight();
                    PlaceOverview();
                    break;
                case Stage.Countdown:
                    if(AirSelected){if(elapsed>=layout.countdown)FinishFlight();break;}
                    if(elapsed<Mathf.Max(0,layout.countdown)||!AwaitLanding())break;
                    ResetLanding();
                    from=strategic.transform.position;
                    overSite=new Vector3(selected.ground.x,overview.y,selected.ground.z);
                    eye=selected.ground+Vector3.up*player.view.transform.localPosition.y;
                    eyeRotation=Quaternion.LookRotation(layout.North,Vector3.up);
                    if(cycleSelected||houseSelected){
                        overSite=new Vector3(launch.x,overview.y,launch.z);
                        eye=launch-heading*4+Vector3.up*2;
                        eyeRotation=Quaternion.LookRotation(heading);
                    }
                    Enter(Stage.Aligning);
                    break;
                case Stage.Aligning:
                    strategic.transform.position=Vector3.Lerp(from,overSite,Smooth(elapsed/.8f));
                    if(elapsed>=.8f)Enter(Stage.Descending);
                    break;
                case Stage.Descending:
                    strategic.transform.position=Vector3.Lerp(overSite,eye,Smooth(elapsed/(FloorLanding?3.31f:3.5f)));
                    strategic.transform.rotation=Quaternion.Slerp(down,eyeRotation,Smooth((elapsed-2.45f)/1.05f));
                    if(elapsed>=(cycleSelected?3.24f:3.5f)){
                        double start=EntryTrace?Time.realtimeSinceStartupAsDouble:0;
                        FinishDescent();
                        if(EntryTrace)EntryTrace.Landing(Time.realtimeSinceStartupAsDouble-start);
                    }
                    break;
                case Stage.Ascending:
                    var high=new Vector3(from.x,overview.y,from.z);
                    strategic.transform.position=elapsed<2.6f?Vector3.Lerp(from,high,Smooth(floorAscent?(elapsed-.16f)/2.44f:elapsed/2.6f)):
                        Vector3.Lerp(high,overview,Smooth((elapsed-2.6f)/1.15f));
                    strategic.transform.rotation=Quaternion.Slerp(fromRotation,down,Smooth(elapsed/2.6f));
                    if(elapsed>=3.75f)
                    {
                        RefreshSites();PlaceOverview();selected=null;Enter(Stage.Selecting);if(Solo)PickRole(FieldRole.Najin);
                        else if(RandomInsertion)PrepareDrop();
                    }
                    break;
            }
            if(ownsFog)ApplyFog();
        }

        // Smoothly thin the high cloud column while pilots are choosing a
        // spawn. The ground fog, low fly-through and end film retain the weather.
        static readonly int surveyWeather=Shader.PropertyToID("_ValleySurveyClearance");
        float mapClarity;
        internal void RefreshReviewFog(){groundFog=RenderSettings.fogDensity;ApplyFog();}
        void ApplyFog()
        {
            float altitude=strategic.transform.position.y;
            float available=stage is Stage.Selecting or Stage.Countdown or Stage.Aligning or Stage.Ascending or Stage.Descending ?
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(135,325,altitude)):0;
            mapClarity=stage==Stage.Selecting?available:Mathf.MoveTowards(mapClarity,available,Time.unscaledDeltaTime*2.1f);
            Shader.SetGlobalFloat(surveyWeather,mapClarity);
            float high=Mathf.Lerp(.00040f,.000148f,mapClarity);
            RenderSettings.fogDensity=Mathf.Lerp(groundFog,Mathf.Min(high,groundFog*.22f),1-Mathf.Exp(-Mathf.Max(0,altitude-12)/56f));
        }

        void RestoreListenerAndFog()
        {
            if(ownsFog)RenderSettings.fogDensity=groundFog;
            mapClarity=0;Shader.SetGlobalFloat(surveyWeather,0);
            ownsFog=false;
            if(strategicListener&&strategicListener.enabled)
            {
                strategicListener.enabled=false;
                if(playerListener)playerListener.enabled=true;
            }
        }

        void FinishDescent()
        {
            if(!AwaitLanding())return;
            var bike=cycleSelected?player.IssueCycle(selected.label,launch,heading,false):null;
            if(cycleSelected&&!bike){WaitForLanding("RACK BUSY");return;}
            if(!houseSelected||Solo)PlaceCrew();
            if(houseSelected){
                var vehicle=Solo?ValleyHouseArmor.Spawn(player,launch,heading,kit):
                    player.IssueCombat(selected.label,launch,heading,kit,prepareDriver:PlaceCrew);
                if(!vehicle){WaitForLanding("MOTOR BAY BUSY");return;}
                player.SkipArrival();
                BeginFighting();
                if(Solo)player.account.Spend(DeploymentPrice);
                houseSelected=false;
                from=strategic.transform.position;fromRotation=strategic.transform.rotation;
                vehicle.RollingStart(guided:true);
                player.GetComponent<ValleyYunmi>().ThirdPerson=true;
                Enter(Stage.Riding);
                player.PlayTape(fullscreen);
                return;
            }
            BeginFighting();
            if(bike){
                from=strategic.transform.position;fromRotation=strategic.transform.rotation;
                player.SkipArrival();
                player.RideOut(bike);
                Enter(Stage.Riding);
                player.PlayTape(fullscreen);
                return;
            }
            strategic.enabled=false;
            RestoreListenerAndFog();
            player.view.enabled=true;
            Enter(Stage.Inactive);
            player.PlayTape(fullscreen);
            player.BeginPhone(FieldUniform.Role==FieldRole.Najin);
            DropVoice(!player.PhoneActive);
        }

        bool cycleSelected;
        Vector3 launch,heading;
        internal bool Riding=>stage==Stage.Riding;
        ValleyTape Menu=>player.view.GetComponent<ValleyTape>();

        internal bool Choose(string id,bool cycle,bool preview=false){
            if(RandomInsertion||Solo&&Locked)return false;
            if(cycle&&ValleyBlock.TrackOnly)return false;
            if(stage!=Stage.Selecting||!CanSpawn(id)||cycle&&player.AvailableCycles(id)==0)return false;
            var site=Array.Find(sites,x=>x.label==id&&x.available);
            if(site==null)return false;
            if(Solo)PickRole(FieldRole.Bear);
            CancelFlight();houseSelected=false;blocked=false;selected=site;
            cycleSelected=cycle;
            if(!preview)StartField();
            return true;
        }

        internal Vector3 Frontline(Vector3 at){
            Vector3 sum=Vector3.zero;
            int count=0;
            foreach(var site in sites)if(site.available&&!IsHq(site.label)){sum+=site.marker;count++;}
            var direction=Vector3.ProjectOnPlane((count>0?sum/count:overview)-at,Vector3.up);
            return direction.sqrMagnitude>.01f?direction.normalized:layout.North;
        }
        internal bool LaunchReserved=>stage is Stage.Countdown or Stage.Aligning or Stage.Descending && (cycleSelected||houseSelected);
        internal Vector3 LaunchPoint=>launch;
        internal Vector3 LaunchAxis=>heading;
        bool Runway(){
            var basePoint=Managed&&byLabel.TryGetValue(selected.label,out var post)?post.point:selected.ground;
            var toward=Frontline(basePoint);
            int longest=0;
            // Keep clearance beyond the camera handoff so the rider has time to steer.
            const int runwayLength=28;
            for(int i=0;i<17;i++)
            for(int lane=0;lane<7;lane++){
                var dir=Quaternion.AngleAxis((i%2==0?1:-1)*((i+1)/2)*10,Vector3.up)*toward;
                var offset=Vector3.Cross(Vector3.up,dir)*((lane+1)/2)*(lane%2==0?2:-2);
                if(!FindGround(basePoint+dir*5+offset,true,out var start))continue;
                if(!FitsDeparture(start,dir))continue;
                int length=OpenMetres(start,dir,houseSelected,runwayLength);
                if(length<=longest)continue;
                launch=start;heading=dir;longest=length;
                if(length==runwayLength)return true;
            }
            if(longest>=9)return true;
            // Check adjacent departure lanes if the centre is occupied.
            for(int radius=4;radius<=16;radius+=3)
            for(int i=0;i<24;i++){
                var probe=basePoint+Quaternion.Euler(0,15*i,0)*toward*radius;
                if(!layout.Contains(probe)||!FindGround(probe,true,out var bay))continue;
                // A perpendicular street can be the only clear exit.
                for(int bend=0;bend<3;bend++){
                    var dir=bend==0?toward:Vector3.Cross(Vector3.up,toward)*(bend==1?1:-1);
                    if(!FitsDeparture(bay,dir)||
                        OpenMetres(bay,dir,houseSelected,8)<8)continue;
                    launch=bay;heading=dir;return true;
                }
            }
            return false;
        }
        internal int DeploymentPrice=>ticket==AirTicket.Buy?Rules.AirPrice:houseSelected?ValleyPlayer.Price(kit):cycleSelected?ValleyPlayer.BicyclePrice:0;
        bool TooExpensive=>DeploymentPrice>BalanceAtDeploy+DeploymentAid;
        bool OutOfStock=>selected!=null&&!Solo&&
            (houseSelected&&player.AvailableCombat(selected.label)==0||cycleSelected&&player.AvailableCycles(selected.label)==0);
        bool blocked;
        internal bool Deploy(){
            if(stage!=Stage.Selecting||selected==null)return false;
            if(AirSelected)return ConfirmFlight();
            if(SelectedRestricted||OutOfStock||TooExpensive||!EquipmentAllowed(selected.label,houseSelected?kit.scout>0?3:2:cycleSelected?1:0))return false;
            ResetLanding();
            blocked=RandomInsertion?!TryDrop():(houseSelected||cycleSelected)&&!Runway();
            if(blocked&&RandomInsertion)landingReason="NO SAFE DROP   /   RETRY";
            return !blocked&&Select(selected.label);
        }

        void Chase(float dt){
            if(player.Bicycle)player.RollOut(dt);
            else if(player.Car)player.Car.RollForward(Mathf.Min(.05f,dt));
            var fp=player.view.transform;
            var target=player.transform.position+Vector3.up*1.13f;
            var chase=target-heading*3.8f+Vector3.up*.8f+Vector3.Cross(Vector3.up,heading)*.85f;
            float rise=Smooth(elapsed/.85f),blend=Smooth((elapsed-1.3f)/.85f);
            strategic.transform.SetPositionAndRotation(
                Vector3.Lerp(Vector3.Lerp(from,chase,rise),fp.position,blend),
                Quaternion.Slerp(Quaternion.Slerp(fromRotation,Quaternion.LookRotation(target-chase),rise),fp.rotation,blend));
            if(!player.Car&&(blend>.73f||!player.Bicycle))player.GetComponent<ValleyYunmi>().ThirdPerson=false;
            if(blend<1&&(player.Bicycle||player.Car))return;
            EndDeparturePace();
            if(player.Car)Debug.Log($"ROLLOUT scout={player.Car.Scout} speed={player.Car.Speed} advance={Vector3.Dot(player.Car.transform.position-launch,heading)} alignment={Vector3.Dot(heading,Frontline(launch))}");
            strategic.enabled=false;
            RestoreListenerAndFog();
            player.view.enabled=true;
            Enter(Stage.Inactive);
            cycleSelected=false;
            DropVoice();
        }

        internal Vector2 CycleCenter(string id)=>Array.Find(sites,x=>x.label==id).cycleRect.center;
        internal Vector2 CombatCenter(string id)=>Array.Find(sites,x=>x.label==id).combatRect.center;
        internal bool PickCombat(Vector2 pointer,bool preview=false){
            if(RandomInsertion||Solo||MapPaused||stage!=Stage.Selecting||Menu&&Menu.InDeploymentSetup)return false;
            foreach(var site in sites){
                if(!site.combatRect.Contains(pointer)||player.AvailableCombat(site.label)==0||!Choose(site.label,false,preview))continue;
                ChooseHouse();return true;
            }
            return false;
        }
        internal bool PickCycle(Vector2 pointer,bool preview=false){
            if(RandomInsertion||Solo||MapPaused||stage!=Stage.Selecting||Menu&&Menu.InDeploymentSetup)return false;
            foreach(var site in sites)
                if(site.cycleRect.Contains(pointer)&&Choose(site.label,true,preview))return true;
            return false;
        }
        Rect[] bayObstacles;
        int bayObstacleCount;
        static float MapScale=>Mathf.Clamp(Mathf.Min(Screen.width/1280f,Screen.height/720f),.65f,3f);
        // One projection and packing pass feeds drawing, hit testing and
        // geometry-only audits. No UI functions are needed to compute a bay.
        void PlanBays(Camera camera,float scale,Matrix4x4 ui){
            if(bayObstacles==null||bayObstacles.Length<sites.Length*2)bayObstacles=new Rect[sites.Length*2];
            bayObstacleCount=0;
            float h=38*scale;
            foreach(var site in sites){
                site.planPin=site.airRect=site.airButton=site.cycleRect=site.combatRect=site.cycleButton=site.combatButton=default;
                if(!MapSite(site,out var post))continue;
                var s=camera.WorldToScreenPoint(TacticalSite(site,post));
                if(s.z<camera.nearClipPlane||!camera.pixelRect.Contains(new Vector2(s.x,s.y)))continue;
                float w=PinWidth(site.label,h,post?.level);
                site.planPin=new Rect(s.x-.5f*w,Screen.height-s.y-.5f*h,w,h);
                // A former street letter can now be a floor pin. Reserve
                // all fixed labels (including both HQs) before moving
                // indoor ones, regardless of their order in the chart.
                if(post==null||!post.InBuilding)bayObstacles[bayObstacleCount++]=site.planPin;
            }
            if(Managed)foreach(var site in sites){
                if(site.planPin.width<=0||!byLabel.TryGetValue(site.label,out var post)||!post.InBuilding)continue;
                site.planPin=RoomPin(site.planPin,scale);
                bayObstacles[bayObstacleCount++]=site.planPin;
            }
            foreach(var site in sites){
                if(site.planPin.width<=0||!site.available||!CanSpawn(site.label)||(!BayOpen(site.label)&&!AirPad(site)))continue;
                PlaceFleet(site,site.planPin,scale,ui);
            }
        }
        void PlaceFleet(Site site,Rect pin,float scale,Matrix4x4 ui){
            bool cycle=DepotLimit(site.label,false)>0;
            bool motor=DepotLimit(site.label,true)>0,air=AirPad(site);
            int count=(cycle?1:0)+(motor?1:0)+(air?1:0);
            float gap=4*scale,w=106*scale,span=count*w+(count-1)*gap;
            // Prefer a single strip without covering objectives.
            // Cache the actual placement in the hit rectangles below.
            var choice=default(Rect);
            float least=float.PositiveInfinity;
            for(int attempt=0;attempt<18;attempt++){
                float x=attempt%2==0?pin.xMax+gap:pin.xMin-gap-span;
                int row=(attempt+2)/4;
                float y=pin.y+row*(attempt%4>=2?1:-1)*(pin.height+gap);
                if(row>0)x=attempt%2==0?pin.xMin:pin.xMax-span;
                x=Mathf.Clamp(x,gap,Mathf.Max(gap,Screen.width-span-gap));
                var r=new Rect(x,y,span,pin.height);
                float cost=r.yMin<124*scale||r.yMax>Screen.height-128*scale?1000000:0;
                for(int j=0;j<bayObstacleCount;j++){
                    var b=bayObstacles[j];
                    if(!b.Overlaps(r))continue;
                    cost+=10000000+(Mathf.Min(r.xMax,b.xMax)-Mathf.Max(r.x,b.x))*(Mathf.Min(r.yMax,b.yMax)-Mathf.Max(r.y,b.y));
                }
                if(cost<least){choice=r;least=cost;if(cost==0)break;}
            }
            bayObstacles[bayObstacleCount++]=choice;
            if(air){
                var r=new Rect(choice.xMax-w,choice.y,w,pin.height);
                site.airButton=r;
                site.airRect=new Rect(ui.MultiplyPoint3x4(r.position),r.size);
            }
            for(int slot=0;slot<2;slot++){
                bool combat=slot==1;
                int cap=DepotLimit(site.label,combat);
                if(cap==0)continue;
                var r=new Rect(choice.x+(cycle?slot:0)*(w+gap),choice.y,w,pin.height);
                var hit=new Rect(ui.MultiplyPoint3x4(r.position),r.size);
                if(combat){site.combatRect=hit;site.combatButton=r;}
                else{site.cycleRect=hit;site.cycleButton=r;}
            }
        }
        void FleetButtons(Site site,float scale){
            if(Event.current.type!=EventType.Repaint)return;
            if(site.airButton.width>0)DrawAirPad(site,scale);
            for(int slot=0;slot<2;slot++){
                bool combat=slot==1;
                Rect r=combat?site.combatButton:site.cycleButton;
                if(r.width<=0)continue;
                int cap=DepotLimit(site.label,combat);
                int left=combat?player.AvailableCombat(site.label):player.AvailableCycles(site.label);
                bool active=site==selected&&(combat?houseSelected:cycleSelected);
                var ink=left==0?Color.gray:active?ValleyOsd.Yellow:Color.white;
                Panel(r,left==0?ValleyOsd.Shade:ValleyOsd.Blue,ink);
                var old=GUI.color;GUI.color=ink;
                void Pixels(int px,int py,int width,int height)=>GUI.DrawTexture(
                    new Rect(r.x+(6+px*2)*scale,r.y+(5+py*2)*scale,width*2*scale+.1f,height*2*scale+.1f),Texture2D.whiteTexture);
                void Dot(int px,int py)=>Pixels(px,py,1,1);
                if(combat&&Managed&&DeploymentAllowed!=null&&!DeploymentAllowed(site.label,2)){
                    // Scout-only outlets show a short cab and a windscreen.
                    Pixels(4,2,10,1);Pixels(4,3,1,5);Pixels(9,3,1,5);
                    for(int k=0;k<5;k++)Pixels(13+k,3+k,2,1);
                    Pixels(1,7,18,4);Pixels(0,10,20,1);
                    for(int k=2;k<=14;k+=12){Pixels(k,11,4,2);Pixels(k+1,13,2,1);}
                }else if(combat){
                    Pixels(6,1,7,2);Pixels(13,2,7,1);
                    Pixels(4,4,10,1);Pixels(4,5,2,2);Pixels(9,5,1,2);Pixels(13,5,2,2);
                    Pixels(1,7,19,3);Pixels(2,10,17,1);
                    if(ValleyBlock.TrackOnly){
                        Pixels(2,11,17,1);Pixels(3,14,15,1);
                        Pixels(1,12,2,2);Pixels(18,12,2,2);
                        for(int k=4;k<=16;k+=4)Pixels(k,12,2,2);
                    }else for(int k=3;k<=15;k+=6){Pixels(k,11,4,2);Pixels(k+1,13,2,1);}
                }else{
                    for(int i=0;i<36;i++){
                        int dx=Mathf.RoundToInt(3*Mathf.Cos(i*.175f)),y=Mathf.RoundToInt(3*Mathf.Sin(i*.175f));
                        Dot(4+dx,9+y);Dot(17+dx,9+y);
                    }
                    for(int i=0;i<=6;i++){
                        Dot(4+i,9);Dot(4+i,9-i);Dot(10+i,9-i);Dot(8+i,4);
                        Dot(10-i/2,9-i);Dot(17-i/2,9-i);
                    }
                    Dot(14,2);Dot(13,2);Dot(6,3);Dot(7,3);
                }
                GUI.color=old;
                Print(new Rect(r.x+51*scale,r.y,49*scale,r.height),digits,18*scale,ink,left+"/"+cap);

            }
        }

        void Actions(float scale){

            var setup=new Rect(Screen.width*.5f-220*scale,Screen.height-61*scale,264*scale,44*scale);
            var deploy=new Rect(setup.xMax+8*scale,setup.y,168*scale,setup.height);
            if(Solo)deploy.x=(Screen.width-deploy.width)*.5f;
            else if(houseSelected||cycleSelected){
                var actor=new Rect(setup.x-166*scale,setup.y,158*scale,setup.height);
                Panel(actor,ValleyOsd.Blue,Color.white);
                Print(actor,digits,17*scale,Color.white,"PLAYER SETUP");
                if(GUI.Button(actor,GUIContent.none,GUIStyle.none))Menu.SetupFromMap(false);
            }
            if(!Solo)Panel(setup,ValleyOsd.Blue,Color.white);
            Panel(deploy,ValleyOsd.Blue,ValleyOsd.Yellow);
            if(!Solo)Print(setup,digits,19*scale,Color.white,houseSelected?"VEHICLE SETUP":cycleSelected?"BICYCLE SETUP":"PLAYER SETUP");
            bool restricted=AirSelected?FlightError()!=null&& !TooExpensive:SelectedRestricted;
            bool disabled=OutOfStock||TooExpensive||restricted;
            Print(deploy,digits,18*scale,disabled?Color.gray:ValleyOsd.Yellow,
                restricted?"RESTRICTED":OutOfStock?"EMPTY":TooExpensive?"LOW SCORE":DeploymentPrice>0?"BUY  "+DeploymentPrice:"DEPLOY");
            string wallet="SCORE  "+BalanceAtDeploy;
            if(DeploymentAid>0)wallet+=(SoloMission?"  +  START ":"  +  TEAM ")+DeploymentAid+"  /  COST "+DeploymentPrice;
            else if(DeploymentPrice>0)wallet+="    /    "+(Solo?"COST":"RESERVED")+"  "+DeploymentPrice;
            var priceRow=new Rect(setup.x,setup.y-61*scale,440*scale,28*scale);
            Block(priceRow,shadowBlue);
            Print(priceRow,digits,17*scale,TooExpensive?ValleyOsd.Yellow:Color.white,wallet);
            if(!Solo&&GUI.Button(setup,GUIContent.none,GUIStyle.none)){
                if(houseSelected)Menu.SetupVehicle(kit.scout!=0);else Menu.SetupFromMap(cycleSelected);
            }
            if(!disabled&&GUI.Button(deploy,GUIContent.none,GUIStyle.none))Deploy();
            var status=new Rect(setup.x,setup.y-32*scale,440*scale,30*scale);
            if(blocked){
                Block(status,shadowBlue);
                Print(status,digits,17*scale,ValleyOsd.Yellow,landingReason??"LAUNCH AREA BLOCKED");
            }
            else if(AirSelected)AirStatus(status,scale);
            else if(SoloMission){
                var wait=Mathf.CeilToInt(members[0].respawnAt-roundTime);
                string order=SpectatorOnly?"SPECTATING":wait>0?"REDEPLOY IN   "+wait+" S":
                    firstSpawn?NajinTally:
                    "SOLO   /   GET THE MOST KILLS";
                Panel(status,ValleyOsd.Shade,ValleyOsd.Blue);
                Print(status,digits,16*scale,ValleyOsd.Yellow,order);
            }
            else if(GrantsActive&&!firstSpawn&&IsHq(selected.label)){
                var side=sides[PlayerTeam];
                int cars=Rules.HasVehicles?OpeningMotors-side.launchCars:0;
                int bikes=Rules.HasBikes?OpeningBikes-side.launchBikes:0;
                Panel(status,ValleyOsd.Shade,ValleyOsd.Blue);
                Print(status,digits,15*scale,ValleyOsd.Cyan,ValleyBlock.TrackOnly?"TEAM START   /   TRACKED ARMOR "+cars:"TEAM START   /   VEHICLE "+cars+"   BIKE "+bikes);
            }
            else if(levelSites.TryGetValue(selected.label,out var story)&&story.Indoor){
                Panel(status,ValleyOsd.Shade,ValleyOsd.Blue);
                Print(status,digits,15*scale,ValleyOsd.Cyan,LevelName(selected.label)+"    "+story.room.ToUpperInvariant());
            }
            else if(Managed&&!restricted&&(houseSelected||cycleSelected)&&!IsHq(selected.label)){
                var hq=basesByTeam[PlayerTeam].id;
                int count=houseSelected?player.AvailableCombat(selected.label):player.AvailableCycles(selected.label);
                int team=houseSelected?player.AvailableCombat(hq):player.AvailableCycles(hq);
                string type=cycleSelected?"BIKE":kit.scout!=0?"SCOUT":ValleyBlock.TrackOnly?"TRACKS":"ARMOR";
                Panel(status,ValleyOsd.Shade,ValleyOsd.Blue);
                Print(status,digits,16*scale,ValleyOsd.Cyan,
                    selected.label+"  "+type+"  "+count+"/"+DepotLimit(selected.label,houseSelected)+"   TEAM  "+team+"/"+ValleyPlayer.HqCapacity);
            }
        }

        Font korean;
        GUIStyle caption,digits;

        static void Panel(Rect rect,Color fill,Color edge)
        {
            var old=GUI.color;
            GUI.color=edge;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=fill;
            GUI.DrawTexture(new Rect(rect.x+2,rect.y+2,rect.width-4,rect.height-4),Texture2D.whiteTexture);
            GUI.color=old;
        }

        static void Print(Rect rect,GUIStyle style,float size,Color color,string value)
        {
            style.fontSize=Mathf.RoundToInt(size);
            style.normal.textColor=color;
            TapeOsd.Print(rect,value,style);
        }

        void OnGUI(){
            if(HumanInspector)return;
            if(OutsideReview)return;
            if(player&&player.AirLocked&&!Active&&!player.Paused&&!MatchEnded)return;
            var matrix=GUI.matrix;
            if(Managed&&DrawMatchOverlay())return;
            if(stage==Stage.Observing)return;
            if(MapPaused||Active&&Menu&&Menu.InDeploymentSetup)return;
            if(!Active&&player&&player.TryGetComponent<ValleyNajin>(out var rig)&&rig.ReviewLetters)return;
            try{if(Active)TapeOsd.Jitter();MapOverlay();ShowSurvey();if(Active)TapeOsd.Dropouts();ShadeVertical();}
            finally{GUI.matrix=matrix;}
        }
        // Danger markers take priority over distant posts. Keep the normal
        // above-item position free of visual clutter and only fan out on contact.
        readonly (Transform source,bool hostile,string symbol,Vector2 pin)[] dangerPins=new (Transform,bool,string,Vector2)[96];
        int dangerCount;
        internal Vector2? ReviewHudLeader {get; private set;}
        bool ClearDangerRect(Rect candidate,float margin){
            var padded=new Rect(candidate.x-margin,candidate.y-margin,candidate.width+2*margin,candidate.height+2*margin);
            for(int i=0;i<anchoredCount;i++)if(padded.Overlaps(anchoredLabels[i]))return false;
            for(int i=0;i<dangerCount;i++)if(padded.Contains(dangerPins[i].pin))return false;
            return true;
        }
        Rect PlaceDanger(Rect preferred,Rect viewport,Vector2 pin,float scale){
            float margin=4*scale;
            if(!preferred.Contains(pin)&&ClearDangerRect(preferred,margin))return preferred;
            float top=Screen.height-viewport.yMax,bottom=Screen.height-viewport.yMin-preferred.height;
            float dx=preferred.width+margin+1,dy=preferred.height+margin+1;
            // Bounded rings keep a stack of grenades readable near a viewport edge.
            // Prefer the lower exit on the side facing the actual impact point.
            for(int ring=1;ring<=6;ring++){
                float best=float.PositiveInfinity;
                var result=preferred;
                for(int x=-ring;x<=ring;x++)
                for(int y=-ring;y<=ring;y++){
                    if(Mathf.Abs(x)!=ring&&Mathf.Abs(y)!=ring)continue;
                    var c=preferred;
                    c.x=Mathf.Clamp(c.x+x*dx,viewport.xMin,viewport.xMax-c.width);
                    c.y=Mathf.Clamp(c.y+y*dy+(y>0?12*scale:0),top,bottom);
                    float cost=(c.center-pin).sqrMagnitude;
                    if(cost>=best||c.Contains(pin)||!ClearDangerRect(c,margin))continue;
                    // Penalize a connector that would paint over another label.
                    var edge=new Vector2(Mathf.Clamp(pin.x,c.xMin,c.xMax),Mathf.Clamp(pin.y,c.yMin,c.yMax));
                    var route=Rect.MinMaxRect(Mathf.Min(edge.x,pin.x)-1,Mathf.Min(edge.y,pin.y)-1,
                        Mathf.Max(edge.x,pin.x)+1,Mathf.Max(edge.y,pin.y)+1);
                    for(int i=0;i<anchoredCount;i++)if(route.Overlaps(anchoredLabels[i])){
                        cost+=16*dx*dx;break;
                    }
                    if(cost>=best)continue;
                    result=c;best=cost;
                }
                if(!float.IsPositiveInfinity(best))return result;
            }
            // In an exceptionally dense scene keep the alert even if space ran out.
            return preferred;
        }
        void DangerLeader(Rect label,Vector2 pin,Color tint,float scale){
            var edge=new Vector2(Mathf.Clamp(pin.x,label.xMin,label.xMax),Mathf.Clamp(pin.y,label.yMin,label.yMax));
            var delta=pin-edge;
            if(delta.sqrMagnitude<.25f)return;
            Matrix4x4 matrix=GUI.matrix;
            Color old=GUI.color;
            float thickness=Mathf.Max(1,1.8f*scale);
            // The panel can be clear of the sight while its leader still
            // crosses it. Clip only the wire, keeping the exact anchor.
            float length=delta.magnitude;
            var sight=ReticleClearance.center;
            float radius=ReticleClearance.width*.5f+thickness;
            var ray=delta/length;
            float along=Vector2.Dot(sight-edge,ray);
            float chord2=radius*radius-(sight-edge-ray*along).sqrMagnitude;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,edge);
            void Stroke(float x,float width){
                if(width<.5f)return;
                GUI.color=Color.black;
                GUI.DrawTexture(new Rect(edge.x+x,edge.y-thickness,width,2*thickness),Texture2D.whiteTexture);
                GUI.color=tint;
                GUI.DrawTexture(new Rect(edge.x+x,edge.y-thickness*.5f,width,thickness),Texture2D.whiteTexture);
            }
            if(chord2>0&&along> -radius&&along<length+radius){
                float half=Mathf.Sqrt(chord2);
                Stroke(0,Mathf.Min(length,along-half));
                float start=Mathf.Max(0,along+half);
                Stroke(start,length-start);
            }else Stroke(0,length);
            GUI.matrix=matrix;
            GUI.color=tint;
            float r=1.8f*thickness;
            var dot=new Rect(pin.x-r,pin.y-r,r*2,r*2);
            if((pin-sight).sqrMagnitude<=radius*radius){
                // Hollow pins keep the target visible during close passes.
                float line=Mathf.Max(1,scale);
                GUI.DrawTexture(new Rect(dot.x,dot.y,dot.width,line),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(dot.x,dot.yMax-line,dot.width,line),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(dot.x,dot.y,line,dot.height),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(dot.xMax-line,dot.y,line,dot.height),Texture2D.whiteTexture);
            }else GUI.DrawTexture(dot,Texture2D.whiteTexture);
            GUI.color=old;
            if(ReviewHudDraw!=null)ReviewHudLeader=dot.center;
        }
        readonly Rect[] anchoredLabels=new Rect[192];
        static readonly bool auditTags=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--hud-label-log")>=0||
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--match-hud-check")>=0;
        int auditStart,auditFrames,auditConflicts,auditLabels,auditOutside;
        void CheckTags(Rect viewport){
            float top=Screen.height-viewport.yMax,bottom=Screen.height-viewport.yMin;
            int before=auditConflicts+auditOutside;
            for(int i=auditStart;i<anchoredCount;i++){
                var r=anchoredLabels[i];
                if(r.xMin<viewport.xMin-.1f||r.xMax>viewport.xMax+.1f||r.yMin<top-.1f||r.yMax>bottom+.1f)auditOutside++;
                for(int j=0;j<i;j++){
                    if(!r.Overlaps(anchoredLabels[j]))continue;
                    auditConflicts++;
                    if(auditConflicts<=5)Debug.Log($"HUD LABEL collision frame={Time.frameCount} {r} vs {anchoredLabels[j]}");
                }
            }
            auditLabels+=anchoredCount-auditStart;
            if((++auditFrames%120)==1||before!=auditConflicts+auditOutside&&before<5)
                ReportTagTotals();
        }
        void ReportTagTotals(){
            Debug.Log($"HUD LABEL frames={auditFrames} labels={auditLabels} overlaps={auditConflicts} outside={auditOutside} names={textMarkers} pins={pinMarkers} vehicles={roofMarkers} maxHeadGapPx={maxHeadGap:F2} actionFrames={actionFrames} movedPosts={actionMoves} fallbackPosts={actionFallback} deferredCandidates={actionDeferrals}");
        }
        int anchoredCount;
        ValleyNajin reticleAvatar;
        internal Rect ReticleClearance {get;private set;}
        Rect AimArea(Camera camera){
            var viewport=camera.pixelRect;
            viewport.y=Screen.height-viewport.yMax;
            var gear=player.Equipment;
            if(gear!=null&&gear.Visible&&!gear.FlagSelected){
                if(!reticleAvatar)reticleAvatar=player.GetComponent<ValleyNajin>();
                bool follow=reticleAvatar&&reticleAvatar.ThirdPersonView;
                var offset=follow?reticleAvatar.ThirdPersonReticleOffset:gear.ReticleOffset;
                if(!follow&&gear.UsingScope){
                    // Keep the magnified reticle centre clear while the optic
                    // blends in. Only HUD layout changes, never the aim ray.
                    float radius=Mathf.Min(viewport.width,viewport.height)*
                        Mathf.Lerp(.024f,.058f,Mathf.InverseLerp(.77f,.96f,gear.ScopePosition));
                    return new Rect(viewport.center.x-radius,viewport.center.y-radius,2*radius,2*radius);
                }
                return ValleyTape.MarkerBounds(viewport,offset,gear.Aim,follow);
            }
            return ValleyTape.MarkerBounds(viewport,Vector2.zero,0,false);
        }
        void ReserveLabel(Rect r){
            if(anchoredCount<anchoredLabels.Length)anchoredLabels[anchoredCount++]=r;
        }
        // Only ordinary labels yield to a foreground action. Ordnance and
        // boundary warnings must remain visible even when the weapon fills the view.
        readonly Rect[] actionSpace=new Rect[5];
        int actionCount,actionFrames,actionMoves,actionFallback,actionDeferrals;
        void PrepareActionSpace(Camera view){
            actionCount=0;
            var gear=player.Equipment;
            bool melee=player.CloseWeapon&&player.melee.root&&player.melee.root.gameObject.activeInHierarchy;
            bool gun=!melee&&gear!=null&&gear.Visible;
            bool firearm=gun&&ValleyEagle.IsFirearm(gear.Selected);
            if(!melee&&(!gun||!gear.Busy&&(!firearm||gear.eagle.kick<=0)))return;
            if(!reticleAvatar)reticleAvatar=player.GetComponent<ValleyNajin>();
            if(reticleAvatar&&reticleAvatar.ThirdPersonView)return;
            var basis=melee?player.melee.root:gear.WeaponRoot;
            if(!basis)return;
            var vp=view.pixelRect;
            float focal=Mathf.Abs(vp.height*.5f*view.projectionMatrix.m11);
            // Divide the projected diagonal, rather than blanking the entire
            // bounding box between the muzzle and moving grip.
            var near=view.WorldToScreenPoint(melee?basis.position:
                basis.TransformPoint(0,firearm?.064f:.025f,firearm?-.075f:0));
            var far=view.WorldToScreenPoint(melee?player.melee.Tip:gear.CarryEnd);
            float edge=view.nearClipPlane;
            float Radius(float depth,float size)=>Mathf.Clamp(size*focal/Mathf.Max(edge,depth),vp.height*.018f,vp.height*.14f);
            void Span(Vector3 a,Vector3 b,float radius){
                if(a.z<edge||b.z<edge)return;
                actionSpace[actionCount++]=Rect.MinMaxRect(Mathf.Min(a.x,b.x)-radius,Screen.height-Mathf.Max(a.y,b.y)-radius,
                    Mathf.Max(a.x,b.x)+radius,Screen.height-Mathf.Min(a.y,b.y)+radius);
            }
            if(near.z>=edge&&far.z>=edge){
                var prev=near;
                for(int i=1;i<=3;i++){
                    var next=Vector3.Lerp(near,far,i/3f);
                    Span(prev,next,Radius(Mathf.Min(prev.z,next.z),melee?.032f:firearm?.053f:.068f));
                    prev=next;
                }
            }
            var grip=view.WorldToScreenPoint(basis.position);
            Span(grip,grip,Radius(grip.z,.063f));
            if(firearm&&gear.Busy&&gear.eagle.mag&&gear.eagle.mag.gameObject.activeInHierarchy){
                var mag=view.WorldToScreenPoint(gear.eagle.mag.position);
                Span(mag,mag,Radius(mag.z,.078f));
            }
            if(auditTags&&actionCount>0)actionFrames++;
        }
        bool CoversAction(Rect box){
            for(int i=0;i<actionCount;i++)if(box.Overlaps(actionSpace[i]))return true;
            return false;
        }
        Rect PostObstacle(int index,float scale){
            var label=anchoredLabels[index];
            // Ordnance is the first batch after the reserved faces and reticle.
            // Avoid fusing the distance strip into a warning at low resolutions.
            if(index>=auditStart&&index<auditStart+dangerCount){
                float pad=Mathf.Max(3,4*scale);
                return new Rect(label.xMin-pad,label.yMin-pad,label.width+2*pad,label.height+2*pad);
            }
            return label;
        }
        // Keep the objective's azimuth. Choose the nearest clear vertical
        // position. If the view is full, keep the original objective instead
        // of losing it, breaking threat priority or obscuring the reticle.
        void ShiftActionPost(ref Rect area,float min,float max,float scale){
            if(!CoversAction(area))return;
            float origin=area.y,best=float.MaxValue,chosen=origin;
            Rect probe=area;
            for(int dir=-1;dir<=1;dir+=2){
                probe.y=origin;
                for(int step=0;step<10&&probe.y>=min&&probe.y<=max;step++){
                    float cost=Mathf.Abs(probe.y-origin);
                    if(cost>=best)break;
                    float next=probe.y;
                    for(int i=0;i<actionCount+anchoredCount;i++){
                        var block=i<actionCount?actionSpace[i]:PostObstacle(i-actionCount,scale);
                        if(!probe.Overlaps(block))continue;
                        next=dir>0?Mathf.Max(next,block.yMax+3*scale):Mathf.Min(next,block.yMin-probe.height-3*scale);
                    }
                    if(next==probe.y){chosen=next;best=cost;break;}
                    probe.y=next;
                }
            }
            area.y=chosen;
            if(auditTags){if(chosen==origin)actionFallback++;else actionMoves++;}
        }
        bool PlacePost(ref Rect icon,Rect viewport,Rect aim,float scale){
            float half=Mathf.Max(icon.width*.5f,35*scale);
            if(2*half>viewport.width||icon.height+21*scale>viewport.height)return false;
            // Keep the distance ribbon and icon together when entering from an edge.
            float center=Mathf.Clamp(icon.center.x,viewport.xMin+half,viewport.xMax-half);
            icon.x=center-icon.width*.5f;
            var area=new Rect(center-half,icon.yMin,2*half,icon.height+21*scale);
            float min=Screen.height-viewport.yMax,max=Screen.height-viewport.yMin-area.height;
            float origin=Mathf.Clamp(area.y,min,max);
            int firstDirection=1;
            area.y=origin;
            for(int i=auditStart;i<anchoredCount&&i<auditStart+dangerCount;i++){
                if(area.Overlaps(PostObstacle(i,scale))&&area.center.y<anchoredLabels[i].center.y){
                    firstDirection=-1;break;
                }
            }
            for(int pass=0;pass<2;pass++){
                int dir=pass==0?firstDirection:-firstDirection;
                area.y=origin;
                for(int step=0;step<4;step++){
                    if(Mathf.Abs(area.y-origin)>82*scale)break;
                    float next=area.y;
                    for(int i=0;i<anchoredCount;i++){
                        var fixedLabel=PostObstacle(i,scale);
                        if(area.Overlaps(fixedLabel))next=dir>0?Mathf.Max(next,fixedLabel.yMax+3*scale):
                            Mathf.Min(next,fixedLabel.yMin-area.height-3*scale);
                    }
                    if(next!=area.y){area.y=next;continue;}
                    if(area.y<min||area.y>max||aim.width>0&&area.Overlaps(aim))break;
                    if(actionCount>0)ShiftActionPost(ref area,min,max,scale);
                    icon.y=area.y;ReserveLabel(area);return true;
                }
            }
            return false;
        }
        void MapOverlay()
        {
            if(player&&player.PhoneActive&&!player.Paused)return;
            bool play=RunningSession&&!Active&&!player.Paused&&player.Health>0&&player.view.enabled;
            if(!play&&stage is not (Stage.Selecting or Stage.Countdown))return;
            if(play&&Event.current.type!=EventType.Repaint)return;
            if(caption==null)
            {
                ordnanceIcons=BuildOrdnanceIcons();
                korean=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,24);
                caption=new GUIStyle{alignment=TextAnchor.MiddleCenter,font=korean};
                digits=new GUIStyle{alignment=TextAnchor.MiddleCenter,font=Resources.Load<Font>("ValleyTape/Tape")};
            }
            if(play&&OpenSurvey)return;
            float scale=MapScale;
            var camera=play?player.view:strategic;
            string nearby=play&&!SoloMission?OccupiedLabel():null;
            bool showingRack=play&&Managed&&!OpenSurvey&&!string.IsNullOrEmpty(rackLabel);
            if(play){
                anchoredCount=0;
                if(Event.current.type==EventType.Repaint){
                    ReticleClearance=AimArea(camera);
                    PrepareActionSpace(camera);
                    ReserveLabel(ReticleClearance);
                    BeginWorldPins(camera,scale);
                    // Match the tape HUD's 8%-of-height inset in the active
                    // camera viewport, including narrow letterboxed views.
                    var vp=camera.pixelRect;
                    float top=Screen.height-vp.yMax,tapeHeight=vp.height;
                    float start=player.Car?(player.Underwater?.60f:.66f):(player.Underwater?.705f:.762f);
                    bool gun=player.Equipment!=null&&player.Equipment.Visible&&!player.Car;
                    ReserveLabel(new Rect(vp.xMin+tapeHeight*.08f,top+tapeHeight*start,tapeHeight*(gun?.36f:.26f),
                        tapeHeight*((gun?.97f:player.Car?.725f:.82f)-start)));
                    if(player.Teams||player.CombatScore>0)
                        ReserveLabel(new Rect(vp.xMax-tapeHeight*.28f,top+tapeHeight*.153f,tapeHeight*.20f,tapeHeight*.044f));
                    if(Time.time<player.rewardUntil)
                        ReserveLabel(new Rect(vp.xMax-tapeHeight*.36f,top+tapeHeight*.197f,tapeHeight*.28f,tapeHeight*.044f));
                    if(player.Car){
                        // DrivePanel uses a bottom-centred 960x720 canvas, not
                        // the camera viewport. Match both letterbox directions.
                        float ui=Mathf.Min(Screen.width/960f,Screen.height/720f);
                        float middle=Screen.width*.5f;
                        ReserveLabel(new Rect(middle-386*ui,Screen.height-131*ui,772*ui,107*ui));
                        if(player.Car.Repairing)
                            ReserveLabel(new Rect(middle-176*ui,Screen.height-251*ui,352*ui,65*ui));
                    }
                    if(showingRack)ReserveLabel(RackBounds(scale));
                    else if(nearby!=null&&!Solo){
                        ReserveLabel(PadLabel(SignalBounds(scale,false),3*scale));
                        if(worldCheck)worldCapture++;
                    }
                    if(announcement>0)ReserveLabel(SignalBounds(scale,true));
                }
                auditStart=anchoredCount;
                AlliedMarkers(scale);
            }
            bool fieldMap=StagingBattle&&stage==Stage.Selecting&&Event.current.type==EventType.Repaint;
            if(fieldMap)FieldMarkers(scale);
            bool huntMap=fieldMap&&NoAllies;
            if(play&&Event.current.type==EventType.Repaint)foreach(var bike in player.fleet){
                if(!bike||bike.Occupied||!bike.Owner)continue;
                var anchor=bike.FrameCentre;
                var screen=camera.WorldToScreenPoint(anchor);
                if(screen.z<camera.nearClipPlane||screen.x<0||screen.x>Screen.width||
                   screen.y<0||screen.y>Screen.height||Vector3.Distance(camera.transform.position,anchor)>18)continue;
                if(Physics.Linecast(camera.transform.position,anchor,out var obstruction,player.interactionMask,
                    QueryTriggerInteraction.Ignore)&&obstruction.collider.GetComponentInParent<ValleyBicycle>()!=bike)continue;
                string ownerName=bike.Owner is ValleyPlayer?FieldUniform.Role.ToString().ToUpperInvariant():bike.Owner.name.ToUpperInvariant();
                float width=Mathf.Max(150,ownerName.Length*13+20)*scale;
                float lift=Mathf.Clamp(430/screen.z,38,155)*scale;
                var tag=new Rect(Mathf.Clamp(screen.x-width*.5f,0,Screen.width-width),
                    Mathf.Max(0,Screen.height-screen.y-lift),width,26*scale);
                if(!FreeTagRow(ref tag,camera.pixelRect,scale,2))continue;
                ReserveLabel(tag);
                Panel(tag,ValleyOsd.Blue,Color.white);
                Print(tag,digits,15*scale,Color.white,ownerName);
            }
            if(play&&Event.current.type==EventType.Repaint)foreach(var n in player.rivals){
                if(!n||!n.HQWarning.Active)continue;
                var p=camera.WorldToScreenPoint(n.Position+Vector3.up*2.2f);
                if(p.z<camera.nearClipPlane||p.z>70||Physics.Linecast(camera.transform.position,n.Position+Vector3.up*2.1f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                var warning=new Rect(p.x-107*scale,Screen.height-p.y,214*scale,26*scale);
                if(!FreeTagRow(ref warning,camera.pixelRect,scale,3,true))continue;
                ReserveLabel(warning);
                Panel(warning,ValleyOsd.Blue,Color.white);
                Print(warning,digits,15*scale,Color.white,"RESTRICTED HQ  "+n.HQWarning.Seconds);
            }
            Rect sightClearance=play?ReticleClearance:default;
            bool showingBays=!play&&!Solo&&!RandomInsertion&&stage==Stage.Selecting;
            if(showingBays&&Event.current.type==EventType.Repaint)PlanBays(camera,scale,GUI.matrix);
            if(play)PlanWorldPins(camera,nearby);
            int drawn=0;
            for(int siteIndex=0;siteIndex<(play?pinCount:sites.Length);siteIndex++)
            {
                var pin=play?worldPins[siteIndex]:default;
                var site=play?pin.site:sites[siteIndex];
                var visibility=pin.post;
                var screen=pin.screen;
                if(!play){
                    if(!showingBays&&Event.current.type==EventType.Repaint)site.airRect=site.cycleRect=site.combatRect=default;
                    if(!MapSite(site,out visibility))continue;
                    screen=camera.WorldToScreenPoint(TacticalSite(site,visibility));
                    if(screen.z<camera.nearClipPlane||!camera.pixelRect.Contains(new Vector2(screen.x,screen.y)))continue;
                }else if(drawn>=pinLimit)break;
                float height=(play?postInside?35:44:38)*scale,width=PinWidth(site.label,height,visibility?.level);
                var rect=new Rect(screen.x-width*.5f,Screen.height-screen.y-height*.5f,width,height);
                if(huntMap){
                    // Keep Najin's HQ and objective names off soldiers. Only the
                    // label moves, with a dotted leader to its original point.
                    float inset=Mathf.Min(126*scale,Screen.height*.23f);
                    var safe=new Rect(4*scale,inset,Screen.width-8*scale,Screen.height-inset*2);
                    var actual=rect.center;
                    rect=SiteCaption(actual,width,height,safe);
                    PinTrail(actual,rect,scale);
                    chartObstacles[chartCount++]=rect;
                }
                if(showingBays&&visibility!=null&&visibility.InBuilding&&site.planPin.width>0){
                    if(Event.current.type==EventType.Repaint)PinTrail(rect.center,site.planPin,scale);
                    rect=site.planPin;
                }
                if(play){
                    if(!PlacePost(ref rect,camera.pixelRect,sightClearance,scale))continue;
                    if(worldCheck)AuditWorldPin(camera,pin,rect,scale);
                    drawn++;
                }
                bool allowed=site.available&&CanSpawn(site.label)&&!Solo&&!RandomInsertion;
                int owner=Managed?Ownership(site.label):-1;
                bool enemy=Managed&&Home!=null?owner>=0&&(NoAllies||owner!=PlayerTeam):CanSpawn(site.label,true)||Solo&&CanSpawn(site.label);
                bool focus=allowed&&!play&&(selected==site||rect.Contains(Event.current.mousePosition))&&site.available;
                var ink=focus?ValleyOsd.Blue:allowed||enemy?Color.white:new Color(.82f,.86f,.94f);
                Panel(rect,focus?ValleyOsd.Yellow:Managed&&Home!=null&&sides.Length>2&&owner>=0?Color.Lerp(TeamTint(owner),Color.black,.45f):allowed?ValleyOsd.Blue:enemy?new Color(.56f,.055f,.075f):ValleyOsd.Shade,ink);
                var score=Score(site.label);
                if(!focus&&score.balance!=0)
                {
                    float fill=(height-4)*Mathf.Abs(score.balance);
                    var old=GUI.color;
                    GUI.color=score.balance>0&&!NoAllies?ValleyOsd.Yellow:new Color(.78f,.13f,.1f);
                    // A half-yellow fill bisected the letter, making half of it
                    // disappear regardless of the ink chosen. Keep partial progress
                    // on the side until the objective is completely secured.
                    bool full=Mathf.Abs(score.balance)>=.999f;
                    float strip=full?width-4:Mathf.Max(2,height*.13f);
                    GUI.DrawTexture(new Rect(rect.x+2,rect.yMax-2-fill,strip,fill),Texture2D.whiteTexture);
                    GUI.color=old;
                    if(full&&score.balance>0&&!NoAllies)ink=ValleyOsd.Shade;
                }
                LevelTitle(rect,site.label,visibility?.level,ink,play);
                if(visibility!=null&&!visibility.home&&Home!=null&&
                    (score.contested||!allowed&&(visibility.locked||!visibility.connected))){
                    var flag=new Rect(rect.xMax-height*.31f,rect.y,height*.31f,height*.44f);
                    Panel(flag,ValleyOsd.Shade,ValleyOsd.Shade);
                    Print(flag,digits,height*.39f,score.contested?ValleyOsd.Yellow:Color.white,score.contested?"!":"X");
                }
                if(play)
                {
                    int metres=pin.metres;
                    var distance=new Rect(rect.center.x-35*scale,rect.yMax,70*scale,21*scale);
                    Panel(distance,ValleyOsd.Shade,ValleyOsd.Shade);
                    Print(distance,digits,15*scale,Color.white,metres+" m");
                }
                else if(allowed&&stage==Stage.Selecting&&!(Locked&&Solo)){
                    if(GUI.Button(rect,GUIContent.none,GUIStyle.none))Choose(site.label,false);
                    if(showingBays)FleetButtons(site,scale);
                }
            }
            if(huntMap)PlotEnemies();
            if(play)
            {
                if(Event.current.type==EventType.Repaint){
                    DistantMarkers(scale,camera.pixelRect);
                    if(auditTags)CheckTags(camera.pixelRect);
                }
                // Only a secured depot can offer a purchase. Give the same
                // screen space back to capture status as soon as it is contested.
                if(showingRack){
                    var rack=RackBounds(scale);
                    Panel(rack,ValleyOsd.Shade,ValleyOsd.Cyan);
                    Print(rack,digits,17*scale,ValleyOsd.Cyan,rackLabel);
                    if(pendingLocal.post!=null){
                        float completion=Mathf.Clamp01(pendingLocal.hold/holdForOrder);
                        Block(new Rect(rack.x+2,rack.yMax-3*scale-2,(rack.width-4)*completion,3*scale),ValleyOsd.Cyan);
                    }
                }else if(nearby!=null&&!Solo)CaptureSignal(nearby,scale);
                if(announcement>0)
                {
                    var notice=SignalBounds(scale,true);
                    Panel(notice,ValleyOsd.Menu,Color.white);
                    Print(notice,caption,20*scale,Color.white,message);
                }
                return;
            }
            if(Home!=null&&!Solo&&!Managed&&stage!=Stage.Selecting){
                var legend=new Rect(14*scale,14*scale,425*scale,36*scale);
                Panel(legend,ValleyOsd.Shade,Color.white);
                Print(legend,digits,15*scale,Color.white,"BLUE HQ   YELLOW HELD   RED ENEMY");
            }
            if(!player.PlaybackStarted){
                var back=new Rect(Screen.width-182*scale,Screen.height-61*scale,164*scale,44*scale);
                Panel(back,ValleyOsd.Blue,Color.white);
                Print(back,caption,21*scale,Color.white,"BACK");
                if(GUI.Button(back,GUIContent.none,GUIStyle.none)){
                    if(Locked)player.CancelField();
                    player.EndPhone(false);Home=null;RunningSession=false;ResetBattle();strategic.enabled=false;RestoreListenerAndFog();GetComponent<ValleyWeather>()?.ClearWeather();
                    player.view.enabled=true;selected=null;cycleSelected=false;Enter(Stage.Inactive);return;
                }
            }
            if(stage==Stage.Selecting){RoleBar(scale);DrawAirOffer(scale);}
            if(stage==Stage.Selecting&&selected!=null){Actions(scale);return;}
            bool counting=stage==Stage.Countdown;
            float w=Mathf.Min(Screen.width-12,scale*(counting?490:340)),h=scale*(counting?104:46);
            var box=new Rect((Screen.width-w)*.5f,Screen.height-h-16*scale,w,h);
            Panel(box,ValleyOsd.Blue,Color.white);
            if(!counting)
            {
                Print(box,caption,22*scale,Color.white,Home==null?"SELECT YOUR HQ":SpectatorOnly?"SPECTATOR MAP":
                    Managed&&members[0].dead&&!CanDeploy(members[0])?"AWAITING REDEPLOY":"SELECT A SPAWN POINT");
                return;
            }
            var label=new Rect(box.x,box.y,w,h*.43f);
            Print(label,caption,24*scale,Color.white,(AirSelected?ticket==AirTicket.Buy?"AIRSHIP":"DECK":RandomInsertion?"NAJIN":LevelName(selected.label))+"   DEPLOYING");
            var number=new Rect(box.x,label.yMax,w,h*.52f);
            Print(number,digits,46*scale,ValleyOsd.Yellow,Mathf.CeilToInt(Mathf.Max(0,layout.countdown-elapsed)).ToString());
        }

        void OnDestroy()
        {
            ClearAir();BookClose();
            if(auditTags&&auditFrames>0)ReportTagTotals();
            if(worldCheck&&worldFrames>0)ReviewWorldPins();
            RestoreListenerAndFog();
            ClearDecorations();FreeSurvey();
            foreach(var mat in objectiveMats)if(mat)Destroy(mat);
            if(ordnanceIcons)Destroy(ordnanceIcons);
            if(korean)Destroy(korean);
            if(strategic)Destroy(strategic.gameObject);
        }
    }
}
