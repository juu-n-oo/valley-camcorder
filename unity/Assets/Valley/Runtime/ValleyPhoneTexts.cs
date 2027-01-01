using System;
using System.Collections.Generic;
using System.Text;

namespace ValleyCamcorder
{
    // The Samsung keypad has English legends. The Korean input layer
    // uses Cheonjiin: 1,2,3 are the vertical stroke, dot and horizontal
    // stroke. The other seven digits cycle through consonants.
    internal static class ValleyPhoneTexts
    {
        internal static readonly int[] MenuKeys={14,12,12,14,12};

        internal readonly struct Stroke
        {
            internal readonly int key,character;
            internal readonly string text;
            internal readonly bool pause,symbol;
            internal readonly float weight;

            internal Stroke(int key,int character,string text,bool pause,bool symbol,float weight)
            {
                this.key=key;this.character=character;this.text=text;
                this.pause=pause;this.symbol=symbol;this.weight=weight;
            }
        }

        internal sealed class Dialogue
        {
            internal readonly int dialogueId,reactionType;
            internal readonly string outgoingMessage,incomingMessage;
            internal readonly float replyDelay,reactionDuration,phoneCloseIntensity,weaponDrawSpeed;
            internal readonly Stroke[] keys;

            internal Dialogue(int id,string outgoing,string incoming,float delay,float hold,float close,float draw)
            {
                dialogueId=reactionType=id;
                outgoingMessage=outgoing;incomingMessage=incoming;
                replyDelay=delay;reactionDuration=hold;phoneCloseIntensity=close;weaponDrawSpeed=draw;
                keys=Encode(outgoing);
            }
        }

        // Keep each pair inseparable. Forced previews never consume a draw
        // and a new game scene does not reset the unfinished bag.
        static class Library
        {
            internal static readonly Dialogue[] items={
            new(1,"강민수 너 지금 어디냐","지구",1.04f,2.5f,0.84f,1.12f),
            new(2,"너 오늘 집에 안 들어올 거지?","누나 몇시에 자는데?",1.36f,2f,0.77f,1.12f),
            new(3,"누나가 지금 직접 간다.","오는길에 메로나",1.27f,2.5f,0.9f,1.15f),
            new(4,"엄마 아빠한테 미리 인사드려라.","엄마한테 이 문자 보여줘도 돼?",1.61f,2.5f,0.47f,1.06f),
            new(5,"너 자전거 타고 도망가도 소용없어","그래서 자동차 타고있는데?",1.49f,2.5f,0.93f,1.2f),
            new(6,"강민수^^ 누나랑 잠깐 얘기좀 하자^^","문자로 해^^",1.19f,2f,0.89f,1.15f),
            new(7,"너 잡히면 진짜 가만 안 둔다","잡아봐 ㅋㅋㅋㅋㅋㅋ",1.3f,2f,0.99f,1.23f),
            new(8,"지금이라도 자수하면 조금 봐줄게","저번에도 그렇게 말했잖아",1.46f,2.5f,0.75f,1.1f),
            new(9,"니가 어디있는지 알아냈다.","그럼 나 어디있게?",1.26f,2f,0.91f,1.14f),
            new(10,"강민수 오늘이 니 제삿날이다","달력에 안써있는데?",1.35f,3f,1f,1.25f),
            };
        }

        sealed class Bag
        {
            readonly int[] order=new int[10];
            readonly Random random;
            int next=10,last;
            internal Bag(Random random)=>this.random=random;
            internal int Draw()
            {
                if(next==order.Length){
                    for(int i=0;i<order.Length;i++)order[i]=i+1;
                    for(int i=order.Length-1;i>0;i--){
                        int j=random.Next(i+1);
                        (order[i],order[j])=(order[j],order[i]);
                    }
                    if(order[0]==last){
                        int alternate=random.Next(1,order.Length);
                        (order[0],order[alternate])=(order[alternate],order[0]);
                    }
                    next=0;
                }
                return last=order[next++];
            }
        }

        static readonly Bag rounds=new(new Random());
        internal static Dialogue Pick(int forced=0)=>Library.items[(forced is >=1 and <=10?forced:rounds.Draw())-1];

        const string Initial="ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        const string Medial="ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
        const string Symbols=".?^";
        static readonly string[] Cycles={"ㅇㅁ","","","","ㄱㅋㄲ","ㄴㄹ","ㄷㅌㄸ","ㅂㅍㅃ","ㅅㅎㅆ","ㅈㅊㅉ"};
        static readonly string[] Vowels={
            "12","121","122","1221","21","211","221","2211","23","2312","23121",
            "231","223","32","3221","32211","321","322","3","31","1"
        };
        static readonly string[] Finals={"","ㄱ","ㄲ","ㄱㅅ","ㄴ","ㄴㅈ","ㄴㅎ","ㄷ","ㄹ","ㄹㄱ",
            "ㄹㅁ","ㄹㅂ","ㄹㅅ","ㄹㅌ","ㄹㅍ","ㄹㅎ","ㅁ","ㅂ","ㅂㅅ","ㅅ","ㅆ","ㅇ","ㅈ","ㅊ","ㅋ","ㅌ","ㅍ","ㅎ"};

        // A stroke record contains the LCD state *after* the switch closes.
        // Only the encoder sees the source sentence. The compositor receives
        // actual key numbers and multi-tap breaks, including tentative codas
        // that become the next onset when the first vowel resolves.
        sealed class Keypad
        {
            readonly StringBuilder units=new(),screen=new();
            string vowel="";
            int last=-1,cycle;
            internal bool Symbol {get;private set;}

            internal string Press(int key,bool pause)
            {
                if(Symbol){
                    units.Append(Symbols[key-1]);Symbol=false;last=-1;
                }else if(key==10){
                    Symbol=true;last=-1;
                }else if(key==11){
                    units.Append(' ');last=-1;
                }else if(key is >=1 and <=3){
                    bool same=last is >=1 and <=3&&!pause;
                    vowel=(same?vowel:"")+(char)('0'+key);
                    char v=vowel=="2"?'ㆍ':vowel=="22"?'ᆢ':Medial[Array.IndexOf(Vowels,vowel)];
                    if(same)units[units.Length-1]=v;else units.Append(v);
                    last=key;
                }else{
                    string group=Cycles[key];
                    if(last==key&&!pause){
                        cycle=(cycle+1)%group.Length;
                        units[units.Length-1]=group[cycle];
                    }else{
                        cycle=0;units.Append(group[0]);
                    }
                    last=key;
                }
                return Compose();
            }

            int Vowel(int i)=>i<units.Length?Medial.IndexOf(units[i]):-1;
            int Tail(int i,int length)
            {
                if(i+length>units.Length||Vowel(i+length)>=0)return 0;
                for(int j=1;j<Finals.Length;j++){
                    string seq=Finals[j];
                    if(seq.Length==length&&seq[0]==units[i]&&(length==1||seq[1]==units[i+1]))return j;
                }
                return 0;
            }
            string Compose()
            {
                screen.Clear();
                for(int i=0;i<units.Length;){
                    char c=units[i++];
                    int lead=Initial.IndexOf(c),middle=Vowel(i);
                    if(lead<0||middle<0){
                        if(c=='ᆢ')screen.Append("ㆍㆍ");else screen.Append(c);
                        continue;
                    }
                    i++;
                    int tail=Tail(i,2);
                    if(tail==0)tail=Tail(i,1);
                    i+=Finals[tail].Length;
                    screen.Append((char)(0xAC00+(lead*21+middle)*28+tail));
                }
                return screen.ToString();
            }
        }

        internal static Stroke[] Encode(string body)
        {
            var input=new Keypad();
            var keys=new List<Stroke>(body.Length*5);
            int previous=-1,character=0;
            void Tap(int key,bool pause=false)
            {
                float weight=pause?1.5f:previous==key?.8f:1;
                var text=input.Press(key,pause);
                keys.Add(new Stroke(key,character,text,pause,input.Symbol,weight));
                previous=key;
            }
            void Consonant(char c)
            {
                for(int key=0;key<Cycles.Length;key++){
                    int index=Cycles[key].IndexOf(c);
                    if(index<0)continue;
                    Tap(key,previous==key);
                    for(int i=0;i<index;i++)Tap(key);
                    return;
                }
                throw new ArgumentException("Unsupported keypad consonant "+c);
            }
            for(;character<body.Length;character++){
                char c=body[character];
                int n=c-0xAC00;
                if(n>=0&&n<11172){
                    Consonant(Initial[n/(21*28)]);
                    foreach(char key in Vowels[n/28%21])Tap(key-'0');
                    foreach(char tail in Finals[n%28])Consonant(tail);
                }else if(c==' ')Tap(11);
                else if(Symbols.IndexOf(c)>=0){Tap(10);Tap(Symbols.IndexOf(c)+1);}
                else Consonant(c);
            }
            return keys.ToArray();
        }

        internal static bool Verify()
        {
            // Use a separate deterministic bag, including boundary reshuffles.
            var bag=new Bag(new Random(4029));
            int last=0;
            for(int turn=0;turn<64;turn++){
                int seen=0;
                for(int i=0;i<10;i++){
                    int id=bag.Draw();
                    if(id==last||(seen&(1<<id))!=0)return false;
                    seen|=1<<id;last=id;
                }
                if(seen!=2046)return false;
            }
            bool Replay(Stroke[] keys,string expected)
            {
                var input=new Keypad();
                string text="";
                int previous=-1;
                foreach(var p in keys){
                    if(p.key<0||p.key>11||p.character<previous||p.character>previous+1||
                        p.character>=expected.Length||p.weight<=0)return false;
                    previous=p.character;
                    text=input.Press(p.key,p.pause);
                    if(text!=p.text||p.symbol!=input.Symbol)return false;
                }
                return previous==expected.Length-1&&!input.Symbol&&text==expected;
            }
            for(int n=1;n<=10;n++){
                var d=Pick(n);
                if(d.dialogueId!=n||d.reactionType!=n||d.replyDelay<1||d.replyDelay>2.5f||
                   !Replay(d.keys,d.outgoingMessage)||!Replay(Encode(d.incomingMessage),d.incomingMessage))return false;
            }
            var first=Pick(1).keys;
            if(first[0].text!="ㄱ"||first[1].text!="기"||first[2].text!="가"||first[3].text!="강")return false;
            return new PhoneDisplay().VerifyIntro(Library.items);
        }
    }
}
