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
            10=>new(-1.1f,94,72,-1.7f,94,124),
            11=>new(-5.3f,105.8f,-117,-5.2f,106.6f,149),
            12=>new(-.3f,120.6f,111,0,116.7f,665),
            13=>new(.1f,92.3f,166,.1f,93,559),
            14=>new(-.1f,115.5f,52,0,110.5f,660),
            15=>new(0,92.2f,145,.2f,90.2f,717),
            18=>new(0,125,0,0,125,635),
            20=>new(-2.3f,138.5f,-5,-2.2f,141,513),
            21=>new(6.6f,114.7f,-40,5.1f,123.4f,302),
            22=>new(2.4f,146.0f,-28,3,138.8f,395),
            23=>new(-9,125,111,-9,125.3f,318),
            24=>new(2,133.2f,183,3,136.5f,473),
            25=>new(12.8f,147.3f,-54,13.4f,149.0f,215),
            28=>new(-3.4f,108.8f,16,-2.6f,110.9f,665),
            _=>new(0,135,0,0,135,180)
        };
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
