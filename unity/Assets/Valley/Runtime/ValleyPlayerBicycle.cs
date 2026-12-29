using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        public ValleyBicycle Bicycle {get;private set;}
        ValleyBicycle originalCycle;
        public ValleyRiderRagdoll BicycleFall {get;private set;}
        ValleyBicycle nearbyBicycle;
        Vector3 bicycleMountFrom,bicycleExitFootLocal,bicycleViewFrom;
        float bicycleHeadYaw;
        internal float BikeLook=>bicycleHeadYaw;
        readonly RaycastHit[] orbitHits=new RaycastHit[32];
        Quaternion orbitRotation;
        float orbitRadius,orbitHeight;
        bool orbitActive;
        float weaponOffset;
        bool orbitRear;

        internal void BicycleOrbit(Transform cameraView,Vector3 riderCenter)
        {
            var bike=Bicycle;
            var dt=Time.deltaTime;
            var blend=Mathf.SmoothStep(0,1,bike.Dismounting?
                1-bike.DismountAge/ValleyCycleReference.DismountDuration:
                bike.MountAge/ValleyCycleReference.MountDuration);
            var heading=Vector3.ProjectOnPlane(bike.Forward,Vector3.up);
            if(heading.sqrMagnitude<.001f)heading=transform.forward;
            var target=Quaternion.LookRotation(heading)*Quaternion.Euler(
                Mathf.Clamp(pitch+7,-45,72),orbitRear?180:bicycleHeadYaw,0);
            // Frame both the rider and the tire contact patches.
            var height=Mathf.Clamp((riderCenter.y-bike.transform.position.y)*.64f,.84f,1.02f);
            if(!orbitActive){orbitRotation=target;orbitHeight=height;orbitRadius=2.6f;orbitActive=true;}
            orbitRotation=Quaternion.Slerp(orbitRotation,target,1-Mathf.Exp(-16*dt));
            orbitHeight=Mathf.Lerp(orbitHeight,height,1-Mathf.Exp(-9*dt));
            var focus=bike.transform.position+Vector3.up*orbitHeight;
            focus=Vector3.Lerp(riderCenter,focus,blend);
            var travel=Vector3.Lerp(-transform.right*.46f-cameraView.forward*2.6f+Vector3.up*.26f,
                orbitRotation*Vector3.back*2.38f,blend);
            weaponOffset=Mathf.MoveTowards(weaponOffset,CycleWeapon?.92f:0,dt*5);
            travel+=orbitRotation*Vector3.left*weaponOffset;
            var radius=travel.magnitude;
            var ray=travel.normalized;
            var count=Physics.SphereCastNonAlloc(focus,.16f,ray,orbitHits,radius,
                Physics.DefaultRaycastLayers&~(1<<27),QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var surface=orbitHits[i].collider.transform;
                if(surface.IsChildOf(transform)||surface.IsChildOf(bike.transform))continue;
                radius=Mathf.Min(radius,Mathf.Max(.02f,orbitHits[i].distance-.04f));
            }
            orbitRadius=Mathf.Min(radius,Mathf.Lerp(orbitRadius,radius,1-Mathf.Exp(-8*dt)));
            var at=focus+ray*orbitRadius;
            var look=focus-transform.right*(1-blend)*Mathf.Min(.46f,orbitRadius*.5f);
            look+=orbitRotation*Vector3.left*weaponOffset*.34f;
            cameraView.SetPositionAndRotation(at,Quaternion.LookRotation(look-at));
        }
        bool bicycleWasDrawn,bicycleHornGate;

        float tippedTime;
        bool CheckRollover(float dt)
        {
            // Test the frame even at zero speed, while boarding, and with no wheel contacts.
            var bike=Bicycle;
            float up=(bike.Body.rotation*Vector3.up).y;
            if(up>.34f){tippedTime=0;return false;}
            tippedTime+=dt;
            // Leave a margin around horizontal so small changes in road camber
            // cannot turn a short side lean into immediate ejection.
            float delay=up<-.2f ? .06f : .38f;
            if(tippedTime<delay)return false;
            tippedTime=0;
            bike.Eject(Mathf.Clamp(bike.Body.linearVelocity.magnitude,3,10),"rollover");
            return true;
        }

        internal ValleyBicycle lifting;
        Quaternion liftRotation,liftGoal;
        Vector3 liftStart,liftEnd;
        float liftTime;
        internal float LiftGrip=>Mathf.SmoothStep(0,1,liftTime/.16f);
        internal float LiftBend=>lifting?Mathf.SmoothStep(0,1,liftTime/.16f)*(1-Mathf.SmoothStep(0,1,(liftTime-.2f)/.52f)):0;
        void StopLift(){
            if(!lifting)return;
            lifting.Lifter=null;
            lifting.Body.isKinematic=false;
            lifting=null;
        }
        bool AbortLift(){
            StopLift();nearbyBicycle=null;
            return false;
        }
        bool RaiseBicycle(float dt){
            var bike=lifting;
            if(Health<=0||Incapacitated||!bike.CanRide||Vector3.Distance(transform.position,bike.transform.position)>2.2f){
                return AbortLift();
            }
            liftTime+=dt;
            float t=Mathf.SmoothStep(0,1,(liftTime-.16f)/.56f);
            var turn=Quaternion.Slerp(liftRotation,liftGoal,t);
            var p=Vector3.Lerp(liftStart,liftEnd,t);
            float floor=ValleyCharacterDemo.TowFloor(bike,p,turn);
            if(float.IsInfinity(floor)||floor>transform.position.y+.95f)return AbortLift();
            p.y=Mathf.Lerp(Mathf.Max(liftStart.y,floor),floor,t);
            bike.transform.SetPositionAndRotation(p,turn);
            bike.Body.position=p;bike.Body.rotation=turn;
            var facing=Vector3.ProjectOnPlane(liftEnd-transform.position+liftGoal*Vector3.back*.21f,Vector3.up);
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(facing),dt*360);
            yaw=transform.eulerAngles.y;
            view.transform.localRotation=Quaternion.Euler(Mathf.Lerp(pitch,43,LiftBend),0,0);
            view.transform.localPosition=new Vector3(0,stance-.35f*LiftBend,.1f*LiftBend);
            Prompt="LIFTING BICYCLE";
            if(liftTime<.8f)return true;
            StopLift();
            nearbyBicycle=bike;
            return false;
        }

        internal ValleyBicycle waterTow;
        bool InWaterReach()=>nearbyBicycle&&world.Map.RiverAbove(nearbyBicycle.FrameCentre+Vector3.up*.1f)
            &&Vector3.ProjectOnPlane(nearbyBicycle.FrameCentre-transform.position,Vector3.up).sqrMagnitude<2.3f*2.3f
            &&Mathf.Abs(nearbyBicycle.FrameCentre.y-transform.position.y)<4;
        internal void DropTow(){
            if(waterTow)waterTow.Lifter=null;
            waterTow=null;
        }
        bool StepBicycle(float dt,Controls input)
        {
            if(BicycleFall)return StepBicycleFall(dt,input);
            if(!Bicycle)
            {
                tippedTime=0;
                if(waterTow){
                    var rb=waterTow.Body;
                    var gap=rb.position-transform.position;
                    if(input.range||Health<=0||Incapacitated||gap.sqrMagnitude>25||waterTow.Lifter!=this||!waterTow.CanRide){
                        DropTow();return false;
                    }
                    var line=Vector3.ProjectOnPlane(gap,Vector3.up).normalized;
                    var target=transform.position+line*1.24f+Vector3.up*(Swimming?.49f:.37f);
                    rb.linearVelocity=Vector3.ClampMagnitude((target-rb.position)*6,5);
                    rb.angularVelocity*=.8f;
                    return false;
                }
                if(lifting){
                    if(RaiseBicycle(dt))return true;
                    if(!nearbyBicycle||nearbyBicycle.transform.up.y<.76f||Health<=0||Incapacitated||!NearBicycle())return true;
                    return BoardCycle();
                }
                if(!originalCycle)originalCycle=FindAnyObjectByType<ValleyBicycle>();
                nearbyBicycle=originalCycle&&originalCycle.AvailableTo(this)&&originalCycle.gameObject.activeInHierarchy?originalCycle:null;
                float best=nearbyBicycle?(nearbyBicycle.transform.position-transform.position).sqrMagnitude:float.MaxValue;
                foreach(var bike in fleet)if(bike&&bike.AvailableTo(this)){
                    float gap=(bike.transform.position-transform.position).sqrMagnitude;
                    if(gap<best){best=gap;nearbyBicycle=bike;}
                }
                if(input.range&&InWaterReach()&&!held&&!Incapacitated&&Health>0){
                    if(Physics.Linecast(transform.position+Vector3.up*.86f,nearbyBicycle.FrameCentre,out var obstacle,
                        interactionMask,QueryTriggerInteraction.Ignore)&&obstacle.collider.GetComponentInParent<ValleyBicycle>()!=nearbyBicycle)return false;
                    waterTow=nearbyBicycle;waterTow.Lifter=this;
                    waterTow.StopControls();waterTow.Body.isKinematic=false;
                    waterTow.Body.constraints=RigidbodyConstraints.None;waterTow.Body.WakeUp();
                    return false;
                }
                if(!input.range||!NearBicycle()||Health<=0||Incapacitated)return false;
                if(Physics.Linecast(transform.position+Vector3.up*.96f,nearbyBicycle.FrameCentre,out var block,
                    interactionMask,QueryTriggerInteraction.Ignore)&&block.collider.GetComponentInParent<ValleyBicycle>()!=nearbyBicycle)return false;
                if(held||Swimming){Prompt="SET DOWN THE OBJECT BEFORE MOUNTING";return true;}
                if(nearbyBicycle.CanRide&&nearbyBicycle.transform.up.y<.76f){
                    lifting=nearbyBicycle;lifting.Lifter=this;liftTime=0;weaponOffset=0;
                    liftStart=lifting.Body.position;liftRotation=lifting.Body.rotation;
                    var line=Vector3.ProjectOnPlane(lifting.Forward,Vector3.up);
                    if(line.sqrMagnitude<.01f)line=transform.forward;
                    liftGoal=Quaternion.LookRotation(-line);
                    var side=liftGoal*Vector3.right;
                    liftEnd=transform.position+side*(Vector3.Dot(liftStart-transform.position,side)<0?-.55f:.55f);
                    lifting.StopControls();lifting.Body.isKinematic=true;
                    InterruptInteraction();Equipment.StowImmediately();hands.HideCycleHands();moveVelocity=Vector3.zero;
                    return RaiseBicycle(dt);
                }
                BoardCycle();
                if(!Bicycle)return true;
            }
            if(CheckRollover(dt))return true;
            if(Health<=0){Bicycle.Eject(Mathf.Max(3,Mathf.Abs(Bicycle.Speed)),"rider hurt");return true;}
            if(Bicycle.Dismounting&&Bicycle.DismountAge>=ValleyCycleReference.DismountDuration)return FinishBicycleDismount();
            if(!Bicycle.Dismounting&&input.range&&Bicycle.MountAge>.35f&&Bicycle.Ready)
            {
                if(Bicycle.Rolling){
                    var moving=Bicycle;
                    var velocity=moving.Body.linearVelocity;
                    var side=Physics.Raycast(moving.FrameCentre,moving.Right,1.3f,interactionMask,QueryTriggerInteraction.Ignore)?-1:1;
                    BeginPhysicalFall(moving,velocity+moving.Right*(side*2.4f)+Vector3.up*.85f,"rolling exit");
                    BicycleFall.Breakfall(velocity);
                    moving.Dismount();
                    return true;
                }
                else if(TryBicycleDismount())return true;
            }
            if(!input.rearView)bicycleHeadYaw=Mathf.Clamp(bicycleHeadYaw+Mathf.Clamp(input.look.x,-40,40)*2.14f,-90,90);
            if(input.rearView&&!orbitRear){melee?.Hide();Equipment.StowImmediately();weaponOffset=0;}
            pitch=Mathf.Clamp(pitch-Mathf.Clamp(input.look.y,-40,40)*2.07f,-58,78);
            orbitRear=input.rearView;
            if(!input.sirenHeld)bicycleHornGate=false;
            // LMB operates the bell only with both hands free for the bar.
            // Don't ring on throwing, drawing or changing slots in this frame.
            bool bell=Bicycle.Ready&&!orbitRear&&!toyDrawn&&!CloseWeapon&&!CycleService&&
                !input.hand&&input.slot==0&&(input.trigger||input.triggerHeld);
            Bicycle.Input(input.move.y>0?1:0,input.move.x,input.move.y<0,input.jumpHeld,input.sirenHeld&&!bicycleHornGate&&!CycleService&&!CycleMelee&&!ValleyMelee.IsWeapon(input.slot),bell||input.hornHeld&&!CycleService,input.run);
            var t=Mathf.SmoothStep(0,1,Mathf.Clamp01(Bicycle.MountAge/ValleyCycleReference.MountDuration));
            transform.position=Vector3.Lerp(bicycleMountFrom,Bicycle.transform.position,t);
            var facing=Quaternion.LookRotation(Bicycle.Forward,Vector3.up);
            transform.rotation=facing;yaw=facing.eulerAngles.y;
            var motion=Bicycle.Motion;var pose=ValleyCycleReference.Evaluate(Bicycle);var anatomy=ValleyCycleAnatomy.FromBike(Bicycle);
            var settle=Mathf.SmoothStep(0,1,Mathf.Clamp01(Bicycle.MountAge/.45f));
            view.transform.position=BicycleEye(anatomy);
            // Frame the bar below the horizon without changing wheel or grip geometry.
            float cockpit=orbitRear||input.rearView||GetComponent<ValleyYunmi>()?.ThirdPerson==true ? 0 :
                settle*(1-Mathf.SmoothStep(0,1,Mathf.Abs(bicycleHeadYaw)/78f))*
                (1-Mathf.SmoothStep(0,1,Mathf.Abs(pitch)/55f));
            if(Bicycle.Dismounting)cockpit*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(
                ValleyCycleReference.DismountDuration-.42f,ValleyCycleReference.DismountDuration,Bicycle.DismountAge));
            if(normalNearClip<=0)normalNearClip=view.nearClipPlane;
            view.nearClipPlane=Mathf.Lerp(normalNearClip,.155f,cockpit);
            view.transform.position-=cockpit*(facing*new Vector3(0,.09f,.105f));
            var bar=Bicycle.At((anatomy.Left.Contact+anatomy.Right.Contact)*.5f);
            var offset=bar-view.transform.position;
            float depression=Mathf.Atan2(-offset.y,Mathf.Max(.1f,Vector3.Dot(offset,facing*Vector3.forward)))*Mathf.Rad2Deg;
            float tilt=Mathf.Clamp(depression-35f,0,21f);
            view.transform.rotation=facing*Quaternion.Euler(pitch+motion.CameraAngles.x+tilt*cockpit,
                input.rearView?180:bicycleHeadYaw,motion.CameraAngles.z);
            if(!orbitRear&&Bicycle.Ready&&!Bicycle.Dismounting){
                if(input.hand&&!Equipment.Busy){
                    if(CloseWeapon)melee.Hide();
                    else if(toyDrawn)SetDrawn(false,true);
                    else SelectCycleGear(0);
                }
                if(input.slot>0)SelectCycleGear(input.slot);
                if(CycleMelee){
                    melee.Step(dt,input.trigger,input.aim);
                    if(input.sirenHeld)bicycleHornGate=true;
                }
                if(input.reload&&toyDrawn&&ValleyEquipment.CycleAimAllowed(Equipment.Selected))Equipment.Reload();
            }
            bool armedCycle=!orbitRear&&toyDrawn&&Bicycle.Ready&&!Bicycle.Dismounting;
            Equipment.PresentationRoot.localPosition=new Vector3(-.18f,.01f,0);
            // Keep the siren on RMB except during a club or blade swing.
            Equipment.AdvanceHandling(dt,false,true,true,armedCycle,input.trigger||input.triggerHeld);
            Equipment.Advance(dt,armedCycle,armedCycle&&input.trigger,armedCycle&&input.triggerHeld,false,
                input.look.x*.014f,-input.look.y*.012f,gait);
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,Mathf.Max(view.fieldOfView,91f),cockpit);
            if(CycleService||CycleMelee)Bicycle.ReleaseSiren();
            if(CycleWand&&Equipment.eagle.kit.stock==0&&!Equipment.eagle.kit.Busy)SetDrawn(false,false);
            hands.BicyclePose(Bicycle,dt,pose.Grip);
            sound.CycleBreath(dt,motion.Effort);
            Prompt=Bicycle.Dismounting?"DISMOUNTING BICYCLE":life<noticeUntil?interactionNotice:
                CycleMelee?"LMB SWING   RMB HEAVY   H STOW   B REAR VIEW   F DISMOUNT":
                CycleWand?"HOLD LMB THEN RELEASE TO THROW   H STOW   F DISMOUNT":armedCycle?"LMB FIRE   R RELOAD   H STOW   RMB SIREN   F DISMOUNT":Bicycle.Ready?"H WEAPON   LMB BELL   RMB SIREN   SHIFT W SPRINT   S BRAKE   B REAR   F DISMOUNT":"MOUNTING BICYCLE";
            Location="CHILD BICYCLE";
            if(world.Map.RiverAbove(Bicycle.transform.position+Vector3.up*.65f))Bicycle.Eject(4,"water");
            return true;
        }
        bool BoardCycle(){
            if(Teams&&!StrategicView.CanMount(null))return false;
            if(!nearbyBicycle.Mount(this)){Prompt="BICYCLE NEEDS REPAIR";return true;}
            pitch=0;
            Bicycle=nearbyBicycle;bicycleMountFrom=transform.position;bicycleWasDrawn=toyDrawn;lastCycleTool=0;
            melee?.Hide();
            orbitActive=false;
            bicycleViewFrom=GetComponent<ValleyYunmi>()?.ThirdPerson==true?transform.position+Vector3.up*stance:view.transform.position;
            InterruptInteraction();SetDrawn(false,false);Equipment.StowImmediately();body.enabled=false;
            Prone=Swimming=Diving=false;seated=null;moveVelocity=Vector3.zero;vertical=0;
            orbitRear=false;bicycleHeadYaw=Mathf.Clamp(Mathf.DeltaAngle(Quaternion.LookRotation(Bicycle.Forward,Vector3.up).eulerAngles.y,yaw),-90,90);bicycleHornGate=false;
            return true;
        }
        bool NearBicycle()=>nearbyBicycle&&Vector3.Distance(transform.position,nearbyBicycle.transform.position)<1.8f
            &&Mathf.Abs(transform.position.y-nearbyBicycle.transform.position.y)<.8f;
        int lastCycleTool;
        void SelectCycleGear(int request){
            if(request==0){
                int current=lastCycleTool!=0&&System.Array.IndexOf(gadgets,lastCycleTool)>=0?lastCycleTool:Equipment.Selected;
                if(ValleyEquipment.CycleAllowed(current)&&System.Array.IndexOf(gadgets,current)>=0)request=current;
                else foreach(var id in gadgets)if(ValleyEquipment.CycleAllowed(id)){request=id;break;}
            }
            if(!ValleyEquipment.CycleAllowed(request)||System.Array.IndexOf(gadgets,request)<0){
                interactionNotice="BICYCLE   PISTOL / PDW / WAND / CLUB / YEDO";
                noticeUntil=life+1.4f;
                return;
            }
            lastCycleTool=request;
            if(ValleyMelee.IsWeapon(request)){
                SetDrawn(false,false);Equipment.StowImmediately();
                bareHands=bagSelected=false;
                (melee??=new ValleyMelee(this)).Equip(request);
                return;
            }
            Equipment.Select(request);
            SetDrawn(true,false);
        }
        internal bool CycleMelee=>Bicycle&&CloseWeapon;
        internal bool CycleWand=>Bicycle&&!CloseWeapon&&Equipment!=null&&Equipment.Selected==30&&Equipment.Visible;
        internal Vector3 CyclePitch=>CycleWand?Equipment.eagle.kit.CyclePitch:Vector3.zero;
        internal bool CycleWeapon=>CycleMelee||Bicycle&&Equipment!=null&&Equipment.Visible&&ValleyEquipment.CycleAllowed(Equipment.Selected);
        internal bool CycleService=>CycleWeapon&&!CloseWeapon&&!CycleWand&&(Equipment.FlagSelected?Equipment.Action==nameof(ValleyFlagCase.Stage.Reload):Equipment.Action.Length>0);
        ValleyBicycle registrationTarget;
        ValleyBicycle AimedCycle(){
            if(Bicycle||BicycleFall||Swimming||held||seated||Incapacitated||Health<=0||
               gesture!=Gesture.Idle||Equipment.Busy)return null;
            var eye=view.transform;
            if(Physics.SphereCast(eye.position,.11f,eye.forward,out var hit,2.4f,
                interactionMask,QueryTriggerInteraction.Ignore)){
                var bike=hit.collider.GetComponentInParent<ValleyBicycle>();
                if(bike)return bike.AvailableTo(this)&&bike.Owner!=this&&
                    Vector3.Distance(transform.position,bike.transform.position)<2.6f?bike:null;
            }
            // The frame is hollow. Accept a sight line through the middle of its tubes.
            if(!nearbyBicycle||nearbyBicycle.Owner==this||!nearbyBicycle.AvailableTo(this))return null;
            var centre=nearbyBicycle.FrameCentre;
            var offset=centre-eye.position;
            if(offset.sqrMagnitude>2.4f*2.4f||Vector3.Dot(offset,eye.forward)<=0||
               Vector3.Cross(offset,eye.forward).sqrMagnitude>.28f*.28f)return null;
            if(Physics.Linecast(eye.position,centre,out var wall,interactionMask,QueryTriggerInteraction.Ignore)
                &&wall.collider.GetComponentInParent<ValleyBicycle>()!=nearbyBicycle)return null;
            return nearbyBicycle;
        }
        void BicyclePrompt()
        {
            if(waterTow||InWaterReach()){
                registrationTarget=null;
                Prompt=waterTow?"F  RELEASE BICYCLE":"F  PULL BICYCLE";return;
            }
            registrationTarget=AimedCycle();
            if(registrationTarget){
                nearbyBicycle=registrationTarget;
                Prompt=(registrationTarget.Owner?"E  TAKE OWNERSHIP":"E  CLAIM")+(NearBicycle()?"    F  MOUNT":"");
            }else if(!Bicycle&&!BicycleFall&&NearBicycle()&&!Swimming)Prompt="F  MOUNT CHILD BICYCLE";
        }
        // Keep the chosen landing relative to a bike that can still roll or
        // tilt during the transition. Never step through a wall to reach it.
        Vector3 bicycleExitLocal;
        bool BicycleLanding(Vector3 local,out Vector3 foot)
        {
            var bike=Bicycle;
            if(!StandingPoint(bike.At(local),out foot,bike.visualRider.HitTarget))return false;
            const float scale=ValleyNajin.ChildScale;
            var start=bike.FrameCentre+Vector3.up*(.44f*scale);
            var path=foot+Vector3.up*(.82f*scale)-start;
            int count=Physics.SphereCastNonAlloc(start,.24f*scale,path.normalized,orbitHits,path.magnitude,
                interactionMask,QueryTriggerInteraction.Ignore);
            if(count==orbitHits.Length)return false;
            for(int i=0;i<count;i++){
                var hit=orbitHits[i].collider;
                if(hit!=bike.visualRider.HitTarget&&!hit.transform.IsChildOf(bike.transform))return false;
            }
            return true;
        }
        bool TryBicycleDismount()
        {
            // Prefer either normal foot plant before trying diagonal steps.
            for(int lane=0;lane<5;lane++)
            for(int i=0;i<2;i++)
            {
                float side=i==0?Bicycle.MountSide:-Bicycle.MountSide;
                var local=new Vector3(side*(lane==0?.54f:.63f),0,((lane+1)/2)*(lane%2==1?.24f:-.24f));
                if(!BicycleLanding(local,out var foot))continue;
                melee?.Hide();bicycleExitLocal=local;bicycleExitFootLocal=Bicycle.transform.InverseTransformPoint(foot);Bicycle.BeginDismount(side);Prompt="DISMOUNTING BICYCLE";return true;
            }
            ShowInteractionNotice("NEED ROOM BESIDE THE BICYCLE");return false;
        }
        bool FinishBicycleDismount()
        {
            if(!BicycleLanding(bicycleExitLocal,out var foot)){Bicycle.CancelDismount();ShowInteractionNotice("NEED ROOM BESIDE THE BICYCLE");return true;}
            RestoreRidingLens();
            Equipment.StowImmediately();var bike=Bicycle;var lookYaw=yaw+bicycleHeadYaw;Bicycle=null;bike.Dismount();Warp(foot,lookYaw,pitch);
            body.enabled=true;stance=1.51f*ValleyNajin.ChildScale;
            view.transform.localPosition=Vector3.up*stance;last=transform.position;
            SetDrawn(bicycleWasDrawn,true);return true;
        }
        internal void BicycleEject(ValleyBicycle bike,Vector3 velocity,float strength,string cause)
        {
            if(BicycleFall)return;
            FireDamage(Mathf.Clamp(Mathf.RoundToInt((strength-2)*2),1,28));
            BeginPhysicalFall(bike,velocity,cause);
        }
        void BeginPhysicalFall(ValleyBicycle bike,Vector3 velocity,string cause)
        {
            if(!bike)bicycleWasDrawn=toyDrawn;
            else melee?.Hide();
            RestoreRidingLens();
            Bicycle=null;body.enabled=false;InterruptInteraction();SetDrawn(false,false);
            Equipment.StowImmediately();
            var root=new GameObject("Najin physical fall: "+cause);
            BicycleFall=root.AddComponent<ValleyRiderRagdoll>();BicycleFall.Begin(this,bike,velocity);
            hands.HideOnFall();
        }
        bool StepBicycleFall(float dt,Controls input)
        {
            var fall=BicycleFall;
            bool release=Health>0&&fall.CanRecover;
            if(Health>0&&!release){
                yaw+=input.look.x*2.14f;
                pitch=Mathf.Clamp(pitch-input.look.y*2.07f,-68,86);
            }
            var head=fall.Head;
            transform.position=fall.Hips.position-Vector3.up*.5f;
            var focus=Vector3.Lerp(fall.Hips.position,head.position,.65f);
            var behind=Quaternion.Euler(Mathf.Clamp(pitch,-11,47),yaw,0)*Vector3.back;
            var cameraOffset=behind*2.45f+Vector3.up*.75f;
            if(Physics.SphereCast(focus,.16f,cameraOffset.normalized,out var obstruction,cameraOffset.magnitude,
                interactionMask,QueryTriggerInteraction.Ignore) && !obstruction.collider.transform.IsChildOf(fall.transform))
                cameraOffset=cameraOffset.normalized*Mathf.Max(.18f,obstruction.distance-.16f);
            view.transform.position=Vector3.Lerp(view.transform.position,focus+cameraOffset,1-Mathf.Exp(-dt*8));
            var look=focus-view.transform.position;
            if(look.sqrMagnitude>.001f)view.transform.rotation=Quaternion.LookRotation(look);
            Prompt="";Location="FALLEN";
            if(Health>0?!release:!ShowFallBeforeReplay(dt,fall.Landed||fall.Age>=1.25f))return true;
            var at=fall.Hips.position;
            if(Health<=0)
            {
                BicycleFall=null;Destroy(fall.gameObject,8);body.enabled=true;EnterRewind();return true;
            }
            Vector3 foot=default;
            foreach(var c in fall.GetComponentsInChildren<Collider>())c.enabled=false;
            if(world.Map.RiverAbove(at+Vector3.up*.30f))
            {
                BicycleFall=null;fall.gameObject.SetActive(false);Destroy(fall.gameObject);
                var afloat=new Vector3(at.x,world.Map.WaterLevel(at)-.74f,at.z);
                Warp(afloat,yaw,pitch);Swimming=true;Diving=false;
                stance=.93f;view.transform.localPosition=Vector3.up*stance;
                swimDepth=targetDepth=swimVelocity=0;
                SetDrawn(bicycleWasDrawn,true);return true;
            }
            if(!RecoveryPoint(at,out foot,out bool flat)){
                foreach(var c in fall.GetComponentsInChildren<Collider>())c.enabled=true;
                return true;
            }
            BicycleFall=null;fall.gameObject.SetActive(false);
            ResumeFromGround(foot,fall,flat);
            Destroy(fall.gameObject);
            SetDrawn(bicycleWasDrawn,true);
            // Run the normal input path on the release frame, including aim.
            return false;
        }
        bool RecoveryPoint(Vector3 at,out Vector3 foot,out bool flat)
        {
            if(RecoveryFootprint(at,out foot,out flat))return true;
            // Search diagonally and beyond the overturned frame, without crossing a wall.
            foreach(float radius in StandRadii)
                for(int i=0;i<8;i++){
                    float angle=i*Mathf.PI*.25f;
                    var offset=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                    // The hips can be supported by the frame or a boulder above the path.
                    var probe=at+offset;
                    if(!RecoveryFootprint(probe,out var candidate,out flat)&&
                       !RecoveryFootprint(probe-Vector3.up*.75f,out candidate,out flat))continue;
                    var start=at+Vector3.up*.12f;
                    var path=candidate+Vector3.up*(flat?.22f:.38f)-start;
                    if(path.sqrMagnitude>.0001f&&Physics.SphereCast(start,.084f,path.normalized,out _,
                        path.magnitude,interactionMask,QueryTriggerInteraction.Ignore))continue;
                    if(Physics.Linecast(at+Vector3.up*.04f,candidate+Vector3.up*.15f,
                        interactionMask,QueryTriggerInteraction.Ignore))continue;
                    foot=candidate;
                    return true;
                }
            return false;
        }
        float normalNearClip;
        void RestoreRidingLens()
        {
            if(normalNearClip<=0)return;
            view.nearClipPlane=normalNearClip;
            normalNearClip=0;
        }
        internal Vector3 BicycleFirstPersonEye {get;private set;}
        Vector3 BicycleEye(ValleyCycleAnatomy.Frame anatomy)
        {
            var bike=Bicycle;var sway=bike.Motion.CameraOffset;
            var eye=ValleyCycleAnatomy.WorldPoint(bike,anatomy.Eye+new Vector3(sway.x,sway.y,0));
            var enter=Mathf.SmoothStep(0,1,Mathf.Clamp01(bike.MountAge/.45f));
            if(bike.CatchSpeed>1.6f){
                // The running start must move with the frame even before the saddle is reached.
                enter=Mathf.SmoothStep(0,1,bike.MountAge/.105f);
                bicycleViewFrom=bike.At(bike.MountOrigin)+Vector3.up*stance;
            }
            eye=Vector3.Lerp(bicycleViewFrom,eye,enter);
            if(bike.Dismounting)
            {
                var settle=Mathf.SmoothStep(0,1,Mathf.Clamp01((bike.DismountAge-(ValleyCycleReference.DismountDuration-.42f))/.42f));
                // Warp keeps a 25 mm capsule clearance above the sampled floor.
                eye=Vector3.Lerp(eye,bike.transform.TransformPoint(bicycleExitFootLocal)+Vector3.up*(1.51f*ValleyNajin.ChildScale+.025f),settle);
            }
            return BicycleFirstPersonEye=eye;
        }


        void StopBicycleForPause()
        {
            if(!Bicycle)return;Bicycle.StopControls();bicycleHornGate=true;
        }
    }
}
