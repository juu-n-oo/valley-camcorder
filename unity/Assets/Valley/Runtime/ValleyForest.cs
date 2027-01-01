using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed partial class ValleyForest : MonoBehaviour
    {
        public ValleyWorld world;
        public Mesh[] nearMeshes,farMeshes;
        public int[] nearVariants,farVariants;
        public Material bark,leaves;

        const int Variants=3, Near=0, Middle=3, Far=6, Trunk=9, Horizon=18, Approach=21;
        static bool CrownFlag(string name)=>Array.IndexOf(Environment.GetCommandLineArgs(),name)>=0;
        internal static readonly bool compareCanopy=CrownFlag("--crown-compare");
        static readonly bool walkingCanopy=!CrownFlag("--legacy-crown-tiers");
        static readonly bool cleanTwigs=CrownFlag("--crown-shade");
        static readonly bool castCrown=CrownFlag("--cast-crown");
        readonly Mesh[] silhouette=new Mesh[6];
        readonly Mesh[] shadowCrown=new Mesh[Variants];
        readonly Mesh[] reachCrown=new Mesh[3*Variants];
        internal static readonly bool compareReach=CrownFlag("--reach-compare");
        static readonly bool shapeReach=!CrownFlag("--full-outer-crown");
        bool reachReady;
        static readonly bool simpleShade=!CrownFlag("--full-tree-shadows");
        bool castsReady;
        internal static readonly bool compareShade=CrownFlag("--shade-compare");
        static readonly bool uniqueShade=!CrownFlag("--separate-crown-shadows");
        bool cachedShade;
        readonly int[] shadeCounts=new int[Variants];
        readonly Matrix4x4[][] shadePoses=new Matrix4x4[Variants][];
        bool transitionReady;
        float cachedTier=-1;
        // The transition mesh has all the same leaves and stems, but fewer
        // cross-sections. Wide-angle walking views use a complementary pair
        // of the same dither tests as the next distance band.
        float CrownExtent(Camera camera){
            if(!transitionReady||!CrossFade||camera.orthographic)return 0;
            bool testing=RenderProbe is ValleyTape.RenderGroup.FieldCrown or ValleyTape.RenderGroup.LeafShadow or ValleyTape.RenderGroup.ShadowMesh;
            if(compareCanopy?!testing:!walkingCanopy)return 0;
            if(camera.fieldOfView<42)return 0;
            float size=camera.pixelHeight*(.5f/Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f));
            return Mathf.Clamp(size*.018f,11,20.5f)*DetailFactor;
        }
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
        readonly int[] counts=new int[Spray+Habits];
        byte[] habits;
        readonly Plane[] previousPlanes=new Plane[6];
        readonly Plane[] paddedPlanes=new Plane[6];
        // Cache only the candidate tiles, never final visibility or plant
        // transforms. The margin encloses the camera's entire reuse sphere.
        readonly List<int> nearbyGrass=new(128), nearbyShrubs=new(128);
        int grassSet=-1,shrubSet=-1;
        Vector3 coverCenter;
        float coverDetail=-1;
        static readonly bool testGrove=Array.IndexOf(Environment.GetCommandLineArgs(),"--compare-grove")>=0;
        static readonly bool groveRing=testGrove||!CrownFlag("--legacy-grove-scan");
        int coverChecks,coverMisses;

        void PrepareCover(Vector3 eye)
        {
            const float margin=8;
            if(grassSet==grassTiles.Count&&shrubSet==shrubBounds.Count&&coverDetail==DetailFactor&&
               (eye-coverCenter).sqrMagnitude<margin*margin)return;
            coverDetail=DetailFactor;coverCenter=eye;
            grassSet=grassTiles.Count;shrubSet=shrubBounds.Count;
            nearbyGrass.Clear();nearbyShrubs.Clear();
            float range=27*DetailFactor+margin+.05f;
            for(int k=0;k<grassSet;k++)
                if(grassTiles[k].bounds.SqrDistance(eye)<=range*range)nearbyGrass.Add(k);
            range=125*DetailFactor+margin+.05f;
            for(int k=0;k<shrubSet;k++)
                if(shrubBounds[k].SqrDistance(eye)<=range*range)nearbyShrubs.Add(k);
        }
        void CheckCover(Vector3 eye){
            int g=0,s=0;
            float range=27*DetailFactor;
            for(int k=0;k<grassSet;k++){
                if(grassTiles[k].bounds.SqrDistance(eye)>range*range)continue;
                g++;if(!nearbyGrass.Contains(k))coverMisses++;
            }
            range=125*DetailFactor;
            for(int k=0;k<shrubSet;k++){
                if(shrubBounds[k].SqrDistance(eye)>range*range)continue;
                s++;if(!nearbyShrubs.Contains(k))coverMisses++;
            }
            if(++coverChecks%100==1)Debug.Log($"GROVE-TEST n={coverChecks} missed={coverMisses} grass={g}/{nearbyGrass.Count}/{grassSet} shrubs={s}/{nearbyShrubs.Count}/{shrubSet}");
        }
        Vector3 previousEye;
        float previousDetail;
        int detailCount;
        bool reusable;
        bool[] burned;
        readonly HashSet<ValleyManifest.Tree> down=new();
        internal bool Down(ValleyManifest.Tree tree)=>down.Contains(tree);
        // Measured from 27.50 s in the reference. The first wood cracks start at
        // +0.56 s, the crown sweeps through the brush, then the trunk lands at +3.176 s.
        internal static readonly AnimationCurve fallAngle=new(
            new Keyframe(0,0,0,4),new Keyframe(.5f,7,16,16),
            new Keyframe(1,16,19,19),new Keyframe(1.5f,27,24,24),
            new Keyframe(2,43,34,34),new Keyframe(2.5f,62,41,41),
            new Keyframe(3,84,42,42),new Keyframe(3.176f,91,26,0),
            new Keyframe(3.32f,88,0,0),new Keyframe(3.57f,89,0,0));
        internal void Fell(ValleyManifest.Tree tree,Vector3 direction,ValleyAudio sound,bool struck=false)
        {
            if(trees==null)PrepareInstances();
            int index=Array.IndexOf(recipe,tree);
            if(index<0||!down.Add(tree))return;
            StartCoroutine(FieldTrace.Sample("Forest.Tip",Tip(index,direction,sound,struck)));
        }
        System.Collections.IEnumerator Tip(int index,Vector3 direction,ValleyAudio sound,bool struck)
        {
            var tree=recipe[index];
            var standing=trees[index];
            Vector3 root=standing.GetColumn(3);
            var fall=Unseat(index,root,sound);
            var horizontal=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            if(horizontal.sqrMagnitude<.1f)horizontal=Vector3.forward;
            var axis=Vector3.Cross(Vector3.up,horizontal);
            float slope=Mathf.Asin(Mathf.Clamp(Vector3.Dot(tree.groundNormal,horizontal),-.38f,.38f))*Mathf.Rad2Deg;
            float rate=Mathf.Lerp(1.18f,.97f,Mathf.InverseLerp(4,12,tree.height));
            var voice=sound?sound.TreeFall(root+Vector3.up,rate):null;
            // Move the same collider with the same visible stem throughout.
            // Remove only its own triangles in the old standing-tree tile.
            world.RemoveTrunk(tree);
            float settle=SettleTilt(fall,horizontal,89+slope);
            fall.log.enabled=true;
            float t=0;
            while(true){
                float angle=fallAngle.Evaluate(t)*settle/89;
                var turn=Quaternion.AngleAxis(angle,axis);
                PoseBole(fall,standing,turn,Mathf.SmoothStep(0,1,angle/68));
                if(t>=3.57f)break;
                yield return null;
                t=Mathf.Max(t+Time.deltaTime*(struck?5.7f:rate),voice&&voice.isPlaying&&!AudioListener.pause?voice.time:0);
            }
            fall.mass.settled=true;fall.active=true;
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
            RootStock();
            leaves.EnableKeyword("VALLEY_TREE");
            nearLeaves=new Material(leaves){name="Near broadleaf foliage"};
            nearTwigs=new Material(bark){name="Flexible near broadleaf twigs"};
            var canopy=Resources.LoadAll<Mesh>("HwayangNearCanopy");
            NewCanopy=canopy.Length==9||canopy.Length==13||canopy.Length==14;
            bool fullCanopy=canopy.Length>=13;
            thicket=fullCanopy&&LoadWoodland();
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
                    if(thicket)batches.Add(new Draw(woodland[8+habit],nearLeaves,Spray+habit,1));
                    else
                    {
                        var tips=Array.Find(timber,m=>m.name==$"ValleyMesh-{86+habit}-0");
                        if(tips)batches.Add(new Draw(tips,nearLeaves,Trunk+habit));
                    }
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
            if(fullCanopy&&(walkingCanopy||compareCanopy||castCrown)){
                var reduced=Resources.LoadAll<Mesh>("HwayangCanopyTransition");
                var seen=0;
                foreach(var mesh in reduced){
                    var fields=mesh.name.Split('-');
                    if(fields.Length<3||!int.TryParse(fields[1],out var id)||id<0||id>=6||
                        (seen&(1<<id))!=0||mesh.vertexCount==0)continue;
                    seen|=1<<id;
                    silhouette[id]=mesh;
                    batches.Add(new Draw(mesh,id<3?nearLeaves:nearTwigs,Approach+id%3,2));
                }
                transitionReady=seen==63;
                if(!transitionReady)Debug.LogWarning("Missing transition crown, keeping full near geometry.");
            }
            if(fullCanopy&&(simpleShade||compareCanopy)){
                var forms=Resources.LoadAll<Mesh>("HwayangPenumbra");
                for(int variant=0;variant<Variants;variant++)
                    shadowCrown[variant]=Array.Find(forms,m=>m.name==$"ValleyMesh-{variant}-52");
                castsReady=Array.TrueForAll(shadowCrown,m=>m&&m.GetIndexCount(0)>0);
                Debug.Log($"CANOPY light forms={forms.Length} usable={castsReady}");
            }
            if(fullCanopy&&(shapeReach||compareReach)){
                var tiers=Resources.LoadAll<Mesh>("HwayangReach");
                for(int i=0;i<reachCrown.Length;i++)
                    reachCrown[i]=Array.Find(tiers,m=>m.name==$"ValleyMesh-{i}-52");
                reachReady=Array.TrueForAll(reachCrown,m=>m&&m.GetIndexCount(0)>0);
                Debug.Log($"CANOPY outer meshes={tiers.Length} ready={reachReady}");
            }
            draws=batches.ToArray();
            CrossFade=fullCanopy;
            PrepareFans();
            if(compareFans)Debug.Log($"BRANCH partSets={partitions.Count} ready={readyFans}");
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
            if(!thicket)foreach(var tree in world.Map.forestTrees)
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
            if(thicket)SeatWoodland(terrain,cells);
            foreach(var plants in cells.Values)
            {
                var bounds=new Bounds(plants[0].GetColumn(3),Vector3.zero);
                foreach(var plant in plants)bounds.Encapsulate((Vector3)plant.GetColumn(3));
                bounds.Expand(herbVariety?3.83f:2);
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
            var spread=Resources.LoadAll<Mesh>("HwayangRootSpread");
            roots=Array.Find(spread,m=>m.name=="ValleyMesh-72-0");
            if(!roots)roots=Array.Find(detail,m=>m.name=="ValleyMesh-72-0");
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
            if(thicket)
            {
                herb=new Material(understory){name="Ground herbs, litter and deadwood"};
                herb.SetFloat("_Kind",88);
            }
            var main=Array.FindAll(world.Map.forestTrees,tree=>!ValleyMeasuredRelief.InChannel(world.ExtendedChannel,tree));
            recipe=new ValleyManifest.Tree[main.Length+world.OuterTrees.Length];
            Array.Copy(main,recipe,main.Length);
            Array.Copy(world.OuterTrees,0,recipe,main.Length,world.OuterTrees.Length);
            SurveyBiomes();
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
                if(thicket)capacities[Spray+habit]++;
                capacities[Near+t.variant]++;
                capacities[Middle+t.variant]++;
                capacities[Far+t.variant]++;
                capacities[Horizon+t.variant]++;
                if(transitionReady)capacities[Approach+t.variant]++;
            }
            for(int i=0;i<visible.Length;i++)visible[i]=new Matrix4x4[capacities[i]];
            // Bound the pool by the actual stand population. The small
            // initial allocation holds the normal 33 m field of view.
            if(castsReady&&(uniqueShade||compareShade))
                for(int v=0;v<Variants;v++)shadePoses[v]=new Matrix4x4[Mathf.Min(128,capacities[v])];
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

        static readonly int FollowCentre=Shader.PropertyToID("_ValleyFollowCentre");
        ValleyPlayer localPlayer;
        ValleyYunmi localAvatar;
        // Only the local gameplay view clears its near brush. Keep mirrors,
        // distant cover and the shadow map independent of the camera offset.
        void SetBrushFocus(Camera camera,Vector3 eye)
        {
            if(!localPlayer)
            {
                localPlayer=FindAnyObjectByType<ValleyPlayer>();
                if(localPlayer)localAvatar=localPlayer.GetComponent<ValleyYunmi>();
            }
            Vector4 focus=Vector4.zero;
            if(localPlayer&&camera==localPlayer.view&&localAvatar&&localAvatar.ThirdPerson)
            {
                var target=localPlayer.transform.position+Vector3.up*(localPlayer.Prone?.23f:.49f);
                float distance=(eye-target).sqrMagnitude;
                if(distance>.12f&&distance<30)
                    focus=new Vector4(target.x,target.y,target.z,localPlayer.Prone?.41f:.61f);
            }
            else if(localPlayer&&camera==localPlayer.view&&localAvatar&&
                (eye-localPlayer.transform.position).sqrMagnitude<3.3f)
            {
                // The viewmodel and the camera form a short capsule. Never
                // turn this into a line-of-sight test through the whole bush.
                var forward=camera.transform.forward;
                var centre=eye+forward*.48f+camera.transform.right*.085f-camera.transform.up*.094f;
                focus=new Vector4(centre.x,centre.y,centre.z,-.22f);
            }
            Shader.SetGlobalVector(FollowCentre,KeepBrush?Vector4.zero:focus);
        }

        internal static ValleyTape.RenderGroup RenderProbe;
        internal static bool ReportTrees,KeepBrush;
        readonly ValleyHouseArmor.GroundPressure groundLoad=new();
        void Render(ScriptableRenderContext context,Camera camera)
        {
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Scene.Forest"):default;
            if(!camera||!world||!world.GroundReady||world.OuterTrees==null||draws==null)return;
            if(trees==null)PrepareInstances();
            if(camera.cullingMask==0||camera.cullingMask==(1<<30))return;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            var eye=camera.transform.position;
            SetBrushFocus(camera,eye);
            if(groveRing){
                PrepareCover(eye);
                if(testGrove&&Time.frameCount%10==0)CheckCover(eye);
            }
            if(RenderProbe==ValleyTape.RenderGroup.Vegetation){reusable=false;return;}
            float altitude=Mathf.InverseLerp(55,430,eye.y);
            float maxDistance=Mathf.Lerp((CrossFade?950:420)*DetailFactor*FieldDisplay.Range,1250,altitude);
            float nearDistance=(NewCanopy?27:48)*DetailFactor;
            float middleDistance=64*DetailFactor;
            var bands=new Vector4(21,33,55,73)*DetailFactor;
            var squared=Vector4.Scale(bands,bands);
            float sprayOuter=48*DetailFactor+.12f;
            var sprayBands=new Vector4(34,48,55,73)*DetailFactor;
            float crownOuter=CrownExtent(camera);
            bool useTier=crownOuter>0;
            bool leafShadows=compareCanopy?RenderProbe==ValleyTape.RenderGroup.LeafShadow:cleanTwigs;
            bool shadowMesh=transitionReady&&camera.fieldOfView>=42&&!camera.orthographic&&
                (compareCanopy?RenderProbe==ValleyTape.RenderGroup.ShadowMesh:castCrown);
            bool compact=castsReady&&!castCrown&&(compareCanopy?
                RenderProbe==ValleyTape.RenderGroup.ShadowMesh:simpleShade);
            // Keep the full creased geometry through optical zoom, in
            // inspection cameras and in close tier. Only the outer bands
            // can exchange their midribs for an equivalent silhouette.
            bool reach=reachReady&&useTier&&camera.fieldOfView>=46&&
                (compareReach?RenderProbe==ValleyTape.RenderGroup.RangeLeaves:shapeReach);
            bool slice=readyFans&&compact&&(compareFans?RenderProbe==ValleyTape.RenderGroup.Forks:useFans);
            bool oneShade=compact&&useTier&&(compareShade?RenderProbe==ValleyTape.RenderGroup.SingleShade:uniqueShade);
            bool storm=readyFans&&Shader.GetGlobalVector(WeatherID).x>.001f;
            float crownInner=crownOuter-3*DetailFactor;
            var approachBands=new Vector4(crownInner,crownOuter,bands.x,bands.y);
            float enter=crownInner-.065f,stop=crownOuter+.065f;
            // Reuse only the instance selection. Wind, lighting and draw submission stay live.
            // Compare to the last full cull, never the last frame. Tiny hand-held
            // camera movements should not rescan the entire forest. Compare plane
            // offsets at the original eye so world position cannot amplify yaw.
            bool same=reusable&&cachedShade==oneShade&&!reevaluateFans&&cachedFans==slice&&cachedWind==storm&&
                cachedTier==crownOuter&&(previousEye-eye).sqrMagnitude<.0016f&&previousDetail==DetailFactor;
            for(int j=0;same&&j<planes.Length;j++)
                same=(planes[j].normal-previousPlanes[j].normal).sqrMagnitude<.00000016f&&
                    Mathf.Abs(planes[j].GetDistanceToPoint(previousEye)-previousPlanes[j].GetDistanceToPoint(previousEye))<.06f;
            if(!same)
            {
                using var culling=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Forest.Sort"):default;
                Array.Copy(planes,previousPlanes,planes.Length);
                // Cover the 0.06 m offset and 0.0004 rad drift out to the far stands.
                for(int j=0;j<planes.Length;j++){
                    paddedPlanes[j]=planes[j];
                    paddedPlanes[j].distance+=.08f+.0004f*(maxDistance+Mathf.Abs(eye.y)+240);
                }
                previousEye=eye;
                previousDetail=DetailFactor;
                cachedTier=crownOuter;
                reusable=true;
                Array.Clear(counts,0,counts.Length);
                cachedShade=oneShade;
                if(oneShade)Array.Clear(shadeCounts,0,shadeCounts.Length);
                ResetFans(slice,storm);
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
                        var crown=tipped!=null&&tipped[i]?tippedCrown[i]:
                            new Vector3(tree.x,tree.y+tree.height*.55f,-tree.z);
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
                        if(thicket&&distance<sprayOuter*sprayOuter)Register(Spray+habits[i],i);
                        if(distance<squared.y){
                            if(oneShade)QueueShade(tree.variant,i);
                            int forkMask=FanMask(i);
                            if(!useTier)QueueCrown(Near+tree.variant,i,forkMask);
                            else {
                                // Keep the CPU test centred on the vertex shader's
                                // transformed origin, including the trunk's buried root.
                                float dy=delta.y-.035f;
                                float crownSq=horizontal+dy*dy;
                                if(crownSq<stop*stop)QueueCrown(Near+tree.variant,i,forkMask);
                                if(crownSq>enter*enter)QueueCrown(Approach+tree.variant,i,forkMask);
                                if(crownSq>crownInner*crownInner&&crownSq<crownOuter*crownOuter)VisibleTransitions++;
                            }
                        }
                        if(distance>squared.x&&distance<squared.w)Register(Middle+tree.variant,i);
                        if(distance>squared.z)Register(Far+tree.variant,i);
                        if((distance>squared.x&&distance<squared.y)||(distance>squared.z&&distance<squared.w))VisibleTransitions++;
                    }
                }

                VisibleNear=counts[0]+counts[1]+counts[2]+counts[Approach]+counts[Approach+1]+counts[Approach+2];
                VisibleFar=counts[3]+counts[4]+counts[5]+counts[6]+counts[7]+counts[8]+counts[Horizon]+counts[Horizon+1]+counts[Horizon+2];
            }
            foreach(var draw in draws)
            {
                int count=counts[draw.group];
                if(count==0)continue;
                var model=reach&&draw.group>=Middle&&draw.group<Trunk?reachCrown[draw.group-Middle]:draw.mesh;
                if(ReportTrees)Debug.Log($"TREE-COST group={draw.group} mesh={model.name} count={count} verts={model.vertexCount} tris={model.GetIndexCount(0)/3}");
                if((RenderProbe==ValleyTape.RenderGroup.Distant&&draw.group>=Horizon&&draw.group<Approach)
                    ||(RenderProbe==ValleyTape.RenderGroup.Crowns&&draw.group>=Middle&&draw.group<Trunk)
                    ||(RenderProbe==ValleyTape.RenderGroup.Stems&&draw.group>=Trunk&&draw.group<Horizon)
                    ||(RenderProbe==ValleyTape.RenderGroup.Nearby&&(draw.group<Middle||draw.group>=Approach)))continue;
                drawProperties.SetFloat("_CanopyFade",draw.fade);
                bool approach=draw.group>=Approach&&draw.group<Spray;
                // All 2,304 leaves are present in each cast. The matching
                // twig geometry is already inside that shadow mesh. Keep the
                // camera, depth and inspection meshes at full resolution.
                bool compactPair=compact&&(approach||draw.group<Middle&&draw.fade==1);
                bool alternate=compactPair||shadowMesh&&draw.group<Middle&&draw.fade==1;
                drawProperties.SetVector("_CanopyDistances",draw.group>=Spray?sprayBands:useTier&&(draw.group<Middle||approach)?approachBands:bands);
                bool shadow=draw.group<Far||(draw.group>=Trunk&&draw.group<Horizon)||
                    (approach&&(!leafShadows||draw.material!=nearTwigs));
                drawProperties.SetVector("_CanopyEye",eye);
                var parameters=new RenderParams(draw.material)
                {
                    camera=camera,receiveShadows=true,matProps=drawProperties,
                    // Let Unity bound each instance group. A single world-
                    // sized box pushed even remote stems into every cascade.
                    shadowCastingMode=shadow&&!alternate?ShadowCastingMode.On:ShadowCastingMode.Off
                };
                // Never use a camera slice to decide what casts a shadow.
                if(!compactPair||!DrawFans(parameters,draw,count)){
                    for(int offset=0;offset<count;offset+=1023)
                        Graphics.RenderMeshInstanced(parameters,model,0,visible[draw.group],Mathf.Min(1023,count-offset),offset);
                }
                if(alternate&&(!compactPair||!oneShade&&draw.material==nearLeaves)){
                    // The shadow view keeps branch tips and leaf plan area.
                    // This uses the identical fade, pose and per-instance wind
                    // input. The main and depth passes keep the full mesh.
                    var caster=compactPair?(reach?reachCrown[2*Variants+draw.group%Variants]:shadowCrown[draw.group%Variants]):
                        silhouette[draw.group+(draw.material==nearTwigs?3:0)];
                    parameters.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                    for(int offset=0;offset<count;offset+=1023)
                        Graphics.RenderMeshInstanced(parameters,caster,0,visible[draw.group],Mathf.Min(1023,count-offset),offset);
                }
            }
            if(oneShade&&RenderProbe!=ValleyTape.RenderGroup.Nearby)
                DrawShade(camera,bands,eye,reach);
            ReportTrees=false;
            if(RenderProbe==ValleyTape.RenderGroup.GroundCover){reusable=false;return;}
            // Re-sort only the shallow planting when a hull rolls through a
            // stationary view. A second camera must evaluate its own set.
            bool sameBrush=!groundLoad.Locate(eye,gameObject)&&same;
            if(roots&&ferns){
                using var detail=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Forest.Detail"):default;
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
                if(!sameBrush){
                    visibleTufts.Clear();
                    float range=27*DetailFactor;
                    float outer=range*range,inner=outer*(.63f*.63f);
                    int tiles=groveRing?nearbyGrass.Count:grassTiles.Count;
                    for(int entry=0;entry<tiles;entry++){
                        var tile=grassTiles[groveRing?nearbyGrass[entry]:entry];
                        if(tile.bounds.SqrDistance(eye)>outer||!GeometryUtility.TestPlanesAABB(planes,tile.bounds))continue;
                        foreach(var plant in tile.instances){
                            Vector3 centre=plant.GetColumn(3);
                            float d=(centre-eye).sqrMagnitude;
                            if(d>=outer)continue;
                            // These sub-metre plants cast no real-time shadows.
                            // A terrain tile can straddle the camera. Reject only
                            // spheres wholly behind a plane, including gusts
                            // and the hysteresis of a reused visibility list.
                            if(herbEye&&thicket){
                                const float extent=1.91f;
                                bool reject=false;
                                for(int j=0;j<planes.Length;j++){
                                    if(planes[j].GetDistanceToPoint(centre)>=-extent)continue;
                                    reject=true;break;
                                }
                                if(reject)continue;
                            }
                            var bent=!groundLoad.Empty&&d<23*23?groundLoad.Press(plant,false):plant;
                            if(d<=inner){visibleTufts.Add(bent);continue;}
                            float scale=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(range*.63f,range,Mathf.Sqrt(d)));
                            var faded=bent;
                            faded.m00*=scale;faded.m01*=scale;faded.m02*=scale;
                            faded.m10*=scale;faded.m11*=scale;faded.m12*=scale;
                            faded.m20*=scale;faded.m21*=scale;faded.m22*=scale;
                            visibleTufts.Add(faded);
                        }
                    }
                }
                if(thicket)Herbs(patch,sameBrush);else SubmitTufts(patch);
            }
            if(!shrubMesh)return;
            float shrubNear=82*DetailFactor;
            float shrubFar=125*DetailFactor;
            drawProperties.SetFloat("_CanopyFade",4);
            drawProperties.SetVector("_CanopyDistances",new Vector4(shrubNear,shrubFar,shrubNear,shrubFar));
            using var shrubs=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Forest.Shrubs"):default;
            int sets=groveRing?nearbyShrubs.Count:shrubTiles.Count;
            if(thicket)
            {
                Hedges(camera,eye,sets,sameBrush,shrubNear,shrubFar);
                return;
            }
            for(int entry=0;entry<sets;entry++)
            {
                int i=groveRing?nearbyShrubs[entry]:entry;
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

        // The near/approach dither uses complementary fractions of the
        // exact same shadow silhouette. The first blend ends before the
        // middle one starts (20.5 vs 21 m). Their union therefore only
        // needs the 21–33 m fade. Keep this independent of branch masks.
        void QueueShade(int v,int i){
            int at=shadeCounts[v]++;
            if(at==shadePoses[v].Length)
                Array.Resize(ref shadePoses[v],Mathf.Min(visible[v].Length,at*2));
            shadePoses[v][at]=tipped!=null&&tipped[i]?twigPose[i]:trees[i];
        }

        void DrawShade(Camera camera,Vector4 bands,Vector3 eye,bool reach){
            drawProperties.SetFloat("_CanopyFade",1);
            drawProperties.SetVector("_CanopyDistances",bands);
            drawProperties.SetVector("_CanopyEye",eye);
            var parameters=new RenderParams(nearLeaves){
                camera=camera,receiveShadows=true,matProps=drawProperties,shadowCastingMode=ShadowCastingMode.ShadowsOnly
            };
            for(int v=0;v<Variants;v++){
                int count=shadeCounts[v];
                if(count==0)continue;
                var model=reach?reachCrown[2*Variants+v]:shadowCrown[v];
                if(ReportTrees)Debug.Log($"TREE-SHADE variant={v} original={counts[v]+counts[Approach+v]} unique={count} tris={model.GetIndexCount(0)/3}");
                for(int offset=0;offset<count;offset+=1023)
                    Graphics.RenderMeshInstanced(parameters,model,0,shadePoses[v],Mathf.Min(1023,count-offset),offset);
            }
        }

        void Register(int group,int index){
            bool foliage=group<Trunk||group>=Horizon&&group<Spray;
            visible[group][counts[group]++]=foliage&&tipped!=null&&tipped[index]?twigPose[index]:trees[index];
        }

        void OnDestroy()
        {
            FreeFans();
            ReleaseBiomes();
            foreach(var mat in exposed.Values)if(mat)Destroy(mat);
            if(herb)Destroy(herb);
            if(understory)Destroy(understory);
            if(nearLeaves)Destroy(nearLeaves);
            if(nearTwigs)Destroy(nearTwigs);
            if(shrubLeaves)Destroy(shrubLeaves);
            if(bark)Destroy(bark);
            if(leaves)Destroy(leaves);
        }
    }
}
