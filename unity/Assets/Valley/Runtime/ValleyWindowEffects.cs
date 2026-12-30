using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // Keep the wide face splinters and the edge slivers in two independent
        // sets. Reserve contact work for close hits. Effects farther away still
        // inherit world acceleration and light, but do not query the room.
        readonly ParticleSystem[] paneStreams=new ParticleSystem[4];
        readonly ParticleSystemRenderer[] paneRenderers=new ParticleSystemRenderer[4];
        Material cutFace;
        int paneBursts,lastPaneVariants,lastPanePieces,panePhysicsFrame,panePhysicsBursts,lastPanePair;
        internal int PaneChipCount=>paneBursts;
        internal bool PaneVaried=>lastPaneVariants==6&&lastPanePieces>=6;

        void PrepareWindowEffects(Material fallback)
        {
            var chips=Resources.LoadAll<Mesh>("FieldCourse/PaneShards");
            if(chips.Length!=6){
                Debug.LogError($"Window cut faces require six shapes, found {chips.Length}");
                return;
            }
            System.Array.Sort(chips,(a,b)=>string.CompareOrdinal(a.name,b.name));
            var shader=Resources.Load<Shader>("FieldCourse/BreakGlass");
            if(shader&&shader.isSupported)cutFace=new Material(shader){name="Daylight on broken glass"};
            var surface=cutFace?cutFace:fallback;
            if(!surface)return;
            var layers=new[]{new[]{chips[0],chips[2],chips[4]},new[]{chips[1],chips[3],chips[5]}};
            var fade=new Gradient();
            fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.92f,.69f),new GradientAlphaKey(0,1)});
            for(int i=0;i<paneStreams.Length;i++){
                var at=Create("Pane splinters "+i,transform.position);
                var stream=at.gameObject.AddComponent<ParticleSystem>();
                stream.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=stream.main;
                main.playOnAwake=false;
                main.loop=true;
                main.startRotation3D=true;
                main.gravityModifier=1.037f;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
                main.maxParticles=i<2?96:168;
                var emit=stream.emission;emit.enabled=false;
                var shape=stream.shape;shape.enabled=false;
                var colors=stream.colorOverLifetime;colors.enabled=true;colors.color=fade;
                if(i<2){
                    var block=stream.collision;
                    block.enabled=true;block.type=ParticleSystemCollisionType.World;
                    block.mode=ParticleSystemCollisionMode.Collision3D;
                    block.quality=ParticleSystemCollisionQuality.Medium;
                    block.enableDynamicColliders=false;
                    block.collidesWith=Physics.DefaultRaycastLayers&~(1<<27);
                    block.maxCollisionShapes=16;
                    block.radiusScale=.12f;block.voxelSize=.15f;
                    block.dampen=.53f;block.bounce=.226f;block.lifetimeLoss=.235f;
                }
                var skin=stream.GetComponent<ParticleSystemRenderer>();
                skin.sharedMaterial=surface;
                skin.shadowCastingMode=ShadowCastingMode.Off;
                skin.renderMode=ParticleSystemRenderMode.Mesh;
                skin.alignment=ParticleSystemRenderSpace.World;
                skin.SetMeshes(layers[i&1]);
                paneStreams[i]=stream;
                paneRenderers[i]=skin;
            }
            if(BattleRules.Developer)Debug.Log($"PANE STREAMS sources={chips.Length} face={paneRenderers[0].meshCount} edge={paneRenderers[1].meshCount} cut={cutFace!=null}");
        }

        internal bool ScatterPane(Vector3 at,Vector3 push,float amount=1)
        {
            if(!NearbyDebris(at)||!paneStreams[0]||amount<=0)return false;
            if(panePhysicsFrame!=Time.frameCount){panePhysicsFrame=Time.frameCount;panePhysicsBursts=0;}
            bool close=panePhysicsBursts<2&&player&&player.view&&(player.view.transform.position-at).sqrMagnitude<64;
            if(close)panePhysicsBursts++;
            int pair=lastPanePair=close?0:2;
            var forward=push.sqrMagnitude<.0001f?Vector3.forward:push.normalized;
            var right=Vector3.Cross(Mathf.Abs(forward.y)>.95f?Vector3.right:Vector3.up,forward).normalized;
            var up=Vector3.Cross(forward,right);
            var power=Mathf.Clamp01(amount);
            // A cheap local sequence keeps visual noise out of the combat RNG.
            uint state=unchecked(235223u+(uint)paneBursts*39829u);
            float Next(){
                state=unchecked(state*1664525u+1013904223u);
                return (state>>8)*(1f/16777216f);
            }
            int target=Mathf.RoundToInt(7+12*power);
            lastPaneVariants=lastPanePieces=0;
            for(int k=0;k<2;k++){
                var ps=paneStreams[pair+k];
                int shapes=paneRenderers[pair+k].meshCount;
                if(!ps||shapes<1)continue;
                ps.transform.position=at;
                if(!ps.isPlaying)ps.Play(false);
                int sent=0;
                for(int j=k;j<target;j+=2){
                    float angle=j*2.399963f+Next()*.783f;
                    var ray=right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    float bend=.41f+.482f*Next();
                    float speed=(k==0?.94f:1.21f)*(.64f+power*1.86f)*(.661f+.774f*Next());
                    float depth=(j%5==1?-.47f:1f)*(.19f+.78f*Next());
                    var item=new ParticleSystem.EmitParams{
                        position=at+ray*(.03f+.142f*Next())+forward*depth*.072f,
                        velocity=(ray*bend+forward*depth)*speed+Vector3.up*(.411f+.47f*Next()),
                        startSize=(k==0?.062f:.034f)*(1+.79f*power)*(.693f+.767f*Next()),
                        startLifetime=.486f+Next()*.573f,
                        rotation3D=new Vector3(Next()*360,Next()*360,Next()*360),
                        angularVelocity3D=new Vector3(1220*Next()-610,1065*Next()-547,1866*Next()-914),
                        meshIndex=sent%shapes
                    };
                    ps.Emit(item,1);
                    sent++;
                }
                lastPanePieces+=sent;
                lastPaneVariants+=Mathf.Min(sent,shapes);
            }
            if(lastPanePieces==0)return false;
            paneBursts++;
            return true;
        }

        internal Renderer ReviewCutFace(int index,out int count)
        {
            int i=lastPanePair+index;
            count=paneStreams[i]?paneStreams[i].particleCount:0;
            return paneRenderers[i];
        }
    }
}
