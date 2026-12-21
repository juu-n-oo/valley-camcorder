using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ValleyCamcorder
{
    // A nonfunctional game prop. The controls drive animation and gameplay state.
    public sealed class ValleyFlagCase : MonoBehaviour
    {
        internal enum Stage { Holstered, Equipping, IdleAimed, ADS, Fire, Reload, Unequip }

        [SerializeField, Min(.1f)] float flightSpeed=19;
        [SerializeField, Min(0)] float boostTime=.32f;
        [SerializeField, Min(.02f)] float fuse=.85f;
        [SerializeField, Min(.1f)] float radius=6;
        [SerializeField, Min(0)] float damage=85;
        [SerializeField, Min(0)] float knockback=11;

        ValleyPlayer player;
        Camera view;
        Transform prop,lid,payload,button,grip,connector;
        LineRenderer lanyard;
        float rigScale;
        Material blue,red,white,dark,light;
        AudioSource audioSource;
        AudioClip[] open,close;
        AudioClip switchClick,readyTone,launchWhoosh;
        readonly List<GameObject> projectiles=new();
        MeshFilter[] parts;
        float time,kick,draw,aim,nextScuff;
        float lastStride,carryAmount,lowerPhase;
        bool fine,loaded=true,show,ignition;
        int reserve=4,shots;
        internal Stage State {get;private set;}
        internal bool Visible=>prop.gameObject.activeSelf;
        internal bool Busy=>State is Stage.Equipping or Stage.Fire or Stage.Reload or Stage.Unequip;
        internal bool Holstered=>State==Stage.Holstered;
        internal int Ammo=>loaded?1:0;
        internal int Reserve=>reserve;
        internal int Shots=>shots;
        internal float Aim=>aim;
        internal float Draw=>draw;
        internal Vector3 Muzzle=>prop.TransformPoint(new(0,0,.52f));
        internal Transform Root=>prop;
        // Local grip axes follow the imported 23 degree handle even during the draw.
        readonly Vector3[] gripPads=new Vector3[5];
        internal Vector3[] GripPads(){
            gripPads[0]=grip.TransformPoint(.026f,.032f,.046f);
            gripPads[1]=grip.TransformPoint(.045f,.011f,.014f);
            gripPads[2]=grip.TransformPoint(.045f,-.012f,.008f);
            gripPads[3]=grip.TransformPoint(.045f,-.035f,.002f);
            gripPads[4]=grip.TransformPoint(-.006f,.026f,-.059f);
            return gripPads;
        }
        internal ValleyHandContact Right=>new(grip.position+grip.right*.047f,
            Quaternion.LookRotation(prop.forward-prop.up*.3f,-prop.right),1,true);
        internal ValleyHandContact Left
        {
            get
            {
                var target=button.position+prop.up*.043f-prop.forward*.027f;
                // Follow the Blender settle curve even when the lid renderer is hidden.
                float Phase(float start,float end)=>ValleyGait.CarryLowering(Mathf.InverseLerp(start,end,time));
                var cover=lid.position-prop.right*.11f;
                var low=view.transform.TransformPoint(new(-.28f,-.48f,.22f));
                var plug=connector.position-prop.right*.035f;
                if(State==Stage.Equipping)
                {
                    var path=Vector3.Lerp(cover,low,Phase(.74f,.95f));
                    path=Vector3.Lerp(path,plug,Phase(.95f,1.36f));
                    target=Vector3.Lerp(path,target,Phase(1.54f,1.77f));
                }
                if(State==Stage.Reload){
                    var path=Vector3.Lerp(target,low,Phase(0,.35f));
                    path=Vector3.Lerp(path,payload.position-prop.right*.06f,Phase(.48f,.82f));
                    path=Vector3.Lerp(path,plug,Phase(1.32f,1.60f));
                    target=Vector3.Lerp(path,target,Phase(1.68f,1.94f));
                }
                if(State==Stage.Unequip)
                    target=Vector3.Lerp(target,cover,Phase(0,.33f)*(1-Phase(.76f,1.02f)));
                return new(target,Quaternion.LookRotation(prop.forward+prop.right*.15f,prop.up),1,true,
                    (State is Stage.IdleAimed or Stage.ADS or Stage.Fire)?button.position+prop.up*(State==Stage.Fire?.012f:.025f):null);
            }
        }

        internal static ValleyFlagCase Create(ValleyPlayer player,Camera view,Transform rig)
        {
            var node=new GameObject("Flag case equipment");
            node.transform.SetParent(player.transform,false);
            var item=node.AddComponent<ValleyFlagCase>();
            item.Initialize(player,view,rig);
            return item;
        }

        static Material Surface(Color color,float smooth)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material=new Material(shader){color=color};
            material.SetFloat("_Smoothness",smooth);
            material.SetFloat("_Glossiness",smooth);
            return material;
        }

        void Initialize(ValleyPlayer owner,Camera camera,Transform rig)
        {
            player=owner; view=camera;
            parts=Resources.Load<GameObject>("FlagCase/FlagCase").GetComponentsInChildren<MeshFilter>();
            blue=Surface(new Color(.038f,.084f,.42f),.32f);
            red=Surface(new Color(.73f,.075f,.10f),.35f);
            white=Surface(new Color(.92f,.91f,.84f),.27f);
            dark=Surface(new Color(.10f,.13f,.22f),.24f);
            light=Surface(new Color(.92f,.44f,.065f),.39f);
            var grain=new Texture2D(128,128,TextureFormat.RGBA32,true,true){name="Fine molded plastic grain"};
            var pixels=new Color32[128*128];
            var noise=new System.Random(92);
            for(int i=0;i<pixels.Length;i++)
            {
                byte x=(byte)noise.Next(120,137),y=(byte)noise.Next(120,137);
                pixels[i]=new Color32(x,y,255,x);
            }
            grain.SetPixels32(pixels);grain.Apply(true,true);
            blue.SetTexture("_BumpMap",grain);
            blue.SetTextureScale("_BumpMap",new Vector2(3,3));
            blue.SetFloat("_BumpScale",.38f);
            blue.EnableKeyword("_NORMALMAP");

            prop=new GameObject("Flag case prop").transform;
            prop.SetParent(rig,false);
            rigScale=rig.localScale.x;
            prop.localScale=Vector3.one*(.79f/rigScale);
            Part("Case",prop,Vector3.zero,blue);
            lid=Part("Lid",prop,new(0,0,.50f),blue);
            grip=Part("Grip",prop,new(.021f,-.163f,-.035f),blue,Quaternion.Euler(0,0,23));
            Part("GripPlate",prop,new(0,-.102f,-.035f),blue);
            Part("GripRim",grip,new(0,-.078f,0),dark);
            ApplySticker();

            Part("Console",prop,new(0,.12f,-.17f),red);
            Part("Lamp",prop,new(0,.156f,-.14f),light);
            button=Part("Console",prop,new(0,.15f,-.21f),dark);
            button.localScale=new(.43f,.21f,.19f);
            connector=Part("Lamp",prop,new(-.08f,.025f,-.055f),red);
            payload=MakePayload(prop);
            var tetherNode=new GameObject("Decorative lanyard");
            tetherNode.transform.SetParent(connector,false);
            lanyard=tetherNode.AddComponent<LineRenderer>();
            lanyard.useWorldSpace=false;
            lanyard.positionCount=12;lanyard.widthMultiplier=.007f;
            lanyard.numCornerVertices=3;lanyard.numCapVertices=3;
            lanyard.sharedMaterial=white;
            audioSource=gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake=false;
            open=Clips("open",5);close=Clips("close",5);
            switchClick=Sound("Toy switch",.08f,420,.62f);
            readyTone=Sound("Ready chime",.18f,740,.08f);
            launchWhoosh=Sound("Rocket whoosh",.48f,93,.77f);
            prop.gameObject.SetActive(false);
        }

        void ApplySticker()
        {
            var sticker=new GameObject("Taegeukgi sticker (left face)");
            sticker.transform.SetParent(prop,false);
            sticker.transform.localPosition=new Vector3(-.114f,0,.09f);
            const float halfWidth=.062f, halfLength=.254f;
            // The top of the printed label faces the lid when the case is upright.
            var mesh=new Mesh{name="Flag case left sticker"};
            mesh.vertices=new Vector3[]{
                new(0,-halfWidth,-halfLength),new(0,halfWidth,-halfLength),
                new(0,-halfWidth,halfLength),new(0,halfWidth,halfLength)};
            mesh.uv=new Vector2[]{new(0,0),new(1,0),new(0,1),new(1,1)};
            mesh.triangles=new[]{0,2,1,2,3,1};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            sticker.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=Surface(Color.white,.25f);
            material.mainTexture=Resources.Load<Texture2D>("FlagCase/Sticker");
            var renderer=sticker.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static AudioClip Sound(string name,float duration,float frequency,float roughness)
        {
            const int rate=24000;
            var samples=new float[Mathf.CeilToInt(rate*duration)];
            var random=new System.Random(name.Length);
            float smoothNoise=0,phase=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)samples.Length;
                smoothNoise=Mathf.Lerp(smoothNoise,(float)random.NextDouble()*2-1,.26f);
                phase+=frequency*Mathf.Lerp(1.2f,.48f,t)*2*Mathf.PI/rate;
                float envelope=Mathf.Min(1,t*35)*Mathf.Pow(1-t,2);
                samples[i]=Mathf.Lerp(Mathf.Sin(phase),smoothNoise,roughness)*envelope*.58f;
            }
            var sound=AudioClip.Create(name,samples.Length,1,rate,false);
            sound.SetData(samples,0);
            return sound;
        }

        internal void ClearProjectiles()
        {
            foreach(var active in projectiles)if(active){active.SetActive(false);Destroy(active);}
            projectiles.Clear();
        }

        static AudioClip[] Clips(string name,int count)
            =>Enumerable.Range(1,count).Select(i=>Resources.Load<AudioClip>("FlagCase/Audio/"+name+i)).Where(a=>a).ToArray();

        void Cue(string name)
        {
            var clip=Resources.Load<AudioClip>("FlagCase/Audio/"+name);
            if(clip)audioSource.PlayOneShot(clip,.68f);
        }

        void Cue(AudioClip[] variants)
        {
            if(variants.Length>0)audioSource.PlayOneShot(variants[Random.Range(0,variants.Length)],.68f);
        }

        Transform Part(string name,Transform parent,Vector3 position,Material material,Quaternion? rotation=null)
        {
            var part=parts.First(p=>p.name==name);
            var node=new GameObject(name).transform;
            node.SetParent(parent,false);
            node.SetLocalPositionAndRotation(position,rotation??Quaternion.identity);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            return node;
        }

        Transform MakePayload(Transform parent)
        {
            var root=new GameObject("Fictional rocket").transform;
            root.SetParent(parent,false);
            Part("Capsule",root,Vector3.zero,white,Quaternion.Euler(90,0,0));
            Part("Nose",root,new(0,0,.20f),red,Quaternion.Euler(90,0,0));
            return root;
        }

        void Enter(Stage next){State=next;time=0;}
        internal void Reload()
        {
            if(!loaded&&reserve>0&&State is Stage.IdleAimed or Stage.ADS)
            {
                fine=false;
                Enter(Stage.Reload);
            }
        }

        internal void HideImmediately()
        {
            fine=false;ignition=false;draw=aim=0;
            Enter(Stage.Holstered);
            prop.gameObject.SetActive(false);
        }

        internal void Replenish()=>reserve=Mathf.Min(12,reserve+3);

        internal void Advance(float dt,bool wanted,bool fire,bool fineAim,float stride)
        {
            show=wanted;
            if(show&&State==Stage.Holstered){Enter(Stage.Equipping);Cue("draw");}
            if(!show&&State is not (Stage.Holstered or Stage.Unequip)){Enter(Stage.Unequip);fine=false;}
            var previous=time;
            time+=dt;
            bool Cross(float mark)=>previous<mark&&time>=mark;
            switch(State)
            {
                case Stage.Equipping:
                    if(Cross(.36f))Cue(open);
                    if(Cross(1.50f)){ignition=true;audioSource.PlayOneShot(switchClick,.55f);audioSource.PlayOneShot(readyTone,.38f);}
                    if(time>=1.78f)Enter(Stage.IdleAimed);
                    break;
                case Stage.IdleAimed:
                case Stage.ADS:
                    if(fineAim){fine=!fine;Enter(fine?Stage.ADS:Stage.IdleAimed);}
                    if(fire)
                    {
                        if(loaded&&ignition)Enter(Stage.Fire);
                        else player.sound.Cue("empty");
                    }
                    break;
                case Stage.Fire:
                    if(Cross(.09f))Fire();
                    if(time>=.45f)Enter(fine?Stage.ADS:Stage.IdleAimed);
                    break;
                case Stage.Reload:
                    if(Cross(.46f)||Cross(1.62f))audioSource.PlayOneShot(switchClick,.48f);
                    if(Cross(1.26f))player.sound.Cue("slide");
                    if(Cross(1.62f)){loaded=true;reserve--;}
                    if(time>=1.95f)Enter(Stage.IdleAimed);
                    break;
                case Stage.Unequip:
                    if(Cross(.23f))ignition=false;
                    if(Cross(.59f))Cue(close);
                    if(Cross(.83f))Cue("stow");
                    if(time>=1.12f)HideImmediately();
                    break;
            }
            if(Visible&&player.Prone&&Time.time>=nextScuff&&Mathf.Abs(stride-lastStride)>.035f)
            {
                nextScuff=Time.time+3.1f;
                Cue("scuff");
            }
            draw=Mathf.MoveTowards(draw,State==Stage.Holstered?0:State==Stage.Unequip&&time>.82f?0:1,dt*5);
            aim=Mathf.MoveTowards(aim,fine&&show?1:0,dt*5);
            kick=Mathf.MoveTowards(kick,0,dt*3.5f);
            float travel=Mathf.Clamp01(player.LauncherTravelSpeed/1.65f);
            lowerPhase=Mathf.MoveTowards(lowerPhase,player.Prone?1:0,dt/.32f);
            carryAmount=Mathf.MoveTowards(carryAmount,wanted?travel:0,dt*4.8f);
            lastStride=stride;
            Render(stride);
            if(kick>.01f)view.transform.localRotation*=Quaternion.Euler(-kick*3.5f,
                Mathf.Sin(kick*26)*kick*.69f,Mathf.Sin(kick*31)*kick*1.7f);
        }

        void Render(float stride)
        {
            prop.gameObject.SetActive(State!=Stage.Holstered);
            var hold=State==Stage.Reload?Mathf.Sin(Mathf.PI*Mathf.Clamp01(time/1.95f)):0;
            var dip=State==Stage.Reload?Mathf.Sin(time*4.8f)*hold:0;
            float phase=stride/(2*Mathf.PI);
            float lower=ValleyGait.CarryLowering(lowerPhase);
            float weight=carryAmount*draw*(1-aim)*(1-hold)*Mathf.Lerp(1,.32f,lower);
            var walk=Vector3.Lerp(ValleyGait.At(0,phase),ValleyGait.At(1,phase),
                Mathf.InverseLerp(2,5,player.LauncherTravelSpeed));
            walk=Vector3.Lerp(walk,ValleyGait.At(2,phase),lower);
            var bob=new Vector3(walk.y*.008f,walk.z*.009f,walk.x*.005f);
            prop.localPosition=(new Vector3(.195f,-.18f-(1-draw)*.60f,.46f-kick*.075f)+bob*weight)/rigScale;
            prop.localRotation=Quaternion.Euler(14*dip-kick*11,4*(1-aim),-8*hold)*Quaternion.Euler(ValleyGait.Carry(phase)*weight);
            var opening=State==Stage.Equipping?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.37f,.84f,time)):1;
            var closing=State==Stage.Unequip?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.78f,time)):0;
            var lift=State==Stage.Unequip?1-closing:opening;
            lid.gameObject.SetActive(lift<.995f);
            lid.localPosition=new(-.24f*lift,-.45f*lift,.50f+.20f*Mathf.Sin(lift*Mathf.PI));
            lid.localRotation=Quaternion.Euler(36*lift,0,14*Mathf.Sin(lift*Mathf.PI));
            float plugTravel=ignition?1:0;
            if(State==Stage.Equipping)plugTravel=ValleyGait.CarryLowering(Mathf.InverseLerp(1.36f,1.50f,time));
            if(State==Stage.Unequip&&ignition)plugTravel=1-ValleyGait.CarryLowering(Mathf.InverseLerp(.08f,.23f,time));
            connector.localPosition=Vector3.Lerp(new(-.085f,.048f+.009f*Mathf.Sin(Time.time*10),-.066f),
                new(0,.154f,-.073f),plugTravel);
            var tether=prop.TransformPoint(new(-.048f,.129f,-.163f));
            var end=connector.InverseTransformPoint(tether);
            for(int i=0;i<lanyard.positionCount;i++)
            {
                float t=i/(float)(lanyard.positionCount-1);
                lanyard.SetPosition(i,Vector3.Lerp(Vector3.zero,end,t)+
                    new Vector3(-.027f,-.048f,.014f*Mathf.Sin(Time.time*7))*Mathf.Sin(t*Mathf.PI));
            }
            var gold=new Color(.92f,.44f,.065f);
            light.color=gold*(ignition?1:.51f);
            light.EnableKeyword("_EMISSION");
            light.SetColor("_EmissionColor",ignition?gold*1.4f:Color.black);
            button.localPosition=new(0,.150f-(State==Stage.Fire?.006f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(time/.19f)):0),-.21f);
            var inserted=State==Stage.Reload&&time>=.48f&&time<1.62f;
            payload.gameObject.SetActive((loaded&&!lid.gameObject.activeSelf)||inserted);
            var travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1.62f,time));
            payload.localPosition=inserted?Vector3.Lerp(new(-.23f,-.32f,.66f),new(0,0,.23f),travel):new(0,0,.23f);
        }

        void Fire()
        {
            loaded=false;shots++;kick=1;
            audioSource.PlayOneShot(switchClick,.46f);
            audioSource.PlayOneShot(launchWhoosh,.95f);
            var model=MakePayload(null);
            model.position=Muzzle;
            model.rotation=view.transform.rotation;
            projectiles.RemoveAll(item=>!item);
            projectiles.Add(model.gameObject);
            var rocket=model.gameObject.AddComponent<Projectile_RocketFlagCase>();
            rocket.Launch(player,view.transform.forward*flightSpeed,boostTime,fuse,radius,damage,knockback);
        }
    }
}
