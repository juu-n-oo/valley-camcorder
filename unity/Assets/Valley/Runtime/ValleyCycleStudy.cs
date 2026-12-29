using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyBicycle
    {
        internal bool CheckCycleShape(string stage){
            float gap=0,travel=0;
            bool valid=paint&&paint.shader&&paint.shader.isSupported&&tailGlass&&hornButton&&shell&&rearLamp;
            int shown=0;
            foreach(var b in beads){
                if(!b.node||!b.rim){valid=false;continue;}
                if(!b.node.gameObject.activeSelf)continue;
                shown++;
                var delta=b.node.localPosition-b.hub;
                gap=Mathf.Max(gap,Vector3.Cross(delta,b.line.normalized).magnitude);
                float angle=Vector3.Angle(b.node.localRotation*Vector3.right,b.line.normalized);
                valid&=b.node.parent==b.rim.transform&&angle<.1f;
                travel+=b.r;
            }
            int broken=0;
            foreach(var f in cycleFilters)
                if(!f||!f.sharedMesh||!float.IsFinite(f.sharedMesh.bounds.extents.sqrMagnitude)||f.sharedMesh.bounds.extents.sqrMagnitude<=0||
                    f.GetComponent<MeshRenderer>().sharedMaterial!=paint)broken++;
            valid&=broken==0&&cycleFilters.Count>=91&&beads.Count==40&&gap<.00003f&&shown==(beadsVisible?40:0);
            Debug.Log($"CYCLE ART {stage} meshes={cycleFilters.Count} bad={broken} active={shown} beadDriftMM={gap*1000:F4} meanRadius={travel/Mathf.Max(1,shown):F3} turn={Steer:F1} kmh={Speed*3.6f:F1} horn={HornPressure:F2} button={SirenPressure:F2} pass={valid}");
            return valid;
        }
    }
    public sealed partial class ValleyTape
    {
        bool bikeChecks=true;
        IEnumerator InspectCycleFinish(string folder){
            var eof=new WaitForEndOfFrame();
            cycleGroup=9;
            for(int i=0;i<CyclePalette.Names.Length;i++){
                CyclePalette.Reset(IndexFit.Cycle,i);
                displayBike.ApplyFinish();Open(Page.Bicycle);
                preview.SetAngles(new Vector2(i%2==0?113:294,i%3==0?3:10));
                yield return null;yield return eof;
                SaveIndexFrame(folder,"Studio-"+i,preview.image);
                if(i==1||i==4)SaveIndexFrame(folder,"Sets-"+i,null);
                bikeChecks&=displayBike.CheckCycleShape("preset "+i);
            }
            CyclePalette.Reset(IndexFit.Cycle,1);
            IndexFit.Cycle[5]=0;
            IndexFit.Cycle[3]=2;
            displayBike.ApplyFinish();
            Open(Page.Bicycle);
            for(int i=0;i<5;i++){
                var target=i switch{
                    0=>new Vector3(0,.988f,-.321f),
                    1=>new Vector3(0,.817f,-.465f),
                    2=>new Vector3(0,.255f,.371f),
                    3=>new Vector3(0,.754f,.270f),
                    _=>new Vector3(0,.355f,-.345f)
                };
                preview.SetAngles(i switch{
                    0=>new Vector2(19,28),1=>new Vector2(207,15),2=>new Vector2(109,-4),
                    3=>new Vector2(325,22),_=>new Vector2(271,0)});
                preview.camera.orthographicSize=i==3?.277f:.337f;
                preview.camera.transform.LookAt(preview.root.TransformPoint(target));
                yield return null;yield return eof;
                SaveIndexFrame(folder,"Close-"+i,preview.image);
            }
            cycleGroup=0;
            displayBike.ApplyFinish();Open(Page.Bicycle);
            Debug.Log($"CYCLE SHOWROOM pass={bikeChecks}");
        }
        IEnumerator InspectCycleRide(string folder,bool started){
            var bike=player.Bicycle;
            if(!started||!bike){
                Debug.LogError($"CYCLE ride could not deploy started={started} mounted={bike}");
                Application.Quit(1);yield break;
            }
            var eof=new WaitForEndOfFrame();
            var tap=player.view.gameObject.AddComponent<ValleyMixTap>();tap.StartTap(12);
            float maxHorn=0,maxKey=0,maxSpeed=0,maxBrake=0;
            var light=bike.Part("dome").GetComponentInChildren<Light>();
            float maxLight=0;
            for(int k=0;k<9;k++){
                float until=Time.time+(k<3?.53f:.22f);
                // Inject before gameplay Update. Directly mutating bike.Input
                // after rendering was immediately overwritten by the rider.
                player.rideControls=new ValleyPlayer.Controls{
                    move=new Vector2(k==4?.32f:k==5?-.32f:0,k is 3 or 4?1:-1),
                    jumpHeld=k==0||k>=6,triggerHeld=k==1,sirenHeld=k==2
                };
                while(Time.time<until&&bike&&player.Bicycle){
                    yield return eof;
                    maxHorn=Mathf.Max(maxHorn,bike.HornPressure);
                    maxKey=Mathf.Max(maxKey,bike.SirenPressure);
                    maxSpeed=Mathf.Max(maxSpeed,Mathf.Abs(bike.Speed));
                    maxBrake=Mathf.Max(maxBrake,bike.Brake);
                    if(light)maxLight=Mathf.Max(maxLight,light.intensity);
                }
                if(!bike||!player.Bicycle){bikeChecks=false;break;}
                bikeChecks&=bike.CheckCycleShape("road "+k);
                SaveIndexFrame(folder,"CycleRoad-"+k,null);
            }
            tap.Flush(System.IO.Path.Combine(folder,"BellAndSiren.wav"));
            bikeChecks&=tap.HasSignal()&&maxHorn>.25f&&maxKey>.25f&&maxSpeed>.25f&&maxBrake>.1f&&maxLight>.1f;
            player.rideControls=default;
            if(bike)bike.StopControls();
            Debug.Log($"CYCLE PLAY horn={maxHorn:F2} key={maxKey:F2} speed={maxSpeed:F2} brake={maxBrake:F2} glow={maxLight:F2} pass={bikeChecks}");
            Destroy(tap);Application.Quit(bikeChecks?0:1);
        }
    }
}
