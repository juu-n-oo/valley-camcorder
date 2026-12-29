using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        bool yardDamageReady;
        bool StreetPose(ValleyYardItem item,out Vector3 foot,out Quaternion pose,out BoxCollider hit)
        {
            foot=default;pose=Quaternion.identity;hit=null;
            var model=item.GetComponent<MeshRenderer>();
            var shape=model.bounds;
            float lens=Mathf.Clamp(player.view.transform.position.y-player.transform.position.y,.67f,1.34f);
            float radial=Mathf.Clamp(shape.extents.magnitude*1.74f,1.24f,8f);
            for(int i=0;i<48;i++){
                var facing=Quaternion.Euler(0,(i%2==0?1:-1)*(i/2%12)*15-6,0)*item.transform.forward;
                var pos=shape.center+facing*(radial*(i>=24?.82f:1));
                pos.y=shape.min.y;
                if(!GroundStop(pos,out var floor,out var shift)||shift>1.09f)continue;
                var eye=floor+Vector3.up*lens;
                foreach(var body in item.solids){
                    var d=body.bounds.center-eye;
                    if(d.sqrMagnitude<.21f)continue;
                    bool clear=true;
                    foreach(var h in Physics.RaycastAll(eye,d.normalized,d.magnitude,player.interactionMask,QueryTriggerInteraction.Ignore))
                        if(!h.transform.IsChildOf(player.transform)&&(!h.collider.TryGetComponent<ValleyYardContact>(out var touch)||touch.item!=item)){
                            clear=false;break;
                        }
                    if(!clear)continue;
                    hit=body;foot=floor;pose=Quaternion.LookRotation(Vector3.Lerp(shape.center,body.bounds.center,.18f)-eye);return true;
                }
            }
            return false;
        }
        IEnumerator ReviewYardDamage(ValleyQuarter lot,string folder)
        {
            int good=0,reopened=0,checkedVolumes=0,loose=0;
            yardDamageReady=false;
            bool all=true;
            var types=new HashSet<string>();
            var tried=new HashSet<string>();
            var snap=new WaitForEndOfFrame();
            foreach(var item in lot.fittings){
                string key=item.kind=="Pane"?"Pane":item.kind+"-"+item.GetComponent<MeshFilter>().sharedMesh.name.Replace("ValleyMesh-","").Replace("-0","");
                types.Add(key);
                if(player.Health<=0||player.StrategicView.Active||!player.view.enabled){
                    Debug.LogError($"STRIKE interrupted by redeployment before {key}. Isolate with --mode Sandbox --match-npcs 0.");
                    yield break;
                }
                foreach(var volume in item.solids){
                    ++checkedVolumes;
                    if(!volume.enabled||!volume.TryGetComponent<ValleyYardContact>(out var link)||link.item!=item)all=false;
                }
                if(tried.Contains(key)||!StreetPose(item,out var step,out var sight,out var solid))continue;
                var rot=sight.eulerAngles;
                player.Warp(step,rot.y,Mathf.DeltaAngle(0,rot.x));
                yield return null;yield return null;yield return null;yield return snap;
                var eye=player.view.transform.position;
                var aim=(solid.bounds.center-eye).normalized;
                var model=item.GetComponent<MeshRenderer>();
                if(!model.isVisible||!solid.Raycast(new Ray(eye,aim),out var h,18))continue;
                tried.Add(key);
                var before=item.solids[0].bounds;
                foreach(var bound in item.solids)before.Encapsulate(bound.bounds);
                void SaveDamage(string suffix)=>SaveIndexFrame(folder,"Strike-"+key+"-"+suffix,null);
                bool WasClosed()=>!player.StrategicView.ProbeGap(before,out _,out _);
                bool pass=WasClosed()&&model.enabled;
                SaveDamage("0whole");
                var effects=player.Facilities;
                pass&=effects.ChipFitting(h,aim,item.toughness*.21f);
                pass&=item.state==ValleyYardItem.Condition.Scratched;
                yield return null;
                effects.BreachImpact(solid,h.point,aim,item.toughness*.19f);
                pass&=item.state==ValleyYardItem.Condition.Damaged;
                yield return null;
                effects.BreachImpact(solid,h.point,aim,item.toughness*.275f);
                pass&=item.state==ValleyYardItem.Condition.Heavy&&model.HasPropertyBlock()&&solid.enabled;
                yield return new WaitForSeconds(.21f);yield return snap;SaveDamage("1hit");
                int revision=lot.AccessRevision;
                bool glass=item.bank=="glass";
                effects.BreachImpact(solid,h.point,aim,item.toughness*2,glass?0:1.2f,!glass&&tried.Count%2==0);
                foreach(var limit in item.solids)pass&=!limit.enabled;
                int shards=lot.movingPieces;
                loose+=shards;
                pass&=!model.enabled&&item.Load==item.toughness&&
                    (glass?revision==lot.AccessRevision&&item.state==ValleyYardItem.Condition.Removed:
                    lot.AccessRevision==revision+1&&shards>=2&&lot.Openings.Count>0&&lot.Openings[^1].Equals(before));
                yield return new WaitForSeconds(.12f);yield return snap;SaveDamage("2pieces");
                bool opened=player.StrategicView.ProbeGap(before,out var from,out var exit);
                if(opened)reopened++;
                yield return new WaitForSeconds(.58f);yield return snap;SaveDamage("3down");
                lot.RestoreCourt();
                yield return null;
                foreach(var limit in item.solids)pass&=limit.enabled;
                pass&=model.enabled&&!model.HasPropertyBlock()&&item.Load==0&&lot.movingPieces==0&&WasClosed()&&lot.Openings.Count==0;
                Debug.Log($"STRIKE {key} material={item.bank} volumes={item.solids.Count} pieces={shards} path={opened} start={from:F2} next={exit:F2} restored={pass}");
                if(pass)good++;
                all&=pass;
            }
            int count=types.Count;types.ExceptWith(tried);
            yardDamageReady=all&&count>=20&&good==count&&reopened>0&&tried.Contains("Pane");
            Debug.Log($"STRIKE assemblies={lot.fittings.Count} volumes={checkedVolumes} contacts={good}/{count} loose={loose} path={reopened} missed={string.Join(",",types)} pass={yardDamageReady}");
        }
    }
}
