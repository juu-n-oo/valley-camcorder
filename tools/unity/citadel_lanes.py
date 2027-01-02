"""Offline route costs and approaches for the summit, in Valley's UL01 format."""
from pathlib import Path
import math,sys,struct,json
import numpy as np
from scipy.ndimage import distance_transform_edt,label
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra

from citadel_plan import DATUM,BOUNDS,POSTS,GATES,APRON

# Pixel Y grows south in the battle chart. Only the playable K x L grid
# participates, not the surrounding collision skirt and scenery.
W,E,S,N=BOUNDS
nx,nz=E-W+1,N-S+1
ROW,COL=np.indices((nz,nx))
X=COL+W
Z=N-ROW
IDX=ROW*nx+COL
OFF=[1,nx+1,nx,nx-1,-1,-nx-1,-nx,1-nx]
GOALS=[(p[2]-W,N-p[3]) for p in POSTS]
TARGETS=np.array([x+y*nx for x,y in GOALS])

def envelope(raw,sites,wide):
    def field(k):
        return raw[k][X+136,Z+212]
    walls=field('wall')
    wear=field('wear')
    h=field('h')
    dx,dz=np.gradient(h)
    steep=np.hypot(dx,dz)
    # Route AI along approaches and shallow terrain. Allow a ladder of
    # natural short cuts on foot. Avoid taking armour off the parapet.
    margin=1.72 if wide else .76
    # The measurement is from the outer face. Leave the full 1.88 m
    # coping clear, so turning units on a side path avoid the hidden lip.
    ok=walls>margin+1.88
    for key,x,z,width in GATES:
        # Widen only after clearing the jambs. A disc centred on the
        # gate would also accept spawn points on the masonry itself.
        dx,dz=APRON[key]
        u=(X-x)*dx+(Z-z)*dz
        v=np.abs((X-x)*dz-(Z-z)*dx)
        space=width*.5-(1.34 if wide else .78)
        fan=np.maximum(0,np.maximum(-u-2.6,u-1.5))*.51
        ok|=(u>=-6.75)&(u<=15)&(v<space+fan)&(wear<.15)
    ok&=steep<(.382 if wide else .71)
    ok&=(COL>=3)&(ROW>=3)&(COL<nx-3)&(ROW<nz-3)
    for x,z,w,d,yaw,kind in sites:
        pad=margin+(.43 if kind=='rock' else 0)
        reach=math.hypot(w,d)*.5+pad+1
        a=slice(max(0,math.floor(N-z-reach)),min(nz,math.ceil(N-z+reach)))
        b=slice(max(0,math.floor(x-W-reach)),min(nx,math.ceil(x-W+reach)))
        if a.start>=a.stop or b.start>=b.stop:continue
        offset=math.radians(yaw)
        c=math.cos(offset);s=math.sin(offset)
        u=X[a,b]-x;v=Z[a,b]-z
        du=np.abs(c*u-s*v)-w*.5
        dv=np.abs(c*v+s*u)-d*.5
        ok[a,b]&=np.hypot(np.maximum(du,0),np.maximum(dv,0))>pad
    components,num=label(ok)
    group=components.ravel()[TARGETS]
    if len(set(group.tolist()))!=1 or group[0]==0:
        raise ValueError(('Separated objectives',group.tolist()))
    ok=components==group[0]
    clearance=distance_transform_edt(ok)
    weight=1+np.clip(wear+1,.0,1.5)*(.411 if wide else .15)
    weight+=steep**2*(4.46 if wide else 1.63)
    weight+=np.maximum(0,2.71-clearance)*(.284 if wide else .129)
    radii=list(clearance.ravel()[TARGETS])
    print('TRACK' if wide else 'FOOT',int(ok.sum()),'cells. Extra clearance',
          np.array(radii).round(1).tolist())
    return ok,h,weight

def graph(mask,h,weight,wide):
    start=[];end=[];cost=[]
    for j,delta in enumerate(OFF):
        r,c=((0,1),(1,1),(1,0),(1,-1),(0,-1),(-1,-1),(-1,0),(-1,1))[j]
        allowed=mask&np.roll(mask,(-r,-c),(0,1))
        if j%2:
            allowed&=np.roll(mask,-r,0)&np.roll(mask,-c,1)
        a=IDX[allowed];b=a+delta
        diff=np.abs(h.ravel()[a]-h.ravel()[b])
        scale=math.hypot(r,c)
        keepline=diff<scale*(.411 if wide else .787)
        a=a[keepline];b=b[keepline]
        distance=np.hypot(scale,diff[keepline])
        start.append(a);end.append(b)
        cost.append(distance*(weight.ravel()[a]+weight.ravel()[b])*.5)
    return csr_matrix((np.hstack(cost),(np.hstack(start),np.hstack(end))),shape=(nx*nz,)*2)

def save(raw,sites,destination):
    nodes=len(GOALS)
    data=bytearray(struct.pack('<4siiii',b'UL01',nx,nz,1,nodes))
    for x,y in GOALS:data.extend(struct.pack('<ii',x,y))
    for wide in (False,True):
        mask,h,weight=envelope(raw,sites,wide)
        g=graph(mask,h,weight,wide)
        dist,parent=dijkstra(g,indices=TARGETS,return_predecessors=True)
        assert np.all(np.isfinite(dist[:,TARGETS]))
        verified=0;longest=0
        for goal,distances,prev in zip(TARGETS,dist,parent):
            valid=np.isfinite(distances)
            direction=np.full(nx*nz,255,'u1')
            delta=prev-IDX.ravel()
            for k,off in enumerate(OFF):direction[(delta==off)&valid]=k
            direction[goal]=254
            cost=np.full(nx*nz,255,'u1')
            cost[valid]=np.minimum(254,np.rint(distances[valid]/3)).astype('u1')
            assert np.all(direction[valid]<255)
            # Verify all arrows decrease the actual cost, including
            # those on spurs that do not lie between two flags.
            check=valid.copy()
            check[goal]=False
            assert np.all(distances[prev[check]]<distances[check])
            for start in TARGETS:
                if goal==start:continue
                cell=start;length=0
                for j in range(2900):
                    if cell==goal:break
                    n=direction[cell];assert n<8
                    delta=OFF[n]
                    if n%2:
                        assert direction[cell+OFF[(n+1)%8]]!=255
                        assert direction[cell+OFF[(n-1)%8]]!=255
                    assert cost[cell+delta]<=cost[cell]
                    length+=math.sqrt(2) if n%2 else 1
                    cell+=delta
                assert cell==goal
                verified+=1
                longest=max(longest,length)
            data.extend(direction.tobytes());data.extend(cost.tobytes())
        print('Verified',verified,'ordered pairs. Longest',round(longest,1),'m')
    assert len(data)==20+nodes*(8+4*nx*nz)
    destination.write_bytes(data)

if __name__=='__main__':
    root=Path(sys.argv[1]).resolve()
    out=Path(sys.argv[2]).resolve()
    with np.load(root/'grade.npz') as raw:
        assert raw['h'].shape==(289,517)
        h=np.rint((raw['h']-DATUM)*100)
        assert h.max()<=32767 and h.min()>=-32768
        (out/'Grade.bytes').write_bytes(h.astype('<i2').tobytes())
        save(raw,json.loads((root/'keepout.json').read_text(encoding='utf8')),out/'Lanes.bytes')
