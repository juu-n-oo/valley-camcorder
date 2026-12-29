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
        }
        internal readonly struct Motion
        {
            readonly Key from,to;
            readonly float w;
            Motion(Key a,Key b,float blend){from=a;to=b;w=blend;}
            internal bool Active=>from!=null;
            // Start and end at the current weapon's fitted rest pose even
            // when the reference clip was baked with an older grip offset.
            internal float Amount=>Mathf.SmoothStep(0f,1f,Mathf.LerpUnclamped(from.weight,to.weight,w));
            internal Vector3 Shift=>Vector3.LerpUnclamped(from.shift,to.shift,w);
            internal Quaternion Axes=>Quaternion.SlerpUnclamped(from.axes,to.axes,w);
            internal Vector3 Point(int k)=>Vector3.LerpUnclamped(from.points[k],to.points[k],w);
            internal Vector3 Link(int digit,int part){
                int k=digit*4+part;
                Vector3 a=from.points[k+1]-from.points[k],b=to.points[k+1]-to.points[k];
                return Vector3.Dot(a,b)<0?Vector3.SlerpUnclamped(a,b,w):Vector3.LerpUnclamped(a,b,w);
            }
            internal static Motion Sample(int id,bool support,int kind,float time){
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
                return new Motion(a,b,(time-a.time)/(b.time-a.time));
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
            // Slot 9 already carries the corrected wrap before reflection.
            if(source==Find(6,false))Fan(2,14);
            else if(source==Find(11,false)){Fan(2,12);Fan(3,4);}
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
            proximal=pose[1]-pose[0];middle=pose[2]-pose[1];end=pose[3]-pose[2];
            var goal=pose[3]-pose[0]-Vector3.forward*(.0032f*amount);
            float span=goal.magnitude;
            if(span<.0001f)return;
            var axis=goal/span;
            var outside=Mirrored?Vector3.left:Vector3.right;
            var pole=Vector3.ProjectOnPlane(proximal+outside*(.002f*amount),axis);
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
                workLeft=id==19&&type>0?default:ValleyScanGrip.Motion.Sample(id,true,type,time);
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
