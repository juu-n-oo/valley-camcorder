using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal static class IndexFit
    {
        internal static readonly int[] Clothes=new int[11], Cycle=new int[10];
        internal static readonly Color[] Paint={Color.white,new Color32(38,111,228,255),new Color32(242,56,71,255),
            new Color32(255,215,48,255),new Color32(74,211,158,255),new Color32(255,145,191,255),new Color32(37,38,50,255)};
        internal static int ArmoredHit(int points)=>points<=0?0:
            Mathf.Max(1,Mathf.RoundToInt(points*(Clothes[10] switch{1=>.8f,2=>.6f,_=>1f})));
        static readonly Dictionary<int,Mesh> models=new();
        internal static Mesh Model(int id){
            if(!models.TryGetValue(id,out var found)||!found)
                foreach(var mesh in Resources.LoadAll<Mesh>("ValleyMap/Fitting"))
                    models[int.Parse(mesh.name.Split('-')[1])]=mesh;
            return models[id];
        }
        internal static MeshRenderer Add(Transform parent,string key,int id,Vector3 position){
            var t=new GameObject(key).transform;
            t.SetParent(parent,false);
            t.localPosition=position;
            t.gameObject.layer=parent.gameObject.layer;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=Model(id);
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=ValleyYunmi.Colour;
            return renderer;
        }
        internal static void Tint(Renderer r,Color color){
            var block=new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor",color);
            r.SetPropertyBlock(block);
        }

        // The source scan is continuous across the collar. Separate faces, keeping
        // shared boundary vertices, normals and skin weights identical in both draws.
        internal static void SplitFootwear(SkinnedMeshRenderer renderer,Mesh mesh){
            var points=mesh.vertices;var color=mesh.colors;var indices=mesh.triangles;
            var shoe=new List<int>(indices.Length);var sock=new List<int>();
            for(int i=0;i<indices.Length;i+=3){
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                var p=(points[a]+points[b]+points[c])/3;
                var dye=(color[a]+color[b]+color[c])/3;
                // Preserve the white laces on the toe and the pink tongue.
                bool knit=p.y>.19f||p.y>.11f&&p.z<.086f&&dye.r-dye.g<.06f;
                var target=knit?sock:shoe;
                target.Add(a);target.Add(b);target.Add(c);
            }
            // Keep the ribbed cuff shading in rest space, so the knit travels with the ankle.
            for(int i=0;i<points.Length;i++){
                var p=points[i];
                // Store the leather mask on the original scan. Cream laces and
                // the dark outsole keep their local contrast in every palette.
                var source=color[i];
                float leather=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.022f,.107f,source.r-source.g));
                float upper=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.028f,.054f,p.y));
                color[i].a=leather*upper;
                if(p.y<.152f)continue;
                float fibre=Mathf.Sin(760*p.y)*.021f+Mathf.Cos(490*p.x+230*p.z)*.037f;
                float cuff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.167f,.198f,p.y));
                color[i]*=1+fibre-.085f*cuff*(.5f+.5f*Mathf.Cos(710*p.x));
            }
            mesh.colors=color;
            mesh.subMeshCount=2;
            mesh.SetTriangles(shoe,0,false);mesh.SetTriangles(sock,1,false);
            renderer.sharedMaterials=new[]{renderer.sharedMaterial,renderer.sharedMaterial};
        }
        internal static void Dress(Transform root,Transform[] bones,bool armsOnly=false){
            foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                // Physics copies are direct children named for the original part.
                var name=r.transform.parent==root?r.name:r.transform.parent.name;
                int shoulder=r.sharedMesh.GetBlendShapeIndex("Uncovered shoulder");
                if(shoulder>=0)r.SetBlendShapeWeight(shoulder,Clothes[1]==0?0:100);
                bool sleeve=name.StartsWith("Najin sleeve_");
                if(sleeve)r.enabled=Clothes[1]==0;
                if(sleeve||name=="Najin shirt")Tint(r,Paint[Clothes[1]>0?Clothes[1]:Clothes[0]]);
                if(name=="Najin shorts")Tint(r,Clothes[2]==0?Color.white:Paint[Clothes[2]]);
                if(name.StartsWith("Najin shoe_")){
                    var block=new MaterialPropertyBlock();
                    for(int part=0;part<2;part++){
                        r.GetPropertyBlock(block,part);
                        int dye=Clothes[7+part];
                        block.SetColor("_BaseColor",part==0||dye==0?Color.white:Paint[dye]*1.06f);
                        Color leather=part==0&&dye!=0?Paint[dye]*1.6f:Color.white;
                        block.SetColor("_ShoeTint",leather);
                        r.SetPropertyBlock(block,part);
                    }
                }
            }
            void Fit(int bone,int category,int id,Vector3 at,string suffix=""){
                var t=bones[bone].Find("Index "+category+suffix);
                int color=Clothes[category];
                if(!t&&color==0)return;
                if(!t)t=Add(bones[bone],"Index "+category+suffix,id,at).transform;
                if(category==3){
                    // Anchor the folded brim to the actual mask, helmet or hood.
                    // The mascots use the 0.8 scale patrol head under this bone,
                    // while Najin's larger hair shell sits in the native frame.
                    bool plain=FieldUniform.Role==FieldRole.Najin;
                    t.localPosition=plain?at:FieldUniform.HelmetWorn?new Vector3(0,.176f,0):
                        FieldUniform.HoodWorn?new Vector3(0,.199f,-.026f):new Vector3(0,.175f,0);
                    t.localScale=plain?new Vector3(1.075f,1.14f,1.12f):FieldUniform.HelmetWorn?new Vector3(1.042f,1.052f,.95f):
                        FieldUniform.HoodWorn?new Vector3(1.106f,1.141f,1.025f):new Vector3(.956f,1.17f,.82f);
                }
                if(category==9){
                    bool plain=FieldUniform.Role==FieldRole.Najin;
                    t.localScale=plain?new Vector3(1.04f,1,1.07f):FieldUniform.HelmetWorn?new Vector3(1.028f,1,.948f):
                        FieldUniform.HoodWorn?new Vector3(1.14f,1,1.08f):new Vector3(.902f,1,.798f);
                    // Stop at the cap's lower seam. A narrow overlap between
                    // the folded brim and the band covers the animated gap.
                    t.localPosition=plain?new Vector3(0,Clothes[3]>0?.191f:.209f,.003f):
                        FieldUniform.HelmetWorn?new Vector3(0,.142f,0):
                        FieldUniform.HoodWorn?new Vector3(0,.165f,-.026f):new Vector3(0,.141f,0);
                }
                t.gameObject.SetActive(color!=0);
                Tint(t.GetComponent<Renderer>(),Paint[color]);
            }
            if(!armsOnly||root.Find("Najin arm_left"))Fit(4,4,5,new(-.039f,-.146f,.007f));
            if(armsOnly)return;
            FieldUniform.Dress(root,bones);
            Fit(2,3,4,new(0,.233f,.021f));
            Fit(2,9,8,new(0,.209f,.021f));
            Fit(2,5,6,new(.187f,.032f,.049f));
            Fit(2,5,6,new(-.187f,.032f,.049f),"L");
            Fit(16,6,7,new(0,.016f,.022f));
        }
    }

}
