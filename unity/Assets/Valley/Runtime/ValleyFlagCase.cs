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
        internal const float StandardDelay=.85f,StandardRadius=6;
        [SerializeField, Min(.02f)] float fuse=StandardDelay;
        [SerializeField, Min(.1f)] float radius=StandardRadius;
        internal float BlastRadius=>radius;
        internal float ImpactDelay=>fuse;
        [SerializeField, Min(0)] float damage=85;
        [SerializeField, Min(0)] float knockback=11;

        ValleyPlayer player;
        Camera view;
        Transform prop,lid,payload,button,grip,connector;
        LineRenderer lanyard;
        float rigScale;
        Material blue,red,white,dark,light,steel;
        readonly Transform[] clips=new Transform[2], scraps=new Transform[2], jaws=new Transform[2];
        readonly bool[] spent=new bool[2];
        const float ReloadTime=3.65f;
        float Phase(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
        float Transfer=>State==Stage.Reload?Phase(.64f,1.10f)*(1-Phase(2.21f,2.59f)):0;
        internal int InsertSounds;
        internal bool Feeding=>Transfer>.96f;
        static AudioClip loadSeat;
        Vector3 Staged=>new(-.094f,-.186f,.791f);
        Vector3 ClipPoint(int i)=>clips[i].TransformPoint(-.018f,0,0);
        ValleyCharacterDemo carrier;
        Vector3 destination;
        internal bool Servicing=>State==Stage.Reload||(!loaded&&reserve>0&&State is Stage.IdleAimed or Stage.ADS);
        float ClipView=>State==Stage.Reload?Phase(0,.21f)*(1-Phase(.70f,1.26f))+Phase(2.23f,2.72f)*(1-Phase(3.34f,ReloadTime)):0;
        AudioSource audioSource,plugVoice;
        bool Audible=>!carrier||!view||(view.transform.position-transform.position).sqrMagnitude<=165*165;
        float ClipLevel(AudioClip clip,int layer){
            if(carrier||!player||!player.sound)return 1;
            return player.sound.Touch.Register(layer,clip,clip.name);
        }
        void PlayClip(AudioClip clip,float gain,int layer=0){
            if(!clip||!Audible)return;
            float level=ClipLevel(clip,layer);
            if(level>0)audioSource.PlayOneShot(clip,gain*level);
        }
        internal int PlugSounds;
        // The final detent in the recorded connector movement peaks 536 ms into the clip.
        const float PlugLocked=1.50f,PlugStart=PlugLocked-.536f;
        static AudioClip[] open,close,releaseJaw,gripJaw;
        int lastRelease=-1,lastGrip=-1;
        internal int ReleasedSounds,GrippedSounds;
        void JawSound(AudioClip[] clips,ref int last,ref int count){
            if(clips.Length==0)return;
            int pick=Random.Range(0,clips.Length-(last>=0&&clips.Length>1?1:0));
            if(pick>=last&&last>=0&&clips.Length>1)pick++;
            PlayClip(clips[pick],.56f,4);
            last=pick;count++;
        }
        static AudioClip switchClick,readyTone,launchWhoosh,fireSwitch;
        internal int FireClicks;
        static Texture2D grain,stickerTexture;
        static readonly System.Collections.Generic.Dictionary<string,AudioClip> cues=new();
        readonly List<GameObject> projectiles=new();
        static MeshFilter[] parts;
        float time,kick,draw,aim,nextScuff,cradle;
        internal float Cradle=>cradle;
        bool viewPose;
        float lastStride,carryAmount,lowerPhase;
        bool fine,loaded=true,show,ignition;
        int reserve=4,shots;
        internal Stage State {get;private set;}
        internal bool Visible=>prop.gameObject.activeSelf;
        internal bool Busy=>State is Stage.Equipping or Stage.Fire or Stage.Reload or Stage.Unequip;
        internal bool Holstered=>State==Stage.Holstered;
        internal int Ammo=>loaded?1:0;
        internal void ReviewLoad(bool full)=>loaded=full;
        internal int Reserve=>reserve;
        internal int Shots=>shots;
        internal float Aim=>aim;
        internal float Draw=>draw;
        internal Vector3 Muzzle=>prop.TransformPoint(new(0,0,.52f));
        internal Transform Root=>prop;
        // Local grip axes follow the imported 23 degree handle even during the draw.
        readonly Vector3[] gripPads=new Vector3[5];
        internal Vector3[] GripPads(){
            if(viewPose){
                // Preprojected to the 33 mm cylinder plus 0.4 mm clearance.
                gripPads[0]=grip.TransformPoint(-0.017334f,0.03350f,0.028550f);
                gripPads[1]=grip.TransformPoint(-0.029874f,0.01100f,0.014937f);
                gripPads[2]=grip.TransformPoint(-0.030242f,-0.01200f,0.014176f);
                gripPads[3]=grip.TransformPoint(-0.022130f,-0.03500f,0.025016f);
                gripPads[4]=grip.TransformPoint(-0.007245f,0.02600f,-0.032605f);
            }else{
                gripPads[0]=grip.TransformPoint(-.017f,.0335f,.028f);
                gripPads[1]=grip.TransformPoint(-.032f,.011f,.016f);
                gripPads[2]=grip.TransformPoint(-.032f,-.012f,.015f);
                gripPads[3]=grip.TransformPoint(-.023f,-.035f,.026f);
                gripPads[4]=grip.TransformPoint(-.008f,.026f,-.036f);
            }
            return gripPads;
        }
        internal ValleyHandContact Right=>new(grip.position+grip.right*(carrier?.019f:viewPose?.029f:.038f),
            Quaternion.LookRotation(prop.forward-prop.up*.3f,-prop.right),1,true);
        readonly Vector3[] feedPads=new Vector3[5];
        internal Vector3[] FeedPads(){
            if(cradle>.98f){
                for(int i=0;i<4;i++)feedPads[i]=prop.TransformPoint(i==0?.081f:.088f,i==0?-.061f:-.057f,.158f-i*.027f);
                feedPads[4]=prop.TransformPoint(-.087f,-.021f,.126f);
                return feedPads;
            }
            if(viewPose&&(State is Stage.IdleAimed or Stage.ADS or Stage.Fire)){
                // The index moves with the pushbutton. Rest the other digits
                // along the near moulding instead of hanging below the palm.
                float press=(.125f-button.localPosition.y)/.006f;
                feedPads[0]=button.TransformPoint(0,.006f,0);
                feedPads[1]=prop.TransformPoint(-.037f,.105f-.002f*press,-.138f);
                feedPads[2]=prop.TransformPoint(-.037f,.103f-.001f*press,-.117f);
                // Let the shorter little finger stop on the rounded upper lip.
                feedPads[3]=prop.TransformPoint(-.0365f,.109f,-.099f);
                feedPads[4]=prop.TransformPoint(-.037f,.091f,-.188f);
                return feedPads;
            }
            if(!Feeding)return null;
            var center=Left.Point;
            for(int i=0;i<4;i++)feedPads[i]=center+payload.rotation*new Vector3(.044f,-.026f,.022f-.014f*i);
            feedPads[4]=center+payload.rotation*new Vector3(.022f,.029f,.01f);
            return feedPads;
        }
        internal ValleyHandContact Left
        {
            get
            {
                var target=button.position+prop.up*.034f-prop.forward*.030f-prop.right*.077f;
                // Keep the wrist behind the eyepiece strut. Approach the switch
                // obliquely from below, with the thumb on the near side.
                float present=viewPose?State switch{
                    Stage.Equipping=>Phase(1.54f,1.77f),
                    Stage.Reload=>1-Phase(0,.21f)+Phase(3.31f,ReloadTime),
                    Stage.Unequip=>1-Phase(0,.33f),
                    _=>1
                }:0;
                // Move the heel off the rear post, carrying the end of the
                // metacarpal row forward without moving the sight or button.
                if(viewPose)target=button.position+prop.up*.0085f-prop.forward*.042f-prop.right*.0565f;
                // Follow the Blender settle curve even when the lid renderer is hidden.
                float Phase(float start,float end)=>ValleyGait.CarryLowering(Mathf.InverseLerp(start,end,time));
                var cover=lid.position-prop.right*.11f;
                var low=prop.TransformPoint(-.29f,-.33f,.17f);
                var plug=connector.position-prop.right*.035f;
                if(State==Stage.Equipping)
                {
                    var path=Vector3.Lerp(cover,low,Phase(.74f,.95f));
                    path=Vector3.Lerp(path,plug,Phase(.95f,1.36f));
                    target=Vector3.Lerp(path,target,Phase(1.54f,1.77f));
                }
                if(State==Stage.Reload){
                    // Slide down the near edge before reaching across for the clips.
                    if(carrier)target-=prop.forward*.118f+prop.up*.044f;
                    var path=Vector3.Lerp(target,ClipPoint(0),Phase(0,.21f));
                    path=Vector3.Lerp(path,ClipPoint(1),Phase(.36f,.56f));
                    // The left palm rides the exposed tube. Slide the grip to the nose as the tail enters.
                    var carry=payload.TransformPoint(-.043f,-.023f,-.327f);
                    var guide=prop.TransformPoint(-.052f,-.03f,.531f);
                    var contact=Vector3.Lerp(carry,guide,Phase(1.70f,1.89f));
                    path=Vector3.Lerp(path,contact,Transfer);
                    path-=prop.up*(.088f*Mathf.Sin(Transfer*Mathf.PI));
                    path=Vector3.Lerp(path,ClipPoint(0),Phase(2.29f,2.70f));
                    path=Vector3.Lerp(path,ClipPoint(1),Phase(2.91f,3.12f));
                    target=Vector3.Lerp(path,target,Phase(3.31f,ReloadTime));
                }
                if(State==Stage.Unequip)
                    target=Vector3.Lerp(target,cover,Phase(0,.33f)*(1-Phase(.76f,1.02f)));
                var angle=Quaternion.Slerp(Quaternion.LookRotation(prop.forward*.65f+prop.right,-prop.up),Quaternion.LookRotation(payload.forward,payload.right),Transfer);
                if(present>0){
                    var press=Quaternion.LookRotation(prop.right+prop.forward*.81f+prop.up*.33f,-prop.up-prop.forward*.16f);
                    angle=Quaternion.Slerp(angle,press,present);
                }
                if(cradle>0){
                    float w=Mathf.SmoothStep(0,1,cradle);
                    // Centre the supporting palm under the rail so the index can wrap its far edge.
                    var under=prop.TransformPoint(-.012f,-.087f,.113f);
                    var path=Vector3.Lerp(target,under,w)-prop.right*(.073f*Mathf.Sin(w*Mathf.PI));
                    return new(path,Quaternion.Slerp(angle,Quaternion.LookRotation(prop.forward*.64f+prop.right,prop.up),w),1,true);
                }
                return new(target,angle,1,true,
                    (State is Stage.IdleAimed or Stage.ADS or Stage.Fire)?button.TransformPoint(0,.006f,0):null);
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

        internal static ValleyFlagCase Issue(ValleyPlayer owner,ValleyCharacterDemo npc)
        {
            var mount=new GameObject("Patrol shoulder").transform;
            // Construct off the live hierarchy to avoid propagating every new part.
            var item=mount.gameObject.AddComponent<ValleyFlagCase>();
            item.carrier=npc;
            item.Initialize(owner,owner.view,mount);
            mount.SetParent(npc.transform,false);
            ValleyAudio.Space(item.audioSource,165,true);
            ValleyAudio.Space(item.plugVoice,45);
            return item;
        }

        internal void PatrolStep(float dt,Vector3 shoulder,Quaternion facing,Vector3 target,bool trigger)
        {
            transform.SetPositionAndRotation(shoulder,facing);
            destination=target;
            if(!loaded)Reload();
            Advance(dt,true,trigger&&loaded,false,0);
        }

        // Shell finishes are immutable after assembly. Lamps have per-case state.
        static readonly System.Collections.Generic.Dictionary<(Color,float),Material> finishes=new();
        static MeshFilter[] fittings;
        static Mesh stickerMesh;
        static AudioClip plugSeat;
        static Material Surface(Color color,float smooth,bool unique=false)
        {
            if(!unique&&finishes.TryGetValue((color,smooth),out var cached)&&cached)return cached;
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material=new Material(shader){color=color};
            if(!unique)finishes[(color,smooth)]=material;
            material.SetFloat("_Smoothness",smooth);
            material.SetFloat("_Glossiness",smooth);
            return material;
        }

        void Initialize(ValleyPlayer owner,Camera camera,Transform rig)
        {
            player=owner; view=camera;
            if(parts==null||!parts[0])parts=Resources.Load<GameObject>("FlagCase/FlagCase").GetComponentsInChildren<MeshFilter>();
            blue=Surface(new Color(.22f,.28f,.65f),.32f);
            red=Surface(new Color(.81f,.19f,.244f),.35f);
            white=Surface(new Color(.92f,.91f,.84f),.27f);
            dark=Surface(new Color(.10f,.13f,.22f),.24f);
            light=Surface(new Color(.92f,.44f,.065f),.39f,true);
            if(!grain){
                grain=new Texture2D(128,128,TextureFormat.RGBA32,true,true){name="Fine molded plastic grain"};
                var pixels=new Color32[128*128];
                var noise=new System.Random(92);
                for(int i=0;i<pixels.Length;i++)
                {
                    byte x=(byte)noise.Next(120,137),y=(byte)noise.Next(120,137);
                    pixels[i]=new Color32(x,y,255,x);
                }
                grain.SetPixels32(pixels);grain.Apply(true,true);
            }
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
            Part("Lip",lid,new(0,0,-.112f),blue);
            grip=Part("Grip",prop,new(.029f,-.154f,-.032f),Surface(new Color(.025f,.06f,.37f),.47f),Quaternion.Euler(0,0,23));
            Part("GripPlate",prop,new(0,-.082f,-.032f),blue);
            Part("GripRim",grip,new(0,-.076f,0),dark);
            ApplySticker();
            steel=Surface(new Color(.63f,.64f,.67f),.56f);
            steel.SetFloat("_Metallic",.63f);
            Part("Console",prop,new(0,.095f,-.10f),red);
            Part("Socket",prop,new(0,.117f,-.033f),dark);
            Part("Lamp",prop,new(0,.115f,-.075f),light);
            Part("Bezel",prop,new(0,.116f,-.122f),dark);
            button=Part("Button",prop,new(0,.125f,-.122f),Surface(new Color(1,.045f,.055f),.48f));
            connector=Part("Plug",prop,Vector3.zero,red);
            Part("Pin",connector,new(0,-.024f,0),steel);
            for(int i=0;i<2;i++){
                Part("Loop"+i,prop,Vector3.zero,i==0?red:dark);
                Part("Tape",prop,new(-.092f,.016f,.035f-i*.249f),white);
                float y=.025f-i*.054f;
                var c=clips[i]=Part("Hinge",prop,new(-.116f,y,-.451f),steel,Quaternion.Euler(0,0,90));
                Part("Sleeve",c,new(0,0,.026f),dark,Quaternion.Euler(90,0,0));
                Part("Jaw",c,Vector3.zero,steel,Quaternion.Euler(0,0,90));
                jaws[i]=Part("Jaw",c,Vector3.zero,steel);
                scraps[i]=Part("Remnant",prop,new(-.143f,y+.007f,-.476f),steel);
            }
            LineCase();
            if(fittings==null||!fittings[0])fittings=Resources.Load<GameObject>("FlagCase/Fittings").GetComponentsInChildren<MeshFilter>();
            foreach(var part in fittings){
                if(part.name=="BB")continue;
                var fitting=new GameObject(part.name).transform;
                fitting.SetParent(prop,false);
                fitting.gameObject.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                fitting.gameObject.AddComponent<MeshRenderer>().sharedMaterial=part.name=="Pins"?steel:part.name=="Blue"?blue:dark;
            }
            payload=MakePayload(prop);
            var tetherNode=new GameObject("Decorative lanyard");
            tetherNode.transform.SetParent(connector,false);
            lanyard=tetherNode.AddComponent<LineRenderer>();
            lanyard.useWorldSpace=false;
            lanyard.positionCount=12;lanyard.widthMultiplier=.007f;
            lanyard.numCornerVertices=3;lanyard.numCapVertices=3;
            lanyard.sharedMaterial=white;
            PoseCord(0);
            audioSource=gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake=false;
            plugVoice=gameObject.AddComponent<AudioSource>();
            plugVoice.playOnAwake=false;
            if(!carrier){ValleyAudio.NearMic(audioSource);ValleyAudio.NearMic(plugVoice);}
            if(!plugSeat)plugSeat=Resources.Load<AudioClip>("FlagCase/Audio/plugSeat");
            plugVoice.clip=plugSeat;
            plugVoice.volume=.77f;
            if(!loadSeat)loadSeat=Resources.Load<AudioClip>("FlagCase/Audio/loadSeat");
            releaseJaw??=Clips("jawRelease",4);gripJaw??=Clips("jawGrip",4);
            open??=Clips("open",5);close??=Clips("close",5);
            if(cues.Count==0)
                foreach(var key in new[]{"draw","stow","scuff"})cues[key]=Resources.Load<AudioClip>("FlagCase/Audio/"+key);
            if(!fireSwitch)fireSwitch=Resources.Load<AudioClip>("FlagCase/Audio/fireSwitch");
            if(!carrier){
                foreach(var clip in Resources.LoadAll<AudioClip>("FlagCase/Audio"))
                    if(clip&&clip.loadState==AudioDataLoadState.Unloaded&&clip.loadType!=AudioClipLoadType.Streaming)
                        clip.LoadAudioData();
            }
            if(!switchClick)switchClick=Sound("Toy switch",.08f,420,.62f);
            if(!readyTone)readyTone=Sound("Ready chime",.18f,740,.08f);
            if(!launchWhoosh)launchWhoosh=Sound("Rocket whoosh",.48f,93,.77f);
            prop.gameObject.SetActive(false);
        }

        void OnDestroy(){if(light)Destroy(light);}

        void ApplySticker()
        {
            var sticker=new GameObject("Taegeukgi sticker (left face)");
            sticker.transform.SetParent(prop,false);
            sticker.transform.localPosition=new Vector3(-.0836f,0,.128f);
            const float halfWidth=.062f, halfLength=.215f;
            // The top of the printed label faces the lid when the case is upright.
            if(!stickerMesh){
                var mesh=new Mesh{name="Flag case left sticker"};
                mesh.vertices=new Vector3[]{
                    new(0,-halfWidth,-halfLength),new(0,halfWidth,-halfLength),
                    new(0,-halfWidth,halfLength),new(0,halfWidth,halfLength)};
                mesh.uv=new Vector2[]{new(0,0),new(1,0),new(0,1),new(1,1)};
                mesh.triangles=new[]{0,2,1,2,3,1};
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                stickerMesh=mesh;
            }
            sticker.AddComponent<MeshFilter>().sharedMesh=stickerMesh;
            var material=Surface(Color.white,.25f);
            if(!stickerTexture)stickerTexture=Resources.Load<Texture2D>("FlagCase/Sticker");
            material.mainTexture=stickerTexture;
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
            if(cues.TryGetValue(name,out var clip)&&clip)PlayClip(clip,.68f);
        }

        void Cue(AudioClip[] variants)
        {
            if(variants.Length>0)PlayClip(variants[Random.Range(0,variants.Length)],.68f);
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

        // The lid follows the final, outfit-scaled grip, after the launcher
        // has been placed on the right shoulder. One path plays both ways.
        internal bool PocketLid(Transform body,Vector3 hip,Quaternion torso,ValleyHands.Chain hand){
            if(carrier||State is not (Stage.Equipping or Stage.Unequip))return false;
            bool opening=State==Stage.Equipping;
            float phase=opening?Mathf.InverseLerp(.34f,1.02f,time):1-Mathf.InverseLerp(.18f,.79f,time);
            float take=opening?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.34f,time))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.02f,1.36f,time))):
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.18f,time))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.79f,.99f,time)));
            float pull=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.27f,phase));
            float tuck=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,1,phase));
            var pocket=body.TransformPoint(hip+torso*new Vector3(-.181f,.012f,.061f));
            var arch=body.TransformDirection(torso*new Vector3(-.109f,.118f,.132f));
            var forward=prop.TransformPoint(0,0,.50f+.207f*pull);
            var center=Vector3.Lerp(forward,pocket,tuck)+arch*Mathf.Sin(Mathf.PI*tuck);
            var rot=Quaternion.Slerp(prop.rotation,body.rotation*torso*Quaternion.Euler(86,0,11),tuck);
            lid.gameObject.SetActive(phase<.989f);
            lid.SetPositionAndRotation(center,rot);
            var grasp=lid.TransformPoint(-.092f,.012f,-.013f);
            hand.frame.position+=take*(grasp-hand.PalmContact);
            return phase>.16f&&phase<.985f;
        }
        internal void FollowLid(Vector3 correction){lid.position+=correction;}
        void PoseCord(float plugTravel){
            connector.localPosition=Vector3.Lerp(new(-.103f,.016f+.009f*Mathf.Sin(Time.time*10),.063f),
                new(0,.139f,-.033f),plugTravel)+Vector3.up*(.102f*Mathf.Sin(plugTravel*Mathf.PI));
            var tether=prop.TransformPoint(new(-.024f,.10f,.008f));
            var end=connector.InverseTransformPoint(tether);
            for(int i=0;i<lanyard.positionCount;i++)
            {
                float t=i/(float)(lanyard.positionCount-1);
                lanyard.SetPosition(i,Vector3.Lerp(Vector3.up*.017f,end,t)+
                    new Vector3(-.125f,.088f*plugTravel-.041f,.09f+.007f*Mathf.Sin(Time.time*7))*Mathf.Sin(t*Mathf.PI));
            }
        }

        // Reuse the rounded moulding for the inset panels. The rear side
        // cut-outs stay open and the cap liner follows the detachable lid.
        void LineCase(){
            void Panel(Transform frame,string label,Vector3 centre,Vector3 size,Material surface){
                var part=Part("GripPlate",frame,centre,surface);
                part.name=label;
                var b=part.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                part.localScale=new(size.x/b.x,size.y/b.y,size.z/b.z);
            }
            Panel(prop,"Recessed end",new(0,0,-.495f),new(.153f,.142f,.009f),dark);
            var seat=Part("Stripe",prop,new(0,0,-.485f),steel,Quaternion.Euler(90,0,0));
            seat.localScale=new(1.24f,1,1.24f);
            Part("Stripe",prop,new(0,0,-.48f),dark,Quaternion.Euler(90,0,0));
            Panel(lid,"Cap inset",new(0,0,.108f),new(.166f,.154f,.008f),dark);
            foreach(int side in new[]{-1,1}){
                Panel(prop,"Lining",new(0,.070f*side,0),new(.154f,.005f,1.012f),dark);
                Panel(prop,"Side liner",new(.075f*side,0,.086f),new(.005f,.139f,.838f),dark);
                Panel(prop,"Moulded rib",new(.071f*side,0,.09f),new(.006f,.012f,.823f),blue);
                Panel(prop,"Lower rail",new(.039f*side,-.057f,.025f),new(.013f,.023f,.942f),steel);
                Panel(prop,"Inner rim",new(.072f*side,0,.498f),new(.009f,.136f,.013f),steel);
                Panel(prop,"Inner rim",new(0,.066f*side,.498f),new(.149f,.008f,.013f),steel);
            }
        }

        Transform MakePayload(Transform parent)
        {
            var root=new GameObject("Fictional rocket").transform;
            root.SetParent(parent,false);
            var along=Quaternion.Euler(90,0,0);
            // Distinguish the insert from the forearm under warm sunlight.
            // Keep the warmer paper colour on the case and its cloth tape.
            var capsule=Surface(new Color(.745f,.881f,.985f),.33f);
            Part("Capsule",root,Vector3.zero,capsule,along);
            Part("Nose",root,new(0,0,.447f),red,along);
            Part("Tail",root,new(0,0,-.348f),dark,along);
            Part("Stripe",root,new(0,0,.342f),steel,along).localScale=new(1.08f,1.6f,1.08f);
            Part("Stripe",root,new(0,0,.32f),dark,along);
            Part("Stripe",root,new(0,0,-.332f),red,along);
            Part("Tail",root,new(0,0,-.355f),steel,along).localScale=new(.82f,.65f,.82f);
            Part("Tail",root,new(0,0,-.361f),dark,along).localScale=new(.58f,.38f,.58f);
            foreach(int sign in new[]{-1,1}){
                Part("Stripe",root,new(0,0,.16f*sign),sign>0?red:dark,along);
                Part("Trim",root,Vector3.zero,sign>0?red:dark,Quaternion.Euler(0,sign<0?180:0,0));
                var blade=Part("Blade",root,new(0,.026f*sign,.496f),steel,Quaternion.Euler(0,0,sign<0?180:0));
                for(int j=-3;j<=3;j++)Part("Score",blade,new(0,0,j*.018f),dark,Quaternion.Euler(-32,0,0));
            }
            Part("Rocker",root,new(0,.039f,0),dark);
            Part("Switch",root,new(0,.048f,0),red,Quaternion.Euler(-9,0,0));
            return root;
        }

        void Enter(Stage next){
            if(State==Stage.Equipping&&next!=Stage.IdleAimed&&plugVoice)plugVoice.Stop();
            State=next;time=0;
        }
#if UNITY_EDITOR
        internal void ReviewEmpty(){loaded=false;Reload();}
#endif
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
            fine=false;ignition=false;draw=aim=cradle=0;
            Enter(Stage.Holstered);
            prop.gameObject.SetActive(false);
        }

        internal void ResetAmmunition(){
            HideImmediately();
            loaded=true;reserve=4;
        }
        internal void Replenish()=>reserve=Mathf.Min(12,reserve+3);

        internal void Advance(float dt,bool wanted,bool fire,bool fineAim,float stride)
        {
            bool shoulder=!carrier&&player&&player.GetComponent<ValleyYunmi>() is ValleyYunmi avatar&&avatar.ThirdPerson
                &&!player.Bicycle&&!player.Car&&wanted&&(State is Stage.IdleAimed or Stage.ADS or Stage.Fire||State==Stage.Equipping&&time>1.46f);
            cradle=Mathf.MoveTowards(cradle,shoulder?1:0,dt*(shoulder?4.8f:7));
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
                    if(Cross(PlugStart)&&plugVoice.clip&&Audible){
                        float level=ClipLevel(plugVoice.clip,1);
                        if(level>0){
                            plugVoice.time=Mathf.Min(time-PlugStart,.536f);
                            plugVoice.volume=.77f*level;
                            plugVoice.Play();
                            PlugSounds++;
                        }
                    }
                    if(Cross(PlugLocked)){
                        ignition=true;
                        if(!plugVoice.clip)PlayClip(switchClick,.55f);
                        PlayClip(readyTone,.29f,6);
                    }
                    if(time>=1.78f)Enter(Stage.IdleAimed);
                    break;
                case Stage.IdleAimed:
                case Stage.ADS:
                    if(fineAim){fine=!fine;Enter(fine?Stage.ADS:Stage.IdleAimed);}
                    if(fire)
                    {
                        if(loaded&&ignition)Enter(Stage.Fire);
                        else player.sound.PersonalCue("empty");
                    }
                    break;
                case Stage.Fire:
                    if(Cross(.045f)&&fireSwitch){
                        PlayClip(fireSwitch,.88f);
                        FireClicks++;
                    }
                    if(Cross(.09f))Fire();
                    if(time>=.45f)Enter(fine?Stage.ADS:Stage.IdleAimed);
                    break;
                case Stage.Reload:
                    for(int i=0;i<2;i++){
                        if(Cross(.28f+i*.34f)&&spent[i]){
                            spent[i]=false;
                            if(!Audible)continue;
                            var chip=Instantiate(scraps[i].gameObject,scraps[i].position,scraps[i].rotation);
                            chip.transform.localScale=scraps[i].lossyScale;
                            var box=chip.AddComponent<BoxCollider>();
                            box.center=new(.071f,0,.01f);box.size=new(.14f,.005f,.006f);
                            chip.layer=2;
                            var rb=chip.AddComponent<Rigidbody>();
                            rb.mass=.004f;rb.angularVelocity=prop.forward*7;
                            Destroy(chip,4);
                            JawSound(releaseJaw,ref lastRelease,ref ReleasedSounds);
                        }
                        if(Cross(2.85f+i*.40f))JawSound(gripJaw,ref lastGrip,ref GrippedSounds);
                    }
                    // 10.823 s on the supplied recording lines up with full seating at 2.50 s.
                    if(Cross(1.932f)&&loadSeat){PlayClip(loadSeat,.77f,1);InsertSounds++;}
                    if(Cross(3.26f)){loaded=true;reserve--;}
                    if(time>=ReloadTime)Enter(Stage.IdleAimed);
                    break;
                case Stage.Unequip:
                    if(Cross(.23f))ignition=false;
                    if(Cross(.74f))Cue(close);
                    if(Cross(.83f))Cue("stow");
                    if(time>=1.12f)HideImmediately();
                    break;
            }
            if(Visible&&player.Prone&&Time.time>=nextScuff&&Mathf.Abs(stride-lastStride)>.035f)
            {
                nextScuff=Time.time+3.1f;
                Cue("scuff");
            }
            draw=Mathf.MoveTowards(draw,State==Stage.Holstered?0:State==Stage.Unequip&&time>.82f?0:1,dt*5*(wanted&&!carrier?player.PhoneDrawRate:1));
            aim=Mathf.MoveTowards(aim,fine&&show&&player.StrikeWeight<=0?1:0,dt*5);
            kick=Mathf.MoveTowards(kick,0,dt*3.5f);
            float travel=Mathf.Clamp01(player.LauncherTravelSpeed/1.65f);
            lowerPhase=Mathf.MoveTowards(lowerPhase,player.Prone?1:0,dt/.32f);
            carryAmount=Mathf.MoveTowards(carryAmount,wanted?travel:0,dt*4.8f);
            lastStride=stride;
            Render(stride);
            if(!carrier&&kick>.01f)view.transform.localRotation*=Quaternion.Euler(-kick*3.5f,
                Mathf.Sin(kick*26)*kick*.69f,Mathf.Sin(kick*31)*kick*1.7f);
        }

        void Render(float stride)
        {
            prop.gameObject.SetActive(State!=Stage.Holstered);
            viewPose=!carrier&&player&&player.GetComponent<ValleyYunmi>() is ValleyYunmi body&&!body.ThirdPerson;
            var hold=State==Stage.Reload?Mathf.Sin(Mathf.PI*Mathf.Clamp01(time/ReloadTime)):0;
            var dip=State==Stage.Reload?Mathf.Sin(time*4.8f)*hold:0;
            float phase=stride/(2*Mathf.PI);
            float lower=ValleyGait.CarryLowering(lowerPhase);
            float weight=carryAmount*draw*(1-aim)*(1-hold)*Mathf.Lerp(1,.32f,lower);
            var walk=Vector3.Lerp(ValleyGait.At(0,phase),ValleyGait.At(1,phase),
                Mathf.InverseLerp(2,5,player.LauncherTravelSpeed));
            walk=Vector3.Lerp(walk,ValleyGait.At(2,phase),lower);
            var bob=new Vector3(walk.y*.008f,walk.z*.009f,walk.x*.005f);
            prop.localPosition=(new Vector3(.122f-.017f*aim-.11f*hold,-.178f+.016f*aim-(1-draw)*.60f+.052f*hold,.332f+.066f*hold-kick*.065f)+bob*weight)/rigScale;
            prop.localRotation=Quaternion.Euler(8*dip-kick*8,2*(1-aim)+45*hold,13*hold)*Quaternion.Euler(ValleyGait.Carry(phase)*weight);
            if(carrier){
                prop.localPosition=new(-.10f*hold,.07f-.18f*hold-.29f*(1-draw),.26f-kick*.045f+.17f*hold);
                prop.localRotation=Quaternion.Euler(8*dip-7*kick,45*hold,10*hold);
            }
            if(!carrier&&player&&player.Equipment!=null&&State is Stage.IdleAimed or Stage.ADS or Stage.Fire){
                var spring=player.Equipment.motion;
                if(spring.slot==5){
                    float loose=(1-aim)*draw;
                    var turn=spring.SwayAngles*loose+new Vector3(0,spring.Rotation.y,spring.Rotation.z);
                    prop.localRotation=Quaternion.Euler(turn)*prop.localRotation;
                    prop.localPosition+=spring.SwayOffset*(loose/rigScale);
                }
            }
            if(viewPose){
                // Translation along the sight axis preserves the centres of
                // both sights. Ease in without scaling the prop or the hand.
                float zoom=Mathf.SmoothStep(0,1,aim);
                prop.localPosition+=Vector3.forward*((.018f+.045f*zoom+.024f*kick)/rigScale);
                // Carry the grip on the outboard side of the planted forearm.
                // Keep the ring sight in its original seated ADS transform.
                prop.localPosition+=new Vector3(.037f,.061f,.004f)*(lower*draw*(1-zoom)*(1-hold)/rigScale);
            }
            if(State==Stage.Reload){
                // Hold the grip on the right. Turn the mouth toward the left for feeding.
                float present=Phase(.61f,1.08f)*(1-Phase(2.33f,2.70f));
                float clipsWeight=ClipView*(1-present);
                Vector3 cradle=carrier?new(.238f,-.086f,.397f):new(.235f,-.062f,.415f);
                Vector3 rear=carrier?new(.158f,-.08f,.421f):new(.21f,-.116f,.443f);
                var rest=carrier?new Vector3(.13f,-.087f,.39f):new Vector3(.135f,-.126f,.37f);
                var at=Vector3.Lerp(Vector3.Lerp(rest,rear,clipsWeight),cradle,present);
                var turn=Quaternion.Euler(3,Mathf.Lerp(78*clipsWeight,-72,present),Mathf.Lerp(-10*clipsWeight,8,present));
                if(viewPose){
                    // Bring the working end within reach before presenting
                    // either latch. Release the last one before re-shouldering.
                    float serviceWeight=Phase(0,.21f)*(1-Phase(3.31f,ReloadTime));
                    at-=new Vector3(.053f*present,.020f*present,.058f*clipsWeight+.089f*present);
                    prop.localPosition=Vector3.Lerp(prop.localPosition,at/rigScale,serviceWeight);
                    prop.localRotation=Quaternion.Slerp(prop.localRotation,turn,serviceWeight);
                }else{
                    prop.localPosition=carrier?at:at/rigScale;
                    prop.localRotation=turn;
                }
            }
            // In the view rig an outstretched cap was 73 to 87 cm from the
            // left shoulder. Present the cap across the chest for the actual
            // reach, not by stretching the wrist or detaching the left palm.
            // NPCs and the third-person pocket path have their own anchors.
            float service=0;
            if(viewPose&&(State is Stage.Equipping or Stage.Unequip)){
                service=State==Stage.Equipping?1-Phase(.83f,1.25f):Phase(0,.32f);
                if(service>0){
                    var across=new Vector3(.132f,-.114f-(1-draw)*.60f,.204f);
                    prop.localPosition=Vector3.Lerp(prop.localPosition,across/rigScale,service);
                    prop.localRotation=Quaternion.Slerp(prop.localRotation,Quaternion.Euler(0,-40,0),service);
                }
            }
            var opening=State==Stage.Equipping?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.37f,.84f,time)):1;
            var closing=State==Stage.Unequip?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.78f,time)):0;
            var lift=State==Stage.Unequip?1-closing:opening;
            lid.gameObject.SetActive(lift<.995f);
            lid.localPosition=new(-.24f*lift,-.45f*lift,.50f+Mathf.Lerp(.20f,.089f,service)*Mathf.Sin(lift*Mathf.PI));
            lid.localRotation=Quaternion.Euler(36*lift,0,14*Mathf.Sin(lift*Mathf.PI));
            float plugTravel=ignition?1:0;
            if(State==Stage.Equipping)plugTravel=ValleyGait.CarryLowering(Mathf.InverseLerp(1.36f,PlugLocked,time));
            if(State==Stage.Unequip&&ignition)plugTravel=1-ValleyGait.CarryLowering(Mathf.InverseLerp(.08f,.23f,time));
            PoseCord(plugTravel);
            var gold=new Color(.92f,.44f,.065f);
            light.color=gold*(ignition?1:.51f);
            light.EnableKeyword("_EMISSION");
            light.SetColor("_EmissionColor",ignition?gold*1.4f:Color.black);
            button.localPosition=new(0,.125f-(State==Stage.Fire?.006f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(time/.18f)):0),-.122f);
            bool reload=State==Stage.Reload;
            payload.gameObject.SetActive(loaded||reload&&time>=1.085f);
            var seated=new Vector3(0,0,-.094f);
            var slide=Phase(1.71f,2.50f);
            var align=Phase(1.10f,1.71f);
            payload.localPosition=reload?Vector3.Lerp(Vector3.Lerp(Staged,new(0,0,.885f),align)+
                new Vector3(-.046f,.048f,0)*Mathf.Sin(align*Mathf.PI),seated,slide):seated;
            payload.localRotation=reload?Quaternion.Euler(-13*(1-align),22*(1-align),0):Quaternion.identity;
            for(int i=0;i<2;i++){
                float release=.28f+.34f*i,lockAt=2.85f+.40f*i;
                float openAmount=reload?Phase(release-.09f,release)*(1-Phase(release,release+.14f))+
                    Phase(lockAt-.17f,lockAt-.07f)*(1-Phase(lockAt-.07f,lockAt)):0;
                jaws[i].localRotation=Quaternion.Euler(0,-34*openAmount,-90);
                scraps[i].gameObject.SetActive(loaded||spent[i]||reload&&time>=2.4f);
                clips[i].localRotation=Quaternion.Euler(loaded||spent[i]?0:35*(reload?1-Phase(lockAt-.19f,lockAt):1),0,90);
            }
        }

        void Fire()
        {
            loaded=false;spent[0]=spent[1]=true;shots++;kick=1;
            if(carrier)carrier.shotMotion.Pulse(ValleyGunFeel.For(5));else if(player)player.Equipment.Recoil();
            if(!fireSwitch)PlayClip(switchClick,.46f);
            PlayClip(launchWhoosh,.95f,5);
            var model=MakePayload(null);
            model.localScale=prop.lossyScale;
            var focus=destination;
            var heading=carrier?(destination-Muzzle).normalized:view.transform.forward;
            if(!carrier){
                var sightRay=view.ViewportPointToRay(new Vector3(.5f,.5f,0));
                var point=Physics.Raycast(sightRay,out var sight,150,player.interactionMask,QueryTriggerInteraction.Ignore)
                    ?sight.point:sightRay.GetPoint(150);
                focus=Vector3.Dot(point-Muzzle,sightRay.direction)>0?point:Muzzle+heading*150;
                heading=(focus-Muzzle).normalized;
            }
            model.position=Muzzle;
            model.rotation=Quaternion.LookRotation(heading);
            projectiles.RemoveAll(item=>!item);
            projectiles.Add(model.gameObject);
            var rocket=model.gameObject.AddComponent<Projectile_RocketFlagCase>();
            rocket.PlaceNose(Muzzle);
            if(!carrier)player.Equipment.TrackExit(prop,Muzzle,heading,focus,null,rocket);
            rocket.Shooter=carrier;
            rocket.playerRound=!carrier;
            rocket.Launch(player,heading*flightSpeed,boostTime,fuse,radius,damage,knockback);
        }
    }
}
