using UnityEngine;

namespace ValleyCamcorder
{
public sealed partial class ValleyStrategicView
{
    readonly string[] orderLines=new string[4];
    readonly int[] orderSize=new int[4];
    readonly GUIContent orderMeasure=new GUIContent();
    int orderView=-1,orderVisibleFrame=-1;
    bool orderWidthDirty;
    static readonly Color orderBody=new Color32(1,6,92,228);
    void ClearOrderPanel(){
        orderView=orderVisibleFrame=-1;
        for(int i=0;i<orderLines.Length;i++)orderLines[i]=null;
        orderWidthDirty=true;
    }
    string PostName(int index){
        var p=OperationPoint(index);
        if(p==null)return "PERIMETER";
        return p.InBuilding?p.id+" "+p.level.caption:p.id;
    }
    string SectorOrder(int k,int side){
        var p=OperationPoint(k);
        if(p==null)return "SECURE AREA";
        return (p.owner!=side?"TAKE ":StableControl(p)?"HOLD ":"DEFEND ")+PostName(k);
    }
    void SetOrderLine(int row,string line){
        if(orderLines[row]==line)return;
        orderLines[row]=line;orderWidthDirty=true;
    }
    static readonly string[] cacheBearing={"N","NE","E","SE","S","SW","W","NW"};
    string CacheOrder(FieldPlan c){
        if((uint)c.primary>=cargo.Count)return "TAKE CACHE";
        var item=cargo[c.primary];
        string label="TAKE CACHE +"+item.value;
        if(!item.visible||item.carrier>=0)return label;
        // Treasure Hunt hides the capture point labels. Give a stable bearing
        // from the team's own HQ instead of inventing a sector on this map.
        var d=item.position-basesByTeam[c.side].point;d.y=0;
        if(d.sqrMagnitude<25)return label+" / HQ";
        int k=Mathf.RoundToInt(Vector3.SignedAngle(layout.North,d,Vector3.up)/45f);
        return label+" / HQ "+cacheBearing[(k+8)%8]+" "+Mathf.RoundToInt(d.magnitude)+"m";
    }
    void PrepareOrderPanel(FieldPlan c){
        orderView=c.side;
        string title=(HomeRabbit?"RABBIT":"BEAR")+" CMD    OP "+c.revision.ToString("D2",displayCalendar);
        string action,method,allocation;
        if(Rules.Posts||IsLand){
            action=SectorOrder(c.primary,c.side);
            var wing=OperationPoint(c.wing);
            string extra=wing==null?"":wing.owner!=c.side?"  /  TAKE ":"  /  HOLD ";
            string tactic=c.intent switch{
                Directive.Counter=>"COUNTERPUSH",
                Directive.Relief=>"REINFORCE",
                Directive.Hold=>"HOLD LINE",
                Directive.Reroute=>"CHANGE ROUTE",
                Directive.Break=>"BREAKOUT",
                Directive.Enclose=>"SPLIT PUSH",
                _=>c.activeArmor>0?"ARMOR PUSH":c.activeBikes>0?"RIDER RUSH":c.scopes>0?"OVERWATCH":
                    c.arrivals>0?"SECURE":"ADVANCE"
            };
            method=wing==null?tactic+"  /  FOCUS":tactic+extra+PostName(c.wing);
            allocation=c.wing>=0?"MAIN "+c.orders+"   WING "+c.assists:
                "MAIN "+c.orders+"   ON SITE "+c.arrivals;
        }else if(CargoOperation){
            bool flags=Rules.mode==BattleKind.CaptureTheFlag;
            action=c.intent switch{
                Directive.Recover=>"GET FLAG BACK",
                Directive.Raid=>"TAKE FLAG",
                Directive.Run=>flags?"ESCORT FLAG":"ESCORT CACHE",
                Directive.Interdict=>"CUT OFF CARRIER",
                Directive.Collect=>CacheOrder(c),
                _=>"SEARCH AREA"
            };
            method=c.intent switch{
                Directive.Run=>"COVER TO HQ",Directive.Recover=>"RECOVER AT SIGNAL",
                Directive.Interdict=>"FOLLOW SIGNAL",Directive.Search=>"PATROL LANES",
                _=>flags?"GUARD HQ / RAID":"SCREEN PICKUP"
            };
            allocation=c.intent==Directive.Collect&&c.orders==0?
                "DISPATCHING":"ASSIGNED "+c.orders+" / "+c.strength;
        }else if(Rules.mode==BattleKind.Escort){
            action=c.side==0?"PUSH CART":"STOP CART";
            method=cartContested?"FIGHT AT CART":c.side==0?"SCREEN AHEAD":"HOLD NEXT BEND";
            allocation="CART "+c.orders+"   COVER "+c.assists;
        }else{
            action=c.intent switch{
                Directive.Scatter=>"STAY CLEAR",Directive.Survive=>"HOLD SAFE ZONE",
                Directive.Chase=>"CHASE RUNNERS",Directive.Interdict=>"HUNT ARMOR",
                _=>"SWEEP "+PostName(c.primary)
            };
            method=c.primary<0?"CLOSE TO CENTER":
                c.intent==Directive.Scatter?"DISPERSE AT "+PostName(c.primary):
                c.intent==Directive.Search&&c.wing>=0?"PATROL "+PostName(c.wing):
                "CHECK "+PostName(c.primary);
            allocation="PATROL "+c.orders+"   CONTACT "+c.contacts;
        }
        if(c.strength>0&&c.orders+c.assists==0&&roundTime<.8f)allocation="ASSIGNING SQUADS";
        if(c.strength==0){
            method=Rules.Players==0?"SOLO PATROL":"REGROUP";
            allocation="NO ACTIVE SQUAD";
        }
        SetOrderLine(0,title);SetOrderLine(1,action);SetOrderLine(2,method);SetOrderLine(3,allocation);
    }
    bool ShowOrders=>MatchLive&&!Active&&!OpenSurvey&&!NoAllies&&!Rules.Individual&&
        FieldUniform.Role!=FieldRole.Najin&&!player.PhoneActive&&!player.Paused&&
        orderView==PlayerTeam&&Alive(0)&&!sides[PlayerTeam].outOfPlay;
    // Run only from the match-review harness. Evaluate the same planner on
    // copies of the map posts, without dispatching, spawning or advancing time.
    internal bool ReviewChangesOfPlan(){
        if(!commandReview||Rules.mode!=BattleKind.Conquest||objectives.Count<4)return true;
        var originals=objectives.ToArray();
        bool pass=true;
        try{
            for(int side=0;side<sides.Length;side++){
                for(int k=0;k<originals.Length;k++){
                    var original=originals[k];
                    var p=new BattlePost(original.id,original.point,original.radius,sides.Length){
                        owner=-1,lead=-1,level=original.level,value=original.value
                    };
                    p.neighbours.AddRange(original.neighbours);objectives[k]=p;
                }
                var c=new FieldPlan(side,objectives.Count,members.Length){strength=9,infantry=6};
                PlanFront(c,false);
                int start=c.primary;
                if(start<0){pass=false;continue;}
                var won=objectives[start];
                won.owner=won.lead=side;won.progress=1;
                PlanFront(c,false);
                int next=c.primary;
                bool advance=next>=0&&next!=start;
                if(!advance){pass=false;continue;}
                objectives[next].locked=true;
                PlanFront(c,false);
                int accessible=c.primary;
                bool unlocked=accessible>=0&&accessible!=start&&accessible!=next;
                if(!unlocked){pass=false;continue;}
                var stuck=objectives[accessible];
                int previousWing=c.cover;
                c.reports=2;
                for(int n=0;n<5;n++)UpdateReports(c);
                PlanFront(c,false);
                bool divide=c.primary==accessible&&c.wing>=0&&c.cover>previousWing&&c.cover+c.press<=c.strength;
                // Cross the edge for one briefing during a split push,
                // then stop sending new contacts. Keep both assignments
                // stable across the crossing and release after the lull.
                int revision=c.revision;
                c.reports=0;
                stuck.present[side]=1;
                UpdateReports(c);
                PlanFront(c,false);
                bool steady=c.revision==revision&&c.intent==Directive.Enclose&&c.cover>previousWing;
                stuck.present[side]=0;
                for(int n=1;n<5;n++)UpdateReports(c);
                PlanFront(c,false);
                divide&=c.cover==previousWing&&steady&&c.splitTicks==0;
                stuck.contested=true;c.improved=c.since=roundTime-35;
                PlanFront(c,false);
                bool split=c.primary!=accessible&&c.wing==accessible&&c.press+c.cover<=c.strength;
                won.contested=true;won.progress=.45f;
                PlanFront(c,false);
                bool responds=c.primary==start||c.wing==start;
                foreach(var p in objectives){p.contested=false;p.owner=p.lead=side;p.progress=1;}
                PlanFront(c,false);
                bool guard=c.primary>=0&&c.intent==Directive.Hold;
                pass&=advance&&unlocked&&split&&divide&&responds&&guard;
                Debug.Log($"CMD DRILL side={side} afterCapture={advance} locked={unlocked} split={split} relief={responds} hold={guard} approach={divide} steady={steady}");
            }
        }finally{
            for(int i=0;i<originals.Length;i++)objectives[i]=originals[i];
        }
        return pass;
    }
    internal bool CheckCommand(bool frame){
        if(!commandReview)return true;
        bool solitary=Rules.Individual||FieldUniform.Role==FieldRole.Najin||NoAllies;
        bool hasPanel=orderVisibleFrame==Time.frameCount;
        bool want=frame&&!solitary&&!Active&&!OpenSurvey&&Alive(0)&&!player.Paused&&
            !player.PhoneActive&&MatchLive;
        bool good=!frame||want==hasPanel;
        if(solitary&&(orderView!=-1||orderVisibleFrame>=0))good=false;
        int planned=0;
        if(!Rules.Individual&&Rules.Players>0){
            if(command==null)good=false;
            else foreach(var plan in command){
                if(sides[plan.side].outOfPlay)continue;
                if(plan.revision==0||plan.orders+plan.assists>plan.strength||
                    plan.primary>=0&&plan.primary==plan.wing)good=false;
                if(plan.orders>0)planned++;
                if(Rules.mode==BattleKind.TreasureHunt){
                    if(plan.assigned.Length<CacheCapacity||cargo.Count>plan.assigned.Length)good=false;
                    if(!frame){
                        int pickups=0,banked=0;
                        for(int i=1;i<=Rules.Players;i++)if(members[i].team==plan.side){
                            pickups+=members[i].carries;banked+=members[i].goals;
                        }
                        Debug.Log($"CMD HAUL side={plan.side} slots={plan.assigned.Length} total={cargo.Count} filled={plan.staffed}/{plan.claims} wait={plan.peakWait} pickups={pickups} delivered={banked}");
                        if(BattleRules.Has("--verify-couriers")&&
                            (plan.staffed==0||plan.peakWait>8||pickups==0))good=false;
                    }
                }
            }
        }
        if(ValleyCitadel.Live&&BattleRules.Has("--front-review")&&!frame){
            var far=ValleyCitadel.Site.Horizon;
            bool active=far&&far.Ready&&far.Playing==MatchLive&&far.Overload==0&&
                (roundTime<17||far.Launches>=4&&far.Breaks>=4&&far.Booms>0&&far.Shots>=3)&&
                (roundTime<27||far.Heard>=4);
            good&=active;
            Debug.Log($"HORIZON live pass={active} fired={far?.Launches} burst={far?.Breaks} shots={far?.Shots} heard={far?.Heard} lost={far?.Overload}");
        }
        Debug.Log($"CMD CHECK pass={good} t={roundTime:F1} role={FieldUniform.Role} mode={Rules.mode} frame={frame} visible={hasPanel} expect={want} issuing={planned} all={command?.Length??0}");
        return good;
    }
    internal void DrawOrderPanel(bool cockpit=false,bool dock=false){
        if(!ShowOrders||orderLines[0]==null||cockpit!=player.FlightView)return;
        orderVisibleFrame=Time.frameCount;
        if(filmStyle==null)filmStyle=new GUIStyle{font=Resources.Load<Font>("ValleyTape/Tape"),clipping=TextClipping.Clip};
        var panel=cockpit?new Rect(798,dock?196:113,220,91):HudPlate(new Rect(727,10,220,91));
        Block(panel,orderBody);
        Block(new Rect(panel.x,panel.y,panel.width,21),ValleyOsd.Blue);
        Block(new Rect(panel.x,panel.y+21,panel.width,1),ValleyOsd.Cyan);
        if(orderWidthDirty){
            for(int i=0;i<4;i++){
                int size=i==1?20:i==0?16:15;
                orderMeasure.text=orderLines[i];
                do{
                    filmStyle.fontSize=size;
                    if(filmStyle.CalcSize(orderMeasure).x<=panel.width-13||size<=10)break;
                    size--;
                }while(true);
                orderSize[i]=size;
            }
            orderWidthDirty=false;
            if(commandReview)Debug.Log($"CMD HUD side={orderView} op={orderLines[0]} goal={orderLines[1]} tactic={orderLines[2]} unit={orderLines[3]} font={orderSize[0]}/{orderSize[1]}/{orderSize[2]}/{orderSize[3]} frame={orderVisibleFrame}");
        }
        TapeLine(new Rect(panel.x+5,panel.y+0,210,21),orderLines[0],orderSize[0],Color.white);
        TapeLine(new Rect(panel.x+5,panel.y+22,210,26),orderLines[1],orderSize[1],ValleyOsd.Yellow);
        TapeLine(new Rect(panel.x+5,panel.y+48,210,20),orderLines[2],orderSize[2],Color.white);
        TapeLine(new Rect(panel.x+5,panel.y+68,210,20),orderLines[3],orderSize[3],ValleyOsd.Cyan);
    }
}
}
