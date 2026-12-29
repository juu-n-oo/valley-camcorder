using System;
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
        bool previousThird;
        bool readPhone;
        ValleyPhone phone;
        internal bool PhoneActive=>phone!=null;
        internal string PhoneStage=>phone?.stage;
        internal void ResetPhone(){EndPhone(false);readPhone=false;}
        internal void EndPhone(bool equip)
        {
            if(phone==null)return;
            phone.Dispose();phone=null;
            if(phoneOwner)phoneOwner.ThirdPerson=previousThird;
            hands.HideForThirdPerson();
            if(equip){
                int primary=gadgets[0];
                if(primary!=4&&!ValleyResupply.IsFieldItem(primary)&&Equipment.Selected!=primary)
                    Equipment.Select(primary);
                SetDrawn(true,true);
            }
        }
        internal void BeginPhone(bool solo,int preview=0)
        {
            if((readPhone&&preview==0)||solo||Bicycle||Car||Health<=0||PhoneActive)return;
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"--index-review")>=0&&Array.IndexOf(args,"--phone-review")<0&&
                !(preview>0&&BattleRules.Has("--match-review")&&BattleRules.Param("--match-start")=="phone"))return;
            if(preview==0)readPhone=true;
            phone=new ValleyPhone();
            try{
                phoneOwner=GetComponent<ValleyYunmi>();
                previousThird=phoneOwner&&phoneOwner.ThirdPerson;
                if(phoneOwner)phoneOwner.ThirdPerson=false;
                phone.Init(this,preview);
                SetDrawn(false,false);Equipment.StowImmediately();
                phone.Tick(0);
            }catch(Exception e){Debug.LogException(e);EndPhone(true);}
        }
        void PhoneFrame()
        {
            float dt=Mathf.Min(Time.deltaTime,.06f);
            Encounters(dt,true);
            if(Health<=0||Car||Bicycle||StrategicView.Active){EndPhone(false);return;}
            if(phone!=null&&phone.Tick(dt))EndPhone(true);
        }
    }

    sealed class ValleyPhone
    {
        ValleyPlayer player;
        Transform root,lid,key;
        Material inside,outside;
        Texture2D sms,clock;
        readonly List<Object> owned=new();
        readonly Vector3[] tips=new Vector3[5];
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
        public void Init(ValleyPlayer owner,int preview)
        {
            player=owner;
            root=new GameObject("Summer flip phone").transform;
            root.SetParent(player.view.transform,false);
            using var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("FlipPhone/Shell").bytes));
            var skin=Keep(new Texture2D(2,2));
            skin.LoadImage(r.ReadBytes(r.ReadInt32()),true);
            var mat=Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            mat.SetTexture("_BaseMap",skin);mat.SetFloat("_Smoothness",.41f);mat.SetFloat("_Metallic",.18f);
            Part(r,"Keypad",mat);lid=Part(r,"Hinge",mat);key=Part(r,"Scroll",mat);
            inside=Panel(new Vector3(-.002f,.237f,.009f),.192f,.241f,false,out sms);
            outside=Panel(new Vector3(0,.1965f,.076f),.128f,.095f,true,out clock);
            display=new PhoneDisplay();
            var messages=PhoneDisplay.Messages();
            int id=preview>0?preview-1:UnityEngine.Random.Range(0,messages.Length);
            display.Wrap(messages[id]);
            foldStart=Approach+Hold+(display.Pages-1)*Press;
            for(int i=0;i<display.Pages;i++)foldStart+=display.Duration(i);
            received=ValleyRoundClock.Now.AddMinutes(-UnityEngine.Random.Range(1,16));
            display.Read(sms,0,received);
            Debug.Log($"PHONE message={id+1} pages={display.Pages} now={ValleyRoundClock.Now:s} received={received:s}");
        }
        static float Ease(float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
        public bool Tick(float dt)
        {
            time+=dt;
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
            float distance=Mathf.Lerp(.60f,.276f,near);
            distance=Mathf.Lerp(distance,.244f,check);
            const float size=.204f;
            var camera=player.view;
            root.localScale=Vector3.one*size;
            float depth=distance*size/Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            root.localPosition=new Vector3(-.035f*(1-near-check)-away*.19f+.0013f*Mathf.Sin(time*2),
                size*(-.052f-.121f*near+.214f*check)+.0012f*Mathf.Sin(time*3)-away*.46f,
                Mathf.Max(depth+.08f*(1-near-check),camera.nearClipPlane+size*(.53f-.51f*near-.136f*check))-.04f*away);
            root.localRotation=Quaternion.Euler(-7+6*near-27*curl+away*42,8-6*near-9*check-32*away,-6+5*near+5*check+away*29+.45f*Mathf.Sin(time*2));
            lid.localRotation=Quaternion.Euler(-150*curl,0,0);
            inside.SetFloat("_Power",1-Ease(curl*3));
            if(curl>=1&&!shut){shut=true;outside.SetFloat("_Power",1);player.sound.Cue("latch",.42f);}
            var now=ValleyRoundClock.Now;
            if(shut&&minute!=now.Minute){minute=now.Minute;display.Clock(clock,now);}
            if(away>0&&!rustle){rustle=true;player.sound.Cue("cloth-contact",.48f);}
            float hit=Ease(1-Mathf.Abs(push-.5f)*7);
            key.localPosition=new Vector3(0,-.002f,.0035f)*hit;
            for(int i=0;i<4;i++)tips[i]=root.TransformPoint(.127f,-.094f-i*.064f,.037f-i*.037f);
            Vector3 thumb=Vector3.Lerp(new Vector3(-.14f,-.114f,-.095f),new Vector3(-.02f,-.10f,-.086f)+key.localPosition,Ease((1-Mathf.Abs(push-.5f)*2)*1.35f));
            thumb=Vector3.Lerp(thumb,lid.localRotation*new Vector3(-.135f,.094f,.06f),Ease((fold+.28f)/.28f)*(1-Ease(curl*2)));
            thumb.z-=.042f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((thumb.x+.122f)/.116f));
            tips[4]=root.TransformPoint(thumb);
            player.hands.HoldPhone(root,tips,dt,player.Equipment.Assets);
            return away>=1;
        }
    }
}
