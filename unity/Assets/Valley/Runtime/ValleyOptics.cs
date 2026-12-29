using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        static readonly string[] opticalRows={"EYE ADAPTATION","CONTACT SHADE","BLOOM","LENS FLARE",
            "SUN SHAFTS","HEAT HAZE","COLOUR GRADE","EDGE SHADE","FILM GRAIN"};
        const int eyeAdapt=1,shade=2,glow=4,flare=8,shafts=16,heat=32,gradeColour=64,edgeShade=128,grain=256;
        const int naturalOptics=eyeAdapt|shade|glow|flare|shafts|gradeColour;
        int customOptics=naturalOptics,volumeState=-1;
        int Optics=>graphicsPreset==custom?customOptics:graphicsPreset==3?naturalOptics|heat:naturalOptics;
        bool HasOptics(int flag)=>FieldDisplay.Finish>=2&&(Optics&flag)!=0;
        internal bool AllowShafts=>HasOptics(shafts);
        internal bool AllowFlare=>HasOptics(flare);
        Volume tapeVolume;
        FilmGrain tapeGrain;
        Vignette tapeVignette;
        Bloom tapeBloom;
        ColorAdjustments tapeGrade;
        float initialGrain,initialVignette,initialBloom,initialVolume;
        void LocateOptics(){
            foreach(var volume in FindObjectsByType<Volume>()){
                if(!volume.isGlobal||!volume.sharedProfile||volume.sharedProfile.name!="Tape color")continue;
                // Read and change only the runtime instance. Do not dirty the
                // authored profile, unrelated weather volumes or preview assets.
                tapeVolume=volume;
                var profile=volume.profile;
                initialVolume=volume.weight;
                if(profile.TryGet(out tapeGrain))initialGrain=tapeGrain.intensity.value;
                if(profile.TryGet(out tapeVignette))initialVignette=tapeVignette.intensity.value;
                if(profile.TryGet(out tapeBloom))initialBloom=tapeBloom.intensity.value;
                profile.TryGet(out tapeGrade);
                volumeState=-1;
                break;
            }
        }
        void TuneOptics(bool original=false){
            bool menu=original||!player||player.Paused;
            int state=menu?0:(1+Optics)*8+FieldDisplay.Finish;
            if(volumeState==state)return;
            volumeState=state;
            Shader.SetGlobalVector("_ValleyOptics",new Vector4(HasOptics(shade)?1:0,
                HasOptics(glow)?1:0,HasOptics(heat)?1:0,0));
            if(!tapeVolume)return;
            tapeVolume.weight=menu?initialVolume:FieldDisplay.Finish>=2?1:0;
            if(tapeGrain)tapeGrain.intensity.value=menu?initialGrain:HasOptics(grain)?.097f:0;
            if(tapeVignette)tapeVignette.intensity.value=menu?initialVignette:HasOptics(edgeShade)?.084f:0;
            if(tapeBloom)tapeBloom.intensity.value=menu?initialBloom:HasOptics(glow)?.068f:0;
            if(tapeGrade)tapeGrade.active=menu||HasOptics(gradeColour);
        }
        void ShowOptics(){
            Fill(new Rect(46,134,868,488),new Color(.01f,.06f,.19f,.9f));
            Caption(new Rect(68,142,824,46),"FIELD CAMERA",25,mint);
            for(int i=0;i<opticalRows.Length;i++){
                int bit=1<<i;
                bool selected=(Optics&bit)!=0;
                var r=new Rect(90+(i/5)*402,205+72*(i%5),378,53);
                var status=new Rect(r.x+292,r.y,86,r.height);
                bool hover=r.Contains(Event.current.mousePosition);
                Fill(status,hover?cursor:selected?mint:tapeBlue);
                Caption(status,selected?"ON":"OFF",20,selected||hover?black:paper,false);
                Caption(new Rect(r.x,r.y,281,r.height),opticalRows[i],22,hover?cursor:paper);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)){
                    customOptics=Optics^bit;
                    int finish=(int)FieldDisplay.Channel.Finish;
                    currentDisplay[finish]=Mathf.Max(2,currentDisplay[finish]);
                    currentDisplay.CopyTo(savedDisplay,0);
                    graphicsPreset=custom;
                    ApplyGraphicsPreset();
                }
            }
            Fill(new Rect(89,564,779,2),mint);
            Caption(new Rect(72,571,816,42),FieldDisplay.Finish>=2?"SCOPE AND HUD STAY SHARP":"ADJUSTING A SWITCH ENABLES NATURAL POST",18,paper);
        }
    }
}
