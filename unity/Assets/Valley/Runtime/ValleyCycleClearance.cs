using System.Collections.Generic;
using UnityEngine;
using System.IO;

namespace ValleyCamcorder
{
    public sealed partial class ValleyBicycle
    {
        readonly struct SurfaceCopy
        {
            internal readonly Vector3[] points;
            internal readonly int[] faces;
            internal SurfaceCopy(Vector3[] v,int[] t){points=v;faces=t;}
        }
        // Test sidecar only. Some imported parts share a name, vertex and
        // index counts, yet their positions differ by up to 151 mm.
        readonly struct SurfaceRecord {
            internal readonly Vector3 lo,hi;
            internal readonly SurfaceCopy copy;
            internal SurfaceRecord(Vector3 min,Vector3 max,SurfaceCopy surface){lo=min;hi=max;copy=surface;}
            internal bool Matches(Bounds b){
                const float epsilon=.000004f;
                var min=b.min-lo;var max=b.max-hi;
                for(int i=0;i<3;i++)if(!(Mathf.Abs(min[i])<=epsilon&&Mathf.Abs(max[i])<=epsilon))return false;
                return true;
            }
        }
        static Dictionary<(string,int,int),List<SurfaceRecord>> sidecar;
        static Dictionary<Mesh,SurfaceCopy> chosenCopies;
        // BB parts differ in vertex and triangle ordering. Compare triangle
        // multisets at micron resolution only on a tied bounds lookup.
        static bool EquivalentSurfaces(SurfaceCopy a,SurfaceCopy b){
            if(a.faces.Length!=b.faces.Length)return false;
            var counts=new Dictionary<(Vector3Int,Vector3Int,Vector3Int),int>();
            static int Order(Vector3Int p,Vector3Int q)=>p.x!=q.x?p.x.CompareTo(q.x):
                p.y!=q.y?p.y.CompareTo(q.y):p.z.CompareTo(q.z);
            static Vector3Int Point(SurfaceCopy s,int i)=>Vector3Int.RoundToInt(s.points[s.faces[i]]*1000000f);
            static (Vector3Int,Vector3Int,Vector3Int) Key(SurfaceCopy s,int i){
                var p=Point(s,i);var q=Point(s,i+1);var r=Point(s,i+2);
                if(Order(p,q)>0)(p,q)=(q,p);
                if(Order(q,r)>0)(q,r)=(r,q);
                if(Order(p,q)>0)(p,q)=(q,p);
                return (p,q,r);
            }
            for(int i=0;i<a.faces.Length;i+=3){
                var k=Key(a,i);counts.TryGetValue(k,out int n);counts[k]=n+1;
            }
            for(int i=0;i<b.faces.Length;i+=3){
                var k=Key(b,i);
                if(!counts.TryGetValue(k,out int n)||n==0)return false;
                counts[k]=n-1;
            }
            return true;
        }
        static Vector3 ReadCyclePoint(BinaryReader reader)=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        static void LoadSurfaceReview(){
            sidecar=new();chosenCopies=new();
            string dir=BattleRules.Param("--cycle-surfaces");
            if(string.IsNullOrEmpty(dir))return;
            var path=Path.Combine(dir,"Clearance.vca");
            if(!File.Exists(path))return;
            using var stream=new BinaryReader(File.OpenRead(path));
            int version=stream.ReadInt32();
            if(version!=0x56434131&&version!=0x56434132)throw new InvalidDataException("Bad cycle review data");
            bool legacy=version==0x56434131;
            int records=0,ties=0;
            while(stream.BaseStream.Position<stream.BaseStream.Length){
                string name=stream.ReadString();
                var lo=legacy?Vector3.positiveInfinity:ReadCyclePoint(stream);
                var hi=legacy?Vector3.negativeInfinity:ReadCyclePoint(stream);
                int count=stream.ReadInt32();
                if(count<=0||count>2000000)throw new InvalidDataException(name);
                Vector3[] v=new Vector3[count];
                for(int i=0;i<v.Length;i++){
                    v[i]=ReadCyclePoint(stream);
                    if(legacy){lo=Vector3.Min(lo,v[i]);hi=Vector3.Max(hi,v[i]);}
                }
                int length=stream.ReadInt32();
                if(length<=0||length>6000000||length%3!=0)throw new InvalidDataException(name);
                int[] t=new int[length];
                for(int i=0;i<t.Length;i++){
                    t[i]=stream.ReadInt32();
                    if((uint)t[i]>=(uint)count)throw new InvalidDataException(name);
                }
                var key=(name,count,length);
                if(!sidecar.TryGetValue(key,out var group))sidecar[key]=group=new List<SurfaceRecord>(1);
                if(group.Count==1)ties++;
                group.Add(new SurfaceRecord(lo,hi,new SurfaceCopy(v,t)));
                records++;
            }
            Debug.Log($"CYCLE REFERENCE loaded surfaces={records} keys={sidecar.Count} repeated={ties} legacy={legacy}");
        }
        static SurfaceCopy SelectCopy(Mesh mesh)
        {
            // Readable cables may be deformed by steering. Only retain
            // immutable imported data, and never cache world transforms.
            if(mesh.isReadable)return new SurfaceCopy(mesh.vertices,mesh.triangles);
            if(sidecar==null)LoadSurfaceReview();
            if(chosenCopies.TryGetValue(mesh,out var result))return result;
            int total=0;
            for(int s=0;s<mesh.subMeshCount;s++)total+=(int)mesh.GetIndexCount(s);
            if(sidecar.TryGetValue((mesh.name,mesh.vertexCount,total),out var group)){
                var box=mesh.bounds;
                int matches=0;
                foreach(var item in group){
                    if(!item.Matches(box))continue;
                    if(matches>0&&!EquivalentSurfaces(result,item.copy)){
                        Debug.LogError($"CYCLE ambiguous surface {mesh.name} size={group.Count} box={box}");
                        return chosenCopies[mesh]=default;
                    }
                    matches++;result=item.copy;
                }
                if(group.Count>1||matches==0)
                    Debug.Log($"CYCLE-KEY mesh={mesh.name} candidates={group.Count} matches={matches} center={box.center:F6}");
            }
            return chosenCopies[mesh]=result;
        }
        // Review-only. Compare the rendered indexed triangles in world
        // space after LateUpdate, with a small margin for camera movement.
        // Stock collision proxies and grip offsets cannot see a thin cable.
        readonly struct SurveyFace
        {
            internal readonly Vector3 a,b,c,n;
            internal readonly Bounds bounds;
            internal SurveyFace(Vector3 a,Vector3 b,Vector3 c){
                this.a=a;this.b=b;this.c=c;
                n=Vector3.Cross(b-a,c-a);
                float size=n.magnitude;
                if(size>1e-11f)n/=size;
                bounds=new Bounds(a,Vector3.zero);
                bounds.Encapsulate(b);bounds.Encapsulate(c);
            }
            static float Dot(Vector3 x,Vector3 y)=>Vector3.Dot(x,y);
            static float Edge(Vector3 p,Vector3 q,Vector3 a,Vector3 b){
                var v=q-p;var z=b-a;var m=p-a;
                float vv=Dot(v,v),zz=Dot(z,z),vz=Dot(v,z),vm=Dot(v,m),zm=Dot(z,m);
                float det=vv*zz-vz*vz;
                float u=det>1e-20f?Mathf.Clamp01((vz*zm-zz*vm)/det):0;
                float w=zz>1e-12f?Mathf.Clamp01((vz*u+zm)/zz):0;
                u=vv>1e-12f?Mathf.Clamp01((vz*w-vm)/vv):0;
                return (m+v*u-z*w).sqrMagnitude;
            }
            bool Within(Vector3 p)=>Dot(Vector3.Cross(b-a,p-a),n)>=-1e-9f&&
                Dot(Vector3.Cross(c-b,p-b),n)>=-1e-9f&&Dot(Vector3.Cross(a-c,p-c),n)>=-1e-9f;
            float EdgeGap(Vector3 p,Vector3 q,bool boundary){
                float a0=Dot(n,p-a),a1=Dot(n,q-a);
                if(a0*a1<=0&&Mathf.Abs(a0-a1)>1e-10f&&Within(Vector3.Lerp(p,q,a0/(a0-a1))))return 0;
                float gap=Within(p)?a0*a0:1;
                if(boundary)gap=Mathf.Min(gap,Mathf.Min(Edge(p,q,a,b),Mathf.Min(Edge(p,q,b,c),Edge(p,q,c,a))));
                return gap;
            }
            internal float Gap(in SurveyFace face){
                float d=Mathf.Min(EdgeGap(face.a,face.b,true),Mathf.Min(EdgeGap(face.b,face.c,true),EdgeGap(face.c,face.a,true)));
                return Mathf.Min(d,Mathf.Min(face.EdgeGap(a,b,false),Mathf.Min(face.EdgeGap(b,c,false),face.EdgeGap(c,a,false))));
            }
            internal static IEnumerable<SurveyFace> Extract(MeshFilter filter,SurfaceCopy table){
                var vs=(Vector3[])table.points.Clone();var ix=table.faces;
                var matrix=filter.transform.localToWorldMatrix;
                for(int i=0;i<vs.Length;i++)vs[i]=matrix.MultiplyPoint3x4(vs[i]);
                for(int j=0;j<ix.Length;j+=3){
                    var f=new SurveyFace(vs[ix[j]],vs[ix[j+1]],vs[ix[j+2]]);
                    if(f.n.sqrMagnitude>.5f)yield return f;
                }
            }
        }
        // --cycle-skin only. Keep the exact transforms after LateUpdate;
        // a reflected contact pad does not prove the thumb web is clear.
        internal static void ReviewCycleSurface(string folder,Transform gun,Vector3 palm,int id,int sample){
            var path=Path.Combine(folder,$"CycleMesh-{id:D2}-{sample:D2}.bin");
            using var writer=new BinaryWriter(new BufferedStream(File.Create(path),65536));
            var around=new Bounds(palm,.244f*Vector3.one);
            int parts=0,unread=0;
            writer.Write(0x43475331);
            foreach(var filter in gun.GetComponentsInChildren<MeshFilter>()){
                var draw=filter.GetComponent<MeshRenderer>();
                if(!draw||!draw.enabled||draw.forceRenderingOff||!filter.sharedMesh||!draw.bounds.Intersects(around))continue;
                var data=SelectCopy(filter.sharedMesh);
                if(data.points==null){
                    Debug.LogWarning($"CYCLE-SKIN unread {filter.sharedMesh.name} id={id}");
                    unread++;
                    continue;
                }
                var affine=gun.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                writer.Write(filter.name);
                writer.Write(data.points.Length);
                writer.Write(data.faces.Length);
                foreach(var local in data.points){
                    var p=affine.MultiplyPoint3x4(local)*1000;
                    writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);
                }
                bool flip=affine.determinant<0;
                for(int i=0;i<data.faces.Length;i+=3){
                    writer.Write(data.faces[i]);
                    writer.Write(data.faces[i+(flip?2:1)]);
                    writer.Write(data.faces[i+(flip?1:2)]);
                }
                parts++;
            }
            Debug.Log($"CYCLE-SKIN id={id} sample={sample} parts={parts} unread={unread}");
        }
        internal bool VerifyHoses(Transform gun,int id,int sample,bool third){
            const float limit=.006f;
            float best=limit*limit;
            int tubes=0,drawn=0,wide=0,fine=0,unread=0;
            string closest="-";
            var parts=gun.GetComponentsInChildren<MeshFilter>();
            foreach(int key in new[]{5542,5544}){
                if(!fittings.TryGetValue(key,out var cable)||!cable.isReadable)continue;
                var hose=cycleFilters.Find(f=>f&&f.sharedMesh==cable);
                if(!hose||!hose.gameObject.activeInHierarchy)continue;
                tubes++;
                var envelope=hose.GetComponent<MeshRenderer>().bounds;
                envelope.Expand(limit*2);
                var scan=new List<SurveyFace>(SurveyFace.Extract(hose,SelectCopy(cable)));
                foreach(var part in parts){
                    var view=part.GetComponent<MeshRenderer>();
                    if(!view||!view.enabled||view.forceRenderingOff||!part.sharedMesh)continue;
                    drawn++;
                    if(!view.bounds.Intersects(envelope))continue;
                    var table=SelectCopy(part.sharedMesh);
                    if(table.points==null){unread++;Debug.LogWarning($"HOSE unread {part.sharedMesh.name} n={part.sharedMesh.vertexCount}");continue;}
                    wide++;
                    foreach(var triangle in SurveyFace.Extract(part,table)){
                        if(!envelope.Intersects(triangle.bounds))continue;
                        var gate=triangle.bounds;gate.Expand(2*Mathf.Sqrt(best));
                        foreach(var wire in scan){
                            if(!wire.bounds.Intersects(gate))continue;
                            fine++;
                            float d=wire.Gap(triangle);
                            if(d<best){best=d;closest=key+"/"+part.sharedMesh.name;}
                            if(best<=0)break;
                        }
                        if(best<=0)break;
                    }
                }
            }
            float mm=Mathf.Sqrt(best)*1000;
            bool ok=mm>.25f&&tubes==2&&drawn!=0&&unread==0;
            Debug.Log($"HOSE id={id} sample={sample} third={third} gapMm={(fine>0&&best<limit*limit?"":">=")}{mm:F3} tubes={tubes} mesh={drawn} broad={wide} exact={fine} unread={unread} near={closest} pass={ok}");
            return ok;
        }
    }
}
