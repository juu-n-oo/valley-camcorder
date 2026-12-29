"""Blender toy collection, PPT 96 and 97. Dimensions in metres."""
import os,struct,sys
from pathlib import Path
from math import sin, cos, tau, sqrt
sys.path.insert(0,str(Path(__file__).parent))
import heritage_mesh as hm
from heritage_mesh import begin,face,beam,box,finish,bundle,repo,gzip,bpy

def emit(idx,label,style):
    start=len(bundle)
    hm.vertices[:]=[tuple(p) for p in hm.vertices]
    finish(idx,label)
    import struct
    struct.pack_into('<i',bundle,start+4,style)

def bridge(a,b,c):
    for i in range(len(a)):
        face((a[i-1],a[i],b[i],b[i-1]),c)

def car(idx,paint):
    wheel_groups=[]
    rubber=(24,24,26)
    glass=(35,53,63)
    chrome=(164,166,164)
    bright=(201,202,182)
    # Rounded corners of a short-wheelbase touring wagon.
    layers=[(-9,14,-36,36,rubber),(-6,15,-37,37,chrome),(-2,15.3,-37,37,paint),
            (1,15.6,-37,37,paint),(4,15,-36,36,chrome),(5,14.8,-36,35,chrome),
            (5.2,14.3,-35,20,rubber),(14,13,-33,11,glass),(15,12,-32,10,chrome),(15.5,10,-31,9,chrome)]
    last=None
    for z,w,y0,y1,c in layers:
        row=[]
        for k in range(4):
            for j in range(5):
                a=(k+j/4)*tau/4
                row.append(((w-2.5)*(1 if k in (0,3) else -1)+2.5*cos(a),
                            (y1-2.5 if k<2 else y0+2.5)+2.5*sin(a),z))
        if last:bridge(last,row,c)
        else:face(row[::-1],rubber)
        last=row
    face(last,chrome)
    # The hood is painted metal, separate from the dark windshield.
    face([(-13.64,20.15,5.29),(13.64,20.15,5.29),(13.64,33,5.29),
          (12.5,34.84,5.29),(-12.5,34.84,5.29),(-13.64,33,5.29)],chrome)
    for rib in (-6,-3,0,3,6):
        beam((rib,-27,15.5),(rib,5,15.5),.19,bright,6)
    for s in (-1,1):
        beam((s*12.4,19.94,5.57),(s*12.4,33.67,5.48),.25,bright,6)
        beam((s*13.92,19.98,5.43),(s*12.58,11.08,14.1),.53,chrome,8)
        beam((s*10,19.41,6.03),(s*.7,19.14,6.28),.22,rubber,7)
        for y in (-25,-10,3):
            beam((s*10,y,15.52),(s*10,y,16),.62,rubber,8)
        for y in (-17.2,-2.1):
            beam((s*15.08,y,4.02),(s*15.54,y,.96),.14,rubber,5)
        box(s*15.57,0,-.43,.23,58,.41,bright)
        box(s*15.49,0,-1.08,.26,58,.33,paint)
        for y in (-23,23):
            begin_tread=len(hm.vertices)
            for j in range(28):
                a=j*tau/28
                beam((s*14.2,y+6.88*cos(a),-6.5+6.88*sin(a)),
                     (s*16.1,y+6.88*cos(a+.055),-6.5+6.88*sin(a+.055)),.12,(39,38,38),5)
            wheel_groups.append((begin_tread,len(hm.vertices),y))
    for s in (-1,1):
        for y in (-23,23):
            begin_hub=len(hm.vertices)
            beam((s*12,y,-6.5),(s*16.3,y,-6.5),6.9,rubber,28)
            beam((s*16.3,y,-6.5),(s*16.6,y,-6.5),4.42,chrome,24)
            beam((s*16.6,y,-6.5),(s*16.85,y,-6.5),1.57,glass,16)
            for j in range(6):
                a=tau*j/6
                u=y+2.93*sin(a)
                v=-6.5+2.93*cos(a)
                beam((s*16.6,u,v),(s*16.77,u,v),.68,rubber,8)
            wheel_groups.append((begin_hub,len(hm.vertices),y))
            for j in range(12):
                a,b=tau*j/24,tau*(j+1)/24
                beam((s*15.54,y+7.49*cos(a),-6.5+7.49*sin(a)),
                     (s*15.54,y+7.49*cos(b),-6.5+7.49*sin(b)),.58,chrome,6)
        for y in (-18,-3,12):
            beam((s*14.4,y,5),(s*13.08,y-(2 if y==12 else 0),14),.72,rubber,6)
        for y in (-14,1):
            box(s*15.46,y,1.73,.65,3.9,.67,chrome)
            box(s*15.39,y-3,-1.19,.51,.23,8,rubber)
        box(s*15.54,0,-5.5,1.82,28,1.19,chrome)
        box(s*10.95,36.81,1,6.35,.94,4.17,bright)
        box(s*13.44,36.81,1,1.44,1.13,4.07,(225,130,38))
        box(s*11.8,-36.91,.4,3.14,.98,6.22,(160,22,18))
        box(s*11.8,-37.48,1.11,3.14,.34,1.44,bright)
        beam((s*14,13,5),(s*17,13,7),.62,rubber,7)
        box(s*17,13,7,2.6,1.64,2.09,paint)
        beam((s*10,-29,16),(s*10,7,16),.46,iron,7)
    box(0,37,1,15,.86,4.56,rubber)
    for j in range(4):box(0,37.53,j-.49,14.52,.31,.32,chrome)
    for s in (-1,1):
        box(0,s*37,-5.41,28,2.29,2.02,iron)
        box(0,s*38.24,-4.1,6.8,.346,2.56,bright)
    hm.vertices[:]=[(x*.001,y*.001,(z-1.05)*.001) for x,y,z in hm.vertices]
    header=len(bundle)
    emit(idx,'Diecast wagon %d'%idx,15)
    # Each unindexed Blender face has private corners. Store an axle pivot
    # on the tread, tyre and hub only. The wheel-arch trim stays on the body.
    # UV0 otherwise equals object-space x,z, reconstructed by ValleySurface.
    assert len(wheel_groups)==8
    for lo,hi,y in wheel_groups:
        for k in range(lo,hi):
            at=header+20+29*k
            x,h,z=struct.unpack_from('<3f',bundle,at)
            assert .0118<abs(x)<.017 and (z+y*.001)**2+(h+.00755)**2<.0071**2
            struct.pack_into('<2f',bundle,at+18,-64.,y*.001)


def marble(idx):
    for k in range(4):
        col=inks[(idx+k)%len(inks)]
        prev=None
        for j in range(25):
            t=j/24
            a=k*tau/4+t*(1.80+.137*idx)+.13*sin(5*t+idx)
            z=(2*t-1)*.00718
            w=(.00523+.00043*sin(7*t+1.2*k+idx))*sqrt(max(.016,1-(t*2-1)**2))
            ring=[]
            for u,v in ((.08,-.055),(.82,-.093),(1,0),(.84,.112),(.08,.057)):
                ring.append((w*(u*cos(a)-v*sin(a)),w*(u*sin(a)+v*cos(a)),z))
            if prev:bridge(prev,ring,col)
            else:face(ring[::-1],col)
            prev=ring
        face(prev,col)
    emit(6+idx,'Twisted coloured glass %d'%idx,15)

iron=(81,88,91)
inks=[(26,140,153),(216,111,29),(67,163,83),(204,193,80),(27,73,164),(200,52,42)]
begin(13)
for i,c in enumerate([(24,70,67),(163,37,33),(43,68,119),(171,138,49),(101,117,118),(42,44,49)]):car(i,c)
for i in range(6):marble(i)
# Smooth shell with shared normals and a separate transparent material.
import struct
bpy.ops.mesh.primitive_uv_sphere_add(segments=40,ring_count=24,radius=.008)
obj=bpy.context.object
obj.name='16mm soda glass'
mesh=obj.data
mesh.calc_loop_triangles()
bundle.extend(struct.pack('<5i',12,53,len(mesh.vertices),3*len(mesh.loop_triangles),4))
for v in mesh.vertices:
    x,y,z=v.co
    a,b,c=(round(k*32767) for k in v.co.normalized())
    bundle.extend(struct.pack('<3f3h2f3B',x,z,-y,a,c,-b,0,0,155,181,174))
for tri in mesh.loop_triangles:bundle.extend(struct.pack('<3i',*tri.vertices))
out=repo/'unity/Assets/Valley/Resources/ValleyGear/Toys34.valleymesh'
if os.environ.get('TOY_WHEEL_REVIEW'):out=Path(os.environ['TOY_WHEEL_REVIEW'])
out.write_bytes(gzip.compress(bundle,mtime=0))
if '--' in sys.argv:bpy.ops.wm.save_as_mainfile(filepath=sys.argv[sys.argv.index('--')+1])
