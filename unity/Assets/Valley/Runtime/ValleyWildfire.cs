using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        sealed class FireFront
        {
            internal Vector3 root;
            internal float height, started, nextSpread;
            internal int tree, depth, children;
        }

        readonly List<FireFront> fronts=new();
        readonly HashSet<int> ignited=new();
        ValleyForest forest;
        ParticleSystem crowns, plume;
        float nextPuff,fireClock,nextSpreadTick;
        bool effectsPaused;
        internal int ForestBurns=>ignited.Count;
        internal int SmokeCount=>plume?plume.particleCount:0;

        void StartWildfire(Vector3 at)
        {
            if(!forest)forest=FindAnyObjectByType<ValleyForest>();
            if(!forest)return;
            if(!crowns)
            {
                // Two shared world-space systems serve all ignition sites.
                crowns=AtmosphereParticles(at,"Forest flames",ParticleLook.Flame,true,
                    .6f,1.1f,1,3,0,0,0,Color.white);
                plume=AtmosphereParticles(at,"Forest convection",ParticleLook.Smoke,true,
                    9,15,6,14,0,0,0,Color.white);
                foreach(var ps in new[]{crowns,plume})
                {
                    var main=ps.main;
                    main.maxParticles=ps==crowns?900:480;
                    main.useUnscaledTime=true;
                    main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                    var shape=ps.shape;
                    shape.enabled=false;
                }
                var noise=plume.noise;
                noise.enabled=true;
                noise.strength=1.5f;
                noise.frequency=.19f;
                noise.scrollSpeed=.35f;
                noise.quality=ParticleSystemNoiseQuality.Medium;
            }
            fronts.Add(new FireFront{root=at,height=5,tree=-1,started=fireClock,nextSpread=fireClock+1.2f});
        }

        void UpdateWildfire()
        {
            if(!crowns)return;
            var map=player.StrategicView;
            bool aerial=map&&map.Active;
            bool paused=aerial?map.MapPaused:Time.timeScale==0;
            if(paused!=effectsPaused)
            {
                effectsPaused=paused;
                if(paused){crowns.Pause();plume.Pause();}
                else {crowns.Play();plume.Play();}
            }
            if(paused||fronts.Count==0)return;
            fireClock+=aerial?Time.unscaledDeltaTime:Time.deltaTime;
            float now=fireClock;
            if(now<nextSpreadTick)return;
            nextSpreadTick=now+.13f;
            bool puff=now>=nextPuff;
            if(puff)nextPuff=now+.65f;
            int budget=4;
            for(int i=fronts.Count-1;i>=0;i--)
            {
                var f=fronts[i];
                float age=now-f.started;
                if(age>(ValleyWeather.Storm?3:36))
                {
                    if(!ValleyWeather.Storm&&f.tree>=0)forest.StripCrown(f.tree);
                    fronts.RemoveAt(i);
                    continue;
                }
                if(!ValleyWeather.Storm&&budget>0&&now>=f.nextSpread&&f.depth<10&&fronts.Count<84)
                {
                    budget--;
                    SpreadFront(f,now);
                }
                if(!aerial&&f.tree>=0&&Time.time>=nextFireDamage&&(player.transform.position-f.root).sqrMagnitude<2.25f)
                {
                    player.FireDamage(6);
                    nextFireDamage=Time.time+.65f;
                }
                float lift=f.height*Mathf.SmoothStep(0,1,age/6);
                float scale=Mathf.Clamp(f.height*.42f,2.4f,5.8f)*Mathf.Clamp01((37-age)/6);
                var top=f.root+Vector3.up*lift;
                EmitFire(crowns,top+Random.insideUnitSphere*scale*.24f,
                    Vector3.up*Random.Range(2f,4f),scale,1.05f,Color.white);
                if(f.tree>=0&&age<24)
                    EmitFire(crowns,f.root+Vector3.up*Random.Range(.1f,lift+.2f),Vector3.up*2,1.6f,.75f,Color.white);
                if(puff&&(f.tree<0||f.tree%5==0||f.depth==1))
                {
                    float shade=Random.Range(.065f,.18f);
                    EmitFire(plume,top+Random.insideUnitSphere*1.5f,
                        new Vector3(Random.Range(1.2f,3.3f),Random.Range(4f,6.5f),Random.Range(.6f,2.1f)),
                        Random.Range(13f,22f),Random.Range(9f,14f),new Color(shade,shade,shade,.89f));
                }
            }
        }

        static void EmitFire(ParticleSystem ps,Vector3 p,Vector3 v,float size,float life,Color color)
        {
            ps.Emit(new ParticleSystem.EmitParams{position=p,velocity=v,startSize=size,
                startLifetime=life,startColor=color},1);
        }

        void SpreadFront(FireFront f,float now)
        {
            f.nextSpread=float.PositiveInfinity;
            int nearest=forest.NextFuel(f.root,f.tree<0?32:9,ignited,out var at,out float height);
            if(nearest>=0&&!player.world.Map.RiverAbove(at)&&
                !player.world.Map.RiverAbove(Vector3.Lerp(f.root,at,.5f)))
            {
                ignited.Add(nearest);
                float delay=Random.Range(3.3f,6.7f);
                fronts.Add(new FireFront{root=at,height=height,tree=nearest,depth=f.depth+1,
                    started=now,nextSpread=now+delay});
                if(++f.children<(f.tree<0?4:2))f.nextSpread=fireClock+delay*.64f;
            }
            // Heat can also reach another building from the forest edge.
            if(f.tree<0||f.children>1)return;
            int count=0;
            foreach(var part in timberPanels)
            {
                if(!part||!IsTimber(part)||part.Broken||part.Burning||queuedFires.Contains(part))continue;
                if((part.transform.position-f.root).sqrMagnitude>8*8)continue;
                QueueFire(part,.65f,0);
                if(++count==2)break;
            }
        }
    }
}
