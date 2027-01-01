using UnityEngine;
using System.Collections;

namespace ValleyCamcorder {
    internal sealed partial class ValleyMapInteractions {
        internal bool InspectRoof(out Vector3 foot,out int before){
            before=roofLoss;foot=default;
            foreach(var roof in roofSkin.Values){
                if(!roof.deck||!roof.deck.enabled||roof.gaps!=0)continue;
                var center=roof.deck.bounds.center;
                foreach(var run in roof.runs){
                    if(run.lost||!run.roll)continue;
                    var at=Vector3.Lerp(run.bounds.center,center,.17f);
                    if(roof.deck.Raycast(new Ray(at+Vector3.up*4,Vector3.down),out var h,7)){
                        foot=h.point;
                        return true;
                    }
                }
            }
            return false;
        }
        internal int LostTiles=>roofLoss;
    }
    public sealed partial class ValleyStrategicView {
        // A fixture test starts the sphere immediately upstream of
        // the measured surface. CheckPilot exercises the actual gun.
        BowlingBall ProbeRound(Airship carrier,Vector3 at,Vector3 direction,float speed,float seconds){
            var p=ValleyAirKit.Show(null,"Test course",50).transform;
            p.position=at;
            var b=new BowlingBall{parent=carrier,model=p,v=direction.normalized*speed,issuer=0};
            while(seconds>.00001f){
                float step=Mathf.Min(.0125f,seconds);
                Roll(b,step);seconds-=step;
            }
            Destroy(p.gameObject);
            return b;
        }

        IEnumerator CheckSurfaces(Airship s){
            if(!ValleyBlock.Active){
                var map=player.Facilities;
                bool ready=map.InspectRoof(out var foot,out int before);
                int roof=0;
                if(ready){
                    var b=ProbeRound(s,foot+Vector3.up*1.81f,Vector3.down,92,.06f);
                    roof=b.contacts;
                }
                VerifyAir(ready&&roof>0&&map.LostTiles>before,"roof",$"point={foot:F2} hits={roof} tiles={map.LostTiles-before}");
                bool crack=false;
                foreach(var candidate in Object.FindObjectsByType<ValleyFixture>()){
                    if(candidate.kind!="glass"||candidate.Broken)continue;
                    var part=candidate.GetComponentInChildren<Collider>();
                    if(!part||!part.enabled||part.isTrigger)continue;
                    var center=part.bounds.center;
                    var line=part.transform.forward;
                    if(part is BoxCollider box)line=part.transform.TransformDirection(
                        box.size.x<box.size.z?Vector3.right:Vector3.forward);
                    int initial=airPanes;
                    var test=ProbeRound(s,center+line*.436f,-line,91,.037f);
                    crack=candidate.Broken&&airPanes>initial&&test.contacts>=1;
                    if(crack)break;
                }
                VerifyAir(crack,"window",$"panes={airPanes}");
            }else{
                bool lot=false,glazing=false,slow=true;
                int attempts=0;
                foreach(var car in Object.FindObjectsByType<ValleyParkedCar>()){
                    if(!car||car.damage>0||!car.parts[0]||!car.parts[1])continue;
                    var windshield=car.parts[1].bounds.center;
                    var aim=car.parts[0].bounds.center;
                    int initial=airPanes;
                    ProbeRound(s,aim+Vector3.up*2.45f,Vector3.down,4.5f,.65f);
                    slow&=car.damage==0;
                    var dir=(aim-windshield).normalized;
                    var b=ProbeRound(s,windshield-dir*.81f,dir,93,.061f);
                    glazing|=airPanes>initial&&car.cracks!=0;
                    lot|=car.broken!=0&&car.damage>6&&b.contacts>1;
                    if(lot&&glazing||++attempts>=4)break;
                }
                VerifyAir(slow&&glazing&&lot,"parked",$"rest={slow} glass={glazing} chain={lot}");
            }
            yield return null;
            var hq=basesByTeam[PlayerTeam].point;
            Vector3 pad=default,cyclePad=default;
            for(int k=0;k<92;k++){
                var from=hq+Quaternion.Euler(0,k*59f,0)*Vector3.forward*(9+.48f*k)+Vector3.up*4;
                if(!Physics.Raycast(from,Vector3.down,out var bottom,9,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    ||bottom.normal.y<.96f)continue;
                if(Physics.CheckBox(bottom.point+Vector3.up*1.22f,new Vector3(2,.86f,2.9f),Quaternion.identity,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(pad==Vector3.zero){pad=bottom.point;continue;}
                if(Vector3.Distance(pad,bottom.point)<9)continue;
                cyclePad=bottom.point;break;
            }
            VerifyAir(pad!=Vector3.zero&&cyclePad!=Vector3.zero,"range",$"place={pad:F2} cycle={cyclePad:F2}");
            if(pad==Vector3.zero||cyclePad==Vector3.zero)yield break;
            var kit=new HouseKit();kit.Preset(3);
            var target=ValleyHouseArmor.Spawn(player,pad,Vector3.forward,kit,null,false,true);
            Physics.SyncTransforms();
            float start=target.Hull;
            int count=0;
            var axis=target.transform.TransformPoint(0,.565f,0);
            for(int i=0;i<3&&target&&target.Hull>0;i++){
                var kick=ProbeRound(s,axis+Vector3.right*2.3f,Vector3.left,95,.11f);
                count+=kick.contacts;
                Debug.Log($"AIR CHASSIS n={i} hp={target.Hull:F2} contacts={kick.contacts} ricochet={kick.bounces} edge={target.DentDepth:F4}");
            }
            VerifyAir(start==100&&target.Hull<=0&&count>=2,"vehicle",$"hp={target.Hull:F2} contacts={count}");
            yield return new WaitForSeconds(.39f);
            var cycle=Instantiate(ValleyBicycle.Template,cyclePad+Vector3.up*.051f,Quaternion.identity);
            cycle.gameObject.SetActive(true);cycle.KeepFinish();player.fleet.Add(cycle);
            for(int i=0;i<14;i++)yield return null;
            Physics.SyncTransforms();
            bool beforeBike=cycle.CanRide;
            var frame=cycle.Part("frame");
            var p=cycle.FrameCentre;
            var shot=ProbeRound(s,p+Vector3.right*1.32f,Vector3.left,87,.073f);
            VerifyAir(beforeBike&&frame.Broken&&!cycle.CanRide&&shot.contacts>0,"bike",
                $"ride={beforeBike}->{cycle.CanRide} broken={frame.Broken} hits={shot.contacts}");
            yield return null;
        }
        IEnumerator CheckLimits(Airship s){
            yield return new WaitForSeconds(.32f);
            float low=ValleyAirRim.Altitude(new Vector3(s.At.x,-99,s.At.z),AirCeiling,0,s.root);
            float depth=s.At.y-low;
            VerifyAir(depth>=29&&depth<200&&Mathf.Abs(depth-s.altitude)<1.5f,"terrain",
                $"below={low:F2} floor={depth:F2} radar={s.altitude:F2}");
            bool edge=false;
            for(int i=0;i<120;i++){
                var cell=layout.Pixel(AirCentre);
                float half=(layout.southEast.x-layout.northWest.x)*.5f;
                var place=layout.World(cell+new Vector2((half+(21+i%5*24)/layout.metresPerPixel)*(i%2==0?-1:1),i*2.07f-119));
                var hits=Physics.RaycastAll(new Vector3(place.x,AirCeiling+15,place.z),Vector3.down,AirCeiling+110,Physics.IgnoreRaycastLayer);
                foreach(var hit in hits){
                    if(!hit.collider.TryGetComponent<ValleyAirRim>(out var limits))continue;
                    if(hit.point.y>=AirCeiling-39||hit.point.y< -14)continue;
                    var proposal=hit.point+Vector3.up*4.95f;
                    if(s.ClearTestPose(proposal,s.Level))continue;
                    Debug.Log($"AIR RIM {limits.name} p={hit.point:F2} inside={layout.Contains(hit.point)}");
                    edge=!layout.Contains(hit.point);break;
                }
                if(edge)break;
            }
            VerifyAir(edge,"outside terrain");
        }
    }
}
