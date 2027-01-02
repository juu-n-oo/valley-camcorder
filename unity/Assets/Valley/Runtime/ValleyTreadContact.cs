using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // A parking shell can dent and a tyre can collapse without opening a
        // passage. Do not plan around those parts as if they were a fence.
        static bool RetainsVolume(Collider c)=>ValleyQuarter.Live&&c is BoxCollider&&
             c.TryGetComponent<ValleyLotPiece>(out var part)&&(part.slot==0||part.slot>=11);
        bool CanOpenLane(Collider c)=>!RetainsVolume(c)&&ValleyMapInteractions.Breachable(c,owner.world);

        static bool PlateAboveWheel(RaycastHit h,Vector3 at){
            if(h.normal.y<.93f||h.collider is not BoxCollider plate||plate.attachedRigidbody||
               !plate.TryGetComponent<ValleySurface>(out var s)||s.stair||
               s.bank is not ("outdoorWood" or "outdoorStone" or "indoorWood" or "indoorStone" or "asphalt"))return false;
            var bounds=plate.bounds;
            return bounds.size.y<=.42f&&bounds.min.y>at.y+.56f&&
                   Mathf.Max(bounds.size.x,bounds.size.z)>1.4f;
        }

        // Separate a low, load-bearing stone crown from a breakaway rail,
        // planter, sill, chair or stacked wall. Use the actual contact face
        // rather than the bounds of a batch containing several outcrops.
        static bool BearingStone(Collider c){
            if(!c.TryGetComponent<ValleySurface>(out var s)||s.stair||s.architecture||
                s.bank!="outdoorStone"||c.attachedRigidbody||c.TryGetComponent<ValleyBay>(out _))return false;
            if(c is BoxCollider box){
                var size=Vector3.Scale(box.size,box.transform.lossyScale);
                if(Mathf.Min(Mathf.Abs(size.x),Mathf.Abs(size.z))<.39f||Mathf.Abs(size.y)>.74f)return false;
            }else if(c is not MeshCollider)return false;
            return !c.GetComponentInParent<ValleyFixture>();
        }
        bool BearingFace(RaycastHit h,Vector3 source,float step)=>tracks&&h.normal.y>=.57f&&
             h.point.y<=source.y+step&&BearingStone(h.collider);

        Collider loadedRock;
        Mesh loadedShape;
        ValleyForest ramForest;
        Collider[] crowdedHull;
        internal sealed class TreadScan {
            internal int hits,freed,coast,frame,rollOns,seated,stalls,above;
            internal float entry,raised,falseRise;
            internal Vector3 at;
        }
        internal TreadScan driveScan;
        Vector3 treadCrest,lastRamPoint;

        bool TrackTop(RaycastHit front,Vector3 axis,Quaternion q,float step){
            if(!tracks||!BearingStone(front.collider))return false;
            var up=q*Vector3.up;
            if(up.y<.61f)return false;
            var home=transform.position-Vector3.up*liftOver;
            var advance=Vector3.ProjectOnPlane(axis,Vector3.up).normalized;
            var cap=front.collider;
            var point=front.point;
            if(front.distance<.0001f)point=home+axis*(1.25f*SizeFactor);
            // The first strike can be on a vertical face. Find at least
            // 12 cm of top behind it with a normal that can take load.
            // Cast from above the full bumper, not from inside a tall block.
            Vector3 crown=default;
            int patch=0;
            float high=-1,low=9;
            for(int i=0;i<4;i++){
                var p=point+advance*(.055f+i*.135f);
                p.y=home.y-((p.x-home.x)*up.x+(p.z-home.z)*up.z)/up.y;
                if(!cap.Raycast(new Ray(p+Vector3.up*2.75f,Vector3.down),out var top,2.94f)){
                    if(patch>0)break;
                    continue;
                }
                float height=top.point.y-p.y;
                if(height>step)return false;
                if(top.normal.y<.57f){
                    if(patch>0)break;
                    continue;
                }
                patch++;
                if(height>high){high=height;crown=top.point;}
                low=Mathf.Min(low,height);
            }
            if(patch<2||high-low>.19f*(patch-1))return false;
            if(high>.03f&&(!loadedRock||crown.y>treadCrest.y-.02f)){
                loadedRock=cap;treadCrest=crown;
                loadedShape=cap is MeshCollider plate?plate.sharedMesh:null;
            }
            if(driveScan!=null)driveScan.rollOns++;
            return true;
        }
        // Preserve the four normal support probes. The wrap at either end
        // picks up a crest before the first roller and carries it through the
        // gap between the axles. FallenSupport already handles the unload.
        void SeatOnStone(ref Vector3 at,Quaternion q,float scale,float previousLift,float dt){
            if(!loadedRock)return;
            var d=Quaternion.Inverse(q)*(treadCrest-at);
            float border=Mathf.Max(Mathf.Abs(d.x)-.97f*scale,Mathf.Abs(d.z)-1.71f*scale);
            if(border>.60f*scale||!loadedRock.enabled||!loadedRock.gameObject.activeInHierarchy||
               loadedRock is MeshCollider cap&&cap.sharedMesh!=loadedShape){
                loadedRock=null;loadedShape=null;return;
            }
            float up=Mathf.Max(.63f,(q*Vector3.up).y);
            float ramp=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.05f,.57f,border/scale));
            float request=(liftOver+d.y/up-.038f)*ramp;
            float delta=Mathf.Min(.69f,Mathf.Min(request,previousLift+4.1f*dt))-liftOver;
            if(delta<=0)return;
            liftOver+=delta;at.y+=delta;
            if(driveScan!=null)driveScan.raised=Mathf.Max(driveScan.raised,liftOver);
        }

        int roadOpenings;
        float throughDue,throughSign;
        void AfterBreach(bool opened,bool accepted,bool ai,float throttle,float entry){
            if(opened&&accepted&&ai&&Speed>0&&throttle>0){
                // The obstruction just identified by the navigation scan is
                // gone. A stale 4 s jam timer must not order reverse now.
                lastRoad=transform.position;roadDelay=0;failedTurns=0;
                scanAt=0;laneSpeed=0;rockUntil=reverseUntil=backClear=0;
                rearJammed=false;stalledContact=null;
                if(detourDriver&&detour.gear==0)CancelDetour();
            }
            if(!ValleyTrafficImpact.Trace)return;
            if(opened){
                throughDue=Time.time+.22f;throughSign=Mathf.Sign(entry);
                FieldFrameReport.Trace($"DRIVE-THROUGH t={Time.time:F2} kind={(Scout?"S":tracks?"T":"W")} phase=hit v={entry:F2} now={Speed:F2} accepted={accepted} at={transform.position:F2} count={roadOpenings}");
            }else if(throughDue>0&&Time.time>=throughDue){
                throughDue=0;
                FieldFrameReport.Trace($"DRIVE-THROUGH t={Time.time:F2} kind={(Scout?"S":tracks?"T":"W")} phase=exit v={Speed:F2} continued={Speed*throughSign>.25f} at={transform.position:F2}");
            }
        }
        // Call the same damage entry point used by the rest of the map.
        // Coasting and reversing have a physical direction even with no key
        // held. Repeated touches of one solid are debounced locally only.
        bool RamContact(Collider obstacle,Vector3 point,Vector3 dir,float throttle){
            if(lastRam==obstacle&&Time.time<ramAgain&&(point-lastRamPoint).sqrMagnitude<.0625f)return false;
            lastRam=obstacle;ramAgain=Time.time+.045f;lastRamPoint=point;
            float force=(tracks?6.72f:6.39f)+Mathf.Min(2,Mathf.Abs(Speed)*.21f);
            if(obstacle is BoxCollider&&obstacle.bounds.size.y>1.7f)point.y=transform.position.y+.86f;
            if(driveScan!=null){
                driveScan.hits++;
                if(Mathf.Abs(throttle)<.001f)driveScan.coast++;
                driveScan.at=point;driveScan.entry=Speed;driveScan.frame=Time.frameCount;
            }
            owner.Facilities.BreachImpact(obstacle,point,dir,force,ram:true);
            bool removed=Released(obstacle);
            if(removed)roadOpenings++;
            if(traceDetours&&detourDriver&&detourTry>0){
                detourRam++;
                if(removed)detourClear++;
            }
            if(driveScan!=null&&removed)driveScan.freed++;
            return true;
        }
        static bool Released(Collider c)=>!c||!c.enabled||!c.gameObject.activeInHierarchy||
             ValleySurface.SpeedTable(c)||ValleyFallen.Live>0&&c.TryGetComponent<ValleyFallen>(out _)||ValleyTrafficImpact.LooseWalker(c);

        // Use a separate buffer because side-slip tests call Floor, whose
        // suspension rays overwrite the shared samples array.
        RaycastHit[] bumper=new RaycastHit[32];

        bool SweepBumper(ref Vector3 at,Quaternion q,float dt,float step,float scale,float throttle,bool ai,bool supported){
            var dir=q*Vector3.forward*Mathf.Sign(Speed);
            const float clearance=.32f;
            var center=transform.position+q*Vector3.up*((2.18f+clearance)*.5f*scale)+dir*(1.24f*scale);
            var size=new Vector3(.925f,(2.18f-clearance)*.5f,.06f)*scale;
            float length=(BumperReach-1.30f)*scale+Mathf.Abs(Speed)*dt;
            int Cast()=>ValleyTrafficImpact.CastLane(center,size,dir,q,length,ref bumper);
            int n=Cast();
            if(n==bumper.Length)return false;
            if(n==0)return true;
            // Unity supplies no hit order. A solid barrier must shield what
            // lies behind it. Requery only if impact kept a shared collider.
            int refinements=0;
            while(n>0){
                int nearest=-1;
                float first=float.PositiveInfinity;
                for(int i=0;i<n;i++){
                    var h=bumper[i];var c=h.collider;
                    if(Released(c)||h.distance>=first||Mathf.Abs(h.normal.y)>.66f||Self(c)||
                        StairContact(c,at)||c.name=="Loose fragment")continue;
                    first=h.distance;nearest=i;
                }
                if(nearest<0)return n<bumper.Length;
                var strike=bumper[nearest];
                bumper[nearest]=bumper[--n];
                if(TrackTop(strike,dir,q,step))continue;
                var obstacle=strike.collider;
                // Only the closest reachable impact can hit a person. A wall
                // in front of a pedestrian is always evaluated first.
                if(supported&&Mathf.Abs(Speed)>=2.55f&&TrafficStrike(strike,dir)){
                    if(Released(obstacle))continue;
                    return true; // Final hull test still owns the space.
                }
                bool damage=ValleyMapInteractions.Breachable(obstacle,owner.world);
                if(!damage||RetainsVolume(obstacle)){
                    // A glancing contact may slide along an intact barrier.
                    // It must not divert the nose from a breakable post.
                    if(strike.distance>0&&supported&&Scrape(ref at,q,strike,step,scale,ai))return true;
                    if(!damage)return true; // validated by the final hull overlap
                }
                var contact=strike.point;
                if(strike.distance<.0001f){
                    var nose=center+dir*(size.z+.02f);
                    contact=obstacle is MeshCollider mc&&!mc.convex?nose:obstacle.ClosestPoint(nose);
                }
                if(!RamContact(obstacle,contact,dir,throttle))return false;
                if(Released(obstacle))continue;
                // A wall opening or timber removal can leave its owner alive.
                // Only a second physical sweep can distinguish this from an
                // unbroken shell, or a rock still awaiting its collider swap.
                if(++refinements>3)return false;
                n=Cast();
                if(n==bumper.Length)return false;
                for(int i=0;i<n;i++){
                    var h=bumper[i];
                    if(h.collider==obstacle&&Mathf.Abs(h.normal.y)<=.66f&&
                       h.distance<=first+.025f&&(h.point-strike.point).sqrMagnitude<.0625f)return false;
                }
            }
            return true;
        }

        bool AccountForContact(Collider c,Vector3 at){
            if(Released(c)||Self(c)||StairContact(c,at))return false;
            return c.name!="Loose fragment"||!c.attachedRigidbody||c.attachedRigidbody.isKinematic;
        }
        bool ResolveHull(Vector3 at,Quaternion q,float step,float scale,float throttle,bool ai,bool moving,out Collider obstacle){
            var centre=at+q*Vector3.up*(1.33f*scale+step*.5f);
            var half=new Vector3(.936f*scale,1.20f*scale-step*.5f,1.83f*scale);
            var overlap=solids;
            int Test()=>Physics.OverlapBoxNonAlloc(centre,half,overlap,q,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            int count=Test();
            if(count==overlap.Length){
                crowdedHull??=new Collider[96];
                overlap=crowdedHull;count=Test();
            }
            obstacle=null;
            bool verify=false,clear=count<overlap.Length;
            var push=q*Vector3.forward*Mathf.Sign(Speed);
            for(int i=0;i<count;i++){
                var c=overlap[i];
                if(Released(c)||Self(c)||StairContact(c,at))continue;
                if(c.name=="Loose fragment"&&c.attachedRigidbody is Rigidbody debris&&!debris.isKinematic){
                    debris.AddForce(push*3+Vector3.up,ForceMode.VelocityChange);
                    continue;
                }
                if(ai&&stuck>.13f&&c is CapsuleCollider)PedestrianInside(c,scale);
                if(moving&&ValleyMapInteractions.Breachable(c,owner.world)){
                    // While braking into reverse, use body momentum until
                    // motion has changed sign. On a pivot the corner moves
                    // tangent to the hull and the wheels turn oppositely.
                    Vector3 dir=push;
                    if(tracks&&Mathf.Abs(Speed)<.005f){
                        var radius=c.bounds.ClosestPoint(at)-at;
                        var corner=Vector3.Cross(Vector3.up,radius);
                        if(corner.sqrMagnitude>.001f)dir=corner.normalized*Mathf.Sign(Steer);
                    }
                    var probe=at+dir*1.6f*scale+Vector3.up*.64f;
                    Vector3 point=c is MeshCollider?probe:c.ClosestPoint(probe);
                    bool strike=true;
                    if(c is MeshCollider mesh&&!mesh.convex&&owner.world.timberTiles.ContainsKey(mesh))
                        strike=FindCrushedStem(mesh,centre,q,half,out point);
                    if(strike&&RamContact(c,point,dir,throttle)){
                        verify=true;
                        continue;
                    }
                }
                if(!obstacle)obstacle=c;
                clear=false;
            }
            if(!verify)return clear;
            // Re-query the proposed volume. Shared trunk tiles, split walls
            // and a tipped pole may have a live owner but no surviving solid
            // inside this particular vehicle's footprint.
            count=Test();obstacle=null;
            for(int i=0;i<count;i++){
                if(!AccountForContact(overlap[i],at))continue;
                obstacle=overlap[i];return false;
            }
            return count<overlap.Length;
        }

        // Only the stem inside the hull can be selected. A tile can span
        // many trees. Never decide to fell it by using the tile centre.
        bool FindCrushedStem(MeshCollider tile,Vector3 position,Quaternion q,Vector3 half,out Vector3 point){
            point=default;
            if(!owner.world.timberTiles.TryGetValue(tile,out var trees))return false;
            float best=float.PositiveInfinity;
            var inv=Quaternion.Inverse(q);
            if(!ramForest)ramForest=FindAnyObjectByType<ValleyForest>();
            foreach(var tree in trees){
                if(tree==null||ramForest&&ramForest.Down(tree))continue;
                var root=new Vector3(tree.x,tree.y,-tree.z);
                var axis=tree.height*new Vector3(.018f,.52f,.015f);
                var here=root+axis*Mathf.Clamp01(Vector3.Dot(position-root,axis)/Mathf.Max(.0001f,axis.sqrMagnitude));
                float radius=tree.height*tree.width*.024f;
                var p=inv*(here-position);
                float dx=Mathf.Max(0,Mathf.Abs(p.x)-half.x);
                float dy=Mathf.Max(0,Mathf.Abs(p.y)-half.y);
                float dz=Mathf.Max(0,Mathf.Abs(p.z)-half.z);
                float gap=dx*dx+dy*dy+dz*dz;
                if(gap>=(radius+.06f)*(radius+.06f)||gap>=best)continue;
                best=gap;point=here;
            }
            return float.IsFinite(best);
        }
    }
}
