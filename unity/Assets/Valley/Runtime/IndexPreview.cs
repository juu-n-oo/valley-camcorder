using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed class IndexPreview
    {
        readonly List<Mesh> owned=new();
        internal readonly Transform root;
        internal readonly Camera camera;
        readonly Transform[] bones;
        ValleyNajin.ArmSurfaces armSurfaces;
        readonly bool cycle;
        readonly Transform stand;
        internal readonly RenderTexture image;
        internal IndexPreview(ValleyBicycle bike,ValleyPlayer owner=null,HouseKit vehicle=null,bool parked=false){
            cycle=bike||vehicle!=null;
            stand=new GameObject("INDEX stage").transform;
            if(parked)stand.gameObject.SetActive(false);
            stand.position=new Vector3(0,3200,0);
            root=new GameObject("Turntable").transform;
            root.SetParent(stand,false);
            if(vehicle!=null){
                stand.position+=Vector3.right*(vehicle.scout>0?40:20);
                var car=ValleyHouseArmor.Spawn(owner,stand.position,Vector3.forward,vehicle,null,true);
                car.transform.SetParent(root,false);
                car.transform.localPosition=Vector3.zero;
                var key=new GameObject("Showroom softbox").AddComponent<Light>();
                key.transform.SetParent(stand,false);
                key.transform.localPosition=new(-2,3,3);
                key.type=LightType.Point;key.range=8;key.intensity=12;key.cullingMask=1<<30;
            }else if(cycle){
                foreach(var f in bike.GetComponentsInChildren<MeshFilter>(true)){
                    var source=f.GetComponent<MeshRenderer>();
                    if(!source||!source.enabled||!f.sharedMesh)continue;
                    bool hidden=false;
                    for(var node=f.transform;node!=bike.transform;node=node.parent)
                        if(!node.gameObject.activeSelf){hidden=true;break;}
                    if(hidden)continue;
                    var part=new GameObject(f.name).transform;
                    part.SetParent(root,false);
                    part.localPosition=bike.transform.InverseTransformPoint(f.transform.position);
                    part.localRotation=Quaternion.Inverse(bike.transform.rotation)*f.transform.rotation;
                    // The flattened preview uses bicycle-local positions. Strip the gameplay
                    // rider-fit scale from the mesh too, including nested wheel components.
                    var relative=bike.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    part.localScale=relative.lossyScale;
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;
                    var r=part.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial=source.sharedMaterial&&source.sharedMaterial.shader.name=="Valley/Street enamel"?source.sharedMaterial:ValleyYunmi.Colour;
                    var block=new MaterialPropertyBlock();
                    source.GetPropertyBlock(block);
                    r.SetPropertyBlock(block);
                }
            }else{
                bones=ValleyNajinAssets.Bones(root,ValleyNajinAssets.Data.rig);
                if(!parked){
                    PreparePlayer(true);
                    IndexFit.Dress(root,bones);
                }
            }
            void LightModel(){
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
            var lighting=new MaterialPropertyBlock();
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true)){
                renderer.GetPropertyBlock(lighting);
                bool arm=renderer.transform.parent.name.StartsWith("Najin arm_")||
                    renderer.name=="Sleeveless deltoid"||renderer.name.EndsWith("shoulder skin");
                lighting.SetFloat("_Studio",arm?2:1);
                renderer.SetPropertyBlock(lighting);
                if(renderer.transform.parent.name.StartsWith("Najin shoe_"))
                    for(int part=0;part<2;part++){
                        renderer.GetPropertyBlock(lighting,part);
                        lighting.SetFloat("_Studio",1);
                        renderer.SetPropertyBlock(lighting,part);
                    }
            }
            }
            if(!parked)LightModel();
            lightModel=LightModel;
            camera=new GameObject("INDEX monitor").AddComponent<Camera>();
            camera.transform.SetParent(stand,false);
            camera.transform.localPosition=new(0,cycle?1.03f:.89f,3);
            camera.transform.LookAt(stand.position+Vector3.up*(cycle?.54f:.87f));
            camera.orthographic=true;
            camera.orthographicSize=cycle?.72f:.946f;
            camera.nearClipPlane=.1f;camera.farClipPlane=6;
            camera.cullingMask=1<<30;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color32(41,45,57,255);
            image=new RenderTexture(cycle?840:560,700,24);
            image.useMipMap=true;
            image.autoGenerateMips=true;
            image.filterMode=FilterMode.Trilinear;
            camera.targetTexture=image;
            if(parked){camera.enabled=false;return;}
            if(vehicle!=null){
                camera.transform.localPosition=new(0,1.85f,4);
                camera.transform.LookAt(stand.position+Vector3.up*.68f);
                camera.orthographicSize=1.51f;
                Turn(-54);
            }else Turn(cycle?118:-10);
        }
        int lastChange;
        // Construct a hidden avatar in small pieces while the title or
        // setup screen is idle. Opening its page finishes any remaining
        // pieces immediately. A parked model has no camera or animation cost.
        int nextPart;
        internal void PreparePlayer(bool finish=false){
            if(cycle||armSurfaces!=null)return;
            var parts=ValleyNajinAssets.Data.parts;
            double end=Time.realtimeSinceStartupAsDouble+.0025;
            do{
                int part=nextPart++;
                if(part<parts.Length){
                    string name=parts[part].name;
                    if(name!="hand")ValleyNajinAssets.Part(name,root,bones,owned);
                }else if(part<parts.Length+2){
                    int side=part==parts.Length?-1:1;
                    var hand=ValleyNajinAssets.Hand(root,owned);
                    hand.localPosition=new(.184f*side,.857f,.042f);
                    hand.localRotation=Quaternion.AngleAxis(180,Vector3.up)*Quaternion.Euler(0,0,-90);
                    hand.localScale=new(1,side,1);
                }else{
                    armSurfaces=new ValleyNajin.ArmSurfaces(root,bones,owned);
                    break;
                }
            }while(finish||Time.realtimeSinceStartupAsDouble<end);
        }
        void Refresh(){
            lastChange=Time.frameCount;
            if(camera)camera.enabled=true;
        }
        // A studio pose has no idle animation. Keep the completed render texture
        // on the turntable between changes. Resume immediately after a lost texture.
        internal void Settle(){
            if(!camera||!image)return;
            if(!image.IsCreated()){Refresh();return;}
            if(camera.enabled&&Time.frameCount-lastChange>2)camera.enabled=false;
        }
        float yaw,pitch;
        internal Vector2 Angles=>new(yaw,pitch);
        internal void SetAngles(Vector2 angles)=>Turn(angles.x-yaw,angles.y-pitch);
        internal void Turn(float delta,float tilt=0){
        Refresh();
            yaw=Mathf.Repeat(yaw+delta,360);
            pitch=Mathf.Clamp(pitch+tilt,-80,80);
            var pivot=Vector3.up*(cycle?.54f:.87f);
            root.localRotation=Quaternion.AngleAxis(pitch,Vector3.right)*Quaternion.AngleAxis(yaw,Vector3.up);
            root.localPosition=pivot-root.localRotation*pivot;
            if(armSurfaces!=null)armSurfaces.Pose(true,bones[0].localPosition,Quaternion.identity);
        }
        readonly System.Action lightModel;
        internal void Dress(){
            var angle=Angles;
            SetAngles(Vector2.zero);
            IndexFit.Dress(root,bones);
            lightModel();
            SetAngles(angle);
        }
        internal void Park(){
            camera.enabled=false;
            stand.gameObject.SetActive(false);
        }
        internal void ReopenPlayer(){
            PreparePlayer(true);
            stand.gameObject.SetActive(true);
            yaw=-10;pitch=0;
            Dress();
        }
        internal void Close(){
            if(camera){
                camera.enabled=false;
                camera.targetTexture=null;
            }
            if(stand)Object.Destroy(stand.gameObject);
            Object.Destroy(image);
            foreach(var mesh in owned)Object.Destroy(mesh);
        }
    }
}
