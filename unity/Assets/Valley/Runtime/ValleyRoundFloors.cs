using System;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyStrategicView
    {
        // PrepareBattle is the only deal point. Site refresh, deployment,
        // death and a change of camera all re-use these bound addresses.
        enum DistrictDraw { Street, Mixed, Towers }
        static int lastDistrict=-1,remainingDistricts;
        static readonly Dictionary<string,int> previousPosts=new();
        static int districtNumber;
        int districtSeed;
        DistrictDraw districtDraw;
        Site[] streetChart;
        bool districtDealt;

        static DistrictDraw NextDistrict(System.Random rng){
            if(remainingDistricts==0)remainingDistricts=7;
            int candidates=remainingDistricts;
            if(lastDistrict>=0&&(candidates&~(1<<lastDistrict))!=0)candidates&=~(1<<lastDistrict);
            int index=0,seen=0;
            for(int i=0;i<3;i++)
                if((candidates&(1<<i))!=0&&rng.Next(++seen)==0)index=i;
            remainingDistricts&=~(1<<index);
            lastDistrict=index;
            return (DistrictDraw)index;
        }

        void PlanDistrict(){
            // Preserve activity-specific goals (escort path, vehicles, flags
            // and the treasure deck). They don't score capture zones.
            if(!Rules.Posts||levelMode.extra==null||levelMode.extra.Length==0)return;
            districtSeed=Guid.NewGuid().GetHashCode();
            if(ReviewMatch&&int.TryParse(BattleRules.Param("--district-seed"),out var fixedSeed))
                districtSeed=unchecked(fixedSeed+districtNumber*7919);
            var rng=new System.Random(districtSeed);
            districtDraw=NextDistrict(rng);
            if(ReviewMatch&&Enum.TryParse<DistrictDraw>(BattleRules.Param("--district-plan"),true,out var forced)&&
                (uint)forced<3)districtDraw=forced;

            // Keep both HQs and at least two street sites per side. On
            // tower rounds move one inner post from each approach upstairs
            // together with the court. Keep their sector and supply links.
            var targets=new List<MatchLevelSite>();
            var extra=new List<string>();
            foreach(string key in levelMode.extra){
                var p=Array.Find(levelSet.posts,x=>x!=null&&x.id==key);
                if(p!=null)targets.Add(p);
            }
            if(targets.Count==0)return;
            int shift=districtDraw==DistrictDraw.Towers?3:districtDraw==DistrictDraw.Mixed?1:0;
            if(districtDraw==DistrictDraw.Street){
                // Two or three upper sites in different sectors. Occasionally
                // retain the authored shop or garage as a ground approach.
                int count=Math.Min(targets.Count,rng.Next(2,4));
                targets.Sort((a,b)=>a.sector.CompareTo(b.sector));
                while(targets.Count>count)targets.RemoveAt(rng.Next(1,targets.Count-1));
            }
            foreach(var p in targets)extra.Add(p.id);
            if(shift>0){
                string[] ids=shift==3?new[]{rng.Next(2)==0?"B":"C","D",rng.Next(2)==0?"E":"F"}:
                                       new[]{new[]{"C","D","E"}[rng.Next(3)]};
                foreach(string id in ids)if(levelSites.TryGetValue(id,out var s)&&s.marker!=null){
                    targets.Add(new MatchLevelSite{
                        id=id,sector=s.marker.sector,district=s.district,
                        links=s.marker.links,value=s.marker.value,redeploy=true
                    });
                }
            }
            var bound=new List<MatchLevelSite>();
            var occupied=new HashSet<int>();
            int vertical=0,firstTier=rng.Next(3);
            foreach(var template in targets){
                bool keepNonTower=(districtDraw==DistrictDraw.Street||districtDraw==DistrictDraw.Mixed&&targets.Count>=6)&&
                    template.building>=800&&
                    vertical>=2&&rng.Next(3)==0&&BuildingOpen(template.building);
                if(keepNonTower&&template.Bind(layout)){
                    bound.Add(template);continue;
                }
                var anchor=ValleyTower.Find(template.building);
                Vector3 pin=anchor!=null?anchor.zero:layout.World(levelSites[template.id].marker.pixel);
                var post=RollAddress(template,pin,rng,occupied,vertical,firstTier);
                if(post==null)return; // discard the entire deal, never a partial supply graph
                occupied.Add(post.building);
                bound.Add(post);vertical++;
            }
            levelMode.extra=extra.ToArray();
            previousPosts.Clear();
            foreach(var p in bound){
                levelSites[p.id]=p;
                levelPosts.Add(p);
                previousPosts[p.id]=p.floor;
            }
            districtDealt=true;
            districtNumber++;
            if(ReviewMatch)Debug.Log($"DISTRICT DRAW round={districtNumber} seed={districtSeed} pattern={districtDraw} street={levelSites.Count-levelPosts.Count-2} towers={vertical} all={levelSites.Count-2} sites={string.Join(",",bound.ConvertAll(p=>p.id+"="+p.building+"/"+p.floor))}");
        }

        // Run on the real roster and supply network, after registration.
        bool CheckDistrict(){
            if(!ValleyBlock.Active||!Rules.Posts||BattleRules.Has("--match-ground-only"))return true;
            int high=0,ground=0,usable=0;
            var towers=new HashSet<int>();
            bool pass=districtDealt;
            foreach(var post in objectives){
                var pin=Array.Find(sites,x=>x.available&&x.label==post.id);
                pass&=pin!=null&&(pin.ground-post.point).sqrMagnitude<.001f;
                if(post.neighbours.Count==0)pass=false;
                var loc=post.level;
                if(post.InBuilding){
                    pass&=loc.Accepts(post.point)&&loc.marker.noParking&&!post.parking&&
                        player.InfantryOriginOnly(player.MatchOrigin(post.id),post.point)&&towers.Add(loc.building);
                    if(loc.floor>=2&&loc.building<800){
                        high++;
                        pass&=loc.lift&&ValleyLift.Find(loc.building)&&
                            !loc.Accepts(post.point-Vector3.up*ValleyTower.Find(loc.building).rise);
                    }
                }else{
                    ground++;
                    if(post.parking&&loc?.bay!=null)usable++;
                }
            }
            pass&=ground>=4&&usable>=2&&high>0&&(districtDraw switch {
                DistrictDraw.Street=>ground>high,
                DistrictDraw.Mixed=>Math.Abs(ground-high)<=2,
                _=>high>ground
            });
            Debug.Log($"DISTRICT CHECK profile={districtDraw} mode={Rules.mode} street={ground} floor={high} bays={usable} count={objectives.Count} pass={pass}");
            return pass;
        }

        MatchLevelSite RollAddress(MatchLevelSite template,Vector3 focus,System.Random rng,
                                   HashSet<int> taken,int ordinal,int firstTier){
            // No rejection loop. Rank the installed, open buildings, then
            // inspect their real floors in a circular order. Stay near the
            // authored sector and avoid having two flags on one map pin.
            // Sometimes draw across the whole matching estate. Otherwise
            // the easternmost towers cannot outrank the inner row.
            var origin=ValleyTower.Find(template.building);
            bool across=origin!=null&&origin.top>2&&rng.Next(5)<2;
            var pool=new List<(ValleyTower.Address address,float rank)>();
            foreach(var a in ValleyTower.All){
                if(a.first!=1||a.top<3||a.lift?.Length!=3||!BuildingOpen(a.number)||taken.Contains(a.number))continue;
                var car=ValleyLift.Find(a.number);
                if(!car||!car.Usable||car.Floors<a.top)continue;
                float distance=Vector3.ProjectOnPlane(a.zero-focus,Vector3.up).magnitude;
                distance=across?(origin.layout==a.layout?0:distance+140):distance*.65f;
                float rank=distance+(float)rng.NextDouble()*107;
                if(ordinal==0&&a.layout!="gallery")rank+=92;
                pool.Add((a,rank));
            }
            pool.Sort((u,v)=>u.rank.CompareTo(v.rank));
            foreach(var pick in pool){
                var a=pick.address;
                // Vary the climb, including the top floor. Most draws
                // include one shorter approach as well as a high stop.
                int start=((ordinal+firstTier)%3) switch {
                    0=>rng.Next(2,Math.Min(a.top,6)+1),
                    1=>rng.Next(Math.Max(2,a.top-5),a.top+1),
                    _=>rng.Next(2,a.top+1)
                };
                for(int i=0;i<a.top-1;i++){
                    int f=2+(start-2+i)%(a.top-1);
                    if(previousPosts.TryGetValue(template.id,out var last)&&last==f)continue;
                    if(!ValleyTower.TryNode(a.number,f,"Post",out var spot))continue;
                    if(!Physics.Raycast(spot+Vector3.up*.54f,Vector3.down,out var ground,.82f,
                        player.interactionMask,QueryTriggerInteraction.Ignore)||ground.rigidbody||
                        ground.normal.y<.85f||Mathf.Abs(ground.point.y-spot.y)>.19f)continue;
                    bool gallery=a.layout=="gallery";
                    var proposal=new MatchLevelSite{
                        id=template.id,name=gallery?"OPEN GALLERY":"LIFT HALL",district=template.district,
                        building=a.number,floor=f,room="Post",node="Post",height=1.1f,
                        radiusEast=gallery?1.5f:2.4f,radiusSouth=gallery?3.5f:2f,
                        sector=template.sector,links=template.links,redeploy=true,
                        value=Mathf.Max(1,template.value),lift=true
                    };
                    if(proposal.Bind(layout))return proposal;
                }
            }
            return null;
        }
    }
}
