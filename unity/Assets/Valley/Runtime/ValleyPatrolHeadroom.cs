using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        // A welded edge must itself enter the swept cap. Neighbouring
        // stones in a combined mesh are not a common contact patch.
        struct HeadFace {
            internal Vector3 a,b,c,near;
            internal int component;
            internal bool disputed;
            internal bool Has(Vector3 v)=>a.Equals(v)||b.Equals(v)||c.Equals(v);
            internal bool SharesEdge(HeadFace other,float r2,float rise){
                bool x=other.Has(a),y=other.Has(b),z=other.Has(c);
                return x&&y&&TouchesColumn(a,b,r2,rise)||
                       y&&z&&TouchesColumn(b,c,r2,rise)||
                       z&&x&&TouchesColumn(c,a,r2,rise);
            }
            internal bool Behind(HeadFace root){
                // p is the closest point in the root triangle to the origin.
                // Thus p dot v >= |p|² on that triangle by convex projection.
                // A shared vertex has this property exactly. Evaluating its
                // equality a second time at float precision can invert it.
                var p=root.near;
                double Dot(Vector3 v)=>(double)p.x*v.x+(double)p.y*v.y+(double)p.z*v.z;
                double d=Dot(p);
                bool Supported(Vector3 v)=>root.Has(v)||Dot(v)>=d;
                return Supported(a)&&Supported(b)&&Supported(c);
            }
        }

        // Synchronous physics queries are serialized on the main thread, as
        // with capVertices/capIndices. A crowded contact fails closed.
        static readonly HeadFace[] headPatch=new HeadFace[96];
        int probeCapV,probeCapI,probeCapNear,probeCapDisputed,probeCapTested,probeCapResolved,probeCapLater;
        Vector3 capExitAxis;
        string probeCapWhy;
        Vector3 probeCapClosest;

        // Distance from a shared edge to the segment [0, rise*up].
        // Its closest pair either uses an end of the vertical segment or
        // is a horizontal projection onto the edge within the segment.
        static bool TouchesColumn(Vector3 a,Vector3 b,float r2,float rise){
            var d=b-a;
            if(NearestEdge(a,d).sqrMagnitude<=r2)return true;
            if(rise<=0)return false;
            if(NearestEdge(a-Vector3.up*rise,d).sqrMagnitude<=r2)return true;
            double dx=(double)b.x-a.x,dz=(double)b.z-a.z;
            double length=dx*dx+dz*dz;
            double f=length>0?System.Math.Max(0,System.Math.Min(1,-(a.x*dx+a.z*dz)/length)):0;
            double height=a.y+((double)b.y-a.y)*f;
            if(height<0||height>rise)return false;
            double x=a.x+dx*f,z=a.z+dz*f;
            return x*x+z*z<=r2;
        }

        static bool AddPatch(Vector3 a,Vector3 b,Vector3 c,float rise,float radius,
                             ref int count,ref int disputed,out Vector3 near){
            bool open=ClearsFace(a,b,c,rise,radius);
            near=NearestFace(a,b,c);
            float r2=radius*radius;
            if(near.sqrMagnitude>r2){
                if(open)return true;
                // A later contact cannot be accepted on its own. Retain it
                // for the connectivity proof, or reject immediately if no
                // edge ever comes within reach of the moving cap.
                if(!TouchesColumn(a,b,r2,rise)&&!TouchesColumn(b,c,r2,rise)&&
                   !TouchesColumn(c,a,r2,rise))return false;
            }
            if(count==headPatch.Length||near.sqrMagnitude<.0001f*.0001f)return false;
            if(!open)disputed++;
            headPatch[count]=new HeadFace{a=a,b=b,c=c,near=near,disputed=!open,component=count};
            count++;
            return true;
        }

        static bool SeparatingPatch(int count,float radius,out Vector3 failed,float rise=0){
            failed=default;
            int Root(int k){
                while(headPatch[k].component!=k)k=headPatch[k].component;
                return k;
            }
            float r2=radius*radius;
            bool extended=false;
            for(int i=0;i<count;i++)if(headPatch[i].near.sqrMagnitude>r2)extended=true;

            // Distance to a convex face along a line is convex. The sign
            // of the nearest point's relative height brackets its minimum.
            // Until the face recedes, prove a receding contact in this same
            // patch stays closer. A welded overhang must fail this test.
            bool CoveredWhileClosing(HeadFace face,int root){
                float low=0,high=rise;
                Vector3 Nearest(float t){
                    var delta=Vector3.up*t;
                    return NearestFace(face.a-delta,face.b-delta,face.c-delta);
                }
                for(int step=0;step<11;step++){
                    float middle=(low+high)*.5f;
                    if(Nearest(middle).y>0)low=middle;
                    else high=middle;
                }
                // Distance cannot change by more than the upward travel.
                float lower=Nearest(low).magnitude-(high-low)-.0001f;
                if(lower<=0)return false;
                var offset=Vector3.up*high;
                for(int j=0;j<count;j++){
                    ref var anchor=ref headPatch[j];
                    if(anchor.near.y>=-.00001f||anchor.near.sqrMagnitude>r2||Root(j)!=root)continue;
                    var last=NearestFace(anchor.a-offset,anchor.b-offset,anchor.c-offset);
                    if(last.sqrMagnitude<lower*lower)return true;
                }
                return false;
            }
            for(int i=1;i<count;i++)for(int j=0;j<i;j++){
                int u=Root(i),v=Root(j);
                if(u==v||!headPatch[i].SharesEdge(headPatch[j],r2,extended?rise:0))continue;
                // Root at the closest recorded point on this connected patch.
                if(headPatch[u].near.sqrMagnitude>headPatch[v].near.sqrMagnitude)
                    headPatch[u].component=v;
                else headPatch[v].component=u;
            }
            for(int i=0;i<count;i++){
                ref var face=ref headPatch[i];
                if(!face.disputed)continue;
                // A shared edge in the sweep proves the two convex contact
                // intervals overlap. Every group must be rooted at t=0.
                int root=Root(i);
                var first=headPatch[root];
                if(first.near.sqrMagnitude>r2||first.near.y>=-.00001f||
                   face.near.sqrMagnitude<=r2&&!face.Behind(first)||
                   extended&&!CoveredWhileClosing(face,root)){
                    failed=face.near;return false;
                }
            }
            return true;
        }

        static bool TrialSweptSeam(){
            var a=new Vector3(.08f,.12f,-.14f);
            var b=new Vector3(.08f,.12f,.14f);
            var low=new Vector3(.04f,-.03f,0);
            var high=new Vector3(.21f,.24f,0);
            bool Pair(Vector3 top,Vector3 gap,bool reverse){
                int count=0,blocked=0;
                if(!AddPatch(b+gap,a+gap,top,.6f,.1f,ref count,ref blocked,out var near)||
                   near.sqrMagnitude<=.01f||blocked!=1||
                   !AddPatch(a,b,low,.6f,.1f,ref count,ref blocked,out _)||count!=2)return false;
                if(reverse){
                    var old=headPatch[0];headPatch[0]=headPatch[1];headPatch[1]=old;
                    headPatch[0].component=0;headPatch[1].component=1;
                }
                return SeparatingPatch(count,.1f,out _,.6f);
            }
            return Pair(high,default,false)&&Pair(high,default,true)&&
                   !Pair(high,Vector3.right*.003f,false)&&
                   !Pair(new Vector3(.04f,.25f,0),default,false);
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
            return TrialSweptSeam()&&Pair(side,0)&&!Pair(side,.003f)&&!Pair(overhang,0)&&
                   !AddPatch(new Vector3(-.4f,.3f,-.4f),new Vector3(.4f,.3f,-.4f),
                       new Vector3(0,.3f,.4f),.6f,.1f,ref n,ref bad,out _);
        }

        bool HeadBlocked(string why){
            probeCapWhy=why;
            return false;
        }

        string HeadReport()=>$"cap={probeCapWhy??"broad"} meshV={probeCapV} meshI={probeCapI} tested={probeCapTested} initial={probeCapNear-probeCapLater} later={probeCapLater} edges={probeCapDisputed} proved={probeCapResolved} nearest={probeCapClosest:F5} exit={capExitAxis:F3}";
    }
}