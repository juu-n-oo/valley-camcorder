using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // Use the normal patrol rig, motion data and firearm. Advance only the
        // pose clock so no rounds are expended during the side-by-side captures.
        internal void SamplePatrolGun(int step)
        {
            bool carried=step<0;
            State=carried?MatchState.Search:step>0?MatchState.Refill:MatchState.Attack;
            cooldown=999;nextThrow=Time.time+999;
            alert=carried?.48f:1;
            patrolVelocity=Vector3.zero;
            refillPhase=Mathf.Max(0,step)/40f;
            remaining=step>0?0:patrolEagle.Capacity;
            for(int i=0;i<joints.Length;i++){
                int a=(i+2)*PoseWidth;
                var spacing=i==6?Vector3.left*.059f:i==12?Vector3.right*.059f:Vector3.zero;
                joints[i].SetLocalPositionAndRotation(Point(poses,a)+spacing,Turn(poses,a));
            }
            // An empty review scene has no live enemy. Request the intended pose,
            // keeping the service and combat animation clocks but never firing.
            AbsorbImpact(.025f);
            EaglePose(.025f,false,true);
            RollSleeves(.025f);
            FlexGloves(.025f);
        }

        internal void CheckPatrolGun(int step,int slot)
        {
            var e=patrolEagle;
            var l=e.Contact(true,false).Point;var r=e.Contact(false,false).Point;
            var direction=e.root.forward;
            float missL=Vector3.Distance(joints[8].TransformPoint(GripDatum),l);
            float missR=Vector3.Distance(joints[14].TransformPoint(GripDatum),r);
            float shortening=float.MaxValue;
            float lengths=0;
            for(int i=6;i<=12;i+=6){
                float arm=Vector3.Distance(joints[i].position,joints[i+1].position)+Vector3.Distance(joints[i+1].position,joints[i+2].position);
                lengths+=arm*.5f;
                shortening=Mathf.Min(shortening,arm-Vector3.Distance(joints[i].position,joints[i+2].position));
            }
            bool stock=e.ShoulderEnd(out var butt);
            var separation=stock?body.InverseTransformDirection(butt-joints[12].position):Vector3.zero;
            var localGun=body.InverseTransformDirection(e.root.position-joints[12].position);
            float length=stock?Vector3.Dot(e.Muzzle-butt,direction):0;
            var barrel=e.root.InverseTransformPoint(e.Muzzle);
            Debug.Log($"SQUAD-POSE slot={slot:D2} type={e.root.name.Replace(' ','_')} frame={step} kit={look!=null} scale={body.lossyScale.y:F3}/{e.root.lossyScale.y:F3} left={1000*missL:F3} right={1000*missR:F3} slack={1000*shortening:F3} arm={1000*lengths:F2} stock={stock} butt={separation:F4} root={localGun:F4} length={length:F3} muzzle={barrel:F4}");
        }

        internal Transform SquadRoot=>body;
        internal Vector3 SquadChest=>(joints[6].position+joints[12].position)*.5f;
    }

    public sealed partial class ValleyTape
    {
        IEnumerator ReviewPatrolGuns(string folder,bool compare,bool costumes)
        {
            var cam=new GameObject("Patrol gun inspection").AddComponent<Camera>();
            cam.CopyFrom(player.view);cam.enabled=false;
            cam.nearClipPlane=.021f;cam.fieldOfView=45;
            cam.rect=new Rect(0,0,1,1);
            cam.ResetProjectionMatrix();cam.ResetWorldToCameraMatrix();cam.ResetCullingMatrix();
            var rt=RenderTexture.GetTemporary(1024,768,24);
            cam.targetTexture=rt;
            Time.captureDeltaTime=.0001f;
            for(int spin=0;spin<12;spin++)yield return null;
            var start=player.transform.position+player.transform.forward*5;
            if(Physics.Raycast(start+Vector3.up*2,Vector3.down,out var hit,6,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                start=hit.point;
            var direction=player.transform.position-start;direction.y=0;
            int shots=0,count=0;
            for(int i=0;i<22;i++){
                var scout=player.Facilities.CreateAnimationDemo();
                bool rabbit=(i&1)==0;
                var style=costumes?SchoolRules.Current.Draw(52746+i*131,SchoolRules.Current.storiesThrough):null;
                if(style!=null)style.rabbit=rabbit;
                scout.BeginPatrol(start,rabbit,player.transform,1,style);
                scout.enabled=false;scout.ArmForMatch();scout.Dispatch(start,i);
                scout.SquadRoot.rotation=Quaternion.LookRotation(direction);
                if(scout.patrolEagle==null){Debug.LogError("SQUAD missing gun "+i);Destroy(scout.gameObject);continue;}
                count++;
                for(int variant=compare?0:1;variant<2;variant++){
                    ValleyCharacterDemo.MatchShoulder=variant==1;
                    for(int tick=-18;tick<=39;tick++){
                        int step=tick<-9?-1:Mathf.Max(0,tick);
                        scout.SamplePatrolGun(step);
                        if(tick<0&&tick!=-10)continue;
                        scout.CheckPatrolGun(step,i);
                        if(step is not (-1 or 0 or 9 or 19 or 32))continue;
                        var gun=scout.patrolEagle.root;
                        var trunk=scout.SquadChest;
                        var frame=scout.SquadRoot.rotation;
                        for(int side=0;side<(step==0||step==19?2:1);side++){
                            bool wide=(step is -1 or 0)&&side==0;
                            var focus=wide?trunk+frame*new Vector3(0,-.047f,.151f):Vector3.Lerp(trunk,gun.position,.82f);
                            var orbit=side==0?new Vector3(.46f,.12f,.052f):new Vector3(-.44f,.13f,.20f);
                            if(wide)orbit=new Vector3(1.05f,.091f,-.16f);
                            var eye=focus+frame*orbit;
                            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                            cam.Render();
                            SaveIndexFrame(folder,$"PatrolGrip-{i:D2}-{variant}-{step+1:D2}-{side}",rt);
                            shots++;
                        }
                        yield return null;
                    }
                }
                scout.gameObject.SetActive(false);Destroy(scout.gameObject);
                yield return null;
            }
            cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(cam.gameObject);
            Time.captureDeltaTime=0;
            Debug.Log($"SQUAD-REVIEW count={count} shots={shots} compare={compare} costumes={costumes}");
            Application.Quit(count==22?0:1);
        }
    }
}

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        internal static bool MatchShoulder=System.Array.IndexOf(
            System.Environment.GetCommandLineArgs(),"--legacy-squad-fit")<0;

        static readonly Vector3 inwardPalm=new Vector3(0,-.058f,-.021f);
        bool GrippingStock=>MatchShoulder&&patrolEagle!=null&&patrolEagle.Visible&&
            (!patrolBike||mountedAim||State==MatchState.Refill)&&!armor;
        Vector3 GripDatum=>MatchShoulder?inwardPalm:palmOffset;

        // Match the third-person presentation scale rather than the camera
        // model. Keep the barrel, grip references and animated parts in one
        // transform. Shot origin follows the actual fitted orange tip.
        float StockScale{
            get{
                var e=patrolEagle;
                float factor=e.field switch{
                    28=>.426f,
                    21 or 23 or 25=>.527f,
                    ValleyEagle.FN2000=>.529f,ValleyEagle.SCAR=>.494f,ValleyEagle.MP7=>.572f,ValleyEagle.TEC9=>.625f,
                    ValleyEagle.G11=>.484f,ValleyEagle.FFAR=>.525f,ValleyEagle.Model700=>.482f,
                    35 or 36=>.485f,>=18 and <=29=>.492f,
                    _=>e.Mac||e.Uzi?.576f:e.M1887||e.M1897?.475f:e.M30||e.Spas?.426f:.635f
                };
                return factor*ActorScale/ValleyNajin.ChildScale;
            }
        }

        void SeatPatrolGun(bool mounted,float tuck,ref Quaternion rt,ref Quaternion lt)
        {
            var e=patrolEagle;
            var rig=e.root;
            var l=e.Contact(true,false);var r=e.Contact(false,false);
            // In the stored mascot pose the thumb and index sit on -side X.
            // Roll each forearm so the index is above the little finger.
            rt=r.Rotation*Quaternion.Euler(0,0,180)*Quaternion.Euler(-86,0,0);
            lt=l.Rotation*Quaternion.Euler(0,0,180)*Quaternion.Euler(-87,0,0);
            var scale=ActorScale;
            var right=joints[12].position;
            var chest=(right+joints[6].position)*.5f;
            float sense=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1,alert));
            var aim=rig.forward;
            if(e.ShoulderEnd(out var butt)){
                float travel=mounted?0:Mathf.Lerp(.55f,1,sense)*(1-tuck);
                joints[6].position+=(body.forward*.052f+body.up*.017f)*scale*travel;
                var pocket=right+scale*(body.forward*(.10f+.09f*tuck)+body.up*(-.035f+.059f*sense-.064f*tuck)
                    +body.right*(mounted?.071f:-.036f-.052f*tuck));
                rig.position+=pocket-butt;
            }else{
                var hand=chest+scale*(aim*(.516f-.205f*tuck)+body.right*(mounted?.17f:.058f)
                    +body.up*(.012f-.052f*tuck+.048f*sense));
                rig.position+=hand-r.Point;
            }
        }
    }
}
