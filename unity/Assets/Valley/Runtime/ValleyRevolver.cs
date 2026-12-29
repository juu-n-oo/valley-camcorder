using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        // The rotating drum and the loader have independent sets of six cases.
        // Keep ejected cases in world space while the wrist turns back down.
        sealed class Cylinder
        {
            readonly ValleyEagle gun;
            readonly Transform pivot,drum,loader;
            readonly Transform[] cases=new Transform[6],balls=new Transform[6],fresh=new Transform[6];
            readonly Vector3[] origins=new Vector3[6];
            readonly Quaternion[] turns=new Quaternion[6];
            int loaded=6;
            bool spilled;
            readonly float[] floorY=new float[6];
            int landed;
            internal int Cases {get;private set;}
            internal int Live {get;private set;}
            internal int Incoming {get;private set;}
            internal Cylinder(ValleyEagle gun)
            {
                this.gun=gun;
                var root=gun.root;
                pivot=Node(root,"Swing arm");
                drum=root.Find("Drum");drum.SetParent(pivot,false);
                root.Find("Yoke").SetParent(pivot,false);
                loader=root.Find("Loader");
                var brass=root.Find("Brass");var cup=root.Find("Cup");
                cup.SetParent(brass,false);
                var bead=Node(brass,"BB",pellet);
                bead.localPosition=Vector3.forward*.022f;
                bead.localScale=Vector3.one*1.29f;
                for(int i=0;i<6;i++){
                    cases[i]=i==0?brass:Object.Instantiate(brass,root,false);
                    balls[i]=cases[i].Find("BB");
                    fresh[i]=Object.Instantiate(brass,root,false);
                }
                Pose(6,0,0);
            }
            static Vector3 Slot(int i)=>Quaternion.Euler(0,0,-i*60)*Vector3.up*.013f;
            internal void Reset(){loaded=6;Pose(6,0,0);}
            internal void Pose(int count,float t,float recoil)
            {
                var root=gun.root;
                if(t==0){
                    if(gun.lastPhase>.95f&&count>0)loaded=count;
                    loaded=Mathf.Max(count,loaded);
                    spilled=false;landed=0;
                }
                float open=Ease(t,.08f,.21f)*(1-Ease(t,.81f,.92f));
                float eject=Ease(t,.245f,.321f);
                float seat=Ease(t,.545f,.685f);
                float remove=Ease(t,.70f,.81f);
                pivot.localPosition=new Vector3(-.051f*open,.056f-.012f*open,.045f);
                pivot.localRotation=Quaternion.Euler(0,-9*open,0);
                int spent=loaded-count;
                drum.localRotation=Quaternion.Euler(0,0,60*(spent-recoil)*(1-Ease(t,.39f,.50f)));
                gun.hammer.localRotation=Quaternion.Euler(-29*recoil,0,0);
                var hinge=new Vector3(0,.055f,0);
                gun.hammer.localPosition=hinge-gun.hammer.localRotation*hinge;
                Pivot(gun.trigger,gun.TriggerPivot(new Vector3(0,.027f,.035f)),21*gun.Press);
                var offset=new Vector3(-.126f,-.101f,-.09f)*(1-Ease(t,.41f,.55f)+remove)
                    +Vector3.back*(.074f*(1-seat+remove));
                loader.gameObject.SetActive(t>.41f&&t<.81f);
                loader.position=pivot.TransformPoint(offset+Vector3.back*.028f);
                loader.rotation=pivot.rotation;
                int next=gun.npc?6:Mathf.Min(6,count+gun.reserve);
                Cases=Live=Incoming=0;
                for(int i=0;i<6;i++){
                    var shell=cases[i];
                    // The last case leaves 65 ms after the first. At chest height
                    // or on a slope it may still be airborne at 55% of the reload.
                    // Keep the original release window, then finish only known falls.
                    bool falling=(landed&(1<<i))==0&&(!spilled||!float.IsNegativeInfinity(floorY[i]));
                    bool present=i<loaded&&(t<.55f||falling&&t<.71f);
                    shell.gameObject.SetActive(present);
                    if(present){
                        Cases++;
                        balls[i].gameObject.SetActive(i>=spent);
                        if(i>=spent)Live++;
                        if(!spilled){
                            origins[i]=drum.TransformPoint(Slot(i)-Vector3.forward*(eject*.048f));
                            turns[i]=drum.rotation;
                        }
                        float age=Mathf.Max(0,(t-.321f)*2.65f-i*.013f);
                        // Let the extractor fan the cases clear of the wrist, then fall independently.
                        var v=turns[i]*(Slot(i)*36+Vector3.left*.38f-Vector3.forward*.39f);
                        var at=origins[i]+v*age+Vector3.down*(4.9f*age*age);
                        if(!spilled&&t>=.321f){
                            floorY[i]=Physics.Raycast(origins[i]+Vector3.ProjectOnPlane(v,Vector3.up)*.39f,Vector3.down,out var floor,2.8f,
                                gun.owner.interactionMask,QueryTriggerInteraction.Ignore)?floor.point.y+.006f:float.NegativeInfinity;
                        }
                        if(t>=.321f&&at.y<=floorY[i]){
                            at.y=floorY[i];
                            if((landed&(1<<i))==0){
                                landed|=1<<i;
                                if(i%2==0&&!gun.owner.world.Map.RiverAbove(at))gun.owner.sound.CaseRing(at,true,i,!gun.npc);
                            }
                        }
                        shell.SetPositionAndRotation(at,turns[i]*Quaternion.Euler(age*(620+i*57),age*(i-2)*216,0));
                    }
                    bool insert=t>.41f&&i<next;
                    fresh[i].gameObject.SetActive(insert);
                    if(insert){
                        Incoming++;
                        fresh[i].SetPositionAndRotation(pivot.TransformPoint(Slot(i)+(t<.70f?offset:Vector3.zero)),pivot.rotation);
                    }
                }
                if(t>=.321f)spilled=true;
                // Stagger the metal contacts as pairs clear the ejector star.
                for(int pair=1;pair<loaded;pair+=2){
                    float moment=.321f+(.013f*pair+.008f)/2.65f;
                    if(t>=moment&&gun.lastPhase<moment)gun.owner.sound.CaseRing(cases[pair].position,false,pair,!gun.npc);
                }
                void At(float phase,string clip){if(gun.lastPhase<phase&&t>=phase)gun.Cue(clip);}
                At(.10f,"Latch");At(.28f,"Spill");At(.405f,"Fabric");At(.635f,"Seat");At(.865f,"Rack");
            }
            internal Vector3 Palm(float t)
            {
                var latch=pivot.TransformPoint(-.02f,-.016f,0);
                var grasp=loader.TransformPoint(-.028f,-.016f,-.006f);
                return Vector3.Lerp(latch,grasp,Ease(t,.30f,.41f)*(1-Ease(t,.78f,.88f)));
            }
        }
        internal readonly bool Revolver;
        readonly Cylinder cylinder;
        internal int VisibleCases=>cylinder.Cases;
        internal int VisibleBalls=>cylinder.Live;
        internal int IncomingCases=>cylinder.Incoming;
        void RevolverPose(float t,float snap)
        {
            float raise=Raise(t),tip=Ease(t,.14f,.28f)*(1-Ease(t,.38f,.53f));
            var pos=Vector3.Lerp(new Vector3(.024f,-.132f,.436f),new Vector3(0,-.089f,.376f),aim);
            pos+=raise*new Vector3(.063f,.023f,-.068f)+tip*new Vector3(.008f,.003f,.016f);
            pos+=new Vector3(.05f,-.33f,-.1f)*(1-draw)+new Vector3(0,.012f,-.029f)*snap;
            root.localPosition=pos/rigScale;
            root.localRotation=Quaternion.Euler(-5*(1-aim)-snap*27-raise*14-tip*51-32*(1-draw),
                -4*(1-aim)-raise*33+tip*28,raise*12+snap*4);
        }
    }
}
