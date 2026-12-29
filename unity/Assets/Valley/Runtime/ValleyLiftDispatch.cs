using System;

namespace ValleyCamcorder
{
    // Shared by occupied and out-of-view cars. A stop is one or more bits on
    // three distinct circuits. Approaching a down call going up does not clear
    // it unless this is the end of the upward run.
    internal sealed class LiftDispatch
    {
        internal enum Phase { Parked, Moving, Opening, Open, Closing }
        internal const float Pitch=2.81f, Speed=2.12f, Accel=1.24f;
        const float Opening=1.18f, Closing=1.63f, Rest=3.12f;
        internal readonly int Floors;
        internal Phase State {get;private set;}
        internal int Floor {get;private set;}
        internal int Direction {get;private set;}
        internal int Target {get;private set;}
        internal float Velocity {get;private set;}
        internal float Height => (float)travelHeight;
        double travelHeight;
        internal float Door => slide*slide*(3-2*slide);
        internal int Stops {get;private set;}
        internal int Reopens {get;private set;}
        internal int Inside {get;private set;}
        internal int Up {get;private set;}
        internal int Down {get;private set;}
        internal int Queue => Count(Inside)+Count(Up)+Count(Down);
        internal bool Active => State!=Phase.Parked||Requests!=0;
        internal bool Shut => State==Phase.Parked||State==Phase.Moving;
        internal float Dwell=>dwell;
        internal int Requests=>Inside|Up|Down;
        int requestBias;
        float slide,dwell;
        bool expedited;

        internal LiftDispatch(int floors)
        {
            if(floors<2||floors>29)throw new ArgumentOutOfRangeException(nameof(floors));
            Floors=floors;
            Clear();
        }
        internal void Clear()
        {
            Inside=Up=Down=requestBias=Direction=Stops=Reopens=0;
            Floor=Target=1;
            Velocity=slide=dwell=0;
            travelHeight=0;
            expedited=false;
            State=Phase.Parked;
        }
        static int Count(int mask)
        {
            int n=0;
            for(;mask!=0;mask&=mask-1)n++;
            return n;
        }
        internal static float Level(int floor)=>(floor-1)*Pitch;
        internal bool Valid(int f)=>f>0&&f<=Floors;
        internal bool Lit(int f,int dir=0)=>Valid(f)&&((dir==0?Inside:dir>0?Up:Down)&(1<<f))!=0;
        internal bool Aligned(int f)=>State!=Phase.Moving&&Floor==f;
        internal bool CanEnter(int f)=>Aligned(f)&&State==Phase.Open;
        bool Ahead(int floor,int dir)
        {
            int mask=dir>0?~((1<<(floor+1))-1):((1<<floor)-1);
            return (Requests&mask)!=0;
        }
        int Next(int dir)
        {
            int fallback=0;
            for(int f=Floor+dir;Valid(f);f+=dir){
                if(Lit(f)||Lit(f,dir))return f;
                if(Lit(f,-dir))fallback=f;
            }
            return fallback;
        }

        internal bool Ask(int floor,int dir=0)
        {
            if(!Valid(floor)||dir>1||dir< -1||dir>0&&floor==Floors||dir<0&&floor==1)return false;
            if(Aligned(floor)&&!Shut&&(dir==0||Direction==dir||Direction==0||!Ahead(floor,Direction))){
                if(dir!=0)Direction=dir;
                if(State==Phase.Closing)OpenDoors();
                return true;
            }
            if(Lit(floor,dir))return true;
            int bit=1<<floor;
            if(Requests==0)requestBias=floor;
            if(dir==0)Inside|=bit;
            else if(dir>0)Up|=bit;
            else Down|=bit;
            if(State==Phase.Moving){
                // Intercept only a compatible call inside the current run,
                // and only with full braking distance remaining.
                float ahead=(Level(floor)-Height)*Direction;
                if((dir==0||dir==Direction)&&(Target-floor)*Direction>0&&
                    ahead>Velocity*Velocity/(2*Accel)+.005f)Target=floor;
            }
            return true;
        }

        bool Plan()
        {
            if(Requests==0){Direction=0;return false;}
            if((Requests&(1<<Floor))!=0){
                if(Direction==0||!Ahead(Floor,Direction)||Lit(Floor)||Lit(Floor,Direction)){
                    if(Direction==0)Direction=Lit(Floor,1)?1:Lit(Floor,-1)?-1:0;
                    Arrive();return true;
                }
            }
            if(Direction==0)Direction=requestBias<Floor?-1:1;
            int next=Next(Direction);
            if(next==0){
                Direction=-Direction;
                next=Next(Direction);
            }
            if(next==0){Direction=0;return false;}
            Target=next;
            State=Phase.Moving;
            return true;
        }
        void Arrive()
        {
            Target=Floor;
            Velocity=slide=0;
            travelHeight=Level(Floor);
            int bit=1<<Floor;
            Inside&=~bit;
            // A compatible hall call owns this dwell even at the end of a
            // run. Reversing before clearing it can bounce forever between
            // two opposite end calls (for example, down on 9 and up on 11).
            if(Direction!=0&&!Ahead(Floor,Direction)&&!Lit(Floor,Direction)){
                Direction=Lit(Floor,-Direction)||Ahead(Floor,-Direction)?-Direction:0;
            }
            if(Direction>=0)Up&=~bit;
            if(Direction<=0)Down&=~bit;
            expedited=false;
            Stops++;
            State=Phase.Opening;
        }
        internal bool OpenDoors()
        {
            if(State==Phase.Moving)return false;
            if(State==Phase.Parked)return Ask(Floor);
            if(State==Phase.Closing){State=Phase.Opening;Reopens++;}
            else if(State==Phase.Open)dwell=Rest;
            expedited=false;
            return true;
        }
        internal bool CloseDoors()
        {
            if(State!=Phase.Open&&State!=Phase.Opening)return false;
            expedited=true;
            dwell=Math.Min(dwell,.28f);
            return true;
        }

        internal void Tick(float dt,bool thresholdBlocked)
        {
            if(!(dt>0)||!Active)return;
            if(State==Phase.Parked&&!Plan())return;
            if(State==Phase.Moving){
                // Integrate the trapezoid exactly while cruising or accelerating.
                // Solve for end speed so the remaining distance after this step
                // is never smaller than vEnd² / 2a. Small steps bound roundoff
                // even when many simulation frames were lost.
                while(dt>0){
                    float h=Math.Min(dt,1f/90);
                    dt-=h;
                    double d=Math.Abs(Level(Target)-travelHeight),v=Math.Abs(Velocity),a=Accel*h*.5;
                    double brake=Math.Sqrt(Math.Max(0,a*a+2*Accel*d-2*a*v))-a;
                    double next=Math.Max(0,Math.Min(brake,Math.Min(v+Accel*h,Speed)));
                    double travel=(next+v)*(.5*h);
                    if(d<=travel+1e-10){
                        Floor=Target;
                        Arrive();return;
                    }
                    travelHeight+=Direction*travel;
                    Velocity=Direction*(float)next;
                    Floor=Math.Min(Floors,1+(int)(Height/Pitch+.5f));
                }
                return;
            }
            if(thresholdBlocked){
                if(State==Phase.Closing)OpenDoors();
                dwell=Math.Max(dwell,.75f);
            }
            switch(State){
                case Phase.Opening:
                    slide=Math.Min(1,slide+dt/Opening);
                    if(slide>=1){State=Phase.Open;dwell=expedited?.28f:Rest;}
                    break;
                case Phase.Open:
                    if(!thresholdBlocked&&(dwell-=dt)<=0)State=Phase.Closing;
                    break;
                case Phase.Closing:
                    slide=Math.Max(0,slide-dt/Closing);
                    if(slide<=0){
                        State=Phase.Parked;
                        if(Requests==0)Direction=0;
                    }
                    break;
            }
        }

        internal float Estimate(int from,int to)
        {
            if(!Valid(from)||!Valid(to))return float.PositiveInfinity;
            if(from==to)return 0;
            float Flight(float d)
            {
                if(d<.001f)return 0;
                float peak=Math.Min(Speed,(float)Math.Sqrt(d*Accel));
                return d/peak+peak/Accel;
            }
            float approach=0;
            if(!CanEnter(from)){
                float wait=State switch {
                    Phase.Opening => (1-slide)*Opening+Rest+Closing,
                    Phase.Open => dwell+Closing,
                    Phase.Closing => slide*Closing,
                    _=>0
                };
                bool beyond=State==Phase.Moving&&Direction*(Level(from)-Height)<Velocity*Velocity/(2*Accel);
                approach=wait+(beyond?Flight(Math.Abs(Level(Target)-Height))+
                    Flight(Math.Abs(Level(Target)-Level(from)))+Rest+Closing:
                    Flight(Math.Abs(Level(from)-Height)))+Opening;
                if(Aligned(from)&&!Shut)approach=(1-slide)*Opening;
            }
            int own=(1<<from)|(1<<to);
            float intermediate=Count(Requests&~own)*(Opening+Closing+Rest+Speed/Accel);
            return approach+intermediate+Rest+Closing+Flight(Pitch*Math.Abs(to-from))+Opening;
        }
    }
}
