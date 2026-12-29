using System;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyPlayer {
        internal partial class FieldRoute {
            // Steps from both campaigns are stored as contiguous bottom-to-top
            // flights. The nearest flight in plan view can be a different room.
            [NonSerialized] int[] up,down,visits;
            [NonSerialized] float[] claimed;
            [NonSerialized] int climbs,descents,failures,orders;
            internal int Flights=>(steps?.Length??0)/54;
            internal void ResetFlightHistory(){
                if(visits!=null)Array.Clear(visits,0,visits.Length);
                if(claimed!=null)Array.Clear(claimed,0,claimed.Length);
                climbs=descents=failures=orders=0;
            }
            void EnsureLinks(){
                if(up!=null&&up.Length==Flights)return;
                int n=Flights;
                up=new int[n];down=new int[n];claimed=new float[n];visits=new int[n];
                Array.Fill(up,-1);Array.Fill(down,-1);
                for(int i=0;i<n;i++){
                    var a=Tread(i*18);var b=Tread(i*18+17);
                    float cost=float.MaxValue;
                    for(int j=0;j<n;j++){
                        if(i==j)continue;
                        var start=Tread(j*18);
                        if(Mathf.Abs(start.y-b.y)>.42f)continue;
                        // Prefer the immediate upper flight in the same stairwell.
                        // Otherwise accept a short return or a through landing.
                        float gap=Flat(start,b);
                        bool stacked=Flat(start,a)<.4f;
                        if(!stacked&&gap>5.25f)continue;
                        float score=stacked?0:gap+1;
                        if(score>=cost)continue;
                        cost=score;up[i]=j;
                    }
                }
                for(int i=0;i<n;i++)if(up[i]>=0){
                    int j=up[i];
                    if(down[j]<0||Flat(Tread(i*18),Tread(j*18))<Flat(Tread(down[j]*18),Tread(j*18)))down[j]=i;
                }
                static float Flat(Vector3 a,Vector3 b){
                    a.y=b.y;return Vector3.Distance(a,b);
                }
            }
            internal int Landing(int flight,int direction){
                EnsureLinks();
                if(flight<0||flight/18>=Flights)return -1;
                int candidate=(direction>0?up:down)[flight/18];
                return candidate<0?-1:candidate*18+(direction>0?0:17);
            }
            internal float StairCost(int flight){
                EnsureLinks();
                return Mathf.Clamp(claimed[flight/18]-Time.time,0,16);
            }
            internal void ReserveLanding(int flight){
                EnsureLinks();
                claimed[flight/18]=Time.time+16;orders++;
            }
            internal void SawFlight(int last,int direction){
                EnsureLinks();
                if(direction==0){failures++;return;}
                if(direction>0)climbs++;else descents++;
                visits[last/18]++;
            }
            internal void LogFlights(int round){
                EnsureLinks();
                int used=0,linked=0;
                for(int i=0;i<Flights;i++){
                    if(visits[i]!=0)used++;
                    if(up[i]>=0)linked++;
                }
                Debug.Log($"MATCH FLOORS round={round} flights={Flights} linked={linked} sweeps={orders} distinct={used} up={climbs} down={descents} timeout={failures} perFlight={string.Join(",",visits)}");
            }
        }
    }

    public sealed partial class ValleyStrategicView {
        bool ReviewStairs(){
            var f=player.field;
            if(f==null||f.Flights==0){Debug.LogError("MATCH STAIRS no authored flights");return false;}
            int miss=0,links=0,broken=0;
            float error=0;
            for(int k=0;k<f.Flights;k++){
                int next=f.Landing(k*18,1);
                if(next>=0){links++;if(f.Landing(next,-1)!=k*18+17)broken++;}
                for(int j=0;j<18;j++){
                    var p=f.Tread(k*18+j);
                    int count=Physics.RaycastNonAlloc(p+Vector3.up*.48f,Vector3.down,matchFloorHits,1.04f,
                        player.interactionMask,QueryTriggerInteraction.Ignore);
                    float best=float.PositiveInfinity;
                    for(int h=0;h<count;h++){
                        var hit=matchFloorHits[h];
                        if(hit.normal.y<.6f||!hit.collider.TryGetComponent<ValleySurface>(out _))continue;
                        best=Mathf.Min(best,Mathf.Abs(hit.point.y-p.y));
                    }
                    if(best>.21f){
                        if(++miss<=10)Debug.LogWarning($"MATCH STEP miss flight={k} tread={j} floorError={best:F3} at={p}");
                    }else error=Mathf.Max(error,best);
                }
            }
            Debug.Log($"MATCH STAIRS flights={f.Flights} checks={18*f.Flights} pairs={links} broken={broken} miss={miss} maxDy={error:F3}");
            return miss==0&&broken==0;
        }
    }
}
