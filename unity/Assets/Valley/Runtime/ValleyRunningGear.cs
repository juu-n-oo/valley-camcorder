using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Physical end stations from the fitted FBX. Rail() rescales straight
        // distances, NOT a radius: the end wraps must remain circular.
        const int Pins=44;
        const float padDepth=.045f;
        float beltRadius,returnRadius,frontSprocket,rearSprocket,pinPitch,roller;
        float seenLeft=float.NaN,seenRight=float.NaN;
        int FitRunningGear(HouseKit kit){
            if(!tracks)return kit.hull==5?3:2;
            var dims=LoadShell("H"+kit.hull+"T")?.s;
            frontSprocket=dims?[0]??1.2f;rearSprocket=dims?[1]??-1.2f;
            float axis=frontSprocket-rearSprocket;
            // Lowest point of the five skirts within the swept pad bands:
            // H1 .470, H2 .473, H3 .476, H4 .426, H5 .472 (local units).
            beltRadius=kit.hull==4?.154f:.173f;
            returnRadius=beltRadius+padDepth;
            pinPitch=(axis*2+2*Mathf.PI*beltRadius)/Pins;
            roller=(beltRadius-.0345f)/(kit.hull is 2 or 5?.379f:.366f);
            return Mathf.Max(6,1+Mathf.FloorToInt(axis/((beltRadius-.0345f)*2+.014f)));
        }
        void LayBelts(){
            if(!tracks||links.Count==0||leftRun==seenLeft&&rightRun==seenRight)return;
            seenLeft=leftRun;seenRight=rightRun;
            float length=frontSprocket-rearSprocket,r=beltRadius,arc=Mathf.PI*r;
            float circumference=length*2+arc*2;
            for(int i=0;i<links.Count;i++){
                var t=links[i];
                float u=Mathf.Repeat((i%Pins)*pinPitch+(i<Pins?leftRun:rightRun),circumference);
                float z,y,a;
                if(u<length){z=rearSprocket+u;y=r;a=0;}
                else if(u<length+arc){
                    a=(u-length)/r;
                    z=frontSprocket+r*Mathf.Sin(a);y=r*Mathf.Cos(a);
                }else if(u<2*length+arc){z=frontSprocket-(u-length-arc);y=-r;a=Mathf.PI;}
                else{
                    a=(u-length*2-arc)/r+Mathf.PI;
                    z=rearSprocket+r*Mathf.Sin(a);y=r*Mathf.Cos(a);
                }
                // The narrow relief on the Blender link is on -Y. Keep it
                // outside the loop, leaving a smooth seat for the roller.
                t.SetLocalPositionAndRotation(new(t.localPosition.x,returnRadius+y,z),Quaternion.Euler(a*Mathf.Rad2Deg,0,180));
            }
        }

        static readonly string[] roadBanks={"Rubber","Treads","Loam","Paving","Granite","Drift","Planks","Swash"};
        static readonly AudioClip[] driveLayers=new AudioClip[roadBanks.Length];
        static void CacheRolling(){
            CacheLooseHits();
            for(int i=0;i<driveLayers.Length;i++)if(!driveLayers[i]){
                driveLayers[i]=Resources.Load<AudioClip>("Reflex/"+roadBanks[i]);
                if(driveLayers[i])driveLayers[i].LoadAudioData();
            }
        }
        AudioSource circulation,currentBed,oldBed;
        float rollPhase,rollClock;
        int rollingOn=-1;
        static int SurfaceIndex(string bank)=>bank switch{
            "asphalt" or "outdoorPath" or "indoorStone" or "floor" or "tile" or "concrete"=>3,
            "rock" or "stone" or "rockStair" or "outdoorStone" or "gravel"=>4,
            "sand" or "riverSand"=>5,
            "indoorWood" or "wood" or "outdoorWood" or "woodStair"=>6,
            "water" or "pool"=>7,
            _=>2
        };
        void ParkLoop(){
            if(circulation)circulation.Stop();
            if(currentBed)currentBed.Stop();
            if(oldBed)oldBed.Stop();
            if(chipVoice)chipVoice.Stop();
            listenToPads=false;contactBanks=0;
            padMetres=rollInput=sampleAfter=untilChip=0;
            rollingOn=roadLead=roadOther=-1;rollPhase=0;
        }
        AudioSource RoadLoop(){
            var v=DriveVoice(null,true,25);
            v.loop=true;v.priority=132;v.spread=28;v.volume=0;
            return v;
        }
        static void PlayBed(AudioSource voice,int bank,float amount,float speed,float modulation,float turn,float dt){
            float level=0;
            if(bank>=0&&driveLayers[bank]&&amount>0){
                if(voice.clip!=driveLayers[bank]||!voice.isPlaying){
                    voice.Stop();voice.volume=0;voice.clip=driveLayers[bank];
                    voice.time=Time.time%voice.clip.length;voice.Play();
                }
                float bite=bank switch{3=>.081f,4=>.191f,5=>.181f,6=>.127f,7=>.139f,_=>.124f};
                level=amount*bite*(1+.24f*turn);
                voice.pitch=.69f+Mathf.Min(.68f,.051f*speed)+modulation;
            }
            voice.volume=Mathf.MoveTowards(voice.volume,level,dt*1.33f);
            if(voice.isPlaying&&voice.volume==0)voice.Stop();
        }
        int drumFrame=-1;
        void RollingSound(float speed,float rpm,float cabin,bool audible,int overrideBank=-1,bool close=true){
            // --rail-review uses one isolated drum take instead of running
            // two different materials through the same sources in one frame.
            if(overrideBank>=0)drumFrame=Time.frameCount;
            else if(drumFrame==Time.frameCount)return;
            float dt=Mathf.Min(.12f,Time.deltaTime);
            if(!audible){if(rollingOn>=0||listenToPads)ParkLoop();return;}
            float belt=tracks?Mathf.Abs(Steer)*68*Mathf.Deg2Rad*(fit?.s[3]??.846f)*SizeFactor:0;
            float v=Mathf.Max(speed,belt);
            listenToPads=v>=.05f;
            float advance=ReviewDrive||overrideBank>=0?v*dt:padMetres;
            padMetres=0;
            if(v<.05f){
                if(rollingOn<0)return;
                rollPhase=Mathf.MoveTowards(rollPhase,0,dt*4);
                if(rollPhase<=0){ParkLoop();return;}
            }else rollPhase=Mathf.MoveTowards(rollPhase,Mathf.Sqrt(Mathf.InverseLerp(.03f,tracks?4.3f:6.4f,v)),dt*4);
            if(!circulation){
                circulation=RoadLoop();currentBed=RoadLoop();oldBed=RoadLoop();
                circulation.clip=driveLayers[tracks?1:0];
            }
            // A clamped test bench has no suspension pass. Its floor is
            // sampled once, not once per rendering frame.
            if(overrideBank<0&&roadLead<0&&ReviewDrive&&Floor(transform.position,out var pad,out var h)){
                int type=WheelBank(owner,pad,h);
                ReadPatches(type*0x1111);
            }
            int lead=overrideBank>=0?overrideBank:roadLead;
            int other=overrideBank>=0?-1:roadOther;
            if(lead<0)return;
            if(rollingOn!=lead){
                if(oldBed.clip==driveLayers[lead]||currentBed.isPlaying&&oldBed.volume<=currentBed.volume)
                    (currentBed,oldBed)=(oldBed,currentBed);
                rollingOn=lead;
            }
            if(circulation.clip&&!circulation.isPlaying)circulation.Play();
            rollClock+=advance;
            float turn=Mathf.Abs(Steer);
            float travel=tracks?Mathf.Max(.3f,pinPitch*SizeFactor*11):2*Mathf.PI*(fit==null?.367f:fit.s[2])*SizeFactor;
            float cycle=Mathf.Repeat(rollClock/travel,1)*Mathf.PI*2;
            float pressure=Mathf.Clamp01(effort*.91f+.26f*turn);
            rollInput=Mathf.MoveTowards(rollInput,pressure,dt*5.9f);
            float pulse=Mathf.Sin(cycle)*.064f+Mathf.Sin(rollClock*6.17f)*.031f;
            float modulation=.013f*Mathf.Sin(rollClock*5.7f)+.009f*Mathf.Sin(rollClock*12.2f);
            float heard=rollPhase*(1-.29f*cabin);
            circulation.spatialBlend=currentBed.spatialBlend=oldBed.spatialBlend=1-.86f*cabin;
            circulation.volume=(tracks?.205f+.109f*rollInput:.127f+.082f*rollInput)*heard*
                               (rollingOn==7?.29f:1)*(1+pulse);
            circulation.pitch=Mathf.Clamp(.537f+(tracks?.091f:.061f)*v+.114f*rpm+.125f*rollInput+modulation,.51f,1.78f);
            float share=overrideBank>=0?1:Mathf.Sqrt(leadWeight);
            PlayBed(currentBed,lead,heard*share,v,modulation,turn,dt);
            PlayBed(oldBed,other,heard*Mathf.Sqrt(otherWeight),v,-modulation,turn,dt);
            ContactGrain(advance,v,cabin,rollInput,close,overrideBank);
        }
    }
}
