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
        bool full;
        static readonly bool logDetail=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--melee-load-log")>=0;
        float draw,phase,previous,buffer,rebound,stun;
        int style,series,queued;
        bool spent,played,hasPose,splashed;
        Vector3 lastBase,lastTip;
        internal int Blocks,Hits;
        internal float Twist=>Active?(style==1?-1:1)*(.39f*Load-.62f*Cut+.23f*Ease(.65f,1))*Mathf.Sin(phase*Mathf.PI):0;
        // The pelvis starts moving before the weapon accelerates and settles
        // after the sweep. All offsets are local to the standing rig.
        internal Vector3 WeightShift{
            get{
                float load=Ease(.015f,.235f)*(1-Ease(.25f,.47f));
                float transfer=Ease(.235f,.515f)*(1-Ease(.60f,.96f));
                float recover=Ease(.55f,.72f)*(1-Ease(.74f,1));
                float across=style==1?-1:style>=2?.38f:1;
                return new Vector3(across*(.029f*load-.036f*transfer),
                    -.031f*load-.017f*transfer-.024f*recover,
                    -.035f*load+(Stab?.083f:.058f)*transfer+.015f*recover);
            }
        }
        // Shared, time-based impact onset, compression and damped recovery.
        internal static float Reaction(float age){
            float rise=Mathf.SmoothStep(0,1,age/.075f);
            float settle=Mathf.SmoothStep(0,1,(age-.075f)/.235f);
            float recover=Mathf.SmoothStep(0,1,(age-.31f)/.15f);
            return rise-1.12f*settle+.12f*recover;
        }
        float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,phase));
        float Load=>Ease(0,.29f)*(1-Ease(.3f,.53f));
        float Cut=>Ease(.285f,.68f)*(1-Ease(.71f,1));
        bool Stab=>id==Yedo&&style==3;
        bool Guard=>Swinging&&!spent&&phase>.27f&&phase<.66f&&stun<=0;
        internal ValleyMelee(ValleyPlayer p,ValleyCharacterDemo npc=null){owner=p;actor=npc;}
        // Cold start needs only two shared patrol models. The high density
        // version uses the same grip basis, timeline and collision samples.
        sealed class Asset {
            readonly string model,albedo,normal,surface;
            readonly bool sword;
            internal GameObject prefab;
            internal Material paint;
            Texture2D color,bump,metal;
            ResourceRequest pending;
            static ResourceRequest serving;
            static int lastRequest=-1;
            int step;
            bool missing;
            public Asset(string key,bool steel,string geometry=null){
                model="HandWeapons/"+(geometry??key);
                albedo="HandWeapons/"+key+"_basecolor";
                normal="HandWeapons/"+key+"_normal";
                surface="HandWeapons/"+key+"_rm";
                sword=steel;
            }
            internal bool Ready=>prefab&&paint;
            internal void Prime(){
                if(Ready)return;
                prefab=Resources.Load<GameObject>(model);
                color=Resources.Load<Texture2D>(albedo);
                bump=Resources.Load<Texture2D>(normal);
                metal=Resources.Load<Texture2D>(surface);
                Finish();
            }
            void Finish(){
                if(!prefab||!color||!bump||!metal){
                    missing=true;
                    Debug.LogError("Missing melee assets for "+model);
                    return;
                }
                var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=model+" melee"};
                m.SetTexture("_BaseMap",color);
                m.SetTexture("_BumpMap",bump);
                m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",.63f);
                m.SetTexture("_MetallicGlossMap",metal);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic",sword?.56f:.015f);
                m.SetFloat("_Smoothness",sword?.61f:.31f);
                paint=m;
                if(logDetail)Debug.Log($"MELEE READY {model} {color.width} frame={Time.frameCount}");
            }
            // One in-flight melee resource globally. Never access .asset
            // until completion. A player request can take the next free turn.
            internal void Advance(bool local){
                if(Ready||missing)return;
                if(pending!=null){
                    if(!pending.isDone)return;
                    switch(step){
                        case 0:prefab=pending.asset as GameObject;break;
                        case 1:color=pending.asset as Texture2D;break;
                        case 2:bump=pending.asset as Texture2D;break;
                        case 3:metal=pending.asset as Texture2D;break;
                    }
                    pending=null;
                    if(++step==4){Finish();return;}
                }
                if(lastRequest==Time.frameCount||serving!=null&&!serving.isDone)return;
                lastRequest=Time.frameCount;
                pending=step==0?Resources.LoadAsync<GameObject>(model):
                    Resources.LoadAsync<Texture2D>(step==1?albedo:step==2?normal:surface);
                pending.priority=local?1:-1;
                serving=pending;
                if(logDetail)Debug.Log($"MELEE REQUEST {model} part={step} local={local} frame={Time.frameCount}");
            }
        }
        static readonly Asset clubMid=new("ClubMid",false),yedoMid=new("YedoMid",true);
        static readonly Asset clubClose=new("Club",false),yedoClose=new("Yedo",true,"YedoBlade");
        static Asset Detail(int item)=>item==Club?clubClose:yedoClose;
        // --duel-review --melee-wait-close --melee-load-log only.
        // Move the bound figure independently of its stationary scene parent, as
        // live patrols do. No AI tick, collider, render pass or test actor survives.
        internal static bool ReviewPatrolDetail(ValleyPlayer local,int item){
            if(!logDetail)return true;
            var dummy=local.Facilities.CreateAnimationDemo();
            try{
                dummy.enabled=false;
                var prop=new ValleyMelee(local,dummy);
                var view=local.view;
                float zoom=Mathf.Clamp(60f/Mathf.Max(6,view.fieldOfView),1,8);
                int[] vertices=new int[2];
                float[] metres={9,4.5f,3,4.5f,6,3};
                bool ok=true;
                for(int i=0;i<metres.Length;i++){
                    var position=view.transform.position+view.transform.forward*(metres[i]*zoom);
                    dummy.Figure.position=position;
                    var hand=position+view.transform.right*.17f;
                    var turn=Quaternion.Euler(10,27+i*15,41);
                    if(prop.root)prop.root.SetPositionAndRotation(hand,turn);
                    prop.Equip(item);
                    if(!prop.root)return false;
                    bool close=i is 2 or 3 or 5;
                    var data=close?Detail(item):item==Club?clubMid:yedoMid;
                    int visible=0,count=0;
                    foreach(var part in prop.models.Values)if(part&&part.gameObject.activeInHierarchy)visible++;
                    bool material=true;
                    foreach(var part in prop.root.GetComponentsInChildren<MeshRenderer>()){
                        var filter=part.GetComponent<MeshFilter>();
                        if(filter&&filter.sharedMesh)count+=filter.sharedMesh.vertexCount;
                        material&=part.sharedMaterial==data.paint;
                    }
                    int level=close?1:0;
                    if(vertices[level]==0)vertices[level]=count;
                    bool pose=i==0||((prop.root.position-hand).sqrMagnitude<1e-8f&&
                        Mathf.Abs(Quaternion.Dot(turn,prop.root.rotation))>.99999f);
                    bool valid=prop.full==close&&visible==1&&material&&count>0&&count==vertices[level]&&pose;
                    ok&=valid;
                    Debug.Log($"MELEE PATROL id={item} step={i} distance={metres[i]*zoom:F2} zoom={zoom:F2} full={prop.full} active={visible} verts={count} material={material} pose={pose} pass={valid}");
                }
                ok&=vertices[1]>vertices[0];
                Debug.Log($"MELEE PATROL id={item} mid={vertices[0]} high={vertices[1]} passed={ok}");
                return ok;
            }finally{
                dummy.gameObject.SetActive(false);
                Object.Destroy(dummy.gameObject);
            }
        }
        internal static bool ReviewClose(int item){
            var asset=Detail(item);
            asset.Advance(true);
            return asset.Ready;
        }
        internal static void Prepare(){
            clubMid.Prime();
            yedoMid.Prime();
        }
        // Start only the first equipped melee weapon while hands are free.
        // A second one is requested only on selection or a visible NPC.
        internal static void WarmSlot(int[] slots){
            for(int i=0;i<slots.Length;i++){
                if(!IsWeapon(slots[i]))continue;
                Detail(slots[i]).Advance(true);
                break;
            }
        }
        void Present(int item){
            var high=Detail(item);
            bool local=!actor;
            bool prefer=local;
            float metresSquared=0;
            if(!local&&owner&&owner.view){
                var view=owner.view;
                // The patrol advances its body, not its static demo container.
                var delta=actor.Position-view.transform.position;
                metresSquared=delta.sqrMagnitude;
                // Narrow sights make distant props appear close. Don't fetch
                // a high-resolution prop for an NPC across the map behind us.
                float zoom=Mathf.Clamp(60f/Mathf.Max(6,view.fieldOfView),1,8);
                float range=metresSquared/(zoom*zoom);
                prefer=range<(full&&id==item?25f:16f);
                if(!high.Ready&&range<64f&&(metresSquared<4||
                    Vector3.Dot(view.transform.forward,delta)>0))high.Advance(false);
            }
            if(local&&!high.Ready)high.Advance(true);
            bool detail=prefer&&high.Ready;
            if(id==item&&full==detail&&root)return;
            Asset chosen=detail?high:item==Club?clubMid:yedoMid;
            if(!chosen.Ready)chosen.Prime(); // Only a small model can reach this fallback.
            if(!chosen.Ready)return;
            int key=detail?-item:item;
            if(!models.TryGetValue(key,out var next)||!next){
                next=Object.Instantiate(chosen.prefab,actor?actor.transform:owner.transform).transform;
                foreach(var r in next.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=chosen.paint;
                models[key]=next;
            }
            if(root&&root!=next){
                next.SetPositionAndRotation(root.position,root.rotation);
                root.gameObject.SetActive(false);
            }
            root=next;
            root.gameObject.SetActive(true);
            full=detail;
            id=item;
            if(logDetail)Debug.Log($"MELEE LOD weapon={item} local={local} full={full} frame={Time.frameCount} metres={Mathf.Sqrt(metresSquared):F2}");
        }
        internal void Hide(){
            if(root)root.gameObject.SetActive(false);
            pendingContact=false;id=queued=0;phase=draw=buffer=stun=rebound=0;hasPose=false;
        }
        internal void Equip(int item){
            if(item!=id)Hide();
            Present(item);
        }
        internal void Step(float dt,bool primary,bool secondary){
            if(!Active)return;
            if(!full)Present(id);
            draw=Mathf.Min(1,draw+dt*(actor?1:owner.PhoneDrawRate)/.46f);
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
            // Return every variation to the same grip before the next input.
            float variation=Ease(0,.20f)*(1-Ease(.79f,1));
            yaw=Mathf.Lerp(9,yaw,variation);
            pitch=Mathf.Lerp(-49,pitch,variation);
            local=Vector3.Lerp(new Vector3(.075f,-.36f,.69f),local,variation);
            local+=new Vector3(.04f*rebound,.08f*rebound+.025f*idle*Mathf.Sin(gait),-.33f*rebound);
            local=Vector3.Lerp(new Vector3(-.38f,-.62f,.31f),local,unsheath)+new Vector3(0,.21f,.17f)*lift;
            local.x*=side;
            palm=shoulder+aim*(Vector3.ClampMagnitude(local,1)*reach);
            rotation=aim*Quaternion.Euler(Mathf.Lerp(-16,pitch-28*rebound,unsheath),side*Mathf.Lerp(-58,yaw,unsheath),side*(12+12*back-14*lag+6*follow));
        }
        // Najin left hand, fitted to each supplied handle. Pairs are PIP/DIP
        // (thumb MCP/IP) in local millimetres about HandleCenter. Socket keeps
        // the existing five end contacts. No bone is scaled or translated.
        static readonly Vector3[] cycleClub={
            new(-14.9367f,-25.4845f,25.9074f),new(6.4571f,-21.2441f,26.7315f),
            new(-8.3167f,-35.0846f,9.4490f),new(14.1208f,-25.1451f,8.9515f),
            new(-2.9613f,-35.8919f,-7.5946f),new(15.5567f,-23.3723f,-8.3586f),
            new(-4.5446f,-27.7463f,-24.6277f),new(9.3915f,-18.3035f,-25.4091f),
            new(2.1760f,41.1001f,-4.6097f),new(11.0164f,25.0227f,17.7953f)
        };
        static readonly Vector3[] cycleYedo={
            new(-15.2935f,-25.3035f,26.0076f),new(6.1553f,-21.3053f,26.5704f),
            new(-9.0640f,-34.4960f,9.6458f),new(13.4285f,-24.7154f,8.6908f),
            new(-4.6594f,-35.6617f,-7.4004f),new(14.3808f,-23.9881f,-8.6013f),
            new(-7.0453f,-29.1778f,-24.9113f),new(7.0890f,-20.0459f,-25.8195f),
            new(3.8997f,40.8965f,-4.4856f),new(11.4628f,24.9243f,18.4557f)
        };
        float MountedRoll(){
            // Roll about the handle without changing the direction of the
            // existing sweep. The forearm leads the return into its rest pose.
            float cut=Ease(.265f,.57f)*(1-Ease(.735f,1));
            if(Stab)return 60+94*Ease(0,.27f)*(1-Ease(.69f,1));
            if(style==0)return 60+52*Load+146*cut;
            if(style==1)return 60-60*Load+69*cut;
            return 60-25*Load+115*cut;
        }
        internal void Hands(ValleyHands.Chain hand,Transform view,float dt,bool bike,float gait){
            float side=bike?-1:1;
            var aim=view.rotation;
            var shoulder=hand.MeleeShoulder(view);
            Pose(shoulder,aim,side,bike?.335f:.36f,gait,out var palm,out var turn);
            if(bike){
                // The right hand stays on the bars. Begin outside the left
                // thigh and swing across the shoulder, clear of the eyes.
                float carry=Mathf.SmoothStep(0,1,draw);
                float sweep=Cut*(1-Ease(.68f,1));
                float over=style>=2&&!Stab?1:0;
                float arc=Mathf.Sin(Mathf.PI*phase);
                float lateral=style==1?-.11f:.15f;
                var local=new Vector3(-.206f+lateral*(sweep-Load)*arc,
                    -.105f+(.104f+over*.067f)*Load+.044f*sweep-.055f*rebound,
                    .334f-.057f*Load+(.066f+(Stab?.042f:0))*sweep-.048f*rebound);
                local.y+=.006f*Mathf.Sin(gait);
                local=Vector3.Lerp(new Vector3(-.282f,-.313f,.254f),local,carry);
                palm=view.TransformPoint(local);
                turn=Quaternion.AngleAxis(-14*(1-arc),view.up)*turn;
            }else if(!owner.GetComponent<ValleyYunmi>().ThirdPerson){
                // Frame the hand just inside the lower edge. Retain the wrist arc.
                var local=view.InverseTransformPoint(palm);
                float visible=Mathf.SmoothStep(0,1,draw);
                var framed=new Vector3(.119f+.098f*(float)System.Math.Tanh((local.x-.19f)*5),
                    -.105f+.054f*(float)System.Math.Tanh((local.y+.26f)*6),Mathf.Clamp(local.z+.083f,.28f,.42f));
                palm=view.TransformPoint(Vector3.Lerp(local,framed,visible));
            }
            owner.Equipment.InspectBlade(view,ref palm,ref turn);
            bool hilt=bike&&hand.female&&hand.najinArm;
            var seat=Vector3.right*(side*(id==Yedo?.0141f:.016f));
            if(hilt){
                var handle=palm-turn*seat;
                turn*=Quaternion.AngleAxis(MountedRoll(),Vector3.forward);
                seat=(id==Yedo?new Vector3(-15.96939f,.65995f,-10.92058f):
                    new Vector3(-15.87177f,.82983f,-10.93067f))*.001f;
                palm=handle+turn*seat;
            }
            var gripRotation=Quaternion.LookRotation(turn*Vector3.down,-side*(turn*Vector3.right));
            if(hilt)gripRotation*=id==Yedo?Quaternion.Euler(5.55459f,-34.8772f,4.37631f):
                Quaternion.Euler(4.24729f,-33.19556f,8.46233f);
            var grip=new ValleyHandContact(palm,gripRotation,1,true);
            palm+=hand.GripReachCorrection(view,grip);
            grip=new ValleyHandContact(palm,gripRotation,1,true);
            hand.ShapeGrip(6,false,dt);
            hand.Drive(view,palm,.96f,1,dt,true,grip,fittedHilt:hilt);
            var center=hand.PalmContact-turn*seat;
            var pivot=center-turn*HandleCenter;
            root.SetPositionAndRotation(pivot,turn);
            for(int i=0;i<5;i++)tips[i]=pivot+turn*Socket(i,side);
            if(hilt)hand.SeatHilt(center,turn,id==Yedo?cycleYedo:cycleClub,tips);
            else{
                hand.Contacts(tips,false);
                hand.SeparatePads();
                hand.WrapHandle(tips,center,turn*Vector3.forward);
            }
            PadError=0;
            for(int k=0;k<5;k++)PadError=Mathf.Max(PadError,Vector3.Distance(hand.DigitPad(k),tips[k]));
            pendingContact=true;
            mounted=bike;
        }
        // Section extrema of the supplied Blade FBX, excluding the knuckle
        // guard. The grip is oval and its axis rises toward the guard.
        internal Vector3 HandleCenter=>id==Yedo?new Vector3(0,.0096f,0):Vector3.zero;
        Vector3 Socket(int digit,float side){
            if(id==Yedo)return digit switch{
                0=>new Vector3(-side*.0127f,.004f,.026f),
                1=>new Vector3(-side*.0124f,.004f,.009f),
                2=>new Vector3(-side*.0131f,.003f,-.008f),
                3=>new Vector3(-side*.0135f,.001f,-.025f),
                _=>new Vector3(side*.008f,.024f,.023f)
            };
            return digit==4?new Vector3(side*.008f,.014f,.023f):new Vector3(-side*.014f,-.006f,.026f-digit*.017f);
        }
        // Test the rendered frame, including wrist and third-person camera
        // corrections. A rigid hand plus weapon translation should cancel out.
        internal float ReviewFinalGrip(ValleyHands.Chain hand){
            var axis=root.forward;
            var center=root.position+root.rotation*HandleCenter;
            float side=mounted?-1:1;
            float peak=0;
            for(int i=0;i<5;i++){
                var delta=hand.DigitPad(i)-center;
                var socket=Socket(i,side)-HandleCenter;
                float actual=Vector3.ProjectOnPlane(delta,axis).magnitude;
                float expected=Mathf.Sqrt(socket.x*socket.x+socket.y*socket.y);
                peak=Mathf.Max(peak,Mathf.Abs(actual-expected));
                peak=Mathf.Max(peak,Mathf.Abs(Vector3.Dot(delta,axis)-socket.z)-.0035f);
            }
            return peak;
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
        // Find the actual surface crossing, not the current (potentially dry)
        // tip. Splash already plays the impact sample once.
        internal bool SweepRiver(Vector3 start,Vector3 before,Vector3 tip,bool blade){
            var map=owner.world.Map;
            bool submerged=map.RiverAbove(tip);
            if(submerged==map.RiverAbove(before)){
                before=start;
                if(submerged==map.RiverAbove(before))return false;
            }
            var a=before;var b=tip;
            for(int i=0;i<6;i++){
                var mid=(a+b)*.5f;
                if(map.RiverAbove(mid)==submerged)b=mid;else a=mid;
            }
            var point=submerged?b:a;
            point.y=map.WaterLevel(point);
            if(!map.RiverAbove(point-Vector3.up*.075f))return false;
            owner.Water.Splash(point,(tip-before).normalized+Vector3.up,blade?.59f:.76f,"impact");
            return true;
        }
        internal void Contact(bool bike){
            var a=root.position;var b=Tip;
            if(!hasPose){lastBase=a;lastTip=b;hasPose=true;}
            if(!played&&phase>=.29f&&previous<.29f&&!spent){
                played=true;owner.sound.MeleeCue(a,false,id==Yedo,!actor);
            }
            if(Swinging&&!splashed&&phase>.20f&&phase<.82f){
                splashed=SweepRiver(a,lastTip,b,id==Yedo);
            }
            if(Guard&&phase>.34f){
                // The on-foot CharacterController intentionally ignores normal rays.
                // Only a hostile swing may query it. Do not expose other helper colliders.
                bool vsPlayer=actor&&!owner.Allied(actor);
                int mask=Physics.DefaultRaycastLayers;
                if(vsPlayer)mask|=1<<owner.gameObject.layer;
                int segments=Mathf.Clamp(Mathf.CeilToInt((lastTip-b).magnitude/.065f),1,12);
                for(int j=1;j<=segments&&!spent;j++){
                    float w=j/(float)segments;
                    var from=Vector3.Lerp(lastBase,a,w);var to=Vector3.Lerp(lastTip,b,w);
                    if(vsPlayer&&Cross(owner.melee,from,to))break;
                    foreach(var rival in owner.rivals){
                        if(rival&&rival.melee!=null&&owner.CanHit(actor,rival)&&Cross(rival.melee,from,to))break;
                    }
                    if(spent||phase<.39f)continue;
                    var line=to-from;
                    int n=Physics.SphereCastNonAlloc(from,.065f,line.normalized,hits,line.magnitude,mask,QueryTriggerInteraction.Ignore);
                    float nearest=float.PositiveInfinity;int index=-1;
                    for(int i=0;i<n;i++){
                        var t=hits[i].collider.transform;
                        if((Physics.DefaultRaycastLayers&(1<<t.gameObject.layer))==0&&t!=owner.transform)continue;
                        if(t.IsChildOf(actor?actor.transform:owner.transform)||hits[i].distance>=nearest)continue;
                        if(bike&&(actor?actor.patrolBike:owner.Bicycle)&&t.IsChildOf(actor?actor.patrolBike.transform:owner.Bicycle.transform))continue;
                        nearest=hits[i].distance;index=i;
                    }
                    if(index<0)continue;
                    var hit=hits[index];
                    // While riding, the separate seated target replaces the controller.
                    // Hitting a tyre or the frame must never count as hitting its rider.
                    var seat=hit.collider.GetComponent<ValleyBicycleRiderHit>();
                    var cycle=seat?seat.bicycle:null;
                    var npc=cycle?cycle.Pilot:hit.collider.GetComponentInParent<ValleyCharacterDemo>();
                    bool human=vsPlayer&&(cycle?cycle.Rider==owner:hit.collider.GetComponentInParent<ValleyPlayer>()==owner);
                    bool valid=human||owner.CanHit(actor,npc);
                    spent=true;rebound=valid?.24f:1;
                    if(!valid){
                        if(!cycle&&!npc&&!hit.collider.GetComponentInParent<ValleyPlayer>())
                            owner.Facilities.MeleeImpact(hit,b-lastTip,id==Yedo,actor);
                        continue;
                    }
                    Hits++;owner.sound.MeleeCue(hit.point,true,id==Yedo,!actor);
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
        float meleeAge;
        Vector2 hitLocal;
        internal Vector2 MeleeBend=>hitLocal*ValleyMelee.Reaction(meleeAge)*meleeLean;
        internal void MeleeFlinch(Vector3 dir){
            melee?.Flinch();
            var relative=transform.InverseTransformDirection(dir);
            hitLocal=Vector2.ClampMagnitude(new Vector2(relative.x,relative.z),1);
            meleeAge=0;meleeLean=1;
        }
        void StepMelee(float dt,ref Controls input){
            if(meleeLean!=0&&(meleeAge+=dt)>=.46f)meleeLean=0;
            // The mounted controller picks the grip after resolving H,
            // view changes and dismount. Never consume a mounted slot here.
            if(Bicycle)return;
            if(!CloseWeapon&&!ValleyMelee.IsWeapon(input.slot))ValleyMelee.WarmSlot(gadgets);
            bool available=!held&&!Car&&!Bicycle&&!Swimming&&!seated&&!Incapacitated&&Health>0&&gesture==Gesture.Idle;
            if(ValleyMelee.IsWeapon(input.slot)){
                int gear=input.slot;input.slot=0;
                if(available&&System.Array.IndexOf(gadgets,gear)>=0){
                    SetDrawn(false,false);bareHands=bagSelected=false;
                    (melee??=new ValleyMelee(this)).Equip(gear);
                }
            }else if(CloseWeapon&&(!available||input.slot>0||input.hand||bareHands||toyDrawn))melee.Hide();
            if(!CloseWeapon)return;
            melee.Step(dt,input.trigger&&!input.melee&&StrikeWeight<=0,input.aim&&!input.melee&&StrikeWeight<=0);
            input.trigger=input.triggerHeld=input.aim=input.sirenHeld=false;
        }
    }
    internal sealed partial class ValleyCharacterDemo {
        internal ValleyMelee melee;
        Vector3 meleeImpulse;
        float meleeAge;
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
        internal void MeleeRecoil(Vector3 direction){
            meleeImpulse=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            meleeAge=0;
        }
        void TransferWeight(Vector3 offset){
            if(patrolBike||Swimming||lowAim>.1f||attackEntry.Active||offset.sqrMagnitude<.000001f)return;
            // Move the pelvis while retaining both authored ankle contacts.
            var left=joints[11];var right=joints[17];
            var a=left.position;var b=right.position;
            var la=left.rotation;var rb=right.rotation;
            joints[1].position+=offset*ActorScale;
            ReachMatch(9,a,body.forward-body.right*.15f);
            ReachMatch(15,b,body.forward+body.right*.15f);
            left.rotation=la;right.rotation=rb;
        }
        void RecoilMelee(float dt){
            if(meleeImpulse.sqrMagnitude<.001f)return;
            meleeAge+=dt;
            if(meleeAge>=.5f){meleeImpulse=Vector3.zero;return;}
            float force=ValleyMelee.Reaction(meleeAge);
            float delayed=ValleyMelee.Reaction(meleeAge-.04f);
            var axis=Vector3.Cross(Vector3.up,meleeImpulse);
            TransferWeight(meleeImpulse*(.049f*delayed)-Vector3.up*(.047f*Mathf.Abs(delayed)));
            joints[3].rotation=Quaternion.AngleAxis(15*force,axis)*joints[3].rotation;
            joints[5].rotation=Quaternion.AngleAxis(6*(delayed-force),axis)*joints[5].rotation;
        }
        internal void ClubPose(float dt){
            if(matchProp)matchProp.gameObject.SetActive(false);
            if(patrolEagle!=null&&patrolEagle.Visible)patrolEagle.Hide();
            var tool=melee??=new ValleyMelee(guide,this);
            tool.Patrol(squadSlot%2==0?ValleyMelee.Club:ValleyMelee.Yedo,tagPhase,strikeStyle);
            if(!tool.Active||!tool.root)return;
            float twist=tool.Twist;
            var shift=tool.WeightShift;
            TransferWeight(body.rotation*shift);
            float lean=patrolBike?0:shift.z*112;
            joints[3].rotation=Quaternion.AngleAxis(lean,body.right)*Quaternion.AngleAxis(twist*37,body.up)*joints[3].rotation;
            joints[5].rotation=Quaternion.AngleAxis(-.6f*lean,body.right)*Quaternion.AngleAxis(-twist*21,body.up)*joints[5].rotation;
            var aim=body.rotation;
            tool.Pose(joints[12].position,aim,1,.43f,tagPhase*6,out var palm,out var turn);
            ReachMatch(12,palm,body.right-body.up);
            joints[14].rotation=Quaternion.LookRotation(turn*Vector3.down,-(turn*Vector3.right));
            tool.root.SetPositionAndRotation(joints[14].position+joints[14].forward*.046f-turn*tool.HandleCenter,turn);
            if(!patrolBike)ReachMatch(6,joints[6].position+body.rotation*
                new Vector3(-.09f+.058f*twist,-.19f+Mathf.Abs(twist)*.13f,.21f+.13f*twist-shift.z),
                -body.right-body.up);
            tool.Contact(patrolBike!=null);
        }
    }
}
