using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // Measure the four live systems immediately after the last hit.
        // A subsequent simulation step can legitimately retire a sliver.
        internal bool TransitStreamCheck(string label,int expected)
        {
            bool ok=true,reset=expected==0;
            int total=0;
            var sizes=new string[4];
            for(int k=0;k<paneStreams.Length;k++){
                var ps=paneStreams[k];
                if(!ps){ok=false;continue;}
                int count=ps.particleCount,limit=ps.main.maxParticles;
                total+=count;sizes[k]=$"{count}/{limit}";
                ok&=count<limit&&(reset?count==0:count>0);
            }
            ok&=total==expected&&(reset?panePhysicsBursts==0:
                panePhysicsBursts==2&&total>=6*6&&total<=6*19&&PaneVaried);
            Debug.Log($"TRANSIT-LAYERS {label} near={panePhysicsBursts} counts={string.Join(",",sizes)} total={total}/{expected} pass={ok}");
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        bool transitReady;
        struct ShelterRay
        {
            internal ValleyYardItem sheet;
            internal Vector3 point,heading;
            internal bool side;
            internal ShadowCastingMode shadow;
            internal bool Closed(int mask,out RaycastHit hit)=>
                Physics.Raycast(point-heading*.43f,heading,out hit,.50f,mask,QueryTriggerInteraction.Ignore)&&
                hit.collider==sheet.solids[0];
            internal bool Open(int mask)=>!Physics.Raycast(point-heading*.43f,heading,.73f,mask,QueryTriggerInteraction.Ignore);
            internal bool State(bool intact,int mask)
            {
                if(!sheet||sheet.solids.Count!=1||!sheet.Shell||!sheet.solids[0]||
                    sheet.Shell.enabled!=intact||sheet.solids[0].enabled!=intact)return false;
                if(intact)return sheet.Load==0&&sheet.state==ValleyYardItem.Condition.Intact&&
                    sheet.Shell.shadowCastingMode==shadow&&sheet.DamageReset()&&Closed(mask,out _);
                return sheet.state==ValleyYardItem.Condition.Removed&&sheet.Load==sheet.toughness&&
                    sheet.Shell.shadowCastingMode==ShadowCastingMode.Off&&Open(mask);
            }
        }

        // Identify each aperture by placement. A source mesh may be reused
        // 18 times, so neither the mesh id nor exporter order identifies it.
        bool ShelterAperture(ValleyYardItem frame,ValleyYardItem pane,int mask,out int slot,out ShelterRay path)
        {
            slot=-1;path=default;
            if(!pane||pane.PaneFrame!=frame||pane.kind!="Pane"||pane.bank!="glass"||pane.solids.Count!=1||
                !pane.Shell||!pane.solids[0].TryGetComponent<ValleyYardContact>(out var link)||link.item!=pane)return false;
            var root=frame.transform;
            var local=root.InverseTransformPoint(pane.transform.position);
            bool side=Mathf.Abs(local.x)>2.4f;
            slot=side?(local.x>0?5:4):Mathf.RoundToInt((local.x+2.01f)/1.34f);
            if(slot<0||slot>5||(!side&&slot>=4))return false;
            var expected=side?new Vector3(slot==4?-2.68f:2.68f,1.201f,-.051f):
                new Vector3(-2.01f+slot*1.34f,1.222f,-.664f);
            if((local-expected).sqrMagnitude>.036f*.036f)return false;
            var heading=side?root.right*(slot==4?1:-1):root.forward;
            if(Mathf.Abs(Vector3.Dot(pane.transform.forward,heading))<.998f)return false;
            path=new ShelterRay{sheet=pane,heading=heading,side=side,shadow=pane.Shell.shadowCastingMode};
            // Keep below the hanging timetable at the end, and above
            // the horizontal rails in the two central back lights.
            float[] levels=side?new[]{.81f,.77f,.87f}:
                slot==1||slot==2?new[]{1.55f,1.82f,1.38f}:
                new[]{.81f,.72f,.61f,.50f};
            foreach(float y in levels)foreach(float offset in new[]{0f,-.135f,.135f,-.31f,.31f}){
                var sample=local;
                sample.y=y;
                if(side)sample.z=-.08f+offset;
                else sample.x+=offset;
                path.point=root.TransformPoint(sample);
                var p=pane.transform.InverseTransformPoint(path.point);
                if(Mathf.Abs(p.x)>.47f||Mathf.Abs(p.y)>.47f)continue;
                if(path.Closed(mask,out _)&&!Physics.CheckCapsule(path.point+heading*.032f,
                    path.point+heading*.302f,.009f,mask,QueryTriggerInteraction.Ignore))return true;
            }
            return false;
        }

        // Collision probes alone cannot detect a sheet which was also
        // left in the metal draw batch. Reuse the facade triangle check
        // with the frame's local Z, or local X for the end timetables.
        static bool ShelterMesh(ValleyYardItem frame,ShelterRay[] rays)
        {
            var mesh=frame.GetComponent<MeshFilter>().sharedMesh;
            if(!mesh||!mesh.isReadable){
                Debug.LogError($"TRANSIT unreadable assembly {frame.key}");return false;
            }
            var v=mesh.vertices;
            var ix=mesh.triangles;
            int openings=0,boards=0;
            foreach(var line in rays){
                var sample=frame.transform.InverseTransformPoint(line.point);
                if(ThroughFront(v,ix,sample,line.side)==0)openings++;
                if(!line.side)continue;
                sample.y=1.61f;sample.z=-.08f;
                if(ThroughFront(v,ix,sample,true)>0)boards++;
            }
            bool ok=frame.Shell.enabled&&!frame.Shell.forceRenderingOff&&openings==6&&boards==2;
            Debug.Log($"TRANSIT-SKIN {frame.key} apertures={openings}/6 timetables={boards}/2 pass={ok}");
            return ok;
        }

        bool ShelterView(ValleyYardItem frame,ShelterRay path,int mask)
        {
            var across=Vector3.Cross(Vector3.up,path.heading);
            float height=Mathf.Clamp(player.view.transform.position.y-player.transform.position.y,.72f,1.35f);
            // The north-facing end panes adjoin the edge of the map.
            // Look along the pavement from inside the playable perimeter.
            float[] offsets=path.side?new[]{1.11f,1.76f,.92f,0f,-.92f}:new[]{0f,.44f,-.44f,.92f,-.92f};
            foreach(float range in new[]{2.84f,2.13f,3.6f,1.62f,4.1f})
            foreach(float x in offsets){
                var p=path.point-path.heading*range+across*x;
                p.y=frame.transform.position.y;
                if(!GroundStop(p,out var floor,out float delta)||delta>.59f||!player.world.Map.Walkable(floor))continue;
                var eye=floor+Vector3.up*height;
                var d=path.point-eye;
                if(!Physics.Raycast(eye,d,out var hit,d.magnitude+.06f,mask,QueryTriggerInteraction.Ignore)||
                    hit.collider!=path.sheet.solids[0])continue;
                var aim=Quaternion.LookRotation(d).eulerAngles;
                player.Warp(floor,aim.y,Mathf.DeltaAngle(0,aim.x));
                return true;
            }
            return false;
        }

        static bool ShelterSupport(ValleyYardItem frame,int mask,out RaycastHit contact,out Vector3 push)
        {
            contact=default;push=default;
            var t=frame.transform;
            var headings=new[]{t.forward,-t.forward,t.right,-t.right,Vector3.down};
            foreach(var bar in frame.solids)foreach(var d in headings){
                var b=bar.bounds;
                float depth=Mathf.Abs(d.x)*b.extents.x+Mathf.Abs(d.y)*b.extents.y+Mathf.Abs(d.z)*b.extents.z;
                if(depth>.36f)continue;
                var origin=b.center-d*(depth+.31f);
                if(!Physics.Raycast(origin,d,out var hit,depth+.33f,mask,QueryTriggerInteraction.Ignore)||
                   hit.collider!=bar)continue;
                contact=hit;push=d;return true;
            }
            return false;
        }

        IEnumerator ReviewTransit(ValleyQuarter lot,string folder)
        {
            transitReady=false;
            if(!lot||!player||!player.Facilities||!player.view.enabled||player.StrategicView.Active){
                Debug.LogError("TRANSIT requires a live courtyard with --mode Sandbox --match-npcs 0");
                yield break;
            }
            var scene=player.Facilities;
            var snap=new WaitForEndOfFrame();
            int stations=0,registered=0,passed=0,isolated=0,rounds=0;
            int mask=player.interactionMask;
            bool film=BattleRules.Has("--transit-film");
            const QueryTriggerInteraction skip=QueryTriggerInteraction.Ignore;
            foreach(var item in lot.fittings){
                if(item.kind=="Transit")stations++;
                if(item.PaneFrame&&item.PaneFrame.kind=="Transit")registered++;
            }
            for(int stop=0;stop<3;stop++){
                string code="Transit/"+stop;
                var frame=lot.fittings.Find(it=>it.kind=="Transit"&&it.key==code);
                if(!frame||frame.SheetCount!=6||frame.solids.Count==0){
                    Debug.LogError($"TRANSIT registration {code} panels={frame?.SheetCount}");continue;
                }
                var rays=new ShelterRay[6];
                int found=0;
                Physics.SyncTransforms();
                for(int n=0;n<6;n++){
                    var sheet=frame.SheetAt(n);
                    if(!ShelterAperture(frame,sheet,mask,out int slot,out var path)||(found&(1<<slot))!=0){
                        Debug.LogError($"TRANSIT blocked {code} pane={n} local={frame.transform.InverseTransformPoint(sheet.transform.position):F3}");
                        continue;
                    }
                    rays[slot]=path;found|=1<<slot;
                }
                if(found!=63)continue;
                var shadow=frame.Shell.shadowCastingMode;
                void Save(string label){
                    if(stop==0||film)SaveIndexFrame(folder,$"Transit-{stop}-{label}",null);
                }
                bool Frame(bool live){
                    if(!frame.Shell||frame.Shell.enabled!=live||
                       frame.Shell.shadowCastingMode!=(live?shadow:ShadowCastingMode.Off))return false;
                    foreach(var c in frame.solids)if(!c||c.enabled!=live)return false;
                    return live?frame.Load==0&&frame.DamageReset():frame.Load==frame.toughness;
                }
                bool Panes(int lost){
                    for(int i=0;i<6;i++)if(!rays[i].State((lost&(1<<i))==0,mask))return false;
                    return true;
                }
                bool SideRails(bool live){
                    for(int i=4;i<6;i++)for(int mark=0;mark<2;mark++){
                        // Both the bar and the enamel route board hang
                        // from the frame, not from the breakable glazing.
                        var line=rays[i];
                        var sample=frame.transform.InverseTransformPoint(line.point);
                        sample.y=mark==0?1.05f:1.61f;sample.z=-.08f;
                        var start=frame.transform.TransformPoint(sample)-line.heading*.29f;
                        bool blocked=Physics.Raycast(start,line.heading,out var hit,.58f,mask,skip);
                        if(live!=blocked||blocked&&(!hit.collider.TryGetComponent<ValleyYardContact>(out var rail)||rail.item!=frame))return false;
                    }
                    return true;
                }
                bool Reset(){
                    lot.RestoreCourt();Physics.SyncTransforms();
                    return Frame(true)&&Panes(0)&&lot.movingPieces==0&&lot.Openings.Count==0&&
                        scene.TransitStreamCheck(code+" reset",0);
                }
                bool ok=Frame(true)&&Panes(0);
                int lost=0,rev=lot.AccessRevision;
                foreach(int index in new[]{1,4,0,3,5,2}){
                    var line=rays[index];
                    bool shotView=index==1||index==4;
                    if(shotView){
                        bool stand=ShelterView(frame,line,mask);
                        yield return null;yield return null;yield return snap;
                        bool seen=stand&&ReviewDrawn(line.sheet.Shell)&&ReviewDrawn(frame.Shell);
                        if(!seen)Debug.LogWarning($"TRANSIT sight {code} slot={index} stand={stand}");
                        ok&=seen;
                        Save(index==1?"0-whole":"2-side");
                    }
                    int before=scene.PaneChipCount,shots=0;
                    // Fire real 6 mm rounds on the same path checked above.
                    // The fresh ray for each shot prevents hitting a stale pane.
                    while(shots<4&&line.Closed(mask,out var hit)){
                        scene.SendProbe(hit,line.heading);shots++;
                        if(line.sheet.Load>=line.sheet.toughness)break;
                        yield return null;
                    }
                    lost|=1<<index;
                    Physics.SyncTransforms();
                    int sprays=scene.PaneChipCount-before;
                    float clear=line.Open(mask)?scene.ThroughGap(line.point,line.heading):0;
                    bool cut=shots>0&&sprays==1&&scene.PaneVaried&&clear>.16f&&
                        Frame(true)&&Panes(lost)&&lot.AccessRevision==rev;
                    Debug.Log($"TRANSIT-LIGHT {code} slot={index} side={line.side} shots={shots} bursts={sprays} through={clear:F3} lost={lost} pass={cut}");
                    if(cut)isolated++;
                    ok&=cut;
                    if(shotView){
                        yield return new WaitForSeconds(.103f);yield return snap;
                        Save(index==1?"1-back-open":"3-side-open");
                    }
                }
                ok&=Frame(true)&&Panes(63)&&SideRails(true);
                if(BattleRules.Has("--retain-static-meshes"))ok&=ShelterMesh(frame,rays);
                yield return new WaitForSeconds(.28f);yield return snap;Save("4-rails");
                ok&=Reset();
                yield return null;
                // A frame struck with one already broken light, followed by
                // a simultaneous collapse of all six. A repeated blast must
                // never issue a second burst for a previously removed pane.
                bool near=ShelterView(frame,rays[1],mask);
                yield return null;yield return null;yield return snap;
                ok&=near;
                for(int trial=0;trial<2;trial++){
                    int start=scene.PaneChipCount;
                    if(trial==0){
                        var side=rays[5];
                        if(side.Closed(mask,out var tap))
                            scene.BreachImpact(tap.collider,tap.point,side.heading,side.sheet.toughness*2);
                        ok&=scene.PaneChipCount==start+1&&Panes(1<<5)&&Frame(true);
                    }
                    if(!ShelterSupport(frame,mask,out var metal,out var push)){
                        Debug.LogError($"TRANSIT missing metal hit {code}");ok=false;break;
                    }
                    int prior=scene.PaneChipCount;
                    int revision=lot.AccessRevision;
                    scene.BreachImpact(metal.collider,metal.point,push,frame.toughness*2,1.2f);
                    foreach(var ray in rays)scene.BreachImpact(ray.sheet.solids[0],ray.point,ray.heading,3,1.2f);
                    scene.BreachImpact(metal.collider,metal.point,push,frame.toughness*2,1.2f);
                    Physics.SyncTransforms();
                    int releases=scene.PaneChipCount-prior;
                    // 1.236 x 1.760 m and 1.092 x 1.817 m in the
                    // authored kit both release 14 chips on frame loss.
                    // A direct panel strike releases 19 instead.
                    int expected=trial==0?19+5*14:6*14;
                    bool removed=scene.TransitStreamCheck(code+" burst",expected)&&scene.PaneChipCount-start==6&&
                        releases==(trial==0?5:6)&&Frame(false)&&Panes(63)&&SideRails(false)&&lot.AccessRevision==revision+1;
                    yield return new WaitForSeconds(.112f);yield return snap;
                    if(trial==1)Save("5-collapse");
                    if(trial==1){
                        yield return new WaitForSeconds(1.11f);yield return snap;
                        Save("6-clear");
                        removed&=Frame(false)&&Panes(63);
                    }
                    bool restored=Reset();
                    yield return null;yield return snap;
                    restored&=Frame(true)&&Panes(0);
                    if(trial==1)Save("7-restored");
                    Debug.Log($"TRANSIT-DROP {code} struck={metal.collider.name} remaining={releases} removed={removed} restored={restored}");
                    if(removed&&restored)rounds++;
                    ok&=removed&&restored;
                }
                if(ok)passed++;
                Debug.Log($"TRANSIT-STOP {code} mapped={found} pass={ok}");
                if(!ok){lot.RestoreCourt();yield return null;}
            }
            transitReady=stations==3&&registered==18&&passed==3&&isolated==18&&rounds==6;
            Debug.Log($"TRANSIT stations={passed}/{stations} panes={isolated}/{registered} resets={rounds}/6 pass={transitReady}");
        }
    }
}
