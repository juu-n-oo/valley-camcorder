using System;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Offline cost-to-go on the two clearance maps. No live collider
        // queries, A* allocation or path lists during objective comparison.
        sealed class StreetGrid {
            readonly byte[] data;
            readonly int width,height,step,count,cells,start,motorGates;
            readonly int[] stride;
            readonly Vector2[] gates;
            internal int guided,miss,ignored,closeTurn,closeAim,closeInside;
            int Read(int offset)=>BitConverter.ToInt32(data,offset);
            internal StreetGrid(byte[] raw,int streetSites=int.MaxValue){
                data=raw;
                if(data.Length<20||data[0]!='U'||data[1]!='L'||data[2]!='0'||data[3]!='1')return;
                width=Read(4);height=Read(8);step=Read(12);count=Read(16);
                if(width<4||height<4||step<1||step>10||count<2||count>64||
                    20+8*count+4L*width*height*count!=data.Length)return;
                start=20+8*count;cells=width*height;
                motorGates=Mathf.Clamp(streetSites,0,count);
                stride=new[]{1,width+1,width,width-1,-1,-1-width,-width,1-width};
                gates=new Vector2[count];
                for(int i=0;i<count;i++)gates[i]=new Vector2(Read(20+8*i),Read(24+8*i));
            }
            internal bool Ready=>gates!=null;
            internal bool DeskCell(Vector2 centre,int x,int y,bool wide,out Vector2 spot,out bool open){
                spot=default;open=false;
                var cell=Cell(centre+new Vector2(x*step,y*step));
                if(!Ready||cell<0)return false;
                spot=Point(cell);
                for(int i=0;i<count;i++)if(data[Map(i,wide)+cell]!=255){open=true;break;}
                return true;
            }
            int Gate(Vector2 dest,float range,bool wide){
                float best=range*range;int goal=-1;
                int last=wide?motorGates:count;
                for(int i=0;i<last;i++){
                    float gap=(gates[i]-dest).sqrMagnitude;
                    if(gap<best){goal=i;best=gap;}
                }
                return goal;
            }
            int Cell(Vector2 p){
                int x=Mathf.RoundToInt(p.x/step),y=Mathf.RoundToInt(p.y/step);
                return x<1||x>=width-1||y<1||y>=height-1?-1:x+y*width;
            }
            int Map(int goal,bool wide)=>start+2*cells*(goal+(wide?count:0));
            Vector2 Point(int cell)=>new Vector2(cell%width*step,cell/width*step);
            internal float Cost(Vector2 from,Vector2 to,bool wide,float direct){
                if(direct<16)return direct;
                int goal=Gate(to,8,wide),at=Cell(from);
                if(goal<0||at<0)return direct;
                var units=data[Map(goal,wide)+cells+at];
                if(units==255)return direct;
                return Mathf.Max(direct,units*3);
            }
            // Only shortcut inside the clearance envelope. Crossing the corner
            // of a garage opening would otherwise bypass the cost field.
            bool OpenLine(int map,int a,int b){
                int x=a%width,y=a/width,dx=b%width-x,dy=b/width-y;
                int n=Math.Max(Math.Abs(dx),Math.Abs(dy));
                int prev=a;
                for(int i=1;i<=n;i++){
                    int j=x+Mathf.RoundToInt((float)(dx*i)/n)+(y+Mathf.RoundToInt((float)(dy*i)/n))*width;
                    if(data[map+j]==255)return false;
                    if(j%width!=prev%width&&j/width!=prev/width&&
                      (data[map+j%width+(prev/width)*width]==255||data[map+prev%width+(j/width)*width]==255))return false;
                    prev=j;
                }
                return true;
            }
            internal bool Aim(Vector2 from,Vector2 to,bool wide,bool riding,out Vector2 waypoint){
                waypoint=to;
                if((to-from).sqrMagnitude<16*16)return false;
                int goal=Gate(to,12,wide),at=Cell(from);
                if(goal<0||at<0)return false;
                int map=Map(goal,wide);
                if(data[map+at]==255){miss++;return false;}
                int chosen=VisibleStep(map,at,wide,riding);
                if(chosen==at||(Point(chosen)-from).sqrMagnitude<4)return false;
                waypoint=Point(chosen);return true;
            }
            int VisibleStep(int map,int at,bool wide,bool riding){
                int current=at,chosen=at;
                // At 31 m/s a bicycle needs a longer braking horizon than a
                // motor patrol. Every shortcut must still pass OpenLine and the
                // rider's live wheel, grade and handlebar probes.
                int horizon=riding?Mathf.Clamp(Mathf.CeilToInt(88f/step),9,44):wide?9:6;
                for(int i=0;i<horizon;i++){
                    byte next=data[map+current];
                    if(next>=8)break;
                    current+=stride[next];
                    if(!OpenLine(map,at,current))break;
                    chosen=current;
                }
                return chosen;
            }
            // A nearby post may still be several turns away. Keep following
            // the vehicle clearance field until the last leg is unobstructed.
            internal bool LastCorner(int goal,bool wide,bool riding,Vector2 from,out Vector2 waypoint){
                waypoint=default;
                int at=Cell(from),end=Arrival(goal,wide);
                if(at<0||end<0)return false;
                int map=Map(goal,wide);
                if(data[map+at]==255||OpenLine(map,at,end))return false;
                int next=VisibleStep(map,at,wide,riding);
                if(next==at)return false;
                waypoint=Point(next);return true;
            }
            // Review side streets within the 16 m switch radius as well as
            // the paths between public posts and entrances.
            internal bool LastLinks(int goal,bool wide,ref int local,ref int bends){
                int end=Arrival(goal,wide);
                if(end<0)return false;
                int map=Map(goal,wide);
                for(int i=0;i<cells;i++){
                    if(data[map+i]==255||(Point(i)-gates[goal]).sqrMagnitude>=16*16)continue;
                    local++;
                    if(OpenLine(map,i,end))continue;
                    bends++;
                    for(int test=0;test<=(wide?1:0);test++){
                        int at=i;
                        for(int n=0;!OpenLine(map,at,end);n++){
                            if(n>=cells||!LastCorner(goal,wide,test==1,Point(at),out var turn))return false;
                            int next=Cell(turn);
                            if(next<0||data[map+cells+next]>data[map+cells+at])return false;
                            at=next;
                        }
                    }
                }
                return true;
            }
            internal int DoorCount=>count-motorGates;
            int[] arrivals;
            bool? connected;
            // UL01 stores the public marker once, and a separate arrival (254)
            // in each clearance field. The nearest 3 m cell to the marker may
            // be closed for vehicles even when the wider approach is open.
            int Arrival(int i,bool wide){
                if(i<0||i>=count||wide&&i>=motorGates)return -1;
                arrivals??=new int[count*2];
                int key=i+(wide?count:0);
                if(arrivals[key]!=0)return arrivals[key]-2;
                int map=Map(i,wide);
                int value=Array.IndexOf(data,(byte)254,map,cells);
                int cell=value<0?-1:value-map;
                if(cell>=0&&(data[map+cells+cell]!=0||
                   Array.IndexOf(data,(byte)254,value+1,map+cells-value-1)>=0||
                   (Point(cell)-gates[i]).sqrMagnitude>=(i<motorGates?64:100)))cell=-1;
                arrivals[key]=cell+2;
                return cell;
            }
            internal bool Dock(int i,bool wide,out Vector2 spot,out bool shifted){
                spot=default;shifted=false;
                int cell=Arrival(i,wide);
                if(cell<0)return false;
                int nominal=Cell(gates[i]);
                if(nominal<0)return false;
                spot=Point(cell);shifted=data[Map(i,wide)+nominal]==255;
                return true;
            }
            bool Follow(int origin,int dest,bool wide,ref int steps){
                int map=Map(dest,wide),cell=Arrival(origin,wide),end=Arrival(dest,wide);
                if(cell<0||end<0)return false;
                for(int n=0;n<cells;n++){
                    if(cell==end)return data[map+cell]==254;
                    int direction=data[map+cell];
                    if(direction>=8)return false;
                    int next=cell+stride[direction];
                    if(next<0||next>=cells||Math.Abs(next%width-cell%width)>1||
                       data[map+cells+cell]==255||data[map+cells+next]>data[map+cells+cell])return false;
                    if((direction&1)!=0&&(data[map+next%width+cell/width*width]==255||
                       data[map+cell%width+next/width*width]==255))return false;
                    cell=next;steps++;
                }
                return false;
            }
            internal bool Connected(){
                if(connected.HasValue)return connected.Value;
                connected=false;
                int paths=0,steps=0,closed=0;
                float footGap=0,wheelGap=0;
                for(int pass=0;pass<2;pass++){
                    bool wide=pass==1;
                    int available=wide?motorGates:count;
                    for(int k=0;k<available;k++){
                        if(!Dock(k,wide,out var spot,out _))return false;
                        float offset=Vector2.Distance(gates[k],spot);
                        if(wide)wheelGap=Mathf.Max(wheelGap,offset);
                        else footGap=Mathf.Max(footGap,offset);
                        for(int i=0;i<count;i++){
                            if(i>=available){
                                int key=Map(i,true)+Arrival(k,true);
                                if(data[key]!=255||data[key+cells]!=255)return false;
                                closed++;continue;
                            }
                            if(!Follow(k,i,wide,ref steps)){
                                Debug.LogWarning($"MATCH STREET LINK broken from={k} to={i} wide={wide}");
                                return false;
                            }
                            paths++;
                        }
                    }
                }
                Debug.Log($"MATCH STREET LINKS paths={paths} steps={steps} noMotor={closed} footOffsetM={footGap:F3} wheelOffsetM={wheelGap:F3}");
                connected=motorGates>0;
                return connected.Value;
            }
        }
        StreetGrid streets;
        // A removed prop only warrants a local clearance test. Keep the baked
        // routes immutable, including all approaches around permanent walls.
        internal int LocalGaps {get;private set;}
        internal int GapChecks {get;private set;}
        ValleyQuarter gapSite;
        int gapRevision,gapCount,gapFrame=-1;
        int[] gapHeads,gapLinks;
        Collider[] gapHits;
        const int gapSpan=16,gapMask=31;
        static int GapKey(int x,int z)=>(x&gapMask)+((z&gapMask)<<5);
        void SyncGaps(ValleyQuarter site){
            var list=site.Openings;
            int rev=site.AccessRevision;
            if(site==gapSite&&rev==gapRevision&&gapCount==list.Count)return;
            gapHeads??=new int[1024];
            // A reset can be followed by additions before a single NPC acts.
            if(site!=gapSite||rev-gapRevision!=list.Count-gapCount||list.Count<gapCount){
                Array.Clear(gapHeads,0,gapHeads.Length);gapCount=0;
            }
            gapSite=site;gapRevision=rev;
            // Use 1-based links so a zero-initialised head means no openings.
            // If many objects fell at once, process a bounded batch per query.
            int end=Math.Min(gapCount+32,list.Count);
            if(gapLinks==null||gapLinks.Length<=end)Array.Resize(ref gapLinks,Math.Max(128,end*2));
            while(gapCount<end){
                var c=list[gapCount++].center;
                int key=GapKey(Mathf.FloorToInt(c.x/gapSpan),Mathf.FloorToInt(c.z/gapSpan));
                gapLinks[gapCount]=gapHeads[key];gapHeads[key]=gapCount;
            }
            // Keep the revision at the indexed prefix while a burst is pending.
            gapRevision-=list.Count-gapCount;
        }
        static bool ClipGap(float pos,float dir,float min,float max,ref float enter,ref float leave){
            if(Mathf.Abs(dir)<.00001f)return pos>=min&&pos<=max;
            float a=(min-pos)/dir,b=(max-pos)/dir;
            enter=Mathf.Max(enter,Mathf.Min(a,b));leave=Mathf.Min(leave,Mathf.Max(a,b));
            return leave>=enter;
        }
        static bool CrossesGap(Bounds box,Vector3 from,Vector3 dir,float reach,out float exit){
            float enter=0;exit=reach;
            var low=box.min;var high=box.max;
            return from.y>=low.y-2&&from.y<=high.y+1.5f&&
                ClipGap(from.x,dir.x,low.x,high.x,ref enter,ref exit)&&
                ClipGap(from.z,dir.z,low.z,high.z,ref enter,ref exit)&&exit>.12f&&exit<reach-.45f;
        }
        bool ClearGap(Vector3 point,Vector3 direction,float length,bool wide,ValleyCharacterDemo owner,out Vector3 next){
            next=default;
            // Sweep a series of adjoining, grade-aligned boxes. A surviving
            // post, another tree, a parked vehicle or missing ground vetoes it.
            gapHits??=new Collider[12];
            int n=Mathf.CeilToInt(length/1.4f);
            float step=length/n;
            float halfHeight=wide?1.14f:.81f;
            var last=point;
            for(int i=1;i<=n;i++){
                var seed=point+direction*(i*step);seed.y=last.y;
                if(!layout.Contains(seed)||!Survey(seed,out var pad)||Mathf.Abs(pad.y-last.y)>(wide?.28f:.42f)||
                    !player.world.Map.Walkable(pad)||player.world.Map.UnsafeBank(pad)||
                    player.world.Map.RiverAbove(pad+Vector3.up*.12f))return false;
                var segment=pad-last;
                var centre=(last+pad)*.5f+Vector3.up*(halfHeight+.14f);
                var extent=new Vector3(wide?1.14f:.38f,halfHeight,segment.magnitude*.5f+.055f);
                int hits=Physics.OverlapBoxNonAlloc(centre,extent,gapHits,Quaternion.LookRotation(segment),
                    player.interactionMask,QueryTriggerInteraction.Ignore);
                if(hits==gapHits.Length)return false;
                for(int h=0;h<hits;h++){
                    var t=gapHits[h].transform;
                    if(owner&&(t.IsChildOf(owner.transform)||owner.Figure&&t.IsChildOf(owner.Figure)||
                        owner.patrolBike&&t.IsChildOf(owner.patrolBike.transform)||
                        owner.armor&&t.IsChildOf(owner.armor.transform)))continue;
                    return false;
                }
                last=pad;
            }
            next=last;return true;
        }
        internal bool TryOpenedLane(Vector3 from,Vector3 toward,bool wide,out Vector3 next)=>
            TryOpenedLane(from,toward,wide,null,out next);
        bool TryOpenedLane(Vector3 from,Vector3 toward,bool wide,ValleyCharacterDemo owner,out Vector3 next){
            next=default;
            if(!ValleyQuarter.Live||layout==null||!player)return false;
            var site=ValleyQuarter.Site;
            var list=site.Openings;
            if(list.Count==0||owner&&gapFrame==Time.frameCount)return false;
            var d=toward-from;d.y=0;
            float range=d.magnitude;
            if(range<2.5f)return false;
            var dir=d/range;
            float reach=Mathf.Min(range,wide?18:15);
            SyncGaps(site);
            int x=Mathf.FloorToInt(from.x/gapSpan),z=Mathf.FloorToInt(from.z/gapSpan);
            float far=0;
            for(int iz=z-2;iz<=z+2;iz++)for(int ix=x-2;ix<=x+2;ix++)
                for(int j=gapHeads[GapKey(ix,iz)];j>0;j=gapLinks[j]){
                    if(CrossesGap(list[j-1],from,dir,reach,out float end))far=Mathf.Max(far,end);
                }
            if(far<=0)return false;
            if(owner){gapFrame=Time.frameCount;GapChecks++;}
            float length=Mathf.Min(reach,Mathf.Max(wide?14:6,far+(wide?4:2.2f)));
            // Riders report the seat elevation. Recover the lane underneath
            // before grading the first step, never a surface on another floor.
            if(!Survey(from,out var start)||Mathf.Abs(start.y-from.y)>(wide?2.05f:.55f)||
                !ClearGap(start,dir,length,wide,owner,out next))return false;
            if(owner)LocalGaps++;
            return true;
        }
        // Opt-in destruction review. Use the same clearance gate as a walking
        // unit. Do not count these probes as actual NPC route selections.
        internal bool ProbeGap(Bounds opening,out Vector3 from,out Vector3 next){
            from=next=default;
            if(!ValleyQuarter.Live||layout==null||!player)return false;
            var list=ValleyQuarter.Site.Openings;
            bool removed=false;
            for(int i=list.Count-1;i>=0;i--)if(list[i].Equals(opening)){removed=true;break;}
            if(!removed)return false;
            // Only this explicit test can request the newest opening from a
            // long burst in the same frame. Normal steering stays incremental.
            do{SyncGaps(ValleyQuarter.Site);}while(gapCount<list.Count);
            var centre=opening.center;centre.y=opening.min.y+.25f;
            var size=opening.extents;
            for(int i=0;i<12;i++){
                var d=Quaternion.Euler(0,i*15,0)*Vector3.forward;
                float span=Mathf.Min(size.x/Mathf.Max(.001f,Mathf.Abs(d.x)),size.z/Mathf.Max(.001f,Mathf.Abs(d.z)))+1.65f;
                if(span>7||!Survey(centre-d*span,out var start)||!layout.Contains(start)||
                    !player.world.Map.Walkable(start)||player.world.Map.UnsafeBank(start)||
                    !TryOpenedLane(start,centre+d*span,false,out var end))continue;
                from=start;next=end;return true;
            }
            return false;
        }
        void PrepareStreets(){
            streets=null;gapSite=null;gapRevision=gapCount=LocalGaps=GapChecks=0;gapFrame=-1;
            if(!ValleyBlock.HasRoutes)return;
            var resource=Resources.Load<TextAsset>(ValleyBlock.RouteAsset);
            if(resource){
                var grid=new StreetGrid(resource.bytes,layout.points.Length);
                if(grid.Ready){streets=grid;return;}
            }
            Debug.LogWarning("MATCH invalid route asset "+ValleyBlock.RouteAsset+". Using local navigation.");
        }
        float TravelCost(ValleyCharacterDemo actor,Vector3 from,Vector3 goal){
            float direct=Vector3.Distance(from,goal);
            bool wide=actor.armor||actor.patrolBike;
            float exit=!wide&&haveLevels?LeaveBuilding(ref from):0;
            float gap=exit>0?Vector3.Distance(from,goal):direct;
            if(streets!=null&&gap>=16)gap=streets.Cost(layout.Pixel(from),layout.Pixel(goal),wide,gap);
            return Mathf.Max(direct,exit+gap);
        }
        // The tactical goal stays the authored post. In the local navigation
        // zone a blocked rounded cell may use the actual approach if it is
        // still eligible for capture at the current height and line of sight.
        bool ArrivalPad(BattlePost p,Vector2 point,out Vector3 pad){
            var seed=layout.World(point);
            if(!ValleyBlock.Citadel)seed.y=p.point.y;
            return Survey(seed,out pad)&&layout.Contains(pad)&&player.world.Map.Walkable(pad)&&
                !player.world.Map.UnsafeBank(pad)&&!player.world.Map.RiverAbove(pad+Vector3.up*.12f)&&
                EligiblePost(p,pad);
        }
        bool StreetAccess(){
            if(streets==null||!streets.Connected())return false;
            bool pass=true;
            for(int i=0;i<layout.points.Length;i++){
                var site=layout.points[i];
                if(!streets.Dock(i,false,out var foot,out bool walk)||
                   !streets.Dock(i,true,out var wheels,out bool drive))return false;
                float footGap=Vector2.Distance(foot,site.pixel)*layout.metresPerPixel;
                float wheelGap=Vector2.Distance(wheels,site.pixel)*layout.metresPerPixel;
                bool active=byLabel.TryGetValue(site.id,out var post)&&!post.home&&!post.locked&&!post.disabled;
                // Routing cells outlive the objective that occupied them. A
                // dealt indoor flag has its own entrance and no vehicle bay.
                // Still check the original street links and the actual floor.
                bool indoor=active&&post.InBuilding;
                bool enter=!active||(indoor?
                    layout.Contains(post.level.entrance)&&post.level.Accepts(post.point)&&
                    ValleyTower.TryNode(post.level.building,post.level.floor,"Entrance",out var threshold)&&
                    (threshold-post.level.entrance).sqrMagnitude<.001f:
                    ArrivalPad(post,foot,out _));
                bool park=!active||(indoor?!post.parking&&post.level.marker.noParking:ArrivalPad(post,wheels,out _));
                int local=0,bends=0;
                bool near=(!walk||streets.LastLinks(i,false,ref local,ref bends))&&
                          (!drive||streets.LastLinks(i,true,ref local,ref bends));
                pass&=footGap<8&&wheelGap<8&&enter&&park&&near;
                Debug.Log($"MATCH STREET REACH id={site.id} marker={site.pixel:F1} foot={foot:F1} wheel={wheels:F1} footOffsetM={footGap:F3} wheelOffsetM={wheelGap:F3} walkShift={walk} wheelShift={drive} active={active} indoor={indoor} ingress={enter} parkingRule={park} local={local} bends={bends} linked={near}");
            }
            return pass;
        }
        bool LastMetres(BattleMember member,Vector3 from,bool wide,bool riding,ref Vector3 goal,ref float radius){
            if(member.task<0||member.task>=objectives.Count)return false;
            var p=objectives[member.task];
            if(p.InBuilding||p.locked||p.disabled||(goal-p.point).sqrMagnitude>.01f)return false;
            for(int i=0;i<layout.points.Length;i++){
                if(layout.points[i].id!=p.id)continue;
                if(!streets.Dock(i,wide,out var target,out bool shifted)||!shifted||
                   !ArrivalPad(p,target,out var pad))return false;
                bool inside=EligiblePost(p,from);
                if(inside)streets.closeInside++;
                if(streets.LastCorner(i,wide,riding,layout.Pixel(from),out var corner)){
                    if(inside){goal=from;return false;}
                    var next=layout.World(corner);if(!ValleyBlock.Citadel)next.y=from.y;
                    if(Survey(next,out var turn)&&Mathf.Abs(turn.y-from.y)<=4&&layout.Contains(turn)&&
                       player.world.Map.Walkable(turn)&&!player.world.Map.UnsafeBank(turn)&&
                       !player.world.Map.RiverAbove(turn+Vector3.up*.16f)){
                        goal=turn;radius=wide?1.15f:.48f;streets.guided++;streets.closeTurn++;
                        return true;
                    }
                }
                if(!inside)streets.closeAim++;
                goal=pad;
                float gap=Vector3.ProjectOnPlane(pad-p.point,Vector3.up).magnitude;
                radius=Mathf.Min(radius,Mathf.Max(.55f,p.interiorRadius-gap-.5f));
                return false;
            }
            return false;
        }
        bool ViaStreet(ValleyCharacterDemo unit,BattleMember member,ref Vector3 goal,ref float radius){
            if(streets==null||unit.BusyContact&&member.item<0||unit.RoomAssault||unit.Swimming||
                member.duty is BattleDuty.Retreat or BattleDuty.Resupply or BattleDuty.Evade or BattleDuty.Sniper)return false;
            var from=unit.Position;
            bool wide=unit.armor||unit.patrolBike;
            bool riding=unit.patrolBike;
            // Let a nearby objective keep its cover, delivery and capture
            // radius. A fast bicycle needs the longer baked braking horizon.
            if((goal-from).sqrMagnitude>=16*16&&(!riding||unit.patrolBike.Speed<=10)&&
                TryOpenedLane(from,goal,wide,unit,out var through)){
                goal=through;radius=wide?1.15f:.48f;
                return true;
            }
            if((goal-from).sqrMagnitude<16*16)
                return LastMetres(member,from,wide,riding,ref goal,ref radius);
            if(!streets.Aim(layout.Pixel(from),layout.Pixel(goal),wide,riding,out var target))return false;
            var next=layout.World(target);
            // The map is 2D. Probe the next street at the actor's current grade,
            // including raised yards and underground decks.
            if(!ValleyBlock.Citadel)next.y=from.y;
            // Slightly separate squadmates laterally, still inside their baked
            // corridor. Keep the existing movement and collision checks in charge.
            float offset=((FormationWave(member.index)%3)-1)*(wide?.55f:.34f);
            var forward=Vector3.ProjectOnPlane(next-from,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,forward);
            bool RoadPad(Vector3 seed,out Vector3 p)=>Survey(seed,out p)&&Mathf.Abs(p.y-from.y)<=(ValleyBlock.Citadel?9:4)&&
                player.world.Map.Walkable(p)&&!player.world.Map.UnsafeBank(p)&&
                !player.world.Map.RiverAbove(p+Vector3.up*.16f);
            if(!RoadPad(next+right*offset,out var pad)){
                // A shortcut onto a raised deck must fall back to the near leg.
                if(!riding||!streets.Aim(layout.Pixel(from),layout.Pixel(goal),wide,false,out target)){
                    streets.ignored++;return false;
                }
                next=layout.World(target);if(!ValleyBlock.Citadel)next.y=from.y;
                right=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(next-from,Vector3.up).normalized);
                if(!RoadPad(next+right*offset,out pad)){streets.ignored++;return false;}
            }
            var eyes=Vector3.up*(unit.armor?1.62f:riding?1.18f:.92f);
            float blind=CanopyLoss(from+eyes,pad+eyes);
            if(blind>.45f){
                // Choose only inside the same lateral clearance allowance.
                // Foliage never turns a traversable corridor into a dead end.
                float opposite=offset==0?(wide?.55f:.34f):-offset;
                if(RoadPad(next+right*opposite,out var other)&&
                    CanopyLoss(from+eyes,other+eyes)+.08f<blind&&
                    !ClosedToControl(from+eyes,other+eyes))pad=other;
            }
            goal=pad;radius=wide?1.45f:.64f;
            streets.guided++;return true;
        }
    }
}
