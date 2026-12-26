using UnityEngine;
using System.Collections.Generic;
namespace ValleyCamcorder
{
    // One timeline drives the hand, the prop, and its swept contact segment.
    internal sealed class ValleyMelee
    {
        internal const int Club=33,Yedo=34;
        internal static bool IsWeapon(int id)=>id is Club or Yedo;
        internal int id;
        internal bool Active=>id!=0;
        internal bool Swinging=>Active&&phase>0&&phase<1;
        internal Transform root;
        readonly ValleyPlayer owner;
        readonly ValleyCharacterDemo actor;
        readonly RaycastHit[] hits=new RaycastHit[24];
        readonly Vector3[] tips=new Vector3[5];
        readonly Dictionary<int,Transform> models=new();
        static readonly Dictionary<string,Material> finish=new();
        float draw,phase,previous,buffer,rebound,stun;
        int style,series,queued;
        bool spent,played,hasPose,splashed;
        Vector3 lastBase,lastTip;
        internal int Blocks,Hits;
        internal float Twist=>Active?(style==1?-1:1)*(.39f*Load-.62f*Cut+.23f*Ease(.65f,1))*Mathf.Sin(phase*Mathf.PI):0;
        float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,phase));
        float Load=>Ease(0,.29f)*(1-Ease(.3f,.53f));
        float Cut=>Ease(.285f,.68f)*(1-Ease(.71f,1));
        bool Stab=>id==Yedo&&style==3;
        bool Guard=>Swinging&&!spent&&phase>.27f&&phase<.66f&&stun<=0;
        internal ValleyMelee(ValleyPlayer p,ValleyCharacterDemo npc=null){owner=p;actor=npc;}
        static GameObject wood,steel;
        internal static void Prepare(){
            if(!wood)wood=Resources.Load<GameObject>("HandWeapons/Club");
            if(!steel)steel=Resources.Load<GameObject>("HandWeapons/Yedo");
            Paint("Club");Paint("Yedo");
        }
        static Material Paint(string name){
            string key=name;
            if(finish.TryGetValue(key,out var m)&&m)return m;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            m=new Material(shader){name=key+" melee"};
            {
                m.SetTexture("_BaseMap",Resources.Load<Texture2D>("HandWeapons/"+name+"_basecolor"));
                m.SetTexture("_BumpMap",Resources.Load<Texture2D>("HandWeapons/"+name+"_normal"));
                m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",.63f);
                m.SetTexture("_MetallicGlossMap",Resources.Load<Texture2D>("HandWeapons/"+name+"_rm"));
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic",name=="Yedo"?.56f:.015f);
            }
            m.SetFloat("_Smoothness",name=="Yedo"?.61f:.31f);
            return finish[key]=m;
        }
        internal void Hide(){
            if(root)root.gameObject.SetActive(false);
            pendingContact=false;id=queued=0;phase=draw=buffer=stun=rebound=0;hasPose=false;
        }
        internal void Equip(int item){
            if(item==id)return;
            Hide();
            string name=item==Club?"Club":"Yedo";
            if(!models.TryGetValue(item,out root)||!root){
                if(!wood||!steel)Prepare();
                var prefab=item==Club?wood:steel;
                if(!prefab){Debug.LogError("Missing melee "+name);return;}
                root=Object.Instantiate(prefab,actor?actor.transform:owner.transform).transform;
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
                    r.sharedMaterial=Paint(name);
                    if(r.name.StartsWith("Sheath"))r.gameObject.SetActive(false);
                }
                models[item]=root;
            }
            root.gameObject.SetActive(true);id=item;
        }
        internal void Step(float dt,bool primary,bool secondary){
            if(!Active)return;
            draw=Mathf.Min(1,draw+dt/.46f);
            stun=Mathf.Max(0,stun-dt);rebound=Mathf.Max(0,rebound-dt*3.7f);
            if(buffer>0)buffer-=dt;
            if(primary||secondary){queued=secondary?2:1;buffer=draw<1?.55f:.235f;}
            if(phase>=1)phase=0;
            if(draw>=1&&phase==0&&stun<=0&&buffer>0){
                style=(queued-1)*2+(series++&1);phase=.001f;buffer=0;spent=played=splashed=false;
            }
            previous=phase;
            if(phase>0)phase=Mathf.Min(1,phase+dt/(Stab?.76f:style>=2?.83f:id==Club?.71f:.61f));
        }
        internal void Patrol(int item,float progress,int action){
            Equip(item);
            if(!Active)return;
            if(progress<phase||phase==0){spent=played=splashed=false;hasPose=false;}
            previous=phase;phase=progress;draw=Mathf.Clamp01(progress*4.8f);
            style=action;rebound=Mathf.Max(0,rebound-Time.deltaTime*4);stun=Mathf.Max(0,stun-Time.deltaTime);
        }
        internal void Flinch(){spent=true;stun=.29f;rebound=.7f;buffer=0;}
        internal void Pose(Vector3 shoulder,Quaternion aim,float side,float reach,float gait,out Vector3 palm,out Quaternion rotation){
            float unsheath=Mathf.SmoothStep(0,1,draw),lift=Mathf.Sin(unsheath*Mathf.PI);
            float swing=Ease(.29f,.66f)*(1-Ease(.69f,1));
            float sign=style==1?-1:1;
            float back=Load,drive=Ease(.32f,.53f)*(1-Ease(.57f,.96f));
            float yaw=(style==1?-21:9)+sign*(64*back-97*swing);
            float pitch=-49-12*back+37*drive+8*swing;
            if(style>=2){yaw=12+23*back-29*swing;pitch=-48-74*back+84*swing;}
            if(Stab){yaw=10+16*back-12*drive;pitch=-49+47*Ease(.1f,.35f)*(1-Ease(.68f,.95f));}
            // Let wrist rotation trail the elbow. The grip stays fixed in hand space.
            float lag=Ease(.36f,.72f)*(1-Ease(.74f,1));
            float follow=Ease(.58f,.74f)*(1-Ease(.74f,.97f));
            if(!Stab){
                yaw+=sign*((style>=2?8:19)*(swing-lag)-9*follow);
                pitch+=12*follow-6*(drive-lag);
            }
            float idle=1-Mathf.Sin(phase*Mathf.PI);
            Vector3 local=new(.075f+sign*(.24f*back-.42f*swing),-.36f+.28f*drive+.12f*back,.69f+.30f*drive-.27f*back);
            // Bring the shortened club across the midline on a returning sweep.
            if(style==1)local.x-=(id==Club?.46f:.19f)*drive;
            if(style>=2)local=new Vector3(.08f+.27f*back-.25f*swing,-.34f+.72f*back+.21f*drive-.2f*swing,.66f-.43f*back+.31f*drive);
            if(Stab)local=new Vector3(.11f-.22f*drive,-.31f+.19f*drive,.63f-.24f*back+.37f*drive);
            local+=new Vector3(-sign*.044f*follow,-.072f*follow,.055f*Mathf.Sin(Mathf.PI*drive)*swing);
            local+=new Vector3(.04f*rebound,.08f*rebound+.025f*idle*Mathf.Sin(gait),-.33f*rebound);
            local=Vector3.Lerp(new Vector3(-.38f,-.62f,.31f),local,unsheath)+new Vector3(0,.21f,.17f)*lift;
            local.x*=side;
            palm=shoulder+aim*(Vector3.ClampMagnitude(local,1)*reach);
            rotation=aim*Quaternion.Euler(Mathf.Lerp(-16,pitch-28*rebound,unsheath),side*Mathf.Lerp(-58,yaw,unsheath),side*(12+12*back-14*lag+6*follow));
        }
        internal void Hands(ValleyHands.Chain hand,Transform view,float dt,bool bike,float gait){
            float side=bike?-1:1;
            var aim=view.rotation;
            var shoulder=hand.MeleeShoulder(view);
            Pose(shoulder,aim,side,bike?.335f:.36f,gait,out var palm,out var turn);
            if(!bike&&!owner.GetComponent<ValleyYunmi>().ThirdPerson){
                // Frame the hand just inside the lower edge. Retain the wrist arc.
                var local=view.InverseTransformPoint(palm);
                float visible=Mathf.SmoothStep(0,1,draw);
                var framed=new Vector3(.119f+.098f*(float)System.Math.Tanh((local.x-.19f)*5),
                    -.105f+.054f*(float)System.Math.Tanh((local.y+.26f)*6),Mathf.Clamp(local.z+.083f,.28f,.42f));
                palm=view.TransformPoint(Vector3.Lerp(local,framed,visible));
            }
            var gripRotation=Quaternion.LookRotation(turn*Vector3.down,-side*(turn*Vector3.right));
            var grip=new ValleyHandContact(palm,gripRotation,1,true);
            palm+=hand.GripReachCorrection(view,grip);
            grip=new ValleyHandContact(palm,gripRotation,1,true);
            hand.ShapeGrip(6,false,dt);
            hand.Drive(view,palm,.96f,1,dt,true,grip);
            var pivot=hand.PalmContact-turn*Vector3.right*(side*.016f);
            root.SetPositionAndRotation(pivot,turn);
            for(int i=0;i<4;i++)tips[i]=pivot+turn*new Vector3(-side*.014f,-.006f,.026f-i*.017f);
            tips[4]=pivot+turn*new Vector3(side*.008f,.014f,.023f);
            hand.Contacts(tips,false);
            hand.SeparatePads();
            hand.WrapHandle(tips,pivot,turn*Vector3.forward);
            PadError=0;
            for(int k=0;k<5;k++)PadError=Mathf.Max(PadError,Vector3.Distance(hand.DigitPad(k),tips[k]));
            pendingContact=true;
            mounted=bike;
        }
        internal float PadError{get;private set;}
        bool pendingContact,mounted;
        internal void ResolveContact(){
            if(!pendingContact)return;
            pendingContact=false;
            Contact(mounted);
        }
        internal Vector3 Tip=>root.position+root.forward*(id==Club?.299f:.686f);
        static float DistanceTo(Vector3 a,Vector3 b,Vector3 p){
            var d=b-a;return (a+d*Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.000001f,d.sqrMagnitude))-p).sqrMagnitude;
        }
        internal bool Cross(ValleyMelee other,Vector3 a,Vector3 b){
            if(other==null||other==this||!other.Guard||!Guard||!other.root||!other.hasPose)return false;
            var c=other.root.position;var d=other.Tip;
            if((a-c).sqrMagnitude>2.25f)return false;
            float limit=id==Club||other.id==Club?.095f:.07f;
            for(int k=1;k<=16;k++){
                var p=Vector3.Lerp(a,b,k/16f);
                if(DistanceTo(c,d,p)>limit*limit)continue;
                spent=other.spent=true;rebound=other.rebound=1;Blocks++;other.Blocks++;
                bool steel=id==Yedo&&other.id==Yedo;
                owner.sound.WorldCue(steel?"metal-land":"wood-splinter",p,.84f);
                return true;
            }
            return false;
        }
        internal void Contact(bool bike){
            var a=root.position;var b=Tip;
            if(!hasPose){lastBase=a;lastTip=b;hasPose=true;}
            if(!played&&phase>=.29f&&previous<.29f&&!spent){
                played=true;owner.sound.MeleeCue(a,false,id==Yedo);
            }
            if(Swinging&&!splashed&&phase>.20f&&phase<.82f){
                var map=owner.world.Map;
                bool under=map.RiverAbove(b);
                if(under!=map.RiverAbove(lastTip)||under!=map.RiverAbove(a)){
                    var point=b;point.y=map.WaterLevel(b);
                    owner.Water.Splash(point,(b-lastTip).normalized+Vector3.up,.7f,"impact");
                    owner.sound.WorldCue("water-impact",point,.45f);splashed=true;
                }
            }
            if(Guard&&phase>.34f){
                int segments=Mathf.Clamp(Mathf.CeilToInt((lastTip-b).magnitude/.065f),1,12);
                for(int j=1;j<=segments&&!spent;j++){
                    float w=j/(float)segments;
                    var from=Vector3.Lerp(lastBase,a,w);var to=Vector3.Lerp(lastTip,b,w);
                    if(actor&&!owner.Allied(actor)&&Cross(owner.melee,from,to))break;
                    foreach(var rival in owner.rivals){
                        if(rival&&rival.melee!=null&&owner.CanHit(actor,rival)&&Cross(rival.melee,from,to))break;
                    }
                    if(spent||phase<.39f)continue;
                    var line=to-from;
                    int n=Physics.SphereCastNonAlloc(from,.065f,line.normalized,hits,line.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    float nearest=float.PositiveInfinity;int index=-1;
                    for(int i=0;i<n;i++){
                        var t=hits[i].collider.transform;
                        if(t.IsChildOf(actor?actor.transform:owner.transform)||hits[i].distance>=nearest)continue;
                        if(bike&&(actor?actor.patrolBike:owner.Bicycle)&&t.IsChildOf(actor?actor.patrolBike.transform:owner.Bicycle.transform))continue;
                        nearest=hits[i].distance;index=i;
                    }
                    if(index<0)continue;
                    var hit=hits[index];
                    var npc=hit.collider.GetComponentInParent<ValleyCharacterDemo>();
                    bool human=actor&&hit.collider.GetComponentInParent<ValleyPlayer>()==owner&&!owner.Allied(actor);
                    bool valid=human||owner.CanHit(actor,npc);
                    spent=true;rebound=valid?.24f:1;
                    if(!valid){
                        if(!npc&&!hit.collider.GetComponentInParent<ValleyPlayer>())
                            owner.Facilities.MeleeImpact(hit,b-lastTip,id==Yedo,actor);
                        continue;
                    }
                    Hits++;owner.sound.MeleeCue(hit.point,true,id==Yedo);
                    Vector3 dir=((b-lastTip).normalized*.69f+line.normalized*.58f).normalized;
                    int power=bike?120:style>=2?35:29;
                    if(human){
                        owner.TakeToyHit(power,actor,-dir);
                        owner.MeleeFlinch(dir);
                    }else{
                        int before=npc.Health;
                        npc.melee?.Flinch();
                        if(!Stab||bike||!npc.BeginKneel(hit.point,dir,power))npc.Struck(hit.point,dir,power,false);
                        npc.MeleeRecoil(dir);
                        if(actor)owner.NpcKill(actor,npc,before);else owner.RecordHit(npc,before);
                    }
                }
            }
            lastBase=a;lastTip=b;
        }
    }
    public sealed partial class ValleyPlayer {
        internal ValleyMelee melee;
        internal bool CloseWeapon=>melee!=null&&melee.Active;
        internal float meleeLean;
        internal void MeleeFlinch(Vector3 dir){
            melee?.Flinch();
            meleeLean=Vector3.Dot(dir,transform.right)>=0?1:-1;
        }
        void StepMelee(float dt,ref Controls input){
            meleeLean*=Mathf.Exp(-dt*5);
            bool available=!held&&!Car&&!Swimming&&!seated&&!Incapacitated&&Health>0&&gesture==Gesture.Idle;
            if(ValleyMelee.IsWeapon(input.slot)){
                int gear=input.slot;input.slot=0;
                if(available&&System.Array.IndexOf(gadgets,gear)>=0){
                    SetDrawn(false,false);bareHands=bagSelected=false;
                    (melee??=new ValleyMelee(this)).Equip(gear);
                }
            }else if(CloseWeapon&&(!available||input.slot>0||input.hand||bareHands||toyDrawn))melee.Hide();
            if(!CloseWeapon)return;
            melee.Step(dt,input.trigger,input.aim);
            input.trigger=input.triggerHeld=input.aim=input.sirenHeld=false;
        }
    }
    internal sealed partial class ValleyCharacterDemo {
        internal ValleyMelee melee;
        Vector3 meleeImpulse;
        float kneelTime;
        Vector3 kneelAt,pullAxis;
        internal bool BeginKneel(Vector3 at,Vector3 axis,int damage){
            if(!enabled||!patrol||Fallen||Health<=0||Health>damage||patrolBike||Swimming||kneelTime>0)return false;
            if(joints[1].position.y-body.position.y<.55f)return false;
            kneelAt=at;pullAxis=-Vector3.ProjectOnPlane(axis,Vector3.up).normalized;
            healthExact=0;
            melee?.Hide();
            kneelTime=.38f;
            return true;
        }
        void Kneel(float dt){
            float a=1-kneelTime/.38f;
            kneelTime=Mathf.Max(0,kneelTime-dt);
            float b=1-kneelTime/.38f;
            float delta=Mathf.SmoothStep(0,1,b)-Mathf.SmoothStep(0,1,a);
            var left=joints[11].position;var right=joints[17].position;
            float shin=Vector3.Distance(joints[10].position,left);
            joints[1].position+=delta*(body.forward*.34f-body.up*.91f)*shin;
            joints[3].rotation=Quaternion.AngleAxis(delta*26,body.right)*joints[3].rotation;
            joints[5].rotation=Quaternion.AngleAxis(delta*14,body.right)*joints[5].rotation;
            ReachMatch(9,left-body.forward*(delta*shin*.62f),body.forward-body.right*.14f);
            ReachMatch(15,right-body.forward*(delta*shin*.48f),body.forward+body.right*.14f);
            if(kneelTime>0)return;
            patrolVelocity=pullAxis*1.35f;
            Fall(kneelAt-Vector3.up*shin*.91f,pullAxis*1.2f);
        }
        internal void MeleeRecoil(Vector3 direction){meleeImpulse=direction.normalized;}
        void RecoilMelee(float dt){
            float force=meleeImpulse.magnitude;
            if(force<.001f)return;
            var axis=Vector3.Cross(Vector3.up,meleeImpulse.normalized);
            joints[1].position+=meleeImpulse*.055f-Vector3.up*(force*.06f);
            joints[3].rotation=Quaternion.AngleAxis(19*force,axis)*joints[3].rotation;
            meleeImpulse*=Mathf.Exp(-dt*5.4f);
        }
        internal void ClubPose(float dt){
            if(matchProp)matchProp.gameObject.SetActive(false);
            if(patrolEagle!=null&&patrolEagle.Visible)patrolEagle.Hide();
            var tool=melee??=new ValleyMelee(guide,this);
            tool.Patrol(squadSlot%2==0?ValleyMelee.Club:ValleyMelee.Yedo,tagPhase,strikeStyle);
            joints[3].rotation=Quaternion.AngleAxis(tool.Twist*37,body.up)*joints[3].rotation;
            var aim=body.rotation;
            tool.Pose(joints[12].position,aim,1,.43f,tagPhase*6,out var palm,out var turn);
            ReachMatch(12,palm,body.right-body.up);
            joints[14].rotation=Quaternion.LookRotation(turn*Vector3.down,-(turn*Vector3.right));
            tool.root.SetPositionAndRotation(joints[14].position+joints[14].forward*.046f,turn);
            if(!patrolBike)ReachMatch(6,joints[6].position+body.forward*.21f-body.up*.19f-body.right*.09f,-body.right-body.up);
            tool.Contact(patrolBike!=null);
        }
    }
}
