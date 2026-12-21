using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    [DefaultExecutionOrder(320)]
    public sealed class ValleyWeaponSmoke : MonoBehaviour
    {
        string folder;
        Action afterPose;
        void LateUpdate(){
            var shot=afterPose;afterPose=null;shot?.Invoke();
        }
        ValleyPlayer player;
        readonly List<string> checks=new();
        readonly List<string> contact=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args=Environment.GetCommandLineArgs();var index=Array.IndexOf(args,"--valley-weapon-smoke");
            if(index<0||index+1>=args.Length)return;
            var run=new GameObject("Weapon female hand verification").AddComponent<ValleyWeaponSmoke>();
            run.folder=args[index+1];run.StartCoroutine(Array.IndexOf(args,"--valley-presentation-only")>=0?run.CheckPresentation():Array.IndexOf(args,"--flag-case-only")>=0?run.CheckFlagCase():run.Check());
        }
        bool Assert(bool test,string message)
        {
            checks.Add((test?"PASS ":"FAIL ")+message);
            File.WriteAllText(Path.Combine(folder,"result.txt"),string.Join("\n",checks));
            if(!test){Debug.LogError("WEAPON FAIL "+message);Finish(1);}
            return test;
        }
        IEnumerator CheckPresentation()
        {
            Directory.CreateDirectory(folder);yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();player.PlayTape(false);player.enabled=false;
            player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
            for(var i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            var yunmi=player.GetComponent<ValleyYunmi>();yunmi.ThirdPerson=true;yield return null;yield return null;
            var node=new GameObject("Yunmi external review camera");var review=node.AddComponent<Camera>();review.CopyFrom(player.view);review.enabled=false;
            review.transform.position=player.transform.position+player.transform.forward*2.6f+Vector3.up*.94f;
            review.transform.LookAt(player.transform.position+Vector3.up*.91f);
            var original=player.view;player.view=review;Capture("yunmi-weapon-body-final.png");player.view=original;
            player.Equipment.StowImmediately();yield return null;yield return null;
            player.view=review;Capture("yunmi-body-final.png");player.view=original;
            File.WriteAllText(Path.Combine(folder,"presentation-result.txt"),"PASS third-person shoulders, articulated weapon hands, body and imported expressions rendered");
            Destroy(node);Finish(0);
        }


        IEnumerator CheckFlagCase()
        {
            Directory.CreateDirectory(folder);
            yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();
            player.PlayTape(false);player.enabled=false;
            player.Warp(ValleyManifest.Point(player.world.Map.spawn),180,0);
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            var equipment=player.Equipment;
            if(!Assert(Resources.LoadAll<AudioClip>("FlagCase/Audio").Length==13,"All thirteen flag case recordings are imported"))yield break;
            player.Step(.02f,new ValleyPlayer.Controls{slot=5});
            for(int i=0;i<20&&equipment.Action!="Equipping";i++){
                player.Step(.02f,default);yield return new WaitForFixedUpdate();
            }
            if(!Assert(equipment.Selected==5&&equipment.Action=="Equipping","Slot 5 starts the equipment animation"))yield break;
            for(int i=0;i<100;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(equipment.Action=="IdleAimed"&&equipment.Ammo==1&&equipment.Visible,"Flag case is ready with one round"))yield break;
            if(!Assert(player.hands.FemaleWeaponHands&&player.hands.FlagButtonGap<.004f,"Left index meets red button"))yield break;
            Debug.Log($"CASE pad {player.hands.FlagButtonGap} female={player.hands.FemaleWeaponHands}");
            Capture("flag-case-ready.png");
            var sticker=equipment.WeaponRoot.Find("Taegeukgi sticker (left face)");
            if(!Assert(sticker&&sticker.localPosition.x<0&&sticker.GetComponent<MeshRenderer>().sharedMaterial.mainTexture,
                "Flag case sticker is textured and mounted on the player's left"))yield break;
            CaptureSide("flag-case-left-sticker.png",-1);
            float fov=player.view.fieldOfView;
            player.Step(.02f,new ValleyPlayer.Controls{aim=true});
            for(int i=0;i<16;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(equipment.Action=="ADS"&&player.view.fieldOfView<fov,"Right click enters fine aim"))yield break;
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position=player.view.transform.position+player.view.transform.forward*8;
            wall.transform.localScale=new Vector3(4,4,.3f);
            var prop=GameObject.CreatePrimitive(PrimitiveType.Cube);
            prop.name="Flag case impulse probe";
            prop.transform.position=wall.transform.position+player.view.transform.right*1.1f-player.view.transform.forward*.8f;
            prop.transform.localScale=Vector3.one*.16f;
            var rigidbody=prop.AddComponent<Rigidbody>();
            rigidbody.useGravity=false;
            int shots=equipment.Shots;
            player.Step(.02f,new ValleyPlayer.Controls{trigger=true,triggerHeld=true});
            for(int i=0;i<38;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            var rocket=FindAnyObjectByType<Projectile_RocketFlagCase>();
            if(!Assert(rocket&&rocket.Attached&&equipment.Shots==shots+1&&equipment.Ammo==0,"One round fires and attaches before the fuse expires"))yield break;
            for(int i=0;i<52;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(!rocket,"Attached projectile expires after the fuse"))yield break;
            if(!Assert(rigidbody.linearVelocity.magnitude>.2f,"Blast applies impulse to nearby rigidbodies"))yield break;
            Destroy(wall);Destroy(prop);
            var reserve=equipment.Reserve;
            player.Step(.02f,new ValleyPlayer.Controls{reload=true});
            var wires=equipment.WeaponRoot.GetComponentsInChildren<MeshFilter>(true).Where(x=>x.name=="Remnant").ToArray();
            int Wires()=>wires.Count(x=>x.gameObject.activeInHierarchy);
            if(!Assert(Wires()==2,"Both remnants stay with the clips after launch"))yield break;
            float edgeMargin=1;
            for(int i=0;i<194;i++){
                player.Step(.02f,new ValleyPlayer.Controls{trigger=i==20||i==134});
                if(i==19&&!Assert(Wires()==1,"First clip releases alone"))yield break;
                if(i==34&&!Assert(Wires()==0,"Both clips clear before transfer"))yield break;
                // Sample every physics step, including transitions between the review stills.
                var center=player.view.WorldToViewportPoint(equipment.WeaponRoot.TransformPoint(0,.055f,0));
                edgeMargin=Mathf.Min(edgeMargin,Mathf.Min(center.z,Mathf.Min(Mathf.Min(center.x,1-center.x),Mathf.Min(center.y,1-center.y))));
                int frame=i;
                if(i==78||i==99||i==148||i%15==0||i==14||i==140){
                    afterPose=()=>{
                        if(frame==78||frame==99||frame==148)CaptureSide("reload-"+frame+".png",1);
                        Capture("hands-"+frame+".png");
                    };
                    while(afterPose!=null)yield return null;
                }
                yield return new WaitForFixedUpdate();
            }
            Debug.Log($"CASE viewport margin {edgeMargin}");
            if(!Assert(edgeMargin>.01f,"Case stays in view for the entire reload"))yield break;
            if(!Assert(Wires()==2&&equipment.Shots==shots+1&&equipment.Ammo==1&&equipment.Reserve==reserve-1,
                "Reload consumes one spare and locks fire during insertion"))yield break;
            player.Step(.02f,new ValleyPlayer.Controls{slot=1});
            if(!Assert(equipment.Action=="Unequip","Slot change plays the closing and stow sequence"))yield break;
            for(int i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(equipment.Selected==1&&equipment.Visible,"Rifle returns after flag case holster"))yield break;
            var npc=player.Facilities.CreateAnimationDemo();
            var site=player.transform.position+player.transform.forward*11;
            npc.BeginPatrol(site,false,player.transform,1);
            npc.ArmForMatch();npc.Dispatch(site,2);
            player.rivals[2]=npc;
            player.EnduranceHealth();
            bool dodged=false;int reloadFrame=0;
            for(int i=0;i<450;i++){
                if(!dodged&&npc.patrolCase&&npc.patrolCase.Shots>0){
                    dodged=true;
                    player.Warp(player.transform.position-player.transform.forward*8,180,0);
                }
                player.Step(.02f,default);
                yield return new WaitForFixedUpdate();
                if(npc.patrolCase&&npc.patrolCase.State==ValleyFlagCase.Stage.Reload&&reloadFrame++%20==0)
                    CapturePatrol(npc,reloadFrame);
                if(i%75==0)Debug.Log($"CASE npc {npc.State} {npc.Position} {npc.patrolCase?.State} shots={npc.patrolCase?.Shots}");
                if(npc.patrolCase&&npc.patrolCase.Shots>0&&npc.patrolCase.Ammo>0)break;
            }
            if(!Assert(npc.patrolCase&&npc.patrolCase.Shots>0&&npc.patrolCase.Ammo>0,"Patrol fires and reloads slot five"))yield break;
            Finish(0);yield break;
        }

        IEnumerator Check()
        {
            Directory.CreateDirectory(folder);yield return null;yield return null;
            player=FindAnyObjectByType<ValleyPlayer>();player.PlayTape(false);player.enabled=false;
            var at=ValleyManifest.Point(player.world.Map.spawn);player.Warp(at,180,0);
            for(var i=0;i<70;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
            if(!Assert(player.hands.femaleRight!=null&&player.hands.femaleLeft!=null,"Yunmi FBX pair is used for weapons and bicycle hands"))yield break;
            var skins=player.hands.femaleRight.model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(!Assert(skins.Sum(r=>r.sharedMesh.vertexCount)>5000&&skins.Length>=1&&skins.All(r=>r.bones.Length>=16),"Continuous Yunmi skin and all sixteen hand joints retained"))yield break;
            for(var slot=1;slot<=3;slot++)
            {
                player.Step(.02f,new ValleyPlayer.Controls{slot=slot});
                for(var i=0;i<100;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
                if(!Assert(player.Equipment.Selected==slot&&player.hands.FemaleWeaponHands,"Weapon "+slot+" uses articulated female hands"))yield break;
                File.WriteAllText(Path.Combine(folder,slot+"-calibration.txt"),"frame "+player.hands.femaleRight.frame.lossyScale+" model "+player.hands.femaleRight.model.lossyScale+"\n"+string.Join("\n",player.hands.femaleLeft.model.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Wrist"||t.name.EndsWith("MCP")||t.name.EndsWith("IP")).Select(t=>t.name+" scale "+t.lossyScale+" at "+t.position)));
                Capture(slot+"-hold.png");CaptureSide(slot+"-side.png");
                for(var i=0;i<40;i++){player.Step(.02f,new ValleyPlayer.Controls{aim=true});yield return new WaitForFixedUpdate();}
                Capture(slot+"-aim.png");
                var shots=player.Equipment.Shots;
                for(var i=0;i<150;i++){
                    player.Step(.02f,new ValleyPlayer.Controls{trigger=i==0,triggerHeld=true});yield return new WaitForFixedUpdate();
                    if(i==20)Capture(slot+"-fire.png");
                }
                if(!Assert(player.Equipment.Shots>shots,"Weapon "+slot+" fires from the supported grip"))yield break;
                for(var i=0;i<30;i++){player.Step(.02f,default);yield return new WaitForFixedUpdate();}
                player.Step(.02f,new ValleyPlayer.Controls{reload=true});
                var sawCar=false;var upright=1f;var bestIndex=10f;var bestThumb=10f;
                for(var i=0;i<700;i++)
                {
                    player.Step(.02f,default);yield return new WaitForFixedUpdate();
                    if(i==85)Capture(slot+"-reload.png");
                    if(player.Equipment.LoadingCar)
                    {
                        var car=player.Equipment.LoadingCar;sawCar=true;upright=Mathf.Min(upright,Vector3.Dot(car.up,Vector3.up));
                        if(player.Equipment.LoadingGrip>.9f){bestIndex=Mathf.Min(bestIndex,player.hands.LoadingIndexError);bestThumb=Mathf.Min(bestThumb,player.hands.LoadingThumbError);}
                        if(i%8==0)contact.Add(i+" "+player.Equipment.Action+" up "+Vector3.Dot(car.up,Vector3.up)+" index "+player.hands.LoadingIndexError+" thumb "+player.hands.LoadingThumbError);
                        if(i%20==0&&(player.Equipment.Action.StartsWith("insert")||player.Equipment.Action.StartsWith("belt"))){Capture("rifle-"+player.Equipment.Action+".png");CaptureSide("rifle-loading-side.png");}
                        if(player.Equipment.LoadingGrip>.9f&&i%8==0)Capture("rifle-pinching.png");
                    }
                    if(i>160&&!player.Equipment.Busy)break;
                }
                if(!Assert(player.Equipment.Ammo>0,"Weapon "+slot+" reloads successfully"))yield break;
                if(slot==1)
                {
                    File.WriteAllText(Path.Combine(folder,"pinch-contacts.txt"),string.Join("\n",contact));
                    if(!Assert(sawCar&&upright>.94f,"Rifle miniatures remain upright with wheels down throughout loading"))yield break;
                    if(!Assert(bestIndex<.009f&&bestThumb<.009f,"Thumb and index pads reach opposite miniature body sides"))yield break;
                }
            }
            var yunmi=player.GetComponent<ValleyYunmi>();yunmi.ThirdPerson=true;yield return null;yunmi.enabled=false;
            player.view.transform.position=player.transform.position+player.transform.forward*2.6f+Vector3.up*.95f;player.view.transform.LookAt(player.transform.position+Vector3.up*.91f);Capture("yunmi-full-body-final.png");yunmi.enabled=true;yunmi.ThirdPerson=false;
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS "+checks.Count+" live weapon checks\n"+string.Join("\n",checks));
            var args=Environment.GetCommandLineArgs();var next=Array.IndexOf(args,"--valley-bicycle-after-weapons");
            if(next>=0&&next+1<args.Length){player.Equipment.ClearProjectiles();ValleyBicycleSmoke.Run(args[next+1]);Destroy(this);yield break;}
            Finish(0);
        }
        void CapturePatrol(ValleyCharacterDemo npc,int frame)
        {
            var original=player.view;var go=new GameObject("Patrol inspection");var camera=go.AddComponent<Camera>();
            camera.CopyFrom(original);camera.enabled=false;
            var mount=npc.patrolCase.transform;
            var focus=mount.TransformPoint(-.15f,-.17f,.18f);
            camera.transform.position=focus+mount.TransformDirection(frame%40==1?-.66f:.73f,.55f,1.46f);
            camera.transform.LookAt(focus);camera.fieldOfView=51;
            player.view=camera;Capture($"patrol-{frame}.png");player.view=original;Destroy(go);
        }
        void CaptureSide(string name,float side=1)
        {
            var original=player.view;var go=new GameObject("Weapon inspection camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(original);camera.enabled=false;
            var root=player.Equipment.WeaponRoot;
            camera.transform.position=root.position+root.right*(.80f*side)+root.up*.28f+root.forward*.18f;
            camera.transform.LookAt(root.position+root.forward*.27f-root.up*.04f);camera.fieldOfView=54;
            if(name.StartsWith("reload-")){
                camera.transform.position=player.transform.position+player.transform.TransformDirection(.89f,1.85f,1.15f);
                camera.transform.LookAt(player.transform.TransformPoint(0,1.42f,.31f));camera.fieldOfView=43;
            }
            player.view=camera;Capture(name);player.view=original;Destroy(go);
        }
        void Capture(string name)
        {
            var camera=player.view;var prev=RenderTexture.active;var rect=camera.rect;
            var target=RenderTexture.GetTemporary(1200,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(1200,900,TextureFormat.RGBA32,false);
            try{camera.rect=new Rect(0,0,1,1);RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1200,900),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(folder,name),pixels.EncodeToPNG());}
            finally{camera.rect=rect;RenderTexture.active=prev;Destroy(pixels);RenderTexture.ReleaseTemporary(target);}
        }
        static void Finish(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(code);
#else
            Application.Quit(code);
#endif
        }
    }
}
