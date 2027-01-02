using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // All poses remain in the original, animated transform hierarchy. Only
    // the local player's render meshes change when the detail stream is ready.
    internal sealed partial class ValleyEagle
    {
        const string Concentrated="ScanArms/Close/";
        static readonly bool allDetail=Array.IndexOf(Environment.GetCommandLineArgs(),"--close-all")>=0;
        static readonly bool noDetail=Array.IndexOf(Environment.GetCommandLineArgs(),"--compact-arms")>=0;
        static MeshFilter[] highReturns,highLetters,highSeams;
        static Material detailFlank;
        static Shader closeShader;
        string closeName;
        bool startedDetail;
        internal bool HasCloseMesh { get; private set; }

        static Mesh Master(MeshFilter[] templates,string name)
        {
            if(templates!=null)
                foreach(var f in templates)
                    if(f&&f.name==name)return f.sharedMesh;
            return null;
        }

        static MeshFilter[] Library(GameObject prefab) =>
            prefab?prefab.GetComponentsInChildren<MeshFilter>(true):Array.Empty<MeshFilter>();

        void IndexCloseRenderer(string id)
        {
            if(npc||noDetail)return;
            closeName=id;
            if(!allDetail)return;
            startedDetail=true;
            highReturns??=Library(Resources.Load<GameObject>(Concentrated+"Linings"));
            highLetters??=Library(Resources.Load<GameObject>(Concentrated+"Legends"));
            if(fixedCollar)highSeams??=Library(Resources.Load<GameObject>(Concentrated+"WellSeams"));
            AttachDetail(Resources.Load<GameObject>(Concentrated+id),
                Resources.Load<Texture2D>(Concentrated+id+"_albedo"),
                Resources.Load<Texture2D>(Concentrated+id+"_surface"));
        }

        internal void WarmReceiver()
        {
            if(startedDetail||string.IsNullOrEmpty(closeName)||!owner||!owner.isActiveAndEnabled)return;
            startedDetail=true;
            owner.StartCoroutine(StreamReceiver());
        }

        // Preload from the equipment panel, or stream over the standard
        // model when picked up. Never force a pending request to complete.
        IEnumerator StreamReceiver()
        {
            var mark=Time.realtimeSinceStartupAsDouble;
            var geometry=Resources.LoadAsync<GameObject>(Concentrated+closeName);
            var baseMap=Resources.LoadAsync<Texture2D>(Concentrated+closeName+"_albedo");
            var coat=Resources.LoadAsync<Texture2D>(Concentrated+closeName+"_surface");
            geometry.priority=baseMap.priority=coat.priority=-5;
            if(fixedCollar&&(highSeams==null||highSeams.Length==0||!highSeams[0])){
                var seams=Resources.LoadAsync<GameObject>(Concentrated+"WellSeams");
                seams.priority=-6;
                yield return seams;
                highSeams=Library(seams.asset as GameObject);
            }
            if(highReturns==null||highReturns.Length==0||!highReturns[0]){
                var panels=Resources.LoadAsync<GameObject>(Concentrated+"Linings");
                panels.priority=-6;
                yield return panels;
                highReturns=Library(panels.asset as GameObject);
            }
            if(highLetters==null||highLetters.Length==0||!highLetters[0]){
                var letters=Resources.LoadAsync<GameObject>(Concentrated+"Legends");
                letters.priority=-6;
                yield return letters;
                highLetters=Library(letters.asset as GameObject);
            }
            yield return geometry;
            yield return baseMap;
            yield return coat;
            if(!root)yield break;
            var stamp=Time.realtimeSinceStartupAsDouble;
            AttachDetail(geometry.asset as GameObject,baseMap.asset as Texture2D,coat.asset as Texture2D);
            if(FieldTrace.Timing)
                FieldTrace.Record($"CLOSE READY id={closeName} totalMs={(stamp-mark)*1000:F1} applyMs={(Time.realtimeSinceStartupAsDouble-stamp)*1000:F2} frame={Time.frameCount}");
        }

        void AttachDetail(GameObject prefab,Texture2D albedo,Texture2D relief)
        {
            if(!closeShader)closeShader=Resources.Load<Shader>("ScanArms/Flank");
            if(!prefab||!albedo||!relief||!closeShader||!closeShader.isSupported){
                Debug.LogWarning($"Close asset unavailable on {closeName}, using standard assembly.");
                return;
            }
            bool eagle=closeName=="deagle";
            var source=Library(prefab);
            var items=root.GetComponentsInChildren<MeshFilter>(true);
            // Stage the replacements first. Do not mix two topologies if an
            // incomplete import drops a moving shell, a recessed lip or a stamp.
            var changes=new List<(MeshFilter target,Mesh mesh,bool paint)>(source.Length+12);
            int bodies=0,seamParts=0;
            foreach(var item in items){
                string key=item.name;
                Mesh mesh;
                bool paint=false;
                // The original Clip supplies two painted surfaces on these
                // rigs. Count it once and keep both halves in their own frame.
                if(fixedCollar&&(key is "Scan fixed collar" or "Scan Clip" or "Recess Clip"||
                                  key=="Recess"&&item.transform.parent==fixedCollar)){
                    string part=key switch {
                        "Scan fixed collar"=>"_Fixed","Scan Clip"=>"_Box",
                        "Recess Clip"=>"_Floor",_=>"_Inside"};
                    mesh=Master(highSeams,closeName+part);
                    paint=key is "Scan fixed collar" or "Scan Clip";
                    if(key=="Scan Clip")bodies++;
                    seamParts++;
                }else if(key.StartsWith("Scan ",StringComparison.Ordinal)){
                    mesh=Master(source,key.Substring(5));
                    paint=BeltFed?BeltFinish(key.Substring(5))==null:FactoryScan?ServiceFinish(key.Substring(5))==null:key!="Scan Safety"||rimSpace;
                    bodies++;
                }else if(macBraceLining&&(key is "Recess Shell" or "Recess WireStock"))
                    mesh=MacInset(key=="Recess WireStock",true);
                else if(key.StartsWith("Recess ",StringComparison.Ordinal))
                    mesh=Master(highReturns,closeName+"_"+key.Substring(7));
                else if(key.StartsWith("Stamp ",StringComparison.Ordinal))
                    mesh=Master(highLetters,key.Substring(6));
                else continue;
                if(!mesh){
                    Debug.LogWarning($"Close piece missing on {closeName}: {item.name}");
                    return;
                }
                changes.Add((item,mesh,paint));
            }
            if(bodies!=source.Length||bodies==0||fixedCollar&&seamParts!=4){
                Debug.LogWarning($"Incompatible receiver layout {closeName} {bodies}/{source.Length} seams={seamParts}");
                return;
            }
            var skin=new Material(closeShader){
                name="Local receiver "+closeName,mainTexture=albedo,color=scannedFinishes[closeName].color
            };
            skin.SetFloat("_ArmLayer",eagle?1:2);
            skin.SetTexture("_FinishAtlas",relief);
            skin.SetFloat("_Metallic",.27f);
            skin.SetFloat("_Smoothness",.38f);
            if(eagleSteel)skin.SetVector("_EngravingAtlas",eagleSteel.GetVector("_EngravingAtlas"));
            if(eagle){detailFlank=skin;ProjectStamp(skin);}
            foreach(var x in changes){
                x.target.sharedMesh=x.mesh;
                if(x.paint)x.target.GetComponent<MeshRenderer>().sharedMaterial=skin;
            }
            HasCloseMesh=true;
            if(allDetail)Debug.Log($"CLOSE FIT {closeName} bodies={bodies} total={changes.Count} albedo={albedo.width} map={relief.width} seams={seamParts}");
        }
    }
}
