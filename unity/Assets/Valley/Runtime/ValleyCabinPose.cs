using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyNajin
    {
        // The steering pose is solved in world space before the vehicle
        // applies its camera. Only change the near-camera representation.
        // Reuse the handlebar swap for mirrors, which must see the actual IK.
        void CabinSleeves(){
            if(owner.ThirdPerson||!cockpitHidden||player.ScoutArmed||player.Car.InspectCabin!=0)return;
            var view=player.view;
            var eye=view.transform;
            var inv=Quaternion.Inverse(eye.rotation);
            float tan=Mathf.Tan(Mathf.Deg2Rad*.5f*view.fieldOfView);
            float xSlope=tan*view.aspect;
            Vector3 edge=new Vector3(0,-1,-tan).normalized;
            bool altered=false;
            for(int k=0;k<2;k++){
                int u=3+k*2,mid=23+k,helper=27+k;
                var a=inv*(bones[u].position-eye.position);
                var b=inv*(bones[u+1].position-eye.position);
                var c=inv*(2*bones[mid].position-bones[u+1].position-eye.position);
                float top=(a-b).magnitude,bottom=(b-c).magnitude;
                if(top<.001f||bottom<.001f)continue;
                float margin=FieldUniform.Role==FieldRole.Najin?.036f:.046f;
                float depth=Vector3.Dot(a,edge);
                if(depth>=margin||a.z<=view.nearClipPlane-margin)continue;
                // Project the shoulder onto a disk outside the lower frustum
                // edge. Keep both arm lengths and the wrist socket exact.
                float span=top+bottom-.002f;
                float normal=Mathf.Min(span,margin-Vector3.Dot(c,edge));
                var tangent=Vector3.ProjectOnPlane(a-c,edge);
                var next=c+edge*normal+Vector3.ClampMagnitude(tangent,Mathf.Sqrt(Mathf.Max(0,span*span-normal*normal)));
                float sideGap=(Mathf.Abs(a.x)-a.z*xSlope)/Mathf.Sqrt(1+xSlope*xSlope);
                float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-margin,margin,sideGap));
                if(weight<.0001f)continue;
                next=Vector3.Lerp(a,next,weight);
                var axis=next-c;
                float length=axis.magnitude;
                if(length<=Mathf.Abs(top-bottom)+.0001f)continue;
                axis/=length;
                float along=(length*length+bottom*bottom-top*top)/(2*length);
                var plane=Vector3.ProjectOnPlane(b-c,axis);
                float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.005f,.032f,plane.magnitude));
                var outboard=Vector3.ProjectOnPlane(new Vector3(k==0?-1:1,-.85f,.15f),axis);
                plane=Vector3.Lerp(plane,outboard*.025f,blend);
                var joint=c+axis*along+plane.normalized*Mathf.Sqrt(Mathf.Max(0,bottom*bottom-along*along));
                if(plane.sqrMagnitude<.00000001f)continue;
                var shoulder=root.InverseTransformPoint(eye.position+eye.rotation*next);
                var elbow=root.InverseTransformPoint(eye.position+eye.rotation*joint);
                var wrist=root.InverseTransformPoint(eye.position+eye.rotation*c);
                int at=k*4;
                barArmSwap[at]=new(bones[u].localPosition,bones[u].localRotation);
                barArmSwap[at+1]=new(bones[u+1].localPosition,bones[u+1].localRotation);
                barArmSwap[at+2]=new(bones[mid].localPosition,bones[mid].localRotation);
                barArmSwap[at+3]=new(bones[helper].localPosition,bones[helper].localRotation);
                barView|=1<<k;
                Limb(u,u+1,shoulder,elbow);
                Fore(u+1,Rest(mid)*2-Rest(u+1),elbow,wrist);
                Bone(mid,(elbow+wrist)*.5f,bones[u+1].localRotation);
                Bone(helper,elbow,Quaternion.Slerp(bones[u].localRotation,bones[u+1].localRotation,.5f));
                if(FieldUniform.Role==FieldRole.Najin){
                    var hand=k==0?player.hands.CurrentLeft:player.hands.CurrentRight;
                    ValleyNajinAssets.WristLight(k==0,root.TransformPoint(elbow),root.TransformPoint(wrist),hand!=null?hand.frame.forward:Vector3.zero);
                }
                altered=true;
            }
            if(altered&&FieldUniform.Role!=FieldRole.Najin)PoseDriverUniform();
        }

        void PoseDriverUniform(){
            var holder=root.Find("Patrol arms");
            if(holder&&holder.TryGetComponent<ValleyUniformArms>(out var sleeves))sleeves.Pose(bones,true,false,true);
        }

        bool CabinJoin(int side,int profile){
            var camera=player.view;
            var pivot=camera.WorldToViewportPoint(bones[3+side*2].position);
            var top=bones[3+side*2].position;
            var hinge=bones[4+side*2].position;
            var tip=2*bones[23+side].position-hinge;
            var s=ValleyNajinAssets.Data.skeleton;
            float a=Mathf.Abs((top-hinge).magnitude-s.upperArm*root.lossyScale.y);
            float b=Mathf.Abs((hinge-tip).magnitude-s.forearm*root.lossyScale.y);
            var hidden=pivot.z<camera.nearClipPlane||pivot.x<0||pivot.x>1||pivot.y<0||pivot.y>1;
            bool legs=BarLegsVisible();
            bool ok=hidden&&legs&&a<.003f&&b<.003f;
            Debug.Log($"SCOUT JOIN profile={profile} side={side} shoulder={pivot:F3} lengthsMm={a*1000:F2}/{b*1000:F2} lap={legs} pass={ok}");
            return ok;
        }
    }
}
