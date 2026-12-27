using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Random=UnityEngine.Random;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions : MonoBehaviour
    {
        [Serializable] internal sealed class Part
        {
            public int id,valve;
            public string label;
            public float[] useAt,useSize,grip,lampAt,flameAt,sparkAt,flowAt,leakAt,leakVelocity;
            public int[] flame,spark,flow,remnant;
        }
        [Serializable] sealed class Breach {public float[] at; public int[] meshes; public ValleyManifest.Box[] boxes;}
        [Serializable] sealed class Site
        {
            public float radius;
            public float[] at;
            public int tank;
            public int[] collapse,fixtures,lights,monitors,reception,fragments;
            public Breach[] breaches;
            public Alarm[] alarms;
            public Sprinkler[] sprinklers;
            public FireSurface[] surfaces;
        }
        [Serializable] sealed class Debris {public int[] glass,ceramic;}
        [Serializable] sealed class Floor
        {
            public float left,far,step;
            public int width,height;
            public string[] labels;
            public string values;
        }
        [Serializable] sealed class Tent
        {
            public int id;
            public float wide,@long,tall,height,spring,width,floor;
            public float[] ramp;
        }
        [Serializable] sealed class Prop
        {
            public int id,parent;
            public bool mounted,fragile;
            public float health,air;
            public float[] surface;
        }
        [Serializable] sealed class Wheel {public int id,hub;}
        [Serializable] sealed class Vehicle {public float[] at,cabin;public float yaw;}
        [Serializable] sealed class Data
        {
            public Part[] fixtures;
            public Site[] services;
            public Debris debris;
            public Floor floor;
            public ValleyMonitor.Recipe[] monitors;
            public Tent[] tents;
            public Prop[] props;
            public Wheel[] wheels;
            public Vehicle[] vehicles;
            public Tree[] trees;
            public ValleyLocation places;
        }
        readonly Dictionary<int,(Mesh mesh,Material material)> meshes=new();
        readonly Dictionary<ValleyFixture,Site> tanks=new();
        readonly List<(Light light,ValleyFixture item)> lamps=new();
        readonly List<AudioSource> flows=new();
        ValleyFixture[] indexed, all;
        internal ValleyFixture[] WatchPoints {get;private set;}
        ValleyPlayer player;
        ValleyAudio audio;
        Debris debris;
        Floor floor;
        byte[] footBanks;
        Tent[] tents=Array.Empty<Tent>();
        Vehicle[] vehicles=Array.Empty<Vehicle>();
        ValleyLocation places;
        internal void Drains(List<(Vector3 point,Vector3 facing)> outlets)=>places?.Drains(outlets);
        internal Vector3 RoadGoal(Vector3 at,Vector3 target)=>places?.RoadGoal(player.world.Map,at,target)??target;
        Material tint, painted, particles;
        const int EffectBudget=22;
        float nextLampCheck, nextFireDamage;
        int leakyPipes;
        int timberFragment=-1;
        internal int Leaks => leakyPipes;
        internal Material ParticleMaterial => particles;
        internal ValleyPlayer Operator => player;

        public void Bind(ValleyManifest manifest,ValleyPlayer owner,ValleyAudio sound)
        {
            player=owner; audio=sound;
            PrepareAtmosphere();
            var file=Resources.Load<TextAsset>("ValleyMap/Fixtures");
            if(!file) return;
            var recipe=JsonUtility.FromJson<Data>(file.text);
            debris=recipe.debris;
            if(recipe.tents!=null) tents=recipe.tents;
            if(recipe.vehicles!=null) vehicles=recipe.vehicles;
            if(recipe.trees!=null) nearbyTrees=recipe.trees;
            if(recipe.services is {Length:>0} && recipe.services[0].fragments is {Length:>0})
                timberFragment=recipe.services[0].fragments[^1];
            places=recipe.places;
            PlacePoles(places?.MainRoad);
            PlacePoles(places?.Approach);
            floor=recipe.floor;
            if(!string.IsNullOrEmpty(floor?.values)) footBanks=Convert.FromBase64String(floor.values);
            all=FindObjectsByType<ValleyFixture>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(!ValleyResupply.BagsEnabled){
                foreach(var item in all)if(item.kind=="supply")item.gameObject.SetActive(false);
                all=all.Where(item=>item.kind!="supply").ToArray();
            }
            WatchPoints=all.Where(f=>f.kind is "glass" or "faucet" or "valve" or "burner" or "light" or "fridge").ToArray();
            var kinds=all.ToLookup(item=>item.kind);
            floodDoors=kinds["door"].ToArray();
            collapseCandidates=all.Where(f=>f.kind is "wallPanel" or "door" or "detail" or "glass" or "table" or "chair" or "desk" or "rack" or "fridge").ToArray();
            indexed=new ValleyFixture[manifest.objects.Length];
            var bound=new HashSet<ValleyFixture>();
            for(int i=0;i<indexed.Length;i++)
            {
                var part=manifest.objects[i];
                var p=new Vector3(part.matrix[12],part.matrix[13],-part.matrix[14]);
                var items=kinds[part.kind];
                var bestDistance=.006f*.006f;
                foreach(var item in items)
                {
                    if(bound.Contains(item)) continue;
                    var distance=(item.transform.position-p).sqrMagnitude;
                    if(distance>=bestDistance) continue;
                    indexed[i]=item;
                    bestDistance=distance;
                }
                if(indexed[i]) bound.Add(indexed[i]);
            }
            var interiors=indexed.Select((item,i)=>new {item,car=manifest.objects[i].car})
                .Where(pair=>pair.item!=null && pair.car>=0 && (pair.item.kind is "carCabin" or "carTrim" or "carStorage"))
                .GroupBy(pair=>pair.car).ToDictionary(group=>group.Key,group=>group.Select(pair=>pair.item).ToArray());
            for(int i=0;i<indexed.Length;i++)
                if(indexed[i] && interiors.TryGetValue(manifest.objects[i].car,out var carSupports)) indexed[i].vehicleInterior=carSupports;
            // Bind the static tiles during scene setup, before actors spawn.
            scenery=player.world.GetComponentsInChildren<MeshFilter>(true).Where(f=>
                f.name is "Granite" or "Wood" or "Wall finish" or "Finished metal" or "Brick" or "Glazing" or "Walnut" or "Ceramic" or "Solid"
                &&!f.GetComponentInParent<ValleyFixture>()).ToArray();
            var materials=new Dictionary<int,Material>();
            foreach(var part in FindObjectsByType<MeshRenderer>())
            {
                var mat=part.sharedMaterial;
                if(mat && mat.HasProperty("_Kind")) materials.TryAdd(mat.GetInt("_Kind"),mat);
            }
            painted=materials[12];
            tint=new Material(painted) {name="Tinted Valley effects"};
            tint.SetFloat("_Kind",30);
            particles=new Material(tint) {name="Translucent Valley effects",renderQueue=(int)RenderQueue.Transparent};
            particles.SetFloat("_ZWrite",0);
            particles.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            particles.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            particles.SetFloat("_Opacity",.67f);
            foreach(var mesh in Resources.LoadAll<Mesh>("ValleyMap/Parts"))
            {
                var fields=mesh.name.Split('-');
                var kind=int.Parse(fields[2]);
                meshes[int.Parse(fields[1])]=(mesh,materials.GetValueOrDefault(kind,kind==30 ? tint :
                    kind==38 ? materials.GetValueOrDefault(3,painted) : painted));
            }
            var playerCollider=player.GetComponent<CharacterController>();
            foreach(var item in all)
            {
                item.effects=this;
                ValleyFabric.Add(item,playerCollider);
            }
            foreach(var part in recipe.fixtures)
            {
                var item=indexed[part.id];
                if(!item) continue;
                item.Link(part,this);
                if(part.valve>=0) item.gasValve=indexed[part.valve];
                if(HasPoint(part.lampAt))
                {
                    var node=Create("Room light",ValleyManifest.Point(part.lampAt),item.transform);
                    var lamp=node.gameObject.AddComponent<Light>();
                    lamp.color=new Color(1,.87f,.68f);
                    lamp.range=4.7f;
                    lamp.intensity=1.55f;
                    lamp.enabled=false;
                    lamps.Add((lamp,item));
                }
            }
            foreach(var site in recipe.services)
                if(site.tank>=0 && indexed[site.tank]) tanks[indexed[site.tank]]=site;
            if(recipe.props!=null)
                foreach(var prop in recipe.props)
                {
                    var item=indexed[prop.id];
                    if(item) item.ConfigureProp(prop.parent>=0 ? indexed[prop.parent] : null,
                        prop.mounted,prop.surface,prop.fragile,prop.health,prop.air);
                }
            if(recipe.wheels!=null)
                foreach(var wheel in recipe.wheels)
                    if(indexed[wheel.id]) indexed[wheel.id].SetWheelHub(indexed[wheel.hub]);
            foreach(var tent in tents)
                if(indexed[tent.id] && tent.ramp?.Length==5) TentColliders(indexed[tent.id],tent);
            if(recipe.monitors!=null)
                foreach(var monitor in recipe.monitors)
                {
                    var item=indexed[monitor.id];
                    if(!item) continue;
                    var device=item.gameObject.AddComponent<ValleyMonitor>();
                    device.listener=owner.view;
                    device.views=monitor.views;
                }
        }

        void TentColliders(ValleyFixture item,Tent tent)
        {
            var platform=Create("Tent mat collision",item.transform.position,item.transform);
            platform.localPosition=new Vector3(0,tent.floor-.022f,0);
            platform.localRotation=Quaternion.identity;
            platform.gameObject.AddComponent<BoxCollider>().size=new Vector3(tent.wide*1.43f,.044f,tent.@long*1.51f);
            platform.gameObject.AddComponent<ValleySurface>().bank="mat";
            var path=tent.ramp;
            var a=new Vector3(0,path[4]-item.transform.position.y,-path[0]);
            var b=new Vector3(0,tent.floor,-path[2]);
            var ramp=Create("Tent entrance collision",item.transform.position,item.transform);
            ramp.SetLocalPositionAndRotation((a+b)*.5f-Vector3.up*.017f,Quaternion.LookRotation(b-a));
            ramp.gameObject.AddComponent<BoxCollider>().size=new Vector3(path[3]*2,.034f,Vector3.Distance(a,b));
            ramp.gameObject.AddComponent<ValleySurface>().bank="mat";
        }

        internal bool UnderBuildingRoof(Vector3 eye)=>places?.BeneathRoof(eye)==true;

        internal bool UnderCarRoof(Vector3 at)
        {
            foreach(var car in vehicles)
            {
                var offset=at-ValleyManifest.Point(car.at);
                var dimensions=car.cabin;var van=dimensions?.Length==5;
                var floor=van ? dimensions[3] : .13f;var ceiling=van ? dimensions[4] : .62f;
                if(Mathf.Abs(offset.x)>3 || Mathf.Abs(offset.z)>3 || offset.y<=floor || offset.y>=ceiling) continue;
                var local=Quaternion.Inverse(ValleyManifest.Turn(car.yaw))*offset;
                if(Mathf.Abs(local.x)<(van ? dimensions[0] : .67f) && local.z>-(van ? dimensions[2] : .58f) &&
                    local.z<-(van ? dimensions[1] : -.75f)) return true;
            }
            return false;
        }

        internal string PlaceName(Vector3 at,bool submerged,bool swimming,bool wading)
        {
            if(InsideTent(at)) return "TENT";
            if(submerged) return "UNDERWATER";
            if(swimming) return "DEEP WATER";
            if(wading) return "SHALLOWS";
            var name=places?.At(at);
            if(!string.IsNullOrEmpty(name)) return name;
            return GroundBank(at) switch
            {
                "outdoorWood"=>"DECK",
                "outdoorStone"=>"ROCKS",
                "grass" or "lawn"=>"FOREST EDGE",
                _=>"SANDBAR"
            };
        }

        public static bool HasPoint(float[] values) => values!=null && values.Length>=3;
        internal string GroundBank(Vector3 at)
        {
            if(footBanks==null || footBanks.Length!=floor.width*floor.height) return "dirtLeaf";
            int x=Mathf.RoundToInt((at.x-floor.left)/floor.step);
            int z=Mathf.RoundToInt((-at.z-floor.far)/floor.step);
            if(x<0 || x>=floor.width || z<0 || z>=floor.height) return "dirtLeaf";
            return floor.labels[footBanks[z*floor.width+x]];
        }

        internal bool InsideTent(Vector3 at)
        {
            foreach(var tent in tents)
            {
                var item=indexed[tent.id];
                if(!item || item.Broken || item.CollapsedFabric) continue;
                var local=item.transform.InverseTransformPoint(at);
                if(local.y<-.48f || local.y>tent.tall) continue;
                if(Ellipse(local,tent.wide,tent.@long)<1) return true;
            }
            return false;
        }

        internal bool NearTentDoor(Vector3 at)
        {
            foreach(var tent in tents)
            {
                var item=indexed[tent.id];
                if(!item || item.Broken || item.CollapsedFabric) continue;
                var local=item.transform.InverseTransformPoint(at);
                if(local.y<-.48f || local.y>tent.tall || Ellipse(local,tent.wide,tent.@long)<1) continue;
                if(Mathf.Abs(local.x)<tent.width+.31f && local.z>.81f*tent.@long && local.z<tent.@long+1.02f) return true;
            }
            return false;
        }

        internal bool CanEnterTent(Vector3 from,Vector3 at,float eye,bool low)
        {
            foreach(var tent in tents)
            {
                var item=indexed[tent.id];
                if(!item || item.Broken || item.CollapsedFabric) continue;
                var local=item.transform.InverseTransformPoint(at);
                if(local.y<-.48f || local.y>tent.tall || Ellipse(local,tent.wide+.17f,tent.@long+.17f)>=1) continue;
                var shape=Ellipse(local,tent.wide,tent.@long);
                if(shape>=1 && shape>Ellipse(item.transform.InverseTransformPoint(from),tent.wide,tent.@long)) continue;
                if(!low) return false;
                var head=tent.floor+eye+.063f;
                var roof=.022f+tent.tall*Mathf.Sqrt(Mathf.Max(0,1-shape));
                if(head+.044f<roof) continue;
                var arch=Mathf.InverseLerp(tent.spring,tent.height,head);
                if(local.z>.13f && Mathf.Abs(local.x)<tent.width*Mathf.Sqrt(1-arch*arch)-.125f) continue;
                return false;
            }
            return true;
        }

        static float Ellipse(Vector3 at,float width,float length)
            => at.x*at.x/(width*width)+at.z*at.z/(length*length);
        internal void Cue(string name,Vector3 at,float volume=1) => audio.WorldCue(name,at,volume);

        void Update()
        {
            if(!player)return;
            if(!player.Paused)DrainBlastDebris();
            TrimFinishes();
            if(pools.Count>0&&!player.Paused)WaterTick(Time.deltaTime);
            CheckVenueAudio();
            UpdateWildfire();
            if(Time.time<nextLampCheck)return;
            nextLampCheck=Time.time+.13f;
            UpdateFireResponse(Time.time);

            foreach(var (light,item) in lamps)
            {
                if(light && light.gameObject.activeInHierarchy)
                    light.enabled=item.enabledState && (light.transform.position-player.transform.position).sqrMagnitude<14*14;
            }
            flows.RemoveAll(flow=>!flow);
        }

        Transform Create(string name,Vector3 at,Transform parent=null)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent ? parent : transform,false);
            node.position=at;
            return node;
        }

        internal GameObject Draw(int[] ids,Vector3 at,Transform parent,string name)
        {
            if(ids==null || ids.Length==0) return null;
            var node=Create(name,at,parent);
            foreach(var id in ids)
            {
                if(!meshes.TryGetValue(id,out var item)) continue;
                var part=Create("Surface",at,node);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=item.mesh;
                var renderer=part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=item.material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            return node.gameObject;
        }

        internal AudioSource Pipe(string key,Vector3 at,Transform parent,float volume)
        {
            var source=audio.WorldLoop(key,at,parent,volume);
            if(source) flows.Add(source);
            return source;
        }

        internal void Shatter(ValleyFixture item,Vector3 at,bool sound=true,bool fragments=true)
        {
            var spec=item.Recipe;
            var ceramic=item.kind!="glass";
            var source=ceramic ? debris?.ceramic : debris?.glass;
            if(fragments && source?.Length>0 && NearbyDebris(at))
            {
                var (mesh,material)=meshes[source[Random.Range(0,source.Length)]];
                var particles=Particles(at,"Glass and ceramic fragments",material,false,.25f,1.2f,.036f,.13f,2.2f,7,1);
                var renderer=particles.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode=ParticleSystemRenderMode.Mesh;
                renderer.mesh=mesh;
                var rotation=particles.rotationOverLifetime;
                rotation.enabled=true;
                rotation.z=new ParticleSystem.MinMaxCurve(-6,8);
                particles.Emit(18);
            }
            if(sound) Cue(item.kind=="glass" ? "window" : item.kind=="ceramic" ? "ceramic" : "small",at,.94f);
            if(spec!=null && HasPoint(spec.leakAt))
            {
                leakyPipes++;
                var remnant=Draw(spec.remnant,item.transform.position,transform,"Broken fixture base");
                if(remnant) remnant.transform.rotation=item.transform.rotation;
                var outlet=ValleyManifest.Point(spec.leakAt);
                var direction=ValleyManifest.Point(spec.leakVelocity);
                leaks.Add((outlet,direction));
                BrokenPipe(outlet);
                var water=AtmosphereParticles(outlet,"Damaged pipe spray",ParticleLook.Drop,true,.47f,1.43f,.018f,.065f,
                    direction.magnitude*.79f,direction.magnitude*1.38f,1.15f,new Color(.67f,.86f,.94f,.86f),90);
                water.transform.rotation=Quaternion.LookRotation(direction);
                Pipe("pipe-water",outlet,water.transform,.71f);
            }
        }

        readonly Dictionary<object,float> structuralHits=new();
        bool Fracture(object part,float energy,float strength,Vector3 at,Vector3 dir,string material)
        {
            structuralHits.TryGetValue(part,out float total);
            Contact(at,-dir,dir,material,Mathf.Min(1,energy));
            if(total+energy<strength){structuralHits[part]=total+energy;return false;}
            structuralHits.Remove(part);
            if(part is not ValleyManifest.Tree)Cue("structure-collapse",at,.78f);
            return true;
        }

        // Static scenery is batched separately from its physics proxies. Clip only
        // the impact volume and keep the rest of each tile and its vertex colours.
        struct CutVertex {
            public Vector3 p,n;
            public Vector2 uv;
            public Color color;
            public static CutVertex Mix(CutVertex a,CutVertex b,float t)=>new(){
                p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,
                uv=Vector2.Lerp(a.uv,b.uv,t),color=Color.Lerp(a.color,b.color,t)};
        }
        readonly HashSet<Mesh> damagedTiles=new();
        MeshFilter[] scenery;
        // Structural changes and direct hits stay synchronous. Only the
        // decorative overlays of a breached box share a frame budget.
        readonly Queue<(MeshFilter tile,Bounds hole)> pendingFinishes=new();
        void TrimFinishes(){
            if(pendingFinishes.Count==0)return;
            double until=Time.realtimeSinceStartupAsDouble+.0016;
            do{
                var (tile,hole)=pendingFinishes.Dequeue();
                if(!tile||!tile.sharedMesh)continue;
                var old=tile.sharedMesh;
                var cut=CutMesh(old,tile.transform,hole);
                if(!cut)continue;
                tile.sharedMesh=cut;
                if(damagedTiles.Remove(old))Destroy(old);
            }while(pendingFinishes.Count>0&&Time.realtimeSinceStartupAsDouble<until);
        }
        readonly List<Vector3> cutPositions=new(),cutNormals=new(),outPositions=new(),outNormals=new();
        readonly List<Color32> cutColors=new(),outColors=new();
        readonly List<Vector2> cutUV=new(),outUV=new();
        readonly List<int> cutTriangles=new(),outTriangles=new();
        byte[] cutMasks=Array.Empty<byte>();
        int[] cutReuse=Array.Empty<int>();
        Mesh CutMesh(Mesh source,Transform node,Bounds hole){
            if(!source||!source.isReadable||source.subMeshCount!=1)return null;
            var positions=cutPositions;var normals=cutNormals;var colors=cutColors;var uv=cutUV;
            var indices=cutTriangles;
            source.GetVertices(positions);source.GetNormals(normals);source.GetColors(colors);
            source.GetUVs(0,uv);source.GetTriangles(indices,0);
            var points=outPositions;points.Clear();
            if(cutMasks.Length<positions.Count){
                cutMasks=new byte[positions.Count];
                cutReuse=new int[positions.Count];
            }else Array.Clear(cutReuse,0,positions.Count);
            // Classify each vertex once. A shared separating plane means the
            // complete face survives unchanged, including its local normals.
            var masks=cutMasks;
            var min=hole.min;var max=hole.max;
            var matrix=node.localToWorldMatrix;
            for(int j=0;j<positions.Count;j++){
                var w=matrix.MultiplyPoint3x4(positions[j]);
                masks[j]=(byte)((w.x<min.x?1:w.x>max.x?2:0)|
                    (w.y<min.y?4:w.y>max.y?8:0)|(w.z<min.z?16:w.z>max.z?32:0));
            }
            var ns=outNormals;var cs=outColors;var tex=outUV;var faces=outTriangles;
            ns.Clear();cs.Clear();tex.Clear();faces.Clear();
            CutVertex Read(int i)=>new(){p=matrix.MultiplyPoint3x4(positions[i]),n=i<normals.Count?normals[i]:Vector3.up,
                color=i<colors.Count?colors[i]:Color.white,uv=i<uv.Count?uv[i]:default};
            var inverse=node.worldToLocalMatrix;
            void Add(CutVertex v){
                points.Add(inverse.MultiplyPoint3x4(v.p));ns.Add(v.n);cs.Add(v.color);tex.Add(v.uv);
            }
            void Emit(List<CutVertex> poly){
                if(poly.Count<3)return;
                int start=points.Count;
                for(int j=2;j<poly.Count;j++){
                    if(Vector3.Cross(poly[j-1].p-poly[0].p,poly[j].p-poly[0].p).sqrMagnitude<=1e-12f)continue;
                    if(start==points.Count)foreach(var v in poly)Add(v);
                    faces.Add(start);faces.Add(start+j-1);faces.Add(start+j);
                }
            }
            var part=new List<CutVertex>(12);var inside=new List<CutVertex>(12);var outside=new List<CutVertex>(12);
            bool changed=false;
            var reuse=cutReuse;
            void Keep(int i){
                    for(int j=0;j<3;j++){
                        int id=indices[i+j];
                        if(reuse[id]==0){
                            points.Add(positions[id]);ns.Add(id<normals.Count?normals[id]:Vector3.up);
                            cs.Add(id<colors.Count?colors[id]:(Color32)Color.white);
                            tex.Add(id<uv.Count?uv[id]:default);
                            reuse[id]=points.Count;
                        }
                        faces.Add(reuse[id]-1);
                    }
            }
            for(int i=0;i<indices.Count;i+=3){
                if((masks[indices[i]]&masks[indices[i+1]]&masks[indices[i+2]])!=0){
                    Keep(i);continue;
                }
                int first=points.Count,face=faces.Count;
                part.Clear();part.Add(Read(indices[i]));part.Add(Read(indices[i+1]));part.Add(Read(indices[i+2]));
                for(int side=0;side<6&&part.Count>0;side++){
                    inside.Clear();outside.Clear();
                    int axis=side/2;
                    float Distance(Vector3 p)=>side%2==0?p[axis]-min[axis]:max[axis]-p[axis];
                    var last=part[^1];float prev=Distance(last.p);
                    foreach(var v in part){
                        float d=Distance(v.p);
                        if((prev<0)!=(d<0)){
                            var intersection=CutVertex.Mix(last,v,prev/(prev-d));
                            inside.Add(intersection);outside.Add(intersection);
                        }
                        (d>=0?inside:outside).Add(v);last=v;prev=d;
                    }
                    Emit(outside);(part,inside)=(inside,part);
                }
                // AABB overlap is not proof that any part of the face was cut.
                // Roll back trial splits when the clipped polygon only touches
                // the hole. Otherwise repeated ramming grows the mesh forever.
                bool removed=false;
                for(int j=2;j<part.Count;j++)
                    if(Vector3.Cross(part[j-1].p-part[0].p,part[j].p-part[0].p).sqrMagnitude>1e-12f){
                        removed=true;break;
                    }
                if(removed){changed=true;continue;}
                int added=points.Count-first;
                points.RemoveRange(first,added);ns.RemoveRange(first,added);
                tex.RemoveRange(first,added);cs.RemoveRange(first,added);
                faces.RemoveRange(face,faces.Count-face);
                Keep(i);
            }
            if(!changed)return null;
            var result=new Mesh{name="Breached tile",indexFormat=IndexFormat.UInt32};
            result.SetVertices(points);result.SetNormals(ns);result.SetColors(cs);result.SetUVs(0,tex);result.SetTriangles(faces,0);
            damagedTiles.Add(result);
            return result;
        }
        static bool SceneryContact(Collider c){
            if(!c||!c.TryGetComponent<ValleySurface>(out var surface)||surface.stair||c.GetComponentInParent<ValleyFixture>())return false;
            if(c is MeshCollider)return surface.bank=="outdoorStone";
            return c is BoxCollider box&&box.size.y>.36f&&surface.bank is ("indoorStone" or "indoorWood" or "outdoorStone" or "outdoorWood");
        }
        void OpenScenery(Collider c,Vector3 at,Vector3 dir){
            bool stone=c is MeshCollider;
            var hole=new Bounds(at+Vector3.up*.23f,stone?new Vector3(1.68f,1.91f,1.68f):new Vector3(2.6f,2.67f,2.6f));
            var direct=c.GetComponent<MeshFilter>();
            if(c is MeshCollider solid){
                var old=solid.sharedMesh;
                var cut=CutMesh(old,c.transform,hole);
                if(!cut)return;
                if(cut.vertexCount==0)solid.enabled=false;else solid.sharedMesh=cut;
                if(direct&&direct.sharedMesh==old)direct.sharedMesh=cut;
                if(damagedTiles.Remove(old))Destroy(old);
            }else if(c is BoxCollider box){
                int axis=box.size.x>box.size.z?0:2;
                var local=box.transform.InverseTransformPoint(at)-box.center;
                float half=box.size[axis]*.5f;
                var center=box.center;var size=box.size;
                float gap=1.27f/Mathf.Max(.05f,box.transform.lossyScale[axis]);
                // Split long fence and wall runs. Preserve the lintel above the opening.
                void Piece(float start,float end,float bottom,float top){
                    if(end-start<.04f||top-bottom<.04f)return;
                    var piece=box.gameObject.AddComponent<BoxCollider>();
                    var pivot=center;var extent=size;
                    extent[axis]=end-start;pivot[axis]+=(start+end)*.5f;
                    extent.y=top-bottom;pivot.y+=(bottom+top)*.5f;
                    piece.size=extent;piece.center=pivot;
                }
                float lo=Mathf.Clamp(local[axis]-gap,-half,half),hi=Mathf.Clamp(local[axis]+gap,-half,half);
                float top=size.y*.5f;
                Piece(-half,lo,-top,top);Piece(hi,half,-top,top);
                Piece(lo,hi,local.y+1.565f,top);Piece(lo,hi,-top,local.y-1.105f);
                box.enabled=false;
            }
            if(!direct){
                foreach(var f in scenery){
                    if(!f||!f.TryGetComponent<Renderer>(out var renderer)||!renderer.bounds.Intersects(hole))continue;
                    pendingFinishes.Enqueue((f,hole));
                }
            }
            var dust=Particles(at,"Impact debris",tint,false,.58f,1.2f,.05f,.31f,1,4,1,new Color(.62f,.54f,.43f,.92f));
            dust.Emit(32);
            Chips(at,dir,false);
            if(!stone&&c is BoxCollider support&&support.size.y>1.45f)SupportLost(at,dir);
        }
        readonly List<Vector3> lostSupports=new();
        void SupportLost(Vector3 at,Vector3 dir){
            int count=1;
            foreach(var other in lostSupports){
                if((at-other).sqrMagnitude<1.44f)return;
                if((at-other).sqrMagnitude<64)count++;
            }
            lostSupports.Add(at);
            if(count>=2)StartCoroutine(CaveIn(at,dir,Mathf.Min(8,2.8f+count*1.2f)));
        }
        ValleyFixture[] collapseCandidates,floodDoors;
        bool NearbyDebris(Vector3 at)=>!player||!player.view||(player.view.transform.position-at).sqrMagnitude<105*105;
        IEnumerator CaveIn(Vector3 at,Vector3 dir,float radius){
            var affected=new List<ValleyFixture>();
            int slice=0;
            foreach(var item in collapseCandidates){
                // Multiple supports can fail in one blast. Spread secondary surveys over frames.
                if(++slice==512){slice=0;yield return null;}
                if(!item||item.Broken||!item.gameObject.activeInHierarchy||item.IsCarried)continue;
                var delta=item.transform.position-at;
                if(delta.y< -1.35f||delta.y>7||delta.x*delta.x+delta.z*delta.z>radius*radius)continue;
                affected.Add(item);
            }
            affected.RemoveAll(f=>!f||f.Broken);
            affected.Sort((a,b)=>a.transform.position.y.CompareTo(b.transform.position.y));
            int n=0;
            foreach(var item in affected){
                if(!item||item.Broken||!item.gameObject.activeInHierarchy)continue;
                if(n++%4==0)yield return new WaitForSeconds(.11f);
                if(!item||item.Broken)continue;
                if(item.portable){item.Toss(dir+Vector3.down*1.5f);continue;}
                if(item.kind is "table" or "chair" or "desk" or "rack" or "fridge"){
                    BreakFurniture(item,item.transform.position,dir+Vector3.down);
                    continue;
                }
                if(item.kind=="glass"){item.Break(item.transform.position,true,n<12);continue;}
                if(n<18)TossTimberFragments(item);
                Collapse(item,at-dir,7,n<24);
            }
            if(n>0)FieldTrace.Record($"FRONT collapse pieces={n}");
        }

        static bool Structural(ValleyFixture item)=>item&&!item.Broken&&item.kind is ("wallPanel" or "door" or "chair" or "table" or "desk" or "rack" or "fridge" or "glass");
        internal static bool Breachable(Collider c,ValleyWorld world)=>
            c.TryGetComponent<ValleyRoadPole>(out _)||world.GroveTree(c,out _)||SceneryContact(c)||c is MeshCollider tile&&world.timberTiles.ContainsKey(tile)||Structural(c.GetComponentInParent<ValleyFixture>());

        internal void BreachImpact(Collider c,Vector3 at,Vector3 dir,float energy,float splash=0)
        {
            if(!c||!c.enabled||energy<=0)return;
            if(c.TryGetComponent<ValleyRoadPole>(out var pole)){pole.Strike(dir,energy);return;}
            if(player.world.GroveTree(c,out var added)){
                if(!forest)forest=FindAnyObjectByType<ValleyForest>();
                if(forest&&Fracture(added,energy,1.15f,at,dir,"wood"))forest.Fell(added,dir,audio);
                return;
            }
            if(SceneryContact(c)){
                if(Fracture(c,energy,c is MeshCollider?3.4f:1.9f,at,dir,"rock"))OpenScenery(c,at,dir);
                return;
            }
            if(c is MeshCollider tile&&player.world.timberTiles.TryGetValue(tile,out var entries)){
                if(!forest)forest=FindAnyObjectByType<ValleyForest>();
                if(!forest)return;
                ValleyManifest.Tree previous=null;
                foreach(var tree in entries){
                    if(tree==null||tree==previous||forest.Down(tree))continue;
                    previous=tree;
                    var root=new Vector3(tree.x,tree.y,-tree.z);
                    float radius=tree.height*.024f*tree.width;
                    var trunk=new Vector3(.018f,.52f,.015f)*tree.height;
                    var point=root+trunk*Mathf.Clamp01(Vector3.Dot(at-root,trunk)/trunk.sqrMagnitude);
                    float gap=Mathf.Max(0,Vector3.Distance(point,at)-radius);
                    if(gap>(splash>0?splash:.19f))continue;
                    var push=splash>0?(point-at).normalized:dir;
                    float force=splash>0?energy*(1-gap/splash):energy;
                    float strength=radius<=.16f?.69f:1.5f+Mathf.Clamp((radius-.16f)*14,0,3);
                    if(Fracture(tree,force,strength,point,push,"wood"))forest.Fell(tree,push,audio);
                    if(splash==0)return;
                }
                return;
            }
            var item=c.GetComponentInParent<ValleyFixture>();
            if(!Structural(item))return;
            bool panel=item.kind=="wallPanel";
            var size=c is BoxCollider box?Vector3.Scale(box.size,box.transform.lossyScale):c.bounds.size;
            float width=Mathf.Max(size.x,size.z),depth=Mathf.Min(size.x,size.z);
            float resistance=panel?Mathf.Clamp(depth*8+width*.27f,.8f,5):item.kind is ("door" or "glass" or "chair" or "table" or "desk" or "rack")?.6f:2;
            if(panel&&width<2.6f&&depth<.19f)resistance=.83f;
            if(!Fracture(item,energy,resistance,at,dir,panel?"rock":"wood"))return;
            Collapse(item,at-dir,6);
            if(panel)SupportLost(at,dir);
        }

        // Snapshot contact geometry at detonation. Only static scenery can be deferred;
        // actors, moving bodies, vehicles and their impulses stay on the simulation tick.
        readonly Queue<(Collider contact,ValleyFixture fixture,Vector3 point,Vector3 direction,
            Vector3 origin,float radius,float damage,float falloff,float knockback,bool fragments)> blastDebris=new();
        // Impulses and combat health are synchronous. Cosmetic parked-car dents
        // retain their local anchor if a door swings before the visual update.
        readonly Queue<(ValleyVehicleDamage target,Vector3 at,Vector3 direction,float strength)> dentWork=new();
        void DrainDents(){
            if(dentWork.Count==0)return;
            double until=Time.realtimeSinceStartupAsDouble+.0012;
            do{
                var dent=dentWork.Dequeue();
                if(!dent.target||!dent.target.isActiveAndEnabled)continue;
                var node=dent.target.transform;
                dent.target.Apply(node.TransformPoint(dent.at),node.TransformDirection(dent.direction),dent.strength);
            }while(dentWork.Count>0&&Time.realtimeSinceStartupAsDouble<until);
        }
        void DrainBlastDebris(){
            DrainDents();
            if(blastDebris.Count==0)return;
            double until=Time.realtimeSinceStartupAsDouble+.0015;
            do{
                var hit=blastDebris.Dequeue();
                var c=hit.contact;
                if(!c||!c.enabled||!c.gameObject.activeInHierarchy)continue;
                var f=hit.fixture;
                if(!f){
                    if(SceneryContact(c))BreachImpact(c,hit.point,hit.direction,hit.damage*hit.falloff/13f);
                    else BreachImpact(c,hit.origin,hit.direction,hit.damage/17f,hit.radius);
                    continue;
                }
                if(f.Broken||f.IsCarried)continue;
                BreachImpact(c,hit.point,hit.direction,hit.damage*hit.falloff/17f);
                if(f.Broken)continue;
                if(f.kind is "glass" or "ceramic")f.Break(hit.point,true,hit.fragments);
                else if(f.portable&&!f.IsCarried)f.Nudge(hit.direction*(hit.knockback*hit.falloff),hit.point,1.5f);
                else if(hit.falloff>.54f&&f.kind is ("wallPanel" or "detail"))SootAt(f.gameObject,hit.origin,hit.radius);
            }while(blastDebris.Count>0&&Time.realtimeSinceStartupAsDouble<until);
        }

        internal void FlagCaseBlast(Vector3 at,float radius,float damage,float knockback,bool playerRound=false,ValleyCharacterDemo shooter=null,bool antiPersonnel=false,bool wreck=false)
        {
            double impactStart=Time.realtimeSinceStartupAsDouble;
            bool submerged=player.world.Map.RiverAbove(at);
            if(!submerged)Cue(wreck?"wreck":"blast",at,1);
            foreach(var actor in ValleyCharacterDemo.BlastActors())
                if(actor&&actor.gameObject.activeInHierarchy)
            {
                if(player.Teams&&(playerRound||shooter)&&actor!=shooter&&!player.CanHit(shooter,actor))continue;
                int before=actor.Health;
                actor.BlastHit(at,radius,antiPersonnel?145:Mathf.Max(115,damage),Mathf.Max(10,knockback));
                if(playerRound)player.RecordHit(actor,before);else player.NpcKill(shooter,actor,before);
            }
            ValleyHouseArmor.Blast(at,radius,damage,playerRound,shooter,antiPersonnel);
            if(submerged)WaterColumn(at,radius);
            else {BlastAtmosphere(at,radius);player.Water.BlastSplash(at);}
            BlastPoles(at,radius);
            float Falloff(Vector3 point)=>1-Mathf.SmoothStep(0,1,Vector3.Distance(point,at)/radius);
            double impactBodies=Time.realtimeSinceStartupAsDouble;
            var moved=new HashSet<Rigidbody>();
            var broken=new HashSet<ValleyFixture>();
            var damaged=new HashSet<ValleyBicyclePart>();
            var vehicles=new HashSet<ValleyVehicleDamage>();
            var fabrics=new HashSet<ValleyFabric>();
            var overlaps=Physics.OverlapSphere(at,radius,player.interactionMask,QueryTriggerInteraction.Ignore);
            double queryEnd=Time.realtimeSinceStartupAsDouble,cycleCost=0,propCost=0;
            double longest=0,geometry=0,skinTime=0,clothTime=0;
            Collider slowest=null,prior=null;
            double last=queryEnd;
            void SampleContact(Collider current){
                double now=Time.realtimeSinceStartupAsDouble;
                if(now-last>longest){slowest=prior;longest=now-last;}
                last=now;prior=current;
            }
            foreach(var contact in overlaps)
            {
                SampleContact(contact);
                if(!contact||!contact.enabled)continue;
                var point=contact is MeshCollider mesh&&!mesh.convex
                    ?contact.bounds.ClosestPoint(at):contact.ClosestPoint(at);
                geometry+=Time.realtimeSinceStartupAsDouble-last;
                var falloff=Falloff(point);
                var direction=(point-at+Vector3.up*.30f).normalized;
                var fixture=contact.GetComponentInParent<ValleyFixture>();
                if(!contact.attachedRigidbody&&falloff>0){
                    if(fixture&&!fixture.IsCarried&&(fixture.portable||fixture.kind is ("wallPanel" or "detail" or "glass" or "ceramic"))
                        &&!contact.GetComponentInParent<ValleyVehicleDamage>()&&!contact.GetComponentInParent<ValleyBicyclePart>()
                        &&!contact.GetComponent<ValleyFabric>()){
                        if(!fixture.Broken&&broken.Add(fixture))
                            blastDebris.Enqueue((contact,fixture,point,direction,at,radius,damage,falloff,knockback,broken.Count<=EffectBudget));
                        continue;
                    }
                    if(!fixture&&(SceneryContact(contact)||player.world.GroveTree(contact,out _)||
                        contact is MeshCollider trunk&&player.world.timberTiles.ContainsKey(trunk))){
                        blastDebris.Enqueue((contact,null,point,direction,at,radius,damage,falloff,knockback,false));
                        continue;
                    }
                }
                if(SceneryContact(contact)&&falloff>0)BreachImpact(contact,point,direction,damage*falloff/13f);
                if(player.world.GroveTree(contact,out _)||contact is MeshCollider wood&&player.world.timberTiles.ContainsKey(wood))
                    BreachImpact(contact,at,direction,damage/17f,radius);
                if(fixture&&broken.Add(fixture)&&!fixture.Broken)
                {
                    double propStart=Time.realtimeSinceStartupAsDouble;
                    BreachImpact(contact,point,direction,damage*falloff/17f);
                    if(fixture.Broken){propCost+=Time.realtimeSinceStartupAsDouble-propStart;continue;}
                    if(fixture.kind is "glass" or "ceramic")fixture.Break(point,true,broken.Count<=EffectBudget);
                    else if(fixture.portable&&!fixture.IsCarried)fixture.Nudge(direction*(knockback*falloff),point,1.5f);
                    else if(falloff>.54f&&fixture.kind is ("wallPanel" or "detail"))
                        SootAt(fixture.gameObject,at,radius);
                    propCost+=Time.realtimeSinceStartupAsDouble-propStart;
                }
                var vehicle=contact.GetComponentInParent<ValleyVehicleDamage>();
                if(vehicle&&vehicles.Add(vehicle)){
                    double startSkin=Time.realtimeSinceStartupAsDouble;
                    float strength=damage*falloff*.075f;
                    if(strength>.17f)dentWork.Enqueue((vehicle,vehicle.transform.InverseTransformPoint(point),
                        vehicle.transform.InverseTransformDirection(direction),strength));
                    skinTime+=Time.realtimeSinceStartupAsDouble-startSkin;
                }
                var fabric=contact.GetComponent<ValleyFabric>();
                if(fabric&&fabrics.Add(fabric)){
                    double startCloth=Time.realtimeSinceStartupAsDouble;
                    fabric.Hit(point,direction,knockback*falloff);
                    clothTime+=Time.realtimeSinceStartupAsDouble-startCloth;
                }
                var bikePart=contact.GetComponentInParent<ValleyBicyclePart>();
                if(bikePart&&damaged.Add(bikePart)){
                    double startCycle=Time.realtimeSinceStartupAsDouble;
                    bikePart.Hit(damage*falloff,point,direction*(knockback*falloff));
                    cycleCost+=Time.realtimeSinceStartupAsDouble-startCycle;
                }
                var body=contact.attachedRigidbody;
                if(body&&!body.isKinematic&&moved.Add(body))
                    body.AddForce(direction*(knockback*falloff),ForceMode.VelocityChange);
            }
            SampleContact(null);
            double impactEnd=Time.realtimeSinceStartupAsDouble;
            if(impactEnd-impactStart>.03)
                Debug.LogWarning($"BLAST HITCH targets={(impactBodies-impactStart)*1000:F1} scenery={(impactEnd-impactBodies)*1000:F1} fixtures={broken.Count} query={(queryEnd-impactBodies)*1000:F1} props={propCost*1000:F1} cycle={cycleCost*1000:F1} contacts={overlaps.Length} geometry={geometry*1000:F1} metal={skinTime*1000:F1} cloth={clothTime*1000:F1} max={longest*1000:F1} object={slowest}");
            float exposure=Falloff(player.transform.position)*Mathf.Clamp01(knockback/11);
            bool wasAlive=player.Health>0;
            if(!player.Allied(shooter)&&exposure>.034f)player.HitByBlast(at,exposure,Falloff(player.transform.position)>.89f,Mathf.RoundToInt((antiPersonnel?145:damage)*Falloff(player.transform.position)));
            if(shooter&&wasAlive&&player.Health<=0)player.Award(shooter.wallet,shooter.Rabbit,ValleyPlayer.Credit.Kill);
        }

        internal ValleyFixture Opportunity(Vector3 from,Vector3 target){
            foreach(var pair in tanks){
                var tank=pair.Key;
                if(!tank||!tank.gameObject.activeInHierarchy)continue;
                var p=ValleyManifest.Point(pair.Value.at);
                float r=pair.Value.radius;
                if((target-p).sqrMagnitude>r*r*.32f||(from-p).sqrMagnitude<r*r*1.25f)continue;
                var hitbox=tank.GetComponentInChildren<Collider>();
                if(hitbox&&Physics.Linecast(from,hitbox.bounds.center,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    &&hit.collider.GetComponentInParent<ValleyFixture>()==tank)return tank;
            }
            return null;
        }
        internal void Burst(ValleyFixture tank)
        {
            if(!tanks.Remove(tank,out var site)) return;
            var at=ValleyManifest.Point(site.at);
            var radius=site.radius;
            foreach(var actor in ValleyCharacterDemo.BlastActors())
                if(actor&&actor.gameObject.activeInHierarchy)
            {
                int before=actor.Health;
                actor.BlastHit(at,radius,135,14);
                if(tank.playerImpact)player.RecordHit(actor,before);
            }
            StartFireResponse(site);
            Cue("blast",at,1);
            ValleyHouseArmor.Blast(at,radius,52);
            BlastAtmosphere(at,radius);
            BlastPoles(at,radius);
            player.Water.BlastSplash(at);
            foreach(var id in site.collapse) Collapse(indexed[id],at,9);
            foreach(var breach in site.breaches)
            {
                var wall=Draw(breach.meshes,at,transform,"Breached wall");
                if(!wall) continue;
                ValleyManifest.ApplyMatrix(wall.transform,breach.at);
                foreach(var box in breach.boxes)
                {
                    var node=Create("Remaining wall collision",ValleyManifest.Point(box.at),wall.transform);
                    node.rotation=ValleyManifest.Turn(box.yaw);
                    node.gameObject.AddComponent<BoxCollider>().size=ValleyManifest.Size(box.size);
                }
                SootAt(wall,at,radius);
            }
            var fragSounds=new HashSet<string>();
            int shards=0;
            foreach(var id in site.lights) if(indexed[id]) indexed[id].Shutdown();
            if(site.monitors!=null)
                foreach(var id in site.monitors) if(indexed[id]) indexed[id].Shutdown();
            foreach(var id in site.fixtures)
            {
                var item=indexed[id];
                if(!item || !item.gameObject.activeInHierarchy || item.Broken) continue;
                if(item.kind is "burner" or "valve") item.Shutdown();
                var range=Vector3.Distance(at,item.transform.position);
                if(item.kind=="door" && item.Recipe?.label!="WINDOW" && range<radius*.65f &&
                    (item.transform.position.y-at.y<3 || range<8.4f)) Collapse(item,at,6);
            }
            foreach(var item in all.OrderBy(item=>(item.transform.position-at).sqrMagnitude))
            {
                if(!item || !item.gameObject.activeInHierarchy || item.Broken) continue;
                var p=item.transform.position;
                var distance=Vector3.Distance(at,p);
                if(distance>radius) break;
                if((item.kind is "glass" or "ceramic") && distance<radius*(item.kind=="glass" ? .76f : .44f))
                    item.Break(p,fragSounds.Add(item.kind),shards++<EffectBudget);
                else if(item.portable && !item.IsCarried && distance<radius*.72f)
                    item.Nudge((p-at).normalized*8, p+Vector3.up*.54f,1.8f);
                else if(distance<radius*.43f && (item.kind is "wallPanel" or "detail" or "serviceFittings"))
                    SootAt(item.gameObject,at,radius);
            }
            SpreadFromBlast(site,at);
            var rangeToPlayer=Vector3.Distance(player.transform.position,at);
            var exposure=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.35f,radius,rangeToPlayer));
            if(exposure>.034f){
                bool alive=player.Health>0;
                player.HitByBlast(at,exposure,rangeToPlayer<2.33f);
                if(alive&&player.Health<=0)player.killer=tank.lastShooter;
            }
        }

        internal void Ignite(ValleyFixture item,bool visible=true)
        {
            if(item.Burning || item.Broken) return;
            item.Burning=true;
            StartCoroutine(Burn(item,visible));
        }

        IEnumerator Burn(ValleyFixture item,bool visible)
        {
            var p=item.transform.position+Vector3.up*.16f;
            ParticleSystem flame=null;
            if(visible)
                flame=FireParticles(p,"Burning timber",item.kind=="woodStair" ? .88f : .69f,.94f);
            var delay=item.kind=="woodStair" ? Random.Range(8.0f,11.0f) : Random.Range(10.0f,14.0f);
            Scorch(item.gameObject,new Color(.49f,.34f,.21f));
            var time=Time.time+(ValleyWeather.Storm?2.3f:delay);
            while(item && item.gameObject.activeSelf && Time.time<time)
            {
                if(Time.time>=nextFireDamage && Vector3.Distance(item.transform.position,player.transform.position)<1.25f)
                {
                    player.FireDamage(6);
                    nextFireDamage=Time.time+.65f;
                }
                yield return null;
            }
            StopFire(flame);
            if(item&&(ValleyWeather.Storm||IsTimber(item))){item.Burning=false;yield break;}
            if(item && item.gameObject.activeSelf) Collapse(item,p,4,visible);
        }

        void Collapse(ValleyFixture item,Vector3 from,float force,bool visible=true)
        {
            if(!item || IsTimber(item) || item.Broken || !item.gameObject.activeSelf) return;
            var p=item.transform.position;
            if(visible&&(item.Burning||NearbyDebris(p)))
            {
                var dust=Particles(p,"Collapsing structure",tint,false,.55f,1.7f,.05f,.43f,
                    force*.31f,force,1.14f,new Color(.46f,.29f,.18f,.94f));
                var push=(p-from).normalized+Vector3.up*.23f;
                dust.transform.rotation=Quaternion.LookRotation(push);
                dust.Emit(19);
                Chips(p,push,false);
                if(item.Burning)
                {
                    // The local chip burst also schedules the collapse sound.
                    SpillFloorContents(item);
                    TossTimberFragments(item);
                }
            }
            item.Disable();
        }

        void SpillFloorContents(ValleyFixture floor)
        {
            var shape=floor.GetComponentInChildren<Collider>();
            if(!shape) return;
            var bounds=shape.bounds;
            foreach(var item in all)
            {
                if(!item || !item.portable || item.IsCarried || item.Support || item.Broken) continue;
                var p=item.transform.position;
                if(p.x>=bounds.min.x && p.x<=bounds.max.x && p.z>=bounds.min.z && p.z<=bounds.max.z &&
                    p.y>=bounds.max.y-.023f && p.y<=bounds.max.y+.36f) item.Toss(Vector3.down*.39f);
            }
        }

        void TossTimberFragments(ValleyFixture item)
        {
            if(!meshes.TryGetValue(timberFragment,out var timber)) return;
            var center=item.transform.position;
            var collision=item.GetComponentInChildren<Collider>();
            var width=collision ? collision.bounds.extents : Vector3.one*.28f;
            for(int i=0;i<4;i++)
            {
                var at=center+new Vector3(Random.Range(-width.x,width.x),.12f,Random.Range(-width.z,width.z));
                Fragment(timber.mesh,timber.material,at,item.transform.rotation*Random.rotation,
                    Vector3.one*Random.Range(.54f,1.7f),Random.insideUnitSphere*.83f+Vector3.down*.60f);
            }
        }

        static void SootAt(GameObject item,Vector3 origin,float radius)
        {
            var block=new MaterialPropertyBlock();
            var sphere=new Vector4(origin.x,origin.y,origin.z,Mathf.Max(.5f,radius*.59f));
            foreach(var renderer in item.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.GetPropertyBlock(block);
                block.SetVector("_SootOrigin",sphere);
                renderer.SetPropertyBlock(block);
            }
        }

        internal static void Scorch(GameObject item,Color color)
        {
            var block=new MaterialPropertyBlock();
            foreach(var renderer in item.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor",color);
                renderer.SetPropertyBlock(block);
            }
        }

        internal ValleyCharacterDemo CreateAnimationDemo()
        {
            var demo=new GameObject("Valley patrol character").AddComponent<ValleyCharacterDemo>();
            demo.Bind(transform,tint,audio);
            return demo;
        }

        internal ParticleSystem Particles(Vector3 at,string name,Material material,bool loop,float shortLife,float longLife,
            float small,float large,float slow,float fast,float gravity,Color? color=null,int rate=0)
        {
            var node=Create(name,at);
            var ps=node.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.loop=loop;
            main.startLifetime=new ParticleSystem.MinMaxCurve(shortLife,longLife);
            main.startSpeed=new ParticleSystem.MinMaxCurve(slow,fast);
            main.startSize=new ParticleSystem.MinMaxCurve(small,large);
            main.gravityModifier=gravity;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=125;
            if(color.HasValue) main.startColor=color.Value;
            var shape=ps.shape;
            shape.shapeType=loop ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
            shape.radius=loop ? .025f : .11f;
            shape.angle=loop ? 14 : 32;
            var emission=ps.emission;
            emission.rateOverTime=rate;
            var renderer=node.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            ps.Play();
            if(!loop) Destroy(node.gameObject,longLife+.16f);
            return ps;
        }

        internal void WaterColumn(Vector3 origin,float radius){
            player.Water.Shock(origin,radius);
            float level=player.world.Map.WaterLevel(origin);
            float size=Mathf.Clamp(radius/5.6f,.66f,1.32f)/(1+.16f*Mathf.Max(0,level-origin.y));
            origin.y=level;
            player.Water.Splash(origin,Vector3.up,2.15f*size,"impact");
            if((player.view.transform.position-origin).sqrMagnitude>90*90)return;
            var jet=AtmosphereParticles(origin,"Burst water column",ParticleLook.Drop,false,.7f,2.6f,.041f,.168f,0,0,1,new Color(.78f,.92f,1,.94f));
            var foam=AtmosphereParticles(origin,"Foam crown",ParticleLook.Mist,false,.47f,1.26f,.28f,1.16f,0,0,.47f,new Color(.89f,.98f,1,.83f));
            var haze=AtmosphereParticles(origin,"Spray drift",ParticleLook.Mist,false,1.12f,2.25f,.42f,1.52f,0,0,.12f,new Color(.78f,.89f,.93f,.44f));
            for(int i=0;i<120;i++){
                float angle=i*2.39996f;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float r=Random.value;
                var start=origin+radial*r*.57f*size;
                float rise=(12.6f-7*r)*Random.Range(.8f,1.07f)*Mathf.Sqrt(size);
                jet.Emit(new ParticleSystem.EmitParams{position=start,velocity=Vector3.up*rise+radial*(.4f+3*r)*size,startLifetime=2*rise/9.81f},1);
                if(i<90)foam.Emit(new ParticleSystem.EmitParams{position=start,velocity=(radial*r*2.5f+Vector3.up*rise*.68f)*size},1);
                if(i<42)haze.Emit(new ParticleSystem.EmitParams{position=start,velocity=(radial*r*2.3f+Vector3.up*rise*.32f)*size+ValleyFlight.Wind*.12f},1);
            }
        }

        internal string ShotSurface(RaycastHit hit,ValleyFixture fixture){
            if(fixture)return fixture.ImpactMaterial;
            if(hit.collider.GetComponentInParent<ValleyVehicleDamage>())return "metal";
            var bank=hit.collider.GetComponent<ValleySurface>()?.bank;
            if(bank=="terrain")bank=GroundBank(hit.point);
            return bank switch{
                "outdoorWood" or "indoorWood"=>"wood",
                "sand" or "riverSand"=>"sand",
                "dirtLeaf" or "grass" or "dirt" or "mud"=>"soil",
                "metal" or "steel"=>"metal",
                _=>"rock"
            };
        }

        readonly Queue<GameObject> cuts=new();
        Material fibreCut;
        internal void MeleeImpact(RaycastHit hit,Vector3 swing,bool blade,ValleyCharacterDemo attacker){
            var fixture=hit.collider.GetComponentInParent<ValleyFixture>();
            string surface=ShotSurface(hit,fixture);
            var normal=hit.normal;var at=hit.point;
            var direction=(swing.normalized-normal).normalized;
            Contact(at,normal,direction,surface,blade?.82f:1);
            if(fixture&&fixture.kind=="carTire"){
                if(blade&&fixture.durability>0)fixture.ToyImpact(fixture.durability+.01f,at,direction);
                return;
            }
            var vehicle=hit.collider.GetComponentInParent<ValleyHouseArmor>();
            if(vehicle){vehicle.HullHit(1.2f,!attacker,attacker,false,at,normal,direction);return;}
            if(blade&&surface=="rock")Contact(at,normal,direction,"metal",.38f,true);
            if(fixture&&fixture.kind is "carDoor" or "carBody" or "carLid" or "glass" or "carLens")
                fixture.ToyImpact(.52f,at,direction);
            else if(fixture&&surface is "metal" or "plastic"){
                var damage=fixture.GetComponent<ValleyVehicleDamage>()??fixture.gameObject.AddComponent<ValleyVehicleDamage>();
                damage.Apply(at,-normal,surface=="plastic"?1.65f:.36f);
            }
            if(!blade||surface is not ("wood" or "plastic"))return;
            // Retain a bounded number of tapered grooves in the struck object's frame.
            while(cuts.Count>=80)Destroy(cuts.Dequeue());
            if(!fibreCut)fibreCut=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.081f,.044f,.026f)};
            var groove=new GameObject("Cut grain");
            var along=Vector3.ProjectOnPlane(swing,normal);
            if(along.sqrMagnitude<.00001f)along=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up);
            groove.transform.SetPositionAndRotation(at+normal*.0015f,Quaternion.LookRotation(along,normal)*Quaternion.Euler(0,90,0));
            groove.transform.localScale=new Vector3(.19f,.009f,.014f);
            groove.transform.SetParent(hit.collider.transform,true);
            groove.AddComponent<MeshFilter>().sharedMesh=Grit();
            groove.AddComponent<MeshRenderer>().sharedMaterial=fibreCut;cuts.Enqueue(groove);
        }

        Mesh gritMesh;
        Mesh Grit(){
            if(gritMesh)return gritMesh;
            // Split the faces so each facet keeps its own normal and tint in flight.
            var corners=new Vector3[]{new(.04f,.31f,-.07f),new(-.11f,-.21f,.06f),
                new(-.5f,.02f,-.13f),new(-.08f,.04f,.41f),new(.47f,-.06f,.23f),
                new(.35f,.07f,-.25f),new(-.19f,-.04f,-.33f)};
            var v=new Vector3[30];var c=new Color[30];var indices=new int[30];
            for(int j=0;j<10;j++){
                int a=j%5+2,b=(j+1)%5+2;
                v[j*3]=corners[j/5];v[j*3+1]=corners[j<5?a:b];v[j*3+2]=corners[j<5?b:a];
                float tintValue=(j<5?.78f:.48f)+.044f*(j%5);
                for(int k=3*j;k<3*j+3;k++){indices[k]=k;c[k]=new Color(tintValue,tintValue,tintValue,1);}
            }
            gritMesh=new Mesh{name="Fractured grit",vertices=v,colors=c,triangles=indices};
            gritMesh.RecalculateNormals();gritMesh.RecalculateBounds();
            return gritMesh;
        }

        internal void Contact(Vector3 at,Vector3 normal,Vector3 direction,string surface,float energy,bool small=false)
        {
            if(energy<.10f || (audio.listener.position-at).sqrMagnitude>52*52) return;
            if(player.world.Map.RiverAbove(at))return;
            var bank=surface switch
            {
                "wood"=>"wood-splinter","metal"=>"metal-ricochet","sand" or "soil"=>"sand-contact",
                "paper"=>"paper-contact","cloth"=>"cloth-contact","vinyl"=>"vinyl-contact",
                "plastic"=>"plastic-contact",_=>"rock-contact"
            };
            Cue(bank,at,Mathf.Min(.98f,energy*(small ? .43f : .74f)));
            if(energy<.28f || surface is "paper" or "cloth" or "vinyl") return;
            bool spark=surface=="metal",stone=surface=="rock",soft=surface is "sand" or "soil" or "wood" or "plastic";
            bool near=(player.transform.position-at).sqrMagnitude<144;
            var colour=surface switch {
                "metal"=>new Color(1,.74f,.36f),"rock"=>new Color(.48f,.46f,.45f),
                "wood"=>new Color(.66f,.39f,.18f),"plastic"=>new Color(.72f,.79f,.85f),
                "soil"=>new Color(.31f,.215f,.135f),
                _=>new Color(.78f,.65f,.43f)};
            var dust=Particles(at+normal*.023f,spark?"Metal skips":"Impact "+surface,
                spark||stone||soft?tint:particles,false,.10f,spark?.29f:.61f,spark?.007f:.012f,stone?.081f:spark?.019f:surface=="sand"?.032f:.052f,0,0,spark?.58f:1,colour);
            if(soft||stone){
                var chip=dust.GetComponent<ParticleSystemRenderer>();
                chip.renderMode=ParticleSystemRenderMode.Mesh;chip.mesh=Grit();
                var main=dust.main;main.startRotation3D=true;
                main.startRotationX=main.startRotationY=main.startRotationZ=new ParticleSystem.MinMaxCurve(0,6.28f);
                var spin=dust.rotationOverLifetime;spin.enabled=true;spin.separateAxes=true;
                spin.x=new ParticleSystem.MinMaxCurve(-16,16);
                spin.y=new ParticleSystem.MinMaxCurve(-23,23);
                spin.z=new ParticleSystem.MinMaxCurve(-12,12);
            }
            if(spark){
                var streak=dust.GetComponent<ParticleSystemRenderer>();
                streak.renderMode=ParticleSystemRenderMode.Stretch;streak.velocityScale=.028f;streak.lengthScale=1.7f;
            }
            var tangent=Vector3.ProjectOnPlane(direction,normal).normalized;
            int count=Mathf.Clamp(Mathf.RoundToInt(7+energy*15),7,near?31:10);
            for(int i=0;i<count;i++){
                var fan=normal*(spark?.42f:.84f)+tangent*(spark?1.1f:.48f)+Random.insideUnitSphere*(spark?.39f:.77f);
                dust.Emit(new ParticleSystem.EmitParams {position=at+normal*.023f,
                    startColor=Color.Lerp(colour,Color.white,Random.value*(spark?.75f:.22f)),
                    velocity=fan.normalized*Random.Range(1.4f,spark?9.4f:4.25f)*Mathf.Clamp(energy,.6f,1.28f)},1);
            }
            if(near&&(soft||stone)){
                colour.a=soft?.35f:.23f;
                var haze=AtmosphereParticles(at,"Surface dust",ParticleLook.Mist,false,.28f,soft?.91f:.57f,
                    .12f,soft?.55f:.34f,0,0,.042f,colour);
                for(int i=0;i<(soft?12:6);i++)haze.Emit(new ParticleSystem.EmitParams{
                    position=at+normal*.048f+Random.insideUnitSphere*.072f,velocity=normal*Random.Range(.49f,1.71f)+tangent*.91f+Random.insideUnitSphere*.94f},1);
            }
        }

        internal void BreakFurniture(ValleyFixture item,Vector3 point,Vector3 direction)
        {
            Cue("plastic-break",point,.73f);
            foreach(var source in item.GetComponentsInChildren<MeshFilter>())
            {
                if(source.GetComponentInParent<ValleyFixture>()!=item || !source.sharedMesh) continue;
                var original=source.GetComponent<MeshRenderer>();
                Fragment(source.sharedMesh,original.sharedMaterial,source.transform.position,source.transform.rotation,
                    source.transform.lossyScale,direction.normalized*2.3f+Vector3.up*1.15f+Random.insideUnitSphere*.72f);
            }
            item.Disable();
        }

        void Fragment(Mesh mesh,Material material,Vector3 at,Quaternion turn,Vector3 scale,Vector3 force)
        {
            if(!NearbyDebris(at))return;
            var part=Create("Loose fragment",at);
            part.SetPositionAndRotation(at,turn);
            part.localScale=scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            var collider=part.gameObject.AddComponent<BoxCollider>();
            collider.center=mesh.bounds.center;
            collider.size=Vector3.Max(Vector3.one*.024f,mesh.bounds.size);
            var body=part.gameObject.AddComponent<Rigidbody>();
            body.mass=.62f;
            body.linearVelocity=force;
            body.angularVelocity=Random.insideUnitSphere*6.9f;
            part.gameObject.AddComponent<ValleyFragmentSound>().Bind(audio,material.GetInt("_Kind") is 40 or 47 ? "metal-land" : "floor-land");
            Destroy(part.gameObject,30);
        }
    }
}
