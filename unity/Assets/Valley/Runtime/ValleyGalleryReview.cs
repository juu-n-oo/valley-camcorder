using System.Collections;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Invoked only by --block-review --gallery-review. The survey
        // checks both mesh openings and the registered tread heights.
        IEnumerator ReviewGallery(string folder){
            bool pass=true;
            int total=0,supported=0,metal=0,open=0,clear=0;
            bool Ray(Vector3 o,Vector3 d,float m,out RaycastHit hit)=>
                Physics.Raycast(o,d,out hit,m,player.interactionMask,QueryTriggerInteraction.Ignore);
            foreach(var a in ValleyTower.All){
                if(a.layout!="gallery")continue;
                var front=a.turn*Vector3.forward;
                var right=a.turn*Vector3.right;
                for(int f=2;f<=a.top;f++)for(int sign=-1;sign<=1;sign+=2){
                    var edge=ValleyGallery.Edge(a,f,sign);
                    total++;
                    for(int k=0;k<3;k++){
                        var p=edge-front*(1.133f-k*.271f);
                        if(Ray(p+Vector3.up,Vector3.down,1.1f,out var foot)&&
                            Mathf.Abs(foot.point.y-p.y-.16f*(k+1))<.004f&&foot.normal.y>.98f)supported++;
                    }
                    var low=edge+Vector3.up*.67f-front*.43f;
                    if(!Ray(low,front,.7f,out _))open++;
                    if(Ray(low+right*.0645f,front,.7f,out var bar)&&
                        bar.collider.name.StartsWith("Balustrade "))metal++;
                    var rest=ValleyGallery.Stand(a,f,sign);
                    if(ValleyGallery.Braced(rest,front)&&!Ray(rest+Vector3.up*.91f,
                        (front-Vector3.up*.34f).normalized,1.6f,out _))clear++;
                }
            }
            pass&=total>0&&supported==total*3&&metal==total&&open==total&&clear==total;
            Debug.Log($"GALLERY CHECK count={total} treads={supported} guards={metal} openings={open} sights={clear} pass={pass}");

            var end=new WaitForEndOfFrame();
            var sky=player.GetComponent<ValleyWeather>();
            sky.SetSky(ValleyWeather.Sky.Fair);
            var hall=ValleyTower.Find(317);
            var facing=hall.turn*Vector3.forward;

            var gear=player.Equipment;
            for(int i=0;i<2;i++){
                int side=i==0?-1:1,level=i==0?5:hall.top;
                var stand=ValleyGallery.Stand(hall,level,side);
                var start=ValleyGallery.RunIn(hall,level,side);
                player.rideControls=default;
                player.Warp(start,hall.yaw,31);
                player.BenchBegin(27);
                player.rideControls=new ValleyPlayer.Controls{slot=27};
                yield return null;
                player.rideControls=default;
                yield return new WaitForSeconds(1.3f);
                yield return end;SaveIndexFrame(folder,"Gallery-"+level+"-Steps",null);
                for(float seconds=0;seconds<3.2f;seconds+=Time.deltaTime){
                    float gap=Vector3.Dot(stand-player.transform.position,facing);
                    if(gap<.03f)break;
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up*.5f};
                    yield return null;
                }
                player.rideControls=default;
                yield return new WaitForSeconds(.43f);
                var feet=player.transform.position;
                var at=feet-start;
                bool raised=Mathf.Abs(at.y-ValleyGallery.Height)<.045f&&
                    ValleyGallery.Braced(feet,facing);
                yield return end;SaveIndexFrame(folder,"Gallery-"+level+"-Over",null);
                for(float seconds=0;seconds<1.4f;seconds+=Time.deltaTime){
                    float pitch=14-player.LookElevation;
                    player.rideControls=new ValleyPlayer.Controls{
                        aim=seconds==0,look=new Vector2(0,-Mathf.Clamp(pitch,-5,5)/2.07f)};
                    yield return null;
                }
                yield return end;SaveIndexFrame(folder,"Gallery-"+level+"-Scope",null);
                var eye=player.view.transform;
                var muzzle=gear.CarryEnd;
                bool free=!Ray(eye.position,(muzzle-eye.position).normalized,
                    Vector3.Distance(eye.position,muzzle),out var wall);
                bool aimed=gear.Selected==27&&gear.Aim>.97f&&gear.GunBrace<.7f&&free;
                Debug.Log($"GALLERY SIGHT id={gear.Selected} aim={gear.Aim:F3} brace={gear.GunBrace:F2} loaded={gear.Ammo} clear={free}");
                int ammo=gear.Ammo;
                player.rideControls=new ValleyPlayer.Controls{trigger=true,triggerHeld=true};
                yield return null;
                player.rideControls=default;
                yield return new WaitForSeconds(.44f);
                bool fired=gear.Ammo==ammo-1;
                for(float seconds=0;seconds<1.2f;seconds+=Time.deltaTime){
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.up};
                    yield return null;
                }
                player.rideControls=default;
                var delta=player.transform.position-start;
                float travel=Vector3.Dot(delta,facing);
                bool safe=travel>1.25f&&travel<1.68f&&Mathf.Abs(delta.y-ValleyGallery.Height)<.04f;
                pass&=raised&&aimed&&fired&&safe;
                Debug.Log($"GALLERY WALK floor={level} height={at.y:F3} depth={travel:F3} raised={raised} aimed={aimed} fired={fired} clear={free} obstruction={wall.collider?.name} safe={safe} pass={pass}");
                for(float seconds=0;seconds<2.8f;seconds+=Time.deltaTime){
                    if(Vector3.Dot(player.transform.position-start,facing)<-.054f)break;
                    player.rideControls=new ValleyPlayer.Controls{move=Vector2.down*.55f};
                    yield return null;
                }
                player.rideControls=default;yield return new WaitForSeconds(.36f);
                pass&=Mathf.Abs(player.transform.position.y-start.y)<.04f;
            }
            Debug.Log($"GALLERY RESULT pass={pass}");
            Application.Quit(pass?0:1);
        }
    }
}
