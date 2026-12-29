using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyHouseArmor
    {
        internal void ReviewRoad(int kind,float speed,float perspective){
            if(kind<0){ParkLoop();return;}
            RollingSound(speed,.77f,perspective,true,kind);
        }
        internal bool VerifyLoop(int model){
            // Check the straight return travel and both circular ends over
            // two full links of travel. The global min skirt is in shell space.
            float limit=model switch{1=>.470f,2=>.473f,3=>.476f,4=>.426f,_=>.472f};
            float maxReturn=0,minToe=10,shortest=10,longest=0,turnError=0;
            bool ok=fit!=null&&links.Count==Pins*2;
            for(int k=0;k<24;k++){
                leftRun=k*pinPitch/12;rightRun=-leftRun;LayBelts();
                for(int j=0;j<links.Count;j++){
                    var t=links[j];var p=t.localPosition;
                    var next=links[(j+1)%Pins+j/Pins*Pins].localPosition;
                    var distance=(p-next).magnitude;
                    shortest=Mathf.Min(shortest,distance);
                    longest=Mathf.Max(longest,distance);
                    var axis=new Vector3(p.x,returnRadius,Mathf.Clamp(p.z,rearSprocket,frontSprocket));
                    var radial=p-axis;
                    turnError=Mathf.Max(turnError,(radial+beltRadius*(t.localRotation*Vector3.up)).magnitude);
                    float bound=.055f*t.localScale.y*Mathf.Abs(Vector3.Dot(t.localRotation*Vector3.up,Vector3.up))+
                        .0745f*t.localScale.z*Mathf.Abs(Vector3.Dot(t.localRotation*Vector3.forward,Vector3.up));
                    maxReturn=Mathf.Max(maxReturn,p.y+bound);minToe=Mathf.Min(minToe,p.y-bound);
                }
            }
            ok&=turnError<.0001f&&minToe>-.012f&&minToe<.004f&&maxReturn<limit&&longest<=pinPitch+.0001f&&shortest>.90f*pinPitch;
            Debug.Log($"RAIL H{model} wheels={wheels.Count} top={maxReturn:F4} margin={limit-maxReturn:F4} toe={minToe:F4} radial={turnError:F6} pitch={shortest:F4}..{longest:F4} pass={ok}");
            return ok;
        }
    }

    public sealed partial class ValleyTape
    {
        IEnumerator ReviewRunningGear(ValleyHouseArmor entered,string folder){
            var origin=entered.transform.position;
            var fwd=entered.transform.forward;
            entered.Release();entered.gameObject.SetActive(false);Destroy(entered.gameObject);
            var cam=new GameObject("Bogies review").AddComponent<Camera>();
            cam.CopyFrom(player.view);cam.enabled=false;
            var rt=RenderTexture.GetTemporary(1280,832,24);
            cam.targetTexture=rt;cam.rect=new Rect(0,0,1,1);cam.aspect=1280f/832;
            cam.nearClipPlane=.019f;cam.fieldOfView=39;
            bool pass=true;
            var tap=player.view.gameObject.AddComponent<ValleyMixTap>();
            for(int model=1;model<=6;model++){
                var kit=new HouseKit();
                kit.Preset(model>5?1:model,model<=5);
                var item=ValleyHouseArmor.Spawn(player,origin,fwd,kit);
                item.ReviewDrive=true;
                item.RollingStart();
                yield return null;
                if(model<=5)pass&=item.VerifyLoop(model);
                for(int side=0;side<3;side++){
                    var pivot=item.transform.TransformPoint(side==2?.88f:0,side==1?.344f:.665f,-.03f);
                    var look=side switch{0=>new Vector3(-4.87f,1.24f,.75f),1=>new Vector3(4.15f,.24f,-2.34f),_=>new Vector3(2.48f,.083f,.18f)};
                    cam.transform.SetPositionAndRotation(pivot+item.transform.TransformVector(look),Quaternion.LookRotation(-item.transform.TransformDirection(look),item.transform.up));
                    cam.Render();SaveIndexFrame(folder,$"Rail-{model}-{side}",rt);
                }
                if(model==1||model==6){
                    tap.StartTap(12);
                    for(int k=0;k<6;k++){
                        float start=Time.time;
                        while(Time.time-start<1.5f){
                            item.ReviewRoad(k+2,2.8f+3.85f*(Time.time-start)/1.5f,k%2);
                            yield return null;
                        }
                    }
                    item.ReviewRoad(-1,0,0);
                    tap.Flush(System.IO.Path.Combine(folder,model==1?"Tracks.wav":"Rubber.wav"));
                    pass&=tap.HasSignal();
                }
                // Match a normal dismount so the controller, camera and equipment
                // are restored before the next session tick.
                item.Release();
                item.gameObject.SetActive(false);Destroy(item.gameObject);
                yield return null;
            }
            Destroy(tap);
            cam.targetTexture=null;Destroy(cam.gameObject);RenderTexture.ReleaseTemporary(rt);
            Debug.Log($"RAIL total pass={pass}");Application.Quit(pass?0:1);
        }
    }
}
