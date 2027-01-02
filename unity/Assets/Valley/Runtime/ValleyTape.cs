using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape : MonoBehaviour
    {
        public Camera view;
        public ValleyPlayer player;
        public GameObject exterior;
        public bool sunlightEnabled=true;
        [Range(0,2)] public float sunShafts=1,lensFlare=1;
        Texture2D hitArc;

        static Texture2D BuildArc(){
            const int w=256,h=80;
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                float u=Mathf.Abs(2f*x/(w-1)-1),v=1-y/(h-1f);
                float edge=.16f+.51f*u*u-.14f*Mathf.Max(0,1-u*8);
                float d=(v-edge)/(.035f+.35f*(1-u*u));
                float alpha=(1-u*u)*Mathf.SmoothStep(1,0,Mathf.Abs(d)*(d<0?3:1));
                pixels[y*w+x]=new Color(1,.035f,.012f,alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return texture;
        }

        void ShowHits(Rect frame){
            var matrix=GUI.matrix;
            var color=GUI.color;
            foreach(var hit in player.hits){
                float fade=player.HitFade(hit);
                if(fade<=0)continue;
                var ray=view.transform.InverseTransformDirection(hit.direction);
                float elevation=ray.y;
                float angle=Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg;
                if(Mathf.Abs(elevation)>.96f)angle=elevation>0?0:180;
                float radius=frame.height*(.415f-.065f*elevation);
                float width=frame.height*(.42f-.12f*Mathf.Abs(elevation));
                float depth=frame.height*(.135f+.085f*Mathf.Abs(elevation));
                GUIUtility.RotateAroundPivot(angle,frame.center);
                GUI.color=new Color(1,1,1,Mathf.Sqrt(fade)*(.8f+.2f*Mathf.Cos(12.57f*(1-fade))));
                GUI.DrawTexture(new Rect(frame.center.x-width*.5f,frame.center.y-radius,width,depth),hitArc);
                GUI.matrix=matrix;
            }
            GUI.color=color;
        }

        void Start(){
            homeOnly=!player&&gameObject.scene.name=="ZulyHome";
            if(!homeOnly){
                hitArc=BuildArc();
                if(player.view&&player.view.TryGetComponent<AudioListener>(out var ear)&&!ear.TryGetComponent<ValleyPeakGuard>(out _))
                    ear.gameObject.AddComponent<ValleyPeakGuard>();
                ValleySunlight.Configure();
            }
            nextFault=Time.unscaledTime+5;
            var args=System.Environment.GetCommandLineArgs();
            int i=System.Array.IndexOf(args,"--index-review");
            reviewOptions=i>=0;
            if(!reviewOptions){
                AudioListener.volume=Mathf.Clamp01(PlayerPrefs.GetFloat("Zuly.Volume",1));
                LookSpeed=Mathf.Clamp(PlayerPrefs.GetFloat("Zuly.Look",1),.25f,2.5f);
                brightness=Mathf.Clamp(PlayerPrefs.GetFloat("Zuly.Gain",1),.55f,1.55f);
                fullScreen=PlayerPrefs.GetInt("Zuly.Fullscreen",Screen.fullScreen?1:0)!=0;
                if(PlayerPrefs.HasKey("Zuly.Fullscreen"))ApplyWindow();
                graphicsPreset=Mathf.Clamp(PlayerPrefs.GetInt("Zuly.Graphics",2),0,custom);
            }
            LoadDisplay();
            if(homeOnly){LoadMatch();StartHome();return;}
            ApplyGraphicsPreset();
            LoadMatch();
            ContinuePreparing();
            if(i>=0&&i+1<args.Length&&System.IO.Directory.Exists(args[i+1]))
                StartCoroutine(ReviewAfterLoad(args[i+1]));
        }
        GUIStyle text,title,button,boundaryText,boundaryNumber,dialogue;
        Font tapeFont,koreanFont;
        UniversalRenderPipelineAsset pipeline;
        float baseScale,baseShadowDistance,baseLodBias;
        int baseShadowSize;
        float expectedScale,expectedShadows;
        static readonly float[] detailBias={.58f,.8f,1,1.42f};
        void RestoreQuality(){
            if(!pipeline)return;
            pipeline.renderScale=baseScale;pipeline.shadowDistance=baseShadowDistance;
            pipeline.mainLightShadowmapResolution=baseShadowSize;
            QualitySettings.lodBias=baseLodBias;
            RestoreDisplay();
            pipeline=null;
        }
        int graphicsPreset=2;

        static readonly float[] PresetResolution={.64f,.82f,1,1.15f};
        static readonly float[] PresetShadows={.46f,.68f,.87f,1};
        static readonly float[] PresetForest={.69f,.84f,1,1.27f};

        readonly Color navy=ValleyOsd.Blue;
        readonly Color paper=new(.99f,.99f,.88f,1);
        static Texture2D marbleIcon;
        static readonly Color[] MiniCars={new(.94f,.83f,.56f),new(.96f,.68f,.27f),new(.80f,.35f,.23f),
            new(.70f,.76f,.73f),new(.44f,.70f,.67f),new(.66f,.43f,.65f)};
        void LateUpdate()
        {
            using var frameTimer=new FieldTrace.Measurement("Tape.LateUpdate");
            var aspect=Screen.width/(float)Mathf.Max(1,Screen.height);
            float tape=player&&player.FlightView?1.5f:caseWidePreview?16f/9f:4f/3f;
            view.rect=aspect>tape ? new Rect((1-tape/aspect)*.5f,0,tape/aspect,1) :
                new Rect(0,(1-aspect/tape)*.5f,1,aspect/tape);
            if (exterior) exterior.SetActive(!player.InRange);
            if(homeOnly)return;
            if(carryingMenu&&player&&player.ReadyForMenu)TakeMenu();
            if(preparing)return;
            PrepareStudio();
            preview?.Settle();
            foreach(var model in cars)model?.Settle();
            if(ValleyBlock.HasRoutes&&player&&player.Paused&&!player.PlaybackStarted&&
                !InDeploymentSetup&&(!reviewOptions||BattleRules.Has("--opening-review")||BattleRules.Has("--menu-speed")))
                ValleyBlock.Prepare();
            UpdateDisplay();
            if(pipeline!=GraphicsSettings.currentRenderPipeline||pipeline&&
               (!Mathf.Approximately(expectedScale,pipeline.renderScale)||!Mathf.Approximately(expectedShadows,pipeline.shadowDistance)))ApplyGraphicsPreset();
        }

        internal void SelectGraphicsPreset(int preset)
        {
            graphicsPreset=Mathf.Clamp(preset,0,custom);
            ReadDisplay(graphicsPreset);
            ApplyGraphicsPreset();
        }

        void ApplyGraphicsPreset()
        {
            if(homeOnly)return;
            if(pipeline!=GraphicsSettings.currentRenderPipeline||!pipeline)
            {
                RestoreQuality();
                pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if(!pipeline)return;
                baseScale=pipeline.renderScale;baseShadowDistance=pipeline.shadowDistance;
                baseLodBias=QualitySettings.lodBias;baseShadowSize=pipeline.mainLightShadowmapResolution;
                RememberDisplay();
            }
            ApplyDisplay();
            int quality=Display(FieldDisplay.Channel.Shadow);
            pipeline.renderScale=Mathf.Clamp(baseScale*PresetResolution[Display(FieldDisplay.Channel.Scale)],.50f,2);
            pipeline.shadowDistance=baseShadowDistance*PresetShadows[Display(FieldDisplay.Channel.Reach)];
            pipeline.mainLightShadowmapResolution=quality<2?Mathf.Min(quality==0?512:1024,baseShadowSize):
                quality==3?Mathf.Min(4096,baseShadowSize*2):baseShadowSize;
            expectedScale=pipeline.renderScale;expectedShadows=pipeline.shadowDistance;
            QualitySettings.lodBias=Mathf.Max(.1f,baseLodBias*detailBias[Display(FieldDisplay.Channel.Model)]);
            ValleyForest.DetailFactor=PresetForest[Display(FieldDisplay.Channel.Plants)];
        }

        // Isolate only the view model during the eye-to-lens transition.
        // The reflection camera still sees the weapon and both animated hands.
        readonly System.Collections.Generic.List<Renderer> opticParts=new(64),opticHidden=new(64);
        ValleyNajin opticAvatar;
        internal float LensBlend { get; private set; }
        internal Vector2 LensShift=>LensBlend>0&&player&&player.Equipment!=null?player.Equipment.ScopeDrift:Vector2.zero;
        void OnEnable(){
            RenderPipelineManager.beginCameraRendering+=BeginOptic;
            RenderPipelineManager.endCameraRendering+=EndOptic;
        }
        void RestoreOptic(){
            foreach(var mesh in opticHidden)if(mesh)mesh.forceRenderingOff=false;
            opticHidden.Clear();
        }
        void EndOptic(ScriptableRenderContext context,Camera camera){
            if(camera==view&&opticHidden.Count>0)RestoreOptic();
            if(camera==view)RestoreCoveredWorld();
        }
        void MaskNear(Transform node){
            if(!node)return;
            node.GetComponentsInChildren<Renderer>(false,opticParts);
            foreach(var mesh in opticParts){
                if(!mesh.enabled||mesh.forceRenderingOff)continue;
                opticHidden.Add(mesh);
                mesh.forceRenderingOff=true;
            }
        }
        void BeginOptic(ScriptableRenderContext context,Camera camera){
            if(camera!=view)return;
            HideCoveredWorld();
            if(opticHidden.Count>0)RestoreOptic();
            LensBlend=0;
            if(!player||player.Equipment==null||!player.Equipment.UsingScope)return;
            if(!opticAvatar)opticAvatar=player.GetComponent<ValleyNajin>();
            if(opticAvatar&&opticAvatar.ThirdPersonView)return;
            LensBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.77f,.96f,player.Equipment.ScopePosition));
            if(LensBlend<.47f)return;
            MaskNear(player.Equipment.WeaponRoot);
            if(!player.hands)return;
            MaskOpticArm(player.hands.CurrentRight);
            MaskOpticArm(player.hands.CurrentLeft);
        }
        void MaskOpticArm(ValleyHands.Chain chain){
            if(chain==null)return;
            // The continuous sleeves are siblings of the palm, not children.
            // The mask is camera-local so third-person and reflections retain them.
            MaskNear(chain.frame);
            if(chain.najinArm&&chain.najinArm.gameObject.activeInHierarchy)MaskNear(chain.najinArm.transform);
            if(chain.viewArm&&chain.viewArm.gameObject.activeInHierarchy)MaskNear(chain.viewArm.transform);
            if(chain.upper&&chain.upper.gameObject.activeInHierarchy)MaskNear(chain.upper);
            if(chain.forearm&&chain.forearm.gameObject.activeInHierarchy)MaskNear(chain.forearm);
        }
        void OnDisable()
        {
            RestoreCoveredWorld();
            if(homeOnly)Application.backgroundLoadingPriority=originalPriority;
            else {ValleyDistrictLibrary.Release();ValleyCitadelLibrary.Release();}
            if(player&&player.StrategicView)player.StrategicView.receiver.Stop();
            RenderPipelineManager.beginCameraRendering-=BeginOptic;
            RenderPipelineManager.endCameraRendering-=EndOptic;
            RestoreOptic();
            LensBlend=0;
            ClosePreview();
            RestoreQuality();
            ValleyForest.DetailFactor=1;
            if(koreanFont)Destroy(koreanFont);
            pipeline=null;

        }

        GUIStyle deathCaption;
        Font deathFont;
        void OnDestroy(){
            if(hitArc)Destroy(hitArc);
            if(deathFont)Destroy(deathFont);
            if(volumePreview)Destroy(volumePreview.clip);
        }
        void OnGUI(){
            if(FrontEnd){HomeGui();return;}
            if(player&&player.StrategicView&&player.StrategicView.OutsideReview)return;
            using var sampledCost=ValleyFrameCost.Enabled?new ValleyFrameCost.Scope("Tape.OnGUI"):default;
            // The camera writes only its 4:3 rectangle. When hiding the HUD
            // for the phone, still cover pixels the deployment screen left
            // outside that rectangle, including its character preview.
            if(player&&!player.Paused&&FlightOverlay())return;
            if(player&&player.PhoneActive&&!player.Paused&&view&&view.enabled){
                var colour=GUI.color;
                CoverOutsideView();
                player.DrawPhoneReview();
                GUI.color=colour;
                return;
            }
            if(shootingReview||player&&player.Car&&player.Car.ReviewBoard&&player.Car.ReviewDrive)return;
            if(player&&!player.Paused&&player.StrategicView&&player.StrategicView.OpenSurvey)return;
            float opacity=player&&player.StrategicView?player.StrategicView.HudOpacity:1;
            if(opacity<=0)return;
            var tint=GUI.color;
            if(opacity<1)GUI.color=new Color(tint.r,tint.g,tint.b,tint.a*opacity);
            var matrix=GUI.matrix;
            try{
                bool menu=player&&player.Paused&&(InDeploymentSetup||!player.StrategicView||!player.StrategicView.Active||player.StrategicView.MapPaused);
                if(menu)TapeOsd.Jitter();
                if(!player||player.Paused||!player.StrategicView||!player.StrategicView.ViewingFromDesk)Overlay();
                if(player&&!player.Paused&&player.Equipment?.Selected==32&&player.Equipment.eagle.kit.Menu){
                    var kit=player.Equipment.eagle.kit;
                    float x=Screen.width*.5f-182,y=Screen.height*.5f-106;
                    Fill(new Rect(x,y,364,212),tapeBlue);
                    Caption(new Rect(x,y+6,364,34),"PIG BANK  /  TIMER",22,paper);
                    int previousSeconds=kit.seconds;
                    if(Choice(new Rect(x+12,y+48,58,42),"-10"))kit.seconds-=10;
                    if(Choice(new Rect(x+72,y+48,38,42),"-"))kit.seconds--;
                    if(Choice(new Rect(x+254,y+48,38,42),"+"))kit.seconds++;
                    if(Choice(new Rect(x+294,y+48,58,42),"+10"))kit.seconds+=10;
                    kit.seconds=Mathf.Clamp(kit.seconds,1,180);
                    Caption(new Rect(x+111,y+48,142,42),$"{kit.seconds:000} SEC",25,mint);
                    Fill(new Rect(x+24,y+113,316,4),paper);
                    Fill(new Rect(x+24+306*(kit.seconds-1)/179f,y+104,10,22),cursor);
                    var e=Event.current;
                    if((e.type==EventType.MouseDown||e.type==EventType.MouseDrag)&&new Rect(x+22,y+98,320,34).Contains(e.mousePosition)){
                        kit.seconds=1+Mathf.RoundToInt(179*Mathf.InverseLerp(x+29,x+335,e.mousePosition.x));e.Use();
                    }
                    if(previousSeconds!=kit.seconds)player.sound.AdjustTimer();
                    if(Choice(new Rect(x+24,y+145,142,45),"CANCEL"))kit.Abort();
                    if(Choice(new Rect(x+194,y+145,146,45),"DEPLOY",true))kit.Confirm();
                }
                if(menu)TapeOsd.Dropouts();
            }
            finally{GUI.matrix=matrix;GUI.color=tint;}
        }
        Rect CoverOutsideView(){
            var viewport=view.pixelRect;
            var frame=new Rect(viewport.xMin,Screen.height-viewport.yMax,viewport.width,viewport.height);
            if(frame.width<10||frame.height<10)return frame;
            if(frame.xMin>0)Fill(new Rect(0,0,frame.xMin,Screen.height),Color.black);
            if(frame.xMax<Screen.width)Fill(new Rect(frame.xMax,0,Screen.width-frame.xMax,Screen.height),Color.black);
            if(frame.yMin>0)Fill(new Rect(frame.xMin,0,frame.width,frame.yMin),Color.black);
            if(frame.yMax<Screen.height)Fill(new Rect(frame.xMin,frame.yMax,frame.width,Screen.height-frame.yMax),Color.black);
            return frame;
        }
        void Overlay()
        {
            if(!player || player.Equipment==null || player.StrategicView&&player.StrategicView.Active&&!player.StrategicView.MapPaused&&!InDeploymentSetup) return;
            var frame=CoverOutsideView();
            float left=frame.xMin,top=frame.yMin,width=frame.width,height=frame.height;
            if (width<10 || height<10) return;
            Styles(height);
            if(player.Rewinding&&!player.Paused){
                float w=Mathf.Min(width*.9f,510);
                var panel=new Rect(frame.center.x-w*.5f,frame.yMax-height*.19f,w,78);
                Fill(panel,new Color(.025f,.035f,.045f,.88f));
                if(deathCaption==null){
                    deathFont=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,22);
                    deathCaption=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,font=deathFont};
                    deathCaption.normal.textColor=Color.white;
                }
                deathCaption.fontSize=Mathf.RoundToInt(Mathf.Clamp(height*.025f,14,22));
                string who=player.killer?"DEFEATED BY  "+player.killer.name:"DOWN";
                TapeOsd.Print(panel,who+(player.StrategicView&&player.StrategicView.Managed?
                    (player.StrategicView.SpectatorOnly?"\nSPECTATE IN ":"\nMAP IN ")+player.MapCountdown+" S   /   HOLD SPACE":"\nHOLD SPACE TO RESPAWN"),deathCaption);
                Fill(new Rect(panel.x,panel.yMax-5,w*player.holdRespawn,5),ValleyOsd.Yellow);
                return;
            }
            if(player.Underwater || player.Paused)
                Fill(frame,player.Paused ? new Color(tapeBlue.r*brightness,tapeBlue.g*brightness,tapeBlue.b*brightness,1) : new Color(.13f,.38f,.26f,.18f));
            if(!player.Paused&&!player.Rewinding){ShowHits(frame);ArmorOverlay(frame);}
            if(!player.Paused&&!player.Rewinding){
                if(player.StrategicView)player.StrategicView.PinPhotos(view,frame);
                DeckHint(frame);
            }
            if(!player.Rewinding&&!player.Paused&&player.PassTint>0)Fill(frame,new Color(.012f,.017f,.024f,player.PassTint));
            if(player.DamageTint>0 && !player.Rewinding && !player.Paused)
                Fill(frame,new Color(.42f,.041f,.029f,player.DamageTint*.44f));
            if(player.Paused)Tracking(frame);
            else trackingEnd=0;
            var inset=height*.08f;
            var pad=height*.013f;
            if(player.Paused)
            {
                if(askedBattle)Waiting(frame,"PREPARING BATTLE");else Menu(frame);
                return;
            }

            var gear=player.Equipment;
            var supply=player.Resupply;
            var caption=supply!=null && supply.Active ?
                supply.Busy ? $"RESUPPLYING    {Mathf.FloorToInt(supply.Progress*100):00}%" :
                supply.Result : player.Prompt;
            // Lay out the inventory above the actual height of the action row.
            // The bottom motor selector and bicycle controls used to occupy
            // overlapping fixed anchors on the same tape.
            float row=Mathf.Ceil(text.lineHeight)+5;
            float gap=Mathf.Max(3,.006f*height);
            float selectorY=top+height*.921f;
            // Leave the live reticle and its range strip clear. The centre
            // half of this row is above the lower edge of the tape and right
            // of the drive card, including in a pillarboxed camera.
            float captionY=player.Car?player.Car.PromptRow(frame):top+height*.942f;
            float progress=supply!=null&&supply.Active?supply.Progress:player.DoorProgress;
            if(!player.Car&&!string.IsNullOrEmpty(caption)){
                float line=Mathf.Ceil(TagStyle(caption).lineHeight)+5+(progress>0?pad:0);
                captionY=Mathf.Min(captionY,frame.yMax-line-gap);
                selectorY=Mathf.Min(selectorY,captionY-row-gap);
            }
            float reserveY=Mathf.Min(top+height*.877f,selectorY-row-gap);
            float ammoY=Mathf.Min(top+height*.819f,reserveY-row-gap-pad);
            bool tagRound=player.StrategicView&&player.StrategicView.Managed&&player.StrategicView.Rules.mode==BattleKind.Tag;
            float healthY=player.Car?top+height*.598f:(gear.Visible||tagRound)?
                Mathf.Min(top+height*.762f,ammoY-row-gap-pad):top+height*.762f;
            float breathY=player.Car?top+height*.538f:Mathf.Min(top+height*.705f,healthY-row-gap-pad);
            if(player.Underwater)
            {
                var breath=Tag(left+(player.Car?height*.025f:inset),breathY,$"BREATH   {Mathf.CeilToInt(player.Air):00} / 20",pad);
                Meter(breath,player.Air/20,ValleyOsd.Cyan);
            }
            var health=Tag(left+(player.Car?height*.025f:inset),healthY,$"HP        {player.Health:00} / 100",pad);
            Meter(health,player.Health/100f,ValleyOsd.Yellow);
            if(tagRound&&!player.Car)
                Tag(left+inset,ammoY,player.StrategicView.PlayerTeam==0?"TAG  /  CHASER":"TAG  /  RUNNER");
            else if(gear.Visible&&!player.Car)
            {
                var ammo=Tag(left+inset,ammoY,gear.Selected==15?$"{gear.Label}  S{gear.eagle.ShotCount} R{gear.eagle.RifleCount}":$"{gear.Label}   {gear.Ammo:00} / {gear.Capacity:00}",pad);
                MiniCarStrip(ammo,gear,pad);
                if(gear.Selected is >=30 and <=32)Tag(left+inset,reserveY,gear.Selected==30?"HOLD / RELEASE":gear.Selected==31?$"RMB  DETONATE  {gear.eagle.kit.Active}":"LMB  PLACE");
                else Tag(left+inset,reserveY,gear.Selected==15?$"E+R   S{gear.Reserve-gear.eagle.RifleReserve} R{gear.eagle.RifleReserve}":$"TOTAL {gear.Total:00}  {(gear.Selected is 1 or 5||ValleyEagle.IsFirearm(gear.Selected) ? "RESERVE" : "CARTS LEFT")} {gear.Reserve:00}");
                if(gear.Selected==13)Tag(left+inset,selectorY,"LEVER  /  SHELLS");
                if(gear.Selected==12)Tag(left+inset,selectorY,"SEMI  /  SHELLS");
                if(gear.Selected is 7 or 10 or 11||gear.Selected>=18&&gear.eagle.Selective) Tag(left+inset,selectorY,gear.eagle.Automatic?"E+R  FULL AUTO":"E+R  SEMI AUTO");
                if(ValleyEagle.IsBeltGun(gear.Selected))Tag(left+inset,selectorY,gear.Busy?$"RELOAD  {Mathf.FloorToInt(100*gear.eagle.reload):00}%":"BELT  /  FULL AUTO");
                if(gear.Selected is ValleyEagle.FAL or ValleyEagle.TEC9)Tag(left+inset,selectorY,"SEMI ONLY");
                if(ValleyEagle.IsBurst(gear.Selected))Tag(left+inset,selectorY,gear.Selected==ValleyEagle.G11?"HIGH SPEED  /  3 BURST":"3 ROUND BURST");
                if(gear.Selected==ValleyEagle.Model700)Tag(left+inset,selectorY,"BOLT  /  SINGLE LOAD");
                if(gear.Selected==2) Tag(left+inset,selectorY,gear.Powered ? "Y  MOTOR  ON" : "Y  MOTOR  OFF");
            }
            if (!string.IsNullOrEmpty(caption))
            {
                var style=TagStyle(caption);
                int size=style.fontSize;
                try{
                    float w=TextWidth(caption);
                    float limit=player.Car?Mathf.Min(frame.width*.49f,
                        (frame.center.x-ValleyHouseArmor.DriveCorner(frame).xMax-gap)*2):frame.width-2*gap;
                    if(w>limit){
                        style.fontSize=Mathf.Max(7,Mathf.FloorToInt(size*(limit-22)/Mathf.Max(1,w-22)));
                        w=TextWidth(caption);
                    }
                    var box=Tag(frame.center.x-w*.5f,captionY,caption,progress>0?pad:0);
                    if(player.Car)player.Car.aimFilm?.Caption(box);
                    if(progress>0)Meter(box,progress,ValleyOsd.Yellow);
                }finally{style.fontSize=size;}
            }
            CombatWarning(frame);
            if(Time.time<player.rewardUntil)RightTag(frame,top+height*.197f,player.rewardText);
            if(player.Teams||player.CombatScore>0)RightTag(frame,top+height*.153f,"SCORE  "+player.CombatScore);
            var body=player.GetComponent<ValleyNajin>();
            bool thirdPerson=body&&body.ThirdPersonView;
            if(!tagRound&&((thirdPerson||gear.FlagSelected)?gear.Visible:gear.ShowReticle) && !player.Rewinding && !player.Incapacitated && !player.CombatBoundary.Active)
            {
                var offset=thirdPerson?body.ThirdPersonReticleOffset:gear.ReticleOffset;
                if(gear.FlagSelected){
                    if(gear.FlagSightReady)FlagCaseReticle(frame.center,height,gear.Aim);
                }
                else Reticle(frame,offset,gear.Aim,thirdPerson);
            }
            if(Time.unscaledTime<player.ImpactUntil||Time.unscaledTime<player.KillUntil)HitOverlay(frame,gear.FlagSelected?frame.center:MarkerBounds(frame,thirdPerson?body.ThirdPersonReticleOffset:gear.ReticleOffset,gear.Aim,thirdPerson).center);
        }

        void FlagCaseReticle(Vector2 center,float height,float aim)
        {
            float step=height*Mathf.Lerp(.018f,.0205f,aim),pixel=Mathf.Max(1,height*.0014f);
            Fill(new Rect(center.x-pixel*.5f,center.y-step*.65f,pixel,step*4.25f),paper);
            for(int i=0;i<4;i++)
            {
                float span=step*(.85f-.13f*i),y=center.y+step*i;
                Fill(new Rect(center.x-span,y,span*2,pixel),paper);
                Label(new Rect(center.x+span+4,y-step*.48f,72,22),$"{10+i*10} m",text);
            }
        }

        bool framingSoloSleeve;
        void CombatWarning(Rect frame)
        {
            if(!player.PlaybackStarted||player.Health<=0||!player.CombatBoundary.Active)return;
            if(framingSoloSleeve)return;
            var h=frame.height;var box=new Rect(frame.center.x-frame.width*.35f,frame.center.y-h*.12f,frame.width*.70f,h*.24f);
            Fill(box,navy);
            bool hq=player.WarningCause==ValleyPlayer.Limit.Headquarters;
            string area=hq?(player.StrategicView&&player.StrategicView.Solo?"RESTRICTED HQ":"ENEMY HQ"):"OUT OF BOUNDS";
            string action=hq?$"LEAVE THE {ValleyStrategicView.ProtectedRadius:0} m PROTECTED ZONE.":player.FlightOutside||player.LeftDeck?"전투 지역으로 돌아가십시오":"RETURN TO THE PLAY AREA WITHIN 10 SECONDS.";
            Label(new Rect(box.x,box.y+h*.009f,box.width,h*.058f),area,boundaryText);
            Label(new Rect(box.x,box.y+h*.063f,box.width,h*.049f),action,boundaryText);
            Label(new Rect(box.x,box.y+h*.105f,box.width,h*.126f),player.CombatBoundary.Seconds.ToString(),boundaryNumber);
        }

        internal static string TapeClock(int seconds)
        {
            var minute=14*60+41+seconds/60;
            var hour=minute/60%24;
            return $"{(hour<12 ? "AM" : "PM")} {(hour%12==0 ? 12 : hour%12)}:{minute%60:00}";
        }

        void Styles(float height)
        {
            if(text==null)
            {
                tapeFont=Resources.Load<Font>("ValleyTape/Tape");
                text=new GUIStyle(GUI.skin.label) {font=tapeFont,alignment=TextAnchor.MiddleLeft};
                title=new GUIStyle(text){alignment=TextAnchor.MiddleCenter};
                koreanFont=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,18);
                boundaryText=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,font=koreanFont};
                dialogue=new GUIStyle(boundaryText){wordWrap=false,clipping=TextClipping.Clip};
                boundaryNumber=new GUIStyle(text){alignment=TextAnchor.MiddleCenter};
                button=new GUIStyle {font=tapeFont,alignment=TextAnchor.MiddleCenter};
            }
            text.normal.textColor=title.normal.textColor=paper;
            text.fontSize=Mathf.Max(10,Mathf.RoundToInt(height*.022f));
            button.fontSize=Mathf.RoundToInt(height*.024f);
            title.fontSize=Mathf.RoundToInt(height*.119f);
            boundaryText.fontSize=Mathf.RoundToInt(height*.030f);boundaryNumber.fontSize=Mathf.RoundToInt(height*.100f);
            boundaryText.normal.textColor=paper;
            dialogue.fontSize=text.fontSize;
            dialogue.normal.textColor=paper;
            boundaryNumber.normal.textColor=ValleyOsd.Yellow;
        }

        internal static Rect MarkerBounds(Rect frame,Vector2 offset,float blend,bool thirdPerson)
        {
            float t=Mathf.SmoothStep(0,1,blend);
            var center=frame.center+Vector2.Scale(offset,new Vector2(frame.width,-frame.height))*(thirdPerson?1:1-t);
            float r=Mathf.Min(frame.height,frame.width)*Mathf.Lerp(.024f,.012f,t);
            return new Rect(center.x-r,center.y-r,2*r,2*r);
        }

        void Reticle(Rect frame,Vector2 offset,float blend,bool thirdPerson)
        {
            var bounds=MarkerBounds(frame,offset,blend,thirdPerson);
            float radius=bounds.width*.5f;
            float pixel=Mathf.Max(1,Mathf.Round(Mathf.Min(frame.width,frame.height)*.00155f));
            var center=bounds.center;
            float t=Mathf.SmoothStep(0,1,blend);
            Color edges=paper;
            edges.a*=1-t;
            if(t<1)for(int i=-1;i<=1;i+=2)
            {
                Fill(new Rect(center.x+i*radius*.48f-pixel*2,center.y-pixel,pixel*4,pixel*2),edges);
                Fill(new Rect(center.x-pixel,center.y+i*radius*.48f-pixel*2,pixel*2,pixel*4),edges);
                for(int j=-1;j<=1;j+=2)
                {
                    float x=center.x+i*radius,y=center.y+j*radius;
                    Fill(new Rect(i<0?x:x-radius*.38f,j<0?y:y-pixel,radius*.38f,pixel),edges);
                    Fill(new Rect(i<0?x:x-pixel,j<0?y:y-radius*.38f,pixel,radius*.38f),edges);
                }
            }
            if(thirdPerson&&player.Bicycle&&ValleyEagle.IsFirearm(player.Equipment.Selected))t=1;
            // First-person aim hands over to the physical front sight.
            // Keep the projected dot on the third-person camera.
            if(thirdPerson&&t>0){
                float r=pixel*1.25f;
                Fill(new Rect(center.x-r,center.y-r,2*r,2*r),new Color(.03f,.06f,.08f,t*.68f));
                Fill(new Rect(center.x-r*.6f,center.y-r*.6f,1.2f*r,1.2f*r),new Color(paper.r,paper.g,paper.b,t));
            }
        }

        static readonly string[] driveDivider={"   "};
        readonly string[] driveLines=new string[7];
        int driveLineCount;
        string driveKeyLegend,driveSupply,driveCargo,driveAid;

        internal System.Action<float,bool,double> ReviewDrivePaint;
        internal void DrivePanel(string state,float speed,float hull,bool fixing,float elapsed,string ammo,string keys,string supply){
            // Passive readout. Layout and input events need no text sizing or 40-cell meter.
            if(Event.current.type!=EventType.Repaint)return;
            using var timer=new FieldTrace.Measurement("Tape.DrivePanel");
            double paintStart=ReviewDrivePaint!=null?Time.realtimeSinceStartupAsDouble:0;
            Styles(Screen.height);
            var previous=GUI.matrix;var color=GUI.color;
            float scale=Mathf.Min(Screen.width/960f,Screen.height/720f);
            GUI.matrix=previous*Matrix4x4.TRS(new Vector3((Screen.width-960*scale)/2,Screen.height-720*scale,0),Quaternion.identity,new Vector3(scale,scale,1));
            var health=hull<=25?new Color(1,.31f,.22f):hull<55?cursor:mint;
            float progress=0;
            const int width=200;
            const float x=18;
            // 4:3 or pillarboxed. Keep the lower-left readout within the
            // door card, outside the left hand's full steering arc.
            if(driveKeyLegend!=keys){
                driveKeyLegend=keys;driveLineCount=0;
                foreach(var raw in keys.Split(driveDivider,System.StringSplitOptions.RemoveEmptyEntries)){
                    string key=raw.Trim();
                    if(key.Length==0)continue;
                    if(driveLineCount>0&&driveLines[driveLineCount-1].Length+key.Length<=17){
                        driveLines[driveLineCount-1]+="   "+key;
                    }else if(driveLineCount<driveLines.Length)driveLines[driveLineCount++]=key;
                }
            }
            if(!fixing&&supply!=driveSupply){
                driveSupply=supply;
                int cut=supply?.IndexOf("    ",System.StringComparison.Ordinal)??-1;
                driveAid=cut<0?null:supply.Substring(cut).Trim();
                driveCargo=cut<0?supply:supply.Substring(0,cut);
            }
            int extra=fixing?36:string.IsNullOrEmpty(supply)?0:driveAid==null?22:42;
            float y=696-(86+extra+driveLineCount*21);
            Fill(new Rect(x,y,width,696-y),new Color(.013f,.025f,.087f,.85f));
            Fill(new Rect(x,y,3,696-y),health);
            Fill(new Rect(x+3,y,width-3,24),new Color(.045f,.09f,.34f,.93f));
            void Row(float offset,string value,int size,Color ink)=>Caption(new Rect(x+5,y+offset,width-9,21),value,size,ink);
            Row(2,state,16,paper);
            Row(27,ammo,17,cursor);
            Caption(new Rect(x+3,y+48,92,21),$"{Mathf.Abs(speed)*3.6f:F0} KM/H",15,mint);
            Caption(new Rect(x+94,y+48,103,21),$"HULL {hull:F0}%",15,health);
            Fill(new Rect(x+11,y+71,width-20,5),new Color(.23f,.25f,.31f));
            Fill(new Rect(x+11,y+71,(width-20)*Mathf.Clamp01(hull*.01f),5),health);
            if(fixing){
                float remaining=Mathf.Max(0,.6f-elapsed)+Mathf.Max(0,100-hull)*.1f;
                progress=Mathf.Clamp01(elapsed/Mathf.Max(.001f,elapsed+remaining));
                Row(81,elapsed<.6f?"PREPARE":$"REPAIR  {Mathf.FloorToInt(progress*100)}%",16,cursor);
                Fill(new Rect(x+11,y+104,width-20,5),black);
                Fill(new Rect(x+11,y+104,(width-20)*progress,5),cursor);
            }else if(extra>0){
                Row(79,driveCargo,15,mint);
                if(driveAid!=null)Row(99,driveAid,15,mint);
            }
            for(int i=0;i<driveLineCount;i++)Row(81+extra+i*21,driveLines[i],15,paper);
            GUI.matrix=previous;GUI.color=color;
            ReviewDrivePaint?.Invoke(progress,fixing,1000*(Time.realtimeSinceStartupAsDouble-paintStart));
        }
        internal void VehiclePanel(string status,string controls=null,string supplies=null)
        {
            Styles(Screen.height);
            var prior=GUI.color;
            int old=text.fontSize;
            float w=Screen.width,h=Screen.height;
            text.fontSize=Mathf.Clamp(Mathf.RoundToInt(h*.019f),11,22);
            float Width()=>Mathf.Max(TextWidth(status),controls==null?0:TextWidth(controls),supplies==null?0:TextWidth(supplies));
            while(text.fontSize>8&&Width()>w*.82f)text.fontSize--;
            float width=Mathf.Ceil(Width())+6;
            float line=Mathf.Ceil(text.CalcSize(new GUIContent("HP")).y)+4;
            int rows=1+(controls==null?0:1)+(supplies==null?0:1);
            float y=h-Mathf.Max(10,h*.025f)-line*rows;
            var box=new Rect(Mathf.Round((w-width)*.5f),Mathf.Round(y),width,line*rows);
            Fill(box,navy);
            void Row(string value){
                if(value==null)return;
                float size=text.CalcSize(new GUIContent(value)).x;
                Label(new Rect(Mathf.Round((w-size)*.5f),Mathf.Round(y),size+6,line),value,text);
                y+=line;
            }
            Row(status);Row(controls);Row(supplies);
            text.fontSize=old;GUI.color=prior;
        }

        void RightTag(Rect frame,float y,string value)=>Tag(frame.xMax-frame.height*.08f-TextWidth(value),y,value);

        GUIStyle TagStyle(string value)
        {
            foreach(char c in value)if(c>127)return dialogue;
            return text;
        }
        float TextWidth(string value)=>TagStyle(value).CalcSize(new GUIContent(value)).x+22;
        Rect Tag(float x,float y,string value,float extra=0)
        {
            var style=TagStyle(value);
            var size=style.CalcSize(new GUIContent(value));
            var bg=new Rect(x,y,TextWidth(value),size.y+4+extra);
            Fill(bg,navy);
            Label(new Rect(x+9,y,bg.width-12,size.y+4),value,style);
            return bg;
        }

        static void Meter(Rect rect,float fill,Color colour)
        {
            var bar=new Rect(rect.x+8,rect.yMax-10,rect.width-16,6);
            Fill(bar,ValleyOsd.Shade);
            bar.width*=Mathf.Clamp01(fill);
            Fill(bar,colour);
        }

        static void MiniCarStrip(Rect rect,ValleyEquipment gear,float pad)
        {
            if(ValleyEagle.IsBeltGun(gear.Selected)){
                // Show ten ten-round runs, with a partial run for the last links.
                float step=(rect.width-16)/10;
                for(int group=0;group<10;group++){
                    var band=new Rect(rect.x+8+step*group,rect.yMax-pad*.73f,
                        Mathf.Max(1,step-2),Mathf.Max(2,pad*.49f));
                    Fill(band,new Color(.21f,.18f,.37f));
                    band.width*=Mathf.Clamp01((gear.Ammo-group*10)*.1f);
                    if(band.width>0)Fill(band,new Color(.96f,.78f,.39f));
                }
                return;
            }
            var w=(rect.width-16)/gear.Capacity;
            for(int i=0;i<gear.Capacity;i++)
            {
                var color=gear.SlotColor(i);
                var stripe=new Rect(rect.x+8+w*i,rect.yMax-pad*.73f,w-1,Mathf.Max(2,pad*.49f));
                if(gear.AmmoKind=="marble")
                {
                    if(!marbleIcon){marbleIcon=new Texture2D(24,24,TextureFormat.RGBA32,false){name="Glass marble HUD",filterMode=FilterMode.Bilinear};
                        var pixels=new Color[24*24];for(int y=0;y<24;y++)for(int x=0;x<24;x++){
                            var q=new Vector2((x-11.5f)/11,(y-11.5f)/11);var r=q.magnitude;
                            var tint=Mathf.Abs(q.x-q.y*.55f)<.20f?new Color(.94f,.69f,.20f):new Color(.53f,.84f,.70f);
                            if((q-new Vector2(-.30f,.38f)).sqrMagnitude<.06f)tint=Color.white;
                            tint.a=Mathf.Clamp01((1-r)*12);pixels[y*24+x]=tint;}marbleIcon.SetPixels(pixels);marbleIcon.Apply();}
                    var size=Mathf.Min(stripe.width,stripe.height);var dot=new Rect(stripe.x+(stripe.width-size)*.5f,stripe.y,size,size);
                    GUI.color=color>=0?Color.white:new Color(.22f,.20f,.35f,.4f);GUI.DrawTexture(dot,marbleIcon);GUI.color=Color.white;
                }
                else Fill(stripe,color>=0 ? MiniCars[color%MiniCars.Length] : new Color(.21f,.18f,.37f));
            }
        }

        static void Fill(Rect rect,Color colour)
        {
            GUI.color=colour;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }

        static void Label(Rect rect,string value,GUIStyle style)
        {
            GUI.color=new Color(.035f,.04f,.053f,.91f);
            var shadow=rect; shadow.position+=new Vector2(1.5f,2);
            TapeOsd.Print(shadow,value,style);
            GUI.color=Color.white;
            TapeOsd.Print(rect,value,style);
        }
    }
}
