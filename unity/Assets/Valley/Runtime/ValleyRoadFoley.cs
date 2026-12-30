using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Existing suspension contacts. Low to high nibble = left rear,
        // left front, right rear, right front. Eight identifies a mixed
        // gravel shelf (a loose bed with both sand and stone transients).
        int contactBanks;
        float sampleAfter,padMetres;
        bool listenToPads;
        float rollInput;
        int grainTotal,rockTotal,sandTotal,roadSamples;
        int surveyMask;
        int grainsSeen,mixedGrains,lastGrain=-1;
        uint textureSeed;
        AudioSource chipVoice;
        float untilChip;
        const int MixedBar=8;

        static int WheelBank(ValleyPlayer game,Vector3 p,RaycastHit support){
            var map=game.world.Map;
            if(map.RiverAbove(p+Vector3.up*.02f))return 7;
            if(!support.collider)return 3; // dry, continuous stair gauge
            string bank=null;
            if(support.collider.TryGetComponent<ValleySurface>(out var finish))bank=finish.bank;
            if(bank=="outdoorGravel")return MixedBar;
            if(bank==null||bank=="terrain"){
                bank=game.Facilities.GroundBank(p);
                // ShapeGeumsadam writes (weight,-weight) on exposed sand.
                // Read only collision triangles from the selected suspension
                // support. The bridge and the rock above it stay distinct.
                if(bank=="dirtLeaf"&&p.y<map.WaterLevel(p)+.54f){
                    var uv=support.collider is MeshCollider?support.textureCoord2:default;
                    if(uv.x>.21f&&uv.y<-.21f||map.RiverAbove(p-Vector3.up*.47f))return 5;
                }
            }
            return SurfaceIndex(bank);
        }
        internal static int CheckWheelBank(ValleyPlayer game,RaycastHit support)
            =>WheelBank(game,support.point,support);
        static int Bed(int raw)=>raw==MixedBar?5:raw;
        void ReadPatches(int packed){
            contactBanks=packed;
            roadSamples++;
            int sum=0;
            for(int i=0;i<16;i+=4){
                int raw=(packed>>i)&15;
                surveyMask|=1<<raw;
                sum+=1<<(3*Bed(raw));
            }
            // High speed never advances more than a small part of a wheelbase
            // between reads. Adjacent patches keep their voices across a tie.
            sampleAfter=Time.time+Mathf.Clamp(.43f/Mathf.Max(.1f,Mathf.Abs(Speed)),.025f,.14f);
            int lead=-1,other=-1,first=0,second=0;
            for(int index=2;index<=7;index++){
                int weight=(sum>>(index*3))&7;
                if(weight<=0)continue;
                if(weight>first||weight==first&&index==rollingOn){
                    other=lead;second=first;lead=index;first=weight;
                }else if(weight>second){other=index;second=weight;}
            }
            roadLead=lead;roadOther=other;leadWeight=first*.25f;otherWeight=second*.25f;
        }
        int roadLead=-1,roadOther=-1;
        float leadWeight,otherWeight;
        static readonly AudioClip[] looseHits=new AudioClip[12];
        static void CacheLooseHits(){
            if(looseHits[0])return;
            // Short, different attacks from the game's own mono contact
            // recordings. Keep stone onsets and the granular sand tails.
            // Cached at map load, no disk reads or PCM processing on a hit.
            void Group(int start,string file,float duration,float highPass,float a,float b,float c){
                var clip=Resources.Load<AudioClip>(file);
                if(!clip||clip.channels!=1)return;
                if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
                if(clip.loadState!=AudioDataLoadState.Loaded)return;
                int rate=clip.frequency;
                int n=Mathf.Min(Mathf.CeilToInt(duration*rate),clip.samples);
                var data=new float[n];
                for(int i=0;i<3;i++){
                    float time=i==0?a:i==1?b:c;
                    int begin=Mathf.Clamp(Mathf.FloorToInt(time*rate),0,clip.samples-n);
                    if(!clip.GetData(data,begin))continue;
                    float low=0,peak=0,ratio=1-Mathf.Exp(-Mathf.PI*2*highPass/rate);
                    for(int j=0;j<n;j++){
                        float x=data[j];
                        low+=ratio*(x-low);
                        float ramp=Mathf.Min(1f,j/(.0018f*rate))*Mathf.Min(1f,(n-1-j)/(.019f*rate));
                        data[j]=(x-low)*ramp;
                        peak=Mathf.Max(peak,Mathf.Abs(data[j]));
                    }
                    if(peak<.0005f)continue;
                    float level=.64f/peak;
                    for(int j=0;j<n;j++)data[j]*=level;
                    var take=AudioClip.Create("Wheel contact "+(start+i),n,1,rate,false);
                    take.SetData(data,0);looseHits[start+i]=take;
                }
            }
            Group(0,"GritSoil",.105f,387,.039f,.169f,.27f);
            Group(3,"GritSand",.126f,633,.014f,.137f,.277f);
            Group(6,"ValleyEffects/roadCrawl-2",.101f,513,.252f,.438f,.559f);
            Group(9,"ValleyEffects/rock-contact",.074f,271,0,.0047f,.0124f);
        }

        float GrainRandom(){
            if(textureSeed==0)textureSeed=(uint)(GetEntityId().GetHashCode()|1);
            textureSeed=unchecked(textureSeed*1664525u+1013904223u);
            return (textureSeed>>8)*(1f/16777216f);
        }
        void ContactGrain(float distance,float speed,float cabin,float load,bool close,int forced){
            if(!close||speed<.09f||distance<=0||contactBanks==0&&forced<0)return;
            untilChip-=distance;
            if(untilChip>0||chipVoice&&chipVoice.isPlaying)return;
            // Keep a minimum spacing, even when an update spans several
            // pads. A stationary powered rotor cannot chew fresh gravel.
            int side=GrainRandom()<.5f?0:1;
            int front=(Speed>=0)==(GrainRandom()<.68f)?1:0;
            int raw=forced>=0?forced:(contactBanks>>(8*side+4*front))&15;
            int bank=raw==MixedBar?((++mixedGrains&1)!=0?4:5):raw;
            float step=bank switch{3=>4.28f,4=>.83f,5=>.63f,2=>1.41f,_=>.25f};
            untilChip=step*(.55f+.91f*GrainRandom())*(tracks?.83f:1.13f)/(1+.29f*load);
            if(bank is not (2 or 3 or 4 or 5))return;
            int kind=bank==5?3:bank==2?0:GrainRandom()<.49f?6:9;
            int clip=kind+(int)(GrainRandom()*3);
            if(clip==lastGrain)clip=kind+(clip-kind+1)%3;
            if(!looseHits[clip])return;
            lastGrain=clip;
            if(!chipVoice){
                chipVoice=Node(transform,"Contact under wheel",default).gameObject.AddComponent<AudioSource>();
                chipVoice.playOnAwake=false;chipVoice.dopplerLevel=0;
                chipVoice.priority=126;chipVoice.spread=12;
                ValleyAudio.Space(chipVoice,17);
            }
            chipVoice.transform.localPosition=new Vector3(side==0?-.806f:.806f,.04f,front==0?-1.38f:1.38f);
            float size=bank switch{3=>.082f,4=>.253f,5=>.197f,_=>.126f};
            chipVoice.clip=looseHits[clip];
            chipVoice.spatialBlend=1-.53f*cabin;
            chipVoice.volume=size*(.58f+.4f*rollPhase+.32f*load)*(tracks?1.06f:.97f)*(1-.24f*cabin)*(.72f+GrainRandom()*.42f);
            chipVoice.pitch=(tracks?.805f:.94f)+.29f*GrainRandom()+.125f*Mathf.Clamp01(speed/12);
            chipVoice.Play();
            grainsSeen|=1<<clip;grainTotal++;
            if(bank==4)rockTotal++;
            if(bank==5)sandTotal++;
        }
    }
}
