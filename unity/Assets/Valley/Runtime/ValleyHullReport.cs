using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Report only real state changes. Drive cuts out at 25, the servo
        // slows at 45, and trim can be restored by the repair routine.
        void ReportDamage(float before,int attached,Vector3? surface,bool plate){
            if(!owner||owner.Car==this||before<=Hull)return;
            var p=surface.HasValue?transform.InverseTransformPoint(surface.Value):Vector3.zero;
            string zone=!surface.HasValue?"차체":plate?"장갑판":p.z>1.1f?"전면":p.z< -1.12f?"후면":
                p.y>=1.48f?"상부":p.x<0?"좌측 차체":"우측 차체";
            string effect=Hull<=0?"차체 파괴":before>25&&Hull<=25?"구동 정지":
                before>45&&Hull<=45?"속도 저하":plate?"장갑 손상":"차체 손상";
            if(lost>attached&&attached<trim.Count&&Hull>0){
                string part=trim[attached]&&trim[attached].name.Contains("Lens")?"등화 파손":"외장 탈락";
                effect=before>25&&Hull<=25||before>45&&Hull<=45?effect+" / "+part:part;
            }
            owner.VehicleFeedback(this,zone,effect,before,Hull);
        }
    }

    public sealed partial class ValleyPlayer
    {
        internal string hullReport,hullParts;
        internal float reportUntil;
        internal int reportSeverity;
        int reportLoss;
        static int RemainingHull(float value)=>value<=0?0:Mathf.Max(1,Mathf.RoundToInt(value));
        float reportTime;
        ValleyHouseArmor lastHull;
        internal void VehicleFeedback(ValleyHouseArmor vehicle,string zone,string effect,float before,float left){
            float now=Time.unscaledTime;
            int stage=left<=0?3:left<=25?2:1;
            if(reportUntil>now&&stage<reportSeverity&&now-reportTime<1.45f)return;
            bool chain=vehicle==lastHull&&now-reportTime<.43f;
            // Display the change of the same two meter readings the driver sees.
            // Rounding the hit and the balance separately can total 101%.
            int remaining=RemainingHull(left);
            reportLoss=(chain?reportLoss:0)+RemainingHull(before)-remaining;
            lastHull=vehicle;reportTime=now;
            reportSeverity=stage;
            reportUntil=now+(stage==1?1.65f:2.6f);
            string header=stage==3?"차량 파괴":stage==2?"차량 무력화":"차량 피격";
            hullReport=header+"   -"+(reportLoss>0?reportLoss.ToString():"<1")+"%";
            hullParts=zone+" · "+effect+"    잔여 "+remaining+"%";
            if(BattleRules.Has("--report-audit"))Debug.Log($"HULL ACCOUNT {hullReport} {hullParts} before={before:F1} after={left:F1}");
        }
    }

    public sealed partial class ValleyTape
    {
        void VehicleBanner(Rect frame){
            if(Time.unscaledTime>=player.reportUntil||string.IsNullOrEmpty(player.hullReport))return;
            float h=Mathf.Clamp(frame.height*.029f,15,30), w=Mathf.Min(frame.width*.62f,h*17.5f);
            float bottom=frame.center.y+frame.height*.197f;
            var box=new Rect(frame.center.x-w*.5f,bottom-2.74f*h,w,2.74f*h);
            var ink=player.reportSeverity==3?new Color(1,.54f,.31f):player.reportSeverity==2?
                new Color(1,.82f,.16f):new Color(.48f,.92f,1);
            var old=GUI.color;
            GUI.color=new Color(1,1,1,Mathf.Clamp01((player.reportUntil-Time.unscaledTime)*5));
            Fill(box,new Color(.018f,.032f,.082f,.85f));
            Fill(new Rect(box.x,box.y,Mathf.Ceil(h*.16f),box.height),ink);
            var font=boundaryText.fontSize;var color=boundaryText.normal.textColor;
            boundaryText.fontSize=Mathf.RoundToInt(h);boundaryText.normal.textColor=ink;
            TapeOsd.Print(new Rect(box.x,box.y+h*.04f,w,1.38f*h),player.hullReport,boundaryText);
            boundaryText.fontSize=Mathf.RoundToInt(h*.82f);boundaryText.normal.textColor=Color.white;
            TapeOsd.Print(new Rect(box.x,box.y+1.39f*h,w,h*1.16f),player.hullParts,boundaryText);
            boundaryText.fontSize=font;boundaryText.normal.textColor=color;GUI.color=old;
        }
    }
}
