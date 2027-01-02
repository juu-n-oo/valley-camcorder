using UnityEngine;

namespace ValleyCamcorder
{
    // The bore, hit test, feed/bolt clock and magazine state remain in the
    // weapon classes. Only a confirmed launch can excite these springs.
    internal readonly struct ValleyGunFeel
    {
        // Peak muzzle rise, lateral pull and roll in degrees. Setback in mm.
        // The response rate controls recovery independently of rounds/minute.
        internal readonly Vector3 turn;
        internal readonly float travel,rate,shoulder,breath,arc,inertia;
        ValleyGunFeel(float rise,float yaw,float roll,float mm,float rate,
            float shoulder,float breath,float arc,float inertia){
            turn=new Vector3(-rise,yaw,roll);
            travel=mm*.001f;this.rate=rate;this.shoulder=shoulder;
            this.breath=breath;this.arc=arc;this.inertia=inertia;
        }
        static readonly ValleyGunFeel[] settings=new ValleyGunFeel[ValleyEagle.LastField+1];
        static ValleyGunFeel(){
            //                 rise   yaw  roll   mm   rate  body breath span lag
            settings[1] =new( 3.1f, .25f,-.79f, 22,20.2f, .93f,1.88f,.96f,1.17f); // car belt
            settings[2] =new( 5.4f,-.40f,1.60f, 29,25.1f, .64f,2.29f,1.1f,.69f);  // hand motor
            settings[3] =new( 1.6f, .16f, .54f, 11,30.2f, .43f,2.05f,.75f,.88f);  // glass elevator
            settings[5] =new( 8.3f,-.72f,1.52f, 45,14.7f,1.24f,1.62f,.88f,1.38f); // flag case
            settings[6] =new(17.3f,1.51f,3.63f, 36,17.8f,1.06f,1.96f,1.12f,.96f); // Eagle
            settings[7] =new( 7.7f,-.68f,1.83f, 21,28.4f, .63f,2.22f,1.21f,.65f); // Glock
            settings[8] =new(22.6f,1.92f,4.40f, 32,16.5f,1.08f,1.89f,1.14f,.91f); // revolver
            settings[9] =new(10.8f, .81f,2.33f, 24,24.2f, .74f,2.16f,1.04f,.74f); // M9
            settings[10]=new( 6.1f, .97f,1.83f, 18,28.1f, .58f,2.37f,1.19f,.78f); // MAC
            settings[11]=new( 4.8f,-.49f,1.09f, 16,25.9f, .54f,2.09f,.86f,.92f); // Uzi
            settings[12]=new(12.5f, .83f,2.12f, 42,15.7f,1.28f,1.71f,.88f,1.22f); // SPAS
            settings[13]=new(10.6f,-.95f,3.34f, 35,17.9f,1.13f,1.86f,1.01f,1.08f); // lever
            settings[14]=new(11.8f,1.07f,2.94f, 44,16.1f,1.23f,1.79f,.92f,1.16f); // pump
            settings[15]=new(13.2f, .67f,2.14f, 39,16.9f,1.26f,1.73f,.90f,1.24f); // drilling
            settings[18]=new( 5.3f, .76f,1.53f, 25,20.7f,1.02f,1.83f,.96f,1.09f); // FAL
            settings[19]=new( 8.6f,-.76f,1.46f, 35,17.3f,1.12f,1.77f,.84f,1.19f); // Kar98
            settings[20]=new( 3.4f, .29f, .89f, 18,23.3f, .77f,1.95f,.81f,1.03f); // M16
            settings[21]=new( 3.0f,-.23f, .73f, 14,27.3f, .56f,2.13f,.73f,.88f); // MP5
            settings[22]=new( 2.7f,-.19f, .57f, 16,24.8f, .71f,1.92f,.72f,.99f); // ACR
            settings[23]=new( 4.3f, .63f,1.66f, 19,23.1f, .79f,2.04f,1.04f,.94f); // AK74U
            settings[24]=new( 5.8f, .91f,2.01f, 26,20.1f,1.01f,1.81f,1.07f,1.13f); // AKM
            settings[25]=new( 3.3f,-.44f,-.97f, 17,24.5f, .74f,2.01f,.79f,.93f); // AUG
            settings[26]=new( 9.5f, .66f,1.75f, 40,16.6f,1.21f,1.65f,.76f,1.29f); // AWM
            settings[27]=new(11.2f, .98f,2.30f, 49,14.8f,1.36f,1.51f,.69f,1.45f); // Barrett
            settings[28]=new(10.2f,-.74f,1.93f, 36,18.6f,1.16f,1.87f,.82f,1.11f); // Benelli
            settings[29]=new(10.1f,-.81f,1.18f, 43,15.4f,1.27f,1.57f,.65f,1.36f); // CheyTac
            settings[35]=new( 5.2f,-.47f,1.41f, 31,18.4f,1.34f,1.42f,.85f,1.45f); // M60
            settings[36]=new( 4.3f, .51f,-1.18f,25,21.3f,1.21f,1.55f,.78f,1.32f); // Pecheneg
            settings[ValleyEagle.FN2000]=new(2.95f,-.24f,-.82f,15,25.9f,.69f,1.96f,.76f,.91f);
            settings[ValleyEagle.SCAR]=new(5.72f,.66f,1.64f,27,20.4f,1.08f,1.79f,.94f,1.15f);
            settings[ValleyEagle.MP7]=new(1.96f,-.17f,.63f,11,29.6f,.48f,2.25f,.71f,.79f);
            settings[ValleyEagle.TEC9]=new(4.16f,.52f,-1.38f,18,24.4f,.70f,2.28f,1.02f,.93f);
            settings[ValleyEagle.G11]=new(1.74f,-.08f,.4f,17,30.2f,.73f,1.24f,.58f,.7f);
            settings[ValleyEagle.FFAR]=new(3.12f,.38f,-1.21f,14.2f,27.4f,.68f,2.71f,.87f,.94f);
            settings[ValleyEagle.Model700]=new(7.84f,-.61f,1.95f,29,15.75f,.66f,5.83f,1.39f,1.13f);
        }
        internal static ValleyGunFeel For(int id)=>id>0&&id<settings.Length?settings[id]:default;
    }

    internal struct ValleyGunMotion
    {
        internal int slot;
        int burst;
        float phase,settled,since,pressure,pressureSpeed;
        Vector3 wrist,angularSpeed;
        Vector2 follow,speed,breathing;

        internal Vector3 Rotation=>wrist;
        internal float Pressure=>pressure;
        internal Vector2 Drift=>breathing;
        internal Vector2 Lag=>follow;
        internal Vector3 BreathAngles=>new(-.33f*breathing.y,.31f*breathing.x,-.24f*breathing.x);
        internal Vector3 SwayAngles=>BreathAngles+new Vector3(-1.55f*follow.y,-2.04f*follow.x,1.73f*follow.x);
        internal Vector3 SwayOffset=>new(.0024f*breathing.x-.012f*follow.x,
            .0026f*breathing.y+.009f*follow.y,-.0013f*breathing.y);
        internal Vector3 Setback=>new(.0013f*wrist.y,.18f*pressure-.00042f*wrist.x,-pressure);
        internal Vector2 Sight=>new Vector2(.00125f*breathing.x,.00197f*breathing.y)
            *Mathf.SmoothStep(.16f,1,settled);

        void Select(int id){
            if(slot==id)return;
            this=default;
            slot=id;
        }

        // Closed-form oscillator, damping ratio 1/sqrt(2). Zero displacement
        // on release. A small counter-rotation follows the positive stroke.
        // Axial stock pressure is critically damped and crests a little sooner.
        void Recover(float dt,float rate){
            if(angularSpeed==Vector3.zero&&wrist==Vector3.zero&&pressure<1e-7f)return;
            float t=rate*dt,decay=Mathf.Exp(-t),c=Mathf.Cos(t),s=Mathf.Sin(t);
            var old=wrist;
            wrist=(old*c+(old+angularSpeed/rate)*s)*decay;
            angularSpeed=(angularSpeed*c-(angularSpeed+old*(2*rate))*s)*decay;
            float w=rate*1.81f,v=pressureSpeed+w*pressure,e=Mathf.Exp(-w*dt);
            pressure=(pressure+v*dt)*e;
            pressureSpeed=(pressureSpeed-w*v*dt)*e;
            if(angularSpeed.sqrMagnitude+wrist.sqrMagnitude<1e-8f&&pressure<1e-7f){
                wrist=angularSpeed=default;pressure=pressureSpeed=0;
            }
        }

        internal void Pulse(int id,bool singleBore=false){
            Select(id);
            var p=ValleyGunFeel.For(id);
            if(p.rate==0)return;
            if(since>.38f)burst=0;
            // Deliberate recurring hand corrections in a burst. No shared
            // random stream with the hit tests, sound variations or patrol AI.
            float slip=burst==0?0:Mathf.Sin(burst*2.19f+id*.43f);
            float push=(singleBore?.77f:1)*(1-.14f*Mathf.Clamp01(pressure/p.travel));
            var delta=p.turn;
            delta.x*=1+.045f*slip;
            delta.y+=slip*(.26f+.37f*Mathf.Abs(delta.y));
            delta.z*=1+.21f*slip;
            // e^(pi/4)*sqrt(2) gives the requested angular peak for one shot.
            angularSpeed+=delta*(3.10177f*p.rate*push);
            pressureSpeed+=p.travel*(2.718282f*p.rate*1.81f*push);
            since=0;burst=(burst%12)+1;
        }

        internal bool Step(int id,float dt,float aim,float lookX,float lookY){
            Select(id);
            var p=ValleyGunFeel.For(id);
            if(dt<=0||p.rate==0)return false;
            Recover(dt,p.rate);
            // One following contact on the first sampled angular crest.
            // Never queue an audio timer past a stow or change of weapon.
            float crest=Mathf.PI*.25f/p.rate;
            bool rebound=burst>0&&since<crest&&since+dt>=crest;
            since+=dt;
            phase=(phase+p.breath*dt)%(2*Mathf.PI);
            settled=aim<.94f?0:Mathf.Min(1,settled+dt*.67f);
            // A slower exhale than inhale. The barrel follows the chest
            // with a phase difference on the lateral and vertical axes.
            float wave=phase+.16f*Mathf.Sin(phase);
            breathing=new Vector2(Mathf.Sin(phase-.72f)+.16f*Mathf.Sin(2*phase+.26f),
                Mathf.Sin(wave)+.12f*Mathf.Sin(3*phase-.29f))*p.arc;
            // Patrols and stationary players have no mouse input to filter.
            if(lookX==0&&lookY==0&&follow.sqrMagnitude+speed.sqrMagnitude<1e-9f){
                follow=speed=default;
                return rebound;
            }
            // Inputs are integrated mouse deltas. Convert to angular rate
            // before filtering to avoid a different carry at 30 and 144 Hz.
            var target=Vector2.ClampMagnitude(new Vector2(lookX*.57f,lookY*.66f)/dt,1)*p.inertia;
            float w=28/p.inertia;
            var off=follow-target;
            var velocity=speed+off*w;
            float e=Mathf.Exp(-w*dt);
            follow=target+(off+velocity*dt)*e;
            speed=(speed-velocity*(w*dt))*e;
            return rebound;
        }

        // Predict this frame's same spring at the eye before tracing the ray.
        // This is a reversible shoulder response, never written into mouse
        // pitch/yaw or multiplied into the preceding frame's camera rotation.
        internal Vector3 Eye(float dt,float aim,float brace){
            if(slot==5||angularSpeed==Vector3.zero&&wrist==Vector3.zero)return default;
            var next=this;
            var p=ValleyGunFeel.For(slot);
            next.Recover(dt,p.rate);
            float factor=brace*(1-.26f*aim);
            return Vector3.Scale(next.wrist,new Vector3(.064f,.138f,.074f))*factor;
        }

        internal void Pose(Transform root,float rigScale,float amount,float aim,float brace,bool scope){
            float loose=amount*(1-aim);
            float rise=amount*brace*(1-(scope?.99f:.64f)*aim);
            var offset=Setback*rise+SwayOffset*loose;
            offset.z=-pressure*amount*brace*(1-.32f*aim)+SwayOffset.z*loose;
            root.localRotation=Quaternion.Euler(wrist*rise+SwayAngles*loose)*root.localRotation;
            root.localPosition+=offset/rigScale;
        }
    }

    internal sealed partial class ValleyCharacterDemo
    {
        ValleyGunMotion toyResponse;
        float toyPoseTime;
        Quaternion CarryToy(float dt,float amount,out Vector3 offset){
            // No queued recoil after a vehicle ride, weapon change or stun.
            if(Time.time-toyPoseTime>Mathf.Max(.36f,dt+.02f))toyResponse=default;
            toyPoseTime=Time.time;
            toyResponse.Step(item+1,dt,0,0,0);
            offset=(toyResponse.Setback*.76f+toyResponse.SwayOffset)*amount;
            return Quaternion.Euler((toyResponse.Rotation*.84f+toyResponse.SwayAngles)*amount);
        }
    }

    public sealed partial class ValleyEquipment
    {
        internal ValleyGunMotion motion;
        internal float GunBrace=>owner.Prone?.64f:ValleyNajin.Crouched(player as CharacterController)?.81f:
            Aim>.82f&&owner.view&&(owner.AirBrace>.5f||ValleyGallery.Braced(owner.transform.position,owner.view.transform.forward))?.61f:1;
        internal Quaternion SightReaction(float dt){
            if(!Visible||Selected!=motion.slot||owner.Bicycle||owner.Car||owner.Swimming)return Quaternion.identity;
            return Quaternion.Euler(motion.Eye(dt,Aim,GunBrace))*CenterWeaponSight();
        }
        internal void Recoil(bool singleBore=false){
            motion.Pulse(Selected,singleBore);
            owner.shotMotion.Pulse(ValleyGunFeel.For(Selected),singleBore);
        }
    }
}
