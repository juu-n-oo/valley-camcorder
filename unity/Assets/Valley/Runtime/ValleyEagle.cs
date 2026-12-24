using UnityEngine;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    // Shared by the view rig and the patrol skeleton. Distances are in prop space.
    internal sealed partial class ValleyEagle
    {
        internal readonly bool Glock,M9,Mac,Uzi;
        bool Pdw=>Mac||Uzi;
        internal int Capacity=>M30?3:M1897?6:M1887?5:Shotgun?8:Uzi?25:Pdw?30:M9?15:Revolver?6:Glock?20:7;
        internal bool Automatic {get;private set;}
        float CycleTime=>M30?.39f:M1897?1.48f:M1887?.56f:Shotgun?.46f:Uzi?.088f:Pdw?.067f:M9?.156f:Revolver?.34f:Glock?.083f:.19f;
        readonly Transform selector;
        readonly MeshRenderer shoulderLoop;
        readonly ValleyYunmi viewpoint;
        internal void SwitchMode(){
            if(M30&&reload==0){SelectBore(!RifleMode);return;}
            if(!(Glock||Pdw)||reload>0)return;
            Automatic=!Automatic;
            selector.localRotation=Quaternion.Euler(Automatic?0:64,0,0);
            var pivot=Uzi?new Vector3(-.023f,.027f,.006f):Pdw?new Vector3(-.023f,.046f,.087f):new Vector3(0,.061f,-.037f);
            selector.localPosition=pivot-selector.localRotation*pivot;
            Cue("Latch");
        }
        // Fit a single visible column in the existing channel, leaving room for the compressed coil.
        const float FeedTop=.047f,FollowerHalf=.0015f;
        float Pitch=>Uzi?.005f:Pdw?.006f:M9?.0056f:Glock?.0062f:.0032f;
        float SpringBase=>Uzi?-.089f:Pdw?-.146f:Glock?-.113f:-.049f;
        internal readonly Transform root,mag;
        readonly Transform slide,spring,follower,trigger,hammer;
        readonly Transform[] rounds;
        readonly ValleyPlayer owner;
        readonly AudioSource sound;
        readonly ParticleSystem gas;
        readonly float rigScale;
        readonly bool npc;
        internal ValleyExposure mechanism;
        float DragAt(float phase)=>npc?(mechanism?mechanism.Stroke(phase):1):owner.StrokeSpeed(phase);
        readonly Dictionary<string,AudioClip> clips=new();
        static readonly Dictionary<string,Material> paints=new();
        static Mesh pellet;
        internal int ammo,reserve,shots;
        internal float draw,aim,reload,kick;
        float lastPhase;
        int lastCount=-1;
        bool drawn,aimRequested;
        internal readonly Transform spare;
        readonly Transform[] spareRounds;
        readonly Transform spareFollower,spareSpring;
        bool Tactical=>!Revolver&&reload>0&&ammo>0;
        internal float SlideTravel=>-slide.localPosition.z;
        // Capture before the rider camera moves to its shoulder position in LateUpdate.
        const float SightRange=80f;
        readonly RaycastHit[] sightHits=new RaycastHit[16];
        internal Vector3 SightPoint {get;private set;}
        bool Trace(Vector3 origin,Vector3 direction,float distance,out RaycastHit nearest)
        {
            if(!owner.Bicycle)
                return Physics.Raycast(origin,direction,out nearest,distance,owner.interactionMask,QueryTriggerInteraction.Ignore);
            int count=Physics.RaycastNonAlloc(origin,direction,sightHits,distance,owner.interactionMask,QueryTriggerInteraction.Ignore);
            nearest=default;
            bool found=false;
            for(int i=0;i<count;i++){
                var hit=sightHits[i];
                if(found&&hit.distance>=nearest.distance)continue;
                var part=hit.collider.transform;
                if(part.IsChildOf(owner.transform)||part.IsChildOf(owner.Bicycle.transform))continue;
                nearest=hit;
                found=true;
            }
            return found;
        }
        internal Ray LastShot {get;private set;}
        internal Vector3 Muzzle=>M30?DrillMuzzle:M1897?root.TransformPoint(0,.068f,.686f):M1887?root.TransformPoint(0,.068f,.571f):Shotgun?root.TransformPoint(0,.068f,.722f):Uzi?root.TransformPoint(0,.055f,.251f):Pdw?root.TransformPoint(0,.055f,.178f):M9?root.TransformPoint(0,.064f,.171f):Revolver?root.TransformPoint(0,.069f,.225f):root.TransformPoint(0,Glock?.064f:.065f,Glock?.151f:.199f);
        internal bool Visible=>root.gameObject.activeInHierarchy&&draw>.04f;
        static Material Finish(string key)
        {
            if(paints.TryGetValue(key,out var cached)&&cached)return cached;
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color=key switch {
                "Body"=>new Color(.247f,.248f,.231f),
                "Stock"=>new Color(.10f,.104f,.099f),
                "Safe"=>new Color(.96f,.025f,.013f),
                "Steel" or "Drum" or "Yoke"=>new Color(.58f,.575f,.535f),
                "Hull"=>new Color(.82f,.082f,.027f),
                "StockHole" or "Primer"=>new Color(.055f,.04f,.035f),
                "Pump" or "Stock"=>new Color(.119f,.118f,.11f),
                "Walnut"=>new Color(.32f,.152f,.081f),
                "Grain"=>new Color(.275f,.136f,.076f),
                "SideRed"=>new Color(.63f,.049f,.019f),
                "SideGold" or "Brass"=>new Color(.98f,.674f,.205f),
                "Olive"=>new Color(.246f,.249f,.169f),
                "Grip" or "Cup" or "Loader"=>new Color(.092f,.085f,.076f),
                "Orange"=>new Color(1,.32f,.018f),
                "Dot" or "Dots"=>Color.white,
                "Spring" or "BB"=>new Color(.83f,.85f,.89f),
                "Mag"=>new Color(.47f,.49f,.52f),
                "Chamber"=>new Color(.265f,.274f,.28f),
                "Barrel" or "Slide"=>new Color(.20f,.207f,.208f),
                "Inset"=>new Color(.15f,.155f,.156f),
                "Rubber" or "Bore" or "Ports"=>new Color(.052f,.048f,.047f),
                "Frame" or "Ribs"=>new Color(.125f,.133f,.15f),
                _=>new Color(.205f,.215f,.23f)};
            m.SetFloat("_Metallic",key is "Grain" or "Walnut" or "Orange" or "Rubber" or "Dots" or "Dot"?0:.55f);
            m.SetFloat("_Smoothness",key=="Rubber"?.24f:key=="BB"?.87f:key=="Chamber"?.63f:.42f);
            return paints[key]=m;
        }
        static Transform Node(Transform parent,string name,Mesh mesh=null,string paint=null)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);
            if(mesh){
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Finish(paint??name);
            }
            return t;
        }
        internal ValleyEagle(ValleyPlayer player,Transform parent,bool patrol=false,bool glock=false,bool revolver=false,bool m9=false,bool mac=false,bool uzi=false,bool spas=false,bool m1887=false,bool m1897=false,bool m30=false)
        {
            M30=m30;M1897=m1897;Spas=spas;M1887=m1887;Mac=mac;Uzi=uzi;M9=m9;Revolver=revolver;Glock=glock;Automatic=glock||Pdw;
            rounds=new Transform[Capacity];spareRounds=new Transform[Capacity];
            var asset=M30?"M30":M1897?"M1897":M1887?"M1887":Shotgun?"Spas":Uzi?"Uzi":Pdw?"Mac10":M9?"M9":Revolver?"Revolver":Glock?"Glock":"Eagle";
            owner=player;npc=patrol;rigScale=parent.lossyScale.x;
            root=Node(parent,M30?"M30 Luftwaffe Drilling":M1897?"M1897 GBB":M1887?"M1887 GBB":Shotgun?"SPAS-12 GBB":Uzi?"UZI GBB":Pdw?"MAC-10 GBB":M9?"M9 GBB":Revolver?"Revolver GBB":Glock?"Glock 18 GBB":"Desert Eagle GBB");
            root.localScale=Vector3.one/rigScale;
            slide=Node(root,"Action");mag=Node(root,"Magazine");
            foreach(var mesh in Resources.Load<GameObject>(asset+"/"+asset).GetComponentsInChildren<MeshFilter>()){
                string key=mesh.name;
                if(key=="BB"){pellet=mesh.sharedMesh;continue;}
                var holder=key switch {
                    "Barrel" or "Bore" or "Collar" or "Rib" or "Orange" or "Bead" or "Leaf" or "Check" or "Fore" when M30=>slide,
                    "Hull" or "Brass" or "Primer" when Shotgun=>mag,
                    "Mag" or "Ports" or "Follower" or "Spring"=>mag,
                    "Selector" or "Sight" or "Dots" when Pdw=>root,
                    "Safe" or "Slide" or "Ribs" or "Sight" or "Dots" or "Selector"=>slide,
                    "Dot" when Glock=>slide,
                    _=>root};
                var t=Node(holder,key,mesh.sharedMesh,
                    M30?key switch{
                        "Stock" or "Fore"=>"Walnut","Check"=>"Grain","Case" or "Bead"=>"Brass",
                        "Rib" or "Leaf" or "Switch" or "Latch"=>"Frame","Cap"=>"Primer","Collar"=>"Steel",_=>key}:
                    M1897&&(key is "Pump" or "Stock")?"Walnut":M1897&&key=="Hull"?"Frame":(Glock||M9||Pdw)&&key=="Mag"?"Frame":key);
                if(Shotgun&&key=="StockHole")stockDetail=t.GetComponent<MeshRenderer>();
                if((Shotgun||Pdw)&&key=="Stock"&&!npc){
                    shoulderLoop=t.GetComponent<MeshRenderer>();
                    viewpoint=owner.GetComponent<ValleyYunmi>();
                }
                if(key=="Selector")selector=t;
                if(key=="Trigger")trigger=t;
                if(key=="Hammer")hammer=t;
                if(key=="Spring")spring=t;
                if(key=="Follower")follower=t;
            }
            if(Revolver)cylinder=new Cylinder(this);
            else if(!Shotgun)for(int i=0;i<Capacity;i++){
                rounds[i]=Node(mag,"BB",pellet);
                rounds[i].localScale=Vector3.one*(Uzi?.82f:Pdw?.98f:M9?.91f:Glock?1f:.52f);
                rounds[i].localPosition=new Vector3(0,FeedTop-(i+.5f)*Pitch,.021f);
            }
            if(!npc&&!Revolver&&!Shotgun){
                spare=Object.Instantiate(mag,root,false);
                spare.name="Fresh magazine";
                spareFollower=spare.Find("Follower");
                spareSpring=spare.Find("Spring");
                int i=0;
                foreach(Transform child in spare)if(child.name=="BB")spareRounds[i++]=child;
                spare.gameObject.SetActive(false);
            }
            sound=root.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;sound.spatialBlend=patrol?1:0;sound.minDistance=5;sound.maxDistance=100;
            sound.dopplerLevel=0;
            foreach(var k in new[]{"Vent","Draw","Seat","Rack","Fabric","Latch"})
                if(!clips.TryGetValue(k,out var c)||!c)clips[k]=Resources.Load<AudioClip>(asset+"/"+k);
            if(Revolver){
                clips["Spill"]=Resources.Load<AudioClip>("Revolver/Spill");
                clips["Index"]=Resources.Load<AudioClip>("Revolver/Index");
            }
            gas=player.Facilities.AtmosphereParticles(Vector3.zero,"GBB chamber vapour",
                ValleyMapInteractions.ParticleLook.Mist,true,.07f,.23f,.032f,.115f,.37f,1.2f,-.02f,new Color(.93f,.96f,1,.59f));
            gas.transform.SetParent(root,false);
            gas.transform.localPosition=M1887?new Vector3(0,.085f,.067f):Shotgun?new Vector3(.024f,.061f,.106f):Uzi?new Vector3(.023f,.062f,.014f):Pdw?new Vector3(.022f,.066f,.025f):M9?new Vector3(.004f,.073f,.022f):Revolver?new Vector3(.016f,.069f,.07f):new Vector3(.012f,.074f,.019f);
            gas.transform.localRotation=Quaternion.LookRotation(new Vector3(.85f,1,.14f));
            var cone=gas.shape;cone.radius=.006f;cone.angle=30;
            if(M1887)gas.transform.localRotation=Quaternion.LookRotation(Vector3.up);
            if(Shotgun)BuildShotgun();
            if(M30)BuildDrill();
            Reset();
        }
        internal void Reset(){ammo=Capacity;reserve=Capacity*3;if(M30){Live=7;fired=0;pocketRifle=3;RifleMode=false;}Hide();cylinder?.Reset();}
        internal float Press=>M1897?1-Ease(CycleTime-kick,.14f,.36f):Mathf.Clamp01(kick*12);
        internal void Hide(){
            draw=aim=reload=kick=lastPhase=0;drawn=aimRequested=false;
            if(Shotgun){LeverOpen=0;cycling=closing=false;hullAge=1;reach=loadLift=0;spent.gameObject.SetActive(false);mag.gameObject.SetActive(false);}
            if(M30)DrillHide();
            if(spare)spare.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }
        void Cue(string k){sound.PlayOneShot(clips[k],k=="Vent"?1f:.7f);}
        internal void Reload(){
            if(draw<=.6f||reload>0||ammo>=Capacity||reserve<=0)return;
            if(M30){if(kick>0)return;PlanDrill();if(refillMask==0)return;}
            if(Shotgun&&kick>(M1887||M1897?.095f:.21f))return;
            reload=.001f;
            if(Shotgun)return;
            if(Tactical)Feed(spareRounds,spareFollower,spareSpring,Mathf.Min(Capacity,ammo+reserve));
        }
        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Raise(float t)=>Ease(t,0,.2f)*(1-Ease(t,.79f,1));
        void Feed(Transform[] rounds,Transform follower,Transform spring,int count)
        {
            for(int i=0;i<Capacity;i++)rounds[i].gameObject.SetActive(i<count);
            float y=FeedTop-count*Pitch-FollowerHalf;
            follower.localPosition=new Vector3(0,y,.0195f);
            spring.localPosition=new Vector3(0,SpringBase,.0195f);
            spring.localScale=new Vector3(1,(y-FollowerHalf-SpringBase)/.098f,1);
        }

        // Both magazines share the support palm during the short exchange.
        void Exchange(float t)
        {
            var eye=owner.view.transform;
            var socket=Pdw?root.TransformPoint(0,-.015f,-.002f):root.TransformPoint(0,-.015f,M9?-.021f:-.007f);
            var seated=Pdw?root.rotation:root.rotation*Quaternion.Euler(11,0,0);
            var clear=socket+seated*Vector3.down*.118f;
            float pull=Ease(t,.30f,.45f),outward=Ease(t,.43f,.56f);
            float bring=Ease(t,.12f,.36f),lineUp=Ease(t,.49f,.59f),seat=Ease(t,.59f,.70f);
            float tuck=Ease(t,.72f,.87f);
            var palm=Uzi?eye.TransformPoint(-.047f,-.045f,.32f):Pdw?eye.TransformPoint(-.049f,-.023f,.329f):M9?eye.TransformPoint(-.041f,-.064f,.35f):Glock?eye.TransformPoint(-.035f,-.047f,.37f):eye.TransformPoint(-.052f,-.092f,.32f);
            var display=eye.rotation*Quaternion.Euler(-6,158,Pdw?-19:M9?-33:Glock?-46:-18);
            mag.position=Vector3.Lerp(Vector3.Lerp(socket,clear,pull),palm-eye.right*(Pdw?.043f:.026f),outward)
                -eye.up*(.27f*tuck);
            mag.rotation=Quaternion.Slerp(seated,display,outward);
            spare.gameObject.SetActive(true);
            spare.position=Vector3.Lerp(Vector3.Lerp(palm+eye.right*(Pdw?.031f:.018f)-eye.up*(.28f*(1-bring)),clear,lineUp),socket,seat);
            spare.rotation=Quaternion.Slerp(display,seated,lineUp);
        }

        internal void Magazine(int count,float t)
        {
            if(count!=lastCount){
                lastCount=count;
                Feed(rounds,follower,spring,count);
            }
            if(Tactical){Exchange(t);return;}
            if(spare)spare.gameObject.SetActive(false);
            float travel=Ease(t,.12f,.29f)*(1-Ease(t,.62f,.76f));
            float pocket=Ease(t,.36f,.45f)*(1-Ease(t,.48f,.56f));
            mag.localPosition=Pdw?new Vector3(0,-.015f-.128f*travel,-.002f):new Vector3(0,-.015f-.116f*travel,(M9?-.021f:-.007f)-.026f*travel);
            mag.localRotation=Pdw?Quaternion.identity:Quaternion.Euler(11,0,0);
            float present=Ease(t,.21f,.31f)*(1-Ease(t,.60f,.71f));
            if(npc){
                mag.localPosition+=new Vector3(-.08f*present,-.09f*pocket,-.021f*present);
                mag.localRotation*=Quaternion.Euler(0,42*present,12*present);
            }else if(present>0){
                var eye=owner.view.transform;
                var at=Uzi?eye.TransformPoint(-.064f,-.048f-.33f*pocket,.36f):Pdw?eye.TransformPoint(-.072f,-.028f-.34f*pocket,.39f):M9?eye.TransformPoint(-.058f,-.077f-.25f*pocket,.318f):Glock?eye.TransformPoint(-.073f,-.044f-.32f*pocket,.345f):eye.TransformPoint(-.073f,-.09f-.22f*pocket,.282f);
                mag.position=Vector3.Lerp(mag.position,at,present);
                mag.rotation=Quaternion.Slerp(mag.rotation,eye.rotation*Quaternion.Euler(-8,157,Pdw?-35:M9?-29:Glock?-31:-16),present);
            }
        }
        void Animate(float dt,int count,float t)
        {
            if(M30){DrillMotion(dt,t);return;}
            if(Shotgun){ShotgunMotion(dt,t);return;}
            float kickTime=1-kick/CycleTime;
            if(Revolver){
                cylinder.Pose(count,t,1-Ease(kickTime,0,.39f));
                lastPhase=t;kick=Mathf.Max(0,kick-dt);
                return;
            }
            float back=Ease(kickTime,0,.15f)*(1-Ease(kickTime,.15f,.54f));
            if(count==0&&t<.86f)back=1;
            if(!Tactical&&t>.77f)back=Mathf.Max(back,Ease(t,.77f,.86f)*(1-Ease(t,.86f,.92f)));
            slide.localPosition=Vector3.back*((Pdw?.056f:M9?.039f:Glock?.036f:.042f)*back);
            trigger.localPosition=Vector3.back*(.006f*Press);
            if(M9){
                var hinge=new Vector3(0,.044f,-.052f);
                hammer.localRotation=Quaternion.Euler(-35*back,0,0);
                hammer.localPosition=hinge-hammer.localRotation*hinge;
            }else if(hammer)hammer.localPosition=Vector3.back*(back*.016f);
            if(t>0){
                float latch=Tactical?.30f:.13f,cloth=Tactical?.08f:.39f;
                if(lastPhase<latch&&t>=latch)Cue("Latch");
                if(lastPhase<cloth&&t>=cloth)Cue("Fabric");
                if(Tactical&&lastPhase<.75f&&t>=.75f)Cue("Fabric");
                if(lastPhase<.685f&&t>=.685f)Cue("Seat");
                if(!Tactical&&lastPhase<.805f&&t>=.805f)Cue("Rack");
            }
            lastPhase=t;
            Magazine(!Tactical&&t>.455f?(npc?Capacity:Mathf.Min(Capacity,count+reserve)):count,t);
            kick=Mathf.Max(0,kick-dt);
        }
        internal void Advance(float dt,bool show,bool fire,bool ads,float gait)
        {
            draw=Mathf.MoveTowards(draw,show?1:0,dt*4.3f);
            root.gameObject.SetActive(draw>0);
            if(draw==0){Hide();return;}
            owner.Equipment.PrepareShot(0,true);
            if(!drawn){Cue("Draw");drawn=true;}
            if(Shotgun)PrepareSpread();
            else if(reload>0){
                reload+=dt*DragAt(reload)/(Pdw?(Tactical?1.82f:2.02f):Revolver?2.65f:M9?(Tactical?1.65f:1.91f):Glock?(Tactical?1.57f:1.72f):(Tactical?1.70f:1.86f));
                if(reload>=1){int n=Mathf.Min(reserve,Capacity-ammo);ammo+=n;reserve-=n;reload=0;}
            }
            // Controls.aim is the rising edge of RMB, just like the other weapons.
            if(!show)aimRequested=false;
            else if(ads)aimRequested=!aimRequested;
            aim=Mathf.MoveTowards(aim,aimRequested&&reload==0&&show?1:0,dt*6);
            var t=reload;
            float lift=Raise(t),snap=Kick;
            if(M30){DrillPose(gait,dt);t=reload;}
            else if(Shotgun){ShotgunPose(gait,dt,fire);t=reload;}
            else if(Revolver)RevolverPose(t,snap);
            else if(Pdw){
                // Keep the shoulder loop behind the first-person sight plane.
                if(shoulderLoop)shoulderLoop.enabled=viewpoint&&viewpoint.ThirdPerson;
                var rest=Uzi?new Vector3(.063f+.002f*Mathf.Sin(gait),-.132f+.003f*Mathf.Cos(gait),.324f):new Vector3(.052f+.003f*Mathf.Sin(gait),-.128f+.003f*Mathf.Cos(gait),.354f);
                var pos=Vector3.Lerp(rest,Uzi?new Vector3(0,-.097f,.336f):new Vector3(0,-.099f,.378f),aim);
                float tilt=Ease(t,.16f,.37f)*(1-Ease(t,.57f,.77f));
                pos+=new Vector3(.049f,.077f,-.012f)*lift+new Vector3(.012f,-.028f,.028f)*tilt;
                pos+=new Vector3(.049f,-.32f,0)*(1-draw)+new Vector3(0,.007f,-.018f)*snap;
                root.localPosition=pos/rigScale;
                root.localRotation=Quaternion.Euler(-6*(1-aim)-7*snap-21*lift-12*tilt-25*(1-draw),
                    -10*(1-aim)-30*lift+27*tilt,(Uzi?28:19)*lift-(Uzi?59:48)*tilt+2*snap);
            }
            else if(M9){
                // The wrist rolls outward first, then dips to meet the support hand.
                var rest=new Vector3(.041f+.003f*Mathf.Sin(gait),-.119f+.002f*Mathf.Cos(gait),.437f);
                var pos=Vector3.Lerp(rest,new Vector3(0,-.080f,.405f),aim);
                float meet=Ease(t,.43f,.62f)*(1-Ease(t,.68f,.82f));
                pos+=new Vector3(.067f,.089f,-.039f)*lift+new Vector3(-.015f,-.018f,.016f)*meet;
                pos+=new Vector3(.052f,-.32f,-.11f)*(1-draw)+new Vector3(0,.013f,-.026f)*snap;
                root.localPosition=pos/rigScale;
                root.localRotation=Quaternion.Euler(-6*(1-aim)-13*snap-25*lift+9*meet-30*(1-draw),
                    -5*(1-aim)-43*lift+9*meet,24*lift+3*snap-8*meet);
            }
            else{
            var pos=Glock?Vector3.Lerp(new Vector3(.028f,-.116f,.43f),new Vector3(0,-.077f,.388f),aim):
                Vector3.Lerp(new Vector3(.034f,-.126f,.435f),new Vector3(0,-.089f,.425f),aim);
            pos+=new Vector3(.004f*Mathf.Sin(gait),.002f*Mathf.Cos(gait),0)*(1-aim);
            pos+=(Glock?new Vector3(.027f,.109f,-.026f):new Vector3(.078f,.125f,-.046f))*lift;
            pos+=new Vector3(.06f,-.35f,-.12f)*(1-draw)+new Vector3(0,.018f,-.034f)*snap;
            root.localPosition=pos/rigScale;
            root.localRotation=Quaternion.Euler(-6*(1-aim)-snap*(Glock?10:19)-lift*(Glock?31:23)-28*(1-draw),-lift*(Glock?55:47)-4*(1-aim),lift*(Glock?18:32)+snap*(Glock?1.7f:4));
            }
            var cam=owner.view.transform;
            // Resolve once, before a shot or the orbit camera can move any colliders.
            SightPoint=Trace(cam.position,cam.forward,SightRange,out var hit)
                ?hit.point:cam.position+cam.forward*SightRange;
            if(show&&fire&&draw>=.99f&&t==0&&kick<=0){
                if(ammo==0||M30&&(Live&(1<<NextBore))==0)Reload();
                else{
                    LastShot=new Ray(Muzzle,SightPoint-Muzzle);
                    var shot=Fire(LastShot.direction,null);
                    var clearance=Muzzle-cam.position;
                    if(Trace(cam.position,clearance.normalized,clearance.magnitude,out var wall)){
                        shot.Obstructed(wall);
                        if(Shotgun&&!(M30&&RifleMode))for(int i=1;i<spread.Length;i++)spread[i].Obstructed(wall);
                    }
                    ammo--;
                }
            }
            Animate(dt,ammo,t);
        }
        float Kick=>Mathf.Sin(Mathf.PI*Mathf.Clamp01(kick/CycleTime));
        internal ValleyToyCar Fire(Vector3 direction,ValleyCharacterDemo shooter)
        {
            var shot=Launch(direction,shooter,0);
            if(M30)DrillShot(direction,shooter);
            else if(Shotgun)Scatter(direction,shooter);
            kick=CycleTime;shots++;Cue(M30&&RifleMode?"Single":"Vent");if(Revolver)Cue("Index");gas.Emit(Pdw?4:M9?6:Glock?7:11);
            return shot;
        }
        ValleyToyCar Launch(Vector3 direction,ValleyCharacterDemo shooter,int color)
        {
            var shot=owner.Equipment.SpawnMarble(color,Muzzle,direction*74,.004f,1,shooter!=null);
            shot.MatchOwner=shooter;
            shot.GetComponent<MeshFilter>().sharedMesh=pellet;
            shot.GetComponent<MeshRenderer>().sharedMaterial=Finish("BB");
            foreach(Transform child in shot.transform)child.gameObject.SetActive(false);
            shot.transform.localScale=Vector3.one;
            return shot;
        }
        internal void Patrol(float dt,Vector3 anchor,Quaternion turn,float t,int count)
        {
            draw=1;root.gameObject.SetActive(true);
            if(Shotgun){
                PrepareSpread();
                float lift=Raise(t);
                if(M30){
                    if(t==0&&count>0)SelectBore(ShotCount==0);
                    root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-11*Kick-25*lift,-15*lift,16*lift));
                }
                else if(M1897){
                    lift=Ease(t,0,.055f)*(1-Ease(t,.956f,1));
                    root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-11*Kick-47*lift,-8*lift,-69*lift));
                }
                else if(M1887)root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-9*Kick-24*lift,-15*lift,-28*lift));
                else root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-14*Kick-32*lift,-12*lift,72*lift));
                Animate(dt,count,t);
                return;
            }
            root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-(Pdw?8:Revolver?25:M9?13:Glock?10:18)*Kick-(Glock?32:24)*Raise(t)-(Revolver?38*Ease(t,.14f,.28f)*(1-Ease(t,.38f,.53f)):0),-(M9?41:24)*Raise(t),(M9?24:29)*Raise(t)));
            Animate(dt,count,t);
        }
        internal ValleyHandContact Contact(bool support,bool riding)
        {
            float side=(riding?-1:1)*(support?-1:1);
            if(M30){
                var basis=support?Quaternion.Slerp(slide.rotation,carrier.rotation,reach):root.rotation;
                return new ValleyHandContact(DrillPalm(support,side),basis*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side),1,true);
            }
            if(Shotgun)return ShotgunContact(support,side);
            var target=root.TransformPoint(side*(support?.025f:.024f),support?-.017f:-.008f,support?.003f:(Glock?-.032f:-.035f));
            if(Pdw)target=root.TransformPoint(side*(support?.021f:.019f),support?-.012f:-.009f,support?.014f:-.036f);
            if(Uzi&&support)target=root.TransformPoint(side*.022f,.026f,.092f);
            if(M9)target=root.TransformPoint(side*(support?.022f:.015f),support?-.014f:-.009f,support?-.010f:-.042f);
            float t=lastPhase;
            float hold=Ease(t,.01f,.145f)*(1-Ease(t,.73f,.80f));
            float rack=Tactical?0:Ease(t,.73f,.82f)*(1-Ease(t,.89f,1));
            if(Revolver){
                target=root.TransformPoint(side*(support?.025f:.018f),support?-.014f:-.007f,support?-.006f:-.046f);
                float blend=support?Ease(t,.02f,.16f)*(1-Ease(t,.87f,1)):0;
                return new ValleyHandContact(Vector3.Lerp(target,cylinder.Palm(t),blend),
                    Quaternion.LookRotation(root.forward-root.up*.18f,-root.right*side),1,true);
            }
            if(support&&Tactical){
                var eye=owner.view.transform;
                var pinch=Vector3.Lerp(spare.position,mag.position,Ease(t,.40f,.55f));
                if(M9)pinch+=eye.right*.013f-eye.up*.011f;
                if(Uzi)pinch-=Vector3.Lerp(spare.up,mag.up,Ease(t,.40f,.55f))*.036f;
                else if(Pdw)pinch+=Vector3.Lerp(spare.up,mag.up,Ease(t,.40f,.55f))*(-.061f);
                if(Glock)pinch+=Vector3.Lerp(spare.up,mag.up,Ease(t,.40f,.55f))*(-.048f)+eye.up*.031f;
                float grasp=Ease(t,.03f,.15f)*(1-Ease(t,.82f,.985f));
                var grip=Quaternion.LookRotation(root.forward-root.up*.14f,-root.right*side);
                return new ValleyHandContact(Vector3.Lerp(target,pinch-eye.right*.018f-eye.up*.031f,grasp),
                    Quaternion.Slerp(grip,Quaternion.LookRotation(eye.forward+eye.up*.35f,eye.right),grasp),1,true);
            }
            if(support){
                target=Vector3.Lerp(target,mag.TransformPoint(side*.023f,Uzi?-.055f:Pdw?-.087f:-.033f,0),hold);
                target=Vector3.Lerp(target,Pdw?slide.TransformPoint(side*.018f,.094f,.081f):slide.TransformPoint(side*.025f,M9?.063f:Glock?.069f:.077f,-.027f),rack);
            }
            var rot=Quaternion.LookRotation(root.forward-root.up*.14f,-root.right*side);
            if(support&&hold>0&&!npc){
                var camera=owner.view.transform;
                var held=Uzi?mag.TransformPoint(.019f,-.055f,0):Pdw?mag.TransformPoint(.019f,-.083f,0):Glock?mag.TransformPoint(.018f,-.061f,0):mag.position-camera.right*.021f-camera.up*.035f;
                target=Vector3.Lerp(target,held,hold);
                rot=Quaternion.Slerp(rot,Quaternion.LookRotation(camera.forward+camera.up*.35f,camera.right),hold);
            }
            return new ValleyHandContact(target,rot,1,true);
        }
        readonly Vector3[] pads=new Vector3[5];
        internal Vector3[] Pads(bool support,bool riding)
        {
            if(M30)return DrillPads(support,(riding?-1:1)*(support?-1:1));
            if(Shotgun)return ShotgunPads(support,(riding?-1:1)*(support?-1:1));
            if(Revolver){
                if(support&&lastPhase>0)return null;
                float sign=(riding?-1:1)*(support?-1:1);
                for(int i=0;i<4;i++)pads[i]=root.TransformPoint(sign*.004f,.014f-.016f*i,
                    i==0&&!support?.041f:(support?.017f:.009f)-i*.0045f);
                pads[4]=root.TransformPoint(-sign*.021f,.015f,-.005f);
                return pads;
            }
            if(support&&lastPhase>0){
                if(Tactical?lastPhase>.14f&&lastPhase<.85f:lastPhase>.21f&&lastPhase<.72f){
                    var eye=owner.view.transform;
                    var center=Tactical?Vector3.Lerp(spare.position,mag.position,Ease(lastPhase,.40f,.55f)):mag.position;
                    if(Glock||Pdw){
                        float exchange=Tactical?Ease(lastPhase,.40f,.55f):1;
                        var axis=Vector3.Lerp(spare.up,mag.up,exchange);
                        if(Mac)center-=axis*.023f;
                        for(int i=0;i<4;i++)pads[i]=center-axis*(.032f+i*.014f)+eye.forward*.013f+eye.right*.006f;
                        pads[4]=center-axis*.064f-eye.forward*.018f;
                        return pads;
                    }
                    for(int i=0;i<4;i++)pads[i]=center+eye.forward*.012f+eye.right*.007f-eye.up*(.01f+i*.013f);
                    pads[4]=center-eye.forward*.015f-eye.up*.029f;
                    return pads;
                }
                return null;
            }
            float side=(riding?-1:1)*(support?-1:1);
            if(Uzi&&support){
                for(int i=0;i<4;i++)pads[i]=root.TransformPoint(-side*.023f,.035f,.137f-i*.016f);
                pads[4]=root.TransformPoint(side*.024f,.052f,.107f);
                return pads;
            }
            // The front strap slopes back with the heel. Keep distal pads on its
            // surface and let the support hand wrap around the firing fingers.
            for(int i=0;i<4;i++){
                float y=.013f-.017f*i-(support?.006f:0);
                float front=Pdw?(support?.031f:.022f):.024f+(y+.015f)*.194f;
                pads[i]=root.TransformPoint(support?-side*.011f:side*.004f,y,front+(support?.011f:0));
            }
            if(!support)pads[0]=root.TransformPoint(side*.006f,.014f,.041f-.006f*Press);
            pads[4]=root.TransformPoint(support?side*.028f:-side*.021f,support?.009f:.017f,support?.024f:-.005f);
            return pads;
        }
    }
}
