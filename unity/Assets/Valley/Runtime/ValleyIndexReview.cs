using System.Collections;
using System.IO;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Run only in a separate validation process, using the normal scene and UI.
        IEnumerator ReviewIndex(string folder){
            yield return null;
            yield return null;
            bool settings=true;
            foreach(var p in new[]{Page.Title,Page.Options,Page.Single,Page.Battle,Page.Maps,Page.Player,Page.Vehicles,Page.Bicycle}){
                Open(p);
                for(int n=0;n<4;n++)yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,p.ToString(),null);
                if(preview!=null)SaveIndexFrame(folder,p+"-model",preview.image);
                if(p==Page.Options){
                    for(int i=0;i<3;i++)AdjustOptions(new Vector2(440,195+i*59),true,false);
                    SelectGraphicsPreset(3);
                    float ultra=pipeline.renderScale;
                    SelectGraphicsPreset(0);
                    settings=pipeline&&ultra>pipeline.renderScale&&pipeline.shadowDistance<baseShadowDistance&&
                        Mathf.Approximately(AudioListener.volume,.25f)&&Mathf.Approximately(brightness,.8f)&&
                        Mathf.Approximately(player.mouseGain,.8125f);
                    Debug.Log($"OPTIONS {settings} sound={AudioListener.volume} brightness={brightness} mouse={player.mouseGain} scale={pipeline.renderScale}");
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Adjusted",null);
                    SelectGraphicsPreset(2);
                    AudioListener.volume=brightness=player.mouseGain=1;
                }
                if(p==Page.Player){
                    category=9;styleGroup=10;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Armor",null);
                    category=8;styleGroup=0;
                    IndexFit.Clothes[1]=4;
                    IndexFit.Clothes[3]=2;
                    IndexFit.Clothes[7]=1;
                    IndexFit.Clothes[8]=3;
                    preview.Dress();preview.Turn(42,-12);
                    player.GetComponent<ValleyNajin>().Redress();
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Outfit",preview.image);
                }
                if(p==Page.Bicycle){
                    preview.Turn(38);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"Clamp",preview.image);
                    for(int j=0;j<9;j++)IndexFit.Cycle[j]=1;
                    displayBike.ApplyFinish();
                    Open(Page.Bicycle);
                    preview.Turn(-56);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    SaveIndexFrame(folder,"CycleFinish",preview.image);
                }
            }
            Open(Page.Battle);
            player.StartValley(false);
            for(int n=0;n<20;n++)yield return null;
            bool pass=settings&&player.StrategicView&&player.StrategicView.Active&&
                displayBike.Part("basket").GetComponentInChildren<BoxCollider>(true)&&
                player.GetComponent<ValleyNajin>()&&player.gadgets.Length==5;
            var map=player.StrategicView;
            foreach(string id in new[]{"A","B","C","D","E"})
                pass&=!map.Choose(id,true)&&!map.Choose(id,false)&&!map.Select(id);
            pass&=map.Choose("NE HQ",false)&&map.Choose("SW HQ",false);
            SetupFromMap(false);
            yield return null;
            Back();
            string hq=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--north-east")>=0?"NE HQ":"SW HQ";
            yield return new WaitForEndOfFrame();
            pass&=map.Choose(hq,false)&&map.PickCycle(map.CycleCenter(hq));
            SetupFromMap(true);
            preview.Turn(30,21);
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Rotate",null);
            Back();
            yield return null;
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Overview",null);
            bool launched=map.Deploy();
            var deadline=Time.realtimeSinceStartup+28;
            bool chase=false;
            var start=Vector3.zero;
            while(launched&&map.Active&&Time.realtimeSinceStartup<deadline){
                yield return new WaitForEndOfFrame();
                if(!map.Riding)continue;
                if(start==Vector3.zero)start=player.transform.position;
                if(!chase&&Vector3.Distance(start,player.transform.position)>5){
                    SaveIndexFrame(folder,"Chase",null);chase=true;
                }
            }
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Arrival",null);
            Debug.Log($"DEPLOY setup={pass} launched={launched} chase={chase} bike={player.Bicycle} SW={player.AvailableCycles("SW HQ")} NE={player.AvailableCycles("NE HQ")}");
            pass&=launched&&chase&&!map.Active&&player.Bicycle&&!player.GetComponent<ValleyYunmi>().ThirdPerson&&player.AvailableCycles(hq)==4;
            pass&=map.Home==hq&&map.CanSpawn(hq)&&!map.CanSpawn(map.EnemyHome)&&map.CanSpawn(map.EnemyHome,true);
            // Isolate the exhaust visually without detonating a projectile on the route.
            var sample=new GameObject("Exhaust review").AddComponent<Projectile_RocketFlagCase>();
            sample.enabled=false;
            sample.transform.SetPositionAndRotation(view.transform.TransformPoint(-1,.05f,2.3f),view.transform.rotation);
            sample.Launch(player,Vector3.forward*10,1,1,0,0,0);
            for(int n=0;n<8;n++){
                sample.transform.position=view.transform.TransformPoint(-1+n*.32f,.05f+n*.08f,2.3f+n*.45f);
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Exhaust",null);
            Destroy(sample.gameObject);
            float gain=player.mouseGain;
            float before=player.BikeLook;
            player.mouseGain=.5f;
            player.Step(.016f,new ValleyPlayer.Controls{look=Vector2.right});
            float slow=Mathf.DeltaAngle(before,player.BikeLook);
            before=player.BikeLook;
            player.mouseGain=2;
            player.Step(.016f,new ValleyPlayer.Controls{look=Vector2.right});
            float fast=Mathf.DeltaAngle(before,player.BikeLook);
            player.mouseGain=gain;
            pass&=slow>0&&Mathf.Abs(fast-4*slow)<.001f;
            Debug.Log($"LOOK slow={slow} fast={fast}");
            // Isolate detection from terrain occlusion with a clear approach above the HQ.
            var scout=player.Facilities.CreateAnimationDemo();
            Physics.SyncTransforms();
            var contact=player.transform.position;
            for(int i=0;i<36;i++){
                contact=player.transform.position+Quaternion.Euler(0,10*i,0)*Vector3.left*65+Vector3.up*28;
                if(!Physics.Linecast(contact+Vector3.up*1.24f,player.GameCentre,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    hit.collider.GetComponentInParent<ValleyPlayer>()==player)break;
            }
            scout.BeginPatrol(contact,false,player.transform,1);
            scout.enabled=false;scout.ArmForMatch();scout.Dispatch(contact,0);
            Physics.SyncTransforms();
            for(int tick=0;tick<36&&scout.Throws==0;tick++){
                scout.AdvancePatrol(.02f);
                if(tick==0)Debug.Log($"CONTACT first={scout.State} sight={scout.ReviewReport(player.transform.position)} swimming={scout.Swimming}");
            }
            int fired=scout.Throws;
            scout.AdvancePatrol(.02f);
            Debug.Log($"CONTACT range={Vector3.Distance(contact,player.transform.position)} fired={fired} next={scout.State}");
            pass&=fired>0&&scout.State==ValleyCharacterDemo.MatchState.Chase;
            scout.gameObject.SetActive(false);Destroy(scout.gameObject);
            var reserve=player.AvailableCycles(map.EnemyHome);
            var testSite=player.ReservePoint(map.EnemyHome);
            var testBike=player.IssueCycle(map.EnemyHome,testSite,Vector3.forward,true);
            if(testBike){
                testBike.Part("frame").Hit(9999,testSite,Vector3.right);
                player.FleetTick(.01f);
                player.FleetTick(59);
                pass&=player.AvailableCycles(map.EnemyHome)==reserve-1;
                player.FleetTick(1);
                pass&=player.AvailableCycles(map.EnemyHome)==reserve;
            }else pass=false;
            Debug.Log($"RESERVE {reserve} after 60s {player.AvailableCycles(map.EnemyHome)} verified={pass}");
            player.Encounters(26);
            var goals=new System.Collections.Generic.HashSet<Vector3>();
            int riders=0;
            foreach(var n in player.rivals)if(n&&n.raidGoal.HasValue){
                goals.Add(n.raidGoal.Value);
                if(n.patrolBike)riders++;
            }
            var actor=new GameObject("Capture probe").transform;
            actor.position=map.MarkerFor("A");
            map.SetParticipant(actor,false,true);
            map.Advance(35);
            int response=0,lead=0;
            foreach(var n in player.rivals)if(n&&n.retake&&n.raidGoal==actor.position){
                response++;if(n.patrolBike)lead++;
            }
            Debug.Log($"RAID goals={goals.Count} riders={riders} response={response} lead={lead} home={hq}");
            pass&=goals.Count==5&&riders>=2&&response>=6&&lead==riders&&map.CanSpawn("A");
            map.SetParticipant(actor,true,true);
            map.Advance(35);
            pass&=!map.Retaking&&map.CanSpawn("A",true);
            map.SetParticipant(actor,true,false);Destroy(actor.gameObject);
            var point=map.Score("A");
            point.balance=point.owner=0;
            pass&=!map.CanSpawn("A");
            point.Step(true,false,1);pass&=map.CanSpawn("A");
            point.Step(false,true,1);pass&=!map.CanSpawn("A");
            point.Step(false,true,1);pass&=!map.CanSpawn("A")&&map.CanSpawn("A",true);
            map.Score("C").Step(true,false,1);
            map.ReturnAfterDeath();map.Advance(5);
            pass&=!map.Choose("A",false)&&!map.Choose("B",false)&&!map.Choose(map.EnemyHome,true)
                &&!map.Choose(map.EnemyHome,false)&&map.Choose(hq,true)&&map.Choose("C",false);
            yield return null;
            yield return new WaitForEndOfFrame();
            pass&=map.PickCycle(map.CycleCenter(hq))&&!map.PickCycle(map.CycleCenter(map.EnemyHome));
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Respawn",null);
            IndexFit.Clothes[10]=2;
            pass&=IndexFit.ArmoredHit(20)==12;
            var doll=new GameObject("Check fall").AddComponent<ValleyRiderRagdoll>();
            doll.Begin(player,null,Vector3.zero);
            bool tank=false,cap=false,shirt=false;
            var block=new MaterialPropertyBlock();
            foreach(var r in doll.GetComponentsInChildren<Renderer>(true)){
                if(r.name=="Najin shirt"){
                    r.GetPropertyBlock(block);
                    shirt=block.GetColor("_BaseColor")==IndexFit.Paint[4];
                }
                if(r.name=="Index 3"&&r.enabled)cap=true;
                if(r is SkinnedMeshRenderer skin){
                    int morph=skin.sharedMesh.GetBlendShapeIndex("Uncovered shoulder");
                    if(morph>=0&&skin.GetBlendShapeWeight(morph)>99)tank=true;
                }
            }
            Debug.Log($"FALL shirt={shirt} tank={tank} cap={cap} prior={pass}");
            pass&=tank&&cap&&shirt;
            Destroy(doll.gameObject);

            var probe=player.Facilities.CreateAnimationDemo();
            probe.BeginPatrol(player.transform.position+Vector3.up*6,false,player.transform,1);
            probe.ArmForMatch();
            var target=probe.GetComponentInChildren<CapsuleCollider>();
            for(int i=1;i<=3;i++){
                probe.ToyContact(probe.Position+Vector3.up*1.75f,Vector3.forward,50,target);
                Debug.Log($"HEAD hit={i} health={probe.Health}");
                pass&=probe.Health==Mathf.Max(0,100-38*i);
            }
            Destroy(probe.gameObject);
            var torso=player.Facilities.CreateAnimationDemo();
            torso.BeginPatrol(player.transform.position+Vector3.up*10,false,player.transform,1);
            torso.ArmForMatch();
            for(int i=1;i<=6;i++){
                torso.ToyContact(torso.Position+Vector3.up*1.2f,Vector3.forward,50);
                pass&=torso.Health==Mathf.Max(0,100-18*i);
            }
            Debug.Log($"TORSO health={torso.Health} prior={pass}");
            Destroy(torso.gameObject);
            var armor=new SchoolLook{helmet=1};
            armor.Reset();
            pass&=armor.Reduce(0,38)<38&&armor.Reduce(1,18)==18;
            var rocket=new GameObject("Smoke test").AddComponent<Projectile_RocketFlagCase>();
            rocket.transform.position=player.transform.position+Vector3.up*10;
            rocket.Launch(player,Vector3.forward*10,1,1,0,0,0);
            var particles=rocket.GetComponentInChildren<ParticleSystem>();
            var smoke=particles.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            pass&=smoke.shader==Resources.Load<Shader>("ValleyEffects/Atmosphere")&&smoke.shader.isSupported
                &&smoke.GetFloat("_Mode")==2&&particles.main.startColor.colorMin.g>.5f;
            Debug.Log($"SMOKE {smoke.shader.name} supported={smoke.shader.isSupported} final={pass}");
            Destroy(rocket.gameObject);
            File.WriteAllText(Path.Combine(folder,"index.txt"),pass?"PASS":"FAIL");
            Application.Quit(pass?0:1);
        }
        static void SaveIndexFrame(string folder,string name,RenderTexture target){
            var old=RenderTexture.active;
            RenderTexture.active=target;
            Texture2D shot;
            if(target){
                shot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                shot.Apply();
            }else shot=ScreenCapture.CaptureScreenshotAsTexture();
            RenderTexture.active=old;
            if(!shot)return;
            File.WriteAllBytes(Path.Combine(folder,name+".png"),shot.EncodeToPNG());
            Destroy(shot);
        }
    }
}
