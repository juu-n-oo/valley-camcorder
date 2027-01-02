using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        // The competition strip is painted in its own 960 x 720 canvas.
        // World labels and the chart instead use top-left screen pixels.
        // Register exactly the rectangles painted in this repaint, including
        // extra faction rows, a varying objective width and temporary notices.
        readonly Rect[] livePlates=new Rect[4];
        int plateFrame=-1,plateCount;
        BattlePost hudFocus;
        Rect HudPlate(Rect local){
            if(plateCount<livePlates.Length){
                var m=GUI.matrix;
                var min=m.MultiplyPoint3x4(local.min);
                var max=m.MultiplyPoint3x4(local.max);
                livePlates[plateCount++]=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            }
            return local;
        }
        static Rect PadLabel(Rect box,float padding){
            return Rect.MinMaxRect(box.xMin-padding,box.yMin-padding,box.xMax+padding,box.yMax+padding);
        }
        static float SurveyScale(Rect vp)=>Mathf.Clamp(vp.height/760,.62f,3.6f);
        static Rect SurveyBack(Rect area,float bar,bool large){
            return new Rect(area.x-2,area.y-(large?bar:2),area.width+4,area.height+bar+(large?bar:2));
        }

        struct WorldPin {
            internal Site site;
            internal BattlePost post;
            internal Vector3 screen;
            internal float priority;
            internal int metres;
        }
        WorldPin[] worldPins;
        int pinCount,pinLimit;
        bool postInside;
        float checkRoof;
        Vector3 roofProbe;
        bool underRoof;
        bool InLodge(Vector3 feet){
            if(ValleyBlock.HasRoutes||player.Car||player.Bicycle)return false;
            if(Time.unscaledTime<checkRoof&&(feet-roofProbe).sqrMagnitude<.36f)return underRoof;
            checkRoof=Time.unscaledTime+.2f;roofProbe=feet;
            var origin=feet+Vector3.up*1.25f;
            underRoof=Physics.Raycast(origin,Vector3.up,out var hit,5.4f,
                player.interactionMask,QueryTriggerInteraction.Ignore)&&hit.normal.y<-.4f&&
                !hit.rigidbody&&!hit.collider.transform.IsChildOf(player.transform)&&
                !hit.collider.GetComponentInParent<ValleyCharacterDemo>()&&
                !hit.collider.GetComponentInParent<ValleyHouseArmor>();
            return underRoof;
        }
        void BeginWorldPins(Camera view,float scale){
            SurveyLayer(player.transform.position);
            postInside=chartRoom!=null||InLodge(player.transform.position);
            float margin=Mathf.Max(2,scale*3);
            var vp=view.pixelRect;
            if(plateFrame==Time.frameCount)for(int i=0;i<plateCount;i++)
                ReserveLabel(PadLabel(livePlates[i],margin));
            if(survey&&!player.InRange)
                ReserveLabel(PadLabel(SurveyBack(ChartWindow(vp),17*SurveyScale(vp),false),margin));
            // Context actions (elevator, door, resupply, rider) are centred
            // on the lower tape. Their row grows upward on short displays.
            if(!player.Car&&(!string.IsNullOrEmpty(player.Prompt)||player.Resupply!=null&&player.Resupply.Active)){
                float band=Mathf.Min(vp.height*.18f,Mathf.Max(vp.height*.081f,46));
                ReserveLabel(new Rect(vp.xMin,Screen.height-vp.yMin-band,vp.width,band));
            }
            pinCount=0;
            if(worldPins==null||worldPins.Length<sites.Length)worldPins=new WorldPin[sites.Length];
            pinLimit=postInside?2:Mathf.Clamp(Mathf.FloorToInt(vp.width/(scale*255)),3,6);
            if(worldCheck)BeginPinCheck(vp);
        }

        // Keep passengers and nearby allies easy to pick out. A soldier on
        // another floor still has a team cue and can be located on the chart.
        bool QuietAlly(Vector3 at,float distanceSq){
            if(!postInside)return false;
            if(distanceSq>22*22)return true;
            if(chartRoom==null)return false;
            return !ValleyTower.TryLocate(at,out int n,out int f,out _)||
                n!=chartRoom.number||f!=chartStorey;
        }
        static string PlaceCode(BattlePost post,Vector3 feet){
            if(!post.InBuilding)return post.id;
            var p=post.level;
            int sign=0;
            if(ValleyTower.TryLocate(feet,out int n,out int f,out _)&&n==p.building)sign=p.floor.CompareTo(f);
            else if(Mathf.Abs(post.point.y-feet.y)>1.25f)sign=post.point.y>feet.y?1:-1;
            return post.id+(sign>0?" ^ ":sign<0?" v ":"   ")+p.caption;
        }
        bool CurrentStorey(BattlePost p){
            return chartRoom==null||p!=null&&p.InBuilding&&p.level.building==chartRoom.number&&
                p.level.floor==chartStorey&&chartType!="Lift";
        }
        // Ground search can move a control volume off its original grid
        // point. Survey, world range and deployment use its live centre.
        // HQ restrictions still use the authorised HQ marker.
        static Vector3 TacticalSite(Site site,BattlePost p)=>p!=null&&!p.home?p.point:site.marker;
        static Vector3 PostAnchor(Site site,BattlePost p,float range,bool inside){
            var marker=TacticalSite(site,p);
            if(p!=null&&!p.home)marker.y+=.3f;
            // Do not move a sign several storeys above its actual room.
            marker.y+=(inside||p!=null&&p.InBuilding) ? .82f : Mathf.Clamp(range*.15f,3.5f,35);
            return marker;
        }
        void PlanWorldPins(Camera view,string nearby){
            var feet=player.transform.position;
            var eye=view.transform.position;
            var vp=view.pixelRect;
            foreach(var site in sites){
                site.cycleRect=site.combatRect=default;
                if(site.label==nearby||!MapSite(site,out var p))continue;
                float distance=Vector3.Distance(feet,TacticalSite(site,p));
                // The persistent upper strip and floor arrows on the survey
                // still identify a target above, below, or behind the walls.
                if(!CurrentStorey(p)||postInside&&distance>46){
                    if(worldCheck)hiddenStoreys++;
                    continue;
                }
                var anchor=PostAnchor(site,p,distance,postInside);
                var screen=view.WorldToScreenPoint(anchor);
                if(screen.z<view.nearClipPlane||!vp.Contains(new Vector2(screen.x,screen.y)))continue;
                bool objective=p!=null&&(p==hudFocus||p.contested);
                if(postInside&&ClosedToControl(eye,anchor)){
                    if(worldCheck)hiddenWalls++;
                    continue;
                }
                // At street level avoid a second row of distant high-rise
                // labels through intervening blocks. Keep the current target.
                if(!postInside&&!objective&&p!=null&&p.InBuilding&&
                    (distance>75||ClosedToControl(eye,anchor))){
                    if(worldCheck)hiddenStoreys++;
                    continue;
                }
                float priority=distance-(objective?240:0);
                if(p!=null&&p.home&&p.owner==PlayerTeam&&IsCarrier(null))priority-=360;
                int at=pinCount++;
                while(at>0&&worldPins[at-1].priority>priority){worldPins[at]=worldPins[at-1];at--;}
                worldPins[at]=new WorldPin{site=site,post=p,screen=screen,priority=priority,
                    metres=Mathf.RoundToInt(distance)};
            }
        }

        // Read-only audit of the world overlay on real rendered frames.
        // The existing --hud-label-log check covers all registered labels.
        static readonly bool worldCheck=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--match-hud-check")>=0;
        int worldFrames,indoorFrames,drawnPosts,hiddenStoreys,hiddenWalls,worldErrors,chartSamples;
        float chartError;
        int worldStrip,worldChart,worldCapture,worldRooms,lastBuilding=-1,lastStorey;
        string lastSpace;
        void BeginPinCheck(Rect vp){
            worldFrames++;if(postInside)indoorFrames++;
            if(plateFrame==Time.frameCount&&plateCount>0){
                worldStrip++;
                if(hudFromCamera||(hudLocation-player.transform.position).sqrMagnitude>4.01f)worldErrors++;
            }
            if(survey&&!player.InRange)worldChart++;
            int house=chartRoom?.number??0;
            string room=underRoof&&postInside&&house==0?"Lodge":chartType;
            if(house==lastBuilding&&lastStorey==chartStorey&&lastSpace==room)return;
            worldRooms++;
            lastBuilding=house;lastStorey=chartStorey;lastSpace=room;
            Debug.Log($"HUD ROOM frame={Time.frameCount} place={room} building={house} floor={chartStorey} viewport={vp} canvas={Screen.width}x{Screen.height} fixed={plateCount} limit={pinLimit}");
        }
        void AuditWorldPin(Camera view,WorldPin pin,Rect rect,float scale){
            drawnPosts++;
            var vp=view.pixelRect;
            float half=Mathf.Max(35*scale,rect.width*.5f);
            var label=new Rect(rect.center.x-half,rect.y,half*2,rect.height+21*scale);
            var marker=pin.post!=null&&!pin.post.home?pin.post.point:pin.site.marker;
            float metres=Vector3.Distance(player.transform.position,marker);
            var screen=view.WorldToScreenPoint(PostAnchor(pin.site,pin.post,metres,postInside));
            float x=Mathf.Clamp(screen.x,vp.xMin+half,vp.xMax-half);
            bool ok=Mathf.Abs(rect.center.x-x)<.08f&&pin.metres==Mathf.RoundToInt(metres)&&
                CurrentStorey(pin.post)&&anchoredCount>0&&anchoredLabels[anchoredCount-1].Overlaps(label);
            if(plateFrame==Time.frameCount)for(int i=0;i<plateCount;i++)ok&=!label.Overlaps(livePlates[i]);
            if(survey&&!player.InRange)ok&=!label.Overlaps(SurveyBack(ChartWindow(vp),17*SurveyScale(vp),false));
            if(!ok&&++worldErrors<=6)Debug.LogWarning($"HUD POST wrong frame={Time.frameCount} site={pin.site.label} pixels={label} target={screen} range={metres:F2}");
        }
        internal bool ReviewWorldPins(){
            if(!worldCheck)return true;
            bool pass=worldFrames>0&&worldErrors==0&&auditOutside==0&&auditConflicts==0;
            Debug.Log($"HUD WORLD pass={pass} frames={worldFrames} strip={worldStrip} map={worldChart} capture={worldCapture} inside={indoorFrames} transitions={worldRooms} posts={drawnPosts} byFloor={hiddenStoreys} byWall={hiddenWalls} coords={worldErrors} overlap={auditConflicts} edge={auditOutside} mapped={chartSamples} mapErrorPx={chartError:F3}");
            return pass;
        }
    }
}
