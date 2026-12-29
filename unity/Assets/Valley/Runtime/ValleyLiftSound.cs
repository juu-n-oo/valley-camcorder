using System;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyLift
    {
        // Mechanism-only foley. No recorded speech, melodic cue or per-car
        // clip copies. Periodic layers use integral cycles for a clean loop.
        enum Noise { Motor, Ballast, Roller, Bell, Bolt, Key }
        static readonly AudioClip[] tones=new AudioClip[6];
        static AudioClip Foley(Noise effect)
        {
            if(tones[(int)effect])return tones[(int)effect];
            const int rate=24000;
            int count=effect switch {Noise.Bell=>30480,Noise.Bolt=>8400,Noise.Key=>2688,_=>rate};
            var wave=new float[count];
            var generator=new System.Random(313+(int)effect);
            float low=0;
            for(int i=0;i<count;i++){
                double t=i/(double)rate;
                double phase=t*2*Math.PI;
                double noise=generator.NextDouble()*2-1;
                low+=.24f*((float)noise-low);
                double sample=effect switch {
                    Noise.Motor => .32*Math.Sin(61*phase+.27*Math.Sin(7*phase))+
                        .15*Math.Sin(121*phase)+.097*Math.Sin(239*phase)+
                        .064*Math.Sin(613*phase+.53*Math.Sin(4*phase)),
                    Noise.Ballast => .183*Math.Sin(120*phase)+.064*Math.Sin(240*phase)+
                        .037*Math.Sin(360*phase)+.02*Math.Sin(482*phase),
                    Noise.Roller => .142*Math.Sin(89*phase+.46*Math.Sin(11*phase))+
                        .048*Math.Sin(347*phase)+low*.74*Math.Sin(.5*phase)*Math.Sin(.5*phase),
                    Noise.Bell => .32*Math.Sin(937*phase)*Math.Exp(-4.8*t)+
                        .136*Math.Sin(1481*phase)*Math.Exp(-6*t)+.073*Math.Sin(2439*phase)*Math.Exp(-12*t)+
                        .12*noise*Math.Exp(-126*t),
                    Noise.Bolt => (.31*Math.Sin(93*phase)+.31*low)*Math.Exp(-22*t)+
                        (.17*Math.Sin(443*phase)+.16*noise)*Math.Exp(-56*Math.Abs(t-.058)),
                    _=> (.36*noise+.26*Math.Sin(1194*phase))*Math.Exp(-85*t)+
                        (.18*noise+.12*Math.Sin(773*phase))*Math.Exp(-109*Math.Abs(t-.061))
                };
                wave[i]=(float)sample;
            }
            var clip=AudioClip.Create("Lift "+effect,count,1,rate,false);
            clip.SetData(wave,0);
            tones[(int)effect]=clip;
            return clip;
        }
        static void DisposeSounds(){
            for(int i=0;i<tones.Length;i++){
                if(tones[i])Destroy(tones[i]);
                tones[i]=null;
            }
        }
        sealed class Voice
        {
            internal readonly AudioSource source;
            internal readonly AudioLowPassFilter screen;
            internal Voice(Transform t,float range,AudioClip loop=null)
            {
                source=t.gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.priority=132;
                source.dopplerLevel=0;
                ValleyAudio.Space(source,range);
                screen=t.gameObject.AddComponent<AudioLowPassFilter>();
                screen.lowpassResonanceQ=1;
                if(loop){
                    source.clip=loop;
                    source.loop=true;
                    source.volume=0;
                }
            }
            internal void Follow(float level,float pitch,float lowpass,float dt)
            {
                if(!source)return;
                if(level<=.0005f&&!source.isPlaying)return;
                float v=Mathf.MoveTowards(source.volume,level,dt*1.88f);
                source.volume=v;
                source.pitch=pitch;
                if(Mathf.Abs(screen.cutoffFrequency-lowpass)>54)screen.cutoffFrequency=lowpass;
                if(level>.0005f&&!source.isPlaying)source.Play();
                else if(v<=.0005f&&source.isPlaying)source.Stop();
            }
            internal void Stop(){
                if(source){source.Stop();source.volume=source.loop?0:1;}
            }
        }

        Voice drive,rollers,hum,strike,keys;
        static Voice Emitter(Transform target,Vector3 p,float range,Noise noise)=>
            new(Child(target,noise.ToString(),p),range,Foley(noise));
        void StopSounds(){
            drive?.Stop();rollers?.Stop();hum?.Stop();strike?.Stop();keys?.Stop();
        }
        // A closed steel door, a slab above or below, and a wall to the
        // side each attenuate the voices at their own world positions.
        static float Transfer(Vector3 p,float y,float open,out float cutoff)
        {
            float throughFloor=Mathf.Clamp01((Mathf.Abs(p.y-y-1.37f)-1.29f)/1.39f);
            float behind=Mathf.Clamp01(Mathf.Max(Mathf.Abs(p.x)-1.1f,-p.z-2.44f)*2.5f);
            float closed=Mathf.SmoothStep(0,1,Mathf.Clamp01((p.z+.385f)/.44f))*(1-open);
            float factor=(1-.87f*throughFloor)*(1-.79f*behind)*(1-.57f*closed);
            cutoff=Mathf.Lerp(740,15950,factor*factor);
            return factor;
        }
        void Click(Vector3 hit)
        {
            if(!driver||!driver.sound)return;
            Vector3 listener=driver.sound.Ear;
            if((listener-hit).sqrMagnitude>7*7)return;
            keys??=new Voice(Child(transform,"Key click"),7);
            keys.source.transform.position=hit;
            float level=Mathf.Abs(listener.y-hit.y)<1.46f?1:.14f;
            keys.screen.cutoffFrequency=level>.5f?16700:1050;
            keys.source.PlayOneShot(Foley(Noise.Key),.39f*level);
        }
        void SoundEdge(LiftDispatch.Phase before)
        {
            if(!driver||!driver.sound)return;
            bool ding=run.State==LiftDispatch.Phase.Opening&&before!=LiftDispatch.Phase.Closing;
            bool latched=run.State==LiftDispatch.Phase.Parked;
            if(!ding&&!latched)return;
            if((driver.sound.Ear-(cabin.position+Vector3.up*1.82f)).sqrMagnitude>17*17)return;
            strike??=new Voice(Child(cabin,"Gong",new(0,2.055f,-.432f)),17);
            strike.source.PlayOneShot(Foley(ding?Noise.Bell:Noise.Bolt),ding?.41f:.49f);
        }
        void Mix(Vector3 ear,float dt)
        {
            if(dt<=0)return;
            float z=ear.z+1.12f,y=ear.y-Height-1.34f;
            float square=ear.x*ear.x+y*y+z*z;
            if(square>18*18){
                if(drive!=null&&drive.source.isPlaying)drive.Stop();
                if(rollers!=null&&rollers.source.isPlaying)rollers.Stop();
                if(hum!=null&&hum.source.isPlaying)hum.Stop();
                return;
            }
            float casing=Transfer(ear,Height,Door,out float filter);
            float speed=Mathf.Abs(run.Velocity)/LiftDispatch.Speed;
            if(speed>0)drive??=Emitter(cabin,new(0,2.17f,-1.78f),17,Noise.Motor);
            drive?.Follow(speed>0?(.089f+.252f*speed)*casing:0,.719f+.43f*speed,filter,dt);
            bool movingGate=run.State==LiftDispatch.Phase.Closing||run.State==LiftDispatch.Phase.Opening;
            if(movingGate)rollers??=Emitter(cabin,new(0,2.07f,-.274f),11,Noise.Roller);
            float sweep=Mathf.Sqrt(Mathf.Max(0,Door*(1-Door)))*2;
            rollers?.Follow(movingGate?(.094f+.291f*sweep)*casing:0,.82f+.19f*sweep,filter,dt);
            if(square<5*5)hum??=Emitter(cabin,new(0,2.115f,-1.236f),5,Noise.Ballast);
            hum?.Follow(square<5*5?.13f*casing:0,1,filter,dt);
            if(strike!=null&&strike.source.isPlaying){
                strike.source.volume=casing;
                strike.screen.cutoffFrequency=filter;
            }
        }
    }
}
