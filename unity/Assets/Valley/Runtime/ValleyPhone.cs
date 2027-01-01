using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        #if UNITY_EDITOR || DEBUG
        [SerializeField,Range(1,10)] int phonePreview=1;
#endif
        ValleyYunmi phoneOwner;
        bool firstArrival,blockPhoneFire,blockPhoneAim;
        int phoneViewFrame=-1;
        float phoneDrawRate=1,phoneDrawUntil;
        internal float PhoneDrawRate=>life<phoneDrawUntil?phoneDrawRate:1;
        ValleyPhone phone;
        internal bool PhoneActive=>phone!=null;
        internal string PhoneStage=>phone?.stage;
        internal bool ArrivalConsumed=>firstArrival;
        internal void SkipArrival(){
            firstArrival=true;
            DiscardHandset();
        }
        // Assemble only the object while descending on foot. Choosing the
        // message, starting its clock, moving the hands and consuming the
        // first arrival all still happen on a successful landing.
        ValleyPhone stagedHandset;
        Coroutine handsetJob;
        static bool CanShowArrival(int preview)=>!BattleRules.Has("--index-review")||
            BattleRules.Has("--phone-review")||
            preview>0&&BattleRules.Has("--match-review")&&BattleRules.Param("--match-start")=="phone";
        internal void PrepareHandset(){
            if(firstArrival||PhoneActive||stagedHandset!=null||!isActiveAndEnabled||
                !CanShowArrival(0)||BattleRules.Has("--immediate-handset"))return;
            stagedHandset=new ValleyPhone();
            handsetJob=StartCoroutine(StageHandset(stagedHandset));
        }
        IEnumerator StageHandset(ValleyPhone unit){
            yield return null;
            var steps=unit.Prepare(this);
            while(true){
                try{
                    if(!steps.MoveNext())break;
                }catch(Exception e){
                    Debug.LogWarning("Phone preview unavailable, assembling at landing. "+e.Message);
                    break;
                }
                yield return steps.Current;
            }
            handsetJob=null;
            if(!unit.Ready)DiscardHandset();
        }
        void DiscardHandset(){
            if(handsetJob!=null)StopCoroutine(handsetJob);
            handsetJob=null;
            stagedHandset?.Dispose();
            stagedHandset=null;
        }
        internal void ResetPhone(){
            DiscardHandset();
            EndPhone(false);
            firstArrival=blockPhoneFire=blockPhoneAim=false;
            phoneDrawRate=1;phoneDrawUntil=0;
            ClearRoundMessages();
        }
        internal void EndPhone(bool equip)
        {
            if(phone==null)return;
            var released=phone;
            phone=null;
            released.Dispose();
            hands.HideForThirdPerson();
            if(equip&&Health>0&&!Car&&!Bicycle&&!Swimming){
                phoneDrawRate=released.DrawRate;
                phoneDrawUntil=life+.36f;
                IssueLoadout(true);
            }
        }
        internal void BeginPhone(bool solo,int preview=0)
        {
            if((firstArrival&&preview==0)||Bicycle||Car||Health<=0||PhoneActive)return;
            if(preview==0)firstArrival=true;
            if(!CanShowArrival(preview))return;
            if(preview>0&&solo)ClearRoundMessages();
            if(stagedHandset!=null&&stagedHandset.Ready){
                phone=stagedHandset;
                stagedHandset=null;
            }else{
                DiscardHandset();
                phone=new ValleyPhone();
            }
            try{
                phoneOwner=GetComponent<ValleyYunmi>();
                melee?.Hide();bagSelected=bareHands=false;
                SetDrawn(false,false);Equipment.StowImmediately();
                phone.Init(this,preview,solo);
                phone.Tick(0);
            }catch(Exception e){Debug.LogException(e);EndPhone(true);}
        }

        // A held mouse button used to dismiss the animation must not turn
        // into automatic fire or a zoom when the weapon becomes ready.
        void ConsumePhoneButtons(ref Controls input){
            if(blockPhoneFire){
                blockPhoneFire=input.trigger||input.triggerHeld;
                input.trigger=input.triggerHeld=false;
            }
            if(blockPhoneAim){
                blockPhoneAim=input.aim||input.sirenHeld;
                input.aim=input.sirenHeld=false;
            }
        }
        internal bool PhoneFrame(ref Controls input,bool skip){
            if(!PhoneActive)return false;
            if(Health<=0||Car||Bicycle||StrategicView&&StrategicView.Active){EndPhone(false);return false;}
            if(skip||input.trigger||input.aim||input.run||input.melee||input.hand||
               input.interact||input.toss||input.slot>0){
                blockPhoneFire=input.trigger||input.triggerHeld;
                blockPhoneAim=input.aim||input.sirenHeld;
                input.hand=input.melee=input.toss=input.rearView=false;
                ConsumePhoneButtons(ref input);
                if(skip)sound.FoldCue("fold-cancel",.18f);
                sound.Cue("cloth-contact",.29f);
                EndPhone(true);
                return false;
            }
            if(phoneOwner&&ViewKeyDown()){
                phoneViewFrame=Time.frameCount;
                phoneOwner.ThirdPerson=!phoneOwner.ThirdPerson;
            }
            float dt=Mathf.Min(Time.deltaTime,.06f);
            Encounters(dt,true);
            // Use the ordinary collision, movement, breathing and view code.
            // Stowed equipment stays out of the hand solver during the call.
            if(!PhoneActive)return true;
            Step(Mathf.Min(dt,.045f),new Controls{
                look=input.look,move=Vector2.ClampMagnitude(input.move,.5f),crouch=input.crouch});
            if(!PhoneActive)return true;
            if(Health<=0||Car||Bicycle||Swimming||Incapacitated){EndPhone(false);return true;}
            try{if(phone.Tick(dt))EndPhone(true);}
            catch(Exception e){Debug.LogException(e);EndPhone(true);}
            return true;
        }
    }

    sealed partial class ValleyPhone
    {
        ValleyPlayer player;
        Transform root,lid,key;
        Material inside,outside;
        Texture2D sms,clock;
        readonly List<Object> owned=new();

        PhoneDisplay display;
        DateTime received;
        int page,minute=-1;
        float time,pageStart=Approach,foldStart;
        bool pressed,shut,rustle;
        public string stage;
        const float Approach=.94f,Press=.42f,Hold=.52f,Close=.55f,Check=1.12f,Away=.79f;

        T Keep<T>(T obj) where T:Object {owned.Add(obj);return obj;}
        public void Dispose()
        {
            ReleaseMechanism();
            if(root){root.gameObject.SetActive(false);Object.Destroy(root.gameObject);}
            foreach(var asset in owned)Object.Destroy(asset);
        }
        Transform Part(BinaryReader r,string name,Material mat)
        {
            int count=r.ReadInt32(),indices=r.ReadInt32();
            var vertices=new Vector3[count];var uv=new Vector2[count];var tri=new int[indices];
            for(int i=0;i<count;i++){
                vertices[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            }
            for(int i=0;i<indices;i++)tri[i]=r.ReadInt32();
            var mesh=Keep(new Mesh{name=name,indexFormat=IndexFormat.UInt32});
            mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateTangents();
            var obj=new GameObject(name);
            obj.transform.SetParent(root,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
            return obj.transform;
        }
        Material Panel(Vector3 p,float w,float h,bool back,out Texture2D pixels)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name=back?"Cover LCD":"Message LCD";
            obj.GetComponent<Collider>().enabled=false;
            obj.transform.SetParent(lid,false);
            obj.transform.localPosition=p;
            obj.transform.localScale=new Vector3(w,h,1);
            if(back)obj.transform.localRotation=Quaternion.Euler(180,0,0);
            pixels=Keep(new Texture2D(back?148:176,back?102:220,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp});
            var mat=Keep(new Material(Resources.Load<Shader>("FlipPhone/LCD")));
            mat.SetTexture("_MainTex",pixels);mat.SetFloat("_Power",back?0:1);
            var renderer=obj.GetComponent<Renderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.sharedMaterial=mat;
            return mat;
        }
        internal bool Ready {get;private set;}

        internal IEnumerator Prepare(ValleyPlayer owner){
            // Only a confirmed first on-foot descent needs the handset.
            // Unity streams the editor-baked mip chain directly to the GPU.
            var housing=Resources.LoadAsync<Texture2D>("FlipPhone/Housing");
            var shell=Resources.LoadAsync<TextAsset>("FlipPhone/Shell");
            var contacts=Resources.LoadAsync<TextAsset>("FlipPhone/Contacts");
            var dots=Resources.LoadAsync<TextAsset>("FlipPhone/Dots");
            var messages=Resources.LoadAsync<TextAsset>("FlipPhone/Messages");
            var lcd=Resources.LoadAsync<Shader>("FlipPhone/LCD");
            yield return housing;
            if(!shell.isDone)yield return shell;
            if(!contacts.isDone)yield return contacts;
            if(!dots.isDone)yield return dots;
            if(!messages.isDone)yield return messages;
            if(!lcd.isDone)yield return lcd;
            if(!owner||!(shell.asset is TextAsset data)||!contacts.asset)yield break;
            var skin=housing.asset as Texture2D;
            foreach(var step in Build(owner,data,skin))yield return step;
            if(BattleRules.Has("--startup-report"))
                Debug.Log($"HANDSET ready={Ready} baked={skin!=null} texture={skin?.format} size={skin?.width} frame={Time.frameCount}");
        }

        IEnumerable<object> Build(ValleyPlayer owner,TextAsset data,Texture2D skin){
            player=owner;
            root=new GameObject("Summer flip phone").transform;
            root.gameObject.SetActive(false);
            using var r=new BinaryReader(new MemoryStream(data.bytes));
            int length=r.ReadInt32();
            if(skin)r.BaseStream.Seek(length,SeekOrigin.Current);
            else{
                skin=Keep(new Texture2D(2,2));
                if(!skin.LoadImage(r.ReadBytes(length),true))throw new InvalidDataException("Phone texture");
            }
            var mat=Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            mat.SetTexture("_BaseMap",skin);mat.SetFloat("_Smoothness",.41f);mat.SetFloat("_Metallic",.18f);
            yield return null;
            Part(r,"Keypad",mat);
            yield return null;
            lid=Part(r,"Hinge",mat);
            yield return null;
            key=Part(r,"Scroll",mat);
            InitMechanism();
            yield return null;
            inside=Panel(new Vector3(-.002f,.237f,.009f),.192f,.241f,false,out sms);
            outside=Panel(new Vector3(0,.1965f,.076f),.128f,.095f,true,out clock);
            display=new PhoneDisplay();
            Ready=true;
        }

        public void Init(ValleyPlayer owner,int preview,bool solo)
        {
            if(!Ready)foreach(var step in Build(owner,Resources.Load<TextAsset>("FlipPhone/Shell"),Resources.Load<Texture2D>("FlipPhone/Housing"))){}
            root.SetParent(player.view.transform,false);
            root.gameObject.SetActive(true);
            if(solo){InitConversation(preview);return;}
            var messages=PhoneDisplay.Messages();
            int id=preview>0?preview-1:UnityEngine.Random.Range(0,messages.Length);
            display.Wrap(messages[id]);
            foldStart=Approach+Hold+(display.Pages-1)*Press;
            for(int i=0;i<display.Pages;i++)foldStart+=display.Duration(i);
            received=ValleyRoundClock.Now.AddMinutes(-UnityEngine.Random.Range(1,16));
            display.Read(sms,0,received);
            if(BattleRules.Has("--phone-review"))Debug.Log($"PHONE message={id+1} pages={display.Pages} minute={received.Minute}");
        }
        static float Ease(float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
        public bool Tick(float dt)
        {
            time+=dt;
            if(conversation!=null)return TickConversation(dt);
            float read=time-pageStart;
            float fold=time-foldStart;
            float push=page<display.Pages-1?(read-display.Duration(page))/Press:-1;
            if(push>=.5f&&!pressed){
                pressed=true;display.Read(sms,page+1,received);player.sound.SmsButton();
            }
            if(push>=1){pageStart+=display.Duration(page)+Press;page++;pressed=false;}
            float curl=Ease(fold/Close),away=Ease((fold-Close-Check)/Away);
            stage=time<.3f?"Open":time<Approach?"Approach":push>=0?"Press":fold<0?"Read":fold<Close?"Fold":away==0?"Clock":"Pocket";
            float near=Ease((time-.3f)/.64f)*(1-Ease((fold+Hold)/Hold));
            float check=Ease((fold-Close+.12f)/.29f)*(1-away);
            float glance=page<display.Pages-1?Ease(1-Mathf.Abs(push-.5f)*1.18f):0;
            near*=1-.39f*glance;
            PosePhone(dt,curl,near,check,away,14,push>=0&&push<=1?push:-1,
                closing:Ease((fold+.27f)/.27f)*(1-Ease(curl)));
            inside.SetFloat("_Power",1-Ease(curl*3));
            if(curl>=1&&!shut){shut=true;outside.SetFloat("_Power",1);player.sound.Cue("latch",.42f);}
            var now=ValleyRoundClock.Now;
            if(shut&&minute!=now.Minute){minute=now.Minute;display.Clock(clock,now);}
            if(away>0&&!rustle){rustle=true;player.sound.Cue("cloth-contact",.48f);}

            return away>=1;
        }
    }
}
