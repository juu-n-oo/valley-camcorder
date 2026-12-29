"""Blender finishing pass for the three original miniature launchers.
Use after gear-export.cjs. UVs, original scale, clearance for the moving
carriage and the track exit are preserved. The base .valleymesh is VCM1.
"""
from pathlib import Path
import bpy
import gzip,io,struct,sys
import numpy as np

source=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/ValleyGear/Meshes.valleymesh'
out=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else source
inputs=gzip.open(source,'rb')
dtype=np.dtype([('p','<f4',3),('n','<i2',3),('t','<f4',2),('rgb','u1',3)])
bands={18:(1.462,1.476,1.486),23:(.618,.624,.630),34:(1.454,1.464,1.475)}
finish=[None,(227,62,5),(105,40,12),(240,68,5)]
def cut(poly,z,sign):
    points=[]
    for i,p in enumerate(poly):
        a=poly[i-1]
        before=sign*(a[2]-z)
        after=sign*(p[2]-z)
        if before*after<0:
            q=a+(p-a)*(before/(before-after))
            q[2]=z
            points.append(q)
        if after>=0:points.append(p)
    return points
def area(p,f):
    t=p[f].astype(float)
    return np.linalg.norm(np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]),axis=1).sum()*.5
def paint(k,raw,f):
    p=raw['p'].astype(float)
    p[:,2]*=-1
    edges=bands[k]
    mask=p[f,2].max(1)>edges[0]
    if np.any((raw['rgb']==finish[3]).all(1)):return raw,f
    values=np.column_stack([p,raw['n'],raw['t'],raw['rgb']])
    added=[];tri=[]
    for face in f[mask]:
        poly=list(values[face])
        for i,c in enumerate(finish):
            band=poly if i==3 else cut(poly,edges[i],-1)
            if len(band)>=3:
                a=len(raw)+len(added)
                for pt in band:
                    r=pt.copy()
                    if c:r[8:]=c
                    added.append(r)
                for j in range(1,len(band)-1):tri.append([a,a+j,a+j+1])
            if i<3:poly=cut(poly,edges[i],1)
            if not poly:break
    new=np.array(added)
    buffer=np.empty(len(new),dtype=dtype)
    buffer['p']=new[:,:3]*[1,1,-1]
    buffer['n']=new[:,3:6].round()
    buffer['t']=new[:,6:8]
    buffer['rgb']=new[:,8:].round()
    layers=np.concatenate([raw,buffer])
    ids,order=np.unique(np.concatenate([f[~mask],tri]),return_inverse=True)
    mesh=layers[ids];faces=order.reshape(-1,3)
    # Validate geometry against the authored Blender shape, including the
    # narrow bands where a long chamfer intersects the paint boundary.
    gm=bpy.data.meshes.new('Launcher '+str(k))
    gm.from_pydata(mesh['p'].tolist(),[],faces.tolist())
    gm.update()
    delta=abs(area(raw['p'],f)-area(mesh['p'],faces))
    assert delta<.00001 and np.array_equal(np.ptp(raw['p'],axis=0),np.ptp(mesh['p'],axis=0))
    assert len(gm.polygons)==len(faces)
    marker=(mesh['rgb']==finish[3]).all(1)
    print('ACCENT',k,len(f),len(faces),np.sum(marker),delta)
    assert np.sum(marker)>30
    return mesh,faces
bpy.ops.wm.read_factory_settings(use_empty=True)
with inputs as stream:
    buf=io.BytesIO()
    header=stream.read(8);buf.write(header)
    assert header[:4]==b'VCM1'
    for i in range(struct.unpack('<i',header[4:])[0]):
        k,m,n,l,w=struct.unpack('<5i',stream.read(20))
        v=np.frombuffer(stream.read(dtype.itemsize*n),dtype=dtype)
        ix=np.frombuffer(stream.read(w*l),dtype='<u2' if w==2 else '<u4').reshape(-1,3)
        if k in bands:v,ix=paint(k,v,ix)
        if len(v)>65535:w=4
        buf.write(struct.pack('<5i',k,m,len(v),ix.size,w))
        buf.write(v.tobytes());buf.write(ix.astype('<u2' if w==2 else '<u4').tobytes())
    assert stream.read()==b''
out.write_bytes(gzip.compress(buf.getvalue(),mtime=0))
