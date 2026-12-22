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
            foreach(var p in new[]{Page.Title,Page.Options,Page.Single,Page.Battle,Page.Maps,Page.Player,Page.Vehicles,Page.Bicycle}){
                Open(p);
                for(int n=0;n<4;n++)yield return null;
                yield return new WaitForEndOfFrame();
                SaveIndexFrame(folder,p.ToString(),null);
                if(preview!=null)SaveIndexFrame(folder,p+"-model",preview.image);
                if(p==Page.Player){
                    category=8;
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
            bool pass=player.StrategicView&&player.StrategicView.Active&&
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
            pass&=map.Choose(hq,true);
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
            var point=map.Score("A");
            pass&=!map.CanSpawn("A");
            point.Step(true,false,1);pass&=map.CanSpawn("A");
            point.Step(false,true,1);pass&=!map.CanSpawn("A");
            point.Step(false,true,1);pass&=!map.CanSpawn("A")&&map.CanSpawn("A",true);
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
            map.Score("C").Step(true,false,1);
            map.ReturnAfterDeath();map.Advance(5);
            pass&=!map.Choose("A",false)&&!map.Choose("B",false)&&!map.Choose(map.EnemyHome,true)
                &&!map.Choose(map.EnemyHome,false)&&map.Choose(hq,true)&&map.Choose("C",false);
            yield return null;
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(folder,"Respawn",null);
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
