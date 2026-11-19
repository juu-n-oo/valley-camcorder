using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder.Editor
{
    public static class SonataReferenceCapture
    {
        [Serializable] sealed class Catalog { public Shot[] views; }
        [Serializable] sealed class MountCatalog { public Mount[] props; }
        [Serializable] sealed class Mount { public int id,parent; public bool mounted; }
        [Serializable] sealed class Shot
        {
            public int reference;
            public string label;
            public float[] eye,target;
            public float lens,shiftX,roll,orthographicSize;
            public string[] open;
        }
        sealed class Part
        {
            public Transform node;
            public ValleyManifest.Part recipe;
            public Quaternion rotation;
            public Vector3 position;
        }
        static readonly Dictionary<int,(Mesh mesh,int style)> meshes=new();
        static readonly Dictionary<int,Material> materials=new();
        static readonly Dictionary<int,Part> parts=new();
        static readonly Dictionary<string,Part> openings=new();
        static Shot[] views;
        static Camera camera;
        static RenderTexture target;
        static Texture2D pixels;
        static GameObject wall;
        static string folder,repository;
        static int frame,warmup,phase;
        static bool orbit;

        public static void Orbit(){ orbit=true;Run(); }

        public static void Run()
        {
            try
            {
                repository=Path.GetFullPath(Path.Combine(Application.dataPath,"../.."));
                folder=Path.Combine(repository,"tmp/sonata-correction",orbit?"native-orbit":"native-photos");
                Directory.CreateDirectory(folder);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var map=JsonUtility.FromJson<ValleyManifest>(File.ReadAllText("Assets/Valley/Source/World.json"));
                foreach(var file in Directory.EnumerateFiles("Assets/Valley/Source/Meshes","*.valleymesh").OrderBy(x=>x))
                    foreach(var mesh in AssetDatabase.LoadAllAssetsAtPath(file.Replace('\\','/')).OfType<Mesh>())
                    {
                        var fields=mesh.name.Split('-');
                        meshes[int.Parse(fields[1])]=(mesh,int.Parse(fields[2]));
                    }
                foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/Valley/Generated"}))
                {
                    var path=AssetDatabase.GUIDToAssetPath(guid);
                    var label=Path.GetFileNameWithoutExtension(path);
                    if(!label.StartsWith("Surface "))continue;
                    if(int.TryParse(label.Substring(8,2),out int style))
                        materials[style]=AssetDatabase.LoadAssetAtPath<Material>(path);
                }
                var body=map.objects.Where(x=>x.kind=="carBody" && x.meshes.Any(id=>meshes[id].style==39))
                    .OrderBy(x=>x.meshes.Where(id=>meshes[id].style==39)
                        .Average(id=>meshes[id].mesh.colors.Average(c=>c.grayscale))).First();
                var root=new GameObject("EF Sonata reference inspection").transform;
                Transform bodyTransform=null;
                var selected=new HashSet<int>(Enumerable.Range(0,map.objects.Length).Where(i=>map.objects[i].car==body.car));
                var mounts=JsonUtility.FromJson<MountCatalog>(File.ReadAllText("Assets/Valley/Resources/ValleyMap/Fixtures.json"));
                bool changed;
                do
                {
                    changed=false;
                    foreach(var mount in mounts.props)
                        if(mount.mounted && selected.Contains(mount.parent) && selected.Add(mount.id))
                        {map.objects[mount.id].parent=mount.parent;changed=true;}
                }while(changed);
                for(int i=0;i<map.objects.Length;i++)
                {
                    var recipe=map.objects[i];
                    if(!selected.Contains(i))continue;
                    var node=new GameObject(recipe.label).transform;
                    node.SetParent(root,false);
                    ValleyManifest.ApplyMatrix(node,recipe.closed?.Length==16?recipe.closed:recipe.matrix);
                    if(ReferenceEquals(recipe,body))bodyTransform=node;
                    parts[i]=new Part{node=node,recipe=recipe};
                    foreach(var id in recipe.meshes)
                    {
                        var source=meshes[id];
                        var go=new GameObject("Part "+id);
                        go.transform.SetParent(node,false);
                        go.AddComponent<MeshFilter>().sharedMesh=source.mesh;
                        var renderer=go.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial=materials[source.style];
                        if(source.style is 6 or 24 or 32 or 41 or 48)renderer.shadowCastingMode=ShadowCastingMode.Off;
                    }
                }
                foreach(var part in parts.Values)
                    if(parts.TryGetValue(part.recipe.parent,out var parent))
                        part.node.SetParent(parent.node,true);
                var origin=bodyTransform.position;
                root.rotation=Quaternion.Inverse(bodyTransform.rotation);
                root.position=-(root.rotation*origin);
                var renderers=root.GetComponentsInChildren<Renderer>();
                var bounds=renderers[0].bounds;
                foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                root.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                foreach(var part in parts.Values)
                {
                    part.rotation=part.node.localRotation;part.position=part.node.localPosition;
                    if(part.recipe.kind=="carDoor")
                    {
                        var p=part.node.position;
                        var key=p.z<0?(p.x>0?"driver":"passenger"):(p.x>0?"rear":"rear-right");
                        openings[key]=part;
                    }
                    else if(part.recipe.kind=="carLid")
                        openings[part.recipe.label.Contains("hood")?"hood":"trunk"]=part;
                    else if(part.recipe.label.Contains("glove box"))openings["glove"]=part;
                }
                Debug.Log($"REF_CAR {body.car}, {renderers.Length} meshes, {openings.Count} movable groups");
                views=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(repository,"blender/sonata-inspection.json"))).views;

                var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name="Neutral inspection floor";floor.transform.localScale=new Vector3(100,1,100);
                floor.transform.position=new Vector3(0,-.008f,0);
                var floorMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                floorMaterial.SetColor("_BaseColor",new Color(.20f,.23f,.26f,1));
                floorMaterial.SetFloat("_Smoothness",.25f);
                floor.GetComponent<Renderer>().sharedMaterial=floorMaterial;
                wall=GameObject.CreatePrimitive(PrimitiveType.Quad);
                wall.name="Daylight wall outside cabin";
                wall.transform.position=new Vector3(0,1.8f,-3.4f);
                wall.transform.localScale=new Vector3(14,7,1);
                var wallMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                wallMaterial.SetColor("_BaseColor",new Color(.93f,.91f,.84f));
                wallMaterial.SetFloat("_Cull",0);
                wall.GetComponent<Renderer>().sharedMaterial=wallMaterial;
                wall.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                wall.SetActive(false);
                RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Trilight;
                RenderSettings.ambientSkyColor=new Color(.52f,.55f,.59f);
                RenderSettings.ambientEquatorColor=new Color(.32f,.34f,.36f);
                RenderSettings.ambientGroundColor=new Color(.15f,.15f,.15f);
                RenderSettings.ambientIntensity=1;
                var sky=new Material(Shader.Find("Skybox/Procedural"));
                sky.SetColor("_SkyTint",new Color(.43f,.48f,.55f));
                sky.SetColor("_GroundColor",new Color(.26f,.28f,.31f));sky.SetFloat("_Exposure",1);
                RenderSettings.skybox=sky;RenderSettings.defaultReflectionMode=DefaultReflectionMode.Skybox;
                RenderSettings.reflectionIntensity=.9f;
                Light("Soft key",new Vector3(42,-35,0),1.25f,new Color(1,.96f,.91f),true);
                Light("Soft fill",new Vector3(55,140,0),.60f,new Color(.79f,.88f,1),false);
                Light("Soft rim",new Vector3(15,-160,0),.45f,new Color(1,.99f,.97f),false);
                camera=new GameObject("Photograph inspection camera").AddComponent<Camera>();
                camera.nearClipPlane=.006f;camera.farClipPlane=500;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.37f,.41f,.45f);
                camera.allowHDR=true;camera.allowMSAA=true;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
                int width=2560,height=orbit?1440:1706;
                camera.aspect=(float)width/height;
                target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                target.antiAliasing=4;target.Create();
                pixels=new Texture2D(width,height,TextureFormat.RGB24,false);
                DynamicGI.UpdateEnvironment();
                EditorApplication.update+=Tick;EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }

        static void Light(string name,Vector3 angles,float intensity,Color color,bool shadows)
        {
            var light=new GameObject(name).AddComponent<UnityEngine.Light>();
            light.type=LightType.Directional;light.intensity=intensity;light.color=color;
            light.transform.rotation=Quaternion.Euler(angles);
            light.shadows=shadows?LightShadows.Soft:LightShadows.None;
            light.shadowStrength=.65f;light.shadowBias=.02f;
        }

        static void Pose(Shot shot)
        {
            foreach(var part in parts.Values)
            {part.node.localRotation=part.rotation;part.node.localPosition=part.position;}
            foreach(var key in shot.open??Array.Empty<string>())
            {
                var part=openings[key];
                float pitch=-part.recipe.pitch*Mathf.Rad2Deg;
                if(key=="hood" && shot.reference==24)pitch=1.23f*Mathf.Rad2Deg;
                if(key=="trunk" && shot.reference==23)pitch=-1.60f*Mathf.Rad2Deg;
                part.node.localRotation=part.rotation*Quaternion.Euler(pitch,-part.recipe.swing*Mathf.Rad2Deg,0);
            }
            wall.SetActive(shot.reference>=4 && shot.reference<=22);
            camera.orthographic=shot.orthographicSize>0;
            camera.usePhysicalProperties=!camera.orthographic;
            if(camera.orthographic)camera.orthographicSize=shot.orthographicSize;
            else
            {
                camera.sensorSize=new Vector2(36,24);camera.gateFit=Camera.GateFitMode.Horizontal;
                camera.focalLength=shot.lens;camera.lensShift=new Vector2(shot.shiftX,0);
            }
            camera.transform.position=ValleyManifest.Point(shot.eye);
            camera.transform.LookAt(ValleyManifest.Point(shot.target));
            if(shot.roll!=0)camera.transform.Rotate(0,0,-shot.roll*Mathf.Rad2Deg,Space.Self);
        }

        static void Tick()
        {
            try
            {
                EditorApplication.QueuePlayerLoopUpdate();
                if(warmup++<16)return;
                if(orbit)
                {
                    float p=frame/359f,ramp=.075f;
                    float distance=p<ramp?p*p/(2*ramp):p>1-ramp?1-ramp-(1-p)*(1-p)/(2*ramp):p-ramp/2;
                    float angle=-2.236f+Mathf.PI*2*distance/(1-ramp);
                    camera.usePhysicalProperties=false;camera.fieldOfView=35;
                    camera.lensShift=Vector2.zero;
                    camera.transform.position=new Vector3(Mathf.Cos(angle)*5.8f,2.25f,Mathf.Sin(angle)*5.8f);
                    camera.transform.LookAt(new Vector3(0,.72f,0));
                }
                else if(phase++==0){Pose(views[frame]);return;}
                var request=new RenderPipeline.StandardRequest{destination=target};
                RenderPipeline.SubmitRenderRequest(camera,request);
                var previous=RenderTexture.active;RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();
                RenderTexture.active=previous;
                var name=orbit?$"frame-{frame+1:0000}.png":$"photo-{views[frame].reference:00}.png";
                File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());
                phase=0;frame++;
                if(!orbit || frame%12==0)
                {
                    File.WriteAllText(Path.Combine(folder,"progress.txt"),$"{frame}/{(orbit?360:views.Length)}");
                    Debug.Log($"REF_FRAME {name}");
                }
                if(frame>=(orbit?360:views.Length))
                {
                    File.WriteAllText(Path.Combine(folder,"COMPLETE.txt"),$"PASS {frame} frames using current game geometry");
                    EditorApplication.update-=Tick;target.Release();
                    Debug.Log("REF_COMPLETE");EditorApplication.Exit(0);
                }
            }
            catch(Exception ex)
            {EditorApplication.update-=Tick;Debug.LogException(ex);EditorApplication.Exit(1);}
        }
    }
}
