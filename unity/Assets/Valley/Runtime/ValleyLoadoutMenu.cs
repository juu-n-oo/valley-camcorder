using System;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        internal static bool CanEquip(int id){
            foreach(var choices in byCategory)
                if(choices!=null&&Array.IndexOf(choices,id)>=0)return true;
            return false;
        }

        int overwrite=-1;
        float overwriteUntil,noticeEnd;
        string kitNotice;

        void ClearPresetPrompt(){
            overwrite=-1;
            lastClick=-1;
            noticeEnd=0;
        }
        void ApplyKit(string message){
            ClearPresetPrompt();
            player.PrepareLoadout();
            kitNotice=player.SaveLoadout()?message:"SAVE FAILED";
            noticeEnd=Time.unscaledTime+1.65f;
        }
        void FitSlot(int gear){
            var pack=player.gadgets;
            int other=Array.IndexOf(pack,gear);
            if(other==slot)return;
            if(other>=0)pack[other]=pack[slot];
            pack[slot]=gear;
            var active=player.Loadout.active;
            if(Array.IndexOf(pack,active.held)<0)active.held=gear;
            player.Equipment.WarmSelection(gear);
            ApplyKit("AUTO SAVED");
        }
        void RecallSet(int i){
            var stored=player.Loadout.Preset(i);
            if(stored==null)return;
            stored.gear.CopyTo(player.gadgets,0);
            player.Loadout.active.held=stored.held;
            slot=Array.IndexOf(player.gadgets,stored.held);
            ApplyKit("LOADED 0"+(i+1));
        }
        void StoreSet(int i){
            var data=player.Loadout;
            if(data.Preset(i)!=null&&(overwrite!=i||Time.unscaledTime>overwriteUntil)){
                overwrite=i;
                overwriteUntil=Time.unscaledTime+3;
                lastClick=-1;
                return;
            }
            data.presets[i]=data.active.Copy();
            ApplyKit("SAVED 0"+(i+1));
        }

        static readonly string[] shortName={
            "","CAR RIFLE","CAR PISTOL","MARBLE","EMPTY","FLAG","EAGLE","G18","REVOLVER","M9",
            "MAC-10","UZI","SPAS-12","M1887","M1897","M30","SUPPLY","AID","FAL","KAR98",
            "M16","MP5","ACR","AK74U","AKM","AUG","AWM","BARRETT","BENELLI","CHEYTAC",
            "WAND","BREAD","PIG","CLUB","YEDO","M60","PECHENEG","FN2000","SCAR","MP7","TEC-9","G11","FFAR","M700"};
        void LoadoutPanel(){
            var data=player.Loadout;
            if(Time.unscaledTime>overwriteUntil)overwrite=-1;

            // Each name sets the starting item. Slot boxes stay independent
            // so changing a spare does not change what comes up at spawn.
            Caption(new Rect(393,413,274,32),"STARTING ITEM",17,mint);
            for(int i=0;i<player.gadgets.Length;i++){
                int id=player.gadgets[i];
                var number=new Rect(393,448+i*37,31,33);
                bool held=data.active.held==id;
                Fill(number,i==slot?cursor:tapeBlue);
                Caption(number,(i+1).ToString(),18,i==slot?black:paper,false);
                if(Choice(new Rect(429,number.y,237,33),item[id],held,true,19)){
                    data.active.held=id;
                    slot=i;
                    ApplyKit("AUTO SAVED");
                }
            }

            string heading=overwrite>=0?"REPLACE 0"+(overwrite+1)+"?":
                Time.unscaledTime<noticeEnd?kitNotice:"PRESETS";
            Caption(new Rect(689,413,236,32),heading,18,overwrite>=0?cursor:mint);
            ValleyLoadout.Set hover=null;
            for(int i=0;i<ValleyLoadout.Count;i++){
                var stored=data.Preset(i);
                bool saved=stored!=null;
                bool match=saved&&stored.Matches(player.gadgets,data.active.held);
                bool confirm=overwrite==i;
                int y=451+i*61;
                var index=new Rect(689,y,39,48);
                Fill(index,match?phosphor:mint);
                Caption(index,"0"+(i+1),19,black,false);
                var recall=new Rect(733,y,88,48);
                var save=new Rect(826,y,99,48);
                Fill(recall,saved?tapeBlue:ValleyOsd.Shade);
                Fill(save,tapeBlue);
                if(Choice(recall,saved?"LOAD":"EMPTY",false,saved,17))RecallSet(i);
                if(Choice(save,confirm?"CONFIRM":"SAVE",confirm,true,17))StoreSet(i);
                if(saved&&new Rect(689,y,236,48).Contains(Event.current.mousePosition))hover=stored;
            }
            string hint="CHOOSE A SLOT AND DOUBLE CLICK AN ITEM";
            if(hover!=null){
                var ids=hover.gear;
                hint=shortName[ids[0]]+" / "+shortName[ids[1]]+" / "+shortName[ids[2]]+
                    " / "+shortName[ids[3]]+" / "+shortName[ids[4]];
            }
            Caption(new Rect(16,648,690,48),hint,20,hover==null?paper:mint);
        }
    }
}
