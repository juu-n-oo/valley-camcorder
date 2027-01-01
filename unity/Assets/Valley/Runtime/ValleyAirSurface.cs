using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ValleyCamcorder
{
    internal enum AirPart { Envelope, Hull, Turret, Camera }

    // Only physical parts receive this tag. Render hierarchies including
    // the moving viewfinder and flame never provide a second hit surface.
    internal sealed class ValleyAirSurface : MonoBehaviour
    {
        internal ValleyStrategicView.Airship ship;
        internal AirPart part;
        internal static bool Find(Collider c,out ValleyAirSurface surface){
            surface=null;
            return c&&c.TryGetComponent(out surface)&&surface.ship!=null&&!surface.ship.gone;
        }
    }

    // All display meshes, including the two LODs, come from the same
    // Blender workshop. The pivot definitions here are in deck metres.
    internal static class ValleyAirKit
    {
        static readonly Mesh[] pieces=new Mesh[57];
        static Material material,plume;
        internal static bool Load(){
            if(material&&plume&&pieces[0]&&pieces[56])return true;
            var shader=Resources.Load<Shader>("Regatta/Canvas");
            if(!shader||!shader.isSupported){Debug.LogError("AIRSHIP missing canvas shader");return false;}
            foreach(var mesh in Resources.LoadAll<Mesh>("Regatta/Viking")){
                var bits=mesh.name.Split('-');
                if(bits.Length==3&&int.TryParse(bits[1],out int index)&&(uint)index<pieces.Length)pieces[index]=mesh;
            }
            for(int i=0;i<pieces.Length;i++){
                if(i>12&&i<20||i==22||i>31&&i<40||i>43&&i<50)continue;
                if(!pieces[i]){Debug.LogError("AIRSHIP missing part "+i);return false;}
            }
            if(!material)material=new Material(shader){name="Regatta / fabric, wood, bronze",enableInstancing=false,hideFlags=HideFlags.DontSave};
            if(!plume){
                plume=new Material(material){name="Regatta / pilot flame",renderQueue=(int)RenderQueue.Transparent};
                plume.SetOverrideTag("RenderType","Transparent");
                plume.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
                plume.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                plume.SetInt("_ZWrite",0);
            }
            return true;
        }
        internal static Mesh Piece(int id)=>pieces[id];
        internal static Transform Node(Transform parent,string name,Vector3 at){
            var tr=new GameObject(name).transform;
            tr.SetParent(parent,false);tr.localPosition=at;
            return tr;
        }
        internal static MeshFilter Show(Transform parent,string name,int id,Vector3 at=default){
            var child=Node(parent,name,at);
            var mesh=child.gameObject.AddComponent<MeshFilter>();mesh.sharedMesh=pieces[id];
            var render=child.gameObject.AddComponent<MeshRenderer>();
            render.sharedMaterial=id==12?plume:material;
            render.lightProbeUsage=LightProbeUsage.Off;
            render.reflectionProbeUsage=ReflectionProbeUsage.Off;
            render.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            if(id==12||id>=54)render.shadowCastingMode=ShadowCastingMode.Off;
            return mesh;
        }
    }

    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class Airship
        {
            internal static readonly Vector3 Pocket=new(0,-.81f,8.842f);
            internal static readonly Vector3 Nozzle=new(0,5.671f,0);
            internal static readonly Vector3 Socket=new(0,-3.566f,0);
            internal static readonly Vector3 Breech=Socket-Vector3.up*.485f;
            internal const float FanX=4.207f,FanY=1.873f;
            readonly List<(int id,MeshFilter filter,MeshRenderer render)> parts=new();
            readonly MaterialPropertyBlock coat=new();
            readonly Transform[] fans=new Transform[2],rotors=new Transform[2];
            internal readonly List<Collider> skin=new();
            internal readonly Transform root;
            internal readonly ValleyStrategicView field;
            internal readonly int team;
            internal readonly bool toto;
            internal readonly string name;
            internal readonly int buyer;
            internal Transform ball,camera,barrel,burner,fire,head,stays,chair;
            internal bool gone;
            bool distant;
            float nextFinish,turnLeft,turnRight,rotorTime,throttle;
            internal Vector3 At=>root.position;
            internal Vector3 Point(Vector3 local)=>root.TransformPoint(local);
            internal Vector3 Local(Vector3 world)=>root.InverseTransformPoint(world);
            internal Vector3 Bow=>root.forward;
            internal Vector3 Starboard=>root.right;
            internal Vector3 Eye=>camera.position+camera.forward*.526f;
            internal Vector3 Muzzle=>barrel.position+barrel.forward*2.922f;
            internal string Code=>toto?"TOTO":"BANDALI";
            internal Airship(ValleyStrategicView owner,int side,int operatorIndex,bool rabbit,Vector3 position,float heading){
                field=owner;team=side;toto=rabbit;buyer=operatorIndex;
                name=toto?"토토 열기구 비행선":"반달이 열기구 비행선";
                root=ValleyAirKit.Node(null,name,position);
                root.rotation=Quaternion.Euler(0,heading,0);
                var body=root.gameObject.AddComponent<Rigidbody>();
                body.isKinematic=true;body.useGravity=false;body.mass=3200;
                body.interpolation=RigidbodyInterpolation.None;
                body.collisionDetectionMode=CollisionDetectionMode.Discrete;
                // A single collider per physical surface. In particular, no
                // solid box spanning the stairs, throat or railing apertures.
                Paint(root,0,"Gilt gunwales");
                Paint(root,1,"Deck, stairwells & gallery");
                chair=Paint(root,2,"Console");
                head=Paint(root,toto?4:3,"Envelope");
                stays=Paint(root,5,"Standing rigging");
                burner=Paint(root,6,"Burner");
                fire=Paint(burner,12,"Burner flame",Nozzle);
                camera=Paint(root,9,"Camcorder",Pocket);
                ball=Paint(root,10,"Cradle",Socket);
                barrel=Paint(root,11,"Ball gun",Breech);
                MeshHit(root,40,AirPart.Hull);
                MeshHit(root,42,AirPart.Hull);
                MeshHit(root,43,AirPart.Hull);
                MeshHit(root,41,AirPart.Hull);
                MeshHit(head,toto?24:23,AirPart.Envelope);
                MeshHit(burner,26,AirPart.Hull);
                MeshHit(chair,2,AirPart.Hull);
                MeshHit(ball,30,AirPart.Turret);
                MeshHit(barrel,31,AirPart.Turret);
                // The gimbal housing can block a shot. Only the glass itself
                // cuts the signal; its centre rotates with the actual lens.
                Shape<SphereCollider>(camera,new Vector3(0,0,-.061f),AirPart.Hull).radius=.347f;
                var optic=Shape<SphereCollider>(camera,Vector3.forward*.298f,AirPart.Camera);
                optic.radius=.209f;
                for(int i=0;i<2;i++){
                    var p=new Vector3(i==0?-FanX:FanX,FanY,0);
                    var fan=fans[i]=Paint(root,7,i==0?"Port fan":"Starboard fan",p);
                    rotors[i]=Paint(fan,8,"Impeller");
                    // Shot surface of the spinning rotor and its wire cage.
                    MeshHit(fan,7,AirPart.Hull);
                    MeshHit(rotors[i],28,AirPart.Hull);
                }
                barrel.localRotation=Quaternion.Euler(19,0,0);
                camera.localRotation=Quaternion.Euler(17,0,0);
                fire.localScale=Vector3.zero;
            }
            Transform Paint(Transform on,int id,string label,Vector3 at=default){
                var part=ValleyAirKit.Show(on,label,id,at);
                parts.Add((id,part,part.GetComponent<MeshRenderer>()));
                return part.transform;
            }
            T Shape<T>(Transform on,Vector3 at,AirPart part) where T:Collider{
                var node=ValleyAirKit.Node(on,"Air / "+part,at);
                var link=node.gameObject.AddComponent<ValleyAirSurface>();
                link.ship=this;link.part=part;
                var hit=node.gameObject.AddComponent<T>();
                skin.Add(hit);
                return hit;
            }
            void MeshHit(Transform on,int id,AirPart part){
                var collider=Shape<MeshCollider>(on,default,part);
                collider.sharedMesh=ValleyAirKit.Piece(id);
            }
            void ShowMachinery(float dt,float forward,float turn,float burnerPower,float stress,float shellHealth,float balloonHealth,bool signal){
                var viewer=field.player.view;
                Vector3 eye=field.strategic&&field.strategic.enabled?field.strategic.transform.position:viewer.transform.position;
                float range=(eye-At).sqrMagnitude;
                bool far=range>(distant?68*68:83*83);
                if(distant!=far){
                    distant=far;
                    foreach(var part in parts){
                        if(part.id==2){part.render.enabled=!far;continue;}
                        if(part.id==12)continue;
                        part.filter.sharedMesh=ValleyAirKit.Piece(part.id+(far?20:0));
                    }
                }
                float now=field.roundTime;
                throttle=Mathf.MoveTowards(throttle,burnerPower,dt*4);
                float yaw=Mathf.Sin(now*3.91f)*stress;
                head.localRotation=Quaternion.Euler(yaw*.57f,0,Mathf.Sin(now*1.89f)*(.18f+stress*.9f));
                stays.localRotation=Quaternion.Slerp(Quaternion.identity,head.localRotation,.66f);
                head.localScale=new Vector3(1,1-Mathf.Min(.123f,(1-balloonHealth)*.127f),1);
                head.localPosition=Vector3.up*(8.16f*(1-head.localScale.y));
                burner.localRotation=Quaternion.Euler(.48f*yaw,0,Mathf.Sin(now*3)*(.093f+stress*.62f));
                fire.localScale=new Vector3(.57f+.54f*throttle,.125f+throttle*1.044f,.61f+.42f*throttle);
                bool light=throttle>.055f;
                if(fire.gameObject.activeSelf!=light)fire.gameObject.SetActive(light);
                float azimuth=turn*34;
                turnLeft=Mathf.MoveTowardsAngle(turnLeft,azimuth*(turn>0?1:.48f),dt*65);
                turnRight=Mathf.MoveTowardsAngle(turnRight,azimuth*(turn>0?.48f:1),dt*65);
                rotorTime+=dt;
                if(distant&&rotorTime<.061f)return;
                for(int i=0;i<2;i++){
                    float thrust=Mathf.Clamp(forward+(i==0?turn:-turn)*.61f,-1.4f,1.4f);
                    fans[i].localRotation=Quaternion.Euler(0,i==0?turnLeft:turnRight,0);
                    rotors[i].Rotate(0,0,rotorTime*(thrust*1127+174)*(i==0?1:-1));
                }
                rotorTime=0;
                if(now<nextFinish)return;
                nextFinish=now+(far?.38f:.09f);
                coat.SetFloat("_Burn",light?throttle:0);
                coat.SetFloat("_Signal",signal?1:0);
                foreach(var part in parts){
                    if(part.id>6||part.id==5)continue;
                    coat.SetFloat("_Stain",1-(part.id==3||part.id==4?balloonHealth:shellHealth));
                    part.render.SetPropertyBlock(coat);
                }
            }
            internal void ReleaseGeometry(){
                if(!root)return;
                foreach(var c in skin)if(c)c.enabled=false;
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
        }
    }
}
