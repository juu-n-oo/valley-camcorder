using System;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // Opt-in evidence for a single isolated --match-foot-probe. Reserve
        // a fixed set of samples. Format and emit them only after the walk.
        internal sealed class FootWitness {
            struct Sample {
                internal float time,speed,rise,normal,flight;
                internal int stair,fail,paths,hops;
                internal Vector3 at,pin,route,memory;
                internal string phase,bed;
                internal bool rooms,braking,claim;
            }
            readonly Sample[] samples=new Sample[34];
            readonly Mesh source;
            readonly Matrix4x4 basis;
            readonly Vector3 origin;
            readonly float scale;
            int used;
            float next;

            internal FootWitness(ValleyCharacterDemo actor,Vector3 start,Collider touched){
                if(touched is MeshCollider mesh){
                    source=mesh.sharedMesh;basis=mesh.transform.localToWorldMatrix;
                }
                scale=actor.ActorScale;
                origin=start+Vector3.up*(scale*1.79f);
                Add(actor,0);
            }
            internal void Add(ValleyCharacterDemo actor,float time,bool end=false){
                if(!actor||used==samples.Length||(!end&&time<next))return;
                if(end&&used>0&&Mathf.Abs(samples[used-1].time-time)<.001f)return;
                next=(Mathf.Floor(time*2)+1)*.5f;
                Vector3 p=actor.Position;
                bool found=actor.GroundBelow(p+Vector3.up*.28f,.75f,out var floor);
                samples[used++]=new Sample{
                    at=p,pin=actor.RoomAssault?actor.roomMarker:(actor.raidGoal??p),
                    route=actor.routeGoal,memory=actor.lastSeen,
                    time=time,phase=actor.ApproachPhase,speed=actor.patrolVelocity.magnitude,
                    rise=found?floor.point.y-p.y:-10,normal=found?floor.normal.y:-1,
                    bed=found?floor.collider.name:"-",claim=actor.intent,
                    stair=actor.firstStep,fail=actor.failedFoot,paths=actor.path.Count,
                    braking=actor.brakeForDrop,flight=actor.hurdleTime,hops=actor.hops,
                    rooms=actor.RoomAssault
                };
            }
            static string P(Vector3 p)=>FormattableString.Invariant($"{p.x:F6},{p.y:F6},{p.z:F6}");
            internal void Finish(ValleyCharacterDemo actor,float time,Collider touched){
                Add(actor,time,true);
                var output=new StringBuilder(4096);
                void Line(FormattableString value){
                    output.AppendLine(FormattableString.Invariant(value));
                    if(output.Length<8192)return;
                    Debug.Log(output.ToString());output.Clear();
                }
                for(int i=0;i<used;i++){
                    ref var s=ref samples[i];
                    Line($"MATCH FOOT SAMPLE t={s.time:F3} p={P(s.at)} goal={P(s.pin)} seen={P(s.memory)} path={P(s.route)} n={s.paths} phase={s.phase} rooms={s.rooms} stair={s.stair} speed={s.speed:F2} bed={s.bed.Replace(' ','_')} dy={s.rise:F3} normalY={s.normal:F3} brake={s.braking} pickup={s.claim} jump={s.flight:F3} hops={s.hops} fail={s.fail}");
                }
                if(touched is MeshCollider wall&&wall&&source&&wall.sharedMesh==source&&source.isReadable&&
                   source.subMeshCount==1&&source.GetTopology(0)==MeshTopology.Triangles){
                    // Include the near surfaces of the initial contact in
                    // cap-relative world metres. Do not touch the collision mesh.
                    source.GetVertices(capVertices);source.GetTriangles(capIndices,0);
                    float width=scale*.285f+.015f;
                    float lo=-1.41f*scale-width,hi=2.2f*scale+width;
                    int near=0,listed=0;
                    Vector3 Point(int index)=>basis.MultiplyPoint3x4(capVertices[capIndices[index]])-origin;
                    for(int k=0;k+2<capIndices.Count;k+=3){
                        var a=Point(k);var b=Point(k+1);var c=Point(k+2);
                        if(a.x>width&&b.x>width&&c.x>width||a.x< -width&&b.x< -width&&c.x< -width||
                           a.z>width&&b.z>width&&c.z>width||a.z< -width&&b.z< -width&&c.z< -width||
                           a.y<lo&&b.y<lo&&c.y<lo||a.y>hi&&b.y>hi&&c.y>hi)continue;
                        near++;
                        if(listed>=96)continue;
                        Line($"MATCH FOOT FACE index={k/3} a={P(a)} b={P(b)} c={P(c)}");
                        listed++;
                    }
                    Line($"MATCH FOOT COLUMN centre={P(origin)} scale={scale:F6} near={near} listed={listed} truncated={near>listed} vertices={capVertices.Count} indices={capIndices.Count}");
                }
                if(output.Length>0)Debug.Log(output.ToString());
            }
        }
    }
}