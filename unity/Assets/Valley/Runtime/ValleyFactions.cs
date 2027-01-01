using System;
using UnityEngine;

namespace ValleyCamcorder
{
    internal enum FieldRole { Najin, Bear, Rabbit }

    internal static partial class FieldUniform
    {
        static readonly int[][] kits={new int[11],new int[11],new int[11]};
        internal static bool Chosen;
        internal static FieldRole Role {get; private set;}
        internal static void Wear(FieldRole role,ValleyPlayer player)
        {
            if(Role==role)return;
            IndexFit.Clothes.CopyTo(kits[(int)Role],0);
            looks[(int)Role]=uniform;
            Role=role;
            uniform=looks[(int)role];
            if(uniform==null)RollUniform();
            kits[(int)role].CopyTo(IndexFit.Clothes,0);
            player.GetComponent<ValleyNajin>()?.Redress();
        }

        static readonly SchoolLook[] looks=new SchoolLook[3];
        static SchoolLook uniform;
        internal static bool HelmetWorn=>Role!=FieldRole.Najin&&uniform!=null&&uniform.helmet>0;
        internal static bool HoodWorn=>Role!=FieldRole.Najin&&uniform!=null&&uniform.hood;
        internal static void ReviewDress(int profile,ValleyPlayer player){
            Role=(FieldRole)(profile/3);
            int option=profile%3;
            Array.Clear(IndexFit.Clothes,0,IndexFit.Clothes.Length);
            uniform=null;
            if(Role==FieldRole.Najin){
                if(option==1){IndexFit.Clothes[1]=2;IndexFit.Clothes[3]=1;IndexFit.Clothes[4]=1;}
                if(option==2){IndexFit.Clothes[5]=2;IndexFit.Clothes[6]=1;IndexFit.Clothes[9]=4;}
            }else{
                var rules=SchoolRules.Current;
                uniform=rules.Draw(370+profile,rules.storiesThrough);
                uniform.rabbit=Role==FieldRole.Rabbit;uniform.hood=option==1;
                uniform.helmet=option==2?1:0;uniform.top=0;
                uniform.pants=option;uniform.pads=option==0?0:3;uniform.torso=option;
                uniform.Reset();
            }
            player.GetComponent<ValleyNajin>().Redress();
        }
        internal static void RollUniform(){
            if(Role==FieldRole.Najin){uniform=null;return;}
            uniform=SchoolRules.Current.Draw(ValleyCharacterDemo.NextKitSeed(),SchoolRules.Current.storiesThrough);
            uniform.rabbit=Role==FieldRole.Rabbit;
        }
        internal static void Dress(Transform root,Transform[] bones){
            foreach(var bone in bones){
                if(!bone)continue;
                var old=bone.Find("Patrol uniform");
                if(old){old.gameObject.SetActive(false);old.SetParent(null);UnityEngine.Object.Destroy(old.gameObject);}
            }
            var rig=root.Find("Patrol arms");
            if(rig){rig.gameObject.SetActive(false);rig.SetParent(null);UnityEngine.Object.Destroy(rig.gameObject);}
            bool soldier=Role!=FieldRole.Najin;
            foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                r.forceRenderingOff=soldier;
            foreach(string name in new[]{"Najin head","Najin ponytail"}){
                var piece=root.Find(name);
                if(piece)piece.gameObject.SetActive(!soldier);
            }
            if(!soldier)return;
            if(uniform==null)RollUniform();
            ValleyCharacterDemo.PlayerUniform(root,bones,uniform);
            Debug.Log($"FIELD outfit {Role} top={uniform.top} pants={uniform.pants} helmet={uniform.helmet}");
        }
    }

    public sealed partial class ValleyPlayer
    {
        internal bool Teams=>StrategicView&&StrategicView.RunningSession&&StrategicView.Home!=null;
        internal bool Allied(ValleyCharacterDemo actor)=>Teams&&actor&&(StrategicView.Managed?
            !StrategicView.Enemies(null,actor):!StrategicView.Solo&&!actor.Opposition);
        internal bool CanHit(ValleyCharacterDemo shooter,ValleyCharacterDemo actor)=>
            actor&&actor!=shooter&&(Teams&&StrategicView.Managed?StrategicView.MatchCanHit(shooter,actor):shooter?Teams&&actor.Rabbit!=shooter.Rabbit:!Allied(actor));
    }

    internal sealed partial class ValleyHouseArmor
    {
        // The primary shell is authored in the vehicle pivot space. Keep
        // the label clear of the roof even on pitched or tracked variants.
        float labelRoof;
        internal Vector3 RoofMarker {
            get {
                if(labelRoof<=0){
                    var shell=fit?.pieces[0];
                    float fallback=Scout?Headroom:2.26f;
                    labelRoof=shell?Mathf.Max(shell.bounds.max.y,fallback):fallback;
                }
                return transform.TransformPoint(0,labelRoof+.045f,0);
            }
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal static Mesh MaskMesh(bool rabbit){
            PrepareActors();
            return Array.Find(costumes,m=>int.Parse(m.name.Split('-')[1])==(rabbit?18:5));
        }
        // Cache the rigid head accessories in the same bone space used by
        // SchoolKit.Piece. Recompute the upper support from the live pose.
        static Mesh bearCrown,rabbitCrown;
        Bounds crown;
        SchoolLook crownLook;
        internal Vector3 OverheadAnchor {
            get {
                var head=joints[5];
                if(look==null)return head.position+Vector3.up*(.34f*ActorScale+.018f);
                if(crownLook!=look){
                    crownLook=look;
                    if(look.rabbit&&!rabbitCrown)rabbitCrown=MaskMesh(true);
                    if(!look.rabbit&&!bearCrown)bearCrown=MaskMesh(false);
                    crown=(look.rabbit?rabbitCrown:bearCrown).bounds;
                    if(look.hood)crown.Encapsulate(kitMeshes[13].bounds);
                    if(look.helmet>0)crown.Encapsulate(kitMeshes[14].bounds);
                }
                var m=head.localToWorldMatrix;
                var e=crown.extents;
                var p=m.MultiplyPoint3x4(crown.center);
                p.y+=Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z+.014f;
                return p;
            }
        }
        internal bool Opposition=>!guide||!guide.Teams||(guide.StrategicView.Managed?
            guide.StrategicView.TeamOf(this)!=guide.StrategicView.PlayerTeam:Rabbit!=guide.StrategicView.HomeRabbit);
        internal ValleyCharacterDemo opponent;
        internal Vector3 EnemyCentre=>opponent?opponent.armor?opponent.armor.HullTarget:opponent.FootCentre:guide.Car?guide.Car.HullTarget:guide.GameCentre;
        Vector3 EnemyFeet=>opponent?opponent.Position:visitor.position;
        float nextScan;
        bool selectedPlayer;
        float recogniseAt;
        internal int blockedTriggers,directChecks;
        internal float approachUntil;
        internal bool Acquire(Vector3 at)
        {
            if(!guide.Teams||arena){opponent=null;return true;}
            bool playerEnemy=!guide.Staging&&!guide.Allied(this)&&guide.Health>0;
            if(Time.time<nextScan){
                if(opponent&&!opponent.Fallen&&opponent.Health>0&&guide.StrategicView.Enemies(this,opponent))return true;
                if(!opponent&&playerEnemy&&(!guide.StrategicView.Managed||selectedPlayer))return true;
                // An empty sweep is also a result. Without this, every ally scans the
                // entire roster on every frame before the squads meet.
                if(guide.StrategicView.Managed)return false;
            }
            // Desynchronise the squad after a common spawn time.
            int difficulty=guide.StrategicView.Managed?guide.StrategicView.Rules.difficulty:1;
            nextScan=Time.time+(difficulty==0?.36f:difficulty==2?.18f:.24f)+.006f*(GetEntityId().GetHashCode()&15);
            var prior=opponent;
            var eye=SightOrigin(at);
            float limit=SightLimit;limit*=limit;
            opponent=null;
            int overCover=2;
            float Rank(Vector3 point,ValleyCharacterDemo candidate=null){
                float d=(point-at).sqrMagnitude;
                if(guide.StrategicView.Managed&&(d>limit||!InField(point-at)))return float.PositiveInfinity;
                if(d<limit&&Physics.Linecast(eye,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    var screen=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
                    if(guide.StrategicView.Managed&&screen&&screen!=this&&!guide.StrategicView.Enemies(this,screen))
                        return float.PositiveInfinity;
                    // The seated player's collider belongs to the cycle, not
                    // to the disabled walking controller. Only the candidate's
                    // own bike can be the visible end of this line of sight.
                    var riding=candidate?candidate.patrolBike:guide.Bicycle;
                    if(!screen&&!hit.collider.GetComponentInParent<ValleyPlayer>()
                       &&!hit.collider.GetComponentInParent<ValleyHouseArmor>()&&!IsPane(hit.collider)
                       &&(!riding||hit.collider.GetComponentInParent<ValleyBicycle>()!=riding)){
                        if(!guide.StrategicView.Managed)d+=limit;
                        else{
                            // The standard visibility test accepts an exposed
                            // shoulder. Do not discard that candidate at the
                            // earlier waist-height scan behind a low sill.
                            bool gunwale=airPassenger!=null&&airPassenger.Free&&
                                (candidate?candidate.airPassenger!=null:guide.OnDeck)&&
                                ValleyAirSurface.Find(hit.collider,out var plate)&&plate.part==AirPart.Hull;
                            if((!riding&&!gunwale&&(!ScopedPatrol||d<25*25))||overCover<=0||
                               candidate&&candidate.armor||!candidate&&guide.Car||
                               hit.distance>7&&d>(hit.distance+7)*(hit.distance+7))return float.PositiveInfinity;
                            float rise=riding?.24f:ExposedRise(candidate,point);
                            if(rise<.005f)return float.PositiveInfinity;
                            overCover--;
                            point+=Vector3.up*rise;
                            if(Physics.Linecast(eye,point,out var upper,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&
                               (!riding||upper.collider.GetComponentInParent<ValleyBicycle>()!=riding)&&
                               (candidate?upper.collider.GetComponentInParent<ValleyCharacterDemo>()!=candidate:
                                    upper.collider.GetComponentInParent<ValleyPlayer>()!=guide))return float.PositiveInfinity;
                        }
                    }
                }
                if(d<limit&&CanopyBlocked(eye,point))return float.PositiveInfinity;
                return d;
            }
            float armorWeight=VehiclePriority;
            float nearest=playerEnemy?Rank(guide.Car?guide.Car.HullTarget:guide.GameCentre)*(guide.Car?armorWeight:1):float.PositiveInfinity;
            if(selectedPlayer&&guide.StrategicView.Managed)nearest*=FollowThrough?.68f:.86f;
            foreach(var unit in guide.rivals){
                if(!unit||unit.Fallen||unit.Health<=0||!guide.StrategicView.Enemies(this,unit))continue;
                var point=unit.armor?unit.armor.HullTarget:unit.FootCentre;
                // Occlusion only adds cost. Never raycast a candidate whose best
                // possible weighted distance already loses to a tested target.
                float lower=(point-at).sqrMagnitude;
                float weight=unit.armor&&(guide.StrategicView.Managed||armor&&lower<90*90)?armorWeight:1;
                if(prior==unit&&guide.StrategicView.Managed)weight*=FollowThrough?.68f:.86f;
                if(lower*weight>=nearest)continue;
                float d=Rank(point,unit)*weight;
                if(d<nearest){nearest=d;opponent=unit;}
            }
            bool local=!opponent&&playerEnemy&&!float.IsPositiveInfinity(nearest);
            if(prior!=opponent||guide.StrategicView.Managed&&selectedPlayer!=local){
                // Losing a fast rider around a corner starts a brief search
                // of the last observed route. It never grants a live target.
                bool trail=!opponent&&!local&&playerEnemy&&selectedPlayer&&lastContactRode&&
                    observedAt==personalSightAt&&Time.time-personalSightAt<.65f;
                if(!trail){memory=0;observedVelocity=Vector3.zero;}
                else memory=Mathf.Min(memory,2.6f);
                personalSightAt=-10;tankTarget=null;
                seenInPerson=-100;recogniseAt=float.PositiveInfinity;followUntil=0;
            }
            selectedPlayer=local;
            return opponent||local;
        }
    }

    public sealed partial class ValleyStrategicView
    {
        internal bool HomeRabbit=>FieldUniform.Role==FieldRole.Rabbit;
        internal bool Solo=>!Managed&&FieldUniform.Role==FieldRole.Najin;
        internal bool Locked=>RunningSession&&Home!=null;
        readonly Vector3[] contactSpawns=new Vector3[2];
        int contactMask;
        string contactSite;
        // Only the two advance scouts start in contact. Reinforcements still use held posts.
        internal bool TakeContact(int slot,out Vector3 point,out string id){
            point=default;id=contactSite;
            if(!Solo||slot<0||slot>1||(contactMask&(1<<slot))==0)return false;
            point=contactSpawns[slot];contactMask&=~(1<<slot);
            return true;
        }
        void PrepareContact(){
            contactMask=0;contactSite=null;
            if(!Solo||selected==null)return;
            var drop=selected.ground;
            foreach(var site in sites){
                if(!site.available||site.label.Length!=1||Vector3.Distance(site.marker,drop)>58)continue;
                foreach(var post in player.stations){
                    if(Vector3.Distance(post,site.marker)>25||Vector3.Distance(post,drop)<24)continue;
                    if(!FindSpawn(post,out var a)||Restricted(a,true)||Restricted(a,false))continue;
                    for(int i=0;i<12;i++){
                        var facing=Quaternion.Euler(0,30*i,0)*Vector3.forward;
                        if(!FindSpawn(a+facing*12,out var b)||Restricted(b,true)||Restricted(b,false))continue;
                        if(Vector3.Distance(b,drop)<22||Vector3.Distance(a,b)<8||Mathf.Abs(a.y-b.y)>2)continue;
                        if(Physics.Linecast(a+Vector3.up*1.2f,b+Vector3.up*1.2f))continue;
                        contactSpawns[0]=a;contactSpawns[1]=b;contactSite=site.label;contactMask=3;
                        return;
                    }
                }
            }
        }
        internal void PickRole(FieldRole role,bool preview=false)
        {
            if(Locked&&(role!=FieldUniform.Role||selected!=null))return;
            FieldUniform.Wear(role,player);
            if(stage!=Stage.Selecting)return;
            if(RandomInsertion){PrepareDrop();return;}
            ClearDrop();
            if(!Solo){if(selected!=null&&selected.label=="NAJIN")selected=null;return;}
            cycleSelected=houseSelected=blocked=false;
            selected=null;
            foreach(var site in sites){
                if(!site.available||site.label.Length!=1)continue;
                for(int i=0;i<16;i++){
                    var probe=site.marker+Quaternion.Euler(0,22.5f*i,0)*Vector3.forward*34;
                    if(!layout.Contains(probe)||!FindSpawn(probe,out var p))continue;
                    if(Vector3.Distance(p,MarkerFor("NE HQ"))<65||Vector3.Distance(p,MarkerFor("SW HQ"))<65)continue;
                    selected=new Site{label="NAJIN",available=true,ground=p,marker=p};
                    if(!preview)StartField();
                    return;
                }
            }
            blocked=true;
        }

        void RoleBar(float scale){
            float w=Mathf.Min(202*scale,(Screen.width-32)/3f);
            float x=(Screen.width-3*w)/2;
            for(int i=0;i<3;i++){
                var role=(FieldRole)((i+1)%3);
                if(Locked&&role!=FieldUniform.Role)continue;
                var r=Locked&&Managed?
                    new Rect(10*scale,12*scale,Mathf.Min(w-4,Screen.width*.23f),37*scale):
                    new Rect(x+i*w,12*scale,w-4,37*scale);
                bool active=role==FieldUniform.Role;
                Panel(r,active?ValleyOsd.Blue:ValleyOsd.Shade,active?ValleyOsd.Yellow:Color.white);
                Print(r,digits,16*scale,active?ValleyOsd.Yellow:Color.white,i==0?"BEAR / SOLDIER":i==1?"RABBIT / SOLDIER":"SPAWN AS NAJIN");
                if(!(Locked&&Managed)&&GUI.Button(r,GUIContent.none,GUIStyle.none)){FieldUniform.Chosen=true;PickRole(role);}
            }
            if(RandomInsertion&&selected!=null){DropBar(scale,x,w);return;}
            if(Solo&&selected!=null){
                var p=strategic.WorldToScreenPoint(selected.ground);
                var drop=new Rect(p.x-48*scale,Screen.height-p.y-48*scale,96*scale,24*scale);
                Panel(drop,ValleyOsd.Shade,ValleyOsd.Yellow);
                Print(drop,digits,16*scale,ValleyOsd.Yellow,"NAJIN");
                var vehicle=new Rect(x+2*w,56*scale,w-4,36*scale);
                var setup=new Rect(x+w,vehicle.y,w-4,vehicle.height);
                Panel(vehicle,ValleyOsd.Blue,Color.white);
                Panel(setup,ValleyOsd.Blue,Color.white);
                Print(vehicle,digits,16*scale,Color.white,"VEHICLE SETUP");
                Print(setup,digits,16*scale,Color.white,"PLAYER SETUP");
                if(GUI.Button(setup,GUIContent.none,GUIStyle.none))Menu.SetupFromMap(false);
                if(GUI.Button(vehicle,GUIContent.none,GUIStyle.none)){
                    ChooseHouse();
                    Menu.SetupVehicle(kit.scout!=0);
                }
            }
        }

        void FieldMarkers(float scale){
            int bears=0,rabbits=0;
            if(NoAllies)BeginChart();
            foreach(var unit in player.rivals){
                if(!unit||unit.Fallen||unit.Health<=0)continue;
                if(!MapUnit(unit))continue;
                if(unit.Rabbit)rabbits++;else bears++;
                if(!NoAllies&&unit.armor&&unit.armor.Scout&&unit.armor.places[0].actor!=unit)continue;
                var screen=strategic.WorldToScreenPoint(unit.Position);
                if(screen.z<=0)continue;
                float size=(unit.armor?11:unit.patrolBike?8:6)*scale;
                var r=new Rect(screen.x-size*.5f,Screen.height-screen.y-size*.5f,size,size);
                if(NoAllies){
                    float radius=Mathf.Max(3,size*.5f);
                    var mark=BlipBox(r.center,radius);
                    enemyDots[enemyCount++]=mark;
                    chartObstacles[chartCount++]=BlipBox(r.center,radius+2);
                    if(ReviewHudDraw!=null){
                        mark.center=GUI.matrix.MultiplyPoint3x4(mark.center);
                        ReviewHudDraw.Invoke(unit.transform,"HUNT DEPLOY",true,mark);
                    }
                }
                else Panel(r,Managed?TacticalTint(TeamOf(unit)):unit.Opposition?new Color(1,.24f,.18f):Color.cyan,Color.black);
            }
            if(Managed){
                float width=Mathf.Min(180*scale,Screen.width*.23f);
                var living=new Rect(Screen.width-10*scale-width,12*scale,width,37*scale);
                Panel(living,ValleyOsd.Shade,Color.white);
                Print(living,digits,16*scale,NoAllies?enemyInk:Color.white,NoAllies?"ENEMIES   "+(bears+rabbits):Rules.Individual?"ALIVE   "+(bears+rabbits+(Alive(0)?1:0)):
                    "ALLIES   "+sides[PlayerTeam].alive);
                return;
            }
            var bar=new Rect(12*scale,12*scale,224*scale,32*scale);
            Panel(bar,ValleyOsd.Shade,Color.white);
            Print(bar,digits,14*scale,Color.white,$"LIVE   BEAR {bears}   RABBIT {rabbits}");
        }

        Texture2D ordnanceIcons;
        // Four tape-style 10 px silhouettes. Build once with the HUD, never during a shot.
        static Texture2D BuildOrdnanceIcons(){
            var atlas=new Texture2D(40,10,TextureFormat.RGBA32,false){
                name="Tape ordnance",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var rows=new[]{
                "....##.... ...#####.. .......#.. ....##....",
                "...####... ..###..#.. .....##.#. ...####...",
                "...####... ..###...#. ....#..... ....##....",
                "...####... .#####..#. ...###.... .########.",
                "...####... ###.###..# ..#####... ##..##..##",
                "...####... ###.###..# .##.####.. #...#....#",
                "..######.. .........# ##.######. #...###..#",
                ".########. ###.###... #########. #........#",
                ".#.####.#. ###.###... .#######.. ##......##",
                "....##.... .#####.... ..#####... .########."};
            for(int y=0;y<10;y++)for(int x=0;x<40;x++)
                atlas.SetPixel(x,9-y,rows[y][x+x/10]=='#'?Color.white:Color.clear);
            atlas.Apply(false,true);
            return atlas;
        }

        // Review callbacks sample actual repaint rectangles, never predicted marker state.
        internal Action<Transform,string,bool,Rect> ReviewHudDraw;
        void OrdnanceMarkers(float screenScale){
            if(Event.current.type!=EventType.Repaint)return;
            var view=player.view;var viewport=view.pixelRect;
            dangerCount=0;
            foreach(var shot in Projectile_RocketFlagCase.Live)
                if(shot&&shot.isActiveAndEnabled)Mark(shot.transform,shot.Hostile,"RKT");
            foreach(var pair in ValleyHouseArmor.airRockets)
                if(pair.Key&&pair.Key.gameObject.activeInHierarchy)Mark(pair.Key,pair.Value,"RKT");
            foreach(var item in ValleyThrown.Live)
                if(item&&item.isActiveAndEnabled)Mark(item.transform,item.Hostile,item.Symbol);
            // Project once, then keep all endpoints clear, including those
            // of markers that happen to be later in the registry.
            for(int i=0;i<dangerCount;i++){
                var item=dangerPins[i];
                DrawDanger(item.source,item.hostile,item.symbol,item.pin);
                dangerPins[i].source=null;
            }
            void Mark(Transform source,bool hostile,string symbol){
                float radius=symbol=="RKT"?30:symbol=="TMR"?17:14;
                if((source.position-view.transform.position).sqrMagnitude>radius*radius)return;
                var pt=view.WorldToScreenPoint(source.position);
                if(pt.z<view.nearClipPlane||!viewport.Contains(new Vector2(pt.x,pt.y)))return;
                var pin=new Vector2(pt.x,Screen.height-pt.y);
                if(dangerCount<dangerPins.Length)dangerPins[dangerCount++]=(source,hostile,symbol,pin);
                else DrawDanger(source,hostile,symbol,pin);
            }
            void DrawDanger(Transform source,bool hostile,string symbol,Vector2 pin){
                var tint=hostile?new Color(1,.32f,.16f):Color.cyan;
                float d=Vector3.Distance(source.position,view.transform.position);
                float scale=screenScale*Mathf.Lerp(1.12f,.64f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,symbol=="RKT"?30:symbol=="TMR"?17:14,d)));
                float w=86*scale,h=24*scale;
                var rect=new Rect(Mathf.Clamp(pin.x-w*.5f,viewport.xMin,viewport.xMax-w),
                    Mathf.Clamp(pin.y-h-8*scale,Screen.height-viewport.yMax,Screen.height-viewport.yMin-h),w,h);
                rect=PlaceDanger(rect,viewport,pin,scale);
                ReviewHudLeader=null;
                if(Mathf.Abs(rect.center.x-pin.x)>1||Mathf.Abs(rect.yMax+8*scale-pin.y)>1)
                    DangerLeader(rect,pin,tint,scale);
                Panel(rect,new Color(.025f,.025f,.05f,.88f),tint);
                int index=symbol=="RKT"?0:symbol=="GND"?1:symbol=="BMB"?2:3;
                var old=GUI.color;GUI.color=tint;
                GUI.DrawTextureWithTexCoords(new Rect(rect.x+4*scale,rect.y+4*scale,16*scale,16*scale),
                    ordnanceIcons,new Rect(index*.25f,0,.25f,1));
                GUI.color=old;
                rect.xMin+=20*scale;
                string label=index switch{
                    0=>hostile?"! RKT":"+ RKT",1=>hostile?"! GND":"+ GND",
                    2=>hostile?"! BMB":"+ BMB",_=>hostile?"! TMR":"+ TMR"};
                Print(rect,digits,16*scale,tint,label);
                rect.xMin-=20*scale;
                ReserveLabel(rect);
                ReviewHudDraw?.Invoke(source,symbol,hostile,rect);
            }
        }

        // Project close allies once per repaint so a distant label cannot mask their face.
        readonly Rect[] protectedFaces=new Rect[12];
        readonly float[] faceDepth=new float[12];
        readonly (ValleyCharacterDemo unit,Vector3 point,float priority)[] friendlyPins=
            new (ValleyCharacterDemo,Vector3,float)[ValleyPlayer.PatrolCapacity];
        bool TagFree(Rect r,float gap,bool important=false){
            if(!important&&actionCount>0&&CoversAction(r)){
                if(auditTags)actionDeferrals++;
                return false;
            }
            // Face reservations end at the projected crown. Keep the narrow
            // head gap there, but do not let two separately rounded cyan borders
            // share an edge (especially at UI scales below one).
            var text=r;
            float pixels=Mathf.Max(1.25f,gap);
            text.xMin-=pixels;text.xMax+=pixels;
            text.yMin-=pixels;text.yMax+=pixels;
            r.xMin-=gap;r.xMax+=gap;
            r.yMin-=gap*.75f;r.yMax+=gap*.75f;
            for(int i=0;i<anchoredCount;i++)
                if((i<auditStart?r:text).Overlaps(anchoredLabels[i]))return false;
            for(int i=0;i<dangerCount;i++)if(r.Contains(dangerPins[i].pin))return false;
            return true;
        }
        bool FreeTagRow(ref Rect tag,Rect viewport,float scale,int rows,bool important=false){
            if(tag.width>viewport.width||tag.height>viewport.height)return false;
            float top=Screen.height-viewport.yMax,bottom=Screen.height-viewport.yMin-tag.height;
            float origin=Mathf.Clamp(tag.y,top,bottom);
            tag.x=Mathf.Clamp(tag.x,viewport.xMin,viewport.xMax-tag.width);
            tag.y=origin;
            if(TagFree(tag,scale,important))return true;
            float stride=tag.height+2*scale;
            for(int i=1;i<=rows;i++){
                tag.y=origin-i*stride;
                if(tag.y>=top&&TagFree(tag,scale,important))return true;
                tag.y=origin+i*stride;
                if(tag.y<=bottom&&TagFree(tag,scale,important))return true;
            }
            // At the screen edge a blocked prompt still has room to one side.
            if(rows>=3){
                float x=tag.x;
                for(int dir=-1;dir<=1;dir+=2){
                    tag.x=Mathf.Clamp(x+dir*(tag.width+scale*2),viewport.xMin,viewport.xMax-tag.width);
                    for(int row=-1;row<=1;row++){
                        tag.y=Mathf.Clamp(origin+row*stride,top,bottom);
                        if(TagFree(tag,scale,important))return true;
                    }
                }
            }
            return false;
        }
        static readonly bool showAnchor=Array.IndexOf(Environment.GetCommandLineArgs(),"--hud-anchor-debug")>=0;
        int compactPins;
        int textMarkers,pinMarkers,roofMarkers;
        float maxHeadGap;
        void MarkerCheck(Vector3 point,Rect box,bool pin,bool car){
            if(auditTags){
                if(pin)pinMarkers++;else textMarkers++;
                if(car)roofMarkers++;
                else maxHeadGap=Mathf.Max(maxHeadGap,Screen.height-point.y-box.yMax);
            }
            if(showAnchor){
                var previous=GUI.color;
                GUI.color=car?Color.yellow:Color.magenta;
                GUI.DrawTexture(new Rect(point.x-2,Screen.height-point.y-2,4,4),Texture2D.whiteTexture);
                GUI.color=previous;
            }
        }
        void AlliedMarkers(float scale){
            if(Event.current.type!=EventType.Repaint)return;
            compactPins=0;
            if(NoAllies){OrdnanceMarkers(scale);return;}
            var view=player.view;var viewport=view.pixelRect;
            int faces=0;
            var eye=view.transform.position;
            float pixelFocal=Mathf.Abs(viewport.height*.5f*view.projectionMatrix.m11);
            // Nearby heads and ride prompts get first choice in a crowded line.
            int count=0;
            foreach(var unit in player.rivals){
                if(!unit||unit.Fallen||unit.Health<=0||!player.Allied(unit))continue;
                var car=unit.armor;
                if(car&&(player.Car==car||car.Scout&&!car.places[0].Taken))continue;
                if(car&&car.Scout&&car.places[0].actor!=unit)continue;
                var world=car?car.RoofMarker:unit.OverheadAnchor;
                var at=view.WorldToScreenPoint(world);
                if(at.z<view.nearClipPlane||at.z>230||!viewport.Contains(new Vector2(at.x,at.y)))continue;
                float d2=(world-eye).sqrMagnitude;
                if(!car&&d2<=81&&faces<protectedFaces.Length){
                    float px=pixelFocal/at.z;
                    protectedFaces[faces]=new Rect(at.x-.20f*px,Screen.height-at.y,.40f*px,.40f*px);
                    faceDepth[faces++]=at.z;
                    ReserveLabel(protectedFaces[faces-1]);
                }
                float priority=car&&car.WaitingForPlayer&&d2<225?-1:d2;
                int j=count++;
                while(j>0&&friendlyPins[j-1].priority>priority){
                    friendlyPins[j]=friendlyPins[j-1];j--;
                }
                friendlyPins[j]=(unit,at,priority);
            }
            auditStart=anchoredCount;
            OrdnanceMarkers(scale);
            // Zoom raises the distance at which a body still merits a name.
            // Across a valley, use small markers after posts and warnings.
            float range=Mathf.Clamp(pixelFocal/(14*scale),36,115);
            // A compact cue preserves a teammate behind the target without a
            // row of nameplates next to the crosshair. Never demote pickup prompts.
            var aim=ReticleClearance;
            float halo=35*scale;
            Rect quiet=new Rect(aim.xMin-halo,aim.yMin-halo,aim.width+2*halo,aim.height+2*halo);
            for(int k=0;k<count;k++){
                var (unit,at,priority)=friendlyPins[k];friendlyPins[k]=default;
                var car=unit.armor;
                bool pickup=priority<0;
                float w=(pickup?158:car||unit.patrolBike?86:54)*scale;
                var r=new Rect(at.x-w/2,Screen.height-at.y-22*scale,w,21*scale);
                if(priority>range*range||(priority>144&&quiet.Overlaps(r))||!pickup&&QuietAlly(unit.Position,priority)){
                    // Only overwrite slots already consumed. Preserve nearest-first order.
                    friendlyPins[compactPins++]=(unit,at,priority);
                    continue;
                }
                bool obscuresFace=false;
                for(int i=0;i<faces;i++){
                    if(at.z<=faceDepth[i]+.42f||!r.Overlaps(protectedFaces[i]))continue;
                    if(!pickup){obscuresFace=true;break;}
                    r.y=protectedFaces[i].yMin-r.height-2*scale;
                }
                if(obscuresFace)continue;
                r.x=Mathf.Clamp(r.x,viewport.xMin,viewport.xMax-w);
                r.y=Mathf.Clamp(r.y,Screen.height-viewport.yMax,Screen.height-viewport.yMin-r.height);
                if(!TagFree(r,scale)){
                    // Shift by at most a single label height. If a pair is still
                    // coincident, keep a small cyan pin over the more distant head.
                    float top=Screen.height-viewport.yMax;
                    float foot=r.yMax;
                    r.y=Mathf.Max(top,Screen.height-at.y-2*r.height+.1f);
                    if(pickup&&!TagFree(r,scale)){
                        // Try adjacent rows first. Never paint the last failed
                        // candidate over a different vehicle, prompt or score.
                        r.y=foot-r.height;
                        if(!FreeTagRow(ref r,viewport,scale,4,true))continue;
                    }
                    if(!pickup&&!TagFree(r,scale)){
                        float size=Mathf.Max(6,10*scale);
                        r=new Rect(Mathf.Clamp(at.x-size*.5f,viewport.xMin,viewport.xMax-size),
                            Mathf.Max(top,foot-size),size,size);
                        if(!TagFree(r,scale)){
                            r.y=Mathf.Max(top,Screen.height-at.y-2*size+.1f);
                            if(!TagFree(r,scale))continue;
                        }
                        Panel(r,new Color(.015f,.16f,.23f,.87f),Color.cyan);
                        ReserveLabel(r);
                        MarkerCheck(at,r,true,car);
                        ReviewHudDraw?.Invoke(unit.transform,"ALLY PIN",false,r);
                        continue;
                    }
                }
                Panel(r,new Color(.015f,.16f,.23f,.87f),Color.cyan);
                string label=pickup?(car.AtPassengerDoor?"E  /  BOARD":"ALLY  /  WAITING"):
                    car?"ALLY  CAR":unit.patrolBike?"ALLY BIKE":"ALLY";
                Print(r,digits,13*scale,Color.cyan,label);
                ReserveLabel(r);
                MarkerCheck(at,r,false,car);
                ReviewHudDraw?.Invoke(unit.transform,label,false,r);
            }
        }

        void DistantMarkers(float scale,Rect viewport){
            float top=Screen.height-viewport.yMax;
            var exclusion=ReticleClearance;
            float margin=12*scale;
            exclusion.xMin-=margin;exclusion.xMax+=margin;
            exclusion.yMin-=margin;exclusion.yMax+=margin;
            for(int k=0;k<compactPins;k++){
                var entry=friendlyPins[k];
                friendlyPins[k]=default;
                var at=entry.point;
                bool car=entry.unit.armor;
                float h=Mathf.Max(6,8*scale);
                float width=car?1.65f*h:entry.unit.patrolBike?1.28f*h:h;
                var r=new Rect(Mathf.Clamp(at.x-width*.5f,viewport.xMin,viewport.xMax-width),
                    Mathf.Max(top,Screen.height-at.y-h-scale),width,h);
                if(exclusion.Overlaps(r)||!TagFree(r,scale*2))continue;
                Panel(r,new Color(.015f,.16f,.23f,.87f),Color.cyan);
                ReserveLabel(r);
                MarkerCheck(at,r,true,car);
                ReviewHudDraw?.Invoke(entry.unit.transform,"ALLY PIN",false,r);
            }
        }

        long deployedWings;
        readonly Vector3[] forwardPads=new Vector3[8],forwardAxes=new Vector3[8];
        // Opening armour pairs still consume stock at their own HQ.
        internal bool ForwardArmor(int slot,out Vector3 point,out Vector3 heading){
            point=heading=default;
            if(slot<2||slot>=8||(deployedWings&(1L<<slot))!=0)return false;
            deployedWings|=1L<<slot;
            int first=slot&~1;
            if((deployedWings&(1L<<(slot^1)))==0){
                forwardAxes[first]=forwardAxes[first+1]=default;
                var flag=Array.Find(sites,x=>x.available&&x.label==(first==2?"B":first==4?"D":"C"));
                if(flag==null)return false;
                var axis=Vector3.ProjectOnPlane(MarkerFor(Home)-MarkerFor(EnemyHome),Vector3.up).normalized;
                for(int i=0;i<96;i++){
                    var dir=Quaternion.Euler(0,(i%16)*11.25f,0)*axis;
                    var center=flag.marker+Quaternion.Euler(0,i*137,0)*Vector3.forward*(i/16*6);
                    var offset=dir*(first==4?10.8f:first==2?15:20);
                    if(!FindGround(center+offset,true,out var a)||!FindGround(center-offset,true,out var b)||
                       Restricted(a,false)||Restricted(b,true)||Mathf.Abs(a.y-b.y)>3||
                       selected!=null&&Mathf.Min(Vector3.Distance(a,selected.ground),Vector3.Distance(b,selected.ground))<24||
                       !ValleyHouseArmor.Room(a,-dir)||!ValleyHouseArmor.Room(b,dir)||
                       Physics.Linecast(a+Vector3.up*1.3f,b+Vector3.up*1.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    forwardPads[first]=a;forwardPads[first+1]=b;
                    forwardAxes[first]=-dir;forwardAxes[first+1]=dir;
                    break;
                }
            }
            point=forwardPads[slot];heading=forwardAxes[slot];
            return heading!=Vector3.zero&&ValleyHouseArmor.Room(point,heading);
        }
        internal int Pressure(bool away){
            int count=0;
            foreach(var site in sites)if(site.available&&site.label.Length==1&&Score(site.label).owner!=(away?-1:1))count++;
            return count;
        }
        // Join a surviving squad from behind its line rather than crossing the entire valley again.
        internal bool Reinforce(int slot,out Vector3 point,out string label){
            point=default;label=null;
            if(slot<10||slot>=18&&slot<24||Time.time<nextRelief[slot%2])return false;
            bool away=slot%2!=0;
            // Start at the casualty's own section rather than always testing
            // slot zero first. Keep all of the visibility and enemy checks.
            var squad=player.rivals;
            for(int j=0;j<squad.Length;j++){
                var ally=squad[(slot+j)%squad.Length];
                if(!ally||ally.Fallen||ally.Health<=0||ally.Opposition!=away||!ally.raidGoal.HasValue)continue;
                var goal=ally.raidGoal.Value;
                if(Vector3.Distance(ally.Position,goal)>38)continue;
                var rear=Vector3.ProjectOnPlane(MarkerFor(away?EnemyHome:Home)-goal,Vector3.up).normalized;
                for(int i=0;i<10;i++){
                    var offset=Quaternion.Euler(0,(i%2==0?1:-1)*i*6,0)*rear;
                    if(!FindGround(ally.Position+offset*(16+i),true,out var p)||Restricted(p,away)||
                       Vector3.Distance(player.transform.position,p)<38)continue;
                    bool clear=true;
                    foreach(var unit in player.rivals){
                        if(!unit||unit.Health<=0||unit.Fallen)continue;
                        if(Vector3.Distance(unit.Position,p)<(unit.Opposition==away?3:17)){clear=false;break;}
                    }
                    if(!clear)continue;
                    point=p;label=away?EnemyHome:Home;nextRelief[slot%2]=Time.time+(Pressure(away)>=4?3:6);
                    return true;
                }
            }
            // A wiped-out squad cannot rally on a survivor. Send reserves up a
            // screened approach on their own side, outside the capture perimeter.
            if(Pressure(away)>=4){
                var hq=away?EnemyHome:Home;
                for(int k=0;k<sites.Length;k++){
                    var site=sites[(k+slot/2)%sites.Length];
                    if(!site.available||site.label.Length!=1||Score(site.label).owner==(away?-1:1))continue;
                    var back=Vector3.ProjectOnPlane(MarkerFor(hq)-site.marker,Vector3.up).normalized;
                    for(int j=0;j<10;j++){
                        var side=Quaternion.Euler(0,(j%2==0?1:-1)*(12+j*6),0)*back;
                        if(!FindGround(site.marker+side*(32+j),true,out var p)||Restricted(p,away))continue;
                        if(!Active&&(Vector3.Distance(player.transform.position,p)<45||
                           !Physics.Linecast(player.view.transform.position,p+Vector3.up,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)))continue;
                        bool safe=true;
                        foreach(var n in player.rivals)if(n&&!n.Fallen&&n.Health>0&&Vector3.Distance(p,n.Position)<(n.Opposition==away?4:23)){safe=false;break;}
                        if(!safe)continue;
                        point=p;label=hq;nextRelief[slot%2]=Time.time+4;
                        return true;
                    }
                }
            }
            return false;
        }
        readonly float[] nextRelief=new float[2];
        readonly Vector3[] approachPads=new Vector3[ValleyPlayer.PatrolCapacity];
        long approachReady;
        // Ground reinforcements do not parachute in. Test the walking corridor
        // all the way into the actual control radius. The old spawn search
        // could silently shift one of two sections by up to 24 m, even across
        // a channel. Keep paired travel distances comparable at each flag.
        struct LaneChecks
        {
            internal int attempts,edge,ground,grade,bank,wet,player,body,step,sweep,clear;
            public override string ToString()=>$"n{attempts}/ok{clear}/bounds{edge}/ground{ground}/slope{grade}/type{bank}/wet{wet}/player{player}/body{body}/step{step}/sweep{sweep}";
        }

        bool OpeningLane(Vector3 goal,Vector3 heading,float radius,bool away,out Vector3 start,out float distance,ref LaneChecks check){
            start=default;distance=0;
            int mask=player.interactionMask;
            var map=player.world.Map;
            float run=radius-ControlRadius*.79f;
            int legs=Mathf.Max(1,Mathf.CeilToInt(run/1.65f));
            var last=goal;
            var pad=default(Vector3);
            check.attempts++;
            for(int step=0;step<=legs;step++){
                var p=goal+heading*(radius-run*step/legs);
                if(!layout.Contains(p)||Restricted(p,away)){check.edge++;return false;}
                if(!Physics.Raycast(p+Vector3.up*5.5f,Vector3.down,out var hit,11,mask,QueryTriggerInteraction.Ignore)){
                    check.ground++;return false;
                }
                if(hit.normal.y<.79f){check.grade++;return false;}
                if(!hit.collider.TryGetComponent<ValleySurface>(out var surface)||
                    surface.bank is not ("terrain" or "outdoorStone" or "outdoorPath" or "outdoorGravel" or "asphalt")){
                    check.bank++;return false;
                }
                if(map.RiverAbove(hit.point+Vector3.up*.12f)){check.wet++;return false;}
                p=hit.point;
                if(step==0){
                    if(selected!=null&&(p-selected.ground).sqrMagnitude<22*22){check.player++;return false;}
                    if(map.UnsafeBank(p)){check.wet++;return false;}
                    if(Physics.CheckCapsule(p+Vector3.up*.41f,p+Vector3.up*1.48f,.29f,
                            mask,QueryTriggerInteraction.Ignore)){check.body++;return false;}
                    pad=p;
                }else{
                    var delta=p-last;
                    if(Mathf.Abs(delta.y)>.55f*run/legs){check.step++;return false;}
                    if(Physics.CapsuleCast(last+Vector3.up*.38f,last+Vector3.up*1.43f,.26f,
                            delta.normalized,delta.magnitude,mask,QueryTriggerInteraction.Ignore)){check.sweep++;return false;}
                    distance+=delta.magnitude;
                }
                last=p;
            }
            // A clear starting capsule does not make the rest of the path safe.
            start=pad;
            check.clear++;
            return true;
        }
        static bool BalancedEntry(Site flag,Vector3 a,Vector3 b,float homeLength,float awayLength)
            =>(a-b).sqrMagnitude>=20*20&&Mathf.Abs(a.y-b.y)<=3.2f&&
                (flag.label!="A"||Mathf.Abs(homeLength-awayLength)<=.72f);

        // Rare, bounded second sweep. Near a river the first clear heading
        // on one side need not be compatible with the first on the other.
        // Keep every verified radial lane on this ring and compare pairs
        // without running the physics queries again for each combination.
        bool AssignedLanding(Vector3 point){
            for(int i=10;i<approachPads.Length;i++){
                if((approachReady&(1L<<i))!=0&&(point-approachPads[i]).sqrMagnitude<1.8f*1.8f)return true;
            }
            return false;
        }

        bool ReserveApproach(Site site,int first,Vector3 axis,float flank,ref LaneChecks home,ref LaneChecks away){
            const int directions=17;
            var near=new (Vector3 pad,float length,float yaw)[directions];
            var far=new (Vector3 pad,float length,float yaw)[directions];
            for(int ring=0;ring<3;ring++){
                int n=0,m=0;
                float radius=ControlRadius+2+ring*3;
                for(int h=0;h<directions;h++){
                    float yaw=flank*((h+1)/2)*((h&1)==0?-8:8);
                    var heading=Quaternion.Euler(0,yaw,0)*axis;
                    if(OpeningLane(site.marker,heading,radius,false,out var a,out float ha,ref home))near[n++]=(a,ha,yaw);
                    if(OpeningLane(site.marker,-heading,radius,true,out var b,out float hb,ref away))far[m++]=(b,hb,yaw);
                }
                float best=float.PositiveInfinity;
                int left=-1,right=-1;
                for(int i=0;i<n;i++)for(int j=0;j<m;j++){
                    var a=near[i];var b=far[j];
                    if(!BalancedEntry(site,a.pad,b.pad,a.length,b.length)||AssignedLanding(a.pad)||AssignedLanding(b.pad))continue;
                    float score=4*Mathf.Abs(a.length-b.length)+Mathf.Abs(a.pad.y-b.pad.y)+
                        (Mathf.Abs(a.yaw)+Mathf.Abs(b.yaw))*.012f;
                    if(score>=best)continue;
                    best=score;left=i;right=j;
                }
                if(left<0)continue;
                var start=near[left];var end=far[right];
                approachPads[first]=start.pad;approachPads[first+1]=end.pad;
                if(player.rideTest)FieldTrace.Record($"APPROACH site={site.label} pair={first/2} radius={radius:F2} path={start.length:F2}/{end.length:F2} gap={(start.pad-end.pad).magnitude:F2} elevation={Mathf.Abs(start.pad.y-end.pad.y):F2} reserve=True yaw={start.yaw:F0}/{end.yaw:F0}");
                return true;
            }
            return false;
        }
        internal bool AdvanceParty(int slot,out Vector3 point,out string label){
            point=default;label=null;
            if(slot<10||slot>=18&&slot<24||(deployedWings&(1L<<slot))!=0)return false;
            deployedWings|=1L<<slot;
            var flag=Array.Find(sites,s=>s.label==(slot>=32?"D":slot>=28?"E":slot>=24?"A":slot<14?"B":"C")&&s.available);
            if(flag==null)return false;
            int first=slot&~1;
            if((deployedWings&(1L<<(slot^1)))==0){
                approachReady&=~(3L<<first);
                var axis=Vector3.ProjectOnPlane(MarkerFor(Home)-MarkerFor(EnemyHome),Vector3.up).normalized;
                float flank=first%4==0?1:-1;
                bool originalOnly=player.rideTest&&BattleRules.Has("--original-approach");
                LaneChecks home=default,away=default;
                int mismatches=0;
                for(int ring=0;ring<3;ring++){
                    float radius=ControlRadius+2+ring*3;
                    bool homeReady=false,awayReady=false;
                    float homeLength=0,awayLength=0;
                    for(int h=0;h<8;h++){
                        float yaw=flank*(h<5?13+h*14:-(21+(h-5)*22));
                        var dir=Quaternion.Euler(0,yaw,0)*axis;
                        if(!homeReady)homeReady=OpeningLane(flag.marker,dir,radius,false,out approachPads[first],out homeLength,ref home);
                        if(!awayReady)awayReady=OpeningLane(flag.marker,-dir,radius,true,out approachPads[first+1],out awayLength,ref away);
                        if(!homeReady||!awayReady)continue;
                        var a=approachPads[first];var b=approachPads[first+1];
                        if(!BalancedEntry(flag,a,b,homeLength,awayLength)||
                        (!originalOnly&&(AssignedLanding(a)||AssignedLanding(b)))){
                            mismatches++;
                            homeReady=awayReady=false;
                            continue;
                        }
                        approachReady|=3L<<first;
                        if(player.rideTest)FieldTrace.Record($"APPROACH site={flag.label} pair={first/2} radius={radius:F2} path={homeLength:F2}/{awayLength:F2} gap={(a-b).magnitude:F2} elevation={Mathf.Abs(a.y-b.y):F2}");
                        break;
                    }
                    if((approachReady&(1L<<slot))!=0)break;
                }
                bool original=(approachReady&(1L<<slot))!=0;
                LaneChecks extraHome=default,extraAway=default;
                bool reserve=!original&&!originalOnly&&
                    ReserveApproach(flag,first,axis,flank,ref extraHome,ref extraAway);
                if(reserve)approachReady|=3L<<first;
                else if(!original)approachPads[first]=approachPads[first+1]=default;
                if(player.rideTest&&BattleRules.Has("--opening-trace"))
                    FieldTrace.Record($"OPENING-SCAN site={flag.label} pair={first/2} original={original} mismatches={mismatches} reserve={reserve} home={home} away={away} extraHome={extraHome} extraAway={extraAway}");
                if(player.rideTest)FieldTrace.Record($"OPENING site={flag.label} pair={first/2} pass={(approachReady&(1L<<slot))!=0} home={approachPads[first]} away={approachPads[first+1]}");
            }
            if((approachReady&(1L<<slot))==0)return false;
            var pad=approachPads[slot];
            // Never place the second actor over a new arrival.
            if(Physics.CheckCapsule(pad+Vector3.up*.41f,pad+Vector3.up*1.48f,.29f,
                    player.interactionMask,QueryTriggerInteraction.Ignore))return false;
            point=pad;label=flag.label;return true;
        }

        // Reuse the same roster for either side. A scout crew moves as one
        // vehicle, so passengers cannot consume a second route or defender slot.
        int GatherRaiders(bool away){
            int count=0;
            foreach(var n in player.rivals){
                if(!n||n.Fallen||n.Health<=0||n.Opposition!=away)continue;
                roster[count++]=n;
            }
            return count;
        }

        readonly float[] nextFlankProbe=new float[2];
        void Approach(ValleyCharacterDemo unit,Site site,int side,bool counter){
            bool changed=unit.raidGoal!=site.marker||unit.holdSector;
            bool newlyOrdered=changed||!unit.retake;
            if(changed){
                unit.turnUntil=0;
                // Discourage reassignment on every two-second dispatch tick.
                // Captured goals are still dropped immediately by DispatchFront.
                unit.approachUntil=Time.time+(unit.patrolBike||unit.armor?9f:6f);
            }
            unit.raidGoal=site.marker;
            unit.holdSector=false;
            unit.retake=counter;
            if(newlyOrdered&&counter)FieldTrace.Note(unit,"counterOrder",site.marker);
            // The first section closes directly. A second section can approach
            // across a shoulder of the hill. Never move the actual capture goal.
            int team=side>0?0:1;
            if(site.assigned!=1||unit.armor||unit.Swimming||unit.RoomAssault||
                !(counter||Score(site.label).contested)||Time.time<nextFlankProbe[team]||
                Time.time<unit.turnRetry)return;
            var to=Vector3.ProjectOnPlane(site.marker-unit.Position,Vector3.up);
            if(to.sqrMagnitude<28*28||to.sqrMagnitude>92*92)return;
            nextFlankProbe[team]=Time.time+.9f;
            unit.turnRetry=Time.time+16;
            unit.turnSign=unit.turnSign==0?(side>0?1:-1):-unit.turnSign;
            var candidate=site.marker-to.normalized*13+Vector3.Cross(Vector3.up,to.normalized)*(unit.turnSign*17);
            if(!layout.Contains(candidate)||Restricted(candidate,side<0)||
                !Physics.Raycast(candidate+Vector3.up*5,Vector3.down,out var hit,10,player.interactionMask,QueryTriggerInteraction.Ignore)||
                hit.normal.y<(unit.patrolBike?.90f:.80f)||!hit.collider.TryGetComponent<ValleySurface>(out var surface)||
                surface.bank is not ("terrain" or "outdoorStone" or "outdoorPath" or "outdoorGravel" or "asphalt")||
                player.world.Map.RiverAbove(hit.point+Vector3.up*.15f)||
                Physics.CheckCapsule(hit.point+Vector3.up*.45f,hit.point+Vector3.up*1.55f,.38f,player.interactionMask,QueryTriggerInteraction.Ignore))return;
            unit.turnPoint=hit.point;
            unit.turnUntil=Time.time+Mathf.Clamp(to.magnitude/(unit.patrolBike?7:4),5,14);
            FieldTrace.Note(unit,"flankOrder",hit.point);
        }

        void DispatchFront(int count,int side){
            if(count==0)return;
            bool secured=true;
            foreach(var site in sites){
                site.assigned=0;
                if(site.available&&site.label.Length==1&&Score(site.label).owner!=side)secured=false;
            }
            int available=count;
            // Reserve nearby boots only, with first choice to flags losing
            // control. Keep fast units available for interception and relief.
            int limit=secured?count:count/3;
            for(int pass=0;pass<2&&count-available<limit;pass++)foreach(var site in sites){
                if(count-available>=limit)break;
                if(!site.available||site.label.Length!=1)continue;
                var state=Score(site.label);
                if(state.owner!=side)continue;
                bool threatened=state.contested||state.balance*side<.98f;
                if(threatened!=(pass==0))continue;
                int need=threatened?2:1;
                for(int k=0;k<need&&count-available<limit;k++){
                    int pick=-1;float best=threatened?52:28;
                    for(int j=0;j<available;j++){
                        var n=roster[j];
                        if(n.armor||n.patrolBike||n.Swimming||n.RoomAssault)continue;
                        float cost=Vector3.Distance(n.Position,site.marker)-(n.holdSector&&n.raidGoal==site.marker?6:0);
                        if(cost>=best)continue;
                        pick=j;best=cost;
                    }
                    if(pick<0)break;
                    var guard=roster[pick];roster[pick]=roster[--available];
                    if(!guard.holdSector||guard.raidGoal!=site.marker)FieldTrace.Note(guard,"guardOrder",site.marker);
                    guard.holdSector=true;guard.turnUntil=0;guard.raidGoal=site.marker;guard.retake=threatened;
                    site.assigned++;
                }
            }
            // One pass per mobility class, avoiding a quadratic candidate sort.
            for(int pass=0;pass<2;pass++)for(int i=0;i<available;i++){
                var unit=roster[i];
                if((unit.patrolBike!=null)!=(pass==0))continue;
                if(unit.armor&&unit.armor.Scout&&unit.armor.places[0].actor!=unit){
                    unit.raidGoal=null;unit.holdSector=unit.retake=false;unit.turnUntil=0;
                    continue;
                }
                Site best=null;float minimum=float.PositiveInfinity;
                foreach(var site in sites){
                    if(!site.available||site.label.Length!=1)continue;
                    var state=Score(site.label);
                    if(!secured&&state.owner==side)continue;
                    float range=Vector3.Distance(unit.Position,site.marker);
                    float climb=Mathf.Max(0,site.marker.y-unit.Position.y);
                    bool counter=site.counterSide==side&&site.counterUntil>Time.time;
                    bool fast=unit.patrolBike||unit.armor&&!unit.armor.Tracked;
                    float rank=range*(fast?.63f:1)+climb*(unit.patrolBike?2f:1f)+site.assigned*51;
                    if(unit.raidGoal==site.marker){
                        rank-=58;
                        if(!unit.holdSector&&Time.time<unit.approachUntil)rank-=155;
                    }
                    if(state.owner==-side)rank-=56;
                    // Mobile scouts answer the nearest fresh loss before the
                    // reserve divides between this sector and open flanks.
                    if(counter&&site.assigned<3)rank-=unit.patrolBike?360:85;
                    if(state.contested&&site.assigned<3)rank-=46;
                    if(range<ControlRadius&&!secured)rank-=1000;
                    if(rank>=minimum)continue;
                    minimum=rank;best=site;
                }
                if(best==null){
                    unit.raidGoal=null;unit.retake=unit.holdSector=false;unit.turnUntil=0;
                    continue;
                }
                Approach(unit,best,side,best.counterSide==side&&best.counterUntil>Time.time);
                best.assigned++;
            }
        }
    }
}
