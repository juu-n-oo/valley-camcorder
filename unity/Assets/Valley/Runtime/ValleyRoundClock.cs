using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public static class ValleyRoundClock
    {
        static Func<double> seconds;
        public static DateTime Start { get; private set; }
        public static DateTime Now => Start.AddSeconds(Math.Max(0,seconds?.Invoke()??0));
        public static DateTime? MissionStart;
        public static event Action<ValleyWeather> OnRound;
        // A session host can supply the same epoch and match elapsed time on each client.
        public static void Synchronize(DateTime epoch,Func<double> elapsed)
        {
            Start=epoch;
            seconds=elapsed;
        }
        internal static DateTime Pick(bool morning,System.Random rng) =>
            new DateTime(2004,7,rng.Next(1,32),rng.Next(morning?6:12,morning?11:18),rng.Next(60),0);

        internal static void Begin(ValleyWeather climate)
        {
            double origin=Time.realtimeSinceStartupAsDouble;
            Synchronize(MissionStart??Pick(ValleyWeather.Today==ValleyWeather.Sky.Honey,
                new System.Random(UnityEngine.Random.Range(0,int.MaxValue))),()=>Time.realtimeSinceStartupAsDouble-origin);
            OnRound?.Invoke(climate);
        }
    }

    // Rasterize only on a page turn or a change of minute.
    sealed partial class PhoneDisplay
    {
        readonly Dictionary<char,byte[]> dots=new();
        readonly List<string> lines=new();
        readonly Color32 ink=new(6,24,62,255), blue=new(43,160,248,255), band=new(19,76,184,255), light=new(137,231,255,255);
        Color32[] pixels;
        int width,height;
        public float Duration(int page)
        {
            int length=0;
            for(int i=page*6;i<Math.Min(lines.Count,page*6+6);i++)length+=lines[i].Length;
            return Mathf.Lerp(2,3.5f,Mathf.Clamp01(length/60f));
        }
        public int Pages=>(lines.Count+5)/6;
        public static string[] Messages()=>Resources.Load<TextAsset>("FlipPhone/Messages").text.Replace("\r","").Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries);
        public PhoneDisplay()
        {
            using var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("FlipPhone/Dots").bytes));
            while(r.BaseStream.Position<r.BaseStream.Length)dots[(char)r.ReadUInt16()]=r.ReadBytes(361);
        }
        // The bitmaps are 18x20. Their advances are proportional (e.g. 4px
        // for a colon and 15px for Hangul). Keep an actual LCD dot between
        // glyphs. Wrapping and drawing must use the same advances.
        const int Tracking=1,Inset=7,BodyWidth=176-2*Inset;
        int Measure(string s){
            int w=Math.Max(0,s.Length-1)*Tracking;
            foreach(char c in s)w+=dots[c][0];
            return w;
        }
        public void Wrap(string body)
        {
            lines.Clear();
            foreach(string paragraph in body.Split('\n')){
                string line="";
                foreach(string word in paragraph.Split(' ')){
                    string test=line.Length==0?word:line+" "+word;
                    if(Measure(test)>BodyWidth&&line.Length>0){lines.Add(line);line="";}
                    if(line.Length>0)line+=" ";
                    foreach(char c in word){
                        if(line.Length>0&&Measure(line)+Tracking+dots[c][0]>BodyWidth){lines.Add(line);line="";}
                        line+=c;
                    }
                }
                lines.Add(line);
            }
        }
        void Rect(int x,int y,int w,int h,Color32 col)
        {
            if(x<0||y<0||x+w>width||y+h>height){
                Clipped=true;
                return;
            }
            for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)pixels[(height-1-j)*width+i]=col;
        }
        internal bool Clipped {get;private set;}
        void Centre(string s,int y,Color32 col,int scale=1)=>
            Print(s,(width-Measure(s)*scale)/2,y,col,scale);
        void Right(string s,int y,Color32 col)=>
            Print(s,width-Inset-Measure(s),y,col);
        void Print(string s,int x,int y,Color32 col,int scale=1)
        {
            foreach(char c in s)x+=Glyph(c,x,y,col,scale);
        }
        int Glyph(char c,int x,int y,Color32 col,int scale)
        {
            var glyph=dots[c];
            for(int i=0;i<360;i++)if(glyph[i+1]>85)
                Rect(x+i%18*scale,y+i/18*scale,scale,scale,col);
            return (glyph[0]+Tracking)*scale;
        }
        Color32[] internalPixels,externalPixels;
        void Begin(Texture2D t)=>Begin(t.width,t.height);
        void Begin(int w,int h)
        {
            width=w;height=h;
            var buffer=w==176?internalPixels:externalPixels;
            if(buffer==null||buffer.Length!=w*h)buffer=new Color32[w*h];
            if(w==176)internalPixels=buffer;else externalPixels=buffer;
            pixels=buffer;
            for(int y=0;y<height;y++)Rect(0,y,width,1,Color32.Lerp(light,blue,.62f+.35f*y/height));
            for(int i=0;i<4;i++)Rect(6+i*5,12-i*3,3,3+i*3,ink);
            Rect(width-29,4,21,11,ink);Rect(width-27,6,17,7,blue);Rect(width-8,7,3,5,ink);
            for(int i=0;i<3;i++)Rect(width-26+6*i,6,4,7,ink);
            Rect(0,17,width,1,band);
        }
        static string Am(DateTime d)=>d.Hour<12?"오전":"오후";
        static string Hour(DateTime d)=>$"{(d.Hour+11)%12+1}:{d.Minute:00}";
        void Apply(Texture2D t){t.SetPixels32(pixels);t.Apply(false);pixels=null;}
        public void Read(Texture2D t,int page,DateTime received)
        {
            introPanel=null;
            Begin(t);
            Rect(61,4,16,11,ink);Rect(63,6,12,7,blue);
            for(int i=0;i<7;i++){
                Rect(62+i,5+i/2,2,2,ink);Rect(75-i,5+i/2,2,2,ink);
                Rect(91-i%2,5+i,1,1,ink);Rect(103+i%2,5+i,1,1,ink);
            }
            Rect(94,3,7,12,ink);Rect(95,5,5,7,blue);
            Rect(0,18,width,22,band);
            for(int i=0;i<6;i++){Rect(6+i,29-i,1,1+2*i,light);Rect(width-7-i,29-i,1,1+2*i,light);}
            Centre("문자읽기",19,light);
            Print("보낸이 : 엄마",7,41,ink);
            Rect(4,62,width-8,1,band);
            for(int i=0;i<6&&page*6+i<lines.Count;i++)Print(lines[page*6+i],7,65+18*i,ink);
            Print(Am(received)+" "+Hour(received),7,176,ink);
            Right($"{page+1}/{Pages}",176,ink);
            Rect(0,198,width,22,band);Print("답장",Inset,199,light);Right("메뉴",199,light);
            Apply(t);
        }
        public void Clock(Texture2D t,DateTime now)
        {
            Begin(t);
            // At 10:00 through 12:59, the previous single row was 156px wide
            // on a 148px display. Keep AM/PM between signal and battery, then
            // centre the clock and date in their own rows.
            Centre(Am(now),-1,ink);
            Centre(Hour(now),14,ink,3);
            Rect(Inset,72,width-2*Inset,1,band);
            Centre($"{now:yyyy.MM.dd} ({"일월화수목금토"[(int)now.DayOfWeek]})",75,ink);
            Apply(t);
        }
    }
}
