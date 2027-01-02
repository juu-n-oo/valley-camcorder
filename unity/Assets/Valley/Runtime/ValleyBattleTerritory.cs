using UnityEngine;
using System;

namespace ValleyCamcorder {
    public sealed partial class ValleyStrategicView {
        bool gridContested;
        bool IsLand=>Rules!=null&&Rules.mode==BattleKind.Territory&&grid!=null;
        internal bool SupplyCut(Vector3 at){
            if(!IsLand)return false;
            int k=CellAt(at);
            return k>=0&&grid[k]!=null&&grid[k].owner>=0&&!grid[k].connected;
        }
        void SyncLand(){
            foreach(var p in objectives){
                int k=CellAt(p.point);
                var cell=k>=0?grid[k]:null;
                p.disabled=cell==null;
                p.owner=cell?.owner??-1;p.lead=cell?.lead??-1;
                p.progress=cell?.progress??0;p.idle=cell?.idle??0;
                p.contested=cell!=null&&cell.contested;
                p.connected=cell!=null&&cell.connected;
                SyncPost(p);
            }
        }
        int CellAt(Vector3 where){
            var pixel=layout.Pixel(where)-layout.northWest;
            int x=Mathf.FloorToInt(pixel.x/tilePixels.x),y=Mathf.FloorToInt(pixel.y/tilePixels.y);
            return x<0||x>=tilesX||y<0||y>=tilesY?-1:y*tilesX+x;
        }
        void BuildGrid(){
            var size=layout.southEast-layout.northWest;
            float span=Rules.gridSize;
            // Keep the grid bounded even for an unusually large campaign map.
            span=Mathf.Max(span,Mathf.Sqrt(size.x*size.y*layout.metresPerPixel*layout.metresPerPixel/1200f));
            tilesX=Mathf.Max(2,Mathf.CeilToInt(size.x*layout.metresPerPixel/span));
            tilesY=Mathf.Max(2,Mathf.CeilToInt(size.y*layout.metresPerPixel/span));
            tilePixels=new Vector2(size.x/tilesX,size.y/tilesY);
            grid=new BattlePost[tilesX*tilesY];
            tileArea=new float[grid.Length];touching=new bool[grid.Length];occupancy=new int[grid.Length];
            tileHome=new int[sides.Length];
            playableArea=0;gridContested=false;
            float unit=tilePixels.x*tilePixels.y*layout.metresPerPixel*layout.metresPerPixel/9f;
            for(int row=0;row<tilesY;row++)for(int col=0;col<tilesX;col++){
                int k=row*tilesX+col;
                var pixel=layout.northWest+new Vector2(tilePixels.x*(col+.5f),tilePixels.y*(row+.5f));
                float distance=float.PositiveInfinity;Vector3 core=default;int hits=0;
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){
                    var pos=layout.World(pixel+new Vector2(tilePixels.x*x/3,tilePixels.y*y/3));
                    if(!player.world.Map.Walkable(pos))continue;
                    int n=Physics.RaycastNonAlloc(pos+Vector3.up*325,Vector3.down,matchFloorHits,485,
                        player.interactionMask,QueryTriggerInteraction.Ignore);
                    for(int h=0;h<n;h++){
                        var ground=matchFloorHits[h];
                        if(ground.normal.y<.68f||!ground.collider.TryGetComponent<ValleySurface>(out var s)||
                            s.bank is not ("terrain" or "outdoorStone" or "outdoorPath" or "outdoorGravel" or "asphalt")||
                            player.world.Map.RiverAbove(ground.point+Vector3.up*.08f))continue;
                        hits++;
                        if(x*x+y*y<distance){distance=x*x+y*y;core=ground.point;}
                        break;
                    }
                }
                if(hits==0)continue;
                var tile=grid[k]=new BattlePost("G"+k,core,Mathf.Min(tilePixels.x,tilePixels.y)*layout.metresPerPixel*.5f,sides.Length);
                tile.value=0;tileArea[k]=Mathf.RoundToInt(unit*hits);playableArea+=(int)tileArea[k];
                void Edge(int previous){
                    if(grid[previous]==null)return;
                    tile.neighbours.Add(previous);grid[previous].neighbours.Add(k);
                }
                if(row>0)Edge(k-tilesX);
                if(col>0)Edge(k-1);
            }
            for(int team=0;team<sides.Length;team++){
                float best=float.PositiveInfinity;int index=-1;
                var basePos=basesByTeam[team].point;
                for(int i=0;i<grid.Length;i++){
                    if(grid[i]==null||grid[i].home)continue;
                    float d=(grid[i].point-basePos).sqrMagnitude;
                    if(i==CellAt(basePos))d=0;
                    if(d<best){best=d;index=i;}
                }
                tileHome[team]=index;
                if(index<0)continue;
                var t=grid[index];t.owner=t.lead=team;t.progress=1;t.connected=t.home=true;
            }
            // A disconnected island without any headquarters cannot be
            // reached by legal adjacent captures. Do not include its area
            // in the victory percentage or in the list of possible orders.
            flood.Clear();
            foreach(int index in tileHome)if(index>=0)flood.Enqueue(index);
            while(flood.Count>0){
                var here=grid[flood.Dequeue()];
                foreach(int j in here.neighbours)if(!grid[j].connected){
                    grid[j].connected=true;flood.Enqueue(j);
                }
            }
            for(int i=0;i<grid.Length;i++)if(grid[i]!=null&&!grid[i].connected){
                playableArea-=(int)tileArea[i];tileArea[i]=0;grid[i]=null;
            }
            RefreshGrid();
        }
        void RefreshGrid(){
            foreach(var s in sides)s.area=0;
            flood.Clear();
            foreach(var cell in grid)if(cell!=null)cell.connected=false;
            foreach(int idx in tileHome)if(idx>=0){grid[idx].connected=true;flood.Enqueue(idx);}
            while(flood.Count>0){
                var p=grid[flood.Dequeue()];
                foreach(int j in p.neighbours){
                    var next=grid[j];if(next.owner!=p.owner||next.connected)continue;
                    next.connected=true;flood.Enqueue(j);
                }
            }
            for(int i=0;i<grid.Length;i++){
                var tile=grid[i];
                if(tile==null||tile.owner<0)continue;
                sides[tile.owner].area+=(int)tileArea[i];
                if(tile.connected)tile.value=0;
            }
            SyncLand();
        }
        bool Adjacent(BattlePost p,int team){
            if(p.owner==team)return true;
            foreach(int i in p.neighbours)if(grid[i].connected&&grid[i].owner==team)return true;
            return false;
        }
        // Use the same team orders for all four edges. Reuse the integer
        // scratch field on each cell instead of scanning the roster per tile.
        int LandOrder(BattleMember m,int previous,int current,Vector3 at,BattleMember[] trial=null){
            foreach(var tile in grid)if(tile!=null)tile.assigned=0;
            // A review squad must never replace the active player roster.
            foreach(var other in trial??members){
                if(other==m||other.team!=m.team||other.dead||other.removed||(uint)other.task>=grid.Length)continue;
                var tile=grid[other.task];if(tile!=null)tile.assigned++;
            }
            float best=float.PositiveInfinity;int selected=-1;
            for(int i=0;i<grid.Length;i++){
                var tile=grid[i];
                if(tile==null||tile.home||tile.disabled||!Adjacent(tile,m.team))continue;
                bool ours=tile.owner==m.team;
                if(ours&&(!tile.connected||!tile.contested&&tile.progress>=.99999f))continue;
                float span=2*tile.radius;
                int spare=tile.contested?2:1;
                float crowd=.42f*tile.assigned+.58f*Mathf.Max(0,tile.assigned-spare);
                float urgency=ours?1.25f:tile.contested?.8f:tile.owner<0?.2f:.45f;
                if(i==previous)urgency+=.68f;
                if(i==current&&tile.assigned<=spare)urgency+=1.45f;
                if(m.bypassSite==i&&roundTime<m.bypassUntil)crowd+=3.5f;
                float score=Vector3.Distance(at,tile.point)+(crowd-urgency)*span;
                if(trial==null)score+=CommandCost(m,i,tile.assigned,span,previous);
                if(score>=best)continue;
                best=score;selected=i;
            }
            return selected;
        }
        void AdvanceTerritory(float dt){
            if(grid==null)return;
            int count=0;gridContested=false;
            for(int i=0;i<members.Length;i++){
                if(Independent(i)||!Alive(i)){inPost[i]=-1;continue;}
                var pos=Where(i);int k=CellAt(pos);
                if(k<0||grid[k]==null||grid[k].home||!Adjacent(grid[k],members[i].team)||
                    !player.world.Map.Walkable(pos)){inPost[i]=-1;continue;}
                inPost[i]=k;
                if(!touching[k]){touching[k]=true;occupancy[count++]=k;Array.Clear(grid[k].present,0,sides.Length);}
                grid[k].present[members[i].team]++;
            }
            bool dirty=false;
            for(int i=0;i<count;i++){
                int k=occupancy[i];var cell=grid[k];
                int evt=cell.Step(dt,Rules);
                gridContested|=cell.contested||cell.progress>0&&cell.progress<1;
                if(evt<0)continue;
                dirty=true;
                for(int n=0;n<members.Length;n++)if(inPost[n]==k&&members[n].team==evt/3)
                    CreditPost(members[n],evt%3,true,cell.contested,dt);
            }
            for(int i=0;i<members.Length;i++)if(inPost[i]>=0){
                var cell=grid[inPost[i]];
                if(cell.owner!=members[i].team||cell.contested||cell.progress<1)members[i].contribution+=dt;
            }
            // Reconnection on the expiry tick saves a tile. Never apply
            // a second of isolation on the first frame of a cut.
            if(dirty)RefreshGrid();
            AgeLand(dt);
            if(playableArea>0)foreach(var side in sides)
                side.dominance=side.area>=playableArea*Rules.share?(Mathf.RoundToInt(side.dominance*10)+1)*.1f:0;
        }
        void AgeLand(float dt){
            bool lost=false;
            for(int k=0;k<grid.Length;k++){
                var cell=grid[k];
                if(cell==null||cell.home)continue;
                if(touching[k])touching[k]=false;
                else if(cell.contested||cell.idle==0||cell.progress>0&&cell.progress<1){
                    Array.Clear(cell.present,0,cell.present.Length);
                    cell.Step(dt,Rules);
                }
                if(cell.connected||cell.owner<0){cell.value=0;continue;}
                if((cell.value+=dt)<Rules.isolatedSeconds)continue;
                cell.owner=cell.lead=-1;cell.progress=cell.value=0;cell.contested=false;lost=true;
            }
            if(lost)RefreshGrid();else SyncLand();
        }
    }
}
