using System.IO;
using System.Text;
using UnityEngine;
namespace ValleyCamcorder
{
    internal sealed partial class ValleyHumanLab
    {
        // Only in the offline lab. Inspect surface IDs on the same pose as the photograph.
        // Raw coverage before AA, materials, shadowing and scene depth, not a GPU readback.
        // Verify the live channels on the articulated body, not just the
        // resource file. Report how far the old object projection would swim.
        internal bool InspectClothAnchors(int style){
            int checkedParts=0,vertices=0,invalid=0;
            float drift=0,stationary=0;
            var anchors=new System.Collections.Generic.List<Vector3>();
            var baked=new Mesh();
            try{
                foreach(string name in new[]{"Najin arm_left","Najin arm_right","Najin shirt","Najin shorts","Najin shoe_left","Najin shoe_right"}){
                    var part=rig.FieldBody.Find(name);
                    if(!part){invalid++;continue;}
                    bool found=false;
                    foreach(var skin in part.GetComponentsInChildren<SkinnedMeshRenderer>()){
                        if(!skin.enabled||!skin.sharedMesh||skin.forceRenderingOff)continue;
                        var source=skin.sharedMesh;
                        if(!source.isReadable){invalid++;continue;}
                        source.GetUVs(3,anchors);
                        if(anchors.Count!=source.vertexCount){invalid++;continue;}
                        baked.Clear();skin.BakeMesh(baked,true);
                        var posed=baked.vertices;var bind=source.vertices;
                        if(posed.Length!=bind.Length){invalid++;continue;}
                        for(int j=0;j<bind.Length;j++){
                            var uv=anchors[j];
                            if(!(uv.x>2)||!float.IsFinite(uv.y)||!float.IsFinite(uv.z)){invalid++;continue;}
                            stationary=Mathf.Max(stationary,(uv-ValleyNajinAssets.ClothAnchor(bind[j])).sqrMagnitude);
                            drift=Mathf.Max(drift,(uv-ValleyNajinAssets.ClothAnchor(posed[j])).sqrMagnitude);
                        }
                        found=true;checkedParts++;vertices+=anchors.Count;
                    }
                    if(!found)invalid++;
                }
            }finally{Destroy(baked);}
            bool ok=invalid==0&&vertices>0&&checkedParts>=6&&drift>.0001f&&stationary<1e-9f;
            Debug.Log($"HUMAN WEAVE style={style} parts={checkedParts} vertices={vertices} invalid={invalid} maxOldUV={Mathf.Sqrt(drift):F6} maxBindUV={Mathf.Sqrt(stationary):F6} pass={ok}");
            return ok;
        }
        // Bind changes must be checked on the deformed part. A global
        // maximum can come from an unrelated eyelash or the far shirt hem.
        struct BindRegion{
            int samples,over25,over3,over10,worst;
            float peak;
            internal void Add(float stretch,int triangle){
                samples++;
                if(stretch>2.5f)over25++;
                if(stretch>3)over3++;
                if(stretch>10)over10++;
                if(stretch>peak){peak=stretch;worst=triangle;}
            }
            internal void Report(int tick,string label){
                Debug.Log($"HUMAN BIND tick={tick} part={label} triangles={samples} peak={peak:F4} tri={worst} over2.5={over25} over3={over3} over10={over10}");
            }
        }
        internal void CaptureClothCut(string folder,int tick){
            int w=view.pixelWidth,h=view.pixelHeight,y0=tick>=100?0:h/2;
            if(w<1||h<2)return;
            var baked=new Mesh();
            var chart=new Texture2D(w,h-y0,TextureFormat.RGBA32,false);
            var legend=new StringBuilder("id,part,mesh,submesh,triangles\n");
            var stretched=new StringBuilder("id,triangle,stretch,areaRatio,x,y,z\n");
            var pixels=new Color32[w*(h-y0)];
            var invDepth=new float[pixels.Length];
            BindRegion backOfHead=default,frontOfHead=default,shirt=default,chest=default;
            BindRegion nape=default,throat=default;
            int part=0;
            try{
                foreach(var r in rig.FieldBody.GetComponentsInChildren<Renderer>()){
                    if(!r.enabled||r.forceRenderingOff||r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly||
                    (view.cullingMask&(1<<r.gameObject.layer))==0)continue;
                    Mesh source,shape;
                    if(r is SkinnedMeshRenderer skin&&skin.sharedMesh&&skin.sharedMesh.isReadable){
                        source=skin.sharedMesh;
                        baked.Clear();
                        skin.BakeMesh(baked,true);shape=baked;
                    }else if(r.name=="Inner skin"&&r.TryGetComponent<MeshFilter>(out var mf)&&mf.sharedMesh&&mf.sharedMesh.isReadable){
                        source=shape=mf.sharedMesh;
                    }else continue;
                    var v=shape.vertices;var n=shape.normals;
                    var rest=source.vertices;
                    var posed=shape.vertices;
                    var matrix=r.transform.localToWorldMatrix;
                    var normalMatrix=matrix.inverse.transpose;
                    var dot=new float[v.Length];
                    var eye=view.transform.position;
                    for(int i=0;i<v.Length;i++){
                        var p=matrix.MultiplyPoint3x4(v[i]);
                        dot[i]=i<n.Length?Vector3.Dot(normalMatrix.MultiplyVector(n[i]).normalized,(eye-p).normalized):0;
                        var vp=view.WorldToViewportPoint(p);
                        v[i]=new Vector3(vp.x*w,(1-vp.y)*h-y0,vp.z>=view.nearClipPlane?1/vp.z:0);
                    }
                    for(int s=0;s<shape.subMeshCount;s++){
                        int[] tris=shape.GetTriangles(s);
                        bool headSurface=source.name.StartsWith("ValleyMesh-14-62",System.StringComparison.Ordinal);
                        bool shirtSurface=source.name.StartsWith("ValleyMesh-7-52",System.StringComparison.Ordinal);
                        bool bodySurface=source.name.StartsWith("ValleyMesh-1-52",System.StringComparison.Ordinal);
                        bool sleeve=source.name.StartsWith("ValleyMesh-8-52",System.StringComparison.Ordinal)||source.name.StartsWith("ValleyMesh-9-52",System.StringComparison.Ordinal);
                        part++;
                        legend.AppendLine($"{part},{r.name},{source.name},{s},{tris.Length/3}");
                        for(int t=0;t<tris.Length;t+=3){
                            int i=tris[t],j=tris[t+1],k=tris[t+2];
                            var a=v[i];var b=v[j];var c=v[k];
                            if(a.z*b.z*c.z<=0)continue;
                            if(tick>=100){
                                var area=Vector3.Cross(rest[j]-rest[i],rest[k]-rest[i]).magnitude;
                                float e1=(posed[i]-posed[j]).sqrMagnitude/Mathf.Max(.000001f,(rest[i]-rest[j]).sqrMagnitude);
                                float e2=(posed[j]-posed[k]).sqrMagnitude/Mathf.Max(.000001f,(rest[j]-rest[k]).sqrMagnitude);
                                float e3=(posed[i]-posed[k]).sqrMagnitude/Mathf.Max(.000001f,(rest[i]-rest[k]).sqrMagnitude);
                                float peak=Mathf.Sqrt(Mathf.Max(e1,Mathf.Max(e2,e3)));
                                if(area>1e-7f){
                                    if(headSurface){
                                        if(rest[i].z<-.040f&&rest[j].z<-.040f&&rest[k].z<-.040f)backOfHead.Add(peak,t/3);
                                        else frontOfHead.Add(peak,t/3);
                                        var mid=(rest[i]+rest[j]+rest[k])/3;
                                        if(mid.y>1.33f&&mid.y<1.39f&&mid.x*mid.x+(mid.z-.016f)*(mid.z-.016f)<.06f*.06f)
                                            nape.Add(peak,t/3);
                                    }else if(shirtSurface||bodySurface){
                                        float height=(rest[i].y+rest[j].y+rest[k].y)/3;
                                        if(bodySurface&&height>1.218f&&height<1.29f)throat.Add(peak,t/3);
                                        if(height>=.99f&&height<=1.13f){
                                            if(shirtSurface)shirt.Add(peak,t/3);
                                            else chest.Add(peak,t/3);
                                        }
                                    }
                                }
                                if(area>1e-7f&&peak>2.5f){
                                    var areaRatio=Vector3.Cross(posed[j]-posed[i],posed[k]-posed[i]).magnitude/area;
                                    var centre=(a+b+c)/3;
                                    stretched.AppendLine(System.FormattableString.Invariant($"{part},{t/3},{peak:F2},{areaRatio:F2},{centre.x:F1},{centre.y:F1},{1/centre.z:F4}"));
                                }
                            }
                            int minY=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))));
                            int maxY=Mathf.Min(h-y0-1,Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))));
                            if(minY>maxY)continue;
                            int minX=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))));
                            int maxX=Mathf.Min(w-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
                            float det=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y);
                            if(Mathf.Abs(det)<.00001f)continue;
                            for(int y=minY;y<=maxY;y++)for(int x=minX;x<=maxX;x++){
                                float u=((b.y-c.y)*(x+.5f-c.x)+(c.x-b.x)*(y+.5f-c.y))/det;
                                float q=((c.y-a.y)*(x+.5f-c.x)+(a.x-c.x)*(y+.5f-c.y))/det;
                                float d=1-u-q;
                                if(u<0||q<0||d<0)continue;
                                float z=u*a.z+q*b.z+d*c.z;
                                int at=(h-y0-1-y)*w+x;
                                if(z<=invDepth[at])continue;
                                invDepth[at]=z;
                                float face=(u*a.z*dot[i]+q*b.z*dot[j]+d*c.z*dot[k])/z;
                                pixels[at]=new Color32((byte)part,(byte)Mathf.Clamp(Mathf.RoundToInt(127*face+128),1,255),(byte)((i>=800&&sleeve)?255:0),255);
                            }
                        }
                    }
                }
                chart.SetPixels32(pixels);chart.Apply(false);
                File.WriteAllBytes(Path.Combine(folder,$"Cloth-ID-{tick}.png"),chart.EncodeToPNG());
                File.WriteAllText(Path.Combine(folder,$"Cloth-ID-{tick}.csv"),legend.ToString());
                if(tick>=100){
                    File.WriteAllText(Path.Combine(folder,$"Cloth-Area-{tick}.csv"),stretched.ToString());
                    backOfHead.Report(tick,"rearHead");
                    frontOfHead.Report(tick,"otherHead");
                    shirt.Report(tick,"shirt");
                    chest.Report(tick,"torso");
                    nape.Report(tick,"nape");
                    throat.Report(tick,"throat");
                }
                Debug.Log($"HUMAN CUT frame={tick} parts={part} width={w} top={y0} height={h-y0}");
            }finally{Destroy(baked);Destroy(chart);}
        }
    }
}
