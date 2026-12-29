using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // The fitted cab hides the entire donor CabChrome group, including
        // its static rear view rectangle. Do not re-enable the old gauges.
        internal MeshRenderer FitRearGlass(Mesh pane,Material silver){
            var h=fit.s;
            float roof=h[9],baseZ=h[4]-.042f;
            float topZ=design==4?.316f:design==7?.203f:design==3?.082f:.167f;
            float high=roof-(design==3?.127f:.20f);
            float windZ=Mathf.Lerp(baseZ,topZ,Mathf.InverseLerp(h[5]-.045f,roof+.022f,high+.049f));
            // The S3 has a low header. Keep the stalk foot fixed, lift
            // the glass and bias the ball joint towards the driver.
            var centre=new Vector3(design==3?-.046f:0,high,windZ-.128f);
            var eye=new Vector3(-.415f,.345f+Mathf.Min(1.134f,roof-.525f),.18f-FrontRail);
            var rear=new Vector3(.32f,eye.y-.035f,-.676f);
            var normal=((eye-centre).normalized+(rear-centre).normalized).normalized;
            var pivot=Node(transform,"Crew rearview",centre);
            pivot.localRotation=Quaternion.LookRotation(-normal,Vector3.up);
            var anchor=new Vector3(0,roof-.019f,topZ-.044f);
            var end=Quaternion.Inverse(pivot.localRotation)*(anchor-centre);
            var shell=new TrimBuilder(this,pivot,"Rearview S"+design);
            shell.Pad("Rubber",new(0,0,.023f),new(.295f,.095f,.040f));
            shell.Rod("Rubber",new(0,0,.030f),end,.019f);
            shell.Pad("Rubber",end,new(.068f,.028f,.060f));
            shell.Finish();
            var face=Node(pivot,"Silvered insert",Vector3.zero);
            face.localScale=new Vector3(.133f/.304f,.037f/.309f,1);
            RenderPart(face,pane,silver);
            var r=face.GetComponent<MeshRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.enabled=false;
            return r;
        }
    }

    internal sealed partial class ValleyGuestMirror
    {
        // The EF door panes have a shallow crown. Use their centre tangents for
        // projection, retaining the existing curved bezels, decal and breakage.
        sealed class RoadPane
        {
            public ValleyFixture owner;
            public ValleyHouseArmor vehicle;
            public bool mobile;
            public MeshRenderer renderer;
            public Vector3 center,normal;
            public Vector2 half;
            public Vector3 location;
            public bool visible;
            public float range;
        }

        sealed class RoadImage
        {
            public RoadPane pane;
            public RenderTexture target;
            public float captured;
            public readonly MaterialPropertyBlock prior=new();
            public void Release()
            {
                if(pane!=null&&pane.renderer){
                    if(pane.mobile)pane.renderer.enabled=false;
                    pane.renderer.SetPropertyBlock(prior.isEmpty?null:prior);
                }
                pane=null;
            }
        }

        readonly List<RoadPane> panes=new();
        readonly RoadImage[] road={new(),new(),new()};
        internal int RoadPaneCount {get;private set;}

        internal void RegisterScout(ValleyHouseArmor car){
            if(!car||!glass||rooms.Count==0||!rooms[0].surface)return;
            // Replace destroyed entries on spawn, not every LateUpdate.
            panes.RemoveAll(p=>p.mobile&&!p.vehicle);
            var r=car.FitRearGlass(glass,rooms[0].surface.sharedMaterial);
            panes.Add(new RoadPane{renderer=r,vehicle=car,mobile=true,normal=Vector3.back,
                center=Vector3.zero,half=new Vector2(.304f,.309f)});
        }

        internal void RegisterVehicles(IEnumerable<ValleyFixture> glassParts)
        {
            foreach(var part in glassParts)
            {
                bool sedan=part.name=="Sonata glass";
                if(!sedan&&part.name!="Starex rearview glass"&&!part.name.StartsWith("Starex mirror glass"))continue;
                MeshRenderer best=null;
                float area=0;
                foreach(var mesh in part.GetComponentsInChildren<MeshRenderer>(true)){
                    if(!mesh.sharedMaterial||!mesh.sharedMaterial.HasProperty("_MirrorCenter"))continue;
                    var size=mesh.localBounds.size;
                    if(size.x<.135f||size.x>.275f||size.y<.036f||size.y>.26f||size.z>.073f||size.x*size.y<=area)continue;
                    if(sedan&&size.y>.132f)continue;
                    best=mesh;area=size.x*size.y;
                }
                if(!best)continue;
                var b=best.localBounds;
                bool outside=b.size.y>.075f;
                // Blender +Z is reversed by the map importer. Local glass
                // faces point towards the boot and move with the door pivot.
                // The tall SVX header is 15 cm above the front eye line. Its
                // flat insert must bisect the ray from the front seat and
                // the line through the rear window, or it shows just headliner.
                // On the SVX, bias the side glass outwards by half the yaw
                // between the inspection eye and the rear quarter. Use the
                // body frame rather than the door mesh's rebased hinge.
                float side=Mathf.Sign(b.center.x);
                if(!sedan)for(var a=part.transform.parent;a;a=a.parent)
                    if(a.name=="Starex body"||a.name.StartsWith("Starex door front")){
                        side=Mathf.Sign(a.InverseTransformPoint(best.transform.TransformPoint(b.center)).x);
                        break;
                    }
                var n=sedan?(outside?new Vector3(.141f*Mathf.Sign(b.center.x),0,1):new Vector3(0,-.153f,1)):
                    part.name=="Starex rearview glass"?new Vector3(.041f,-.128f,1):new Vector3(side*.109f,-.007f,1);
                var item=new RoadPane{owner=part,renderer=best,center=b.center,normal=n.normalized,
                    half=new Vector2(b.extents.x+.0005f,b.extents.y+.0005f)};
                item.location=best.transform.TransformPoint(b.center);
                panes.Add(item);
                RoadPaneCount++;
            }
        }

        void ReleaseRoad()
        {
            foreach(var slot in road)slot.Release();
        }

        internal int RefreshVehicles(Camera view,bool review=false)
        {
            if(panes.Count==0)return 0;
            Vector3 eye=view.transform.position;
            bool ready=false;
            foreach(var pane in panes)
            {
                pane.visible=false;
                // Cached rest point only rejects distant vehicles. Leave enough
                // room for a fully open door, then use the current transform.
                if(pane.mobile){
                    if(!pane.vehicle||!pane.renderer||!pane.vehicle.isActiveAndEnabled||
                       (pane.vehicle.transform.position-eye).sqrMagnitude>10)continue;
                }else if((pane.location-eye).sqrMagnitude>67||!pane.renderer||!pane.renderer.enabled||
                   !pane.renderer.gameObject.activeInHierarchy||!pane.owner||pane.owner.Broken)continue;
                var t=pane.renderer.transform;
                var delta=eye-t.TransformPoint(pane.center);
                float squared=delta.sqrMagnitude;
                if(squared>32||Vector3.Dot(delta,t.TransformDirection(pane.normal))<.045f)continue;
                if(!ready){GeometryUtility.CalculateFrustumPlanes(view,planes);ready=true;}
                var bounds=pane.mobile?new Bounds(eye-delta,Vector3.one*(.291f*pane.vehicle.SizeFactor)):pane.renderer.bounds;
                if(!GeometryUtility.TestPlanesAABB(planes,bounds))continue;
                if(pane.mobile&&player&&pane.vehicle==player.Car)squared=0;
                pane.visible=true;
                pane.range=squared;
            }
            int count=0;
            foreach(var slot in road)
            {
                if(slot.pane!=null&&!slot.pane.visible)slot.Release();
                if(slot.pane!=null)count++;
            }
            if(!ready)return 0;
            // When three parked mirrors are already visible, give a newly
            // visible, much closer surface a slot without thrashing at ties.
            if(count==road.Length){
                var far=road[0];
                foreach(var s in road)if(s.pane.range>far.pane.range)far=s;
                foreach(var p in panes){
                    if(!p.visible||p.range>=far.pane.range*.78f)continue;
                    bool held=false;
                    foreach(var s in road)if(s.pane==p){held=true;break;}
                    if(held)continue;
                    far.Release();count--;break;
                }
            }
            // A finite pool, no recursive renders. While driving, submit at
            // most one update per frame. Do not block gameplay to repaint all
            // three panes at once as the player steps up to a parked car.
            float now=Time.unscaledTime;
            for(int i=0;i<(review?road.Length:1);i++){
                RoadImage next=null;
                RoadPane candidate=null;
                if(count<road.Length){
                    foreach(var pane in panes){
                        if(!pane.visible||(candidate!=null&&candidate.range<=pane.range))continue;
                        bool occupied=false;
                        foreach(var slot in road)if(slot.pane==pane){occupied=true;break;}
                        if(!occupied)candidate=pane;
                    }
                    if(candidate!=null)foreach(var slot in road)if(slot.pane==null){next=slot;break;}
                }
                if(next==null){
                    foreach(var slot in road){
                        var p=slot.pane;
                        if(p==null||slot.captured>=now)continue;
                        if(!review&&now-slot.captured<(p.mobile?.083f:p.range>4?.16f:.054f)*FieldDisplay.GlassDelay)continue;
                        if(next==null||slot.captured<next.captured)next=slot;
                    }
                    if(next==null)break;
                    candidate=next.pane;
                }
                if(!CaptureRoad(view,next,candidate))break;
                if(next.pane==null){
                    candidate.renderer.GetPropertyBlock(next.prior);
                    next.pane=candidate;
                    count++;
                }
                var c=candidate.center;
                candidate.renderer.GetPropertyBlock(block);
                block.SetFloat("_Kind",83);
                block.SetVector("_MirrorCenter",new Vector4(c.x,c.y,c.z,candidate.mobile?1:2));
                block.SetVector("_PaneSize",new Vector4(candidate.half.x,candidate.half.y,candidate.normal.x,candidate.normal.y));
                block.SetTexture("_SuiteReflection",next.target);
                candidate.renderer.SetPropertyBlock(block);
                if(candidate.mobile)candidate.renderer.enabled=true;
                next.captured=now;
            }
            return count;
        }

        bool CaptureRoad(Camera view,RoadImage slot,RoadPane pane)
        {
            PrepareLens();
            int size=FieldDisplay.PaneSize;
            if(slot.target&&slot.target.width!=size*8){slot.target.Release();Destroy(slot.target);slot.target=null;}
            if(!slot.target){
                slot.target=new RenderTexture(size*8,Mathf.RoundToInt(size*5.4f),16,RenderTextureFormat.ARGB32);
                slot.target.Create();
            }
            var t=pane.renderer.transform;
            Vector3 center=t.TransformPoint(pane.center);
            Vector3 normal=t.TransformDirection(pane.normal).normalized;
            Vector3 right=Vector3.Cross(t.up,normal).normalized,up=Vector3.Cross(normal,right);
            Vector3 eye=view.transform.position;
            Vector3 off=eye-center;
            float distance=Vector3.Dot(off,normal);
            float x=-Vector3.Dot(off,right),y=-Vector3.Dot(off,up);
            float hx=t.TransformVector(Vector3.right*pane.half.x).magnitude;
            float hy=t.TransformVector(Vector3.up*pane.half.y).magnitude;
            float near=distance+.009f,k=near/distance;
            reflection.CopyFrom(view);
            reflection.enabled=false;
            reflection.targetTexture=null;
            reflection.rect=new Rect(0,0,1,1);
            reflection.useOcclusionCulling=false;
            reflection.transform.SetPositionAndRotation(eye-2*normal*distance,Quaternion.LookRotation(normal,up));
            reflection.nearClipPlane=near;
            reflection.farClipPlane=48;
            reflection.projectionMatrix=Matrix4x4.Frustum((x-hx)*k,(x+hx)*k,(y-hy)*k,(y+hy)*k,near,48);
            bool visible=pane.renderer.forceRenderingOff;
            pane.renderer.forceRenderingOff=true;
            try{return DrawLens(view,slot.target);}
            finally{if(pane.renderer)pane.renderer.forceRenderingOff=visible;}
        }
    }
}
