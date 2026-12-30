using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // A walker can start against the side of a rough static mesh after
        // dismounting or descending. The first movement is straight up,
        // followed by an outward step only when the torso has cleared.
        float releaseHeight;
        bool sideRelease,prioritizeRelease;
        Vector3 releaseBearing;

        bool EmptySpan(Vector3 a,Vector3 b,float r){
            int n=Physics.OverlapCapsuleNonAlloc(a,b,r,walkBox,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==walkBox.Length)return false;
            for(int i=0;i<n;i++)if(walkBox[i]!=patrolCollider)return false;
            return true;
        }
        bool EmptyPrism(Vector3 centre,Vector3 half,Quaternion axes){
            int n=Physics.OverlapBoxNonAlloc(centre,half,walkBox,axes,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n==walkBox.Length)return false;
            for(int i=0;i<n;i++)if(walkBox[i]!=patrolCollider)return false;
            return true;
        }
        bool ClearTorso(Vector3 feet,float scale)=>EmptySpan(
            feet+Vector3.up*(.62f*scale),feet+Vector3.up*(1.70f*scale),.072f*scale);

        // Translating a vertical capsule upward only adds points above the
        // centre of the old top cap. A steep face can touch its underside.
        // In that case cover the new region with circumscribed slices. No
        // collider (including the one already touching) is exempted.
        bool LeadingCap(Vector3 feet,float scale,float ascent){
            capExitAxis=default;
            float radius=.285f*scale;
            var centre=feet+Vector3.up*(1.79f*scale);
            if(EmptySpan(centre,centre+Vector3.up*ascent,radius))return true;
            float height=(ascent+radius)*.5f;
            var mid=centre+Vector3.up*height;
            if(EmptyPrism(mid,new Vector3(radius,height,radius),Quaternion.identity))return true;
            const int slices=8;
            float width=radius/slices;
            for(int i=0;i<slices;i++){
                float x=(2*i+1-slices)*width;
                float edge=Mathf.Max(0,Mathf.Abs(x)-width);
                float z=Mathf.Sqrt(Mathf.Max(0,radius*radius-edge*edge));
                if(!EmptyPrism(mid+Vector3.right*x,new Vector3(width,height,z)+Vector3.one*.0001f,
                    Quaternion.identity))return CapMeshOpen(centre,ascent,radius);
            }
            return true;
        }

        // A rigid, sloping face can already touch the rear of the top cap.
        // Prove separation against every face in the swept bounds, not just
        // the first hit or a mesh-wide penetration vector. A single collider
        // often contains several separate rocks.
        static readonly System.Collections.Generic.List<Vector3> capVertices=new();
        static readonly System.Collections.Generic.List<int> capIndices=new();

        static Vector3 NearestEdge(Vector3 p,Vector3 along){
            float k=along.sqrMagnitude;
            return k>0?p+along*Mathf.Clamp01(-Vector3.Dot(p,along)/k):p;
        }
        static Vector3 NearestFace(Vector3 a,Vector3 b,Vector3 c){
            var ab=b-a;var ac=c-a;
            static double Dot(Vector3 p,Vector3 q)=>(double)p.x*q.x+(double)p.y*q.y+(double)p.z*q.z;
            double xx=Dot(ab,ab),xz=Dot(ab,ac),zz=Dot(ac,ac);
            double u=-Dot(a,ab),v=-Dot(a,ac),det=xx*zz-xz*xz;
            if(det>1e-15){
                double s=(u*zz-v*xz)/det,t=(v*xx-u*xz)/det;
                if(s>=0&&t>=0&&s+t<=1)return a+ab*(float)s+ac*(float)t;
            }
            var x=NearestEdge(a,ab);var y=NearestEdge(a,ac);var z=NearestEdge(b,c-b);
            if(x.sqrMagnitude>y.sqrMagnitude)x=y;
            return x.sqrMagnitude<=z.sqrMagnitude?x:z;
        }

        // Distance to a convex triangle along a straight line is convex.
        // If the closest point is below the centre, an upward translation
        // can only increase that distance. For an approaching face, advance
        // only to the nearest separating plane, then find a new bound.
        static bool ClearsFace(Vector3 a,Vector3 b,Vector3 c,float rise,float radius){
            float y=0;
            for(int i=0;i<7;i++){
                var lift=Vector3.up*y;
                var closest=NearestFace(a-lift,b-lift,c-lift);
                float d=closest.magnitude;
                if(d<.0001f)return false;
                if(closest.y<=0)return true;
                if(d<=radius+.0002f)return false;
                float safe=(d-radius-.0002f)*d/closest.y;
                if(safe>rise-y)return true;
                if(safe<.00001f)return false;
                y+=safe;
            }
            return false;
        }
        internal static bool TrialCapGeometry(){
            // One already touching plane recedes. The others are either
            // approaching, across the path, or demonstrably outside it.
            static bool Shelf(float x,float y)=>ClearsFace(
                new Vector3(x-.40f,y,-.4f),new Vector3(x+.40f,y,-.4f),
                new Vector3(x,y,.4f),.60f,.10f);
            static bool Edge(float x)=>ClearsFace(
                new Vector3(x,.24f,-.60f),new Vector3(x,.24f,.60f),
                new Vector3(x+.35f,.24f,0),.60f,.10f);
            return Shelf(0,-.04f)&&!Shelf(0,.04f)&&!Shelf(0,.47f)&&
                !Shelf(0,.699f)&&Shelf(0,.71f)&&Shelf(1.10f,.30f)&&
                !Edge(.08f)&&Edge(.11f)&&TrialHeadPatch();
        }
        bool CapMeshOpen(Vector3 centre,float rise,float radius){
            int count=Physics.OverlapCapsuleNonAlloc(centre,centre+Vector3.up*rise,radius,
                walkBox,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==walkBox.Length)return HeadBlocked("crowded-column");
            MeshCollider contact=null;
            for(int i=0;i<count;i++){
                var other=walkBox[i];
                if(other==patrolCollider)continue;
                if(contact)return HeadBlocked("multiple");
                if(other is not MeshCollider wall||wall.convex||!LowSolid(wall))return HeadBlocked("other");
                contact=wall;
            }
            if(!contact)return HeadBlocked("missing");
            // Only an existing contact is eligible. In particular, do not
            // grant separation for a ceiling encountered later in the lift.
            count=Physics.OverlapSphereNonAlloc(centre,radius,walkBox,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count==walkBox.Length)return HeadBlocked("crowded-start");
            bool touching=false;
            for(int i=0;i<count;i++)if(walkBox[i]==contact)touching=true;
            var mesh=contact.sharedMesh;
            if(!touching)return HeadBlocked("new-contact");
            if(!mesh||!mesh.isReadable||mesh.subMeshCount!=1||
               mesh.GetTopology(0)!=MeshTopology.Triangles)return HeadBlocked("format");
            if(mesh.GetIndexCount(0)>int.MaxValue)return HeadBlocked("index-overflow");
            // UInt32 combined cells are valid too. Do not infer obstruction from index width.
            probeCapV=mesh.vertexCount;probeCapI=(int)mesh.GetIndexCount(0);
            mesh.GetVertices(capVertices);mesh.GetTriangles(capIndices,0);
            if(capIndices.Count!=probeCapI||capVertices.Count!=probeCapV||
               capIndices.Count%3!=0)return HeadBlocked("incomplete");
            probeCapTested=probeCapNear=probeCapDisputed=probeCapLater=0;
            var matrix=contact.transform.localToWorldMatrix;
            var inverse=contact.transform.worldToLocalMatrix;
            var origin=inverse.MultiplyPoint3x4(centre);
            var mid=origin+inverse.MultiplyVector(Vector3.up*(rise*.5f));
            float width=radius+.001f,height=width+rise*.5f;
            float Half(int k)=>width*(Mathf.Abs(inverse[k,0])+Mathf.Abs(inverse[k,2]))+
                height*Mathf.Abs(inverse[k,1]);
            var half=new Vector3(Half(0),Half(1),Half(2));
            var lo=mid-half;var hi=mid+half;
            probeCapClosest=Vector3.zero;
            for(int i=0;i<capIndices.Count;i+=3){
                var a=capVertices[capIndices[i]];var b=capVertices[capIndices[i+1]];var c=capVertices[capIndices[i+2]];
                if(a.x<lo.x&&b.x<lo.x&&c.x<lo.x||a.x>hi.x&&b.x>hi.x&&c.x>hi.x||
                   a.z<lo.z&&b.z<lo.z&&c.z<lo.z||a.z>hi.z&&b.z>hi.z&&c.z>hi.z||
                   a.y<lo.y&&b.y<lo.y&&c.y<lo.y||a.y>hi.y&&b.y>hi.y&&c.y>hi.y)continue;
                probeCapTested++;
                int prior=probeCapNear;
                if(!AddPatch(matrix.MultiplyVector(a-origin),matrix.MultiplyVector(b-origin),
                    matrix.MultiplyVector(c-origin),rise,radius,ref probeCapNear,ref probeCapDisputed,
                    out var near)){
                    probeCapClosest=near;return HeadBlocked("new-face");
                }
                if(probeCapNear>prior&&near.sqrMagnitude>radius*radius)probeCapLater++;
            }
            if(probeCapTested==0)return HeadBlocked("no-face");
            if(probeCapDisputed>0){
                if(!SeparatingPatch(probeCapNear,radius,out probeCapClosest,rise))
                    return HeadBlocked("overhang");
                probeCapResolved++;
                // The whole mesh may have no single penetration vector.
                // Prefer the nearest separating normal as a search bearing.
                // Landing and the full arc must still pass their usual checks.
                float best=float.PositiveInfinity;
                for(int k=0;probeCapLater>0&&k<probeCapNear;k++){
                    var p=headPatch[k].near;
                    if(headPatch[k].component!=k||p.y>=0||p.sqrMagnitude>=best)continue;
                    var away=new Vector3(-p.x,0,-p.z);
                    if(away.sqrMagnitude<.000001f)continue;
                    best=p.sqrMagnitude;capExitAxis=away.normalized;
                }
            }
            probeCapWhy="clear";
            return true;
        }

        // Cover every newly occupied point during initial separation. Above
        // the old cap use the upward sweep. In the horizontal direction the
        // newly occupied volume must lie in the forward half of the sweep.
        // Behind it a rising, outward translation can only shed existing
        // contact. After clearing, use the usual full capsule sweeps.
        bool RisingAway(Vector3 first,Vector3 from,Vector3 to,float scale,float extra){
            if(to.y<from.y||!ClearTorso(to,scale))return false;
            // Use the original vertical line for every interval. This keeps
            // the forward prism cumulative until the entire body is free.
            float rise=to.y-first.y+extra;
            var across=new Vector3(to.x-first.x,0,to.z-first.z);
            float run=across.magnitude;
            if(run<=0)return true;
            float radius=.285f*scale;
            float lo=.38f*scale-radius,hi=1.79f*scale+rise+radius;
            var axes=Quaternion.LookRotation(across);
            var centre=first+Vector3.up*((lo+hi)*.5f)+axes*Vector3.forward*((run+radius)*.5f);
            float halfHeight=(hi-lo)*.5f;
            var pad=Vector3.one*.0001f;
            if(EmptyPrism(centre,new Vector3(radius,halfHeight,(run+radius)*.5f)+pad,axes))return true;
            // The corners of a single box extend below the rounded foot
            // and past the rounded front. Circumscribe each lateral strip
            // using the widest section in that strip. Every box must clear.
            const int strips=12;
            float width=radius/strips;
            for(int i=0;i<strips;i++){
                float x=(2*i+1-strips)*width;
                float edge=Mathf.Max(0,Mathf.Abs(x)-width);
                float profile=Mathf.Sqrt(Mathf.Max(0,radius*radius-edge*edge));
                var offset=axes*new Vector3(x,0,(profile-radius)*.5f);
                var half=new Vector3(width,halfHeight-radius+profile,(run+profile)*.5f);
                if(!EmptyPrism(centre+offset,half+pad,axes))return false;
            }
            return true;
        }

        bool FindReleaseHeight(Vector3 at,float scale){
            sideRelease=prioritizeRelease=false;
            releaseHeight=.90f*scale;
            // For a rise shorter than the span between cap centres, the
            // raised capsule includes all newly occupied points on ascent.
            if(HurdleRoom(at+Vector3.up*releaseHeight,scale))return true;
            float end=1.40f*scale;
            if(HurdleRoom(at+Vector3.up*end,scale)){
                float low=releaseHeight;
                for(int i=0;i<5;i++){
                    float y=(low+end)*.5f;
                    if(HurdleRoom(at+Vector3.up*y,scale))end=y;
                    else low=y;
                }
                releaseHeight=end;
            }else{
                // A tall, tapering rim may still touch the rear of the
                // capsule. Do not move across the surface to find an exit.
                if(!LeadingCap(at,scale,releaseHeight)){
                    if(ledger!=null)ledger.noCeiling++;
                    return false;
                }
                while(!ClearTorso(at+Vector3.up*releaseHeight,scale)){
                    if(releaseHeight>=end)return false;
                    releaseHeight=Mathf.Min(end,releaseHeight+.10f*scale);
                }
                sideRelease=true;
                releaseBearing=capExitAxis;
                prioritizeRelease=releaseBearing.sqrMagnitude>.9f;
                var edge=CoreMeshContact(at);
                if(edge&&Physics.ComputePenetration(patrolCollider,at,body.rotation,edge,
                   edge.transform.position,edge.transform.rotation,out var push,out _)){
                    push.y=0;
                    if(push.sqrMagnitude>.01f)releaseBearing=push.normalized;
                }
            }
            if(ledger!=null){
                ledger.highLift++;
                ledger.highestClearance=Mathf.Max(ledger.highestClearance,releaseHeight);
            }
            return true;
        }

        // y(t) = (4p + rise)t - 4pt². Choose the ascending root only,
        // and never exceed the existing jump height or horizontal speed.
        bool PlanRelease(float scale,float rise,int ring){
            float clearance=releaseHeight+.012f;
            if(sideRelease)clearance=Mathf.Min(1.42f*scale,clearance+ring*.19f*scale);
            liftFraction=.30f;
            float max=1.56f*scale;
            hurdlePeak=Mathf.Max(1.17f*scale,(clearance-rise*liftFraction)/(4*liftFraction*(1-liftFraction)));
            if(hurdlePeak<=max)return true;
            hurdlePeak=max;
            float v=4*hurdlePeak+rise;
            float d=v*v-16*hurdlePeak*clearance;
            if(v<=0||d<0)return false;
            liftFraction=2*clearance/(v+Mathf.Sqrt(d));
            return liftFraction>=.30f&&liftFraction<.60f;
        }
        Vector3 clearStrideCentre;
        float clearStrideUntil,checkStrideAfter,clearStrideScale;

        // This is an additional check after the normal full-size step and
        // passage casts. They run unconditionally even when we can reuse an
        // empty region for the narrower diagonal test on static terrain.
        bool OutsideTerrain(Vector3 at,Vector3 next,Vector3 travel,float distance,float scale){
            const float extent=.13f;
            float now=Time.time;
            if(!Retracing&&now<clearStrideUntil&&clearStrideScale==scale&&
               (at-clearStrideCentre).sqrMagnitude<=extent*extent&&
               (next-clearStrideCentre).sqrMagnitude<=extent*extent){
                if(ledger!=null)ledger.cachedStrides++;
                return true;
            }
            clearStrideUntil=0;
            if(Retracing||now<checkStrideAfter||distance>2*extent)return false;
            // The endpoints and every point of this stride are within
            // extent of the test axis. Include a margin for world rounding.
            var centre=at+travel*(extent/distance);
            if(ledger!=null)ledger.strideScans++;
            int n=Physics.OverlapCapsuleNonAlloc(centre+Vector3.up*(.62f*scale),
                centre+Vector3.up*(1.70f*scale),.072f*scale+extent+.001f,walkBox,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool near=n==walkBox.Length;
            for(int i=0;!near&&i<n;i++)near=walkBox[i]!=patrolCollider&&LowSolid(walkBox[i]);
            if(near){checkStrideAfter=now+.09f;return false;}
            clearStrideCentre=centre;clearStrideUntil=now+.12f;clearStrideScale=scale;
            return true;
        }

        // A horizontal sweep starts at the old elevation. Check the real,
        // rate-limited diagonal as well, including the final torso position.
        bool PlaceGroundStride(Vector3 at,Vector3 velocity,float dt,float floor,out Vector3 next){
            next=at+velocity*dt;
            float vertical=armed&&!arena?Mathf.Max(2.3f,velocity.magnitude*1.12f):2.3f;
            next.y=Mathf.MoveTowards(next.y,floor,dt*vertical);
            if(!armed||arena||Swimming||patrolBike||armor||lowCollider||
               LocalFloorStep||OnFlightOrLanding(at)||!guide||!guide.Teams||
               !guide.StrategicView.Managed)return true;
            var travel=next-at;
            float distance=travel.magnitude;
            if(distance<.00001f)return true;
            float s=ActorScale;
            if(OutsideTerrain(at,next,travel,distance,s))return true;
            if(ledger!=null)ledger.closeStrides++;
            var a=at+Vector3.up*(.62f*s);
            var b=at+Vector3.up*(1.70f*s);
            float r=.072f*s;
            int n=Physics.CapsuleCastNonAlloc(a,b,r,travel/distance,sweep,distance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool blocked=n==sweep.Length;
            for(int i=0;!blocked&&i<n;i++){
                var c=sweep[i].collider;
                if(c!=patrolCollider&&LowSolid(c))blocked=true;
            }
            if(!blocked){
                int hits=Physics.OverlapCapsuleNonAlloc(a+travel,b+travel,r,walkBox,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                blocked=hits==walkBox.Length;
                for(int i=0;!blocked&&i<hits;i++){
                    var c=walkBox[i];
                    if(c!=patrolCollider&&LowSolid(c))blocked=true;
                }
            }
            if(blocked&&ledger!=null)ledger.edgeDenials++;
            return !blocked;
        }
        // Test-only profile from the actual start pose, before any recovery
        // attempt. Each height is a vertical offset in metres. A negative
        // value means no free sample up to the existing vault limit.
        internal string TrialClearance(Vector3 at,Collider contact){
            if(!contact)return "-";
            float s=ActorScale,bodyFree=-1,torsoFree=-1;
            for(int i=0;i<=39;i++){
                float y=i*.04f*s;
                var p=at+Vector3.up*y;
                if(bodyFree<0&&HurdleRoom(p,s))bodyFree=y;
                if(torsoFree<0&&ClearTorso(p,s))torsoFree=y;
                if(bodyFree>=0&&torsoFree>=0)break;
            }
            var tr=contact.transform;
            bool inside=Physics.ComputePenetration(patrolCollider,at,body.rotation,contact,tr.position,
                tr.rotation,out var push,out float depth);
            if(!inside){push=Vector3.zero;depth=0;}
            probeCapWhy=null;probeCapV=probeCapI=probeCapResolved=0;
            probeCapTested=probeCapNear=probeCapDisputed=probeCapLater=0;probeCapClosest=default;
            bool open=LeadingCap(at,s,s*.90f);
            return $"scale={s:F3} active={inside} push={push:F3} penetration={depth:F4} torsoFree={torsoFree:F3} shellFree={bodyFree:F3} headOpen={open} {HeadReport()}";
        }
    }
}
