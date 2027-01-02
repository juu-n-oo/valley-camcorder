using UnityEngine;

namespace ValleyCamcorder
{
    // These scans use their own sockets. The receiver origin, controls and
    // insert meshes stay in one coordinate frame at both levels of detail.
    internal sealed partial class ValleyEagle
    {
        Transform serviceSelector, chute, serviceLever;
        int queuedCases;
        bool pendingCase, chuteOpen;
        internal bool ServiceFrameReady=>ServiceGun&&(field==TEC9||serviceSelector)&&serviceLever&&trigger&&
            visibleBase&&insertView&&loose!=null&&(measuredStock||field==TEC9)&&OpticalTrimVisible&&
            (field!=FN2000||chute);
        internal float LeverStroke=>serviceLever?-serviceLever.localPosition.z:0;
        internal float ActionStroke=>-slide.localPosition.z;
        internal float ModeAngle=>serviceSelector?Quaternion.Angle(Quaternion.identity,serviceSelector.localRotation):0;
        internal float ChuteAngle=>chute?Quaternion.Angle(Quaternion.identity,chute.localRotation):0;
        internal int CasesInChute=>queuedCases;
        internal float ChangeLength=>ChangeSeconds;
        float ServiceTime=>field switch{
            FN2000=>emptyStart?3.53f:2.59f,
            SCAR=>emptyStart?3.06f:2.21f,
            TEC9=>emptyStart?3.02f:2.24f,
            _=>emptyStart?2.74f:1.94f
        };
        internal float PatrolServiceSeconds=>field switch{FN2000=>3.53f,SCAR=>3.06f,MP7=>2.74f,TEC9=>3.02f,_=>1/.65f};
        Vector3 CosmeticExit=>field switch{
            FFAR=>new(.028f,.073f,-.145f),Model700=>new(.022f,.083f,.124f),
            FN2000=>new(.021f,.086f,.177f),
            SCAR=>new(.026f,.072f,.116f),
            TEC9=>new(.018f,.077f,.098f),
            _=>new(.021f,.068f,-.013f)
        };
        Vector3 ReleaseDirection=>field switch{
            FFAR=>new(1.8f,1.48f,-.06f),Model700=>new(1.63f,1.68f,.37f),
            FN2000=>new(.41f,.51f,2.34f),SCAR=>new(1.92f,1.36f,.26f),TEC9=>new(1.58f,1.06f,.18f),_=>new(1.52f,1.25f,-.38f)
        };
        static string ServiceFinish(string k)=>k switch{
            "Optic" or "Shell" or "Rear" or "Clip" or "Shoe" or "BoltFace" or "Selector" or "Handle"=>null,
            "Round"=>"Brass","Point"=>"Chamber","GlassEdge"=>"Bore",
            "Liner" or "ClipInside" or "HandleInner"=>"Inset",
            "Well" or "Bore"=>"Bore",
            "BoltMetal" or "Rail" or "ClipSpine" or "DoorLip"=>"Chamber",
            "Dots" or "FrontDot"=>"Enamel","Safety"=>"Orange",_=>"Frame"
        };

        void FitServiceParts(string id,MeshFilter[] parts,Material coat){
            if(field is not (TEC9 or G11 or Model700))serviceSelector=Node(root,"Fire selector");
            serviceLever=field is SCAR or TEC9?slide:Node(root,"Charging paddle");
            if(field==FN2000)chute=Node(root,"Forward exit pivot");
            if(field==Model700)roundLift=Node(root,"Single cartridge");
            // FBX object ordering can change between Unity reimports.
            foreach(var p in parts){
                if(!p||p.name!="Clip")continue;
                visibleBase=Node(mag,"Scan Clip",p.sharedMesh,"Slide");
                visibleBase.GetComponent<MeshRenderer>().sharedMaterial=coat;
            }
            foreach(var p in parts){
                if(!p||p.name=="Clip")continue;
                string k=p.name;
                var parent=k switch{
                    "Round" or "Point"=>roundLift,
                    "ClipInside" or "ClipSpine"=>visibleBase,
                    "Handle" or "HandleInner"=>serviceLever,
                    "BoltFace" or "BoltMetal"=>slide,"Selector" or "SelectorBack"=>serviceSelector,
                    "Door" or "DoorLip"=>chute,"Shoe" or "Pull"=>trigger,_=>root};
                var paint=ServiceFinish(k);
                var item=Node(parent,"Scan "+k,p.sharedMesh,paint??"Slide");
                var view=item.GetComponent<MeshRenderer>();
                if(paint==null)view.sharedMaterial=coat;
                switch(k){
                    case "Optic": scannedScope=view;break;
                    case "GlassEdge": opticBacking=view;break;
                    case "ClipInside": insertView=view;InternalPart(view);break;
                    case "ClipSpine": InternalPart(view);break;
                    case "Rear": ReadStock(id,p.sharedMesh);break;
                    case "Sight": opticShell=view;break;
                    case "Dots": opticEnamel=view;break;
                    case "Front": opticTip=view;break;
                    case "FrontDot": opticStripe=view;break;
                }
            }
            gas.transform.localPosition=CosmeticExit;
            gas.transform.localRotation=Quaternion.LookRotation(ReleaseDirection);
            string caseKey=field switch{G11=>null,FFAR=>"fn2000",Model700=>"scar",_=>id};
            foreach(var p in PartsFor("ScanArms/Casings")){
                if(!p||p.name!=caseKey)continue;
                // Reuse the game's world-space hull pool and surface contacts.
                // A case never goes through the projectile or damage system.
                loose=new LooseHull[npc?4:field==MP7?18:field==SCAR?12:16];
                for(int j=0;j<loose.Length;j++){
                    var piece=Node(root,"Spent case",p.sharedMesh,"Brass");
                    piece.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    piece.gameObject.SetActive(false);
                    loose[j].view=piece;
                }
                break;
            }
            IndexCloseRenderer(id);
            if(!(SeriesGun?SeriesFrameReady:ServiceFrameReady))Debug.LogError("Incomplete service prop "+id);
        }

        void ModePose(float u){
            if(!serviceSelector)return;
            if(field==FFAR){
                RotateAbout(serviceSelector,new Vector3(-.022f,.054f,.06f),Quaternion.Euler(-28*u,0,0),Vector3.zero);
                return;
            }
            var pin=field switch{FN2000=>new Vector3(0,.00343f,.03733f),
                SCAR=>new Vector3(0,.03363f,.01072f),_=>new Vector3(0,.05118f,.01610f)};
            var q=field==FN2000?Quaternion.Euler(0,39*u,0):
                Quaternion.Euler((field==SCAR?43:-36)*u,0,0);
            RotateAbout(serviceSelector,pin,q,Vector3.zero);
        }

        void ReleaseCase(){
            pendingCase=false;
            // This forward channel retains a short column before brass
            // emerges. A magazine change does not flush that column.
            if(field==FN2000&&queuedCases<4){queuedCases++;return;}
            chuteOpen=true;
            if(loose==null||npc&&owner&&owner.view&&
               (root.position-owner.view.transform.position).sqrMagnitude>32*32)return;
            HullsEjected++;
            ref var shell=ref loose[(HullsEjected-1)%loose.Length];
            shell.playing=true;shell.age=0;shell.contacts=0;shell.ordinal=HullsEjected;
            shell.at=root.TransformPoint(CosmeticExit);
            var v=ReleaseDirection;
            v.y+=.13f*Mathf.Sin(HullsEjected*2.19f);
            v.x+=.095f*Mathf.Cos(HullsEjected*1.81f);
            shell.velocity=root.TransformDirection(v);
            if(!npc&&owner.Bicycle)shell.velocity+=owner.Bicycle.Body.linearVelocity;
            shell.turn=root.rotation;
            shell.view.SetPositionAndRotation(shell.at,shell.turn);
            shell.view.gameObject.SetActive(true);
        }

        void ReturnServiceParts(){
            if(SeriesGun){ResetSeries();return;}
            if(!ServiceGun)return;
            supportReach=boltReach=handLoad=0;
            PoseMagazine(0);
            if(companion)companion.gameObject.SetActive(false);
            if(serviceLever)serviceLever.localPosition=Vector3.zero;
            slide.localPosition=Vector3.zero;
            trigger.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        }

        void StoreServiceGun(){
            ReturnServiceParts();
            if(pendingCase&&field==FN2000)queuedCases=Mathf.Min(4,queuedCases+1);
            pendingCase=false;
            chuteOpen=false;coverOpen=0;
            if(chute)chute.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            ResetHulls();
        }

        void ServiceMotionStep(float dt,int count,float t){
            float cycle=CycleProgress;
            float pulse=Window(cycle,0,field==MP7?.19f:.26f,.31f,field==SCAR?.87f:.77f);
            float pull=emptyStart?Window(t,.788f,.865f,.883f,.93f):0;
            float lockOpen=field==SCAR&&count==0?
                (.77f*Ease(cycle,0,.26f))*(1-Ease(t,.872f,.932f)):0;
            float travel=field switch{FN2000=>.071f,SCAR=>.078f,TEC9=>.025f,_=>.047f};
            float back=Mathf.Max(pulse,Mathf.Max(pull,lockOpen));
            slide.localPosition=Vector3.back*(travel*back);
            if(serviceLever&&serviceLever!=slide)serviceLever.localPosition=Vector3.back*(travel*pull);
            handLoad=Window(t,.018f,UnlatchAt(field)-.011f,SeatAt(field)+.009f,
                field==MP7?.739f:.754f);
            float reach=emptyStart?Window(t,field==MP7?.736f:.687f,.784f,.907f,.994f):0;
            supportReach=field==MP7?0:reach;
            boltReach=field==MP7?reach:0;
            PoseMagazine(t);
            ExchangeMagazine(t);
            var pin=field switch{FN2000=>new Vector3(0,.0318f,.034f),
                SCAR=>new Vector3(0,.0057f,.0361f),TEC9=>new Vector3(0,.0347f,.040f),_=>new Vector3(0,.047f,.030f)};
            var squeeze=1-Ease(cycle,.20f,.86f);
            RotateAbout(trigger,pin,Quaternion.Euler((field==FN2000?4:13)*squeeze,0,0),
                field==FN2000?Vector3.back*(.003f*squeeze):Vector3.zero);

            FlyHulls(dt);
            if(pendingCase&&cycle+dt/CycleTime>=.192f)ReleaseCase();
            if(chute){
                coverOpen=Mathf.MoveTowards(coverOpen,chuteOpen?1:0,dt*22);
                RotateAbout(chute,new Vector3(.01735f,.0968f,.163f),
                    Quaternion.Euler(0,0,78*coverOpen),Vector3.zero);
            }
            if(t>lastPhase){
                void At(float mark,string key){if(lastPhase<mark&&t>=mark)Cue(key);}
                At(UnlatchAt(field)-.018f,"Latch");At(UnlatchAt(field)+.046f,"SlideOut");
                At(.403f,"Fabric");At(SeatAt(field),"Seat");
                if(emptyStart){At(.797f,"Lift");At(.898f,"Rack");}
            }
            lastPhase=t;
            kick=Mathf.Max(0,kick-dt);
        }
    }
}
