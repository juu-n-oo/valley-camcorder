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
            string zone=!surface.HasValue?"HULL":plate?"ARMOR PLATE":p.z>1.1f?"FRONT":p.z< -1.12f?"REAR":
                p.y>=1.48f?"TOP":p.x<0?"LEFT SIDE":"RIGHT SIDE";
            string effect=Hull<=0?"HULL DESTROYED":before>25&&Hull<=25?"DRIVE OFFLINE":
                before>45&&Hull<=45?"SPEED REDUCED":plate?"ARMOR DAMAGED":"HULL DAMAGED";
            if(lost>attached&&attached<trim.Count&&Hull>0){
                string part=trim[attached]&&trim[attached].name.Contains("Lens")?"LIGHT BROKEN":"PANEL LOST";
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
            string header=stage==3?"VEHICLE DESTROYED":stage==2?"VEHICLE DISABLED":"VEHICLE HIT";
            // The tape font has no less-than sign. Keep sub-percent hits legible.
            hullReport=header+(reportLoss>0?"   -"+reportLoss+"%":"   UNDER 1% DMG");
            hullParts=zone+" / "+effect+" / HP "+remaining+"%";
            if(BattleRules.Has("--report-audit"))Debug.Log($"HULL ACCOUNT {hullReport} {hullParts} before={before:F1} after={left:F1}");
        }
    }

    public sealed partial class ValleyTape
    {
        GUIStyle vehicleLine;
        readonly GUIContent vehicleHeader=new(),vehicleDetail=new();

        Vector2 SizeVehicleLine(GUIContent content,int size,float limit,out int fontSize){
            fontSize=size;
            while(true){
                vehicleLine.fontSize=fontSize;
                var measured=vehicleLine.CalcSize(content);
                if(measured.x<=limit||fontSize<=8)return measured;
                fontSize--;
            }
        }

        void VehicleBanner(Rect frame){
            if(Time.unscaledTime>=player.reportUntil||string.IsNullOrEmpty(player.hullReport))return;
            // Keep the blue tape plate and use the same face as the onboard camera.
            vehicleLine??=new GUIStyle(text){
                font=TapeOsd.CameraFace,
                alignment=TextAnchor.MiddleCenter,wordWrap=false,richText=false,clipping=TextClipping.Clip
            };
            vehicleHeader.text=player.hullReport;
            vehicleDetail.text=player.hullParts;
            float pad=Mathf.Max(6,Mathf.Round(frame.height*.012f));
            float limit=frame.width*.51f-2*pad;
            var head=SizeVehicleLine(vehicleHeader,Mathf.Max(text.fontSize,Mathf.RoundToInt(frame.height*.028f)),limit,out int headSize);
            var sub=SizeVehicleLine(vehicleDetail,text.fontSize,limit,out int subSize);
            float width=Mathf.Ceil(Mathf.Max(head.x,sub.x))+2*pad;
            float first=Mathf.Ceil(head.y)+4,second=Mathf.Ceil(sub.y)+4;
            float x=Mathf.Round(frame.center.x-width*.5f);
            float y=Mathf.Round(frame.center.y+frame.height*.197f-first-second);
            var old=GUI.color;
            Fill(new Rect(x,y,width,first+second),navy);
            vehicleLine.fontSize=headSize;
            vehicleLine.normal.textColor=player.reportSeverity==3?new Color(1,.62f,.36f):
                player.reportSeverity==2?ValleyOsd.Yellow:ValleyOsd.Cyan;
            Label(new Rect(x,y,width,first),player.hullReport,vehicleLine);
            vehicleLine.fontSize=subSize;
            vehicleLine.normal.textColor=paper;
            Label(new Rect(x,y+first,width,second),player.hullParts,vehicleLine);
            GUI.color=old;
        }
    }
}
