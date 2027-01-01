using UnityEngine;
using System.Globalization;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class Airship
        {
            // Advisory only. Scan from the same deck coordinates the crew can
            // occupy. A jump checks the complete path again on its own frame.
            internal string dockName,dockGap,dockState;
            internal bool laneOpen;
            float dockRead;
            AirRider probe;
            static readonly float[] lanes={2.84f,-2.84f,5.35f,-5.35f};
            static string Metres(float n)=>Mathf.Abs(n).ToString("0.0",CultureInfo.InvariantCulture);

            internal void ReadBerth(){
                if(!LocalPilot||!Sight||dropping){dockName=null;return;}
                if(age<dockRead)return;
                dockRead=age+.23f;
                float best=17,offsetY=0,side=0;
                int floorNo=0,tower=0;
                Airship other=null;
                foreach(var b in field.ships){
                    if(b==this||b.gone)continue;
                    var p=Local(b.At);
                    if(Mathf.Abs(p.z)>9.38f||Mathf.Abs(p.y)>9.4f)continue;
                    float gap=Mathf.Abs(p.x)-2*AirRider.Railing(2.84f);
                    if(gap<0||gap>=best)continue;
                    other=b;best=gap;side=Mathf.Sign(p.x);offsetY=p.y;
                }
                if(ValleyBlock.Active)foreach(var a in ValleyTower.All){
                    if(a.layout!="gallery"||a.top<2)continue;
                    var p=a.inv*(At-a.zero);
                    float gap=p.z-a.depth*.5f-AirRider.Railing(2.84f);
                    if(gap<0||gap>=best||Mathf.Abs(p.x)>a.width*.5f+3)continue;
                    int f=Mathf.Clamp(a.first+Mathf.RoundToInt(p.y/a.rise),2,a.top);
                    float h=(f-a.first)*a.rise-p.y;
                    if(Mathf.Abs(h)>9.4f)continue;
                    float dot=Vector3.Dot(a.turn*Vector3.forward,Starboard);
                    if(Mathf.Abs(dot)<.63f)continue;
                    tower=a.number;floorNo=f;other=null;best=gap;side=-Mathf.Sign(dot);offsetY=h;
                }
                laneOpen=false;
                if(side==0){dockName=null;return;}
                probe??=new AirRider(this,0,0,false);
                var speed=(velocity-(other!=null?other.velocity:Vector3.zero)).magnitude;
                string status=best>(other==null?4.61f:5.96f)?"CLOSE GAP":
                    Mathf.Abs(offsetY)>(other==null?.52f:.67f)?(offsetY>0?"ASCEND":"DESCEND"):
                    speed>(other!=null?1.82f:1.42f)?"SLOW DOWN":"ALIGN SIDES";
                if(best<6.4f&&Mathf.Abs(offsetY)<.95f){
                    foreach(float z in lanes){
                        var at=new Vector3(side*(AirRider.Width(z)-.43f),0,z);
                        probe.local=at;
                        if(probe.ScanRail(side)&&(other!=null?probe.seeking==other:probe.house==tower&&probe.level==floorNo)){
                            laneOpen=true;status=z>0?"BOW LANE OPEN":"AFT LANE OPEN";
                            break;
                        }
                        if(probe.crossing!=null)status=probe.crossing;
                    }
                }
                dockName=(side<0?"LEFT   ":"RIGHT   ")+(other!=null?other.Code:tower+"   "+floorNo+"F");
                string shift=Mathf.Abs(offsetY)<.12f?"LEVEL":(offsetY>0?"UP ":"DOWN ")+Metres(offsetY)+" M";
                dockGap=shift+"    GAP "+Metres(best)+" M";
                dockState=status+"    "+Metres(speed)+" M/S";
            }
        }
    }
}
