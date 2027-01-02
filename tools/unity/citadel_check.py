"""Check final exported summit files using the same axis change and triangle
order as ValleyMeshImporter. Run with python citadel_check.py <folder>.
"""
from pathlib import Path
import sys,gzip,json,struct
from collections import Counter
import numpy as np
from scipy.spatial import cKDTree
r=Path(sys.argv[1])
layout=json.loads((r/'Layout.json').read_text('utf8'))
grade=np.fromfile(r/'Grade.bytes','<i2').reshape((289,517))*.01
dt=np.dtype([('p','<f4',3),('n','<i2',3),('t','<f4',2),('rgb','3u1')])
nx=0
sizes=Counter()
small=Counter()
flips=Counter()
positions=set();delta=[];sample={};normals={};shading=[]
ring=Counter()
directions=Counter()
seen=np.zeros_like(grade)
high=0
closest=1e9

# Recover all routes from the final navigation file, independently of
# Blender and of the Dijkstra graph used to build it. Walk the links in
# chart order, where Y increases toward the south.
ab=(r/'Lanes.bytes').read_bytes()
sig,mw,mh,unit,posts=struct.unpack_from('<4siiii',ab)
assert (sig,mw,mh,unit,posts)==(b'UL01',247,471,1,9)
pins=json.loads((r/'Posts.json').read_text(encoding='utf8'))['points']
targets=np.frombuffer(ab,'<i4',2*posts,offset=20).reshape(-1,2)
assert all(c['bikeLimit']==0 for c in pins)
assert {c['id'] for c in pins if c['vehicleLimit']>0}=={'A','F','SW HQ','NE HQ'}
assert [(c['pixel']['x'],c['pixel']['y']) for c in pins]==list(map(tuple,targets))
grid=np.frombuffer(ab,'u1',offset=20+8*posts).reshape((2,posts,2,mh,mw))
step=((1,0),(1,1),(0,1),(-1,1),(-1,0),(-1,-1),(0,-1),(1,-1))
# An NPC can start anywhere in the walkable region after a deployment or
# a fight, even on a spur that no shortest post-to-post route visits.
# Check every decoded field by doubling the distance travelled each pass.
def validate_field(kind):
    passable=grid[kind,0,0]!=255
    count=int(passable.sum())
    y,x=np.where(passable)
    index=y*mw+x
    offsets=np.array(step)
    x0=layout['bounds'][0]+136
    z0=layout['bounds'][3]+212
    paths=np.zeros((8,mh,mw),dtype=bool)
    grade_max=0
    for k,(tx,ty) in enumerate(targets):
        path,cost=grid[kind,k]
        assert np.array_equal(passable,path!=255)
        assert np.array_equal(passable,cost!=255)
        assert np.all((path<8)|(path==254)|(path==255))
        assert (path==254).sum()==1 and path[ty,tx]==254
        goal=ty*mw+tx
        d=path[y,x]
        active=d<8
        paths[d[active],y[active],x[active]]=True
        mx,my=offsets[d%8].T
        mx[d==254]=0
        my[d==254]=0
        xx=x+mx
        yy=y+my
        assert xx.min()>=0 and xx.max()<mw and yy.min()>=0 and yy.max()<mh
        assert passable[yy,xx].all() and (cost[yy,xx]<=cost[y,x]).all()
        assert passable[y,xx].all() and passable[yy,x].all()
        prev=np.arange(mw*mh)
        dest=yy*mw+xx
        prev[index]=dest
        # If no cycle exists, every cell has reached
        # the unique goal in at most count steps.
        for _ in range(count.bit_length()):
            if (prev[index]==goal).all():break
            prev=prev[prev]
        assert (prev[index]==goal).all()
        run=np.maximum(1,np.hypot(mx,my))
        rise=np.abs(grade[x+x0,z0-y]-grade[xx+x0,z0-yy])
        grade_max=max(grade_max,float(np.max(rise/run)))
    assert grade_max<(.43 if kind else .80)
    # Merge opposite directions to get each undirected edge once.
    for direction,(dx,dy) in enumerate(step[:4]):
        paths[direction]|=np.roll(paths[direction+4],(-dy,-dx),axis=(0,1))
    d,y,x=np.where(paths[:4])
    # Sample each edge in sixths. The furthest point from any
    # sample is half a diagonal substep, just under 12 cm.
    n=6
    cells=np.column_stack((x,y))
    line=(cells[:,None]*n+np.arange(n+1)[None,:,None]*offsets[d,None]).reshape(-1,2)
    stride=mw*n
    key=np.unique(line[:,1]*stride+line[:,0])
    points=np.column_stack((key%stride/n+layout['bounds'][0],layout['bounds'][3]-key//stride/n))
    print('TRACK' if kind else 'FOOT',count,'accessible cells',count*posts,
          'decoded starts',len(d),'links',len(points),'samples',round(grade_max,3),'max rise per metre')
    return cKDTree(points)

def curves(kind):
    segments=set()
    count=0
    for n,(tx,ty) in enumerate(targets):
        path,dist=grid[kind,n]
        assert path[ty,tx]==254 and dist[ty,tx]==0
        for x,y in targets:
            if x==tx and y==ty:continue
            local=set()
            while (x,y)!=(tx,ty):
                assert (x,y) not in local
                local.add((x,y))
                cmd=path[y,x]
                assert cmd<8
                dx,dy=step[cmd]
                assert 0<=x+dx<mw and 0<=y+dy<mh and dist[y+dy,x+dx]<=dist[y,x]
                if cmd%2:assert path[y,x+dx]!=255 and path[y+dy,x]!=255
                segments.add(tuple(sorted([(x-112,280-y),(x+dx-112,280-y-dy)])))
                x+=dx;y+=dy
            count+=1
    assert count==posts*(posts-1)
    lines=np.array(sorted(segments),'d')
    # 8 substeps per cell, so the distance to the nearest sample on
    # either a diagonal or an axial step is strictly below 9 cm.
    u=np.linspace(0.,1.,9)[None,:,None]
    points=lines[:,0:1]*(1-u)+lines[:,1:2]*u
    p=np.unique(points.reshape(-1,2),axis=0)
    xy=lines.astype('i')
    alt=grade[xy[:,:,0]+136,xy[:,:,1]+212]
    pitch=np.degrees(np.arctan(np.abs(alt[:,0]-alt[:,1])/np.linalg.norm(lines[:,1]-lines[:,0],axis=1)))
    assert np.max(pitch)<21.5
    print('TRACK' if kind else 'FOOT',count,'routes',len(p),'samples, grade max',round(float(pitch.max()),1),'degrees')
    return cKDTree(p)
walks=[curves(0),curves(1),validate_field(0),validate_field(1)]
nearby=[{} for _ in walks]

# Include nearby landmarks even if a broad route has more clearance
# than the required footprint. Keep the minimum passing distance fixed.
def projected_edges(kind,a,b,radius=0):
    # Distance from every nearby route sample to the edge, including
    # ends. Use the edge midpoint and half-length for the broad phase.
    for tree,collisions,search_radius in zip(walks,nearby,(4.25,4.25,1.55,1.55)):
        delta=b-a
        size=(delta*delta).sum(1)
        reach=search_radius+.5*np.sqrt(size)+radius
        mid=(a+b)*.5
        keep,=np.where(tree.query(mid)[0]<=reach)
        if not len(keep):continue
        groups=tree.query_ball_point(mid[keep],reach[keep])
        k=np.repeat(keep,[len(g) for g in groups])
        samples=np.concatenate(groups)
        q=tree.data[samples]
        fraction=np.clip(np.einsum('ij,ij->i',delta[k],q-a[k])/np.maximum(1e-9,size[k]),0,1)
        dist=np.linalg.norm(a[k]+delta[k]*fraction[:,None]-q,axis=1)-np.broadcast_to(radius,len(a))[k]
        idx=np.argmin(dist)
        best=collisions.get(kind,(search_radius,None))[0]
        if dist[idx]<best:collisions[kind]=(float(dist[idx]),q[idx].tolist())

garden=json.loads((r/'Grove.json').read_text(encoding='utf8'))
trees=[]
for t in garden['plants']:
    entry=garden['models'][t['model']]
    if t.get('background') or entry['radius']<=0:continue
    # Plant transforms are Unity coordinates. Only VCM1 needs the Z flip.
    x,_,z=t['at']
    yaw=np.radians(t['turn'])
    v=entry['links']
    d=np.array(v[6:9])*.8+np.array(v[9:12])*.2
    # Bent stem, projected over the first 1.8 m of collision height.
    u,_,w=d*min(1.8/d[1],t['size']*v[10]/np.linalg.norm(d))
    endx=x+np.cos(yaw)*u+np.sin(yaw)*w
    endz=z+np.cos(yaw)*w-np.sin(yaw)*u
    trees.append([x,z,endx,endz,.91*t['size']*entry['radius']])
trees=np.asarray(trees)
projected_edges('trunk',trees[:,:2],trees[:,2:4],trees[:,4])

# Verify the placed stones and water independently of the authored
# centre lines. A correct contour alone cannot catch buried courses.
exposure=[]
basins=[]
ponds=[]
def height(pts):
    x=pts[:,0]+136
    z=pts[:,2]+212
    i=x.astype('i')
    j=z.astype('i')
    u=x-i
    v=z-j
    t=np.minimum(u,v)
    return (grade[i,j]*(1-np.maximum(u,v))+grade[i+1,j]*(u-t)
            +grade[i,j+1]*(v-t)+grade[i+1,j+1]*t)

def inspect(kind,blob,f,solid):
    global high,closest
    p=blob['p']*np.array([1,1,-1],dtype='d')
    n=blob['n'].astype('f')*np.array([1,1,-1],dtype='d')/32760.
    assert np.isfinite(p).all() and np.isfinite(blob['t']).all()
    a=p[f[:,0]]
    tri=np.cross(p[f[:,1]]-a,p[f[:,2]]-a)
    weight=np.linalg.norm(tri,axis=1)
    dot=np.sum(tri*n[f].mean(axis=1),axis=1)
    small[kind]+=int(np.sum(weight<.0000001))
    flips[kind]+=int(np.sum(dot<=0))
    sizes[kind]+=len(f)
    if kind=='courses':
        # Each facing stone begins with eight points on its outer face,
        # followed by eight bevel quads. Sample the face centre once.
        front=p.reshape(-1,40,3)[:,:8].mean(axis=1)
        exposure.extend((front[:,1]-height(front)).tolist())
    if kind=='basin':basins.append(p)
    if kind=='mirror':ponds.append(p)
    if kind in ['soil','relief']:
        directions[kind]+=int(np.sum(tri[:,1]<=0))
        if not solid:
            assert kind=='relief'
            left,right,south,north=layout['bounds']
            outside=np.maximum(np.maximum(left-p[:,0],p[:,0]-right),np.maximum(south-p[:,2],p[:,2]-north))
            closest=min(closest,float(np.min(outside)))
        if kind=='soil':
            x=np.rint(p[:,0]).astype('i')+136
            z=np.rint(p[:,2]).astype('i')+212
            assert np.max(abs(grade[x,z]-p[:,1]))<=.0051
            seen[x,z]+=1
        lo=(p[:,0]==-136)|(p[:,0]==152)
        edges=(lo&(p[:,2]>=-212)&(p[:,2]<=304))|(((p[:,2]==304)|(p[:,2]==-212))&(p[:,0]>=-136)&(p[:,0]<=152))
        for i in np.where(edges)[0]:
            key=tuple(p[i,[0,2]])
            if kind=='soil':
                positions.add(key);sample[key]=p[i,1]
                if key in normals:shading.append(np.linalg.norm(normals[key]-n[i]))
                normals[key]=n[i]
            else:
                assert key in positions, p[i]
                ring[key]+=1
                delta.append(abs(p[i,1]-sample[key]))
                shading.append(np.linalg.norm(normals[key]-n[i]))
        high=max(high,np.linalg.norm(p[:,[0,2]],axis=1).max())
for name in ('Ridge','Groves','Panorama'):
    with gzip.open(r/(name+'.valleymesh')) as g:
        sig,count=struct.unpack('<4si',g.read(8))
        assert sig==b'VCM1'
        for j in range(count):
            idx,sub,a,b,w=struct.unpack('<iiiii',g.read(20))
            assert idx==nx and idx==layout['chunks'][idx]['id'] and w in (2,4) and sub==0 and b%3==0
            v=np.frombuffer(g.read(a*dt.itemsize),dt)
            f=np.frombuffer(g.read(b*w),'<u2' if w==2 else '<i4').reshape(-1,3)
            assert f.min()>=0 and f.max()<a
            part=layout['chunks'][idx]
            assert part['bank'] in ('','terrain','outdoorStone','outdoorWood')
            if part['bank'] in ('outdoorStone','outdoorWood'):
                q=v['p'][:,[0,2]]*np.array([1.,-1.])
                ends=np.concatenate([f[:,[i,(i+1)%3]] for i in range(3)])
                edges=np.unique(np.sort(ends,axis=1),axis=0)
                for start in range(0,len(edges),4096):
                    batch=edges[start:start+4096]
                    projected_edges(part['kind'],q[batch[:,0]],q[batch[:,1]])
            inspect(part['kind'],v,f[:,[0,2,1]],part['bank']=='terrain')
            nx+=1
        assert g.read()==b''
face=np.asarray(exposure)
visible=np.mean(face>0)
print('Masonry',len(face),'above grade',round(100*visible,2),'%')
assert len(face)>20000 and visible>.72 and np.max(face)>6
assert len(basins)==len(ponds)==1
steps=np.concatenate(basins)
pond=np.concatenate(ponds)
pool=pond.mean(axis=0)
assert np.ptp(pond[:,1])<.0001 and np.all(pond.min(axis=0)>steps.min(axis=0))
assert np.all(pond.max(axis=0)<steps.max(axis=0))
assert np.linalg.norm(((steps.min(axis=0)+steps.max(axis=0))*.5-pool)[[0,2]])<.05
assert .12<pool[1]-height(pool[None,:])[0]<.59
ix=int(round(pool[0]-layout['bounds'][0]))
iz=int(round(layout['bounds'][3]-pool[2]))
assert (grid[:,:,0,iz,ix]==255).all()
print('Pool',np.round(pool,2),'centre clear of both route networks')
for key,x,z,dx,dz in (('South',19,-157,-.196,-.981),('West',-47,15,-.646,-.763),('East',94,55,.921,.392)):
    # The path remains connected into and out of the opening even if
    # a shortest path between two objectives never leaves the walls.
    t=np.arange(-4,12.05,.5)
    q=np.column_stack((x+dx*t-layout['bounds'][0],layout['bounds'][3]-z-dz*t))
    for kind in range(2):
        yy,xx=np.where(grid[kind,0,0]!=255)
        nearest=cKDTree(np.column_stack((xx,yy))).query(q)[0].max()
        print(key,kind,'max gap to field',round(float(nearest),2))
        assert nearest<1.16
    grades=[]
    for lateral in (-1.,0.,1.):
        t=np.arange(-5.,19.,.2)
        axis=np.column_stack((x+dx*t+dz*lateral,t,z+dz*t-dx*lateral))
        grades.append(np.max(np.abs(np.diff(height(axis))))/.2)
    print(key,'gate peak grades',np.round(grades,3))
    assert max(grades)<.38
print('max gap',max(delta),'unequal',np.count_nonzero(delta))
print('parts',nx,len(layout['chunks']),'triangles',sum(sizes.values()),'grade',np.sum(seen>0),'expected',grade.size)
print('seam',len(positions),len(ring),'unmatched',len(positions-set(ring)),'reversed',directions,'horizon',round(high))
print('collapsed',+small,'winding',+flips)
print('normal mismatch',max(shading))
assert nx==len(layout['chunks']) and np.min(seen)>0 and set(ring)==positions and len(positions)==1608
assert sum(directions.values())==0
assert max(delta)==0 and max(shading)<.00006
assert sum(small.values())==sum(flips.values())==0
print('flight margin',round(closest,2))
assert closest>135+16
# Horizontal buffers on the authored approach lines. Add the maximum
# sampling distance. Dynamic driving and opposing traffic are tested in play.
for i,(margin,matches) in enumerate(zip((.68,1.72,.48,1.24),nearby)):
    error=.09 if i<2 else .12
    closest=min(matches.values(),default=(4.25 if i<2 else 1.55,None))
    print(('main walk','main tracks','all walk','all tracks')[i],
          'buffer',round(closest[0],3),'sample',closest[1])
    assert closest[0]>margin+error
print('VALID')
