using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // Opt-in destructive check on the installed map. Do not create
        // proxy panes, remove obstacles or share the pulse's occlusion test.
        internal bool FacilityProofOK {get;private set;}
        const float proofRadius=5.6f,proofDamage=55;
        struct ProofPanel
        {
            internal BoxCollider box;
            internal Vector3 normal,sight,u,v,centre;
            internal float half;
            internal Vector3 Sample(int i,int j)=>centre+u*i+v*j;
        }
        static ProofPanel ReadPanel(BoxCollider box){
            var tr=box.transform;
            var x=tr.TransformVector(Vector3.right*box.size.x);
            var y=tr.TransformVector(Vector3.up*box.size.y);
            var z=tr.TransformVector(Vector3.forward*box.size.z);
            if(x.sqrMagnitude<z.sqrMagnitude)(x,z)=(z,x);
            if(y.sqrMagnitude<z.sqrMagnitude)(y,z)=(z,y);
            return new ProofPanel{box=box,normal=z.normalized,u=x*.26f,v=y*.26f,
                centre=tr.TransformPoint(box.center),half=z.magnitude*.5f+.035f};
        }
        int GlassSections(ProofPanel panel,bool empty){
            int count=0;
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
                bool occupied=Physics.Raycast(panel.Sample(i,j)-panel.normal*panel.half,panel.normal,
                    out var hit,panel.half*2,player.interactionMask,QueryTriggerInteraction.Ignore);
                if(empty?!occupied:occupied&&hit.collider==panel.box)count++;
            }
            return count;
        }
        IEnumerable<BoxCollider> TestWindows(){
            if(ValleyQuarter.Live){
                foreach(var part in ValleyQuarter.Site.fittings)
                    if(part&&part.bank=="glass"&&!part.PaneFrame&&part.Load<=0&&part.solids.Count>0)
                        yield return part.solids[0];
            }else{
                foreach(var pane in buildingPanes){
                    if(!pane||pane.Broken||!pane.gameObject.activeInHierarchy)continue;
                    foreach(var box in pane.GetComponentsInChildren<BoxCollider>())
                        if(box.GetComponentInParent<ValleyFixture>()==pane)yield return box;
                }
            }
        }
        bool FreeOrigin(Vector3 p)=>Vector3.Distance(p,player.transform.position)>proofRadius+5&&
            !player.world.Map.RiverAbove(p)&&!Physics.CheckSphere(p,.09f,player.interactionMask,QueryTriggerInteraction.Ignore);
        bool HardCover(Vector3 source,Vector3 point,Collider pane,out Collider barrier){
            barrier=null;
            var d=point-source;
            if(d.sqrMagnitude<.25f||!Physics.Raycast(source,d.normalized,out var hit,d.magnitude-.03f,
               player.interactionMask,QueryTriggerInteraction.Ignore))return false;
            var c=hit.collider;
            if(c==pane||c.attachedRigidbody||c.GetComponentInParent<ValleyCharacterDemo>()||
               c.TryGetComponent<ValleyYardContact>(out _)||c.TryGetComponent<ValleyLotPiece>(out _))return false;
            var f=c.GetComponentInParent<ValleyFixture>();
            if(f&&f.kind is not ("wallPanel" or "door" or "woodFloor"))return false;
            var b=c.bounds.size;
            if(Mathf.Min(b.x,b.y,b.z)<.058f||Mathf.Max(b.x,b.y,b.z)<.8f)return false;
            barrier=c;return true;
        }
        bool PickBlastWindow(bool covered,out ProofPanel panel,out Vector3 shot,out string screen){
            panel=default;shot=default;screen="-";
            foreach(var box in TestWindows()){
                if(!box||!box.enabled||box.isTrigger||!box.gameObject.activeInHierarchy)continue;
                var test=ReadPanel(box);
                if(test.half>.12f||test.normal.sqrMagnitude<.9f||GlassSections(test,false)!=9)continue;
                for(int side=1;side>=-1;side-=2){
                    var n=test.normal*side;
                    int count=covered?4:1;
                    for(int j=0;j<count;j++){
                        // The exposed pane sits beyond the normal rocket
                        // damage sphere. The screened one is much closer.
                        Vector3 axis=j<2?Vector3.up:Vector3.Cross(Vector3.up,n).normalized;
                        float offset=(j%2==0?1:-1)*2.65f;
                        var p=test.centre+n*(covered?.78f:proofRadius+.17f)+(covered?axis*offset:Vector3.zero);
                        if(!FreeOrigin(p))continue;
                        if(covered){
                            if(!HardCover(p,test.centre,box,out var wall)||!HardCover(p,box.ClosestPoint(p),box,out _))continue;
                            screen=wall.name;
                        }else if(!Physics.Raycast(p,-n,out var sight,proofRadius+.4f,
                            player.interactionMask,QueryTriggerInteraction.Ignore)||sight.collider!=box||
                            Vector3.Distance(p,box.ClosestPoint(p))<=proofRadius)continue;
                        // The camera and explosion may be on either side.
                        // Keep the same ordered nine rays before and after.
                        panel=test;panel.sight=n;shot=p;return true;
                    }
                }
            }
            return false;
        }
        bool IsolatedFitting(BoxCollider c,out Vector3 source){
            source=default;
            if(!c||!c.enabled||!c.gameObject.activeInHierarchy||c.isTrigger)return false;
            source=c.bounds.center+Vector3.up*(c.bounds.extents.y+.95f);
            return FreeOrigin(source)&&Physics.Raycast(source,Vector3.down,out var hit,1.45f,
                player.interactionMask,QueryTriggerInteraction.Ignore)&&hit.collider==c;
        }
        bool PickBlastFitting(out BoxCollider c,out Vector3 p){
            c=null;p=default;
            if(ValleyQuarter.Live){
                foreach(var part in ValleyQuarter.Site.fittings){
                    if(!part||part.Load>0||part.kind is not ("Bench" or "Planter" or "Bin" or "Picnic"))continue;
                    foreach(var box in part.solids)if(IsolatedFitting(box,out p)){c=box;return true;}
                }
            }else{
                foreach(var bay in bays)if(bay&&!bay.Free&&!bay.owner&&IsolatedFitting(bay.body,out p)){
                    c=bay.body;return true;
                }
            }
            return false;
        }
        internal IEnumerator ReviewFacilityPressure(Action<string> save){
            FacilityProofOK=false;
            var view=player.view;
            bool enabledBefore=player.enabled;
            var pose=new Pose(view.transform.position,view.transform.rotation);
            float fov=view.fieldOfView;
            int hp=player.Health;
            int passed=0;
            var frame=new WaitForEndOfFrame();
            try{
                player.enabled=false;
                Physics.SyncTransforms();
                for(int i=0;i<3;i++){
                    bool covered=i==0,fitting=i==2;
                    ProofPanel panel=default;
                    string screen="-",label=covered?"Shield":fitting?"Fitting":"Glass";
                    BoxCollider box=null;
                    Vector3 source;
                    bool found=fitting?PickBlastFitting(out box,out source):
                        PickBlastWindow(covered,out panel,out source,out screen);
                    if(!found){Debug.LogError("MATCH BLAST no live candidate "+label);continue;}
                    if(!fitting)box=panel.box;
                    var name=box.name;
                    var target=box.bounds.center;
                    float distance=Vector3.Distance(source,box.ClosestPoint(source));
                    var eye=fitting?source+Vector3.forward*2.5f:target+panel.sight*1.55f;
                    var facing=Quaternion.LookRotation(target-eye);
                    view.transform.SetPositionAndRotation(eye,facing);
                    view.fieldOfView=62;
                    yield return frame;save?.Invoke("03-"+label+"-Before");
                    Physics.SyncTransforms();
                    int initial=fitting?0:GlassSections(panel,false);
                    if(!fitting&&Physics.Raycast(target-panel.sight*panel.half,panel.sight,
                        out var near,panel.half*2,player.interactionMask,QueryTriggerInteraction.Ignore)){
                        var seen=near.collider;
                        var owner=box.GetComponentInParent<ValleyFixture>();
                        bool same=seen==box||owner&&seen.GetComponentInParent<ValleyFixture>()==owner;
                        Debug.Log($"MATCH PANEL {label} prior={initial} oriented={Vector3.Dot(panel.normal,panel.sight):F0} near={seen.GetType().Name} samePane={same}");
                    }
                    int before=paneBursts;
                    FlagCaseBlast(source,proofRadius,proofDamage,9);
                    var pulse=lastPressure;
                    yield return frame;
                    int ticks=0;
                    while(blastDebris.Count>0&&ticks<360){ticks++;yield return null;}
                    Physics.SyncTransforms();
                    int tests=fitting?0:GlassSections(panel,!covered);
                    bool intact=box&&box.enabled&&box.gameObject.activeInHierarchy;
                    int bursts=paneBursts-before;
                    bool success=!fitting?initial==9&&tests==9&&(covered?intact&&pulse.blocked>0:
                        !intact&&pulse.glass>0&&bursts>0&&PaneVaried&&distance>proofRadius):
                        !intact&&(ValleyQuarter.Live?pulse.street:pulse.interior)>0;
                    success&=player.Health==hp&&blastDebris.Count==0;
                    if(success)passed++;
                    Debug.Log($"MATCH BLAST {label} pass={success} target={name} cover={screen} at={source:F2} centre={target:F2} radius={proofRadius:F1} dist={distance:F2} rays={pulse.rays} blocked={pulse.blocked} glazing={pulse.glass} yard={pulse.street} fixtures={pulse.interior} shards={bursts} intact={intact} prior={initial} verified={tests} drain={ticks} hp={player.Health}");
                    if(!fitting&&!covered&&bursts>0){
                        view.transform.SetPositionAndRotation(eye,facing);
                        yield return frame;save?.Invoke("03-Glass-Shards");
                    }
                    yield return new WaitForSeconds(.85f);
                    view.transform.SetPositionAndRotation(eye,facing);
                    yield return frame;save?.Invoke("03-"+label+"-After");
                }
            }finally{
                player.enabled=enabledBefore;
                view.transform.SetPositionAndRotation(pose.position,pose.rotation);view.fieldOfView=fov;
            }
            FacilityProofOK=passed==3;
            if(BattleRules.Has("--blast-tree-review"))yield return ReviewTreePressure(save);
            Debug.Log($"MATCH BLAST SUMMARY pass={FacilityProofOK} upper={ValleyQuarter.Live} cases={passed}/3");
        }
    }
}
