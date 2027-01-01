using UnityEngine;

namespace ValleyCamcorder
{
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class ValleyPlayer : MonoBehaviour
    {
        enum Gesture { Idle, Reach, Carry, Use, Lower, Throw }

        internal struct Controls
        {
            public Vector2 move, look;
            public bool run, crouch, jump, jumpHeld, z, range, hand, interact, interactHeld, toss,sirenHeld,hornHeld,rearView,melee,carryStyle,
                reload, reloadHeld, inspect, examine, motor, trigger, triggerHeld, aim, freeze;
            public int slot;
        }

        public ValleyWorld world;
        public Camera view;
        internal float GaitStepDistance { get; private set; }=.91f;
        internal static readonly bool WeightStep=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--legacy-step")<0;
        internal float FootClock { get; private set; }
        internal bool DriveContacts { get; private set; }
        internal int StepCue { get; private set; }
        float stepSpan;
        internal ValleyGrade groundGrade;
        // Reuse the same floor query that selects the sound and step material.
        // The moving body is sampled after collision resolution, not from input.
        void ReadGrade(Vector3 delta,float dt,RaycastHit hit,bool stairs,bool enabled){
            if(!enabled){groundGrade=default;return;}
            groundGrade.Follow(delta,dt,hit.normal,body.isGrounded&&hit.collider&&hit.collider!=body,stairs);
        }
        // Drive the visible shoe and the sound from actual horizontal travel.
        // Movement, camera sway and handling continue to use their own clocks.
        int ReadContact(float travel,float dt,bool onStairs,bool active)
        {
            DriveContacts=WeightStep&&active&&dt>0&&travel<1;
            if(!DriveContacts){
                if(WeightStep&&travel<1&&travel>.07f*dt)
                    FootClock=Mathf.Repeat(FootClock+travel/GaitStepDistance,2);
                stepSpan=0;
                return -1;
            }
            float speed=travel/dt;
            float desired=speed<=2.75f?Mathf.Lerp(.32f,.748f,Mathf.InverseLerp(.24f,2.75f,speed)):
                Mathf.Lerp(.748f,1.064f,Mathf.InverseLerp(2.75f,5.05f,speed));
            // Below a jog a shorter step allows this rig to keep one sole on the
            // ground. The two lines keep footfalls monotone in speed. At 2.4 m/s
            // and up, including sprints, the original distance still wins.
            desired=Mathf.Min(desired,Mathf.Max(.147f+.17f*speed,.011f+.2825f*speed));
            if(onStairs)desired*=.84f;
            else{
                desired*=groundGrade.StepScale(Mathf.InverseLerp(1.45f,3.45f,speed));
                // Preserve a brief double-support interval when walking
                // slowly, including a short downhill acceleration.
                float walk=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.43f,1.82f,speed));
                float limit=ValleyNajin.WalkReach*ValleyNajin.ChildScale*groundGrade.ReachScale/.515f;
                desired=Mathf.Lerp(desired,Mathf.Min(desired,limit),walk);
            }
            stepSpan=stepSpan>0?Mathf.MoveTowards(stepSpan,desired,dt*2.65f):desired;
            GaitStepDistance=stepSpan;
            float prior=FootClock;
            FootClock=Mathf.Repeat(prior+travel/stepSpan,2);
            bool crossed=(prior<1)!=(FootClock<1);
            return crossed?1:0;
        }
        public ValleyHands hands;
        public ValleyAudio sound;
        public GameObject toy;
        public ValleyTarget[] targets;
        [Tooltip("Enable the animation fixture during character reviews.")]
        public bool animationTest;
        public LayerMask interactionMask = Physics.DefaultRaycastLayers;
        public string Prompt { get; private set; } = "";
        public bool InRange => !Staging&&(schoolRange || (world.Map != null && world.Map.InRange(transform.position)));
        public ValleyEquipment Equipment { get; private set; }
        public ValleyResupply Resupply { get; private set; }
        internal ValleyMapInteractions Facilities { get; private set; }
        internal ValleyWater Water { get; private set; }
        public bool Underwater { get; private set; }
        internal float StrokeCycle=>swimPhase/(2*Mathf.PI);
        internal float LookElevation=>pitch;
        internal float CrawlCamera {get;private set;}
        internal float CrawlCycle {get;private set;}
        readonly RaycastHit[] proneHits=new RaycastHit[16];
        internal bool CrawlGround(Vector3 at,out Vector3 point,out Vector3 normal){
            normal=Vector3.up;point=at;point.y=transform.position.y;
            var start=at;
            start.y=Mathf.Max(at.y,transform.position.y)+.32f;
            int count=Physics.RaycastNonAlloc(start,Vector3.down,proneHits,.88f,interactionMask,QueryTriggerInteraction.Ignore);
            float best=1;
            Transform prop=Equipment!=null?Equipment.PresentationRoot:null;
            for(int i=0;i<count;i++){
                var hit=proneHits[i];
                if(hit.normal.y<.53f||hit.distance>=best||hit.collider==body||hit.transform.IsChildOf(transform)||
                   (prop&&hit.transform.IsChildOf(prop))||hit.point.y-transform.position.y>.31f)continue;
                point=hit.point;normal=hit.normal;best=hit.distance;
            }
            return best<1;
        }
        // Clamp the forward eye offset against the room a head actually has.
        // A prone eye lies ahead of the controller, even at zero crawl speed.
        // Ease only the release. Damping the limit itself could put the camera
        // through the far face of a thin wall for a frame or two.
        float eyeRetraction;
        void ProtectEye(ref Vector3 eye,float dt){
            if(seated||Swimming||Car||Bicycle||eye.z<.001f){eyeRetraction=0;return;}
            Vector3 ahead=transform.forward,origin=transform.position+Vector3.up*eye.y+transform.right*eye.x;
            float margin=Prone?.162f:.104f;
            int count=Physics.SphereCastNonAlloc(origin,.053f,ahead,proneHits,eye.z+margin,
                interactionMask,QueryTriggerInteraction.Ignore);
            float room=eye.z;
            for(int i=0;i<count;i++){
                var h=proneHits[i];
                if(h.normal.y>.68f||h.collider==body||h.transform.IsChildOf(transform)||
                   Vector3.Dot(ahead,h.normal)>-.07f)continue;
                room=Mathf.Min(room,Mathf.Max(0,h.distance-margin));
            }
            eyeRetraction=Mathf.Max(eye.z-room,Mathf.MoveTowards(eyeRetraction,0,dt*1.95f));
            eye.z=Mathf.Max(0,eye.z-eyeRetraction);
        }
        internal float DivePitch=>Diving?Mathf.Clamp(pitch,-38,38):0;
        internal bool HandsFreeInWater=>Swimming&&!held&&!toyDrawn;
        public bool Swimming { get; private set; }
        public bool Diving { get; private set; }
        public bool Prone { get; private set; }
        public ValleyFixture Seated=>seated;
        public bool Paused { get; private set; }
        internal int LastPauseFrame {get;private set;}=-1;
        public bool PlaybackStarted { get; private set; }
        public float TapeTime => life;
        public string Location { get; private set; }="SANDBAR";
        public float DoorProgress => gesture==Gesture.Use && task && task.kind=="door" && !releaseUse
            ? Mathf.Clamp01(moment/.48f) : 0;
        ValleyNajin earRig;
        internal bool FitThirdPersonShot=>earRig&&earRig.isActiveAndEnabled&&earRig.ThirdPersonView;
        float passStart=-10,passGain,nextBulletPass,nextRocketPass;
        internal float PassTint {
            get {
                float t=Time.time-passStart;
                return passGain*Mathf.SmoothStep(0,1,t/.035f)*(1-Mathf.SmoothStep(0,1,(t-.035f)/.32f));
            }
        }
        internal bool NearPass(Vector3 start,Vector3 delta,float limit,bool rocket){
            if(!view||!sound||Health<=0||delta.sqrMagnitude<1e-10f||limit<=0)return false;
            // Test the actual segment, clipped at the first obstruction, once per projectile.
            if(!earRig)earRig=GetComponent<ValleyNajin>();
            var eye=earRig&&earRig.Joints!=null&&earRig.Joints.Length>2&&earRig.Joints[2]?
                earRig.Joints[2].position:view.transform.position;
            var u=Vector3.Dot(eye-start,delta)/delta.sqrMagnitude;
            if(u<0||u>=limit)return false;
            var at=start+delta*u;
            var offset=at-eye;
            float range=rocket?3.45f:2.2f,d=offset.magnitude;
            if(d<.14f||d>range)return false;
            if(Physics.Raycast(eye,offset.normalized,out var wall,d,interactionMask,QueryTriggerInteraction.Ignore)
                &&!wall.transform.IsChildOf(transform))return false;
            if(Time.time<(rocket?nextRocketPass:nextBulletPass))return true;
            if(rocket)nextRocketPass=Time.time+.32f;else nextBulletPass=Time.time+.115f;
            float gain=1-Mathf.SmoothStep(0,1,d/range);
            sound.WorldCue(rocket?"RocketPass":"flyby",view.transform.position+offset.normalized*Mathf.Min(d,1.6f),Mathf.Lerp(.19f,.89f,gain),delta.normalized);
            sound.Passage(this,rocket,gain);
            if(Time.time-passStart>.13f){
                passStart=Time.time;passGain=(rocket?.19f:.14f)*gain;
            }
            return true;
        }
        public float DamageTint => Mathf.SmoothStep(0,1,Mathf.Clamp01((flashUntil-life)/.47f));
        public bool Rewinding => rewindTime>0;
        public float Air { get; private set; }=20;
        public int Health { get; private set; }=100;
        public float RangeTime => rangeEnd>0 ? rangeEnd : Mathf.Max(0,life-rangeStart);
        public ValleyFixture Held => held;
        public int MarkedCount { get { int count=0; foreach(var target in targets) if(target.Marked) count++; return count; } }

        CharacterController body;
        Gesture gesture;
        ValleyFixture focus, held, task, seated, placementSupport;
        Vector3 setDown, setDownFrom, carryVelocity, standAt, moveVelocity, placementLocal;
        Quaternion carryRotation, setDownTurn;
        Vector3 last;
        float carRamReadyUntil, carRamCooldown;
        float swimEye;
        float pitch, yaw, vertical, stance=1.51f*ValleyNajin.ChildScale, moment, life, gait, swimDepth,
            targetDepth, swimVelocity, bubbleAt, breathTick, recoverAt, rangeStart, rangeEnd, footHeight, rewindTime,
            wakeDistance,wadeSteps,swimPhase;
        bool used, toyDrawn=true, nearSupply, drawAfterPlacement, releaseUse,wasWet;
        bool hadCursor;
        float placeCheck, flashUntil;
        string interactionNotice="";
        float noticeUntil;
        static readonly float[] StandRadii={.81f,1.14f,1.49f,1.91f};
        static readonly Vector2[] PlacementOffsets={new(0,0),new(0,.38f),new(.65f,0),new(-.65f,0),
            new(.94f,.30f),new(-.94f,.30f)};
        int pendingSlot;
        ValleyCharacterDemo characterDemo;
        internal ValleyStrategicView StrategicView {get;private set;}

        internal void StartValley(bool fullscreen)
        {
            FieldStartup.Stamp("battleClick");
            if(PlaybackStarted){PlayTape(fullscreen);return;}
            if(!StrategicView)
            {
                StrategicView=gameObject.AddComponent<ValleyStrategicView>();
                StrategicView.Initialize(this);
            }
            if(!StrategicView.Begin(fullscreen)&&string.IsNullOrEmpty(StrategicView.Unavailable))PlayTape(fullscreen);
        }

        // Replay, Rematch and Next Map all create a new player in a new scene.
        // Bind the view driver to this player before any Start or deployment.
        internal bool ReadyForMenu{get;private set;}
        void Awake()
        {
            FieldStartup.Stamp("playerAwake");
            if(!TryGetComponent<ValleyYunmi>(out var actor))actor=gameObject.AddComponent<ValleyYunmi>();
            if(ValleyTape.PreparingField){
                // Keep the input camera on the menu and leave rigidbodies at rest
                // until all ground heights, seats and moving platforms are final.
                Time.timeScale=0;
                AudioListener.pause=true;
                actor.enabled=false;
            }
        }

        System.Collections.IEnumerator Start()
        {
            // Preserve the 50 Hz simulation. After a blocked present or storage
            // fault, keep a single frame from replaying sixteen rigidbody steps.
            // Actual elapsed time is measured from the monotonic wall clock.
            Time.maximumDeltaTime=Mathf.Min(Time.maximumDeltaTime,5*Time.fixedDeltaTime);
            body=GetComponent<CharacterController>();
            body.radius=.24f*ValleyNajin.ChildScale;
            body.height=1.73f*ValleyNajin.ChildScale;
            body.center=Vector3.up*(body.height*.5f+.02f);
            view.transform.localPosition=Vector3.up*stance;
            bool staged=ValleyTape.PreparingField;
            if(staged){
                while(!world.GroundReady)yield return null;
                ValleyTape.PublishLoad(.82f);
                yield return null;
            }
            FieldStartup.Stamp("rig");
            ValleyCharacterDemo.PrepareActors();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            ValleyCharacterDemo.PrimeFall();
#endif
            FieldStartup.Stamp("fleet");
            if(ValleyTape.PublishLoad(.83f))yield return null;
            ValleyHouseArmor.PrepareVehicles();
            FieldStartup.Stamp("vehicles");
            if(ValleyTape.PublishLoad(.87f))yield return null;
            FieldStartup.Stamp("school");
            SchoolImpact.Prepare();
            ValleyMelee.Prepare();
            ValleyMapInteractions.PrepareLaunch();
            FieldStartup.Stamp("equipment");
            Equipment=new ValleyEquipment(view,toy,body,sound,this);
            FieldStartup.Stamp("supply");
            if(ValleyTape.PublishLoad(.88f))yield return null;
            Resupply=new ValleyResupply(this,sound,Equipment,world.Map,world.transform);
            FieldStartup.Stamp("facilities");
            Facilities=world.gameObject.AddComponent<ValleyMapInteractions>();
            Facilities.Bind(world.Map,this,sound);
            FieldStartup.Stamp("cabins");
            if(ValleyTape.PublishLoad(.91f))yield return null;
            ValleyHouseArmor.PrepareInteriors(this);
            FieldStartup.Stamp("bench");
            Equipment.PrepareEagle();
            if(hands)hands.PrepareSleeves(Equipment.Assets);
            Water=world.gameObject.AddComponent<ValleyWater>();
            Water.Bind(world.Map,Facilities,sound,view);
            FieldStartup.Stamp("patrol");
            if(ValleyTape.PublishLoad(.94f))yield return null;
            PrepareField();
            world.gameObject.AddComponent<ValleySummerAmbience>().Bind(this);
            FieldStartup.Stamp("ambience");
            if(ValleyTape.PublishLoad(.97f))yield return null;
            // Some voice, ambience and equipment clips are referenced by the
            // scene, outside the shared audio banks. Buffer them before control
            // passes to the first soldier instead of blocking on first use.
            int primed=0;
            foreach(var clip in Resources.FindObjectsOfTypeAll<AudioClip>())
                if(clip && clip.loadType!=AudioClipLoadType.Streaming &&
                    clip.loadState==AudioDataLoadState.Unloaded && clip.LoadAudioData())primed++;
            if(primed!=0)Debug.Log($"AUDIO primed {primed} scene clips");
            var spawn=world.Map.spawn;
            Warp(ValleyManifest.Point(spawn),spawn[3]*Mathf.Rad2Deg,-spawn[4]*Mathf.Rad2Deg);
            FieldStartup.Stamp("kit");
            SelectPatrolBase(null);
            ReadLoadout();
            FieldStartup.Stamp("playerReady");
            var launchArguments=System.Environment.GetCommandLineArgs();
            animationTest|=System.Array.IndexOf(launchArguments,"--valley-animation-test")>=0;
            if(System.Array.IndexOf(launchArguments,"--valley-smoke")>=0) PlaybackStarted=true;
            else Pause(true);
            if(staged)GetComponent<ValleyYunmi>().enabled=true;
            ReadyForMenu=true;
        }

        public void Warp(Vector3 at,float heading,float elevation=0)
        {
            risingFromFall=default;
            EndPhone(false);
            EndFreeze();
            body??=GetComponent<CharacterController>();
            body.enabled=false;
            transform.position=at+Vector3.up*.025f;
            body.enabled=true;
            if(seated) seated.Occupy(false);
            seated=null;
            RestoreRidingLens();
            yaw=heading; pitch=elevation;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            last=transform.position;
            momentum=default;shotMotion=default;ClearEntry();
            if(Equipment!=null)Equipment.AfterWarp();
            groundGrade=default;
            swimEye=0;
            vertical=swimDepth=targetDepth=swimVelocity=0;
            moveVelocity=Vector3.zero;
            Swimming=Diving=Prone=Underwater=false;CrawlCycle=CrawlCamera=eyeRetraction=0;
            wakeDistance=wadeSteps=swimPhase=0;
            wasWet=false;
            sound.WaterDepth(0);
        }

        // Delay only the first edge of a possible Glock chord. A quick tap
        // still delivers its ordinary action on release, including at supply points.
        int pendingGlockKey;
        float glockKeyAge;
        bool consumedGlockKeys;
        internal void ResolveGlockKeys(ref Controls input,float dt)
        {
            if(consumedGlockKeys){
                consumedGlockKeys=input.interactHeld||input.reloadHeld;
                input.interact=input.interactHeld=input.reload=input.reloadHeld=false;
                return;
            }
            if(!toyDrawn||(Equipment.Selected is not (7 or 10 or 11 or 15)&&Equipment.eagle?.Selective!=true)||input.slot!=0||input.hand){
                pendingGlockKey=0;
                return;
            }
            if(pendingGlockKey==0&&(input.interact||input.reload)){
                pendingGlockKey=input.interact?1:2;
                glockKeyAge=0;
            }
            if(pendingGlockKey==0)return;
            if(input.interactHeld&&input.reloadHeld){
                consumedGlockKeys=true;
                pendingGlockKey=0;
                input.interact=input.interactHeld=input.reload=input.reloadHeld=false;
                Equipment.eagle.SwitchMode();
                return;
            }
            bool use=pendingGlockKey==1;
            if(glockKeyAge>=.085f||!(use?input.interactHeld:input.reloadHeld)){
                if(use)input.interact=true;else input.reload=true;
                pendingGlockKey=0;
                return;
            }
            glockKeyAge+=dt;
            input.interact=input.interactHeld=input.reload=input.reloadHeld=false;
        }

        void Update()
        {
            if(!ReadyForMenu)return;
            using var entryAudit=ValleyEntryReview.Measure(0);
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Player.Total"):default;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            ValleyFramePreparation.Tick();
#endif
            if(!earRig)earRig=GetComponent<ValleyNajin>();
            if(earRig)earRig.RestoreDisplay();
            UpdateRoundMessages();
            if(StrategicView&&(StrategicView.Active||StrategicView.MatchEnded||StrategicView.MenuIntercept)){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                // The opening battle is already live while the overhead
                // camera descends. The first vehicle and the first blast
                // arrive several seconds before control passes to the player.
                if(StrategicView.RunningSession&&!StrategicView.MapPaused)ValleyAssetDrive.Tick();
#endif
                return;
            }
            var timer=Equipment?.Selected==32?Equipment.eagle.kit:null;
            if(timer!=null&&timer.Placing&&!Paused){
                if(Input.GetKeyDown(KeyCode.Escape)){timer.Abort();return;}
                hadCursor=false;
                Encounters(Time.deltaTime,true);
                Step(Time.deltaTime,new Controls{crouch=true});
                return;
            }
            var click=Input.GetMouseButtonDown(0);
            if(!rideTest && !Paused && (Input.GetKeyDown(KeyCode.Escape) || hadCursor && Cursor.lockState!=CursorLockMode.Locked))
            {
                Pause(true);
                return;
            }
            if(Paused || Time.deltaTime<=0) return;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            ValleyAssetDrive.Tick();
#endif
#if UNITY_EDITOR || DEBUG
            if(Debug.isDebugBuild&&Input.GetKeyDown(KeyCode.F8)&&StrategicView&&!StrategicView.Active&&StrategicView.RunningSession)
                BeginPhone(FieldUniform.Role==FieldRole.Najin,Mathf.Clamp(phonePreview,1,10));
#endif

            if(sound&&!PhoneActive)sound.Alert(this);
            var locked=Cursor.lockState==CursorLockMode.Locked;
            hadCursor|=locked;
            var controls=new Controls
            {
                look=locked ? new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y")) : Vector2.zero,
                move=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                    (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0)),
                run=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift),
                crouch=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl),
                jump=Input.GetKeyDown(KeyCode.Space),jumpHeld=Input.GetKey(KeyCode.Space),z=Input.GetKeyDown(KeyCode.Z),
                freeze=Input.GetKeyDown(KeyCode.Q),range=Input.GetKeyDown(KeyCode.F),hand=Input.GetKeyDown(KeyCode.H),interact=Input.GetKeyDown(KeyCode.E),
                interactHeld=Input.GetKey(KeyCode.E),toss=Input.GetKeyDown(KeyCode.T),
                sirenHeld=locked && Input.GetMouseButton(1),rearView=Input.GetKey(KeyCode.B),melee=locked&&!Bicycle&&!Car&&Input.GetKeyDown(KeyCode.B),
                reload=Input.GetKeyDown(KeyCode.R),reloadHeld=Input.GetKey(KeyCode.R),
                inspect=Input.GetKeyDown(KeyCode.C),examine=locked&&Input.GetKeyDown(ValleyEquipment.InspectionKey),motor=Input.GetKeyDown(KeyCode.Y),carryStyle=Input.GetKeyDown(KeyCode.X),
                trigger=locked && click,triggerHeld=locked && Input.GetMouseButton(0),
                aim=locked && Input.GetMouseButtonDown(1),
                slot=GadgetInput()
            };

            if(rideTest)controls=rideControls;
            ConsumePhoneButtons(ref controls);
            if(PhoneActive&&PhoneFrame(ref controls,!rideTest&&Input.GetKeyDown(KeyCode.Backspace)))return;
            if(Car||AirLocked){GameplayFrame(Mathf.Min(Time.deltaTime,.045f),controls);return;}
            if(controls.slot==4){
                controls.slot=0;
                if(!Bicycle&&!Swimming&&!held){
                    SetDrawn(false,false);
                    bareHands=true;
                }
            }else if(controls.slot>0||controls.hand||Bicycle)bareHands=false;
            if(bareHands&&controls.trigger&&!held&&!toyDrawn){
                controls.melee=true;
                controls.trigger=controls.triggerHeld=false;
            }
            if(!rideTest)ResolveGlockKeys(ref controls,Time.deltaTime);
            GameplayFrame(Mathf.Min(Time.deltaTime,.045f),controls);
        }

        internal readonly int[] gadgets={1,2,3,ValleyMelee.Club,5};
        internal float mouseGain=1;
        bool bareHands;
        internal bool bagSelected;
        int fieldSlot=ValleyResupply.Slot;
        float aidTick;
        internal string BagHint{
            get{
                bool aid=fieldSlot==ValleyResupply.AidSlot;
                string name=aid?"FIRST AID":"DUFFEL";
                int seconds=Resupply.Seconds(account,aid);
                int cooldown=ValleyResupply.CooldownSeconds(account,aid);
                if(seconds>0)return $"{name} {seconds}s  /  READY IN {cooldown}s";
                return cooldown>0?$"{name} READY IN {cooldown}s":$"LMB  PLACE {name}  /  120s";
            }
        }
        int GadgetInput(){
            for(int i=0;i<5;i++)
                if(Pressed(KeyCode.Alpha1+i,KeyCode.Keypad1+i))return gadgets[i];
            float scroll=Input.mouseScrollDelta.y;
            if(scroll==0)return 0;
            int index=System.Array.IndexOf(gadgets,CloseWeapon?melee.id:bagSelected?fieldSlot:bareHands?4:Equipment.Selected);
            for(int step=0;step<gadgets.Length;step++){
                index=(index+(scroll>0?gadgets.Length-1:1))%gadgets.Length;
                int id=gadgets[index];
                if(Bicycle&&!ValleyEquipment.CycleAllowed(id))continue;
                if(Car&&(id==4||ValleyResupply.IsFieldItem(id)))continue;
                return id;
            }
            return 0;
        }

        // Retain only the preceding active frame. No per-frame string formatting
        // or file writes. Keep time outside Step separate from player work.
        double lastTick,lastStepEnd,nextHitchLog;
        int lastTickFrame=-2,lastCollection;
        static readonly int[] sampleOrder={0,1,2,8,9,10,7,3,4,5,6};
        static readonly string[] phases={"crowd","beforeMove","prepare","collision","ground",
            "sound","afterMove","location","interaction","gear","animation","hands"};
        internal void GameplayFrame(float dt,Controls controls)
        {
            frameProbe??=new double[11];
            double now=Time.realtimeSinceStartupAsDouble;
            int frame=Time.frameCount;
            int collections=System.GC.CollectionCount(0);
            if(frame==lastTickFrame+1&&now-lastTick>=.35&&now>=nextHitchLog&&
               (Application.isFocused||Application.isBatchMode)){
                nextHitchLog=now+3;
                double previous=lastTick,peak=0;
                string stage="unknown";
                for(int i=0;i<=sampleOrder.Length;i++){
                    double t=i==sampleOrder.Length?lastStepEnd:frameProbe[sampleOrder[i]];
                    if(t<previous||t>lastStepEnd)continue;
                    if(t-previous>peak){stage=phases[i];peak=t-previous;}
                    previous=t;
                }
                Debug.LogWarning(System.FormattableString.Invariant($"VALLEY HITCH frame={lastTickFrame} intervalMs={(now-lastTick)*1000:F1} playerMs={(lastStepEnd-lastTick)*1000:F1} outsidePlayerMs={(now-lastStepEnd)*1000:F1} largestPlayerPhase={stage} phaseMs={peak*1000:F1} gc={collections-lastCollection} pos={transform.position}"));
            }
            lastTick=now;lastTickFrame=frame;lastCollection=collections;
            Encounters(dt,true);
            Step(dt,controls);
            TrackLoadout();
            lastStepEnd=Time.realtimeSinceStartupAsDouble;
            if(FieldTrace.Timing&&lastStepEnd-now>.008){
                double prior=now;
                for(int k=0;k<=sampleOrder.Length;k++){
                    double time=k==sampleOrder.Length?lastStepEnd:frameProbe[sampleOrder[k]];
                    if(time<prior||time>lastStepEnd)continue;
                    if(time-prior>.002)
                        FieldTrace.Record($"METHOD frame={frame} stage=Player.{phases[k]} ms={(time-prior)*1000:F2}");
                    prior=time;
                }
            }
        }

        static bool Pressed(KeyCode key,KeyCode alternate) => Input.GetKeyDown(key)||Input.GetKeyDown(alternate);

        internal void PlayTape(bool fullscreen)
        {
            if(!Paused || Equipment==null) return;
            PlaybackStarted=true;
            FullScreenMode desired=fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;
            // Do not request a second swap-chain/window reset after landing or resuming.
            if(!Application.isEditor&&Screen.fullScreenMode!=desired)Screen.fullScreenMode=desired;
            Pause(false);
            Cursor.lockState=CursorLockMode.Locked;
            Cursor.visible=false;
        }

        internal void Pause(bool pause)
        {
            if(Paused==pause) return;
            Paused=pause;
            if(pause){LastPauseFrame=Time.frameCount;StopBicycleForPause();FlushLoadout();}
            Time.timeScale=pause ? 0 : 1;
            AudioListener.pause=pause;
            if(!pause) return;
            hadCursor=false;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            moveVelocity=Vector3.zero;
            Resupply?.Cancel();
            if(gesture==Gesture.Use && task)
            {
                task.Release();
                releaseUse=true;
                moment=Mathf.Max(moment,.51f);
            }
        }

        void OnApplicationFocus(bool focused)
        {
            lastTickFrame=-2;
            if(!focused && !rideTest && PlaybackStarted && !Application.isBatchMode && !(StrategicView&&StrategicView.MatchEnded)) Pause(true);
        }

        void OnDisable() {FlushLoadout();EndPhone(false);DiscardHandset();StopLift();EndFreeze();if(Paused) Pause(false);}

        Vector3 coverOffset;
        internal bool KneelingStyle { get; private set; }
        internal int PistolFloorStyle { get; private set; }
        internal int ActivePistolFloorStyle => Prone && Equipment.Visible && Equipment.Selected==2 ? PistolFloorStyle : 0;
        internal float CoverLean { get; private set; }
        internal bool LauncherStanceAllowed => body.isGrounded && !Swimming && !Prone &&
            !seated && gesture==Gesture.Idle && !ValleyNajin.Crouched(body);
        internal float LauncherTravelSpeed => Vector3.ProjectOnPlane(moveVelocity,Vector3.up).magnitude;

        void UpdateCoverPeek(float dt,bool ready)
        {
            var cameraTransform=view.transform;
            var eye=cameraTransform.position;
            var forward=cameraTransform.forward;
            var flat=transform.forward;
            var right=transform.right;
            var chest=eye-Vector3.up*.40f;
            var target=Vector3.zero;
            if(ready && Equipment.Aim>.75f && !Equipment.Busy && !Swimming && !Prone && !seated &&
                body.isGrounded && LauncherTravelSpeed<2.8f && Mathf.Abs(forward.y)<.65f &&
                Physics.Raycast(chest,flat,out var wall,.82f,interactionMask,QueryTriggerInteraction.Ignore) &&
                Mathf.Abs(wall.normal.y)<.35f && Vector3.Dot(wall.normal,flat)<-.45f &&
                Physics.Raycast(eye,forward,.95f,interactionMask,QueryTriggerInteraction.Ignore))
            {
                var preferred=CoverLean<0?-1:1;
                for(int sideIndex=0;sideIndex<2 && target==Vector3.zero;sideIndex++)
                {
                    var side=sideIndex==0?preferred:-preferred;
                    for(float shift=.16f;shift<=.38f;shift+=.04f)
                    {
                        var offset=right*(side*shift)+wall.normal*.055f-Vector3.up*.045f;
                        if(Physics.SphereCast(eye,.085f,offset.normalized,out _,offset.magnitude,interactionMask,QueryTriggerInteraction.Ignore) ||
                            Physics.SphereCast(eye+offset-Vector3.up*.035f,.09f,forward,out _,1.12f,interactionMask,QueryTriggerInteraction.Ignore))
                            continue;
                        target=offset;
                        break;
                    }
                }
            }
            coverOffset=Vector3.Lerp(coverOffset,target,1-Mathf.Exp(-dt*(target==Vector3.zero?14:11)));
            CoverLean=Mathf.Clamp(Vector3.Dot(coverOffset,right)*100,-37,37);
            cameraTransform.position+=coverOffset;
        }

        internal double[] frameProbe;
        void Stamp(int index){
            if(frameProbe!=null)frameProbe[index]=Time.realtimeSinceStartupAsDouble;
        }
        internal void Step(float dt,Controls input)
        {
            Stamp(0);
            if(Teams&&StrategicView)StrategicView.FilterBattleKeys(ref input);
            AdvanceAttendants(dt);
            if(Bicycle||BicycleFall||Incapacitated){coverOffset=Vector3.zero;CoverLean=0;}
            if(Equipment!=null)Equipment.PresentationRoot.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            life+=dt;
            RecoverHealth(dt);
            if(playingFreeze && (Incapacitated || Bicycle || BicycleFall))EndFreeze();
            // Clamp a discontinuous OS cursor recapture before applying the gain.
            // Clamping the scaled signal instead made fast motions identical on high presets.
            input.look.x=Mathf.Clamp(input.look.x,-40,40)*mouseGain;
            input.look.y=Mathf.Clamp(input.look.y,-40,40)*mouseGain;
            if(flight!=null&&AirControl(dt,ref input))return;
            bool interruptLook=input.aim||input.trigger||input.triggerHeld||input.melee||input.reload||input.inspect||
                input.hand||input.slot!=0||input.interact||input.run&&input.move.sqrMagnitude>.01f;
            StepMelee(dt,ref input);
            if(ValleyResupply.IsFieldItem(input.slot)){
                fieldSlot=input.slot;
                input.slot=0;
                if(Teams&&!held&&!Car&&!Bicycle&&!Swimming&&!seated&&!Incapacitated&&gesture==Gesture.Idle&&
                   System.Array.IndexOf(gadgets,fieldSlot)>=0){
                    SetDrawn(false,false);bareHands=false;bagSelected=true;
                }
            }else if(input.slot>0||input.hand||bareHands||Car||Bicycle||Swimming||Equipment==null)bagSelected=false;
            bool placing=bagSelected&&input.trigger;
            if(bagSelected)input.trigger=input.triggerHeld=false;
            if(StepHouse(dt,input)){risingFromFall=default;return;}
            if(StepBicycle(dt,input)){risingFromFall=default;return;}
            if(held&&held.Broken){held=task=null;gesture=Gesture.Idle;}
            StepStrike(dt,input.melee);
            if(StrikeWeight>0)input.trigger=input.triggerHeld=false;
            if(AdvanceRecovery(dt)) return;
            if(StepFreeze(dt,input.freeze))return;
            var sensitivity=Mathf.Lerp(1,.71f,Equipment.Aim);
            yaw+=input.look.x*2.14f*sensitivity;
            pitch=Mathf.Clamp(pitch-input.look.y*2.07f*sensitivity,-68,86);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0)*Equipment.SightReaction(dt);
            Stamp(1);
            Move(dt,input);
            Stamp(7);
            if(AirLocked){hands.Boarding(flight,dt);return;}
            if(Health<=0) return;
            if(life>=placeCheck)
            {
                Location=Facilities.PlaceName(transform.position,Underwater,Swimming,wasWet);
                placeCheck=life+.18f;
            }
            nearSupply=body.enabled && body.isGrounded && !Swimming && footHeight>=-.065f &&
                !seated && Resupply.Near(transform.position,InRange);
            if(placing&&!held&&!seated&&!Swimming&&gesture==Gesture.Idle&&body.isGrounded)
                Resupply.Place(null,fieldSlot==ValleyResupply.AidSlot);
            Resupply.Advance(dt,nearSupply&&Health>0);
            Stamp(3);
            if(PhoneActive)return;
            FindTarget();
            BicyclePrompt();
            if(life<freezeNoticeUntil)Prompt=freezeNotice;
            else if(freezeCandidate)Prompt=freezeCandidate.Rabbit?"RABBIT   LET US PLAY!   [Q] FREEZE":"BEAR   READY?   [Q] FREEZE";
            if(!Swimming && input.slot>0 && Equipment.Action!="inspect")
            {
                if(held && BeginPlacement()) {pendingSlot=input.slot; drawAfterPlacement=true;}
                else if(gesture==Gesture.Idle)
                {
                    Resupply.Cancel();
                    SetDrawn(true,false);
                    Equipment.Select(input.slot);
                }
            }
            if(!Swimming && Equipment.Action!="inspect"){
                if(!seated&&!held&&gesture==Gesture.Idle&&ValleyLift.Aim(view,out var button)){
                    Prompt=button.Label;
                    if(input.interact)button.Press();
                    else if(input.interactHeld&&button.key==16)button.car.HoldOpen();
                    input.interact=false;
                }
                Interact(input);
            }
            if(gesture==Gesture.Idle && !seated)
            {
                if(input.reload && toyDrawn) Equipment.Reload();
                if(input.carryStyle && toyDrawn && !Equipment.Busy && !Swimming)
                {
                    if(Prone && Equipment.Selected==2)
                    {
                        PistolFloorStyle=(PistolFloorStyle+1)%3;
                        Prompt=PistolFloorStyle==1?"SIDE LYING":PistolFloorStyle==2?"SUPINE":"PRONE";
                    }
                    else if(input.crouch && !Prone)
                    {
                        KneelingStyle=!KneelingStyle;
                        Prompt=KneelingStyle?"ONE KNEE":"DEEP SQUAT";
                    }
                    else
                    {
                        Equipment.ToggleCarryStyle();
                        Prompt=Equipment.CarryStyle;
                    }
                }
                if(input.inspect && toyDrawn) Equipment.Inspect();
                if(input.motor && toyDrawn) Equipment.ToggleMotor();
            }
            var ready=toyDrawn && gesture==Gesture.Idle;
            Equipment.AdvanceHandling(dt,input.examine,interruptLook,FlightFeet,ready,input.trigger||input.triggerHeld||input.melee);
            UpdateCoverPeek(dt,ready);
            Equipment.DoorRetention=toyDrawn && gesture==Gesture.Use && task && task.kind=="door" &&
                Equipment.Selected!=2 && !releaseUse;
            Stamp(4);
            Equipment.Advance(dt,ready || Equipment.DoorRetention,ready && input.trigger,ready && input.triggerHeld,
                ready && input.aim,input.look.x*.014f,-input.look.y*.012f,gait);
            Stamp(5);
            Animate(dt,input);
        }

        void Interact(Controls input)
        {
            if(input.hand || input.trigger && !toyDrawn && !held)
            {
                if(held != null) BeginPlacement();
                else if(gesture==Gesture.Idle && focus && Equipment.Take(focus)) SetDrawn(true,true);
                else if(gesture==Gesture.Idle && !seated && !Prone && (body.isGrounded || Swimming) && focus && focus.CanPickup)
                    BeginPickup(focus);
                else if(gesture==Gesture.Idle && input.hand && Equipment.OwnsSelection)
                {
                    SetDrawn(!toyDrawn,true);
                }
            }
            if(input.interact && gesture==Gesture.Idle && !Swimming)
            {
                if(seated) Stand();
                else if(registrationTarget&&registrationTarget.Register(this))Prompt="NAZIN KANG";
                else if(focus && focus.CanUse)
                {
                    task=focus; moment=0; used=releaseUse=false; gesture=Gesture.Use;
                    Equipment.Cancel();
                }
                else if(focus && focus.IsSeat && body.isGrounded) Sit(focus);
            }
            if(input.toss && held && gesture==Gesture.Carry)
            {
                moment=0;
                sound.Cue("cast");
                gesture=Gesture.Throw;
            }
        }

        void SetDrawn(bool value,bool cue)
        {
            if(value){bagSelected=false;melee?.Hide();}
            if(toyDrawn==value) return;
            toyDrawn=value;
            if(cue) sound.Cue((Equipment.Selected==1 ? "rifle-" : "")+(value ? "draw" : "stow"));
            if(!value) Equipment.Cancel();
        }

        void Sit(ValleyFixture seat)
        {
            seated=seat;
            seat.Occupy(true);
            standAt=transform.position;
            Prone=false;
            body.enabled=false;
            moveVelocity=Vector3.zero;
            Equipment.Cancel();
        }

        void Stand()
        {
            if(TryStand(standAt)) return;
            foreach(var reach in StandRadii)
                for(int i=0;i<8;i++)
                {
                    var angle=i*Mathf.PI*.25f;
                    var at=seated.transform.position+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*reach;
                    if(TryStand(at)) return;
                }
            ShowInteractionNotice("NEED ROOM TO STAND");
        }

        bool StandingPoint(Vector3 at,out Vector3 foot,Collider ignored=null)
        {
            foot=default;
            if(!world.Map.Walkable(at) || !Physics.Raycast(at+Vector3.up*.48f,Vector3.down,out var floor,1.12f,
                interactionMask,QueryTriggerInteraction.Ignore)) return false;
            at=floor.point;
            // Use the same standing capsule as Move. Warp leaves 25 mm under
            // the controller and the local capsule centre includes another 20 mm.
            const float h=1.73f*ValleyNajin.ChildScale,r=.24f*ValleyNajin.ChildScale;
            if(floor.normal.y<Mathf.Max(.5f,Mathf.Cos(body.slopeLimit*Mathf.Deg2Rad))||
                world.Map.RiverAbove(at+Vector3.up*.30f) ||
                !Facilities.CanEnterTent(transform.position,at,h+.045f,false)) return false;
            foreach(var overlap in Physics.OverlapCapsule(at+Vector3.up*(r+.045f),at+Vector3.up*(h-r+.045f),r,
                interactionMask,QueryTriggerInteraction.Ignore))if(overlap!=ignored&&overlap!=body)return false;
            foot=at;
            return true;
        }

        bool TryStand(Vector3 at){if(!StandingPoint(at,out var foot))return false;Warp(foot,yaw,pitch);return true;}

        internal ValleyGait.Momentum momentum;
        // Capture the horizontal velocity before lowering the capsule. The same
        // clock drives the body, weapon view and eye, including the landing.
        internal struct LowEntry {
            internal float age,span;
            internal bool dive;
            internal Vector3 launch;
            internal bool Active=>span>0&&age<span;
            internal float Phase=>Active?age/span:1;
            internal float Lower=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,dive?.65f:.59f,Phase));
            internal float Float=>Active?Mathf.Sin(Mathf.PI*Mathf.Clamp01(Phase/.59f)):0;
            internal float Brace=>Active?Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.43f,.98f,Phase)):0;
            internal Vector3 Coast(Vector3 target){
                float handoff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,1,Phase));
                float slowing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.045f,.86f,Phase));
                return Vector3.Lerp(launch*(1-slowing),target,handoff);
            }
        }
        internal ValleyGait.ShotMotion shotMotion;
        internal LowEntry lowEntry;
        internal bool SlideKnee {get;private set;}
        bool sprintStep;
        void ClearEntry(){lowEntry=default;SlideKnee=sprintStep=false;}
        void Move(float dt,Controls controls)
        {
            if(flight!=null){WalkDeck(dt,controls);return;}
            if(seated)
            {
                ClearEntry();
                transform.position=Vector3.Lerp(transform.position,seated.transform.position,1-Mathf.Exp(-dt*11));
                stance=Mathf.Lerp(stance,seated.kind=="cushion" ? .84f : 1.20f,1-Mathf.Exp(-dt*11));
                view.transform.localPosition=new Vector3(0,stance,ValleyNajinAssets.Available?.20f*Mathf.InverseLerp(35,75,pitch):0);
                return;
            }
            var input=ActivePistolFloorStyle==0?Vector2.ClampMagnitude(controls.move,1):Vector2.zero;
            var at=transform.position;
            var level=world.Map.WaterLevel(at);
            var wet=world.Map.RiverAbove(at+Vector3.up*.065f);
            var wasSwimming=Swimming;
            var wasProne=Prone;
            RaycastHit riverbed=default;
            var deep=wet && (Swimming || at.y<level-.58f) && Physics.Raycast(at+Vector3.up*.27f,Vector3.down,
                out riverbed,15,interactionMask,QueryTriggerInteraction.Ignore) &&
                riverbed.point.y<level-(Swimming ? .73f : .94f);
            if(!deep)
            {
                Swimming=Diving=false;
                swimDepth=targetDepth=swimVelocity=0;
                if(controls.z && !held) Prone=!Prone;
            }
            else
            {
                Swimming=true;
                if(!wasSwimming){
                    InterruptInteraction();
                    pendingSlot=0;drawAfterPlacement=false;
                    SetDrawn(false,false);
                    Equipment.StowImmediately();
                }
                Prone=false;
                if(controls.z) {Diving=!Diving; targetDepth=Diving ? Mathf.Max(.77f,swimDepth) : 0; swimVelocity=0;}
                if(controls.jumpHeld) {Diving=false; targetDepth=0;}
            }
            var crouch=controls.crouch || Prone || Facilities.InsideTent(at) || Facilities.UnderCarRoof(at);
            var canonical=ValleyNajinAssets.Available;
            bool canCoast=canonical&&body.isGrounded&&!held&&!Swimming&&!controls.jump&&ActivePistolFloorStyle==0;
            if(!canCoast||!crouch||lowEntry.dive!=Prone)lowEntry=default;
            if(!controls.crouch||Prone||!canCoast)SlideKnee=false;
            if(canCoast&&sprintStep&&(Prone&&controls.z||!Prone&&controls.crouch)&&
               moveVelocity.sqrMagnitude>3.23f*3.23f&&Vector3.Dot(moveVelocity,transform.forward)>2.15f){
                lowEntry=new LowEntry{launch=Vector3.ClampMagnitude(moveVelocity,5.05f),span=Prone?.63f:.49f,dive=Prone};
                SlideKnee=!Prone;
            }
            sprintStep=canCoast&&controls.run&&!crouch&&input.y>.4f;
            if(lowEntry.Active)lowEntry.age+=dt;
            const float size=ValleyNajin.ChildScale;
            var height=Swimming ? .89f : size*(Prone ? (canonical?.72f:.49f) : crouch ? (canonical?1.34f:.85f) : 1.73f);
            if(lowEntry.Active)height=Mathf.Lerp(size*1.73f,height,lowEntry.Lower);
            if(risingFromFall.active)FollowRise(dt,controls,ref height);
            float radius=size*(Prone ? .17f : .24f);
            if(height>body.height){
                // Test the actual top cap, including the foot offset and the wider
                // standing radius. A blocked rise cannot grant sprint or jump.
                // Reuse the headroom query to check the full target footprint when
                // leaving prone. A low sill behind the heels can block the wider
                // capsule even when the arc over the head is completely clear.
                var currentCap=radius>body.radius
                    ?at+Vector3.up*(radius+.02f)
                    :transform.TransformPoint(body.center)+Vector3.up*(body.height*.5f-body.radius);
                var targetCap=at+Vector3.up*(height+.02f-radius);
                if(Physics.CheckCapsule(currentCap,targetCap,radius-.003f,interactionMask,QueryTriggerInteraction.Ignore)){
                    height=body.height;
                    if(!Swimming){
                        crouch=true;sprintStep=false;
                        if(wasProne&&!Prone){
                            Prone=true;
                            radius=size*.17f;
                        }
                    }
                }
            }
            body.radius=Mathf.MoveTowards(body.radius,radius,dt*2);
            body.height=Mathf.MoveTowards(body.height,height,dt*5.3f);
            // Keep the sweep on the feet. A forward local centre jumped through
            // thin walls on entry and swept backwards on turning or rising.
            // ProtectEye separately limits the forward reach of the prone view.
            body.center=Vector3.up*(body.height*.5f+.02f);
            body.stepOffset=Swimming ? .30f : Prone ? .14f : .32f;
            var run=!Swimming && !crouch && !held && controls.run;
            var speed=Swimming ? Diving ? 2.13f : 2.47f : (run ? 5.05f : Prone ? .82f : crouch ? 1.44f : 2.75f)*(wet ? .64f : 1);
            if(Teams)speed*=StrategicView.PaceScale(null);
            speed*=held ? held.kind=="table" ? .66f : .79f : Equipment.Aiming ? .79f : 1;
            var forward=input.y*(Diving ? Mathf.Cos(pitch*Mathf.Deg2Rad) : 1);
            var wanted=(transform.right*input.x+transform.forward*forward)*speed;
            bool gradeWalk=canonical&&!Swimming&&!Prone&&!lowEntry.Active&&!controls.jump&&!Seated&&
                !lifting&&!risingFromFall.active&&ActivePistolFloorStyle==0;
            if(gradeWalk&&body.isGrounded&&!crouch&&!held)
                wanted*=groundGrade.Pace(wanted);
            momentum.Tick(dt,Vector3.Dot(moveVelocity,transform.forward),wanted.magnitude<.25f?0:Mathf.Max(.3f,Vector3.Dot(wanted,transform.forward)),
                body.isGrounded&&!Swimming&&!crouch&&!held&&!controls.jump&&ActivePistolFloorStyle==0);
            if(lowEntry.Active)moveVelocity=lowEntry.Coast(wanted);
            else if(momentum.Sliding&&wanted.sqrMagnitude<.0625f)
                moveVelocity=Vector3.MoveTowards(moveVelocity,Vector3.zero,dt*(wet?12f:16.5f));
            else moveVelocity=Vector3.Lerp(moveVelocity,wanted,1-Mathf.Exp(-dt*(Swimming ? 8.1f : body.isGrounded ? 13.5f : 4.7f)));
            var motion=moveVelocity*dt;
            if(Swimming)motion+=world.Map.Current(at)*dt;
            if(!world.Map.Explorable(at+motion))
            {
                if(!world.Map.Explorable(at+Vector3.right*motion.x)) motion.x=0;
                if(!world.Map.Explorable(at+Vector3.forward*motion.z)) motion.z=0;
                if(!world.Map.Explorable(at+motion)) motion=Vector3.zero;
            }
            if(!Facilities.CanEnterTent(at,at+motion,height-.10f,crouch))
            {
                if(!Facilities.CanEnterTent(at,at+Vector3.right*motion.x,height-.10f,crouch)) motion.x=0;
                if(!Facilities.CanEnterTent(at,at+Vector3.forward*motion.z,height-.10f,crouch)) motion.z=0;
                if(!Facilities.CanEnterTent(at,at+motion,height-.10f,crouch)) motion=Vector3.zero;
            }
            if(Swimming)
            {
                swimVelocity=Mathf.Lerp(swimVelocity,Diving ? Mathf.Sin(pitch*Mathf.Deg2Rad)*input.y*speed : 0,1-Mathf.Exp(-dt*7.6f));
                var maxDepth=Mathf.Max(.44f,level-riverbed.point.y);
                targetDepth=Diving ? Mathf.Clamp(targetDepth+swimVelocity*dt,0,maxDepth) : 0;
                if(Diving && targetDepth<=.035f && swimVelocity<0) Diving=false;
                swimDepth=Mathf.Lerp(swimDepth,targetDepth,1-Mathf.Exp(-dt*7.9f));
                vertical=Mathf.Clamp((level-.64f-swimDepth-at.y)*8,-2.8f,2.8f);
            }
            else
            {
                if(body.isGrounded && vertical<0) vertical=-2.1f;
                if(body.isGrounded && controls.jump && !held && !crouch){vertical=wet ? 4.15f : 4.93f;sound.TakeOff();}
                vertical=Mathf.Max(-34,vertical-11.45f*dt);
            }
            var wasGrounded=body.isGrounded;
            Stamp(2);
            // Keep each sweep smaller than the stair tread on slow frames.
            var displacement=motion+Vector3.up*(vertical*dt);
            // At sprint speed the descent can outrun the normal ground bias.
            // Follow only the measured fall along this sweep. Leave the jump
            // impulse and fall speed untouched when crossing an edge.
            if(gradeWalk&&wasGrounded&&vertical<0)
                displacement.y=Mathf.Min(displacement.y,-groundGrade.Drop(motion)-.006f);
            int slices=Mathf.Clamp(Mathf.CeilToInt(displacement.magnitude/.22f),1,12);
            var beforeMove=transform.position;
            // A depenetration can also happen on an airborne sweep or just
            // after a capsule resize. A normal landing merely shortens a fall.
            var step=displacement/slices;
            var safe=beforeMove;
            bool hitSide=false;
            for(int slice=0;slice<slices;slice++){
                CollisionFlags contacts;
                using(new FieldTrace.Measurement("Player.Move"))contacts=body.Move(step);
                hitSide|=(contacts&CollisionFlags.Sides)!=0;
                // Consume the upward impulse on contact. Otherwise clearing a
                // beam during this jump launches the player again at its edge.
                if(!Swimming&&vertical>0&&(contacts&CollisionFlags.Above)!=0){
                    vertical=0;
                    step.y=0;
                }
                var after=transform.position;
                float rise=after.y-safe.y;
                bool jumped=rise>Mathf.Max(0,step.y)+1.18f||rise<Mathf.Min(0,step.y)-1.18f;
                float corrected=after.y-beforeMove.y-displacement.y;
                bool drift=wasGrounded&&slice==slices-1&&Mathf.Abs(corrected)>Mathf.Max(1.18f,1.1f*motion.magnitude+.42f);
                if(!Swimming&&(jumped||drift)){
                    body.enabled=false;
                    transform.position=jumped?safe:beforeMove;
                    body.enabled=true;
                    vertical=-2.1f;
                    Debug.LogWarning($"Rejected unexpected controller floor change {(jumped?rise-step.y:corrected):F2}");
                    break;
                }
                safe=after;
            }
            Stamp(8);
            var now=transform.position;
            var travel=Vector2.Distance(new Vector2(now.x,now.z),new Vector2(last.x,last.z));
            if(travel/Mathf.Max(dt,.001f)>3.8f) carRamReadyUntil=life+.16f;
            Physics.Raycast(now+Vector3.up*.5f,Vector3.down,out var floor,1.3f,interactionMask,QueryTriggerInteraction.Ignore);
            var raise=now.y-last.y;
            if(floor.collider) footHeight=floor.point.y;
            // A blocked sprint must not keep driving a pushable object once
            // input has stopped. Preserve glancing motion, steps and falls.
            if(hitSide&&wasGrounded&&body.isGrounded&&momentum.Sliding&&!lowEntry.Active&&
               !Swimming&&!wet&&!controls.jump&&input.sqrMagnitude<.0001f&&dt>.0001f&&
               Mathf.Abs(now.y-beforeMove.y)<.04f&&floor.collider&&floor.normal.y>.98f){
                var actual=Vector3.ProjectOnPlane(now-beforeMove,Vector3.up);
                if(actual.sqrMagnitude<.0784f*motion.sqrMagnitude){
                    var support=floor.collider.GetComponent<ValleySurface>();
                    if(!support||!support.stair)
                        moveVelocity=Vector3.ClampMagnitude(moveVelocity,actual.magnitude/dt);
                }
            }
            wet=Swimming || world.Map.RiverAbove(now+Vector3.up*.065f);
            Stamp(9);
            var landingSurface=Facilities.GroundBank(now);
            if(lowEntry.Active&&travel<moveVelocity.magnitude*dt*.28f)lowEntry.launch=Vector3.zero;
            var stepSurface=floor.collider?floor.collider.GetComponent<ValleySurface>():null;
            ReadGrade(now-beforeMove,dt,floor,stepSurface&&stepSurface.stair,gradeWalk);
            float cameraStep=ValleyAudio.StepDistance(run,stepSurface&&stepSurface.stair);
            GaitStepDistance=cameraStep;
            StepCue=ReadContact(travel,dt,stepSurface&&stepSurface.stair,
                canonical&&!lowEntry.Active&&!Swimming&&!Prone&&!crouch&&!Seated&&!lifting);
            sound.Move(lowEntry.Active?0:travel,raise,run,body.isGrounded,wet,floor,landingSurface,Prone,Swimming,StepCue);
            Stamp(10);
            if(!wasGrounded && body.isGrounded && !Swimming && vertical<-4.1f)
            {
                if(!wet) sound.Land(floor,-vertical,landingSurface);
                if(vertical<-8.5f) Damage(Mathf.RoundToInt((-vertical-8.5f)*5));
            }
            RiverMovement(dt,now,now-last,travel,wet,wasSwimming,run,!wasGrounded && body.isGrounded);
            last=now;
            gait+=travel*(canonical?Mathf.PI/cameraStep:run?7:5.5f);
            stance=Mathf.Lerp(stance,Swimming ? .98f : body.height-size*(body.height>1.5f*size?.22f:canonical?.21f:.30f),1-Mathf.Exp(-dt*11));
            var bob=Swimming ? Mathf.Sin(swimPhase+.42f)*(.016f+Mathf.Clamp01(travel/dt/2.4f)*.028f) :
                body.isGrounded && travel>.004f ? Mathf.Sin(gait*(canonical?2:1))*Mathf.Min(.016f,travel*.15f)*(wet ? .49f : 1) : 0;
            bob*=SchoolRules.Current.cameraBob;
            // In a horizontal stroke the eyes are ahead of the capsule, not above the waist.
            swimEye=Mathf.MoveTowards(swimEye,canonical&&Swimming?1:0,dt*5);
            var eyePosition=canonical&&Prone?new Vector3(0,.53f*size+bob,.60f*size):
                new Vector3(0,stance+bob,canonical?.20f*size*Mathf.InverseLerp(35,75,pitch):0);
            if(lowEntry.Active){
                float down=lowEntry.Lower;
                eyePosition.y=Mathf.Lerp(1.51f*size,Prone?.53f*size:1.13f*size,down)
                    +size*(.049f*lowEntry.Float-.052f*lowEntry.Brace);
                eyePosition.z*=down;
            }
            if(canonical&&Prone&&!Swimming&&!lowEntry.Active)CrawlCycle=Mathf.Repeat(CrawlCycle+travel/.475f,1);
            float crawling=canonical&&Prone&&!Swimming&&!lowEntry.Active&&!seated?
                Mathf.Clamp01(travel/Mathf.Max(dt*.37f,.0001f)):0;
            CrawlCamera=Mathf.MoveTowards(CrawlCamera,crawling,dt*5);
            if(canonical&&Prone&&!Swimming&&!lowEntry.Active&&CrawlCamera>0){
                float weight=Mathf.SmoothStep(0,1,CrawlCamera)*(1-Equipment.Aim);
                float stroke=CrawlCycle*2*Mathf.PI;
                // A shoulder case has a long vertical grip under the box. Keep the
                    // same head clearance as the prone rest while advancing on
                    // the forearms. Lowering to pistol height drives the wrist
                    // and muzzle through the floor before the next tread.
                    float lowEye=!toyDrawn?.158f:Equipment.FlagSelected?.53f*size:.183f;
                    var low=new Vector3(.009f*Mathf.Sin(stroke),lowEye+.006f*Mathf.Cos(stroke*2),.125f);
                // Shift the sightline toward the support hand during a downward
                // glance. The stroke and ground pads stay fixed to the terrain.
                if(!toyDrawn||Equipment.Selected==2&&!Equipment.Busy){
                    float glance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(16,55,pitch));
                    low.y+=.054f*glance;
                    low.z+=.043f*glance;
                }
                if(CrawlGround(transform.TransformPoint(low),out var ground,out _))
                    low.y+=Mathf.Clamp(ground.y-transform.position.y,-.045f,.111f);
                eyePosition=Vector3.Lerp(eyePosition,low,weight);
            }
            if(swimEye>0){
                var reach=Mathf.Lerp(eyePosition.z,.52f+.11f*Mathf.InverseLerp(25,75,pitch),swimEye);
                var axis=transform.forward;
                var pivot=transform.position+Vector3.up*eyePosition.y;
                if(Physics.SphereCast(pivot,.09f,axis,out var obstacle,reach,interactionMask,QueryTriggerInteraction.Ignore))
                    reach=Mathf.Max(0,obstacle.distance-.025f);
                eyePosition.z=reach;
            }
            ProtectEye(ref eyePosition,dt);
            view.transform.localPosition=eyePosition;
            if(Equipment?.Selected==32&&Equipment.eagle.kit.Placing)
                view.transform.position=Equipment.eagle.kit.Lean(view.transform.position,view.transform.forward);
            UpdateBreath(dt);
            if(now.y < -27) Damage(100);
        }

        void RiverMovement(float dt,Vector3 at,Vector3 movement,float distance,bool wet,bool oldSwimming,bool running,bool landed)
        {
            if(!wet)
            {
                wasWet=false;
                wakeDistance=wadeSteps=0;
                return;
            }
            var direction=distance>.003f ? Vector3.ProjectOnPlane(movement,Vector3.up).normalized : transform.forward;
            var below=Swimming && swimDepth>.38f;
            if(!below)
            {
                wakeDistance+=distance;
                if(wakeDistance>=.38f)
                {
                    wakeDistance%=.38f;
                    Water.Ripple(at-direction*.28f,Swimming ? .47f : .36f);
                }
            }
            if(Swimming)
            {
                if(!oldSwimming) Water.Splash(at+direction*.38f,direction,1.07f,"stroke");
                var next=swimPhase+dt*Mathf.Lerp(1.45f,Diving?3.75f:5.6f,Mathf.Clamp01(distance/dt/2.4f));
                if(!below && distance>.005f && swimPhase<Mathf.PI && next>=Mathf.PI)
                    Water.Splash(at+direction*.57f,direction,.82f,"stroke");
                swimPhase=next%(2*Mathf.PI);
                wadeSteps=0;
            }
            else if(body.isGrounded)
            {
                wadeSteps+=distance;
                if(!wasWet || landed || wadeSteps>=(Prone?.73f:ValleyAudio.StepDistance(running,false)))
                {
                    Water.Splash(at+direction*.28f,direction,landed ? 1.04f : running ? .81f : .63f,"wade",landed);
                    wadeSteps=0;
                }
            }
            wasWet=true;
        }

        void UpdateBreath(float dt)
        {
            var depth=Swimming ? world.Map.WaterLevel(view.transform.position)-view.transform.position.y : 0;
            var below=depth>.036f && world.Map.RiverAbove(view.transform.position);
            sound.WaterDepth(below ? depth : 0);
            if(below)
            {
                Air=Mathf.Max(0,Air-dt);
                bubbleAt-=dt;
                if(bubbleAt<=0)
                {
                    sound.Cue("bubbles",Air<4 ? .9f : .53f);
                    Water.Bubbles(view.transform.position+view.transform.forward*.42f-Vector3.up*.15f,Air<4 ? 11 : 5);
                    bubbleAt=Air<4 ? .82f : 2.4f;
                }
                if(Air<=0 && (breathTick+=dt)>=.93f)
                {
                    breathTick-=.93f;
                    Damage(12);
                    sound.Cue("drown");
                }
            }
            else
            {
                if(Underwater && Air<17) sound.Cue("gasp");
                Air=Mathf.Min(20,Air+6.5f*dt);
                bubbleAt=.15f;
                breathTick=0;
            }
            Underwater=below;
        }
        internal void RecoverHealth(float dt=0){
            if(Teams&&Health>0&&Health<100&&Air>0){
                int hp=Resupply.Treat(transform.position,Health,dt,ref aidTick);
                if(hp>0){Health+=hp;recoverAt=life+.2f;return;}
            }
            if(Health>0 && Health<100 && life>=recoverAt && Air>0)
            {
                Health++;
                recoverAt=life+.2f;
            }
        }

        internal struct HitCue { internal Vector3 direction; internal float until; }
        internal readonly HitCue[] hits=new HitCue[5];
        int hitIndex;
        internal float HitFade(HitCue hit)=>Mathf.Clamp01((hit.until-life)/.47f);

        void Damage(int points,Vector3 toward=default)
        {
            if(points<=0||Staging||StrategicView&&(StrategicView.CombatBlocked||StrategicView.Riding))return;
            StrategicView?.RecordLoss(null,Mathf.Min(Health,points));
            if(toward.sqrMagnitude>.00001f)
                hits[hitIndex++%hits.Length]=new HitCue{direction=toward.normalized,until=life+.47f};
            else flashUntil=life+.47f;
            Health=Mathf.Max(0,Health-points);
            recoverAt=recoverStart=life+4;
            if(PhoneActive)EndPhone(Health>0);
        }

        internal void FireDamage(int points) => Damage(points);
        [Header("NPCs and animation reviews")]
        [Range(1,4)] public int practicePopulation=2;
        [Min(.2f)] public float practiceRespawnSeconds=5f;
        [Min(.2f)] public float practiceRagdollSeconds=4f;
        [Range(.7f,1.4f)] public float practicePace=1f;
        internal readonly ValleyCharacterDemo[] attendants=new ValleyCharacterDemo[4];
        readonly float[] attendantDownTime=new float[4],retryTime=new float[4];
        bool managingPractice;

        bool FindPracticeFloor(int slot,bool replacement,out Vector3 floor)
        {
            floor=default;
            var centre=ValleyManifest.Point(world.Map.spawn);
            if(schoolRange){
                // The former flat practice pad is now a sloping path beside the water.
                for(int n=0;n<96;n++){
                    float angle=slot*90+22.5f*(n%16);
                    var probe=centre+Quaternion.Euler(0,angle,0)*Vector3.forward*(5.5f+2*(n/16));
                    if(!Physics.Raycast(probe+Vector3.up*3,Vector3.down,out var hit,7,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.normal.y<.85f)continue;
                    var at=hit.point;
                    if((at-transform.position).sqrMagnitude<16||!world.Map.Walkable(at)||
                        world.Map.RiverAbove(at+Vector3.up*.1f)||!StableFooting(at)||
                        Physics.CheckCapsule(at+Vector3.up*.46f,at+Vector3.up*1.7f,.35f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    bool occupied=false;
                    foreach(var other in attendants)if(other&&(other.Position-at).sqrMagnitude<4)occupied=true;
                    if(!occupied){floor=at;return true;}
                }
            }
            for(int i=0;i<12;i++)
            {
                var probe=centre+new Vector3((slot%2==0?-1:1)*(3.5f+i%3*2),
                    1.2f,6.8f+slot*2.9f+i/3*3.2f);
                if(!Physics.Raycast(probe,Vector3.down,out var hit,2,Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)||hit.normal.y<.9f||Mathf.Abs(hit.point.y-centre.y)>.19f)continue;
                var at=hit.point;
                var offset=at-transform.position;
                if(!world.Map.Walkable(at)||offset.sqrMagnitude<16 ||
                    Physics.CheckCapsule(at+Vector3.up*.39f,at+Vector3.up*1.77f,.36f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(replacement && offset.sqrMagnitude<144 && Vector3.Dot(view.transform.forward,offset.normalized)>.68f)continue;
                bool clear=true;
                foreach(var other in attendants)
                    if(other && (other.Pelvis.position-at).sqrMagnitude<4)clear=false;
                if(clear){floor=at;return true;}
            }
            return false;
        }

        [Range(.95f,2.4f)] public float freezeDistance=1.7f;
        [Range(1,12)] public float freezeCooldown=4;
        internal ValleyCharacterDemo FreezePartner {get;private set;}
        ValleyCharacterDemo freezeCandidate;
        float freezeReady,freezeStart,freezeNoticeUntil;
        bool restoreToy,playingFreeze;
        string freezeNotice;

        void EndFreeze()
        {
            if(freezeCandidate)freezeCandidate.Response=ValleyCharacterDemo.Greeting.Patrol;
            freezeCandidate=null;
            if(!playingFreeze)return;
            if(FreezePartner){
                FreezePartner.InExchange=false;
                FreezePartner.Answering=false;
                FreezePartner.ExchangePhase=0;
                FreezePartner.Response=ValleyCharacterDemo.Greeting.Patrol;
            }
            FreezePartner=freezeCandidate=null;
            playingFreeze=false;
            freezeReady=life+freezeCooldown;
            SetDrawn(restoreToy,false);
        }

        bool StepFreeze(float dt,bool pressed)
        {
            // Only the practice roster accepts a deliberate challenge. Looking at a
            // soldier in a match must never lock input or interrupt other patrols.
            if(!managingPractice||(!InRange&&BattleLive)){
                if(playingFreeze||freezeCandidate)EndFreeze();
                freezeNoticeUntil=0;
                return false;
            }
            if(!playingFreeze)
            {
                if(freezeCandidate)freezeCandidate.Response=ValleyCharacterDemo.Greeting.Patrol;
                freezeCandidate=null;
                if(life<freezeReady||Swimming||Prone||held||seated||
                   !body.isGrounded||gesture!=Gesture.Idle||Equipment.Busy)return false;
                float nearest=freezeDistance;
                foreach(var npc in attendants)
                {
                    if(!npc||npc.Fallen||npc.Swimming||!npc.isActiveAndEnabled)continue;
                    var delta=npc.Position-transform.position;
                    if(Mathf.Abs(delta.y)>.28f)continue;
                    delta.y=0;
                    float distance=delta.magnitude;
                    if(distance<.92f||distance>nearest||Vector3.Dot(transform.forward,delta.normalized)<.55f)continue;
                    if(Physics.Raycast(transform.position+Vector3.up,delta.normalized,out var hit,distance,
                       interactionMask,QueryTriggerInteraction.Ignore)&&hit.collider.transform!=npc.Figure)continue;
                    nearest=distance;
                    freezeCandidate=npc;
                }
                if(!freezeCandidate)return false;
                freezeCandidate.Response=ValleyCharacterDemo.Greeting.Talking;
                if(!pressed)return false;
                FreezePartner=freezeCandidate;
                FreezePartner.Response=ValleyCharacterDemo.Greeting.Yielding;
                FreezePartner.InExchange=playingFreeze=true;
                freezeStart=life;
                restoreToy=toyDrawn;
                SetDrawn(false,false);
                moveVelocity=Vector3.zero;
                GetComponent<ValleyYunmi>()?.Perform("wave",1.25f);
            }
            var other=FreezePartner;
            if(!other||!other.isActiveAndEnabled||other.Fallen||other.Swimming||
               Vector3.Distance(transform.position,other.Position)>freezeDistance+.15f)
            {
                EndFreeze();
                freezeNotice="CANCELLED";
                freezeNoticeUntil=life+.7f;
                return false;
            }
            float progress=Mathf.Clamp01((life-freezeStart)*.75f);
            var look=other.Position-transform.position;
            yaw=Mathf.MoveTowardsAngle(yaw,Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg,dt*260);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            pitch=Mathf.MoveTowards(pitch,0,dt*160);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
            other.ExchangePhase=progress;
            other.Answering=false;
            Prompt="OK, YOU WIN!";
            Equipment.Advance(dt,false,false,false,false,0,0,gait);
            Animate(dt,default);
            if(progress>=1)
            {
                freezeNotice="YOU WIN";
                freezeNoticeUntil=life+.85f;
                EndFreeze();
            }
            return true;
        }

        internal void AdvanceAttendants(float dt)
        {
            if(!managingPractice)return;
            for(int i=0;i<attendants.Length;i++)
            {
                var npc=attendants[i];
                if(npc && (i>=practicePopulation || npc.Fallen))
                {
                    if(i<practicePopulation && (attendantDownTime[i]+=dt)<practiceRagdollSeconds)continue;
                    npc.gameObject.SetActive(false);
                    Destroy(npc.gameObject);
                    attendants[i]=null;
                    retryTime[i]=practiceRespawnSeconds;
                    continue;
                }
                if(npc || i>=practicePopulation || (retryTime[i]-=dt)>0)continue;
                if(!FindPracticeFloor(i,attendantDownTime[i]>0,out var spot)){retryTime[i]=.6f;continue;}
                npc=Facilities.CreateAnimationDemo();
                var style=PracticeKit(i);
                npc.BeginPatrol(spot,i%2==1,transform,practicePace,style);
                attendants[i]=npc;
                attendantDownTime[i]=0;
            }
        }

        internal ValleyCharacterDemo SetAnimationDemo(bool present,bool autonomous=false)
        {
            managingPractice=present && autonomous;
            if(!managingPractice)
                for(int i=0;i<attendants.Length;i++)
                {
                    if(attendants[i])
                    {
                        attendants[i].gameObject.SetActive(false);
                        Destroy(attendants[i].gameObject);
                        attendants[i]=null;
                    }
                    attendantDownTime[i]=retryTime[i]=0;
                }
            if(present && !autonomous && !characterDemo)characterDemo=Facilities.CreateAnimationDemo();
            if(characterDemo)characterDemo.gameObject.SetActive(present&&!autonomous);
            if(!managingPractice)return characterDemo;
            AdvanceAttendants(0);
            return attendants[0];
        }

        internal void ScoreTarget()
        {
            if(!InRange) return;
            if(MarkedCount>=targets.Length)
            {
                rangeEnd=life-rangeStart;
                sound.Cue("target-finish");
            }
            else sound.Cue("target-mark");
        }

        void OnControllerColliderHit(ControllerColliderHit contact)
        {
            using var bodyContact=new FieldTrace.Measurement("Player.Hit");
            if(exposure&&Mathf.Abs(contact.normal.y)<.48f)exposure.Rub(contact.normal,moveVelocity);
            if(held || moveVelocity.sqrMagnitude<.9f) return;
            using var timer=new FieldTrace.Measurement("Player.onHit");
            var item=contact.collider.GetComponentInParent<ValleyFixture>();
            if(!item) return;
            if(item.kind is "carBody" or "carDoor" or "carLid" or "glass")
            {
                var closing=-Vector3.Dot(moveVelocity,contact.normal);
                if(closing>4.0f && life<carRamReadyUntil && life>carRamCooldown)
                {
                    carRamReadyUntil=0;
                    carRamCooldown=life+.8f;
                    item.ToyImpact(Mathf.Clamp((closing-3.2f)*.55f,.35f,1.6f),contact.point,-contact.normal);
                    item.effects?.Cue(item.ImpactMaterial=="glass" ? "window" : "metal-ricochet",contact.point,.65f);
                }
                return;
            }
            if(item.kind is not ("table" or "chair" or "tube")) return;
            var push=Vector3.ProjectOnPlane(moveVelocity,Vector3.up)*.085f;
            item.Nudge(push,contact.point+Vector3.up*.2f,.05f);
        }

        void Respawn()
        {
            sound.StopRewind();
            if(StrategicView&&StrategicView.RunningSession)
            {
                StrategicView.ReturnAfterDeath();
                return;
            }
            var spawn=world.Map.spawn;
            RespawnAt(ValleyManifest.Point(spawn),spawn[3]*Mathf.Rad2Deg,-spawn[4]*Mathf.Rad2Deg);
        }

        internal void RespawnAt(Vector3 position,float heading,float elevation)
        {
            melee?.Hide();meleeLean=0;
            if(exposure)exposure.ResetFinish();
            deathAge=0;
            flashUntil=0;
            System.Array.Clear(hits,0,hits.Length);
            hitIndex=0;
            if(Rewinding&&deathFov>0)view.fieldOfView=deathFov;
            StopLift();DropTow();
            killer=null;holdRespawn=0;
            sound.StopRewind();sound.ClearCloseCalls();
            if(held) held.Toss(Vector3.zero);
            held=task=null;
            gesture=Gesture.Idle;
            Equipment.Cancel();
            Resupply.Cancel();
            Equipment.RecoverLaunchers();
            Equipment.ResetAmmunition();
            toyDrawn=true;
            Air=20;
            if(!Teams)ClearRivals();
            Health=100;
            rewindTime=stumbleTime=drowningTime=0;
            fallenTime=-1;
            recoveryReleased=false;
            Warp(position,heading,elevation);
            IssueLoadout();
        }

        void FindTarget()
        {
            focus=null;
            Prompt=life<noticeUntil ? interactionNotice : Equipment.Notice;
            if(Paused) return;
            if(seated) {if(Prompt.Length==0) Prompt="E  STAND"; return;}
            if(held != null) {if(Prompt.Length==0) Prompt="H  SET DOWN     T  TOSS"; return;}
            if(Equipment.Busy || gesture==Gesture.Throw) return;
            if(CloseWeapon){Prompt=melee.id==ValleyMelee.Club?"GYM CLUB   LMB SWING   RMB OVERHEAD":"PARENTS YEDO   LMB SLASH   RMB CUT / THRUST";return;}
            if(bagSelected){Prompt=BagHint;return;}
            if(!Physics.Raycast(view.transform.position,view.transform.forward,out var hit,2.26f,interactionMask,QueryTriggerInteraction.Collide))
            {
                if(Facilities.NearTentDoor(transform.position)) Prompt="CTRL  CROUCH TO ENTER";
                else if(!toyDrawn && Equipment.OwnsSelection) Prompt="H  DRAW";
                return;
            }
            focus=hit.collider.GetComponentInParent<ValleyFixture>();
            if(!focus) return;
            if(!Swimming && focus.CanUse) Prompt=focus.UsePrompt;
            else if(!Swimming && focus.IsSeat) Prompt="H  PICK UP     E  SIT";
            else if(focus.equipmentSlot>0) Prompt="H  PICK UP MINICAR LAUNCHER";
            else if(focus.CanPickup) Prompt="H  PICK UP";
        }

        public void BeginPickup(ValleyFixture target)
        {
            if (!target || !target.CanPickup || gesture!=Gesture.Idle) return;
            SetDrawn(false,true);
            gesture=Gesture.Reach;
            task=target;
            moment=0;
        }

        public bool BeginPlacement()
        {
            if(!held || gesture!=Gesture.Carry)return false;
            var head=view.transform;
            placementSupport=null;
            if(held.small && Physics.Raycast(head.position,head.forward,out var aimed,2.15f,interactionMask,QueryTriggerInteraction.Ignore) &&
                aimed.normal.y>.60f)
            {
                var furniture=aimed.collider.GetComponentInParent<ValleyFixture>();
                if(furniture && furniture.TrySurface(held,aimed.point,out var resting))
                {
                    placementSupport=furniture;
                    placementLocal=furniture.transform.InverseTransformPoint(resting);
                    BeginLowering(resting);
                    return true;
                }
            }
            var front=Mathf.Max(.20f,Mathf.Max(held.size.x,held.size.z)*.5f)+(held.small ? .49f : .69f);
            foreach(var offset in PlacementOffsets)
            {
                var point=transform.position+transform.forward*(front+offset.y)+transform.right*offset.x;
                if(TryFloorPlacement(point)) return true;
            }
            ShowInteractionNotice("NEED ROOM TO SET DOWN");
            return false;
        }

        bool TryFloorPlacement(Vector3 point)
        {
            var from=point+Vector3.up*1.66f;
            if(!Physics.Raycast(from,Vector3.down,out var surface,2.4f,interactionMask,QueryTriggerInteraction.Ignore) ||
                Vector3.Dot(surface.normal,Vector3.up)<.55f || !world.Map.Walkable(surface.point) ||
                surface.point.y-transform.position.y>.94f) return false;
            var approach=surface.point+Vector3.up*.13f-view.transform.position;
            if(Physics.SphereCast(view.transform.position,.035f,approach.normalized,out _,
                Mathf.Max(0,approach.magnitude-.095f),interactionMask,QueryTriggerInteraction.Ignore)) return false;
            var itemRadius=Mathf.Max(.04f,Mathf.Min(held.size.x,held.size.z)*.43f);
            if(Physics.CheckSphere(surface.point+Vector3.up*(itemRadius+.045f),itemRadius,interactionMask,QueryTriggerInteraction.Ignore))
                return false;
            var supportItem=surface.collider.GetComponentInParent<ValleyFixture>();
            if(supportItem && supportItem.TrySurface(held,surface.point,out var top))
            {
                placementSupport=supportItem;
                placementLocal=supportItem.transform.InverseTransformPoint(top);
                BeginLowering(top);
            }
            else BeginLowering(surface.point+Vector3.up*.012f);
            return true;
        }

        void ShowInteractionNotice(string message)
        {
            interactionNotice=Prompt=message;
            noticeUntil=life+1.18f;
        }

        void BeginLowering(Vector3 destination)
        {
            setDown=destination;
            setDownFrom=held.transform.position;
            setDownTurn=held.transform.rotation;
            gesture=Gesture.Lower; moment=0;
        }

        void Animate(float dt,Controls controls)
        {
            moment+=dt;
            float blend=0, grasp=0;
            switch(gesture)
            {
                case Gesture.Reach:
                    if(!task || !task.CanPickup) {task=null;gesture=Gesture.Idle;break;}
                    blend=Ease(moment/.33f);
                    grasp=Ease((moment-.18f)/.22f)*.87f;
                    if(moment>=.43f) { held=task; held.Pickup(); carryRotation=held.transform.rotation; gesture=Gesture.Carry; moment=0; }
                    break;
                case Gesture.Carry:
                    blend=1; grasp=held.kind is "cup" or "flask" or "tumbler" ? .62f : .88f;
                    var depth=ValleyNajinAssets.Available?(held.small?.28f:.30f):held.small ? .46f : Mathf.Clamp(.48f+held.size.z*.24f,.50f,.70f);
                    var shift=new Vector3(held.small ? (ValleyNajinAssets.Available?.14f:.19f) : 0,ValleyNajinAssets.Available?(held.small?-.14f:-.20f):held.small ? -.19f : -.32f,depth);
                    shift.y+=Mathf.Sin(gait)*Mathf.Min(.024f,carryVelocity.magnitude*.015f);
                    var localTarget=view.transform.TransformPoint(shift);
                    var from=view.transform.position;
                    var span=localTarget-from;
                    if(Physics.SphereCast(from,.048f,span.normalized,out var obstacle,span.magnitude,interactionMask,QueryTriggerInteraction.Ignore))
                        localTarget=from+span.normalized*Mathf.Max(.10f,obstacle.distance-.095f);
                    var origin=localTarget-held.transform.TransformVector(held.LocalContact);
                    held.transform.position=Vector3.SmoothDamp(held.transform.position,origin,ref carryVelocity,
                        .07f+Mathf.Clamp01(held.mass*.10f)*.12f,10,dt);
                    carryRotation=Quaternion.Slerp(carryRotation,transform.rotation,1-Mathf.Exp(-dt*(held.small?12:6)));
                    held.transform.rotation=carryRotation;
                    break;
                case Gesture.Use:
                    if(!task || task.Broken || !task.gameObject.activeInHierarchy) {task=null;gesture=Gesture.Idle;break;}
                    var hold=task.kind is "door" or "burner";
                    var activation=task.kind=="door" ? .48f : .26f;
                    if(hold && (!controls.interactHeld || task.kind=="burner" &&
                        Vector3.Distance(view.transform.position,task.Contact)>2.48f) && !releaseUse)
                    {
                        task.Release();
                        releaseUse=true;
                        moment=Mathf.Max(moment,.51f);
                    }
                    if(task.kind=="door" && !used && focus!=task)
                    {
                        releaseUse=true;
                        moment=Mathf.Max(moment,.51f);
                    }
                    var finishing=task.kind!="burner" || releaseUse || !task.Igniting;
                    blend=Ease(moment/.26f)*(finishing ? 1-Ease((moment-.57f)/.27f) : 1);
                    grasp=Ease((moment-.13f)/.18f)*.64f;
                    if(moment>=activation && !used && !releaseUse)
                    {
                        used=true;
                        if(task.Use()) sound.Cue("use-"+task.kind);
                        else sound.Cue("power",.72f);
                    }
                    if(moment>=.85f && finishing) { gesture=Gesture.Idle; task=null; }
                    break;
                case Gesture.Lower:
                    if(placementSupport && held.IsCarried)
                    {
                        var hint=placementSupport.transform.TransformPoint(placementLocal);
                        if(!placementSupport.TrySurface(held,hint,out setDown))
                        {
                            placementSupport=null;
                            gesture=Gesture.Carry;
                            drawAfterPlacement=false;
                            blend=1;grasp=.84f;
                            break;
                        }
                    }
                    var lowering=Ease(moment/.38f);
                    if(held.IsCarried)
                    {
                        held.transform.position=Vector3.Lerp(setDownFrom,setDown,lowering);
                        held.transform.rotation=Quaternion.Slerp(setDownTurn,transform.rotation,lowering);
                    }
                    blend=1-Ease((moment-.33f)/.29f); grasp=.86f*(1-Ease((moment-.32f)/.19f));
                    if(moment>=.40f && held.IsCarried) held.SetDown(setDown,placementSupport);
                    if(moment>=.63f)
                    {
                        held=task=placementSupport=null; gesture=Gesture.Idle;
                        if(drawAfterPlacement)
                        {
                            SetDrawn(true,false);
                            Equipment.Select(pendingSlot);
                            drawAfterPlacement=false;
                        }
                    }
                    break;
                case Gesture.Throw:
                    blend=1-Ease((moment-.18f)/.29f);
                    grasp=.88f*(1-Ease((moment-.13f)/.09f));
                    if(held)
                    {
                        var local=new Vector3(.23f,-.23f+.18f*Ease(moment/.18f),.39f+.29f*Ease(moment/.18f));
                        held.transform.position=Vector3.Lerp(held.transform.position,
                            view.transform.TransformPoint(local)-held.transform.TransformVector(held.LocalContact),Ease(dt*26));
                        if(moment>=.19f)
                        {
                            held.transform.position=Equipment.ClearCastPoint(held.transform.position);
                            held.CastBy(this,null,view.transform.forward*(7.9f/(1+held.mass*.1f))+Vector3.up+moveVelocity*.44f);
                            held=null;
                        }
                    }
                    if(moment>=.49f) {task=null;gesture=Gesture.Idle;}
                    break;
            }
            Stamp(6);
            Equipment.SettleLoad(dt);
            hands.Drive(task,blend,grasp,Equipment,Swimming,Swimming ? swimPhase : gait,dt);
            Equipment.FinishHandPose();
        }

        static float Ease(float t) { t=Mathf.Clamp01(t); return t*t*(3-2*t); }

    }
}
