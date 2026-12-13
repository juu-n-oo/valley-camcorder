using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    [Serializable]
    public sealed class ValleyManifest
    {
        [Serializable] public sealed class Cut { public float x, z, nx, nz, side, minZ; }
        [Serializable] public sealed class RiverBank { public float z, left, right; }
        [Serializable] public sealed class Weir { public float x, crest, toe, left, right, lower, skew; }
        [Serializable] public sealed class Landmark { public string id, name; public float[] at; public float yaw; }
        [Serializable] public sealed class Box
        {
            public float[] at, size;
            public float yaw, stair;
            public string bank;
            public int owner;
        }
        [Serializable] public sealed class Part
        {
            public string kind, label;
            public int[] meshes;
            public float[] matrix, closed, grip, size, travel, useSize;
            public bool open, locked, portable, small, on;
            public float swing, slide, pitch, roll, mass, hp;
            public int motionDriver=-1;
            public float[] motionRange;
            public int parent, car, door, pane;
        }
        [Serializable] public sealed class Draw { public int mesh; public float[] matrix; }
        [Serializable] public sealed class Toy { public Draw[] parts, glass; public int[] cars; }
        [Serializable] public sealed class BicyclePart { public string key,kind,parent; public float[] at; public float hp; public int[] meshes; }
        [Serializable] public sealed class Bicycle { public float[] at; public float yaw; public BicyclePart[] parts; }
        [Serializable] public sealed class Target { public float[] at; public float yaw, radius, travel; }

        [Serializable] public sealed class Tree {public float x,y,z,height,angle,width;public int variant;}
        [Serializable] public sealed class ForestGeometry {public int[] near,far;}
        public Tree[] forestTrees;public ForestGeometry[] forestModels;
        [Serializable] public sealed class Landscape {public string reference;public int trees,verges,brokenPavers;}
        public Landscape landscape;
        public Bicycle bicycle;
        public int format, sleeve;
        public int[] solids, water, glass, stone, trunks;
        public float[] spawn, rangeSpawn, rangeBounds, fieldBounds;
        public Cut[] limits;
        public RiverBank[] river;
        public Weir weir;
        public Landmark[] landmarks;
        public Part[] objects;
        public Box[] boxes;
        public Toy launcher;
        public Target[] rangeTargets;
        public int[] targetFaces;

        public static Vector3 Point(float[] point) => new(point[0], point[1], -point[2]);
        public static Vector3 Size(float[] size) => new(size[0],size[1],size[2]);
        public static Quaternion Turn(float yaw) => Quaternion.Euler(0, -yaw*Mathf.Rad2Deg, 0);

        public static void ApplyMatrix(Transform target, float[] matrix)
        {
            var right = new Vector3(matrix[0],matrix[1],-matrix[2]);
            var up = new Vector3(matrix[4],matrix[5],-matrix[6]);
            var forward = new Vector3(-matrix[8],-matrix[9],matrix[10]);
            var hand = Mathf.Sign(Vector3.Dot(Vector3.Cross(up,forward),right));
            target.localPosition = new Vector3(matrix[12],matrix[13],-matrix[14]);
            target.localRotation = Quaternion.LookRotation(forward.normalized,up.normalized);
            target.localScale = new Vector3(hand*right.magnitude,up.magnitude,forward.magnitude);
        }

        [NonSerialized] internal ValleyStrategicLayout StrategicBounds;

        public bool InRange(Vector3 at) => Contains(rangeBounds, at.x, -at.z);

        public bool Walkable(Vector3 at)
        {
            var x = at.x;
            var z = -at.z;
            if (Contains(rangeBounds,x,z)) return true;
            if(StrategicBounds!=null)return StrategicBounds.Contains(at);
            if (!Contains(fieldBounds,x,z)) return false;
            foreach (var cut in limits)
                if (z >= cut.minZ && cut.side*((z-cut.z)*cut.nx-(x-cut.x)*cut.nz)>.13f) return false;
            return true;
        }

        public bool Explorable(Vector3 at)
        {
            var x=at.x;var z=-at.z;const float pad=100;
            return InRange(at) || x>=fieldBounds[0]-pad&&x<=fieldBounds[1]+pad&&z>=fieldBounds[2]-pad&&z<=fieldBounds[3]+pad;
        }

        static bool Contains(float[] bounds, float x, float z) =>
            x >= bounds[0] && x <= bounds[1] && z >= bounds[2] && z <= bounds[3];

        // The continuation bends and drops below the original weir datum.
        // Index its rendered triangles once, including both changing bank edges.
        [NonSerialized] internal ValleyGroundSurface continuation;
        [NonSerialized] internal float continuationJoin;
        public float WaterLevel(Vector3 at)
        {
            if(continuation!=null&&at.z<=continuationJoin&&continuation.Sample(at,out float level,.00012f))return level;
            float station = -at.z-(at.x-weir.x)*weir.skew;
            return Mathf.Lerp(weir.lower,0,Mathf.InverseLerp(weir.toe,weir.crest,station));
        }

        public bool RiverAbove(Vector3 at)
        {
            var z=-at.z;
            if(continuation!=null&&at.z<=continuationJoin)
                return continuation.Sample(at,out float level,.00012f)&&at.y<level;
            if (z < river[0].z || z > river[^1].z || at.y >= WaterLevel(at)) return false;
            int i = Mathf.Clamp(Mathf.FloorToInt((z-river[0].z)/(river[1].z-river[0].z)),0,river.Length-2);
            var a=river[i];
            var b=river[i+1];
            var t=Mathf.InverseLerp(a.z,b.z,z);
            return at.x > Mathf.Lerp(a.left,b.left,t) && at.x < Mathf.Lerp(a.right,b.right,t);
        }

        public Vector3 FallPoint(Vector3 listener)
        {
            var x=Mathf.Clamp(listener.x,weir.left,weir.right);
            return new Vector3(x,(weir.toe-weir.crest)*.23f,-(weir.crest+(x-weir.x)*weir.skew));
        }
    }

    public sealed class ValleyWorld : MonoBehaviour
    {
        public TextAsset manifest;
        [NonSerialized] public ValleyManifest Map;
        Material originalSky, summerSky;
        Mesh measuredRelief,extendedRiver;
        readonly List<Mesh> carvedTerrain=new();
        internal ValleyManifest.Tree[] OuterTrees { get; private set; }
        public IReadOnlyList<ValleyManifest.Tree> SurroundingTrees => OuterTrees ?? Array.Empty<ValleyManifest.Tree>();
        internal Vector4[] ExtendedChannel { get; private set; }
        void PrepareAmseojae()
        {
            var landmark=Array.Find(Map.landmarks,l=>l.id=="amseojae");
            var buildings=transform.Find("Roads, buildings and structures");
            if(landmark==null || !buildings)return;
            var parts=Resources.LoadAll<Mesh>("Amseojae");
            var deck=Array.Find(parts,m=>m.name=="ValleyMesh-0-0");
            var roof=Array.Find(parts,m=>m.name=="ValleyMesh-1-0");
            var filters=buildings.GetComponentsInChildren<MeshFilter>();
            MeshRenderer FindPart(string id)=>Array.Find(filters,f=>f.sharedMesh && f.sharedMesh.name==id)
                ?.GetComponent<MeshRenderer>();
            var oldRoof=FindPart("ValleyMesh-5197-20");
            var detail=FindPart("ValleyMesh-5194-0");
            if(!deck || !roof || !oldRoof || !detail || !detail.sharedMaterial)return;

            var study=new GameObject("Amseojae").transform;
            study.SetParent(buildings,false);
            study.SetPositionAndRotation(ValleyManifest.Point(landmark.at),ValleyManifest.Turn(landmark.yaw));
            foreach(var mesh in new[]{deck,roof})
            {
                var part=new GameObject(mesh==deck?"Maru":"Paljak");
                part.transform.SetParent(study,false);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial=detail.sharedMaterial;
                if(mesh==deck)part.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
            var storage=Array.Find(parts,m=>m.name=="ValleyMesh-3-0");
            if(storage)
            {
                var room=new GameObject("Study storage");
                room.transform.SetParent(study,false);
                room.AddComponent<MeshFilter>().sharedMesh=storage;
                room.AddComponent<MeshRenderer>().sharedMaterial=detail.sharedMaterial;
                var cabinet=room.AddComponent<BoxCollider>();
                cabinet.center=new Vector3(1.8f,1.3f,1.77f);
                cabinet.size=new Vector3(1.62f,2.6f,.62f);
            }
            var panel=Array.Find(parts,m=>m.name=="ValleyMesh-2-0");
            if(panel)
            {
                foreach(int side in new[]{-1,1})
                {
                    var leaf=new GameObject(side<0?"Left screen":"Right screen");
                    leaf.transform.SetParent(study,false);
                    leaf.transform.localPosition=new Vector3(side*.35f,0,-2.32f);
                    leaf.AddComponent<MeshFilter>().sharedMesh=panel;
                    leaf.AddComponent<MeshRenderer>().sharedMaterial=detail.sharedMaterial;
                    var box=leaf.AddComponent<BoxCollider>();
                    box.size=new Vector3(.70f,2.04f,.064f);
                    box.center=Vector3.up*1.065f;
                    var door=leaf.AddComponent<ValleyFixture>();
                    door.kind="door";
                    door.effects=GetComponent<ValleyMapInteractions>();
                    door.closedAt=leaf.transform.localPosition;
                    door.travel=Vector3.right*(side*.71f);
                    door.grip=new Vector3(0,1.01f,-.052f);
                    door.size=box.size;
                }
            }
            // Bring the original sign forward to the new lintel.
            var sign=FindPart("ValleyMesh-5196-23");
            if(sign && sign.transform!=buildings)
                sign.transform.position+=study.rotation*new Vector3(0,-.035f,-.84f);
            oldRoof.enabled=false;
        }

        void Awake() => Map = JsonUtility.FromJson<ValleyManifest>(manifest.text);
        void Start()
        {
            var skyShader=Resources.Load<Shader>("ValleyEffects/SummerSky");
            if(skyShader && RenderSettings.sun)
            {
                originalSky=RenderSettings.skybox;
                summerSky=new Material(skyShader){name="Hwayang drifting summer clouds"};
                Shader.SetGlobalVector("_ValleySunDirection",-RenderSettings.sun.transform.forward);
                RenderSettings.skybox=summerSky;
            }
            measuredRelief=ValleyMeasuredRelief.Apply(this,out extendedRiver,carvedTerrain,out var trees,out var route);
            ExtendedChannel=route;
            OuterTrees=trees;
            ValleyMeasuredRelief.GradeChaeun(transform.Find("Terrain"),carvedTerrain);
            ValleyTreeGrounding.Align(this,carvedTerrain);
            gameObject.AddComponent<ValleyPavingEdges>().Prepare(this);
            PrepareAmseojae();
            PrepareCourtyard();
        }

        void PrepareCourtyard()
        {
            var hall=Array.Find(Map.landmarks,l=>l.id=="chaeun-hall");
            var buildings=transform.Find("Roads, buildings and structures");
            var courtyard=Resources.LoadAll<Mesh>("Chaeun");
            var mesh=Array.Find(courtyard,m=>m.name=="ValleyMesh-0-0");
            var trim=Array.Find(courtyard,m=>m.name=="ValleyMesh-1-0");
            if(hall==null || !buildings || !mesh)return;
            var material=Array.Find(buildings.GetComponentsInChildren<MeshFilter>(),
                f=>f.sharedMesh && f.sharedMesh.name=="ValleyMesh-5201-0");
            if(!material)return;
            var rotation=ValleyManifest.Turn(hall.yaw);
            var at=ValleyManifest.Point(hall.at)+rotation*new Vector3(1.15f,-1.57f,-10.3f);
            var tower=new GameObject("Chaeun stone pagoda");
            tower.transform.SetParent(buildings,false);
            tower.transform.SetPositionAndRotation(at,rotation);
            tower.AddComponent<MeshFilter>().sharedMesh=mesh;
            tower.AddComponent<MeshRenderer>().sharedMaterial=material.GetComponent<MeshRenderer>().sharedMaterial;
            tower.AddComponent<MeshCollider>().sharedMesh=mesh;
            tower.AddComponent<ValleySurface>().bank="outdoorStone";
            if(!trim)return;
            var eaves=new GameObject("Chaeun painted eaves");
            eaves.transform.SetParent(buildings,false);
            eaves.transform.SetPositionAndRotation(ValleyManifest.Point(hall.at),rotation);
            eaves.AddComponent<MeshFilter>().sharedMesh=trim;
            eaves.AddComponent<MeshRenderer>().sharedMaterial=material.GetComponent<MeshRenderer>().sharedMaterial;
        }
        void OnDestroy()
        {
            if(summerSky)
            {
                if(RenderSettings.skybox==summerSky)
                {
                    RenderSettings.skybox=originalSky;
                    Shader.SetGlobalVector("_ValleySunDirection",Vector4.zero);
                }
                Destroy(summerSky);
            }
            if(measuredRelief)Destroy(measuredRelief);
            if(extendedRiver)
            {
                Shader.SetGlobalVector("_ValleyDownstreamJoin",Vector4.zero);
                Destroy(extendedRiver);
            }
            foreach(var mesh in carvedTerrain)Destroy(mesh);
        }
    }
}
