using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        internal enum ParticleLook { Fireball, Flame, Smoke, Drop, Mist, Ember }

        readonly Material[] atmosphere=new Material[6];
        readonly List<(ParticleSystem flame,float scale)> burningEmitters=new();
        static readonly AnimationCurve Billow=AnimationCurve.EaseInOut(0,.37f,1,1.86f);
        static readonly AnimationCurve Cooling=AnimationCurve.EaseInOut(0,1,1,.42f);
        static readonly Gradient FireballAge=Opacity(.78f,.065f,.34f);
        static readonly Gradient FlameAge=Opacity(.07f,.16f,.57f);
        static readonly Gradient SmokeAge=Opacity(.04f,.18f,.49f);
        static readonly Gradient DropAge=Opacity(.81f,.057f,.77f);
        static readonly Gradient MistAge=Opacity(.03f,.21f,.40f);
        static readonly Gradient EmberAge=Opacity(1,.05f,.48f);

        static Gradient Opacity(float start,float peakTime,float decayTime)
        {
            var gradient=new Gradient();
            gradient.SetKeys(
                new[] {new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[] {new GradientAlphaKey(start,0),new GradientAlphaKey(1,peakTime),
                    new GradientAlphaKey(.85f,decayTime),new GradientAlphaKey(0,1)});
            return gradient;
        }

        internal void PrepareAtmosphere(){
            foreach(ParticleLook look in System.Enum.GetValues(typeof(ParticleLook)))PrepareLook(look);
        }

        void PrepareLook(ParticleLook look){
            var index=(int)look;
            if(!atmosphere[index])
            {
                var shader=Resources.Load<Shader>("ValleyEffects/Atmosphere");
                if(shader)
                {
                    var material=new Material(shader) {name=look.ToString()};
                    material.SetFloat("_Mode",index);
                    material.SetFloat("_Softness",look switch
                    {
                        ParticleLook.Drop or ParticleLook.Ember=>.045f,ParticleLook.Flame=>.12f,
                        ParticleLook.Mist=>.26f,_=>.42f
                    });
                    atmosphere[index]=material;
                }
            }
        }

        internal ParticleSystem AtmosphereParticles(Vector3 at,string name,ParticleLook look,bool loop,
            float shortLife,float longLife,float small,float large,float slow,float fast,float gravity,Color color,int rate=0)
        {
            var index=(int)look;
            var ps=Particles(at,name,atmosphere[index] ? atmosphere[index] : particles,loop,
                shortLife,longLife,small,large,slow,fast,gravity,color,rate);
            var main=ps.main;
            main.cullingMode=loop ? ParticleSystemCullingMode.Pause : ParticleSystemCullingMode.AlwaysSimulate;
            var overLife=ps.colorOverLifetime;
            overLife.enabled=true;
            overLife.color=look switch
            {
                ParticleLook.Fireball=>FireballAge,ParticleLook.Flame=>FlameAge,ParticleLook.Smoke=>SmokeAge,
                ParticleLook.Drop=>DropAge,ParticleLook.Mist=>MistAge,_=>EmberAge
            };
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            if(look is ParticleLook.Drop or ParticleLook.Ember)
            {
                renderer.renderMode=ParticleSystemRenderMode.Stretch;
                renderer.velocityScale=look==ParticleLook.Drop ? .018f : .059f;
                if(look==ParticleLook.Drop)renderer.maxParticleSize=.035f;
                renderer.lengthScale=look==ParticleLook.Drop ? 1.30f : 1.78f;
                renderer.freeformStretching=true;
            }
            else
            {
                renderer.sortMode=ParticleSystemSortMode.Distance;
                if(look!=ParticleLook.Flame)
                    main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
            }
            if(look!=ParticleLook.Drop)
            {
                var size=ps.sizeOverLifetime;
                size.enabled=true;
                size.size=new ParticleSystem.MinMaxCurve(1,look==ParticleLook.Ember ? Cooling : Billow);
            }
            return ps;
        }

        Mesh coneMesh;
        Material jetWhite,streamSkin,rocketSkin;
        internal Transform StreamBody(bool rocket){
            if(!coneMesh){
                const int steps=56,sides=16;
                var v=new Vector3[(steps+1)*sides];var uv=new Vector2[v.Length];
                var indices=new int[steps*sides*6];
                for(int j=0;j<=steps;j++)for(int i=0;i<sides;i++){
                    int k=j*sides+i;
                    float t=(float)j/steps,a=i*Mathf.PI*2/sides;
                    v[k]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),t);
                    uv[k]=new Vector2((float)i/sides,t);
                    if(j==steps)continue;
                    int b=j*sides+(i+1)%sides;
                    indices[k*6]=k;indices[k*6+1]=b;indices[k*6+2]=k+sides;
                    indices[k*6+3]=k+sides;indices[k*6+4]=b;indices[k*6+5]=b+sides;
                }
                coneMesh=new Mesh{name="Turbulent flow",vertices=v,uv=uv,triangles=indices};
                coneMesh.bounds=new Bounds(Vector3.forward*.5f,new(4,4,1.2f));
                streamSkin=new Material(atmosphere[0]);streamSkin.SetFloat("_Mode",-2);
                rocketSkin=new Material(atmosphere[0]);rocketSkin.SetFloat("_Mode",-3);
            }
            var obj=new GameObject("Incandescent stream");
            obj.transform.SetParent(transform,true);
            obj.AddComponent<MeshFilter>().sharedMesh=coneMesh;
            var r=obj.AddComponent<MeshRenderer>();r.sharedMaterial=rocket?rocketSkin:streamSkin;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return obj.transform;
        }
        internal ParticleSystem JetLayer(Vector3 at,ParticleLook look,int rate,float minLife,float maxLife,float spread,float size){
            bool smoke=look==ParticleLook.Smoke,white=look==ParticleLook.Fireball;
            var ps=AtmosphereParticles(at,"Jet "+look,look,true,minLife,maxLife,size*.72f,size,0,0,smoke?-.47f:-.095f,Color.white,rate);
            if(white&&atmosphere[(int)look]){
                if(!jetWhite){
                    jetWhite=new Material(atmosphere[(int)look]){name="Pressurized core"};
                    jetWhite.SetFloat("_Mode",-1);
                    jetWhite.SetFloat("_Softness",.065f);
                }
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=jetWhite;
            }
            var main=ps.main;main.maxParticles=320;
            var cone=ps.shape;cone.enabled=true;cone.shapeType=ParticleSystemShapeType.Cone;cone.radius=.023f;cone.angle=spread;
            var grow=ps.sizeOverLifetime;
            grow.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.075f,1,1.4f));
            var noise=ps.noise;noise.enabled=true;noise.quality=ParticleSystemNoiseQuality.Low;
            noise.strength=smoke?.69f:white?.14f:.48f;noise.frequency=.84f;noise.scrollSpeed=1.6f;
            var fade=ps.colorOverLifetime;var g=new Gradient();
            Color hot=smoke?new Color(.78f,.8f,.85f):white?new Color(3,2.6f,1.7f):new Color(1,.64f,.11f);
            Color cool=smoke?new Color(.42f,.44f,.48f):new Color(1,.19f,.025f);
            float alpha=smoke?.24f:white?1:.71f;
            g.SetKeys(new[]{new GradientColorKey(hot,0),new GradientColorKey(hot,.57f),new GradientColorKey(cool,1)},
                new[]{new GradientAlphaKey(smoke?0:alpha,0),new GradientAlphaKey(alpha,.52f),new GradientAlphaKey(0,1)});
            fade.color=g;
            return ps;
        }
        float recentLaunch=-10;
        static AudioClip launchSound;
        internal static void PrepareLaunch(){
            if(!launchSound)launchSound=Resources.Load<AudioClip>("HouseArmor/Launch")??Resources.Load<AudioClip>("HouseArmor/Jet");
            if(launchSound&&launchSound.loadState==AudioDataLoadState.Unloaded)launchSound.LoadAudioData();
        }
        internal void Exhaust(Transform rocket,float tail,float duration){
            var at=rocket.position-rocket.forward*tail;
            var source=new GameObject("Rocket launch").AddComponent<AudioSource>();
            source.transform.position=at;ValleyAudio.Space(source,154,true);
            if(!launchSound)PrepareLaunch();
            source.clip=launchSound;
            source.volume=Time.time-recentLaunch<.62f?.26f:.72f;recentLaunch=Time.time;source.Play();Destroy(source.gameObject,source.clip.length+.15f);
            var tongue=StreamBody(true);
            tongue.localScale=new(.126f,.126f,1.38f);
            var fire=JetLayer(at,ParticleLook.Fireball,165,.055f,.085f,5,.38f);
            var plume=JetLayer(at,ParticleLook.Smoke,118,.64f,1.19f,11,.86f);
            var glow=fire.gameObject.AddComponent<Light>();glow.range=2.65f;glow.intensity=4;glow.color=new(1,.43f,.1f);
            void Attach(ParticleSystem ps,float speed){
                ps.transform.SetPositionAndRotation(at,Quaternion.LookRotation(-rocket.forward));
                var main=ps.main;main.startSpeed=speed;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                if(ps==fire)main.simulationSpace=ParticleSystemSimulationSpace.Local;
            }
            Attach(fire,14);Attach(plume,1.55f);
            // Keep the hot core on the nozzle even when flight advances after this coroutine.
            tongue.SetPositionAndRotation(at,Quaternion.LookRotation(-rocket.forward));
            tongue.SetParent(rocket,true);fire.transform.SetParent(rocket,true);
            StartCoroutine(FieldTrace.Sample("Atmosphere.Follow",Follow()));
            System.Collections.IEnumerator Follow(){
                var flag=rocket.GetComponent<Projectile_RocketFlagCase>();
                var start=flag?flag.NosePoint:at;
                var full=tongue.localScale;
                bool venting=!flag;
                if(flag){
                    fire.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                    plume.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                for(float t=0;rocket&&t<duration&&(!flag||!flag.Attached);t+=Time.deltaTime){
                    var p=rocket.position-rocket.forward*tail;
                    if(player.world.Map.RiverAbove(p))break;
                    var q=Quaternion.LookRotation(-rocket.forward);
                    plume.transform.SetPositionAndRotation(p,q);
                    if(flag){
                        // Limit the bright core to the trail already outside the tube.
                        float clear=Vector3.Dot(p-start,rocket.forward);
                        float open=Mathf.Clamp01(clear/1.38f);
                        tongue.localScale=new Vector3(full.x*Mathf.Sqrt(open),full.y*Mathf.Sqrt(open),full.z*open);
                        glow.intensity=4*open;
                        if(!venting&&clear>1.16f){
                            venting=true;fire.Play();plume.Play();
                        }
                    }
                    yield return null;
                }
                if(tongue)Destroy(tongue.gameObject);if(fire)Destroy(fire.gameObject);plume.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                Destroy(plume.gameObject,1.3f);
            }
        }

        void BlastAtmosphere(Vector3 at,float radius)
        {
            if((player.view.transform.position-at).sqrMagnitude>112*112) return;
            var light=Create("Blast flash",at).gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=radius;
            light.color=new Color(1,.87f,.61f);
            light.intensity=29;
            StartCoroutine(FieldTrace.Sample("Atmosphere.DecayBlastLight",DecayBlastLight(light)));

            var hot=AtmosphereParticles(at,"Rolling fireball",ParticleLook.Fireball,false,.37f,.98f,
                1.42f,3.8f,0,0,-.12f,new Color(1,1,1,.90f));
            var soot=AtmosphereParticles(at,"Rolling blast smoke",ParticleLook.Smoke,false,2.3f,5.4f,
                1.52f,4.65f,0,0,-.17f,new Color(.34f,.31f,.29f,.83f));
            var dust=AtmosphereParticles(at-Vector3.up*.43f,"Blast dust skirt",ParticleLook.Smoke,false,1.2f,3.65f,
                1.32f,3.38f,0,0,-.026f,new Color(.50f,.43f,.33f,.47f));
            var embers=AtmosphereParticles(at,"Blast embers",ParticleLook.Ember,false,.32f,1.27f,
                .024f,.074f,0,0,.96f,new Color(1,.37f,.069f,.97f));
            for(int i=0;i<55;i++)
            {
                float angle=(i+Random.value)*Mathf.PI*2/55;
                var fan=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var start=at+fan*Random.Range(.16f,.63f);
                if(i<34)
                {
                    hot.Emit(new ParticleSystem.EmitParams {position=start,
                        velocity=fan*Random.Range(1.6f,6.7f)+Vector3.up*Random.Range(.28f,4.1f)},1);
                    soot.Emit(new ParticleSystem.EmitParams {position=start+Vector3.up*.49f,
                        velocity=fan*Random.Range(.56f,2.46f)+Vector3.up*Random.Range(.52f,2.35f)},1);
                }
                if(i%2==0)
                    dust.Emit(new ParticleSystem.EmitParams {position=start-Vector3.up*.42f,
                        velocity=fan*Random.Range(1.6f,4.32f)+Vector3.up*Random.Range(.14f,.67f)},1);
                embers.Emit(new ParticleSystem.EmitParams {position=start,
                    velocity=fan*Random.Range(5.5f,15.2f)+Vector3.up*Random.Range(1.2f,8.8f)},1);
            }
        }

        static IEnumerator DecayBlastLight(Light light)
        {
            var start=Time.time;
            while(light)
            {
                var elapsed=Time.time-start;
                if(elapsed>=.52f) break;
                light.intensity=26*Mathf.Exp(-elapsed*26)+3.1f*(1-Mathf.SmoothStep(0,1,elapsed/.52f));
                light.color=Color.Lerp(new Color(1,.87f,.61f),new Color(1,.49f,.12f),elapsed/.28f);
                yield return null;
            }
            if(light) Destroy(light.gameObject);
        }

        // Keep the three emitters together. Each flame still registers once
        // for heat and sound; smoke can dissipate before the next ignition.
        readonly Stack<ParticleSystem> restingFire=new(24);
        ParticleSystem CreateFire(Vector3 at,string name,float scale,float rise)
        {
            var fire=AtmosphereParticles(at,name,ParticleLook.Flame,true,.36f,.86f,.31f*scale,1.29f*scale,
                .60f*rise,1.62f*rise,-.17f,new Color(1,1,1,.92f),31);
            fire.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
            var cone=fire.shape;
            cone.radius=scale*.22f;
            cone.angle=23;
            var smoke=AtmosphereParticles(at+Vector3.up*.29f*scale,"Rising soot",ParticleLook.Smoke,true,
                .88f,2.83f,.62f*scale,1.43f*scale,.30f*rise,1.36f*rise,-.061f,new Color(.31f,.30f,.28f,.66f),8);
            smoke.transform.SetParent(fire.transform,true);
            smoke.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
            var lift=smoke.shape;
            lift.angle=29;
            lift.radius=scale*.24f;
            var embers=AtmosphereParticles(at+Vector3.up*.24f*scale,"Fire embers",ParticleLook.Ember,true,
                .43f,1.91f,.016f,.048f,.42f,1.56f,-.07f,new Color(1,.42f,.059f,.98f),15);
            embers.transform.SetParent(fire.transform,true);
            embers.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
            var spray=embers.shape;
            spray.radius=scale*.29f;
            spray.angle=37;
            return fire;
        }

        void ParkFire(ParticleSystem fire){
            if(!fire)return;
            if(restingFire.Count>=24){Destroy(fire.gameObject);return;}
            fire.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            fire.gameObject.SetActive(false);
            restingFire.Push(fire);
        }
        ParticleSystem FireParticles(Vector3 at,string name,float scale,float rise){
            using var timer=new FieldTrace.Measurement("BurnSpot.emitters");
            ParticleSystem fire=null;
            while(!fire&&restingFire.Count>0)fire=restingFire.Pop();
            if(!fire)fire=CreateFire(at,name,scale,rise);
            else{
                var smoke=fire.transform.GetChild(0).GetComponent<ParticleSystem>();
                var embers=fire.transform.GetChild(1).GetComponent<ParticleSystem>();
                fire.name=name;
                fire.transform.position=at;
                smoke.transform.position=at+Vector3.up*.29f*scale;
                embers.transform.position=at+Vector3.up*.24f*scale;
                var main=fire.main;
                main.startSize=new ParticleSystem.MinMaxCurve(.31f*scale,1.29f*scale);
                main.startSpeed=new ParticleSystem.MinMaxCurve(.60f*rise,1.62f*rise);
                var vapour=smoke.main;
                vapour.startSize=new ParticleSystem.MinMaxCurve(.62f*scale,1.43f*scale);
                vapour.startSpeed=new ParticleSystem.MinMaxCurve(.30f*rise,1.36f*rise);
                var cone=fire.shape;cone.radius=scale*.22f;
                var lift=smoke.shape;lift.radius=scale*.24f;
                var spray=embers.shape;spray.radius=scale*.29f;
                fire.gameObject.SetActive(true);
                fire.Play(true);
            }
            burningEmitters.Add((fire,scale));
            return fire;
        }
        IEnumerator RetireFire(ParticleSystem flame){
            yield return new WaitForSeconds(3);
            ParkFire(flame);
        }
        void StopFire(ParticleSystem flame)
        {
            if(!flame)return;
            for(int i=burningEmitters.Count-1;i>=0;i--){
                if(burningEmitters[i].flame!=flame)continue;
                burningEmitters.RemoveAt(i);
                flame.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                StartCoroutine(RetireFire(flame));
                break;
            }
        }

        void OnDestroy()
        {
            if(scorchDecal)Destroy(scorchDecal);
            if(waterSheet)Destroy(waterSheet);
            if(flowMaterial)Destroy(flowMaterial);
            if(pipeMaterial)Destroy(pipeMaterial);
            if(plasterFinish)Destroy(plasterFinish);
            foreach(var finish in finishes.Values)Destroy(finish);
            ReleaseRockBake();
            foreach(var mesh in damagedTiles)if(mesh)Destroy(mesh);
            if(courseFinish)Destroy(courseFinish);
            if(roomFinish)Destroy(roomFinish);
            if(gritMesh)Destroy(gritMesh);
            if(jetWhite)Destroy(jetWhite);if(coneMesh)Destroy(coneMesh);if(streamSkin)Destroy(streamSkin);if(rocketSkin)Destroy(rocketSkin);
            foreach(var material in atmosphere) if(material) Destroy(material);
        }
    }
}
