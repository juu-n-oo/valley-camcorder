using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class Airship
        {
            int contact=-1,storesFor=-1;
            float unoccupied,orderAt;
            internal void ReplacePilot(float dt){
                if(pilot>=0||!Platform){unoccupied=0;return;}
                if((unoccupied+=dt)<.6f)return;
                int choice=-1;
                float distance=1000;
                foreach(var r in field.crew){
                    if(r==null||r.ship!=this||r.index<=0||!r.Free||r.Below||r.Stairs||
                        !field.Alive(r.index)||Hostile(r.index))continue;
                    var gap=Mathf.Abs(r.local.x)+7.18f-Mathf.Abs(r.local.z);
                    if(gap>=distance)continue;
                    distance=gap;choice=r.index;
                }
                if(choice<0)return;
                var relief=field.Rider(choice);
                relief.stairs=relief.local.z>=0?1:-1;
                relief.relieving=true;relief.ladder=0;
                pilot=choice;reliefs++;unoccupied=0;admit=-1;approachReady=false;
                Phase(Mission.Wait);
                if(BattleRules.Developer)Debug.Log($"AIR RELIEF {Code} k={choice} stairs={relief.stairs} from={relief.local}");
            }
            void AdmitParty(){
                if(!Platform||!approachReady||!AlignedPier||CrewCrossing()||age<holdTo)return;
                if(admit>=0){
                    var waiting=field.Rider(admit);
                    if(waiting!=null&&waiting.ship==this&&waiting.Free&&!waiting.Assigned&&age-orderAt<9)return;
                    if(waiting!=null)waiting.deferred=age+5;
                    admit=-1;
                }
                int total=0;
                float best=999;
                var edge=Lane();
                foreach(var r in field.crew){
                    if(r==null||r.ship!=this||r.index<=0||!r.Free||r.Assigned||r.Below||Hostile(r.index))continue;
                    total++;
                    if(!field.Alive(r.index)||r.deferred>age)continue;
                    float distance=Vector3.Distance(edge,r.local);
                    if(field.Actor(r.index).Sharpshooter)distance+=4;
                    if(Mathf.Sign(r.local.x)!=pierSide)distance+=3;
                    if(distance<best){best=distance;admit=r.index;}
                }
                if(total<=1&&launches>0)admit=-1;
                if(admit>=0){
                    orderAt=age;
                    if(BattleRules.Developer)Debug.Log($"AIR REQUEST {Code} k={admit} address={address}/{floor} from={field.Rider(admit).local:F2} edge={edge:F2}");
                }
            }
            internal Vector3 Lane(){
                float z=2.84f+(offset%3==1?-.42f:offset%3==2?.42f:0);
                if(Duel)z=-z;
                return new Vector3(pierSide*(AirRider.Width(z)-.43f),0,z);
            }
            internal void ShiftLane(){offset++;}
            bool ClearForCrew(Vector3 aim){
                if((aim-Muzzle).sqrMagnitude<16*16)return false;
                var delta=aim-Muzzle;
                for(int i=0;i<=field.Rules.Players;i++){
                    if(!field.Alive(i)||Hostile(i)||i==pilot)continue;
                    var friend=field.Where(i)+Vector3.up*.7f;
                    float s=Mathf.Clamp01(Vector3.Dot(friend-Muzzle,delta)/delta.sqrMagnitude);
                    if((friend-aim).sqrMagnitude<9*9||(Muzzle+delta*s-friend).sqrMagnitude<3.15f*3.15f)return false;
                }
                return true;
            }
            Transform Shape(int index)=>index==0?field.player.transform:field.Actor(index).transform;
            Vector3 Silhouette(int index)=>index==0?field.player.GameCentre:field.Actor(index).AirTorso;
            void SearchSky(){
                int enemy=-1;
                float best=-1,delivery=23*23;
                storesFor=-1;
                float now=field.roundTime;
                bool stores=now>=supplyAt&&altitude>11&&PredictCargo(out forecast);
                for(int i=0;i<=field.Rules.Players;i++){
                    if(!field.Alive(i))continue;
                    if(Hostile(i)){
                        var target=Silhouette(i);
                        float value=Visibility-(target-Eye).magnitude;
                        if(value<0||!InView(target,Shape(i)))continue;
                        if(i==contact)value+=39;
                        if(i>0&&field.Actor(i).armor)value+=70;
                        if(value>best){best=value;enemy=i;}
                    }else if(stores&&!field.OnAirship(i)){
                        bool low=i==0?field.player.Health<59:field.Actor(i).WantsPackage;
                        float gap=(field.Where(i)-forecast).sqrMagnitude;
                        if(low&&gap<delivery){delivery=gap;storesFor=i;}
                    }
                }
                contact=enemy;
            }
            internal void SupportAir(float dt,ref AirCommand c){
                if(age>=scanAt){
                    scanAt=age+.28f;
                    SearchSky();
                }
                float now=field.roundTime;
                bool target=contact>=0&&field.Alive(contact)&&Hostile(contact);
                var gaze=target?Silhouette(contact):lookAt;
                var v=Local(gaze)-camera.localPosition;
                if(v.sqrMagnitude>.01f){
                    var desired=Quaternion.LookRotation(v).eulerAngles;
                    float h=Mathf.DeltaAngle(0,desired.y),p=Mathf.DeltaAngle(0,desired.x);
                    if(!target&&Mathf.Abs(h)>80){h=Mathf.Sin(age*.54f)*68;p=28+17*Mathf.Sin(age*.41f);}
                    c.look=new Vector2(Mathf.Clamp(h-viewYaw,-dt*85,dt*85),
                        Mathf.Clamp(viewPitch-p,-dt*62,dt*62))*(zoom/2.03f);
                }
                if(storesFor>=0&&now>=supplyAt&&field.Alive(storesFor)&&age>=retryAt){
                    c.tool=3;
                    c.change=medical!=(storesFor==0?field.player.Health<59:field.Actor(storesFor).Health<59);
                    c.drop=true;retryAt=age+1.6f;return;
                }
                c.tool=1;
                if(!target||!InView(gaze,Shape(contact)))return;
                if(now>=photoAt){c.photo=true;return;}
                if(turret<=0||now<cannonAt-1.5f||mission==Mission.Dispatch||!ClearForCrew(gaze))return;
                c.tool=2;
                c.photo=tool==2&&now>=cannonAt&&Aligned&&(reticle-gaze).sqrMagnitude<2.7f*2.7f&&
                    Vector3.Angle(SightAxis,gaze-Eye)<1.7f;
            }
        }
        internal sealed partial class AirRider
        {
            internal Airship sentBy=>source;
            internal float deferred,checkEdge,acrossClock,gunReadyAt,yieldUntil;
            internal int ladder,shiftSign;
            internal bool relieving;
        }
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal bool WantsPackage=>Health<59||patrolEagle!=null&&remaining<=patrolEagle.Capacity/3||
            patrolCase&&patrolCase.Reserve==0;
        internal Vector3 AirTorso=>armor?armor.HullTarget:FootCentre;
    }
}
