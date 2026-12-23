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
        float inputForward,inputTurn,inputBrake,crashAt,reverseClock,lightAge,wheelClock,hornClock;
        bool inputHard,inputSprint;
        Renderer[] domeRenderers;MaterialPropertyBlock bulbBlock;float previousBulb=-1;
        readonly float[] tire={1,1},bent={0,0};
        readonly bool[] brakes={true,true},attached={true,true};
        readonly List<Bead> beads=new();
        sealed class Bead {public Transform node;public int axle;public float angle,r,v,cooldown;}

        bool suspensionRider;
        void ConfigureSuspension(bool mounted)
        {
            suspensionRider=mounted;Body.mass=mounted?79:18;
            for(var i=0;i<4;i++)
            {
                var spring=wheels[i].suspensionSpring;
                spring.spring=i<2?(mounted?12000:2600):(mounted?2600:650);
                spring.damper=i<2?(mounted?750:180):(mounted?180:60);
                spring.targetPosition=.5f;wheels[i].suspensionSpring=spring;
            }
        }


        void Start()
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
            for(int axle=0;axle<2;axle++)for(var i=0;i<20;i++)
            {
                var source=byKey["bead_"+i%5];
                var node=Instantiate(source.gameObject,transform).transform;
                node.name=(axle==0?"Front":"Rear")+" sliding spoke bead "+i;
                foreach(var c in node.GetComponents<Collider>())Destroy(c);
                Destroy(node.GetComponent<ValleyBicyclePart>());
                node.gameObject.SetActive(true);
                beads.Add(new Bead{node=node,axle=axle,angle=i*Mathf.PI*2/28,r=.05f+i%5*.027f});
            }
            foreach(var p in parts)if(p.key.StartsWith("bead_")||p.key.StartsWith("rider_"))p.gameObject.SetActive(false);
            var palette=new[]{new Color(.78f,.11f,.14f),new Color(.93f,.78f,.14f),new Color(.12f,.48f,.75f),new Color(.2f,.63f,.38f)};
            foreach(var key in new[]{"training_left","training_right"})
            {
                var color=palette[UnityEngine.Random.Range(0,palette.Length)];
                foreach(var filter in Part(key).GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.mesh;var colors=mesh.colors;
                    for(var i=0;i<colors.Length;i++)if(colors[i].maxColorComponent>.45f)colors[i]=color;
                    mesh.colors=colors;
                }
            }
            MountBasket();
            domeRenderers=byKey["dome"].GetComponentsInChildren<Renderer>();
            visualRider=gameObject.AddComponent<ValleyBicycleRider>();visualRider.Bind(this);
        }
        AudioSource Source(string name,float volume)
        {
            var n=new GameObject(name);n.transform.SetParent(transform,false);n.transform.localPosition=new Vector3(0,.8f,-.3f);
            var a=n.AddComponent<AudioSource>();a.spatialBlend=1;a.minDistance=2;a.maxDistance=38;a.rolloffMode=AudioRolloffMode.Logarithmic;a.volume=volume;a.playOnAwake=false;return a;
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
        internal void LaunchFromHQ(){
            heldForBoarding=false;Body.constraints=RigidbodyConstraints.None;
            Body.WakeUp();
            MountAge=ValleyCycleReference.MountDuration+1;
            Body.linearVelocity=Forward*4.6f;
            Input(1,0,false,false,false,false,true);
        }
        public void BeginDismount(float side){ExitPose=ValleyCycleReference.Evaluate(this);MountSide=side;DismountAge=0;StopControls();}
        public void CancelDismount(){DismountAge=-1;}
        public void Dismount()
        {
            DismountAge=-1;StopControls();Rider=null;visualRider.Hide();
        }
        public void StopControls(){ReleaseSiren();HornHeld=false;inputForward=inputTurn=inputBrake=0;inputHard=false;}
        public void Input(float forward,float turn,bool soft,bool hard,bool h,bool j,bool sprint=false)
        {
            if(Dismounting){inputForward=inputTurn=inputBrake=0;inputHard=true;return;}
            inputSprint=sprint;inputForward=forward;inputTurn=turn;inputBrake=soft?1:0;inputHard=hard;
            if(h&&!SirenHeld)PressSiren();else if(!h&&SirenHeld)ReleaseSiren();
            if(j&&!HornHeld&&!Part("horn").Broken){effects.PlayOneShot(horn,.7f);hornClock=.23f;}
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
        float restTime;
        void FixedUpdate()
        {
            var dt=Time.fixedDeltaTime;
            if(!Body||Body.isKinematic||wheels==null||wheels.Length<4)return;
            if(!Occupied&&!Claim&&restTime>=1&&Body.IsSleeping())return;
            if(Pilot&&Pilot.DeepCycle(transform.position)){
                StopControls();Eject(4,"water");return;
            }
            if(Occupied)MountAge+=dt;
            if(heldForBoarding){
                if(Pilot&&!Ready)return;
                heldForBoarding=false;Body.constraints=RigidbodyConstraints.None;Body.WakeUp();
            }
            if(Dismounting){DismountAge+=dt;inputForward=inputTurn=inputBrake=0;inputHard=true;}
            // Contact normals distinguish a road grade from brake-induced rear lift.
            var normal=Vector3.zero;var contacts=0;float slope=0;
            for(var i=0;i<2;i++)if(attached[i]&&wheels[i].GetGroundHit(out var ground)){normal+=ground.normal;contacts++;}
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
            float turnLimit=Mathf.Lerp(35,15,Mathf.InverseLerp(2.4f,8,Mathf.Abs(speed)));
            Steer=Mathf.Lerp(Steer,inputTurn*turnLimit,1-Mathf.Exp(-dt*10));
            var braking=Occupied&&Ready&&(inputBrake>0||inputHard);
            Brake=braking?(inputHard?1:.46f):0;
            var reverse=Occupied&&Ready&&inputBrake>0&&!inputHard&&speed<.05f;
            ReverseAge=reverse?ReverseAge+dt:0;
            // Start the wheels on input, independently of the rider's foot animation.
            var pushing=Occupied&&(Ready||Rider)&&inputForward>0&&!braking&&!Dismounting&&CanRide;
            if(pushing&&PushAge<0){
                PushAge=Mathf.Abs(speed)<.35f?0:ValleyCycleReference.PushDuration;
                PushPlant=PushAge==0?At(new Vector3(MountSide*.26f,0,-.16f)):null;
            }
            if(PushAge>=0&&PushAge<ValleyCycleReference.PushDuration)PushAge+=dt;
            var hillLoad=Mathf.Clamp01((Motion.Grade-.025f)/.15f);
            var topSpeed=1.28f*Mathf.Max(.1f,inputSprint?sprintSpeed:cruiseSpeed)/(1+1.15f*Mathf.Max(0,Motion.Grade));
            var motor=pushing&&(Rider||PushAge>=ValleyCycleReference.PushDuration)?Mathf.Clamp01(1-speed/topSpeed)*(inputSprint?1.65f:1)*Mathf.Max(0,accelerationScale)*(31+26*hillLoad):0;
            // Counter most of the uphill gravity at the two driven tire patches.
            if(motor>0)motor+=Body.mass*.25f*Physics.gravity.magnitude*Mathf.Clamp(Motion.Grade,0,.55f)*
                Mathf.Clamp01((topSpeed-speed)*2)*.94f;
            if(pushing&&!Rider&&PushAge>.12f&&PushAge<ValleyCycleReference.PushRelease)
                Body.AddForceAtPosition(Forward*Body.mass*1.75f,At(new Vector3(MountSide*.21f,.055f,-.19f)));
            if(reverse&&ReverseAge>.48f)motor=Mathf.Clamp(-.72f-speed,-.8f,0)*38;
            DriveTorque=motor;
            // Unity gravity supplies downhill acceleration; coasting never applies motor torque.
            for(var i=0;i<2;i++)
            {
                wheels[i].steerAngle=i==0?Steer:0;
                var driveAxis=wheels[i].transform.forward;
                if(wheels[i].GetGroundHit(out var contact))driveAxis=contact.forwardDir;
                var polarity=Vector3.Dot(driveAxis,Forward)>=0?1f:-1f;
                wheels[i].motorTorque=attached[i]?motor*.5f*polarity:0;
                wheels[i].brakeTorque=brakes[i]&&braking&&(speed>.04f||inputHard)?(inputHard?260:49)*(i==0?.64f:.36f):0;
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
                        var limit=(inputHard ? .65f : .32f)*normalLoad*share;
                        Body.AddForceAtPosition(axis*Mathf.Clamp(stop,-limit,limit)*Body.mass,gripHit.point);
                    }
                }


            }
            // Release the parking brake on the small contacts when a rider takes over.
            for(var i=2;i<4;i++){wheels[i].motorTorque=0;wheels[i].brakeTorque=Occupied?0:Mathf.Abs(speed)<.4f?12:0;}
            if(!Occupied)for(var i=0;i<2;i++)wheels[i].brakeTorque=Mathf.Abs(speed)<.4f?12:0;
            Body.centerOfMass=Occupied?Vector3.Lerp(new Vector3(0,.64f,.045f),new Vector3(0,.53f,.15f),Brake):new Vector3(0,.35f,.02f);
            if(suspensionRider!=(Occupied))ConfigureSuspension(Occupied);
            // A braking rider moves weight back and counters forward pitch.
            // The rear can rise a few degrees; sustained braking must not catapult the rider.
            if(Occupied&&braking&&contacts>0)
            {
                var lift=inputHard&&brakes[0]?Mathf.InverseLerp(1.2f,4.5f,speed)*7:0;
                var targetUp=Quaternion.AngleAxis(lift,Right)*normal;
                var correction=Vector3.Project(Vector3.Cross(transform.up,targetUp),Right);
                var damping=Vector3.Project(Body.angularVelocity,Right);
                Body.AddTorque(correction*75-damping*16,ForceMode.Acceleration);
                var pitch=Vector3.SignedAngle(normal,transform.up,Right);
                if(lift>0&&wheels[0].isGrounded)
                    Body.AddForceAtPosition(transform.up*Body.mass*2.4f*Mathf.Clamp01((9-pitch)/9),At(new Vector3(0,.25f,-.435f)));
            }
            if(Occupied&&CanRide&&contacts>0)
            {
                // Outriggers follow road camber. Only a stripped two-wheeler banks into turns.
                var rollAxis=Forward;
                bool supported=!Part("training_left").Detached||!Part("training_right").Detached;
                float lean=supported?0:Mathf.Clamp(-Steer*.45f,-9,9)*Mathf.InverseLerp(.5f,4,Mathf.Abs(speed));
                var targetUp=Quaternion.AngleAxis(lean,rollAxis)*normal;
                var upright=Vector3.Cross(transform.up,targetUp);
                var rollCorrection=Vector3.Project(upright,rollAxis)*(supported?520:43)-Vector3.Project(Body.angularVelocity,rollAxis)*(supported?40:10);
                Body.AddTorque(rollCorrection,ForceMode.Acceleration);
            }
            // Recover the parked pitch through contact forces; do not hold a wheelie at rest.
            if(contacts>0&&(!Occupied||Mathf.Abs(speed)<2.5f&&!inputHard))
            {
                var correction=Vector3.Cross(transform.up,normal);
                var damping=Body.angularVelocity;
                if(Occupied){correction=Vector3.Project(correction,Right);damping=Vector3.Project(damping,Right);}
                Body.AddTorque(correction*28-damping*9,ForceMode.Acceleration);
            }
            if(Dismounting&&DismountAge>.12f&&contacts>0)Body.AddForce(-Vector3.ProjectOnPlane(Body.linearVelocity,normal)*Body.mass*12);
            WheelAngle+=speed/.25f*dt*Mathf.Rad2Deg;
            float launch=Motion.Crest(dt,pushing&&PushAge>=ValleyCycleReference.PushDuration&&transform.up.y>.73f,
                speed,slope,wheels[0].isGrounded,wheels[1].isGrounded);
            if(launch>0)Body.AddForce(Vector3.up*Mathf.Max(0,launch-Body.linearVelocity.y),ForceMode.VelocityChange);
            Motion.Step(dt,Occupied&&Ready,pushing&&(Rider||PushAge>=ValleyCycleReference.PushDuration),braking,speed);
            CrankAngle=Motion.Phase*Mathf.Rad2Deg;
            if(Mathf.Abs(speed)<.05f&&!pushing){PushAge=-1;PushPlant=null;}
            if(Mathf.Abs(speed)>.12f&&(wheelClock+=Mathf.Abs(speed)*dt)>.42f){wheelClock=0;effects.PlayOneShot(roll,Mathf.Min(.23f,Mathf.Abs(speed)*.04f));}
            if(!CanRide&&Occupied)Eject(Mathf.Max(3,Mathf.Abs(speed)),"wheel separated");
            UpdateBeads(dt,speed/.25f);
        }
        void Update()
        {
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
            if(!Part("button").Detached)Part("button").transform.localPosition=Part("button").RestPosition+Vector3.down*(SirenHeld ? .005f : 0);
            var hornPart=Part("horn");
            if(!hornPart.Detached)hornPart.transform.localScale=new Vector3(1,HornHeld ? .74f : 1,1);
            if(Rider)visualRider.Pose(Time.deltaTime);
        }
        void UpdateBeads(float dt,float omega)
        {
            if((finish??IndexFit.Cycle)[5]!=0)return;
            foreach(var b in beads)
            {
                var a=b.angle+WheelAngle*Mathf.Deg2Rad;
                var rimPart=Part(b.axle==0?"front_rim":"rear_rim");
                if(rimPart.Detached){b.node.gameObject.SetActive(false);continue;}
                b.v=(b.v+(-9.81f*Mathf.Cos(a)+omega*omega*b.r)*dt)*Mathf.Exp(-dt*1.8f);
                b.r+=b.v*dt;b.cooldown=Mathf.Max(0,b.cooldown-dt);
                var stop=Mathf.Clamp(b.r,.04f,.186f);
                if(stop!=b.r)
                {
                    if(Mathf.Abs(b.v)>.25f&&b.cooldown==0&&Mathf.Abs(omega)>.12f)
                    {effects.PlayOneShot(clack,Mathf.Clamp(Mathf.Abs(b.v)*.12f,.03f,.3f));b.cooldown=.08f;}
                    b.r=stop;b.v*=-.16f;
                }
                var number=Mathf.RoundToInt(b.angle*28/(Mathf.PI*2))%28;
                var side=number%2==0?-1:1;var lace=b.angle+side*.15f;
                var hub=new Vector3(side*.027f,.029f*Mathf.Cos(lace),.029f*Mathf.Sin(lace));
                var end=new Vector3(side*.009f,.199f*Mathf.Cos(b.angle),.199f*Mathf.Sin(b.angle));
                var local=Vector3.Lerp(hub,end,Mathf.InverseLerp(.029f,.199f,b.r));
                var rim=rimPart.transform;
                b.node.position=rim.TransformPoint(new Vector3(local.x,local.y,-local.z));
                var line=end-hub;line.z=-line.z;
                b.node.rotation=rim.rotation*Quaternion.FromToRotation(Vector3.right,line.normalized);
            }
        }
        public void PartHit(ValleyBicyclePart p,float damage,Vector3 at,Vector3 impulse)
        {
            if(!p||p.Detached)return;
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
        }
        void DetachWheel(int axle,Vector3 impulse)
        {
            if(axle<0||!attached[axle])return;attached[axle]=false;wheels[axle].enabled=false;
            var tirePart=Part((axle==0?"front":"rear")+"_tire");
            tirePart.Detach(impulse);
        }
        internal int HardContacts {get;private set;}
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
            if(Time.time<crashAt||collision.collider.GetComponentInParent<ValleyRiderRagdoll>())return;
            float impact=collision.relativeVelocity.magnitude;
            if(Occupied&&impact>3.4f){
                var victim=collision.collider.GetComponentInParent<ValleyCharacterDemo>();
                if(victim&&victim!=Pilot)victim.BikeCrash(Forward*impact+Vector3.up*2,impact);
                var walker=collision.collider.GetComponentInParent<ValleyPlayer>();
                if(walker&&walker!=Rider)walker.RunOver(Pilot,transform.position,impact);
            }
            float closing=0;
            for(int i=0;i<collision.contactCount;i++)
                closing=Mathf.Max(closing,Mathf.Abs(Vector3.Dot(collision.relativeVelocity,collision.GetContact(i).normal)));
            if(closing<1.8f)return;
            if(Pilot)HardContacts++;
            crashAt=Time.time+.21f;effects.PlayOneShot(crash,Mathf.Clamp01(closing/6));
            {
                var contact=collision.GetContact(0);
                var local=transform.InverseTransformPoint(contact.point);
                HitNearest(contact.point,closing*16/3,collision.relativeVelocity*.6f);
                var axle=local.z<0?"front":"rear";
                PartHit(Part(axle+"_rim"),closing*11,contact.point,collision.relativeVelocity);
                if(local.y>.46f)PartHit(Part("basket"),closing*12,contact.point,collision.relativeVelocity);
                if(Occupied&&closing>4.4f)Eject(closing,"collision");
            }
        }
        public void Eject(float strength,string cause,Vector3? blastOrigin=null)
        {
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
