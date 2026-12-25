using System;
using UnityEngine;

namespace ValleyCamcorder
{
    [Serializable] internal sealed class ValleyLocation
    {
        [Serializable] sealed class Place
        {
            public string name;
            public float[] at;
            public float yaw,width,depth;
            public int storeys;
            public Vector3 Local(Vector3 point)
                => Quaternion.Inverse(ValleyManifest.Turn(yaw))*(point-ValleyManifest.Point(at));
        }

        [Serializable] sealed class Route
        {
            public string name;
            public float radius;
            public float[] points;
            public bool Near(Vector2 p)
            {
                var limit=radius*radius;
                for(int i=2;i<points.Length;i+=2)
                {
                    var a=new Vector2(points[i-2],points[i-1]);
                    var b=new Vector2(points[i],points[i+1]);
                    if(p.x<Mathf.Min(a.x,b.x)-radius || p.x>Mathf.Max(a.x,b.x)+radius ||
                       p.y<Mathf.Min(a.y,b.y)-radius || p.y>Mathf.Max(a.y,b.y)+radius) continue;
                    var line=b-a;
                    var t=Mathf.Clamp01(Vector2.Dot(p-a,line)/Mathf.Max(.00001f,line.sqrMagnitude));
                    if((p-a-line*t).sqrMagnitude<limit) return true;
                }
                return false;
            }
        }

        [SerializeField] float level;
        [SerializeField] Place[] rooms,bridges,zones;
        [SerializeField] Route[] routes;
        internal float[] MainRoad=>Array.Find(routes,r=>r.name=="HWAYANGDONG ROAD")?.points;
        internal float[] Approach=>Array.Find(routes,r=>r.name=="CHAEUNAM ROAD").points;
        internal void Drains(System.Collections.Generic.List<(Vector3 point,Vector3 facing)> outlets){
            foreach(var room in rooms)for(int side=-1;side<=1;side+=2){
                // The traditional halls use tiled eaves without metal downpipes.
                if(room.storeys<=1&&room.name is not ("RESTROOMS" or "VISITOR CENTER" or "VALLEY STORE" or "RIVERSIDE SHELTER"))continue;
                var local=new Vector3(side*(room.width*.5f-.24f),.104f,-side*(room.depth*.5f+.183f));
                var turn=ValleyManifest.Turn(room.yaw);
                outlets.Add((ValleyManifest.Point(room.at)+turn*local,turn*Vector3.back*side));
            }
        }
        internal Vector3 RoadGoal(ValleyManifest map,Vector3 at,Vector3 target)
        {
            if(bridges==null)return target;
            var dir=Vector3.ProjectOnPlane(target-at,Vector3.up);
            float distance=dir.magnitude;
            if(distance<(ValleyWeather.Storm?1:4))return target;
            dir/=distance;
            bool across=false;
            float stride=ValleyWeather.Storm?Mathf.Clamp(distance/90,.8f,3):Mathf.Max(2,distance/90);
            for(float d=stride;d<distance;d+=stride){
                var probe=at+dir*d;
                probe.y=map.WaterLevel(probe)-.1f;
                if(map.RiverAbove(probe)){
                    if(ValleyWeather.Storm&&Physics.Raycast(probe+Vector3.up*4,Vector3.down,out var ground,7,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&ground.point.y>probe.y+.16f&&ground.normal.y>.7f)continue;
                    across=true;break;
                }
            }
            if(!across)return target;
            // Compare both ends against the curved channel rather than the
            // infinite perpendicular bisector of a distant bridge.
            int Bank(Vector3 point){
                var rows=map.river;
                if(rows==null||rows.Length<2||-point.z<rows[0].z||-point.z>rows[^1].z)return 0;
                int i=Mathf.Clamp(Mathf.RoundToInt((-point.z-rows[0].z)/(rows[1].z-rows[0].z)),0,rows.Length-1);
                return point.x<(rows[i].left+rows[i].right)*.5f?-1:1;
            }
            int from=Bank(at),to=Bank(target);
            float best=float.PositiveInfinity;
            var goal=target;
            foreach(var bridge in bridges){
                var here=bridge.Local(at);
                var there=bridge.Local(target);
                float half=bridge.width*.5f;
                var line=ValleyManifest.Turn(bridge.yaw)*Vector3.right;
                bool crossChannel=ValleyWeather.Storm&&from*to<0&&Mathf.Abs(line.x)>.6f;
                if(!crossChannel&&here.x*there.x>0&&Mathf.Abs(here.x)>half)continue;
                var axis=line*(crossChannel?to*Mathf.Sign(line.x):Mathf.Sign(there.x));
                var center=ValleyManifest.Point(bridge.at);
                if(ValleyWeather.Storm&&(map.UnsafeBank(center)||map.UnsafeBank(center-axis*half)||map.UnsafeBank(center+axis*half)))continue;
                var entry=center-axis*(half+4);
                var exit=center+axis*(half+4);
                float cost=Vector3.Distance(at,entry)+bridge.width+Vector3.Distance(exit,target);
                if(ValleyWeather.Storm&&Mathf.Abs(here.z)<bridge.depth*.45f&&Mathf.Abs(here.x)<=half+1)return exit;
                if(cost>=best)continue;
                best=cost;
                bool aligned=Mathf.Abs(here.z)<bridge.depth*.42f&&Mathf.Abs(here.x)<half+7;
                goal=aligned?exit:entry;
            }
            return goal;
        }
        internal bool BeneathRoof(Vector3 eye){
            if(rooms==null||level<.1f)return false;
            foreach(var room in rooms){
                var p=room.Local(eye);
                if(p.y>.02f && p.y<room.storeys*level && Mathf.Abs(p.x)<room.width*.5f-.12f &&
                   Mathf.Abs(p.z)<room.depth*.5f-.12f)return true;
            }
            return false;
        }

        public string At(Vector3 point)
        {
            if(rooms==null || level<.1f) return "";
            foreach(var room in rooms)
            {
                var p=room.Local(point);
                if(Mathf.Abs(p.x)>=room.width*.5f-.12f || Mathf.Abs(p.z)>=room.depth*.5f-.12f) continue;
                var floor=Mathf.RoundToInt(p.y/level);
                if(floor>=0 && floor<room.storeys && Mathf.Abs(p.y-floor*level)<.46f)
                    return room.storeys>1 ? room.name+" "+(floor+1)+"F" : room.name;
            }
            foreach(var bridge in bridges)
            {
                var p=bridge.Local(point);
                if(Mathf.Abs(p.x)<bridge.width*.5f && Mathf.Abs(p.z)<bridge.depth*.5f && p.y>=-.08f) return bridge.name;
            }
            foreach(var zone in zones)
            {
                var p=zone.Local(point);
                if(Mathf.Abs(p.x)<zone.width*.5f && Mathf.Abs(p.z)<zone.depth*.5f) return zone.name;
            }
            foreach(var route in routes)
                if(route.Near(new Vector2(point.x,point.z))) return route.name;
            return "";
        }
    }
}
