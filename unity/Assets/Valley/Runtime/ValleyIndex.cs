using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        enum Page { Title, Single, Battle, Options, Credits, Difficulty, Maps, Player, Vehicles, Bicycle, Pause, Match, Display, Optics }
        Page page;
        int category,slot,styleGroup,cycleGroup,difficulty=1;
        internal float brightness=1;
        bool fullScreen=true;
        IndexPreview preview;
        ValleyBicycle displayBike;
        Texture2D citadelImage,mapImage,blockImage,quarterName;
        GUIStyle osd;
        static readonly Color tapeBlue=new Color32(3,56,166,255),mint=new Color32(128,207,199,255),
            cursor=new Color32(224,220,119,255), phosphor=new Color32(126,233,77,255), black=new Color32(25,25,26,255);
        static readonly string[] pages={"ZULY 00","MAIN MENU","CUSTOM BATTLE","OPTIONS","CREDITS","NPC LEVEL",
            "MAP INDEX","PLAYER INDEX","VEHICLE INDEX","BICYCLE","PAUSE","MATCH RULES","GRAPHICS","CAMERA"};
        static readonly string[] categories={"MELEE","PISTOLS","PDW","ASSAULT","SNIPER","SHOTGUNS","LAUNCHER","MISC","CLOTHES","EXTRAS","RIFLES","EXPLOSIVES","MACHINE GUN"};
        // Presentation order is independent of the saved equipment and category IDs.
        static readonly int[] armoryTabs={10,3,2,12,4,1,5,6,11,0,7,8,9};
        static readonly string[] clothing={"T-SHIRT","TANK TOP","SHORTS","CAP","BRACELET","EARRINGS","NECKLACE","SNEAKERS","SOCKS","HEADBAND","ARMOR"};
        static readonly string[] parts={"BASKET","HANDLEBAR","RIMS","TAIL LAMP","TRAINERS","BEADS","SADDLE","CHAIN GUARD","FRAME"};
        static readonly string[] colors={"STOCK","BLUE","RED","YELLOW","MINT","PINK","BLACK"};
        static readonly string[] baskets={"YELLOW","BLUE SLOT","RED VENT","MINT","PINK SLOT","BLUE VENT","BLACK"};
        static readonly string[] lamps={"OFF","RED","AMBER"};
        static readonly int[][] byCategory={
            new[]{ValleyMelee.Club,ValleyMelee.Yedo},new[]{2,6,7,8,9,ValleyEagle.TEC9},new[]{3,10,11,21,ValleyEagle.MP7},
            new[]{20,22,23,24,25,ValleyEagle.FN2000,ValleyEagle.SCAR,ValleyEagle.G11,ValleyEagle.FFAR},
            new[]{19,26,27,29,ValleyEagle.Model700},new[]{12,13,14,15,28},new[]{5},new[]{ValleyResupply.Slot,ValleyResupply.AidSlot},
            null,null,new[]{1,18},new[]{30,31,32},new[]{35,36}};
        static readonly string[] item={"","MINI CAR RIFLE","MINI CAR PISTOL","MARBLE SMG","EMPTY","FLAG CASE","DESERT EAGLE","GLOCK 18","REVOLVER","M9","MAC-10","UZI","SPAS-12","M1887","M1897","M30","RESUPPLY DUFFEL","FIRST AID KIT","FAL","KAR98","M16","MP5","ACR","AK74U","AKM","AUG","AWM","BARRETT .50","BENELLI M4","CHEYTAC","MAGIC WAND","BREAD BANK","PIG TIMER","GYM CLUB","PARENTS YEDO","M60","PECHENEG","FN2000","SCAR","MP7","TEC-9","H&K G11","FFAR","REMINGTON MODEL 700"};
        static readonly string[] levels={"EASY","NORMAL","HARD"};
        static readonly int[][] pixels={
            null,
            new[]{0x0180,0x03c0,0xfffc,0x87ff,0x0d80,0x04c0,0x00c0},
            new[]{0x1010,0x3ff8,0x3ff8,0x1f00,0x1d00,0x3800,0x3800},
            new[]{0x0e10,0x1ff8,0x7ffe,0x48a0,0x0ca0,0x08a0,0x00e0},
            new[]{0x0780,0x3790,0x07c4,0xe7e0,0x07fe,0x37ff,0x073f},
            new[]{0x0240,0xfffe,0x8002,0xfffe,0x0900,0x0900,0x0800},
            new[]{0x2010,0x7ffe,0x7ffe,0x3f80,0x39c0,0x3800,0x7800},
            new[]{0x7ffc,0x7ffc,0x3b00,0x3f00,0x3800,0x3000,0x6000},
            new[]{0x0380,0x7fff,0x3fff,0x1f80,0x3280,0x31c0,0x7000},
            new[]{0x2010,0x7ffe,0x3ffc,0x3a00,0x3e00,0x3800,0x7000},
            new[]{0x8040,0x83ff,0xffff,0x8160,0x01c0,0x0100,0x0100},
            new[]{0x0824,0x0fff,0x7fff,0x4148,0x4180,0x0180,0x0180},
            new[]{0x0000,0x0820,0x3fff,0xc7fe,0x8800,0x0800,0x0000},
            new[]{0,0x0100,0x1fff,0x7ffc,0xe800,0x3000,0},
            new[]{0,0x0102,0x1fff,0xfffc,0xe8f0,0xc000,0},
            new[]{0,0x0102,0x3fff,0xfffe,0xea00,0xc400,0},
            new[]{0x07e0,0x0810,0x3ffc,0x6db6,0xeff7,0x6db6,0x3ffc},
            new[]{0x07e0,0x0420,0x3ffc,0x3e7c,0x381c,0x3e7c,0x3ffc}
        };
        void Icon(Rect rect,int gear){
            if(gear>=18){
                float u=Mathf.Min(rect.width/26,rect.height/11);
                float left=rect.center.x-u*13,top=rect.center.y-u*5;
                void Ink(float x,float y,float w,float h)=>Fill(new Rect(left+u*x,top+u*y,w*u,h*u),paper);
                if(gear==ValleyMelee.Club){Ink(2,5,18,2);Ink(1,4,2,4);Ink(10,4,13,4);Ink(14,3,8,6);Ink(23,5,1,2);return;}
                if(gear==ValleyMelee.Yedo){Ink(1,5,23,1);Ink(7,2,1,7);Ink(8,4,15,1);Ink(2,6,1,3);Ink(3,8,4,1);Ink(24,4,1,1);return;}
                if(gear==30){Ink(12,4,2,6);Ink(9,2,8,2);Ink(11,1,4,5);Ink(12,0,2,1);return;}
                if(gear==31){Ink(5,3,10,6);Ink(7,1,6,2);Ink(18,1,3,8);return;}
                if(gear==32){Ink(6,2,13,6);Ink(18,4,3,3);Ink(15,1,2,2);Ink(7,8,2,2);Ink(15,8,2,2);return;}
                if(gear==ValleyEagle.G11){
                    Ink(1,3,14.2f,3.72f);Ink(15,3.81f,10,2.8f);Ink(15.1f,3.34f,9.2f,.55f);
                    Ink(8.5f,1.25f,7.5f,.91f);Ink(8.1f,1,1,1.4f);Ink(9.8f,2,.71f,1.1f);
                    Ink(14.9f,2,.6f,1.2f);Ink(9.9f,6.6f,2,1.95f);Ink(9.19f,8.11f,2.15f,1.7f);
                    Ink(11.8f,7.7f,2.4f,.48f);Ink(13.8f,6.46f,.53f,1.54f);return;
                }
                if(gear==ValleyEagle.FFAR){
                    Ink(1,2.55f,3.2f,4.1f);Ink(3.8f,2.85f,4.8f,2.42f);Ink(7.6f,2.18f,12.1f,3.12f);
                    Ink(6,5.21f,2.17f,4.07f);Ink(6.18f,9.14f,1.7f,.5f);Ink(9.59f,5,1.5f,1.6f);
                    Ink(10.68f,5.09f,1.76f,1.4f);Ink(10.2f,6.38f,1.75f,2);Ink(9.99f,8.12f,1.67f,.72f);
                    Ink(10,1.08f,6.33f,.5f);Ink(10.38f,.52f,.69f,1.8f);Ink(15.31f,.52f,.69f,1.91f);
                    Ink(19.45f,3.81f,5.45f,.72f);Ink(23.41f,3.58f,1.4f,1.2f);return;
                }
                if(gear==ValleyEagle.Model700){
                    Ink(1,4.6f,4.35f,2.35f);Ink(1,6.6f,1.5f,.88f);Ink(4,4.6f,13.95f,1.62f);
                    Ink(5.63f,6,1.35f,1.04f);Ink(6,6.89f,1.05f,.61f);Ink(7.12f,6.68f,1.7f,.44f);
                    Ink(8.75f,5.9f,.37f,1.12f);Ink(17.82f,4.6f,7.12f,.56f);Ink(7.01f,2.32f,7.52f,.63f);
                    Ink(6.44f,2.11f,1.8f,1.1f);Ink(9.08f,1.8f,.91f,1.81f);Ink(12.17f,2.1f,1.23f,1.05f);
                    Ink(13.39f,1.69f,1.5f,1.91f);Ink(8,2.98f,.54f,1.74f);Ink(10.98f,2.98f,.55f,1.74f);return;
                }
                if(gear==ValleyEagle.TEC9){
                    Ink(5,2,14.8f,1.87f);Ink(6.3f,1.31f,1.91f,.81f);Ink(17,1.34f,1.7f,.81f);
                    Ink(19.8f,2.46f,.9f,.86f);Ink(5.5f,3.68f,9.5f,1.04f);
                    Ink(7,4.17f,2.04f,1.56f);Ink(6.29f,5.65f,2.24f,1.71f);Ink(5.45f,7.24f,2.38f,1.03f);
                    Ink(8.2f,5.81f,4,.49f);Ink(11.41f,4.29f,2.38f,2.17f);
                    Ink(11.81f,6.43f,1.63f,3.47f);return;
                }
                if(gear==ValleyEagle.FN2000){
                    Ink(1,3,19,2.3f);Ink(1.3f,5,4.7f,2);Ink(1.3f,6.72f,1.25f,.9f);
                    Ink(6.2f,5,2.55f,4.35f);Ink(7,8.4f,2.35f,1.2f);
                    Ink(10.86f,5,1.77f,2.13f);Ink(9.91f,6.9f,1.97f,1.25f);
                    Ink(8.3f,6.29f,2.99f,.78f);Ink(14,5,5,.91f);Ink(15,5.86f,3,.6f);
                    Ink(9.7f,2,9.6f,1.03f);Ink(10.35f,1.24f,1,.97f);Ink(18.3f,1,1,1.2f);
                    Ink(20,3.74f,4.9f,.69f);Ink(23.36f,3.44f,1.55f,1.25f);return;
                }
                if(gear==ValleyEagle.SCAR){
                    Ink(1.07f,3,16.9f,2.46f);Ink(1,3,1.48f,4.9f);Ink(2,4,1.15f,2.77f);
                    Ink(6.67f,2.65f,12.2f,1.62f);Ink(7.3f,1.4f,1.14f,1.61f);
                    Ink(8.02f,5,1.8f,2.84f);Ink(7.21f,7,1.92f,1.83f);
                    Ink(11.41f,5,2.58f,4.02f);Ink(11.03f,8.1f,3.36f,.77f);
                    Ink(18.3f,1.18f,.92f,3.89f);Ink(18.15f,.98f,1.23f,.69f);
                    Ink(18.1f,3.81f,6.32f,.72f);Ink(23.5f,3.55f,1.54f,1.28f);return;
                }
                if(gear==ValleyEagle.MP7){
                    Ink(1,2.9f,1.5f,4.09f);Ink(2,3.12f,9,.69f);Ink(9.18f,2.2f,12.93f,2.96f);
                    Ink(10,1.35f,2.44f,1);Ink(18.3f,1.35f,2.44f,1);
                    Ink(12.38f,5,2.11f,3.55f);Ink(13,7.68f,2.08f,2.07f);
                    Ink(14.5f,5.89f,2.18f,.64f);Ink(16.4f,5,.58f,1.07f);
                    Ink(19.39f,5,1.46f,3.28f);Ink(22,3.2f,2.72f,.92f);return;
                }
                if(ValleyEagle.IsBeltGun(gear)){
                    // Bipod, receiver, ammunition carrier and butt silhouette.
                    Ink(6,3,8,3);Ink(8,6,1.4f,2.8f);Ink(13,4,12,1);Ink(15,5.2f,7,.7f);
                    Ink(22,2.2f,.85f,2);Ink(23.6f,3.75f,1.8f,1.5f);
                    if(gear==35){
                        Ink(1,3.6f,6,2.4f);Ink(1,4,1.2f,3.5f);Ink(9.9f,4,3,5.4f);
                        Ink(11,1,1,2.6f);Ink(13,3,5,2.55f);
                    }else{
                        Ink(1,3.6f,6,.9f);Ink(1,3.6f,1,4);Ink(1,6.2f,4,.9f);
                        Ink(4.7f,5,1.6f,1.5f);Ink(10.5f,5,3.6f,4.7f);
                        Ink(14,1.92f,4,.7f);Ink(14,2,1,2);Ink(17,2,1,2);
                    }
                    return;
                }
                bool glass=gear is 19 or 26 or 27 or 29;
                float end=gear==21?19:gear==23?21:25;
                Ink(1,4,glass?15:18,2);Ink(14,4,end-14,1);Ink(end-1,3.5f,1,2);
                Ink(1,5,4,2);Ink(1,6,1,2);Ink(7,5,2,4);
                if(glass){Ink(7,1,8,1);Ink(14,0,2,3);Ink(9,2,1,2);Ink(12,2,1,2);}
                else {Ink(7,3,5,1);Ink(end-4,2,1,2);}
                if(gear==20){Ink(7,2,1,2);Ink(7,1,5,1);Ink(11,1,1,3);}
                if(gear==28)Ink(14,5,9,1);
                else if(gear!=19){
                    int mx=gear==25?4:11;
                    Ink(mx,5,2,glass?2:4);
                    if(gear is 23 or 24 or 21)Ink(mx+1,8,2,2);
                }
                return;
            }
            float d=Mathf.Floor(Mathf.Min(rect.width/16,rect.height/7));
            for(int y=0;y<7;y++)
                for(int x=0;x<16;x++)
                    if((pixels[gear][y]&(32768>>x))!=0)
                        Fill(new Rect(rect.center.x+(x-8)*d,rect.center.y+(y-3.5f)*d,d,d),paper);
        }
        void Caption(Rect rect,string value,int size,Color color,bool shadow=true){
            osd??=new GUIStyle{alignment=TextAnchor.MiddleCenter,font=tapeFont};
            osd.fontSize=size;
            osd.normal.textColor=color;
            if(size<34&&Screen.height<850)osd.fontSize=size+2;
            osd.fontSize=Mathf.Min(osd.fontSize,Mathf.FloorToInt((rect.width-6)/Mathf.Max(1,value.Length*.63f)));
            if(shadow)Label(rect,value,osd);
            else TapeOsd.Print(rect,value,osd);
        }
        bool Choice(Rect rect,string value,bool selected=false,bool available=true,int size=24){
            bool lit=available&&(selected||rect.Contains(Event.current.mousePosition));
            if(lit)Fill(rect,cursor);
            Caption(rect,value,size,!available?new Color(.67f,.75f,.85f):lit?Color.black:paper,!lit);
            return available&&GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }
        bool Row(int n,string value,bool available=true,bool selected=false){
            int y=page==Page.Title?246:174;
            float x=page==Page.Pause?341:320;
            var r=new Rect(x,y+59*n,334,47);
            Fill(new Rect(x-57,r.y,47,47),selected?cursor:mint);
            Caption(new Rect(x-57,r.y,47,47),(n+1).ToString("00"),24,tapeBlue,false);
            return Choice(r,value,selected,available,30);
        }
        bool BattleLaunchButton(){
            // Leave the numbered rows for setup. This is the only action that starts play.
            var r=new Rect(243,529,474,74);
            bool hot=r.Contains(Event.current.mousePosition);
            var ink=hot?Color.white:ValleyOsd.Yellow;
            Fill(new Rect(r.x+5,r.y+6,r.width,r.height),ValleyOsd.Shade);
            Fill(r,ink);
            Fill(new Rect(r.x+4,r.y+4,66,r.height-8),tapeBlue);
            for(int i=0;i<16;i++)Fill(new Rect(r.x+29+i*1.4f,r.center.y-16+i,1.6f,32-2*i),ink);
            Caption(new Rect(r.x+69,r.y,r.width-72,r.height),"START BATTLE",38,ValleyOsd.Shade,false);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        readonly IndexPreview[] cars=new IndexPreview[2];
        int editing=-1;
        static HouseKit ModelKit(int i)=>i==0?ValleyStrategicView.ArmorProfile:ValleyStrategicView.scoutProfile;
        IndexPreview storedPlayer;
        void PrepareStudio(){
            if(askedBattle||InDeploymentSetup||!player||!player.ReadyForMenu||!player.Paused||player.PlaybackStarted||
                player.StrategicView&&player.StrategicView.Active||
                page is Page.Player or Page.Bicycle or Page.Vehicles||
                reviewOptions&&!BattleRules.Has("--menu-speed"))return;
            storedPlayer??=new IndexPreview(null,parked:true);
            storedPlayer.PreparePlayer();
        }
        void ClosePreview(bool navigating=false){
            // Park only the avatar in the pre-battle menus. Never carry its
            // stage, camera or hand rig into a match or across scene loads.
            if(navigating&&page==Page.Player&&preview!=null&&!InDeploymentSetup&&
                player&&!player.PlaybackStarted){
                storedPlayer?.Close();
                storedPlayer=preview;
                storedPlayer.Park();
                preview=null;
            }else if(!navigating){
                storedPlayer?.Close();
                storedPlayer=null;
            }
            preview?.Close();preview=null;editing=-1;
            for(int i=0;i<2;i++){cars[i]?.Close();cars[i]=null;}
        }
        void EditVehicle(int id){
            if(ValleyBlock.TrackOnly)id=0;
            editing=id;
            if(player.StrategicView)player.StrategicView.kit=ModelKit(id);
        }
        internal void SetupVehicle(bool scout){
            InDeploymentSetup=true;
            Open(Page.Vehicles);
            EditVehicle(scout?1:0);
        }
        static readonly string[] series={"","COTTAGE","SUN","CASTLE","MUSHROOM","ORBIT"};
        static readonly string[] loadout={"HUNTER CANNON","ROCKET   /   8","FLAMETHROWER"};
        void VehicleEditor(){
            var view=cars[editing];
            var area=new Rect(20,86,514,510);
            Cell(area,true);
            GUI.DrawTexture(new Rect(area.x+5,area.y+5,area.width-10,area.height-10),view.image,ScaleMode.ScaleToFit);
            var e=Event.current;
            if(area.Contains(e.mousePosition)&&e.type==EventType.MouseDrag){view.Turn(-e.delta.x*.65f,e.delta.y*.55f);e.Use();}
            Caption(new Rect(20,598,514,37),editing==0?"HOUSE ARMOR":"SCOUT   /   4 SEATS",26,paper);
            Caption(new Rect(20,650,514,44),"DRAG TO ROTATE   /   AUTO APPLY",20,paper);
            var kit=ModelKit(editing);

            var before=(kit.hull,kit.cabin,kit.wheel,kit.main,kit.tracks,kit.scout,kit.flameScout);
            bool prev=GUI.changed;GUI.changed=false;
            bool scout=editing==1;
            bool Key(int x,int y,int width,string label,bool active){
                var r=new Rect(x,y,width,44);
                Fill(r,active?cursor:tapeBlue);
                return Choice(r,label,active,true,21);
            }
            void Section(int y,string label){
                Fill(new Rect(555,y+13,14,14),mint);
                Caption(new Rect(578,y,355,38),label,20,mint);
            }
            if(Key(555,86,185,"HOUSE ARMOR",!scout)&&scout){EditVehicle(0);return;}
            if(!ValleyBlock.TrackOnly&&Key(749,86,185,"SCOUT",scout)&&!scout){EditVehicle(1);return;}
            Section(147,"01   /   "+kit.Role);
            int col=0;
            foreach(int i in scout?HouseKit.Scouts:HouseKit.Houses){
                int width=scout?97:77;
                string tag=scout?i==5?"A1":i==4?"A2":i==7?"S1":"S2":i==3?"F1":i==4?"F2":i==1?"S1":i==2?"S2":"AMP";
                bool active=scout?kit.scout==i:kit.hull==i;
                if(Key(555+width*col++,190,width-8,tag,active)&&!active){
                    if(scout)kit.ScoutSet(i);else kit.Preset(i,kit.tracks);
                }
            }
            Section(251,scout?"02   /   SCOUT 0"+kit.scout:"02   /   "+series[kit.hull]);
            if(!scout){
                if(ValleyBlock.TrackOnly)Caption(new Rect(555,294,379,44),"TRACKS ONLY",22,paper);
                else if(Key(555,294,185,"WHEELS",!kit.tracks)&&kit.tracks)kit.Preset(kit.hull,false);
                if(!ValleyBlock.TrackOnly&&Key(749,294,185,"TRACKS",kit.tracks)&&!kit.tracks)kit.Preset(kit.hull,true);
                Section(354,"03   /   PRIMARY");
                for(int i=0;i<3;i++)if(Key(555,397+51*i,379,loadout[i],kit.main==i))kit.main=i;
            }else{
                Caption(new Rect(555,294,379,44),"4 SEATS   /   2 ROCKETS",22,paper);
                Section(354,kit.Assault?"03   /   AUXILIARY":"03   /   SUPPORT");
                if(kit.Assault){
                    if(Key(555,397,185,"MG",!kit.flameScout))kit.flameScout=false;
                    if(Key(749,397,185,"FLAME",kit.flameScout))kit.flameScout=true;
                }else Caption(new Rect(555,397,379,44),"J SUPPLY   K FIRST AID",20,paper);
                Caption(new Rect(555,458,379,44),"1-4 SEAT   SPACE ROOF",20,paper);
                Caption(new Rect(555,505,379,44),"E WINDOW   X REPAIR",20,paper);
            }
            Caption(new Rect(555,563,379,44),ValleyBlock.TrackOnly&&!InDeploymentSetup?
                $"DEPLOYMENT COST   {BattleRules.Selection.MotorPrice(kit)} PTS":
                $"COST {ValleyPlayer.Price(kit)}   /   SCORE {player.CombatScore}",20,mint);
            if(InDeploymentSetup&&Key(555,652,160,"ON FOOT",false)){
                player.StrategicView.houseSelected=false;Back();return;
            }
            if(before!=(kit.hull,kit.cabin,kit.wheel,kit.main,kit.tracks,kit.scout,kit.flameScout)){
                var angles=view.Angles;view.Close();
                cars[editing]=new IndexPreview(null,player,kit);
                cars[editing].SetAngles(angles);
            }
            GUI.changed|=prev;

        }
        bool askHome,returningHome;
        void PauseChoices(){
            if(returningHome){
                Caption(new Rect(142,281,676,58),"RETURNING TO MAIN MENU",32,mint);
                return;
            }
            if(!askHome){
                Fill(new Rect(226,146,508,280),ValleyOsd.Shade);
                Fill(new Rect(226,146,508,5),mint);
                if(Row(0,"RESUME"))Back();
                if(Row(1,"OPTIONS"))Open(Page.Options);
                if(Row(2,"MAIN MENU"))askHome=true;
                if(Row(3,"EXIT GAME"))Application.Quit();
                return;
            }
            var box=new Rect(131,206,698,273);
            Fill(box,ValleyOsd.Shade);
            Fill(new Rect(box.x,box.y,box.width,5),mint);
            Caption(new Rect(140,235,680,52),"RETURN TO MAIN MENU?",33,paper);
            Caption(new Rect(140,298,680,40),"YOUR CURRENT BATTLE WILL END.",21,mint);
            if(Choice(new Rect(215,375,244,60),"YES",false,true,30)){
                returningHome=true;
                player.SaveLoadout();
                Replay(5);
            }
            if(Choice(new Rect(501,375,244,60),"NO",false,true,30))askHome=false;
        }
        // Route optional test inputs through the exact same IMGUI controls.
        void MenuInput(System.Action show){
            if(pendingTap==null||Event.current.type!=EventType.Layout){show();return;}
            var layout=Event.current;
            var tap=pendingTap;pendingTap=null;
            try{Event.current=tap;Event.current.mousePosition=pendingPosition;show();}
            finally{Event.current=layout;}
        }
        void Open(Page target){
            askHome=false;
            DismissNumber(false);
            if(page is Page.Options or Page.Display or Page.Optics)SaveOptions();
            if(page==Page.Match)SaveMatch();
            ClosePreview(true);
            lastClick=-1;
            page=target;
            if(!FrontEnd)ShowStudio();
        }
        void ShowStudio(){
            if(page==Page.Vehicles)for(int i=0;i<(ValleyBlock.TrackOnly?1:2);i++)cars[i]=new IndexPreview(null,player,ModelKit(i));
            if(page==Page.Player){
                ClearPresetPrompt();
                preview=storedPlayer;
                storedPlayer=null;
                if(preview==null)preview=new IndexPreview(null);
                else preview.ReopenPlayer();
            }
            if(page==Page.Bicycle||page==Page.Vehicles&&!ValleyBlock.TrackOnly){
                if(!displayBike)displayBike=player.Showroom;
                if(displayBike)preview=new IndexPreview(displayBike);
            }
        }
        internal bool InDeploymentSetup {get;private set;}
        internal void SetupFromMap(bool cycle){
            InDeploymentSetup=true;
            Open(cycle?Page.Bicycle:Page.Player);
        }
        internal void OpenMapPause()=>Open(Page.Pause);
        bool MapPause=>player&&player.StrategicView&&player.StrategicView.MapPaused;
        void Back(){
            if(returningHome)return;
            if(askHome){askHome=false;return;}
            if(editing>=0&&!InDeploymentSetup){editing=-1;return;}
            if(MapPause&&page==Page.Pause){player.StrategicView.ToggleMapPause();return;}
            if(InDeploymentSetup){
                InDeploymentSetup=false;
                Open(Page.Battle);
                return;
            }
            if(page==Page.Pause){player.PlayTape(fullScreen);return;}
            Open(page switch{
                Page.Single or Page.Credits=>Page.Title,
                Page.Optics=>Page.Display,
                Page.Display=>Page.Options,
                Page.Options=>MapPause||player&&player.PlaybackStarted?Page.Pause:Page.Title,
                Page.Battle=>Page.Single,Page.Bicycle=>Page.Vehicles,_=>Page.Battle
            });
        }
        void Menu(Rect frame){
            if(!InDeploymentSetup&&player&&player.PlaybackStarted&&page!=Page.Options&&page!=Page.Display&&page!=Page.Optics)page=Page.Pause;
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(frame.position,Quaternion.identity,new Vector3(frame.width/960,frame.height/720,1));
            try{if(pendingTap==null)MenuBody();else MenuInput(MenuBody);}
            finally{GUI.matrix=matrix;}
        }
        void MenuBody(){
            bool index=page>=Page.Maps&&page<=Page.Bicycle;
            if(index)Fill(new Rect(0,61,960,659),black);
            if(!MapPause&&player&&player.PlaybackStarted&&!InDeploymentSetup&&
                page is Page.Pause or Page.Options or Page.Display or Page.Optics){
                var veil=ValleyOsd.Shade;
                veil.a=page==Page.Pause?.50f:.83f;
                Fill(new Rect(0,0,960,720),veil);
            }
            string heading=pages[(int)page];
            if(index)Caption(new Rect(0,0,960,60),"< "+heading+" >",38,paper);
            else{
                bool titleScreen=page==Page.Title;
                int y=titleScreen?96:52;
                Fill(new Rect(24,y+16,174,42),mint);
                Fill(new Rect(762,y+16,174,42),mint);
                Caption(new Rect(201,y-20,558,112),heading,titleScreen?94:52,paper);
            }
            switch(page){
                case Page.Title:
                    if(Row(0,"SINGLE PLAYER"))Open(Page.Single);
                    Row(1,"MULTIPLAYER (N/A)",false);
                    if(Row(2,"OPTIONS"))Open(Page.Options);
                    if(Row(3,"CREDITS"))Open(Page.Credits);
                    if(Row(4,"EXIT"))Application.Quit();
                    break;
                case Page.Pause:
                    PauseChoices();


                    break;
                case Page.Single:
                    Row(0,"CAMPAIGN (N/A)",false);
                    if(Row(1,"CUSTOM BATTLE"))Open(Page.Battle);
                    break;
                case Page.Battle:
                    if(Row(0,"MAP   "+ValleyBlock.Label))Open(Page.Maps);
                    if(Row(1,"PLAYER SETUP"))Open(Page.Player);
                    if(Row(2,"VEHICLE SETUP"))Open(Page.Vehicles);
                    if(Row(3,"NPC LEVEL   "+levels[difficulty]))Open(Page.Difficulty);
                    if(Row(4,"MODE / RULES"))Open(Page.Match);
                    Caption(new Rect(96,471,768,43),BattleRules.Title(BattleRules.Selection.mode)+"   /   "+BattleRules.Selection.Players+" NPC",24,mint);
                    if(BattleLaunchButton())RequestBattle();
                    if(player&&player.StrategicView&&!string.IsNullOrEmpty(player.StrategicView.Unavailable))Caption(new Rect(94,621,772,30),player.StrategicView.Unavailable,20,cursor);
                    break;
                case Page.Match:MatchMenu();break;
                case Page.Difficulty:
                    for(int i=0;i<3;i++)if(Row(i,levels[i],true,difficulty==i)){
                        SetLevel(i);
                    }
                    break;
                case Page.Optics:ShowOptics();break;
                case Page.Display:DisplayMenu();break;
                case Page.Options:
                    var e=Event.current;
                    if(e.button==0&&(e.type==EventType.MouseDown||e.type==EventType.MouseDrag||e.type==EventType.MouseUp)){
                        bool captured=draggingOption>=0;
                        AdjustOptions(e.mousePosition,e.type==EventType.MouseDown,e.type!=EventType.MouseUp);
                        if(captured||draggingOption>=0)e.Use();
                    }
                    Slider(0,"VOLUME",AudioListener.volume,0,1);
                    Slider(1,"BRIGHTNESS",brightness,.55f,1.55f);
                    Slider(2,"MOUSE SPEED",LookSpeed,.25f,2.5f);
                    if(Row(3,"GRAPHICS   "+GraphicsLabels[graphicsPreset]))Open(Page.Display);
                    if(Row(4,fullScreen?"FULLSCREEN":"WINDOWED")){fullScreen=!fullScreen;ApplyWindow();SaveOptions();}
                    if(Row(5,"INSPECT    "+ValleyEquipment.InspectionKey.ToString().ToUpperInvariant()))ValleyEquipment.NextInspectionKey();
                    if(Row(6,"NPC LEVEL   "+levels[difficulty]))SetLevel((difficulty+1)%3);
                    if(pipeline)Caption(new Rect(114,588,732,38),
                        $"{Mathf.RoundToInt(view.pixelWidth*pipeline.renderScale)} X {Mathf.RoundToInt(view.pixelHeight*pipeline.renderScale)}   /   SHADOWS {pipeline.shadowDistance:0} M   /   LOD {QualitySettings.lodBias:0.00}",18,paper);
                    break;
                case Page.Credits:
                    Caption(new Rect(120,164,720,80),"ZULY 00",64,paper);
                    Caption(new Rect(120,258,720,60),"STARRING   KANG NAJIN",30,paper);
                    Caption(new Rect(120,316,720,56),"ENGINE   UNITY",28,paper);
                    Caption(new Rect(58,404,844,30),"DAEJEON  /  LANDSCAPE DATA",21,mint);
                    Caption(new Rect(38,447,884,29),"© OpenStreetMap contributors  /  openstreetmap.org/copyright  /  ODbL",18,paper);
                    Caption(new Rect(38,479,884,29),"Terrain  /  NASA - USGS SRTM via AWS Terrain Tiles",18,paper);
                    Caption(new Rect(38,511,884,29),"© ESA WorldCover project 2021  /  CC BY 4.0",18,paper);
                    Caption(new Rect(38,543,884,29),"Contains modified Copernicus Sentinel data (2021) processed by ESA WorldCover consortium",16,paper);
                    break;
                case Page.Maps:case Page.Vehicles:Catalogue();break;
                case Page.Player:case Page.Bicycle:
                    Fitting();





                    break;
            }
            if(page!=Page.Title&&!returningHome&&(FrontEnd||player.Paused||InDeploymentSetup)){
                if(!askHome&&Choice(new Rect(736,650,200,48),editing>=0?"DONE":"BACK",false,true,27))Back();
                if(Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Escape){
                    Event.current.Use();
                    if((FrontEnd||player.LastPauseFrame!=Time.frameCount)&&(!MapPause||player.StrategicView.PauseFrame!=Time.frameCount))Back();
                }
            }

        }
        int draggingOption=-1;
        bool reviewOptions;
        AudioSource volumePreview;
        void ListenToVolume(){
            if(!volumePreview){
                volumePreview=gameObject.AddComponent<AudioSource>();
                volumePreview.playOnAwake=false;
                volumePreview.ignoreListenerPause=true;
                volumePreview.spatialBlend=0;
                var samples=new float[4800];
                for(int i=0;i<samples.Length;i++){
                    float t=i/48000f;
                    samples[i]=.13f*Mathf.Sin(2*Mathf.PI*540*t)*Mathf.Sin(10*Mathf.PI*t);
                }
                volumePreview.clip=AudioClip.Create("Volume check",samples.Length,1,48000,false);
                volumePreview.clip.SetData(samples,0);
            }
            volumePreview.Play();
        }
        void ApplyWindow(){
            if(!Application.isEditor&&!reviewOptions)
                Screen.fullScreenMode=fullScreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;
        }
        void SaveOptions(){
            draggingOption=-1;
            if(reviewOptions)return;
            PlayerPrefs.SetFloat("Zuly.Volume",AudioListener.volume);
            PlayerPrefs.SetFloat("Zuly.Gain",brightness);
            PlayerPrefs.SetFloat("Zuly.Look",LookSpeed);
            PlayerPrefs.SetInt("Zuly.Fullscreen",fullScreen?1:0);
            PlayerPrefs.SetInt("Zuly.Graphics",graphicsPreset);
            PlayerPrefs.SetString("Zuly.Display1",Pack(savedDisplay));
            PlayerPrefs.SetInt("Zuly.Optics",customOptics);
            PlayerPrefs.Save();
        }
        void AdjustOptions(Vector2 pos,bool down,bool held){
            if(down){
                for(int i=0;i<3;i++)
                    if(new Rect(355,174+i*59,350,47).Contains(pos))draggingOption=i;
            }
            if(draggingOption<0)return;
            float t=Mathf.Clamp01((pos.x-365)/300);
            switch(draggingOption){
                case 0:AudioListener.volume=t;break;
                case 1:brightness=.55f+t;Shader.SetGlobalFloat("_IndexGain",brightness-1);break;
                case 2:LookSpeed=Mathf.Lerp(.25f,2.5f,t);break;
            }
            if(!held){
                if(draggingOption==0&&!reviewOptions)ListenToVolume();
                SaveOptions();
            }
        }
        void Slider(int n,string label,float value,float min,float max){
            float y=174+n*59;

            Caption(new Rect(101,y,190,47),label,25,paper);
            float f=Mathf.InverseLerp(min,max,value);
            bool less=Choice(new Rect(301,y,54,47),"-");
            if(less||Choice(new Rect(810,y,51,47),"+")){
                float next=Mathf.Clamp(value+(less?-.05f:.05f),min,max);
                AdjustOptions(new Vector2(365+300*Mathf.InverseLerp(min,max,next),y+20),true,false);
            }
            Fill(new Rect(365,y+18,300,12),new Color(0,.09f,.38f));
            Fill(new Rect(365,y+18,300*f,12),mint);
            Fill(new Rect(359+300*f,y+7,12,34),draggingOption==n?paper:cursor);
            Caption(new Rect(679,y,129,47),Mathf.RoundToInt(value*100)+"%",26,paper);
        }
        void Cell(Rect r,bool active){
            Fill(r,active?phosphor:new Color(.46f,.45f,.43f));
            Fill(new Rect(r.x+4,r.y+4,r.width-8,r.height-8),black);
        }
        Rect previous;
        float lastClick=-1;
        bool Double(Rect r){
            if(!GUI.Button(r,GUIContent.none,GUIStyle.none))return false;
            bool match=r==previous&&Time.unscaledTime-lastClick<.48f;
            previous=r;lastClick=match?-1:Time.unscaledTime;
            return match;
        }
        void TrackCatalogue(){
            var kit=ModelKit(0);
            var area=new Rect(22,90,510,514);
            Cell(area,true);
            GUI.DrawTexture(new Rect(30,98,494,498),cars[0].image,ScaleMode.ScaleToFit);
            var e=Event.current;
            if(area.Contains(e.mousePosition)&&e.type==EventType.MouseDrag){
                cars[0].Turn(-e.delta.x*.65f,e.delta.y*.55f);e.Use();
            }
            if(Double(area)){EditVehicle(0);return;}
            Caption(new Rect(22,605,510,42),"DRAG TO ROTATE",18,mint);
            Fill(new Rect(559,90,59,45),mint);
            Caption(new Rect(559,90,59,45),"03",26,tapeBlue,false);
            Fill(new Rect(625,90,305,45),tapeBlue);
            Caption(new Rect(625,90,305,45),ValleyBlock.FortressName,25,paper);
            Caption(new Rect(554,160,381,51),"TRACKED HOUSE ARMOR",29,paper);
            void Line(int y,string label,string value){
                Fill(new Rect(559,y,371,3),tapeBlue);
                Caption(new Rect(559,y+3,371,33),label,18,mint);
                Caption(new Rect(559,y+32,371,46),value,25,paper);
            }
            Line(231,"HULL",series[kit.hull]+"  /  "+kit.Role);
            Line(322,"PRIMARY",loadout[kit.main]);
            Line(413,"DEPLOYMENT COST",BattleRules.Selection.MotorPrice(kit)+" PTS");
            if(Choice(new Rect(559,543,371,61),"CUSTOMIZE",true,true,29))EditVehicle(0);
        }
        void Catalogue(){
            if(editing>=0){VehicleEditor();return;}
            bool maps=page==Page.Maps;
            if(!maps&&ValleyBlock.TrackOnly){TrackCatalogue();return;}
            if(maps&&!mapImage)mapImage=Resources.Load<Texture2D>("ValleyTape/Hwayang");
            if(maps&&!blockImage)blockImage=Resources.Load<Texture2D>("ValleyTape/Block");
            if(maps&&!quarterName)quarterName=Resources.Load<Texture2D>("ValleyTape/QuarterTitle");
            if(maps&&!citadelImage)citadelImage=Resources.Load<Texture2D>("ValleyTape/Citadel");
            for(int i=0;i<6;i++){
                var r=new Rect(18+i%3*314,80+i/3*274,296,258);
                Cell(r,i<3);
                Fill(new Rect(r.x+7,r.y+7,73,42),tapeBlue);
                Fill(new Rect(r.x+86,r.y+7,203,42),tapeBlue);
                Caption(new Rect(r.x+7,r.y+7,73,42),(i+1).ToString("00"),31,paper);
                if(!maps&&i>0&&i<3){
                    Caption(new Rect(r.x+86,r.y+7,203,42),i==1?"HOUSE ARMOR":"SCOUT",22,paper);
                    GUI.DrawTexture(new Rect(r.x+8,r.y+56,280,194),cars[i-1].image,ScaleMode.ScaleToFit);
                    if(Double(r)){EditVehicle(i-1);return;}
                    continue;
                }
                if(maps&&i==2){
                    Caption(new Rect(r.x+86,r.y+7,203,42),ValleyBlock.FortressName,19,paper);
                    if(citadelImage)GUI.DrawTexture(new Rect(r.x+8,r.y+56,280,164),citadelImage,ScaleMode.ScaleAndCrop);
                    Caption(new Rect(r.x+5,r.y+218,286,36),"INFANTRY / TRACKS / AIRSHIP",16,paper);
                    if(GUI.Button(r,GUIContent.none,GUIStyle.none)){ValleyBlock.Select(ValleyBlock.Site.Fortress);Open(Page.Battle);return;}
                    continue;
                }
                if(maps&&i==1){
                    if(quarterName)GUI.DrawTexture(new Rect(r.x+93,r.y+12,189,32),quarterName,ScaleMode.ScaleToFit);
                    else Caption(new Rect(r.x+86,r.y+7,203,42),"UPPER / LOWER",22,paper);
                    if(blockImage)GUI.DrawTexture(new Rect(r.x+8,r.y+56,280,164),blockImage,ScaleMode.ScaleAndCrop);
                    Caption(new Rect(r.x+5,r.y+218,286,36),"UPPER BLOCK, LOWER BLOCK",17,paper);
                    if(GUI.Button(r,GUIContent.none,GUIStyle.none)){ValleyBlock.Select(true);Open(Page.Battle);return;}
                    continue;
                }
                if(i!=0)continue;
                Caption(new Rect(r.x+86,r.y+7,203,42),maps?"HWAYANG VALLEY":"BICYCLE",23,paper);
                Texture photo=maps?mapImage:preview?.image;
                if(photo)GUI.DrawTexture(new Rect(r.x+8,r.y+56,280,194),photo,maps?ScaleMode.ScaleAndCrop:ScaleMode.ScaleToFit);
                if(maps?GUI.Button(r,GUIContent.none,GUIStyle.none):Double(r)){
                    if(maps)ValleyBlock.Select(false);
                    Open(maps?Page.Battle:Page.Bicycle);return;
                }
            }
            Caption(new Rect(14,648,470,48),maps?"SELECT MAP":"DOUBLE CLICK TO CUSTOMIZE",22,paper);
        }
        static Rect EquipmentTile(int group,int option){
            int total=byCategory[group].Length;
            bool grid=total>5;
            int columns=total>8?5:grid?4:total;
            int width=Mathf.Min(255,530/columns-10);
            return new Rect(394+option%columns*(width+10),204+option/columns*94,width,grid?86:180);
        }

        void Fitting(){
            bool bike=page==Page.Bicycle;
            var r=new Rect(18,82,bike?524:354,bike?514:436);
            bool roleTabs=!bike&&(!player.StrategicView||!player.StrategicView.Locked);
            var viewport=r;
            // Reserve the tabs for GUI.Button, including the initial press.
            if(roleTabs)viewport.yMax=474;
            Cell(viewport,false);
            if(preview!=null){
                GUI.DrawTexture(new Rect(r.x+6,r.y+6,r.width-12,viewport.height-12),preview.image,ScaleMode.ScaleToFit);
                var e=Event.current;
                int drag=GUIUtility.GetControlID(480,FocusType.Passive);
                if(e.type==EventType.MouseDown&&e.button==0&&viewport.Contains(e.mousePosition)){
                    GUIUtility.hotControl=drag;e.Use();
                }else if(GUIUtility.hotControl==drag){
                    if(e.type==EventType.MouseDrag){preview.Turn(-e.delta.x*.65f,e.delta.y*.55f);e.Use();}
                    if(e.type==EventType.MouseUp){GUIUtility.hotControl=0;e.Use();}
                }
            }
            Caption(new Rect(r.x,r.yMax,r.width,38),bike?"BICYCLE":FieldUniform.Role==FieldRole.Najin?"KANG NAJIN":FieldUniform.Role==FieldRole.Bear?"BEAR SOLDIER":"RABBIT SOLDIER",23,paper);
            if(roleTabs){
                for(int k=0;k<3;k++){
                    var role=(FieldRole)k;
                    if(Choice(new Rect(18+k*118,478,116,36),k==0?"NAJIN":k==1?"BEAR":"RABBIT",FieldUniform.Role==role,true,17)){
                        FieldUniform.Chosen=true;lastClick=-1;
                        if(InDeploymentSetup)player.StrategicView.PickRole(role);else FieldUniform.Wear(role,player);
                        preview?.Dress();
                    }
                }
            }
            int x=bike?560:394;
            var list=bike?parts:categories;
            for(int cell=0;cell<list.Length;cell++){
                int i=bike?cell:armoryTabs[cell];
                int columns=bike?3:5;
                int row=cell/columns;
                int w=bike?124:row==2?178:107;
                var tab=new Rect(x+cell%columns*w,82+row*(bike?50:38),w-4,bike?44:34);
                Fill(tab,tapeBlue);
                if(Choice(tab,list[i],i==(bike?cycleGroup:category),true,bike?19:15)){
                    lastClick=-1;
                    if(bike)cycleGroup=i;
                    else{ClearPresetPrompt();category=i;styleGroup=category==9?3:0;}
                }
            }
            if(!bike)for(int i=0;i<5;i++){
                var box=new Rect(18+i*72,558,68,73);
                Cell(box,i==slot);
                Caption(new Rect(box.x,box.y+4,68,23),(i+1).ToString(),18,paper);
                Icon(new Rect(box.x+3,box.y+26,62,42),player.gadgets[i]);
                if(GUI.Button(box,GUIContent.none,GUIStyle.none)){ClearPresetPrompt();slot=i;}
            }
            if(!bike&&byCategory[category]!=null){
                var choices=byCategory[category];
                for(int option=0;option<choices.Length;option++){
                    int gear=choices[option];
                    bool grid=choices.Length>5;
                    var box=EquipmentTile(category,option);
                    float itemWidth=box.width;
                    Cell(box,player.gadgets[slot]==gear);
                    Icon(new Rect(box.x+10,box.y+(grid?5:26),itemWidth-20,grid?47:98),gear);
                    Caption(new Rect(box.x,box.y+(grid?50:126),itemWidth,grid?30:42),gear==ValleyEagle.Model700?"MODEL 700":item[gear],
                        gear==ValleyEagle.Model700?15:grid?17:category==0?16:choices.Length>=4?(item[gear].Length>9?12:15):21,paper);
                    if(Double(box))FitSlot(gear);
                }
                if(System.Array.IndexOf(choices,ValleyEagle.Model700)>=0)
                    Caption(new Rect(x,384,530,28),"REMINGTON MODEL 700   /   BOLT ACTION",15,mint);
                if(category==7){
                    Caption(new Rect(x,385,530,28),"LMB PLACE   /   AUTO 3 M   /   120s ON   /   180s COOLDOWN",15,paper);
                }
                LoadoutPanel();
                return;
            }
            if(!bike){
                int j=0;
                for(int i=0;i<clothing.Length;i++){
                    if((category==8)!=(i<=2||i==7||i==8))continue;
                    int span=category==9?90:106;
                    if(Choice(new Rect(x+j++*span,201,span-4,43),clothing[i],styleGroup==i,true,category==9?16:20)){styleGroup=i;lastClick=-1;}
                }
            }
            if(bike&&Choice(new Rect(x,232,368,29),"BIKE SETS   /   "+CyclePalette.Names[IndexFit.Cycle[9]],cycleGroup==9,true,18)){
                cycleGroup=9;
                lastClick=-1;
            }
            int group=bike?cycleGroup:styleGroup;
            bool sets=bike&&cycleGroup==9;
            int[] values=bike?IndexFit.Cycle:IndexFit.Clothes;
            var names=bike?group switch{0=>baskets,3=>lamps,5=>new[]{"ON","OFF"},9=>CyclePalette.Names,_=>colors}:group==10?new[]{"NONE","LIGHT -20%","HEAVY -40%"}:colors;
            int width=bike?126:177;
            for(int i=0;i<names.Length;i++){
                var box=new Rect(x+i%3*width,266+i/3*117,width-8,106);
                Cell(box,values[group]==i);
                string name=names[i];
                if(bike&&group==1&&i>0)name+=(i%2==1?" ROUND":" FLAT");
                Color color=sets?CyclePalette.Swatch(i,1):IndexFit.Paint[i];
                if(!bike&&group==10)color=i==0?Color.gray:i==1?mint:cursor;
                if(bike&&group==0)color=IndexFit.Paint[CyclePalette.BasketColour[i]];
                if(bike&&group==3)color=i==0?Color.gray:i==1?Color.red:new Color(1,.52f,.04f);
                if(bike&&group==5)color=i==0?mint:Color.gray;
                if(!bike&&i==0&&group is 3 or 4 or 5 or 6 or 9)name="NONE";
                if(!bike&&i==0&&group==1)name="STOCK TEE";
                if(sets){
                    Fill(new Rect(box.center.x-44,box.y+17,44,33),color);
                    Fill(new Rect(box.center.x,box.y+17,22,33),CyclePalette.Swatch(i,12));
                    Fill(new Rect(box.center.x+22,box.y+17,22,33),CyclePalette.Swatch(i,10));
                }else Fill(new Rect(box.center.x-33,box.y+17,66,33),color);
                Caption(new Rect(box.x+3,box.y+56,box.width-6,39),name,19,paper);
                if(Double(box)){
                    if(sets)CyclePalette.Reset(values,i);
                    else values[group]=i;
                    if(bike){
                        var angle=preview.Angles;
                        displayBike.ApplyFinish();
                        Open(Page.Bicycle);
                        preview.SetAngles(angle);
                    }else{
                        if(group==0)values[1]=0;
                        if(group==1&&i!=0)values[0]=0;
                        preview?.Dress();
                        player.GetComponent<ValleyNajin>()?.Redress();
                        player.SaveLoadout();
                    }
                    return;
                }
            }
            Caption(new Rect(12,648,700,48),"DOUBLE CLICK TO APPLY   /   DRAG TO ROTATE",21,paper);
        }
    }
}
