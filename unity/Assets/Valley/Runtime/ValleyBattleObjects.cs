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
        Vector3[] escortRoute;
        int checkpoint;
        float routeLength,escortDistance,escortIdle;
        bool escortComplete,escortActive;
        float boundaryRadius,nextHazard,nextCache;
        Vector3 zoneCentre;
        readonly List<Material> objectiveMats=new();
        internal bool IsCarrier(ValleyCharacterDemo owner)=>MatchLive&&Member(owner)?.item>=0;
        internal float PaceScale(ValleyCharacterDemo owner)=>!MatchLive?1:
            IsCarrier(owner)?Rules.carrierSpeed:Rules.mode==BattleKind.Tag?TagPace(Member(owner)):1;
        internal bool CanMount(ValleyCharacterDemo owner)=>!Managed||Rules.allowVehicles&&(!IsCarrier(owner)||Rules.carrierRide);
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
            checkpoint=0;escortIdle=escortDistance=routeLength=nextHazard=0;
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
        void DropCargo(BattleMember m,Vector3 at){
            var item=cargo[m.item];item.carrier=-1;m.item=-1;
            if(!layout.Contains(at)||!player.world.Map.Walkable(at)||!FindSpawn(at,out var safe)||
               (at-safe).sqrMagnitude>=20||!layout.Contains(safe)||player.world.Map.UnsafeBank(safe)||
               player.world.Map.RiverAbove(safe+Vector3.up*.22f)){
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
            item.carrier=-1;item.timer=0;item.position=item.home;item.visible=true;
            GroundObjective(item);
        }
        void MoveCargo(){
            bool flags=Rules.mode==BattleKind.CaptureTheFlag;
            if(!flags&&roundTime>=nextCache&&cargo.Count<objectives.Count*3+2){
                nextCache=roundTime+120;
                var post=objectives[UnityEngine.Random.Range(0,objectives.Count)];
                if(FindSpawn(post.point+layout.North*12,out var prize)&&layout.Contains(prize))CreateCargo(prize,-1,5);
            }
            for(int j=0;j<cargo.Count;j++){
                var item=cargo[j];
                if(item.carrier<0){
                    if(item.timer>0&&roundTime>=item.timer){ResetCargo(item);item.model.gameObject.SetActive(true);}
                    if(!item.visible)continue;
                    for(int i=0;i<members.Length;i++){
                        if(!Alive(i))continue;
                        var m=members[i];var pos=Where(i);
                        if((pos-item.position).sqrMagnitude>2.6f||Mathf.Abs(pos.y-item.position.y)>1.25f)continue;
                        if(ClosedToControl(pos+Vector3.up*.65f,item.position+Vector3.up*.45f))continue;
                        if(flags&&item.team==m.team){
                            if(item.timer>0){ResetCargo(item);m.goals++;Reward(m,Rules.defensePoints,"RETURN");break;}
                            continue;
                        }
                        bool aboard=i==0?player.Car||player.Bicycle:Actor(i).armor||Actor(i).patrolBike;
                        if(m.item>=0||!Rules.carrierRide&&aboard)continue;
                        m.item=j;m.carries++;m.nextOrder=0;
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
                item.visible=carrier.team==PlayerTeam||Rules.carrierPing&&roundTime%6<1.3f;
                var basePoint=basesByTeam[carrier.team].point;
                if((basePoint-at).sqrMagnitude>30||Mathf.Abs(basePoint.y-at.y)>1.8f||
                    ClosedToControl(at+Vector3.up*.65f,basePoint+Vector3.up*.76f))continue;
                if(flags&&(cargo[carrier.team].carrier>=0||cargo[carrier.team].timer>0))continue;
                sides[carrier.team].points+=item.value;
                carrier.item=-1;carrier.goals++;carrier.nextOrder=0;
                Reward(carrier,Rules.objectivePoints*item.value,flags?"FLAG RETURNED":"TREASURE");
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
            escortGoal=1;checkpoint=0;
            lane=new CartLane{previous=route[0],start=route[0],rotation=cargo[0].heading};
            SettleWheels(cargo[0],0);lane.rotation=cargo[0].heading;BeginWheelStep();PresentConvoy();
            if(ReviewMatch)for(int i=0;i<route.Count;i++)Debug.Log($"MATCH ROUTE id={i} world={route[i]} pixel={layout.Pixel(route[i])}");
        }
        int escortGoal;
        bool cartContested;
        void MoveConvoy(float dt){
            var item=cargo[0];var pos=item.position;
            lane.previous=pos;lane.rotation=item.heading;BeginWheelStep();
            if(escortComplete||escortGoal>=escortRoute.Length)return;
            int attackers=0,defenders=0;
            for(int i=0;i<members.Length;i++)if(Alive(i)&&(Where(i)-pos).sqrMagnitude<64){
                var at=Where(i);
                if(Mathf.Abs(at.y-pos.y)>1.85f||ClosedToControl(pos+Vector3.up*.72f,at+Vector3.up*.8f))continue;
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
                lane.trail.Clear();
                if(!forward){lane.Clear();escortDistance=lane.secured;return;}
                lane.secured+=Vector3.Distance(escortRoute[checkpoint],escortRoute[escortGoal]);
                escortDistance=lane.secured;lane.Clear();lane.start=pos;
                checkpoint=escortGoal++;
                if(ReviewMatch)Debug.Log($"MATCH CART reached={checkpoint} at={layout.Pixel(pos)} t={roundTime:F1} progress={escortDistance:F1}/{routeLength:F1} detours={lane.turns}");
                if(escortGoal==escortRoute.Length){escortComplete=true;return;}
                if(Rules.minutes>0)timeLeft+=Rules.sectorSeconds;
                if(State==BattlePhase.Overtime&&timeLeft>0)State=BattlePhase.Playing;
                sides[0].points++;Notice("CHECKPOINT  "+checkpoint);
                for(int i=0;i<members.Length;i++)if(Alive(i)&&members[i].team==0&&(Where(i)-pos).sqrMagnitude<64){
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
            escortDistance=lane.secured+amount*Vector3.Distance(escortRoute[checkpoint],escortRoute[escortGoal]);
        }
        void ConvertRunner(BattleMember m){
            if(m.team==0)return;
            m.team=0;m.nextOrder=0;m.dashUntil=m.tagCooldown=0;
            m.searchSite=m.task=-1;m.duty=BattleDuty.Intercept;
            var actor=Actor(m.index);
            if(actor){
                actor.SwitchChaser(IsRabbit(m.index-1));
                actor.Order(actor.Position,BattleDuty.Intercept,.75f);
            }
            else if(m.index==0){
                FieldUniform.Wear(FieldRole.Bear,player);
                Home=basesByTeam[0].id;
            }
            foreach(var a in player.rivals)if(a)a.ClearContact();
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
                        Mathf.SmoothStep(0,1,roundTime/(Rules.minutes*60)));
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
