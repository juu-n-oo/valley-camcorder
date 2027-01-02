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

        [Serializable] public sealed class Tree {[NonSerialized] internal Vector3 groundNormal;public float x,y,z,height,angle,width;public int variant;}
        [Serializable] public sealed class ForestGeometry {public int[] near,far;}
        public Tree[] forestTrees;public ForestGeometry[] forestModels;
        [Serializable] public sealed class Landscape {public string reference;public int trees,verges,brokenPavers;}
        public Landscape landscape;
        public Bicycle bicycle;
        public int format, sleeve;
        public int[] solids, water, glass, stone, trunks;
        public float[] spawn, fieldBounds;
        public Cut[] limits;
        public RiverBank[] river;
        public Weir weir;
        public Landmark[] landmarks;
        public Part[] objects;
        public Box[] boxes;
        public Toy launcher;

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

        public bool InRange(Vector3 at) => false;

        public bool Walkable(Vector3 at)
        {
            var x = at.x;
            var z = -at.z;
            if(StrategicBounds!=null)return StrategicBounds.Contains(at);
            if (!Contains(fieldBounds,x,z)) return false;
            foreach (var cut in limits)
                if (z >= cut.minZ && cut.side*((z-cut.z)*cut.nx-(x-cut.x)*cut.nz)>.13f) return false;
            return true;
        }

        public bool Explorable(Vector3 at)
        {
            var x=at.x;var z=-at.z;const float pad=100;
            return x>=fieldBounds[0]-pad&&x<=fieldBounds[1]+pad&&z>=fieldBounds[2]-pad&&z<=fieldBounds[3]+pad;
        }

        static bool Contains(float[] bounds, float x, float z) =>
            x >= bounds[0] && x <= bounds[1] && z >= bounds[2] && z <= bounds[3];

        // The continuation bends and drops below the original weir datum.
        // Index its rendered triangles once, including both changing bank edges.
        [NonSerialized] internal ValleyGroundSurface tributary;
        [NonSerialized] internal ValleyRiffles riffles;
        [NonSerialized] internal ValleyGroundSurface continuation;
        [NonSerialized] internal float continuationJoin;
        [NonSerialized] internal float rise;
        internal Vector3 Current(Vector3 at){
            if(rise<=0||river==null||river.Length<2)return Vector3.zero;
            int i=Mathf.Clamp(Mathf.RoundToInt((-at.z-river[0].z)/(river[1].z-river[0].z)),0,river.Length-1);
            var flow=ValleyWater.StationFlow(this,i);
            if(riffles!=null)flow=riffles.BlendCurrent(at,flow);
            return new Vector3(flow.x,0,flow.y)*rise*1.12f;
        }
        [NonSerialized] internal ValleyFloodplain fringe;
        public float WaterLevel(Vector3 at)=>rise>0&&fringe!=null&&fringe.Level(at,rise,out var y)?y:BaseLevel(at)+rise;
        float BaseLevel(Vector3 at)
        {
            if(riffles!=null&&riffles.Level(at,out var run))return run;
            if(tributary!=null&&tributary.Sample(at,out float spring,.00012f))return Mathf.Max(0,spring);
            if(continuation!=null&&at.z<=continuationJoin&&continuation.Sample(at,out float level,.00012f))return level;
            float station = -at.z-(at.x-weir.x)*weir.skew;
            return Mathf.Lerp(weir.lower,0,Mathf.InverseLerp(weir.toe,weir.crest,station));
        }

        public bool RiverAbove(Vector3 at)
        {
            if(rise>0&&fringe!=null&&fringe.Level(at,rise,out var height))return at.y<height;
            if(riffles!=null){
                if(riffles.Level(at,out var run))return at.y<run+rise&&!riffles.Dry(at,run+rise);
                if(at.z>330||at.z< -195&&at.z> -650)return false;
            }
            if(tributary!=null&&tributary.Sample(at,out float spring,.00012f))return at.y<Mathf.Max(0,spring)+rise;
            var z=-at.z;
            if(continuation!=null&&at.z<=continuationJoin)
                return continuation.Sample(at,out float level,.00012f)&&at.y<level+rise;
            if (z < river[0].z || z > river[^1].z || at.y >= BaseLevel(at)+rise) return false;
            int i = Mathf.Clamp(Mathf.FloorToInt((z-river[0].z)/(river[1].z-river[0].z)),0,river.Length-2);
            var a=river[i];
            var b=river[i+1];
            var t=Mathf.InverseLerp(a.z,b.z,z);
            return at.x > Mathf.Lerp(a.left,b.left,t) && at.x < Mathf.Lerp(a.right,b.right,t);
        }

        // Use the height of the support underfoot, not the height of the riverbed
        // beneath a bridge or an exposed rock.
        internal bool UnsafeBank(Vector3 ground)=>ValleyWeather.Storm&&RiverAbove(ground+Vector3.up*.055f);
        internal Vector3 HullDrift(Vector3 p)=>ValleyWeather.Storm?Vector3.ClampMagnitude(Current(p)*1.22f,2.65f):Vector3.zero;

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
        internal void FloodSurface(bool storm)
        {
            if(storm)Map.fringe??=new ValleyFloodplain(this,carvedTerrain);
            Map.fringe?.Show(storm);
        }
        readonly List<Mesh> carvedTerrain=new();
        // Index by the first vertex of each independent triangle or eight-sided trunk.
        internal readonly Dictionary<MeshCollider,ValleyManifest.Tree[]> timberTiles=new();
        readonly Dictionary<ValleyManifest.Tree,CapsuleCollider> groveTrunks=new();
        internal bool GroveTree(Collider c,out ValleyManifest.Tree tree){
            tree=null;
            if(c is not CapsuleCollider trunk||trunk.name!="Bank trunk")return false;
            foreach(var pair in groveTrunks)if(pair.Value==trunk){tree=pair.Key;return true;}
            return false;
        }
        internal void RemoveTrunk(ValleyManifest.Tree tree)
        {
            if(groveTrunks.Remove(tree,out var trunk)&&trunk){
                trunk.enabled=false;
                Destroy(trunk.gameObject);
                return;
            }
            foreach(var tile in timberTiles)
            {
                var c=tile.Key;
                var entries=tile.Value;
                if(!c||!c.enabled||Array.IndexOf(entries,tree)<0)continue;
                var mesh=c.sharedMesh;
                var indices=mesh.triangles;
                int stride=mesh.vertexCount==entries.Length*16?16:3;
                int count=0;
                for(int i=0;i<indices.Length;i+=3){
                    if(entries[indices[i]/stride]==tree)continue;
                    for(int j=0;j<3;j++)indices[count++]=indices[i+j];
                }
                if(count==0){c.enabled=false;continue;}
                if(!carvedTerrain.Contains(mesh)){mesh=Instantiate(mesh);carvedTerrain.Add(mesh);}
                mesh.SetTriangles(indices,0,count,0);
                c.sharedMesh=mesh;
            }
        }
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
                if(mesh==deck)FinishTimber(part);
                if(mesh==deck)part.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
            var storage=Array.Find(parts,m=>m.name=="ValleyMesh-3-0");
            if(storage)
            {
                var room=new GameObject("Study storage");
                room.transform.SetParent(study,false);
                room.AddComponent<MeshFilter>().sharedMesh=storage;
                room.AddComponent<MeshRenderer>().sharedMaterial=detail.sharedMaterial;
                FinishTimber(room);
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
                    // Study doors can also be created after the map's initial scan.
                    door.effects?.TrackFixture(door);
                }
            }
            // Reuse the surveyed lintel anchor and replace only its lettering board.
            var sign=FindPart("ValleyMesh-5196-23");
            if(sign && sign.transform!=buildings){
                var target=sign.bounds.center+study.rotation*new Vector3(0,-.035f,-.84f);
                var tablet=Resources.Load<Mesh>("StudyTablet");
                if(tablet){
                    var board=new GameObject("Study tablet");
                    board.transform.SetParent(study,false);
                    board.transform.SetPositionAndRotation(target,study.rotation);
                    board.AddComponent<MeshFilter>().sharedMesh=tablet;
                    board.AddComponent<MeshRenderer>().sharedMaterial=detail.sharedMaterial;
                    sign.enabled=false;
                }
            }
            oldRoof.enabled=false;
        }

        void Awake()
        {
            FieldStartup.Stamp("terrainData");
            Map = JsonUtility.FromJson<ValleyManifest>(manifest.text);
            Shader.SetGlobalTexture("_HwayangMatter",Resources.Load<Texture2D>("HwayangMatter"));
            ValleyFieldMatter.Install();
            FieldStartup.Stamp("manifest");
        }
        internal bool GroundReady{get;private set;}
        System.Collections.IEnumerator Start()
        {
            FieldStartup.Stamp("terrain");
            if(ValleyTape.PublishLoad(.45f))yield return null;
            var skyShader=Resources.Load<Shader>("ValleyEffects/SummerSky");
            if(skyShader && RenderSettings.sun)
            {
                originalSky=RenderSettings.skybox;
                summerSky=new Material(skyShader){name="Hwayang drifting summer clouds"};
                Shader.SetGlobalVector("_ValleySunDirection",-RenderSettings.sun.transform.forward);
                RenderSettings.skybox=summerSky;
            }
            Map.riffles=new ValleyRiffles(this,carvedTerrain);
            FieldStartup.Stamp("relief");
            if(ValleyTape.PublishLoad(.47f))yield return null;
            measuredRelief=ValleyMeasuredRelief.Apply(this,out extendedRiver,carvedTerrain,out var trees,out var route);
            ExtendedChannel=route;
            OuterTrees=Array.FindAll(trees,t=>!Map.riffles.Clear(new Vector3(t.x,0,-t.z)));
            FieldStartup.Stamp("grade");
            if(ValleyTape.PublishLoad(.55f))yield return null;
            ValleyMeasuredRelief.GradeChaeun(transform.Find("Terrain"),carvedTerrain);
            var inn=Array.Find(Map.landmarks,l=>l.id=="geumsadam");
            if(inn!=null)
            {
                var turn=ValleyManifest.Turn(inn.yaw);
                ValleyMeasuredRelief.GradeBarbecue(transform.Find("Terrain"),
                    ValleyManifest.Point(inn.at)+turn*BarbecueOffset,turn,carvedTerrain);
            }
            FieldStartup.Stamp("banksBlend");
            if(ValleyTape.PublishLoad(.57f))yield return null;
            Map.riffles.BlendBanks(transform.Find("Terrain"),transform.Find("Scenery beyond the walkable boundary/Interlocking ridges"),out var surface,out var outerGround);
            ValleyAirRim.Install(transform.Find("Scenery beyond the walkable boundary/Interlocking ridges"),0);
            // The same local volume drives diffuse bounce and the camera adaptation curve.
            foreach(var site in Map.landmarks){
                if(site.id is not ("muljon" or "geumseong" or "geumsadam" or "amseojae" or "chaeun-hall"))continue;
                bool isInn=site.id is "muljon" or "geumseong" or "geumsadam";
                var point=ValleyManifest.Point(site.at);
                var axis=ValleyManifest.Turn(site.yaw)*Vector3.right;
                interiorFrames.Add((point,axis,isInn?new Vector3(11.2f,8.29f,7.14f):new Vector3(5.1f,4,3.45f)));
            }
            interiorFrames.Add((ShrineAt,Vector3.right,new Vector3(3.5f,3.5f,3.6f)));
            FieldStartup.Stamp("canopyTrim");
            if(ValleyTape.PublishLoad(.62f))yield return null;
            Map.riffles.TrimBakedTrees(transform.Find("Forest and riverbanks"));
            FieldStartup.Stamp("courts");
            MarkCourtyards();
            FieldStartup.Stamp("plant");
            // Rocks, trees and shore debris use the identical graded terrain.
            if(ValleyTape.PublishLoad(.65f))yield return null;
            ValleyTreeGrounding.Align(this,carvedTerrain,surface,outerGround);
            Map.forestTrees=Array.FindAll(Map.forestTrees,t=>!InSite(t));
            FieldStartup.Stamp("paths");
            if(ValleyTape.PublishLoad(.74f))yield return null;
            gameObject.AddComponent<ValleyPavingEdges>().Prepare(this);
            PrepareAmseojae();
            PrepareCourtyard();
            FieldStartup.Stamp("sitesReady");
            if(ValleyTape.PublishLoad(.78f))yield return null;
            Map.riffles.Finish(transform.Find("Roads, buildings and structures"),transform.Find("Terrain"),surface);
            FieldStartup.Stamp("terrainFinish");
            ValleyMeasuredRelief.ReviewRiver();
            FieldStartup.Stamp("worldDone");
            GroundReady=true;
        }

        internal static readonly Vector3 BarbecueOffset=new(-14.95f,-.24f,-4.8f);
        static readonly Vector3 LodgeAt=new(-366,8.22f,-551.3f);
        static readonly Vector3 ShrineAt=new(-130,8.97f,-488.1f);
        internal static readonly Vector3[] Bend={
            new(-373.32f,8.39f,-539.88f),new(-378,8.18f,-541.57f),new(-381,7.95f,-541.7f),
            new(-384,7.76f,-540.3f),new(-386,7.57f,-537),new(-387,7.28f,-531),
            new(-388,6.76f,-517),new(-388,6.16f,-505),new(-387,5.86f,-497),new(-385,5.57f,-486.7f)
        };

        // Use the same exclusions for visible trees and exported trunk proxies.
        readonly System.Collections.Generic.List<Vector3> courtyardGrass=new();
        internal int ClearingCount=>courtyardGrass.Count;
        internal System.Collections.Generic.IEnumerable<Vector3> ClearingRoots=>courtyardGrass;
        readonly System.Collections.Generic.HashSet<ValleyManifest.Tree> courtTrees=new();

        void MarkCourtyards()
        {
            foreach(var site in Map.landmarks)
            {
                bool lodge=site.id is "muljon" or "geumsadam";
                if(!lodge && site.id!="gate" && site.id!="shrine")continue;
                var origin=ValleyManifest.Point(site.at);
                var inverse=Quaternion.Inverse(ValleyManifest.Turn(site.yaw));
                foreach(var tree in Map.forestTrees)
                {
                    var root=new Vector3(tree.x,tree.y,-tree.z);
                    if((root-origin).sqrMagnitude>42*42)continue;
                    var p=inverse*(root-origin);
                    float x=Mathf.Abs(p.x),front=-p.z;
                    bool open=site.id switch
                    {
                        "gate"=>x<14 && front> -27 && front<9,
                        "shrine"=>x<10.5f && front> -6 && front<14,
                        _=>(p.x> -20 && p.x< -10 && front> -3 && front<13) ||
                            (x<14 && front>9 && front<23) ||
                            (x<11 && front>=23 && front<31 && p.x> -4)
                    };
                    if(open && courtTrees.Add(tree))courtyardGrass.Add(root);
                }
            }
        }

        internal bool InSite(ValleyManifest.Tree tree)
        {
            if(Map.riffles!=null&&Map.riffles.Clear(new Vector3(tree.x,0,-tree.z)))return true;
            if(courtTrees.Contains(tree))return true;
            return InClearing(new Vector3(tree.x,0,-tree.z));
        }

        internal bool InClearing(Vector3 p)
        {
            p.y=0;
            if(p.x>=-71 && p.x<=-39 && p.z>=-95 && p.z<=-67)return true;
            if(p.x>=-39 && p.x<=-32 && p.z>=-85 && p.z<=-81)return true;
            if(Mathf.Abs(p.x-ShrineAt.x)<5 && Mathf.Abs(p.z-ShrineAt.z)<5)return true;
            if(p.x< -140 && p.x> -148 && Mathf.Abs(p.z-ShrineAt.z)<1.7f)return true;
            if(new Vector2(p.x+401,p.z+522).sqrMagnitude<39)return true;
            if(p.x< -394 || p.x> -350 || p.z> -481 || p.z< -560)return false;
            if(Mathf.Abs(p.x-LodgeAt.x)<14.8f && Mathf.Abs(p.z-LodgeAt.z)<7.7f)return true;
            for(int j=1;j<Bend.Length;j++)
            {
                var a=Bend[j-1];var d=Bend[j]-a;
                a.y=d.y=0;
                var delta=p-a;
                if((delta-d*Mathf.Clamp01(Vector3.Dot(delta,d)/d.sqrMagnitude)).sqrMagnitude<12)return true;
            }
            return false;
        }

        static void FinishTimber(GameObject part)
        {
            var block=new MaterialPropertyBlock();
            block.SetFloat("_Kind",81);
            part.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        void PrepareSites(Transform buildings,Material material,Vector3 hall,Quaternion orientation)
        {
            var meshes=Resources.LoadAll<Mesh>("HwayangSites");
            GameObject Place(int id,string label,Vector3 at,Quaternion turn,bool solid)
            {
                var mesh=Array.Find(meshes,m=>m.name==$"ValleyMesh-{id}-0");
                if(!mesh)return null;
                if(id==32&&mesh.isReadable){
                    // Separate the dark underside from each full-span metal roof panel.
                    var v=mesh.vertices;var triangles=mesh.triangles;
                    var underside=new System.Collections.Generic.HashSet<int>();
                    for(int i=0;i<triangles.Length;i+=3){
                        int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                        var n=Vector3.Cross(v[b]-v[a],v[c]-v[a]).normalized;
                        if(n.y>-.92f||Mathf.Abs(n.y)>.97f)continue;
                        float span=Mathf.Max(v[a].x,v[b].x,v[c].x)-Mathf.Min(v[a].x,v[b].x,v[c].x);
                        if(Mathf.Abs(span-2.98f)>.005f)continue;
                        underside.Add(a);underside.Add(b);underside.Add(c);
                    }
                    foreach(int k in underside)v[k].y-=.045f;
                    mesh=Instantiate(mesh);carvedTerrain.Add(mesh);
                    mesh.vertices=v;mesh.RecalculateBounds();
                    Debug.Log($"RIM shed underside vertices={underside.Count}");
                }
                var obj=new GameObject(label);
                obj.transform.SetParent(buildings,false);
                obj.transform.SetPositionAndRotation(at,turn);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=material;
                if(id is 0 or 1 or 3 or 4)FinishTimber(obj);
                if(solid)
                {
                    obj.AddComponent<MeshCollider>().sharedMesh=mesh;
                    obj.AddComponent<ValleySurface>().bank="outdoorStone";
                }
                return obj;
            }
            // Keep secondary details on their original moving fixtures.
            bool keepPrivacy=!BattleRules.Has("--plain-bath-windows");
            foreach(var part in FindObjectsByType<ValleyFixture>())
            {
                if(part.kind=="glass")
                {
                    foreach(var site in Map.landmarks)
                    {
                        if(site.id is not ("muljon" or "geumseong" or "geumsadam"))continue;
                        var local=Quaternion.Inverse(ValleyManifest.Turn(site.yaw))*
                            (part.transform.position-ValleyManifest.Point(site.at));
                        float depth=site.id=="geumseong"?7.4f:7.1f;
                        if(Mathf.Abs(Mathf.Abs(local.z)-depth)>.04f || Mathf.Abs(local.x)>7.65f ||
                            local.y<4.1f || local.y>7.5f)continue;
                        var glass=part.GetComponentInChildren<MeshRenderer>();
                        if(!glass)break;
                        var pane=new MaterialPropertyBlock();
                        glass.GetPropertyBlock(pane);
                        pane.SetFloat("_Kind",84);
                        Vector3 halfPane=glass.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
                        Material original=glass.sharedMaterial;
                        bool privacy=original&&original.HasProperty("_Kind")&&original.GetFloat("_Kind")==32;
                        pane.SetVector("_PaneSize",new Vector4(halfPane.x,halfPane.y,halfPane.z,
                            privacy&&keepPrivacy?1f:0f));
                        glass.SetPropertyBlock(pane);
                        break;
                    }
                }
                bool chair=part.kind=="chair" && Mathf.Abs(part.size.y-.87f)<.01f;
                bool cushion=part.kind=="cushion" && Mathf.Abs(part.size.x-.422f)<.01f;
                if(chair || cushion || part.kind=="table" && (Mathf.Abs(part.size.y-.742f)<.01f || Mathf.Abs(part.size.y-.306f)<.01f))
                {
                    foreach(var site in Map.landmarks)
                    {
                        int variant=site.id switch {"muljon"=>0,"geumseong"=>1,"geumsadam"=>2,_=>-1};
                        if(variant<0)continue;
                        var local=Quaternion.Inverse(ValleyManifest.Turn(site.yaw))*
                            (part.transform.position-ValleyManifest.Point(site.at));
                        if(local.x< -7.3f || local.x> -1.8f || local.z< -6.8f || local.z>3.5f || Mathf.Abs(local.y)>.21f)continue;
                        int group=chair?40:cushion?43:37;
                        var trim=Place(group+variant,site.id+(group==37?" table service":" dining seat"),part.transform.position,part.transform.rotation,false);
                        if(!trim)break;
                        if(group!=37)
                            foreach(var old in part.GetComponentsInChildren<MeshRenderer>())old.enabled=false;
                        trim.transform.SetParent(part.transform,false);
                        trim.transform.localRotation=Quaternion.identity;
                        trim.transform.localPosition=group==37?new Vector3(-part.size.x*.29f,part.size.y,0):Vector3.zero;
                        FinishTimber(trim);
                        break;
                    }
                }
                int index=part.name switch {
                    "Starex roof"=>17, "Starex hub"=>18,
                    // HwayangSites 19 is the original static intake. The
                    // articulated SVX hood already includes its own duct.
                    "Starex hood" when !part.transform.Find("Hood_Paint")=>19,
                    "Starex tailgate"=>20, _=>-1
                };
                if(index<0)continue;
                var mesh=Array.Find(meshes,m=>m.name==$"ValleyMesh-{index}-0");
                if(!mesh)continue;
                var detail=new GameObject(part.name+(index==17?" contact":" trim"));
                detail.transform.SetParent(part.transform,false);
                if(index==17)
                {
                    detail.AddComponent<MeshCollider>().sharedMesh=mesh;
                    detail.AddComponent<ValleySurface>().bank="outdoorStone";
                    continue;
                }
                detail.AddComponent<MeshFilter>().sharedMesh=mesh;
                detail.AddComponent<MeshRenderer>().sharedMaterial=material;
            }
            if(Place(0,"Chaeun altar",hall,orientation,false))
            {
                var old=Array.Find(buildings.GetComponentsInChildren<MeshFilter>(),
                    f=>f.sharedMesh && f.sharedMesh.name=="ValleyMesh-5207-15");
                if(old)old.GetComponent<MeshRenderer>().enabled=false;
            }
            Place(1,"Samseonggak",ShrineAt,Quaternion.Euler(0,90,0),true);
            var silk=Resources.Load<Texture2D>("SamseonggakSilk");
            if(silk)
            {
                var art=Place(76,"Samseonggak silk paintings",ShrineAt,Quaternion.Euler(0,90,0),false);
                if(art)
                {
                    var props=new MaterialPropertyBlock();
                    props.SetTexture("_BaseMap",silk);
                    props.SetFloat("_Kind",87);
                    art.GetComponent<MeshRenderer>().SetPropertyBlock(props);
                }
            }
            Place(6,"Samseonggak tile ridges",ShrineAt,Quaternion.Euler(0,90,0),false);
            Place(2,"Hwayangdong 2 gil",Vector3.zero,Quaternion.identity,true);
            Place(7,"Hwayangdong bank foliage",Vector3.zero,Quaternion.identity,false);
            Place(3,"Neungundae lodge",LodgeAt,Quaternion.Euler(0,180,0),true);
            void Annex(string id,int index,string name,Vector3 offset)
            {
                var site=Array.Find(Map.landmarks,l=>l.id==id);
                if(site==null)return;
                var rot=ValleyManifest.Turn(site.yaw);
                var obj=Place(index,name,ValleyManifest.Point(site.at)+rot*offset,rot,true);
                if(!obj)return;
                FinishTimber(obj);
                if(index is 10 or 11 or 12 or 13 or 15 or 16)obj.GetComponent<ValleySurface>().bank="outdoorWood";
            }
            Annex("shrine",9,"Mandongmyo inner gate",new Vector3(0,-.36f,-6.88f));
            foreach(var site in Map.landmarks)
            {
                int fixtureId=site.id switch {"muljon"=>66,"geumseong"=>67,"geumsadam"=>68,_=>-1};
                if(fixtureId>=0)Place(fixtureId,site.id+" reception clock",ValleyManifest.Point(site.at),
                    ValleyManifest.Turn(site.yaw),false);
            }
            Annex("muljon",34,"Muljon period interior",Vector3.zero);
            Annex("geumseong",35,"Geumseong period interior",Vector3.zero);
            Annex("geumsadam",36,"Geumsadam period interior",Vector3.zero);
            var mirrors=gameObject.AddComponent<ValleyGuestMirror>();
            void Suites(string id,int index,float width)
            {
                var site=Array.Find(Map.landmarks,l=>l.id==id);
                if(site==null)return;
                var rotation=ValleyManifest.Turn(site.yaw);
                for(int floor=2;floor<=3;floor++)
                for(int room=0;room<4;room++)
                {
                    var facing=rotation*Quaternion.Euler(0,room>=2?180:0,0);
                    var at=ValleyManifest.Point(site.at)+facing*new Vector3(room%2==0?0:-width,2.76f*(floor-1),0);
                    var unit=Place(index,$"{id} suite {floor}0{room+1}",at,facing,true);
                    if(unit)
                    {
                        FinishTimber(unit);
                        mirrors.Register(unit,width);
                    }
                    // Stand clear of the swinging leaf on the corridor side.
                    float jamb=id=="muljon"?2.07f:id=="geumseong"?2.32f:1.94f;
                    Place(55+(floor-2)*4+room,$"{id} plate {floor}0{room+1}",
                        at+facing*new Vector3(jamb-.31f,1.53f,-1.35f),facing,false);
                    var sashes=Place(63+index-46,$"{id} sashes {floor}0{room+1}",at,facing,false);
                    var linen=Place(49+(index-46)*2+(floor+room)%2,$"{id} linen {floor}0{room+1}",at,facing,false);
                    if(unit){
                        var suite=unit.AddComponent<ValleySuite>();
                        suite.Bind(width);
                        if(sashes)suite.sashes=sashes.GetComponent<MeshFilter>();
                        if(linen)suite.linen=linen.GetComponent<MeshFilter>();
                    }
                    if(linen)
                    {
                        var properties=new MaterialPropertyBlock();
                        properties.SetFloat("_Kind",82);
                        linen.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
                    }
                }
            }
            Suites("muljon",46,7.24f);
            Suites("geumseong",47,7.64f);
            Suites("geumsadam",48,7.04f);
            Annex("muljon",10,"Muljon shop",new Vector3(-14.95f,-.24f,-6.35f));
            Annex("geumsadam",11,"Geumsadam barbecue shelter",BarbecueOffset);
            Annex("muljon",12,"Muljon street elevation",Vector3.zero);
            Annex("geumsadam",13,"Geumsadam street elevation",Vector3.zero);
            Annex("muljon",14,"Muljon drinks",new Vector3(-9.78f,0,-9.72f));
            Annex("shrine",15,"Seonggongmun plaque",new Vector3(0,-.36f,-6.88f));
            Annex("gate",16,"Yangchumun detailing",Vector3.zero);
            Annex("shrine",21,"Mandongmyo painted frontage",Vector3.zero);
            Annex("annex-east",22,"East hall timber",Vector3.zero);
            Annex("annex-west",23,"West hall timber",Vector3.zero);
            Annex("lecture",24,"Lecture hall timber",Vector3.zero);
            Annex("muljon",25,"Muljon covered walk",Vector3.zero);
            Annex("geumsadam",26,"Geumsadam covered walk",Vector3.zero);
            ValleyGuestFronts.Install(this,buildings,material);
            // Inn bank at station 131. Keep the basins registered with the rock.
            var ledge=new Vector3(16.2f,0,-131);
            ledge.y=Map.WaterLevel(ledge);
            var outcrop=Place(27,"Eupgungam granite",ledge,Quaternion.identity,true);
            var shoal=transform.Find("Forest and riverbanks/Geumsadam shoal granite");
            if(outcrop && shoal)
                outcrop.GetComponent<MeshRenderer>().sharedMaterial=shoal.GetComponent<MeshRenderer>().sharedMaterial;
            Place(28,"Eupgungam rainwater",ledge,Quaternion.identity,false);
            var front=Resources.LoadAll<Mesh>("HwayangFront");
            var forest=new List<ValleyManifest.Tree>(Map.forestTrees);
            var terrain=transform.Find("Terrain");
            var rng=new System.Random(3118);
            float Roll()=> (float)rng.NextDouble();
            int clusters=0;
            void Detail(int id,string label,Vector3 p,Quaternion turn,Vector3 scale,bool solid){
                var mesh=Array.Find(front,m=>m.name==$"ValleyMesh-{id}-0");
                if(!mesh)throw new InvalidOperationException(label);
                var node=new GameObject(label);
                node.transform.SetParent(buildings,false);
                node.transform.SetPositionAndRotation(p,turn);
                node.transform.localScale=scale;
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                node.AddComponent<MeshRenderer>().sharedMaterial=id==4||!shoal?material:shoal.GetComponent<MeshRenderer>().sharedMaterial;
                if(id==4)FinishTimber(node);
                // Scattered cover stones are independent Blender meshes,
                // so they lack the UV2 habitat channel on the river batches.
                if(id<3)SetHabitat(node,89);
                if(solid){
                    node.AddComponent<MeshCollider>().sharedMesh=mesh;
                    node.AddComponent<ValleySurface>().bank="outdoorStone";
                }
            }
            void Grove(Vector3 centre,int attempts,float inner,float outer){
                int rocks=0,count=0;
                for(int i=0;i<attempts;i++){
                    var p=centre+Quaternion.Euler(0,Roll()*360,0)*Vector3.forward*Mathf.Lerp(inner,outer,Roll());
                    if(!Physics.Raycast(p+Vector3.up*110,Vector3.down,out var hit,150,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                       !hit.transform.IsChildOf(terrain)||hit.normal.y<.68f||Map.RiverAbove(hit.point+Vector3.up*.08f))continue;
                    p=hit.point;
                    var bank=hit.collider.GetComponent<ValleySurface>();
                    if(bank&&bank.bank is "asphalt" or "outdoorPath")continue;
                    if(Physics.CheckSphere(p+Vector3.up*1.7f,1.19f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    if(i%4==0&&rocks<9){
                        Detail(rng.Next(3),"Flag granite",p+Vector3.up*.28f,Quaternion.Euler(0,Roll()*360,0),
                            new Vector3(.79f+Roll()*.6f,.85f+Roll()*.55f,.84f+Roll()*.45f),true);
                        rocks++;clusters++;
                    }else if(count<34){
                        var tree=new ValleyManifest.Tree{x=p.x,y=p.y,z=-p.z,height=5+Roll()*6,width=.85f+Roll()*.26f,variant=rng.Next(3),angle=Roll()*6.28f};
                        forest.Add(tree);count++;
                        var trunk=new GameObject("Bank trunk");
                        trunk.transform.SetParent(buildings,false);trunk.transform.position=p;
                        var col=trunk.AddComponent<CapsuleCollider>();col.center=Vector3.up*1.7f;col.height=3.4f;col.radius=.13f;groveTrunks[tree]=col;
                    }
                }
                Debug.Log($"GROVE {centre} granite={rocks} trees={count}");
            }
            var gate=Array.Find(Map.landmarks,l=>l.id=="gate");
            var gateTurn=ValleyManifest.Turn(gate.yaw);
            var entrance=ValleyManifest.Point(gate.at);
            Detail(4,"Painted lotus rafter ends",entrance,gateTurn,Vector3.one,false);
            for(int k=0;k<3;k++){
                var p=entrance+gateTurn*new Vector3(0,0,-4-k*2.2f);
                if(Physics.Raycast(p+Vector3.up*2,Vector3.down,out var h,5))
                    Detail(5,"Approach stones",h.point,gateTurn,Vector3.one,false);
            }
            var pavilion=Array.Find(Map.landmarks,l=>l.id=="amseojae");
            var cliff=ValleyManifest.Point(pavilion.at);
            var axis=ValleyManifest.Turn(pavilion.yaw);
            // At station 349 the stream is west of the study. Leave the steps dry.
            var shelf=cliff+new Vector3(-7.8f,0,2.3f);
            shelf.y=Map.WaterLevel(shelf)+.25f;
            Detail(3,"Broad waterline granite",shelf,Quaternion.identity,new Vector3(1.16f,1,1.19f),true);
            Detail(3,"Layered study bluff",cliff+new Vector3(-3.6f,-1.33f,1.1f),axis,new Vector3(1.06f,.84f,.62f),true);
            Grove(cliff,110,9,27);
            var layout=JsonUtility.FromJson<ValleyStrategicLayout>(Resources.Load<TextAsset>("HwayangStrategic").text);
            if(layout.Register(Map))foreach(var point in layout.points)if(point.available)
                Grove(layout.World(point.pixel),85,point.id.Length==1?5.8f:14,point.id.Length==1?19:28);
            Map.forestTrees=forest.ToArray();
            Debug.Log($"FRONT ledge={ledge} gate={entrance} shelf={shelf} clusters={clusters}");
            var bluff=Place(29,"Unyeongdam buttresses",Vector3.zero,Quaternion.identity,true);
            if(bluff && shoal)
                bluff.GetComponent<MeshRenderer>().sharedMaterial=shoal.GetComponent<MeshRenderer>().sharedMaterial;
            // The imported hull is shared by the renderer, player movement and AI sight rays.
            if(bluff)SetHabitat(bluff,85);
            Vector3 origin=hall+new Vector3(-24,0,23);
            var forward=new Vector3(-11,0,8).normalized;
            var right=Vector3.Cross(Vector3.up,forward);
            int rockIndex=0;
            foreach(var mark in new Vector3[]{new(-2.85f,1.38f,4.7f),new(3.18f,1.62f,5.65f),
                new(-4.48f,.82f,5.84f),new(4.3f,.78f,6.6f),new(-2.43f,1.21f,10.52f),
                new(4.92f,1.47f,12.12f),new(-6.24f,1.34f,13.4f),new(2.78f,1.23f,17.24f)}){
                var at=origin+forward*mark.z+right*mark.x;
                if(!Physics.Raycast(at+Vector3.up*22,Vector3.down,out var ground,52,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    !ground.transform.IsChildOf(transform.Find("Terrain")))continue;
                var stone=Place(69+rockIndex%3,"Chaeun forest cover "+rockIndex,
                    ground.point-Vector3.up*(mark.y*.14f),Quaternion.Euler(0,37+rockIndex*137,0),true);
                if(!stone)continue;
                stone.transform.localScale=new(mark.y*.88f,mark.y*1.23f,mark.y*.81f);
                if(shoal)stone.GetComponent<MeshRenderer>().sharedMaterial=shoal.GetComponent<MeshRenderer>().sharedMaterial;
                SetHabitat(stone,85);
                rockIndex++;
            }
            void SetHabitat(GameObject part,float kind){
                var block=new MaterialPropertyBlock();
                block.SetFloat("_Kind",kind);
                part.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
            buoyAnchor=new Vector3(8,0,38);
            buoyAnchor.y=Map.WaterLevel(buoyAnchor);
            var line=Place(30,"Unyeongdam buoy line",buoyAnchor,Quaternion.Euler(0,-18,0),false);
            if(line)buoyLine=line.transform;
            Place(31,"C market gardens",Vector3.zero,Quaternion.identity,false);
            Place(32,"C hillside sheds",Vector3.zero,Quaternion.identity,true);
            Place(33,"Unyeongdam pines",Vector3.zero,Quaternion.identity,false);
            var inn=Array.Find(Map.landmarks,l=>l.id=="geumseong");
            if(inn!=null)
            {
                var turn=ValleyManifest.Turn(inn.yaw);
                Place(8,"Geumseong shared pantry",ValleyManifest.Point(inn.at)+turn*new Vector3(0,-.055f,8.79f),turn*Quaternion.Euler(0,180,0),true);
            }
            Place(5,"Neungundae ledge",new Vector3(-401,0,-522),Quaternion.identity,true);
            var study=Array.Find(Map.landmarks,l=>l.id=="amseojae");
            if(study!=null)Place(4,"Amseojae plinth",ValleyManifest.Point(study.at),ValleyManifest.Turn(study.yaw),true);
        }

        readonly List<(Vector3 centre,Vector3 axis,Vector3 half)> interiorFrames=new();
        float adaptation;
        Camera observer;
        void InteriorLight(){
            if(!observer)observer=Camera.main;
            if(!observer)return;
            float nearest=5000;
            Vector4 origin=Vector4.zero,axes=Vector4.zero;
            float inside=0;
            foreach(var (centre,axis,half) in interiorFrames){
                var delta=observer.transform.position-centre;
                if(delta.sqrMagnitude>=nearest)continue;
                nearest=delta.sqrMagnitude;
                origin=new Vector4(centre.x,centre.y,centre.z,half.y);
                axes=new Vector4(axis.x,axis.z,half.x,half.z);
                var edge=Mathf.Min(half.x-Mathf.Abs(Vector3.Dot(axis,delta)),
                    half.z-Mathf.Abs(Vector3.Dot(Vector3.Cross(axis,Vector3.up),delta)));
                inside=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.6f,1.1f,edge))*
                    (delta.y>0&&delta.y<half.y?1:0);
            }
            adaptation=Mathf.Lerp(adaptation,inside,1-Mathf.Exp(-Time.unscaledDeltaTime*5));
            Shader.SetGlobalVector("_HwayangOrigin",origin);
            Shader.SetGlobalVector("_HwayangAxes",axes);
            Shader.SetGlobalFloat("_HwayangExposure",adaptation);
        }
        Transform buoyLine;
        Vector3 buoyAnchor;
        void LateUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("World.LateUpdate");
            InteriorLight();
            if(!buoyLine)return;
            float phase=Time.time*1.27f;
            float heave=.023f*Mathf.Sin(phase)+.009f*Mathf.Sin(phase*1.83f);
            buoyLine.SetPositionAndRotation(buoyAnchor+Vector3.up*heave,
                Quaternion.Euler(.071f*Mathf.Sin(.78f*phase),-18,1.4f*Mathf.Sin(phase)));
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
            PrepareSites(buildings,material.GetComponent<MeshRenderer>().sharedMaterial,ValleyManifest.Point(hall.at),rotation);
            if(!trim)return;
            var eaves=new GameObject("Chaeun painted eaves");
            eaves.transform.SetParent(buildings,false);
            eaves.transform.SetPositionAndRotation(ValleyManifest.Point(hall.at),rotation);
            eaves.AddComponent<MeshFilter>().sharedMesh=trim;
            eaves.AddComponent<MeshRenderer>().sharedMaterial=material.GetComponent<MeshRenderer>().sharedMaterial;
            FinishTimber(eaves);
        }
        void OnEnable()=>UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=DrawBanks;
        void OnDisable()=>UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=DrawBanks;
        void DrawBanks(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera){
            if(GroundReady&&camera&&camera.cullingMask!=0&&!ValleyQuarter.Live&&!ValleyCitadel.Live)Map?.riffles?.DrawBanks(camera);
        }
        void OnDestroy()
        {
            Shader.SetGlobalVector("_HwayangOrigin",Vector4.zero);
            Shader.SetGlobalFloat("_HwayangExposure",0);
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
