using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyEquipment
    {
        const string InspectPreference="Zuly.Examine";
        static readonly KeyCode[] inspectionKeys={KeyCode.I,KeyCode.Home,KeyCode.End,KeyCode.Mouse4,KeyCode.Mouse3};
        static int inspectionBinding=-1;
        public static KeyCode InspectionKey{
            get{
                if(inspectionBinding<0)inspectionBinding=Mathf.Clamp(PlayerPrefs.GetInt(InspectPreference,0),0,inspectionKeys.Length-1);
                return inspectionKeys[inspectionBinding];
            }
        }
        public static void NextInspectionKey(){
            _=InspectionKey;
            inspectionBinding=(inspectionBinding+1)%inspectionKeys.Length;
            PlayerPrefs.SetInt(InspectPreference,inspectionBinding);
            PlayerPrefs.Save();
        }

        // One inspection phrase per item. Each phrase controls duration, grip
        // axis roll, which side comes first, balance, and the lift to eye level.
        internal readonly struct Handling
        {
            internal readonly float length,roll,turn,mass,rise;
            internal Handling(float seconds,float tilt,float heading,float inertia,float height){
                length=seconds;roll=tilt;turn=heading;mass=inertia;rise=height;
            }
        }
        internal static Handling Phrase(int id)=>id switch{
            1=>new(4.12f,32,-26,1.15f, .063f),
            2=>new(3.02f,48,38,.65f,.068f),
            3=>new(3.53f,37,-38,.87f,.052f),
            5=>new(4.72f,-19,22,1.26f,.035f),
            6=>new(3.34f,51,-47,.94f,.064f),
            7=>new(2.82f,59,43,.65f,.061f),
            8=>new(3.48f,-52,-41,.82f,.065f),
            9=>new(3.11f,39,-49,.71f,.056f),
            10=>new(3.13f,-41,37,.75f,.043f),
            11=>new(3.54f,48,-36,.88f,.052f),
            12=>new(4.21f,31,26,1.19f,.05f),
            13=>new(3.91f,-32,-29,1.07f,.058f),
            14=>new(4.06f,37,-26,1.15f,.045f),
            15=>new(4.44f,-39,27,1.21f,.052f),
            18=>new(3.51f,38,29,1,.059f),
            19=>new(4.12f,32,-27,1.18f,.048f),
            20=>new(3.65f,35,-31,1.04f,.051f),
            21=>new(3.36f,24,31,.84f,.055f),
            22=>new(3.66f,37,33,1.03f,.048f),
            23=>new(3.43f,39,-35,.96f,.052f),
            24=>new(3.84f,-33,-31,1.08f,.047f),
            25=>new(3.64f,34,32,1.03f,.056f),
            26=>new(4.32f,-29,-23,1.25f,.047f),
            27=>new(4.72f,23,-21,1.39f,.038f),
            28=>new(3.99f,-36,31,1.1f,.05f),
            29=>new(4.58f,-27,24,1.32f,.046f),
            30=>new(2.41f,49,-40,.54f,.039f),
            31=>new(2.87f,-44,37,.65f,.041f),
            32=>new(3.07f,41,46,.68f,.049f),
            33=>new(3.15f,66,-34,.68f,.055f),
            34=>new(3.75f,-63,24,.83f,.044f),
            ValleyEagle.M60=>new(4.66f,22,-22,1.42f,.039f),
            ValleyEagle.Pecheneg=>new(4.48f,-23,25,1.38f,.042f),
            ValleyEagle.FN2000=>new(3.57f,31,-21,.97f,.052f),
            ValleyEagle.SCAR=>new(3.84f,36,29,1.14f,.048f),
            ValleyEagle.MP7=>new(3.15f,24,-22,.79f,.043f),
            ValleyEagle.TEC9=>new(3.06f,-32,23,.71f,.053f),
            ValleyEagle.G11=>new(4.16f,21,28,1.06f,.059f),
            ValleyEagle.FFAR=>new(3.74f,29,-27,.97f,.051f),
            ValleyEagle.Model700=>new(4.5f,-23,28,1.14f,.085f),
            _=>new(3.12f,32,25,.8f,.046f)
        };

        void HandlingCue(int id,string cue){
            if(sound)sound.Touch.Cue(id,cue);
        }
        int handId;
        ulong pickedUp;
        bool newCarry,observing,groundedLast,groundValid;
        float lookAt,carryAge,equipEnd,strokeMix,toGround,sway,priorDraw;
        float returnPhase;
        Vector3 returnMove,returnAngles,lastFraming;
        Quaternion lastReachTurn=Quaternion.identity;
        float lastInspectionLift;
        bool releasedRound;
        internal float InspectPhase=>lookAt;
        internal bool Observing=>observing;
        internal float TouchSample=>strokeMix;
        internal Vector3 InspectIndexOffset(Vector3 point){
            var basis=WeaponRoot;
            float side=Vector3.Dot(point-basis.position,basis.right)>=0?1:-1;
            var outward=basis.right*side+basis.up*.50f;
            var fit=FittedGrip(true);
            if(fit==null)return outward*(.005f*strokeMix);
            // The 6 support index lies under the scanned guard. Lifting
            // toward the top cuts through the guard. Trace the underside
            // toward the front instead, using the original timing and arc.
            if(Selected==6)outward=basis.forward;
            // The distal pad cannot move in a straight line when a nearly
            // extended finger lifts. Describe the target on its own MCP arc
            // in the moving fore-end frame, clear of the middle finger.
            var space=eagle.GripSpace(true);
            var ray=space.TransformVector(fit.Link(0,0)+fit.Link(0,1)+fit.Link(0,2));
            var lift=Vector3.ProjectOnPlane(outward,ray);
            if(lift.sqrMagnitude<.025f)lift=Vector3.ProjectOnPlane(space.up,ray);
            var axis=Vector3.Cross(ray,lift);
            var angle=Mathf.Min(9,.0058f*Mathf.Rad2Deg/Mathf.Max(.01f,ray.magnitude));
            return Quaternion.AngleAxis(angle*strokeMix,axis)*ray-ray;
        }
        static float Smooth(float v,float a,float b){
            float q=Mathf.InverseLerp(a,b,v);
            return q*q*q*(q*(q*6-15)+10);
        }
        static float Gate(float v,float a,float b,float c,float d)=>Smooth(v,a,b)*(1-Smooth(v,c,d));
        internal void AdvanceHandling(float dt,bool examine,bool interrupt,bool ground,bool show,bool attack){
            returnPhase=Mathf.Max(0,returnPhase-dt*8.5f);
            if(owner.hands&&owner.hands.WeaponLeft!=null)owner.hands.WeaponLeft.InspectionLift=0;
            bool melee=owner.CloseWeapon;
            int id=melee?owner.melee.id:show?Selected:0;
            float amount=melee?1:Draw;
            if(handId!=id){
                if(handId!=0)HandlingCue(handId,"Stow");
                handId=id;observing=false;lookAt=strokeMix=carryAge=priorDraw=returnPhase=0;
                if(id!=0){
                    ulong bit=1UL<<id;
                    newCarry=(pickedUp&bit)==0;
                    pickedUp|=bit;
                    equipEnd=(newCarry?.61f:.37f)*Phrase(id).mass;
                    HandlingCue(id,"Lift");
                }
            }
            if(id==0)return;
            if(sound)sound.Touch.Timeline+=dt;
            var spec=Phrase(id);
            if(priorDraw<.78f&&amount>=.78f)HandlingCue(id,"Catch");
            priorDraw=amount;
            if(groundValid&&!groundedLast&&ground)toGround=1;
            groundedLast=ground;groundValid=true;
            toGround=Mathf.Max(0,toGround-dt*3.43f);
            sway=Mathf.MoveTowards(sway,ground?0:1,dt*5);
            carryAge+=dt;
            if(interrupt||owner.Bicycle||owner.Swimming||(melee?owner.melee.Swinging:Busy||Aiming||amount<.92f||(eagleSelected&&eagle.kit?.Busy==true))){
                // Recover during the first frames of raising the sights or
                // commencing reload. Live trigger input always takes precedence.
                if(attack||owner.Bicycle||owner.Swimming||melee)returnPhase=0;
                else if(observing){
                    InspectPose(out returnMove,out returnAngles);
                    returnMove+=lastFraming;
                    returnPhase=Mathf.Max(0,1-dt*8.5f);
                }
                observing=false;lookAt=strokeMix=0;
                if(interrupt)carryAge=Mathf.Max(equipEnd,carryAge);
                return;
            }
            if(examine&&!observing){lastFraming=default;returnPhase=0;observing=true;lookAt=0;HandlingCue(id,"Lift");}
            if(!observing)return;
            float before=lookAt;
            lookAt=Mathf.Min(1,lookAt+dt/spec.length);
            strokeMix=Gate(lookAt,.232f,.271f,.287f,.325f)+Gate(lookAt,.329f,.351f,.365f,.393f);
            if(before<.325f&&lookAt>=.325f)HandlingCue(id,"Tap");
            if(before<.393f&&lookAt>=.393f)HandlingCue(id,"Tap");
            if(before<.57f&&lookAt>=.57f)HandlingCue(id,"Turn");
            if(before<.677f&&lookAt>=.677f)HandlingCue(id,"Settle");
            if(before<.892f&&lookAt>=.892f)HandlingCue(id,"Return");
            if(lookAt>=1){
                sound?.Touch.Mark(id,ValleyTouchAudio.Event.InspectionComplete);
                observing=false;lookAt=0;
            }
        }
        internal void InspectPose(out Vector3 move,out Vector3 angles){
            var spec=Phrase(handId);
            float u=lookAt,near=Gate(u,0,.194f,.79f,1),left=Gate(u,.026f,.183f,.372f,.588f),
                right=Gate(u,.391f,.629f,.686f,.91f),turn=left-.77f*right,
                tilt=Gate(u,.058f,.209f,.364f,.534f)-Gate(u,.445f,.694f,.743f,.928f)*.68f;
            float edge=Gate(u,.202f,.280f,.387f,.464f),over=Gate(u,.59f,.712f,.80f,.937f);
            float sweep=Mathf.Sin(u*6.28f)*near;
            move=new Vector3(-.056f*near-.037f*turn*Mathf.Sign(spec.turn),spec.rise*near-.014f*edge,
                -.048f*near/spec.mass+.031f*over+.009f*sweep);
            angles=new Vector3(9*edge-8*over+3*sweep,spec.turn*turn,spec.roll*tilt+4*edge-3*over+strokeMix);
            if(handId==5){
                // Its box extends behind the grip and needs room to turn.
                // Ease out of the shoulder pocket before displaying each face.
                move.y-=.035f*near;
                move.z+=.068f*near;
                angles.z*=.68f;
                angles.x*=.68f;
            }
            if(handId==6){
                // Keep both palms registered to the slide. With the close
                // camera, lift the nose on the first pass and turn a little
                // less on each flank so the wrists need not fold back.
                if(!owner.FitThirdPersonShot){
                    angles.x-=11*left;
                    angles.y+=-5*left+16*right;
                    angles.z+=-37*left+23*right;
                }else{
                    angles.y+=-19*left+27*right;
                    angles.z+=-28*left+17*right;
                }
            }
            if(handId==25){
                // Its stamp is behind both grips and only on the right.
                // Show that side first without lifting the rear into the eye.
                angles.y+=40*left-20*right;
                angles.x+=17*left+21*right;
                angles.z-=14*left;
            }
            if(handId is 21 or 22){
                // The left stamp sits on the shoulder of a convex receiver.
                // Moving the wrist alone can cover it with the forearm.
                // Turn the complete grip frame before rolling the stamp up.
                float show=Gate(u,.412f,.594f,.721f,.887f);
                // Maintain a readable hold across the forward grip. Start
                // tipping the muzzle back up only as the examination ends.
                angles.y-=show*(handId==21?34f:17.5f);
                angles.x+=show*(handId==21?10.5f+over*8:4f+over*3);
                angles.z+=show*(handId==21?3f:6f);
                // At the left-hand hold the compact fore-end used to pass
                // immediately ahead of the eye. Keep its hand farther from
                // the camera with the receiver, including the return blend.
                move+=show*(handId==21?new Vector3(.027f,-.004f,.078f):new Vector3(.024f,-.007f,.023f));
            }
            // Keep the ocular housing clear of the eye when checking the
            // opposite flank. Turn the longest stocks across the chest first.
            if(IsSniper(handId)){
                float span=handId switch{27=>1f,29=>.84f,26=>.72f,_=>.61f};
                // Keep the tip of the longest prop in frame on its first flank.
                float frontTurn=handId==27?15.5f:20f;
                angles.y+=Mathf.Sign(spec.turn)*span*(frontTurn*left-18*right);
                angles.x-=span*edge*3;
                // Pivot across the supporting hand on the return flank.
                // Pitching up here formerly pushed the stock below the
                // frame, leaving the eye looking along the optical tube.
                angles.x+=right*(12+4*span);
                angles.z-=Mathf.Sign(spec.roll)*right*10;
                move.y-=.021f*span*near;
                move.z+=.045f*span*near;
            }
        }
        internal void InspectBlade(Transform view,ref Vector3 palm,ref Quaternion rotation){
            if(!observing||!ValleyMelee.IsWeapon(handId))return;
            InspectPose(out var move,out var angles);
            palm+=view.rotation*move;
            rotation=view.rotation*Quaternion.Euler(angles)*Quaternion.Inverse(view.rotation)*rotation;
        }
        bool WeightPose(ref Quaternion q,ref Vector3 shift,Vector3 anchor,Vector3 muzzle){
            if(handId==0||handId!=Selected||releasedRound||owner.Bicycle||owner.Car||owner.Swimming||owner.Prone)return false;
            bool busy=Busy;
            if(busy&&returnPhase<=0)return false;
            var eye=camera.transform;
            var spec=Phrase(handId);
            float quiet=(1-Aim)*Draw;
            if(quiet<=0)return false;
            float time=carryAge/Mathf.Max(.1f,equipEnd);
            float pull=Gate(time,.015f,.39f,.45f,.774f),settle=Gate(time,.48f,.64f,.75f,1);
            float land=Gate(1-toGround,0,.23f,.28f,1);
            float phase=clock*1.95f+Selected*.45f;
            // The case already follows the carrier's breathing in
            // ValleyFlagCase.Render. Adding this independent equipment
            // oscillator moved it after both feet and hands had settled.
            // Keep the draw, landing, gait, inspection and return layers.
            bool caseBreath=handId==5&&motion.slot==5;
            float breath=caseBreath?0:Mathf.Sin(phase)+.15f*Mathf.Sin(phase*2+.86f);
            float oscil=caseBreath?0:Mathf.Sin(phase-.38f);
            var local=new Vector3(-.022f*pull,.0017f*breath-.026f*land+.011f*sway+.013f*settle,
                -.001f*oscil-.026f*pull+.009f*settle-.013f*land);
            var turn=new Vector3(.21f*oscil+land*3-sway*2-2*settle,(newCarry?-7:-4)*pull,(newCarry?11:6)*pull-2*settle);
            if(busy)local=turn=Vector3.zero;
            if(returnPhase>0){
                float gain=Smooth(returnPhase,0,1);
                local+=returnMove*gain;
                turn+=returnAngles*gain;
            }
            if(observing){
                InspectPose(out var move,out var angles);
                local+=move;turn+=angles;
            }
            // All subsequent clearance and IK samples use this same rigid transform.
            shift+=eye.rotation*(local*quiet);
            q=eye.rotation*Quaternion.Euler(turn*quiet)*Quaternion.Inverse(eye.rotation)*q;
            if(returnPhase>0&&(IsSniper(handId)||handId==25)){
                var recover=Quaternion.Slerp(Quaternion.identity,lastReachTurn,Smooth(returnPhase,0,1)*quiet);
                q=eye.rotation*recover*Quaternion.Inverse(eye.rotation)*q;
                if(!owner.FitThirdPersonShot&&owner.hands&&owner.hands.WeaponLeft!=null)
                    owner.hands.WeaponLeft.InspectionLift=lastInspectionLift*Smooth(returnPhase,0,1)*quiet;
            }
            if(observing){
                lastReachTurn=Quaternion.identity;
                lastInspectionLift=0;
                // Frame the working part, not the root: some prop pivots
                // are behind the stock, others in the middle of the palm.
                Vector3 rail=muzzle-anchor;
                var receiver=anchor+shift+q*Vector3.ClampMagnitude(rail*.36f,.147f);
                var focus=eye.InverseTransformPoint(receiver);
                float height=2*Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad);
                float norm=Smooth(lookAt,.30f,.62f);
                float depth=Mathf.Clamp(focus.z,.295f,.74f);
                float y=Mathf.Lerp(-.035f,-.092f,norm)*height*depth;
                float x=Mathf.Lerp(-.015f,.036f,norm)*height*depth*camera.aspect;
                bool scope=IsSniper(handId);
                if(scope){
                    float reverse=Gate(lookAt,.391f,.629f,.686f,.91f);
                    y+=-.029f+.043f*reverse;
                    x-=Mathf.Sign(spec.turn)*.042f*reverse;
                }
                var delta=new Vector3(Mathf.Clamp(x-focus.x,-.087f,.098f),
                    Mathf.Clamp(y-focus.y,-.033f,.171f),Mathf.Clamp((scope?.482f:.436f)-focus.z,-.015f,.090f));
                if(handId==5){
                    delta.x*=.63f;
                    delta.y*=.46f;
                    delta.z=Mathf.Clamp(delta.z,-.008f,.014f);
                }
                lastFraming=Vector3.ClampMagnitude(delta,.19f)*Gate(lookAt,.016f,.214f,.748f,.985f);
                shift+=eye.rotation*lastFraming*quiet;
                if(eagleSelected&&!owner.FitThirdPersonShot&&eagle.InspectionPlate(out var plate)){
                    // The short slide and the plate behind the rear grip
                    // cannot be framed from a fixed fraction of barrel length.
                    // Translate the rigid grip pair before the cover solve.
                    bool rear=handId==25;
                    float amount=Gate(lookAt,.054f,.202f,.758f,.969f)*quiet;
                    var at=eye.InverseTransformDirection(anchor+shift+q*(plate-anchor)-eye.position);
                    float focusDepth=rear?Mathf.Lerp(.206f,.235f,norm):Mathf.Lerp(.219f,.237f,norm);
                    float half=height*focusDepth*camera.aspect*.5f;
                    float lateral=rear?Mathf.Lerp(-.071f,.069f,norm):Mathf.Lerp(-.004f,.018f,norm);
                    var goal=new Vector3(Mathf.Clamp(lateral,-.54f*half,.54f*half),rear?-.018f:-.032f,focusDepth);
                    var framingMove=Vector3.ClampMagnitude(goal-at,rear?.195f:.253f)*amount;
                    shift+=eye.rotation*framingMove;
                    lastFraming+=framingMove;
                    if(rear&&owner.hands&&owner.hands.WeaponLeft!=null)
                        lastInspectionLift=owner.hands.WeaponLeft.InspectionLift=amount;
                }
                // Counter the longer arc at the forward grip, without
                // moving either contact independently or changing sight aim.
                if(scope&&eagleSelected&&owner.hands!=null&&SupportHand is ValleyHandContact l&&l.Anchored){
                    float flip=Gate(lookAt,.398f,.621f,.708f,.914f)*quiet;
                    var hand=owner.hands.WeaponLeft;
                    lastInspectionLift=hand.InspectionLift=owner.FitThirdPersonShot?0:flip;
                    var target=new ValleyHandContact(anchor+shift+q*(l.Point-anchor),q*l.Rotation,l.Weight,true);
                    var relief=Vector3.ClampMagnitude(hand.GripReachCorrection(eye,target),.056f);
                    relief*=Gate(lookAt,.016f,.214f,.748f,.985f)*quiet;
                    shift+=relief;
                    lastFraming+=eye.InverseTransformDirection(relief);

                    // On the reverse flank the long fore-end can stay in view
                    // while the bolt and eyepiece slip below the image. Frame
                    // the actual receiver there, with both hands still seated.
                    if(flip>0){
                        // Turn about the framed receiver. Turning about the
                        // wrist instead undid the lift when reach ran short.
                        var relative=q*(WeaponRoot.position-anchor);
                        var body=eye.InverseTransformDirection(anchor+shift+relative-eye.position);
                        float distance=Mathf.Max(.225f,body.z),span=height*distance;
                        var goal=new Vector3(Mathf.Clamp(body.x,-.139f*span*camera.aspect,.13f*span*camera.aspect),
                            Mathf.Max(body.y,-.14f*span),distance);
                        var reframe=eye.TransformDirection(Vector3.ClampMagnitude(goal-body,.225f))*flip;
                        var pivot=anchor+shift+relative+reframe;
                        var grip=l.Point-WeaponRoot.position;
                        target=new ValleyHandContact(pivot+q*grip,q*l.Rotation,l.Weight,true);
                        var fit=hand.FitReachTurn(eye,pivot,target,17*flip);
                        q=fit*q;
                        lastReachTurn=Quaternion.Inverse(eye.rotation)*fit*eye.rotation;
                        target=new ValleyHandContact(pivot+q*grip,q*l.Rotation,l.Weight,true);
                        var residual=Vector3.ClampMagnitude(hand.GripReachCorrection(eye,target),.11f)*flip;
                        var adjust=reframe+relative-fit*relative+residual;
                        shift+=adjust;
                        lastFraming+=eye.InverseTransformDirection(adjust);
                    }
                }
            }
            return true;
        }
    }
}
