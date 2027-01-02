using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        // One trigger edge owns a finite group. Carry sub-frame time only
        // between shots in that group. A long frame cannot start a new one.
        int burstRemaining;
        float burstDelay;
        bool burstHeld;
        internal int PendingShots=>burstRemaining;
        internal float BurstPause=>burstRemaining>0?0:.41f;
        internal float ScopeFov=>field==G11?33:23;
        internal void ClearBurst(){
            burstRemaining=0;burstDelay=0;burstHeld=false;
        }
        bool PlayerBurst(bool ready,bool pressed,bool held){
            bool edge=pressed&&(!burstHeld||!held);
            burstHeld=held;
            if(!ready){
                burstRemaining=0;
                return false;
            }
            if(burstDelay>.000001f)return false;
            if(burstRemaining>0)return true;
            if(!edge||kick>0)return false;
            burstRemaining=Mathf.Min(3,ammo);
            burstDelay=0;
            return true;
        }
        void PatrolBurstStep(float dt,float phase){
            burstDelay-=dt;
            if(phase>0||burstDelay<-.25f)ClearBurst();
        }
        internal bool PatrolBurst(int count){
            if(burstDelay>.000001f)return false;
            if(burstRemaining==0){
                burstDelay=0;
                burstRemaining=Mathf.Min(3,count);
            }
            return burstRemaining>0;
        }

        Transform roundLift;
        internal bool SeriesFrameReady=>SeriesGun&&measuredStock&&serviceLever&&trigger&&
            (field==FFAR?serviceSelector&&visibleBase&&insertView&&OpticalTrimVisible&&loose!=null:
             scannedScope&&opticBacking&&(field==G11?visibleBase&&insertView&&loose==null:
                                          roundLift&&loose!=null&&!visibleBase));
        internal bool HasLooseRound=>roundLift&&roundLift.gameObject.activeSelf;
        internal float PatrolSeriesTime=>field==Model700?4.89f:field==G11?4.37f:2.83f;
        float SeriesSeconds=>field switch{
            G11=>emptyStart?4.37f:3.64f, FFAR=>emptyStart?2.83f:2.22f,
            _=>clipContinuation?.96f:1.57f
        };
        Vector3 SeriesControl=>field switch{
            G11=>new(-.037f,.04947f,-.132f),FFAR=>new(-.037f,.107f,.124f),
            _=>new(.034f,.041f,.066f)
        };
        static readonly Vector3 roundCenter=new(0,.078f,.142f);
        bool SeriesMore=>!stoppingService&&ammo+1<Capacity&&reserve>1;
        float ServiceLift(float t){
            if(t<=0)return 0;
            if(field!=Model700||npc)return Raise(t);
            float start=clipContinuation&&!retractRound?1:Ease(t,0,.205f);
            return SeriesMore?start:start*(1-Ease(t,.817f,1));
        }

        // The feed insert and the lip are a single assembly at both LODs.
        // Straighten it before crossing the cut plane, including on return.
        static Pose SeriesCarry(int id,float t){
            if(t<=UnlatchAt(id)||t>=SeatAt(id))return Pose.identity;
            bool top=id==G11;
            float free=Window(t,.308f,.41f,.445f,.536f);
            var hand=MagazinePalm(id);
            var q=Quaternion.Euler((top?new Vector3(17,9,24):new Vector3(-17,5,-23))*free);
            Vector3 path;
            if(top){
                var slideOut=Window(t,.179f,.263f,.584f,.648f);
                var up=Window(t,.247f,.315f,.525f,.596f);
                path=new Vector3(.156f*free,.062f*up+.045f*free,.066f*slideOut-.033f*free);
            }else{
                var down=Window(t,.17f,.306f,.535f,.633f);
                path=new Vector3(-.115f*free,-.134f*down-.061f*free,.023f*free);
            }
            return new Pose(hand-q*hand+path,q);
        }
        void ResetSeries(){
            handLoad=boltReach=supportReach=0;
            if(field!=Model700)PoseMagazine(0);
            if(roundLift)roundLift.gameObject.SetActive(false);
            if(serviceLever)serviceLever.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            slide.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            trigger.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        }

        Vector3 SeriesAttitude(float t){
            float lift=ServiceLift(t),turn=Window(t,.23f,.37f,.51f,.69f);
            if(field==G11)return new Vector3(-29*lift-7*turn,9*lift-6*turn,-39*lift-12*turn);
            if(field==FFAR)return new Vector3(-10*lift-3*turn,-16*lift,-40*lift-5*turn);
            var cycle=Window(CycleProgress,.092f,.321f,.67f,.981f);
            return new Vector3(-12*lift-2*cycle,-17*lift+4*cycle,26*lift+8*cycle);
        }
        void SeriesPose(float t,float gait){
            float lift=ServiceLift(t);
            float ads=SightAlignment;
            var rest=field switch{
                G11=>new Vector3(.112f,-.222f,.354f),
                FFAR=>new Vector3(.093f,-.182f,.341f),
                _=>new Vector3(.106f,-.192f,.325f)
            };
            rest+=new Vector3(.0028f*Mathf.Sin(gait),.003f*Mathf.Cos(gait),0);
            var work=field switch{
                G11=>new Vector3(-.046f,-.185f,.423f),
                FFAR=>new Vector3(-.054f,.027f,.535f),
                _=>new Vector3(.069f,-.118f,.373f)
            };
            var at=Vector3.Lerp(rest,new Vector3(0,Scoped?-OpticalMarks.rear.y:-.125f,rest.z),ads);
            var position=Vector3.Lerp(at,work,lift)+new Vector3(.061f,-.39f,-.095f)*(1-draw);
            root.localPosition=position/rigScale;
            root.localRotation=Quaternion.Euler(SeriesAttitude(t)+
                new Vector3(-3.8f,-6.35f,-1.1f)*((1-ads)*(1-lift))+Vector3.left*(26*(1-draw)));
            if(!owner.Bicycle&&draw>.95f&&owner.hands!=null&&lift<1){
                var eye=owner.view.transform;
                var offset=eye.InverseTransformDirection(owner.hands.WeaponLeft.GripReachCorrection(eye,Contact(true,false)));
                offset.x*=1-ads;offset.y*=1-ads;
                root.localPosition+=Vector3.ClampMagnitude(offset,.046f)*(1-lift)/rigScale;
            }
        }

        void SeriesMotion(float dt,int count,float t){
            float cycle=CycleProgress;
            supportReach=boltReach=handLoad=0;
            void At(float moment,string key){if(lastPhase<moment&&t>=moment)Cue(key);}
            void CycleSound(float moment,string key){
                if(cycle<moment&&cycle+dt/CycleTime>=moment)Cue(key);
            }
            if(field==Model700){
                bool more=!npc&&t>0&&SeriesMore;
                bool open=!npc&&t>0&&clipContinuation&&!retractRound;
                float work=t;
                if(npc&&t>0){
                    int shells=Mathf.Clamp(Capacity-count,1,Capacity);
                    float sequence=t*shells;
                    open=sequence>=1;
                    more=sequence<shells-1;
                    work=sequence-Mathf.Floor(sequence);
                }
                float Sweep(float a,float b,float c,float d){
                    if(t<=0)return Window(cycle,a,b,c,d);
                    return (open?1:Ease(work,a,b))*(more?1:1-Ease(work,c,d));
                }
                float lift=Sweep(.103f,.194f,.814f,.901f);
                float pull=Sweep(.204f,.323f,.712f,.817f);
                if(t<=0){
                    lift=Window(cycle,.137f,.256f,.691f,.779f);
                    pull=Window(cycle,.245f,.41f,.52f,.674f);
                }
                var travel=Vector3.back*(.087f*pull);
                slide.localPosition=travel;
                RotateAbout(serviceLever,new Vector3(0,.068f,.067f),
                    Quaternion.Euler(0,0,64*lift),travel);
                if(t>0){
                    boltReach=Mathf.Max((open?0:Window(work,0,.095f,.28f,.352f)),
                        more?0:Window(work,.66f,.747f,.905f,.997f));
                    handLoad=Window(work,open?0:.288f,open?.125f:.395f,.616f,.73f);
                }else{
                    boltReach=Window(cycle,.053f,.144f,.78f,.939f);
                    if(pendingCase&&cycle+dt/CycleTime>=.363f)ReleaseCase();
                    CycleSound(.167f,"Lift");CycleSound(.32f,"SlideOut");CycleSound(.713f,"Rack");
                }
                if(roundLift){
                    // Offset to the open side of the scope. Each cartridge
                    // follows the same palm path until it drops below the rail.
                    bool visible=t>0&&work>(open?.13f:.396f)&&work<.609f;
                    if(visible!=roundLift.gameObject.activeSelf)roundLift.gameObject.SetActive(visible);
                    float take=Ease(work,open?.122f:.39f,open?.46f:.507f);
                    float seat=Ease(work,.494f,.607f);
                    var delta=new Vector3(.12f,-.189f,-.091f)*(1-take)
                        +new Vector3(.026f,.016f,0)*take*(1-seat)+Vector3.down*(.012f*seat);
                    RotateAbout(roundLift,roundCenter,Quaternion.Euler(-8*(1-take),21*(1-take),0),delta);
                }
                if(!open){At(.141f,"Lift");At(.236f,"SlideOut");}
                if(npc){
                    var loaded=Mathf.Clamp(Capacity-count,1,Capacity);
                    for(int i=0;i<loaded;i++)At((i+.603f)/loaded,"Seat");
                    At(1-.155f/loaded,"Rack");
                }else{
                    At(.603f,"Seat");
                    if(!more)At(.845f,"Rack");
                }
            }else{
                bool top=field==G11;
                float pulse=Window(cycle,0,.258f,.31f,.83f);
                handLoad=Window(t,.016f,UnlatchAt(field)-.012f,SeatAt(field)+.014f,.753f);
                supportReach=emptyStart?Window(t,.687f,.782f,.908f,.996f):0;
                float pull=emptyStart?Window(t,.781f,.862f,.882f,.941f):0;
                if(top){
                    RotateAbout(serviceLever,SeriesControl,Quaternion.Euler(97*pull,0,0),Vector3.zero);
                    slide.localPosition=Vector3.back*(.004f*pulse);
                }else{
                    slide.localPosition=Vector3.back*(.064f*Mathf.Max(pull,pulse));
                    serviceLever.localPosition=Vector3.back*(.069f*pull);
                    if(pendingCase&&cycle+dt/CycleTime>=.181f)ReleaseCase();
                }
                PoseMagazine(t);
                At(UnlatchAt(field)-.02f,"Latch");At(UnlatchAt(field)+.045f,"SlideOut");
                At(.421f,"Fabric");At(SeatAt(field),"Seat");
                if(emptyStart){At(.797f,"Lift");At(.908f,"Rack");}
            }
            float press=1-Ease(cycle,.054f,field==Model700?.14f:.74f);
            var pin=field switch{
                G11=>new Vector3(0,.018f,.046f),FFAR=>new Vector3(0,.027f,.044f),
                _=>new Vector3(0,.014f,.042f)};
            RotateAbout(trigger,pin,Quaternion.Euler(11*press,0,0),Vector3.zero);
            if(loose!=null)FlyHulls(dt);
            lastPhase=t;
            kick=Mathf.Max(0,kick-dt);
        }

        Vector3 SeriesRest(bool support,float side){
            if(support)return field switch{
                G11=>new(side*.033f,.015f,.212f),FFAR=>new(side*.039f,.023f,.162f),
                _=>new(side*.032f,.020f,.260f)};
            return field switch{
                G11=>new(side*.025f,-.034f,-.01f),FFAR=>new(side*.026f,-.025f,-.022f),
                _=>new(side*.031f,-.008f,-.024f)};
        }
        ValleyHandContact SeriesGrip(bool support,float side){
            var at=root.TransformPoint(SeriesRest(support,side));
            var q=root.rotation*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side);
            if(handLoad>0&&support==(field==FFAR)){
                float arc=4*handLoad*(1-handLoad);
                bool single=field==Model700;
                var holder=single?roundLift:mag;
                var target=single?roundCenter+new Vector3(.046f,.009f,-.025f):MagazinePalm(field);
                var swing=field switch{
                    G11=>new Vector3(.105f,.073f,-.013f),FFAR=>new Vector3(-.108f,-.047f,.012f),
                    _=>new Vector3(.067f,.027f,.008f)};
                at=Vector3.Lerp(at,holder.TransformPoint(target),handLoad)+root.TransformVector(arc*swing);
                var palm=field switch{
                    G11=>Quaternion.Euler(-9,-16,-137),FFAR=>Quaternion.Euler(10,-15,74),
                    _=>Quaternion.Euler(-17,-15,-56)};
                q=Quaternion.Slerp(q,holder.rotation*palm,handLoad);
            }
            float reach=support?supportReach:boltReach;
            if(reach>0&&serviceLever){
                float arc=4*reach*(1-reach);
                var goal=serviceLever.TransformPoint(SeriesControl);
                at=Vector3.Lerp(at,goal+root.TransformVector(
                    new Vector3(side*.032f,.012f,-.012f)),reach)+
                    root.TransformVector(new Vector3(side*.073f,.031f,.013f)*arc);
                var palm=root.rotation*Quaternion.Euler(-12,-side*17,-side*64);
                q=Quaternion.Slerp(q,palm,reach);
            }
            return new ValleyHandContact(at,q,1,true);
        }
        // Reuse the fitted landmarks as explicit finger targets for the
        // alternate characters and third-person view. No per-frame arrays.
        static Vector3 SeriesTip(int row,int digit){
            var data=ValleySeriesContact.Row[row];
            int at=12*(digit+1);
            return new Vector3(data[at],data[at+1],data[at+2])*.001f;
        }
        Vector3[] SeriesPads(bool support,float side){
            int first=(field-G11)*3;
            float reach=support?supportReach:boltReach;
            bool carry=support==(field==FFAR);
            var palm=SeriesGrip(support,side).Point;
            var start=SeriesRest(support,side);
            for(int i=0;i<5;i++){
                var point=SeriesTip(first+(support?1:0),i);
                point.x*=support?-side:side;
                var pos=palm+root.TransformVector(point-start);
                if(!support&&i==0&&reach+handLoad<.001f)pos=trigger.TransformPoint(point);
                if(carry&&handLoad>0){
                    var goal=(field==Model700?roundLift:mag).TransformPoint(SeriesTip(first+2,i));
                    pos=Vector3.Lerp(pos,goal,handLoad);
                }
                if(reach>0&&serviceLever){
                    Vector3 pad=i==4?new Vector3(side*.009f,-.007f,-.012f):
                        new Vector3(side*(i*.004f-.003f),.011f-i*.003f,.015f-i*.009f);
                    pos=Vector3.Lerp(pos,serviceLever.TransformPoint(SeriesControl)+root.TransformVector(pad),reach);
                }
                pads[i]=pos;
            }
            return pads;
        }
    }
}
