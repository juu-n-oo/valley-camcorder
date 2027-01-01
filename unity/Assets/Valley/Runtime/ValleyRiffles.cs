using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyRiffles
    {
        [Serializable] sealed class Route { public Vector3[] points; }
        readonly Dictionary<Vector2Int,List<Vector3>> grid=new();
        readonly ValleyGroundSurface water=new(),bed=new();
        readonly MeshFilter[] bars=new MeshFilter[2];
        readonly Vector3[][] routes=new Vector3[2][];
        readonly System.Random random=new(42771);
        readonly Dictionary<Vector2Int,List<CombineInstance>> batches=new();
        readonly Mesh[] props=new Mesh[10];
        readonly Mesh[] granite=new Mesh[3];
        static readonly bool oldStone=Array.IndexOf(Environment.GetCommandLineArgs(),"--old-stone")>=0;
        static Material mineral;
        internal static Material Bed{
            get{
                if(oldStone)return ValleyYunmi.Colour;
                if(!mineral)mineral=Resources.Load<Material>("ValleyYunmi/Creek");
                return mineral?mineral:ValleyYunmi.Colour;
            }
        }
        readonly Transform root;
        readonly List<Mesh> owned;
        readonly ValleyManifest map;
        int cover,floating,trapped,street;
        internal Vector3 RoadSample,PoolSample,CoverSample,GumSample,SpentSample,PetSample;
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        static Vector2Int Key(Vector3 v)=>new(Mathf.FloorToInt(v.x/32),Mathf.FloorToInt(v.z/32));
        static void Load(string path,Mesh[] parts)
        {
            foreach(var mesh in Resources.LoadAll<Mesh>("ValleyMap/"+path))
                parts[int.Parse(mesh.name.Split('-')[1])]=mesh;
        }
        internal ValleyRiffles(ValleyWorld world,List<Mesh> meshes)
        {
            root=new GameObject("Hwayang gravel reaches").transform;
            root.SetParent(world.transform,false);
            owned=meshes;
            map=world.Map;
            var parts=new Mesh[5];
            Load("Shoals",parts);
            Load("Riffles",props);
            if(!oldStone)Load("CreekGranite",granite);
            Debug.Log($"CREEK material={Bed.name} granite={(granite[0]?granite[0].vertexCount:0)}");
            var horizon=world.transform.Find("Scenery beyond the walkable boundary");
            var original=horizon.GetChild(1).GetComponent<MeshRenderer>();
            original.enabled=false;
            for(int i=0;i<2;i++)
            {
                var path=JsonUtility.FromJson<Route>(Resources.Load<TextAsset>("ValleyMap/Reach"+i).text).points;
                for(int j=0;j<path.Length;j+=3)
                {
                    var k=Key(new Vector3(path[j].x,0,path[j].y));
                    for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++)
                    {
                        var id=k+new Vector2Int(x,z);
                        if(!grid.TryGetValue(id,out var list))grid[id]=list=new();
                        list.Add(path[j]);
                    }
                }
                bars[i]=Place(parts[i*2],"Gravel bar "+i,true,true);
                var stream=UnityEngine.Object.Instantiate(parts[i*2+1]);
                owned.Add(stream);
                var uv=stream.uv;
                Array.Fill(uv,new Vector2(-.32f,3));
                stream.uv=uv;
                SetCurrent(stream,path,i);
                var sheet=Place(stream,"Shallow run "+i,false,false);
                sheet.GetComponent<MeshRenderer>().SetPropertyBlock(null);
                sheet.GetComponent<MeshRenderer>().sharedMaterial=original.sharedMaterial;
                water.Add(sheet);
                routes[i]=path;
            }
            water.SealWater("shallows");
            Place(parts[4],"Gyeongcheon facilities",true,false);
        }
        // Feather the baked skirt onto the final graded surface, including collision and prop anchors.
        internal void BlendBanks(Transform terrain,Transform ridge,out ValleyGroundSurface floor,out ValleyGroundSurface outer){
            // Build the same two surveys once for gravel, roots, rocks and debris.
            floor=new ValleyGroundSurface();
            var reference=BattleRules.Has("--bank-parity")?new ValleyGroundSurface():null;
            int compared=0;
            foreach(var tile in terrain.GetComponentsInChildren<MeshFilter>()){
                floor.Add(tile);
                if(reference==null)continue;
                var bounds=tile.GetComponent<Renderer>().bounds;
                bounds.Expand(new Vector3(0,100,0));
                if(bounds.Intersects(bars[0].GetComponent<Renderer>().bounds)||
                   bounds.Intersects(bars[1].GetComponent<Renderer>().bounds))reference.Add(tile);
            }
            floor.IndexLand();
            outer=new ValleyGroundSurface();
            if(ridge)outer.Add(ridge.GetComponent<MeshFilter>());
            outer.IndexLand();
            for(int i=0;i<bars.Length;i++){
                var bar=bars[i];
                var mesh=UnityEngine.Object.Instantiate(bar.sharedMesh);
                owned.Add(mesh);
                var v=mesh.vertices;
                int changed=0;
                var cache=new Dictionary<Vector3,Vector3>();
                for(int j=0;j<v.Length;j++){
                    if(cache.TryGetValue(v[j],out var graded)){v[j]=graded;continue;}
                    var p=bar.transform.TransformPoint(v[j]);
                    float d=Distance(p,out float width);
                    if(width<=0||d<width*.77f)continue;
                    bool local=floor.Sample(p,out var y);
                    if(reference!=null){
                        bool prior=reference.Sample(p,out var old);
                        if(prior!=local||old!=y)throw new InvalidOperationException("Shore elevation changed at "+p);
                        compared++;
                    }
                    if(!local&&!outer.Sample(p,out y))continue;
                    float level=i==0?-1.38f:0;
                    float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.77f,1.14f,d/width));
                    if(p.y<level-.85f)blend=1;
                    p.y=Mathf.Lerp(p.y,y-.035f,blend);
                    v[j]=cache[v[j]]=bar.transform.InverseTransformPoint(p);
                    changed++;
                }
                mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateBounds();
                bar.sharedMesh=mesh;
                bar.GetComponent<MeshCollider>().sharedMesh=mesh;
                bed.Add(bar);
                Scatter(routes[i],i);
                Debug.Log($"SHORE reach={i} blended={changed}/{v.Length}");
            }
            if(reference!=null)Debug.Log($"SHORE PARITY samples={compared}");
            bed.SealWater("gravel");
        }
        // The long outlet curves east, the upstream branch winds north.
        // Both Blender centre lines are strictly ordered in projected x+z
        // (min separation .85m). The transverse channel is not a Z function.
        readonly float[][] riverStations=new float[2][];
        readonly Vector2[][] riverMotion=new Vector2[2][];
        internal Vector2 BlendCurrent(Vector3 p,Vector2 primary){
            int branch=p.z>319?0:p.z< -180?1:-1;
            if(branch<0||riverStations[branch]==null||!Level(p,out _))return primary;
            float d=(p.x+p.z)*(branch==0?1:-1);
            var s=riverStations[branch];
            var flow=riverMotion[branch];
            int lo=1,hi=s.Length-1;
            while(lo<hi){
                int mid=(lo+hi)>>1;
                if(s[mid]<d)lo=mid+1;else hi=mid;
            }
            float f=Mathf.InverseLerp(s[lo-1],s[lo],d);
            float mask=branch==0?Mathf.InverseLerp(319,349,p.z):Mathf.InverseLerp(-180,-227,p.z);
            return Vector2.Lerp(primary,Vector2.Lerp(flow[lo-1],flow[lo],f),Mathf.SmoothStep(0,1,mask)).normalized;
        }
        void SetCurrent(Mesh stream,Vector3[] centre,int branch){
            if(centre==null||centre.Length<3)return;
            int last=centre.Length-1;
            float sense=branch==0?1f:-1f;
            var station=new float[centre.Length];
            var along=new Vector2[station.Length];
            for(int i=0;i<=last;i++){
                var row=centre[i];
                station[i]=(row.x+row.y)*sense;
                if(i>0&&station[i]<=station[i-1]){
                    Debug.LogWarning($"River branch {branch} reordered at {i}");
                    return;
                }
                // The route stores X, Z and half-width. Never treat width
                // as elevation. Branch 1 flows back toward the main pool.
                var difference=centre[Math.Min(i+3,last)]-centre[Math.Max(i-3,0)];
                along[i]=sense*new Vector2(difference.x,difference.y).normalized;
            }
            var points=stream.vertices;
            var current=new Vector2[points.Length];
            float worst=1;
            int near=1;
            for(int i=0;i<points.Length;i++){
                float d=(points[i].x+points[i].z)*sense;
                if(d<station[near-1] || d>station[near]){
                    int lo=1,hi=last;
                    while(lo<hi){
                        int mid=(lo+hi)>>1;
                        if(d>station[mid])lo=mid+1;
                        else hi=mid;
                    }
                    near=lo;
                }
                float t=Mathf.InverseLerp(station[near-1],station[near],d);
                var flow=Vector2.Lerp(along[near-1],along[near],t).normalized;
                current[i]=flow;
                worst=Mathf.Min(worst,flow.x+flow.y);
            }
            riverStations[branch]=station;
            riverMotion[branch]=along;
            stream.uv2=current;
            Debug.Log($"RIVER DIRECTION branch={branch} samples={centre.Length} vertices={points.Length} lowestForward={worst:F3} pass={worst>0}");
        }
        internal bool Level(Vector3 p,out float y)=>water.Sample(p,out y,.0001f);
        internal bool Dry(Vector3 p,float y)=>bed.Sample(p,out var floor)&&floor>=y;
        internal float Distance(Vector3 at,out float width)
        {
            width=0;
            if(!grid.TryGetValue(Key(at),out var list))return float.PositiveInfinity;
            float best=float.PositiveInfinity;
            foreach(var p in list)
            {
                float dx=p.x-at.x,dz=p.y-at.z,d=dx*dx+dz*dz;
                if(d>=best)continue;
                best=d;width=p.z;
            }
            return Mathf.Sqrt(best);
        }
        internal bool Clear(Vector3 p)=>Distance(p,out float w)<w*1.6f+4 ||
            (p.x>204&&p.x<269&&p.z>478&&p.z<522);
        internal float Grade(Vector3 p,bool distant)
        {
            float d=Distance(p,out float w);
            if(w==0)return p.y;
            float surface=p.z>0?-1.38f:0;
            float edge=distant?32:1;
            if(!distant&&p.x>205&&p.x<268&&p.z>481&&p.z<516)
                return -.13f;
            float shoulder=p.z< -510||p.z>380?29:5;
            float factor=Mathf.SmoothStep(0,1,Mathf.InverseLerp(w+edge,w*1.5f+edge+shoulder,d));
            float bank=Mathf.SmoothStep(0,1,Mathf.InverseLerp(w*.79f,w*1.14f,d));
            float target=surface+Mathf.Lerp(-.83f,.18f,bank);
            float y=Mathf.Lerp(distant?Mathf.Min(p.y,target):target,p.y,factor);
            // The first upstream sample is a cross-section, not a round
            // end cap. The old radial blend dug a 74 cm dry trench ahead
            // of the mesh. Meet the surveyed banks before cutting the turn.
            if(!distant&&p.z> -191&&p.z< -124&&p.z>routes[1][0].y-11){
                float join=routes[1][0].y;
                float sweep=Mathf.SmoothStep(0,1,Mathf.InverseLerp(join+9,join-9,p.z));
                var line=map.river;
                int j=Mathf.Clamp(Mathf.FloorToInt((-p.z-line[0].z)/(line[1].z-line[0].z)),0,line.Length-2);
                var a=line[j];var b=line[j+1];
                float t=Mathf.InverseLerp(a.z,b.z,-p.z);
                float span=Mathf.Min(p.x-Mathf.Lerp(a.left,b.left,t),Mathf.Lerp(a.right,b.right,t)-p.x);
                // A narrow strip stays on the primary grade until both
                // sheets overlap. Use the same height in the collision mesh.
                float bankCut=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,5,span));
                float inside=Mathf.SmoothStep(0,1,Mathf.InverseLerp(join-.9f,join-10,p.z));
                y=Mathf.Lerp(p.y,y,sweep*Mathf.Lerp(bankCut,1,inside));
            }
            return y;
        }
        MeshFilter Place(Mesh mesh,string label,bool solid,bool stone)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(root,false);
            var filter=obj.AddComponent<MeshFilter>();
            filter.sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=stone?Bed:ValleyYunmi.Colour;
            if(!solid&&!stone){
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_BaseColor",new Color(.68f,.68f,.68f,1));
                tint.SetFloat("_DirectionalShade",1);
                renderer.SetPropertyBlock(tint);
            }
            if(stone){
                var block=new MaterialPropertyBlock();
                block.SetFloat("_RiverStone28",label.StartsWith("Gravel")?1.25f:1);
                renderer.SetPropertyBlock(block);
            }
            if(solid){
                obj.AddComponent<MeshCollider>().sharedMesh=mesh;
                obj.AddComponent<ValleySurface>().bank=label.StartsWith("Gravel")?"outdoorGravel":"outdoorStone";
            }
            else renderer.shadowCastingMode=ShadowCastingMode.Off;
            return filter;
        }
        void Add(int id,Vector3 p,Vector3 scale,Quaternion rotation,int group)
        {
            var k=Key(p);
            k.x+=group*1000;
            if(!batches.TryGetValue(k,out var list))batches[k]=list=new();
            // Reserve the rounded profiles for the tall, solid landmarks.
            // The instanced bank pebbles retain their original cost.
            var mesh=group==0&&id>=7&&scale.y>2.5f?granite[id-7]:null;
            list.Add(new CombineInstance{mesh=mesh?mesh:props[id],transform=Matrix4x4.TRS(p,rotation,scale)});
        }
        Quaternion Spin()=>Quaternion.Euler(0,R(0,360),0);
        void Scatter(Vector3[] path,int reach)
        {
            for(int j=20;j<path.Length-15;j++)
            {
                var row=path[j];
                var p=new Vector3(row.x,reach==0?-1.358f:.022f,row.y);
                var tangent=(path[j+1]-path[j-1]);
                var side=new Vector3(-tangent.y,0,tangent.x).normalized;
                if(reach==1&&Mathf.Abs(p.x+331)<6)continue;
                int count=reach==1?10:3;
                for(int k=0;k<count;k++)
                {
                    var at=p+side*R(-.94f,.94f)*row.z;
                    if(!bed.Sample(at,out var h)||h<p.y-.07f)continue;
                    at.y=h;
                    bool big=k<2&&R(0,1)<(reach==1?.48f:.11f)&&Mathf.Abs(at.x+331)>8;
                    float size=big?R(1.28f,2.55f):R(.24f,1.14f);
                    var turn=Spin();
                    float height=big?R(2.65f,4.6f):size*R(.72f,1.36f);
                    Add(random.Next(7,10),at,new Vector3(size,height,size*R(.62f,1.23f)),turn,size>.58f?0:1);
                    if(big){cover++;if(cover==1||reach==1&&CoverSample.z>0)CoverSample=at;}
                    for(int m=0;m<3;m++)
                    {
                        var q=at+turn*new Vector3(size*R(.92f,1.27f),0,R(-.28f,.28f));
                        if(!bed.Sample(q,out var y)||y<p.y+.035f)continue;
                        q.y=y;
                        float radius=R(.043f,.19f);
                        Add(random.Next(7,10),q,new Vector3(radius,radius*.82f,radius*1.22f),Spin(),1);
                        if(m!=0||k>1||R(0,1)>.54f)continue;
                        q+=turn*Vector3.right*(radius+.081f);
                        if(!bed.Sample(q,out y)||y<p.y+.03f)continue;
                        int id=random.Next(6);
                        q.y=y+props[id].bounds.extents.y*.87f;
                        Add(id,q,Vector3.one,Spin(),2);
                        trapped++;
                    }
                }
                if(j%8!=0)continue;
                for(int n=0;n<20;n++)
                {
                    var q=p+side*R(-.68f,.68f)*row.z;
                    if(!bed.Sample(q,out var floor)||floor>p.y-.14f||floor<p.y-.35f)continue;
                    Float(q,p.y-floor);
                    break;
                }
            }
        }
        void Float(Vector3 q,float depth)
        {
            var mesh=props[random.Next(6)];
            if(mesh==props[1]&&PetSample==Vector3.zero)PetSample=q;
            var item=Place(mesh,"Recirculating litter",false,false);
            item.gameObject.AddComponent<ValleyEddy>().Bind(map,q,mesh,++floating,depth);
            if(floating==1||PoolSample.z>0&&q.z<0)PoolSample=q;
        }
        // Distant trees outside the original play area were baked directly into
        // bark and foliage tiles. They are absent from the instanced forest list.
        internal void TrimBakedTrees(Transform vegetation)
        {
            int removed=0;
            foreach(var filter in vegetation.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;
                if(!mesh||!mesh.isReadable||!filter.TryGetComponent<MeshRenderer>(out var renderer))continue;
                var material=renderer.sharedMaterial;
                if(!material||!material.HasProperty("_Kind"))continue;
                float kind=material.GetFloat("_Kind");
                if(kind!=3&&kind!=4&&kind!=5)continue;
                var v=mesh.vertices;
                var triangles=mesh.triangles;
                var hidden=new bool[v.Length];
                int count=0;
                for(int j=0;j<v.Length;j++)
                {
                    var p=filter.transform.TransformPoint(v[j]);
                    if(p.z<300&&p.z> -160||!Clear(p))continue;
                    hidden[j]=true;
                    count++;
                }
                if(count==0)continue;
                removed+=count;
                if(count==v.Length){renderer.enabled=false;continue;}
                var keep=new List<int>(triangles.Length);
                for(int j=0;j<triangles.Length;j+=3){
                    int a=triangles[j],b=triangles[j+1],c=triangles[j+2];
                    if(hidden[a]||hidden[b]||hidden[c])continue;
                    keep.Add(a);keep.Add(b);keep.Add(c);
                }
                var clipped=UnityEngine.Object.Instantiate(mesh);
                clipped.SetTriangles(keep,0);
                filter.sharedMesh=clipped;
                owned.Add(clipped);
            }
            Debug.Log("Baked vegetation vertices excluded "+removed);
        }
        // Keep the source meshes shared. The river has tens of thousands of
        // small, non-solid props. Baking every transformed vertex creates two
        // large buffers (one readable, one on the GPU) per cell for the whole map.
        struct Cell {
            internal Bounds bounds;
            internal int first,last;
        }
        struct Range {
            internal int id,offset,length;
        }
        readonly List<Cell> cells=new();
        readonly List<Range> ranges=new();
        readonly Plane[] clipping=new Plane[6];
        readonly int[] counts=new int[10];
        readonly Matrix4x4[][] instances=new Matrix4x4[10][],visible=new Matrix4x4[10][];
        readonly MaterialPropertyBlock stone=new(),litter=new();
        Material deposit;
        readonly Bounds basin=new Bounds(new Vector3(0,80,-100),new Vector3(5900,1500,5900));

        void StoreCell(List<CombineInstance> batch,List<Matrix4x4>[] transforms){
            var cell=new Cell{first=ranges.Count};
            var matrix=root.localToWorldMatrix;
            var limit=new Bounds();
            bool any=false;
            Array.Clear(counts,0,counts.Length);
            foreach(var item in batch){
                int id=Array.IndexOf(props,item.mesh);
                var m=matrix*item.transform;
                var box=props[id].bounds;
                var center=m.MultiplyPoint3x4(box.center);
                // A rotation-independent bound for positive, non-uniform prop scales.
                float radius=m.MultiplyVector(box.extents).magnitude;
                var b=new Bounds(center,Vector3.one*(2*radius+.004f));
                if(any)limit.Encapsulate(b);else {limit=b;any=true;}
                transforms[id].Add(m);counts[id]++;
            }
            for(int id=0;id<counts.Length;id++){
                if(counts[id]==0)continue;
                ranges.Add(new Range{id=id,offset=transforms[id].Count-counts[id],length=counts[id]});
            }
            cell.last=ranges.Count;
            cell.bounds=limit;
            if(any)cells.Add(cell);
        }

        // Render per camera, including the reflection and aerial cameras. Use
        // the same frustum test as the baked cells, without an extra far cutoff.
        internal int ReviewCount {get;private set;}
        internal void DrawBanks(Camera camera){
            if(!camera||!deposit||cells.Count==0||!root||!root.gameObject.activeInHierarchy||
                (camera.cullingMask&(1<<root.gameObject.layer))==0)return;
            GeometryUtility.CalculateFrustumPlanes(camera,clipping);
            Array.Clear(counts,0,counts.Length);
            foreach(var cell in cells){
                if(!GeometryUtility.TestPlanesAABB(clipping,cell.bounds))continue;
                for(int j=cell.first;j<cell.last;j++){
                    var span=ranges[j];
                    int id=span.id;
                    Array.Copy(instances[id],span.offset,visible[id],counts[id],span.length);
                    counts[id]+=span.length;
                }
            }
            ReviewCount=0;
            for(int i=0;i<counts.Length;i++){
                int n=counts[i];ReviewCount+=n;if(n==0)continue;
                var pass=new RenderParams(i>=7&&mineral?mineral:deposit){
                    camera=camera,worldBounds=basin,receiveShadows=true,
                    shadowCastingMode=ShadowCastingMode.Off,matProps=i>=7?stone:litter};
                for(int j=0;j<n;j+=511)
                    Graphics.RenderMeshInstanced(pass,props[i],0,visible[i],Math.Min(511,n-j),j);
            }
        }

        internal void Finish(Transform roads,Transform terrain,ValleyGroundSurface assembled=null)
        {
            var ground=assembled;
            var mask=ValleyRidgePass.Enabled?new ValleyRidgeGrid():null;
            if(assembled==null||mask!=null){
                ground=new ValleyGroundSurface();
                var tiles=terrain.GetComponentsInChildren<MeshFilter>();
                foreach(var tile in tiles){
                    var render=mask!=null?tile.GetComponent<MeshRenderer>():null;
                    ground.Add(tile,render&&render.enabled&&!render.forceRenderingOff?mask:null);
                }
            }
            if(mask!=null)terrain.parent.gameObject.AddComponent<ValleyRidgePass>().Prepare(mask);
            FieldStartup.Stamp("flowBegin");
            foreach(var b in map.river)
            {
                if(b.z< -310||b.z>175||Mathf.Abs(b.z+128)<10)continue;
                float x=R(0,1)<.5f?b.left:b.right;
                for(int i=0;i<12;i++)
                {
                    var q=new Vector3(Mathf.Lerp(x,(b.left+b.right)*.5f,R(.09f,.54f)),0,-b.z);
                    q.y=map.WaterLevel(q);
                    if(!ground.Sample(q,out var floor)||floor>q.y-.24f)continue;
                    Float(q,q.y-floor);
                    break;
                }
            }
            foreach(var strip in roads.GetComponentsInChildren<MeshFilter>())
            {
                if(!strip.sharedMesh||strip.sharedMesh.name!="Subdivided weathered paving edge")continue;
                var v=strip.sharedMesh.vertices;
                for(int j=0;j+25<v.Length;j+=26)
                {
                    var a=strip.transform.TransformPoint(v[j]);
                    var b=strip.transform.TransformPoint(v[j+13]);
                    int number=Mathf.CeilToInt(Vector3.Distance(a,b)*1.68f);
                    for(int n=0;n<number;n++)
                    {
                        int k=j+random.Next(1,11);
                        float t=R(.02f,.98f);
                        var left=Vector3.Lerp(v[k],v[k+13],t);
                        var right=Vector3.Lerp(v[k+1],v[k+14],t);
                        var normal=strip.transform.TransformDirection(Vector3.Cross(right-left,v[k+13]-v[k]).normalized);
                        if(normal.y<0)normal=-normal;
                        if(normal.y<.7f)continue;
                        var pos=strip.transform.TransformPoint(Vector3.Lerp(left,right,R(.07f,.93f)));
                        int id=random.Next(4,7);
                        float flat=id==5?.42f:1;
                        float size=R(.85f,1.36f);
                        Add(id,pos+normal*(.0016f+(id==6?0:.0046f*flat)),new Vector3(size,flat,size),
                            Quaternion.FromToRotation(Vector3.up,normal)*Spin(),2);
                        if(++street==30)RoadSample=pos;
                        if(id==6&&street<100)GumSample=pos;
                        if(id==5&&street<160)SpentSample=pos;
                    }
                }
            }
            FieldStartup.Stamp("outcrops");
            FitOutcrops(ground);
            FieldStartup.Stamp("riverbed");
            bool legacy=Array.IndexOf(Environment.GetCommandLineArgs(),"--merged-riffles")>=0;
            if(!legacy&&SystemInfo.supportsInstancing)deposit=Resources.Load<Material>("ValleyYunmi/Shoals");
            if(deposit&&!deposit.enableInstancing)deposit=null;
            var transforms=new List<Matrix4x4>[props.Length];
            for(int i=0;i<props.Length;i++)transforms[i]=new List<Matrix4x4>();
            long vertices=0,shared=0;
            foreach(var batch in batches)
            {
                int group=Mathf.RoundToInt(batch.Key.x/1000f);
                long count=0;
                foreach(var unit in batch.Value)count+=unit.mesh.vertexCount;
                vertices+=count;
                if(group!=0&&deposit){
                    StoreCell(batch.Value,transforms);
                    shared+=count;
                    continue;
                }
                var mesh=new Mesh{name="Gravel reach cell",
                    indexFormat=count<=65534&&!legacy?IndexFormat.UInt16:IndexFormat.UInt32};
                mesh.CombineMeshes(batch.Value.ToArray());
                owned.Add(mesh);
                Place(mesh,group==0?"Granite cover":group==1?"Cobbles":"Bank and street litter",group==0,group!=2);
            }
            // Keep all solid cover meshes readable for collision and material queries.
            int objects=0;
            for(int i=0;i<props.Length;i++){
                objects+=transforms[i].Count;
                instances[i]=transforms[i].ToArray();
                visible[i]=new Matrix4x4[instances[i].Length];
            }
            stone.SetFloat("_RiverStone28",1);
            litter.SetColor("_BaseColor",new Color(.68f,.68f,.68f,1));
            litter.SetFloat("_DirectionalShade",1);
            Debug.Log($"SHOALS cells={cells.Count} instances={objects} sharedVertices={shared}/{vertices}");
            batches.Clear();
            Debug.Log($"Hwayang riffles cover={cover} floating={floating} trapped={trapped} street={street}");
        }
    }
}
