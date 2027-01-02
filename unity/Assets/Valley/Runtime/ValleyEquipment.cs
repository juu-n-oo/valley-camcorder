using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using System.Linq;
using Pose=ValleyCamcorder.ValleyGearAssets.Pose;

namespace ValleyCamcorder
{
    public sealed partial class ValleyEquipment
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

        sealed class WheelSet {
            static readonly int Rotation=Shader.PropertyToID("_DiecastRoll");
            readonly Renderer skin;
            readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
            float applied;
            internal WheelSet(Transform wagon){skin=wagon.GetComponent<Renderer>();}
            internal void Roll(float radians){
                if(Mathf.Abs(radians-applied)<.003f)return;
                applied=radians;
                skin.GetPropertyBlock(block);
                block.SetVector(Rotation,new Vector4(Mathf.Sin(radians),Mathf.Cos(radians)-1,0,0));
                skin.SetPropertyBlock(block);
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
            public WheelSet[] wheels;
            public WheelSet onRail;
            public float roll,rollRate;
        }

        readonly Launcher[] launchers;
        readonly ValleyFlagCase flagCase;
        internal ValleyFlagCase ReviewFlagCase=>flagCase;
        bool flagSelected,eagleSelected;
        ValleyEagle desert,glock,revolver,m9,mac,uzi,spas,m1887,m1897,m30;
        internal ValleyEagle eagle {get;private set;}
        internal void PrepareEagle(){
            ValleyScanGrip.Prepare();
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
                for(int i=ValleyEagle.FirstField;i<=ValleyEagle.LastField;i++)if(ValleyEagle.IsFieldItem(i))fieldKit[i]??=new ValleyEagle(owner,rig,model:i);
            eagle??=desert;
        }
        internal bool FlagSelected=>flagSelected;
        internal bool FlagSightReady=>flagSelected&&!observing&&
            flagCase.State is ValleyFlagCase.Stage.IdleAimed or ValleyFlagCase.Stage.ADS or ValleyFlagCase.Stage.Fire;
        readonly Camera camera;
        readonly ValleyAudio sound;
        readonly Collider player;
        readonly ValleyPlayer owner;
        readonly Transform rig;
        readonly float hipFov;
        readonly List<GameObject> launched=new();
        int selected=Pistol, pending=-1, shots, dropped, rifleBatch;
        float gaitWeight,lowerPhase;
        float draw, aim, actionTime, cycleTime, cycleStart, leftInFrame, press, clock;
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
        internal ValleyScanGrip FittedGrip(bool support){
            if(!eagleSelected)return null;
            if(!owner.Bicycle){
                var fit=ValleyScanGrip.Find(Selected,support);
                return Selected is >=6 and <=10&&!owner.FitThirdPersonShot?fit?.ViewGrip:fit;
            }
            if(support||!CycleAimAllowed(Selected))return null;
            return ValleyScanGrip.Find(Selected,false)?.LeftGrip;
        }
        ValleyHandContact FirearmGrip(bool support){
            var raw=eagle.Contact(support,owner.Bicycle);
            var fit=FittedGrip(support);
            if(fit==null)return raw;
            var motion=fit.Mirrored?default:eagle.ServiceMotion(Selected,support);
            // Fade the view-only palm displacement on the same timeline as
            // the finger links. The authored service pose stays unchanged.
            var grip=fit.Palm(eagle.GripSpace(support),raw,eagle.RestingHand(support),
                motion.Active?motion.Amount:0);
            return motion.Active?new ValleyHandContact(grip.Point+eagle.root.TransformVector(motion.Shift)*motion.Amount,
                grip.Rotation,grip.Weight,grip.Anchored,grip.IndexPad):grip;
        }
        internal ValleyHandContact MainHand => eagleSelected?FirearmGrip(false):flagSelected?flagCase.Right:MoldedGrip(Current,Current.model.grip,owner.Bicycle?-1:1,
            Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.trigger)-Vector3.forward*(press*.0045f)),
            selected==Pistol&&action==null?owner.momentum.GripCorrection.z*draw:0);
        ValleyHandContact? supportHand;
        internal ValleyHandContact? SupportHand {get=>owner.Prone&&owner.CrawlCamera>.2f&&!Busy&&Aim<.05f&&Selected==2&&!flagSelected&&!eagleSelected?(ValleyHandContact?)null:eagleSelected?eagle.field==30?(ValleyHandContact?)null:FirearmGrip(true):flagSelected?flagCase.Left:supportHand; private set=>supportHand=value;}
        // The projected point belongs to the final weapon pose. A long
        // barrel can see a different side of a corner from the camera.
        internal bool GroundGun=>!flagSelected&&(!eagleSelected||eagle.kit==null)&&
            !owner.Bicycle&&!owner.Car&&!owner.Swimming;
        internal bool FreeBore=>GroundGun&&Aim<.10f;
        internal bool SeatAtPose=>owner.FitThirdPersonShot||GroundGun;
        internal Vector3 HipPoint {get;private set;}
        internal Ray HipLine {get;private set;}
        internal bool HipBlocked {get;private set;}
        bool hipPointReady;
        Vector2 hipOffset;
        internal Vector2 ReticleOffset => owner.Bicycle&&Visible?ProjectThirdPersonAim():
            hipPointReady&&FreeBore?hipOffset:eagleSelected?eagle.SightDrift:flagSelected?reticleOffset:ToyMarker;
        // A rigid rotation about the grip maps one point on the positive
        // exit ray onto the eye target. Keep the authored grip and the bore
        // offset from it intact. Never turn back toward a near obstruction.
        internal static void PointBore(Transform prop,Vector3 grip,Vector3 tip,Vector3 axis,Vector3 focus,float weight){
            if(weight<=0)return;
            Vector3 from=tip-grip,to=focus-grip;
            float along=Vector3.Dot(from,axis);
            float span=to.sqrMagnitude-(from-axis*along).sqrMagnitude;
            if(span<=.0001f||Vector3.Dot(focus-tip,axis)<.08f)return;
            float reach=Mathf.Sqrt(span)-along;
            if(reach<=0)return;
            var delta=Quaternion.FromToRotation(from+axis*reach,to);
            if(weight<1)delta=Quaternion.Slerp(Quaternion.identity,delta,weight);
            prop.SetPositionAndRotation(grip+delta*(prop.position-grip),delta*prop.rotation);
        }
        Vector2 ProjectHip(){
            var origin=CarryEnd;
            var axis=eagleSelected?eagle.BoreForward:(origin-Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.railStart))).normalized;
            if(launchMeasuredFrame==Time.frameCount&&releasedRound){
                origin=MeasuredExit.origin;axis=MeasuredExit.direction;
            }
            HipLine=new Ray(origin,axis);
            float distance=eagleSelected?80:Current.model.reach;
            bool hit=Physics.Raycast(HipLine,out var contact,distance,owner.interactionMask,QueryTriggerInteraction.Ignore);
            // A narrow post can touch the unbraced prop but lie entirely
            // outside the final ray after the grip has moved aside.
            HipBlocked=hit&&doorStop.HasValue&&contact.collider==doorStop.Value.collider;
            HipPoint=hit?contact.point:HipLine.GetPoint(distance);
            if(eagleSelected)eagle.ShowBoreFocus(HipPoint);
            else trackFocus=HipPoint;
            Vector3 point=camera.WorldToViewportPoint(HipPoint);
            if(point.z<=0)return Vector2.zero;
            return new Vector2(point.x-.5f,point.y-.5f);
        }
        internal float ScopePosition=>eagleSelected&&eagle.Scoped&&Visible?eagle.SightAlignment:0;
        internal bool UsingScope=>ScopePosition>.77f;
        internal bool ShowReticle => Visible && !Observing && owner.StrikeWeight<=0 && Aim<.99f && (!eagleSelected||!Busy) && action==null && pending<0;

        internal Vector2 ProjectThirdPersonAim()
        {
            if(!Visible||flagSelected)return Vector2.zero;
            if(FreeBore&&Draw>.93f&&!Observing&&(!Busy||ToyFeeding))return ProjectHip();
            Vector3 point;
            if(eagleSelected)point=eagle.SightPoint;
            else if(owner.Bicycle)point=trackFocus;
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
            motion=default;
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
                gear.belt=gear.boosterAngle=gear.roll=gear.rollRate=0;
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
            AddToyTicks(gear);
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
            if(model.kind!="smg"){
                gear.wheels=Array.ConvertAll(gear.slots,wagon=>new WheelSet(wagon));
                gear.onRail=new WheelSet(gear.railCar);
            }
            gear.root.gameObject.SetActive(false);
            return gear;
        }

        static Transform Child(Transform parent,string name)
        {
            var node=new GameObject(name).transform;
            node.SetParent(parent,false);
            return node;
        }

        internal void WarmSelection(int id)
        {
            if(desert==null)return;
            var piece=id switch{
                6=>desert,7=>glock,8=>revolver,9=>m9,10=>mac,11=>uzi,12=>spas,13=>m1887,
                14=>m1897,15=>m30,_ when ValleyEagle.IsFieldItem(id)=>fieldKit[id],_=>null
            };
            piece?.WarmReceiver();
        }
        public void Select(int slot)
        {
            if(ValleyResupply.IsFieldItem(slot)||owner.Bicycle&&!CycleAllowed(slot))return;
            if(slot is >=6 and <=15||ValleyEagle.IsFieldItem(slot)){
                if(Selected==slot)return;
                if(flagSelected&&!flagCase.Holstered){pending=slot;return;}
                PrepareEagle();
                eagle.Hide();
                eagle=slot>=ValleyEagle.FirstField?(fieldKit[slot]??=new ValleyEagle(owner,rig,model:slot)):slot==15?m30:slot==14?m1897:slot==13?m1887:slot==12?spas:slot==11?uzi:slot==10?mac:slot==9?m9:slot==8?revolver:slot==7?glock:desert;
                eagle.WarmReceiver();
                Cancel();flagCase.HideImmediately();flagSelected=false;pending=-1;
                draw=aim=0;motion=default;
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
            sound.PersonalCue(selected==Rifle ? "rifle-stow" : "stow");
        }

        public void Cancel()
        {
            aiming=queueReload=cycle=testing=warm=finishRifleRound=false;
            if(eagleSelected)eagle?.InterruptService();
            else if(!flagSelected&&action!=null&&selected is Pistol or Smg){
                // A dropped empty stays out until a replacement is fitted.
                // A retained cassette immediately returns to its own socket,
                // even if a switch hides this rig before its next render.
                var toy=Current;
                if(toy.loaded.removed)toy.magazine.gameObject.SetActive(false);
                else toy.hip.At(0,CartridgePose).Apply(toy.magazine);
                if(toy.cap)toy.cap.gameObject.SetActive(false);
                PistolCartridgeGrip=glassGrip=0;
                SupportHand=null;
            }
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
                    var gun=id switch{6=>desert,7=>glock,8=>revolver,9=>m9,10=>mac,11=>uzi,12=>spas,13=>m1887,14=>m1897,15=>m30,_ when ValleyEagle.IsFieldItem(id)=>fieldKit[id],_=>null};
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

        bool finishRifleRound;
        void CloseRifle(bool aimAfter,bool early)
        {
            aimAfterClose=aimAfter;finishRifleRound=false;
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
            if(finishRifleRound&&actionTime>=MarkTime("load")){CloseRifle(false,true);return;}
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
            if(incoming!=null||Action=="close"){
                sound.Touch.Cue(Selected,"Return");
                sound.Touch.Mark(Selected,waitForRelease?ValleyTouchAudio.Event.ServiceInterrupted:ValleyTouchAudio.Event.ReloadComplete);
            }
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
            sound.PersonalCue(selected==Rifle ? "rifle-"+cue : cue);
            sound.Touch.Cue(Selected,cue);
            if(mark is "mount" or "load")sound.Touch.Mark(Selected,ValleyTouchAudio.Event.ReloadCommit);
            if(owner.exposure&&cue=="seat")sound.GritLayer(owner.exposure.GunFinish);
        }

        internal void StowImmediately(){motion=default;observing=false;lookAt=strokeMix=returnPhase=0;DoorRetention=false;Cancel();eagle?.Hide();if(eagleSelected)camera.fieldOfView=hipFov;flagCase.HideImmediately();draw=0;carryBlend=oneHandBlend=0;movementOneHand=false;Render(0,false,0);}

        public void Advance(float dt,bool show,bool triggerDown,bool triggerHeld,bool aimDown,float lookX,float lookY,float stride)
        {
            if(owner&&owner.Teams&&!owner.StrategicView.MayAttack(null)){
                triggerDown=triggerHeld=aimDown=false;
                eagle?.ClearBurst();
                if(owner.StrategicView.Managed&&owner.StrategicView.Rules.mode==BattleKind.Tag)show=false;
            }
            // Fit the authored pose in camera space before the current frame's ground solve.
            CrawlPivot=Quaternion.identity;
            clock+=dt;
            releasedRound=false;
            hipPointReady=false;
            doorStop=null;
            launchMeasuredFrame=-1;
            if(motion.Step(Selected,dt,Aim,lookX,lookY)&&show&&pending<0&&sound)
                sound.Touch.Rebound(Selected);
            if(eagleSelected){
                int rounds=eagle.shots,previous=eagle.ammo;
                bool loading=eagle.reload>0;
                eagle.Advance(dt,show,triggerDown||(eagle.Automatic&&triggerHeld&&eagle.ammo>0),aimDown,stride,triggerHeld);
                releasedRound=eagle.shots!=rounds;
                if(loading&&sound){
                    if(eagle.ammo>previous)sound.Touch.Mark(Selected,ValleyTouchAudio.Event.ReloadCommit);
                    if(eagle.reload<=0){
                        if(show&&!releasedRound)sound.Touch.Cue(Selected,"Return");
                        sound.Touch.Mark(Selected,show&&!eagle.StoppingService?ValleyTouchAudio.Event.ReloadComplete:ValleyTouchAudio.Event.ServiceInterrupted);
                    }
                }
                // Magnification follows the eye, including during scoped service.
                float alignment=eagle.SightAlignment;
                if(eagle.Scoped)alignment=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.97f,alignment));
                camera.fieldOfView=Mathf.Lerp(hipFov,eagle.Scoped?eagle.ScopeFov:44,alignment);
                return;
            }
            if(flagSelected)
            {
                int rounds=flagCase.Shots;
                flagCase.Advance(dt,show&&pending<0,triggerDown,aimDown,stride);
                releasedRound=flagCase.Shots!=rounds;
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
            draw=Mathf.MoveTowards(draw,show && pending<0 ? 1 : 0,dt*(pending>=0 ? 6.5f : 5.5f*(show?owner.PhoneDrawRate:1)));
            if(pending>=0 && draw<=.01f)
            {
                Current.root.gameObject.SetActive(false);
                if(pending==launchers.Length){
                    pending=-1;draw=aim=0;motion=default;flagSelected=true;
                    RifleServiceHand=null;RifleDoorPad=null;RifleServiceWeight=RifleRearGripWeight=0;
                    return;
                }
                selected=pending;
                pending=-1;
                motion=default;
                sound.PersonalCue(selected==Rifle ? "rifle-draw" : "draw");
            }
            if(show && CanAct)
            {
                if(triggerDown&&action==null&&Ammo<=0)sound.Touch.Cue(Selected,"Dry");
                if((RifleLoading || Action=="close") && (aimDown || triggerDown)){
                    float untilSeat=MarkTime("load")-actionTime;
                    if(!aimDown&&triggerDown&&untilSeat>0&&untilSeat<=.165f){
                        finishRifleRound=waitForRelease=true;
                    }else CloseRifle(aimDown,true);
                }
                else if(action==null && aimDown) aiming=!aiming;
            }

            if(action!=null) AdvanceMotion(dt*(RifleLoading||Action=="close"?1.24f:1)*owner.StrokeSpeed(actionTime/Mathf.Max(.01f,action.duration)));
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
            aim=Mathf.Lerp(aim,aiming && show && action==null && owner.StrikeWeight<=0 ? 1 : 0,1-Mathf.Exp(-15*dt));
            camera.fieldOfView=Mathf.Lerp(hipFov,selected==Rifle ? 43 : 48,aim);
            press=Mathf.MoveTowards(press,cycle ? 1 : 0,dt*16);
            lowerPhase=Mathf.MoveTowards(lowerPhase,owner.Prone?1:0,dt/.32f);
            gaitWeight=Mathf.MoveTowards(gaitWeight,Mathf.Clamp01(owner.LauncherTravelSpeed/1.65f),dt*4.8f);
            var drift=new Vector2(motion.Drift.x*.00146f-motion.Lag.x*.0013f,
                motion.Drift.y*.00183f+Mathf.Sin(stride)*.00045f+motion.Lag.y*.0014f);
            reticleOffset=Vector2.Lerp(reticleOffset,Vector2.ClampMagnitude(drift,.0035f)*(1-aim*.21f),1-Mathf.Exp(-dt*23));
            var marker=ToyMarker;
            var viewRay=camera.ViewportPointToRay(new Vector3(.5f+marker.x,.5f+marker.y,0));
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
                    sound.PersonalCue("jam");
                }
                else if(Ammo>0)
                {
                    int car=Current.loaded.cars[0];
                    Current.loaded.cars.RemoveAt(0);
                    if(car>=0)
                    {
                        Launch(car);
                        releasedRound=true;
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
            var eligible=show && action==null && (!cycle||GroundGun) && owner.LauncherStanceAllowed && Mathf.Abs(CastSwing)<.005f;
            var freeAim=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.78f,aim));
            var carry=eligible?freeAim*(1-Mathf.SmoothStep(0,1,clearancePose.water*2.5f))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.65f,speed)):0;
            var running=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.2f,4.15f,speed));
            var free=selected==Pistol?(pistolOneHand?carry:carry*running):preferTwoHandRun?0:carry*running;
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

        // The green cassette runs sideways. The glass tube runs down.
        // Both are already keyed in the game art. Confine the final stroke,
        // including the occasional retry, to that prop's own entry direction.
        Pose CartridgeFrame(Launcher gear,Pose source,float retry){
            if(action==null||selected==Rifle)return source;
            bool inspect=Action=="inspect";
            if(!inspect&&incoming==null)return source;
            var seated=gear.hip.At(0,CartridgePose);
            float release=MarkTime("release"),lockAt=MarkTime(inspect?"seat":"mount");
            if(actionTime<=release||actionTime>=lockAt)return seated;
            float near=Mathf.Min(actionTime-release,lockAt-actionTime);
            float align=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.205f,.28f,near));
            if(align<=0&&retry<=0)return source;
            var axis=selected==Pistol?Vector3.left:Vector3.down;
            var gap=Mathf.Max(0,Vector3.Dot(source.at-seated.at,axis));
            // The 30 Hz clip samples straddle the audio mark. Ease the
            // last fraction of travel to zero there instead of snapping the
            // residual on the exact seat or release tick.
            gap*=Mathf.SmoothStep(0,1,Mathf.Clamp01(near/.040f));
            var registered=seated.at+axis*(gap+retry*(selected==Pistol?.047f:.071f));
            return new Pose(Vector3.Lerp(source.at,registered,align),
                Quaternion.Slerp(source.turn,seated.turn,align),source.scale);
        }

        int readyToy=-1;
        bool readyThird;
        Vector3 readyPalm;
        Quaternion readyTurn;
        float readyTime;
        void ServiceEntry(Launcher gear){
            // Save each view's own idle frame before the body pass. Carry
            // palm, receiver and cassette together at both clip ends. A
            // momentary obstruction during a hand-off must not discard
            // that frame: the live wall solve still follows this one.
            if(selected==Rifle||!GroundGun||owner.Prone||
               observing||aim>.10f||draw<.99f||DoorRetention||Mathf.Abs(CastSwing)>.005f){
                readyToy=-1;
                return;
            }
            var eye=camera.transform;
            var grip=MoldedGrip(gear,gear.model.grip,1).Point;
            if(action==null){
                readyToy=cycle?-1:selected;
                readyThird=owner.FitThirdPersonShot;
                readyPalm=eye.InverseTransformPoint(grip);
                readyTurn=Quaternion.Inverse(eye.rotation)*gear.root.rotation;
                readyTime=clock;
                return;
            }
            if(selected!=readyToy||readyThird!=owner.FitThirdPersonShot||clock-readyTime>.25f){readyToy=-1;return;}
            readyTime=clock;
            float edge=Mathf.Min(actionTime,action.duration-actionTime);
            if(edge>=.146f)return;
            float w=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/.146f));
            var toward=eye.rotation*readyTurn*Quaternion.Inverse(gear.root.rotation);
            var delta=Quaternion.Slerp(Quaternion.identity,toward,w);
            var point=Vector3.Lerp(grip,eye.TransformPoint(readyPalm),w);
            gear.root.SetPositionAndRotation(point+delta*(gear.root.position-grip),delta*gear.root.rotation);
            ReadTrack(gear);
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
            var shift=new Vector3(away*.12f,-away*.74f,-away*.04f)+drift*quiet;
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
            new Pose(root.at+shift,root.turn*Quaternion.Euler(carry)*Quaternion.Euler(away*13-CastSwing*29,
                CastSwing*12-retry*4+3*doorImpulse,CastSwing*17+retry*5),viewScale).Apply(gear.root);
            if(ValleyNajinAssets.Available&&action==null&&Mathf.Abs(CastSwing)<.005f){
                var hipGrip=selected switch
                {
                    Rifle => new Vector3(.268f,-.10f,.41f),
                    Pistol => new Vector3(.235f,-.17f,.35f),
                    _ => new Vector3(.27f,-.103f,.39f)
                };
                // Leave room on the right for the trigger hand, also in 4:3.
                // Move the whole toy before reach, sight and cover fitting.
                if(GroundGun&&!owner.FitThirdPersonShot&&!owner.Prone&&!DoorRetention){
                    hipGrip=selected switch
                    {
                        Rifle => new Vector3(.164f,-.090f,.405f),
                        Pistol => new Vector3(.116f,-.139f,.349f),
                        _ => new Vector3(.192f,-.092f,.425f)
                    };
                    hipGrip.x*=Mathf.Clamp(camera.aspect*.75f,.84f,1.14f);
                }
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
                if(ValleyNajinAssets.Available && owner.LauncherStanceAllowed && (!cycle||GroundGun))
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
                // The visible rail must already face the hip marker at rest.
                // Starting a launch must not snap it toward a second heading.
                var restTurn=gear.root.rotation;
                if(!owner.Bicycle&&!DoorRetention){
                    // Fit both sights and the live launch rail after recoil.
                    // The feed cannot introduce a separate projectile heading.
                    motion.Pose(gear.root,rig.localScale.x,draw,aim,GunBrace,false);
                }
                var wrist=gear.root.rotation*Quaternion.Inverse(restTurn);
                // The feed moves the car, not the rail into an ADS pose.
                float sightWeight=cycle&&!GroundGun?1:Mathf.SmoothStep(0,1,aim);
                SetRailPresentation(gear,sightWeight);
                FitForegrip(gear,sightWeight);
                AlignSight(gear,Mathf.SmoothStep(0,1,aim));
                if(ValleyNajinAssets.Available&&(!cycle||GroundGun)&&!DoorRetention&&!owner.Swimming){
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
                // Use the final carry location, so the player stepping or
                // squeezing the trigger cannot redirect a launch in flight.
                if(GroundGun&&!DoorRetention&&draw>.8f&&aim<.72f&&Mathf.Abs(CastSwing)<.005f){
                    float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.8f,.99f,draw))*
                        (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.72f,aim)));
                    Vector3 heading=wrist*sightRay.direction;
                    float range=gear.model.reach;
                    if(Physics.Raycast(sightRay.origin,heading,out var target,range,owner.interactionMask,QueryTriggerInteraction.Ignore)){
                        float ahead=Vector3.Dot(trackExit-sightRay.origin,heading);
                        if(target.distance>ahead+.25f)range=target.distance;
                    }
                    var hand=gear.root.TransformPoint(ValleyGearAssets.Point(gear.model.grip));
                    PointBore(gear.root,hand,trackExit,trackHeading,sightRay.origin+heading*range,weight);
                    ReadTrack(gear);
                }
            }
            else ReadTrack(gear);
            ServiceEntry(gear);
            if(owner.Bicycle){
                // Place the physical grip in the left shoulder's reach before reading the feed and magazine targets.
                var grip=MoldedGrip(gear,gear.model.grip,-1).Point;
                float pose=Mathf.SmoothStep(0,1,draw);
                if(action==null){
                    var riding=CycleHeading*Quaternion.Euler(motion.Rotation*.68f+motion.SwayAngles*.33f);
                    var turn=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(trackHeading,riding*Vector3.forward),pose);
                    gear.root.position=grip+turn*(gear.root.position-grip);
                    gear.root.rotation=turn*gear.root.rotation;
                }
                gear.root.position+=(CycleReach(action!=null)-grip)*pose;
                ReadTrack(gear);
                sightRay=new Ray(trackExit,trackHeading);
                nearObstruction=null;
                trackFocus=sightRay.GetPoint(gear.model.reach);
                float nearest=gear.model.reach;
                int count=Physics.RaycastNonAlloc(sightRay,carryHits,nearest,owner.interactionMask,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++){
                    var hit=carryHits[i];
                    if(hit.distance>=nearest||hit.transform.IsChildOf(owner.transform)||hit.transform.IsChildOf(owner.Bicycle.transform))continue;
                    trackFocus=hit.point;nearest=hit.distance;
                }
            }
            if(owner.ScoutArmed){
                owner.Car.FoldPassengerGrip(gear.root,this,camera.transform,sightRay.direction,draw,
                    action==null?aim:0,selected!=Pistol);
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
                CartridgeFrame(gear,Frame(CartridgePose,progress,jam),retry).Apply(gear.magazine);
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
                // The camera presentation must fit BETWEEN detachment and
                // return. The old full-clip envelope pulled the glass clear
                // before the release sound and left it tilted after seating.
                float free=Mathf.Min(actionTime-MarkTime("release"),MarkTime("seat")-actionTime);
                float view=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.80f,free));
                // Leave the socket in model space. A no-op write through
                // world space can move this small part by a tenth of a mm
                // at the far end of the map, even when the blend is zero.
                if(view>0){
                    var center=new Vector3(0,-.51f,0);
                    var anchor=Vector3.Lerp(prop.TransformPoint(center),eye.TransformPoint(new Vector3(-.018f,.029f,.32f)),view);
                    prop.rotation=Quaternion.Slerp(prop.rotation,eye.rotation*Quaternion.Euler(0,0,78)*Quaternion.Euler(0,-90,0),view);
                    prop.position+=anchor-prop.TransformPoint(center);
                    ClearGlassLip(gear);
                }
                for(int pass=0;pass<8;pass++)
                {
                    var wristOffset=owner.hands.WeaponRight.GripReachCorrection(camera.transform,MainHand);
                    var leftOffset=SupportContact(gear,palm) is ValleyHandContact left && left.Anchored
                        ? owner.hands.WeaponLeft.GripReachCorrection(eye,left) : Vector3.zero;
                    if(Mathf.Max(wristOffset.sqrMagnitude,leftOffset.sqrMagnitude)<.000001f)break;
                    var step=Vector3.ClampMagnitude(wristOffset,.06f);
                    gear.root.position+=step;
                    if(view>0){
                        prop.position+=view*(Vector3.ClampMagnitude(leftOffset,.06f)-step);
                        ClearGlassLip(gear);
                    }
                }
            }
            SupportHand=SupportContact(gear,palm,poseHand:true);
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

        // Project the circular lip of toy 3 onto the socket axis before
        // rolling the loose tube toward the player. The glass radius is
        // 0.104 in the original Blender coordinates, before the hand scale.
        static void ClearGlassLip(Launcher gear){
            var tube=gear.magazine;
            var at=tube.localPosition;
            var delta=at-gear.hip.At(0,CartridgePose).at;
            float radial=Mathf.Sqrt(delta.x*delta.x+delta.z*delta.z);
            if(radial>=.232f)return;
            var up=tube.localRotation*Vector3.up;
            float clearance=.056f+.104f*Mathf.Sqrt(Mathf.Max(0,1-up.y*up.y));
            if(delta.y<=-clearance)return;
            // Keep room for the complete rim while the two circles overlap.
            // Restore full freedom once the tube has swung sideways.
            float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.232f,.124f,radial));
            at.y-=(delta.y+clearance)*w;
            tube.localPosition=at;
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

        // The short green body has no separate handle entry in Equipment.
        // Rest the off hand under its fixed lower ledge, never on the sliding
        // carrier. These contacts belong to the same model as the wrist.
        internal bool PistolBrace=>selected==Pistol&&GroundGun&&!eagleSelected&&
            action==null&&!pistolOneHand&&!movementOneHand&&!DoorRetention&&
            !owner.Prone&&!observing&&Mathf.Abs(CastSwing)<.005f;
        // The lower face is y=-.0705. Support it from below instead of
        // bending all four distal links up through the far lip at x=.0745.
        // Only the thumb wraps the near wall of this fixed piece.
        static readonly Vector3[] LedgePads={
            new(.063f,-.073f,.260f),new(.068f,-.07325f,.209f),
            new(.068f,-.07275f,.161f),new(.064f,-.07275f,.119f),
            new(-.092f,-.055f,.239f)
        };
        static readonly Quaternion LedgeTurn=Quaternion.LookRotation(new Vector3(.81f,.104f,.58f),Vector3.up);
        static ValleyHandContact LedgeContact(Transform shell)=>
            new(shell.TransformPoint(-.086f,-.086f,.144f),shell.rotation*LedgeTurn,1,true);

        // The two small front handles are 23–24 mm wide after the prop's
        // presentation scale. Aim the pads around the far side, not at the
        // front face, and leave the rear face for the opposing thumb.
        static readonly Vector3[] FrontPadsMm={
            new(17,22,-3),new(15,6,-5),new(15.5f,-10,-3),new(21,-25,4),new(16,18,-15.5f)
        };
        static readonly Quaternion FrontPalm=Quaternion.LookRotation(new Vector3(.50f,.21f,1),new Vector3(1,.055f,0));
        static readonly Quaternion FrontRake=Quaternion.Euler(2,0,0);
        Quaternion FrontLocal=>selected==Rifle?FrontRake:Quaternion.identity;
        internal Quaternion FrontBasis=>Current.root.rotation*FrontLocal;
        internal float FrontFit {
            get{
                if(!GroundGun||eagleSelected||selected is not (Rifle or Smg)||!ValleyNajinAssets.Available||
                    movementOneHand||DoorRetention||owner.Prone||LoadingCar||RifleRearGripWeight>.001f||
                    Mathf.Abs(CastSwing)>.005f)return 0;
                float grip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.98f,draw));
                if(action!=null)grip*=1-Mathf.SmoothStep(0,1,Mathf.Min(actionTime,action.duration-actionTime)/.13f);
                return grip*(1-Mathf.SmoothStep(0,1,Mathf.Abs(owner.momentum.LeadClearance)/.009f));
            }
        }
        Vector3 FrontOrigin=>selected==Rifle?new Vector3(0,-.150f,.556f):new Vector3(0,-.177f,.594f);
        float FrontUnit=>.001f/(.40f*(selected==Smg?.665f:.735f));
        ValleyHandContact FrontContact(Launcher gear){
            var original=MoldedGrip(gear,gear.model.supportGrip,-1);
            float weight=FrontFit;
            if(weight<=0)return original;
            var centre=gear.root.TransformPoint(FrontOrigin+FrontLocal*(new Vector3(-17,0,-3)*FrontUnit));
            return new ValleyHandContact(Vector3.Lerp(original.Point,centre,weight),
                Quaternion.Slerp(original.Rotation,FrontBasis*FrontPalm,weight),1,true);
        }
        void FitForegrip(Launcher gear,float sightWeight)
        {
            bool ledge=PistolBrace;
            bool support=ledge||gear.model.supportGrip?.Length==3 && !movementOneHand && !DoorRetention;
            if(!support && !ValleyNajinAssets.Available)return;
            for(int i=0;i<(ValleyNajinAssets.Available?10:2);i++)
            {
                var shift=support?owner.hands.WeaponLeft.GripReachCorrection(camera.transform,
                    ledge?LedgeContact(gear.root):FrontContact(gear),
                    // Allow for the final rail turn about the rear palm.
                    ledge?.014f:0):Vector3.zero;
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

        // The transparent car cassette has a long, flat top and an exposed
        // near wall. Keep the pad centres outside both faces in cassette space.
        static readonly Vector3[] PistolCartridgePads={
            new(-.008f,.081f,-.044f),new(.012f,.081f,0),new(0,.081f,.044f),
            new(-.032f,.081f,.097f),new(-.086f,.045f,-.205f)
        };
        Vector3 pistolCartridgeHold;
        float glassGrip,glassHoldY;
        Quaternion glassTurn;
        internal float CartridgeClasp=>Mathf.Max(glassGrip,PistolCartridgeGrip);
        internal float PistolCartridgeGrip { get; private set; }

        ValleyHandContact? PistolCartridgeContact(Launcher gear,ValleyHandContact authored)
        {
            if(!gear.magazine.gameObject.activeSelf)return null;
            bool inspect=Action=="inspect";
            bool returning=!inspect&&actionTime>=PocketTime();
            float release=MarkTime("release"),seat=MarkTime(inspect?"seat":"mount");
            // Keep the wrist and the thumb opposed for the complete latch
            // update, including the long frame in which the seat mark fires.
            float putAway=inspect||returning?seat+.15f:Mathf.Min(MarkTime("stash"),MarkTime("discard"));
            float reach=returning?PocketTime()+.09f:release-.145f;
            PistolCartridgeGrip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(reach,returning?reach+.16f:release,actionTime))
                *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(inspect||returning?seat+.046f:putAway-.06f,putAway,actionTime)));
            var magazine=gear.magazine;
            float cap=MarkTime("cap");
            float capShift=returning&&!float.IsPositiveInfinity(cap)?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap,cap+.24f,actionTime)):0;
            // Center the palm on the molded wall and slide back after uncapping.
            pistolCartridgeHold=new Vector3(-.102f,.057f,owner.Bicycle?-.014f:Mathf.Lerp(.014f,.102f,capShift));
            if(PistolCartridgeGrip<=.001f)return authored.Weight>.015f?authored:null;
            var palm=magazine.TransformPoint(pistolCartridgeHold);
            var rotation=Quaternion.LookRotation(magazine.up,magazine.right);
            return new ValleyHandContact(Vector3.Lerp(authored.Point,palm,PistolCartridgeGrip),
                Quaternion.Slerp(authored.Rotation,rotation,PistolCartridgeGrip),
                Mathf.Max(authored.Weight,PistolCartridgeGrip),PistolCartridgeGrip>.98f);
        }

        // Only the detached, on-foot Najin hand uses these calibrated skin
        // offsets. Keep the reach probe, other hand rigs and riders unchanged.
        internal bool GroundCarrier=>!owner.Bicycle&&!owner.Car&&owner.hands&&
            owner.hands.WeaponLeft?.najinArm!=null;
        // Keep the fingers tangent to the tube while returning it. The
        // full body solves its own elbow after the prop is rescaled, so a
        // view-space wrist correction must not distort the wrap first.
        internal float TubeReturn{
            get{
                if(selected!=Smg||glassGrip<=0||incoming==null||action==null||Action=="inspect"||
                   actionTime<PocketTime()||!GroundCarrier)return 0;
                // Ease in before the authored alignment interval and use the
                // continuous handoff curve to leave it after the latch.
                float left=MarkTime("mount")-actionTime;
                return glassGrip*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.375f,.23f,left));
            }
        }
        ValleyHandContact? SupportContact(Launcher gear,Pose palm,bool poseHand=false)
        {
            PistolCartridgeGrip=glassGrip=0;
            var model=gear.model;
            var ready=model.supportGrip?.Length==3;
            var grip=ready ? FrontContact(gear) : default;
            if(PistolBrace)return LedgeContact(gear.root);
            if(action==null) return ready && !movementOneHand && !DoorRetention ? grip : null;
            var root=gear.root;
            // The authored left-hand contact follows the cartridge or its latch
            // while it is moving. Blend back into the stationary foregrip at the ends.
            var authored=new ValleyHandContact(root.TransformPoint(palm.at),
                root.rotation*palm.turn*Quaternion.LookRotation(Vector3.right,Vector3.down),palm.scale,false);
            if(selected==Smg&&(Action=="inspect"||incoming!=null)&&gear.magazine.gameObject.activeSelf)
            {
                bool inspect=Action=="inspect",taking=!inspect&&actionTime>=PocketTime();
                float release=MarkTime("release"),seat=MarkTime(inspect?"seat":"mount");
                float off=inspect||taking?seat+.046f:Mathf.Min(MarkTime("discard"),MarkTime("stash"))-.092f;
                float on=taking?PocketTime():release-(inspect?.33f:.18f);
                float close=taking?on+.18f:release;
                float duration=inspect?.234f:taking?.114f:.092f;
                glassGrip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(on,close,actionTime))*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(off,off+duration,actionTime)));
                if(glassGrip>.001f){
                    var tube=gear.magazine;
                    // Present the broad side of the palm to the clear wall.
                    // The view arm needs the same wrap as the inspection pose.
                    // The full body scales the solved wrap with the tube. Use
                    // the inspection side for it as well, but only after the
                    // original reach probe has finished positioning the prop.
                    bool across=inspect||!owner.FitThirdPersonShot&&!owner.Bicycle&&!owner.Car||
                        poseHand&&GroundCarrier;
                    glassTurn=across?Quaternion.Euler(0,90,0):Quaternion.identity;
                    glassHoldY=across?-.213f:-.183f;
                    var touch=tube.TransformPoint(glassTurn*new Vector3(-.135f,glassHoldY,.012f));
                    var orientation=tube.rotation*glassTurn*Quaternion.LookRotation(Vector3.forward,Vector3.right);
                    var start=inspect&&ready?grip:authored;
                    return new ValleyHandContact(Vector3.Lerp(start.Point,touch,glassGrip),
                        Quaternion.Slerp(start.Rotation,orientation,glassGrip),
                        Mathf.Max(start.Weight,glassGrip),glassGrip>.98f);
                }
                if(inspect&&ready)return grip;
            }
            if(selected==Pistol&&(Action=="inspect"||incoming!=null)){
                var grasp=PistolCartridgeContact(gear,authored);
                if(PistolCartridgeGrip>.001f||pistolOneHand||!GroundGun||DoorRetention||owner.Prone)return grasp;
                // Release the fixed ledge before reaching for the cassette.
                // The actual grab and every latch sample keep their own pads.
                float edge=Mathf.Min(actionTime,action.duration-actionTime);
                if(edge>=.132f)return grasp;
                var rest=LedgeContact(gear.root);
                float w=Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/.132f));
                if(!grasp.HasValue)return new ValleyHandContact(rest.Point,rest.Rotation,1-w,false);
                var hand=grasp.Value;
                return new ValleyHandContact(Vector3.Lerp(rest.Point,hand.Point,w),
                    Quaternion.Slerp(rest.Rotation,hand.Rotation,w),Mathf.Lerp(1,hand.Weight,w),false);
            }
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
                if(clearance<=0||selected==Pistol||CartridgeClasp>.001f)return hand;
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
            // Free-reach correction is in world units. Applying it again
            // to a captured carrier moves every pad off the moving shell.
            if(support)weight*=1-CartridgeClasp;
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
        readonly Vector3[] workPadsLeft=new Vector3[5],workPadsRight=new Vector3[5];
        internal Vector3[] FingerTargets(bool support)
        {
            if(eagleSelected){
                if(!owner.Bicycle){
                    var motion=eagle.ServiceMotion(Selected,support);
                    if(motion.Active){
                        var contact=support?workPadsLeft:workPadsRight;
                        var matrix=eagle.root.localToWorldMatrix;
                        for(int i=0;i<5;i++)contact[i]=matrix.MultiplyPoint3x4(motion.Point(i*4+3));
                        var amount=motion.Amount;
                        if(amount<1)FittedGrip(support)?.Pads(eagle.GripSpace(support),contact,1-amount,support?0:eagle.Press);
                        return contact;
                    }
                }
                var contacts=eagle.Pads(support,owner.Bicycle);
                FittedGrip(support)?.Pads(eagle.GripSpace(support),contacts,eagle.RestingHand(support),support?0:eagle.Press);
                if(contacts!=null&&support&&TouchSample>0&&contacts.Length>=5){
                    // The index lifts away from its actual contact and returns at the tap cue.
                    contacts[0]+=InspectIndexOffset(contacts[0]);
                }
                return contacts;
            }
            var pads=RawTargets(support);
            if(flagSelected)return pads;
            if(pads!=null&&support&&CartridgeClasp<=.001f&&SupportHand is ValleyHandContact grip&&grip.Anchored){
                float fit=FrontFit;
                if(fit>0){
                    var local=FrontLocal;
                    var handleOrigin=FrontOrigin;
                    var unit=FrontUnit;
                    var prop=Current.root;
                    for(int i=0;i<5;i++)
                        pads[i]=Vector3.Lerp(pads[i],prop.TransformPoint(handleOrigin+local*(FrontPadsMm[i]*unit)),fit);
                    if(fit>=1)return pads;
                }
            }
            if(pads!=null&&!LoadingCar){
                var shift=ServiceOffset(support);
                if(shift.sqrMagnitude>0)for(int i=0;i<pads.Length;i++)pads[i]+=shift;
            }
            if(pads==null||LoadingCar||GripWeight<=0||support&&CartridgeClasp>.001f)return pads;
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
                    if(i==4)goal=ToyRearGrip?ToyHeel(root):goal+root.rotation*thumb;
                    if(i>0&&i<4)goal=pads[i]-root.forward*.002f;
                    if(i==0){
                        float closed=Mathf.SmoothStep(0,1,press);
                        if(ToyRearGrip&&selected!=Pistol&&MainHand.IndexPad is Vector3 contact){
                            // Leave the fingertip beside the control between
                            // presses. Keep the original moving point on press.
                            var rest=selected==Rifle?new Vector3(.011f,-.005f,.005f):
                                new Vector3(.009f,-.002f,0);
                            goal=contact+root.rotation*rest*(1-closed);
                        }else{
                            if(selected==Rifle)goal+=root.rotation*new Vector3(0,-.005f,.005f);
                            goal=Vector3.Lerp(goal,pads[i],closed);
                        }
                    }
                }
                pads[i]=Vector3.Lerp(pads[i],goal,GripWeight);
            }
            return pads;
        }

        internal bool ToyRearGrip=>!flagSelected&&!eagleSelected&&action==null&&
            !owner.Bicycle&&!owner.Car&&!owner.FitThirdPersonShot&&ValleyNajinAssets.Available;
        (Vector3 center,Vector3 half,float pitch) MoldedHandle(bool support)=>
            selected switch
            {
                Smg when support => (new Vector3(0,-.241f,.594f),new Vector3(.043f,.20f,.049f),0f),
                Smg => (new Vector3(0,-.177f,-.0644f),new Vector3(.042f,.165f,.0435f),8.54f),
                Rifle when support && RifleRearGripWeight<.5f => (new Vector3(0,-.150f,.556f),new Vector3(.0405f,.1055f,.046f),2f),
                _ => (new Vector3(0,-.151f,-.057f),new Vector3(.042f,.0915f,.0455f),9.74f)
            };

        // The authored grip offset positions the palm. Applying that offset
        // to the thumb as well left it wrapped around empty space, especially
        // on the short blue grip. Seat its pad on the sloped back face.
        Vector3 ToyHeel(Transform root){
            var (center,half,pitch)=MoldedHandle(false);
            float x=half.x*(selected==Pistol?.56f:.08f);
            float pad=.0062f/Mathf.Max(.1f,Mathf.Abs(root.lossyScale.z));
            var point=new Vector3(x,.010f,-half.z-pad);
            return root.TransformPoint(center+Quaternion.Euler(pitch,0,0)*point);
        }

        Vector3[] RawTargets(bool support)
        {
            if(flagSelected)return support?flagCase.FeedPads():flagCase.GripPads();
            var gear=Current;var root=gear.root;
            if(support&&PistolBrace&&SupportHand.HasValue){
                for(int i=0;i<LedgePads.Length;i++)supportPads[i]=root.TransformPoint(LedgePads[i]);
                return supportPads;
            }
            if(support&&selected==Pistol&&PistolCartridgeGrip>.001f)
            {
                if(PistolCartridgeGrip<.83f)return null;
                var points=supportPads;
                // The reflected left hand runs index to little along +Z.
                // The bicycle leaves this task to the right hand instead.
                bool rightHand=owner.Bicycle,skinFit=GroundCarrier;
                float seat=MarkTime(Action=="inspect"?"seat":"mount");
                float slide=actionTime>=PocketTime()?Mathf.SmoothStep(0,1,Mathf.InverseLerp(seat+.035f,seat+.115f,actionTime)):0;
                for(int i=0;i<5;i++){
                    var pad=PistolCartridgePads[i];
                    // The distal skin ends almost flush with this pad, not
                    // one finger radius behind it. The top wall is at .067.
                    if(skinFit&&i<4)pad.y=.069f;
                    if(skinFit&&i==4&&Action=="inspect")pad.x=-.078f;
                    if(i==4)pad.z-=slide*.008f;
                    pad.z=pistolCartridgeHold.z+(rightHand?-pad.z:pad.z);
                    points[i]=gear.magazine.TransformPoint(pad);
                }
                float cap=MarkTime("cap");
                float pry=float.IsPositiveInfinity(cap)?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap-.30f,cap,actionTime))
                    *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap,cap+.19f,actionTime)));
                if(gear.cap&&pry>.001f){
                    // Only the leading finger follows the lip. Stop sampling
                    // before the cap is hidden and its track returns to zero.
                    float time=Mathf.Min(actionTime,cap-.04f);
                    var lid=action.At(time,CapPose);
                    var shell=action.At(time,CartridgePose);
                    int lead=rightHand?4:3;
                    var rim=rightHand?new Vector3(-.086f,.032f,-.004f):new Vector3(-.032f,.069f,-.004f);
                    var lip=Quaternion.Inverse(shell.turn)*(lid.at+lid.turn*rim-shell.at);
                    var pull=gear.magazine.TransformPoint(lip)-points[lead];
                    points[lead]+=Vector3.ClampMagnitude(pull,.008f)*pry;
                }
                return points;
            }
            if(support&&selected==Smg&&glassGrip>.001f)
            {
                if(glassGrip<.94f)return null;
                var tube=gear.magazine;
                var padsOnTube=supportPads;
                float scale=Mathf.Max(.15f,Mathf.Abs(tube.lossyScale.x));
                float radius=.104f+.0052f/scale;
                bool wrap=GroundCarrier;
                for(int i=0;i<4;i++){
                    // Spread the row along the tube axis. The little finger
                    // reaches a shorter arc around the circular cross-section.
                    float arc=i==0?.41f:i==1?.52f:i==2?.38f:.16f;
                    float reach=radius;
                    if(wrap){
                        // Outer cylinder radius .101. Each curled distal
                        // surface has a different offset from its pad centre.
                        arc=i==0?.32f:i==1?.47f:i==2?.36f:.017f;
                        reach=.101f+(i==0?.00434f:i==1?.00330f:i==2?.00290f:.00240f)/scale;
                    }
                    var point=new Vector3(reach*Mathf.Sin(arc),glassHoldY+(.0225f-i*.015f)/scale,reach*Mathf.Cos(arc));
                    padsOnTube[i]=tube.TransformPoint(glassTurn*point);
                }
                // Reaching the rear quadrant drove the entire thumb through
                // the cylinder. Oppose the row on the near side, above the
                // index knuckle, with the same natural joint limits.
                float thumbRadius=.101f+.00410f/scale;
                var thumbSide=wrap?new Vector3(-.8305f*thumbRadius,glassHoldY+.0405f/scale,.5570f*thumbRadius):
                    new Vector3(-.60f*radius,glassHoldY+.015f/scale,-.80f*radius);
                var thumb=tube.TransformPoint(glassTurn*thumbSide);
                float cap=MarkTime("cap");
                if(gear.cap&&!float.IsPositiveInfinity(cap)){
                    float pry=Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap-.29f,cap,actionTime))
                        *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(cap,cap+.13f,actionTime)));
                    // Slide toward the rim along the wall to avoid reaching
                    // through the clear body to the cap's central pivot.
                    if(wrap)thumb+=tube.up*(Mathf.Clamp(Vector3.Dot(gear.cap.position-thumb,tube.up),-.006f,.006f)*pry);
                    else thumb=Vector3.Lerp(thumb,gear.cap.position,pry*.76f);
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
            var (center, half, pitch)=MoldedHandle(support);
            var rotation=Quaternion.Euler(pitch,0,0);
            float side=(support?-1:1)*(owner.Bicycle?-1:1);
            float row=selected==Pistol?.023f:.026f;
            // Convert the finger-pad envelope back to model space after view scaling.
            float gap=Mathf.Lerp(.002f,(selected==Pistol?.0085f:.007f)/Mathf.Max(.1f,Mathf.Abs(root.lossyScale.x)),
                action==null?draw:0);
            var pads=support?supportPads:mainPads;
            var fit=action==null?owner.momentum.GripCorrection:Vector3.zero;
            // The authored finger envelope left some distal surfaces over
            // 3 mm off the front face, at both hip and eye level. Ease the
            // verified pads along that face normal as the carrier settles.
            // The trigger, thumb, loading hand and moving grips stay free.
            float inset=ToyRearGrip&&!DoorRetention?
                .00175f*Mathf.SmoothStep(0,1,draw*(1-gaitWeight)*(1-lowerPhase))/
                Mathf.Max(.1f,Mathf.Abs(root.lossyScale.z)):0;
            // On the main grip both lower fingers still stood 3-5.6 mm
            // clear in the raised and lowered poses. Keep a margin for skin
            // thickness and leave the trigger and neighbouring finger alone.
            float distalInset=support||inset<=0?0:
                (selected==Pistol?.0019f:selected==Smg?.0012f:.00135f)*
                (inset/.00175f)*(1-Mathf.Clamp01(owner.CrawlCamera));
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
                bool restPad=support?selected!=Pistol&&(i==1||i==2):i>=2||i==1&&selected!=Pistol;
                float face=half.z+gap+extra-(restPad?inset:0)-(i>=2?distalInset:0);
                pads[i]=root.TransformPoint(center+rotation*new Vector3(across,height,face));
            }
            if(!support){
                pads[0]=MainHand.IndexPad ?? pads[0];
                // The pad centre must sit outside the display mesh, even when scaled.
                if(action==null&&press<1){
                    var clearance=selected==Rifle?.018f:selected==Smg?.009f:.007f;
                    // The pad travels around the guard across the same press
                    // as the finger curl. Never step the whole gap in a tick.
                    float clear=1-Mathf.SmoothStep(0,1,press);
                    pads[0]+=root.right*(side*clearance*draw*clear);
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
        readonly RaycastHit[] carryHits=new RaycastHit[16];
        // These two small, just-released pieces remain physical in the
        // world. Like the emitting hand they are not solid cover for the
        // weapon that is still being reloaded.
        Collider looseCap,looseCassette;
        bool OwnLoosePiece(Collider hit)=>action!=null&&(selected==Pistol||selected==Smg)&&
            hit&&(hit==looseCap||hit==looseCassette);
        Vector3 tuck,tuckVelocity;
        float fold,foldRate;
        // An oblique rail can pass between the actor's centre line and the
        // actual muzzle. Sweep the whole hand/barrel path in *its* plane.
        // Resolve the prop before grip IK, never translate individual hands.
        bool SweepCarry(Vector3 origin,Vector3 point,float size,out RaycastHit contact){
            contact=default;
            var axis=point-origin;
            float distance=axis.magnitude;
            if(distance<.015f)return false;
            axis/=distance;
            int count=Physics.SphereCastNonAlloc(origin,size,axis,carryHits,distance+.065f,
                owner.interactionMask,QueryTriggerInteraction.Ignore);
            float closest=distance+.065f;
            for(int j=0;j<count;j++){
                var h=carryHits[j];
                if(h.distance<.00001f||h.distance>=closest||h.normal.y>.67f||Vector3.Dot(h.normal,axis)>-.035f||
                   OwnLoosePiece(h.collider)||RestClear(h,origin,axis,distance))continue;
                var t=h.transform;
                if(!t||t.IsChildOf(owner.transform)||t.IsChildOf(rig)||t.GetComponentInParent<ValleyCharacterDemo>())continue;
                closest=h.distance;
                contact=h;
            }
            // When the cast starts inside the safety radius PhysX can return
            // a zero-distance, zero-point overlap instead of the actual face.
            // In that case query the centre segment from the body as well.
            if(!contact.collider&&count>0){
                int n=Physics.RaycastNonAlloc(origin,axis,carryHits,distance+size,owner.interactionMask,QueryTriggerInteraction.Ignore);
                for(int j=0;j<n;j++){
                    var h=carryHits[j];
                    if(h.distance>=closest||h.normal.y>.67f||OwnLoosePiece(h.collider)||h.transform.IsChildOf(owner.transform)
                       ||RestClear(h,origin,axis,distance)||h.transform.IsChildOf(rig)||h.transform.GetComponentInParent<ValleyCharacterDemo>())continue;
                    contact=h;closest=h.distance;
                }
            }
            if(contact.collider is BoxCollider box&&FoldView)
                ResolveBoxFace(box,origin,axis,ref contact);
            return contact.collider;
        }
        // A sphere grazing the edge of a post reports the radial normal of
        // its rounded sweep, not a planar wall. Extending that tangent from
        // the wrist all the way to the far tip can pull the whole receiver
        // behind the eye. Use a real supporting face, approached from outside.
        static void ResolveBoxFace(BoxCollider box,Vector3 origin,Vector3 axis,ref RaycastHit hit){
            var t=box.transform;
            var local=t.InverseTransformDirection(hit.normal);
            if(Mathf.Max(Mathf.Abs(local.x),Mathf.Max(Mathf.Abs(local.y),Mathf.Abs(local.z)))>.999999f)return;
            var p=t.InverseTransformPoint(hit.point)-box.center;
            var half=box.size*.5f;
            Vector3 normal=default,point=default;
            float best=.035f;
            for(int i=0;i<3;++i){
                Vector3 side=default;
                side[i]=Mathf.Sign(p[i]);
                var extent=t.TransformVector(side);
                float scale=extent.magnitude;
                if(scale<.00001f||Mathf.Abs(Mathf.Abs(p[i])-half[i])*scale>.002f)continue;
                var n=extent/scale;
                float facing=-Vector3.Dot(n,axis);
                if(facing<=best||Mathf.Abs(n.y)>.25f||Vector3.Dot(hit.normal,n)<=0)continue;
                var face=t.TransformPoint(box.center+side*half[i]);
                if(Vector3.Dot(origin-face,n)<=0)continue;
                normal=n;point=face;best=facing;
            }
            if(best>.035f){
                hit.normal=normal;
                hit.point+=normal*Vector3.Dot(point-hit.point,normal);
            }
        }
        // Project the two limiting points together. Rotating either hand
        // alone breaks the other grip when a long muzzle touches the wall.
        static void ClearFace(RaycastHit face,Vector3 grip,Vector3 muzzle,float radius,ref Vector3 shift){
            var n=face.normal;
            float pull=Mathf.Max(.056f-Vector3.Dot(grip+shift-face.point,n),
                                 radius-Vector3.Dot(muzzle+shift-face.point,n));
            if(pull>0)shift+=n*pull;
        }
        // The view and shoulder move around a vertical edge together.
        // Sweeping back to the stationary waist would falsely re-collide
        // a barrel that is already alongside the post. Still check shoulder
        // travel so a second obstacle cannot be passed through.
        Vector3 CarryShoulder(Vector3 origin){
            if(owner.Prone||Aim<.75f||Mathf.Abs(owner.CoverLean)<.1f)return origin;
            var offset=owner.transform.right*(owner.CoverLean*.01f);
            return SweepCarry(origin,origin+offset,.055f,out _)?origin:origin+offset;
        }
        internal Vector3 CoverShift(Vector3 palm,Vector3 end,float radius){
            var chest=owner.transform.position;
            chest.y=Mathf.Max(chest.y+.14f,palm.y);
            chest=CarryShoulder(chest);
            Vector3 shift=default;
            if(SweepCarry(chest,palm,.055f,out var wrist))
                ClearFace(wrist,palm,end,radius,ref shift);
            if(SweepCarry(chest,end+shift,radius,out var tip))
                ClearFace(tip,palm,end,radius,ref shift);
            // A narrow return can fit between the two rays from the chest.
            if(FoldView&&AtCover&&(end-palm).sqrMagnitude>.04f&&
                SweepCarry(palm+shift,end+shift,radius,out var span))
                ClearFace(span,palm,end,radius,ref shift);
            return shift;
        }
        internal bool FoldView=>eagleSelected&&GroundGun&&!owner.FitThirdPersonShot&&!owner.Prone&&!Busy&&
            Aim<.34f&&IsSniper(Selected);
        // Let the hidden shoulder travel with the folded prop without scaling
        // the bones, changing the full-body stance, or dropping either grip.
        internal float FoldReach=>FoldView?.082f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(30,62,Mathf.Abs(fold)))*
            (1-Mathf.SmoothStep(0,1,Aim/.34f)):0;
        internal bool AtCover=>clearancePose.wall>.001f||tuck.sqrMagnitude>1e-7f||Mathf.Abs(fold)>.01f;
        void SettleAtCover(Vector3 chest,Vector3 grip,Vector3 barrel,float dt,
                           ref Quaternion rotation,ref Vector3 move){
            Vector3 point=grip+move;
            Vector3 extension=rotation*(barrel-grip);
            Vector3 end=point+extension;
            float radius=flagSelected?.075f:eagleSelected?.037f:.058f;
            var shoulder=CarryShoulder(chest+Vector3.up*Mathf.Clamp(point.y-chest.y,-.06f,.19f));
            bool hand=SweepCarry(shoulder,point,.064f,out var wrist);
            bool muzzle=SweepCarry(shoulder,end,radius,out var lip);
            if(!hand&&!muzzle&&extension.sqrMagnitude>.04f)
                muzzle=SweepCarry(point,end,radius,out lip);
            if(muzzle&&owner.AirBrace>.98f&&Aim>.99f&&BattleRules.Developer&&
                Time.frameCount%21==0){
                var support=owner.flight.ship;
                Debug.Log($"AIR REST {Selected} {lip.collider.name} at={support.Local(lip.point):F3} "+
                    $"grip={support.Local(point):F3} muzzle={support.Local(end):F3} distance={lip.distance:F3}");
            }
            if(contactTurn!=null){contactTurn.hand=hand;contactTurn.tip=muzzle;}
            float target=0;
            bool level=GroundGun||flagSelected;
            // Contact can shorten the reach or turn the gun in the horizontal
            // plane. A nearby wall never changes the elevation of its bore.
            var axis=owner.Prone||level?Vector3.up:owner.transform.right;
            // At a dead stop a vertical pistol would hyperflex both wrists.
            // Turn the short receiver diagonally across the chest instead.
            // Solve clearance about that same axis, including side approach.
            if(!level&&!owner.Prone&&eagleSelected&&Selected is >=6 and <=11){
                float roll=.61f*Mathf.SmoothStep(0,1,clearancePose.wall)*(1-Mathf.SmoothStep(0,1,Aim));
                axis=(axis-Vector3.up*roll).normalized;
            }
            if(muzzle&&extension.sqrMagnitude>.0025f){
                float room=Vector3.Dot(point-lip.point,lip.normal)-radius;
                if(level){
                    // Reserve elbow travel before any horizontal turn. Only a
                    // solid face intersecting the unturned line may catch a
                    // shot. A near miss on a railing is not a blocked shot.
                    var normal=lip.normal;
                    float facing=Mathf.Max(0,-Vector3.Dot(camera.transform.forward,normal));
                    float give=Mathf.Clamp(Vector3.Dot(point-shoulder,camera.transform.forward)-.102f,0,.176f);
                    room+=give*facing;
                    var eye=camera.transform.position;
                    if(lip.collider.Raycast(new Ray(point,extension),out var direct,extension.magnitude+.006f)||
                        lip.collider.Raycast(new Ray(eye,end-eye),out direct,Vector3.Distance(eye,end)+.006f))
                        doorStop=direct;
                }else if(!owner.Prone&&Aim>.02f&&!flagSelected){
                    // First take the remaining slack into the elbows. On a
                    // head-on contact a few mm otherwise force a large acos
                    // pitch before the support hand has even moved.
                    float straight=Mathf.Clamp01(-Vector3.Dot(camera.transform.forward,lip.normal));
                    float spare=Selected is 2 or 3 or (>=6 and <=11)?.046f:.019f;
                    float slack=Mathf.Clamp(Vector3.Dot(point-shoulder,camera.transform.forward)-.195f,0,spare);
                    room+=slack*straight*straight*Aim;
                }
                float across=Vector3.Dot(extension,-lip.normal);
                if(across>room&&across>.016f){
                    float change=Vector3.Dot(Vector3.Cross(axis,extension),lip.normal);
                    // Turn a prone barrel away from a side rail. When facing
                    // square into a riser keep a consistent side for the fold.
                    float quiet=level?.075f:.008f;
                    float sign=owner.Prone||level?(Mathf.Abs(change)<quiet?(Mathf.Abs(fold)>.1f?Mathf.Sign(fold):-1):Mathf.Sign(change)):1;
                    // Project the barrel onto the folding plane. Solve for the
                    // angle where the end first clears the detected face.
                    float fixedPart=-Vector3.Dot(extension,axis)*Vector3.Dot(axis,lip.normal);
                    float a=across-fixedPart,b=change*sign;
                    float span=Mathf.Sqrt(a*a+b*b);
                    float cap=level?Mathf.Lerp(53,76,Mathf.InverseLerp(.18f,.73f,extension.magnitude)):
                        owner.Prone?94:Mathf.Clamp(91f-Vector3.SignedAngle(owner.transform.forward,
                        Vector3.ProjectOnPlane(extension,axis),axis),0,94);
                    // With the longest optics the usual cap would push the
                    // rear palm behind the eye against a front face. Allow
                    // up to four extra horizontal degrees at a dead stop.
                    if(level&&!owner.Prone&&eagleSelected&&IsSniper(Selected))
                        cap+=4f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.875f,.935f,extension.magnitude));
                    float angle=span<.008f?0:Mathf.Acos(Mathf.Clamp((room-.017f-fixedPart)/span,-1,1))-Mathf.Atan2(b,a);
                    target=sign*Mathf.Clamp(angle*Mathf.Rad2Deg,0,cap);
                }
            }
            fold=Mathf.SmoothDamp(fold,target,ref foldRate,Mathf.Abs(target)>Mathf.Abs(fold)?.046f:.112f,670,dt);
            // A sudden turn into a wall must not send the rear grip behind
            // the camera for a frame while the horizontal turn catches up.
            if(level&&Mathf.Abs(target)>30&&Mathf.Abs(target-fold)>17)
                fold=Mathf.MoveTowards(target,fold,17);
            if(Mathf.Abs(fold)>.005f){
                var turn=Quaternion.AngleAxis(fold,axis);
                rotation=turn*rotation;
                end=point+turn*extension;
            }
            Vector3 wanted=Vector3.zero;
            void Separate(RaycastHit hit,Vector3 sample,float r){
                var normal=hit.normal;
                float depth=r+.009f-Vector3.Dot(sample+wanted-hit.point,normal);
                if(depth>0)wanted+=normal*depth;
            }
            if(muzzle)Separate(lip,end,radius);
            if(hand)Separate(wrist,point,.064f);
            wanted=Vector3.ClampMagnitude(wanted,.33f);
            // While still supported, release the spent part of the tuck as
            // the long receiver swings across. Preserve the ordinary release
            // when walking away from the surface.
            float ease=wanted.sqrMagnitude>tuck.sqrMagnitude?.024f:
                muzzle&&FoldView&&Mathf.Abs(fold)>26?.032f:.104f;
            tuck=Vector3.SmoothDamp(tuck,wanted,ref tuckVelocity,ease,5.9f,dt);
            // A closing wall, sharp corner or one slow frame can outrun the
            // spring. Keep the damped pose in the free half-space immediately.
            var guarded=tuck;
            if(muzzle)ClearFace(lip,point,end,radius,ref guarded);
            if(hand)ClearFace(wrist,point,end,radius,ref guarded);
            Vector3 drift=guarded-tuck;
            if(Vector3.Dot(drift,tuckVelocity)<0)tuckVelocity=Vector3.ProjectOnPlane(tuckVelocity,drift);
            tuck=guarded;
            move+=tuck;
            if(!level&&owner.Prone&&eagleSelected&&!Busy&&Mathf.Abs(fold)>36&&Aim<.15f){
                // When the weapon crosses horizontally between the eye and
                // a close stair, roll the optic in towards the chest. The
                // palm and muzzle stay exactly on the resolved axis. Floor
                // contact below will lift the entire assembly as necessary.
                var eye=camera.transform.position;
                var forward=owner.transform.forward;
                float room=Vector3.Dot(grip+move-eye,forward);
                float near=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.105f,room))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(36,72,Mathf.Abs(fold)))*
                    (1-Mathf.SmoothStep(0,1,Aim/.15f));
                if(near>0){
                    var spine=rotation*(barrel-grip);
                    float cant=IsSniper(Selected)?57:31;
                    rotation=Quaternion.AngleAxis(-Mathf.Sign(fold)*cant*near,spine)*rotation;
                    float belowEye=eye.y-grip.y-move.y;
                    float lower=Mathf.Clamp((IsSniper(Selected)?.255f:.196f)-belowEye,0,.106f);
                    float roomBelow=Mathf.Max(0,grip.y+move.y-owner.transform.position.y-.093f);
                    move.y-=near*Mathf.Min(lower,roomBelow);
                }
            }
        }
        internal Vector3 CarryEnd=>flagSelected?flagCase.Muzzle:eagleSelected?eagle.Muzzle:
            Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.muzzle));
        internal Vector2 ReviewTuck=>new Vector2(fold,tuck.magnitude);
        internal float CoverPitchChange {get;private set;}
        float priorBearing,loadSpeed,disturbance,groundLift,groundVelocity,oldHeight;
        bool bearingValid,wasTouching;
        float rattleTime,priorDeflection;
        Vector2 inertial,loadVelocity;
        internal float CarDeflection {get;private set;}
        internal float MagazineRoll=>Selected is 1 or 2?Current.roll:0;
        internal float ContactLift=>groundLift;
        // Carry the barrel up a riser about the grip before asking both
        // elbows to lift. Release more slowly than the leading contact so the
        // muzzle does not chatter as consecutive treads pass beneath it.
        float barrelRise,barrelRate;
        internal float TreadAngle=>barrelRise;
        float FollowTreads(Vector3 palm,Vector3 tip,float dt,ref Quaternion pose){
            Vector3 reach=tip-palm;
            Vector3 horiz=new Vector3(reach.x,0,reach.z);
            float run=horiz.magnitude;
            float start=Mathf.Atan2(reach.y,run);
            float target=0,raise=0;
            int count=run>.58f?6:run>.28f?4:2;
            bool longArm=run>.24f;
            System.Span<Vector4> planes=stackalloc Vector4[7];
            for(int i=0;i<=count;i++){
                float t=i/(float)count;
                var at=palm+t*reach;
                if(flagSelected)planes[i]=default;
                if(!owner.CrawlGround(at,out var ground,out var up))continue;
                float pad=i==0?.067f:i==count?(flagSelected?.067f:.039f):.054f;
                float depth=(pad-Vector3.Dot(at-ground,up))/Mathf.Max(.53f,up.y);
                if(flagSelected)planes[i]=new Vector4(up.x,up.y,up.z,depth);
                if(depth<=0)continue;
                if(longArm&&t>.23f&&depth>(flagSelected?.104f:.06f)){
                    // Translate the long grip and the whole case together on level
                    // ground. Only the remaining rise in front needs a pitch.
                    float desired=reach.y*t+depth-(flagSelected?.097f:.052f);
                    float incline=Mathf.Asin(Mathf.Clamp(desired/(reach.magnitude*t),-.97f,.97f));
                    target=Mathf.Max(target,(incline-start)*Mathf.Rad2Deg);
                }
                raise=Mathf.Max(raise,depth);
            }
            target=Mathf.Min(target,32);
            float previous=barrelRise;
            barrelRise=Mathf.SmoothDamp(barrelRise,target,ref barrelRate,.104f,208,dt);
            if(flagSelected){
                // A short root must not throw the sight up in a single frame.
                // Raise the grip first, then transfer the remaining clearance
                // to pitch at the normal lever arm of each support plane.
                barrelRise=Mathf.MoveTowards(previous,barrelRise,45*dt);
                if(longArm&&barrelRise>.01f){
                    var delta=Quaternion.AngleAxis(barrelRise,Vector3.Cross(horiz,Vector3.up))*reach-reach;
                    raise=0;
                    for(int i=0;i<=count;i++){
                        var sc=planes[i];
                        if(sc.y<.53f)continue;
                        float gain=(sc.x*delta.x+sc.y*delta.y+sc.z*delta.z)*(i/(float)count)/sc.y;
                        raise=Mathf.Max(raise,sc.w-gain);
                    }
                }
            }else if(barrelRise<target){barrelRise=target;barrelRate=0;}
            if(longArm&&barrelRise>.01f)pose=Quaternion.AngleAxis(barrelRise,Vector3.Cross(horiz,Vector3.up))*pose;
            return raise;
        }
        internal Quaternion CrawlPivot {get;private set;}=Quaternion.identity;
        // A fitted palm can still translate the whole receiver. Read the lip
        // and project the marker after both palms, or after the body in LateUpdate.
        internal void FinishHandPose(){
            if(!owner.FitThirdPersonShot&&exitFrame==Time.frameCount)FinishLaunchPose();
            if(!owner.FitThirdPersonShot&&Visible&&FreeBore&&Draw>.93f&&!Observing&&(!Busy||ToyFeeding)){
                hipOffset=ProjectHip();
                hipPointReady=true;
            }
            if(contactTurn!=null)SampleContactTurn(contactTurn);
        }

        // Optional --contact-turn capture. Use the same palm reference as
        // ValleyHands.Drive, compared to the post-clearance weapon sockets.
        // Missing hands stay unmeasured; no threshold or pose writes here.
        sealed class ContactTurnReview {
            internal string name;
            internal int tick,warps,both,covered;
            internal bool hand,tip;
            internal float maxRight,maxLeft;
        }
        ContactTurnReview contactTurn;
        internal void BeginContactTurn(string label){
            EndContactTurn();
            contactTurn=new ContactTurnReview{name=label};
            Debug.Log($"CONTACT TURN BEGIN name={label} frame={Time.frameCount}");
        }
        internal void EndContactTurn(){
            var trace=contactTurn;
            if(trace==null)return;
            Debug.Log($"CONTACT TURN END name={trace.name} frames={trace.tick} warps={trace.warps} covered={trace.covered} both={trace.both} peakRmm={(trace.both>0?trace.maxRight:float.NaN):F3} peakLmm={(trace.both>0?trace.maxLeft:float.NaN):F3}");
            contactTurn=null;
        }
        void SampleContactTurn(ContactTurnReview trace){
            int tick=trace.tick++;
            if(!Visible||!GroundGun||!owner.hands||owner.FitThirdPersonShot){
                Debug.Log($"CONTACT TURN FRAME name={trace.name} tick={tick} frame={Time.frameCount} measured=False visible={Visible}");
                return;
            }
            float Gap(ValleyHands.Chain hand,ValleyHandContact? socket,bool support){
                if(hand==null||!hand.frame||!hand.frame.gameObject.activeInHierarchy||!hand.ContactActive||
                   !hand.GripLocked||!socket.HasValue||!socket.Value.Anchored)return float.NaN;
                var grip=socket.Value;
                if(owner.hands.FemaleWeaponHands)grip=FitPalm(grip,support);
                return Vector3.Distance(hand.PalmContact,grip.Point+ServiceOffset(support))*1000;
            }
            var main=MainHand;
            var r=Gap(owner.hands.CurrentRight,main,false);
            var l=Gap(owner.hands.CurrentLeft,SupportHand,true);
            bool both=float.IsFinite(r+l);
            if(both){
                ++trace.both;
                trace.maxRight=Mathf.Max(trace.maxRight,r);trace.maxLeft=Mathf.Max(trace.maxLeft,l);
            }
            if(trace.hand||trace.tip)++trace.covered;
            float depth=camera.transform.InverseTransformPoint(main.Point).z;
            var relative=owner.transform.InverseTransformDirection(tuck)*1000;
            Debug.Log($"CONTACT TURN FRAME name={trace.name} tick={tick} frame={Time.frameCount} warp={trace.warps} yaw={owner.transform.eulerAngles.y:F2} id={Selected} draw={Draw:F3} busy={Busy} handHit={trace.hand} tipHit={trace.tip} fold={fold:F2} tuckMm={relative:F2} depthMm={depth*1000:F2} measured={both} palmRmm={r:F3} palmLmm={l:F3}");
        }

        void ResetCarryPose(){
            clearancePose=default;
            tuck=tuckVelocity=Vector3.zero;fold=foldRate=0;
            bearingValid=wasTouching=false;
            barrelRise=barrelRate=groundLift=groundVelocity=disturbance=0;
            inertial=loadVelocity=Vector2.zero;
        }
        internal void AfterWarp(){
            if(contactTurn!=null){
                var trace=contactTurn;
                ++trace.warps;
                Debug.Log($"CONTACT TURN RESET name={trace.name} tick={trace.tick} warp={trace.warps} previousYaw={(bearingValid?priorBearing:float.NaN):F2} nextYaw={owner.transform.eulerAngles.y:F2} previousTuckMm={tuck.magnitude*1000:F2} previousFold={fold:F2}");
                trace.hand=trace.tip=false;
            }
            // An old collision belongs to the previous location. Preserve
            // the item, reload and ammunition. The new pose sweeps afresh.
            motion=default;
            doorStop=nearObstruction=null;
            hipPointReady=HipBlocked=false;
            CrawlPivot=Quaternion.identity;CarDeflection=0;
            ResetCarryPose();
        }
        internal void SettleLoad(float dt){
            CrawlPivot=Quaternion.identity;CarDeflection=0;
            if(!Visible||dt<=0||owner.Car||owner.Bicycle||owner.Swimming){
                ResetCarryPose();
                return;
            }
            float bearing=owner.transform.eulerAngles.y,velocity=owner.LauncherTravelSpeed;
            float deltaYaw=bearingValid?Mathf.DeltaAngle(priorBearing,bearing):0;
            if(deltaYaw!=0&&GroundGun&&(tuck.sqrMagnitude>0||tuckVelocity.sqrMagnitude>0)){
                // Carry the previous shortening with the new body heading.
                // Otherwise a retreat from a wall becomes a forward push on
                // a fast about-face. Current sweeps still use world geometry.
                var turnWithBody=Quaternion.AngleAxis(deltaYaw,Vector3.up);
                tuck=turnWithBody*tuck;
                tuckVelocity=turnWithBody*tuckVelocity;
            }
            float turn=Mathf.Clamp(deltaYaw/dt,-440,440);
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
            // A nearby surface alone calls for a small tuck. Only the actual hand
            // and barrel sweeps below can force a deeper fold while aiming.
            // Keep both sights on the eye ray for a close but unobstructed
            // shot. Hard half-space constraints below still win at contact.
            float lineUp=Mathf.SmoothStep(0,1,Aim);
            float approach=GroundGun||flagSelected?0:block;
            float pitch=approach*(owner.Prone?13:32)*(1-lineUp)-high*24*ready;
            var q=Quaternion.AngleAxis(pitch,owner.transform.right);
            var back=Vector3.Lerp(owner.transform.forward,camera.transform.forward,lineUp);
            var carry=Vector3.up*(high*.119f*ready-approach*(owner.Prone?0:.023f)*(1-lineUp))
                      -back*(approach*.077f)-owner.transform.forward*(high*.026f);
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
            bool weighted=WeightPose(ref q,ref carry,anchor,muzzle);
            if(owner.StrikeWeight>0&&!Busy&&!owner.Prone&&!owner.Bicycle&&!owner.Car){
                // Clear the lifting knee before full extension. Carry the
                // whole grip frame, so both hands and pad targets follow.
                var eye=camera.transform;
                float p=owner.StrikePhase;
                float arc=Mathf.SmoothStep(0,1,p/.29f)*(1-Mathf.SmoothStep(0,1,(p-.63f)/.37f));
                float width=Mathf.Clamp(eye.InverseTransformPoint(anchor).z,.24f,.41f);
                float span=width*Mathf.Tan(.5f*camera.fieldOfView*Mathf.Deg2Rad)*camera.aspect;
                float lateral=Mathf.Clamp(.74f*span-eye.InverseTransformPoint(anchor+carry).x,.067f,.171f);
                // The broad pistol and its supporting hand still skimmed
                // the raised boot. Move both wrists, then swing the muzzle
                // outward around the grip. Keep this additive shift bounded
                // on narrow screens. The subsequent cover solve stays last.
                if(Selected==6)lateral+=Mathf.Min(.021f,.105f*span);
                carry+=eye.rotation*(new Vector3(lateral,Selected==6?.048f:.037f,-.018f)*arc);
                q=eye.rotation*Quaternion.Euler(-8*arc,(Selected==6?18:6)*arc,14*arc)*Quaternion.Inverse(eye.rotation)*q;
                weighted=true;
            }
            var incomingBore=GroundGun?q*(eagleSelected?eagle.BoreForward:trackHeading):Vector3.zero;
            SettleAtCover(chest,anchor,muzzle,dt,ref q,ref carry);
            if(GroundGun&&(!eagleSelected||Selected>=12)&&!owner.FitThirdPersonShot&&
               (!Busy||ToyFeeding)&&Aim<.34f&&Mathf.Abs(fold)>(FoldView?26:38)){
                // At a dead stop the long models can pass almost entirely
                // below the eye's lower frustum. Slide the grip across the
                // chest, sampling the bore rather than the rear pivot (which
                // can itself sit behind the near plane). Keep both the yaw
                // and the elevation solved above. Solid faces win below.
                var eye=camera.transform;
                var local=Quaternion.Inverse(eye.rotation);
                var bore=q*(eagleSelected?eagle.BoreForward:trackHeading);
                var dir=local*bore;
                bool preparing=FoldView;
                if(Mathf.Abs(dir.x)>(preparing?.40f:.45f)){
                    var tip=local*(anchor+carry+q*(muzzle-anchor)-eye.position);
                    float side=Mathf.Sign(dir.x);
                    bool scope=eagleSelected&&IsSniper(Selected);
                    float hip=1-Mathf.SmoothStep(0,1,Aim/.34f);
                    float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(preparing?26:scope?38:42,preparing?65:scope?71:72,Mathf.Abs(fold)))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(preparing?.40f:.45f,preparing?.73f:.85f,Mathf.Abs(dir.x)))*hip;
                    float lengthWeight=scope&&!owner.Prone&&side<0?
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.875f,.935f,Vector3.Distance(anchor,muzzle)))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.57f,Mathf.Abs(dir.x))):0;
                    float longLens=lengthWeight*Mathf.SmoothStep(0,1,Mathf.InverseLerp(26f,68f,Mathf.Abs(fold)));
                    if(scope&&!owner.Prone){
                        // Cant the optic away from the eye about the bore,
                        // preserving both the lip and the line of departure.
                        // The tall glass on 29 needs a smaller bank. Its base
                        // otherwise crosses the eye before the tip clears.
                        float bank=14f+(Selected==29?-5f:7f)*longLens;
                        var cant=Quaternion.AngleAxis(side*bank*amount,bore);
                        var from=q*(muzzle-anchor);
                        carry+=from-cant*from;
                        q=cant*q;
                    }
                    var sample=tip+dir*((side*.027f-tip.x)/dir.x);
                    float depth=Mathf.Max(preparing?.227f:scope?.166f:.135f,camera.nearClipPlane+.072f);
                    float need=Mathf.Min(tip.z-.016f,depth)-sample.z;
                    float gripX=(local*(anchor+carry-eye.position)).x;
                    float shelf=side<0?.404f:.206f;
                    if(longLens>.001f){
                        float corner=eagle.CoverShelf(eye,q,anchor);
                        shelf+=longLens*Mathf.Clamp(corner+.046f-shelf,0,.088f);
                    }
                    float spare=Mathf.Max(0,shelf+side*gripX)/Mathf.Abs(dir.x);
                    float limit=Mathf.Min(owner.Prone?.184f:.326f+.114f*longLens,spare);
                    // Carry the long optic across first. Lifting by the full
                    // headroom in the very tick the rim clears the eye would
                    // snap both wrists upward together.
                    float travel=Mathf.Max(amount*Mathf.Clamp(need/Mathf.Max(.12f,dir.z),0,limit),longLens*hip*limit);
                    var across=eye.right*(-dir.x*travel);
                    sample+=dir*travel;
                    float edge=Mathf.Max(.061f,sample.z)*Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad);
                    float reveal=amount*Mathf.Clamp(-.68f*edge-sample.y,0,.119f);
                    if(scope){
                        reveal*=Mathf.Lerp(1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(39,71,Mathf.Abs(fold))),lengthWeight);
                        reveal=Mathf.Min(reveal,Mathf.Max(0,eagle.CoverHeadroom(eye,q,anchor,carry+across)));
                    }
                    carry+=across+eye.up*reveal;
                }
            }
            CoverPitchChange=GroundGun?Vector3.Angle(Vector3.up,q*(eagleSelected?eagle.BoreForward:trackHeading))-
                Vector3.Angle(Vector3.up,incomingBore):0;
            if(!GroundGun&&eagleSelected&&Selected>=12&&!owner.FitThirdPersonShot&&!Busy&&Aim<.15f&&Mathf.Abs(fold)>4){
                // Keep a glimpse of the receiver below the sightline in a
                // deep tuck. Do not pull a weapon through a stair to do so.
                // The tread and wall constraints below still run last.
                var eye=camera.transform;
                var local=Quaternion.Inverse(eye.rotation)*(anchor+carry-eye.position);
                float inFront=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.041f,.085f,local.z));
                float fade=inFront*(1-Mathf.SmoothStep(0,1,Aim/.15f));
                float amount=fade*Mathf.SmoothStep(0,1,Mathf.InverseLerp(41,72,Mathf.Abs(fold)));
                float edge=Mathf.Max(.03f,local.z)*Mathf.Tan(.5f*camera.fieldOfView*Mathf.Deg2Rad);
                bool optical=IsSniper(Selected);
                float width=Mathf.Clamp(edge*camera.aspect*.72f,.059f,.139f);
                var inward=eye.right*(amount*Mathf.Clamp(width-local.x,-.067f,0));
                float target=Mathf.Max(optical?.113f:.092f,.88f*edge+.019f);
                float reveal=amount*Mathf.Clamp(-target-local.y,0,owner.Prone?.088f:.116f);
                if(optical&&owner.Prone){
                    float limit=eagle.CoverHeadroom(eye,q,anchor,carry+inward);
                    float safe=Mathf.Max(0,anchor.y+carry.y-owner.transform.position.y-.087f);
                    float guarding=fade*Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,17,Mathf.Abs(fold)));
                    reveal=Mathf.Min(reveal,Mathf.Max(-Mathf.Min(.051f,safe),limit)*guarding);
                }
                carry+=inward+eye.up*reveal;
            }
            var tipPoint=anchor+carry+q*(muzzle-anchor);
            Vector3 pivot=WeaponRoot.position;
            bool treads=owner.Prone&&!Busy&&Aim<.15f&&(crawl>.001f||AtCover);
            if(treads)penetration=FollowTreads(anchor+carry,tipPoint,dt,ref q);
            else barrelRise=barrelRate=0;
            float pressure=Mathf.Clamp01(penetration*56)*crawl;
            float knock=wasTouching?Mathf.Clamp01(Mathf.Abs(oldHeight-penetration)*80):1;
            oldHeight=penetration;wasTouching=pressure>0;
            disturbance=Mathf.Max(disturbance*Mathf.Exp(-dt*17),knock*pressure);
            float lift=Mathf.Min(flagSelected?.157f:.085f,penetration)*(treads?1:crawl);
            groundLift=Mathf.SmoothDamp(groundLift,lift,ref groundVelocity,.035f,3,dt);
            if(lift>groundLift+.008f){groundLift=lift-.008f;groundVelocity=0;}
            if(weighted||treads||crawl>0||Mathf.Abs(fold)>.005f||tuck.sqrMagnitude>1e-8f||!Busy&&(block>.0001f||high>.0001f)){
                // Offset the assembled prop before the hands sample their grips.
                var shift=owner.transform.right*(.008f*Mathf.Sin(stroke)*crawl)
                    +owner.transform.forward*(.013f*Mathf.Cos(stroke)*crawl)
                    +Vector3.up*(groundLift+.004f*disturbance+.0017f*pressure*Mathf.Sin(31*stroke)+.004f*crawl*Mathf.Sin(2*stroke));
                shift+=carry;
                if(AtCover||owner.Prone){
                    var clearance=CoverShift(anchor+shift,anchor+q*(muzzle-anchor)+shift,flagSelected?.066f:.035f);
                    shift+=clearance;
                }
                Vector3 MoveContact(Vector3 point)=>anchor+q*(point-anchor)+shift;
                WeaponRoot.SetPositionAndRotation(MoveContact(pivot),q*WeaponRoot.rotation);
                if(!eagleSelected&&!flagSelected)ReadTrack(Current);
                if(!eagleSelected&&!flagSelected&&supportHand is ValleyHandContact h)
                    supportHand=new ValleyHandContact(MoveContact(h.Point),q*h.Rotation,h.Weight,h.Anchored,h.IndexPad.HasValue?MoveContact(h.IndexPad.Value):null);
            }
            if(eagleSelected||flagSelected)return;
            var gear=Current;
            if(selected==Smg){
                SettleGlass(gear,dt);
                return;
            }
            float step=owner.Prone?stroke:clock*(9.2f+pace*2.2f);
            // Rolling slack is separate from whole-car rattle. A tilted
            // feed puts the wheels under load, then they coast to rest.
            if(gear.wheels!=null){
                float slope=Vector3.Dot(gear.root.forward,Vector3.down);
                float rock=observing?Mathf.Sin(lookAt*Mathf.PI*4)*.64f:0;
                float drive=Mathf.Clamp(.44f*slope-.19f*inertial.y+rock-.14f*loadVelocity.y,-1,1);
                gear.roll=Mathf.SmoothDamp(gear.roll,.35f*drive,ref gear.rollRate,.092f,6,dt);
            }
            Vector2 load=new Vector2(-turn/340f+.36f*pace*Mathf.Sin(step),-accel*.074f+.45f*pace*Mathf.Cos(step*2));
            inertial=Vector2.SmoothDamp(inertial,Vector2.ClampMagnitude(load,1),ref loadVelocity,.069f,20,dt);
            for(int i=0;i<gear.slots.Length;i++){
                var car=gear.slots[i];
                if(!car.gameObject.activeInHierarchy&&(selected!=Rifle||i>=gear.loaded.cars.Count))continue;
                // RenderCartridge and RenderRifle restore the authored slot every frame.
                // Keep the feed mouth locked when the next car is already entering the rail.
                float slack=i==0&&cycle?0:Mathf.Lerp(.64f,1,(i*7%11)/10f);
                if(gear.wheels!=null&&car.gameObject.activeInHierarchy)gear.wheels[i].Roll(gear.roll*slack);
                float bounce=Mathf.Max(0,Mathf.Sin(step*2-i*.37f))*pace;
                float rise=Mathf.Clamp01(.54f*bounce+.4f*inertial.magnitude+.61f*disturbance);
                var local=new Vector3(.0013f*inertial.x,.0019f*rise,.00066f*inertial.y)*slack;
                car.position+=car.parent.TransformDirection(local);
                car.localRotation*=Quaternion.Euler(new Vector3(inertial.y*.78f,inertial.x*1.32f,-inertial.x*1.56f)*slack);
                CarDeflection=Mathf.Max(CarDeflection,local.magnitude);
            }
            // A loose miniature settles on the downstroke, not continuously
            // while walking. Keep sharp turns audible without a looping bed.
            if(!Busy&&!observing&&priorDeflection>=.0011f&&CarDeflection<.0011f&&clock>=rattleTime){
                sound.Touch.Cue(Selected,"Jostle");
                rattleTime=clock+.34f;
            }
            priorDeflection=CarDeflection;
        }

        // The glass centres occupy a staggered column. Roll the ribbons
        // in counter-rotation about the neighbouring contact. Moving their
        // centres here would drive 16 mm spheres through each other or move
        // the feed off the elevator. RenderCartridge restores the rest pose.
        void SettleGlass(Launcher gear,float dt){
            if(Busy||!gear.magazine.gameObject.activeInHierarchy){
                gear.roll=gear.rollRate=0;
                return;
            }
            if(!observing&&Mathf.Abs(gear.roll)+Mathf.Abs(gear.rollRate)<.0002f){
                gear.roll=gear.rollRate=0;
                return;
            }
            float lean=observing?Vector3.Dot(gear.magazine.right,Vector3.down):0;
            gear.roll=Mathf.SmoothDamp(gear.roll,lean*.24f,ref gear.rollRate,.111f,2.2f,dt);
            float degrees=gear.roll*Mathf.Rad2Deg;
            if(Mathf.Abs(degrees)<.008f)return;
            for(int i=0;i<gear.slots.Length;i++){
                var bead=gear.slots[i];
                if(!bead.gameObject.activeSelf)continue;
                float coupling=(i%2==0?1:-1)*(.93f-.013f*i);
                bead.localRotation=Quaternion.AngleAxis(degrees*coupling,Vector3.forward)*bead.localRotation;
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
            var start=ValleyGearAssets.Point(gear.model.railStart);
            var end=ValleyGearAssets.Point(gear.model.muzzle);
            var at=Vector3.Lerp(start,end,travel*travel);
            var orientation=BendToyLip(end-start,ToyLip(gear),travel*travel,ref at);
            Assets.ChangeMesh(gear.railCar.GetComponent<MeshFilter>(),selected==Smg?gear.model.looseCars[cart.cars[0]]:Assets.Data.carIds[cart.cars[0]]);
            var size=selected==Pistol ? Mathf.Lerp(1,gear.model.scale,travel) : gear.model.scale;
            new Pose(at,orientation,size).Apply(gear.railCar);
            if(selected==Smg)FitGlass(gear.railCar);
            else gear.onRail.Roll((at.z-ValleyGearAssets.Point(gear.model.railStart).z)/(.0069f*Mathf.Max(.1f,size)));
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
            if(ValleyNajinAssets.Available && (!cycle||GroundGun) && sightWeight<.995f && selected!=Pistol)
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
            Pistol => GreenRear,
            Smg => BlueRear,
            _ => Vector3.zero
        });
        internal Vector3 FrontSight => Current.root.TransformPoint(selected switch
        {
            Rifle => new Vector3(0,.134f,1.249f),
            Pistol => GreenFront,
            Smg => BlueFront,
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
            toySurface=false;
            if(sightWeight<=.001f)return;
            var distance=gear.model.reach;
            var ahead=Vector3.Dot(trackExit-sightRay.origin,sightRay.direction);
            if(Physics.Raycast(sightRay,out var hit,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(hit.distance<=ahead+.11f) nearObstruction=hit;
                else if(hit.distance>ahead+.50f){distance=hit.distance;toySurface=true;}
            }
            var focus=sightRay.GetPoint(distance);
            toyMark=focus;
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
        int exitFrame=-1,launchMeasuredFrame=-1;
        Vector3 exitDirection;
        bool alongBore;
        internal Ray MeasuredExit {get;private set;}
        internal float MeasuredExitAngle {get;private set;}
        internal Collider ExitBlocker {get;private set;}
        // Read back the central projectile after Obstructed has applied its
        // actual collision response. No second ray or simulated bounce.
        internal Ray ExitResponse {get;private set;}
        RaycastHit? doorStop;
        Transform exitAnchor;
        Vector3 exitLocal,originalAxis,focusPoint;
        Projectile_RocketFlagCase pendingRocket;
        internal int ExitSamples;
        internal float LastExitShift,LastExitError,LastExitLipError;
        internal void TrackExit(Transform anchor,Vector3 origin,Vector3 axis,Vector3 focus,
            ValleyToyCar pellet,Projectile_RocketFlagCase rocket=null){
            if(!SeatAtPose)return;
            if(exitFrame!=Time.frameCount){
                pendingPellets.Clear();
                pendingRocket=null;
                exitFrame=Time.frameCount;
                exitAnchor=anchor;
                exitLocal=anchor.InverseTransformPoint(origin);
                originalAxis=axis.normalized;
                alongBore=FreeBore&&!rocket;
                exitDirection=anchor.InverseTransformDirection(originalAxis);
                ExitBlocker=null;ExitResponse=default;
                focusPoint=focus;
                LastExitShift=LastExitError=LastExitLipError=0;
            }
            if(pellet)pendingPellets.Add(pellet);
            if(rocket)pendingRocket=rocket;
        }
        internal void FinishLaunchPose(){
            if(exitFrame!=Time.frameCount||!exitAnchor)return;
            exitFrame=-1;
            var origin=exitAnchor.TransformPoint(exitLocal);
            var delta=focusPoint-origin;
            var turn=alongBore?Quaternion.FromToRotation(originalAxis,exitAnchor.TransformDirection(exitDirection)):
                Vector3.Dot(delta,originalAxis)>.01f?Quaternion.FromToRotation(originalAxis,delta):Quaternion.identity;
            if(doorStop is RaycastHit wallFace){
                // The unturned grip sweep is only a pose constraint. Never
                // bounce at its old contact around the side of a thin post.
                var finalRay=new Ray(origin,turn*originalAxis);
                doorStop=null;
                if(wallFace.collider&&wallFace.collider.Raycast(finalRay,out var front,1.6f)){
                    if(Physics.Raycast(finalRay,out var nearer,front.distance,owner.interactionMask,QueryTriggerInteraction.Ignore))
                        front=nearer;
                    doorStop=front;
                }
            }
            if(pendingRocket){
                LastExitShift=Vector3.Distance(pendingRocket.NosePoint,origin);
                pendingRocket.SeatAtExit(origin,turn,exitAnchor.lossyScale);
                LastExitError=Vector3.Distance(pendingRocket.NosePoint,origin);
                LastExitLipError=Vector3.Distance(pendingRocket.NosePoint,flagCase.Muzzle);
                ExitSamples++;
            }
            foreach(var shot in pendingPellets){
                if(!shot)continue;
                LastExitShift=Mathf.Max(LastExitShift,Vector3.Distance(shot.transform.position,origin));
                if(!shot.SeatAtExit(origin,turn))continue;
                bool central=launchMeasuredFrame!=Time.frameCount;
                if(central){
                    launchMeasuredFrame=Time.frameCount;
                    MeasuredExit=new Ray(shot.transform.position,shot.Velocity.normalized);
                    var bore=eagleSelected?eagle.BoreForward:(origin-Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.railStart))).normalized;
                    MeasuredExitAngle=Vector3.Angle(bore,MeasuredExit.direction);
                }
                LastExitError=Mathf.Max(LastExitError,Vector3.Distance(shot.transform.position,origin));
                ExitSamples++;
                if(eagleSelected){
                    LastExitLipError=Mathf.Max(LastExitLipError,Vector3.Distance(shot.transform.position,eagle.LastLip));
                    if(eagle.AlignRay(origin,turn*originalAxis,shot,doorStop) is Collider wall)ExitBlocker=wall;
                }
                else{
                    var mouth=Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.muzzle));
                    LastExitLipError=Mathf.Max(LastExitLipError,Vector3.Distance(shot.transform.position,mouth));
                    LastMuzzle=trackExit=origin;
                    LastLaunch=LastRailHeading=trackHeading=turn*originalAxis;
                    trackStart=Current.root.TransformPoint(ValleyGearAssets.Point(Current.model.railStart));
                    if(Line(camera.transform.position,trackStart,out var hit)||Line(trackStart,origin,out hit)){
                        ExitBlocker=hit.collider;shot.Obstructed(hit);
                    }else if(doorStop is RaycastHit face){
                        ExitBlocker=face.collider;shot.Obstructed(face);
                    }else if(nearObstruction is RaycastHit wall&&wall.distance<Vector3.Distance(camera.transform.position,origin)){
                        ExitBlocker=wall.collider;shot.Obstructed(wall);
                    }
                }
                if(central&&ExitBlocker&&shot)
                    ExitResponse=new Ray(shot.transform.position,shot.AtRest?Vector3.zero:shot.Velocity);
            }
            pendingPellets.Clear();
            pendingRocket=null;
        }

        void Launch(int color)
        {
            var gear=Current;
            LastMuzzle=trackExit;
            LastLaunch=trackHeading;
            LastRailHeading=gear.railCar.forward;
            shots++;Recoil();
            sound.PersonalCue("shot-"+gear.model.kind,.89f);
            sound.Touch.Cue(Selected,"Shot",sound.ListenerSheltered,Ammo==0);
            var projectile=CreateProjectile(color,trackExit,trackHeading*gear.model.speed,gear.model.drag,
                // The detached projectile is unit scale, independent of hands and outfit.
                selected==Smg?1f:gear.railCar.lossyScale.x/gear.root.localScale.x,false,selected==Smg);
            TrackExit(gear.root,trackExit,trackHeading,trackFocus,projectile);
            if(SeatAtPose)return;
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
            if(source==Current.cap)looseCap=collider;
            else looseCassette=collider;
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
