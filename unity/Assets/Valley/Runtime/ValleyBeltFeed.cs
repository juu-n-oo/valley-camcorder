using UnityEngine;

namespace ValleyCamcorder
{
    // The belt, feed cover and container use the same receiver frame as the scan.
    // All landmarks are unchanged when the near-camera meshes stream in.
    internal sealed partial class ValleyEagle
    {
        bool Pouch=>field==M60;
        Transform feedCover;
        Transform[] beltLinks;
        Vector3[] linkSpine;
        float coverContact,layContact,rackContact;
        float BeltServiceLength=>Pouch?(emptyStart?7.12f:6.36f):(emptyStart?6.79f:6.12f);
        Vector3 CoverAxis=>Pouch?new Vector3(0,.114f,.102f):new Vector3(0,.094f,.261f);
        Vector3 BoxMount=>Pouch?new Vector3(-.087f,.085f,.052f):new Vector3(.039f,.005f,.215f);
        Vector3 BeltLatch=>Pouch?new Vector3(-.018f,.120f,-.051f):new Vector3(-.018f,.115f,.088f);
        Vector3 BeltRack=>Pouch?new Vector3(.040f,.052f,.095f):new Vector3(.058f,.048f,.136f);
        Vector3 ShoePin=>Pouch?new Vector3(0,.0115f,.037f):new Vector3(0,.0113f,.052f);
        static Vector3 BoxHand(int id)=>id==M60?new Vector3(-.127f,.017f,.059f):new Vector3(-.034f,-.069f,.225f);
        bool BeltSightReady=>TrimActive(opticShell,Pouch?root:feedCover)&&
            TrimActive(opticEnamel,Pouch?root:feedCover)&&TrimActive(opticTip,root)&&TrimActive(opticStripe,root);
        internal float LidTravel=>feedCover?Quaternion.Angle(Quaternion.identity,feedCover.localRotation):0;
        internal int ExposedLinks {
            get{
                int n=0;
                if(beltLinks!=null)foreach(var link in beltLinks)if(link.gameObject.activeSelf)n++;
                return n;
            }
        }
        internal bool FeedRegistered {
            get{
                if(!feedCover||!BeltSightReady||linkSpine==null)return false;
                foreach(var p in linkSpine)if(p.sqrMagnitude<1e-6f)return false;
                return (feedCover.TransformPoint(CoverAxis)-root.TransformPoint(CoverAxis)).sqrMagnitude<1e-7f;
            }
        }

        static string BeltFinish(string key){
            if(key.StartsWith("Belt",System.StringComparison.Ordinal)){
                if(key.StartsWith("BeltBrass",System.StringComparison.Ordinal))return "Brass";
                if(key.StartsWith("BeltTip",System.StringComparison.Ordinal))return "Jacket";
                return "Frame";
            }
            return key switch{
                "Safety"=>"Orange","Bore"=>"Bore","Sight" or "Front"=>"Frame",
                "Dots" or "FrontDot"=>"Enamel",
                "CoverInside" or "ClipInside" or "Liner"=>"Inset",
                "FeedRail" or "CoverRail"=>"Chamber",_=>null};
        }
        void FitBeltParts(string id,MeshFilter[] parts,Material coat){
            feedCover=Node(root,"Top cover pivot");
            beltLinks=new Transform[Pouch?5:8];
            linkSpine=new Vector3[beltLinks.Length];
            for(int i=0;i<beltLinks.Length;i++)beltLinks[i]=Node(root,"Feed link "+i);
            foreach(var part in parts){
                if(!part||!part.sharedMesh)continue;
                string key=part.name;
                var parent=key switch{
                    "Cover" or "CoverInside" or "CoverRail"=>feedCover,
                    "Clip" or "ClipInside"=>mag, "BoltFace"=>slide, "Shoe"=>trigger,
                    "Sight" or "Dots" when !Pouch=>feedCover,_=>root};
                if(key.StartsWith("Belt",System.StringComparison.Ordinal)){
                    int slot=int.Parse(key.Substring(key.Length-2),System.Globalization.CultureInfo.InvariantCulture);
                    parent=beltLinks[slot];
                    if(key.StartsWith("BeltBrass",System.StringComparison.Ordinal))
                        linkSpine[slot]=part.sharedMesh.bounds.center;
                }
                var paint=BeltFinish(key);
                var item=Node(parent,"Scan "+key,part.sharedMesh,paint??"Slide");
                var renderer=item.GetComponent<MeshRenderer>();
                if(paint==null)renderer.sharedMaterial=coat;
                switch(key){
                    case "Rear": ReadStock(id,part.sharedMesh);break;
                    case "Sight": opticShell=renderer;break;
                    case "Dots": opticEnamel=renderer;break;
                    case "Front": opticTip=renderer;break;
                    case "FrontDot": opticStripe=renderer;break;
                }
            }
            IndexCloseRenderer(id);
            if(!FeedRegistered)Debug.LogError("Missing feed or optical part on "+id);
        }

        void BeltPose(float t,float gait){
            float lift=Raise(t),ads=SightAlignment;
            var low=new Vector3((Pouch?.099f:.106f)+.003f*Mathf.Sin(gait),
                (Pouch?-.196f:-.174f)+.0025f*Mathf.Cos(gait),Pouch?.274f:.269f);
            var pos=Vector3.Lerp(low,new Vector3(0,-.125f,Pouch?.277f:.273f),ads);
            var reach=Window(t,.22f,.35f,.46f,.60f);
            pos+=(Pouch?new Vector3(.017f,.014f,.106f):new Vector3(-.011f,.018f,.112f))*lift;
            pos+=new Vector3(-.015f,.020f,.010f)*reach+new Vector3(.04f,-.35f,-.095f)*(1-draw);
            root.localPosition=pos/rigScale;
            root.localRotation=Quaternion.Euler(BeltAttitude(t)+
                new Vector3(-4*(1-ads)-27*(1-draw),-7*(1-ads),-1.3f*(1-ads)));
            if(!owner.Bicycle&&draw>.95f&&owner.hands!=null){
                var eye=owner.view.transform;
                var offset=eye.InverseTransformDirection(owner.hands.WeaponLeft.GripReachCorrection(eye,Contact(true,false)));
                offset.x*=1-ads;offset.y*=1-ads;
                root.localPosition+=Vector3.ClampMagnitude(offset,.057f)*(1-lift)/rigScale;
            }
        }
        Vector3 BeltAttitude(float t){
            float lift=Raise(t),change=Window(t,.195f,.34f,.46f,.61f);
            float slap=Window(t,.745f,.77f,.779f,.821f);
            float lay=Window(t,.49f,.59f,.67f,.744f);
            return new Vector3((Pouch?-14:-10)*lift-5*change+3*slap,
                (Pouch?-31:-24)*lift+6*change-4*lay,
                (Pouch?17:-14)*lift+(Pouch?10:-9)*change-6*slap);
        }
        static void RotateAbout(Transform joint,Vector3 pivot,Quaternion rotation,Vector3 delta){
            joint.localRotation=rotation;
            joint.localPosition=pivot-rotation*pivot+delta;
        }
        void ResetBeltPose(){
            if(!feedCover)return;
            feedCover.localPosition=slide.localPosition=mag.localPosition=trigger.localPosition=Vector3.zero;
            feedCover.localRotation=slide.localRotation=mag.localRotation=trigger.localRotation=Quaternion.identity;
            coverContact=layContact=rackContact=handLoad=supportReach=boltReach=0;
            LayBelt(ammo,0,0);
        }

        // Follow the actual, curved line of the authored brass centres. Each
        // moving link travels into its neighbour's seat. The first disappears
        // inside the receiver, the next enters at the lip of the container.
        void LayBelt(int amount,float cycle,float t){
            float removed=Window(t,.173f,.246f,.544f,.662f);
            float lift=Window(t,.157f,.201f,.224f,.273f)+Window(t,.512f,.587f,.612f,.678f);
            var offset=new Vector3(Pouch?-.044f:.035f,Pouch?.009f:-.014f,0)*removed;
            for(int i=0;i<beltLinks.Length;i++){
                var part=beltLinks[i];
                int size=beltLinks.Length;
                // Count is already decremented. Each surviving link starts at
                // the next station, including the last one to leave the box.
                // Do not introduce an extra round when the belt runs out.
                bool show=i<amount;
                if(part.gameObject.activeSelf!=show)part.gameObject.SetActive(show);
                var p=linkSpine[i];
                var next=i+1<size?linkSpine[i+1]:p+(p-linkSpine[i-1]);
                float influence=1f-i/(float)size;
                var high=offset*influence+Vector3.up*((Pouch?.043f:.063f)*lift*influence);
                var q=Quaternion.Euler(-5*lift*influence,0,(Pouch?1:-1)*removed*influence*22);
                // Blend from the next station at shot onset to the exact
                // authored station after feeding, avoiding accumulated drift.
                var movement=Vector3.Lerp(p,next,cycle)-p;
                RotateAbout(part,p,mag.localRotation*q,mag.localPosition+
                    mag.localRotation*(p+high+movement)-p);
            }
        }
        void BeltMotion(float dt,int count,float t){
            float cycle=CycleProgress;
            if(!feedCover){lastPhase=t;kick=Mathf.Max(0,kick-dt);return;}
            float open=Window(t,.086f,.171f,.69f,.773f);
            float latch=Window(t,.772f,.784f,.79f,.805f);
            RotateAbout(feedCover,CoverAxis,Quaternion.Euler(open*(Pouch?86:88)+latch*1.6f,0,0),Vector3.zero);
            float lift=Window(t,.273f,.345f,.462f,.527f);
            float travel=Window(t,.312f,.399f,.418f,.484f);
            var delta=(Pouch?new Vector3(-.054f,-.085f,.008f):new Vector3(0,-.154f,.012f))*lift+
                new Vector3(-.128f,-.163f,-.066f)*travel;
            var turn=Quaternion.Euler(-16*travel,travel*(Pouch?20:11),-13*travel);
            RotateAbout(mag,BoxMount,turn,delta);
            int supplied=t>.41f?(npc?Capacity:Mathf.Min(Capacity,count+reserve)):count;
            float back=t>0?0:Window(cycle,0,.245f,.34f,.83f);
            float feed=t>0||kick<=0?0:1-Ease(cycle,.087f,.68f);
            LayBelt(supplied,feed,t);
            float rack=emptyStart?Window(t,.846f,.884f,.901f,.929f):0;
            slide.localPosition=Vector3.back*((Pouch?.069f:.083f)*Mathf.Max(back,rack));
            RotateAbout(trigger,ShoePin,Quaternion.Euler((Pouch?18:16)*Press,0,0),Vector3.zero);
            coverContact=Window(t,.015f,.080f,.169f,.232f)+Window(t,Pouch?.634f:.652f,.688f,.776f,.839f);
            // On the Pecheneg the right hand lays the belt. Keep the left
            // hand supporting the box until the right hand comes back.
            handLoad=Window(t,.205f,.269f,Pouch?.529f:.648f,Pouch?.602f:.698f);
            layContact=Window(t,.513f,.566f,Pouch?.65f:.619f,Pouch?.702f:.671f);
            rackContact=emptyStart?Window(t,.778f,.84f,.922f,.988f):0;
            supportReach=Mathf.Max(coverContact,Pouch?layContact:0);
            boltReach=Mathf.Max(rackContact,Pouch?0:layContact);
            if(t>lastPhase){
                void At(float when,string key){if(lastPhase<when&&t>=when)Cue(key);}
                At(.083f,"Latch");At(.155f,"Lift");At(.259f,"SlideOut");
                At(.391f,"Fabric");At(.524f,"Seat");At(.614f,"Strip");
                At(.771f,"Latch");if(emptyStart)At(.918f,"Rack");
            }
            lastPhase=t;kick=Mathf.Max(0,kick-dt);
        }

        // One contact frame per hand, shared by the first-person arm solver
        // and the world rig. The hand operating the belt changes with its side.
        ValleyHandContact BeltGrip(bool support,float side){
            float t=lastPhase;
            var p=support?root.TransformPoint(side*(Pouch?.034f:.029f),Pouch?.026f:.022f,Pouch?Spec.fore:.293f):
                root.TransformPoint(side*.023f,Pouch?-.016f:-.027f,-.019f);
            var turn=root.rotation*Quaternion.LookRotation(Vector3.forward,-Vector3.right*side);
            if(support){
                var around=4*handLoad*(1-handLoad);
                p=Vector3.Lerp(p,mag.TransformPoint(BoxHand(field)),handLoad)+
                    root.TransformVector(new Vector3(Pouch?-.097f:-.057f,-.017f,.047f)*around);
                turn=Quaternion.Slerp(turn,mag.rotation*Quaternion.Euler(12,-16,78),handLoad);
            }
            if(feedCover&&layContact>0&&support==Pouch){
                var finger=beltLinks[0].TransformPoint(linkSpine[0]);
                var normal=root.rotation*new Vector3(side*.037f,.037f,.012f);
                p=Vector3.Lerp(p,finger+normal,layContact)+root.right*(side*.061f*4*layContact*(1-layContact));
                turn=Quaternion.Slerp(turn,root.rotation*Quaternion.Euler(16,side*-37,-side*40),layContact);
            }
            if(support&&feedCover&&coverContact>0){
                var lift=coverContact;
                var handle=feedCover.TransformPoint(BeltLatch);
                p=Vector3.Lerp(p,handle+root.rotation*new Vector3(-.037f,.031f,.009f),lift);
                p+=root.TransformVector(new Vector3(-.119f,.067f,.020f)*(lift*(1-lift)*4));
                turn=Quaternion.Slerp(turn,root.rotation*Quaternion.Euler(22,38,36),lift);
            }
            if(!support&&rackContact>0){
                p=Vector3.Lerp(p,slide.TransformPoint(BeltRack+new Vector3(.033f,.007f,-.017f)),rackContact);
                p+=root.right*(.044f*4*rackContact*(1-rackContact));
                turn=Quaternion.Slerp(turn,root.rotation*Quaternion.Euler(-13,-20,-68),rackContact);
            }
            return new ValleyHandContact(p,turn,1,true);
        }
        Vector3[] BeltPads(bool support,float side){
            var grip=BeltGrip(support,side).Point;
            for(int i=0;i<5;i++){
                bool thumb=i==4;
                var delta=support?(thumb?new Vector3(side*.004f,.028f,.019f):
                    new Vector3(-side*(.050f-.003f*i),-.009f,.025f-.015f*i)):
                    (thumb?new Vector3(-side*.043f,.020f,.001f):new Vector3(-side*(.026f-.002f*i),.020f-.015f*i,.036f-.002f*i));
                var point=grip+root.rotation*delta;
                if(!support){
                    if(i==0){
                        var shoe=trigger.TransformPoint(ShoePin+new Vector3(side*.001f,-.012f,.004f));
                        point=Vector3.Lerp(shoe,root.TransformPoint(side*.023f,.011f,.047f),Window(lastPhase,0,.065f,.926f,1));
                    }
                    if(rackContact>0){
                        var offset=thumb?new Vector3(.007f,.011f,-.011f):new Vector3(.002f+i*.002f,.015f-.010f*i,.010f);
                        point=Vector3.Lerp(point,slide.TransformPoint(BeltRack+offset),rackContact);
                    }
                }else{
                    var pinch=thumb?new Vector3(.006f,.021f,-.039f):new Vector3(.036f,.022f-.014f*i,.047f);
                    point=Vector3.Lerp(point,grip+mag.rotation*pinch,handLoad);
                }
                if(feedCover&&support==Pouch&&layContact>0){
                    var contact=beltLinks[0].TransformPoint(linkSpine[0]);
                    var pinch=thumb?new Vector3(side*.010f,.008f,-.013f):
                        new Vector3(side*(.004f+.011f*i),.009f+.005f*i,.017f);
                    point=Vector3.Lerp(point,contact+root.rotation*pinch,layContact);
                }
                if(feedCover&&support&&coverContact>0){
                    var p=feedCover.TransformPoint(BeltLatch);
                    var finger=thumb?new Vector3(-.011f,.012f,-.019f):
                        new Vector3(.017f-.011f*i,.010f+.002f*i,.016f);
                    point=Vector3.Lerp(point,p+root.rotation*finger,coverContact);
                }
                pads[i]=point;
            }
            return pads;
        }
    }
}
