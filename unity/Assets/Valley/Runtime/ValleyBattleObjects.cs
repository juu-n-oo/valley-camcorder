using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        int tilesX,tilesY,playableArea;
        float[] tileArea;
        Vector2 tilePixels;
        int[] tileHome;
        int[] occupancy;
        bool[] touching;
        Vector3[] escortRoute,escortReached;
        float[] escortMeters;
        bool[] escortCheckpoint;
        int checkpoint,securedCorner,checkpointCount;
        float routeLength,escortDistance,escortIdle;
        bool escortComplete,escortActive;
        float boundaryRadius,nextHazard,nextCache;
        Vector3 zoneCentre;
        readonly List<Material> objectiveMats=new();
        internal bool IsCarrier(ValleyCharacterDemo owner)=>MatchLive&&Member(owner)?.item>=0;
        bool FlagAway(int side)=>cargo[side].carrier>=0||cargo[side].timer>0;
        // Teammates always know the carrier. The opposing map and NPC orders
        // share the same 1.3 s reporting window in each six-second interval.
        const int reportPeriod=60;
        static bool ReportOpen(int tick)=>tick%reportPeriod<13;
        static bool CarrierReport(int carrier,int observer,bool enabled,int tick)=>
            carrier==observer||enabled&&ReportOpen(tick);
        // Search the last public sighting until the next scheduled report.
        // The marker and the firing test still require a live report or sight.
        static void RecordSignal(BattleObject item,bool enabled,int tick){
            if(!enabled||item.carrier<0){item.signalTick=-1;return;}
            if(!ReportOpen(tick))return;
            item.signal=item.position;item.signalTick=tick;
        }
        static bool LastSignal(BattleObject item,bool enabled,int tick,out Vector3 point){
            point=item.signal;
            return enabled&&item.carrier>=0&&item.signalTick>=0&&tick>=item.signalTick&&tick-item.signalTick<reportPeriod;
        }
        internal float PaceScale(ValleyCharacterDemo owner)=>!MatchLive?1:
            IsCarrier(owner)?Rules.carrierSpeed:Rules.mode==BattleKind.Tag?TagPace(Member(owner)):1;
        internal bool CanMount(ValleyCharacterDemo owner)=>!Managed||Rules.allowVehicles&&
            (!owner||!FootCourier(owner.MatchSlot+1))&&(!IsCarrier(owner)||Rules.carrierRide);
        internal bool MayAttack(ValleyCharacterDemo owner)=>!Managed||MatchLive&&Rules.mode!=BattleKind.Tag&&(!IsCarrier(owner)||Rules.carrierFire);
        void CreateObjectives(){
            foreach(var mat in objectiveMats)if(mat)Destroy(mat);
            objectiveMats.Clear();
            zoneCentre=layout.World((layout.northWest+layout.southEast)*.5f);
            if(Rules.mode is BattleKind.Tag or BattleKind.LastStanding){
                // A plan coordinate has no elevation. Use an accessible ground
                // point for late-game movement, damage and the drawn ring alike.
                if(FindSpawn(zoneCentre,out var open))zoneCentre=open;
                else if(FindGround(zoneCentre,false,out var under))zoneCentre=under;
                if(ReviewMatch)Debug.Log($"MATCH RING centre={zoneCentre} enabled={Rules.shrink} mode={Rules.mode}");
            }
            boundaryRadius=(layout.northWest-layout.southEast).magnitude*layout.metresPerPixel*.51f;
            checkpoint=securedCorner=checkpointCount=0;escortIdle=escortDistance=routeLength=nextHazard=0;
            escortComplete=escortActive=false;nextCache=90;
            switch(Rules.mode){
                case BattleKind.CaptureTheFlag:
                    for(int team=0;team<sides.Length;team++)CreateCargo(StandLocation(team),team,1);
                    break;
                case BattleKind.Territory:BuildGrid();break;
                case BattleKind.TreasureHunt:
                    int n=0;
                    foreach(var post in objectives){
                        CreateCargo(post.point,-1,n++%4==3?3:1);
                        if(post.InBuilding)continue;
                        for(int k=0;k<2;k++){
                            var offset=Quaternion.Euler(0,137*(k+3*n),0)*Vector3.forward*(k==0?18:34);
                            if(FindSpawn(post.point+offset,out var drop)&&layout.Contains(drop))CreateCargo(drop,-1,k+1);
                        }
                    }
                    break;
                case BattleKind.Escort:BuildRoute();break;
            }
        }
        Material ObjectivePaint(Color tint){
            foreach(var old in objectiveMats)if(old.color==tint)return old;
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            var mat=shader?new Material(shader):new Material(player.GetComponentInChildren<Renderer>().sharedMaterial);
            mat.color=tint;
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.36f);
            objectiveMats.Add(mat);return mat;
        }
        void CreateCargo(Vector3 point,int team,int value){
            var root=new GameObject("Field objective "+cargo.Count).transform;
            root.position=point;
            var token=new BattleObject{position=point,home=point,team=team,value=value,model=root};
            cargo.Add(token);
            if(commandReview&&firstSpawn)Debug.Log($"CMD DROP time={roundTime:F1} slot={cargo.Count-1} value={value} total={cargo.Count} limit={CacheCapacity}");
            AttachObjective(token);
        }
        Vector3 StandLocation(int team){
            var basePoint=basesByTeam[team].point;
            var lane=Vector3.ProjectOnPlane(zoneCentre-basePoint,Vector3.up).normalized;
            // Neither the camera nor the first vehicle should start inside the objective.
            for(int i=0;i<24;i++){
                var dir=Quaternion.Euler(0,(i%2==0?1:-1)*(16+(i/2)*14),0)*lane;
                if(!Survey(basePoint+dir*4.15f,out var p)||!layout.Contains(p)||
                    Mathf.Abs(p.y-basePoint.y)>.99f||!player.world.Map.Walkable(p)||
                    player.world.Map.UnsafeBank(p)||player.world.Map.RiverAbove(p+Vector3.up*.18f)||
                    ClosedToControl(basePoint+Vector3.up*.91f,p+Vector3.up*1.22f)||
                    Physics.CheckCapsule(p+Vector3.up*.66f,p+Vector3.up*1.05f,.62f,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                return p;
            }
            return basePoint;
        }
        MeshFilter[] tokenModels;
        void AttachObjective(BattleObject token){
            if(tokenModels==null){
                var source=Resources.Load<GameObject>("MatchTokens");
                if(!source){Debug.LogError("MATCH missing MatchTokens");return;}
                tokenModels=source.GetComponentsInChildren<MeshFilter>(true);
            }
            var prefix=token.team>=0?"Flag_":token.value==0?"Cart_":"Box_";
            foreach(var part in tokenModels){
                if(!part.name.StartsWith(prefix,StringComparison.Ordinal))continue;
                var name=part.name.Substring(prefix.Length);
                int wheel=name.Length>2&&name[0]=='W'&&name[1]>='0'&&name[1]<='3'?name[1]-'0':-1;
                if(wheel>=0)name=name.Substring(2);
                var node=new GameObject(name).transform;
                node.gameObject.layer=2;
                node.SetParent(token.model,false);
                node.localPosition=part.transform.localPosition;
                node.localRotation=part.transform.localRotation;
                node.localScale=part.transform.localScale;
                node.gameObject.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                if(name=="Socket")token.socket=node;
                if(name=="Sling"){
                    token.mount=token.model.gameObject.AddComponent<ValleyCargoMount>();
                    token.mount.Prepare(node,token.team>=0);
                }
                var tint=name switch{
                    "Colour"=>TeamTint(token.team),
                    "Linen"=>new Color(.96f,.95f,.86f),
                    "Chrome"=>new Color(.77f,.81f,.86f),
                    "Brass"=>new Color(.94f,.69f,.27f),
                    "Leather"=>new Color(.31f,.14f,.08f),
                    "Sling"=>new Color(.20f,.103f,.055f),
                    "Lid"=>new Color(.63f,.36f,.15f),
                    "Wood"=>token.value>=3?new Color(.96f,.59f,.08f):new Color(.49f,.25f,.09f),
                    "Rubber"=>new Color(.073f,.069f,.075f),
                    _=>new Color(.16f,.19f,.21f)
                };
                var material=ObjectivePaint(tint);
                if(name is "Chrome" or "Brass" or "Iron"){
                    if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",.75f);
                    if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",.62f);
                }
                node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
                if(wheel>=0)MountWheel(wheel,node);
            }
            var forward=Vector3.ProjectOnPlane(zoneCentre-token.home,Vector3.up);
            token.heading=forward.sqrMagnitude>.01f?Quaternion.LookRotation(forward):Quaternion.identity;
            token.model.rotation=token.heading;
        }
        void GroundObjective(BattleObject item){
            item.model.SetPositionAndRotation(item.position,item.heading);
            item.model.localScale=Vector3.one;
            if(item.socket)item.socket.gameObject.SetActive(true);
            if(item.mount)item.mount.Release();
        }
        bool CargoSurface(Vector3 at,out Vector3 safe){
            safe=default;
            if(!layout.Contains(at))return false;
            if(haveLevels&&ValleyTower.TryLocate(at,out int house,out int floor,out string room)){
                // A street ray from above the roof would drop the item on
                // another storey. An unoccupied shaft is not a static pad.
                if(room is "Lift" or "Stairs"||!BuildingOpen(house))return false;
                if(!Physics.Raycast(at+Vector3.up*.39f,Vector3.down,out var hit,1.38f,
                    player.interactionMask,QueryTriggerInteraction.Ignore)||hit.rigidbody||hit.normal.y<.64f)return false;
                safe=hit.point;
                return ValleyTower.TryLocate(safe,out int b,out int f,out string area)&&
                    b==house&&floor==f&&area==room;
            }
            if(!player.world.Map.Walkable(at)||!FindSpawn(at,out safe)||(at-safe).sqrMagnitude>=20||
               !layout.Contains(safe)||player.world.Map.UnsafeBank(safe)||
               player.world.Map.RiverAbove(safe+Vector3.up*.22f))return false;
            return !haveLevels||!ValleyTower.TryLocate(safe,out _,out _,out _);
        }
        void DropCargo(BattleMember m,Vector3 at){
            var item=cargo[m.item];
            timeline?.Transfer(m.item,item.carrier,-1,"drop");
            item.carrier=-1;item.signalTick=-1;m.item=-1;
            if(!CargoSurface(at,out var safe)){
                // An unreachable flag is already back at its pedestal. Leaving
                // a drop timer on it would block its team's next delivery.
                ResetCargo(item);Notice(item.team<0?"CACHE RESTORED":"FLAG RETURNED");return;
            }
            item.position=safe;
            item.timer=roundTime+Rules.flagReturn;item.visible=true;
            GroundObjective(item);
            Notice(item.team<0?"CACHE DROPPED":"FLAG DROPPED");
        }
        void ResetCargo(BattleObject item){
            item.carrier=-1;item.timer=0;item.position=item.home;item.visible=true;item.fromDrop=false;item.signalTick=-1;
            GroundObjective(item);
        }
        // The command board and the spawner must agree on how many slots
        // exist after the 90 s drop and any subsequent 120 s reinforcements.
        int CacheCapacity=>objectives.Count*3+2;
        void MoveCargo(){
            bool flags=Rules.mode==BattleKind.CaptureTheFlag;
            if(!flags&&roundTime>=nextCache&&cargo.Count<CacheCapacity){
                nextCache=roundTime+120;
                var post=objectives[UnityEngine.Random.Range(0,objectives.Count)];
                if(post.InBuilding){
                    if(!cargo.Exists(item=>(item.position-post.point).sqrMagnitude<2.6f&&item.visible))
                        CreateCargo(post.point,-1,5);
                }else if(FindSpawn(post.point+layout.North*12,out var prize)&&layout.Contains(prize))CreateCargo(prize,-1,5);
            }
            for(int j=0;j<cargo.Count;j++){
                var item=cargo[j];
                if(item.carrier<0){
                    if(item.timer>0&&roundTime>=item.timer){ResetCargo(item);item.model.gameObject.SetActive(true);}
                    if(!item.visible)continue;
                    for(int i=0;i<members.Length;i++){
                        if(Independent(i)||!Alive(i))continue;
                        var m=members[i];var pos=Where(i);
                        if((pos-item.position).sqrMagnitude>2.6f||Mathf.Abs(pos.y-item.position.y)>1.25f)continue;
                        if(haveLevels){
                            bool inside=ValleyTower.TryLocate(item.position,out int house,out int level,out _);
                            bool actorIn=ValleyTower.TryLocate(pos,out int building,out int floor,out string room);
                            if(actorIn!=inside||inside&&(building!=house||floor!=level||room=="Lift"))continue;
                        }
                        if(ClosedToControl(pos+Vector3.up*.65f,item.position+Vector3.up*.45f))continue;
                        if(flags&&item.team==m.team){
                            if(item.timer>0){ResetCargo(item);m.goals++;m.reclaimed++;Reward(m,Rules.defensePoints,"RETURN");break;}
                            continue;
                        }
                        bool aboard=i==0?player.Car||player.Bicycle:Actor(i).armor||Actor(i).patrolBike;
                        if(m.item>=0||!Rules.carrierRide&&aboard)continue;
                        m.item=j;m.carries++;m.nextOrder=0;
                        // Credit a dropped objective only upon delivery. An untouched
                        // pedestal, an automatic return or a second drop earns nothing.
                        item.fromDrop=item.timer>0;
                        timeline?.Transfer(j,item.carrier,i,item.fromDrop?"recover":"pickup");
                        item.carrier=i;item.timer=0;item.model.localScale=Vector3.one*.62f;
                        if(item.socket)item.socket.gameObject.SetActive(false);
                        if(item.mount)item.mount.Bind(player,i==0?null:Actor(i));
                        Notice(m.name+(flags?"  /  FLAG":"  /  CACHE"));break;
                    }
                }
                if(item.carrier<0)continue;
                var carrier=members[item.carrier];
                var at=Where(item.carrier);
                if(!Alive(item.carrier)||!layout.Contains(at)){DropCargo(carrier,at);continue;}
                item.position=at;
                if(!item.mount){
                    var holder=item.carrier==0?player.transform:Actor(item.carrier).Figure;
                    item.model.SetPositionAndRotation(at+Vector3.up*.56f-holder.forward*.16f,holder.rotation);
                }
                RecordSignal(item,Rules.carrierPing,elapsedTicks);
                item.visible=CarrierReport(carrier.team,SoloMission?-1:PlayerTeam,Rules.carrierPing,elapsedTicks);
                var basePoint=basesByTeam[carrier.team].point;
                if((basePoint-at).sqrMagnitude>30||Mathf.Abs(basePoint.y-at.y)>1.8f||
                    ClosedToControl(at+Vector3.up*.65f,basePoint+Vector3.up*.76f))continue;
                if(flags&&FlagAway(carrier.team))continue;
                sides[carrier.team].points+=item.value;
                carrier.item=-1;carrier.goals++;carrier.nextOrder=0;
                if(item.fromDrop)carrier.reclaimed++;
                Reward(carrier,Rules.objectivePoints*item.value,flags?"FLAG RETURNED":"TREASURE");
                timeline?.Transfer(j,item.carrier,-1,"deliver");
                ResetCargo(item);
                if(!flags){item.visible=false;item.timer=roundTime+24;item.model.gameObject.SetActive(false);}
            }
        }
        void BuildRoute(){
            var route=new List<Vector3>();
            void Add(Vector3 p){
                if(route.Count>0){
                    float span=Vector3.Distance(p,route[route.Count-1]);
                    if(span<1)return;
                    routeLength+=span;
                }
                route.Add(p);
            }
            Add(StandLocation(0));
            if(layout.escortPath!=null&&layout.escortPath.Length>0){
                foreach(var pixel in layout.escortPath)
                    if(FindSpawn(layout.World(pixel),out var at))Add(at);
            }else foreach(var p in objectives)Add(p.point);
            Add(basesByTeam[1].point);
            Array.Clear(wheels,0,wheels.Length);
            escortRoute=route.ToArray();CreateCargo(route[0],-1,0);
            escortGoal=1;checkpoint=securedCorner=checkpointCount=0;
            escortReached=new Vector3[route.Count];escortReached[0]=route[0];
            escortMeters=new float[route.Count];
            escortCheckpoint=new bool[route.Count];
            // Map paths include short steering bends and a departure marker
            // inside the HQ. Group these into meaningful scoring legs. Keep
            // every turn for navigation and for physically retracing the road.
            float spacing=Mathf.Clamp(routeLength*.15f,30,60),paidAt=0;
            for(int i=1;i<route.Count;i++){
                escortMeters[i]=escortMeters[i-1]+Vector3.Distance(route[i-1],route[i]);
                if(i==route.Count-1||basesByTeam[0].Contains(route[i])||basesByTeam[1].Contains(route[i])||
                   escortMeters[i]-paidAt<spacing||routeLength-escortMeters[i]<spacing*.5f)continue;
                escortCheckpoint[i]=true;paidAt=escortMeters[i];checkpointCount++;
            }
            lane=new CartLane{previous=route[0],start=route[0],rotation=cargo[0].heading};
            SettleWheels(cargo[0],0);lane.rotation=cargo[0].heading;BeginWheelStep();PresentConvoy();
            if(ReviewMatch)for(int i=0;i<route.Count;i++)Debug.Log($"MATCH ROUTE id={i} world={route[i]} pixel={layout.Pixel(route[i])} meters={escortMeters[i]:F1} checkpoint={escortCheckpoint[i]}");
        }
        int escortGoal;
        bool cartContested;
        bool EscortReach(Vector3 cart,Vector3 at)=>(at-cart).sqrMagnitude<64&&
            Mathf.Abs(at.y-cart.y)<=1.85f&&!ClosedToControl(cart+Vector3.up*.72f,at+Vector3.up*.8f);
        void MoveConvoy(float dt){
            var item=cargo[0];var pos=item.position;
            lane.previous=pos;lane.rotation=item.heading;BeginWheelStep();
            if(escortComplete||escortGoal>=escortRoute.Length)return;
            int attackers=0,defenders=0;
            for(int i=0;i<members.Length;i++)if(!Independent(i)&&Alive(i)&&EscortReach(pos,Where(i))){
                if(members[i].team==0)attackers++;else defenders++;
            }
            escortActive=attackers>0;
            if(attackers>0)escortIdle=0;else escortIdle+=dt;
            cartContested=attackers>0&&defenders>0;
            if(cartContested)return;
            bool forward=attackers>0;
            if(!forward&&escortIdle<Rules.sectorBackoff)return;
            if(lane.forward!=forward){lane.Clear();lane.forward=forward;}
            var target=forward?escortRoute[escortGoal]:lane.start;
            if(GroundGap(target,pos)<(forward?1.05f:.12f)&&Mathf.Abs(target.y-pos.y)<.75f&&
                !ClosedToControl(pos+Vector3.up*.62f,target+Vector3.up*.62f)){
                lane.Clear();
                if(!forward){
                    escortDistance=escortMeters[checkpoint];
                    if(checkpoint>securedCorner){
                        // Continue backwards around a bend. A forward push
                        // from here must drive this same segment again.
                        escortGoal=checkpoint--;lane.start=escortReached[checkpoint];
                    }else lane.trail.Clear();
                    return;
                }
                checkpoint=escortGoal++;
                escortDistance=escortMeters[checkpoint];
                escortReached[checkpoint]=lane.start=pos;
                if(ReviewMatch)Debug.Log($"MATCH CART reached={checkpoint} at={layout.Pixel(pos)} t={roundTime:F1} progress={escortDistance:F1}/{routeLength:F1} detours={lane.turns} checkpoint={escortCheckpoint[checkpoint]}");
                if(escortGoal==escortRoute.Length){escortComplete=true;return;}
                if(!escortCheckpoint[checkpoint]){lane.trail.Add(pos);return;}
                securedCorner=checkpoint;lane.trail.Clear();
                if(Rules.minutes>0)timeLeft+=Rules.sectorSeconds;
                if(State==BattlePhase.Overtime&&timeLeft>0){State=BattlePhase.Playing;overtime=0;abandoned=0;}
                sides[0].points++;Notice("CHECKPOINT  "+sides[0].points+" / "+checkpointCount);
                for(int i=0;i<members.Length;i++)if(!Independent(i)&&Alive(i)&&members[i].team==0&&EscortReach(pos,Where(i))){
                    members[i].goals++;Reward(members[i],Rules.objectivePoints,"ESCORT");
                }
                return;
            }
            float travel=dt*(forward?Mathf.Min(4,2.45f+.3f*attackers):1.05f);
            if(!AdvanceCart(pos,target,travel,out var step))return;
            var motion=Vector3.ProjectOnPlane(step-pos,Vector3.up);
            if(motion.sqrMagnitude<.000001f)return;
            item.heading=Quaternion.Slerp(item.heading,Quaternion.LookRotation(forward?motion:-motion),dt*5);
            if(forward){
                if(lane.trail.Count==2048)lane.trail.RemoveRange(0,512);
                lane.trail.Add(pos);
            }
            item.position=step;
            SettleWheels(item,(forward?1:-1)*(step-pos).magnitude);
            lane.peak=Mathf.Max(lane.peak,motion.magnitude);
            var leg=escortRoute[escortGoal]-lane.start;leg.y=0;
            float amount=Mathf.Clamp01(Vector3.Dot(leg,step-lane.start)/Mathf.Max(.001f,leg.sqrMagnitude));
            escortDistance=Mathf.Lerp(escortMeters[checkpoint],escortMeters[escortGoal],amount);
        }
        void ConvertRunner(BattleMember m){
            if(m.team==0)return;
            if(Alive(m.index)){
                // A touch is resolved after this frame's headcount. Keep the
                // last contact and the final report on the same side totals.
                sides[0].alive++;sides[0].remaining++;
                sides[1].alive=Mathf.Max(0,sides[1].alive-1);
                sides[1].remaining=Mathf.Max(0,sides[1].remaining-1);
            }
            m.team=0;m.nextOrder=0;m.dashUntil=m.tagCooldown=0;
            m.searchSite=m.task=m.tagPursuit=-1;m.tagRecallUntil=0;
            m.duty=BattleDuty.Intercept;
            var actor=Actor(m.index);
            if(actor){
                actor.SwitchChaser(IsRabbit(m.index-1));
                actor.Order(actor.Position,BattleDuty.Intercept,.75f);
            }
            else if(m.index==0){
                FieldUniform.Wear(FieldRole.Bear,player);
                Home=basesByTeam[0].id;
            }
            // Orders following the old runner must not pursue a new ally.
            // Other chasers keep their own independently sighted runners.
            for(int i=1;i<=Rules.Players;i++){
                var a=Actor(i);if(!a)continue;
                a.ClearContact();
                var follower=members[i];
                if(follower.tagPursuit!=m.index)continue;
                follower.tagPursuit=-1;follower.tagRecallUntil=follower.nextOrder=0;
                follower.duty=BattleDuty.Search;
                a.Order(a.Position,BattleDuty.Search,.75f);
            }
            hudFresh=nextStrategy=0;
            sides[0].points++;Notice(m.name+"  /  TAGGED");
        }
        void UpdateObjects(float dt){
            var mode=Rules.mode;
            if(mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt)MoveCargo();
            if(mode==BattleKind.Escort)MoveConvoy(dt);
            if(mode==BattleKind.Territory)AdvanceTerritory(dt);
            if(mode is BattleKind.LastStanding or BattleKind.Tag){
                if(Rules.shrink&&Rules.minutes>0)
                    boundaryRadius=Mathf.Lerp((layout.northWest-layout.southEast).magnitude*layout.metresPerPixel*.51f,14,
                        Mathf.SmoothStep(0,1,deskZoneEnd<0?roundTime/(Rules.minutes*60):elapsedTicks/(float)deskZoneEnd));
                bool hazard=roundTime>=nextHazard,loss=false;
                if(hazard)nextHazard=roundTime+1;
                for(int i=0;i<members.Length;i++){
                    if(!Alive(i))continue;
                    var m=members[i];var p=Where(i);
                    if(hazard&&Rules.shrink&&Vector3.ProjectOnPlane(p-zoneCentre,Vector3.up).sqrMagnitude>boundaryRadius*boundaryRadius){
                        if(mode==BattleKind.Tag)ConvertRunner(m);
                        else {
                            if(i==0)player.FireDamage(12);else Actor(i).ZoneLoss();
                            if(!Alive(i))loss=true;
                        }
                    }
                    if(mode!=BattleKind.Tag||m.team!=1)continue;
                    for(int k=0;k<members.Length;k++){
                        if(members[k].team!=0||!Alive(k)||(Where(k)-p).sqrMagnitude>1.60f)continue;
                        var eye=Where(k)+Vector3.up*.83f;
                        if(ClosedToControl(eye,p+Vector3.up*.83f))continue;
                        ConvertRunner(m);members[k].goals++;Reward(members[k],Rules.objectivePoints,"TAG");break;
                    }
                }
                // Reconcile once, after *all* simultaneous boundary losses,
                // before resolving the timer and winner on this same tick.
                if(loss)ReconcileRoster();
            }
        }
    }
}
