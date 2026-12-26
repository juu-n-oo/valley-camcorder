using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using System.Linq;
using Pose=ValleyCamcorder.ValleyGearAssets.Pose;

namespace ValleyCamcorder
{
    public sealed class ValleyEquipment
    {
        const int RootPose=0, SupportPose=1, CartridgePose=2, CapPose=3, HandCarPose=4, ShellPose=5;
        const float ViewScale=.56f, PartLifetime=30, Slot=.086f, ElevatorStep=.051f;
        const float PistolExit=.33f, RifleExit=.62f, SmgExit=.70f;
        const int Rifle=0, Pistol=1, Smg=2;
        static readonly string[] Labels={"RIFLE","PISTOL","SMG"};
        static readonly int[] RifleOrder={5,0,1,2,3,4};
        static readonly float[] FeedTime={.105f,.115f,.081f}, StartTime={.132f,.147f,.119f};
        static readonly float[] BoosterPitch={.97f,1,1.08f};

        sealed class Cartridge
        {
            public readonly List<int> cars=new();
            public bool sealedCap,removed;
            public int Count
            {
                get
                {
                    int count=0;
                    foreach(var car in cars) if(car>=0) count++;
                    return count;
                }
            }
            public Cartridge(int capacity,bool sealedCap,bool skip=false)
            {
                this.sealedCap=sealedCap;
                for(int i=0;i<capacity;i++)
                    cars.Add(skip && i is (3 or 9 or 10 or 11) ? -1 : capacity==6 ? RifleOrder[i] : i%6);
            }
        }

        sealed class Launcher
        {
            public ValleyGearAssets.Model model;
            public ValleyGearAssets.Clip hip, sight;
            public Transform root, magazine, cap, handCar, railCar;
            public Transform[] shell, cart, slots;
            public readonly List<Cartridge> spares=new();
            public Cartridge loaded;
            public GameObject onGround;
            public int reserve, nextCar;
            public float belt,boosterAngle;
        }

        readonly Launcher[] launchers;
        readonly ValleyFlagCase flagCase;
        internal ValleyFlagCase ReviewFlagCase=>flagCase;
        bool flagSelected,eagleSelected;
        ValleyEagle desert,glock,revolver,m9,mac,uzi,spas,m1887,m1897,m30;
        internal ValleyEagle eagle {get;private set;}
        internal void PrepareEagle(){
            desert??=new ValleyEagle(owner,rig);
            glock??=new ValleyEagle(owner,rig,glock:true);
            m30??=new ValleyEagle(owner,rig,m30:true);
            m1897??=new ValleyEagle(owner,rig,m1897:true);
            m1887??=new ValleyEagle(owner,rig,m1887:true);
            spas??=new ValleyEagle(owner,rig,spas:true);
            uzi??=new ValleyEagle(owner,rig,uzi:true);
            mac??=new ValleyEagle(owner,rig,mac:true);
            m9??=new ValleyEagle(owner,rig,m9:true);
            revolver??=new ValleyEagle(owner,rig,revolver:true);
            // Warm the same instances used by the inventory before patrols draw them.
            if(eagle==null)
                for(int i=ValleyEagle.FirstField;i<=ValleyEagle.LastField;i++)fieldKit[i]??=new ValleyEagle(owner,rig,model:i);
            eagle??=desert;
        }
        internal bool FlagSelected=>flagSelected;
        readonly Camera camera;
        readonly ValleyAudio sound;
        readonly Collider player;
        readonly ValleyPlayer owner;
        readonly Transform rig;
        readonly float hipFov;
        readonly List<GameObject> launched=new();
        int selected=Pistol, pending=-1, shots, dropped, rifleBatch;
        float gaitWeight,lowerPhase;
        float draw, aim, actionTime, cycleTime, cycleStart, leftInFrame, press, kick, swayX,swayY,clock;
        float boostCharge;
        Vector2 reticleOffset;
        Vector3 trackStart,trackExit,trackHeading;
        internal Vector3 VisibleMuzzle => trackExit;
        internal Vector3 WashPoint => eagleSelected?eagle.Muzzle:trackExit;
        internal bool DoorRetention {get;set;}
        Ray sightRay;
        RaycastHit? nearObstruction;
        bool aiming, cycle, warm, queueReload, testing, power=true, jammed, emptyRifle, aimAfterClose, waitForRelease;
        string notice;
        float noticeUntil;
        ValleyGearAssets.Clip action;
        Cartridge incoming, outgoing;
        Pose[] closingFrom;

        internal Transform PresentationRoot => rig;
        internal bool ShoulderEnd(out Vector3 end){
            end=default;
            if(flagSelected||!Visible)return false;
            if(eagleSelected)return eagle.ShoulderEnd(out end);
            if(selected==Pistol)return false;
            float rear=float.PositiveInfinity;
            foreach(var part in Current.shell){
                if(!part.TryGetComponent<MeshRenderer>(out var shell))continue;
                var bounds=shell.localBounds;
                var c=bounds.center;
                var e=bounds.extents;
                var axis=part.InverseTransformDirection(Current.root.forward);
                float z=Vector3.Dot(part.TransformPoint(c)-Current.root.position,Current.root.forward)
                    -Vector3.Dot(Vector3.Scale(e,part.lossyScale),new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)));
                if(z>=rear)continue;
                rear=z;
                end=part.TransformPoint(c);
                end+=Current.root.forward*(z-Vector3.Dot(end-Current.root.position,Current.root.forward));
            }
            return rear<float.PositiveInfinity;
        }
        public ValleyGearAssets Assets { get; }
        Launcher Current => launchers[selected];
        readonly ValleyEagle[] fieldKit=new ValleyEagle[ValleyEagle.LastField+1];
        public int Selected => eagleSelected?(eagle.field!=0?eagle.field:eagle.M30?15:eagle.M1897?14:eagle.M1887?13:eagle.Spas?12:eagle.Uzi?11:eagle.Mac?10:eagle.M9?9:eagle.Revolver?8:eagle.Glock?7:6):flagSelected?5:selected+1;
        public string Label => (Array.IndexOf(owner.gadgets,Selected)+1)+" "+(eagleSelected?(eagle.field!=0?ValleyEagle.FieldName(eagle.field):eagle.M30?(eagle.RifleMode?"M30 RF":"M30 SG"):eagle.M1897?"M1897":eagle.M1887?"M1887":eagle.Spas?"SPAS-12":eagle.Uzi?"UZI":eagle.Mac?"MAC-10":eagle.M9?"M9":eagle.Revolver?"REVOLVER":eagle.Glock?"GLOCK 18":"DESERT EAGLE"):flagSelected?"FLAG CASE":Labels[selected]);
        public string AmmoKind=>eagleSelected?"marble":flagSelected?"rocket":Current.model.ammoKind;
        public int Ammo => eagleSelected?eagle.ammo:flagSelected?flagCase.Ammo:Current.loaded.Count;
        public int Capacity => eagleSelected?eagle.Capacity:flagSelected?1:Current.model.capacity;
        public int SlotColor(int slot) => eagleSelected?(slot<Ammo?0:-1):flagSelected?(flagCase.Ammo==1?0:-1):slot<Current.loaded.cars.Count ? Current.loaded.cars[slot] : -1;
        public int Reserve => eagleSelected?eagle.reserve:flagSelected?flagCase.Reserve:selected==Rifle ? Current.reserve : Current.spares.Count+(Ammo>0 ? 1 : 0);
        public int Total
        {
            get
            {
                if(flagSelected||eagleSelected)return Ammo+Reserve;
                var total=Ammo+Current.reserve;
                foreach(var cart in Current.spares) total+=cart.Count;
                return total;
            }
        }
        public bool Powered => power;
        public bool Aiming => eagleSelected?eagle.aim>.12f:flagSelected?flagCase.Aim>.12f:aiming || aim>.12f;
        public float Aim => eagleSelected?eagle.aim:flagSelected?flagCase.Aim:aim;
        public bool Busy => eagleSelected?eagle.reload>0:flagSelected?flagCase.Busy||pending>=0:action!=null || cycle || pending>=0;
        public string Action => eagleSelected?(Busy?"reload":""):flagSelected?flagCase.State.ToString():action?.name ?? "";
        public bool Visible => eagleSelected?eagle.Visible:flagSelected?flagCase.Visible:draw>.075f && Current.root.gameObject.activeInHierarchy;
        public Vector3 Grip => MainHand.Point;
        internal ValleyHandContact MainHand => eagleSelected?eagle.Contact(false,owner.Bicycle):flagSelected?flagCase.Right:MoldedGrip(Current,Current.model.grip,owner.Bicycle?-1:1,
            Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.trigger)-Vector3.forward*(press*.0045f)),
            selected==Pistol&&action==null?owner.momentum.GripCorrection.z*draw:0);
        ValleyHandContact? supportHand;
        internal ValleyHandContact? SupportHand {get=>owner.Prone&&owner.CrawlCamera>.2f&&!Busy&&Aim<.05f&&Selected==2&&!flagSelected&&!eagleSelected?(ValleyHandContact?)null:eagleSelected?eagle.field==30?(ValleyHandContact?)null:eagle.Contact(true,owner.Bicycle):flagSelected?flagCase.Left:supportHand; private set=>supportHand=value;}
        internal Vector2 ReticleOffset => eagleSelected?Vector2.zero:reticleOffset;
        internal bool ShowReticle => Visible && (!eagleSelected||!Busy&&Aim<.8f) && action==null && pending<0;

        internal Vector2 ProjectThirdPersonAim()
        {
            if(!Visible||flagSelected)return Vector2.zero;
            Vector3 point;
            if(eagleSelected)point=eagle.SightPoint;
            else{
                var distance=Current.model.reach;
                point=Physics.Raycast(sightRay,out var hit,distance,owner.interactionMask,QueryTriggerInteraction.Ignore)
                    ?hit.point:sightRay.GetPoint(distance);
            }
            var fitted=camera.WorldToViewportPoint(point);
            if(fitted.z<=0)return Vector2.zero;
            return new Vector2(Mathf.Clamp(fitted.x-.5f,-.44f,.44f),Mathf.Clamp(fitted.y-.5f,-.44f,.44f));
        }
        public float Draw => eagleSelected?eagle.draw:flagSelected?flagCase.Draw:draw;
        public string Notice => clock<noticeUntil ? notice : "";
        int FieldShots {
            get {
                int total=0;
                for(int i=ValleyEagle.FirstField;i<=ValleyEagle.LastField;i++)total+=fieldKit[i]?.shots??0;
                return total;
            }
        }
        public int Shots => FieldShots+shots+flagCase.Shots+(desert?.shots??0)+(glock?.shots??0)+(revolver?.shots??0)+(m9?.shots??0)+(mac?.shots??0)+(uzi?.shots??0)+(spas?.shots??0)+(m1887?.shots??0)+(m1897?.shots??0)+(m30?.shots??0);
        public int Discarded => dropped;
        internal int VisibleLaunchers
        {
            get
            {
                int count=0;
                foreach(var gear in launchers) if(gear.root.gameObject.activeInHierarchy) count++;
                return count;
            }
        }
        public Vector3 LastLaunch { get; private set; }
        public Vector3 LastMuzzle { get; private set; }
        public Vector3 LastRailHeading { get; private set; }
        internal bool CarOnTrack => Current.railCar.gameObject.activeInHierarchy;
        internal Transform LoadingCar => !eagleSelected&&!flagSelected&&selected==Rifle&&Current.handCar.gameObject.activeInHierarchy ? Current.handCar : null;
        internal ValleyHandContact? RifleServiceHand { get; private set; }
        internal Vector3? RifleDoorPad { get; private set; }
        internal float RifleServiceWeight { get; private set; }
        internal float RifleRearGripWeight { get; private set; }
        internal float LoadingGrip
        {
            get
            {
                if(!LoadingCar)return 0;
                if(Action=="gather"||RetryOffset>.001f)return 1;
                var mark=action?.marks.FirstOrDefault(m=>m.sound=="slide");
                var push=mark?.time??.42f;
                return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(push-.065f,push-.020f,actionTime));
            }
        }
        internal bool LoadingPush=>LoadingCar&&LoadingGrip<.5f;
        internal Vector3 LoadingPushPoint=>Current.root.TransformPoint(new Vector3(.086f,.033f,.235f));
        internal Transform WeaponRoot=>eagleSelected?eagle.root:flagSelected?flagCase.Root:Current.root;
        public Transform Magazine => eagleSelected?eagle.mag:Current.magazine;
        public bool InspectionMotor => testing;
        public bool CanAct => !eagleSelected&&!flagSelected&&draw>.68f && pending<0 && !Current.onGround;
        public bool OwnsSelection => eagleSelected||flagSelected||!Current.onGround;
        public float Trigger => eagleSelected?eagle.Press:press;
        internal float CastSwing { private get; set; }

        public ValleyEquipment(Camera camera,GameObject original,Collider player,ValleyAudio sound,ValleyPlayer owner)
        {
            this.camera=camera;
            this.player=player;
            this.sound=sound;
            this.owner=owner;
            hipFov=camera.fieldOfView;
            Assets=new ValleyGearAssets(original);
            original.SetActive(false);
            rig=Child(camera.transform,"Mini-car equipment");
            rig.localScale=Vector3.one*(ValleyNajinAssets.Available?.40f:ViewScale);
            flagCase=ValleyFlagCase.Create(owner,camera,rig);
            launchers=Array.ConvertAll(Assets.Data.gears,Build);
            // Build the first trail and projectile of each colour before first use.
            for(int key=0;key<prepared.Length;key++)prepared[key]=MakeShot(key%6,key>=6,true);
            ResetAmmunition();
        }

        internal void ResetAmmunition(){
            Cancel();
            jammed=emptyRifle=aimAfterClose=waitForRelease=false;
            power=true;
            flagCase.ResetAmmunition();
            foreach(var field in fieldKit)field?.Reset();
            desert?.Reset();glock?.Reset();revolver?.Reset();m9?.Reset();mac?.Reset();uzi?.Reset();spas?.Reset();m1887?.Reset();m1897?.Reset();m30?.Reset();
            if(eagle!=null&&Array.IndexOf(owner.gadgets,Selected)<0){
                int equipped=Array.Find(owner.gadgets,id=>id!=4&&!ValleyResupply.IsFieldItem(id));
                Select(equipped);
            }
            foreach(var gear in launchers){
                gear.loaded=new Cartridge(gear.model.capacity,false);
                gear.spares.Clear();
                gear.reserve=gear.nextCar=0;
                gear.belt=gear.boosterAngle=0;
            }
            launchers[Rifle].reserve=18;
            for(int i=0;i<4;i++) launchers[Pistol].spares.Add(new Cartridge(5,true));
            launchers[Smg].spares.Add(new Cartridge(20,true));
            launchers[Smg].spares.Add(new Cartridge(20,true));
        }

        Launcher Build(ValleyGearAssets.Model model)
        {
            var gear=new Launcher {model=model,hip=model.Motion("hip"),sight=model.Motion("aim"),
                loaded=new Cartridge(model.capacity,false),root=Child(rig,model.kind)};
            gear.shell=Array.ConvertAll(model.shell,id=>Assets.NewPart(id,gear.root,"Launcher part"));
            gear.magazine=Child(gear.root,"Cartridge");
            gear.cart=Array.ConvertAll(model.magazine,part=>Assets.NewPart(part.mesh,gear.magazine,"Cartridge part"));
            if(model.cap>=0) gear.cap=Assets.NewPart(model.cap,gear.root,"Shipping cap");
            gear.slots=new Transform[model.capacity];
            for(int i=0;i<gear.slots.Length;i++)
                gear.slots[i]=Assets.NewPart(model.looseCars[0],gear.cart.Length>0 ? gear.magazine : gear.root,model.kind=="smg"?"Loaded glass marble":"Loaded mini-car");
            if(model.kind=="rifle")
            {
                gear.handCar=Assets.NewPart(Assets.Data.carIds[0],gear.root,"Mini-car being loaded");
                gear.handCar.gameObject.SetActive(false);
            }
            gear.railCar=Assets.NewPart(model.kind=="smg"?model.looseCars[0]:Assets.Data.carIds[0],gear.root,model.kind=="smg"?"Glass marble on orange track":"Mini-car on orange track");
            gear.railCar.gameObject.SetActive(false);
            gear.root.gameObject.SetActive(false);
            return gear;
        }

        static Transform Child(Transform parent,string name)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent,false);
            return node;
        }

        public void Select(int slot)
        {
            if(ValleyResupply.IsFieldItem(slot))return;
            if(slot is >=6 and <=15 or >=ValleyEagle.FirstField and <=ValleyEagle.LastField){
                if(Selected==slot)return;
                if(flagSelected&&!flagCase.Holstered){pending=slot;return;}
                PrepareEagle();
                eagle.Hide();
                eagle=slot>=ValleyEagle.FirstField?(fieldKit[slot]??=new ValleyEagle(owner,rig,model:slot)):slot==15?m30:slot==14?m1897:slot==13?m1887:slot==12?spas:slot==11?uzi:slot==10?mac:slot==9?m9:slot==8?revolver:slot==7?glock:desert;
                Cancel();flagCase.HideImmediately();flagSelected=false;pending=-1;
                draw=aim=kick=0;
                Current.root.gameObject.SetActive(false);
                RifleServiceHand=null;RifleDoorPad=null;RifleServiceWeight=RifleRearGripWeight=0;
                eagleSelected=true;
                return;
            }
            if(eagleSelected&&slot is 1 or 2 or 3 or 5){
                if(slot<=3&&launchers[slot-1].onGround)return;
                eagle.Hide();eagleSelected=false;camera.fieldOfView=hipFov;
            }
            if(slot==5)
            {
                if(flagSelected){pending=-1;return;}
                Cancel();
                // Let the outgoing prop finish its normal lowering curve.
                if(draw>.01f){pending=launchers.Length;return;}
                pending=-1;draw=0;aim=0;
                RifleServiceHand=null;RifleDoorPad=null;RifleServiceWeight=RifleRearGripWeight=0;
                Current.root.gameObject.SetActive(false);
                flagSelected=true;
                return;
            }
            if(slot<1 || slot>launchers.Length) return;
            if(launchers[slot-1].onGround) {Message("PICK UP THE "+launchers[slot-1].model.kind.ToUpperInvariant()+" FIRST"); return;}
            if(flagSelected){pending=slot-1;return;}
            if(slot-1==selected && pending<0) return;
            Cancel();
            pending=slot-1;
            sound.Cue(selected==Rifle ? "rifle-stow" : "stow");
        }

        public void Cancel()
        {
            aiming=queueReload=cycle=testing=warm=false;
            action=null;
            retryElapsed=0;
            retryPending=false;
            leftInFrame=0;
            incoming=outgoing=null;
            closingFrom=null;
            CastSwing=0;
            boostCharge=0;
            sound.StopLauncherMotors();
        }

        public bool Take(ValleyFixture item)
        {
            if(item.equipmentSlot<=0 || item.equipmentSlot>launchers.Length) return false;
            var gear=launchers[item.equipmentSlot-1];
            if(gear.onGround!=item.gameObject) return false;
            Object.Destroy(gear.onGround);
            gear.onGround=null;
            Select(item.equipmentSlot);
            return true;
        }

        public bool Toss(Vector3 velocity)
            => DropLauncher(ClearCastPoint(HandleNearPlayer()+camera.transform.forward*CastSwing*.21f),
                Current.root.rotation,velocity,true);

        internal Vector3 ClearCastPoint(Vector3 requested)
        {
            var from=camera.transform.position;
            var path=requested-from;
            if(Physics.SphereCast(from,.046f,path.normalized,out var hit,path.magnitude,owner.interactionMask,QueryTriggerInteraction.Ignore))
                return from+path.normalized*Mathf.Max(.07f,hit.distance-.065f);
            return requested;
        }

        Vector3 HandleNearPlayer()
        {
            var head=camera.transform;
            return head.position+head.forward*.45f-head.up*.29f+head.right*.15f;
        }

        bool DropLauncher(Vector3 at,Quaternion rotation,Vector3 velocity,bool tossing)
        {
            if(!CanAct || !Visible) return false;
            var gear=Current;
            Cancel();
            var copy=Object.Instantiate(gear.root.gameObject);
            copy.name=gear.model.kind+" on the ground";
            var droppedTool=copy.transform;
            droppedTool.SetPositionAndRotation(at,rotation);
            droppedTool.localScale=Vector3.one*ViewScale;
            var bounds=LocalBounds(droppedTool);
            if(!tossing)
            {
                var lowest=float.PositiveInfinity;
                foreach(var visual in copy.GetComponentsInChildren<MeshRenderer>())
                    lowest=Mathf.Min(lowest,visual.bounds.min.y);
                droppedTool.position+=Vector3.up*(at.y-lowest+.018f);
            }
            var shell=copy.AddComponent<BoxCollider>();
            shell.center=bounds.center;
            shell.size=bounds.size;
            var fixture=copy.AddComponent<ValleyFixture>();
            fixture.kind="equipment";
            fixture.equipmentSlot=Selected;
            gear.onGround=copy;
            if(tossing)
            {
                Physics.IgnoreCollision(player,shell);
                var body=copy.AddComponent<Rigidbody>();
                body.mass=.68f;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                body.linearVelocity=velocity;
                body.angularVelocity=camera.transform.right*3.3f;
            }
            return true;
        }

        public void RecoverLaunchers()
        {
            foreach(var gear in launchers)
            {
                if(gear.onGround) Object.Destroy(gear.onGround);
                gear.onGround=null;
            }
        }

        internal int SupplyLoadout(){
            int changed=0;
            foreach(int id in owner.gadgets){
                if(id==4||ValleyResupply.IsFieldItem(id))continue;
                if(id==5){
                    int before=flagCase.Reserve;flagCase.Replenish();
                    if(flagCase.Reserve>before)changed++;
                }else if(id>=6){
                    var gun=id switch{6=>desert,7=>glock,8=>revolver,9=>m9,10=>mac,11=>uzi,12=>spas,13=>m1887,14=>m1897,15=>m30,>=ValleyEagle.FirstField and <=ValleyEagle.LastField=>fieldKit[id],_=>null};
                    if(gun==null)continue;
                    if(gun.kit!=null){if(gun.kit.Supply())changed++;gun.ammo=gun.kit.stock;continue;}
                    if(gun.M30){if(gun.SupplyMixed())changed++;continue;}
                    int add=Mathf.Min(gun.Capacity,gun.Capacity*5-gun.reserve);
                    if(add>0){gun.reserve+=add;changed++;}
                }else if(id>=1){
                    var g=launchers[id-1];
                    if(g.onGround)continue;
                    if(id==1){
                        if(g.reserve>=30)continue;
                        g.reserve=Mathf.Min(30,g.reserve+6);
                    }else{
                        if(g.spares.Count>=(id==2?6:4))continue;
                        g.spares.Add(new Cartridge(g.model.capacity,true));
                    }
                    changed++;
                }
            }
            return changed;
        }

        public void Replenish()
        {
            if(eagleSelected&&eagle.kit!=null){eagle.kit.Supply();eagle.ammo=eagle.kit.stock;return;}
            if(eagleSelected&&eagle.M30){eagle.SupplyDrill();return;}
            if(eagleSelected){eagle.reserve+=2*eagle.Capacity;return;}
            if(flagSelected){flagCase.Replenish();return;}
            if(selected==Rifle) Current.reserve+=12;
            else for(int i=0;i<2;i++) Current.spares.Add(new Cartridge(Capacity,true));
        }

        public void Reload()
        {
            if(eagleSelected){eagle.Reload();return;}
            if(flagSelected){flagCase.Reload();return;}
            if(!CanAct || action!=null) return;
            if(cycle) {queueReload=true; return;}
            if(selected==Rifle)
            {
                if(Ammo>=Capacity) return;
                if(Current.reserve==0) {Message("NO SPARE MINICARS"); return;}
                emptyRifle=Ammo==0;
                StartMotion("open");
                return;
            }
            if(Current.spares.Count==0) {Message("NO SPARE CARTRIDGES"); return;}
            incoming=Current.spares[0];
            outgoing=Current.loaded;
            StartMotion((Ammo>0 ? "stow" : "discard")+(incoming.sealedCap ? "Sealed" : "Open"));
        }

        public void Inspect()
        {
            if(CanAct && !Busy && !Current.loaded.removed) StartMotion("inspect");
        }

        public void ToggleMotor()
        {
            if(eagleSelected)return;
            if(!flagSelected&&selected==Pistol && CanAct && action==null)
            {
                cycle=false;
                StartMotion(power ? "powerOff" : "powerOn");
            }
        }

        const float RetryDuration=.34f;
        internal bool? ReviewInsertionRetry {get;set;}
        float retryAt, retryElapsed;
        bool retryPending;

        internal float RetryOffset => Mathf.Sin(Mathf.PI*Mathf.Clamp01(retryElapsed/RetryDuration));

        void StartMotion(string name)
        {
            aiming=false;
            actionTime=0;
            action=Current.model.Motion(name);
            retryElapsed=retryAt=0;
            retryPending=false;
            foreach(var mark in action.marks)
            {
                if(mark.sound!="mount" && mark.sound!="load") continue;
                retryPending=ReviewInsertionRetry ?? (UnityEngine.Random.value<.25f);
                retryAt=Mathf.Max(0,mark.time-(selected==Rifle?.065f:.12f));
                break;
            }
            if(name=="gather") rifleBatch=Mathf.Min(1,Mathf.Min(Capacity-Ammo,Current.reserve));
        }

        void CloseRifle(bool aimAfter,bool early)
        {
            aimAfterClose=aimAfter;
            if(early) waitForRelease=true;
            if(Action=="close") return;
            if(early)
            {
                closingFrom=new Pose[ShellPose+Current.shell.Length];
                for(int i=0;i<closingFrom.Length;i++) closingFrom[i]=action.At(actionTime,i);
            }
            StartMotion("close");
        }

        void AdvanceMotion(float dt)
        {
            var previous=actionTime;
            if(retryPending && previous+dt>=retryAt)
            {
                retryElapsed+=dt-Mathf.Max(0,retryAt-previous);
                if(retryElapsed<RetryDuration)
                {
                    actionTime=retryAt;
                    foreach(var mark in action.marks)
                        if(mark.time>previous && mark.time<=actionTime) RunMark(mark.sound);
                    return;
                }
                dt=Mathf.Max(0,retryAt-previous)+retryElapsed-RetryDuration;
                retryElapsed=0;
                retryPending=false;
            }
            actionTime=Mathf.Min(action.duration,actionTime+dt);
            foreach(var mark in action.marks)
                if(mark.time>previous && mark.time<=actionTime) RunMark(mark.sound);
            if(actionTime<action.duration) return;
            if(RifleLoading)
            {
                var clip=Action;
                if(clip=="open") StartMotion("gather");
                else if(Ammo>=Capacity || Current.reserve==0) CloseRifle(false,false);
                else if(clip=="gather" || rifleBatch>0)
                    StartMotion((emptyRifle && Ammo<2 ? "belt" : "insert")+Ammo);
                else StartMotion("gather");
                return;
            }
            aiming=Action=="close" && aimAfterClose;
            action=null;
            incoming=outgoing=null;
            testing=aimAfterClose=false;
            closingFrom=null;
        }

        void RunMark(string mark)
        {
            var cue=mark;
            switch(mark)
            {
                case "power": power=!power; if(power) jammed=false; break;
                case "motor-start": testing=true; cue="power"; break;
                case "motor-stop": testing=false; cue="power"; break;
                case "release": if(selected==Smg) cue="smg-latch"; break;
                case "discard":
                    if(!outgoing.removed)
                    {
                        DropPart(Current.magazine,new Vector3(-.81f,.56f,1.02f));
                        outgoing.removed=true;
                        dropped++;
                    }
                    cue="throw";
                    break;
                case "cap":
                    incoming.sealedCap=false;
                    DropPart(Current.cap,new Vector3(-.38f,.28f,.36f));
                    break;
                case "mount":
                    Current.spares.RemoveAt(0);
                    if(outgoing.Count>0) Current.spares.Add(outgoing);
                    Current.loaded=incoming;
                    jammed=false;
                    cue="seat";
                    break;
                case "load":
                    Current.loaded.cars.Add(RifleOrder[Current.nextCar++%6]);
                    Current.reserve--;
                    rifleBatch--;
                    cue="seat";
                    break;
            }
            sound.Cue(selected==Rifle ? "rifle-"+cue : cue);
            if(owner.exposure&&cue=="seat")sound.GritLayer(owner.exposure.GunFinish);
        }

        internal void StowImmediately(){DoorRetention=false;Cancel();eagle?.Hide();if(eagleSelected)camera.fieldOfView=hipFov;flagCase.HideImmediately();draw=0;carryBlend=oneHandBlend=0;movementOneHand=false;Render(0,false,0);}

        public void Advance(float dt,bool show,bool triggerDown,bool triggerHeld,bool aimDown,float lookX,float lookY,float stride)
        {
            // Fit the authored pose in camera space before the current frame's ground solve.
            CrawlPivot=Quaternion.identity;
            clock+=dt;
            if(eagleSelected){
                eagle.Advance(dt,show,triggerDown||(eagle.Automatic&&triggerHeld&&eagle.ammo>0),aimDown,stride,triggerHeld);
                camera.fieldOfView=Mathf.Lerp(hipFov,eagle.Scoped?23:44,eagle.aim);
                return;
            }
            if(flagSelected)
            {
                flagCase.Advance(dt,show&&pending<0,triggerDown,aimDown,stride);
                camera.fieldOfView=Mathf.Lerp(hipFov,48,flagCase.Aim);
                if(pending<0||!flagCase.Holstered)return;
                if(pending>=6){
                    int slot=pending;pending=-1;flagSelected=false;
                    Select(slot);return;
                }
                selected=pending;pending=-1;flagSelected=false;
            }
            show=show && OwnsSelection;
            if(show&&!triggerDown&&Current.loaded.cars.Count>0){
                int next=Current.loaded.cars[0];
                if(next>=0&&next<6)PrepareShot(next,selected==Smg);
            }
            if(!triggerHeld && !triggerDown) waitForRelease=false;
            if(!show && (Busy || aiming) && pending<0) Cancel();
            draw=Mathf.MoveTowards(draw,show && pending<0 ? 1 : 0,dt*(pending>=0 ? 6.5f : 5.5f));
            if(pending>=0 && draw<=.01f)
            {
                Current.root.gameObject.SetActive(false);
                if(pending==launchers.Length){
                    pending=-1;draw=aim=kick=0;flagSelected=true;
                    RifleServiceHand=null;RifleDoorPad=null;RifleServiceWeight=RifleRearGripWeight=0;
                    return;
                }
                selected=pending;
                pending=-1;
                kick=0;
                sound.Cue(selected==Rifle ? "rifle-draw" : "draw");
            }
            if(show && CanAct)
            {
                if((RifleLoading || Action=="close") && (aimDown || triggerDown)) CloseRifle(aimDown,true);
                else if(action==null && aimDown) aiming=!aiming;
            }

            if(action!=null) AdvanceMotion(dt*owner.StrokeSpeed(actionTime/Mathf.Max(.01f,action.duration)));
            if(!cycle && action==null && show && CanAct && !waitForRelease && (triggerDown || triggerHeld || warm))
            {
                if((selected!=Pistol || !jammed) && (Ammo>0 || triggerDown))
                {
                    cycle=true;
                    cycleStart=warm || !power && selected==Pistol || Ammo==0 ? 0 : StartTime[selected];
                    cycleTime=warm ? leftInFrame : 0;
                }
                warm=false;
            }

            var jam=selected==Pistol && !power && Ammo>0;
            var duration=FeedTime[selected]*(jam ? .28f : 1);
            if(cycle) cycleTime+=dt;
            var progress=cycle ? Mathf.Clamp01((cycleTime-cycleStart)/duration) : 0;
            aim=Mathf.Lerp(aim,aiming && show && action==null ? 1 : 0,1-Mathf.Exp(-15*dt));
            camera.fieldOfView=Mathf.Lerp(hipFov,selected==Rifle ? 43 : 48,aim);
            press=Mathf.MoveTowards(press,cycle ? 1 : 0,dt*16);
            kick*=Mathf.Exp(-dt*18);
            lowerPhase=Mathf.MoveTowards(lowerPhase,owner.Prone?1:0,dt/.32f);
            gaitWeight=Mathf.MoveTowards(gaitWeight,Mathf.Clamp01(owner.LauncherTravelSpeed/1.65f),dt*4.8f);
            swayX=Mathf.Lerp(swayX,Mathf.Clamp(lookX,-.085f,.085f),1-Mathf.Exp(-dt*13));
            swayY=Mathf.Lerp(swayY,Mathf.Clamp(lookY,-.07f,.07f),1-Mathf.Exp(-dt*13));
            var drift=new Vector2(Mathf.Sin(clock*2.31f)*.0015f-swayX*.019f,
                Mathf.Sin(clock*2.68f+.7f)*.0019f+Mathf.Sin(stride)*.00045f+swayY*.022f);
            reticleOffset=Vector2.Lerp(reticleOffset,Vector2.ClampMagnitude(drift,.0035f)*(1-aim*.81f),1-Mathf.Exp(-dt*23));
            var viewRay=camera.ViewportPointToRay(new Vector3(.5f+reticleOffset.x,.5f+reticleOffset.y,0));
            sightRay=new Ray(camera.transform.position,viewRay.direction);

            var whine=cycle && !jam && Ammo>0;
            var charge=whine ? cycleStart>0 ? Mathf.SmoothStep(.04f,.92f,cycleTime/cycleStart)+.08f*progress : .91f+.09f*progress : 0;
            boostCharge=whine ? Mathf.Clamp01(charge) : Mathf.MoveTowards(boostCharge,0,dt*7.5f);
            var loadingBelt=Action.StartsWith("belt",StringComparison.Ordinal) && actionTime>.185f && actionTime<.337f;
            var feeding=cycle && cycleTime>=cycleStart;
            var feeder=testing && selected==Smg ? "motor-smg-test" :
                testing || loadingBelt || feeding ? "motor-"+Current.model.kind : null;
            sound.LauncherMotors(feeder,testing || loadingBelt ? .43f : jam ? .67f : .59f,boostCharge,BoosterPitch[selected],dt);
            Current.boosterAngle=(Current.boosterAngle+dt*(620+boostCharge*3800)*boostCharge)%360;
            UpdateCarry(dt,show);
            Render(progress,jam,stride);
            if(cycle && progress>=1)
            {
                cycle=false;
                leftInFrame=Mathf.Max(0,cycleTime-cycleStart-duration);
                if(jam)
                {
                    jammed=true;
                    sound.Cue("jam");
                }
                else if(Ammo>0)
                {
                    int car=Current.loaded.cars[0];
                    Current.loaded.cars.RemoveAt(0);
                    if(car>=0)
                    {
                        Launch(car);
                        kick=selected==Pistol ? 1 : selected==Rifle ? .45f : .25f;
                    }
                    Current.belt+=Slot;
                    Current.railCar.gameObject.SetActive(false);
                    warm=Ammo>0 && (triggerHeld || car<0);
                }
                if(Ammo==0) Message(Reserve>0 ? "R  RELOAD" : selected==Smg?"OUT OF MARBLES":"OUT OF MINICARS");
                if(queueReload) {queueReload=false; Reload();}
            }
        }

        float carryBlend, oneHandBlend;
        bool movementOneHand;
        bool preferTwoHandRun=true, pistolOneHand;
        internal void ToggleCarryStyle()
        {
            if(selected==Pistol)pistolOneHand=!pistolOneHand;
            else preferTwoHandRun=!preferTwoHandRun;
        }
        internal string CarryStyle => selected==Pistol?(pistolOneHand?"ONE HAND":"TWO HANDS"):(preferTwoHandRun?"TWO-HAND RUN":"ONE-HAND RUN");

        void UpdateCarry(float dt,bool show)
        {
            var speed=owner.LauncherTravelSpeed;
            var eligible=show && action==null && !cycle && owner.LauncherStanceAllowed && Mathf.Abs(CastSwing)<.005f;
            var freeAim=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.78f,aim));
            var carry=eligible?freeAim*(1-Mathf.SmoothStep(0,1,clearancePose.water*2.5f))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.65f,speed)):0;
            var running=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.2f,4.15f,speed));
            var free=selected==Pistol?carry:preferTwoHandRun?0:carry*running;
            carryBlend=Mathf.Lerp(carryBlend,carry,1-Mathf.Exp(-dt*11));
            oneHandBlend=Mathf.Lerp(oneHandBlend,free,1-Mathf.Exp(-dt*11));
            movementOneHand=eligible && (oneHandBlend>.55f || selected==Pistol && pistolOneHand);
        }

        bool RifleLoading => selected==Rifle && (Action is "open" or "gather" ||
            Action.StartsWith("insert",StringComparison.Ordinal) || Action.StartsWith("belt",StringComparison.Ordinal));

        Pose Frame(int channel,float progress,bool jam)
        {
            var gear=Current;
            var idle=Pose.Mix(gear.hip.At(0,channel),gear.sight.At(0,channel),aim);
            if(action!=null)
            {
                var target=action.At(actionTime,channel);
                return closingFrom!=null ? Pose.Mix(closingFrom[channel],target,Mathf.SmoothStep(0,1,actionTime/.22f)) : target;
            }
            if(channel<ShellPose || press<=.001f) return idle;
            var motion=gear.model.Motion(jam ? "jam" : "fire");
            return Pose.Mix(idle,motion.At(progress,channel),press);
        }

        void Render(float progress,bool jam,float stride)
        {
            var gear=Current;
            if(draw<=.025f)
            {
                gear.root.gameObject.SetActive(false);
                SupportHand=null;
                return;
            }
            var root=Frame(RootPose,progress,jam);
            var away=1-draw;
            var quiet=action!=null ? .12f : Mathf.Lerp(1,.29f,aim);
            // Use the same Blender paths as the character, easing the motion to rest.
            var breath=ValleyGait.At(3,clock/4.1f);
            var walk=Vector3.Lerp(ValleyGait.At(0,stride/(Mathf.PI*2)),ValleyGait.At(1,stride/(Mathf.PI*2)),
                Mathf.InverseLerp(2,5,owner.LauncherTravelSpeed));
            float lowerBlend=ValleyGait.CarryLowering(lowerPhase);
            walk=Vector3.Lerp(walk,ValleyGait.At(2,stride/(Mathf.PI*2))*.32f,lowerBlend);
            var drift=Vector3.Lerp(new Vector3(breath.x*.0025f,breath.z*.004f,breath.y*.002f),
                new Vector3(walk.y*.014f,walk.z*.012f,walk.x*.006f),gaitWeight);
            drift*=SchoolRules.Current.weaponMotion;
            drift.x+=.0012f*Mathf.Sin(clock*1.18f)*quiet*(1-gaitWeight)*SchoolRules.Current.weaponMotion;
            var shift=new Vector3(-swayX*quiet+away*.12f,
                swayY*quiet-kick*.024f-away*.74f,-kick*.084f-away*.04f)+drift*quiet;
            var retry=action!=null?RetryOffset:0;
            float tapTime=action!=null&&incoming!=null
                ? selected==Pistol?MarkTime("mount")+.17f:MarkTime("tap")
                : float.PositiveInfinity;
            float tap=float.IsPositiveInfinity(tapTime)?0:
                Mathf.Sin(Mathf.PI*Mathf.InverseLerp(tapTime-.035f,tapTime+.115f,actionTime));
            float doorImpulse=Action is "open" or "close"
                ? Mathf.Sin(Mathf.PI*Mathf.InverseLerp(0,.14f,actionTime-MarkTime(Action=="open"?"release":"latch")))
                    *(Action=="open"?1:-1)
                : 0;
            shift+=new Vector3(selected==Pistol?tap*.018f:0,selected==Smg?tap*.020f:0,.022f*doorImpulse);
            shift+=new Vector3(CastSwing*.084f+retry*.010f,CastSwing*.12f-retry*.012f,CastSwing*.23f-retry*.018f);
            shift.z-=gear.model.shoulderRoom*Mathf.Lerp(1,.37f,aim);
            shift.x-=gear.model.shoulderRoom*.58f*(1-aim)*(action==null ? 1 : .26f);
            // Fit the long toy housings to the first-person arm rig, including
            // the authored contacts and all cartridge parts under this root.
            float viewScale=ValleyNajinAssets.Available?(selected==Smg?.665f:selected==Rifle?.735f:1):1;
            var carry=ValleyGait.Carry(stride/(2*Mathf.PI))*gaitWeight*quiet*(1-aim)*(1-away)*Mathf.Lerp(1,.32f,lowerBlend);
            new Pose(root.at+shift,root.turn*Quaternion.Euler(carry)*Quaternion.Euler(-kick*4.6f+away*13-CastSwing*29,
                swayX*18*quiet+CastSwing*12-retry*4+3*doorImpulse,CastSwing*17+retry*5),viewScale).Apply(gear.root);
            if(ValleyNajinAssets.Available&&action==null&&Mathf.Abs(CastSwing)<.005f){
                var hipGrip=selected switch
                {
                    Rifle => new Vector3(.268f,-.10f,.41f),
                    Pistol => new Vector3(.235f,-.17f,.35f),
                    _ => new Vector3(.27f,-.103f,.39f)
                };
                var sightGrip=selected switch
                {
                    Rifle => new Vector3(.13f,-.086f,.29f),
                    Pistol => new Vector3(.025f,-.125f,.26f),
                    _ => new Vector3(.13f,-.12f,.29f)
                };
                var framing=Mathf.SmoothStep(0,1,aim);
                var desired=Vector3.Lerp(hipGrip,sightGrip,framing)+shift*.35f;
                desired.y-=framing*(selected==Pistol?.009f:.016f);
                if(DoorRetention)desired+=new Vector3(.035f,-.055f,.025f);
                gear.root.position+=camera.transform.TransformPoint(desired)-MoldedGrip(gear,gear.model.grip,1).Point;
            }
            if(action==null && Mathf.Abs(CastSwing)<.005f)
            {
                if(ValleyNajinAssets.Available && owner.LauncherStanceAllowed && !cycle)
                {
                    var lower=selected==Rifle?(1-carryBlend)*(1-Mathf.SmoothStep(0,1,aim)):0;
                    var pitch=selected==Pistol?18*carryBlend:-24*oneHandBlend+14*(carryBlend-oneHandBlend);
                    float sprint=Mathf.InverseLerp(2.75f,4.65f,owner.LauncherTravelSpeed)*carryBlend*(1-aim);
                    var load=ValleyGait.Loaded(stride/(2*Mathf.PI));
                    var grip=MoldedGrip(gear,gear.model.grip,1).Point;
                    gear.root.RotateAround(grip,camera.transform.forward,-sprint*(9+load.z*.45f));
                    gear.root.position+=camera.transform.TransformVector(new Vector3(
                        -.12f-load.z*.003f,-.138f-Mathf.Clamp(load.x*.85f,-.032f,.032f),.04f+load.z*.002f)*sprint);
                    grip=MoldedGrip(gear,gear.model.grip,1).Point;
                    gear.root.RotateAround(grip,camera.transform.right,pitch+lower*10);
                    gear.root.RotateAround(grip,camera.transform.up,-lower*11);
                    gear.root.position+=camera.transform.TransformVector(new Vector3(
                        .035f*lower+.028f*carryBlend,-.025f*lower+(selected==Pistol?-.075f*carryBlend:-.045f*oneHandBlend),.025f*lower));
                }
                // Keep the authored hip orientation at rest. Converge the rail
                // smoothly as the sights rise, or while a launch cycle is active.
                float sightWeight=cycle?1:Mathf.SmoothStep(0,1,aim);
                SetRailPresentation(gear,sightWeight);
                FitForegrip(gear,sightWeight);
                AlignSight(gear,Mathf.SmoothStep(0,1,aim));
                if(ValleyNajinAssets.Available&&!cycle&&!DoorRetention&&!owner.Swimming){
                    float rush=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.8f,4.7f,owner.LauncherTravelSpeed));
                    float effort=Mathf.Max(rush,selected==Pistol?0:carryBlend*(1-oneHandBlend))*(1-aim)*draw;
                    var beat=ValleyGait.Loaded(stride/(2*Mathf.PI));
                    var palmAt=MoldedGrip(gear,gear.model.grip,1).Point;
                    var guard=ValleyGait.Guard(stride/(2*Mathf.PI));
                    float across=selected==Pistol?0:effort*(1-oneHandBlend);
                    gear.root.RotateAround(palmAt,owner.transform.up,guard.x*across);
                    gear.root.RotateAround(palmAt,owner.transform.right,effort*Mathf.Lerp(4,9,rush));
                    var rest=owner.transform.TransformPoint(new Vector3(.135f-.005f*beat.z,ValleyNajin.ChildScale*(1.078f-beat.x*rush+.036f*(1-rush)),.324f-.043f*(1-rush)+.003f*beat.z));
                    gear.root.position+=(rest-palmAt)*effort-owner.transform.forward*(guard.y*across);
                    ReadTrack(gear);
                }
            }
            else ReadTrack(gear);
            if(owner.Bicycle){
                // Place the physical grip in the left shoulder's reach before reading the feed and magazine targets.
                var grip=MoldedGrip(gear,gear.model.grip,-1).Point;
                var eye=camera.transform;
                var local=eye.InverseTransformPoint(grip);
                var target=new Vector3(action==null?-.185f:-.115f,Mathf.Clamp(local.y,-.25f,-.115f),
                    Mathf.Clamp(local.z,.295f,.44f));
                gear.root.position+=eye.TransformVector(target-local)*Mathf.SmoothStep(0,1,draw);
                ReadTrack(gear);
            }
            var palm=Frame(SupportPose,progress,jam);

            for(int i=0;i<gear.shell.Length;i++)
            {
                var frame=Frame(ShellPose+i,progress,jam);
                if(selected==Pistol && i==3 && action==null && !power)
                    frame=new Pose(new Vector3(-.026f,frame.at.y,frame.at.z),frame.turn);
                if(selected==Pistol && i==2)
                    frame=new Pose(frame.at,Quaternion.AngleAxis(-gear.boosterAngle,Vector3.right));
                if(selected==Pistol && i==4 && action==null)
                {
                    var feed=jammed ? .28f : jam ? progress*.28f : progress;
                    frame=new Pose(frame.at,PistolRoller(gear,feed));
                }
                frame.Apply(gear.shell[i]);
            }
            var showing=incoming!=null && Action!="" && actionTime>=PocketTime() ? incoming : gear.loaded;
            if(showing.removed) gear.magazine.gameObject.SetActive(false);
            else
            {
                Frame(CartridgePose,progress,jam).Apply(gear.magazine);
                gear.magazine.localPosition+=new Vector3(-.026f,-.067f,-.026f)*retry;
                gear.magazine.localRotation*=Quaternion.Euler(8*retry,0,-13*retry);
            }
            if(gear.cap) Frame(CapPose,progress,jam).Apply(gear.cap);
            RifleServiceHand=null;
            RifleDoorPad=null;
            RifleServiceWeight=RifleRearGripWeight=0;
            // During inspection the detached prop follows the authored animation.
            // Once detached, each prop can stay within its own wrist reach.
            if(selected==Smg && Action=="inspect")
            {
                var prop=gear.magazine;
                var eye=camera.transform;
                float view=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.68f,
                    Mathf.Min(actionTime,action.duration-actionTime)));
                var center=new Vector3(0,-.51f,0);
                var anchor=Vector3.Lerp(prop.TransformPoint(center),eye.TransformPoint(new Vector3(-.018f,.029f,.32f)),view);
                prop.rotation=Quaternion.Slerp(prop.rotation,eye.rotation*Quaternion.Euler(0,0,78)*Quaternion.Euler(0,-90,0),view);
                prop.position+=anchor-prop.TransformPoint(center);
                for(int pass=0;pass<8;pass++)
                {
                    var wristOffset=owner.hands.WeaponRight.GripReachCorrection(camera.transform,MainHand);
                    var leftOffset=SupportContact(gear,palm) is ValleyHandContact left && left.Anchored
                        ? owner.hands.WeaponLeft.GripReachCorrection(eye,left) : Vector3.zero;
                    if(Mathf.Max(wristOffset.sqrMagnitude,leftOffset.sqrMagnitude)<.000001f)break;
                    var step=Vector3.ClampMagnitude(wristOffset,.06f);
                    gear.root.position+=step;
                    prop.position+=view*(Vector3.ClampMagnitude(leftOffset,.06f)-step);
                }
            }
            SupportHand=SupportContact(gear,palm);
            if(selected==Pistol && tap>.001f)
            {
                var side=gear.root.TransformPoint(new Vector3(-.065f,.015f,.10f));
                var slap=new ValleyHandContact(side,Quaternion.LookRotation(gear.root.up,gear.root.right),tap,false);
                var hand=SupportHand.GetValueOrDefault(slap);
                SupportHand=new ValleyHandContact(Vector3.Lerp(hand.Point,slap.Point,tap),
                    Quaternion.Slerp(hand.Rotation,slap.Rotation,tap),Mathf.Max(hand.Weight,tap),false);
                if(tap>.5f)PistolCartridgeGrip=0;
            }
            if(selected==Rifle)
            {
                RenderRifle(gear);
                if(RifleLoading || Action=="close") PoseRifleService(gear,palm);
            }
            else RenderCartridge(gear,showing,progress,jam);
            RenderTrackCar(gear,showing,progress,jam);
        }

        static ValleyHandContact MoldedGrip(Launcher gear,float[] local,float side,Vector3? indexPad=null,float lateral=0)
        {
            var root=gear.root;
            var anchor=ValleyGearAssets.Point(local);
            if(side<0&&local==gear.model.grip)anchor.x=-Mathf.Abs(anchor.x);
            return new ValleyHandContact(root.TransformPoint(anchor+Vector3.right*lateral),
                Quaternion.LookRotation(root.forward-root.up*.13f-root.right*side*.16f,
                    -root.right*side+root.up*.055f),1,true,indexPad);
        }

        void FitForegrip(Launcher gear,float sightWeight)
        {
            bool support=gear.model.supportGrip?.Length==3 && !movementOneHand && !DoorRetention;
            if(!support && !ValleyNajinAssets.Available)return;
            for(int i=0;i<(ValleyNajinAssets.Available?10:2);i++)
            {
                var shift=support?owner.hands.WeaponLeft.GripReachCorrection(camera.transform,
                    MoldedGrip(gear,gear.model.supportGrip,-1)):Vector3.zero;
                if(ValleyNajinAssets.Available)
                {
                    var main=owner.hands.WeaponRight.GripReachCorrection(camera.transform,MoldedGrip(gear,gear.model.grip,1));
                    if(main.sqrMagnitude>shift.sqrMagnitude)shift=main;
                }
                if(shift.sqrMagnitude<.000001f) break;
                gear.root.position+=Vector3.ClampMagnitude(shift,.085f);
                SetRailPresentation(gear,sightWeight);
            }
        }

        Vector3 pistolCartridgeHold;
        internal float PistolCartridgeGrip { get; private set; }

        ValleyHandContact? PistolCartridgeContact(Launcher gear,ValleyHandContact authored)
        {
            if(!gear.magazine.gameObject.activeSelf)return null;
            bool returning=actionTime>=PocketTime();
            float release=action.name.StartsWith("stow",StringComparison.Ordinal)?1.07f:.85f;
            float seat=action.name.EndsWith("Sealed",StringComparison.Ordinal)?2.55f:2.22f;
            PistolCartridgeGrip=returning
                ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.23f,1.39f,actionTime))
                    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(seat,seat+.16f,actionTime)))
                : Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.36f,actionTime))
                    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(release-.06f,release,actionTime)));
            var magazine=gear.magazine;
            float capShift=returning&&seat>2.3f?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.98f,2.22f,actionTime)):0;
            pistolCartridgeHold=new Vector3(-.077f,.009f,Mathf.Lerp(.014f,.102f,capShift));
            if(PistolCartridgeGrip<=.001f)return authored.Weight>.015f?authored:null;
            var palm=magazine.TransformPoint(pistolCartridgeHold);
            var rotation=Quaternion.LookRotation(magazine.up,magazine.right);
            return new ValleyHandContact(Vector3.Lerp(authored.Point,palm,PistolCartridgeGrip),
                Quaternion.Slerp(authored.Rotation,rotation,PistolCartridgeGrip),
                Mathf.Max(authored.Weight,PistolCartridgeGrip),PistolCartridgeGrip>.98f);
        }

        ValleyHandContact? SupportContact(Launcher gear,Pose palm)
        {
            PistolCartridgeGrip=0;
            var model=gear.model;
            var ready=model.supportGrip?.Length==3;
            var grip=ready ? MoldedGrip(gear,model.supportGrip,-1) : default;
            if(action==null) return ready && !movementOneHand && !DoorRetention ? grip : null;
            var root=gear.root;
            // The authored left-hand contact follows the cartridge or its latch
            // while it is moving. Blend back into the stationary foregrip at the ends.
            var authored=new ValleyHandContact(root.TransformPoint(palm.at),
                root.rotation*palm.turn*Quaternion.LookRotation(Vector3.right,Vector3.down),palm.scale,false);
            if(selected==Smg && Action=="inspect")
            {
                var prop=gear.magazine;
                float blend=Mathf.SmoothStep(0,1,Mathf.Min(actionTime,action.duration-actionTime)/.45f);
                var start=ready?grip:authored;
                return new ValleyHandContact(Vector3.Lerp(start.Point,prop.TransformPoint(new Vector3(.015f,-.055f,.076f)),blend),
                    Quaternion.Slerp(start.Rotation,Quaternion.LookRotation(prop.right,-prop.forward),blend),1,true);
            }
            if(selected==Smg && incoming!=null && actionTime>=PocketTime())
            {
                float seat=MarkTime("mount");
                float hold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(PocketTime(),PocketTime()+.18f,actionTime))
                    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(seat,seat+.13f,actionTime)));
                var magazine=gear.magazine;
                return new ValleyHandContact(
                    Vector3.Lerp(authored.Point,magazine.TransformPoint(new Vector3(-.076f,-.12f,.004f)),hold),
                    Quaternion.Slerp(authored.Rotation,Quaternion.LookRotation(magazine.forward,magazine.right),hold),
                    Mathf.Max(authored.Weight,hold),hold>.95f);
            }
            if(selected==Pistol&&(action.name.StartsWith("stow",StringComparison.Ordinal)
                || action.name.StartsWith("discard",StringComparison.Ordinal)))return PistolCartridgeContact(gear,authored);
            var transition=Mathf.SmoothStep(0,1,Mathf.Min(actionTime,action.duration-actionTime)/.19f);
            if(!ready) return palm.scale>.015f ? authored : null;
            if(palm.scale<=.015f) return grip;
            return new ValleyHandContact(Vector3.Lerp(grip.Point,authored.Point,transition),
                Quaternion.Slerp(grip.Rotation,authored.Rotation,transition),1,transition<.50f);
        }

        // Main and support hand solve independently. Refresh all five targets before use.
        readonly Vector3[] mainPads=new Vector3[5],supportPads=new Vector3[5];
        // Use the same rigid transform for palm and pads. The prop and its
        // interaction anchors stay fixed. Release the index when pressing.
        internal ValleyHandContact FitPalm(ValleyHandContact hand,bool support)
        {
            if(!hand.Anchored||flagSelected||eagleSelected)return hand;
            if(support&&!flagSelected){
                float clearance=owner.momentum.LeadClearance*GripWeight;
                if(clearance<=0||selected==Pistol)return hand;
                return new ValleyHandContact(hand.Point-WeaponRoot.right*clearance,
                    hand.Rotation,hand.Weight,true,hand.IndexPad);
            }
            float weight=GripWeight;
            if(weight<=0)return hand;
            ValleyGait.Grip(flagSelected?(support?4:3):selected,out var pivot,out var delta,out var turn,out _);
            if(owner.Bicycle){
                // Mounted main grip is left-handed. Reflect the authored right palm offset and twist.
                delta.x=-delta.x;
                pivot.x=-pivot.x;
                turn=new Quaternion(turn.x,-turn.y,-turn.z,turn.w);
            }
            var basis=WeaponRoot.rotation;
            var centre=WeaponRoot.position+basis*pivot;
            var rotation=basis*turn*Quaternion.Inverse(basis);
            var point=centre+rotation*(hand.Point-centre)+basis*delta;
            return new ValleyHandContact(Vector3.Lerp(hand.Point,point,weight),
                Quaternion.Slerp(hand.Rotation,rotation*hand.Rotation,weight),
                hand.Weight,hand.Anchored,hand.IndexPad);
        }

        // Blender surface sweep in prop space. Offset wrist and fingertip targets together.
        internal Vector3 ServiceOffset(bool support){
            if(eagleSelected||flagSelected||action==null||!WeaponRoot||InspectingMagazine)return Vector3.zero;
            float edge=Mathf.Min(actionTime,action.duration-actionTime);
            float weight=Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/.09f));
            Vector3 correction=selected switch{
                Rifle=>support?new Vector3(-.028f,-.011f,0):new Vector3(.029f,0,.004f),
                Pistol=>support?new Vector3(-.024f,.009f,0):new Vector3(.021f,-.003f,0),
                Smg=>support?new Vector3(-.012f,0,.032f):new Vector3(.019f,0,.018f),
                _=>Vector3.zero
            };
            return WeaponRoot.rotation*correction*weight;
        }
        // Inspection poses already solve the two props against their palm anchors.
        // Blend out the idle grip before lifting the magazine, then restore it on seating.
        bool InspectingMagazine=>selected==Smg&&Action=="inspect";
        float GripWeight
        {
            get
            {
                if(action!=null&&selected!=Smg)return 0;
                float weight=Mathf.SmoothStep(0,1,Draw);
                if(!InspectingMagazine)return weight;
                float edge=Mathf.Min(actionTime,action.duration-actionTime);
                return weight*(1-Mathf.SmoothStep(0,1,edge/.16f));
            }
        }
        internal Vector3[] FingerTargets(bool support)
        {
            if(eagleSelected)return eagle.Pads(support,owner.Bicycle);
            var pads=RawTargets(support);
            if(flagSelected)return pads;
            if(pads!=null&&!LoadingCar){
                var shift=ServiceOffset(support);
                if(shift.sqrMagnitude>0)for(int i=0;i<pads.Length;i++)pads[i]+=shift;
            }
            if(pads==null||LoadingCar||GripWeight<=0)return pads;
            if(support){
                if(!flagSelected&&(selected==Rifle||selected==Smg)){
                    float clearance=owner.momentum.LeadClearance*GripWeight;
                    for(int i=0;i<4;i++)pads[i]-=WeaponRoot.right*(clearance*.45f);
                    // The SMG guard is wider than the thumb's arc at push-off.
                    pads[4]-=WeaponRoot.right*(clearance*(selected==Smg?2.25f:1.35f));
                }
                return pads;
            }
            var root=WeaponRoot;
            ValleyGait.Grip(flagSelected?3:selected,out var pivot,out var delta,out var turn,out var thumb);
            if(owner.Bicycle){
                delta.x=-delta.x;pivot.x=-pivot.x;thumb.x=-thumb.x;
                turn=new Quaternion(turn.x,-turn.y,-turn.z,turn.w);
            }
            var centre=root.position+root.rotation*pivot;
            var rotation=root.rotation*turn*Quaternion.Inverse(root.rotation);
            for(int i=0;i<5;i++){
                var goal=centre+rotation*(pads[i]-centre)+root.rotation*delta;
                if(!flagSelected){
                    if(i==4)goal+=root.rotation*thumb;
                    if(i>0&&i<4)goal=pads[i]-root.forward*.002f;
                    if(i==0){
                        if(selected==Rifle)goal+=root.rotation*new Vector3(0,-.005f,.005f);
                        goal=Vector3.Lerp(goal,pads[i],Mathf.Clamp01(press*4));
                    }
                }
                pads[i]=Vector3.Lerp(pads[i],goal,GripWeight);
            }
            return pads;
        }

        Vector3[] RawTargets(bool support)
        {
            if(flagSelected)return support?flagCase.FeedPads():flagCase.GripPads();
            var gear=Current;var root=gear.root;
            if(support&&selected==Pistol&&PistolCartridgeGrip>.001f)
            {
                var points=supportPads;
                for(int i=0;i<4;i++)
                    points[i]=gear.magazine.TransformPoint(new Vector3(-.061f-i*.002f,.072f,pistolCartridgeHold.z+.028f-i*.020f));
                float cap=MarkTime("cap");
                float pry=float.IsPositiveInfinity(cap)?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap-.30f,cap,actionTime))
                    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap,cap+.19f,actionTime)));
                float seat=MarkTime("mount");
                float slide=actionTime>=PocketTime()?Mathf.SmoothStep(0,1,Mathf.InverseLerp(seat-.33f,seat-.10f,actionTime)):0;
                var thumb=Vector3.Lerp(new Vector3(-.058f,-.048f,pistolCartridgeHold.z+.047f),
                    new Vector3(-.083f,-.010f,pistolCartridgeHold.z+.026f),slide);
                if(gear.cap)
                    thumb=Vector3.Lerp(thumb,gear.magazine.InverseTransformPoint(gear.cap.position),pry*.75f);
                points[4]=gear.magazine.TransformPoint(thumb);
                return points;
            }
            if(support&&selected==Smg&&action!=null&&incoming!=null&&actionTime>=PocketTime())
            {
                float seat=MarkTime("mount");
                bool holding=actionTime<PocketTime()+.18f || actionTime<seat+.08f;
                if(!holding)return null;
                var magazine=gear.magazine;
                var padsOnTube=supportPads;
                for(int i=0;i<4;i++)
                    padsOnTube[i]=magazine.TransformPoint(new Vector3(.020f,-.063f-i*.025f,.045f));
                float cap=MarkTime("cap");
                var thumb=magazine.TransformPoint(new Vector3(-.046f,-.039f,-.029f));
                if(gear.cap&&!float.IsPositiveInfinity(cap))
                {
                    float pry=Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap-.29f,cap,actionTime))
                        *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap,cap+.13f,actionTime)));
                    thumb=Vector3.Lerp(thumb,gear.cap.position,pry*.76f);
                }
                padsOnTube[4]=thumb;
                return padsOnTube;
            }
            if(!support&&LoadingCar)
            {
                var car=LoadingCar;
                mainPads[0]=car.TransformPoint(new Vector3(.0172f,.011f,.018f));
                mainPads[1]=car.TransformPoint(new Vector3(.014f,.004f,-.009f));
                mainPads[2]=car.TransformPoint(new Vector3(.013f,.001f,.019f));
                mainPads[3]=car.TransformPoint(new Vector3(.015f,.001f,.028f));
                mainPads[4]=car.TransformPoint(new Vector3(-.0172f,.016f,.005f));
                return mainPads;
            }
            if(support&&(!SupportHand.HasValue||!SupportHand.Value.Anchored||gear.model.supportGrip?.Length!=3))return null;
            // The handles are tapered boxes in the toy meshes. Use their own
            // front face and pitch, so the four pads follow the molded surface.
            var (center, half, pitch)=selected switch
            {
                Smg when support => (new Vector3(0,-.241f,.594f),new Vector3(.043f,.20f,.049f),0f),
                Smg => (new Vector3(0,-.177f,-.0644f),new Vector3(.042f,.165f,.0435f),8.54f),
                Rifle when support && RifleRearGripWeight<.5f => (new Vector3(0,-.150f,.556f),new Vector3(.0405f,.1055f,.046f),2f),
                _ => (new Vector3(0,-.151f,-.057f),new Vector3(.042f,.0915f,.0455f),9.74f)
            };
            var rotation=Quaternion.Euler(pitch,0,0);
            float side=(support?-1:1)*(owner.Bicycle?-1:1);
            float row=selected==Pistol?.023f:.026f;
            // Convert the finger-pad envelope back to model space after view scaling.
            float gap=Mathf.Lerp(.002f,(selected==Pistol?.0085f:.007f)/Mathf.Max(.1f,Mathf.Abs(root.lossyScale.x)),
                action==null?draw:0);
            var pads=support?supportPads:mainPads;
            var fit=action==null?owner.momentum.GripCorrection:Vector3.zero;
            for(int i=0;i<4;i++)
            {
                float height=(selected==Smg&&support?.097f:.043f)-i*row;
                float across=-side*Mathf.Lerp(.012f,.031f,i/3f);
                if(support&&selected==Smg){
                    // Keep the ring finger on the broad part of the grip and
                    // taper the little finger back toward the palm.
                    across=-side*(i==0?.012f:i==1?-.003f:i==2?-.015f:.024f);
                    height-=i==1?.009f:i*.013f;
                }else if(selected==Smg&&i>=2){
                    height-=i==2?.013f:.022f;
                    across=-side*(i==2?.029f:.035f);
                }
                if(selected==Rifle&&action==null){
                    // Fan the pads down the grip, preserving the face depth.
                    height-=draw*(support?i*.006f:Mathf.Max(0,i-1)*.009f);
                }
                if(support&&selected==Rifle&&RifleRearGripWeight<.5f){
                    across+=i==3?.018f:.005f;
                    if(action==null)across+=owner.momentum.SupportOffset+(i==3?fit.x:0);
                }
                if(!support&&selected==Pistol&&i==2)across+=fit.z*draw;
                // Follow the face of the molded grip. Spread along the surface,
                // keeping the original stand-off and the trigger contact.
                if(action==null&&i>0){
                    float down=selected==Smg?(support?.002f:.0025f):
                        selected==Rifle&&support?.003f:.0018f;
                    height-=draw*down*i;
                    if(selected==Rifle&&support&&RifleRearGripWeight<.5f)
                        across+=draw*(i==3?.007f:i==2?.005f:0);
                    if(selected==Smg&&!support&&i==3)across+=side*.004f*draw;
                }
                // During the initial pitch the palm rotates across the front lip.
                float extra=support&&selected==Smg?Mathf.SmoothStep(0,1,owner.momentum.pose.x/3)*(i==1?.086f:.036f):0;
                pads[i]=root.TransformPoint(center+rotation*new Vector3(across,height,half.z+gap+extra));
            }
            if(!support){
                pads[0]=MainHand.IndexPad ?? pads[0];
                // The pad centre must sit outside the display mesh, even when scaled.
                if(action==null&&press<.01f){
                    var clearance=selected==Rifle?.018f:selected==Smg?.009f:.007f;
                    pads[0]+=root.right*(side*clearance*draw);
                }
            }
            pads[4]=root.TransformPoint(center+rotation*new Vector3(-side*(half.x+gap+(selected==Rifle?.003f:0)),.060f,-.019f));
            if(support&&selected==Rifle&&RifleRearGripWeight<.5f)pads[4]=root.TransformPoint(new Vector3(.009f,-.130f,.494f));
            if(support&&selected==Smg)pads[4]+=root.right*.006f+root.TransformVector(Vector3.forward*fit.y);
            return pads;
        }

        float PocketTime()=>MarkTime("pocket");

        float MarkTime(string sound)
        {
            foreach(var mark in action.marks) if(mark.sound==sound) return mark.time;
            return float.PositiveInfinity;
        }

        internal struct ObstaclePose {
            RaycastHit[] hits;
            public float wall,water;
            float wallRate,waterRate;
            public void Step(ValleyPlayer player,Transform actor,Vector3 chest,Vector3 tip,float dt,bool active){
                if(dt<=0)return;
                float block=0,lift=0;
                if(active&&player&&player.world){
                    hits??=new RaycastHit[14];
                    var map=player.world.Map;
                    if(map.RiverAbove(actor.position+Vector3.up*.08f))
                        lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.075f,.63f,map.WaterLevel(actor.position)-actor.position.y));
                    var axis=Vector3.ProjectOnPlane(actor.forward,Vector3.up).normalized;
                    float length=Mathf.Clamp(Vector3.Dot(tip-chest,axis),.32f,1.14f);
                    var start=chest-axis*.06f;
                    int count=Physics.SphereCastNonAlloc(start,.049f,axis,hits,length+.19f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<count;i++){
                        var hit=hits[i];
                        if(hit.transform.IsChildOf(actor)||Vector3.Dot(hit.normal,axis)>-.32f||hit.normal.y>.63f)continue;
                        block=Mathf.Max(block,Mathf.SmoothStep(0,1,Mathf.InverseLerp(length+.18f,.21f,hit.distance)));
                    }
                }
                wall=Mathf.SmoothDamp(wall,block,ref wallRate,block>wall?.065f:.154f,12,dt);
                water=Mathf.SmoothDamp(water,lift,ref waterRate,.182f,7,dt);
            }
        }
        internal ObstaclePose clearancePose;
        float priorBearing,loadSpeed,disturbance,groundLift,groundVelocity,oldHeight;
        bool bearingValid,wasTouching;
        Vector2 inertial,loadVelocity;
        internal float CarDeflection {get;private set;}
        internal float ContactLift=>groundLift;
        internal Quaternion CrawlPivot {get;private set;}=Quaternion.identity;
        internal void SettleLoad(float dt){
            CrawlPivot=Quaternion.identity;CarDeflection=0;
            if(!Visible||dt<=0||owner.Car||owner.Bicycle||owner.Swimming){
                clearancePose=default;
                bearingValid=wasTouching=false;
                groundLift=groundVelocity=disturbance=0;
                inertial=loadVelocity=Vector2.zero;
                return;
            }
            float bearing=owner.transform.eulerAngles.y,velocity=owner.LauncherTravelSpeed;
            float turn=bearingValid?Mathf.Clamp(Mathf.DeltaAngle(priorBearing,bearing)/dt,-440,440):0;
            float accel=bearingValid?Mathf.Clamp((velocity-loadSpeed)/dt,-10,10):0;
            bearingValid=true;priorBearing=bearing;loadSpeed=velocity;
            float pace=Mathf.Clamp01(velocity/4.8f);
            float stroke=owner.CrawlCycle*Mathf.PI*2;
            float crawl=owner.Prone&&!Busy?owner.CrawlCamera*(1-Aim):0;
            float penetration=0;
            var muzzle=flagSelected?flagCase.Muzzle:eagleSelected?eagle.Muzzle:trackExit;
            var anchor=MainHand.Point;
            var chest=owner.transform.position+Vector3.up*Mathf.Clamp(anchor.y-owner.transform.position.y,.18f,1.12f);
            clearancePose.Step(owner,owner.transform,chest,muzzle,dt,!Busy);
            float block=clearancePose.wall,high=clearancePose.water*(1-block);
            float ready=Busy?0:Mathf.Clamp01(1-Aim*.72f);
            float pitch=block*(owner.Prone?19:49)-high*24*ready;
            var q=Quaternion.AngleAxis(pitch,owner.transform.right);
            var carry=Vector3.up*(high*.119f*ready-block*(owner.Prone?0:.023f))
                      -owner.transform.forward*(block*.077f+high*.026f);
            if(Busy){q=Quaternion.identity;carry=Vector3.zero;}
            if(Selected==2&&!flagSelected)carry-=owner.transform.right*(.064f*crawl);
            // The camera can look down past the planted weapon. Pivot its entire
            // contact frame about the eye instead of driving the wrists into the ground.
            if(crawl>0&&owner.LookElevation>0){
                var eye=owner.view.transform.position;
                var stop=CrawlPivot=Quaternion.AngleAxis(-owner.LookElevation*crawl,owner.transform.right);
                carry+=stop*(anchor-eye)-(anchor-eye);
                q=stop*q;
            }
            var tipPoint=anchor+carry+q*(muzzle-anchor);
            Vector3 pivot=WeaponRoot.position;
            if(crawl>0){
                var palm=anchor+carry;
                var tip=tipPoint;
                for(int i=0;i<3;i++){
                    var at=Vector3.Lerp(palm,tip,i*.5f);
                    if(!owner.CrawlGround(at,out var ground,out var up))continue;
                    float clearance=Vector3.Dot(at-ground,up)-(i==0?.067f:i==1?.054f:.029f);
                    penetration=Mathf.Max(penetration,-clearance);
                }
            }
            float pressure=Mathf.Clamp01(penetration*56)*crawl;
            float knock=wasTouching?Mathf.Clamp01(Mathf.Abs(oldHeight-penetration)*80):1;
            oldHeight=penetration;wasTouching=pressure>0;
            disturbance=Mathf.Max(disturbance*Mathf.Exp(-dt*17),knock*pressure);
            groundLift=Mathf.SmoothDamp(groundLift,Mathf.Min(.085f,penetration)*crawl,ref groundVelocity,.035f,3,dt);
            if(crawl>0||!Busy&&(block>.0001f||high>.0001f)){
                // Offset the assembled prop before the hands sample their grips.
                var shift=owner.transform.right*(.008f*Mathf.Sin(stroke)*crawl)
                    +owner.transform.forward*(.013f*Mathf.Cos(stroke)*crawl)
                    +Vector3.up*(groundLift+.004f*disturbance+.0017f*pressure*Mathf.Sin(31*stroke)+.004f*crawl*Mathf.Sin(2*stroke));
                shift+=carry;
                Vector3 MoveContact(Vector3 point)=>anchor+q*(point-anchor)+shift;
                WeaponRoot.SetPositionAndRotation(MoveContact(pivot),q*WeaponRoot.rotation);
                if(!eagleSelected&&!flagSelected)ReadTrack(Current);
                if(!eagleSelected&&!flagSelected&&supportHand is ValleyHandContact h)
                    supportHand=new ValleyHandContact(MoveContact(h.Point),q*h.Rotation,h.Weight,h.Anchored,h.IndexPad.HasValue?MoveContact(h.IndexPad.Value):null);
            }
            if(eagleSelected||flagSelected||selected==Smg)return;
            var gear=Current;
            float step=owner.Prone?stroke:clock*(9.2f+pace*2.2f);
            Vector2 load=new Vector2(-turn/340f+.36f*pace*Mathf.Sin(step),-accel*.074f+.45f*pace*Mathf.Cos(step*2));
            inertial=Vector2.SmoothDamp(inertial,Vector2.ClampMagnitude(load,1),ref loadVelocity,.069f,20,dt);
            for(int i=0;i<gear.slots.Length;i++){
                var car=gear.slots[i];
                if(!car.gameObject.activeInHierarchy&&(selected!=Rifle||i>=gear.loaded.cars.Count))continue;
                // RenderCartridge and RenderRifle restore the authored slot every frame.
                // Keep the feed mouth locked when the next car is already entering the rail.
                float slack=i==0&&cycle?0:Mathf.Lerp(.64f,1,(i*7%11)/10f);
                float bounce=Mathf.Max(0,Mathf.Sin(step*2-i*.37f))*pace;
                float rise=Mathf.Clamp01(.54f*bounce+.4f*inertial.magnitude+.61f*disturbance);
                var local=new Vector3(.0013f*inertial.x,.0019f*rise,.00066f*inertial.y)*slack;
                car.position+=car.parent.TransformDirection(local);
                car.localRotation*=Quaternion.Euler(new Vector3(inertial.y*.78f,inertial.x*1.32f,-inertial.x*1.56f)*slack);
                CarDeflection=Mathf.Max(CarDeflection,local.magnitude);
            }
        }

        void RenderRifle(Launcher gear)
        {
            var hatchOpen=gear.shell[1].localPosition.z>.006f;
            for(int i=0;i<gear.slots.Length;i++)
            {
                var node=gear.slots[i];
                node.gameObject.SetActive(hatchOpen && i<gear.loaded.cars.Count);
                if(node.gameObject.activeSelf)
                    Assets.ChangeMesh(node.GetComponent<MeshFilter>(),gear.model.looseCars[gear.loaded.cars[i]]);
                if(i<gear.loaded.cars.Count)new Pose(gear.model.slots,i*Pose.Width).Apply(node);
            }
            var hand=Frame(HandCarPose,0,false);
            if(hand.scale>.001f)
                Assets.ChangeMesh(gear.handCar.GetComponent<MeshFilter>(),Assets.Data.carIds[RifleOrder[gear.nextCar%6]]);
            hand.Apply(gear.handCar);
            gear.handCar.localPosition+=new Vector3(.054f,.029f,-.019f)*RetryOffset;
            gear.handCar.localRotation*=Quaternion.Euler(0,11*RetryOffset,-7*RetryOffset);
            if(Action=="gather"&&LoadingCar)
            {
                float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(PocketTime(),action.duration,actionTime));
                gear.handCar.position=Vector3.Lerp(RiflePocket(),gear.handCar.position,lift);
            }
        }

        Vector3 RiflePocket()=>camera.transform.TransformPoint(new Vector3(.28f,-.49f,.20f));

        void PoseRifleService(Launcher gear,Pose palm)
        {
            float opening=Action=="open"?actionTime:1;
            float afterLatch=Action=="close"?actionTime-MarkTime("latch"):0;
            float returning=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.15f,afterLatch));
            RifleServiceWeight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.33f,opening))*returning;
            RifleRearGripWeight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.15f,opening))
                *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.235f,afterLatch)));

            var root=gear.root;
            var rear=MoldedGrip(gear,gear.model.grip,-1);
            rear=new ValleyHandContact(rear.Point-root.TransformVector(new Vector3(2*gear.model.grip[0],0,0)),rear.Rotation,1,true);
            var front=MoldedGrip(gear,gear.model.supportGrip,-1);
            SupportHand=BlendContact(front,rear,RifleRearGripWeight);

            var point=root.TransformPoint(palm.at);
            var rotation=Quaternion.LookRotation(root.forward+root.up*.10f,-root.right+root.up*.50f);
            if(Action is "open" or "close")
            {
                var pad=root.TransformPoint(new Vector3(.076f,.032f,.234f)+gear.shell[1].localPosition);
                var outside=pad+root.right*.063f+root.up*.049f-root.forward*.035f;
                point=Action=="close"?Vector3.Lerp(point,outside,
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,MarkTime("slide"),actionTime))):outside;
                if(RifleServiceWeight>.98f&&(Action=="open"||actionTime>=MarkTime("slide")))
                    RifleDoorPad=pad;
            }
            else if(Action=="gather" && !LoadingCar)
            {
                var pocket=RiflePocket()+camera.transform.right*.024f+camera.transform.up*.030f;
                var atDoor=root.TransformPoint(new Vector3(.139f,.081f,.199f)+gear.shell[1].localPosition);
                float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,PocketTime(),actionTime));
                point=Vector3.Lerp(atDoor,pocket,reach);
                var pocketRotation=Quaternion.LookRotation(camera.transform.forward-camera.transform.up*.50f,camera.transform.up);
                rotation=Quaternion.Slerp(rotation,pocketRotation,reach);
            }
            else if(LoadingCar)
            {
                var carPalm=LoadingCar.TransformPoint(new Vector3(.025f,.030f,-.047f));
                var carRotation=Quaternion.LookRotation(root.forward-root.right*.24f,root.up);
                if(Action=="gather")
                {
                    float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(PocketTime(),action.duration,actionTime));
                    var view=camera.transform;
                    var pocketRotation=Quaternion.LookRotation(view.forward-view.up*.50f,view.up);
                    carRotation=Quaternion.Slerp(pocketRotation,carRotation,lift);
                }
                point=Vector3.Lerp(point,carPalm,LoadingGrip);
                rotation=Quaternion.Slerp(rotation,carRotation,LoadingGrip);
            }
            RifleServiceHand=BlendContact(MainHand,new ValleyHandContact(point,rotation,1,true),RifleServiceWeight);
        }

        static ValleyHandContact BlendContact(ValleyHandContact from,ValleyHandContact to,float weight)
            =>new ValleyHandContact(Vector3.Lerp(from.Point,to.Point,weight),
                Quaternion.Slerp(from.Rotation,to.Rotation,weight),1,true);

        void RenderCartridge(Launcher gear,Cartridge cart,float progress,bool jam)
        {
            var lift=selected==Smg ? progress : 0;
            if(jammed) progress=.28f;
            else if(jam) progress*=.28f;
            for(int i=0;i<gear.cart.Length;i++)
            {
                var part=new Pose(gear.model.magazine[i].at);
                if(selected==Smg && i==1) part=new Pose(part.at,part.turn*Quaternion.Euler(0,lift*360,0));
                if(selected==Pistol && i>=2 && i<gear.cart.Length-1)
                    part=new Pose(part.at,part.turn*PistolRoller(gear,progress));
                part.Apply(gear.cart[i]);
            }
            for(int i=0;i<gear.slots.Length;i++)
            {
                int color=i<cart.cars.Count ? cart.cars[i] : -1;
                bool rail=i==0 && cycle && !jam && (selected==Smg ? lift>=SmgExit : progress>=PistolExit);
                var node=gear.slots[i];
                node.gameObject.SetActive(color>=0 && !rail);
                if(!node.gameObject.activeSelf) continue;
                Assets.ChangeMesh(node.GetComponent<MeshFilter>(),gear.model.looseCars[color]);
                PoseDisplaySlot(gear,node,i,lift,progress);
            }
        }

        void PoseDisplaySlot(Launcher gear,Transform node,int index,float lift,float progress)
        {
            var part=new Pose(gear.model.slots,index*Pose.Width);
            var offset=selected==Smg ? Vector3.up*lift*ElevatorStep : Vector3.forward*(progress*Slot);
            new Pose(part.at+offset,part.turn,part.scale).Apply(node);
            if(selected!=Smg)return;
            FitGlass(node);
            float pitch=gear.magazine.TransformVector(Vector3.up*ElevatorStep).magnitude;
            float stagger=.5f*Mathf.Sqrt(Mathf.Max(0,.0162f*.0162f-pitch*pitch));
            node.position+=gear.magazine.forward*((index%2==0?1:-1)*stagger);
        }

        internal Transform[] PatrolGlass(Transform visual)
        {
            var slots=new Transform[20];
            for(int i=0;i<slots.Length;i++){
                int id=Assets.Data.marbleIds[i%Assets.Data.marbleIds.Length];
                slots[i]=Assets.NewPart(id,visual,"Patrol marble");
                slots[i].localPosition=new Vector3((i/2-4.5f)*.017f,(i%2-.5f)*.017f,.0102f);
            }
            return slots;
        }

        static void FitGlass(Transform node)
        {
            var scale=node.parent.lossyScale;
            if(Mathf.Min(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z))<.0001f)return;
            node.localScale=new Vector3(1/Mathf.Abs(scale.x),1/Mathf.Abs(scale.y),1/Mathf.Abs(scale.z));
        }

        static Quaternion PistolRoller(Launcher gear,float feed)
            => Quaternion.AngleAxis((gear.belt+feed*Slot)/.0154f*Mathf.Rad2Deg,Vector3.right);

        void RenderTrackCar(Launcher gear,Cartridge cart,float progress,bool jam)
        {
            var enter=selected==Smg ? SmgExit : selected==Rifle ? RifleExit : PistolExit;
            var onRail=cycle && !jam && !jammed && progress>=enter && cart.cars.Count>0 && cart.cars[0]>=0;
            gear.railCar.gameObject.SetActive(onRail);
            if(!onRail) return;
            var travel=Mathf.InverseLerp(enter,1,progress);
            var at=Vector3.Lerp(ValleyGearAssets.Point(gear.model.railStart),ValleyGearAssets.Point(gear.model.muzzle),
                travel*travel);
            Assets.ChangeMesh(gear.railCar.GetComponent<MeshFilter>(),selected==Smg?gear.model.looseCars[cart.cars[0]]:Assets.Data.carIds[cart.cars[0]]);
            var size=selected==Pistol ? Mathf.Lerp(1,gear.model.scale,travel) : gear.model.scale;
            new Pose(at,Quaternion.identity,size).Apply(gear.railCar);
            if(selected==Smg)FitGlass(gear.railCar);
        }

        void ReadTrack(Launcher gear)
        {
            trackStart=gear.root.TransformPoint(ValleyGearAssets.Point(gear.model.railStart));
            trackExit=gear.root.TransformPoint(ValleyGearAssets.Point(gear.model.muzzle));
            trackHeading=(trackExit-trackStart).normalized;
        }

        void SetRailPresentation(Launcher gear,float sightWeight)
        {
            ReadTrack(gear);
            if(ValleyNajinAssets.Available && !cycle && sightWeight<.995f && selected!=Pistol)
            {
                var eye=camera.transform;
                var pivot=MoldedGrip(gear,gear.model.grip,1).Point;
                var tip=eye.InverseTransformPoint(trackExit);
                // Keep the idle silhouette to the right while allowing a
                // running carry to retain its authored pitch.
                var target=eye.TransformPoint(new Vector3(Mathf.Lerp(selected==Rifle?.085f:.078f,tip.x,sightWeight),tip.y,tip.z));
                var from=Vector3.ProjectOnPlane(trackExit-pivot,eye.up);
                var toward=Vector3.ProjectOnPlane(target-pivot,eye.up);
                float turn=Mathf.Clamp(Vector3.SignedAngle(from,toward,eye.up),-37,37);
                gear.root.RotateAround(pivot,eye.up,turn);
            }
            AlignTrack(gear,sightWeight);
        }

        // Rifle: aperture and post. Pistol and SMG: center marks on the raised housing and rail.
        internal Vector3 AimAnchor=>eagleSelected||flagSelected?
            WeaponRoot.position+WeaponRoot.up*.081f:RearSight;
        internal Vector3 RearSight => Current.root.TransformPoint(selected switch
        {
            Rifle => new Vector3(0,.167f,-.098f),
            Pistol => new Vector3(0,.112f,.30f),
            Smg => new Vector3(0,.152f,.334f),
            _ => Vector3.zero
        });
        internal Vector3 FrontSight => Current.root.TransformPoint(selected switch
        {
            Rifle => new Vector3(0,.132f,1.249f),
            Pistol => new Vector3(0,.124f,.505f),
            Smg => new Vector3(0,.152f,1.49f),
            _ => Vector3.forward
        });

        void AlignSight(Launcher gear,float weight)
        {
            if(weight<=.001f)return;
            var rear=RearSight;
            var front=FrontSight;
            var direction=(front-rear).normalized;
            var rotation=Quaternion.LookRotation(sightRay.direction,camera.transform.up)
                *Quaternion.Inverse(Quaternion.LookRotation(direction,gear.root.up));
            var eyeRelief=Mathf.Max(.17f,Vector3.Dot(rear-sightRay.origin,sightRay.direction));
            var targetRear=Vector3.Lerp(rear,sightRay.GetPoint(eyeRelief),weight);
            rotation=Quaternion.Slerp(Quaternion.identity,rotation,weight);
            gear.root.SetPositionAndRotation(targetRear+rotation*(gear.root.position-rear),rotation*gear.root.rotation);
            ReadTrack(gear);
        }

        Vector3 trackFocus;
        void AlignTrack(Launcher gear,float sightWeight)
        {
            ReadTrack(gear);
            nearObstruction=null;
            trackFocus=trackExit+trackHeading*gear.model.reach;
            if(sightWeight<=.001f)return;
            var distance=gear.model.reach;
            var ahead=Vector3.Dot(trackExit-sightRay.origin,sightRay.direction);
            if(Physics.Raycast(sightRay,out var hit,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(hit.distance<=ahead+.11f) nearObstruction=hit;
                else if(hit.distance>ahead+.50f) distance=hit.distance;
            }
            var focus=sightRay.GetPoint(distance);
            if(!owner.Underwater)
            {
                var length=Vector3.Distance(trackExit,focus);
                var drag=gear.model.drag;
                var seconds=Mathf.Min(.58f,(Mathf.Exp(drag*length)-1)/(drag*gear.model.speed));
                focus.y+=.5f*ValleyToyCar.AirGravity*seconds*seconds;
            }
            if(sightWeight>.995f)trackFocus=focus;
            // The muzzle follows the visible track. Rotate about the rear grip so
            // the controls remain planted in the hand while convergence changes.
            var pivot=gear.root.TransformPoint(ValleyGearAssets.Point(gear.model.grip));
            for(int i=0;i<(sightWeight>.995f?3:1);i++)
            {
                var direction=(focus-trackExit).normalized;
                var steer=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(trackHeading,direction),sightWeight);
                gear.root.SetPositionAndRotation(pivot+steer*(gear.root.position-pivot),steer*gear.root.rotation);
                ReadTrack(gear);
            }
        }

        // Fire is requested during Update. Only the avatar knows the final shoulder fit in LateUpdate.
        readonly List<ValleyToyCar> pendingPellets=new List<ValleyToyCar>(12);
        int exitFrame=-1;
        Transform exitAnchor;
        Vector3 exitLocal,originalAxis,focusPoint;
        Projectile_RocketFlagCase pendingRocket;
        internal int ExitSamples;
        internal float LastExitShift,LastExitError;
        internal void TrackExit(Transform anchor,Vector3 origin,Vector3 axis,Vector3 focus,
            ValleyToyCar pellet,Projectile_RocketFlagCase rocket=null){
            if(!owner.FitThirdPersonShot)return;
            if(exitFrame!=Time.frameCount){
                pendingPellets.Clear();
                pendingRocket=null;
                exitFrame=Time.frameCount;
                exitAnchor=anchor;
                exitLocal=anchor.InverseTransformPoint(origin);
                originalAxis=axis.normalized;
                focusPoint=focus;
                LastExitShift=LastExitError=0;
            }
            if(pellet)pendingPellets.Add(pellet);
            if(rocket)pendingRocket=rocket;
        }
        internal void FinishLaunchPose(){
            if(exitFrame!=Time.frameCount||!exitAnchor)return;
            exitFrame=-1;
            var origin=exitAnchor.TransformPoint(exitLocal);
            var delta=focusPoint-origin;
            var turn=Vector3.Dot(delta,originalAxis)>.01f?Quaternion.FromToRotation(originalAxis,delta):Quaternion.identity;
            if(pendingRocket){
                LastExitShift=Vector3.Distance(pendingRocket.NosePoint,origin);
                pendingRocket.SeatAtExit(origin,turn,exitAnchor.lossyScale);
                LastExitError=Vector3.Distance(pendingRocket.NosePoint,origin);
                ExitSamples++;
            }
            foreach(var shot in pendingPellets){
                if(!shot)continue;
                LastExitShift=Mathf.Max(LastExitShift,Vector3.Distance(shot.transform.position,origin));
                if(!shot.SeatAtExit(origin,turn))continue;
                LastExitError=Mathf.Max(LastExitError,Vector3.Distance(shot.transform.position,origin));
                ExitSamples++;
                if(eagleSelected)eagle.AlignRay(origin,turn*originalAxis,shot);
                else{
                    LastMuzzle=trackExit=origin;
                    LastLaunch=LastRailHeading=trackHeading=turn*originalAxis;
                    trackStart=Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.railStart));
                    if(Line(camera.transform.position,trackStart,out var hit)||Line(trackStart,origin,out hit))shot.Obstructed(hit);
                    else if(nearObstruction is RaycastHit wall&&wall.distance<Vector3.Distance(camera.transform.position,origin))shot.Obstructed(wall);
                }
            }
            pendingPellets.Clear();
            pendingRocket=null;
        }

        void Launch(int color)
        {
            var gear=Current;
            LastMuzzle=trackExit;
            LastLaunch=LastRailHeading=trackHeading;
            shots++;owner.shotMotion.Pulse(selected==Smg?.46f:selected==Rifle?.96f:.66f);
            sound.Cue("shot-"+gear.model.kind,.89f);
            var projectile=CreateProjectile(color,trackExit,trackHeading*gear.model.speed,gear.model.drag,
                // The display marble is now in world metres. Preserve the original simulation scale.
                selected==Smg?gear.model.scale*rig.lossyScale.x:gear.railCar.lossyScale.x/gear.root.localScale.x,false,selected==Smg);
            TrackExit(gear.root,trackExit,trackHeading,trackFocus,projectile);
            if(owner.FitThirdPersonShot)return;
            if(Line(camera.transform.position,trackStart,out var hit) || Line(trackStart,trackExit,out hit))
                projectile.Obstructed(hit);
            else if(nearObstruction is RaycastHit obstruction)
                projectile.Obstructed(obstruction);
        }

        internal ValleyToyCar SpawnProjectile(int color,Vector3 at,Vector3 velocity,float drag,float scale,bool opponent)
            =>CreateProjectile(color,at,velocity,drag,scale,opponent,false);
        internal ValleyToyCar SpawnMarble(int color,Vector3 at,Vector3 velocity,float drag,float scale,bool opponent=false)
            =>CreateProjectile(color,at,velocity,drag,scale,opponent,true);
        // Construct an inactive first-use projectile during cooldown, never inside
        // the firing frame. Once launched it follows the normal lifetime rules.
        readonly ValleyToyCar[] prepared=new ValleyToyCar[12];
        int preparedFrame=-1;
        ValleyToyCar MakeShot(int color,bool marble,bool standby)
        {
            var car=Assets.NewPart(marble?Assets.Data.marbleIds[color%Assets.Data.marbleIds.Length]:Assets.Data.carIds[color],
                standby?owner.transform:null,marble?"Launched glass marble":"Launched mini-car",true);
            if(standby)car.gameObject.SetActive(false);
            var shot=car.gameObject.AddComponent<ValleyToyCar>();
            shot.PrepareTrail();
            return shot;
        }
        internal void PrepareShot(int color,bool marble)
        {
            int key=(marble?6:0)+color;
            if(prepared[key]||preparedFrame==Time.frameCount)return;
            preparedFrame=Time.frameCount;
            prepared[key]=MakeShot(color,marble,true);
        }

        ValleyToyCar CreateProjectile(int color,Vector3 at,Vector3 velocity,float drag,float scale,bool opponent,bool marble)
        {
            int key=color>=0&&color<6?(marble?6:0)+color:-1;
            var projectile=key>=0?prepared[key]:null;
            if(projectile){
                prepared[key]=null;
                projectile.transform.SetParent(null,false);
            }else projectile=MakeShot(color,marble,false);
            var car=projectile.transform;
            car.SetPositionAndRotation(at,Quaternion.LookRotation(velocity));
            car.localScale=Vector3.one;
            if(!car.gameObject.activeSelf)car.gameObject.SetActive(true);
            projectile.Begin(owner,velocity,drag,opponent,marble?Assets.Data.marbleRadius*scale:0);
            launched.RemoveAll(item=>!item);
            if(launched.Count>=50) {Object.Destroy(launched[0]); launched.RemoveAt(0);}
            launched.Add(car.gameObject);
            return projectile;
        }

        static bool Line(Vector3 from,Vector3 to,out RaycastHit hit)
        {
            var direction=to-from;
            return Physics.Raycast(from,direction,out hit,direction.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        void DropPart(Transform source,Vector3 velocity)
        {
            if(!source || !source.gameObject.activeInHierarchy) return;
            var copy=Object.Instantiate(source.gameObject);
            copy.transform.SetPositionAndRotation(source.position,source.rotation);
            copy.transform.localScale=source.lossyScale;
            var volume=LocalBounds(copy.transform);
            var collider=copy.AddComponent<BoxCollider>();
            collider.center=volume.center;
            collider.size=volume.size;
            Physics.IgnoreCollision(player,collider);
            var body=copy.AddComponent<Rigidbody>();
            body.mass=.24f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity=camera.transform.TransformDirection(velocity);
            body.angularVelocity=camera.transform.right*4.2f;
            Object.Destroy(copy,PartLifetime);
        }

        static Bounds LocalBounds(Transform root)
        {
            var bounds=new Bounds(Vector3.zero,Vector3.one*.08f);
            foreach(var part in root.GetComponentsInChildren<MeshRenderer>())
            {
                var local=part.localBounds;
                for(int i=0;i<8;i++)
                {
                    var corner=new Vector3((i&1)==0 ? local.min.x : local.max.x,(i&2)==0 ? local.min.y : local.max.y,
                        (i&4)==0 ? local.min.z : local.max.z);
                    bounds.Encapsulate(root.InverseTransformPoint(part.transform.TransformPoint(corner)));
                }
            }
            return bounds;
        }

        public void ClearProjectiles()
        {
            flagCase.ClearProjectiles();
            foreach(var gun in fieldKit)gun?.kit?.Clear();
            for(int i=0;i<prepared.Length;i++){
                if(prepared[i])Object.Destroy(prepared[i].gameObject);
                prepared[i]=null;
            }
            foreach(var item in launched) if(item) {item.SetActive(false); Object.Destroy(item);}
            launched.Clear();
        }

        void Message(string value) {notice=value; noticeUntil=clock+1.7f;}
    }
}
