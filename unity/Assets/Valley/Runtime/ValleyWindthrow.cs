using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // A tree retains one instance index through every LOD, including after a fire.
    // Only the torn plate and its collision proxy are additional objects.
    public sealed partial class ValleyForest
    {
        // One small, shared impulse list for the instanced forest and estate.
        // No per-tree search, scene objects, coroutines or collider movement.
        static readonly int WindCount=Shader.PropertyToID("_ValleyBlastCount");
        static readonly int WindLocations=Shader.PropertyToID("_ValleyBlastSites");
        static readonly int WindAges=Shader.PropertyToID("_ValleyBlastPulses");
        const int WindCapacity=4;
        const float WindTail=1.56f;
        static readonly Vector4[] windSites=new Vector4[WindCapacity],windPulses=new Vector4[WindCapacity];
        static readonly float[] windBegan=new float[WindCapacity];
        static int windEvents,windFrame;
        static UnityEngine.SceneManagement.Scene windScene;
        static bool windPeak,windLog;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBlastWind(){
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=AdvanceBlastWind;
            windEvents=0;
            Shader.SetGlobalFloat(WindCount,0);
        }

        internal static void BlastWind(Vector3 centre,float radius,float strength=1){
            if(!float.IsFinite(centre.sqrMagnitude)||!float.IsFinite(radius)||!float.IsFinite(strength)||
               radius<=0||strength<=0)return;
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(windEvents>0&&scene!=windScene)ResetBlastWind();
            float now=Time.time;
            if(windEvents==0){
                windScene=scene;
                windLog=BattleRules.Has("--blast-wind-log");
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=AdvanceBlastWind;
            }
            float extent=Mathf.Clamp(2.05f*radius+3,4,34);
            float gain=Mathf.Clamp(.40f+radius*.092f,.44f,1.17f)*Mathf.Min(1.5f,strength);
            int slot=windEvents;
            if(slot==WindCapacity){
                // Keep the strongest remaining waves when several charges
                // reach this frame together.
                float least=float.PositiveInfinity;
                for(int i=0;i<windEvents;i++){
                    float pressure=windPulses[i].y*Mathf.Exp((windBegan[i]-now)*2.6f);
                    if(pressure<least){least=pressure;slot=i;}
                }
                if(least>gain)return;
            }else windEvents++;
            windSites[slot]=new Vector4(centre.x,centre.y,centre.z,1/(extent*extent));
            windPulses[slot]=new Vector4(0,gain,extent*.024f+WindTail,0);
            windBegan[slot]=now;
            windFrame=-1;
            windPeak=false;
            if(windLog)Debug.Log($"BLAST-WIND BEGIN centre={centre:F2} span={extent:F2} gain={gain:F2} active={windEvents}");
        }

        // Age from scaled simulation time once per rendered frame. Mirrors,
        // shadows, the depth prepass and both cameras use the same phase.
        static void AdvanceBlastWind(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera){
            if(windFrame==Time.frameCount)return;
            windFrame=Time.frameCount;
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene()!=windScene){
                ResetBlastWind();return;
            }
            float now=Time.time,maxAge=0;
            for(int i=windEvents-1;i>=0;i--){
                float age=now-windBegan[i];
                if(age>=windPulses[i].z||age<0){
                    int last=--windEvents;
                    windSites[i]=windSites[last];windPulses[i]=windPulses[last];windBegan[i]=windBegan[last];
                    continue;
                }
                windPulses[i].x=age;
                maxAge=Mathf.Max(maxAge,age);
            }
            if(windEvents==0){
                ResetBlastWind();
                if(windLog)Debug.Log("BLAST-WIND END active=0");
                return;
            }
            Shader.SetGlobalVectorArray(WindLocations,windSites);
            Shader.SetGlobalVectorArray(WindAges,windPulses);
            Shader.SetGlobalFloat(WindCount,windEvents);
            if(windLog&&!windPeak&&maxAge>=.13f){
                windPeak=true;
                Debug.Log($"BLAST-WIND CREST age={maxAge:F3} active={windEvents} camera={camera.name}");
            }
        }

        readonly Dictionary<string,Material> exposed=new();
        readonly List<Windfall> falls=new();
        readonly GameObject[] plates=new GameObject[3];
        Vector3[] tippedCrown;
        bool[] tipped;
        Matrix4x4[] twigPose;
        readonly Collider[] brushes=new Collider[26];

        sealed class Windfall
        {
            public int index;
            public Transform pivot;
            public Vector3 rest, tip;
            public CapsuleCollider log;
            public ValleyFallen mass;
            public float span, radius, nextCheck, nextSound, until;
            public int lastActor;
            public Vector3 lastAt;
            public bool active;
            public ValleyAudio audio;
        }

        void RootStock()=>Stock(bark,plates,exposed);

        internal static void Stock(Material bark,GameObject[] plates,Dictionary<string,Material> exposed){
            for(int i=0;i<plates.Length;i++)plates[i]=Resources.Load<GameObject>("Street/Root"+i);
            foreach(string id in new[]{"Bark","Straw","Clay","Loam"}){
                var m=new Material(bark){name="Torn "+id};
                m.DisableKeyword("VALLEY_TREE");
                m.SetColor("_BaseColor",id switch{
                    "Straw"=>new Color(.94f,.77f,.53f),
                    "Bark"=>new Color(.57f,.41f,.29f),
                    "Clay"=>new Color(.52f,.35f,.215f),
                    _=>new Color(.315f,.228f,.153f)
                });
                if(id is "Clay" or "Loam"){
                    m.SetFloat("_Kind",97);
                    m.SetFloat("_Smoothness",id=="Loam"?.29f:.16f);
                }
                exposed[id]=m;
            }
        }

        internal static void TornBase(Transform node,int choice,Quaternion turn,float radius,
            GameObject[] plates,Dictionary<string,Material> exposed){
            var sample=plates[choice];
            if(sample){
                float size=Mathf.Clamp(radius/.21f,.46f,1.74f);
                var plate=new GameObject("Torn root plate").transform;
                plate.SetParent(node,false);
                plate.localRotation=turn;
                plate.localScale=new Vector3(size,size*.91f,size);
                foreach(var part in sample.GetComponentsInChildren<MeshFilter>()){
                    if(!exposed.TryGetValue(part.name,out var material))continue;
                    var piece=new GameObject(part.name);
                    piece.transform.SetParent(plate,false);
                    piece.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                    piece.AddComponent<MeshRenderer>().sharedMaterial=material;
                }
            }
        }

        internal void CharStanding(Vector3 at)
        {
            if(recipe==null)return;
            int best=-1;float r=.64f;
            for(int i=0;i<recipe.Length;i++){
                var tree=recipe[i];
                float d=(new Vector2(tree.x-at.x,tree.z+at.z)).sqrMagnitude;
                if(d>=r||Down(tree))continue;
                r=d;best=i;
            }
            if(best>=0)StripCrown(best);
        }

        Windfall Unseat(int index,Vector3 root,ValleyAudio audio){
            var tree=recipe[index];
            float radius=Mathf.Clamp(tree.height*tree.width*.024f,.058f,.44f);
            var node=new GameObject("Overturned bole").transform;
            node.SetParent(transform,false);
            node.position=root;
            TornBase(node,(index*7+tree.variant)%3,ValleyManifest.Turn(tree.angle),radius,plates,exposed);
            var trunk=node.gameObject.AddComponent<CapsuleCollider>();
            trunk.enabled=false;
            float span=tree.height*.58f;
            trunk.direction=1;
            trunk.radius=radius*.91f;
            trunk.height=span+.11f;
            trunk.center=Vector3.up*(span*.5f-.023f);
            node.gameObject.AddComponent<ValleySurface>().bank="outdoorWood";
            var fall=new Windfall{index=index,rest=root,span=span,radius=radius,log=trunk,pivot=node,audio=audio};
            fall.mass=node.gameObject.AddComponent<ValleyFallen>();
            fall.mass.span=span;fall.mass.radius=trunk.radius;
            falls.Add(fall);
            tipped??=new bool[recipe.Length];
            tippedCrown??=new Vector3[recipe.Length];
            twigPose??=new Matrix4x4[recipe.Length];
            tipped[index]=true;
            return fall;
        }

        // Sample the landing along the SOLID portion. Flat terrain under a
        // bank is not a useful support, nor are passing riders, vehicles or leaves.
        float SettleTilt(Windfall fall,Vector3 advance,float baseline)
        {
            float rise=-1.4f;
            for(int k=1;k<=5;k++){
                float s=fall.span*k*.2f;
                var p=fall.rest+advance*s;
                int hits=Physics.RaycastNonAlloc(p+Vector3.up*4,Vector3.down,landing,9,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<hits;i++){
                    var h=landing[i];
                    if(h.normal.y<.48f||h.collider.attachedRigidbody||h.collider is CharacterController||
                        h.collider.GetComponentInParent<ValleyHouseArmor>()||h.collider.GetComponentInParent<ValleyCharacterDemo>()||
                        h.collider.GetComponentInParent<ValleyBicycle>()||h.collider.GetComponentInParent<ValleyPlayer>())continue;
                    rise=Mathf.Max(rise,(h.point.y-p.y-.042f)/s);
                }
            }
            return rise<=-1.35f?baseline:Mathf.Clamp(90-Mathf.Atan(rise)*Mathf.Rad2Deg,57,111);
        }
        readonly RaycastHit[] landing=new RaycastHit[20];

        void PoseBole(Windfall f,Matrix4x4 standing,Quaternion swing,float raise)
        {
            Vector3 lift=Vector3.up*((.038f+f.radius)*raise)+f.mass.slide;
            f.pivot.SetPositionAndRotation(f.rest+lift,swing);
            var m=Matrix4x4.TRS(f.rest+lift,swing,Vector3.one)*Matrix4x4.Translate(-f.rest)*standing;
            trees[f.index]=twigPose[f.index]=m;
            tippedCrown[f.index]=m.MultiplyPoint3x4(new Vector3(0,.55f,0));
            f.tip=m.MultiplyPoint3x4(new Vector3(0,.765f,0));
            reusable=false;
        }
        internal Collider DownLog(ValleyManifest.Tree tree){
            foreach(var f in falls)if(recipe[f.index]==tree)return f.log;
            return null;
        }

        // Brush a crown without moving the trunk/collision or oscillating a
        // standing character. Use the same phase in perspective and mirrors.
        void LateUpdate()
        {
            if(falls.Count==0||!localPlayer||Time.timeScale<=0)return;
            float now=Time.time;
            foreach(var f in falls){
                if(!f.active)continue;
                var tree=recipe[f.index];
                if(now>=f.nextCheck){
                    f.nextCheck=now+.083f;
                    int id=0;Vector3 p=default;
                    float width=Mathf.Clamp(tree.height*.19f,.67f,2.66f);
                    if((localPlayer.transform.position-f.tip).sqrMagnitude<62*62){
                        int n=Physics.OverlapCapsuleNonAlloc(tippedCrown[f.index],f.tip,width,brushes,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                        for(int k=0;k<n;k++){
                            var c=brushes[k];
                            if(c==f.log)continue;
                            if(c is not CharacterController&&!c.GetComponentInParent<ValleyBicycle>()&&
                                !c.GetComponentInParent<ValleyHouseArmor>()&&!c.GetComponentInParent<ValleyCharacterDemo>())continue;
                            id=c.GetHashCode();p=c.bounds.center;
                            if(id==f.lastActor)break;
                        }
                    }
                    if(id!=0&&(id!=f.lastActor||(f.lastAt-p).sqrMagnitude>.00058f)){
                        f.until=now+.57f;
                        if(f.nextSound<=now&&f.audio){
                            f.nextSound=now+.31f+.1f*Mathf.Sin(f.index+now*5.4f);
                            f.audio.WorldCue((f.index&1)==0?"grassBrush":"leafCrawl",p,.25f);
                        }
                    }
                    f.lastActor=id;f.lastAt=p;
                }
                if(f.until==0)continue;
                float a=Mathf.Clamp01((f.until-now)/.57f);
                float angle=a*a*(.65f*Mathf.Sin(now*26+f.index)+.45f*Mathf.Sin(now*17));
                var anchor=tippedCrown[f.index];
                twigPose[f.index]=Matrix4x4.TRS(anchor,Quaternion.AngleAxis(angle,Vector3.up),Vector3.one)
                    *Matrix4x4.Translate(-anchor)*trees[f.index];
                reusable=false;
                if(a<=0)f.until=0;
            }
        }
    }
}
