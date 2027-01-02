using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;
namespace ValleyCamcorder {
    public sealed partial class ValleyTape {
        static readonly string[] matchPages={"FIELD","RULES","FLEET","VIDEO","CLOCK"};
        static readonly string[] skyLabels={"RANDOM","FAIR","CLOUDS","SUNSET"};
        int matchPage;
        internal static string MatchMapName=>ValleyBlock.Citadel?"GYEJOK":ValleyBlock.Active?"UPPER":"LOWER";
        static int nextPage=-1;
        static string restartBase,restartKit;
        static HouseKit restartVehicle;
        static FieldRole restartRole;
        void LoadMatch(){
            if(!carryingMenu&&!reviewOptions&&nextPage<0){
                var saved=PlayerPrefs.GetString("Zuly.Battle","");
                if(!string.IsNullOrEmpty(saved)){
                    try{
                        var rule=new BattleRules();JsonUtility.FromJsonOverwrite(saved,rule);
                        if(System.Enum.IsDefined(typeof(BattleKind),rule.mode)){rule.MigrateDuration();rule.Normalize();BattleRules.Selection=rule;}
                    }catch(System.ArgumentException e){Debug.LogWarning("Battle settings reset "+e.Message);}
                }
            }
            BattleRules.Selection.RefreshBalance();
            int level=carryingMenu?BattleRules.Selection.difficulty:reviewOptions?1:PlayerPrefs.GetInt("Zuly.NPC",BattleRules.Selection.difficulty);
            if(BattleRules.Audit&&int.TryParse(BattleRules.Param("--match-level"),out int testLevel))level=testLevel;
            SetLevel(level,false);
            if(nextPage>=0){int command=nextPage;nextPage=-1;StartCoroutine(ContinueBattle(command));}
        }
        void SaveMatch(){
            if(reviewOptions)return;
            PlayerPrefs.SetString("Zuly.Battle",JsonUtility.ToJson(BattleRules.Selection));
            PlayerPrefs.SetInt("Zuly.NPC",difficulty);
            PlayerPrefs.Save();
        }
        void SetLevel(int value,bool save=true){
            difficulty=Mathf.Clamp(value,0,2);
            BattleRules.Selection.difficulty=difficulty;
            if(player)player.opponentTempo=difficulty==0?.65f:difficulty==2?1.48f:1;
            if(player&&player.StrategicView&&player.StrategicView.Managed)player.StrategicView.Rules.difficulty=difficulty;
            if(save)SaveMatch();
        }
        IEnumerator ContinueBattle(int command){
            yield return null;
            if(command==0||command==1||command==2){
                player.StartValley(fullScreen);
                // RESTART repeats the initial choice through the normal selection,
                // affordability, clearance and countdown path. REMATCH reopens the
                // deployment map with no committed role, team or transport.
                var field=player.StrategicView;
                if(command==0&&field&&field.Managed&&field.Active&&!string.IsNullOrEmpty(restartBase)){
                    field.PickRole(restartRole);
                    if(!field.SelectDeployment(restartBase,restartKit,restartVehicle))
                        Debug.Log("MATCH restart requires a fresh deployment choice");
                }
                restartBase=restartKit=null;restartVehicle=null;
            }
            else Open(command==3?Page.Match:command==4?Page.Battle:Page.Title);
        }
        internal void Replay(int command){
            if(nextPage>=0)return;
            var field=player.StrategicView;
            if(command==0&&field&&field.Managed){
                restartBase=field.StartHome??field.Home;
                restartKit=field.StartKit;restartVehicle=field.StartVehicle;
                restartRole=field.StartRole;
            }
            if(command==2)ValleyBlock.Next();
            nextPage=command;
            SaveMatch();
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            Time.timeScale=1;AudioListener.pause=false;
            if(command==5&&HomeScene){
                nextPage=-1;
                SceneManager.LoadSceneAsync(0,LoadSceneMode.Single);
                return;
            }
            var scene=SceneManager.GetActiveScene();
            if(scene.buildIndex>=0)SceneManager.LoadSceneAsync(scene.buildIndex,LoadSceneMode.Single);
            else SceneManager.LoadSceneAsync(scene.name,LoadSceneMode.Single);
        }
        BattleRules SelectMatchMode(BattleKind kind){
            var rules=BattleRules.Selection=BattleRules.MenuPreset(kind);
            rules.difficulty=difficulty;
            matchPage=0;
            return rules;
        }
        void MatchMenu(){
            var r=BattleRules.Selection;
            NumberEvents();
            Fill(new Rect(25,148,315,476),ValleyOsd.Shade);
            for(int k=0;k<= (int)BattleKind.Sandbox;k++){
                var kind=(BattleKind)k;
                if(Choice(new Rect(29,152+k*31,306,29),BattleRules.Title(kind),kind==r.mode,true,22)&&kind!=r.mode){
                    r=SelectMatchMode(kind);
                }
            }
            for(int k=0;k<matchPages.Length;k++)
                if(Choice(new Rect(356+116*k,146,110,40),matchPages[k],matchPage==k,true,21))matchPage=k;
            int row=0;
            int Step(string caption,string value,bool enabled=true){
                float y=194+row++*47;
                Fill(new Rect(357,y,574,43),ValleyOsd.Menu);
                Caption(new Rect(359,y,282,43),caption,20,enabled?paper:mint);
                if(value!=null)Caption(new Rect(699,y,180,43),value,22,enabled?cursor:mint);
                bool left=Choice(new Rect(650,y,45,43),"<",false,enabled);
                bool right=Choice(new Rect(880,y,45,43),">",false,enabled);
                if(matchPage==4&&(left||right))r.customClocks=true;
                return left?-1:right?1:0;
            }
            bool Flip(string label,bool value,bool enabled=true)=>Step(label,value?"ON":"OFF",enabled)==0?value:!value;
            int Number(string caption,int value,int step,int min,int max,bool enabled=true,string suffix="",string display=null){
                var field=new Rect(699,194+row*47,178,43);
                int change=Step(caption,null,enabled);
                int entered=RuleNumber(field,caption,value,min,max,display??(value+suffix),enabled);
                if(matchPage==4&&entered!=value)r.customClocks=true;
                return Mathf.Clamp(entered+step*change,min,max);
            }
            switch(matchPage){
                case 0:
                    bool mixed=r.Individual||r.mode==BattleKind.Tag;
                    if(r.Individual)Step("PARTICIPANTS",(r.Players+1).ToString(),false);
                    else r.teams=Number("FACTIONS",r.teams,1,r.mode==BattleKind.MultiFaction?3:2,r.mode==BattleKind.MultiFaction?8:2,r.mode==BattleKind.MultiFaction);
                    // These modes store pair counts but have no equal factions.
                    if(mixed)r.npcs=Number("NPC TOTAL",r.Players,r.teams,r.teams,ValleyPlayer.PatrolCapacity)/r.teams;
                    else r.npcs=Number(r.LocalSeat?"TEAM SIZE":"NPC PER FACTION",r.npcs,1,r.mode==BattleKind.Sandbox?0:1,ValleyPlayer.PatrolCapacity/r.teams);
                    int dir=Step("NPC LEVEL",levels[difficulty]);
                    if(dir!=0)SetLevel((difficulty+dir+3)%3);
                    int shift=Step("DEPLOYMENT",r.playerTeam<0?"CHOOSE":r.playerTeam==0?"SW":r.playerTeam==1?"NE":"T"+(r.playerTeam+1),!r.Individual);
                    r.playerTeam=Mathf.Clamp(r.playerTeam+shift,-1,r.teams-1);
                    r.minutes=Number("TIME LIMIT",r.minutes,1,0,180,true," MIN");
                    r.tickets=Number("INITIAL TICKETS",r.tickets,10,10,5000,r.Tickets);
                    r.target=Number("SCORE LIMIT",r.target,1,1,999,!r.Tickets&&r.mode is not (BattleKind.Sandbox or BattleKind.Tag or BattleKind.LastStanding or BattleKind.Territory or BattleKind.Escort));
                    r.respawn=Number("REDEPLOY DELAY",(int)r.respawn,1,0,60,true," S");
                    r.balance=Flip("TEAM BALANCE",r.balance,!r.Individual&&r.mode!=BattleKind.Tag);
                    break;
                case 1:
                    r.friendlyFire=Flip("FRIENDLY FIRE",r.friendlyFire,!r.Individual&&r.mode!=BattleKind.Tag);
                    r.overtime=Flip("OVERTIME",r.overtime,r.mode is not (BattleKind.Sandbox or BattleKind.Tag));
                    r.unlimitedRespawn=Flip("INFINITE RESPAWN",r.unlimitedRespawn,r.mode!=BattleKind.LastStanding);
                    r.unlimitedAmmo=Flip("INFINITE AMMO",r.unlimitedAmmo);
                    r.noBleed=Flip("STOP TICKET DRAIN",r.noBleed,r.Tickets&&!r.Front);
                    if(r.mode==BattleKind.LastStanding||r.mode==BattleKind.Tag){
                        r.shrink=Flip("SHRINK AREA",r.shrink);
                        r.individual=Flip("SOLO",r.individual,r.mode==BattleKind.LastStanding);
                        r.lives=Number("LIVES",r.lives,1,1,9,r.mode==BattleKind.LastStanding);
                    }else if(r.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt){
                        r.carrierFire=Flip("CARRIER WEAPONS",r.carrierFire);
                        r.carrierRide=Flip("CARRIER TRANSPORT",r.carrierRide);
                        r.carrierPing=Flip("TRACK CARRIER",r.carrierPing);
                        var back=Number("RETURN TIME",(int)r.flagReturn,5,5,180,true," S");
                        if(back!=(int)r.flagReturn){r.flagReturn=back;r.customReturn=true;}
                    }else if(r.mode==BattleKind.Territory){
                        r.gridSize=Number("TILE SIZE",(int)r.gridSize,2,20,100,true," M");
                        r.share=Number("CONTROL TARGET",Mathf.RoundToInt(r.share*100),1,20,100,true," %")*.01f;
                        r.hold=Number("HOLD TIME",(int)r.hold,5,5,180,true," S");
                    }else{
                        r.capture=Number("CAPTURE TIME",(int)r.capture,1,1,120,r.Posts," S");
                        r.neutral=Number("NEUTRALIZE TIME",(int)r.neutral,1,1,120,r.Posts," S");
                        r.spawnContested=Flip("CONTESTED SPAWN",r.spawnContested,r.Posts);
                        if(r.Front)r.sectorTickets=Number("SECTOR BONUS",r.sectorTickets,10,0,240);
                    }
                    break;
                case 2:
                    r.allowVehicles=Flip("ALLOW TRANSPORT",r.allowVehicles);
                    r.vehicleShare=Number("MOTOR POOL",Mathf.RoundToInt(r.vehicleShare*100),5,0,100,r.allowVehicles," %")*.01f;
                    if(ValleyBlock.TrackOnly)Step("HOUSE ARMOR","TRACKS ONLY",false);
                    else r.bikeShare=Number("BICYCLE POOL",Mathf.RoundToInt(r.bikeShare*100),5,0,100,r.allowVehicles," %")*.01f;
                    if(!ValleyBlock.TrackOnly&&r.mode==BattleKind.VehicleWarfare){
                        r.scoutShare=Number("SCOUT / MOTOR",Mathf.RoundToInt(100*r.scoutShare),5,0,100,r.allowVehicles&&r.HasVehicles," %")*.01f;
                        r.trackShare=Number("TRACKED / ARMOR",Mathf.RoundToInt(100*r.trackShare),5,0,100,r.allowVehicles&&r.HasVehicles&&r.scoutShare<1," %")*.01f;
                    }
                    r.vehicleCooldown=Number("REPLACEMENT",(int)r.vehicleCooldown,5,0,300,r.allowVehicles," S");
                    int funds=Number("OPENING CREDIT",r.OpeningFunds,50,0,10000,r.allowVehicles,display:(r.openingCredit<0?"STD ":"")+r.OpeningFunds);
                    if(funds!=r.OpeningFunds)r.SetOpeningFunds(funds);
                    // These shortcuts change starting credit for both factions.
                    // Deployment still requires a legal pad and available stock.
                    float presetY=194+row++*47;
                    void Funds(int column,string label,int amount,bool enabled){
                        if(Choice(new Rect(357+116*column,presetY,111,43),label+" "+amount,
                            r.OpeningFunds==amount,enabled&&amount>=0&&amount<=10000,16))
                            r.SetOpeningFunds(amount);
                    }
                    Funds(0,"STD",r.DefaultCredit,r.allowVehicles);
                    if(!ValleyBlock.TrackOnly)Funds(1,"BIKE",r.BasePrice(1),r.HasBikes);
                    if(!ValleyBlock.TrackOnly)Funds(2,"SCOUT",r.BasePrice(3),r.HasVehicles);
                    // In this theatre the one motor shortcut must fund the
                    // actual equipped tracks and turret, even without the HQ grant.
                    if(ValleyBlock.TrackOnly)Funds(1,"TRACK",r.MotorPrice(ValleyStrategicView.ArmorProfile),r.HasVehicles);
                    else Funds(3,"ARMOR",r.BasePrice(2),r.HasVehicles);
                    Funds(ValleyBlock.TrackOnly?2:4,"AIR",r.AirPrice,r.HasVehicles&&!r.Individual);
                    r.penalties=Flip(r.mode==BattleKind.FreeForAll?"SELF PENALTY":"TEAM PENALTIES",r.penalties,
                        r.mode is BattleKind.TeamDeathmatch or BattleKind.FreeForAll);
                    break;
                case 4:
                    bool timed=r.mode is not (BattleKind.Sandbox or BattleKind.Tag);
                    bool attack=r.Front||r.mode==BattleKind.Escort;
                    bool carry=r.mode is BattleKind.CaptureTheFlag or BattleKind.TreasureHunt;
                    r.overtimeLimit=Number("MAX OVERTIME",(int)r.overtimeLimit,5,5,900,timed&&r.overtime," S");
                    r.suddenDeath=Flip("SUDDEN DEATH",r.suddenDeath,timed&&r.overtime&&!attack);
                    r.overtimeSpawn=Flip("OT REDEPLOY",r.overtimeSpawn,timed&&r.overtime&&!attack&&!r.unlimitedRespawn&&r.mode!=BattleKind.LastStanding);
                    if(attack){
                        r.sectorSeconds=Number("SECTOR TIME",(int)r.sectorSeconds,15,0,1800,true," S");
                        r.grace=Number("LEAVE GRACE",(int)r.grace,1,0,60,r.overtime," S");
                    }
                    if(r.Posts||r.mode==BattleKind.Territory)r.restoreAfter=Number("IDLE RECOVERY",(int)r.restoreAfter,5,0,300,true," S");
                    if(r.mode==BattleKind.Siege)r.hold=Number("FINAL HOLD",(int)r.hold,5,5,180,true," S");
                    if(r.mode==BattleKind.Escort)r.sectorBackoff=Number("CART RETURN",(int)r.sectorBackoff,1,0,120,true," S");
                    if(carry)r.carrierSpeed=Number("CARRIER PACE",Mathf.RoundToInt(100*r.carrierSpeed),1,35,125,true," %")*.01f;
                    if(r.mode==BattleKind.Territory){
                        r.isolatedSeconds=Number("ISOLATION",(int)r.isolatedSeconds,5,5,300,true," S");
                        r.capture=Number("CAPTURE TIME",(int)r.capture,1,1,120,true," S");
                        r.neutral=Number("NEUTRALIZE TIME",(int)r.neutral,1,1,120,true," S");
                        r.spawnContested=Flip("CONTESTED SPAWN",r.spawnContested);
                    }
                    break;
                default:
                    r.weather=Mathf.Clamp(r.weather+Step("WEATHER",skyLabels[Mathf.Clamp(r.weather+1,0,3)]),-1,2);
                    r.hour=Number("START TIME",r.hour,1,-1,23,display:r.hour<0?"MAP TIME":r.hour.ToString("00")+" : 00");

                    r.cinema=Flip("ENDING CAMERA",r.cinema);
                    r.movieSeconds=Number("LIFT DURATION",(int)r.movieSeconds,1,4,24,r.cinema," S");
                    r.certificates=Flip("SPECIAL AWARDS",r.certificates);
                    break;
            }
            r.Normalize();
            if(Choice(new Rect(30,647,208,50),"DEFAULTS")){
                BattleRules.Selection=BattleRules.MenuPreset(r.mode);BattleRules.Selection.difficulty=difficulty;
            }
            NumberPrompt(r);
        }
    }
}
