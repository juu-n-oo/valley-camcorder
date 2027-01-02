using System;
using UnityEngine;
using UnityEngine.Rendering;
using Random=System.Random;

namespace ValleyCamcorder
{
    // Fictional action beyond the playable ridge. None of these objects have
    // a collider, faction, damage, targeting, capture or map-marker component.
    internal sealed class ValleyFarFront : MonoBehaviour
    {
#pragma warning disable CS0649
        [Serializable] sealed class Anchor
        {
            public float x,y,z,extent;
            public int kind;
            public Vector3 Point=>new Vector3(x,y,z);
        }
        [Serializable] sealed class Catalogue {public Anchor[] anchors;}
#pragma warning restore CS0649
        static readonly int Front=Shader.PropertyToID("_Front"),Moment=Shader.PropertyToID("_Moment"),
            Budget=Shader.PropertyToID("_Budget");
        static readonly bool inspect=BattleRules.Has("--front-review");
        const int Salvo=6;
        sealed class Wake
        {
            internal MeshRenderer trail,head;
            internal float launch,duration;
            internal Vector3 end;
            internal bool burst;
        }
        sealed class Bloom
        {
            internal MeshRenderer volume,embers;
            internal float start,lifetime;
        }
        struct Report
        {
            internal Vector3 origin;
            internal float start;
            internal int bank;
        }
        sealed class Channel
        {
            internal AudioSource speaker;
            internal AudioLowPassFilter filter;
        }
        // Events arrive in a different order to the flashes. Warm the common
        // voices, then reuse extra pairs if several fronts arrive together.
        readonly Channel[] channels=new Channel[24];
        readonly Report[] queue=new Report[48];
        readonly AudioClip[] sounds=new AudioClip[6];
        readonly Wake[] flights=new Wake[Salvo];
        readonly Bloom[] blooms=new Bloom[15];
        readonly MaterialPropertyBlock values=new MaterialPropertyBlock();
        Mesh air,tail,sparks;
        Material material;
        Texture3D eddies;
        Anchor[] launchers,impacts;
        Random random,variation;
        ValleyAudio mic;
        int pending,nextBurst,lastVolley=-1,lastImpact=-1,fireCount;
        float nextBoom,nextLaunch,nextGun;
        bool running;
        int launches,breaks,booms,shots,heard,overload;
        float minLag,maxLag;
        internal int Launches=>launches;
        internal int Breaks=>breaks;
        internal int Heard=>heard;
        internal int Shots=>shots;
        internal int Booms=>booms;
        internal int Overload=>overload;
        internal bool Ready=>material&&material.shader.isSupported&&eddies&&fireCount>0;
        internal bool Playing=>running;
        float Between(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
        MeshRenderer RendererFor(string label,Mesh shape,bool on=false){
            var go=new GameObject(label);
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=shape;
            var r=go.AddComponent<MeshRenderer>();
            r.enabled=on;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            r.sharedMaterial=material;
            return r;
        }
        void Set(MeshRenderer r,int kind,Vector3 at,Vector3 scale,float seed,float start=0,float lifetime=1){
            var t=r.transform;t.localPosition=at;t.localScale=scale;
            values.SetVector(Front,new Vector4(kind,seed,start,lifetime));
            r.SetPropertyBlock(values);
        }
        internal bool Install(){
            var data=Resources.Load<TextAsset>("Citadel/Fronts");
            var noise=Resources.Load<TextAsset>("Citadel/Eddies");
            var shader=Resources.Load<Shader>("Citadel/Skyline");
            var pack=Resources.LoadAll<Mesh>("Citadel/Advection");
            foreach(var shape in pack){
                if(shape.name=="ValleyMesh-0-0")air=shape;
                if(shape.name=="ValleyMesh-1-0")tail=shape;
                if(shape.name=="ValleyMesh-2-0")sparks=shape;
            }
            if(!data||!noise||!shader||!shader.isSupported||!air||!tail||!sparks||!SystemInfo.supports3DTextures)return false;
            var catalogue=JsonUtility.FromJson<Catalogue>(data.text);
            if(catalogue?.anchors==null)return false;
            launchers=Array.FindAll(catalogue.anchors,f=>f.kind==3);
            impacts=Array.FindAll(catalogue.anchors,f=>f.kind==4);
            if(launchers.Length<2||impacts.Length<2)return false;
            var raw=noise.bytes;
            if(raw.Length!=64*64*64*2)return false;
            eddies=new Texture3D(64,64,64,UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8_UNorm,
                UnityEngine.Experimental.Rendering.TextureCreationFlags.None){
                name="Summit advection",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear
            };
            eddies.SetPixelData(raw,0);eddies.Apply(false,true);
            material=new Material(shader){name="Over the ridge"};
            material.SetTexture("_Eddies",eddies);
            material.SetFloat(Budget,FieldDisplay.Mist*2);
            foreach(var site in catalogue.anchors){
                if(site.kind>2)continue;
                var r=RendererFor(site.kind==0?"Town smoke":site.kind==1?"Forest plume":"Fire line",air,true);
                float h=site.extent;
                var scale=site.kind==2?new Vector3(.96f,.66f,.76f)*h:
                    site.kind==1?new Vector3(.64f,.5f,.52f)*h:new Vector3(.53f,.5f,.41f)*h;
                var centre=site.Point+Vector3.Scale(scale,site.kind==2?new Vector3(.108f,.66f,.042f):
                    new Vector3(.334f,.89f,.101f));
                Set(r,site.kind,centre,scale,++fireCount*1.733f);
            }
            for(int i=0;i<flights.Length;i++){
                var path=RendererFor("Wind trail",tail);
                path.localBounds=new Bounds(new Vector3(3,.5f,0),new Vector3(38,1.08f,23));
                flights[i]=new Wake{trail=path,head=RendererFor("Exhaust",air)};
            }
            for(int i=0;i<blooms.Length;i++){
                var embers=RendererFor("Falling light",sparks);
                embers.localBounds=new Bounds(Vector3.down*.3f,Vector3.one*3.8f);
                blooms[i]=new Bloom{volume=RendererFor("Far flash",air),embers=embers};
            }
            string[] clips={"FarPressure","HunterA","HunterB","Mounted0","Mounted1","Mounted2"};
            for(int i=0;i<sounds.Length;i++)sounds[i]=Resources.Load<AudioClip>("HouseArmor/"+clips[i]);
            for(int i=0;i<8;i++)AddChannel(i);
            if(inspect)Debug.Log($"HORIZON sources={fireCount} launches={launchers.Length} impacts={impacts.Length} samples={FieldDisplay.Mist*2} clips={Array.TrueForAll(sounds,a=>a!=null)}");
            return Ready;
        }
        Channel AddChannel(int i){
            var node=new GameObject("Horizon report "+i);
            node.transform.SetParent(transform,false);
            var voice=node.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.spatialBlend=1;voice.dopplerLevel=0;
            voice.rolloffMode=AudioRolloffMode.Linear;
            voice.minDistance=120;voice.maxDistance=11300;voice.priority=183;
            var filter=node.AddComponent<AudioLowPassFilter>();filter.lowpassResonanceQ=.66f;
            return channels[i]=new Channel{speaker=voice,filter=filter};
        }
        void OnDestroy(){
            if(material)Destroy(material);
            if(eddies)Destroy(eddies);
        }
        void OnDisable()=>Stop();
        internal void Stop(){
            if(inspect&&running)Debug.Log($"HORIZON end rockets={launches} airbursts={breaks} blasts={booms} gunfire={shots} heard={heard} limit={overload} wait={pending} lag={(heard>0?minLag:0):F2}-{maxLag:F2}");
            running=false;mic=null;pending=0;
            foreach(var ch in channels)if(ch!=null&&ch.speaker)ch.speaker.Stop();
            foreach(var w in flights)if(w!=null&&w.trail&&w.head)w.trail.enabled=w.head.enabled=false;
            foreach(var b in blooms)if(b!=null&&b.volume&&b.embers)b.volume.enabled=b.embers.enabled=false;
        }
        internal void Begin(ValleyAudio ear,int seed){
            if(!Ready)return;
            Stop();
            mic=ear;running=true;
            random=new Random(seed);
            // Camera movement must not choose the next explosion or launch site.
            variation=new Random(seed^0x4d670);
            nextBoom=2.8f;nextLaunch=6.2f;nextGun=1.75f;nextBurst=0;
            lastVolley=lastImpact=-1;launches=breaks=booms=shots=heard=overload=0;
            minLag=float.PositiveInfinity;maxLag=0;
            foreach(var w in flights){w.trail.enabled=w.head.enabled=false;w.launch=-100;w.burst=true;}
            foreach(var b in blooms){b.volume.enabled=b.embers.enabled=false;b.start=-100;}
            material.SetFloat(Moment,0);
            material.SetFloat(Budget,FieldDisplay.Mist*2);
        }
        void SoundAt(Vector3 here,int bank,float t){
            if(!mic)return;
            if(pending==queue.Length){overload++;return;}
            queue[pending++]=new Report{origin=transform.TransformPoint(here),start=t,bank=bank};
        }
        void Listen(float now){
            if(!mic||!mic.listener||AudioListener.pause)return;
            var ear=mic.Ear;
            for(int i=pending-1;i>=0;i--){
                var q=queue[i];
                if(now<=q.start)continue;
                float d=Vector3.Distance(q.origin,ear);
                float age=now-q.start;
                // The wave travels in world space. A listener can move between
                // the flash and the arrival of that same acoustic event.
                if(age*343<d&&age<32)continue;
                queue[i]=queue[--pending];
                if(age>=32||d>9600)continue;
                bool gun=q.bank>=3,pressure=q.bank==0;
                int k=-1,overlap=0;
                for(int j=0;j<channels.Length;j++){
                    var candidate=channels[j];
                    if(candidate==null){if(k<0)k=j;break;}
                    if(candidate.speaker.isPlaying)overlap++;
                    else if(k<0)k=j;
                }
                if(k<0||!sounds[q.bank]){overload++;continue;}
                var channel=channels[k]??AddChannel(k);var s=channel.speaker;
                s.transform.position=q.origin;
                float far=Mathf.InverseLerp(1100,6600,d);
                channel.filter.cutoffFrequency=Mathf.Lerp(gun?1310:pressure?590:790,gun?545:245,far);
                s.spread=gun?27:58;
                float space=overlap<3?1:Mathf.Sqrt(3f/(overlap+1));
                s.priority=gun?209:186;
                s.volume=(gun?.155f:pressure?.392f:.246f)*(1-.4f*far)*(1-.47f*mic.cabinWeight)*space;
                s.pitch=Mathf.Lerp(.86f,1.08f,(float)variation.NextDouble())*(gun?.9f:pressure?.96f:.79f);
                s.clip=sounds[q.bank];s.Play();heard++;
                minLag=Mathf.Min(minLag,age);maxLag=Mathf.Max(maxLag,age);
                if(inspect)Debug.Log($"HORIZON wave clip={s.clip.name} d={d:F1} start={q.start:F2} heard={now:F2} delay={age:F3} error={age-d/343:F3} cutoff={channel.filter.cutoffFrequency:F0} playing={s.isPlaying} voices={overlap+1} gain={s.volume:F3}");
            }
        }
        void Flash(Vector3 at,float diameter,float time,bool aerial){
            var b=blooms[nextBurst++%blooms.Length];
            float life=aerial?4.1f:7.7f,seed=Between(.02f,20);
            b.start=time;b.lifetime=life;
            var size=Vector3.one*diameter;
            Set(b.volume,3,at,size,seed,time,life);
            Set(b.embers,5,at,size*(aerial?1.43f:1.07f),seed,time,aerial?1.45f:.91f);
            b.embers.transform.localRotation=Quaternion.Euler(18*seed,30*seed,57);
            SoundAt(at,0,time);
            if(!aerial)SoundAt(at,random.Next(1,3),time+.13f);
        }
        void Barrage(Anchor site,float time,int count,bool preview){
            for(int i=0;i<flights.Length;i++){
                var w=flights[i];
                w.launch=-100;w.burst=true;
                if(i>=count)continue;
                var start=site.Point+new Vector3((i-count*.5f)*9,1,Between(-4,4));
                float h=site.extent*Between(.71f,1.05f);
                float offset=i-(count-1)*.5f;
                var rise=new Vector3(h*(offset*.154f-.114f),h,h*(offset*.141f+Between(-.115f,.097f)));
                float r=Mathf.Clamp(h*.0054f,3.8f,7.1f);
                w.launch=time+i*.28f;
                w.duration=preview?5.3f+i*.095f:Between(4.7f,6.32f);
                w.end=start+rise;w.burst=false;
                var t=w.trail.transform;
                t.localRotation=Quaternion.FromToRotation(Vector3.up,rise);
                Set(w.trail,4,start,new Vector3(r,rise.magnitude,r),Between(.1f,10),w.launch,w.duration);
                Set(w.head,6,start,Vector3.one*(r*3.16f),i,w.launch,w.duration);
                if(i==0)SoundAt(start,1,time);
            }
            launches+=count;
            if(inspect)Debug.Log($"HORIZON volley count={count} at={site.Point} time={time:F2}");
        }
        void Paint(float now){
            material.SetFloat(Moment,now);
            foreach(var w in flights){
                float age=now-w.launch;
                bool inView=age>=0&&age<w.duration+4.8f;
                if(w.trail.enabled!=inView)w.trail.enabled=inView;
                bool burning=inView&&age<w.duration;
                if(w.head.enabled!=burning)w.head.enabled=burning;
                if(burning){
                    float t=age/w.duration;
                    float travel=t*(.53f+.47f*t);
                    w.head.transform.position=w.trail.transform.TransformPoint(Mathf.Sin(travel*Mathf.PI)*5.1f,travel,0);
                }else if(!w.burst&&age>=w.duration){
                    w.burst=true;breaks++;
                    Flash(w.end,Between(54,91),w.launch+w.duration,true);
                }
            }
            foreach(var b in blooms){
                float age=now-b.start;
                bool show=age>=0&&age<b.lifetime,glint=show&&age<1.45f;
                if(b.volume.enabled!=show)b.volume.enabled=show;
                if(b.embers.enabled!=glint)b.embers.enabled=glint;
            }
        }
        int Other(int previous,int count){
            int id=random.Next(0,count);
            return id==previous?(id+1)%count:id;
        }
        internal void Advance(float now){
            if(!running)return;
            if(now>=nextGun){
                var site=impacts[random.Next(0,impacts.Length)];
                int count=random.Next(3,7);
                // A far volley is several muffled reports, never a loop.
                for(int i=0;i<count;i++)SoundAt(site.Point,random.Next(3,6),now+i*.123f+Between(0,.042f));
                shots+=count;nextGun=now+Between(10,21);
            }
            if(now>=nextLaunch){
                lastVolley=Other(lastVolley,launchers.Length);
                Barrage(launchers[lastVolley],now,random.Next(4,7),false);
                nextLaunch=now+Between(21,36);
            }
            if(now>=nextBoom){
                lastImpact=Other(lastImpact,impacts.Length);
                var f=impacts[lastImpact];
                int count=random.NextDouble()<.35?2:1;
                for(int i=0;i<count;i++){
                    var p=f.Point+new Vector3(i*43,10,-i*18);
                    Flash(p,f.extent*Between(.83f,1.26f),now+i*.54f,false);
                    booms++;
                }
                nextBoom=now+Between(6.5f,13.8f);
            }
            Paint(now);
            Listen(now);
        }
        // Review fixed intervals of the actual render path before a deployment.
        // The normal start resets these objects and uses the live battle clock.
        internal bool Preview(float t){
            if(!inspect||!Ready||running&&mic)return false;
            if(t<=0){
                Begin(null,1477);
                Barrage(launchers[3],1,5,true);
                Flash(impacts[2].Point+Vector3.up*14,77,4,false);
            }
            Paint(t);
            return true;
        }
    }
}
