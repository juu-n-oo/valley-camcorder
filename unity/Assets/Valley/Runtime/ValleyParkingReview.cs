using System.Collections;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyTape {
        bool parkingReady;
        IEnumerator ReviewParking(ValleyQuarter estate,string folder)
        {
            parkingReady=false;
            var lot=estate.parking;
            var pool=lot.items;
            var eof=new WaitForEndOfFrame();
            var weather=player.GetComponent<ValleyWeather>();
            if(weather)weather.SetSky(ValleyWeather.Sky.Fair);
            void Capture(string name)=>SaveIndexFrame(folder,"Lot-"+name,null);
            int contacts=0,failed=0,basement=0,panes=0;
            float worst=0;
            string id="";
            var mask=player.interactionMask;
            var ground=new RaycastHit[16];
            int[] types=new int[lot.kit.Length/7];
            Physics.SyncTransforms();
            foreach(var car in pool){
                var t=car.spec.tyres;
                ++types[car.site.model];
                if(car.site.lower)basement++;
                for(int k=0;k<4;k++){
                    var low=car.transform.TransformPoint(new Vector3(k%2==0?-t[3]:t[3],0,t[k/2]));
                    int n=Physics.RaycastNonAlloc(low+Vector3.up*.298f,Vector3.down,ground,.613f,mask,QueryTriggerInteraction.Ignore);
                    float diff=1e5f;
                    for(int m=0;m<n;m++){
                        if(ground[m].transform.IsChildOf(car.transform)||ground[m].normal.y<.71f)continue;
                        diff=Mathf.Min(diff,Mathf.Abs(ground[m].point.y-low.y));
                    }
                    if(diff>.016f)failed++;
                    else contacts++;
                    if(worst<diff){worst=diff;id=car.name+" wheel "+k;}
                }
            }
            Debug.Log($"LOT FEET good={contacts} off={failed} worstMM={worst*1000:F2} at={id} floor={basement} types={string.Join(",",types)}");
            bool ok=pool.Length>100&&contacts==pool.Length*4&&basement>8;
            // Keep class 7 as the underground control for cross-version contact sheets.
            int trials=types.Length+1;
            for(int type=0;type<trials;type++){
                int model=type>7?type-1:type;
                bool shuttle=model==7&&type!=7;
                ValleyParkedCar sample=null;
                Vector3 pose=default;
                float best=-1;
                foreach(var car in pool){
                    if(type==7?!car.site.lower:car.site.lower||car.site.model!=model)continue;
                    if(best>3)break;
                    var target=car.transform.position+Vector3.up*.86f;
                    for(int n=0;n<12;n++){
                        var look=Quaternion.Euler(0,n*30-15,0)*car.transform.forward;
                        var p=car.transform.position+look*(type==7?4.15f:shuttle?7.54f:5.145f);
                        if(!GroundStop(p,out var h,out var dist)||dist>.69f)continue;
                        int seen=0;
                        foreach(int side in new[]{0,1,2,3,4}){
                            if(Physics.Linecast(h+Vector3.up*1.138f,car.parts[side].bounds.center,out var hit,
                                 mask,QueryTriggerInteraction.Ignore)&&hit.transform.IsChildOf(car.transform))seen++;
                        }
                        float score=seen*.55f+Mathf.Abs(Vector3.Dot(look,car.transform.right))*.94f+
                            Vector3.Dot(look,car.transform.forward)*.627f;
                        if(seen<2||score<best)continue;
                        sample=car;pose=h;best=score;
                    }
                }
                if(!sample){Debug.LogError("LOT MISS "+type);ok=false;continue;}
                var center=sample.transform.position+Vector3.up*(shuttle?1.26f:.792f);
                void Move(Vector3 at,Vector3 target){
                    var q=Quaternion.LookRotation(target-at-Vector3.up*1.136f).eulerAngles;
                    player.Warp(at,q.y,Mathf.DeltaAngle(0,q.x));
                }
                Move(pose,center);
                yield return null;yield return null;yield return null;yield return eof;
                Capture("Entry-"+type);
                var screen=player.view.WorldToViewportPoint(center);
                bool valid=screen.z>0&&Mathf.Abs(screen.x-.5f)<.18f&&Mathf.Abs(screen.y-.5f)<.25f;
                var tr=sample.transform;var map=player.Facilities;
                for(int j=0;j<2;j++){
                    Vector3 at=tr.position+(j==1?-1:1)*tr.forward*(shuttle?6.71f:3.81f);
                    if(!GroundStop(at,out var feet,out var delta)||delta>.63f)continue;
                    Move(feet,center);yield return null;yield return null;yield return eof;
                    Capture("Nose-"+type+"-"+j);
                }
                // Select the windscreen, shoot at its actual sloped surface,
                // verify both the visible glass and its collider independently.
                var pane=sample.parts[1];
                var ray=new Ray(pane.bounds.center-pane.transform.forward*1.2f,pane.transform.forward);
                if(!pane.Raycast(ray,out var contact,2.33f)){ok=false;Debug.LogError("LOT RAY "+type);continue;}
                var eye=tr.position+tr.forward*(shuttle?5.03f:3.24f);
                if(GroundStop(eye,out var end,out var shift)&&shift<.68f)Move(end,pane.bounds.center);
                else Move(pose,pane.bounds.center);
                yield return null;yield return null;
                valid&=map.ChipFitting(contact,ray.direction,.264f);
                valid&=pane.enabled&&(sample.cracks&2)!=0&&(sample.broken&2)==0;
                yield return null;yield return eof;Capture("Star-"+type);
                map.ChipFitting(contact,ray.direction,.264f);
                valid&=pane.enabled&&(sample.broken&2)==0;
                yield return null;yield return eof;Capture("Hole-"+type);
                for(int i=0;i<2;i++)map.ChipFitting(contact,ray.direction,.264f);
                bool open=!pane.enabled&&(sample.broken&2)!=0&&!pane.Raycast(ray,out _,2.33f);
                valid&=open;
                if(open)panes++;
                yield return null;yield return eof;Capture("Clear-"+type);
                for(int k=0;k<=14;k++){
                    if(k is 1 or 2 or 3 or 4)continue;
                    var zone=sample.parts[k];
                    var source=zone.bounds.center+(k==0?tr.forward*(shuttle?4.435f:3f):tr.right*.72f*(k%2==0?1:-1));
                    var path=new Ray(source,(zone.bounds.center-source).normalized);
                    if(!zone.Raycast(path,out var h,7)){valid=false;Debug.LogWarning($"LOT zone miss {type} {k}");continue;}
                    for(int j=0;j<3&&zone.enabled;j++)map.ChipFitting(h,path.direction,.31f);
                }
                valid&=(sample.broken&32736)==32736&&sample.parts[0].enabled&&sample.smoked;
                Move(pose,center);
                yield return new WaitForSecondsRealtime(.34f);yield return eof;
                Capture("Hit-"+type);
                Debug.Log($"LOT CLASS {sample.name} type={type} screen={screen:F2} smoke={sample.smoked} mask={sample.broken} pass={valid}");
                ok&=valid;
            }
            parkingReady=ok&&panes==trials;
            Debug.Log($"LOT TEST all={pool.Length} deck={basement} open={panes} pass={parkingReady}");
        }
    }
}
