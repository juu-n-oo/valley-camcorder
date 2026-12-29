using UnityEngine;
using System.Collections.Generic;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyRiffles
    {
        internal readonly struct BankSeat
        {
            internal readonly Vector3 foot,inland;
            internal readonly float height,width;
            internal readonly int reach;
            internal BankSeat(Vector3 p, Vector3 dir, float up, int route,float radius)
            {foot=p;inland=dir;height=up;reach=route;width=radius;}
        }
        internal readonly List<BankSeat> outcrops=new(168);

        // Use the same three weathered Blender masters and the existing 32 m
        // physics cells. No separate visual and collision representations.
        // Keep runs of open bank between clusters for bikes and fording.
        void FitOutcrops(ValleyGroundSurface ground)
        {
            if(!granite[0]||!granite[1]||!granite[2])return;
            var sequence=new System.Random(2713);
            float Range01(float a,float b)=>Mathf.Lerp(a,b,(float)sequence.NextDouble());
            int[] placed=new int[6];
            // Match the playable chart. Its downstream border is above
            // the detached scenic reach, between the weir and station 320.
            var source=Resources.Load<TextAsset>("HwayangStrategic");
            var field=source?JsonUtility.FromJson<ValleyStrategicLayout>(source.text):null;
            if(field!=null&&!field.Register(map))field=null;
            bool Floor(Vector3 p,int reach,out float y)
            {
                if(reach>0&&bed.Sample(p,out y))return true;
                return ground.Sample(p,out y);
            }

            bool Stamp(Vector3 p,Vector3 inland,int reach,int side,float height)
            {
                if(!(field?.Contains(p)??map.Walkable(p))||!Floor(p,reach,out float y))return false;
                p.y=y;
                float level=map.WaterLevel(p);
                if(y<level-.22f||y>level+1.45f)return false;
                // Protect road crossings, the weir throat, piers and the bridgeheads.
                if(Mathf.Abs(p.z-165.27f-(p.x+42.1f)*.531f)<6.8f||
                   Mathf.Abs(p.x+331.6f+(p.z+410.82f)*.072f)<9||
                   Mathf.Abs(p.z+map.weir.crest+(p.x-map.weir.x)*map.weir.skew)<10||
                   Mathf.Abs(p.z+10)<6&&p.x>41)return false;
                var tangent=Vector3.Cross(inland,Vector3.up);
                if(!Floor(p+inland*1.16f,reach,out float back)||
                   !Floor(p-inland,reach,out float front)||
                   !Floor(p+tangent*1.3f,reach,out float up)||
                   !Floor(p-tangent*1.3f,reach,out float down)||
                   Mathf.Abs(up-down)>.82f||Mathf.Abs(back-front)>.91f)return false;
                foreach(var mark in outcrops)if((mark.foot-p).sqrMagnitude<7.8f*7.8f)return false;
                foreach(var point in map.landmarks)
                    if((ValleyManifest.Point(point.at)-p).sqrMagnitude<121)return false;
                // A cross section on a different level must not populate the deck.
                if(Physics.CheckCapsule(p+Vector3.up*1.16f,p+Vector3.up*2.53f,1.07f,
                       Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
                int shape=sequence.Next(3);
                float width=Range01(1.03f,1.53f)*Mathf.Sqrt(height);
                var turn=Quaternion.LookRotation(inland,Vector3.up)*Quaternion.Euler(0,Range01(-31,31),0);
                var crown=p-Vector3.up*.095f;
                Add(shape+7,crown,new Vector3(width,(height+.095f)/granite[shape].bounds.max.y,width*Range01(.63f,.95f)),turn,0);
                int section=reach==0&&-p.z-(p.x-map.weir.x)*map.weir.skew<map.weir.toe?1:reach;
                outcrops.Add(new BankSeat(p,inland,height,section,width));
                placed[section*2+side]++;
                for(int i=0;i<3;i++){
                    var pos=p+tangent*(Range01(.7f,1.19f)*width*(i==1?-1:1))-inland*Range01(.21f,1.21f);
                    if(!Floor(pos,reach,out var floor)||Mathf.Abs(floor-y)>.48f)continue;
                    pos.y=floor-.036f;
                    float size=Range01(.21f,.69f);
                    var spin=Quaternion.Euler(0,Range01(0,360),0);
                    Add(7+sequence.Next(3),pos,new Vector3(size,size*Range01(.63f,1.2f),size*Range01(.53f,1.15f)),spin,size>.52f?0:1);
                }
                return true;
            }

            for(int side=0;side<2;side++){
                int sign=side==0?-1:1;
                float next=316-Range01(1,16);
                foreach(var s in map.river){
                    if(-s.z>next||s.z>181)continue;
                    var at=new Vector3(side==0?s.left:s.right,0,-s.z);
                    float height=Range01(.86f,1.59f);
                    // Trace both ways from the surveyed waterline, in case
                    // the finished bed was cut back or a shoulder was raised.
                    float bias=Range01(-1.1f,2.8f);
                    for(int probe=0;probe<8;probe++){
                        float slide=bias+(probe%2==0?1:-1)*probe*.58f;
                        var right=Vector3.right*sign;
                        if(!Stamp(at+right*slide,right,0,side,height))continue;
                        next=-s.z-Range01(9.2f,20.5f);
                        break;
                    }
                }
                for(int reach=0;reach<routes.Length;reach++){
                    var trace=routes[reach];
                    for(int j=30+side*5;j<trace.Length-24;j+=sequence.Next(5,12)){
                        var anchor=trace[j];
                        if(field!=null&&reach==0&&!field.Contains(new Vector3(anchor.x,0,anchor.y)))continue;
                        var along=trace[j+1]-trace[j-1];
                        var right=sign*new Vector3(-along.y,0,along.x).normalized;
                        // The narrow east service track is left open.
                        var at=new Vector3(anchor.x,0,anchor.y);
                        float bias=Range01(.78f,.94f);
                        for(int k=0;k<5;k++){
                            var p=at+right*(anchor.z*(bias-.029f*k));
                            if(Stamp(p,right,reach+1,side,Range01(.81f,1.46f)))break;
                        }
                    }
                }
            }
            Debug.Log($"RIPARIAN main={placed[0]}/{placed[1]} lower={placed[2]}/{placed[3]} upper={placed[4]}/{placed[5]} total={outcrops.Count}");
        }
    }
}
