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
            public int trees, treesWithTerrainContact, terrainMeshesWithCollision, bicycleWheels;
            public int treesOnVisualTerrain, treesWithoutSurface, outerTrees, outerMissing, outerOffSurface;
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
