using UnityEngine;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    // Shared by the view rig and the patrol skeleton. Distances are in prop space.
    internal sealed partial class ValleyEagle
    {
        internal readonly bool Glock,M9,Mac,Uzi;
        bool Pdw=>Mac||Uzi;
        internal int Capacity=>field==32?1:field>=30?3:field!=0?Spec.capacity:M30?3:M1897?6:M1887?5:Shotgun?8:Uzi?25:Pdw?30:M9?15:Revolver?6:Glock?20:7;
        internal bool Automatic {get;private set;}
        float CycleTime=>field!=0?Spec.period:M30?.39f:M1897?1.48f:M1887?.56f:Shotgun?.46f:Uzi?.088f:Pdw?.067f:M9?.156f:Revolver?.34f:Glock?.083f:.19f;
        readonly Transform selector,chargingHandle;
        readonly MeshRenderer shoulderLoop;
        internal bool ShoulderEnd(out Vector3 end){
            end=default;
            // AUG has an integral shell, not the separate Stock renderer.
            if(field==25&&!npc){end=root.TransformPoint(0,-.007f,-.308f);return true;}
            if(!shoulderLoop)return false;
            var b=shoulderLoop.localBounds;
            end=shoulderLoop.transform.TransformPoint(b.center.x,b.center.y,b.min.z);
            return true;
        }
        readonly ValleyYunmi viewpoint;
        float selectorTravel;
        void AnimateSelector(float dt){
            if(!selector||!(Glock||Pdw||Selective))return;
            selectorTravel=Mathf.MoveTowards(selectorTravel,Automatic?0:1,dt*10);
            float u=Mathf.SmoothStep(0,1,selectorTravel);
            if(field==25){
                // The two faces of this cross bar are one mesh.
                selector.localPosition=Vector3.right*(.005f*u);
                return;
            }
            var pivot=Selective?new Vector3(0,.044f,-.012f):Uzi?new Vector3(-.023f,.027f,.006f):Pdw?new Vector3(-.023f,.046f,.087f):new Vector3(0,.061f,-.037f);
            selector.localRotation=Quaternion.Euler(field is 23 or 24?Mathf.Lerp(-4,4,u):(Selective?53:64)*u,0,0);
            selector.localPosition=pivot-selector.localRotation*pivot;
        }
        internal void SwitchMode(){
            if(M30&&reload==0){SelectBore(!RifleMode);return;}
            if(!(Glock||Pdw||Selective)||reload>0)return;
            Automatic=!Automatic;
            Cue("Latch");
        }
        // Fit a single visible column in the existing channel, leaving room for the compressed coil.
        const float FeedTop=.047f,FollowerHalf=.0015f;
        float Pitch=>Uzi?.005f:Pdw?.006f:M9?.0056f:Glock?.0062f:.0032f;
        float SpringBase=>Uzi?-.089f:Pdw?-.146f:Glock?-.113f:-.049f;
        internal readonly Transform root,mag;
        readonly Transform slide,spring,follower,trigger,hammer,barrelGroup,portCover;
        readonly Transform[] rounds;
        readonly ValleyPlayer owner;
        readonly AudioSource sound;
        readonly ParticleSystem gas;
        readonly float rigScale;
        readonly bool npc;
        internal ValleyExposure mechanism;
        float DragAt(float phase)=>npc?(mechanism?mechanism.Stroke(phase):1):owner.StrokeSpeed(phase);
        static readonly Dictionary<string,AudioClip> sharedEffects=new();
        static readonly Dictionary<string,MeshFilter[]> weaponParts=new();
        static MeshFilter[] PartsFor(string path){
            if(!weaponParts.TryGetValue(path,out var parts)||parts.Length==0||!parts[0])
                {
                    var asset=Resources.Load<GameObject>(path);
                    if(!asset)return System.Array.Empty<MeshFilter>();
                    weaponParts[path]=parts=asset.GetComponentsInChildren<MeshFilter>();
                }
            return parts;
        }
        static AudioClip EffectFor(string path){
            if(!sharedEffects.TryGetValue(path,out var clip)||(!ReferenceEquals(clip,null)&&!clip))
            {
                sharedEffects[path]=clip=Resources.Load<AudioClip>(path);
                if(clip&&clip.loadState==AudioDataLoadState.Unloaded&&clip.loadType!=AudioClipLoadType.Streaming)
                    clip.LoadAudioData();
            }
            return clip;
        }
        readonly Dictionary<string,AudioClip> clips=new();
        static readonly Dictionary<string,Material> paints=new();
        static Mesh pellet;
        internal int ammo,reserve,shots;
        internal float draw,aim,reload,kick;
        float lastPhase;
        int lastCount=-1;
        bool drawn,aimRequested;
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
        internal Vector3 Muzzle=>kit!=null?root.position:field!=0?(field==27?barrelGroup:root).TransformPoint(0,.068f,Spec.tip):M30?DrillMuzzle:M1897?root.TransformPoint(0,.068f,.686f):M1887?root.TransformPoint(0,.068f,.571f):Shotgun?root.TransformPoint(0,.068f,.722f):Uzi?root.TransformPoint(0,.055f,.251f):Pdw?root.TransformPoint(0,.055f,.178f):M9?root.TransformPoint(0,.064f,.171f):Revolver?root.TransformPoint(0,.069f,.225f):root.TransformPoint(0,Glock?.064f:.065f,Glock?.151f:.199f);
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
                "Khaki"=>new Color(.58f,.565f,.43f),
                "EdgeTan"=>new Color(.475f,.457f,.346f),
                "OliveMetal"=>new Color(.32f,.32f,.265f),
                "Carbon"=>new Color(.115f,.115f,.102f),
                "SightDot"=>new Color(.68f,.88f,.48f),
                "Olive"=>new Color(.246f,.249f,.169f),
                "Grip" or "Cup" or "Loader"=>new Color(.092f,.085f,.076f),
                "Orange"=>new Color(1,.32f,.018f),
                "Dot" or "Dots"=>Color.white,
                "Spring" or "BB"=>new Color(.83f,.85f,.89f),
                "Mag"=>new Color(.47f,.49f,.52f),
                "Chamber"=>new Color(.265f,.274f,.28f),
                "Barrel" or "Slide"=>new Color(.20f,.207f,.208f),
                "Etched"=>new Color(.78f,.765f,.715f),
                "Dark stamp"=>new Color(.035f,.028f,.022f),
                "Inset"=>new Color(.15f,.155f,.156f),
                "Rubber" or "Bore" or "Ports"=>new Color(.052f,.048f,.047f),
                "Frame" or "Ribs"=>new Color(.125f,.133f,.15f),
                _=>new Color(.205f,.215f,.23f)};
            m.SetFloat("_Metallic",key=="Dark stamp"||key=="Etched"?.16f:key is "Khaki" or "EdgeTan" or "Grain" or "Walnut" or "Orange" or "Rubber" or "Dots" or "Dot"?0:.55f);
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
        static readonly Dictionary<string,Material> scannedFinishes=new();
        static Material eagleSteel;
        static readonly Dictionary<string,MeshFilter[]> scannedParts=new();
        MeshRenderer scannedStock,scannedScope;
        readonly System.Collections.Generic.List<MeshRenderer> feedInterior=new();
        void FitScan(string label){
            string id=label switch{
                "Eagle"=>"deagle","G18"=>"glock18","MAC"=>"mac10","W87"=>"m1887",
                "W97"=>"m1897","Drill"=>"m30drill","SPAS"=>"spas12","M4"=>"benellim4",
                "Kar98"=>"kar98k","AUG"=>"auga3","FAL"=>null,_=>label.ToLowerInvariant()};
            if(id==null)return;
            if(!scannedParts.TryGetValue(id,out var parts)||parts.Length==0||!parts[0]){
                var prefab=Resources.Load<GameObject>("ScanArms/"+id);
                if(!prefab)return;
                parts=scannedParts[id]=prefab.GetComponentsInChildren<MeshFilter>(true);
            }
            if(!scannedFinishes.TryGetValue(id,out var coat)||!coat){
                coat=new Material(Finish("Slide"));
                coat.mainTexture=Resources.Load<Texture2D>("ScanArms/"+id+"_albedo");
                coat.color=field is 22 or 25 or 26?new Color(.81f,.87f,.73f):
                    M30||M1897||M1887?new Color(.99f,.87f,.78f):new Color(.81f,.88f,.94f);
                coat.SetFloat("_Metallic",.27f);coat.SetFloat("_Smoothness",.38f);
                coat.SetFloat("_Cull",0);
                scannedFinishes[id]=coat;
            }
            // Keep the original sockets, ammunition and control transforms for the pose solver.
            foreach(var old in root.GetComponentsInChildren<MeshRenderer>(true)){
                if(old.name is "BB" or "Hull" or "Brass" or "Primer" or "Case" or "Cap" or "Cup" or "Loader" or "Yoke" or "Gate" or "Switch" or "Latch" or "Handle" or "Cover" or "Selector")continue;
                if(old.name=="Trigger"&&!(Glock||M9||Revolver||id=="deagle"))continue;
                if(old.name=="Orange"&&M30)continue;
                if(!Long&&!Shotgun&&!Revolver&&old.name is "Mag" or "Ports" or "Spring" or "Follower"){
                    // The imported scan only contains the exposed base. Reveal the
                    // existing interior as the magazine leaves the grip.
                    feedInterior.Add(old);
                }
                if(old.name=="Hammer"&&(M9||Revolver||id=="deagle"))continue;
                old.forceRenderingOff=true;
            }
            if(id=="deagle"&&!eagleSteel){
                var flank=Resources.Load<Shader>("ScanArms/Flank");
                if(flank&&flank.isSupported){
                    eagleSteel=new Material(flank){mainTexture=coat.mainTexture,color=coat.color};
                    eagleSteel.SetFloat("_Metallic",.27f);eagleSteel.SetFloat("_Smoothness",.38f);
                }
            }
            foreach(var part in parts){
                var holder=part.name switch{
                    "Moving" or "BoltFace"=>slide,"Top"=>chargingHandle?chargingHandle:slide,
                    "Clip"=>mag,"Shoe"=>trigger,"Tube"=>barrelGroup,
                    "Rotor"=>root.Find("Swing arm/Drum"),"Linkage"=>lever,"PumpGrip"=>pump,
                    "Safety"=>M30?slide:barrelGroup?barrelGroup:root,_=>root};
                var t=Node(holder?holder:root,"Scan "+part.name,part.sharedMesh,"Slide");
                if(part.name=="Clip"&&!Long){
                    // Scan vertices are in receiver space. Cancel the authored
                    // seating transform once; the full reload remains relative.
                    var seated=Pdw?Quaternion.identity:Quaternion.Euler(11,0,0);
                    t.localRotation=Quaternion.Inverse(seated);
                    t.localPosition=t.localRotation*new Vector3(0,.015f,Pdw?.002f:M9?.021f:.007f);
                }
                if(part.name=="Rotor")t.localPosition=new Vector3(0,-.056f,-.045f);
                var r=t.GetComponent<MeshRenderer>();
                r.sharedMaterial=part.name=="Safety"?Finish("Orange"):id=="deagle"&&eagleSteel?eagleSteel:coat;
                if(part.name=="Glass")scannedScope=r;
                if(part.name=="Rear")scannedStock=r;
            }
            if(id=="deagle"){
                foreach(var glyph in PartsFor("ScanArms/EagleDetail")){
                    var text=glyph.name=="Legend";
                    if(!text&&eagleSteel)continue;
                    var engraving=Node(slide,glyph.name,glyph.sharedMesh,text?"Dark stamp":"Slide");
                    var surface=engraving.GetComponent<MeshRenderer>();
                    if(!text)surface.sharedMaterial=coat;
                    surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if(!npc)Debug.Log($"SCAN {id} parts={parts.Length}");
        }
        void ScanVisibility(){
            if(scannedStock)scannedStock.enabled=npc||viewpoint&&viewpoint.ThirdPerson;
            if(scannedScope)scannedScope.enabled=npc||aim<.90f||viewpoint&&viewpoint.ThirdPerson;
        }
        internal ValleyEagle(ValleyPlayer player,Transform parent,bool patrol=false,bool glock=false,bool revolver=false,bool m9=false,bool mac=false,bool uzi=false,bool spas=false,bool m1887=false,bool m1897=false,bool m30=false,int model=0)
        {
            field=model;M30=m30;M1897=m1897;Spas=spas;M1887=m1887;Mac=mac;Uzi=uzi;M9=m9;Revolver=revolver;Glock=glock;Automatic=glock||Pdw||Selective;
            rounds=new Transform[Capacity];
            var asset=field==28?"Spas":Long?"Uzi":M30?"M30":M1897?"M1897":M1887?"M1887":Shotgun?"Spas":Uzi?"Uzi":Pdw?"Mac10":M9?"M9":Revolver?"Revolver":Glock?"Glock":"Eagle";
            owner=player;npc=patrol;rigScale=parent.lossyScale.x;
            if(field>=30){
                root=Node(parent,FieldName(field));
                root.localScale=Vector3.one/rigScale;
                kit=new ValleyThrowKit(owner,root,field);
                Reset();return;
            }
            root=Node(parent,field!=0?Spec.asset+" GBB":M30?"M30 Luftwaffe Drilling":M1897?"M1897 GBB":M1887?"M1887 GBB":Shotgun?"SPAS-12 GBB":Uzi?"UZI GBB":Pdw?"MAC-10 GBB":M9?"M9 GBB":Revolver?"Revolver GBB":Glock?"Glock 18 GBB":"Desert Eagle GBB");
            root.localScale=Vector3.one/rigScale;
            slide=Node(root,"Action");mag=Node(root,"Magazine");
            if(Uzi)chargingHandle=Node(root,"Top handle");
            if(M9||Glock||field==27)barrelGroup=Node(root,"Barrel group");
            foreach(var mesh in PartsFor(field!=0?"FieldArms/"+Spec.asset:asset+"/"+asset)){
                string key=mesh.name;
                bool movingBarrel=field==27&&key.StartsWith("Recoil",System.StringComparison.Ordinal);
                if(movingBarrel)key=key.Substring(6);
                if(Scoped&&key=="Dots")continue;
                if(key=="BB"){pellet=mesh.sharedMesh;continue;}
                var holder=movingBarrel?barrelGroup:key switch {
                    "Hood" or "MuzzleDark" or "Barrel" or "Orange" when barrelGroup!=null=>barrelGroup,
                    "PortEdge" or "PortShadow" or "Backplate" when Glock=>slide,
                    "Ribs" or "Sight" or "Dots" or "Selector" when field!=0=>root,
                    "Brass" when field==19=>mag,
                    "Barrel" or "Bore" or "Collar" or "Rib" or "Orange" or "Bead" or "Leaf" or "Check" or "Fore" when M30=>slide,
                    "Hull" or "Brass" or "Primer" when Shotgun=>mag,
                    "Mag" or "Ports" or "Follower" or "Spring"=>mag,
                    "ChargingHandle" or "Ribs" when Uzi=>chargingHandle,
                    "Selector" or "Sight" or "Dots" when Pdw=>root,
                    "Safe" or "Slide" or "Ribs" or "Sight" or "Dots" or "Selector"=>slide,
                    "Dot" when Glock=>slide,
                    _=>root};
                var t=Node(holder,key,mesh.sharedMesh,
                    barrelGroup&&key is ("MuzzleDark" or "PortShadow" or "Backplate")?"Bore":
                    barrelGroup&&key is ("PortEdge" or "Hood")?"Chamber":
                    key=="ChargingHandle"?"Slide":M9&&key=="Guide"?"Barrel":
                    field!=0?FieldPaint(key):M30?key switch{
                        "Stock" or "Fore"=>"Walnut","Check"=>"Grain","Case" or "Bead"=>"Brass",
                        "Rib" or "Leaf" or "Switch" or "Latch"=>"Frame","Cap"=>"Primer","Collar"=>"Steel",_=>key}:
                    M1897&&(key is "Pump" or "Stock")?"Walnut":M1897&&key=="Hull"?"Frame":(Glock||M9||Pdw)&&key=="Mag"?"Frame":key);
                if(Shotgun&&key=="StockHole")stockDetail=t.GetComponent<MeshRenderer>();
                if((Shotgun||Pdw||Long||M30)&&key=="Stock"&&!npc){
                    shoulderLoop=t.GetComponent<MeshRenderer>();
                    viewpoint=owner.GetComponent<ValleyYunmi>();
                }
                if(key=="Optic")scopeBody=t.GetComponent<MeshRenderer>();
                if(key=="Cover")portCover=t;
                if(key=="Handle")handle=t;
                if(key=="Slide"&&field==27)handle=t;
                if(key=="Selector")selector=t;
                if(key=="Trigger")trigger=t;
                if(key=="Hammer")hammer=t;
                if(key=="Spring")spring=t;
                if(key=="Follower")follower=t;
            }
            string label=field!=0?Spec.asset:Glock?"G18":M9?"M9":Uzi?"UZI":Mac?"MAC":
                Revolver?"Revolver":M30?"Drill":M1887?"W87":M1897?"W97":Spas?"SPAS":"Eagle";
            if(label!=null){
                foreach(var part in PartsFor("FieldArms/Inscription")){
                    if(M9&&part.name=="M9Frame"){
                        Node(root,"Frame legend",part.sharedMesh,"Etched");
                    }else if(M1897&&(part.name=="W97Bar"||part.name=="W97")){
                        bool bar=part.name=="W97Bar";
                        Node(root.Find("Pump"),bar?"Slide bar":"Lettering",part.sharedMesh,bar?"Frame":"Etched");
                    }else if(M1897&&part.name=="W97Gauge"){
                        Node(root,"Gauge mark",part.sharedMesh,"Etched");
                    }else if(part.name==label)Node(Glock||M9||M30||label=="Eagle"?slide:root,"Lettering",part.sharedMesh,field==25||Revolver?"Dark stamp":"Etched");
                }
            }
            if(Long&&field!=19)BuildFieldMagazine();
            if(Revolver)cylinder=new Cylinder(this);
            else if(!Shotgun&&!Long)for(int i=0;i<Capacity;i++){
                rounds[i]=Node(mag,"BB",pellet);
                rounds[i].localScale=Vector3.one*(Uzi?.82f:Pdw?.98f:M9?.91f:Glock?1f:.52f);
                rounds[i].localPosition=new Vector3(0,FeedTop-(i+.5f)*Pitch,.021f);
            }
            sound=root.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;sound.spatialBlend=patrol?1:0;sound.minDistance=5;sound.maxDistance=100;
            sound.dopplerLevel=0;
            foreach(var k in new[]{"Vent","Draw","Seat","Rack","Fabric","Latch"})
                clips[k]=EffectFor(asset+"/"+k);
            if(Revolver){
                clips["Spill"]=EffectFor("Revolver/Spill");
                clips["Index"]=EffectFor("Revolver/Index");
            }
            gas=player.Facilities.AtmosphereParticles(Vector3.zero,"GBB chamber vapour",
                ValleyMapInteractions.ParticleLook.Mist,true,.07f,.23f,.032f,.115f,.37f,1.2f,-.02f,new Color(.93f,.96f,1,.59f));
            gas.transform.SetParent(root,false);
            gas.transform.localPosition=field==25?new Vector3(.03f,.065f,-.117f):M1887?new Vector3(0,.085f,.067f):Shotgun?new Vector3(.024f,.061f,.106f):Uzi?new Vector3(.023f,.062f,.014f):Pdw?new Vector3(.022f,.066f,.025f):M9?new Vector3(.004f,.073f,.022f):Revolver?new Vector3(.016f,.069f,.07f):new Vector3(.012f,.074f,.019f);
            gas.transform.localRotation=Quaternion.LookRotation(new Vector3(.85f,1,.14f));
            var cone=gas.shape;cone.radius=.006f;cone.angle=30;
            if(M1887)gas.transform.localRotation=Quaternion.LookRotation(Vector3.up);
            if(Shotgun)BuildShotgun();
            if(M30)BuildDrill();
            FitScan(label);
            Reset();
        }
        internal void Reset(){coverOpen=0;kit?.Clear();ammo=Capacity;reserve=kit!=null?0:Capacity*3;if(M30){Live=7;fired=0;pocketRifle=3;RifleMode=false;}Hide();cylinder?.Reset();}
        internal float Press=>M1897?1-Ease(CycleTime-kick,.14f,.36f):Mathf.Clamp01(kick*12);
        internal void Hide(){
            kit?.Hide();draw=aim=reload=kick=lastPhase=0;drawn=aimRequested=false;
            if(Shotgun){LeverOpen=0;cycling=closing=false;hullAge=1;reach=loadLift=0;spent.gameObject.SetActive(false);mag.gameObject.SetActive(false);}
            if(M30)DrillHide();
            if(Long){supportReach=boltReach=handLoad=0;}
            root.gameObject.SetActive(false);
        }
        void Cue(string k){
            // Cull remote mechanical layers before allocating voices outside source range.
            if(npc&&owner&&owner.view&&(owner.view.transform.position-root.position).sqrMagnitude>110*110)return;
            double cueStart=npc?Time.realtimeSinceStartupAsDouble:0;
            // One attack per actual shot, even for automatic fire. Keep the GBB valve underneath.
            string key=k switch{
                "Single"=>"Rifle",
                "Vent" when Shotgun=>"Scatter",
                "Vent" when Pdw||field==21=>"Auto",
                "Vent" when Long=>"Rifle",
                "Vent"=>"Light",
                "Pump"=>"Pump",
                "Eject"=>"Eject",
                "Latch" or "Seat" or "Rack" or "Draw"=>k,
                _=>null
            };
            var sample=key!=null&&owner.sound?owner.sound.ActionClip(key):null;
            if((k=="Seat"||k=="Rack"||k=="Pump")&&owner.sound){
                var coat=npc?mechanism:owner.exposure;
                if(coat)owner.sound.GritLayer(coat.GunFinish,sound,k!="Seat");
            }
            bool shot=k=="Vent"||k=="Single";
            if(sample){
                sound.pitch=(M30||field is 27 or 29?.91f:Pdw||Glock?1.075f:Shotgun?.952f:1f)
                    *(1+.017f*Mathf.Sin(2.39f*shots+Time.time*19));
                sound.PlayOneShot(sample,shot?.82f:k=="Draw"?.32f:.5f);
                if(!shot&&k is ("Seat" or "Rack" or "Latch")&&clips.TryGetValue(k,out var mechanismClip)&&mechanismClip&&mechanismClip!=sample)
                    sound.PlayOneShot(mechanismClip,.24f);
            }
            if((!sample||shot)&&clips.TryGetValue(k,out var old)&&old)
                sound.PlayOneShot(old,sample?.3f:shot?1:.7f);
            if(npc&&Time.realtimeSinceStartupAsDouble-cueStart>.025)
                Debug.LogWarning($"CUE HITCH {k} ms={(Time.realtimeSinceStartupAsDouble-cueStart)*1000:F1}");
        }
        internal void Reload(){
            if(draw<=.6f||reload>0||ammo>=Capacity||reserve<=0)return;
            if(M30){if(kick>0)return;PlanDrill();if(refillMask==0)return;}
            if(Shotgun&&kick>(M1887||M1897?.095f:.21f))return;
            if(Long&&kick>0)return;
            reload=.001f;
            if(Long){emptyStart=ammo==0;return;}
            if(Shotgun)return;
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

        float MagazineOut=>Uzi?.167f:Mac?.161f:Glock?.143f:M9?.147f:.15f;
        float MagazineIn=>Uzi?.724f:Mac?.713f:Glock?.672f:M9?.688f:.7f;
        internal void Magazine(int count,float t)
        {
            if(count!=lastCount){
                lastCount=count;
                Feed(rounds,follower,spring,count);
            }
            float travel=Window(t,MagazineOut,Pdw?.35f:.33f,Pdw?.53f:.54f,MagazineIn);
            float tilt=Window(t,.305f,.39f,.51f,.57f);
            float pocket=Window(t,.31f,.44f,.47f,.58f);
            foreach(var piece in feedInterior)piece.forceRenderingOff=travel<.02f;
            var axis=Pdw?Quaternion.identity:Quaternion.Euler(11,0,0);
            mag.localPosition=new Vector3(0,-.015f,Pdw?-.002f:M9?-.021f:-.007f)
                +axis*Vector3.down*((Pdw?.15f:.116f)*travel)+new Vector3(-.12f,-.21f,-.038f)*pocket;
            mag.localRotation=axis*Quaternion.Euler((Pdw?-7:4)*tilt,(Uzi?24:Mac?30:36)*pocket,(M9?9:12)*pocket);
        }
        float PalmHeight=>Uzi?-.067f:Pdw?-.083f:-.045f;
        void Animate(float dt,int count,float t)
        {
            AnimateSelector(dt);
            if(Long){FieldMotion(dt,count,t);return;}
            if(M30){DrillMotion(dt,t);return;}
            if(Shotgun){ShotgunMotion(dt,t);return;}
            float kickTime=1-kick/CycleTime;
            if(Revolver){
                cylinder.Pose(count,t,1-Ease(kickTime,0,.39f));
                lastPhase=t;kick=Mathf.Max(0,kick-dt);
                return;
            }
            // Normalized action curves leave time for return to battery
            // at low refresh rates, without changing the firing cadence.
            float openAt=Uzi?.22f:Mac?.19f:Glock?.16f:M9?.15f:.14f;
            float seatedAt=Uzi?.78f:Mac?.74f:Glock?.69f:M9?.61f:.54f;
            float back=Ease(kickTime,0,openAt)*(1-Ease(kickTime,openAt+.035f,seatedAt));
            // Do not teleport to slide lock on the final shot.
            if(count==0&&t<.86f)back=Mathf.Max(back,Ease(kickTime,0,openAt));
            if(!Tactical&&t>.77f)back=Mathf.Max(back,Ease(t,.77f,.86f)*(1-Ease(t,.86f,.92f)));
            slide.localPosition=Vector3.back*((Pdw?.056f:M9?.039f:Glock?.036f:.042f)*back);
            if(Uzi){
                // The top handle stays put during fire. Its ribbed cap and the
                // support hand share the empty-reload stroke.
                float pull=Tactical?0:Ease(t,.77f,.86f)*(1-Ease(t,.86f,.92f));
                chargingHandle.localPosition=Vector3.back*(.056f*pull);
            }
            // The hood and muzzle move together. Leave grip screws and the guide
            // on the frame, and carry port trim on the slide.
            if(barrelGroup){
                float start=Ease(back,0,.22f);
                float rock=Glock?Ease(back,.12f,.55f):0;
                var tip=new Vector3(0,.064f,.144f);
                barrelGroup.localRotation=Quaternion.Euler(-3.1f*rock,0,0);
                barrelGroup.localPosition=tip-barrelGroup.localRotation*tip+Vector3.back*((Glock?.004f:.005f)*start);
            }
            // Pin the top of each authored trigger, including the safety tab.
            var hingePoint=Glock?new Vector3(0,.029f,.036f):M9?new Vector3(0,.034f,.033f):
                Uzi?new Vector3(0,.023f,.035f):Mac?new Vector3(0,.026f,.035f):new Vector3(0,.030f,.038f);
            trigger.localRotation=Quaternion.Euler((Uzi?24:M9?15:19)*Press,0,0);
            trigger.localPosition=hingePoint-trigger.localRotation*hingePoint;
            if(M9){
                var hinge=new Vector3(0,.044f,-.052f);
                hammer.localRotation=Quaternion.Euler(-35*Ease(back,0,.48f),0,0);
                hammer.localPosition=hinge-hammer.localRotation*hinge;
            }else if(hammer){
                // The rear spur sweeps about the pin at the base of the mesh.
                // Keep the same local attachment through recoil and slide return.
                var hinge=new Vector3(0,.048f,-.058f);
                hammer.localRotation=Quaternion.Euler(-28*Ease(back,0,.54f),0,0);
                hammer.localPosition=hinge-hammer.localRotation*hinge;
            }
            if(t>0){
                float latch=MagazineOut,cloth=.42f;
                if(lastPhase<latch&&t>=latch)Cue("Latch");
                if(lastPhase<cloth&&t>=cloth)Cue("Fabric");
                if(Tactical&&lastPhase<.75f&&t>=.75f)Cue("Fabric");
                if(lastPhase<MagazineIn&&t>=MagazineIn)Cue("Seat");
                if(!Tactical&&lastPhase<.805f&&t>=.805f)Cue("Rack");
            }
            lastPhase=t;
            Magazine(t>.455f?(npc?Capacity:Mathf.Min(Capacity,count+reserve)):count,t);
            kick=Mathf.Max(0,kick-dt);
        }
        internal void Advance(float dt,bool show,bool fire,bool ads,float gait,bool held=false)
        {
            draw=Mathf.MoveTowards(draw,show?1:0,dt*4.3f);
            root.gameObject.SetActive(draw>0);
            if(draw==0){Hide();return;}
            if(kit!=null){
                root.localPosition=new Vector3(0,-.33f*(1-draw),0)/rigScale;
                root.localRotation=Quaternion.identity;
                var eye=owner.view.transform;
                SightPoint=eye.position+eye.forward*18;
                if(kit.Step(dt,fire&&draw>.9f,held,ads,eye.forward*16+Vector3.up*2,gait))shots++;
                ammo=kit.stock;
                return;
            }
            owner.Equipment.PrepareShot(0,true);
            if(!drawn){Cue("Draw");drawn=true;}
            if(Shotgun)PrepareSpread();
            else if(Long&&reload>0){
                reload+=dt*DragAt(reload)/ChangeSeconds;
                if(reload>=1){
                    int n=Mathf.Min(reserve,field==19?1:Capacity-ammo);
                    ammo+=n;reserve-=n;
                    reload=field==19&&ammo<Capacity&&reserve>0&&!fire?.001f:0;
                }
            }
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
            if(Long)FieldPose(t,gait);
            else if(M30){DrillPose(gait,dt);t=reload;}
            else if(Shotgun){ShotgunPose(gait,dt,fire);t=reload;}
            else if(Revolver)RevolverPose(t,snap);
            else if(Pdw){
                // Keep the shoulder loop behind the first-person sight plane.
                ScanVisibility();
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
                    if(!owner.FitThirdPersonShot&&Trace(cam.position,clearance.normalized,clearance.magnitude,out var wall)){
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
            float force=Shotgun?1.29f:Long?1.05f:Pdw?.55f:.79f;
            if(shooter)shooter.shotMotion.Pulse(force);
            else if(!npc)owner.shotMotion.Pulse(force);
            kick=CycleTime;shots++;Cue(M30&&RifleMode?"Single":"Vent");if(Revolver)Cue("Index");gas.Emit(Pdw?4:M9?6:Glock?7:11);
            return shot;
        }
        // Fictional BB settings for the field props, not firearm specifications.
        internal (float speed,float drag) PelletProfile {
            get {
                if(M30&&RifleMode)return (86,.0038f);
                if(Shotgun)return (field==28?71:M1897?65:M1887?62:M30?67:69,.0068f);
                if(field>=FirstField&&field<=29)return field switch{
                    18=>(86,.0042f),19=>(90,.0037f),20=>(85,.0043f),21=>(76,.0052f),
                    22=>(84,.0044f),23=>(79,.0049f),24=>(82,.0045f),25=>(83,.0044f),
                    26=>(94,.0035f),27=>(96,.0033f),_=>(95,.0034f)
                };
                return Uzi?(75,.0051f):Mac?(72,.0054f):Glock?(68,.0057f):
                    M9?(70,.0056f):Revolver?(71,.0053f):(74,.005f);
            }
        }
        internal void AlignRay(Vector3 origin,Vector3 axis,ValleyToyCar projectile){
            LastShot=new Ray(origin,axis);
            var eye=owner.view.transform.position;
            var toExit=origin-eye;
            if(Trace(eye,toExit.normalized,toExit.magnitude,out var hit))projectile.Obstructed(hit);
        }
        ValleyToyCar Launch(Vector3 direction,ValleyCharacterDemo shooter,int color)
        {
            var profile=PelletProfile;
            var shot=owner.Equipment.SpawnMarble(color,Muzzle,direction.normalized*profile.speed,profile.drag,1,shooter!=null);
            if(!shooter&&!npc)owner.Equipment.TrackExit(root,Muzzle,LastShot.direction,SightPoint,shot);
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
            if(Long){
                emptyStart=count==0;
                root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-6*Kick-18*Raise(t),-18*Raise(t),20*Raise(t)));
                Animate(dt,count,t);return;
            }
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
            if(kit!=null)return kit.Grip(support);
            if(Long)return FieldGrip(support,side);
            if(M30){
                var basis=support?Quaternion.Slerp(slide.rotation,carrier.rotation,reach):root.rotation;
                return new ValleyHandContact(DrillPalm(support,side),basis*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side),1,true);
            }
            if(Shotgun)return ShotgunContact(support,side);
            var target=root.TransformPoint(side*(support?.025f:.024f),support?-.017f:-.008f,support?.003f:(Glock?-.032f:-.035f));
            if(!support&&!Pdw&&!Revolver){
                // Resolve the palm against the narrow waist below the slide.
                // The slide width overextends the little finger at the heel.
                if(M9)target=root.TransformPoint(side*.015f,-.009f,-.042f);
                else if(Glock)target=root.TransformPoint(side*.026f,-.011f,-.032f);
            }
            if(Pdw)target=root.TransformPoint(side*(support?.021f:.019f),support?-.012f:-.009f,support?.014f:-.036f);
            if(Uzi&&support)target=root.TransformPoint(side*.022f,.026f,.092f);
            if(M9&&support)target=root.TransformPoint(side*.022f,-.014f,-.010f);
            float t=lastPhase;
            float hold=Ease(t,.01f,.145f)*(1-Ease(t,.73f,.80f));
            float rack=Tactical?0:Ease(t,.73f,.82f)*(1-Ease(t,.89f,1));
            if(Revolver){
                target=root.TransformPoint(side*(support?.025f:.018f),support?-.014f:-.007f,support?-.006f:-.046f);
                float blend=support?Ease(t,.02f,.16f)*(1-Ease(t,.87f,1)):0;
                return new ValleyHandContact(Vector3.Lerp(target,cylinder.Palm(t),blend),
                    Quaternion.LookRotation(root.forward-root.up*.18f,-root.right*side),1,true);
            }
            if(support){
                target=Vector3.Lerp(target,mag.TransformPoint(side*.017f,PalmHeight,0),hold);
                target=Vector3.Lerp(target,Pdw?(Uzi?chargingHandle:slide).TransformPoint(side*.018f,.094f,Uzi?.078f:.081f):slide.TransformPoint(side*.025f,M9?.063f:Glock?.069f:.077f,-.027f),rack);
            }
            var rot=Quaternion.LookRotation(root.forward-root.up*.14f,-root.right*side);
            if(support)rot=Quaternion.Slerp(rot,Quaternion.LookRotation(mag.forward,-mag.right*side),hold);
            return new ValleyHandContact(target,rot,1,true);
        }
        readonly Vector3[] pads=new Vector3[5];
        internal Vector3[] Pads(bool support,bool riding)
        {
            if(kit!=null)return kit.Pads(support);
            if(Long)return FieldPads(support,(riding?-1:1)*(support?-1:1));
            if(M30)return DrillPads(support,(riding?-1:1)*(support?-1:1));
            if(Shotgun)return ShotgunPads(support,(riding?-1:1)*(support?-1:1));
            if(Revolver){
                if(support&&lastPhase>0)return null;
                float sign=(riding?-1:1)*(support?-1:1);
                for(int i=0;i<4;i++)pads[i]=root.TransformPoint(sign*.004f,.014f-.016f*i,
                    i==0&&!support?.041f:(support?.017f:.009f)-i*.0045f);
                if(!support)pads[0]=trigger.TransformPoint(sign*.004f,.014f,.041f);
                pads[4]=root.TransformPoint(-sign*.021f,.015f,-.005f);
                return pads;
            }
            if(support&&lastPhase>0){
                if(lastPhase>=.14f&&lastPhase<=.73f){
                    for(int i=0;i<4;i++)pads[i]=mag.TransformPoint(.007f,PalmHeight+.021f-i*.014f,.014f);
                    pads[4]=mag.TransformPoint(-.009f,PalmHeight+.014f,-.014f);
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
            if(!support)pads[0]=trigger.TransformPoint(side*.006f,Uzi?.010f:.014f,Glock?.044f:.041f);
            pads[4]=root.TransformPoint(support?side*.028f:-side*.021f,support?.009f:.017f,support?.024f:M9?-.0127f:Glock||Pdw?-.005f:-.0145f);
            return pads;
        }
    }
}
