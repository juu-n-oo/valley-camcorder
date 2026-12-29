using System;
using UnityEngine;

namespace ValleyCamcorder
{
    // A single guard after world space panning. A sharp water main break
    // can coincide with porcelain, debris and an explosion in the same
    // sample. Preserve dynamics, direction and the existing volume slider.
    [DisallowMultipleComponent, RequireComponent(typeof(AudioListener))]
    public sealed class ValleyPeakGuard : MonoBehaviour
    {
        const float Knee=.78f;
        const float Headroom=.18f;
        float gain=1, recovery=.0008f;
        int hang, hold=192;
        internal volatile float highest;
        internal volatile int overloads;

        void OnEnable(){
            SetRate();
            AudioSettings.OnAudioConfigurationChanged+=RateChanged;
        }
        void OnDisable(){AudioSettings.OnAudioConfigurationChanged-=RateChanged;}
        void RateChanged(bool deviceChanged)=>SetRate();
        void SetRate(){
            int rate=Math.Max(8000,AudioSettings.outputSampleRate);
            hold=rate/250;
            recovery=1f-(float)Math.Exp(-1/(rate*.026));
        }

        void OnAudioFilterRead(float[] buffer,int channels){
            if(channels<1)return;
            // No lookahead, allocation, callbacks or Unity API on this thread.
            // Share the envelope, *not* the samples, across all channels.
            int length=buffer.Length-channels;
            float scale=gain, release=recovery, max=0;
            int left=hang, keep=hold, over=0;
            for(int i=0;i<=length;i+=channels){
                float peak=0;
                for(int c=0;c<channels;c++){
                    float m=Math.Abs(buffer[i+c]);
                    if(m>peak){
                        if(float.IsInfinity(m))buffer[i+c]=0;
                        else peak=m;
                    }else if(float.IsNaN(m))buffer[i+c]=0;
                }
                if(peak>max)max=peak;
                if(peak>1)over++;
                if(left>0)left--;
                else if(scale<1)scale=scale>.9999f?1:scale+(1-scale)*release;
                if(peak>Knee){
                    float x=peak-Knee;
                    float target=(Knee+Headroom*x/(Headroom+x))/peak;
                    if(target<scale){scale=target;left=keep;}
                }
                if(scale<1)for(int c=0;c<channels;c++)buffer[i+c]*=scale;
            }
            hang=left;gain=scale;
            if(max>highest)highest=max;
            overloads+=over;
        }
    }
}
