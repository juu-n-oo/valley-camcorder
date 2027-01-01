using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    // The map owns addresses. Runtime positions come from the actual floor meshes.
    // No synthetic floor is added when a building is missing from the installed map.
#pragma warning disable CS0649
    [Serializable] internal sealed class MatchLevelSet {
        public int version;
        public int[] buildings;
        public MatchLevelSite[] street,posts;
        public MatchLevelMode[] modes;
        public MatchLevelBay[] depots;
    }
    [Serializable] internal sealed class MatchLevelMode {
        public string mode;
        public string[] extra,bays;
        public int[] closed;
    }
    [Serializable] internal sealed class MatchLevelBay {
        public string site,facing;
        public int allow,teams,bikes,cars,exitMeters;
        public bool route;
        public float chance,restockSeconds,floorTolerance,bikeWidth,carWidth;
    }
    [Serializable] internal sealed class MatchLevelSite {
        public string id,name,district,room,node;
        public int building,floor,sector;
        public float height,radiusEast,radiusSouth,value;
        public bool redeploy,lift;
        public string[] links;
        [NonSerialized] internal Vector3 centre,entrance,inside,landing,lobby;
        [NonSerialized] internal ValleyStrategicLayout.Point marker;
        [NonSerialized] internal MatchLevelBay bay;
        [NonSerialized] internal string caption;
        [NonSerialized] internal float stairLength;
        [NonSerialized] internal int arrivals,wrongFloor;

        internal bool Indoor=>building!=0;
        internal bool Accepts(Vector3 feet){
            bool enclosed=ValleyTower.TryLocate(feet,out int house,out int story,out string area);
            if(!Indoor)return !enclosed;
            // Lift shafts never count as a lobby, including when a car
            // passes the height of a post during a long ride.
            return enclosed&&house==building&&story==floor&&area==room&&area!="Lift"&&area!="Stairs";
        }
        internal static float LegLength(int building,int lower){
            var leg=ValleyTower.Stairs(building,lower);
            float length=0;
            for(int i=1;i<leg.Count;i++)length+=Vector3.Distance(leg[i],leg[i-1]);
            return length;
        }
        internal bool Bind(ValleyStrategicLayout layout){
            if(!Indoor||floor==0||radiusEast<=0||radiusSouth<=0||height<=0||string.IsNullOrEmpty(node))return false;
            var address=ValleyTower.Find(building);
            if(address==null||floor<address.first||floor>address.top||
                !ValleyTower.TryNode(building,floor,node,out centre)||!layout.Contains(centre)||
                !ValleyTower.TryNode(building,floor,"Entrance",out entrance)||!layout.Contains(entrance)||
                !ValleyTower.TryNode(building,floor,"Inside",out inside)||
                !ValleyTower.TryNode(building,floor,"Lobby",out lobby)||
                !ValleyTower.TryNode(building,address.first,"Lobby",out landing)||
                !ValleyTower.TryLocate(centre,out int house,out int storey,out string area)||
                house!=building||storey!=floor||area is "Lift" or "Stairs")return false;
            if(room=="Post")room=area;
            if(room!=area)return false;
            if(address.first<0)stairLength=LegLength(building,address.first);
            else for(int f=address.first;f<floor;f++)stairLength+=LegLength(building,f);
            if((floor!=address.first||address.first<0)&&stairLength<1)return false;
            caption=building+" / "+(floor<0?"B"+(-floor):floor+"F");
            marker=new ValleyStrategicLayout.Point{
                id=id,pixel=layout.Pixel(centre),available=true,sector=sector,
                radiusEast=radiusEast,radiusSouth=radiusSouth,height=height,
                value=Mathf.Max(1,value),links=links,noParking=true
            };
            return true;
        }
    }
#pragma warning restore CS0649

    public sealed partial class ValleyStrategicView {
        readonly Dictionary<string,MatchLevelSite> levelSites=new(StringComparer.Ordinal);
        readonly List<MatchLevelSite> levelPosts=new();
        MatchLevelSet levelSet;
        MatchLevelMode levelMode;
        bool haveLevels=>levelSet!=null&&levelMode!=null;
        bool BuildingOpen(int id)=>haveLevels&&Array.IndexOf(levelSet.buildings,id)>=0&&
            (levelMode.closed==null||Array.IndexOf(levelMode.closed,id)<0);

        void ResetLevels(){
            if(streetChart!=null)sites=streetChart;
            streetChart=null;districtDealt=false;
            levelSites.Clear();levelPosts.Clear();
            levelMode=null;levelSet=null;
        }
        void AppendLevelSites(){
            if(levelPosts.Count==0)return;
            // Rebuilding a survey must neither restore the ground copy
            // under a new floor pin nor pick another set of floors.
            streetChart=(Site[])sites.Clone();
            foreach(var p in levelPosts){
                int index=Array.FindIndex(sites,s=>s.label==p.id);
                if(index<0){
                    index=sites.Length;Array.Resize(ref sites,index+1);
                }
                sites[index]=new Site{label=p.id,ground=p.centre,marker=p.centre+Vector3.up*.3f,available=true};
                scores.TryAdd(p.id,new Occupation());
            }
            int total=Array.FindAll(sites,p=>p.available&&p.label.Length==1).Length;
            if(guardSites.Length<total)Array.Resize(ref guardSites,total);
        }
        void InstallLevels(){
            if(!ValleyBlock.Active)return;
            var asset=Resources.Load<TextAsset>("Block/MatchLevels");
            if(!asset)return;
            try{
                levelSet=JsonUtility.FromJson<MatchLevelSet>(asset.text);
                if(levelSet?.version!=1||levelSet.modes==null||levelSet.street==null||
                    levelSet.posts==null||levelSet.buildings==null)return;
                string id=Rules.mode.ToString();
                levelMode=Array.Find(levelSet.modes,m=>m!=null&&m.mode==id);
                if(levelMode==null)return;
                foreach(var p in levelSet.street){
                    if(p==null||p.Indoor||string.IsNullOrEmpty(p.id))continue;
                    p.marker=Array.Find(layout.points,q=>q.id==p.id);
                    if(p.marker==null)continue;
                    p.caption=p.name;
                    if(levelSet.depots!=null)p.bay=Array.Find(levelSet.depots,b=>b!=null&&b.site==p.id);
                    levelSites.TryAdd(p.id,p);
                }
                bool outdoor=BattleRules.Has("--match-ground-only");
                if(!outdoor)PlanDistrict();
                if(!outdoor&&!districtDealt&&levelMode.extra!=null)foreach(string key in levelMode.extra){
                    if(string.IsNullOrEmpty(key)||levelSites.ContainsKey(key)||Array.Exists(layout.points,p=>p.id==key))continue;
                    var p=Array.Find(levelSet.posts,v=>v!=null&&v.id==key);
                    if(p==null||!BuildingOpen(p.building))continue;
                    if(!p.Bind(layout)){
                        if(ReviewMatch)Debug.LogWarning($"MATCH LEVEL rejected post={key} building={p.building} floor={p.floor}");
                        continue;
                    }
                    levelSites.Add(key,p);levelPosts.Add(p);
                }
                AppendLevelSites();
                if(ReviewMatch)Debug.Log($"MATCH LEVELS mode={id} outdoor={outdoor} ground={levelSites.Count-levelPosts.Count} indoor={levelPosts.Count} addresses={ValleyTower.All.Length}");
            }catch(Exception e){
                ResetLevels();
                Debug.LogWarning("MATCH invalid level configuration. Retaining street objectives. "+e.Message);
            }
        }

        // Keep a respawn inside its actual hall. The ordinary street survey
        // starts above the roof and is unsuitable for a vertical stack.
        bool StoryPad(BattleMember m,BattlePost p,int turn,int k,out Vector3 at,out bool exposed){
            at=default;exposed=false;
            if(p.level==null||!p.level.redeploy||k>23)return false;
            var seed=p.point;
            if(k>0){
                float r=.53f+.41f*((k-1)/6);
                seed+=Quaternion.Euler(0,(turn+k)*137.508f,0)*Vector3.forward*r;
            }
            if(!Physics.Raycast(seed+Vector3.up*.62f,Vector3.down,out var floor,.99f,
                player.interactionMask,QueryTriggerInteraction.Ignore)||floor.rigidbody||
                floor.normal.y<.77f||Mathf.Abs(floor.point.y-p.point.y)>.32f)return false;
            at=floor.point;
            return p.Contains(at)&&SafePad(at,m.team,m.index==0,out exposed,true);
        }

        bool LevelPermit(BattlePost p,int kind){
            if(p.level==null)return true;
            var b=p.level.bay;
            if(b==null||!b.route||b.chance<=0||(b.allow&(1<<kind))==0||
                levelMode?.bays==null||Array.IndexOf(levelMode.bays,p.id)<0)return false;
            if(b.teams!=255&&(p.owner<0||p.owner>=31||(b.teams&(1<<p.owner))==0))return false;
            if(b.chance>=1)return true;
            // One roll per ten-second issue window, shared by the menu, the
            // army and the final purchase check. Do not consume gameplay RNG.
            uint sample=(uint)(elapsedTicks/100+1);
            unchecked{
                foreach(char c in p.id)sample=sample*1664525u+c+1013904223u;
                sample=(sample^(sample>>16))*2246822519u;
            }
            return (sample&65535)<Mathf.Clamp01(b.chance)*65536;
        }
        int LevelStock(BattlePost p,bool motor,int limit){
            if(p.level==null)return limit;
            if(motor?!LevelPermit(p,2)&&!LevelPermit(p,3):!LevelPermit(p,1))return 0;
            return Mathf.Clamp(motor?p.level.bay.cars:p.level.bay.bikes,0,limit);
        }
        internal float RestockAt(string site){
            var b=site!=null&&levelSites.TryGetValue(site,out var p)?p.bay:null;
            return b!=null&&b.restockSeconds>=0?Mathf.Clamp(b.restockSeconds,0,1800):Rules.vehicleCooldown;
        }
        // Test actual tire positions before instantiating a vehicle or debiting a wallet.
        // Pad yaw is chosen by the lane planner unless an authored bearing restricts it.
        internal bool LevelDeparture(string site,int kind,Vector3 origin,Vector3 forward){
            if(!haveLevels||!byLabel.TryGetValue(site,out var p)||p.level==null)return true;
            if(!LevelPermit(p,kind))return false;
            var spec=p.level.bay;
            bool bike=kind==1;
            Vector3 heading=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
            if(heading.sqrMagnitude<.99f)return false;
            var north=layout.North;var east=Vector3.Cross(Vector3.up,north);
            Vector3 axis=spec.facing switch{
                "north"=>north,"south"=>-north,"east"=>east,"west"=>-east,_=>heading
            };
            if(Vector3.Dot(heading,axis)<.8f)return false;
            float clearance=Mathf.Max(.1f,(bike?spec.bikeWidth:spec.carWidth)*.5f);
            var lateral=Vector3.Cross(Vector3.up,heading);
            float track=bike?0:kind==3?.53f:.68f,axle=bike?.49f:kind==3?.75f:.93f;
            if(Physics.CheckBox(origin+Vector3.up*(bike?.98f:1.15f),new Vector3(clearance,.64f,axle+.1f),
                Quaternion.LookRotation(heading),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            for(int i=0;i<(bike?2:4);i++){
                var wheel=origin+heading*((i&1)==0?axle:-axle)+lateral*(i<2?track:-track);
                if(!Physics.Raycast(wheel+Vector3.up*.82f,Vector3.down,out var h,1.68f,
                    player.interactionMask,QueryTriggerInteraction.Ignore)||h.rigidbody||h.normal.y<.76f||
                    Mathf.Abs(h.point.y-origin.y)>Mathf.Clamp(spec.floorTolerance,.1f,.72f))return false;
            }
            int distance=Mathf.Clamp(spec.exitMeters,1,10);
            return OpenMetres(origin,heading,!bike,distance)==distance;
        }
    }
}
