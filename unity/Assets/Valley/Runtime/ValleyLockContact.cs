using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder
{
    // Optional --hair-motion --lock-fit. Reuse the cabin inspector's exact
    // triangle queries. Only the inspection scene builds these trees.
    internal sealed partial class ValleyBoardingProbe
    {
        sealed partial class Surface
        {
            internal void StrandBand(Vector3[] posed,int[] indices)
            {
                points=posed;
                tri=indices;
                swept=new Box3(points[tri[0]]);
                for(int i=1;i<tri.Length;i++)swept.Encapsulate(points[tri[i]]);
                needsRefit=true;
            }
        }

        internal sealed class LockProbe:System.IDisposable
        {
            readonly Mesh sample=new();
            readonly List<Vector3> vertices=new();
            readonly List<(SkinnedMeshRenderer skin,Surface area,int side,string label)> clothing=new();
            readonly List<(int side,int level,int[] triangles,Surface area)> bands=new();
            readonly StringBuilder rows=new("tick,side,band,triangles,part,gapMm,crossing,headXmm,headYmm,headZmm\n");
            Vector3[] local;
            int frames,contacts;
            internal LockProbe(Dictionary<string,Transform> parts)
            {
                void Add(string part,int side){
                    foreach(var r in parts[part].GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                        int which=side;
                        string label=part;
                        if(part=="body"){
                            which=r.name switch{"Left shoulder skin"=>-1,"Right shoulder skin"=>1,_=>0};
                            if(which==0)continue;
                            label="shoulder";
                        }
                        if(part=="head"){
                            if(!r.sharedMesh||!r.sharedMesh.name.StartsWith("ValleyMesh-15-"))continue;
                            label="neck";
                        }
                        clothing.Add((r,new Surface(),which,label));
                    }
                }
                Add("shirt",0);Add("body",0);Add("head",0);
                Add("sleeve_left",-1);Add("sleeve_right",1);
                Add("arm_left",-1);Add("arm_right",1);
            }

            bool Select(Vector3[] rest,Color[] paint,int[] triangles)
            {
                local=new Vector3[rest.Length];
                for(int side=-1;side<=1;side+=2){
                    bool Lock(int i)=>rest[i].x*side>.070f&&rest[i].y<1.37f&&rest[i].z>.015f&&paint[i].g>paint[i].r;
                    var strip=new List<int>[5];
                    for(int i=0;i<5;i++)strip[i]=new List<int>();
                    for(int i=0;i<triangles.Length;i+=3){
                        int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                        if(!Lock(a)||!Lock(b)||!Lock(c))continue;
                        float y=(rest[a].y+rest[b].y+rest[c].y)/3;
                        var zone=strip[y<1.180f?0:y<1.225f?1:y<1.270f?2:y<1.320f?3:4];
                        zone.Add(a);zone.Add(b);zone.Add(c);
                    }
                    for(int i=0;i<5;i++){
                        if(strip[i].Count==0)return false;
                        bands.Add((side,i,strip[i].ToArray(),new Surface()));
                    }
                }
                return true;
            }

            internal bool Read(int tick,Transform head,Transform locks,Vector3[] rest,Color[] paint,int[] triangles,Vector3[] posed)
            {
                if(local==null&&!Select(rest,paint,triangles))return false;
                if(bands.Count!=10||local.Length!=posed.Length)return false;
                // Express both skins in metres in the head's orientation,
                // excluding its scale. A hit can be located on a tilted head.
                var basis=Matrix4x4.TRS(head.position,head.rotation,Vector3.one).inverse;
                var transform=basis*locks.localToWorldMatrix;
                foreach(var band in bands){
                    foreach(int v in band.triangles)local[v]=transform.MultiplyPoint3x4(posed[v]);
                    band.area.StrandBand(local,band.triangles);
                }
                int[] samples=new int[2],cuts=new int[2];
                float[] best={float.PositiveInfinity,float.PositiveInfinity};
                string[] nearest={"-","-"};
                foreach(var item in clothing){
                    var part=item.skin;
                    if(!part||!part.enabled||part.forceRenderingOff||!part.gameObject.activeInHierarchy)continue;
                    if(!item.area.Fit(part,basis,sample,vertices))return false;
                    foreach(var band in bands){
                        if(item.side!=0&&item.side!=band.side)continue;
                        int i=band.side<0?0:1;
                        float d=1000*Mathf.Sqrt(band.area.Nearest(item.area,float.PositiveInfinity,out bool cut,out var hit));
                        if(!float.IsFinite(d))return false;
                        samples[i]++;
                        if(cut){cuts[i]++;contacts++;}
                        if(d<best[i]){best[i]=d;nearest[i]=item.label;}
                        hit*=1000;
                        rows.AppendLine(System.FormattableString.Invariant($"{tick},{band.side},{band.level},{band.triangles.Length/3},{item.label},{d:F4},{cut},{hit.x:F3},{hit.y:F3},{hit.z:F3}"));
                    }
                }
                for(int i=0;i<2;i++)
                    Debug.Log($"HUMAN LOCK-FIT tick={tick} side={2*i-1} comparisons={samples[i]} nearest={nearest[i]} gapMm={best[i]:F3} crossings={cuts[i]}");
                if(samples[0]<10||samples[1]<10)return false;
                frames++;
                return true;
            }
            internal void Save(string folder)
            {
                File.WriteAllText(Path.Combine(folder,"HairContact.csv"),rows.ToString());
                Debug.Log($"HUMAN LOCK-SURFACES frames={frames} crossings={contacts} measured={frames==6}");
            }
            public void Dispose()=>Object.Destroy(sample);
        }
    }
}
