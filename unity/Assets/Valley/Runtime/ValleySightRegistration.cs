using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        // Receiver-local optical centres measured on the segmented source scans.
        // These are eye-line landmarks in model mm, not the axes of the projectiles.
        internal readonly struct SightPair {
            internal readonly Vector3 rear,front;
            internal SightPair(float x,float y,float z,float x2,float y2,float z2){
                rear=new Vector3(x,y,z)*.001f;
                front=new Vector3(x2,y2,z2)*.001f;
            }
        }
        internal SightPair OpticalMarks=>WeaponId switch{
            6=>new(-.45f,93.2f,-27,0,93.7f,188),
            7=>new(0,90.6f,-24,0,89.4f,137),
            8=>new(0,93.7f,7,0,95.7f,220),
            9=>new(.8f,92.5f,-27,.8f,91.3f,148),
            10=>new(-1.2f,95.75f,73,-1.37f,94.25f,117),
            11=>new(-5.3f,105.8f,-117,-5.2f,106.8f,149),
            12=>new(-0.3f,120.6f,111,0,117.2f,665),
            13=>new(.1f,92.3f,166,.1f,93,559),
            14=>new(-0.1f,115.5f,52,0,110,594),
            15=>new(0,92.2f,145,.2f,90.2f,717),
            18=>new(0,125,-33,0,125.7f,480),
            20=>new(-2.3f,138.5f,-5,-2.2f,141.35f,513),
            21=>new(6.6f,118.85f,-43,5.1f,125.9f,302),
            22=>new(2.4f,151.3f,-32,2.5f,141.5f,395),
            23=>new(-9.1f,123.13f,111,-9.35f,119.68f,325),
            24=>new(2,133.55f,183,2.1f,132.68f,468),
            25=>new(12.8f,147.3f,-54,12.9f,148.4f,218),
            28=>new(-3.4f,108.8f,16,-2.6f,111.48f,665),
            _=>new(0,135,0,0,135,180)
        };
        // Preserve the texture and stock split. Small Blender-made collars
        // complete three broken silhouettes. Both views use the same mesh.
        static Mesh[] opticTrim;
        MeshRenderer opticShell,opticEnamel;
        void AttachOpticTrim(){
            int id=WeaponId;
            if(npc||id is not (10 or 21 or 22))return;
            if(opticTrim==null||opticTrim.Length==0||!opticTrim[0])
                opticTrim=Resources.LoadAll<Mesh>("ValleyGear/OpticRims");
            string rim="ValleyMesh-"+id+"-12",paint="ValleyMesh-"+(id+100)+"-12";
            foreach(var shape in opticTrim){
                if(shape.name==rim)opticShell=Node(root,"Optical collar",shape,"Frame").GetComponent<MeshRenderer>();
                if(shape.name==paint)opticEnamel=Node(root,"Optical inlay",shape,"Enamel").GetComponent<MeshRenderer>();
            }
            if(!opticShell||!opticEnamel)Debug.LogError("Missing optical collar for slot "+id);
        }
        internal bool OpticalTrimVisible=>WeaponId is not (10 or 21 or 22)||
            opticShell&&opticEnamel&&opticShell.enabled&&opticEnamel.enabled&&
            !opticShell.forceRenderingOff&&!opticEnamel.forceRenderingOff;

        void RegisterSight(){
            if(Scoped||aim<=.005f||kit!=null)return;
            // Preserve action travel and recoil. Take out only the rest-pose error.
            var marks=OpticalMarks;
            var aligned=Quaternion.Inverse(Quaternion.LookRotation(marks.front-marks.rear,Vector3.up));
            var p=aligned*marks.rear;
            float seatY=WeaponId switch{
                6 or 8=>.089f,7=>.077f,9=>.080f,10=>.099f,11=>.097f,
                12=>.10f,13=>.098f,14 or 15=>.090f,_=>.125f
            };
            float weight=Ease(aim,.18f,1)*(1-Raise(reload));
            root.localRotation*=Quaternion.Slerp(Quaternion.identity,aligned,weight);
            root.localPosition+=new Vector3(-p.x,seatY-p.y,0)*(weight/rigScale);
        }

        internal Vector2 ReviewOptics(Camera cam){
            var marks=OpticalMarks;
            var a=cam.WorldToViewportPoint(root.TransformPoint(marks.rear));
            var b=cam.WorldToViewportPoint(root.TransformPoint(marks.front));
            var expected=Vector2.one*.5f+SightDrift;
            return new Vector2(Vector2.Distance(a,expected),Vector2.Distance(b,expected));
        }
    }
}
