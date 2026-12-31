using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal static class CyclePalette
    {
        // Three factory baskets, the two pierced mouldings and a vented grille.
        internal static readonly int[] BasketColour={3,1,2,4,5,1,6};
        internal static readonly string[] Names={"ORIGINAL","PLAY YARD","SEA BLUE","CHERRY","PINK","LEMON","LIME","RACER"};
        static readonly int[] basketId={0,1,5,2,4,2,1,0};
        internal static void Reset(int[] options,int model){
            System.Array.Clear(options,0,options.Length);
            options[9]=model;
            options[0]=basketId[model];
            options[5]=model is 1 or 3 or 5 or 7?1:0;
        }
        // The columns match child_cycle.py, channels 1..21.
        // Enamel, fork, bars, guards, hoop, tread, saddle top, skirt, band, rims,
        // chaincase, basket, siren, bell, grips, levers, stabiliser, button cap,
        // piping, reflector and pedals. Keep hardware out of the paint channels.
        static readonly uint[][] kits={
            new uint[]{0xc42636,0xc42636,0x92bbd5,0x2da96c,0xcb2836,0xeaca4e,0xf3ce4a,0x24222b,0x161821,0xffdc54,0xf9d349,0xffcf32,0x4aa6df,0x31c58e,0x292833,0x374789,0xd73c34,0xfed350,0xebe4cb,0xe92e28,0x2b2a34},
            new uint[]{0x183c92,0x2044a0,0x222531,0x47b461,0xe13d33,0x242632,0xffce45,0x222431,0xee7d25,0x44a5e5,0xffc51c,0x204eb8,0xf8d138,0x235ec9,0x20212b,0x252630,0xfbd442,0x373741,0xffda59,0xcd2525,0x282930},
            new uint[]{0x7dcaff,0x8bd4fa,0x8dcdfa,0x2350b4,0x2455bd,0x29cddf,0x1f2839,0x225bbe,0xffd659,0x2152b4,0x8ad1ef,0x284bb4,0x4194db,0x1cbd82,0x24252d,0x273bab,0x2467be,0xfbe65b,0x182976,0xf32a38,0x277cce},
            new uint[]{0xe12e28,0xffcd20,0xffd42c,0xe73332,0xe62f2c,0x292831,0x262528,0xde2523,0xfec933,0xffca26,0xfbd72b,0xed352e,0xef3438,0xdb2a35,0x292831,0x242533,0xdd3028,0xfadb34,0xf17856,0xed2631,0x191820},
            new uint[]{0xfa98b9,0xffa7bf,0xffa1bd,0xfce3c5,0xca1d72,0xf5cdc0,0xfce3dd,0xec96ae,0xffdedd,0xf79cb0,0xed8aaa,0xd93878,0xb92243,0xf77395,0xbd7756,0xefa1ca,0xfcaea0,0xf3eeae,0xb53b62,0xd92235,0xea82ab},
            new uint[]{0xf9c92a,0xfbc729,0x232630,0xbce432,0x232735,0x282732,0x22242e,0x24262a,0xfadb28,0xd42536,0xf6dc77,0xed322d,0x23c4e7,0xe83b38,0x272731,0x2b2d33,0xe32c28,0x22212a,0xf1d986,0xdf2e2c,0x1b1f28},
            new uint[]{0x338f54,0x378750,0x181c2c,0x88dab6,0x303443,0x24252f,0xfce2a3,0x272632,0x292a34,0x2f64b5,0x5fbd8c,0x3454b7,0x3fb5d9,0x42c48c,0x292932,0x272933,0xd6b23c,0x252831,0xf7de98,0xda3535,0x2a2b30},
            new uint[]{0x234aa6,0xffca24,0x1e46a8,0x4784cb,0x1c46ad,0x232731,0xf5b736,0x202337,0x211f26,0xffdb2f,0xffd42a,0xfcd02a,0x3676b6,0x31bb91,0x242332,0x2d3036,0xdc3333,0xf6ca38,0xe3c99b,0xe12735,0x232635}
        };
        internal static Color Swatch(int style,int channel){
            uint c=kits[style][channel-1];
            return new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        }
        internal static void Mix(Material material,int[] settings,Vector4[] palette){
            for(int channel=1;channel<=21;channel++){
                Color c=Swatch(settings[9],channel);
                int group=channel switch{
                    12=>0,3 or 13=>1,10=>2,17=>4,7=>6,11=>7,1 or 2 or 5=>8,_=>-1
                };
                if(group==0&&settings[0]!=basketId[settings[9]])c=IndexFit.Paint[BasketColour[settings[0]]];
                else if(group>0&&settings[group]!=0)c=IndexFit.Paint[settings[group]];
                palette[channel]=new Vector4(c.r,c.g,c.b,1/Swatch(0,channel).maxColorComponent);
            }
            material.SetVectorArray("_Paint",palette);
        }
    }

    public sealed partial class ValleyBicycle
    {
        static readonly Dictionary<int,Mesh> fittings=new();
        static Shader enamel;
        readonly Vector4[] swatches=new Vector4[22];
        readonly List<MeshFilter> cycleFilters=new();
        int[] finish;
        MeshFilter shell;
        Renderer tailGlass;
        Light rearLamp;
        Transform hornButton;
        Material paint;
        Vector3 keyRest;
        internal bool HasEnamel=>paint!=null;
        internal int EnamelParts=>cycleFilters.Count;
        internal void RandomFinish(){
            finish=new int[10];
            CyclePalette.Reset(finish,Random.Range(0,CyclePalette.Names.Length));
            finish[3]=Random.Range(0,3);
            finish[5]=Random.Range(0,2);
            ApplyFinish();
        }
        internal void KeepFinish()=>finish=(int[])IndexFit.Cycle.Clone();
        void OnDestroy(){
            // Detached fragments retain the paint for their remaining lifetime.
            if(paint)Destroy(paint,26);
        }
        internal static void PrepareFittings(){
            if(fittings.Count>0&&enamel)return;
            enamel=Resources.Load<Shader>("Street/CyclePaint");
            foreach(var model in Resources.LoadAll<Mesh>("Street/Cycle"))
                fittings[int.Parse(model.name.Split('-')[1])]=model;
        }
        // Prepare only immutable catalogue geometry. One mesh per rendered frame,
        // after the first active bicycle has loaded the catalogue. If the owner goes
        // away, a later spawn can finish the list. Hits never wait for this work.
        static ValleyBicycle chipOwner;
        static bool chipsReady;
        System.Collections.IEnumerator PrepareChips(){
            yield return null;
            // A newly mounted basket replaces the two original panels. Include all
            // three selectable shells, their common stays and the added horn trim.
            for(int id=6600;id<=6604;id++)
                if(fittings.TryGetValue(id,out var extra)&&
                    ValleyBicyclePart.PrimeChips(extra,id==6604?"horn":"basket"))yield return null;
            foreach(var part in recipe.parts){
                if(part.kind is not ("plastic" or "siren")||part.key.StartsWith("bead_")||
                    part.key=="basket"||part.meshes==null)continue;
                foreach(var id in part.meshes)
                    if(fittings.TryGetValue(id,out var mesh)&&ValleyBicyclePart.PrimeChips(mesh,part.key))
                        yield return null;
            }
            chipsReady=true;
            chipOwner=null;
            ValleyBicyclePart.ReportChips();
        }
        void FitCycle(){
            PrepareFittings();
            if(!chipsReady&&!ValleyBicyclePart.FreshChips&&recipe?.parts!=null&&
                (!chipOwner||!chipOwner.gameObject.activeInHierarchy)){
                chipOwner=this;
                StartCoroutine(PrepareChips());
            }
            paint=new Material(enamel){name="Cycle enamel",enableInstancing=true};
            // Only change the art. The conservative contact hulls keep their
            // original axes, the suspension, hit routing and all hand sockets.
            foreach(var f in GetComponentsInChildren<MeshFilter>(true)){
                var name=f.sharedMesh?f.sharedMesh.name:"";
                if(!name.StartsWith("ValleyMesh-")||!int.TryParse(name.Split('-')[1],out int id)||
                   !fittings.TryGetValue(id,out var asset))continue;
                f.sharedMesh=asset;
                var renderer=f.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=paint;
                cycleFilters.Add(f);
                if(id==5519)tailGlass=renderer;
                if(id==5551)hornButton=f.transform;
            }
        }
        MeshFilter MountPart(Transform parent,string label,int id){
            var go=new GameObject(label);
            go.transform.SetParent(parent,false);
            go.layer=parent.gameObject.layer;
            var f=go.AddComponent<MeshFilter>();
            f.sharedMesh=fittings[id];
            go.AddComponent<MeshRenderer>().sharedMaterial=paint;
            cycleFilters.Add(f);
            return f;
        }
        void MountBasket(){
            var basket=Part("basket").transform;
            foreach(var f in basket.GetComponentsInChildren<MeshFilter>(true))f.gameObject.SetActive(false);
            basket.localPosition=new Vector3(0,.061f,0);
            shell=MountPart(basket,"Pierced basket",6600);
            MountPart(basket,"Crown stays and back plate",6603);
            MountPart(Part("horn").transform,"ET horn skirt and clamp",6604);
            keyRest=Part("button").transform.localPosition;
            var box=shell.gameObject.AddComponent<BoxCollider>();
            box.center=new(0,-.006f,-.163f);
            box.size=new(.303f,.19f,.196f);
            var lamp=new GameObject("Rear lens").transform;
            lamp.SetParent(Part("backrest").transform,false);
            lamp.localPosition=new(0,.73f,.51f);
            rearLamp=lamp.gameObject.AddComponent<Light>();
            rearLamp.type=LightType.Point;
            rearLamp.range=.48f;
            rearLamp.shadows=LightShadows.None;
            ApplyFinish();
        }
        internal void ApplyFinish(){
            var options=finish??IndexFit.Cycle;
            CyclePalette.Mix(paint,options,swatches);
            shell.sharedMesh=fittings[6600+options[0]%3];
            // The two alternate pressings share the same socket and lens.
            // Widen the moulding about its mounting point, not along the stem.
            int type=options[1];
            Part("siren").transform.localScale=type==0?Vector3.one:type%2==1?
                new(.92f,1f,1.045f):new(1.076f,1f,.966f);
            Part("dome").transform.localScale=type==0?Vector3.one:type%2==1?
                new(.92f,1.27f,1.045f):new(1.076f,.82f,.966f);
            ShowBeads(options[5]==0);
            UpdateBeads(0,0);
            if(tailGlass){
                var block=new MaterialPropertyBlock();
                tailGlass.GetPropertyBlock(block);
                block.SetColor("_EmissionColor",options[3]==0?Color.black:options[3]==1?Color.red*2:new Color(2,.5f,0));
                tailGlass.SetPropertyBlock(block);
            }
            rearLamp.enabled=options[3]!=0;
            rearLamp.color=options[3]==1?Color.red:new Color(1,.35f,.02f);
            rearLamp.intensity=1.6f;
        }
        // Keep the bell clamp, stem and lower skirt fixed. Squeeze the rubber
        // only, preserving its seat even during a short tap.
        float keyTravel;
        void PressHorn(float dt){
            keyTravel=Mathf.MoveTowards(keyTravel,SirenHeld?1:0,(SirenHeld?19:14)*dt);
            if(!Part("button").Detached)
                Part("button").transform.localPosition=keyRest+Vector3.down*(.0045f*keyTravel);
            if(hornButton&&!Part("horn").Detached){
                hornButton.localScale=new Vector3(1,1-.51f*HornPressure,1);
                hornButton.localPosition=Vector3.up*(.00612f*HornPressure);
            }
        }
    }
}
