using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Draw into the existing internal 176 x 220 point-filtered panel.
    // The ordinary inbox retains its own pages and the cover has its own clock.
    sealed partial class PhoneDisplay
    {
        Texture2D introPanel;
        ValleyPhoneTexts.Dialogue introDialogue;
        int introPage=-1,introTyped,introFrame;
        long introMinute,introReceipt;
        readonly List<int> breaks=new(6);
        internal int IntroUpdates {get;private set;}

        internal void Intro(Texture2D t,int page,ValleyPhoneTexts.Dialogue dialogue,int typed,
            DateTime now,DateTime received,float elapsed)
        {
            if(!t||dialogue==null)return;
            int count=page==5?Mathf.Clamp(typed,0,dialogue.keys.Length):0;
            int frame=page==5?Mathf.FloorToInt(elapsed*2.6f)&1:
                page==6?Mathf.FloorToInt(elapsed*20)%12:0;
            long minute=now.Ticks/TimeSpan.TicksPerMinute;
            long receipt=page==9?received.Ticks/TimeSpan.TicksPerMinute:0;
            if(t==introPanel&&page==introPage&&introDialogue==dialogue&&introTyped==count&&
                introFrame==frame&&minute==introMinute&&receipt==introReceipt)return;
            introPanel=t;introDialogue=dialogue;introPage=page;introTyped=count;
            introFrame=frame;introMinute=minute;introReceipt=receipt;
            Begin(t);
            PaintIntro(page,dialogue,count,now,received,frame);
            Apply(t);
            IntroUpdates++;
        }

        void Envelope(int cx,int y,int w)
        {
            int x=cx-w/2,h=w*2/3;
            Rect(x,y,w,h,ink);Rect(x+2,y+2,w-4,h-4,light);
            for(int i=2;i<w/2;i++){
                Rect(x+i,y+1+i*2/3,2,2,ink);
                Rect(x+w-i-2,y+1+i*2/3,2,2,ink);
            }
        }

        void IntroBar(string title,string left,string right)
        {
            Rect(0,18,width,22,band);
            Centre(title,19,light);
            Rect(0,198,width,22,band);
            Print(left,Inset,199,light);Right(right,199,light);
        }

        void Option(int row,string text,bool selected)
        {
            int y=50+row*31;
            if(selected){
                Rect(4,y,width-8,26,band);
                for(int i=0;i<6;i++)Rect(10+i,y+8+i,1,11-2*i,light);
            }
            Print(text,22,y+3,selected?light:ink);
        }

        // Measure actual glyph advances. A cursor on a trailing space is
        // distinct from the preceding syllable, including across a line break.
        int Body(string text,int y,bool writing,bool cursor)
        {
            breaks.Clear();breaks.Add(0);
            int used=0,x=Inset;
            for(int i=0;i<text.Length;i++){
                char c=text[i];
                int advance=dots[c][0]+Tracking;
                if(x+advance>width-Inset-(writing?2:0)){breaks.Add(i);x=Inset;}
                x+=advance;
                used+=c<128?1:2;
            }
            const int rows=4;
            int first=Math.Max(0,breaks.Count-rows);
            if(first>0){
                if(!writing)Clipped=true;
                Rect(width-4,y,2,rows*21,band);
                Rect(width-4,y+rows*21-19,2,19,ink);
            }
            int pen=Inset;
            for(int row=first;row<breaks.Count;row++){
                int end=row+1<breaks.Count?breaks[row+1]:text.Length;
                pen=Inset;
                for(int i=breaks[row];i<end;i++)pen+=Glyph(text[i],pen,y,ink,1);
                y+=21;
            }
            if(writing&&cursor)Rect(pen,y-19,2,16,ink);
            return used;
        }

        void PaintIntro(int page,ValleyPhoneTexts.Dialogue dialogue,int typed,
            DateTime now,DateTime received,int frame)
        {
            Centre(Am(now)+" "+Hour(now),-1,ink);
            switch(page){
                case 0:
                    Centre(Hour(now),58,ink,3);
                    Centre($"{now:yyyy.MM.dd} ({"일월화수목금토"[(int)now.DayOfWeek]})",122,ink);
                    Rect(0,198,width,22,band);
                    Print("메뉴",Inset,199,light);Right("문자메시지",199,light);
                    break;
                case 1:
                    IntroBar("문자메시지","확인","이전");
                    Option(0,"문자쓰기",true);Option(1,"받은문자",false);Option(2,"보낸문자",false);
                    break;
                case 2:
                    IntroBar("문자쓰기","확인","이전");
                    Option(0,"주소록",true);Option(1,"번호입력",false);
                    break;
                case 3:
                case 4:
                    IntroBar("주소록","확인","이전");
                    Option(0,"이름검색",page==3);Option(1,"강민수",page==4);Option(2,"엄마",false);
                    break;
                case 5:
                    IntroBar("문자쓰기","메뉴","전송");
                    Print("받는사람 강민수",Inset,42,ink);
                    Rect(4,63,width-8,1,band);
                    var key=typed>0?dialogue.keys[typed-1]:default;
                    int size=Body(key.text??"",67,true,frame==0);
                    if(key.symbol){
                        Rect(4,152,width-8,22,band);
                        Centre("1 .    2 ?    3 ^",153,light);
                    }
                    Print(key.symbol?"기호":"한글",Inset,176,ink);
                    Right($"{size}/80",176,ink);
                    break;
                case 6:
                    IntroBar("문자쓰기","","");
                    Envelope(23+frame*12,75,34);
                    Centre("메시지 전송중...",120,ink);
                    break;
                case 7:
                    IntroBar("문자쓰기","","");
                    Envelope(width/2,70,42);
                    Centre("전송되었습니다.",120,ink);
                    break;
                case 8:
                    IntroBar("문자메시지","확인","취소");
                    Envelope(width/2,50,42);
                    Centre("새 메시지가",86,ink);
                    Centre("도착했습니다.",107,ink);
                    Rect(22,134,width-44,1,band);
                    Centre("보낸사람",141,ink);
                    Centre("강민수",163,ink);
                    break;
                case 9:
                    IntroBar("받은문자","답장","메뉴");
                    Print("보낸사람 강민수",Inset,42,ink);
                    Print($"{received:yyyy.MM.dd HH:mm}",Inset,63,ink);
                    Rect(4,84,width-8,1,band);
                    Body(dialogue.incomingMessage,89,false,false);
                    break;
            }
        }

        // Run the exact pixel paths on the CPU, without uploading every
        // partial syllable of every conversation to the graphics driver.
        internal bool VerifyIntro(ValleyPhoneTexts.Dialogue[] dialogues)
        {
            var time=new DateTime(2004,7,28,12,59,0);
            Begin(176,220);
            try{
                foreach(var d in dialogues){
                    for(int page=0;page<=9;page++){
                        int steps=page==5?d.keys.Length:page==6?11:0;
                        for(int n=0;n<=steps;n++){
                            PaintIntro(page,d,page==5?n:0,time,time,page==6?n:0);
                            if(Clipped)return false;
                        }
                    }
                }
                return true;
            }catch(KeyNotFoundException){return false;}
        }
    }
}
