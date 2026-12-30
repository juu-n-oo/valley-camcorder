using System;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    // These are sections of the final opaque terrain triangles, never trees,
    // fences, houses or the physics mesh. A gap anywhere in a section is open.
    internal sealed class ValleyRidgeGrid
    {
        const float Step=8f,Pitch=2f,Seam=.0002f;
        readonly struct End
        {
            internal readonly float x,y;
            internal End(float distance,float elevation){x=distance;y=elevation;}
        }
        readonly struct Span
        {
            internal readonly End a,b;
            internal Span(End left,End right){a=left;b=right;}
            internal float Y(float point)=>a.y+(b.y-a.y)*Math.Clamp((point-a.x)/(b.x-a.x),0,1);
        }
        sealed class Band
        {
            readonly int first;
            readonly float[] floor;
            readonly float peak;

            // A cell can hide an object only if its entire width has a continuous
            // strip of ground. The lowest elevation across that strip is a bound
            // for every ray passing through it, including rays between vertices.
            internal Band(List<Span> src)
            {
                src.Sort((left,right)=>left.a.x.CompareTo(right.a.x));
                first=Cell(src[0].a.x);
                float rightEdge=src[0].b.x;
                foreach(var s in src)rightEdge=Math.Max(rightEdge,s.b.x);
                floor=new float[1+Cell(rightEdge)-first];
                peak=float.NegativeInfinity;
                int next=0;
                for(int j=0;j<floor.Length;++j){
                    float l=(first+j)*Pitch,r=l+Pitch;
                    while(next<src.Count&&src[next].b.x<=l)next++;
                    float last=l,min=float.PositiveInfinity,tail=0;
                    bool open=true;
                    for(int index=next;index<src.Count;index++){
                        var s=src[index];
                        if(s.a.x>last+Seam)break;
                        if(s.b.x<=last)continue;
                        float start=s.Y(last);
                        if(last>l&&(s.a.x<last-Seam||Math.Abs(start-tail)>.002f))break;
                        tail=s.Y(r);
                        min=Math.Min(min,Math.Min(start,tail));
                        last=s.b.x;
                        if(last>=r-Seam){open=false;break;}
                    }
                    floor[j]=open?float.NegativeInfinity:min;
                    peak=Math.Max(peak,floor[j]);
                }
            }
            static int Cell(float x)=>(int)Math.Floor(x/Pitch);
            internal float At(float position)
            {
                int k=Cell(position)-first;
                return (uint)k<(uint)floor.Length?floor[k]:float.NegativeInfinity;
            }
            internal bool Covers(float left,float right,float top)
            {
                if(peak<=top)return false;
                int a=Cell(left)-first,b=Cell(right)-first;
                if(a<0||b>=floor.Length)return false;
                for(int k=a;k<=b;k++)if(floor[k]<=top)return false;
                return true;
            }
        }

        sealed class Axis
        {
            // Bias the plane a fraction of a metre away from integral grid
            // lines. Classify shared vertices consistently on a half-open edge.
            readonly float bias;
            Dictionary<int,List<Span>> rows=new();
            Band[] bands;
            int first;
            internal Axis(float bias){this.bias=bias;}
            static End Cut(float u,float a,float x,float h,float b,float y,float z)
            {
                float f=(u-a)/(b-a);
                return new End(x+f*(y-x),h+f*(z-h));
            }
            internal void Add(float a,float x,float h,float b,float y,float k,float c,float z,float m)
            {
                float min=Math.Min(a,Math.Min(b,c)),max=Math.Max(a,Math.Max(b,c));
                if(!(min>=-6000&&max<=6000))return;
                int i0=(int)Math.Ceiling((min-bias)/Step);
                for(int i=i0;i*Step+bias<max;i++){
                    float u=i*Step+bias;
                    bool ab=(a<=u)!=(b<=u),bc=(b<=u)!=(c<=u),ca=(c<=u)!=(a<=u);
                    if(!ab&&!bc&&!ca)continue;
                    End e=ab?Cut(u,a,x,h,b,y,k):Cut(u,b,y,k,c,z,m);
                    End f=ca?Cut(u,c,z,m,a,x,h):Cut(u,b,y,k,c,z,m);
                    if(e.x==f.x)continue;
                    if(!rows.TryGetValue(i,out var spans))rows[i]=spans=new List<Span>();
                    spans.Add(e.x<f.x?new Span(e,f):new Span(f,e));
                }
            }
            internal void Finish()
            {
                if(rows.Count==0){bands=Array.Empty<Band>();rows=null;return;}
                first=int.MaxValue;
                int last=int.MinValue;
                foreach(int i in rows.Keys){first=Math.Min(first,i);last=Math.Max(last,i);}
                bands=new Band[1+last-first];
                foreach(var pair in rows)bands[pair.Key-first]=new Band(pair.Value);
                rows=null;
            }

            // Review only. Sample every potential section along a single ray,
            // without skipping distant rows or making a visibility decision.
            internal string Profile(float origin,float side,float y,float delta,float offset,float high)
            {
                int count=0;
                float best=float.NegativeInfinity,at=0;
                if(bands==null||Math.Abs(delta)<18)return "none";
                int sign=delta>0?1:-1;
                int start=(int)Math.Round((origin-bias)/Step)+2*sign;
                for(int j=0;j<bands.Length;j++){
                    int i=first+j;
                    if((i-start)*sign<0||bands[j]==null)continue;
                    float plane=i*Step+bias,t=(plane-origin)*sign;
                    if(t>=Math.Abs(delta)-4)continue;
                    float fraction=t/Math.Abs(delta);
                    float floor=bands[j].At(side+fraction*offset);
                    if(float.IsNegativeInfinity(floor))continue;
                    count++;
                    float margin=floor-(y+fraction*high+.31f);
                    if(margin>best){best=margin;at=plane;}
                }
                return count==0?"open":$"rows={count},plane={at:F4},maxFloorMinusRayGuard={best:F4}m";
            }

            internal bool Hidden(float origin,float side,float y,float delta,float offset,float high,float half,float width)
            {
                if(bands==null||bands.Length==0)return false;
                int sign=delta>0?1:-1;
                float near=Math.Abs(delta)-half,far=near+2*half;
                if(!(near>18&&near<5000))return false;
                float l=offset-width,r=offset+width;
                float low=l/(l<0?near:far);
                float upper=r/(r>0?near:far);
                float top=high/(high>0?near:far);
                int start=(int)Math.Round((origin-bias)/Step)+2*sign;
                int stride=sign*Math.Max(1,(int)(near/220));
                for(int i=start,left=64;left>0;left--,i+=stride){
                    float t=(i*Step+bias-origin)*sign;
                    if(t>=near-4f)return false;
                    int j=i-first;
                    if((uint)j>=(uint)bands.Length)continue;
                    if(bands[j]!=null&&bands[j].Covers(side+t*low-.012f,side+t*upper+.012f,y+t*top+.31f))return true;
                }
                return false;
            }
        }

        readonly Axis across=new(.3125f),along=new(.4375f);
        internal void Triangle(float x,float y,float z,float a,float b,float c,float u,float v,float w)
        {
            across.Add(x,z,y,a,c,b,u,w,v);
            along.Add(z,x,y,c,a,b,w,u,v);
        }
        internal void Finish(){across.Finish();along.Finish();}

        internal string Profile(float x,float y,float z,float dx,float dy,float dz)
            =>Math.Abs(dx)>Math.Abs(dz)?"x:"+across.Profile(x,z,y,dx,dz,dy)
                                       :"z:"+along.Profile(z,x,y,dz,dx,dy);

        // Use all corners of the padded target, including the nearer corners
        // on one side of the eye and the farther corners on the other side.
        internal bool Hidden(float x,float y,float z,float cx,float top,float cz,float ex,float ez)
        {
            float dx=cx-x,dz=cz-z;
            return Math.Abs(dx)>Math.Abs(dz)
                ?across.Hidden(x,z,y,dx,dz,top-y,ex,ez)
                :along.Hidden(z,x,y,dz,dx,top-y,ez,ex);
        }
    }
}
