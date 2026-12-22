using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed class IndexPreview
    {
        readonly List<Mesh> owned=new();
        readonly Transform root;
        readonly Camera camera;
        readonly Transform[] bones;
        readonly bool cycle;
        readonly Transform stand;
        internal readonly RenderTexture image;
        internal IndexPreview(ValleyBicycle bike){
            cycle=bike;
            stand=new GameObject("INDEX stage").transform;
            stand.position=new Vector3(0,3200,0);
            root=new GameObject("Turntable").transform;
            root.SetParent(stand,false);
            if(cycle){
                foreach(var f in bike.GetComponentsInChildren<MeshFilter>()){
                    var source=f.GetComponent<MeshRenderer>();
                    if(!source||!source.enabled||!f.sharedMesh)continue;
                    var part=new GameObject(f.name).transform;
                    part.SetParent(root,false);
                    part.localPosition=bike.transform.InverseTransformPoint(f.transform.position);
                    part.localRotation=Quaternion.Inverse(bike.transform.rotation)*f.transform.rotation;
                    part.localScale=f.transform.lossyScale;
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh=f.sharedMesh;
                    var r=part.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial=ValleyYunmi.Colour;
                    var block=new MaterialPropertyBlock();
                    source.GetPropertyBlock(block);
                    r.SetPropertyBlock(block);
                    if(f.sharedMesh.name.StartsWith("ValleyMesh-5519-")&&IndexFit.Cycle[3]!=0)
                        IndexFit.Tint(r,new Color(3,IndexFit.Cycle[3]==1?1:4,1));
                }
            }else{
                bones=ValleyNajinAssets.Bones(root,ValleyNajinAssets.Data.rig);
                foreach(var part in ValleyNajinAssets.Data.parts)
                    if(part.name!="hand")ValleyNajinAssets.Part(part.name,root,bones,owned);
                foreach(int side in new[]{-1,1}){
                    var hand=ValleyNajinAssets.Hand(root,owned);
                    hand.localPosition=new(.184f*side,.857f,.042f);
                    hand.localRotation=Quaternion.Euler(0,0,-90);
                    hand.localScale=new(1,side,1);
                }
                IndexFit.Dress(root,bones);
            }
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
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
            Turn(cycle?118:-10);
        }
        internal void Turn(float delta)=>root.Rotate(Vector3.up,delta);
        internal void Dress()=>IndexFit.Dress(root,bones);
        internal void Close(){
            camera.enabled=false;
            camera.targetTexture=null;
            Object.Destroy(stand.gameObject);
            Object.Destroy(image);
            foreach(var mesh in owned)Object.Destroy(mesh);
        }
    }
}
