using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // This short layer fits inside the existing post-crash cooldown. It
        // starts after the dynamic bodies have settled and ends before firing.
        const float RiseDuration=.56f;
        float rising=-1;
        Vector3 pelvisOffset,leftStart,rightStart;
        Quaternion[] landed;
        bool leftKnee;
        float riseHealth;
        internal bool Rising=>rising>=0;
        internal float RisePhase=>Mathf.Clamp01(rising/RiseDuration);
        void CaptureLanding(){
            landed??=new Quaternion[joints.Length];
            for(int i=0;i<joints.Length;i++)landed[i]=joints[i].rotation;
            pelvisOffset=joints[1].position;
            leftStart=joints[11].position;
            rightStart=joints[17].position;
            leftKnee=leftStart.y<rightStart.y;
        }
        bool RiseWet()=>guide&&guide.world.Map.RiverAbove(body.position+Vector3.up*.44f);
        void StandAfterLanding(){
            StopLowAim();
            if(RiseWet())return;
            // Convert the full captured pose to local rotations, children before parents.
            for(int i=joints.Length-1;i>0;i--){
                int parent=recipe.bones[i].parent;
                landed[i]=Quaternion.Inverse(parent<0?body.rotation:landed[parent])*landed[i];
            }
            pelvisOffset=joints[0].InverseTransformPoint(pelvisOffset);
            leftStart=body.InverseTransformPoint(leftStart);
            rightStart=body.InverseTransformPoint(rightStart);
            footSupport[0]=footSupport[1]=default;
            leftRoll=rightRoll=0;
            patrolDebt=0;
            riseHealth=healthExact;
            rising=0;
            StandPose(0);
        }
        void StopStanding(){
            if(!Rising)return;
            rising=-1;
            footSupport[0]=footSupport[1]=default;
            patrolCollider.center=Vector3.up*1.02f;
            patrolCollider.height=2.04f;
            leftRoll=rightRoll=0;
        }
        void AdvanceStanding(float dt,bool enteredWater=false){
            if(!Rising||dt<=0)return;
            if(Health<=0||healthExact<riseHealth||enteredWater||RiseWet()||Swimming||armor||patrolBike||InTransit){
                StopStanding();
                return;
            }
            dt=Mathf.Min(dt,RiseDuration-rising);
            rising+=dt;
            cooldown=Mathf.Max(0,cooldown-dt*(guide?guide.opponentTempo:1));
            rideDelay=Mathf.Max(0,rideDelay-dt);
            flinch=Mathf.MoveTowards(flinch,0,dt*3.4f);
            StandPose(RisePhase);
            if(rising>=RiseDuration-.0001f)StopStanding();
        }
        void StandPose(float u){
            static float Ease(float from,float to,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));
            float support=Ease(0,.52f,u);
            float up=Ease(.32f,1,u);
            float gather=support*(1-up);
            float side=leftKnee?-1:1;
            float height=Mathf.Lerp(.59f,2.04f,Mathf.Lerp(support,up,.51f));
            patrolCollider.height=height;
            patrolCollider.center=Vector3.up*(height*.5f);
            for(int i=1;i<joints.Length;i++){
                int at=(i+2)*PoseWidth;
                var p=Point(poses,at);
                if(i==6)p.x-=.059f;
                else if(i==12)p.x+=.059f;
                float age=i==5?Ease(.13f,.86f,u):i<=4?Ease(.02f,.71f,u):Ease(0,.78f,u);
                if(i==1){
                    var squat=new Vector3(.046f*side,.532f,-.127f);
                    p=Vector3.Lerp(Vector3.Lerp(pelvisOffset,squat,support),p,up);
                }else if(physicalJoint(i))p=Vector3.Lerp(beforeFall[i].position,p,age);
                var r=Quaternion.Slerp(landed[i],Turn(poses,at),age);
                if(gather>0){
                    if(i==1)r*=Quaternion.Euler(12*gather,0,-side*5*gather);
                    if(i==2||i==3)r*=Quaternion.Euler(13*gather,side*6*gather,0);
                    if(i==5)r*=Quaternion.Euler(-14*gather,0,0);
                    if(i==6||i==12)r*=Quaternion.Euler(-39*gather,0,(i==6?-16:16)*gather);
                    if(i==7||i==13)r*=Quaternion.Euler(-17*gather,0,0);
                }
                joints[i].SetLocalPositionAndRotation(p,r);
            }
            for(int s=0;s<2;s++){
                bool left=s==0;
                float sign=left?-1:1;
                int thigh=left?9:15;
                bool lead=left==leftKnee;
                var ankle=new Vector3(sign*(.117f+.065f*gather),.088f,(lead?.224f:-.24f)*gather);
                float plant=Ease(lead?.025f:.09f,lead?.44f:.55f,u);
                var goal=Vector3.Lerp(left?leftStart:rightStart,ankle,plant);
                goal.y=Mathf.Max(.071f,goal.y);
                float solve=Ease(0,.26f,u);
                if(solve<=0)continue;
                var a=joints[thigh].localRotation;
                var b=joints[thigh+1].localRotation;
                var ankleTurn=joints[thigh+2].rotation;
                ReachMatch(thigh,body.TransformPoint(goal),body.forward+body.right*(sign*.27f*gather));
                joints[thigh].localRotation=Quaternion.Slerp(a,joints[thigh].localRotation,solve);
                joints[thigh+1].localRotation=Quaternion.Slerp(b,joints[thigh+1].localRotation,solve);
                joints[thigh+2].rotation=Quaternion.Slerp(ankleTurn,body.rotation*Quaternion.Euler(lead?0:19*gather,sign*7*gather,0),plant);
            }
            static bool physicalJoint(int k)=>k is 2 or 3 or 4 or 5 or 6 or 7 or 9 or 10 or 12 or 13 or 15 or 16;
        }
    }
}
