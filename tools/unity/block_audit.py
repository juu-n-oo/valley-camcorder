"""Offline check of the installed export. Run with python -B tools/unity/block_audit.py.
No Unity, Blender, local reference film or external packages are required.
Checks the registration of portal walks and drivable lanes against the
serialized physics shapes, planting list, parked cars and actual wheel stops.
"""
from pathlib import Path
import gzip
import json
import struct
from block_plan import DOMAIN, DOOR_WALKS, ROADS, HOUSES, grade_at
from block_spatial import collision, footprint, ground_box

ROOT=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Block'

def verify(test,description):
    if not test:raise ValueError(description)

def wheel_stops(path,ids):
    # VCM1 stores x, y, -z, signed normals, UVs and three colour bytes.
    stride=struct.Struct('<fff3hff3B').size
    with gzip.open(path,'rb') as fin:
        tag,count=struct.unpack('<4si',fin.read(8))
        verify(tag==b'VCM1' and count>0,'Invalid mesh header')
        for _ in range(count):
            key,material,n,indices,width=struct.unpack('<iiiii',fin.read(20))
            verify(width in (2,4) and n>0 and indices>0 and indices%3==0,(key,n,indices,width))
            if key not in ids:
                fin.seek(n*stride+indices*width,1)
                continue
            verify(n%24==0 and material==0,('Changed wheel stop topology',key))
            for j in range(n//24):
                chunk=fin.read(24*stride)
                points=[struct.unpack_from('<fff',chunk,i*stride) for i in range(24)]
                left=min(p[0] for p in points)
                right=max(p[0] for p in points)
                low=min(-p[2] for p in points)
                high=max(-p[2] for p in points)
                yield footprint((left+right)*.5,(low+high)*.5,right-left,high-low),max(p[1] for p in points)
            fin.seek(indices*width,1)
        verify(not fin.read(1),'Unexpected data after geometry')

def tyre_clearance(cars,stops):
    """Conservative projection of the lower tyre chord at each rubber pad.
    Use the serialized pose (including pitch and roll) and measured pad top
    instead of relying on nominal stall centres. A side-view gap alone
    would miss the leading corner of a tilted wheel.
    """
    import math
    def bin(x,z):return math.floor(x/2),math.floor(z/2)
    pads={}
    for face,h in stops:pads.setdefault(bin(*face[:2]),[]).append((face,h))
    count=near=0
    bad=[]
    for j,e in enumerate(cars['cars']):
        X,Y,Z=e['at']
        if e.get('lower'):continue
        a,b,r,w,skin=cars['models'][e['model']]['tyres']
        pitch,yaw,roll=map(math.radians,e['turn'])
        ca,sa=math.cos(pitch),math.sin(pitch)
        cb,sb=math.cos(yaw),math.sin(yaw)
        cc,sc=math.cos(roll),math.sin(roll)
        for u in (-w,w):
            for v in (a,b):
                count+=1
                x=u*cc-r*sc
                y=(u*sc+r*cc)*ca-v*sa
                z=(u*sc+r*cc)*sa+v*ca
                ax=X+cb*x+sb*z
                bz=Z-sb*x+cb*z
                i,k=bin(ax,bz)
                for l in (i-1,i,i+1):
                    for m in (k-1,k,k+1):
                        for pad,h in pads.get((l,m),()):
                            if abs(ax-pad[0])>.62 or abs(bz-pad[1])>.77:continue
                            near+=1
                            # Roll can lower the outer edge of the tyre.
                            dy=Y+y-h-skin*abs(sc)
                            if dy>=r:continue
                            chord=math.sqrt(r*r-max(0,dy)**2)
                            ty=footprint(ax,bz,2*(skin+abs(sc)*r),2*(chord+.004),e['turn'][1])
                            if collision(pad,ty,0):
                                bad.append((j,round(ax,3),round(bz,3),round(h,3)))
    print('Wheels',count,'pad comparisons',near,'candidates',len(bad))
    verify(count>2500 and near>500 and not bad,('Wheel stop',bad[:10]))

def street_clearance(data,cars,trees):
    """Check unrelated, near-grade props outside of as well as inside roads.

    Oriented footprints and vertical intervals are conservative at kerbs.
    Adjacent barrier sockets seat on their common post. A different run or
    a deep overlap is never exempted.
    """
    grid={}
    issues=[]
    count=seated=0

    def adjacent(first,second):
        u=first.split('/')
        v=second.split('/')
        return (u[0] in ('Kerb','Guide') and u[:-1]==v[:-1]
                and abs(int(u[-1])-int(v[-1]))==1)

    def insert(label,shape,low,high):
        nonlocal count,seated
        x,z,w,d,_,_=shape
        radius=w+d+.1
        visited=set()
        for ix in range(int((x-radius)//8),1+int((x+radius)//8)):
            for iz in range(int((z-radius)//8),1+int((z+radius)//8)):
                bucket=grid.setdefault((ix,iz),[])
                for k,other,box,a,b in bucket:
                    if k in visited or other==label or min(high,b)-max(low,a)<.025:continue
                    visited.add(k)
                    if not collision(shape,box,-.004):continue
                    if adjacent(label,other) and not collision(shape,box,-.075):
                        seated+=1
                    else:issues.append((label,other,round(x,2),round(z,2)))
                bucket.append((count,label,shape,low,high))
        count+=1

    for j,e in enumerate(data['volumes']):
        label=e.get('group')
        if not label:
            if e['kind'] not in ('Streetlight','Call','Swing','Drinks','Climber','Bars',
                                  'Basketball','Seesaw','Booth','Vent','Bollard','Board'):continue
            label=f"fixed/{e['kind']}/{j}"
        x,y,z=e['at']
        shape,r=ground_box(e)
        local=grade_at(x,z)
        if y-r<=local+3.8 and y+r>=local+.12:
            insert(label,shape,y-r,y+r)
    for j,e in enumerate(cars['cars']):
        x,y,z=e['at']
        if y<grade_at(x,z)-1:continue
        w,h,d=cars['models'][e['model']]['size']
        insert(f'car/{j}',footprint(x,z,w,d,e['turn'][1]),y+.12,y+h-.04)
    for j,e in enumerate(trees['plants']):
        if e['model']>4 or e.get('background'):continue
        x,y,z=e['at']
        width=.4*e['size']
        insert(f'tree/{j}',footprint(x,z,width,width),y,y+4)
    print('Street volumes',count,'seated joints',seated,'unrelated contacts',len(issues))
    verify(not issues,('Intersecting props',issues[:12]))

def mirror_approaches(data):
    # The two straight legs must be visible on the driver side, with the
    # face normal on their bisector. GroundStop also checks both eye lines
    # in the built game. Counting mirrors would not catch a backwards one.
    posts=[v for v in data['volumes'] if v['kind']=='Mirror' and v['size'][1]>2]
    verify(len(posts)==10,'Missing corner mirror or support')
    for post in posts:
        x,y,z=post['at']
        a=post['yaw']
        verify(abs(a) in (45,135),('Face direction',post))
        sx=1 if a>0 else -1
        sz=1 if abs(a)<90 else -1
        for dx,dz in ((2.5,2.5),(6,2.75),(2.75,6),(8,3.5),(3.5,8)):
            xx,zz=x+dx*sx,z+dz*sz
            verify(any(l<=xx<=r and b<=zz<=t for l,r,b,t in ROADS),
                   ('Mirror aimed outside junction',post['group'],xx,zz))
    print('Junction mirrors',len(posts),'approach lanes',len(posts)*2)

def audit(root=ROOT):
    def load(name):return json.loads((root/(name+'.json')).read_text(encoding='utf8'))
    data=load('Plans')
    cars=load('Parking')
    trees=load('Grove')
    verify(tuple(data['bounds'])==DOMAIN and len(data['towers'])>=len(HOUSES),'Missing tower or domain')
    verify(len(DOOR_WALKS)>=len(HOUSES),'Entrance registration is incomplete')
    reserved=[(name,i,footprint((a+b)*.5,(c+d)*.5,b-a,d-c))
              for name,intervals in (('road',ROADS),('gate',DOOR_WALKS))
              for i,(a,b,c,d) in enumerate(intervals)]
    bad=[]
    tested={}
    def test(kind,key,shape):
        tested[kind]=tested.get(kind,0)+1
        for tag,j,rect in reserved:
            if collision(shape,rect,-.015):
                bad.append((kind,key,tag,j,tuple(round(k,3) for k in shape[:4])))
    # Lanes on the visual apron are separate from the playable road list.
    # Test every connecting mouth through the last playable metre. An
    # ungrouped acoustic baffle previously blocked the central exit even
    # though the asphalt and the cross-street texture were continuous.
    mouths=[(-224,-212,280,301),(-68,-60,280,301),(210,222,278,301)]
    for j,(a,b,c,d) in enumerate(mouths):
        reserved.append(('avenue',j,footprint((a+b)*.5,(c+d)*.5,b-a,d-c)))
    # Keep the path between the play islands and the approach to the
    # ramp free of benches, parked bikes and other loose furniture.
    reserved.append(('play',0,footprint(121.385,243.97,1.641,21.26)))
    reserved.append(('return ramp',0,footprint(-144.55,91.002,4.46,1.331)))
    for v in data['volumes']:
        if v['kind']=='Shield':
            x,y,z=v['at'];box,r=ground_box(v)
            if y-r<grade_at(x,z)+2.74:test('shield',v['at'],box)
    parts={e['group'] for e in data['geometry'] if e.get('parts')}
    street_clearance(data,cars,trees)
    mirror_approaches(data)
    owners=set()
    for e in data['volumes']:
        group=e.get('group')
        if not group:continue
        owners.add(group)
        x,y,z=e['at']
        box,r=ground_box(e)
        if y-r>grade_at(x,z)+2.74 or y+r<grade_at(x,z)+.14:continue
        test('fixture',group,box)
    verify(not parts-owners,('Missing contact owner',sorted(parts-owners)[:4]))
    for e in data['geometry']:
        if e['kind']=='CableRun':
            ends=e['group'].split('|')
            verify(len(set(ends))==2 and len(ends)==2 and all(end in parts for end in ends),('Cable',ends))
    for j,e in enumerate(cars['cars']):
        x,y,z=e['at']
        if y<grade_at(x,z)-1:continue
        w,h,d=cars['models'][e['model']]['size']
        test('parked',j,footprint(x,z,w,d,e['turn'][1]))
        verify(e['error']<=.007,('Wheel fit',j,e['error']))
    for j,e in enumerate(trees['plants']):
        if e['model']>4 or e.get('background'):continue
        x,_,z=e['at']
        test('trunk',j,footprint(x,z,.52,.52))
    ids=set()
    for item in data['geometry']:
        if item['kind']!='Stop':continue
        verify(not any(item['at']) and not item['yaw'] and item['size']==[1,1,1],'Non-world-space wheel stop')
        ids.add(item['id'])
    stops=list(wheel_stops(root/'Quarter.valleymesh',ids))
    for j,(s,h) in enumerate(stops):test('stop component',j,s)
    tyre_clearance(cars,stops)
    verify(all(tested.get(t,0)>0 for t in ('trunk','parked','fixture','stop component')),tested)
    print('Registration',tested,'roads',len(ROADS),'mouths',len(mouths),'passages',len(DOOR_WALKS),'conflicts',len(bad))
    verify(not bad,('Unexpected overlap',bad[:12]))

if __name__=='__main__':audit()
