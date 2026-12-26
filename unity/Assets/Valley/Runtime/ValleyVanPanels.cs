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
        static Material Finish(string key)
        {
            if(finishes.TryGetValue(key,out var cached)&&cached)return cached;
            var paint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Color32 color=key switch {
                "Paint"=>new Color32(184,191,194,255),
                "Pearl"=>new Color32(228,226,217,255),
                "Trim"=>new Color32(83,85,84,255),
                "Liner"=>new Color32(46,48,48,255),
                "Chrome"=>new Color32(190,196,202,255),
                "Ruby"=>new Color32(176,9,24,255),
                "Clear"=>new Color32(216,216,206,255),
                _=>new Color32(29,32,34,255)};
            paint.color=color;
            paint.SetFloat("_Cull",0);
            paint.SetFloat("_Smoothness",key switch{"Liner"=>.22f,"Trim"=>.38f,"Seal"=>.27f,"Paint" or "Pearl"=>.58f,_=>.77f});
            paint.SetFloat("_Metallic",key=="Chrome"?.72f:key=="Paint"?.24f:.08f);
            finishes[key]=paint;
            return paint;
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
                "Starex door front left"=>"Left",
                "Starex door front right"=>"Right",
                "Starex door sliding right"=>"Slider",
                _=>"Body"};
            bool found=false;
            foreach(var panel in panels){
                if(!panel.name.StartsWith(group+"_"))continue;
                var style=panel.name.Substring(group.Length+1);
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
