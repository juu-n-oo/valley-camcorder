using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyExposure
    {
        // Accelerate the production contact and drying clock, then inspect
        // actual renderer blocks. The test feeds a known water level; the
        // separate transect test covers the real map and water sectors.
        internal bool CheckWetRig(int model){
            int bound=0,feet=0,torso=0;
            foreach(var part in parts){
                if(!part||!part.enabled||!part.gameObject.activeInHierarchy)continue;
                part.GetPropertyBlock(block);
                if(block.GetVector(Type).x!=1)continue;
                if(model==2&&part is SkinnedMeshRenderer s&&s.sharedMesh&&
                    s.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3)&&
                    s.sharedMesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord3)==3){
                    bound++;
                    string name=s.transform.parent.name;
                    if(name=="Najin shoe_left"||name=="Najin shoe_right")feet++;
                    if(name=="Najin shirt")torso++;
                }else{
                    var pivot=block.GetVector(ValleyCharacterDemo.ClothPivot);
                    if(pivot.y<=0)continue;
                    bound++;
                    if(pivot.x<.095f)feet++;
                    if(pivot.x>.62f)torso++;
                }
            }
            bool valid=lower.wet>.99f&&surface.wet==0&&upper.wet==0&&feet>=2&&torso>0;
            Debug.Log($"HUMAN WET RUN model={model} bound={bound} shoes={feet} torso={torso} pass={valid}");
            return valid;
        }
        internal bool ReviewDepth(int stage,int who){
            if(stage==0){ResetFinish();height=1.04f;}
            void Sample(int ticks,float depth=0,float speed=0,bool low=false){
                for(int i=0;i<ticks;i++)
                    AdvanceCloth(.2f,speed,false,true,low,depth,false,depth>.022f,depth>height*.42f,depth>height*.82f);
            }
            bool ok=true;
            switch(stage){
                case 0: Sample(100);ok=lower.Grit==0&&upper.Grit==0&&surface.Grit==0;break;
                case 1:
                    Sample(5,0,3);
                    ok=lower.Grit>.001f&&lower.Grit<.005f;
                    Sample(300,0,3,true);
                    ok&=lower.Grit>.3f&&upper.Grit<lower.Grit*.5f;
                    break;
                case 2: Sample(5,.137f);ok=lower.wet>.99f&&surface.wet==0&&upper.wet==0&&crest<.15f&&lower.Grit>.28f;break;
                case 3: Sample(10);ok=lower.wet>.99f&&surface.wet==0&&film>.99f;break;
                case 4: Sample(145);ok=lower.wet>.61f&&lower.wet<.66f&&surface.wet==0&&upper.wet==0;break;
                case 5: Sample(250);ok=lower.wet<.001f&&lower.Grit>.26f&&film==0;break;
                case 6: Sample(5,.63f);ok=lower.wet>.99f&&surface.wet>.99f&&upper.wet==0;break;
                case 7: Sample(5,1.22f);ok=upper.wet>.99f&&surface.wet>.99f&&lower.wet>.99f;break;
                case 8: Sample(150,.12f);ok=film<.64f&&film>.59f&&lower.wet>.99f&&upper.wet<.7f&&recent<.14f;break;
                case 9: Sample(450);ok=lower.wet==0&&surface.wet==0&&upper.wet==0&&crest==0;break;
            }
            Paint();
            int applied=0;
            foreach(var r in parts){
                if(!r||!r.enabled||!r.gameObject.activeInHierarchy)continue;
                r.GetPropertyBlock(block);
                if(block.GetVector(Type).x!=1)continue;
                var lo=block.GetVector(Lower);var hi=block.GetVector(Upper);var trace=block.GetVector(Tide);
                if(Mathf.Abs(lo.x-lower.wet)<.001f&&Mathf.Abs(hi.x-upper.wet)<.001f&&
                    Mathf.Abs(trace.x-crest)<.001f&&Mathf.Abs(trace.y-film)<.001f)applied++;
            }
            ok&=applied>=4;
            Debug.Log($"HUMAN WATER model={who} stage={stage} wet={lower.wet:F3}/{surface.wet:F3}/{upper.wet:F3} grit={lower.Grit:F3}/{surface.Grit:F3}/{upper.Grit:F3} crest={crest:F3} retained={film:F3} renderedBlocks={applied} pass={ok}");
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        // --human-lab --human-smoke --human-atlas
        IEnumerator ReviewHumanAtlas(string folder,ValleyHumanLab lab,System.Action<int,bool> finish){
            int shots=0;bool ok=true;
            var wait=new WaitForEndOfFrame();
            foreach(int model in new[]{0,1,2}){
                lab.Select(model,0);
                lab.Turn(31);
                yield return null;yield return wait;
                var finishLayer=model==2?player.exposure:lab.Actor.exposure;
                if(!finishLayer){
                    ok=false;Debug.LogError($"HUMAN WATER missing model={model}");continue;
                }
                bool enabledBefore=finishLayer.enabled;
                finishLayer.enabled=false;
                try{
                    for(int stage=0;stage<10;stage++){
                        lab.Focus(stage is 2 or 3 or 4 or 5?4:0);
                        ok&=finishLayer.ReviewDepth(stage,model);
                        yield return null;yield return wait;
                        SaveIndexFrame(folder,$"Atlas-Water-{model}-{stage}",null);shots++;
                        if(stage==3&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--wet-motion")>=0){
                            // This is the isolated Atlas scene. Stop the wetness
                            // clock and move only the bones for both exposures.
                            lab.Select(model,2);lab.Focus(0);lab.Turn(58);
                            foreach(int tick in new[]{6,17}){
                                lab.Seek(tick);
                                yield return null;yield return wait;
                                SaveIndexFrame(folder,$"Wet-Run-{model}-{tick}",null);shots++;
                                lab.Channel(8);
                                yield return null;yield return wait;
                                SaveIndexFrame(folder,$"Wet-Trace-{model}-{tick}",null);shots++;
                                ok&=lab.ActiveChannel==8;
                                lab.Channel(0);
                            }
                            ok&=finishLayer.CheckWetRig(model);
                            lab.Select(model,0);lab.Turn(31);lab.Focus(4);
                            yield return null;yield return wait;
                        }
                        if(stage is 1 or 4 or 8){
                            int view=stage==1?9:8;
                            lab.Channel(view);
                            yield return null;yield return wait;
                            SaveIndexFrame(folder,$"Atlas-Trace-{model}-{stage}",null);shots++;
                            ok&=lab.ActiveChannel==view;
                            lab.Channel(0);
                        }
                    }
                }finally{
                    if(lab.ActiveChannel!=0)lab.Channel(0);
                    finishLayer.ResetFinish();
                    finishLayer.enabled=enabledBefore;
                }
            }
            foreach(int style in new[]{0,1}){
                FieldUniform.ReviewDress(style,player);
                lab.Select(2,2);
                foreach(int side in new[]{-1,1}){
                    lab.Turn(56*side);
                    lab.Focus(side<0?6:7);
                    float peak=0;
                    for(int k=0;k<=26;k++){
                        lab.Seek(k);
                        yield return null;yield return wait;
                        peak=Mathf.Max(peak,lab.HandGap());
                        if(k is 5 or 15 or 25){
                            SaveIndexFrame(folder,$"Atlas-Shoulder-{style}-{side}-{k:D2}",null);shots++;
                            if(k==15&&side==1&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--cloth-cut")>=0)
                            {
                                lab.CaptureClothCut(folder,100+style);
                                ok&=lab.InspectClothAnchors(style);
                            }
                        }
                    }
                    ok&=peak<.003f;
                    Debug.Log($"HUMAN SHOULDER style={style} side={side} wristMm={peak*1000:F3} pass={peak<.003f}");
                }
            }
            FieldUniform.ReviewDress(0,player);
            lab.Select(2,0);
            Debug.Log($"HUMAN ATLAS count={shots} pass={ok}");
            finish(shots,ok);
        }
    }
}
