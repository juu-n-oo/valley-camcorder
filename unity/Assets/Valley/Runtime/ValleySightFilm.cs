using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    // Installed only by --house-review --gunnery-review --reticle-review.
    // Capture the presented screen, including IMGUI and any overlapping HUD.
    internal sealed class ValleySightFilm
    {
        internal bool reference,rocket,flame,limit;
        internal Rect frame,card,core,caption;
        internal int metres,ticks,labels,arcs,edge,drawFrame=-1,captionFrame=-1;
        internal Vector3 predicted,expected,actual;
        internal int expectedDistance;
        internal float span,lastContrast,lastArea,flight,age,elapsed;
        internal int frames;
        int firstFrame;
        float firedAt;
        internal bool pending,contact;
        internal void Begin(Rect viewport,Rect panel,Vector3 endpoint,int range,bool rk,bool jet,bool blocked){
            frame=viewport;card=panel;predicted=endpoint;metres=range;
            rocket=rk;flame=jet;limit=blocked;core=default;edge=0;
            drawFrame=Time.frameCount;ticks=labels=arcs=0;span=0;
        }
        internal void Layout(Rect panel,int scale,int distant,int lips,float reach){
            card=panel;ticks=scale;labels=distant;arcs=lips;span=reach;
        }
        internal void Caption(Rect at){caption=at;captionFrame=Time.frameCount;}
        internal void Watch(){
            pending=true;contact=false;expected=predicted;expectedDistance=metres;
            firstFrame=frames=-1;flight=age=elapsed=-1;
        }
        internal void Launch(){
            if(!pending)return;
            firstFrame=Time.frameCount;firedAt=Time.time;
        }
        internal void Impact(Vector3 where,float travelled,bool hit,float substeps){
            if(!pending)return;
            frames=firstFrame<0?-1:Time.frameCount-firstFrame;
            elapsed=Time.time-firedAt;age=substeps;
            actual=where;flight=travelled;contact=hit;pending=false;
        }
        static float Y(Color c)=>.213f*c.r+.715f*c.g+.072f*c.b;
        internal bool Photograph(string folder,string key){
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            if(!shot||shot.width!=Screen.width||shot.height!=Screen.height||drawFrame!=Time.frameCount){
                Debug.LogError($"SIGHT {key} missed back buffer or HUD draw frame={drawFrame}/{Time.frameCount}");
                if(shot)Object.Destroy(shot);
                return false;
            }
            try{
                File.WriteAllBytes(Path.Combine(folder,key+".png"),shot.EncodeToPNG());
                float centre=0,ring=0,lit=0;
                int bright=0,dark=0;
                for(int y=(int)core.yMin-edge;y<(int)core.yMax+edge;y++){
                    if(y<0||y>=shot.height)continue;
                    for(int x=(int)core.xMin-edge;x<(int)core.xMax+edge;x++){
                        if(x<0||x>=shot.width)continue;
                        float value=Y(shot.GetPixel(x,shot.height-y-1));
                        if(core.Contains(new Vector2(x+.5f,y+.5f))){
                            centre+=value;bright++;
                            if(value>.65f)lit++;
                        }else{ring+=value;dark++;}
                    }
                }
                centre/=Mathf.Max(1,bright);ring/=Mathf.Max(1,dark);
                lastContrast=(centre+.05f)/(ring+.05f);lastArea=lit;
                int text=0;
                if(!reference){
                    for(int v=(int)card.yMin;v<(int)card.yMax;v+=2)
                    for(int u=(int)card.xMin;u<(int)card.xMax;u+=2)
                        if(Y(shot.GetPixel(u,shot.height-v-1))>.66f)text++;
                }
                bool fit=card.xMin>=frame.xMin&&card.xMax<=frame.xMax&&card.yMin>=frame.yMin&&card.yMax<=frame.yMax;
                bool captioned=captionFrame==Time.frameCount;
                // Cover the widest possible key card and the row of subtitles.
                var lower=ValleyHouseArmor.DriveCorner(frame);
                bool crowded=card.Overlaps(lower)||captioned&&
                    (card.Overlaps(caption)||core.Overlaps(caption)||caption.Overlaps(lower)||caption.yMax>frame.yMax-.055f*frame.height);
                bool distinct=limit||centre>=.72f&&lit>=8&&lastContrast>=4.5f&&edge>=2&&dark>=20;
                bool scale=limit||(!rocket||ticks>=7)&&(!flame||Mathf.Abs(metres)<=18&&span>0);
                bool ok=reference?limit||bright>=1:fit&&distinct&&scale&&!crowded&&text>=8;
                Debug.Log($"SIGHT {key} screen={shot.width}x{shot.height} frame={frame} rect={card} core={core} ticks1m={ticks} labels10m={labels} lips={arcs} fanPx={span:F1} range={metres} limit={limit} caption={(captioned?caption:default)} crowded={crowded} bright={lit}/{bright} rim={dark} contrast={lastContrast:F2} text={text} pass={ok}");
                return ok;
            }finally{Object.Destroy(shot);}
        }
    }
    internal sealed partial class ValleyHouseArmor
    {
        internal ValleySightFilm aimFilm;
        // Freeze just the old line widths, colours and layout on the
        // current solution so the optional reference isolates legibility.
  void DrawSight195(){
   if(Event.current.type!=EventType.Repaint||!owner.view||owner.Health<=0||!Scout&&slot==2)return;
   bool rocket=Scout?!scoutPrimary:slot==0&&primary==1;
   bool flame=!rocket&&slot==0&&primary==2;
   RangeFlight(rocket,flame,Scout&&rocket);
   var old=GUI.color;
   var ink=flame?new Color(1,.54f,.12f):rocket?new Color(1,.87f,.31f):new Color(.58f,1,.93f);
   float u=Mathf.Clamp(Screen.height/840f,.82f,2.5f);
   var cam=owner.view;
   bool blockedAim=Scout&&(Mathf.Abs(localSeat.pan)>=32||Mathf.Abs(localSeat.tilt)>=24);
   if(blockedAim)ink=new Color(.98f,.36f,.18f);
   if(numbers==null)numbers=new GUIStyle(GUI.skin.label){font=Resources.Load<Font>("ValleyTape/Tape"),alignment=TextAnchor.MiddleCenter,padding=new RectOffset()};
   numbers.fontSize=Mathf.RoundToInt(15*u);
   numbers.normal.textColor=Color.white;
   void Bar(float cx,float cy,float w,float h){
    var rect=new Rect(Mathf.Round(cx-w*u/2),Mathf.Round(cy-h*u/2),Mathf.Max(1,Mathf.Round(w*u)),Mathf.Max(1,Mathf.Round(h*u)));
    GUI.color=new Color(.024f,.032f,.066f,.89f);GUI.DrawTexture(new Rect(rect.x-1,rect.y-1,rect.width+2,rect.height+2),Texture2D.whiteTexture);
    GUI.color=ink;GUI.DrawTexture(rect,Texture2D.whiteTexture);
   }
   void Read(float cx,float cy,string label,float width){
    var rect=new Rect(cx-width*u*.5f,cy-10*u,width*u,20*u);
    GUI.color=new Color(.014f,.018f,.05f,.78f);GUI.DrawTexture(rect,Texture2D.whiteTexture);
    GUI.color=ink;GUI.Label(rect,label,numbers);
   }
   Vector3 Project(Vector3 p){
    var s=cam.WorldToScreenPoint(p);s.y=Screen.height-s.y;return s;
   }
   var target=Project(stop);
   float x=target.x,y=target.y;
   if(target.z<=0||blockedAim||x<0||y<0||x>Screen.width||y>Screen.height){x=Screen.width*.5f;y=Screen.height*.5f;blockedAim=true;}
   aimFilm.Begin(cam.pixelRect,default,stop,metres,rocket,flame,blockedAim);
   if(rocket&&!blockedAim){
    float previous=-100;
    for(int i=0;i<Mathf.Min(markCount,8);i++){
     var s=Project(graduations[i]);
     if(s.z<=0||Mathf.Abs(y-s.y)<16*u)continue;
     Bar(s.x,s.y,(i&1)==1?17:7,1);
     if(Mathf.Abs(s.y-previous)>22*u&&(i%2==1||i==0)){Read(s.x-28*u,s.y,marks[i],25);previous=s.y;}
    }
   }
   for(int sign=-1;sign<=1;sign+=2){
    if(flame){
     for(int j=-3;j<=3;j++){
      float a=j*.334f;
      Bar(x+sign*u*22*Mathf.Cos(a),y+u*22*Mathf.Sin(a),4,4);
     }
     Bar(x,y+sign*u*11,2,7);
    }else{
     Bar(x+u*sign*14,y,rocket?16:10,2);
     Bar(x,y+u*sign*14,2,9);
     if(rocket)Bar(x+u*sign*22,y,2,8);
    }
   }
   if(!blockedAim){
    Bar(x,y,3,3);
    aimFilm.edge=1;aimFilm.core=new Rect(Mathf.Round(x-1.5f*u),Mathf.Round(y-1.5f*u),Mathf.Round(3*u),Mathf.Round(3*u));
   }
   Read(x+u*64,y,blockedAim?"LIMIT":hitLabel,74);
   GUI.color=old;
  }
    }
    public sealed partial class ValleyTape
    {
        IEnumerator ReviewVehicleSights(ValleyHouseArmor entered,string folder){
            var depot=entered.transform.position;
            var axis=entered.transform.forward;
            var avatar=player.GetComponent<ValleyYunmi>();
            bool chase=avatar.ThirdPerson;
            bool reference=BattleRules.Has("--reticle-reference");
            var end=new WaitForEndOfFrame();
            bool ok=true;
            float oldDelta=Time.captureDeltaTime;
            int count=0,flames=0,rulers=0,hits=0,tests=0,scoutUsed=0;
            try{
                Time.captureDeltaTime=1f/(BattleRules.Has("--reticle-60")?60:30);
                for(int i=0;i<5;i++){
                    bool scout=i is 2 or 4;
                    var kit=new HouseKit();
                    if(scout){kit.ScoutSet(i==2?5:4);kit.flameScout=i==2;}
                    else{kit.Preset(3,i==3);kit.main=i==0?0:i==1?2:1;}
                    var car=i==0?entered:ValleyHouseArmor.Spawn(player,depot,axis,kit);
                    var film=new ValleySightFilm();
                    var probe=new ValleyGunneryProbe();
                    bool Seated()=>car&&player.Car==car&&car.HumanDriver&&
                       (scout?car.localSeat!=null&&car.localSeat.Settled&&car.localSeat.Inside:car.Ready);
                    try{
                        car.ReviewDrive=false;
                        avatar.ThirdPerson=false;
                        player.rideControls=default;
                        for(int j=0;j<440&&!Seated();j++)yield return null;
                        if(!Seated()){ok=false;Debug.LogError($"SIGHT vehicle {i} driver unavailable");continue;}
                        car.gunneryProbe=probe;car.aimFilm=film;
                        for(int j=0;j<6;j++)yield return null;
                        IEnumerator Photo(string key,bool rocket,bool flame,bool limited=false,bool compare=true){
                            float baseContrast=0,basePixels=0;
                            if(reference&&compare){
                                film.reference=true;
                                yield return null;yield return end;
                                ok&=film.Photograph(folder,key+"-195");
                                baseContrast=film.lastContrast;basePixels=film.lastArea;
                                film.reference=false;
                            }
                            yield return null;yield return end;
                            bool pass=film.Photograph(folder,key);
                            pass&=film.limit==limited&&film.rocket==rocket&&film.flame==flame;
                            if(reference&&compare&&!limited){
                                bool clearer=film.lastArea>=basePixels&&film.lastContrast>=baseContrast*.96f;
                                Debug.Log($"SIGHT PAIR {key} lit={basePixels}->{film.lastArea} contrast={baseContrast:F2}->{film.lastContrast:F2} pass={clearer}");
                                pass&=clearer;
                            }
                            if(rocket&&!limited)rulers++;
                            if(flame&&!limited)flames++;
                            if(scout)scoutUsed++;
                            count++;ok&=pass;
                        }
                        IEnumerator Tilt(float x,float y){
                            player.rideControls=new ValleyPlayer.Controls{look=new Vector2(x,y)/Mathf.Max(.15f,player.mouseGain)};
                            yield return null;
                            player.rideControls=default;
                            for(int j=0;j<5;j++)yield return null;
                        }
                        IEnumerator Wheel(){
                            probe.wheel=1;
                            yield return null;
                            probe.wheel=0;
                            for(int j=0;j<5;j++)yield return null;
                        }
                        if(i==0){
                            yield return Photo("Sight-H3-Cannon",false,false);
                            yield return Wheel();
                            avatar.ThirdPerson=true;
                            yield return Photo("Sight-H3-Chase-MG",false,false);
                        }else if(i==1||i==2){
                            if(scout)yield return Wheel();
                            var name=scout?"S5":"H3";
                            yield return Photo("Sight-"+name+"-Flame",false,true);
                            player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                            for(int j=0;j<8;j++)yield return null;
                            yield return Photo("Sight-"+name+"-Burn",false,true,false,false);
                            ok&=car.used[0]>0;
                            player.rideControls=default;
                            avatar.ThirdPerson=true;
                            yield return Photo("Sight-"+name+"-Chase-Flame",false,true,false,false);
                        }else{
                            string name=scout?"S4":"T3";
                            yield return Photo("Sight-"+name+"-Rocket",true,false);
                            yield return Tilt(0,6.6f);
                            avatar.ThirdPerson=true;
                            yield return Photo("Sight-"+name+"-Chase-Rocket",true,false);
                            avatar.ThirdPerson=false;
                            yield return Photo("Sight-"+name+"-High",true,false,false,false);
                            if(film.metres<=11||film.limit){
                                yield return Tilt(0,4.4f);
                                yield return Photo("Sight-"+name+"-Raised",true,false,false,false);
                            }
                            // The long-range scout can now clear the full hillside at
                            // the old elevated aim. Reacquire a visible surface and
                            // still require both predicted contacts and timings.
                            if(scout&&!film.limit&&film.metres<0){
                                yield return Tilt(0,-11f);
                                yield return Photo("Sight-S4-Return",true,false,false,false);
                            }
                            if(!film.limit&&film.metres>11){
                                film.Watch();tests++;
                                player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                                yield return null;
                                player.rideControls=default;
                                for(int j=0;j<350&&film.pending;j++)yield return null;
                                float miss=Vector3.Distance(film.expected,film.actual);
                                float difference=Mathf.Abs(film.flight-film.expectedDistance);
                                bool timed=film.frames>1&&film.elapsed>.1f&&Mathf.Abs(film.elapsed-film.age)<=Time.captureDeltaTime*1.1f+.001f;
                                bool matched=timed&&!film.pending&&film.contact&&miss<=Mathf.Max(.3f,.018f*film.flight)&&
                                     difference<=Mathf.Max(.85f,.02f*film.flight);
                                Debug.Log($"SIGHT SHOT {name} predicted={film.expectedDistance} actual={film.flight:F3} errorM={miss:F3} frames={film.frames} elapsed={film.elapsed:F4} integrated={film.age:F4} timed={timed} contact={film.contact} pass={matched}");
                                if(matched)hits++;
                                ok&=matched;
                            }else Debug.LogWarning($"SIGHT SHOT {name} no open sector over 11 metres");
                            if(scout){
                                for(int turn=0;turn<5&&Mathf.Abs(car.localSeat.pan)<32;turn++)yield return Tilt(26,0);
                                yield return Photo("Sight-S4-Limit",true,false,true,false);
                            }
                        }
                    }finally{
                        player.rideControls=default;
                        if(car){
                            car.aimFilm=null;car.gunneryProbe=null;
                            if(player.Car==car)car.Release();
                            car.gameObject.SetActive(false);Destroy(car.gameObject);
                        }
                    }
                    yield return null;
                }
            }finally{
                avatar.ThirdPerson=chase;
                Time.captureDeltaTime=oldDelta;
                player.rideControls=default;
            }
            ok&=count>=15&&rulers>=6&&flames>=6&&hits==2&&tests==2&&scoutUsed>=6;
            Debug.Log($"SIGHT TOTAL pictures={count} scout={scoutUsed} flight={hits}/{tests} rocket={rulers} flame={flames} paired={reference} pass={ok}");
            Application.Quit(ok?0:1);
        }
    }
}
