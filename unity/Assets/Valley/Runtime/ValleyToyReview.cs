using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyEquipment
    {
        // Compare the small feed solver with full-rate free flight. These are
        // simulated game-space planes, not a prediction of later collisions.
        static float ToyPlaneError(Vector3 start,Vector3 spot,Vector3 v,float drag){
            var target=spot-start;
            float span=target.magnitude;
            Vector3 direction=target.normalized,point=Vector3.zero;
            for(int tick=0;tick<240;tick++){
                var step=ValleyFlight.Step(ref v,ValleyFlight.MaxStep,drag,Vector3.zero);
                float left=span-Vector3.Dot(point,direction);
                float along=Vector3.Dot(step,direction);
                if(left<=along&&along>0)
                    return 1000*Vector3.Distance(target,point+step*(left/along));
                point+=step;
            }
            return float.PositiveInfinity;
        }

        internal float ReviewTurn=>Current.roll*Mathf.Rad2Deg;
        internal Transform ReviewCard=>Current.shell[0].Find("Moulded marks and paper trim");
        internal bool ReviewToyPlane(){
            var model=Current.model;
            float lip=1000*Vector3.Distance(LastMuzzle,Current.railCar.position);
            float tangent=Vector3.Angle(LastLaunch,Current.railCar.forward);
            float live=toySurface&&!nearObstruction.HasValue?
                ToyPlaneError(LastMuzzle,toyMark,LastLaunch*model.speed,model.drag):-1;
            bool ok=lip<1&&tangent<.03f;
            Debug.Log($"TOY-PATH id={Selected} lipMm={lip:F4} tangent={tangent:F5} scenePlaneMm={live:F3} near={nearObstruction.HasValue} pass={ok}");
            foreach(float range in new float[]{3,10,20,model.reach}){
                var mark=sightRay.GetPoint(range);
                var point=ToyLead(LastMuzzle,mark,model.speed,model.drag);
                var launch=(point-LastMuzzle).normalized*model.speed;
                float corrected=ToyPlaneError(LastMuzzle,mark,launch,model.drag);
                float straight=ToyPlaneError(LastMuzzle,mark,ReviewRailAxis*model.speed,model.drag);
                bool aligned=corrected<10;
                ok&=aligned;
                Debug.Log($"TOY-PLANE id={Selected} rangeM={range:F1} straightMm={straight:F2} freeMm={corrected:F3} pass={aligned}");
            }
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        // Paired side view of the active hand and the same handle, in the
        // same frame as the ordinary first-person capture.
        void ToyHandView(string folder,string label,bool support,bool thumb=false){
            var gear=player.Equipment;
            var chain=support?player.hands.CurrentLeft:player.hands.CurrentRight;
            var aim=thumb?chain.DigitPad(4):Vector3.Lerp(chain.frame.position,chain.PalmContact,.73f);
            var cam=new GameObject("Toy grip detail").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(720,540,24);
            try{
                var gun=gear.WeaponRoot;
                var off=thumb?-gun.right*.184f-gun.up*.039f-gun.forward*.108f:
                    gun.right*(support?-.234f:.234f)-gun.up*.054f+gun.forward*.184f;
                if(thumb&&support)off=gun.right*(gear.Selected==2?-.164f:.164f)-gun.up*.036f+gun.forward*.076f;
                cam.CopyFrom(player.view);
                cam.enabled=false;cam.useOcclusionCulling=false;cam.targetTexture=target;
                cam.rect=new Rect(0,0,1,1);cam.aspect=4f/3;cam.nearClipPlane=.006f;
                cam.fieldOfView=39;cam.ResetProjectionMatrix();
                cam.transform.SetPositionAndRotation(aim+off,Quaternion.LookRotation(-off,gun.up));
                cam.Render();
                SaveIndexFrame(folder,label+(thumb?(support?"-left-thumb":"-thumb"):support?"-left":"-right"),target);
            }finally{
                cam.targetTexture=null;
                RenderTexture.ReleaseTemporary(target);
                Destroy(cam.gameObject);
            }
        }

        // Inspection only. Sample the posed skin after full-body placement,
        // in millimetres about the displayed cassette. Each camera keeps its
        // actual hand and prop scales. No collider, proxy pad or pose change.
        sealed class CartridgeSkinReview
        {
            const float EdgeBand=.25f, NearBand=3f, Cell=8f;
            readonly int id;
            readonly string phase;
            readonly Transform prop;
            readonly Matrix4x4 metric;
            readonly List<Panel> panels=new();
            readonly List<Facet> core=new(),mixed=new();
            readonly Dictionary<Vector3Int,List<int>> cells=new();
            readonly DigitRead[] fingers={new(),new(),new(),new(),new()};
            Bounds limits;
            int shells,outerFaces,flips,missing,renderers,vertices,ambiguous,omitted;
            float low=float.NegativeInfinity,high=float.PositiveInfinity,rms,peak;
            bool directed;
            int affineBakes,rigidBakes;
            static bool Visible(Renderer r)=>r&&r.gameObject.activeInHierarchy&&r.enabled&&!r.forceRenderingOff&&
                r.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

            internal CartridgeSkinReview(int id,string phase,Transform prop){
                this.id=id;this.phase=phase;this.prop=prop;
                metric=Matrix4x4.Scale(Vector3.one*1000)*Matrix4x4.Rotate(Quaternion.Inverse(prop.rotation));
            }
            Matrix4x4 Local(Transform part,bool unit=false){
                // Subtract metre-scale world positions before converting to
                // millimetres. Preserve the reflection in the local hand rig.
                var m=unit?Matrix4x4.Rotate(part.rotation):part.localToWorldMatrix;
                var p=part.position-prop.position;
                m.SetColumn(3,new Vector4(p.x,p.y,p.z,1));
                return metric*m;
            }

            struct Panel {
                internal Vector3 normal,tangent;
                internal float depth,left,right;
                internal int faces;
            }
            struct Facet {
                internal Vector3 a,b,c;
                internal int part;
                // Unsigned distance to an actual triangle, including its rim.
                internal float Square(Vector3 p){
                    var u=b-a;var v=c-a;var w=p-a;
                    float d1=Vector3.Dot(u,w),d2=Vector3.Dot(v,w);
                    if(d1<=0&&d2<=0)return w.sqrMagnitude;
                    var q=p-b;
                    float d3=Vector3.Dot(u,q),d4=Vector3.Dot(v,q);
                    if(d3>=0&&d4<=d3)return q.sqrMagnitude;
                    float vc=d1*d4-d3*d2;
                    if(vc<=0&&d1>=0&&d3<=0)return (w-u*(d1/(d1-d3))).sqrMagnitude;
                    var r=p-c;
                    float d5=Vector3.Dot(u,r),d6=Vector3.Dot(v,r);
                    if(d6>=0&&d5<=d6)return r.sqrMagnitude;
                    float vb=d5*d2-d1*d6;
                    if(vb<=0&&d2>=0&&d6<=0)return (w-v*(d2/(d2-d6))).sqrMagnitude;
                    float va=d3*d6-d5*d4;
                    if(va<=0&&d4>=d3&&d5>=d6)
                        return (q-(c-b)*((d4-d3)/(d4-d3+d5-d6))).sqrMagnitude;
                    var n=Vector3.Cross(u,v);
                    float h=Vector3.Dot(w,n);
                    return h*h/n.sqrMagnitude;
                }
            }
            // The open box has no floor or front face. The tube has an
            // independently modelled lip and ribs on the glass. Keep them,
            // the contents and any unclassified faces out of the sign test.
            void Other(Facet face){
                int slot=mixed.Count;
                mixed.Add(face);
                var span=Vector3.one*NearBand;
                var first=Vector3Int.FloorToInt((Vector3.Min(face.a,Vector3.Min(face.b,face.c))-span)/Cell);
                var last=Vector3Int.FloorToInt((Vector3.Max(face.a,Vector3.Max(face.b,face.c))+span)/Cell);
                if(gripping){
                    first=Vector3Int.Max(first,firstCell);
                    last=Vector3Int.Min(last,lastCell);
                }
                for(int x=first.x;x<=last.x;x++)for(int y=first.y;y<=last.y;y++)for(int z=first.z;z<=last.z;z++){
                    var key=new Vector3Int(x,y,z);
                    if(!cells.TryGetValue(key,out var list))cells[key]=list=new List<int>();
                    list.Add(slot);
                }
            }

            bool PanelFace(Facet f,Vector3 normal){
                var first=Vector3.Min(f.a,Vector3.Min(f.b,f.c));
                var last=Vector3.Max(f.a,Vector3.Max(f.b,f.c));
                var from=(f.a+f.b+f.c)/3-limits.center;
                if(id==3){
                    from.y=0;
                    // Only full-height, radial glass panels, never the ribs,
                    // short bevels or the inner helix. Winding can be reversed.
                    if(last.y-first.y<limits.size.y*.8f||Mathf.Abs(normal.y)>.001f||
                        Mathf.Abs(Vector3.Dot(normal,from.normalized))<.995f)return false;
                    low=Mathf.Max(low,first.y);high=Mathf.Min(high,last.y);
                }
                if(Vector3.Dot(normal,from)<0){normal=-normal;++flips;}
                if(id==2&&Mathf.Max(Mathf.Abs(normal.x),Mathf.Max(normal.y,-normal.z))<.9999f)return false;
                float plane=Vector3.Dot(normal,f.a);
                var tangent=Vector3.Cross(Vector3.up,normal);
                float u=Vector3.Dot(tangent,f.a),v=Vector3.Dot(tangent,f.b),w=Vector3.Dot(tangent,f.c);
                float min=Mathf.Min(u,Mathf.Min(v,w)),max=Mathf.Max(u,Mathf.Max(v,w));
                for(int i=0;i<panels.Count;i++){
                    var p=panels[i];
                    if(Vector3.Dot(p.normal,normal)<.99999f||Mathf.Abs(p.depth-plane)>.05f)continue;
                    p.left=Mathf.Min(p.left,min);p.right=Mathf.Max(p.right,max);
                    ++p.faces;panels[i]=p;++outerFaces;
                    return true;
                }
                panels.Add(new Panel{normal=normal,tangent=tangent,depth=plane,left=min,right=max,faces=1});
                ++outerFaces;
                return true;
            }

            void ReadWalls(){
                var verts=new List<Vector3>();
                var indices=new List<int>();
                foreach(var part in prop.GetComponentsInChildren<MeshFilter>()){
                    if(part.name!="Cartridge part"||!Visible(part.GetComponent<MeshRenderer>()))continue;
                    var mesh=part.sharedMesh;
                    if(!mesh||!mesh.isReadable){++missing;continue;}
                    var fields=mesh.name.Split('-');
                    if(fields.Length<3||!int.TryParse(fields[1],out var number)){++missing;continue;}
                    bool wall=number==(id==2?33:43)&&(fields[2]=="6"||fields[2].StartsWith("6 ",System.StringComparison.Ordinal));
                    var matrix=Local(part.transform);
                    mesh.GetVertices(verts);
                    if(verts.Count==0){++missing;continue;}
                    for(int i=0;i<verts.Count;i++)verts[i]=matrix.MultiplyPoint3x4(verts[i]);
                    if(wall){
                        ++shells;
                        limits=new Bounds(verts[0],Vector3.zero);
                        for(int i=1;i<verts.Count;i++)limits.Encapsulate(verts[i]);
                    }
                    for(int k=0;k<mesh.subMeshCount;k++){
                        mesh.GetTriangles(indices,k);
                        for(int j=0;j<indices.Count;j+=3){
                            var f=new Facet{a=verts[indices[j]],b=verts[indices[j+1]],c=verts[indices[j+2]],part=number};
                            var normal=Vector3.Cross(f.b-f.a,f.c-f.a);
                            if(normal.sqrMagnitude<1e-10f)continue;
                            if(wall&&PanelFace(f,normal.normalized))core.Add(f);else Other(f);
                        }
                    }
                }
                // Refuse to infer inside/outside on an unexpected topology.
                int expected=id==2?4:44;
                directed=shells==1&&outerFaces==2*expected&&panels.Count==expected;
                foreach(var p in panels)directed&=p.faces==2;
                if(id==3)directed&=high-low>2*EdgeBand;
                // Check that these are support planes of the convex outer
                // panels. A concave replacement must fall back to unsigned.
                if(directed)foreach(var p in panels)foreach(var f in core)
                    if(Vector3.Dot(p.normal,f.a)>p.depth+.06f||Vector3.Dot(p.normal,f.b)>p.depth+.06f||
                       Vector3.Dot(p.normal,f.c)>p.depth+.06f)directed=false;
            }

            struct Sample {
                internal Vector3 p;
                internal int digit,face;
                internal bool tip;
                internal float distance;
            }
            sealed class DigitRead {
                internal float min=float.PositiveInfinity,distal=float.PositiveInfinity,mixed=NearBand*NearBand;
                internal int used,tips,rim,under,near,cross,faces,sub,other,part=-1;
                internal Vector3 at;
                internal float unresolved,handleDepth,tipDepth;
                internal float tipToCoreSq=float.PositiveInfinity;
                internal void Update(Sample s){
                    if(s.distance<min){min=s.distance;at=s.p;}
                    if(s.tip&&s.distance<distal)distal=s.distance;
                }
            }

            // Positive outside, negative under the outward-facing envelope.
            // Use the actual flat faces, including the chord between tube
            // vertices. There is no fitted cylinder or invented closing lid.
            Sample Probe(Vector3 point,int digit,bool tip){
                var s=new Sample{p=point,digit=digit,tip=tip,face=-1,distance=float.PositiveInfinity};
                if(!directed)return s;
                if(id==2?(point.y<=limits.min.y+EdgeBand||point.z>=limits.max.z-EdgeBand):
                    (point.y<=low+EdgeBand||point.y>=high-EdgeBand))return s;
                float best=float.NegativeInfinity,sum=0;
                int index=0,outside=0;
                for(int i=0;i<panels.Count;i++){
                    var face=panels[i];
                    float d=Vector3.Dot(point,face.normal)-face.depth;
                    if(d>best){best=d;index=i;}
                    if(id==2&&d>0){sum+=d*d;++outside;}
                }
                s.face=index;s.distance=best;
                if(best<=0)return s;
                if(id==2){
                    if(outside>1){s.face=-1;s.distance=Mathf.Sqrt(sum);}
                }else{
                    var plane=panels[index];
                    float pos=Vector3.Dot(point,plane.tangent);
                    float over=pos-Mathf.Clamp(pos,plane.left,plane.right);
                    if(Mathf.Abs(over)>.0001f){s.face=-1;s.distance=Mathf.Sqrt(best*best+over*over);}
                }
                return s;
            }
            void Vertex(Sample s){
                var d=fingers[s.digit];
                if(!float.IsInfinity(s.distance)){
                    ++d.used;if(s.tip)++d.tips;
                    if(s.distance<-.2f)++d.under;
                    if(Mathf.Abs(s.distance)<=.5f)++d.near;
                    d.Update(s);
                }else ++d.rim;
                // Vertex-to-triangle proximity only. A rod or reverse face
                // can be close on either side, so report no depth for it.
                bool found=false;
                void Unsigned(Facet f){
                    float square=f.Square(s.p);
                    if(!(square<NearBand*NearBand))return;
                    found=true;
                    if(square<d.mixed){d.mixed=square;d.part=f.part;}
                }
                if(float.IsInfinity(s.distance))foreach(var face in core)Unsigned(face);
                if(cells.TryGetValue(Vector3Int.FloorToInt(s.p/Cell),out var list))
                    foreach(int i in list)Unsigned(mixed[i]);
                if(found)++d.other;
            }

            // On the same plane the signed distance is affine. At corners a
            // triangle can cross the skin of the case with all three vertices
            // outside. Bisect the longest edge until the remaining distance
            // uncertainty is small, without counting interpolants as vertices.
            bool Refine(DigitRead d,Sample a,Sample b,Sample c,int depth){
                float min=Mathf.Min(a.distance,Mathf.Min(b.distance,c.distance));
                float max=Mathf.Max(a.distance,Mathf.Max(b.distance,c.distance));
                bool crossing=min<0&&max>=0;
                if(a.face>=0&&a.face==b.face&&a.face==c.face)return crossing;
                float ab=(a.p-b.p).sqrMagnitude,bc=(b.p-c.p).sqrMagnitude,ca=(c.p-a.p).sqrMagnitude;
                float width=Mathf.Sqrt(Mathf.Max(ab,Mathf.Max(bc,ca)));
                // Signed distance is 1-Lipschitz. Skip a region only when
                // it cannot improve either minimum or add a zero crossing.
                bool distal=a.tip&&b.tip||a.tip&&c.tip||b.tip&&c.tip;
                if(min-width>=d.min&&(!distal||min-width>=d.distal)&&(min<0||min>width))return crossing;
                if(width<=.16f||depth>=12){
                    d.unresolved=Mathf.Max(d.unresolved,width);
                    return crossing;
                }
                if(bc>ab&&bc>=ca)(a,b,c)=(b,c,a);
                else if(ca>ab)(a,b,c)=(c,a,b);
                var mid=Probe((a.p+b.p)*.5f,a.digit,a.tip&&b.tip);
                ++d.sub;d.Update(mid);
                return crossing|Refine(d,a,mid,c,depth+1)|Refine(d,mid,b,c,depth+1);
            }

            // The hand rig uses four bone weights. Drop palm-dominated and
            // mixed webbing vertices, and separate distal-bone skin from the
            // whole finger. A skin vertex is never attributed to two digits.
            static int Classify(BoneWeight w,int[] digit,int[] segment,out bool tip){
                int owner=digit[w.boneIndex0];
                tip=false;
                if(owner<0)return -1;
                float total=0,end=0;
                void Count(int bone,float weight){
                    if(weight<=0||digit[bone]!=owner)return;
                    total+=weight;
                    if(segment[bone]==2)end+=weight;
                }
                Count(w.boneIndex0,w.weight0);Count(w.boneIndex1,w.weight1);
                Count(w.boneIndex2,w.weight2);Count(w.boneIndex3,w.weight3);
                tip=end>=.5f;
                return total>=.60f?owner:-1;
            }

            // Validate actual baked vertices against the four-weight pose.
            // Retain the original stride-47 check as well as checking the
            // complete mesh so a local transform error cannot be missed.
            static bool Matches(Vector3[] baked,Matrix4x4 map,Vector3[] rest,BoneWeight[] weights,
                Matrix4x4[] pose,out float error,out float maximum){
                float sum=0,subset=0;maximum=0;
                int n=0;
                for(int i=0;i<baked.Length;++i){
                    var w=weights[i];var v=rest[i];
                    var target=pose[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0+
                        pose[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1+
                        pose[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2+
                        pose[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                    float q=(map.MultiplyPoint3x4(baked[i])-target).sqrMagnitude;
                    sum+=q;maximum=Mathf.Max(maximum,q);
                    if(i%47==0){subset+=q;++n;}
                }
                error=Mathf.Sqrt(Mathf.Max(sum/Mathf.Max(1,baked.Length),subset/Mathf.Max(n,1)));
                maximum=Mathf.Sqrt(maximum);
                return n>0&&error<=.12f&&maximum<=.35f;
            }

            // The toy grips have open seams, several separate controls and
            // overlapping trim. A single signed hull would invent closed
            // surfaces. Instead test actual triangle pairs on the rendered
            // hand and housing, including the interiors of long edges.
            readonly List<Facet> skinFaces=new();
            bool gripping;
            Vector3Int firstCell,lastCell;
            static Vector3 Low(Facet f)=>Vector3.Min(f.a,Vector3.Min(f.b,f.c));
            static Vector3 High(Facet f)=>Vector3.Max(f.a,Vector3.Max(f.b,f.c));
            static Vector3 Corner(Facet f,int i)=>i==0?f.a:i==1?f.b:f.c;
            static bool Cut(Facet tri,Facet plane){
                var n=Vector3.Cross(plane.b-plane.a,plane.c-plane.a);
                float aa=Vector3.Dot(n,tri.a-plane.a);
                float bb=Vector3.Dot(n,tri.b-plane.a);
                float cc=Vector3.Dot(n,tri.c-plane.a);
                if(aa>=0&&bb>=0&&cc>=0||aa<=0&&bb<=0&&cc<=0)return false;
                bool Inside(Vector3 p){
                    return Vector3.Dot(n,Vector3.Cross(plane.b-plane.a,p-plane.a))>=0&&
                           Vector3.Dot(n,Vector3.Cross(plane.c-plane.b,p-plane.b))>=0&&
                           Vector3.Dot(n,Vector3.Cross(plane.a-plane.c,p-plane.c))>=0;
                }
                return aa*bb<0&&Inside(tri.a+(tri.b-tri.a)*(aa/(aa-bb)))||
                       bb*cc<0&&Inside(tri.b+(tri.c-tri.b)*(bb/(bb-cc)))||
                       cc*aa<0&&Inside(tri.c+(tri.a-tri.c)*(cc/(cc-aa)));
            }
            static float PairSquare(Facet a,Facet b){
                float d=Mathf.Min(a.Square(b.a),b.Square(a.a));
                d=Mathf.Min(d,Mathf.Min(a.Square(b.b),b.Square(a.b)));
                d=Mathf.Min(d,Mathf.Min(a.Square(b.c),b.Square(a.c)));
                // Edge endpoints are already covered by the six vertex
                // tests. Only the interior/interior minimum remains.
                for(int i=0;i<3;i++){
                    var p=Corner(a,i);var u=Corner(a,(i+1)%3)-p;
                    for(int j=0;j<3;j++){
                        var q=Corner(b,j);var v=Corner(b,(j+1)%3)-q;
                        var w=q-p;var n=Vector3.Cross(u,v);
                        float area=n.sqrMagnitude;
                        if(area<1e-12f)continue;
                        float s=Vector3.Dot(Vector3.Cross(w,v),n);
                        float t=Vector3.Dot(Vector3.Cross(w,u),n);
                        if(s<=0||s>=area||t<=0||t>=area)continue;
                        float height=Vector3.Dot(w,n);
                        d=Mathf.Min(d,height*height/area);
                    }
                }
                return d;
            }
            // A moulded handle is a closed island in a shell mesh which
            // also contains open lettering, controls and decorative layers.
            // Weld identical positions across UV seams. The centre below is
            // used only to select an island, never as a collision proxy.
            readonly List<Sample> gripVertices=new();
            int handleFaces;
            bool solidSample;
            void ReadHandle(bool left,List<Vector3> vertices,int[] triangles,Matrix4x4 matrix){
                var target=left?id switch{
                    1=>new Vector3(0,-150,556),2=>new Vector3(0,-57,223),
                    _=>new Vector3(0,-241,594)
                }:id==3?new Vector3(0,-177,-64.4f):new Vector3(0,-151,-57);
                var parent=new int[vertices.Count];
                int Root(int n){
                    while(parent[n]!=n){parent[n]=parent[parent[n]];n=parent[n];}
                    return n;
                }
                var index=new Dictionary<Vector3,int>(vertices.Count);
                for(int i=0;i<vertices.Count;i++){
                    if(!index.TryGetValue(vertices[i],out int k)){k=i;index.Add(vertices[i],k);}
                    parent[i]=k;
                }
                for(int i=0;i<triangles.Length;i+=3){
                    int root=Root(triangles[i]);
                    parent[Root(triangles[i+1])]=root;
                    parent[Root(triangles[i+2])]=root;
                }
                var boxes=new Dictionary<int,Bounds>();
                foreach(int i in triangles){
                    int root=Root(i);
                    if(boxes.TryGetValue(root,out var box))box.Encapsulate(vertices[i]);
                    else box=new Bounds(vertices[i],Vector3.zero);
                    boxes[root]=box;
                }
                int key=-1;
                foreach(var entry in boxes){
                    if((entry.Value.center*1000-target).sqrMagnitude>4||entry.Value.size.x<.07f)continue;
                    if(key>=0)return;
                    key=entry.Key;
                }
                if(key<0)return;
                var center=matrix.MultiplyPoint3x4(boxes[key].center);
                var edges=new HashSet<(int a,int b)>();
                var shell=new List<Facet>();
                var tetra=new List<(Vector3 x,Vector3 y,Vector3 z)>();
                int winding=0;
                var bounds=new Bounds(center,Vector3.zero);
                for(int i=0;i<triangles.Length;i+=3){
                    if(Root(triangles[i])!=key)continue;
                    int a=index[vertices[triangles[i]]],b=index[vertices[triangles[i+1]]],c=index[vertices[triangles[i+2]]];
                    if(!edges.Add((a,b))||!edges.Add((b,c))||!edges.Add((c,a)))return;
                    var f=new Facet{a=matrix.MultiplyPoint3x4(vertices[a]),b=matrix.MultiplyPoint3x4(vertices[b]),c=matrix.MultiplyPoint3x4(vertices[c])};
                    Vector3 u=f.a-center,v=f.b-center,w=f.c-center;
                    float volume=Vector3.Dot(u,Vector3.Cross(v,w));
                    int sign=volume>0?1:-1;
                    // Each tetrahedron must see the same face orientation from
                    // the interior. Rounded bevels need not be convex.
                    if(Mathf.Abs(volume)<1e-6f||winding!=0&&winding!=sign)return;
                    winding=sign;
                    tetra.Add((Vector3.Cross(v,w)/volume,Vector3.Cross(w,u)/volume,Vector3.Cross(u,v)/volume));
                    bounds.Encapsulate(f.a);bounds.Encapsulate(f.b);bounds.Encapsulate(f.c);
                    shell.Add(f);
                }
                foreach(var edge in edges)if(!edges.Contains((edge.b,edge.a)))return;
                if(shell.Count<4)return;
                solidSample=true;
                handleFaces+=shell.Count;
                foreach(var sample in gripVertices){
                    // Surface-to-surface diagnostics stop at 3 mm. Also
                    // report the nearest distal vertex to this closed part,
                    // without mistaking an adjacent guard for the grip.
                    var finger=fingers[sample.digit];
                    if(sample.tip&&bounds.SqrDistance(sample.p)<finger.tipToCoreSq){
                        foreach(var f in shell)finger.tipToCoreSq=Mathf.Min(finger.tipToCoreSq,f.Square(sample.p));
                    }
                    if(!bounds.Contains(sample.p))continue;
                    var p=sample.p-center;
                    bool inside=false;
                    foreach(var t in tetra){
                        float a=Vector3.Dot(t.x,p),b=Vector3.Dot(t.y,p),c=Vector3.Dot(t.z,p);
                        if(a<-.00001f||b<-.00001f||c<-.00001f||a+b+c>=1)continue;
                        inside=true;break;
                    }
                    if(!inside)continue;
                    float square=float.PositiveInfinity;
                    foreach(var f in shell)square=Mathf.Min(square,f.Square(sample.p));
                    float depth=Mathf.Sqrt(square);
                    var d=fingers[sample.digit];
                    if(depth>.2f)++d.under;
                    if(depth>d.handleDepth){d.handleDepth=depth;d.at=sample.p;}
                    if(sample.tip)d.tipDepth=Mathf.Max(d.tipDepth,depth);
                }
            }
            // Imported display FBX meshes can discard their CPU copy. Only the
            // explicit --mark-grip review samples the immutable render buffers.
            // GetData belongs to the request. Drop the buffer wrappers in all
            // cases and keep only the decoded positions and indices for this hand.
            int gpuParts,gpuVertices,gpuFaces;
            static byte[] RenderBytes(GraphicsBuffer buffer){
                if(buffer==null||!buffer.IsValid())throw new System.InvalidOperationException("no render buffer");
                var read=UnityEngine.Rendering.AsyncGPUReadback.Request(buffer);
                read.WaitForCompletion();
                if(!read.done||read.hasError)throw new System.InvalidOperationException("GPU copy unavailable");
                return read.GetData<byte>().ToArray();
            }
            static int[][] ReadScanGeometry(Mesh mesh,List<Vector3> vertices){
                const UnityEngine.Rendering.VertexAttribute position=UnityEngine.Rendering.VertexAttribute.Position;
                if(!SystemInfo.supportsAsyncGPUReadback||!mesh.HasVertexAttribute(position)||
                   mesh.GetVertexAttributeDimension(position)<3||mesh.vertexCount<=0||mesh.subMeshCount<=0)
                    throw new System.NotSupportedException("no position stream or GPU readback");
                int size=mesh.GetVertexAttributeFormat(position) switch{
                    UnityEngine.Rendering.VertexAttributeFormat.Float32=>4,
                    UnityEngine.Rendering.VertexAttributeFormat.Float16=>2,
                    _=>throw new System.NotSupportedException("unsupported position encoding")
                };
                int stream=mesh.GetVertexAttributeStream(position);
                int offset=mesh.GetVertexAttributeOffset(position),stride=mesh.GetVertexBufferStride(stream);
                if(offset<0||stride<offset+3*size)throw new System.FormatException("position layout");
                byte[] raw;
                using(var vb=mesh.GetVertexBuffer(stream))raw=RenderBytes(vb);
                if(raw.LongLength<(long)stride*mesh.vertexCount)throw new System.FormatException("vertex buffer size");
                float Position(int p)=>size==4?System.BitConverter.ToSingle(raw,p):
                    Mathf.HalfToFloat(System.BitConverter.ToUInt16(raw,p));
                var extent=mesh.bounds;
                extent.Expand(.002f*(1+extent.size.magnitude));
                vertices.Clear();
                for(int i=0;i<mesh.vertexCount;i++){
                    int p=i*stride+offset;
                    var vertex=new Vector3(Position(p),Position(p+size),Position(p+2*size));
                    if(!float.IsFinite(vertex.sqrMagnitude)||!extent.Contains(vertex))
                        throw new System.FormatException("position outside mesh bounds");
                    vertices.Add(vertex);
                }
                byte[] data;
                using(var ib=mesh.GetIndexBuffer())data=RenderBytes(ib);
                int bytes=mesh.indexFormat==UnityEngine.Rendering.IndexFormat.UInt16?2:4;
                var triangles=new int[mesh.subMeshCount][];
                for(int s=0;s<triangles.Length;s++){
                    if(mesh.GetTopology(s)!=MeshTopology.Triangles)throw new System.NotSupportedException("non-triangle submesh");
                    int first=checked((int)mesh.GetIndexStart(s)),count=checked((int)mesh.GetIndexCount(s));
                    int origin=checked((int)mesh.GetBaseVertex(s));
                    if(count%3!=0||((long)first+count)*bytes>data.LongLength)
                        throw new System.FormatException("index buffer size");
                    var indices=triangles[s]=new int[count];
                    for(int i=0;i<count;i++){
                        int p=(first+i)*bytes;
                        int index=checked(origin+(bytes==2?System.BitConverter.ToUInt16(data,p):
                            (int)System.BitConverter.ToUInt32(data,p)));
                        if((uint)index>=(uint)vertices.Count)throw new System.FormatException("vertex index");
                        indices[i]=index;
                    }
                }
                return triangles;
            }
            void ReadGripFaces(bool left,List<string> scanParts){
                if(skinFaces.Count==0)return;
                var bounds=new Bounds(skinFaces[0].a,Vector3.zero);
                foreach(var f in skinFaces){
                    bounds.Encapsulate(f.a);bounds.Encapsulate(f.b);bounds.Encapsulate(f.c);
                }
                firstCell=Vector3Int.FloorToInt(bounds.min/Cell);
                lastCell=Vector3Int.FloorToInt(bounds.max/Cell);
                bounds.Expand(2*NearBand);
                var vertices=new List<Vector3>();
                var indices=new List<int>();
                foreach(var part in prop.GetComponentsInChildren<MeshFilter>()){
                    if(scanParts==null&&part.name is not ("Launcher part" or "Cartridge part"))continue;
                    if(!Visible(part.GetComponent<MeshRenderer>()))continue;
                    var mesh=part.sharedMesh;
                    if(!mesh){++missing;continue;}
                    int[][] gpu=null;
                    if(!mesh.isReadable){
                        if(scanParts==null){++missing;continue;}
                        try{
                            gpu=ReadScanGeometry(mesh,vertices);
                            ++gpuParts;gpuVertices+=vertices.Count;
                            foreach(var indicesForPart in gpu)gpuFaces+=indicesForPart.Length/3;
                        }catch(System.Exception error){
                            ++missing;
                            Debug.LogWarning($"MARK-BUFFER id={id} pose={phase} left={left} part={part.name} mesh={mesh.name} coverage=False reason={error.Message}");
                            continue;
                        }
                    }
                    int number;
                    if(scanParts!=null){
                        // Scans have submeshes and overlapping sheets. Do not
                        // infer a closed solid from the name or a face normal.
                        number=scanParts.Count;
                        scanParts.Add(part.name);
                    }else{
                        var fields=mesh.name.Split('-');
                        if(fields.Length<3||!int.TryParse(fields[1],out number)){++missing;continue;}
                    }
                    var transform=Local(part.transform);
                    if(gpu==null)mesh.GetVertices(vertices);
                    if(scanParts==null&&number==(id==1?18:id==2?23:34)&&part.name=="Launcher part")
                        ReadHandle(left,vertices,mesh.triangles,transform);
                    for(int i=0;i<vertices.Count;i++)vertices[i]=transform.MultiplyPoint3x4(vertices[i]);
                    for(int s=0;s<mesh.subMeshCount;s++){
                        if(scanParts!=null&&mesh.GetTopology(s)!=MeshTopology.Triangles){++missing;continue;}
                        if(gpu==null)mesh.GetTriangles(indices,s);
                        else{indices.Clear();indices.AddRange(gpu[s]);}
                        for(int i=0;i<indices.Count;i+=3){
                            var q=new Facet{part=number,a=vertices[indices[i]],b=vertices[indices[i+1]],c=vertices[indices[i+2]]};
                            var lo=Low(q);var hi=High(q);
                            if(lo.x>bounds.max.x||lo.y>bounds.max.y||lo.z>bounds.max.z||
                               hi.x<bounds.min.x||hi.y<bounds.min.y||hi.z<bounds.min.z)continue;
                            if(Vector3.Cross(q.b-q.a,q.c-q.a).sqrMagnitude<1e-10f)continue;
                            Other(q);
                        }
                    }
                }
            }
            void MeasureGripFaces(){
                // Each prop face occupies the grid cells of its bounds
                // expanded by 3 mm. A skin face can span several cells.
                var seen=new int[mixed.Count];
                for(int i=0;i<skinFaces.Count;i++){
                    var a=skinFaces[i];
                    var d=fingers[a.part%5];
                    bool distal=a.part>=5;
                    ++d.faces;if(distal)++d.tips;
                    var lo=Low(a);var hi=High(a);
                    var first=Vector3Int.FloorToInt(lo/Cell);
                    var last=Vector3Int.FloorToInt(hi/Cell);
                    float nearest=NearBand*NearBand;
                    bool pierced=false;
                    for(int x=first.x;x<=last.x&&!pierced;x++)for(int y=first.y;y<=last.y&&!pierced;y++)
                    for(int z=first.z;z<=last.z&&!pierced;z++){
                        if(!cells.TryGetValue(new Vector3Int(x,y,z),out var candidates))continue;
                        foreach(var index in candidates){
                            if(seen[index]==i+1)continue;
                            seen[index]=i+1;
                            var b=mixed[index];
                            var span=Vector3.Max(Vector3.zero,Vector3.Max(lo-High(b),Low(b)-hi));
                            float lower=span.sqrMagnitude;
                            if(lower>nearest)continue;
                            pierced=lower<=0&&(Cut(a,b)||Cut(b,a));
                            float sq=pierced?0:PairSquare(a,b);
                            if(sq<nearest)nearest=sq;
                            if(sq<d.mixed){d.mixed=sq;d.part=b.part;}
                            if(distal&&sq<d.distal)d.distal=sq;
                            if(pierced)break;
                        }
                    }
                    if(nearest<NearBand*NearBand)++d.other;
                    if(nearest<=.25f)++d.near;
                    if(pierced)++d.cross;
                }
            }
            internal void Grip(ValleyHands.Chain hand,bool left,bool scan=false){
                gripping=true;
                var mesh=new Mesh{name="Grip review skin"};
                try{
                    foreach(var skin in hand.model.GetComponentsInChildren<SkinnedMeshRenderer>())
                        if(Visible(skin))ReadHand(skin,hand,mesh);
                }finally{UnityEngine.Object.Destroy(mesh);}
                var scanParts=scan?new List<string>():null;
                if(scan)foreach(var skin in prop.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if(Visible(skin))++missing;
                ReadGripFaces(left,scanParts);
                MeasureGripFaces();
                bool covered=renderers>0&&missing==0&&mixed.Count>0;
                foreach(var d in fingers)covered&=d.tips>0;
                if(scan){
                    Debug.Log($"MARK-SKIN id={id} pose={phase} left={left} coverage={covered} baked={renderers} unsupported={missing} skin={skinFaces.Count} housing={mixed.Count} parts={scanParts.Count} excluded={ambiguous} skipped={omitted} rmsMm={rms:F3} bakeMaxMm={peak:F3} signed=False gpuParts={gpuParts} gpuVertices={gpuVertices} gpuFaces={gpuFaces}");
                    for(int i=0;i<5;i++){
                        var d=fingers[i];
                        string part=d.part>=0?scanParts[d.part]:"none";
                        string gap=covered?Gap(d.mixed):"NA",tip=covered?Gap(d.distal):"NA";
                        Debug.Log($"MARK-DIGIT id={id} pose={phase} left={left} finger={Digit(i)} gapMm={gap} distalMm={tip} near05={d.near} near3={d.other} crossingFaces={d.cross} depthMm=NA part={d.part} name={part}");
                    }
                    return;
                }
                Debug.Log($"TOY-SKIN id={id} pose={phase} left={left} coverage={covered} baked={renderers} unreadable={missing} skin={skinFaces.Count} housing={mixed.Count} closed={solidSample} coreFaces={handleFaces} excluded={ambiguous} skipped={omitted} rmsMm={rms:F3} bakeMaxMm={peak:F3}");
                string Gap(float square)=>square>=NearBand*NearBand?">=3":Mm(Mathf.Sqrt(square));
                for(int i=0;i<5;i++){
                    var d=fingers[i];
                    string gap=covered?Gap(d.mixed):"NA";
                    string tip=covered?Gap(d.distal):"NA";
                    string depth=covered&&solidSample?Mm(d.handleDepth):"NA";
                    string end=covered&&solidSample?Mm(d.tipDepth):"NA";
                    string core=covered&&solidSample&&!float.IsInfinity(d.tipToCoreSq)?Mm(Mathf.Sqrt(d.tipToCoreSq)):"NA";
                    Debug.Log($"TOY-DIGIT id={id} pose={phase} left={left} finger={Digit(i)} faces={d.faces} distalFaces={d.tips} gapMm={gap} distalMm={tip} near05={d.near} near3={d.other} crossingFaces={d.cross} part={d.part} handleDepthMm={depth} tipDepthMm={end} tipHandleMm={core} inside02={d.under} deepestMm={d.at:F2}");
                }
            }

            void ReadHand(SkinnedMeshRenderer skin,ValleyHands.Chain hand,Mesh baked){
                var mesh=skin.sharedMesh;
                if(!mesh||!mesh.isReadable){++missing;return;}
                var bones=skin.bones;
                var pose=mesh.bindposes;
                var weights=mesh.boneWeights;
                if(pose.Length==0||pose.Length!=bones.Length||weights.Length!=mesh.vertexCount){++missing;return;}
                var digit=new int[bones.Length];
                var segment=new int[bones.Length];
                int joints=0;
                for(int b=0;b<bones.Length;b++){
                    if(!bones[b]){++missing;return;}
                    pose[b]=Local(bones[b])*pose[b];
                    digit[b]=-1;
                    for(int k=0;k<5;k++)for(int j=0;j<3;j++)
                        if(bones[b]==hand.ReviewJoint(k,j)){digit[b]=k;segment[b]=j;++joints;}
                }
                if(joints!=15){++missing;return;}
                var rest=mesh.vertices;
                // Match the hand renderer and the seam review: a scale-
                // compensated bake needs the full transform, including the
                // left wrist's negative X and the inherited player scale.
                skin.BakeMesh(baked,true);
                var verticesNow=baked.vertices;
                if(verticesNow.Length!=rest.Length){++missing;return;}
                var map=Local(skin.transform);
                bool matched=Matches(verticesNow,map,rest,weights,pose,out float error,out float maximum);
                if(matched)++affineBakes;
                else{
                    // A non-compensated bake already contains scale. Only
                    // apply the rigid pose here, and still require agreement
                    // with exactly the same independently skinned vertices.
                    skin.BakeMesh(baked,false);
                    verticesNow=baked.vertices;
                    if(verticesNow.Length!=rest.Length){++missing;return;}
                    map=Local(skin.transform,true);
                    matched=Matches(verticesNow,map,rest,weights,pose,out float rigidError,out float rigidPeak);
                    if(matched){++rigidBakes;error=rigidError;maximum=rigidPeak;}
                    else Debug.LogWarning($"MAG-SKIN-FRAME id={id} pose={phase} scale={skin.transform.lossyScale:F4} affineMm={error:F3}/{maximum:F3} rigidMm={rigidError:F3}/{rigidPeak:F3}");
                }
                rms=Mathf.Max(rms,error);peak=Mathf.Max(peak,maximum);
                if(!matched){++missing;return;}
                ++renderers;
                vertices+=verticesNow.Length;
                var samples=new Sample[verticesNow.Length];
                for(int i=0;i<samples.Length;i++){
                    int owner=Classify(weights[i],digit,segment,out bool tip);
                    if(owner<0){samples[i].digit=-1;++ambiguous;continue;}
                    var sample=Probe(map.MultiplyPoint3x4(verticesNow[i]),owner,tip);
                    samples[i]=sample;
                    if(gripping)gripVertices.Add(sample);
                    else Vertex(sample);
                }
                var triangles=mesh.triangles;
                for(int i=0;i<triangles.Length;i+=3){
                    var a=samples[triangles[i]];var b=samples[triangles[i+1]];var c=samples[triangles[i+2]];
                    if(a.digit<0||a.digit!=b.digit||a.digit!=c.digit){++omitted;continue;}
                    if(gripping){
                        if(Vector3.Cross(b.p-a.p,c.p-a.p).sqrMagnitude<1e-10f){++omitted;continue;}
                        bool distal=a.tip&&b.tip||a.tip&&c.tip||b.tip&&c.tip;
                        skinFaces.Add(new Facet{a=a.p,b=b.p,c=c.p,part=a.digit+(distal?5:0)});
                        continue;
                    }
                    if(float.IsInfinity(a.distance)||float.IsInfinity(b.distance)||float.IsInfinity(c.distance)){++omitted;continue;}
                    var d=fingers[a.digit];
                    ++d.faces;
                    if(Refine(d,a,b,c,0))++d.cross;
                }
            }

            static string Mm(float value)=>float.IsInfinity(value)?"NA":value.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);
            static string Digit(int k)=>k switch{0=>"index",1=>"middle",2=>"ring",3=>"little",_=>"thumb"};
            internal void Measure(ValleyHands.Chain hand){
                ReadWalls();
                var mesh=new Mesh{name="Cassette review skin"};
                try{
                    foreach(var skin in hand.model.GetComponentsInChildren<SkinnedMeshRenderer>())
                        if(Visible(skin))ReadHand(skin,hand,mesh);
                }finally{UnityEngine.Object.Destroy(mesh);}
                bool covered=directed&&renderers>0&&missing==0;
                foreach(var d in fingers)covered&=d.tips>0&&d.unresolved<=.161f;
                Debug.Log($"MAG-SKIN id={id} pose={phase} baked={renderers} vertices={vertices} excluded={ambiguous} skippedFaces={omitted} unreadable={missing} core={panels.Count} faces={outerFaces} reoriented={flips} unsignedFaces={mixed.Count} rmsMm={rms:F3} maxTransformMm={peak:F3} directed={directed} coverage={covered} affineBakes={affineBakes} rigidBakes={rigidBakes}");
                for(int i=0;i<5;i++){
                    var d=fingers[i];
                    string gap=d.used>0?Mm(Mathf.Max(0,d.min)):"NA";
                    string depth=d.used>0?Mm(Mathf.Max(0,-d.min)):"NA";
                    string other=d.other>0?Mm(Mathf.Sqrt(d.mixed)):d.used+d.rim>0?">3":"NA";
                    Debug.Log($"MAG-DIGIT id={id} pose={phase} finger={Digit(i)} vertices={d.used} distal={d.tips} edgeExcluded={d.rim} faces={d.faces} refined={d.sub} leafMm={d.unresolved:F3} near05={d.near} inside02={d.under} crossingFaces={d.cross} signedMm={Mm(d.min)} distalMm={Mm(d.distal)} gapMm={gap} depthMm={depth} pointMm={d.at:F2} unsignedNear={d.other} unsignedMm={other} unsignedPart={d.part}");
                }
            }
        }

        // The old pad residual measured how closely the hand reached its
        // target, even if that target was in mid-air. Sample against the
        // actual posed toy shell and button faces as an independent check.
        static bool ToyPadSurface(int id,string phase,bool support,ValleyHands.Chain hand,Transform prop,bool cassette=false){
            var tips=new Vector3[5];
            var distance=new float[5];
            for(int k=0;k<5;k++){
                tips[k]=hand.DigitPad(k);
                distance[k]=float.PositiveInfinity;
            }
            static float Edge(Vector3 offset,Vector3 segment){
                float f=Mathf.Clamp01(Vector3.Dot(offset,segment)/Mathf.Max(1e-18f,segment.sqrMagnitude));
                return (offset-segment*f).sqrMagnitude;
            }
            int surfaces=0,missing=0;
            var verts=new System.Collections.Generic.List<Vector3>();
            var faces=new System.Collections.Generic.List<int>();
            foreach(var part in prop.GetComponentsInChildren<MeshFilter>()){
                if(part.name!=(cassette?"Cartridge part":"Launcher part"))continue;
                var mesh=part.sharedMesh;
                if(!mesh||!mesh.isReadable){missing++;continue;}
                ++surfaces;
                var matrix=part.transform.localToWorldMatrix;
                mesh.GetVertices(verts);
                for(int i=0;i<verts.Count;i++)verts[i]=matrix.MultiplyPoint3x4(verts[i]);
                mesh.GetTriangles(faces,0);
                for(int i=0;i<faces.Count;i+=3){
                    var a=verts[faces[i]];var b=verts[faces[i+1]];var c=verts[faces[i+2]];
                    var ab=b-a;var bc=c-b;var ca=a-c;
                    var normal=Vector3.Cross(ab,-ca);
                    float area=normal.sqrMagnitude;
                    if(area<=1e-21f)continue;
                    for(int k=0;k<5;k++){
                        var p=tips[k];
                        var ap=p-a;
                        float d=Vector3.Dot(ap,normal);
                        float sq=d*d/area;
                        if(sq>=distance[k])continue;
                        if(Vector3.Dot(Vector3.Cross(ab,ap),normal)<0||
                           Vector3.Dot(Vector3.Cross(bc,p-b),normal)<0||
                           Vector3.Dot(Vector3.Cross(ca,p-c),normal)<0)
                            sq=Mathf.Min(Edge(ap,ab),Mathf.Min(Edge(p-b,bc),Edge(p-c,ca)));
                        distance[k]=Mathf.Min(distance[k],sq);
                    }
                }
            }
            float Mm(int k)=>1000*Mathf.Sqrt(distance[k]);
            string label=cassette?"MAG-SURFACE":"TOY-SURFACE";
            // These are distances from pad centres to triangles. They cannot
            // distinguish a buried finger from one touching the outer face.
            // Reject an escaped finger even when the socket itself is exact.
            int near=0;
            float peak=0;
            for(int i=0;i<5;i++){
                float gap=Mm(i);
                if(gap<=11)++near;
                peak=Mathf.Max(peak,gap);
            }
            bool close=surfaces>0&&missing==0&&near>=3&&Mm(4)<=14&&peak<=(id==3?14:18);
            if(cassette&&id==2){
                // Signed spacing catches fingers that trade places while
                // still landing within the distance limit on the same face.
                float pitch=float.PositiveInfinity;
                for(int k=1;k<4;k++)
                    pitch=Mathf.Min(pitch,Vector3.Dot(tips[k]-tips[k-1],prop.forward)*1000);
                Debug.Log($"MAG-ROW id={id} pose={phase} pitchMm={pitch:F3} ordered={pitch>0}");
                close&=pitch>0;
            }
            Debug.Log($"{label} id={id} pose={phase} left={support} count={surfaces} unreadable={missing} indexMm={Mm(0):F3} middleMm={Mm(1):F3} ringMm={Mm(2):F3} littleMm={Mm(3):F3} thumbMm={Mm(4):F3} near={near} maxMm={peak:F3} wrist={hand.ReviewWristBend:F2} overlapMm={hand.JointOverlap()*1000:F3} locked={hand.GripLocked} close={close}");
            // Keep the historical target/surface gate independent. A missing
            // bake or an ambiguous rim is a diagnostic, never a gameplay edit.
            if(cassette&&support&&(id is 2 or 3)){
                try{new CartridgeSkinReview(id,phase,prop).Measure(hand);}
                catch(System.Exception error){
                    Debug.LogWarning($"MAG-SKIN id={id} pose={phase} coverage=False error={error}");
                }
            }
            else if(!cassette&&phase is ("hip" or "aim")){
                try{new CartridgeSkinReview(id,phase,prop).Grip(hand,support);}
                catch(System.Exception error){
                    Debug.LogWarning($"TOY-SKIN id={id} pose={phase} left={support} coverage=False error={error}");
                }
            }
            return close&&hand.ContactActive&&hand.GripLocked;
        }

        bool ToyHandReadout(int id,string phase,bool support){
            var gear=player.Equipment;
            var hand=support?player.hands.CurrentLeft:player.hands.CurrentRight;
            var contact=support?gear.SupportHand:(ValleyHandContact?)gear.MainHand;
            if(!contact.HasValue||!contact.Value.Anchored)return support&&id==2;
            var targets=gear.FingerTargets(support);
            if(targets==null||targets.Length!=5)return false;
            if(phase is "hip" or "aim" or "home" or "card" or "flip")ToyPadSurface(id,phase,support,hand,gear.WeaponRoot);
            var point=contact.Value.Point;
            var grip=player.view.WorldToViewportPoint(point);
            float palm=1000*hand.PalmError.magnitude;
            float anchor=1000*Vector3.Distance(hand.PalmContact,point);
            float peak=0;int worst=0;
            for(int i=0;i<5;i++){
                float miss=1000*Vector3.Distance(hand.DigitPad(i),targets[i]);
                if(miss>peak){peak=miss;worst=i;}
            }
            float index=1000*Vector3.Distance(hand.DigitPad(0),targets[0]);
            float thumb=1000*Vector3.Distance(hand.DigitPad(4),targets[4]);
            float wrist=hand.ReviewWristBend,seam=hand.ReviewSleeveGapMm;
            float crowd=1000*hand.JointOverlap();
            // Separate a target outside the hand's reach from a finger that
            // could reach it but stops against a neighbour.
            var baseJoint=hand.ReviewBone(worst,0);
            var knuckle=hand.ReviewBone(worst,1);
            var distal=hand.ReviewBone(worst,2);
            float span=Vector3.Distance(baseJoint,knuckle)+Vector3.Distance(knuckle,distal)
                +Vector3.Distance(distal,hand.DigitPad(worst));
            float beyond=1000*Mathf.Max(0,Vector3.Distance(baseJoint,targets[worst])-span);
            bool ok=hand.ContactActive&&hand.GripLocked&&wrist>=0&&wrist<45&&seam>=0&&seam<1&&palm<5&&peak<15;
            Debug.Log($"TOY-HAND id={id} pose={phase} left={support} wrist={wrist:F3} sleeveMm={seam:F3} palmMm={palm:F3} mountMm={anchor:F3} worst={worst} tipMm={peak:F3} indexMm={index:F3} thumbMm={thumb:F3} crowdMm={crowd:F3} beyondMm={beyond:F3} refitMm={hand.FrontGripGainMm:F3} x={grip.x:F3} y={grip.y:F3} pass={ok}");
            return ok;
        }

        IEnumerator ReviewToySight(string folder,int only,bool save){
            var gear=player.Equipment;
            var body=player.GetComponent<ValleyNajin>();
            var camera=player.view;
            var frame=new WaitForEndOfFrame();
            const float dt=1f/60;
            int count=0,failed=0;
            if(body)body.ReviewStepSeconds=dt;
            try{
                bool inspect=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--toy-inspect")>=0;
                for(int id=1;id<=3;id++){
                    if(only!=0&&id!=only)continue;
                    player.BenchBegin(id);
                    player.Step(dt,new ValleyPlayer.Controls{slot=id});
                    for(int n=1;n<88;n++)player.Step(dt,default);
                    gear.BenchFill(gear.Capacity);
                    bool ok=gear.Visible&&gear.Selected==id&&!gear.Busy;
                    IEnumerator Snapshot(string phase,bool side,bool checkHands,bool sight){
                        yield return frame;
                        var label=$"Toy-{id:D2}-{phase}";
                        if(checkHands){
                            ok&=ToyHandReadout(id,phase,false);
                            if(id!=2||gear.PistolBrace)ok&=ToyHandReadout(id,phase,true);
                        }
                        if(sight){
                            var rear=camera.WorldToViewportPoint(gear.RearSight);
                            var front=camera.WorldToViewportPoint(gear.FrontSight);
                            float Pixels(Vector3 p)=>new Vector2((p.x-.5f)*camera.pixelWidth,(p.y-.5f)*camera.pixelHeight).magnitude;
                            float near=Pixels(rear),far=Pixels(front);
                            float marker=Vector2.Scale(gear.ReticleOffset,new Vector2(camera.pixelWidth,camera.pixelHeight)).magnitude;
                            bool aligned=rear.z>camera.nearClipPlane&&front.z>rear.z&&
                                near<1&&far<1&&marker<1;
                            ok&=aligned;
                            if(phase=="aim")aligned&=new SightScreen().Report(id,camera,gear.WeaponRoot,Vector2.one*.5f+gear.ReticleOffset);
                            Debug.Log($"TOY-AIM id={id} pose={phase} nearPx={near:F4} farPx={far:F4} markerPx={marker:F4} pass={aligned}");
                        }
                        if(save){
                            SaveIndexFrame(folder,label,null);
                            if(side){
                                ToyHandView(folder,label,false);
                                if(phase is "hip" or "aim" or "card")ToyHandView(folder,label,false,true);
                                if(id!=2||gear.PistolBrace){
                                    ToyHandView(folder,label,true);
                                    if(phase is "hip" or "aim")ToyHandView(folder,label,true,true);
                                }
                            }
                        }
                        yield return null;
                        body?.RestoreDisplay();
                    }
                    yield return Snapshot("hip",true,true,false);
                    if(id==2){
                        // Exercise the real style input with the same weapon,
                        // including the return from the single-hand stance.
                        bool on=gear.PistolBrace&&gear.SupportHand.HasValue;
                        for(int i=0;i<26;i++)player.Step(dt,new ValleyPlayer.Controls{carryStyle=i==0});
                        bool off=!gear.PistolBrace&&!gear.SupportHand.HasValue&&gear.CarryStyle=="ONE HAND";
                        yield return Snapshot("single",false,true,false);
                        for(int i=0;i<26;i++)player.Step(dt,new ValleyPlayer.Controls{carryStyle=i==0});
                        bool again=gear.PistolBrace&&gear.SupportHand.HasValue&&gear.CarryStyle=="TWO HANDS";
                        Debug.Log($"TOY-BRACE id=2 on={on} off={off} restored={again} pass={on&&off&&again}");
                        ok&=on&&off&&again;
                        yield return Snapshot("restore",false,true,false);
                    }
                    if(inspect){
                        int loaded=gear.Ammo,total=gear.Total,discharged=gear.Shots;
                        var card=gear.ReviewCard;
                        var plate=card?card.GetComponent<MeshFilter>():null;
                        bool trim=plate&&plate.sharedMesh&&plate.sharedMesh.name==$"ValleyMesh-{id}-12";
                        var face=id==1?new Vector3(-.068f,.015f,.142f):id==2?
                            new Vector3(-.0745f,.011f,.539f):new Vector3(-.0685f,.067f,.785f);
                        float lo=float.PositiveInfinity,hi=float.NegativeInfinity,best=-1,bestPhase=0;
                        string sound="-";
                        int pictures=0;
                        for(int n=0;n<324;n++){
                            player.Step(dt,new ValleyPlayer.Controls{examine=n==0});
                            if(!gear.Observing)break;
                            float phase=gear.InspectPhase;
                            lo=Mathf.Min(lo,gear.ReviewTurn);hi=Mathf.Max(hi,gear.ReviewTurn);
                            if(trim){
                                var label=card.TransformPoint(face);
                                var screen=camera.WorldToViewportPoint(label);
                                var direction=(camera.transform.position-label).normalized;
                                float facing=Vector3.Dot(direction,-card.right);
                                if(screen.z>camera.nearClipPlane&&screen.x>.03f&&screen.x<.97f&&
                                    screen.y>.03f&&screen.y<.97f&&facing>best){best=facing;bestPhase=phase;}
                            }
                            if(phase>=.57f&&sound=="-")sound=player.sound.Touch.Sample(6);
                            if(pictures==0&&phase>=.216f){yield return Snapshot("card",true,true,false);pictures++;}
                            if(pictures==1&&phase>=.495f){yield return Snapshot("turn",false,false,false);pictures++;}
                            if(pictures==2&&phase>=.70f){yield return Snapshot("flip",false,true,false);pictures++;}
                        }
                        string expected=id==1?"TouchAxles":id==2?"TouchRunner":"TouchMarbles";
                        bool intact=loaded==gear.Ammo&&total==gear.Total&&discharged==gear.Shots;
                        bool read=trim&&pictures==3&&intact&&!gear.Observing&&hi-lo>.5f&&
                            (sound==expected+"0"||sound==expected+"1");
                        Debug.Log($"TOY-CARD id={id} trim={trim} frames={pictures} facing={best:F3} phase={bestPhase:F3} rollDeg={hi-lo:F2} clip={sound} intact={intact} pass={read}");
                        ok&=read;
                        for(int n=0;n<18;n++)player.Step(dt,default);
                    }
                    // Keep both arm chains in prop space. This separates
                    // a moving target from a finger popping to another bend.
                    var priorPads=new Vector3[10];
                    var priorGoals=new Vector3[10];
                    var priorLinks=new Vector3[10];
                    var contact=new bool[2];
                    int pairs=0,losses=0,peakDigit=-1,peakTick=-1;
                    float goalStep=0,tipStep=0,linkStep=0;
                    void TraceStance(int tick){
                        if(tick==0){
                            pairs=losses=0;peakDigit=peakTick=-1;
                            contact[0]=contact[1]=false;
                            goalStep=tipStep=linkStep=0;
                        }
                        var root=gear.WeaponRoot;
                        var undo=Quaternion.Inverse(root.rotation);
                        for(int side=0;side<2;side++){
                            var chain=side==0?player.hands.CurrentRight:player.hands.CurrentLeft;
                            var targets=gear.FingerTargets(side==1);
                            if(chain==null||targets==null||!chain.ContactActive||!chain.GripLocked){
                                ++losses;contact[side]=false;
                                continue;
                            }
                            for(int i=0;i<5;i++){
                                int at=5*side+i;
                                var point=undo*(chain.DigitPad(i)-root.position);
                                var desired=undo*(targets[i]-root.position);
                                var distal=undo*(chain.ReviewBone(i,2)-root.position);
                                if(contact[side]){
                                    ++pairs;
                                    goalStep=Mathf.Max(goalStep,Vector3.Distance(priorGoals[at],desired));
                                    tipStep=Mathf.Max(tipStep,Vector3.Distance(priorPads[at],point));
                                    float step=Vector3.Distance(priorLinks[at],distal);
                                    if(step>linkStep){linkStep=step;peakDigit=at;peakTick=tick;}
                                }
                                priorPads[at]=point;priorGoals[at]=desired;priorLinks[at]=distal;
                            }
                            contact[side]=true;
                        }
                    }
                    void StanceReport(string phase){
                        Debug.Log($"TOY-STANCE id={id} pose={phase} pairs={pairs} lost={losses} targetMm={1000*goalStep:F3} padMm={1000*tipStep:F3} linkMm={1000*linkStep:F3} left={peakDigit>=5} digit={peakDigit%5} tick={peakTick}");
                    }
                    TraceStance(0);
                    for(int n=0;n<46;n++){
                        player.Step(dt,new ValleyPlayer.Controls{aim=n==0});
                        TraceStance(n+1);
                        if(n==2)yield return Snapshot("rise",false,false,false);
                    }
                    StanceReport("raise");
                    yield return Snapshot("aim",true,true,true);
                    int shots=gear.Shots,ammo=gear.Ammo;
                    bool fed=false;
                    var hand=player.hands.CurrentRight;
                    var local=gear.WeaponRoot;
                    Vector3 InGrip(Vector3 point)=>Quaternion.Inverse(local.rotation)*(point-local.position);
                    Vector3 pad=InGrip(hand.DigitPad(0)),goal=InGrip(gear.FingerTargets(false)[0]);
                    float travel=0,reach=0,miss=0;
                    int touching=0;
                    for(int n=0;n<80&&gear.Shots==shots;n++){
                        player.Step(dt,new ValleyPlayer.Controls{trigger=n==0});
                        fed|=gear.CarOnTrack;
                        var tip=InGrip(hand.DigitPad(0));
                        var next=InGrip(gear.FingerTargets(false)[0]);
                        travel=Mathf.Max(travel,1000*Vector3.Distance(tip,pad));
                        reach=Mathf.Max(reach,1000*Vector3.Distance(goal,next));
                        miss=Mathf.Max(miss,1000*Vector3.Distance(tip,next));
                        pad=tip;goal=next;
                        if(gear.Trigger>.99f)touching++;
                    }
                    Debug.Log($"TOY-TRIGGER id={id} stepMm={travel:F3} requestMm={reach:F3} tipMm={miss:F3} touching={touching}");
                    ok&=gear.Shots==shots+1&&gear.Ammo==ammo-1&&fed&&!gear.CarOnTrack&&touching>0;
                    if(gear.Shots==shots+1)ok&=gear.ReviewToyPlane();
                    yield return Snapshot("exit",false,true,true);
                    for(int n=1;n<=60;n++){
                        player.Step(dt,default);
                        if(n==2)yield return Snapshot("lift",false,true,true);
                    }
                    yield return Snapshot("home",false,true,true);
                    TraceStance(0);
                    for(int n=0;n<54;n++){
                        player.Step(dt,new ValleyPlayer.Controls{aim=n==0});
                        TraceStance(n+1);
                    }
                    StanceReport("lower");
                    ok&=gear.Aim<.01f&&gear.motion.Rotation.sqrMagnitude<1e-5f;
                    if(!ok)failed++;
                    count++;
                    Debug.Log($"TOY-REVIEW id={id} shots={gear.Shots-shots} pass={ok}");
                }
            }finally{
                if(body)body.ReviewStepSeconds=null;
            }
            Debug.Log($"TOY-REVIEW END count={count} failures={failed}");
            Application.Quit(failed==0&&count==(only==0?3:1)?0:1);
        }
    }
}
