using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        // Use the same projected metres as the survey. In the hall the roof
        // photograph is covered by a plan of the playable part of this storey.
        // The expanded chart keeps both neighbourhoods visible at all times.
        ValleyTower.Address chartRoom;
        int chartStorey;
        string chartType,chartLayer;
        bool floorAscent;

        static string Storey(int floor)=>floor<0?"B"+(-floor):floor+"F";
        void SurveyLayer(Vector3 feet){
            if(!ValleyBlock.Active||!ValleyTower.TryLocate(feet,out int address,out int floor,out string room)){
                chartRoom=null;chartStorey=0;chartType="Street";
                chartLayer=ValleyBlock.Active?"STREET":null;return;
            }
            if(chartRoom!=null&&chartRoom.number==address&&chartStorey==floor&&chartType==room&&
                chartRoom==ValleyTower.Find(address))return;
            chartRoom=ValleyTower.Find(address);
            chartStorey=floor;chartType=room;
            chartLayer=room=="Deck"?"PARKING  "+Storey(floor):
                address+"   "+Storey(floor)+"   "+room.ToUpperInvariant();
        }
        float SurveyMetres(){
            if(chartRoom==null)return 128;
            if(chartRoom.first<0)return 54;
            return chartRoom.layout=="gallery"?35:26;
        }
        // North-up projection. The kit can rotate freely relative to the
        // texture, so draw all four sides in projected space, clipped to chart.
        void SurveyStroke(Vector2 a,Vector2 b,float width,Color color){
            float d=Vector2.Distance(a,b);
            if(d<.03f)return;
            Vector2 delta=(b-a)/d;
            float first=0,last=d;
            for(int i=0;i<2;i++){
                float min=atlasRect.min[i]+width,max=atlasRect.max[i]-width;
                if(Mathf.Abs(delta[i])<.0001f){if(a[i]<min||a[i]>max)return;continue;}
                float x=(min-a[i])/delta[i],y=(max-a[i])/delta[i];
                first=Mathf.Max(first,Mathf.Min(x,y));last=Mathf.Min(last,Mathf.Max(x,y));
            }
            if(last<=first)return;
            var start=a+delta*first;
            var save=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
            InkBox(new Rect(start.x,start.y-width*.5f,last-first,width),color);
            GUI.matrix=save;
        }
        Vector2 FloorXY(float x,float z)=>ChartPoint(chartRoom.World(new Vector3(x,0,z),chartStorey));
        void SurveyArea(float left,float back,float right,float front,Color tint,float w){
            var a=FloorXY(left,back);var b=FloorXY(right,back);
            var c=FloorXY(right,front);var d=FloorXY(left,front);
            SurveyStroke(a,b,w,tint);SurveyStroke(b,c,w,tint);
            SurveyStroke(c,d,w,tint);SurveyStroke(d,a,w,tint);
        }
        void SurveyPlan(float u){
            if(chartRoom==null||OpenSurvey)return;
            var a=chartRoom;
            InkBox(atlasRect,new Color(.022f,.068f,.123f,.966f));
            float left=-a.width*.5f,right=-left,front=a.depth*.5f;
            float wall=Mathf.Max(1.16f,u*1.6f);
            var secondary=new Color(.37f,.66f,.79f,.79f);
            if(a.layout=="gallery"||a.layout=="salmon"){
                float edge=a.threshold[2];
                if(a.layout!="gallery"){left=-3.58f;right=3.58f;}
                SurveyArea(left,edge,right,front,chartLine,wall);
                SurveyArea(-3.45f,edge-4.05f,.04f,edge,secondary,wall);
                SurveyArea(.2f,edge-2.72f,2.96f,edge,secondary,wall);
                if(a.number==314&&chartStorey==a.first){
                    SurveyArea(-9.35f,-front,-6.65f,edge,secondary,wall);
                    SurveyArea(5.65f,-front,8.35f,edge,secondary,wall);
                }
            }else SurveyArea(left,-front,right,front,chartLine,wall);
            if(a.first<0&&ValleyQuarter.Site&&ValleyQuarter.Site.parking){
                var cars=ValleyQuarter.Site.parking.items;
                var paint=new Color(.36f,.61f,.73f,.63f);
                if(cars!=null)foreach(var car in cars){
                    if(!car||!car.site.lower||!car.isActiveAndEnabled)continue;
                    var pos=car.transform.position;
                    var mid=ChartPoint(pos);
                    if(!atlasRect.Contains(mid))continue;
                    var axis=car.transform.forward*(car.spec.size[2]*.5f);
                    float beam=car.spec.size[0]*atlasRect.width/(surveyArea.width*layout.metresPerPixel);
                    SurveyStroke(ChartPoint(pos-axis),ChartPoint(pos+axis),beam,paint);
                }
            }
            if(chartStorey==a.first&&a.first>0){
                var door=ChartPoint(a.Node(a.gate,a.first));
                SurveyStroke(door,ChartPoint(a.Node(a.inside,a.first)),wall*2,ValleyOsd.Yellow);
            }
            var route=ValleyTower.Stairs(a.number,a.first<0?a.first:Mathf.Min(chartStorey,a.top-1));
            for(int i=1;i<route.Count;i++){
                // The next floor lies directly over this one.
                SurveyStroke(ChartPoint(route[i-1]),ChartPoint(route[i]),wall,secondary);
            }
        }
        bool ScopePost(BattlePost p){
            if(chartRoom==null)return !p.InBuilding;
            return p.InBuilding&&p.level.building==chartRoom.number&&p.level.floor==chartStorey;
        }
        bool SurveyUnit(Vector3 at,int team){
            // The small chart is still clipped to its map rectangle. The arrows
            // preserve floor direction even for hostiles above or below Najin.
            if(!ValleyBlock.Active||NoAllies)return true;
            if(!ValleyTower.TryLocate(at,out int house,out int floor,out _))return chartRoom==null||OpenSurvey;
            if(chartRoom!=null&&house==chartRoom.number&&floor==chartStorey)return true;
            // Other floors are visible as team information only on the overview.
            return OpenSurvey&&team==PlayerTeam;
        }
        int SurveyDirection(Vector3 at,MatchLevelSite site=null){
            if(!ValleyBlock.Active)return 0;
            if(site!=null&&site.Indoor&&chartRoom!=null&&site.building==chartRoom.number)
                return site.floor.CompareTo(chartStorey);
            if(chartRoom==null&&(site==null||!site.Indoor)&&
                !ValleyTower.TryLocate(at,out _,out _,out _))return 0;
            float rise=at.y-player.transform.position.y;
            return rise>1.25f?1:rise< -1.25f?-1:0;
        }
        void SurveyArrow(Vector2 tip,int sign,float size,Color tint){
            if(sign==0||!atlasRect.Contains(tip))return;
            for(int k=0;k<3;k++){
                float half=(.6f+k)*size;
                float y=tip.y+sign*k*size;
                if(tip.x-half<atlasRect.xMin||tip.x+half>atlasRect.xMax||y<atlasRect.y||y+size>atlasRect.yMax)return;
                InkBox(new Rect(tip.x-half,y,2*half,size),tint);
            }
        }
        void SurveyAccess(string kind,bool lift,float u){
            if(chartRoom==null||OpenSurvey||!ValleyTower.TryNode(chartRoom.number,chartStorey,kind,out var pin))return;
            var pos=ChartPoint(pin);
            if(!atlasRect.Contains(pos))return;
            float size=17*u;
            var tag=SiteCaption(pos,size,size);
            chartObstacles[chartCount++]=tag;
            var c=lift?ValleyOsd.Yellow:chartLine;
            SurveyStroke(pos,tag.center,Mathf.Max(1,u),c);
            InkBox(tag,chartInk);
            InkBox(new Rect(tag.x,tag.yMax-u,size,u),c);
            if(lift){
                InkBox(new Rect(tag.center.x-.5f*u,tag.y+3*u,u,11*u),c);
                SurveyArrow(tag.center+new Vector2(-3.65f,-3.6f)*u,1,1.26f*u,c);
                SurveyArrow(tag.center+new Vector2(3.65f,3.6f)*u,-1,1.26f*u,c);
            }else{
                for(int i=0;i<3;i++)InkBox(new Rect(tag.x+(3+i*3.6f)*u,tag.y+(11-i*3.4f)*u,
                    3.8f*u,(2+i*3.4f)*u),c);
            }
        }
        bool StackUnit(Vector2 pos,int sign,float radius,float u,Color color){
            for(int i=chartPriority;i<chartCount;i++){
                if(!chartObstacles[i].Contains(pos))continue;
                var at=chartObstacles[i].center;
                SurveyArrow(at-Vector2.up*sign*(radius+4*u),sign,u,color);
                return true;
            }
            return false;
        }
        static void PinTrail(Vector2 actual,Rect pin,float scale){
            if(pin.Contains(actual))return;
            var c=GUI.color;
            var near=new Vector2(Mathf.Clamp(actual.x,pin.x,pin.xMax),Mathf.Clamp(actual.y,pin.y,pin.yMax));
            int dots=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(actual,near)/(6*scale)),1,28);
            for(int i=0;i<dots;i++){
                var xy=Vector2.Lerp(actual,near,(float)i/dots);
                InkBox(BlipBox(xy,(i==0?2.3f:1.1f)*scale),chartLine);
            }
            GUI.color=c;
        }
        string LevelName(string id){
            return levelSites.TryGetValue(id,out var level)&&level.Indoor?id+"   "+level.caption:id;
        }
        static float PinWidth(string id,float h,MatchLevelSite level)=>level!=null&&level.Indoor?
            h*2.28f:id.Length>1?h*2.25f:h;
        Rect RoomPin(Rect anchor,float scale){
            // A projected upper-floor icon may lie exactly over a street
            // objective. The reserved box also becomes its actual hit target.
            var best=anchor;float penalty=float.MaxValue;
            for(int i=0;i<27;i++){
                var r=anchor;
                int row=(i%9+1)/2;
                r.y+=(i%2==0?-row:row)*(anchor.height+3*scale);
                r.x+=(i<9?0:i<18?1:-1)*(anchor.width+4*scale);
                r.x=Mathf.Clamp(r.x,4*scale,Mathf.Max(4*scale,Screen.width-r.width-4*scale));
                float cost=r.y<97*scale||r.yMax>Screen.height-124*scale?1000:0;
                for(int j=0;j<bayObstacleCount;j++)if(r.Overlaps(bayObstacles[j]))cost+=10000;
                if(cost<penalty){best=r;penalty=cost;}
                if(cost==0)break;
            }
            return best;
        }
        void LevelTitle(Rect r,string id,MatchLevelSite level,Color color,bool play){
            float h=r.height;
            if(level==null||!level.Indoor){
                Print(r,digits,h*.6f,color,id);return;
            }
            string tip="";
            if(play){
                float rel=level.centre.y-player.transform.position.y;
                tip=rel>1.25f?" ^":rel< -1.25f?" v":"";
            }
            Print(new Rect(r.x,r.y,r.width,h*.51f),digits,h*.42f,color,id+tip);
            Print(new Rect(r.x,r.y+h*.48f,r.width,h*.49f),digits,h*.34f,color,level.caption);
        }
        bool FloorLanding=>stage==Stage.Descending&&selected!=null&&
            levelSites.TryGetValue(selected.label,out var level)&&level.Indoor;
        void ShadeVertical(){
            if(Event.current.type!=EventType.Repaint)return;
            bool ascending=floorAscent&&stage==Stage.Ascending;
            if(!ascending&&!FloorLanding)return;
            float alpha=ascending?Mathf.Clamp01(elapsed/.14f)*Mathf.Clamp01((1.26f-elapsed)/.32f):
                Mathf.Clamp01((elapsed-1.98f)/.32f)*Mathf.Clamp01((3.5f-elapsed)/.14f);
            if(alpha<=0)return;
            var prev=GUI.color;var m=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            InkBox(new Rect(0,0,Screen.width,Screen.height),new Color(.003f,.011f,.032f,alpha));
            GUI.color=prev;GUI.matrix=m;
        }
    }
}
