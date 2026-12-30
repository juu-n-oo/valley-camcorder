using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        internal bool FrontCutsQueued=>finishWork!=null||pendingFinishes.Count>0;
        internal bool FrontStock()
        {
            // Exercise the largest legal roll for every actual blank, not
            // just the random six to eleven pieces visible on one impact.
            bool ok=true;
            foreach(var family in new[]{"bolt","plaque","splinter","brick","plaster"}){
                if(!rubbleParts.TryGetValue(family,out var bank)){ok=false;continue;}
                float widest=0;
                int detailed=0;
                foreach(var m in bank)if(m){
                    var d=m.bounds.size;
                    float scale=ChipScale(family,d,1.1f,1.21f,float.PositiveInfinity);
                    widest=Mathf.Max(widest,d.magnitude*scale);
                    if(d.x>0&&d.y>0&&d.z>0&&m.GetIndexCount(0)>36)detailed++;
                }
                bool full=bank.Count==6&&detailed==bank.Count&&widest>0&&widest<.19f;
                ok&=full;
                Debug.Log($"JOINERY-STOCK {family} shaped={detailed}/{bank.Count} worstMm={widest*1000:F1} pass={full}");
            }
            return ok;
        }
        internal (int metal,int facing,float widest) FrontFragments(float since,Vector3 at)
        {
            int metal=0,facing=0;
            float widest=0;
            bool Has(string group,Mesh mesh)=>rubbleParts.TryGetValue(group,out var bank)&&bank.Contains(mesh);
            if(shards!=null)foreach(var chip in shards){
                if(chip.start<since||chip.expire<=Time.time||!chip.shape||(chip.p-at).sqrMagnitude>4)continue;
                if(Has("bolt",chip.shape)||Has("plaque",chip.shape))metal++;
                else if(Has("plaster",chip.shape)||Has("brick",chip.shape))facing++;
                else continue;
                widest=Mathf.Max(widest,chip.shape.bounds.size.magnitude*chip.scale);
            }
            return (metal,facing,widest);
        }
    }

    public sealed partial class ValleyTape
    {
        // The trims have no colliders. Test the rendered triangles on both
        // levels, in addition to a physical ray against the existing frame.
        // X and Y use screen axes of the facade, Z is the depth of the ray.
        static int ThroughFront(Vector3[] v,int[] indices,Vector3 local,bool gable=false)
        {
            int count=0;
            for(int i=0;i<indices.Length;i+=3){
                Vector3 a=v[indices[i]],b=v[indices[i+1]],c=v[indices[i+2]];
                if((a.y>local.y&&b.y>local.y&&c.y>local.y)||(a.y<local.y&&b.y<local.y&&c.y<local.y))continue;
                float ax=(gable?a.z-local.z:a.x-local.x),bx=(gable?b.z-local.z:b.x-local.x),cx=(gable?c.z-local.z:c.x-local.x);
                if((ax>0&&bx>0&&cx>0)||(ax<0&&bx<0&&cx<0))continue;
                float ay=a.y-local.y,by=b.y-local.y,cy=c.y-local.y;
                float w=bx*cy-by*cx,u=cx*ay-cy*ax,t=ax*by-ay*bx;
                float area=w+u+t;
                if(Mathf.Abs(area)<1e-10f||w*area<0||u*area<0||t*area<0)continue;
                float d=gable?(w*a.x+u*b.x+t*c.x)/area-local.x:(w*a.z+u*b.z+t*c.z)/area-local.z;
                if(Mathf.Abs(d)<.255f)count++;
            }
            return count;
        }

        // Stand on the existing path. Skip a candidate hidden behind the
        // scenery, matching the actual sight line instead of clipping a tree.
        bool FrontStand(ValleyGuestFronts.Site site,Vector3 aim,float focus,bool wide,out Vector3 feet,bool original=false)
        {
            int mask=player.interactionMask;
            const QueryTriggerInteraction skip=QueryTriggerInteraction.Ignore;
            var frame=site.frame;
            feet=default;
            var shots=wide?new[]{
                new Vector2(-5,18),new Vector2(6,17),new Vector2(-8,14),new Vector2(1,15),
                new Vector2(10,13),new Vector2(-7,11),new Vector2(4,10),new Vector2(0,8),
                new Vector2(-3,13),new Vector2(3,14),new Vector2(-6,15),new Vector2(7,16)
            }:new[]{
                new Vector2(5.8f,6),new Vector2(-4,5),new Vector2(3,4),
                new Vector2(-1.8f,4),new Vector2(.5f,3.9f),new Vector2(0,3.4f)
            };
            if(site.door>0){
                if(wide)shots=new[]{
                    new Vector2(-2,9),new Vector2(3,10),new Vector2(1,8),new Vector2(-3,7),
                    new Vector2(0,6.5f),new Vector2(1,5.75f),new Vector2(-1,5)
                };
                else shots=new[]{
                    new Vector2(-focus,3.65f),new Vector2(-1,3.5f),new Vector2(-.5f,3),
                    new Vector2(1,4),new Vector2(-focus,4.75f),new Vector2(2,3.5f)
                };
            }
            float best=float.NegativeInfinity;
            foreach(var shot in shots){
                var start=frame.TransformPoint(focus+shot.x,1.65f,-site.depth-shot.y);
                if(!Physics.Raycast(start,Vector3.down,out var ground,3.55f,mask,skip)||ground.normal.y<.78f||
                    ground.collider.GetComponentInParent<ValleyFixture>())continue;
                var eye=ground.point+Vector3.up*.96f;
                if(Physics.CheckCapsule(ground.point+Vector3.up*.22f,eye,.17f,mask,skip))continue;
                var delta=aim-eye;
                if(Physics.Raycast(eye,delta,Mathf.Max(.01f,delta.magnitude-.55f),mask,skip))continue;
                if(original){feet=ground.point;return true;}
                // A clear roofline alone can leave a boulder, parked car
                // or tree in front of the whole ground floor. Prefer a real
                // standing point with several clear rays to both storeys.
                bool See(Vector3 end){
                    var ray=end-eye;
                    return !Physics.Raycast(eye,ray,Mathf.Max(.01f,ray.magnitude-.15f),mask,skip);
                }
                float score=-Mathf.Abs(shot.x)*.034f-Mathf.Abs(frame.InverseTransformPoint(ground.point).y)*.53f;
                if(wide){
                    float lip=site.door>0?.19f:2.19f;
                    for(int j=-2;j<=2;j++){
                        float x=j*.397f*site.halfWidth;
                        if(See(frame.TransformPoint(x,1.16f,-site.depth-lip)))score+=1.6f;
                        if(See(frame.TransformPoint(x,site.door>0?2.05f:5.66f,-site.depth-.23f)))score+=.63f;
                    }
                    score-=Mathf.Abs(shot.y-(site.door>0?8:14))*.15f;
                }else{
                    bool high=frame.InverseTransformPoint(aim).y>5;
                    for(int j=-1;j<=1;j++)
                        if(See(aim+frame.right*(j*.31f)-frame.up*(high?.05f:.52f)))score+=1.6f;
                    score-=Mathf.Abs(shot.y-(high?6:4.1f))*.25f;
                }
                if(score>best){best=score;feet=ground.point;}
            }
            return !float.IsNegativeInfinity(best);
        }

        IEnumerator ReviewFronts(string folder)
        {
            var scene=player.Facilities;
            if(!scene||!player.world.TryGetComponent<ValleyGuestFronts>(out var fronts)||fronts.sites.Count!=3){
                Debug.LogError("JOINERY requires the three venues on the Hwayang map");
                Application.Quit(1);
                yield break;
            }
            player.rideTest=true;
            var snap=new WaitForEndOfFrame();
            const QueryTriggerInteraction skip=QueryTriggerInteraction.Ignore;
            int mask=player.interactionMask;
            int venues=0,frames=0,cuts=0;
            bool pass=true;
            var fixtures=FindObjectsByType<ValleyFixture>();
            Physics.SyncTransforms();
            bool small=BattleRules.Has("--stops-review");
            bool watch=BattleRules.Has("--front-fracture");
            bool tap=watch&&BattleRules.Has("--facet-probe");
            if(watch)pass&=scene.FrontStock();
            int expected=small?4:3;
            foreach(var site in small?fronts.stops:fronts.sites){
                venues++;
                var root=site.frame;
                var axis=root.forward;
                string name=site.label;
                void Shot(string key)
                {
                    SaveIndexFrame(folder,"Front-"+name+"-"+key,null);
                    if(System.IO.File.Exists(System.IO.Path.Combine(folder,"Front-"+name+"-"+key+".png")))frames++;
                }
                bool PathOpen()
                {
                    float z=-site.depth-(small?.32f:2.36f);
                    float spread=small?site.door*.22f:.68f;
                    foreach(float x in new[]{-spread,0,spread}){
                        var start=root.TransformPoint(x,.31f,z);
                        if(Physics.CapsuleCast(start,start+Vector3.up*.95f,.17f,axis,.69f,mask,skip))return false;
                    }
                    return true;
                }
                var close=site.close.sharedMesh;
                var far=site.far.sharedMesh;
                int n=(int)close.GetIndexCount(0)/3,f=(int)far.GetIndexCount(0)/3;
                var bounds=close.bounds;
                float error=Mathf.Max((bounds.min-far.bounds.min).magnitude,(bounds.max-far.bounds.max).magnitude);
                int colliders=root.GetComponentsInChildren<Collider>(true).Length;
                var panes=new List<(Vector3 sample,bool gable)>(72);
                foreach(var pane in fixtures){
                    if(!pane||pane.kind!="glass"||pane.Broken)continue;
                    var local=root.InverseTransformPoint(pane.transform.position);
                    if(small){
                        if(Mathf.Abs(local.y-1.53f)<.09f&&Mathf.Abs(local.z+site.depth)<.045f&&
                            Mathf.Abs(local.x)<site.halfWidth)panes.Add((local,false));
                        continue;
                    }
                    if(local.y<3.75f||local.y>7.6f)continue;
                    if(Mathf.Abs(Mathf.Abs(local.z)-site.depth)<.04f&&Mathf.Abs(local.x)<site.halfWidth)
                        panes.Add((local,false));
                    else if(Mathf.Abs(Mathf.Abs(local.x)-site.halfWidth)<.04f&&Mathf.Abs(local.z)<1.12f)
                        panes.Add((local,true));
                }
                int blocked=0;
                foreach(var mesh in new[]{close,far}){
                    var vertices=mesh.vertices;var indices=mesh.triangles;
                    foreach(var pane in panes)if(ThroughFront(vertices,indices,pane.sample,pane.gable)>0)blocked++;
                    yield return null;
                }
                bool door=PathOpen();
                bool legacy=small||name=="Geumseong"||site.original&&site.canopy;
                int expectedPanes=small?(name=="Shelter"?8:4):72;
                bool valid=colliders==0&&site.group.lodCount==2&&n>0&&n<30000&&f>0&&f*3<n&&
                    error<.11f&&panes.Count==expectedPanes&&blocked==0&&door&&legacy;
                Debug.Log($"JOINERY {name} near={n} far={f} edgeMm={error*1000:F2} additionalColliders={colliders} lod={site.group.lodCount} panes={panes.Count} blocked={blocked} door={door} legacy={legacy} pass={valid}");
                pass&=valid;
                var target=root.TransformPoint(0,small?1.47f:3.46f,-site.depth-.41f);
                if(name=="Muljon"&&BattleRules.Has("--front-service")&&FrontStand(site,target,0,true,out var verge,true)){
                    // Revisit the original river-side eye line, with the
                    // foreground boulders visible, before trying the road.
                    yield return ApproachCourse(verge,target);
                    yield return snap;
                    var eye=player.view.transform;
                    var probeRay=player.view.ViewportPointToRay(new Vector3(.36f,.31f,0));
                    string surface="-",material="-";
                    if(Physics.Raycast(probeRay,out var stone,6f,mask,skip)){
                        surface=stone.collider.name;
                        if(stone.collider.TryGetComponent<Renderer>(out var visible)){
                            var data=new MaterialPropertyBlock();visible.GetPropertyBlock(data);
                            material=data.HasFloat("_Kind")?data.GetFloat("_Kind").ToString("F0"):visible.sharedMaterial.name;
                        }
                    }
                    Debug.Log($"JOINERY-VERGE eye={eye.position:F3} surface={surface} finish={material}");
                    SaveIndexFrame(folder,"Front-Muljon-0-verge",null);
                }
                bool wide=FrontStand(site,target,0,true,out var stand);
                if(wide){
                    yield return ApproachCourse(stand,target);
                    root.gameObject.SetActive(false);
                    yield return null;yield return snap;
                    var before=player.view.transform.position;
                    Shot("1-existing");
                    root.gameObject.SetActive(true);
                    yield return null;yield return null;yield return snap;
                    Shot("2-street");
                    var pos=player.view.transform.position;
                    Debug.Log($"JOINERY {name} street eye={pos:F3} delta={(pos-before).magnitude:F4} visible={site.close.GetComponent<Renderer>().isVisible}");
                }else Debug.LogWarning($"JOINERY {name} no clear street view");
                pass&=wide;

                // Probe a real 62 mm fixed glazing channel, or the solid
                // apron under a small shop's pane. Keep clear of the
                // moving leaves, vending machine bodies and sign brackets.
                var spacing=(site.halfWidth+.07f-1.116f)/Mathf.Ceil((site.halfWidth+.07f-1.116f)/1.52f);
                var datum=new Vector3(0,1.081f,-site.depth-1.985f);
                if(small)datum=new Vector3(0,.547f,-site.depth);
                BoxCollider post=null;RaycastHit contact=default;
                var choices=name=="Shelter"?new[]{-1,-2,1,2,-3,3}:new[]{1,-1,2,-2,3,-3};
                foreach(var id in choices){
                    float offset=small?site.door*.5f+.56f+.14f*Mathf.Abs(id):1.116f+spacing*Mathf.Abs(id);
                    datum.x=Mathf.Sign(id)*offset;
                    var origin=root.TransformPoint(datum)-axis*.225f;
                    if(!Physics.Raycast(origin,axis,out contact,.269f,mask,skip)||contact.collider is not BoxCollider col||
                        col.GetComponentInParent<ValleyFixture>()||
                        (small?col.size.y<.89f||col.size.y>.97f:col.size.y<2.15f||col.size.x>.08f)||
                        !ValleyMapInteractions.Breachable(col,player.world))continue;
                    post=col;
                    break;
                }
                var aim=root.TransformPoint(datum+Vector3.up*.535f);
                if(!post||!FrontStand(site,aim,datum.x,false,out var entry)){
                    Debug.LogWarning($"JOINERY {name} post={post} or view unavailable");pass=false;continue;
                }
                yield return ApproachCourse(entry,aim);
                yield return snap;Shot("3-channel");
                int Cross(Mesh surface)=>ThroughFront(surface.vertices,surface.triangles,datum);
                int a=Cross(close),b=Cross(far);
                var ray=root.TransformPoint(datum)-axis*.225f;
                bool beforeHit=Physics.Raycast(ray,axis,out var probe,.269f,mask,skip)&&probe.collider==post;
                // A hidden wall can still draw under the two facing LODs.
                // Query the original world batches as well as the colliders.
                int Backing()
                {
                    int hits=0;
                    Vector3 p=root.TransformPoint(datum);
                    foreach(var layer in scene.BreachDraws(null)){
                        if(!layer||!layer.gameObject.activeInHierarchy||!layer.TryGetComponent<Renderer>(out var r)||
                            !r.enabled||r.forceRenderingOff||r.bounds.SqrDistance(p)>.066f||!layer.sharedMesh)continue;
                        var m=layer.sharedMesh;
                        if(!m.isReadable){
                            Debug.LogError($"JOINERY-BACK unreadable {m.name} (add --retain-static-meshes)");
                            return -1;
                        }
                        var q=root.worldToLocalMatrix*layer.transform.localToWorldMatrix;
                        var v=m.vertices;
                        for(int i=0;i<v.Length;i++)v[i]=q.MultiplyPoint3x4(v[i]);
                        hits+=ThroughFront(v,m.triangles,datum);
                    }
                    return hits;
                }
                int innerBefore=tap&&small?Backing():0;
                int innerMid=0,outerMid=0;
                if(tap&&beforeHit){
                    float tapped=Time.time;
                    scene.BreachImpact(post,probe.point,axis,.341f);
                    yield return new WaitForSeconds(.082f);yield return snap;
                    SaveIndexFrame(folder,"Front-"+name+"-3-touch",null);
                    var loose=scene.FrontFragments(tapped,probe.point);
                    bool intact=post.enabled&&Physics.Raycast(ray,axis,out var check,.269f,mask,skip)&&check.collider==post&&
                        Cross(site.close.sharedMesh)==a&&Cross(site.far.sharedMesh)==b&&
                        loose.facing==0&&loose.metal==0&&!scene.FrontCutsQueued;
                    Debug.Log($"JOINERY-TOUCH {name} load=.341 detached={loose.facing+loose.metal} pass={intact}");
                    pass&=intact;
                }
                using var proof=!small&&beforeHit&&BattleRules.Has("--pane-proof")?
                    new PaneProof(scene,player,root,datum,folder,"Front-"+name,true):null;
                if(proof!=null)pass&=proof.Channel(true,post);
                float struck=Time.time;
                if(beforeHit)scene.BreachImpact(post,probe.point,axis,4);
                if(watch){
                    yield return new WaitForSeconds(.11f);yield return snap;
                    SaveIndexFrame(folder,"Front-"+name+"-3-chip",null);
                    var fragments=scene.FrontFragments(struck,probe.point);
                    if(tap&&small){
                        innerMid=Backing();
                        outerMid=Cross(site.close.sharedMesh);
                    }
                    bool typed=(small?fragments.facing>0&&fragments.metal==0:fragments.metal>0&&fragments.facing==0)&&
                               fragments.widest<.19f;
                    Debug.Log($"JOINERY-CHIPS {name} metal={fragments.metal} facing={fragments.facing} diameterMm={1000*fragments.widest:F1} pass={typed}");
                    pass&=typed;
                }
                int ticks=0;
                while(scene.FrontCutsQueued&&ticks<240){ticks++;yield return null;}
                yield return null;
                Physics.SyncTransforms();
                bool clear=!Physics.Raycast(ray,axis,.269f,mask,skip);
                int c=Cross(site.close.sharedMesh),d=Cross(site.far.sharedMesh);
                bool keptEntry=PathOpen();
                bool cut=beforeHit&&!post.enabled&&clear&&a>0&&b>0&&c==0&&d==0&&!scene.FrontCutsQueued&&keptEntry;
                if(tap&&small){
                    int innerAfter=Backing();
                    bool lined=innerBefore>0&&innerMid>=0&&(outerMid>0||innerMid==0)&&innerAfter==0;
                    Debug.Log($"JOINERY-BACK {name} inner={innerBefore}->{innerMid}->{innerAfter} skin={a}->{outerMid}->{c} pass={lined}");
                    pass&=lined;
                }
                if(cut)cuts++;
                pass&=cut;
                Debug.Log($"JOINERY {name} hit={beforeHit} clear={clear} close={a}->{c} distant={b}->{d} doorway={keptEntry} ticks={ticks} pass={cut}");
                yield return snap;Shot("4-open");
                if(watch){
                    if(!small){
                        // Five rays sample the vertical extrusion. A sixth
                        // ray checks the runner directly below that channel.
                        bool Channel(Mesh m){
                            var v=m.vertices;var ix=m.triangles;
                            var hit=datum;
                            foreach(float y in new[]{.171f,.43f,1.081f,1.53f,1.97f}){
                                hit.y=y;
                                if(ThroughFront(v,ix,hit)>0)return false;
                            }
                            hit.y=.067f;
                            return ThroughFront(v,ix,hit)>0;
                        }
                        bool fitted=Channel(site.close.sharedMesh)&&Channel(site.far.sharedMesh);
                        pass&=fitted;
                        Debug.Log($"JOINERY-CHANNEL {name} x={datum.x:F3} clearAboveTrack={fitted} pass={fitted}");
                    }
                    yield return new WaitForSeconds(.94f);yield return snap;
                    SaveIndexFrame(folder,"Front-"+name+"-4-settled",null);
                }
                if(proof!=null)pass&=proof.Channel(false,post);
                if(!small&&BattleRules.Has("--front-service")){
                    // Sight through the entire condenser and mounting
                    // bracket into its real third-floor supporting panel.
                    var point=new Vector3(1.421f,6.939f,-site.depth-.24f);
                    var centre=root.TransformPoint(point);
                    bool nearView=FrontStand(site,centre,point.x,false,out var spot);
                    if(nearView){
                        yield return ApproachCourse(spot,centre);
                        yield return snap;
                        SaveIndexFrame(folder,"Front-"+name+"-5-service",null);
                    }
                    int Present(MeshFilter part){
                        var v=part.sharedMesh.vertices;var ix=part.sharedMesh.triangles;
                        int covered=0;
                        for(int u=-1;u<=1;u++)for(int h=-1;h<=1;h++)
                            if(ThroughFront(v,ix,point+new Vector3(.203f*u,.145f*h,0))>0)covered++;
                        return covered;
                    }
                    int nearBefore=Present(site.close),farBefore=Present(site.far);
                    var source=centre-axis*.31f;
                    bool wall=Physics.Raycast(source,axis,out var support,.66f,mask,skip)&&
                        support.collider is BoxCollider slab&&Mathf.Abs(slab.size.x-1.075f)<.005f&&
                        ValleyMapInteractions.Breachable(slab,player.world);
                    if(wall)scene.BreachImpact(support.collider,support.point,axis,4);
                    int waited=0;
                    while(scene.FrontCutsQueued&&waited<360){waited++;yield return null;}
                    yield return null;
                    Physics.SyncTransforms();
                    int nearAfter=Present(site.close),farAfter=Present(site.far);
                    bool cleared=!Physics.Raycast(source,axis,.66f,mask,skip);
                    bool ok=nearView&&wall&&nearBefore==9&&farBefore==9&&nearAfter==0&&farAfter==0&&
                        cleared&&!scene.FrontCutsQueued&&PathOpen();
                    string backing=support.collider?support.collider.name:"none";
                    float width=support.collider is BoxCollider supportBox?supportBox.size.x:0;
                    Debug.Log($"JOINERY-SERVICE {name} stand={nearView} wall={wall} clear={cleared} close={nearBefore}->{nearAfter} distant={farBefore}->{farAfter} ticks={waited} backing={backing} width={width:F3} pass={ok}");
                    pass&=ok;
                    yield return snap;
                    SaveIndexFrame(folder,"Front-"+name+"-6-exposed",null);
                }
            }
            pass&=venues==expected&&frames==expected*4&&cuts==expected;
            Debug.Log($"JOINERY sites={venues} frames={frames} impacts={cuts} pass={pass}");
            Application.Quit(pass?0:1);
        }
    }
}
