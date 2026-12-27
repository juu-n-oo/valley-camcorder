using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleyForest : MonoBehaviour
    {
        public ValleyWorld world;
        public Mesh[] nearMeshes,farMeshes;
        public int[] nearVariants,farVariants;
        public Material bark,leaves;

        const int Variants=3, Near=0, Middle=3, Far=6, Trunk=9, Horizon=18;
        readonly struct Draw
        {
            public readonly Mesh mesh;
            public readonly Material material;
            public readonly int group;
            public readonly int fade;
            public Draw(Mesh mesh,Material material,int group,int fade=0)
            {
                this.mesh=mesh;this.material=material;this.group=group;this.fade=fade;
            }
        }

        Material nearLeaves,nearTwigs,shrubLeaves;
        Mesh shrubMesh, grassMesh;
        readonly List<(Matrix4x4[] instances,Bounds bounds)> grassTiles=new();
        readonly List<Matrix4x4[]> shrubTiles=new();
        readonly List<Bounds> shrubBounds=new();
        MaterialPropertyBlock drawProperties;
        Draw[] draws;
        ValleyManifest.Tree[] recipe;
        Matrix4x4[] trees;
        Matrix4x4[][] visible;
        readonly int[] counts=new int[Horizon+Variants];
        byte[] habits;
        readonly Plane[] previousPlanes=new Plane[6];
        readonly Plane[] paddedPlanes=new Plane[6];
        Vector3 previousEye;
        float previousDetail;
        int detailCount;
        bool reusable;
        bool[] burned;
        readonly HashSet<ValleyManifest.Tree> down=new();
        internal bool Down(ValleyManifest.Tree tree)=>down.Contains(tree);
        // Measured from 27.50 s in the reference. The first wood cracks start at
        // +0.56 s, the crown sweeps through the brush, then the trunk lands at +3.176 s.
        static readonly AnimationCurve fallAngle=new(
            new Keyframe(0,0,0,4),new Keyframe(.5f,7,16,16),
            new Keyframe(1,16,19,19),new Keyframe(1.5f,27,24,24),
            new Keyframe(2,43,34,34),new Keyframe(2.5f,62,41,41),
            new Keyframe(3,84,42,42),new Keyframe(3.176f,91,26,0),
            new Keyframe(3.32f,88,0,0),new Keyframe(3.57f,89,0,0));
        internal void Fell(ValleyManifest.Tree tree,Vector3 direction,ValleyAudio sound)
        {
            if(trees==null)PrepareInstances();
            int index=Array.IndexOf(recipe,tree);
            if(index<0||!down.Add(tree))return;
            StartCoroutine(Tip(index,direction,sound));
        }
        System.Collections.IEnumerator Tip(int index,Vector3 direction,ValleyAudio sound)
        {
            var tree=recipe[index];
            var standing=trees[index];
            Vector3 root=standing.GetColumn(3);
            var horizontal=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            if(horizontal.sqrMagnitude<.1f)horizontal=Vector3.forward;
            var axis=Vector3.Cross(Vector3.up,horizontal);
            float slope=Mathf.Asin(Mathf.Clamp(Vector3.Dot(tree.groundNormal,horizontal),-.38f,.38f))*Mathf.Rad2Deg;
            float rate=Mathf.Lerp(1.18f,.97f,Mathf.InverseLerp(4,12,tree.height));
            var voice=sound?sound.TreeFall(root+Vector3.up,rate):null;
            bool cleared=false;
            float t=0;
            while(true){
                float angle=fallAngle.Evaluate(t)*(89+slope)/89;
                trees[index]=Matrix4x4.TRS(root,Quaternion.AngleAxis(angle,axis),Vector3.one)
                    *Matrix4x4.Translate(-root)*standing;
                reusable=false;
                if(!cleared&&angle>54){
                    world.RemoveTrunk(tree);
                    cleared=true;
                }
                if(t>=3.57f)break;
                yield return null;
                t=voice&&voice.isPlaying&&!AudioListener.pause?Mathf.Max(t,voice.time):t+Time.deltaTime*rate;
            }
        }
        internal void StripCrown(int index)
        {
            burned??=new bool[recipe.Length];
            burned[index]=true;
            reusable=false;
        }

        // Reuse the renderer's grounded, channel-filtered tree cells.
        internal int NextFuel(Vector3 origin,float radius,HashSet<int> used,out Vector3 at,out float height)
        {
            at=default; height=0;
            int nearest=-1;
            float best=radius*radius;
            foreach(var stand in stands)
            {
                if(stand.bounds.SqrDistance(origin)>best)continue;
                foreach(int i in stand.indices)
                {
                    var tree=recipe[i];
                    var root=new Vector3(tree.x,tree.y,-tree.z);
                    float d=(root-origin).sqrMagnitude;
                    if(d>=best||used.Contains(i)||Down(tree))continue;
                    best=d; nearest=i; at=root; height=tree.height;
                }
            }
            return nearest;
        }
        readonly Plane[] planes=new Plane[6];
        internal static float DetailFactor=1;
        internal bool CrossFade { get; private set; }
        internal bool NewCanopy { get; private set; }
        public int VisibleNear { get; private set; }
        public int VisibleFar { get; private set; }
        internal int VisibleTransitions { get; private set; }
        internal int ReplacedShrubCards { get; private set; }

        void OnEnable()=>RenderPipelineManager.beginCameraRendering+=Render;
        void OnDisable()=>RenderPipelineManager.beginCameraRendering-=Render;

        void Start()
        {
            if(!world||world.Map.forestTrees==null)return;
            drawProperties=new MaterialPropertyBlock();
            bark=new Material(bark){enableInstancing=true};
            leaves=new Material(leaves){enableInstancing=true};
            bark.EnableKeyword("VALLEY_TREE");
            leaves.EnableKeyword("VALLEY_TREE");
            nearLeaves=new Material(leaves){name="Near broadleaf foliage"};
            nearTwigs=new Material(bark){name="Flexible near broadleaf twigs"};
            var canopy=Resources.LoadAll<Mesh>("HwayangNearCanopy");
            NewCanopy=canopy.Length==9||canopy.Length==13||canopy.Length==14;
            bool fullCanopy=canopy.Length>=13;
            nearLeaves.SetFloat("_Kind",NewCanopy?52:51);
            nearTwigs.SetFloat("_Kind",54);

            var batches=new List<Draw>();
            for(int i=0;i<nearMeshes.Length;i++)
            {
                bool wood=nearMeshes[i].name.EndsWith("-3",StringComparison.Ordinal);
                if((wood&&!fullCanopy)||!NewCanopy)batches.Add(new Draw(nearMeshes[i],wood?bark:nearLeaves,Near+nearVariants[i]));
            }
            var timber=Resources.LoadAll<Mesh>("HwayangSites");
            if(fullCanopy)
                for(int habit=0;habit<Horizon-Trunk;habit++)
                {
                    int species=habit%Variants;
                    var mesh=Array.Find(timber,m=>m.name==$"ValleyMesh-{77+habit}-0");
                    if(!mesh)
                        for(int k=0;k<farVariants.Length;k++)
                            if(farVariants[k]==species&&farMeshes[k].name.EndsWith("-3",StringComparison.Ordinal))
                                mesh=farMeshes[k];
                    if(!mesh)continue;
                    batches.Add(new Draw(mesh,bark,Trunk+habit));
                    var tips=Array.Find(timber,m=>m.name==$"ValleyMesh-{86+habit}-0");
                    if(tips)batches.Add(new Draw(tips,nearLeaves,Trunk+habit));
                }
            for(int i=0;i<farMeshes.Length;i++)
            {
                bool wood=farMeshes[i].name.EndsWith("-3",StringComparison.Ordinal);
                if(fullCanopy)
                {
                    if(!wood)batches.Add(new Draw(farMeshes[i],leaves,Horizon+farVariants[i]));
                }
                else
                {
                    batches.Add(new Draw(farMeshes[i],wood?bark:leaves,Far+farVariants[i]));
                    if(wood&&NewCanopy)batches.Add(new Draw(farMeshes[i],bark,Middle+farVariants[i]));
                }
            }
            foreach(var mesh in canopy)
            {
                if(!NewCanopy)break;
                int id=int.Parse(mesh.name.Split('-')[1]);
                if(id==13){grassMesh=mesh;continue;}
                if(id==12)
                {
                    PrepareShrubs(mesh);
                    continue;
                }
                int tier=id<6?Near:id<9?Middle:Far;
                var material=id>=3&&id<6?nearTwigs:nearLeaves;
                batches.Add(new Draw(mesh,material,tier+id%Variants,fullCanopy?tier/Variants+1:0));
            }
            draws=batches.ToArray();
            CrossFade=fullCanopy;
        }

        void PrepareShrubs(Mesh mesh)
        {
            var vegetation=world.transform.Find("Forest and riverbanks");
            if(!vegetation)return;
            shrubMesh=mesh;
            shrubLeaves=new Material(leaves){name="Rounded shrub foliage"};
            shrubLeaves.DisableKeyword("VALLEY_TREE");
            shrubLeaves.SetFloat("_Kind",62);
            foreach(var renderer in vegetation.GetComponentsInChildren<MeshRenderer>())
            {
                var material=renderer.sharedMaterial;
                if(!material||!material.HasProperty("_Kind")||material.GetFloat("_Kind")!=4||
                   !renderer.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||!filter.sharedMesh.isReadable)continue;
                var source=filter.sharedMesh;
                var vertices=source.vertices;
                var indices=source.triangles;
                if(vertices.Length%4!=0||indices.Length!=vertices.Length/4*6)continue;
                var instances=new Matrix4x4[vertices.Length/4];
                bool cards=true;
                for(int j=0;j<instances.Length;j++)
                {
                    int v=j*4,t=j*6;
                    if(indices[t]!=v||indices[t+1]!=v+2||indices[t+2]!=v+1||
                       indices[t+3]!=v||indices[t+4]!=v+3||indices[t+5]!=v+2)
                    {
                        cards=false;
                        break;
                    }
                    var a=filter.transform.TransformPoint(vertices[v]);
                    var b=filter.transform.TransformPoint(vertices[v+1]);
                    var c=filter.transform.TransformPoint(vertices[v+2]);
                    var d=filter.transform.TransformPoint(vertices[v+3]);
                    var horizontal=b-a;
                    var center=(a+b+c+d)*.25f;
                    var span=horizontal.magnitude;
                    var rotation=Quaternion.LookRotation(Vector3.Cross(horizontal,Vector3.up));
                    instances[j]=Matrix4x4.TRS(center,rotation,new Vector3(span,(d-a).magnitude*1.12f,span*.76f));
                }
                if(!cards||instances.Length==0)continue;
                var bounds=renderer.bounds;
                bounds.Expand(4);
                shrubBounds.Add(bounds);
                shrubTiles.Add(instances);
                ReplacedShrubCards+=instances.Length;
                renderer.enabled=false;
            }
        }

        internal int CourtyardTufts {get; private set;}

        // Keep one contiguous visible set across cells and reuse it for both meshes.
        readonly List<Matrix4x4> visibleTufts=new(4092);

        void SubmitTufts(RenderParams patch)
        {
            for(int start=0;start<visibleTufts.Count;start+=1023){
                int count=Mathf.Min(1023,visibleTufts.Count-start);
                Graphics.RenderMeshInstanced(patch,ferns,0,visibleTufts,count,start);
                if(grassMesh)Graphics.RenderMeshInstanced(patch,grassMesh,0,visibleTufts,count,start);
            }
        }

        void PrepareGroundcover()
        {
            if(!grassMesh)return;
            var terrain=world.transform.Find("Terrain");
            if(!terrain)return;
            var cells=new Dictionary<Vector2Int,List<Matrix4x4>>();
            var random=new System.Random(82612);
            foreach(var tree in world.Map.forestTrees)
            {
                for(int plant=0;plant<4;plant++)
                {
                    float x=tree.x+(float)random.NextDouble()*5-2.5f;
                    float z=-tree.z+(float)random.NextDouble()*5-2.5f;
                    var ray=new Ray(new Vector3(x,tree.y+3,z),Vector3.down);
                    if(!Physics.Raycast(ray,out var hit,7,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        ||!hit.transform.IsChildOf(terrain)||hit.normal.y<.55f||world.Map.RiverAbove(hit.point))continue;
                    var key=new Vector2Int(Mathf.FloorToInt(x/18),Mathf.FloorToInt(z/18));
                    if(!cells.TryGetValue(key,out var plants))cells.Add(key,plants=new List<Matrix4x4>());
                    float scale=.68f+(float)random.NextDouble()*.92f;
                    var rotation=Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(0,(float)random.NextDouble()*360,0);
                    plants.Add(Matrix4x4.TRS(hit.point-hit.normal*.018f,rotation,Vector3.one*scale));
                }
            }
            // Seed tuft clusters along the flanks of the Chaeun granite corridor.
            var groveRandom=new System.Random(31866);
            var along=new Vector3(-11,0,8).normalized;
            var lateral=Vector3.Cross(Vector3.up,along);
            for(int cluster=0;cluster<164;cluster++){
                float Next()=>(float)groveRandom.NextDouble();
                float side=(cluster%2==0?1:-1)*(1.45f+Next()*8);
                var centre=new Vector3(-163.781f,26,-454.257f)+along*(Next()*24-2)+lateral*side;
                for(int k=0;k<6;k++){
                    var point=centre+new Vector3(Next()-.5f,0,Next()-.5f);
                    if(!Physics.Raycast(point,Vector3.down,out var hit,32,Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)||!hit.transform.IsChildOf(terrain)||hit.normal.y<.52f)continue;
                    var key=new Vector2Int(Mathf.FloorToInt(point.x/18),Mathf.FloorToInt(point.z/18));
                    if(!cells.TryGetValue(key,out var plants))cells.Add(key,plants=new List<Matrix4x4>());
                    var rot=Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(0,Next()*360,0);
                    plants.Add(Matrix4x4.TRS(hit.point-hit.normal*.018f,rot,Vector3.one*(.4f+Next()*.62f)));
                }
            }
            // Regrow low ground cover around former tree roots, leaving paving and structures clear.
            var meadow=new System.Random(16200);
            foreach(var root in world.ClearingRoots)
            {
                for(int i=0;i<42;i++)
                {
                    float angle=(float)meadow.NextDouble()*Mathf.PI*2;
                    float radius=Mathf.Sqrt((float)meadow.NextDouble())*2.65f;
                    var origin=root+new Vector3(Mathf.Sin(angle)*radius,3,Mathf.Cos(angle)*radius);
                    if(!Physics.Raycast(origin,Vector3.down,out var hit,7,Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)||!hit.transform.IsChildOf(terrain)||
                        hit.normal.y<.72f||world.Map.RiverAbove(hit.point))continue;
                    var key=new Vector2Int(Mathf.FloorToInt(origin.x/18),Mathf.FloorToInt(origin.z/18));
                    if(!cells.TryGetValue(key,out var plants))cells.Add(key,plants=new List<Matrix4x4>());
                    var rot=Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(0,angle*Mathf.Rad2Deg,0);
                    float size=.8f+(float)meadow.NextDouble()*.88f;
                    plants.Add(Matrix4x4.TRS(hit.point-hit.normal*.018f,rot,new Vector3(size,size*.75f,size)));
                    CourtyardTufts++;
                }
            }
            // Low shrubs follow the new slopes, grouped around hollows and rock margins.
            if(shrubMesh)
            {
                var shrubs=new List<Matrix4x4>();
                for(int i=0;i<370;i++)
                {
                    float Next()=>(float)random.NextDouble();
                    float x=-325+Next()*129;
                    float z=i%3==0?-494+Next()*17:-554+(x+286)*.23f+Next()*16;
                    for(int j=0;j<8;j++)
                    {
                        var origin=new Vector3(x+Next()*6-3,44,z+Next()*5-2.5f);
                        if(!Physics.Raycast(origin,Vector3.down,out var hit,36,Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore)||!hit.transform.IsChildOf(terrain)||
                            hit.normal.y>.972f||hit.normal.y<.57f||hit.point.y<9)continue;
                        float span=.55f+Next()*1.62f;
                        shrubs.Add(Matrix4x4.TRS(hit.point+Vector3.up*(span*.12f),
                            Quaternion.Euler(0,Next()*360,0),new Vector3(span,span*.77f,span*.9f)));
                    }
                }
                if(shrubs.Count>0)
                {
                    var bounds=new Bounds(shrubs[0].GetColumn(3),Vector3.zero);
                    foreach(var shrub in shrubs)bounds.Encapsulate((Vector3)shrub.GetColumn(3));
                    bounds.Expand(5);
                    shrubBounds.Add(bounds);
                    shrubTiles.Add(shrubs.ToArray());
                    Debug.Log($"Chaeun slope shrubs: {shrubs.Count}");
                }
            }
            foreach(var plants in cells.Values)
            {
                var bounds=new Bounds(plants[0].GetColumn(3),Vector3.zero);
                foreach(var plant in plants)bounds.Encapsulate((Vector3)plant.GetColumn(3));
                bounds.Expand(2);
                grassTiles.Add((plants.ToArray(),bounds));
            }
        }

        Mesh roots,ferns;
        readonly Mesh[] branches=new Mesh[4];
        readonly int[] branchCounts=new int[4];
        int rootCount;
        readonly Matrix4x4[] cachedRoots=new Matrix4x4[1023];
        readonly int[] detailTrees=new int[1023];
        readonly Matrix4x4[][] branchInstances=new Matrix4x4[4][];
        Material understory;
        readonly List<(Bounds bounds,int[] indices)> stands=new();

        void PrepareInstances()
        {
            // Shrub cards can be cached before ValleyWorld.Start grades the river.
            // Filter the final draw lists after both components have started.
            if(world.Map.riffles!=null)
            {
                int removed=0;
                for(int i=0;i<shrubTiles.Count;i++)
                {
                    var batch=shrubTiles[i];
                    shrubTiles[i]=Array.FindAll(batch,m=>!world.Map.riffles.Clear(m.GetColumn(3)));
                    removed+=batch.Length-shrubTiles[i].Length;
                }
                Debug.Log("River shrub instances removed "+removed);
            }
            PrepareGroundcover();
            var detail=Resources.LoadAll<Mesh>("HwayangSites");
            roots=Array.Find(detail,m=>m.name=="ValleyMesh-72-0");
            ferns=Array.Find(detail,m=>m.name=="ValleyMesh-73-0");
            for(int j=0;j<branches.Length;j++){
                int id=j==0?75:94+j;
                branches[j]=Array.Find(detail,m=>m.name==$"ValleyMesh-{id}-0");
                branchInstances[j]??=new Matrix4x4[detailTrees.Length];
            }
            var curvedGrass=Array.Find(detail,m=>m.name=="ValleyMesh-74-0");
            if(curvedGrass)grassMesh=curvedGrass;
            understory=new Material(bark){enableInstancing=true};
            understory.DisableKeyword("VALLEY_TREE");
            understory.SetFloat("_Kind",86);
            understory.SetFloat("_Cull",0);
            understory.SetColor("_BaseColor",Color.white);
            var main=Array.FindAll(world.Map.forestTrees,tree=>!ValleyMeasuredRelief.InChannel(world.ExtendedChannel,tree));
            recipe=new ValleyManifest.Tree[main.Length+world.OuterTrees.Length];
            Array.Copy(main,recipe,main.Length);
            Array.Copy(world.OuterTrees,0,recipe,main.Length,world.OuterTrees.Length);
            trees=new Matrix4x4[recipe.Length];
            var cells=new Dictionary<Vector2Int,List<int>>();
            stands.Clear();
            burned=null;
            visible=new Matrix4x4[counts.Length][];
            reusable=false;
            habits=new byte[recipe.Length];
            var capacities=new int[counts.Length];
            for(int i=0;i<recipe.Length;i++)
            {
                var t=recipe[i];
                int habit=t.variant+3*Mathf.FloorToInt(3*Mathf.Repeat(t.x*.618f+t.z*.787f,1));
                habits[i]=(byte)habit;
                capacities[Trunk+habit]++;
                capacities[Near+t.variant]++;
                capacities[Middle+t.variant]++;
                capacities[Far+t.variant]++;
                capacities[Horizon+t.variant]++;
            }
            for(int i=0;i<visible.Length;i++)visible[i]=new Matrix4x4[capacities[i]];
            for(int i=0;i<trees.Length;i++)
            {
                var tree=recipe[i];
                var key=new Vector2Int(Mathf.FloorToInt(tree.x/40),Mathf.FloorToInt(tree.z/40));
                if(!cells.TryGetValue(key,out var cell))cells.Add(key,cell=new List<int>());
                cell.Add(i);
                trees[i]=Matrix4x4.TRS(new Vector3(tree.x,tree.y-.035f,-tree.z),ValleyManifest.Turn(tree.angle),
                    new Vector3(tree.height*tree.width*1.26f,tree.height,tree.height*tree.width*1.26f));
            }
            foreach(var cell in cells.Values)
            {
                var bounds=new Bounds(trees[cell[0]].GetColumn(3),Vector3.zero);
                foreach(int i in cell)
                {
                    var t=recipe[i];
                    bounds.Encapsulate(new Bounds(new Vector3(t.x,t.y+t.height*.55f,-t.z),Vector3.one*(1.7f*t.height)));
                }
                stands.Add((bounds,cell.ToArray()));
            }
        }

        void Render(ScriptableRenderContext context,Camera camera)
        {
            if(!camera||!world||world.OuterTrees==null||draws==null)return;
            if(trees==null)PrepareInstances();
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            var eye=camera.transform.position;
            float altitude=Mathf.InverseLerp(55,430,eye.y);
            float maxDistance=Mathf.Lerp((CrossFade?950:420)*DetailFactor,1250,altitude);
            float nearDistance=(NewCanopy?27:48)*DetailFactor;
            float middleDistance=64*DetailFactor;
            var bands=new Vector4(21,33,55,73)*DetailFactor;
            var squared=Vector4.Scale(bands,bands);
            // Reuse only the instance selection. Wind, lighting and draw submission stay live.
            // Compare to the last full cull, never the last frame. Tiny hand-held
            // camera movements should not rescan the entire forest. Compare plane
            // offsets at the original eye so world position cannot amplify yaw.
            bool same=reusable&&(previousEye-eye).sqrMagnitude<.0016f&&previousDetail==DetailFactor;
            for(int j=0;same&&j<planes.Length;j++)
                same=(planes[j].normal-previousPlanes[j].normal).sqrMagnitude<.00000016f&&
                    Mathf.Abs(planes[j].GetDistanceToPoint(previousEye)-previousPlanes[j].GetDistanceToPoint(previousEye))<.06f;
            if(!same)
            {
                Array.Copy(planes,previousPlanes,planes.Length);
                // Cover the 0.06 m offset and 0.0004 rad drift out to the far stands.
                for(int j=0;j<planes.Length;j++){
                    paddedPlanes[j]=planes[j];
                    paddedPlanes[j].distance+=.08f+.0004f*(maxDistance+Mathf.Abs(eye.y)+240);
                }
                previousEye=eye;
                previousDetail=DetailFactor;
                reusable=true;
                Array.Clear(counts,0,counts.Length);
                VisibleTransitions=0;
                detailCount=0;
                // Preserve the horizontal range test even when looking down from altitude.
                foreach(var stand in stands)
                {
                    var projected=new Vector3(eye.x,stand.bounds.center.y,eye.z);
                    if(stand.bounds.SqrDistance(projected)>maxDistance*maxDistance||
                        !GeometryUtility.TestPlanesAABB(paddedPlanes,stand.bounds))continue;
                    // A plane that contains the entire stand cannot reject any of its crowns.
                    int mask=0;
                    var center=stand.bounds.center;
                    var extents=stand.bounds.extents;
                    for(int j=0;j<planes.Length;j++)
                    {
                        var normal=planes[j].normal;
                        float radius=Mathf.Abs(normal.x)*extents.x+Mathf.Abs(normal.y)*extents.y+Mathf.Abs(normal.z)*extents.z;
                        if(paddedPlanes[j].GetDistanceToPoint(center)<radius)mask|=1<<j;
                    }
                    foreach(int i in stand.indices)
                    {
                        var tree=recipe[i];
                        if(burned!=null&&burned[i]&&CrossFade)
                        {
                            if((new Vector3(tree.x,tree.y,-tree.z)-eye).sqrMagnitude<145*145)Register(Trunk+habits[i],i);
                            continue;
                        }
                        var crown=new Vector3(tree.x,tree.y+tree.height*.55f,-tree.z);
                        var delta=crown-eye;
                        float horizontal=delta.x*delta.x+delta.z*delta.z;
                        if(horizontal>maxDistance*maxDistance)continue;
                        if(horizontal<42*42&&detailCount<detailTrees.Length)detailTrees[detailCount++]=i;
                        bool inside=true;
                        for(int j=0;j<planes.Length;j++)
                        {
                            if((mask&(1<<j))==0||paddedPlanes[j].GetDistanceToPoint(crown)>=-tree.height*.85f)continue;
                            inside=false;
                            break;
                        }
                        if(!inside)continue;
                        float distance=delta.sqrMagnitude;
                        if(!CrossFade)
                        {
                            int lod=distance<nearDistance*nearDistance?Near:
                                NewCanopy&&distance<middleDistance*middleDistance?Middle:Far;
                            Register(lod+tree.variant,i);
                            continue;
                        }
                        // Individual twigs and trunks are sub-pixel on the outer slopes.
                        float horizonDistance=145*DetailFactor+tree.variant*5;
                        if(distance>horizonDistance*horizonDistance)
                        {
                            Register(Horizon+tree.variant,i);
                            continue;
                        }
                        Register(Trunk+habits[i],i);
                        if(distance<squared.y)Register(Near+tree.variant,i);
                        if(distance>squared.x&&distance<squared.w)Register(Middle+tree.variant,i);
                        if(distance>squared.z)Register(Far+tree.variant,i);
                        if((distance>squared.x&&distance<squared.y)||(distance>squared.z&&distance<squared.w))VisibleTransitions++;
                    }
                }

                VisibleNear=counts[0]+counts[1]+counts[2];
                VisibleFar=counts[3]+counts[4]+counts[5]+counts[6]+counts[7]+counts[8]+counts[Horizon]+counts[Horizon+1]+counts[Horizon+2];
            }
            foreach(var draw in draws)
            {
                int count=counts[draw.group];
                if(count==0)continue;
                drawProperties.SetFloat("_CanopyFade",draw.fade);
                drawProperties.SetVector("_CanopyDistances",bands);
                drawProperties.SetVector("_CanopyEye",eye);
                var parameters=new RenderParams(draw.material)
                {
                    camera=camera,receiveShadows=true,matProps=drawProperties,
                    shadowCastingMode=draw.group<Far||(draw.group>=Trunk&&draw.group<Horizon)?ShadowCastingMode.On:ShadowCastingMode.Off,
                    worldBounds=new Bounds(new Vector3(0,80,-100),new Vector3(5900,1500,5900))
                };
                for(int offset=0;offset<count;offset+=1023)
                    Graphics.RenderMeshInstanced(parameters,draw.mesh,0,visible[draw.group],Mathf.Min(1023,count-offset),offset);
            }
            if(roots&&ferns){
                // Near instances are keyed to the original deterministic tree positions.
                if(!same){
                    Array.Clear(branchCounts,0,branchCounts.Length);
                    int total=0;
                    for(int j=0;j<detailCount;j++){
                        var tree=recipe[detailTrees[j]];
                        if(Down(tree))continue;
                        var at=new Vector3(tree.x,tree.y-.03f,-tree.z);
                        float d=(at-eye).sqrMagnitude;
                        if(d>42*42||!GeometryUtility.TestPlanesAABB(planes,new Bounds(at+Vector3.up*3,Vector3.one*9)))continue;
                        float metres=Mathf.Sqrt(d);
                        if(d<24*24&&tree.height>4.4f){
                            int fan=detailTrees[j]&3;
                            float growth=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(17,24,metres));
                            // Retain the original clearance below the lowest boughs.
                            float habit=Mathf.Repeat(tree.x*.717f+tree.z*.293f,1f);
                            float spread=Mathf.Clamp(tree.height*.135f,.77f,1.69f)*(.86f+.14f*habit);
                            branchInstances[fan][branchCounts[fan]++]=Matrix4x4.TRS(at,ValleyManifest.Turn(tree.angle+habit*3.7f),
                                new Vector3(spread*growth,Mathf.Clamp(tree.height*.092f,.84f,1.49f)*(1.22f-.22f*habit),spread*growth));
                            if(tree.height>6.3f&&d<22*22){
                                fan=(fan+1+(int)(habit*3))&3;
                                float size=spread*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,22,metres)));
                                branchInstances[fan][branchCounts[fan]++]=Matrix4x4.TRS(at,ValleyManifest.Turn(tree.angle+1.18f+habit*2.23f),
                                    new Vector3(size,tree.height*(.151f+.048f*habit),size));
                            }
                        }
                        float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(28,42,metres));
                        float scale=Mathf.Clamp(tree.height*tree.width*2.9f,.68f,1.68f);
                        var normal=tree.groundNormal;
                        if(normal.y<.48f)continue;
                        var tilt=Quaternion.FromToRotation(Vector3.up,normal);
                        cachedRoots[total++]=Matrix4x4.TRS(at-Vector3.up*((1-fade)*.6f+.045f+(1-normal.y)*.22f),tilt*ValleyManifest.Turn(tree.angle),
                            Vector3.one*scale);
                        if(total==cachedRoots.Length)break;
                    }
                    rootCount=total;
                }
                var patch=new RenderParams(understory){camera=camera,receiveShadows=true,
                    shadowCastingMode=ShadowCastingMode.Off,worldBounds=new Bounds(eye,Vector3.one*100)};
                for(int j=0;j<branches.Length;j++)
                    if(branchCounts[j]>0&&branches[j])Graphics.RenderMeshInstanced(patch,branches[j],0,branchInstances[j],branchCounts[j]);
                if(rootCount>0){
                    var rootPass=patch;
                    rootPass.material=bark;
                    Graphics.RenderMeshInstanced(rootPass,roots,0,cachedRoots,rootCount);
                }
                // Share one culling pass and one matrix batch for both understory meshes.
                if(!same){
                    visibleTufts.Clear();
                    float range=27*DetailFactor;
                    float outer=range*range,inner=outer*(.63f*.63f);
                    foreach(var tile in grassTiles){
                        if(tile.bounds.SqrDistance(eye)>outer||!GeometryUtility.TestPlanesAABB(planes,tile.bounds))continue;
                        foreach(var plant in tile.instances){
                            Vector3 centre=plant.GetColumn(3);
                            float d=(centre-eye).sqrMagnitude;
                            if(d>=outer)continue;
                            if(d<=inner){visibleTufts.Add(plant);continue;}
                            float scale=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(range*.63f,range,Mathf.Sqrt(d)));
                            var faded=plant;
                            faded.m00*=scale;faded.m01*=scale;faded.m02*=scale;
                            faded.m10*=scale;faded.m11*=scale;faded.m12*=scale;
                            faded.m20*=scale;faded.m21*=scale;faded.m22*=scale;
                            visibleTufts.Add(faded);
                        }
                    }
                }
                SubmitTufts(patch);
            }
            if(!shrubMesh)return;
            float shrubNear=82*DetailFactor;
            float shrubFar=125*DetailFactor;
            drawProperties.SetFloat("_CanopyFade",4);
            drawProperties.SetVector("_CanopyDistances",new Vector4(shrubNear,shrubFar,shrubNear,shrubFar));
            for(int i=0;i<shrubTiles.Count;i++)
            {
                var bounds=shrubBounds[i];
                if(bounds.SqrDistance(eye)>shrubFar*shrubFar||!GeometryUtility.TestPlanesAABB(planes,bounds))continue;
                var parameters=new RenderParams(shrubLeaves)
                {
                    camera=camera,receiveShadows=true,matProps=drawProperties,shadowCastingMode=ShadowCastingMode.Off,worldBounds=bounds
                };
                var instances=shrubTiles[i];
                for(int offset=0;offset<instances.Length;offset+=1023)
                    Graphics.RenderMeshInstanced(parameters,shrubMesh,0,instances,Mathf.Min(1023,instances.Length-offset),offset);
            }
        }

        void Register(int group,int index)=>visible[group][counts[group]++]=trees[index];

        void OnDestroy()
        {
            if(understory)Destroy(understory);
            if(nearLeaves)Destroy(nearLeaves);
            if(nearTwigs)Destroy(nearTwigs);
            if(shrubLeaves)Destroy(shrubLeaves);
            if(bark)Destroy(bark);
            if(leaves)Destroy(leaves);
        }
    }
}
