using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleySummerAmbience : MonoBehaviour
    {
        [SerializeField, Range(0,1)] float insects=.25f,wind=.13f;
        [SerializeField] Vector3 windDirection=new Vector3(.86f,0,.5f);
        internal Vector3 LocalBreeze {get;private set;}
        sealed class Canopy
        {
            public AudioSource source;
            public float next;
            public int previous=-1;
        }

        readonly List<Canopy> canopies=new();
        ValleyPlayer player;
        AudioSource breeze;
        AudioClip breezeClip;
        AudioClip[] calls;
        float[] gain;
        int lastCall=-1;
        internal bool HasCall(string title)=>calls!=null&&Array.Exists(calls,clip=>clip&&clip.name==title);
        internal int RecordedCicadaCount=>calls?.Length??0;
        float nextShelterCheck,shelter=1;

        internal void Bind(ValleyPlayer owner)
        {
            player=owner;
            var trees=player.world.Map.forestTrees;
            if(trees==null||trees.Length==0)return;
            calls=Resources.LoadAll<AudioClip>("HwayangCicadas");
            breezeClip=BuildWindClip(340);
            breeze=AddSource("Summer wind",transform.position,false);
            breeze.clip=breezeClip;breeze.loop=true;breeze.volume=0;breeze.Play();
            if(calls.Length==0)return;
            // The July recording has ~13 dB more 3-7 kHz energy than Heron.
            // Keep the calls at similar apparent levels as nearby crowns alternate.
            gain=new float[calls.Length];
            for(int i=0;i<calls.Length;i++)gain[i]=calls[i].name=="JulyChorus"?.214f:.84f;
            var occupied=new HashSet<Vector2Int>();
            var origin=ValleyManifest.Point(player.world.Map.spawn);
            // One call site per occupied woodland cell. The source follows the actual trunk position.
            foreach(var tree in trees)
            {
                var at=new Vector3(tree.x,tree.y+Mathf.Min(6,tree.height*.62f),-tree.z);
                if(Mathf.Abs(at.x-origin.x)>300||Mathf.Abs(at.z-origin.z)>660)continue;
                var cell=new Vector2Int(Mathf.FloorToInt(at.x/65),Mathf.FloorToInt(at.z/65));
                if(tree.height<3||!occupied.Add(cell))continue;
                var source=AddSource("Cicadas in canopy",at,true);
                canopies.Add(new Canopy{source=source,next=Time.unscaledTime+UnityEngine.Random.Range(1,10)});
            }
        }

        AudioSource AddSource(string title,Vector3 at,bool spatial)
        {
            var node=new GameObject(title);node.transform.SetParent(transform,false);node.transform.position=at;
            var source=node.AddComponent<AudioSource>();
            source.playOnAwake=false;source.volume=0;
            source.spatialBlend=spatial?1:0;
            source.dopplerLevel=0;
            source.rolloffMode=AudioRolloffMode.Linear;
            if(spatial)ValleyAudio.Space(source,57);
            source.priority=spatial?185:180;
            return source;
        }

        void Update()
        {
            using var entryAudit=ValleyEntryReview.Measure(7);
            using var frameTimer=new FieldTrace.Measurement("SummerAmbience.Update");
            if(!player||!breeze||AudioListener.pause)return;
            bool overhead=ValleyAudio.OnAir;
            var listener=overhead?player.StrategicView.OverviewCamera.transform.position:player.view.transform.position;
            float now=Time.unscaledTime;
            if(now>=nextShelterCheck)
            {
                nextShelterCheck=now+.35f;
                shelter=!overhead&&Physics.Raycast(listener,Vector3.up,7,player.interactionMask,QueryTriggerInteraction.Ignore)?.29f:1;
                if(player.sound)player.sound.ListenerSheltered=shelter<1;
            }
            float height=Mathf.InverseLerp(4,58,listener.y);
            float gust=.80f+.20f*Mathf.Sin(now*.53f+Mathf.Sin(now*.27f));
            LocalBreeze=Quaternion.Euler(0,25*Mathf.Sin(now*.31f),0)*windDirection.normalized*(gust*shelter*(ValleyWeather.Storm?4.8f:1.22f));
            ValleyClothEdge.Weather(listener,LocalBreeze);
            breeze.volume=Mathf.MoveTowards(breeze.volume,wind*shelter*gust*Mathf.Lerp(.46f,.12f,height)*(ValleyWeather.Storm?3:1),Time.unscaledDeltaTime*.25f);
            foreach(var canopy in canopies)
            {
                var source=canopy.source;
                bool nearby=ValleyWeather.ClearSky&&(source.transform.position-listener).sqrMagnitude<source.maxDistance*source.maxDistance;
                // Fade into the next recording rather than starting at the
                // previous one's final gain after a silent interval.
                float level=nearby&&source.isPlaying?insects*shelter:0;
                source.volume=Mathf.MoveTowards(source.volume,level,Time.unscaledDeltaTime*.42f);
                if(!nearby||now<canopy.next||source.isPlaying)continue;
                source.pitch=UnityEngine.Random.Range(.984f,1.016f);
                int choice=UnityEngine.Random.Range(0,calls.Length);
                for(int attempt=1;attempt<calls.Length&&(choice==lastCall||choice==canopy.previous);attempt++)
                    choice=(choice+1)%calls.Length;
                lastCall=canopy.previous=choice;
                source.volume=0;source.PlayOneShot(calls[choice],gain[choice]);
                canopy.next=now+calls[choice].length/source.pitch+UnityEngine.Random.Range(.64f,2.8f);
            }
        }

        static AudioClip BuildWindClip(int seed)
        {
            const int rate=24000;
            var samples=new float[11*rate];
            var random=new System.Random(seed);
            float slow=0,quick=0;
            for(int i=0;i<samples.Length;i++)
            {
                float seconds=i/(float)rate;
                float t=i/(float)(samples.Length-1);
                float noise=(float)random.NextDouble()*2-1;
                slow=Mathf.Lerp(slow,noise,.017f);
                quick=Mathf.Lerp(quick,noise,.5f);
                samples[i]=(slow*.88f+(quick-slow)*.18f)*
                    Mathf.Min(1,Mathf.Min(t,1-t)*26)*(.68f+.32f*Mathf.Sin(seconds*.78f))*.7f;
            }
            var audio=AudioClip.Create("Synthesized canopy wind",samples.Length,1,rate,false);
            audio.SetData(samples,0);
            return audio;
        }

        void OnDestroy()
        {
            if(breezeClip)Destroy(breezeClip);
        }
    }
}
