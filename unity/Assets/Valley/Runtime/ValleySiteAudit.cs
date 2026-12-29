using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal void ReviewSpawnNetwork(ValleySiteAudit survey)
        {
            if(ValleyQuarter.Live)
                survey.Note("travel","UpperLanes",transform.position,streets!=null&&streets.Connected(),"wide + narrow gate tables",0);
            foreach(var post in sites)
                survey.Note("spawn",post.label,post.marker,FindSpawn(post.marker,out _),"tested by the deployed spawn solver",0);
        }
    }
    internal sealed partial class ValleyRiffles
    {
        internal void ReviewWatershed(ValleySiteAudit audit)
        {
            for(int k=0;k<routes.Length;k++){
                var track=routes[k];
                for(int i=1;i<track.Length;i++){
                    var a=track[i-1];
                    var b=track[i];
                    int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/1.5f));
                    for(int j=0;j<=n;j++){
                        if(j==0&&i>1)continue;
                        var at=Vector3.Lerp(a,b,(float)j/n);
                        var p=new Vector3(at.x,0,at.y);
                        bool waterAtCenter=Level(p,out p.y);
                        audit.Note("channel",$"reach-{k}-{i}-{j}",p,waterAtCenter,"rendered water triangles at centre",0);
                    }
                }
            }
        }
    }
    internal sealed partial class ValleyHouseArmor
    {
        internal void InspectContacts(ValleySiteAudit audit){
            foreach(var wheel in tracks?links:wheels){
                if(tracks&&wheel.localPosition.y>.12f)continue;
                audit.Contact(tracks?"tread":"vehicle",wheel,transform);
            }
            audit.Cabin(transform,helm,foam,gun,seatBack);
        }
    }
    public sealed partial class ValleyTape
    {
        IEnumerator SurveySpace(string folder)
        {
            Application.runInBackground=true;
            player.rideTest=true;
            var eof=new WaitForEndOfFrame();
            bool urban=BattleRules.Has("--upper-block");
            ValleyBlock.Select(urban);
            BattleRules.Selection=BattleRules.Settings();
            Open(Page.Maps);yield return eof;
            Open(Page.Battle);yield return eof;
            player.StartValley(false);
            yield return null;
            var field=player.StrategicView;
            if(!field||!field.Managed||urban!=ValleyQuarter.Live){
                Debug.LogError("SURVEY missing deployment");Application.Quit(1);yield break;
            }
            field.PickRole(FieldRole.Rabbit);
            player.GetComponent<ValleyWeather>().SetSky(ValleyWeather.Sky.Fair);
            yield return eof;SaveIndexFrame(folder,"Survey-Air",null);
            if(!field.Choose("SW HQ",false)||!field.Deploy()){
                Debug.LogError("SURVEY missing base");Application.Quit(1);yield break;
            }
            float limit=Time.realtimeSinceStartup+85;
            while(field.Active&&Time.realtimeSinceStartup<limit)yield return null;
            if(field.Active||!field.MatchLive){Debug.LogError("SURVEY timed out");Application.Quit(1);yield break;}
            player.EndPhone(false);
            yield return new WaitForSeconds(1);
            yield return eof;SaveIndexFrame(folder,"Survey-Ground",null);
            Physics.SyncTransforms();
            // Do not move any fixture here. Each sample is against exactly the
            // deployed scene, with its snapped supports and authored storeys.
            int errors=0;
            try{
                using var survey=new ValleySiteAudit(folder,player);
                field.ReviewSpawnNetwork(survey);
                if(urban)survey.Block(ValleyQuarter.Site);
                else survey.Valley();
                survey.Vehicles();
                survey.Surfaces();
                errors=survey.Report();
            }
            catch(Exception e){Debug.LogException(e);errors=1;}
            Application.Quit(errors>0?1:0);
        }
    }

    // Opt-in offline audit. Signed distances in metres: positive is in the air.
    // Reports distinguish geometry candidates (manual inspection required) from
    // broken assets. Never "repair" the surveyed scene as a side effect.
    internal sealed class ValleySiteAudit:IDisposable
    {
        readonly ValleyPlayer player;
        readonly StreamWriter output;
        readonly Dictionary<string,int> samples=new(),warnings=new();
        readonly RaycastHit[] hits=new RaycastHit[48];
        int errors,unknown;
        static string Number(float f)=>f.ToString("0.######",CultureInfo.InvariantCulture);
        static string Quote(string text)=>"\""+(text??"").Replace("\"","\"\"")+"\"";
        internal ValleySiteAudit(string folder,ValleyPlayer player)
        {
            this.player=player;
            output=new StreamWriter(Path.Combine(folder,"Surfaces.csv"),false,new System.Text.UTF8Encoding(true));
            output.WriteLine("category,name,x,y,z,observation,value,status");
        }
        public void Dispose()=>output.Dispose();
        internal void Note(string key,string id,Vector3 p,bool valid,string why,float value,bool required=false)
        {
            samples.TryGetValue(key,out int n);samples[key]=n+1;
            if(!valid){
                warnings.TryGetValue(key,out int w);warnings[key]=w+1;
                if(required)errors++;
            }
            string status=valid?"ok":required?"error":"inspect";
            output.WriteLine($"{key},{Quote(id)},{Number(p.x)},{Number(p.y)},{Number(p.z)},{Quote(why)},{Number(value)},{status}");
        }
        internal int Report(){
            foreach(var pair in samples){
                warnings.TryGetValue(pair.Key,out int count);
                Debug.Log($"SURVEY {pair.Key} samples={pair.Value} inspectOrError={count}");
            }
            Debug.Log($"SURVEY done unreadable={unknown} errors={errors}");
            return errors;
        }
        float Footprint(Vector3 p,Transform skip,float reach=1.05f,bool lots=false)
        {
            int n=Physics.RaycastNonAlloc(p+Vector3.up*reach,Vector3.down,hits,reach*2,player.interactionMask,QueryTriggerInteraction.Ignore);
            float best=float.PositiveInfinity;
            for(int i=0;i<n;i++){
                var hit=hits[i];
                if(hit.normal.y<.57f||skip&&hit.collider.transform.IsChildOf(skip))continue;
                if(lots&&hit.collider.GetComponentInParent<ValleyFixture>())continue;
                float delta=p.y-hit.point.y;
                if(Mathf.Abs(delta)<Mathf.Abs(best))best=delta;
            }
            return best;
        }
        void Support(string type,string id,Vector3 low,Transform skip,float depth,float lift,float probe=.51f,bool cars=false)
        {
            float gap=Footprint(low,skip,probe,cars);
            Note(type,id,low,gap>=-depth&&gap<=lift,"height above nearest support (m)",gap);
        }
        void Pair(string key,string id,Collider a,Collider b)
        {
            if(!a||!b||a==b||!a.bounds.Intersects(b.bounds))return;
            float d=0;
            if(!Physics.ComputePenetration(a,a.transform.position,a.transform.rotation,
                                         b,b.transform.position,b.transform.rotation,out _,out d))d=0;
            Note(key,id,b.ClosestPoint(a.bounds.center),d<.0075f,"collider overlap (m)",d);
        }
        static bool Finite(Vector3 a)=>a.sqrMagnitude<float.PositiveInfinity;

        void Slope(string name,Vector3 p,Vector3 last,float max)
        {
            float rise=Mathf.Abs(p.y-last.y);
            float span=(new Vector2(last.x-p.x,last.z-p.z)).magnitude;
            if(span>.05f)Note("grade",name,p,rise<.10f||rise/span<=max,"absolute grade (rise / run)",rise/span);
        }
        // The slab, the road and the sloped theatre walk may occupy the
        // same XZ. A trigger, canopy, bench or lamp stem is not a floor.
        readonly List<MeshCollider> grades=new(),ramps=new(),underside=new(),basement=new();
        static float Cast(List<MeshCollider> set,Ray ray,float max=145){
            var d=max;
            foreach(var it in set){
                if(!it.enabled||!it.bounds.IntersectRay(ray))continue;
                if(it.Raycast(ray,out var hit,d))d=hit.distance;
            }
            return d;
        }
        void DeckSurvey(ValleyQuarter block)
        {
            for(int j=0;j<block.Sheet.geometry.Length;j++){
                var e=block.Sheet.geometry[j];
                var set=e.kind switch{
                    "Street" or "Grade"=>grades,"Ramp"=>ramps,"DeckFloor"=>basement,"Soffit"=>underside,_=>null};
                if(set!=null&&block.transform.GetChild(j).TryGetComponent<MeshCollider>(out var c))set.Add(c);
            }
        }
        void EstateSupport(Transform tr,string id,string family,bool building){
            if(!tr.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||!filter.sharedMesh.isReadable){
                Note("supports",id,tr.position,false,"missing support vertices",0,true);return;
            }
            var mesh=filter.sharedMesh;
            var b=mesh.bounds;
            // Vertical embedment is authored at the pivot. Retain signed
            // depths in the audit. Never treat the lowest tip of a horizontal
            // lamp arm, basketball rim or mirror as a foot.
            float radius=building?6:1.5f;
            float foundation=b.min.y*tr.lossyScale.y;
            var baseCentre=tr.position;
            float drop=Cast(grades,new Ray(baseCentre+Vector3.up*radius,Vector3.down),radius*2)-radius;
            Note("base-datum",id,baseCentre,Mathf.Abs(drop)<.026f,"pivot minus actual exterior road or path (m)",drop);
            var low=new Vector3[4];
            Vector3 lo=Vector3.positiveInfinity,hi=Vector3.negativeInfinity;
            for(int k=0;k<4;k++){low[k].y=float.PositiveInfinity;}
            mesh.GetVertices(verts);
            for(int k=0;k<2;k++){
                Vector2 centre=k==0?Vector2.zero:new Vector2((lo.x+hi.x)*.5f,(lo.z+hi.z)*.5f);
                foreach(var p in verts){
                    if(p.y>b.min.y+.024f)continue;
                    if(k==0){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);continue;}
                    int q=(p.x<centre.x?0:1)+(p.z<centre.y?2:0);
                    if(p.y<low[q].y)low[q]=p;
                }
            }
            for(int k=0;k<4;k++){
                if(!Finite(low[k]))continue;
                var point=tr.TransformPoint(low[k]);
                float delta=Cast(grades,new Ray(point+Vector3.up*radius,Vector3.down),radius*2)-radius;
                float extent=Vector2.Distance(new Vector2(point.x,point.z),new Vector2(baseCentre.x,baseCentre.z));
                float tolerance=(building?.1f:.032f)+extent*.155f;
                bool attached=delta<=(building?.042f:.021f)&&delta>=foundation-tolerance;
                Note(building?"foundation":"footing",id+"/"+k,point,attached,
                    $"lowest {family} point to exterior grade (m) - design offset {Number(foundation)}",delta);
            }
        }
        internal void Block(ValleyQuarter block)
        {
            DeckSurvey(block);
            var limits=block.transform.Find("Architectural limits");
            var plan=block.Sheet;
            var hulls=new List<Collider>();
            var props=new List<(ValleyQuarter.Entry e,Collider box)>();
            for(int j=0;j<plan.volumes.Length;j++){
                var item=plan.volumes[j];
                var box=limits.GetChild(j).GetComponent<BoxCollider>();
                if(item.kind is "Wing" or "Shop")hulls.Add(box);
                if(!string.IsNullOrEmpty(item.group))props.Add((item,box));
            }
            int pairs=0;
            for(int j=0;j<props.Count;j++){
                var a=props[j];
                for(int k=0;k<j;k++){
                    var b=props[k];
                    if(a.e.group==b.e.group)continue;
                    bool bench=a.e.kind=="Fence"&&b.e.kind=="Bench"||b.e.kind=="Fence"&&a.e.kind=="Bench";
                    if(bench)pairs++;
                    Pair(bench?"bench-fence":"facility",a.e.group+" "+b.e.group,a.box,b.box);
                }
                foreach(var house in hulls)Pair("facility-building",a.e.group+" "+house.name,a.box,house);
            }
            Debug.Log($"SURVEY broad phase bench-fence={pairs} facilities={props.Count} buildingVolumes={hulls.Count}");
            for(int j=0;j<plan.geometry.Length;j++){
                var part=plan.geometry[j];
                if((string.IsNullOrEmpty(part.group)&&part.kind is not ("Block" or "Arcade"))||part.kind is "Balcony" or "Roof" or "Banner")continue;
                var tr=block.transform.GetChild(j);
                bool major=part.kind is "Block" or "Arcade" or "Office";
                if(!major&&!props.Exists(e=>e.e.group==part.group))continue;
                EstateSupport(tr,major?tr.name:part.group,part.kind,major);
            }
            var garden=block.garden;
            for(int j=0;j<garden.Count;j++){
                var stem=garden.Stem(j);
                if(!stem||!stem.TryGetComponent<CapsuleCollider>(out var solid))continue;
                foreach(var wall in hulls)Pair("stem-building",stem.name+" "+wall.name,solid,wall);
                foreach(var a in props)Pair("stem-facility",stem.name+" "+a.e.group,solid,a.box);
            }
            int roadId=0;
            foreach(var road in plan.roads){
                var a=new Vector2(road.a[0],road.a[1]);
                var b=new Vector2(road.b[0],road.b[1]);
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/1.65f));
                bool past=false;
                Vector3 prev=default;
                for(int j=0;j<=steps;j++){
                    var pt=Vector2.Lerp(a,b,(float)j/steps);
                    var pos=block.transform.position+new Vector3(pt.x,72,pt.y);
                    var ray=new Ray(pos,Vector3.down);
                    float nearest=Cast(road.slope?ramps:grades,ray);
                    // Both halves share the seam. PhysX may own an exact
                    // edge hit on either triangle of the adjacent meshes.
                    if(road.slope&&(j==0||j==steps)&&nearest>=145)
                        nearest=Cast(j==0?grades:basement,ray);
                    string id=$"r{roadId}-{j}";
                    var p=pos-Vector3.up*nearest;
                    Note(road.slope?"ramp":"road",id,nearest<145?p:pos,nearest<145,
                        "continuous running surface in the assigned road layer",nearest,true);
                    if(road.slope&&nearest<145){
                        for(int wheel=-1;wheel<=1;wheel++){
                            var mark=p+Vector3.right*(wheel*2.74f);
                            float height=Cast(underside,new Ray(mark,Vector3.up),10);
                            Note("portal",id+"-"+wheel,mark,height>2.45f,
                                "soffit clearance above ramp capped at 10 m",height,true);
                        }
                    }
                    if(past&&nearest<145)Slope(id,p,prev,.28f);
                    past=nearest<145;prev=p;
                }
                roadId++;
            }
            foreach(var car in block.parking.items){
                var t=car.spec.tyres;
                for(int k=0;k<4;k++){
                    var low=car.transform.TransformPoint(new Vector3(k%2==0?-t[3]:t[3],0,t[k/2]));
                    Support("parked",car.name+" tyre "+k,low,car.transform,.016f,.016f,.30f);
                }
            }
        }
        // Sample the extremal vertex of each quadrant. Broad bounds alone are
        // unreliable for a yawed bench on a crown, or a pitched support frame.
        void MeshSupports(Transform tr,string name,bool building)
        {
            if(!tr.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||!filter.sharedMesh.isReadable)return;
            var mesh=filter.sharedMesh;
            var low=new Vector3[4];
            for(int i=0;i<4;i++)low[i].y=float.PositiveInfinity;
            var middle=mesh.bounds.center;
            foreach(var p in mesh.vertices){
                var k=(p.x<middle.x?0:1)+(p.z<middle.z?2:0);
                var v=tr.TransformPoint(p);
                if(v.y<low[k].y)low[k]=v;
            }
            for(int i=0;i<4;i++){
                if(!Finite(low[i]))continue;
                Support(building?"foundation":"footing",name+"/"+i,low[i],tr,building?1.5f:.155f,building?.124f:.065f,building?6:1.2f);
            }
        }
        internal void Valley()
        {
            var bays=Object.FindObjectsByType<ValleyBay>();
            int tested=0;
            foreach(var a in bays)if(a.Furniture&&!a.Free){
                foreach(var b in bays)if(b.Rail&&!b.Free){
                    Pair("bench-fence",a.name+" "+b.name,a.body,b.body);tested++;
                }
                MeshSupports(a.transform,a.name,false);
            }
            Debug.Log($"SURVEY broad phase bench-fence={tested} bays={bays.Length}");
            var map=player.world.Map;
            map.riffles?.ReviewWatershed(this);
            var halls=Object.FindObjectsByType<ValleyFixture>();
            var trunks=new Collider[32];
            int i=0;
            foreach(var tree in map.forestTrees){
                var p=new Vector3(tree.x,tree.y,-tree.z);
                var head=p+Vector3.up*(tree.height*.46f);
                float core=tree.height*tree.width*.019f;
                int n=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*.42f,head,core,trunks,
                    player.interactionMask,QueryTriggerInteraction.Ignore);
                for(int j=0;j<n;j++){
                    var hit=trunks[j].GetComponentInParent<ValleyFixture>();
                    if(hit&&(hit.kind is "door" or "window" or "wallPanel" or "desk" or "rack" or "table"))
                        Note("stem-building","tree-"+i+" "+hit.name,p,false,"trunk capsule intersects "+hit.kind,core);
                }
                ++i;
            }
            Debug.Log($"SURVEY broad phase Hwayang trees={i} fixtures={halls.Length}");
        }

        // The visual contour includes the actual tyre flattening and the axle
        // rotation. Bounding boxes of rotating tyres can be much too tall.
        internal void Contact(string type,Transform part,Transform vehicle){
            if(!part)return;
            var p=new Vector3(0,float.PositiveInfinity,0);
            bool analytic=false;
            foreach(var f in part.GetComponentsInChildren<MeshFilter>()){
                if(!f.sharedMesh)continue;
                if(f.sharedMesh.isReadable){
                    var tr=f.transform;
                    foreach(var v in f.sharedMesh.vertices){
                        Vector3 q=tr.TransformPoint(v);
                        if(q.y<p.y){p=q;analytic=false;}
                    }
                }
                else{
                    var local=f.sharedMesh.bounds;
                    var tr=f.transform;
                    // Support point of the axle-aligned tyre ellipsoid.
                    Vector3 r=local.extents;
                    var down=tr.localToWorldMatrix.transpose.MultiplyVector(Vector3.down);
                    Vector3 d=Vector3.Scale(down,r).normalized;
                    Vector3 q=tr.TransformPoint(local.center+Vector3.Scale(d,r));
                    if(q.y<p.y){p=q;analytic=true;}
                }
            }
            if(float.IsPositiveInfinity(p.y))return;
            float gap=Footprint(p,vehicle,.57f,true);
            bool bike=type=="bike";
            Note(type,part.name,p,gap>=-(bike?.021f:.034f)&&gap<=(bike?.032f:.045f),
                analytic?"ellipsoid / surface distance (m)":"lowest vertex / surface distance (m)",gap);
        }
        internal void Cabin(Transform car,params Transform[] parts)
        {
            var surfaces=car.GetComponentsInChildren<MeshRenderer>();
            foreach(var part in parts){
                if(!part)continue;
                Bounds outer=default;
                bool ready=false;
                foreach(var renderer in part.GetComponentsInChildren<MeshRenderer>()){
                    if(!renderer.enabled)continue;
                    if(!ready){outer=renderer.bounds;ready=true;}
                    else outer.Encapsulate(renderer.bounds);
                }
                if(!ready)continue;
                float gap=float.PositiveInfinity;
                string other="";
                foreach(var neighbor in surfaces){
                    if(!neighbor.enabled||neighbor.transform.IsChildOf(part))continue;
                    var q=neighbor.bounds;
                    if(q.size.sqrMagnitude>5.8f)continue; // whole-cabin AABB masks gaps
                    float d=q.SqrDistance(outer.ClosestPoint(q.center));
                    if(d<gap){gap=d;other=neighbor.name;}
                }
                gap=Mathf.Sqrt(gap);
                Note("cabin",part.name,outer.center,gap<.048f,"nearest small support box "+other+" (m)",gap);
            }
        }
        internal void Vehicles()
        {
            foreach(var car in Object.FindObjectsByType<ValleyHouseArmor>())
                car.InspectContacts(this);
            foreach(var p in Object.FindObjectsByType<ValleyFixture>()){
                if(p.kind=="carTire")Contact("van",p.transform,p.transform);
                if(p.kind is "carStorage" or "carTrim" && p.vehicleInterior.Length>0){
                    // An independent inspection for the integrated civilian van.
                    float min=float.PositiveInfinity;
                    foreach(var a in p.GetComponentsInChildren<MeshRenderer>())
                    foreach(var f in p.vehicleInterior){
                        if(!f||f==p)continue;
                        foreach(var b in f.GetComponentsInChildren<MeshRenderer>()){
                            if(b==a||b.transform.IsChildOf(p.transform))continue;
                            var bb=b.bounds;
                            min=Mathf.Min(min,bb.SqrDistance(a.bounds.ClosestPoint(bb.center)));
                        }
                    }
                    if(min<float.PositiveInfinity)
                        Note("van-trim",p.name,p.transform.position,min<.0025f,"other cabin fixture bounds gap (m)",Mathf.Sqrt(min));
                }
            }
            foreach(var b in Object.FindObjectsByType<ValleyBicycle>()){
                if(!b.Body||b.wheels==null||b.wheels.Length<2)continue;
                for(int i=0;i<2;i++){
                    var f=b.Part(i==0?"front_tire":"rear_tire");
                    if(!f||f.Detached)continue;
                    Contact("bike",f.transform,b.transform);
                }
            }
        }

        readonly List<Vector3> verts=new(),norms=new();
        readonly List<Vector2> uv=new();
        readonly List<int> tris=new();
        readonly HashSet<(int,int,int)> faces=new();
        readonly HashSet<Mesh> inspected=new();
        readonly HashSet<Material> paints=new();
        readonly Dictionary<(Mesh,Matrix4x4),Transform> drawn=new();
        void Inspect(Mesh mesh,Transform t)
        {
            string id=t.name+" "+mesh.name;
            if(!inspected.Add(mesh))return;
            if(!mesh.isReadable){unknown++;return;}
            mesh.GetVertices(verts);mesh.GetNormals(norms);mesh.GetUVs(0,uv);
            int badPoints=0,badUV=0,flipped=0,coincident=0,count=0,invalid=0;
            for(int k=0;k<verts.Count;k++){
                if(!Finite(verts[k]))badPoints++;
                if(k<uv.Count&&(!Finite(uv[k])||uv[k].sqrMagnitude>1e12f))badUV++;
            }
            for(int s=0;s<mesh.subMeshCount;s++){
                if(mesh.GetTopology(s)!=MeshTopology.Triangles)continue;
                mesh.GetTriangles(tris,s);
                faces.Clear();
                for(int k=0;k+2<tris.Count;k+=3){
                    int a=tris[k],b=tris[k+1],c=tris[k+2];
                    if((uint)a>=verts.Count||(uint)b>=verts.Count||(uint)c>=verts.Count){invalid++;continue;}
                    var cross=Vector3.Cross(verts[b]-verts[a],verts[c]-verts[a]);
                    if(cross.sqrMagnitude<1e-18f)continue;
                    // Retain reversed twins (intentional two-sided leaf meshes).
                    var key=a<=b&&a<=c?(a,b,c):b<c?(b,c,a):(c,a,b);
                    if(!faces.Add(key))coincident++;
                    if(norms.Count==verts.Count){
                        if(Vector3.Dot(cross,norms[a]+norms[b]+norms[c])< -cross.magnitude*1.8f)flipped++;
                    }
                    count++;
                }
            }
            Note("mesh",id,t.position,invalid+badPoints==0,"bad positions or triangle index",invalid+badPoints,true);
            Note("uv",id,t.position,badUV==0,"nonfinite or invalid UV0",badUV,true);
            if(count>0){
                if(norms.Count==verts.Count)Note("normals",id,t.position,flipped<Mathf.Max(1,count*.02f),"opposed faces / total",flipped/(float)count);
                Note("duplicate-face",id,t.position,coincident==0,"same-winding duplicate indexed triangle",coincident);
            }
        }
        internal void Surfaces()
        {
            foreach(var c in Object.FindObjectsByType<Collider>()){
                if(!c.enabled||c.isTrigger)continue;
                var b=c.bounds;
                bool valid=Finite(b.size)&&b.size.sqrMagnitude>1e-10f;
                if(c is MeshCollider mc)valid&=mc.sharedMesh&&mc.sharedMesh.vertexCount>=3;
                if(c is BoxCollider bc)valid&=bc.size.x>0&&bc.size.y>0&&bc.size.z>0;
                Note("collider",c.name,b.center,valid,c.GetType().Name,b.size.sqrMagnitude);
            }
            foreach(var r in Object.FindObjectsByType<Renderer>()){
                if(!r.enabled||r.forceRenderingOff||!(r is MeshRenderer||r is SkinnedMeshRenderer))continue;
                var t=r.transform;
                var mesh=r is SkinnedMeshRenderer skin?skin.sharedMesh:r.TryGetComponent<MeshFilter>(out var filter)?filter.sharedMesh:null;
                if(!mesh){Note("missing-mesh",r.name,t.position,false,"renderer has no geometry",0);continue;}
                if(!r.sharedMaterial){Note("material",r.name,t.position,false,"renderer without material",0);continue;}
                if(t.IsChildOf(player.transform)&&r.isVisible&&Vector3.Distance(player.view.transform.position,r.bounds.center)<1.1f)
                    Debug.Log($"SURVEY VIEW {r.name} {mesh.name} {r.sharedMaterial.name} {r.sharedMaterial.shader.name}");
                foreach(var paint in r.sharedMaterials){
                    if(!paint||!paints.Add(paint))continue;
                    bool ok=paint.shader&&paint.shader.isSupported&&paint.shader.name!="Hidden/InternalErrorShader";
                    Note("shader",paint.name,t.position,ok,paint.shader?paint.shader.name:"missing",0,true);
                    if(!ok)continue;
                    if(paint.HasProperty("_BaseMap")&&!paint.GetTexture("_BaseMap")&&paint.IsKeywordEnabled("_NORMALMAP"))
                        Note("map",paint.name,t.position,false,"normal map with blank base texture, check tint-only intent",0);
                    if(paint.HasProperty("_BumpMap")&&!paint.GetTexture("_BumpMap")&&paint.IsKeywordEnabled("_NORMALMAP"))
                        Note("map",paint.name,t.position,false,"normal map enabled without texture",0);
                }
                var stamp=(mesh,t.localToWorldMatrix);
                if(r is MeshRenderer){
                    if(drawn.TryGetValue(stamp,out var prev))
                        Note("coplanar",r.name+" + "+prev.name,r.bounds.center,false,"coincident instance of "+mesh.name,0);
                    else drawn.Add(stamp,t);
                }
                Inspect(mesh,t);
            }
        }
    }
}
