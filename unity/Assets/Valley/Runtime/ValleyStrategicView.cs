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
        [Serializable] internal sealed class Point { public string id; public Vector2 pixel; public bool available; }
        public float metresPerPixel,countdown;
        public Vector2 northWest,southEast;
        public Anchor[] anchors;
        public Point[] points;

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
            return new(p.x,0,p.y);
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
        internal readonly Vector3[] guardSites=new Vector3[5];
        internal void OrderRaids(){
            nextOrders=Time.time+2;
            int force=0;
            foreach(var n in player.rivals)if(n&&!n.Fallen&&n.Health>0&&n.Opposition)roster[force++]=n;
            Retaking=false;
            foreach(var site in sites){
                site.assigned=0;
                if(site.counterUntil>Time.time)Retaking=true;
            }
            HomeOrders();
            int held=0;
            foreach(var site in sites)
                if(site.available&&site.label.Length==1&&Score(site.label).owner==-1)
                    guardSites[held++]=site.marker;
            Secured=held==guardSites.Length;
            if(Secured){
                Retaking=false;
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
            int surge=Retaking?Mathf.CeilToInt(force*.6f):0;
            // Riders take the first orders. Spread the reserve across remaining flags.
            for(int i=0;i<force;i++){
                int pick=i;
                float minimum=float.PositiveInfinity;
                for(int j=i;j<force;j++){
                    float distance=0;
                    if(surge>0){
                        distance=float.PositiveInfinity;
                        foreach(var site in sites)if(site.counterUntil>Time.time)
                            distance=Mathf.Min(distance,Vector3.Distance(roster[j].Position,site.marker));
                    }
                    float eta=distance/(roster[j].patrolBike?10f:4.95f)+(roster[j].patrolBike?0:1000);
                    if(eta<minimum){minimum=eta;pick=j;}
                }
                var n=roster[pick];roster[pick]=roster[i];roster[i]=null;
                Site best=null;
                float cost=float.PositiveInfinity;
                foreach(var site in sites){
                    if(!site.available||site.label.Length!=1||Score(site.label).owner==-1)continue;
                    float rank=ObjectiveCost(n,site,-1);
                    if(surge>0&&site.counterUntil>Time.time&&site.assigned<3)rank-=85;
                    if(rank>=cost)continue;
                    best=site;cost=rank;
                }
                n.raidGoal=best?.marker;
                n.retake=best!=null&&best.counterUntil>Time.time;
                if(best!=null)best.assigned++;
                if(n.retake)surge--;
            }
        }

        void CaptureSignal(Site site,float scale){
            var score=Score(site.label);
            bool secured=score.balance>=1;
            bool neutralizing=score.balance<0;
            float progress=neutralizing?1+score.balance:score.balance;
            var tint=score.contested?Color.white:ValleyOsd.Yellow;
            string status=score.contested?"CONTESTED":secured?"SECURED":neutralizing?"NEUTRALIZING":"CAPTURING";
            float w=Mathf.Min(Screen.width-12,380*scale);
            var box=new Rect((Screen.width-w)*.5f,Screen.height*.245f,w,54*scale);
            Panel(box,ValleyOsd.Shade,tint);
            Print(new Rect(box.x,box.y,w,40*scale),caption,21*scale,tint,
                site.label+"   "+status+"   "+Mathf.FloorToInt(progress*100)+"%");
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
        internal const float ProtectedRadius=50;
        internal bool Restricted(Vector3 at,bool hostile){
            if(Home==null||!RunningSession)return false;
            var delta=at-MarkerFor(hostile?Home:EnemyHome);
            return delta.x*delta.x+delta.z*delta.z<ProtectedRadius*ProtectedRadius;
        }
        internal bool CanSpawn(string id,bool hostile=false){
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
                if(friendly&&hostile&&Mathf.Abs(homeCount-awayCount)>=2){
                    friendly=homeCount>awayCount;hostile=!friendly;
                }
                int previous=Score(site.label).owner;
                var changed=Score(site.label).Step(friendly,hostile,dt*(fast?1.6f:1)*Mathf.Min(2,1+.28f*Mathf.Max(0,homeCount+awayCount-1))/Mathf.Max(.1f,captureSeconds*(player.Teams?.67f:1f)));
                if(previous!=0&&Score(site.label).owner!=previous)
                    CreditSite(site,previous>0,present,radius2,ValleyPlayer.Credit.Neutral);
                if(changed)CreditSite(site,hostile,present,radius2,ValleyPlayer.Credit.Capture);
                if(Secured&&Score(site.label).owner!=-1)nextOrders=0;
                if(!changed)continue;
                site.counterUntil=hostile?0:Time.time+90;
                nextOrders=0;
                player.Mobilize();
                FieldTrace.Record($"FRONT capture {site.label} side={Score(site.label).owner} time={Time.time:F1}");
                announcement=3;
                message=Solo?site.label+(hostile?" RABBIT":" BEAR"):site.label+(hostile?" LOST":" SECURED");
            }
            if(Time.time>=nextOrders)OrderRaids();
        }

        enum Stage { Inactive, Selecting, Countdown, Aligning, Descending, Riding, Ascending }
        sealed class Site
        {
            public string label;
            public Vector3 marker,ground;
            public Rect cycleRect,combatRect;
            public int assigned;
            public float counterUntil;
            public bool available;
        }
        ValleyPlayer player;
        ValleyStrategicLayout layout;
        Camera strategic;
        AudioListener strategicListener,playerListener;
        Site[] sites;
        Site selected;
        Stage stage;
        bool fullscreen;
        float elapsed,viewHeight,groundFog;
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
            RefreshSites();
            if(AvailableSites==0)return false;
            houseSelected=false;Home=null;selected=null;cycleSelected=blocked=false;
            nextOrders=0;Retaking=Secured=false;
            foreach(var site in sites){scores[site.label]=new Occupation();site.counterUntil=0;}
            player.BeginAccounts();
            RunningSession=true;fullscreen=useFullscreen;
            var climate=GetComponent<ValleyWeather>()??gameObject.AddComponent<ValleyWeather>();
            climate.Roll(player);
            player.exposure=ValleyExposure.Bind(player,player,true);
            player.ResetPhone();ValleyRoundClock.Begin(climate);
            if(!FieldUniform.Chosen)FieldUniform.Wear(FieldRole.Bear,player);
            player.world.Map.StrategicBounds=layout;
            EnableCamera();
            PlaceOverview();
            Enter(Stage.Selecting);
            if(Solo)PickRole(FieldRole.Najin,true);
            return true;
        }

        internal void ReturnAfterDeath()
        {
            if(Active||!RunningSession)return;
            announcement=0;
            foreach(var score in scores.Values)score.Step(false,false,2);
            from=player.view.transform.position;
            fromRotation=player.view.transform.rotation;
            EnableCamera();
            strategic.transform.SetPositionAndRotation(from,fromRotation);
            Enter(Stage.Ascending);
            player.StageCombat(true);
        }

        void RefreshSites()
        {
            var boundsCenter=layout.World((layout.northWest+layout.southEast)*.5f);
            down=Quaternion.LookRotation(Vector3.down,layout.North);
            viewHeight=OverviewHeight();
            overview=boundsCenter+Vector3.up*viewHeight;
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

        bool FindGround(Vector3 at,bool walkable,out Vector3 ground)
        {
            ground=default;
            var ray=new Vector3(at.x,350,at.z);
            var hits=Physics.RaycastAll(ray,Vector3.down,500,player.interactionMask,QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits)
            {
                if(hit.collider.transform.IsChildOf(player.transform)||hit.rigidbody)continue;
                if(!walkable){ground=hit.point;return true;}
                var surface=hit.collider.GetComponent<ValleySurface>();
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
            var candidate=id=="NAJIN"?selected:Array.Find(sites,site=>site.label==id);
            if(candidate==null||!candidate.available||!CanSpawn(id)||cycleSelected&&id.Length==1)return false;
            selected=candidate;
            StartField();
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
            if(!ManualClock){
                if(Active&&Input.GetKeyDown(KeyCode.Escape)&&!MapPaused&&PauseFrame!=Time.frameCount&&Menu&&!Menu.InDeploymentSetup)
                    ToggleMapPause();
                if(MapPaused||PauseFrame==Time.frameCount)return;
                if(stage==Stage.Selecting){
                    player.StageBicycles();
                    if(Input.GetMouseButtonDown(0)||Input.GetMouseButton(0)&&!houseSelected&&!cycleSelected){
                        var pointer=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y);
                        if(!PickCombat(pointer))PickCycle(pointer);
                    }
                }
                if(RunningSession&&(Active||!player.Paused))player.FleetTick(Time.unscaledDeltaTime);
                Advance(Time.unscaledDeltaTime);
            }
        }

        internal void Advance(float dt)
        {
            if(MapPaused)return;
            if(StagingBattle)player.Encounters(Mathf.Min(.05f,dt),true);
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
                    overview.y=viewHeight=OverviewHeight();
                    PlaceOverview();
                    break;
                case Stage.Countdown:
                    if(elapsed<Mathf.Max(0,layout.countdown))break;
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
                    strategic.transform.position=Vector3.Lerp(overSite,eye,Smooth(elapsed/3.5f));
                    strategic.transform.rotation=Quaternion.Slerp(down,eyeRotation,Smooth((elapsed-2.45f)/1.05f));
                    if(elapsed>=(cycleSelected?3.24f:3.5f))FinishDescent();
                    break;
                case Stage.Ascending:
                    var high=new Vector3(from.x,overview.y,from.z);
                    strategic.transform.position=elapsed<2.6f?Vector3.Lerp(from,high,Smooth(elapsed/2.6f)):
                        Vector3.Lerp(high,overview,Smooth((elapsed-2.6f)/1.15f));
                    strategic.transform.rotation=Quaternion.Slerp(fromRotation,down,Smooth(elapsed/2.6f));
                    if(elapsed>=3.75f)
                    {
                        RefreshSites();PlaceOverview();selected=null;Enter(Stage.Selecting);if(Solo)PickRole(FieldRole.Najin);
                    }
                    break;
            }
            if(ownsFog)ApplyFog();
        }

        internal void RefreshReviewFog(){groundFog=RenderSettings.fogDensity;ApplyFog();}
        void ApplyFog()
        {
            float altitude=strategic.transform.position.y;
            RenderSettings.fogDensity=Mathf.Lerp(groundFog,Mathf.Min(.00046f,groundFog*.22f),1-Mathf.Exp(-Mathf.Max(0,altitude-12)/56f));
        }

        void RestoreListenerAndFog()
        {
            if(ownsFog)RenderSettings.fogDensity=groundFog;
            ownsFog=false;
            if(strategicListener&&strategicListener.enabled)
            {
                strategicListener.enabled=false;
                if(playerListener)playerListener.enabled=true;
            }
        }

        void FinishDescent()
        {
            if(!CanSpawn(selected.label)){selected=null;cycleSelected=false;PlaceOverview();Enter(Stage.Selecting);return;}
            if(OutOfStock||TooExpensive){PlaceOverview();Enter(Stage.Selecting);return;}
            // NPC traffic may occupy the chosen bay during the aerial approach.
            if((houseSelected||cycleSelected)&&(!player.FreeDeparture(launch,heading,false)||
                houseSelected&&!ValleyHouseArmor.Room(launch,heading))&&!Runway()){blocked=true;PlaceOverview();Enter(Stage.Selecting);return;}
            var bike=cycleSelected?player.IssueCycle(selected.label,launch,heading,false):null;
            if(cycleSelected&&!bike){blocked=true;PlaceOverview();Enter(Stage.Selecting);return;}
            if(cycleSelected&&!bike){PlaceOverview();Enter(Stage.Selecting);return;}
            player.StageCombat(false);
            var point=houseSelected||cycleSelected?launch:selected.ground;
            float yaw=eyeRotation.eulerAngles.y;
            if(Solo&&contactSite!=null)yaw=Quaternion.LookRotation((contactSpawns[0]+contactSpawns[1])*.5f-point).eulerAngles.y;
            if(player.Health<=0)player.RespawnAt(point,yaw,0);
            else player.Warp(point,yaw,0);
            player.SelectPatrolBase(selected.label);
            player.Mobilize();
            player.CombatBoundary.Reset();
            if(houseSelected){
                var vehicle=Solo?ValleyHouseArmor.Spawn(player,launch,heading,kit):player.IssueCombat(selected.label,launch,heading,kit);
                if(!vehicle){blocked=true;PlaceOverview();Enter(Stage.Selecting);return;}
                if(Solo)player.account.Spend(DeploymentPrice);
                houseSelected=false;
                if(vehicle){
                    from=strategic.transform.position;fromRotation=strategic.transform.rotation;
                    vehicle.RollingStart();
                    player.GetComponent<ValleyYunmi>().ThirdPerson=true;
                    Enter(Stage.Riding);
                    player.PlayTape(fullscreen);
                    return;
                }
            }
            if(bike){
                from=strategic.transform.position;fromRotation=strategic.transform.rotation;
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
            player.BeginPhone(Solo);
        }

        bool cycleSelected;
        Vector3 launch,heading;
        internal bool Riding=>stage==Stage.Riding;
        ValleyTape Menu=>player.view.GetComponent<ValleyTape>();

        internal bool Choose(string id,bool cycle,bool preview=false){
            if(Solo&&Locked)return false;
            if(stage!=Stage.Selecting||!CanSpawn(id)||cycle&&player.AvailableCycles(id)==0)return false;
            var site=Array.Find(sites,x=>x.label==id&&x.available);
            if(site==null)return false;
            if(Solo)PickRole(FieldRole.Bear);
            houseSelected=false;blocked=false;selected=site;
            cycleSelected=cycle;
            if(!preview)StartField();
            return true;
        }

        internal Vector3 Frontline(Vector3 at){
            Vector3 sum=Vector3.zero;
            int count=0;
            foreach(var site in sites)if(site.available&&site.label.Length==1){sum+=site.marker;count++;}
            return Vector3.ProjectOnPlane((count>0?sum/count:overview)-at,Vector3.up).normalized;
        }
        internal bool LaunchReserved=>stage is Stage.Countdown or Stage.Aligning or Stage.Descending && (cycleSelected||houseSelected);
        internal Vector3 LaunchPoint=>launch;
        internal Vector3 LaunchAxis=>heading;
        bool Runway(){
            var toward=Frontline(selected.ground);
            int longest=0;
            // Keep clearance beyond the camera handoff so the rider has time to steer.
            const int runwayLength=28;
            for(int i=0;i<17;i++)
            for(int lane=0;lane<7;lane++){
                var dir=Quaternion.AngleAxis((i%2==0?1:-1)*((i+1)/2)*10,Vector3.up)*toward;
                var offset=Vector3.Cross(Vector3.up,dir)*((lane+1)/2)*(lane%2==0?2:-2);
                if(!FindGround(selected.ground+dir*5+offset,true,out var start))continue;
                if(!player.FreeDeparture(start,dir,false)||houseSelected&&!ValleyHouseArmor.Room(start,dir))continue;
                var last=start;
                for(int j=1;j<=runwayLength;j++){
                    var probe=start+dir*j;
                    if(!layout.Contains(probe)||!FindGround(probe,true,out var point)||
                       Mathf.Abs(last.y-point.y)>(houseSelected?.24f:.46f)||
                       Physics.CapsuleCast(last+Vector3.up*.76f,last+Vector3.up*1.55f,houseSelected?.72f:.55f,
                           (point-last).normalized,Vector3.Distance(point,last),
                           Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))break;
                    last=point;
                    if(j<=longest)continue;
                    launch=start;heading=dir;longest=j;
                    if(j==runwayLength)return true;
                }
            }
            if(longest>=9)return true;
            // Check adjacent departure lanes if the centre is occupied.
            if(houseSelected){
                for(int radius=4;radius<=16;radius+=3)
                for(int i=0;i<24;i++){
                    var probe=selected.ground+Quaternion.Euler(0,15*i,0)*toward*radius;
                    if(!layout.Contains(probe)||!FindGround(probe,true,out var bay))continue;
                    if(!player.FreeDeparture(bay,toward,false)||!ValleyHouseArmor.Room(bay,toward))continue;
                    bool open=true;
                    var previous=bay;
                    for(int k=1;k<=8;k++){
                        if(!FindGround(bay+toward*k,true,out var road)||Mathf.Abs(road.y-previous.y)>.24f||
                           Physics.CheckBox(road+Vector3.up*.85f,new Vector3(.69f,.57f,.6f),Quaternion.LookRotation(toward),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){open=false;break;}
                        previous=road;
                    }
                    if(!open)continue;
                    launch=bay;heading=toward;return true;
                }
            }
            return false;
        }
        internal int DeploymentPrice=>houseSelected?ValleyPlayer.Price(kit):cycleSelected?ValleyPlayer.BicyclePrice:0;
        bool TooExpensive=>DeploymentPrice>player.CombatScore;
        bool OutOfStock=>selected!=null&&!Solo&&
            (houseSelected&&player.AvailableCombat(selected.label)==0||cycleSelected&&player.AvailableCycles(selected.label)==0);
        bool blocked;
        internal bool Deploy(){
            if(stage!=Stage.Selecting||selected==null)return false;
            if(OutOfStock||TooExpensive)return false;
            blocked=(houseSelected||cycleSelected)&&!Runway();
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
            if(player.Car)Debug.Log($"ROLLOUT scout={player.Car.Scout} speed={player.Car.Speed} advance={Vector3.Dot(player.Car.transform.position-launch,heading)} alignment={Vector3.Dot(heading,Frontline(launch))}");
            strategic.enabled=false;
            RestoreListenerAndFog();
            player.view.enabled=true;
            Enter(Stage.Inactive);
            cycleSelected=false;
        }

        internal Vector2 CycleCenter(string id)=>Array.Find(sites,x=>x.label==id).cycleRect.center;
        internal Vector2 CombatCenter(string id)=>Array.Find(sites,x=>x.label==id).combatRect.center;
        internal bool PickCombat(Vector2 pointer,bool preview=false){
            if(Solo||MapPaused||stage!=Stage.Selecting||Menu&&Menu.InDeploymentSetup)return false;
            foreach(var site in sites){
                if(!site.combatRect.Contains(pointer)||player.AvailableCombat(site.label)==0||!Choose(site.label,false,preview))continue;
                ChooseHouse();return true;
            }
            return false;
        }
        internal bool PickCycle(Vector2 pointer,bool preview=false){
            if(Solo||MapPaused||stage!=Stage.Selecting||Menu&&Menu.InDeploymentSetup)return false;
            foreach(var site in sites)
                if(site.cycleRect.Contains(pointer)&&Choose(site.label,true,preview))return true;
            return false;
        }
        void FleetButtons(Site site,Rect pin,float scale){
            float gap=4*scale,w=106*scale;
            float x=pin.xMax+gap;
            if(x+2*w+gap>Screen.width)x=pin.xMin-2*(w+gap);
            for(int slot=0;slot<2;slot++){
                bool combat=slot==1;
                int left=combat?player.AvailableCombat(site.label):player.AvailableCycles(site.label);
                bool active=site==selected&&(combat?houseSelected:cycleSelected);
                var r=new Rect(x+slot*(w+gap),pin.y,w,pin.height);
                var ink=left==0?Color.gray:active?ValleyOsd.Yellow:Color.white;
                Panel(r,left==0?ValleyOsd.Shade:ValleyOsd.Blue,ink);
                var old=GUI.color;GUI.color=ink;
                void Pixels(int px,int py,int width,int height)=>GUI.DrawTexture(
                    new Rect(r.x+(6+px*2)*scale,r.y+(5+py*2)*scale,width*2*scale+.1f,height*2*scale+.1f),Texture2D.whiteTexture);
                void Dot(int px,int py)=>Pixels(px,py,1,1);
                if(combat){
                    Pixels(6,1,7,2);Pixels(13,2,7,1);
                    Pixels(4,4,10,1);Pixels(4,5,2,2);Pixels(9,5,1,2);Pixels(13,5,2,2);
                    Pixels(1,7,19,3);Pixels(2,10,17,1);
                    for(int k=3;k<=15;k+=6){Pixels(k,11,4,2);Pixels(k+1,13,2,1);}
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
                Print(new Rect(r.x+51*scale,r.y,49*scale,r.height),digits,18*scale,ink,left+"/"+ValleyPlayer.HqCapacity);
                if(Event.current.type!=EventType.Repaint)continue;
                var hit=new Rect(GUI.matrix.MultiplyPoint3x4(r.position),r.size);
                if(combat)site.combatRect=hit;else site.cycleRect=hit;
            }
        }

        void Actions(float scale){

            var setup=new Rect(Screen.width*.5f-220*scale,Screen.height-61*scale,264*scale,44*scale);
            var deploy=new Rect(setup.xMax+8*scale,setup.y,168*scale,setup.height);
            if(Solo)deploy.x=(Screen.width-deploy.width)*.5f;
            else if(houseSelected){
                var actor=new Rect(setup.x-166*scale,setup.y,158*scale,setup.height);
                Panel(actor,ValleyOsd.Blue,Color.white);
                Print(actor,digits,17*scale,Color.white,"PLAYER SETUP");
                if(GUI.Button(actor,GUIContent.none,GUIStyle.none))Menu.SetupFromMap(false);
            }
            if(!Solo)Panel(setup,ValleyOsd.Blue,Color.white);
            Panel(deploy,ValleyOsd.Blue,ValleyOsd.Yellow);
            if(!Solo)Print(setup,digits,19*scale,Color.white,houseSelected?"VEHICLE SETUP":cycleSelected?"BICYCLE SETUP":"PLAYER SETUP");
            bool disabled=OutOfStock||TooExpensive;
            Print(deploy,digits,18*scale,disabled?Color.gray:ValleyOsd.Yellow,
                OutOfStock?"EMPTY":TooExpensive?"LOW SCORE":DeploymentPrice>0?"BUY  "+DeploymentPrice:"DEPLOY");
            string wallet="SCORE  "+player.CombatScore;
            if(DeploymentPrice>0)wallet+="    /    "+(Solo?"COST":"RESERVED")+"  "+DeploymentPrice;
            Print(new Rect(setup.x,setup.y-61*scale,460*scale,28*scale),digits,17*scale,TooExpensive?Color.red:Color.white,wallet);
            if(!Solo&&GUI.Button(setup,GUIContent.none,GUIStyle.none)){
                if(houseSelected)Menu.SetupVehicle(kit.scout!=0);else Menu.SetupFromMap(cycleSelected);
            }
            if(!disabled&&GUI.Button(deploy,GUIContent.none,GUIStyle.none))Deploy();
            if(blocked)Print(new Rect(setup.x,setup.y-32*scale,440*scale,30*scale),digits,17*scale,Color.white,"LAUNCH AREA BLOCKED");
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
            var matrix=GUI.matrix;
            if(MapPaused||Active&&Menu&&Menu.InDeploymentSetup)return;
            if(!Active&&player&&player.TryGetComponent<ValleyNajin>(out var rig)&&rig.ReviewLetters)return;
            try{if(Active)TapeOsd.Jitter();MapOverlay();if(Active)TapeOsd.Dropouts();}
            finally{GUI.matrix=matrix;}
        }
        void MapOverlay()
        {
            if(player&&player.PhoneActive&&!player.Paused)return;
            bool play=RunningSession&&!Active&&!player.Paused&&player.Health>0&&player.view.enabled;
            if(!play&&stage is not (Stage.Selecting or Stage.Countdown))return;
            if(caption==null)
            {
                korean=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,24);
                caption=new GUIStyle{alignment=TextAnchor.MiddleCenter,font=korean};
                digits=new GUIStyle{alignment=TextAnchor.MiddleCenter,font=Resources.Load<Font>("ValleyTape/Tape")};
            }
            float scale=Mathf.Clamp(Mathf.Min(Screen.width/1280f,Screen.height/720f),.65f,3f);
            var camera=play?player.view:strategic;
            if(play){AlliedMarkers(scale);OrdnanceMarkers(scale);}
            if(StagingBattle&&stage==Stage.Selecting)FieldMarkers(scale);
            if(play)foreach(var bike in player.fleet){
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
                Panel(tag,ValleyOsd.Blue,Color.white);
                Print(tag,digits,15*scale,Color.white,ownerName);
            }
            if(play)foreach(var n in player.rivals){
                if(!n||!n.HQWarning.Active)continue;
                var p=camera.WorldToScreenPoint(n.Position+Vector3.up*2.2f);
                if(p.z<camera.nearClipPlane||p.z>70||Physics.Linecast(camera.transform.position,n.Position+Vector3.up*2.1f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                var warning=new Rect(p.x-107*scale,Screen.height-p.y,214*scale,26*scale);
                Panel(warning,ValleyOsd.Blue,Color.white);
                Print(warning,digits,15*scale,Color.white,"OUT OF BOUNDS  "+n.HQWarning.Seconds);
            }
            Site nearby=null;
            Rect sightClearance=default;
            if(play&&player.Bicycle&&(player.Equipment.Selected is 6 or 7 or 8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or >=18 and <=29)&&player.Equipment.Visible
                &&player.GetComponent<ValleyNajin>() is ValleyNajin rider&&rider.ThirdPersonView){
                var viewport=camera.pixelRect;
                viewport.y=Screen.height-viewport.yMax;
                sightClearance=ValleyTape.MarkerBounds(viewport,rider.ThirdPersonReticleOffset,player.Equipment.Aim,true);
            }
            foreach(var site in sites)
            {
                if(Event.current.type==EventType.Repaint)site.cycleRect=site.combatRect=default;
                // The HUD anchor never changes the ground trigger or aerial spawn point.
                var anchor=site.marker;
                if(play){
                    float range=Vector3.Distance(player.transform.position,anchor);
                    if(site.available&&site.label.Length==1&&!player.InRange&&range<=ControlRadius){
                        nearby=site;
                        continue;
                    }
                    anchor.y+=Mathf.Clamp(range*.15f,3.5f,35);
                }
                var screen=camera.WorldToScreenPoint(anchor);
                if(screen.z<camera.nearClipPlane||!camera.pixelRect.Contains(new Vector2(screen.x,screen.y)))continue;
                float height=(play?44:38)*scale,width=site.label.Length>1?height*2.25f:height;
                var rect=new Rect(screen.x-width*.5f,Screen.height-screen.y-height*.5f,width,height);
                if(sightClearance.width>0){
                    float half=Mathf.Max(width*.5f,35*scale);
                    var labelArea=new Rect(screen.x-half,rect.yMin,2*half,height+21*scale);
                    if(labelArea.Overlaps(sightClearance))continue;
                }
                bool allowed=site.available&&CanSpawn(site.label)&&!Solo;
                bool enemy=CanSpawn(site.label,true)||Solo&&CanSpawn(site.label);
                bool focus=allowed&&!play&&(selected==site||rect.Contains(Event.current.mousePosition))&&site.available;
                var ink=focus?ValleyOsd.Blue:allowed||enemy?Color.white:Color.gray;
                Panel(rect,focus?ValleyOsd.Yellow:allowed?ValleyOsd.Blue:enemy?new Color(.56f,.055f,.075f):ValleyOsd.Shade,ink);
                var score=Score(site.label);
                if(!focus&&score.balance!=0)
                {
                    float fill=(height-4)*Mathf.Abs(score.balance);
                    var old=GUI.color;
                    GUI.color=score.balance>0?ValleyOsd.Yellow:new Color(.78f,.13f,.1f);
                    GUI.DrawTexture(new Rect(rect.x+2,rect.yMax-2-fill,width-4,fill),Texture2D.whiteTexture);
                    GUI.color=old;
                    if(score.balance>.5f)ink=ValleyOsd.Shade;
                }
                Print(rect,digits,height*.6f,ink,site.label);
                if(play)
                {
                    int metres=Mathf.RoundToInt(Vector3.Distance(player.transform.position,site.marker));
                    var distance=new Rect(screen.x-35*scale,rect.yMax,70*scale,21*scale);
                    Panel(distance,ValleyOsd.Shade,ValleyOsd.Shade);
                    Print(distance,digits,15*scale,Color.white,metres+" m");
                }
                else if(allowed&&stage==Stage.Selecting&&!(Locked&&Solo)){
                    if(GUI.Button(rect,GUIContent.none,GUIStyle.none))Choose(site.label,false);
                    if(!Solo&&site.label.EndsWith(" HQ"))FleetButtons(site,rect,scale);
                }
            }
            if(play)
            {
                if(nearby!=null&&!Solo)CaptureSignal(nearby,scale);
                if(announcement>0)
                {
                    float width=Mathf.Min(Screen.width-8,400*scale);
                    var notice=new Rect((Screen.width-width)/2,Screen.height*.18f,width,38*scale);
                    Panel(notice,ValleyOsd.Menu,Color.white);
                    Print(notice,caption,20*scale,Color.white,message);
                }
                return;
            }
            if(Home!=null&&!Solo&&stage!=Stage.Selecting){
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
                    player.EndPhone(false);Home=null;RunningSession=false;strategic.enabled=false;RestoreListenerAndFog();GetComponent<ValleyWeather>()?.ClearWeather();
                    player.view.enabled=true;selected=null;cycleSelected=false;Enter(Stage.Inactive);return;
                }
            }
            if(stage==Stage.Selecting)RoleBar(scale);
            if(stage==Stage.Selecting&&selected!=null){Actions(scale);return;}
            bool counting=stage==Stage.Countdown;
            float w=Mathf.Min(Screen.width-12,scale*(counting?490:340)),h=scale*(counting?104:46);
            var box=new Rect((Screen.width-w)*.5f,Screen.height-h-16*scale,w,h);
            Panel(box,ValleyOsd.Blue,Color.white);
            if(!counting)
            {
                Print(box,caption,22*scale,Color.white,Home==null?"SELECT YOUR HQ":"SELECT A SPAWN POINT");
                return;
            }
            var label=new Rect(box.x,box.y,w,h*.43f);
            Print(label,caption,24*scale,Color.white,selected.label+"   DEPLOYING");
            var number=new Rect(box.x,label.yMax,w,h*.52f);
            Print(number,digits,46*scale,ValleyOsd.Yellow,Mathf.CeilToInt(Mathf.Max(0,layout.countdown-elapsed)).ToString());
        }

        void OnDestroy()
        {
            RestoreListenerAndFog();
            if(korean)Destroy(korean);
            if(strategic)Destroy(strategic.gameObject);
        }
    }
}
