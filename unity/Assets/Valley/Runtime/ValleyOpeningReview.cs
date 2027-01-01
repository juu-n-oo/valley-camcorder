using UnityEngine;
using System.Collections;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        bool homeChecks;
        static bool earlierLaunch;
        IEnumerator OpeningReview(string folder){
            Application.runInBackground=true;
            ruleFailures=0;
            yield return null;
            yield return null;
            // The native QA surface is attached from a separate process.
            double until=Time.realtimeSinceStartupAsDouble+24;
            while(!frontPainted&&Time.realtimeSinceStartupAsDouble<until)yield return null;
            RuleCheck(frontPainted&&homeOnly&&page==Page.Title,"early title");
            yield return MenuPhoto(folder,"Opening-01-Title");
            yield return ReviewTap(463,268);
            RuleCheck(page==Page.Single,"single");
            yield return ReviewTap(470,256);
            RuleCheck(page==Page.Battle,"custom");
            yield return ReviewTap(476,431);
            RuleCheck(page==Page.Match,"mode");
            yield return ReviewTap(147,165+(int)BattleKind.Sandbox*31);
            yield return ChangeNumber(1,"0");
            yield return ChangeNumber(4,"73");
            RuleCheck(BattleRules.Selection.mode==BattleKind.Sandbox&&
                BattleRules.Selection.minutes==73&&BattleRules.Selection.npcs==0,"early keys");
            yield return MenuPhoto(folder,"Opening-02-Rules");
            yield return ReviewTap(820,674);
            RuleCheck(page==Page.Battle,"back");
            yield return MenuPhoto(folder,"Opening-03-Battle");
            yield return ReviewTap(486,568);
            RuleCheck(askedBattle&&!activating,"start");
            yield return MenuPhoto(folder,"Opening-04-Waiting");
            yield return RuleKey(KeyCode.Escape);
            RuleCheck(!askedBattle&&page==Page.Battle,"cancel");
            yield return ReviewTap(486,568);
            yield return ReviewTap(480,496);
            RuleCheck(!askedBattle&&page==Page.Battle,"back button while waiting");
            yield return ReviewTap(486,568);
            RuleCheck(askedBattle,"early start again");
            earlierLaunch=askedBattle;
            homeChecks=false;
            yield return new WaitForSecondsRealtime(130);
            RuleCheck(false,"opening never handed off");
            EndHouseReview();
        }
        IEnumerator MenuTiming(string folder){
            ruleFailures=0;
            var end=new WaitForEndOfFrame();
            IEnumerator Tap(float x,float y,Page goal,string label,int run){
                yield return end;
                double start=Time.realtimeSinceStartupAsDouble;
                int from=Time.frameCount;
                yield return ReviewTap(x,y);
                yield return end;
                double duration=1000*(Time.realtimeSinceStartupAsDouble-start);
                Debug.Log($"MENU INPUT run={run} label={label} ms={duration:F2} frames={Time.frameCount-from} page={page}");
                RuleCheck(page==goal,label);
            }
            IEnumerator Studio(string label,int run){
                if(preview==null){RuleCheck(false,label+" missing");yield break;}
                for(int i=0;i<6;i++)yield return null;
                yield return end;
                bool Idle(IndexPreview box)=>box!=null&&box.image.IsCreated()&&!box.camera.enabled;
                RuleCheck(Idle(preview)&&(page!=Page.Vehicles||Idle(cars[0])&&Idle(cars[1])),label+" settle");
                if(run==1)SaveIndexFrame(folder,"Index-"+label,null);
                var selected=page==Page.Vehicles?cars[0]:preview;
                var start=selected.Angles;
                selected.Turn(57,-18);
                RuleCheck(selected.camera.enabled&&selected.Angles!=start,label+" changed");
                for(int i=0;i<5;i++)yield return null;
                yield return end;
                RuleCheck(Idle(selected),label+" refreshed");
                if(run==1)SaveIndexFrame(folder,"Index-"+label+"-Rotated",null);
            }
            yield return Tap(473,384,Page.Options,"options",0);
            yield return Tap(828,675,Page.Title,"home",0);
            yield return Tap(475,264,Page.Single,"single",0);
            yield return Tap(471,259,Page.Battle,"custom",0);
            for(int run=1;run<=3;run++){
                yield return Tap(475,199,Page.Maps,"maps",run);
                yield return Tap(828,674,Page.Battle,"closeMap",run);
                yield return Tap(480,256,Page.Player,"player",run);
                yield return Studio("Player",run);
                yield return Tap(828,674,Page.Battle,"closePlayer",run);
                yield return Tap(482,316,Page.Vehicles,"garage",run);
                yield return Studio("Vehicles",run);
                yield return Tap(828,674,Page.Battle,"closeGarage",run);
                yield return Tap(477,438,Page.Match,"rules",run);
                yield return Tap(828,674,Page.Battle,"closeRules",run);
            }
            EndHouseReview();
        }
        IEnumerator OpeningEnd(string folder){
            float until=Time.realtimeSinceStartup+35;
            while((!player.StrategicView||!player.StrategicView.Active)&&Time.realtimeSinceStartup<until)
                yield return null;
            var field=player.StrategicView;
            bool active=field&&field.Active;
            RuleCheck(earlierLaunch&&!homeOnly&&!carryingMenu&&active,"button starts battle");
            if(!active){EndHouseReview();yield break;}
            RuleCheck(field.Rules!=null&&field.Rules.mode==BattleKind.Sandbox&&field.Rules.minutes==73&&
                field.Rules.npcs==0,"retain choices");
            field.PickRole(FieldRole.Rabbit);
            yield return MenuPhoto(folder,"Opening-05-Deployment");
            RuleCheck(field.SelectDeployment("SW HQ","foot"),"launch on foot");
            until=Time.realtimeSinceStartup+45;
            while(field.Active&&Time.realtimeSinceStartup<until)yield return null;
            player.EndPhone(false);
            yield return null;
            RuleCheck(!field.Active&&player.PlaybackStarted&&!player.Paused&&player.Health>0,"in game");
            yield return MenuPhoto(folder,"Opening-06-Control");
            EndHouseReview();
        }
    }
}
