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
            for(int i=0;i<driveLayers.Length;i++)if(!driveLayers[i]){
                driveLayers[i]=Resources.Load<AudioClip>("Reflex/"+roadBanks[i]);
                if(driveLayers[i])driveLayers[i].LoadAudioData();
            }
        }
        AudioSource circulation,currentBed,oldBed;
        float rollPhase,rollClock,nextGround;
        int rollingOn=-1;
        int SurfaceAtWheel(Vector3 pos){
            if(owner.world.Map.RiverAbove(pos+Vector3.up*.02f))return 7;
            string name=owner.Facilities.GroundBank(pos);
            int count=Physics.RaycastNonAlloc(pos+Vector3.up*.45f,Vector3.down,samples,.96f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float closest=.96f;
            for(int i=0;i<count;i++){
                var h=samples[i];var c=h.collider;
                if(h.distance>=closest||h.normal.y<.54f||Self(c)||c is CharacterController)continue;
                if(!c.TryGetComponent<ValleySurface>(out var finish))continue;
                closest=h.distance;
                if(finish.bank is not (null or "terrain"))name=finish.bank;
            }
            return SurfaceIndex(name);
        }
        static int SurfaceIndex(string bank)=>bank switch{
            "asphalt" or "outdoorPath" or "indoorStone" or "floor" or "tile"=>3,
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
            rollingOn=-1;rollPhase=0;
        }
        void RollingSound(float speed,float rpm,float cabin,bool audible,int overrideBank=-1){
            float dt=Mathf.Min(.12f,Time.deltaTime);
            float v=speed+(tracks?Mathf.Abs(Steer)*.55f:0);
            if(!audible||v<.05f){
                if(rollingOn<0)return;
                rollPhase=Mathf.MoveTowards(rollPhase,0,dt*4);
                if(rollPhase<=0||!audible){ParkLoop();return;}
            }else rollPhase=Mathf.MoveTowards(rollPhase,Mathf.InverseLerp(.03f,tracks?4.3f:6.4f,v),dt*3.8f);
            AudioSource Loop(){
                var a=DriveVoice(null,true);a.loop=true;a.priority=132;a.maxDistance=25;
                a.spread=28;a.volume=0;return a;
            }
            if(!circulation){
                circulation=Loop();currentBed=Loop();oldBed=Loop();
                circulation.clip=driveLayers[tracks?1:0];
            }
            if(rollingOn<0||Time.time>=nextGround||overrideBank>=0){
                nextGround=Time.time+Mathf.Lerp(.22f,.085f,rollPhase);
                var sample=transform.TransformPoint(.38f*Steer,0,Speed>=0?.97f:-.97f);
                int type=overrideBank>=0?overrideBank:SurfaceAtWheel(sample);
                if(type!=rollingOn){
                    (currentBed,oldBed)=(oldBed,currentBed);
                    rollingOn=type;
                    currentBed.Stop();currentBed.volume=0;currentBed.clip=driveLayers[type];
                    if(currentBed.clip){currentBed.time=Time.time%.94f;currentBed.Play();}
                }
            }
            if(circulation.clip&&!circulation.isPlaying)circulation.Play();
            rollClock+=v*dt;
            float turn=Mathf.Abs(Steer);
            float modulation=.016f*Mathf.Sin(rollClock*5.7f)+.009f*Mathf.Sin(rollClock*12.2f);
            float heard=rollPhase*(1-.32f*cabin);
            circulation.spatialBlend=currentBed.spatialBlend=oldBed.spatialBlend=1-.86f*cabin;
            circulation.volume=(tracks?.24f:.153f)*heard*(rollingOn==7?.31f:1);
            circulation.pitch=Mathf.Clamp(.54f+.078f*v+.16f*rpm+modulation,.51f,1.57f);
            oldBed.volume=Mathf.MoveTowards(oldBed.volume,0,dt*1.12f);
            if(oldBed.isPlaying&&oldBed.volume==0)oldBed.Stop();
            float bite=rollingOn switch{3=>.086f,4=>.177f,5=>.157f,7=>.129f,_=>.117f};
            currentBed.volume=Mathf.MoveTowards(currentBed.volume,heard*bite*(1+.25f*turn),dt*1.2f);
            currentBed.pitch=.69f+Mathf.Min(.68f,.051f*v)+modulation;
        }
    }
}
