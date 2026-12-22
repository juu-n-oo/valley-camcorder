using UnityEngine;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    // Shared by the view rig and the patrol skeleton. Distances are in prop space.
    internal sealed class ValleyEagle
    {
        internal const int Capacity=27;
        // Fit a single visible column in the existing channel, leaving room for the compressed coil.
        const float FeedTop=.047f, Pitch=.0032f, FollowerHalf=.0015f, SpringBase=-.049f;
        internal readonly Transform root,mag;
        readonly Transform slide,spring,follower,trigger,hammer;
        readonly Transform[] rounds=new Transform[Capacity];
        readonly ValleyPlayer owner;
        readonly AudioSource sound;
        readonly ParticleSystem gas;
        readonly float rigScale;
        readonly bool npc;
        static readonly Dictionary<string,AudioClip> clips=new();
        static readonly Dictionary<string,Material> paints=new();
        static Mesh pellet;
        internal int ammo,reserve,shots;
        internal float draw,aim,reload,kick;
        float lastPhase;
        int lastCount=-1;
        bool drawn;
        internal Vector3 Muzzle=>root.TransformPoint(0,.064f,.199f);
        internal bool Visible=>root.gameObject.activeInHierarchy&&draw>.04f;
        static Material Finish(string key)
        {
            if(paints.TryGetValue(key,out var cached)&&cached)return cached;
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.color=key switch {
                "Orange"=>new Color(1,.32f,.018f),
                "Dot" or "Dots"=>Color.white,
                "Spring" or "BB"=>new Color(.83f,.85f,.89f),
                "Mag" or "Chamber"=>new Color(.47f,.49f,.52f),
                "Rubber" or "Bore" or "Ports"=>new Color(.052f,.048f,.047f),
                "Frame" or "Ribs"=>new Color(.125f,.133f,.15f),
                _=>new Color(.205f,.215f,.23f)};
            m.SetFloat("_Metallic",key is "Orange" or "Rubber" or "Dots" or "Dot"?0:.55f);
            m.SetFloat("_Smoothness",key=="Rubber"?.18f:key=="BB"?.87f:.47f);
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
        internal ValleyEagle(ValleyPlayer player,Transform parent,bool patrol=false)
        {
            owner=player;npc=patrol;rigScale=parent.lossyScale.x;
            root=Node(parent,"Desert Eagle GBB");
            root.localScale=Vector3.one/rigScale;
            slide=Node(root,"Action");mag=Node(root,"Magazine");
            foreach(var mesh in Resources.Load<GameObject>("Eagle/Eagle").GetComponentsInChildren<MeshFilter>()){
                string key=mesh.name;
                if(key=="BB"){pellet=mesh.sharedMesh;continue;}
                var holder=key switch {
                    "Mag" or "Ports" or "Follower" or "Spring"=>mag,
                    "Slide" or "Ribs" or "Sight" or "Dots"=>slide,
                    _=>root};
                var t=Node(holder,key,mesh.sharedMesh);
                if(key=="Trigger")trigger=t;
                if(key=="Hammer")hammer=t;
                if(key=="Spring")spring=t;
                if(key=="Follower")follower=t;
            }
            for(int i=0;i<Capacity;i++){
                rounds[i]=Node(mag,"BB",pellet);
                rounds[i].localScale=Vector3.one*.52f;
                rounds[i].localPosition=new Vector3(0,FeedTop-(i+.5f)*Pitch,.021f);
            }
            sound=root.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;sound.spatialBlend=patrol?1:0;sound.minDistance=5;sound.maxDistance=100;
            sound.dopplerLevel=0;
            foreach(var k in new[]{"Vent","Draw","Seat","Rack","Fabric","Latch"})
                if(!clips.TryGetValue(k,out var c)||!c)clips[k]=Resources.Load<AudioClip>("Eagle/"+k);
            gas=player.Facilities.AtmosphereParticles(Vector3.zero,"GBB chamber vapour",
                ValleyMapInteractions.ParticleLook.Mist,true,.07f,.23f,.032f,.115f,.37f,1.2f,-.02f,new Color(.93f,.96f,1,.59f));
            gas.transform.SetParent(root,false);
            gas.transform.localPosition=new Vector3(.012f,.074f,.019f);
            gas.transform.localRotation=Quaternion.LookRotation(new Vector3(.85f,1,.14f));
            var cone=gas.shape;cone.radius=.006f;cone.angle=30;
            Reset();
        }
        internal void Reset(){ammo=Capacity;reserve=Capacity*3;Hide();}
        internal float Press=>Mathf.Clamp01(kick*12);
        internal void Hide(){
            draw=aim=reload=kick=lastPhase=0;drawn=false;
            root.gameObject.SetActive(false);
        }
        void Cue(string k){sound.PlayOneShot(clips[k],k=="Vent"?1f:.7f);}
        internal void Reload(){
            if(draw>.6f&&reload==0&&ammo<Capacity&&reserve>0)reload=.001f;
        }
        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Raise(float t)=>Ease(t,0,.2f)*(1-Ease(t,.79f,1));
        internal void Magazine(int count,float t)
        {
            if(count!=lastCount){
                lastCount=count;
                for(int i=0;i<Capacity;i++)rounds[i].gameObject.SetActive(i<count);
                float y=FeedTop-count*Pitch-FollowerHalf;
                follower.localPosition=new Vector3(0,y,.0195f);
                spring.localPosition=new Vector3(0,SpringBase,.0195f);
                spring.localScale=new Vector3(1,(y-FollowerHalf-SpringBase)/.098f,1);
            }
            float travel=Ease(t,.12f,.29f)*(1-Ease(t,.62f,.76f));
            float pocket=Ease(t,.36f,.45f)*(1-Ease(t,.48f,.56f));
            mag.localPosition=new Vector3(0,-.015f-.116f*travel,-.007f-.026f*travel);
            mag.localRotation=Quaternion.Euler(11,0,0);
            float present=Ease(t,.21f,.31f)*(1-Ease(t,.60f,.71f));
            if(npc){
                mag.localPosition+=new Vector3(-.08f*present,-.09f*pocket,-.021f*present);
                mag.localRotation*=Quaternion.Euler(0,42*present,12*present);
            }else if(present>0){
                var eye=owner.view.transform;
                var at=eye.TransformPoint(-.073f,-.09f-.22f*pocket,.282f);
                mag.position=Vector3.Lerp(mag.position,at,present);
                mag.rotation=Quaternion.Slerp(mag.rotation,eye.rotation*Quaternion.Euler(-8,157,-16),present);
            }
        }
        void Animate(float dt,int count,float t)
        {
            float kickTime=1-kick/.19f;
            float back=Ease(kickTime,0,.15f)*(1-Ease(kickTime,.15f,.54f));
            if(count==0&&t<.86f)back=1;
            if(t>.77f)back=Mathf.Max(back,Ease(t,.77f,.86f)*(1-Ease(t,.86f,.92f)));
            slide.localPosition=Vector3.back*(.042f*back);
            trigger.localPosition=Vector3.back*(.006f*Press);
            hammer.localPosition=Vector3.back*(back*.016f);
            if(t>0){
                if(lastPhase<.13f&&t>=.13f)Cue("Latch");
                if(lastPhase<.39f&&t>=.39f)Cue("Fabric");
                if(lastPhase<.685f&&t>=.685f)Cue("Seat");
                if(lastPhase<.805f&&t>=.805f)Cue("Rack");
            }
            lastPhase=t;
            Magazine(t>.455f?(npc?Capacity:Mathf.Min(Capacity,count+reserve)):count,t);
            kick=Mathf.Max(0,kick-dt);
        }
        internal void Advance(float dt,bool show,bool fire,bool ads,float gait)
        {
            draw=Mathf.MoveTowards(draw,show?1:0,dt*4.3f);
            root.gameObject.SetActive(draw>0);
            if(draw==0){Hide();return;}
            owner.Equipment.PrepareShot(0,true);
            if(!drawn){Cue("Draw");drawn=true;}
            if(reload>0){
                reload+=dt/1.86f;
                if(reload>=1){int n=Mathf.Min(reserve,Capacity-ammo);ammo+=n;reserve-=n;reload=0;}
            }
            aim=Mathf.MoveTowards(aim,ads&&reload==0&&show?1:0,dt*5);
            var t=reload;
            float lift=Raise(t),snap=Kick;
            var pos=Vector3.Lerp(new Vector3(.058f,-.137f,.387f),new Vector3(0,-.089f,.36f),aim);
            pos+=new Vector3(.004f*Mathf.Sin(gait),.002f*Mathf.Cos(gait),0)*(1-aim);
            pos+=new Vector3(.045f,.087f,-.064f)*lift;
            pos+=new Vector3(.06f,-.35f,-.12f)*(1-draw)+new Vector3(0,.018f,-.034f)*snap;
            root.localPosition=pos/rigScale;
            root.localRotation=Quaternion.Euler(-6*(1-aim)-snap*19-lift*23-28*(1-draw),-lift*29-3*(1-aim),lift*28+snap*4);
            if(show&&fire&&draw>=.99f&&t==0&&kick<=0){
                if(ammo==0)Reload();
                else{
                    var cam=owner.view.transform;
                    var end=cam.position+cam.forward*80;
                    if(Physics.Raycast(cam.position,cam.forward,out var h,80,owner.interactionMask,QueryTriggerInteraction.Ignore))end=h.point;
                    var shot=Fire((end-Muzzle).normalized,null);
                    if(Physics.Linecast(cam.position,Muzzle,out var wall,owner.interactionMask,QueryTriggerInteraction.Ignore))shot.Obstructed(wall);
                    ammo--;
                }
            }
            Animate(dt,ammo,t);
        }
        float Kick=>Mathf.Sin(Mathf.PI*Mathf.Clamp01(kick/.19f));
        internal ValleyToyCar Fire(Vector3 direction,ValleyCharacterDemo shooter)
        {
            var shot=owner.Equipment.SpawnMarble(0,Muzzle,direction*74,.004f,1,shooter!=null);
            shot.MatchOwner=shooter;
            shot.GetComponent<MeshFilter>().sharedMesh=pellet;
            shot.GetComponent<MeshRenderer>().sharedMaterial=Finish("BB");
            foreach(Transform child in shot.transform)child.gameObject.SetActive(false);
            shot.transform.localScale=Vector3.one;
            kick=.19f;shots++;Cue("Vent");gas.Emit(11);
            return shot;
        }
        internal void Patrol(float dt,Vector3 anchor,Quaternion turn,float t,int count)
        {
            draw=1;root.gameObject.SetActive(true);
            root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-18*Kick-24*Raise(t),-24*Raise(t),29*Raise(t)));
            Animate(dt,count,t);
        }
        internal ValleyHandContact Contact(bool support,bool riding)
        {
            float side=(riding?-1:1)*(support?-1:1);
            var target=root.TransformPoint(side*(support?.021f:.019f),support?-.012f:0,support?.005f:-.015f);
            float t=lastPhase;
            float hold=Ease(t,.01f,.145f)*(1-Ease(t,.73f,.80f));
            float rack=Ease(t,.73f,.82f)*(1-Ease(t,.89f,1));
            if(support){
                target=Vector3.Lerp(target,mag.TransformPoint(side*.023f,-.033f,0),hold);
                target=Vector3.Lerp(target,slide.TransformPoint(side*.025f,.077f,-.027f),rack);
            }
            var rot=Quaternion.LookRotation(root.forward-root.up*.14f,-root.right*side);
            if(support&&hold>0&&!npc){
                var camera=owner.view.transform;
                var held=mag.position-camera.right*.021f-camera.up*.035f;
                target=Vector3.Lerp(target,held,hold);
                rot=Quaternion.Slerp(rot,Quaternion.LookRotation(camera.forward+camera.up*.35f,camera.right),hold);
            }
            return new ValleyHandContact(target,rot,1,true);
        }
        readonly Vector3[] pads=new Vector3[5];
        internal Vector3[] Pads(bool support,bool riding)
        {
            if(support&&lastPhase>0){
                if(lastPhase>.21f&&lastPhase<.72f){
                    var eye=owner.view.transform;
                    for(int i=0;i<4;i++)pads[i]=mag.position+eye.forward*.012f+eye.right*.007f-eye.up*(.01f+i*.013f);
                    pads[4]=mag.position-eye.forward*.015f-eye.up*.029f;
                    return pads;
                }
                return null;
            }
            float side=(riding?-1:1)*(support?-1:1);
            for(int i=0;i<4;i++)pads[i]=root.TransformPoint(-side*.012f,.013f-.017f*i,i==0&&!support?.037f:.021f-i*.003f);
            pads[4]=root.TransformPoint(-side*.021f,.016f,.007f);
            return pads;
        }
    }
}
