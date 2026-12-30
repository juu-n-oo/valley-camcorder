"""Bake a single yard response field with Blender after block_motorpool.py.
Independent of time of day. It never includes NPCs or destructible props.
R static footing, G vegetation and loose verge, B shoulder / grit and
A wheel polishing. All four channels are linear coefficient fields.
"""
from pathlib import Path
import sys, struct, zlib, json, math
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_plan import ROADS, grade_at
from block_geometry import U

N=2048
SPAN=480.0
X0=-240.0
Z0=-106.0
PITCH=SPAN/N
def edge(x):return np.clip(x,0.,1.)
def smooth(x):
    t=edge(x)
    return t*t*(3.-2.*t)
def region(lo,hi,xz):
    return slice(max(0,math.floor((lo-xz)/PITCH)),min(N,math.ceil((hi-xz)/PITCH)))
def store_raw(path,image):
    # Store exactly the same bytes on any display or Blender view transform.
    def chunk(tag,b):
        return struct.pack('>I',len(b))+tag+b+struct.pack('>I',zlib.crc32(tag+b)&0xffffffff)
    header=struct.pack('>2I5B',N,N,8,6,0,0,0)
    data=np.asarray(edge(image[::-1])*255+.5,dtype='u1')
    raw=b''.join(b'\0'+row.tobytes() for row in data)
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',header)+chunk(b'IDAT',zlib.compress(raw,7))+chunk(b'IEND',b''))

def bake():
    f=np.zeros((N,N,4),dtype='f')
    x=(np.arange(N,dtype='f')+.5)*PITCH+X0
    z=(np.arange(N,dtype='f')+.5)*PITCH+Z0
    def patch(a,b,c,d):
        sx=region(a,b,X0)
        sz=region(c,d,Z0)
        return f[sz,sx],x[None,sx],z[sz,None]
    def edge_mass(x0,z0,w,d,yaw,scale,pad,channel=0):
        a=math.radians(yaw);co=math.cos(a);si=math.sin(a)
        u=abs(co)*w*.5+abs(si)*d*.5+pad
        v=abs(co)*d*.5+abs(si)*w*.5+pad
        if x0-u>=x[-1] or x0+u<=x[0] or z0-v>=z[-1] or z0+v<=z[0]:return
        box,l,m=patch(x0-u,x0+u,z0-v,z0+v)
        ox=l-x0;oz=m-z0
        dx=np.maximum(np.abs(co*ox-si*oz)-w*.5,0.)
        dz=np.maximum(np.abs(si*ox+co*oz)-d*.5,0.)
        pressure=(1.-smooth(np.sqrt(dx*dx+dz*dz)/pad))*scale
        box[...,channel]=np.maximum(box[...,channel],pressure)
    plan=json.loads((U/'Plans.json').read_text('utf8'))
    lot=json.loads((U/'Parking.json').read_text('utf8'))
    grove=json.loads((U/'Grove.json').read_text('utf8'))
    # Use the actual two-metre paving polygons rather than a distance to
    # a whole path bounding box. Skip expanded asphalt at every junction.
    from block_paving import tile
    # One extra texel of grade samples on all four sides. Use the same
    # odd metre centres as the 2 m collision tiles for every map span.
    cx=range(int(X0)-1,int(X0+SPAN)+2,2)
    cz=range(int(Z0)-1,int(Z0+SPAN)+2,2)
    cells=np.array([[tile(u,v) for u in cx] for v in cz])
    for iz,row in enumerate(cells[1:-1],1):
        zc=cz[iz]
        for ix,k in enumerate(row[1:-1],1):
            if k!=91:continue
            xc=cx[ix]
            for dx,dz in [(0,1),(0,-1),(1,0),(-1,0)]:
                other=cells[iz+dz,ix+dx]
                if other in (0,91):continue
                # The drain is just off the shoulder. Grit spreads slightly
                # further where a soil bed actually borders the carriageway.
                t=xc+dx;s=zc+dz
                box,l,m=patch(t-2.,t+2.,s-2.,s+2.)
                u=(l-t)*dx+(m-s)*dz
                v=np.maximum(0.,np.abs((l-t)*dz-(m-s)*dx)-1.)
                d=np.sqrt(v*v+(u+.128)**2)
                base=1.-smooth(d/(1.04 if other==96 else .8))
                box[...,2]=np.maximum(box[...,2],base)
                if other==96:box[...,1]=np.maximum(box[...,1],.53*base)
    for a,b,c,d in ROADS:
        hori=(b-a)>(d-c)
        width=(d-c if hori else b-a)
        if width<4:continue
        box,l,m=patch(a,b,c,d)
        along=(l if hori else m)
        across=(m if hori else l)-((c+d if hori else a+b)*.5)
        wobble=.148*np.sin(along*.105+a)+.083*np.sin(along*.29+c)
        turn=smooth(np.minimum(along-(a if hori else c),(b if hori else d)-along)*.282)
        for offset in ((-width*.227,width*.227) if width>6 else (0,)):
            sway=np.abs(across-wobble-offset)
            tracks=(1.-smooth(np.abs(sway-.78)/.457))*.72+.28*(1.-smooth(sway/1.54))
            box[...,3]=np.maximum(box[...,3],turn*tracks)
    # Soften capillary damp where the wall meets hard paving. Keep the
    # sheltered gallery clear: its actual individual footings are in Plans.
    for v in plan['volumes']:
        if v.get('group') or v['kind'] not in ('Wing','Core','Shop','Streetfront','Annex','Shield'):continue
        a,y,b=v['at'];w,h,d=v['size'];angle=v['yaw']
        if abs((y-h*.5)-grade_at(a,b))>1.15:continue
        edge_mass(a,b,w,d,angle,.54,.48)
        edge_mass(a,b,w,d,angle,.31,2.41)
    for q in grove['plants']:
        a,y,b=q['at'];m=q['model'];s=q['size']
        if m<5:
            # Only a soil ring survives a toppled tree, not its crown shadow.
            edge_mass(a,b,s*.26,s*.26,0,.78,1.06*s,1)
        else:
            edge_mass(a,b,.39*s,.33*s,q['turn'],.54 if m<8 else .34,.51*s,1)
    cars=0
    for q in lot['cars']:
        a,y,b=q['at'];angle=q['turn'][1]
        if y<grade_at(a,b)-2:continue
        cars+=1
        model=lot['models'][q['model']]
        w,h,d=model['size']
        edge_mass(a,b,w*.68,d*.79,angle,.76,.84)
        front,back,r,track,rubber=model['tyres']
        si,co=math.sin(math.radians(angle)),math.cos(math.radians(angle))
        for u in (-track,track):
            for v in (front,back):
                edge_mass(a+u*co+v*si,b-u*si+v*co,rubber*1.85,r*.69,angle,1.,.29)
    from block_sky import obstruction
    sky=obstruction(plan,X0,Z0,SPAN,N)
    # Retain the compact tyre and foundation shadows at oblique angles.
    # The broader loss of sky is already partially compensated by the
    # light bounced from the painted concrete, never a second sun shadow.
    f[...,0]+=sky*(1.-f[...,0])*.681
    assert cars>80 and np.isfinite(f).all()
    path=U/'Lanes.png'
    store_raw(path,f)
    print('YARD paint',cars,'cars',str(path.stat().st_size),'bytes',np.mean(f,axis=(0,1)))
if __name__=='__main__':bake()
