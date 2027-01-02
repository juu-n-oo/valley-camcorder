using UnityEngine;
using System.Collections.Generic;
namespace ValleyCamcorder {
    public sealed partial class ValleyBicycle {
        // Only issued match vehicles opt into the result lock. Dismount,
        // ReleaseBike and SetPilot(null) stay available for scene cleanup.
        internal ValleyStrategicView MatchField;
        bool ResultLocked=>MatchField&&MatchField.MatchEnded;
        internal void CoastToStop(){
            if(!Pilot&&!Rider)return;
            // Holding the walking brake when stationary pedals backwards.
            // Roll down under normal braking, then use the parking brake.
            float speed=Speed;
            Input(0,0,true,speed<1||speed>13,false,false);
            if(!Ready||Dismounting)return;
            if(Pilot&&!Pilot.Fallen&&Pilot.Figure)
                Pilot.Figure.SetPositionAndRotation(transform.position,Quaternion.LookRotation(Forward,transform.up));
            if(Rider&&Rider.Bicycle==this){
                var along=Vector3.ProjectOnPlane(Forward,Vector3.up);
                if(along.sqrMagnitude>.001f)Rider.transform.SetPositionAndRotation(transform.position,Quaternion.LookRotation(along));
            }
        }
    }
    internal sealed partial class ValleyHouseArmor {
        internal bool MatchDriverReady=>Scout?places[0]?.Settled==true:Ready&&(Human||npc);
        internal bool DrivesMatchVehicle(ValleyCharacterDemo actor)=>MatchDriverReady&&
            (actor?(Scout?places[0].actor:npc)==actor:HumanDriver);
        internal bool FriendlyDriver(ValleyCharacterDemo walker){
            if(!MatchDriverReady||!owner||!owner.StrategicView)return false;
            var pilot=Scout?places[0].actor:npc;
            return (HumanDriver||pilot)&&pilot!=walker&&!owner.StrategicView.Enemies(walker,HumanDriver?null:pilot);
        }
        internal bool TrackDrive=>tracks&&!Scout;
        internal void RetireCrew(ValleyCharacterDemo actor){
            if(!Scout){Release();return;}
            var seat=actor?FindSeat(actor):localSeat;
            if(seat!=null)Remove(seat);
        }
        internal int MatchValue=>Scout?2:tracks?5:amphibious?4:3;
        internal void MatchStop(float dt){
            if(!gameObject.activeInHierarchy)return;
            if(music&&music.isPlaying)music.volume=Mathf.MoveTowards(music.volume,0,dt);
            if(motor&&motor.isPlaying)motor.volume=Mathf.MoveTowards(motor.volume,0,dt);
            if(!MatchDriverReady||Flooded||Speed==0&&Steer==0)return;
            Drive(Mathf.Min(.045f,dt),0,0,false,false,false,false,false,serviceBrake:true);
            // Movement AI is off. Carry only the settled crew as the vehicle
            // slows, without restarting the door, weapon or steering solvers.
            if(Scout){
                foreach(var s in places)if(s.Settled){
                    var figure=s.human?owner.transform:s.actor.Figure;
                    if(figure)figure.SetPositionAndRotation(PositionInCar(s),RotationInCar(s));
                }
            }else{
                var figure=Human?owner.transform:npc?npc.Figure:null;
                if(figure)figure.SetPositionAndRotation(Rider,Facing);
            }
        }
    }
    public sealed partial class ValleyStrategicView {
        sealed class Machine {
            internal int issuer=-1,striker=-1,driver=-1;
            internal float at=-100,contact=-100,previous=100;
            internal bool fixedUp,stalled;
            internal Vector3 jam;
        }
        readonly Dictionary<ValleyHouseArmor,Machine> motorPool=new();
        internal bool HasMotorTraffic=>motorPool.Count!=0;
        readonly Dictionary<ValleyBicycle,Machine> wheelPool=new();
        readonly List<ValleyBicycle> expiredBikes=new();
        void MarkOperator(Machine machine,ValleyCharacterDemo actor){
            machine.driver=Member(actor)?.index??-1;
            machine.at=roundTime;
        }
        internal void TrackVehicle(ValleyHouseArmor vehicle,ValleyCharacterDemo driver){
            if(!Managed||!vehicle)return;
            var m=new Machine{issuer=!driver&&SoloMission?-1:TeamOf(driver)};
            motorPool[vehicle]=m;
            if(summitReview){SummitMotor(vehicle,m.issuer);summitPeak=Mathf.Max(summitPeak,motorPool.Count);}
            if(vehicle.DrivesMatchVehicle(driver))MarkOperator(m,driver);
        }
        internal void TrackBike(ValleyBicycle bike,ValleyCharacterDemo rider){
            if(!Managed||!bike)return;
            bike.MatchField=this;
            if(summitReview)summitBikes++;
            wheelPool[bike]=new Machine{issuer=!rider&&SoloMission?-1:TeamOf(rider)};
        }
        internal void VehicleContact(ValleyHouseArmor vehicle,bool local,ValleyCharacterDemo shooter){
            if(!MatchLive||!motorPool.TryGetValue(vehicle,out var m))return;
            if(!local&&!shooter)return;
            var attacker=Member(shooter);if(attacker==null)return;
            if(shooter)shooter.ReviewCarHit();
            m.striker=attacker.index;m.contact=roundTime;
        }
        internal void BikeContact(ValleyBicycle bike,ValleyCharacterDemo shooter){
            if(!MatchLive||!bike||!wheelPool.TryGetValue(bike,out var m))return;
            if(riderStats!=null&&bike.Pilot)BeginRecovery(bike.Pilot,5);
            var attacker=Member(shooter);if(attacker==null)return;
            m.striker=attacker.index;m.contact=roundTime;
        }
        internal void VehicleLost(ValleyHouseArmor vehicle){
            if(!MatchLive||!motorPool.TryGetValue(vehicle,out var m))return;
            motorPool.Remove(vehicle);
            AwardWreck(m,vehicle.transform.position,vehicle.MatchValue);
        }
        void AwardWreck(Machine m,Vector3 at,int value){
            if(wrecks.Count>=32)wrecks.RemoveAt(0);
            wrecks.Add(at);
            // The issuer supplies a replacement even if a parked vehicle was
            // lost after the driver's combat-credit window had expired.
            if(Rules.mode==BattleKind.TotalWar&&m.issuer>=0){
                var owner=sides[m.issuer];
                owner.vehicles=Mathf.Max(0,owner.vehicles-value*.46f);
            }
            if(m.driver<0||roundTime-m.at>Rules.driverCreditSeconds)return;
            if(m.striker<0||roundTime-m.contact>Rules.damageCreditSeconds)return;
            var attacker=members[m.striker];
            if(!Foes(attacker,members[m.driver]))return;
            // Combat scoring can be tuned independently of Total War supply loss.
            value=Rules.WreckValue(value);
            attacker.vehicles++;
            if(!Independent(attacker.index)){
                sides[attacker.team].destroyed++;
                if(Rules.mode==BattleKind.VehicleWarfare)sides[attacker.team].points+=value;
            }
            Reward(attacker,Rules.vehiclePoints*value,"VEHICLE");
        }
        void FleetStatistics(){
            foreach(var item in motorPool){
                var v=item.Key;if(!v)continue;
                if(!v.MatchDriverReady){
                    item.Value.stalled=false;item.Value.fixedUp=false;item.Value.previous=v.Hull;
                    continue;
                }
                var state=item.Value;
                var unit=v.Scout?v.places[0].actor:v.npc;
                MarkOperator(state,unit);
                if(v.Repairing){
                    if(state.previous<v.Hull&&!state.fixedUp){
                        Service(unit,false);
                        state.fixedUp=true;
                    }
                }else if(!v.Repairing)state.fixedUp=false;
                state.previous=v.Hull;
                if(v.ReviewMotion(Time.time)=="reverse"&&!state.stalled){
                    state.stalled=true;state.jam=v.transform.position;
                }
                if(state.stalled&&v.Speed>1&&(state.jam-v.transform.position).sqrMagnitude>=36){
                    state.stalled=false;Service(unit,true);
                }
            }
            expiredBikes.Clear();
            foreach(var entry in wheelPool){
                var bike=entry.Key;var state=entry.Value;
                if(!bike){expiredBikes.Add(bike);continue;}
                if(!bike.CanRide){
                    AwardWreck(state,bike.transform.position,1);expiredBikes.Add(bike);continue;
                }
                if(bike.Pilot||player.Bicycle==bike)MarkOperator(state,bike.Pilot);
            }
            foreach(var expired in expiredBikes)wheelPool.Remove(expired);
        }
        internal void StopFleet(float dt){
            if(player.Car&&!motorPool.ContainsKey(player.Car))player.Car.MatchStop(dt);
            foreach(var pair in motorPool)if(pair.Key&&pair.Key.gameObject.activeInHierarchy)pair.Key.MatchStop(dt);
            if(player.Bicycle&&!wheelPool.ContainsKey(player.Bicycle))player.Bicycle.CoastToStop();
            foreach(var pair in wheelPool)if(pair.Key&&pair.Key.Occupied)pair.Key.CoastToStop();
        }
    }
}
