using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        enum Page { Title, Single, Battle, Options, Credits, Difficulty, Maps, Player, Vehicles, Bicycle, Pause }
        Page page;
        int category,slot,styleGroup,cycleGroup,difficulty=1;
        internal float brightness=1;
        bool fullScreen=true;
        IndexPreview preview;
        ValleyBicycle displayBike;
        Texture2D mapImage;
        GUIStyle osd;
        static readonly Color tapeBlue=new Color32(3,56,166,255),mint=new Color32(128,207,199,255),
            cursor=new Color32(224,220,119,255), phosphor=new Color32(126,233,77,255), black=new Color32(25,25,26,255);
        static readonly string[] pages={"ZULY 00","MAIN MENU","CUSTOM BATTLE","OPTIONS","CREDITS","NPC LEVEL",
            "MAP INDEX","PLAYER INDEX","VEHICLE INDEX","BICYCLE","PAUSE"};
        static readonly string[] categories={"근접 무기","권총","PDW","돌격소총","저격총","기관총","런쳐","도구","의상","액세서리"};
        static readonly string[] clothing={"반팔","민소매","바지","모자","팔찌","귀걸이","목걸이","운동화","양말","머리띠"};
        static readonly string[] parts={"바구니","핸들 장식","바퀴","후미등","보조바퀴","구슬","안장","체인 커버","몸체"};
        static readonly string[] colors={"기본","파랑","빨강","노랑","민트","분홍","검정"};
        static readonly string[] baskets={"노랑 기본형","파랑 가로형","빨강 세로형","민트 기본형","분홍 가로형","파랑 세로형","검정 기본형"};
        static readonly string[] lamps={"끄기","빨강","주황"};
        static readonly int[] byCategory={4,2,3,1,0,0,5,0};
        static readonly string[] item={"","미니카 소총","미니카 권총","구슬 기관단총","맨손","깃발 케이스"};
        static readonly string[] levels={"쉬움","보통","어려움"};
        static readonly int[][] pixels={
            null,
            new[]{0x0180,0x03c0,0xfffc,0x87ff,0x0d80,0x04c0,0x00c0},
            new[]{0x1010,0x3ff8,0x3ff8,0x1f00,0x1d00,0x3800,0x3800},
            new[]{0x0e10,0x1ff8,0x7ffe,0x48a0,0x0ca0,0x08a0,0x00e0},
            new[]{0x0540,0x1ff0,0x1550,0x1ff8,0x1018,0x0ff0,0x07e0},
            new[]{0x0240,0xfffe,0x8002,0xfffe,0x0900,0x0900,0x0800}
        };
        void Icon(Rect rect,int gear){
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
            var r=new Rect(320,y+59*n,334,47);
            Fill(new Rect(263,r.y,47,47),selected?cursor:mint);
            Caption(new Rect(263,r.y,47,47),(n+1).ToString("00"),24,tapeBlue,false);
            return Choice(r,value,selected,available,30);
        }
        void ClosePreview(){preview?.Close();preview=null;}
        void Open(Page target){
            ClosePreview();
            lastClick=-1;
            page=target;
            if(page==Page.Player)preview=new IndexPreview(null);
            if(page==Page.Bicycle||page==Page.Vehicles){
                if(!displayBike)displayBike=FindAnyObjectByType<ValleyBicycle>();
                if(displayBike)preview=new IndexPreview(displayBike);
            }
        }
        void Back(){
            if(page==Page.Pause){player.PlayTape(fullScreen);return;}
            Open(page switch{
                Page.Single or Page.Credits=>Page.Title,
                Page.Options=>player.PlaybackStarted?Page.Pause:Page.Title,
                Page.Battle=>Page.Single,Page.Bicycle=>Page.Vehicles,_=>Page.Battle
            });
        }
        void Menu(Rect frame){
            if(player.PlaybackStarted&&page!=Page.Options)page=Page.Pause;
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(frame.position,Quaternion.identity,new Vector3(frame.width/960,frame.height/720,1));
            bool index=page>=Page.Maps&&page<=Page.Bicycle;
            if(index)Fill(new Rect(0,61,960,659),black);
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
                    if(Row(0,"싱글플레이"))Open(Page.Single);
                    Row(1,"멀티플레이   준비 중",false);
                    if(Row(2,"옵션"))Open(Page.Options);
                    if(Row(3,"크레딧"))Open(Page.Credits);
                    if(Row(4,"나가기"))Application.Quit();
                    break;
                case Page.Pause:
                    if(Row(0,"계속하기"))Back();
                    if(Row(1,"옵션"))Open(Page.Options);
                    if(Row(2,"나가기"))Application.Quit();
                    break;
                case Page.Single:
                    Row(0,"캠페인   준비 중",false);
                    if(Row(1,"커스텀 전투"))Open(Page.Battle);
                    break;
                case Page.Battle:
                    if(Row(0,"맵 선택   화양계곡"))Open(Page.Maps);
                    if(Row(1,"플레이어 설정"))Open(Page.Player);
                    if(Row(2,"탑승장비 설정"))Open(Page.Vehicles);
                    if(Row(3,"난이도   "+levels[difficulty]))Open(Page.Difficulty);
                    if(Row(4,"전투 시작",true,true))player.StartValley(fullScreen);
                    break;
                case Page.Difficulty:
                    for(int i=0;i<3;i++)if(Row(i,levels[i],true,difficulty==i)){
                        difficulty=i;player.opponentTempo=i==0?.65f:i==1?1:1.48f;
                    }
                    break;
                case Page.Options:
                    AudioListener.volume=Slider(0,"소리",AudioListener.volume,0,1);
                    brightness=Slider(1,"밝기",brightness,.55f,1.55f);
                    player.mouseGain=Slider(2,"마우스 감도",player.mouseGain,.25f,2.5f);
                    if(Row(3,"그래픽   "+GraphicsLabels[graphicsPreset]))SelectGraphicsPreset((graphicsPreset+1)%4);
                    if(Row(4,fullScreen?"전체 화면":"창 모드"))fullScreen=!fullScreen;
                    break;
                case Page.Credits:
                    Caption(new Rect(120,225,720,80),"ZULY 00",64,paper);
                    Caption(new Rect(120,320,720,60),"주인공   강나진",30,paper);
                    Caption(new Rect(120,380,720,60),"게임 엔진   Unity",28,paper);
                    break;
                case Page.Maps:case Page.Vehicles:Catalogue();break;
                case Page.Player:case Page.Bicycle:Fitting();break;
            }
            if(page!=Page.Title&&player.Paused){
                if(Choice(new Rect(736,650,200,48),"뒤로 가기",false,true,27))Back();
                if(Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Escape){
                    Event.current.Use();Back();
                }
            }
            GUI.matrix=matrix;
        }
        float Slider(int n,string label,float value,float min,float max){
            float y=174+n*59;
            Caption(new Rect(150,y,200,47),label,28,paper);
            var bar=new Rect(365,y,300,46);
            int id=GUIUtility.GetControlID(747+n,FocusType.Passive);
            var e=Event.current;
            if(e.type==EventType.MouseDown&&bar.Contains(e.mousePosition))GUIUtility.hotControl=id;
            if(GUIUtility.hotControl==id&&e.isMouse){
                value=Mathf.Lerp(min,max,(e.mousePosition.x-bar.x)/bar.width);
                if(e.type==EventType.MouseUp)GUIUtility.hotControl=0;
                e.Use();
            }
            float f=Mathf.InverseLerp(min,max,value);
            for(int i=0;i<30;i++)Fill(new Rect(365+10*i,y+9,8,28),i<f*30?cursor:new Color(0,.09f,.38f));
            Caption(new Rect(680,y,130,47),Mathf.RoundToInt(value*100)+"%",26,paper);
            return value;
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
        void Catalogue(){
            bool maps=page==Page.Maps;
            if(maps&&!mapImage)mapImage=Resources.Load<Texture2D>("ValleyTape/Hwayang");
            for(int i=0;i<6;i++){
                var r=new Rect(18+i%3*314,80+i/3*274,296,258);
                Cell(r,i==0);
                Fill(new Rect(r.x+7,r.y+7,73,42),tapeBlue);
                Fill(new Rect(r.x+86,r.y+7,203,42),tapeBlue);
                Caption(new Rect(r.x+7,r.y+7,73,42),(i+1).ToString("00"),31,paper);
                if(i!=0)continue;
                Caption(new Rect(r.x+86,r.y+7,203,42),maps?"화양계곡":"자전거",23,paper);
                Texture photo=maps?mapImage:preview?.image;
                if(photo)GUI.DrawTexture(new Rect(r.x+8,r.y+56,280,194),photo,maps?ScaleMode.ScaleAndCrop:ScaleMode.ScaleToFit);
                if(maps?GUI.Button(r,GUIContent.none,GUIStyle.none):Double(r)){
                    Open(maps?Page.Battle:Page.Bicycle);return;
                }
            }
            Caption(new Rect(14,648,470,48),maps?"맵을 선택하세요":"두 번 눌러 장비를 설정하세요",22,paper);
        }
        void Fitting(){
            bool bike=page==Page.Bicycle;
            var r=new Rect(18,82,bike?524:354,bike?514:436);
            Cell(r,false);
            if(preview!=null){
                GUI.DrawTexture(new Rect(r.x+6,r.y+6,r.width-12,r.height-12),preview.image,ScaleMode.ScaleToFit);
                if(Event.current.type==EventType.MouseDrag&&r.Contains(Event.current.mousePosition)){
                    preview.Turn(-Event.current.delta.x*.8f);Event.current.Use();
                }
            }
            Caption(new Rect(r.x,r.yMax,r.width,38),bike?"자전거":"강나진",23,paper);
            int x=bike?560:394,w=bike?124:106,columns=bike?3:5;
            var list=bike?parts:categories;
            for(int i=0;i<list.Length;i++){
                var tab=new Rect(x+i%columns*w,82+i/columns*50,w-4,44);
                Fill(tab,tapeBlue);
                if(Choice(tab,list[i],i==(bike?cycleGroup:category),true,19)){
                    lastClick=-1;
                    if(bike)cycleGroup=i;
                    else{category=i;styleGroup=category==9?3:0;}
                }
            }
            if(!bike)for(int i=0;i<5;i++){
                var box=new Rect(18+i*72,558,68,73);
                Cell(box,i==slot);
                Caption(new Rect(box.x,box.y+4,68,23),(i+1).ToString(),18,paper);
                Icon(new Rect(box.x+3,box.y+26,62,42),player.gadgets[i]);
                if(GUI.Button(box,GUIContent.none,GUIStyle.none))slot=i;
            }
            if(!bike&&category<8){
                Caption(new Rect(20,648,670,48),"칸을 고른 뒤 장비를 두 번 눌러 교체하세요",21,paper);
                int gear=byCategory[category];
                if(gear==0){Caption(new Rect(x,304,534,52),"등록된 장비 없음",24,paper);return;}
                var box=new Rect(x,204,255,180);
                Cell(box,player.gadgets[slot]==gear);
                Icon(new Rect(x+16,230,222,98),gear);
                Caption(new Rect(x,330,255,42),item[gear],22,paper);
                if(Double(box)){
                    int other=System.Array.IndexOf(player.gadgets,gear);
                    player.gadgets[other]=player.gadgets[slot];
                    player.gadgets[slot]=gear;
                }
                for(int i=0;i<5;i++)
                    Caption(new Rect(x,405+40*i,310,38),(i+1)+"   "+item[player.gadgets[i]],21,i==slot?cursor:paper);
                return;
            }
            if(!bike){
                int j=0;
                for(int i=0;i<10;i++){
                    if((category==8)!=(i<=2||i==7||i==8))continue;
                    if(Choice(new Rect(x+j++*106,201,102,43),clothing[i],styleGroup==i,true,20)){styleGroup=i;lastClick=-1;}
                }
            }
            int group=bike?cycleGroup:styleGroup;
            int[] values=bike?IndexFit.Cycle:IndexFit.Clothes;
            var names=bike?group switch{0=>baskets,3=>lamps,5=>new[]{"장착","제거"},_=>colors}:colors;
            int width=bike?126:177;
            for(int i=0;i<names.Length;i++){
                var box=new Rect(x+i%3*width,266+i/3*117,width-8,106);
                Cell(box,values[group]==i);
                string name=names[i];
                if(bike&&group==1&&i>0)name+=(i%2==1?" 원형":" 납작형");
                Color color=IndexFit.Paint[i];
                if(bike&&group==0)color=IndexFit.Paint[new[]{3,1,2,4,5,1,6}[i]];
                if(bike&&group==3)color=i==0?Color.gray:i==1?Color.red:new Color(1,.52f,.04f);
                if(bike&&group==5)color=i==0?mint:Color.gray;
                if(!bike&&i==0&&group is 3 or 4 or 5 or 6 or 8 or 9)name="벗기";
                if(!bike&&i==0&&group==1)name="기본 반팔";
                Fill(new Rect(box.center.x-33,box.y+17,66,33),color);
                Caption(new Rect(box.x+3,box.y+56,box.width-6,39),name,19,paper);
                if(Double(box)){
                    values[group]=i;
                    if(bike){
                        foreach(var b in FindObjectsByType<ValleyBicycle>())b.ApplyFinish();
                        Open(Page.Bicycle);
                    }else{
                        if(group==0)values[1]=0;
                        if(group==1&&i!=0)values[0]=0;
                        preview?.Dress();
                        player.GetComponent<ValleyNajin>()?.Redress();
                    }
                    return;
                }
            }
            Caption(new Rect(12,648,700,48),"두 번 눌러 적용   /   미리보기를 끌어 회전",21,paper);
        }
    }
}
