using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // The physical ground, its survey grid and the far ridges are exported
    // together. Every visible part, including the thin timber rails, comes
    // from the Blender assemblies. Only the inner landscape has collision.
    internal sealed class ValleyCitadel : MonoBehaviour
    {
#pragma warning disable CS0649
        [Serializable] internal sealed class Part
        {
            public int id;
            public string kind,bank,tag;
            public float limit;
        }
        [Serializable] internal sealed class Place
        {
            public string key,title;
            public float[] at;
        }
        [Serializable] internal sealed class Plan
        {
            public float[] offset,bounds;
            public Part[] chunks;
            public Place[] labels;
            public Vector2[] wall;
        }
#pragma warning restore CS0649
        internal static ValleyCitadel Site {get;private set;}
        internal static bool Live=>Site&&Site.isActiveAndEnabled;
        internal Plan Sheet {get;private set;}
        internal ValleyPlanting Grove {get;private set;}
        internal ValleyFarFront Horizon {get;private set;}
        readonly List<ValleyCitadelWood> props=new();
        readonly Dictionary<string,Material> materials=new();
        byte[] levels;
        byte[] paths;
        int width,depth;
        Vector3 origin;
        const int Rows=517,Columns=289;

        void OnEnable()=>Site=this;
        void OnDisable(){if(Site==this)Site=null;}
        void OnDestroy(){
            foreach(var material in materials.Values)if(material)Destroy(material);
        }
        float Sample(int index)=>.01f*BitConverter.ToInt16(levels,index*2);
        // Match the SW-NE diagonal of the actual triangles. This matters at
        // the gate lips and at the two elevations along the east wall.
        internal static float HeightAt(float x,float z)
        {
            var site=Site;
            if(!site)return 0;
            float u=Mathf.Clamp(x-site.origin.x+136,0,Columns-1);
            float v=Mathf.Clamp(z-site.origin.z+212,0,Rows-1);
            int i=Mathf.Min((int)u,Columns-2),j=Mathf.Min((int)v,Rows-2);
            int a=i*Rows+j;
            u-=i;v-=j;
            return site.origin.y+site.Sample(a)*(1-Mathf.Max(u,v))+
                site.Sample(a+Rows)*Mathf.Max(0,u-v)+site.Sample(a+1)*Mathf.Max(0,v-u)+
                site.Sample(a+Rows+1)*Mathf.Min(u,v);
        }
        // A sliding parcel can begin the next sweep inside the next patch.
        // SphereCast does not reliably report initial overlaps. After the
        // solid-object sweep, intersect only the authored triangle grid.
        internal static bool GroundCrossing(Vector3 before,Vector3 after,out Vector3 at)
        {
            at=after;
            if(!Live)return false;
            var o=Site.origin;
            bool InGrid(Vector3 p)=>p.x>=o.x-136&&p.x<=o.x-136+Columns-1&&
                p.z>=o.z-212&&p.z<=o.z-212+Rows-1;
            if(!InGrid(after)||after.y>HeightAt(after.x,after.z)||!InGrid(before))return false;
            // An aircraft beyond the flight apron must never acquire a
            // phantom landing on the clamped edge of the height field.
            if(before.y<HeightAt(before.x,before.z)-.05f)return false;
            for(int i=0;i<7;i++){
                var mid=(before+after)*.5f;
                if(mid.y>HeightAt(mid.x,mid.z))before=mid;
                else after=mid;
            }
            at=after;
            at.y=HeightAt(at.x,at.z);
            return true;
        }
        bool CacheRoutes(byte[] data)
        {
            // First destination of each UL01 layer covers the connected
            // component containing both headquarters and every flag.
            if(data.Length<20||BitConverter.ToUInt32(data,0)!=0x31304c55)return false;
            width=BitConverter.ToInt32(data,4);
            depth=BitConverter.ToInt32(data,8);
            int count=BitConverter.ToInt32(data,16);
            int size=width*depth;
            int start=20+count*8;
            if(width!=1+Sheet.bounds[1]-Sheet.bounds[0]||depth!=1+Sheet.bounds[3]-Sheet.bounds[2]||
                BitConverter.ToInt32(data,12)!=1||count!=Sheet.labels.Length||
                data.Length!=start+4*size*count)return false;
            paths=new byte[size];
            for(int i=0;i<size;i++){
                if(data[start+i]!=255)paths[i]=1;
                if(data[start+2*size*count+i]!=255)paths[i]|=2;
            }
            return true;
        }
        internal static bool Spawnable(Vector3 at,bool wide=false)
        {
            var site=Site;
            if(!site)return !ValleyBlock.Citadel;
            int x=Mathf.RoundToInt(at.x-site.origin.x-site.Sheet.bounds[0]);
            int y=Mathf.RoundToInt(site.Sheet.bounds[3]-(at.z-site.origin.z));
            return (uint)x<(uint)site.width&&(uint)y<(uint)site.depth&&
                (site.paths[x+site.width*y]&(wide?2:1))!=0;
        }
        Material Finish(string kind,ValleyCitadelLibrary art)
        {
            string family=kind switch{
                "soil" or "mirror"=>kind,
                "relief" or "town" or "woods"=>"range",
                "timber" or "bench"=>"timber",
                _=>"stone"
            };
            if(materials.TryGetValue(family,out var old))return old;
            Shader shader=family switch{
                "range"=>Resources.Load<Shader>("Block/District"),
                "timber"=>Shader.Find("Valley/Weathered Surface"),
                _=>Resources.Load<Shader>("Citadel/Land")
            };
            if(!shader||!shader.isSupported)throw new InvalidOperationException("Missing summit surface "+family);
            var finish=new Material(shader){name="Summit "+family};
            materials.Add(family,finish);
            if(family=="range"){
                finish.SetTexture("_Hinterland",art.range);
                finish.SetVector("_Summit",new Vector4(origin.x,origin.z,1,0));
            }else if(family=="timber"){
                finish.SetFloat("_Kind",43);
                finish.SetFloat("_Smoothness",.17f);
            }else{
                var scans=art.scans;
                if(scans==null||scans.Length!=8)throw new InvalidOperationException("Missing summit surfaces");
                int baseIndex=family=="soil"?0:6;
                finish.SetTexture("_BaseMap",scans[baseIndex]);
                finish.SetTexture("_Micro",scans[baseIndex+1]);
                if(family=="soil"){
                    finish.SetTexture("_Path",scans[2]);
                    finish.SetTexture("_TrailGrain",scans[3]);
                    finish.SetTexture("_Litter",scans[4]);
                    finish.SetTexture("_LitterGrain",scans[5]);
                }
                finish.SetFloat("_Bed",family=="soil"?0:family=="stone"?1:2);
            }
            return finish;
        }
        internal void RestoreCourt()
        {
            Grove.ResetCourt();
            foreach(var prop in props)prop.Restore();
        }
        internal bool Assemble()
        {
            var plan=Resources.Load<TextAsset>("Citadel/Layout");
            var grade=Resources.Load<TextAsset>("Citadel/Grade");
            var routes=Resources.Load<TextAsset>(ValleyBlock.RouteAsset);
            var art=ValleyCitadelLibrary.Acquire();
            if(!plan||!grade||!routes||!art||!art.range||art.geometry==null)return false;
            Sheet=JsonUtility.FromJson<Plan>(plan.text);
            if(Sheet?.offset?.Length!=3||Sheet.bounds?.Length!=4||Sheet.chunks?.Length!=art.geometry.Length||
                Sheet.labels==null||Sheet.wall?.Length<4||!CacheRoutes(routes.bytes))return false;
            levels=grade.bytes;
            if(levels.Length!=Rows*Columns*2)return false;
            transform.position=origin=ValleyQuarter.Point(Sheet.offset);
            var library=new Dictionary<string,Mesh>(StringComparer.Ordinal);
            foreach(var item in art.geometry)library.Add(item.name,item);
            var keep=new HashSet<Mesh>();
            foreach(var chunk in Sheet.chunks){
                if(!library.TryGetValue("ValleyMesh-"+chunk.id+"-0",out var mesh)){
                    Debug.LogError("Unregistered summit section "+chunk.id);return false;
                }
                var obj=new GameObject(string.IsNullOrEmpty(chunk.tag)?chunk.kind+" "+chunk.id:chunk.tag);
                obj.transform.SetParent(transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var render=obj.AddComponent<MeshRenderer>();
                render.sharedMaterial=Finish(chunk.kind,art);
                if(chunk.kind is "relief" or "woods" or "town" or "mirror" or "talus")
                    render.shadowCastingMode=ShadowCastingMode.Off;
                if(!string.IsNullOrEmpty(chunk.bank)){
                    var surface=obj.AddComponent<ValleySurface>();
                    surface.architecture=true;surface.bank=chunk.bank;
                    keep.Add(mesh);
                    var body=obj.AddComponent<MeshCollider>();
                    body.sharedMesh=mesh;
                    if(chunk.kind is "timber" or "bench"){
                        var prop=obj.AddComponent<ValleyCitadelWood>();
                        prop.Bind(body,render,mesh.bounds);
                        props.Add(prop);
                    }
                }
                if(chunk.limit>0){
                    var group=obj.AddComponent<LODGroup>();
                    float size=Mathf.Max(1,mesh.bounds.size.magnitude);
                    group.SetLODs(new[]{new LOD(Mathf.Clamp(.866f*size/chunk.limit,.015f,.8f),new Renderer[]{render})});
                    group.localReferencePoint=mesh.bounds.center;group.size=size;
                }
            }
            FieldStartup.FinishScenery("citadel",art.geometry,keep);
            Grove=gameObject.AddComponent<ValleyPlanting>();
            if(!Grove.Install("Citadel/Grove",art.canopy))return false;
            Horizon=gameObject.AddComponent<ValleyFarFront>();
            if(!Horizon.Install())Debug.LogWarning("Summit panorama weather only. Distant combat resources unavailable.");
            FieldStartup.Stamp("summitReady");
            Debug.Log($"SUMMIT meshes={library.Count} solids={keep.Count} breakable={props.Count} sites={Sheet.labels.Length} grid={width}x{depth}");
            return true;
        }
    }
}
