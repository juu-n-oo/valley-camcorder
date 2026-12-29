using UnityEngine;
using System.Collections.Generic;
namespace ValleyCamcorder {
    internal sealed partial class ValleyHouseArmor {
        internal bool MatchDriverReady=>Scout?places[0]?.Settled==true:Ready&&(Human||npc);
        internal bool DrivesMatchVehicle(ValleyCharacterDemo actor)=>MatchDriverReady&&
            (actor?(Scout?places[0].actor:npc)==actor:HumanDriver);
        internal bool TrackDrive=>tracks&&!Scout;
        internal int MatchValue=>Scout?2:tracks?5:amphibious?4:3;
        internal void MatchStop(float dt){
            if(!Ready||!gameObject.activeInHierarchy)return;
            Drive(Mathf.Min(.04f,dt),0,0,false,false,false,false,false);
            if(music&&music.isPlaying)music.volume=Mathf.MoveTowards(music.volume,0,dt);
        }
    }
    public sealed partial class ValleyStrategicView {
        sealed class Machine {
            internal int side=-1,striker=-1;
            internal float at=-100,contact=-100,previous=100;
            internal bool fixedUp,stalled;
            internal Vector3 jam;
        }
        readonly Dictionary<ValleyHouseArmor,Machine> motorPool=new();
        readonly Dictionary<ValleyBicycle,Machine> wheelPool=new();
        readonly List<ValleyBicycle> expiredBikes=new();
        void MarkOperator(Machine machine,ValleyCharacterDemo actor){
            machine.side=TeamOf(actor);
            machine.at=roundTime;
        }
        internal void TrackVehicle(ValleyHouseArmor vehicle,ValleyCharacterDemo driver){
            if(!Managed||!vehicle)return;
            var m=new Machine();
            motorPool[vehicle]=m;
            if(vehicle.DrivesMatchVehicle(driver))MarkOperator(m,driver);
        }
        internal void TrackBike(ValleyBicycle bike,ValleyCharacterDemo rider){
            if(Managed&&bike)wheelPool[bike]=new Machine();
        }
        internal void VehicleContact(ValleyHouseArmor vehicle,bool local,ValleyCharacterDemo shooter){
            if(!MatchLive||!motorPool.TryGetValue(vehicle,out var m))return;
            if(!local&&!shooter)return;
            var attacker=Member(shooter);if(attacker==null)return;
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
            if(m.side<0||roundTime-m.at>15)return;
            var side=sides[m.side];
            side.vehicles=Mathf.Max(0,side.vehicles-value*.46f);
            if(m.striker<0||roundTime-m.contact>5)return;
            var attacker=members[m.striker];
            if(attacker.team==m.side)return;
            attacker.vehicles++;sides[attacker.team].destroyed++;
            if(Rules.mode==BattleKind.VehicleWarfare)sides[attacker.team].points+=value;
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
            foreach(var pair in wheelPool)if(pair.Key&&pair.Key.Occupied)pair.Key.Input(0,0,true,false,false,false);
        }
    }
}
