using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // One car and one continuous shaft in each stair core. The dispatcher
    // runs even when the detail renderers are outside the listener's range.
    [DefaultExecutionOrder(-205)]
    internal sealed partial class ValleyLift : MonoBehaviour
    {
        static readonly List<ValleyLift> bank=new(24);
        internal static IReadOnlyList<ValleyLift> All=>bank;
        internal static ValleyLift Find(int number){
            for(int i=0;i<bank.Count;i++)if(bank[i]&&bank[i].Number==number)return bank[i];
            return null;
        }
        internal static ValleyLift CabinAt(Vector3 world)
        {
            if(!ValleyQuarter.Live)return null;
            for(int i=0;i<bank.Count;i++){
                var car=bank[i];
                if(car.Contains(world)&&car.Usable)return car;
            }
            return null;
        }
        internal static ValleyLift Build(Transform parent,Vector3 localThreshold,Quaternion localRotation,int floors,int number)
        {
            for(int i=bank.Count-1;i>=0;i--)if(!bank[i])bank.RemoveAt(i);
            if(!parent||floors<12||floors>15||Find(number)||!Catalogue()){
                Debug.LogError($"LIFT cannot install {number} floors={floors}");return null;
            }
            var root=new GameObject($"Lift {number}");
            root.transform.SetParent(parent,false);
            root.transform.SetLocalPositionAndRotation(localThreshold,localRotation);
            var car=root.AddComponent<ValleyLift>();
            car.Number=number;
            car.run=new LiftDispatch(floors);
            car.Cast();
            car.Assemble();
            car.Restore();
            if(bank.Count==0)UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=RefreshObserver;
            bank.Add(car);
            return car;
        }
        static Vector3 lastObserver;
        // A spectator can cross the entire map after the early physics update.
        // Re-evaluate the visible landings before culling that first frame,
        // without advancing the lift, touching audio or following mirror cameras.
        static void RefreshObserver(UnityEngine.Rendering.ScriptableRenderContext context,Camera eye){
            if(!driver||!eye||(eye!=driver.view&&eye!=ValleyStrategicView.Overhead))return;
            var at=eye.transform.position;
            if((at-lastObserver).sqrMagnitude<.09f)return;
            lastObserver=at;
            for(int i=0;i<bank.Count;i++)if(bank[i]&&bank[i].Usable)bank[i].Present(at,0,false);
        }
        internal static void ResetAll(){
            for(int i=0;i<bank.Count;i++)if(bank[i])bank[i].Restore();
        }
        internal static bool CheckAll()
        {
            int installed=0;
            foreach(var wing in ValleyTower.All){
                if(wing.threshold?.Length!=3)continue;
                var car=Find(wing.number);
                if(!car||car.Floors!=wing.top||!car.Ready())return false;
                installed++;
            }
            return installed>0&&installed==bank.Count;
        }

        LiftDispatch run;
        internal int Number {get;private set;}
        internal int Floors=>run.Floors;
        internal int Floor=>run.Floor;
        internal int Direction=>run.Direction;
        internal int Queue=>run.Queue;
        internal float Height=>run.Height;
        internal float Door=>run.Door;
        internal bool Moving=>run.State==LiftDispatch.Phase.Moving;
        internal bool Usable=>isActiveAndEnabled&&cabin;
        internal bool IsOpen(int floor)=>run.CanEnter(floor);
        internal bool Contains(Vector3 at)=>Inside(Relative(at),Height);
        static bool Inside(Vector3 p,float floor)=>
            p.z<=-.245f&&p.z>=-2.37f&&Mathf.Abs(p.x)<=1.02f&&p.y>=floor-.10f&&p.y<=floor+2.24f;
        internal string Status=>$"{Number}   {Floor}/{Floors}F  {run.State}  {(Moving?run.Velocity:0):0.00}m/s  door {Door*100:0}%   "+
            $"queue {Queue}    cabin {Circuits(run.Inside)}   up {Circuits(run.Up)}   down {Circuits(run.Down)}";
        static string Circuits(int flags)
        {
            if(flags==0)return "-";
            string s="";
            for(int f=1;f<=15;f++)if((flags&(1<<f))!=0)s+=(s.Length==0?"":",")+f;
            return s;
        }

        // The apartment blocks are rigid, upright and authored in metres.
        // Cache the world basis once per placement or map restore.
        Vector3 sill,front,across;
        void Cast(){
            sill=transform.position;
            front=transform.forward;
            across=transform.right;
        }
        Vector3 Relative(Vector3 p){
            Vector3 d=p-sill;
            return new(Vector3.Dot(d,across),d.y,Vector3.Dot(d,front));
        }
        internal Vector3 Landing(int floor)=>sill+Vector3.up*LiftDispatch.Level(floor);
        internal Vector3 Lobby(int floor)=>Landing(floor)+front;
        // A single sole probe can fall into the 5 mm running clearance between
        // the two solids. Require an open, level car and support under both
        // sides of that same foot. Never span an absent or travelling cabin.
        internal bool SillSupport(Vector3 foot,out RaycastHit support)
        {
            support=default;
            int level=Floor;
            if(!Usable||Moving||level<1||level>Floors||!IsOpen(level))return false;
            var p=Relative(foot);
            if(Mathf.Abs(p.x)>.484f||Mathf.Abs(p.y-Height)>.07f||Mathf.Abs(p.z+.1425f)>.0035f)return false;
            var from=foot+Vector3.up*.16f;
            if(!gates[level].floor.Raycast(new Ray(from+front*.018f,Vector3.down),out var a,.26f)||
               !gates[0].floor.Raycast(new Ray(from-front*.018f,Vector3.down),out var b,.26f)||
               Mathf.Abs(a.point.y-b.point.y)>.003f||a.normal.y<.98f||b.normal.y<.98f)return false;
            support=p.z<-.1425f?b:a;
            support.point=new Vector3(foot.x,support.point.y,foot.z);
            return true;
        }
        internal float Estimate(int from,int to)=>Usable?run.Estimate(from,to):float.PositiveInfinity;
        internal bool Call(int floor,int direction)
        {
            if(!Usable||direction==0)return false;
            bool first=!run.Lit(floor,direction)&&!IsOpen(floor);
            if(!run.Ask(floor,direction))return false;
            if(first)Push(floor,direction>0?18:19);
            return true;
        }
        internal bool Select(int floor)
        {
            if(!Usable)return false;
            bool first=!run.Lit(floor);
            if(!run.Ask(floor))return false;
            if(first)Push(0,floor);
            return true;
        }
        internal void HoldOpen(){if(Usable)run.OpenDoors();}

        // Keep two clear aisles. Reservations expire if their owner dies,
        // changes route or fails to reach the cabin. The physical occupant
        // count is checked independently of any outstanding claims.
        const int Seats=4;
        struct Ticket {
            internal ValleyCharacterDemo owner;
            internal float deadline;
        }
        readonly Ticket[] claims=new Ticket[Seats];
        Vector3 Slot(int i)=>sill+Vector3.up*Height+across*((i&1)==0?-.412f:.412f)
            -front*(i<2?1.793f:.92f);
        internal bool Reserve(ValleyCharacterDemo actor,int from,int to,out Vector3 slot)
        {
            slot=default;
            if(!actor||!actor.Figure||actor.Fallen||!Usable||!IsOpen(from)||from==to||!run.Valid(to))return false;
            int wanted=to>from?1:-1;
            if(Direction!=0&&Direction!=wanted&&Queue!=0)return false;
            int reserved=0,free=0,occupied=0;
            bool current=false;
            for(int i=0;i<Seats;i++){
                ref Ticket t=ref claims[i];
                if(t.owner&&(!t.owner.Figure||t.owner.Fallen||Time.time>t.deadline&&!Contains(t.owner.Position)))t=default;
                if(t.owner==actor){
                    slot=Slot(i);t.deadline=Time.time+3;
                    current=true;
                }else if(!t.owner)free|=1<<i;
                else if(!Contains(t.owner.Position))reserved++;
            }
            if(current)return true;
            void Account(Vector3 p){
                if(!Contains(p))return;
                occupied++;
                for(int j=0;j<Seats;j++){
                    Vector3 d=p-Slot(j);
                    if(d.x*d.x+d.z*d.z<.581f*.581f)free&=~(1<<j);
                }
            }
            if(driver){
                Account(driver.transform.position);
                foreach(var other in driver.rivals)if(other&&other!=actor&&!other.Fallen&&other.Figure)Account(other.Position);
            }
            if(occupied+reserved>=Seats||free==0)return false;
            for(int i=0;i<Seats;i++){
                if((free&(1<<i))==0)continue;
                claims[i]=new Ticket{owner=actor,deadline=Time.time+3};
                slot=Slot(i);
                run.OpenDoors();
                return true;
            }
            return false;
        }
        internal void Release(ValleyCharacterDemo actor)
        {
            for(int i=0;i<Seats;i++)if(claims[i].owner==actor)claims[i]=default;
        }

        struct Rider
        {
            internal Transform root;
            internal Vector3 feet;
        }
        static readonly Rider[] riders=new Rider[ValleyPlayer.PatrolCapacity+1];
        static int lastFrame=-1;
        static ValleyPlayer driver;
        static bool ending;
        static int Riders()
        {
            if(!driver)return 0;
            int n=0;
            void Add(Transform root){
                riders[n++]=new Rider{root=root,feet=root.position};
            }
            Add(driver.transform);
            foreach(var actor in driver.rivals)
                if(actor&&!actor.Fallen&&actor.Figure&&actor.Figure.gameObject.activeInHierarchy)Add(actor.Figure);
            return n;
        }
        bool Sensor(int count){
            for(int i=0;i<count;i++){
                var p=Relative(riders[i].feet);
                float y=p.y-Height;
                if(y>-.18f&&y<2.08f&&p.z>-.563f&&p.z<.262f&&Mathf.Abs(p.x)<.775f)return true;
            }
            return false;
        }
        internal int Passengers {get;private set;}
        bool StepCar(float dt,int count)
        {
            float prev=Height,before=Door;
            int landing=Floor;
            bool blocked=before>0&&Sensor(count);
            var phase=run.State;
            run.Tick(dt,blocked);
            bool moved=prev!=Height,slid=before!=Door;
            if(moved){
                cabin.localPosition=Vector3.up*Height;
                Vector3 delta=Vector3.up*(Height-prev);
                Passengers=0;
                for(int i=0;i<count;i++){
                    ref var seat=ref riders[i];
                    if(!Inside(Relative(seat.feet),prev))continue;
                    // Transport the entire rig with the floor before the
                    // player's normal sweep or the AI's foothold tests.
                    // Jump, crouch and lateral velocities remain local.
                    if(i==0&&driver&&seat.root==driver.transform)driver.TravelWithLift(delta);
                    else seat.root.position=seat.feet+delta;
                    Passengers++;
                }
            }
            if(slid)Slide(landing,Door);
            if(count!=0&&phase!=run.State)SoundEdge(phase);
            return moved||slid;
        }
        // Tick all shafts before either character simulation and flush the
        // moved compound colliders together. A quiet estate performs no
        // explicit physics synchronisation and no roster enumeration.
        void Update()
        {
            if(lastFrame==Time.frameCount)return;
            lastFrame=Time.frameCount;
            if(!driver)driver=FindAnyObjectByType<ValleyPlayer>();
            if(!driver)return;
            // Keep the result frame in the same cabin coordinates from
            // the instant the match locks through the external flyover.
            bool locked=driver.StrategicView&&driver.StrategicView.MatchEnded;
            if(locked&&!ending){
                for(int i=0;i<bank.Count;i++)if(bank[i])bank[i].StopSounds();
            }
            ending=locked;
            float dt=locked?0:Time.deltaTime;
            var ear=driver.sound?driver.sound.Ear:driver.transform.position;
            lastObserver=ear;
            bool dirty=false;
            int count=-1;
            using var timer=new FieldTrace.Measurement("Quarter.Lifts");
            for(int i=0;i<bank.Count;i++){
                var car=bank[i];
                if(!car.Usable)continue;
                if(dt>0&&car.run.Active){
                    if(count<0)count=Riders();
                    dirty|=car.StepCar(dt,count);
                }
                car.Present(ear,dt);
            }
            for(int i=0;i<count;i++)riders[i]=default;
            if(dirty)Physics.SyncTransforms();
        }
        void Restore()
        {
            Cast();
            run.Clear();
            Passengers=0;
            System.Array.Clear(claims,0,claims.Length);
            cabin.localPosition=Vector3.zero;
            ResetPanels();
            StopSounds();
        }
        void OnDisable(){
            StopSounds();
            if(lamp)lamp.enabled=false;
        }
        void OnDestroy()
        {
            bank.Remove(this);
            if(bank.Count==0){
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=RefreshObserver;
                driver=null;
                ending=false;
                lastFrame=-1;
                DisposeAssets();
                DisposeSounds();
            }
        }
    }
    public sealed partial class ValleyPlayer
    {
        internal void TravelWithLift(Vector3 displacement)
        {
            transform.position+=displacement;
            // Keep the floor and stride history in the translated frame.
            // Ride speed is neither a jump nor a stair tread.
            last+=displacement;
            footHeight+=displacement.y;
        }
    }
}
