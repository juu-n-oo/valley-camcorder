using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        // Toy mechanisms. The three port sockets have independent recovery.
        // A separate response reaches the seat through the chassis.
        struct PortPulse
        {
            Vector4 offset,velocity;
            float frequency;
            internal bool Active=>frequency>0;
            internal Vector3 Angle=>new(offset.x,offset.y,offset.z);
            internal float Slide=>offset.w;
            internal Vector4 Velocity=>velocity;

            internal void Excite(Vector4 peak,float rate){
                frequency=rate;
                velocity+=peak*(3.10177f*rate);
            }
            internal void Step(float dt){
                if(frequency<=0||dt<=0)return;
                float t=frequency*dt;
                float c=Mathf.Cos(t),s=Mathf.Sin(t),decay=Mathf.Exp(-t);
                var prior=offset;
                offset=(prior*c+(prior+velocity/frequency)*s)*decay;
                velocity=(velocity*c-(velocity+prior*(2*frequency))*s)*decay;
                if(velocity.sqrMagnitude+offset.sqrMagnitude<1e-8f)this=default;
            }
        }

        sealed class PortMotion
        {
            internal readonly PortPulse[] pulse=new PortPulse[3];
            internal PortPulse seat;
            internal readonly Vector3[] home=new Vector3[3];
            internal int stepped=-1,posed=-1;
            internal float phase,road,brake,lastSpeed;
            internal bool first=true,driving;
            internal bool Returning=>pulse[0].Active||pulse[1].Active||pulse[2].Active||seat.Active;
            internal PortMotion(ValleyHouseArmor car){
                if(car.mount)home[0]=car.mount.localPosition;
                if(car.gun)home[1]=car.gun.localPosition;
                if(car.foam)home[2]=car.foam.localPosition;
            }
        }
        PortMotion portMotion;

        void StepPorts(){
            if(portMotion==null||portMotion.stepped==Time.frameCount)return;
            portMotion.stepped=Time.frameCount;
            if(owner&&owner.Paused)return;
            AdvancePorts(Time.deltaTime);
        }
        void AdvancePorts(float dt){
            if(dt<=0)return;
            for(int i=0;i<3;i++)portMotion.pulse[i].Step(dt);
            portMotion.seat.Step(dt);
            float rolling=Mathf.Clamp01(Mathf.Abs(Speed)/10f);
            float jolt=portMotion.first?0:Mathf.Clamp((Speed-portMotion.lastSpeed)/(12*dt),-1,1);
            portMotion.first=false;portMotion.lastSpeed=Speed;
            portMotion.brake=Mathf.Lerp(portMotion.brake,jolt,1-Mathf.Exp(-12*dt));
            portMotion.road=Mathf.Lerp(portMotion.road,rolling*(1+rough*.5f),1-Mathf.Exp(-9*dt));
            portMotion.phase=(portMotion.phase+dt*(5+3*rolling))%(Mathf.PI*20);
        }

        void SetPort(Transform part,int index,bool aimed,bool driving){
            if(!part)return;
            var p=portMotion.pulse[index];
            var sway=Vector3.zero;
            if(aimed&&driving){
                // The soft spray tube follows a bump more than the broad rack.
                float flex=index==1?(assault?1.19f:.93f):index==2?.61f:
                    primary==2?1.22f:primary==1?.67f:.83f;
                float t=portMotion.phase,amount=portMotion.road;
                sway=new Vector3(.105f*portMotion.brake+.174f*amount*Mathf.Sin(t),
                    amount*(.094f*Mathf.Sin(t*.7f)-.112f*Steer),amount*.12f*Mathf.Cos(1.4f*t))*flex;
            }
            var basePose=aimed?Quaternion.Euler(pitch,yaw,0):Quaternion.identity;
            var turn=basePose*Quaternion.Euler(p.Angle+sway);
            part.localRotation=turn;
            part.localPosition=portMotion.home[index]-(turn*Vector3.forward)*p.Slide;
        }

        void PresentPorts(bool driving){
            portMotion??=new PortMotion(this);
            StepPorts();
            portMotion.posed=Time.frameCount;
            portMotion.driving=driving;
            if(assault){
                // The scout grille uses one transform for its entire assembly.
                SetPort(mount,slot,true,driving);
            }else if(!Scout){
                SetPort(mount,0,slot==0,driving);
                SetPort(gun,1,slot==1,driving);
                SetPort(foam,2,slot==2,driving);
            }
        }

        void RestPorts(){
            if(portMotion==null||(!portMotion.driving&&!portMotion.Returning)||portMotion.posed==Time.frameCount||owner&&owner.Paused)return;
            PresentPorts(false);
        }

        // Called after a real launch only. The click never moves an empty,
        // cooling or locked magazine. Existing hull movement is independent.
        void PortRelease(int index,float side){
            portMotion??=new PortMotion(this);
            StepPorts();
            Vector4 peak;float rate,cabin;
            if(index==3){peak=new(-.56f,.09f*side,-.62f*side,0);rate=17;cabin=1;}
            else if(index==2){peak=new(-.20f,.13f,-.35f,.005f);rate=12.6f;cabin=.33f;}
            else if(index==1){
                peak=assault?new(-.43f,.154f*side,.24f*side,.011f):
                    new(-.34f,.117f*side,-.16f*side,.008f);
                rate=assault?23:28;cabin=assault?.41f:.34f;
            }else if(primary==2){
                peak=assault?new(-.145f,.024f*side,.065f,.0045f):
                    new(-.096f,.017f*side,-.038f,.003f);
                rate=assault?11.7f:9.6f;cabin=.26f;
            }else if(primary==1){
                peak=new(-.64f,.18f*side,-.39f*side,.017f);rate=17.4f;cabin=.36f;
            }else{
                peak=new(-1.38f,.11f,-.42f,.046f);rate=12.2f;cabin=.27f;
            }
            if(index!=3)portMotion.pulse[index].Excite(peak,rate);
            portMotion.seat.Excite(peak*cabin,14.8f);
            gateTime=0;
        }

        void PortView(Transform eye,float weight=1){
            if(portMotion==null||!portMotion.seat.Active)return;
            StepPorts();
            eye.localRotation*=Quaternion.Euler(portMotion.seat.Angle*weight);
        }

        // A display vehicle is never boarded and has no colliders. Use its
        // normal triggers twice in one tick, then sample the very same step and
        // presentation methods at a controlled rate without moving the driver.
        internal Vector3 PortReviewFocus=>Scout?rockets[0].position:Active.position;
        internal bool CheckPort(int type,System.Action<string> snap){
            bool dart=type==7;
            if(!Scout)slot=type==3?1:type==4?2:0;
            yaw=pitch=0;
            Weapons(false,false);
            int feed=dart?3:slot;
            var port=Active;
            int before=Spent(feed);
            var home=port.localPosition;
            var rest=port.localRotation;
            var origin=Muzzle;
            snap?.Invoke("rest");
            var target=origin+transform.forward*20;
            if(dart)Launch(target);else Weapons(true,true);
            var impulse=portMotion.seat.Velocity;
            if(dart)Launch(target);else Weapons(true,true);
            bool delay=Spent(feed)==before+1&&(origin-Muzzle).sqrMagnitude<1e-10f&&
                impulse==portMotion.seat.Velocity;
            float Delta(){
                var q=Quaternion.Inverse(rest)*port.localRotation;
                return 2*Mathf.Rad2Deg*Mathf.Atan2(new Vector3(q.x,q.y,q.z).magnitude,Mathf.Abs(q.w));
            }
            float turn=0,seat=0,slide=0;
            float speed=Speed;
            Speed=0;
            for(int tick=1;tick<=108;tick++){
                AdvancePorts(1f/60);
                PresentPorts(false);
                turn=Mathf.Max(turn,Delta());
                seat=Mathf.Max(seat,portMotion.seat.Angle.magnitude);
                slide=Mathf.Max(slide,1000*Vector3.Distance(home,port.localPosition));
                if(tick==(type==0||type==2||type==4||type==6?4:2))snap?.Invoke("lift");
            }
            float returned=1000*Vector3.Distance(origin,Muzzle);
            bool quiet=!portMotion.Returning&&returned<.1f;
            // Show that the same socket still moves with the rough road when
            // the transient has settled. Check it returns to the initial axes.
            Speed=6;
            float road=0;
            for(int tick=0;tick<24;tick++){
                AdvancePorts(1f/60);PresentPorts(true);
                road=Mathf.Max(road,Delta());
            }
            Speed=speed;PresentPorts(false);
            bool fit=Vector3.Distance(Muzzle,origin)<.0001f;
            bool ok=delay&&quiet&&fit&&seat>.005f&&road>.01f&&(dart?turn<.01f:slide>1&&turn>.03f);
            Debug.Log($"PORT-MOTION type={type} spent={Spent(feed)-before} delay={delay} peak={turn:F3} seat={seat:F4} travelMm={slide:F3} returnMm={returned:F4} road={road:F4} pass={ok}");
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        System.Collections.IEnumerator ReviewPorts(string folder,bool save){
            bool shells=BattleRules.Has("--port-shells"),grille=BattleRules.Has("--port-grille");
            if(shells||grille){
                bool passed=true;
                if(grille)yield return ReviewGrille(folder,save,reported=>passed&=reported);
                if(shells)yield return ReviewCoach(folder,save,reported=>passed&=reported);
                Application.Quit(passed?0:1);yield break;
            }
            int errors=0;
            var cam=new GameObject("Mounted toy review").AddComponent<Camera>();
            var target=RenderTexture.GetTemporary(864,648,24);
            try{
                cam.CopyFrom(player.view);cam.enabled=false;
                cam.rect=new Rect(0,0,1,1);cam.aspect=4f/3;cam.targetTexture=target;
                cam.nearClipPlane=.01f;cam.fieldOfView=42;cam.ResetProjectionMatrix();
                for(int type=0;type<8;type++){
                    var kit=new HouseKit();
                    if(type<5){kit.Preset(3);kit.main=type<=2?type:0;}
                    else{kit.ScoutSet(type==6?5:4);kit.flameScout=type==6;}
                    // The live effects outlast each simulated shot. Move
                    // behind the previous emitter for a clear rest frame.
                    var at=player.transform.position+Vector3.up*15+Vector3.back*(type*9);
                    var car=ValleyHouseArmor.Spawn(player,at,Vector3.forward,kit,null,true);
                    try{
                        bool fixedView=false;
                        void Capture(string step){
                            if(!save)return;
                            if(!fixedView){
                                var focus=type==7?car.PortReviewFocus:Vector3.Lerp(car.Active.position,car.Muzzle,.52f);
                                var offset=car.transform.TransformVector(new Vector3(type==7?-.92f:.73f,.37f,.36f));
                                cam.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                                fixedView=true;
                            }
                            cam.Render();SaveIndexFrame(folder,$"Port-{type:D2}-{step}",target);
                        }
                        if(!car.CheckPort(type,Capture))errors++;
                    }finally{
                        car.gameObject.SetActive(false);Destroy(car.gameObject);
                    }
                    yield return null;
                }
            }finally{
                cam.targetTexture=null;RenderTexture.ReleaseTemporary(target);
                Destroy(cam.gameObject);
            }
            Debug.Log($"PORT-MOTION END count=8 failures={errors}");
            Application.Quit(errors==0?0:1);
        }
    }
}
