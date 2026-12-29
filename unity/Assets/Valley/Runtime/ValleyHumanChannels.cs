using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ValleyCamcorder
{
    // In-memory replacements used only by --human-lab. A change of view,
    // actor or selected bone always restores the original mesh and materials.
    internal sealed class ValleyHumanChannels
    {
        struct Original {
            internal Renderer target;
            internal Material[] materials;
            internal MeshFilter filter;
            internal Mesh mesh,copy;
        }
        readonly List<Original> instances=new();
        readonly Dictionary<Material,Material> clones=new();
        internal static readonly string[] Names={"LIT","WIRE","NORMAL","ALBEDO","WEIGHT","LOBE","SKY SH","WRAP","WATER","DIRT"};
        internal int View { get; private set; }
        internal string Hint=>View switch{
            1=>"Triangle edges, no surface fill",
            2=>"World normals. No tangent map.",
            3=>"Base paint, excluding face stamps",
            4=>"Selected bone    blue 0 / red 1",
            5=>"Equivalent roughness of coat lobe",
            6=>"Ambient probe, not a baked AO map",
            7=>"Wrapped diffuse, no diffusion pass",
            8=>"Current wetness with drying waterline",
            9=>"Dry dust in orange, mud in violet",
            _=>"Runtime materials"
        };

        internal void Restore(){
            foreach(var saved in instances){
                if(saved.target){
                    saved.target.sharedMaterials=saved.materials;
                    if(saved.copy){
                        if(saved.filter)saved.filter.sharedMesh=saved.mesh;
                        else if(saved.target is SkinnedMeshRenderer skin)skin.sharedMesh=saved.mesh;
                    }
                }
                if(saved.copy)Object.Destroy(saved.copy);
            }
            foreach(var mat in clones.Values)if(mat)Object.Destroy(mat);
            clones.Clear();instances.Clear();View=0;
        }

        static bool Attached(Transform part,Transform target,Transform[] joints){
            while(part){
                if(part==target)return true;
                if(System.Array.IndexOf(joints,part)>=0)return false;
                part=part.parent;
            }
            return false;
        }
        static Color32[] Weights(Renderer r,Mesh original,Transform[] joints,int joint){
            var answer=new Color32[original.vertexCount];
            var selected=joints[joint];
            if(r is SkinnedMeshRenderer skin){
                var bones=skin.bones;
                var matches=new bool[bones.Length];
                for(int i=0;i<matches.Length;i++)matches[i]=Attached(bones[i],selected,joints);
                var input=original.boneWeights;
                bool Match(int k)=>k>=0&&k<matches.Length&&matches[k];
                for(int i=0;i<input.Length;i++){
                    var b=input[i];
                    float w=(Match(b.boneIndex0)?b.weight0:0)+(Match(b.boneIndex1)?b.weight1:0)
                        +(Match(b.boneIndex2)?b.weight2:0)+(Match(b.boneIndex3)?b.weight3:0);
                    answer[i]=new Color(Mathf.Clamp01(w),0,0,1);
                }
            }else if(Attached(r.transform,selected,joints)){
                for(int i=0;i<answer.Length;i++)answer[i]=new Color32(255,0,0,255);
            }
            return answer;
        }
        static void Wire(Mesh mesh){
            for(int i=0;i<mesh.subMeshCount;i++){
                if(mesh.GetTopology(i)!=MeshTopology.Triangles)continue;
                var a=mesh.GetTriangles(i);
                var lines=new int[a.Length*2];
                for(int k=0;k<a.Length;k+=3){
                    lines[2*k]=lines[2*k+5]=a[k];
                    lines[2*k+1]=lines[2*k+2]=a[k+1];
                    lines[2*k+3]=lines[2*k+4]=a[k+2];
                }
                mesh.SetIndices(lines,MeshTopology.Lines,i,false);
            }
        }
        internal void Apply(int channel,Transform root,Transform[] joints,int joint,params Transform[] extra){
            Restore();
            if(channel==0||!root)return;
            Shader inspector=Resources.Load<Shader>("HumanDiagnostics");
            if(!inspector||!inspector.isSupported){Debug.LogError("HUMAN diagnostic material missing");return;}
            var renders=new List<Renderer>();
            root.GetComponentsInChildren(true,renders);
            foreach(var other in extra)
                if(other&&!other.IsChildOf(root))renders.AddRange(other.GetComponentsInChildren<Renderer>(true));
            foreach(var r in renders){
                if(!(r is MeshRenderer||r is SkinnedMeshRenderer))continue;
                var filter=r.GetComponent<MeshFilter>();
                var skin=r as SkinnedMeshRenderer;
                var source=skin?skin.sharedMesh:filter?filter.sharedMesh:null;
                if(!source||!r.enabled||r.forceRenderingOff)continue;
                var materials=r.sharedMaterials;
                var save=new Original{target=r,materials=materials,mesh=source,filter=filter};
                if(channel==1||channel==4){
                    if(!source.isReadable)continue;
                    save.copy=Object.Instantiate(source);
                    if(channel==1)Wire(save.copy);
                    else save.copy.colors32=Weights(r,source,joints,joint);
                    if(skin)skin.sharedMesh=save.copy;else filter.sharedMesh=save.copy;
                }
                instances.Add(save);
                var updated=(Material[])materials.Clone();
                for(int i=0;i<materials.Length;i++){
                    var mat=materials[i];if(!mat)continue;
                    if(!clones.TryGetValue(mat,out var copy)){
                        copy=new Material(inspector);
                        copy.SetFloat("_Channel",channel);
                        var code=mat.shader.name;
                        copy.SetFloat("_Paint",code=="Valley/School Ink"?1:code=="Valley/Yunmi Ink"?2:code=="Valley/Najin Face22"?3:0);
                        if(mat.HasProperty("_BaseColor"))copy.SetColor("_BaseColor",mat.GetColor("_BaseColor"));
                        if(mat.HasProperty("_SolidTint"))copy.SetVector("_SolidTint",mat.GetVector("_SolidTint"));
                        if(mat.HasProperty("_Tint"))copy.SetColor("_Tint",mat.GetColor("_Tint"));
                        if(mat.HasProperty("_BaseMap"))copy.SetTexture("_BaseMap",mat.GetTexture("_BaseMap"));
                        clones.Add(mat,copy);
                    }
                    updated[i]=copy;
                }
                r.sharedMaterials=updated;
                if(r.gameObject.activeInHierarchy&&materials.Length!=0)View=channel;
            }
            Debug.Log($"HUMAN CHANNEL requested={channel} live={View} renderers={instances.Count} materials={clones.Count}");
        }
    }
}
