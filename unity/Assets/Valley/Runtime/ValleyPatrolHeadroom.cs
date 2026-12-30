using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // Only triangles in the cap's original contact patch can be checked together.
        // Two different stones in the same combined mesh must remain independent.
        struct HeadFace {
            internal Vector3 a,b,c,near;
            internal int component;
            internal bool disputed;
            internal bool Has(Vector3 v)=>a.Equals(v)||b.Equals(v)||c.Equals(v);
            internal bool SharesEdge(HeadFace other,float r2){
                bool x=other.Has(a),y=other.Has(b),z=other.Has(c);
                return x&&y&&NearestEdge(a,b-a).sqrMagnitude<=r2||
                       y&&z&&NearestEdge(b,c-b).sqrMagnitude<=r2||
                       z&&x&&NearestEdge(c,a-c).sqrMagnitude<=r2;
            }
            internal bool Behind(Vector3 p){
                // The cap moves from 0 to h*up. If every vertex is behind
                // p dot x = |p|² and p.y < 0, every point on this face is at
                // least |p| - h*p.y/|p| away throughout the upward segment.
                double Dot(Vector3 v)=>(double)p.x*v.x+(double)p.y*v.y+(double)p.z*v.z;
                double d=Dot(p);
                return Dot(a)>=d&&Dot(b)>=d&&Dot(c)>=d;
            }
        }

        // Synchronous physics queries are serialized on the main thread, as
        // with capVertices/capIndices. A crowded contact fails closed.
        static readonly HeadFace[] headPatch=new HeadFace[96];
        int probeCapV,probeCapI,probeCapNear,probeCapDisputed,probeCapTested,probeCapResolved;
        string probeCapWhy;
        Vector3 probeCapClosest;

        static bool AddPatch(Vector3 a,Vector3 b,Vector3 c,float rise,float radius,
                             ref int count,ref int disputed,out Vector3 near){
            bool open=ClearsFace(a,b,c,rise,radius);
            near=NearestFace(a,b,c);
            if(near.sqrMagnitude>radius*radius)return open;
            if(count==headPatch.Length||near.sqrMagnitude<.0001f*.0001f)return false;
            if(!open)disputed++;
            headPatch[count]=new HeadFace{a=a,b=b,c=c,near=near,disputed=!open,component=count};
            count++;
            return true;
        }

        static bool SeparatingPatch(int count,float radius,out Vector3 failed){
            failed=default;
            int Root(int k){
                while(headPatch[k].component!=k)k=headPatch[k].component;
                return k;
            }
            for(int i=1;i<count;i++)for(int j=0;j<i;j++){
                int u=Root(i),v=Root(j);
                if(u==v||!headPatch[i].SharesEdge(headPatch[j],radius*radius))continue;
                // Root at the closest recorded point on this connected patch.
                if(headPatch[u].near.sqrMagnitude>headPatch[v].near.sqrMagnitude)
                    headPatch[u].component=v;
                else headPatch[v].component=u;
            }
            for(int i=0;i<count;i++){
                ref var face=ref headPatch[i];
                if(!face.disputed)continue;
                var first=headPatch[Root(i)].near;
                if(first.y>=-.00001f||!face.Behind(first)){
                    failed=face.near;return false;
                }
            }
            return true;
        }

        static bool TrialHeadPatch(){
            var a=new Vector3(.093f,.005f,-.19f);
            var b=new Vector3(.093f,.005f,.19f);
            var foot=new Vector3(.05f,-.02f,0);
            var side=new Vector3(.17f,.15f,0);
            var overhang=new Vector3(.02f,.18f,0);
            bool Pair(Vector3 top,float shift){
                int count=0,recheck=0;
                var gap=Vector3.right*shift;
                return AddPatch(a,b,foot,.6f,.1f,ref count,ref recheck,out _)&&
                       AddPatch(b+gap,a+gap,top,.6f,.1f,ref count,ref recheck,out _)&&
                       recheck==1&&SeparatingPatch(count,.1f,out _);
            }
            // A sloping seam, a distinct nearby boulder, a connected
            // overhang and a ceiling first encountered partway up.
            int n=0,bad=0;
            return Pair(side,0)&&!Pair(side,.003f)&&!Pair(overhang,0)&&
                   !AddPatch(new Vector3(-.4f,.3f,-.4f),new Vector3(.4f,.3f,-.4f),
                       new Vector3(0,.3f,.4f),.6f,.1f,ref n,ref bad,out _);
        }

        bool HeadBlocked(string why){
            probeCapWhy=why;
            return false;
        }

        string HeadReport()=>$"cap={probeCapWhy??"broad"} meshV={probeCapV} meshI={probeCapI} tested={probeCapTested} initial={probeCapNear} edges={probeCapDisputed} proved={probeCapResolved} nearest={probeCapClosest:F5}";
    }
}