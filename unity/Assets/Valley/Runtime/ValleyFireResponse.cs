using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Random=UnityEngine.Random;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        [Serializable] sealed class Alarm { public float[] at;public int mesh; }
        [Serializable] sealed class Sprinkler { public float[] at;public float bottom,spread; }
        [Serializable] sealed class FireSurface {public float[] at,normal;public float size;public string kind;public bool priority;}
        [Serializable] sealed class Tree {public float[] at,root;public float height;public int mesh;}
        sealed class Response
        {
            public float started;
            public Site site;
            public readonly List<GameObject> lamps=new();
            public readonly List<(ParticleSystem stream,ParticleSystem mist)> jets=new();
        }

        readonly List<Response> responses=new();
        readonly HashSet<ValleyFixture> queuedFires=new();
        ValleyFixture[] timberPanels=Array.Empty<ValleyFixture>();
        readonly HashSet<int> burnedTrees=new();
        Tree[] nearbyTrees=Array.Empty<Tree>();
        AudioSource alarmSound,spraySound,fireSound;
        Material scorchDecal;
        internal int ActiveAlarms => responses.Sum(item=>item.lamps.Count);
        internal int ActiveSprinklers => responses.Sum(item=>item.jets.Count);
        internal int ScorchCount {get;private set;}

        void StartFireResponse(Site site)
        {
            var response=new Response {site=site,started=Time.time};
            responses.Add(response);
            StartCoroutine(FieldTrace.Sample("FireResponse.EnableSystems",EnableSystems(response)));
        }

        IEnumerator EnableSystems(Response response)
        {
            var site=response.site;
            yield return new WaitForSeconds(.56f);
            if(site.alarms!=null)
                foreach(var alarm in site.alarms)
                {
                    var lamp=Draw(new[] {alarm.mesh},ValleyManifest.Point(alarm.at),transform,"Flashing fire alarm");
                    if(lamp) response.lamps.Add(lamp);
                }
            yield return new WaitForSeconds(.56f);
            if(site.sprinklers==null) yield break;
            foreach(var sprinkler in site.sprinklers)
            {
                var at=ValleyManifest.Point(sprinkler.at);
                var height=Mathf.Max(.45f,at.y-sprinkler.bottom);
                var speed=Mathf.Clamp(height*1.87f,2.4f,7.5f);
                var stream=AtmosphereParticles(at,"Ceiling sprinkler",ParticleLook.Drop,true,.69f,.95f,.012f,.033f,
                    speed*.89f,speed*1.17f,.41f,new Color(.69f,.84f,.96f,.90f),123);
                stream.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
                var cone=stream.shape;
                cone.angle=Mathf.Clamp(Mathf.Atan2(sprinkler.spread,height*.89f)*Mathf.Rad2Deg,8,53);
                cone.radius=.034f;
                var floorAt=new Vector3(at.x,sprinkler.bottom+.020f,at.z);
                var plane=Create("Sprinkler spray floor",floorAt,stream.transform);
                plane.rotation=Quaternion.identity;
                var collision=stream.collision;
                collision.enabled=true;
                collision.type=ParticleSystemCollisionType.Planes;
                collision.SetPlane(0,plane);
                collision.bounce=.22f;
                collision.dampen=.49f;
                collision.lifetimeLoss=.47f;
                var mist=AtmosphereParticles(floorAt+Vector3.up*.045f,"Sprinkler floor mist",ParticleLook.Mist,true,
                    .24f,.56f,.12f,.31f,.23f,.69f,.03f,new Color(.72f,.82f,.89f,.24f),27);
                mist.transform.SetParent(stream.transform,true);
                mist.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
                var floorSpray=mist.shape;
                floorSpray.radius=Mathf.Max(.16f,sprinkler.spread*.73f);
                floorSpray.angle=45;
                response.jets.Add((stream,mist));
            }
        }

        void UpdateFireResponse(float now)
        {
            var listener=audio.Ear;
            var alarmAt=Vector3.zero;
            var sprayAt=Vector3.zero;
            var alarmGain=0f;
            var sprayGain=0f;
            foreach(var response in responses)
            {
                var elapsed=now-response.started;
                foreach(var lamp in response.lamps)
                {
                    var source=lamp.transform.position;
                    var distance=SoundDistance(listener,source);
                    var gain=.56f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,37,distance)));
                    if(gain>alarmGain) {alarmAt=source; alarmGain=gain;}
                    lamp.SetActive(distance<44 && (elapsed-.56f)%1.16f<.17f);
                }
                foreach(var (stream,mist) in response.jets)
                {
                    var source=stream.transform.position;
                    var distance=SoundDistance(listener,source);
                    var gain=.79f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.5f,15,distance)));
                    if(gain>sprayGain) {sprayAt=source;sprayGain=gain;}
                    var emission=stream.emission;
                    emission.enabled=distance<25 && Mathf.Abs(source.y-listener.y)<4.6f;
                    var mistEmission=mist.emission;
                    mistEmission.enabled=emission.enabled && distance<13;
                }
            }
            var fireAt=Vector3.zero;
            var fireGain=0f;
            burningEmitters.RemoveAll(entry=>!entry.flame);
            foreach(var (flame,scale) in burningEmitters)
            {
                var source=flame.transform.position;
                var distance=SoundDistance(listener,source);
                var gain=Mathf.Min(.77f,.38f+scale*.32f)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.4f,14,distance)));
                if(gain>fireGain) {fireAt=source;fireGain=gain;}
            }
            bool aerial=player.StrategicView&&player.StrategicView.Active;
            FireLoop(ref alarmSound,"venue-alarm",alarmAt,aerial?0:alarmGain);
            FireLoop(ref spraySound,"venue-spray",sprayAt,aerial?0:sprayGain);
            CheckVenueAudio();
            FireLoop(ref fireSound,"venue-fire",fireAt,fireGain);
        }

        internal bool AlarmAudible=>alarmSound&&!alarmSound.mute&&alarmSound.volume>.003f;
        internal bool SprayAudible=>spraySound&&!spraySound.mute&&spraySound.volume>.003f;
        void CheckVenueAudio()
        {
            bool aerial=player.StrategicView&&player.StrategicView.Active;
            var ear=audio.Ear;
            if(alarmSound)alarmSound.mute=aerial||SoundDistance(ear,alarmSound.transform.position)>=37;
            if(spraySound)spraySound.mute=aerial||SoundDistance(ear,spraySound.transform.position)>=15;
        }

        void FireLoop(ref AudioSource source,string bank,Vector3 at,float gain)
        {
            if(!source && gain>.003f)
            {
                source=audio.WorldLoop(bank,at,transform,gain);
                if(source)ValleyAudio.Space(source,bank=="venue-alarm"?37:bank=="venue-spray"?15:14);
            }
            if(!source) return;
            if(gain>.003f) source.transform.position=at;
            source.volume=gain>.003f?Mathf.Lerp(source.volume,gain,.61f):0;
        }

        static float SoundDistance(Vector3 a,Vector3 b)
        {
            var separation=a-b;
            separation.y*=1.65f;
            return separation.magnitude;
        }

        void SpreadFromBlast(Site site,Vector3 at)
        {
            StartWildfire(at);
            var surfaces=site.surfaces??Array.Empty<FireSurface>();
            foreach(var surface in surfaces.OrderByDescending(fire=>fire.priority).Take(ValleyWeather.Storm?3:15))
            {
                var center=ValleyManifest.Point(surface.at);
                var normal=ValleyManifest.Point(surface.normal);
                if(player.world.Map.RiverAbove(center-Vector3.up*.022f)) continue;
                StartCoroutine(FieldTrace.Sample("FireResponse.BurnSpot",BurnSpot(center,normal,surface.size, .30f+Vector3.Distance(at,center)*.14f,null)));
            }
            if(site.reception!=null)
                foreach(var id in site.reception.Take(ValleyWeather.Storm?1:5))
                {
                    var fixture=indexed[id];
                    if(!fixture || !fixture.gameObject.activeInHierarchy || fixture.IsCarried) continue;
                    StartCoroutine(FieldTrace.Sample("FireResponse.BurnSpot",BurnSpot(fixture.transform.position+Vector3.up*Mathf.Max(.13f,fixture.size.y*.80f),
                        Vector3.up,.52f,1+Vector3.Distance(at,fixture.transform.position)*.13f,fixture)));
                }
            var timbers=timberPanels.Where(item=>item && item.gameObject.activeInHierarchy &&
                (item.transform.position-at).sqrMagnitude<(site.radius*.64f)*(site.radius*.64f))
                .OrderBy(item=>(item.transform.position-at).sqrMagnitude).ToArray();
            // Each visible breach has an initial burning stair and floor where
            // present. Subsequent pieces catch from their burning neighbours.
            var stairs=timbers.FirstOrDefault(item=>item.kind=="woodStair");
            if(stairs) QueueFire(stairs,.08f,0);
            foreach(var part in timbers.Where(item=>item.kind=="woodFloor").Take(ValleyWeather.Storm?1:7))
                QueueFire(part,.32f+Vector3.Distance(at,part.transform.position)*.14f,0);

            for(int i=0;i<nearbyTrees.Length;i++)
            {
                var tree=nearbyTrees[i];
                var p=ValleyManifest.Point(tree.at);
                var radius=Vector3.Distance(p,at);
                if(ValleyWeather.Storm||radius>=14.9f || !burnedTrees.Add(i)) continue;
                StartCoroutine(FieldTrace.Sample("FireResponse.BurnTree",BurnTree(tree,.75f+radius*.28f)));
                if(burnedTrees.Count>24) break;
            }
            if(site.fragments is {Length:>0})
                for(int i=0;i<Mathf.Min(22,site.fragments.Length*3);i++)
                {
                    var part=meshes[site.fragments[i%site.fragments.Length]];
                    var motion=Random.insideUnitSphere*site.radius*.22f+Vector3.up*Random.Range(1,3.9f);
                    Fragment(part.mesh,part.material,at+Random.insideUnitSphere*.42f,Random.rotation,
                        Vector3.one*Random.Range(.39f,1.08f),motion);
                }
        }

        static bool IsTimber(ValleyFixture part) => part.kind is "woodFloor" or "woodStair";

        void QueueFire(ValleyFixture item,float delay,int generation)
        {
            if(!queuedFires.Add(item)) return;
            StartCoroutine(FieldTrace.Sample("FireResponse.BurnTimber",BurnTimber(item,delay,generation)));
        }

        IEnumerator BurnTimber(ValleyFixture item,float delay,int generation)
        {
            yield return new WaitForSeconds(delay);
            if(!item || item.Broken || item.Burning) yield break;
            Ignite(item,true);
            if(generation>=2) yield break;
            yield return new WaitForSeconds(1.73f);
            if(item && !item.Broken) SpreadToNeighbour(item.transform.position, generation+1);
        }

        void SpreadToNeighbour(Vector3 origin,int generation)
        {
            using var timer=new FieldTrace.Measurement("BurnSpot.spread");
            if(ValleyWeather.Storm||generation>2 || queuedFires.Count>105) return;
            // Keep the closest two in the original fixture order. A single
            // blast can schedule many of these searches on adjacent frames.
            using var fireTimer=new FieldTrace.Measurement("Fire.neighbours");
            float first=2.5f*2.5f,second=first;
            ValleyFixture near=null,other=null;
            foreach(var candidate in timberPanels)
            {
                if(!candidate||candidate.Broken||queuedFires.Contains(candidate))continue;
                var delta=candidate.transform.position-origin;
                if(Mathf.Abs(delta.y)>=1.2f)continue;
                float d=delta.sqrMagnitude;
                if(d>=second)continue;
                if(d<first) { second=first;other=near;first=d;near=candidate; }
                else { second=d;other=candidate; }
            }
            for(int i=0;i<2;i++)
            {
                var item=i==0?near:other;
                if(!item)break;
                var at=item.transform.position;
                if(player.world.Map.RiverAbove(at-Vector3.up*.022f)) continue;
                var path=at-origin;
                if(Physics.Raycast(origin+Vector3.up*.11f,path,out var separation,path.magnitude*.95f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    separation.collider.GetComponentInParent<ValleyFixture>()!=item) continue;
                QueueFire(item,.23f,generation);
            }
        }

        IEnumerator BurnSpot(Vector3 at,Vector3 normal,float size,float delay,ValleyFixture target)
        {
            yield return new WaitForSeconds(delay);
            if(target && (target.Broken || target.IsCarried)) yield break;
            var flame=FireParticles(at,"Spreading fire",size,.74f);
            yield return new WaitForSeconds(.51f);
            if(target&&target.kind=="wallPanel") SootAt(target.gameObject,at,size*2);
            else if(target) Scorch(target.gameObject,new Color(.32f,.25f,.18f));
            else LeaveScorch(at,normal,size);
            if(target) SpreadToNeighbour(at,1);
            yield return new WaitForSeconds(ValleyWeather.Storm?1.1f:target ? 8.6f : 2.8f);
            StopFire(flame);
        }

        IEnumerator BurnTree(Tree tree,float delay)
        {
            yield return new WaitForSeconds(delay);
            var at=ValleyManifest.Point(tree.at)+Vector3.up*.21f;
            var flame=FireParticles(at,"Tree base fire",Mathf.Clamp(tree.height*.14f,.5f,1.2f),1.36f);
            yield return new WaitForSeconds(1.16f);
            // The former additive scorch proxy stayed upright even after the
            // instanced stem tipped. Char the existing instance in place.
            if(!forest)forest=FindAnyObjectByType<ValleyForest>();
            if(forest)forest.CharStanding(at);
            LeaveScorch(at-Vector3.up*.19f,Vector3.up,.81f);
            yield return new WaitForSeconds(9.2f);
            StopFire(flame);
        }

        // A decal only needs the built-in quad. Never create and then cook a
        // MeshCollider at each scorch mark while the simulation is stepping.
        Mesh scorchQuad;
        readonly Transform[] sootMarks=new Transform[384];
        void PrepareFireReserve()
        {
            var source=GameObject.CreatePrimitive(PrimitiveType.Quad);
            source.SetActive(false);
            scorchQuad=source.GetComponent<MeshFilter>().sharedMesh;
            Destroy(source);
            scorchDecal=new Material(particles){name="Persistent soot",renderQueue=(int)RenderQueue.Transparent-2};
            scorchDecal.SetShaderPassEnabled("DepthOnly",false);
            scorchDecal.SetFloat("_Kind",37);
            scorchDecal.SetFloat("_Opacity",.90f);
            for(int i=0;i<4;i++)ParkFire(CreateFire(Vector3.zero,"Fire reserve",1,1));
        }

        void LeaveScorch(Vector3 at,Vector3 normal,float size)
        {
            using var timer=new FieldTrace.Measurement("BurnSpot.decal");
            if(normal.sqrMagnitude<.5f)normal=Vector3.up;
            int i=ScorchCount++%sootMarks.Length;
            var mark=sootMarks[i];
            if(!mark){
                mark=sootMarks[i]=Create("Scorch on surface",at);
                mark.gameObject.AddComponent<MeshFilter>().sharedMesh=scorchQuad;
                var drawing=mark.gameObject.AddComponent<MeshRenderer>();
                drawing.sharedMaterial=scorchDecal;
                drawing.shadowCastingMode=ShadowCastingMode.Off;
                drawing.receiveShadows=false;
            }
            var up=Mathf.Abs(normal.y)>.95f?Vector3.forward:Vector3.up;
            mark.SetPositionAndRotation(at+normal*.012f,Quaternion.LookRotation(normal,up));
            mark.localScale=new Vector3(size*1.54f,size*2.1f,1);
        }
    }
}
