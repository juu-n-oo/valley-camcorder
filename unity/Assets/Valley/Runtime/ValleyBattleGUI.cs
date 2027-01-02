using System;
using System.Globalization;
using UnityEngine;
namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        static readonly Color shadowBlue=new(.01f,.014f,.12f,.76f),recRed=new(1,.16f,.12f);
        static readonly CultureInfo displayCalendar=CultureInfo.InvariantCulture;
        GUIStyle filmStyle,certificateFont;
        float hudFresh;
        Vector3 hudLocation;
        bool hudFromCamera;
        string hudLine,hudTimer,hudTarget,hudProgress,hudTeam,hudMore,objectiveLine;
        string finalLine,finalClock,finalCalendar,finalResult;
        readonly Rect[] filmLabels=new Rect[80];
        int filmPins;
        // Keep tape digits independent of locale, both on the live HUD and
        // on the frame which hands the game over to the overhead camera.
        static readonly string[] tapePairs=BuildPairs();
        static string[] BuildPairs(){
            var pairs=new string[100];
            for(int i=0;i<pairs.Length;i++)pairs[i]=i.ToString("D2",CultureInfo.InvariantCulture);
            return pairs;
        }
        static string TapeTime(float t,bool includeHours=false){
            int seconds=Mathf.Max(0,Mathf.FloorToInt(t+.0001f));
            string mm=tapePairs[seconds/60%60],ss=tapePairs[seconds%60];
            if(!includeHours&&seconds<3600)return mm+":"+ss;
            int h=seconds/3600;
            string hh=h<tapePairs.Length?tapePairs[h]:h.ToString(displayCalendar);
            return hh+":"+mm+":"+ss;
        }
        static void Block(Rect rect,Color c){
            var prev=GUI.color;
            GUI.color=c;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=prev;
        }
        void TapeLine(Rect r,string value,int px,Color ink,bool shadow=true,TextAnchor align=TextAnchor.MiddleCenter){
            if(string.IsNullOrEmpty(value))return;
            filmStyle.alignment=align;
            if(shadow){
                var shade=r;shade.position+=new Vector2(1,2);
                Print(shade,filmStyle,px,new Color(0,0,.02f,ink.a*.88f),value);
            }
            Print(r,filmStyle,px,ink,value);
        }
        bool MatchKey(Rect r,string label,bool on=false,int px=18){
            bool hover=r.Contains(Event.current.mousePosition);
            var color=on?ValleyOsd.Yellow:hover?ValleyOsd.Cyan:ValleyOsd.Menu;
            Block(r,color);
            TapeLine(r,label,px,on||hover?ValleyOsd.Shade:Color.white,false);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        readonly GUIContent objectiveMeasure=new GUIContent();
        float objectiveWidth;
        int objectiveSize;
        void RebuildHud(){
            hudFresh=roundTime+.14f;
            var side=sides[PlayerTeam];
            hudTimer=(State==BattlePhase.Overtime?"OT "+TapeTime(overtime):Rules.minutes==0?TapeTime(roundTime):TapeTime(Mathf.Ceil(timeLeft)));
            hudLine=BattleRules.Title(Rules.mode);
            hudProgress=null;hudTarget=null;hudTeam=hudMore=null;hudFocus=null;
            if(SoloMission){
                hudFromCamera=deskLens==2||stage==Stage.Observing;
                hudLocation=hudFromCamera?strategic.transform.position:player.transform.position;
                hudLine="NAJIN   /   MOST KILLS";
                hudTeam=NajinTally;
                objectiveLine=null;
                return;
            }
            if(Rules.Front)hudLine+="   "+(front+1)+" / "+(finalSector+1);
            if(Rules.Individual){
                if(RandomInsertion)hudMore=NajinTally;
                int lead=Leader();hudTeam="YOU "+side.points+"   /   "+(lead<0?"TIED":"LEAD "+sides[lead].points)+"   /   TARGET "+Rules.target;
                if(Rules.mode==BattleKind.LastStanding){
                    int left=0;foreach(var entry in sides)left+=entry.alive;hudTeam="ALIVE   "+left;
                }
            }
            else {
                foreach(var team in sides){
                    string value=SideMetric(team);
                    var metric=(team.id==PlayerTeam?">":"")+team.name+" "+value;
                    if(team.id<4)hudTeam+=(team.id==0?"":"    ")+metric;
                    else hudMore+=(team.id==4?"":"    ")+metric;
                }
            }
            if(Rules.mode==BattleKind.Siege&&front==finalSector)
                hudMore="FINAL HOLD   "+TapeTime(holdTicks*.1f)+" / "+TapeTime(Rules.hold);
            if(Rules.mode==BattleKind.Tag)hudTeam=(PlayerTeam==0?">":"")+"CHASERS "+sides[0].alive+
                "    /    "+(PlayerTeam==1?">":"")+"RUNNERS "+sides[1].alive;
            if(Rules.mode==BattleKind.VehicleWarfare)hudMore="WRECKS "+side.destroyed+"   /   TARGET "+Rules.target+" PTS";
            if(Rules.mode==BattleKind.TeamDeathmatch)hudMore="TARGET "+Rules.target+" PTS";
            if(Rules.mode==BattleKind.TreasureHunt)hudMore="DELIVER   /   TARGET "+Rules.target+" PTS";
            if(Rules.mode==BattleKind.TotalWar){
                int linked=0;
                foreach(var p in objectives)if(p.owner==PlayerTeam&&SecuredDepot(p))linked++;
                hudMore="LINKS "+linked+"   SUPPLY "+Mathf.FloorToInt(side.supplies)+
                    "   VEHICLES "+Mathf.FloorToInt(side.vehicles)+"/10";
            }
            if(Rules.mode==BattleKind.CaptureTheFlag){
                var own=cargo[PlayerTeam];
                hudMore=(own.carrier>=0?"FLAG TAKEN":own.timer>0?
                    "DROPPED "+Mathf.CeilToInt(own.timer-roundTime)+" S":"FLAG SAFE")+"   /   TARGET "+Rules.target;
            }
            bool observing=deskLens==2||stage==Stage.Observing;
            var pos=observing?strategic.transform.position:player.transform.position;
            hudLocation=pos;hudFromCamera=observing;
            float nearest=float.PositiveInfinity;
            if(Rules.Posts)foreach(var p in objectives){
                if(p.disabled||p.locked)continue;
                float d=Vector3.Distance(p.point,pos);
                if(d>=nearest||!observing&&p.owner==PlayerTeam&&d>p.radius&&!p.contested)continue;
                nearest=d;hudFocus=p;hudTarget=PlaceCode(p,pos)+"   "+Mathf.RoundToInt(d)+" M";
                hudProgress=p.contested?"CONTESTED":p.lead<0?"NEUTRAL":
                    ((p.progress>=1?"HELD":p.owner>=0&&p.present[p.owner]==0?"NEUTRALIZE":"CAPTURE")+"   "+
                     Mathf.RoundToInt(p.progress*100)+"%");
            }
            if(IsCarrier(null))hudTarget="RETURN   "+Mathf.RoundToInt(Vector3.Distance(pos,basesByTeam[PlayerTeam].point))+" M";
            else foreach(var t in cargo){
                if(!t.visible||t.carrier>=0&&!Rules.carrierPing&&members[t.carrier].team!=PlayerTeam)continue;
                float d=Vector3.Distance(pos,t.position);
                if(d>=nearest||t.team==PlayerTeam&&!FlagAway(PlayerTeam))continue;
                nearest=d;
                var task=t.carrier>=0?(members[t.carrier].team==PlayerTeam?"ESCORT ":"INTERCEPT "):
                    t.timer>0?"RECOVER ":"TAKE ";
                var target=Rules.mode==BattleKind.Escort?"CART":task+(t.team<0?"CACHE +"+t.value:"FLAG");
                hudFocus=null;hudTarget=target+"   "+Mathf.RoundToInt(d)+" M";
                if(Rules.mode==BattleKind.Escort)hudProgress=(cartContested?"CONTESTED ":escortActive?"ESCORT ":
                    escortIdle>=Rules.sectorBackoff&&escortDistance>escortMeters[securedCorner]+.1f?"ROLLBACK ":"")+Mathf.RoundToInt(100*escortDistance/Mathf.Max(.1f,routeLength))+"%";
            }
            if(Rules.shrink&&Rules.mode is BattleKind.Tag or BattleKind.LastStanding)
                hudProgress="ZONE   "+Mathf.RoundToInt(boundaryRadius)+" M";
            if(!observing&&Rules.mode==BattleKind.Tag&&Alive(0))hudTarget=TagPrompt();
            if(IsLand){
                BattleSide leader=side;
                foreach(var contender in sides)if(contender.dominance>leader.dominance)leader=contender;
                hudMore="TARGET "+Mathf.RoundToInt(Rules.share*100)+"%   "+leader.name+" HOLD   "+
                    TapeTime(leader.dominance)+" / "+TapeTime(Rules.hold);
            }
            if(IsLand&&!observing){
                int index=CellAt(pos);
                var cell=index>=0?grid[index]:null;
                if(cell!=null){
                    hudTarget=cell.id+"   "+(cell.owner<0?"NEUTRAL":sides[cell.owner].name);
                    hudProgress=cell.contested?"CONTESTED":cell.owner>=0&&!cell.connected?
                        "CUT OFF   "+Mathf.CeilToInt(Rules.isolatedSeconds-cell.value)+" S":
                        cell.home?"HQ":!Adjacent(cell,PlayerTeam)?"NO LINK":Mathf.RoundToInt(cell.progress*100)+"%";
                }
            }
            if(members[0].item>=0&&Alive(0)){
                bool blocked=Rules.mode==BattleKind.CaptureTheFlag&&FlagAway(PlayerTeam);
                var carried=cargo[members[0].item];
                string reward=carried.team<0?" +"+carried.value:"";
                hudTarget=blocked?"RECOVER HOME FLAG":"BRING HOME"+reward+"   "+Mathf.CeilToInt(Vector3.Distance(pos,basesByTeam[PlayerTeam].point))+" M";
            }
            if(!observing&&awaitingPlayer&&members[0].dead){
                int wait=Mathf.CeilToInt(members[0].respawnAt-roundTime);
                hudTarget=SpectatorOnly?"SPECTATING":stage==Stage.Countdown||stage==Stage.Descending||stage==Stage.Aligning?
                    "DEPLOYING":wait>0?"REDEPLOY IN   "+wait+" S":stage==Stage.Selecting?"SELECT DROP":null;
                hudProgress=null;
            }
            objectiveLine=hudTarget==null?hudProgress:hudProgress==null?hudTarget:hudTarget+"    "+hudProgress;
            if(!string.IsNullOrEmpty(objectiveLine)){
                objectiveMeasure.text=objectiveLine;
                objectiveSize=16;
                do{
                    filmStyle.fontSize=objectiveSize;
                    objectiveWidth=Mathf.Max(326,Mathf.Ceil(filmStyle.CalcSize(objectiveMeasure).x)+20);
                    if(objectiveWidth<=484||objectiveSize==11)break;
                    --objectiveSize;
                }while(true);
            }
        }
        string SideMetric(BattleSide s){
            if(s.outOfPlay)return "OUT";
            if(Rules.Front&&s.id==1)return s.posts+" POSTS";
            if(Rules.Tickets)return Mathf.CeilToInt(s.tickets).ToString();
            if(Rules.mode==BattleKind.Territory)return Mathf.RoundToInt(100f*s.area/Mathf.Max(1,playableArea))+"%";
            if(Rules.mode is BattleKind.Tag or BattleKind.LastStanding)return s.alive.ToString();
            return s.points.ToString();
        }
        void LiveHUD(){
            // Do not carry a distance from the free camera or a prior
            // deployment into the first frame on another storey.
            bool watching=deskLens==2||stage==Stage.Observing;
            var here=watching?strategic.transform.position:player.transform.position;
            if(roundTime>=hudFresh||hudTimer==null||watching!=hudFromCamera||
                (here-hudLocation).sqrMagnitude>4)RebuildHud();
            float more=hudMore==null?0:21;
            plateFrame=Time.frameCount;plateCount=0;
            Block(HudPlate(new Rect(258,10,444,56+more)),shadowBlue);
            TapeLine(new Rect(264,12,288,23),hudLine,17,ValleyOsd.Cyan);
            TapeLine(new Rect(556,12,142,23),hudTimer,20,State==BattlePhase.Overtime?ValleyOsd.Yellow:Color.white);
            int font=sides.Length>3&&!Rules.Individual?16:20;
            TapeLine(new Rect(264,35,432,27),hudTeam,font,Color.white);
            if(more>0)TapeLine(new Rect(264,56,432,27),hudMore,Rules.mode==BattleKind.TotalWar?15:font,Color.white);
            if(hudTarget!=null||hudProgress!=null){
                var strip=HudPlate(new Rect(480-objectiveWidth*.5f,68+more,objectiveWidth,24));
                Block(strip,shadowBlue);
                TapeLine(strip,objectiveLine,objectiveSize,ValleyOsd.Yellow);
            }
            if(roundTime<newsUntil)TapeLine(HudPlate(new Rect(224,100+more,512,23)),news,18,ValleyOsd.Yellow);
            if(roundTime<actionUntil)TapeLine(HudPlate(new Rect(605,115,342,26)),actionText,17,Color.white,true,TextAnchor.MiddleRight);
            DrawOrderPanel();
        }
        bool DrawMatchOverlay(){
            if(MapPaused||Menu&&Menu.InDeploymentSetup)return false;
            if(!MatchEnded&&!MatchLive&&!debugMatch)return false;
            if(!MatchEnded&&!debugMatch&&(player.PhoneActive||!Active&&player.Paused))return false;
            var old=GUI.matrix;var tint=GUI.color;var depth=GUI.depth;
            try{
                if(filmStyle==null)filmStyle=new GUIStyle{font=Resources.Load<Font>("ValleyTape/Tape"),clipping=TextClipping.Clip};
                float scale=Mathf.Min(Screen.width/960f,Screen.height/720f);
                var origin=new Vector3((Screen.width-960*scale)*.5f,(Screen.height-720*scale)*.5f,0);
                GUI.matrix=Matrix4x4.TRS(origin,Quaternion.identity,new Vector3(scale,scale,1));
                GUI.depth=-19;
                if(MatchEnded){
                    var full=new Rect(-origin.x/scale,-origin.y/scale,Screen.width/scale,Screen.height/scale);
                    if(State is BattlePhase.Scoreboard or BattlePhase.Intermission){
                        Block(full,ValleyOsd.Blue);
                        if(deskSnapshot&&State==BattlePhase.Scoreboard)DebugSnapshot();
                        else Board();
                    }
                    else FilmOverlay(full);
                }else if(!debugMatch&&!OpenSurvey&&!(SoloMission&&stage==Stage.Selecting)&&Event.current.type==EventType.Repaint)LiveHUD();
                if(debugMatch){
                    if(deskPreview!=PreviewMode.Off&&filmBlack>0&&Event.current.type==EventType.Repaint)
                        Block(new Rect(-origin.x/scale,-origin.y/scale,Screen.width/scale,Screen.height/scale),new Color(0,0,0,filmBlack));
                    DebugBoard();
                }
                return MatchEnded||debugMatch;
            }finally{GUI.matrix=old;GUI.color=tint;GUI.depth=depth;}
        }
        void FilmOverlay(Rect full){
            if(Event.current.type!=EventType.Repaint)return;
            float arrival=filmTime-Rules.movieSeconds;
            float alpha=Smooth((filmTime-.2f)/.55f)*(1-Smooth((filmTime-2.55f)/1.4f));
            if(alpha>0){
                // Ease the title out of the silhouette as the camera clears the avatar.
                float lift=filmOverhead?0:132*Smooth((filmTime/Rules.movieSeconds-.105f)/.125f);
                TapeLine(new Rect(90,284-lift,780,94),Outcome,Outcome.Length>8?54:78,new Color(1,1,.98f,alpha));
                TapeLine(new Rect(90,383-lift,780,32),MatchReason,25,new Color(1,1,.93f,alpha));
            }
            if(arrival>=-.5f){
                filmPins=0;
                if(arrival<1.92f)WorldLabels(full);
                else FinalUnits(full);
                var label=arrival<1.92f?finalLine:finalResult;
                Block(new Rect(150,19,660,36),shadowBlue);
                TapeLine(new Rect(152,19,656,36),label,label.Length>42?15:22,Color.white);
                if(!filmSignal){
                    if(Time.unscaledTime%1<.68f)Block(new Rect(44,82,16,16),recRed);
                    TapeLine(new Rect(67,69,71,38),"REC",30,recRed);
                }else TapeLine(new Rect(38,69,102,38),"STOP",30,Color.white);
                TapeLine(new Rect(666,64,258,42),"SP   "+finalClock,25,Color.white,true,TextAnchor.MiddleRight);
                TapeLine(new Rect(383,615,540,82),finalCalendar,30,Color.white,true,TextAnchor.MiddleRight);
            }
            if(filmBlack>0)Block(full,new Color(0,0,0,filmBlack));
            if(arrival>=3.52f){
                var blue=ValleyOsd.Blue;blue.a=Smooth((arrival-3.54f)/.64f);
                Block(full,blue);
                if(arrival<=3.88f)for(int i=0;i<11;i++){
                    float line=Mathf.Repeat(i*73.14f+(int)(arrival*23)*391,720);
                    Block(new Rect(full.x,line,full.width,1+i%2),new Color(.95f,.98f,1,.11f));
                }
                if(arrival>4)TapeLine(new Rect(130,260,700,165),"ZULY 00",86,Color.white);
            }
        }
        Vector2 FilmProject(Vector3 p,Rect full){
            var v=strategic.WorldToViewportPoint(p);
            return new Vector2(full.x+v.x*full.width,full.y+(1-v.y)*full.height);
        }
        // Small red score digits on saturated blue lose contrast on a 576-line
        // display. Use a lighter shade of the same faction ink for text only.
        Color ReportTint(int id){
            var tint=TeamTint(id);
            // The blue CRT background otherwise swallows violet factions.
            // Preserve hue and world markers, lifting only low-luma text.
            float luma=.2126f*tint.r+.7152f*tint.g+.0722f*tint.b;
            return Color.Lerp(tint,Color.white,Mathf.Max(.28f,(.77f-luma)/Mathf.Max(.001f,1-luma)));
        }
        void WorldLabels(Rect full){
            MatchDrawMap(full,p=>FilmProject(p,full));
            foreach(var p in byLabel.Values){
                if(!p.home&&(!Rules.Posts&&!IsLand||p.disabled))continue;
                var at=FilmProject(p.point,full);
                var ink=ReportTint(p.owner);
                float w=p.home?84:p.InBuilding?89:52;
                // Leave the secured footprint visible under its label and
                // reserve the top/bottom strips for camcorder text.
                float rise=p.owner>=0&&!p.home&&!IsLand?
                    Mathf.Min(38,Vector2.Distance(at,FilmProject(p.point+layout.North*p.SouthExtent,full)))+12:0;
                var r=new Rect(Mathf.Clamp(at.x-w*.5f,full.x,full.xMax-w),
                    Mathf.Clamp(at.y-13-rise,full.y+57,full.yMax-30),w,26);
                if(r.y<106&&(r.xMin<146||r.xMax>665))r.y=107;
                if(r.yMax>612&&r.xMax>380)r.y=584;
                for(int i=0;i<filmPins;i++)if(r.Overlaps(filmLabels[i])){
                    r.y=filmLabels[i].yMax+1;i=-1;
                }
                if(filmPins>=filmLabels.Length||r.yMax>full.yMax)continue;
                filmLabels[filmPins++]=r;
                if(at.y>r.yMax+2)Block(new Rect(at.x-.55f,r.yMax,1.1f,at.y-r.yMax),ink);
                else if(at.y<r.yMin-2)Block(new Rect(at.x-.55f,at.y,1.1f,r.yMin-at.y),ink);
                Block(new Rect(at.x-2,at.y-2,4,4),ink);
                Panel(r,shadowBlue,ink);
                TapeLine(r,LevelName(p.id)+(p.contested?" !":""),p.InBuilding?12:18,ink,false);
            }
        }
        readonly System.Collections.Generic.List<(Vector3 point,int team,int index)> finalUnits=new(48);
        readonly System.Collections.Generic.List<(Vector3 point,bool bicycle)> finalCars=new(48);
        void SnapshotUnits(){
            finalUnits.Clear();finalCars.Clear();
            // Ticket exhaustion excludes a team from live orders, not from the last frame.
            for(int i=members.Length-1;i>=0;i--){
                var m=members[i];
                if(m.dead||m.removed||m.deployments==0)continue;
                if(i==0){if(player.Rewinding||player.Health<=0||player.Staging||player.InRange)continue;}
                else{
                    var a=Actor(i);if(!a||!a.isActiveAndEnabled||a.Health<=0)continue;
                }
                finalUnits.Add((Where(i),m.team,i));
            }
            // Include recoverable parked vehicles and scouts whose driver
            // has dismounted. Destruction markers already account for wrecks.
            foreach(var x in motorPool)if(x.Key&&x.Key.gameObject.activeInHierarchy&&x.Key.Hull>0&&!x.Key.Flooded)
                finalCars.Add((x.Key.transform.position,false));
            foreach(var x in wheelPool)if(x.Key&&x.Key.gameObject.activeInHierarchy&&x.Key.CanRide)
                finalCars.Add((x.Key.transform.position,true));
            Debug.Log($"MATCH last frame units={finalUnits.Count} vehicles={finalCars.Count} contacts={skirmishes.Count} wrecks={wrecks.Count}");
        }
        void FinalUnits(Rect full){
            void Mark(Vector3 p,Color c,float size,bool cross=false){
                var at=FilmProject(p,full);
                if(!full.Contains(at))return;
                float x=at.x-size*.5f,y=at.y-size*.5f;
                Block(new Rect(x-1,y-1,size+2,size+2),shadowBlue);
                if(cross){
                    Block(new Rect(at.x-1,y,2,size),c);Block(new Rect(x,at.y-1,size,2),c);
                }else Block(new Rect(x,y,size,size),c);
            }
            var amber=new Color(1,.52f,.28f,.86f);
            foreach(var p in skirmishes)Mark(p,amber,9,true);
            foreach(var p in wrecks)Mark(p,Color.white,8,true);
            foreach(var x in finalCars)Mark(x.point,ValleyOsd.Yellow,x.bicycle?7:12);
            enemyCount=0;
            foreach(var unit in finalUnits){
                if(NoAllies){
                    if(unit.index==0)Mark(unit.point,Color.white,12);
                    else {
                        var spot=FilmProject(unit.point,full);
                        if(full.Contains(spot))enemyDots[enemyCount++]=BlipBox(spot,3);
                    }
                    continue;
                }
                if(unit.index==0)Mark(unit.point,Color.white,12);
                Mark(unit.point,TeamTint(unit.team),unit.index==0?7:5);
            }
            if(enemyCount!=0)PlotEnemies();
            Block(new Rect(124,568,712,35),shadowBlue);
            TapeLine(new Rect(128,568,164,35),"UNITS",18,Color.white);
            TapeLine(new Rect(292,568,164,35),"VEHICLES",18,ValleyOsd.Yellow);
            TapeLine(new Rect(456,568,164,35),"+ WRECKS",18,Color.white);
            TapeLine(new Rect(620,568,208,35),"+ LAST CONTACT",18,amber);
        }
    }
}
