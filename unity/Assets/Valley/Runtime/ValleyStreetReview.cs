using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyQuarter
    {
        // Inspect the live separated renderers, including their child
        // transforms. The intact model bounds are not a debris measurement.
        internal bool InspectFittings(string key,int start,int afterTap)
        {
            float widest=0;
            int seen=0,printed=0,banners=0,whole=0;
            bool ok=afterTap==start&&movingPieces>=start+2;
            for(int i=start;i<looseFittings.Count;i++){
                var item=looseFittings[i];
                if(!item||!item.isActiveAndEnabled){ok=false;continue;}
                var filter=item.GetComponentInChildren<MeshFilter>();
                if(!filter||!filter.sharedMesh||!filter.TryGetComponent<MeshRenderer>(out var shown)||
                    !shown.enabled||shown.forceRenderingOff||item.GetComponentInChildren<Collider>()){
                    ok=false;continue;
                }
                var mesh=filter.sharedMesh;
                float diagonal=Vector3.Scale(mesh.bounds.size,filter.transform.lossyScale).magnitude;
                widest=Mathf.Max(widest,diagonal);
                switch(item.finish){
                    case ValleyYardShard.Piece.Paper:printed++;break;
                    case ValleyYardShard.Piece.Banner:banners++;break;
                    case ValleyYardShard.Piece.Fitting:whole++;break;
                }
                // Allow a small independent fixture, never a batched board,
                // rail, lettering transfer or an uncapped one-face particle.
                ok&=diagonal>.0005f&&diagonal<.22f&&mesh.GetIndexCount(0)>6;
                seen++;
            }
            ok&=seen==movingPieces-start;
            Debug.Log($"STRIKE-SIZE {key} tap={afterTap-start} chips={seen} fittings={whole} paper={printed} fabric={banners} diameterMm={1000*widest:F1} pass={ok}");
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        // A background player may never present a frame. Renderer.isVisible
        // can therefore be stale, and also includes other cameras and shadows.
        // For explicit render requests, compare two colour buffers taken in
        // the same tick. Require changed pixels near the aimed subject.
        internal static bool ReviewDrawn(Renderer subject)
        {
            if(!subject||!subject.enabled||subject.forceRenderingOff||!subject.gameObject.activeInHierarchy)return false;
            if(!BattleRules.Has("--review-surface"))return subject.isVisible;
            Texture2D shown=null,absent=null;
            int changed=0;
            try{
                shown=RenderWorldReview();
                if(!FrameHasRange(shown))return false;
                subject.forceRenderingOff=true;
                absent=RenderWorldReview();
                if(!absent||shown.width!=absent.width||shown.height!=absent.height||
                    shown.format!=TextureFormat.RGB24||absent.format!=TextureFormat.RGB24)return false;
                var a=shown.GetRawTextureData<byte>();
                var b=absent.GetRawTextureData<byte>();
                int w=shown.width,h=shown.height;
                for(int y=h/6;y<h-h/6;y++){
                    int stop=3*(y*w+w-w/6);
                    for(int i=3*(y*w+w/6);i<stop;i+=3){
                        int diff=Mathf.Abs(a[i]-b[i])+Mathf.Abs(a[i+1]-b[i+1])+Mathf.Abs(a[i+2]-b[i+2]);
                        if(diff>21)changed++;
                    }
                }
                Debug.Log($"DRAW CHECK subject={subject.name} screen={w}x{h} changed={changed}");
                return changed>=16;
            }finally{
                subject.forceRenderingOff=false;
                if(shown)Destroy(shown);
                if(absent)Destroy(absent);
            }
        }
        // Compare the same frame with and without the projected texture.
        // Disabling the entire renderer here would also count the post and rim.
        int ImageChange(ValleyYardItem sign,Vector3 cap)
        {
            var glass=sign.Shell;
            var original=new MaterialPropertyBlock();
            var fallback=new MaterialPropertyBlock();
            glass.GetPropertyBlock(original);
            glass.GetPropertyBlock(fallback);
            fallback.SetVector("_RoadAxis",Vector4.zero);
            Texture2D on=null,off=null;
            try{
                on=RenderWorldReview();
                glass.SetPropertyBlock(fallback);
                off=RenderWorldReview();
                if(!on||!off||on.width!=off.width||on.height!=off.height)return -1;
                var a=on.GetRawTextureData<byte>();
                var b=off.GetRawTextureData<byte>();
                int w=on.width,h=on.height;
                var lens=player.view;
                var centre=lens.WorldToViewportPoint(cap);
                var limit=lens.WorldToViewportPoint(cap+.36f*lens.transform.right);
                int cx=Mathf.RoundToInt(centre.x*w),cy=Mathf.RoundToInt(centre.y*h);
                int r=Mathf.Max(1,Mathf.RoundToInt(Mathf.Abs(limit.x-centre.x)*w));
                int changes=0;
                for(int y=Mathf.Max(cy-r,0);y<=cy+r&&y<h;y++)
                for(int x=Mathf.Max(cx-r,0);x<=cx+r&&x<w;x++){
                    if((x-cx)*(x-cx)+(y-cy)*(y-cy)>=r*r)continue;
                    int i=(y*w+x)*3;
                    if(Mathf.Abs(a[i]-b[i])+Mathf.Abs(a[i+1]-b[i+1])+Mathf.Abs(a[i+2]-b[i+2])>18)changes++;
                }
                return changes;
            }finally{
                if(glass)glass.SetPropertyBlock(original);
                if(on)Destroy(on);
                if(off)Destroy(off);
            }
        }

        bool cornerReady;

        IEnumerator CheckCorners(ValleyQuarter lot,string folder){
            cornerReady=false;
            var mirror=player.world.GetComponent<ValleyGuestMirror>();
            if(!mirror){Debug.LogError("CORNER disabled");yield break;}
            int passed=0,inspected=0;
            var snap=new WaitForEndOfFrame();
            foreach(var sign in lot.roadSigns){
                int n=++inspected;
                var t=sign.transform;
                var cap=t.TransformPoint(ValleyGuestMirror.SignTop);
                int views=0;
                foreach(float degrees in new[]{0f,22f,-22f,34f,-34f,9f}){
                    var offset=t.TransformDirection(Quaternion.Euler(0,degrees,0)*Vector3.forward);
                    var p=t.position+offset*(degrees==0?2.94f:degrees==9?1.86f:3.77f);
                    if(!GroundStop(p,out var stand,out float shift)||shift>.68f)continue;
                    var orientation=Quaternion.LookRotation(cap-stand-Vector3.up*1.21f).eulerAngles;
                    player.Warp(stand,orientation.y,Mathf.DeltaAngle(0,orientation.x));
                    yield return null;yield return null;yield return null;yield return snap;
                    bool automatic=mirror.CrossingImage(sign);
                    if(!mirror.RefreshSign(player.view,sign))continue;
                    var capture=mirror.CrossingImage(sign);
                    if(!capture)continue;
                    string label=$"Convex-{n:00}-{views}";
                    var old=RenderTexture.active;
                    var face=new Texture2D(capture.width,capture.height,TextureFormat.RGB24,false);
                    bool picture;
                    try{
                        RenderTexture.active=capture;
                        face.ReadPixels(new Rect(0,0,capture.width,capture.height),0,0,false);
                        face.Apply(false,false);
                        picture=FrameHasRange(face);
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,label+"-raw.png"),face.EncodeToPNG());
                    }finally{RenderTexture.active=old;Destroy(face);}
                    int pixels=ImageChange(sign,cap);
                    bool ok=automatic&&picture&&pixels>160;
                    Debug.Log($"CORNER face={n} view={degrees} px={pixels} size={capture.width} auto={automatic} clear={picture} pass={ok}");
                    SaveIndexFrame(folder,label,null);
                    if(ok&&++views==2)break;
                }
                if(views==2)passed++;
                else Debug.LogError($"CORNER missing at {t.position-lot.transform.position:F2} views={views}");
            }
            cornerReady=passed==inspected&&passed==10;
            Debug.Log($"CORNER tested={passed}/{inspected} pass={cornerReady}");
        }

        // Survey the real fitting from a legal stand. The edge of the playable
        // rectangle need not coincide with the fence or the bus shelter.
        IEnumerable<Vector3> YardStands(Transform frame,Bounds bounds,float y,float distance,bool strike)
        {
            Vector3 aim=bounds.center;
            var chart=player.world.Map.StrategicBounds;
            IEnumerable<Vector3> Candidates(){
                // Preserve the original near views wherever they are in bounds.
                int angles=strike?24:18;
                for(int i=0;i<angles*2;i++){
                    int turn=(i%2==0?1:-1)*(i/2%(angles/2))*(strike?15:20)-(strike?6:21);
                    var dir=Quaternion.Euler(0,turn,0)*frame.forward;
                    yield return aim+dir*(distance*(i<angles?1:strike?.82f:.78f));
                }
                if(chart==null||chart.metresPerPixel<=0)yield break;
                // Use the registered axes, including a rotated or resized map.
                var p=chart.Pixel(aim);
                float inset=.65f/chart.metresPerPixel;
                p.x=Mathf.Clamp(p.x,chart.northWest.x+inset,chart.southEast.x-inset);
                p.y=Mathf.Clamp(p.y,chart.northWest.y+inset,chart.southEast.y-inset);
                var inward=Vector3.ProjectOnPlane(chart.World(p)-aim,Vector3.up);
                float edge=inward.magnitude,start=Mathf.Max(distance,edge);
                if(inward.sqrMagnitude<.0001f)
                    inward=Vector3.ProjectOnPlane(chart.World((chart.northWest+chart.southEast)*.5f)-aim,Vector3.up);
                inward=inward.sqrMagnitude<.0001f?Vector3.back:inward.normalized;
                var across=Vector3.Cross(Vector3.up,inward);
                // A sound barrier can separate the usual lens distance from
                // the legal strip. Try the intervening pavement before moving away.
                for(int band=edge>0&&start>edge+.05f?-3:0;band<6;band++){
                    float range=band<0?Mathf.Max(1.11f,edge+(-1-band)*.96f):
                        Mathf.Min(16.8f,start+band*(.8f+band*.44f));
                    if(band<0&&range>start+.02f)continue;
                    for(int slot=0;slot<11;slot++){
                        int k=(slot+1)/2;
                        float side=(slot%2==0?1:-1)*k*(.48f+.1f*k);
                        yield return aim+inward*range+across*side;
                    }
                    if(range>=16.8f)break;
                }
            }
            bool Safe(Vector3 foot){
                if(player.LimitAt(foot)!=ValleyPlayer.Limit.None)return false;
                const float pad=.33f;
                return player.LimitAt(foot+Vector3.right*pad)==ValleyPlayer.Limit.None&&
                       player.LimitAt(foot-Vector3.right*pad)==ValleyPlayer.Limit.None&&
                       player.LimitAt(foot+Vector3.forward*pad)==ValleyPlayer.Limit.None&&
                       player.LimitAt(foot-Vector3.forward*pad)==ValleyPlayer.Limit.None;
            }
            foreach(var candidate in Candidates()){
                var pos=candidate;pos.y=y;
                if(!Safe(pos)||!GroundStop(pos,out var floor,out var shift)||shift>(strike?1.09f:1.14f)||
                   !Safe(floor))continue;
                yield return floor;
            }
        }

        // The real contact is the first solid seen from the actual eye.
        // Never send damage through a different wall or a nearer fitting.
        bool YardSight(ValleyYardItem item,Vector3 eye,Vector3 target,out RaycastHit hit)
        {
            hit=default;
            var line=target-eye;
            if(line.sqrMagnitude<.21f||line.sqrMagnitude>18*18)return false;
            float reach=Mathf.Min(18,line.magnitude+.002f);
            foreach(var probe in Physics.RaycastAll(eye,line.normalized,reach,player.interactionMask,QueryTriggerInteraction.Ignore)){
                if(probe.transform.IsChildOf(player.transform)||hit.collider&&probe.distance>=hit.distance)continue;
                hit=probe;
            }
            return hit.collider is BoxCollider box&&box.TryGetComponent<ValleyYardContact>(out var link)&&link.item==item;
        }

        bool YardReady()=>player.Health>0&&!player.Rewinding&&player.view.enabled&&
            player.StrategicView.MatchLive&&!player.StrategicView.MatchEnded&&!player.StrategicView.Active&&
            player.LimitAt(player.transform.position)==ValleyPlayer.Limit.None&&!player.CombatBoundary.Active;

        string YardState(){
            var map=player.StrategicView;
            var point=player.transform.position;
            return $"hp={player.Health} rewind={player.Rewinding} map={map.Active} live={map.MatchLive} end={map.MatchEnded} lens={player.view.enabled} at={point:F3} limit={player.LimitAt(point)} elapsed={player.CombatBoundary.Elapsed:F2}";
        }

        // Check the dedicated glass contacts, not the supports on the main
        // side of a booth. One impact can detach panes behind several doors.
        static bool BoothIntact(ValleyYardItem owner,bool intact)
        {
            if(owner.kind!="Booth")return true;
            if(owner.SheetCount!=15)return false;
            for(int k=0;k<owner.SheetCount;k++){
                var pane=owner.SheetAt(k);
                if(!pane||pane.PaneFrame!=owner||pane.solids.Count!=1||!pane.Shell||
                   pane.Shell.enabled!=intact||pane.solids[0].enabled!=intact)return false;
                if(!intact&&(pane.state!=ValleyYardItem.Condition.Removed||
                   pane.Shell.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.Off))return false;
                if(intact&&(pane.Load!=0||!pane.DamageReset()))return false;
            }
            return true;
        }
        bool yardDamageReady;
        bool StreetPose(ValleyYardItem item,out Vector3 foot,out Quaternion pose,out BoxCollider hit)
        {
            foot=default;pose=Quaternion.identity;hit=null;
            var model=item.GetComponent<MeshRenderer>();
            var shape=model.bounds;
            float lens=Mathf.Clamp(player.view.transform.position.y-player.transform.position.y,.67f,1.34f);
            float radial=Mathf.Clamp(shape.extents.magnitude*1.74f,1.24f,8f);
            // One unobstructed bolt is enough for a physical hit but a poor
            // camera when a parked van or column hides the rest of the prop.
            // Rank real, walkable poses. Never remove an intervening surface.
            int best=-1;
            float floorY=item.PaneFrame?item.PaneFrame.transform.position.y:shape.min.y;
            foreach(var floor in YardStands(item.transform,shape,floorY,radial,true)){
                var eye=floor+Vector3.up*lens;
                foreach(var body in item.solids){
                    if(!YardSight(item,eye,body.bounds.center,out var surface))continue;
                    int coverage=0;
                    for(int s=0;s<Mathf.Min(item.solids.Count,9);s++){
                        int index=item.solids.Count<=9?s:(item.solids.Count-1)*s/8;
                        if(YardSight(item,eye,item.solids[index].bounds.center,out _))coverage++;
                    }
                    if(coverage>best){
                        hit=body;foot=floor;best=coverage;
                        pose=Quaternion.LookRotation(Vector3.Lerp(shape.center,surface.point,.18f)-eye);
                    }
                    if(best>=Mathf.Min(item.solids.Count,9))return true;
                    break;
                }
            }
            return best>=0;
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
                if(player.Health<=0||player.StrategicView.Active||!player.view.enabled||player.Rewinding){
                    Debug.LogError($"STRIKE interrupted before {key} {YardState()}");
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
                if(!YardReady()){
                    Debug.LogError($"STRIKE lost stand {key} {YardState()}");
                    yield break;
                }
                var model=item.GetComponent<MeshRenderer>();
                if(!YardSight(item,eye,solid.bounds.center,out var h)||!ReviewDrawn(model))continue;
                var aim=(solid.bounds.center-eye).normalized;
                solid=(BoxCollider)h.collider;
                tried.Add(key);
                var before=item.solids[0].bounds;
                foreach(var bound in item.solids)before.Encapsulate(bound.bounds);
                void SaveDamage(string suffix)=>SaveIndexFrame(folder,"Strike-"+key+"-"+suffix,null);
                bool WasClosed()=>!player.StrategicView.ProbeGap(before,out _,out _);
                bool pass=WasClosed()&&model.enabled&&item.CableState(true)&&BoothIntact(item,true);
                SaveDamage("0whole");
                var effects=player.Facilities;
                int looseBefore=lot.movingPieces;
                pass&=effects.ChipFitting(h,aim,item.toughness*.21f);
                pass&=item.state==ValleyYardItem.Condition.Scratched;
                yield return null;
                effects.BreachImpact(solid,h.point,aim,item.toughness*.19f);
                pass&=item.state==ValleyYardItem.Condition.Damaged;
                yield return null;
                effects.BreachImpact(solid,h.point,aim,item.toughness*.275f);
                pass&=item.state==ValleyYardItem.Condition.Heavy&&model.HasPropertyBlock()&&solid.enabled;
                yield return new WaitForSeconds(.21f);yield return snap;SaveDamage("1hit");
                int afterTap=lot.movingPieces;
                int revision=lot.AccessRevision;
                bool glass=item.bank=="glass";
                int bursts=effects.PaneChipCount;
                effects.BreachImpact(solid,h.point,aim,item.toughness*2,glass?0:1.2f,!glass&&tried.Count%2==0);
                foreach(var limit in item.solids)pass&=!limit.enabled;
                int shards=lot.movingPieces;
                int sprays=effects.PaneChipCount-bursts;
                if(glass||item.kind=="Mirror")pass&=sprays==1&&effects.PaneVaried;
                loose+=shards;
                pass&=!model.enabled&&item.CableState(false)&&item.Load==item.toughness&&
                    (glass?revision==lot.AccessRevision&&item.state==ValleyYardItem.Condition.Removed:
                    lot.AccessRevision==revision+1&&shards>=2&&lot.Openings.Count>0&&lot.Openings[^1].Equals(before));
                yield return new WaitForSeconds(.12f);yield return snap;SaveDamage("2pieces");
                if(!glass)pass&=lot.InspectFittings(key,looseBefore,afterTap);
                bool opened=player.StrategicView.ProbeGap(before,out var from,out var exit);
                if(opened)reopened++;
                yield return new WaitForSeconds(.58f);yield return snap;SaveDamage("3down");
                pass&=!model.enabled&&item.CableState(false)&&BoothIntact(item,false);
                foreach(var limit in item.solids)pass&=!limit.enabled;
                lot.RestoreCourt();
                yield return null;
                foreach(var limit in item.solids)pass&=limit.enabled;
                pass&=model.enabled&&item.CableState(true)&&BoothIntact(item,true)&&item.DamageReset()&&item.Load==0&&lot.movingPieces==0&&WasClosed()&&lot.Openings.Count==0;
                if(!YardReady()){Debug.LogError($"STRIKE lost control after {key} {YardState()}");yield break;}
                Debug.Log($"STRIKE {key} material={item.bank} volumes={item.solids.Count} pieces={shards} panes={sprays} path={opened} start={from:F2} next={exit:F2} eye={eye:F2} range={h.distance:F2} restored={pass}");
                if(pass)good++;
                all&=pass;
            }
            int count=types.Count;types.ExceptWith(tried);
            yardDamageReady=all&&count>=20&&good==count&&reopened>0&&tried.Contains("Pane");
            Debug.Log($"STRIKE assemblies={lot.fittings.Count} volumes={checkedVolumes} contacts={good}/{count} loose={loose} path={reopened} missed={string.Join(",",types)} pass={yardDamageReady}");
        }
    }
}
