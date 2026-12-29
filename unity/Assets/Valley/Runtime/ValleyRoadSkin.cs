using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // Layer 27 contains non-contact hitscan surfaces (detailed tyre
        // treads, brake cables and the mounted rider). Keep these precise
        // for weapons. Moving the entire pedestrian capsule over every
        // triangle of an adjacent tread can stall a squad in a crowded bay.
        const int FineHits=1<<27;
        const int RoadSolids=Physics.DefaultRaycastLayers&~FineHits;
        static readonly bool useRoadSkin=!HasLaneFlag("--legacy-road-sweeps");
        static readonly bool reviewSkin=HasLaneFlag("--check-road-sweeps");
        static int roadQueries,roadCoarse,roadBlocks,roadEscapes,roadSaturated,roadTests,roadUnsafe,roadExtra;
        static double skinSeconds;
        static RaycastHit[] rawSweep;
        readonly Collider[] skinOverlaps=new Collider[64];

        static void FinishRoadTests(){
            if(roadQueries==0&&!reviewSkin)return;
            Debug.Log($"ROAD-QUERY active={useRoadSkin} checks={roadQueries} near={roadCoarse} blocks={roadBlocks} separated={roadEscapes} crowded={roadSaturated} compared={roadTests} missed={roadUnsafe} margin={roadExtra} ms={skinSeconds*1000:F2}");
        }

        // Called only after the usual solid sweep has accepted the path.
        // An axis-aligned box encloses the union, including a climb or descent.
        // For nearby bikes, cover the same volume with overlapping capsules.
        // The largest gap between samples is 100 mm. A 153 mm radius at
        // half-gap therefore needs at most 8 mm extra, including at the ends.
        bool RoadSkinClear(Vector3 lower,Vector3 upper,float radius,Vector3 dir,float length,ValleyBicycle own=null){
            bool measured=MeasurePatrol||reviewSkin;
            double stamp=measured?Time.realtimeSinceStartupAsDouble:0;
            if(measured)roadQueries++;
            var travel=dir*length;
            float half=(upper.y-lower.y)*.5f;
            var centre=(lower+upper+travel)*.5f;
            var size=new Vector3(Mathf.Abs(travel.x),Mathf.Abs(travel.y),Mathf.Abs(travel.z))*.5f
                +Vector3.up*half+Vector3.one*(radius+.003f);
            int n=Physics.OverlapBoxNonAlloc(centre,size,skinOverlaps,Quaternion.identity,FineHits,QueryTriggerInteraction.Ignore);
            var root=own?own.transform:null;
            bool other=n==skinOverlaps.Length;
            if(!other&&n>0){
                if(!root)other=true;
                else for(int i=0;i<n;i++)if(!skinOverlaps[i].transform.IsChildOf(root)){other=true;break;}
            }
            bool open=true,away=false;
            if(other){
                if(measured)roadCoarse++;
                int steps=Mathf.Max(1,Mathf.CeilToInt(length*10));
                float width=Mathf.Sqrt(radius*radius+travel.sqrMagnitude/(4f*steps*steps))+.0005f;
                for(int i=0;i<=steps&&open;i++){
                    var shift=travel*(i/(float)steps);
                    int hits=Physics.OverlapCapsuleNonAlloc(lower+shift,upper+shift,width,skinOverlaps,FineHits,QueryTriggerInteraction.Ignore);
                    if(hits==skinOverlaps.Length){
                        if(measured)roadSaturated++;
                        open=false;break;
                    }
                    for(int k=0;k<hits;k++){
                        var c=skinOverlaps[k];
                        if(root&&c.transform.IsChildOf(root))continue;
                        // A rider can come to rest against someone already
                        // standing here. Only let them separate horizontally.
                        if(!root&&LeavingCycle(c,lower,dir,radius)){away=true;continue;}
                        open=false;break;
                    }
                }
                if(measured){if(!open)roadBlocks++;else if(away)roadEscapes++;}
            }
            if(measured)skinSeconds+=Time.realtimeSinceStartupAsDouble-stamp;
            if(reviewSkin&&other&&roadTests<600&&dir.sqrMagnitude>.99f){
                rawSweep??=new RaycastHit[128];
                int count=Physics.CapsuleCastNonAlloc(lower,upper,radius,dir,rawSweep,length,FineHits,QueryTriggerInteraction.Ignore);
                bool blocked=count==rawSweep.Length;
                for(int i=0;i<count&&!blocked;i++){
                    var hit=rawSweep[i];
                    if(root&&hit.transform.IsChildOf(root))continue;
                    if(!root&&hit.distance<.001f&&LeavingCycle(hit.collider,lower,dir,radius))continue;
                    blocked=true;
                }
                roadTests++;
                if(blocked&&open&&roadUnsafe++<5)FieldTrace.Record($"ROAD-MISS from={lower:F3} len={length:F3} dir={dir:F3} n={count}");
                if(!blocked&&!open)roadExtra++;
            }
            return open;
        }

        static bool LeavingCycle(Collider c,Vector3 lower,Vector3 dir,float radius){
            var flat=new Vector3(dir.x,0,dir.z);
            var bounds=c.bounds;
            // The rear-most surface, not just the axle, must be behind the
            // departing character. Never allow a crossing toward a wheel.
            var extent=bounds.extents;
            float front=Vector3.Dot(bounds.center-lower,flat)+Mathf.Abs(flat.x)*extent.x+Mathf.Abs(flat.z)*extent.z;
            return front<-.001f&&bounds.SqrDistance(lower)<radius*radius&&c.GetComponentInParent<ValleyBicycle>();
        }
    }
}
