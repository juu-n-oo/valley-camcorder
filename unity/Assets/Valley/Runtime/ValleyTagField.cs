using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        float TagPace(BattleMember m){
            if(m==null)return 1;
            if(m.team==0)return m.slowUntil>roundTime?.56f:1;
            return m.dashUntil>roundTime?1.32f:1.04f;
        }
        bool TagTool(BattleMember runner,bool pulse){
            if(!MatchLive||Rules.mode!=BattleKind.Tag||runner.team!=1||runner.tagCooldown>roundTime||!Alive(runner.index))return false;
            var unit=Actor(runner.index);
            if(unit?(unit.armor||unit.patrolBike||unit.Swimming):(player.Car||player.Bicycle||player.Swimming||player.BicycleFall))return false;
            if(pulse){
                if(runner.pulses<=0)return false;
                var origin=Where(runner.index)+Vector3.up*.74f;
                int hits=0;
                for(int k=0;k<members.Length;k++){
                    var other=members[k];
                    if(other.team!=0||!Alive(k)||other.slowUntil>roundTime-.34f&&other.slowUntil>0)continue;
                    var target=Where(k)+Vector3.up*.74f;
                    if((target-origin).sqrMagnitude>6*6||ClosedToControl(origin,target))continue;
                    var person=Actor(k);
                    if(person?(person.armor||person.patrolBike):(player.Car||player.Bicycle))continue;
                    other.slowUntil=roundTime+1.65f;hits++;
                    if(k==0)Notice("TAG  /  PULSE HIT");
                }
                if(hits==0){
                    if(!unit)Notice("NO CHASER IN RANGE");
                    return false;
                }
                player.sound?.WorldArc(origin);runner.pulses--;
                if(!unit)Notice("PULSE HIT   "+hits);
            }else{
                if(runner.dashes<=0)return false;
                runner.dashes--;runner.dashUntil=roundTime+2.25f;
                if(!unit)player.sound?.SmsButton();
            }
            runner.tagCooldown=roundTime+3.5f;
            if(BattleRules.Developer)Debug.Log($"MATCH TAG use={runner.index} pulse={pulse} dashLeft={runner.dashes} pulseLeft={runner.pulses}");
            return true;
        }
        internal void FilterBattleKeys(ref ValleyPlayer.Controls keys){
            if(!Managed||MayAttack(null))return;
            if(Rules.mode==BattleKind.Tag){
                if(keys.aim||keys.trigger||keys.melee)TagTool(members[0],keys.aim);
                keys.reload=keys.reloadHeld=false;
            }
            keys.aim=keys.trigger=keys.triggerHeld=keys.melee=false;
        }
        string TagPrompt(){
            var m=members[0];
            if(m.team==0)return roundTime<m.slowUntil?"PULSE   SLOWED":"CHASER   /   TAG A RUNNER";
            if(player.Car||player.Bicycle)return "RUNNER   /   ON FOOT FOR TOOLS";
            if(roundTime<m.dashUntil)return "DASH   "+Mathf.CeilToInt(m.dashUntil-roundTime)+" S";
            if(roundTime<m.tagCooldown)return "TOOLS   "+Mathf.CeilToInt(m.tagCooldown-roundTime)+" S";
            return "LMB DASH "+m.dashes+"   RMB PULSE "+m.pulses;
        }
        internal bool ReviewTagTools(){
            if(!MatchLive||Rules.mode!=BattleKind.Tag||PlayerTeam!=1)return false;
            var m=members[0];int before=m.dashes;
            var input=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
            FilterBattleKeys(ref input);
            bool changed=before==m.dashes+1&&PaceScale(null)>1.1f&&!input.trigger&&!input.triggerHeld;
            input.melee=true;
            FilterBattleKeys(ref input);
            bool cooldown=!input.melee&&before==m.dashes+1;
            Debug.Log($"MATCH TAG runner={PlayerTeam} dash={changed} blockedRepeat={cooldown} speed={PaceScale(null):F2}");
            return changed&&cooldown;
        }
    }
}
