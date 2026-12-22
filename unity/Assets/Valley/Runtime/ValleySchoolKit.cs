using System;
using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace ValleyCamcorder
{
    [Serializable] internal sealed class SchoolRules
    {
        [Serializable] internal class Edition {public int mesh,ad,year,weight;}
        [Serializable] internal class Guard {public string part;public float capacity,rate,cost;}
        public float newShare,rabbit,hood,helmet,cameraBob,weaponMotion,bookClearance;
        public int storiesThrough;
        public int[] pants,pads,torso,helmets;
        public Guard[] armor;
        public Edition[] covers;
        public string shirtColors,hoodColors,pantsColors,helmetColors;
        [NonSerialized] public Color[][] dyes;
        static SchoolRules cached;
        public static SchoolRules Current=>cached??=Read();
        static SchoolRules Read(){
            var rules=JsonUtility.FromJson<SchoolRules>(Resources.Load<TextAsset>("SchoolRules").text);
            rules.dyes=Array.ConvertAll(new[]{rules.shirtColors,rules.hoodColors,rules.pantsColors,rules.helmetColors},
                line=>Array.ConvertAll(line.Split(' '),x=>ColorUtility.TryParseHtmlString("#"+x,out var c)?c:Color.white));
            foreach(var part in rules.armor)
                if(!(part.cost>0)||!(part.capacity>0)||part.rate<0||part.rate>1)throw new ArgumentException(part.part);
            return rules;
        }
        static int Pick(Random rng,int[] weights){
            int sum=0;
            foreach(int w in weights)sum+=Math.Max(0,w);
            if(sum==0)throw new ArgumentException("Missing school kit weights");
            int choice=rng.Next(sum);
            for(int i=0;i<weights.Length;i++)if((choice-=Math.Max(0,weights[i]))<0)return i;
            throw new InvalidOperationException();
        }
        public SchoolLook Draw(int seed,int through=0){
            var rng=new Random(seed);
            var a=new SchoolLook{seed=seed,rabbit=rng.NextDouble()<rabbit,hood=rng.NextDouble()<hood,
                pants=Pick(rng,pants),pads=Pick(rng,pads),torso=Pick(rng,torso)};
            a.top=rng.Next(dyes[a.hood?1:0].Length);
            a.bottom=rng.Next(dyes[2].Length);
            a.helmet=!a.hood&&rng.NextDouble()<helmet?1+Pick(rng,helmets):0;
            var weights=Array.ConvertAll(covers,c=>through>0&&c.year>through?0:c.weight);
            if(!Array.Exists(weights,x=>x>0)){
                if(a.torso==2)a.torso=0;
            }else{
                a.front=Pick(rng,weights);
                a.back=Pick(rng,weights);
            }
            a.Reset();
            return a;
        }
    }

    [Serializable] internal sealed class SchoolLook
    {
        public int seed,top,bottom,pants,pads,torso,helmet,front,back;
        public bool rabbit,hood;
        public float[] hp=new float[7];
        public bool Worn(int i)=>i==0?helmet>0:i<=2?torso==2:(pads&(i<=4?1:2))!=0;
        public void Reset(){for(int i=0;i<7;i++)hp[i]=SchoolRules.Current.armor[i].capacity;}
        public int Stage(int i)=>Mathf.Clamp(Mathf.FloorToInt(4*(1-hp[i]/SchoolRules.Current.armor[i].capacity)),0,4);
        public float Reduce(int i,float damage){
            if(i<0||i>=hp.Length||!Worn(i)||hp[i]<=0||damage<=0)return damage;
            var rule=SchoolRules.Current.armor[i];
            if(!(rule.cost>0))throw new ArgumentOutOfRangeException(nameof(rule.cost));
            float saved=Mathf.Min(damage*rule.rate,hp[i]/rule.cost);
            hp[i]=Mathf.Max(0,hp[i]-saved*rule.cost);
            if(hp[i]<1e-5f)hp[i]=0;
            return damage-saved;
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        internal SchoolLook look;
        internal readonly Collider[] plates=new Collider[7];
        readonly List<GameObject> outfit=new();
        readonly List<(Renderer render,int slot)> painted=new();
        static readonly Dictionary<int,Mesh> kitMeshes=new();
        static Material ink;
        static readonly MaterialPropertyBlock paint=new();
        static int serial=Environment.TickCount;
        internal int breaks;
        internal float lastDamage,lastSaved;
        internal Vector3 lastContact;
        internal int lastSlot=-1;
        static void PrepareKit(){
            if(ink)return;
            ink=new Material(Resources.Load<Shader>("SchoolInk")){name="School inks"};
            kitMeshes.Clear();
            foreach(var mesh in Resources.LoadAll<Mesh>("SchoolKit"))
                kitMeshes[int.Parse(mesh.name.Split('-')[1])]=mesh;
        }
        Transform Piece(Mesh mesh,int parent,Color dye,int slot=-1,bool paper=false){
            var x=Node(joints[parent],"School "+mesh.name);
            outfit.Add(x.gameObject);
            x.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var rend=x.gameObject.AddComponent<MeshRenderer>();
            if(paper&&mesh!=kitMeshes[28]){
                rend.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                // Hide the small-print layer only once each character is subpixel.
                if(!Array.Exists(SchoolRules.Current.covers,c=>kitMeshes[c.mesh]==mesh)){
                    var lod=x.gameObject.AddComponent<LODGroup>();
                    lod.SetLODs(new[]{new LOD(.003f,new Renderer[]{rend})});
                    lod.RecalculateBounds();
                }
            }
            rend.sharedMaterial=ink;
            paint.Clear();
            paint.SetColor("_Tint",dye);
            paint.SetFloat("_Paper",paper?1:0);
            if(slot>=0){
                paint.SetFloat("_Wear",look.Stage(slot));
                painted.Add((rend,slot));
            }
            rend.SetPropertyBlock(paint);
            return x;
        }
        void Plate(Transform part,int slot,bool book=false){
            part.gameObject.layer=2;
            Collider c;
            if(book){
                var box=part.gameObject.AddComponent<BoxCollider>();
                box.size=new Vector3(.417f,.493f,.095f);
                c=box;
            }else{
                var shell=part.gameObject.AddComponent<MeshCollider>();
                shell.sharedMesh=slot==0?kitMeshes[39]:part.GetComponent<MeshFilter>().sharedMesh;
                shell.convex=true;
                c=shell;
            }
            c.isTrigger=true;
            plates[slot]=c;
        }
        internal void Dress(SchoolLook a){
            foreach(var obj in outfit){obj.SetActive(false);Destroy(obj);}
            outfit.Clear();painted.Clear();Array.Clear(plates,0,7);
            look=a;
            if(a==null)return;
            PrepareKit();
            Rabbit=a.rabbit;
            var rules=SchoolRules.Current;
            int h=a.hood?1:0,b=a.pants==0?0:1;
            Color shirt=rules.dyes[h][a.top],jeans=rules.dyes[2][a.bottom];
            Transform Add(int id,int bone,Color? color=null,int slot=-1,bool paper=false)
                =>Piece(kitMeshes[id],bone,color??Color.white,slot,paper);
            foreach(var mesh in costumes){
                int id=int.Parse(mesh.name.Split('-')[1]);
                if(id==(a.rabbit?18:5))Piece(mesh,5,Color.white);
                if(id==11||id==17)Piece(mesh,id,Color.white);
            }
            Add(10,1,jeans);
            Add(h,3,shirt);
            if(a.hood)Add(13,5,shirt);
            if(a.helmet>0){
                Plate(Add(14,5,rules.dyes[3][a.helmet-1],0),0);
                Add(15,5);
                Add(15+a.helmet,5,null,0);
            }
            for(int k=0;k<2;k++){
                int arm=6+6*k,leg=arm+3;
                Add(2+h,arm,shirt);
                Add(4+h,arm+1,shirt);
                Add(6+b,leg,jeans);
                Add(8+b,leg+1,jeans);
                if(a.pants==2)Add(11+k,leg,jeans);
                for(int v=0;v<2;v++){
                    int slot=3+2*v+k,bone=(v==0?arm:leg)+1;
                    if(!a.Worn(slot))continue;
                    Add(26+v,bone);
                    var pad=Add(24+v,bone,null,slot);
                    pad.localPosition=v==1?new Vector3(0,0,.118f):new Vector3(k==0?-.074f:.074f,0,-.032f);
                    if(v==0)pad.localRotation=Quaternion.Euler(0,k==0?-115:115,0);
                    Plate(pad,slot);
                }
                if(a.torso!=2)continue;
                var edition=rules.covers[k==0?a.front:a.back];
                foreach(int id in new[]{28,edition.mesh,edition.ad}){
                    var part=Add(id,3,null,k+1,true);
                    part.localPosition=new Vector3(0,-.159f,k==0?.195f:-.195f);
                    if(k==1)part.localRotation=Quaternion.Euler(0,180,0);
                    if(id==28)Plate(part,k+1,true);
                }
            }
            if(a.torso==2)Add(29,3);
            if(a.torso==1)Add(38,3);
        }
        internal void Repaint(int slot){
            foreach(var item in painted)if(item.slot==slot){
                item.render.GetPropertyBlock(paint);
                paint.SetFloat("_Wear",look.Stage(slot));
                item.render.SetPropertyBlock(paint);
            }
        }
        internal int SlotOf(Collider c)=>c&&look!=null?Array.IndexOf(plates,c):-1;
        internal int HitSlot(Vector3 point,Vector3 direction,Collider direct){
            if(look==null||direction.sqrMagnitude<.00001f)return -1;
            int exact=SlotOf(direct);
            if(exact>=0)return exact;
            // The patrol capsule can be slightly wider than the book. Never trace to the far side.
            var ray=new Ray(point-direction.normalized*.12f,direction.normalized);
            int result=-1;
            float nearest=.208f;
            for(int i=0;i<plates.Length;i++)
                if(plates[i]&&plates[i].Raycast(ray,out var hit,nearest)){
                    nearest=hit.distance;result=i;
                }
            return result;
        }
        internal float Protect(int slot,float damage,Vector3 point){
            lastSlot=slot;lastDamage=damage;lastContact=point;
            float net=look.Reduce(slot,damage);
            lastSaved=damage-net;
            if(lastSaved>0){
                bool broken=look.hp[slot]<=0;
                if(broken)breaks++;
                Repaint(slot);
                SchoolImpact.Play(point,slot,broken);
            }
            return net;
        }
        internal static int NextKitSeed()=>unchecked(++serial*1664525+1013904223);
    }

    internal static class SchoolImpact
    {
        static readonly AudioClip[] clips=new AudioClip[6];
        static AudioSource[] pool;
        static int cursor;
        internal static void Prepare(){
            for(int key=0;key<clips.Length;key++){
                if(clips[key])continue;
                bool broken=key>=3;
                const int rate=22050;
                var rng=new Random(408+key);
                float[] samples=new float[broken?4700:2300];
                float low=0;
                for(int i=0;i<samples.Length;i++){
                    float t=(float)i/rate;
                    low=Mathf.Lerp(low,(float)rng.NextDouble()*2-1,key%3==1?.22f:.76f);
                    float ring=key%3==1?0:.32f*Mathf.Sin(t*(key%3==0?3700:5400));
                    samples[i]=(low+ring)*Mathf.Exp(-t*(broken?17:49))*(broken?.65f+.35f*Mathf.Sin(t*238):1);
                }
                clips[key]=AudioClip.Create("Kit impact "+key,samples.Length,1,rate,false);
                clips[key].SetData(samples,0);
            }
            pool??=new AudioSource[8];
            for(int iSource=0;iSource<pool.Length;iSource++){
                if(pool[iSource])continue;
                var source=pool[iSource]=new GameObject("School kit impact").AddComponent<AudioSource>();
                source.spatialBlend=1;source.playOnAwake=false;source.maxDistance=24;
                var fx=source.gameObject.AddComponent<ParticleSystem>();
                fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=fx.main;main.loop=false;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startLifetime=.24f;main.startSize=.018f;main.gravityModifier=.52f;
                var emission=fx.emission;emission.enabled=false;
                var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if(shader)fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=new Material(shader);
            }
        }
        internal static void Play(Vector3 at,int slot,bool broken){
            int key=(slot==0?0:slot<3?1:2)+(broken?3:0);
            if(pool==null||!pool[cursor%pool.Length]||!clips[key])Prepare();
            var audio=pool[cursor++%pool.Length];
            audio.transform.position=at;
            audio.pitch=.91f+(cursor%7)*.03f;
            audio.PlayOneShot(clips[key],broken?.6f:.32f);
            var dust=audio.GetComponent<ParticleSystem>();
            var drop=new ParticleSystem.EmitParams{startColor=key%3==1?new Color(1,.88f,.67f):Color.gray};
            drop.startSize=broken?.026f:.014f;
            for(int j=0;j<(broken?12:4);j++){
                drop.velocity=new Vector3(Mathf.Cos(j*4),.45f+j*.08f,Mathf.Sin(j*4))*.8f;
                dust.Emit(drop,1);
            }
        }
    }
}
