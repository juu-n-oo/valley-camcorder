using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        internal bool IsScoutRim(Transform part)=>helm&&part.IsChildOf(helm);
    }

    // --scout-clearance only. The authored vehicle colliders cover openings
    // and omit small trim. Reuse the boarding inspector's rendered triangles,
    // including the posed hand itself. Keep distances in car space until output.
    internal sealed partial class ValleyBoardingProbe
    {
        static float Separation(in Box3 a,in Box3 b)
        {
            float x=Mathf.Max(0,Mathf.Max(a.min.x-b.max.x,b.min.x-a.max.x));
            float y=Mathf.Max(0,Mathf.Max(a.min.y-b.max.y,b.min.y-a.max.y));
            float z=Mathf.Max(0,Mathf.Max(a.min.z-b.max.z,b.min.z-a.max.z));
            return x*x+y*y+z*z;
        }

        sealed partial class Node
        {
            // Branch and bound on squared distance. Testing edges from both
            // faces also covers the case where the closest features are a
            // vertex of the panel and the interior of a hand triangle.
            internal float Nearest(Face[] a,Node other,Face[] b,float best)
            {
                if(Separation(bounds,other.bounds)>=best)return best;
                if(left!=null&&(other.left==null||hi-lo>=other.hi-other.lo)){
                    bool nearer=Separation(left.bounds,other.bounds)<=Separation(right.bounds,other.bounds);
                    var first=nearer?left:right;var last=nearer?right:left;
                    best=first.Nearest(a,other,b,best);
                    return last.Nearest(a,other,b,best);
                }
                if(other.left!=null)return other.Nearest(b,this,a,best);
                for(int i=lo;i<hi&&best>0;i++){
                    ref readonly var p=ref a[i];
                    if(Separation(p.bounds,other.bounds)>=best)continue;
                    for(int j=other.lo;j<other.hi&&best>0;j++){
                        ref readonly var q=ref b[j];
                        if(Separation(p.bounds,q.bounds)>=best)continue;
                        best=Mathf.Min(best,q.Gap(p.a,p.b));
                        best=Mathf.Min(best,q.Gap(p.b,p.c));
                        best=Mathf.Min(best,q.Gap(p.c,p.a));
                        best=Mathf.Min(best,p.Gap(q.a,q.b));
                        best=Mathf.Min(best,p.Gap(q.b,q.c));
                        best=Mathf.Min(best,p.Gap(q.c,q.a));
                    }
                }
                return best;
            }
        }

        sealed partial class Surface
        {
            internal bool rim,window;
            internal float lowerBound;
            internal float DistanceBound(Surface other)=>Separation(swept,other.swept);
            internal float Nearest(Surface other,float best,out bool cuts,out Vector3 at)
            {
                cuts=false;at=default;
                if(DistanceBound(other)>best)return best;
                EnsureTree();other.EnsureTree();
                if(tree.Crossing(faces,other.tree,other.faces,out at,float.NegativeInfinity,float.PositiveInfinity)){
                    cuts=true;return 0;
                }
                return tree.Nearest(faces,other.tree,other.faces,best);
            }
            internal bool Obstructs(Vector3 eye,Vector3 target)
            {
                var box=new Box3(eye);box.Encapsulate(target);
                if(!swept.Intersects(box))return false;
                EnsureTree();
                return tree.Gap(faces,eye,target,box,1)<1e-10f;
            }
        }

        internal sealed class ScoutGauge:IDisposable
        {
            internal const string Columns="design,seat,pose,side,pan,tilt,aim,reload,ammo,parts,handSurfaces,unreadable,wristX,wristY,wristZ,locked,gripMm,nearest,gapMm,crossing,crossX,crossY,crossZ,rimMm,onScreen,blocked,occluder,pass";
            readonly ValleyHouseArmor car;
            readonly ValleyPlayer player;
            readonly Dictionary<Renderer,Surface> cache=new();
            readonly List<Surface> cabin=new(),handSurfaces=new();
            readonly List<Renderer> renderers=new();
            readonly List<Vector3> vertices=new();
            readonly Mesh scratch=new();
            readonly StringBuilder rows;
            readonly int design;
            readonly HashSet<Renderer> skipped=new();
            int unreadable;
            Matrix4x4 basis;
            internal ScoutGauge(ValleyHouseArmor vehicle,ValleyPlayer p,int which,StringBuilder csv)
            {
                car=vehicle;player=p;rows=csv;design=which;
            }
            public void Dispose()=>UnityEngine.Object.Destroy(scratch);
            void Gather(Transform root,bool hand)
            {
                var surfaces=hand?handSurfaces:cabin;
                surfaces.Clear();
                if(!root)return;
                root.GetComponentsInChildren(false,renderers);
                foreach(var r in renderers){
                    if(!r.enabled||r.forceRenderingOff||r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly||
                       !(r is MeshRenderer||r is SkinnedMeshRenderer))continue;
                    // View cuffs are parented to the chassis but belong to the
                    // actor. They must not register as a piece of dashboard.
                    if(!hand&&r.name.StartsWith("Ribbed sleeve",StringComparison.Ordinal))continue;
                    if(!cache.TryGetValue(r,out var surface)){
                        string label=r.name.Replace(' ','_').Replace(',','_');
                        surface=cache[r]=new Surface{
                            name=label,rim=!hand&&car.IsScoutRim(r.transform),
                            window=label.IndexOf("glass",StringComparison.OrdinalIgnoreCase)>=0||
                                   label.IndexOf("windshield",StringComparison.OrdinalIgnoreCase)>=0
                        };
                    }
                    if(!surface.Fit(r,basis,scratch,vertices)){
                        if(skipped.Add(r)){
                            var mesh=r is SkinnedMeshRenderer sk?sk.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;
                            Debug.LogWarning($"SCOUT source S{design} renderer={r.name} mesh={mesh?.name} vertices={mesh?.vertexCount} readable={mesh?.isReadable}");
                        }
                        unreadable++;continue;
                    }
                    surfaces.Add(surface);
                }
            }

            // Closed-door check below the window openings, against rendered
            // panels rather than the large gameplay blocking boxes.
            internal bool CheckFootwell(){
                var pressure=new ValleyHouseArmor.GroundPressure();
                Vector3 origin=car.transform.position;
                pressure.Locate(origin,car.gameObject);
                bool Fit(Vector3 p,bool shrub,bool under){
                    var pose=Matrix4x4.TRS(p,Quaternion.identity,Vector3.one);
                    var after=pressure.Press(pose,shrub);
                    return (under?after.m11<.11f:Mathf.Abs(after.m11-1)<.001f)&&after.GetColumn(3)==pose.GetColumn(3);
                }
                bool clear=true;
                for(int kind=0;kind<2;kind++){
                    clear&=Fit(origin,kind==0,true);
                    clear&=Fit(car.transform.TransformPoint(.73f,.04f,.70f),kind==0,true);
                    clear&=Fit(origin-Vector3.up*3.84f,kind==0,false);
                    clear&=Fit(origin+Vector3.up*3.84f,kind==0,false);
                }
                var camera=player.view;
                var eye=basis.MultiplyPoint3x4(camera.transform.position);
                int sight=0,open=0;
                Vector3 sample=default;
                // Rays to an apron beyond the forward footwell. Below the
                // dashboard, a door card or a kick panel must cut each ray.
                for(int i=0;i<27;i++)for(int j=0;j<8;j++){
                    Vector3 to=new(-1.46f+i*.063f,-.09f+j*.074f,1.16f);
                    var uv=camera.WorldToViewportPoint(car.transform.TransformPoint(to));
                    if(uv.z<=0||uv.x<0||uv.y<0||uv.x>=1||uv.y>=1)continue;
                    bool enclosed=false;
                    foreach(var part in cabin){
                        if(part.window||part.rim||!part.Obstructs(eye,to))continue;
                        enclosed=true;break;
                    }
                    sight++;
                    if(!enclosed){if(open==0)sample=to;open++;}
                }
                Debug.Log($"SCOUT FLOOR S{design} press={clear} affected={pressure.Touched} rays={sight} open={open} example={sample:F3} unreadable={unreadable}");
                return clear&&sight>10&&open==0&&unreadable==0;
            }
            internal bool Pose(string tag,bool driving)
            {
                basis=car.transform.worldToLocalMatrix;
                unreadable=0;
                Gather(car.transform,false);
                int missing=unreadable;
                bool left=Sample(tag,driving,-1,player.hands.CurrentLeft);
                unreadable=missing;
                bool right=Sample(tag,driving,1,player.hands.CurrentRight);
                return left&&right;
            }
            bool Sample(string tag,bool driving,int sign,ValleyHands.Chain hand)
            {
                if(hand==null||!hand.frame||!hand.frame.gameObject.activeInHierarchy||!hand.model){
                    Debug.LogError($"SCOUT CLEAR S{design} pose={tag} side={sign} missingHand=true");
                    return false;
                }
                Gather(hand.model,true);
                // Use the steering contact test and a separate rim distance
                // when driving. The wheel is an obstacle for an armed guest.
                float best=float.PositiveInfinity,wheel=best;
                string panel="-",blocker="-";
                bool cuts=false;
                Vector3 contact=default;
                foreach(var skin in handSurfaces){
                    foreach(var piece in cabin)piece.lowerBound=skin.DistanceBound(piece);
                    cabin.Sort((a,b)=>a.lowerBound.CompareTo(b.lowerBound));
                    foreach(var piece in cabin){
                        if(driving&&piece.rim){
                            if(piece.lowerBound<wheel)wheel=skin.Nearest(piece,wheel,out _,out _);
                            continue;
                        }
                        if(cuts||piece.lowerBound>best)continue;
                        float d=skin.Nearest(piece,best,out bool crossing,out var at);
                        if(d<best||crossing){best=d;panel=piece.name;cuts=crossing;if(crossing)contact=at;}
                    }
                }
                int seen=0,blocked=0;
                var view=player.view;
                var eye=basis.MultiplyPoint3x4(view.transform.position);
                for(int i=-1;i<5;i++){
                    var sample=i<0?hand.PalmContact:hand.DigitPad(i);
                    var uv=view.WorldToViewportPoint(sample);
                    if(uv.z<=view.nearClipPlane||uv.x<0||uv.x>1||uv.y<0||uv.y>1)continue;
                    seen++;
                    var target=basis.MultiplyPoint3x4(sample);
                    // Ignore contact at the target and the transparent windows.
                    var end=Vector3.MoveTowards(target,eye,.001f/car.SizeFactor);
                    foreach(var part in cabin){
                        if(part.window||driving&&part.rim||!part.Obstructs(eye,end))continue;
                        blocked++;if(blocker=="-")blocker=part.name;break;
                    }
                }
                var seat=car.localSeat;
                var tool=player.Equipment;
                var wrist=basis.MultiplyPoint3x4(hand.frame.position);
                bool locked=!driving&&hand.ContactActive&&hand.GripLocked;
                float grip=locked?hand.PalmError.magnitude*1000:-1;
                float gap=Mathf.Sqrt(best)*car.SizeFactor*1000;
                float rim=float.IsFinite(wheel)?Mathf.Sqrt(wheel)*car.SizeFactor*1000:-1;
                bool hold=driving?car.ReviewWheel($"S{design}-{tag}",hand,sign):
                    hand.ContactActive&&(!locked||grip<3);
                float progress=driving?0:tool.eagle.reload;
                bool valid=hold&&handSurfaces.Count>0&&cabin.Count>0&&unreadable==0&&float.IsFinite(gap)&&!cuts&&
                    (!driving||rim>=0);
                Debug.Log($"SCOUT CLEAR S{design} seat={seat.index} pose={tag} side={sign} panels={cabin.Count} meshes={handSurfaces.Count} unreadable={unreadable} wrist={wrist:F4} locked={locked} gripMm={grip:F3} nearest={panel} gapMm={gap:F3} cut={cuts} point={contact:F4} rimMm={rim:F3} blocked={blocked}/{seen} by={blocker} pass={valid}");
                rows.AppendLine(FormattableString.Invariant($"{design},{seat.index},{tag},{sign},{seat.pan:F1},{seat.tilt:F1},{tool.Aim:F3},{progress:F4},{tool.Ammo},{cabin.Count},{handSurfaces.Count},{unreadable},{wrist.x:F5},{wrist.y:F5},{wrist.z:F5},{locked},{grip:F4},{panel},{gap:F4},{cuts},{contact.x:F5},{contact.y:F5},{contact.z:F5},{rim:F4},{seen},{blocked},{blocker},{valid}"));
                return valid;
            }
        }
    }

    public sealed partial class ValleyTape
    {
        // --scout-review --scout-clearance. Run only the initial S4 with
        // --scout-s4, or add the driver's open-window test with --scout-window.
        IEnumerator ReviewScoutClearance(string folder,ValleyHouseArmor car)
        {
            var args=Environment.GetCommandLineArgs();
            bool one=Array.IndexOf(args,"--scout-s4")>=0;
            bool window=Array.IndexOf(args,"--scout-window")>=0;
            var avatar=player.GetComponent<ValleyYunmi>();
            var tool=player.Equipment;
            var rows=new StringBuilder(ValleyBoardingProbe.ScoutGauge.Columns).AppendLine();
            var file=Path.Combine(folder,"ScoutClearance.csv");
            int shots=0,checkedCars=0,failed=0;
            float clock=Time.captureDeltaTime;
            var end=new WaitForEndOfFrame();
            bool ok=true;
            string label="";
            void Check(bool valid,string stage){
                if(valid)return;
                failed++;ok=false;
                Debug.LogWarning($"SCOUT VERIFY {label} stage={stage} pass=False");
            }
            IEnumerator Frames(int length,Func<bool> until=null){
                for(int i=0;i<length;i++){
                    player.ReviewEndurance();
                    player.CombatBoundary.Reset();
                    yield return null;
                    if(until!=null&&until())break;
                }
                yield return end;
            }
            IEnumerator InputFrame(ValleyPlayer.Controls input){
                player.rideControls=input;
                yield return null;
                player.rideControls=default;
                yield return end;
            }
            IEnumerator Turn(ValleyHouseArmor.Place seat,float pan){
                float from=seat.pan;
                for(int tick=1;tick<=12;tick++){
                    seat.pan=Mathf.LerpAngle(from,pan,Mathf.SmoothStep(0,1,tick/12f));
                    yield return null;
                }
                yield return Frames(6);
            }
            try{
                // Fixed 40 Hz, inside the player's 45 ms maximum simulation
                // step. A slow readback must not skip magazine events.
                Time.captureDeltaTime=1/40f;
                player.rideControls=default;
                avatar.ThirdPerson=false;
                var origin=car.transform.position;
                var heading=car.transform.forward;
                foreach(int design in one?new[]{4}:new[]{4,3,5,7}){
                    label="S"+design;
                    if(design!=4){
                        car.Release();car.gameObject.SetActive(false);Destroy(car.gameObject);
                        var kit=new HouseKit();kit.ScoutSet(design);
                        car=ValleyHouseArmor.Spawn(player,origin,heading,kit);
                    }
                    yield return Frames(200,()=>car&&car.localSeat!=null&&car.localSeat.Settled);
                    if(!car||car.localSeat==null||!car.localSeat.Settled){
                        Check(false,"driver-entry");break;
                    }
                    int firstShot=shots,firstFailure=failed;
                    using var probe=new ValleyBoardingProbe.ScoutGauge(car,player,design,rows);
                    var driver=car.localSeat;
                    driver.pan=0;driver.tilt=35;
                    yield return Frames(21);
                    void Snap(string name,bool driving=false){
                        string stage=label+"-"+name;
                        bool valid=player.Car==car&&car.localSeat!=null&&car.localSeat.Settled&&!avatar.ThirdPerson&&
                            (driving?car.ScoutDriver&&!car.Personal:car.Personal&&tool.Selected==7&&tool.Visible&&tool.Draw>.98f);
                        if(valid)valid=probe.Pose(name,driving);
                        if(!driving&&tool.Selected==7)LogCabMagazine(stage);
                        Check(valid,stage);
                        SaveIndexFrame(folder,stage,null);shots++;
                    }
                    Snap("Driver",true);
                    if(BattleRules.Has("--scout-floor"))Check(probe.CheckFootwell(),label+"-Floor");
                    driver.tilt=0;

                    IEnumerator Armed(ValleyHouseArmor.Place seat,string prefix,float centre){
                        tool.Select(7);
                        seat.pan=centre;seat.tilt=0;
                        yield return Frames(120,()=>car.Personal&&tool.Selected==7&&tool.Draw>.99f);
                        if(!car.Personal||tool.Selected!=7||!tool.Visible||tool.Draw<.98f){
                            Check(false,prefix+"-draw");yield break;
                        }
                        yield return Frames(18);
                        bool passenger=seat.index==1;
                        Snap(prefix);
                        yield return Turn(seat,centre-(passenger?41:35));
                        Snap(prefix+"-Left");
                        yield return Turn(seat,centre+(passenger?41:35));
                        Snap(prefix+"-Right");
                        yield return Turn(seat,centre);
                        yield return InputFrame(new ValleyPlayer.Controls{aim=true});
                        yield return Frames(14);
                        Check(tool.Aim>.97f,prefix+"-ads");
                        Snap(prefix+"-Aim");
                        yield return InputFrame(new ValleyPlayer.Controls{aim=true});
                        yield return Frames(14);
                        Check(tool.Aim<.03f,prefix+"-lower");

                        int before=tool.Ammo;
                        yield return InputFrame(new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
                        yield return Frames(18);
                        Snap(passenger?"Front":prefix+"-Shot");
                        bool fired=tool.Ammo==before-1;
                        Check(fired&&(!passenger||car.BrokenGlass),prefix+"-shot");
                        if(!fired)yield break;
                        yield return InputFrame(new ValleyPlayer.Controls{reload=true,reloadHeld=true});
                        int phase=0;
                        var stages=new[]{.20f,.44f,.64f,.82f};
                        for(int f=0;f<150&&tool.Busy;f++){
                            yield return null;yield return end;
                            float progress=tool.eagle.reload;
                            if(phase<stages.Length&&progress>=stages[phase]){
                                Snap(prefix+"-Load-"+(phase+1));phase++;
                            }
                        }
                        Check(phase==stages.Length&&!tool.Busy&&tool.Ammo==before,prefix+"-reload");
                        yield return Frames(12);
                        Snap(prefix+"-Return");
                        Debug.Log($"SCOUT SEAT {label} seat={seat.index} ammo={before}/{tool.Ammo} fired={fired} phases={phase} glass={car.BrokenGlass}");
                    }

                    if(window){
                        car.Window(driver);
                        yield return Frames(120,()=>driver.Exposed);
                        if(driver.Exposed)yield return Armed(driver,"Window",-68);
                        else Check(false,"open-window");
                        if(driver.open)car.Window(driver);
                        driver.pan=0;
                        yield return Frames(120,()=>driver.Inside);
                        Check(driver.Inside,"close-window");
                    }
                    bool transfer=car.Transfer(driver,1);
                    Check(transfer,"transfer");
                    if(transfer){
                        yield return Frames(150,()=>car.localSeat!=null&&car.localSeat.Settled);
                        if(car.localSeat!=null&&car.localSeat.Settled&&car.localSeat.index==1)
                            yield return Armed(car.localSeat,"Passenger",0);
                        else Check(false,"passenger-entry");
                    }
                    Check(shots-firstShot==(window?21:11),"photo-count");
                    File.WriteAllText(file,rows.ToString());
                    checkedCars++;
                    Debug.Log($"SCOUT CABIN {label} shots={shots-firstShot} failed={failed-firstFailure} pass={failed==firstFailure}");
                }
            }finally{
                player.rideControls=default;
                Time.captureDeltaTime=clock;
            }
            ok&=checkedCars==(one?1:4);
            Debug.Log($"SCOUT CLEARANCE designs={checkedCars} window={window} shots={shots} failed={failed} pass={ok}");
            Application.Quit(ok?0:1);
        }
    }
}
