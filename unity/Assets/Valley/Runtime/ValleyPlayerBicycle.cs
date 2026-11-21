using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        public ValleyBicycle Bicycle {get;private set;}
        public ValleyRiderRagdoll BicycleFall {get;private set;}
        ValleyBicycle nearbyBicycle;
        Vector3 bicycleMountFrom,bicycleExitAt;
        float bicycleHeadYaw;
        bool bicycleWasDrawn,bicycleHornGate;

        bool StepBicycle(float dt,Controls input)
        {
            if(BicycleFall)return StepBicycleFall(dt);
            if(!Bicycle)
            {
                if(!nearbyBicycle)nearbyBicycle=FindAnyObjectByType<ValleyBicycle>();
                if(!input.range||!NearBicycle()||Health<=0||Incapacitated)return false;
                if(held||Swimming){Prompt="SET DOWN THE OBJECT BEFORE MOUNTING";return true;}
                if(!nearbyBicycle.Mount(this)){Prompt="BICYCLE NEEDS REPAIR";return true;}
                Bicycle=nearbyBicycle;bicycleMountFrom=transform.position;bicycleWasDrawn=toyDrawn;
                InterruptInteraction();SetDrawn(false,false);Equipment.StowImmediately();body.enabled=false;
                Prone=Swimming=Diving=false;seated=null;moveVelocity=Vector3.zero;vertical=0;
                bicycleHeadYaw=0;pitch=25;bicycleHornGate=false;
            }
            if(Health<=0){Bicycle.Eject(Mathf.Max(3,Mathf.Abs(Bicycle.Speed)),"rider hurt");return true;}
            if(Bicycle.Dismounting&&Bicycle.DismountAge>=ValleyCycleReference.DismountDuration)return FinishBicycleDismount();
            if(!Bicycle.Dismounting&&input.range&&Bicycle.MountAge>.35f&&Bicycle.Ready)
            {
                if(Mathf.Abs(Bicycle.Speed)>1.2f){Prompt="BRAKE BEFORE DISMOUNTING";}
                else if(TryBicycleDismount())return true;
            }
            bicycleHeadYaw=Mathf.Clamp(bicycleHeadYaw+Mathf.Clamp(input.look.x,-40,40)*2.14f,-133,133);
            pitch=Mathf.Clamp(pitch-Mathf.Clamp(input.look.y,-40,40)*2.07f,-58,78);
            if(!input.sirenHeld)bicycleHornGate=false;
            Bicycle.Input(input.move.y>0?1:0,input.move.x,input.move.y<0,input.jumpHeld,input.sirenHeld&&!bicycleHornGate,input.hornHeld,input.run);
            var t=Mathf.SmoothStep(0,1,Mathf.Clamp01(Bicycle.MountAge/1.45f));
            transform.position=Vector3.Lerp(bicycleMountFrom,Bicycle.transform.position,t);
            var facing=Quaternion.LookRotation(Bicycle.Forward,Vector3.up);
            transform.rotation=facing;yaw=facing.eulerAngles.y;
            var motion=Bicycle.Motion;var pose=Bicycle.visualRider.PoseData;var sway=motion.CameraOffset;
            var eye=Bicycle.At(pose.Hip+new Vector3(sway.x,.58f*Mathf.Cos(pose.Lean)+sway.y,.58f*Mathf.Sin(pose.Lean)+.025f));
            view.transform.position=eye;
            view.transform.rotation=facing*Quaternion.Euler(pitch+motion.CameraAngles.x,bicycleHeadYaw,motion.CameraAngles.z);
            hands.BicyclePose(Bicycle,dt,pose.Grip);
            sound.CycleBreath(dt,motion.Effort);
            Prompt=Bicycle.Dismounting?"DISMOUNTING BICYCLE":Bicycle.Ready?"W PEDAL   SHIFT W ACCELERATE   S BRAKE / BACK   SPACE HARD BRAKE   H SIREN   J HORN   F DISMOUNT":"MOUNTING BICYCLE";
            Location="CHILD BICYCLE";
            if(world.Map.RiverAbove(Bicycle.transform.position+Vector3.up*.65f))Bicycle.Eject(4,"water");
            return true;
        }
        bool NearBicycle()=>nearbyBicycle&&Vector3.Distance(transform.position,nearbyBicycle.transform.position)<1.8f
            &&Mathf.Abs(transform.position.y-nearbyBicycle.transform.position.y)<.8f;
        void BicyclePrompt()
        {
            if(!Bicycle&&!BicycleFall&&NearBicycle()&&!Swimming)Prompt="F  MOUNT CHILD BICYCLE";
        }
        bool TryBicycleDismount()
        {
            foreach(var side in new[]{Bicycle.MountSide,-Bicycle.MountSide})
            {
                var at=Bicycle.At(new Vector3(side*.72f,0,0));
                if(!StandingPoint(at,out var foot,Bicycle.visualRider.HitTarget))continue;
                bicycleExitAt=foot;Bicycle.BeginDismount(side);Prompt="DISMOUNTING BICYCLE";return true;
            }
            Prompt="NEED ROOM BESIDE THE BICYCLE";return false;
        }
        bool FinishBicycleDismount()
        {
            if(!StandingPoint(bicycleExitAt,out var foot,Bicycle.visualRider.HitTarget)){Bicycle.CancelDismount();Prompt="NEED ROOM BESIDE THE BICYCLE";return true;}
            var bike=Bicycle;Bicycle=null;bike.Dismount();Warp(foot,yaw,pitch);
            body.enabled=true;stance=1.51f;view.transform.localPosition=Vector3.up*stance;last=foot;
            SetDrawn(bicycleWasDrawn,true);return true;
        }
        internal void BicycleEject(ValleyBicycle bike,Vector3 velocity,float strength,string cause)
        {
            if(BicycleFall)return;
            FireDamage(Mathf.Clamp(Mathf.RoundToInt((strength-2)*2),1,28));
            Bicycle=null;body.enabled=false;InterruptInteraction();SetDrawn(false,false);
            var root=new GameObject("Physical rider ejected: "+cause);
            BicycleFall=root.AddComponent<ValleyRiderRagdoll>();BicycleFall.Begin(this,bike,velocity);
            hands.left.frame.gameObject.SetActive(false);hands.right.frame.gameObject.SetActive(false);
            hands.left.upper.gameObject.SetActive(false);hands.right.upper.gameObject.SetActive(false);
            hands.left.forearm.gameObject.SetActive(false);hands.right.forearm.gameObject.SetActive(false);
        }
        bool StepBicycleFall(float dt)
        {
            var fall=BicycleFall;
            var head=fall.Head;
            transform.position=fall.Hips.position-Vector3.up*.5f;
            view.transform.position=head.position+head.transform.up*.028f+head.transform.forward*.025f;
            view.transform.rotation=Quaternion.Slerp(view.transform.rotation,head.rotation,1-Mathf.Exp(-dt*8));
            Prompt="";Location="FALLEN FROM BICYCLE";
            if(fall.Age<3.2f||fall.Age<7&&fall.Hips.linearVelocity.magnitude>1.1f)return true;
            var at=fall.Hips.position;
            if(Health<=0)
            {
                BicycleFall=null;Destroy(fall.gameObject,8);body.enabled=true;EnterRewind();return true;
            }
            Vector3 foot=default;bool clear=false;
            foreach(var c in fall.GetComponentsInChildren<Collider>())c.enabled=false;
            if(world.Map.RiverAbove(at+Vector3.up*.30f))
            {
                BicycleFall=null;Destroy(fall.gameObject,2);
                var afloat=new Vector3(at.x,world.Map.WaterLevel(at)-.74f,at.z);
                Warp(afloat,yaw,0);Swimming=true;Diving=false;
                swimDepth=targetDepth=swimVelocity=0;
                SetDrawn(bicycleWasDrawn,true);return true;
            }
            foreach(var offset in new[]{Vector3.zero,Vector3.right*.75f,Vector3.left*.75f,Vector3.forward*.75f,-Vector3.forward*.75f})
                if(TryStand(at+offset)){foot=transform.position;clear=true;break;}
            if(!clear){foreach(var c in fall.GetComponentsInChildren<Collider>())c.enabled=true;return true;}
            BicycleFall=null;Destroy(fall.gameObject,2);Warp(foot,yaw,0);SetDrawn(bicycleWasDrawn,true);return true;
        }
        void StopBicycleForPause()
        {
            if(!Bicycle)return;Bicycle.StopControls();bicycleHornGate=true;
        }
    }
}
