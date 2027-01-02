using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        internal readonly int field;
        internal const int FirstField=18,LastField=Model700;
        internal const int FAL=18, M60=35, Pecheneg=36, FN2000=37, SCAR=38, MP7=39, TEC9=40;
        internal const int M16=20, G11=41, FFAR=42, Model700=43;
        internal static bool IsSeries(int id)=>id is G11 or FFAR or Model700;
        internal bool SeriesGun=>IsSeries(field);
        internal bool FactoryScan=>ServiceGun||SeriesGun;
        internal static bool IsBurst(int id)=>id is M16 or G11;
        internal bool ThreeShot=>IsBurst(field);
        bool SingleFeed=>field is 19 or Model700;
        internal static bool IsServiceGun(int id)=>id is FN2000 or SCAR or MP7 or TEC9;
        internal bool ServiceGun=>IsServiceGun(field);
        internal static bool IsBeltGun(int id)=>id is M60 or Pecheneg;
        internal static bool IsFieldItem(int id)=>id is >=FirstField and <=32 || IsBeltGun(id)||IsServiceGun(id)||IsSeries(id);
        internal static bool IsFirearm(int id)=>id is >=6 and <=15 or >=FirstField and <=29 || IsBeltGun(id)||IsServiceGun(id)||IsSeries(id);
        internal bool BeltFed=>IsBeltGun(field);
        internal readonly struct Profile
        {
            internal readonly string asset;
            internal readonly float tip,well,fore,period;
            internal readonly int capacity;
            internal Profile(string name,float muzzle,float magazine,float end,int rounds,float seconds){
                asset=name;tip=muzzle;well=magazine;fore=end;capacity=rounds;period=seconds;
            }
        }
        static readonly Profile[] fieldData={
            new Profile("FAL",0.79f,0.106f,0.48f,20,0.11f),
            new Profile("Kar98",0.83f,0.04f,0.46f,5,1.32f),
            new Profile("M16",0.71f,0.105f,0.46f,20,0.095f),
            new Profile("MP5",0.356f,0.104f,0.29f,30,0.079f),
            new Profile("ACR",0.63f,0.105f,0.422f,30,0.093f),
            new Profile("AK74U",0.415f,0.11f,0.31f,30,0.096f),
            new Profile("AKM",0.66f,0.11f,0.39f,30,0.105f),
            new Profile("AUG",0.32f,-0.132f,0.22f,30,0.089f),
            new Profile("AWM",0.92f,0.107f,0.47f,5,1.45f),
            new Profile("Barrett",1.04f,0.11f,0.51f,10,0.46f),
            new Profile("M4",0.722f,0.11f,0.355f,7,0.34f),
            new Profile("CheyTac",1.02f,0.104f,0.48f,7,1.53f),
        };
        // Keep the equipment identities of kits 30–32 and melee 33–34 stable.
        static readonly Profile m60Profile=new("M60",.77608f,.052f,.258f,100,.109f);
        static readonly Profile pechenegProfile=new("Pecheneg",.77936f,.215f,.365f,100,.092f);
        static readonly Profile fnProfile=new("FN2000",.36024f,-.13179f,.139f,30,60f/850);
        static readonly Profile scarProfile=new("SCAR",.61138f,.124456f,.311f,20,60f/600);
        static readonly Profile mpProfile=new("MP7",.276566f,-.003509f,.177f,40,60f/950);
        static readonly Profile tecProfile=new("TEC9",.2545f,.098266f,.155f,21,.121f);
        static readonly Profile g11Profile=new("G11",.42975f,.212f,.212f,48,.030f);
        static readonly Profile ffarProfile=new("FFAR",.430132f,-.169f,.162f,30,.067f);
        static readonly Profile remProfile=new("Remington",.85303f,.142f,.260f,4,1.28f);
        static Profile ProfileFor(int id)=>id switch{
            FN2000=>fnProfile,SCAR=>scarProfile,MP7=>mpProfile,TEC9=>tecProfile,
            G11=>g11Profile,FFAR=>ffarProfile,Model700=>remProfile,
            M60=>m60Profile,Pecheneg=>pechenegProfile,_=>fieldData[id-FirstField]};
        internal static string FieldName(int id)=>id switch{
            G11=>"H&K G11",Model700=>"REMINGTON MODEL 700",
            30=>"MAGIC WAND",31=>"BREAD BANK",32=>"PIG TIMER",19=>"KAR98",27=>"BARRETT .50",28=>"BENELLI M4",29=>"CHEYTAC",Pecheneg=>"PECHENEG",TEC9=>"TEC-9",_=>ProfileFor(id).asset};
        Profile Spec=>ProfileFor(field);
        static bool HasFieldScope(int id)=>id is 19 or 26 or 27 or 29 or G11 or Model700;
        internal bool Scoped=>HasFieldScope(field);
        internal bool Manual=>field is 19 or 26 or 29 or Model700;
        internal bool Selective=>field is FFAR or 21 or 22 or 23 or 24 or 25 or FN2000 or SCAR or MP7;
        bool Long=>BeltFed||FactoryScan||field>=FirstField&&field<=29&&field!=28;
        internal ValleyThrowKit kit;
        MeshRenderer scopeBody;
        internal float LoadGrip=>handLoad;
        internal float OperatingGrip=>boltReach;
        // Right-side controls sit on the far side of the receiver from the
        // supporting palm. Let it settle under the fore-end before the other
        // hand lifts. The short reach is used only for the empty change.
        bool RightService=>field is 23 or 24 or 27;
        // Wait for the wrist to clear the forward lip before returning
        // the knuckles to the handguard. The support grip follows the
        // same release weight as the off-line trajectory.
        static float SupportReturn(float t)=>Window(t,.65f,.714f,.744f,.839f);
        float ServiceWidth=>field switch{27=>.042f,26 or 29=>.033f,19=>.032f,_=>.029f};
        Vector3 ClearKnuckles(float amount,float side){
            // The CMC and folded fingers clear the rail before closing around
            // the knob. Zero position and velocity offsets at both contacts.
            var arc=4*amount*(1-amount);
            return root.TransformVector(new Vector3(side*(RightService?.056f:.035f),.014f,.013f)*(arc*arc));
        }
        // The eye stays on the scope while the action cycles and rounds are replenished.
        internal float SightAlignment=>Manual&&!Scoped
            ?aim*(1-.72f*Window(1-kick/CycleTime,.14f,.29f,.78f,.94f)):aim;
        Transform handle,fieldSpring,fieldFollower;
        static float FeedHeight(int id)=>id==25?.186f:HasFieldScope(id)?.08f:id is 21 or 23 or 24?.153f:id==18?.108f:.131f;
        float FieldHeight=>FeedHeight(field);
        float FieldPitch=>Mathf.Min(.0057f,(FieldHeight-.012f)/Capacity);
        // The former inspection strip ran outside the walls of the new
        // closed magazines. Retain the articulated follower and only the
        // top visible ball. Reserve rounds stay in the magazine count.
        Vector3 feedMouth;
        float feedStroke;
        void BuildFieldMagazine(){
            if(!insertView){
                // The original 18 includes its own complete moving body.
                feedMouth=new Vector3(0,.0309f,Spec.well);
                feedStroke=Mathf.Max(.01f,FieldHeight-.011f);
            }
            foreach(var mesh in PartsFor("Uzi/Uzi")){
                if(mesh.name=="Follower")fieldFollower=Node(mag,"Follower",mesh.sharedMesh,"Orange");
                if(mesh.name=="Spring")fieldSpring=Node(mag,"Spring",mesh.sharedMesh,"Steel");
            }
            rounds[0]=Node(mag,"BB",pellet);
            rounds[0].localScale=Vector3.one*(FieldPitch/.006f);
            rounds[0].localPosition=feedMouth;
            fieldSpring.localPosition=feedMouth-Vector3.up*(feedStroke+.004f);
            if(insertView){
                InternalPart(rounds[0].GetComponent<MeshRenderer>());
                InternalPart(fieldFollower.GetComponent<MeshRenderer>());
                // This solid moulding has no inspection slot.
                fieldSpring.GetComponent<MeshRenderer>().forceRenderingOff=true;
            }
            // Centre the inspection strip inside the wall. The ball and
            // follower come into view only as the magazine tips down.
            UpdateFieldFeed(Capacity);
        }
        void UpdateFieldFeed(int count){
            if(lastCount==count)return;
            rounds[0].gameObject.SetActive(count>0);
            float used=Mathf.Min(feedStroke,count*FieldPitch);
            fieldFollower.localPosition=feedMouth+Vector3.up*(.0006f-used);
            float span=fieldFollower.localPosition.y-fieldSpring.localPosition.y-.0015f;
            fieldSpring.localScale=new Vector3(.81f,span/.098f,.81f);
            lastCount=count;
        }
        float supportReach,boltReach,handLoad,coverOpen,cartridgeReach;
        bool authoredKnob,clipContinuation;
        Vector3 loadPoint=>mag.TransformPoint(MagazinePalm(field));
        Vector3 handlePoint=>handle.TransformPoint(handleAnchor);
        Vector3 handleAnchor;
        bool emptyStart;
        float ChangeSeconds=>SeriesGun?SeriesSeconds:ServiceGun?ServiceTime:BeltFed?BeltServiceLength:field==19?(clipContinuation?.84f:1.15f):field==25?2.58f:field==27?2.54f:Manual?2.21f:field==21?2.36f:2.12f;
        static float Window(float t,float a,float b,float c,float d)=>Ease(t,a,b)*(1-Ease(t,c,d));

        // The prop and the captured hand must cross the same stations. Keep
        // the path in receiver space so live recoil affects both together.
        static Pose CapturedFieldPose(int id,float t){
            var well=new Vector3(0,.021f,ProfileFor(id).well);
            float withdraw=Window(t,id==21?.26f:.16f,.36f,.5f,.65f);
            float stow=Window(t,.325f,.425f,.438f,.54f);
            float rock=Window(t,.158f,.245f,.59f,.65f);
            float pitch=id switch{
                18=>11*rock+5*withdraw,23=>16*rock+8*withdraw,24=>14*rock+12*withdraw,
                25=>-19*withdraw,21=>3*withdraw,20=>4*withdraw,22=>6*withdraw,
                26=>-6*withdraw,27=>-10*withdraw,29=>-4*withdraw,_=>7*withdraw};
            float bank=id switch{25=>12,27=>-4,21=>-6,_=>-9};
            var turn=Quaternion.Euler(pitch,-22*stow,bank*withdraw);
            var at=well-turn*well+Vector3.down*(FeedHeight(id)+.025f)*withdraw
                +new Vector3(-.108f,-.224f,-.065f)*stow;
            return new Pose(at,turn);
        }
        string FieldPaint(string key)=>key switch{
            "Optic" or "Ocular"=>"Grip",
            "Reticle"=>"Bore",
            "Stock" or "Pump" when field==18=>"Oiled walnut",
            "Stock" or "Pump" when field is 19 or 24=>"Walnut",
            "Stock" or "Pump" or "Frame" when field is 25 or 26=>"Olive",
            "Handle" when field==25=>"Khaki",
            "Mag" when field==25=>"OliveMetal",
            "Mag" when field==23=>"Olive",
            "Handle" or "Mag"=>"Inset",
            _=>key
        };
        // Authored in the player's local presentation frame. The wrist rolls
        // precede the actual weight transfer. These angles are independent of
        // trigger, ballistics and the world-space muzzle socket.
        Vector3 ReloadAttitude(float phase){
            if(SeriesGun)return SeriesAttitude(phase);
            if(ServiceGun)return ServiceAttitude(phase);
            if(BeltFed)return BeltAttitude(phase);
            var attitude=field switch{
                18=>new Vector3(-28,-21,29), 19=>new Vector3(-21,-18,-34),
                20=>new Vector3(-28,-22,31), 21=>new Vector3(-25,-26,35),
                22=>new Vector3(-24,-21,27), 23=>new Vector3(-30,-10,18),
                24=>new Vector3(-17,-29,34), 25=>new Vector3(-23,-16,-43),
                26=>new Vector3(-15,-20,42), 27=>new Vector3(-36,-9,54),
                29=>new Vector3(-32,-12,47), _=>new Vector3(-18,-19,23)
            };
            float load=Raise(phase);
            float turn=Window(phase,.018f,.156f,.764f,.97f);
            float back=Window(phase,.22f,.36f,.46f,.62f);
            float settle=Window(phase,.60f,.658f,.71f,.826f);
            return new Vector3(attitude.x*load-3.1f*back+2.7f*settle,attitude.y*turn+3.6f*back,
                attitude.z*turn+(field==25?-1:1)*(4.4f*back-3.4f*settle));
        }
        static readonly bool StockRelief=System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),"--standard-relief")>=0;
        void FieldPose(float t,float gait){
            ScanVisibility();
            if(SeriesGun){SeriesPose(t,gait);return;}
            if(ServiceGun){ServicePose(t,gait);return;}
            if(BeltFed){BeltPose(t,gait);return;}
            if(shoulderLoop)shoulderLoop.enabled=viewpoint&&viewpoint.ThirdPerson;
            float lift=Raise(t);
            float hand=Manual?Window(1-kick/CycleTime,.14f,.29f,.78f,.94f):0;
            float ads=SightAlignment;
            // In ADS the eyepiece frames the magnified view and physical reticle.
            if(scopeBody)scopeBody.enabled=ads<.94f||viewpoint&&viewpoint.ThirdPerson;
            var idle=new Vector3(.076f+.003f*Mathf.Sin(gait),-.16f+.003f*Mathf.Cos(gait),field==25?.366f:.265f);
            var pose=Vector3.Lerp(idle,new Vector3(0,Scoped?-.135f:-.125f,Scoped?.369f:.272f),ads);
            var present=field switch{
                19=>new Vector3(-.038f,.038f,.037f),
                21=>new Vector3(.012f,.049f,.083f),
                23=>new Vector3(.047f,.050f,.044f),
                24=>new Vector3(.018f,.065f,.053f),
                25=>new Vector3(.052f,.036f,.063f),
                26=>new Vector3(-.006f,.033f,.011f),
                27=>new Vector3(-.037f,.022f,.024f),
                29=>new Vector3(-.024f,.021f,.025f),
                _=>new Vector3(.033f,.058f,.046f)
            };
            float take=Window(t,.145f,.32f,.49f,.67f);
            pose+=present*lift+new Vector3(.04f,-.31f,-.12f)*(1-draw)
                +new Vector3(-.007f,.009f,.006f)*take;
            // The imported elevation turrets extend up to 214 mm above
            // the rig axis. Keep the whole assembly off the reticle until
            // the eye is nearly on-axis. Drop it again to work the bolt.
            // Scope, forearm targets and actual muzzle remain rigidly coupled.
            float loose=Scoped&&!StockRelief&&!owner.FitThirdPersonShot?
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.96f,ads)))*(1-.76f*lift):0;
            pose+=new Vector3(.049f,-.042f,.024f)*loose;
            root.localPosition=pose/rigScale;
            root.localRotation=Quaternion.Euler(ReloadAttitude(t)+
                new Vector3(-5*(1-ads)-24*(1-draw)+3.46f*loose,-8*(1-ads)+2*loose,-10*hand));
            if(!owner.Bicycle&&draw>.95f&&owner.hands!=null){
                var eye=owner.view.transform;
                var offset=eye.InverseTransformDirection(owner.hands.WeaponLeft.GripReachCorrection(eye,Contact(true,false)));
                offset.x*=1-aim;offset.y*=1-aim;
                root.localPosition+=Vector3.ClampMagnitude(offset,.06f)/rigScale;
            }
        }
        void FieldMotion(float dt,int count,float t){
            if(SeriesGun){SeriesMotion(dt,count,t);return;}
            if(ServiceGun){ServiceMotionStep(dt,count,t);return;}
            if(BeltFed){BeltMotion(dt,count,t);return;}
            float cycle=1-kick/CycleTime;
            // Synchronize the visible breech with each animation family.
            // The lock/unlock interval is nested inside the lifted handle.
            float pull=field switch{
                19=>Window(cycle,.35f,.48f,.57f,.7f),
                26=>Window(cycle,.36f,.51f,.55f,.69f),
                29=>Window(cycle,.35f,.5f,.54f,.7f),
                21=>Window(cycle,0,.20f,.26f,.77f),
                18=>Window(cycle,.035f,.24f,.34f,.83f),
                20=>Window(cycle,.025f,.22f,.28f,.81f),
                22=>Window(cycle,.03f,.23f,.30f,.84f),
                23=>Window(cycle,0,.255f,.32f,.865f),
                24=>Window(cycle,0,.27f,.33f,.89f),
                25=>Window(cycle,.045f,.25f,.32f,.85f),
                27=>Window(cycle,.08f,.29f,.35f,.84f),
                _=>Window(cycle,0,.24f,.31f,.86f)};
            float lift=Manual?Window(cycle,.24f,.35f,.7f,.82f):0;
            bool slap=field==21&&t>0;
            float rack=slap?Window(t,.08f,.14f,.86f,.885f):Window(t,.79f,.86f,.88f,.94f);
            bool charge=emptyStart||Manual||field==21;
            boltReach=Manual?Window(cycle,.13f,.25f,.82f,.98f):0;
            float grip=charge?Window(t,.71f,.79f,.94f,1):0;
            if(slap)grip=Window(t,.01f,.075f,.14f,.21f)+Window(t,.71f,.82f,.88f,.94f);
            if(Manual){boltReach=Mathf.Max(boltReach,grip);lift=Mathf.Max(lift,grip);}
            if(RightService&&charge){
                boltReach=Window(t,.674f,.786f,.922f,.996f);
                grip=0;
            }
            if(charge)pull=Mathf.Max(pull,rack);
            if(count==0&&!Manual&&field is not (21 or 23 or 24)){
                // Blend out the latched state as the reload animation takes over.
                float held=Ease(cycle,0,.25f)*(1-Ease(t,.88f,.94f));
                pull=Mathf.Max(pull,held);
            }
            cartridgeReach=0;
            if(field==19&&t>0){
                // The firing hand goes up to the handle, gathers the visible
                // round from the side and returns to the handle. Keep the left
                // palm planted. Between consecutive rounds the action stays open.
                bool begin=!clipContinuation||npc;
                bool finish=npc||stoppingService||count+1>=Capacity||reserve<=1;
                lift=(begin?Ease(t,.096f,.19f):1)*(finish?1-Ease(t,.821f,.937f):1);
                pull=(begin?Ease(t,.151f,.245f):1)*(finish?1-Ease(t,.718f,.847f):1);
                boltReach=Window(t,0,.107f,.898f,1);
                cartridgeReach=Window(t,.214f,.348f,.611f,.738f);
            }
            // Visual travel is fitted to the individual game meshes.
            float distance=field switch{18=>.072f,19=>.087f,20=>.064f,21=>.051f,22=>.058f,23=>.061f,
                24=>.067f,25=>.062f,26=>.096f,27=>.106f,29=>.104f,_=>.059f};
            slide.localPosition=Vector3.back*pull*distance;
            if(field==27){
                float pulse=Window(cycle,0,.11f,.155f,.46f);
                barrelGroup.localPosition=Vector3.back*(.016f*pulse);
            }
            if(portCover){
                // The stamped cover stays down after the first visible action.
                if(pull>.001f||coverOpen>0)coverOpen=Mathf.MoveTowards(coverOpen,1,dt*12);
                var pin=new Vector3(.027f,.044f,.068f);
                portCover.localRotation=Quaternion.Euler(0,0,-163*Mathf.SmoothStep(0,1,coverOpen));
                portCover.localPosition=pin-portCover.localRotation*pin;
            }
            var pivot=authoredKnob?field switch{
                19=>new Vector3(.001f,.065f,.026f),
                26=>new Vector3(.002f,.062f,.055f),
                _=>new Vector3(.001f,.067f,-.007f)}:new Vector3(0,.069f,.014f);
            // Rotate the MP5 grip up into its resting notch only after the
            // rearward stroke. Release the rotation before the return travel.
            if(field==21){
                pivot=new Vector3(0,.073f,.21f);
                lift=Window(t,.14f,.185f,.812f,.86f);
            }
            if(field!=27){
                float roll=field switch{21=>-48,19=>84,26=>60,29=>59,_=>0};
                handle.localRotation=Quaternion.Euler(0,0,roll*lift);
                // The visible knob follows the carrier on the AK family. The
                // non-reciprocating handles stay with the hand on a reload.
                handle.localPosition=pivot-handle.localRotation*pivot+((Manual||field is 23 or 24)?slide.localPosition:Vector3.back*rack*(charge?distance:0));
            }
            // Centres of the existing mesh knobs on the three FBX variants.
            handleAnchor=authoredKnob?field switch{
                19=>new Vector3(.0397f,.0187f,.0272f),
                26=>new Vector3(.0456f,.0331f,.0383f),
                _=>new Vector3(.0744f,.0181f,-.0073f)}:field==27?new Vector3(.047f,.062f,.096f):field==20?new Vector3(-.021f,.081f,-.088f):Manual?new Vector3(.064f,.033f,-.011f):
                new Vector3(field is 23 or 24?.052f:-.052f,.074f,field==25?.176f:field==21?.21f:field is 20 or 22?-.048f:.09f);
            // Keep the crown of the curved Blender trigger pinned. The AUG shoe slides instead.
            float squeeze=1-Ease(CycleTime-kick,Mathf.Min(.027f,CycleTime*.3f),Mathf.Min(.14f,CycleTime*.92f));
            var crown=TriggerPivot(new Vector3(0,.028f,.026f));
            trigger.localRotation=Quaternion.Euler(field==25?0:18*squeeze,0,0);
            trigger.localPosition=field==25?Vector3.back*(squeeze*(Automatic?.005f:.0025f)):
                crown-trigger.localRotation*crown;
            bool single=field==19;
            handLoad=single?0:Window(t,slap?.155f:.015f,slap?.26f:.155f,.65f,.75f);
            supportReach=Manual?0:grip;
            if(single){
                float feed=Ease(t,.352f,.611f);
                float arc=4*feed*(1-feed);
                var pinch=new Vector3(0,.061f,.044f);
                var round=Vector3.Lerp(new Vector3(.133f,.103f,-.004f),new Vector3(.008f,.069f,.084f),feed);
                round+=new Vector3(.008f,.041f,.009f)*arc;
                mag.localRotation=Quaternion.Euler(8*(1-feed),-20*(1-feed),-8*arc);
                mag.localPosition=round-mag.localRotation*pinch;
                mag.gameObject.SetActive(t>.318f&&t<.615f);
            }else{
                PoseMagazine(t);
                UpdateFieldFeed(t>.43f?(npc?Capacity:Mathf.Min(Capacity,count+reserve)):count);
            }

            // The continuous action stays open during a multi-round refill.
            // Crossings are checked against animation phase, not wall time.
            if(t>lastPhase&&field==19){
                void FittedAt(float mark,string key){
                    if(lastPhase<mark&&t>=mark)Cue(key);
                }
                if(!clipContinuation||npc){
                    FittedAt(.114f,"Lift");
                    FittedAt(.205f,"SlideOut");
                }
                FittedAt(.39f,"Fabric");
                FittedAt(.546f,"Strip");
                if(npc||stoppingService||count+1>=Capacity||reserve<=1)FittedAt(.782f,"Rack");
            }else if(t>lastPhase){
                float latch=UnlatchAt(field);
                if(lastPhase<latch&&t>=latch)Cue("Latch");
                if(lastPhase<.4f&&t>=.4f)Cue("Fabric");
                if(lastPhase<SeatAt(field)&&t>=SeatAt(field))Cue("Seat");
                float release=slap?.86f:.88f;
                if(charge&&lastPhase<release&&t>=release)Cue("Rack");
            }
            if(Manual&&cycle<.805f&&t==0){
                float next=cycle+dt*DragAt(cycle)/CycleTime;
                if(cycle<.274f&&next>=.274f)Cue("Lift");
                if(cycle<.408f&&next>=.408f)Cue("SlideOut");
                if(cycle<.624f&&next>=.624f)Cue("Rack");
            }
            lastPhase=t;
            kick=Mathf.Max(0,kick-dt*(Manual?DragAt(cycle):1));
        }
        ValleyHandContact FieldGrip(bool support,float side){
            if(SeriesGun)return SeriesGrip(support,side);
            if(ServiceGun)return ServiceGrip(support,side);
            if(BeltFed)return BeltGrip(support,side);
            float z=field==25?.22f:Mathf.Min(.245f,Spec.fore-.071f);
            var p=support?root.TransformPoint(side*.023f,field==25?-.023f:.022f,z):
                root.TransformPoint(side*.024f,-.009f,-.034f);
            if(support)p=Vector3.Lerp(p,loadPoint,handLoad);
            float grasp=support?supportReach:boltReach;
            p=Vector3.Lerp(p,handlePoint+root.right*side*(support?.024f:ServiceWidth),grasp);
            if(!support&&grasp>0)p+=ClearKnuckles(grasp,side);
            if(!support&&cartridgeReach>0){
                var gather=mag.TransformPoint(.039f,.076f,.044f);
                p=Vector3.Lerp(p,gather,cartridgeReach);
            }
            if(support&&RightService){
                // Slide out to the left of the magazine on the return. Pulling
                // straight towards the fore-end passed through its front lip.
                float release=SupportReturn(lastPhase);
                float swing=field==24?.064f:field==27?.057f:.052f;
                p+=root.TransformVector(new Vector3(side*swing,-.042f,.014f)*release);
            }
            if(support&&field==21)p+=root.up*.076f*Window(lastPhase,.72f,.81f,.82f,.87f);
            var rot=Quaternion.LookRotation(root.forward,-root.right*side);
            return new ValleyHandContact(p,support?Quaternion.Slerp(rot,mag.rotation*Quaternion.Euler(0,0,90),handLoad):
                rot*Quaternion.Euler(0,-16*grasp,grasp*(RightService?17:28)),1,true);
        }
        Vector3[] FieldPads(bool support,float side){
            if(SeriesGun)return SeriesPads(support,side);
            if(ServiceGun)return ServicePads(support,side);
            if(BeltFed)return BeltPads(support,side);
            var grip=FieldGrip(support,side).Point;
            for(int i=0;i<5;i++){
                bool thumb=i==4;
                var d=thumb?new Vector3(-side*.045f,.025f,.007f):
                    support&&field!=25?new Vector3(-side*(.038f-.004f*i),.010f,.024f-.014f*i):
                    new Vector3(-side*.022f,.024f-.014f*i,.033f);
                // Stagger ring and little fingers along the tapered grip, leaving
                // enough space for the last knuckle in the scaled third-person pose.
                if(!support&&field!=25){
                    if(i==2)d+=new Vector3(side*.003f,-.0035f,0);
                    if(i==3)d+=new Vector3(side*.002f,-.007f,.001f);
                }
                if(field==25){
                    // Both AUG grips are vertical. Spread the lower fingers down the
                    // grip instead of using the same flat row as a horizontal fore-end.
                    if(support&&i==1)d+=new Vector3(0,-.0025f,.0035f);
                    if(i==2)d+=support?new Vector3(0,-.005f,-.002f):new Vector3(0,-.0035f,.004f);
                    if(i==3)d+=support?new Vector3(-side*.003f,-.008f,.003f):new Vector3(0,-.0065f,.001f);
                }
                // The supporting thumb stays on the palm side of the fore-end.
                // A mirrored firing grip put it through the opposite wall.
                if(support&&field!=25){
                    float under=field switch{21=>-.008f,26=>-.007f,29=>-.006f,_=>-.005f};
                    d=thumb?new Vector3(side*(field==29?.015f:.011f),.024f,.031f):
                        new Vector3(-side*(.044f-.003f*i),under,.024f-.014f*i);
                    if(thumb&&field is 21 or 26)d+=new Vector3(-side*.0027f,0,.0031f);
                    if(field==29){
                        if(!thumb)d=new Vector3(-side*(.038f-.004f*i),.010f,.024f-.014f*i);
                        if(i==3)d+=new Vector3(0,-.0055f,.0045f);
                        if(thumb)d+=new Vector3(-side*.0041f,0,.0053f);
                    }
                }
                var pad=grip+root.rotation*d;
                if(!support&&i==0){
                    var fingertip=trigger.TransformPoint(side*.002f,.014f,field==25?.042f:.029f);
                    var indexed=root.TransformPoint(side*.021f,.031f,.032f);
                    pad=Vector3.Lerp(fingertip,indexed,Window(lastPhase,0,.09f,.89f,1));
                }
                if(support)pad=Vector3.Lerp(pad,grip+mag.rotation*new Vector3(thumb?.017f:.049f,thumb?.019f:.021f-.015f*i,thumb?-.034f:.036f),handLoad);
                var contact=new Vector3(side*(thumb?-.007f:.006f),.012f-i*.006f,thumb?-.009f:.009f);
                if(!support&&RightService){
                    float outer=field==27?.012f:.006f;
                    contact=thumb?new Vector3(side*outer,.009f,-.013f):
                        new Vector3(side*(outer+.003f*i),.018f-i*.011f,.010f-.001f*i);
                }
                if(!support&&authoredKnob){
                    // Pinch opposite quadrants while the wrist clears the scope.
                    float radius=field==29?.013f:.011f;
                    contact=thumb?new Vector3(.002f,.009f,-radius):
                        new Vector3(.001f+i*.003f,.012f-i*.009f,radius-.002f*i);
                }
                pads[i]=Vector3.Lerp(pad,handlePoint+root.rotation*contact,support?supportReach:boltReach);
                if(!support&&cartridgeReach>0){
                    var aim=thumb?new Vector3(.0005f,.067f,.029f):i==0?new Vector3(.004f,.057f,.05f):
                        new Vector3(.012f+i*.009f,.063f-i*.009f,.041f);
                    pads[i]=Vector3.Lerp(pads[i],mag.TransformPoint(aim),cartridgeReach);
                }
                if(field==21&&support){
                    float spread=Window(lastPhase,.68f+.009f*i,.79f,.86f,.98f);
                    // The open palm follows the moving handle, not the magazine.
                    float arc=.076f*Window(lastPhase,.72f,.81f,.82f,.87f);
                    var open=handlePoint+root.rotation*new Vector3(thumb?-.016f:.005f,arc+.009f,thumb?-.026f:.024f-.014f*i);
                    pads[i]=Vector3.Lerp(pads[i],open,spread);
                }
            }
            return pads;
        }
    }
}
