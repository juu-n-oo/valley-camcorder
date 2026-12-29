using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed class ValleyWater : MonoBehaviour
    {
        const int Capacity=24;
        const float RippleLife=3.8f;
        static readonly int Ripples=Shader.PropertyToID("_ValleyRipples");
        static readonly int RippleCount=Shader.PropertyToID("_ValleyRippleCount");
        readonly Vector4[] waves=new Vector4[Capacity];
        ValleyManifest map;
        Texture2D riverFlow;
        ValleyMapInteractions effects;
        ValleyAudio audio;
        int count, next;
        internal int Splashes { get; private set; }
        internal int BubbleBursts { get; private set; }

        Camera observer;
        ParticleSystem silt;
        float motes;
        public void Bind(ValleyManifest manifest,ValleyMapInteractions world,ValleyAudio sound,Camera viewer)
        {
            observer=viewer;
            map=manifest;
            effects=world;
            audio=sound;
            Shader.SetGlobalInt(RippleCount,0);
            BuildFlowMap();
            BuildOutcropMap();
            var drop=map.weir;
            Shader.SetGlobalVector("_ValleyDrop",new Vector4(drop.x,drop.skew,drop.toe,drop.crest));
            Shader.SetGlobalFloat("_CreekLower",drop.lower);
        }

        internal static Vector2 StationFlow(ValleyManifest river,int i)
        {
            var banks=river.river;
            var upstream=banks[Mathf.Min(i+1,banks.Length-1)];
            var downstream=banks[Mathf.Max(i-1,0)];
            return new Vector2((downstream.left+downstream.right-upstream.left-upstream.right)*.5f,
                upstream.z-downstream.z).normalized;
        }

        // Static 2 m cells. Offset + radius + elevation lets each water
        // fragment find the nearest outcrop without iterating over the bank.
        const int Cell=2,BankWidth=832,BankHeight=672;
        const float West=-480f,South=-696f;
        Texture2D outcropMap;
        static readonly int StoneMap=Shader.PropertyToID("_CreekStones");
        static readonly int Grid=Shader.PropertyToID("_CreekGrid");
        void BuildOutcropMap(){
            Shader.SetGlobalVector(Grid,Vector4.zero);
            if(map?.riffles?.outcrops==null||map.riffles.outcrops.Count==0)return;
            outcropMap=new Texture2D(BankWidth,BankHeight,TextureFormat.RGBA32,false,true){
                name="Hwayang bank obstructions",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var data=outcropMap.GetRawTextureData<Color32>();
            for(int i=0;i<data.Length;i++)data[i]=default;
            int wet=0,marked=0;
            foreach(var rock in map.riffles.outcrops){
                var p=rock.foot;
                float above=p.y-map.WaterLevel(p);
                if(above<.11f)wet++;
                int x=Mathf.FloorToInt((p.x-West)/Cell),z=Mathf.FloorToInt((p.z-South)/Cell);
                if(x<0||z<0||x>=BankWidth||z>=BankHeight)continue;
                marked++;
                float radius=Mathf.Clamp(.82f*rock.width,.41f,1.78f);
                for(int j=Mathf.Max(z-3,0);j<=Mathf.Min(z+3,BankHeight-1);j++)
                for(int i=Mathf.Max(x-3,0);i<=Mathf.Min(x+3,BankWidth-1);i++){
                    float dx=p.x-West-(i+.5f)*Cell,dz=p.z-South-(j+.5f)*Cell;
                    float ds=dx*dx+dz*dz;
                    if(ds>35)continue;
                    int index=j*BankWidth+i;
                    var old=data[index];
                    if(old.b!=0){
                        float ox=old.r*(12f/255)-6f,oz=old.g*(12f/255)-6f;
                        if(ox*ox+oz*oz<ds)continue;
                    }
                    data[index]=(Color32)new Color(.5f+dx/12,.5f+dz/12,radius*.5f,Mathf.Clamp01((above+.4f)*.5f));
                }
            }
            outcropMap.Apply(false,true);
            Shader.SetGlobalTexture(StoneMap,outcropMap);
            Shader.SetGlobalVector(Grid,new Vector4(West,South,1f/BankWidth,1f/BankHeight));
            Debug.Log($"RIVER LEE probes={marked}/{map.riffles.outcrops.Count} toe={wet} pass={marked==map.riffles.outcrops.Count}");
        }
        void BuildFlowMap()
        {
            var banks=map.river;
            if(banks==null||banks.Length<3)return;
            riverFlow=new Texture2D(banks.Length,1,TextureFormat.RGBA32,false,true){
                name="Hwayang river station directions",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var colors=new Color[banks.Length];
            for(int i=0;i<banks.Length;i++)
            {
                var flow=StationFlow(map,i);
                colors[i]=new Color(flow.x*.5f+.5f,flow.y*.5f+.5f,0,1);
            }
            riverFlow.SetPixels(colors);
            riverFlow.Apply(false,true);
            Shader.SetGlobalTexture("_ValleyRiverFlow",riverFlow);
            Shader.SetGlobalVector("_ValleyRiverStations",new Vector4(banks[0].z,banks[^1].z,banks.Length,0));
        }

        void LateUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("Water.LateUpdate");
            Shader.SetGlobalFloat("_ValleyWaterDetail",ValleyForest.DetailFactor>=1?1:0);
            var camera=observer&&observer.enabled?observer:null;
            var eye=camera?camera.transform.position:Vector3.zero;
            float depth=camera&&map!=null&&map.RiverAbove(eye)?map.WaterLevel(eye)-eye.y:0;
            Shader.SetGlobalFloat("_ValleyImmersion",depth);
            if(depth<.075f)
            {
                if(silt&&silt.particleCount>0)silt.Clear();
                return;
            }
            if(!silt)silt=effects.Particles(eye,"Suspended silt",effects.ParticleMaterial,true,
                1.15f,2.28f,.0021f,.007f,0,0,0,new Color(.77f,.84f,.62f,.26f));
            motes+=Mathf.Min(Time.deltaTime,.1f)*23;
            while(motes>=1)
            {
                motes--;
                var point=eye+camera.transform.forward*1.63f+Random.insideUnitSphere*1.55f;
                if(map.RiverAbove(point+Vector3.up*.08f))
                    silt.Emit(new ParticleSystem.EmitParams {position=point,velocity=new Vector3(.017f,-.021f,.053f)},1);
            }
        }

        ParticleSystem wake,shock;
        ParticleSystem Foam(ref ParticleSystem pool,Vector3 at,string label,int budget){
            if(pool)return pool;
            pool=effects.AtmosphereParticles(at,label,ValleyMapInteractions.ParticleLook.Mist,true,
                .32f,.91f,.02f,.08f,0,0,0,Color.white);
            var main=pool.main;main.maxParticles=budget;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var col=pool.colorOverLifetime;
            var fade=new Gradient();
            fade.SetKeys(new[]{new GradientColorKey(new Color(1.6f,1.8f,1.9f),0),new GradientColorKey(new Color(.74f,.91f,1),1)},
                new[]{new GradientAlphaKey(.97f,0),new GradientAlphaKey(.62f,.36f),new GradientAlphaKey(0,1)});
            col.color=fade;
            return pool;
        }
        internal void Wake(Vector3 start,Vector3 end,bool rocket){
            if(!observer||(observer.transform.position-start).sqrMagnitude>36*36)return;
            float length=Vector3.Distance(start,end);
            if(length<.001f||(!map.RiverAbove(start)&&!map.RiverAbove(end)))return;
            var pool=Foam(ref wake,start,"Submerged projectile foam",2400);
            int n=Mathf.Clamp(Mathf.CeilToInt(length/(rocket?.045f:.017f)),1,480);
            for(int i=0;i<n;i++){
                var p=Vector3.Lerp(start,end,(i+.5f)/n);
                if(!map.RiverAbove(p))continue;
                float width=rocket?.225f:.061f;
                for(int k=0;k<(rocket?3:2);k++){
                    var drift=Random.insideUnitSphere;
                    var offset=drift*width*(k==0?.06f:.44f);
                    float life=Random.Range(.38f,.81f)*(rocket?1.45f:1);
                    var velocity=k==0?Vector3.up*.065f:drift*width*.8f+Vector3.up*Random.Range(.043f,.21f);
                    if(velocity.y>0)life=Mathf.Min(life,(map.WaterLevel(p)-p.y-offset.y)/velocity.y);
                    if(life<.025f)continue;
                    pool.Emit(new ParticleSystem.EmitParams{position=p+offset,velocity=velocity,
                        startSize=width*(k==0?1.4f:Random.Range(.23f,.82f)),startLifetime=life},1);
                }
            }
        }
        internal void Shock(Vector3 p,float radius){
            if(!observer||(observer.transform.position-p).sqrMagnitude>42*42)return;
            var pool=Foam(ref shock,p,"Submerged pressure front",2300);
            float speed=Mathf.Clamp(radius*1.7f,6,13);
            float depth=map.WaterLevel(p)-p.y;
            var axis=(observer.transform.position-p).normalized;
            var right=Vector3.Cross(axis,Mathf.Abs(axis.y)<.98f?Vector3.up:Vector3.forward).normalized;
            var up=Vector3.Cross(right,axis);
            // A translucent shell with a dense grazing edge; clip travel at the free surface.
            for(int i=0;i<920;i++){
                float a=2.399963f*i;
                float y=i<640?1-(i+.5f)/320f:Random.Range(-.043f,.043f);
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Mathf.Sqrt(1-y*y)+Vector3.up*y;
                if(i>=640)dir=(right*Mathf.Cos(a)+up*Mathf.Sin(a)+axis*y).normalized;
                var v=dir*(speed*Random.Range(.97f,1.03f));
                float life=Random.Range(.39f,.68f);
                if(v.y>0)life=Mathf.Min(life,depth/v.y);
                if(life>.02f)pool.Emit(new ParticleSystem.EmitParams{position=p,velocity=v,startLifetime=life,
                    startColor=new Color(.84f,.96f,1,i<640?.13f:.38f),
                    startSize=Random.Range(.12f,.27f)},1);
            }
            for(int i=0;i<72;i++)pool.Emit(new ParticleSystem.EmitParams{position=p,
                velocity=Random.insideUnitSphere*1.8f+Vector3.up*.28f,startLifetime=Mathf.Clamp(depth*.4f,.06f,.94f),
                startColor=new Color(.8f,.94f,1,.18f),startSize=Random.Range(.075f,.28f)},1);
        }

        void OnDestroy()
        {
            Shader.SetGlobalInt(RippleCount,0);
            Shader.SetGlobalFloat("_ValleyImmersion",0);
            if(riverFlow)Destroy(riverFlow);
            if(outcropMap){
                if(Shader.GetGlobalTexture(StoneMap)==outcropMap)Shader.SetGlobalVector(Grid,Vector4.zero);
                Destroy(outcropMap);
            }
        }

        public void Ripple(Vector3 at,float strength)
        {
            int slot;
            if(count<Capacity) slot=count++;
            else
            {
                slot=next;
                // Older light wakes yield to impacts near the same shore.
                bool replaceable=false;
                for(int i=0;i<Capacity;i++)
                {
                    int candidate=(next+i)%Capacity;
                    if(waves[candidate].w>=.52f && Time.time-waves[candidate].z<=RippleLife) continue;
                    slot=candidate;
                    replaceable=true;
                    break;
                }
                if(!replaceable && strength<.52f) return;
                next=(slot+1)%Capacity;
            }
            waves[slot]=new Vector4(at.x,at.z,Time.time,Mathf.Clamp(strength,.05f,1.65f));
            Shader.SetGlobalVectorArray(Ripples,waves);
            Shader.SetGlobalInt(RippleCount,count);
        }

        public bool Crossing(Vector3 from,Vector3 to,out Vector3 at,out float fraction)
        {
            var above=from.y-map.WaterLevel(from);
            var below=to.y-map.WaterLevel(to);
            if(above>=-.002f && below<-.002f)
            {
                fraction=Mathf.Clamp01(above/(above-below));
                at=Vector3.Lerp(from,to,fraction);
                at.y=map.WaterLevel(at);
                return map.RiverAbove(at-Vector3.up*.045f);
            }
            at=default;
            fraction=1;
            return false;
        }

        internal void BlastSplash(Vector3 at)
        {
            const float reach=6.6f;
            var closest=at;
            float distance=reach;
            foreach(var section in map.river)
            {
                if(Mathf.Abs(at.z+section.z)>=distance || section.right-section.left<=.72f) continue;
                var point=new Vector3(Mathf.Clamp(at.x,section.left+.36f,section.right-.36f),at.y,-section.z);
                point.y=map.WaterLevel(point);
                float range=Vector3.Distance(at,point);
                if(range>=distance || !map.RiverAbove(point-Vector3.up*.10f)) continue;
                closest=point;
                distance=range;
            }
            if(distance<reach)
                Splash(closest,closest-at,Mathf.Lerp(1.56f,.79f,distance/reach),"impact");
        }

        public void Splash(Vector3 at,Vector3 direction,float strength,string kind,bool playSound=true)
        {
            at.y=map.WaterLevel(at);
            if(!map.RiverAbove(at-Vector3.up*.075f)) return;
            Splashes++;
            Ripple(at,strength);
            if(playSound)audio.WorldCue("water-"+kind,at,Mathf.Clamp(Mathf.Sqrt(strength),.22f,1.17f));
            var distance=(audio.listener.position-at).sqrMagnitude;
            if(distance>41*41) return;
            var scale=Mathf.Clamp(Mathf.Pow(strength,.66f),.32f,1.52f);
            bool impact=kind=="impact";
            var spawnAt=at+Vector3.up*.052f;
            var spray=effects.AtmosphereParticles(spawnAt,"River spray",ValleyMapInteractions.ParticleLook.Drop,false,
                .36f,1.47f,.004f*scale,.028f*scale,0,0,1,new Color(.74f,.86f,.93f,.87f));
            // Stretch is measured in seconds. Long streaks became opaque paddles
            // when the wading camera passed just behind the crown.
            var streak=spray.GetComponent<ParticleSystemRenderer>();
            streak.velocityScale=impact?.009f:.0055f;
            streak.lengthScale=1.04f;
            streak.maxParticleSize=impact?.026f:.014f;
            var horizontal=Vector3.ProjectOnPlane(direction,Vector3.up).normalized*(impact ? 1.04f : .48f)*scale;
            var lod=(distance<24*24 ? 1 : .48f)*FieldDisplay.Emission;
            int crown=Mathf.RoundToInt((impact ? 42 : 23)*scale*lod);
            int beads=Mathf.RoundToInt((impact ? 27 : 32)*scale*lod);
            float turn=Random.Range(0,Mathf.PI*2);
            for(int i=0;i<crown+beads;i++)
            {
                bool rim=i<crown;
                float angle=turn+(rim ? (i+Random.value)*Mathf.PI*2/crown : Random.Range(0,Mathf.PI*2));
                float lobe=.81f+.19f*Mathf.Sin(angle*7+turn);
                var outward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var kick=scale*(impact ? 1.18f : .62f);
                var radial=kick*(rim ? Random.Range(1.27f,2.16f)*lobe : Random.Range(.69f,3.32f));
                var rise=Mathf.Min(6.2f,kick*(rim ? Random.Range(2.61f,4.39f)*lobe : Random.Range(1.38f,4.43f)));
                float bead=Random.value;
                var size=scale*(rim ? .012f+.016f*bead*bead : .004f+.012f*bead*bead);
                // End each droplet on the water plane, even if its launch speed varies.
                float gravity=Mathf.Max(.1f,-Physics.gravity.y);
                float lifetime=(rise+Mathf.Sqrt(rise*rise+2*gravity*.052f))/gravity;
                spray.Emit(new ParticleSystem.EmitParams
                {
                    position=spawnAt+outward*Random.Range(.025f,rim ? .23f : .17f)*scale,
                    velocity=outward*radial+horizontal+Vector3.up*rise,
                    startSize=size,startLifetime=Mathf.Min(1.47f,lifetime)
                },1);
            }
            if(!impact || distance>25*25) return;
            var mist=effects.AtmosphereParticles(spawnAt,"Water impact mist",ValleyMapInteractions.ParticleLook.Mist,false,
                .28f,.69f,.15f*scale,.42f*scale,0,0,.22f,new Color(.76f,.86f,.93f,.36f));
            for(int i=0;i<18;i++)
            {
                var scatter=Random.insideUnitCircle;
                var spread=new Vector3(scatter.x,0,scatter.y);
                mist.Emit(new ParticleSystem.EmitParams {position=spawnAt+spread*.11f,
                    velocity=spread*scale*1.46f+horizontal*.56f+Vector3.up*Random.Range(.57f,1.93f)*scale},1);
            }
        }

        public void Bubbles(Vector3 at,int amount)
        {
            BubbleBursts++;
            var rise=effects.Particles(at,"Air bubbles",effects.ParticleMaterial,false,
                .34f,1.25f,.018f,.052f,.19f,.62f,-.17f,new Color(.57f,.82f,.86f,.58f));
            for(int i=0;i<amount;i++)
            {
                var start=at+Random.insideUnitSphere*.12f;
                rise.Emit(new ParticleSystem.EmitParams
                {
                    position=start,
                    velocity=Vector3.up*Random.Range(.21f,.56f)+Random.insideUnitSphere*.11f
                },1);
            }
        }

    }
}
