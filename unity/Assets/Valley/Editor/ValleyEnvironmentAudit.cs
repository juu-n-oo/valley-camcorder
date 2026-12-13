using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ValleyCamcorder.Editor
{
    [InitializeOnLoad]
    public sealed class ValleyEnvironmentAudit : EditorWindow
    {
        [Serializable] sealed class Finding
        {
            public string path, problem, likelyCause;
            public Vector3 position;
            public float differenceMetres;
        }

        [Serializable] sealed class Report
        {
            public int channelSamples, missingWater, blockedBed, missingBed;
            public int poolBedSamples, exposedSand, shallows, deepWater, missingPoolBed;
            public int wetProbes, dryProbes, falseDry, falseWet, wrongLevel;
            public int trees, treesWithTerrainContact, terrainMeshesWithCollision, bicycleWheels;
            public int treesOnVisualTerrain, treesWithoutSurface, outerTrees, outerMissing, outerOffSurface;
            public int riverStone, slopeStone, unclassifiedStone;
            public int rocks, rocksGrounded, rocksOnOtherStone, rocksWithoutSurface, rockCandidates;
            public int[] outerTreesPerBand=new int[3];
            public List<Finding> findings=new();
        }

        Report report;
        Vector2 scroll;
        static ValleyEnvironmentAudit()
        {
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"--valley-environment-audit");
            if(index<0 || index+1>=args.Length)return;
            bool written=false;
            EditorApplication.update+=()=>{
                if(written || !EditorApplication.isPlaying || Time.frameCount<3)return;
                var world=UnityEngine.Object.FindAnyObjectByType<ValleyWorld>();
                if(!world || world.Map==null)return;
                written=true;
                var result=Inspect(world);
                Directory.CreateDirectory(args[index+1]);
                File.WriteAllText(Path.Combine(args[index+1],"environment-audit.json"),JsonUtility.ToJson(result,true));
            };
        }

        [MenuItem("Valley/Environment/Inspect live scene")]
        static void Open()=>GetWindow<ValleyEnvironmentAudit>("Valley environment");

        void OnGUI()
        {
            var world=UnityEngine.Object.FindAnyObjectByType<ValleyWorld>();
            if(!EditorApplication.isPlaying || !world || world.Map==null)
            {
                EditorGUILayout.HelpBox("화양계곡 장면을 재생하면 배치된 지형과 물체를 검사할 수 있습니다.",MessageType.Info);
                return;
            }
            if(GUILayout.Button("현재 장면 검사"))report=Inspect(world);
            if(report==null)return;
            GUILayout.Label($"수목 접지 비교 {report.treesWithTerrainContact}/{report.trees} · 지형 충돌 {report.terrainMeshesWithCollision} · 바퀴 {report.bicycleWheels}");
            GUILayout.Label($"외곽 수목 {report.outerTrees} · 지표 누락 {report.outerMissing} · 높이 편차 {report.outerOffSurface}");
            GUILayout.Label($"자연 암석 {report.rocks} · 지면 지지 {report.rocksGrounded} · 암석 지지 {report.rocksOnOtherStone} · 확인 필요 {report.rockCandidates}");
            GUILayout.Label($"확인할 위치 {report.findings.Count}");
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var issue in report.findings)
            {
                if(GUILayout.Button($"{issue.problem}  {issue.differenceMetres:F2} m  {issue.path}"))
                {
                    var view=SceneView.lastActiveSceneView;
                    if(view)view.LookAt(issue.position,view.rotation,5);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        static Report Inspect(ValleyWorld world)
        {
            var result=new Report();
            var terrain=world.transform.Find("Terrain");
            if(!terrain)return result;
            void Flag(Transform owner,Vector3 position,string problem,string cause,float gap=0)
            {
                result.findings.Add(new Finding{path=AnimationUtility.CalculateTransformPath(owner,null),
                    position=position,problem=problem,likelyCause=cause,differenceMetres=gap});
            }
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.TryGetComponent<MeshCollider>(out var collider))continue;
                result.terrainMeshesWithCollision++;
                if(filter.sharedMesh!=collider.sharedMesh)
                    Flag(filter.transform,filter.transform.position,"지면과 충돌 메시 불일치","지형 갱신 후 이전 충돌 메시가 남았는지 확인");
            }
            var ground=new ValleyGroundSurface();
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())ground.Add(filter);
            var water=new ValleyGroundSurface();
            var river=world.transform.Find("River and waterfall");
            if(river)foreach(var filter in river.GetComponentsInChildren<MeshFilter>())water.Add(filter);
            var horizon=world.transform.Find("Scenery beyond the walkable boundary");
            if(horizon)foreach(var filter in horizon.GetComponentsInChildren<MeshFilter>())
                if(filter.name=="River continuation")water.Add(filter);
            // Probe both sides independently of the manifest, directly from the ribbon vertices.
            if(horizon)foreach(var filter in horizon.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;
                if(!mesh||mesh.name!="Downstream channel traced from the extended reference")continue;
                var vertices=mesh.vertices;
                const int lanes=9;
                for(int i=0;i+lanes<=vertices.Length;i+=lanes)
                {
                    var mid=filter.transform.TransformPoint(vertices[i+4]);
                    if(mid.z> -500)continue;
                    for(int side=-1;side<=1;side+=2)
                    {
                        var edge=filter.transform.TransformPoint(vertices[i+4+side*4]);
                        var inside=Vector3.Lerp(mid,edge,.93f);
                        var outside=edge+(edge-mid).normalized*.35f;
                        result.wetProbes++;
                        if(!world.Map.RiverAbove(inside-Vector3.up*.02f))result.falseDry++;
                        float delta=world.Map.WaterLevel(inside)-inside.y;
                        if(Mathf.Abs(delta)>.005f&&++result.wrongLevel<=5)
                            Flag(filter.transform,inside,"수위 편차","연장 수면의 삼각형 경계 확인",delta);
                        if(world.Map.RiverAbove(inside+Vector3.up*.02f))result.falseWet++;
                        result.dryProbes++;
                        if(water.Sample(outside,out _))continue;
                        result.dryProbes++;
                        if(world.Map.RiverAbove(outside-Vector3.up*.2f))result.falseWet++;
                    }
                }
                if(result.falseDry+result.falseWet+result.wrongLevel>0)
                    Flag(filter.transform,filter.transform.position,"수면과 물 판정 불일치","양안의 수위와 수중 판정을 비교");
            }
            var banks=world.Map.river;
            for(int i=1;i<banks.Length;i++)
            {
                var a=banks[i-1];var b=banks[i];
                if(b.z<0||b.z>banks[^1].z-30)continue;
                int steps=Mathf.CeilToInt(b.z-a.z);
                for(int j=0;j<steps;j++)
                {
                    float t=j/(float)steps;
                    var pos=new Vector3(Mathf.Lerp(a.left+a.right,b.left+b.right,t)*.5f,0,-Mathf.Lerp(a.z,b.z,t));
                    if(b.z>325&&b.z<=385)
                    {
                        for(int k=1;k<20;k++)
                        {
                            float x=Mathf.Lerp(Mathf.Lerp(a.left,b.left,t),Mathf.Lerp(a.right,b.right,t),k/20f);
                            var probe=new Vector3(x,0,pos.z);
                            result.poolBedSamples++;
                            if(!ground.Sample(probe,out var y)){result.missingPoolBed++;continue;}
                            float depth=world.Map.WaterLevel(probe)-y;
                            if(depth<=0)result.exposedSand++;
                            else if(depth<=.6f)result.shallows++;
                            else result.deepWater++;
                        }
                    }
                    result.channelSamples++;
                    if(!water.Sample(pos,out var level))
                    {
                        if(++result.missingWater<=5)Flag(terrain,pos,"수면 없음","하천 메시 범위 확인");
                        level=world.Map.WaterLevel(pos);
                    }
                    if(!ground.Sample(pos,out var bed))
                    {
                        if(++result.missingBed<=5)Flag(terrain,pos,"하상 없음","지형 타일 범위 확인");
                    }
                    else if(bed>=level-.04f && ++result.blockedBed<=5)
                        Flag(terrain,pos,"물길 단절","중심선의 수심이 4cm 이하",bed-level);
                }
            }
            var ridge=new ValleyGroundSurface();
            var ridgeTransform=world.transform.Find("Scenery beyond the walkable boundary/Interlocking ridges");
            if(ridgeTransform)ridge.Add(ridgeTransform.GetComponent<MeshFilter>());
            foreach(var tree in world.SurroundingTrees)
            {
                var point=new Vector3(tree.x,tree.y,-tree.z);
                float radius=new Vector2((point.x+110)/555,(point.z+90)/669).magnitude;
                result.outerTreesPerBand[radius<1.5f?0:radius<2.2f?1:2]++;
                result.outerTrees++;
                if(!ridge.Sample(point,out float y))result.outerMissing++;
                else if(Mathf.Abs(y-point.y)>.28f)result.outerOffSurface++;
            }
            var scenery=world.transform.Find("Forest and riverbanks");
            if(scenery)foreach(var stone in ValleyRockAudit.Inspect(scenery,ground))
            {
                result.rocks++;
                if(stone.habitat==2)result.riverStone++;
                else if(stone.habitat==-2)result.slopeStone++;
                else result.unclassifiedStone++;
                if(float.IsInfinity(stone.groundGap))result.rocksWithoutSurface++;
                if(stone.groundGap<=.12f)result.rocksGrounded++;
                else if(stone.supported)result.rocksOnOtherStone++;
                else
                {
                    result.rockCandidates++;
                    result.findings.Add(new Finding{path=stone.tile,position=stone.bounds.center,
                        problem="암석 지지면 확인",likelyCause="지표 또는 접지된 인접 암석과 간격",differenceMetres=stone.groundGap});
                }
            }
            var hits=new RaycastHit[48];
            foreach(var tree in world.Map.forestTrees)
            {
                result.trees++;
                var root=new Vector3(tree.x,tree.y,-tree.z);
                int count=Physics.RaycastNonAlloc(root+Vector3.up*10,Vector3.down,hits,20,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float gap=float.PositiveInfinity;
                for(int i=0;i<count;i++)
                {
                    if(!hits[i].transform.IsChildOf(terrain))continue;
                    float delta=root.y-hits[i].point.y;
                    if(Mathf.Abs(delta)<Mathf.Abs(gap))gap=delta;
                }
                if(float.IsInfinity(gap))
                {
                    if(!ground.Sample(root,out var height) && !ridge.Sample(root,out height))
                    {
                        result.treesWithoutSurface++;
                        Flag(world.transform,root,"수목 지표 없음","지형 메시 범위 밖");
                        continue;
                    }
                    gap=root.y-height;
                    result.treesOnVisualTerrain++;
                }
                result.treesWithTerrainContact++;
                if(Mathf.Abs(gap)>.28f)Flag(world.transform,root,gap>0?"수목 뿌리 부유 후보":"수목 뿌리 매몰 후보","수목 배치 높이와 현재 지형 삼각형 비교",gap);
            }
            var bicycle=UnityEngine.Object.FindAnyObjectByType<ValleyBicycle>();
            if(bicycle)for(int i=0;i<2;i++)
            {
                var wheel=bicycle.wheels[i];
                if(!wheel.GetGroundHit(out var hit))continue;
                result.bicycleWheels++;
                wheel.GetWorldPose(out var hub,out _);
                float gap=Vector3.Dot(hub-hit.point,hit.normal)-wheel.radius;
                if(Mathf.Abs(gap)>.04f)Flag(wheel.transform,hub,"자전거 접지 편차","접지 법선에서 허브까지 거리와 타이어 반경 비교",gap);
            }
            foreach(var part in UnityEngine.Object.FindObjectsByType<ValleyFixture>())
            {
                if(!part.name.StartsWith("Starex mirror",StringComparison.Ordinal) &&
                   !part.name.StartsWith("Starex glass front",StringComparison.Ordinal))continue;
                var parent=part.transform.parent.GetComponentInParent<ValleyFixture>();
                if(!parent || parent.kind!="carDoor")
                    Flag(part.transform,part.transform.position,"문 부품 계층 확인","움직이는 차문 아래에 부품이 있는지 확인");
            }
            return result;
        }
    }
}
