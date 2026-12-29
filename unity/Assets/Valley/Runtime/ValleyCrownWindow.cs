using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // A crown has six independent forks, each with sixteen sprays. This
    // merely partitions the index ranges in Blender's original order.
    // The full-resolution tree, its LOD cross-fade, the separate shadow
    // geometry and the physical stem remain available in every view.
    public sealed partial class ValleyForest
    {
        const int Forks=6, Sprays=16, FanCells=Forks*Sprays, FanLimit=256;
        internal static readonly bool compareFans=CrownFlag("--fan-compare");
        static readonly bool useFans=!CrownFlag("--whole-crowns");
        static readonly int WeatherID=Shader.PropertyToID("_HwayangWeather");
        readonly Dictionary<Mesh,Mesh> partitions=new();
        readonly Bounds[] cells=new Bounds[Variants*FanCells];
        readonly FanList[] fans=new FanList[Variants*2];
        bool readyFans,cachedFans,cachedWind,reevaluateFans;
        int warmLeft,checks,misses;
        const int CacheSize=768;
        readonly Bounds[] windows=new Bounds[CacheSize*Forks];
        readonly int[] forTree=new int[CacheSize];
        int[] address;
        int windowHead;
        sealed class FanList
        {
            public readonly Matrix4x4[][] matrix=new Matrix4x4[Forks][];
            public readonly int[] sizes=new int[Forks];
            public int total;
            public FanList(){for(int i=0;i<Forks;i++)matrix[i]=new Matrix4x4[FanLimit];}
            public void Reset(){Array.Clear(sizes,0,sizes.Length);total=0;}
        }

        void FreeFans(){
            foreach(var part in partitions.Values)if(part)Destroy(part);
            partitions.Clear();
            readyFans=false;
        }

        void PrepareFans(){
            if(!castsReady||!transitionReady||(!compareFans&&!useFans))return;
            // The unmodified meshes are also used for the full silhouette
            // and for reference measurements. Never edit shared resources.
            var positions=new List<Vector3>(40000);
            var indices=new List<int>(140000);
            var descriptors=new SubMeshDescriptor[Forks];
            var have=new bool[cells.Length];
            foreach(var draw in draws){
                if(draw.group>=Middle&&(draw.group<Approach||draw.group>=Spray))continue;
                if(draw.fade==0)continue;
                var mesh=draw.mesh;
                if(!mesh.isReadable||mesh.subMeshCount!=1||mesh.GetTopology(0)!=MeshTopology.Triangles)break;
                mesh.GetVertices(positions);
                mesh.GetIndices(indices,0);
                int vertices=positions.Count/FanCells,step=indices.Count/FanCells;
                if(vertices<1||step<3||step%3!=0||vertices*FanCells!=positions.Count||step*FanCells!=indices.Count)break;
                int offset=draw.group%Variants*FanCells;
                // Stop if a replacement mesh or a build-time optimizer
                // interleaved vertices. Drawing intact crowns is always safe.
                for(int j=0;j<indices.Count;j++){
                    if(indices[j]/vertices!=j/step){FreeFans();return;}
                }
                for(int j=0;j<positions.Count;j++){
                    int id=offset+j/vertices;
                    if(!have[id]){cells[id]=new Bounds(positions[j],Vector3.zero);have[id]=true;}
                    else cells[id].Encapsulate(positions[j]);
                }
                for(int i=0;i<Forks;i++)
                    descriptors[i]=new SubMeshDescriptor(i*Sprays*step,Sprays*step);
                var copy=Instantiate(mesh);
                copy.name=mesh.name+" forks";
                copy.SetSubMeshes(descriptors);
                // Keep the original complete bounds, since the vertex stage
                // bends the shape before tests in clip space.
                copy.bounds=mesh.bounds;
                partitions.Add(mesh,copy);
            }
            if(partitions.Count!=Variants*4||Array.Exists(have,v=>!v)){FreeFans();return;}
            for(int i=0;i<fans.Length;i++)fans[i]=new FanList();
            readyFans=true;
        }

        // Conservative interval arithmetic mirrors CrownShape. In particular,
        // using only the unbent bounds loses outer twigs on rotating cameras.
        // All phases of the twist, storm gust and secondary wind are covered.
        readonly struct Span1
        {
            public readonly float lo,hi;
            public Span1(float lower,float upper){lo=lower;hi=upper;}
            public static Span1 Coord(float a,float b)=>new Span1(a-b,a+b);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Span1 operator +(Span1 a,Span1 b)=>new Span1(a.lo+b.lo,a.hi+b.hi);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Span1 operator +(Span1 a,float b)=>new Span1(a.lo+b,a.hi+b);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Span1 operator *(Span1 a,float b)=>b<0?new Span1(a.hi*b,a.lo*b):new Span1(a.lo*b,a.hi*b);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Span1 operator *(Span1 a,Span1 b){
                float l=a.lo*b.lo,m=a.lo*b.hi,n=a.hi*b.lo,r=a.hi*b.hi;
                float p=l<m?l:m,q=n<r?n:r,s=l>m?l:m,t=n>r?n:r;
                return new Span1(p<q?p:q,s>t?s:t);
            }
            public float MaxAbs=>Mathf.Max(Mathf.Abs(lo),Mathf.Abs(hi));
        }
        static float Lift(float h){
            float v=Mathf.Clamp01((h-1.9f)/1.75f);
            return v*v*(3-2*v);
        }
        static void AddFanBox(ref Vector3 mn,ref Vector3 mx,in Bounds b,in Matrix4x4 pose,
            Vector3 h,float height,Span1 wind){
            Vector3 mid=b.center,r=b.extents;
            var x=Span1.Coord(mid.x,r.x);
            var y=Span1.Coord(mid.y,r.y);
            var z=Span1.Coord(mid.z,r.z);
            var rise=new Span1(Mathf.Clamp01(y.lo),Mathf.Clamp01(y.hi));
            var blend=new Span1(Lift(height*y.lo),Lift(height*y.hi));
            var square=rise*rise;
            x+=square*wind*.069f;
            z+=square*wind*.037f;
            x+=blend*(x*(h.x*.62f+.07f)+square*(h.y*.31f));
            z+=blend*(z*(h.y*.62f+.07f)+square*(h.z*.31f));
            var d=blend*(x*h.x+z*h.z);
            var factor=d*1.33f+1f;
            y+=d*(h.y*.76f);
            var sector=blend*new Span1(.03f,.41f)+1;
            var bend=blend*(rise+(-.37f))*.19f;
            x=x*factor*sector+bend*h.x;
            z=z*factor*sector+bend*h.y;
            float u=x.MaxAbs,v=z.MaxAbs;
            y+=blend*Span1.Coord(.09f*h.x,.07f)*new Span1(0,Mathf.Sqrt(u*u+v*v));
            var turn=(rise+(-.47f))*blend*(h.x*3.17f);
            var before=x;
            x+=z*turn*(-1);
            z+=before*turn;
            y+=blend*(rise*(rise*(-1)+1)*(h.z*.79f)+(x*h.y+z*h.z)*.47f);
            var across=x*pose.m00+z*pose.m02;
            var depth=x*pose.m20+z*pose.m22;
            mn=Vector3.Min(mn,new Vector3(across.lo,y.lo*height,depth.lo));
            mx=Vector3.Max(mx,new Vector3(across.hi,y.hi*height,depth.hi));
        }

        int FanMask(int i){
            const int all=(1<<Forks)-1;
            if(!cachedFans||tipped!=null&&tipped[i])return all;
            int slot=address[i]-1;
            if(slot<0||forTree[slot]!=i+1){
                if(warmLeft==0){reevaluateFans=true;return all;}
                var pose=trees[i];
                Vector3 root=pose.GetColumn(3);
                // The shader forms its variation from the stem location.
                float Habit(float value)=>value-Mathf.Floor(value)-.5f;
                var h=new Vector3(Habit(root.x*.713f+root.z*.253f),
                    Habit(root.z*.387f+root.x*.671f),Habit(root.x*.547f+root.z*.319f));
                // Avoid the discontinuity when hardware contracts a multiply/add.
                if(Mathf.Abs(h.x)>.4995f||Mathf.Abs(h.y)>.4995f||Mathf.Abs(h.z)>.4995f)return all;
                warmLeft--;
                slot=windowHead++;
                if(windowHead==CacheSize)windowHead=0;
                address[i]=slot+1;forTree[slot]=i+1;
                var wind=cachedWind?new Span1(-.55f,2.25f):new Span1(0,0);
                int baseCell=recipe[i].variant*FanCells;
                for(int k=0;k<Forks;k++){
                    var mn=Vector3.positiveInfinity;
                    var mx=Vector3.negativeInfinity;
                    for(int n=0;n<Sprays;n++)
                        AddFanBox(ref mn,ref mx,cells[baseCell+k*Sprays+n],pose,h,pose.m11,wind);
                    // Maximum WindPose displacement is <.12 m. Add a 10 cm
                    // allowance for FMA and CPU/GPU variation of the hash.
                    windows[slot*Forks+k]=new Bounds(root+(mn+mx)*.5f,mx-mn+Vector3.one*.44f);
                }
            }
            int mask=0;
            for(int k=0;k<Forks;k++){
                if(GeometryUtility.TestPlanesAABB(paddedPlanes,windows[slot*Forks+k]))mask|=1<<k;
            }
            checks+=Forks;
            return mask;
        }

        void ResetFans(bool enabled,bool storm){
            if(!readyFans)return;
            if(address==null||address.Length!=trees.Length){
                address=new int[trees.Length];
                windowHead=0;
                Array.Clear(forTree,0,forTree.Length);
            }
            if(cachedWind!=storm)Array.Clear(forTree,0,forTree.Length);
            cachedWind=storm;cachedFans=enabled;warmLeft=2;
            checks=misses=0;reevaluateFans=false;
            if(enabled)foreach(var list in fans)list.Reset();
        }

        static int FanKey(int group)=>group<Middle?group:group-Approach+Variants;
        void QueueCrown(int group,int index,int mask){
            Register(group,index);
            if(!cachedFans||counts[group]>FanLimit)return;
            var queue=fans[FanKey(group)];
            var pose=visible[group][counts[group]-1];
            for(int k=0;k<Forks;k++){
                if((mask&(1<<k))==0){misses++;continue;}
                queue.matrix[k][queue.sizes[k]++]=pose;
                queue.total++;
            }
        }

        bool DrawFans(RenderParams parameters,in Draw draw,int count){
            if(!cachedFans||count>FanLimit)return false;
            var queue=fans[FanKey(draw.group)];
            if(queue.total>=count*Forks||!partitions.TryGetValue(draw.mesh,out var split))return false;
            if(ReportTrees)Debug.Log($"BRANCH detail={draw.group} kept={queue.total} original={count*Forks} tests={checks} excluded={misses}");
            for(int k=0;k<Forks;k++){
                if(queue.sizes[k]!=0)Graphics.RenderMeshInstanced(parameters,split,k,queue.matrix[k],queue.sizes[k]);
            }
            return true;
        }
    }
}
