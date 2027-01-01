using System.Globalization;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // The tape font is drawn by TapeOsd, including when the input control
        // owns the keyboard. Do not create a second, differently scaled GUI skin.
        string editNumber, numberDigits, acceptNumber;
        int numberStart, numberCursor, numberMin, numberMax, numberResult;
        Rect numberArea;
        bool numberDrag;
        float movedCaretAt;
        const int NumberLength=8;
        const float CellWidth=16;

        void DismissNumber(bool commit){
            if(commit&&editNumber!=null&&int.TryParse(numberDigits,NumberStyles.None,CultureInfo.InvariantCulture,out int typed)){
                acceptNumber=editNumber;
                numberResult=Mathf.Clamp(typed,numberMin,numberMax);
            }
            editNumber=numberDigits=null;
            numberDrag=false;
        }
        void MoveCaret(int to,bool extend){
            numberCursor=Mathf.Clamp(to,0,numberDigits.Length);
            if(!extend)numberStart=numberCursor;
            movedCaretAt=Time.unscaledTime;
        }
        int NumberLeft=>Mathf.Min(numberStart,numberCursor);
        int NumberRight=>Mathf.Max(numberStart,numberCursor);
        void TypeDigits(string text){
            if(text==null||text.Length>NumberLength||numberDigits.Length-NumberRight+NumberLeft+text.Length>NumberLength)return;
            foreach(char c in text)if(c<'0'||c>'9')return;
            int at=NumberLeft;
            numberDigits=numberDigits.Remove(at,NumberRight-at).Insert(at,text);
            MoveCaret(at+text.Length,false);
        }
        float DigitOrigin=>numberArea.center.x-numberDigits.Length*CellWidth*.5f;
        void SelectDigits(float x,bool extend)=>MoveCaret(Mathf.RoundToInt((x-DigitOrigin)/CellWidth),extend);
        void NumberEvents(){
            acceptNumber=null;
            if(editNumber==null)return;
            var e=Event.current;
            if(e.type==EventType.MouseDown){
                if(!numberArea.Contains(e.mousePosition)){DismissNumber(true);return;}
                if(e.button==0){
                    if(e.clickCount>=2){numberStart=0;MoveCaret(numberDigits.Length,true);}
                    else SelectDigits(e.mousePosition.x,e.shift);
                    numberDrag=true;
                }
                e.Use();return;
            }
            if(e.type==EventType.MouseDrag&&numberDrag){
                SelectDigits(e.mousePosition.x,true);e.Use();return;
            }
            if(e.type==EventType.MouseUp&&numberDrag){numberDrag=false;e.Use();return;}
            if(e.type!=EventType.KeyDown)return;
            bool ctrl=e.control||e.command;
            bool selected=numberCursor!=numberStart;
            switch(e.keyCode){
                case KeyCode.Escape:DismissNumber(false);break;
                case KeyCode.KeypadEnter:case KeyCode.Return:case KeyCode.Tab:DismissNumber(true);break;
                case KeyCode.A when ctrl:numberStart=0;MoveCaret(numberDigits.Length,true);break;
                case KeyCode.V when ctrl:
                    var paste=GUIUtility.systemCopyBuffer;
                    if(!string.IsNullOrWhiteSpace(paste))TypeDigits(paste.Trim());
                    break;
                case KeyCode.Home:MoveCaret(0,e.shift);break;
                case KeyCode.End:MoveCaret(numberDigits.Length,e.shift);break;
                case KeyCode.LeftArrow:
                    MoveCaret(ctrl?0:selected&&!e.shift?NumberLeft:numberCursor-1,e.shift);break;
                case KeyCode.RightArrow:
                    MoveCaret(ctrl?numberDigits.Length:selected&&!e.shift?NumberRight:numberCursor+1,e.shift);break;
                case KeyCode.Backspace:
                    if(!selected)numberStart=ctrl?0:Mathf.Max(0,numberCursor-1);
                    TypeDigits("");break;
                case KeyCode.Delete:
                    if(!selected)numberStart=ctrl?numberDigits.Length:Mathf.Min(numberDigits.Length,numberCursor+1);
                    TypeDigits("");break;
                default:
                    // IMGUI sends a physical key and a separate character
                    // event for printable keys. Only insert the latter.
                    if(!ctrl&&!e.alt&&e.character>='0'&&e.character<='9')TypeDigits(e.character.ToString());
                    break;
            }
            e.Use();
        }
        int RuleNumber(Rect field,string label,int value,int lo,int hi,string display,bool enabled){
            if(acceptNumber==label&&enabled)value=Mathf.Clamp(numberResult,lo,hi);
            var e=Event.current;
            bool over=enabled&&field.Contains(e.mousePosition);
            if(enabled&&over&&e.type==EventType.MouseDown&&e.button==0){
                editNumber=label;
                numberDigits=value<0?"":value.ToString(CultureInfo.InvariantCulture);
                numberMin=Mathf.Max(0,lo);numberMax=hi;
                numberStart=0;MoveCaret(numberDigits.Length,true);
                // A single click selects the old value for replacement.
                numberDrag=false;
                e.Use();
            }
            if(editNumber!=label||!enabled){
                if(over)Fill(field,new Color32(4,48,118,255));
                Caption(field,display,22,enabled?cursor:mint);
                if(enabled)Fill(new Rect(field.x+22,field.yMax-5,field.width-44,over?2:1),over?cursor:new Color32(85,143,167,255));
                return value;
            }
            numberArea=field;
            numberMin=Mathf.Max(0,lo);numberMax=hi;
            Fill(field,cursor);
            Fill(new Rect(field.x+2,field.y+2,field.width-4,field.height-4),black);
            if(numberStart!=numberCursor)
                Fill(new Rect(DigitOrigin+CellWidth*NumberLeft,field.y+6,CellWidth*(NumberRight-NumberLeft),field.height-12),tapeBlue);
            for(int i=0;i<numberDigits.Length;i++)
                Caption(new Rect(DigitOrigin+CellWidth*i-6,field.y,CellWidth+12,field.height),numberDigits[i].ToString(),23,paper,false);
            if((Time.unscaledTime-movedCaretAt)%1f<.62f)
                Fill(new Rect(DigitOrigin+CellWidth*numberCursor-1,field.y+7,2,field.height-14),cursor);
            return value;
        }
        void NumberPrompt(BattleRules rules){
            var box=new Rect(244,646,476,51);
            if(editNumber==null){
                Caption(new Rect(box.x,644,box.width,27),BattleRules.Title(rules.mode)+"   /   "+rules.Players+" NPC",20,paper);
                Caption(new Rect(box.x,672,box.width,24),"CLICK AN UNDERLINED NUMBER TO TYPE",15,mint);
                return;
            }
            Caption(new Rect(box.x,644,box.width,27),editNumber+"   "+numberMin+" - "+numberMax,20,cursor);
            Caption(new Rect(box.x,672,box.width,24),"ENTER  APPLY      ESC  CANCEL",16,paper);
        }
    }
}
