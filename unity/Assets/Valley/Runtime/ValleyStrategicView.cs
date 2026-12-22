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

    public sealed class ValleyStrategicView : MonoBehaviour
    {
        [Min(.1f)] public float captureRadius=8, captureSeconds=15;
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
        internal bool RaidNearby(Vector3 position,out Vector3 goal){
            goal=position;
            float nearest=26*26;
            if(!RunningSession||Active)return false;
            foreach(var site in sites){
                if(!site.available||site.label.Length!=1||Score(site.label).owner==-1)continue;
                float dist=(position-site.marker).sqrMagnitude;
                if(dist>=nearest)continue;
                nearest=dist;goal=site.marker;
            }
            return nearest<26*26;
        }

        void CaptureSignal(Site site,float scale){
            var score=Score(site.label);
            bool secured=score.balance>=1;
            bool neutralizing=score.balance<0;
            float progress=neutralizing?1+score.balance:score.balance;
            var tint=score.contested?Color.white:ValleyOsd.Yellow;
            string status=score.contested?"거점 경합 중 · 점령 일시 정지":secured?"거점 점령 완료":neutralizing?"상대 거점 무력화 중":"거점 점령 중";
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
        internal Occupation Score(string id)=>scores[id];

        void CaptureSites(float dt)
        {
            if(!RunningSession||player.Paused)return;
            announcement=Mathf.Max(0,announcement-dt);
            float radius2=captureRadius*captureRadius;
            foreach(var site in sites)
            {
                if(!site.available||site.label.Length!=1)continue;
                bool friendly=player.Health>0&&!player.InRange&&
                    (player.transform.position-site.marker).sqrMagnitude<=radius2;
                bool hostile=false;
                foreach(var rival in player.rivals)
                    if(rival&&!rival.Fallen&&(rival.Position-site.marker).sqrMagnitude<=radius2)hostile=true;
                foreach(var entry in participants)
                {
                    if(!entry.Key||!entry.Key.gameObject.activeInHierarchy||
                        (entry.Key.position-site.marker).sqrMagnitude>radius2)continue;
                    if(entry.Value)hostile=true;else friendly=true;
                }
                if(!Score(site.label).Step(friendly,hostile,dt/Mathf.Max(.1f,captureSeconds)))continue;
                announcement=3;
                message=site.label+(hostile?" 거점을 상대 팀이 점령했습니다":" 거점을 점령했습니다");
            }
        }

        enum Stage { Inactive, Selecting, Countdown, Aligning, Descending, Ascending }
        sealed class Site
        {
            public string label;
            public Vector3 marker,ground;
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
        internal Vector3 MarkerFor(string id)=>Array.Find(sites,site=>site.label==id).marker;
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

        internal bool Begin(bool useFullscreen)
        {
            if(!strategic||Active)return false;
            RefreshSites();
            if(AvailableSites==0)return false;
            RunningSession=true;fullscreen=useFullscreen;
            player.world.Map.StrategicBounds=layout;
            EnableCamera();
            PlaceOverview();
            Enter(Stage.Selecting);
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

        bool FindSpawn(Vector3 at,out Vector3 ground)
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
            var candidate=Array.Find(sites,site=>site.label==id);
            if(candidate==null||!candidate.available)return false;
            selected=candidate;
            Enter(Stage.Countdown);
            return true;
        }

        internal bool ManualClock { get; set; }
        void Update()
        {
            if(!ManualClock){
                if(Active&&stage!=Stage.Ascending)player.StageBicycles();
                Advance(Time.unscaledDeltaTime);
            }
        }

        internal void Advance(float dt)
        {
            if(!Active){CaptureSites(dt);return;}
            elapsed+=dt;
            switch(stage)
            {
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
                    Enter(Stage.Aligning);
                    break;
                case Stage.Aligning:
                    strategic.transform.position=Vector3.Lerp(from,overSite,Smooth(elapsed/.8f));
                    if(elapsed>=.8f)Enter(Stage.Descending);
                    break;
                case Stage.Descending:
                    strategic.transform.position=Vector3.Lerp(overSite,eye,Smooth(elapsed/3.5f));
                    strategic.transform.rotation=Quaternion.Slerp(down,eyeRotation,Smooth((elapsed-2.45f)/1.05f));
                    if(elapsed>=3.5f)FinishDescent();
                    break;
                case Stage.Ascending:
                    var high=new Vector3(from.x,overview.y,from.z);
                    strategic.transform.position=elapsed<2.6f?Vector3.Lerp(from,high,Smooth(elapsed/2.6f)):
                        Vector3.Lerp(high,overview,Smooth((elapsed-2.6f)/1.15f));
                    strategic.transform.rotation=Quaternion.Slerp(fromRotation,down,Smooth(elapsed/2.6f));
                    if(elapsed>=3.75f)
                    {
                        RefreshSites();PlaceOverview();selected=null;Enter(Stage.Selecting);
                    }
                    break;
            }
            if(ownsFog)ApplyFog();
        }

        void ApplyFog()
        {
            float altitude=strategic.transform.position.y;
            RenderSettings.fogDensity=groundFog*Mathf.Lerp(1,.22f,Mathf.InverseLerp(90,viewHeight,altitude));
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
            float yaw=eyeRotation.eulerAngles.y;
            if(player.Health<=0)player.RespawnAt(selected.ground,yaw,0);
            else player.Warp(selected.ground,yaw,0);
            player.SelectPatrolBase(selected.label);
            player.CombatBoundary.Reset();
            strategic.enabled=false;
            RestoreListenerAndFog();
            player.view.enabled=true;
            Enter(Stage.Inactive);
            player.PlayTape(fullscreen);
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
            try{TapeOsd.Jitter();MapOverlay();if(Active)TapeOsd.Dropouts();}
            finally{GUI.matrix=matrix;}
        }
        void MapOverlay()
        {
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
            Site nearby=null;
            foreach(var site in sites)
            {
                // The HUD anchor never changes the ground trigger or aerial spawn point.
                var anchor=site.marker;
                if(play){
                    float range=Vector3.Distance(player.transform.position,anchor);
                    if(site.available&&site.label.Length==1&&!player.InRange&&range<=captureRadius){
                        nearby=site;
                        continue;
                    }
                    anchor.y+=Mathf.Clamp(range*.15f,3.5f,35);
                }
                var screen=camera.WorldToScreenPoint(anchor);
                if(screen.z<camera.nearClipPlane||!camera.pixelRect.Contains(new Vector2(screen.x,screen.y)))continue;
                float height=(play?44:38)*scale,width=site.label.Length>1?height*2.25f:height;
                var rect=new Rect(screen.x-width*.5f,Screen.height-screen.y-height*.5f,width,height);
                bool focus=!play&&(selected==site||rect.Contains(Event.current.mousePosition))&&site.available;
                var ink=focus?ValleyOsd.Blue:site.available?Color.white:Color.gray;
                Panel(rect,focus?ValleyOsd.Yellow:ValleyOsd.Blue,ink);
                var score=Score(site.label);
                if(!focus&&score.balance!=0)
                {
                    float fill=(height-4)*Mathf.Abs(score.balance);
                    var old=GUI.color;
                    GUI.color=score.balance>0?ValleyOsd.Yellow:ValleyOsd.Cyan;
                    GUI.DrawTexture(new Rect(rect.x+2,rect.yMax-2-fill,width-4,fill),Texture2D.whiteTexture);
                    GUI.color=old;
                    if(Mathf.Abs(score.balance)>.5f)ink=ValleyOsd.Shade;
                }
                Print(rect,digits,height*.6f,ink,site.label);
                if(play)
                {
                    int metres=Mathf.RoundToInt(Vector3.Distance(player.transform.position,site.marker));
                    var distance=new Rect(screen.x-35*scale,rect.yMax,70*scale,21*scale);
                    Panel(distance,ValleyOsd.Shade,ValleyOsd.Shade);
                    Print(distance,digits,15*scale,Color.white,metres+" m");
                }
                else if(site.available&&GUI.Button(rect,GUIContent.none,GUIStyle.none))Select(site.label);
            }
            if(play)
            {
                if(nearby!=null)CaptureSignal(nearby,scale);
                if(announcement>0)
                {
                    float width=Mathf.Min(Screen.width-8,400*scale);
                    var notice=new Rect((Screen.width-width)/2,Screen.height*.18f,width,38*scale);
                    Panel(notice,ValleyOsd.Menu,Color.white);
                    Print(notice,caption,20*scale,Color.white,message);
                }
                return;
            }
            if(!player.PlaybackStarted){
                var back=new Rect(Screen.width-182*scale,Screen.height-61*scale,164*scale,44*scale);
                Panel(back,ValleyOsd.Blue,Color.white);
                Print(back,caption,21*scale,Color.white,"뒤로 가기");
                if(GUI.Button(back,GUIContent.none,GUIStyle.none)){
                    RunningSession=false;strategic.enabled=false;RestoreListenerAndFog();
                    player.view.enabled=true;selected=null;Enter(Stage.Inactive);return;
                }
            }
            bool counting=stage==Stage.Countdown;
            float w=Mathf.Min(Screen.width-12,scale*(counting?490:340)),h=scale*(counting?104:46);
            var box=new Rect((Screen.width-w)*.5f,Screen.height-h-16*scale,w,h);
            Panel(box,ValleyOsd.Blue,Color.white);
            if(!counting)
            {
                Print(box,caption,22*scale,Color.white,"리스폰할 거점을 선택하세요");
                return;
            }
            var label=new Rect(box.x,box.y,w,h*.43f);
            Print(label,caption,24*scale,Color.white,selected.label+" 거점에서 리스폰합니다");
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
