using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Only --match-review --summit-pictures --front-review --front-reel.
        // Run the live sequence twice. The first pass can take as long as
        // necessary to read the actual frames without speeding up the waves.
        // The second runs on the test listener's audio clock, at the identical
        // fixed ticks and camera positions. No capture from other applications.
        internal static IEnumerator HorizonReel(Camera lens,ValleyFarFront range,ValleyAudio ear)
        {
            const int hz=24,seconds=23,seed=83769;
            string folder=BattleRules.Param("--index-review");
            if(!Directory.Exists(folder)||!lens.TryGetComponent<AudioListener>(out var listener)||
                !listener.isActiveAndEnabled||AudioListener.pause||!ear)
                throw new InvalidOperationException("No active panorama session");
            var eof=new WaitForEndOfFrame();
            var queue=new Queue<BattlePicture>();
            var centre=range.transform.position;
            void Shot(float t){
                Vector3 pivot,aim;
                float fov;
                if(t<5.25f){
                    // Follow the forest line towards the town.
                    float q=t/5.25f;
                    pivot=new Vector3(78+q*12,146,47+q*12);
                    aim=Vector3.Lerp(new Vector3(1811,18,-485),new Vector3(1930,7,-136),q);
                    fov=20;
                }else if(t<15){
                    float q=Mathf.SmoothStep(0,1,Mathf.InverseLerp(7.2f,12.4f,t));
                    pivot=new Vector3(90,146,59+(t-5.25f)*3);
                    aim=Vector3.Lerp(new Vector3(2057,103,551),new Vector3(1960,454,525),q);
                    fov=Mathf.Lerp(25,21,q);
                }else{
                    float q=(t-15)/8;
                    pivot=new Vector3(-76,123,-6+q*19);
                    aim=Vector3.Lerp(new Vector3(-3869,-185,1037),new Vector3(-3869,-34,867),q);
                    fov=14+9*Mathf.SmoothStep(0,1,q);
                }
                lens.fieldOfView=fov;
                lens.transform.SetPositionAndRotation(centre+pivot,Quaternion.LookRotation(aim-pivot));
            }
            void CheckFrame(){
                if(!queue.Dequeue().Validate())throw new InvalidOperationException("Panorama frame missing");
            }
            ValleyMixTap recorder=null;
            try{
                Shot(0);
                for(int i=0;i<6;i++)yield return eof;
                range.Begin(null,seed);
                for(int i=0;i<seconds*hz;i++){
                    while(queue.Count>0&&queue.Peek().Done)CheckFrame();
                    while(queue.Count>=4){
                        yield return eof;
                        if(queue.Peek().Done)CheckFrame();
                    }
                    float stamp=i/(float)hz;
                    Shot(stamp);
                    range.Advance(stamp);
                    yield return eof;
                    queue.Enqueue(new BattlePicture(folder,"Sky-"+i.ToString("D4")));
                }
                while(queue.Count>0){
                    if(queue.Peek().Done)CheckFrame();
                    else yield return eof;
                }
                int launches=range.Launches,bursts=range.Breaks;
                range.Stop();
                Shot(0);
                recorder=lens.gameObject.AddComponent<ValleyMixTap>();
                range.Begin(ear,seed);
                for(int i=0;i<6;i++)yield return eof;
                recorder.StartTap(seconds+1);
                var timeout=Time.realtimeSinceStartupAsDouble+seconds+5;
                int tick=0;
                while(recorder.Seconds<seconds&&Time.realtimeSinceStartupAsDouble<timeout){
                    int sample=Math.Min(seconds*hz-1,(int)(recorder.Seconds*hz));
                    while(tick<=sample){
                        float stamp=tick++/(float)hz;
                        Shot(stamp);
                        range.Advance(stamp);
                    }
                    yield return eof;
                }
                recorder.Flush(Path.Combine(folder,"Horizon.wav"));
                bool ok=recorder.HasSignal()&&recorder.Seconds>=seconds&&range.Heard>=10&&
                    launches==range.Launches&&bursts==range.Breaks&&bursts==launches&&launches>=4&&range.Overload==0;
                Debug.Log($"HORIZON reel pass={ok} fps={hz} frames={seconds*hz} audio={recorder.Seconds:F3} heard={range.Heard} launched={launches} burst={bursts}");
                if(!ok)throw new InvalidOperationException("Panorama playback mismatch");
            }finally{
                range.Stop();
                if(recorder)Destroy(recorder);
            }
        }
    }
}
