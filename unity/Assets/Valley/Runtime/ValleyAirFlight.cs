using UnityEngine;
using System;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        internal struct AirCommand
        {
            internal float forward,turn,climb,zoom;
            internal Vector2 look;
            internal bool fine,fix,photo,drop,change,home,exit;
            internal int tool;
            internal void Consume(){
                zoom=0;look=default;photo=drop=change=home=exit=false;tool=0;
            }
        }

        // Deck local positions remain authoritative. A movement frame may
        // contain several short hull sweeps but only one inventory transaction.
        int hullFrame=-1;
        // Player and strategic input are separate MonoBehaviours.
        // Carry the deck before the arm IK samples the weapon, regardless
        // of which Update ran first. Never integrate a second flight step.
        internal void PrepareDeck(){
            if(!MatchLive||MapPaused||player.Paused&&!Active)return;
            Fly(Time.deltaTime);
        }
        void Fly(float dt){
            if(dt<=0||hullFrame==Time.frameCount)return;
            hullFrame=Time.frameCount;
            if(ships.Count>0){
                dt=Mathf.Min(.25f,dt);
                for(int i=ships.Count-1;i>=0;i--)ships[i].Advance(dt);
                Physics.SyncTransforms();
                foreach(var r in crew)if(r!=null&&r.Aboard)r.Carry();
            }
            SkyObjects(dt);
        }
        void AttendDeck(){
            if(crew==null)return;
            for(int i=0;i<crew.Length;i++){
                var r=crew[i];if(r==null)continue;
                if(!Alive(i)){LeaveAir(i);continue;}
                r.Present();
            }
            if(player.FlightView)player.ShowAirLens();
        }
        internal sealed partial class Airship
        {
            internal float lift=1,hull=1,turret=1,glass=1;
            internal bool dropping=>lift<=field.Rules.airLiftThreshold||hull<=0;
            internal float speed,yawRate,rise,altitude,shake,engine,driftTime,age;
            internal float viewPitch=17,viewYaw,zoom=1,requestedZoom=1;
            internal int tool=1;
            internal Vector3 velocity;
            internal bool signal=>glass>0;
            internal AirCommand command;
            internal AirRider Driver=>pilot<0?null:field.Rider(pilot);
            internal bool Manned=>Driver?.AtHelm==true;
            internal bool LocalPilot=>pilot==0&&Manned;
            internal Vector3 SurfaceSpeed(Vector3 local)=>
                velocity+Vector3.Cross(Vector3.up*(yawRate*Mathf.Deg2Rad),root.TransformVector(local));
            internal Quaternion Level=>Quaternion.Euler(0,Yaw,0);
            internal bool Broken=>hull<1||lift<1||turret<1||glass<1;
            internal bool GuidedAir=>pilot>0&&Manned&&field.Alive(pilot);
            internal bool Sight=>signal&&tapeTime>=0;
            float sounderAt,pressure,offAngle,firedPitch,flareTime;
            internal float tapeTime=2;
            readonly Collider[] sweep=new Collider[80];
            readonly RaycastHit[] ground=new RaycastHit[32];

            internal void Prepare(){
                altitude=Radar();StartAudio();SetupVoyage();
            }
            internal void Cease(){
                EndAudio();ReleaseWounds();
            }
            bool Self(Collider c)=>c&&c.transform.IsChildOf(root);
            bool Solid(Collider c){
                if(!ValleyAirRim.FlightObstacle(c)||Self(c))return false;
                if(c is CharacterController||c.transform.IsChildOf(field.player.transform))return false;
                if(c.GetComponentInParent<ValleyCharacterDemo>())return false;
                return true;
            }
            internal float Radar(){
                float gap=300;
                int n=Physics.RaycastNonAlloc(At+Vector3.up*.4f,Vector3.down,ground,300,Physics.AllLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)if(ground[i].distance-.4f<gap&&Solid(ground[i].collider))
                    gap=ground[i].distance-.4f;
                return gap;
            }
            bool Contact(Vector3 at,Quaternion dir,Vector3 centre,Vector3 half){
                int n=Physics.OverlapBoxNonAlloc(at+dir*centre,half,sweep,dir,Physics.AllLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)if(Solid(sweep[i]))return true;
                return n==sweep.Length;
            }
            // Separate the head, fan cages, guardrails, hull, cradle and
            // the moving barrel. A clear stairwell is never a vehicle pad.
            bool Blocked(Vector3 at,Quaternion q,bool bottom=false){
                if(Contact(at,q,new(0,-4.28f,0),new(1.64f,.87f,1.64f)))return true;
                var gun=q*barrel.localRotation;
                if(Contact(at+q*Breech,gun,new(0,0,1.7f),new(.45f,.45f,1.26f)))return true;
                if(Contact(at,q,new(0,-1.64f,0),new(3.32f,1.99f,7.8f))||
                   Contact(at,q,new(0,-.58f,0),new(2.1f,2.36f,9.58f)))return true;
                if(bottom)return false;
                return Contact(at,q,new(0,.87f,0),new(3.34f,.87f,8.67f))||
                       Contact(at,q,new(0,1.72f,0),new(5.53f,1.55f,1.5f))||
                       Contact(at,q,new(0,4.91f,0),new(3.92f,2.35f,7.47f))||
                       Contact(at,q,new(0,11.52f,.41f),new(5.53f,4.87f,5.72f))||
                       Contact(at,q,new(0,17,0),new(4.43f,1.8f,2.41f));
            }
            bool TouchDown(Vector3 at,Quaternion q){
                if(at.y<=-17.9f)return true;
                // Side contact with a wall or another vessel is not a crash.
                if(!Blocked(at,q,true))return false;
                int n=Physics.BoxCastNonAlloc(at+Vector3.up*.65f,new Vector3(1.59f,.12f,1.56f),
                    Vector3.down,ground,q,5.97f,Physics.AllLayers,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)if(!Self(ground[i].collider)&&ground[i].normal.y>.37f&&
                    Solid(ground[i].collider)&&!ValleyAirSurface.Find(ground[i].collider,out _))return true;
                for(int k=-1;k<=1;k+=2){
                    n=Physics.BoxCastNonAlloc(at+q*new Vector3(0,0,k*4.2f),new Vector3(2.72f,.16f,4.07f),
                        Vector3.down,ground,q,3.83f,Physics.AllLayers,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<n;i++)if(ground[i].normal.y>.37f&&Solid(ground[i].collider)&&
                        !ValleyAirSurface.Find(ground[i].collider,out _))return true;
                }
                return false;
            }
            void AdvanceHull(float dt){
                bool lost=dropping;
                float effort=hull<=0?.18f:Mathf.Lerp(.45f,1,hull);
                float request=Mathf.Clamp(command.forward,-1,1);
                float turn=Mathf.Clamp(command.turn,-1,1);
                float precision=command.fine?.195f:1;
                float desired=(request>=0?13.4f:8.5f)*request*precision*effort;
                float motor=Mathf.Abs(speed)>Mathf.Abs(desired)?6.45f:4.82f;
                speed=Mathf.MoveTowards(speed,desired,motor*dt);
                yawRate=Mathf.MoveTowards(yawRate,turn*precision*23.5f*effort,dt*(command.fine?39:29));
                engine=Mathf.Lerp(engine,request*precision*effort,1-Mathf.Exp(-dt*3));
                float up=Mathf.Clamp(command.climb,-1,1);
                float boost=Mathf.Clamp01(Mathf.InverseLerp(field.Rules.airLiftThreshold,1,lift));
                float ascent=up*precision*(up>0?2.05f+4.95f*boost:6.8f);
                if(lost){
                    driftTime+=dt;
                    rise=Mathf.MoveTowards(rise,hull<=0?-28:-17,dt*(hull<=0?8.1f:4.85f-1.24f*up));
                }else{
                    driftTime=0;
                    rise=Mathf.MoveTowards(rise,ascent,dt*(rise< -7?8.8f:up==0?5.6f:4.3f));
                }
                float pulse=Mathf.Repeat(age+(team+.3f)*.61f,3.88f);
                float fire=up>0?1:up<0?0:pulse<.58f?.49f:0;
                if(lost)fire*=Mathf.Clamp01(.67f+.66f*Mathf.Sin(age*17));
                pressure=Mathf.Lerp(pressure,fire,1-Mathf.Exp(-dt*8.35f));
                shake=Mathf.MoveTowards(shake,lost?Mathf.Min(1,.2f+.24f*driftTime):.025f+.24f*(1-hull),dt*1.1f);
                float roll=shake*.94f*Mathf.Sin(age*3.7f)-yawRate*.009f;
                float pitch=shake*1.06f*Mathf.Sin(age*4.38f)-engine*.23f+firedPitch;
                firedPitch=Mathf.MoveTowards(firedPitch,0,dt*4.3f);
                Vector3 p=At,start=p;
                float heading=Yaw;
                Quaternion q=root.rotation;
                int steps=Mathf.Clamp(Mathf.CeilToInt(dt*Mathf.Max(Mathf.Abs(speed),Mathf.Abs(rise))/.32f),1,20);
                float slice=dt/steps;
                bool stop=false;
                for(int i=0;i<steps;i++){
                    var orient=Quaternion.Euler(pitch,heading+slice*yawRate,roll);
                    if(!Blocked(p,orient)){q=orient;heading+=slice*yawRate;}
                    else yawRate=0;
                    if(Mathf.Abs(speed)>.001f){
                        Vector3 v=Quaternion.Euler(0,heading,0)*Vector3.forward*speed*slice;
                        Vector3 target=field.AirLimits(p+v);
                        if(!Blocked(target,q))p=target;
                        else{speed=0;stop=true;}
                    }
                    if(Mathf.Abs(rise)>.001f){
                        Vector3 target=field.AirLimits(p+Vector3.up*rise*slice);
                        if(!Blocked(target,q)&&target.y> -17.9f)p=target;
                        else if(lost&&rise<0&&TouchDown(target,q)){
                            root.SetPositionAndRotation(p,q);Detonate();return;
                        }else{rise=0;stop=true;}
                    }
                }
                offAngle=stop?offAngle+dt:Mathf.Max(0,offAngle-dt);
                root.SetPositionAndRotation(p,q);
                velocity=(p-start)/Mathf.Max(.0001f,dt);
                if(age>=sounderAt){altitude=Radar();sounderAt=age+.14f;}
            }
            internal void Advance(float dt){
                age+=dt;
                if(tapeTime<0)tapeTime=Mathf.Min(0,tapeTime+dt);
                else if(tapeTime<1)tapeTime+=dt;
                ReplacePilot(dt);
                if(!Manned||!field.Alive(pilot))command=default;
                else if(GuidedAir)command=Guide(dt);
                if(command.exit&&Manned){
                    Driver.Stand();command=default;
                }
                Repair(dt,command.fix&&Manned);
                AdvanceHull(dt);if(gone)return;
                Optics(dt);
                UpdateTools(dt);
                ReadBerth();
                ShowMachinery(dt,engine,yawRate/23.5f,pressure,shake,hull,lift,signal);
                Wounds(dt);Hear(dt);
                command.Consume();
            }
            void Optics(float dt){
                if(command.tool>=1&&command.tool<=3)tool=command.tool;
                if(Sight&&Manned){
                    requestedZoom=Mathf.Clamp(requestedZoom*Mathf.Pow(1.237f,command.zoom),1,12);
                    if(command.home){requestedZoom=1;viewPitch=0;viewYaw=0;}
                    else {
                        viewPitch=Mathf.Clamp(viewPitch-command.look.y*2.03f/zoom,-37,85);
                        viewYaw=Mathf.Clamp(viewYaw+command.look.x*2.03f/zoom,-86,86);
                    }
                }
                Servo(dt);
                camera.localRotation=Quaternion.Slerp(camera.localRotation,Quaternion.Euler(viewPitch,viewYaw,0),
                    1-Mathf.Exp(-dt*18));
            }
            internal Vector3 SightAxis=>camera.forward;
            internal float Fov=>Mathf.Rad2Deg*2*Mathf.Atan(.618f/zoom);
        }
    }
}
