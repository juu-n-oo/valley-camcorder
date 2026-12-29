"""Bake UPPER street guidance from the playable map (no external data).
Run python -B tools/unity/upper_lanes.py after block_plan.py changes.
Coordinates below are pixel east/south in metres. Colliders and the live
terrain always remain authoritative; this data only suggests a street.
"""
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

def obstacles(wide):
    """Keep the road graph in register with the same data used to place the
    physical stems, playground equipment and parking bays. A broad phase
    reduces distance tests for diagonal edges near the estate perimeter.
    """
    garden=json.loads((PATH.parent/'Block/Grove.json').read_text('utf8'))
    yard=json.loads((PATH.parent/'Block/Plans.json').read_text('utf8'))
    grid={}
    def add(a,b,w,d,yaw,tube=False):
        m=max(w,d) if tube else w+d
        r=2.05 if wide else .69
        limit=m+r
        tail=(a,b,w,d,cos(radians(yaw)),sin(radians(yaw)),r,tube)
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
        if r:add(x,z,r+.079,r+.079,0,True)
    for p in yard['volumes']:
        x,y,z=p['at']
        w,h,d=p['size']
        ground=plan.grade_at(x,z)
        if p['kind'] in ('Wing','Bump') or y+h*.5<ground+.24 or y-h*.5>ground+(2.4 if wide else 1.82):
            continue
        add(x,z,w*.5,d*.5,p['yaw'])
    def blocked(x,z):
        for a,b,w,d,c,s,r,tube in grid.get((x//8,z//8),()):
            dx=x-a;dz=z-b
            if tube:
                if dx*dx+dz*dz<(w+r)**2:return True
                continue
            u=max(0,abs(dx*c-dz*s)-w)
            v=max(0,abs(dx*s+dz*c)-d)
            if u*u+v*v<r*r:return True
        return False
    return blocked

def bake(wide, file):
    blocked=obstacles(wide)
    margin=2.15 if wide else 1.12
    blocks=[plan.rect(h,margin) for h in plan.HOUSES]
    blocks.extend((a-margin,b+margin,c-margin,d+margin) for a,b,c,d in plan.OPENINGS)
    def open_cell(x,z):
        return W+margin<=x<=E-margin and S+margin<=z<=N-margin and not any(plan.inside(x,z,r) for r in blocks) and not blocked(x,z)
    pts=[(W+(i%NX)*STEP,N-(i//NX)*STEP) for i in range(COUNT)]
    def cost(x,z):
        if not open_cell(x,z):return 0
        if plan.road(x,z,-1.7):return 1
        if plan.road(x,z,-.35):return 1.18
        return 2.5 if wide else 1.32
    weight=[cost(x,z) for x,z in pts]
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
    for name,x,z in GOALS:
        k=min((k for k,w in enumerate(weight) if w),key=lambda i:(pts[i][0]-x)**2+(pts[i][1]-z)**2)
        assert (pts[k][0]-x)**2+(pts[k][1]-z)**2<64,name
        anchors.append(k)
    for (name,x,z),target in zip(GOALS,anchors):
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
        print('wide',wide,'site',name,'connected',COUNT-field.count(255),'SW/NE cost',round(dist[anchors[-2]]),round(dist[anchors[-1]]))
        file.extend(field)
        file.extend(min(254,round(d/3)) if d<1e10 else 255 for d in dist)

data=bytearray(pack('<4siiii',b'UL01',NX,NY,STEP,len(GOALS)))
for _,x,z in GOALS:data.extend(pack('<ii',x-W,N-z))
bake(False,data)
bake(True,data)
PATH.write_bytes(data)
print(PATH,len(data))
