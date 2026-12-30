using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UObj=UnityEngine.Object;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // --pane-proof is a destructive review only. The regular game and
        // the original sweep never do extra rendering, readback or mesh scans.
        internal sealed class PaneProof : IDisposable
        {
            readonly ValleyMapInteractions scene;
            readonly ValleyPlayer actor;
            readonly Transform basis;
            readonly Vector3 centre;
            readonly bool channel;
            readonly string label,folder;
            readonly float clock;
            Texture2D intact;
            float struck;
            bool sawChips,valid=true;

            internal PaneProof(ValleyMapInteractions scene,ValleyPlayer actor,Transform basis,
                Vector3 centre,string folder,string label,bool channel=false)
            {
                this.scene=scene;this.actor=actor;this.basis=basis;this.centre=centre;
                this.folder=folder;this.label=label;this.channel=channel;
                clock=Time.captureDeltaTime;
                // Keep PNG and driver readback stalls out of the splinter age.
                if(!channel)Time.captureDeltaTime=1f/60;
            }
            public void Dispose()
            {
                if(!channel)Time.captureDeltaTime=clock;
                if(intact)UObj.Destroy(intact);
                intact=null;
            }

            struct Delta
            {
                internal int total,visible,bright,peak;
                internal float mean,noise;
                internal bool Discernible=>total>0&&visible>=Mathf.Max(8,total/200)&&mean>.15f;
                public override string ToString()=>
                    $"{mean:F3}/255 noise={noise:F3} peak={peak} d4={visible}/{total} d16={bright}";
            }

            // Compare actual RGB24 camera renders. Subtract per-channel noise
            // measured from an unchanged repeat in the very same rendered frame.
            static Delta Compare(Texture2D a,Texture2D b,RectInt region,Texture2D repeat=null)
            {
                Delta score=default;
                if(!a||!b||a.width!=b.width||a.height!=b.height||
                   a.format!=TextureFormat.RGB24||b.format!=TextureFormat.RGB24||
                   repeat&&(repeat.width!=a.width||repeat.height!=a.height||repeat.format!=a.format))return score;
                var x=a.GetRawTextureData<byte>();
                var y=b.GetRawTextureData<byte>();
                var baseLine=(repeat?repeat:a).GetRawTextureData<byte>();
                long sum=0,noise=0;
                for(int j=region.yMin;j<region.yMax;j++){
                    int offset=(j*a.width+region.xMin)*3;
                    for(int i=region.xMin;i<region.xMax;i++){
                        int peak=0;
                        for(int k=0;k<3;k++,offset++){
                            int drift=Math.Abs(x[offset]-baseLine[offset]);
                            int change=Math.Max(0,Math.Abs(x[offset]-y[offset])-drift);
                            noise+=drift;sum+=change;peak=Math.Max(peak,change);
                        }
                        score.total++;score.peak=Math.Max(score.peak,peak);
                        if(peak>=4)score.visible++;
                        if(peak>=16)score.bright++;
                    }
                }
                if(score.total>0){
                    score.mean=sum/(3f*score.total);score.noise=noise/(3f*score.total);
                }
                return score;
            }

            RectInt Region(Camera view,Texture2D image,float dx,float rx,float ry)
            {
                var lo=view.WorldToViewportPoint(basis.TransformPoint(centre+new Vector3(dx-rx,-ry,0)));
                var hi=view.WorldToViewportPoint(basis.TransformPoint(centre+new Vector3(dx+rx,ry,0)));
                if(lo.z<=0||hi.z<=0)return default;
                int X(float u)=>Mathf.RoundToInt(image.width*Mathf.Clamp01(u));
                int Y(float v)=>Mathf.RoundToInt(image.height*Mathf.Clamp01(v));
                return new RectInt(X(lo.x),Y(lo.y),X(hi.x)-X(lo.x),Y(hi.y)-Y(lo.y));
            }

            // Alter only the draw flags for the comparison render. The visible
            // frame is always captured first. Nothing hidden is saved as proof.
            bool Picture(string phase,bool first,bool spray=false,Renderer one=null,Renderer two=null)
            {
                var view=actor.view;
                var t=view.transform;
                var saved=new Pose(t.position,t.rotation);
                float fov=view.fieldOfView;
                Texture2D shown=null,repeat=null,control=null;
                bool off1=one&&one.forceRenderingOff,off2=two&&two.forceRenderingOff;
                try{
                    // The narrow channel is hard to see behind a recoiling gun.
                    // Look straight down the test ray from outside the facade.
                    var shift=channel?new Vector3(0,-.093f,-.94f):new Vector3(0,0,-1.12f);
                    t.SetPositionAndRotation(basis.TransformPoint(centre+shift),basis.rotation);
                    view.fieldOfView=channel?45:57;
                    shown=RenderWorldReview();
                    if(!FrameHasRange(shown)){
                        Debug.LogError($"PANE-PROOF {label} {phase} no camera image");
                        return false;
                    }
                    var left=channel?Region(view,shown,0,.014f,.161f):Region(view,shown,-.17f,.095f,.21f);
                    var right=channel?Region(view,shown,.14f,.014f,.161f):Region(view,shown,.17f,.095f,.21f);
                    bool ok=left.width>=4&&right.width>=4&&left.height>=4;
                    if(first)Debug.Log($"PANE-EYE {label} at={t.position:F3} aim={t.forward:F3} fov={view.fieldOfView:F1} frame={shown.width}x{shown.height} target={left} beside={right}");
                    if(!channel){
                        if(!one||!one.enabled||!one.gameObject.activeInHierarchy||off1||
                           spray&&(!two||!two.enabled||!two.gameObject.activeInHierarchy||off2)){
                            Debug.LogError($"PANE-PROOF {label} {phase} inactive renderer");
                            return false;
                        }
                        repeat=RenderWorldReview();
                        try{
                            one.forceRenderingOff=true;
                            if(two)two.forceRenderingOff=true;
                            control=RenderWorldReview();
                        }finally{
                            if(one)one.forceRenderingOff=off1;
                            if(two)two.forceRenderingOff=off2;
                        }
                        if(!FrameHasRange(repeat)||!FrameHasRange(control)){
                            Debug.LogError($"PANE-PROOF {label} {phase} no control image");
                            return false;
                        }
                        if(spray){
                            var zone=Region(view,shown,0,.46f,.43f);
                            var chips=Compare(repeat,control,zone,shown);
                            bool visible=chips.visible>=12&&chips.peak>=8;
                            sawChips|=visible;
                            Debug.Log($"PANE-FLECKS {label} {phase} dt={Time.time-struck:F4} rgb={chips} visible={visible}");
                        }else{
                            var hit=Compare(repeat,control,first?left:right,shown);
                            var kept=Compare(repeat,control,first?right:left,shown);
                            bool isolated=hit.Discernible&&hit.mean>kept.mean+.1f;
                            ok&=isolated;
                            Debug.Log($"PANE-LIGHT {label} {phase} target={(first?"left":"right")} rgb={hit} other={kept} isolated={isolated}");
                        }
                    }
                    if(!first&&!spray){
                        var changed=Compare(intact,shown,left);
                        var nearby=Compare(intact,shown,right);
                        bool readable=changed.Discernible&&(!channel||changed.mean>nearby.mean+.5f);
                        Debug.Log($"PANE-PAIR {label} {phase} target={changed} beside={nearby} readable={readable}");
                        ok&=readable;
                    }
                    File.WriteAllBytes(Path.Combine(folder,label+"-proof-"+phase+".png"),shown.EncodeToPNG());
                    if(first){intact=shown;shown=null;}
                    return ok;
                }finally{
                    t.SetPositionAndRotation(saved.position,saved.rotation);
                    view.fieldOfView=fov;
                    if(shown)UObj.Destroy(shown);
                    if(repeat)UObj.Destroy(repeat);
                    if(control)UObj.Destroy(control);
                }
            }

            // Match the physical grid in room coordinates. Check all active
            // render meshes in the slab, including trim and static batches
            // with no collider. Never count both faces of a box as two panes.
            bool Slab(bool first,ValleyFixture left=null,ValleyFixture right=null)
            {
                var points=new Vector3[channel?3:18];
                int count=0;
                if(channel){
                    for(int y=-1;y<=1;y++)points[count++]=new Vector3(0,y*.146f,0);
                }else{
                    foreach(float x in new[]{-.17f,.17f})
                    foreach(float y in new[]{-.241f,0,.243f})
                    foreach(float d in new[]{-.097f,0,.097f})
                        points[count++]=new Vector3(x+d,y,0);
                }
                var origin=basis.TransformPoint(centre);
                var range=new Bounds(origin,Vector3.one*.85f);
                var toLocal=Matrix4x4.Translate(-centre)*basis.worldToLocalMatrix;
                var vertices=new List<Vector3>();
                var indices=new List<int>();
                int expected=0,other=0,duplicate=0,hidden=0,glass=0,recess=0;
                int tested=0,unreadable=0;
                string detail=null;
                foreach(var filter in UObj.FindObjectsByType<MeshFilter>()){
                    if(!filter||!filter.TryGetComponent<Renderer>(out var draw)||!draw.enabled||
                       draw.forceRenderingOff||draw.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly||
                       (actor.view.cullingMask&(1<<draw.gameObject.layer))==0||!draw.bounds.Intersects(range))continue;
                    var mesh=filter.sharedMesh;
                    if(!mesh)continue;
                    var transform=toLocal*filter.transform.localToWorldMatrix;
                    var mid=transform.MultiplyPoint3x4(mesh.bounds.center);
                    var ext=mesh.bounds.extents;
                    float Span(int k)=>Mathf.Abs(transform[k,0])*ext.x+Mathf.Abs(transform[k,1])*ext.y+
                        Mathf.Abs(transform[k,2])*ext.z;
                    if(Mathf.Abs(mid.x)>Span(0)+(channel?.001f:.268f)||
                       Mathf.Abs(mid.y)>Span(1)+(channel?.147f:.244f)||Mathf.Abs(mid.z)>Span(2)+.255f)continue;
                    if(!mesh.isReadable){
                        if(unreadable++<3)Debug.LogWarning($"PANE-MESH {label} unreadable={mesh.name} add --retain-static-meshes");
                        continue;
                    }
                    tested++;
                    mesh.GetVertices(vertices);
                    for(int i=0;i<vertices.Count;i++)vertices[i]=transform.MultiplyPoint3x4(vertices[i]);
                    int near=0,back=0;
                    float nearest=float.PositiveInfinity;
                    for(int s=0;s<mesh.subMeshCount;s++){
                        if(mesh.GetTopology(s)!=MeshTopology.Triangles)continue;
                        mesh.GetTriangles(indices,s);
                        for(int i=0;i<indices.Count;i+=3){
                            var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                            if(a.x<-.268f&&b.x<-.268f&&c.x<-.268f||a.x>.268f&&b.x>.268f&&c.x>.268f||
                               a.y<-.244f&&b.y<-.244f&&c.y<-.244f||a.y>.244f&&b.y>.244f&&c.y>.244f||
                               a.z<-.255f&&b.z<-.255f&&c.z<-.255f||a.z>.255f&&b.z>.255f&&c.z>.255f)continue;
                            var ab=b-a;var ac=c-a;
                            float area=ab.x*ac.y-ab.y*ac.x;
                            if(Mathf.Abs(area)<1e-10f)continue;
                            for(int j=0;j<count;j++){
                                var v=points[j]-a;
                                float u=(v.x*ac.y-v.y*ac.x)/area;
                                float w=(ab.x*v.y-ab.y*v.x)/area;
                                if(u<0||w<0||u+w>1)continue;
                                float z=a.z+ab.z*u+ac.z*w;
                                if(Mathf.Abs(z)>.255f)continue;
                                if(Mathf.Abs(z)<Mathf.Abs(nearest))nearest=z;
                                if(channel?z<=.045f:Mathf.Abs(z)<=.045f)near|=1<<j;
                                else back|=1<<j;
                            }
                        }
                    }
                    int mask=near|back;
                    if(mask==0)continue;
                    var fixture=filter.GetComponentInParent<ValleyFixture>();
                    bool pane=fixture&&fixture.kind=="glass";
                    if(pane)glass|=mask;
                    recess|=back;
                    if(channel){
                        if(!pane)expected|=near;
                        if(!first||pane)hidden|=near;
                    }else if(fixture&&fixture==left){
                        duplicate|=expected&mask;expected|=mask;
                    }else if(fixture&&fixture==right){
                        duplicate|=other&mask;other|=mask;
                    }else hidden|=mask;
                    if((channel?(!first||pane):(!fixture||fixture!=left&&fixture!=right))&&
                       (detail==null||detail.Length<240))
                        detail+=$" [{draw.name}/{mesh.name} depthMm={nearest*1000:F1} glass={pane} mask={mask:X}]";
                }
                bool ok=unreadable==0&&hidden==0&&duplicate==0&&
                    (channel?expected==(first?7:0):
                    expected==(first?511:0)&&other==(511<<9)&&recess==0);
                Debug.Log($"PANE-MESH {label} whole={first} tested={tested} unknown={unreadable} target={expected:X} beside={other:X} duplicates={duplicate:X} residual={hidden:X} glass={glass:X} recessed={recess:X} detail={detail??"-"} pass={ok}");
                return ok;
            }

            internal bool Glass(bool first,ValleyFixture left,ValleyFixture right)
            {
                var draw=(first?left:right).GetComponentInChildren<MeshRenderer>();
                if(!draw||!draw.sharedMaterial){
                    Debug.LogError($"PANE-PROOF {label} missing {(first?"left":"right")} draw");
                    valid=false;return false;
                }
                var block=new MaterialPropertyBlock();
                draw.GetPropertyBlock(block);
                var mat=draw.sharedMaterial;
                float stock=mat.HasProperty("_Kind")?mat.GetFloat("_Kind"):-1;
                float opacity=mat.HasProperty("_Opacity")?mat.GetFloat("_Opacity"):-1;
                var size=block.GetVector("_PaneSize");
                Debug.Log($"PANE-SURFACE {label} whole={first} shader={mat.shader.name} base={stock:F0} override={block.GetFloat("_Kind"):F0} opacity={opacity:F3} half={size:F4}");
                bool ok=Slab(first,left,right);
                ok&=Picture(first?"0-whole":"3-settled",first,false,draw);
                valid&=ok;
                if(first)struck=Time.time;
                else{
                    scene.ReviewCutFace(0,out int faces);
                    scene.ReviewCutFace(1,out int edges);
                    valid&=sawChips&&faces+edges==0&&Time.time-struck>=1.06f;
                    Debug.Log($"PANE-PROOF {label} glass spray={sawChips} settled={Time.time-struck:F3}s live={faces+edges} pass={valid}");
                }
                return valid;
            }

            internal bool Spray(bool early)
            {
                var face=scene.ReviewCutFace(0,out int faces);
                var edge=scene.ReviewCutFace(1,out int edges);
                float age=Time.time-struck;
                bool timed=early?age>0&&age<.05f:age>=.05f&&age<=.15f;
                bool lit=Picture(early?"1-impact":"2-spray",false,true,face,edge);
                bool ok=timed&&lit&&faces>0&&edges>0;
                valid&=ok;
                Debug.Log($"PANE-AGE {label} age={age:F4} faces={faces} edges={edges} pass={ok}");
                return ok;
            }

            internal bool Channel(bool first,Collider post)
            {
                var at=basis.TransformPoint(centre);
                bool hit=Physics.Raycast(at-basis.forward*.94f,basis.forward,out var sample,.985f,
                    actor.interactionMask,QueryTriggerInteraction.Ignore);
                bool ok=first?hit&&sample.collider==post:!hit;
                ok&=Slab(first);
                ok&=Picture(first?"0-post":"1-opening",first);
                valid&=ok;
                Debug.Log($"PANE-PROOF {label} post whole={first} hit={(hit?sample.collider.name:"-")} pass={valid}");
                return valid;
            }
        }
    }
}
