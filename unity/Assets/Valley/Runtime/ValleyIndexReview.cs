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
                    preview.Dress();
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
                displayBike.Part("basket").GetComponentInChildren<BoxCollider>()&&
                player.GetComponent<ValleyNajin>()&&player.gadgets.Length==5;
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
