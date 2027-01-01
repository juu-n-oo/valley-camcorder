using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        internal ValleyPhone ActivePhone=>phone;
    }

    sealed partial class ValleyPhone
    {
        // Each cap remains part of the scan. A narrow, graded skirt takes up
        // the travel, including the second surface over the navigation ring.
        const float PhoneSize=.204f;
        const int CapCount=22;
        readonly Vector3[] capPoint=new Vector3[CapCount],capNormal=new Vector3[CapCount];
        readonly float[] capTravel=new float[CapCount];
        readonly Transform[] capJoints=new Transform[CapCount+1];
        int downCap=-1;
        Material capLight;
        ValleyYunmi handsetOwner;
        CharacterController phoneController;
        bool showKeyTargets,gripPrepared;
        Vector3 capTarget,thumbSkin,coverEdge;
        static readonly Vector3 RimNormal=new Vector3(1,.04f,.39f).normalized;
        float displayScale=1,restWeight,eyeClose;
        Vector2 screenGaze;
        Vector3 readingAngle;
        string phoneFace;
        internal float KeyErrorMm {get;private set;}=-1;
        internal float KeyTravelMm {get;private set;}
        internal float ShoulderLift {get;private set;}
        internal float ShoulderReach {get;private set;}
        internal Vector3 ReadingAngle=>readingAngle;
        internal Vector2 ReadingGaze=>screenGaze;
        internal float PhoneBlink=>eyeClose;
        internal string PhoneFace=>phoneFace;

        static Vector3 ReadPoint(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        void InitMechanism()
        {
            handsetOwner=player.GetComponent<ValleyYunmi>();
            phoneController=player.GetComponent<CharacterController>();
            showKeyTargets=BattleRules.Has("--phone-targets");
            using var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("FlipPhone/Contacts").bytes));
            if(r.ReadUInt32()!=0x31444B50 || r.ReadInt32()!=CapCount)
                throw new InvalidDataException("FlipPhone key rig");
            capJoints[0]=root;
            for(int i=0;i<CapCount;i++){
                capPoint[i]=ReadPoint(r);
                capNormal[i]=ReadPoint(r).normalized;
                capTravel[i]=r.ReadSingle();
                var node=new GameObject("Key "+i).transform;
                node.SetParent(root,false);
                node.localPosition=capPoint[i];
                capJoints[i+1]=node;
            }
            var housing=root.Find("Keypad");
            SkinKeys(housing,r);
            SkinKeys(key,r);
            if(r.BaseStream.Position<r.BaseStream.Length){
                // An updated scan includes fitted surfaces for both sides
                // of the recessed OK key. Original files remain readable.
                capPoint[12]=ReadPoint(r);
                capJoints[13].localPosition=capPoint[12];
                FitCrown(housing,r);
                FitCrown(key,r);
            }
            // The free rim is rounded. Follow a real point on its right bead
            // through the entire hinge arc, not the LCD's rectangular outline.
            float best=float.NegativeInfinity;
            foreach(var v in lid.GetComponent<MeshFilter>().sharedMesh.vertices){
                float score=Vector3.Dot(v,RimNormal);
                if(score>best){coverEdge=v;best=score;}
            }
        }

        void FitCrown(Transform panel,BinaryReader r)
        {
            var mesh=panel.GetComponent<MeshFilter>().sharedMesh;
            var points=mesh.vertices;
            int count=r.ReadInt32();
            for(int i=0;i<count;i++)points[r.ReadUInt16()]=ReadPoint(r);
            mesh.vertices=points;
            var bind=mesh.bindposes;
            bind[13]=capJoints[13].worldToLocalMatrix*panel.localToWorldMatrix;
            mesh.bindposes=bind;
            mesh.RecalculateNormals();mesh.RecalculateTangents();
        }

        void SkinKeys(Transform source,BinaryReader r)
        {
            var scan=source.GetComponent<MeshFilter>().sharedMesh;
            int count=r.ReadInt32(),movable=r.ReadInt32();
            if(count!=scan.vertexCount||movable>count)throw new InvalidDataException("Rebake phone_contacts.py after editing the scan");
            var weights=new BoneWeight[count];
            for(int i=0;i<count;i++)weights[i].weight0=1;
            for(int i=0;i<movable;i++){
                int j=r.ReadUInt16(),bone=r.ReadByte();
                float w=r.ReadByte()/255f;
                weights[j]=w<.5f?new BoneWeight{boneIndex1=bone,weight0=1-w,weight1=w}:
                    new BoneWeight{boneIndex0=bone,weight0=w,weight1=1-w};
            }
            var bind=new Matrix4x4[capJoints.Length];
            for(int i=0;i<bind.Length;i++)bind[i]=capJoints[i].worldToLocalMatrix*source.localToWorldMatrix;
            scan.bindposes=bind;scan.boneWeights=weights;
            var original=source.GetComponent<MeshRenderer>();
            if(!capLight){
                capLight=Keep(new Material(original.sharedMaterial){name="Translucent keypad legend"});
                capLight.EnableKeyword("_EMISSION");
            }
            var body=new List<int>();var caps=new List<int>();
            var tri=scan.triangles;
            for(int i=0;i<tri.Length;i+=3){
                var dest=weights[tri[i]].boneIndex0!=0&&weights[tri[i+1]].boneIndex0!=0&&weights[tri[i+2]].boneIndex0!=0?caps:body;
                dest.Add(tri[i]);dest.Add(tri[i+1]);dest.Add(tri[i+2]);
            }
            scan.subMeshCount=2;
            scan.SetTriangles(body,0,false);scan.SetTriangles(caps,1,false);
            var driven=new GameObject(source.name+" moving caps").AddComponent<SkinnedMeshRenderer>();
            driven.transform.SetParent(source,false);
            driven.quality=SkinQuality.Bone2;
            driven.sharedMesh=scan;driven.bones=capJoints;driven.rootBone=root;
            driven.sharedMaterials=new[]{original.sharedMaterial,capLight};
            driven.shadowCastingMode=ShadowCastingMode.Off;
            var bounds=scan.bounds;
            bounds.Expand(.008f);driven.localBounds=bounds;
            original.enabled=false;
        }

        void ReleaseMechanism()
        {
            if(gripPrepared&&player&&player.hands)player.hands.ReleasePhone();
            gripPrepared=false;
        }

        static float Ramp(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
        static float Window(float a,float b,float c,float d,float value)=>Ramp(a,b,value)*(1-Ramp(c,d,value));

        // The reply clock also drives the head, pupils and the shoulder
        // anchors. The regular head transform feeds the ponytail solver.
        struct Response
        {
            internal float lower,closer,lean,reply,squeeze,startle,tilt,tighten,blink;
            internal string face;
        }
        static Response React(int id,float f)
        {
            Response p=default;
            switch(id){
            case 1:
                p.closer=Ramp(.34f,.76f,f);
                p.lean=p.closer*.7f;
                p.blink=Window(.27f,.30f,.32f,.36f,f);
                break;
            case 2:
                p.lower=.95f*Window(.14f,.4f,.54f,.84f,f);
                p.tilt=4*p.lower;
                break;
            case 3:
                p.reply=Window(.17f,.4f,.53f,.82f,f);
                p.tilt=-5*p.reply;
                p.lower=.32f*Ramp(.58f,.88f,f);
                break;
            case 4:
                p.lower=.85f*Ramp(.22f,.8f,f);
                p.lean=-.55f*p.lower;
                p.blink=Window(.53f,.57f,.60f,.66f,f);
                break;
            case 5:
                p.startle=Window(0,.06f,.11f,.31f,f);
                p.closer=Ramp(.13f,.4f,f);
                p.squeeze=p.tighten=Ramp(.31f,.47f,f);
                p.face=f<.28f?"surprised":"determined";
                break;
            case 6:
                p.reply=Window(.14f,.32f,.67f,.91f,f);
                p.squeeze=.53f*Ramp(.3f,.66f,f);
                p.tilt=3*p.reply;
                break;
            case 7:
                p.tighten=Ramp(.26f,.83f,f);
                p.squeeze=p.tighten;
                p.face=f>.56f?"determined":null;
                p.lower=.38f*p.squeeze;
                break;
            case 8:
                p.reply=Window(.15f,.43f,.54f,.94f,f);
                p.tilt=-4*p.reply;
                p.lower=.52f*Ramp(.59f,.93f,f);
                break;
            case 9:
                p.tilt=-9*Window(.08f,.33f,.55f,.94f,f);
                p.reply=.9f*Window(.30f,.5f,.65f,.88f,f);
                p.blink=Window(.73f,.78f,.80f,.84f,f);
                break;
            case 10:
                p.tighten=Ramp(.54f,.82f,f);p.squeeze=p.tighten;
                p.face=f>.68f?"determined":null;
                break;
            }
            return p;
        }

        void PosePhone(float dt,float curl,float near,float check,float away,int button,float push,
            float opening=0,float closing=0,float buzz=0,int reaction=0,float feeling=0,float force=1)
        {
            var camera=player.view;
            bool exterior=handsetOwner&&handsetOwner.ThirdPerson;
            displayScale=exterior?ValleyNajin.ChildScale:1;
            if(!gripPrepared){
                player.hands.BeginPhoneGrip(player.Equipment.Assets);
                gripPrepared=true;
                if(showKeyTargets)root.gameObject.AddComponent<ValleyPhoneMotion>().phone=this;
            }
            float reading=1-Mathf.Clamp01(away);
            float touch=Mathf.Max(Mathf.Max(opening,closing),Window(.015f,.17f,.84f,.98f,curl));
            bool hasKey=button>=0&&button<CapCount&&push>=0&&push<=1;
            if(downCap>=0)capJoints[downCap+1].localPosition=capPoint[downCap];
            downCap=hasKey?button:-1;
            float press=hasKey?Window(.30f,.44f,.58f,.72f,push):0;
            int id=hasKey?button:12;
            float travel=press*capTravel[id];
            if(hasKey)capJoints[id+1].localPosition=capPoint[id]-capNormal[id]*travel;
            KeyTravelMm=travel*PhoneSize*displayScale*1000;
            capLight.SetColor("_EmissionColor",new Color(.048f,.096f,.125f)*(1-Ramp(.09f,.55f,curl)));
            Response p=React(reaction,feeling);
            // Damp an impact at the latch. The cover, display and hands
            // always share one clock and one transform, including a V switch.
            float recoil=closing*force*Ramp(.73f,.97f,curl);
            float lift=p.startle*.014f-p.lower*.037f-.011f*recoil;
            float pulse=buzz*Mathf.Sin(time*81);
            float drift=(1-p.tighten*.68f)*(.0013f*Mathf.Sin(time*2)+.0006f*Mathf.Sin(time*3.3f));
            float angle=-9+8*near-21*curl+away*38+recoil*6+.94f*pulse+press*.28f;
            float twist=5-4*near+3*opening-4*check+away*24+2*p.tighten;
            float roll=-4+3*near+2*check+away*24+drift*250+p.tilt;
            Vector3 linear=new Vector3(drift+.00054f*pulse,.0012f*Mathf.Sin(time*3)+lift,
                .0006f*press-.016f*p.closer+.012f*p.startle);
            Quaternion gripTurn=Quaternion.Euler(angle,twist,roll);
            Vector3 pose;
            // First person follows the optical frame. The world rig is
            // attached to the actor, never to the orbiting chase camera.
            Transform carrier=exterior?player.transform:camera.transform;
            if(root.parent!=carrier)root.SetParent(carrier,false);
            root.localScale=Vector3.one*(PhoneSize*displayScale/Mathf.Max(.0001f,Mathf.Abs(carrier.lossyScale.y)));
            if(exterior){
                float head=ValleyNajinAssets.Data.skeleton.headHeight*ValleyNajin.ChildScale;
                float lower=player.Prone?.52f:ValleyNajin.Crouched(phoneController)?.17f:0;
                pose=new Vector3(-.010f+away*.107f,head-lower-.135f+.047f*near+.04f*check,
                    .203f-.027f*near-.017f*check);
                pose=Vector3.Lerp(pose,new Vector3(.098f,.414f-lower*.66f,.081f),away);
                gripTurn=Quaternion.Euler(-16+12*away,0,0)*gripTurn;
            }else{
                float depth=Mathf.Lerp(.123f,.059f,near);
                depth=Mathf.Lerp(depth,.073f,check)/Mathf.Max(.34f,Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f));
                float y=.007f-.046f*near+.036f*check;
                pose=new Vector3(-.011f*(1-near-check)+.159f*away,y-.42f*away,
                    Mathf.Max(depth-.024f*away,camera.nearClipPlane+.101f-.03f*near));
            }
            root.localPosition=pose+linear*displayScale;
            root.localRotation=gripTurn;
            lid.localRotation=Quaternion.Euler(-150*curl,0,0);

            capTarget=capJoints[id+1].position;
            var n=root.TransformDirection(capNormal[id]);
            var cover=lid.TransformPoint(coverEdge);
            var rim=lid.TransformDirection(RimNormal);
            var reply=capJoints[18].position;
            bool left=capPoint[id].x<-.018f;
            float reach=hasKey?Window(0,.30f,.72f,1,push):0;
            float arch=hasKey?Mathf.Sin(reach*Mathf.PI):0;
            // When consecutive taps use the same thumb, travel directly
            // across the keypad on a raised arc. Repeated letters only
            // require a small release, not a fresh sweep from the bezel.
            if(presses!=null&&committed>0&&committed<presses.Length&&
                (!hasKey||push<.30f||push>.72f)){
                var from=presses[committed-1];
                var to=presses[committed];
                float release=from.start+.72f*from.duration;
                float land=to.start+.30f*to.duration;
                bool fromLeft=capPoint[from.button].x<-.018f;
                if(time>=release&&time<=land&&land-release<.14f&&
                    fromLeft==(capPoint[to.button].x<-.018f)){
                    float swing=Mathf.InverseLerp(release,land,time);
                    float u=Mathf.SmoothStep(0,1,swing);
                    left=fromLeft;
                    capTarget=root.TransformPoint(Vector3.Lerp(capPoint[from.button],capPoint[to.button],u));
                    n=root.TransformDirection(Vector3.Slerp(capNormal[from.button],capNormal[to.button],u));
                    reach=1;
                    arch=Mathf.Sin(swing*Mathf.PI)*(from.button==to.button?.50f:1.15f);
                }
            }
            // Both thumbs rest off the edge. Strokes on the left column
            // are shorter with the left thumb. There is no hand swap on V.
            Vector3 a=player.hands.CurrentLeft.PoseHandset(root,camera.transform,displayScale,exterior,
                capTarget,n,left?reach:0,left?arch:0,cover,rim,0,reply,p.reply,p.squeeze,curl,dt);
            Vector3 b=player.hands.CurrentRight.PoseHandset(root,camera.transform,displayScale,exterior,
                capTarget,n,left?0:reach,left?0:arch,cover,rim,touch,reply,0,p.squeeze,curl,dt);
            thumbSkin=left?a:b;
            KeyErrorMm=hasKey?Vector3.Distance(capTarget,thumbSkin)*1000:-1;
            ShoulderLift=(.012f*p.startle+.007f*p.squeeze-.009f*p.lower+.004f*recoil)*reading;
            ShoulderReach=(.019f+.015f*touch+.005f*press-.011f*p.closer)*reading;
            float glance=hasKey?Window(.02f,.2f,.66f,.98f,push):0;
            restWeight=Mathf.MoveTowards(restWeight,reading,dt*6);
            var look=new Vector2((hasKey?capPoint[id].x*2.25f*glance:.09f*Mathf.Sin(time*2.8f))+.11f*p.reply,
                -.36f-.24f*glance-.16f*p.lower-.16f*curl);
            screenGaze=Vector2.Lerp(screenGaze,look,1-Mathf.Exp(-dt*27));
            var tilt=new Vector3(21-6*near+6*curl+9*p.lower-5*p.startle+3*glance+4*p.lean,
                -2+4*touch+9*away,p.tilt*.55f+3*recoil);
            readingAngle=Vector3.Lerp(readingAngle,tilt*restWeight,1-Mathf.Exp(-dt*13));
            phoneFace=p.face;
            eyeClose=Mathf.Max(p.blink,.22f*p.squeeze);
        }

        internal void DrawKeyTargets()
        {
            if(!showKeyTargets||!root||!player||!player.view)return;
            Color saved=GUI.color;
            void Dot(Vector3 p,Color c,float size){
                var s=player.view.WorldToScreenPoint(p);
                if(s.z<=player.view.nearClipPlane)return;
                GUI.color=c;
                GUI.DrawTexture(new Rect(s.x-size*.5f,Screen.height-s.y-size*.5f,size,size),Texture2D.whiteTexture);
            }
            for(int i=0;i<CapCount;i++)Dot(capJoints[i+1].position,i==downCap?Color.yellow:Color.cyan,i==downCap?9:3);
            if(downCap>=0)Dot(thumbSkin,Color.magenta,4);
            GUI.color=saved;
        }
    }

    // Created only on --phone-targets. The normal game pays no IMGUI cost.
    public sealed class ValleyPhoneMotion : MonoBehaviour
    {
        internal ValleyPhone phone;
        void OnGUI(){if(Event.current.type==EventType.Repaint)phone?.DrawKeyTargets();}
    }
}
