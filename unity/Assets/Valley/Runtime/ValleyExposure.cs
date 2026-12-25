using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // Local dirt follows a spawned actor. Drying alone does not clean the surface.
    internal struct FieldFinish
    {
        internal float wet,dust,mud,charred,fire,sand;
        internal float Grit=>Mathf.Clamp01(dust+mud);
        internal void Advance(float dt,float speed,bool rain,bool wash,bool outdoors,bool prone,bool sandy=false)
        {
            float oldDust=dust;
            wet=Mathf.MoveTowards(wet,wash||rain?1:0,dt*(wash?5:rain?.092f:.013f));
            if(wash){
                dust=Mathf.MoveTowards(dust,0,dt*1.7f);
                mud=Mathf.MoveTowards(mud,0,dt*1.6f);
                fire=0;
            }else if(outdoors){
                float load=dt*(.0018f+.0024f*Mathf.Min(6,speed))*(prone?2:1);
                float convert=Mathf.Min(dust,dt*wet*.12f);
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
        internal float Stroke(float phase)
        {
            float drag=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.93f,Grit));
            float hold=Mathf.Max(1-Mathf.Abs(phase-.29f)*11,1-Mathf.Abs(phase-.73f)*9);
            return 1-drag*(.20f+.70f*Mathf.SmoothStep(0,1,hold));
        }
    }

    internal sealed class ValleyExposure : MonoBehaviour
    {
        ValleyPlayer owner;
        ValleyWeather weather;
        bool Spray(Vector3 point,float radius)=>owner.Facilities.Sprayed(point,radius)||
            weather&&ValleyWeather.Storm&&weather.UnderRunoff(point,radius);
        ValleyCharacterDemo actor;
        bool infantry,local;
        Transform anchor;
        Vector3 last;
        float next,elapsed,burnTick;
        internal FieldFinish surface;
        readonly FieldFinish[] guns=new FieldFinish[ValleyEagle.LastField+1];
        int slot=>local?Mathf.Clamp(owner.Equipment.Selected,0,ValleyEagle.LastField):0;
        internal float Stroke(float phase)=>guns[slot].Stroke(phase);
        internal float GunDirt=>guns[slot].Grit;
        internal FieldFinish GunFinish=>guns[slot];
        readonly List<Renderer> parts=new();
        MaterialPropertyBlock block;
        void Awake()=>block=new MaterialPropertyBlock();
        static readonly int Coat=Shader.PropertyToID("_FieldCoat"),Type=Shader.PropertyToID("_FieldType");
        static Shader lit;
        readonly Dictionary<Material,Material> paints=new();
        ParticleSystem flame;
        internal static ValleyExposure Bind(ValleyPlayer player,Component item,bool soldier=false)
        {
            var unit=item.GetComponent<ValleyExposure>()??item.gameObject.AddComponent<ValleyExposure>();
            unit.weather=player.GetComponent<ValleyWeather>();unit.owner=player;unit.actor=item as ValleyCharacterDemo;
            unit.local=item==player;unit.infantry=soldier;
            unit.anchor=item.transform;
            unit.ResetFinish();
            return unit;
        }
        Vector3 Point=>actor?actor.Position:anchor.position;
        internal void ResetFinish()
        {
            last=Point;surface=default;System.Array.Clear(guns,0,guns.Length);
            burnTick=elapsed=next=0;
            if(flame)flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        internal void Ignite()
        {
            if(!infantry||surface.wet>.74f||local&&owner.PhoneActive)return;
            surface.fire=ValleyWeather.Storm?1.4f:3.8f;
            next=0;
        }
        void Update()
        {
            if(!owner||!owner.StrategicView||!owner.StrategicView.RunningSession||owner.Paused||Time.deltaTime<=0)return;
            elapsed+=Time.deltaTime;
            if(elapsed<next)return;
            float dt=elapsed;elapsed=0;
            var p=Point;
            bool near=(owner.view.transform.position-p).sqrMagnitude<100*100;
            next=surface.fire>0?.12f:local?.18f:near?.46f:1.15f;
            float speed=(p-last).magnitude/Mathf.Max(.001f,dt);last=p;
            bool inside=infantry&&(local?owner.Car!=null:actor&&actor.armor);
            bool outdoors=!inside&&!owner.Facilities.UnderBuildingRoof(p+Vector3.up*.8f);
            bool rain=outdoors&&ValleyWeather.Storm;
            var map=owner.world.Map;
            bool wash=!inside&&(map.RiverAbove(p+Vector3.up*(infantry?.36f:.19f))||
                Spray(p+Vector3.up*.72f,infantry?.25f:.88f));
            bool crawl=local&&owner.Prone;
            surface.Advance(dt,speed,rain,wash,outdoors,crawl);
            if(infantry){
                var muzzle=local?owner.Equipment.WashPoint:actor.patrolEagle!=null?actor.patrolEagle.Muzzle:actor.FieldGun?actor.FieldGun.position:p+Vector3.up*.91f;
                bool drawn=!local||owner.Equipment.Visible;
                bool washed=wash||drawn&&!inside&&(muzzle-p).sqrMagnitude<9&&
                    (map.RiverAbove(muzzle)||Spray(muzzle,.18f));
                bool sandy=outdoors&&drawn&&(owner.Facilities.GroundBank(p) is "sand" or "riverSand");
                guns[slot].Advance(dt,speed,rain&&drawn,washed,outdoors&&drawn,crawl,sandy);
                Burn(dt,p);
            }
            if(local||near||surface.fire>0)Paint();
        }
        void Burn(float dt,Vector3 p)
        {
            if((actor?actor.Health:owner.Health)<=0)surface.fire=0;
            else if((!actor||!actor.armor)&&(!local||!owner.Car)&&owner.Facilities.NearFlame(p)&&surface.wet<.65f)Ignite();
            if(surface.fire<=0){
                if(flame&&flame.isPlaying)flame.Stop();
                burnTick=0;return;
            }
            if(!flame){
                flame=owner.Facilities.AtmosphereParticles(p,"Smouldering fabric",ValleyMapInteractions.ParticleLook.Flame,true,
                    .14f,.38f,.08f,.29f,.28f,.84f,-.08f,Color.white,23);
                flame.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);
                var shape=flame.shape;shape.radius=.13f;shape.angle=14;
            }
            flame.transform.position=p+Vector3.up*(local&&owner.Prone?.21f:.73f);
            if(!flame.isPlaying)flame.Play();
            if((burnTick+=dt)>=.55f){
                burnTick-=.55f;
                if(actor)actor.FabricDamage();else owner.FireDamage(3);
            }
        }
        // Standalone flood review only. Hold pose and accelerate the same accumulation and wash.
        internal void ReviewSurface(int stage){
            if(stage==0)ResetFinish();
            float dt=stage==0?95:stage==1?22:1;
            surface.Advance(dt,4,stage==1,stage==2,true,false);
            guns[slot].Advance(dt,4,stage==1,stage==2,true,false);
            Paint();
        }
        void Paint()
        {
            anchor.GetComponentsInChildren(false,parts);
            if(local&&owner.GetComponent<ValleyNajin>() is ValleyNajin rig&&rig.FieldBody&&!rig.FieldBody.IsChildOf(anchor))
                parts.AddRange(rig.FieldBody.GetComponentsInChildren<Renderer>());
            var gun=local?owner.Equipment.PresentationRoot:actor?actor.FieldGun:null;
            if(local&&gun&&!gun.IsChildOf(anchor))parts.AddRange(gun.GetComponentsInChildren<Renderer>());
            foreach(var part in parts){
                if(!part||!part.enabled||!(part is MeshRenderer||part is SkinnedMeshRenderer))continue;
                var mat=part.sharedMaterial;
                if(!mat||mat.renderQueue>2500)continue;
                string shader=mat.shader.name;
                if(shader=="Universal Render Pipeline/Lit"){
                    if(mat.IsKeywordEnabled("_EMISSION"))continue;
                    if(!lit)lit=Resources.Load<Shader>("FieldFinish");
                    if(!paints.TryGetValue(mat,out var copy)){
                        copy=new Material(mat){shader=lit};paints.Add(mat,copy);
                    }
                    part.sharedMaterial=copy;
                }else if(shader is not ("Valley/Field Finish" or "Valley/Yunmi Ink" or "Valley/Weathered Surface")&&shader!="Valley/School Ink")continue;
                bool weapon=gun&&part.transform.IsChildOf(gun);
                var state=weapon?guns[slot]:surface;
                part.GetPropertyBlock(block);
                block.SetVector(Coat,new Vector4(state.wet,state.dust,state.mud,state.charred));
                block.SetVector(Type,new Vector4(weapon?3:infantry?1:2,state.fire>0?1:0,Point.y,local?1:0));
                part.SetPropertyBlock(block);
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
        internal float StrokeSpeed(float phase)=>exposure?exposure.Stroke(phase):1;
    }
    internal sealed partial class ValleyCharacterDemo
    {
        internal ValleyExposure exposure;
        internal Transform FieldGun=>patrolEagle!=null?patrolEagle.root:matchProp;
        internal void FabricDamage(){
            healthExact=Mathf.Max(0,healthExact-3);
            if(Health<=0&&!Fallen)Fall(Position+Vector3.up,Vector3.up);
        }
    }
}
