using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // A second instance of the regular menu lives in the very small first scene.
        // It has a camera but no dummy character, weapon, world or combat controller.
        bool homeOnly;
        bool preparing;
        bool FrontEnd=>homeOnly||preparing;
        static float prepared;
        internal static bool PreparingField=>carryingMenu&&!BattleRules.Has("--immediate-world")&&!BattleRules.Has("--valley-smoke");
        // Preparation checkpoints are also safe places to let the native
        // window pump another input, paint and update the progress strip.
        internal static bool PublishLoad(float fraction){
            if(!PreparingField)return false;
            prepared=fraction;
            return true;
        }
        AsyncOperation loadingWorld;
        ThreadPriority originalPriority;
        bool askedBattle,frontPainted,activating;
        float menuLook=1;
        float LookSpeed {
            get=>player?player.mouseGain:menuLook;
            set{if(player)player.mouseGain=value;else menuLook=value;}
        }
        static bool HomeScene=>(SceneUtility.GetScenePathByBuildIndex(0)??"").EndsWith("/ZulyHome.unity",System.StringComparison.Ordinal);
        // Only values survive the hand-off. Scene objects, paused simulation state
        // and references to preview cameras never cross the boundary.
        static bool carryingMenu,queuedBattle;
        static Page requestedPage;
        static int requestedTab;
        void StartHome(){
            originalPriority=Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority=ThreadPriority.Normal;
            FieldStartup.Stamp("homeCamera");
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            prepared=.44f;
            if(reviewOptions&&BattleRules.Has("--review-native")){
                Application.runInBackground=true;
                Debug.Log("REVIEW DISPLAY waiting");
            }
            if(reviewOptions&&BattleRules.Has("--opening-review")){
                homeChecks=true;
                StartCoroutine(OpeningReview(BattleRules.Param("--index-review")));
            }
            StartCoroutine(LoadWorld());
        }
        IEnumerator LoadWorld(){
            yield return null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            while(ValleyAssetDrive.ReadingArchive)yield return null;
#endif
            FieldStartup.Stamp("loadWorld");
            loadingWorld=SceneManager.LoadSceneAsync(1,LoadSceneMode.Single);
            loadingWorld.allowSceneActivation=false;
            while(loadingWorld.progress<.9f)yield return null;
            // Do not interrupt a drag, keyboard entry or click between mouse down/up.
            while(homeChecks||editNumber!=null||draggingOption>=0||(!reviewOptions&&Input.GetMouseButton(0)))yield return null;
            activating=true;
            if(page is Page.Options or Page.Display or Page.Optics)SaveOptions();
            if(page==Page.Match)SaveMatch();
            requestedPage=page;requestedTab=matchPage;queuedBattle=askedBattle;
            carryingMenu=true;
            FieldStartup.Stamp("loadReady");
            Application.backgroundLoadingPriority=originalPriority;
            loadingWorld.allowSceneActivation=true;
        }
        void ContinuePreparing(){
            preparing=PreparingField;
            if(!preparing)return;
            matchPage=requestedTab;
            page=requestedPage;
            askedBattle=queuedBattle;
        }
        IEnumerator ReviewAfterLoad(string directory){
            while(preparing)yield return null;
            yield return ReviewIndex(directory);
        }
        void TakeMenu(){
            if(!carryingMenu)return;
            carryingMenu=false;
            if(preparing){
                // The menu can still be edited during assembly. Respect the new
                // page, focus and button state, including a cancelled launch.
                preparing=queuedBattle=false;
                ShowStudio();
                if(askedBattle)StartCoroutine(LaunchAfterPaint());
                FieldStartup.Stamp("menuTransfer");
                return;
            }
            matchPage=requestedTab;
            Open(requestedPage);
            if(queuedBattle){queuedBattle=false;RequestBattle();}
            FieldStartup.Stamp("menuTransfer");
        }
        // Same button from the early front end and from the fully loaded map.
        // Present feedback before composing the district, which can take a frame
        // or longer even after the shared assets are resident.
        void RequestBattle(){
            if(askedBattle)return;
            askedBattle=true;
            FieldStartup.Stamp("battleRequested");
            if(!FrontEnd)StartCoroutine(LaunchAfterPaint());
        }
        IEnumerator LaunchAfterPaint(){
            if(ValleyBlock.Active)ValleyDistrictLibrary.Prepare();
            yield return null;
            yield return null;
            while(ValleyBlock.Active&&ValleyDistrictLibrary.Loading)yield return null;
            ClosePreview();
            player.StartValley(fullScreen);
            askedBattle=false;
        }
        void Waiting(Rect frame,string title){
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(frame.position,Quaternion.identity,
                new Vector3(frame.width/960,frame.height/720,1));
            Fill(new Rect(169,279,622,162),ValleyOsd.Shade);
            Caption(new Rect(172,300,616,50),title,29,paper);
            float amount=homeOnly?Mathf.Clamp01((loadingWorld?.progress??0)/.9f):1;
            if(!FrontEnd&&ValleyBlock.Active)amount=ValleyDistrictLibrary.Progress;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(homeOnly)amount=ValleyAssetDrive.Progress(amount);
#endif
            if(homeOnly)amount*=.44f;
            else if(preparing)amount=prepared;
            else if(ValleyBlock.Active)amount=.97f+.03f*amount;
            Fill(new Rect(219,379,522,8),tapeBlue);
            Fill(new Rect(219,379,Mathf.Max(3,522*amount),8),mint);
            if(pendingTap==null)WaitingInput();else MenuInput(WaitingInput);
            GUI.matrix=matrix;
        }
        void WaitingInput(){
            if(FrontEnd&&!activating&&Choice(new Rect(379,474,202,46),"BACK")){
                askedBattle=false;
                Open(Page.Battle);
            }
            if(FrontEnd&&!activating&&Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Escape){
                Event.current.Use();askedBattle=false;
                Open(Page.Battle);
            }
        }
        void HomeGui(){
            var matrix=GUI.matrix;
            try{
                TapeOsd.Jitter();
                var frame=CoverOutsideView();
                if(frame.width<10||frame.height<10)return;
                Styles(frame.height);
                Fill(frame,new Color(tapeBlue.r*brightness,tapeBlue.g*brightness,tapeBlue.b*brightness,1));
                Tracking(frame);
                if(askedBattle)Waiting(frame,"PREPARING BATTLE");
                else if(page is Page.Player or Page.Vehicles or Page.Bicycle)
                    Waiting(frame,page==Page.Player?"PREPARING PLAYER":"PREPARING VEHICLES");
                else{
                    bool enabled=GUI.enabled;
                    GUI.enabled=enabled&&!activating;
                    try{Menu(frame);}finally{GUI.enabled=enabled;}
                    if(!frontPainted&&Event.current.type==EventType.Repaint){
                        frontPainted=true;
                        FieldStartup.Stamp(homeOnly?"firstMenu":"fieldMenu");
                    }
                }
                TapeOsd.Dropouts();
            }finally{GUI.matrix=matrix;}
        }

        // The menu is opaque. Avoid drawing a complete 3-D level under it, but
        // restore the camera before it can be cloned by a survey or a reflection.
        bool blankMenu;
        int priorMask;
        CameraClearFlags priorClear;
        void HideCoveredWorld(){
            if(blankMenu||!player||!preparing&&!player.Paused||player.PlaybackStarted||InDeploymentSetup||
                player.StrategicView&&player.StrategicView.Active||
                !preparing&&reviewOptions&&!BattleRules.Has("--menu-speed")&&!BattleRules.Has("--opening-review"))return;
            priorMask=view.cullingMask;priorClear=view.clearFlags;blankMenu=true;
            view.cullingMask=0;view.clearFlags=CameraClearFlags.SolidColor;
        }
        void RestoreCoveredWorld(){
            if(!blankMenu)return;
            blankMenu=false;
            if(view){view.cullingMask=priorMask;view.clearFlags=priorClear;}
        }
    }
}
