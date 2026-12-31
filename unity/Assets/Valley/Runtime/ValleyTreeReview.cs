using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Opt-in --match-sight blast --blast-tree-review. Uses the installed
    // trees, the real camera and the foliage stage of FlagCaseBlast.
    public sealed partial class ValleyForest
    {
        internal int PressureTreeCount=>trees!=null&&recipe!=null?Mathf.Min(trees.Length,recipe.Length):0;
        internal bool PressureTree(int index,out Vector3 root,out float height){
            root=default;height=0;
            if(index<0||index>=PressureTreeCount||Down(recipe[index])||
               burned!=null&&index<burned.Length&&burned[index])return false;
            root=trees[index].GetColumn(3);
            height=recipe[index].height;
            return height>0;
        }

        // Keep unrelated game pulses intact. Advance only the age of the
        // review pulse, through the same upload and expiry path as a camera.
        internal sealed class PressureWaveReview:IDisposable
        {
            readonly int saved=windEvents;
            readonly UnityEngine.SceneManagement.Scene scene=windScene;
            readonly bool logged=windLog,peak=windPeak;
            readonly Vector4[] sites=(Vector4[])windSites.Clone(),pulses=(Vector4[])windPulses.Clone();
            readonly float[] starts=(float[])windBegan.Clone();
            readonly Camera camera;
            internal PressureWaveReview(Camera eye){
                camera=eye;
                ResetBlastWind();
            }
            internal bool Quiet=>windEvents==0&&Shader.GetGlobalFloat(WindCount)==0;
            internal bool Strike(Vector3 source,float age){
                if(!Quiet)return false;
                // The large game charge has a 9.6 m gameplay radius.
                // Do not apply another round of glass, actor or fire damage.
                BlastWind(source,9.6f);
                if(windEvents!=1)return false;
                SetAge(age);
                return windEvents==1&&Shader.GetGlobalFloat(WindCount)==1&&
                    Mathf.Abs(windPulses[0].x-age)<.003f&&windPulses[0].y>0;
            }
            internal bool Finish(){
                if(windEvents!=1)return false;
                SetAge(windPulses[0].z+.1f);
                return Quiet;
            }
            void SetAge(float seconds){
                windBegan[0]=Time.time-seconds;
                windFrame=-1;
                AdvanceBlastWind(default,camera);
            }
            public void Dispose(){
                ResetBlastWind();
                Array.Copy(sites,windSites,sites.Length);
                Array.Copy(pulses,windPulses,pulses.Length);
                Array.Copy(starts,windBegan,starts.Length);
                windScene=scene;windLog=logged;windPeak=peak;windFrame=-1;
                if(saved<=0||scene!=UnityEngine.SceneManagement.SceneManager.GetActiveScene())return;
                windEvents=saved;
                Shader.SetGlobalVectorArray(WindLocations,windSites);
                Shader.SetGlobalVectorArray(WindAges,windPulses);
                Shader.SetGlobalFloat(WindCount,saved);
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=AdvanceBlastWind;
            }
        }
    }

    public sealed partial class ValleyTape
    {
        // Use the same camera capture as --review-surface. Read the world
        // without IMGUI so HUD refreshes cannot be mistaken for leaf motion.
        internal static Color32[] TreeProofFrame(out int width,out int height){
            width=height=0;
            Texture2D frame=null;
            try{
                frame=RenderWorldReview();
                if(!frame||!FrameHasRange(frame))return null;
                width=frame.width;height=frame.height;
                return frame.GetPixels32();
            }finally{if(frame)UnityEngine.Object.Destroy(frame);}
        }
    }

    internal sealed partial class ValleyMapInteractions
    {
        struct PressureTreeView {
            internal int index;
            internal float height,rank;
            internal Vector3 root,eye,source;
            internal Quaternion turn;
            internal Vector3 Crown=>root+Vector3.up*(height*.70f);
        }

        static bool PressureRoot(ValleyPlanting estate,ValleyForest wood,int index,out Vector3 root,out float height){
            if(!estate)return wood.PressureTree(index,out root,out height);
            root=default;height=0;
            var trunk=estate.Stem(index);
            if(!trunk||trunk.tipped||!trunk.gameObject.activeInHierarchy||estate.Model(index)>=5)return false;
            root=estate.Root(index);
            height=2*(estate.Center(index).y-root.y);
            return true;
        }

        // Keep a bounded shortlist and test sightlines only for those trees.
        // A roadside viewpoint past the trunk also sees the crown against sky.
        List<PressureTreeView> PressureTrees(ValleyPlanting estate,ValleyForest wood){
            const int limit=36;
            var near=new List<PressureTreeView>(limit+1);
            int count=estate?estate.Count:wood.PressureTreeCount;
            var start=player.transform.position;
            for(int i=0;i<count;i++){
                if(!PressureRoot(estate,wood,i,out var root,out float height)||height<3.6f||height>21)continue;
                float distance=(root-start).sqrMagnitude;
                if(distance<8*8)continue;
                float size=height-9;
                float rank=distance+size*size*48;
                if(near.Count==limit&&rank>=near[limit-1].rank)continue;
                int at=near.Count;
                while(at>0&&near[at-1].rank>rank)--at;
                near.Insert(at,new PressureTreeView{index=i,height=height,rank=rank,root=root});
                if(near.Count>limit)near.RemoveAt(limit);
            }
            return near;
        }

        bool ViewTree(ref PressureTreeView tree){
            int mask=Physics.DefaultRaycastLayers;
            var root=tree.root;
            float height=tree.height;
            float depth=Mathf.Clamp(1.13f*height,5.25f,22);
            bool Clear(Vector3 eye,Vector3 target){
                var ray=target-eye;
                return !Physics.Raycast(eye,ray.normalized,ray.magnitude-.90f,mask,QueryTriggerInteraction.Ignore);
            }
            for(int attempt=0;attempt<12;attempt++){
                var direction=Quaternion.Euler(0,attempt*150+tree.index%27,0)*Vector3.forward;
                var ground=root+direction*depth;
                if(Physics.Raycast(ground+Vector3.up*3.2f,Vector3.down,out var hit,6.4f,mask,QueryTriggerInteraction.Ignore)){
                    if(hit.normal.y<.64f||Mathf.Abs(hit.point.y-root.y)>1.65f)continue;
                    ground=hit.point;
                }
                var eye=ground+Vector3.up*1.72f;
                var target=root+Vector3.up*(height*.49f);
                var turn=Quaternion.LookRotation(target-eye,Vector3.up);
                if((eye-player.transform.position).sqrMagnitude<3*3||
                   Physics.CheckSphere(eye,.25f,mask,QueryTriggerInteraction.Ignore)||
                   !Clear(eye,root+Vector3.up*1.2f)||!Clear(eye,tree.Crown))continue;
                var right=turn*Vector3.right;
                if(!Clear(eye,tree.Crown+right)||!Clear(eye,tree.Crown-right))continue;
                // A lateral source gives the camera a clear view of the wave.
                for(int side=-1;side<=1;side+=2){
                    var source=root+right*(side*2.35f)+direction*.45f+Vector3.up*.88f;
                    if(player.world.Map.RiverAbove(source)||Physics.CheckSphere(source,.14f,mask,QueryTriggerInteraction.Ignore))continue;
                    tree.eye=eye;tree.turn=turn;tree.source=source;
                    return true;
                }
            }
            return false;
        }

        // Count only pixels that both moved at the crest and returned to
        // their original value. A passing actor or a view change leaves
        // residual differences in the Before/Settled control.
        static bool TreeMotion(Color32[] before,Color32[] peak,Color32[] after,
            int width,int height,Vector3 crown,out int samples,out int moved,out int returned,out int residual){
            samples=moved=returned=residual=0;
            if(before==null||peak==null||after==null||before.Length!=width*height||
               peak.Length!=before.Length||after.Length!=before.Length||crown.z<=0)return false;
            int x0=Mathf.Max(0,Mathf.RoundToInt(crown.x*width-height*.23f));
            int x1=Mathf.Min(width,Mathf.RoundToInt(crown.x*width+height*.23f));
            int y0=Mathf.Max(0,Mathf.RoundToInt((crown.y-.18f)*height));
            int y1=Mathf.Min(height,Mathf.RoundToInt((crown.y+.18f)*height));
            int stride=Mathf.Max(1,height/480);
            static int Change(Color32 a,Color32 b)=>Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
            for(int y=y0;y<y1;y+=stride)for(int x=x0;x<x1;x+=stride){
                int at=y*width+x;
                int motion=Change(before[at],peak[at]);
                int drift=Change(before[at],after[at]);
                samples++;
                if(drift>30)residual++;
                if(motion<=30)continue;
                moved++;
                if(drift<=Math.Max(10,motion/4)&&Change(peak[at],after[at])>24)returned++;
            }
            return samples>100&&moved>=Math.Max(18,samples/1000)&&returned*4>=moved*3&&
                residual<=Math.Max(samples/1000,moved/3);
        }

        // Call after FacilityProofOK=passed==3, before the summary. The
        // existing pane and fixture verdict cannot be replaced by this one.
        internal IEnumerator ReviewTreePressure(Action<string> save){
            if(!BattleRules.Has("--blast-tree-review"))yield break;
            bool prior=FacilityProofOK;
            FacilityProofOK=false;
            var estate=ValleyQuarter.Live?FindAnyObjectByType<ValleyPlanting>():null;
            var wood=ValleyQuarter.Live?null:FindAnyObjectByType<ValleyForest>();
            if(ValleyQuarter.Live?(!estate||estate.standing==0):(!wood||wood.PressureTreeCount==0)){
                Debug.LogError($"MATCH BLAST TREE no installed trees upper={ValleyQuarter.Live}");
                yield break;
            }
            var view=player.view;
            var previousPose=new Pose(view.transform.position,view.transform.rotation);
            float fov=view.fieldOfView,rate=Time.timeScale;
            bool playing=player.enabled;
            var frame=new WaitForEndOfFrame();
            bool direct=BattleRules.Has("--review-surface")||save==null;
            bool pass=false;
            int attempts=0;
            try{
                player.enabled=false;
                Time.timeScale=0;
                Physics.SyncTransforms();
                var candidates=PressureTrees(estate,wood);
                foreach(var site in candidates){
                    var tree=site;
                    if(!ViewTree(ref tree))continue;
                    ++attempts;
                    string prefix=attempts==1?"03-Tree-":"03-Tree-"+attempts+"-";
                    void SetView(){
                        view.transform.SetPositionAndRotation(tree.eye,tree.turn);
                        view.fieldOfView=56;
                    }
                    SetView();
                    using var wave=new ValleyForest.PressureWaveReview(view);
                    // Let a normal frame submit all LOD and shadow passes.
                    yield return null;
                    SetView();
                    yield return frame;
                    float clock=Time.time;
                    bool fixedView=true;
                    void CheckView(){
                        fixedView&=Vector3.Distance(view.transform.position,tree.eye)<.002f&&
                            Quaternion.Angle(view.transform.rotation,tree.turn)<.08f&&
                            Mathf.Abs(view.fieldOfView-56)<.02f&&Mathf.Abs(Time.time-clock)<.001f;
                    }
                    if(direct)SetView();
                    CheckView();
                    bool quiet=wave.Quiet;
                    var crown=view.WorldToViewportPoint(tree.Crown);
                    var before=ValleyTape.TreeProofFrame(out int w,out int h);
                    save?.Invoke(prefix+"Before");
                    // .097 s is the first maximum of the shader's damped
                    // impulse; add transit to the selected crown, not the root.
                    var travel=tree.Crown-tree.source;
                    travel.y*=.56f;
                    float crest=.097f+.024f*travel.magnitude;
                    bool started=wave.Strike(tree.source,crest);
                    if(!direct){
                        yield return null;
                        SetView();
                        yield return frame;
                    }else SetView();
                    CheckView();
                    var peak=ValleyTape.TreeProofFrame(out int pw,out int ph);
                    save?.Invoke(prefix+"Peak");
                    bool expired=wave.Finish();
                    if(!direct){
                        yield return null;
                        SetView();
                        yield return frame;
                    }else SetView();
                    CheckView();
                    var settled=ValleyTape.TreeProofFrame(out int sw,out int sh);
                    save?.Invoke(prefix+"Settled");
                    bool upright=PressureRoot(estate,wood,tree.index,out var root,out var height)&&
                        Vector3.Distance(tree.root,root)<.001f&&Mathf.Abs(height-tree.height)<.001f;
                    bool visible=TreeMotion(before,peak,settled,w,h,crown,out int samples,out int moved,
                        out int returned,out int residual);
                    pass=quiet&&started&&expired&&wave.Quiet&&fixedView&&upright&&visible&&
                        pw==w&&ph==h&&sw==w&&sh==h;
                    Debug.Log($"MATCH BLAST TREE pass={pass} upper={ValleyQuarter.Live} index={tree.index} attempt={attempts} root={tree.root:F2} height={tree.height:F2} eye={tree.eye:F2} origin={tree.source:F2} crestSec={crest:F3} clock={clock:F3} fixed={fixedView} quiet={quiet} launch={started} ended={expired} upright={upright} size={w}x{h} crownSamples={samples} moved={moved} returned={returned} residual={residual} prefix={prefix}");
                    // A clear collision ray may still meet an unmodelled
                    // visual obstruction. Retry only a missing visual signal.
                    if(pass||attempts>=3||!quiet||!started||!expired||!fixedView||!upright)break;
                }
            }finally{
                Time.timeScale=rate;
                view.transform.SetPositionAndRotation(previousPose.position,previousPose.rotation);
                view.fieldOfView=fov;
                player.enabled=playing;
            }
            FacilityProofOK=prior&&pass;
            if(!pass)Debug.LogError($"MATCH BLAST TREE FAIL upper={ValleyQuarter.Live} views={attempts}");
        }
    }
}
