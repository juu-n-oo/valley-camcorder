using System;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        // Offline cost-to-go on the two clearance maps. No live collider
        // queries, A* allocation or path lists during objective comparison.
        sealed class StreetGrid {
            readonly byte[] data;
            readonly int width,height,step,count,cells,start;
            readonly int[] stride;
            readonly Vector2[] gates;
            internal int guided,miss,ignored;
            int Read(int offset)=>BitConverter.ToInt32(data,offset);
            internal StreetGrid(byte[] raw){
                data=raw;
                if(data.Length<20||data[0]!='U'||data[1]!='L'||data[2]!='0'||data[3]!='1')return;
                width=Read(4);height=Read(8);step=Read(12);count=Read(16);
                if(width<4||height<4||step<1||step>10||count<2||count>64||
                    20+8*count+4L*width*height*count!=data.Length)return;
                start=20+8*count;cells=width*height;
                stride=new[]{1,width+1,width,width-1,-1,-1-width,-width,1-width};
                gates=new Vector2[count];
                for(int i=0;i<count;i++)gates[i]=new Vector2(Read(20+8*i),Read(24+8*i));
            }
            internal bool Ready=>gates!=null;
            int Gate(Vector2 dest,float range){
                float best=range*range;int goal=-1;
                for(int i=0;i<count;i++){
                    float gap=(gates[i]-dest).sqrMagnitude;
                    if(gap<best){goal=i;best=gap;}
                }
                return goal;
            }
            int Cell(Vector2 p){
                int x=Mathf.RoundToInt(p.x/step),y=Mathf.RoundToInt(p.y/step);
                return x<1||x>=width-1||y<1||y>=height-1?-1:x+y*width;
            }
            int Map(int goal,bool wide)=>start+2*cells*(goal+(wide?count:0));
            Vector2 Point(int cell)=>new Vector2(cell%width*step,cell/width*step);
            internal float Cost(Vector2 from,Vector2 to,bool wide,float direct){
                if(direct<16)return direct;
                int goal=Gate(to,8),at=Cell(from);
                if(goal<0||at<0)return direct;
                var units=data[Map(goal,wide)+cells+at];
                if(units==255)return direct;
                return Mathf.Max(direct,units*3);
            }
            // Only shortcut inside the clearance envelope. Crossing the corner
            // of a garage opening would otherwise bypass the cost field.
            bool OpenLine(int map,int a,int b){
                int x=a%width,y=a/width,dx=b%width-x,dy=b/width-y;
                int n=Math.Max(Math.Abs(dx),Math.Abs(dy));
                int prev=a;
                for(int i=1;i<=n;i++){
                    int j=x+Mathf.RoundToInt((float)(dx*i)/n)+(y+Mathf.RoundToInt((float)(dy*i)/n))*width;
                    if(data[map+j]==255)return false;
                    if(j%width!=prev%width&&j/width!=prev/width&&
                      (data[map+j%width+(prev/width)*width]==255||data[map+prev%width+(j/width)*width]==255))return false;
                    prev=j;
                }
                return true;
            }
            internal bool Aim(Vector2 from,Vector2 to,bool wide,out Vector2 waypoint){
                waypoint=to;
                if((to-from).sqrMagnitude<16*16)return false;
                int goal=Gate(to,12),at=Cell(from);
                if(goal<0||at<0)return false;
                int map=Map(goal,wide);
                if(data[map+at]==255){miss++;return false;}
                int current=at,chosen=at;
                for(int i=0;i<(wide?9:6);i++){
                    byte next=data[map+current];
                    if(next>=8)break;
                    current+=stride[next];
                    if(!OpenLine(map,at,current))break;
                    chosen=current;
                }
                if(chosen==at||(Point(chosen)-from).sqrMagnitude<4)return false;
                waypoint=Point(chosen);return true;
            }
            internal bool Connected(){
                foreach(var site in gates){
                    int cell=Cell(site);
                    if(cell<0)return false;
                    for(int i=0;i<count;i++)
                        if(data[Map(i,false)+cell]==255||data[Map(i,true)+cell]==255)return false;
                }
                return true;
            }
        }
        StreetGrid streets;
        void PrepareStreets(){
            streets=null;
            if(!ValleyBlock.Active)return;
            var resource=Resources.Load<TextAsset>("UpperLanes");
            if(resource){
                var grid=new StreetGrid(resource.bytes);
                if(grid.Ready){streets=grid;return;}
            }
            Debug.LogWarning("MATCH invalid UpperLanes. Using local navigation.");
        }
        float TravelCost(ValleyCharacterDemo actor,Vector3 from,Vector3 goal){
            float direct=Vector3.Distance(from,goal);
            if(streets==null||direct<16)return direct;
            return streets.Cost(layout.Pixel(from),layout.Pixel(goal),actor.armor||actor.patrolBike,direct);
        }
        bool ViaStreet(ValleyCharacterDemo unit,BattleMember member,ref Vector3 goal,ref float radius){
            if(streets==null||unit.BusyContact||unit.RoomAssault||unit.Swimming||
                member.duty is BattleDuty.Retreat or BattleDuty.Resupply or BattleDuty.Evade or BattleDuty.Sniper)return false;
            var from=unit.Position;
            bool wide=unit.armor||unit.patrolBike;
            if(!streets.Aim(layout.Pixel(from),layout.Pixel(goal),wide,out var target))return false;
            var next=layout.World(target);
            // The map is 2D. Probe the next street at the actor's current grade,
            // including raised yards and underground decks.
            next.y=from.y;
            // Slightly separate squadmates laterally, still inside their baked
            // corridor. Keep the existing movement and collision checks in charge.
            float offset=((FormationWave(member.index)%3)-1)*(wide?.55f:.34f);
            var forward=Vector3.ProjectOnPlane(next-from,Vector3.up).normalized;
            next+=Vector3.Cross(Vector3.up,forward)*offset;
            if(!Survey(next,out var pad)||Mathf.Abs(pad.y-from.y)>4||
               player.world.Map.UnsafeBank(pad)||player.world.Map.RiverAbove(pad+Vector3.up*.16f)){
                streets.ignored++;return false;
            }
            goal=pad;radius=wide?1.45f:.64f;
            streets.guided++;return true;
        }
    }
}
