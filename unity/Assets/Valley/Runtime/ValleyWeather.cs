using System.Collections.Generic;
using UnityEngine;
using Look=ValleyCamcorder.ValleyMapInteractions.ParticleLook;

namespace ValleyCamcorder
{
    public sealed class ValleyWeather : MonoBehaviour
    {
        static readonly Sky[] BattleSkies={Sky.Fair,Sky.Whiteout,Sky.Honey};
        internal enum Sky { Fair, Whiteout, Honey, Monsoon }
        internal static Sky Today {get; private set;}
        internal static bool Storm=>Today==Sky.Monsoon;
        internal static bool ClearSky=>Today==Sky.Fair;
        internal static float Shafts=>Today==Sky.Honey?1.95f:ClearSky?1:0;
        internal static float Flare=>ClearSky?1.92f:Today==Sky.Honey?.68f:0;
        ValleyPlayer player;
        ValleyManifest map;
        Light sun;
        float elapsed,skyTime,flowTime,thunderAt,flashAt,flash,checkRoof,fogTick,wetTick,nextWave;
        float originalDensity,originalAmbient,baseLight;
        Color originalFog,originalSky;
        bool sheltered;
        readonly ValleyEaves eaves=new();
        float roofResponse=1,streetResponse=1;
        internal int RejectedRain=>eaves.Rejected;
        internal int ClippedRain=>eaves.Shortened;
        ParticleSystem.Particle[] rainBuffer;
        // Read-only diagnostic. Exclude sky openings and the thin transition
        // around the public envelope, then count drops below the roofline.
        internal int CheckRain(out int active){
            active=0;
            if(!drops)return 0;
            rainBuffer??=new ParticleSystem.Particle[drops.main.maxParticles];
            active=drops.GetParticles(rainBuffer);
            bool local=drops.main.simulationSpace==ParticleSystemSimulationSpace.Local;
            int leaks=0;
            foreach(var a in ValleyTower.All){
                float roof=a.top*a.rise-.05f;
                for(int i=0;i<active;i++){
                    var p=rainBuffer[i].position;
                    if(local)p=drops.transform.TransformPoint(p);
                    if(a.first<0){
                        if(ValleyEaves.UnderConcrete(p-ValleyQuarter.Site.transform.position))leaks++;
                        continue;
                    }
                    var d=p-a.zero;
                    if(d.y<.01f||d.y>roof||Mathf.Abs(d.x)>a.reach.x-.09f||Mathf.Abs(d.z)>a.reach.y-.09f)continue;
                    leaks++;
                }
            }
            return leaks;
        }
        Texture2D banks;
        AudioSource rain,rumble,ceiling,metal;
        bool cabin;
        internal float RoofVolume=>ceiling?ceiling.volume:0;
        internal float MetalVolume=>metal?metal.volume:0;
        readonly AudioClip[] rolls=new AudioClip[3];
        int strikeIndex=-1;
        float strikeTime=float.NegativeInfinity;
        // Relative brightness sampled from the July 5 recording, with softened troughs.
        static readonly float[][] pulses={
            new[]{1f,.67f,.24f,0f},
            new[]{1f,.51f,.29f,.56f,1f,.68f,.44f,.19f,0f},
            new[]{.73f,1f,.58f,.62f,.31f,.13f,0f}
        };
        static readonly float[] onset={1.05f,1.24f,2.12f};
        ParticleSystem drops,mist,runoff;
        readonly List<(Vector3 point,Vector3 facing)> outlets=new();
        readonly List<Vector3> hems=new();
        readonly List<Flotsam> floating=new();
        readonly List<MeshFilter> scraps=new();
        ValleyForest forest;
        internal int FloatingCount=>floating.Count;
        internal bool UnderRunoff(Vector3 point,float radius){
            foreach(var (p,facing) in outlets){
                var h=p.y-point.y;
                if(h<0||h>14||(point-p).sqrMagnitude>210)continue;
                float time=(Mathf.Sqrt(2.89f+19.62f*h)-1.7f)/9.81f;
                var offset=point-p-facing*(time*1.4f);
                float spread=radius+.12f+.32f*time;
                if(offset.x*offset.x+offset.z*offset.z<spread*spread)return true;
            }
            return false;
        }
        internal (Vector3 point,Vector3 facing) Outlet=>outlets[0];
        internal int DrainDrops=>runoff?runoff.particleCount:0;
        internal int FogCount=>mist?mist.particleCount:0;
        internal bool ThunderPlaying=>rumble&&rumble.isPlaying;
        internal void Strike(float heading){
            Shader.SetGlobalVector("_LightningAxis",new Vector4(Mathf.Cos(heading),Mathf.Sin(heading),Random.value*100,0));
            strikeIndex=strikeIndex<0?Random.Range(0,3):(strikeIndex+Random.Range(1,3))%3;
            rumble.Stop();
            strikeTime=elapsed;
            flash=1;flashAt=elapsed+Random.Range(14f,38f);thunderAt=elapsed+onset[strikeIndex];
        }

        internal void Roll(ValleyPlayer owner)
        {
            if(!player){
                player=owner;map=player.world.Map;sun=RenderSettings.sun;
                originalDensity=RenderSettings.fogDensity;originalFog=RenderSettings.fogColor;
                originalAmbient=RenderSettings.ambientIntensity;originalSky=RenderSettings.ambientSkyColor;
                var rows=map.river;
                banks=new Texture2D(rows.Length,1,TextureFormat.RGFloat,false,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                for(int i=0;i<rows.Length;i++)banks.SetPixel(i,0,new Color(rows[i].left,rows[i].right,0));
                banks.Apply(false,true);Shader.SetGlobalTexture("_RiverBanks",banks);
            }
            // Monsoon is retained for future campaigns and explicit internal reviews.
            SetSky(RollBattleSky());
        }

        internal static Sky RollBattleSky()=>BattleSkies[Random.Range(0,BattleSkies.Length)];
        internal void SetSky(Sky sky)
        {
            ClearWeather();
            Today=sky;enabled=true;player.world.FloodSurface(Storm);
            skyTime=Random.Range(0,600f);
            elapsed=flowTime=flash=fogTick=wetTick=checkRoof=0;
            strikeTime=float.NegativeInfinity;nextWave=12;flashAt=Random.Range(8,19);thunderAt=float.PositiveInfinity;
            bool gold=sky==Sky.Honey;
            var dir=new Vector3(-.81f,gold?.27f:.38f,.45f).normalized;
            sun.transform.rotation=Quaternion.LookRotation(-dir);
            Shader.SetGlobalVector("_ValleySunDirection",dir);
            sun.color=gold?new Color(1,.797f,.504f):ClearSky?new Color(1,.925f,.78f):new Color(.71f,.8f,1);
            baseLight=ClearSky?1.76f:gold?1.51f:Storm?.28f:.49f;
            sun.intensity=baseLight;sun.shadowStrength=ClearSky?.89f:gold?.56f:.24f;
            // The warm sky is a sunlit morning. Preserve relief down an
            // apartment lane and reserve the shortest view for Whiteout.
            RenderSettings.fogDensity=ClearSky?.0017f:gold?.0108f:Storm?.018f:.0245f;
            RenderSettings.fogColor=ClearSky?new Color(.64f,.74f,.82f):gold?new Color(.782f,.716f,.585f):
                Storm?new Color(.224f,.274f,.341f):new Color(.51f,.567f,.576f);
            RenderSettings.ambientIntensity=originalAmbient*(Storm?.47f:ClearSky?1:.78f);
            RenderSettings.ambientSkyColor=ClearSky?originalSky:RenderSettings.fogColor*.74f;
            if(!ClearSky)PrepareParticles();
            if(Storm)PrepareRain();
            Publish();
            Debug.Log($"WEATHER selected {sky} outlets={outlets.Count} fabric={hems.Count} debris={scraps.Count}");
        }
        // Summer comparison presets, local solar time. A preview only.
        // Keep the weather's cloud and rain values when changing direction.
        internal void DeskSun(int index,Vector3 north){
            float latitude=36.4f*Mathf.Deg2Rad,declination=20f*Mathf.Deg2Rad;
            float hour=(index==0?-4.5f:index==1?0:6f)*15f*Mathf.Deg2Rad;
            float along=Mathf.Cos(declination)*Mathf.Cos(hour);
            float up=Mathf.Sin(latitude)*Mathf.Sin(declination)+Mathf.Cos(latitude)*along;
            float meridian=Mathf.Cos(latitude)*Mathf.Sin(declination)-Mathf.Sin(latitude)*along;
            Vector3 east=Vector3.Cross(Vector3.up,north);
            var dir=(Vector3.up*up+north*meridian-east*(Mathf.Cos(declination)*Mathf.Sin(hour))).normalized;
            sun.transform.rotation=Quaternion.LookRotation(-dir);
            sun.color=Color.Lerp(new Color(1,.710f,.441f),ClearSky?new Color(1,.942f,.82f):
                new Color(.71f,.8f,1),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.73f,dir.y)));
            baseLight=(ClearSky?1.76f:Today==Sky.Honey?1.51f:Storm?.28f:.49f)*Mathf.Lerp(.48f,1.09f,dir.y);
            Shader.SetGlobalVector("_ValleySunDirection",dir);
            sun.intensity=baseLight;
        }
        internal void ReviewDrift(float seconds){skyTime+=seconds;Publish();}
        void Publish()
        {
            Shader.SetGlobalFloat("_SkyClock",skyTime);
            Shader.SetGlobalFloat("_SkyFlash",flash);
            Shader.SetGlobalFloat("_CurrentClock",flowTime);
            Shader.SetGlobalVector("_HwayangWeather",new Vector4(Storm?1:0,map.rise,Today==Sky.Honey?1:0,ClearSky?0:1));
        }
        internal void ClearWeather()
        {
            enabled=false;Today=Sky.Fair;
            if(map==null)return;
            map.rise=flowTime=flash=0;Publish();
            if(player&&player.world)player.world.FloodSurface(false);
            if(rain){rain.Stop();rumble.Stop();ceiling.Stop();metal.Stop();}
            foreach(var ps in new[]{drops,mist,runoff})if(ps)ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach(var item in floating)Destroy(item.node);
            floating.Clear();
            RenderSettings.fogDensity=originalDensity;RenderSettings.fogColor=originalFog;
            RenderSettings.ambientSkyColor=originalSky;RenderSettings.ambientIntensity=originalAmbient;
            ValleySunlight.Configure();
            Shader.SetGlobalVector("_ValleySunDirection",ValleySunlight.Direction);
        }
        void OnDestroy(){
            Today=Sky.Fair;
            if(banks)Destroy(banks);
            if(rain){Destroy(rain.clip);Destroy(ceiling.clip);Destroy(metal.clip);}

            Shader.SetGlobalVector("_HwayangWeather",Vector4.zero);
            Shader.SetGlobalFloat("_CurrentClock",0);Shader.SetGlobalFloat("_SkyFlash",0);
        }

        ParticleSystem Emitter(string label,Look type,int limit){
            var ps=player.Facilities.AtmosphereParticles(Vector3.zero,label,type,true,1,2,.01f,.03f,0,0,0,Color.white);
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=ps.main;m.maxParticles=limit;m.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var shape=ps.shape;shape.enabled=false;
            var e=ps.emission;e.enabled=false;
            ps.Play();return ps;
        }
        void PrepareParticles(){
            if(!mist)mist=Emitter("Hwayang river mist",Look.Mist,220);
            mist.Play();
        }
        void PrepareRain(){
            if(!rain){
                rain=RainBed();ceiling=RoofBed(false);metal=RoofBed(true);
                rumble=gameObject.AddComponent<AudioSource>();
                rumble.playOnAwake=false;
                for(int i=0;i<rolls.Length;i++)rolls[i]=Resources.Load<AudioClip>("ValleyEffects/StormRoll"+(i+1));
                drops=Emitter("Monsoon sheets",Look.Drop,3600);
                runoff=Emitter("Gutter discharge",Look.Drop,1450);
                var main=runoff.main;main.gravityModifier=1;
                forest=FindAnyObjectByType<ValleyForest>();
                player.Facilities.Drains(outlets);
                foreach(var eddy in FindObjectsByType<ValleyEddy>()){
                    var mf=eddy.GetComponent<MeshFilter>();
                    if(mf&&mf.sharedMesh&&mf.GetComponent<MeshRenderer>())scraps.Add(mf);
                }
            }
            hems.Clear();
            if(ValleyQuarter.Live)foreach(var a in ValleyTower.All)if(a.first==1){
                // Drips from the low canopy over the common entrance and
                // each end of the long parapet. Place tips outside the shell.
                float front=a.depth*.5f;
                for(int side=-1;side<=1;side+=2){
                    hems.Add(a.World(new Vector3(side*1.584f,a.rise-.17f,front+.164f),1));
                    hems.Add(a.World(new Vector3(side*(a.width*.5f-.19f),a.rise+.29f,front+.193f),a.top));
                }
            }
            foreach(var tent in FindObjectsByType<ValleyFixture>()){
                if(tent.kind!="tent"&&tent.kind!="umbrella")continue;
                var r=tent.GetComponentInChildren<Renderer>();if(!r)continue;
                var b=r.bounds;
                for(int i=0;i<8;i++){
                    float a=i*Mathf.PI*.25f;
                    hems.Add(b.center+Vector3.Scale(b.extents,new Vector3(Mathf.Cos(a),.45f,Mathf.Sin(a))));
                }
            }
            drops.Play();runoff.Play();
            rain.volume=ceiling.volume=metal.volume=0;
            ceiling.Play();metal.Play();
            rain.Play();
        }

        // Looping rain bed underneath the recorded thunder.
        AudioSource RoofBed(bool vehicle){
            const int rate=22050;
            var samples=new float[rate*11];
            var rng=new System.Random(vehicle?370:369);
            // Scattered impacts excite two panel modes and a short broadband click.
            for(int i=0;i<(vehicle?725:1190);i++){
                int start=rng.Next(samples.Length);
                double f=(vehicle?385:142)*(1+rng.NextDouble()*1.36)*2*System.Math.PI/rate;
                double amp=(.04+.29*System.Math.Pow(rng.NextDouble(),4))*(vehicle?1:.65);
                double tail=1,attack=1;
                for(int j=0;j<2200;j++){
                    double tone=System.Math.Sin(f*j)+.36*System.Math.Sin(f*j*2.37);
                    samples[(start+j)%samples.Length]+=(float)(amp*tail*(tone*(1-attack)+(rng.NextDouble()-.5)*attack*2));
                    tail*=vehicle?.9978:.9985;attack*=.976;
                }
            }
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;source.loop=true;
            source.clip=AudioClip.Create(vehicle?"Rain on cabin":"Rain on roof",samples.Length,1,rate,false);
            source.clip.SetData(samples,0);
            return source;
        }

        AudioSource RainBed(){
            const int hz=24000;
            var data=new float[hz*12];
            var random=new System.Random(815);
            float low=0,mid=0,hit=0;
            for(int i=0;i<data.Length;i++){
                float t=i/(float)hz,n=(float)random.NextDouble()*2-1;
                low+=.018f*(n-low);mid+=.24f*(n-mid);
                if(random.NextDouble()<.002)hit=1;
                hit*=.91f;
                data[i]=(mid*.53f+n*(.17f+.54f*hit)+low*.42f)*(.86f+.14f*Mathf.Sin(t*Mathf.PI*.5f));
            }
            var src=gameObject.AddComponent<AudioSource>();src.playOnAwake=false;src.loop=true;
            src.clip=AudioClip.Create("Rain on leaves",data.Length,1,hz,false);
            src.clip.SetData(data,0);src.volume=0;
            return src;
        }

        static void Emit(ParticleSystem ps,Vector3 pos,Vector3 velocity,float size,float life,Color color){
            ps.Emit(new ParticleSystem.EmitParams{position=pos,velocity=velocity,startSize=size,startLifetime=life,startColor=color},1);
        }
        void Fog(Vector3 eye){
            if(elapsed<fogTick)return;
            fogTick=elapsed+.17f;
            for(int i=0;i<FieldDisplay.Mist;i++){
                var circle=Random.insideUnitCircle*(i<6?22:54);
                var p=eye+new Vector3(circle.x,0,circle.y);
                p.y=map.WaterLevel(p)-.06f;
                if(!map.RiverAbove(p))continue;
                var tint=Color.Lerp(RenderSettings.fogColor,Color.white,Storm?.28f:.13f);tint.a=.58f;
                Emit(mist,p,new Vector3(Storm?1.7f:.43f,.27f,.15f),Random.Range(6f,13f),Random.Range(3f,6f),tint);
            }
        }
        void Rain(Vector3 eye,float dt,bool aerial){
            if(elapsed>=checkRoof){
                var seat=player.Car?player.Car.localSeat:null;
                bool exposed=seat!=null&&(seat.rise>.45f||seat.lean>.65f);
                cabin=!aerial&&!exposed&&(player.Car||player.Facilities.UnderCarRoof(eye)||
                    player.Facilities.UnderCarRoof(eye-Vector3.up*.61f)||
                    player.Facilities.UnderCarRoof(player.transform.position+Vector3.up*.30f));
                sheltered=!aerial&&(cabin||player.Facilities.UnderBuildingRoof(eye)||Physics.Raycast(eye,Vector3.up,18,player.interactionMask,QueryTriggerInteraction.Ignore));
                roofResponse=streetResponse=1;
                if(!aerial&&!cabin&&ValleyQuarter.Live&&ValleyTower.TryLocate(eye-Vector3.up*.57f,out int block,out var f,out var room)){
                    // Steel garage roof, residual street rain in an open-air
                    // gallery, enclosed stairwell, and double-shelled cabin.
                    if(room!="Deck"||sheltered){
                        sheltered=true;
                        roofResponse=room switch {
                            "Deck"=>.126f,"Lift"=>.047f,"Stairs"=>.27f,"Shop"=>.37f,
                            "Gallery"=>.81f,_=>.46f
                        };
                        if(f==ValleyTower.Top(block)&&f>0&&room!="Lift")roofResponse+=.12f;
                        streetResponse=room switch {
                            "Deck"=>.26f,"Lift"=>.09f,"Stairs"=>.51f,"Shop"=>.75f,
                            "Gallery"=>1.76f,_=>.97f
                        };
                    }
                }
                checkRoof=elapsed+.23f;
            }
            bool audible=!aerial&&!player.Underwater;
            ceiling.volume=Mathf.MoveTowards(ceiling.volume,audible&&sheltered&&!cabin?.62f*roofResponse:0,dt*1.6f);
            metal.volume=Mathf.MoveTowards(metal.volume,audible&&cabin?.65f:0,dt*1.6f);
            // The bed starts under the local ambience. Aerial shots and
            // submersion retain only a distant, damped wash.
            float wet=aerial?.014f:player.Underwater?.019f:sheltered?.053f*streetResponse:.181f;
            float fade=1-Mathf.Exp(-Mathf.Min(dt,.075f)*(wet<rain.volume?7.3f:2.8f));
            rain.volume=Mathf.Lerp(rain.volume,wet,fade);
            if(elapsed>=flashAt)Strike(Random.value*6.283f);
            if(elapsed>=thunderAt){
                rumble.clip=rolls[strikeIndex];
                rumble.volume=(aerial?.032f:sheltered?.37f:.59f)*Mathf.Lerp(1,.53f,Mathf.InverseLerp(.4f,3.7f,onset[strikeIndex]));
                rumble.Play();
                thunderAt=float.PositiveInfinity;
            }
            float frame=(elapsed-strikeTime)*29.97f;
            flash=0;
            if(strikeIndex>=0 && frame>=0 && frame<pulses[strikeIndex].Length-1){
                int k=(int)frame;
                var pulse=pulses[strikeIndex];
                flash=Mathf.Lerp(pulse[k],pulse[k+1],frame-k);
            }
            RenderSettings.fogColor=Color.Lerp(new Color(.224f,.274f,.341f),new Color(.56f,.69f,.97f),flash);
            sun.intensity=baseLight+flash*4.2f;

            if(aerial||player.Underwater)return;
            var wind=new Vector3(4+Mathf.Sin(elapsed*1.56f)*2,-21,2);
            bool blockWeather=ValleyQuarter.Live;
            if(blockWeather)eaves.Refresh(eye);
            Color water=new(.71f,.81f,.93f,.53f);
            int count=Mathf.Min(440,Mathf.CeilToInt(dt*(sheltered?1800:4300)*FieldDisplay.Emission));
            for(int i=0;i<count;i++){
                var origin=eye+new Vector3(Random.Range(-12f,9f),Random.Range(4,12f),Random.Range(-11f,10f));
                float life=blockWeather?eaves.Duration(origin,wind,.67f):.67f;
                if(life<=0)continue;
                if(sheltered&&(!blockWeather||cabin)){
                    var landing=origin+wind*((origin.y-eye.y)/21);
                    if((landing-eye).sqrMagnitude<9||Physics.Linecast(landing,origin,player.interactionMask,QueryTriggerInteraction.Ignore))continue;
                }
                Emit(drops,origin,wind,Random.Range(.016f,.037f),life,water);
            }
            if(elapsed<wetTick)return;
            wetTick=elapsed+.035f;
            foreach(var (p,facing) in outlets)if((eye-p).sqrMagnitude<42*42){
                for(int j=0;j<15;j++)Emit(runoff,p,facing*1.4f+Vector3.down*1.7f+Random.insideUnitSphere*.46f,.055f,.24f,water);
                Emit(runoff,p+facing*.21f-Vector3.up*.27f,Random.insideUnitSphere*1.34f+Vector3.up,.041f,.38f,water);
            }
            foreach(var p in hems)if((eye-p).sqrMagnitude<35*35)
                Emit(runoff,p+Random.insideUnitSphere*.055f,Vector3.down*1.6f,.028f,.63f,water);
        }

        sealed class Flotsam {
            internal GameObject node;
            internal float z,lane,roll,speed,trap,expires;
            internal Vector3 pivot;
            internal bool trunk;
        }
        Mesh[] timber;
        void Wave(Vector3 eye){
            timber??=Resources.LoadAll<Mesh>("HwayangSites");
            var rows=map.river;
            float start=Mathf.Clamp(eye.z-34,-rows[^1].z+6,-rows[0].z-60);
            float snag=start+Random.Range(31,53);
            for(int i=0;i<17&&floating.Count<85;i++){
                bool tree=i==0&&timber.Length>0&&forest;
                Mesh mesh=null;Material mat=null;
                if(tree){
                    mesh=System.Array.Find(timber,m=>m.name=="ValleyMesh-77-0");
                    mat=forest.bark;
                }else if(scraps.Count>0){
                    var mf=scraps[Random.Range(0,scraps.Count)];
                    mesh=mf.sharedMesh;mat=mf.GetComponent<MeshRenderer>().sharedMaterial;
                }
                if(!mesh||!mat)continue;
                var node=new GameObject(tree?"Storm broken timber":"River flotsam");
                node.transform.SetParent(player.world.transform,false);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                node.AddComponent<MeshRenderer>().sharedMaterial=mat;
                float size=tree?Random.Range(4.3f,7f):Random.Range(.85f,1.35f);
                node.transform.localScale=Vector3.one*size;
                floating.Add(new Flotsam{node=node,trunk=tree,pivot=(tree?Vector3.up*.36f:mesh.bounds.center)*size,
                    z=start+Random.Range(-4,6),lane=Random.Range(.15f,.84f),roll=Random.value*6,
                    speed=Random.Range(.82f,1.17f),trap=i%3==1?snag+Random.Range(-1.45f,1.45f):99999,expires=elapsed+105});
            }
        }
        void Drift(float dt,Vector3 eye){
            if(elapsed>=nextWave){Wave(eye);nextWave=elapsed+Random.Range(19,31);}
            var rows=map.river;
            for(int k=floating.Count-1;k>=0;k--){
                var it=floating[k];it.z=Mathf.Min(it.trap,it.z+(.67f+map.rise*1.64f)*it.speed*dt);
                if(elapsed>it.expires||it.z> -rows[0].z){
                    Destroy(it.node);floating.RemoveAt(k);continue;
                }
                float ix=Mathf.Clamp((-it.z-rows[0].z)/(rows[1].z-rows[0].z),0,rows.Length-1.001f);
                int j=(int)ix;var a=rows[j];var b=rows[j+1];
                float lane=Mathf.Lerp(it.lane,.91f+.025f*Mathf.Sin(it.roll),Mathf.SmoothStep(0,1,1-(it.trap-it.z)/18));
                var p=new Vector3(Mathf.Lerp(Mathf.Lerp(a.left,b.left,ix-j),Mathf.Lerp(a.right,b.right,ix-j),lane),0,it.z);
                p.y=map.WaterLevel(p)+.038f*Mathf.Sin(elapsed*3+it.roll);
                var q=Quaternion.Euler(0,it.roll*57+elapsed*(it.trunk?6:31),0)*Quaternion.Euler(0,0,(it.trunk?89:0)+Mathf.Sin(elapsed*2+it.roll)*4);
                it.node.transform.SetPositionAndRotation(p-q*it.pivot,q);
            }
        }
        internal void AdvanceFlood(float dt){
            elapsed+=dt;
            map.rise=1.96f*Mathf.SmoothStep(0,1,elapsed/360);
            flowTime+=dt*map.rise*1.35f;
        }
        void LateUpdate(){
            using var frameTimer=new FieldTrace.Measurement("Weather.LateUpdate");
            var mapView=player.StrategicView;
            if(!mapView||!mapView.RunningSession||mapView.MapPaused)return;
            bool aerial=mapView.Active;
            float dt=aerial?Time.unscaledDeltaTime:Time.deltaTime;
            if(dt<=0)return;
            skyTime+=dt*(Storm?5:1.8f);
            var eye=(aerial?mapView.OverviewCamera:player.view).transform.position;
            if(Storm){
                if(!aerial||player.Staging)AdvanceFlood(dt);
                Rain(eye,dt,aerial);
                if(!aerial||player.Staging)Drift(dt,eye);
            }else elapsed+=dt;
            if(!ClearSky&&!aerial)Fog(eye);
            Publish();
        }
    }
}
