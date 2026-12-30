using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // These are visual remnants only. The original walkable solids and
        // staircase remain intact, and nothing in the breach blocks traffic.
        readonly MeshFilter[] scarPool=new MeshFilter[32];
        readonly Mesh[] tornRims=new Mesh[4];
        int scarCursor;
        Material plasterFinish;
        void PrepareRims()
        {
            var model=Resources.Load<GameObject>("WallScars");
            var shader=Resources.Load<Shader>("WallFracture");
            if(!model||!shader)return;
            var variations=model.GetComponentsInChildren<MeshFilter>(true);
            foreach(var sample in variations){
                if(sample.name.StartsWith("Tear")&&int.TryParse(sample.name.Substring(4),out int i)&&(uint)i<4)
                    tornRims[i]=sample.sharedMesh;
                if(sample.name.StartsWith("China")&&int.TryParse(sample.name.Substring(5),out int j)&&(uint)j<2)
                    scatterChina[j]=sample.sharedMesh;
            }
            if(System.Array.Exists(tornRims,m=>!m)){Debug.LogError("Fractured wall models missing");return;}
            plasterFinish=new Material(shader){name="Lime, grit and broken render"};
            for(int i=0;i<scarPool.Length;i++){
                var go=new GameObject("Fracture edge");
                go.SetActive(false);
                go.transform.SetParent(player.world.transform,false);
                scarPool[i]=go.AddComponent<MeshFilter>();
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=plasterFinish;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        // Build the bounds across the entire window assembly. The first
        // collider on an upstairs wall is only the 805 mm wide jamb.
        readonly System.Collections.Generic.List<BoxCollider> panelBoxes=new(10);
        readonly Mesh[] scatterChina=new Mesh[2];
        int spillFragments;
        static bool WallSpan(ValleyFixture fixture,System.Collections.Generic.List<BoxCollider> boxes,
            out Vector3 centre,out Vector3 size,out Quaternion turn)
        {
            var t=fixture.transform;
            fixture.GetComponentsInChildren(false,boxes);
            float min=float.PositiveInfinity,max=float.NegativeInfinity,h=0;
            centre=size=default;turn=Quaternion.identity;
            float thickness=0;
            foreach(var box in boxes){
                if(box.isTrigger||box.GetComponentInParent<ValleyFixture>()!=fixture)continue;
                var s=Vector3.Scale(box.size,box.transform.lossyScale);
                float length=Mathf.Max(s.x,s.z);
                float thin=Mathf.Min(s.x,s.z);
                if(length<.47f||thin<.086f||thin>.4f||s.y<.36f)continue;
                var mid=t.InverseTransformPoint(box.transform.TransformPoint(box.center));
                min=Mathf.Min(min,mid.z-length*.5f);max=Mathf.Max(max,mid.z+length*.5f);
                h=Mathf.Max(h,mid.y+s.y*.5f);
                thickness=Mathf.Max(thickness,thin);
            }
            if(h<1.3f||max-min<1.1f||Vector3.Dot(t.up,Vector3.up)<.97f)return false;
            if(h>2.42f&&h<2.46f)h=2.549f;
            turn=Quaternion.LookRotation(t.right,t.up);
            centre=t.TransformPoint(0,h*.5f,(max+min)*.5f);
            size=new Vector3(max-min,h,thickness);
            return true;
        }

        Transform LeaveRim(ValleyFixture fixture,Vector3 impact)
        {
            if(!plasterFinish||fixture.kind!="wallPanel"||!player ||
                (player.transform.position-impact).sqrMagnitude>112*112)return null;
            if(!WallSpan(fixture,panelBoxes,out var centre,out var dim,out var turn))return null;
            int pick=dim.y>2.61f?1:dim.x>6?0:dim.x>4?3:2;
            var rim=scarPool[scarCursor++%scarPool.Length];
            rim.sharedMesh=tornRims[pick];
            var frame=rim.transform;
            frame.SetPositionAndRotation(centre,turn);
            frame.localScale=dim;
            rim.gameObject.SetActive(true);
            return frame;
        }

        void SettlePottery(ValleyFixture fixture)
        {
            if(!plasterFinish||!scatterChina[0]||!scatterChina[1])return;
            var anchor=fixture.transform;
            // The leaking tap is above the stem on the pedestal basin.
            var source=ValleyManifest.Point(fixture.Recipe.leakAt);
            int index=source.y-anchor.position.y>.4f?1:0;
            var filter=scarPool[scarCursor++%scarPool.Length];
            filter.gameObject.SetActive(false);
            filter.sharedMesh=scatterChina[index];
            var pose=filter.transform;
            pose.SetPositionAndRotation(anchor.position+Vector3.up*.002f,anchor.rotation);
            pose.localScale=Vector3.one;
            spillFragments++;
            StartCoroutine(ShowPottery(filter,filter.sharedMesh,pose.position));
        }

        static System.Collections.IEnumerator ShowPottery(MeshFilter pieces,Mesh mesh,Vector3 position)
        {
            yield return new WaitForSeconds(.255f);
            if(pieces&&pieces.sharedMesh==mesh&&pieces.transform.position==position)
                pieces.gameObject.SetActive(true);
        }

        // Distribute large spalls around the fracture and finer chips along
        // the exposed cross section. Consume no physics bodies or colliders.
        static void EjectMasonry(ParticleSystem spray,Transform span,Vector3 push,Vector3 epicentre,float limit)
        {
            uint rnd=unchecked(0x93abd28bu+(uint)Mathf.RoundToInt(epicentre.x*195f+epicentre.z*120f));
            float Unit(){
                rnd=unchecked(1664525u*rnd+1013904223u);
                return (rnd>>8)*(1f/16777216f);
            }
            Vector3 normal=Vector3.Dot(span.forward,push)<0?-span.forward:span.forward;
            float size=Mathf.Clamp(span.localScale.x*span.localScale.y,.8f,14);
            int count=47+Mathf.CeilToInt(size*5);
            var stone=new Color(.69f,.616f,.527f);
            var mortar=new Color(.83f,.785f,.701f);
            for(int i=0;i<count;i++){
                float u=Unit()-.5f,v=Unit()-.5f;
                if(i%4==1)u=Mathf.Sign(u)*.47f;
                if(i%4==2)v=.45f;
                Vector3 source=span.TransformPoint(u,v,Unit()-.5f);
                if(i%4==3)source=Vector3.Lerp(source,epicentre,.72f);
                var scatter=normal*((i%3==1?-1:1)*(.29f+Unit()*1.48f))+
                    span.right*((Unit()-.5f)*2.4f)+Vector3.up*(Unit()*1.45f-.74f);
                var velocity=scatter+push*(i%4==3?2.05f:.4f);
                var tint=Color.Lerp(stone,mortar,Unit());
                float varied=Unit();
                // Keep occasional larger spalls, but never throw a scaled
                // half-metre slab from a thin wall or a grazing impact.
                float fragment=limit*(i%17==0?.75f+.25f*varied:
                    i%4==0?.39f+.49f*varied*varied:.085f+.34f*varied*varied);
                float drop=Mathf.Max(.04f,source.y-span.position.y+.5f*span.localScale.y);
                float hitFloor=(velocity.y+Mathf.Sqrt(velocity.y*velocity.y+25.5f*drop))/12.75f;
                spray.Emit(new ParticleSystem.EmitParams{
                    position=source,velocity=velocity,startSize=fragment,startColor=tint,
                    startLifetime=Mathf.Clamp(hitFloor,.095f,1.15f)
                },1);
            }
        }
    }
}
