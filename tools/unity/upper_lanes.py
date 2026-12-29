"""Bake UPPER street guidance from the playable map (no external data).
Run python -B tools/unity/upper_lanes.py after the district is exported.
Use --check to validate the gates and collision envelopes without writing.
Coordinates below are pixel east/south in metres. Colliders and the live
terrain always remain authoritative; this data only suggests a street.
"""
from argparse import ArgumentParser
from pathlib import Path
from math import radians,sin,cos
import json
from heapq import heappush, heappop
from struct import pack
import block_plan as plan

STEP=3
W,E,S,N=plan.DOMAIN
NX=(E-W)//STEP+1
NY=(N-S)//STEP+1
COUNT=NX*NY
GOALS=[(n,x,z) for n,_,_,x,z,*_ in plan.SITES]
DIR=((1,0),(1,1),(0,1),(-1,1),(-1,0),(-1,-1),(0,-1),(1,-1))
UNREACHABLE,ARRIVED=255,254
PATH=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/UpperLanes.bytes'

def entry_goals(yard):
    """Keep the authored ground goals first, then walk-only entrance thresholds."""
    entries=[]
    for address in yard.get('towers',[]):
        tx,_,tz=address['at']
        x,_,z=address['gate']
        r=radians(address['yaw'])
        dx=round(tx+x*cos(r)+z*sin(r))
        dz=round(tz-x*sin(r)+z*cos(r))
        assert W<dx<E and S<dz<N,('entrance out of bounds',address['number'],dx,dz)
        entries.append(('door'+str(address['number']),dx,dz))
    assert len(GOALS)+len(entries)<=64,'too many approach fields'
    return entries


def obstacles(wide):
    """Keep the road graph in register with the same data used to place the
    physical stems, playground equipment and parking bays. A broad phase
    reduces distance tests for diagonal edges near the estate perimeter.
    """
    garden=json.loads((PATH.parent/'Block/Grove.json').read_text('utf8'))
    yard=json.loads((PATH.parent/'Block/Plans.json').read_text('utf8'))
    grid={}
    # The exported fragment groups are the source of truth. This tool must
    # also work outside Blender, where the mesh author's modules cannot load.
    removable={g['group'] for g in yard['geometry'] if g.get('group') and g.get('parts')}
    permanent=temporary=0
    def add(a,b,w,d,yaw,tube=False,movable=False):
        nonlocal permanent,temporary
        if movable:temporary+=1
        else:permanent+=1
        m=max(w,d) if tube else w+d
        r=2.05 if wide else .69
        limit=m+r
        tail=(a,b,w,d,cos(radians(yaw)),sin(radians(yaw)),r,tube,movable)
        for x in range(int((a-limit)//8),int((a+limit)//8)+1):
            for z in range(int((b-limit)//8),int((b+limit)//8)+1):
                grid.setdefault((x,z),[]).append(tail)
    lot=json.loads((PATH.parent/'Block/Parking.json').read_text('utf8'))
    for p in lot['cars']:
        if p.get('lower'):continue
        x,y,z=p['at']
        w,h,d=lot['models'][p['model']]['size']
        add(x,z,w*.5+.092,d*.5+.04,p['turn'][1])
    for p in garden['plants']:
        x,y,z=p['at']
        r=garden['models'][p['model']]['radius']*p['size']
        if r:add(x,z,r+.079,r+.079,0,tube=True,movable=True)
    for p in yard['volumes']:
        x,y,z=p['at']
        w,h,d=p['size']
        ground=plan.grade_at(x,z)
        # Wing includes the freestanding entrance columns. A house's main
        # rectangle alone misses them. Shop walls and roadside guides stay
        # solid as well. Surface bumps and separate window panes add no route.
        if p['kind'] in ('GalleryEntry','GalleryFloor'):continue
        if p['kind'] in ('Bump','Pane') or y+h*.5<ground+.24 or y-h*.5>ground+(2.4 if wide else 1.82):
            continue
        add(x,z,w*.5,d*.5,p['yaw'],movable=p.get('group') in removable)
    print('limits wide',wide,'fixed',permanent,'removable',temporary,'breakable groups',len(removable))
    def blocked(x,z,*,fixed_only=False):
        for a,b,w,d,c,s,r,tube,movable in grid.get((x//8,z//8),()):
            if fixed_only and movable:continue
            dx=x-a;dz=z-b
            if tube:
                if dx*dx+dz*dz<(w+r)**2:return True
                continue
            u=max(0,abs(dx*c-dz*s)-w)
            v=max(0,abs(dx*s+dz*c)-d)
            if u*u+v*v<r*r:return True
        return False
    return blocked

def bake(wide, file, doors=()):
    blocked=obstacles(wide)
    margin=2.15 if wide else 1.12
    # The gallery's authored volumes already split this tower into
    # piers. Ignore its enclosing footprint for infantry only.
    blocks=[plan.rect(h,margin) for i,h in enumerate(plan.HOUSES)
            if wide or i!=plan.GALLERY_WING]
    blocks.extend((a-margin,b+margin,c-margin,d+margin) for a,b,c,d in plan.OPENINGS)
    def open_cell(x,z,*,fixed_only=False):
        return (W+margin<=x<=E-margin and S+margin<=z<=N-margin
                and not any(plan.inside(x,z,r) for r in blocks)
                and not blocked(x,z,fixed_only=fixed_only))
    pts=[(W+(i%NX)*STEP,N-(i//NX)*STEP) for i in range(COUNT)]
    def cost(x,z):
        if not open_cell(x,z):return 0
        if plan.road(x,z,-1.7):return 1
        if plan.road(x,z,-.35):return 1.18
        return 2.5 if wide else 1.32
    weight=[cost(x,z) for x,z in pts]
    gx,gz=plan.HOUSES[plan.GALLERY_WING][:2]
    for u in (-8,7):
        route=[open_cell(gx+i,gz+u) for i in range(-9,10)]
        if wide:
            assert not any(route[3:-3]),'vehicles should not be sent through the walk'
        else:
            assert all(route),('gallery exit blocked',u,route)
    # Count cells a clear footprint could reconnect, but do not save the
    # optimistic graph. Runtime requires a real removal and a full width test.
    potential=sum(not w and open_cell(*p,fixed_only=True) for p,w in zip(pts,weight))
    print('clearance wide',wide,'potential reopened cells',potential)
    graph=[[] for _ in pts]
    for j,(x,z) in enumerate(pts):
        if not weight[j]:continue
        for d,(u,v) in enumerate(DIR):
            c=j+u+NX*v
            if not weight[c]:continue
            if u and v and not (weight[j+u] and weight[j+NX*v]):continue
            if any(not open_cell(x+u*STEP*t,z-v*STEP*t) for t in (.25,.5,.75)):continue
            graph[j].append((c,(d+4)%8,STEP*(1.41421 if u and v else 1)*(weight[j]+weight[c])*.5))
    anchors=[]
    goals=GOALS if wide else [*GOALS,*doors]
    # Snap an entrance to the public component, never an isolated open
    # cell inside a shop. Runtime still probes the final doorway.
    public=set()
    for index,(name,x,z) in enumerate(goals):
        candidates=public if index>=len(GOALS) else (k for k,w in enumerate(weight) if w)
        k=min(candidates,key=lambda i:((pts[i][0]-x)**2+(pts[i][1]-z)**2,i))
        gap=(pts[k][0]-x)**2+(pts[k][1]-z)**2
        assert gap<(100 if index>=len(GOALS) else 64),(name,'no nearby public lane',gap)
        anchors.append(k)
        if not public:
            stack=[k]
            public.add(k)
            while stack:
                for nxt,_,_ in graph[stack.pop()]:
                    if nxt not in public:
                        public.add(nxt)
                        stack.append(nxt)
    sw=anchors[next(i for i,v in enumerate(GOALS) if v[0]=='SW HQ')]
    ne=anchors[next(i for i,v in enumerate(GOALS) if v[0]=='NE HQ')]
    for (name,x,z),target in zip(goals,anchors):
        dist=[1e10]*COUNT
        field=bytearray([UNREACHABLE])*COUNT
        dist[target]=0
        field[target]=ARRIVED
        queue=[(0,target)]
        while queue:
            g,k=heappop(queue)
            if g!=dist[k]:continue
            for n,d,w in graph[k]:
                if g+w>=dist[n]:continue
                dist[n]=g+w
                field[n]=d
                heappush(queue,(dist[n],n))
        for origin in anchors:
            k=origin
            while k!=target:
                assert field[k]<8,(name,origin,k)
                dx,dy=DIR[field[k]]
                m=k+dx+dy*NX
                assert dist[m]<dist[k]
                k=m
        print('wide',wide,'site',name,'connected',COUNT-field.count(255),'SW/NE cost',round(dist[sw]),round(dist[ne]))
        file.extend(field)
        file.extend(min(254,round(d/3)) if d<1e10 else 255 for d in dist)
    if wide and doors:
        # Preserve UL01 addressing. No wheels are routed through a front door.
        file.extend(bytes([UNREACHABLE])*(len(doors)*2*COUNT))

def main():
    parser=ArgumentParser(description=__doc__)
    parser.add_argument('--check',action='store_true',help='check the generated map without writing UpperLanes.bytes')
    args=parser.parse_args()
    doors=entry_goals(json.loads((PATH.parent/'Block/Plans.json').read_text('utf8')))
    goals=GOALS+doors
    data=bytearray(pack('<4siiii',b'UL01',NX,NY,STEP,len(goals)))
    for _,x,z in goals:data.extend(pack('<ii',x-W,N-z))
    bake(False,data,doors)
    bake(True,data,doors)
    assert len(data)==20+8*len(goals)+4*COUNT*len(goals)
    if not args.check:PATH.write_bytes(data)
    print('validated' if args.check else 'wrote',PATH,len(data))

if __name__=='__main__':main()
