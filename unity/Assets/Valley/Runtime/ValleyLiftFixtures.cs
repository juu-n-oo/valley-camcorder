using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyLift
    {
        // Explicit VCM identities from tools/unity/block_lift.py, independent
        // of the order in which Resources enumerates subassets.
        const int Hall=0,Outer=1,Inner=2,Car=3,Bottom=4,Mid=5,Top=6,Keys12=7,Silver=11,Slab=12;
        const float HallZ=-.096f,InnerZ=-.204f,BoardX=.767f;
        // Match the authored rail, frame and silver backing. A standing child
        // can see their head and upper body without tilting the mirror.
        internal const float RailHeight=.618f,MirrorY=1.30f,MirrorZ=-2.321f;
        internal const float MirrorHalfWidth=.605f,MirrorHalfHeight=.610f;
        static readonly Mesh[] models=new Mesh[13];
        static Material wall,steel,mirror;
        static MaterialPropertyBlock circuits;
        static readonly int Signals=Shader.PropertyToID("_LiftCar"),Contact=Shader.PropertyToID("_LiftTap");
        static bool Catalogue()
        {
            if(wall&&steel&&mirror)return true;
            foreach(var m in Resources.LoadAll<Mesh>("Block/Lift")){
                for(int i=0;i<models.Length;i++)if(m.name=="ValleyMesh-"+i+"-0")models[i]=m;
            }
            foreach(var m in models)if(!m)return false;
            Shader surface=Resources.Load<Shader>("Block/LiftFinish");
            Shader glass=Shader.Find("Valley/Weathered Surface");
            if(!surface||!surface.isSupported||!glass)return false;
            wall=new Material(surface){name="Apartment landings",enableInstancing=true};
            steel=new Material(surface){name="Lift brushed steel",enableInstancing=true};
            steel.SetFloat("_Inside",1);
            mirror=new Material(glass){name="Silvered car glass"};
            circuits=new MaterialPropertyBlock();
            return true;
        }
        static void DisposeAssets()
        {
            if(wall)Destroy(wall);
            if(steel)Destroy(steel);
            if(mirror)Destroy(mirror);
            wall=steel=mirror=null;
            circuits=null;
            System.Array.Clear(models,0,models.Length);
        }
        static Transform Child(Transform parent,string name,Vector3 local=default)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=local;
            return t;
        }
        static MeshRenderer Model(Transform t,int index,Material finish,bool casts=false)
        {
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=models[index];
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=finish;
            if(!casts)renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer;
        }
        static BoxCollider Solid(Transform t,Vector3 c,Vector3 extents,string sound="metal")
        {
            if(!t.TryGetComponent<ValleySurface>(out var surface)){
                surface=t.gameObject.AddComponent<ValleySurface>();
                surface.bank=sound;
                surface.architecture=true;
            }
            var box=t.gameObject.AddComponent<BoxCollider>();
            box.center=c;box.size=extents;
            return box;
        }

        sealed class Plate
        {
            internal MeshRenderer mesh;
            internal BoxCollider face;
            internal int focus,stamp,pushed;
            internal float pressedAt;
            Vector4 state,tap;
            internal void Clear(){
                focus=stamp=pushed=0;pressedAt=-1;
                state=tap=default;
            }
            internal void Draw(int floor,int direction,int lights,int level)
            {
                float age=Time.time-pressedAt;
                int push=age>=0&&age<.31f?pushed:0;
                float travel=push==0?0:Mathf.Min(1,Mathf.Min(age*19,(.31f-age)*6));
                var powered=new Vector4(floor,direction,lights,level);
                var key=new Vector4(push,travel,Time.frameCount-stamp<=1?focus:0,0);
                if(powered==state&&key==tap)return;
                state=powered;tap=key;
                circuits.SetVector(Signals,state);
                circuits.SetVector(Contact,tap);
                mesh.SetPropertyBlock(circuits);
            }
        }
        sealed class Gate
        {
            internal Transform left,right;
            internal MeshRenderer shell,panelL,panelR;
            internal readonly Plate plate=new();
            internal bool visible=true,detail=true;
            internal BoxCollider floor;
            internal void Reveal(bool show,bool closer)
            {
                if(visible!=show){visible=show;shell.enabled=panelL.enabled=panelR.enabled=show;}
                if(detail!=closer){detail=closer;plate.mesh.enabled=closer;}
            }
            internal void Position(float door,float z)
            {
                float center=.26f+.526f*door;
                left.localPosition=new Vector3(-center,0,z);
                right.localPosition=new Vector3(center,0,z);
            }
        }
        Gate[] gates;
        Transform cabin;
        MeshRenderer silver;
        Light lamp;
        Gate BuildGate(Transform t,int n,int plateIndex)
        {
            bool car=n==0;
            var skin=car?steel:wall;
            var g=new Gate{
                shell=Model(t,car?Car:Hall,skin),
                left=Child(t,"Left slide"),right=Child(t,"Right slide")
            };
            g.panelL=Model(g.left,car?Inner:Outer,skin);
            g.panelR=Model(g.right,car?Inner:Outer,skin);
            Solid(g.left,new(0,1.06f,0),new(.52f,2.12f,.044f));
            Solid(g.right,new(0,1.06f,0),new(.52f,2.12f,.044f));
            var panel=Child(t,car?"Cabin switches":"Direction switches");
            g.plate.mesh=Model(panel,plateIndex,skin);
            g.plate.face=car?Solid(panel,new(BoardX,1.28f,-.365f),new(.323f,1.554f,.054f)):
                Solid(panel,new(-.777f,1.24f,.025f),new(.151f,.39f,.046f));
            g.Position(0,car?InnerZ:HallZ);
            return g;
        }
        void Assemble()
        {
            gates=new Gate[Floors+1];
            float height=Floors*LiftDispatch.Pitch;
            // Only the front has repeated openings. Side and rear collision
            // remain continuous all the way from the pit to the roof.
            for(int d=-1;d<=1;d+=2)
                Solid(transform,new(1.32f*d,height*.5f,-1.36f),new(.12f,height,2.72f),"indoorStone");
            Solid(transform,new(0,height*.5f,-2.66f),new(2.52f,height,.12f),"indoorStone");
            for(int i=0;i<2;i++){
                var end=Child(transform,i==0?"Pit":"Lintel",new(0,i==0?-.242f:height-.061f,0));
                Model(end,Slab,wall,true);
                Solid(end,new(0,0,-1.36f),new(2.76f,.12f,2.72f),"indoorStone");
            }
            for(int n=1;n<=Floors;n++){
                var t=Child(transform,$"Landing {n}",Vector3.up*LiftDispatch.Level(n));
                var g=gates[n]=BuildGate(t,n,n==1?Bottom:n==Floors?Top:Mid);
                for(int d=-1;d<=1;d+=2)
                    Solid(t,new(d*.89f,1.405f,-.027f),new(.74f,2.81f,.086f));
                // The 74 mm threshold above is its own walking surface.
                // Do not share its top plane with this storey's lintel.
                Solid(t,new(0,2.428f,-.035f),new(1.04f,.616f,.07f));
                g.floor=Solid(t,new(0,-.037f,-.07f),new(1.04f,.074f,.14f));
            }
            cabin=Child(transform,"Lift cabin");
            var deck=gates[0]=BuildGate(cabin,0,Keys12+Floors-12);
            var frame=cabin.gameObject.AddComponent<Rigidbody>();
            frame.useGravity=false;
            frame.isKinematic=true;
            frame.interpolation=RigidbodyInterpolation.None;
            // The 5 mm sill gap is outside the travelling collider. There is
            // no fixed floor beneath the car at any intermediate level.
            deck.floor=Solid(cabin,new(0,-.063f,-1.300f),new(2.204f,.126f,2.31f));
            Solid(cabin,new(0,2.269f,-1.30f),new(2.2f,.236f,2.295f));
            Solid(cabin,new(0,1.076f,-2.387f),new(2.024f,2.152f,.145f));
            Solid(cabin,new(0,2.176f,-.30f),new(2.02f,.112f,.09f));
            for(int d=-1;d<=1;d+=2){
                Solid(cabin,new(d*1.052f,1.07f,-1.394f),new(.104f,2.14f,2.12f));
                Solid(cabin,new(d*.807f,1.06f,-.30f),new(.574f,2.12f,.09f));
                Solid(cabin,new(d*.954f,RailHeight,-1.338f),new(.111f,.049f,1.71f));
            }
            Solid(cabin,new(0,RailHeight,-2.293f),new(1.79f,.049f,.115f));
            var pane=Child(cabin,"Silver",new(0,MirrorY,MirrorZ));
            pane.localRotation=Quaternion.Euler(0,180,0);
            silver=Model(pane,Silver,mirror);
            silver.enabled=false;
        }

        bool Ready()
        {
            if(!cabin||!silver||Floors<12||Floors>15||gates.Length!=Floors+1||Moving&&Door!=0)return false;
            for(int i=0;i<gates.Length;i++){
                var g=gates[i];
                if(!g.shell||!g.panelL||!g.panelR||!g.floor||!g.floor.enabled||!g.plate.face||!g.plate.mesh)return false;
                float position=i==0?Height:LiftDispatch.Level(i);
                if(Mathf.Abs(g.shell.transform.localPosition.y-position)>.001f)return false;
                float expected=.26f+(i==0||i==Floor?Door:0)*.526f;
                if(Mathf.Abs(g.left.localPosition.x+expected)>.0002f||Mathf.Abs(g.right.localPosition.x-expected)>.0002f)return false;
            }
            return true;
        }
        void ResetPanels(){
            for(int i=0;i<gates.Length;i++){
                var g=gates[i];
                g.Position(0,i==0?InnerZ:HallZ);
                g.plate.Clear();
                g.Reveal(false,false);
            }
            nearest=furthest=0;
            inSight=false;
            if(lamp)lamp.enabled=false;
        }
        void Slide(int landing,float opening)
        {
            gates[0].Position(opening,InnerZ);
            gates[landing].Position(opening,HallZ);
        }
        bool inSight;
        int nearest,furthest;
        void Present(Vector3 ear,float dt,bool listen=true)
        {
            float distance=(ear-sill).sqrMagnitude;
            if(distance>84*84&&!inSight)return;
            var local=Relative(ear);
            float planar=local.x*local.x+local.z*local.z;
            float dy=local.y-Height-1.29f;
            bool visible=planar<=54*54&&distance<84*84;
            if(!visible&&!inSight)return;
            inSight=visible;
            int f=1+Mathf.FloorToInt(local.y/LiftDispatch.Pitch);
            int range=planar>21*21?4:2;
            int a=visible?Mathf.Max(1,f-range):0;
            int b=visible?Mathf.Min(Floors,f+range):0;
            if(a>b)a=b=0;
            if(a!=nearest||b!=furthest){
                if(nearest!=0)for(int i=nearest;i<=furthest;i++)
                    if(i<a||i>b)gates[i].Reveal(false,false);
                nearest=a;furthest=b;
            }
            if(a!=0)for(int i=a;i<=b;i++){
                bool detail=planar<23*23&&Mathf.Abs(i-f)<=1;
                var g=gates[i];
                g.Reveal(true,detail);
                if(!detail)continue;
                int lights=(run.Lit(i,1)?1<<18:0)|(run.Lit(i,-1)?1<<19:0);
                g.plate.Draw(Floor,Direction,lights,i);
            }
            bool close=planar<18*18&&Mathf.Abs(dy)<4;
            var car=gates[0];
            car.Reveal(close,close);
            if(close)car.plate.Draw(Floor,Direction,run.Inside,0);
            bool bright=close&&Mathf.Abs(dy)<1.48f&&Mathf.Abs(local.x)<3.7f&&
                (Contains(ear)||Door>.06f&&local.z<3.4f&&local.z>-.45f);
            if(bright&&!lamp){
                lamp=Child(cabin,"Twin tubes",new(0,2.076f,-1.319f)).gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.range=2.66f;
                lamp.color=new Color(.979f,1,.922f);
                lamp.intensity=.88f;
                lamp.shadows=LightShadows.None;
                lamp.renderMode=LightRenderMode.Auto;
            }
            if(lamp&&lamp.enabled!=bright)lamp.enabled=bright;
            if(listen)Mix(local,dt);
        }
        // Reuse the same off-axis projection and restored full player as
        // the guest-room mirrors. The image plane moves with the cabin.
        internal static MeshRenderer Reflector(Camera observer,Plane[] frustum)
        {
            if(!ValleyQuarter.Live)return null;
            var eye=observer.transform.position;
            for(int i=0;i<bank.Count;i++){
                var car=bank[i];
                if(!car.inSight)continue;
                var p=car.Relative(eye);
                if(p.y<car.Height+.045f||p.y>car.Height+2.14f||Mathf.Abs(p.x)>1.36f||
                    p.z< -2.179f||p.z>(car.Door>.58f?1.31f:-.255f))continue;
                GeometryUtility.CalculateFrustumPlanes(observer,frustum);
                Bounds area=new(car.silver.transform.position,new(1.54f,2*MirrorHalfHeight+.02f,1.54f));
                if(GeometryUtility.TestPlanesAABB(frustum,area))return car.silver;
            }
            return null;
        }
    }
}
