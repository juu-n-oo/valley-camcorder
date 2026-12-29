"""Locate the original wall courses and deck fittings in the baked valley.
The measured envelopes are local to each proxy. We only remove whole faces
of the baked fittings, never the boardwalk, steps, landscape or buildings.
"""
import numpy as np, json,struct,math,gzip
from pathlib import Path
from math import sin,cos
from collections import Counter
room=Path(__file__).resolve().parents[2]/'unity/Assets/Valley' if Path(__file__).resolve().parent.name=='unity' else Path.cwd().parent
world=json.loads((room/'Source/World.json').read_text('utf8'))
proxies=world['boxes']
walls=[(i,b) for i,b in enumerate(proxies) if b['owner']==-1 and b['size'][0]==.38 and b['size'][1]>.42]
benches=[(i,b) for i,b in enumerate(proxies) if b['owner']==-1 and b['size']==[.45,.092,1.69]]
decks=[(i,b) for i,b in enumerate(proxies) if b['owner']==-1 and b['size'][0]==2.46 and b['size'][1]==.115]
lounges=[(i,b) for i,b in enumerate(proxies) if b['owner']==-1 and b['size'][1:]==[.32,.67]]
tables=[(i,b) for i,b in enumerate(proxies) if b['owner']==-1 and b['size']==[.883,.069,.482]]
def local(points,b):
    x,y,z=(points-b['at']).T
    r=b['yaw']
    return np.column_stack((cos(r)*x-sin(r)*z,y,sin(r)*x+cos(r)*z))
dt=np.dtype([('p','<f4',3),('n','<i2',3),('uv','<f4',2),('rgb','3u1')])
def batches():
    wanted=set(world['solids'])
    for path in sorted((room/'Source/Meshes').glob('Meshes-*.valleymesh')):
        with gzip.open(path,'rb') as stream:
            sig,count=struct.unpack('<4si',stream.read(8))
            assert sig==b'VCM1',path
            for _ in range(count):
                idx,style,n,m,width=struct.unpack('<5i',stream.read(20))
                data=stream.read(n*dt.itemsize)
                ii=stream.read(m*width)
                if idx in wanted and style not in (1,3,4,5,21):
                    yield idx,style,np.frombuffer(data,dtype=dt),np.frombuffer(ii,dtype='<u2'if width==2 else '<u4').reshape(-1,3)
def mask(points,faces,b,site,style):
    x,y,z=local(points,b).T;w,h,d=b['size']
    if site=='lounge':
        select=(abs(x)<w*.5+.018)&(abs(z)<.407)&(y>=-.164)&(y<.626)
        return select[faces].all(1)
    if site=='table':
        select=(abs(x)<w*.5+.015)&(abs(z)<.259)&(y>=-.274)&(y<.132)
        return select[faces].all(1)
    if site=='wall':
        # dimensions of the original granite backing, rounded ashlar,
        # ridge course and the little cross rolls on the ridge
        base=(abs(x)<.25)&(abs(y)<=h*.5+.005)&(abs(z)<=d*.5+.025)
        top=(abs(x)<.303)&(abs(y-h*.5-.093)<.107)&(abs(z)<=d*.5+.096)
        return (base if style==2 else top)[faces].all(1)
    if site=='bench':
        plank=(abs(x)<.227)&(abs(y)<.048)&(abs(z)<.847)
        back=(abs(x-.2)<.036)&(abs(y-.28)<.142)&(abs(z)<.847)
        leg=(abs(x)<.137)&(abs(y+.22)<.222)&(abs(abs(z)-.63)<.044)
        return (plank|back if style==13 else leg)[faces].all(1)
    y=y-.058
    # The low sign, its two standards and the railing are separate
    # from the walking floor. Rail posts start slightly below it.
    seat=(abs(x-.15)<.216)&(abs(z+d*.22)<.84)&(y>=(.345 if style==13 else -.005))&(y<=.451)
    bars=(abs(x-1.162)<.09)&(abs(z)<d*.5+.01)&(y>=-.065)&(y<1.56)
    ends=(abs(abs(z)-d*.5+.055)<.069)&(abs(x-.10)<.958)&(y>=(.39 if style==13 else -.025))&(y<1.035)
    hits=ends[faces].all(1)|seat[faces].all(1)
    return hits if style==13 else hits|bars[faces].all(1)
def profile(verbose=False):
    stats={i:Counter() for i,b in walls+decks+benches+lounges+tables}
    for idx,style,v,triangles in batches():
        p=v['p']
        low,high=p.min(0),p.max(0)
        scans=[]
        for kind,data in [('wall',walls),('deck',decks),('bench',benches),('lounge',lounges),('table',tables)]:
            if style not in {'wall':(2,20),'deck':(0,23,13,25),'bench':(0,13),'lounge':(13,14),'table':(13,15,25)}[kind]:continue
            for i,b in data:
                xx,yy,zz=b['at']
                r=.5*b['size'][2]+2
                if xx+r<low[0] or xx-r>high[0] or yy+2<low[1] or yy-1.6>high[1] or zz+r<low[2] or zz-r>high[2]:continue
                m=mask(p,triangles,b,kind,style)
                if m.any():
                    stats[i][style]+=int(m.sum())
                    scans.append((i,m))
        if scans:
            accept=np.logical_or.reduce([m for _,m in scans])
            if verbose:
                print(idx,style,int(accept.sum()),'/',len(accept),' '.join(str(i) for i,_ in scans))
            yield idx,style,v,triangles,accept,scans
    if verbose:
        for i,t in stats.items():print(i,dict(t))
if __name__=='__main__':
    print('walls',len(walls),'decks',len(decks));sets=list(profile(True))
    print('sets',len(sets),'faces',sum(int(m.sum()) for _,_,_,_,m,_ in sets))
    for i,b in decks:
        for j,c in enumerate(proxies):
            if c['owner']!=-1 or b==c:continue
            q=local(np.array([c['at']]),b)[0]
            if abs(q[0])<1.35 and abs(q[2])<b['size'][2]*.5+.2 and -.2<q[1]<1.95:print(i,j,c['size'],np.round(q,3))
