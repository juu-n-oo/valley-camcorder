using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    // A tiny rest-pose table baked against each closed FBX. Runtime motion
    // remains skeletal: only the wrist goal and the rotations of the three
    // links are adjusted. No vertex or physics queries in the rendering loop.
    internal sealed class ValleyScanGrip
    {
        // The capture follows each moving part in receiver space. Retain a
        // short sequence of directions and palm corrections, not a second rig.
        // A single binary search is shared by the torso, hand and display passes.
        sealed class Key
        {
            internal readonly float time,weight;
            internal readonly Vector3 shift;
            internal readonly Vector3[] points=new Vector3[20];
            internal readonly Quaternion axes;
            internal Key(BinaryReader reader){
                time=reader.ReadSingle();weight=reader.ReadSingle();
                Vector3 Next()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle())*.001f;
                shift=Next();
                for(int i=0;i<points.Length;i++)points[i]=Next();
                axes=Quaternion.LookRotation(points[0]-points[12],points[16]-points[12]);
            }

            // Solve in the prop's local coordinates once. On a short exposed
            // base the remaining fingers curl underneath the working pads.
            internal Key(Key reference,int id,Vector3 from,Quaternion spin,Vector3 displacement,Quaternion basis){
                weight=1;
                shift=spin*reference.shift+displacement;
                var center=ValleyEagle.MagazinePalm(id)+displacement;
                for(int i=0;i<points.Length;i++)points[i]=center+spin*(reference.points[i]-from);
                void Pad(int digit,float x,float y,float z){
                    Slide(points,digit,basis*(new Vector3(x,y,z)*.001f));
                }
                switch(id){
                    case 6:Pad(2,-.41f,1.11f,-1.08f);break;
                    case 7:Pad(3,-.47f,2.22f,-1.67f);break;
                    case 9:Pad(0,-2.44f,-2.89f,.01f);Pad(4,1.49f,-.02f,.17f);break;
                    case 10:Pad(0,-2.46f,.02f,-2.58f);break;
                    case 21:Pad(0,4.55f,-1.01f,-4.6f);break;
                    case 22:Pad(1,-2.13f,.15f,0);break;
                    case 25:
                        Pad(0,0,-.11f,-2.58f);Pad(3,-1.31f,.17f,2.93f);
                        Pad(4,4.45f,.16f,3.03f);break;
                    case 26:Pad(0,4.31f,-5.58f,-.01f);Pad(2,.73f,2.29f,.01f);break;
                    case 27:Pad(1,-1.93f,-.01f,.01f);break;
                    case 29:Pad(4,1.98f,0,.01f);break;
                }
                axes=Quaternion.LookRotation(points[0]-points[12],points[16]-points[12]);
            }
        }
        internal readonly struct Motion
        {
            readonly Key from,to,wrap;
            readonly float w,clasp;
            readonly Quaternion spin;
            readonly Vector3 at;
            Motion(Key a,Key b,float blend,Key hold,float amount,Transform mag){
                from=a;to=b;w=blend;wrap=hold;clasp=amount;
                spin=amount>0?mag.localRotation:Quaternion.identity;
                at=amount>0?mag.localPosition:Vector3.zero;
            }
            internal bool Active=>from!=null;
            // Only reach and release are interpolated in receiver space.
            // During contact, follow the actual transform at the current
            // phase. Interpolating captured world points cut corners on
            // fast arcs, especially at the two edges of the pocket carry.
            internal float Amount=>Mathf.Max(clasp,Mathf.SmoothStep(0f,1f,Mathf.LerpUnclamped(from.weight,to.weight,w)));
            internal Vector3 Shift{
                get{
                    var raw=Vector3.LerpUnclamped(from.shift,to.shift,w);
                    return clasp>0?Vector3.LerpUnclamped(raw,spin*wrap.shift,clasp):raw;
                }
            }
            internal Quaternion Axes{
                get{
                    if(clasp>=1)return spin*wrap.axes;
                    var raw=Quaternion.SlerpUnclamped(from.axes,to.axes,w);
                    return clasp>0?Quaternion.SlerpUnclamped(raw,spin*wrap.axes,clasp):raw;
                }
            }
            internal Vector3 Point(int k){
                var raw=Vector3.LerpUnclamped(from.points[k],to.points[k],w);
                return clasp>0?Vector3.LerpUnclamped(raw,at+spin*wrap.points[k],clasp):raw;
            }
            internal Vector3 Link(int digit,int part){
                int k=digit*4+part;
                if(clasp>=1)return spin*(wrap.points[k+1]-wrap.points[k]);
                Vector3 a=from.points[k+1]-from.points[k],b=to.points[k+1]-to.points[k];
                var raw=Vector3.Dot(a,b)<0?Vector3.SlerpUnclamped(a,b,w):Vector3.LerpUnclamped(a,b,w);
                return clasp>0?Vector3.SlerpUnclamped(raw,spin*(wrap.points[k+1]-wrap.points[k]),clasp):raw;
            }
            internal static Motion Sample(int id,bool support,int kind,float time,Transform magazine=null){
                int slot=id*6+kind*2+(support?1:0);
                if(clips==null||(uint)slot>=clips.Length||clips[slot]==null)return default;
                var keys=clips[slot];
                int lo=0,hi=keys.Length-1;
                if(time<=keys[lo].time||time>=keys[hi].time)return default;
                while(hi-lo>1){
                    int mid=(lo+hi)>>1;
                    if(keys[mid].time<time)lo=mid;
                    else hi=mid;
                }
                var a=keys[lo];var b=keys[hi];
                if(a.weight<=0&&b.weight<=0)return default;
                var wrap=magazine&&support&&kind>0&&(uint)id<wraps.Length?wraps[id]:null;
                float hold=0;
                if(wrap!=null){
                    float outAt=ValleyEagle.UnlatchAt(id),seated=ValleyEagle.SeatAt(id);
                    float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(outAt-.093f,outAt,time));
                    float release=id>=18?.723f:Mathf.Min(.778f,seated+.076f);
                    hold=reach*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(seated,release,time)));
                }
                return new Motion(a,b,(time-a.time)/(b.time-a.time),wrap,hold,magazine);
            }
        }
        static Key[][] clips;
        static void LoadAnimations(){
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--raw-service")>=0)return;
            var data=Resources.Load<TextAsset>("ScanArms/HandMotions");
            if(!data)return;
            using var reader=new BinaryReader(new MemoryStream(data.bytes));
            if(reader.ReadInt32()!=1)return;
            int count=reader.ReadInt32();
            clips=new Key[6*32][];
            for(int i=0;i<count;i++){
                int key=reader.ReadInt32(),length=reader.ReadInt32();
                var keys=clips[key]=new Key[length];
                for(int j=0;j<length;j++)keys[j]=new Key(reader);
            }
            for(int id=0;id<wraps.Length;id++)
                if(ValleyEagle.Detachable(id))wraps[id]=SeatedWrap(id);
        }
        static readonly Key[] wraps=new Key[32];

        static Key SeatedWrap(int id){
            // Choose an existing hand formation with uncrossed digits. Remove
            // its prop transform, then place it on the measured lower shell.
            // Coordinates below are in the parked receiver's mm grid.
            Key Fit(int source,float time,float x,float y,float z,float pitch,float yaw,float roll){
                var stream=clips[source*6+3];
                if(stream==null||stream.Length==0)return null;
                var k=stream[0];
                foreach(var frame in stream)if(Mathf.Abs(frame.time-time)<Mathf.Abs(k.time-time))k=frame;
                if(Mathf.Abs(k.time-time)>.006f||k.weight<.99f)return null;
                var framePose=ValleyEagle.CapturedFeedPose(source,k.time);
                var old=ValleyEagle.SeatedMagazine(source);
                var local=Quaternion.Inverse(ValleyEagle.SeatedMagazine(id).rotation);
                var spin=local*Quaternion.Euler(pitch,yaw,roll)*old.rotation*Quaternion.Inverse(framePose.rotation);
                var origin=framePose.position+framePose.rotation*ValleyEagle.MagazinePalm(source);
                return new Key(k,id,origin,spin,local*(new Vector3(x,y,z)*.001f),local);
            }
            return id switch{
                6=>Fit(6,.69218f,9.2f,-21.12f,-1.24f,-5.81f,-3.37f,2.86f),
                7=>Fit(9,.51615f,-.6f,.28f,-6.29f,10.51f,13.32f,2.94f),
                9=>Fit(9,.34948f,1.97f,-11.35f,-5.86f,-14.48f,19.31f,-5.73f),
                10=>Fit(10,.16584f,6.3f,-3.81f,-3.45f,-.7f,-3.46f,-3.44f),
                11=>Fit(11,.56419f,-4.35f,-27.7f,-11.2f,-1.4f,10.21f,-5.95f),
                18=>Fit(10,.68781f,.1f,-5.39f,7.59f,.77f,-9.65f,.82f),
                20=>Fit(11,.3032f,.55f,.63f,-2.26f,.15f,.49f,.06f),
                21=>Fit(6,.501f,4.12f,-4.22f,.78f,3.79f,-20.33f,-4.18f),
                22=>Fit(6,.51571f,-8.08f,5.47f,-1.12f,-.44f,-22.45f,-1.17f),
                23=>Fit(9,.15252f,-7.12f,1.09f,.64f,-1,-20.04f,-7.08f),
                24=>Fit(6,.501f,-7.54f,-.17f,.45f,.84f,-20.36f,.22f),
                // Keep all pads below the sloping stationary collar.
                25=>Fit(9,.42524f,2.01f,-27.42f,2.74f,-6.36f,-5.16f,4.25f),
                26=>Fit(10,.70155f,-17.04f,-6.9f,-8.23f,-.63f,-29.58f,21.71f),
                27=>Fit(7,.16024f,-5.65f,-12.82f,-2.03f,.59f,-21.51f,-10.64f),
                29=>Fit(7,.17616f,-5.85f,-3.71f,-4.9f,1.75f,-25.14f,-6.24f),
                _=>null};
        }
        static ValleyScanGrip[] slots;
        internal readonly bool Mirrored;
        ValleyScanGrip opposite;
        // The left firing hand on the bicycle wraps the opposite side of the
        // same grip. Reflect all 20 reference landmarks together in local
        // receiver space, never the weapon or its text/controls.
        ValleyScanGrip(ValleyScanGrip source){
            Mirrored=true;
            offset=Vector3.Reflect(source.offset,Vector3.right);
            for(int i=0;i<pose.Length;i++)pose[i]=Vector3.Reflect(source.pose[i],Vector3.right);
            // One-handed support needs extra room on the shorter grips.
            // Slots 6 and 9 already carry corrected wraps before reflection.
            if(source==Find(11,false)){Fan(2,12);Fan(3,4);}
            else if(source==Find(21,false)){Fan(1,6);Fan(2,11);Fan(3,18);}
        }

        // Rotate around the base-to-pad axis so neither endpoint moves.
        void Fan(int finger,float angle){
            int i=4*finger;
            var turn=Quaternion.AngleAxis(angle,pose[i+3]-pose[i]);
            for(int j=i+1;j<i+3;j++)pose[j]=pose[i]+turn*(pose[j]-pose[i]);
        }

        // A nearly straight index cannot shorten by changing each authored
        // tangent's magnitude. Fold at its middle joint and move the final
        // pair as one, retaining the distal angle through the pressure arc.
        internal void PressedLinks(float amount,out Vector3 proximal,out Vector3 middle,out Vector3 end){
            var outside=Mirrored?Vector3.left:Vector3.right;
            SolveLinks(pose,0,Vector3.back*(.0032f*amount),outside*(.002f*amount),out proximal,out middle,out end);
        }

        // Slide the pad along a captured surface without rescaling the
        // skeleton or moving the metacarpal. Adjust only the fixed wrap.
        void SlidePad(int finger,float x,float y,float z)=>Slide(pose,finger,new Vector3(x,y,z)*.001f);
        static void Slide(Vector3[] pose,int finger,Vector3 shift){
            int i=4*finger;
            SolveLinks(pose,i,shift,Vector3.zero,out var a,out var b,out var c);
            if((pose[i]+a+b+c-pose[i+3]-shift).sqrMagnitude>1e-10f)return;
            pose[i+1]=pose[i]+a;pose[i+2]=pose[i+1]+b;pose[i+3]=pose[i+2]+c;
        }
        static void SolveLinks(Vector3[] pose,int i,Vector3 shift,Vector3 bias,out Vector3 proximal,out Vector3 middle,out Vector3 end){
            proximal=pose[i+1]-pose[i];middle=pose[i+2]-pose[i+1];end=pose[i+3]-pose[i+2];
            var goal=pose[i+3]-pose[i]+shift;
            float span=goal.magnitude;
            if(span<.0001f)return;
            var axis=goal/span;
            var pole=Vector3.ProjectOnPlane(proximal+bias,axis);
            if(pole.sqrMagnitude<1e-12f)return;
            var remaining=middle+end;
            float d=(span*span+proximal.sqrMagnitude-remaining.sqrMagnitude)/(2f*span);
            float height=Mathf.Sqrt(Mathf.Max(0,proximal.sqrMagnitude-d*d));
            proximal=axis*d+pole.normalized*height;
            var arc=Quaternion.FromToRotation(remaining,goal-proximal);
            middle=arc*middle;
            end=arc*end;
        }
        internal ValleyScanGrip LeftGrip=>opposite??=new ValleyScanGrip(this);
        readonly Vector3 offset;
        readonly Vector3[] pose=new Vector3[20];

        ValleyScanGrip(BinaryReader reader)
        {
            Vector3 Next()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle())*.001f;
            offset=Next();
            for(int i=0;i<pose.Length;i++)pose[i]=Next();
        }
        internal static void Prepare()
        {
            if(slots!=null)return;
            slots=new ValleyScanGrip[64];
            LoadAnimations();
            var source=Resources.Load<TextAsset>("ScanArms/GripSurfaces");
            if(!source)return;
            using var reader=new BinaryReader(new MemoryStream(source.bytes));
            if(reader.ReadInt32()!=1)return;
            int count=reader.ReadInt32();
            for(int i=0;i<count;i++)slots[reader.ReadInt32()]=new ValleyScanGrip(reader);
            // The middle PIP rose into the trigger guard on this narrow
            // frame. Settle the three lower digits before deriving left grip.
            var narrow=Find(9,false);
            if(narrow!=null){narrow.Fan(1,-28);narrow.Fan(2,-11);narrow.Fan(3,-6);}

            // Avoid compressing the middle and ring fingers into one row.
            // Fanning preserves both endpoints. A pad slide is needed when
            // the endpoints themselves touch. All shifts are in model mm.
            Find(6,false)?.Fan(2,-14);
            // Clear the visible lower split on the outside of the grip.
            // The short green grip is supported against the firing fingers.
            Find(6,true)?.SlidePad(3,0,0,3.5f);
            Find(7,true)?.SlidePad(0,0,1.1f,-1.35f);
            Find(9,true)?.SlidePad(3,0,0,3.6f);
            Find(10,true)?.SlidePad(3,0,0,3.5f);
            Find(12,false)?.Fan(1,5);
            Find(15,true)?.Fan(0,-8);
            var breakGrip=Find(15,false);
            breakGrip?.SlidePad(1,1.2f,-.4f,.9f);
            breakGrip?.SlidePad(2,0,-3.8f,0);
            var fore=Find(19,true);
            fore?.SlidePad(0,0,0,-1.5f);
            fore?.SlidePad(1,0,-.4f,1.05f);
            var rear=Find(27,false);
            rear?.SlidePad(1,0,.7f,1.4f);
            rear?.SlidePad(2,0,-3.45f,2.95f);
            var lead=Find(27,true);
            lead?.SlidePad(0,0,0,-.85f);
            lead?.SlidePad(1,0,-1.45f,1.05f);
        }
        internal static ValleyScanGrip Find(int slot,bool support)
        {
            int key=2*slot+(support?1:0);
            return slots!=null&&(uint)key<slots.Length?slots[key]:null;
        }
        // The three metacarpal origins form a basis shared by shoulder aim,
        // reload, and the lowered draw pose. The wrist turns around its palm
        // contact, so a camera change cannot reverse the middle knuckle.
        internal Quaternion PalmAxes=>Quaternion.LookRotation(pose[0]-pose[12],pose[16]-pose[12]);
        internal Vector3 Link(int finger,int segment)
        {
            int i=finger*4+segment;
            return pose[i+1]-pose[i];
        }
        internal ValleyHandContact Palm(Transform root,ValleyHandContact raw,float weight)
            =>new ValleyHandContact(raw.Point+root.TransformVector(offset)*weight,raw.Rotation,raw.Weight,raw.Anchored,raw.IndexPad);

        internal void Pads(Transform root,Vector3[] targets,float weight,float press)
        {
            if(targets==null||weight<=0)return;
            var matrix=root.localToWorldMatrix;
            for(int i=0;i<5;i++){
                var p=pose[4*i+3];
                if(i==0)p.z-=.0032f*press;
                targets[i]=Vector3.Lerp(targets[i],matrix.MultiplyPoint3x4(p),weight);
            }
        }
    }

    internal sealed partial class ValleyEagle
    {
        // A pump and a break-action fore-end carry the entire grip frame.
        // The other hand stays planted even while its partner is reloading.
        float posedCycle=1;
        int serviceClip;
        float servicePhase=-1;
        int lastWeapon=-1;
        ValleyScanGrip.Motion workLeft,workRight;
        internal ValleyScanGrip.Motion ServiceMotion(int id,bool support){
            int type=lastPhase>0?((Long?emptyStart:ammo==0)?2:1):0;
            float time=type==0?posedCycle:lastPhase;
            if(time<=0||time>=1)return default;
            if(type!=serviceClip||time!=servicePhase||id!=lastWeapon){
                serviceClip=type;servicePhase=time;lastWeapon=id;
                // The old left clip 117/119 followed a shared detachable
                // magazine. Slot 19 now feeds individual rounds with the
                // right hand; keep the support grip on the fore-end.
                workLeft=id==19&&type>0?default:ValleyScanGrip.Motion.Sample(id,true,type,time,mag);
                workRight=ValleyScanGrip.Motion.Sample(id,false,type,time);
            }
            return support?workLeft:workRight;
        }
        internal Transform GripSpace(bool support)
        {
            if(!support)return root;
            if(M30)return slide;
            if((M1897||Spas||field==28)&&pump)return pump;
            return root;
        }
        internal float RestingHand(bool support)
        {
            float amount=0;
            if(support){
                if(Long){
                    amount=Mathf.Max(handLoad,supportReach);
                    if(RightService)amount=Mathf.Max(amount,SupportReturn(lastPhase));
                    if(field==21)amount=Mathf.Max(amount,Window(lastPhase,.72f,.81f,.82f,.87f));
                }else if(Shotgun){
                    if(M30)amount=Mathf.Max(unlatchReach,reach);
                    else if(M1897||field==28)amount=reach;
                }else if(reload>0){
                    amount=Revolver?Window(lastPhase,.02f,.16f,.87f,1):
                        Mathf.Max(Window(lastPhase,.01f,.145f,.73f,.80f),Tactical?0:Window(lastPhase,.73f,.82f,.89f,1));
                }
            }else{
                if(Long)amount=boltReach;
                if(M1887)amount=Mathf.Max(reach,LeverOpen);
                if(Spas&&field!=28)amount=reach;
            }
            return 1-Mathf.SmoothStep(0,1,amount);
        }
    }
}
