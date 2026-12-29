using System.Collections;
using UnityEngine;
namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        IEnumerator ShoreProfile(string folder)
        {
            var map=player.world.Map;
            var rocks=map.riffles.outcrops;
            int hits=0,upper=0,lower=0,main=0;
            bool Below(Vector3 high,out RaycastHit hit)=>Physics.Raycast(high,Vector3.down,out hit,6,
                 player.interactionMask,QueryTriggerInteraction.Ignore);
            int[] snaps=new int[3];
            player.rideTest=true;
            var wait=new WaitForEndOfFrame();
            foreach(var stone in rocks){
                var center=stone.foot;
                if(!Below(center+Vector3.up*2.4f,out var h) ||
                    h.collider.name!="Granite cover"||h.point.y-center.y<stone.height*.46f){
                    Debug.Log($"COBBLE gap {center:F2} object={h.collider?.name} rise={h.point.y-center.y:F3} target={stone.height:F3}");
                    continue;
                }
                hits++;
                if(stone.reach==0)main++;else if(stone.reach==1)lower++;else upper++;
                if(snaps[stone.reach]>=2||Vector3.Dot(stone.inland,Vector3.right)*((snaps[stone.reach]&1)==0?-1f:1f)<0)continue;
                var aside=Vector3.Cross(stone.inland,Vector3.up);
                var at=center+stone.inland*1.48f+aside*2.44f;
                if(!Below(at+Vector3.up*2.4f,out var step)||step.normal.y<.68f||step.point.y<map.WaterLevel(at)-.20f)continue;
                var look=Quaternion.LookRotation(center+Vector3.up*.43f-step.point-Vector3.up*.95f);
                player.Warp(step.point,look.eulerAngles.y,Mathf.DeltaAngle(0,look.eulerAngles.x));
                yield return null;yield return null;yield return wait;
                SaveIndexFrame(folder,$"Margin-{stone.reach}-{snaps[stone.reach]++}",null);
            }
            int washed=0,valid=0,vertical=0;
            float maxDry=0;
            foreach(var b in map.river){
                if(b.z< -308||b.z>170||Mathf.Abs(b.z+126)<16)continue;
                for(int side=0;side<2;side++){
                    Vector3 dry=new(side==0?b.left:b.right,0,-b.z),inward=side==0?Vector3.right:Vector3.left;
                    if(!map.Walkable(dry))continue;
                    dry.y=map.WaterLevel(dry);
                    bool entered=false;
                    float worst=0,last=0;
                    for(int n=-9;n<=32;n++){
                        var p=dry+inward*(n*.14f);p.y=map.WaterLevel(p);
                        if(!Below(p+Vector3.up*1.72f,out var g)||g.normal.y<.76f||g.collider.name=="Granite cover")break;
                        float depth=p.y-g.point.y;
                        if(n> -9)worst=Mathf.Max(worst,Mathf.Abs(last-depth));
                        last=depth;
                        bool wet=map.RiverAbove(p-Vector3.up*.002f);
                        if(wet&&!entered){
                            entered=true;
                            maxDry=Mathf.Max(maxDry,depth);
                            if(depth>.16f){
                                vertical++;
                                if(vertical<9)Debug.Log($"SWASH cut at={p:F2} dry={depth:F3} under={g.collider.name}");
                            }
                        }
                        if(!entered||depth<.23f)continue;
                        valid++;
                        if(washed>=4||worst>.155f||washed>0&&side!=washed%2||!Below(dry-inward*.41f+Vector3.up*1.52f,out var start)||start.normal.y<.73f)break;
                        if(washed>0 && b.z < -280+washed*106)break;
                        var yaw=90*(1-2*side);
                        for(int i=0;i<4;i++){
                            float u=i/3f;
                            var landing=Vector3.Lerp(start.point,g.point,u);
                            if(!Below(landing+Vector3.up*.62f,out var h))break;
                            player.Warp(h.point,yaw+23,43);
                            yield return null;yield return null;yield return wait;
                            SaveIndexFrame(folder,$"Shoal-{washed}-{i}",null);
                        }
                        washed++;
                        break;
                    }
                }
            }
            bool ok=hits>=36&&hits>=rocks.Count*.93f&&main>16&&lower>3&&upper>3&&valid>8&&washed>=2&&vertical==0;
            Debug.Log($"SWASH contacts={hits}/{rocks.Count} main={main} lower={lower} upper={upper} waterlines={valid} walks={washed} drop={maxDry:F3} cuts={vertical} pass={ok}");
            Application.Quit(ok?0:1);
        }
    }
}
