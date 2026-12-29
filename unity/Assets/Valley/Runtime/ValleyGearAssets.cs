using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed class ValleyGearAssets
    {
        [Serializable] public sealed class Mark { public float time; public string sound; }
        [Serializable] public sealed class Clip
        {
            public string name;
            public float duration;
            public int frames;
            public Mark[] marks;
            public float[] samples;

            public Pose At(float time,int channel)
            {
                var frame=duration>0 ? Mathf.Clamp01(time/duration)*(frames-1) : 0;
                var i=(int)frame;
                var stride=samples.Length/frames;
                var a=new Pose(samples,i*stride+channel*Pose.Width);
                if(i==frames-1 || frame==i) return a;
                var b=new Pose(samples,(i+1)*stride+channel*Pose.Width);
                return Pose.Mix(a,b,frame-i);
            }
        }

        public readonly struct Pose
        {
            public const int Width=10;
            public readonly Vector3 at;
            public readonly Quaternion turn;
            public readonly float scale;
            public Pose(float[] data,int index=0) : this(new Vector3(data[index],data[index+1],data[index+2]),
                Quaternion.LookRotation(new Vector3(data[index+3],data[index+4],data[index+5]),
                    new Vector3(data[index+6],data[index+7],data[index+8])),data[index+9]) {}
            public Pose(Vector3 at,Quaternion turn,float scale=1)
            {
                this.at=at;
                this.turn=turn;
                this.scale=scale;
            }
            public static Pose Mix(Pose a,Pose b,float t)
            {
                if(a.scale==0 && b.scale>0) a=new Pose(b.at,b.turn,0);
                if(b.scale==0 && a.scale>0) b=new Pose(a.at,a.turn,0);
                return new Pose(Vector3.Lerp(a.at,b.at,t),Quaternion.Slerp(a.turn,b.turn,t),Mathf.Lerp(a.scale,b.scale,t));
            }
            public void Apply(Transform target)
            {
                target.gameObject.SetActive(scale>.001f);
                if(scale<=.001f) return;
                target.SetLocalPositionAndRotation(at,turn);
                target.localScale=Vector3.one*scale;
            }
        }

        [Serializable] public sealed class Part { public int mesh; public float[] at; }
        [Serializable] public sealed class Flap { public int mesh; public float[] at; public float angle; }
        [Serializable] public sealed class Box { public float[] at; public Flap[] sides; }
        [Serializable] public sealed class Model
        {
            public string kind,ammoKind;
            public int capacity,cap;
            public int[] shell,looseCars;
            public float speed,drag,reach,scale,shoulderRoom;
            public float[] grip,muzzle,railStart,slots,supportGrip,trigger;
            public Part[] magazine;
            public Clip[] clips;

            public Clip Motion(string name) => Array.Find(clips,clip=>clip.name==name)
                ?? throw new InvalidOperationException("Missing Valley equipment motion "+kind+"/"+name);
        }

        [Serializable] public sealed class Manifest
        {
            public int[] carIds,marbleIds,marbleShells;
            public float marbleRadius;
            public int femaleUpper=-1,femaleForearm=-1;
            public Model[] gears;
            public Box crate;
        }

        readonly Dictionary<int,Mesh> meshes=new();
        readonly Dictionary<int,int> styles=new();
        readonly Material plastic, glass, cardboard, polished, marbleGlass, worldGlass;
        public readonly Manifest Data;

        public ValleyGearAssets(GameObject original)
        {
            const string folder="ValleyGear/";
            var source=Resources.Load<TextAsset>(folder+"Equipment");
            if(!source) throw new InvalidOperationException("Valley equipment data could not be loaded");
            Data=JsonUtility.FromJson<Manifest>(source.text);
            foreach(var mesh in Resources.LoadAll<Mesh>(folder+"Meshes"))
            {
                var fields=mesh.name.Split('-');
                int id=int.Parse(fields[1]);
                meshes[id]=mesh;
                styles[id]=int.Parse(fields[2]);
            }
            // Blender mesh 12 is the common smooth glass envelope.
            foreach(var mesh in Resources.LoadAll<Mesh>(folder+"Toys34"))
            {
                int i=int.Parse(mesh.name.Split('-')[1]);
                if(i==12)
                {
                    // The replacement glass envelope is authored directly in metres.
                    // Its radius applies to the sphere cast, resting height and wet line.
                    Data.marbleRadius=mesh.bounds.extents.x;
                    foreach(int key in Data.marbleShells)meshes[key]=mesh;
                    continue;
                }
                var id=i<6?Data.carIds[i]:Data.marbleIds[i-6];
                meshes[id]=mesh;
                styles[id]=15;
            }
            foreach(var part in original.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material=part.sharedMaterial;
                if(!material) continue;
                var kind=material.GetInt("_Kind");
                if(kind==12) plastic=material;
                if(kind==6) glass=material;
            }
            if(meshes.Count<30 || !plastic || !glass)
                throw new InvalidOperationException("Valley equipment geometry or materials could not be loaded");
            cardboard=new Material(plastic) {name="Range carton paperboard"};
            cardboard.SetFloat("_Kind",46);
            polished=new Material(plastic){name="Polished coloured marble ribbons"};polished.SetFloat("_Kind",15);polished.SetFloat("_Smoothness",.80f);
            marbleGlass=new Material(glass){name="Pale aqua spherical glass",renderQueue=2990};
            marbleGlass.SetFloat("_Kind",53);marbleGlass.SetFloat("_Smoothness",.96f);marbleGlass.SetFloat("_Opacity",1);
            marbleGlass.SetFloat("_Cull",(float)CullMode.Back);marbleGlass.SetColor("_BaseColor",Color.white);
            // River composites at 2992. Keep carried shells on their original layer.
            worldGlass=new Material(marbleGlass){name="River marble glass",renderQueue=2993};
        }

        public static Vector3 Point(float[] data) => new(data[0],data[1],data[2]);

        public Transform NewPart(int index,Transform parent,string name,bool world=false)
        {
            var node=new GameObject(name).transform;
            if(parent) node.SetParent(parent,false);
            var filter=node.gameObject.AddComponent<MeshFilter>();
            var renderer=node.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=world && styles[index]!=6 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            ChangeMesh(filter,index);
            if(world&&node.Find("Marble glass shell") is Transform surface)
                surface.GetComponent<MeshRenderer>().sharedMaterial=worldGlass;
            renderer.sharedMaterial=MaterialFor(styles[index]);
            return node;
        }

        Material MaterialFor(int style)=>style switch {6=>glass,15=>polished,46=>cardboard,53=>marbleGlass,_=>plastic};
        public void ChangeMesh(MeshFilter filter,int index)
        {
            filter.sharedMesh=meshes[index];filter.GetComponent<MeshRenderer>().sharedMaterial=MaterialFor(styles[index]);
            var variant=Data.marbleIds==null?-1:Array.IndexOf(Data.marbleIds,index);
            var shell=filter.transform.Find("Marble glass shell");
            if(variant<0){if(shell)shell.gameObject.SetActive(false);return;}
            if(!shell){shell=new GameObject("Marble glass shell").transform;shell.SetParent(filter.transform,false);
                shell.gameObject.AddComponent<MeshFilter>();var renderer=shell.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=marbleGlass;renderer.shadowCastingMode=ShadowCastingMode.Off;}
            shell.gameObject.SetActive(true);shell.GetComponent<MeshFilter>().sharedMesh=meshes[Data.marbleShells[variant]];
        }
    }
}
