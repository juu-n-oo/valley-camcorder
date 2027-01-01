using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Local dirt follows a spawned actor. Drying alone does not clean the surface.
    internal struct FieldFinish
    {
        internal float wet,dust,mud,charred,fire,sand;
        float dripTime;
        internal float Grit=>Mathf.Clamp01(dust+mud);
        internal void Advance(float dt,float speed,bool rain,bool wash,bool outdoors,bool prone,bool sandy=false)
        {
            float oldDust=dust;
            if(wash||rain){
                wet=Mathf.MoveTowards(wet,1,dt*(wash?2.8f:.056f));
                dripTime=2.4f;
            }else if(wet>0){
                float drying=Mathf.Max(0,dt-dripTime);
                dripTime=Mathf.Max(0,dripTime-dt);
                wet=Mathf.MoveTowards(wet,0,drying*.013f);
            }
            if(wash){
                // A splash puts out a flame immediately but cannot wash off packed mud in a frame.
                dust=Mathf.MoveTowards(dust,0,dt*.084f);
                mud=Mathf.MoveTowards(mud,0,dt*.046f);
                fire=0;
            }else if(outdoors){
                // Integrate rubbing distance, not time spent standing near the ground.
                float travel=dt*Mathf.Clamp(speed-.08f,0,6);
                float load=travel*(prone?.0027f:.00072f);
                float convert=Mathf.Min(dust,dt*wet*.036f);
                dust=Mathf.Min(1-mud,dust-convert+load*(1-wet));
                mud=Mathf.Min(1-dust,mud+convert+load*wet*1.55f);
            }
            // Sand belongs to the dry fraction. Preserve it after leaving the bank.
            if(dust<oldDust)sand*=dust/oldDust;
            else if(sandy)sand+=dust-oldDust;
            if(fire>0){
                charred=Mathf.Min(1,charred+.19f*dt);
                fire=Mathf.Max(0,fire-dt*(1+wet*3));
            }
        }
        internal void Brace(float distance){
            dust=Mathf.Min(1-mud,dust+distance*.0062f*(1-wet));
        }
        internal float Stroke(float phase)
        {
            float drag=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.93f,Grit));
            float hold=Mathf.Max(1-Mathf.Abs(phase-.29f)*11,1-Mathf.Abs(phase-.73f)*9);
            return 1-drag*(.20f+.70f*Mathf.SmoothStep(0,1,hold));
        }
    }

    internal sealed partial class ValleyExposure : MonoBehaviour
    {
        ValleyPlayer owner;
        ValleyWeather weather;
        bool Spray(Vector3 point,float radius)=>owner.Facilities.Sprayed(point,radius)||
            weather&&ValleyWeather.Storm&&weather.UnderRunoff(point,radius);
        ValleyCharacterDemo actor;
        bool infantry,local;
        Transform anchor;
        Vector3 last;
        float next,elapsed,burnTick,contactAt;
        static readonly HashSet<ValleyExposure> people=new();
        readonly RaycastHit[] barriers=new RaycastHit[16];
        bool Alive=> (actor?actor.Health:owner.Health)>0;
        bool Sheltered=>local?owner.Car!=null:actor&&actor.armor;
        void OnEnable(){if(infantry)people.Add(this);}
        void OnDisable(){
            people.Remove(this);
            if(owner&&owner.sound&&surface.fire>0)owner.sound.FireBed(this,Vector3.zero,false);
            if(flame)flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        internal FieldFinish surface;
        FieldFinish lower,upper;
        internal FieldFinish HairSurface=>upper;
        internal float LowerWet=>lower.wet;
        float height=1,waterline;
        // Relative high water mark and retained film. Keep them with the actor
        // as it moves onto a bank; a damp sole must not also darken the knee.
        float crest,film,residual,recent;
        static readonly int Tide=Shader.PropertyToID("_FieldTide");
        readonly float[] putAway=new float[ValleyEagle.LastField+1];
        int previousSlot=-1,rubFrame=-1;
        float wallDistance,tipRadius;
        Vector3 tipPoint;
        readonly FieldFinish[] guns=new FieldFinish[ValleyEagle.LastField+1],tips=new FieldFinish[ValleyEagle.LastField+1];
        ValleyMelee Close=>local?owner.melee:actor?actor.melee:null;
        int slot=>Close is {Active:true} melee?melee.id:local?Mathf.Clamp(owner.Equipment.Selected,0,ValleyEagle.LastField):0;
        internal void Rub(Vector3 normal,Vector3 velocity){
            if(rubFrame==Time.frameCount)return;
            rubFrame=Time.frameCount;
            float tangent=Vector3.ProjectOnPlane(velocity,normal).magnitude;
            wallDistance+=Mathf.Clamp(tangent-.12f,0,6)*Mathf.Min(Time.deltaTime,.045f);
        }

        internal float Stroke(float phase)=>guns[slot].Stroke(phase);
        internal float GunDirt=>guns[slot].Grit;
        internal FieldFinish GunFinish=>guns[slot];
        readonly List<Renderer> parts=new();
        MaterialPropertyBlock block;
        void Awake()=>block=new MaterialPropertyBlock();
        static readonly int Coat=Shader.PropertyToID("_FieldCoat"),Type=Shader.PropertyToID("_FieldType");
        static readonly int Lower=Shader.PropertyToID("_FieldLower"),Upper=Shader.PropertyToID("_FieldUpper");
        static Shader lit;

        // Converting the first wet material during play waited for the entire
        // asynchronous equipment queue. Keep this small shader resident before
        // any scene starts loading the heavy weapon prefabs.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void PrimeFinish()
        {
            double start=Time.realtimeSinceStartupAsDouble;
            lit=Resources.Load<Shader>("FieldFinish");
            if(!lit)Debug.LogError("Missing FieldFinish shader");
            else if(Debug.isDebugBuild||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--match-entry")>=0)
                Debug.Log($"FIELD FINISH resident={(Time.realtimeSinceStartupAsDouble-start)*1000:F2}ms");
        }
        enum FinishMode : byte { Ignore, Convert, Colour, Face }
        static readonly Dictionary<Shader,FinishMode> shaderModes=new(16);
        static FinishMode Mode(Shader shader){
            // Shader.name allocates a fresh managed string. Classify the shared
            // shader once, rather than reading its name for every limb and part.
            if(shaderModes.TryGetValue(shader,out var result))return result;
            result=shader.name switch{
                "Universal Render Pipeline/Lit"=>FinishMode.Convert,
                "Valley/Najin Face22"=>FinishMode.Face,
                "Valley/Field Finish" or "Valley/Yunmi Ink" or "Valley/Weathered Surface" or "Valley/School Ink"=>FinishMode.Colour,
                _=>FinishMode.Ignore
            };
            shaderModes.Add(shader,result);
            return result;
        }
        List<Renderer> loose;
        void AppendLoose(Transform root){
            loose??=new List<Renderer>(64);
            root.GetComponentsInChildren(false,loose);
            parts.AddRange(loose);
            loose.Clear();
        }
        readonly Dictionary<Material,Material> paints=new();
        ParticleSystem flame;
        internal static ValleyExposure Bind(ValleyPlayer player,Component item,bool soldier=false)
        {
            var unit=item.GetComponent<ValleyExposure>()??item.gameObject.AddComponent<ValleyExposure>();
            unit.weather=player.GetComponent<ValleyWeather>();unit.owner=player;unit.actor=item as ValleyCharacterDemo;
            unit.local=item==player;unit.infantry=soldier;
            unit.anchor=item.transform;
            if(soldier&&unit.isActiveAndEnabled)people.Add(unit);
            unit.ResetFinish();
            // Keep the first weather samples of a newly spawned platoon out of lockstep.
            // Ignite resets next to zero immediately.
            if(!unit.local)unit.next=.007f*(unit.GetEntityId().GetHashCode()&31);
            return unit;
        }
        Vector3 Point=>actor?actor.Position:local&&owner.BicycleFall&&owner.BicycleFall.Hips?
            owner.BicycleFall.Hips.position-Vector3.up*.15f:anchor.position;
        internal void ResetFinish()
        {
            if(owner&&owner.sound&&surface.fire>0)owner.sound.FireBed(this,Vector3.zero,false);
            bool dirty=surface.charred>0||surface.fire>0||surface.wet+surface.Grit+lower.wet+lower.Grit+upper.wet+upper.Grit>0||previousSlot>=0;
            last=Point;surface=lower=upper=default;waterline=crest=film=residual=recent=0;
            wallDistance=tipRadius=0;
            previousSlot=-1;System.Array.Clear(putAway,0,putAway.Length);
            System.Array.Clear(guns,0,guns.Length);System.Array.Clear(tips,0,tips.Length);
            burnTick=elapsed=next=contactAt=0;
            if(dirty)Paint();
            if(flame)flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        internal void Ignite()
        {
            if(!infantry||!Alive||surface.wet>.74f||local&&owner.PhoneActive||surface.fire>0)return;
            surface.fire=ValleyWeather.Storm?1.4f:8;
            if(owner&&owner.sound)owner.sound.Reaction(Point+Vector3.up*.83f,actor,12,true);
            burnTick=elapsed=next=0;
            contactAt=Time.time+.45f;
        }
        void Spread(Vector3 p){
            if(Sheltered||Time.time<contactAt)return;
            contactAt=Time.time+.18f;
            var from=p+Vector3.up*(local&&owner.Prone?.21f:.65f);
            foreach(var other in people){
                if(!other||other==this||other.owner!=owner||other.surface.fire>0||!other.Alive||other.Sheltered)continue;
                var delta=other.Point+Vector3.up*(other.local&&owner.Prone?.21f:.65f)-from;
                if(delta.sqrMagnitude>.72f*.72f)continue;
                int n=Physics.RaycastNonAlloc(from,delta.normalized,barriers,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool blocked=n==barriers.Length;
                for(int i=0;i<n&&!blocked;i++){
                    var t=barriers[i].collider.transform;
                    blocked=!t.IsChildOf(anchor)&&!t.IsChildOf(other.anchor);
                }
                if(!blocked)other.Ignite();
            }
        }
        void Update()
        {
            using var entryAudit=ValleyEntryReview.Measure(5);
            if(!owner||!owner.StrategicView||!owner.StrategicView.RunningSession||owner.Paused||Time.deltaTime<=0)return;
            elapsed+=Time.deltaTime;
            if(elapsed<next){
                if(surface.fire<=0)return;
                // Stop the fire on contact, even between surface updates.
                var at=Point;
                if(Sheltered||(!owner.world.Map.RiverAbove(at+Vector3.up*.08f)&&!Spray(at+Vector3.up*.68f,.32f)))return;
            }
            float dt=elapsed;elapsed=0;
            var p=Point;
            bool near=(owner.view.transform.position-p).sqrMagnitude<100*100;
            next=surface.fire>0?.12f:local?.18f:near?.46f:1.15f;
            float speed=(p-last).magnitude/Mathf.Max(.001f,dt);last=p;
            bool inside=infantry&&(local?owner.Car!=null:actor&&actor.armor);
            bool outdoors=!inside&&!owner.Facilities.UnderBuildingRoof(p+Vector3.up*.8f);
            bool rain=outdoors&&ValleyWeather.Storm;
            var map=owner.world.Map;
            bool burning=surface.fire>0;
            bool crawl=local?owner.Prone:actor&&actor.RubbingGround;
            bool riding=infantry&&(local?owner.Bicycle!=null:actor&&actor.patrolBike);
            bool swim=infantry&&(local?owner.Swimming:actor&&actor.Swimming);
            height=infantry?(crawl?.34f:1.04f):1.38f;
            // Query the water column once, including a closed bathroom or its flooded hall.
            float depth=0;
            if(!inside){
                if(map.RiverAbove(p+Vector3.up*.022f))depth=map.WaterLevel(p)-p.y;
                else if(!outdoors)depth=owner.Facilities.InteriorDepth(p);
            }
            float rad=infantry?.25f:.74f;
            bool stream=!inside&&Spray(p+Vector3.up*(height*.49f),height*.53f+rad);
            bool feet=depth>.022f||stream&&Spray(p+Vector3.up*(height*.14f),rad);
            bool trunk=depth>height*.42f||stream&&Spray(p+Vector3.up*(height*.59f),rad);
            bool head=depth>height*.82f||stream&&Spray(p+Vector3.up*(height*.91f),rad);
            bool wash=feet||trunk||head;
            bool grounded=!infantry||(local?owner.DirtContact:actor&&actor.DirtContact);
            float rubbing=!grounded||swim||riding||speed>24?0:speed;
            AdvanceCloth(dt,rubbing,rain,outdoors,crawl,depth,stream,feet,trunk,head);
            if(infantry){
                var melee=Close;
                bool close=melee!=null&&melee.Active&&melee.root;
                var muzzle=close?melee.Tip:local?owner.Equipment.WashPoint:actor.patrolEagle!=null?actor.patrolEagle.Muzzle:actor.FieldGun?actor.FieldGun.position:p+Vector3.up*.91f;
                bool drawn=close||(local?owner.Equipment.Visible:actor.FieldGun&&actor.FieldGun.gameObject.activeInHierarchy);
                var grip=close?melee.root:local?owner.hands?.CurrentRight?.frame:actor.FieldGun;
                bool valid=drawn&&!inside&&(muzzle-p).sqrMagnitude<9;
                bool Touch(Vector3 at)=>map.RiverAbove(at)||Spray(at,.12f)||!outdoors&&owner.Facilities.InteriorDepth(at)>0;
                bool washed=valid&&Touch(muzzle);
                var receiver=grip&&(grip.position-p).sqrMagnitude<9?grip.position:muzzle;
                bool handleWashed=valid&&(receiver==muzzle?washed:Touch(receiver));
                tipPoint=muzzle;
                tipRadius=valid?Vector3.Distance(receiver,muzzle):0;
                bool sandy=outdoors&&drawn&&(owner.Facilities.GroundBank(p) is "sand" or "riverSand");
                int key=slot;
                if(key!=previousSlot){
                    if(previousSlot>=0)putAway[previousSlot]=Time.time;
                    if(putAway[key]>0){
                        float stored=Mathf.Max(0,Time.time-putAway[key]-dt);
                        guns[key].Advance(stored,0,false,false,false,false);
                        tips[key].Advance(stored,0,false,false,false,false);
                    }
                    previousSlot=key;
                }
                // A clean, raised gun doesn't rub on the ground just because its owner walks.
                // Use the existing handle and muzzle samples. No additional physics queries.
                float handleContact=valid?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.052f,receiver.y-p.y)):0;
                float endContact=valid?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.052f,muzzle.y-p.y)):0;
                guns[key].Advance(dt,handleContact*rubbing,rain&&drawn,handleWashed,outdoors&&drawn,crawl,sandy);
                tips[key].Advance(dt,endContact*rubbing,rain&&drawn,washed,outdoors&&drawn,crawl,sandy);
                if(wallDistance>0){
                    if(!trunk)surface.Brace(wallDistance);
                    if(local&&drawn&&owner.Equipment.AtCover&&!washed)tips[key].Brace(wallDistance);
                    wallDistance=0;
                }
                Burn(dt,p,wash,burning);
            }
            if(local||near||burning||surface.fire>0)Paint();
        }
        void AdvanceCloth(float dt,float rubbing,bool rain,bool outdoors,bool crawl,float depth,bool stream,bool feet,bool trunk,bool head){
            waterline=depth;
            if(rain||stream){
                // Both can wet fabric above the waterline. Keep the individual bands.
                crest=film=residual=recent=0;
            }else if(depth>.022f){
                if(crest==0)residual=Mathf.Max(lower.wet,Mathf.Max(surface.wet,upper.wet));
                recent=Mathf.Clamp01(depth/height);
                crest=Mathf.Max(crest,recent);
            }
            lower.Advance(dt,rubbing,rain,feet,outdoors,crawl);
            surface.Advance(dt,rubbing*(crawl?1:.35f),rain,trunk,outdoors,crawl);
            upper.Advance(dt,rubbing*(crawl?.45f:.10f),rain,head,outdoors,crawl);
            if(crest>0){
                film=recent>crest-.014f?lower.wet:Mathf.MoveTowards(film,0,dt*.013f);
                if(film<=0){crest=recent;film=lower.wet;}
                residual=Mathf.MoveTowards(residual,0,dt*.013f);
                if(film<=0)crest=residual=recent=0;
            }
        }
        void EndFire(){
            if(owner&&owner.sound&&flame&&flame.isPlaying)owner.sound.FireBed(this,Vector3.zero,false);
            surface.fire=burnTick=0;
            if(flame&&flame.isPlaying)flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        void Burn(float dt,Vector3 p,bool wash,bool burning)
        {
            if(wash){if(burning)surface.wet=Mathf.Max(surface.wet,.8f);EndFire();return;}
            if(!Alive){if(burning)surface.charred=1;EndFire();return;}
            if(!burning&&!Sheltered&&surface.wet<.65f&&owner.Facilities.NearFlame(p))Ignite();
            if(surface.fire<=0){EndFire();return;}
            Spread(p);
            if(!flame){
                flame=owner.Facilities.AtmosphereParticles(p,"Smouldering fabric",ValleyMapInteractions.ParticleLook.Flame,true,
                    .14f,.38f,.08f,.29f,.28f,.84f,-.08f,Color.white,23);
                flame.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
                var shape=flame.shape;shape.radius=.13f;shape.angle=14;
            }
            flame.transform.position=p+Vector3.up*(local&&owner.Prone?.21f:.73f);
            if(!flame.isPlaying)flame.Play();
            owner.sound.FireBed(this,flame.transform.position,true);
            if(burning)burnTick+=dt;
            while(burnTick>=.5f){
                burnTick-=.5f;
                if(actor)actor.FabricDamage();else owner.FireDamage(8);
                if(!Alive){surface.charred=1;EndFire();break;}
            }
        }
        // Standalone flood review only. Hold pose and accelerate the same accumulation and wash.
        internal void ReviewSurface(int stage){
            if(stage==0)ResetFinish();
            float dt=stage==0?360:stage==1?22:stage==2?1:23;
            surface.Advance(dt,4,stage==1,stage>=2,true,false);
            lower=upper=surface;
            guns[slot].Advance(dt,4,stage==1,stage>=2,true,false);
            tips[slot]=guns[slot];
            Paint();
        }
        void Paint()
        {
            float groundY=Point.y;
            var low=new Vector4(lower.wet,lower.dust,lower.mud,height);
            var high=new Vector4(upper.wet,upper.dust,upper.mud,waterline);
            var tide=new Vector4(crest,film,residual,recent);
            anchor.GetComponentsInChildren(false,parts);
            Transform leftShoe=null,rightShoe=null;
            if(local&&owner.BicycleFall&&!owner.BicycleFall.transform.IsChildOf(anchor))
                AppendLoose(owner.BicycleFall.transform);
            if(local&&owner.GetComponent<ValleyNajin>() is ValleyNajin rig&&rig.FieldBody){
                if(!rig.FieldBody.IsChildOf(anchor))AppendLoose(rig.FieldBody);
                rig.ShoeRoots(out leftShoe,out rightShoe);
            }
            var gun=Close is {Active:true} melee?melee.root:local?owner.Equipment.PresentationRoot:actor?actor.FieldGun:null;
            int key=slot;
            var tip=tips[key];
            bool distinct=tipRadius>.06f&&(Mathf.Abs(tip.wet-guns[key].wet)+Mathf.Abs(tip.Grit-guns[key].Grit)>.005f);
            if(local&&gun&&!gun.IsChildOf(anchor))AppendLoose(gun);
            foreach(var part in parts){
                if(!part||!part.enabled||!(part is MeshRenderer||part is SkinnedMeshRenderer))continue;
                var mat=part.sharedMaterial;
                if(!mat||mat.renderQueue>2500)continue;
                var mode=Mode(mat.shader);
                if(mode==FinishMode.Ignore)continue;
                if(mode==FinishMode.Convert){
                    if(mat.IsKeywordEnabled("_EMISSION"))continue;
                    if(!lit)lit=Resources.Load<Shader>("FieldFinish");
                    if(!paints.TryGetValue(mat,out var copy)){
                        copy=new Material(mat){shader=lit};paints.Add(mat,copy);
                    }
                    part.sharedMaterial=copy;
                }
                bool weapon=gun&&part.transform.IsChildOf(gun);
                var state=weapon?guns[key]:surface;
                // The face stamp controller uses a material-indexed block.
                // Preserve the eye, mouth and brow textures when syncing
                // the neckline with the skin immediately below it.
                if(mode==FinishMode.Face)part.GetPropertyBlock(block,0);
                else part.GetPropertyBlock(block);
                var coat=new Vector4(state.wet,state.dust,state.mud,state.charred);
                var kind=new Vector4(weapon?3:infantry?1:2,state.fire>0?1:0,groundY,local?1:0);
                block.SetVector(Coat,coat);block.SetVector(Type,kind);
                if(!weapon){block.SetVector(Lower,low);block.SetVector(Upper,high);block.SetVector(Tide,tide);}
                else if(distinct){
                    // Bind in renderer space so the wet front follows a fast turn between samples.
                    block.SetVector(Lower,new Vector4(tip.wet,tip.dust,tip.mud,1/tipRadius));
                    block.SetVector(Upper,part.transform.InverseTransformPoint(tipPoint));
                }else block.SetVector(Lower,Vector4.zero);
                if(mode==FinishMode.Face){part.SetPropertyBlock(block,0);continue;}
                part.SetPropertyBlock(block);
                // The two individually dyed shoe materials override the renderer block.
                if(local&&part is SkinnedMeshRenderer&&part.transform.parent is Transform parent&&
                    (parent==leftShoe||parent==rightShoe)){
                    for(int i=0;i<2;i++){
                        part.GetPropertyBlock(block,i);
                        block.SetVector(Coat,coat);block.SetVector(Type,kind);
                        block.SetVector(Lower,low);block.SetVector(Upper,high);block.SetVector(Tide,tide);
                        part.SetPropertyBlock(block,i);
                    }
                }
            }
        }
        void OnDestroy(){
            foreach(var mat in paints.Values)Destroy(mat);
            if(flame)Destroy(flame.gameObject);
        }
    }

    internal sealed partial class ValleyMapInteractions
    {
        readonly List<(Vector3 at,Vector3 velocity)> leaks=new();
        internal bool NearFlame(Vector3 p)
        {
            foreach(var front in fronts)if((front.root-p).sqrMagnitude<1.85f)return true;
            foreach(var (flame,scale) in burningEmitters)
                if(flame&&flame.isPlaying&&(flame.transform.position-p-Vector3.up*.6f).sqrMagnitude<1.6f)return true;
            return false;
        }
        internal float InteriorDepth(Vector3 point){
            // Reuse the spill mesh footprint, so a wall or a floor does not leak wetness.
            foreach(var pool in pools){
                if(!pool.room||pool.wet+pool.spread<=0)continue;
                var p=pool.room.InverseTransformPoint(point);
                if(p.y<-.08f||p.y>.75f||p.x<.065f||p.x>pool.width-2.92f||p.z<.06f-pool.depth||p.z> -1.47f)continue;
                bool bath=p.x<=1.885f&&p.z<2.27f-pool.depth;
                bool gap=p.x>1.885f&&p.x<2.01f&&p.z<2.8f-pool.depth;
                if(gap&&(!pool.Open||Mathf.Abs(p.z+pool.depth-1.24f)>.47f))return 0;
                float level=bath?pool.Head:gap?(pool.Head+pool.Hall)*.5f:pool.Hall;
                return Mathf.Max(0,level-p.y);
            }
            return 0;
        }
        internal void ReviewSpray(Vector3 point)=>leaks.Add((point,Vector3.down));
        internal bool Sprayed(Vector3 p,float radius){
            foreach(var r in responses){
                if(r.site.sprinklers==null||r.jets.Count==0)continue;
                foreach(var s in r.site.sprinklers){
                    var d=ValleyManifest.Point(s.at)-p;
                    if(d.y<0||p.y<s.bottom-.05f)continue;
                    float spread=radius+s.spread*d.y/Mathf.Max(.45f,d.y+p.y-s.bottom);
                    if(d.x*d.x+d.z*d.z<spread*spread)return true;
                }
            }
            foreach(var pipe in leaks){
                if((p-pipe.at).sqrMagnitude>100)continue;
                for(float t=0;t<=1.4f;t+=.065f)
                    if((p-pipe.at-pipe.velocity*t-Physics.gravity*(.575f*t*t)).sqrMagnitude<Mathf.Pow(radius+.12f+t*.2f,2))return true;
            }
            return false;
        }
    }

    public sealed partial class ValleyPlayer
    {
        internal ValleyExposure exposure;
        internal bool DirtContact=>body&&body.enabled&&body.isGrounded;
        internal float StrokeSpeed(float phase)=>exposure?exposure.Stroke(phase):1;
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal bool DirtContact=>!armor&&!InTransit&&hurdleTime<=0&&(!Fallen||physicalBones[1]&&Mathf.Abs(physicalBones[1].linearVelocity.y)<.6f);
        internal bool RubbingGround=>Fallen||lowAim>.5f&&attackEntry.dive;
        internal ValleyExposure exposure;
        internal Transform FieldGun=>patrolEagle!=null?patrolEagle.root:matchProp;
        internal void FabricDamage(){
            healthExact=Mathf.Max(0,healthExact-8);
            if(Health<=0&&!Fallen)Fall(Position+Vector3.up,Vector3.up);
        }
    }
}
