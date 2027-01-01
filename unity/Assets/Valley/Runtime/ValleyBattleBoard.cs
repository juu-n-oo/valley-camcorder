using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        readonly List<BattleMember> boardRanks=new();
        readonly List<BattleSide> sideRanks=new();
        readonly List<(string title,BattleMember winner,string note)> honors=new();
        readonly string[] rankLabels={"RANK","UNIT","K","D","A","SCORE"};
        readonly string[] boardTabs={"SIDES","ROSTER","DETAIL","AWARDS"};
        readonly string[] replayLabels={"RESTART","REMATCH","NEXT MAP","MODES","SETTINGS","TITLE"};
        int sortKey=5,boardPage,awardPage;
        bool reverseSort;
        Vector2 boardScroll;
        BattleMember mvp,focusMember;
        int[] ranks,sideScores;
        string boardSubhead;
        Font boardFont;
        Texture2D paperTone;
        internal string ResultSummary{get;private set;}
        void ResetBoard(){
            boardRanks.Clear();sideRanks.Clear();honors.Clear();boardPage=awardPage=0;
            sortKey=5;reverseSort=false;boardScroll=default;focusMember=mvp=null;
            ResultSummary=null;hudFresh=0;hudTimer=null;debugMatch=deskSnapshot=false;
            ClearDecorations();
        }
        void ClearDecorations(){
            if(boardFont)Destroy(boardFont);
            if(paperTone)Destroy(paperTone);
            certificateFont=null;
        }
        static float DistanceOf(BattleMember m)=>m.footDistance+m.bikeDistance+m.carDistance;
        int CompareRanks(BattleMember a,BattleMember b){
            int result=sortKey switch {
                0=>ranks[a.index].CompareTo(ranks[b.index]),
                1=>string.CompareOrdinal(a.name,b.name),
                2=>b.frags.CompareTo(a.frags),
                3=>a.deaths.CompareTo(b.deaths),
                4=>b.assists.CompareTo(a.assists),
                _=>b.points.CompareTo(a.points)
            };
            if(result==0)result=b.goals.CompareTo(a.goals);
            if(result==0)result=b.captures.CompareTo(a.captures);
            if(result==0)result=a.deaths.CompareTo(b.deaths);
            if(result==0)result=a.index.CompareTo(b.index);
            return reverseSort?-result:result;
        }
        // The on-tape language is fixed. Avoid initializing localized calendar
        // data on the transition frame and keep the two timestamps identical.
        static readonly string[] tapeMonths={"JAN","FEB","MAR","APR","MAY","JUN","JUL","AUG","SEP","OCT","NOV","DEC"};
        double ledgerEntry,ledgerDate,ledgerOrder,ledgerAwards,ledgerSummary;
        bool pendingBattleSave;
        DateTime ledgerDay;
        string calendarFirst,boardFirst,matchHeading;
        void SetLedgerDay(DateTime date){
            ledgerDay=date.Date;
            string day=tapeMonths[date.Month-1]+" "+date.Day.ToString(displayCalendar);
            string year=tapePairs[date.Year%100];
            calendarFirst=day+"  ’"+year+"\n ";
            boardFirst=matchHeading+day+"  "+tapePairs[date.Year/100]+year+"   ";
        }
        void PrepareLedger(){
            matchHeading=BattleRules.Title(Rules.mode)+"    /    "+(ValleyBlock.Active?"UPPER / LOWER":"HWAYANG")+"    /    ";
            SetLedgerDay(ValleyRoundClock.Start);
        }
        string NajinOutcome {
            get {
                if(members[0].frags==0)return "NO KILLS";
                bool tied=false;
                for(int i=1;i<members.Length;i++){
                    if(members[i].deployments==0)continue;
                    if(members[i].frags>members[0].frags)return "HUNT OVER";
                    if(members[i].frags==members[0].frags)tied=true;
                }
                return tied?"TIED LEAD":"TOP KILLS";
            }
        }
        string NajinTally=>"KILLS "+members[0].frags+"   /   BEAR "+bearKills+"   RABBIT "+rabbitKills;
        string NajinResult=>NajinTally+"   /   KILL RANK "+ranks[0];
        void FinalLedger(){
            ledgerEntry=Time.realtimeSinceStartupAsDouble;
            finalClock=TapeTime(roundTime,true);
            if(finishedAt.Date!=ledgerDay)SetLedgerDay(finishedAt);
            string time=(finishedAt.Hour<12?"AM ":"PM ")+((finishedAt.Hour+11)%12+1).ToString(displayCalendar)+":"+tapePairs[finishedAt.Minute];
            finalCalendar=calendarFirst+time;
            boardSubhead=boardFirst+time+"    /    "+finalClock;
            ledgerDate=Time.realtimeSinceStartupAsDouble;
            foreach(var m in members)CloseLife(m);
            ranks=new int[members.Length];
            for(int i=0;i<=Rules.Players;i++)if(members[i].deployments>0&&(i!=0||stage!=Stage.Observing))
                boardRanks.Add(members[i]);
            if(boardRanks.Count==0)boardRanks.Add(members[0]);
            if(SoloMission){sortKey=2;boardPage=1;}
            boardRanks.Sort(CompareRanks);
            // Sum the personal scores earned by each roster. Objective and
            // ticket rules keep their own counters and decide the winner.
            sideScores=new int[sides.Length];
            foreach(var m in boardRanks)if(!Independent(m.index))sideScores[m.team]+=m.points;
            mvp=(SoloMission?boardRanks[0].frags:boardRanks[0].points)>0?boardRanks[0]:null;
            if(SoloMission&&boardRanks.Count>1&&boardRanks[0].frags==boardRanks[1].frags)mvp=null;
            if(Rules.Individual){
                // An individual match is ranked by the actual win condition, not
                // credits for support tasks. Keep those for MVP and awards.
                sortKey=0;
                boardRanks.Sort((a,b)=>{
                    if(a.index==b.index)return 0;
                    if(a.team==victor||b.team==victor)return a.team==victor?-1:1;
                    int order=CompareSides(sides[b.team],sides[a.team]);
                    return order!=0?order:a.index.CompareTo(b.index);
                });
                foreach(var m in boardRanks)sideRanks.Add(sides[m.team]);
            }else{
                sideRanks.AddRange(sides);
                sideRanks.Sort((a,b)=>a.id==b.id?0:a.id==victor?-1:b.id==victor?1:-CompareSides(a,b));
            }
            for(int i=0;i<boardRanks.Count;i++){
                var row=boardRanks[i];
                ranks[row.index]=SoloMission&&i>0&&row.frags==boardRanks[i-1].frags?ranks[boardRanks[i-1].index]:i+1;
            }
            focusMember=ranks[0]>0?members[0]:boardRanks[0];
            finalLine=null;
            finalResult=SoloMission?NajinResult:(victor>=0&&!Rules.Individual?sides[victor].name+"   /   ":"")+Outcome+"   /   "+MatchReason;
            if(cause==BattleCause.Withdrawn)finalLine=Outcome;
            else if(SoloMission)finalLine="NAJIN   /   "+Outcome+"   /   "+members[0].frags+" KILLS";
            else if(Rules.Individual)finalLine=victor>=0?"WINNER   "+members[victor].name:"DRAW";
            else for(int i=0;i<sides.Length;i++)finalLine+=(i>0?sides.Length>4?"  ":"    ":"")+sides[i].name+" "+SideMetric(sides[i]);
            ledgerOrder=Time.realtimeSinceStartupAsDouble;
            if(Rules.certificates){
                void AwardTop(string award,Func<BattleMember,float> amount,string label,float minimum=1){
                    BattleMember recipient=null;float best=0;
                    foreach(var m in boardRanks){
                        float n=amount(m);
                        if(n<minimum||n<=best)continue;
                        recipient=m;best=n;
                    }
                    if(recipient!=null)honors.Add((award,recipient,label+"   "+Mathf.RoundToInt(best)));
                }
                AwardTop("최우수 어린이상",m=>m.points,"종합 점수");
                AwardTop("모범 어린이상",m=>m.assists,"아군 지원");
                AwardTop("개근상",m=>m.deaths==0?m.alive:0,"생존 시간  (초)",60);
                AwardTop("교통안전상",m=>m.deaths==0?m.bikeDistance:0,"자전거 주행 거리  (m)",50);
                AwardTop("과학영재상",m=>m.goals,"임무 달성");
                AwardTop("환경미화상",m=>m.reclaimed,"떨어진 목표물 회수·반납");
                AwardTop("체육우수상",m=>m.footDistance,"이동 거리  (m)",60);
                AwardTop("봉사상",m=>m.supply,"보급 지원");
                AwardTop("우수 운전자상",m=>m.carDistance,"차량 주행 거리  (m)",100);
                AwardTop("거점 방어상",m=>m.guards,"거점 방어");
                AwardTop("우수 수송상",m=>m.deliveries,"아군 수송");
                AwardTop("차량 복구상",m=>m.recoveries,"장비 복구");
            }
            ledgerAwards=Time.realtimeSinceStartupAsDouble;
            string win=victor<0?(SoloMission?"DRAW":Outcome):Rules.Individual?members[victor].name:sides[victor].name;
            ResultSummary=$"{Rules.mode} / {Outcome} / {win} / {MatchReason} / {finalClock}"+
                (SoloMission?" / NAJIN / "+NajinResult:ranks[0]>0?$" / RANK {ranks[0]} / SCORE {members[0].points}":" / OBSERVER");
            ledgerSummary=Time.realtimeSinceStartupAsDouble;
            if(!BattleRules.Audit&&!BattleRules.Developer){
                PlayerPrefs.SetString("Zuly.LastBattle",ResultSummary);
                // Commit while changing screens, outside the moving camera cut.
                pendingBattleSave=true;
            }
        }
        internal void DispatchBoard(int index){
            if(State!=BattlePhase.Scoreboard||index<0||index>=replayLabels.Length)return;
            State=BattlePhase.Intermission;
            Menu.Replay(index);
        }
        void Board(){
            Block(new Rect(0,0,960,99),ValleyOsd.Shade);
            TapeLine(new Rect(19,8,241,50),"ZULY 00",39,ValleyOsd.Cyan);
            TapeLine(new Rect(234,8,492,50),"BATTLE REPORT",37,Color.white);
            TapeLine(new Rect(700,8,240,50),Outcome,Outcome.Length>8?19:34,ValleyOsd.Yellow);
            TapeLine(new Rect(11,58,938,32),boardSubhead,19,Color.white);
            for(int i=0;i<4;i++){
                if(i==3&&honors.Count==0)continue;
                if(MatchKey(new Rect(36+225*i,110,215,40),boardTabs[i],boardPage==i,22)){
                    boardPage=i;boardScroll=default;
                }
            }
            Panel(new Rect(34,162,892,401),ValleyOsd.Shade,ValleyOsd.Cyan);
            switch(boardPage){
                case 0:TeamsPage();break;
                case 1:RosterPage();break;
                case 2:UnitPage();break;
                case 3:Certificate();break;
            }
            TapeLine(new Rect(44,572,870,29),SoloMission?NajinResult:MatchReason+(ranks[0]>0?"    /    PERSONAL RANK   "+ranks[0]+(Rules.mode==BattleKind.FreeForAll?"    /    PTS   "+sides[PlayerTeam].points:"    /    SCORE   "+members[0].points):"    /    OBSERVER"),21,Color.white);
            TapeLine(new Rect(44,605,870,30),SoloMission?(mvp==null?"TOP KILLS   /   "+boardRanks[0].frags:"TOP KILLS   /   "+mvp.name+"   "+mvp.frags):mvp==null?"NO MVP":"MVP   "+mvp.name+"   "+mvp.points,21,ValleyOsd.Yellow);
            for(int i=0;i<replayLabels.Length;i++)
                if(MatchKey(new Rect(31+i*151,652,143,42),replayLabels[i],false,19)){
                    DispatchBoard(i);
                }
        }
        void TeamsPage(){
            void Row(float y,string rank,string faction,string points,string tickets,string occupied,string kills,string deaths,string vehicles,string status,Color ink){
                void Col(float x,float w,string text)=>TapeLine(new Rect(x,y,w,31),text,18,ink,false);
                Col(0,50,rank);Col(50,180,faction);Col(230,94,points);Col(324,89,tickets);
                Col(413,96,occupied);Col(509,71,kills);Col(580,71,deaths);Col(651,80,vehicles);Col(731,105,status);
            }
            GUI.BeginGroup(new Rect(48,177,864,367));
            bool scored=Rules.Tickets||Rules.mode is BattleKind.Territory or BattleKind.LastStanding;
            Row(0,"NO",Rules.Individual?"UNIT":"TEAM",scored?"SCORE":"PTS",Rules.Tickets?"TICKETS":"ALIVE",Rules.Posts?"POSTS":Rules.mode==BattleKind.Territory?"LAND":scored?"":"SCORE","K","D","WRECK","RESULT",ValleyOsd.Cyan);
            boardScroll=GUI.BeginScrollView(new Rect(0,37,860,325),boardScroll,new Rect(0,0,838,Mathf.Max(325,sideRanks.Count*38)));
            for(int i=0;i<sideRanks.Count;i++){
                var team=sideRanks[i];float y=38*i;
                if(!SoloMission&&team.id==PlayerTeam)Block(new Rect(0,y,836,32),ValleyOsd.Menu);
                var total=sideScores[team.id].ToString();
                Row(y,(i+1).ToString(),Rules.Individual?members[team.id].name:team.name,scored?total:team.points.ToString(),
                    Rules.Tickets?Mathf.CeilToInt(team.tickets).ToString():team.alive.ToString(),
                    Rules.Posts?Mathf.RoundToInt(100f*team.posts/Mathf.Max(1,activePosts))+"%":Rules.mode==BattleKind.Territory?SideMetric(team):scored?"":total,
                    team.kills.ToString(),team.deaths.ToString(),team.destroyed.ToString(),cause==BattleCause.Withdrawn?"--":victor<0?"DRAW":team.id==victor?"WIN":"LOSS",ReportTint(team.id));
            }
            GUI.EndScrollView();GUI.EndGroup();
        }
        void RosterPage(){
            for(int k=0;k<6;k++)if(MatchKey(new Rect(58+k*140,177,136,32),rankLabels[k]+(k==sortKey?(reverseSort?" +":" -"):""),k==sortKey)){
                reverseSort=k==sortKey&&!reverseSort;sortKey=k;boardRanks.Sort(CompareRanks);
            }
            boardScroll=GUI.BeginScrollView(new Rect(58,216,859,336),boardScroll,new Rect(0,0,838,Mathf.Max(336,boardRanks.Count*32)));
            for(int i=0;i<boardRanks.Count;i++){
                float y=i*32;
                if(y+32<boardScroll.y||y>boardScroll.y+337)continue;
                var person=boardRanks[i];
                Color ink=person.index==0?ValleyOsd.Yellow:ReportTint(person.team);
                var row=new Rect(0,y,836,31);
                if(person.index==0||row.Contains(Event.current.mousePosition))Block(row,ValleyOsd.Menu);
                void Col(int k,string value)=>TapeLine(new Rect(k*140,y,136,31),value,18,ink,false);
                Col(0,ranks[person.index]+(person==mvp?"   MVP":""));
                Col(1,person.name);Col(2,person.frags.ToString());Col(3,person.deaths.ToString());
                Col(4,person.assists.ToString());Col(5,person.points.ToString());
                if(GUI.Button(row,GUIContent.none,GUIStyle.none)){focusMember=person;boardPage=2;}
            }
            GUI.EndScrollView();
        }
        void UnitPage(){
            var m=focusMember;int len=boardRanks.Count;
            if(MatchKey(new Rect(55,175,67,36),"<"))focusMember=boardRanks[(boardRanks.IndexOf(m)-1+len)%len];
            if(MatchKey(new Rect(837,175,67,36),">"))focusMember=boardRanks[(boardRanks.IndexOf(m)+1)%len];
            TapeLine(new Rect(130,173,700,41),(Independent(m.index)?"SOLO":sides[m.team].name)+"   /   "+m.name+"   /   RANK "+ranks[m.index],23,Independent(m.index)?ValleyOsd.Yellow:ReportTint(m.team));
            int i=0;
            void Line(string key,string value){
                int x=54+i%2*433,y=220+i/2*27;i++;
                TapeLine(new Rect(x,y,235,26),key,17,ValleyOsd.Cyan,false,TextAnchor.MiddleLeft);
                TapeLine(new Rect(x+240,y,167,26),value,17,Color.white,false,TextAnchor.MiddleRight);
            }
            Line("KILLS / DEATHS / AST",$"{m.frags} / {m.deaths} / {m.assists}");Line("STREAK",m.longest.ToString());
            Line("ACCURACY",m.shots>0?Mathf.Min(100,100f*m.hits/m.shots).ToString("F1")+"%":"-");
            Line("DAMAGE OUT / IN",m.damageOut+" / "+m.damageIn);
            if(Rules.Posts||Rules.mode==BattleKind.Territory){
                Line("CAPTURE",m.captures.ToString());Line("NEUTRALIZE",m.neutralized.ToString());
                Line("DEFENSE",m.guards.ToString());Line("OBJECTIVE TIME",TapeTime(m.contribution));
            }
            if(Rules.allowVehicles){
                Line("VEHICLES DISABLED",m.vehicles.ToString());Line("RIDE TIME",TapeTime(m.riding));
                Line("MOTOR DISTANCE",$"{m.carDistance:F0} M");Line("BICYCLE DISTANCE",$"{m.bikeDistance:F0} M");
                Line("REPAIR / RECOVERY",m.repairs+" / "+m.recoveries);Line("TRANSPORT",$"{m.transport:F0} M");
            }
            Line("SUPPLIES",m.supply.ToString());Line("OBJECTIVES",m.goals.ToString());
            if(Rules.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt){
                Line("CARRIES",m.carries.ToString());Line("DROPS RETURNED",m.reclaimed.ToString());
            }
            Line("TRAVEL",$"{DistanceOf(m):F0} M");Line("ALIVE",TapeTime(m.alive));Line("SCORE",m.points.ToString());
        }
        void Certificate(){
            if(honors.Count==0)return;
            if(!boardFont){
                boardFont=Font.CreateDynamicFontFromOSFont(TapeOsd.Korean,34);
                certificateFont=new GUIStyle{font=boardFont,alignment=TextAnchor.MiddleCenter};
                paperTone=new Texture2D(128,64,TextureFormat.RGBA32,false);
                var grain=new System.Random(100);var texels=new Color32[8192];
                for(int i=0;i<texels.Length;i++){int c=grain.Next(244,256);texels[i]=new Color32((byte)c,(byte)(c-5),(byte)(c-28),255);}
                paperTone.SetPixels32(texels);paperTone.Apply(false,true);
            }
            if(MatchKey(new Rect(56,344,73,39),"<"))awardPage=(awardPage+honors.Count-1)%honors.Count;
            if(MatchKey(new Rect(825,344,73,39),">"))awardPage=(awardPage+1)%honors.Count;
            var item=honors[awardPage];
            var gold=new Color(.71f,.53f,.17f);var ink=new Color(.14f,.12f,.07f);
            Block(new Rect(174,178,612,372),gold);GUI.DrawTexture(new Rect(179,183,602,362),paperTone);
            Block(new Rect(189,193,582,342),gold);GUI.DrawTexture(new Rect(191,195,578,338),paperTone);
            void W(int y,string txt,int px)=>Print(new Rect(209,y,543,43),certificateFont,px,ink,txt);
            W(199,"상     장",34);W(253,item.title,25);W(302,item.winner.name,22);
            W(349,item.note,20);W(385,"위와 같이 뛰어난 활약을 하였기에 이 상장을 수여합니다.",17);
            W(443,$"{finishedAt.Year:0000}년 {finishedAt.Month}월 {finishedAt.Day}일",17);W(481,"화양 어린이회",23);
            var scarlet=new Color(.76f,.13f,.085f);
            Panel(new Rect(621,458,62,61),new Color(1,.94f,.82f),scarlet);
            Print(new Rect(622,458,60,61),certificateFont,20,scarlet,"화양\n직인");
        }
    }
}
