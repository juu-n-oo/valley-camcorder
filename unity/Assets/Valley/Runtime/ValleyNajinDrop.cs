using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        // A private ticket keeps the team's inventory, credit and respawn rules
        // without moving the actual HQ marker or letting a map click fix the drop.
        internal bool RandomInsertion=>Managed&&FieldUniform.Role==FieldRole.Najin&&Rules.mode!=BattleKind.Tag;
        // Slot zero keeps a valid depot for the equipment UI. It has no squad
        // in a team match. Individual modes already give it a private side.
        internal bool NoAllies=>Solo||RandomInsertion;
        internal bool SoloMission=>RandomInsertion&&!Rules.Individual;
        bool Independent(int index)=>index==0&&SoloMission;
        bool Foes(BattleMember a,BattleMember b)=>a!=b&&
            (a.team!=b.team||Independent(a.index)||Independent(b.index));
        int bearKills,rabbitKills;
        void CountNajinKill(int index){
            var actor=Actor(index);
            if(actor?actor.Rabbit:IsRabbit(index-1))rabbitKills++;else bearKills++;
            hudFresh=0;
        }
        readonly System.Random dropRandom=new System.Random();
        Site dropTicket;
        bool dropReady;
        Vector3 lastDrop;
        bool hasLastDrop;
        int BalanceAtDeploy=>RandomInsertion&&Home==null?InitialFunds:player.CombatScore;

        bool PrepareDrop(int kind=0){
            if(!ValleyBlock.Allows(null,kind))return false;
            if(!RandomInsertion||stage!=Stage.Selecting||basesByTeam==null||members==null)return false;
            var depot=basesByTeam[PlayerTeam];
            if(depot==null)return false;
            // Respawn countdown is still binding. Keep the controls visible in
            // the meantime so that the player can set up the next kit.
            if(dropTicket==null||dropTicket.label!=depot.id)
                dropTicket=new Site{label=depot.id,available=true,marker=depot.point,ground=depot.point};
            selected=dropTicket;
            houseSelected=blocked=dropReady=false;
            cycleSelected=kind==1;
            if(kind>=2)ChooseHouse();
            ResetLanding();
            return true;
        }
        void ClearDrop(){
            if(dropTicket!=null&&selected==dropTicket){
                selected=null;houseSelected=cycleSelected=blocked=false;
            }
            dropTicket=null;dropReady=false;
        }
        void DropBar(float scale,float x,float w){
            bool canCar=EquipmentAllowed(selected.label,2)||EquipmentAllowed(selected.label,3);
            for(int i=0;i<3;i++){
                if(ValleyBlock.TrackOnly&&i==1)continue;
                bool current=i==0?!houseSelected&&!cycleSelected:i==1?cycleSelected:houseSelected;
                bool open=i==0||(i==1?EquipmentAllowed(selected.label,1):canCar);
                float span=ValleyBlock.TrackOnly?w*1.5f:w;
                var r=new Rect(x+span*(ValleyBlock.TrackOnly&&i==2?1:i),56*scale,span-4,37*scale);
                Panel(r,current?ValleyOsd.Blue:ValleyOsd.Shade,current?ValleyOsd.Yellow:open?Color.white:Color.gray);
                Print(r,digits,16*scale,current?ValleyOsd.Yellow:open?Color.white:Color.gray,
                    i==0?"ON FOOT":i==1?"BICYCLE":ValleyBlock.TrackOnly?"TRACKED ARMOR":"VEHICLE");
                if(open&&GUI.Button(r,GUIContent.none,GUIStyle.none))PrepareDrop(i);
            }
            var caption=new Rect(x+w*.5f,96*scale,2*w-4,27*scale);
            Block(caption,shadowBlue);
            Print(caption,digits,15*scale,ValleyOsd.Cyan,"NAJIN   /   RANDOM DEPLOY");
        }
        bool OffPost(Vector3 spot,bool opening){
            if(Restricted(spot,false)||Restricted(spot,true)||SupplyCut(spot))return false;
            if(hasLastDrop&&(lastDrop-spot).sqrMagnitude<24*24)return false;
            foreach(var site in sites){
                var d=site.marker-spot;
                // Troops fan out after the first drop has been reserved. An
                // empty HQ can become an exposed lane before the phone closes.
                float clearance=IsHq(site.label)?(opening?96:52):14;
                if(d.x*d.x+d.z*d.z<clearance*clearance)return false;
            }
            return true;
        }
        bool TryDrop(){
            if(selected!=dropTicket||!CanSpawn(selected.label)||!CanDeploy(members[0])||
                SelectedRestricted||TooExpensive||OutOfStock)return false;
            bool mounted=cycleSelected||houseSelected;
            if(dropReady&&SafePad(selected.ground,PlayerTeam,true,out var risk)&&!risk&&
                (!mounted||DepartureStillOpen()))return true;
            dropReady=false;
            var lo=layout.northWest;var hi=layout.southEast;
            for(int i=0;i<144;i++){
                float u=.055f+.89f*(float)dropRandom.NextDouble(),v=.055f+.89f*(float)dropRandom.NextDouble();
                var probe=layout.World(new Vector2(Mathf.Lerp(lo.x,hi.x,u),Mathf.Lerp(lo.y,hi.y,v)));
                if(ValleyCitadel.Live&&!ValleyCitadel.Spawnable(probe,mounted))continue;
                // Prefer cover before relaxing the extra distance on busy maps.
                bool sheltered=i<108;
                if(!OffPost(probe,sheltered)||!FindGround(probe,true,out var pad)||!OffPost(pad,sheltered)||
                    !SafePad(pad,PlayerTeam,true,out var visible,preferCover:sheltered)||visible)continue;
                Vector3 towards=Frontline(pad);
                if(mounted){
                    bool free=false;
                    for(int k=0;k<8;k++){
                        var axis=Quaternion.Euler(0,45*((k+1)/2)*(k%2==0?1:-1),0)*towards;
                        if(!FitsDeparture(pad,axis)||OpenMetres(pad,axis,houseSelected,12)<10)continue;
                        heading=axis;launch=pad;free=true;break;
                    }
                    if(!free)continue;
                }
                selected.ground=pad;dropReady=true;
                Debug.Log($"NAJIN DROP kind={LaunchKind} at={pad:F2} samples={i+1}");
                return true;
            }
            return false;
        }
        void DropVoice(bool audible=true){
            if(!RandomInsertion||!dropReady)return;
            lastDrop=selected.ground;hasLastDrop=true;dropReady=false;
            if(audible&&player.sound)player.sound.NajinArrival();
        }
    }

    public sealed partial class ValleyAudio
    {
        // A separate rotation keeps an arrival from sounding exactly like
        // a hit, and leaves the next reaction and combat RNG unaffected.
        readonly AudioClip[] arriveTakes=new AudioClip[3];
        int nextArrival;
        void WarmArrivals(){
            for(int i=0;i<arriveTakes.Length;i++){
                var clip=Resources.Load<AudioClip>("Reflex/NajinArrive"+i);
                if(!clip)Debug.LogError("Missing Najin arrival "+i);
                else if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                arriveTakes[i]=clip;
            }
        }
        internal void NajinArrival(){
            if(!listener||!supportReady)return;
            var clip=arriveTakes[nextArrival];
            if(!clip)return;
            const float delay=.085f;
            var src=Impact(responses,Ear,.372f,1.25f,14,.982f,delay);
            if(!src)return;
            for(int i=0;i<responses.Length;i++)if(responses[i].source==src){
                talking[i]=null;selfRead[i]=true;break;
            }
            nextArrival=(nextArrival+1)%arriveTakes.Length;
            nextBreath=delay+clip.length/.982f+.15f;
            mine[0].until=voiceEnd=AudioSettings.dspTime+nextBreath;
            mine[0].gestureAfter=voiceEnd+.45;
            src.clip=clip;src.PlayDelayed(delay);
            if(BattleRules.Audit)Debug.Log("NAJIN ARRIVAL "+clip.name);
        }
    }
}
