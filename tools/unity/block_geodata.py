"""Prepare a small set of elevation and class samples for Blender's outer ring.
Run with the staging directory described in docs/SONGGANG_HORIZON_208.md.
Only the final Blender assets are used by the game. No live tile service.
"""
from pathlib import Path
import sys, os, struct, zlib, json, gzip, math
import numpy as np
from scipy.ndimage import map_coordinates, minimum_filter, gaussian_filter

# Local +X follows the long side of the red outline, with +Z towards
# the boulevard. Align the two intersections, scaling the two map axes
# separately to meet the existing stylised playable streets.
co=math.cos(math.radians(20.9));sn=math.sin(math.radians(20.9))
def local(lon,lat):
    east=(lon-127.3855)*89680
    north=(lat-36.4315)*110980
    return (-sn*east-co*north-77.8)*1.043,(co*east-sn*north-11)*1.067+148
def degrees(x,z):
    s=x/1.043+77.8
    e=(z-148)/1.067+11
    return 127.3855+(co*e-sn*s)/89680,36.4315+(-sn*e-co*s)/110980

def tags(f):
    head=f.read(8); assert head[:4]==b'II*\x00',head
    f.seek(struct.unpack_from('<I',head,4)[0])
    entries=struct.unpack('<H',f.read(2))[0]
    table=[struct.unpack('<HHII',f.read(12)) for i in range(entries)]
    def attr(k,n,off):
        ty={1:'B',2:'c',3:'H',4:'I',12:'d'}.get(k)
        if not ty:return k
        size=struct.calcsize(ty)*n
        if size<=4:s=struct.pack('<I',off)[:size]
        else:f.seek(off);s=f.read(size)
        return struct.unpack('<'+str(n)+ty,s)
    return {t:attr(k,n,off) for t,k,n,off in table if t in (256,257,258,259,262,273,277,284,317,322,323,324,325,339,33550,33922,34735)}

def cover():
    # Read compressed tiles directly. A whole uncompressed one-channel
    # raster would have 1.3 billion pixels.
    with open(next(Path().glob('ESA_WorldCover*2021*v200*N36E126*Map.tif')),'rb') as f:
        tag=tags(f)
        assert [tag[j][0] for j in (256,257,258,259,317,322,323)]==[36000,36000,8,8,1,1024,1024]
        assert tag[33922][-3:]==(126.,39.,0.) and abs(1/tag[33550][0]-12000)<1e-3
        a,b=degrees(0,128)
        start=math.floor((a-126)*12000/1024)-3
        north=math.floor((39-b)*12000/1024)-3
        v=np.empty((6144,6144),'u1')
        for j in range(6):
            for i in range(6):
                slot=(north+j)*36+start+i
                f.seek(tag[324][slot])
                tile=zlib.decompress(f.read(tag[325][slot]))
                v[j*1024:j*1024+1024,i*1024:i*1024+1024]=np.frombuffer(tile,'u1').reshape(1024,1024)
        def at(x,z):
            lon,lat=degrees(x,z)
            u=np.int32((lon-126)*12000)-start*1024
            t=np.int32((39-lat)*12000)-north*1024
            if u.min()<0 or t.min()<0 or u.max()>=6144 or t.max()>=6144:
                raise ValueError('Cover extent too small')
            return v[t,u]
        return at


def sample():
    pixels=cover()
    # Detailed 8 metre neighbourhood, 32 metre distant colour raster.
    def grid(radius,step):
        a=np.arange(-radius,radius+1)*step
        out=np.empty((len(a),len(a)),'u1')
        for i in range(0,len(a),120):
            out[i:i+120]=pixels(a[i:i+120,None],a[None,:]+128)
        return out
    land=grid(1024,8)
    far=grid(448,32)
    from_srtm=gzip.decompress(Path('N36E127.hgt.gz').read_bytes())
    src=np.frombuffer(from_srtm,'>i2').reshape((3601,3601)).astype('f')
    missing=src < -200
    if missing.any():
        # Fill voids locally without smoothing sharp edges elsewhere.
        src[missing]=np.nan
        for _ in range(6):
            if not np.isnan(src).any():break
            available=(~np.isnan(src)).astype('f')
            sm=gaussian_filter(np.nan_to_num(src),2)
            mean=sm/np.maximum(.000001,gaussian_filter(available,2))
            src[np.isnan(src)]=mean[np.isnan(src)]
    # Mild opening removes survey spikes caused by tower roofs.
    bare=gaussian_filter(minimum_filter(src,3),.85)
    heights=gaussian_filter(src,.54)*.44+bare*.56
    del bare,src
    a=np.arange(-1152,1153)*30
    level=np.empty((len(a),len(a)),'f')
    for i in range(0,len(a),128):
        south,east=a[i:i+128,None],a[None,:]
        radius=np.hypot(south,east)
        fit=34000/np.maximum(radius,34000)
        lon,lat=degrees(south*fit,east*fit+128)
        coords=((37-lat)*3600,(lon-127)*3600)
        assert all(q.max()<=3600 and q.min()>=0 for q in coords)
        level[i:i+128]=map_coordinates(heights,coords,order=1,mode='nearest')
    # Relative to the play area's grade. Keep the broad river and
    # adjoining wetland low, taking out residual height noise on water.
    level-=24
    wet=gaussian_filter((far==80).astype('f'),.7)
    for i in range(768,1537):
        pos=(np.arange(-384,385)*30/32)+448
        blend=np.minimum(1,map_coordinates(wet,[np.full_like(pos,(i-1152)*30/32+448),pos],order=1)*1.35)
        level[i,768:1537]*=1-blend*.87
    np.savez_compressed('land.npz',height=np.rint(level*10).astype('<i2'),cover=land,belt=far)
    print('EXTERIOR',round(float(level.min()),2),round(float(level.max()),2),
          np.unique(land,return_counts=True),flush=True)


def ways(name):
    for w in json.load(open(name+'.json',encoding='utf8'))['elements']:
        path=np.array([local(v['lon'],v['lat']) for v in w['geometry']])
        yield path,w['tags']


def plan():
    roads=[]
    for path,t in ways('corridors'):
        if len(path)<2:continue
        kind=t.get('highway') or t.get('railway') or t.get('waterway')
        width=dict(motorway=22,trunk=20,primary=18,secondary=14,tertiary=10,
                   rail=5,river=23,canal=13).get(kind,8)
        if t.get('oneway')=='yes' and width>=14:width*=.64
        if t.get('tunnel','no')!='no':continue
        # Store only local shapes and surface classes.
        roads.append([kind,round(width,1),t.get('bridge','no')!='no',np.rint(path*10).astype(int).tolist()])
    plots=[]
    for path,t in ways('outline'):
        if len(path)<4 or np.linalg.norm(path[-1]-path[0])>.05:continue
        path=path[:-1]
        length=t.get('building:levels','0')
        floors=min(int(length),40) if length.isdigit() else 0
        plots.append([t['building'],floors,np.rint(path*10).astype(int).tolist()])
    with open('parcels.json','w',encoding='utf-8') as f:
        json.dump(dict(roads=roads,buildings=plots),f,separators=(',',':'))
    print('LAYOUT',len(roads),len(plots))


if __name__=='__main__':
    os.chdir(Path(sys.argv[1]).resolve())
    sample()
    plan()
