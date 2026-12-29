using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        internal readonly bool Spas,M1887,M1897;
        internal bool Shotgun=>field==28||M30||Spas||M1887||M1897;
        internal float LeverOpen {get;private set;}
        Transform lever;
        internal float ShellSeconds=>M30?3.38f/3:M1897?1.25f:M1887?.83f:field==28?.65f:.55f;
        internal int HullsEjected {get;private set;}
        internal int PelletsFired {get;private set;}
        internal bool ShowingShell=>mag.gameObject.activeSelf||M30&&cartridge.gameObject.activeSelf;
        Transform pump,gate,spent;
        readonly MeshRenderer stockDetail;
        ParticleSystem muzzleMist;
        float reach,loadLift;
        // The next action can cycle before the previous hull has hit the
        // ground. Pool the casings on draw, keep their motion in world space.
        struct LooseHull
        {
            internal Transform view;
            internal Vector3 at,velocity;
            internal Quaternion turn;
            internal float age;
            internal int contacts,ordinal;
            internal bool playing;
        }
        LooseHull[] loose;
        internal int HullContacts { get; private set; }
        internal int HullRebounds { get; private set; }

        void ResetHulls()
        {
            if(loose==null){if(spent)spent.gameObject.SetActive(false);return;}
            for(int i=0;i<loose.Length;i++){
                loose[i].playing=false;
                loose[i].view.gameObject.SetActive(false);
            }
        }

        void FlyHulls(float dt)
        {
            if(loose==null||dt<=0)return;
            for(int j=0;j<loose.Length;j++){
                ref var h=ref loose[j];
                if(!h.playing)continue;
                h.age+=dt;
                if(h.age>1.09f){
                    h.playing=false;h.view.gameObject.SetActive(false);
                    continue;
                }
                if(h.contacts<3){
                    var delta=(h.velocity+Physics.gravity*(.5f*dt))*dt;
                    float length=delta.magnitude;
                    h.velocity+=Physics.gravity*dt;
                    // Do not assume a flat floor. Detect stairs, walls and
                    // hard props along the actual swept segment.
                    if(length>.0001f&&Trace(h.at,delta/length,length+.009f,out var hit)){
                        bool first=h.contacts==0;
                        float speed=Mathf.Max(0,-Vector3.Dot(h.velocity,hit.normal));
                        h.at=hit.point+hit.normal*.011f;
                        h.velocity=Vector3.ProjectOnPlane(h.velocity,hit.normal)*.54f+hit.normal*(speed*.255f);
                        h.contacts++;
                        if(first)HullContacts++;else HullRebounds++;
                        if(speed>.62f&&h.contacts<=2&&owner.sound&&!owner.world.Map.RiverAbove(h.at))
                            owner.sound.HullContact(h.at,h.ordinal,!first,speed);
                        if(hit.normal.y>.55f){
                            var tangent=Vector3.ProjectOnPlane(h.velocity,hit.normal);
                            if(tangent.sqrMagnitude<.0001f)tangent=Vector3.Cross(hit.normal,Vector3.right);
                            h.turn=Quaternion.LookRotation(tangent,hit.normal);
                            if(h.velocity.sqrMagnitude<.015f)h.contacts=3;
                        }
                    }
                    else h.at+=delta;
                    if(h.contacts==0)
                        h.turn*=Quaternion.Euler(730*dt,990*dt,0);
                    else if(h.contacts<3)
                        h.turn*=Quaternion.AngleAxis(h.velocity.magnitude*1720*dt,Vector3.forward);
                }
                h.view.SetPositionAndRotation(h.at,h.turn);
            }
        }
        bool cycling,closing;
        readonly ValleyToyCar[] spread=new ValleyToyCar[6];

        void BuildShotgun()
        {
            if(M1897||M30){
                var vapour=gas.main;
                vapour.startLifetime=new ParticleSystem.MinMaxCurve(.14f,.31f);
                vapour.startSize=new ParticleSystem.MinMaxCurve(.058f,.14f);
                vapour.startColor=new Color(.93f,.96f,1,.81f);
                vapour.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            }
            lever=root.Find("Lever");
            pump=root.Find("Pump");
            gate=root.Find("Gate");
            spent=Object.Instantiate(mag,root,false);
            spent.name="Spent hull";
            spent.gameObject.SetActive(false);
            if(!M30){
                loose=new LooseHull[M1897?1:M1887?2:field==28?4:3];
                loose[0].view=spent;
                for(int i=1;i<loose.Length;i++)loose[i].view=Object.Instantiate(spent,root,false);
            }
            for(int i=0;i<6;i++){
                float a=i*Mathf.PI/3;
                var bb=Node(mag,"BB",pellet);
                bb.localPosition=new Vector3(.0043f*Mathf.Cos(a),.0043f*Mathf.Sin(a),.033f);
                bb.localScale=Vector3.one*.69f;
            }
            mag.gameObject.SetActive(false);
            muzzleMist=Object.Instantiate(gas,root,false);
            muzzleMist.transform.localPosition=new Vector3(0,.068f,M1897?.686f:M1887?.572f:.723f);
            muzzleMist.transform.localRotation=Quaternion.identity;
            var main=muzzleMist.main;
            main.startSpeed=new ParticleSystem.MinMaxCurve(1.2f,3.6f);
        }

        void PrepareSpread()
        {
            for(int i=1;i<spread.Length;i++)owner.Equipment.PrepareShot(i,true);
        }
        void Scatter(Vector3 direction,ValleyCharacterDemo shooter)
        {
            var axis=Quaternion.LookRotation(direction);
            float turn=Random.value*6.283185f;
            for(int i=1;i<spread.Length;i++){
                float a=turn+i*1.256637f;
                var offset=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*Random.Range(.019f,.042f);
                spread[i]=Launch((direction+axis*offset).normalized,shooter,i);
            }
            PelletsFired+=spread.Length;
            cycling=true;
            muzzleMist.Emit(M1897||M30?26:15);
        }
        void Eject()
        {
            HullsEjected++;
            ref var h=ref loose[(HullsEjected-1)%loose.Length];
            h.playing=true;h.age=0;h.contacts=0;h.ordinal=HullsEjected;
            h.at=M1887?root.TransformPoint(0,.086f,.063f):root.TransformPoint(.025f,.061f,.09f);
            h.velocity=M1887?root.TransformDirection(-.45f,1.18f,-.27f):root.TransformDirection(1.4f,1.22f,-.46f);
            h.turn=root.rotation;
            h.view.SetPositionAndRotation(h.at,h.turn);
            h.view.gameObject.SetActive(true);
            Cue(M1897||M1887?"Pump":"Eject");
        }
        static float PumpStroke(float age)=>Ease(age,.63f,1.01f)*(1-Ease(age,1.105f,1.42f));
        void ShotgunMotion(float dt,float progress)
        {
            float phase=npc?Mathf.Repeat(progress*Capacity,1):progress;
            float age=CycleTime-kick;
            float travel=Ease(age,.025f,.105f)*(1-Ease(age,.14f,.245f));
            if(field==28)travel=Ease(age,.014f,.081f)*(1-Ease(age,.113f,.208f));
            if(M1887)travel=Ease(age,.085f,.224f)*(1-Ease(age,.29f,.446f));
            if(M1897){
                travel=PumpStroke(age);
                Pivot(hammer,new Vector3(0,.056f,.004f),-32*travel);
            }
            if(cycling&&age>=(M1897?.94f:M1887?.20f:.084f)){Eject();cycling=false;closing=true;}
            if(closing&&age>=(M1897?1.31f:M1887?.41f:.185f)){Cue("Rack");closing=false;}
            FlyHulls(dt);
            slide.localPosition=Vector3.back*((field==28?.064f:M1887?.066f:.071f)*travel);
            var triggerPin=M1897?new Vector3(0,.017f,.016f):M1887?
                new Vector3(0,.012f,.019f):new Vector3(0,.026f,.031f);
            Pivot(trigger,TriggerPivot(triggerPin),(M1887?16:21)*Press);
            if(pump)pump.localPosition=M1897?Vector3.back*(.078f*travel):Vector3.zero;
            kick=Mathf.Max(0,kick-dt*DragAt(age/CycleTime));
            // M1897 transfers the support hand from the pump to the loading gate.
            if(phase<lastPhase)lastPhase=0;
            if(phase>0&&lastPhase==0&&(npc||!retractRound))Cue("Fabric");
            if(lastPhase<.77f&&phase>=.77f){
                Cue("Seat");
                if(!npc&&reserve>0&&ammo<Capacity){ammo++;reserve--;}
            }
            reach=Ease(phase,0,.21f)*(1-Ease(phase,.8f,1));
            if(M1887){LeverMotion(phase,age,progress);lastPhase=phase;return;}
            float align=Ease(phase,.22f,.62f);
            if(M1897){
                // Keep the hull across the palm until the mouth reaches the loading gate.
                mag.localPosition=Vector3.Lerp(new Vector3(.012f,-.238f,.021f),new Vector3(0,.006f,.09f),align)
                    +new Vector3(0,.036f,.063f)*Ease(phase,.61f,.79f);
                mag.localRotation=Quaternion.Euler(-69*(1-align),4*(1-align),0);
            }else if(field==28){
                // The supplied M4 clip uses the left hand, feeding from below
                // without releasing the pistol grip. Arc out clear of the guard.
                float tuck=Ease(phase,.605f,.786f);
                float arc=Mathf.Sin(Mathf.PI*align);
                mag.localPosition=Vector3.Lerp(new Vector3(-.125f,-.138f,.028f),
                    new Vector3(0,-.003f,.094f),align)+new Vector3(-.013f*arc,-.021f*arc+.031f*tuck,.062f*tuck);
                mag.localRotation=Quaternion.Euler(-34*(1-align),-31*(1-align),-14*arc);
            }else{
                mag.localPosition=Vector3.Lerp(new Vector3(.094f,-.133f,.047f),
                    new Vector3(0,.011f,.101f),align)+new Vector3(0,.023f,.061f)*Ease(phase,.55f,.8f);
                mag.localRotation=Quaternion.Euler(-24*(1-align),38*(1-align),0);
            }
            mag.gameObject.SetActive(phase>.145f&&phase<.78f);
            gate.localRotation=Quaternion.Euler(-26*reach,0,0);
            var hinge=new Vector3(0,.021f,.155f);
            // The imported receiver is higher than the old carrier. Anchor
            // its leading edge to the visible underside through the stroke.
            gate.localPosition=M1897?new Vector3(0,.036f,.154f)-
                gate.localRotation*new Vector3(0,.018f,.154f):hinge-gate.localRotation*hinge;
            lastPhase=phase;
        }

        // The firing hand follows the loop around the receiver pin. The fore-end stays supported.
        void LeverMotion(float phase,float age,float progress)
        {
            float stroke=Ease(age,.075f,.235f)*(1-Ease(age,.285f,.465f));
            float loading=npc?Ease(progress,0,.055f)*(1-Ease(progress,.96f,1)):loadLift;
            LeverOpen=Mathf.Max(stroke,loading);
            // The receiver pin lies above the front edge of the exposed
            // loop. Roll the top block clear of the loading hand on the same
            // stroke. A straight reciprocating slide cut through the stock.
            Pivot(lever,new Vector3(0,-.002f,.066f),-71*LeverOpen);
            Pivot(slide,new Vector3(0,.009f,.116f),-64*Ease(LeverOpen,.06f,.94f));
            Pivot(gate,new Vector3(0,.043f,.014f),51*LeverOpen);
            Pivot(hammer,new Vector3(0,.05f,.01f),-34*LeverOpen);
            float align=Ease(phase,.16f,.58f);
            mag.localPosition=Vector3.Lerp(new Vector3(.15f,-.047f,.034f),new Vector3(0,.103f,.061f),align)
                +new Vector3(0,-.047f,.017f)*Ease(phase,.58f,.79f);
            mag.localRotation=Quaternion.Euler(22*(1-align),-39*(1-align),0);
            mag.gameObject.SetActive(phase>.13f&&phase<.79f);
        }
        static void Pivot(Transform part,Vector3 pivot,float degrees)
        {
            part.localRotation=Quaternion.Euler(degrees,0,0);
            part.localPosition=pivot-part.localRotation*pivot;
        }

        void ShotgunPose(float gait,float dt,bool fire)
        {
            ScanVisibility();
            if(shoulderLoop)shoulderLoop.enabled=viewpoint&&viewpoint.ThirdPerson;
            if(stockDetail)stockDetail.enabled=shoulderLoop.enabled;
            if(reload>0){
                float advance=dt*DragAt(reload)/ShellSeconds;
                reload=retractRound?Mathf.Max(0,reload-advance*1.65f):reload+advance;
                if(!retractRound&&lastPhase<.77f&&reload>=1)reload=.9999f; // Still process the seat event after a hitch.
                if(reload>=1){
                    reload=ammo<Capacity&&reserve>0&&!stoppingService?Mathf.Max(.001f,reload-1):0;
                    lastPhase=0;
                }
            }
            loadLift=Mathf.MoveTowards(loadLift,reload>0?1:0,dt*6);
            float lift=Mathf.SmoothStep(0,1,loadLift);
            float snap=Mathf.Sin(Mathf.PI*Mathf.Clamp01((CycleTime-kick)/.29f));
            var rest=new Vector3(.069f,-.145f+.003f*Mathf.Sin(gait),.224f);
            var pos=Vector3.Lerp(rest,new Vector3(0,field==28?-.125f:M1887?-.098f:-.10f,.246f),aim);
            pos=Vector3.Lerp(pos,new Vector3(.031f,-.118f,.277f),lift);
            root.localPosition=(pos+new Vector3(0,.012f,-.037f)*snap+Vector3.down*(.29f*(1-draw)))/rigScale;
            root.localRotation=Quaternion.Euler(-4*(1-aim)-14*snap-33*lift-25*(1-draw),
                -3*(1-aim)-13*lift,2*snap+95*lift);
            if(field==28){
                float seat=Window(reload,.46f,.66f,.76f,.97f);
                pos=Vector3.Lerp(Vector3.Lerp(rest,new Vector3(0,-.125f,.246f),aim),
                    new Vector3(.089f,-.117f,.322f),lift);
                root.localPosition=(pos+new Vector3(0,.012f,-.037f)*snap
                    +new Vector3(.004f,.005f,.006f)*seat+Vector3.down*(.29f*(1-draw)))/rigScale;
                root.localRotation=Quaternion.Euler(-4*(1-aim)-13*snap-30*lift-25*(1-draw)+3*seat,
                    -3*(1-aim)-17*lift,-62*lift+2*snap-4*seat);
            }
            if(M1887){
                float cycle=Ease(CycleTime-kick,.06f,.22f)*(1-Ease(CycleTime-kick,.31f,.53f));
                pos=Vector3.Lerp(Vector3.Lerp(new Vector3(.08f,rest.y,.284f),new Vector3(0,-.098f,.257f),aim),
                    new Vector3(-.038f,-.142f,.324f),lift);
                root.localPosition=(pos+new Vector3(-.044f,.091f,.061f)*cycle+Vector3.back*(.024f*snap)+Vector3.down*(.28f*(1-draw)))/rigScale;
                root.localRotation=Quaternion.Euler(-4*(1-aim)-12*snap-26*lift-9*cycle-18*(1-draw),
                    -4*(1-aim)-16*lift,-27*lift+5*snap+32*cycle);
            }
            if(M1897){
                float stroke=PumpStroke(CycleTime-kick);
                var hip=new Vector3(.089f,rest.y,.209f);
                pos=Vector3.Lerp(Vector3.Lerp(hip,new Vector3(0,-.09f,.233f),aim),
                    new Vector3(.114f,-.148f,.34f),lift);
                root.localPosition=(pos+new Vector3(-.029f,-.018f,.025f)*stroke+new Vector3(0,.015f,-.044f)*snap+Vector3.down*(.29f*(1-draw)))/rigScale;
                root.localRotation=Quaternion.Euler(-5*(1-aim)-12*snap-6*stroke-39*lift-21*(1-draw),
                    -5*(1-aim)-9*lift,-57*lift+4*snap+9*stroke);
            }
            // Keep the sight axis fixed while bringing the fore-end inside arm reach.
            if(!owner.Bicycle&&draw>.95f&&owner.hands!=null){
                var eye=owner.view.transform;
                var correction=owner.hands.WeaponLeft.GripReachCorrection(eye,Contact(true,false));
                var local=eye.InverseTransformDirection(correction);
                local.x*=1-aim;local.y*=1-aim;
                root.localPosition+=Vector3.ClampMagnitude(local,.066f)/rigScale;
            }
        }
        // Let the heel of the hand go around the side wall on the
        // return from the top. A direct lerp from the shell to the
        // open lever took the three lower fingers through the wood.
        Vector3 LeverRelease(float side){
            float t=lastPhase;
            float arc=Window(t,.729f,.852f,.881f,.998f);
            float roll=Window(t,.358f,.562f,.769f,.916f);
            return root.TransformVector(new Vector3(side*(.095f*arc+.012f*roll),
                .025f*roll+.011f*arc,-.020f*arc));
        }
        ValleyHandContact ShotgunContact(bool support,float side)
        {
            if(M1887){
                var grip=support?root.TransformPoint(side*.022f,.028f,.237f):
                    Vector3.Lerp(lever.TransformPoint(side*.018f,-.017f,-.05f),mag.TransformPoint(side*.018f,.004f,-.022f),reach)+LeverRelease(side);
                var wrist=support?root.rotation:Quaternion.Slerp(lever.rotation,mag.rotation,reach);
                return new ValleyHandContact(grip,wrist*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side),1,true);
            }
            if(M1897){
                var palm=support?Vector3.Lerp(pump.TransformPoint(side*.009f,.031f,.264f),
                    mag.TransformPoint(-.011f,-.027f,-.043f),reach):root.TransformPoint(side*.02f,.015f,-.038f);
                var basis=support?Quaternion.Slerp(root.rotation,mag.rotation,reach):root.rotation;
                return new ValleyHandContact(palm,basis*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side),1,true);
            }
            if(field==28){
                var palm=support?Vector3.Lerp(pump.TransformPoint(side*.023f,.022f,.274f),
                    mag.TransformPoint(side*.017f,-.022f,-.035f),reach):
                    root.TransformPoint(side*.021f,-.015f,-.02f);
                Quaternion basis=support?Quaternion.Slerp(root.rotation,mag.rotation,reach):root.rotation;
                return new ValleyHandContact(palm,basis*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side),1,true);
            }
            var point=support?pump.TransformPoint(side*.023f,.022f,.274f):
                Vector3.Lerp(root.TransformPoint(side*.021f,-.015f,-.02f),mag.TransformPoint(.018f,-.024f,-.039f),reach);
            var rotation=Quaternion.LookRotation(root.forward, -root.right*side);
            return new ValleyHandContact(point,rotation,1,true);
        }
        Vector3[] ShotgunPads(bool support,float side)
        {
            if(field==28){
                for(int i=0;i<4;i++){
                    pads[i]=support?Vector3.Lerp(pump.TransformPoint(-side*.026f,.028f,.316f-.017f*i),
                        mag.TransformPoint(-side*.009f,-.007f,-.002f-.0115f*i),reach):
                        i==0?Vector3.Lerp(trigger.TransformPoint(.004f,.014f,.04f),
                        root.TransformPoint(side*.021f,.03f,.035f),reach):
                        root.TransformPoint(.004f,.014f-.017f*i-(i==3?.0033f:0),.019f-.005f*i);
                }
                pads[4]=support?Vector3.Lerp(pump.TransformPoint(side*.0262f,.044f,.3005f),
                    mag.TransformPoint(side*.009f,.005f,-.026f),reach):
                    root.TransformPoint(-side*.02f,.01f,-.01f);
                return pads;
            }
            if(M1897){
                for(int i=0;i<4;i++){
                    pads[i]=support?Vector3.Lerp(pump.TransformPoint(-side*.02f,.043f,.305f-.017f*i),
                        mag.TransformPoint(.008f,-.011f,-.012f-.009f*i),reach):
                        i==0?trigger.TransformPoint(.003f,.005f,.019f):root.TransformPoint(i==2?-.004f:.003f,.012f-.005f*i-(i==3?.012f:i==2?.004f:0),-.005f-.016f*i);
                }
                pads[4]=support?Vector3.Lerp(pump.TransformPoint(side*.018f,.0665f,.272f),
                    mag.TransformPoint(-.009f,0,-.033f),reach):root.TransformPoint(-side*.019f,.038f,-.032f);
                return pads;
            }
            for(int i=0;i<4;i++){
                if(M1887){
                    pads[i]=support?root.TransformPoint(-side*.02f,.048f,.277f-i*.017f):
                        Vector3.Lerp(i==0?Vector3.Lerp(trigger.TransformPoint(.002f,-.005f,.018f),
                                lever.TransformPoint(.002f,-.005f,.018f),Ease(LeverOpen,0,.23f)):
                                lever.TransformPoint(i==2?.0075f:.002f,-.022f-i*.006f-(i==3?.006f:0),-.014f-.016f*i),
                            mag.TransformPoint(-.009f,0,.009f-i*.012f),reach);
                }else if(support)pads[i]=pump.TransformPoint(-side*.026f,.028f,.316f-.017f*i);
                else pads[i]=Vector3.Lerp(i==0?trigger.TransformPoint(.004f,.014f,.04f):root.TransformPoint(.004f,.014f-.017f*i,.019f-.005f*i),
                    mag.TransformPoint(-.007f,-.009f,-.002f-.011f*i),reach);
            }
            if(M1887){
                pads[4]=support?root.TransformPoint(side*.017f,.061f,.251f):
                    Vector3.Lerp(lever.TransformPoint(-side*.018f,.003f,-.048f),mag.TransformPoint(.008f,0,-.023f),reach);
                if(!support){
                    var path=LeverRelease(side);
                    for(int i=0;i<5;i++)pads[i]+=path;
                }
                return pads;
            }
            pads[4]=support?pump.TransformPoint(new Vector3(side*.029f,.046f,.295f)):
                Vector3.Lerp(root.TransformPoint(-side*.02f,.01f,-.01f),mag.TransformPoint(.009f,0,-.031f),reach);
            return pads;
        }
    }
}