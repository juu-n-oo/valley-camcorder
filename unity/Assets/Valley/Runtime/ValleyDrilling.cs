using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        internal readonly bool M30;
        internal bool RifleMode {get;private set;}
        // Bits 0 and 1 are the upper pair, bit 2 is the lower bore.
        internal int Live {get;private set;}
        int fired, refillMask, pocketRifle;
        int NextBore=>RifleMode?2:(Live&1)!=0?0:1;
        internal int ShotCount=>(Live&1)+((Live>>1)&1);
        internal int RifleCount=>Live>>2;
        internal int RifleReserve=>pocketRifle;
        internal float BreakAngle {get;private set;}
        Transform[] seats,empties;
        Transform latch,leaf,modeKey,cartridge,carrier,rearShoe;
        bool rearStroke;
        float rearIndex;
        float modeLift,loadTime,unlatchReach;
        readonly static Vector3 hinge=new Vector3(0,.024f,.137f);
        static Vector3 Channel(int i,float z)=>new Vector3(i==2?0:i==0?-.014f:.014f,i==2?.043f:.067f,z);
        Vector3 DrillMuzzle=>slide.TransformPoint(Channel(NextBore,.765f));
        internal int VisibleSeats=>(seats[0].gameObject.activeSelf?1:0)|(seats[1].gameObject.activeSelf?2:0)|(seats[2].gameObject.activeSelf?4:0);
        internal bool SupplyMixed(){
            int shells=Mathf.Clamp(10-(reserve-pocketRifle),0,2);
            int rifles=Mathf.Clamp(5-pocketRifle,0,1);
            pocketRifle+=rifles;reserve+=shells+rifles;
            return shells+rifles>0;
        }
        internal void SupplyDrill(){reserve+=6;pocketRifle+=2;}

        void BuildDrill(){
            foreach(var cue in new[]{"Single","Select","Eject"})clips[cue]=Resources.Load<AudioClip>("M30/"+cue);
            rearShoe=root.Find("RearShoe");latch=root.Find("Latch");modeKey=root.Find("Switch");leaf=slide.Find("Leaf");
            cartridge=Node(root,"Rifle shell");
            root.Find("Case").SetParent(cartridge,false);
            root.Find("Cap").SetParent(cartridge,false);
            seats=new Transform[3];empties=new Transform[3];
            for(int i=0;i<3;i++){
                var source=i==2?cartridge:spent;
                seats[i]=Object.Instantiate(source,slide,false);
                seats[i].localPosition=Channel(i,i==2?.074f:.109f);
                empties[i]=Object.Instantiate(source,root,false);
                empties[i].gameObject.SetActive(false);
            }
            Node(cartridge,"BB",pellet).localPosition=Vector3.forward*.062f;
            carrier=mag;
            cartridge.gameObject.SetActive(false);
        }
        void DrillHide(){
            cartridge.gameObject.SetActive(false);
            for(int i=0;i<3;i++)empties[i].gameObject.SetActive(false);
            lastPhase=0;refillMask=0;reach=unlatchReach=0;
        }
        void SelectBore(bool rifle){
            if(RifleMode==rifle)return;
            RifleMode=rifle;
            Cue("Select");
        }
        void DrillShot(Vector3 direction,ValleyCharacterDemo shooter){
            int i=NextBore;rearStroke=i==1;
            muzzleMist.transform.position=Muzzle;
            gas.transform.localPosition=Channel(i,.075f)+Vector3.up*.012f;
            if(i==2){PelletsFired++;muzzleMist.Emit(14);}
            else Scatter(direction,shooter);
            cycling=false;
            fired|=1<<i;
            Live&=~(1<<i);
            if(npc)ammo--;
        }
        void PlanDrill(){
            refillMask=0;
            int left=npc?2:reserve-pocketRifle;
            for(int i=0;i<2;i++)if((Live&(1<<i))==0&&left>0){refillMask|=1<<i;left--;}
            if((Live&4)==0&&(npc||pocketRifle>0))refillMask|=4;
            loadTime=1.17f+.735f*CountBits(refillMask);
            lastPhase=0;
        }
        static int CountBits(int bits)=>(bits&1)+((bits>>1)&1)+(bits>>2);
        void DrillPose(float gait,float dt){
            ScanVisibility();
            if(shoulderLoop)shoulderLoop.enabled=viewpoint&&viewpoint.ThirdPerson;
            if(reload>0){
                float step=dt*DragAt(reload)/loadTime;
                float finish=.32f+.51f*drillLimit/Mathf.Max(1,CountBits(refillMask));
                if(stoppingService&&retractRound){
                    reload=Mathf.Max(finish,reload-step*1.65f);
                    if(reload<=finish)retractRound=false;
                }else if(stoppingService&&reload>=finish)reload=Mathf.Min(1,Mathf.Max(.83f,reload)+step);
                else reload=Mathf.Min(stoppingService?finish:1,reload+step);
            }
            float lift=Raise(reload);
            var hip=new Vector3(.093f,-.138f+.003f*Mathf.Sin(gait),.21f);
            var p=Vector3.Lerp(hip,new Vector3(0,-.09f,.211f),aim);
            p=Vector3.Lerp(p,new Vector3(.055f,-.128f,.221f),lift);
            root.localPosition=(p+new Vector3(0,.019f,-.036f)*Kick+Vector3.down*(.29f*(1-draw)))/rigScale;
            root.localRotation=Quaternion.Euler(-5*(1-aim)-13*Kick-26*lift-22*(1-draw),-5*(1-aim)-29*lift,3*Kick+25*lift);
        }
        void DrillMotion(float dt,float t){
            if(npc&&t>0&&(lastPhase==0||t<lastPhase))PlanDrill();
            modeLift=Mathf.MoveTowards(modeLift,RifleMode?1:0,dt*6);
            // Let the selector take up a little travel before the sight lifts.
            float selectorTravel=Mathf.SmoothStep(0,1,modeLift);
            float sightTravel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.96f,modeLift));
            Pivot(leaf,new Vector3(0,.082f,.237f),88*(1-sightTravel));
            modeKey.localPosition=Vector3.forward*(.014f*selectorTravel);
            unlatchReach=Ease(t,.006f,.094f)*(1-Ease(t,.135f,.218f));
            float unlock=Ease(t,.01f,.11f)*(1-Ease(t,.89f,.98f));
            latch.localRotation=Quaternion.Euler(0,29*unlock,0);
            var pin=new Vector3(0,.076f,.063f);
            latch.localPosition=pin-latch.localRotation*pin;
            BreakAngle=54*Ease(t,.075f,.225f)*(1-Ease(t,.835f,.97f));
            Pivot(slide,hinge,BreakAngle);
            // Follow the last shot through release before reaching for the next shoe.
            bool rear=Press>.01f?rearStroke:NextBore==1&&(Live&2)!=0;
            rearIndex=Mathf.MoveTowards(rearIndex,rear?1:0,dt*9);
            Pivot(trigger,TriggerPivot(new Vector3(0,.018f,.034f)),rearStroke?0:18*Press);
            Pivot(rearShoe,new Vector3(0,.018f,.008f),rearStroke?18*Press:0);
            kick=Mathf.Max(0,kick-dt);
            if(lastPhase==0&&t>0)Cue("Latch");
            if(lastPhase<.23f&&t>=.23f&&fired!=0){
                Cue("Eject");HullsEjected+=CountBits(fired);
                for(int i=0;i<3;i++)empties[i].gameObject.SetActive((fired&(1<<i))!=0);
                fired=0;
            }
            for(int i=0;i<3;i++){
                var e=empties[i];
                if(!e.gameObject.activeSelf)continue;
                float age=(t-.23f)*loadTime;
                if(age<0||age>.39f){e.gameObject.SetActive(false);continue;}
                e.SetPositionAndRotation(seats[i].position+slide.TransformDirection(i==2?.31f:i==0?-.64f:.65f,.25f,-1.34f)*age+
                    Physics.gravity*(age*age*.5f),slide.rotation*Quaternion.Euler(573*age,391*age,0));
            }
            mag.gameObject.SetActive(false);cartridge.gameObject.SetActive(false);
            reach=0;
            int n=CountBits(refillMask),order=0;
            for(int i=0;i<3;i++){
                int bit=1<<i;
                if((refillMask&bit)==0)continue;
                float a=.32f+.51f*order++/n;
                if(!npc&&stoppingService&&order>drillLimit+(retractRound?1:0))continue;
                float phase=(t-a)*n/.51f;
                if(lastPhase<a&&t>=a)Cue("Fabric");
                if(phase>=.79f&&(Live&bit)==0){
                    Live|=bit;ammo++;Cue("Seat");
                    if(!npc){reserve--;if(i==2)pocketRifle--;}
                }
                if(phase<0||phase>=1)continue;
                carrier=i==2?cartridge:mag;
                reach=Ease(phase,0,.17f)*(1-Ease(phase,.81f,1));
                float present=Ease(phase,.14f,.58f);
                var end=seats[i].position;
                var start=root.TransformPoint(-.14f,-.078f,.052f);
                var approach=end-slide.forward*.083f;
                var arc=slide.right*(-.057f*Mathf.Sin(present*Mathf.PI));
                carrier.position=Vector3.Lerp(start,approach,present)+arc+slide.forward*(.083f*Ease(phase,.58f,.79f));
                carrier.rotation=slide.rotation*Quaternion.Euler(-42*(1-present),37*(1-present),0);
                carrier.gameObject.SetActive(phase>.12f&&phase<.79f);
            }
            for(int i=0;i<3;i++)seats[i].gameObject.SetActive(((Live|fired)&(1<<i))!=0);
            if(lastPhase<.94f&&t>=.94f)Cue("Rack");
            lastPhase=t;
            if(!npc&&t>=1){reload=lastPhase=0;refillMask=0;}
        }
        Vector3 DrillPalm(bool support,float side){
            if(!support)return root.TransformPoint(side*.018f,.012f,-.043f);
            var supportGrip=Vector3.Lerp(slide.TransformPoint(side*.014f,.031f,.233f),
                root.TransformPoint(-.039f,.073f,.052f),unlatchReach);
            return Vector3.Lerp(supportGrip,
                carrier.TransformPoint(-.021f,-.012f,carrier==mag?-.023f:.009f),reach);
        }
        Vector3[] DrillPads(bool support,float side){
            for(int i=0;i<4;i++){
                pads[i]=support?Vector3.Lerp(slide.TransformPoint(-side*.023f,i==3?.029f:.045f,i==3?.232f:.27f-.017f*i),
                    carrier.TransformPoint(.008f,-.007f,(carrier==mag?.008f:.038f)-i*.013f),reach):
                    i==0?Vector3.Lerp(trigger.TransformPoint(-.004f,.001f,.035f),rearShoe.TransformPoint(.004f,.003f,.008f),
                        Mathf.SmoothStep(0,1,rearIndex)):root.TransformPoint(i==2?-.002f:i==3?.007f:.004f,.009f-.007f*i-(i==3?.006f:i==2?.003f:0),-.012f-.016f*i);
            }
            pads[4]=support?Vector3.Lerp(slide.TransformPoint(side*.022f,.052f,.255f),
                carrier.TransformPoint(-.007f,.003f,carrier==mag?-.033f:0),reach):root.TransformPoint(-side*.018f,.04f,-.024f);
            if(support&&unlatchReach>0){
                for(int i=0;i<5;i++)pads[i]=Vector3.Lerp(pads[i],root.TransformPoint(i==4?-.02f:.006f,.08f,.014f+i*.012f),unlatchReach);
            }
            return pads;
        }
    }
}
