using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        internal void AidProbeWound(){
            if(BattleRules.Has("--match-aid")&&Health>42)healthExact=42;
        }
    }
    public sealed partial class ValleyPlayer {
        internal bool ProbeOrderProtection(ValleyHouseArmor car){
            // Reuse this same, empty and otherwise removable car. Changing
            // only the issue type isolates the ordinary-vehicle safeguard.
            if(!BattleRules.Has("--match-controls")||!car)return false;
            int slot=combatIssued.FindIndex(item=>item.vehicle==car&&item.trial);
            if(slot<0)return false;
            var entry=combatIssued[slot];
            entry.trial=false;
            try{return !RemoveDeskArmor(out var busy)&&!busy&&combatIssued.Contains(entry);}
            finally{
                entry.trial=true;
                if(!combatIssued.Contains(entry))combatIssued.Insert(slot,entry);
            }
        }
        internal bool ProbeBlockedRack(Vector3 at,System.Func<bool> check){
            var obstacle=(at,Vector3.zero,float.PositiveInfinity);
            departures.Add(obstacle);
            try{return check();}finally{departures.Remove(obstacle);}
        }
        // Model a full queue of outstanding replacements, not a cluster of
        // overlapping vehicles. No object is created or paid for. Restore both
        // lists in this frame before the real player deployment continues.
        internal bool AuditCapacity(string site,string hq,int team,bool motor){
            int activeCars=combatIssued.Count,activeBikes=issued.Count;
            int local=DepotFree(site,motor),total=DepotFree(hq,motor),other=DepotFree(site,!motor);
            bool restricted=!motor&&ValleyBlock.TrackOnly;
            bool ok=restricted?local==0&&total==0:local>=1&&local<=2&&local<=total&&total<=HqCapacity;
            void Hold(string label){
                if(motor)combatIssued.Add(new CombatIssue{site=label,team=team,countdown=10});
                else issued.Add(new Issue{site=label,team=team,countdown=10});
            }
            void Restore(){
                combatIssued.RemoveRange(activeCars,combatIssued.Count-activeCars);
                issued.RemoveRange(activeBikes,issued.Count-activeBikes);
            }
            try{
                for(int i=1;i<=local;i++){
                    Hold(site);
                    ok&=DepotFree(site,motor)==local-i&&DepotFree(hq,motor)==total-i&&DepotFree(site,!motor)==other;
                }
                ok&=DepotFree(site,motor,true)==0;
                Restore();
                for(int i=0;i<total;i++)Hold(hq);
                ok&=DepotFree(hq,motor)==0&&DepotFree(site,motor)==0&&DepotFree(site,motor,true)==0&&DepotFree(site,!motor)==other;
            }finally{Restore();}
            ok&=DepotFree(site,motor)==local&&DepotFree(hq,motor)==total;
            Debug.Log($"MATCH DEPOT LIMIT site={site} side={team} motor={motor} local={local} total={total} pass={ok}");
            return ok;
        }
    }
    public sealed partial class ValleyStrategicView {
        // This drill stages only a point, a buyer and the starting wallet.
        // The live order handles permission, checkout, hull clearance and entry.
        internal bool ReviewFieldOrderOK{get;private set;}
        bool ReviewFieldRestrictions(BattlePost p,int index,int kind,Vector3 axis){
            var w=player.ReviewWallet(index);var order=Quote(p,index,kind,axis);
            int funds=w.balance,spent=w.spent,owner=p.owner;
            int stock=kind==1?player.AvailableCycles(p.id):player.AvailableCombat(p.id);
            bool allowed=Rules.allowVehicles,contested=Rules.spawnContested;
            float bikes=Rules.bikeShare,motors=Rules.vehicleShare;
            bool Refused(LiveOrder offer)=>!Collect(offer)&&w.spent==spent&&
                (index==0?!player.Car&&!player.Bicycle:!Actor(index).armor&&!Actor(index).patrolBike);
            try{
                w.balance=order.price-1;
                bool shortOne=Refused(order)&&w.balance==order.price-1;
                w.balance=funds;
                p.owner=p.lead=(owner+1)%sides.Length;bool denied=Refused(order);
                p.owner=p.lead=owner;p.progress=.65f;denied&=Refused(order);p.progress=1;
                Rules.spawnContested=true;p.contested=true;denied&=Refused(order);p.contested=false;
                p.connected=false;denied&=Refused(order);p.connected=true;
                p.supply=false;denied&=Refused(order);p.supply=true;
                Rules.allowVehicles=false;bool banned=Refused(order);Rules.allowVehicles=allowed;
                if(kind==1)Rules.bikeShare=0;else Rules.vehicleShare=0;
                banned&=Refused(order);Rules.bikeShare=bikes;Rules.vehicleShare=motors;
                bool road=player.ProbeBlockedRack(Where(index),()=>Refused(order));
                var previous=order;previous.life--;bool stale=Refused(previous);
                previous=order;previous.deadline=-1;stale&=Refused(previous);
                bool clean=w.balance==funds&&w.spent==spent&&stock>0&&
                    stock==(kind==1?player.AvailableCycles(p.id):player.AvailableCombat(p.id));
                Debug.Log($"MATCH FIELD POLICY site={p.id} team={owner} member={index} shortByOne={shortOne} denied={denied} banned={banned} blocked={road} stale={stale} unchanged={clean}");
                return shortOne&&denied&&banned&&road&&stale&&clean;
            }finally{
                p.owner=p.lead=owner;p.contested=false;p.progress=1;p.connected=p.supply=true;
                Rules.allowVehicles=allowed;Rules.spawnContested=contested;
                Rules.bikeShare=bikes;Rules.vehicleShare=motors;w.balance=funds;
            }
        }
        bool ReviewRackCancel(BattlePost p,int kind){
            for(int i=0;i<3&&rackChoice!=kind;i++)LocalRack(p,0,1,false,false,false);
            if(rackChoice!=kind)return false;
            int spent=player.account.spent;
            LocalRack(p,0,0,true,true,false);
            bool began=pendingLocal.post==p;
            var sample=pendingLocal;
            sample.AdvanceHold(sample.frame+1,.05f,true,false,sample.start,-sample.heading);
            bool pivot=sample.post==null;
            sample=pendingLocal;
            sample.AdvanceHold(sample.frame+1,.05f,true,false,sample.start+Vector3.forward,sample.heading);
            bool walked=sample.post==null;
            sample=pendingLocal;
            sample.AdvanceHold(sample.frame+2,.05f,true,false,sample.start,sample.heading);
            bool interrupted=sample.post==null;
            LocalRack(p,.02f,0,false,true,true);
            bool movement=pendingLocal.post==null;
            LocalRack(p,0,0,true,true,false);LocalRack(p,0,1,false,true,false);
            // A single available bay still cancels the hold and cycles back to itself.
            int expected=kind;
            for(int i=1;i<3;i++){
                int candidate=1+(kind-1+i)%3;
                if(OffersBay(p,candidate)){expected=candidate;break;}
            }
            bool changed=pendingLocal.post==null&&rackChoice==expected&&ValleyBlock.Allows(p.id,rackChoice);
            LocalRack(p,0,-1,false,false,false);
            LocalRack(p,0,0,true,true,false);LocalRack(null,0,0,false,true,false);
            LocalRack(p,0,0,false,true,false);
            bool returned=pendingLocal.post==null&&rackChoice==kind&&spent==player.account.spent;
            Debug.Log($"MATCH FIELD CANCEL began={began} turned={pivot} walked={walked} skipped={interrupted} input={movement} changed={changed} next={expected} reentry={returned}");
            return began&&pivot&&walked&&interrupted&&movement&&changed&&returned;
        }
        bool FrameFieldOrder(ValleyCharacterDemo rider){
            var mount=rider.patrolBike?rider.patrolBike.transform:rider.armor?rider.armor.transform:null;
            if(!mount)return false;
            var point=mount.position+Vector3.up*(rider.patrolBike?.78f:.93f);
            var along=Vector3.ProjectOnPlane(mount.forward,Vector3.up).normalized;
            float distance=rider.patrolBike?3.15f:5.8f;
            // Walk around the vehicle when a post, house or tree intervenes.
            // The seat stays visible even when the buyer is across the district.
            for(int i=0;i<12;i++){
                var eye=point+Quaternion.Euler(0,60+i*30,0)*along*distance+
                    Vector3.up*(i%2==0?1.15f:2.2f);
                if(LensInside(eye)||!ClearReviewSight(eye,point,rider.Figure,mount))continue;
                var rotation=Quaternion.LookRotation(point-eye);
                deskPitch=rotation.eulerAngles.x;deskYaw=rotation.eulerAngles.y;
                strategic.transform.SetPositionAndRotation(eye,rotation);
                return true;
            }
            return false;
        }
        internal IEnumerator ReviewFieldOrder(string item,System.Action<string> save){
            ReviewFieldOrderOK=false;
            int kind=item=="bike"?1:item=="car"?2:item=="scout"?3:0;
            bool npc=BattleRules.Has("--match-field-npc");
            string requested=BattleRules.Param("--match-site");
            if(kind==0||Rules.mode!=BattleKind.Conquest||!MatchLive||Active||player.Bicycle||player.Car){
                Debug.LogError("MATCH FIELD requires Conquest, foot entry, and bike, scout or car");yield break;
            }
            int index=0;
            if(npc){
                for(int i=1;i<=Rules.Players;i++)if(Alive(i)&&members[i].team==PlayerTeam&&GroundBuyer(i)&&Actor(i).ReadyAtRack){index=i;break;}
                if(index==0){Debug.LogError("MATCH FIELD no idle infantry available");yield break;}
            }
            var m=members[index];var actor=Actor(index);
            var p=objectives.Find(site=>(requested==null||requested==site.id)&&!site.locked&&!site.disabled&&site.supply&&OffersBay(site,kind));
            if(p==null){Debug.LogError("MATCH FIELD no permitted post "+requested);yield break;}
            int team=m.team;
            bool held=aiStopped,freeze=skipCapture;
            try{
                aiStopped=true;skipCapture=false;scriptedRack=true;
                p.owner=p.lead=team;p.progress=1;p.contested=false;p.connected=true;SyncPost(p);
                var w=player.ReviewWallet(index);
                int price=ValleyPlayer.EntryPrice(kind),spent=w.spent,life=m.deployments,loss=m.deaths;
                int BeforeStock()=>kind==1?player.AvailableCycles(p.id):player.AvailableCombat(p.id);
                int stock=BeforeStock();
                int cash=npc?price:price*2;
                w.balance=cash;
                bool found=false;
                Vector3 axis=Frontline(p.point),at=p.point;
                for(int i=0;i<25&&!found;i++){
                    var seed=p.point+Quaternion.Euler(0,i*137.508f,0)*layout.North*(i==0?0:p.interiorRadius*(i%2==0?.35f:.67f));
                    if(!Survey(seed,out at)||!EligiblePost(p,at)||!SafePad(at,team,!npc,out _))continue;
                    var quote=Quote(p,index,kind,axis);
                    found=Dock(quote,actor,at,out _,out _);
                }
                if(!found){Debug.LogError("MATCH FIELD no clear buyer position "+p.id);yield break;}
                if(npc)actor.Figure.SetPositionAndRotation(at,Quaternion.LookRotation(axis));
                else player.Warp(at,Quaternion.LookRotation(axis).eulerAngles.y);
                Physics.SyncTransforms();m.lastPosition=Where(index);
                float end=Time.realtimeSinceStartup+5;
                while(MatchLive&&Time.realtimeSinceStartup<end&&
                    (inPost[index]!=objectives.IndexOf(p)||(!npc&&!player.ReadyAtRack)))yield return null;
                // Suppress ordinary dispatches only during the scripted checks.
                aiStopped=!npc;
                if(CurrentRack(index)!=p||!ReviewFieldRestrictions(p,index,kind,axis)){
                    Debug.LogError($"MATCH FIELD staging site={p.id} member={index} current={CurrentRack(index)?.id} in={inPost[index]} foot={Where(index)}");yield break;
                }
                var origin=Where(index);
                var duplicate=Quote(p,index,kind,axis);
                if(npc){
                    m.duty=BattleDuty.Attack;
                    VisitRack(m,actor,at+axis*55);
                    if(pendingRival.kind!=kind){Debug.LogError($"MATCH FIELD dispatch got={pendingRival.kind} expected={kind}");yield break;}
                    FieldOrders();
                }else{
                    if(!ReviewRackCancel(p,kind)){Debug.LogError("MATCH FIELD cancellation");yield break;}
                    LocalRack(p,0,0,true,true,false);
                    bool sample=false;
                    end=Time.realtimeSinceStartup+7;
                    while(pendingLocal.post!=null&&Time.realtimeSinceStartup<end&&MatchLive){
                        yield return null;
                        LocalRack(CurrentRack(0),Time.deltaTime,0,false,true,false);
                        if(!sample&&save!=null&&pendingLocal.hold>.32f){
                            sample=true;yield return new WaitForEndOfFrame();save("03-FieldPay");
                        }
                    }
                }
                int after=w.balance;
                bool once=!Collect(duplicate)&&after==w.balance&&spent+price==w.spent&&after==cash-price&&stock-1==BeforeStock();
                float entryGap=Vector3.Distance(origin,Where(index));
                bool same=entryGap<.08f&&m.deployments==life&&m.deaths==loss&&Alive(index);
                bool Ready(){
                    if(kind==1){
                        var bike=npc?actor.patrolBike:player.Bicycle;
                        return bike&&bike.Ready&&!bike.Dismounting&&(npc?bike.Pilot==actor:bike.Rider==player);
                    }
                    var car=npc?actor.armor:player.Car;
                    return car&&car.Scout==(kind==3)&&car.DrivesMatchVehicle(actor)&&(!ValleyBlock.TrackOnly||car.RunsOnTracks);
                }
                end=Time.realtimeSinceStartup+8;
                while(!Ready()&&Time.realtimeSinceStartup<end&&MatchLive)yield return null;
                bool mounted=Ready()&&Alive(index)&&m.deployments==life&&m.deaths==loss;
                ReviewFieldOrderOK=once&&same&&mounted;
                Debug.Log($"MATCH FIELD SALE site={p.id} team={team} member={index} item={item} price={price} spent={w.spent-spent} once={once} entryM={entryGap:F3} sameLife={same} mounted={mounted} pass={ReviewFieldOrderOK}");
                if(save!=null&&npc&&mounted){
                    var pose=new Pose(strategic.transform.position,strategic.transform.rotation);
                    float fov=strategic.fieldOfView;
                    try{
                        DeskCamera(2);
                        bool framed=deskLens==2&&FrameFieldOrder(actor);
                        if(framed)strategic.fieldOfView=52;
                        Debug.Log($"MATCH FIELD CAMERA site={p.id} member={index} framed={framed}");
                        yield return new WaitForEndOfFrame();save("03-FieldRide");
                    }finally{
                        DeskCamera(0);strategic.fieldOfView=fov;
                        strategic.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    }
                }else if(save!=null){yield return new WaitForEndOfFrame();save("03-FieldRide");}
            }finally{aiStopped=held;skipCapture=freeze;scriptedRack=false;pendingLocal=pendingRival=default;rackLabel=null;}
        }
        internal bool ReviewDepotOK{get;private set;}
        internal IEnumerator ReviewPassenger(System.Action<string> save){
            ReviewDepotOK=false;
            var car=player.Car;
            if(!car||!car.Scout||!car.DrivesMatchVehicle(null)){Debug.LogError("MATCH CREW missing player scout driver");yield break;}
            var input=player.rideControls;
            float until=Time.realtimeSinceStartup+8;
            try{
                while(car&&player.Car==car&&Mathf.Abs(car.Speed)>.3f&&Time.realtimeSinceStartup<until){
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.down*Mathf.Sign(car.Speed)};
                    yield return null;
                }
            }finally{player.rideControls=input;}
            int target=1;
            if(!car||player.Car!=car)yield break;
            while(target<car.places.Length&&car.places[target].Taken)target++;
            if(target==car.places.Length||!car.Transfer(car.localSeat,target)){Debug.LogError("MATCH CREW no free passenger seat or driving");yield break;}
            var local=members[0];
            float meters=local.carDistance,transport=local.transport;
            int awards=local.deliveries;
            until=Time.realtimeSinceStartup+8;
            float start=roundTime;
            while(car&&player.Car==car&&Time.realtimeSinceStartup<until&&
                  (!car.localSeat.Settled||roundTime-start<1.6f))yield return null;
            if(!car||player.Car!=car||!car.localSeat.Settled)yield break;
            ReviewDepotOK=car.localSeat.index==target&&!car.DrivesMatchVehicle(null)&&
                meters==local.carDistance&&transport==local.transport&&awards==local.deliveries;
            Debug.Log($"MATCH CREW pass={ReviewDepotOK} seat={car.localSeat.index} driver={car.places[0].Taken} distanceCredit={local.carDistance-meters:F3} transportCredit={local.transport-transport:F3} duration={roundTime-start:F1}");
            if(save!=null){yield return new WaitForEndOfFrame();save("03-Passenger");}
        }
        bool ReviewHeadquarters(){
            // Exercise the player's real warning predicate without moving anyone,
            // running down the match timer or changing objective ownership.
            bool protectedMode=!Rules.Individual&&Rules.mode is not (BattleKind.CaptureTheFlag or BattleKind.Tag or
                BattleKind.MultiFaction or BattleKind.Escort or BattleKind.TreasureHunt);
            bool ok=player.LimitAt(layout.World(layout.northWest-Vector2.one))==ValleyPlayer.Limit.Perimeter;
            var sw=MarkerFor("SW HQ");var ne=MarkerFor("NE HQ");
            foreach(string id in new[]{"SW HQ","NE HQ"}){
                var center=id=="SW HQ"?sw:ne;
                var toward=(id=="SW HQ"?ne-sw:sw-ne);toward.y=0;toward.Normalize();
                bool rival=protectedMode&&(SoloMission||id!=Home);
                var limit=rival?ValleyPlayer.Limit.Headquarters:ValleyPlayer.Limit.None;
                bool ring=player.LimitAt(center)==limit&&player.LimitAt(center+toward*(ProtectedRadius-.05f))==limit&&
                    player.LimitAt(center+toward*(ProtectedRadius+.05f))==ValleyPlayer.Limit.None&&
                    Restricted(center,true)==(protectedMode&&id==Home)&&!Restricted(center+toward*(ProtectedRadius+.05f),true);
                // Use the placed centre and the longer semiaxis. A positive
                // gap guarantees the entire capture ellipse is clear of this HQ.
                float clearance=float.PositiveInfinity;string closest="-";
                foreach(var post in objectives){
                    var delta=post.point-center;delta.y=0;
                    float gap=delta.magnitude-post.radius-ProtectedRadius;
                    if(gap<clearance){clearance=gap;closest=post.id;}
                }
                if(ValleyBlock.Active){
                    float space=float.PositiveInfinity;
                    int core=0;
                    foreach(var a in ValleyTower.All){
                        var q=a.inv*(center-a.zero);
                        float dx=Mathf.Max(0,Mathf.Abs(q.x)-a.width*.5f),dz=Mathf.Max(0,Mathf.Abs(q.z)-a.depth*.5f);
                        float gap=Mathf.Sqrt(dx*dx+dz*dz)-ProtectedRadius;
                        // Include public access points projecting beyond the walls.
                        var gate=a.Node(a.gate,a.first)-center;
                        gap=Mathf.Min(gap,new Vector2(gate.x,gate.z).magnitude-ProtectedRadius-.35f);
                        if(gap<space){space=gap;core=a.number;}
                    }
                    Debug.Log($"MATCH HQ BUILDINGS home={id} closest={core} distance={space:F3}");
                    ok&=core!=0&&space>0&&ProtectedRadius>=13;
                }
                ok&=ring&&(!protectedMode||clearance>=0);
                Debug.Log($"MATCH HQ id={id} rival={rival} ring={ring} nearest={closest} gapM={clearance:F2}");
            }
            if(ValleyBlock.Active){
                // Resolve bookmarks from the estate, never from old map pixels.
                // Stop 3488 now faces the west gate, outside both base areas.
                var estate=ValleyQuarter.Site;
                var shot=System.Array.Find(estate.Sheet.shots,s=>s.time==3488);
                if(shot==null)return false;
                var stop=estate.transform.TransformPoint(ValleyQuarter.Point(shot.at));
                var reason=player.LimitAt(stop);
                ok&=reason==ValleyPlayer.Limit.None&&!Restricted(stop,true);
                Debug.Log($"MATCH HQ stop=3488 position={stop:F2} restriction={reason}");
            }
            Debug.Log($"MATCH HQ home={Home} protected={protectedMode} radius={ProtectedRadius:F0} pass={ok}");
            return ok;
        }
        internal bool ReviewGeometry(){
            if(!ReviewHeadquarters())return false;
            var probe=new BattlePost("OVAL",Vector3.zero,6,2);
            probe.Configure(new ValleyStrategicLayout.Point{radiusEast=9,radiusSouth=4,height=1.6f},
                layout.North);
            var east=Vector3.Cross(Vector3.up,layout.North);
            if(!probe.Contains(east*8.95f)||probe.Contains(east*9.1f)||probe.Contains(layout.North*4.01f)||
               probe.Contains(east*7+layout.North*3)||!probe.Contains(layout.North*3.99f)||probe.Contains(Vector3.up*1.61f))return false;
            int centres=0,blocked=0,clear=0;
            foreach(var p in objectives){
                if(p.disabled||p.locked)continue;
                bool accepted=EligiblePost(p,p.point);
                if(accepted)centres++;
                else Debug.LogWarning($"MATCH ZONE centre obstructed site={p.id} at={p.point}");
                int inZone=0,hidden=0;
                for(int k=0;k<16;k++){
                    var direction=Quaternion.Euler(0,k*22.5f,0)*layout.North;
                    if(!ReviewPostSample(p,p.point+direction*p.radius*.7f,out var sample)||!p.Contains(sample))continue;
                    if(EligiblePost(p,sample))inZone++;else hidden++;
                }
                blocked+=hidden;clear+=inZone;
                Debug.Log($"MATCH ZONE site={p.id} centre={accepted} ellipse={p.ellipse} r={p.radius:F1} h={p.height:F1} pass={inZone} hidden={hidden} bay={p.bikeLimit}/{p.vehicleLimit}");
            }
            Debug.Log($"MATCH ZONE oval=True centres={centres} clear={clear} blocked={blocked}");
            return !Rules.Posts||objectives.Count==0||centres>0;
        }
        internal bool ReviewIssued(string type)=>type switch{
            "bike"=>player.Bicycle!=null,
            "car"=>player.Car&&!player.Car.Scout&&(!ValleyBlock.TrackOnly||player.Car.RunsOnTracks),
            "scout"=>player.Car&&player.Car.Scout,
            _=>true
        };
        internal bool CheckBayMap(string needed=null,bool bike=false){
            // A camera-only review never renders the menu. Opt in separately
            // to measuring the same button rectangles from the overhead lens.
            bool projection=BattleRules.Has("--match-no-images")||
                (BattleRules.Has("--review-surface")&&BattleRules.Has("--match-project-bays"));
            if(projection&&stage==Stage.Selecting)PlanBays(strategic,MapScale,Matrix4x4.identity);
            int clipped=0,overlap=0;
            bool visible=needed==null;
            for(int i=0;i<bayObstacleCount;i++){
                Rect r=bayObstacles[i];
                if(r.xMin<0||r.xMax>Screen.width||r.yMin<0||r.yMax>Screen.height)clipped++;
                for(int j=0;j<i;j++)if(r.Overlaps(bayObstacles[j])){
                    overlap++;
                    Debug.LogWarning($"MATCH BAYS overlap rect={r} obstructed={bayObstacles[j]}");
                }
            }
            foreach(var spot in sites)if(spot.label==needed){
                Rect hit=bike?spot.cycleRect:spot.combatRect;
                visible=hit.width>0&&hit.height>0;
            }
            if(ValleyBlock.TrackOnly)foreach(var spot in sites){
                bool adjacent=spot.cycleRect.width==0;
                if(IsHq(spot.label)){
                    foreach(var button in new[]{spot.combatButton,spot.airButton})
                        if(button.width>0)adjacent&=Mathf.Abs(spot.planPin.center.y-button.center.y)<1;
                }
                if(!adjacent){
                    Debug.LogError($"SUMMIT BAY {spot.label} pin={spot.planPin} tracks={spot.combatButton} flight={spot.airButton} bike={spot.cycleRect}");
                    visible=false;
                }
            }
            Debug.Log($"MATCH BAYS entries={bayObstacleCount} overlap={overlap} clipped={clipped} need={needed} visible={visible} geometryOnly={projection} screen={Screen.width}x{Screen.height}");
            if(bayObstacleCount==0)Debug.LogError(projection?"MATCH BAYS map projection empty":"MATCH BAYS no repaint. Restore rendering or use --match-no-images to audit projection only.");
            return bayObstacleCount>0&&visible&&overlap==0&&clipped==0;
        }
        internal IEnumerator ReviewDepot(string type,System.Action<string> save=null){
            ReviewDepotOK=false;
            bool audit=BattleRules.Has("--match-depot-audit");
            if(type is not ("bike" or "car" or "scout" or "observer")||audit&&type=="observer"){
                Debug.LogError("MATCH DEPOT invalid order "+type);yield break;
            }
            bool held=aiStopped,frozen=skipCapture;
            try{
                // This is a scripted test. Keep station control fixed while
                // the player traverses the real death, purchase and descent UI.
                if(audit){aiStopped=true;skipCapture=true;}
                yield return DepotOrder(type,save,audit);
            }finally{aiStopped=held;skipCapture=frozen;}
        }
        // Run a real flood fill for each faction on this map. A stable
        // destination must lose access while its upstream road is contested,
        // then regain it only after control is fully restored.
        bool AuditSupplyRoutes(){
            var old=new (int owner,int lead,float progress,bool contested,bool connected)[objectives.Count];
            for(int i=0;i<objectives.Count;i++){
                var post=objectives[i];
                old[i]=(post.owner,post.lead,post.progress,post.contested,post.connected);
            }
            try{
                for(int team=0;team<sides.Length;team++){
                    foreach(var p in objectives){
                        p.owner=p.lead=team;p.progress=1;p.contested=false;
                    }
                    UpdateNetwork();
                    int root=network.IndexOf(basesByTeam[team]);
                    BattlePost end=null;
                    foreach(var p in objectives)if(p.parking&&!p.neighbours.Contains(root)&&p.connected){
                        end=p;break;
                    }
                    if(end==null){Debug.LogError("MATCH SUPPLY no distant depot for side "+team);return false;}
                    bool Open()=>end.connected&&MatchCanSpawn(end.id,team,false)&&
                        (!Rules.HasBikes||DepotLimit(end.id,false)>0)&&(!Rules.HasVehicles||DepotLimit(end.id,true)>0);
                    bool Closed()=>!end.connected&&!MatchCanSpawn(end.id,team,false)&&
                        DepotLimit(end.id,false)==0&&DepotLimit(end.id,true)==0;
                    bool active=Open();
                    foreach(int i in end.neighbours)if(!network[i].home)network[i].contested=true;
                    UpdateNetwork();bool cut=Closed();
                    foreach(int i in end.neighbours)if(!network[i].home){
                        network[i].contested=false;network[i].progress=.65f;
                    }
                    UpdateNetwork();bool partial=Closed();
                    foreach(int i in end.neighbours)if(!network[i].home)network[i].progress=1;
                    UpdateNetwork();bool restored=Open();
                    Debug.Log($"MATCH SUPPLY side={team} site={end.id} active={active} cut={cut} partial={partial} restored={restored}");
                    if(!active||!cut||!partial||!restored)return false;
                }
                return true;
            }finally{
                for(int i=0;i<objectives.Count;i++){
                    var p=objectives[i];
                    (p.owner,p.lead,p.progress,p.contested,p.connected)=old[i];
                }
            }
        }
        bool AuditDepotPermissions(BattlePost p,int kind){
            int local=PlayerTeam,other=(local+1)%sides.Length;
            int stock(string id,bool motor)=>motor?player.AvailableCombat(id):player.AvailableCycles(id);
            bool both=true,denied=true;
            bool contested=Rules.spawnContested,allow=Rules.allowVehicles;
            float cycles=Rules.bikeShare,motors=Rules.vehicleShare;
            var mode=Rules.mode;
            var side=sides[local];
            float fuel=side.vehicles,supply=side.supplies;
            string site=p.id;
            bool Closed()=>stock(site,true)==0&&stock(site,false)==0&&!VehicleBay(site,null,kind);
            try{
                // Check both sides at the same point. The local player's
                // permission must follow the actual owner, independently of UI.
                for(int index=0;index<2;index++){
                    int team=index==0?local:other;
                    p.owner=p.lead=team;
                    bool mine=local==team;
                    both&=MatchCanSpawn(site,team,false)&&!MatchCanSpawn(site,mine?other:local,false);
                    for(int k=1;k<=3;k++){
                        bool permit=OffersBay(p,k);
                        both&=VehicleBay(site,null,k)==(mine&&permit);
                        int representative=0;
                        for(int j=1;j<=Rules.Players;j++)if(Alive(j)&&members[j].team==team){
                            representative=j;break;
                        }
                        if(representative>0)both&=VehicleBay(site,Actor(representative),k)==permit;
                    }
                    int bikes=stock(site,false),cars=stock(site,true);
                    both&=cars>0&&cars<=2;
                    both&=ValleyBlock.TrackOnly
                        ? bikes==0&&!OffersBay(p,1)&&OffersBay(p,2)&&!OffersBay(p,3)
                        : bikes>0&&bikes<=2;
                    both&=player.AuditCapacity(site,basesByTeam[team].id,team,false);
                    both&=player.AuditCapacity(site,basesByTeam[team].id,team,true);
                    Debug.Log($"MATCH DEPOT ACCESS site={site} owner={team} local={mine} stock={bikes}/{cars} armor={OffersBay(p,2)} scout={OffersBay(p,3)} pass={both}");
                }
                p.owner=p.lead=-1;denied&=Closed();
                p.owner=p.lead=local;
                Rules.spawnContested=true;p.contested=true;
                denied&=CanSpawn(site)&&Closed();p.contested=false;
                p.progress=.5f;denied&=Closed();p.progress=1;
                p.connected=false;denied&=Closed();p.connected=true;
                Rules.allowVehicles=false;denied&=Closed();Rules.allowVehicles=allow;
                Rules.vehicleShare=0;denied&=stock(site,true)==0&&(stock(site,false)>0)==Rules.HasBikes;
                Rules.vehicleShare=motors;Rules.bikeShare=0;
                denied&=stock(site,true)>0&&stock(site,false)==0;Rules.bikeShare=cycles;
                Rules.mode=BattleKind.TotalWar;
                denied&=AuditSupplyRoutes();
                side.vehicles=0;denied&=stock(site,true)==0&&(stock(site,false)>0)==Rules.HasBikes;
                side.vehicles=fuel;side.supplies=0;
                denied&=stock(site,true)>0&&stock(site,false)==0;
                Debug.Log($"MATCH DEPOT POLICY site={site} both={both} restrictions={denied}");
                return both&&denied;
            }finally{
                p.owner=p.lead=local;p.progress=1;p.connected=true;p.contested=false;
                Rules.spawnContested=contested;Rules.allowVehicles=allow;
                Rules.bikeShare=cycles;Rules.vehicleShare=motors;
                Rules.mode=mode;side.supplies=supply;side.vehicles=fuel;
                SyncPost(p);
            }
        }
        IEnumerator DepotOrder(string type,System.Action<string> save,bool audit){
            bool observer=type=="observer",bike=type=="bike";
            if(!observer&&Rules.mode!=BattleKind.Conquest){
                Debug.LogError("MATCH DEPOT requires Conquest");yield break;
            }
            int life=members[0].deployments;
            player.EndPhone(false);
            Debug.Log($"MATCH DEPOT trigger={type} life={life} hp={player.Health} team={PlayerTeam}");
            player.FireDamage(10000);
            float timeout=Time.realtimeSinceStartup+45;
            // Exercise the normal Space shortcut or wait for the
            // entire death replay to finish with no simulated input.
            var original=player.rideControls;
            bool automatic=BattleRules.Has("--match-autodeploy");
            int held=0;
            float peak=0;
            try{
                while((stage!=Stage.Selecting||!observer&&!CanDeploy(members[0]))&&!MatchEnded&&Time.realtimeSinceStartup<timeout){
                    bool press=!automatic&&player.Rewinding&&!Active;
                    player.rideControls=new ValleyPlayer.Controls{jump=press};
                    if(press){held++;peak=Mathf.Max(peak,player.holdRespawn);}
                    yield return null;
                }
            }finally{player.rideControls=original;}
            Debug.Log($"MATCH RESPAWN input={held} peakHold={peak:F3} stage={stage} canSpawn={CanDeploy(members[0])} death={members[0].dead} t={roundTime:F1}");
            bool userPath=held>0&&peak>=.8f&&!player.AutoMapOpened;
            bool autoPath=held==0&&player.AutoMapOpened&&player.MapCountdown==0;
            Debug.Log($"MATCH RETURN automatic={automatic} observed={autoPath} shortcut={userPath}");
            if(!(automatic?autoPath:userPath)||!members[0].dead||stage!=Stage.Selecting||MatchEnded){
                Debug.LogError($"MATCH DEPOT death did not reach selection state={stage} phase={State}");yield break;
            }
            if(observer){
                ReviewDepotOK=Active&&strategic.enabled&&!player.view.enabled;
                if(Rules.mode==BattleKind.LastStanding&&Rules.lives==1)ReviewDepotOK&=!CanDeploy(members[0]);
                Debug.Log($"MATCH OBSERVER joined={ReviewDepotOK} deployable={CanDeploy(members[0])}");yield break;
            }
            int kind=bike?1:type=="scout"?3:2;
            string wanted=BattleRules.Param("--match-site");
            BattlePost chosen=null;
            foreach(var p in objectives){
                if(p.disabled||p.locked||wanted!=null&&wanted!=p.id||
                   !OffersBay(p,kind)||p.contested)continue;
                chosen=p;break;
            }
            if(chosen==null){Debug.LogError("MATCH DEPOT no compatible objective "+wanted);yield break;}
            int Stock(string label)=>bike?player.AvailableCycles(label):player.AvailableCombat(label);
            string id=chosen.id;string h=basesByTeam[PlayerTeam].id;
            int foe=(PlayerTeam+1)%sides.Length;
            chosen.owner=chosen.lead=foe;chosen.progress=1;SyncPost(chosen);
            bool deny=!VehicleBay(id,null,kind);
            chosen.owner=chosen.lead=PlayerTeam;chosen.contested=true;SyncPost(chosen);
            deny&=Stock(id)==0;
            chosen.contested=false;SyncPost(chosen);
            if(!deny||!VehicleBay(id,null,kind)){
                Debug.LogError("MATCH DEPOT ownership or contest bypass "+id);yield break;
            }
            if(audit&&!AuditDepotPermissions(chosen,kind)){
                Debug.LogError("MATCH DEPOT permissions "+id);yield break;
            }
            int local=Stock(id),pool=Stock(h);
            int competitor=Stock(basesByTeam[foe].id);
            Debug.Log($"MATCH DEPOT inject side={PlayerTeam} site={id} deny={deny} local={local} team={pool} rules={Rules.mode}");
            if(local<1||local>2||pool<1){Debug.LogError("MATCH DEPOT stock bounds "+id);yield break;}
            // Grant purchasing credit only here. Issue, spawn clearance and charging go
            // through the same delayed map deployment as a live player.
            bool shop=BattleRules.Has("--match-shop");
            if(shop){
                int cost=bike?ValleyPlayer.BicyclePrice:ValleyPlayer.Price(type=="scout"?scoutProfile:ArmorProfile);
                int shortByOne=cost-1;
                player.account.balance=shortByOne;
                int spent=player.account.spent;
                bool accepted=SelectDeployment(id,type);
                int gap=Mathf.Max(0,cost-InitialFunds);
                bool blockedPurchase=!accepted&&TooExpensive&&DeploymentPrice==cost&&stage==Stage.Selecting&&
                    Stock(id)==local&&Stock(h)==pool&&player.account.balance==shortByOne&&player.account.spent==spent;
                Debug.Log($"MATCH SHOP item={type} base={InitialFunds} price={cost} gap={gap} killsOnly={Mathf.CeilToInt(gap/(float)Mathf.Max(1,Rules.killPoints))} blocked={blockedPurchase}");
                if(!blockedPurchase){Debug.LogError("MATCH SHOP underfunded order "+id);yield break;}
                player.account.balance=cost;
            }else player.account.balance+=2000;
            if(audit||save!=null){
                yield return null;
                if(save!=null){yield return new WaitForEndOfFrame();save("03-ForwardBays");}
                if(!CheckBayMap(id,bike)){Debug.LogError("MATCH DEPOT blocked selection "+id);yield break;}
            }
            int cash=player.account.balance;
            if(audit){
                if(!bike)kit=type=="scout"?scoutProfile:ArmorProfile;
                bool pressed=bike?PickCycle(CycleCenter(id)):PickCombat(CombatCenter(id));
                if(!pressed||selected?.label!=id||cycleSelected!=bike||houseSelected==bike||
                    !bike&&(kit.scout>0)!=(type=="scout")||!TeamReservation(PlayerTeam,!bike)){
                    Debug.LogError("MATCH DEPOT buttons or reservation "+id);yield break;
                }
                if(save!=null){yield return null;yield return new WaitForEndOfFrame();save("03-DepotSelection");}
                if(!Deploy()||!DepartureStillOpen()||player.FreeDeparture(launch,heading,true)){
                    Debug.LogError("MATCH DEPOT runway or double booking "+id);yield break;
                }
                Debug.Log($"MATCH DEPOT LANE site={id} origin={launch:F2} heading={heading:F2} held={LaunchReserved}");
            }else if(!SelectDeployment(id,type)){Debug.LogError("MATCH DEPOT selection or runway "+id);yield break;}
            int price=DeploymentPrice;
            timeout=Time.realtimeSinceStartup+65;
            while(Active&&!MatchEnded&&Time.realtimeSinceStartup<timeout)yield return null;
            ReviewDepotOK=ReviewIssued(type)&&!Active&&!MatchEnded&&members[0].deployments==life+1&&
                player.account.balance==cash-price&&(!shop||cash==price&&player.account.balance==0)&&local-1==Stock(id)&&pool-1==Stock(h);
            if(audit){
                // Change ownership while the original unit is still out.
                // It must consume only its issuing side's allotment.
                chosen.owner=chosen.lead=foe;SyncPost(chosen);
                int expected=Mathf.Min(competitor,bike?chosen.bikeLimit:chosen.vehicleLimit);
                bool transfer=Stock(id)==expected&&Stock(basesByTeam[foe].id)==competitor&&Stock(h)==pool-1&&
                    !VehicleBay(id,null,kind);
                chosen.owner=chosen.lead=PlayerTeam;SyncPost(chosen);
                transfer&=Stock(id)==local-1&&Stock(h)==pool-1;
                ReviewDepotOK&=transfer;
                Debug.Log($"MATCH DEPOT TRANSFER site={id} side={PlayerTeam} opposite={competitor} expected={expected} pass={transfer}");
            }
            Debug.Log($"MATCH DEPOT pass={ReviewDepotOK} site={id} type={type} life={members[0].deployments} local={Stock(id)} team={Stock(h)} bill={cash-player.account.balance}/{price}");
        }
        internal bool PreviewReviewOK{get;private set;}
        internal IEnumerator ReviewPreview(System.Action<string> save){
            PreviewReviewOK=false;
            if(Rules.mode!=BattleKind.Sandbox||!MatchLive||deskLens!=0)yield break;
            var before=State;
            var tilt=strategic.transform.rotation;
            var origin=strategic.transform.position;
            var rect=strategic.rect;
            var avatar=player.GetComponent<ValleyYunmi>();
            bool third=avatar&&avatar.ThirdPerson,cinema=Rules.cinema;
            float near=strategic.nearClipPlane,far=strategic.farClipPlane,fov=strategic.fieldOfView;
            float rate=Time.timeScale,started=MatchTime;
            bool Live()=>MatchLive&&State==before&&!resultLocked&&ResultSummary==null&&
                !filmOpen&&!filmSignal&&filmTime==0&&Rules.cinema==cinema&&Time.timeScale==rate;
            bool Restored()=>Live()&&deskLens==0&&deskPreview==PreviewMode.Off&&
                player.view.enabled&&!strategic.enabled&&(!avatar||avatar.ThirdPerson==third)&&
                (!playerListener||playerListener.enabled&&!strategicListener.enabled)&&
                strategic.rect==rect&&Vector3.Distance(strategic.transform.position,origin)<.01f&&
                Quaternion.Angle(strategic.transform.rotation,tilt)<.15f&&
                Mathf.Approximately(near,strategic.nearClipPlane)&&Mathf.Approximately(far,strategic.farClipPlane)&&
                Mathf.Approximately(fov,strategic.fieldOfView)&&!ownsFog&&filmBlack==0;
            debugMatch=true;
            PreviewDesk(PreviewMode.Film);
            bool began=Live()&&deskPreview==PreviewMode.Film&&deskLens==2&&strategic.enabled&&!player.view.enabled;
            // Step the rehearsal clock only. Production DevInput still moves the lens.
            previewStart-=.54f*Rules.movieSeconds;
            yield return null;
            bool climb=Live()&&deskPreview==PreviewMode.Film&&
                Vector3.Distance(strategic.transform.position,filmStart)>1&&
                Vector3.Distance(strategic.transform.position,filmVista)>1;
            if(save!=null){yield return new WaitForEndOfFrame();save("02-Preview-Lift");}
            PreviewDesk(PreviewMode.Overhead);
            yield return null;
            bool roof=Live()&&deskPreview==PreviewMode.Overhead&&
                Vector3.Distance(strategic.transform.position,filmVista)<.01f&&
                Quaternion.Angle(strategic.transform.rotation,filmDown)<.15f;
            if(save!=null){yield return new WaitForEndOfFrame();save("02-Preview-Overhead");}
            PreviewDesk(PreviewMode.Overhead);
            bool repeat=Restored();
            PreviewDesk(PreviewMode.Film);
            previewStart-=1.2f*Rules.movieSeconds;
            yield return null;
            bool restored=Restored();
            DeskCamera(0);debugMatch=false;
            PreviewReviewOK=began&&climb&&roof&&repeat&&restored;
            Debug.Log($"MATCH PREVIEW pass={PreviewReviewOK} start={began} lift={climb} overhead={roof} toggle={repeat} autoReturn={restored} elapsed={MatchTime-started:F2}");
        }
        bool deskClockOK;
        IEnumerator ReviewDeskClock(){
            deskClockOK=false;
            int limit=Rules.minutes,remaining=remainingTicks,extra=extraTicks;
            var phase=State;float abandonedAt=abandoned,until=newsUntil;
            string status=news;
            try{
                DeskClock(-1);
                bool reset=Rules.minutes==0&&remainingTicks==0&&State==BattlePhase.Playing;
                DeskClock(timeLeft+30);
                int begin=elapsedTicks;
                float deadline=Time.realtimeSinceStartup+3;
                while(MatchLive&&elapsedTicks==begin&&Time.realtimeSinceStartup<deadline)yield return null;
                int consumed=elapsedTicks-begin,left=remainingTicks;
                bool counted=MatchLive&&Rules.minutes>0&&consumed>0&&left==300-consumed;
                DeskClock(timeLeft+30);DeskClock(Mathf.Max(0,timeLeft-30));
                bool pair=remainingTicks==left;
                DeskClock(0,true);begin=elapsedTicks;
                deadline=Time.realtimeSinceStartup+3;
                while(MatchLive&&elapsedTicks==begin&&Time.realtimeSinceStartup<deadline)yield return null;
                int extension=extraTicks;
                bool overtimeOK=State==BattlePhase.Overtime&&remainingTicks==0&&extension>0&&extension==elapsedTicks-begin;
                DeskClock(1);
                bool last=State==BattlePhase.Playing&&remainingTicks==10&&extraTicks==0&&Rules.minutes>0;
                DeskClock(-1);
                bool off=MatchLive&&Rules.minutes==0&&remainingTicks==0&&!resultLocked;
                deskClockOK=reset&&counted&&pair&&overtimeOK&&last&&off;
                Debug.Log($"MATCH DESK CLOCK pass={deskClockOK} elapsed={consumed} left={left} pair={pair} ot={extension} last={last} off={off}");
            }finally{
                if(MatchLive){
                    Rules.minutes=limit;remainingTicks=remaining;extraTicks=extra;abandoned=abandonedAt;
                    State=phase;newsUntil=until;news=status;hudFresh=0;
                }
            }
        }
        internal bool ControlsReviewOK{get;private set;}
        internal IEnumerator ReviewControls(System.Action<string> save){
            ControlsReviewOK=false;
            if(Rules.mode!=BattleKind.Sandbox||!MatchLive||Active||player.Car||player.Bicycle||
                Rules.Players>=ValleyPlayer.PatrolCapacity)yield break;
            int index=1;
            while(index<=Rules.Players&&(members[index].team!=PlayerTeam||!Alive(index)))index++;
            if(index>Rules.Players||Actor(index).armor||Actor(index).patrolBike){
                Debug.LogError("MATCH CONTROLS needs a local infantry NPC. Use --match-npcs 2 --match-funds 350.");yield break;
            }
            bool held=aiStopped,open=debugMatch;
            int side=debugTeam;
            try{
                debugMatch=true;aiStopped=true;debugTeam=PlayerTeam;
                yield return ReviewDeskClock();
                if(!deskClockOK||!MatchLive)yield break;
                var unit=Actor(index);var m=members[index];var wallet=unit.wallet;
                int hp=player.Health,balance=player.account.balance,spent=player.account.spent;
                int cars=motorPool.Count,stock=player.AvailableCombat(Home),events=wrecks.Count;
                int initial=Rules.Players,deaths=m.deaths,sorties=m.deployments,score=m.points;
                var foot=player.transform.position;
                bool Unmoved()=>!player.Car&&!player.Bicycle&&player.Health==hp&&player.account.balance==balance&&
                    player.account.spent==spent&&(player.transform.position-foot).sqrMagnitude<.05f*.05f;
                bool normalSafe=!DevMotor(false)&&motorPool.Count==cars&&player.AvailableCombat(Home)==stock;
                var car=DevMotor(true);
                if(!car){Debug.LogError("MATCH CONTROLS failed to park "+debugStatus);yield break;}
                normalSafe&=player.ProbeOrderProtection(car);
                bool parked=stock>0&&Unmoved()&&!car.Human&&!car.Occupied&&car.Hull>0&&
                    motorPool.Count==cars+1&&motorPool.ContainsKey(car)&&player.AvailableCombat(Home)==stock-1;
                if(save!=null){yield return new WaitForEndOfFrame();save("03-Controls");}
                // Start a real NPC boarding operation on the test body and try
                // removal during that transition. No fabricated kill or wreck.
                car.npc=unit;unit.BoardHouse(car);
                bool guarded=!DevMotor(false)&&car&&car.Occupied&&unit.armor==car&&motorPool.ContainsKey(car)&&
                    player.AvailableCombat(Home)==stock-1;
                bool removed=DevActor(false)==index&&!Actor(index)&&m.removed&&m.dead&&
                    !car.Occupied&&!car.Human&&car.Board==0&&m.deaths==deaths&&m.points==score;
                var retired=DevMotor(false);
                bool clean=ReferenceEquals(retired,car)&&!car.gameObject.activeInHierarchy&&
                    !motorPool.ContainsKey(car)&&motorPool.Count==cars&&player.AvailableCombat(Home)==stock&&
                    !DevMotor(false)&&wrecks.Count==events&&Unmoved();
                Debug.Log($"MATCH DESK ARMOR ordinary={normalSafe} parked={parked} occupied={guarded} removed={clean} stock={stock}/{player.AvailableCombat(Home)} hp={hp}/{player.Health} paid={player.account.spent-spent}");
                bool same=DevActor(true)==index&&Rules.Players==initial;
                debugTeam=PlayerTeam^1;
                int extra=DevActor(true);
                if(extra!=initial+1||Rules.Players!=initial+1){Debug.LogError("MATCH CONTROLS failed to add one seat");yield break;}
                float deadline=Time.realtimeSinceStartup+8;
                while(MatchLive&&(!Alive(index)||!Alive(extra))&&Time.realtimeSinceStartup<deadline)yield return null;
                bool back=same&&Alive(index)&&m.team==PlayerTeam&&m.deployments==sorties+1&&m.deaths==deaths&&
                    ReferenceEquals(wallet,Actor(index).wallet)&&m.points==score;
                bool added=Alive(extra)&&members[extra].team==debugTeam&&members[extra].deployments==1&&
                    Actor(extra).wallet.balance==InitialFunds;
                ControlsReviewOK=normalSafe&&parked&&guarded&&removed&&clean&&back&&added&&!car;
                Debug.Log($"MATCH CONTROLS seats={initial}->{Rules.Players} removed={removed} restored={back} added={added} destroyed={!car} pass={ControlsReviewOK}");
            }finally{debugTeam=side;aiStopped=held;debugMatch=open;debugStatus=null;}
        }
        bool SupportKitsBalanced(){
            for(int side=0;side<sides.Length;side++){
                int seats=0,bags=0,medics=0;
                bool ok=true;
                for(int i=1;i<=Rules.Players;i++){
                    var a=Actor(i);
                    if(members[i].team!=side||!a)continue;
                    int wave=FormationWave(i);
                    if(a.carriesBag)bags++;
                    if(a.carriesAid)medics++;
                    ok&=a.carriesBag==(wave%4==1)&&a.carriesAid==(wave%4==2);
                    seats++;
                }
                Debug.Log($"MATCH KITS side={side} active={seats} supply={bags} medical={medics} pass={ok}");
                if(!ok)return false;
            }
            return true;
        }
        internal bool AidReviewOK{get;private set;}
        internal IEnumerator ReviewAid(System.Action<string> save){
            AidReviewOK=false;
            if(!MatchLive||Rules.mode!=BattleKind.Conquest||Rules.npcs<5)yield break;
            ValleyCharacterDemo medic=null,patient=null;
            for(int i=1;i<=Rules.Players;i++){
                var a=Actor(i);
                if(!a||!a.ReviewObserver||members[i].team!=PlayerTeam)continue;
                if(a.carriesAid&&a.wallet!=null&&Time.time>=a.wallet.nextAid)medic=a;
                if(!a.carriesAid)patient=a;
            }
            if(!medic||!patient){Debug.LogError("MATCH AID no active medic/patient");yield break;}
            var m=Member(medic);
            var account=medic.wallet;
            int balance=account.balance,score=m.points,awards=account.healingAwards;
            var start=new Pose(medic.Figure.position,medic.Figure.rotation);
            var prior=new Pose(patient.Figure.position,patient.Figure.rotation);
            bool stopped=aiStopped;
            using var held=new FrozenLoadout(patient);
            try{
                aiStopped=true;DeskCamera(2);
                var axis=layout.North;
                Vector3 from=default,to=default;
                bool found=false;
                int n=player.stations.Count;
                for(int i=0;i<n+150&&!found;i++){
                    if(i%7==0)yield return null;
                    var seed=i<n?player.stations[i]:zoneCentre+Quaternion.Euler(0,i*137.51f,0)*layout.North*(8+(i-n)*.8f);
                    if(!FindGround(seed,true,out from)||!IsolatedRoad(from))continue;
                    for(int j=0;j<12;j++){
                        axis=Quaternion.Euler(0,j*30,0)*layout.North;
                        if(!OpenPass(from,axis,6,out to,out _)||Mathf.Abs(from.y-to.y)>.45f||!PassCamera(from,to,axis,-1))continue;
                        found=true;break;
                    }
                }
                if(!found){Debug.LogError("MATCH AID no open drill lane");yield break;}
                medic.Figure.SetPositionAndRotation(from,Quaternion.LookRotation(axis));
                patient.Figure.SetPositionAndRotation(to,Quaternion.LookRotation(-axis));
                Physics.SyncTransforms();
                m.lastPosition=medic.Position;Member(patient).lastPosition=patient.Position;
                medic.ClearContact();patient.AidProbeWound();
                var goal=ChooseOrder(m,medic,out float range);
                bool assigned=m.duty==BattleDuty.Resupply&&m.aidTarget==Member(patient).index;
                int hurt=patient.Health;
                if(!assigned){Debug.LogError($"MATCH AID dispatch denied duty={m.duty} patient={m.aidTarget}");yield break;}
                // Only the patient is held still. Its ordinary health tick runs here
                // while the medic walks, places a kit and earns normal support credit.
                medic.Order(goal,m.duty,range);inspectingActor=medic;
                float limit=Time.realtimeSinceStartup+17;
                while(MatchLive&&Time.realtimeSinceStartup<limit&&patient.Health<97){
                    yield return null;
                    patient.RecoverHealth(Time.deltaTime);
                }
                int paid=account.healingAwards-awards;
                float distance=Vector3.Distance(from,medic.Position),gap=Vector3.Distance(medic.Position,patient.Position);
                bool issued=player.Resupply.Seconds(account,true)>0&&ValleyResupply.CooldownSeconds(account,true)>0;
                bool credit=paid>0&&account.balance-balance==paid*Rules.medicalPoints&&m.points-score==paid*Rules.medicalPoints;
                AidReviewOK=issued&&credit&&patient.Health>=97&&distance>2&&gap<3.2f;
                Debug.Log($"MATCH AID pass={AidReviewOK} medic={m.index} to={m.aidTarget} walk={distance:F2} gap={gap:F2} health={hurt}/{patient.Health} placed={issued} awards={paid} credit={account.balance-balance} score={m.points-score}");
                if(save!=null){yield return new WaitForEndOfFrame();save("03-Aid");}
                if(BattleRules.Has("--aid-model")){
                    var pack=player.Resupply.Find(patient.Position,4,true);
                    var caseObject=pack?.model;
                    bool present=caseObject&&caseObject.GetComponentsInChildren<MeshRenderer>().Length==1&&
                        caseObject.GetComponentsInChildren<Collider>().Length==0;
                    if(present){
                        var mark=pack.point+Vector3.up*.229f;
                        var shape=caseObject.GetComponent<MeshRenderer>();
                        float fov=strategic.fieldOfView;
                        float near=strategic.nearClipPlane;
                        int frames=0;
                        try{
                            strategic.fieldOfView=42;
                            strategic.nearClipPlane=.041f;
                            foreach(int yaw in new[]{22,-48,160}){
                                var eye=mark+caseObject.transform.TransformDirection(Quaternion.Euler(0,yaw,0)*Vector3.back)*1.04f+Vector3.up*.47f;
                                var q=Quaternion.LookRotation(mark-eye);
                                deskPitch=q.eulerAngles.x;deskYaw=q.eulerAngles.y;
                                strategic.transform.SetPositionAndRotation(eye,q);
                                yield return null;yield return new WaitForEndOfFrame();
                                var lens=strategic.WorldToViewportPoint(mark);
                                if(ValleyTape.ReviewDrawn(shape)&&lens.z>0&&Mathf.Abs(lens.x-.5f)<.25f&&Mathf.Abs(lens.y-.5f)<.25f)frames++;
                                save?.Invoke("03-Aid-Case-"+yaw);
                            }
                        }finally{
                            strategic.fieldOfView=fov;strategic.nearClipPlane=near;
                        }
                        present=frames==3&&shape.sharedMaterial.shader.isSupported;
                        Debug.Log($"MATCH AID CASE placed={pack.point:F3} frames={frames} box={shape.bounds.size:F3} singleMesh={present}");
                    }
                    if(!present)Debug.LogWarning("MATCH AID CASE missing field case or camera coverage");
                    AidReviewOK&=present;
                }
            }finally{
                inspectingActor=null;aiStopped=stopped;m.aidTarget=-1;m.nextOrder=0;
                medic.Figure.SetPositionAndRotation(start.position,start.rotation);
                patient.Figure.SetPositionAndRotation(prior.position,prior.rotation);
                m.lastPosition=medic.Position;Member(patient).lastPosition=patient.Position;
                Physics.SyncTransforms();DeskCamera(0);
            }
        }
        internal bool ReviewDesk(int mode){
            if(Rules.mode!=BattleKind.Sandbox||!MatchLive)return false;
            debugMatch=mode!=0;
            debugSites=mode==1;debugOrders=mode==2;
            deskLayersOnly=debugSites||debugOrders;
            DeskCamera(mode);
            bool good=deskLens==mode&&strategic.enabled==(mode!=0)&&player.view.enabled==(mode==0);
            if(debugSites){
                var self=DeskSubject(PlayerTeam);
                var home=basesByTeam[PlayerTeam];
                var foe=basesByTeam[PlayerTeam^1];
                bool budget=true;
                var pads=DeskGround(self,home,ref budget);
                bool enemyBudget=true;
                bool closed=DeskGround(self,foe,ref enemyBudget)==null&&enemyBudget;
                bool sampled=SampleSpawn(self,home,out var position);
                bool matched=false;
                if(pads!=null&&sampled)for(int k=0;k<pads.total;k++)
                    if((pads.points[k].point-position).sqrMagnitude<.001f){matched=true;break;}
                bool consistent=pads!=null&&closed&&!budget&&matched;
                Debug.Log($"MATCH DESK PADS pass={consistent} home={home.id} total={pads?.total} exposed={pads?.visible} enemyClosed={closed} actual={matched}");
                good&=consistent;
            }
            Debug.Log($"MATCH DESK pass={good} lens={deskLens} scene={MatchTime:F1}");
            return good;
        }
    }
}
