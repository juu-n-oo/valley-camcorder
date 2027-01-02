using UnityEngine;
using Ship=ValleyCamcorder.ValleyStrategicView.Airship;
using System.Globalization;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        GUIStyle stamp;
        void Legend(Rect at,string value,int size,TextAnchor alignment,Color? ink=null){
            stamp??=new GUIStyle(text){font=TapeOsd.CameraFace,wordWrap=false,clipping=TextClipping.Clip,padding=new RectOffset()};
            stamp.fontSize=size;stamp.alignment=alignment;
            stamp.normal.textColor=Color.white;
            float w=stamp.CalcSize(new GUIContent(value)).x;
            if(w>at.width)stamp.fontSize=Mathf.Max(11,Mathf.FloorToInt(size*(at.width-1)/w));
            GUI.color=new Color(.034f,.025f,.049f,.91f);
            var shadow=at;
            shadow.position=at.position+new Vector2(1.44f,1.63f);TapeOsd.Print(shadow,value,stamp);
            shadow.position=at.position+new Vector2(-1.28f,1.38f);TapeOsd.Print(shadow,value,stamp);
            shadow.position=at.position+new Vector2(1.17f,-1.2f);TapeOsd.Print(shadow,value,stamp);
            shadow.position=at.position+new Vector2(-1.13f,-1.14f);TapeOsd.Print(shadow,value,stamp);
            GUI.color=ink??Color.white;
            TapeOsd.Print(at,value,stamp);
            GUI.color=Color.white;
        }
        void DVClock(){
            var now=ValleyRoundClock.Now;
            string date=now.ToString("MMM d",CultureInfo.InvariantCulture).ToUpperInvariant()+" '"+(now.Year%100).ToString("00");
            string time=now.ToString("tt h:mm",CultureInfo.InvariantCulture);
            Legend(new Rect(720,619,298,31),date,24,TextAnchor.MiddleRight);
            Legend(new Rect(720,649,298,31),time,24,TextAnchor.MiddleRight);
        }
        void LensStrip(Ship s){
            Legend(new Rect(56,45,24,26),"W",19,TextAnchor.MiddleLeft);
            Legend(new Rect(270,45,20,26),"T",19,TextAnchor.MiddleRight);
            Fill(new Rect(81,53,182,13),new Color(.018f,.023f,.035f,.7f));
            Fill(new Rect(81,52,182,2),paper);Fill(new Rect(81,64,182,2),paper);
            for(int k=0;k<13;k++)Fill(new Rect(81+15*k,52,2,k%3==0?14:5),paper);
            Fill(new Rect(80+177*Mathf.Log(s.zoom)/Mathf.Log(12),49,6,20),Color.white);
            Legend(new Rect(305,43,100,30),s.zoom.ToString("0.0",CultureInfo.InvariantCulture)+"X",21,TextAnchor.MiddleLeft);
        }
        void DropMarker(Rect frame,Ship s){
            if(!s.forecastReady)return;
            var p=view.WorldToViewportPoint(s.forecast);
            var dir=new Vector2((p.x-.5f)*frame.width,(.5f-p.y)*frame.height);
            if(p.z<0)dir=-dir;
            bool off=p.z<0||Mathf.Abs(dir.x)>464||Mathf.Abs(dir.y)>201;
            if(off){
                if(dir.sqrMagnitude<.01f)dir.y=1;
                dir/=Mathf.Max(Mathf.Abs(dir.x)/442,Mathf.Abs(dir.y)/193);
            }
            var at=frame.center+dir;
            float d=Vector3.Distance(s.Eye,s.forecast);
            Fill(new Rect(at.x-10,at.y-1,20,3),ValleyOsd.Yellow);
            Fill(new Rect(at.x-1,at.y-10,3,20),ValleyOsd.Yellow);
            string hint=off?(p.z<0?"ASTERN":Mathf.Abs(dir.y)>.47f*Mathf.Abs(dir.x)?dir.y>0?"BELOW":"ABOVE":dir.x>0?"RIGHT":"LEFT"):"DROP";
            Legend(new Rect(at.x-93,at.y+13,186,25),hint+"  "+Mathf.RoundToInt(d)+" M",16,TextAnchor.MiddleCenter);
        }
        void Recorder(Rect frame,Ship s){
            if(Event.current.type!=EventType.Repaint||frame.height<40)return;
            var old=GUI.matrix;
            var saved=GUI.color;
            var depth=GUI.depth;
            try{
                GUI.depth=-31;
                Styles(720);
                bool still=s.snapshotLeft>0&&s.Sight&&s.tool==1&&!s.Broken;
                if(s.Sight&&!still)player.StrategicView.PinPhotos(view,frame);
                float scale=frame.height/720;
                GUI.matrix=old*Matrix4x4.TRS(new Vector3(frame.x,frame.y,0),Quaternion.identity,new Vector3(scale,scale,1));
                var screen=new Rect(0,0,1080,720);
                DVClock();
                if(still)return;
                var left=TextAnchor.MiddleLeft;var right=TextAnchor.MiddleRight;var mid=TextAnchor.MiddleCenter;
                if(s.Sight){
                    LensStrip(s);
                    if(s.dockName!=null){
                        var light=s.laneOpen?ValleyOsd.Cyan:paper;
                        Legend(new Rect(688,112,330,26),s.dockName,17,right,light);
                        Legend(new Rect(688,139,330,25),s.dockGap,16,right);
                        Legend(new Rect(688,165,330,25),s.dockState,16,right,light);
                    }
                    string id=s.tool==1?"SNAPSHOT":s.tool==2?"BALL TURRET":s.medical?"FIRST AID":"SUPPLY BAG";
                    bool offline=s.tool==2&&s.turret<=0;
                    string busy=offline?"OFFLINE":s.Remaining>.001f?Mathf.CeilToInt(s.Remaining)+" S":
                        s.tool==2&&!s.Aligned?"HOLD":"READY";
                    Legend(new Rect(57,85,412,27),s.tool+"  "+id+"   "+busy,20,left,offline?ValleyOsd.Yellow:paper);
                    if(s.tool==2){
                        if(!offline)Reticle(screen,Vector2.zero,0,false);
                        if(!offline&&s.Remaining>0){
                            var progress=new Rect(463,419,154,6);
                            Fill(progress,ValleyOsd.Shade);progress.width*=s.BeltProgress;Fill(progress,paper);
                            Legend(new Rect(400,386,280,29),"RELOAD  "+s.Remaining.ToString("0.0",CultureInfo.InvariantCulture)+" S",17,mid);
                        }else if(!offline&&(!s.Aligned||s.toolReady>s.age))
                            Legend(new Rect(396,392,288,29),s.hold??"READY",18,mid,s.Aligned?paper:ValleyOsd.Yellow);
                    }else if(s.tool==3){
                        DropMarker(screen,s);
                        Legend(new Rect(56,117,340,27),"R   SELECT       G   DROP",16,left);
                    }else if(s.frames>0&&s.age-s.exposureAt<2.25f)
                        Legend(new Rect(56,116,324,25),"MARKED    "+s.reported,17,left);
                    if(s.age<s.warnUntil&&s.warning!=null&&(s.tool!=2||s.warning!=s.hold)&&!s.dropping)
                        Legend(new Rect(312,511,456,30),s.warning,18,mid,ValleyOsd.Yellow);
                }
                if(s.Sight)VehicleBanner(screen);
                player.StrategicView.DrawOrderPanel(true,s.dockName!=null);
                Legend(new Rect(754,42,264,29),s.Code+"   "+s.Occupants+" / "+Ship.Capacity,20,right);
                Legend(new Rect(751,77,267,26),"ALT   "+Mathf.RoundToInt(Mathf.Max(0,s.altitude))+" M",19,right);
                Legend(new Rect(55,610,500,25),"LIFT  "+Mathf.CeilToInt(s.lift*100)+"%     HULL  "+Mathf.CeilToInt(s.hull*100)+"%",18,left,
                    s.dropping?ValleyOsd.Yellow:Color.white);
                string part=s.turret<=0?"GUN OFFLINE":"GUN  "+Mathf.CeilToInt(s.turret*100)+"%";
                Legend(new Rect(55,640,404,25),part+"     E   TO DECK",17,left);
                if(s.repairing.HasValue){
                    float progress=Mathf.Clamp01(s.repairTime/Mathf.Max(.1f,s.repairSeconds));
                    float remaining=Mathf.Max(0,s.repairSeconds-s.repairTime);
                    Legend(new Rect(312,564,456,32),"REPAIR   "+s.PartName(s.repairing.Value)+"   "+Mathf.FloorToInt(100*progress)+"%   "+
                        remaining.ToString("0.0",CultureInfo.InvariantCulture)+" S",18,mid);
                    Fill(new Rect(415,601,250,6),ValleyOsd.Shade);Fill(new Rect(415,601,progress*250,6),ValleyOsd.Yellow);
                }else if(s.Broken)
                    Legend(new Rect(302,562,476,33),s.hull<=0?"EVACUATE":s.dropping?"LIFT LOSS   HOLD X":!s.signal?"NO SIGNAL   HOLD X":"HOLD X   REPAIR",18,mid,ValleyOsd.Yellow);
            }finally{GUI.depth=depth;GUI.color=saved;GUI.matrix=old;}
        }
        bool FlightOverlay(){
            var r=player.flight;
            if(r==null||!player.AirLocked||player.Health<=0||!view||!view.enabled)return false;
            var old=GUI.color;
            var frame=CoverOutsideView();
            if(r.AtHelm)Recorder(frame,r.ship);
            else{
                if(r.flash>0)Fill(frame,new Color(1,.978f,.84f,r.flash));
                if(r.fade>0)Fill(frame,new Color(0,0,0,r.fade));
            }
            GUI.color=old;
            return true;
        }
        void DeckHint(Rect frame){
            var r=player.flight;
            if(r==null||!r.Aboard||!r.Free||player.Equipment.Aiming||player.Equipment.Aim>.12f||player.Paused||player.Rewinding)return;
            string hint=null;
            if(r.crossing!=null&&r.since<r.resultTo)hint=r.crossing;
            else if(r.Assigned&&Mathf.Abs(r.local.z)>5.92f&&Mathf.Abs(r.local.x)<1.75f)hint="DOWNSTAIRS   /   PILOT";
            else if(Mathf.Abs(r.local.x)>ValleyStrategicView.AirRider.Width(r.local.z)-.764f)
                hint=ValleyStrategicView.AirRider.BetweenRopes(r.local.z)?"W + SPACE    VAULT":"MOVE CLEAR OF RIGGING";
            if(hint!=null)Legend(new Rect(frame.x,frame.y+frame.height*.657f,frame.width,frame.height*.064f),hint,
                Mathf.RoundToInt(frame.height*.023f),TextAnchor.MiddleCenter);
        }
    }
}
