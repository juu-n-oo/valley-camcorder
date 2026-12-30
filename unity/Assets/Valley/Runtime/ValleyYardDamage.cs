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
        internal ValleyMapInteractions transitEffects;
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
                if(e.group!=null&&(e.group.StartsWith("Transit/",System.StringComparison.Ordinal)||
                    e.group.StartsWith("Booth/",System.StringComparison.Ordinal))){
                    // The frame is exported first. The sheet has its own
                    // scaled mesh and hit volume, never a shared wall box.
                    if(!byGroup.TryGetValue(e.group,out var frame)||!frame.HasPanes){
                        Debug.LogError($"Courtyard pane without frame {e.group}");
                        material.enabled=solid.enabled=false;fittings.Remove(item);
                        return;
                    }
                    var bounds=tr.GetComponent<MeshFilter>().sharedMesh.bounds;
                    solid.center=bounds.center;solid.size=bounds.size;
                    frame.HangGlass(item);
                }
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
            // This is the entire courtyard rematch/reset, never a single
            // pane repair. No pieces from the last round in the new glass.
            if(transitEffects)transitEffects.ClearCourtGlass();
            transitEffects=null;
            if(parking&&parking.items!=null)
                foreach(var car in parking.items)if(car&&car.damage>0)car.RestoreBody();
            ClearPassages();
            if(garden)garden.ResetCourt();
        }
    }

    internal sealed partial class ValleyMapInteractions
    {
        internal void ClearCourtGlass()
        {
            foreach(var stream in paneStreams)if(stream)stream.Clear(false);
            panePhysicsFrame=-1;panePhysicsBursts=0;
            lastPanePieces=lastPaneVariants=0;
        }

        // Reuse the same authored six-shape banks as the woodland course.
        // A missing bank must not fall back to launching a whole storefront.
        internal bool YardFlake(string family,int index,out Mesh mesh,out Material finish)
        {
            mesh=null;finish=courseFinish;
            if(!finish||!rubbleParts.TryGetValue(family,out var blanks)||blanks.Count==0)return false;
            mesh=blanks[index%blanks.Count];
            return mesh;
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
        internal bool HasPanes=>kind is "Booth" or "Transit";
        internal ValleyYardItem PaneFrame {get;private set;}
        List<ValleyYardItem> attachedPanes;
        internal int SheetCount=>attachedPanes?.Count??0;
        internal ValleyYardItem SheetAt(int i)=>attachedPanes[i];
        UnityEngine.Rendering.ShadowCastingMode intactShadow;
        internal void HangGlass(ValleyYardItem pane)
        {
            (attachedPanes??=new List<ValleyYardItem>(kind=="Booth"?15:6)).Add(pane);
            pane.PaneFrame=this;
            pane.intactShadow=pane.skin.shadowCastingMode;
        }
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
            if(HasPanes)intactShadow=skin.shadowCastingMode;
            (bank,toughness)=kind switch {
                "Pane"=>("glass",.51f),"Toy"=>("plastic",.44f),"Bin"=>("plastic",.68f),
                "Planter"=>("rock",.94f),"Stored"=>("metal",1.07f),"Bollard"=>("metal",1.42f),
                "Display"=>("wood",1.28f),"Platform"=>("wood",2.48f),
                "Office"=>("rock",8.7f),"Booth"=>("rock",7.59f),
                "Masonry"=>("rock",3.91f),
                "Drinks"=>("metal",3.2f),"Call"=>("metal",2.14f),"Streetlight"=>("metal",3.4f),
                "Swing"=>("metal",2.71f),"Seesaw"=>("metal",1.95f),"Bars"=>("metal",2.87f),
                "Basketball"=>("metal",3.1f),"Climber"=>("metal",4.56f),
                "Board"=>("metal",1.2f),"Banner"=>("cloth",.93f),"Fence"=>("metal",1.91f),
                "Guide"=>("metal",1.6f),"Utility"=>("rock",5.21f),"Vent"=>("rock",3.2f),"Divider"=>("plastic",.76f),"Signal"=>("metal",3.9f),
                "Bench"=>("wood",1.75f),"Picnic"=>("wood",1.91f),"Rest"=>("wood",3.9f),
                "Transit"=>("metal",4.49f),"CycleRack"=>("metal",3.47f),"Sorting"=>("metal",3.8f),"Mirror"=>("metal",1.93f),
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
            enabled=false;
            if(PaneFrame||HasPanes)skin.shadowCastingMode=intactShadow;
            skin.enabled=true;
            // RestoreCourt resets the entire continuous line in one frame.
            if(suspended!=null)foreach(var span in suspended)if(span)span.enabled=true;
            foreach(var box in solids)if(box)box.enabled=true;
            state=Condition.Intact;Load=age=0;explosion=knock=-1;
            if(mark!=null){mark.Clear();skin.SetPropertyBlock(null);}
        }
        Bounds Detach()
        {
            var footprint=solids[0].bounds;
            foreach(var box in solids){
                footprint.Encapsulate(box.bounds);
                box.enabled=false;
            }
            skin.enabled=false;
            if(PaneFrame||HasPanes)skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(suspended!=null)foreach(var span in suspended)if(span)span.enabled=false;
            return footprint;
        }

        void DropAttachedGlass(ValleyMapInteractions scene,Vector3 impact,Vector3 velocity)
        {
            // A shell can hit the frame and several panels in either
            // order. Mark each one removed before emitting its own pieces.
            // Do not fatigue the metal or open another traffic passage.
            bool audible=false;
            foreach(var pane in attachedPanes){
                if(!pane||pane.Load>=pane.toughness)continue;
                pane.Load=pane.toughness;pane.state=Condition.Removed;
                var box=pane.Detach();
                var plane=pane.transform;
                var local=plane.InverseTransformPoint(impact);
                local.x=Mathf.Clamp(local.x*.52f,-.31f,.31f);
                local.y=Mathf.Clamp(local.y*.52f,-.28f,.29f);
                local.z=0;
                var point=plane.TransformPoint(local);
                var n=plane.forward;
                if(Vector3.Dot(velocity.normalized+(point-impact).normalized*.33f,n)<0)n=-n;
                var push=n+Vector3.down*.38f+velocity.normalized*.21f;
                // The broad and edge streams use the existing close-hit
                // budget. One break sound covers the collapsing frame.
                scene.ScatterPane(point,push,Mathf.Clamp(.27f*box.size.magnitude,.42f,.68f));
                audible=true;
            }
            if(audible){
                lot.transitEffects=scene;
                scene.Cue("window",impact,.91f);
            }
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
            var footprint=Detach();
            if(bank=="glass"){
                if(PaneFrame)lot.transitEffects=scene;
                scene.StreetPaneChips(point,velocity,Mathf.Clamp(.48f*footprint.size.magnitude,.33f,1));
                state=Condition.Removed;
                return;
            }
            if(attachedPanes!=null)DropAttachedGlass(scene,point,velocity);
            lot.OpenPassage(footprint);
            scene.Cue(bank switch {
                "wood"=>"wood-splinter","metal"=>"metal-land","plastic"=>"plastic-break",
                "cloth"=>"cloth-contact",_=>"rock-contact"
            },point,.89f);
            if((scene.ListenerAt-point).sqrMagnitude<61*61){
                scene.Contact(point,Vector3.up,velocity,bank,.87f);
                if(kind=="Mirror")scene.StreetPaneChips(point,velocity,.39f);
                for(int j=0;j<parts.Length&&lot.movingPieces<48;j++)
                    ValleyYardShard.Spawn(lot,scene,this,parts[j],velocity.normalized,point,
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
        Collider support;
        Vector3 restNormal;
        float restHeight;
        byte bounce;
        // Large authored groups can include several disconnected rods,
        // a complete sign and its lettering. Only independent, compact
        // fittings can leave as-is. Never scale an intact building to a toy.
        internal enum Piece { Fitting, Tube, Enamel, Wood, Mineral, Polymer, Paper, Banner }
        internal Piece finish;
        static MaterialPropertyBlock stain;
        static readonly int tintId=Shader.PropertyToID("_BaseColor");
        static Piece Surface(ValleyYardItem item,Vector3 size,int index)
        {
            float longest=Mathf.Max(size.x,Mathf.Max(size.y,size.z));
            float thin=Mathf.Min(size.x,Mathf.Min(size.y,size.z));
            float across=size.x+size.y+size.z-longest-thin;
            // Separate printed sheets and woven banners from the backing
            // and mast. Each can use a dedicated tear bank independently.
            if((item.kind=="Board"||item.kind=="Transit")&&thin<.027f&&across>.072f)return Piece.Paper;
            if(item.kind=="Banner")
                return size.y>longest*.94f&&thin>.05f?Piece.Tube:Piece.Banner;
            if(size.sqrMagnitude<=.215f*.215f)return Piece.Fitting;
            if(item.kind is "Fence" or "Guide")return index==0?Piece.Enamel:Piece.Tube;
            return item.bank switch {
                "rock"=>Piece.Mineral,"plastic"=>Piece.Polymer,"wood"=>Piece.Wood,
                _=>thin<.051f&&across>.09f?Piece.Enamel:Piece.Tube
            };
        }
        static (string family,Vector3 ratio,float span,Color tint) Blank(Piece surface,ValleyYardItem item)
        {
            bool guide=item.kind=="Guide";
            bool kerb=guide&&item.key!=null&&item.key.StartsWith("Kerb/",System.StringComparison.Ordinal);
            bool white=guide&&item.key!=null&&item.key.StartsWith("Guide/W",System.StringComparison.Ordinal);
            var paint=white?new Color(4.8f,4.2f,4.7f):kerb?new Color(.39f,.28f,.44f):
                guide?new Color(2.8f,2.49f,3.16f):new Color(.54f,1.17f,1.08f);
            var metal=white?new Color(6.4f,6.28f,6.24f):guide?new Color(3.41f,3.49f,3.63f):Color.white;
            // The source palette is baked into the meshes. A multiplicative
            // tint keeps their exposed edges, broken fibres and dark bores.
            return surface switch {
                Piece.Paper=>("plaque",new Vector3(1,.083f,1.67f),.137f,new Color(4.6f,4.1f,4.2f)),
                Piece.Banner=>("plaque",new Vector3(1,.12f,1.44f),.174f,new Color(3.3f,2.6f,1.98f)),
                Piece.Enamel=>("plaque",new Vector3(1,.32f,.64f),.149f,paint),
                Piece.Polymer=>("plaster",new Vector3(1,.28f,.96f),.119f,new Color(.66f,.81f,1.1f)),
                Piece.Mineral=>("grit",Vector3.one,.148f,new Color(.64f,.67f,.71f)),
                Piece.Wood=>("splinter",Vector3.one,.172f,Color.white),
                _=>("bolt",Vector3.one,.187f,metal)
            };
        }
        internal static void Spawn(ValleyQuarter site,ValleyMapInteractions scene,ValleyYardItem item,
            Mesh mesh,Vector3 direction,Vector3 point,float force,int index)
        {
            if(!mesh)return;
            var original=item.transform;
            var bounds=mesh.bounds;
            var scale=original.lossyScale;
            Vector3 Abs(Vector3 d)=>new(Mathf.Abs(d.x),Mathf.Abs(d.y),Mathf.Abs(d.z));
            var size=Abs(Vector3.Scale(bounds.size,scale));
            var shape=Surface(item,size,index);
            var centre=original.TransformPoint(bounds.center);
            var turn=original.rotation;
            var pigment=Color.white;
            var material=item.Shell.sharedMaterial;
            if(shape!=Piece.Fitting){
                var blank=Blank(shape,item);
                int seed=Mathf.RoundToInt(Mathf.Abs(point.x*131+point.z*73+point.y*311))+index;
                if(!scene.YardFlake(blank.family,seed,out mesh,out material))return;
                bounds=mesh.bounds;
                // Anchor to the physical hit, not the centre of a five
                // metre face or the top of an electrical mast.
                centre=Vector3.MoveTowards(point,centre,.15f+.09f*force+.061f*(index%3));
                var axis=size.y>size.x&&size.y>size.z?Vector3.up:size.z>size.x?Vector3.forward:Vector3.right;
                turn*=Quaternion.FromToRotation(Vector3.right,axis);
                float diameter=Vector3.Scale(bounds.size,blank.ratio).magnitude;
                if(diameter<.0001f)return;
                float fraction=.61f+.039f*((seed*7)%11);
                scale=blank.ratio*(blank.span*fraction/diameter);
                pigment=blank.tint;
            }
            var root=new GameObject("Courtyard fragment");
            root.layer=2;root.transform.SetParent(site.transform,false);
            root.transform.SetPositionAndRotation(centre,turn);
            var view=new GameObject("Separated fitting");
            view.layer=2;view.transform.SetParent(root.transform,false);
            view.transform.localScale=scale;
            view.transform.localPosition=-Vector3.Scale(bounds.center,scale);
            view.AddComponent<MeshFilter>().sharedMesh=mesh;
            var m=view.AddComponent<MeshRenderer>();m.sharedMaterial=material;
            if(pigment!=Color.white){
                stain??=new MaterialPropertyBlock();
                stain.SetVector(tintId,new Vector4(pigment.r,pigment.g,pigment.b,1));
                m.SetPropertyBlock(stain);
            }
            m.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var r=root.AddComponent<ValleyYardShard>();
            r.lot=site;r.finish=shape;site.Keep(r);
            r.extent=Abs(Vector3.Scale(bounds.extents,scale));
            float amount=Mathf.Clamp(1.04f/(.55f+r.extent.magnitude),.46f,1.51f);
            float azimuth=(index+1)*2.39996f;
            var away=new Vector3(Mathf.Sin(azimuth),.44f,Mathf.Cos(azimuth));
            var offset=root.transform.position-point;
            r.v=amount*(direction*(.36f+.38f*force)+away*.67f+Vector3.up*.57f+offset.normalized*.43f);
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
            if(age>7.7f){
                float shrink=(8.35f-age)/.65f;
                transform.localScale=Vector3.one*shrink;
                if(sleeping)transform.position-=restNormal*(Vector3.Dot(restNormal,transform.position)-restHeight-Span(restNormal)*shrink);
            }
            if(sleeping){
                if(support&&support.enabled&&support.gameObject.activeInHierarchy)return;
                sleeping=false;bounce=0;support=null;
            }
            float dt=Mathf.Min(.056f,Time.deltaTime);
            if(dt<=0)return;
            bool light=finish is Piece.Paper or Piece.Banner;
            if(light){
                v*=Mathf.Exp(-2.6f*dt);
                float flutter=Mathf.Sin(11*age+transform.position.x);
                v+=transform.right*(flutter*dt*2.35f);
            }
            v.y-=(light?5.8f:9.81f)*dt;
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
                if(h.normal.y<.55f||h.distance>=best||h.rigidbody||h.collider is CharacterController||
                   h.point.y>Mathf.Max(transform.position.y,p.y)+.013f)continue;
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
                    if(++bounce>=11||(bounce>=4&&v.sqrMagnitude<.015f&&omega.sqrMagnitude<13)){
                        var flat=extent.x<extent.y&&extent.x<extent.z?transform.right:
                            extent.z<extent.y?transform.forward:transform.up;
                        if(Vector3.Dot(flat,ground.normal)<0)flat=-flat;
                        transform.rotation=Quaternion.FromToRotation(flat,ground.normal)*transform.rotation;
                        restNormal=ground.normal;
                        restHeight=Vector3.Dot(ground.point,restNormal)+.0006f;
                        p+=restNormal*(restHeight+Span(restNormal)-Vector3.Dot(p,restNormal));
                        v=omega=Vector3.zero;
                        support=ground.collider;sleeping=true;
                    }
                }
            }
            transform.position=p;
            // Never leave an airborne part suspended on a timed cutoff.
            if(!sleeping&&((age>4&&pick<0)||p.y<1))Destroy(gameObject);
        }
        void OnDestroy(){if(lot)lot.Drop(this);}
    }
}
