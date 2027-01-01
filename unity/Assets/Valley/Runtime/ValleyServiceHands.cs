using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        Transform companion;
        bool copiedClose;
        internal bool SecondMagazine=>companion&&companion.gameObject.activeSelf;
        internal Transform SecondCarrier=>companion;
        internal Vector3 MotionPalm=>ServiceGrip(true,-1).Point;
        internal Vector3 ChargeAnchor=>serviceLever.TransformPoint(Knob);
        Vector3 Knob=>field switch{
            FN2000=>new(-.031f,.084f,.098f),SCAR=>new(-.036f,.097f,.226f),
            MP7=>new(.014f,.102f,-.157f),_=>new(-.0215f,.091f,.051f)
        };

        // Straight travel through each collar is handled by FeedPose.
        // A free box rotates about the palm, never the receiver origin.
        static Pose ServiceCarry(int id,float t){
            float gap=FeedSpan(id)*FeedTravel(id,t);
            float pocket=Window(t,.294f,.397f,.452f,.539f);
            var drift=id switch{
                FN2000=>new Vector3(-.048f,-.043f,.029f),
                SCAR=>new Vector3(-.033f,-.061f,-.012f),
                MP7=>new Vector3(-.052f,-.073f,.02f),
                _=>new Vector3(-.012f,-.007f,0)};
            var angles=id switch{
                FN2000=>new Vector3(-18,3,-17),SCAR=>new Vector3(21,-13,-11),
                MP7=>new Vector3(-13,6,-18),_=>new Vector3(4,-7,-4)};
            var q=Quaternion.Euler(angles*pocket);
            var from=MagazinePalm(id);
            var at=from-q*from-new Vector3(0,gap,gap*InsetSlope(id))+drift*pocket;
            return new Pose(at,q);
        }

        void AcquireCompanion(){
            if(!companion){
                companion=Node(root,"Reserve magazine");
                foreach(var source in visibleBase.GetComponentsInChildren<MeshFilter>(true)){
                    string key=source.name.Substring(5);
                    var copy=Node(companion,"Reserve "+key,source.sharedMesh,"Slide");
                    copy.GetComponent<MeshRenderer>().sharedMaterial=source.GetComponent<MeshRenderer>().sharedMaterial;
                }
                copiedClose=HasCloseMesh;
            }else if(HasCloseMesh!=copiedClose){
                foreach(Transform target in companion){
                    var label=target.name.Substring(8);
                    var source=label=="Clip"?visibleBase:visibleBase.Find("Scan "+label);
                    if(!source)continue;
                    target.GetComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
                    target.GetComponent<MeshRenderer>().sharedMaterial=source.GetComponent<MeshRenderer>().sharedMaterial;
                }
                copiedClose=HasCloseMesh;
            }
            companion.gameObject.SetActive(true);
        }

        // The retained magazine and replacement stay side by side in the same
        // left hand. Slide the pair across together with both ends clear.
        // Swap only the object labels; neither physical box changes velocity.
        const float PassAt=.427f;
        void ExchangeMagazine(float t){
            bool keep=field==TEC9&&!emptyStart;
            bool drop=emptyStart;
            if(keep?t<=.044f||t>=.814f:!drop||t<=.312f||t>=.674f){
                if(companion&&companion.gameObject.activeSelf)companion.gameObject.SetActive(false);
                return;
            }
            if(!SecondMagazine)AcquireCompanion();
            var path=new Pose(mag.localPosition,mag.localRotation);
            var alternate=path;
            bool early=t<PassAt;
            if(keep){
                float away=early?1-Ease(t,.044f,.204f):Ease(t,.663f,.814f);
                float pass=early?.5f*Ease(t,.357f,PassAt):.5f+.5f*Ease(t,PassAt,.50f);
                Vector3 across=path.rotation*Vector3.right*.028f;
                var old=path.position+across*pass;
                var fresh=old-across;
                path.position=early?old:fresh;
                alternate.position=(early?fresh:old)+
                    new Vector3(early?-.085f:.096f,-.39f,-.048f)*away;
            }else{
                const float release=.335f;
                var first=FeedPose(field,release);
                float free=Mathf.Max(0,t-release)*PatrolServiceSeconds;
                var old=new Pose(first.position+new Vector3(.062f*free,-.41f*free-3.9f*free*free,.06f*free),
                    Quaternion.Euler(45*free,84*free,57*free)*first.rotation);
                var incoming=FeedPose(field,.476f);
                float grab=1-Ease(t,.312f,.476f);
                incoming.position+=new Vector3(-.142f,-.247f,-.096f)*grab;
                incoming.rotation*=Quaternion.Euler(14*grab,-22*grab,8*grab);
                if(early){
                    if(t>=release)path=old;
                    alternate=incoming;
                }else{
                    if(t<.476f)path=incoming;
                    alternate=old;
                }
            }
            mag.SetLocalPositionAndRotation(path.position,path.rotation);
            companion.SetLocalPositionAndRotation(alternate.position,alternate.rotation);
        }

        Vector3 ServiceAttitude(float t){
            float lift=Raise(t);
            float sweep=Window(t,.184f,.348f,.453f,.620f);
            float lockIn=Window(t,.59f,SeatAt(field),SeatAt(field)+.018f,.702f);
            float rack=emptyStart?Window(t,.646f,.771f,.899f,.994f):0;
            var a=field switch{
                FN2000=>new Vector3(-8,-10,-67),SCAR=>new Vector3(-18,-19,-29),
                MP7=>new Vector3(-20,-15,-34),_=>new Vector3(-22,-16,-42)};
            var b=field switch{
                FN2000=>new Vector3(-8,-9,12),SCAR=>new Vector3(-15,-14,5),
                MP7=>new Vector3(-9,-10,26),_=>new Vector3(-17,1,39)};
            return Vector3.Lerp(a*lift,b*lift,rack)+
                new Vector3(field==FN2000?0:-4,3,field==FN2000?-8:4)*sweep+new Vector3(1.59f,-.45f,1.3f)*lockIn;
        }

        void ServicePose(float t,float gait){
            float lift=Raise(t),ads=SightAlignment;
            var low=field switch{
                FN2000=>new Vector3(.094f,-.167f,.353f),SCAR=>new Vector3(.102f,-.193f,.267f),
                MP7=>new Vector3(.093f,-.168f,.339f),_=>new Vector3(.103f,-.162f,.398f)};
            low+=new Vector3(.0024f*Mathf.Sin(gait),.0021f*Mathf.Cos(gait),0);
            var work=field switch{
                FN2000=>new Vector3(.049f,.015f,.578f),SCAR=>new Vector3(.073f,-.033f,.381f),
                MP7=>new Vector3(.053f,.015f,.478f),_=>new Vector3(.085f,-.045f,.429f)};
            var pos=Vector3.Lerp(low,new Vector3(0,-.125f,low.z),ads);
            pos=Vector3.Lerp(pos,work,lift);
            pos+=new Vector3(-.009f,.012f,.007f)*Window(t,.12f,.315f,.52f,.67f);
            pos+=new Vector3(.04f,-.35f,-.099f)*(1-draw);
            root.localPosition=pos/rigScale;
            var idle=new Vector3(field==TEC9?-5:-4,-6.7f,-1.1f);
            root.localRotation=Quaternion.Euler(ServiceAttitude(t)+idle*((1-ads)*(1-lift))+Vector3.left*(27*(1-draw)));
            if(!owner.Bicycle&&draw>.95f&&owner.hands!=null&&lift<1){
                var eye=owner.view.transform;
                var offset=eye.InverseTransformDirection(owner.hands.WeaponLeft.GripReachCorrection(eye,Contact(true,false)));
                offset.x*=1-ads;offset.y*=1-ads;
                root.localPosition+=Vector3.ClampMagnitude(offset,.048f)*(1-lift)/rigScale;
            }
        }

        Vector3 RestGrip(bool support,float side){
            if(!support)return field switch{
                FN2000=>new(side*.023f,-.004f,-.017f),SCAR=>new(side*.025f,-.037f,-.033f),
                MP7=>new(side*.021f,.002f,-.014f),_=>new(side*.021f,-.006f,-.016f)};
            return field switch{
                FN2000=>new(side*.026f,-.005f,.134f),SCAR=>new(side*.031f,.042f,.306f),
                MP7=>new(side*.022f,-.012f,.177f),_=>new(side*.021f,.043f,.151f)};
        }

        void ServicePalm(out Vector3 p,out Quaternion q){
            float t=lastPhase;
            var palm=MagazinePalm(field);
            p=mag.TransformPoint(palm);
            q=mag.rotation;
            if(emptyStart&&t>.335f&&t<.476f){
                var release=FeedPose(field,.335f);
                var take=FeedPose(field,.476f);
                float u=Ease(t,.335f,.476f);
                var path=Vector3.Lerp(release.position+release.rotation*palm,take.position+take.rotation*palm,u);
                p=root.TransformPoint(path+new Vector3(-.073f,-.092f,-.036f)*(4*u*(1-u)));
                q=root.rotation*Quaternion.Slerp(release.rotation,take.rotation,u);
            }else if(field==TEC9&&!emptyStart&&SecondMagazine){
                // Follow the midpoint, including the instant the carrier changes.
                // Ignore the spare's trip to the pocket when the grip releases.
                p+=q*Vector3.right*(t<PassAt?-.014f:.014f);
            }
        }

        ValleyHandContact ServiceGrip(bool support,float side){
            var point=root.TransformPoint(RestGrip(support,side));
            var turn=root.rotation*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side);
            if(support&&handLoad>0){
                ServicePalm(out var hold,out var frame);
                float arc=4*handLoad*(1-handLoad);
                point=Vector3.Lerp(point,hold,handLoad)+
                    root.TransformVector(new Vector3(side*(field==FN2000?.095f:.053f),-.031f,.018f)*arc);
                turn=Quaternion.Slerp(turn,frame*Quaternion.Euler(10,side*13,-side*79),handLoad);
            }
            float reach=support?supportReach:boltReach;
            if(reach>0&&serviceLever){
                var pad=field switch{
                    MP7=>new Vector3(.025f,.023f,-.014f),TEC9=>new Vector3(-.024f,.023f,-.008f),
                    _=>new Vector3(-.026f,.011f,-.009f)};
                var arc=4*reach*(1-reach);
                var target=serviceLever.TransformPoint(Knob+pad);
                point=Vector3.Lerp(point,target,reach)+
                    root.TransformVector(new Vector3(side*(support?.076f:.062f),.037f,support?.018f:-.027f)*arc);
                var curl=Quaternion.Euler(field==MP7?15:-12,-side*20,side*(field==MP7?-39:-61));
                turn=Quaternion.Slerp(turn,root.rotation*curl,reach);
            }
            return new ValleyHandContact(point,turn,1,true);
        }

        Vector3 ShoeContact=>field switch{
            FN2000=>new(0,.017f,.035f),SCAR=>new(0,-.010f,.037f),
            MP7=>new(0,.031f,.04f),_=>new(0,.022f,.038f)
        };
        // Each row follows the contours of the supplied clip in its
        // own coordinate system. Pad centres stand just outside its skin.
        static readonly Vector3[][] clipContacts={
            new Vector3[]{new(3,-54,-94),new(2,-68,-90),new(1,-82,-87),new(0,-94,-89),new(-12,-56,-147)},
            new Vector3[]{new(1,-53,172),new(0,-67,172),new(-1,-81,171),new(-2,-93,169),new(-17,-55,85)},
            new Vector3[]{new(5,-80,32),new(4,-94,35),new(3,-108,39),new(2,-122,44),new(-15,-82,-16)},
            new Vector3[]{new(8,-68,118),new(7,-82,118),new(6,-96,118),new(5,-110,118),new(-14,-70,83)}
        };
        // The left hand is empty between letting the old box fall
        // and catching the replacement. Connect those poses with an arc.
        internal bool FreeHandOff=>ServiceGun&&emptyStart&&lastPhase>.335f&&lastPhase<.476f;
        internal bool CrossedClips=>field==TEC9&&!emptyStart&&SecondMagazine;
        Vector3 CarriedPad(int digit,Vector3 palm,Quaternion frame){
            Vector3 pad=clipContacts[field-FN2000][digit]*.001f;
            var bound=palm+frame*(pad-MagazinePalm(field));
            if(!CrossedClips)return bound;
            // The fingers curl over the far box and the thumb holds the near
            // wall. The fitted hand uses the same paired reference frame.
            return bound+frame*Vector3.right*(digit==4?-.014f:.010f);
        }
        static readonly Vector3[][] frontContacts={
            new Vector3[]{new(18,-4,157),new(17,-7,143),new(15,-10,129),new(13,-12,115),new(-29,25,157)},
            new Vector3[]{new(12,36,329),new(11,35,315),new(11,35,301),new(10,35,287),new(-37,66,329)},
            new Vector3[]{new(13,10,197),new(14,-4,194),new(14,-18,194),new(14,-32,193),new(-18,14,167)},
            new Vector3[]{new(11,49,174),new(10,48,160),new(10,38,146),new(9,35,132),new(-21,64,174)}
        };
        Vector3[] ServicePads(bool support,float side){
            var palm=ServiceGrip(support,side).Point;
            var turn=root.rotation;
            var feed=turn;
            if(support&&handLoad>0)ServicePalm(out _,out feed);
            float reach=support?supportReach:boltReach;
            float index=Window(lastPhase,0,.073f,.914f,1);
            for(int i=0;i<5;i++){
                bool thumb=i==4;
                Vector3 tip;
                if(support){
                    var skin=frontContacts[field-FN2000][i]*.001f;
                    skin.x*=-side;
                    tip=palm+turn*(skin-RestGrip(true,side));
                }else{
                    Vector3 offset=thumb?new(-side*.039f,.02f,.004f):
                        new(-side*(.032f-.002f*i),.021f-.015f*i,.036f-.004f*i);
                    if(field==SCAR&&i is 1 or 2)offset.z+=.007f;
                    if(field==TEC9&&i is 2 or 3)offset.z-=.003f;
                    if(field==MP7&&i==3)offset.z+=.007f;
                    if(field==FN2000&&i==3)offset.y+=.004f;
                    tip=palm+turn*offset;
                }
                if(!support&&i==0){
                    var contact=trigger.TransformPoint(ShoeContact+Vector3.right*(side*.001f));
                    var resting=root.TransformPoint(ShoeContact+new Vector3(side*.021f,.016f,.022f));
                    tip=Vector3.Lerp(contact,resting,index);
                }
                if(support&&handLoad>0)
                    tip=Vector3.Lerp(tip,CarriedPad(i,palm,feed),handLoad);
                if(reach>0&&serviceLever){
                    var grip=thumb?new Vector3(side*.008f,.007f,-.014f):
                        new Vector3(side*(i*.006f-.006f),.009f-.003f*i,.008f-i*.002f);
                    var press=serviceLever.TransformPoint(Knob+grip);
                    tip=Vector3.Lerp(tip,press,reach);
                }
                pads[i]=tip;
            }
            return pads;
        }
    }
}