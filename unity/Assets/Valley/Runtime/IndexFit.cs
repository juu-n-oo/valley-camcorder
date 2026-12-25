using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal static class IndexFit
    {
        internal static readonly int[] Clothes=new int[11], Cycle=new int[9];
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
                        block.SetColor("_BaseColor",dye==0?Color.white:Paint[dye]*(part==0?1.6f:1.06f));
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
                    // The visor sits below the helmet rim. A hood needs extra crown clearance.
                    t.localPosition=at+Vector3.up*(FieldUniform.HelmetWorn?-.035f:FieldUniform.HoodWorn?.016f:0);
                    t.localScale=FieldUniform.HelmetWorn?new Vector3(1,.93f,1.09f):
                        FieldUniform.HoodWorn?new Vector3(1.13f,1.16f,1.16f):new Vector3(1.075f,1.14f,1.12f);
                }
                if(category==9){
                    t.localScale=new(1.04f,1,1.07f);
                    t.localPosition=at-Vector3.up*(FieldUniform.HelmetWorn?.048f:Clothes[3]>0?.018f:0);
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

    public sealed partial class ValleyBicycle
    {
        int[] finish;
        internal void RandomFinish(){
            finish=new int[9];
            for(int i=0;i<finish.Length;i++)finish[i]=Random.Range(0,i==3?3:i==5?2:7);
            ApplyFinish();
        }
        internal void KeepFinish()=>finish=(int[])IndexFit.Cycle.Clone();
        MeshFilter shell;
        Light rearLamp;
        readonly Dictionary<MeshFilter,Color[]> stock=new();
        void MountBasket(){
            var basket=Part("basket").transform;
            foreach(var f in basket.GetComponentsInChildren<MeshFilter>(true))f.gameObject.SetActive(false);
            // Keep the original lever and brake endpoints. The two housings
            // now run through the space behind the backing plate.
            for(int side=0;side<2;side++){
                var f=Part(side==0?"right_cable":"left_cable").GetComponentInChildren<MeshFilter>();
                f.sharedMesh=IndexFit.Model(10+side);
                if(f.TryGetComponent<MeshCollider>(out var hit))hit.sharedMesh=f.sharedMesh;
            }
            basket.localPosition=new Vector3(0,.061f,0);
            shell=IndexFit.Add(basket,"Moulded shell",0,Vector3.zero).GetComponent<MeshFilter>();
            IndexFit.Add(basket,"Clamp",3,Vector3.zero);
            var box=shell.gameObject.AddComponent<BoxCollider>();
            box.center=new(0,0,-.155f);
            box.size=new(.303f,.19f,.206f);
            var lamp=new GameObject("Rear lens").transform;
            lamp.SetParent(Part("backrest").transform,false);
            lamp.localPosition=new(0,.73f,.51f);
            rearLamp=lamp.gameObject.AddComponent<Light>();
            rearLamp.type=LightType.Point;
            rearLamp.range=.48f;
            rearLamp.shadows=LightShadows.None;
            ApplyFinish();
        }
        internal void ApplyFinish(){
            var options=finish??IndexFit.Cycle;
            shell.sharedMesh=IndexFit.Model(options[0]%3);
            IndexFit.Tint(shell.GetComponent<Renderer>(),IndexFit.Paint[new[]{3,1,2,4,5,1,6}[options[0]]]);
            foreach(var b in beads)b.node.gameObject.SetActive(options[5]==0);
            UpdateBeads(0,0);
            foreach(var f in Part("backrest").GetComponentsInChildren<MeshFilter>(true)){
                if(!f.sharedMesh.name.StartsWith("ValleyMesh-5519-"))continue;
                var lens=f.GetComponent<Renderer>();
                var block=new MaterialPropertyBlock();
                lens.GetPropertyBlock(block);
                block.SetColor("_EmissionColor",options[3]==0?Color.black:options[3]==1?Color.red*2:new Color(2,.5f,0));
                lens.SetPropertyBlock(block);
            }
            rearLamp.enabled=options[3]!=0;
            rearLamp.color=options[3]==1?Color.red:new Color(1,.35f,.02f);
            rearLamp.intensity=1.6f;
            void PaintPart(string key,int category){
                var part=Part(key);
                int choice=options[category];
                foreach(var f in part.GetComponentsInChildren<MeshFilter>(true)){
                    if(f.GetComponentInParent<ValleyBicyclePart>(true)!=part)continue;
                    if(!stock.TryGetValue(f,out var original)){
                        if(choice==0)continue;
                        stock[f]=original=f.sharedMesh.colors;
                    }
                    var colors=(Color[])original.Clone();
                    var points=category==2?f.sharedMesh.vertices:null;
                    for(int i=0;i<colors.Length&&choice>0;i++){
                        var c=colors[i];
                        if(category==2&&Mathf.Sqrt(points[i].y*points[i].y+points[i].z*points[i].z)<.183f)continue;
                        if(category==6&&choice!=6&&c.maxColorComponent>.5f)continue;
                        if(category==8&&c.maxColorComponent-Mathf.Min(c.r,c.g,c.b)<.14f)continue;
                        if(category==4&&c.maxColorComponent<.38f)continue;
                        colors[i]=IndexFit.Paint[choice]*(.67f+.33f*c.maxColorComponent);
                    }
                    f.mesh.colors=colors;
                }
            }
            PaintPart("siren",1);
            Part("siren").transform.localScale=options[1]==0?Vector3.one:options[1]%2==1?new(.86f,1.2f,1.15f):new(1.13f,.86f,.95f);
            PaintPart("front_rim",2);PaintPart("rear_rim",2);
            PaintPart("training_left",4);PaintPart("training_right",4);
            PaintPart("saddle",6);PaintPart("chain_cover",7);PaintPart("frame",8);
        }
    }
}
