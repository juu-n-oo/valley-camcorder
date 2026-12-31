using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleyBicyclePart : MonoBehaviour
    {
        public string key,kind;
        public float maximum=70;
        public float Health {get;private set;}
        public bool Broken=>Health<=0;
        public bool Detached {get;private set;}
        public Vector3 RestPosition {get;private set;}
        public ValleyBicycle Bicycle {get;private set;}
        readonly Dictionary<MeshFilter,Vector3[]> original=new();
        public void Bind(ValleyBicycle owner)
        {
            Bicycle=owner;Health=maximum;RestPosition=transform.localPosition;
            // Only these parts are deformed. Their mutable meshes never enter the chip cache.
            if(!key.EndsWith("_rim")&&!key.EndsWith("_tire"))return;
            foreach(var filter in GetComponentsInChildren<MeshFilter>())original[filter]=filter.sharedMesh.vertices;
        }
        public void Hit(float damage,Vector3 at,Vector3 impulse)=>Bicycle.PartHit(this,damage,at,impulse);
        internal void Receive(float damage,Vector3 at,Vector3 impulse)
        {
            if(Detached||damage<=0)return;
            var report=BlastProfile.Active;
            if(report!=null)report.received++;
            bool deform=Health>0;
            Health=Mathf.Max(0,Health-damage);
            if(deform&&(key.EndsWith("_rim")||key.EndsWith("_tire"))){
                double start=report!=null?Time.realtimeSinceStartupAsDouble:0;
                Deform();
                if(report!=null){report.bends++;report.deform+=Time.realtimeSinceStartupAsDouble-start;}
            }
            if(!Broken)return;
            if(kind=="plastic"||kind=="siren"){Fracture(impulse);return;}
            if(key.EndsWith("_rim")&&impulse.magnitude>3.8f)Detach(impulse);
        }
        void Deform()
        {
            var amount=1-Health/maximum;
            bool rim=key.EndsWith("_rim");
            foreach(var entry in original)
            {
                var filter=entry.Key;var mesh=filter.mesh;var verts=(Vector3[])entry.Value.Clone();
                for(var i=0;i<verts.Length;i++)
                {
                    var p=verts[i];
                    if(rim)
                    {
                        var a=Mathf.Atan2(p.z,p.y);
                        var radius=new Vector2(p.y,p.z).magnitude;
                        var shift=Mathf.Sin(a*2+.4f)*amount*.026f*Mathf.Clamp01(radius/.12f);
                        p.x+=shift;p.y*=1+Mathf.Sin(a*3)*amount*.045f;
                    }
                    else
                    {
                        p.y=Mathf.Max(p.y,-.249f+amount*.065f);
                        p.x*=1+amount*.22f;
                    }
                    verts[i]=p;
                }
                mesh.vertices=verts;mesh.RecalculateBounds();mesh.RecalculateNormals();
                // Suspension and the rigid hub retain their original physics shape.
                // Recooking the detailed visual mesh during a collision blocks simulation.
            }
        }
        public void Detach(Vector3 impulse)
        {
            if(Detached)return;
            var report=BlastProfile.Active;
            double start=report!=null?Time.realtimeSinceStartupAsDouble:0;
            Detached=true;transform.SetParent(null,true);
            foreach(var query in GetComponentsInChildren<Rigidbody>())Destroy(query);
            foreach(var surface in GetComponentsInChildren<MeshCollider>()){
                surface.sharedMesh=WheelHull();surface.convex=true;
                if(report!=null)report.surfaces++;
            }
            var body=gameObject.AddComponent<Rigidbody>();body.mass=key.EndsWith("_rim")?1.7f:.7f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity=Bicycle.Body.linearVelocity+impulse*.24f;body.angularVelocity=Random.insideUnitSphere*8;
            foreach(var c in GetComponentsInChildren<Collider>()){c.gameObject.layer=0;c.enabled=true;}
            Destroy(gameObject,45);
            if(report!=null){report.wheels++;report.detach+=Time.realtimeSinceStartupAsDouble-start;}
        }
        // One immutable hull for all wheel surfaces. Their bodies, suspension,
        // convex flags, velocities and lifetimes remain independent.
        static Mesh physicalHull;
        static Mesh WheelHull()
        {
            if(physicalHull)return physicalHull;
            const int count=24;
            var vertices=new Vector3[count*2];var triangles=new List<int>();
            for(var side=0;side<2;side++)for(var i=0;i<count;i++)
            {var a=i*Mathf.PI*2/count;vertices[side*count+i]=new Vector3((side-.5f)*.055f,.246f*Mathf.Cos(a),.246f*Mathf.Sin(a));}
            for(var i=0;i<count;i++)
            {var j=(i+1)%count;triangles.AddRange(new[]{i,j,count+j,i,count+j,count+i});}
            for(var i=1;i<count-1;i++){triangles.AddRange(new[]{0,i+1,i,count,count+i,count+i+1});}
            var mesh=new Mesh{name="Detached wheel physical hull"};mesh.vertices=vertices;mesh.triangles=triangles.ToArray();mesh.RecalculateBounds();return physicalHull=mesh;
        }
        static void Sample(ref double start,ref double bucket)
        {
            double now=Time.realtimeSinceStartupAsDouble;
            bucket+=now-start;start=now;
        }

        // Optional drill-down for a single overlap query. A nested detonation
        // owns a separate record and restores its caller even on early exit.
        internal sealed class BlastProfile : System.IDisposable
        {
            internal static BlastProfile Active;
            readonly BlastProfile parent;
            internal int received,bends,wheels,surfaces,breaks,distant,sources,reused,shards,pairs;
            internal double deform,detach,read,objects,physics,ignore;
            double credit,peak;
            string slow;
            BlastProfile(){parent=Active;Active=this;}
            internal static BlastProfile Open()=>traceChips?new BlastProfile():null;
            public void Dispose(){Active=parent;}
            internal void Contact(string key,double start,double hit,double end)
            {
                credit+=hit-start;
                if(end-start>peak){peak=end-start;slow=key;}
            }
            internal void Report(int contacts,int parts,double cost)
            {
                if(parts==0)return;
                FieldFrameReport.Trace($"BLAST CYCLE frame={Time.frameCount} fresh={FreshChips} contacts={contacts} parts={parts} received={received} totalMs={cost*1000:F2} creditMs={credit*1000:F2} peak={slow} peakMs={peak*1000:F2} "+
                    $"bends={bends} deformMs={deform*1000:F2} wheels={wheels} hulls={surfaces} detachMs={detach*1000:F2} breaks={breaks} distant={distant} "+
                    $"sources={sources} cached={reused} meshMs={read*1000:F2} shards={shards} visualMs={objects*1000:F2} bodyMs={physics*1000:F2} pairs={pairs} ignoreMs={ignore*1000:F2}");
            }
        }
        static bool Option(string flag)=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),flag)>=0;
        internal static readonly bool FreshChips=Option("--blast-cycle-fresh");
        static readonly bool traceChips=Option("--blast-cycle-trace");
        static readonly Dictionary<Mesh,Mesh[]> catalogueChips=new();
        static int primedCount;
        static double primeTotal,primeMax;
        internal static bool PrimeChips(Mesh source,string name)
        {
            if(!source||!source.isReadable||catalogueChips.ContainsKey(source))return false;
            double start=traceChips?Time.realtimeSinceStartupAsDouble:0;
            var chips=SplitChips(source,name);
            catalogueChips.Add(source,chips);
            if(traceChips){
                foreach(var chip in chips)if(chip)primedCount++;
                double elapsed=Time.realtimeSinceStartupAsDouble-start;
                primeTotal+=elapsed;primeMax=System.Math.Max(primeMax,elapsed);
            }
            return true;
        }
        internal static void ReportChips(){
            if(traceChips)FieldFrameReport.Trace($"BLAST CHIP PREP sources={catalogueChips.Count} shards={primedCount} totalMs={primeTotal*1000:F2} peakMs={primeMax*1000:F2}");
        }
        // Only the source triangles are shared. Keep their original order, six
        // centroid bins and material channels. The fallback never retains a
        // dynamically supplied mesh, or a mesh hit before preparation finished.
        static Mesh[] SplitChips(Mesh src,string key)
        {
            var verts=src.vertices;var tri=src.triangles;
            var colors=src.colors;var normals=src.normals;var uv=src.uv;
            var bins=new List<int>[6];for(var i=0;i<6;i++)bins[i]=new();
            var bounds=src.bounds;
            for(var i=0;i<tri.Length;i+=3)
            {
                var p=(verts[tri[i]]+verts[tri[i+1]]+verts[tri[i+2]])/3;
                var b=(p.x>bounds.center.x?1:0)+(p.z>bounds.center.z?2:0)+(p.y>bounds.center.y?2:0);
                var target=bins[Mathf.Min(5,b)];
                target.Add(tri[i]);target.Add(tri[i+1]);target.Add(tri[i+2]);
            }
            var chips=new Mesh[6];
            for(int bucket=0;bucket<bins.Length;bucket++)
            {
                var bin=bins[bucket];
                if(bin.Count==0)continue;
                var mesh=new Mesh {name=key+" fractured triangles"};
                var v=new Vector3[bin.Count];var n=new Vector3[bin.Count];var c=new Color[bin.Count];var u=new Vector2[bin.Count];var t=new int[bin.Count];
                for(var i=0;i<bin.Count;i++){var id=bin[i];v[i]=verts[id];n[i]=normals.Length>id?normals[id]:Vector3.up;c[i]=colors.Length>id?colors[id]:Color.white;u[i]=uv.Length>id?uv[id]:Vector2.zero;t[i]=i;}
                mesh.vertices=v;mesh.normals=n;mesh.colors=c;mesh.uv=u;mesh.triangles=t;mesh.RecalculateBounds();
                chips[bucket]=mesh;
            }
            return chips;
        }
        void Fracture(Vector3 impulse)
        {
            if(Detached)return;Detached=true;
            var report=BlastProfile.Active;
            if(report!=null)report.breaks++;
            // Offscreen scraps expire before they can be inspected. Keep part health,
            // detachment and wheel physics, but skip transient rigidbodies at distance.
            var observer=Camera.main;
            if(observer&&(observer.transform.position-transform.position).sqrMagnitude>105*105){
                if(report!=null)report.distant++;
                foreach(var surface in GetComponentsInChildren<Renderer>())surface.enabled=false;
                foreach(var shape in GetComponentsInChildren<Collider>())shape.enabled=false;
                return;
            }
            var ownColliders=Bicycle.GetComponentsInChildren<Collider>();
            // Split the original triangles into spatial fragments; no substitute cubes.
            foreach(var filter in GetComponentsInChildren<MeshFilter>())
            {
                double start=report!=null?Time.realtimeSinceStartupAsDouble:0;
                var src=filter.sharedMesh;
                bool retained=catalogueChips.TryGetValue(src,out var chips);
                if(!retained)chips=SplitChips(src,key);
                var render=filter.GetComponent<Renderer>();
                var material=render.sharedMaterial;
                var node=filter.transform;
                var position=node.position;var rotation=node.rotation;var scale=node.lossyScale;
                if(report!=null){
                    report.sources++;if(retained)report.reused++;
                    report.read+=Time.realtimeSinceStartupAsDouble-start;
                }
                foreach(var mesh in chips)
                {
                    if(!mesh)continue;
                    if(report!=null)start=Time.realtimeSinceStartupAsDouble;
                    var fragment=new GameObject(key+" broken shard");fragment.transform.SetPositionAndRotation(position,rotation);
                    fragment.transform.localScale=scale;
                    fragment.AddComponent<MeshFilter>().sharedMesh=mesh;fragment.AddComponent<MeshRenderer>().sharedMaterial=material;
                    if(report!=null)Sample(ref start,ref report.objects);
                    var box=fragment.AddComponent<BoxCollider>();box.center=mesh.bounds.center;box.size=Vector3.Max(mesh.bounds.size,Vector3.one*.009f);
                    var body=fragment.AddComponent<Rigidbody>();body.mass=.07f;body.linearVelocity=Bicycle.Body.linearVelocity+impulse*.35f+Random.insideUnitSphere*.8f;
                    body.angularVelocity=Random.insideUnitSphere*12;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                    if(report!=null)Sample(ref start,ref report.physics);
                    foreach(var own in ownColliders)Physics.IgnoreCollision(box,own);
                    if(report!=null){
                        Sample(ref start,ref report.ignore);
                        report.shards++;report.pairs+=ownColliders.Length;
                    }
                    Destroy(fragment,24);if(!retained)Destroy(mesh,25);
                }
                render.enabled=false;
            }
            foreach(var collider in GetComponentsInChildren<Collider>())collider.enabled=false;
        }
    }
}
