using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        // Only the stock and eyepiece omitted for first-person clearance.
        // Keep ammunition, hidden variants and magazine state untouched.
        internal void RevealReflection(List<MeshRenderer> restored)
        {
            void Reveal(MeshRenderer part)
            {
                if(!part||part.enabled||!part.gameObject.activeInHierarchy)return;
                part.enabled=true;
                restored.Add(part);
            }
            Reveal(shoulderLoop);
            Reveal(macBrace);
            Reveal(macBraceLining);
            if(Spas)Reveal(stockDetail);
            if(Scoped){Reveal(scannedScope);Reveal(scopeBody);}
        }
    }

    // One off-axis camera shared by all rooms. Only the nearest visible glass
    // receives the texture, so adjacent rooms cannot display another suite.
    [DefaultExecutionOrder(900)]
    internal sealed partial class ValleyGuestMirror : MonoBehaviour
    {
        readonly List<(MeshRenderer surface, Vector3 center)> rooms = new();
        readonly List<MeshRenderer> basins=new();
        // Suites are immobile. Reject distant rooms before crossing into
        // Unity for component and transform queries on every player frame.
        readonly List<Vector3> vanityCenters=new(24), basinCenters=new(24);
        Mesh glass,basinFrame;
        const float BasinTilt=11f;
        bool rectangular;
        readonly Plane[] planes = new Plane[6];
        readonly List<Renderer> viewOnly = new();
        readonly List<Renderer> sleeveRenderers = new(16);
        readonly List<MeshRenderer> reflectedParts=new(4);
        readonly RenderPipeline.StandardRequest mirrorPass=new();
        bool reviewingSurface;
        Camera reflection;
        ValleyPlayer player;
        MeshRenderer active;
        RenderTexture image;
        MaterialPropertyBlock block;
        readonly MaterialPropertyBlock roomFinish=new();
        float nextFrame;
        Vector3 previousEye;
        internal void Register(GameObject unit, float width)
        {
            var suite=unit.GetComponent<MeshRenderer>();
            Vector3 vanity=new(width-2.18f,1.24f,-1.639f);
            rooms.Add((suite,vanity));
            vanityCenters.Add(unit.transform.TransformPoint(vanity));
            // The washbasin glass belongs to the far wall, facing the opposite
            // direction to the dressing table. Its centre is measured in suite space.
            if(!glass)glass=Resources.Load<Mesh>("Reflectors");
            if(!glass)return;
            float depth=unit.name.StartsWith("geumseong")?7.4f:7.1f;
            var pane=new GameObject("Basin silver");
            pane.transform.SetParent(unit.transform,false);
            var silver=new Vector3(1.344f,1.318f,-depth+.135f);
            if(!basinFrame)basinFrame=Resources.Load<Mesh>("GuestMirrorFrame");
            if(basinFrame){
                // The original lower edge sits above a standing player's eyes.
                // Pitch the actual pane and off-axis capture together, leaving
                // the independent vanity and the water simulation untouched.
                silver.z+=.019f+.309f*Mathf.Sin(BasinTilt*Mathf.Deg2Rad);
                var casing=new GameObject("Washstand surround");
                casing.transform.SetParent(unit.transform,false);
                casing.transform.localPosition=silver;
                // The flat wall side must be at negative suite Z.
                if(basinFrame.bounds.center.z>0)casing.transform.localScale=new Vector3(1,1,-1);
                casing.AddComponent<MeshFilter>().sharedMesh=basinFrame;
                var trim=casing.AddComponent<MeshRenderer>();
                trim.sharedMaterial=suite.sharedMaterial;
                // FinishTimber is a per-renderer override, not the shared material.
                suite.GetPropertyBlock(roomFinish);
                trim.SetPropertyBlock(roomFinish);
                trim.shadowCastingMode=ShadowCastingMode.Off;
            }
            pane.transform.SetLocalPositionAndRotation(silver,Quaternion.Euler(basinFrame?-BasinTilt:0,180,0));
            pane.AddComponent<MeshFilter>().sharedMesh=glass;
            var front=pane.AddComponent<MeshRenderer>();
            front.sharedMaterial=suite.sharedMaterial;
            front.shadowCastingMode=ShadowCastingMode.Off;
            front.enabled=false;
            basins.Add(front);
            basinCenters.Add(front.transform.position);
        }

        internal bool Locate(Vector3 point,out Transform suite,out float width,out float depth){
            foreach(var entry in rooms){
                if(!entry.surface)continue;
                var room=entry.surface.transform;
                var p=room.InverseTransformPoint(point);
                depth=room.name.StartsWith("geumseong")?7.4f:7.1f;
                if(p.x<0||p.x>1.95f||p.z< -depth||p.z> -depth+2.33f||p.y<-.05f||p.y>1.25f)continue;
                suite=room;width=entry.center.x+2.18f;return true;
            }
            suite=null;width=depth=0;return false;
        }

        internal bool Reflecting(Transform room)=>active&&active.transform==room;

        void LateUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("GuestMirror.LateUpdate");
            if(!player)player=FindAnyObjectByType<ValleyPlayer>();
            if(player && player.view && !player.Paused){
                if(Refresh(player.view)){ReleaseSign();ReleaseRoad();}
                else if(!RefreshSign(player.view))RefreshVehicles(player.view);
            }
        }

        void Clear()
        {
            if(!active)return;
            if(rectangular)active.enabled=false;
            else active.SetPropertyBlock(roomFinish.isEmpty?null:roomFinish);
            active=null;
            rectangular=false;
        }

        // Inspection uses the same projection, visibility and restore path as the suites.
        internal RenderTexture ReviewSurface(Camera view){
            var test=new GameObject("Mirror review plane");
            var surface=test.AddComponent<MeshRenderer>();
            var t=view.transform;
            test.transform.SetPositionAndRotation(t.position+t.forward*1.18f-t.up*.09f,t.rotation);
            rooms.Add((surface,Vector3.zero));
            vanityCenters.Add(test.transform.position);
            reviewingSurface=true;
            try{return Refresh(view,true)&&active==surface?image:null;}
            finally{reviewingSurface=false;Clear();rooms.RemoveAt(rooms.Count-1);vanityCenters.RemoveAt(vanityCenters.Count-1);Destroy(test);}
        }
        internal bool Refresh(Camera view,bool force=false)
        {
            var eye=view.transform.position;
            MeshRenderer choice=null;
            Vector3 center=default;
            float nearest=3.8f*3.8f;
            bool planesReady=false;
            for(int i=0;i<rooms.Count;i++)
            {
                var delta=eye-vanityCenters[i];
                if(delta.sqrMagnitude>=nearest)continue;
                var room=rooms[i];
                if(!room.surface||!room.surface.gameObject.activeInHierarchy)continue;
                var t=room.surface.transform;
                if(Vector3.Dot(delta,t.forward)>-.18f)continue;
                if(!planesReady){GeometryUtility.CalculateFrustumPlanes(view,planes);planesReady=true;}
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(eye-delta,Vector3.one*.92f)))continue;
                choice=room.surface;
                center=room.center;
                nearest=delta.sqrMagnitude;
            }
            bool bath=false;
            for(int i=0;i<basins.Count;i++){
                var delta=eye-basinCenters[i];
                if(delta.sqrMagnitude>=nearest)continue;
                var surface=basins[i];
                if(!surface||!surface.gameObject.activeInHierarchy)continue;
                var t=surface.transform;
                if(Vector3.Dot(delta,t.forward)>-.095f)continue;
                var p=t.InverseTransformPoint(eye);
                if(p.x<-.61f||p.x>1.35f||p.z< -2.23f||Mathf.Abs(p.y)>1.33f)continue;
                if(!planesReady){GeometryUtility.CalculateFrustumPlanes(view,planes);planesReady=true;}
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(t.position,Vector3.one*.66f)))continue;
                choice=surface;center=Vector3.zero;nearest=delta.sqrMagnitude;bath=true;
            }
            bool lift=false;
            if(!reviewingSurface&&ValleyQuarter.Live){
                var cabin=ValleyLift.Reflector(view,planes);
                if(cabin){choice=cabin;center=Vector3.zero;bath=lift=true;}
            }
            if(choice!=active)Clear();
            if(!choice)return false;
            if(!force && active && (Time.unscaledTime<nextFrame))return true;
            PrepareLens();
            int size=FieldDisplay.MirrorSize;
            if(image&&image.width!=12*size){image.Release();Destroy(image);image=null;}
            if(!image){
                image=new RenderTexture(12*size,Mathf.RoundToInt(size*44f/3),24,RenderTextureFormat.ARGB32);
                image.Create();
            }
            var frame=choice.transform;
            var local=frame.InverseTransformPoint(eye)-center;
            float distance=-local.z;
            local.z=distance;
            reflection.CopyFrom(view);
            reflection.enabled=false;
            reflection.targetTexture=null;
            reflection.rect=new Rect(0,0,1,1);
            reflection.useOcclusionCulling=false;
            reflection.transform.SetPositionAndRotation(frame.TransformPoint(center+local),
                Quaternion.LookRotation(-frame.forward,frame.up));
            float near=distance+.018f;
            float k=near/distance;
            reflection.nearClipPlane=near;
            reflection.farClipPlane=26;
            float hx=lift?ValleyLift.MirrorHalfWidth:bath?.304f:.367f;
            float hy=lift?ValleyLift.MirrorHalfHeight:bath?.309f:.452f;
            reflection.projectionMatrix=Matrix4x4.Frustum((local.x-hx)*k,(local.x+hx)*k,
                (-local.y-hy)*k,(-local.y+hy)*k,near,26);
            // Disable sampling during the pass, including the previous frame.
            Clear();
            if(!DrawLens(view,image))return false;
            active=choice;
            rectangular=bath;
            if(bath)active.enabled=true;
            else active.GetPropertyBlock(roomFinish);
            active.GetPropertyBlock(block);
            block.SetFloat("_Kind",83);
            block.SetVector("_MirrorCenter",new Vector4(center.x,center.y,center.z,lift?2:bath?1:0));
            if(lift)block.SetVector("_PaneSize",new Vector4(-hx,hy,0,0));
            block.SetTexture("_SuiteReflection",image);
            active.SetPropertyBlock(block);
            nextFrame=Time.unscaledTime+((previousEye-eye).sqrMagnitude<.00001f?.067f:.042f)*FieldDisplay.GlassDelay;
            previousEye=eye;
            return true;
        }

        void PrepareLens()
        {
            if(!reflection)
            {
                reflection=new GameObject("Guest mirror camera").AddComponent<Camera>();
                reflection.transform.SetParent(transform,false);
                reflection.enabled=false;
                block=new MaterialPropertyBlock();
            }
        }

        // SceneBuilder parents view sleeves alongside the camera, not below it.
        // Keep shared hand bones visible and suppress only the view-only meshes.
        void SuppressSleeve(Transform sleeve){
            if(!sleeve||!sleeve.gameObject.activeInHierarchy)return;
            sleeve.GetComponentsInChildren<Renderer>(false,sleeveRenderers);
            foreach(var r in sleeveRenderers){
                if(!r||!r.enabled||r.forceRenderingOff)continue;
                r.forceRenderingOff=true;
                viewOnly.Add(r);
            }
        }
        void SuppressSleeves(ValleyHands.Chain chain){
            if(chain==null)return;
            SuppressSleeve(chain.upper);
            SuppressSleeve(chain.forearm);
            if(chain.viewArm)SuppressSleeve(chain.viewArm.transform);
            if(chain.najinArm)SuppressSleeve(chain.najinArm.transform);
        }
        bool DrawLens(Camera view,RenderTexture destination)
        {
            if(mirrorPass.destination)return false;
            mirrorPass.destination=destination;
            try{return SubmitLens(view);}
            finally{mirrorPass.destination=null;}
        }
        bool SubmitLens(Camera view)
        {
            if(!RenderPipeline.SupportsRenderRequest(reflection,mirrorPass))return false;
            // Keep the visible equipment and both articulated hands in the reflection.
            // Hide only camera helpers and the replacement first-person arm sleeves.
            var localView=player&&player.view?player.view:view;
            localView.GetComponentsInChildren<Renderer>(false,viewOnly);
            var equipment=player&&player.Equipment!=null?player.Equipment.PresentationRoot:null;
            var melee=player&&player.melee!=null?player.melee.root:null;
            var avatar=player?player.GetComponent<ValleyNajin>():null;
            // The free hand can live under the camera even in the shared body pose.
            var hands=avatar?player.hands:null;
            bool SharedHand(Transform t,ValleyHands.Chain hand)=>
                hand!=null && hand.frame && t.IsChildOf(hand.frame);
            int changed=avatar?avatar.ShowMirrorParts():0;
            var wireCheck=reviewingSurface&&player&&player.Equipment?.Selected==10?player.Equipment.eagle:null;
            bool wireBefore=wireCheck?.WireShown??false;
            try
            {
                for(int i=0;i<viewOnly.Count;i++)
                {
                    var t=viewOnly[i].transform;
                    if(viewOnly[i].forceRenderingOff || (equipment&&t.IsChildOf(equipment)) ||
                        (melee&&t.IsChildOf(melee)) || hands &&
                        (SharedHand(t,hands.CurrentLeft)||SharedHand(t,hands.CurrentRight)))viewOnly[i]=null;
                    else viewOnly[i].forceRenderingOff=true;
                }
                if(hands&&avatar.BodyVisible){
                    int before=viewOnly.Count;
                    SuppressSleeves(hands.left);
                    SuppressSleeves(hands.right);
                    SuppressSleeves(hands.femaleLeft);
                    SuppressSleeves(hands.femaleRight);
                    if(reviewingSurface)Debug.Log($"MIRROR role={FieldUniform.Role} viewSleeves={viewOnly.Count-before} restoredParts={changed}");
                }
                if(player&&player.Equipment!=null&&player.Equipment.Selected is >=6 and <=29 or >=35 and <=ValleyEagle.LastField)
                    player.Equipment.eagle?.RevealReflection(reflectedParts);
                if(reviewingSurface&&player&&player.Equipment!=null)Debug.Log($"MIRROR GEAR slot={player.Equipment.Selected} parts={reflectedParts.Count}");
                if(wireCheck!=null)Debug.Log($"WIRE-MIRROR reflected={wireCheck.CheckWireStock(true)}");
                using var cost=new FieldTrace.Measurement("Mirror.Submit");
                RenderPipeline.SubmitRenderRequest(reflection,mirrorPass);
            }
            finally
            {
                foreach(var part in reflectedParts)if(part)part.enabled=false;
                reflectedParts.Clear();
                if(wireCheck!=null)Debug.Log($"WIRE-MIRROR restored={wireCheck.CheckWireStock(wireBefore)} before={wireBefore}");
                foreach(var item in viewOnly)if(item)item.forceRenderingOff=false;
                if(avatar)avatar.RestoreMirrorParts(changed);
            }
            return true;
        }

        void OnDisable(){Clear();ReleaseRoad();RemoveSign();}
        void OnDestroy()
        {
            RemoveSign();
            foreach(var slot in road)if(slot.target){slot.target.Release();Destroy(slot.target);}
            if(image){image.Release();Destroy(image);}
            if(reflection)Destroy(reflection.gameObject);
        }
    }
}
