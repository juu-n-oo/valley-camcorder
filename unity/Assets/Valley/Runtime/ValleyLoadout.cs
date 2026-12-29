using System;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    // Personal equipment only. Stock, dropped objects, cooldowns, scores,
    // vehicles, team assignments and current actions belong to the match.
    [Serializable]
    internal sealed class ValleyLoadout
    {
        internal const int Count=3;
        [Serializable]
        internal sealed class Set
        {
            public int[] gear;
            public int held;

            internal bool Valid(){
                if(gear==null||gear.Length!=5)return false;
                for(int i=0;i<gear.Length;i++)
                    if(!ValleyTape.CanEquip(gear[i])||Array.IndexOf(gear,gear[i])!=i)return false;
                return Array.IndexOf(gear,held)>=0;
            }
            internal bool Matches(int[] current,int start){
                if(held!=start||gear==null||current==null||gear.Length!=current.Length)return false;
                for(int i=0;i<gear.Length;i++)if(gear[i]!=current[i])return false;
                return true;
            }
            internal Set Copy()=>new(){gear=(int[])gear.Clone(),held=held};
        }

        public Set active;
        public Set[] presets;
        public int[] clothing;

        internal Set Preset(int i){
            if(presets==null||i<0||i>=presets.Length)return null;
            var entry=presets[i];
            return entry?.Valid()==true?entry:null;
        }

        internal string Encode(){
            // Unity can materialize empty nested objects when writing a null
            // array entry. Never pass the live slots or gadget array to it.
            // Empty records decode as unavailable, including in older saves.
            var entries=new Set[Count];
            for(int i=0;i<Count;i++)
                entries[i]=Preset(i)?.Copy()??new Set{gear=Array.Empty<int>()};
            return JsonUtility.ToJson(new ValleyLoadout{
                active=active.Copy(),presets=entries,clothing=clothing
            });
        }

        internal static ValleyLoadout Decode(string json){
            ValleyLoadout data=null;
            if(!string.IsNullOrEmpty(json)&&json.Length<=8192){
                try{data=JsonUtility.FromJson<ValleyLoadout>(json);}
                catch(ArgumentException){Debug.LogWarning("Invalid player setup. Using default equipment.");}
            }
            data??=new ValleyLoadout();
            if(data.active?.Valid()!=true)data.active=null;
            if(data.presets==null||data.presets.Length!=Count)data.presets=new Set[Count];
            for(int i=0;i<Count;i++)if(data.presets[i]?.Valid()!=true)data.presets[i]=null;
            return data;
        }
    }

    internal static partial class FieldUniform
    {
        internal static int[] PackClothes(){
            var values=new int[kits.Length*IndexFit.Clothes.Length];
            for(int i=0;i<kits.Length;i++)
                (i==(int)Role?IndexFit.Clothes:kits[i]).CopyTo(values,i*IndexFit.Clothes.Length);
            return values;
        }
        internal static void UnpackClothes(int[] values,ValleyPlayer player){
            int width=IndexFit.Clothes.Length;
            if(values==null||values.Length!=kits.Length*width)return;
            for(int i=0;i<kits.Length;i++){
                int start=i*width;
                bool valid=values[start]==0||values[start+1]==0;
                for(int j=0;j<width;j++)
                    valid&=values[start+j]>=0&&values[start+j]<(j==10?3:IndexFit.Paint.Length);
                if(!valid)continue;
                Array.Copy(values,start,kits[i],0,width);
                if(i==(int)Role)kits[i].CopyTo(IndexFit.Clothes,0);
            }
            player.GetComponent<ValleyNajin>()?.Redress();
        }
    }

    public sealed partial class ValleyEquipment
    {
        internal bool Switching=>pending>=0;

        // Menus and spawn points have no outgoing item on screen. Resolve
        // toy-to-toy switches now, without advancing a shot or reload timer.
        internal void SelectForSpawn(int id){
            StowImmediately();
            pending=-1;
            aim=press=0;
            if(id is 1 or 2 or 3){
                eagleSelected=flagSelected=false;
                selected=id-1;
            }else Select(id);
            camera.fieldOfView=hipFov;
        }
    }

    public sealed partial class ValleyPlayer
    {
        const string LoadoutKey="Zuly.PlayerKit.v1";
        const string ReviewKitName="Loadout.v1.json";
        internal ValleyLoadout Loadout { get; private set; }
        bool usePreferences,dirtyKit;
        string reviewKitPath;
        float nextKitWrite;

        void ReadLoadout(){
            // Never read or write a real profile during standalone reviews.
            // The two-launch test exercises the same serialized representation
            // using only the explicitly supplied review output folder.
            usePreferences=!Application.isBatchMode&&!BattleRules.Audit&&!BattleRules.Developer&&
                !Array.Exists(BattleRules.Args,s=>s=="--index-review"||s=="--weapon-lab"||
                    s=="--loadout-check"||s.StartsWith("--valley-",StringComparison.Ordinal));
            string raw=null;
            try{
                if(usePreferences)raw=PlayerPrefs.GetString(LoadoutKey,"");
                else if(BattleRules.Has("--index-review")&&BattleRules.Has("--loadout-check")){
                    string run=BattleRules.Param("--loadout-check");
                    var folder=BattleRules.Param("--index-review");
                    if(Directory.Exists(folder)&&(run is "save" or "restore" or "remember")){
                        reviewKitPath=Path.Combine(folder,ReviewKitName);
                        var source=run=="restore"?BattleRules.Param("--loadout-source")??folder:folder;
                        string path=Path.Combine(source,ReviewKitName);
                        if(run!="save"&&File.Exists(path))raw=File.ReadAllText(path);
                    }
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or PlayerPrefsException){
                Debug.LogWarning("Could not read player setup. "+e.Message);
            }
            Loadout=ValleyLoadout.Decode(raw);
            FieldUniform.UnpackClothes(Loadout.clothing,this);
            if(Loadout.active!=null){
                Loadout.active.gear.CopyTo(gadgets,0);
                PrepareLoadout();
            }else Loadout.active=new ValleyLoadout.Set{held=gadgets[0]};
            Loadout.active.gear=gadgets;
        }

        // Keep a valid fallback under a melee weapon or field kit. H can
        // then bring up only a weapon that is actually in the five slots.
        internal void PrepareLoadout(){
            int id=Loadout.active.held;
            if(ValleyMelee.IsWeapon(id)||ValleyResupply.IsFieldItem(id)){
                if(Array.IndexOf(gadgets,Equipment.Selected)>=0&&!Equipment.Switching)return;
                id=Array.Find(gadgets,i=>!ValleyMelee.IsWeapon(i)&&!ValleyResupply.IsFieldItem(i));
            }
            if(id!=0)Equipment.SelectForSpawn(id);
        }

        internal void IssueLoadout(bool cue=false){
            if(Loadout==null||Car||Bicycle)return;
            if(!usePreferences&&reviewKitPath==null){
                if(cue){
                    int primary=gadgets[0];
                    if(primary!=4&&!ValleyResupply.IsFieldItem(primary)&&Equipment.Selected!=primary)
                        Equipment.Select(primary);
                    SetDrawn(true,true);
                }
                return;
            }
            int id=Loadout.active.held;
            melee?.Hide();
            bareHands=bagSelected=false;
            PrepareLoadout();
            if(ValleyMelee.IsWeapon(id)){
                SetDrawn(false,false);
                Equipment.StowImmediately();
                (melee??=new ValleyMelee(this)).Equip(id);
            }else if(ValleyResupply.IsFieldItem(id)&&Teams){
                SetDrawn(false,false);
                Equipment.StowImmediately();
                fieldSlot=id;bagSelected=true;
            }else SetDrawn(true,cue);
        }

        internal int HeldEquipment=>CloseWeapon?melee.id:bagSelected?fieldSlot:
            toyDrawn&&!bareHands&&!Equipment.Switching?Equipment.Selected:0;

        internal void TrackLoadout(){
            if(Loadout==null||(!usePreferences&&reviewKitPath==null))return;
            int id=HeldEquipment;
            if(id!=0&&id!=Loadout.active.held&&Health>0&&!held&&!PhoneActive&&Array.IndexOf(gadgets,id)>=0){
                Loadout.active.held=id;
                dirtyKit=true;
                nextKitWrite=Time.unscaledTime+1.25f;
            }
            if(dirtyKit&&Time.unscaledTime>=nextKitWrite)FlushLoadout();
        }
        internal bool SaveLoadout(){dirtyKit=true;return FlushLoadout();}
        bool FlushLoadout(){
            if(!dirtyKit||Loadout==null)return true;
            dirtyKit=false;
            if(!usePreferences&&reviewKitPath==null)return true;
            if(!Loadout.active.Valid())return false;
            Loadout.clothing=FieldUniform.PackClothes();
            try{
                string data=Loadout.Encode();
                if(usePreferences){PlayerPrefs.SetString(LoadoutKey,data);PlayerPrefs.Save();}
                else File.WriteAllText(reviewKitPath,data);
                return true;
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or PlayerPrefsException){
                dirtyKit=true;
                nextKitWrite=Time.unscaledTime+3;
                Debug.LogWarning("Could not save player setup. "+e.Message);
                return false;
            }
        }
        void OnApplicationPause(bool paused){if(paused)FlushLoadout();}
        void OnApplicationQuit()=>FlushLoadout();
    }
}
