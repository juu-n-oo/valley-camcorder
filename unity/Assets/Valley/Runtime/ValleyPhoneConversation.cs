using System;
using System.Globalization;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        // Nothing here leaves the game or survives a new round. The pending
        // reply belongs to the round, not to the disposable handset model.
        internal readonly struct PhoneLetter
        {
            internal readonly DateTime date;
            internal readonly int pair;
            internal readonly string body;
            internal PhoneLetter(int id,string text){
                date=ValleyRoundClock.Now;pair=id;body=text;
            }
        }
        internal PhoneLetter Outbox {get;private set;}
        internal PhoneLetter Inbox {get;private set;}
        internal int IncomingCount {get;private set;}
        internal float ReplyRemaining {get;private set;}
        ValleyPhoneTexts.Dialogue pendingReply;
        internal void ClearRoundMessages(){
            pendingReply=null;Inbox=Outbox=default;
            IncomingCount=0;ReplyRemaining=0;
        }
        internal void CompleteSend(ValleyPhoneTexts.Dialogue data,float wait){
            if(Outbox.pair!=0)return;
            Outbox=new PhoneLetter(data.dialogueId,data.outgoingMessage);
            pendingReply=data;ReplyRemaining=wait;
            sound.FoldCue("fold-sent",.285f);
            if(ValleyPhone.Audit)Debug.Log($"SMS SENT pair={data.dialogueId} delay={wait:F2} sent={Outbox.date:s}");
        }
        void UpdateRoundMessages(){
            if(pendingReply==null)return;
            if(!StrategicView||!StrategicView.RunningSession||StrategicView.MatchEnded){
                pendingReply=null;return;
            }
            if(Paused||StrategicView.MapPaused||Time.deltaTime<=0)return;
            ReplyRemaining=Mathf.Max(0,ReplyRemaining-Time.deltaTime);
            if(ReplyRemaining>0)return;
            var message=pendingReply;
            pendingReply=null;
            Inbox=new PhoneLetter(message.dialogueId,message.incomingMessage);
            IncomingCount++;
            sound.FoldCue("fold-incoming",.40f);
            if(ValleyPhone.Audit)Debug.Log($"SMS RECEIVED pair={Inbox.pair} screen={PhoneActive} count={IncomingCount} at={Inbox.date:s}");
        }
        internal void DrawPhoneReview(){
            if(ValleyPhone.LargeLCD&&phone!=null)phone.ShowPanel();
        }
    }

    sealed partial class ValleyPhone
    {
        internal static readonly bool Audit=BattleRules.Has("--phone-review");
        static readonly bool TraceKeys=Audit&&!BattleRules.Has("--phone-timing");
        internal static readonly bool LargeLCD=Audit&&BattleRules.Has("--phone-lcd");
        public float DrawRate=>conversation?.weaponDrawSpeed??1;
        internal int Pair=>conversation?.dialogueId??0;
        internal int KeyCount=>committed;
        internal int StrokeCount=>presses?.Length??0;
        internal int TypedCount=>typed;
        internal float Duration=>time;
        internal Texture2D PanelImage=>sms;
        internal int Reacting=>reactionId;
        internal float PeakContact {get;private set;}
        internal int ScreenUpdates=>display?.IntroUpdates??0;

        readonly struct StrokeTime {
            internal readonly float start,duration;
            internal readonly int button,panel,completed;
            internal StrokeTime(float at,float length,int key,int screen,int count){
                start=at;duration=length;button=key;panel=screen;completed=count;
            }
            internal float Strike=>start+duration*.50f;
        }

        ValleyPhoneTexts.Dialogue conversation;
        StrokeTime[] presses;
        int committed,typed,reactionId;
        float lastTyped,transmitted,replyWait,notifyAt=-1;
        bool clothOut,hingeSound,sent,confirmed;
        const float Appear=.36f,Flip=.978f,Opened=1.309f,BeginKeys=1.48f;
        const float ConfirmAt=.611f;
        static float ReviewNumber(string key,float normal,float min,float max)=>
            Audit&&float.TryParse(BattleRules.Param(key),NumberStyles.Float,CultureInfo.InvariantCulture,out var f)
            &&float.IsFinite(f)?Mathf.Clamp(f,min,max):normal;

        void InitConversation(int preview){
            int forced=preview>0?preview:(int)ReviewNumber("--phone-set",0,0,10);
            conversation=ValleyPhoneTexts.Pick(forced);
            reactionId=(int)ReviewNumber("--phone-reaction",conversation.reactionType,1,10);
            replyWait=ReviewNumber("--phone-delay",conversation.replyDelay,.20f,6f);
            float speed=ReviewNumber("--phone-speed",1,.25f,2f);
            var menu=ValleyPhoneTexts.MenuKeys;
            var keys=conversation.keys;
            presses=new StrokeTime[menu.Length+keys.Length+1];
            float cursor=BeginKeys;
            for(int i=0;i<menu.Length;i++){
                float duration=i==3?.212f:.166f;
                presses[i]=new StrokeTime(cursor,duration,menu[i],i+1,0);
                cursor+=duration;
            }
            cursor+=.086f;
            for(int i=0;i<keys.Length;i++){
                // Respect repeat boundaries on a Korean 12-key keypad. Pace
                // varies slightly with distance; never merge physical taps.
                float pace=.106f+.006f*Mathf.Sin(i*4.12f);
                float duration=Mathf.Max(.068f,pace*keys[i].weight/speed);
                presses[menu.Length+i]=new StrokeTime(cursor,duration,keys[i].key,5,i+1);
                cursor+=duration;
            }
            lastTyped=cursor;
            cursor+=.563f;
            presses[presses.Length-1]=new StrokeTime(cursor,.202f,18,6,keys.Length);
            transmitted=cursor+.554f;
            received=default;pageStart=page=0;
            display.Intro(sms,0,conversation,0,ValleyRoundClock.Now,default,0);
            if(Audit)Debug.Log($"SMS BEGIN pair={Pair} keys={keys.Length} action={reactionId} speed={speed:F2}");
        }

        internal void ShowPanel(){
            bool outer=outside.GetFloat("_Power")>.5f;
            var tex=outer?clock:sms;
            var ratio=Mathf.Min(Screen.width*.35f/tex.width,Screen.height*.67f/tex.height);
            GUI.DrawTexture(new Rect(12,12,tex.width*ratio,tex.height*ratio),tex);
        }
        static float StageProgress(float value,float start,float end)=>Ease((value-start)/(end-start));
        static float Envelope(float value,float a,float b,float c,float d)=>
            StageProgress(value,a,b)*(1-StageProgress(value,c,d));

        void KeyFrame(out int button,out float push,out bool struck){
            button=-1;push=-1;struck=false;
            // Clamp at the pressure peak on the commit frame even at low FPS.
            // The displayed glyph, joint and audio change together.
            if(committed<presses.Length&&time>=presses[committed].Strike){
                var stroke=presses[committed++];
                button=stroke.button;push=.5f;struck=true;
                page=stroke.panel;typed=stroke.completed;pageStart=time;
                player.sound.Keypad(button);
                if(page==6)player.sound.FoldCue("fold-transmit",.22f);
                return;
            }
            if(committed>0){
                var release=presses[committed-1];
                if(time<release.start+release.duration){
                    button=release.button;push=Mathf.Clamp01((time-release.start)/release.duration);return;
                }
            }
            if(committed<presses.Length){
                var approach=presses[committed];
                if(time>=approach.start){
                    button=approach.button;push=Mathf.Clamp01((time-approach.start)/approach.duration);
                }
            }
        }

        bool TickConversation(float dt){
            var now=ValleyRoundClock.Now;
            if(time<Appear){
                stage="Arrival";
                root.gameObject.SetActive(false);
                return false;
            }
            if(!clothOut){
                root.gameObject.SetActive(true);
                clothOut=true;
                player.sound.Cue("cloth-contact",.39f);
            }
            if(!hingeSound&&time>=Flip+.028f){
                hingeSound=true;
                player.sound.FoldCue("fold-open",.345f);
            }
            KeyFrame(out int button,out float push,out bool struck);
            if(!sent&&time>=transmitted&&committed==presses.Length){
                sent=true;page=7;pageStart=time;
                player.CompleteSend(conversation,replyWait);
            }
            if(sent&&notifyAt<0&&player.Inbox.pair==Pair){
                received=player.Inbox.date;
                notifyAt=time;page=8;pageStart=time;
            }
            float after=notifyAt<0?-1:time-notifyAt;
            if(after>=ConfirmAt-.11f&&after<=ConfirmAt+.11f){
                button=12;push=Mathf.Clamp01(.5f+(after-ConfirmAt)/.22f);
            }
            if(!confirmed&&after>=ConfirmAt){
                player.sound.Keypad(12);
                confirmed=true;page=9;pageStart=time;button=12;push=.5f;struck=true;
                foldStart=time+conversation.reactionDuration;
            }

            float force=conversation.phoneCloseIntensity;
            float slamTime=Mathf.Lerp(.384f,.149f,force);
            float fold=confirmed?time-foldStart:-1;
            float end=fold-slamTime;
            float shutLid=StageProgress(fold,0,slamTime);
            float lower=sent?1-player.ReplyRemaining/replyWait:0;
            float almostClosed=StageProgress(lower,.51f,1)*(1-StageProgress(after,.085f,.395f));
            float glance=StageProgress(lower,.19f,1)*(1-StageProgress(after,.081f,.477f));
            float curl=1-StageProgress(time,Flip,Opened)+.58f*almostClosed+shutLid;
            float check=Envelope(time,Appear,.721f,Flip-.085f,Opened-.106f)+Envelope(end,-.063f,.066f,.21f,.456f);
            float away=1-StageProgress(time,Appear,.718f)+StageProgress(end,.196f,Mathf.Lerp(.69f,.512f,force));
            float near=StageProgress(time,Flip+.005f,Opened+.13f)*
                (1-.7f*glance)*(1-StageProgress(fold,-.099f,slamTime));
            // Pull back enough to include the moving thumbs during entry.
            // Let the whole numeric pad fit during typing. Move in to
            // read the full message, then reveal the two softkey rows.
            float inspect=Envelope(time,lastTyped-.12f,lastTyped+.17f,lastTyped+.31f,lastTyped+.62f);
            float read=StageProgress(time,lastTyped+.74f,lastTyped+1);
            near*=.63f*inspect+read;
            near*=1-.44f*Envelope(after,.18f,.43f,ConfirmAt+.11f,ConfirmAt+.38f);
            float opening=Envelope(time,Flip-.195f,Flip,Opened,Opened+.128f);
            float closing=StageProgress(lower,.40f,.55f)*(1-StageProgress(after,.134f,.435f))+
                Envelope(fold,-.182f,0,slamTime,slamTime+.117f);
            float buzz=Envelope(after,-.01f,.025f,.146f,.213f)+.79f*Envelope(after,.245f,.28f,.384f,.464f);
            float feeling=confirmed?Mathf.Clamp01((time-pageStart)/conversation.reactionDuration):0;
            stage=time<.721f?"PocketOut":time<Flip?"Outside":time<Opened?"Unfold":
                time<BeginKeys?"Standby":time<presses[ValleyPhoneTexts.MenuKeys.Length].start?"Menu":time<lastTyped?"Type":
                time<presses[presses.Length-1].start?"Check":page==5?"Send":
                page==6?"Sending":page==7?"Sent":page==8?(button==12?"Confirm":"Incoming"):
                fold<0?"Reply":end<0?"Slam":away==0?"Clock":"Pocket";
            PosePhone(dt,curl,near,check,away,button,push,opening,closing,buzz,
                confirmed?reactionId:0,feeling,force);
            if(struck&&Audit){
                PeakContact=Mathf.Max(PeakContact,KeyErrorMm);
                if(TraceKeys)Debug.Log($"SMS KEY pair={Pair} button={button} page={page} press={committed} typed={typed} contactMm={KeyErrorMm:F2} depthMm={KeyTravelMm:F2}");
            }
            inside.SetFloat("_Power",1-StageProgress(curl,.63f,.94f));
            outside.SetFloat("_Power",StageProgress(curl,.69f,.975f));
            if(curl>.66f&&minute!=now.Minute){
                minute=now.Minute;display.Clock(clock,now);
            }
            if(curl<.93f)display.Intro(sms,page,conversation,typed,now,received,time-pageStart);
            if(!shut&&end>=0){
                shut=true;
                player.sound.FoldCue("fold-shut",Mathf.Lerp(.26f,.81f,force),.958f+.095f*force);
            }
            if(away>0&&shut&&!rustle){rustle=true;player.sound.Cue("cloth-contact",.54f);}
            if(!shut||away<1)return false;
            if(Audit)Debug.Log($"SMS DONE pair={Pair} time={time:F2} keys={committed+1} contactMm={PeakContact:F2} updates={ScreenUpdates}");
            return true;
        }
    }
}
