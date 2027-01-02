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
        [Serializable] sealed class Vehicle {
            public float[] at,cabin;
            public float yaw;
            [NonSerialized] internal bool adjusted;
            [NonSerialized] internal Vector3 anchor;
            [NonSerialized] internal Quaternion inverse;
        }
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
        internal int Leaks => leakyPipes;
        internal Material ParticleMaterial => particles;
        internal ValleyPlayer Operator => player;

        public void Bind(ValleyManifest manifest,ValleyPlayer owner,ValleyAudio sound)
        {
            player=owner; audio=sound;
            PrepareAtmosphere();
            DetailAssets();
            var file=Resources.Load<TextAsset>("ValleyMap/Fixtures");
            if(!file) return;
            var recipe=JsonUtility.FromJson<Data>(file.text);
            debris=recipe.debris;
            if(recipe.tents!=null) tents=recipe.tents;
            if(recipe.vehicles!=null) vehicles=recipe.vehicles;
            if(recipe.trees!=null) nearbyTrees=recipe.trees;
            places=recipe.places;
            PlacePoles(places?.MainRoad);
            PlacePoles(places?.Approach);
            floor=recipe.floor;
            if(!string.IsNullOrEmpty(floor?.values)) footBanks=Convert.FromBase64String(floor.values);
            all=FindObjectsByType<ValleyFixture>(FindObjectsInactive.Include);
            player.Resupply?.BindStock(all);
            if(!ValleyResupply.BagsEnabled){
                foreach(var item in all)if(item.kind=="supply")item.gameObject.SetActive(false);
                all=all.Where(item=>item.kind!="supply").ToArray();
            }
            WatchPoints=all.Where(f=>f.kind is "glass" or "faucet" or "valve" or "burner" or "light" or "fridge").ToArray();
            FitBathWindows();
            buildingPanes.Clear();
            var kinds=all.ToLookup(item=>item.kind);
            ValleyTailLens.Bind(kinds);
            var mirror=player.world.GetComponent<ValleyGuestMirror>();
            if(mirror)mirror.RegisterVehicles(kinds["glass"]);
            floodDoors=kinds["door"].ToArray();
            timberPanels=all.Where(IsTimber).ToArray();
            collapseCandidates=all.Where(f=>f.kind is "wallPanel" or "door" or "detail" or "glass" or "table" or "chair" or "desk" or "rack" or "fridge").ToArray();
            indexed=new ValleyFixture[manifest.objects.Length];
            var bound=new HashSet<ValleyFixture>();
            // Interior, trim, glass and shell parts can share both kind
            // and origin (sometimes even the label). The scene builder
            // places each source mesh directly under its own fixture.
            // Never borrow a surface from an attached door or hub.
            static bool OwnsSurface(Transform fixture,string key){
                for(int k=0;k<fixture.childCount;k++){
                    var child=fixture.GetChild(k);
                    if(child.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh&&
                        f.sharedMesh.name.StartsWith(key,StringComparison.Ordinal))return true;
                }
                return false;
            }
            int exactParts=0,alternateParts=0,unboundParts=0;
            // Every fixture still uses the exact mesh, label and 6 mm test below.
            // A short local list preserves scene order (including coincident
            // windows). Also insert border pieces into the neighbouring lists.
            static int Bin(float v)=>Mathf.FloorToInt(v*.25f);
            var local=new Dictionary<(string,int,int),List<ValleyFixture>>();
            foreach(var item in all){
                var at=item.transform.position;
                for(int x=Bin(at.x-.007f);x<=Bin(at.x+.007f);x++)
                for(int z=Bin(at.z-.007f);z<=Bin(at.z+.007f);z++){
                    var key=(item.kind,x,z);
                    if(!local.TryGetValue(key,out var group))local.Add(key,group=new List<ValleyFixture>(4));
                    group.Add(item);
                }
            }
            bool compareOwners=BattleRules.Has("--bank-parity");
            int checkedParts=0;
            for(int i=0;i<indexed.Length;i++)
            {
                var part=manifest.objects[i];
                var p=new Vector3(part.matrix[12],part.matrix[13],-part.matrix[14]);
                local.TryGetValue((part.kind,Bin(p.x),Bin(p.z)),out var items);
                // Fourteen SVX panes share the body origin. Door glass is
                // carried by its parent, whereas outer lamps and fixed glass
                // must receive the parking grade directly. Resolve the baked
                // label before comparing origins, including round-off ties.
                bool namedPane=part.kind=="glass"&&part.car>=0&&
                    part.label?.StartsWith("Starex ",StringComparison.Ordinal)==true;
                const float tolerance=.006f*.006f;
                string signature=part.car>=0&&part.meshes?.Length>0?$"ValleyMesh-{part.meshes[0]}-":null;
                ValleyFixture FindOwner(IEnumerable<ValleyFixture> candidates,out bool matched){
                    matched=false;
                    if(candidates==null)return null;
                    ValleyFixture result=null;
                    float bestDistance=tolerance;
                    foreach(var item in candidates){
                        if(bound.Contains(item)||namedPane&&item.name!=part.label)continue;
                        var distance=(item.transform.position-p).sqrMagnitude;
                        if(distance>=tolerance)continue;
                        bool direct=signature!=null&&OwnsSurface(item.transform,signature);
                        if(matched&&!direct||matched==direct&&distance>=bestDistance)continue;
                        result=item;
                        bestDistance=distance;
                        matched=direct;
                        if(matched&&distance==0)break;
                    }
                    return result;
                }
                indexed[i]=FindOwner(items,out bool matched);
                if(compareOwners){
                    if(FindOwner(kinds[part.kind],out bool prior)!=indexed[i]||prior!=matched)
                        throw new InvalidOperationException("Mismatched fixture at "+i);
                    checkedParts++;
                }
                if(signature!=null){
                    if(matched)exactParts++;
                    else if(indexed[i])alternateParts++;
                    else unboundParts++;
                }
                if(indexed[i]){
                    bound.Add(indexed[i]);
                    if(part.kind=="glass"&&part.car<0)buildingPanes.Add(indexed[i]);
                }
            }
            if(compareOwners)Debug.Log($"FIXTURE PARITY checked={checkedParts} groups={local.Count}");
            if(BattleRules.Has("--park-shell-review")||BattleRules.Has("--parked-feet"))
                Debug.Log($"PARK OWNER mesh={exactParts} coordinate={alternateParts} missing={unboundParts}");
            var interiors=indexed.Select((item,i)=>new {item,car=manifest.objects[i].car})
                .Where(pair=>pair.item!=null && pair.car>=0 && (pair.item.kind is "carCabin" or "carTrim" or "carStorage"))
                .GroupBy(pair=>pair.car).ToDictionary(group=>group.Key,group=>group.Select(pair=>pair.item).ToArray());
            foreach(var supports in interiors.Values)
                foreach(var support in supports)support.BindInteriorSurfaces();
            for(int i=0;i<indexed.Length;i++)
                if(indexed[i] && interiors.TryGetValue(manifest.objects[i].car,out var carSupports)) indexed[i].vehicleInterior=carSupports;
            FitCourse(manifest);
            BindSpills();
            // Bind the static tiles during scene setup, before actors spawn.
            scenery=player.world.GetComponentsInChildren<MeshFilter>(true).Where(f=>
                f.name is "Granite" or "Wood" or "Wall finish" or "Finished metal" or "Brick" or "Glazing" or "Walnut" or "Ceramic" or "Solid"
                &&!separateRails.Contains(f)&&!f.GetComponentInParent<ValleyFixture>()).ToArray();
            ReserveCutBuffers();
            BindWallControls(kinds);
            PrepareRims();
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
            PrepareWindowEffects(particles);
            // Reuse a single neutral URP material for rigid fragments, independent
            // of the source scenery's vertex-colour conversion and emission.
            fibreCut=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Impact chips and cuts",color=new Color(.081f,.044f,.026f)};
            fibreCut.SetFloat("_Smoothness",.11f);
            chipTint=new MaterialPropertyBlock();
            PrepareFireReserve();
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
            SettleCivilianFleet(manifest,recipe.wheels);
            if(recipe.wheels!=null)
                foreach(var wheel in recipe.wheels)
                    if(indexed[wheel.id]) indexed[wheel.id].SetWheelHub(indexed[wheel.hub]);
            foreach(var tent in tents)
                if(indexed[tent.id] && tent.ramp?.Length==5) TentColliders(indexed[tent.id],tent);
            foreach(var f in all)TrackFixture(f);
            burstTargets=all.Where(f=>f.portable||f.kind is "glass" or "ceramic" or "wallPanel" or "detail" or "serviceFittings").ToArray();
            if(recipe.monitors!=null)
                foreach(var monitor in recipe.monitors)
                {
                    var item=indexed[monitor.id];
                    if(!item) continue;
                    var device=item.gameObject.AddComponent<ValleyMonitor>();
                    device.listener=owner.view;
                    device.views=monitor.views;
                }
            ValleyParkedDetail.Fit(manifest,indexed);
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
                var offset=at-(car.adjusted?car.anchor:ValleyManifest.Point(car.at));
                var dimensions=car.cabin;var van=dimensions?.Length==5;
                var floor=van ? dimensions[3] : .13f;var ceiling=van ? dimensions[4] : .62f;
                if(Mathf.Abs(offset.x)>3||Mathf.Abs(offset.z)>3)continue;
                var local=(car.adjusted?car.inverse:Quaternion.Inverse(ValleyManifest.Turn(car.yaw)))*offset;
                if(local.y<=floor||local.y>=ceiling)continue;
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

        // Bind once after fixture links are resolved. Static walls, windows
        // and decorations need no per-frame or per-physics-step callbacks.
        readonly List<ValleyFixture> mechanisms=new(),followers=new(),loose=new();
        internal void TrackFixture(ValleyFixture f)
        {
            if(f.portable)loose.Add(f);
            if(f.NeedsMotion)(f.motionDriver ? followers : mechanisms).Add(f);
        }
        void FixedUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("MapInteractions.FixedUpdate");
            if(!player)return;
            for(int i=0;i<loose.Count;i++){
                var f=loose[i];
                if(f && f.isActiveAndEnabled)f.StepLooseProp();
            }
        }
        static void AnimateFixtures(List<ValleyFixture> fixtures,float dt)
        {
            for(int i=0;i<fixtures.Count;i++){
                var f=fixtures[i];
                if(f && f.isActiveAndEnabled)f.AnimateFixture(dt);
            }
        }
        void Update()
        {
            using var entryAudit=ValleyEntryReview.Measure(3);
            using var frameTimer=new FieldTrace.Measurement("MapInteractions.Update");
            if(!player)return;
            using(new FieldTrace.Measurement("Map.mechanisms")){
                AnimateFixtures(mechanisms,Time.deltaTime);
                AnimateFixtures(followers,Time.deltaTime);
            }
            if(!player.Paused)using(new FieldTrace.Measurement("Map.drain"))DrainBlastDebris();
            TrimStones();
            TrimFinishes();
            TickCourse();
            if(vents.Count>0&&!player.Paused)VentTick();
            if(pools.Count>0&&!player.Paused&&!manualFloodClock)using(new FieldTrace.Measurement("Map.water"))WaterTick(Time.deltaTime);
            using(new FieldTrace.Measurement("Map.venue"))CheckVenueAudio();
            using(new FieldTrace.Measurement("Map.fire"))UpdateWildfire();
            if(Time.time<nextLampCheck)return;
            nextLampCheck=Time.time+.13f;
            using(new FieldTrace.Measurement("Map.response"))UpdateFireResponse(Time.time);

            foreach(var (light,item) in lamps)
            {
                if(light && light.gameObject.activeInHierarchy)
                    light.enabled=item.enabledState && (light.transform.position-player.transform.position).sqrMagnitude<14*14;
            }
            flows.RemoveAll(flow=>!flow);
            if(!player.Paused)foreach(var jet in pipeJets)UpdateJet(jet);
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

        // Glazing set by the fixture manifest. Vehicle safety glass keeps its
        // own finer chips. Shops and street fixtures use this same pane bank.
        readonly HashSet<ValleyFixture> buildingPanes=new();
        internal void StreetPaneChips(Vector3 at,Vector3 velocity,float amount=1)
        {
            Cue("window",at,.86f);
            if(!NearbyDebris(at))return;
            ScatterPane(at,velocity,amount);
        }

        internal void PaneChips(Vector3 at){
            Cue("window",at,.86f);
            if(debris?.glass==null||debris.glass.Length==0||!NearbyDebris(at))return;
            var (mesh,material)=meshes[debris.glass[Random.Range(0,debris.glass.Length)]];
            var chips=Particles(at,"Vehicle safety glass",material,false,.21f,.83f,.009f,.064f,1.1f,4.6f,1.4f);
            var r=chips.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Mesh;r.mesh=mesh;
            var spin=chips.rotationOverLifetime;spin.enabled=true;spin.z=new ParticleSystem.MinMaxCurve(-9,9);
            chips.Emit(32);
        }
        internal void Shatter(ValleyFixture item,Vector3 at,bool sound=true,bool fragments=true)
        {
            var spec=item.Recipe;
            var ceramic=item.kind!="glass";
            var source=ceramic ? debris?.ceramic : debris?.glass;
            if(fragments&&!ceramic&&buildingPanes.Contains(item)){
                var face=item.transform.forward;
                if(player&&Vector3.Dot(at-player.transform.position,face)<0)face=-face;
                if(ScatterPane(at,face))fragments=false;
            }
            if(fragments && source?.Length>0 && NearbyDebris(at))
            {
                var (mesh,material)=meshes[source[Random.Range(0,source.Length)]];
                var particles=Particles(at,"Glass and ceramic fragments",material,false,.25f,1.2f,.036f,.13f,2.2f,7,1);
                var renderer=particles.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode=ParticleSystemRenderMode.Mesh;
                if(item.kind=="ceramic")DetailAssets();
                if(item.kind=="ceramic" && glaze is {Length:>0})ScatterChips(particles,true);
                else{
                    renderer.mesh=mesh;
                    var rotation=particles.rotationOverLifetime;
                    rotation.enabled=true;
                    rotation.z=new ParticleSystem.MinMaxCurve(-6,8);
                }
                particles.Emit(18);
            }
            if(sound) Cue(item.kind=="glass" ? "window" : item.kind=="ceramic" ? "ceramic" : "small",at,.94f);
            if(spec!=null && HasPoint(spec.leakAt))
            {
                leakyPipes++;
                if(item.kind=="ceramic")SettlePottery(item);
                var remnant=Draw(spec.remnant,item.transform.position,transform,"Broken fixture base");
                if(remnant) remnant.transform.rotation=item.transform.rotation;
                var outlet=ValleyManifest.Point(spec.leakAt);
                var direction=ValleyManifest.Point(spec.leakVelocity);
                leaks.Add((outlet,direction));
                BrokenPipe(outlet,direction);
                AddJet(outlet,direction);
            }
        }

        readonly Dictionary<object,float> structuralHits=new();
        bool Fracture(object part,float energy,float strength,Vector3 at,Vector3 dir,string material)
        {
            structuralHits.TryGetValue(part,out float total);
            // A facade gets its own matching face chips. Do not also
            // eject a second burst of dark boulders through the opening.
            string contactMaterial=material;
            if(material=="rock"&&part is BoxCollider skin&&FacingStock(skin,out bool wood,out _,out _,out _))
                contactMaterial=wood?"wood":"mortar";
            Contact(at,-dir,dir,contactMaterial,Mathf.Min(1,energy));
            if(total+energy<strength){
                structuralHits[part]=total+energy;
                if(part is ValleyFixture wall&&wall.kind=="wallPanel")
                    PlasterHit(wall,at,(total+energy)/strength);
                return false;
            }
            structuralHits.Remove(part);
            if(part is not ValleyManifest.Tree&&part is not ValleyEstateTree&&material is not ("metal" or "glass"))Cue("structure-collapse",at,.78f);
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
        // Small structural changes stay synchronous. The overlays of a
        // breached box and large stone batches each share a frame budget.
        readonly struct FinishCut {
            internal readonly MeshFilter tile;
            internal readonly Bounds hole;
            internal readonly Quaternion? turn;
            internal readonly bool wholeParts;
            internal FinishCut(MeshFilter tile,Bounds hole,Quaternion? turn,bool wholeParts=false){
                this.tile=tile;this.hole=hole;this.turn=turn;this.wholeParts=wholeParts;
            }
            public static implicit operator FinishCut((MeshFilter tile,Bounds hole) pair)=>new(pair.tile,pair.hole,null);
        }
        readonly Queue<FinishCut> pendingFinishes=new();
        FinishCut workingFinish;
        readonly TileCut structuralCut=new(),finishCut=new();
        IEnumerator finishWork;
        MeshFilter workingTile;
        Mesh workingMesh;
        void ReserveCutBuffers(){
            // Allocate steady-state scratch lists at level load, rather than
            // growing ten buffers together on the first large facade impact.
            int v=0,c=0;
            Mesh example=null;
            foreach(var f in scenery){
                var m=f.sharedMesh;
                if(!m||m.subMeshCount!=1||!m.isReadable)continue;
                v=Math.Max(v,m.vertexCount);c=Math.Max(c,(int)m.GetIndexCount(0));
                if(!example&&m.vertexCount>=64&&m.vertexCount<1800&&m.GetIndexCount(0)>24&&
                   m.GetTopology(0)==MeshTopology.Triangles)example=m;
            }
            finishCut.Reserve(Math.Min(240000,v),Math.Min(720000,c));
            structuralCut.Reserve(8192,24576);
            if(!syncRocks){
                stoneCut.Reserve(32000,96000);
                PrimeStoneJob(example);
            }
        }
        void TrimFinishes(){
            if(finishWork==null&&pendingFinishes.Count==0)return;
            using var timer=new FieldTrace.Measurement("Map.trim");
            finishCut.until=Time.realtimeSinceStartupAsDouble+.0012;
            do{
                if(finishWork==null){
                    workingFinish=pendingFinishes.Dequeue();
                    workingTile=workingFinish.tile;
                    if(!workingTile||!workingTile.sharedMesh)continue;
                    workingMesh=workingTile.sharedMesh;
                    finishWork=finishCut.Run(workingMesh,workingTile.transform,workingFinish.hole,true,turn:workingFinish.turn,wholeParts:workingFinish.wholeParts);
                }
                if(finishWork.MoveNext())break;
                finishWork=null;
                var cut=finishCut.output;
                finishCut.output=null;
                if(!workingTile||workingTile.sharedMesh!=workingMesh){
                    // A synchronous impact may have changed this mesh while
                    // we yielded. Never publish an obsolete copy over it.
                    if(cut)Destroy(cut);
                    if(workingTile&&workingTile.sharedMesh)pendingFinishes.Enqueue(workingFinish);
                }else if(cut){
                    workingTile.sharedMesh=cut;
                    if(workingTile.TryGetComponent<MeshCollider>(out var shell)&&shell.sharedMesh==workingMesh){
                        if(cut.vertexCount>2&&cut.GetIndexCount(0)>0)shell.sharedMesh=cut;
                        else shell.enabled=false;
                    }
                    damagedTiles.Add(cut);
                    if(damagedTiles.Remove(workingMesh))Destroy(workingMesh);
                }
                workingTile=null;workingMesh=null;
            }while(pendingFinishes.Count>0&&Time.realtimeSinceStartupAsDouble<finishCut.until);
        }
        Mesh CutMesh(Mesh source,Transform node,Bounds hole){
            using var cutCost=new FieldTrace.Measurement("Map.structural");
            var work=structuralCut.Run(source,node,hole,false);
            while(work.MoveNext()){}
            var mesh=structuralCut.output;
            structuralCut.output=null;
            if(mesh)damagedTiles.Add(mesh);
            return mesh;
        }
        sealed class TileCut {
            readonly List<Vector3> cutPositions=new(),cutNormals=new(),outPositions=new(),outNormals=new();
            readonly List<Color32> cutColors=new(),outColors=new();
            readonly List<Vector2> cutUV=new(),outUV=new();
            readonly List<int> cutTriangles=new(),outTriangles=new();
            byte[] cutMasks=Array.Empty<byte>();
            int[] cutReuse=Array.Empty<int>();
            internal double until;
            internal Mesh output;
            internal void Reserve(int vertices,int corners){
                int v=vertices+512,c=corners+768;
                cutPositions.Capacity=cutNormals.Capacity=cutColors.Capacity=cutUV.Capacity=v;
                outPositions.Capacity=outNormals.Capacity=outColors.Capacity=outUV.Capacity=v;
                cutTriangles.Capacity=outTriangles.Capacity=c;
                cutMasks=new byte[v];cutReuse=new int[v];
            }
            readonly List<CutVertex> polyA=new(12),polyB=new(12),polyC=new(12);
            // Only walkable supports keep faces in the breach. Keeping
            // *every* horizontal face leaves unsupported coping, sill and
            // rail caps suspended above the hole. Sample once per envelope,
            // reusing it across adjoining material batches.
            struct Support {
                internal Matrix4x4 local;
                internal Vector3 half;
            }
            readonly List<Support> protectedFloors=new(24);
            readonly Collider[] near=new Collider[96];
            Bounds protectedHole;
            Quaternion protectedAngle;
            bool prepared;
            void FindFloors(Bounds hole,Quaternion angle,Matrix4x4 toWorld){
                if(prepared&&protectedHole.Equals(hole)&&protectedAngle==angle)return;
                prepared=true;protectedHole=hole;protectedAngle=angle;
                protectedFloors.Clear();
                var reach=hole.extents+new Vector3(.12f,.29f,.12f);
                int n=Physics.OverlapBoxNonAlloc(hole.center,reach,near,angle,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                var found=n==near.Length?Physics.OverlapBox(hole.center,reach,angle,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore):near;
                if(found!=near)n=found.Length;
                for(int i=0;i<n;i++){
                    if(found[i] is not BoxCollider b||!b.enabled||b.attachedRigidbody)continue;
                    var fixture=b.GetComponentInParent<ValleyFixture>();
                    bool timber=fixture&&fixture.kind is ("woodFloor" or "woodStair");
                    if(fixture&&!timber)continue;
                    if(!timber){
                        if(!b.TryGetComponent<ValleySurface>(out var s))continue;
                        bool tread=s.stair||b.TryGetComponent<ValleyBay>(out var fitting)&&fitting.kind=="treads";
                        if(!tread&&(b.size.y>.37f||Mathf.Min(b.size.x,b.size.z)<.49f))continue;
                    }
                    protectedFloors.Add(new Support{
                        local=Matrix4x4.Translate(-b.center)*b.transform.worldToLocalMatrix*toWorld,
                        half=b.size*.5f+new Vector3(.04f,.047f,.04f)
                    });
                }
            }
            static bool Within(Vector3 p,Vector3 half)=>Mathf.Abs(p.x)<=half.x&&Mathf.Abs(p.y)<=half.y&&Mathf.Abs(p.z)<=half.z;
            bool WalkSurface(Vector3 a,Vector3 b,Vector3 c){
                if(protectedFloors.Count==0)return false;
                var cross=Vector3.Cross(b-a,c-a);
                bool level=cross.y*cross.y>=.985f*cross.sqrMagnitude;
                // A tile can cross several slabs. Sample inside the hole
                // rather than requiring all its corners on one support.
                var sample=protectedHole.ClosestPoint((a+b+c)*(1f/3f));
                foreach(var plate in protectedFloors){
                    if(level&&Within(plate.local.MultiplyPoint3x4(sample),plate.half))return true;
                    if(Within(plate.local.MultiplyPoint3x4(a),plate.half)&&
                       Within(plate.local.MultiplyPoint3x4(b),plate.half)&&
                       Within(plate.local.MultiplyPoint3x4(c),plate.half))return true;
                }
                return false;
            }
            internal IEnumerator Run(Mesh source,Transform node,Bounds hole,bool visual,bool sliced=false,Quaternion? turn=null,bool wholeParts=false){
                sliced|=visual;
                output=null;
                if(!source||!source.isReadable||source.subMeshCount!=1)yield break;
                var positions=cutPositions;var normals=cutNormals;var colors=cutColors;var uv=cutUV;
                var indices=cutTriangles;
                source.GetVertices(positions);
                if(sliced&&Time.realtimeSinceStartupAsDouble>=until)yield return null;
                source.GetTriangles(indices,0);
                var points=outPositions;points.Clear();
                if(cutMasks.Length<positions.Count){
                    cutMasks=new byte[positions.Count];
                    cutReuse=new int[positions.Count];
                }else Array.Clear(cutReuse,0,positions.Count);
                // Classify each vertex once. A shared separating plane means the
                // complete face survives unchanged, including its local normals.
                var masks=cutMasks;
                var min=hole.min;var max=hole.max;
                var toWorld=turn.HasValue?Matrix4x4.TRS(hole.center,turn.Value,Vector3.one)*
                    Matrix4x4.Translate(-hole.center):Matrix4x4.identity;
                var matrix=turn.HasValue?toWorld.inverse*node.localToWorldMatrix:node.localToWorldMatrix;
                for(int j=0;j<positions.Count;j++){
                    if(sliced&&(j&511)==0&&Time.realtimeSinceStartupAsDouble>=until)yield return null;
                    var w=matrix.MultiplyPoint3x4(positions[j]);
                    masks[j]=(byte)((w.x<min.x?1:w.x>max.x?2:0)|
                        (w.y<min.y?4:w.y>max.y?8:0)|(w.z<min.z?16:w.z>max.z?32:0));
                }
                // Many batched tiles have a large bounding box with no triangles
                // near this opening. Reject them before copying colour/UV streams.
                int candidate=0;
                for(;candidate<indices.Count;candidate+=3){
                    if(sliced&&(candidate&1023)==0&&Time.realtimeSinceStartupAsDouble>=until)yield return null;
                    if((masks[indices[candidate]]&masks[indices[candidate+1]]&masks[indices[candidate+2]])==0)break;
                }
                if(candidate==indices.Count||!source)yield break;
                source.GetNormals(normals);source.GetColors(colors);
                if(sliced&&Time.realtimeSinceStartupAsDouble>=until)yield return null;
                if(!source||!node)yield break;
                source.GetUVs(0,uv);
                var ns=outNormals;var cs=outColors;var tex=outUV;var faces=outTriangles;
                ns.Clear();cs.Clear();tex.Clear();faces.Clear();
                CutVertex Read(int i)=>new(){p=matrix.MultiplyPoint3x4(positions[i]),n=i<normals.Count?normals[i]:Vector3.up,
                    color=i<colors.Count?colors[i]:Color.white,uv=i<uv.Count?uv[i]:default};
                var inverse=turn.HasValue?node.worldToLocalMatrix*toWorld:node.worldToLocalMatrix;
                bool protect=visual&&(turn.HasValue||hole.size.y>1);
                if(protect)FindFloors(hole,turn??Quaternion.identity,toWorld);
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
                var part=polyA;var inside=polyB;var outside=polyC;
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
                    if(sliced&&(i&127)==0&&Time.realtimeSinceStartupAsDouble>=until)yield return null;
                    if((masks[indices[i]]&masks[indices[i+1]]&masks[indices[i+2]])!=0){
                        Keep(i);continue;
                    }
                    int first=points.Count,face=faces.Count;
                    part.Clear();part.Add(Read(indices[i]));part.Add(Read(indices[i+1]));part.Add(Read(indices[i+2]));
                    if(protect&&WalkSurface(part[0].p,part[1].p,part[2].p)){Keep(i);continue;}
                    // A face entirely inside the hit vanishes even when smaller
                    // than the tolerance for new fragments. Reapplying that
                    // tolerance to tiny rivets used to put them back in midair.
                    if((masks[indices[i]]|masks[indices[i+1]]|masks[indices[i+2]])==0){
                        changed=true;continue;
                    }
                    // A broken window bar leaves the long upper and lower
                    // runners intact. Only remove faces on the broken part.
                    if(wholeParts){Keep(i);continue;}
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
                if(!changed)yield break;
                if(sliced&&Time.realtimeSinceStartupAsDouble>=until)yield return null;
                var result=new Mesh{name="Breached tile",indexFormat=IndexFormat.UInt32};
                result.SetVertices(points);result.SetNormals(ns);result.SetColors(cs);result.SetUVs(0,tex);result.SetTriangles(faces,0);
                output=result;
            }
        }
        static bool SceneryContact(Collider c){
            if(!c||!c.TryGetComponent<ValleySurface>(out var surface)||surface.stair||c.GetComponentInParent<ValleyFixture>())return false;
            // Quarter uses separate authored meshes for structural floors
            // and collision volumes. Never cut only their invisible boxes.
            if(c is CapsuleCollider&&c.TryGetComponent<ValleyEstateTree>(out var plant))return !plant.tipped;
            if(surface.architecture)return false;
            if(c is MeshCollider)return surface.bank=="outdoorStone";
            if(c is BoxCollider&&c.TryGetComponent<ValleyBay>(out var bay))return !bay.Free;
            return c is BoxCollider box&&box.size.y>.36f&&surface.bank is ("indoorStone" or "indoorWood" or "outdoorStone" or "outdoorWood");
        }
        void OpenScenery(Collider c,Vector3 at,Vector3 dir,bool windowPost=false){
            bool stone=c is MeshCollider;
            var hole=new Bounds(at+Vector3.up*.23f,stone?new Vector3(1.68f,1.91f,1.68f):new Vector3(2.6f,2.67f,2.6f));
            var direct=c.GetComponent<MeshFilter>();
            if(c is MeshCollider solid){
                var old=solid.sharedMesh;
                if(!syncRocks&&old&&old.isReadable&&!solid.convex&&!solid.attachedRigidbody&&
                    old.subMeshCount==1&&(old.vertexCount>=4096||old.GetIndexCount(0)>=12000)){
                    EnqueueStone(solid,hole,at,dir);
                    return;
                }
                var start=Time.realtimeSinceStartupAsDouble;
                var cut=CutMesh(old,c.transform,hole);
                if(!cut)return;
                CommitStone(solid,direct,old,cut);
                if(FieldTrace.Timing&&old)FieldTrace.Record($"ROCK-SYNC frame={Time.frameCount} tile={solid.name} triangles={old.GetIndexCount(0)/3} totalMs={1000*(Time.realtimeSinceStartupAsDouble-start):F2}");
            }else if(c is BoxCollider box){
                int axis=windowPost||box.size.x>box.size.z?0:2;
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
                // Use the collision slab's tangent axes. A world-aligned
                // square removes too much skin near diagonal walls and
                // leaves pieces of the opposite face in deeper fittings.
                var scale=box.transform.lossyScale;
                scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
                float bottomHit=Mathf.Clamp(local.y-1.105f,-top,top);
                float topHit=Mathf.Clamp(local.y+1.565f,-top,top);
                var openingPivot=center;var span=size;
                openingPivot[axis]+=(hi+lo)*.5f;span[axis]=hi-lo;
                openingPivot.y+=(bottomHit+topHit)*.5f;span.y=topHit-bottomHit;
                span=Vector3.Scale(span,scale)+Vector3.one*.054f;
                span[2-axis]+=.21f;
                var opening=new Bounds(box.transform.TransformPoint(openingPivot),span);
                box.enabled=false;
                OpenFinish(c,direct,hole,at,dir,opening,box.transform.rotation,windowPost);
                return;
            }
            OpenFinish(c,direct,hole,at,dir);
        }
        void OpenFinish(Collider c,MeshFilter direct,Bounds hole,Vector3 at,Vector3 dir,
            Bounds? aligned=null,Quaternion? turn=null,bool windowPost=false){
            OpenRoom(c,direct,aligned??hole,at,turn,windowPost);
            if(windowPost)CutGuestBacking(direct,aligned??hole,turn,true);
            if(!windowPost&&c is BoxCollider wall&&wall.size.y>.48f)LostSetting(at,dir,true);
            if(direct&&c is BoxCollider){
                pendingFinishes.Enqueue(new FinishCut(direct,aligned??hole,turn,windowPost));
            }else if(!direct){
                var broad=hole;
                if(aligned.HasValue&&turn.HasValue){
                    var area=aligned.Value;
                    var axes=Matrix4x4.Rotate(turn.Value);
                    var extent=area.extents;
                    var envelope=Vector3.zero;
                    for(int row=0;row<3;row++)for(int column=0;column<3;column++)
                        envelope[row]+=Mathf.Abs(axes[row,column])*extent[column];
                    broad=new Bounds(area.center,envelope*2);
                }
                foreach(var f in scenery){
                    if(!f||!f.TryGetComponent<Renderer>(out var renderer)||!renderer.bounds.Intersects(broad))continue;
                    pendingFinishes.Enqueue(new FinishCut(f,aligned??hole,turn,windowPost));
                }
            }
            // The finish queue is time sliced. Clear the inner wall
            // before the exterior veneer, or a blank rectangle shows
            // behind the broken facing until its backing is cut.
            if(!windowPost)CutGuestBacking(direct,aligned??hole,turn);
            if(windowPost){
                // A light alloy sash sheds the keeper and short strips.
                // The adjacent sofa and wall do not hang from that frame.
                if(NearbyDebris(at)){
                    Eject("bolt",at,dir,.15f,.075f,4,Vector3.up);
                    Eject("plaque",at,dir,.19f,.12f,2,Vector3.up);
                }
                return;
            }
            bool cladding=c is BoxCollider surface&&FacadeChips(surface,at,dir);
            var dust=AtmosphereParticles(at,"Impact debris",ParticleLook.Mist,false,cladding?.32f:.58f,cladding?.74f:1.2f,
                cladding?.058f:.12f,cladding?.32f:.58f,.7f,cladding?1.68f:3,.28f,new Color(.62f,.54f,.43f,cladding?.33f:.47f));
            dust.Emit(cladding?11:18);
            if(!cladding)Chips(at,dir,false);
            if(c is BoxCollider support&&support.size.y>1.45f)SupportLost(at,dir);
        }
        readonly List<Vector3> lostSupports=new();
        void SupportLost(Vector3 at,Vector3 dir){
            int count=1;
            foreach(var other in lostSupports){
                if((at-other).sqrMagnitude<1.44f)return;
                if((at-other).sqrMagnitude<64)count++;
            }
            lostSupports.Add(at);
            if(count>=2)StartCoroutine(FieldTrace.Sample("MapInteractions.CaveIn",CaveIn(at,dir,Mathf.Min(8,2.8f+count*1.2f))));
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
            c is MeshCollider&&c.TryGetComponent<ValleyCitadelWood>(out _)||
            c is CapsuleCollider&&c.TryGetComponent<ValleyEstateTree>(out var trunk)&&!trunk.tipped||
            ValleyQuarter.Live&&c is BoxCollider&&(c.TryGetComponent<ValleyLotPiece>(out _)||c.TryGetComponent<ValleyYardContact>(out _))||
            c.TryGetComponent<ValleyRoadPole>(out var pole)&&!pole.Down||world.GroveTree(c,out _)||SceneryContact(c)||c is MeshCollider tile&&world.timberTiles.ContainsKey(tile)||Structural(c.GetComponentInParent<ValleyFixture>());

        internal void BreachImpact(Collider c,Vector3 at,Vector3 dir,float energy,float splash=0,bool ram=false)
        {
            if(!c||!c.enabled||!c.gameObject.activeInHierarchy||energy<=0)return;
            if(c is MeshCollider&&c.TryGetComponent<ValleyCitadelWood>(out var beam)){
                if(ram||Fracture(beam,energy,1f,at,dir,"wood"))beam.Tip(dir);
                return;
            }
            if(ValleyQuarter.Live&&c is BoxCollider&&c.TryGetComponent<ValleyLotPiece>(out var carPart)){
                carPart.parent.Crumple(this,carPart.slot,energy,at,dir,splash>.01f&&!ram,ram);
                return;
            }
            if(ValleyQuarter.Live&&c is BoxCollider&&c.TryGetComponent<ValleyYardContact>(out var yard)){
                yard.item.Strike(this,at,dir,energy,splash>.01f&&!ram,ram);
                return;
            }
            if(c is MeshCollider&&StrikeGiwa(c,at,dir,energy,ram))return;
            if(c is CapsuleCollider&&c.TryGetComponent<ValleyEstateTree>(out var plant)){
                if(!plant.tipped&&(ram||Fracture(plant,energy,1.1f,at,dir,"wood")))plant.Fall(dir,audio,ram);
                return;
            }
            if(c.TryGetComponent<ValleyBay>(out var bay)){DamageBay(bay,at,dir,energy,ram);return;}
            if(c.TryGetComponent<ValleyRoadPole>(out var pole)){pole.Strike(dir,energy,ram);return;}
            if(player.world.GroveTree(c,out var added)){
                if(!forest)forest=FindAnyObjectByType<ValleyForest>();
                if(forest&&Fracture(added,energy,1.15f,at,dir,"wood"))forest.Fell(added,dir,audio,ram);
                return;
            }
            if(SceneryContact(c)){
                bool post=c is BoxCollider bar&&SuiteWindowPost(bar);
                if(Fracture(c,energy,c is MeshCollider?3.4f:1.9f,at,dir,post?"metal":"rock"))OpenScenery(c,at,dir,post);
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
                    if(Fracture(tree,force,strength,point,push,"wood"))forest.Fell(tree,push,audio,ram);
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
            if(item.kind=="glass"){
                if(Fracture(item,energy,resistance,at,dir,"glass")){
                    bool emitted=buildingPanes.Contains(item)&&ScatterPane(at,dir);
                    item.Break(at,false,!emitted);
                }
                return;
            }
            if(!Fracture(item,energy,resistance,at,dir,panel?"rock":"wood"))return;
            Collapse(item,at-dir,6,impact:at);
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
            using var dentCost=new FieldTrace.Measurement("Map.dents");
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
                    if(SceneryContact(c)||c.TryGetComponent<ValleyBay>(out _))
                        BreachImpact(c,hit.point,hit.direction,hit.damage*hit.falloff/13f);
                    else BreachImpact(c,hit.origin,hit.direction,hit.damage/17f,hit.radius);
                    continue;
                }
                if(f.Broken||f.IsCarried)continue;
                if(ApplyFixturePressure(f,c,hit.point,hit.direction,hit.damage*hit.falloff/17f,hit.fragments))continue;
                BreachImpact(c,hit.point,hit.direction,hit.damage*hit.falloff/17f);
                if(f.Broken)continue;
                if(f.kind is "glass" or "ceramic")f.Break(hit.point,true,hit.fragments);
                else if(f.portable&&!f.IsCarried)f.Nudge(hit.direction*(hit.knockback*hit.falloff),hit.point,1.5f);
                else if(hit.falloff>.54f&&f.kind is ("wallPanel" or "detail" or "serviceFittings"))SootAt(f.gameObject,hit.origin,hit.radius);
            }while(blastDebris.Count>0&&Time.realtimeSinceStartupAsDouble<until);
        }

        // The same car or table can present dozens of colliders. Reuse the
        // query buffer and deduplication sets, but never reuse the outer
        // explosion's scratch space during a chain reaction.
        sealed class BlastQuery : IDisposable
        {
            public bool live;
            public Collider[] contacts=new Collider[256];
            public int count;
            public readonly HashSet<Rigidbody> moved=new();
            public readonly HashSet<ValleyFixture> broken=new();
            public readonly HashSet<ValleyBicyclePart> damaged=new();
            public readonly HashSet<ValleyVehicleDamage> vehicles=new();
            public readonly HashSet<ValleyFabric> fabrics=new();
            public readonly PressureField pressure=new();
            public readonly HashSet<ValleyFixture> checkedPanes=new();
            // Contacts include floors, stair treads and doors that never
            // emit chips. Count visual jobs separately, and leave room for
            // the architectural glazing evaluated after loose props.
            int fragmentJobs;
            public bool ReserveChips(bool glazingPending=false){
                if(fragmentJobs>=EffectBudget-(glazingPending?4:0))return false;
                fragmentJobs++;
                return true;
            }
            public BlastQuery Start(Vector3 at,float radius,int mask)
            {
                if(live)return new BlastQuery().Start(at,radius,mask);
                live=true;
                while(true)
                {
                    count=Physics.OverlapSphereNonAlloc(at,radius,contacts,mask,QueryTriggerInteraction.Ignore);
                    if(count<contacts.Length)return this;
                    // NonAlloc reports its capacity on truncation. Never drop
                    // a target or rely on a density limit in crowded houses.
                    contacts=new Collider[contacts.Length*2];
                }
            }
            public void Dispose()
            {
                Array.Clear(contacts,0,count);
                moved.Clear();broken.Clear();damaged.Clear();vehicles.Clear();fabrics.Clear();
                pressure.Clear();checkedPanes.Clear();fragmentJobs=0;
                live=false;
            }
        }
        readonly BlastQuery nearbyBlast=new();
        internal void FlagCaseBlast(Vector3 at,float radius,float damage,float knockback,bool playerRound=false,ValleyCharacterDemo shooter=null,bool antiPersonnel=false,bool wreck=false,float armorPower=0,bool airCrash=false)
        {
            double impactStart=Time.realtimeSinceStartupAsDouble;
            ValleyThrown.BlastWave(at,radius,player.interactionMask);
            bool submerged=player.world.Map.RiverAbove(at);
            audio.Pressure(at,radius,submerged);
            if(!submerged)ValleyForest.BlastWind(at,radius);
            if(!submerged)audio.Escaped(player,at,radius);
            using(new FieldTrace.Measurement("Blast.cue"))
                if(!submerged)audio.SurfaceReport(at,radius,wreck);
            using(new FieldTrace.Measurement("Blast.actors"))
            foreach(var actor in ValleyCharacterDemo.BlastActors())
                if(actor&&actor.gameObject.activeInHierarchy)
            {
                if(player.Teams&&(playerRound||shooter)&&actor!=shooter&&!player.CanHit(shooter,actor))continue;
                int before=actor.Health;
                float cover=airCrash?AirCover(at,actor.AirTorso,actor.transform):1;
                actor.BlastHit(at,radius* (airCrash?Mathf.Sqrt(cover):1),cover*(antiPersonnel?145:Mathf.Max(115,damage)),cover*Mathf.Max(10,knockback));
                if(playerRound)player.RecordHit(actor,before);else player.NpcKill(shooter,actor,before);
            }
            using(new FieldTrace.Measurement("Blast.vehicles"))
                ValleyHouseArmor.Blast(at,radius,damage,playerRound,shooter,antiPersonnel,armorPower);
            if(player.StrategicView)player.StrategicView.PressureAir(at,radius,armorPower>0?armorPower:damage,shooter?shooter.MatchSlot+1:playerRound?0:-1);
            using(new FieldTrace.Measurement("Blast.effects")){
                if(submerged)WaterColumn(at,radius);
                else {BlastAtmosphere(at,radius);player.Water.BlastSplash(at);}
            }
            using(new FieldTrace.Measurement("Blast.poles"))BlastPoles(at,radius);
            float Falloff(Vector3 point)=>1-Mathf.SmoothStep(0,1,Vector3.Distance(point,at)/radius);
            double impactBodies=Time.realtimeSinceStartupAsDouble;
            using var blastCost=new FieldTrace.Measurement("Blast.nearby");
            float glassReach=GlazingRadius(radius,damage);
            using var query=nearbyBlast.Start(at,glassReach,player.interactionMask);
            var moved=query.moved;
            var broken=query.broken;
            var damaged=query.damaged;
            var vehicles=query.vehicles;
            var fabrics=query.fabrics;
            using var cycleAudit=ValleyBicyclePart.BlastProfile.Open();
            double queryEnd=Time.realtimeSinceStartupAsDouble,cycleCost=0,propCost=0;
            double longest=0,geometry=0,skinTime=0,clothTime=0;
            Collider slowest=null,prior=null;
            double last=queryEnd;
            void SampleContact(Collider current){
                double now=Time.realtimeSinceStartupAsDouble;
                if(now-last>longest){slowest=prior;longest=now-last;}
                last=now;prior=current;
            }
            for(int i=0;i<query.count;i++)
            {
                var contact=query.contacts[i];
                SampleContact(contact);
                if(!contact||!contact.enabled)continue;
                var point=contact is MeshCollider mesh&&!mesh.convex
                    ?contact.bounds.ClosestPoint(at):contact.ClosestPoint(at);
                geometry+=Time.realtimeSinceStartupAsDouble-last;
                var falloff=Falloff(point);
                var direction=(point-at+Vector3.up*.30f).normalized;
                var fixture=contact.GetComponentInParent<ValleyFixture>();
                if(FieldContact(query.pressure,contact,fixture,at,point,falloff,glassReach,damage))continue;
                if(falloff<=0)continue;
                if(!contact.attachedRigidbody){
                    if(ValleyQuarter.Live&&contact is BoxCollider&&contact.TryGetComponent<ValleyLotPiece>(out var item)){
                        item.parent.Crumple(this,item.slot,damage*falloff/17f,point,direction,true);
                        continue;
                    }
                    if(fixture&&!fixture.IsCarried&&(fixture.portable||fixture.kind is ("wallPanel" or "detail" or "glass" or "ceramic"))
                        &&!contact.GetComponentInParent<ValleyVehicleDamage>()&&!contact.GetComponentInParent<ValleyBicyclePart>()
                        &&!contact.GetComponent<ValleyFabric>()){
                        if(!fixture.Broken&&broken.Add(fixture))
                            blastDebris.Enqueue((contact,fixture,point,direction,at,radius,damage,falloff,knockback,fixture.kind is ("glass" or "ceramic")&&query.ReserveChips(true)));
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
                    if(fixture.kind is "glass" or "ceramic")fixture.Break(point,true,query.ReserveChips(true));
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
                    if(playerRound||shooter)player.StrategicView?.BikeContact(bikePart.Bicycle,shooter);
                    double hitStart=cycleAudit!=null?Time.realtimeSinceStartupAsDouble:0;
                    bikePart.Hit(damage*falloff,point,direction*(knockback*falloff));
                    double hitEnd=Time.realtimeSinceStartupAsDouble;
                    cycleCost+=hitEnd-startCycle;
                    cycleAudit?.Contact(bikePart.key,startCycle,hitStart,hitEnd);
                }
                var body=contact.attachedRigidbody;
                if(body&&!body.isKinematic&&moved.Add(body))
                    body.AddForce(direction*(knockback*falloff),ForceMode.VelocityChange);
            }
            SampleContact(null);
            using(new FieldTrace.Measurement("Blast.structures"))
                DeliverPressure(query,at,radius,damage,knockback);
            double impactEnd=Time.realtimeSinceStartupAsDouble;
            if(impactEnd-impactStart>.03)
                Debug.LogWarning($"BLAST HITCH targets={(impactBodies-impactStart)*1000:F1} scenery={(impactEnd-impactBodies)*1000:F1} fixtures={broken.Count} query={(queryEnd-impactBodies)*1000:F1} props={propCost*1000:F1} cycle={cycleCost*1000:F1} contacts={query.count} geometry={geometry*1000:F1} metal={skinTime*1000:F1} cloth={clothTime*1000:F1} max={longest*1000:F1} object={slowest}");
            cycleAudit?.Report(query.count,damaged.Count,cycleCost);
            float exposure=Falloff(player.transform.position)*Mathf.Clamp01(knockback/11);
            int priorHealth=player.Health;
            bool wasAlive=player.Health>0;
            float coverLocal=airCrash?AirCover(at,player.GameCentre,player.transform):1;
            if((!player.Allied(shooter)||player.StrategicView.RulesFriendly)&&exposure>.034f)player.HitByBlast(at,exposure*coverLocal,coverLocal*Falloff(player.transform.position)>.89f,Mathf.RoundToInt(coverLocal*(antiPersonnel?145:damage)*Falloff(player.transform.position)));
            if(shooter&&priorHealth>player.Health)player.StrategicView?.Contact(shooter,null,priorHealth-player.Health);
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
        ValleyFixture[] burstTargets=Array.Empty<ValleyFixture>();
        internal void Burst(ValleyFixture tank)
        {
            if(!tanks.Remove(tank,out var site)) return;
            StopVent(tank);
            using var burstTime=new FieldTrace.Measurement("Map.tank");
            var at=ValleyManifest.Point(site.at);
            var radius=site.radius;
            ValleyThrown.BlastWave(at,radius,player.interactionMask);
            bool under=player.world.Map.RiverAbove(at);
            audio.Pressure(at,radius,under);
            if(!under){
                audio.Escaped(player,at,radius);
                ValleyForest.BlastWind(at,radius);
                audio.SurfaceReport(at,radius,false);
            }
            foreach(var actor in ValleyCharacterDemo.BlastActors())
                if(actor&&actor.gameObject.activeInHierarchy)
            {
                int before=actor.Health;
                actor.BlastHit(at,radius,135,14);
                if(tank.playerImpact)player.RecordHit(actor,before);
                else if(tank.lastShooter&&tank.lastShooter!=actor)player.NpcKill(tank.lastShooter,actor,before);
            }
            StartFireResponse(site);
            ValleyHouseArmor.Blast(at,radius,52,tank.playerImpact,tank.lastShooter);
            if(player.StrategicView)player.StrategicView.PressureAir(at,radius,52,tank.lastShooter?tank.lastShooter.MatchSlot+1:tank.playerImpact?0:-1);
            BlastAtmosphere(at,radius);
            BlastPoles(at,radius);
            player.Water.BlastSplash(at);
            float reach=GlazingRadius(radius,69);
            using var panes=nearbyBlast.Start(at,reach,player.interactionMask);
            TankPanes(panes,tank,at,radius,reach);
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
            // Site-specific ceramics draw on the same budget as its windows.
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
            // Only order reachable fixtures. Preserve the original enumeration
            // order for equal distances so the near-field shard budget is stable.
            using var lease=UnityEngine.Pool.ListPool<(float distance,int index)>.Get(out var hits);
            float extent=radius*.76f;
            for(int i=0;i<burstTargets.Length;i++){
                var f=burstTargets[i];
                if(!f||f.Broken)continue;
                float range=(f.transform.position-at).sqrMagnitude;
                if(range<extent*extent)hits.Add((range,i));
            }
            hits.Sort();
            foreach(var hit in hits)
            {
                var item=burstTargets[hit.index];
                if(panes.checkedPanes.Contains(item))continue;
                if(!item || !item.gameObject.activeInHierarchy || item.Broken) continue;
                var p=item.transform.position;
                var distance=Vector3.Distance(at,p);
                if(distance>radius) break;
                if((item.kind is "glass" or "ceramic") && distance<radius*(item.kind=="glass" ? .76f : .44f))
                    item.Break(p,fragSounds.Add(item.kind),panes.ReserveChips());
                else if(item.portable && !item.IsCarried && distance<radius*.72f)
                    item.Nudge((p-at).normalized*8, p+Vector3.up*.54f,1.8f);
                else if(distance<radius*.43f && (item.kind is "wallPanel" or "detail" or "serviceFittings"))
                    SootAt(item.gameObject,at,radius);
            }
            SpreadFromBlast(site,at);
            var rangeToPlayer=Vector3.Distance(player.transform.position,at);
            var exposure=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.35f,radius,rangeToPlayer));
            if(exposure>.034f){
                int prior=player.Health;
                player.HitByBlast(at,exposure,rangeToPlayer<2.33f);
                if(tank.lastShooter&&player.Health<prior)player.StrategicView?.Contact(tank.lastShooter,null,prior-player.Health);
                if(prior>0&&player.Health<=0)player.killer=tank.lastShooter;
            }
        }

        internal void Ignite(ValleyFixture item,bool visible=true)
        {
            if(item.Burning || item.Broken) return;
            item.Burning=true;
            StartCoroutine(FieldTrace.Sample("MapInteractions.Burn",Burn(item,visible)));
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

        void Collapse(ValleyFixture item,Vector3 from,float force,bool visible=true,Vector3? impact=null)
        {
            if(!item || IsTimber(item) || item.Broken || !item.gameObject.activeSelf) return;
            var p=impact??item.transform.position;
            using var collapseCost=new FieldTrace.Measurement("Map.collapse");
            var torn=LeaveRim(item,p);
            if(item.kind=="wallPanel")CutGuestWall(item);
            if(visible&&(item.Burning||NearbyDebris(p)))
            {
                var dust=AtmosphereParticles(p,"Collapsing structure",ParticleLook.Mist,false,.55f,1.7f,.18f,.74f,
                    force*.18f,force*.64f,.31f,new Color(.59f,.47f,.37f,.53f));
                var push=(p-from).normalized+Vector3.up*.23f;
                dust.transform.rotation=Quaternion.LookRotation(push);
                dust.Emit(19);
                if(torn){
                    for(int i=0;i<14;i++){
                        var start=torn.TransformPoint((i%7-3)*.148f,i<7?.34f:-.43f,0);
                        dust.Emit(new ParticleSystem.EmitParams{position=start,velocity=push*(i<7?.42f:.82f)
                            +Vector3.up*(i<7?-.22f:.16f)},1);
                    }
                }
                if(item.kind is "table" or "chair" or "desk" or "rack" or "fridge" or "door")
                    ThrowJoinery(item,p,push);
                else Chips(p,push,false,span:torn);
                if(item.Burning)
                {
                    // The local chip burst also schedules the collapse sound.
                    SpillFloorContents(item);
                    TossTimberFragments(item);
                }
            }
            DropRoomNumbers(item);
            item.Disable();
            if(item.kind=="wallPanel"){DropWallControls(item);LostSetting(p,p-from,false);}
        }

        void SpillFloorContents(ValleyFixture floor)
        {
            var shape=floor.GetComponentInChildren<Collider>();
            if(!shape) return;
            var bounds=shape.bounds;
            foreach(var item in loose)
            {
                if(!item || !item.portable || item.IsCarried || item.Support || item.Broken) continue;
                var p=item.transform.position;
                if(p.x>=bounds.min.x && p.x<=bounds.max.x && p.z>=bounds.min.z && p.z<=bounds.max.z &&
                    p.y>=bounds.max.y-.023f && p.y<=bounds.max.y+.36f) item.Toss(Vector3.down*.39f);
            }
        }

        void TossTimberFragments(ValleyFixture item)
        {
            if(shards==null||!NearbyDebris(item.transform.position))return;
            var collision=item.GetComponentInChildren<Collider>();
            var center=collision?collision.bounds.center:item.transform.position;
            var width=collision?Mathf.Clamp(collision.bounds.extents.magnitude*.35f,.19f,1.7f):.27f;
            Eject("splinter",center,Vector3.down,.93f,width,9,item.transform.right);
        }

        // Renderer.SetPropertyBlock copies the data on the main thread.
        // Reuse the scratch storage when many surfaces char on the same tick.
        static MaterialPropertyBlock sootProperties;
        static readonly List<MeshRenderer> sootSurfaces=new();
        static void SootAt(GameObject item,Vector3 origin,float radius)
        {
            var block=sootProperties??=new MaterialPropertyBlock();
            var sphere=new Vector4(origin.x,origin.y,origin.z,Mathf.Max(.5f,radius*.59f));
            item.GetComponentsInChildren(false,sootSurfaces);
            foreach(var renderer in sootSurfaces)
            {
                renderer.GetPropertyBlock(block);
                block.SetVector("_SootOrigin",sphere);
                renderer.SetPropertyBlock(block);
            }
            sootSurfaces.Clear();
        }

        internal static void Scorch(GameObject item,Color color)
        {
            var block=sootProperties??=new MaterialPropertyBlock();
            item.GetComponentsInChildren(false,sootSurfaces);
            foreach(var renderer in sootSurfaces)
            {
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor",color);
                renderer.SetPropertyBlock(block);
            }
            sootSurfaces.Clear();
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
            emission.rateOverTime=rate*FieldDisplay.Emission;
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

        // Shared by both sides and mounted fire. Never apply the generic
        // terrain cutter to every impact, or a ricochet can remove the floor.
        internal bool ChipFitting(RaycastHit hit,Vector3 direction,float load)
        {
            if(load<=0||!hit.collider)return false;
            if(hit.collider is MeshCollider&&hit.collider.TryGetComponent<ValleyCitadelWood>(out _)){
                BreachImpact(hit.collider,hit.point,direction,load);
                return true;
            }
            if(ValleyQuarter.Live&&hit.collider is BoxCollider&&hit.collider.TryGetComponent<ValleyYardContact>(out var yard)){
                yard.item.Strike(this,hit.point,direction,load);
                return true;
            }
            if(ValleyQuarter.Live&&hit.collider is BoxCollider&&hit.collider.TryGetComponent<ValleyLotPiece>(out var part)){
                part.parent.Crumple(this,part.slot,load,hit.point,direction);
                return true;
            }
            if(hit.collider is CapsuleCollider&&hit.collider.TryGetComponent<ValleyEstateTree>(out var plant)){
                if(!plant.tipped)BreachImpact(hit.collider,hit.point,direction,load);
                return true;
            }
            if(hit.collider.TryGetComponent<ValleyBay>(out var bay)){
                if(!bay.Free)DamageBay(bay,hit.point,direction,load,false);
                return true;
            }
            return hit.collider is MeshCollider&&StrikeGiwa(hit.collider,hit.point,direction,load,false);
        }

        internal string ShotSurface(RaycastHit hit,ValleyFixture fixture){
            if(fixture)return fixture.ImpactMaterial;
            if(ValleyQuarter.Live&&hit.collider is BoxCollider&&hit.collider.TryGetComponent<ValleyYardContact>(out var yard))
                return yard.item.bank;
            if(ValleyQuarter.Live&&hit.collider is BoxCollider&&hit.collider.TryGetComponent<ValleyLotPiece>(out var panel))
                return panel.Face;
            if(hit.collider.GetComponentInParent<ValleyVehicleDamage>())return "metal";
            var bank=hit.collider.GetComponent<ValleySurface>()?.bank;
            if(bank=="terrain")bank=GroundBank(hit.point);
            return bank switch{
                "outdoorWood" or "indoorWood"=>"wood",
                "sand" or "riverSand"=>"sand",
                "dirtLeaf" or "grass" or "dirt" or "mud"=>"soil",
                "metal" or "steel"=>"metal",
                "plastic"=>"plastic",
                _=>"rock"
            };
        }

        readonly Queue<GameObject> cuts=new();
        Material fibreCut;
        MaterialPropertyBlock chipTint;
        internal void MeleeImpact(RaycastHit hit,Vector3 swing,bool blade,ValleyCharacterDemo attacker){
            var fixture=hit.collider.GetComponentInParent<ValleyFixture>();
            string surface=ShotSurface(hit,fixture);
            var normal=hit.normal;var at=hit.point;
            var direction=(swing.normalized-normal).normalized;
            // A wooden club sounds the panel without throwing a bullet
            // ricochet. Keep the bright scrape for a sliding steel edge.
            if(surface=="metal"&&!blade){
                Cue("metal-land",at,.81f);
                Cue("wood-splinter",at,.24f);
            }else Contact(at,normal,direction,surface,blade?.82f:1);
            if(ValleyQuarter.Live&&hit.collider is BoxCollider&&hit.collider.TryGetComponent<ValleyLotPiece>(out var piece)){
                if(piece.slot<11||blade)piece.parent.Crumple(this,piece.slot,piece.slot>=11?.58f:blade?.27f:.34f,at,direction);
                return;
            }
            if(fixture&&fixture.kind=="carTire"){
                if(blade&&fixture.durability>0)fixture.ToyImpact(fixture.durability+.01f,at,direction);
                return;
            }
            var vehicle=hit.collider.GetComponentInParent<ValleyHouseArmor>();
            if(vehicle){vehicle.HullHit(1.2f,!attacker,attacker,false,at,normal,direction);return;}
            if(blade&&surface=="rock")Contact(at,normal,direction,"metal",.38f,true);
            if(fixture&&fixture.kind is "carDoor" or "carBody" or "carLid" or "glass" or "carLens")
                fixture.ToyImpact(blade?.41f:.65f,at,-normal);
            else if(fixture&&surface is "metal" or "plastic"){
                var damage=fixture.GetComponent<ValleyVehicleDamage>()??fixture.gameObject.AddComponent<ValleyVehicleDamage>();
                damage.Apply(at,-normal,surface=="plastic"?1.65f:.36f);
            }
            if(!fixture&&ChipFitting(hit,direction,blade?.27f:.34f)&&(!hit.collider.enabled||!hit.collider.gameObject.activeInHierarchy))return;
            if(!blade||surface is not ("wood" or "plastic"))return;
            // Retain a bounded number of tapered grooves in the struck object's frame.
            while(cuts.Count>=80)Destroy(cuts.Dequeue());
            var groove=new GameObject("Cut grain");
            var along=Vector3.ProjectOnPlane(swing,normal);
            if(along.sqrMagnitude<.00001f)along=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up);
            groove.transform.SetPositionAndRotation(at+normal*.0015f,Quaternion.LookRotation(along,normal)*Quaternion.Euler(0,90,0));
            groove.transform.localScale=new Vector3(.19f,.009f,.014f);
            groove.transform.SetParent(hit.collider.transform,true);
            groove.AddComponent<MeshFilter>().sharedMesh=Grit();
            groove.AddComponent<MeshRenderer>().sharedMaterial=fibreCut;cuts.Enqueue(groove);
        }

        Mesh Grit()=>rubble is {Length:>0}?rubble[Random.Range(0,rubble.Length)]:null;

        internal void Contact(Vector3 at,Vector3 normal,Vector3 direction,string surface,float energy,bool small=false)
        {
            if(energy<.10f || (audio.listener.position-at).sqrMagnitude>52*52) return;
            if(player.world.Map.RiverAbove(at))return;
            var bank=surface switch
            {
                "wood"=>"wood-splinter","metal"=>"metal-ricochet","sand" or "soil"=>"sand-contact",
                "paper"=>"paper-contact","cloth"=>"cloth-contact","vinyl"=>"vinyl-contact",
                "plastic"=>"plastic-contact","glass"=>"window",_=>"rock-contact"
            };
            Cue(bank,at,Mathf.Min(.98f,energy*(small ? .43f : .74f)));
            if(energy<.28f || surface is "paper" or "cloth" or "vinyl" or "glass") return;
            if(surface=="mortar"){Chips(at,normal,false,flake:true);return;}
            bool spark=surface=="metal",stone=surface=="rock",soft=surface is "sand" or "soil" or "wood" or "plastic";
            bool near=(player.transform.position-at).sqrMagnitude<144;
            var colour=surface switch {
                "metal"=>new Color(1,.74f,.36f),"rock"=>new Color(.48f,.46f,.45f),
                "wood"=>new Color(.66f,.39f,.18f),"plastic"=>new Color(.72f,.79f,.85f),
                "soil"=>new Color(.31f,.215f,.135f),
                _=>new Color(.78f,.65f,.43f)};
            var dust=spark
                ?AtmosphereParticles(at+normal*.023f,"Metal skips",ParticleLook.Ember,false,.10f,.29f,
                    .005f,.016f,0,0,.58f,colour)
                :Particles(at+normal*.023f,"Impact "+surface,stone||soft?fibreCut:particles,false,
                    .10f,.61f,.009f,stone?.059f:surface=="sand"?.032f:.052f,0,0,1,colour);
            if(soft||stone){
                var chip=dust.GetComponent<ParticleSystemRenderer>();
                chip.renderMode=ParticleSystemRenderMode.Mesh;chip.mesh=Grit();
                chipTint.SetColor("_BaseColor",colour);
                chip.SetPropertyBlock(chipTint);
                var main=dust.main;main.startRotation3D=true;
                main.startRotationX=main.startRotationY=main.startRotationZ=new ParticleSystem.MinMaxCurve(0,6.28f);
                var spin=dust.rotationOverLifetime;spin.enabled=true;spin.separateAxes=true;
                spin.x=new ParticleSystem.MinMaxCurve(-16,16);
                spin.y=new ParticleSystem.MinMaxCurve(-23,23);
                spin.z=new ParticleSystem.MinMaxCurve(-12,12);
            }
            if(spark){
                var streak=dust.GetComponent<ParticleSystemRenderer>();
                streak.velocityScale=.022f;streak.lengthScale=1.55f;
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
            if(!item||item.Broken)return;
            Cue(item.kind=="fridge"?"metal-land":"wood-splinter",point,.73f);
            // Never launch a second intact render mesh with a full-size
            // collider. Contents use the existing support release path.
            ThrowJoinery(item,point,direction);
            DropRoomNumbers(item);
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
