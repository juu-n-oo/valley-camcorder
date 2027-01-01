using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public static class ValleyRockAudit
    {
        // Export preserves the Blender model's UV sequence across every transformed stamp.
        static readonly (int length,Vector2 first,Vector2 second,Vector2 last)[] stamps={
            (88,new Vector2(-2.08292007f,-0.649154007f),new Vector2(-2.70967889f,-1.10022604f),new Vector2(-0.946102977f,0.916997015f)), // river_shelf_0
            (44,new Vector2(-2.08292007f,-0.649154007f),new Vector2(-2.82741690f,-1.30283904f),new Vector2(-0.946102977f,0.916997015f)), // river_shelf_0_collision
            (88,new Vector2(-2.09508896f,-0.645492971f),new Vector2(-2.72184706f,-1.09656596f),new Vector2(-1.14122105f,0.887688994f)), // river_shelf_1
            (44,new Vector2(-2.09508896f,-0.645492971f),new Vector2(-2.83958507f,-1.29917896f),new Vector2(-1.14122105f,0.887688994f)), // river_shelf_1_collision
            (88,new Vector2(-1.86280596f,-0.715363979f),new Vector2(-2.48956394f,-1.16643703f),new Vector2(-0.757901013f,0.945266008f)), // river_shelf_2
            (44,new Vector2(-1.86280596f,-0.715363979f),new Vector2(-2.60730290f,-1.36904895f),new Vector2(-0.757901013f,0.945266008f)), // river_shelf_2_collision
            (168,new Vector2(1.99222505f,0.595749974f),new Vector2(2.59965992f,0.632968009f),new Vector2(1.79694200f,0.0411799997f)), // granite_ledge
            (36,new Vector2(2.06924510f,2.74329400f),new Vector2(1.23993897f,2.12172198f),new Vector2(2.00132990f,-0.275824010f)), // granite_ledge_collision
            (112,new Vector2(2.21374106f,0.692032993f),new Vector2(2.93365312f,0.765133023f),new Vector2(1.32074904f,0.219903007f)), // granite_river
            (36,new Vector2(-1.27085102f,1.58446395f),new Vector2(-1.88016498f,2.08569098f),new Vector2(-1.21270704f,-1.35028994f)), // granite_river_collision
            (168,new Vector2(2.26054907f,0.501357019f),new Vector2(2.97354507f,0.501865983f),new Vector2(1.59844601f,-0.0173330009f)), // granite_weathered
            (36,new Vector2(2.08467889f,-1.89721203f),new Vector2(1.54256904f,-0.821941972f),new Vector2(2.42306209f,-0.516870022f)), // granite_weathered_collision
            (168,new Vector2(1.87499905f,0.303095013f),new Vector2(2.45652795f,0.230198994f),new Vector2(1.59337997f,0.0308570005f)), // granite_cleft
            (36,new Vector2(1.69982696f,2.24048591f),new Vector2(0.443149000f,3.23739409f),new Vector2(0.0997499973f,-1.83653796f)), // granite_cleft_collision
            (656,new Vector2(-2.27958488f,-1.71059000f),new Vector2(-2.53638911f,-0.961718023f),new Vector2(0.206882998f,-1.54158902f)), // cliff_face_0
            (96,new Vector2(-2.27958488f,-1.71059000f),new Vector2(-2.66491103f,-0.243398994f),new Vector2(1.44278395f,-1.14716804f)), // cliff_face_0_collision
            (656,new Vector2(-2.14443111f,-1.81068802f),new Vector2(-2.32953405f,-1.15053797f),new Vector2(-0.0995789990f,-1.47371101f)), // cliff_face_1
            (96,new Vector2(-2.14443111f,-1.81068802f),new Vector2(-2.15864992f,-0.377012014f),new Vector2(1.15586197f,-1.12583303f)), // cliff_face_1_collision
            (720,new Vector2(-1.96790302f,-1.55947900f),new Vector2(-2.17636490f,-1.03257096f),new Vector2(0.201819003f,-1.47639501f)), // cliff_face_2
            (104,new Vector2(-1.96790302f,-1.55947900f),new Vector2(-2.19979811f,-0.369695991f),new Vector2(1.10587800f,-1.09532595f)), // cliff_face_2_collision
        };

        public sealed class Stone
        {
            public string tile;
            internal Vector3[] points;
            internal MeshFilter filter;
            internal int first;
            internal readonly List<int> indices=new();
            public Bounds bounds;
            public float groundGap;
            public bool supported,removed;
            public float habitat;
        }

        public static List<Stone> Inspect(Transform scenery,ValleyGroundSurface surface)
        {
            var stones=new List<Stone>();
            foreach(var filter in scenery.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;
                if(!mesh||!mesh.isReadable||!mesh.name.EndsWith("-2",StringComparison.Ordinal))continue;
                var uv=mesh.uv;
                var habitat=mesh.uv2;
                var vertices=mesh.vertices;
                var owners=new Stone[vertices.Length];
                var localIndices=new int[vertices.Length];
                for(int first=0;first<uv.Length;first++)
                {
                    foreach(var stamp in stamps)
                    {
                        int last=first+stamp.length-1;
                        if(last>=uv.Length||!stamp.first.Equals(uv[first])||!stamp.second.Equals(uv[first+1])||!stamp.last.Equals(uv[last]))continue;
                        var stone=new Stone{filter=filter,first=first,tile=filter.name,points=new Vector3[stamp.length],groundGap=float.PositiveInfinity};
                        if(habitat.Length==vertices.Length)stone.habitat=habitat[first].x;
                        for(int j=0;j<stamp.length;j++)
                        {
                            var p=filter.transform.TransformPoint(vertices[first+j]);
                            stone.points[j]=p;
                            if(j==0)stone.bounds=new Bounds(p,Vector3.zero);else stone.bounds.Encapsulate(p);
                            if(surface.Sample(p,out var y))stone.groundGap=Mathf.Min(stone.groundGap,p.y-y);
                            owners[first+j]=stone;
                            localIndices[first+j]=j;
                        }
                        stone.supported=stone.groundGap<=.12f;
                        stones.Add(stone);
                        first=last;
                        break;
                    }
                }
                foreach(int index in mesh.triangles)
                    owners[index]?.indices.Add(localIndices[index]);
            }
            FieldStartup.Stamp("stoneSurvey");
            // Resolve shelves resting on other grounded stones, including multi-level stacks.
            bool changed;
            do
            {
                changed=false;
                foreach(var stone in stones)
                {
                    if(stone.supported)continue;
                    var box=stone.bounds;
                    box.Expand(.24f);
                    foreach(var other in stones)
                    {
                        if(!other.supported||!box.Intersects(other.bounds))continue;
                        if(!Touches(stone,other)&&!Touches(other,stone))continue;
                        changed=stone.supported=true;
                        break;
                    }
                }
            }while(changed);
            return stones;
        }

        // A carved bed changes the support height of entire Blender stamps.
        // Move rigid stones as units and keep the corresponding physics islands intact.
        internal static void GroundReach(Transform scenery,Transform physicsRoot,ValleyGroundSurface surface,List<Mesh> owned,ValleyManifest map)
        {
            if(!scenery||!physicsRoot)return;
            var moved=new List<Stone>();
            var edits=new Dictionary<MeshFilter,Vector3[]>();
            // Store one habitat and local water datum per Blender stamp, not per tile.
            // TEXCOORD1 is shared with paving, which uses a separate material kind.
            var habitats=new Dictionary<MeshFilter,Vector2[]>();
            int riverside=0,upland=0;
            var source=Inspect(scenery,surface);
            FieldStartup.Stamp("stoneSupport");
            ScatterShoalStones(source,scenery,surface,map,owned);
            Riverbed(scenery,surface,map);
            FieldStartup.Stamp("stoneBeds");
            var inn=System.Array.Find(map.landmarks,l=>l.id=="geumsadam");
            var deck=inn==null?Vector3.zero:ValleyManifest.Point(inn.at)+
                ValleyManifest.Turn(inn.yaw)*ValleyWorld.BarbecueOffset;
            foreach(var stone in source)
            {
                var at=stone.bounds.center;
                float water=map.WaterLevel(at);
                var sample=new Vector3(at.x,water-1,at.z);
                float reach=stone.bounds.extents.x+2.5f;
                bool nearWater=stone.bounds.min.y<water+1.35f&&
                    (map.RiverAbove(sample)||map.RiverAbove(sample+Vector3.right*reach)
                     ||map.RiverAbove(sample-Vector3.right*reach));
                if(nearWater)riverside++;else upland++;
                if(!habitats.TryGetValue(stone.filter,out var uv))
                    habitats[stone.filter]=uv=new Vector2[stone.filter.sharedMesh.vertexCount];
                var habitat=new Vector2(nearWater?2:-2,water);
                for(int j=0;j<stone.points.Length;j++)uv[stone.first+j]=habitat;
                bool legacy=at.x>10&&at.x<42&&at.z>8&&at.z<65&&stone.bounds.max.y>2
                    &&stone.points.Length is 656 or 720 or 104 or 96;
                if(legacy){
                    stone.removed=true;
                    stone.groundGap=stone.bounds.max.y+8;
                }else if(stone.supported||float.IsInfinity(stone.groundGap))continue;
                // The local terrace cut can also leave granite above its former support.
                bool nearDeck=inn!=null && (at-deck).sqrMagnitude<12*12;
                bool nearChannel=at.z<=-445 && at.z>=-680 && Mathf.Abs(at.x+413)<=45;
                if(!nearDeck && !nearChannel && !legacy && !map.riffles.Clear(at))continue;
                moved.Add(stone);
                var filter=stone.filter;
                if(!edits.TryGetValue(filter,out var vertices))edits[filter]=vertices=filter.sharedMesh.vertices;
                var offset=filter.transform.InverseTransformVector(Vector3.down*(stone.groundGap+.035f));
                for(int j=0;j<stone.points.Length;j++)vertices[stone.first+j]+=offset;
            }
            Debug.Log($"Rock habitat: {riverside} river, {upland} hillside.");
            foreach(var pair in habitats)
            {
                var mesh=UnityEngine.Object.Instantiate(pair.Key.sharedMesh);
                mesh.name=pair.Key.sharedMesh.name;
                mesh.uv2=pair.Value;
                if(edits.TryGetValue(pair.Key,out var positions))
                {
                    mesh.vertices=positions;
                    mesh.RecalculateBounds();
                }
                owned.Add(mesh);
                pair.Key.sharedMesh=mesh;
            }
            if(moved.Count==0)return;
            int shifted=0;
            var matched=new HashSet<Stone>();
            foreach(var collider in physicsRoot.GetComponentsInChildren<MeshCollider>())
            {
                if(collider.name!="outdoorStone mesh collision"||!collider.sharedMesh||!collider.sharedMesh.isReadable)continue;
                if(!moved.Exists(s=>s.bounds.Intersects(collider.bounds)))continue;
                var vertices=collider.sharedMesh.vertices;
                var indices=collider.sharedMesh.triangles;
                var parent=new int[vertices.Length];
                var shared=new Dictionary<Vector3,int>();
                int Find(int i)
                {
                    while(i!=parent[i])i=parent[i]=parent[parent[i]];
                    return i;
                }
                for(int i=0;i<vertices.Length;i++)
                {
                    if(!shared.TryGetValue(vertices[i],out var other))shared[vertices[i]]=other=i;
                    parent[i]=other;
                }
                for(int i=0;i<indices.Length;i+=3)
                {
                    var a=Find(indices[i]);
                    parent[Find(indices[i+1])]=a;
                    parent[Find(indices[i+2])]=a;
                }
                var islands=new Dictionary<int,List<int>>();
                for(int i=0;i<vertices.Length;i++)
                {
                    int id=Find(i);
                    if(!islands.TryGetValue(id,out var group))islands[id]=group=new();
                    group.Add(i);
                }
                bool changed=false;
                foreach(var group in islands.Values)
                {
                    var bounds=new Bounds(collider.transform.TransformPoint(vertices[group[0]]),Vector3.zero);
                    foreach(int i in group)bounds.Encapsulate(collider.transform.TransformPoint(vertices[i]));
                    Stone match=null;
                    float best=.35f;
                    foreach(var stone in moved)
                    {
                        if(!stone.bounds.Intersects(bounds))continue;
                        float scale=Mathf.Max(.1f,stone.bounds.size.magnitude);
                        float score=((stone.bounds.center-bounds.center).magnitude+(stone.bounds.size-bounds.size).magnitude)/scale;
                        if(score<best){match=stone;best=score;}
                    }
                    if(match==null)continue;
                    var offset=collider.transform.InverseTransformVector(Vector3.down*(match.groundGap+.035f));
                    foreach(int i in group)vertices[i]+=offset;
                    changed=true;
                    matched.Add(match);
                    shifted++;
                }
                if(!changed)continue;
                var mesh=UnityEngine.Object.Instantiate(collider.sharedMesh);
                mesh.vertices=vertices;
                mesh.RecalculateBounds();
                owned.Add(mesh);
                collider.sharedMesh=mesh;
            }
            // Older exports omitted proxies beyond the original road polygon.
            foreach(var stone in moved)
            {
                if(stone.removed||matched.Contains(stone))continue;
                var vertices=new Vector3[stone.points.Length];
                var delta=Vector3.down*(stone.groundGap+.035f);
                for(int i=0;i<vertices.Length;i++)
                    vertices[i]=physicsRoot.InverseTransformPoint(stone.points[i]+delta);
                var mesh=new Mesh{name="Grounded reach stone",vertices=vertices,triangles=stone.indices.ToArray()};
                mesh.RecalculateBounds();
                owned.Add(mesh);
                var obj=new GameObject("outdoorStone mesh collision");
                obj.transform.SetParent(physicsRoot,false);
                obj.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
            Debug.Log($"Channel grounding moved {moved.Count} stone stamps, shifted {shifted} islands and added {moved.Count-matched.Count} missing stone colliders.");
        }

        // Reuse the existing Blender granite stamps as rigid instances. Merge once
        // for the short bend so individual pebbles do not require draw calls.
        static void Riverbed(Transform parent,ValleyGroundSurface ground,ValleyManifest map)
        {
            var parts=new Mesh[16];
            foreach(var mesh in Resources.LoadAll<Mesh>("ValleyMap/Riverbed28"))
                parts[int.Parse(mesh.name.Split('-')[1])]=mesh;
            var rng=new System.Random(2807);
            float Random01()=>(float)rng.NextDouble();
            var channel=map.river;
            var holder=new GameObject("Submerged granite").transform;
            holder.SetParent(parent,false);
            var properties=new MaterialPropertyBlock();
            properties.SetFloat("_RiverStone28",1);
            int groups=0;
            // Sample across the wetted width at staggered stations along the surveyed reach.
            float previous=float.NegativeInfinity;
            foreach(var station in channel)
            {
                if(station.z-previous<2.6f)continue;
                previous=station.z;
                for(int lane=0;lane<7;lane++)
                {
                    float f=(lane+.12f+.76f*Random01())/7;
                    var p=new Vector3(Mathf.Lerp(station.left,station.right,f),0,-station.z+Random01()*1.9f);
                    if(!ground.Sample(p,out var h)||!ground.Sample(p+Vector3.right*.73f,out var east)
                        ||!ground.Sample(p+Vector3.forward*.73f,out var north)
                        ||!ground.Sample(p-Vector3.right*.73f,out var west)
                        ||!ground.Sample(p-Vector3.forward*.73f,out var south))continue;
                    p.y=h;
                    float depth=map.WaterLevel(p)-h;
                    if(depth<.42f||!map.RiverAbove(p)||Mathf.Abs(east+west-2*h)+Mathf.Abs(north+south-2*h)>.23f)continue;
                    var normal=new Vector3(west-east,1.46f,south-north).normalized;
                    if(normal.y<.93f)continue;
                    bool solid=depth>1.12f&&Random01()<.36f;
                    float scale=Mathf.Min(depth*.91f,.68f+Random01()*.72f);
                    var obj=new GameObject(solid?"Bedrock":"River gravel");
                    obj.transform.SetParent(holder,false);
                    obj.transform.SetPositionAndRotation(p-normal*.026f,Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(0,360*Random01(),0));
                    obj.transform.localScale=Vector3.one*scale;
                    var mesh=parts[(solid?0:4)+rng.Next(4)];
                    obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=obj.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=ValleyRiffles.Bed;
                    renderer.SetPropertyBlock(properties);
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    if(solid)obj.AddComponent<MeshCollider>().sharedMesh=mesh;
                    groups++;
                }
            }
            // Blender groups follow the measured skew and 1.38 m fall of this weir.
            var drop=map.weir;
            for(int bank=0;bank<4;bank++)
            {
                float x=bank==1?drop.right-6.5f:drop.left+6.5f;
                var anchor=map.FallPoint(new Vector3(x,0,0));
                anchor.y=0;
                if(bank==2)anchor+=new Vector3(5.78f,drop.lower,6.10f);
                for(int layer=0;layer<2;layer++)
                {
                    var part=new GameObject((layer==0?"Cascade rock ":"Cascade stream ")+bank);
                    part.transform.SetParent(parent,false);
                    part.transform.position=anchor;
                    if(bank==3)part.transform.SetPositionAndRotation(new Vector3(50.592f,0,-10),Quaternion.Euler(0,-90,0));
                    var mesh=parts[8+bank*2+layer];
                    part.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var renderer=part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=layer==0?ValleyRiffles.Bed:ValleyYunmi.Colour;
                    var block=new MaterialPropertyBlock();
                    if(bank==3&&layer==1){
                        map.tributary=new ValleyGroundSurface();
                        map.tributary.Add(part.GetComponent<MeshFilter>());
                        map.tributary.SealWater("tributary");
                    }
                    block.SetFloat("_RiverStone28",bank==3?(layer==0?6:7):bank==2?(layer==0?4:5):(layer==0?2:3));
                    renderer.SetPropertyBlock(block);
                    if(layer==0)part.AddComponent<MeshCollider>().sharedMesh=mesh;
                    else renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            Debug.Log($"Underwater clusters {groups}");
        }

        static void ScatterShoalStones(List<Stone> source,Transform parent,ValleyGroundSurface ground,
            ValleyManifest map,List<Mesh> owned)
        {
            var pavilion=Array.Find(map.landmarks,l=>l.id=="amseojae");
            if(pavilion==null)return;
            var shapes=source.FindAll(s=>s.points.Length==112&&s.indices.Count>0&&
                s.bounds.size.x>.35f&&s.bounds.size.y>.18f&&s.bounds.size.z>.35f);
            if(shapes.Count==0)return;
            var vertices=new List<Vector3>();
            var indices=new List<int>();
            var uv=new List<Vector2>();
            var tags=new List<Vector2>();
            var positions=new List<Vector3>();
            var sourceUV=new Dictionary<MeshFilter,Vector2[]>();
            var random=new System.Random(27181);
            float Rand()=> (float)random.NextDouble();
            var margins=new Mesh[12];
            foreach(var part in Resources.LoadAll<Mesh>("ValleyMap/Margins23"))
                margins[int.Parse(part.name.Split('-')[1])]=part;
            // Keep the four shore traces on land. Use a separate bottle and can
            // downstream of the foam, away from the navigation line.
            for(int side=0;side<2;side++)
            {
                float x=side==0?map.weir.left+6.5f:map.weir.right-6.5f;
                var lip=map.FallPoint(new Vector3(x,0,0));
                for(int attempt=0;attempt<12;attempt++)
                {
                    var pool=lip+new Vector3((side==0?1:-1)*(.42f+.52f*(attempt%4)),0,5.32f+.68f*(attempt/4));
                    pool.y=map.WaterLevel(pool);
                    bool clear=true;
                    for(int i=-1;i<=1;i++)
                    for(int j=-1;j<=1;j++)
                    {
                        var point=pool+new Vector3(i*.37f,-.04f,j*.31f);
                        if(!map.RiverAbove(point)||!ground.Sample(point,out var bedHeight)||
                            pool.y-bedHeight<.54f)clear=false;
                    }
                    if(!clear)continue;
                    var item=new GameObject("Eddy trace "+side);
                    item.transform.SetParent(parent,false);
                    item.AddComponent<MeshFilter>().sharedMesh=margins[8+side];
                    item.AddComponent<MeshRenderer>().sharedMaterial=ValleyYunmi.Colour;
                    ground.Sample(pool,out var floorHeight);
                    item.AddComponent<ValleyEddy>().Bind(map,pool,margins[8+side],side,pool.y-floorHeight);
                    break;
                }
            }
            int rubble=0,ledges=0,discarded=0;
            var detailRandom=new System.Random(2314);
            void Margin(Vector3 origin,float span,bool slope)
            {
                if(slope?ledges>=36:rubble>=68)return;
                var theta=(float)detailRandom.NextDouble()*Mathf.PI*2;
                var p=origin+new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta))*(slope?.66f*span+.31f:.46f*span+.17f);
                const float d=.24f;
                if(!ground.Sample(p,out float height)||!ground.Sample(p+Vector3.right*d,out float east)
                   ||!ground.Sample(p+Vector3.forward*d,out float north)||!ground.Sample(p-Vector3.right*d,out float west)
                   ||!ground.Sample(p-Vector3.forward*d,out float south))return;
                var normal=new Vector3(west-east,2*d,south-north).normalized;
                float water=map.WaterLevel(p);
                if(slope?(normal.y<.61f||normal.y>.935f||height<8):(height<water-.08f||height>water+.38f||normal.y<.96f))return;
                if(Mathf.Abs(east+west-2*height)>.075f||Mathf.Abs(north+south-2*height)>.075f)return;
                p.y=height;
                int id=(slope?4:0)+detailRandom.Next(4);
                if(!slope&&height<water+.025f)id&=2;
                void Instance(int index,Vector3 pos,string label){
                    var obj=new GameObject(label);
                    obj.transform.SetParent(parent,false);
                    obj.transform.SetPositionAndRotation(pos,Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(0,theta*Mathf.Rad2Deg,0));
                    obj.AddComponent<MeshFilter>().sharedMesh=margins[index];
                    obj.AddComponent<MeshRenderer>().sharedMaterial=ValleyYunmi.Colour;
                }
                if(!slope&&discarded<4&&height>water+.035f&&rubble>=discarded*7){
                    Instance(8+discarded,p,"Shore trace "+discarded);
                    discarded++;
                    return;
                }
                Instance(id,p-normal*(slope?.041f:.003f),slope?"Wooded cut "+ledges++:"Gravel bar "+rubble++);
            }
            var banks=map.river;
            for(int group=0;group<60;group++)
            {
                float z=pavilion.at[2]-21+Rand()*50;
                int j=Mathf.FloorToInt((z-banks[0].z)/(banks[1].z-banks[0].z));
                if(j<0||j>=banks.Length-1)continue;
                var a=banks[j];var b=banks[j+1];
                float t=Mathf.InverseLerp(a.z,b.z,z);
                float cross=(group%2==0?.24f:.80f)+(Rand()-.5f)*.23f;
                float x=Mathf.Lerp(Mathf.Lerp(a.left,b.left,t),Mathf.Lerp(a.right,b.right,t),cross);
                for(int k=0;k<7;k++)
                {
                    float span=k==0?.65f+Rand()*2.05f:.12f+Rand()*.49f;
                    var at=new Vector3(x+Rand()*5-2.5f,0,-z+Rand()*4-2);
                    if(!ground.Sample(at,out float y)||y<-.44f||y>.31f||!map.RiverAbove(at-Vector3.up))continue;
                    if(positions.Exists(v=>new Vector2(v.x-at.x,v.z-at.z).sqrMagnitude<Mathf.Pow((span+v.y)*.48f,2)))continue;
                    Place(at,y,span,false);
                }
            }
            Bake("Geumsadam shoal granite");
            vertices.Clear();indices.Clear();positions.Clear();tags.Clear();uv.Clear();
            // Sample exposed shoulders only. The flat road and forest path stay clear.
            for(int group=0;group<125;group++)
            {
                float x=-322+Rand()*122;
                float z=group%3==0 ? -490+Rand()*9 : -552+(x+286)*.23f+Rand()*9;
                for(int k=0;k<6;k++)
                {
                    float span=k==0?1.4f+Rand()*3.5f:.24f+Rand()*1.13f;
                    var at=new Vector3(x+Rand()*6-3,18,z+Rand()*6-3);
                    if(!ground.Sample(at,out float y)||y<9||
                        !ground.Sample(at+Vector3.forward,out float other)||Mathf.Abs(y-other)<.38f)continue;
                    if(positions.Exists(v=>new Vector2(v.x-at.x,v.z-at.z).sqrMagnitude<Mathf.Pow((span+v.y)*.39f,2)))continue;
                    Place(at,y,span,true);
                }
            }
            Bake("Chaeun slope granite");

            void Place(Vector3 at,float y,float span,bool slope)
            {
                Margin(at,span,slope);
                var shape=shapes[random.Next(shapes.Count)];
                var size=shape.bounds.size;
                float scale=span/Mathf.Max(size.x,size.z);
                var rotation=Quaternion.Euler(0,360*Rand(),0);
                at.y=y+size.y*scale*(slope?.04f:.17f);
                if(!sourceUV.TryGetValue(shape.filter,out var originalUV))
                    sourceUV[shape.filter]=originalUV=shape.filter.sharedMesh.uv;
                int first=vertices.Count;
                for(int i=0;i<shape.points.Length;i++)
                {
                    var point=at+rotation*((shape.points[i]-shape.bounds.center)*scale);
                    vertices.Add(parent.InverseTransformPoint(point));
                    tags.Add(new Vector2(slope?-2:2,map.WaterLevel(at)));
                    uv.Add(originalUV[shape.first+i]);
                }
                foreach(int i in shape.indices)indices.Add(first+i);
                positions.Add(new Vector3(at.x,span,at.z));
            }

            void Bake(string label)
            {
                if(vertices.Count==0)return;
                var mesh=new Mesh{name=label+"-2"};
                if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetTriangles(indices,0);
                mesh.SetUVs(0,uv);
                mesh.SetUVs(1,tags);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                owned.Add(mesh);
                var obj=new GameObject(label);
                obj.transform.SetParent(parent,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial=shapes[0].filter.GetComponent<MeshRenderer>().sharedMaterial;
                obj.AddComponent<MeshCollider>().sharedMesh=mesh;
                obj.AddComponent<ValleySurface>().bank="outdoorStone";
                Debug.Log($"{label}: {positions.Count}");
            }
        }

        static bool Touches(Stone probe,Stone target)
        {
            foreach(var point in probe.points)
            {
                float lower=float.PositiveInfinity,upper=float.NegativeInfinity;
                for(int i=0;i<target.indices.Count;i+=3)
                {
                    var a=target.points[target.indices[i]];
                    var b=target.points[target.indices[i+1]]-a;
                    var c=target.points[target.indices[i+2]]-a;
                    var p=point-a;
                    float det=b.x*c.z-b.z*c.x;
                    if(Mathf.Abs(det)<1e-8f)continue;
                    float u=(p.x*c.z-p.z*c.x)/det,v=(b.x*p.z-b.z*p.x)/det;
                    if(u<-.0001f||v<-.0001f||u+v>1.0001f)continue;
                    float y=a.y+u*b.y+v*c.y;
                    lower=Mathf.Min(lower,y);
                    upper=Mathf.Max(upper,y);
                }
                if(point.y>=lower-.12f&&point.y<=upper+.12f)return true;
            }
            return false;
        }
    }
}
