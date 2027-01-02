using UnityEngine;
using System;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        enum AirTicket { None, Buy, Deck }
        AirTicket ticket;
        Airship reservedShip;
        AirRider[] crew;
        readonly List<Airship> ships=new(2);
        readonly Dictionary<int,float> nextAirLaunch=new();
        // A destroyed ship uses the battle clock. A failed search for a
        // launch position merely delays the NPC's next attempt.
        readonly Dictionary<int,float> airRebuild=new();
        int AirDelay(int team)=>airRebuild.TryGetValue(team,out float ready)?
            Mathf.Max(0,Mathf.CeilToInt(ready-roundTime)):0;
        static string AirClock(int left)=>$"{left/60:00}:{left%60:00}";
        // Optional Sandbox opener. Both teams still need their own
        // funded pilot and a free airship. A bad approach never bills
        // the player or moves a previously launched ship.
        bool pairLaunch;
        bool PairOffered=>Rules.mode==BattleKind.Sandbox&&!firstSpawn&&ticket==AirTicket.Buy;
        bool PairReady=>PairOffered&&Rules.npcs>=3&&InitialFunds>=Rules.AirPrice;
        bool TogglePair(){
            if(!PairReady)return false;
            pairLaunch=!pairLaunch;
            blocked=false;landingReason=null;
            return true;
        }
        bool AirSelected=>ticket!=AirTicket.None;
        bool AirMenu=>Managed&&!Rules.Individual&&Rules.HasVehicles&&!SoloMission&&!RandomInsertion&&
                      Home!=null&&!SpectatorOnly&&!resultLocked;
        internal AirRider Rider(int i)=>crew!=null&&(uint)i<crew.Length?crew[i]:null;
        internal bool OnAirship(int i)=>Rider(i)?.Aboard==true;
        internal Airship Flying(int team){
            foreach(var ship in ships)if(!ship.gone&&ship.team==team)return ship;
            return null;
        }
        bool OfferFlight(int i,bool buying){
            if(!Managed||!Rules.HasVehicles||Rules.Individual||Independent(i)||resultLocked)return false;
            var m=members[i];
            if(m.removed||sides[m.team].outOfPlay||FootCourier(i)||m.item>=0&&!Rules.carrierRide)return false;
            if(buying&&(AirDelay(m.team)>0||Rules.mode==BattleKind.TotalWar&&!SupportAvailable(m.team,true)||
                DeploymentAllowed!=null&&!DeploymentAllowed(basesByTeam[m.team].id,0)))return false;
            return true;
        }
        void CancelFlight(){
            if(reservedShip!=null)reservedShip.reserved=-1;
            reservedShip=null;ticket=AirTicket.None;
            pairLaunch=false;
        }
        string FlightError(){
            if(ticket==AirTicket.Buy&&AirDelay(PlayerTeam)>0)return "AIRSHIP READY IN "+AirClock(AirDelay(PlayerTeam));
            if(!AirSelected||!OfferFlight(0,ticket==AirTicket.Buy)||!CanDeploy(members[0]))return "UNAVAILABLE";
            if(ticket==AirTicket.Buy){
                if(Flying(PlayerTeam)!=null)return "AIRSHIP ALREADY IN SERVICE";
                if(player.account.balance<Rules.AirPrice)return "LOW SCORE";
            }else{
                if(reservedShip==null||reservedShip.team!=PlayerTeam||!reservedShip.Platform)return "DECK CLOSED";
                if(reservedShip.Occupants>=Airship.Capacity)return "DECK FULL";
            }
            return null;
        }
        bool ChooseFlight(Airship ship){
            if(!AirMenu||stage!=Stage.Selecting||ship!=null&&(!ship.Platform||ship.team!=PlayerTeam))return false;
            if(ship==null&&(!OfferFlight(0,true)||Flying(PlayerTeam)!=null))return false;
            var port=Array.Find(sites,s=>s.label==basesByTeam[PlayerTeam].id);
            if(port==null)return false;
            CancelFlight();selected=port;
            houseSelected=cycleSelected=blocked=false;
            ticket=ship==null?AirTicket.Buy:AirTicket.Deck;
            reservedShip=ship;
            ResetLanding();return true;
        }
        bool ConfirmFlight(){
            var error=FlightError();
            if(error!=null){landingReason=error;blocked=true;return false;}
            if(reservedShip!=null)reservedShip.reserved=0;
            if(!firstSpawn)State=BattlePhase.Countdown;
            blocked=false;Enter(Stage.Countdown);
            return true;
        }
        void AbortFlight(string message){
            CancelFlight();ResetLanding();blocked=true;landingReason=message;
            if(!firstSpawn)State=BattlePhase.Deployment;
            PlaceOverview();Enter(Stage.Selecting);
        }
        void FinishFlight(){
            string issue=FlightError();
            if(issue!=null){AbortFlight(issue);return;}
            bool buy=ticket==AirTicket.Buy;
            Airship ship=buy?LaunchAirship(0,HomeRabbit):reservedShip;
            if(ship==null){AbortFlight(pairLaunch?"NO PAIR   /   TRY SOLO":"NO CLEAR AIRSPACE");return;}
            if(!Board(ship,0,buy)){
                if(buy)RetireShip(ship);
                AbortFlight("DECK OCCUPIED");return;
            }
            if(buy&&pairLaunch&&Flying(PlayerTeam^1) is Airship opponent){
                ship.PairWith(opponent);
                opponent.PairWith(ship);
            }
            var r=Rider(0);
            Vector3 point=r.World;
            float yaw=ship.Yaw;
            if(player.Health<=0||player.Rewinding)player.RespawnAt(point,yaw,0);
            else{player.Warp(point,yaw,0);player.IssueLoadout();}
            player.SelectPatrolBase(selected.label);
            player.Mobilize();player.CombatBoundary.Reset();player.SkipArrival();
            if(buy)player.account.Spend(Rules.AirPrice);
            BeginFighting();CancelFlight();
            strategic.enabled=false;RestoreListenerAndFog();player.view.enabled=true;
            Enter(Stage.Inactive);player.PlayTape(fullscreen);
            player.JoinAir(r);
            Physics.SyncTransforms();
            Debug.Log($"AIR DEPLOY {ship.Code} pilot={buy} wallet={player.CombatScore} crew={ship.Occupants} at={ship.At}");
        }
        bool AirPad(Site site){
            if(!Managed||Rules.Individual||!Rules.HasVehicles||Solo||RandomInsertion||resultLocked||
                !byLabel.TryGetValue(site.label,out var post)||!post.home||post.owner<0)return false;
            if(Home!=null&&(!AirMenu||basesByTeam[PlayerTeam]!=post))return false;
            return Rules.mode!=BattleKind.TotalWar||SupportAvailable(post.owner,true);
        }
        bool PickAir(Vector2 pointer){
            if(stage!=Stage.Selecting||MapPaused||MenuIntercept||Menu&&Menu.InDeploymentSetup)return false;
            foreach(var site in sites){
                if(!site.airRect.Contains(pointer)||!AirPad(site)||!CanSpawn(site.label))continue;
                int team=byLabel[site.label].owner;
                var ship=Flying(team);
                if(AirDelay(team)>0||ship!=null&&(!ship.Platform||ship.Occupants>=Airship.Capacity))return true;
                if(Home==null&&!Choose(site.label,false))return true;
                if(TeamAtPort(team,ship))ChooseFlight(ship);
                return true;
            }
            return false;
        }
        bool TeamAtPort(int team,Airship ship)=>team==PlayerTeam&&OfferFlight(0,ship==null);
        void DrawAirPad(Site site,float scale){
            var r=site.airButton;
            int team=byLabel[site.label].owner;
            var ship=Flying(team);
            int delay=AirDelay(team);
            bool canUse=delay==0&&(ship==null||ship.Platform&&ship.Occupants<Airship.Capacity)&&
                (Home==null||TeamAtPort(team,ship));
            var ink=delay>0?ValleyOsd.Cyan:!canUse?Color.gray:AirSelected&&selected==site?ValleyOsd.Yellow:Color.white;
            Panel(r,canUse?ValleyOsd.Blue:ValleyOsd.Shade,ink);
            // Balloon, ropes and curved boat in the same two-pixel grid as the car and bicycle.
            var old=GUI.color;GUI.color=ink;
            void Pixels(int x,int y,int w,int h)=>GUI.DrawTexture(
                new Rect(r.x+(6+2*x)*scale,r.y+(4+2*y)*scale,w*2*scale+.1f,h*2*scale+.1f),Texture2D.whiteTexture);
            if(ship?.toto??HomeRabbit){
                Pixels(7,0,2,3);Pixels(12,0,2,3);
            }else{
                Pixels(5,1,3,2);Pixels(13,1,3,2);
            }
            Pixels(6,3,9,1);Pixels(4,4,13,1);Pixels(3,5,15,3);Pixels(4,8,13,1);Pixels(6,9,9,1);
            Pixels(5,10,1,2);Pixels(15,10,1,2);Pixels(10,10,1,2);
            Pixels(1,11,2,2);Pixels(18,11,2,2);Pixels(2,12,17,1);Pixels(3,13,15,1);Pixels(5,14,11,1);
            GUI.color=old;
            string caption=delay>0?AirClock(delay):ship==null?"1/1":canUse?"DECK":"0/1";
            Print(new Rect(r.x+49*scale,r.y,54*scale,r.height),digits,(delay>0?14:17)*scale,ink,caption);
        }
        void DrawAirOffer(float scale){
            if(!AirMenu)return;
            var ship=Flying(PlayerTeam);
            string type=HomeRabbit?"TOTO":"BANDALI";
            bool canBuy=ship==null&&OfferFlight(0,true);
            bool canBoard=ship!=null&&ship.Platform&&ship.Occupants<Airship.Capacity;
            var rect=new Rect(10*scale,58*scale,Mathf.Min(Screen.width*.255f,254*scale),43*scale);
            var tint=AirSelected?ValleyOsd.Yellow:canBoard||canBuy||AirDelay(PlayerTeam)>0?ValleyOsd.Cyan:Color.gray;
            Panel(rect,AirSelected?ValleyOsd.Blue:ValleyOsd.Shade,tint);
            int delay=AirDelay(PlayerTeam);
            string value=delay>0?"AIRSHIP   "+AirClock(delay):ship==null?$"{type} AIRSHIP   {Rules.AirPrice}":
                ship.Platform?$"{ship.Code}   DECK   {ship.Occupants}/{Airship.Capacity}":ship.Code+"   DESCENT";
            Print(rect,digits,16*scale,tint,value);
            if(GUI.Button(rect,GUIContent.none,GUIStyle.none)){
                if(AirSelected)CancelFlight();
                else if(canBuy||canBoard)ChooseFlight(ship);
            }
            if(PairOffered){
                var option=new Rect(rect.x,rect.yMax+5*scale,rect.width,34*scale);
                var textColor=pairLaunch?ValleyOsd.Yellow:PairReady?ValleyOsd.Cyan:Color.gray;
                Panel(option,pairLaunch?ValleyOsd.Blue:ValleyOsd.Shade,textColor);
                string label=PairReady?(pairLaunch?"DECK DUEL   ON":"DECK DUEL   OFF"):
                    Rules.npcs<3?"DUEL   NEED 3+ NPC":$"DUEL   NEED {Rules.AirPrice}";
                Print(option,digits,14*scale,textColor,label);
                if(GUI.Button(option,GUIContent.none,GUIStyle.none))TogglePair();
            }
            if(ship==null||!ship.Platform)return;
            var projected=strategic.WorldToScreenPoint(ship.At);
            float x=Mathf.Clamp(projected.x,86*scale,Screen.width-86*scale);
            float y=Mathf.Clamp(Screen.height-projected.y,127*scale,Screen.height-149*scale);
            var badge=new Rect(x-78*scale,y-18*scale,156*scale,36*scale);
            var pin=new Rect(Mathf.Clamp(projected.x,5,Screen.width-5)-4*scale,
                Mathf.Clamp(Screen.height-projected.y,5,Screen.height-5)-4*scale,8*scale,8*scale);
            DangerLeader(badge,pin.center,tint,scale);
            Block(pin,tint);Panel(badge,ValleyOsd.Blue,tint);
            Print(badge,digits,15*scale,tint,$"{ship.Code}  +{Airship.Capacity-ship.Occupants}");
            if(GUI.Button(badge,GUIContent.none,GUIStyle.none)&&canBoard)ChooseFlight(ship);
        }
        void AirStatus(Rect at,float scale){
            var issue=FlightError();
            Panel(at,ValleyOsd.Shade,ValleyOsd.Blue);
            Print(at,digits,15*scale,issue==null?ValleyOsd.Cyan:ValleyOsd.Yellow,
                issue??(pairLaunch?"DECK DUEL   /   RIVAL HOLDS 35 SEC":ticket==AirTicket.Buy?"PILOT   /   E  TO DECK    X  REPAIR":"DECK   /   W + SPACE  TO VAULT"));
        }

        Vector3 AirCentre=>layout.World((layout.northWest+layout.southEast)*.5f);
        Vector3 AirLimits(Vector3 proposed){
            float extension=135/layout.metresPerPixel;
            Vector2 p=layout.Pixel(proposed);
            p=Vector2.Max(layout.northWest-Vector2.one*extension,
                    Vector2.Min(layout.southEast+Vector2.one*extension,p));
            var point=layout.World(p);point.y=Mathf.Clamp(proposed.y,-18,AirCeiling);return point;
        }
        float AirCeiling=>Mathf.Max(158,basesByTeam[0].point.y+147,basesByTeam[1].point.y+147);
        bool Alongside(out Vector3 at,out float heading){
            at=default;heading=0;
            var peer=Flying(PlayerTeam^1);
            if(peer==null||!peer.GuidedAir||!peer.Platform||peer.velocity.sqrMagnitude>.16f)return false;
            heading=peer.Yaw;
            Physics.SyncTransforms();
            for(int n=0;n<2;n++){
                // Guard and full envelope spans are at most 11.06 m.
                // Keep a margin between them and a walkable landing lane.
                var spot=peer.At+peer.Starboard*(n==0?-11.48f:11.48f);
                if(layout.Contains(spot)||(AirLimits(spot)-spot).sqrMagnitude>.12f||
                    ValleyAirRim.Altitude(spot,AirCeiling,24)>spot.y+.01f||
                    ValleyAirRim.Blocked(spot,peer.Level,peer.root))continue;
                at=spot;return true;
            }
            return false;
        }
        bool AirStart(int team,out Vector3 at,out float heading){
            if(pairLaunch&&team==PlayerTeam&&PairReady)return Alongside(out at,out heading);
            var hq=basesByTeam[team].point;
            Vector3 bearing=Vector3.ProjectOnPlane(hq-AirCentre,Vector3.up).normalized;
            if(bearing.sqrMagnitude<.5f)bearing=team%2==0?-layout.North:layout.North;
            for(int i=0;i<19;i++){
                var ray=Quaternion.Euler(0,(i%2==0?1:-1)*((i+1)/2)*9,0)*bearing;
                var p=layout.Pixel(AirCentre+ray)-(layout.northWest+layout.southEast)*.5f;
                var half=(layout.southEast-layout.northWest)*.5f;
                float distance=Mathf.Min(half.x/Mathf.Max(.00001f,Mathf.Abs(p.x)),
                    half.y/Mathf.Max(.00001f,Mathf.Abs(p.y)));
                at=AirCentre+ray*(distance+34);
                at.y=hq.y+(ValleyBlock.Active?66:56);
                at.y=ValleyAirRim.Altitude(at,AirCeiling,31);
                heading=Quaternion.LookRotation(-ray).eulerAngles.y;
                if(at.y>AirCeiling-5||ValleyAirRim.Blocked(at,Quaternion.Euler(0,heading,0)))continue;
                bool busy=false;
                foreach(var other in ships)if((other.At-at).sqrMagnitude<42*42){busy=true;break;}
                if(!busy)return true;
            }
            at=default;heading=0;return false;
        }
        Airship LaunchAirship(int index,bool rabbit){
            int team=members[index].team;
            if(Flying(team)!=null||!OfferFlight(index,true)||!AirStart(team,out var p,out var yaw)||!ValleyAirKit.Load())return null;
            crew??=new AirRider[members.Length];
            var ship=new Airship(this,team,index,rabbit,p,yaw);
            ships.Add(ship);ship.Prepare();
            if(BattleRules.Developer)Debug.Log($"AIR LAUNCH team={team} {ship.Code} buyer={index} cost={Rules.AirPrice} at={p} outside={!layout.Contains(p)} heading={yaw:F1}");
            return ship;
        }
        internal sealed partial class Airship
        {
            internal const int Capacity=10;
            internal int reserved=-1;
            internal int pilot=-1;
            internal float Yaw=>root.eulerAngles.y;
            internal bool Platform=>!gone&&!dropping&&lift>field.Rules.airLiftThreshold;
            internal int Occupants{
                get{
                    int n=0;
                    if(field.crew!=null)foreach(var r in field.crew)if(r!=null&&r.index!=pilot&&
                        (r.ship==this||r.seeking==this))n++;
                    return n;
                }
            }
            internal bool DeckSpace(int index)=>Platform&&Occupants+(reserved>=0&&reserved!=index?1:0)<Capacity;
            internal static Vector3 Berth(int slot)=>new((slot%2==0?1:-1)*2.12f,0,
                (slot%4<2?1:-1)*(slot<4?2:slot<8?3.75f:5.2f));
            internal bool Ready(Vector3 here,int index,float space=.82f){
                foreach(var m in field.crew){
                    if(m==null||m.index==index||m.ship!=this&&m.seeking!=this)continue;
                    Vector3 where=m.seeking==this?m.landing:m.local;
                    if((where-here).sqrMagnitude<space*space)return false;
                }
                return true;
            }
            internal bool Reserve(int index,out int berth){
                berth=-1;
                if(!DeckSpace(index))return false;
                for(int n=0;n<12;n++){
                    int k=(n+index*5)%12;
                    Vector3 pad=Berth(k);
                    if(!Ready(pad,index))continue;
                    bool assigned=false;
                    foreach(var pos in field.crew)if(pos!=null&&pos.ship==this&&pos.station==k){assigned=true;break;}
                    if(assigned)continue;
                    Vector3 p=Point(pad);
                    if(Physics.CheckCapsule(p+Vector3.up*.32f,p+Vector3.up*1.34f,.254f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    berth=k;return true;
                }
                return false;
            }
        }
        bool Board(Airship ship,int index,bool helm){
            if(Rider(index)!=null||!ship.Platform)return false;
            int berth=-1;
            if(helm){if(ship.pilot>=0)return false;ship.pilot=index;}
            else if(!ship.Reserve(index,out berth))return false;
            var rider=new AirRider(ship,index,berth,helm);
            crew[index]=rider;
            if(index==ship.reserved)ship.reserved=-1;
            return true;
        }
        internal bool DispatchAir(int k,ValleyCharacterDemo unit,int origin){
            if(!OfferFlight(k,false)||!unit)return false;
            var member=members[k];
            var ship=Flying(member.team);
            bool buy=ship==null;
            if(buy){
                if(unit.wallet.balance<Rules.AirPrice||!OfferFlight(k,true)||
                    member.team==PlayerTeam&&!SoloMission&&(!firstSpawn&&State!=BattlePhase.Countdown||ticket==AirTicket.Buy)||
                    nextAirLaunch.TryGetValue(member.team,out float when)&&roundTime<when)return false;
                ship=LaunchAirship(k,unit.Rabbit);
                if(ship==null){nextAirLaunch[member.team]=roundTime+4;return false;}
            }else if(!ship.WantsCrew(k))return false;
            if(!Board(ship,k,buy)){if(buy)RetireShip(ship);return false;}
            if(buy)unit.wallet.Spend(Rules.AirPrice);
            var r=Rider(k);
            unit.originBase=origin;
            unit.JoinAir(r);
            member.lastPosition=r.World;
            if(member.deployments==1)member.openingPosition=r.World;
            if(BattleRules.Developer)Debug.Log($"AIR CREW k={k} {ship.Code} pilot={buy} pad={r.station} wallet={unit.wallet.balance} passengers={ship.Occupants}");
            return true;
        }
        void LeaveAir(int k){
            var r=Rider(k);if(r==null)return;
            if(r.ship!=null&&r.ship.pilot==k)r.ship.pilot=-1;
            if(k==0)player.LeaveAir();
            else if(Actor(k))Actor(k).LeaveAir();
            crew[k]=null;
        }
        void RetireShip(Airship s,bool destroyed=false){
            if(s.gone)return;
            s.gone=true;ships.Remove(s);
            if(destroyed)airRebuild[s.team]=roundTime+Rules.airReplacementSeconds;
            s.Cease();s.ReleaseGeometry();
        }
        void ClearAir(){
            CancelFlight();
            if(crew!=null)for(int i=0;i<crew.Length;i++)LeaveAir(i);
            for(int i=ships.Count-1;i>=0;i--)RetireShip(ships[i]);
            crew=null;nextAirLaunch.Clear();airRebuild.Clear();ClearSky();
        }
    }
}
