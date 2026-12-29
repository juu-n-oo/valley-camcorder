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
        static readonly int SoftForm=Shader.PropertyToID("_SoftForm");
        internal static readonly int ClothPivot=Shader.PropertyToID("_ClothPivot");
        static void RoundedInk(int bone,Mesh mesh){
            // Assembled pieces rotate around separate joints. Derive their
            // standing height once at dress time, using the shared rest rig.
            if(sharedRecipe!=null&&bone>=0&&bone<sharedRecipe.bones.Length){
                float y=0;
                for(int i=bone;i>=0;i=sharedRecipe.bones[i].parent)y+=sharedRecipe.bones[i].rest[1];
                paint.SetVector(ClothPivot,new Vector4(y*ValleyNajin.PatrolScale,ValleyNajin.PatrolScale,0,0));
            }
            // Name collisions exist between the school and mascot bundles.
            // Check the asset identity before touching helmet or guard slots.
            if(bone==5?Array.IndexOf(costumes,mesh)>=0:
               (bone==6||bone==7||bone==12||bone==13)&&
                (mesh==kitMeshes[2]||mesh==kitMeshes[3]||mesh==kitMeshes[4]||mesh==kitMeshes[5]))
                paint.SetFloat(SoftForm,1);
        }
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
            if(mesh==kitMeshes[29]||mesh==kitMeshes[38]){kitPull=x;kitRest=x.localPosition;}
            x.localScale=fit.Shape(parent,slot,paper);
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
            RoundedInk(parent,mesh);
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
            kitPull=null;kitLift=quiet=adjustment=0;
            look=a;
            fit=NaturalPatrol&&a!=null?new PatrolFit(a):default;
            if(a==null)return;
            PrepareKit();
            Rabbit=a.rabbit;
            Assemble(a,Piece,Plate);
        }

        // Player and NPC share the same outfit recipe, including masks and armour.
        static void Assemble(SchoolLook a,Func<Mesh,int,Color,int,bool,Transform> piece,Action<Transform,int,bool> plate){
            var rules=SchoolRules.Current;
            int h=a.hood?1:0,b=a.pants==0?0:1;
            Color shirt=rules.dyes[h][a.top],jeans=rules.dyes[2][a.bottom];
            Transform Add(int id,int bone,Color? color=null,int slot=-1,bool paper=false)
            {
                var part=piece(kitMeshes[id],bone,color??Color.white,slot,paper);
                if(id<=9)part.gameObject.AddComponent<ValleyClothEdge>().Init(kitMeshes[id].bounds,id);
                return part;
            }
            foreach(var mesh in costumes){
                int id=int.Parse(mesh.name.Split('-')[1]);
                if(id==(a.rabbit?18:5))piece(mesh,5,Color.white,-1,false);
                if(id==11||id==17)piece(mesh,id,Color.white,-1,false);
            }
            Add(10,1,jeans);
            Add(h,3,shirt);
            if(a.hood)Add(13,5,shirt);
            if(a.helmet>0){
                plate(Add(14,5,rules.dyes[3][a.helmet-1],0),0,false);
                Add(15,5);
                Add(15+a.helmet,5,null,0);
            }
            for(int k=0;k<2;k++){
                int arm=6+6*k,leg=arm+3;
                Add(2+h,arm,shirt);
                Add(4+h,arm+1,shirt);
                var upperPant=Add(6+b,leg,jeans);
                var lowerPant=Add(8+b,leg+1,jeans);
                ValleyClothEdge.Knee(upperPant,lowerPant);
                if(a.pants==2)Add(11+k,leg,jeans);
                for(int v=0;v<2;v++){
                    int slot=3+2*v+k,bone=(v==0?arm:leg)+1;
                    if(!a.Worn(slot))continue;
                    Add(26+v,bone);
                    var pad=Add(24+v,bone,null,slot);
                    pad.localPosition=v==1?new Vector3(0,0,.118f):new Vector3(k==0?-.074f:.074f,0,-.032f);
                    if(v==0)pad.localRotation=Quaternion.Euler(0,k==0?-115:115,0);
                    plate(pad,slot,false);
                }
                if(a.torso!=2)continue;
                var edition=rules.covers[k==0?a.front:a.back];
                foreach(int id in new[]{28,edition.mesh,edition.ad}){
                    var part=Add(id,3,null,k+1,true);
                    part.localPosition=new Vector3(0,-.159f,k==0?.195f:-.195f);
                    if(k==1)part.localRotation=Quaternion.Euler(0,180,0);
                    if(id==28)plate(part,k+1,true);
                }
            }
            if(a.torso==2)Add(29,3);
            if(a.torso==1)Add(38,3);
        }
        internal static void PlayerUniform(Transform root,Transform[] bones,SchoolLook outfit){
            PrepareActors();
            int[] map={0,0,1,1,16,2,3,4,4,7,8,19,5,6,6,9,10,20};
            var arms=Node(root,"Patrol arms").gameObject.AddComponent<ValleyUniformArms>();
            for(int i=0;i<6;i++)arms.links[i]=Node(arms.transform,"Sleeve joint "+i);
            Transform Attach(Mesh mesh,int i,Color tint,int slot,bool paper){
                var bone=bones[map[i]];
                int link=i>=6&&i<=8?i-6:i>=12&&i<=14?i-9:-1;
                var anchor=link>=0?arms.links[link]:bone.Find("Patrol uniform");
                if(!anchor){
                    anchor=Node(bone,"Patrol uniform");
                    anchor.localScale=Vector3.one*.8f;
                    if(i==9||i==15)anchor.localScale=new(.76f,.69f,.76f);
                    if(i==3)anchor.localPosition=Vector3.up*.043f;
                }
                var part=Node(anchor,mesh.name);
                if(i==11||i==17){
                    int side=i==11?0:1;
                    arms.sneakers[side]=part;
                    // The player rig is authored in taller shoes than the mascot rig.
                    arms.soleGap[side]=ValleyNajinAssets.Data.skeleton.ankleOffset/anchor.localScale.y+mesh.bounds.min.y;
                }
                if((i==10||i==16)&&(mesh==kitMeshes[8]||mesh==kitMeshes[9]))
                    arms.denim[i==10?0:1]=part;
                // The harness wraps the front plate. Leaving it behind exposes a
                // cut edge in the lower view during a downward reload.
                if(i==3&&((paper&&slot==1)||mesh==kitMeshes[29]))arms.frontCover.Add(part.gameObject);
                part.gameObject.layer=bone.gameObject.layer;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var render=part.gameObject.AddComponent<MeshRenderer>();
                render.sharedMaterial=ink;
                var dyes=IndexFit.Clothes;
                int dye=i==3||i==6||i==7||i==12||i==13?(dyes[1]>0?dyes[1]:dyes[0]):
                    i==1||i==9||i==10||i==15||i==16?dyes[2]:i==11||i==17?dyes[7]:0;
                if(slot<0&&dye>0&&mesh!=kitMeshes[26]&&mesh!=kitMeshes[27]&&mesh!=kitMeshes[29])
                    tint=IndexFit.Paint[dye];
                paint.Clear();paint.SetColor("_Tint",tint);paint.SetFloat("_Paper",paper?1:0);
                RoundedInk(i,mesh);
                render.SetPropertyBlock(paint);
                return part;
            }
            Assemble(outfit,Attach,(_,_,_)=>{});
            foreach(var mesh in costumes){
                int id=int.Parse(mesh.name.Split('-')[1]);
                if(id!=8&&id!=14&&(id<20||id>=28))continue;
                var hand=Attach(mesh,id<20?id:id<24?8:14,Color.white,-1,false);
                if(id>=20)hand.localPosition=Vector3.down*.078f;
            }
            arms.FitSneakers(1);
            arms.Pose(bones,true,true);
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

    [DefaultExecutionOrder(240)]
    internal sealed class ValleyClothEdge:MonoBehaviour {
        Renderer surface;
        MaterialPropertyBlock block;
        Vector3 point,previous,trail,velocity;
        float neck,lastTick,nextTick,jitter;
        bool tracking,lower;
        static readonly int CoatId=Shader.PropertyToID("_FieldCoat");
        static readonly int LowerId=Shader.PropertyToID("_FieldLower");
        static readonly int HemId=Shader.PropertyToID("_Hem"),NeckId=Shader.PropertyToID("_Neck");
        static Vector3 listener,air;
        static int airFrame=-1;
        internal static void Weather(Vector3 eye,Vector3 wind){
            listener=eye;air=wind;airFrame=Time.frameCount;
        }
        internal void Init(Bounds bounds,int id){
            surface=GetComponent<Renderer>();
            point=bounds.center;point.y=bounds.min.y;
            neck=id<=1?bounds.max.y:0;
            lower=id>=6;
            jitter=(GetEntityId().GetHashCode()&31)*.001f;
        }
        // Both authored cap loops have 28 samples with the same angular
        // stations. The matrix rows below move them into one knee frame.
        // This is a pose correction: do not write to the shared source meshes.
        static readonly int JointX=Shader.PropertyToID("_JointX");
        static readonly int JointZ=Shader.PropertyToID("_JointZ");
        static readonly int JointCentre=Shader.PropertyToID("_JointCentre");
        Transform thigh,shin;
        bool wasBound;
        internal static void Knee(Transform a,Transform b){
            var upper=a.GetComponent<ValleyClothEdge>();
            var lower=b.GetComponent<ValleyClothEdge>();
            upper.thigh=lower.thigh=a;
            upper.shin=lower.shin=b;
        }
        internal bool ReviewKnee(out float separation,out float angle){
            separation=angle=0;
            if(!thigh||transform!=thigh||!shin)return false;
            var other=shin.GetComponent<ValleyClothEdge>();
            if(!other||!wasBound||!other.wasBound)return false;
            angle=Vector3.Angle(thigh.up,shin.up);
            static Vector3 Vertex(ValleyClothEdge piece,float h,float z){
                Vector3 x=piece.block.GetVector(JointX),f=piece.block.GetVector(JointZ);
                Vector4 c=piece.block.GetVector(JointCentre);
                var original=new Vector3(h,piece.block.GetVector(JointX).w,z+piece.block.GetVector(JointZ).w);
                return piece.transform.TransformPoint(Vector3.Lerp(original,(Vector3)c+x*h+f*z,c.w));
            }
            for(int i=0;i<28;i++){
                float c=Mathf.Cos(i*Mathf.PI/14),z=.092f*Mathf.Sin(i*Mathf.PI/14);
                var a=Vertex(this,.093f*c,z);
                var b=Vertex(other,.097f*c,z);
                separation=Mathf.Max(separation,(a-b).magnitude*1000);
            }
            return true;
        }
        void BindKnee(float distance2){
            float amount=1-Mathf.SmoothStep(0,1,(distance2-49)/51f);
            if(amount<=0||!thigh||!shin){
                if(wasBound)block.SetVector(JointCentre,Vector4.zero);
                wasBound=false;
                return;
            }
            bool upper=transform==thigh;
            var turn=Quaternion.Slerp(thigh.rotation,shin.rotation,.5f);
            var m=transform.worldToLocalMatrix;
            var scale=(thigh.lossyScale+shin.lossyScale)*.5f;
            var x=m.MultiplyVector(turn*Vector3.right*(scale.x*.095f/(upper?.093f:.097f)));
            var z=m.MultiplyVector(turn*Vector3.forward*scale.z);
            var centre=m.MultiplyPoint3x4(shin.position);
            block.SetVector(JointX,new Vector4(x.x,x.y,x.z,upper?-.456f:.038f));
            block.SetVector(JointZ,new Vector4(z.x,z.y,z.z,upper?.026f:0));
            block.SetVector(JointCentre,new Vector4(centre.x,centre.y,centre.z,amount));
            wasBound=true;
        }
        void OnDisable(){tracking=false;nextTick=0;}
        void LateUpdate(){
            float now=Time.time;
            // Both halves of one close knee need the same pose, including
            // the first frame in view. Visibility lags the camera by one frame.
            bool wind=airFrame==Time.frameCount;
            if(now<nextTick||Time.deltaTime<=0)return;
            bool paired=lower&&wind&&shin&&thigh&&(shin.position-listener).sqrMagnitude<100;
            if(!surface||!paired&&!surface.isVisible){tracking=false;nextTick=now+.061f+jitter;return;}
            var at=transform.TransformPoint(point);
            float distance2=wind?(at-listener).sqrMagnitude:0;
            // The edge travels at most 12 mm in model space. Stagger updates
            // once its entire swing is below one pixel, keeping near shots full rate.
            nextTick=now+(distance2>55*55?.31f+jitter:distance2>23*23?.119f+jitter:distance2>10*10?.044f+jitter*.25f:0);
            float dt=now-lastTick;
            var displacement=at-previous;
            if(!tracking||dt<=0||dt>.44f||displacement.sqrMagnitude>400*dt*dt){
                trail=velocity=displacement=Vector3.zero;dt=Mathf.Min(.04f,Time.deltaTime);
            }
            previous=at;tracking=true;lastTick=now;
            block??=new MaterialPropertyBlock();
            surface.GetPropertyBlock(block);
            float wet=block.GetVector(lower?LowerId:CoatId).x;
            var flow=transform.InverseTransformDirection((wind?air*.43f:Vector3.zero)-displacement/dt);
            var slip=Vector3.ClampMagnitude(flow*.002f,.012f)*(1-.42f*wet);
            trail=Vector3.SmoothDamp(trail,slip,ref velocity,.063f+.054f*wet+(lower?.013f:0),.45f,dt);
            block.SetVector(HemId,new Vector4(trail.x,trail.y,trail.z,point.y));
            block.SetFloat(NeckId,neck);
            if(lower&&(shin||wasBound))BindKnee(wind&&distance2<128&&shin?(shin.position-listener).sqrMagnitude:distance2);
            surface.SetPropertyBlock(block);
        }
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
                ValleyAudio.Space(source,24);source.playOnAwake=false;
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
    // Fit the wider mascot silhouette to the animated elbows and grip targets.
    internal sealed class ValleyUniformArms : MonoBehaviour {
        internal readonly Transform[] links=new Transform[6];
        internal readonly Transform[] sneakers=new Transform[2],denim=new Transform[2];
        internal readonly float[] soleGap=new float[2];
        internal void FitSneakers(float weight){
            // Keep the sole on the animated support plane even when the foot
            // tilts. Fit only the trouser fabric, leaving the knee pad and
            // collision rig at the original joint. A seated foot uses its rest.
            for(int k=0;k<2;k++){
                var foot=sneakers[k];
                var leg=denim[k];
                if(!foot||!leg)continue;
                foot.localPosition=Vector3.down*(soleGap[k]*weight);
                var end=leg.parent.InverseTransformPoint(foot.position);
                // The folded hem is centred 30 mm ahead of the shin axis.
                end.z-=.03f;
                var turn=Quaternion.FromToRotation(Vector3.down,end);
                leg.localRotation=Quaternion.Slerp(Quaternion.identity,turn,weight);
                float reach=(end.magnitude-.021f)/.394f;
                leg.localScale=new Vector3(1,Mathf.Lerp(1,Mathf.Clamp(reach,.88f,1.34f),weight),1);
            }
        }
        internal readonly List<GameObject> frontCover=new();
        internal void ShowFrontCover(bool show){
            foreach(var piece in frontCover)if(piece&&piece.activeSelf!=show)piece.SetActive(show);
        }
        // Route only the first-person uniform behind the frame. The rider
        // bones, steering socket, glove, sleeve lengths and mirror pose are
        // unchanged. An upper cuff facing the camera otherwise shows its cap.
        internal static void SleeveFromBelow(Transform eye,Transform chest,int side,Vector3 wrist,ref Vector3 elbow,ref Vector3 shoulder){
            Vector3 a=chest.TransformPoint(shoulder),b=chest.TransformPoint(elbow),c=chest.TransformPoint(wrist);
            float upper=(a-b).magnitude,lower=(b-c).magnitude;
            if(upper<.001f||lower<.001f)return;
            var plane=Quaternion.Inverse(eye.rotation)*(c-eye.position);
            float spread=Mathf.Clamp01((side*plane.x-.06f)*4);
            var outside=new Vector3(side*Mathf.Lerp(.58f,.80f,spread),-.81f,-.64f).normalized;
            var toElbow=eye.rotation*outside;
            var toShoulder=eye.rotation*new Vector3(side*.20f,-.48f,-1).normalized;
            var hinge=c+toElbow*lower;
            elbow=chest.InverseTransformPoint(hinge);
            shoulder=chest.InverseTransformPoint(hinge+toShoulder*upper);
        }
        internal void Pose(Transform[] bones,bool full,bool preview=false,bool physical=false,bool hideLeft=false,bool hideRight=false,float tuck=0,Transform cycleEye=null){
            gameObject.SetActive(full);
            if(!full)return;
            var chest=bones[1];
            for(int k=0;k<2;k++){
                int side=k*2-1;
                var shoulder=physical?chest.InverseTransformPoint(bones[3+k*2].position):new Vector3(side*.222f,.091f,0);
                var elbow=preview?new Vector3(side*.27f,-.165f,0):chest.InverseTransformPoint(bones[4+k*2].position);
                var wrist=preview?new Vector3(side*.29f,-.398f,.054f):2*chest.InverseTransformPoint(bones[23+k].position)-elbow;
                if(!physical){
                    // The standing elbow guide clears the shirt at rest, but
                    // outstretches the actual elbow by a palm width in a car.
                    shoulder.x-=side*.021f*tuck;
                    elbow.x=side*Mathf.Max(.268f-.063f*tuck,elbow.x*side);
                }
                void Segment(Transform joint,Vector3 a,Vector3 b,float length){
                    joint.SetPositionAndRotation(chest.TransformPoint(a),chest.rotation*Quaternion.FromToRotation(Vector3.down,b-a));
                    float span=(b-a).magnitude;
                    if(cycleEye){
                        var link=chest.TransformVector(b-a);
                        if(link.sqrMagnitude>1e-8f){
                            var axis=joint.parent.InverseTransformVector(link);
                            joint.localRotation=Quaternion.FromToRotation(Vector3.down,axis);
                            span=axis.magnitude;
                        }
                    }
                    joint.localScale=new(.83f,span/length,.83f);
                }
                bool show=k==0?!hideLeft:!hideRight;
                if(show&&cycleEye)SleeveFromBelow(cycleEye,chest,side,wrist,ref elbow,ref shoulder);
                links[k*3].gameObject.SetActive(show);
                links[k*3+1].gameObject.SetActive(show);
                Segment(links[k*3],shoulder,elbow,.327f);
                Segment(links[k*3+1],elbow,wrist,.294f);
                var palm=links[k*3+2];
                palm.gameObject.SetActive(preview);
                palm.SetPositionAndRotation(chest.TransformPoint(wrist),links[k*3+1].rotation);
                palm.localScale=Vector3.one*.84f;
            }
        }
    }
}
