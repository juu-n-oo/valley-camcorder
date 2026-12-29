using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Used only in the --panel-clearance seat sweep. Read rendered triangles
    // directly: cabin collision boxes deliberately span open doorways.
    internal sealed partial class ValleyBoardingProbe
    {
        // Diagnostic-only broad phase. Store the original extrema to keep
        // fitting and overlap checks cheap across the dense skinned meshes.
        struct Box3 {
            internal Vector3 min,max;
            internal Vector3 center=>(min+max)*.5f;
            internal Vector3 size=>max-min;
            internal Box3(Vector3 p){min=max=p;}
            internal void Inflate(float pad){
                min-=Vector3.one*pad;max+=Vector3.one*pad;
            }
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            internal void Encapsulate(Vector3 point){
                if(point.x<min.x)min.x=point.x;if(point.y<min.y)min.y=point.y;if(point.z<min.z)min.z=point.z;
                if(point.x>max.x)max.x=point.x;if(point.y>max.y)max.y=point.y;if(point.z>max.z)max.z=point.z;
            }
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            internal void Encapsulate(in Box3 box){
                if(box.min.x<min.x)min.x=box.min.x;if(box.min.y<min.y)min.y=box.min.y;if(box.min.z<min.z)min.z=box.min.z;
                if(box.max.x>max.x)max.x=box.max.x;if(box.max.y>max.y)max.y=box.max.y;if(box.max.z>max.z)max.z=box.max.z;
            }
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            internal readonly bool Intersects(in Box3 b)=>
                min.x<=b.max.x&&max.x>=b.min.x&&min.y<=b.max.y&&max.y>=b.min.y&&min.z<=b.max.z&&max.z>=b.min.z;
        }
        readonly struct Face {
            internal readonly Vector3 a,b,c;
            internal readonly Box3 bounds;
            internal readonly int source;
            internal Face(Vector3 p,Vector3 q,Vector3 r,int index=0){
                source=index;
                a=p;b=q;c=r;
                var box=new Box3(p);
                box.Encapsulate(q);box.Encapsulate(r);
                bounds=box;
            }
            // Test both edge sets. A triangle can cut a thin panel with every
            // vertex outside. Parallel contact and touching endpoints alone do
            // not count as a transverse crossing.
            bool Pierces(Vector3 start,Vector3 end,Vector3 normal,out Vector3 hit){
                float u=Vector3.Dot(start-a,normal),v=Vector3.Dot(end-a,normal);
                if(u*v<0){
                    hit=start+(end-start)*(u/(u-v));
                    if(Inside(hit,normal))return true;
                }
                hit=default;
                return false;
            }
            internal bool Cuts(in Face other,out Vector3 hit){
                var n=Vector3.Cross(b-a,c-a);
                var m=Vector3.Cross(other.b-other.a,other.c-other.a);
                return Pierces(other.a,other.b,n,out hit)||Pierces(other.b,other.c,n,out hit)||
                    Pierces(other.c,other.a,n,out hit)||other.Pierces(a,b,m,out hit)||
                    other.Pierces(b,c,m,out hit)||other.Pierces(c,a,m,out hit);
            }
            static float Edges(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
                var u=b-a;
                var v=d-c;
                var w=a-c;
                float uu=u.sqrMagnitude,vv=v.sqrMagnitude;
                float uw=Vector3.Dot(u,w),vw=Vector3.Dot(v,w),uv=Vector3.Dot(u,v);
                float det=uu*vv-uv*uv;
                float s=det>1e-15f?Mathf.Clamp01((uv*vw-uw*vv)/det):0;
                float t=vv>1e-12f?Mathf.Clamp01((vw+s*uv)/vv):0;
                s=uu>1e-12f?Mathf.Clamp01((t*uv-uw)/uu):0;
                return (w+u*s-v*t).sqrMagnitude;
            }
            bool Inside(Vector3 p,Vector3 n){
                return Vector3.Dot(Vector3.Cross(b-a,p-a),n)>=0 &&
                    Vector3.Dot(Vector3.Cross(c-b,p-b),n)>=0 &&
                    Vector3.Dot(Vector3.Cross(a-c,p-c),n)>=0;
            }
            internal float Gap(Vector3 from,Vector3 to){
                var n=Vector3.Cross(b-a,c-a);
                float n2=n.sqrMagnitude;
                float nearest=float.PositiveInfinity;
                if(n2>1e-16f){
                    float start=Vector3.Dot(from-a,n),end=Vector3.Dot(to-a,n);
                    if(start*end<=0&&start!=end&&Inside(from+(to-from)*(start/(start-end)),n))return 0;
                    if(Inside(from,n))nearest=start*start/n2;
                    if(Inside(to,n))nearest=Mathf.Min(nearest,end*end/n2);
                }
                nearest=Mathf.Min(nearest,Edges(from,to,a,b));
                nearest=Mathf.Min(nearest,Edges(from,to,b,c));
                return Mathf.Min(nearest,Edges(from,to,c,a));
            }
        }
        sealed partial class Node {
            Box3 bounds;
            readonly Node left,right;
            readonly int lo,hi;
            internal Node(Face[] faces,int start,int end,int depth=0){
                lo=start;hi=end;
                var box=faces[lo].bounds;
                for(int i=start+1;i<end;i++)box.Encapsulate(faces[i].bounds);
                bounds=box;
                if(end-start<=10||depth>=32)return;
                Vector3 size=box.size;
                int axis=size.x>size.y?(size.x>size.z?0:2):(size.y>size.z?1:2);
                float split=box.center[axis];
                int j=start;
                for(int i=start;i<end;i++)if(faces[i].bounds.center[axis]<split){
                    if(i!=j)(faces[j],faces[i])=(faces[i],faces[j]);
                    j++;
                }
                if(j==start||j==end)j=(start+end)/2;
                left=new Node(faces,start,j,depth+1);
                right=new Node(faces,j,end,depth+1);
            }
            internal Box3 Refit(Face[] faces,Vector3[] points,int[] tri){
                if(left!=null){
                    bounds=left.Refit(faces,points,tri);
                    bounds.Encapsulate(right.Refit(faces,points,tri));
                }else for(int i=lo;i<hi;i++){
                    int k=faces[i].source;
                    faces[i]=new Face(points[tri[k]],points[tri[k+1]],points[tri[k+2]],k);
                    if(i==lo)bounds=faces[i].bounds;
                    else bounds.Encapsulate(faces[i].bounds);
                }
                return bounds;
            }
            internal bool Crossing(Face[] a,Node other,Face[] b,out Vector3 hit,float minY,float maxY){
                hit=default;
                if(!bounds.Intersects(other.bounds)||bounds.max.y<minY||other.bounds.max.y<minY||
                   bounds.min.y>=maxY||other.bounds.min.y>=maxY)return false;
                if(left!=null&&(other.left==null||hi-lo>=other.hi-other.lo))
                    return left.Crossing(a,other,b,out hit,minY,maxY)||right.Crossing(a,other,b,out hit,minY,maxY);
                if(other.left!=null)
                    return Crossing(a,other.left,b,out hit,minY,maxY)||Crossing(a,other.right,b,out hit,minY,maxY);
                for(int i=lo;i<hi;i++)if(a[i].bounds.Intersects(other.bounds))
                    for(int j=other.lo;j<other.hi;j++)
                        if(a[i].bounds.Intersects(b[j].bounds)&&a[i].Cuts(b[j],out hit)&&hit.y>=minY&&hit.y<maxY)return true;
                return false;
            }
            // Only used by --seat-focus. Visit all intersecting leaves: the
            // first triangle on a skinned body need not be the only limb.
            internal void Visit(Face[] a,Node other,Face[] b,Action<int,int,Vector3> report){
                if(!bounds.Intersects(other.bounds))return;
                if(left!=null&&(other.left==null||hi-lo>=other.hi-other.lo)){
                    left.Visit(a,other,b,report);right.Visit(a,other,b,report);return;
                }
                if(other.left!=null){
                    Visit(a,other.left,b,report);Visit(a,other.right,b,report);return;
                }
                for(int i=lo;i<hi;i++)if(a[i].bounds.Intersects(other.bounds))
                    for(int j=other.lo;j<other.hi;j++)
                        if(a[i].bounds.Intersects(b[j].bounds)&&a[i].Cuts(b[j],out var at))
                            report(a[i].source,b[j].source,at);
            }
            internal float Gap(Face[] faces,Vector3 a,Vector3 b,Box3 range,float best){
                if(!bounds.Intersects(range))return best;
                if(left!=null){
                    best=left.Gap(faces,a,b,range,best);
                    return best==0?0:right.Gap(faces,a,b,range,best);
                }
                for(int i=lo;i<hi&&best>0;i++)
                    if(faces[i].bounds.Intersects(range))best=Mathf.Min(best,faces[i].Gap(a,b));
                return best;
            }
        }
        sealed class Geometry {
            internal Face[] faces;
            internal Node tree;
            internal Geometry(Mesh mesh){
                var points=mesh.vertices;var tri=mesh.triangles;
                faces=new Face[tri.Length/3];
                for(int i=0;i<faces.Length;i++)
                    faces[i]=new Face(points[tri[i*3]],points[tri[i*3+1]],points[tri[i*3+2]]);
                tree=new Node(faces,0,faces.Length);
            }
        }
        readonly List<(MeshFilter mesh,Geometry data)> panels=new();
        readonly Dictionary<string,(float depth,string panel,int step)> worst=new();
        // Optional, review-only triangle checks. Keep the ordinary PANEL
        // measurement and screenshot quota independent of this slower pass.
        sealed partial class Surface {
            internal string name;
            internal string kind;
            internal int serial;
            internal string region;
            internal bool equipment;
            internal string layer;
            Mesh boundSource;
            string[] byTriangle;
            static string Limb(int j,bool npc){
                if(npc)return j switch {
                    5=>"head",6=>"upperL",7=>"foreL",8=>"handL",12=>"upperR",13=>"foreR",14=>"handR",
                    9 or 10=>"legL",11=>"shoeL",15 or 16=>"legR",17=>"shoeR",_=>"torso"};
                return j switch {
                    2=>"head",3=>"upperL",4 or 23=>"foreL",5=>"upperR",6 or 24=>"foreR",
                    7 or 8=>"legL",9 or 10=>"legR",19=>"shoeL",20=>"shoeR",_=>"torso"};
            }
            internal void Describe(Renderer r,Transform[] joints,string hint){
                equipment=hint=="equipment";
                layer=equipment?"weapon":name.Contains("School_")||name.Contains("uniform")||name.Contains("sleeve")||name.Contains("shirt")||name.Contains("pants")?"outfit":
                    r.name.StartsWith("Index ")?"accessory":joints==null?"cabin":"body";
                if(joints==null){region=kind;return;}
                var label=r.name;
                if(label.StartsWith("Index ")){
                    region=label switch {"Index 3"=>"visor","Index 4"=>"bracelet","Index 6"=>"necklace","Index 9"=>"band",_=>"accessory"};
                    return;
                }
                if(hint!=null){region=hint;return;}
                if(label.Contains("ponytail")){region="hair";return;}
                bool npc=seat>=0;
                int Find(Transform bone){
                    for(var t=bone;t;t=t.parent){
                        int j=Array.IndexOf(joints,t);
                        if(j>=0)return j;
                    }
                    return -1;
                }
                int fixedBone=Find(r.transform);
                region=fixedBone>=0?Limb(fixedBone,npc):"unclassified";
                if(r is not SkinnedMeshRenderer sk||!topology.isReadable)return;
                if(boundSource!=topology){
                    boundSource=topology;byTriangle=null;
                    var weights=topology.boneWeights;
                    if(weights.Length!=points.Length)return;
                    var jointMap=Array.ConvertAll(sk.bones,Find);
                    byTriangle=new string[tri.Length/3];
                    for(int k=0;k<tri.Length;k+=3){
                        int a=weights[tri[k]].boneIndex0,b=weights[tri[k+1]].boneIndex0,c=weights[tri[k+2]].boneIndex0;
                        int j=b==c?b:a;
                        if(j>=0&&j<jointMap.Length&&jointMap[j]>=0)byTriangle[k/3]=Limb(jointMap[j],npc);
                    }
                }
            }
            internal string At(int triangle)=>region=="unclassified"||region=="torso"
                ?byTriangle?[triangle/3]??region:region;
            internal void Observe(Surface other,Action<int,int,Vector3> report){
                if(!swept.Intersects(other.swept))return;
                EnsureTree();other.EnsureTree();
                tree.Visit(faces,other.tree,other.faces,report);
            }
            internal int seat;
            internal Transform[] bones;
            Mesh topology;
            Matrix4x4 previous;
            Vector3[] points;
            int[] tri;
            Face[] faces;
            Node tree;
            Box3 swept;
            bool needsRefit;
            internal bool Fit(Renderer renderer,Matrix4x4 basis,Mesh scratch,List<Vector3> verts){
                var skin=renderer as SkinnedMeshRenderer;
                Mesh source=skin?skin.sharedMesh:renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if(!source||source.vertexCount==0||!skin&&!source.isReadable)return false;
                for(int i=0;i<source.subMeshCount;i++)
                    if(source.GetTopology(i)!=MeshTopology.Triangles)return false;
                // BakeMesh(true) compensates for the hierarchy scale. The
                // Transform matrix below applies that scale once, in vehicle space.
                var matrix=basis*(skin?skin.transform.localToWorldMatrix:renderer.localToWorldMatrix);
                bool rebuild=topology!=source||points==null;
                if(!rebuild&&!skin&&previous==matrix)return true;
                Mesh data=source;
                if(skin){skin.BakeMesh(scratch,true);data=scratch;}
                data.GetVertices(verts);
                if(rebuild||points.Length!=verts.Count){
                    topology=source;tri=data.triangles;
                    if(tri.Length<3||verts.Count==0){tree=null;points=null;return false;}
                    points=new Vector3[verts.Count];
                    // Build only if another body can actually reach this part.
                    // Most passengers only overlap their own seat and trim.
                    faces=null;tree=null;
                }
                previous=matrix;
                swept=new Box3(points[0]=matrix.MultiplyPoint3x4(verts[0]));
                for(int i=1;i<points.Length;i++){
                    points[i]=matrix.MultiplyPoint3x4(verts[i]);
                    swept.Encapsulate(points[i]);
                }
                needsRefit=true;
                return true;
            }
            void EnsureTree(){
                if(!needsRefit)return;
                if(tree==null){
                    faces=new Face[tri.Length/3];
                    for(int k=0;k<tri.Length;k+=3)
                        faces[k/3]=new Face(points[tri[k]],points[tri[k+1]],points[tri[k+2]],k);
                    tree=new Node(faces,0,faces.Length);
                }else tree.Refit(faces,points,tri);
                needsRefit=false;
            }
            internal bool Crosses(Surface other,out Vector3 at,float minY=float.NegativeInfinity,float maxY=float.PositiveInfinity){
                at=default;
                if(!swept.Intersects(other.swept)||swept.max.y<minY||other.swept.max.y<minY||
                   swept.min.y>=maxY||other.swept.min.y>=maxY)return false;
                EnsureTree();other.EnsureTree();
                return tree.Crossing(faces,other.tree,other.faces,out at,minY,maxY);
            }
        }
        sealed class SurfaceReview {
            readonly ValleyHouseArmor car;
            readonly bool every,quick,details,focus;
            readonly HashSet<Renderer> seen=new();
            readonly HashSet<(int,string,int,string)> seenParts=new();
            readonly HashSet<string> inventory=new();
            bool leftVisible,rightVisible;
            readonly List<string> focusRows=new();
            int serial,hidden,inactive,unmapped,unsupported,unreadable,frame,weaponCount;
            bool inspect;
            void ObservePair(Surface actor,Surface target){
                // Keep both hands and both sides of a shared skin distinct.
                // Use renderer instances, not a broad trim/seat label.
                actor.Observe(target,(ia,ib,p)=>{
                    string from=actor.At(ia),to=target.At(ib);
                    if(!seenParts.Add((actor.serial,from,target.serial,to)))return;
                    string reason=target.kind;
                    if(actor.equipment||target.equipment)reason="equipment";
                    else if(target.name.Contains("Leather_helm"))reason="wheel";
                    else if(reason=="seat"&&actor.seat>=0&&target.seat!=actor.seat)reason="otherSeat";
                    focusRows.Add($"step={frame} actor={actor.seat} peer={target.seat} source={actor.name} id={actor.serial} part={from} layer={actor.layer} tri={ia/3} target={target.name} id2={target.serial} part2={to} layer2={target.layer} tri2={ib/3} reason={reason} point={p.x:F4},{p.y:F4},{p.z:F4}");
                });
            }
            readonly List<string> crossings=new(),seatZones=new();
            readonly ValleyHands hands;
            readonly Dictionary<Renderer,Surface> cache=new();
            readonly List<Renderer> renderers=new();
            readonly List<Vector3> vertices=new();
            readonly List<Surface> occupants=new(),interior=new();
            readonly Dictionary<(int fromSeat,string type,int toSeat),(int step,int hits,string detail)> events=new();
            readonly HashSet<(int,string,int)> touched=new();
            readonly HashSet<Renderer> skipped=new();
            readonly List<Renderer> stale=new();
            int samples,emptyActors;
            public SurfaceReview(ValleyHouseArmor rig,string[] args){
                car=rig;
                focus=Array.IndexOf(args,"--seat-focus")>=0;
                every=Array.IndexOf(args,"--seat-surfaces-all")>=0;
                details=Array.IndexOf(args,"--seat-surface-steps")>=0;
                quick=Array.IndexOf(args,"--seat-surfaces-quick")>=0;
                hands=UnityEngine.Object.FindAnyObjectByType<ValleyPlayer>()?.hands;
            }
            static string Label(string value)=>value.Replace(' ','_').Replace('/','_');
            static string Kind(string value){
                if(value.StartsWith("Seat "))return "seat";
                if(value.Contains(" enamel ")){
                    int i=value.LastIndexOf(' ');
                    return int.TryParse(value.Substring(i+1),out int part)&&part>=1&&part<=4?"outerDoor":"shell";
                }
                if(value.Contains("door")||value.Contains("leaf")||value.Contains("liner")||
                   value.StartsWith("Reveal ")||value.StartsWith("Door "))return "door";
                if(value.Contains("glass")||value.StartsWith("Windshield"))return "glass";
                if(value.StartsWith("Cabin returns")||value.StartsWith("Recessed footwell")||
                   value.StartsWith("Leather helm"))return "trim";
                return null;
            }
            void Gather(Transform root,int seat,Transform[] joints,Mesh temp,bool accessory=false,string hint=null){
                bool actor=joints!=null;
                var group=actor?occupants:interior;
                int before=group.Count;
                root.GetComponentsInChildren(inspect,renderers);
                var basis=car.transform.worldToLocalMatrix;
                foreach(var r in renderers){
                    if(inspect){
                        if(!actor&&r.gameObject.activeInHierarchy&&r.enabled&&!r.forceRenderingOff&&Kind(r.name)==null&&!r.name.StartsWith("Rotary handle")&&!r.name.Contains(" shutter ")&&!r.name.StartsWith("Ribbed sleeve")){unmapped++;continue;}
                        if(!seen.Add(r))continue;
                        if(!r.gameObject.activeInHierarchy){inactive++;continue;}
                        if(!r.enabled||r.forceRenderingOff){hidden++;continue;}
                        if(!(r is MeshRenderer||r is SkinnedMeshRenderer)){unsupported++;continue;}
                    }else if(!r.enabled||r.forceRenderingOff||!(r is MeshRenderer||r is SkinnedMeshRenderer))continue;
                    if(!cache.TryGetValue(r,out var item)){
                        string type=actor?"actor":Kind(r.name);
                        if(type==null&&inspect&&(r.name.StartsWith("Rotary handle")||r.name.Contains(" shutter ")||r.name.StartsWith("Ribbed sleeve")))type="control";
                        if(type==null){if(inspect)unmapped++;continue;}
                        var label=actor&&r.transform.parent?r.transform.parent.name+"_"+r.name:r.name;
                        item=cache[r]=new Surface{kind=type,name=Label(label),seat=seat,serial=++serial};
                        // A planned contact with the selected cushion must not
                        // mask a strike on a neighbouring seat or headrest.
                        if(type=="seat"){
                            if(!car.Scout)item.seat=0;
                            else foreach(var place in car.places)
                                if(r.name.StartsWith("Seat "+place.Cushion+" / "))item.seat=place.index;
                        }
                    }
                    if(!inspect&&item.kind=="control")continue;
                    if(!item.Fit(r,basis,temp,vertices)){skipped.Add(r);if(inspect)unreadable++;continue;}
                    if(actor)item.seat=seat;
                    item.bones=joints;
                    if(inspect){
                        item.Describe(r,joints,hint);
                        if(actor)inventory.Add(seat+"."+item.layer+"."+item.region);
                        if(item.equipment)weaponCount++;
                        if(actor&&seat==-1){
                            leftVisible|=item.region=="handL";
                            rightVisible|=item.region=="handR";
                        }
                    }
                    group.Add(item);
                }
                if(actor&&!accessory&&group.Count==before)emptyActors++;
            }
            static int Joint(Surface item,Vector3 world){
                int result=-1;float gap=float.PositiveInfinity;
                for(int i=0;i<item.bones.Length;i++){
                    if(!item.bones[i])continue;
                    float sq=(world-item.bones[i].position).sqrMagnitude;
                    if(sq<gap){gap=sq;result=i;}
                }
                return result;
            }
            // First hip contact with the cushion must never suppress a separate
            // intersection higher up on the same upholstered mesh. Heights are
            // measured above the bucket origin; the headrest starts at .80.
            void SeatZone(Surface actor,Surface seat,int step,string zone,float from,float to){
                var key=(actor.seat,zone,seat.seat);
                if(touched.Contains(key)||!actor.Crosses(seat,out var p,from,to))return;
                touched.Add(key);
                int joint=Joint(actor,car.transform.TransformPoint(p));
                seatZones.Add($"actor={actor.seat} seat={seat.seat} step={step} zone={zone} bone={joint} source={actor.name} target={seat.name} vehicle={p.x:F4},{p.y:F4},{p.z:F4}");
            }
            void Pair(Surface actor,Surface target,int step){
                if(details&&target.kind=="seat"&&car.Scout&&target.seat>=0&&
                   (actor.seat<0||step==6&&actor.seat==target.seat)){
                    float y=car.places[target.seat].Cushion.y;
                    SeatZone(actor,target,step,"back",y+.28f,y+.78f);
                    SeatZone(actor,target,step,"headrest",y+.78f,float.PositiveInfinity);
                }
                var key=(actor.seat,target.kind,target.seat);
                if(touched.Contains(key)||!actor.Crosses(target,out var p))return;
                touched.Add(key);
                if(details){
                    // The summary retains the first pair only. A cap touching
                    // the rim on entry and fingers on the rim when seated are
                    // different contacts, even when both involve the same part.
                    crossings.Add($"pair={actor.seat}:{target.kind}:{target.seat} step={step} source={actor.name} target={target.name} vehicle={p.x:F4},{p.y:F4},{p.z:F4}");
                }
                if(events.TryGetValue(key,out var prior)){
                    events[key]=(prior.step,prior.hits+1,prior.detail);
                    return;
                }
                var world=car.transform.TransformPoint(p);
                int bone=Joint(actor,world);
                int other=target.bones!=null?Joint(target,world):-1;
                events[key]=(step,1,$"source={actor.name} bone={bone} target={target.name} bone2={other} vehicle={p.x:F4},{p.y:F4},{p.z:F4}");
            }
            internal void Pose(Transform[] bones,int step,Transform weapon=null){
                bool armed=step==0;
                if(!armed&&(quick?step!=6:!every&&!(step is 2 or 5 or 7 or 10 or -2 or -5 or -8)&&!(focus&&step==6)))return;
                inspect=focus&&(armed||step is 5 or 6 or 7 or 10 or -2);
                if(inspect){
                    seen.Clear();seenParts.Clear();inventory.Clear();
                    hidden=inactive=unmapped=unsupported=unreadable=weaponCount=0;
                    frame=step;leftVisible=rightVisible=false;
                }
                samples++;
                touched.Clear();occupants.Clear();interior.Clear();
                var scratch=new Mesh();
                try{
                    var root=bones[0].parent;
                    void Hand(ValleyHands.Chain chain,string side){
                        if(chain==null)return;
                        if(inspect){
                            if(chain.frame)Gather(chain.frame,-1,bones,scratch,true,"hand"+side);
                            if(chain.upper)Gather(chain.upper,-1,bones,scratch,true,"upper"+side);
                            if(chain.forearm)Gather(chain.forearm,-1,bones,scratch,true,"fore"+side);
                        }else if(chain.frame&&chain.frame.gameObject.activeInHierarchy&&!chain.frame.IsChildOf(root))
                            Gather(chain.frame,-1,bones,scratch,true);
                    }
                    if(inspect&&weapon)Gather(weapon,-1,bones,scratch,true,"equipment");
                    if(inspect&&hands){Hand(hands.CurrentLeft,"L");Hand(hands.CurrentRight,"R");}
                    Gather(root,-1,bones,scratch);
                    Gather(car.transform,-2,null,scratch);
                    if(!inspect&&hands){Hand(hands.CurrentLeft,"L");Hand(hands.CurrentRight,"R");}
                    if(car.Scout)foreach(var place in car.places)
                        if(place.actor)Gather(place.actor.BoardBody,place.index,place.actor.BoardJoints,scratch);
                }finally{UnityEngine.Object.Destroy(scratch);}
                for(int i=0;i<occupants.Count;i++){
                    var actor=occupants[i];
                    foreach(var panel in interior){
                        if(!armed&&panel.kind!="control")Pair(actor,panel,step);
                        if(inspect)ObservePair(actor,panel);
                    }
                    for(int j=i+1;j<occupants.Count;j++){
                        var other=occupants[j];
                        if(!armed&&other.seat!=actor.seat)Pair(actor,other,step);
                        if(inspect&&(other.seat!=actor.seat||actor.equipment!=other.equipment))ObservePair(actor,other);
                    }
                }
                if(inspect)focusRows.Add($"step={step} actors={occupants.Count} cabin={interior.Count} equipment={weaponCount} explicitHandL={leftVisible} explicitHandR={rightVisible} hidden={hidden} inactive={inactive} unmapped={unmapped} unsupported={unsupported} unreadable={unreadable} groups={string.Join(",",inventory)} contacts={seenParts.Count}");
            }
            internal void Finish(string key,bool armed=false){
                foreach(var row in focusRows)Debug.Log($"SEATFOCUS {key} {row}");
                focusRows.Clear();
                if(!armed){
                foreach(var row in events){
                    var e=row.Value;
                    Debug.Log($"SKINCUT {key} pair={row.Key.fromSeat}:{row.Key.type}:{row.Key.toSeat} firstStep={e.step} samples={e.hits} {e.detail}");
                }
                Debug.Log($"SKINREVIEW {key} samples={samples} playerAndCrew={occupants.Count} interior={interior.Count} emptyActors={emptyActors} skipped={skipped.Count}");
                foreach(string detail in crossings)Debug.Log($"SKINSTEP {key} {detail}");
                foreach(string detail in seatZones)Debug.Log($"SEATZONE {key} {detail}");
                }
                seatZones.Clear();crossings.Clear();
                events.Clear();skipped.Clear();samples=emptyActors=0;
                stale.Clear();
                foreach(var item in cache)if(!item.Key)stale.Add(item.Key);
                foreach(var keyToRemove in stale)cache.Remove(keyToRemove);
            }
        }
        readonly SurfaceReview surfaces,seated;
        internal void Seated(string key,int slot,Transform[] bones,Transform weapon){
            if(seated==null)return;
            seated.Pose(bones,0,weapon);
            seated.Finish($"{key}-W{slot:D2}",true);
        }
        int clips;
        readonly int limit;
        internal ValleyBoardingProbe(ValleyHouseArmor car,int captureLimit){
            limit=captureLimit;
            string[] args=Environment.GetCommandLineArgs();
            bool focus=Array.IndexOf(args,"--seat-focus")>=0;
            if(Array.IndexOf(args,"--seat-surfaces")>=0||focus)surfaces=new SurfaceReview(car,args);
            if(focus&&Array.IndexOf(args,"--seat-grips")>=0)seated=new SurfaceReview(car,args);
            int omitted=0;
            foreach(var filter in car.GetComponentsInChildren<MeshFilter>(true)){
                Mesh mesh=filter.sharedMesh;
                if(!mesh||!filter.name.Contains(" enamel "))continue;
                if(!mesh.isReadable||mesh.vertexCount==0){omitted++;continue;}
                panels.Add((filter,new Geometry(mesh)));
            }
            Debug.Log($"PROBE {car.name} hullParts={panels.Count} unreadable={omitted}");
        }
        // The radii are conservative skin envelopes. Report an actual crossing
        // separately from a shallow contact with cloth or a grab point.
        internal bool Pose(Transform[] bones,int step){
            const float scale=ValleyNajin.ChildScale;
            surfaces?.Pose(bones,step);
            bool crossed=false;
            foreach(var pair in panels){
                var panel=pair.mesh;
                if(!panel||!panel.gameObject.activeInHierarchy)continue;
                var matrix=panel.transform.worldToLocalMatrix;
                float factor=scale/Mathf.Max(.001f,panel.transform.lossyScale.x);
                void Part(string name,int i,int j,float radius,bool wrist=false){
                    Vector3 a=matrix.MultiplyPoint3x4(bones[i].position);
                    Vector3 b=matrix.MultiplyPoint3x4(bones[j].position);
                    if(wrist)b+=b-a;
                    float r=radius*factor;
                    var box=new Box3(a);
                    box.Encapsulate(b);box.Inflate(r);
                    float sqr=pair.data.tree.Gap(pair.data.faces,a,b,box,r*r);
                    if(sqr>=r*r)return;
                    float depth=radius-Mathf.Sqrt(sqr)/factor;
                    if(sqr<1e-10f)crossed=true;
                    if(!worst.TryGetValue(name,out var prior)||depth>prior.depth)
                        worst[name]=(depth,panel.name.Replace(' ','_'),step);
                }
                Part("leftArm",3,4,.044f);
                Part("rightArm",5,6,.044f);
                Part("leftFore",4,23,.035f,true);
                Part("rightFore",6,24,.035f,true);
                Part("leftThigh",7,8,.077f);
                Part("rightThigh",9,10,.077f);
                Part("leftShin",8,19,.054f);
                Part("rightShin",10,20,.054f);
                Part("trunk",0,16,.103f);
                Part("neck",16,2,.058f);
            }
            if(!crossed||clips>=limit)return false;
            clips++;
            return true;
        }
        internal void Finish(string key){
            foreach(var entry in worst){
                var value=entry.Value;
                Debug.Log($"PANEL {key} limb={entry.Key} depthMm={1000*ValleyNajin.ChildScale*value.depth:F2} step={value.step} part={value.panel}");
            }
            worst.Clear();
            surfaces?.Finish(key);
        }
    }
    internal sealed partial class ValleyCharacterDemo {
        // Invoked only by the optional seat review. Use the real hit and
        // patrol paths and restore the actor before the next seat case.
        internal bool ReviewCrewImpact(string key){
            if(!armor||!patrol||Fallen||Health<=48)return false;
            float health=remainingHealth,delay=healDelay,weight=flinch;
            Vector3 prior=impactDirection;
            try{
                AdvancePatrol(.02f);
                Quaternion rest=joints[2].localRotation;
                ReactToImpact(joints[2].position,body.right,6);
                float start=flinch;
                AdvancePatrol(.02f);
                float peak=Quaternion.Angle(rest,joints[2].localRotation);
                float first=flinch;
                for(int i=0;i<12;i++)AdvancePatrol(.02f);
                float recovered=Quaternion.Angle(rest,joints[2].localRotation);
                bool pass=armor&&health>remainingHealth&&first>0&&first<start&&peak>1&&flinch==0&&recovered<.15f;
                Debug.Log($"CREWIMPACT {key} blend={start:F3}/{first:F3}/{flinch:F3} angle={peak:F2} settled={recovered:F2} passed={pass}");
                return pass;
            }finally{
                remainingHealth=health;healDelay=delay;flinch=weight;impactDirection=prior;
                AdvancePatrol(.02f);
            }
        }
        internal Transform BoardBody=>body;
        internal Transform[] BoardJoints=>joints;
    }
}
