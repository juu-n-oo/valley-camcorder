using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal sealed partial class Airship
        {
            internal enum Mission { Wait, Select, Ascent, Cruise, Turn, Approach, Hover, Dispatch, Patrol, Clear, Escape }
            internal Mission mission;
            internal float entered,scanAt;
            internal int address,floor,landed,changes,arrivals,launches,reliefs,tours,teamShots;
            internal Vector3 berth,lookAt;
            internal float tangent;
            internal int pierSide=1,admit=-1;
            internal bool nearTower,approachReady;
            float safeHeight,settled,airBlocked,retryAt,holdTo,lookAgain;
            int offset,prior=-1,lowCount;
            Vector3 rally;
            float ageHere=>age-entered;
            Airship partner;
            float duelEnd;
            internal bool Duel=>partner!=null&&!partner.gone&&age<duelEnd;
            internal void PairWith(Airship other){
                partner=other;duelEnd=age+35;
                pierSide=Local(other.At).x<0?-1:1;
                berth=At;tangent=Yaw;
            }
            bool HoldAlongside(){
                if(partner==null)return false;
                if(!Duel||!partner.Platform||!Platform||
                    (partner.At-At).sqrMagnitude>16*16){
                    partner=null;approachReady=false;admit=-1;
                    Phase(Mission.Select);
                    return false;
                }
                // Only NPC helms hold station. The player can leave at
                // any time. A single boarder uses the aft lane while the
                // rest defend the home deck. Never reserve a moving gap.
                var delta=Local(partner.At);
                approachReady=age>duelEnd-25&&launches==0&&Occupants>1&&
                    Mathf.Abs(delta.y)<.48f&&Mathf.Abs(delta.z)<.54f&&
                    delta.x*pierSide>10.8f&&delta.x*pierSide<11.79f&&
                    Mathf.Abs(Mathf.DeltaAngle(Yaw,partner.Yaw))<6&&
                    (partner.velocity-velocity).sqrMagnitude<.49f&&partner.DeckSpace(-2);
                if(approachReady)AdmitParty();
                else admit=-1;
                return true;
            }
            internal float Visibility=>Mathf.Lerp(ValleyWeather.Storm?139:ValleyWeather.Today==ValleyWeather.Sky.Fair?445:288,8,Fog(Eye));
            // At the 40-patrol limit each team in a two-side game can fill
            // all ten stations. Small teams still need a ground party.
            internal static int Complement(int count)=>Mathf.Clamp(count<16?(count-1)*2/5:count/2,1,Capacity);
            internal int PartyLimit=>Complement(field.Rules.npcs);
            internal bool WantsCrew(int k){
                if(!Platform||!DeckSpace(k)||field.OnAirship(k))return false;
                // Leave the first wave on the ground as well as in the air.
                if(Occupants>=PartyLimit)return false;
                if(age<13||!GuidedAir)return true;
                int live=0;
                foreach(var m in field.members)if(m!=null&&m.team==team&&field.Alive(m.index)&&!field.OnAirship(m.index))live++;
                return live>1||Occupants<1;
            }
            internal void SetupVoyage(){
                safeHeight=Mathf.Min(field.AirCeiling-5,Mathf.Max(75,At.y,field.AirCentre.y+71));
                mission=Mission.Wait;lookAt=field.AirCentre;
            }
            internal void Phase(Mission next){
                if(mission==next)return;
                entered=age;settled=airBlocked=0;
                mission=next;
                if(BattleRules.Developer)Debug.Log($"AIR NAV {Code} k={pilot} phase={next} t={age:F1} p={At:F1} yaw={Yaw:F1} goal={berth:F1} course={tangent:F1} address={address}/{floor} crew={Occupants} ashore={landed}");
            }
            internal void Released(int k,bool safe,int building,int storey){
                if(safe){
                    landed++;
                    if(building!=0)arrivals++;
                }
                if(k==admit)admit=-1;
                holdTo=age+.89f;
            }
            bool CrewCrossing(){
                if(holdTo>age)return true;
                foreach(var r in field.crew)if(r!=null&&r.mode==AirRider.Move.Vault&&
                    (r.sentBy==this||r.seeking==this))return true;
                return false;
            }
            bool PlanTower(){
                if(!ValleyBlock.Active||Occupants==0)return false;
                ValleyTower.Address best=null;
                float high=-99999;
                foreach(var a in ValleyTower.All){
                    if(a.layout!="gallery"||a.top<3)continue;
                    int active=0;
                    float priority=0;
                    foreach(var p in field.levelPosts){
                        if(p.building!=a.number||p.floor<3||!field.byLabel.TryGetValue(p.id,out var post)||post.disabled||post.locked)continue;
                        float urgency=post.owner==team?(post.contested?144:24):post.owner<0?225:291;
                        if(urgency>priority){active=p.floor;priority=urgency;}
                    }
                    if(active==0)active=Mathf.Clamp(6+(a.number+team*2+tours*3)%9,3,a.top);
                    var center=a.World(new Vector3(0,0,a.depth*.5f),active);
                    if(!field.layout.Contains(center))continue;
                    float score=priority+active-Vector3.Distance(center,At)*.165f-(a.number==prior?315:0);
                    foreach(var other in field.ships)if(other!=this&&other.address==a.number)score-=240;
                    if(score<=high)continue;
                    foreach(int side in ApproachSides){
                        var face=a.turn*Vector3.forward;
                        var bow=a.turn*Vector3.right;
                        var target=center+bow*(side*ValleyGallery.Span-2.84f)+face*6.31f;
                        var q=Quaternion.LookRotation(bow);
                        if(Blocked(target,q)||Blocked(target+Vector3.up*3,q))continue;
                        best=a;high=score;floor=active;
                        berth=target;tangent=q.eulerAngles.y;lookAt=center;break;
                    }
                }
                if(best==null)return false;
                address=prior=best.number;pierSide=1;
                return true;
            }
            static readonly int[] ApproachSides={1,-1};
            bool GroundPoint(Vector3 goal){
                var top=goal;top.y=field.AirCeiling-2;
                if(!Physics.Raycast(top,Vector3.down,out var hit,field.AirCeiling+30,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    hit.normal.y<.86f||Mathf.Abs(hit.point.y-goal.y)>4.1f||!field.layout.Contains(hit.point))return false;
                float yaw=Quaternion.LookRotation(Vector3.ProjectOnPlane(lookAt-hit.point,Vector3.up).normalized).eulerAngles.y;
                var q=Quaternion.Euler(0,yaw,0);
                var target=hit.point+Vector3.up*6.12f;
                if(Blocked(target,q)||Blocked(target+Vector3.up*3.3f,q))return false;
                for(int i=-1;i<=1;i+=2){
                    var pad=target+q*new Vector3(i*5.13f,0,2.84f);
                    if(!Physics.Raycast(pad,Vector3.down,out var h,6.94f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                        !field.layout.Contains(h.point)||h.normal.y<.78f)continue;
                    tangent=yaw;pierSide=i;berth=target;
                    return true;
                }
                return false;
            }
            void PlanVoyage(){
                address=floor=0;admit=-1;approachReady=false;
                offset=0;launches=0;lowCount=0;
                nearTower=PlanTower();
                if(!nearTower){
                    lookAt=field.AirCentre;
                    float nearest=float.PositiveInfinity;
                    foreach(var p in field.objectives){
                        if(p.disabled||p.locked||p.home||p.InBuilding||p.owner==team&&!p.contested)continue;
                        float score=(p.point-At).magnitude-(p.contested?51:0);
                        if(score<nearest){lookAt=p.point;nearest=score;}
                    }
                    var f=Vector3.ProjectOnPlane(lookAt-At,Vector3.up);
                    if(f.sqrMagnitude<1)f=Bow;
                    var direction=Quaternion.LookRotation(f.normalized);
                    bool drop=false;
                    if(Occupants>0){
                        for(int k=0;k<17;k++){
                            int u=(k+tours*3)%17;
                            var v=direction*Quaternion.Euler(0,(u%2==0?1:-1)*u*20,0)*Vector3.back;
                            if(GroundPoint(lookAt+v*(15+u%4*9.5f))){drop=true;break;}
                        }
                    }
                    if(!drop){
                        berth=lookAt-direction*Vector3.forward*(51+tours%3*16)+Vector3.up*43;
                        tangent=direction.eulerAngles.y;
                        lowCount=1;
                    }
                }
                rally=field.AirLimits(berth);
                rally.y=Mathf.Min(field.AirCeiling-3,Mathf.Max(safeHeight,berth.y+16));
                tours++;
                Phase(Mission.Ascent);
            }

            // Brake against the same motor and burner limits as the keyboard.
            static float Demand(float error,float accel,float maximum){
                return Mathf.Sign(error)*Mathf.Min(Mathf.Abs(error)*1.54f,
                    Mathf.Sqrt(1.56f*accel*Mathf.Abs(error)),maximum)/maximum;
            }
            internal void ClimbTo(ref AirCommand input,float height){
                float h=height-At.y;
                if(Mathf.Abs(h)<.039f)input.climb=0;
                else input.climb=Demand(h,4.04f,h>0?7:6.8f);
            }
            internal void TurnTo(ref AirCommand input,float yaw){
                float angle=Mathf.DeltaAngle(Yaw,yaw);
                input.turn=Mathf.Abs(angle)<.14f?0:Demand(angle,25,23.5f);
            }
            bool Sail(ref AirCommand input,Vector3 goal){
                var gap=Vector3.ProjectOnPlane(goal-At,Vector3.up);
                float range=gap.magnitude;
                if(range<.23f)return Mathf.Abs(speed)<.23f&&Mathf.Abs(yawRate)<1.5f;
                float direction=Quaternion.LookRotation(gap).eulerAngles.y;
                bool reverse=range<8&&Mathf.Abs(Mathf.DeltaAngle(Yaw,direction))>95;
                if(reverse)direction+=180;
                TurnTo(ref input,direction);
                float tolerance=Mathf.Abs(Mathf.DeltaAngle(Yaw,direction));
                float face=Mathf.InverseLerp(48,6,tolerance);
                if(range<2)face=Mathf.InverseLerp(37,5,tolerance);
                input.forward=(reverse?-1:1)*face*Demand(range,5.85f,reverse?8.5f:13.4f);
                return false;
            }
            bool AlignedPier=>Mathf.Abs(Mathf.DeltaAngle(Yaw,tangent))<1.2f&&Mathf.Abs(At.y-berth.y)<.21f&&
                Vector3.ProjectOnPlane(At-berth,Vector3.up).sqrMagnitude<.235f&&velocity.magnitude<.34f;
            internal AirCommand Guide(float dt){
                var input=new AirCommand();
                if(Broken)input.fix=true;
                if(dropping){
                    // A torn envelope can be saved. Leave only a lost hull.
                    input.exit=hull<=0;
                    input.climb=1;return input;
                }
                if(!Sight||hull<.28f)return input;
                if(CrewCrossing())return input;
                if(HoldAlongside())return input;
                if(mission!=Mission.Wait&&mission!=Mission.Select&&mission!=Mission.Escape&&ageHere>92)Phase(Mission.Clear);
                switch(mission){
                    case Mission.Wait:
                        if(ageHere>=4.7f||Occupants>=PartyLimit||Occupants>=2&&ageHere>1.7f)Phase(Mission.Select);
                        break;
                    case Mission.Select:PlanVoyage();break;
                    case Mission.Ascent:
                        ClimbTo(ref input,rally.y);
                        if(At.y>rally.y-1.4f&&At.y<rally.y+1.4f)Phase(Mission.Cruise);
                        break;
                    case Mission.Cruise:
                        ClimbTo(ref input,rally.y);
                        if(Sail(ref input,rally))Phase(Mission.Turn);
                        break;
                    case Mission.Turn:
                        ClimbTo(ref input,rally.y);
                        TurnTo(ref input,tangent);
                        if(Mathf.Abs(Mathf.DeltaAngle(Yaw,tangent))<.34f&&Mathf.Abs(yawRate)<.8f)Phase(Mission.Approach);
                        break;
                    case Mission.Approach:
                        TurnTo(ref input,tangent);ClimbTo(ref input,berth.y);
                        if(AlignedPier)Phase(Mission.Hover);
                        break;
                    case Mission.Hover:
                    case Mission.Dispatch:
                    case Mission.Patrol:
                        TurnTo(ref input,tangent);ClimbTo(ref input,berth.y);
                        if(!AlignedPier){approachReady=false;settled=0;if(ageHere>4)Phase(Mission.Clear);break;}
                        settled+=dt;
                        if(mission==Mission.Hover&&settled>.52f){
                            approachReady=lowCount==0&&Occupants>0;
                            Phase(approachReady?Mission.Dispatch:Mission.Patrol);
                        }
                        if(mission==Mission.Dispatch){
                            AdmitParty();
                            if(ageHere>29||admit<0&&ageHere>1.5f){approachReady=false;admit=-1;Phase(Mission.Patrol);}
                        }
                        if(mission==Mission.Patrol&&ageHere>(nearTower?4.75f:12))Phase(Mission.Clear);
                        break;
                    case Mission.Clear:
                        address=0;admit=-1;approachReady=false;
                        ClimbTo(ref input,safeHeight);
                        if(At.y>=safeHeight-.6f)Phase(Mission.Select);
                        break;
                    case Mission.Escape:
                        input.forward=ageHere<1.45f?-.42f:0;
                        input.climb=At.y<safeHeight+6?1:0;
                        input.turn=ageHere>1.61f&&ageHere<3.72f?(team%2==0?1:-1)*.68f:0;
                        if(ageHere>4.3f){safeHeight=Mathf.Min(field.AirCeiling-5,safeHeight+4);Phase(Mission.Select);}
                        break;
                }
                if(offAngle>.3f||mission==Mission.Turn&&ageHere>13)airBlocked+=dt;
                else airBlocked=Mathf.MoveTowards(airBlocked,0,dt);
                if(airBlocked>1.39f&&mission!=Mission.Escape){
                    address=0;admit=-1;approachReady=false;
                    Phase(Mission.Escape);
                }
                SupportAir(dt,ref input);
                return input;
            }
        }
    }
}
