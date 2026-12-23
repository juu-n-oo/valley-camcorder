using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        internal readonly bool Spas,M1887;
        internal bool Shotgun=>Spas||M1887;
        internal float LeverOpen {get;private set;}
        Transform lever;
        internal float ShellSeconds=>M1887?1.04f:.68f;
        internal int HullsEjected {get;private set;}
        internal int PelletsFired {get;private set;}
        internal bool ShowingShell=>mag.gameObject.activeSelf;
        Transform pump,gate,spent;
        readonly MeshRenderer stockDetail;
        ParticleSystem muzzleMist;
        Vector3 hullStart,hullVelocity;
        Quaternion hullTurn;
        float hullAge,reach,loadLift;
        bool cycling,closing;
        readonly ValleyToyCar[] spread=new ValleyToyCar[6];

        void BuildShotgun()
        {
            lever=root.Find("Lever");
            pump=root.Find("Pump");
            gate=root.Find("Gate");
            spent=Object.Instantiate(mag,root,false);
            spent.name="Spent hull";
            spent.gameObject.SetActive(false);
            hullAge=1;
            for(int i=0;i<6;i++){
                float a=i*Mathf.PI/3;
                var bb=Node(mag,"BB",pellet);
                bb.localPosition=new Vector3(.0043f*Mathf.Cos(a),.0043f*Mathf.Sin(a),.033f);
                bb.localScale=Vector3.one*.69f;
            }
            mag.gameObject.SetActive(false);
            muzzleMist=Object.Instantiate(gas,root,false);
            muzzleMist.transform.localPosition=new Vector3(0,.068f,M1887?.572f:.723f);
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
            muzzleMist.Emit(15);
        }
        void Eject()
        {
            HullsEjected++;
            hullAge=0;
            hullStart=M1887?root.TransformPoint(0,.086f,.063f):root.TransformPoint(.025f,.061f,.09f);
            hullVelocity=M1887?root.TransformDirection(-.45f,1.18f,-.27f):root.TransformDirection(1.4f,1.22f,-.46f);
            hullTurn=root.rotation;
            spent.gameObject.SetActive(true);
            Cue("Latch");
        }
        void ShotgunMotion(float dt,float progress)
        {
            float phase=npc?Mathf.Repeat(progress*Capacity,1):progress;
            float age=CycleTime-kick;
            float travel=Ease(age,.025f,.105f)*(1-Ease(age,.14f,.245f));
            if(cycling&&age>=(M1887?.20f:.084f)){Eject();cycling=false;closing=true;}
            if(closing&&age>=(M1887?.41f:.185f)){Cue("Rack");closing=false;}
            if(hullAge<.52f){
                hullAge+=dt;
                spent.SetPositionAndRotation(hullStart+hullVelocity*hullAge+Physics.gravity*(.5f*hullAge*hullAge),
                    hullTurn*Quaternion.Euler(730*hullAge,990*hullAge,0));
                if(hullAge>=.52f)spent.gameObject.SetActive(false);
            }
            slide.localPosition=Vector3.back*(.071f*travel);
            trigger.localPosition=Vector3.back*(.006f*Press);
            if(pump)pump.localPosition=Vector3.back*(.008f*travel);
            kick=Mathf.Max(0,kick-dt);
            // The support palm stays on the fore-end. The firing hand carries one shell.
            if(phase<lastPhase)lastPhase=0;
            if(phase>0&&lastPhase==0)Cue("Fabric");
            if(lastPhase<.77f&&phase>=.77f){
                Cue("Seat");
                if(!npc&&reserve>0&&ammo<Capacity){ammo++;reserve--;}
            }
            reach=Ease(phase,0,.21f)*(1-Ease(phase,.8f,1));
            if(M1887){LeverMotion(phase,age,progress);lastPhase=phase;return;}
            float align=Ease(phase,.22f,.62f);
            mag.localPosition=Vector3.Lerp(new Vector3(.094f,-.133f,.047f),
                new Vector3(0,.011f,.101f),align)+new Vector3(0,.023f,.061f)*Ease(phase,.55f,.8f);
            mag.localRotation=Quaternion.Euler(-24*(1-align),38*(1-align),0);
            mag.gameObject.SetActive(phase>.145f&&phase<.78f);
            gate.localRotation=Quaternion.Euler(-26*reach,0,0);
            var hinge=new Vector3(0,.021f,.155f);
            gate.localPosition=hinge-gate.localRotation*hinge;
            lastPhase=phase;
        }

        // The firing hand follows the loop around the receiver pin. The fore-end stays supported.
        void LeverMotion(float phase,float age,float progress)
        {
            float stroke=Ease(age,.075f,.235f)*(1-Ease(age,.285f,.465f));
            float loading=npc?Ease(progress,0,.055f)*(1-Ease(progress,.96f,1)):loadLift;
            LeverOpen=Mathf.Max(stroke,loading);
            Pivot(lever,new Vector3(0,.009f,.04f),-71*LeverOpen);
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
            if(shoulderLoop)shoulderLoop.enabled=viewpoint&&viewpoint.ThirdPerson;
            if(stockDetail)stockDetail.enabled=shoulderLoop.enabled;
            if(reload>0){
                reload+=dt/ShellSeconds;
                if(reload>=1){
                    reload=ammo<Capacity&&reserve>0&&!fire?Mathf.Max(.001f,reload-1):0;
                    lastPhase=0;
                }
            }
            loadLift=Mathf.MoveTowards(loadLift,reload>0?1:0,dt*6);
            float lift=Mathf.SmoothStep(0,1,loadLift);
            float snap=Mathf.Sin(Mathf.PI*Mathf.Clamp01((CycleTime-kick)/.29f));
            var rest=new Vector3(.069f,-.145f+.003f*Mathf.Sin(gait),.224f);
            var pos=Vector3.Lerp(rest,new Vector3(0,M1887?-.098f:-.10f,.246f),aim);
            pos=Vector3.Lerp(pos,new Vector3(.031f,-.118f,.277f),lift);
            root.localPosition=(pos+new Vector3(0,.012f,-.037f)*snap+Vector3.down*(.29f*(1-draw)))/rigScale;
            root.localRotation=Quaternion.Euler(-4*(1-aim)-14*snap-33*lift-25*(1-draw),
                -3*(1-aim)-13*lift,2*snap+95*lift);
            if(M1887){
                float cycle=Ease(CycleTime-kick,.06f,.22f)*(1-Ease(CycleTime-kick,.31f,.53f));
                pos=Vector3.Lerp(Vector3.Lerp(new Vector3(.08f,rest.y,.284f),new Vector3(0,-.098f,.257f),aim),
                    new Vector3(-.038f,-.142f,.324f),lift);
                root.localPosition=(pos+new Vector3(-.044f,.091f,.061f)*cycle+Vector3.back*(.024f*snap)+Vector3.down*(.28f*(1-draw)))/rigScale;
                root.localRotation=Quaternion.Euler(-4*(1-aim)-12*snap-26*lift-9*cycle-18*(1-draw),
                    -4*(1-aim)-16*lift,-27*lift+5*snap+32*cycle);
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
        ValleyHandContact ShotgunContact(bool support,float side)
        {
            if(M1887){
                var grip=support?root.TransformPoint(side*.022f,.028f,.237f):
                    Vector3.Lerp(lever.TransformPoint(side*.018f,-.017f,-.05f),mag.TransformPoint(.018f,.004f,-.022f),reach);
                var wrist=support?root.rotation:Quaternion.Slerp(lever.rotation,mag.rotation,reach);
                return new ValleyHandContact(grip,wrist*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side),1,true);
            }
            var point=support?pump.TransformPoint(side*.023f,.022f,.274f):
                Vector3.Lerp(root.TransformPoint(side*.021f,-.015f,-.02f),mag.TransformPoint(.018f,-.024f,-.039f),reach);
            var rotation=Quaternion.LookRotation(root.forward, -root.right*side);
            return new ValleyHandContact(point,rotation,1,true);
        }
        Vector3[] ShotgunPads(bool support,float side)
        {
            for(int i=0;i<4;i++){
                if(M1887){
                    pads[i]=support?root.TransformPoint(-side*.02f,.048f,.277f-i*.017f):
                        Vector3.Lerp(lever.TransformPoint(.002f,i==0?-.005f:-.022f-i*.006f,i==0?.018f:-.014f-.016f*i),
                            mag.TransformPoint(-.009f,0,.009f-i*.012f),reach);
                }else if(support)pads[i]=pump.TransformPoint(-side*.026f,.028f,.316f-.017f*i);
                else pads[i]=Vector3.Lerp(root.TransformPoint(.004f,.014f-.017f*i,i==0?.04f:.019f-.005f*i),
                    mag.TransformPoint(-.007f,-.009f,-.002f-.011f*i),reach);
            }
            if(M1887){
                pads[4]=support?root.TransformPoint(side*.022f,.061f,.235f):
                    Vector3.Lerp(lever.TransformPoint(-side*.018f,.003f,-.048f),mag.TransformPoint(.008f,0,-.023f),reach);
                return pads;
            }
            pads[4]=support?pump.TransformPoint(side*.029f,.056f,.279f):
                Vector3.Lerp(root.TransformPoint(-side*.02f,.01f,-.01f),mag.TransformPoint(.009f,0,-.031f),reach);
            return pads;
        }
    }
}