using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed class ValleyThrowKit
    {
        readonly ValleyPlayer game;
        readonly ValleyCharacterDemo actor;
        readonly Transform item,remote;
        readonly bool bank;
        readonly bool pig;
        internal int seconds=30;
        internal bool Menu {get;private set;}
        internal bool Placing=>pig&&casting;
        internal Vector3 Lean(Vector3 eye,Vector3 forward){
            if(casting)TrackPlanks();
            var aim=point+Vector3.up*.094f;
            var delta=aim-eye-forward*.394f;
            delta=Vector3.ClampMagnitude(delta,.56f);
            if(Physics.SphereCast(eye,.08f,delta.normalized,out var block,delta.magnitude,game.interactionMask,QueryTriggerInteraction.Ignore))
                delta=delta.normalized*Mathf.Max(0,block.distance-.015f);
            return eye+delta*S(clock,.02f,.52f);
        }
        Vector3 point;
        ValleyStrategicView.Airship onPlanks;
        Vector3 localPoint;
        Quaternion localFrame;
        void TrackPlanks(){
            if(onPlanks==null)return;
            if(onPlanks.gone||!onPlanks.root){Abort();return;}
            point=onPlanks.Point(localPoint);
            orientation=onPlanks.root.rotation*localFrame;
        }
        Quaternion orientation;
        float tap;
        int key;
        bool confirmed;
        TextMesh readout;
        static TextMesh Display(Transform parent){
            var label=new GameObject("Stopwatch digits").AddComponent<TextMesh>();
            label.transform.SetParent(parent,false);
            label.transform.localPosition=new Vector3(.454f,.49f,-.08f);
            label.transform.localRotation=Quaternion.Euler(0,-90,0);
            label.anchor=TextAnchor.MiddleCenter;
            label.font=Resources.Load<Font>("ValleyTape/Tape");
            label.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
            label.fontSize=44;label.characterSize=.026f;
            label.color=new Color(.61f,1,.8f);label.text="000";
            return label;
        }
        void Unlock(bool menu){
            Menu=menu;
            if(actor)return;
            Cursor.lockState=menu?CursorLockMode.None:CursorLockMode.Locked;
            Cursor.visible=menu;
        }
        internal void Confirm(){
            if(!Menu)return;
            seconds=Mathf.Clamp(seconds,1,180);
            Unlock(false);confirmed=true;
        }
        internal void Abort(){
            if(Menu)Unlock(false);
            onPlanks=null;
            casting=confirmed=false;clock=tap=0;key=0;
            if(readout){readout.text="000";readout.transform.localRotation=Quaternion.Euler(0,-90,0);}
        }
        internal bool Place(RaycastHit hit){
            if(!Ready||hit.normal.y<.55f||hit.collider.GetComponentInParent<ValleyCharacterDemo>()||hit.collider.GetComponentInParent<ValleyPlayer>())return false;
            point=hit.point+.003f*hit.normal;
            var along=Vector3.ProjectOnPlane(rig.forward,hit.normal);
            if(along.sqrMagnitude<.001f)along=Vector3.Cross(rig.right,hit.normal);
            orientation=Quaternion.LookRotation(along,hit.normal)*Quaternion.Euler(0,90,0);
            onPlanks=ValleyAirSurface.Find(hit.collider,out var surface)?surface.ship:null;
            if(onPlanks!=null){
                localPoint=onPlanks.Local(point);
                localFrame=Quaternion.Inverse(onPlanks.root.rotation)*orientation;
            }
            casting=true;clock=tap=0;key=0;
            return true;
        }
        bool PlaceStep(float dt,bool click){
            item.gameObject.SetActive(stock>0);
            if(click&&Physics.Raycast(rig.position,rig.forward,out var hit,2.45f,game.interactionMask,QueryTriggerInteraction.Ignore))Place(hit);
            if(casting)TrackPlanks();
            clock=casting?clock+dt:0;
            float lower=S(clock,0,.54f);
            var start=rig.TransformPoint(0,-.158f,.381f);
            item.position=Vector3.Lerp(start,point,lower)+rig.forward*(.062f*Mathf.Sin(lower*Mathf.PI));
            item.rotation=Quaternion.Slerp(rig.rotation*Quaternion.Euler(12,90,-7),orientation,lower);
            if(casting&&readout)readout.transform.rotation=Quaternion.LookRotation(readout.transform.position-rig.position,rig.up);
            if(lower<1)return false;
            if(!confirmed&&!Menu){
                game.sound.DuffelDrop(point);
                if(actor){seconds=8;confirmed=true;}else Unlock(true);
            }
            if(!confirmed)return false;
            tap+=dt;
            int n=Mathf.Min(3,Mathf.FloorToInt((tap+.11f)/.24f));
            if(n>key){
                key=n;
                readout.text=seconds.ToString("D3").Substring(0,n).PadRight(3,'0');
                water.PlayOneShot(game.sound.ActionClip("Press"),.45f);
            }
            if(tap<.84f)return false;
            var shot=Spawn();shot.Install(item,seconds);
            if(onPlanks!=null)shot.transform.SetParent(onPlanks.root,true);
            Abort();
            return true;
        }
        Vector3 PigPalm(bool left)=>item.TransformPoint(.04f,.315f,left?-.449f:.46f);
        Vector3 TapPoint=>item.TransformPoint(.45f,.39f,-.055f);
        float Touch=>confirmed?S(tap,0,.12f)*(1-S(tap,.7f,.84f)):0;

        readonly List<ValleyThrown> live=new();
        readonly AudioSource water;
        readonly Renderer shell;
        readonly MaterialPropertyBlock wave=new();
        readonly Vector3[] fingers=new Vector3[5];
        readonly Transform rig;
        static readonly Dictionary<string,Material> skins=new();
        internal int stock=3;
        internal int Active=>live.Count;
        internal ValleyThrown Charge(int index)=>live[index];
        internal bool Ready=>stock>0&&!armed&&!casting&&recover<=0;
        internal bool Busy=>armed||casting||recover>0||button>0;
        ValleyThrown armed;
        bool casting,release,pending;
        float clock,recover,button,tilt,speed,nextSound;
        Vector3 last;
        ValleyBicycle LaunchCycle=>!bank&&!pig?(actor?actor.patrolBike:game.Bicycle):null;
        internal bool CycleCast=>LaunchCycle;
        internal Vector3 CyclePitch{get;private set;}
        internal float CastRelease=>CycleCast?S(recover,.060f,.165f):0;
        internal bool HoldingWand=>item&&item.gameObject.activeInHierarchy;
        static AudioClip wandChimes;
        internal static AudioClip Chimes=>wandChimes?wandChimes:(wandChimes=Resources.Load<AudioClip>("Wand/TwoChimes"));
        internal ValleyThrowKit(ValleyPlayer player,Transform root,int id,ValleyCharacterDemo npc=null){
            if(id==30)_=Chimes;
            game=player;rig=root;actor=npc;bank=id==31;pig=id==32;
            bool bread=bank;
            item=pig?Model(root,"Pig",.202f):Model(root,bread?"Bread":"Wand",bread?.132f:.287f);
            if(pig)readout=Display(item);
            if(bank||pig){
                if(bank)remote=Model(root,"Remote",.159f);
                shell=item.GetComponentInChildren<Renderer>();
                water=rig.gameObject.AddComponent<AudioSource>();
                if(npc)ValleyAudio.Space(water,11);else ValleyAudio.NearMic(water,11);water.playOnAwake=false;
                water.clip=Resources.Load<AudioClip>("ValleyEffects/water-stroke");
            }
        }
        static readonly System.Collections.Generic.Dictionary<string,GameObject> modelSources=new();
        static Transform Model(Transform parent,string key,float size){
            var pivot=new GameObject(key+" contact frame").transform;
            pivot.SetParent(parent,false);
            if(!modelSources.TryGetValue(key,out var prefab)||!prefab)
                modelSources[key]=prefab=Resources.Load<GameObject>(key+"/"+key);
            var t=Object.Instantiate(prefab,pivot,false).transform;
            if(key=="Remote"||key=="Wand")t.localRotation=Quaternion.Euler(0,180,0)*t.localRotation;
            var r=t.GetComponentInChildren<Renderer>();
            if(!skins.TryGetValue(key,out var mat)||!mat){
                var shader=key=="Bread"?Resources.Load<Shader>("Bread/Liquid"):Shader.Find("Universal Render Pipeline/Lit");
                skins[key]=mat=new Material(shader);
                mat.SetTexture("_BaseMap",Resources.Load<Texture2D>(key+"/"+key));
            }
            r.sharedMaterial=mat;
            // Normalize authored extents while preserving the FBX hierarchy and UVs.
            var extent=r.localBounds.size;
            pivot.localScale=Vector3.one*(size/(Mathf.Max(extent.x,extent.y,extent.z)*r.transform.lossyScale.x));
            return pivot;
        }
        internal bool Supply(){
            int n=stock;
            stock=Mathf.Max(n,pig?1:3-(bank?Active:0));
            return stock>n;
        }
        internal void Clear(){
            // Inventory is rebuilt after a fall. A deployed bank belongs to
            // the round and roster slot, not to the despawned hand model.
            bool keep=bank&&game&&game.Teams&&game.StrategicView.Managed&&!game.StrategicView.MatchEnded;
            for(int i=live.Count-1;i>=0;i--){
                var shot=live[i];
                if(keep&&shot&&shot.OwnedCharge(game,actor))continue;
                if(shot)Object.Destroy(shot.gameObject);
                live.RemoveAt(i);
            }
            if(keep)foreach(var shot in ValleyThrown.Live){
                if(!shot||!shot.OwnedCharge(game,actor)||live.Contains(shot))continue;
                shot.Transfer(actor,live);
            }
            armed=null;casting=release=pending=false;clock=recover=button=0;
            stock=pig?1:Mathf.Max(0,3-(bank?live.Count:0));if(pig)Abort();
        }
        internal bool SafeSignal(Vector3 self){
            bool waiting=false;
            foreach(var charge in live){
                if(!charge||!charge.Waiting)continue;
                if((charge.transform.position-self).sqrMagnitude<43)return false;
                waiting=true;
            }
            return waiting;
        }
        internal void Hide(){
            if(pig)Abort();
            if(armed)armed.Release(item,Vector3.down);
            armed=null;casting=pending=release=false;clock=button=recover=0;
            CyclePitch=Vector3.zero;
            rig.gameObject.SetActive(false);
        }
        ValleyThrown Spawn(){
            var shot=new GameObject(bank?"Bread charge":"Singing wand").AddComponent<ValleyThrown>();
            shot.Init(game,actor,item,bank||pig,live);stock--;return shot;
        }
        static float S(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        internal bool Step(float dt,bool click,bool held,bool signal,Vector3 direction,float gait){
            live.RemoveAll(x=>!x);
            if(pig){
                if(stock>0&&!casting&&Time.time>nextSound&&water.clip&&(item.position-last).sqrMagnitude>.00003f){
                    water.PlayOneShot(water.clip,.17f);nextSound=Time.time+1.4f;
                }
                last=item.position;
                return PlaceStep(dt,click);
            }
            if(click&&Ready){
                casting=true;clock=0;release=false;
                if(!actor&&game.sound)game.sound.Touch.Cue(bank?31:30,"Wind");
            }
            if(signal&&bank&&button<=0&&Active>0){button=.32f;pending=true;}
            button=Mathf.Max(0,button-dt);
            if(bank&&pending&&button<=.19f){
                int n=0;
                foreach(var charge in live)if(charge.Waiting)charge.Delay(n++*.26f);
                if(actor&&n>0)actor.RemoteSignals++;
                if(BattleRules.Developer&&n>0)Debug.Log($"MATCH REMOTE slot={(actor?actor.MatchSlot:-1)} triggered={n}");
                pending=false;
            }
            recover=Mathf.Max(0,recover-dt);
            if(casting){
                release|=!held;
                clock=release||bank?clock+dt:Mathf.Min(.18f,clock+dt);
                if(!bank&&clock>=.14f&&!armed&&stock>0&&!pending){armed=Spawn();pending=true;}
                if(!bank&&pending&&!armed){casting=pending=false;clock=0;}
            }
            float wind=S(clock,.18f,.42f),swing=S(clock,.42f,.61f);
            float back=wind-swing;
            item.localPosition=new Vector3(.122f+.043f*back,-(bank?.142f:.16f)+.12f*back+.078f*swing-.19f*S(recover,0,.3f),.333f-.13f*back+.113f*swing);
            item.localRotation=Quaternion.Euler((bank?-11:-19)-45*back+50*swing,-16,8-21*back);
            if(CycleCast){
                // Maintain a continuous left shoulder arc from the grip,
                // through release, to an open hand returning to the side.
                float follow=S(recover,0,.32f);
                float settle=Mathf.Sin(Mathf.PI*follow);
                float raise=S(clock,.02f,.32f)*(1-swing);
                CyclePitch=new Vector3(raise,swing,follow);
                var rest=new Vector3(-.190f,-.123f,.335f);
                var load=new Vector3(-.263f,.012f,.256f);
                var reach=new Vector3(-.129f,.025f,.438f);
                var where=Vector3.Lerp(Vector3.Lerp(rest,load,raise),reach,swing);
                item.localPosition=Vector3.Lerp(where,reach,follow)+new Vector3(-.042f,-.059f,0)*settle;
                item.localRotation=Quaternion.Euler(-19-41*raise+52*(swing+follow),16,-8+18*raise-12*settle);
                // The projectile copies this transform before LateUpdate can seat
                // the palm. Include the same reach limit on the release frame.
                if(RiderGrip&&!game.FitThirdPersonShot&&recover<=0)
                    item.position+=game.hands.WeaponLeft.GripReachCorrection(game.view.transform,Grip(false));
            }
            item.gameObject.SetActive((stock>0||armed)&&recover<(CycleCast?.075f:.23f));
            if(armed)armed.Follow(item);
            if(bank){
                remote.localPosition=new Vector3(-.121f,-.14f,.315f);
                remote.localRotation=Quaternion.Euler(29,11,-12);
                var velocity=rig.InverseTransformDirection(item.position-last)/Mathf.Max(.001f,dt);
                last=item.position;
                speed+=(Mathf.Clamp(velocity.x*4+velocity.z*2,-7,7)+1.4f*Mathf.Sin(gait)-tilt*65-speed*5)*dt;
                tilt=Mathf.Clamp(tilt+speed*dt,-.16f,.16f);
                shell.GetPropertyBlock(wave);wave.SetFloat("_Tilt",tilt);shell.SetPropertyBlock(wave);
                if(item.gameObject.activeInHierarchy&&water.clip&&Time.time>nextSound&&(Mathf.Abs(speed)>.12f||velocity.sqrMagnitude>.35f)){
                    water.PlayOneShot(water.clip,.16f);nextSound=Time.time+1.4f;
                }
            }
            if(!casting||clock<.6f)return false;
            var thrown=bank?Spawn():armed;
            if(thrown){
                // A hand swung through glass must not bypass the pane collision.
                var reach=item.position-rig.position;
                if(ValleyThrown.CastFlight(rig.position,bank?.047f:.028f,reach,game.interactionMask,LaunchCycle,out var wall))
                    item.position=wall.point+wall.normal*(bank?.05f:.032f);
                thrown.Release(item,direction);
                if(!actor&&game.sound)game.sound.Touch.Cue(bank?31:30,"LetGo");
            }
            armed=null;casting=pending=false;recover=.32f;clock=0;
            if(CycleCast){item.gameObject.SetActive(false);CyclePitch=Vector3.forward;}
            return true;
        }
        // The bike uses the left hand on the asymmetric molded shell. Contacts
        // below are millimetres from the wand pivot at its in-game display size.
        internal bool RiderGrip=>!actor&&CycleCast&&game.hands&&
            game.hands.WeaponLeft is {female:true} hand&&hand.najinArm;
        float CastPress=>S(clock,0,.14f)*(1-S(clock,.25f,.43f));
        Vector3 WandPoint(Vector3 mm)=>item.position+item.rotation*(mm*.001f);
        Vector3[] wandBends;
        internal void PoseWand(ValleyHands.Chain arm){
            wandBends??=new Vector3[]{
                new(-8.3116f,115.4178f,31.6395f),new(11.3876f,115.8907f,22.2549f),
                new(-6.9841f,99.7381f,39.7558f),new(14.9613f,100.7094f,28.8042f),
                new(-7.9553f,82.5862f,40.6226f),new(13.0199f,83.62f,32.9276f),
                new(-14.9297f,64.5793f,39.2525f),new(1.8794f,65.2368f,38.2446f),
                default,default
            };
            float press=CastPress;
            wandBends[8]=Vector3.Lerp(new(-9.5428f,90.6482f,-51.5487f),new(-8.4457f,89.2896f,-49.3524f),press);
            wandBends[9]=Vector3.Lerp(new(9.4071f,108.9055f,-39.4579f),new(9.8067f,110.5139f,-41.9368f),press);
            arm.SeatHilt(item.position,item.rotation,wandBends,Pads(false));
        }
        internal ValleyHandContact Grip(bool left){
            if(pig)return new ValleyHandContact(Vector3.Lerp(PigPalm(left),TapPoint-rig.forward*.065f,left?Touch:0),Quaternion.LookRotation(item.right*-1,item.forward*(left?1:-1)),1,true);
            if(RiderGrip)return new ValleyHandContact(WandPoint(new(-21.0946f,84.8492f,2.3058f)),
                Quaternion.LookRotation(item.forward,item.right)*Quaternion.Euler(-.70570f,-8.41468f,1.24122f),1,true);
            if(CycleCast)return new ValleyHandContact(item.TransformPoint(-.055f,.332f,.012f),
                Quaternion.LookRotation(item.forward,item.right),1,true);
            var t=left&&bank?remote:item;
            var p=left&&bank?new Vector3(-.157f,.405f,.025f):bank?new Vector3(.43f,.22f,.015f):new Vector3(.055f,.332f,.012f);
            return new ValleyHandContact(t.TransformPoint(p),Quaternion.LookRotation(t.forward,t.right*(left?1:-1)),1,true);
        }
        internal Vector3[] Pads(bool left){
            if(pig){
                float sign=left?-1:1;
                for(int i=0;i<4;i++){
                    // Let the pads fan along the curved flank while keeping the
                    // tapping index and both palm anchors where they were.
                    float arc=left?(i==1?.014f:0):-.001f*i;
                    float depth=left?.37f:.37f-.0025f*i;
                    fingers[i]=item.TransformPoint(-.14f+arc,.39f-.054f*i,sign*depth);
                }
                fingers[4]=item.TransformPoint(left?.324f:.29f,left?.420f:.415f,sign*(left?.254f:.297f));
                if(left)fingers[0]=Vector3.Lerp(fingers[0],TapPoint-rig.forward*(.012f*(1+Mathf.Cos(tap*26.18f))),Touch);
                return fingers;
            }
            if(CycleCast){
                if(!HoldingWand)return null;
                if(RiderGrip){
                    fingers[0]=WandPoint(new(19.7f,115.67f,7.4f));
                    fingers[1]=WandPoint(new(22,100.57f,11));
                    fingers[2]=WandPoint(new(21.7f,83.22f,17.8f));
                    fingers[3]=WandPoint(new(12.5f,65.17f,30.5f));
                    fingers[4]=WandPoint(Vector3.Lerp(new(-6,116.52f,-24.8f),new(0,126.22f,-29),CastPress));
                    return fingers;
                }
                for(int i=0;i<4;i++)fingers[i]=item.TransformPoint(.032f,.392f-.042f*i,.035f);
                fingers[4]=item.TransformPoint(Vector3.Lerp(new Vector3(-.008f,.406f,-.083f),
                    new Vector3(0,.442f,-.049f),CastPress));
                return fingers;
            }
            if(left&&!bank)return null;
            var t=left?remote:item;
            for(int i=0;i<4;i++)fingers[i]=t.TransformPoint(left?new Vector3(.11f,.555f-.087f*i,.063f):
                bank?new Vector3(.095f,.37f-i*.096f,.275f):new Vector3(-.032f,.392f-.042f*i,.035f));
            fingers[4]=t.TransformPoint(left?Vector3.Lerp(new(-.13f,.61f,-.088f),new(-.086f,.906f,-.061f),Mathf.Sin(Mathf.PI*button/.32f)):
                bank?new Vector3(.23f,.34f,-.265f):Vector3.Lerp(new(.008f,.406f,-.083f),new(0,.442f,-.049f),S(clock,0,.14f)*(1-S(clock,.25f,.43f))));
            return fingers;
        }
    }

    internal sealed class ValleyThrown : MonoBehaviour
    {
        ValleyPlayer game;
        ValleyCharacterDemo actor;
        List<ValleyThrown> list;
        ValleyHouseArmor car;
        Vector3 local,velocity;
        bool released,bank,settled,inside;
        float fuse=float.PositiveInfinity;
        AudioSource cue;
        internal bool Waiting=>float.IsPositiveInfinity(fuse);
        internal bool Inside=>inside;
        internal float TimeLeft=>fuse;
        readonly Collider[] candidates=new Collider[32];
        internal void Delay(float delay)=>fuse=Mathf.Min(fuse,delay);
        bool snapped,spent;
        internal bool ShotFuse=>snapped;
        internal const float TimerTail=.62f,TimerContact=.132f;
        internal CounterChargeProof counterProof;
        // Never mutate Live during a blast query. Shorten the next update's
        // fuse rather than recursively detonating every explosive in a room.
        void Trip(float delay,Vector3 source){
            if(spent||!released||!bank)return;
            if(!snapped)counterProof?.Triggered(delay,fuse,source,transform.position);
            snapped=true;Delay(delay);
        }
        internal static bool StrikeCharge(Vector3 a,Vector3 b,out Vector3 point){
            point=b;
            if(Live.Count==0)return false;
            var line=b-a;float n=line.sqrMagnitude;
            if(n<1e-10f)return false;
            ValleyThrown closest=null;float best=float.MaxValue;
            foreach(var m in Live){
                if(!m||!m.bank||m.spent||!m.isActiveAndEnabled)continue;
                var d=m.transform.position-a;
                float t=Mathf.Clamp01(Vector3.Dot(d,line)/n);
                float radius=m.counter?TimerContact:.091f;
                if(t>=best||(d-t*line).sqrMagnitude>radius*radius)continue;
                if(t>=1&&Vector3.Dot(d-line,line)>0&&(d-line).sqrMagnitude>radius*radius*.64f)continue;
                closest=m;best=t;
            }
            if(!closest)return false;
            point=a+line*best;closest.Trip(0,point);return true;
        }
        internal static float ChainReach(float radius)=>Mathf.Min(6f,radius*.79f);
        internal static bool WaveReaches(Vector3 origin,Vector3 device,float reach,int mask,out float d){
            var offset=device-origin;
            d=offset.magnitude;
            return d<=reach&&(d<=.3f||!Physics.Raycast(origin+offset.normalized*.068f,offset,d-.18f,mask,QueryTriggerInteraction.Ignore));
        }
        internal static void BlastWave(Vector3 point,float radius,int mask){
            float reach=ChainReach(radius);
            foreach(var m in Live){
                if(!m||!m.bank||m.spent||!m.isActiveAndEnabled)continue;
                if(WaveReaches(point,m.transform.position,reach,mask,out float d))
                    m.Trip(.074f+.057f*d,point);
            }
        }
        internal void Init(ValleyPlayer owner,ValleyCharacterDemo npc,Transform prop,bool bread,List<ValleyThrown> items){
            game=owner;actor=npc;bank=bread;list=items;items.Add(this);
            deployer=npc?npc.MatchSlot+1:0;
            Follow(prop);
            if(!bank){
                cue=gameObject.AddComponent<AudioSource>();ValleyAudio.Space(cue,47);
                cue.clip=ValleyThrowKit.Chimes;
                fuse=cue.clip.length;cue.Play();
            }
        }
        internal void Follow(Transform prop)=>transform.SetPositionAndRotation(prop.position,prop.rotation);
        internal static readonly System.Collections.Generic.HashSet<ValleyThrown> Live=new();
        internal bool Hostile {get;private set;}
        int deployer;
        internal bool OwnedCharge(ValleyPlayer owner,ValleyCharacterDemo who){
            return owner==game&&released&&bank&&!counter&&!spent&&deployer==(who?who.MatchSlot+1:0)&&
                (!who||who.MatchSlot>=0);
        }
        internal void Transfer(ValleyCharacterDemo who,List<ValleyThrown> inventory){
            if(!OwnedCharge(game,who))return;
            list.Remove(this);list=inventory;list.Add(this);actor=who;
            Hostile=who&&!game.Allied(who);
        }
        internal string Symbol=>counter?"TMR":bank?"BMB":"GND";
        void OnDestroy()=>Live.Remove(this);
        // Save the launch mount once. Dismounting or switching bicycles in
        // flight must never grant pass-through to a different rider.
        ValleyBicycle launchedFrom;
        static readonly RaycastHit[] flightHits=new RaycastHit[16];
        internal static bool CastFlight(Vector3 start,float radius,Vector3 delta,int mask,ValleyBicycle ignore,out RaycastHit hit,Transform forecaster=null){
            float distance=delta.magnitude;
            hit=default;
            if(distance<1e-7f)return false;
            Vector3 dir=delta/distance;
            if(!ignore)return Physics.SphereCast(start,radius,dir,out hit,distance,mask,QueryTriggerInteraction.Ignore);
            var hits=flightHits;
            int count=Physics.SphereCastNonAlloc(start,radius,dir,hits,distance,mask,QueryTriggerInteraction.Ignore);
            if(count==hits.Length){
                hits=Physics.SphereCastAll(start,radius,dir,distance,mask,QueryTriggerInteraction.Ignore);
                count=hits.Length;
            }
            float nearest=float.PositiveInfinity;
            for(int n=0;n<count;n++){
                if(hits[n].distance>=nearest)continue;
                var c=hits[n].collider;
                if(!c||c.transform.IsChildOf(ignore.transform))continue;
                // An NPC can sweep through their own shoulder when forecasting
                // a release. A real thrown prop never passes this argument.
                if(forecaster&&ignore.Pilot&&ignore.Pilot.Figure==forecaster&&c.transform.IsChildOf(forecaster))continue;
                if(c.TryGetComponent<ValleyBicycleRiderHit>(out var rider)&&rider.bicycle==ignore)continue;
                nearest=hits[n].distance;hit=hits[n];
            }
            return nearest<float.PositiveInfinity;
        }
        internal void Release(Transform prop,Vector3 v){
            launchedFrom=bank?null:(actor?actor.patrolBike:game.Bicycle);
            Hostile=actor&&!game.Allied(actor);
            Live.Add(this);
            Follow(prop);released=true;velocity=v;
            var rider=actor?actor.airPassenger:game.flight;
            if(rider?.Aboard==true)velocity+=rider.ship.SurfaceSpeed(rider.local);
            var copy=Instantiate(prop,transform,false);
            copy.localPosition=Vector3.zero;copy.localRotation=Quaternion.identity;copy.localScale=prop.lossyScale;copy.gameObject.SetActive(true);
        }
        TextMesh counter;
        int pulses;
        internal void Install(Transform prop,int seconds){
            Release(prop,Vector3.zero);settled=true;fuse=seconds;
            counter=GetComponentInChildren<TextMesh>();
            counter.transform.localRotation=Quaternion.Euler(0,-90,0);
            cue=gameObject.AddComponent<AudioSource>();ValleyAudio.Space(cue,22);
        }
        void Update(){
            using var entryAudit=ValleyEntryReview.Measure(4);
            if(!game){Destroy(gameObject);return;}
            if(game.Paused&&(!game.Teams||!game.StrategicView.MatchLive&&!game.StrategicView.MatchEnded)){if(cue&&cue.isPlaying)cue.Pause();return;}
            if(cue&&!cue.isPlaying)cue.UnPause();
            Advance(Time.deltaTime);
        }
        internal void Advance(float dt){
            if(spent)return;
            if(car)transform.position=car.transform.TransformPoint(local);
            else if(released&&!settled){
                int steps=Mathf.Clamp(Mathf.CeilToInt(dt*Mathf.Max(1/ValleyFlight.MaxStep,velocity.magnitude/.055f)),1,96);
                for(int i=0;i<steps&&!settled;i++)Move(dt/steps);
            }
            fuse-=dt;
            if(counter&&!snapped){
                counter.text=Mathf.Max(0,Mathf.CeilToInt(fuse)).ToString("D3");
                if(fuse<=0&&-fuse>=pulses*.096f&&pulses<6){cue.PlayOneShot(game.sound.ActionClip("Alarm"),.78f);pulses++;}
                if(fuse>-TimerTail)return;
            }else if(fuse>0)return;
            spent=true;Live.Remove(this);list.Remove(this);
            Destroy(gameObject);
            counterProof?.BeforeBlast(fuse,snapped,pulses,transform.position);
            // The throwing NPC may have respawned with a different
            // presentation object while the fuse was still running.
            if(!actor&&deployer>0&&game.Teams&&deployer<=game.rivals.Length)
                actor=game.rivals[deployer-1];
            game.Facilities.FlagCaseBlast(transform.position,counter?9.6f:6.2f,counter?218:130,counter?22:13,deployer==0,actor,!counter,armorPower:counter?252:bank?126:76);
            counterProof?.AfterBlast();
        }
        void Move(float dt){
            var delta=ValleyFlight.Step(ref velocity,dt,bank?.019f:.012f,ValleyFlight.Wind);
            float radius=bank?.047f:.028f;
            if(CastFlight(transform.position,radius,delta,game.interactionMask,launchedFrom,out var hit)){
                transform.position=hit.point+hit.normal*(radius+.002f);
                var deck=ValleyAirSurface.Find(hit.collider,out var surface)?surface.ship:null;
                var ride=deck==null?Vector3.zero:deck.SurfaceSpeed(deck.Local(hit.point));
                // Resolve the bounce relative to the moving planks.
                velocity=Vector3.Reflect(velocity-ride,hit.normal)*.32f;
                settled=hit.normal.y>.55f&&velocity.sqrMagnitude<.7f;
                if(settled&&deck!=null)transform.SetParent(deck.root,true);
                else velocity+=ride;
                return;
            }
            transform.position+=delta;
            transform.Rotate(350*dt,35*dt,0);
            int nearby=Physics.OverlapSphereNonAlloc(transform.position,.39f,candidates,game.interactionMask,QueryTriggerInteraction.Ignore);
            for(int index=0;index<nearby;index++){
                var c=candidates[index];
                var vehicle=c.GetComponentInParent<ValleyHouseArmor>();
                if(!vehicle)continue;
                var p=vehicle.transform.InverseTransformPoint(transform.position);
                if(Mathf.Abs(p.x)>.70f||p.z<-.96f||p.z>(vehicle.Scout?.71f:.55f)||p.y<1.17f||p.y>(vehicle.Scout?1.75f:2))continue;
                car=vehicle;inside=settled=true;local=new Vector3(p.x*.72f,vehicle.Scout?.65f:.96f,p.z*.7f);
                transform.position=car.transform.TransformPoint(local);
                break;
            }
        }
    }
}
