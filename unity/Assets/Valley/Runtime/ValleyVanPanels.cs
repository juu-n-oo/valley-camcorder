using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Shared Blender panels in the vehicle's rest frame. Each fixture retains
    // its own animation pivot, collider, damage history and glass children.
    internal static class ValleyVanPanels
    {
        static readonly Dictionary<string,Material> finishes=new();
        static MeshFilter[] panels;
        static Vector3 axes;
        // Only a locally bent skin needs close-spaced vertices. This includes
        // the original four-corner registration and its rubber frame. Intact
        // panels and all other cars keep their authored streams.
        static readonly Dictionary<Mesh,Mesh> bendable=new();
        static readonly Dictionary<string,Mesh> backs=new();
        static void BindBendingSurface(ValleyFixture owner)
        {
            if(backs.Count==0)
                foreach(var dense in Resources.LoadAll<Mesh>("SVXBacking"))
                    backs[dense.name]=dense;
            foreach(var part in owner.GetComponentsInChildren<MeshFilter>(true)){
                var original=part.sharedMesh;
                if(!original||bendable.ContainsKey(original))continue;
                string key=original.name;
                const string suffix=" / sealed";
                if(key.EndsWith(suffix,System.StringComparison.Ordinal))
                    key=key.Substring(0,key.Length-suffix.Length);
                else if(owner.name=="Starex tailgate"&&key.EndsWith("-0",System.StringComparison.Ordinal))
                    continue; // This trim template also retires the old wiper.
                if(backs.TryGetValue(key,out var dense)&&dense&&
                   dense.vertexCount>original.vertexCount&&
                   (dense.bounds.center-original.bounds.center).sqrMagnitude<1e-6f&&
                   (dense.bounds.size-original.bounds.size).sqrMagnitude<1e-6f)
                    bendable[original]=dense;
            }
        }
        internal static Mesh Bendable(Mesh original)=>
            bendable.TryGetValue(original,out var dense)&&dense?dense:original;

        static Material Finish(string key)
        {
            if(finishes.TryGetValue(key,out var cached)&&cached)return cached;
            // The inherited front clip and roof use this exact shader. Match
            // their direct, shadowed and reflected light on the new panels.
            int finish=key switch{"Apron"=>52,"Ruby"=>53,"Clear"=>54,"Paint"=>55,"Pearl"=>56,"Trim"=>57,_=>0};
            var source=finish==0?null:Shader.Find("Valley/Starex Reference Surface");
            if(source){
                var coat=new Material(source);
                coat.SetInt("_Kind",finish);
                finishes[key]=coat;
                return coat;
            }
            var paint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Color32 color=key switch {
                "Paint"=>new Color32(184,191,194,255),
                "Pearl"=>new Color32(228,226,217,255),
                "Trim"=>new Color32(83,85,84,255),
                "Liner"=>new Color32(46,48,48,255),
                "Gold"=>new Color32(223,164,54,255),
                "Cowl"=>new Color32(46,49,51,255),
                "Chrome"=>new Color32(190,196,202,255),
                "Ruby"=>new Color32(176,9,24,255),
                "Clear"=>new Color32(216,216,206,255),
                _=>new Color32(29,32,34,255)};
            paint.color=color;
            paint.SetFloat("_Cull",0);
            paint.SetFloat("_Smoothness",key switch{"Liner" or "Cowl"=>.22f,"Gold"=>.42f,"Trim"=>.38f,"Seal"=>.27f,"Paint" or "Pearl"=>.58f,_=>.77f});
            paint.SetFloat("_Metallic",key=="Chrome"?.72f:key=="Paint"?.24f:.08f);
            finishes[key]=paint;
            return paint;
        }

        internal static bool IsPanelPaint(Material material)=>
            (finishes.TryGetValue("Paint",out var baseCoat)&&baseCoat==material)||
            (finishes.TryGetValue("Pearl",out var pearlCoat)&&pearlCoat==material);

        // The original baked map combines vinyl, lettering and window seals in
        // the same submesh. Retire only the superseded artwork, preserving the
        // source arrays, collider and the independent weatherstrip geometry.
        static readonly Dictionary<Mesh,Mesh> refinished=new();
        static void RemoveLegacyArtwork(ValleyFixture owner,Vector3 pivot,bool rear){
            foreach(var filter in owner.GetComponentsInChildren<MeshFilter>(true)){
                if(filter.GetComponentInParent<ValleyFixture>()!=owner)continue;
                var src=filter.sharedMesh;
                if(!src||!src.isReadable)continue;
                if(refinished.TryGetValue(src,out var copy)&&copy){
                    filter.sharedMesh=copy;
                    continue;
                }
                // Material slots from starex-refine24.py. The plain slot
                // contains both the old wiper arm and the gasket on the liftgate.
                var render=filter.GetComponent<MeshRenderer>();
                if(!render||!render.sharedMaterial)continue;
                var material=render.sharedMaterial;
                int kind=material.HasProperty("_Kind")?material.GetInt("_Kind"):-1;
                bool plain=kind==0||src.name.EndsWith("-0",System.StringComparison.Ordinal);
                bool emblem=!rear&&(kind==45||src.name.EndsWith("-45",System.StringComparison.Ordinal));
                if(!plain&&!emblem)continue;
                var vertices=src.vertices;
                bool Superseded(int index){
                    var p=vertices[index]+pivot;
                    if(rear)return Mathf.Abs(p.x)<.32f&&p.y>1.275f&&p.y<1.47f&&p.z>2.218f;
                    if(emblem)return p.z>-.89f&&p.z<-.75f&&p.y>1.20f&&p.y<1.23f;
                    if(p.y>.75f&&p.y<.78f&&p.z>-.86f&&p.z<-.62f)return true;
                    // Match the eight corners rather than a rectangular region.
                    // This leaves the glass seal and window frame intact.
                    return Corner(-.764f,.95f)||Corner(-.994f,1.06f)||Corner(-.904f,1.28f)||
                        Corner(-.684f,1.15f)||Corner(-.684f,.95f)||Corner(-1.024f,1.20f)||Corner(-1.034f,1.30f);
                    bool Corner(float z,float h)=>Mathf.Abs(p.z-z)<.001f&&Mathf.Abs(p.y-h)<.001f;
                }
                var triangles=src.triangles;
                int kept=0;
                for(int i=0;i<triangles.Length;i+=3){
                    if(Superseded(triangles[i])&&Superseded(triangles[i+1])&&Superseded(triangles[i+2]))continue;
                    for(int k=0;k<3;k++)triangles[kept++]=triangles[i+k];
                }
                if(kept==triangles.Length)continue;
                if(kept==0){render.forceRenderingOff=true;continue;}
                copy=Object.Instantiate(src);
                copy.SetTriangles(triangles,0,kept,0,false);
                copy.name=src.name+" / sealed";
                filter.sharedMesh=copy;
                refinished[src]=copy;
            }
        }

        internal static bool Fit(ValleyFixture owner,Vector3 pivot,bool pearl)
        {
            if(panels==null||panels.Length==0||!panels[0]){
                var prefab=Resources.Load<GameObject>("SVXPanels");
                if(!prefab)return false;
                panels=prefab.GetComponentsInChildren<MeshFilter>();
                // Reading sharedMesh bypasses FBX wrapper transforms. Orient
                // both horizontal axes from labelled panels in mesh space.
                axes=Vector3.one;
                foreach(var part in panels){
                    var p=part.sharedMesh.bounds.center;
                    if(part.name=="Tail_Ruby")axes.z=Mathf.Sign(p.z);
                    if(part.name=="Left_Paint")axes.x=Mathf.Sign(p.x);
                }
            }
            string group=owner.name switch {
                "Starex tailgate"=>"Tail",
                "Starex hood"=>"Hood",
                "Starex door front left"=>"Left",
                "Starex door front right"=>"Right",
                "Starex door sliding right"=>"Slider",
                _=>"Body"};
            if(group is "Left" or "Right" or "Tail")
                RemoveLegacyArtwork(owner,pivot,group=="Tail");
            if(group is "Left" or "Right" or "Slider" or "Tail")BindBendingSurface(owner);
            bool found=false;
            foreach(var panel in panels){
                if(!panel.name.StartsWith(group+"_"))continue;
                var style=panel.name.Substring(group.Length+1);
                if(style.EndsWith("_L",System.StringComparison.Ordinal)||style.EndsWith("_R",System.StringComparison.Ordinal))
                    style=style.Substring(0,style.Length-2);
                var go=new GameObject(panel.name);
                go.transform.SetParent(owner.transform,false);
                go.transform.localPosition=-pivot;
                go.transform.localScale=axes;
                go.AddComponent<MeshFilter>().sharedMesh=panel.sharedMesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=Finish(pearl&&style=="Paint"?"Pearl":style);
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                found=true;
            }
            return found;
        }
    }
}
