using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ValleyCamcorder
{
    // A physical four-contact child bicycle; the small rear contacts are training wheels.
    public sealed partial class ValleyBicycle : MonoBehaviour
    {
        public ValleyManifest.Bicycle recipe;
        public ValleyBicyclePart[] parts;
        public AudioClip[] sirens;
        public Rigidbody Body {get;private set;}
        public ValleyPlayer Rider {get;private set;}
        public float Speed => Vector3.Dot(Body.linearVelocity,Forward);
        public Vector3 Forward => -transform.forward;
        public Vector3 Right => -transform.right;
        [Header("Pedal drive (m/s and torque multiplier)")]
        [Min(.1f)] public float cruiseSpeed=8.6f;
        [Min(.1f)] public float sprintSpeed=12.5f;
        [Min(0)] public float accelerationScale=1.18f;
        public float Steer {get;private set;}
        public float WheelAngle {get;private set;}
        public float CrankAngle {get;private set;}
        public float Brake {get;private set;}
        public ValleyBicycleMotion Motion {get;private set;}=new();
        public float DriveTorque {get;private set;}
        public float MountSide {get;private set;}=1;
        public float MountAge {get;private set;}
        public Vector3 MountOrigin {get;private set;}
        public float DismountAge {get;private set;}=-1;
        public bool Dismounting=>DismountAge>=0;
        public ValleyCycleReference.Pose ExitPose {get;private set;}
        public float PushAge {get;private set;}=-1;
        public Vector3? PushPlant {get;private set;}
        public float ReverseAge {get;private set;}
        public int SirenNext {get;private set;}
        public int SirenIndex {get;private set;}=-1;
        public bool SirenHeld {get;private set;}
        public bool SirenPlaying => siren && siren.isPlaying;
        public bool SirenBroken {get;private set;}
        public bool HornHeld {get;private set;}
        public float HornPressure {get;private set;}
        public float SirenPressure {get;private set;}
        public bool Ready => MountAge>=ValleyCycleReference.MountDuration;
        public WheelCollider[] wheels;
        public Transform steering;
        public Transform bodyReference;
        public ValleyBicycleRider visualRider;
        public Light beacon;
        readonly Dictionary<string,ValleyBicyclePart> byKey=new();
        AudioSource siren,effects;
        AudioClip clack,crash,horn,roll;
        float inputForward,inputTurn,inputBrake,crashAt,reverseClock,lightAge,wheelClock;
        bool inputHard,inputSprint;
        Renderer[] domeRenderers;MaterialPropertyBlock bulbBlock;float previousBulb=-1;
        readonly float[] tire={1,1},bent={0,0};
        readonly bool[] brakes={true,true},attached={true,true};
        readonly List<Bead> beads=new();
        sealed class Bead {public Transform node;public ValleyBicyclePart rim;public Vector3 hub,line;public float angle,r,v,cooldown;}

        bool suspensionRider;
        void ConfigureSuspension(bool mounted)
        {
            suspensionRider=mounted;Body.mass=mounted?79:18;
            for(var i=0;i<4;i++)
            {
                var spring=wheels[i].suspensionSpring;
                spring.spring=i<2?(mounted?12000:2600):(mounted?2600:650);
                spring.damper=i<2?(mounted?750:180):(mounted?180:60);
                if(Fit168){
                    spring.spring/=fitScale;
                    spring.damper/=Mathf.Sqrt(fitScale);
                }
                spring.targetPosition=.5f;wheels[i].suspensionSpring=spring;
            }
        }


        void Start(){
            if(!Body.isKinematic&&ValleyTape.PreparingField)StartCoroutine(SettleAfterGround());
            else SeatOnGround();
        }
        System.Collections.IEnumerator SettleAfterGround(){
            while(ValleyTape.PreparingField)yield return null;
            if(Body)SeatOnGround();
        }
        void SeatOnGround()
        {
            if(Body.isKinematic)return;
            // A regenerated courtyard can be higher than a saved bicycle recipe.
            // Place both suspension contact origins above their actual ground once.
            Physics.SyncTransforms();float offset=float.NegativeInfinity;
            for(var i=0;i<2;i++)
            {
                var origin=wheels[i].transform.position+Vector3.up*3;
                foreach(var hit in Physics.RaycastAll(origin,Vector3.down,6,~(1<<27),QueryTriggerInteraction.Ignore))
                {
                    if(hit.collider.transform.IsChildOf(transform)||hit.normal.y<.65f)continue;
                    // A saved courtyard can sit above the old bicycle root. Accept raised
                    // ground surfaces, while excluding overhead props from spawn alignment.
                    if(hit.point.y>transform.position.y+.45f && !(hit.collider is TerrainCollider) && !hit.collider.GetComponent<ValleySurface>())continue;
                    offset=Mathf.Max(offset,hit.point.y-transform.position.y+.012f);
                }
            }
            if(!float.IsNegativeInfinity(offset)&&Mathf.Abs(offset)>.025f)
            {
                Body.position+=Vector3.up*offset;transform.position=Body.position;
                if(!Occupied)Body.linearVelocity=Body.angularVelocity=Vector3.zero;
                Physics.SyncTransforms();
            }
        }


        internal static ValleyBicycle Template;
        internal ValleyCharacterDemo Pilot,Claim;
        internal ValleyPlayer Lifter;
        // Claim coordinates a short approach or lift. Ownership survives dismounts.
        // Retain authored local hardware coordinates and
        // scale the root exactly once, including pooled and review bikes.
        internal static readonly bool Fit168=System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),"--legacy-cycle-fit")<0;
        float fitScale=1;
        internal Vector3 RiderGrip(int sign){
            var part=ValleyCycleHand.Data.hardware;
            return Steered(ValleyCycleHand.P(sign>0?part.left_grip:part.right_grip));
        }
        internal Vector3 FrameCentre=>transform.TransformPoint(0,.38f,0);
        Component registeredOwner;
        internal Component Owner {
            get {
                if(!registeredOwner || !CanRide ||
                    (registeredOwner is ValleyCharacterDemo npc && npc.Health<=0))
                    registeredOwner=null;
                return registeredOwner;
            }
        }
        internal bool AvailableTo(Component actor)=>actor&&CanRide&&!Occupied&&
            (!Claim||Claim==actor||(actor is ValleyPlayer&&!Body.isKinematic));
        internal bool Register(Component actor){
            if(!AvailableTo(actor)||Owner==actor)return false;
            registeredOwner=actor;
            return true;
        }
        internal bool Occupied=>Rider||Pilot||Lifter;
        bool heldForBoarding;
        internal void HoldForBoarding(){
            Body.linearVelocity=Body.angularVelocity=Vector3.zero;
            Body.constraints=RigidbodyConstraints.FreezeAll;
            heldForBoarding=true;
        }
        internal float CatchSpeed {get;private set;}
        internal bool Rolling=>Vector3.ProjectOnPlane(Body.linearVelocity,Vector3.up).sqrMagnitude>4;
        void RememberApproach(){
            CatchSpeed=Rolling?Mathf.Abs(Vector3.Dot(Body.linearVelocity,Forward)):0;
        }
        internal void SetPilot(ValleyCharacterDemo npc){
            heldForBoarding=false;
            StopControls();Body.constraints=RigidbodyConstraints.None;Body.WakeUp();Pilot=npc;Claim=npc;
            MountAge=0;DismountAge=-1;PushAge=-1;ReverseAge=0;
            Motion=new(CrankAngle*Mathf.Deg2Rad);
            if(npc){
                if(SirenIndex<0)SirenNext=UnityEngine.Random.Range(0,9);
                RememberApproach();
                var p=transform.InverseTransformPoint(npc.Position);
                MountOrigin=new Vector3(p.x,p.y,-p.z);
                MountSide=p.x<0?-1:1;
            }
        }
        void Awake()
        {
            if(Fit168){
                fitScale=ValleyNajin.ChildScale;
                transform.localScale=Vector3.one*fitScale;
            }
            // Copy the imported assembly before adding runtime audio, rider or beads.
            if(!Template){
                var storage=new GameObject("Bicycle reserve");
                storage.SetActive(false);
                Template=Instantiate(this,storage.transform);
                Template.gameObject.SetActive(false);
            }
            bulbBlock=new MaterialPropertyBlock();
            Body=GetComponent<Rigidbody>();ConfigureSuspension(false);
            foreach(var contact in wheels)contact.excludeLayers=1<<27;
            for(var i=2;i<4;i++)wheels[i].wheelDampingRate=.004f;
            for(var layer=0;layer<32;layer++)
                if(!Physics.GetIgnoreLayerCollision(27,layer))Physics.IgnoreLayerCollision(27,layer,true);
            FitCycle();
            foreach(var p in parts){byKey[p.key]=p;p.Bind(this);}
            steering=byKey["steering"].transform;
            bodyReference=new GameObject("Rider body reference, independent from head").transform;
            bodyReference.SetParent(transform,false);
            bodyReference.localPosition=new Vector3(0,1.49f,.22f);
            bodyReference.localRotation=Quaternion.Euler(0,180,0);
            siren=Source("Actual nine siren recordings",.7f);
            siren.priority=64;
            siren.maxDistance=145;
            siren.minDistance=6;
            siren.SetCustomCurve(AudioSourceCurveType.CustomRolloff,new AnimationCurve(
                new Keyframe(0,1),new Keyframe(.04f,1),new Keyframe(.25f,.46f),
                new Keyframe(.65f,.17f),new Keyframe(1,0)));
            siren.rolloffMode=AudioRolloffMode.Custom;
            effects=Source("Mechanical bicycle sounds",.8f);
            clack=Noise("Plastic spoke bead",.035f,231,.36f,1600);
            crash=Noise("Bicycle metal plastic crash",.78f,912,.9f,700);
            horn=Tone("ET squeeze horn",.39f,510,.25f);
            roll=Noise("Tyre and chain rolling",.7f,143,.13f,400);
            var b=new GameObject("Red blinking bulb").transform;b.SetParent(byKey["dome"].transform,false);
            beacon=b.gameObject.AddComponent<Light>();beacon.type=LightType.Point;beacon.color=Color.red;
            beacon.range=1.15f;beacon.intensity=0;beacon.shadows=LightShadows.None;b.localPosition=Vector3.up*.025f;
            ThreadBeads();
            foreach(var p in parts)if(p.key.StartsWith("bead_")||p.key.StartsWith("rider_"))p.gameObject.SetActive(false);
            MountBasket();
            domeRenderers=byKey["dome"].GetComponentsInChildren<Renderer>();
            visualRider=gameObject.AddComponent<ValleyBicycleRider>();visualRider.Bind(this);
        }
        AudioSource Source(string name,float volume)
        {
            var n=new GameObject(name);n.transform.SetParent(transform,false);n.transform.localPosition=new Vector3(0,.8f,-.3f);
            var a=n.AddComponent<AudioSource>();ValleyAudio.Space(a,38);a.volume=volume;a.playOnAwake=false;return a;
        }
        public ValleyBicyclePart Part(string key)=>byKey.GetValueOrDefault(key);
        public Vector3 At(Vector3 gameLocal)=>transform.TransformPoint(new Vector3(gameLocal.x,gameLocal.y,-gameLocal.z));
        public Vector3 Steered(Vector3 gameLocal)
        {
            var origin=new Vector3(0,.716f,-.36f);
            return transform.TransformPoint(origin+Quaternion.Euler(0,Steer,0)*(new Vector3(gameLocal.x,gameLocal.y,-gameLocal.z)-origin));
        }
        internal bool NeedsService=>tire[0]<.2f||tire[1]<.2f||!brakes[0]&&!brakes[1];
        public bool CanRide => attached[0]&&attached[1]&&Part("frame").Health>0;
        public bool Mount(ValleyPlayer player)
        {
            if(!AvailableTo(player)||player.Swimming||player.world.Map.RiverAbove(transform.position+Vector3.up*.65f))return false;
            RememberApproach();Claim=null;MountSide=Mathf.Sign(transform.InverseTransformPoint(player.transform.position).x);if(MountSide==0)MountSide=1;var origin=transform.InverseTransformPoint(player.transform.position);MountOrigin=new Vector3(origin.x,origin.y,-origin.z);Rider=player;MountAge=0;DismountAge=-1;PushAge=-1;ReverseAge=0;Motion=new(CrankAngle*Mathf.Deg2Rad);
            Body.constraints=RigidbodyConstraints.None;Body.WakeUp();
            foreach(var c in player.GetComponentsInChildren<Collider>())foreach(var p in GetComponentsInChildren<Collider>())Physics.IgnoreCollision(c,p);
            visualRider.gameObject.SetActive(true);visualRider.Pose(0);return true;
        }
        internal Vector3 DeparturePoint {get;private set;}
        internal Vector3 DepartureHeading {get;private set;}
        internal void LaunchFromHQ(bool guided=false){
            heldForBoarding=false;Body.constraints=RigidbodyConstraints.None;
            Body.WakeUp();
            MountAge=ValleyCycleReference.MountDuration+1;
            DeparturePoint=transform.position;
            DepartureHeading=Forward;
            Body.linearVelocity=DepartureHeading*(guided?1.35f:4.6f);
            Input(guided?0:1,0,false,false,false,false,!guided);
        }
        public void BeginDismount(float side){ExitPose=ValleyCycleReference.Evaluate(this);MountSide=side;DismountAge=0;StopControls();}
        public void CancelDismount(){DismountAge=-1;}
        public void Dismount()
        {
            DismountAge=-1;StopControls();Rider=null;visualRider.Hide();
        }
        public void StopControls(){tracking=false;ReleaseSiren();HornHeld=false;inputForward=inputTurn=inputBrake=0;inputHard=false;}
        public void Input(float forward,float turn,bool soft,bool hard,bool h,bool j,bool sprint=false)
        {
            if(Dismounting){inputForward=inputTurn=inputBrake=0;inputHard=true;return;}
            inputSprint=sprint;inputForward=forward;inputTurn=turn;inputBrake=soft?1:0;inputHard=hard;
            if(h&&!SirenHeld)PressSiren();else if(!h&&SirenHeld)ReleaseSiren();
            if(j&&!HornHeld&&!Part("horn").Broken){effects.PlayOneShot(horn,.7f);}
            HornHeld=j;
        }
        public void PressSiren()
        {
            if(SirenHeld||SirenBroken||!Occupied||!Ready||sirens==null||sirens.Length!=9)return;
            siren.priority=Pilot?96:32;
            SirenHeld=true;
            if(!SirenPlaying)StartTone();
            else pendingTone=true;
        }
        internal bool LoopingTone=>siren&&siren.loop;
        bool pendingTone;
        void StartTone(){
            pendingTone=false;
            SirenIndex=SirenNext;SirenNext=(SirenNext+1)%9;lightAge=0;
            siren.clip=sirens[SirenIndex];siren.loop=SirenHeld;siren.Play();
        }
        public void ReleaseSiren(){SirenHeld=false;if(siren)siren.loop=false;}
        public void StopSiren(){pendingTone=false;if(siren)siren.Stop();if(beacon)beacon.intensity=0;}
        // A short first gear gives fine control at the rack. Long gears on
        // open level ground are shared by the player and the patrol pilot.
        internal const float RoadPace=21.5f,OpenSprint=31.2f;
        internal static float LockAt(float speed){
            float low=Mathf.Lerp(35,15,Mathf.InverseLerp(2.4f,8,speed));
            float high=15/(1+.032f*Mathf.Max(0,speed*speed-64));
            return speed<=8?low:high;
        }
        void RoadGear(float dt,float speed,float limit,bool drive,bool brake,Vector3 normal,float transfer){
            if(!Occupied||!CanRide||Body.isKinematic)return;
            var dir=Vector3.ProjectOnPlane(Forward,normal).normalized;
            // The higher gears supply load through both contacts. Apply the
            // reaction at the hub line with pitch compensation from the rider.
            // Airborne, coasting, broken brakes and reverse receive no assist.
            if(drive&&attached[0]&&attached[1]){
                float pullAway=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,1.6f,speed));
                float grip=Mathf.Min(tire[0],tire[1])*Mathf.Clamp01(8*(transform.up.y-.76f));
                float ratio=(inputSprint?7.8f:4.1f)*Mathf.Max(0,accelerationScale)/1.18f;
                float reserve=1-Mathf.InverseLerp(.035f,.22f,Mathf.Abs(Motion.Grade))*.78f;
                float delivery=Mathf.Min(ratio*reserve,Mathf.Max(0,limit-speed)*3.2f);
                Body.AddForce(dir*(delivery*pullAway*grip*transfer),ForceMode.Acceleration);
            }else if(brake&&speed>3.4f){
                float contact=(brakes[0]&&attached[0]?.61f*tire[0]:0)+(brakes[1]&&attached[1]?.39f*tire[1]:0);
                float decel=(inputHard?6.6f:2.75f)*Mathf.InverseLerp(3.4f,8,speed);
                Body.AddForce(-dir*Mathf.Min(speed/dt,decel*contact),ForceMode.Acceleration);
            }
        }
        // Hands naturally correct small yaw errors while rolling in a
        // straight line. At road speed the light front wheel can otherwise
        // amplify a tiny disparity between the outrigger contacts. Only use
        // torque and tyre friction. Release the line on steering, side impact,
        // lifting the front at a crest, or any loss of support.
        Vector3 coastAxis;
        bool tracking;
        static readonly bool assist=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--free-trail")<0;
        void Trail(float dt,float speed,float demand,int contacts,Vector3 up,bool braking)
        {
            if(!assist||!Occupied||!Ready||!CanRide||contacts!=2||speed<1.45f||
                Mathf.Abs(demand)>.035f||Mathf.Abs(Steer)>.14f||up.y<.82f||
                Vector3.Dot(up,transform.up)<.93f||Dismounting||Body.isKinematic){
                tracking=false;return;
            }
            Vector3 along=Vector3.ProjectOnPlane(Forward,up).normalized;
            if(!tracking){coastAxis=along;tracking=true;}
            float error=Vector3.SignedAngle(along,Vector3.ProjectOnPlane(coastAxis,up),up)*Mathf.Deg2Rad;
            float spin=Vector3.Dot(Body.angularVelocity,up);
            Vector3 side=Vector3.Cross(up,along);
            float slip=Vector3.Dot(Body.linearVelocity,side);
            if(Mathf.Abs(error)>.28f||Mathf.Abs(spin)>1.25f||Mathf.Abs(slip)>3.6f){
                tracking=false;return;
            }
            float traction=Mathf.Min(tire[0],tire[1])*Mathf.InverseLerp(1.45f,7.4f,speed);
            float yaw=Mathf.Clamp(error*56-spin*13,-5,5);
            Body.AddTorque(up*(yaw*traction),ForceMode.Acceleration);
            // Contact forces are bounded to the available grip. Never erase
            // a sideways impulse, change road speed or force an airborne pose.
            float gain=braking?2.3f:3.85f;
            float lateral=Mathf.Clamp(-slip/Mathf.Max(dt,.134f),-gain,gain);
            Body.AddForce(side*(lateral*traction),ForceMode.Acceleration);
        }
        // Steering the front contact through a corner requires a lateral
        // acceleration of v² tan(delta)/wheelbase. The forward component
        // can be close to zero during a slide. Do not open the fork lock
        // as the rear steps out while the machine is still moving fast.
        float SupportedLock(float speed,bool braking)
        {
            float wheelbase=Mathf.Abs(wheels[1].transform.localPosition.z-wheels[0].transform.localPosition.z)*fitScale;
            float grip=Mathf.Min(tire[0],tire[1]);
            float lateral=(braking?4.6f:6.15f)*Mathf.Lerp(.62f,1,grip);
            return Mathf.Min(LockAt(speed),Mathf.Atan2(lateral*wheelbase,Mathf.Max(1,speed*speed))*Mathf.Rad2Deg);
        }

        float struckUntil;
        void SettleSteering(float dt,Vector3 up,int contacts,bool braking)
        {
            if(!roadBrace||!assist||contacts==0||up.y<.64f||Time.time<struckUntil||
               Vector3.Dot(up,transform.up)<.70f)return;
            var forward=Vector3.ProjectOnPlane(Forward,up).normalized;
            var side=Vector3.Cross(up,forward);
            float rolling=Vector3.Dot(Body.linearVelocity,forward);
            float axle=Mathf.Abs(wheels[1].transform.localPosition.z-wheels[0].transform.localPosition.z)*fitScale;
            float expected=rolling*Mathf.Tan(Steer*Mathf.Deg2Rad)/Mathf.Max(.4f,axle);
            float spin=Vector3.Dot(Body.angularVelocity,up);
            float grip=(contacts==2?1:.44f)*Mathf.Min(tire[0],tire[1]);
            // Only oppose excess angular motion. A rider has to steer with
            // the tyre, including when backing up or crossing a bank.
            float overshoot=spin-Mathf.Clamp(expected,Mathf.Min(0,spin),Mathf.Max(0,spin));
            if(Mathf.Abs(overshoot)>.042f){
                float drag=1-Mathf.Exp(-dt*(braking?18:12));
                float limit=braking?27:16;
                Body.AddTorque(up*(Mathf.Clamp(-overshoot*drag/dt,-limit,limit)*grip),ForceMode.Acceleration);
            }
            // The centre of mass should arc around the rear contact. Only
            // oppose slip at that contact, not the intended arc itself.
            if(!wheels[1].isGrounded)return;
            float slip=Vector3.Dot(Body.GetPointVelocity(wheels[1].transform.position),side);
            if(Mathf.Abs(slip)<.12f)return;
            float force=braking?3.2f:3.8f;
            var friction=side*(Mathf.Clamp(-slip*(braking?8:6),-force,force)*grip);
            if(braking){
                // A rear tyre resists a skid behind the centre of mass.
                // Retain its restoring yaw moment without adding a roll
                // couple when the rider is bracing against the pedals.
                var centre=Body.worldCenterOfMass;
                var lever=Vector3.ProjectOnPlane(wheels[1].transform.position-centre,up);
                Body.AddForceAtPosition(friction,centre+lever,ForceMode.Acceleration);
            }else Body.AddForce(friction,ForceMode.Acceleration);
        }

        // A mounted rider braces through the pedals and handlebars.
        // Apply tyre loads below the hips rather than letting the full
        // seated lever arm pitch the bike up on every correction. Preserve
        // the four imported settings when the rider leaves or is replaced.
        bool roadBrace;
        readonly float[] patchHeights=new float[4];
        void SetRoadBrace(bool active)
        {
            if(active==roadBrace)return;
            for(int i=0;i<4;i++)
            {
                var wheel=wheels[i];
                if(active)patchHeights[i]=wheel.forceAppPointDistance;
                wheel.forceAppPointDistance=active?patchHeights[i]+(i<2?.38f:.31f):patchHeights[i];
            }
            roadBrace=active;
        }

        // A small wheel is a real lateral support but is neither driven
        // nor a grade sensor. During a brief loss of both main contacts,
        // let it carry the same roll response as the main tyres. Reject
        // walls, inverted frames and disconnected or airborne wheels.
        bool SideSupport(out Vector3 normal)
        {
            normal=Vector3.zero;
            if(!roadBrace||transform.up.y<.55f)return false;
            for(int i=2;i<4;i++)
            {
                var wheel=wheels[i];
                if(wheel.enabled&&wheel.GetGroundHit(out var hit)&&hit.normal.y>.68f)normal+=hit.normal;
            }
            if(normal.sqrMagnitude<.25f)return false;
            normal.Normalize();
            return true;
        }
        float restTime;
        Vector3 rollingBeforeContact;
        bool brakeRollback;
        void FixedUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("Bicycle.FixedUpdate");
            var dt=Time.fixedDeltaTime;
            if(!Body||Body.isKinematic||wheels==null||wheels.Length<4)return;
            bool support=Occupied&&(wheels[2].enabled||wheels[3].enabled);
            bool roadPilot=Pilot&&Pilot.BracedForRoad&&Ready&&!Dismounting&&CanRide;
            SetRoadBrace(roadPilot||Rider&&support&&Ready&&!Dismounting&&CanRide);
            if(!roadPilot)brakeRollback=false;
            if(!Occupied&&!Claim&&restTime>=1&&Body.IsSleeping())return;
            if(heldForBoarding&&Pilot&&Pilot.WaitingForStart)return;
            if(Pilot&&Pilot.DeepCycle(transform.position)){
                StopControls();Eject(4,"water");return;
            }
            rollingBeforeContact=Body.linearVelocity;
            if(Occupied)MountAge+=dt;
            if(heldForBoarding){
                if(Pilot&&!Ready)return;
                heldForBoarding=false;Body.constraints=RigidbodyConstraints.None;Body.WakeUp();
            }
            if(Dismounting){DismountAge+=dt;inputForward=inputTurn=inputBrake=0;inputHard=true;}
            // Contact normals distinguish a road grade from brake-induced rear lift.
            var normal=Vector3.zero;var contacts=0;float slope=0;
            bool speedTable=false;
            for(var i=0;i<2;i++)if(attached[i]&&wheels[i].GetGroundHit(out var ground)){
                normal+=ground.normal;contacts++;
                speedTable|=ValleySurface.SpeedTable(ground.collider);
            }
            if(contacts>0)
            {
                normal.Normalize();var heading=Vector3.ProjectOnPlane(Forward,Vector3.up).normalized;
                slope=-Vector3.Dot(normal,heading)/Mathf.Max(.2f,normal.y);Motion.Sample(dt,slope);
            }
            // Allow suspended wheels to settle before skipping idle wheel and chain updates.
            if(!Occupied&&!Claim&&contacts==2&&Body.linearVelocity.sqrMagnitude<.0004f&&
                Body.angularVelocity.sqrMagnitude<.0004f&&transform.up.y>.96f){
                restTime+=dt;
                if(restTime>=1){Body.Sleep();return;}
            }else restTime=0;
            var speed=Speed;
            if(contacts>0||checkExit>0)CycleSweep(dt,speed);
            // A commanded foot push backs at 0.72 m/s. A slope or impact
            // can send the bike backwards much faster than that. Centre the
            // fork and brake through the real contacts before trying to pedal
            // forward. Releasing below walking speed prevents brake chatter.
            var meters=roadPilot?Pilot.rideMeters:null;
            if(roadPilot){
                if(!brakeRollback&&speed < -1.32f){
                    brakeRollback=true;
                    if(meters!=null)meters.rollbacks++;
                }else if(speed>-.27f)brakeRollback=false;
                if(brakeRollback&&meters!=null)meters.rollbackTime+=dt;
            }
            // Guide only the local roll-out. Keep the ordinary control state
            // neutral so the next user input owns the very first free step.
            bool guiding=Rider&&Rider.Bicycle==this&&Rider.StrategicView&&Rider.StrategicView.Riding;
            bool roadBrake=false,roadHold=false;
            float effort=guiding?DeparturePedals(speed,contacts,out roadBrake,out roadHold):1;
            bool hardStop=inputHard||brakeRollback||roadHold;
            var braking=Occupied&&Ready&&(inputBrake>0||hardStop||roadBrake);
            float originalLock=LockAt(Mathf.Abs(speed));
            bool propped=(Rider||roadPilot)&&support&&contacts>0&&normal.y>.64f;
            float turnLimit=propped?SupportedLock(Vector3.ProjectOnPlane(Body.linearVelocity,normal).magnitude,braking):originalLock;
            // The planner sends an angle divided by LockAt. Convert it back
            // once, then apply the same lateral grip bound as the hand controls.
            float push=guiding?effort:inputForward,requestedTurn=Mathf.Clamp(inputTurn,-1,1)*(roadPilot?originalLock:turnLimit);
            if(roadPilot){
                if(brakeRollback){push=0;requestedTurn=0;}
                else if(contacts<2&&Mathf.Abs(speed)>2.6f)push=0;
                if(propped)requestedTurn=Mathf.Clamp(requestedTurn,-turnLimit,turnLimit);
            }
            if(Pilot&&Ready&&!Dismounting)Pilot.LimitPassInput(speed,ref push,ref requestedTurn);
            // Pick up the fork sooner, especially on a change of direction.
            // SupportedLock still caps lateral acceleration, including on a bank.
            float response=propped&&requestedTurn*Steer<=0?19:12.5f;
            Steer=Mathf.Lerp(Steer,requestedTurn,1-Mathf.Exp(-dt*response));
            if(propped)Steer=Mathf.Clamp(Steer,-turnLimit,turnLimit);
            Trail(dt,speed,requestedTurn,contacts,normal,braking);
            if(propped)SettleSteering(dt,normal,contacts,braking);
            Brake=braking?(hardStop?1:.46f):0;
            var reverse=Occupied&&Ready&&inputBrake>0&&!hardStop&&speed<.05f;
            ReverseAge=reverse?ReverseAge+dt:0;
            // Start the wheels on input, independently of the rider's foot animation.
            var pushing=Occupied&&(Ready||Rider)&&push>0&&!braking&&!Dismounting&&CanRide;
            if(pushing&&PushAge<0){
                PushAge=Mathf.Abs(speed)<.35f?0:ValleyCycleReference.PushDuration;
                if(Rider&&PushAge==0&&MountAge<3&&Rider.sound)Rider.sound.SaddleLift(Rider);
                PushPlant=PushAge==0?At(new Vector3(MountSide*.26f,0,-.16f)):null;
            }
            if(PushAge>=0&&PushAge<ValleyCycleReference.PushDuration)PushAge+=dt;
            var hillLoad=Mathf.Clamp01((Motion.Grade-.025f)/.15f);
            // Existing scene values are the calibrated first-gear ratios.
            float ceiling=inputSprint?OpenSprint*sprintSpeed/12.5f:RoadPace*cruiseSpeed/8.6f;
            var topSpeed=Mathf.Max(.1f,ceiling)/(1+2.55f*Mathf.Max(0,Motion.Grade));
            // Take up the chain as the pushing foot moves onto its pedal.
            // Preserve the authored plant, release and the player's controls.
            float transfer=Rider||PushAge>=ValleyCycleReference.PushDuration?effort:0;
            if(roadPilot&&pushing&&transfer==0&&contacts==2&&normal.y>.93f&&
               Mathf.Abs(Steer)<12&&speed>=0&&speed<3){
                transfer=Mathf.SmoothStep(0,1,Mathf.InverseLerp(ValleyCycleReference.PushPedalJoin,
                    ValleyCycleReference.PushDuration,PushAge));
                if(transfer>0&&meters!=null)meters.takeUp+=dt;
            }
            bool effective=pushing&&transfer>0;
            if(contacts==2)RoadGear(dt,speed,topSpeed,effective,braking,normal,transfer);
            var motor=effective?Mathf.Clamp01(1-speed/topSpeed)*(inputSprint?1.65f:1)*Mathf.Max(0,accelerationScale)*(31+26*hillLoad):0;
            // Counter most of the uphill gravity at the two driven tire patches.
            if(motor>0)motor+=Body.mass*.25f*Physics.gravity.magnitude*Mathf.Clamp(Motion.Grade,0,.55f)*
                Mathf.Clamp01((topSpeed-speed)*2)*.94f;
            if(pushing&&!Rider&&(!roadPilot||contacts>0)&&PushAge>.12f&&PushAge<ValleyCycleReference.PushRelease)
                Body.AddForceAtPosition(Forward*Body.mass*1.75f,At(new Vector3(MountSide*.21f,.055f,-.19f)));
            if(reverse&&ReverseAge>.48f)motor=Mathf.Clamp(-.72f-speed,-.8f,0)*38;
            motor*=fitScale*(reverse?1:transfer);
            DriveTorque=motor;
            // Unity gravity supplies downhill acceleration; coasting never applies motor torque.
            for(var i=0;i<2;i++)
            {
                wheels[i].steerAngle=i==0?Steer:0;
                var driveAxis=wheels[i].transform.forward;
                if(wheels[i].GetGroundHit(out var contact))driveAxis=contact.forwardDir;
                var polarity=Vector3.Dot(driveAxis,Forward)>=0?1f:-1f;
                wheels[i].motorTorque=attached[i]?motor*.5f*polarity:0;
                wheels[i].brakeTorque=brakes[i]&&braking&&(speed>.04f||hardStop)?(hardStop?260:49)*(i==0?.64f:.36f)*fitScale:0;
                wheels[i].radius=.25f*Mathf.Lerp(.74f,1,tire[i]);
                wheels[i].wheelDampingRate=.025f+(1-tire[i])*.7f;
                // WheelCollider rpm can be zero while a locked tyre still slides.
                // Apply only the available contact friction, at that tyre patch.
                // Reverse stepping and broken/detached brakes retain zero drag.
                if(attached[i]&&wheels[i].brakeTorque>0&&wheels[i].GetGroundHit(out var gripHit))
                {
                    var axis=gripHit.forwardDir.normalized;
                    var along=Vector3.Dot(Body.linearVelocity,axis);
                    var rimSpeed=Mathf.Abs(wheels[i].rpm)*Mathf.PI*2*wheels[i].radius/60;
                    if(rimSpeed<Mathf.Abs(along)*.25f||Mathf.Abs(along)<.12f)
                    {
                        var share=i==0?.64f:.36f;
                        var stop=(-along/dt-Vector3.Dot(Physics.gravity,axis))*share;
                        var normalLoad=Mathf.Abs(Vector3.Dot(Physics.gravity,gripHit.normal));
                        var limit=(hardStop ? .65f : .32f)*normalLoad*share;
                        var point=gripHit.point;
                        if(propped&&roadBrace){
                            // The WheelCollider already transfers weight under braking.
                            // Applying the locked-rim supplement at road level added
                            // a second, full seated pitch lever and lifted both props.
                            var n=gripHit.normal;
                            float height=Vector3.Dot(Body.worldCenterOfMass-point,n);
                            point+=n*Mathf.Max(0,height-.047f);
                        }
                        Body.AddForceAtPosition(axis*Mathf.Clamp(stop,-limit,limit)*Body.mass,point);
                    }
                }


            }
            // Release the parking brake on the small contacts when a rider takes over.
            for(var i=2;i<4;i++){wheels[i].motorTorque=0;wheels[i].brakeTorque=Occupied?0:Mathf.Abs(speed)<.4f?12:0;}
            if(!Occupied)for(var i=0;i<2;i++)wheels[i].brakeTorque=Mathf.Abs(speed)<.4f?12:0;
            Body.centerOfMass=fitScale*(Occupied?Vector3.Lerp(new Vector3(0,.64f,.045f),new Vector3(0,.53f,.15f),Brake):new Vector3(0,.35f,.02f));
            if(suspensionRider!=(Occupied))ConfigureSuspension(Occupied);
            // A braking rider moves weight back and counters forward pitch.
            // The rear can rise a few degrees; sustained braking must not catapult the rider.
            if(Occupied&&braking&&contacts>0)
            {
                // A braced four-wheel stop uses the fork travel. Never kick
                // the rear crossbar upwards while its wheels are supporting a rider.
                bool braced=propped&&roadBrace;
                var lift=hardStop&&brakes[0]?Mathf.InverseLerp(1.2f,4.5f,speed)*(braced?.85f:7):0;
                var targetUp=Quaternion.AngleAxis(lift,Right)*normal;
                var correction=Vector3.Project(Vector3.Cross(transform.up,targetUp),Right);
                var damping=Vector3.Project(Body.angularVelocity,Right);
                Body.AddTorque(correction*75-damping*16,ForceMode.Acceleration);
                var pitch=Vector3.SignedAngle(normal,transform.up,Right);
                if(!braced&&lift>0&&wheels[0].isGrounded)
                    Body.AddForceAtPosition(transform.up*Body.mass*2.4f*Mathf.Clamp01((9-pitch)/9),At(new Vector3(0,.25f,-.435f)));
            }
            bool sideContact=SideSupport(out var sideNormal);
            if(Occupied&&CanRide&&(contacts>0||sideContact))
            {
                // A single kerb edge under a main wheel should not tip the
                // frame when the outboard wheels are still on the road.
                var rollNormal=contacts>0?normal:sideNormal;
                if((Rider||roadPilot)&&contacts>0&&sideContact)rollNormal=Vector3.Slerp(normal,sideNormal,.36f);
                var rollAxis=Forward;
                bool supported=support;
                float lean=supported?0:Mathf.Clamp(-Steer*.45f,-9,9)*Mathf.InverseLerp(.5f,4,Mathf.Abs(speed));
                var targetUp=Quaternion.AngleAxis(lean,rollAxis)*rollNormal;
                var upright=Vector3.Cross(transform.up,targetUp);
                var rollCorrection=Vector3.Project(upright,rollAxis)*(supported?520:43)-Vector3.Project(Body.angularVelocity,rollAxis)*(supported?40:10);
                Body.AddTorque(rollCorrection,ForceMode.Acceleration);
            }
            // Recover the parked pitch through contact forces; do not hold a wheelie at rest.
            if(contacts>0&&(!Occupied||Mathf.Abs(speed)<2.5f&&!hardStop))
            {
                var correction=Vector3.Cross(transform.up,normal);
                var damping=Body.angularVelocity;
                if(Occupied){correction=Vector3.Project(correction,Right);damping=Vector3.Project(damping,Right);}
                Body.AddTorque(correction*28-damping*9,ForceMode.Acceleration);
            }
            if(Dismounting&&DismountAge>.12f&&contacts>0)Body.AddForce(-Vector3.ProjectOnPlane(Body.linearVelocity,normal)*Body.mass*12);
            float omega=speed/(fitScale*.25f);
            WheelAngle+=omega*dt*Mathf.Rad2Deg;
            // An engineered road hump cannot charge the crest-jump assist.
            float launch=Motion.Crest(dt,!speedTable&&pushing&&PushAge>=ValleyCycleReference.PushDuration&&transform.up.y>.73f,
                speed,slope,wheels[0].isGrounded,wheels[1].isGrounded);
            // The road planner does not request a trick jump. Coast off
            // an ordinary crest with the momentum supplied by the wheels.
            // A real fall still depends on gravity, collisions and tilt.
            if(launch>0){
                if(!roadPilot)Body.AddForce(Vector3.up*Mathf.Max(0,launch-Body.linearVelocity.y),ForceMode.VelocityChange);
                else if(meters!=null&&launch>Body.linearVelocity.y)meters.crests++;
            }
            Motion.Step(dt,Occupied&&Ready,effective,braking,speed);
            CrankAngle=Motion.Phase*Mathf.Rad2Deg;
            if(Mathf.Abs(speed)<.05f&&!pushing){PushAge=-1;PushPlant=null;}
            if(Mathf.Abs(speed)>.12f&&(wheelClock+=Mathf.Abs(speed)*dt)>Mathf.Max(.42f,Mathf.Abs(speed)*.142f)){wheelClock=0;effects.PlayOneShot(roll,Mathf.Min(.23f,Mathf.Abs(speed)*.04f));}
            if(!CanRide&&Occupied)Eject(Mathf.Max(3,Mathf.Abs(speed)),"wheel separated");
            UpdateBeads(dt,omega);
        }
        void Update()
        {
            using var entryAudit=ValleyEntryReview.Measure(8);
            using var frameTimer=new FieldTrace.Measurement("Bicycle.Update");
            HornPressure=Mathf.Lerp(HornPressure,HornHeld?1:0,1-Mathf.Exp(-Time.deltaTime*18));
            SirenPressure=Mathf.Lerp(SirenPressure,SirenHeld?1:0,1-Mathf.Exp(-Time.deltaTime*22));
            if(!siren)return;
            if(pendingTone&&!SirenPlaying&&!SirenBroken)StartTone();
            lightAge+=Time.deltaTime;
            if(beacon)beacon.intensity=SirenPlaying&&Mathf.FloorToInt(lightAge*9)%2==0?2.4f:0;
            if(Part("dome") is {Broken:false} && previousBulb!=beacon.intensity)
            {
                previousBulb=beacon.intensity;
                foreach(var r in domeRenderers)
                {
                    r.GetPropertyBlock(bulbBlock);bulbBlock.SetColor("_EmissionColor",Color.red*(beacon.intensity*.8f));r.SetPropertyBlock(bulbBlock);
                }
            }
        }
        internal Vector3 LiftHub(int index){
            var wheel=wheels[index];
            return wheel.transform.localPosition-Vector3.up*(wheel.suspensionDistance*.5f);
        }
        Vector3 WheelHub(int index){
            if(Body.isKinematic||heldForBoarding)return transform.TransformPoint(LiftHub(index));
            wheels[index].GetWorldPose(out var hub,out _);
            return hub;
        }
        void LateUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("Bicycle.LateUpdate");
            if(!steering||(!Occupied&&!Claim&&restTime>=1&&Body&&Body.IsSleeping()))return;
            steering.localRotation=Quaternion.Euler(0,Steer,0);
            for(int axle=0;axle<2;axle++)
            {
                if(!attached[axle])continue;
                // PhysX does not refresh suspension poses while a tow is kinematic.
                var hub=WheelHub(axle);
                for(int index=0;index<2;index++)
                {
                    var p=Part(axle==0?(index==0?"front_rim":"front_tire"):(index==0?"rear_rim":"rear_tire"));if(p.Detached)continue;
                    p.transform.position=hub;
                    var runout=Mathf.Sin(WheelAngle*Mathf.Deg2Rad*2)*bent[axle]*8;
                    p.transform.localRotation=Quaternion.Euler(-WheelAngle,0,runout);
                    if(index==1)p.transform.localScale=new Vector3(1,Mathf.Lerp(.74f,1,tire[axle]),1);
                }
                for(int side=0;side<2;side++)
                {
                    var p=Part(axle==0?(side==0?"front_caliper_left":"front_caliper_right"):(side==0?"rear_caliper_left":"rear_caliper_right"));if(p.Detached)continue;
                    p.transform.localRotation=Quaternion.Euler(0,0,(side==0?1:-1)*(brakes[axle]?Brake*12:0));
                }
            }
            var crank=Part("crank");if(!crank.Detached)crank.transform.localRotation=Quaternion.Euler(-CrankAngle,0,0);
            for(int side=-1;side<=1;side+=2)
            {
                var p=Part(side>0?"pedal_left":"pedal_right");if(p.Detached)continue;
                p.transform.localPosition=new Vector3(side*.114f,.288f-side*.125f*Mathf.Cos(CrankAngle*Mathf.Deg2Rad),.105f+side*.125f*Mathf.Sin(CrankAngle*Mathf.Deg2Rad));
                var training=Part(side>0?"training_left":"training_right");
                if(!training.Detached){
                    training.transform.position=WheelHub(side>0?3:2);
                    training.transform.localRotation=Quaternion.Euler(-WheelAngle*3,0,0);
                }
                var lever=Part(side>0?"left_lever":"right_lever");
                if(!lever.Detached)lever.transform.localRotation=Quaternion.Euler(0,(side>0?-1:1)*Brake*25,0);
            }
            PressHorn(Time.deltaTime);
            if(Rider)visualRider.Pose(Time.deltaTime);
        }
        // Twenty independent rattle beads per wheel. Clear the valve and the
        // two spokes securing the cat-eye, including on the inside flange.
        static readonly int[] spokeOrder={1,2,3,5,6,7,8,10,11,12,15,16,17,18,20,21,22,24,25,26};
        void ThreadBeads(){
            for(int axle=0;axle<2;axle++){
                var rim=Part(axle==0?"front_rim":"rear_rim");
                for(int i=0;i<spokeOrder.Length;i++){
                    int number=spokeOrder[i];
                    float angle=number*Mathf.PI*2/28;
                    int side=number%2==0?-1:1;
                    float lace=angle+side*.15f;
                    var hub=new Vector3(side*.027f,.029f*Mathf.Cos(lace),-.029f*Mathf.Sin(lace));
                    var end=new Vector3(side*.009f,.199f*Mathf.Cos(angle),-.199f*Mathf.Sin(angle));
                    var node=MountPart(rim.transform,(axle==0?"Front":"Rear")+" sliding spoke bead "+number,
                        5565+2*((i+2*axle)%5)).transform;
                    node.localRotation=Quaternion.FromToRotation(Vector3.right,(end-hub).normalized);
                    beads.Add(new Bead{node=node,rim=rim,hub=hub,line=end-hub,angle=angle,
                        r=Mathf.Cos(angle)>.06f?.041f:Mathf.Cos(angle)<-.06f?.185f:.112f});
                }
            }
        }
        bool beadsVisible;
        void ShowBeads(bool on){
            beadsVisible=on;
            foreach(var b in beads)if(b.node)b.node.gameObject.SetActive(on&&!b.rim.Detached);
        }
        void UpdateBeads(float dt,float omega){
            if(!beadsVisible)return;
            float phase=WheelAngle*Mathf.Deg2Rad;
            float pull=9.81f/fitScale;
            float drag=Mathf.Exp(-dt*2.35f),spin=omega*omega;
            foreach(var b in beads){
                if(!b.node)continue;
                if(!b.rim||b.rim.Detached){
                    if(b.node.gameObject.activeSelf)b.node.gameObject.SetActive(false);
                    continue;
                }
                float force=-pull*Mathf.Cos(b.angle+phase)+spin*b.r;
                b.cooldown=Mathf.Max(0,b.cooldown-dt);
                if(dt>0&&b.v==0&&((force>0&&b.r>=.186f)||(force<0&&b.r<=.04f)))continue;
                b.v=(b.v+force*dt)*drag;
                float next=b.r+b.v*dt;
                b.r=Mathf.Clamp(next,.04f,.186f);
                if(next!=b.r){
                    float impact=Mathf.Abs(b.v);
                    if(impact>.25f&&b.cooldown==0&&Mathf.Abs(omega)>.12f&&Time.time>=nextBeadSound){
                        effects.PlayOneShot(clack,Mathf.Clamp(impact*.074f,.035f,.21f));
                        b.cooldown=.11f;
                        nextBeadSound=Time.time+.027f;
                    }
                    b.v=impact<.35f||spin*b.r>pull*1.16f?0:-b.v*.16f;
                }
                b.node.localPosition=b.hub+b.line*((b.r-.029f)/.17f);
            }
        }
        float nextBeadSound;
        public void PartHit(ValleyBicyclePart p,float damage,Vector3 at,Vector3 impulse)
        {
            if(ResultLocked||!p||p.Detached)return;
            restTime=0;if(Body)Body.WakeUp();
            var axle=p.key.StartsWith("front")?0:p.key.StartsWith("rear")?1:-1;
            bool intact=!p.Broken;
            p.Receive(damage,at,impulse);
            if(intact&&p.key=="frame"&&p.Broken){
                if(Occupied)Eject(Mathf.Clamp(Mathf.Abs(Speed)*.7f+impulse.magnitude*.28f,3,9),"frame");
                for(int i=0;i<2;i++){
                    var rim=Part(i==0?"front_rim":"rear_rim");
                    if(!rim.Detached)rim.Detach(impulse+UnityEngine.Random.insideUnitSphere*3);
                    DetachWheel(i,impulse);
                }
                foreach(var part in parts)if(part&&!part.Detached&&part.kind=="plastic")part.Receive(part.maximum,at,impulse);
            }
            if(axle>=0)
            {
                if(p.key.EndsWith("_tire"))tire[axle]=Mathf.Clamp(p.Health/p.maximum,.12f,1);
                if(p.key.EndsWith("_rim"))bent[axle]=1-p.Health/p.maximum;
                if(p.kind=="brake"&&p.Broken)brakes[axle]=false;
            }
            if(p.Broken&&p.kind=="siren"){SirenBroken=true;ReleaseSiren();StopSiren();}
            if(p.Detached&&p.key.EndsWith("_rim"))DetachWheel(axle,impulse);
            if(p.Detached&&p.key is ("training_left" or "training_right"))
                wheels[p.key=="training_left"?3:2].enabled=false;
        }
        void DetachWheel(int axle,Vector3 impulse)
        {
            if(axle<0||!attached[axle])return;attached[axle]=false;wheels[axle].enabled=false;
            var tirePart=Part((axle==0?"front":"rear")+"_tire");
            tirePart.Detach(impulse);
        }
        internal int HardContacts {get;private set;}
        // Called only by the instrumented 5 Hz observer.
        internal bool SteepWheel(){
            for(int i=0;i<2;i++)if(attached[i]&&wheels[i].GetGroundHit(out var patch)&&
                patch.normal.y>.55f&&Mathf.Abs(Vector3.Dot(Forward,Vector3.up))>.06f&&patch.normal.y<.995f)return true;
            return false;
        }
        // Detached wheels expire independently of the frame. Keep only the
        // closest three surviving pieces, without sorting or copying contacts.
        readonly ValleyBicyclePart[] nearestDamage=new ValleyBicyclePart[3];
        readonly float[] damageDistances=new float[3];
        void HitNearest(Vector3 at,float damage,Vector3 impulse){
            int count=0;
            foreach(var p in parts){
                if(!p||p.Detached||p.kind=="rider"||!p.gameObject.activeSelf||
                    p.key.StartsWith("bead_",System.StringComparison.Ordinal))continue;
                float distance=(p.transform.position-at).sqrMagnitude;
                int i=count;
                while(i>0&&distance<damageDistances[i-1]){
                    if(i<3){
                        damageDistances[i]=damageDistances[i-1];
                        nearestDamage[i]=nearestDamage[i-1];
                    }
                    i--;
                }
                if(i==3)continue;
                nearestDamage[i]=p;
                damageDistances[i]=distance;
                count=Mathf.Min(3,count+1);
            }
            for(int i=0;i<count;i++)PartHit(nearestDamage[i],damage,at,impulse);
        }

        void OnCollisionEnter(Collision collision)
        {
            using var frameTimer=new FieldTrace.Measurement("Bicycle.OnCollisionEnter");
            using var elapsedContact=new FieldTrace.Measurement("ValleyBicycle.contact");
            if(ResultLocked||collision.contactCount==0||collision.collider.GetComponentInParent<ValleyRiderRagdoll>()||
               ValleyTrafficImpact.LooseWalker(collision.collider))return;
            bool walker=ValleyTrafficImpact.Walker(collision.collider);
            float closing=0;
            int peak=0;
            for(int i=0;i<collision.contactCount;i++){
                var contactSpeed=Mathf.Abs(Vector3.Dot(collision.relativeVelocity,collision.GetContact(i).normal));
                if(contactSpeed>closing){peak=i;closing=contactSpeed;}
            }
            if((Rider||Pilot)&&closing>=2.55f){
                var incoming=Vector3.ProjectOnPlane(rollingBeforeContact,Vector3.up);
                var game=Rider?Rider:Pilot.TrafficGame;
                float approach=Mathf.Max(0,-Vector3.Dot(incoming,collision.GetContact(peak).normal));
                ValleyTrafficImpact.Hit(game,Pilot,Rider,collision.collider,transform.position,
                    incoming.normalized,approach,"B");
            }
            // A glancing or non-hostile pedestrian contact must not be
            // charged again as a wall hit to the frame, rim and rider.
            if(walker||closing<1.8f)return;
            if(WheelStep(collision,peak,closing))return;
            var impactPoint=collision.GetContact(peak).point;
            var travel=Vector3.ProjectOnPlane(rollingBeforeContact,Vector3.up);
            if(travel.sqrMagnitude>2.4f&&CycleBreach(collision.collider,impactPoint,travel.normalized,closing))return;
            if(Time.time<crashAt)return;
            struckUntil=Time.time+.21f;
            if(Rider&&Rider.sound)Rider.sound.BodyCheck(Rider,closing);
            if(ValleyQuarter.Live&&collision.contactCount>0&&collision.collider is BoxCollider&&
                collision.collider.TryGetComponent<ValleyLotPiece>(out var parked)){
                var map=Rider?Rider.Facilities:Pilot?Pilot.RoadFacility:null;
                if(map)parked.parent.Crumple(map,parked.slot,Mathf.Min(.65f,closing*.063f),collision.GetContact(0).point,Forward);
            }
            if(Pilot){HardContacts++;Pilot.RecordRoadImpact(collision);}
            crashAt=Time.time+.21f;effects.PlayOneShot(crash,Mathf.Clamp01(closing/6));
            {
                var contact=collision.GetContact(peak);
                var local=transform.InverseTransformPoint(contact.point);
                float load=closing*Mathf.SmoothStep(.12f,1,Mathf.InverseLerp(1.8f,4.4f,closing));
                HitNearest(contact.point,load*16/3,collision.relativeVelocity*.6f);
                var axle=local.z<0?"front":"rear";
                PartHit(Part(axle+"_rim"),load*11,contact.point,collision.relativeVelocity);
                if(local.y>.46f)PartHit(Part("basket"),load*12,contact.point,collision.relativeVelocity);
                if(Occupied&&closing>4.4f)Eject(closing,"collision");
            }
        }
        public void Eject(float strength,string cause,Vector3? blastOrigin=null)
        {
            if(ResultLocked&&(blastOrigin.HasValue||cause is "projectile" or "water" or "wheel separated" or "collision" or "frame"))return;
            if(Pilot){
                Pilot.BikeCrash(Body.linearVelocity+Vector3.up*2,strength);
                Body.AddTorque(Forward*3,ForceMode.VelocityChange);
                return;
            }
            if(!Rider)return;var rider=Rider;var forwardSpeed=Mathf.Max(0,Vector3.Dot(Body.linearVelocity,Forward));
            var direction=blastOrigin.HasValue
                ? Vector3.ProjectOnPlane(transform.position-blastOrigin.Value,Vector3.up).normalized : Forward;
            if(direction.sqrMagnitude<.01f)direction=Forward;
            var velocity=Body.linearVelocity+direction*Mathf.Clamp(strength*.48f+forwardSpeed*.22f,1.4f,5)
                +Vector3.up*Mathf.Clamp(strength*.41f,1.5f,4.8f);
            rider.BicycleEject(this,velocity,strength,cause);Dismount();
        }
        internal Mesh MeshOf(string key)=>Part(key).GetComponentInChildren<MeshFilter>(true).sharedMesh;
        internal Material MaterialOf(string key)=>Part(key).GetComponentInChildren<Renderer>(true).sharedMaterial;
        static readonly Dictionary<string,AudioClip> sharedEffects=new();
        static AudioClip Noise(string name,float duration,int seed,float volume,float cutoff)
        {
            if(sharedEffects.TryGetValue(name,out var cached)&&cached)return cached;
            var rate=22050;var data=new float[Mathf.CeilToInt(duration*rate)];var rng=new System.Random(seed);float filtered=0;
            for(var i=0;i<data.Length;i++){filtered=Mathf.Lerp(filtered,(float)rng.NextDouble()*2-1,cutoff/rate);data[i]=filtered*volume*Mathf.Exp(-i/(duration*rate)*6);}
            var clip=AudioClip.Create(name,data.Length,1,rate,false);clip.SetData(data,0);sharedEffects[name]=clip;return clip;
        }
        static AudioClip Tone(string name,float duration,float hz,float volume)
        {
            if(sharedEffects.TryGetValue(name,out var cached)&&cached)return cached;
            var rate=22050;var data=new float[Mathf.CeilToInt(duration*rate)];
            for(var i=0;i<data.Length;i++){var t=(float)i/rate;var f=hz*(1-.23f*t/duration);data[i]=(Mathf.Sin(t*f*Mathf.PI*2)+.35f*Mathf.Sin(t*f*Mathf.PI*4))*volume*Mathf.Sin(Mathf.PI*t/duration);}
            var clip=AudioClip.Create(name,data.Length,1,rate,false);clip.SetData(data,0);sharedEffects[name]=clip;return clip;
        }
    }
}
