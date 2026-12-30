using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // The family cars are scenery. No seats, inventories or input handlers
    // from the playable toy houses are attached to these models.
    internal sealed class ValleyParking : MonoBehaviour
    {
#pragma warning disable CS0649
        [Serializable] internal class Type {
            public string label;
            public float[] size,profile,tyres;
            public int[] counts;
        }
        [Serializable] internal struct Space {
            public int model,finish;
            public float[] at,turn;
            public float wear,glass,error;
            public bool lower;
        }
        [Serializable] sealed class Catalog {
            public Type[] models;
            public Space[] cars;
        }
#pragma warning restore CS0649
        internal ValleyParkedCar[] items;
        internal Mesh[] kit;
        internal Material enamel,tint;
        static readonly Color32[] paints={
            new(234,232,217,255),new(163,170,176,255),new(42,44,52,255),
            new(42,82,74,255),new(39,64,101,255),new(111,44,53,255),new(183,161,126,255),new(248,178,23,255)
        };
        internal bool Install()
        {
            var source=Resources.Load<TextAsset>("Block/Parking");
            var steel=Resources.Load<Shader>("Block/Lacquer");
            var pane=Resources.Load<Shader>("Block/Tint");
            if(!steel||!pane||!source||!steel.isSupported||!pane.isSupported)return false;
            var sheet=JsonUtility.FromJson<Catalog>(source.text);
            if(sheet?.models==null||sheet.models.Length!=8||sheet.cars==null)return false;
            var library=new Dictionary<string,Mesh>();
            foreach(var m in Resources.LoadAll<Mesh>("Block/SummerLot"))library.Add(m.name,m);
            kit=new Mesh[7*sheet.models.Length];
            for(int i=0;i<kit.Length;i++){
                if(!library.TryGetValue("ValleyMesh-"+i+"-0",out kit[i])||
                    kit[i].GetIndexCount(0)!=3*sheet.models[i/7].counts[i%7])return false;
            }
            enamel=new Material(steel){enableInstancing=true,name="Satin clear coat"};
            tint=new Material(pane){enableInstancing=true,name="Tempered window tint"};
            items=new ValleyParkedCar[sheet.cars.Length];
            int deck=0,boxes=0;
            for(int k=0;k<sheet.cars.Length;k++){
                var lot=sheet.cars[k];
                var spec=sheet.models[lot.model];
                if(lot.lower)deck++;
                var body=new GameObject(spec.label+" "+k);
                var t=body.transform;
                t.SetParent(transform,false);
                t.SetLocalPositionAndRotation(ValleyQuarter.Point(lot.at),
                    Quaternion.Euler(ValleyQuarter.Point(lot.turn)));
                var car=body.AddComponent<ValleyParkedCar>();
                items[k]=car;
                Color color=paints[lot.finish];
                boxes+=car.Make(this,lot,spec,color.linear);
            }
            Debug.Log($"PARKING cars={items.Length} ground={items.Length-deck} basement={deck} shapes={kit.Length} boxes={boxes}");
            return true;
        }
        void OnDestroy(){
            if(enamel)Destroy(enamel);
            if(tint)Destroy(tint);
        }
    }

    internal sealed class ValleyParkedCar : MonoBehaviour
    {
        const float Shatter=.862f;
        static readonly int coatId=Shader.PropertyToID("_Enamel"),marksId=Shader.PropertyToID("_Cracks"),
            punchA=Shader.PropertyToID("_DentA"),punchB=Shader.PropertyToID("_DentB"),chipId=Shader.PropertyToID("_Pock");
        internal ValleyParking.Space site;
        internal ValleyParking.Type spec;
        internal readonly Collider[] parts=new Collider[15];
        internal int broken,cracks;
        internal float damage;
        internal bool smoked;
        MaterialPropertyBlock surface;
        ValleyParking owner;
        readonly Renderer[] pieces=new Renderer[5];
        readonly float[] blows=new float[15];
        Vector4 a,b,hole;
        int lastBlast=-10;
        Renderer Piece(int n,int mesh,bool glass)
        {
            var obj=new GameObject(glass?"Glazing":"Panelwork");
            obj.transform.SetParent(transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=owner.kit[mesh+n];
            var skin=obj.AddComponent<MeshRenderer>();
            skin.sharedMaterial=glass?owner.tint:owner.enamel;
            skin.shadowCastingMode=glass||n>=4?ShadowCastingMode.Off:ShadowCastingMode.On;
            skin.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            pieces[n]=skin;
            return skin;
        }
        int boxes;
        BoxCollider Bound(int n,Vector3 center,Vector3 size,Quaternion rotation=default)
        {
            var obj=new GameObject(n==0?"Shell":n<5?"Pane":n<7?"Mirror":n<11?"Lamp":"Tyre");
            obj.transform.SetParent(transform,false);
            obj.transform.localPosition=center;
            if(rotation.w>0f)obj.transform.localRotation=rotation;
            var volume=obj.AddComponent<BoxCollider>();volume.size=size;
            var tag=obj.AddComponent<ValleyLotPiece>();tag.parent=this;tag.slot=n;
            var s=obj.AddComponent<ValleySurface>();
            s.bank=n>=11?"vinyl":n is >=1 and <=4?"glass":"metal";
            s.architecture=true;
            if(!parts[n])parts[n]=volume;
            boxes++;
            return volume;
        }
        internal int Make(ValleyParking lot,ValleyParking.Space parking,ValleyParking.Type type,Color paint)
        {
            owner=lot;spec=type;site=parking;
            int mesh=7*site.model;
            var level=gameObject.AddComponent<LODGroup>();
            level.SetLODs(new[]{
                new LOD(.149f,new[]{Piece(0,mesh,false),Piece(1,mesh,true)}),
                new LOD(.046f,new[]{Piece(2,mesh,false),Piece(3,mesh,true)}),
                new LOD(.00165f,new[]{Piece(4,mesh,false)})
            });
            var dim=ValleyQuarter.Point(type.size);
            level.localReferencePoint=Vector3.up*(dim.y*.5f);
            level.size=dim.z;
            surface=new MaterialPropertyBlock();
            surface.SetVector(coatId,new Vector4(paint.r,paint.g,paint.b,site.wear));
            Apply();
            float[] t=type.tyres,u=type.profile;
            float ht=dim.y,hw=dim.x*.5f,len=dim.z*.5f,sill=u[4];
            bool truck=site.model==6;
            float bottom=u[5],end=truck?u[0]-.04f:-len;
            Bound(0,new Vector3(0,(bottom+sill)*.5f,(end+len)*.5f),
                new Vector3(dim.x-.049f,sill-bottom,len-end-.079f));
            Bound(0,new Vector3(0,ht-.053f,(u[1]+u[2])*.5f),
                new Vector3(u[7]*2+.043f,.098f,u[2]-u[1]+.043f));
            if(site.model==7)
                Bound(0,new Vector3(0,ht+.051f,1.11f),new Vector3(1.228f,.143f,1.77f));
            if(truck)Bound(0,new Vector3(0,.946f,(end-len)*.5f),
                new Vector3(dim.x,.498f,end+len-.057f));
            for(int j=0;j<2;j++){
                int s=2*j-1;
                float z1=j==0?u[3]:u[0],z2=j==0?u[2]:u[1];
                float rise=ht-.099f-sill,depth=z2-z1;
                var span=new Vector3(0,rise,depth);
                Bound(1+j,new Vector3(0,(ht+sill)*.5f,(z1+z2)*.5f),
                    new Vector3(u[6]+u[7],span.magnitude,.038f),
                    Quaternion.FromToRotation(Vector3.up,span));
                Bound(3+j,new Vector3(s*(u[6]+u[7])*.5f,(ht+sill)*.5f,(u[0]+u[1]+u[2]+u[3])*.25f),
                    new Vector3(.045f,rise+.046f,(u[3]-u[0]+u[2]-u[1])*.5f),
                    Quaternion.FromToRotation(Vector3.up,new Vector3(s*(u[7]-u[6]),rise,0)));
                Bound(5+j,new Vector3(s*(hw+.076f),sill+.147f,u[3]-(site.model>2?.207f:.269f)),
                    new Vector3(.17f,site.model>2?.16f:.095f,.113f));
                for(int k=0;k<2;k++){
                    int f=1-2*k;
                    bool tall=k==1&&site.model is 2 or 3 or 5 or 7;
                    Bound(7+2*k+j,new Vector3(s*(hw-(k==0?.271f:.225f)),
                        k==0?sill-(site.model<3?.257f:.209f):truck?.67f:sill+(tall?.096f:-.118f),f*len),
                        new Vector3(k==0?.312f:.245f,tall?.546f:.157f,.083f));
                    Bound(11+2*k+j,new Vector3(s*t[3],t[2],t[k]),
                        new Vector3(2*t[4]+.028f,1.877f*t[2],1.78f*t[2]));
                }
            }
            return boxes;
        }
        internal void RestoreBody()
        {
            damage=0;smoked=false;cracks=broken=0;lastBlast=-10;
            a=b=hole=Vector4.zero;
            System.Array.Clear(blows,0,blows.Length);
            for(int i=0;i<parts.Length;i++)if(parts[i]){
                parts[i].enabled=true;
                if(i>=11){
                    var tyre=(BoxCollider)parts[i];var size=tyre.size;
                    size.y=1.877f*spec.tyres[2];tyre.size=size;
                }
            }
            Apply();
        }
        void Apply(){
            surface.SetVector(marksId,new Vector4(broken,cracks,site.glass,site.lower?1:0));
            surface.SetVector(punchA,a);surface.SetVector(punchB,b);surface.SetVector(chipId,hole);
            foreach(var part in pieces)part.SetPropertyBlock(surface);
        }
        void Detach(int slot,Vector3 direction)
        {
            var shell=new GameObject("Torn mirror");
            shell.transform.SetPositionAndRotation(transform.position,transform.rotation);
            shell.AddComponent<MeshFilter>().sharedMesh=owner.kit[site.model*7+5+slot-5];
            var cover=shell.AddComponent<MeshRenderer>();
            cover.sharedMaterial=owner.enamel;
            cover.SetPropertyBlock(surface);
            var mount=shell.AddComponent<BoxCollider>();
            var contact=(BoxCollider)parts[slot];
            mount.center=contact.transform.localPosition;
            mount.size=contact.size;
            shell.layer=2;
            var body=shell.AddComponent<Rigidbody>();
            body.mass=.153f;body.centerOfMass=mount.center;
            shell.transform.position+=(slot==5?-1:1)*transform.right*.135f;
            body.linearVelocity=direction*.435f+Vector3.up*1.22f+(slot==5?-1:1)*transform.right*1.21f;
            body.angularVelocity=new Vector3(-4,2,6);
            Destroy(shell,6.88f);
        }

        void Crease(Vector3 pt,float force){
            float m=Mathf.Min(.83f,.073f+.35f*force);
            if(a.w>.001f&&(pt-(Vector3)a).sqrMagnitude<.144f)a.w=Mathf.Min(1,a.w+m);
            else if(b.w>.001f&&(pt-(Vector3)b).sqrMagnitude<.144f)b.w=Mathf.Min(1,b.w+m);
            else{b=a;a=new Vector4(pt.x,pt.y,pt.z,m);}
        }

        internal bool Crumple(ValleyMapInteractions world,int n,float energy,Vector3 at,Vector3 dir,
                                bool blast=false,bool ram=false)
        {
            if(!world||energy<.022f||n<0||n>=parts.Length)return false;
            int mark=1<<n;
            // OverlapSphere returns one hit per collider. Count the shock
            // once on the chassis and apply the glazing component separately.
            if(blast&&lastBlast==Time.frameCount)return false;
            if(blast)lastBlast=Time.frameCount;
            if(ram)energy=Mathf.Min(2.673f,energy*.46f);
            var hit=transform.InverseTransformPoint(at);
            damage=Mathf.Min(21,damage+Mathf.Min(6,energy));
            bool shower=false;
            if(blast||ram||n==0)Crease(hit,energy);
            if(n==0&&!blast){
                if(ram)world.Cue("metal-land",at,.88f);
            }else if(n!=0&&(broken&mark)==0){
                blows[n]+=energy;
                if(n<=4){
                    cracks|=mark;
                    hole=new Vector4(hit.x,hit.y,hit.z,blows[n]>.42f?2:1);
                    if(blows[n]>=Shatter){broken|=mark;parts[n].enabled=false;shower=true;}
                    else world.Cue("window",at,.229f);
                }else if(n<7&&blows[n]>.586f){
                    broken|=mark;parts[n].enabled=false;
                    if((world.ListenerAt-at).sqrMagnitude<55*55)Detach(n,dir);
                    world.Cue("plastic-break",at,.62f);
                }else if(n is >=7 and <=10&&blows[n]>.412f){
                    broken|=mark;
                    parts[n].enabled=false;shower=true;
                }else if(n>10&&blows[n]>.501f){
                    broken|=mark;
                    var tyre=(BoxCollider)parts[n];var size=tyre.size;
                    tyre.size=new Vector3(size.x,size.y*.89f,size.z);
                    world.Cue("vinyl-contact",at,.81f);
                }
            }
            if(blast){
                for(int k=1;k<=4;k++){
                    if((broken&(1<<k))!=0)continue;
                    float r=(parts[k].ClosestPoint(at)-at).sqrMagnitude;
                    if(r>(energy>3?6.65f:1.73f))continue;
                    blows[k]+=.731f*energy;
                    cracks|=1<<k;
                    if(blows[k]<Shatter)continue;
                    broken|=1<<k;parts[k].enabled=false;shower=true;
                }
            }
            if(shower)world.PaneChips(at);
            if(damage>7.5f&&!smoked){
                smoked=true;
                // Heat vents at the scuttle. The wreck remains solid and
                // cannot cause an automatic chain explosion across a row.
                world.LotHaze(transform.TransformPoint(new Vector3(0,spec.profile[4],spec.tyres[0]+.126f)));
            }
            Apply();
            return true;
        }
    }

    internal sealed partial class ValleyCharacterDemo {
        internal ValleyMapInteractions RoadFacility=>guide?guide.Facilities:null;
    }

    internal sealed class ValleyLotPiece : MonoBehaviour {
        internal ValleyParkedCar parent;
        internal int slot;
        internal string Face=>slot>=11?"vinyl":slot is 5 or 6?"plastic":slot is >=1 and <=4?"glass":"metal";
    }

    internal sealed partial class ValleyMapInteractions {
        internal Vector3 ListenerAt=>player?player.transform.position:Vector3.positiveInfinity;
        internal void LotHaze(Vector3 source){
            if((ListenerAt-source).sqrMagnitude>86*86)return;
            var drift=AtmosphereParticles(source,"Leaking radiator",ParticleLook.Mist,false,
                1.88f,3.41f,.226f,.73f,.23f,.85f,.014f,new Color(.291f,.302f,.308f,.263f));
            for(int j=0;j<28;j++){
                float f=j/28f;
                var puff=new ParticleSystem.EmitParams{
                    position=source+new Vector3(Mathf.Cos(j)*.13f,0,Mathf.Sin(j)*.139f),
                    velocity=Vector3.up*(.42f+.67f*f)+ValleyFlight.Wind*(.102f+.081f*f),
                    startLifetime=4.259f-2*f
                };
                drift.Emit(puff,1);
            }
        }
    }
}
