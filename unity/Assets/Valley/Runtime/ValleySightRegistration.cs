using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        // Receiver-local optical centres from the Blender scan_eyes datums.
        // Open sights sit on the line through the two notch shoulders.
        // These are eye-line landmarks in model mm, not the axes of the projectiles.
        internal readonly struct SightPair {
            internal readonly Vector3 rear,front;
            internal SightPair(float x,float y,float z,float x2,float y2,float z2){
                rear=new Vector3(x,y,z)*.001f;
                front=new Vector3(x2,y2,z2)*.001f;
            }
        }
        internal SightPair OpticalMarks=>WeaponId switch{
            6=>new(-.45f,94.46f,-27,0,93.7f,188),
            7=>new(0,91.6f,-24,0,89.4f,137),
            8=>new(0,93.53f,7,0,95.7f,220),
            9=>new(.8f,92.62f,-27,.8f,91.3f,148),
            10=>new(-1.2f,96.45f,73,-1.37f,94.25f,117),
            11=>new(-5.3f,105.8f,-117,-5.2f,106.8f,149),
            12=>new(-.3f,120.6f,111,0,117.2f,665),
            13=>new(.1f,92.57f,166,.1f,93,559),
            14=>new(-.1f,118.7f,52,0,113.2f,594),
            15=>new(0,95.7f,145,.2f,93.7f,717),
            18=>new(0,125,-33,0,125.7f,480),
            20=>new(-2.3f,138.5f,-5,-2.2f,141.35f,513),
            21=>new(6.6f,118.85f,-43,5.1f,125.9f,302),
            22=>new(2.4f,151.83f,-32,2.5f,141.5f,395),
            23=>new(-9.1f,124.28f,111,-9.35f,119.68f,325),
            24=>new(2,134.22f,183,2.1f,132.68f,468),
            25=>new(12.8f,147.82f,-54,12.9f,148.4f,218),
            28=>new(-3.4f,108.8f,16,-2.6f,111.48f,665),
            M60=>new(0,171,121,0,171,657),
            Pecheneg=>new(0,139,99,0,139,711),
            FN2000=>new(0,129.2f,-76,0,129.2f,180),
            SCAR=>new(0,154,-10,0,154,393),
            MP7=>new(0,130.5f,-108,0,130.5f,144),
            TEC9=>new(0,94.55f,-30.2f,0,94.55f,207),
            G11=>new(0,196.5f,-94,0,196.5f,131),FFAR=>new(0,154,-18,0,154,118),
            Model700=>new(0,120.8f,-25,0,120.8f,370),
            _=>new(0,135,0,0,135,180)
        };
        // Each local trim follows its parent in FitScan. In particular, the
        // rear Moving island in 6/7 travels independently of the front
        // Safety island. The two islands on 9 and 15 both belong to Moving.
        static Mesh[] opticTrim;
        MeshRenderer opticShell,opticEnamel,opticTip,opticStripe,opticSocket;
        internal MeshRenderer FrontInlay=>opticStripe?opticStripe:opticEnamel;
        bool HasTrim=>WeaponId is >=6 and <=15 or 18 or >=20 and <=25 or 28;
        Transform TrimBack=>WeaponId is 6 or 7 or 9 or 15?slide:root;
        Transform TrimFront=>WeaponId==7?barrelGroup:root;
        void AttachOpticTrim(){
            if(npc||!HasTrim)return;
            if(opticTrim==null||opticTrim.Length==0||!opticTrim[0])
                opticTrim=Resources.LoadAll<Mesh>("ValleyGear/OpticRims");
            MeshRenderer Attach(int code,Transform holder,string label,string paint){
                string key="ValleyMesh-"+code+"-12";
                foreach(var shape in opticTrim){
                    if(shape&&shape.name==key)
                        return Node(holder,label,shape,paint).GetComponent<MeshRenderer>();
                }
                Debug.LogError("Missing optical collar "+key);
                return null;
            }
            int id=WeaponId;
            // Preserve a dark sight edge, with a satin finish on the
            // reformed shoulders where they meet the original shell.
            bool shaped=id is 10 or 11 or 12 or 13 or 20 or 23 or 24 or 25 or 28;
            opticShell=Attach(id,TrimBack,"Optical collar",shaped?"Slide":"Frame");
            if(id==15)opticSocket=Attach(id+400,root,"Socket shoulder","Slide");
            opticEnamel=Attach(id+100,TrimBack,"Optical inlay","Enamel");
            if(id is 6 or 7){
                opticTip=Attach(id+200,TrimFront,"Optical front","Frame");
                opticStripe=Attach(id+300,TrimFront,"Optical front inlay","Enamel");
            }
        }
        static bool TrimActive(MeshRenderer part,Transform holder)=>
            part&&part.enabled&&!part.forceRenderingOff&&part.transform.parent==holder;
        internal bool OpticalTrimVisible=>ServiceGun||field==FFAR?
            TrimActive(opticShell,root)&&TrimActive(opticEnamel,root)&&TrimActive(opticTip,root)&&TrimActive(opticStripe,root):
            BeltFed?BeltSightReady:!HasTrim||
            TrimActive(opticShell,TrimBack)&&TrimActive(opticEnamel,TrimBack)&&
            (WeaponId!=15||TrimActive(opticSocket,root))&&
            (WeaponId is not (6 or 7)||TrimActive(opticTip,TrimFront)&&TrimActive(opticStripe,TrimFront));

        // Put the eye on the physical line through the rear notch (or bore
        // of the aperture) and front blade. A parallel translation in Y
        // gives the nearer landmark a larger apparent offset than the tip.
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
