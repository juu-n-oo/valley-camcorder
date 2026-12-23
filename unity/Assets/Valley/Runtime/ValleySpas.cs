using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        internal readonly bool Spas;
        internal const float ShellSeconds=.68f;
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
            muzzleMist.transform.localPosition=new Vector3(0,.068f,.723f);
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
            hullStart=root.TransformPoint(.025f,.061f,.09f);
            hullVelocity=root.TransformDirection(1.4f,1.22f,-.46f);
            hullTurn=root.rotation;
            spent.gameObject.SetActive(true);
            Cue("Latch");
        }
        void ShotgunMotion(float dt,float phase)
        {
            float age=CycleTime-kick;
            float travel=Ease(age,.025f,.105f)*(1-Ease(age,.14f,.245f));
            if(cycling&&age>=.084f){Eject();cycling=false;closing=true;}
            if(closing&&age>=.185f){Cue("Rack");closing=false;}
            if(hullAge<.52f){
                hullAge+=dt;
                spent.SetPositionAndRotation(hullStart+hullVelocity*hullAge+Physics.gravity*(.5f*hullAge*hullAge),
                    hullTurn*Quaternion.Euler(730*hullAge,990*hullAge,0));
                if(hullAge>=.52f)spent.gameObject.SetActive(false);
            }
            slide.localPosition=Vector3.back*(.071f*travel);
            trigger.localPosition=Vector3.back*(.006f*Press);
            pump.localPosition=Vector3.back*(.008f*travel);
            kick=Mathf.Max(0,kick-dt);
            // The support palm stays on the fore-end. The firing hand carries one shell.
            if(phase<lastPhase)lastPhase=0;
            if(phase>0&&lastPhase==0)Cue("Fabric");
            if(lastPhase<.77f&&phase>=.77f){
                Cue("Seat");
                if(!npc&&reserve>0&&ammo<Capacity){ammo++;reserve--;}
            }
            reach=Ease(phase,0,.21f)*(1-Ease(phase,.8f,1));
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
            var pos=Vector3.Lerp(rest,new Vector3(0,-.10f,.246f),aim);
            pos=Vector3.Lerp(pos,new Vector3(.031f,-.118f,.277f),lift);
            root.localPosition=(pos+new Vector3(0,.012f,-.037f)*snap+Vector3.down*(.29f*(1-draw)))/rigScale;
            root.localRotation=Quaternion.Euler(-4*(1-aim)-14*snap-33*lift-25*(1-draw),
                -3*(1-aim)-13*lift,2*snap+95*lift);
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
            var point=support?pump.TransformPoint(side*.023f,.022f,.274f):
                Vector3.Lerp(root.TransformPoint(side*.021f,-.015f,-.02f),mag.TransformPoint(.018f,-.024f,-.039f),reach);
            var rotation=Quaternion.LookRotation(root.forward, -root.right*side);
            return new ValleyHandContact(point,rotation,1,true);
        }
        Vector3[] ShotgunPads(bool support,float side)
        {
            for(int i=0;i<4;i++){
                if(support)pads[i]=pump.TransformPoint(-side*.026f,.028f,.316f-.017f*i);
                else pads[i]=Vector3.Lerp(root.TransformPoint(.004f,.014f-.017f*i,i==0?.04f:.019f-.005f*i),
                    mag.TransformPoint(-.007f,-.009f,-.002f-.011f*i),reach);
            }
            pads[4]=support?pump.TransformPoint(side*.029f,.056f,.279f):
                Vector3.Lerp(root.TransformPoint(-side*.02f,.01f,-.01f),mag.TransformPoint(.009f,0,-.031f),reach);
            return pads;
        }
    }
}