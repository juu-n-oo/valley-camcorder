using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyEagle
    {
        // One local channel drives the original exterior, the short insert
        // behind its cut line and the supporting hand on either camera rig.
        internal static bool Detachable(int id)=>id is 6 or 7 or 9 or 10 or 11 or 18 or >=20 and <=27 or 29 or G11 or FFAR||IsServiceGun(id);
        internal static float UnlatchAt(int id)=>id switch {
            FN2000=>.182f,SCAR=>.158f,MP7=>.17f,TEC9=>.216f,
            G11=>.179f,FFAR=>.17f,
            6=>.15f,7=>.143f,9=>.147f,10=>.161f,11=>.167f,21=>.26f,_=>.16f};
        internal static float SeatAt(int id)=>id switch {
            FN2000=>.612f,SCAR=>.635f,MP7=>.632f,TEC9=>.647f,
            G11=>.648f,FFAR=>.633f,
            6=>.7f,7=>.672f,9=>.688f,10=>.713f,11=>.724f,_=>.65f};
        internal static Vector3 MagazinePalm(int id){
            if(id<18)return new Vector3(id>=10?-.041f:-.037f,id==11?-.069f:id==10?-.085f:-.047f,-.003f);
            if(IsBeltGun(id))return BoxHand(id);
            if(id==G11)return new Vector3(.024f,.142f,.212f);
            if(id==FFAR)return new Vector3(-.04f,-.043f,-.169f);
            if(IsServiceGun(id))return id switch{
                FN2000=>new(-.034f,-.075f,-.121f),SCAR=>new(-.043f,-.074f,.127f),
                MP7=>new(-.032f,-.101f,.007f),_=>new(-.029f,-.089f,.098266f)};
            var socket=ProfileFor(id).well;
            if(id==19)return new Vector3(-.028f,.061f,socket);
            float drift=id==25?0:id is 23 or 24?.049f:id==21?.028f:.011f;
            return new Vector3(-.043f,id==25?-.108f:HasFieldScope(id)?-.026f:-.056f,socket+.55f*.55f*drift);
        }
        static readonly Quaternion CompactSeat=Quaternion.Euler(11,0,0);
        internal static Pose SeatedMagazine(int id)=>id>=18?Pose.identity:
            new Pose(new Vector3(0,-.015f,id>=10?-.002f:id==9?-.021f:-.007f),id>=10?Quaternion.identity:CompactSeat);
        // Upper silhouette above the imported split. The complete 18 has a
        // continuous model already. Match its lower frame edge at y=.0214.
        static float InsetDepth(int id)=>id switch {
            FN2000=>.02585f,SCAR=>.03385f,MP7=>.04785f,TEC9=>.04385f,
            // FFAR split y=.233 mm. The rounded top differs by .115 mm between LODs.
            G11=>.02132f,FFAR=>.029697f,
            6=>.079f,7=>.055f,9=>.069f,10=>.074f,11=>.096f,18=>.0106f,
            20=>.024f,21=>.023f,22=>.032f,23=>.022f,24=>.023f,25=>.038f,
            26=>.030f,27=>.038f,29=>.030f,_=>0};
        static float InsetSlope(int id)=>id switch{FN2000=>-.147f,MP7=>-.178f,6=>.23f,7=>.28f,9=>.24f,_=>0};
        static float FeedTravel(int id,float t)=>Window(t,UnlatchAt(id),
            id>=18?.36f:id>=10?.35f:.33f,id>=18?.5f:id>=10?.53f:.54f,SeatAt(id));
        static float FeedSpan(int id)=>IsServiceGun(id)?id switch{
            FN2000=>.128f,SCAR=>.136f,MP7=>.142f,_=>.122f}:id>=18?FeedHeight(id)+.025f:id>=10?.15f:.116f;

        // Keep the animator's free carry, including each model's roll and
        // pocket arc. The original capture is the reference for hand keys.
        internal static Pose CapturedFeedPose(int id,float t){
            if(IsSeries(id))return SeriesCarry(id,t);
            if(IsServiceGun(id))return ServiceCarry(id,t);
            if(id>=18)return CapturedFieldPose(id,t);
            float tilt=Window(t,.305f,.39f,.51f,.57f);
            float pocket=Window(t,.31f,.44f,.47f,.58f);
            var seat=SeatedMagazine(id);
            var pos=seat.position+seat.rotation*Vector3.down*(FeedSpan(id)*FeedTravel(id,t))
                +new Vector3(-.12f,-.21f,-.038f)*pocket;
            var turn=seat.rotation*Quaternion.Euler((id>=10?-7:4)*tilt,
                (id==11?24:id==10?30:36)*pocket,(id==9?9:12)*pocket);
            return new Pose(pos,turn);
        }
        internal static Pose FeedPose(int id,float t){
            if(IsSeries(id))return SeriesCarry(id,t);
            var seat=SeatedMagazine(id);
            if(t<=UnlatchAt(id)||t>=SeatAt(id))return seat;
            float span=FeedSpan(id),gap=span*FeedTravel(id,t);
            // Set the direction BEFORE the leading edge reaches the opening.
            // Roll and drift are only allowed after the entire width clears.
            float clear=InsetDepth(id)+(id>=18?.024f:.008f);
            var path=seat.position-new Vector3(0,gap,gap*InsetSlope(id));
            if(gap<=clear)return new Pose(path,seat.rotation);
            var free=CapturedFeedPose(id,t);
            float blend=Ease(gap,clear,Mathf.Min(span,clear+(id>=18?.042f:.035f)));
            return new Pose(Vector3.Lerp(path,free.position,blend),
                Quaternion.Slerp(seat.rotation,free.rotation,blend));
        }

        // The old scan cut ran through the side of the body. The wide
        // painted rim and its backing stay fixed. Only the narrower lower
        // shell, its recessed heel and the new insert travel with the hand.
        Transform fixedCollar;
        Mesh splitInsert;
        bool FitSplitCollar(string id,Material coat){
            var parts=PartsFor("ScanArms/WellSeams");
            Mesh Part(string tail){
                string key=id+tail;
                foreach(var part in parts)if(part.name==key)return part.sharedMesh;
                return null;
            }
            var collar=Part("_Fixed");var wall=Part("_Box");
            var inside=Part("_Inside");var floor=Part("_Floor");
            var lip=Part("_Lip");var neck=Part("_Neck");
            if(!collar||!wall||!inside||!lip||!neck||field==25&&!floor){
                Debug.LogError("Incomplete painted collar for "+id);
                return false;
            }
            void Shade(Transform holder,string label,Mesh mesh){
                // The close M16 lining crosses the seam where the standard
                // lining stops. Reserve its renderer with the rest of the rig
                // so streaming cannot change the mirror or camera layer sets.
                var node=Node(holder,label);
                node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var surface=node.gameObject.AddComponent<MeshRenderer>();
                surface.sharedMaterial=Finish("Relief");
                surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            fixedCollar=Node(root,"Scan fixed collar",collar,"Slide");
            fixedCollar.GetComponent<MeshRenderer>().sharedMaterial=coat;
            Shade(fixedCollar,"Recess",inside);
            Shade(fixedCollar,"Lower lip",lip);
            var box=Node(mag,"Scan Clip",wall,"Slide");
            box.GetComponent<MeshRenderer>().sharedMaterial=coat;
            if(floor||!npc&&!noDetail)Shade(box,"Recess Clip",floor);
            splitInsert=neck;
            return true;
        }

        static Mesh[] insertModels;
        MeshRenderer insertView;
        Transform visibleBase;
        void AttachMagazineInsert(){
            int id=WeaponId;
            if(!Detachable(id))return;
            var seat=SeatedMagazine(id);
            mag.SetLocalPositionAndRotation(seat.position,seat.rotation);
            visibleBase=mag.Find(id==18?"Mag":"Scan Clip");
            if(id==18||!visibleBase)return;
            var model=splitInsert;
            if(!model){
                if(insertModels==null||insertModels.Length==0||!insertModels[0])
                    insertModels=Resources.LoadAll<Mesh>("ValleyGear/CartridgeLiners");
                string key="ValleyMesh-"+id+"-12";
                foreach(var part in insertModels)if(part.name==key){model=part;break;}
            }
            if(!model){
                Debug.LogError("Missing magazine insert for slot "+id);
                return;
            }
            var piece=Node(visibleBase,"Clip insert",model,id==25?"OliveMetal":"Inset");
            insertView=piece.GetComponent<MeshRenderer>();
            InternalPart(insertView);

            // Measure the mouth on the insert, in the same local basis as
            // the moving BB and follower. Keep the original cut untouched.
            var bounds=model.bounds;
            float height=InsetDepth(id);
            var mouth=bounds.center;
            mouth.y=bounds.max.y-.0011f;
            mouth.z+=InsetSlope(id)*(.5f*height+.001f);
            feedMouth=Quaternion.Inverse(seat.rotation)*(mouth-seat.position);
            feedStroke=height-.011f;
            if(!Long){
                for(int i=0;i<Capacity;i++)
                    rounds[i].localPosition=feedMouth-Vector3.up*(i*InsertPitch);
                InternalPart(rounds[0].GetComponent<MeshRenderer>());
                InternalPart(follower.GetComponent<MeshRenderer>());
            }
        }
        float InsertPitch=>Mathf.Min(Pitch,feedStroke/Capacity);
        void InternalPart(MeshRenderer view){
            view.forceRenderingOff=true;
            feedInterior.Add(view);
        }
        void PoseMagazine(float phase){
            int id=WeaponId;
            var pose=FeedPose(id,phase);
            mag.SetLocalPositionAndRotation(pose.position,pose.rotation);
            if(!insertView)return;
            // The closed shell occludes these parts. Never hide the base or
            // turn the displaced fallback casing back on during a change.
            bool open=phase>UnlatchAt(id)&&phase<SeatAt(id);
            if(open==feedShowing)return;
            feedShowing=open;
            foreach(var part in feedInterior)part.forceRenderingOff=!open;
        }
        void RestoreMagazine(){
            if(SeriesGun){ResetSeries();return;}
            if(!mag||!Detachable(WeaponId))return;
            supportReach=boltReach=handLoad=cartridgeReach=0;
            if(ServiceGun){ReturnServiceParts();return;}
            if(Long){
                PoseMagazine(0);
                UpdateFieldFeed(ammo);
            }else Magazine(ammo,0);
        }
    }
}
