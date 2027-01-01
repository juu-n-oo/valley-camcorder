using UnityEngine;
using System.Collections;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Hidden review players use the same number widgets, deployment and scene
        // transition as the normal menu. Never read/write personal battle settings.
        static int quitReviewPhase,ruleFailures;
        void RuleCheck(bool ok,string label){
            if(!ok)ruleFailures++;
            Debug.Log($"HOME TEST {label} pass={ok} page={page} phase={quitReviewPhase}");
        }
        IEnumerator RuleKey(KeyCode key,char glyph='\0',bool ctrl=false){
            pendingTap=new Event{type=EventType.KeyDown,keyCode=key,character=glyph,control=ctrl};
            for(int f=0;f<18&&pendingTap!=null;f++)yield return null;
            if(pendingTap!=null){RuleCheck(false,"key timed out");pendingTap=null;}
        }
        IEnumerator TypeRule(string input){
            foreach(char glyph in input)yield return RuleKey(KeyCode.None,glyph);
        }
        IEnumerator ChangeNumber(int row,string input,KeyCode key=KeyCode.Return){
            yield return ReviewTap(790,215+47*row);
            yield return RuleKey(KeyCode.Backspace);
            yield return TypeRule(input);
            yield return RuleKey(key);
        }
        IEnumerator MenuPhoto(string directory,string name){
            yield return null;
            yield return new WaitForEndOfFrame();
            SaveIndexFrame(directory,name,null);
        }
        void EndHouseReview(){
            Debug.Log($"HOME RESULT errors={ruleFailures} pass={ruleFailures==0}");
            Application.Quit(ruleFailures==0?0:1);
        }
        IEnumerator RuleReview(string folder){
            ruleFailures=0;
            var before=new BattleRules{mode=BattleKind.Conquest,openingCredit=4950};
            var custom=before.Copy();
            custom.minutes=13;custom.tickets=153;
            before.MigrateDuration();custom.MigrateDuration();
            RuleCheck(before.minutes==45&&before.tickets==3000&&before.OpeningFunds==4950&&
                custom.minutes==13&&custom.tickets==153,"preserve tuned clocks and other settings");
            before.minutes=20;before.tickets=240;
            var saved=JsonUtility.FromJson<BattleRules>(JsonUtility.ToJson(before));
            saved.MigrateDuration();
            RuleCheck(saved.minutes==20&&saved.tickets==240,"migration once");
            for(int i=0;i<=(int)BattleKind.Sandbox;i++){
                var k=(BattleKind)i;
                var fresh=BattleRules.MenuPreset(k);
                fresh.Normalize();
                RuleCheck(k==BattleKind.Sandbox?fresh.minutes==0:fresh.minutes>=25,"preset "+k+
                    " min="+fresh.minutes+" tickets="+fresh.tickets+" target="+fresh.target);
            }
            var r=SelectMatchMode(BattleKind.Conquest);
            Open(Page.Match);
            yield return MenuPhoto(folder,"Rules-Defaults");
            RuleCheck(r.minutes==45&&r.tickets==3000,"conquest");
            yield return ChangeNumber(4,"78");
            RuleCheck(r.minutes==78&&editNumber==null,"delete and type");
            yield return ReviewTap(788,450);
            yield return TypeRule("142x5");
            yield return RuleKey(KeyCode.LeftArrow);
            yield return RuleKey(KeyCode.Delete);
            yield return TypeRule("7");
            yield return MenuPhoto(folder,"Rules-Editing");
            RuleCheck(numberDigits=="1427"&&r.tickets==3000,"caret and filtered digits");
            yield return RuleKey(KeyCode.KeypadEnter);
            yield return ReviewTap(900,450);
            RuleCheck(r.tickets==1437,"numpad and increment");
            yield return ReviewTap(668,450);
            RuleCheck(r.tickets==1427,"decrement");
            yield return ChangeNumber(5,"12",KeyCode.Escape);
            RuleCheck(page==Page.Match&&r.tickets==1427,"cancel");
            yield return ChangeNumber(4,"");
            RuleCheck(r.minutes==78,"empty input");
            yield return ChangeNumber(5,"99999999999");
            RuleCheck(r.tickets==5000,"max");
            yield return ChangeNumber(5,"0");
            RuleCheck(r.tickets==10,"min");
            yield return ReviewTap(788,497);
            RuleCheck(editNumber==null,"locked fields");
            yield return ReviewTap(788,450);
            yield return TypeRule("3217");
            yield return ReviewTap(644,167);
            RuleCheck(matchPage==2&&r.tickets==3217&&editNumber==null,"commit before changing page");
            yield return ChangeNumber(1,"69");
            yield return ChangeNumber(4,"6325",KeyCode.Tab);
            RuleCheck(r.OpeningFunds==6325&&Mathf.RoundToInt(r.vehicleShare*100)==69,"fleet");
            yield return MenuPhoto(folder,"Rules-Transport");
            yield return ReviewTap(760,167);
            yield return ChangeNumber(1,"21");
            RuleCheck(r.hour==21,"hour");
            yield return ReviewTap(880,166);
            r.overtime=true;
            yield return ChangeNumber(0,"257");
            RuleCheck(r.customClocks&&(int)r.overtimeLimit==257,"clock");
            yield return ReviewTap(139,670);
            r=BattleRules.Selection;
            RuleCheck(r.minutes==45&&r.tickets==3000&&r.OpeningFunds==r.DefaultCredit,"reset");
            r=SelectMatchMode(BattleKind.LastStanding);
            yield return ReviewTap(527,168);
            yield return ChangeNumber(7,"8");
            RuleCheck(r.lives==8,"lives");
            r=SelectMatchMode(BattleKind.FreeForAll);
            yield return ChangeNumber(6,"152");
            RuleCheck(r.target==152,"score");
            yield return ChangeNumber(1,"10");
            RuleCheck(r.Players==10,"individual NPC count");
            EndHouseReview();
        }
        IEnumerator PauseReview(string folder){
            if(quitReviewPhase==0)ruleFailures=0;
            fullScreen=false;
            if(quitReviewPhase==1){
                RuleCheck(page==Page.Title&&player.Paused&&!player.PlaybackStarted&&
                    (!player.StrategicView||!player.StrategicView.Active)&&!returningHome&&!askHome,
                    "fresh title");
                yield return MenuPhoto(folder,"Home-Returned");
            }
            var r=SelectMatchMode(BattleKind.Sandbox);
            r.npcs=0;
            Open(Page.Battle);
            yield return null;
            player.StartValley(false);
            var field=player.StrategicView;
            float until=Time.realtimeSinceStartup+55;
            while((!field||!field.Active)&&Time.realtimeSinceStartup<until){
                yield return null;
                field=player.StrategicView;
            }
            if(!field||!field.Active){RuleCheck(false,"deployment map");EndHouseReview();yield break;}
            field.PickRole(FieldRole.Rabbit);
            yield return null;
            if(quitReviewPhase==0){
                field.ToggleMapPause();
                yield return MenuPhoto(folder,"Home-MapPause");
                yield return ReviewTap(467,317);
                RuleCheck(field.MapPaused&&askHome,"map confirm");
                yield return ReviewTap(620,400);
                RuleCheck(field.MapPaused&&!askHome,"map decline");
                yield return ReviewTap(469,195);
                RuleCheck(!field.MapPaused&&field.Active,"resume map");
                yield return null;
            }
            RuleCheck(field.SelectDeployment("SW HQ","foot"),"deploy");
            until=Time.realtimeSinceStartup+48;
            while(field.Active&&Time.realtimeSinceStartup<until)yield return null;
            player.EndPhone(false);
            yield return null;
            RuleCheck(!field.Active&&player.PlaybackStarted&&!player.Paused&&player.Health>0,"land");
            if(quitReviewPhase==1){EndHouseReview();yield break;}
            player.Pause(true);
            yield return MenuPhoto(folder,"Home-Pause");
            yield return ReviewTap(486,315);
            RuleCheck(askHome&&player.Paused&&Time.timeScale==0,"confirm");
            yield return MenuPhoto(folder,"Home-Confirm");
            yield return ReviewTap(617,403);
            RuleCheck(!askHome&&page==Page.Pause&&player.Paused,"decline");
            yield return ReviewTap(480,197);
            yield return null;
            RuleCheck(!player.Paused&&Time.timeScale>0&&!AudioListener.pause&&!field.Active,"resume");
            player.Pause(true);
            yield return null;
            yield return ReviewTap(467,317);
            quitReviewPhase=1;
            yield return ReviewTap(338,400);
            // The new scene continues this review. Time out if the original survives.
            yield return new WaitForSecondsRealtime(85);
            RuleCheck(false,"title did not replace battle");
            EndHouseReview();
        }
    }
}
