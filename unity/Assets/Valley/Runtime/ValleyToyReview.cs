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
                cam.CopyFrom(player.view);
                cam.enabled=false;cam.useOcclusionCulling=false;cam.targetTexture=target;
                cam.rect=new Rect(0,0,1,1);cam.aspect=4f/3;cam.nearClipPlane=.006f;
                cam.fieldOfView=39;cam.ResetProjectionMatrix();
                cam.transform.SetPositionAndRotation(aim+off,Quaternion.LookRotation(-off,gun.up));
                cam.Render();
                SaveIndexFrame(folder,label+(thumb?"-thumb":support?"-left":"-right"),target);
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
                internal float unresolved;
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
                    Vertex(sample);
                }
                var triangles=mesh.triangles;
                for(int i=0;i<triangles.Length;i+=3){
                    var a=samples[triangles[i]];var b=samples[triangles[i+1]];var c=samples[triangles[i+2]];
                    if(a.digit<0||a.digit!=b.digit||a.digit!=c.digit||
                       float.IsInfinity(a.distance)||float.IsInfinity(b.distance)||float.IsInfinity(c.distance)){++omitted;continue;}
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
                            if(id!=2)ok&=ToyHandReadout(id,phase,true);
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
                                if(id!=2)ToyHandView(folder,label,true);
                            }
                        }
                        yield return null;
                        body?.RestoreDisplay();
                    }
                    yield return Snapshot("hip",true,true,false);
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
                    for(int n=0;n<46;n++){
                        player.Step(dt,new ValleyPlayer.Controls{aim=n==0});
                        if(n==2)yield return Snapshot("rise",false,false,false);
                    }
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
                    player.Step(dt,new ValleyPlayer.Controls{aim=true});
                    for(int n=1;n<54;n++)player.Step(dt,default);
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
