using UnityEngine;
using UnityEngine.Rendering;

namespace ValleyCamcorder
{
    // Survey coordinates are always north-up, in the horizontal plane of the
    // layout. A relief photograph has no parallax or perspective offset at HQ.
    public sealed partial class ValleyStrategicView
    {
        Texture survey;
        RenderTexture contactPrint;
        Rect atlasRect, surveyArea;
        System.Func<Vector3,Vector2> projectSurvey;
        internal bool OpenSurvey;
        internal ValleyWeaponLab BenchOverlay;
        ValleyBlock.Site previousTheatre;
        string surveyCode;
        static readonly Color chartInk=new(.013f,.041f,.094f,.94f), chartLine=new(.63f,.96f,.96f,.87f);
        static readonly string[] bands={"A","B","C","D","E","F","G","H"};
        static readonly string[] strips={"1","2","3","4","5","6"};
        void CaptureSurvey()
        {
            OpenSurvey=false;
            if(survey&&previousTheatre==ValleyBlock.Selected)return;
            FreeSurvey();
            previousTheatre=ValleyBlock.Selected;
            projectSurvey??=ChartPoint;
            var span=layout.southEast-layout.northWest;
            surveyArea=new Rect(layout.northWest,span);
            surveyCode=ValleyBlock.Citadel?"GYEJOK":ValleyBlock.Active?"BLOCK":"HWAYANG";
            string key=ValleyBlock.Citadel?"CitadelSurvey":ValleyBlock.Active?"BlockSurvey":"HwayangSurvey";
            bool proof=BattleRules.Has("--survey-review");
            if(!proof)survey=Resources.Load<Texture2D>("ValleyTape/"+key);
            if(survey)return;
            // The high-res plate is produced in a review player with the same
            // world, layers and foliage as gameplay. As a fallback take ONE
            // exposure before deployment. Never issue a render during combat.
            int width=proof?2048:1280;
            int height=Mathf.Max(16,Mathf.RoundToInt(width*span.y/span.x));
            contactPrint=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){
                name=key,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,
                useMipMap=true,autoGenerateMips=true};
            var rt=RenderTexture.active;
            var prior=strategic.transform.position;
            float oldSize=strategic.orthographicSize;
            bool ortho=strategic.orthographic;
            var oldFog=RenderSettings.fog;
            float compositor=Shader.GetGlobalFloat("_ValleyCloudCompositor");
            try
            {
                RenderSettings.fog=false;
                strategic.orthographic=true;
                strategic.aspect=(float)width/height;
                strategic.orthographicSize=span.y*layout.metresPerPixel*.5f;
                strategic.transform.position=layout.World(surveyArea.center)+Vector3.up*292;
                RenderPipeline.SubmitRenderRequest(strategic,new RenderPipeline.StandardRequest{destination=contactPrint});
                survey=contactPrint;
                if(proof&&BattleRules.Param("--index-review") is string folder)
                {
                    var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
                    try{
                        RenderTexture.active=contactPrint;
                        tex.ReadPixels(new Rect(0,0,width,height),0,0);
                        tex.Apply(false);
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,key+".png"),tex.EncodeToPNG());
                        Debug.Log("SURVEY "+key+" size="+span*layout.metresPerPixel+" origin="+surveyArea.center);
                    }finally{Destroy(tex);}
                }
            }
            finally
            {
                RenderTexture.active=rt;RenderSettings.fog=oldFog;
                Shader.SetGlobalFloat("_ValleyCloudCompositor",compositor);
                strategic.transform.position=prior;
                strategic.orthographic=ortho;strategic.orthographicSize=oldSize;
                strategic.ResetAspect();strategic.ResetProjectionMatrix();
            }
        }
        void FreeSurvey(){
            if(contactPrint){contactPrint.Release();Destroy(contactPrint);}
            survey=null;contactPrint=null;
        }
        void CheckSurvey(){
            if(BenchOverlay||!RunningSession||Active||MatchEnded||!player||player.Paused||player.Health<=0||player.PhoneActive)OpenSurvey=false;
            else if(Input.GetKeyDown(KeyCode.M)||Input.GetKeyDown(KeyCode.N))OpenSurvey=!OpenSurvey;
        }
        Vector2 ChartPoint(Vector3 world)=>atlasRect.position+(layout.Pixel(world)-surveyArea.position)*(atlasRect.width/surveyArea.width);
        static Rect ChartWindow(Rect vp){
            float h=vp.height;
            float edge=Mathf.Min(vp.width*.213f,h*.227f);
            return new Rect(vp.xMin+h*.037f,Screen.height-vp.yMax+h*.036f,edge,edge);
        }
        static void InkBox(Rect r,Color c){
            GUI.color=c;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
        }
        void ChartText(Rect r,float size,Color c,string label){
            GUI.color=Color.white;
            Print(r,digits,size,c,label);
        }
        static readonly Color enemyInk=new(1f,.155f,.115f);
        // Reserve actual world locations. Draw all outlines first so that
        // adjacent dots never black out another soldier's red centre.
        readonly Rect[] enemyDots=new Rect[ValleyPlayer.PatrolCapacity];
        int enemyCount;
        void PlotEnemies(){
            var old=GUI.color;GUI.color=Color.white;
            var edge=new Color(.055f,.016f,.025f,.92f);
            for(int pass=0;pass<2;pass++)for(int i=0;i<enemyCount;i++){
                var dot=enemyDots[i];
                float radius=dot.width*.5f+(pass==0?1:0);
                GUI.DrawTexture(BlipBox(dot.center,radius),Texture2D.whiteTexture,
                    ScaleMode.StretchToFill,true,0,pass==0?edge:enemyInk,0,radius);
            }
            GUI.color=old;
        }
        static void PlotActor(Vector2 xy,Color c,float radius){
            float x=Mathf.Round(xy.x),y=Mathf.Round(xy.y);
            InkBox(new Rect(x-radius-1,y-radius-1,radius*2+2,radius*2+2),chartInk);
            InkBox(new Rect(x-radius,y-radius,radius*2,radius*2),c);
        }
        // Reserve the true locations first. Only the text may move. Keep the
        // player heading, mission icons and other labels clear on both maps.
        Rect[] chartObstacles;
        int chartCount,chartPriority;
        static Rect BlipBox(Vector2 p,float d)=>new(p.x-d,p.y-d,2*d,2*d);
        void BeginChart(){
            int space=sites.Length*2+player.rivals.Length+cargo.Count+4;
            if(chartObstacles==null||chartObstacles.Length<space)chartObstacles=new Rect[space+12];
            chartCount=chartPriority=enemyCount=0;
        }
        Rect SiteCaption(Vector2 p,float w,float h)=>SiteCaption(p,w,h,atlasRect);
        Rect SiteCaption(Vector2 p,float w,float h,Rect bounds){
            var best=default(Rect);
            float score=float.MaxValue;
            float rise=1.75f*h+2,side=.5f*w+1.5f*h;
            for(int step=0;step<17;step++){
                int direction=(step-1)&7;
                float x=0,y=0;
                if(step>0){
                    float ring=step>8?1.75f:1;
                    x=direction switch {2 or 4 or 6=>side,3 or 5 or 7=>-side,_=>0};
                    y=direction switch {0 or 4 or 5=>-rise,1 or 6 or 7=>rise,_=>0};
                    x*=ring;y*=ring;
                }
                var candidate=new Rect(Mathf.Clamp(p.x+x-w*.5f,bounds.x+1,bounds.xMax-w-1),
                    Mathf.Clamp(p.y+y-h*.5f,bounds.y+1,bounds.yMax-h-1),w,h);
                float cost=step*.02f;
                for(int k=0;k<chartCount&&cost<score;k++)
                    if(candidate.Overlaps(chartObstacles[k]))cost+=k<chartPriority?500:2;
                if(cost>=score)continue;
                score=cost;best=candidate;
                if(cost<1)break;
            }
            return best;
        }
        void ShowSurvey(){
            if(BenchOverlay||!survey||Event.current.type!=EventType.Repaint||!player||player.PhoneActive||player.Paused||!player.view.enabled||player.Health<=0||MatchEnded||!RunningSession||Active||player.InRange||digits==null)return;
            var vp=player.view.pixelRect;
            var old=GUI.color;int z=GUI.depth;
            float u=SurveyScale(vp);
            bool large=OpenSurvey;
            if(large)SurveyLayer(player.transform.position);
            Vector2 own=layout.Pixel(player.transform.position);
            var span=layout.southEast-layout.northWest;
            var target=ChartWindow(vp);
            if(large){
                float ratio=Mathf.Min(vp.width*.89f/span.x,vp.height*.708f/span.y);
                var center=new Vector2(vp.center.x,Screen.height-vp.center.y+vp.height*.019f);
                target=new Rect(center-span*(ratio*.5f),span*ratio);
                surveyArea=new Rect(layout.northWest,span);
            }else{
                float size=Mathf.Min(SurveyMetres()/layout.metresPerPixel,Mathf.Min(span.x,span.y));
                var start=own-Vector2.one*(size*.5f);
                start.x=Mathf.Clamp(start.x,layout.northWest.x,layout.southEast.x-size);
                start.y=Mathf.Clamp(start.y,layout.northWest.y,layout.southEast.y-size);
                surveyArea=new Rect(start,Vector2.one*size);
            }
            atlasRect=target;
            GUI.depth=-24;
            try{
                float bar=(large?26:17)*u;
                if(large)InkBox(new Rect(vp.xMin,Screen.height-vp.yMax,vp.width,vp.height),new Color(.004f,.012f,.035f,.83f));
                InkBox(SurveyBack(target,bar,large),chartInk);
                InkBox(new Rect(target.x-1,target.y-1,target.width+2,target.height+2),chartLine);
                GUI.color=large?new Color(.87f,.88f,.92f):new Color(.83f,.86f,.90f);
                var uv=new Rect((surveyArea.x-layout.northWest.x)/span.x,(layout.southEast.y-surveyArea.yMax)/span.y,
                    surveyArea.width/span.x,surveyArea.height/span.y);
                GUI.DrawTextureWithTexCoords(target,survey,uv);
                SurveyPlan(u);
                if(large){
                    var gridColor=new Color(.81f,.93f,.98f,.19f);
                    for(int i=0;i<8;i++){
                        float x=target.x+i*target.width/8;
                        if(i>0)InkBox(new Rect(x,target.y,1,target.height),gridColor);
                        ChartText(new Rect(x,target.y-bar,target.width/8,bar),14*u,chartLine,bands[i]);
                    }
                    for(int i=0;i<6;i++){
                        float y=target.y+i*target.height/6;
                        if(i>0)InkBox(new Rect(target.x,y,target.width,1),gridColor);
                        ChartText(new Rect(target.x-bar,y,bar,target.height/6),14*u,chartLine,strips[i]);
                    }
                    ChartText(new Rect(target.x,target.yMax,target.width*.33f,bar),chartRoom==null?15*u:12*u,chartLine,chartRoom==null?surveyCode:chartLayer);
                    ChartText(new Rect(target.x+target.width*.33f,target.yMax,target.width*.37f,bar),14*u,NoAllies?enemyInk:TacticalTint(PlayerTeam),NoAllies?"ENEMIES":"YOUR TEAM");
                    ChartText(new Rect(target.x+target.width*.70f,target.yMax,target.width*.30f,bar),14*u,Color.white,"M / N   CLOSE");
                }else{
                    if(chartRoom!=null)ChartText(new Rect(target.x,target.yMax,target.width,bar),11.5f*u,chartLine,chartLayer);
                    else ChartText(new Rect(target.x,target.yMax,target.width,bar),12*u,Color.white,chartLayer==null?"M / N":"STREET    M / N");
                }
                float m=large?(span.x*layout.metresPerPixel>610?100:50):chartRoom==null?25:chartStorey<0?10:5;
                float length=m*target.width/(surveyArea.width*layout.metresPerPixel);
                float baseX=target.xMax-length-7*u,baseY=target.yMax-6*u;
                InkBox(new Rect(baseX-1,baseY-15*u,length+2,18*u),chartInk);
                InkBox(new Rect(baseX,baseY,length,2),chartLine);
                ChartText(new Rect(baseX,baseY-16*u,length,16*u),12*u,Color.white,m==100?"100 M":m==50?"50 M":m==25?"25 M":m==10?"10 M":"5 M");
                var north=new Rect(target.x+3*u,target.y+3*u,19*u,19*u);
                InkBox(north,chartInk);ChartText(north,14*u,Color.white,"N");
                GUI.color=old;
                MatchDrawMap(target,projectSurvey);
                BeginChart();
                var me=ChartPoint(player.transform.position);
                me.x=Mathf.Clamp(me.x,target.x+3*u,target.xMax-3*u);
                me.y=Mathf.Clamp(me.y,target.y+3*u,target.yMax-3*u);
                chartObstacles[chartCount++]=BlipBox(me,14*u+1);
                chartObstacles[chartCount++]=north;
                chartObstacles[chartCount++]=new Rect(baseX-2,baseY-17*u,length+4,19*u);
                foreach(var token in cargo){
                    if(!token.visible)continue;
                    var at=ChartPoint(token.position);
                    if(!target.Contains(at))continue;
                    int sign=SurveyDirection(token.position);
                    chartObstacles[chartCount++]=BlipBox(at,sign!=0?13*u:token.value>=3?7:5);
                    SurveyArrow(at-Vector2.up*(sign*(8+4*u)),sign,1.5f*u,ValleyOsd.Yellow);
                }
                chartPriority=chartCount;
                SurveyAccess("Stairs",false,u);
                SurveyAccess("Lift",true,u);
                chartPriority=chartCount;
                float radius=Mathf.Max(1.75f,(large?3f:2.2f)*u);
                bool hostile=NoAllies;
                foreach(var unit in player.rivals){
                    if(!unit||!unit.isActiveAndEnabled||unit.Fallen||unit.Health<=0)continue;
                    if(!MapUnit(unit))continue;
                    var point=unit.Position;
                    int team=TeamOf(unit);
                    if(!SurveyUnit(point,team))continue;
                    var at=ChartPoint(point);
                    if(!target.Contains(at))continue;
                    int sign=SurveyDirection(point);
                    var tint=hostile?enemyInk:TacticalTint(team);
                    if(!hostile&&ValleyBlock.Active&&StackUnit(at,sign,radius,u,tint))continue;
                    chartObstacles[chartCount++]=BlipBox(at,hostile&&sign!=0?radius+4*u:radius+2);
                    if(hostile){
                        var mark=BlipBox(at,radius);
                        enemyDots[enemyCount++]=mark;
                        ReviewHudDraw?.Invoke(unit.transform,large?"HUNT MAP":"HUNT RADAR",true,mark);
                    }else PlotActor(at,tint,radius);
                    SurveyArrow(at-Vector2.up*sign*(radius+4*u),sign,u,tint);
                }
                foreach(var site in sites){
                    if(!site.available||!MapSite(site,out var objective))continue;
                    var centre=TacticalSite(site,objective);
                var xy=ChartPoint(centre);
                if(worldCheck&&objective!=null&&!objective.home){
                    chartSamples++;
                    float delta=Vector2.Distance(xy,ChartPoint(objective.point));
                    chartError=Mathf.Max(chartError,delta);
                    if(delta>.08f)worldErrors++;
                }
                    if(!target.Contains(xy))continue;
                    int owner=Ownership(site.label);
                    var c=NoAllies&&owner>=0?enemyInk:TacticalTint(owner);
                    var lev=objective?.level;
                    int direction=SurveyDirection(centre,lev);
                    string label=site.label;
                    if(lev!=null&&lev.Indoor)label+=large?" "+lev.caption:" "+Storey(lev.floor);
                    float h=(large?21:16)*u,w=label.Length>1?h*(label.Length*.5f+.5f):h;
                    float extra=direction==0?0:9*u;
                    float mark=objective!=null&&objective.contested?h*.58f:0;
                    var tag=SiteCaption(xy,w+mark+extra,h);
                    if(!tag.Contains(xy)){
                        // A short dotted leader preserves the site's actual
                        // position, including when a friendly is standing on it.
                        var end=new Vector2(Mathf.Clamp(xy.x,tag.xMin,tag.xMax),Mathf.Clamp(xy.y,tag.yMin,tag.yMax));
                        for(int dot=0;dot<4;dot++){
                            var at=Vector2.Lerp(xy,end,dot*.25f);
                            if(chartObstacles[0].Contains(at))continue;
                            InkBox(BlipBox(at,dot==0?1.8f:.88f),c);
                        }
                    }
                    var reserve=new Rect(tag.x-1,tag.y-1,tag.width+2,tag.height+2);
                    chartObstacles[chartCount++]=chartObstacles[chartPriority];
                    chartObstacles[chartPriority++]=reserve;
                    InkBox(tag,chartInk);
                    if(mark>0){
                        ChartText(new Rect(tag.xMax-mark,tag.y,mark,h),(large?15:12)*u,ValleyOsd.Yellow,"!");
                        tag.width-=mark;
                    }
                    if(direction!=0){
                        SurveyArrow(new Vector2(tag.x+5*u,tag.center.y-direction*2*u),direction,1.6f*u,c);
                        tag.xMin+=extra;
                    }
                    ChartText(tag,(large?15:12)*u,c,label);
                }
                var heading=layout.Pixel(player.transform.position+player.view.transform.forward)-own;
                var matrix=GUI.matrix;
                try{
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(heading.x,-heading.y)*Mathf.Rad2Deg,me);
                    InkBox(new Rect(me.x-2*u,me.y-13*u,4*u,15*u),chartInk);
                    InkBox(new Rect(me.x-u,me.y-12*u,2*u,13*u),Color.white);
                    for(int i=0;i<3;i++){
                        var arrow=new Rect(me.x-(2+i*2)*u,me.y+(-6+3*i)*u,(4+i*4)*u,3.5f*u);
                        InkBox(new Rect(arrow.x-1,arrow.y-1,arrow.width+2,arrow.height+2),chartInk);
                        InkBox(arrow,ValleyOsd.Yellow);
                    }
                }finally{GUI.matrix=matrix;}
                // Preserve contacts directly under the heading and site leaders.
                if(hostile)PlotEnemies();
            }finally{GUI.color=old;GUI.depth=z;}
        }
    }
}
