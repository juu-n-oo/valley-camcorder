"""Hwayang near roots, one closed bark surface carried by the tree transform.

Compared with run193breakH/Breach-Trail-2-clear.png and field context in
the user's Hwayang set. Radial ridges, split buttresses and the flared
collar are inferred from exposed forest roots, e.g. the observation
https://www.naturing.net/o/767816 . No outside geometry or photos are used.
The previous HwayangSites-72 used 49 individually capped cylinders.

blender -b --factory-startup --threads 1 --python-exit-code 1 \
    -P blender/hwayang-root-spread.py [-- /path/to/HwayangRootSpread.valleymesh]
"""
import bpy, bmesh
from math import cos, sin, tau, exp
import numpy as np
from pathlib import Path
import gzip, struct, sys
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.threads_mode='FIXED'
bpy.context.scene.render.threads=1
dest=Path(__file__).resolve().parents[1]/'unity/Assets/Valley/Resources/HwayangRootSpread.valleymesh'
if '--' in sys.argv:dest=Path(sys.argv[sys.argv.index('--')+1]).resolve()

# Ten shared sections from a buried collar to the tapering humus line.
# Each line defines distance from trunk, trough and crest in metres.
profile=[(.047,.259,.281),(.094,.164,.255),(.161,.066,.216),
         (.224,.006,.184),(.301,-.042,.157),(.411,-.078,.13),
         (.514,-.111,.095),(.648,-.157,.066),(.793,-.195,.014),
         (1.012,-.284,-.151)]
# Asymmetric maxima and cross-section spacing. The trunk stays vertical.
bearing=[.027,.872,1.713,2.794,3.482,4.544,5.352]
length=[1,.83,1.03,.71,.88,1.02,.91]
ridge=[1,.89,1.08,.78,.93,.76,1.03]
spin=[.106,-.095,.143,.093,-.138,.054,-.203]
across=[-.5,-.335,-.194,-.082,0,.085,.206,.365]
n=len(across)*len(bearing)
points=[];pigment=[];faces=[]
for k,(radius,lo,hi) in enumerate(profile):
    t=k/(len(profile)-1)
    paths=[a+spin[h]*(t+.37*sin(t*5.1+h)) for h,a in enumerate(bearing)]
    for j,c in enumerate(paths):
        a=paths[j-1]-(tau if j==0 else 0)
        b=paths[(j+1)%len(paths)]+(tau if j==len(paths)-1 else 0)
        for lateral in across:
            theta=c+lateral*(c-a if lateral<0 else b-c)
            breadth=.083+.241*(1-t)**1.6
            radial=exp(-(lateral/breadth)**2)
            fork=0
            if j in (1,3,5):
                # Three smaller roots peel from their parent. They remain
                # on the same surface instead of intersecting a loose rod.
                centre=.35*max(0,t-.26)/.74
                fork=.85*exp(-((lateral-centre)/(.109+.06*(1-t)))**2)*min(1,t*1.94)
            relief=max(radial,fork)
            r=radius*(1+(length[j]-1)*t**1.4)
            r*=1-(1-relief)*.238*t**2
            r*=1+.018*sin(7.1*theta+t)+.009*cos(13*theta-3*t)
            y=lo+(hi-lo)*relief*(1+(ridge[j]-1)*t)
            y+=.0065*sin(8*theta+5*t)*sin(t*3.14)
            points.append((r*cos(theta),r*sin(theta),y))
            v=round(41+17*relief+4*cos(4*theta)+4.5*sin(theta+3*t))
            pigment.append((v,round(v*.764),round(v*.539)))
    if k>0:
        for i in range(n):
            a=(k-1)*n+i;b=(k-1)*n+(i+1)%n
            faces.append((a,a+n,b+n,b))
top=len(points)
points.extend([(0,0,.284),(0,0,-.294)])
pigment.extend([(53,41,29),(47,33,20)])
last=top-n
for k in range(n):
    following=(k+1)%n
    faces.append((top,k,following))
    faces.append((top+1,last+following,last+k))

data=bpy.data.meshes.new('Root flare and buttresses')
data.from_pydata(points,[],faces)
data.update()
obj=bpy.data.objects.new(data.name,data)
bpy.context.collection.objects.link(obj)
body=bmesh.new();body.from_mesh(data)
assert all(e.is_manifold and e.is_contiguous for e in body.edges)
assert all(v.is_manifold for v in body.verts)
assert all(f.calc_area()>1e-8 for f in body.faces)
assert body.calc_volume(signed=True)>0
volume=body.calc_volume(signed=True)
body.free()
for face in data.polygons:face.use_smooth=True
uv=data.uv_layers.new(name='Bark')
for corner in data.loops:
    x,y,z=data.vertices[corner.vertex_index].co
    uv.data[corner.index].uv=(x,y)
tint=data.color_attributes.new(name='Base',type='BYTE_COLOR',domain='POINT')
for i,rgb in enumerate(pigment):tint.data[i].color_srgb=(*[x/255 for x in rgb],1)
data.calc_loop_triangles()
coords=np.array(points,dtype='f')
normal=np.array([v.normal[:] for v in data.vertices],dtype='f')
tris=np.array([t.vertices[:] for t in data.loop_triangles],dtype=int)
assert len(tris)<=1120 and len(tris)==len(points)*2-4
assert np.isfinite(coords).all() and np.isfinite(normal).all()
assert np.linalg.norm(normal,axis=1).min()>.99
tri=coords[tris]
areas=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
assert (np.linalg.norm(areas,axis=1)>1e-8).all()
# No inverted fans or folded strips. The two end caps are below soil or trunk.
assert (areas[:-n*2,2]>0).all()
record=np.empty(len(points),dtype=[('p','<f4',3),('n','<i2',3),('uv','<f4',2),('rgb','u1',3)])
record['p']=coords[:,[0,2,1]]
record['n']=np.rint(32760*normal[:,[0,2,1]])
record['uv']=coords[:,:2]
record['rgb']=np.asarray(pigment,'u1')
with dest.open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',mtime=0,compresslevel=5) as stream:
    stream.write(struct.pack('<4s6i',b'VCM1',1,72,0,len(record),tris.size,2))
    stream.write(record.tobytes())
    stream.write(tris[:,[0,2,1]].astype('<u2').tobytes())
print('Hwayang root collar',dest,len(record),len(tris),'volume',round(volume,5),'bytes',dest.stat().st_size)
