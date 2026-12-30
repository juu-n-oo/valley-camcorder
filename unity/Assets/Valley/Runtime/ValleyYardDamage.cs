using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Part ownership is per placed model, including racks that have several
    // separate posts. Surface geometry remains instanced until it is struck.
    internal sealed class ValleyYardContact : MonoBehaviour
    {
        internal ValleyYardItem item;
    }

    internal sealed partial class ValleyQuarter
    {
        internal readonly List<ValleyYardItem> fittings=new();
        readonly Dictionary<string,ValleyYardItem> byGroup=new();
        internal int movingPieces;
        readonly List<ValleyYardShard> looseFittings=new();
        internal void RegisterFitting(Entry e,Transform tr,MeshRenderer material,Dictionary<string,Mesh> library)
        {
            // The Blender exporter lists the two supporting poles before each
            // suspended span. An unsupported span has no independent collider.
            if(e.kind=="CableRun"){
                string[] ends=e.group.Split('|');
                if(ends.Length!=2||ends[0]==ends[1]||
                   !byGroup.TryGetValue(ends[0],out var a)||a.kind!="Utility"||
                   !byGroup.TryGetValue(ends[1],out var b)||b.kind!="Utility"){
                    Debug.LogError($"Unanchored feed {e.group}");
                    material.enabled=false;
                    return;
                }
                a.Suspend(material);b.Suspend(material);return;
            }
            bool glass=e.kind=="Pane";
            if(!glass&&(e.parts==null||e.parts.Length<2))return;
            var item=tr.gameObject.AddComponent<ValleyYardItem>();
            item.Prepare(this,e,material,library);
            fittings.Add(item);
            if(e.kind=="Mirror")roadSigns.Add(item);
            if(glass){
                var solid=tr.gameObject.AddComponent<BoxCollider>();
                solid.size=new Vector3(1,1,.024f);
                var bank=tr.gameObject.AddComponent<ValleySurface>();
                bank.architecture=true;bank.bank="glass";
                item.Link(solid);
            }
            else byGroup.Add(e.group,item);
        }
        void FittingLimit(Entry e,BoxCollider solid)
        {
            if(!string.IsNullOrEmpty(e.group)&&byGroup.TryGetValue(e.group,out var item))
                item.Link(solid);
        }
        internal void Keep(ValleyYardShard part){
            looseFittings.Add(part);movingPieces++;
        }
        internal void Drop(ValleyYardShard part){
            if(looseFittings.Remove(part))movingPieces--;
        }
        internal void RestoreCourt()
        {
            ValleyLift.ResetAll();
            for(int k=looseFittings.Count-1;k>=0;k--){
                var item=looseFittings[k];
                if(!item)continue;
                item.lot=null;
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
            looseFittings.Clear();movingPieces=0;
            foreach(var item in fittings)if(item.Load>0)item.Restore();
            if(parking&&parking.items!=null)
                foreach(var car in parking.items)if(car&&car.damage>0)car.RestoreBody();
            ClearPassages();
            if(garden)garden.ResetCourt();
        }
    }

    internal sealed class ValleyYardItem : MonoBehaviour
    {
        internal enum Condition { Intact, Scratched, Damaged, Heavy, Broken, Debris, Removed }
        static readonly int pointId=Shader.PropertyToID("_YardCut");
        static readonly int forceId=Shader.PropertyToID("_YardImpulse");
        internal readonly List<BoxCollider> solids=new(2);
        internal string kind,key,bank;
        internal Condition state;
        internal float Load {get;private set;}
        internal float toughness;
        List<Renderer> suspended;
        internal void Suspend(Renderer span)=>(suspended??=new List<Renderer>(2)).Add(span);
        internal int CableCount=>suspended?.Count??0;
        internal bool CableState(bool visible)
        {
            if(suspended==null)return kind!="Utility";
            foreach(var span in suspended)if(!span||span.enabled!=visible)return false;
            return true;
        }
        internal Mesh[] parts;
        ValleyQuarter lot;
        MeshRenderer skin;
        internal MeshRenderer Shell=>skin;
        internal bool DamageReset(){
            if(!skin.HasPropertyBlock())return true;
            if(kind!="Mirror")return false;
            var current=new MaterialPropertyBlock();
            skin.GetPropertyBlock(current);
            return current.GetVector(pointId)==Vector4.zero&&current.GetVector(forceId)==Vector4.zero;
        }
        MaterialPropertyBlock mark;
        int explosion=-1;
        int knock=-1;
        float age;
        Vector3 localHit;
        internal void Prepare(ValleyQuarter quarter,ValleyQuarter.Entry e,MeshRenderer view,Dictionary<string,Mesh> library)
        {
            lot=quarter;skin=view;kind=e.kind;key=kind=="Pane"?name:e.group;
            (bank,toughness)=kind switch {
                "Pane"=>("glass",.51f),"Toy"=>("plastic",.44f),"Bin"=>("plastic",.68f),
                "Planter"=>("rock",.94f),"Stored"=>("metal",1.07f),"Bollard"=>("metal",1.42f),
                "Display"=>("wood",1.28f),
                "Board"=>("metal",1.2f),"Banner"=>("cloth",.93f),"Fence"=>("metal",1.91f),
                "Guide"=>("metal",1.6f),"Utility"=>("rock",5.21f),"Vent"=>("rock",3.2f),"Divider"=>("plastic",.76f),"Signal"=>("metal",3.9f),
                "Bench"=>("wood",1.75f),"Picnic"=>("wood",1.91f),"Rest"=>("wood",3.9f),
                "CycleRack"=>("metal",3.47f),"Sorting"=>("metal",3.8f),"Mirror"=>("metal",1.93f),
                _=>("wood",2.48f)
            };
            if(e.parts!=null){
                parts=new Mesh[e.parts.Length];
                for(int j=0;j<parts.Length;j++)parts[j]=library["ValleyMesh-"+e.parts[j]+"-0"];
            }
            enabled=false;
        }
        internal void Link(BoxCollider body){
            solids.Add(body);
            var id=body.gameObject.AddComponent<ValleyYardContact>();id.item=this;
            if(kind=="Fence")FitFence(body);
        }
        // block_yard.py rail: keep the walker's feet and shoulders outside
        // the fence, but let marbles pass between the ten thin pickets.
        // The whole assembly shares fatigue, access revision and reset.
        void FitFence(BoxCollider first)
        {
            const float origin=.557f;
            first.center=new(0,.841f-origin,0);
            first.size=new(2.2f,.042f,.042f);
            void Rod(float x,float y,float w,float h,float d){
                var box=first.gameObject.AddComponent<BoxCollider>();
                box.center=new(x,y-origin,0);box.size=new(w,h,d);
                solids.Add(box);
            }
            Rod(0,.209f,2.2f,.042f,.042f);
            for(int i=1;i<=10;i++)Rod(-1.1f+i*.2f,.5215f,.022f,.623f,.022f);
            for(int side=-1;side<=1;side+=2)Rod(side*1.1f,.5815f,.082f,1.163f,.082f);
            Vector3 Point(int j)=>new(j*.215f,.919f+.135f*Mathf.Cos(j*.27f)-origin,0);
            for(int i=-5;i<5;i++){
                var a=Point(i);var b=Point(i+1);
                var t=new GameObject("Arched handrail").transform;
                t.SetParent(first.transform,false);
                t.SetLocalPositionAndRotation((a+b)*.5f,Quaternion.FromToRotation(Vector3.right,b-a));
                var link=t.gameObject.AddComponent<ValleyYardContact>();link.item=this;
                var surface=t.gameObject.AddComponent<ValleySurface>();
                surface.bank="metal";surface.architecture=true;
                var box=t.gameObject.AddComponent<BoxCollider>();
                box.size=new((b-a).magnitude,.054f,.054f);
                solids.Add(box);
            }
        }
        internal void Restore(){
            enabled=false;skin.enabled=true;
            // RestoreCourt resets the entire continuous line in one frame.
            if(suspended!=null)foreach(var span in suspended)if(span)span.enabled=true;
            foreach(var box in solids)if(box)box.enabled=true;
            state=Condition.Intact;Load=age=0;explosion=knock=-1;
            if(mark!=null){mark.Clear();skin.SetPropertyBlock(null);}
        }
        internal void Strike(ValleyMapInteractions scene,Vector3 point,Vector3 velocity,float energy,
                             bool blast=false,bool ram=false)
        {
            if(!scene||energy<=.015f||Load>=toughness)return;
            if(blast){
                if(explosion==Time.frameCount)return;
                explosion=Time.frameCount;
            }
            if(ram){
                if(knock==Time.frameCount)return;
                knock=Time.frameCount;
            }
            var hit=transform.InverseTransformPoint(point);
            var dir=transform.InverseTransformDirection(velocity).normalized;
            if(Load>0&&(hit-localHit).sqrMagnitude<.052f)energy*=1.193f;
            localHit=hit;
            Load=Mathf.Min(toughness,Load+energy*(ram?.83f:blast?.73f:1));
            float amount=Load/toughness;
            var prev=state;
            state=amount>=1?Condition.Broken:amount>=.71f?Condition.Heavy:
                  amount>=.34f?Condition.Damaged:Condition.Scratched;
            mark??=new MaterialPropertyBlock();
            if(kind=="Mirror")skin.GetPropertyBlock(mark);
            mark.SetVector(pointId,new Vector4(hit.x,hit.y,hit.z,amount));
            mark.SetVector(forceId,new Vector4(dir.x,dir.y,dir.z,bank=="metal"?1:.42f));
            skin.SetPropertyBlock(mark);
            if(state!=Condition.Broken){
                if(prev!=state||blast||ram)
                    scene.Contact(point,-velocity.normalized,velocity,bank,Mathf.Clamp(.26f+amount,.31f,.76f),true);
                return;
            }
            var footprint=solids[0].bounds;
            foreach(var box in solids){
                footprint.Encapsulate(box.bounds);
                box.enabled=false;
            }
            skin.enabled=false;
            if(suspended!=null)foreach(var span in suspended)if(span)span.enabled=false;
            if(bank=="glass"){
                scene.StreetPaneChips(point,velocity,Mathf.Clamp(.48f*footprint.size.magnitude,.33f,1));
                state=Condition.Removed;
                return;
            }
            lot.OpenPassage(footprint);
            scene.Cue(bank switch {
                "wood"=>"wood-splinter","metal"=>"metal-land","plastic"=>"plastic-break",
                "cloth"=>"cloth-contact",_=>"rock-contact"
            },point,.89f);
            if((scene.ListenerAt-point).sqrMagnitude<61*61){
                scene.Contact(point,Vector3.up,velocity,bank,.87f);
                if(kind=="Mirror")scene.StreetPaneChips(point,velocity,.39f);
                for(int j=0;j<parts.Length&&lot.movingPieces<48;j++)
                    ValleyYardShard.Spawn(lot,transform,skin.sharedMaterial,parts[j],velocity.normalized,point,
                        Mathf.Clamp(energy,.25f,3.8f),j);
            }
            enabled=true;age=0;
        }
        void Update(){
            age+=Time.deltaTime;
            if(age>=8.5f){state=Condition.Removed;enabled=false;}
            else if(age>=.14f)state=Condition.Debris;
        }
    }

    // Short-lived wreckage never becomes a second roadblock. Rotate around
    // the piece's own centre, sweep the moving centre and solve support at
    // the oriented bounds. The intact assembly owns all gameplay collision.
    internal sealed class ValleyYardShard : MonoBehaviour
    {
        internal ValleyQuarter lot;
        Vector3 extent,v,omega;
        static readonly RaycastHit[] probes=new RaycastHit[12];
        float age;
        bool sleeping;
        byte bounce;
        internal static void Spawn(ValleyQuarter site,Transform original,Material material,Mesh mesh,
            Vector3 direction,Vector3 point,float force,int index)
        {
            var root=new GameObject("Courtyard fragment");
            root.layer=2;root.transform.SetParent(site.transform,false);
            var bounds=mesh.bounds;
            root.transform.SetPositionAndRotation(original.TransformPoint(bounds.center),original.rotation);
            var view=new GameObject("Separated fitting");
            view.layer=2;view.transform.SetParent(root.transform,false);
            view.transform.localScale=original.lossyScale;
            view.transform.localPosition=-Vector3.Scale(bounds.center,original.lossyScale);
            view.AddComponent<MeshFilter>().sharedMesh=mesh;
            var m=view.AddComponent<MeshRenderer>();m.sharedMaterial=material;
            m.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var r=root.AddComponent<ValleyYardShard>();
            r.lot=site;site.Keep(r);
            r.extent=Vector3.Scale(bounds.extents,original.lossyScale);
            float amount=Mathf.Clamp(1.32f/(.55f+r.extent.magnitude),.46f,1.81f);
            float turn=(index+1)*2.39996f;
            var away=new Vector3(Mathf.Sin(turn),.44f,Mathf.Cos(turn));
            var offset=root.transform.position-point;
            r.v=amount*(direction*(.43f+.65f*force)+away*.83f+Vector3.up*.93f+offset.normalized*.72f);
            r.omega=amount*(Vector3.Cross(offset.normalized,direction)*217+away*105);
        }
        float Span(Vector3 n){
            return Mathf.Abs(Vector3.Dot(n,transform.right))*extent.x+
                   Mathf.Abs(Vector3.Dot(n,transform.up))*extent.y+
                   Mathf.Abs(Vector3.Dot(n,transform.forward))*extent.z;
        }
        void Update()
        {
            age+=Time.deltaTime;
            if(age>=8.35f){Destroy(gameObject);return;}
            if(age>7.7f)transform.localScale=Vector3.one*((8.35f-age)/.65f);
            if(sleeping)return;
            float dt=Mathf.Min(.056f,Time.deltaTime);
            if(dt<=0)return;
            v.y-=9.81f*dt;
            var p=transform.position;
            float travel=v.magnitude*dt;
            if(travel>.01f&&Physics.Raycast(p,v.normalized,out var hit,travel+.025f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.normal.y<.61f){
                v=Vector3.Reflect(v,hit.normal)*.353f;
                omega*=.65f;
            }
            p+=v*dt;
            transform.rotation=Quaternion.Euler(omega*dt)*transform.rotation;
            var desired=Span(Vector3.up)+.29f;
            int count=Physics.RaycastNonAlloc(p+Vector3.up*desired,Vector3.down,probes,2*desired+.35f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=float.MaxValue;
            int pick=-1;
            for(int k=0;k<count;k++){
                var h=probes[k];
                if(h.normal.y<.55f||h.distance>=best||h.rigidbody||h.collider is CharacterController)continue;
                if(h.collider.TryGetComponent<ValleySurface>(out var s)&&s.architecture){best=h.distance;pick=k;}
            }
            if(pick>=0){
                var ground=probes[pick];
                float lift=Span(ground.normal)+.004f-Vector3.Dot(p-ground.point,ground.normal);
                if(lift>0){
                    p+=ground.normal*lift;
                    float normal=Vector3.Dot(v,ground.normal);
                    v=Vector3.ProjectOnPlane(v,ground.normal)*.67f+ground.normal*Mathf.Max(0,-.21f*normal);
                    var lever=Vector3.zero;
                    void Edge(Vector3 axis,float r){
                        lever-=Mathf.Sign(Vector3.Dot(ground.normal,axis))*axis*r;
                    }
                    Edge(transform.right,extent.x);Edge(transform.up,extent.y);Edge(transform.forward,extent.z);
                    omega=omega*.53f+Vector3.Cross(lever.normalized,ground.normal)*Mathf.Min(110,-normal*32+16);
                    if(++bounce>=13||(bounce>=4&&v.sqrMagnitude<.015f&&omega.sqrMagnitude<13))sleeping=true;
                }
            }
            transform.position=p;
            if(age>4||p.y<1)sleeping=true;
        }
        void OnDestroy(){if(lot)lot.Drop(this);}
    }
}
