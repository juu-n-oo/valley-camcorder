using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        readonly struct ExposureMark
        {
            internal readonly Vector3 at;
            internal readonly int side;
            internal readonly float until;
            internal readonly bool vehicle;
            internal ExposureMark(int team,Vector3 observed,float lifetime,bool metal){
                side=team;at=observed;until=lifetime;vehicle=metal;
            }
        }
        readonly List<ExposureMark> marks=new(128);
        internal bool LastPhoto(ValleyCharacterDemo scout,out Vector3 seen){
            seen=default;
            return scout&&PhotoFor(TeamOf(scout),scout.Position,out seen);
        }
        bool PhotoFor(int team,Vector3 observer,out Vector3 seen){
            seen=default;
            if(!MatchLive||marks.Count==0)return false;
            float best=128*128;bool found=false;
            for(int i=marks.Count-1;i>=0;i--){
                var m=marks[i];
                if(m.side!=team||roundTime>=m.until)continue;
                float d=(m.at-observer).sqrMagnitude;
                if(d>=best||!layout.Contains(m.at))continue;
                best=d;seen=m.at;found=true;
            }
            return found;
        }
        void PlotAir(Rect rect,System.Func<Vector3,Vector2> project){
            if(NoAllies||PlayerTeam<0)return;
            var prior=GUI.color;
            foreach(var mark in marks){
                if(mark.side!=PlayerTeam||roundTime>=mark.until)continue;
                var at=project(mark.at);
                if(!rect.Contains(at))continue;
                float r=mark.vehicle?4.3f:3.1f;
                Block(new Rect(at.x-r-1,at.y-r-1,2*r+2,2*r+2),ValleyOsd.Shade);
                Block(new Rect(at.x-r,at.y-r,2*r,2*r),new Color(1,.097f,.072f));
            }
            foreach(var ship in ships)if(ship.team==PlayerTeam&&ship.Platform){
                var p=project(ship.At);if(!rect.Contains(p))continue;
                Block(new Rect(p.x-5,p.y-1,10,3),ValleyOsd.Cyan);
                Block(new Rect(p.x-1,p.y-4,3,9),ValleyOsd.Cyan);
            }
            GUI.color=prior;
        }
        internal void PinPhotos(Camera lens,Rect bounds){
            if(!lens||!MatchLive||NoAllies||Event.current.type!=EventType.Repaint)return;
            var shade=GUI.color;
            foreach(var m in marks){
                if(m.side!=PlayerTeam||m.until<=roundTime)continue;
                var p=lens.WorldToScreenPoint(m.at+Vector3.up*.78f);
                if(p.z<=0)continue;
                Vector2 q=new Vector2(p.x,Screen.height-p.y);
                if(!bounds.Contains(q))continue;
                float w=(m.vehicle?8:5)*MapScale;
                Color c=new Color(1,.107f,.058f,.93f);
                Block(new Rect(q.x-w,q.y-w,w*2,2),c);
                Block(new Rect(q.x-w,q.y-w,2,w),c);
                Block(new Rect(q.x+w-2,q.y-w,2,w),c);
                Block(new Rect(q.x-1,q.y-1,3,3),c);
            }
            GUI.color=shade;
        }
        internal sealed partial class Airship
        {
            internal float photoAt,cannonAt,supplyAt;
            internal bool medical=true;
            internal float snapshotLeft,exposureAt=-1;
            internal int reported,frames,rounds,parcels;
            internal Vector3 reticle,forecast;
            internal bool forecastReady;
            internal string hold,warning;
            internal float warnUntil,toolReady;
            internal bool Aligned=>hold==null;
            internal float Remaining=>Mathf.Max(0,(tool==1?photoAt:tool==2?cannonAt:supplyAt)-field.roundTime);
            internal float BeltProgress=>Mathf.Clamp01(1-(cannonAt-field.roundTime)/field.Rules.airRoundSeconds);
            readonly RaycastHit[] opticHits=new RaycastHit[36];
            float predictAt;
            int action;
            void Warn(string reason){
                warning=reason;warnUntil=age+1.6f;
            }
            internal bool InView(Vector3 target,Transform subject=null){
                var v=target-Eye;
                var localDir=camera.InverseTransformDirection(v);
                float top=localDir.z*Mathf.Tan(.5f*Fov*Mathf.Deg2Rad);
                if(localDir.z<=.2f||Mathf.Abs(localDir.y)>top||Mathf.Abs(localDir.x)>top*1.5f)return false;
                float span=v.magnitude;
                if(span>Visibility||ValleyHouseArmor.Obscured(Eye,target))return false;
                int n=Physics.RaycastNonAlloc(Eye,v,opticHits,span-.014f,Physics.AllLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++){
                    var hit=opticHits[i];
                    if(!ValleyAirRim.FlightObstacle(hit.collider))continue;
                    if(subject&&hit.collider.transform.IsChildOf(subject))continue;
                    if(field.player.Facilities.ShotSurface(hit,hit.collider.GetComponentInParent<ValleyFixture>())=="glass")continue;
                    return false;
                }
                return n<opticHits.Length;
            }
            internal bool Hostile(int k)=>k>=0&&(k==0&&field.NoAllies||field.members[k].team!=team);
            void Register(Vector3 p,bool vehicle){
                if(field.marks.Count>=384)field.marks.RemoveAt(0);
                field.marks.Add(new ExposureMark(team,p,field.roundTime+field.Rules.airIntelSeconds,vehicle));
                reported++;
            }
            void Snapshot(){
                if(!Sight||field.roundTime<photoAt)return;
                float now=field.roundTime;
                photoAt=now+field.Rules.airPhotoSeconds;
                frames++;reported=0;
                exposureAt=age;snapshotLeft=ValleyAirReceiver.ExposureSeconds;LocalCue("shutter");
                for(int i=0;i<=field.Rules.Players;i++){
                    if(!field.Alive(i)||!Hostile(i))continue;
                    var feet=field.Where(i);
                    var figure=i==0?field.player.transform:field.Actor(i).transform;
                    if(InView(feet+Vector3.up*.69f,figure)||InView(feet+Vector3.up*.936f,figure)||
                       InView(feet+Vector3.up*.29f,figure))Register(feet,false);
                }
                foreach(var entry in field.motorPool){
                    var car=entry.Key;
                    if(!car||car.Hull<=0||entry.Value.issuer==team||!car.isActiveAndEnabled)continue;
                    if(InView(car.HullTarget,car.transform)||InView(car.transform.position+Vector3.up*1.18f,car.transform))
                        Register(car.transform.position,true);
                }
                foreach(var entry in field.wheelPool){
                    var b=entry.Key;
                    if(!b||entry.Value.issuer==team||!b.isActiveAndEnabled)continue;
                    if(InView(b.FrameCentre,b.transform))Register(b.FrameCentre,true);
                }
                foreach(var other in field.ships){
                    if(other.gone||other.team==team)continue;
                    if(InView(other.At,other.root)||InView(other.Point(Vector3.up*12),other.root))
                        Register(other.At,true);
                }
                // Only coordinates, never a transform or an opponent ID.
                // A scout must independently recognise a target before firing.
                for(int i=1;i<=field.Rules.Players;i++){
                    if(!field.Alive(i)||Hostile(i))continue;
                    var unit=field.Actor(i);
                    if(field.LastPhoto(unit,out var point))unit.ReceivePhoto(point);
                }
                Warn("SNAP  "+reported);
                if(BattleRules.Developer)Debug.Log($"AIR PHOTO {Code} count={reported} active={field.marks.Count} next={photoAt:F1}");
            }
            void UpdateTools(float dt){
                float now=field.roundTime;
                snapshotLeft=Mathf.Max(0,snapshotLeft-dt);
                float load=BeltProgress;
                barrel.localPosition=Breech+barrel.localRotation*Vector3.back*
                    (.287f*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(load/.14f)))+
                    .062f*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.51f,.89f,load)));
                if(action==1&&load>.052f){action++;LocalCue("roll");}
                if(action==2&&load>.574f){action++;LocalCue("feed");}
                if(action==3&&load>.905f){action++;LocalCue("lock");}
                if(action==4&&load>=1){action=0;toolReady=age+1.17f;}
                if(!Manned)return;
                if(tool==3&&command.change)medical=!medical;
                if(!Sight){
                    forecastReady=false;hold="NO SIGNAL";return;
                }
                if(tool==1&&command.photo)Snapshot();
                if(tool==2){
                    Traverse(dt);
                    if(command.photo&&now>=cannonAt){
                        if(Aligned)FireBall();else Warn(hold);
                    }
                }
                if(tool==3){
                    if(age>=predictAt||command.drop){
                        predictAt=age+.169f;
                        forecastReady=PredictCargo(out forecast);
                    }
                    if(command.drop&&now>=supplyAt)DispatchCargo();
                }
            }
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal void ReceivePhoto(Vector3 p){
            if(BusyContact||memory>.1f||FloorCritical||armor||airPassenger!=null)return;
            lastSeen=p;memory=5.4f;observedVelocity=Vector3.zero;
            nextScan=Mathf.Min(nextScan,.09f);
        }
    }
}
