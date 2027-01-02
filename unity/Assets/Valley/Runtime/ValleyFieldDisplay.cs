using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    // A single runtime quality contract for both maps. Visual distance must
    // never change hit detection, route cost, weather or an actor's line of sight.
    internal static class FieldDisplay
    {
        internal enum Channel { Texture,Model,Ground,Plants,Shadow,Reach,Glass,Water,Sky,Mist,Fx,Finish,AA,Scale,Range,Count }
        internal const int Count=(int)Channel.Count;
        static readonly int[] active=new int[Count];
        static readonly float[] mirrorInterval={1.9f,1.34f,1,.77f};
        static readonly float[] emission={.58f,.78f,1,1.18f};
        static readonly float[] objectRange={.67f,.84f,1,1.16f};
        static readonly int[] road={24,32,40,56},bath={18,27,36,48};
        internal static int PaneSize=>road[active[(int)Channel.Glass]];
        internal static int MirrorSize=>bath[active[(int)Channel.Glass]];
        internal static float GlassDelay=>mirrorInterval[active[(int)Channel.Glass]];
        internal static float Emission=>emission[active[(int)Channel.Fx]];
        internal static int Mist=>(active[(int)Channel.Mist]+2)*3;
        internal static float Range=>objectRange[active[(int)Channel.Range]];
        // The farthest perimeter corners are about 76 km away from the
        // cockpit. Keep clipping beyond the curved skirt in every direction.
        internal static float ViewDistance(float ordinary)=>ValleyQuarter.Live||ValleyCitadel.Live?Mathf.Max(80000,ordinary):ordinary;
        internal static int Finish=>active[(int)Channel.Finish];
        internal static int Sky=>active[(int)Channel.Sky];
        internal static float GroundReach=>objectRange[active[(int)Channel.Ground]];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset(){
            System.Array.Fill(active,2);
            Push();
        }
        internal static void Commit(int[] data){
            for(int i=0;i<Count;i++)active[i]=Mathf.Clamp(data[i],0,3);
            Push();
        }
        static void Push(){
            Shader.SetGlobalVector("_ValleyQuality",new Vector4(active[(int)Channel.Ground],active[(int)Channel.Water],Sky,active[(int)Channel.Mist]));
            Shader.SetGlobalVector("_ValleyFinish",new Vector4(Finish,1,0,0));
        }
    }

    public sealed partial class ValleyTape
    {
        static readonly string[] displayNames={"TEXTURES","MODELS","TERRAIN","VEGETATION","SHADOWS","SHADOW RANGE","REFLECTIONS","WATER",
            "ATMOSPHERE","MIST","PARTICLES","POST EFFECTS","EDGE AA","RESOLUTION","DRAW DISTANCE"};
        static readonly string[] aaNames={"OFF","FXAA","SMAA M","SMAA H"};
        static readonly string[] cameraNames={"OFF","TONE","NATURAL","FULL"};
        static readonly string[] GraphicsLabels={"LOW","MEDIUM","HIGH","ULTRA","CUSTOM"};
        const int custom=4;
        readonly int[] currentDisplay=new int[FieldDisplay.Count],savedDisplay=new int[FieldDisplay.Count];
        int baseMip;
        AntialiasingMode baseAA;
        AntialiasingQuality baseAALevel;
        LightShadows baseLightShadows;
        float baseFar;
        internal void FitViewDistance(){
            if(view&&baseFar>0)view.farClipPlane=FieldDisplay.ViewDistance(baseFar*FieldDisplay.Range);
        }
        float exposure=1,targetExposure=1,lightAt;
        static readonly Vector3[] skySamples={Vector3.up,new Vector3(.43f,.89f,.19f).normalized,
            new Vector3(-.16f,.86f,-.52f).normalized,new Vector3(-.59f,.76f,.28f).normalized};
        int Display(FieldDisplay.Channel id)=>currentDisplay[(int)id];
        static string Pack(int[] items){
            var values=new char[items.Length];
            for(int i=0;i<items.Length;i++)values[i]=(char)('0'+Mathf.Clamp(items[i],0,3));
            return new string(values);
        }
        static bool Unpack(string values,int[] output){
            if(values==null||values.Length!=output.Length)return false;
            for(int i=0;i<values.Length;i++)if(values[i]<'0'||values[i]>'3')return false;
            for(int i=0;i<output.Length;i++)output[i]=values[i]-'0';
            return true;
        }
        void LoadDisplay(){
            System.Array.Fill(savedDisplay,2);
            if(!reviewOptions&&!Unpack(PlayerPrefs.GetString("Zuly.Display1",""),savedDisplay)&&graphicsPreset==custom)
                graphicsPreset=2;
            if(!reviewOptions)customOptics=PlayerPrefs.GetInt("Zuly.Optics",naturalOptics)&511;
            ReadDisplay(graphicsPreset);
        }
        void ReadDisplay(int preset){
            if(preset==custom)savedDisplay.CopyTo(currentDisplay,0);
            else System.Array.Fill(currentDisplay,Mathf.Clamp(preset,0,3));
        }
        void ChangeDisplay(int row,int direction=1){
            customOptics=Optics;
            currentDisplay[row]=(currentDisplay[row]+4+direction)%4;
            currentDisplay.CopyTo(savedDisplay,0);
            graphicsPreset=custom;
            ApplyGraphicsPreset();
        }
        float baseDepthBias,baseNormalBias;
        void RememberDisplay(){
            baseDepthBias=pipeline.shadowDepthBias;
            baseNormalBias=pipeline.shadowNormalBias;
            var data=view.GetUniversalAdditionalCameraData();
            baseAA=data.antialiasing;baseAALevel=data.antialiasingQuality;
            LocateOptics();
            baseMip=QualitySettings.globalTextureMipmapLimit;
            baseFar=view.farClipPlane;
            if(RenderSettings.sun)baseLightShadows=RenderSettings.sun.shadows;
        }
        void RestoreDisplay(){
            pipeline.shadowDepthBias=baseDepthBias;
            pipeline.shadowNormalBias=baseNormalBias;
            if(view){
                var data=view.GetUniversalAdditionalCameraData();
                data.antialiasing=baseAA;data.antialiasingQuality=baseAALevel;
                view.farClipPlane=baseFar;
            }
            if(RenderSettings.sun)RenderSettings.sun.shadows=baseLightShadows;
            if(QualitySettings.globalTextureMipmapLimit!=baseMip)QualitySettings.globalTextureMipmapLimit=baseMip;
            TuneOptics(true);
            FieldDisplay.Reset();
        }
        void ApplyDisplay(){
            FieldDisplay.Commit(currentDisplay);
            // High-resolution cascades can use a shorter bias so that
            // shoes, wheels and foliage meet their own shadow.
            bool soft=Display(FieldDisplay.Channel.Shadow)>=2;
            pipeline.shadowDepthBias=soft?Mathf.Min(baseDepthBias,.74f):baseDepthBias;
            pipeline.shadowNormalBias=soft?Mathf.Min(baseNormalBias,.52f):baseNormalBias;
            var data=view.GetUniversalAdditionalCameraData();
            int aa=Display(FieldDisplay.Channel.AA);
            data.antialiasing=aa==0?AntialiasingMode.None:aa==1?AntialiasingMode.FastApproximateAntialiasing:
                AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality=aa==3?AntialiasingQuality.High:AntialiasingQuality.Medium;
            int mip=Display(FieldDisplay.Channel.Texture);
            int limit=baseMip+(mip==0?2:mip==1?1:0);
            if(QualitySettings.globalTextureMipmapLimit!=limit)QualitySettings.globalTextureMipmapLimit=limit;
            FitViewDistance();
            if(RenderSettings.sun)RenderSettings.sun.shadows=Display(FieldDisplay.Channel.Shadow)<2?LightShadows.Hard:LightShadows.Soft;
        }
        // Measure roof cover from the eye, not the player's feet. A sudden
        // flash, passing hands or small moving objects must not pump exposure.
        void UpdateDisplay(){
            TuneOptics();
            int grade=FieldDisplay.Finish;
            bool live=player&&player.PlaybackStarted&&!player.Paused&&!player.Underwater&&!player.Rewinding;
            if(live&&HasOptics(eyeAdapt)&&Time.unscaledTime>=lightAt){
                lightAt=Time.unscaledTime+.145f;
                int roof=0;
                var eye=view.transform.position;
                for(int i=0;i<skySamples.Length;i++){
                    if(Physics.Raycast(eye,skySamples[i],out var hit,10.5f,player.interactionMask,QueryTriggerInteraction.Ignore)
                        &&hit.distance>.24f&&hit.normal.y<-.15f)roof++;
                }
                float cover=(float)roof/skySamples.Length;
                float bias=.42f;
                if(ValleyQuarter.Live&&ValleyTower.TryLocate(eye-Vector3.up*.54f,out _,out _,out string zone)){
                    // A covered exterior gallery still has half a sky. A
                    // closed lift is lit artificially even below the roof.
                    bias=zone switch {
                        "Gallery"=>.165f,"Lift"=>.16f,"Shop"=>.344f,"Stairs"=>.449f,
                        "Deck"=>.575f,_=>.315f
                    };
                }
                targetExposure=1+bias*cover;
            }
            if(!live||!HasOptics(eyeAdapt)){exposure=targetExposure=1;lightAt=0;}
            else exposure=Mathf.Lerp(exposure,targetExposure,1-Mathf.Exp(-(exposure>targetExposure?3.1f:1.28f)*Mathf.Min(.1f,Time.unscaledDeltaTime)));
            Shader.SetGlobalVector("_ValleyFinish",new Vector4(grade,exposure,live?1:0,0));
        }
        string DisplayValue(int row){
            int n=currentDisplay[row];
            return (FieldDisplay.Channel)row switch{
                FieldDisplay.Channel.AA=>aaNames[n],
                FieldDisplay.Channel.Finish=>cameraNames[n],
                FieldDisplay.Channel.Scale=>Mathf.RoundToInt(PresetResolution[n]*100)+"%",
                FieldDisplay.Channel.Reach=>Mathf.RoundToInt(baseShadowDistance*PresetShadows[n])+" M",
                _=>GraphicsLabels[n]
            };
        }
        void DisplayMenu(){
            Fill(new Rect(18,132,924,506),new Color(.01f,.06f,.19f,.88f));
            for(int i=0;i<GraphicsLabels.Length;i++){
                var r=new Rect(31+i*180,144,174,44);
                if(Choice(r,GraphicsLabels[i],graphicsPreset==i,true,22))SelectGraphicsPreset(i);
            }
            Fill(new Rect(34,200,892,2),mint);
            Fill(new Rect(478,218,2,346),new Color(mint.r,mint.g,mint.b,.44f));
            for(int i=0;i<displayNames.Length;i++){
                int col=i/8;
                float x=32+col*459,y=212+i%8*46;
                var cell=new Rect(x,y,436,42);
                bool hover=cell.Contains(Event.current.mousePosition);
                // Keep the large row target. The chevron at the left of the value
                // allows reverse cycling without having to wrap through all levels.
                var back=new Rect(x+252,y,42,42);
                var next=new Rect(x+294,y,142,42);
                bool earlier=back.Contains(Event.current.mousePosition);
                var ink=hover?black:paper;
                Fill(new Rect(x+252,y,184,42),hover?cursor:new Color32(9,48,112,255));
                if(hover)Fill(new Rect(x,y,252,42),cursor);
                Caption(new Rect(x,y,248,42),displayNames[i],21,ink,!hover);
                Caption(new Rect(x+289,y,110,42),DisplayValue(i),21,ink,!hover);
                Caption(back,"<",earlier?25:19,hover?black:mint,!hover);
                Caption(new Rect(x+396,y,40,42),">",hover&&!earlier?25:19,hover?black:mint,!hover);
                if(GUI.Button(back,GUIContent.none,GUIStyle.none))ChangeDisplay(i,-1);
                else if(GUI.Button(next,GUIContent.none,GUIStyle.none)||
                        GUI.Button(new Rect(x,y,252,42),GUIContent.none,GUIStyle.none))ChangeDisplay(i);
            }
            if(Choice(new Rect(491,534,436,42),"CAMERA EFFECTS >",false,true,19))Open(Page.Optics);
            if(Choice(new Rect(28,650,278,48),"RESTORE HIGH",false,true,20))SelectGraphicsPreset(2);
            Fill(new Rect(34,589,892,2),mint);
            if(pipeline)Caption(new Rect(36,595,888,34),
                $"{Mathf.RoundToInt(view.pixelWidth*pipeline.renderScale)} X {Mathf.RoundToInt(view.pixelHeight*pipeline.renderScale)}   /   SHADOWS {pipeline.shadowDistance:0} M   /   LOD {QualitySettings.lodBias:0.00}",19,paper);
        }
    }
}
