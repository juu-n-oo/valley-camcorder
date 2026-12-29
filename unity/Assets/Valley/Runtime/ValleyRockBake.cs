using System.Collections;
using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // Rebuilding a river stone batch was responsible for 15-25 ms on
        // the main thread during vehicle contact. The live collider stays
        // paired with its visible shell until both can be swapped at once.
        // Small obstacles, timber, wall panels and moving bodies still take
        // the immediate path, as do all health, damage and impulse updates.
        static readonly bool syncRocks=System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),"--sync-rocks")>=0;

        struct StoneBake:IJob
        {
            internal EntityId id;
            internal MeshColliderCookingOptions options;
            internal bool skip;
            public void Execute(){if(!skip)Physics.BakeMesh(id,false,options);}
        }
        // Exercise the real scheduling path during level load. Use a
        // private copy so that a shared scenery collider can never be
        // cooked concurrently with another user of the same asset.
        void PrimeStoneJob(Mesh example)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--skip-stone-prime")>=0)return;
            var started=Time.realtimeSinceStartupAsDouble;
            Mesh primer=null;
            double clipped=started,scheduled=started;
            try{
                if(example){
                    // Start the same sliced enumerator and create its private
                    // output. Never publish the temporary cut to the scene.
                    var centre=transform.TransformPoint(example.vertices[example.triangles[0]]);
                    stoneCut.until=double.MaxValue;
                    var sample=stoneCut.Run(example,transform,new Bounds(centre,Vector3.one*.065f),false,true);
                    while(sample.MoveNext()){}
                    primer=stoneCut.output;
                    stoneCut.output=null;
                    if(!primer||primer.vertexCount<3||primer.subMeshCount==0||primer.GetIndexCount(0)<3){
                        if(primer)Destroy(primer);
                        primer=Instantiate(example);
                    }
                }
                clipped=Time.realtimeSinceStartupAsDouble;
                var job=new StoneBake{id=primer?primer.GetEntityId():default,skip=!primer,
                      options=MeshColliderCookingOptions.CookForFasterSimulation|
                          MeshColliderCookingOptions.EnableMeshCleaning|
                          MeshColliderCookingOptions.WeldColocatedVertices|
                          MeshColliderCookingOptions.UseFastMidphase};
                var handle=job.Schedule();
                JobHandle.ScheduleBatchedJobs();
                scheduled=Time.realtimeSinceStartupAsDouble;
                handle.Complete();
            }finally{
                stoneCut.until=0;
                if(primer)Destroy(primer);
            }
            if(FieldTrace.Timing)Debug.Log($"STONE-PRIME cutMs={(clipped-started)*1000:F2} scheduleMs={(scheduled-clipped)*1000:F2} joinMs={(Time.realtimeSinceStartupAsDouble-scheduled)*1000:F2} frame={Time.frameCount} source={(example?example.name:"none")} ms={1000*(Time.realtimeSinceStartupAsDouble-started):F2}");
#endif
        }

        struct StoneHit
        {
            internal MeshCollider solid;
            internal Bounds hole;
            internal Vector3 at,dir;
            internal int frame;
        }
        readonly Queue<StoneHit> stoneHits=new();
        readonly TileCut stoneCut=new();
        StoneHit activeStone;
        JobHandle stoneJob;
        Mesh sourceStone,pendingStone;
        bool cooking;
        IEnumerator clipping;
        int scheduledAt,trianglesBefore;

        void EnqueueStone(MeshCollider solid,Bounds hole,Vector3 at,Vector3 dir){
            // Repeated contact from a stationary bumper during an in-flight
            // cut must not consume the frame budget again at the same point.
            if(activeStone.solid==solid&&(activeStone.at-at).sqrMagnitude<.0004f)return;
            foreach(var item in stoneHits)
                if(item.solid==solid&&(item.at-at).sqrMagnitude<.0004f)return;
            stoneHits.Enqueue(new StoneHit{solid=solid,at=at,hole=hole,dir=dir,frame=Time.frameCount});
        }
        void ReleaseRockBake(){
            if(cooking){stoneJob.Complete();cooking=false;}
            if(pendingStone)Destroy(pendingStone);
            clipping=null;
            stoneHits.Clear();
        }
        bool StoneCurrent=>activeStone.solid&&activeStone.solid.enabled&&
            activeStone.solid.gameObject.activeInHierarchy&&sourceStone&&
            activeStone.solid.sharedMesh==sourceStone;
        void TrimStones(){
            if(!cooking&&clipping==null&&stoneHits.Count==0)return;
            using var step=new FieldTrace.Measurement("Map.rocks");
            if(cooking){
                if(!stoneJob.IsCompleted)return;
                using var completed=new FieldTrace.Measurement("Map.stoneComplete");
                stoneJob.Complete();
                cooking=false;
                FinishStone();
                return;
            }
            stoneCut.until=Time.realtimeSinceStartupAsDouble+.00145;
            do{
                if(clipping==null){
                    activeStone=stoneHits.Dequeue();
                    if(!activeStone.solid||!activeStone.solid.enabled){activeStone=default;continue;}
                    sourceStone=activeStone.solid.sharedMesh;
                    if(!StoneCurrent){activeStone=default;continue;}
                    trianglesBefore=(int)sourceStone.GetIndexCount(0)/3;
                    clipping=stoneCut.Run(sourceStone,activeStone.solid.transform,activeStone.hole,false,true);
                }
                using(new FieldTrace.Measurement("Map.stoneClip")){
                    if(StoneCurrent&&clipping.MoveNext())return;
                }
                clipping=null;
                pendingStone=stoneCut.output;
                stoneCut.output=null;
                if(!pendingStone){activeStone=default;sourceStone=null;continue;}
                scheduledAt=Time.frameCount;
                if(pendingStone.vertexCount==0||!StoneCurrent){
                    FinishStone();return;
                }
                // Bake only a fresh, unreferenced mesh. Never submit a second
                // job for it, edit it or destroy it before completion.
                using var schedule=new FieldTrace.Measurement("Map.stoneSchedule");
                stoneJob=new StoneBake{id=pendingStone.GetEntityId(),
                    options=activeStone.solid.cookingOptions}.Schedule();
                cooking=true;
                JobHandle.ScheduleBatchedJobs();
                return;
            }while(stoneHits.Count>0&&Time.realtimeSinceStartupAsDouble<stoneCut.until);
        }
        void FinishStone(){
            var c=activeStone.solid;
            if(StoneCurrent){
                var start=Time.realtimeSinceStartupAsDouble;
                var direct=c.GetComponent<MeshFilter>();
                damagedTiles.Add(pendingStone);
                CommitStone(c,direct,sourceStone,pendingStone);
                double ms=1000*(Time.realtimeSinceStartupAsDouble-start);
                if(FieldTrace.Timing)FieldTrace.Record($"ROCK-COOK frame={Time.frameCount} tile={c.name} triangles={trianglesBefore} wait={scheduledAt-activeStone.frame} bake={Time.frameCount-scheduledAt} applyMs={ms:F2} queued={stoneHits.Count}");
                OpenFinish(c,direct,activeStone.hole,activeStone.at,activeStone.dir);
            }else if(pendingStone)Destroy(pendingStone);
            pendingStone=sourceStone=null;activeStone=default;
        }
        internal IEnumerator CheckRockQueue(System.Action<string,Vector3,Vector3> photo)
        {
            bool isolated=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--time-stones")>=0;
            var candidates=new List<MeshCollider>();
            foreach(var c in FindObjectsByType<MeshCollider>(FindObjectsInactive.Exclude)){
                if(!c.enabled||c.attachedRigidbody||c.convex||!SceneryContact(c))continue;
                var m=c.sharedMesh;
                if(!m||!m.isReadable||m.subMeshCount!=1||m.vertexCount<4096)continue;
                if(!c.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh!=m)continue;
                candidates.Add(c);
            }
            candidates.Sort((a,b)=>b.sharedMesh.vertexCount.CompareTo(a.sharedMesh.vertexCount));
            int checkedTiles=0,failed=0;
            Debug.Log($"STONE-CHECK candidates={candidates.Count} sync={syncRocks}");
            foreach(var c in candidates){
                if(checkedTiles==9)break;
                if(!c||!c.enabled||c.name!="Granite cover")continue;
                var source=c.sharedMesh;
                var indices=source.triangles;var v=source.vertices;
                int n=indices.Length/3;
                float best=0;
                Vector3 at=default,normal=Vector3.up;
                for(int j=0;j<indices.Length;j+=3){
                    var a=v[indices[j]];var b=v[indices[j+1]];var d=v[indices[j+2]];
                    var face=Vector3.Cross(b-a,d-a);
                    if(face.sqrMagnitude<=best||Mathf.Abs(face.normalized.y)>.72f)continue;
                    best=face.sqrMagnitude;
                    at=c.transform.TransformPoint((a+b+d)/3);
                    normal=c.transform.TransformDirection(face.normalized);
                }
                if(best<=0)continue;
                int k=checkedTiles++;
                var from=at+normal*2.82f+Vector3.up*.78f;
                if(!isolated)photo($"Granite-{k:D2}-in",from,at);
                else for(int i=0;i<5;i++)yield return null;
                var time=Time.realtimeSinceStartupAsDouble;
                var hole=new Bounds(at+Vector3.up*.23f,new Vector3(1.68f,1.91f,1.68f));
                bool pending=false;
                // Simulate a vehicle pushing the same region again and then
                // moving along the face before a previous cook is finished.
                var drift=Vector3.Cross(normal,Vector3.up).normalized*1.10f;
                BreachImpact(c,at,-normal,6);
                BreachImpact(c,at,-normal,6);
                BreachImpact(c,at+drift,-normal,6);
                double direct=(Time.realtimeSinceStartupAsDouble-time)*1000;
                double wall=time,peak=0;
                int longFrame=-1;
                float worst=0;
                int delay=0;
                do{
                    yield return null;
                    double next=Time.realtimeSinceStartupAsDouble;
                    if(next-wall>peak){peak=next-wall;longFrame=Time.frameCount;}
                    wall=next;
                    pending=cooking||clipping!=null||stoneHits.Count!=0;
                    worst=Mathf.Max(worst,Time.unscaledDeltaTime);
                    if(c.enabled&&c.GetComponent<MeshFilter>().sharedMesh!=c.sharedMesh)failed++;
                }while(pending&&++delay<240);
                // Replay the cuts on the original mesh, outside the timing sample.
                var result=c.GetComponent<MeshFilter>().sharedMesh;
                var expected=CutMesh(source,c.transform,hole);
                if(!expected){failed++;Debug.LogError("STONE-CHECK missing reference "+k);continue;}
                if(syncRocks&&expected.vertexCount>0){
                    var repeat=CutMesh(expected,c.transform,hole);
                    if(repeat)expected=repeat;
                }
                if(expected.vertexCount>0){
                    var shifted=hole;shifted.center+=drift;
                    var more=CutMesh(expected,c.transform,shifted);
                    if(more)expected=more;
                }
                bool ok=!pending&&result&&expected&&result.vertexCount==expected.vertexCount&&
                    (result.vertexCount==0?!c.enabled:c.enabled&&c.sharedMesh==result&&
                    result.GetIndexCount(0)==expected.GetIndexCount(0));
                if(ok){
                    var actual=result.vertices;var target=expected.vertices;
                    for(int j=0;j<actual.Length;j++)if((actual[j]-target[j]).sqrMagnitude>1e-10f){ok=false;break;}
                    if(actual.Length>0){
                        var faceA=result.triangles;var faceB=expected.triangles;
                        for(int j=0;j<faceA.Length;j++)if(faceA[j]!=faceB[j]){ok=false;break;}
                    }
                }
                if(!ok)failed++;
                Debug.Log($"STONE-CASE index={k} triangles={n} vertices={result.vertexCount}/{expected.vertexCount} submitMs={direct:F3} wait={delay} longestDt={worst:F4} exact={ok} at={at:F2}");
                if(!isolated)photo($"Granite-{k:D2}-out",from,at);
                else Debug.Log($"STONE-WALL index={k} maxMs={peak*1000:F2} frame={longFrame} durationMs={(wall-time)*1000:F2}");
            }
            Debug.Log($"STONE-RESULT checked={checkedTiles} failed={failed}");
            Application.Quit(checkedTiles>=3&&failed==0?0:1);
        }

        void CommitStone(MeshCollider solid,MeshFilter direct,Mesh old,Mesh cut){
            using var swap=new FieldTrace.Measurement("Map.rebake");
            if(cut.vertexCount==0)solid.enabled=false;else solid.sharedMesh=cut;
            if(direct&&direct.sharedMesh==old)direct.sharedMesh=cut;
            if(damagedTiles.Remove(old))Destroy(old);
        }
    }
}
