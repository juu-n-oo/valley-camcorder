using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        [Min(0)] public int pointsPerKill=100;
        internal sealed class Wallet{
            internal int balance=350;
            internal float nextDuffel,nextAid;
            internal int healed,healingAwards;
            internal int kills,neutral,captures,supplies,spent,drops;
            internal void Spend(int price){balance-=price;spent+=price;}
        }
        internal readonly Wallet account=new(){balance=0};
        readonly Wallet[] soldiers=new Wallet[PatrolCapacity];
        internal int CombatScore=>account.balance;
        internal void BeginAccounts(){
            System.Array.Clear(soldiers,0,soldiers.Length);
            account.balance=350;
            account.nextDuffel=account.nextAid=0;
            account.healed=account.healingAwards=0;
            scoreMark=account.drops=account.kills=account.neutral=account.captures=account.supplies=account.spent=0;
            Resupply?.ClearField();
        }
        // A rider must earn several credits before buying a vehicle.
        // Scripted legacy equipment checks retain their original opening budget.
        static readonly bool LegacyStore=BattleRules.Has("--index-review")&&!BattleRules.Audit;
        static BattleRules Costs=>BattleRules.Balance;
        internal static int BicyclePrice=>LegacyStore?60:Costs.cyclePrice;
        internal static int Price(HouseKit k)=>LegacyStore?
            (k.scout>0?160+(k.scout-2)*10:205+k.hull*10+(k.main==0?35:k.main==1?25:0)+(k.tracks?45:0)):
            k.scout>0?Costs.scoutPrice+k.scout*Costs.scoutTrim+(k.flameScout?Costs.scoutBurner:0):
            Costs.armorPrice+k.hull*Costs.hullTrim+(k.main==0?Costs.cannonUpgrade:k.main==1?Costs.rocketUpgrade:Costs.burnerUpgrade)+(k.tracks?Costs.trackUpgrade:0);
        internal void ReportWallets(){
            for(int i=0;i<soldiers.Length;i++){
                var w=soldiers[i];
                if(w==null)continue;
                string team=StrategicView.HomeRabbit!=(i%2==1)?"R":"B";
                Debug.Log($"ECON {team} {i} {w.balance} {w.spent} {w.kills} {w.neutral} {w.captures} {w.supplies} {w.drops}");
            }
        }
        internal enum Credit{Kill,Neutral,Capture,Supply,Heal}
        internal string rewardText;
        internal float rewardUntil;
        internal void Award(Wallet wallet,bool rabbit,Credit reason){
            if(wallet==null||StrategicView&&StrategicView.Managed&&(reason==Credit.Kill||!StrategicView.MatchLive))return;
            int points;
            switch(reason){
                case Credit.Kill:wallet.kills++;points=pointsPerKill;break;
                case Credit.Neutral:wallet.neutral++;points=40;break;
                case Credit.Capture:wallet.captures++;points=65;break;
                case Credit.Heal:wallet.healingAwards++;points=10;break;
                default:wallet.supplies++;points=20;break;
            }
            if(Teams&&StrategicView.Managed){
                if(reason==Credit.Supply)points=StrategicView.Rules.supplyPoints;
                if(reason==Credit.Heal)points=StrategicView.Rules.medicalPoints;
                int key=wallet==account?0:System.Array.IndexOf(soldiers,wallet)+1;
                if(wallet==account||key>0)StrategicView.SupplyAward(key,points,reason==Credit.Supply);
            }
            else if(Teams&&(wallet!=account||!StrategicView.Solo)){
                int gap=StrategicView.ScoreGap(rabbit);
                foreach(var entry in combatIssued){
                    var car=entry.vehicle;
                    if(!car||car.Hull<=25||car.Flooded)continue;
                    var driver=car.Scout?car.places[0].actor:car.npc;
                    if(!driver&&!car.Human)continue;
                    bool team=driver?driver.Rabbit:StrategicView.HomeRabbit;
                    gap+=team==rabbit?-1:1;
                }
                points=Mathf.RoundToInt(points*Mathf.Clamp(1+.08f*gap,.7f,1.45f));
            }
            wallet.balance+=points;
            if(wallet==account){
                rewardText=reason.ToString().ToUpperInvariant()+"  +"+points;
                rewardUntil=Time.time+2.25f;
            }
        }
        internal void NpcKill(ValleyCharacterDemo shooter,ValleyCharacterDemo target,int before){
            if(shooter&&target&&before>target.Health)StrategicView?.Contact(shooter,target,before-target.Health);
            if(shooter&&target&&before>0&&target.Health<=0&&target.Rabbit!=shooter.Rabbit)
                Award(shooter.wallet,shooter.Rabbit,Credit.Kill);
        }
        internal int ImpactLevel {get; private set;}
        internal float ImpactUntil,KillUntil,armorUntil;
        internal int armorImpact;
        internal void ArmorContact(ValleyHouseArmor vehicle,int severity){
            if(!vehicle||vehicle==Car)return;
            if(Time.unscaledTime<armorUntil&&severity<armorImpact)return;
            armorImpact=severity;
            armorUntil=Time.unscaledTime+(severity==3?.58f:.29f);
        }
        internal void ProjectileContact(ValleyCharacterDemo actor,Vector3 point,Vector3 direction,float power,Collider direct,bool fromPlayer,ValleyCharacterDemo shooter=null,int weapon=0,float travelled=0,ValleyToyCar projectile=null){
            int before=actor.Health;
            actor.ToyContact(point,direction,power,direct,weapon);
            if(shooter)shooter.ReviewDistanceHit(actor,before,actor.Health,weapon,travelled,projectile);
            if(fromPlayer)RecordHit(actor,before);else NpcKill(shooter,actor,before);
        }
        internal void RecordHit(ValleyCharacterDemo actor,int before){
            if(!actor||before<=0||actor.Health>=before)return;
            StrategicView?.Contact(null,actor,before-actor.Health);
            int level=actor.Health<=0?3:before-actor.Health>=25||actor.Health<=30?2:1;
            float now=Time.unscaledTime;
            if(level==3){
                if(!Allied(actor))Award(account,StrategicView&&StrategicView.HomeRabbit,Credit.Kill);
                KillUntil=now+1.45f;
            }
            if(now<ImpactUntil&&level<ImpactLevel)return;
            ImpactLevel=level;
            ImpactUntil=now+(level==3?.4f:level==2?.26f:.17f);
        }
    }

    internal static class TapeOsd
    {
        internal static readonly string[] Korean={"BatangChe","바탕체","DotumChe","돋움체","GulimChe","Gulim","Malgun Gothic","Noto Sans CJK KR","Apple SD Gothic Neo"};
        static Font latin,hangul,official;
        // The camera face has its own metrics. Unity fills missing punctuation from Tape.
        internal static Font CameraFace=>official?official:official=Resources.Load<Font>("ValleyTape/ZULY00OSD-Regular");
        static GUIStyle run;
        internal static void Jitter(){
            float t=Mathf.Floor(Time.unscaledTime*30);
            float strength=Mathf.PerlinNoise(Mathf.Floor(t/4)*.73f,.7f)>.69f?3.5f:.75f;
            var shift=new Vector3(Mathf.Round(strength*Mathf.Sin(t*2.73f)),Mathf.Round(strength*.52f*Mathf.Cos(t*1.4f)),0);
            GUI.matrix=Matrix4x4.Translate(shift)*GUI.matrix;
        }
        internal static void Dropouts(){
            if(Event.current.type!=EventType.Repaint)return;
            float tick=Mathf.Floor(Time.unscaledTime*30);
            if(Mathf.PerlinNoise(Mathf.Floor(tick/4)*.73f,.7f)<=.69f)return;
            var prior=GUI.color;
            for(int i=0;i<3;i++){
                float y=Mathf.Repeat(tick*.073f+i*.331f,1)*Screen.height;
                for(int j=0;j<10;j++){
                    GUI.color=new Color(1,1,1,.14f+.12f*Mathf.Sin(tick+j*3));
                    GUI.DrawTexture(new Rect(j*Screen.width*.1f,y+(j%3),Screen.width*.1f,1+i%2),Texture2D.whiteTexture);
                }
            }
            GUI.color=prior;
        }
        static bool IsHangul(char c)=>c>=0x3130&&c<=0x318F||c>=0xAC00&&c<=0xD7A3;
        internal static void Print(Rect rect,string value,GUIStyle style){
            if(string.IsNullOrEmpty(value))return;
            if(official&&style.font==official){GUI.Label(rect,value,style);return;}
            bool mixed=false;
            foreach(char c in value)if(IsHangul(c)){mixed=true;break;}
            latin??=Resources.Load<Font>("ValleyTape/Tape");
            if(!mixed){
                var previous=style.font;
                style.font=latin;
                GUI.Label(rect,value,style);
                style.font=previous;return;
            }
            if(Event.current.type!=EventType.Repaint)return;
            if(!hangul)hangul=Font.CreateDynamicFontFromOSFont(Korean,16);
            if(hangul.material.mainTexture)
                hangul.material.mainTexture.filterMode=Screen.height<900?FilterMode.Bilinear:FilterMode.Point;
            run??=new GUIStyle{alignment=TextAnchor.MiddleCenter,wordWrap=false};
            run.normal.textColor=style.normal.textColor;
            var lines=value.Split('\n');
            float size=Mathf.Min(style.fontSize,rect.height/lines.Length);
            foreach(var row in lines){
                float units=0;
                foreach(char c in row)units+=IsHangul(c)?1:.61f;
                if(units>0)size=Mathf.Min(size,rect.width/units);
            }
            if(size<1)return;
            var saved=GUI.matrix;
            var origin=rect.center;
            GUIUtility.ScaleAroundPivot(Vector2.one*(size/16),origin);
            float y=origin.y-lines.Length*9;
            foreach(var row in lines){
                float width=0;
                foreach(char c in row)width+=IsHangul(c)?16:9.76f;
                float x=origin.x-width/2;
                foreach(char c in row){
                    bool ko=IsHangul(c);
                    float w=ko?16:9.76f;
                    run.font=ko?hangul:latin;run.fontSize=ko?16:14;
                    if(c!=' ')GUI.Label(new Rect(Mathf.Round(x)-2,y,w+4,18),c.ToString(),run);
                    x+=w;
                }
                y+=18;
            }
            GUI.matrix=saved;
        }
    }

    public sealed partial class ValleyTape
    {
        Texture2D scenes;
        float nextFault,trackingEnd;
        int phase;
        readonly System.Random playback=new();
        internal void TapeFault(){
            trackingEnd=Time.unscaledTime+.42f+(float)playback.NextDouble()*.57f;
            phase=playback.Next(256);
        }
        void Tracking(Rect frame){
            if(Event.current.type!=EventType.Repaint)return;
            float t=Time.unscaledTime;
            if(t>nextFault){
                nextFault=t+3+(float)playback.NextDouble()*4;
                if(playback.NextDouble()<.56)TapeFault();
            }
            if(t>=trackingEnd)return;
            if(!scenes)scenes=Resources.Load<Texture2D>("ValleyTape/Tracking");
            if(!scenes)return;
            int tick=(int)(t*12);
            var old=GUI.color;
            for(int row=0;row<10;row++){
                int seed=phase+row*23+tick/3;
                int count=seed%4==0?5:1;
                for(int col=0;col<count;col++){
                    int cell=((seed+col*7)%3)*4+(tick+row+col)%4;
                    float w=1f/count,u=col*w;
                    float y=(seed%3==0?(row+3)%10:row)*.1f;
                    GUI.color=new Color(1,1,1,.71f+(seed%4)*.07f);
                    GUI.DrawTextureWithTexCoords(new Rect(frame.x+u*frame.width,frame.y+row*.1f*frame.height,
                        frame.width*w+1,frame.height*.1f+1),scenes,
                        new Rect((cell%4+u)/4,(2-cell/4+.9f-y)/3,w/4,.1f/3));
                }
            }
            GUI.color=old;
        }

        void ArmorOverlay(Rect frame){
            VehicleBanner(frame);
            if(player.armorUntil<=Time.unscaledTime)return;
            var center=player.Car?new Vector2(Screen.width*.5f,Screen.height*.5f):frame.center;
            var color=player.armorImpact==3?new Color(1,.22f,.1f):player.armorImpact==2?new Color(1,.72f,.06f):new Color(.25f,.92f,1);
            int s=Mathf.Max(1,Mathf.RoundToInt(frame.height/575));
            for(int pass=0;pass<2;pass++){
                float b=pass==0?s:0;
                var ink=pass==0?Color.black:color;
                for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                    float x=center.x+i*12*s,y=center.y+j*9*s;
                    Fill(new Rect(x-(i>0?6:1)*s-b,y-s-b,7*s+2*b,2*s+2*b),ink);
                    Fill(new Rect(x-s-b,y-(j>0?5:1)*s-b,2*s+2*b,6*s+2*b),ink);
                }
                for(int i=0;i<player.armorImpact;i++)Fill(new Rect(center.x+(i*4-player.armorImpact*2)*s-b,center.y+12*s-b,3*s+2*b,2*s+2*b),ink);
            }
        }

        void HitOverlay(Rect frame,Vector2 center){
            float now=Time.unscaledTime;
            if(player.ImpactUntil>now){
                int level=player.ImpactLevel;
                float scale=Mathf.Max(1,Mathf.Round(frame.height/600));
                int length=level==1?6:level==2?12:15;
                float width=scale*(level==1?2:4);
                Color ink=level==3?new Color32(255,40,34,255):Color.white;
                for(int pass=0;pass<2;pass++)
                    for(int i=0;i<4;i++)
                        for(int j=0;j<length;j++){
                            float d=(6+j)*scale;
                            float w=width+(pass==0?scale*2:0);
                            Fill(new Rect(Mathf.Round(center.x+(i%2==0?-d:d)-w/2),
                                Mathf.Round(center.y+(i<2?-d:d)-w/2),w,w),pass==0?Color.black:ink);
                        }
            }
            if(player.KillUntil>now){
                float h=Mathf.Clamp(frame.height*.059f,32,68);
                var box=new Rect(frame.center.x-h*1.9f,frame.yMax-frame.height*.22f,h*3.8f,h);
                Fill(box,new Color32(0,0,170,255));
                boundaryText.fontSize=Mathf.RoundToInt(h*.58f);
                boundaryText.normal.textColor=Color.white;
                int size=boundaryText.fontSize;
                boundaryText.fontSize=Mathf.Min(size,Mathf.FloorToInt(box.width/6.4f));
                TapeOsd.Print(box,"ENEMY DOWN",boundaryText);
                boundaryText.fontSize=size;
            }
        }
    }
}
