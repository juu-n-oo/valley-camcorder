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
            // Only these parts are deformed. Other fragments read their source on break.
            if(!key.EndsWith("_rim")&&!key.EndsWith("_tire"))return;
            foreach(var filter in GetComponentsInChildren<MeshFilter>())original[filter]=filter.sharedMesh.vertices;
        }
        public void Hit(float damage,Vector3 at,Vector3 impulse)=>Bicycle.PartHit(this,damage,at,impulse);
        internal void Receive(float damage,Vector3 at,Vector3 impulse)
        {
            if(Detached||damage<=0)return;
            bool deform=Health>0;
            Health=Mathf.Max(0,Health-damage);
            if(deform&&(key.EndsWith("_rim")||key.EndsWith("_tire")))Deform();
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
            if(Detached)return;Detached=true;transform.SetParent(null,true);
            foreach(var query in GetComponentsInChildren<Rigidbody>())Destroy(query);
            foreach(var surface in GetComponentsInChildren<MeshCollider>()) {surface.sharedMesh=WheelHull();surface.convex=true;}
            var body=gameObject.AddComponent<Rigidbody>();body.mass=key.EndsWith("_rim")?1.7f:.7f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity=Bicycle.Body.linearVelocity+impulse*.24f;body.angularVelocity=Random.insideUnitSphere*8;
            foreach(var c in GetComponentsInChildren<Collider>()){c.gameObject.layer=0;c.enabled=true;}
            Destroy(gameObject,45);
        }
        static Mesh WheelHull()
        {
            const int count=24;
            var vertices=new Vector3[count*2];var triangles=new List<int>();
            for(var side=0;side<2;side++)for(var i=0;i<count;i++)
            {var a=i*Mathf.PI*2/count;vertices[side*count+i]=new Vector3((side-.5f)*.055f,.246f*Mathf.Cos(a),.246f*Mathf.Sin(a));}
            for(var i=0;i<count;i++)
            {var j=(i+1)%count;triangles.AddRange(new[]{i,j,count+j,i,count+j,count+i});}
            for(var i=1;i<count-1;i++){triangles.AddRange(new[]{0,i+1,i,count,count+i,count+i+1});}
            var mesh=new Mesh{name="Detached wheel physical hull"};mesh.vertices=vertices;mesh.triangles=triangles.ToArray();mesh.RecalculateBounds();return mesh;
        }
        void Fracture(Vector3 impulse)
        {
            if(Detached)return;Detached=true;
            // Offscreen scraps expire before they can be inspected. Keep part health,
            // detachment and wheel physics, but skip transient rigidbodies at distance.
            var observer=Camera.main;
            if(observer&&(observer.transform.position-transform.position).sqrMagnitude>105*105){
                foreach(var surface in GetComponentsInChildren<Renderer>())surface.enabled=false;
                foreach(var shape in GetComponentsInChildren<Collider>())shape.enabled=false;
                return;
            }
            var ownColliders=Bicycle.GetComponentsInChildren<Collider>();
            // Split the original triangles into spatial fragments; no substitute cubes.
            foreach(var filter in GetComponentsInChildren<MeshFilter>())
            {
                var src=filter.sharedMesh;var verts=src.vertices;var tri=src.triangles;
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
                foreach(var bin in bins)
                {
                    if(bin.Count==0)continue;
                    var fragment=new GameObject(key+" broken shard");fragment.transform.SetPositionAndRotation(filter.transform.position,filter.transform.rotation);
                    fragment.transform.localScale=filter.transform.lossyScale;
                    var mesh=new Mesh {name=key+" fractured triangles"};
                    var v=new Vector3[bin.Count];var n=new Vector3[bin.Count];var c=new Color[bin.Count];var u=new Vector2[bin.Count];var t=new int[bin.Count];
                    for(var i=0;i<bin.Count;i++){var id=bin[i];v[i]=verts[id];n[i]=normals.Length>id?normals[id]:Vector3.up;c[i]=colors.Length>id?colors[id]:Color.white;u[i]=uv.Length>id?uv[id]:Vector2.zero;t[i]=i;}
                    mesh.vertices=v;mesh.normals=n;mesh.colors=c;mesh.uv=u;mesh.triangles=t;mesh.RecalculateBounds();
                    fragment.AddComponent<MeshFilter>().sharedMesh=mesh;fragment.AddComponent<MeshRenderer>().sharedMaterial=filter.GetComponent<Renderer>().sharedMaterial;
                    var box=fragment.AddComponent<BoxCollider>();box.center=mesh.bounds.center;box.size=Vector3.Max(mesh.bounds.size,Vector3.one*.009f);
                    var body=fragment.AddComponent<Rigidbody>();body.mass=.07f;body.linearVelocity=Bicycle.Body.linearVelocity+impulse*.35f+Random.insideUnitSphere*.8f;
                    body.angularVelocity=Random.insideUnitSphere*12;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                    foreach(var own in ownColliders)Physics.IgnoreCollision(box,own);
                    Destroy(fragment,24);Destroy(mesh,25);
                }
                filter.GetComponent<Renderer>().enabled=false;
            }
            foreach(var collider in GetComponentsInChildren<Collider>())collider.enabled=false;
        }
    }
}
