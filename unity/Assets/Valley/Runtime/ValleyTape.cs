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
        void Start()=>ValleySunlight.Configure();
        GUIStyle text,stamp,title,button,boundaryText,boundaryNumber,dialogue;
        Font tapeFont,koreanFont;
        UniversalRenderPipelineAsset pipeline;
        float baseScale,baseShadowDistance,measured,recovery;
        int graphicsPreset=2;
        int slowFrames,frames,scaleLevel;
        static readonly string[] GraphicsLabels={"LOW","MEDIUM","HIGH","ULTRA"};
        static readonly float[] PresetResolution={.67f,.84f,1,1};
        static readonly float[] PresetShadows={.46f,.68f,.87f,1};
        static readonly float[] PresetForest={.69f,.84f,1,1.27f};
        static readonly float[] ScaleLevels={1,.89f,.78f,.68f,.58f};
        readonly Color navy=ValleyOsd.Blue;
        readonly Color paper=new(.99f,.99f,.88f,1);
        static Texture2D marbleIcon;
        static readonly Color[] MiniCars={new(.94f,.83f,.56f),new(.96f,.68f,.27f),new(.80f,.35f,.23f),
            new(.70f,.76f,.73f),new(.44f,.70f,.67f),new(.66f,.43f,.65f)};
        static readonly string[] Controls=
        {
            "WASD MOVE","SHIFT RUN","SPACE JUMP","CTRL CROUCH","Z PRONE / DIVE","C INSPECT",
            "MOUSE LOOK","LMB FIRE","RMB AIM","1-3 EQUIP","R RELOAD / RESUPPLY","M PISTOL MOTOR",
            "H PICK UP / SET DOWN","E USE / SIT","T THROW","F RIDE / DISMOUNT","ESC PAUSE"
        };

        void LateUpdate()
        {
            var aspect=Screen.width/(float)Mathf.Max(1,Screen.height);
            const float tape=4f/3f;
            view.rect=aspect>tape ? new Rect((1-tape/aspect)*.5f,0,tape/aspect,1) :
                new Rect(0,(1-aspect/tape)*.5f,1,aspect/tape);
            if (exterior) exterior.SetActive(!player.InRange);
            SampleRenderTime();
        }

        void SampleRenderTime()
        {
            if(Application.isBatchMode || !player.PlaybackStarted || player.Paused) return;
            if(!pipeline)
            {
                pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if(!pipeline) return;
                baseScale=pipeline.renderScale;
                baseShadowDistance=pipeline.shadowDistance;
                ApplyGraphicsPreset();
            }
            var wall=Time.unscaledDeltaTime;
            if(wall<=0) return;
            measured+=Mathf.Min(wall,.15f);
            frames++;
            if(wall>.026f) slowFrames++;
            if(measured<1.5f || frames<5) return;
            var before=scaleLevel;
            var slower=slowFrames/(float)frames;
            if(slower>.35f)
            {
                scaleLevel=Mathf.Min(ScaleLevels.Length-1,scaleLevel+1);
                recovery=0;
            }
            else if(slower<.09f && measured/frames<.021f)
            {
                recovery+=measured;
                if(recovery>=6)
                {
                    scaleLevel=Mathf.Max(0,scaleLevel-1);
                    recovery=0;
                }
            }
            else recovery=0;
            if(before!=scaleLevel) ApplyGraphicsPreset();
            frames=slowFrames=0;
            measured=0;
        }

        internal void SelectGraphicsPreset(int preset)
        {
            graphicsPreset=preset;
            scaleLevel=slowFrames=frames=0;
            measured=recovery=0;
            ApplyGraphicsPreset();
        }

        void ApplyGraphicsPreset()
        {
            if(!pipeline)return;
            int dynamicLevel=graphicsPreset==3?0:scaleLevel;
            pipeline.renderScale=Mathf.Clamp(baseScale*PresetResolution[graphicsPreset]*ScaleLevels[dynamicLevel],.50f,2);
            pipeline.shadowDistance=baseShadowDistance*PresetShadows[graphicsPreset];
            ValleyForest.DetailFactor=PresetForest[graphicsPreset];
        }

        void OnDisable()
        {
            if(pipeline){pipeline.renderScale=baseScale;pipeline.shadowDistance=baseShadowDistance;}
            ValleyForest.DetailFactor=1;
            if(koreanFont)Destroy(koreanFont);
            pipeline=null;
            frames=slowFrames=scaleLevel=0;
            measured=recovery=0;
        }

        GUIStyle deathCaption;
        Font deathFont;
        void OnDestroy(){if(deathFont)Destroy(deathFont);}
        void OnGUI(){
            var matrix=GUI.matrix;
            try{TapeOsd.Jitter();Overlay();if(player&&(!player.StrategicView||!player.StrategicView.Active))TapeOsd.Dropouts();}
            finally{GUI.matrix=matrix;}
        }
        void Overlay()
        {
            if(!player || player.Equipment==null || player.StrategicView&&player.StrategicView.Active) return;
            var viewport=view.pixelRect;
            var frame=new Rect(viewport.xMin,Screen.height-viewport.yMax,viewport.width,viewport.height);
            float left=frame.xMin,top=frame.yMin,width=frame.width,height=frame.height;
            if (width<10 || height<10) return;
            Styles(height);
            Fill(new Rect(0,0,left,Screen.height),Color.black);
            Fill(new Rect(frame.xMax,0,Screen.width-frame.xMax,Screen.height),Color.black);
            Fill(new Rect(left,0,width,top),Color.black);
            Fill(new Rect(left,frame.yMax,width,Screen.height-frame.yMax),Color.black);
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
                string who=player.killer?"공격자  "+player.killer.name:"사망";
                TapeOsd.Print(panel,who+"\n스페이스바를 길게 눌러 리스폰",deathCaption);
                Fill(new Rect(panel.x,panel.yMax-5,w*player.holdRespawn,5),ValleyOsd.Yellow);
                return;
            }
            if(player.Underwater || player.Paused)
                Fill(frame,player.Paused ? ValleyOsd.Menu : new Color(.13f,.38f,.26f,.18f));
            if(player.DamageTint>0 && !player.Rewinding)
                Fill(frame,new Color(.42f,.041f,.029f,player.DamageTint*.44f));
            if(player.Paused)Tracking(frame);
            else trackingEnd=0;
            Corners(frame);

            var seconds=Mathf.FloorToInt(player.TapeTime);
            var inset=height*.08f;
            var state=!player.PlaybackStarted ? "STBY" : player.Paused ? "PAUSE" : "REC";
            var pad=height*.013f;
            Tag(left+inset,top+height*.055f,$"   {state}  {seconds/3600:00}:{seconds/60%60:00}:{seconds%60:00}");
            var light=state=="REC" && seconds%2==0 ? new Color(.94f,.32f,.21f) : new Color(.63f,.56f,.79f);
            Fill(new Rect(left+inset+pad*.95f,top+height*.072f,pad*.76f,pad*.76f),light);
            var monitor=Tag(frame.xMax-inset-height*.115f,top+height*.055f,"SP      ");
            var battery=new Rect(monitor.xMax-height*.064f,monitor.y+monitor.height*.29f,height*.045f,monitor.height*.43f);
            Fill(battery,paper);
            Fill(new Rect(battery.x+1,battery.y+1,battery.width-2,battery.height-2),navy);
            for(int i=0;i<3;i++) Fill(new Rect(battery.x+2+i*battery.width*.29f,battery.y+2,battery.width*.22f,battery.height-4),paper);
            if(player.Paused)
            {
                Menu(frame);
                return;
            }

            Tag(left+inset,top+height*.103f,player.Location);
            RightTag(frame,top+height*.103f,"ESC  PAUSE");
            var gear=player.Equipment;
            if(player.Underwater)
            {
                var breath=Tag(left+inset,top+height*.705f,$"BREATH   {Mathf.CeilToInt(player.Air):00} / 20",pad);
                Meter(breath,player.Air/20,ValleyOsd.Cyan);
            }
            var health=Tag(left+inset,top+height*.762f,$"HP        {player.Health:00} / 100",pad);
            Meter(health,player.Health/100f,ValleyOsd.Yellow);
            if(gear.Visible)
            {
                var ammo=Tag(left+inset,top+height*.819f,$"{gear.Label}   {gear.Ammo:00} / {gear.Capacity:00}",pad);
                MiniCarStrip(ammo,gear,pad);
                Tag(left+inset,top+height*.877f,$"TOTAL {gear.Total:00}  {(gear.Selected is 1 or 5 ? "RESERVE" : "CARTS LEFT")} {gear.Reserve:00}");
                if(gear.Selected==2) Tag(left+inset,top+height*.921f,gear.Powered ? "M  MOTOR  ON" : "M  MOTOR  OFF");
            }
            var supply=player.Resupply;
            var caption=supply!=null && supply.Active ?
                supply.Busy ? $"RESUPPLYING    {Mathf.FloorToInt(supply.Progress*100):00}%" :
                gear.FlagSelected ? "+3 ROCKETS" : gear.Selected==1 ? "+12 MINICARS" : "+2 CARTRIDGES" : player.Prompt;
            if (!string.IsNullOrEmpty(caption))
            {
                var progress=supply!=null && supply.Active ? supply.Progress : player.DoorProgress;
                var box=Tag(frame.center.x-TextWidth(caption)*.5f,top+height*.942f,caption,progress>0 ? pad : 0);
                if(progress>0) Meter(box,progress,ValleyOsd.Yellow);
            }
            var d=new Rect(left+width*.69f,top+height*.817f,width*.245f,height*.057f);
            Label(d,"AUG 18 '01",stamp);
            d.y+=height*.051f;
            Label(d,TapeClock(seconds),stamp);
            CombatWarning(frame);
            if(player.CombatScore>0)RightTag(frame,top+height*.153f,"SCORE  "+player.CombatScore);
            var body=player.GetComponent<ValleyNajin>();
            bool thirdPerson=body&&body.ThirdPersonView;
            if(((thirdPerson||gear.FlagSelected)?gear.Visible:gear.ShowReticle) && !player.Rewinding && !player.Incapacitated && !player.CombatBoundary.Active)
            {
                var offset=thirdPerson?body.ThirdPersonReticleOffset:gear.ReticleOffset;
                if(gear.FlagSelected)FlagCaseReticle(frame.center,height,gear.Aim);
                else Reticle(frame,offset,gear.Aim,thirdPerson);
            }
            if(Time.unscaledTime<player.ImpactUntil||Time.unscaledTime<player.KillUntil)HitOverlay(frame,gear.FlagSelected?frame.center:MarkerBounds(frame,thirdPerson?body.ThirdPersonReticleOffset:gear.ReticleOffset,gear.Aim,thirdPerson).center);
        }

        void FlagCaseReticle(Vector2 center,float height,float aim)
        {
            float step=height*Mathf.Lerp(.018f,.024f,aim),pixel=Mathf.Max(1,height*.0014f);
            Fill(new Rect(center.x-pixel*.5f,center.y-step*.65f,pixel,step*4.25f),paper);
            for(int i=0;i<4;i++)
            {
                float span=step*(.85f-.13f*i),y=center.y+step*i;
                Fill(new Rect(center.x-span,y,span*2,pixel),paper);
                Label(new Rect(center.x+span+4,y-step*.48f,72,22),$"{10+i*10} m",text);
            }
        }

        void CombatWarning(Rect frame)
        {
            if(!player.PlaybackStarted||player.Health<=0||!player.CombatBoundary.Active)return;
            var h=frame.height;var box=new Rect(frame.center.x-frame.width*.35f,frame.center.y-h*.12f,frame.width*.70f,h*.24f);
            Fill(box,navy);
            Label(new Rect(box.x,box.y+h*.009f,box.width,h*.058f),"맵을 이탈하고 있습니다!",boundaryText);
            Label(new Rect(box.x,box.y+h*.063f,box.width,h*.049f),"10초 이내에 플레이 가능 영역으로 돌아오십시오.",boundaryText);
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
                stamp=new GUIStyle(text) {alignment=TextAnchor.MiddleRight};
                title=new GUIStyle(text);
                koreanFont=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,18);
                boundaryText=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,font=koreanFont};
                dialogue=new GUIStyle(boundaryText){wordWrap=false,clipping=TextClipping.Clip};
                boundaryNumber=new GUIStyle(text){alignment=TextAnchor.MiddleCenter};
                button=new GUIStyle {font=tapeFont,alignment=TextAnchor.MiddleCenter};
            }
            text.normal.textColor=stamp.normal.textColor=title.normal.textColor=paper;
            text.fontSize=Mathf.Max(10,Mathf.RoundToInt(height*.022f));
            button.fontSize=Mathf.RoundToInt(height*.024f);
            stamp.fontSize=Mathf.RoundToInt(height*.040f);
            title.fontSize=Mathf.RoundToInt(height*.102f);
            boundaryText.fontSize=Mathf.RoundToInt(height*.030f);boundaryNumber.fontSize=Mathf.RoundToInt(height*.100f);
            boundaryText.normal.textColor=paper;
            dialogue.fontSize=text.fontSize;
            dialogue.normal.textColor=paper;
            boundaryNumber.normal.textColor=ValleyOsd.Yellow;
        }

        bool MenuChoice(Rect rect,string value)
        {
            bool hover=rect.Contains(Event.current.mousePosition);
            var ink=hover?ValleyOsd.Shade:Color.white;
            button.normal.textColor=button.hover.textColor=button.active.textColor=button.focused.textColor=ink;
            Fill(rect,hover?ValleyOsd.Yellow:ValleyOsd.Menu);
            Fill(new Rect(rect.x,rect.y,Mathf.Max(2,rect.height*.09f),rect.height),hover?ValleyOsd.Shade:ValleyOsd.Cyan);
            return GUI.Button(rect,value,button);
        }

        void Menu(Rect frame)
        {
            var x=frame.x+frame.width*.086f;
            var y=frame.y+frame.height*.193f;
            Tag(x,y,"FIELD TAPE 01");
            var heading=new Rect(x,y+frame.height*.058f,frame.width*.73f,frame.height*.251f);
            Fill(heading,navy);
            heading.x+=frame.width*.036f;
            Label(heading,"VALLEY\nCAMCORDER",title);
            Tag(x,y+frame.height*.340f,"HWAYANG VALLEY, AUGUST 18, 2001");
            var play=new Rect(x,y+frame.height*.405f,frame.width*.235f,frame.height*.068f);

            var resume=player.PlaybackStarted ? "RESUME" : "PLAY TAPE";
            if(MenuChoice(play,resume)) player.StartValley(true);
            play.x+=play.width+frame.width*.021f;
            play.width=frame.width*.169f;
            if(MenuChoice(play,"WINDOWED")) player.StartValley(false);
            var legend=new Rect(x,y+frame.height*.521f,frame.width*.83f,frame.height*.232f);
            Fill(legend,navy);
            var presetButton=new Rect(play.xMax+frame.width*.021f,play.y,frame.width*.235f,play.height);
            if(MenuChoice(presetButton,"GRAPHICS "+GraphicsLabels[graphicsPreset]))
            {
                SelectGraphicsPreset((graphicsPreset+1)%GraphicsLabels.Length);
            }
            for(int i=0;i<Controls.Length;i++)
            {
                var cell=new Rect(legend.x+frame.width*.014f+i%3*legend.width/3,
                    legend.y+frame.height*.008f+i/3*legend.height/6,legend.width/3,legend.height/6);
                Label(cell,Controls[i],text);
            }
        }

        void Corners(Rect frame)
        {
            var inset=frame.height*.026f;
            var length=frame.height*.026f;
            var line=new Color(.92f,.91f,.72f,.62f);
            for(int i=0;i<4;i++)
            {
                var right=(i&1)!=0;
                var bottom=(i&2)!=0;
                var x=right ? frame.xMax-inset : frame.xMin+inset;
                var y=bottom ? frame.yMax-inset : frame.yMin+inset;
                Fill(new Rect(right ? x-length : x,y,length,1),line);
                Fill(new Rect(x,bottom ? y-length : y,1,length),line);
            }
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
            if(t>0){
                float r=pixel*1.25f;
                Fill(new Rect(center.x-r,center.y-r,2*r,2*r),new Color(.03f,.06f,.08f,t*.68f));
                Fill(new Rect(center.x-r*.6f,center.y-r*.6f,1.2f*r,1.2f*r),new Color(paper.r,paper.g,paper.b,t));
            }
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
