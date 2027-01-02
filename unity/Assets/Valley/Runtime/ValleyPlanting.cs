using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Only the thick, climbable section has a solid body. Do not spawn a
    // second renderable for a felled tree or leave an invisible standing pole.
    internal sealed class ValleyEstateTree : MonoBehaviour
    {
        internal ValleyPlanting garden;
        internal int index;
        internal bool tipped;
        internal void Fall(Vector3 dir,ValleyAudio sound,bool ram){
            if(!tipped)garden.Unseat(this,dir,sound,ram);
        }
    }

    internal sealed class ValleyPlanting : MonoBehaviour
    {
#pragma warning disable CS0649
        [Serializable] internal sealed class Species {
            public string label;
            public float radius,height,reach;
            public float[] links;
            public int[] counts;
        }
        [Serializable] internal struct Shoot {
            public int model;
            public float[] at;
            public float size,turn;
            public bool background;
        }
        [Serializable] sealed class Manifest {
            public Species[] models;
            public Shoot[] plants;
        }
#pragma warning restore CS0649
        sealed class Group {
            public Mesh mesh;
            public Matrix4x4[] pose;
            public int used;
        }
        struct Placement {
            public int species;
            public Vector3 center;
            public float radius,size;
            public Matrix4x4 pose;
            public ValleyEstateTree tree;
        }
        sealed class Down {
            public int index;
            public ValleyFallen mass;
            public Transform pivot;
            public Vector3 start,axis;
            public Quaternion rest;
            public Matrix4x4 tree,original;
            public Bounds area;
            public float age,angle,rate,height;
            public int brushed;
            public float next,quiet,shake;
            public Vector3 last;
            public ValleyAudio sound;
        }
        readonly List<Down> falls=new();
        readonly Plane[] planes=new Plane[6];
        readonly RaycastHit[] landing=new RaycastHit[16];
        readonly Collider[] brushes=new Collider[20];
        readonly Dictionary<string,Material> rootMats=new();
        readonly GameObject[] plates=new GameObject[3];
        Species[] catalog;
        Placement[] planted;
        Group[] draws;
        Bounds envelope;
        Material garden;
        internal int standing,full,visible,cost;
        internal int Count=>planted.Length;
        internal int Model(int i)=>planted[i].species;
        internal Vector3 Root(int i)=>planted[i].pose.GetColumn(3);
        internal ValleyEstateTree Stem(int i)=>planted[i].tree;
        internal Vector3 Center(int i)=>planted[i].center;
        internal Vector3 SoundingCrown(Vector3 ear){
            Vector3 nearest=Vector3.positiveInfinity;
            float d=53*53;
            foreach(var plant in planted){
                if(plant.species>=5||!plant.tree||plant.tree.tipped)continue;
                float r=(plant.center-ear).sqrMagnitude;
                if(r>=d)continue;
                d=r;nearest=plant.center;
            }
            return nearest;
        }

        internal bool Install(string address=null,Mesh[] library=null)
        {
            var file=Resources.Load<TextAsset>(address??"Block/Grove");
            // Keep the instancing variant in the Player via a referenced material.
            // Creating it from a loose shader after launch loses the variant
            // under GraphicsSettings > Instancing Variants > Strip Unused.
            var stock=Resources.Load<Material>("Block/Garden");
            if(!file||!stock||!stock.enableInstancing||!stock.shader.isSupported)return false;
            var design=JsonUtility.FromJson<Manifest>(file.text);
            catalog=design?.models;
            if(catalog==null||catalog.Length!=9||design.plants==null)return false;
            planted=new Placement[design.plants.Length];
            var meshByName=new Dictionary<string,Mesh>();
            foreach(var mesh in library??ValleyDistrictLibrary.Geometry("Block/Canopy"))meshByName.Add(mesh.name,mesh);
            var totals=new int[catalog.Length];
            foreach(var site in design.plants)totals[site.model]++;
            // The last five shared meshes are silhouettes of the same
            // branches at skyline distances. No extra shrub/grass groups.
            int baseCount=catalog.Length*3;
            draws=new Group[baseCount+5];
            for(int i=0;i<draws.Length;i++){
                int type=i<baseCount?i/3:i-baseCount;
                int detail=i<baseCount?i%3:3;
                if(!meshByName.TryGetValue("ValleyMesh-"+i+"-0",out var mesh))return false;
                if(catalog[type].counts.Length<=detail||
                    mesh.GetIndexCount(0)!=3*catalog[type].counts[detail])return false;
                draws[i]=new Group{mesh=mesh,pose=new Matrix4x4[totals[type]]};
            }
            FieldStartup.FinishScenery("garden",meshByName.Values);
            bool summit=address=="Citadel/Grove";
            garden=new Material(stock){name=summit?"Gyejok ridge vegetation":"Summer estate vegetation"};
            if(summit)garden.SetFloat("_RidgeAtmosphere",1f);
            // Bind the draw bounds to this planting pass, including the outer row
            // of the expanded estate and the reach of overhanging crowns.
            envelope=default;
            for(int i=0;i<planted.Length;i++){
                var site=design.plants[i];
                var spec=catalog[site.model];
                var rotation=Quaternion.Euler(0,site.turn,0);
                var at=transform.TransformPoint(ValleyQuarter.Point(site.at));
                var pose=Matrix4x4.TRS(at,rotation,Vector3.one*site.size);
                float half=spec.height*.5f;
                planted[i]=new Placement{species=site.model,pose=pose,size=site.size,
                    center=at+Vector3.up*half*site.size,radius=Mathf.Sqrt(spec.reach*spec.reach+half*half)*site.size+.42f};
                var canopyBounds=new Bounds(planted[i].center,Vector3.one*(2*planted[i].radius));
                if(i==0)envelope=canopyBounds;
                else envelope.Encapsulate(canopyBounds);
                if(spec.radius<=0||site.background)continue;
                var node=new GameObject(spec.label+" "+i);
                var tr=node.transform;
                tr.SetParent(transform,false);
                // Fit the solid core to the bent stem through chest height.
                var v=spec.links;
                var link=new Vector3(v[6]*.8f+.2f*v[9],v[7]*.8f+.2f*v[10],v[8]*.8f+.2f*v[11]);
                tr.SetPositionAndRotation(at,rotation*Quaternion.FromToRotation(Vector3.up,link.normalized));
                var solid=node.AddComponent<CapsuleCollider>();
                solid.direction=1;
                float span=site.size*v[10];
                solid.radius=spec.radius*.91f*site.size;
                solid.height=span+.095f;
                solid.center=Vector3.up*(span*.5f-.027f);
                var surface=node.AddComponent<ValleySurface>();
                surface.architecture=true;
                surface.bank="outdoorWood";
                var tree=node.AddComponent<ValleyEstateTree>();
                tree.garden=this;tree.index=i;planted[i].tree=tree;
                standing++;
            }
            var bark=new Material(Shader.Find("Valley/Weathered Surface"));
            bark.SetFloat("_Kind",43);
            ValleyForest.Stock(bark,plates,rootMats);
            Destroy(bark);
            Debug.Log($"GROVE linked={planted.Length} trunks={standing} meshes={draws.Length} roots={plates[0]&&plates[1]&&plates[2]}");
            return true;
        }

        void OnEnable()=>RenderPipelineManager.beginCameraRendering+=Submit;
        void OnDisable()=>RenderPipelineManager.beginCameraRendering-=Submit;
        void OnDestroy(){
            if(garden)Destroy(garden);
            foreach(var skin in rootMats.Values)if(skin)Destroy(skin);
        }

        internal int inspectionMask=-1;
        readonly ValleyHouseArmor.GroundPressure groundLoad=new();

        void Submit(ScriptableRenderContext context,Camera cam)
        {
            if(!cam||!garden||ValleyForest.RenderProbe==ValleyTape.RenderGroup.Vegetation)return;
            using var watch=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Block.Garden"):default;
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            if(!GeometryUtility.TestPlanesAABB(planes,envelope))return;
            var eye=cam.transform.position;
            float factor=Mathf.Clamp(ValleyForest.DetailFactor,.5f,1.35f);
            // Magnification through optics retains small leaf profiles.
            if(!cam.orthographic&&cam.fieldOfView<38)factor*=Mathf.Clamp(38/Mathf.Max(cam.fieldOfView,4),1,2.35f);
            float scale=1/(factor*factor);
            groundLoad.Locate(eye,gameObject);
            visible=full=cost=0;
            foreach(var group in draws)group.used=0;
            for(int i=0;i<planted.Length;i++){
                if(i==inspectionMask)continue;
                ref var item=ref planted[i];
                int key=item.species;
                bool tree=key<5,grass=key==8;
                float raw=(item.center-eye).sqrMagnitude;
                float r=raw*scale;
                if(!tree&&(grass?r>56*56:r>175*175&&eye.y<65))continue;
                if(!tree&&r>322*322)continue;
                // Retain nearby projected shadows just outside the view.
                float margin=tree&&raw<44*44?12:!grass&&raw<14*14?1.6f:.14f;
                int k=0;
                for(;k<6;k++)if(planes[k].GetDistanceToPoint(item.center)<-item.radius-margin)break;
                if(k!=6)continue;
                float screen=r/(item.size*item.size);
                int lod=tree?(screen<16*16?0:screen<52*52?1:screen<149*149?2:3):
                    grass?(screen<6*6?0:screen<20*20?1:2):(screen<5.8f*5.8f?0:screen<19*19?1:2);
                var group=draws[lod==3?catalog.Length*3+key:key*3+lod];
                group.pose[group.used++]=!tree&&raw<23*23&&!groundLoad.Empty?
                    groundLoad.Press(item.pose,!grass):item.pose;
                if(lod==0)full++;
                cost+=catalog[key].counts[lod];visible++;
            }
            var args=new RenderParams(garden){camera=cam,receiveShadows=true,worldBounds=envelope};
            for(int k=0;k<draws.Length;k++){
                var group=draws[k];
                if(group.used==0)continue;
                args.shadowCastingMode=k<24&&k%3<2?ShadowCastingMode.On:ShadowCastingMode.Off;
                for(int from=0;from<group.used;from+=511)
                    Graphics.RenderMeshInstanced(args,group.mesh,0,group.pose,Mathf.Min(511,group.used-from),from);
            }
        }

        // The tracking camera already checks solid objects. Project only
        // the leafy part onto its sight line, including a brush-pushed crown.
        internal float ViewCost(Vector3 from,Vector3 to)
        {
            var path=to-from;
            float inv=1f/Mathf.Max(.0001f,path.sqrMagnitude),loss=0;
            for(int i=0;i<planted.Length;i++){
                ref var item=ref planted[i];
                if(item.species>=5)break;
                var center=item.center;
                center+=(center-(Vector3)item.pose.GetColumn(3))*.39f;
                var range=Mathf.Clamp01(Vector3.Dot(center-from,path)*inv);
                var delta=from+path*range-center;
                float span=catalog[item.species].reach*item.size+.38f;
                if(delta.sqrMagnitude>=span*span)continue;
                loss+=1-delta.sqrMagnitude/(span*span);
                if(loss>=1)return 1;
            }
            return loss;
        }

        float RestAngle(Down fall,Vector3 delta)
        {
            // Sample the actual slope and retaining walls underneath the
            // solid core. A passing rider must not become its support.
            float low=-1.3f;
            for(int k=1;k<=6;k++){
                float step=fall.mass.span*(k/6f);
                var pos=fall.start+delta*step;
                int hits=Physics.RaycastNonAlloc(pos+Vector3.up*2.85f,Vector3.down,landing,6.5f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<hits;i++){
                    ref var h=ref landing[i];
                    if(h.normal.y<.43f||!h.collider.TryGetComponent<ValleySurface>(out var surface)||
                        !surface.architecture||h.collider is CapsuleCollider)continue;
                    low=Mathf.Max(low,(h.point.y-pos.y-.041f)/step);
                }
            }
            return low<=-1.27f?89:Mathf.Clamp(90-Mathf.Atan(low)*Mathf.Rad2Deg,53,107);
        }

        internal void Unseat(ValleyEstateTree tree,Vector3 force,ValleyAudio sound,bool ram)
        {
            tree.tipped=true;standing--;
            ref var item=ref planted[tree.index];
            var fit=tree.GetComponent<CapsuleCollider>();
            var tr=tree.transform;
            var mass=tree.gameObject.AddComponent<ValleyFallen>();
            mass.span=fit.height-.095f;mass.radius=fit.radius;
            var dir=Vector3.ProjectOnPlane(force,Vector3.up).normalized;
            if(dir.sqrMagnitude<.1f)dir=Vector3.forward;
            float h=catalog[item.species].height*item.size;
            var fall=new Down{index=tree.index,mass=mass,start=tr.position,rest=tr.rotation,pivot=tr,
                tree=item.pose,original=item.pose,area=fit.bounds,axis=Vector3.Cross(Vector3.up,dir),height=h,
                sound=sound,rate=ram?5.7f:Mathf.Lerp(1.18f,.97f,Mathf.InverseLerp(4,12,h))};
            ValleyForest.TornBase(tr,tree.index%3,Quaternion.Euler(0,tree.index*43,0),fit.radius,plates,rootMats);
            fall.angle=RestAngle(fall,dir)-Vector3.SignedAngle(Vector3.up,tr.up,fall.axis);
            falls.Add(fall);
            if(sound)sound.TreeFall(tr.position+Vector3.up,Mathf.Min(fall.rate,1.19f));
        }

        internal void ResetCourt()
        {
            foreach(var f in falls){
                ref var item=ref planted[f.index];
                f.pivot.SetPositionAndRotation(f.start,f.rest);
                item.pose=f.original;
                item.center=f.start+Vector3.up*(.5f*f.height);
                item.tree.tipped=false;
                standing++;
                if(f.mass){
                    f.mass.enabled=false;
                    Destroy(f.mass);
                }
                var root=f.pivot.Find("Torn root plate");
                if(root){
                    root.gameObject.SetActive(false);
                    Destroy(root.gameObject);
                }
            }
            falls.Clear();
        }

        void LateUpdate()
        {
            if(falls.Count==0||Time.timeScale<=0)return;
            float now=Time.time;
            foreach(var f in falls){
                ref var item=ref planted[f.index];
                if(!f.mass.settled){
                    f.age=Mathf.Min(3.57f,f.age+Time.deltaTime*f.rate);
                    float bend=ValleyForest.fallAngle.Evaluate(f.age)*f.angle/89f;
                    var rotation=Quaternion.AngleAxis(bend,f.axis);
                    var pos=f.start+f.mass.slide+Vector3.up*((f.mass.radius+.039f)*Mathf.SmoothStep(0,1,bend/68));
                    f.pivot.SetPositionAndRotation(pos,rotation*f.rest);
                    item.pose=Matrix4x4.TRS(pos,rotation,Vector3.one)*Matrix4x4.Translate(-f.start)*f.tree;
                    item.center=(Vector3)item.pose.GetColumn(3)+rotation*Vector3.up*(f.height*.5f);
                    if(f.age<3.57f)continue;
                    f.tree=item.pose;
                    f.mass.settled=true;
                    if(ValleyQuarter.Live)ValleyQuarter.Site.OpenPassage(f.area);
                }
                if(now>=f.next){
                    f.next=now+.094f;
                    var along=f.pivot.up;
                    var anchor=f.pivot.position;
                    int id=0;
                    var point=Vector3.zero;
                    if(f.sound&&f.sound.listener&&(anchor-f.sound.listener.position).sqrMagnitude<48*48){
                        int n=Physics.OverlapCapsuleNonAlloc(anchor+along*(.51f*f.height),anchor+along*(.885f*f.height),
                            Mathf.Clamp(f.height*.18f,.87f,2.23f),brushes,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                        for(int k=0;k<n;k++){
                            var c=brushes[k];
                            if(c is not CharacterController&&!c.GetComponentInParent<ValleyBicycle>()&&
                                !c.GetComponentInParent<ValleyHouseArmor>()&&!c.GetComponentInParent<ValleyCharacterDemo>())continue;
                            id=c.GetHashCode();point=c.bounds.center;
                            if(id==f.brushed)break;
                        }
                    }
                    if(id!=0&&(id!=f.brushed||(point-f.last).sqrMagnitude>.0006f)){
                        f.shake=now+.59f;
                        if(now>=f.quiet){
                            f.quiet=now+.32f;
                            f.sound.WorldCue(f.index%2==0?"grassBrush":"leafCrawl",point,.235f);
                        }
                    }
                    f.brushed=id;f.last=point;
                }
                if(f.shake<=0)continue;
                float a=Mathf.Clamp01((f.shake-now)/.59f);
                float swing=a*a*(.66f*Mathf.Sin(now*26+f.index)+.44f*Mathf.Sin(now*18));
                var around=f.pivot.position;
                item.pose=Matrix4x4.TRS(around,Quaternion.AngleAxis(swing,Vector3.up),Vector3.one)*
                    Matrix4x4.Translate(-around)*f.tree;
                if(a<=0){item.pose=f.tree;f.shake=0;}
            }
        }
    }
}
