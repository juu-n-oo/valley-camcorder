using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Side profile of the painted shell, from its live triangles in
        // vehicle space. Empty window pixels do not count as sheet metal.
        // Report soft trim beyond this envelope separately from legacy
        // fallback renderers, which should not exist on a fitted vehicle.
        sealed class ShellProfile
        {
            const int Width=516,Height=324;
            const float Scale=120;
            readonly float[] skin=new float[2*Width*Height];
            float[] leaf,lining;
            int sampled,beyond;
            // Keep the historical vertex test, then compare rasterized
            // surfaces at the same position. A window seal can project over
            // a deeper return at a seam. Wheels and retained trim can also
            // sit in front of a footwell, although not part of its enamel.
            struct SideLayer {
                internal float extra,liner;
                internal int label;
            }
            readonly SideLayer[] layers;
            readonly List<string> labels=new();
            int noCentre,behind,edge,centre;
            internal ShellProfile(bool detail){
                if(detail)layers=new SideLayer[skin.Length];
            }
            internal static bool SoftPart(string name)=>
                !name.Contains("Glass")&&(name.StartsWith("Cabin returns")||name.StartsWith("Reveal ")||
                name.StartsWith("Inner door")||name.StartsWith("Recessed footwell")||
                name.Contains(" inner leaf")||name.StartsWith("Windshield"));
            // A 3x3 patch spans 16.7 mm between its outer sample centres.
            // Split discontinuities out, never remove them from the total.
            bool Continuous(int mid){
                float surface=skin[mid];
                if(surface<.53f)return false;
                for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
                    float depth=skin[mid+y*Width+x];
                    if(depth<.53f||Mathf.Abs(depth-surface)>.025f)return false;
                }
                return true;
            }
            void Classify(int at,float lateral){
                if(layers[at].extra>=lateral)++behind;
                else if(skin[at]<.53f)++noCentre;
                else if(!Continuous(at))++edge;
                else ++centre;
            }
            internal void Report(string key){
                if(layers==null)return;
                Debug.Log($"SHELL-SAMPLES key={key} beyond={beyond} masked={behind} noCentre={noCentre} edge={edge} continuous={centre} accounted={behind+noCentre+edge+centre==beyond}");
                for(int side=0;side<2;side++){
                    int total=0,open=0,covered=0,masked=0,flush=0,rim=0,panel=0;
                    float peak=0;string name="-";Vector3 point=default;
                    for(int y=Mathf.CeilToInt(.41f*Scale);y<Height-1;y++)for(int x=1;x<Width-1;x++){
                        int at=(side*Height+y)*Width+x;
                        var layer=layers[at];
                        if(layer.liner<.54f)continue;
                        ++total;
                        float gap=layer.liner-skin[at];
                        if(gap<=0){++covered;continue;}
                        if(layer.extra>=layer.liner){++masked;continue;}
                        if(skin[at]<.53f){++open;continue;}
                        if(gap<=.001f){++flush;continue;}
                        if(!Continuous(at)){++rim;continue;}
                        ++panel;
                        if(gap>peak){
                            peak=gap;
                            name=labels[layer.label].Replace(' ','_');
                            point=new Vector3(side==0?-layer.liner:layer.liner,y/Scale,(x-Width*.5f)/Scale);
                        }
                    }
                    Debug.Log($"SHELL-AREA key={key} side={(side==0?"left":"right")} total={total} covered={covered} masked={masked} opening={open} flush={flush} edge={rim} panel={panel} largestMm={peak*1000:F2} part={name} local={point:F3} accounted={covered+masked+open+flush+rim+panel==total}");
                }
            }
            float worst;
            string owner="-";
            Vector3 offender;
            Vector3 Pixel(Vector3 p)=>new(p.z*Scale+Width*.5f,p.y*Scale,p.x);
            internal void Coat(Mesh m,Matrix4x4 space,bool door=false,bool trim=false,bool extra=false,string liner=null){
                if(!m||!m.isReadable||layers==null&&(extra||liner!=null))return;
                int label=labels.Count;
                if(liner!=null)labels.Add(liner);
                if(door)leaf??=new float[Width*Height];
                if(trim)lining??=new float[Width*Height];
                var v=m.vertices;var idx=m.triangles;
                for(int i=0;i<v.Length;i++)v[i]=Pixel(space.MultiplyPoint3x4(v[i]));
                for(int i=0;i<idx.Length;i+=3){
                    var a=v[idx[i]];var p=v[idx[i+1]];var q=v[idx[i+2]];
                    if(Mathf.Max(Mathf.Abs(a.z),Mathf.Max(Mathf.Abs(p.z),Mathf.Abs(q.z)))<.48f)continue;
                    int first=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(p.x,q.x))));
                    int end=Mathf.Min(Width-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(p.x,q.x))));
                    int low=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.y,Mathf.Min(p.y,q.y))));
                    int high=Mathf.Min(Height-1,Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(p.y,q.y))));
                    var b=p-a;var c=q-a;float det=b.x*c.y-b.y*c.x;
                    if(Mathf.Abs(det)<1e-7f)continue;
                    for(int y=low;y<=high;y++)for(int x=first;x<=end;x++){
                        float u=((x-a.x)*c.y-(y-a.y)*c.x)/det;
                        float w=(b.x*(y-a.y)-b.y*(x-a.x))/det;
                        if(u<0||w<0||u+w>1)continue;
                        float side=a.z+b.z*u+c.z*w;
                        int pixel=Width*y+x;
                        if(trim){lining[pixel]=Mathf.Max(lining[pixel],-side);continue;}
                        if(door)leaf[pixel]=Mathf.Max(leaf[pixel],-side);
                        int at=(side<0?0:Width*Height)+pixel;
                        float depth=Mathf.Abs(side);
                        if(extra)layers[at].extra=Mathf.Max(layers[at].extra,depth);
                        else if(liner!=null){
                            if(depth<=layers[at].liner)continue;
                            layers[at].liner=depth;layers[at].label=label;
                        }else skin[at]=Mathf.Max(skin[at],depth);
                    }
                }
            }
            internal bool DoorClearance(string key){
                // Compare only overlapping painted door and inner card
                // pixels, independent of the adjacent windows and roof.
                int pixels=0,through=0;
                float close=float.PositiveInfinity;
                if(leaf!=null&&lining!=null)for(int i=0;i<leaf.Length;i++){
                    if(leaf[i]<=0||lining[i]<=0)continue;
                    ++pixels;
                    float gap=leaf[i]-lining[i];
                    close=Mathf.Min(close,gap);
                    if(gap<=0)++through;
                }
                bool ok=pixels>1500&&through==0&&close>.004f;
                Debug.Log($"SHELL-DOOR key={key} pixels={pixels} through={through} minMm={close*1000:F2} pass={ok}");
                return ok;
            }
            internal void Inspect(string name,Mesh m,Matrix4x4 space){
                if(!m||!m.isReadable||!SoftPart(name))return;
                Coat(m,space,liner:name);
                int hits=0;float peak=0;
                foreach(var v in m.vertices){
                    var point=space.MultiplyPoint3x4(v);
                    if(Mathf.Abs(point.x)<.54f||point.y<.41f)continue;
                    var p=Pixel(point);int x=Mathf.RoundToInt(p.x),y=Mathf.RoundToInt(p.y);
                    if(x<2||x>=Width-2||y<2||y>=Height-2)continue;
                    int mid=(p.z<0?0:Width*Height)+y*Width+x;
                    float paint=0;
                    for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++)
                        paint=Mathf.Max(paint,skin[mid+Width*j+i]);
                    if(paint<.53f)continue;
                    ++sampled;
                    float bleed=Mathf.Abs(p.z)-paint;
                    if(bleed<=.012f)continue;
                    ++beyond;++hits;peak=Mathf.Max(peak,bleed);
                    if(layers!=null)Classify(mid,Mathf.Abs(p.z));
                    if(bleed>worst){worst=bleed;owner=name;offender=point;}
                }
                if(hits>0&&BattleRules.Has("--port-details"))
                    Debug.Log($"SHELL-TRIM part={name.Replace(' ','_')} beyond={hits} peakMm={peak*1000:F2}");
            }
            internal string Claim=>$"checked={sampled} beyond={beyond} largestMm={worst*1000:F2} part={owner.Replace(' ','_')} local={offender:F3}";
        }

        internal bool CheckCoach(string key,System.Action<string> capture){
            var filters=GetComponentsInChildren<MeshFilter>();
            var hide=new List<Renderer>();
            bool layers=Scout&&BattleRules.Has("--port-layers");
            var profile=new ShellProfile(layers||Scout&&BattleRules.Has("--port-details"));
            string enamel=key+" enamel ";
            bool tapered=key is "H2T" or "H4" or "H4T";
            int coats=0,old=0,returns=0;
            var inverse=transform.worldToLocalMatrix;
            foreach(var mf in filters){
                if(!mf.TryGetComponent<Renderer>(out var r)||!r.enabled||r.forceRenderingOff)continue;
                var t=mf.transform;
                if(t.name.StartsWith(enamel)){
                    ++coats;
                    if(int.TryParse(t.name.Substring(enamel.Length),out int region)&&region<16)
                        profile.Coat(mf.sharedMesh,inverse*t.localToWorldMatrix,tapered&&region==1);
                    else profile.Coat(mf.sharedMesh,inverse*t.localToWorldMatrix,extra:true);
                    continue;
                }
                if(tapered&&t.name.StartsWith(key+" inner leaf / "))
                    profile.Coat(mf.sharedMesh,inverse*t.localToWorldMatrix,trim:true);
                if(tapered&&t.name.StartsWith("Door pulls / "))++old;
                if(Scout&&mf.sharedMesh&&scoutReturns.ContainsValue(mf.sharedMesh))++returns;
                var part=t.parent.name;
                if(part=="Track"||tracks&&part.StartsWith("W")&&part.Length==2||t.name=="Bonnet shell"){
                    profile.Coat(mf.sharedMesh,inverse*t.localToWorldMatrix,extra:true);
                    continue;
                }
                if((part is "Base" or "Cab" or "Panel" or "Chair" or "Bonnet" or "Screen" or
                    "Winder" or "Helm" or "Slide" or "Lens" or "Marker" or "Round" or
                    "Vent" or "Shield" or "Badge" or "Popup" or "Dart"||part==key)&&t.name.StartsWith(part))old++;
                hide.Add(r);
            }
            foreach(var r in hide){
                var m=r.GetComponent<MeshFilter>();
                profile.Inspect(m.name,m.sharedMesh,inverse*r.transform.localToWorldMatrix);
            }
            profile.Report(key);
            capture?.Invoke("car");
            try{
                if(layers){
                    // Hold the seats, paint, glazing and camera still.
                    // Remove just the returns used by the depth comparison.
                    foreach(var r in hide)if(ShellProfile.SoftPart(r.name))r.enabled=false;
                    capture?.Invoke("unlined");
                }
                foreach(var r in hide)r.enabled=false;
                capture?.Invoke("enamel");
            }finally{foreach(var r in hide)if(r)r.enabled=true;}
            // Two felt shutters and two telescoping leaves share the same
            // shape. All four must sit overhead and follow the active hatch.
            int expected=Scout?design is 3 or 4?26:design==7?23:24:0;
            bool ready=true;
            if(Scout){
                ready=linedScout;
                foreach(var panel in roofPanels)
                    if(!panel||panel.localPosition.y<InsideCrown-.055f)ready=false;
            }
            bool ok=HasSkin&&coats>0&&old==0&&ready&&returns==expected;
            if(tapered)ok&=profile.DoorClearance(key);
            Debug.Log($"SHELL-FIT key={key} enamel={coats} legacy={old} lining={returns}/{expected} overhead={ready} {profile.Claim} pass={ok}");
            return ok;
        }

        // Inspect the donor actually used by the vehicle. The grille is a
        // recess, so its profile can be read independently of the socket or
        // the transforms driving the animated prop. Only used by the review.
        bool ReadOpening(out Vector3 centre,out Vector2 span,out float back){
            centre=default;span=default;back=0;
            var enamel=transform.Find("S"+design+" enamel 0");
            if(!enamel||!enamel.TryGetComponent<MeshFilter>(out var part)||
                !part.sharedMesh||!part.sharedMesh.isReadable)return false;
            var points=part.sharedMesh.vertices;
            var faces=part.sharedMesh.triangles;
            // The top edge of S4's opening crosses the moving bonnet
            // group. Sample its resting enamel in the same vehicle basis.
            if(fit!=null&&fit.pieces[11] is Mesh hood&&hood.isReadable){
                int count=points.Length,old=faces.Length;
                var vertices=hood.vertices;var indices=hood.triangles;
                System.Array.Resize(ref points,count+vertices.Length);
                System.Array.Copy(vertices,0,points,count,vertices.Length);
                System.Array.Resize(ref faces,old+indices.Length);
                for(int i=0;i<indices.Length;i++)faces[old+i]=indices[i]+count;
            }
            float y0=design==4?.8f:.6f;
            float bank=design==4?.054f:.075f;
            var inner=new List<int>();
            for(int i=0;i<faces.Length;i+=3){
                var a=points[faces[i]];var b=points[faces[i+1]];var c=points[faces[i+2]];
                if(Mathf.Max(a.z,Mathf.Max(b.z,c.z))<1.45f||
                    Mathf.Min(a.x,Mathf.Min(b.x,c.x))>.11f||Mathf.Max(a.x,Mathf.Max(b.x,c.x))<-.11f||
                    Mathf.Min(a.y,Mathf.Min(b.y,c.y))>y0+.145f||Mathf.Max(a.y,Mathf.Max(b.y,c.y))<y0-.145f)continue;
                inner.Add(i);
            }
            float Surface(float x,float y){
                float top=0;
                foreach(int i in inner){
                    var a=points[faces[i]];
                    var b=points[faces[i+1]]-a;var c=points[faces[i+2]]-a;
                    float d=b.x*c.y-c.x*b.y;
                    if(Mathf.Abs(d)<1e-12f)continue;
                    float u=((x-a.x)*c.y-(y-a.y)*c.x)/d;
                    float v=(b.x*(y-a.y)-b.y*(x-a.x))/d;
                    if(u>=-.0001f&&v>=-.0001f&&u+v<=1.0001f)top=Mathf.Max(top,a.z+b.z*u+c.z*v);
                }
                return top;
            }
            float Rim(float y)=>(Surface(-bank,y)+Surface(bank,y))*.5f;
            float Edge(int x,int y){
                // The S5 bumper slopes away above the opening. Compare with
                // the surrounding painted lip at this height, not a flat plane.
                for(int i=1;i<138;i++){
                    float row=y0+.001f*i*y;
                    float front=Surface(.001f*i*x,row);
                    if(front<1.45f)return 0;
                    if(front>=Rim(row)-.020f)return i*.001f;
                }
                return 0;
            }
            float l=Edge(-1,0),r=Edge(1,0),b0=Edge(0,-1),t=Edge(0,1);
            centre=new Vector3((r-l)*.5f,y0+(t-b0)*.5f,Rim(y0));
            span=new Vector2(l+r,b0+t);
            back=Surface(centre.x,centre.y);
            return l>.020f&&r>.020f&&b0>.020f&&t>.020f&&back>1.45f&&centre.z-back>.065f;
        }

        internal bool CheckGrille(System.Action<string> snap){
            if(!assault||!grilleFace||!ReadOpening(out var centre,out var span,out var back)){
                Debug.LogError($"GRILLE S{design} missing aperture or tip");
                return false;
            }
            var tube=mount.Find(slot==1?"Gun/GunTrim":"Flame/FlameTrim");
            if(!tube||!tube.TryGetComponent<MeshFilter>(out var pipe)||!pipe.sharedMesh||
               !grilleFace.TryGetComponent<MeshFilter>(out var end)||!end.sharedMesh||!end.sharedMesh.isReadable){
                Debug.LogError($"GRILLE S{design} missing rendered parts");
                return false;
            }
            var box=pipe.sharedMesh.bounds;
            var verts=end.sharedMesh.vertices;
            float faceZ=float.NegativeInfinity;
            foreach(var p in verts)faceZ=Mathf.Max(faceZ,p.z);
            var centreBox=new Bounds();int samples=0;
            foreach(var p in verts)if(p.z>=faceZ-.00015f){
                if(samples++==0)centreBox=new Bounds(p,Vector3.zero);
                else centreBox.Encapsulate(p);
            }
            float radius=box.extents.x*tube.lossyScale.x/transform.lossyScale.x;
            float lipMiss=0,off=0,margin=1,rear=1,exposed=1;
            int poses=0;
            void Sample(string label){
                var p=transform.InverseTransformPoint(Muzzle);
                var actual=grilleFace.TransformPoint(centreBox.center);
                var dir=transform.InverseTransformDirection(Active.forward).normalized;
                var rearPoint=transform.InverseTransformPoint(tube.TransformPoint(box.center-Vector3.forward*box.extents.z));
                var q=p-dir*((p.z-centre.z)/Mathf.Max(.01f,dir.z));
                var gap=q-centre;
                off=Mathf.Max(off,gap.magnitude);
                lipMiss=Mathf.Max(lipMiss,Vector3.Distance(actual,Muzzle)/transform.lossyScale.x);
                margin=Mathf.Min(margin,Mathf.Min(span.x*.5f-Mathf.Abs(gap.x),span.y*.5f-Mathf.Abs(gap.y))-radius/dir.z);
                rear=Mathf.Min(rear,back-rearPoint.z);
                exposed=Mathf.Min(exposed,p.z-centre.z);
                ++poses;
                if(label!=null)snap?.Invoke(label);
            }
            int type=slot==1?5:6;
            bool fired=CheckPort(type,Sample);
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                yaw=i*32;pitch=j<0?-19:j>0?9:0;
                PresentPorts(false);
                Sample(i==-1&&j==-1?"left":i==1&&j==1?"right":null);
            }
            yaw=pitch=0;PresentPorts(false);
            bool ok=fired&&poses==11&&samples>=3&&off<.003f&&margin>.001f&&lipMiss<.001f&&rear>.003f&&exposed>.25f;
            Debug.Log($"GRILLE S{design} slot={slot} poses={poses} vertices={samples} openingMm={1000*centre:F2} spanMm={1000*span:F2} axisMm={1000*off:F3} freeMm={1000*margin:F3} lipMm={1000*lipMiss:F3} embedMm={1000*rear:F3} pass={ok}");
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        IEnumerator ReviewCoach(string folder,bool save,System.Action<bool> complete){
            int count=0,errors=0;
            var args=System.Environment.GetCommandLineArgs();
            int index=System.Array.IndexOf(args,"--port-model");
            string filter=index>=0&&index+1<args.Length?args[index+1]:"";
            var camera=new GameObject("Coach finish review").AddComponent<Camera>();
            var image=RenderTexture.GetTemporary(960,720,24);
            try{
                camera.CopyFrom(player.view);camera.enabled=false;
                camera.rect=new Rect(0,0,1,1);camera.aspect=4f/3;camera.targetTexture=image;
                camera.nearClipPlane=.02f;camera.fieldOfView=37;camera.ResetProjectionMatrix();
                for(int i=0;i<14;i++){
                    var kit=new HouseKit();
                    if(i<10)kit.Preset(1+i/2,(i&1)==1);
                    else kit.ScoutSet(HouseKit.Scouts[i-10]);
                    string key=kit.scout>0?"S"+kit.scout:"H"+kit.hull+(kit.tracks?"T":"");
                    if(filter.Length>0&&!string.Equals(filter,key,System.StringComparison.OrdinalIgnoreCase))continue;
                    var at=player.transform.position+Vector3.up*14;
                    var car=ValleyHouseArmor.Spawn(player,at,Vector3.forward,kit,null,true);
                    try{
                        void Capture(string layer){
                            if(!save)return;
                            void View(string shot,Vector3 point,Vector3 eye){
                                Vector3 p=car.transform.TransformPoint(point);
                                Vector3 origin=car.transform.TransformPoint(eye);
                                camera.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(p-origin));
                                camera.Render();SaveIndexFrame(folder,$"Shell-{key}-{shot}-{layer}",image);
                            }
                            if(car.Scout&&BattleRules.Has("--port-layers")){
                                View("right",new(.62f,1.10f,-.41f),new(4.00f,1.44f,-.35f));
                                if(layer=="unlined"){
                                    View("side",new(-.62f,1.10f,-.41f),new(-4.00f,1.44f,-.35f));
                                    return;
                                }
                            }
                            View("front",new(0,car.Scout?.95f:1.12f,0),new(-4.15f,2.16f,4.64f));
                            if(car.Scout||filter.Length>0||BattleRules.Has("--port-details"))
                                View("side",new(-.62f,1.10f,-.41f),new(-4.00f,1.44f,-.35f));
                            if(BattleRules.Has("--port-rear"))
                                View("rear",new(0,1.08f,0),new(4.37f,2.37f,-4.38f));
                        }
                        ++count;
                        if(!car.CheckCoach(key,Capture))++errors;
                    }finally{
                        car.gameObject.SetActive(false);Destroy(car.gameObject);
                    }
                    yield return null;
                }
            }finally{
                camera.targetTexture=null;RenderTexture.ReleaseTemporary(image);Destroy(camera.gameObject);
            }
            Debug.Log($"SHELL-FIT END count={count} failures={errors}");
            complete(count>0&&errors==0);
        }

        IEnumerator ReviewGrille(string folder,bool save,System.Action<bool> complete){
            int errors=0;
            var cam=new GameObject("Grille review").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(1024,768,24);
            try{
                cam.CopyFrom(player.view);cam.enabled=false;
                cam.rect=new Rect(0,0,1,1);cam.aspect=4f/3;cam.targetTexture=target;
                cam.nearClipPlane=.01f;cam.fieldOfView=43;cam.ResetProjectionMatrix();
                for(int n=0;n<4;n++){
                    int id=4+n/2;
                    var kit=new HouseKit();kit.ScoutSet(id);kit.flameScout=(n&1)>0;
                    var at=player.transform.position+Vector3.up*15+Vector3.back*(n*9);
                    var car=ValleyHouseArmor.Spawn(player,at,Vector3.forward,kit,null,true);
                    try{
                        void Capture(string step){
                            if(!save)return;
                            void View(string label,Vector3 offset){
                                var focus=car.transform.TransformPoint(0,id==4?.792f:.631f,1.872f);
                                var delta=car.transform.TransformVector(offset);
                                cam.transform.SetPositionAndRotation(focus+delta,Quaternion.LookRotation(-delta));
                                cam.Render();
                                SaveIndexFrame(folder,$"Grille-S{id}-{(kit.flameScout?"bell":"cap")}-{label}",target);
                            }
                            View(step,new Vector3(step=="left"?-.91f:.91f,.21f,.61f));
                            if(step=="rest")View("front",new Vector3(0,.084f,1.44f));
                        }
                        if(!car.CheckGrille(Capture))errors++;
                    }finally{car.gameObject.SetActive(false);Destroy(car.gameObject);}
                    yield return null;
                }
            }finally{cam.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(cam.gameObject);}
            Debug.Log($"GRILLE END count=4 failures={errors}");
            complete(errors==0);
        }
    }
}
