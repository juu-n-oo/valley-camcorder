using UnityEngine;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    // Shared by the view rig and the patrol skeleton. Distances are in prop space.
    internal sealed partial class ValleyEagle
    {
        internal readonly bool Glock,M9,Mac,Uzi;
        bool Pdw=>Mac||Uzi;
        internal int WeaponId=>field!=0?field:M30?15:M1897?14:M1887?13:Spas?12:Uzi?11:Mac?10:M9?9:Revolver?8:Glock?7:6;
        internal int Capacity=>field==32?1:field is >=30 and <=32?3:field!=0?Spec.capacity:M30?3:M1897?6:M1887?5:Shotgun?8:Uzi?25:Pdw?30:M9?15:Revolver?6:Glock?20:7;
        internal bool Automatic {get;private set;}
        float CycleTime=>field!=0?Spec.period:M30?.39f:M1897?1.48f:M1887?.56f:Shotgun?.46f:Uzi?.088f:Pdw?.067f:M9?.156f:Revolver?.34f:Glock?.083f:.19f;
        readonly Transform selector,chargingHandle;
        readonly MeshRenderer shoulderLoop;
        MeshRenderer macBrace,macBraceLining,macBodyLining;
        static Mesh MacInset(bool wire,bool close){
            string name=wire?"MacLiningWire":"MacLiningBody";
            return Master(PartsFor("ScanArms/MacLining"),close?"Close"+name:name);
        }
        internal bool WireShown=>macBrace&&macBrace.enabled;
        internal bool CheckWireStock(bool third){
            bool visible=third||npc;
            if(!Mac||!macBrace||!macBraceLining||!macBodyLining||
               macBrace.enabled!=visible||macBraceLining.enabled!=visible||!macBodyLining.enabled||
               macBrace.forceRenderingOff||macBraceLining.forceRenderingOff||macBodyLining.forceRenderingOff||
               macBraceLining.transform.parent!=macBrace.transform)return false;
            // The close lining has a natural open interval at the cut.
            // Neither side may reach past the actual outer rail seam.
            float seam=macBrace.localBounds.max.z;
            if(macBodyLining.localBounds.min.z<seam-.00005f||macBraceLining.localBounds.max.z>seam+.00005f||
               macBodyLining.GetComponent<MeshFilter>().sharedMesh!=MacInset(false,HasCloseMesh)||
               macBraceLining.GetComponent<MeshFilter>().sharedMesh!=MacInset(true,HasCloseMesh))return false;
            if(!ShoulderEnd(out var end))return false;
            var local=root.InverseTransformPoint(end);
            return Mathf.Abs(local.z-macBrace.localBounds.min.z)<.0005f;
        }
        Vector3 buttContact;
        bool measuredStock;
        void ReadStock(string id,Mesh mesh)
        {
            // Centres of the rear contact patches sampled in the scene's
            // millimetre grid. The imported heel, rather than the bounds of a
            // hidden prop, sets the distance to the shoulder.
            var contact=id switch{
                "mac10"=>new Vector2(-1.5f,38),"uzi"=>new Vector2(15,56),
                "spas12"=>new Vector2(0,-25),"m1897"=>new Vector2(0,-18),
                "m30drill"=>new Vector2(.6f,-9),"kar98k"=>new Vector2(-9,-28),
                "m16"=>new Vector2(-2,15),"mp5"=>new Vector2(9,24),
                "acr"=>new Vector2(2,12),"ak74u"=>new Vector2(-10,24),
                "akm"=>new Vector2(2,3),"auga3"=>new Vector2(13,-9),
                "awm"=>new Vector2(-6,-12),"barrett"=>new Vector2(4,22),
                "benellim4"=>new Vector2(-2,-22),"cheytac"=>new Vector2(.4f,25),
                "m60"=>new Vector2(0,34),"pecheneg"=>new Vector2(0,10),
                "fn2000"=>new Vector2(0,26),"scar"=>new Vector2(0,21),"mp7"=>new Vector2(0,40),
                "g11"=>new Vector2(0,69),"ffar"=>new Vector2(0,42),"remington"=>new Vector2(0,9),
                _=>Vector2.zero
            };
            if(contact.sqrMagnitude==0)return;
            measuredStock=true;
            buttContact=new Vector3(contact.x*.001f,contact.y*.001f,mesh.bounds.min.z);
        }
        internal bool ShoulderEnd(out Vector3 end){
            end=default;
            if(measuredStock){end=root.TransformPoint(buttContact);return true;}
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
            if((!selector&&!serviceSelector)||!(Glock||Pdw||Selective))return;
            selectorTravel=Mathf.MoveTowards(selectorTravel,Automatic?0:1,dt*10);
            float u=Mathf.SmoothStep(0,1,selectorTravel);
            if(FactoryScan){ModePose(u);return;}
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
        // Coordinates of the actual scanned top edge, in the original local
        // pose. The finger socket and visible shoe then rotate about one pin.
        Vector3? triggerCrown;
        Vector3 TriggerPivot(Vector3 fallback)=>triggerCrown??fallback;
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
        float aimTravel,cycleCarry;
        ValleyGunMotion patrolMotion;
        internal float CadencePeriod=>CycleTime;
        float lastPhase;
        internal float GripProgress=>lastPhase;
        internal float CycleProgress=>kick>0?Mathf.Clamp01(1-kick/CycleTime):1;
        int lastCount=-1;
        bool drawn,aimRequested;
        bool stoppingService,retractRound;
        internal bool StoppingService=>stoppingService;
        int drillLimit;
        void RequestStop(){
            if(stoppingService||reload<=0||!(Shotgun||SingleFeed))return;
            stoppingService=true;
            if(M30){
                int stages=CountBits(refillMask);
                float progress=Mathf.Clamp01((reload-.32f)/.51f)*stages;
                // A round almost home completes its seat. Earlier rounds come
                // back with the fingers, without touching either ammunition pool.
                drillLimit=Mathf.FloorToInt(progress+.38f);
                retractRound=progress>drillLimit;
            }else retractRound=reload<(field==Model700?.602f:field==19?.43f:.61f);
        }
        internal void InterruptService(){
            if(reload<=0&&lastPhase<=0)return;
            if(reload>0&&!npc&&owner&&owner.sound)owner.sound.Touch.Mark(WeaponId,ValleyTouchAudio.Event.ServiceInterrupted);
            if(BeltFed)ResetBeltPose();else if(FactoryScan)ReturnServiceParts();else RestoreMagazine();
            reload=lastPhase=loadLift=0;refillMask=0;
            stoppingService=retractRound=clipContinuation=false;
        }
        bool Tactical=>!Revolver&&reload>0&&ammo>0;
        internal float SlideTravel=>-slide.localPosition.z;
        // Capture before the rider camera moves to its shoulder position in LateUpdate.
        const float SightRange=80f;
        readonly RaycastHit[] sightHits=new RaycastHit[16];
        internal Vector3 SightPoint {get;private set;}
        internal Vector3 BoreForward=>(rimSpace?rimSpace:field==27&&barrelGroup?barrelGroup:root).forward;
        internal void ShowBoreFocus(Vector3 point)=>SightPoint=point;
        internal Vector2 SightDrift {get;private set;}
        Vector3 FitAim(Transform eye,float gait){
            var gear=owner.Equipment;
            var clock=gear.PostureTime;
            bool riding=owner.Bicycle;
            float pose=Ease(draw,.64f,1);
            if(riding){
                SightDrift=Vector2.zero;
                float stable=pose*(1-Raise(reload));
                var grip=Contact(false,true).Point;
                var target=gear.CycleHeading*Quaternion.Euler(gear.motion.Rotation*.68f+gear.motion.SwayAngles*.33f);
                var turn=Quaternion.Slerp(Quaternion.identity,target*Quaternion.Inverse(root.rotation),stable);
                root.rotation=turn*root.rotation;
                root.position=Vector3.Lerp(grip,gear.CycleReach(reload>0),pose)+turn*(root.position-grip);
                return root.forward;
            }
            float load=Scoped?Raise(reload):0;
            float pulse=Scoped?Window(1-kick/CycleTime,.125f,.22f,.76f,.94f):0;
            var breathing=gear.motion.Sight*(gear.GunBrace*(1-gear.EyeAlignment));
            var service=new Vector2(.0028f*Mathf.Sin(clock*9),.0046f*Mathf.Sin(clock*13+.7f));
            SightDrift=(breathing+service*(load+pulse))*aim*pose;
            var direction=eye.forward;
            if(aim>.001f){
                float span=2*Mathf.Tan((Scoped?ScopeFov:44)*.5f*Mathf.Deg2Rad);
                direction=(direction+eye.right*(owner.view.aspect*span*SightDrift.x)+eye.up*(span*SightDrift.y)).normalized;
                var turn=Quaternion.FromToRotation(eye.forward,direction);
                root.position=eye.position+turn*(root.position-eye.position);
                root.rotation=turn*root.rotation;
            }
            return direction;
        }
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
        // Capture only the bore choice at firing. The model may have cycled
        // to a second bore before LateUpdate seats the visible projectile.
        int lastBore;
        internal Vector3 LastLip=>rimSpace?rimSpace.TransformPoint(M30?drillRims[lastBore]:singleRim):Muzzle;
        Transform rimSpace;
        Vector3 singleRim;
        Vector3[] drillRims;
        internal Vector3 Muzzle=>kit!=null?root.position:rimSpace?
            rimSpace.TransformPoint(M30?drillRims[NextBore]:singleRim):field!=0?(field==27?barrelGroup:root).TransformPoint(0,.068f,Spec.tip):M30?DrillMuzzle:M1897?root.TransformPoint(0,.068f,.686f):M1887?root.TransformPoint(0,.068f,.571f):Shotgun?root.TransformPoint(0,.068f,.722f):Uzi?root.TransformPoint(0,.055f,.251f):Pdw?root.TransformPoint(0,.055f,.178f):M9?root.TransformPoint(0,.064f,.171f):Revolver?root.TransformPoint(0,.069f,.225f):root.TransformPoint(0,Glock?.064f:.065f,Glock?.151f:.199f);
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
                "Jacket"=>new Color(.79f,.38f,.17f),
                "Khaki"=>new Color(.58f,.565f,.43f),
                "EdgeTan"=>new Color(.475f,.457f,.346f),
                "OliveMetal"=>new Color(.32f,.32f,.265f),
                "Carbon"=>new Color(.115f,.115f,.102f),
                "SightDot"=>new Color(.68f,.88f,.48f),
                "Enamel"=>new Color(.82f,.80f,.61f),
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
                "Relief"=>new Color(.129f,.137f,.139f),
                "Inset"=>new Color(.15f,.155f,.156f),
                "Rubber" or "Bore" or "Ports"=>new Color(.052f,.048f,.047f),
                "Frame" or "Ribs"=>new Color(.125f,.133f,.15f),
                _=>new Color(.205f,.215f,.23f)};
            m.SetFloat("_Metallic",key=="Dark stamp"||key=="Etched"?.16f:key is "Khaki" or "EdgeTan" or "Grain" or "Walnut" or "Orange" or "Rubber" or "Dots" or "Dot" or "Enamel"?0:.55f);
            m.SetFloat("_Smoothness",key=="Rubber"?.24f:key=="BB"?.87f:key=="Chamber"?.63f:.42f);
            if(key=="Oiled walnut"){
                var grain=Resources.Load<Texture2D>("FieldArms/FAL_grain");
                m.color=grain?Color.white:new Color(.34f,.17f,.09f);
                if(grain)m.SetTexture("_BaseMap",grain);
                m.SetFloat("_Smoothness",.31f);
                m.SetFloat("_Metallic",0);
            }
            if(key=="Relief"){m.SetFloat("_Cull",0);m.SetFloat("_Smoothness",.29f);}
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
        static readonly bool stampedLayer=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--separate-stamps")>=0;
        static bool ProjectStamp(Material target){
            if(!target||stampedLayer)return false;
            var atlas=Resources.Load<Texture2D>("ScanArms/EagleEtch");
            if(!atlas)return false;
            target.SetTexture("_Etch",atlas);
            target.SetFloat("_EtchOn",1);
            return true;
        }
        internal static void ReviewSlideSurface(int mode){
            if(eagleSteel)eagleSteel.SetFloat("_ReviewSlide",mode);
            if(detailFlank)detailFlank.SetFloat("_ReviewSlide",mode);
        }
        MeshRenderer[] slideCasters;
        bool? worldShadow;
        void SlideShadows(){
            if(slideCasters==null)return;
            bool cast=viewpoint&&viewpoint.ThirdPerson;
            if(worldShadow==cast)return;
            worldShadow=cast;
            foreach(var part in slideCasters)if(part)
                part.shadowCastingMode=cast?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static readonly Dictionary<string,MeshFilter[]> scannedParts=new();
        MeshRenderer scannedScope,opticBacking;
        // Vertical headroom below the reticle, after the whole assembly has
        // turned about the grip. Project the oriented lens bounds rather
        // than an expanded world AABB. The upper hull at screen x=0 is the
        // lowest of the support lines parallel to the three projected axes.
        internal float CoverHeadroom(Transform eye,Quaternion turn,Vector3 grip,Vector3 shift){
            var lens=scannedScope?scannedScope:scopeBody;
            if(!lens||!lens.enabled||!lens.gameObject.activeInHierarchy)return 1;
            var box=lens.localBounds;
            var t=lens.transform;
            var origin=Quaternion.Inverse(eye.rotation);
            var basis=origin*turn;
            float Height(Bounds bounds){
                var center=origin*(grip+shift-eye.position)+basis*(t.TransformPoint(bounds.center)-grip);
                var x=basis*t.TransformVector(Vector3.right*bounds.extents.x);
                var y=basis*t.TransformVector(Vector3.up*bounds.extents.y);
                var z=basis*t.TransformVector(Vector3.forward*bounds.extents.z);
                float Limit(Vector3 edge){
                    if(Mathf.Abs(edge.x)<.00001f)return float.PositiveInfinity;
                    float slope=Mathf.Clamp(edge.y/edge.x,-4,4);
                    return center.y-slope*center.x+
                        Mathf.Abs(x.y-slope*x.x)+Mathf.Abs(y.y-slope*y.x)+Mathf.Abs(z.y-slope*z.x)
                        +.012f*Mathf.Sqrt(1+slope*slope);
                }
                var height=center.y+Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y)+.012f;
                height=Mathf.Min(height,Mathf.Min(Limit(x),Mathf.Min(Limit(y),Limit(z))));
                return height;
            }
            // On 29 the far 18 cm belong to a low rail sharing the glass
            // renderer. Both FBX cuts stop the glass before z=.300, with
            // all continuing triangles below .127. Keep both volumes, not
            // the empty space over the rail at the middle of the screen.
            if(field==29&&scannedScope&&box.max.z>.30f&&box.min.z<.30f){
                var rear=box;
                var rail=box;
                rear.max=new Vector3(box.max.x,box.max.y,.30f);
                rail.min=new Vector3(box.min.x,box.min.y,.30f);
                rail.max=new Vector3(box.max.x,Mathf.Max(box.min.y,.128f),box.max.z);
                return -Mathf.Max(Height(rear),Height(rail));
            }
            return -Height(box);
        }
        // Lateral distance to place the real forward corner of the optic
        // beside the eye. Bounds belong to the currently displayed mesh,
        // including when a simplified scan replaces the close model.
        internal float CoverShelf(Transform eye,Quaternion turn,Vector3 grip){
            var lens=scannedScope?scannedScope:scopeBody;
            if(!lens||!lens.enabled||!lens.gameObject.activeInHierarchy)return 0;
            var t=lens.transform;
            var box=lens.localBounds;
            var right=Quaternion.Inverse(turn)*eye.right;
            float extent=Mathf.Abs(Vector3.Dot(right,t.TransformVector(Vector3.right*box.extents.x)))+
                Mathf.Abs(Vector3.Dot(right,t.TransformVector(Vector3.up*box.extents.y)))+
                Mathf.Abs(Vector3.Dot(right,t.TransformVector(Vector3.forward*box.extents.z)));
            return extent-Vector3.Dot(right,t.TransformPoint(box.center)-grip);
        }
        internal MeshRenderer ReviewStamp {get;private set;}
        internal bool InspectionPlate(out Vector3 point){
            if(WeaponId==6){
                // Midpoint of the relief atlas on the sliding side panels.
                point=(slide?slide:root).TransformPoint(0,.052f,.106f);
                return true;
            }
            if(field==25&&ReviewStamp){
                point=ReviewStamp.transform.TransformPoint(ReviewStamp.localBounds.center);
                return true;
            }
            point=default;
            return false;
        }
        bool feedShowing;
        readonly System.Collections.Generic.List<MeshRenderer> feedInterior=new();
        void FitTips(string id)
        {
            // Match the exit to the front of the visible ring, including
            // off-axis scans and the three independent break-action bores.
            var parent=M30?slide:barrelGroup?barrelGroup:root;
            if(M30)drillRims=new Vector3[3];
            string ring="Ring_"+id+"_",well="Well_"+id+"_";
            int found=0;
            foreach(var trim in PartsFor("ScanArms/Tips")){
                bool bright=trim.name.StartsWith(ring,System.StringComparison.Ordinal);
                if(!bright&&!trim.name.StartsWith(well,System.StringComparison.Ordinal))continue;
                int i=trim.name[trim.name.Length-1]-'0';
                if(i<0||i>(M30?2:0))continue;
                var mesh=trim.sharedMesh;
                var node=Node(parent,(bright?"Rim ":"Throat ")+i,mesh,bright?"Orange":"Bore");
                node.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                if(!bright)continue;
                var bounds=mesh.bounds;
                var exit=bounds.center+Vector3.forward*bounds.extents.z;
                if(M30)drillRims[i]=exit;
                else singleRim=exit;
                found|=1<<i;
            }
            if(found!=(M30?7:1))return;
            rimSpace=parent;
            if(muzzleMist)muzzleMist.transform.position=Muzzle;
        }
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
                coat.color=BeltFed||FactoryScan?new Color(.94f,.94f,.93f):field is 22 or 25 or 26?new Color(.81f,.87f,.73f):
                    M30||M1897||M1887?new Color(.99f,.87f,.78f):new Color(.81f,.88f,.94f);
                coat.SetFloat("_Metallic",.27f);coat.SetFloat("_Smoothness",.38f);
                coat.SetFloat("_Cull",0);
                scannedFinishes[id]=coat;
            }
            if(BeltFed){FitBeltParts(id,parts,coat);return;}
            if(FactoryScan){FitServiceParts(id,parts,coat);return;}
            // Keep the original sockets, ammunition and control transforms for the pose solver.
            foreach(var old in root.GetComponentsInChildren<MeshRenderer>(true)){
                // Keep the count transforms. Only the uppermost pellet on the
                // registered insert can be exposed by a scan with a closed wall.
                if(old.name=="BB"&&!Long&&!Shotgun&&!Revolver&&old.transform.IsChildOf(mag)){
                    old.forceRenderingOff=true;
                    continue;
                }
                if(old.name=="Mag"&&field==19)continue;
                if(old.name=="Handle"&&Manual&&System.Array.Exists(parts,p=>p.name=="GripHandle")){
                    old.forceRenderingOff=true;
                    continue;
                }
                if(old.name is "BB" or "Hull" or "Brass" or "Primer" or "Case" or "Cap" or "Cup" or "Loader" or "Yoke" or "Gate" or "Switch" or "Latch" or "Handle" or "Cover" or "Selector")continue;
                if(old.name=="Trigger"&&System.Array.FindIndex(parts,v=>v.name=="Shoe")<0)continue;
                if(M30&&old.name is "Orange" or "RearShoe" or "Leaf")continue;
                if(old.name=="Hammer"&&(M9||Revolver||id=="deagle"))continue;
                if(Revolver&&old.name=="Drum")continue;
                old.forceRenderingOff=true;
            }
            FitTips(id);
            if(M30&&rimSpace&&slide.Find("Orange") is Transform previous&&previous.TryGetComponent<MeshRenderer>(out var oldRing))
                oldRing.forceRenderingOff=true;
            if(id=="deagle"&&!eagleSteel){
                var flank=Resources.Load<Shader>("ScanArms/Flank");
                if(flank&&flank.isSupported){
                    eagleSteel=new Material(flank){mainTexture=coat.mainTexture,color=coat.color};
                    eagleSteel.SetFloat("_Metallic",.27f);eagleSteel.SetFloat("_Smoothness",.38f);
                    if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp){
                        float w=urp.mainLightShadowmapResolution,h=urp.shadowCascadeCount==2?w*.5f:w;
                        if(w>0)eagleSteel.SetVector("_EngravingAtlas",new Vector4(1f/w,1f/h,w,h));
                    }
                }
            }
            var returns=PartsFor("ScanArms/Linings");
            var fixedInset=Mac?MacInset(false,false):null;
            var wireInset=Mac?MacInset(true,false):null;
            foreach(var part in parts){
                if(part.name=="Clip"&&(field is 20 or 25)&&FitSplitCollar(id,coat))continue;
                var holder=part.name switch{
                    "Moving" or "BoltFace"=>slide,"Top"=>chargingHandle?chargingHandle:slide,
                    "GripHandle"=>handle,
                    "Clip"=>mag,"Shoe"=>trigger,"Tube"=>barrelGroup,
                    "Rotor"=>root.Find("Swing arm/Drum"),"Linkage"=>lever,"PumpGrip"=>pump,
                    "Safety"=>M30?slide:barrelGroup?barrelGroup:root,_=>root};
                // After the stock split, use the heel of the wire, never
                // the new end of the receiver. Independent of import order.
                if(part.name=="Rear"||part.name=="WireStock"||
                   part.name=="Shell"&&(Pdw||field==25)&&(!Mac||!macBrace))ReadStock(id,part.sharedMesh);
                var t=Node(holder?holder:root,"Scan "+part.name,part.sharedMesh,"Slide");
                if(part.name=="Shoe"){
                    var b=part.sharedMesh.bounds;
                    triggerCrown=new Vector3(b.center.x,b.max.y,b.center.z);
                }
                if(part.name=="Clip"&&!Long){
                    // Scan vertices are in receiver space. Cancel the authored
                    // seating transform once; the full reload remains relative.
                    var seated=SeatedMagazine(WeaponId);
                    t.localRotation=Quaternion.Inverse(seated.rotation);
                    t.localPosition=t.localRotation*-seated.position;
                }
                if(part.name=="Rotor")t.localPosition=new Vector3(0,-.056f,-.045f);
                var r=t.GetComponent<MeshRenderer>();
                r.sharedMaterial=part.name=="Safety"&&!rimSpace?Finish("Orange"):id=="deagle"&&eagleSteel?eagleSteel:coat;
                if(part.name=="Glass")scannedScope=r;
                if(Mac&&part.name=="WireStock"){
                    macBrace=r;
                    r.enabled=npc||viewpoint&&viewpoint.ThirdPerson;
                }
                if(part.name=="GripHandle")authoredKnob=true;
                // The recessed back and cut edges belong to the moving
                // part, in the same local coordinates as the original scan.
                // On the MAC the original combined lining extends behind
                // the first-person cut. Keep both parts in their own frames
                // and substitute only when the complete pair is available.
                if(fixedInset&&wireInset&&(part.name is "Shell" or "WireStock")){
                    bool wire=part.name=="WireStock";
                    var inset=Node(t,"Recess "+part.name,wire?wireInset:fixedInset,"Relief");
                    var panel=inset.GetComponent<MeshRenderer>();
                    panel.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    panel.enabled=r.enabled;
                    if(wire)macBraceLining=panel;
                    else macBodyLining=panel;
                    continue;
                }
                string rim=id+"_"+part.name;
                foreach(var fill in returns)if(fill.name==rim){
                    var lining=Node(t,"Recess "+part.name,fill.sharedMesh,"Relief");
                    var face=lining.GetComponent<MeshRenderer>();
                    face.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    if(part.name=="Glass")opticBacking=face;
                    break;
                }
            }
            if(id=="deagle"){
                bool etched=ProjectStamp(eagleSteel);
                if(!etched)foreach(var glyph in PartsFor("ScanArms/EagleDetail")){
                    var text=glyph.name is "Legend" or "Calibre";
                    if(!text&&eagleSteel)continue;
                    var engraving=Node(slide,glyph.name,glyph.sharedMesh,text?"Dark stamp":"Slide");
                    var surface=engraving.GetComponent<MeshRenderer>();
                    if(!text)surface.sharedMaterial=coat;
                    surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else {
                // The relief matches the individual scan, including its curvature.
                // Use the same socket as the metal underneath it during cycling.
                foreach(var glyph in PartsFor("ScanArms/Legends")){
                    bool frame=M9&&glyph.name=="M9Frame",gauge=M1897&&glyph.name=="W97Gauge";
                    if(glyph.name!=label&&!frame&&!gauge)continue;
                    Transform socket=frame||gauge?root:M1897?pump:Glock||M9||M30?slide:root;
                    var stamp=Node(socket?socket:root,"Stamp "+glyph.name,glyph.sharedMesh,
                        field==25||Revolver?"Dark stamp":"Etched");
                    // On 21 the long strokes span a convex seam. Their
                    // vertices clear both meshes but the triangle interiors
                    // clip the higher-detail flank. Keep the approved outline.
                    if(field==21&&glyph.name=="MP5")
                        stamp.localPosition=Vector3.right*(Mathf.Sign(glyph.sharedMesh.bounds.center.x)*.00018f);
                    var r=stamp.GetComponent<MeshRenderer>();
                    if(!frame&&!gauge)ReviewStamp=r;
                    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            IndexCloseRenderer(id);
            if(!npc)Debug.Log($"SCAN {id} parts={parts.Length}");
        }
        void ScanVisibility(){
            // Rear includes the receiver and grip on the scans. It has to stay
            // joined to the main mesh while turning the item towards the camera.
            if(macBrace){
                bool show=npc||viewpoint&&viewpoint.ThirdPerson;
                macBrace.enabled=show;
                if(macBraceLining)macBraceLining.enabled=show;
            }
            if(scannedScope){
                bool visible=npc||SightAlignment<.90f||viewpoint&&viewpoint.ThirdPerson;
                scannedScope.enabled=visible;
                if(opticBacking)opticBacking.enabled=visible;
            }
        }
        internal ValleyEagle(ValleyPlayer player,Transform parent,bool patrol=false,bool glock=false,bool revolver=false,bool m9=false,bool mac=false,bool uzi=false,bool spas=false,bool m1887=false,bool m1897=false,bool m30=false,int model=0)
        {
            field=model;M30=m30;M1897=m1897;Spas=spas;M1887=m1887;Mac=mac;Uzi=uzi;M9=m9;Revolver=revolver;Glock=glock;Automatic=glock||Pdw||Selective||BeltFed;
            rounds=new Transform[Capacity];
            var asset=field==28?"Spas":Long?"Uzi":M30?"M30":M1897?"M1897":M1887?"M1887":Shotgun?"Spas":Uzi?"Uzi":Pdw?"Mac10":M9?"M9":Revolver?"Revolver":Glock?"Glock":"Eagle";
            owner=player;npc=patrol;rigScale=parent.lossyScale.x;
            if(field is >=30 and <=32){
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
            if(BeltFed||FactoryScan)trigger=Node(root,"Trigger motion");
            else foreach(var mesh in PartsFor(field!=0?"FieldArms/"+Spec.asset:asset+"/"+asset)){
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
                if(field==18&&key=="Orange"){
                    var lip=mesh.sharedMesh.bounds;
                    rimSpace=t;singleRim=lip.center+Vector3.forward*lip.extents.z;
                }
                if(Shotgun&&key=="StockHole")stockDetail=t.GetComponent<MeshRenderer>();
                if((Shotgun||Pdw||Long||M30)&&key=="Stock"){
                    shoulderLoop=t.GetComponent<MeshRenderer>();
                    if(!npc)viewpoint=owner.GetComponent<ValleyYunmi>();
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
            // Fit the visible BB and follower only once the actual magazine is in place.
            if(Revolver)cylinder=new Cylinder(this);
            else if(!Shotgun&&!Long)for(int i=0;i<Capacity;i++){
                rounds[i]=Node(mag,"BB",pellet);
                rounds[i].localScale=Vector3.one*(Uzi?.82f:Pdw?.98f:M9?.91f:Glock?1f:.52f);
                rounds[i].localPosition=new Vector3(0,FeedTop-(i+.5f)*Pitch,.021f);
            }
            sound=root.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;if(patrol)ValleyAudio.Space(sound,100,true);else ValleyAudio.NearMic(sound);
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
            if(BeltFed){
                gas.transform.localPosition=field==M60?new Vector3(.034f,.079f,.052f):new Vector3(-.038f,.076f,.163f);
                if(field==Pecheneg)gas.transform.localRotation=Quaternion.LookRotation(new Vector3(-.85f,1,.14f));
            }
            var cone=gas.shape;cone.radius=.006f;cone.angle=30;
            if(M1887)gas.transform.localRotation=Quaternion.LookRotation(Vector3.up);
            if(Shotgun)BuildShotgun();
            if(M30)BuildDrill();
            if(Mac&&!npc&&!viewpoint)viewpoint=owner.GetComponent<ValleyYunmi>();
            FitScan(label);
            if(!BeltFed&&!FactoryScan)AttachMagazineInsert();
            AttachOpticTrim();
            if(Long&&!BeltFed&&!FactoryScan&&field!=19)BuildFieldMagazine();
            if(!npc&&label=="Eagle"){
                viewpoint=owner.GetComponent<ValleyYunmi>();
                // Near-camera parts share a very coarse world shadow texel. Keep
                // scene shadows on the scan without projecting the slide onto itself.
                slideCasters=System.Array.FindAll(root.GetComponentsInChildren<MeshRenderer>(true),
                    r=>r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.On);
                SlideShadows();
            }
            Reset();
        }
        internal void Reset(){coverOpen=0;kit?.Clear();ammo=Capacity;reserve=kit!=null?0:Capacity*3;if(M30){Live=7;fired=0;pocketRifle=3;RifleMode=false;}Hide();queuedCases=0;cylinder?.Reset();}
        internal float Press=>M1897?1-Ease(CycleTime-kick,.14f,.36f):Mathf.Clamp01(kick*12);
        internal void Hide(){
            posedCycle=1;
            ClearBurst();
            kit?.Hide();InterruptService();patrolMotion=default;aimTravel=cycleCarry=0;draw=aim=reload=kick=lastPhase=0;drawn=aimRequested=false;
            if(Shotgun){LeverOpen=0;cycling=closing=false;reach=loadLift=0;ResetHulls();mag.gameObject.SetActive(false);}
            if(M30)DrillHide();
            if(Long){supportReach=boltReach=handLoad=0;}
            if(BeltFed)ResetBeltPose();
            if(FactoryScan)StoreServiceGun();
            root.gameObject.SetActive(false);
        }
        internal int EndReports {get;private set;}
        internal int EmptyLocks {get;private set;}
        int patrolRounds;
        void Cue(string k){
            // Cull remote mechanical layers before allocating voices outside source range.
            if(npc&&owner&&owner.view&&(owner.view.transform.position-root.position).sqrMagnitude>110*110)return;
            double cueStart=npc?Time.realtimeSinceStartupAsDouble:0;
            // One attack per actual shot, even for automatic fire. Keep the GBB valve underneath.
            string key=k switch{
                "Single"=>"Rifle",
                "Vent" when Shotgun=>"Scatter",
                "Vent" when Pdw||field is 21 or MP7=>"Auto",
                "Vent" when field==TEC9=>"Light",
                "Vent" when Long=>"Rifle",
                "Vent"=>"Light",
                "Pump"=>"Pump",
                "Eject"=>"Eject",
                "Latch" or "Seat" or "Rack" or "Draw"=>k,
                _=>null
            };
            int slot=field!=0?field:M30?15:M1897?14:M1887?13:Spas?12:Uzi?11:Mac?10:M9?9:Revolver?8:Glock?7:6;
            var tone=ValleyAudio.ToneFor(slot);
            bool shot=k=="Vent"||k=="Single";
            int take=k switch{
                "Vent"=>tone.attack,"Single"=>0,"Seat"=>tone.seat,"Rack"=>tone.rack,
                "Latch"=>tone.latch,"Pump"=>M1887?1:2,"Eject"=>M30?0:1,
                "Draw"=>tone.pitch<1?0:1,_=>-1
            };
            var audio=owner.sound;
            var sample=key!=null&&audio?audio.ActionClip(key,take):null;
            if((k=="Seat"||k=="Rack"||k=="Pump")&&audio){
                var coat=npc?mechanism:owner.exposure;
                if(coat)audio.GritLayer(coat.GunFinish,sound,k!="Seat");
            }
            bool profile=slot is 20 or 22 or 23 or G11 or FFAR;
            bool covered=(profile||shot&&slot is (19 or 26 or 27 or 29 or Model700))&&audio&&audio.CoveredReport(root.position);
            // Fire() cues the report before the player's ammo-- or the
            // patrol's remaining--. By the time the slide seats the count
            // is zero. The return cue belongs to that separate phase.
            int available=npc?patrolRounds:ammo;
            bool terminal=shot?available==1:k=="Rack"&&available==0;
            bool slideStop=slot is 6 or 9;
            var foley=audio?audio.FoleyLayer(slot,k,shots,covered,terminal):null;
            var layer=foley?foley:field!=0&&audio?audio.FieldLayer(tone.body,k):null;
            if(!layer)clips.TryGetValue(k,out layer);
            sound.pitch=tone.pitch*(1+.013f*Mathf.Sin(2.39f*shots+Time.time*19));
            float attack=ThreeShot?(field==G11?.464f:.613f):Automatic?.58f:.86f-tone.gas*.48f;
            bool accented=profile&&foley;
            if(accented&&shot)attack*=slot==22?.62f:.73f;
            if(foley&&shot){
                if(slideStop)attack*=.69f;
                if(slot is 12 or 13 or 14 or 28)attack*=.83f;
            }
            float handling=k=="Draw"?.32f:accented?.36f:.49f;
            if(!npc&&audio)audio.Touch.Cue(slot,k=="Lift"?"LiftBolt":k,audio.ListenerSheltered,terminal);
            if(sample){
                float level=npc||!audio?1:audio.Touch.Register(0,sample,k);
                if(level>0)sound.PlayOneShot(sample,(shot?attack:handling)*level);
            }
            if(layer&&layer!=sample){
                float gain=k=="Fabric"?(Automatic?.24f:.30f):!sample?(shot?1:.7f):shot?tone.gas*(Automatic?.74f:1):k=="Draw"?.14f:foley?.30f:.21f;
                if(profile&&k=="Fabric")gain*=.80f;
                if(foley&&slot==14&&k is ("Pump" or "Rack"))gain=.40f;
                if(foley&&shot&&slot is (19 or 26 or 27 or 29))gain=covered?.24f:.30f;
                if(k=="Spill"&&foley)gain=.36f; // The ejector precedes individual brass contacts.
                if(accented&&sample)
                    gain=shot?(slot==22?.50f:.44f)*(Automatic?1:1.12f):covered?.46f:.40f;
                if(foley&&shot&&slot is (12 or 13 or 14 or 28))gain=.225f;
                if(foley&&BeltFed&&shot)gain=Pouch?.465f:.437f;
                if(foley&&k is ("Lift" or "SlideOut" or "Strip"))gain=k=="Strip"?.29f:.335f;
                if(foley&&k=="Rack"&&slot is (7 or 11 or 19 or 26 or 29))gain=.44f;
                if(foley&&shot&&slot==20&&!covered)gain=(shots&1)==0?.225f:.296f;
                if(foley&&shot&&slot is (21 or 24))gain=terminal?.34f:.205f;
                if(foley&&slideStop&&shot)gain=terminal?.465f:.264f;
                if(foley&&slideStop&&terminal){
                    if(shot)EndReports++;
                    else{EmptyLocks++;gain=.321f;}
                }
                float level=npc||!audio?1:audio.Touch.Register(1,layer,k);
                if(level>0)sound.PlayOneShot(layer,gain*level);
                if(accented&&!npc&&k=="Rack"&&audio.ReviewRifleShelter.HasValue)
                    audio.ReviewRifleRacks++;
            }
            if(!npc&&audio&&audio.ReviewGunAudio)
                Debug.Log($"WEAPON CUE slot={slot} event={k} take={(sample?sample.name:"-")} layer={(foley?"FieldFoley":tone.body)}/{(layer?layer.name:"-")} pitch={sound.pitch:F3} present={(sample||layer)}");
            if(npc&&Time.realtimeSinceStartupAsDouble-cueStart>.025)
                Debug.LogWarning($"CUE HITCH {k} ms={(Time.realtimeSinceStartupAsDouble-cueStart)*1000:F1}");
        }
        internal void Reload(){
            if(burstRemaining>0||draw<=.6f||reload>0||ammo>=Capacity||reserve<=0)return;
            if(M30){if(kick>0)return;PlanDrill();if(refillMask==0)return;}
            if(Shotgun&&kick>(M1887||M1897?.095f:.21f))return;
            if(Long&&!BeltFed&&kick>0)return;
            stoppingService=retractRound=false;drillLimit=3;
            reload=.001f;
            if(Long){emptyStart=ammo==0;clipContinuation=false;return;}
            if(Shotgun)return;
        }
        static float Ease(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Raise(float t)=>Ease(t,0,.2f)*(1-Ease(t,.79f,1));
        void Feed(Transform[] rounds,Transform follower,Transform spring,int count)
        {
            for(int i=0;i<Capacity;i++)rounds[i].gameObject.SetActive(i<count);
            if(insertView){
                var floor=feedMouth-Vector3.up*(feedStroke+.005f);
                follower.localPosition=feedMouth-Vector3.up*(count*InsertPitch+FollowerHalf);
                spring.localPosition=floor;
                spring.localScale=new Vector3(1,(follower.localPosition.y-FollowerHalf-floor.y)/.098f,1);
                return;
            }
            float y=FeedTop-count*Pitch-FollowerHalf;
            follower.localPosition=new Vector3(0,y,.0195f);
            spring.localPosition=new Vector3(0,SpringBase,.0195f);
            spring.localScale=new Vector3(1,(y-FollowerHalf-SpringBase)/.098f,1);
        }

        float MagazineOut=>UnlatchAt(WeaponId);
        float MagazineIn=>SeatAt(WeaponId);
        internal void Magazine(int count,float t)
        {
            if(count!=lastCount){
                lastCount=count;
                Feed(rounds,follower,spring,count);
            }
            PoseMagazine(t);
        }
        float PalmHeight=>Uzi?-.067f:Pdw?-.083f:-.045f;
        void Animate(float dt,int count,float t)
        {
            posedCycle=CycleProgress;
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
            hingePoint=TriggerPivot(hingePoint);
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
                if(!npc&&lastPhase<MagazineIn-.038f&&t>=MagazineIn-.038f)owner.sound.Touch.Cue(WeaponId,"Press");
                if(lastPhase<MagazineIn&&t>=MagazineIn)Cue("Seat");
                if(!npc&&lastPhase<MagazineIn+.032f&&t>=MagazineIn+.032f)owner.sound.Touch.Cue(WeaponId,"Settle");
                if(!Tactical&&lastPhase<.805f&&t>=.805f)Cue("Rack");
            }
            lastPhase=t;
            Magazine(t>.455f?(npc?Capacity:Mathf.Min(Capacity,count+reserve)):count,t);
            kick=Mathf.Max(0,kick-dt);
        }
        internal void Advance(float dt,bool show,bool fire,bool ads,float gait,bool held=false)
        {
            draw=Mathf.MoveTowards(draw,show?1:0,dt*4.3f*(show&&owner?owner.PhoneDrawRate:1));
            root.gameObject.SetActive(draw>0);
            if(draw==0){Hide();return;}
            SlideShadows();
            if(kit!=null){
                root.localPosition=new Vector3(0,-.33f*(1-draw),0)/rigScale;
                root.localRotation=Quaternion.identity;
                var eye=owner.view.transform;
                bool cycleCast=field==30&&owner.Bicycle&&!npc;
                var velocity=eye.forward*16+Vector3.up*2;
                if(cycleCast){
                    // The firearm presentation parent is already offset.
                    // This one-handed prop defines its own sweep from the eye.
                    root.SetPositionAndRotation(eye.position-eye.up*(.235f*(1-draw)),eye.rotation);
                    velocity+=owner.Bicycle.Body.linearVelocity;
                }
                SightPoint=eye.position+eye.forward*18;
                if(kit.Step(dt,fire&&draw>.9f,held,ads,velocity,gait))shots++;
                ammo=kit.stock;
                return;
            }
            owner.Equipment.PrepareShot(0,true);
            if(!drawn){Cue("Draw");drawn=true;}
            if(reload>0){
                if(fire)RequestStop();
                fire=false; // The click belongs to service even on the final frame.
            }
            if(Shotgun)PrepareSpread();
            else if(Long&&reload>0){
                float amount=dt*DragAt(reload)/ChangeSeconds;
                if(retractRound){
                    reload=Mathf.Max(0,reload-amount*1.65f);
                    if(field!=Model700&&reload<.245f)clipContinuation=false;
                }else reload+=amount;
                if(reload>=1){
                    int n=Mathf.Min(reserve,SingleFeed?1:Capacity-ammo);
                    ammo+=n;reserve-=n;
                    clipContinuation=SingleFeed&&ammo<Capacity&&reserve>0&&!stoppingService;
                    reload=clipContinuation?.001f:0;
                }
            }
            else if(reload>0){
                reload+=dt*DragAt(reload)/(Pdw?(Tactical?1.82f:2.02f):Revolver?2.65f:M9?(Tactical?1.65f:1.91f):Glock?(Tactical?1.57f:1.72f):(Tactical?1.70f:1.86f));
                if(reload>=1){int n=Mathf.Min(reserve,Capacity-ammo);ammo+=n;reserve-=n;reload=0;}
            }
            // Controls.aim is the rising edge of RMB, just like the other weapons.
            if(!show)aimRequested=false;
            else if(ads)aimRequested=!aimRequested;
            float raiseRate=BeltFed?(field==M60?3.62f:3.92f):Scoped?4.6f:Shotgun?4.94f:Long?5.35f:Pdw?6.14f:6.44f;
            bool raise=aimRequested&&((Scoped&&!SeriesGun)||reload==0)&&show&&(!owner||owner.StrikeWeight<=0);
            aimTravel=Mathf.MoveTowards(aimTravel,raise?1:0,dt*raiseRate*(raise?1:1.11f));
            aim=Mathf.SmoothStep(0,1,aimTravel);
            var t=reload;
            float lift=Raise(t);
            if(Long)FieldPose(t,gait);
            else if(M30){DrillPose(gait,dt);t=reload;}
            else if(Shotgun){ShotgunPose(gait,dt,fire);t=reload;}
            else if(Revolver)RevolverPose(t);
            else if(Pdw){
                // Keep the shoulder loop behind the first-person sight plane.
                ScanVisibility();
            if(shoulderLoop)shoulderLoop.enabled=viewpoint&&viewpoint.ThirdPerson;
                var rest=Uzi?new Vector3(.063f+.002f*Mathf.Sin(gait),-.132f+.003f*Mathf.Cos(gait),.324f):new Vector3(.052f+.003f*Mathf.Sin(gait),-.128f+.003f*Mathf.Cos(gait),.354f);
                var pos=Vector3.Lerp(rest,Uzi?new Vector3(0,-.097f,.336f):new Vector3(0,-.099f,.378f),aim);
                float tilt=Ease(t,.16f,.37f)*(1-Ease(t,.57f,.77f));
                pos+=new Vector3(.049f,.077f,-.012f)*lift+new Vector3(.012f,-.028f,.028f)*tilt;
                pos+=new Vector3(.049f,-.32f,0)*(1-draw);
                root.localPosition=pos/rigScale;
                root.localRotation=Quaternion.Euler(-6*(1-aim)-21*lift-12*tilt-25*(1-draw),
                    -10*(1-aim)-30*lift+27*tilt,(Uzi?28:19)*lift-(Uzi?59:48)*tilt);
            }
            else if(M9){
                // The wrist rolls outward first, then dips to meet the support hand.
                var rest=new Vector3(.041f+.003f*Mathf.Sin(gait),-.119f+.002f*Mathf.Cos(gait),.437f);
                var pos=Vector3.Lerp(rest,new Vector3(0,-.080f,.405f),aim);
                float meet=Ease(t,.43f,.62f)*(1-Ease(t,.68f,.82f));
                pos+=new Vector3(.045f,.091f,-.031f)*lift+new Vector3(-.012f,-.015f,.012f)*meet;
                pos+=new Vector3(.052f,-.32f,-.11f)*(1-draw);
                root.localPosition=pos/rigScale;
                root.localRotation=Quaternion.Euler(-6*(1-aim)-25*lift+9*meet-30*(1-draw),
                    -5*(1-aim)-31*lift+11*meet,16*lift-12*meet);
            }
            else{
            var pos=Glock?Vector3.Lerp(new Vector3(.028f,-.116f,.43f),new Vector3(0,-.077f,.388f),aim):
                Vector3.Lerp(new Vector3(.034f,-.126f,.435f),new Vector3(0,-.089f,.425f),aim);
            pos+=new Vector3(.004f*Mathf.Sin(gait),.002f*Mathf.Cos(gait),0)*(1-aim);
            pos+=(Glock?new Vector3(.027f,.109f,-.026f):new Vector3(.078f,.125f,-.046f))*lift;
            pos+=new Vector3(.06f,-.35f,-.12f)*(1-draw);
            root.localPosition=pos/rigScale;
            root.localRotation=Quaternion.Euler(-6*(1-aim)-lift*(Glock?31:23)-28*(1-draw),-lift*(Glock?55:47)-4*(1-aim),lift*(Glock?18:32));
            }
            var cam=owner.view.transform;
            // Resolve once, before a shot or the orbit camera can move any colliders.
            var heldTurn=root.rotation;
            if(!owner.Bicycle){
                RegisterSight();
                var equipped=owner.Equipment;
                bool optic=Scoped&&!owner.FitThirdPersonShot;
                float amount=draw*(1-Raise(reload));
                equipped.motion.Pose(root,rigScale,amount,aim,equipped.GunBrace,optic);
            }
            var wristTurn=root.rotation*Quaternion.Inverse(heldTurn);
            var aimAxis=FitAim(cam,gait);
            float hipFit=owner.Equipment.GroundGun&&t==0?Ease(draw,.79f,.985f)*(1-Ease(aim,.1f,.87f)):0;
            if(hipFit>0)aimAxis=Quaternion.Slerp(Quaternion.identity,wristTurn,hipFit)*aimAxis;
            if(owner.ScoutArmed)
                owner.Car.FoldPassengerGrip(root,owner.Equipment,cam,aimAxis,draw,aim*(1-Raise(t)),Long||M30||Shotgun);
            var aimFrom=owner.Bicycle?Muzzle:cam.position;
            SightPoint=Trace(aimFrom,aimAxis,SightRange,out var hit)
                ?hit.point:aimFrom+aimAxis*SightRange;
            if(hipFit>0){
                // Preserve the spring motion and rotate the entire assembly
                // before either hand samples its contact. The exit itself
                // follows the visible bore, even at an obstructed corner.
                var tip=Muzzle;
                var focus=Vector3.Dot(SightPoint-tip,aimAxis)>.25f?SightPoint:aimFrom+aimAxis*SightRange;
                ValleyEquipment.PointBore(root,owner.Equipment.MainHand.Point,tip,BoreForward,focus,hipFit);
            }
            bool continuous=show&&held&&Automatic&&t==0&&draw>=.99f;
            if(!continuous)cycleCarry=0;
            bool ready=show&&draw>=.99f&&t==0;
            if(ThreeShot){
                fire=PlayerBurst(ready,fire,held);
            }
            while(ready&&fire&&(ThreeShot||kick<=0)){
                if(ammo==0||M30&&(Live&(1<<NextBore))==0){owner.sound.Touch.Cue(WeaponId,"Dry");Reload();}
                else{
                    if(M30)lastBore=NextBore;
                    LastShot=new Ray(Muzzle,owner.Equipment.FreeBore?BoreForward:SightPoint-Muzzle);
                    var shot=Fire(LastShot.direction,null);
                    // Keep the fraction of the preceding update that elapsed
                    // after the old cycle ended. Never fire early on a new press.
                    if(continuous)kick=Mathf.Max(0,kick-cycleCarry);
                    var clearance=Muzzle-cam.position;
                    if(!owner.Equipment.SeatAtPose&&Trace(cam.position,clearance.normalized,clearance.magnitude,out var wall)){
                        shot.Obstructed(wall);
                        if(Shotgun&&!(M30&&RifleMode))for(int i=1;i<spread.Length;i++)spread[i].Obstructed(wall);
                    }
                    ammo--;
                }
            if(!ThreeShot||burstRemaining==0||burstDelay>.000001f||ammo==0)break;
            }
            if(ThreeShot)burstDelay-=dt;
            float remaining=kick;
            Animate(dt,ammo,t);
            cycleCarry=0;
            if(continuous&&remaining>0&&kick<.000001f){
                cycleCarry=Mathf.Clamp(dt-remaining,0,CycleTime*.85f);
                kick=0;
            }
        }
        internal ValleyToyCar Fire(Vector3 direction,ValleyCharacterDemo shooter)
        {
            var shot=Launch(direction,shooter,0);
            if(M30)DrillShot(direction,shooter);
            else if(Shotgun)Scatter(direction,shooter);
            bool impulse=field!=G11||burstRemaining<=1;
            if(ThreeShot&&burstRemaining>0){
                burstRemaining--;
                burstDelay+=burstRemaining>0?CycleTime:field==G11?.212f:.236f;
            }
            if(shooter){
                if(impulse)patrolMotion.Pulse(WeaponId,M30&&RifleMode);
                if(impulse)shooter.shotMotion.Pulse(ValleyGunFeel.For(WeaponId),M30&&RifleMode);
            }else if(!npc&&impulse)owner.Equipment.Recoil(M30&&RifleMode);
            if(ServiceGun||field is FFAR or Model700)pendingCase=true;
            kick=CycleTime;shots++;Cue(M30&&RifleMode?"Single":"Vent");if(Revolver)Cue("Index");if(field!=G11)gas.Emit(Pdw||field is MP7 or TEC9?4:M9?6:Glock?7:11);
            return shot;
        }
        // Fictional BB settings for the field props, not firearm specifications.
        internal (float speed,float drag) PelletProfile {
            get {
                if(M30&&RifleMode)return (86,.0038f);
                if(Shotgun)return (field==28?71:M1897?65:M1887?62:M30?67:69,.0068f);
                if(BeltFed)return field==M60?(83f,.0041f):(85f,.0043f);
                if(SeriesGun)return field switch{G11=>(87,.00412f),FFAR=>(82,.0044f),_=>(95,.00348f)};
                if(ServiceGun)return field switch{FN2000=>(83,.00435f),SCAR=>(86,.0041f),MP7=>(78,.00485f),_=>(71,.00545f)};
                if(field>=FirstField&&field<=29)return field switch{
                    18=>(86,.0042f),19=>(90,.0037f),20=>(85,.0043f),21=>(76,.0052f),
                    22=>(84,.0044f),23=>(79,.0049f),24=>(82,.0045f),25=>(83,.0044f),
                    26=>(94,.0035f),27=>(96,.0033f),_=>(95,.0034f)
                };
                return Uzi?(75,.0051f):Mac?(72,.0054f):Glock?(68,.0057f):
                    M9?(70,.0056f):Revolver?(71,.0053f):(74,.005f);
            }
        }
        internal Collider AlignRay(Vector3 origin,Vector3 axis,ValleyToyCar projectile,RaycastHit? stop){
            LastShot=new Ray(origin,axis);
            var eye=owner.view.transform.position;
            var toExit=origin-eye;
            if(!Trace(eye,toExit.normalized,toExit.magnitude,out var hit)){
                if(!stop.HasValue)return null;
                hit=stop.Value;
            }
            projectile.Obstructed(hit);
            return hit.collider;
        }
        ValleyToyCar Launch(Vector3 direction,ValleyCharacterDemo shooter,int color)
        {
            var profile=PelletProfile;
            var shot=owner.Equipment.SpawnMarble(color,Muzzle,direction.normalized*profile.speed,profile.drag,1,shooter!=null);
            if(!shooter&&!npc)owner.Equipment.TrackExit(rimSpace?rimSpace:field==27&&barrelGroup?barrelGroup:root,Muzzle,LastShot.direction,SightPoint,shot);
            shot.SourceWeapon=WeaponId;shot.MatchOwner=shooter;
            shot.GetComponent<MeshFilter>().sharedMesh=pellet;
            shot.GetComponent<MeshRenderer>().sharedMaterial=Finish("BB");
            foreach(Transform child in shot.transform)child.gameObject.SetActive(false);
            shot.transform.localScale=Vector3.one;
            return shot;
        }
        internal void Patrol(float dt,Vector3 anchor,Quaternion turn,float t,int count)
        {
            if(ThreeShot)PatrolBurstStep(dt,t);
            patrolRounds=count;
            draw=1;root.gameObject.SetActive(true);
            patrolMotion.Step(WeaponId,dt,0,0,0);
            float support=1-Raise(t);
            anchor+=turn*((patrolMotion.Setback*.73f+patrolMotion.SwayOffset)*support);
            turn*=Quaternion.Euler((patrolMotion.Rotation*.85f+patrolMotion.SwayAngles)*support);
            if(Long){
                emptyStart=count==0;
                root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(ReloadAttitude(t)*.81f));
                Animate(dt,count,t);return;
            }
            if(Shotgun){
                PrepareSpread();
                float lift=Raise(t);
                if(M30){
                    if(t==0&&count>0)SelectBore(ShotCount==0);
                    root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-25*lift,-15*lift,16*lift));
                }
                else if(M1897){
                    lift=Ease(t,0,.055f)*(1-Ease(t,.956f,1));
                    root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-47*lift,-8*lift,-69*lift));
                }
                else if(M1887)root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-24*lift,-15*lift,-28*lift));
                else if(field==28)root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-25*lift,-14*lift,-52*lift));
                else root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-32*lift,-12*lift,72*lift));
                Animate(dt,count,t);
                return;
            }
            root.SetPositionAndRotation(anchor,turn*Quaternion.Euler(-(Glock?32:24)*Raise(t)-(Revolver?38*Ease(t,.14f,.28f)*(1-Ease(t,.38f,.53f)):0),-(M9?41:24)*Raise(t),(M9?24:29)*Raise(t)));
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
                if(M9)target=root.TransformPoint(side*.016f,-.009f,-.046f);
                else if(!Glock)target=root.TransformPoint(side*.021f,-.008f,-.042f);
                else if(Glock)target=root.TransformPoint(side*.026f,-.011f,-.032f);
            }
            if(Pdw)target=root.TransformPoint(side*(support?.021f:.019f),support?-.012f:-.009f,support?.014f:-.036f);
            if(Mac&&!support)target=root.TransformPoint(side*.017f,-.010f,-.043f);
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
                var anchor=MagazinePalm(WeaponId);
                if(riding)anchor.x=-anchor.x;
                target=Vector3.Lerp(target,mag.TransformPoint(anchor),hold);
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
            if(support&&lastPhase>0&&RestingHand(true)<.9999f){
                if(lastPhase>=.14f&&lastPhase<=.73f){
                    for(int i=0;i<4;i++)pads[i]=mag.TransformPoint(.010f,PalmHeight+.021f-i*.015f,Pdw?.024f:.022f);
                    pads[4]=mag.TransformPoint(-.018f,PalmHeight+.014f,-.022f);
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
                // The M9 front strap is behind the trigger guard. On the
                // Eagle it rises further forward; follow the taper on both.
                if(M9&&i>0)front=.0075f+y*.255f;
                else if(!Pdw&&!Glock&&i>0)front=.0215f+y*.215f;
                pads[i]=root.TransformPoint(support?-side*.011f:side*.004f,y,front+(support?.011f:0));
            }
            if(!support)pads[0]=trigger.TransformPoint(side*.006f,Uzi?.010f:.014f,Glock?.044f:.041f);
            // Thumb wraps around the backstrap. Its distal pad needs room
            // to lie along the side, particularly with the other hand off.
            pads[4]=support?root.TransformPoint(side*.028f,.009f,.024f):
                M9?root.TransformPoint(-side*.021f,.017f,-.030f):
                Mac?root.TransformPoint(-side*.019f,.013f,-.023f):
                Glock||Uzi?root.TransformPoint(-side*.021f,.017f,-.005f):
                root.TransformPoint(-side*.026f,.017f,-.026f);
            return pads;
        }
    }
}
