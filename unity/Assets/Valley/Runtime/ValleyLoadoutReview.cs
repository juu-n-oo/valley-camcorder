using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        static readonly int[] pairOne={1,9,3,33,5},pairTwo={27,9,17,33,16},
            pairThree={30,2,31,34,5},lastPack={27,9,17,34,16};

        static bool PresetsMatch(ValleyLoadout kit)=>
            kit.Preset(0)?.Matches(pairOne,9)==true&&kit.Preset(1)?.Matches(pairTwo,17)==true&&
            kit.Preset(2)?.Matches(pairThree,34)==true;

        // Called from the real scoreboard -> restart -> rematch review.
        internal bool ReviewRememberLoadout(bool first){
            int expected=9;
            if(BattleRules.Has("--loadout-item")&&
                (!int.TryParse(BattleRules.Param("--loadout-item"),out expected)||Array.IndexOf(lastPack,expected)<0)){
                Debug.LogError("LOADOUT MATCH expected a starting item from the test kit");
                return false;
            }
            var kit=player.Loadout;
            if(first){
                void Seed(int slot,int[] pack,int start){
                    pack.CopyTo(player.gadgets,0);
                    kit.active.held=start;
                    kit.presets[slot]=kit.active.Copy();
                }
                Seed(0,pairOne,9);Seed(1,pairTwo,17);Seed(2,pairThree,34);
                // An aid kit can only be raised once a team is assigned.
                if(player.Teams){
                    pairTwo.CopyTo(player.gadgets,0);
                    kit.active.held=17;
                    player.IssueLoadout();
                    bool issued=player.HeldEquipment==17;
                    Debug.Log($"LOADOUT utility-issued pass={issued} actual={player.HeldEquipment}");
                    if(!issued)return false;
                }
                lastPack.CopyTo(player.gadgets,0);
                kit.active.held=expected;
                player.IssueLoadout();
                if(!player.SaveLoadout())return false;
            }
            bool slots=PresetsMatch(kit);
            // Later rounds must restore the actual choice on their own.
            bool ok=slots&&kit.active.Matches(lastPack,expected)&&player.HeldEquipment==expected;
            Debug.Log($"LOADOUT MATCH first={first} gear={string.Join(",",player.gadgets)} held={player.HeldEquipment} presets={slots} pass={ok} expected={expected}");
            return ok;
        }

        IEnumerator ReviewLoadout(string folder){
            bool pass=true;
            void Check(string step,bool ok){
                pass&=ok;
                Debug.Log($"LOADOUT {step} pass={ok} gear={string.Join(",",player.gadgets)} held={player.Loadout.active.held} actual={player.HeldEquipment}");
            }
            var kit=player.Loadout;
            bool Presets()=>PresetsMatch(kit);
            void SetPack(int[] pack,int held){
                pack.CopyTo(player.gadgets,0);
                kit.active.held=held;
                ApplyKit("AUTO SAVED");
            }
            IEnumerator Frame(string name){
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,"Loadout-"+name,null);
            }
            bool save=BattleRules.Param("--loadout-check")=="save";
            bool restore=BattleRules.Param("--loadout-check")=="restore";
            if(!save&&!restore){Debug.LogError("Expected --loadout-check save or restore");Application.Quit(1);yield break;}
            bool series=BattleRules.Has("--series-menu");
            if(series||BattleRules.Has("--service-menu")){
                // Exercise the actual tabs, second row of each grid, slot strip and
                // persisted preset in two separate player processes.
                var ids=series?new[]{ValleyEagle.G11,ValleyEagle.FFAR,ValleyEagle.Model700,ValleyEagle.M16,ValleyEagle.FAL}:
                    new[]{ValleyEagle.FN2000,ValleyEagle.SCAR,ValleyEagle.MP7,ValleyEagle.TEC9,ValleyEagle.FAL};
                int starting=ids[3];
                Open(Page.Player);category=1;
                yield return null;
                if(save){
                    var where=series?new[]{3,3,4,3,10}:new[]{3,3,2,1,10};
                    for(int i=0;i<ids.Length;i++){
                        int group=where[i];
                        int cell=Array.IndexOf(armoryTabs,group);
                        int option=Array.IndexOf(byCategory[group],ids[i]);
                        if(cell<0||option<0){Check("absent-"+ids[i],false);continue;}
                        var tile=EquipmentTile(group,option);
                        float x=tile.center.x,y=tile.center.y;
                        Check("tile-"+ids[i],tile.xMin>=394&&tile.xMax<=930&&tile.yMin>=204&&tile.yMax<=390);
                        yield return ReviewTap(444+cell%5*107,99+cell/5*38);
                        yield return ReviewTap(48+72*i,592);
                        yield return ReviewTap(x,y);
                        yield return ReviewTap(x,y);
                        yield return null;
                        Check("catalog-"+ids[i],category==group&&slot==i&&player.gadgets[i]==ids[i]&&
                            CanEquip(ids[i])&&kit.active.Valid());
                        yield return Frame("Catalog-"+ids[i]);
                    }
                    yield return ReviewTap(527,575);
                    yield return ReviewTap(872,475);
                    Check("write",kit.active.Matches(ids,starting)&&kit.Preset(0)?.Matches(ids,starting)==true);
                    SetPack(pairTwo,17);
                    yield return ReviewTap(767,475);
                }
                Check(restore?"next-launch":"recall",kit.active.Matches(ids,starting)&&kit.Preset(0)?.Matches(ids,starting)==true);
                category=1;
                yield return null;
                yield return Frame(restore?"Restart":"Recall");
                Open(Page.Battle);
                player.RespawnAt(player.transform.position,0,0);
                Check("issue",player.HeldEquipment==starting&&kit.active.Matches(ids,starting));
                Check("persist",player.SaveLoadout()&&File.Exists(Path.Combine(folder,"Loadout.v1.json")));
                Debug.Log($"LOADOUT {(series?"SERIES":"SERVICE")} save={save} pass={pass}");
                Application.Quit(pass?0:1);
                yield break;
            }
            if(restore){
                Check("new-process",Presets()&&kit.active.Matches(lastPack,9)&&player.HeldEquipment==9&&IndexFit.Clothes[10]==2);
                if(!pass){Application.Quit(1);yield break;}
            }
            Open(Page.Player);category=1;
            yield return null;
            yield return Frame(save?"Empty":"Restored");
            if(save){
                if(BattleRules.Has("--belt-menu")){
                    var initial=(int[])player.gadgets.Clone();
                    int original=kit.active.held;
                    yield return ReviewTap(763,97);
                    Check("belt-tab",category==12);
                    yield return ReviewTap(47,590);
                    foreach(int id in new[]{ValleyEagle.M60,ValleyEagle.Pecheneg}){
                        int x=id==ValleyEagle.M60?500:788;
                        yield return ReviewTap(x,283);yield return ReviewTap(x,283);
                        yield return null;
                        yield return Frame("Machine-"+id);
                        Check("belt-"+id,player.gadgets[0]==id&&CanEquip(id)&&kit.active.Valid());
                    }
                    SetPack(initial,original);category=1;slot=0;
                    yield return null;
                }
                // Use the ordinary mouse-down/up handlers for slot 2, the
                // M9 tile, the starting item and all preset commands.
                yield return ReviewTap(126,591);
                yield return ReviewTap(453,341);
                yield return ReviewTap(453,341);
                yield return ReviewTap(518,501);
                // A normal weapon edit auto-saves before any preset is used.
                // It must leave all three empty both in memory and on disk.
                var path=Path.Combine(folder,"Loadout.v1.json");
                var probe=ValleyLoadout.Decode(File.Exists(path)?File.ReadAllText(path):null);
                bool empty=probe.active?.Matches(pairOne,9)==true;
                for(int n=0;n<ValleyLoadout.Count;n++)
                    empty&=kit.presets[n]==null&&probe.presets[n]==null;
                Check("empty-after-save",empty);
                yield return ReviewTap(879,475);
                Check("preset-one",kit.active.Matches(pairOne,9)&&kit.Preset(0)?.Matches(pairOne,9)==true&&
                    kit.Preset(1)==null&&kit.Preset(2)==null);
                slot=4;FitSlot(1);
                Check("swap",kit.active.Matches(new[]{5,9,3,33,1},9)&&kit.presets[0]?.Matches(pairOne,9)==true);
                yield return ReviewTap(879,475);
                Check("confirm-required",overwrite==0&&kit.presets[0]?.Matches(pairOne,9)==true);
                yield return Frame("Confirm");
                yield return ReviewTap(774,475);
                Check("cancel-replace",kit.active.Matches(pairOne,9)&&overwrite<0);

                SetPack(pairTwo,17);
                yield return ReviewTap(879,536);
                SetPack(pairOne,9);
                yield return ReviewTap(879,597);
                SetPack(pairThree,34);
                yield return ReviewTap(879,597);
                yield return ReviewTap(879,597);
                Check("independent-slots",Presets());
                yield return ReviewTap(837,175); // EXTRAS occupies row three.
                yield return ReviewTap(887,221);
                yield return ReviewTap(830,315);
                yield return ReviewTap(830,315);
                Check("armor",IndexFit.Clothes[10]==2);
                yield return ReviewTap(526,107);
            }
            yield return ReviewTap(776,597);
            player.IssueLoadout();
            Check("melee",kit.active.Matches(pairThree,34)&&player.HeldEquipment==34);
            yield return ReviewTap(776,536);
            Check("field-gear",kit.active.Matches(pairTwo,17));
            category=7;
            yield return Frame("Field");
            yield return ReviewTap(776,475);
            player.IssueLoadout();
            Check("pistol",kit.active.Matches(pairOne,9)&&player.HeldEquipment==9);
            category=4;
            SetPack(lastPack,27);
            player.IssueLoadout();
            player.GameplayFrame(.02f,new ValleyPlayer.Controls{slot=9});
            Check("change-in-play",Presets()&&kit.active.Matches(lastPack,9)&&player.HeldEquipment==9);
            slot=1;
            yield return Frame("Final");
            Open(Page.Battle);
            player.RespawnAt(player.transform.position,0,0);
            Check("respawn",player.HeldEquipment==9&&kit.active.Matches(lastPack,9));
            if(restore&&BattleRules.Has("--phone-review")){
                // The menu test has no Deploy() step to set the round clock.
                // Give its SMS the same date range as a regular game without
                // starting a second match, weather cycle or game-time counter.
                if(ValleyRoundClock.Start==default)
                    ValleyRoundClock.Synchronize(ValleyRoundClock.Pick(true,new System.Random(1103)),null);
                player.BeginPhone(false,1);
                player.TrackLoadout();
                bool opened=player.PhoneActive&&player.PhoneStage=="Open"&&player.HeldEquipment==0&&
                    kit.active.Matches(lastPack,9)&&Presets();
                Check("phone-start",opened);
                player.EndPhone(true);
                Check("phone-return",opened&&!player.PhoneActive&&player.HeldEquipment==9&&
                    kit.active.Matches(lastPack,9)&&Presets());
            }
            // Malformed profiles must not insert arbitrary ids, duplicate gear,
            // extra slots or an impossible held item. Healthy sets survive.
            if(!Presets()){
                Debug.LogError("LOADOUT verification failed before malformed-data checks.");
                Application.Quit(1);yield break;
            }
            var broken=ValleyLoadout.Decode(kit.Encode());
            broken.presets[0].gear[2]=9;
            broken.presets[1].gear[0]=999;
            broken.active.held=4;
            var fixedUp=ValleyLoadout.Decode(JsonUtility.ToJson(broken));
            Check("bad-records",fixedUp.active==null&&fixedUp.presets[0]==null&&fixedUp.presets[1]==null&&
                fixedUp.presets[2]?.Matches(pairThree,34)==true&&Presets());
            Check("persist",player.SaveLoadout()&&File.Exists(Path.Combine(folder,"Loadout.v1.json")));
            Debug.Log($"LOADOUT COMPLETE mode={(save?"save":"restore")} pass={pass}");
            Application.Quit(pass?0:1);
        }
    }
}
