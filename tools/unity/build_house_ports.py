"""Build the toy house weapon inserts. Run with Blender's bpy module or blender -b -P."""
import bpy, bmesh, struct, math
from mathutils import Vector
from pathlib import Path
from math import cos, sin, pi

out = Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Fleet/PortSet.bytes'
pieces={}
def raw(mat,v,f,smooth=True):
    mesh=bpy.data.meshes.new(str(section))
    mesh.from_pydata(v,[],f)
    mesh.update()
    if not smooth:
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.bevel(bm,geom=list(bm.edges),offset=.005,segments=3,affect='EDGES',clamp_overlap=True)
        bm.to_mesh(mesh)
        bm.free()
    mesh.calc_loop_triangles()
    vertices,faces=pieces.setdefault((section,mat),([],[]))
    base=len(vertices)
    for p in mesh.vertices:
        vertices.append((*p.co,*p.normal))
    # Unity takes clockwise triangles. Keep the local coordinates fixed.
    for t in mesh.loop_triangles:
        faces.extend(base+i for i in reversed(t.vertices))
    bpy.data.meshes.remove(mesh)

def lathe(mat,profile,x=0,y=0,n=40):
    v=[(x+r*cos(2*pi*i/n),y+r*sin(2*pi*i/n),z) for z,r in profile for i in range(n)]
    f=[]
    for j in range(len(profile)-1):
        for i in range(n):
            a=j*n+i;b=j*n+(i+1)%n
            f.append((a,b,b+n,a+n))
    raw(mat,v,f)

def band(mat,z,length,r,x=0,y=0,n=36):
    w=min(.004,length*.24,r*.21)
    end=z+length
    lathe(mat,[(z,.0001),(z,r-w),(z+w,r),(end-w,r),(end,r-w),(end,.0001)],x,y,n)
def pad(mat,x,y,z,w,h,d):
    v=[(x+i*w/2,y+j*h/2,z+k*d/2) for k in (-1,1) for j in (-1,1) for i in (-1,1)]
    raw(mat,v,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)],False)
def tube(mat,controls,r):
    pts=[Vector(q) for q in controls]
    v=[];f=[]
    for j in range(25):
        t=j/24;u=1-t
        p=pts[0]*u**3+pts[1]*(3*u*u*t)+pts[2]*(3*t*t*u)+pts[3]*t**3
        d=((pts[1]-pts[0])*u*u+(pts[2]-pts[1])*2*u*t+(pts[3]-pts[2])*t*t).normalized()
        a=d.cross(Vector((0,1,0))).normalized()
        b=d.cross(a)
        for i in range(12):
            v.append(p+r*(a*cos(i*pi/6)+b*sin(i*pi/6)))
            if j:
                l=(j-1)*12+i;m=(j-1)*12+(i+1)%12
                f.append((l,m,m+12,l+12))
    raw(mat,v,f)
def bore(z,r,t):
    lathe(1,[(z-.038,r*.93),(z-.033,r),(z-.006,r),(z,r-.005),(z,r-t+.002),(z-.004,r-t)])
    lathe(0,[(z-.004,r-t),(z-.012,r-t-.002),(z-.114,r-t-.004),(z-.115,.0001)])
def latch(x,y):
    band(1,-.11,.015,.015,x,y,8)
    band(0,-.095,.002,.009,x,y,6)

# Common frame, bolted sill and return lines. Origin is the windshield sill.
section=0
pad(2,.207,.025,-.14,1.012,.054,.21)
pad(0,.207,.052,-.146,.98,.016,.169)
for x,h in [(-.141,.162),(.057,.167),(.42,.211)]:
    pad(2,x,h/2,-.138,.086,h,.092)
    pad(3,x,h*.55,-.081,.064,h*.32,.024)
    for s in (-1,1):
        latch(x+s*.026,.039)
    band(0,-.255,.166,.068,x,h)
    for i in range(4):
        band(2,-.226+i*.031,.018,.076,x,h)
tube(4,[(-.141,.162,-.217),(-.16,.19,-.42),(.495,-.12,-.6),(.56,.2,-.51)],.021)
tube(0,[(.057,.167,-.194),(.052,.045,-.363),(.18,.011,-.522),(.16,-.135,-.61)],.025)
tube(3,[(.42,.211,-.2),(.43,.061,-.45),(.609,.046,-.38),(.639,-.19,-.39)],.016)

section=1 # recessed billiard launcher
band(2,-.309,.399,.102)
band(1,-.062,.027,.111)
lathe(2,[(.07,.103),(.09,.098),(.328,.098),(.332,.106)])
for i in range(3):band(3 if i==0 else 0,.096+i*.014,.008,.1)
bore(.365,.114,.027)

section=2 # flared shroud with a rolled edge and genuine recessed throat
band(2,-.294,.39,.075)
for i in range(4):band(3 if i==0 else 1,.008+i*.023,.017,.088)
lathe(1,[(.087,.078),(.107,.084),(.17,.091),(.249,.115),(.313,.14),(.329,.145),(.338,.145),(.343,.139),(.343,.128),(.338,.123)])
lathe(0,[(.338,.123),(.32,.118),(.211,.078),(.111,.05),(.109,.0001)])
for i in range(10):
    a=i*pi/5
    tube(0,[(cos(a)*r,sin(a)*r,z) for z,r in [(.114,.085),(.143,.086),(.178,.09),(.227,.107)]],.006)
band(2,.122,.035,.039)
bore(.19,.04,.011)

section=3 # two trays, hollow cells left behind when the projectiles leave
for y in (-.077,.077):
    pad(2,0,y-.069,-.154,.565,.016,.407)
    for x in (-.204,-.068,.068,.204):
        lathe(2,[(-.369,.062),(.045,.062),(.052,.056),(.05,.052),(-.326,.052),(-.326,.0001)],x,y,26)
        lathe(1,[(.034,.062),(.037,.065),(.05,.065),(.054,.059),(.052,.053)],x,y,26)
for x in (-.279,.279):
    pad(2,x,0,-.178,.014,.31,.383)
    for y in (-.125,0,.125):latch(x,y)
section=4
band(5,-.322,.442,.051)
band(6,.045,.068,.052)
lathe(2,[(.113,.051),(.141,.05),(.181,.041),(.217,.027),(.237,.014),(.243,.001)])
section=5
band(2,-.31,.363,.05)
band(0,.047,.156,.033)
for i in range(6):
    band(2,.051+.023*i,.014,.041)
band(3,.19,.025,.045)
bore(.243,.045,.013)
section=6
band(0,-.19,.234,.044)
band(4,-.052,.113,.051)
band(2,.05,.024,.055)
lathe(4,[(.068,.048),(.086,.049),(.143,.071),(.157,.071),(.16,.064),(.158,.058)])
lathe(0,[(.158,.058),(.09,.036),(.076,.001)])

# Rounded replacement skins fitted over the apertures left by the FBX weapons.
# Take a median enamel swatch from each donor, excluding dark fittings and chrome.
import statistics, io
from PIL import Image
for number in range(1,6):
    for track in (0,1):
        section=10+2*(number-1)+track
        path=out.with_name('H'+str(number)+('T' if track else '')+'.bytes')
        with path.open('rb') as file:
            img=Image.open(io.BytesIO(file.read(struct.unpack('<i',file.read(4))[0]))).convert('RGB')
            w,h=img.size
            _,_,_,_,lip,height,*_=struct.unpack('<10f',file.read(40))
            n,_=struct.unpack('<ii',file.read(8))
            points=list(struct.iter_unpack('<5f',file.read(20*n)))
        colors=[img.getpixel((int(u*w)%w,int((1-v)*h)%h)) for x,y,z,u,v in points
                if abs(x)<.7 and z>.65 and height-.145<y<height+.05]
        rgb=[int(statistics.median(channel)) for channel in zip(*(c for c in colors if max(c)-min(c)>42))]
        paint=(rgb[0]<<16)+(rgb[1]<<8)+rgb[2]
        end=(1.26,1.73,1.14,1.56,1.54)[number-1]
        width=(.80,.83,.59,.51,.83)[number-1]
        crown=(.018,.015,.026,.016,.019)[number-1]
        verts=[];faces=[]
        for row in range(41):
            t=row/40
            for col in range(65):
                a=col/32-1
                edge=max(0,(abs(a)-.84)/.16)
                nose=max(0,(t-.80)/.2)
                fall=(.052,.018,.088+.027*track,.009,.017)[number-1]
                y=height+.022+crown*(1-a*a)-fall*t*t-.12*edge**2-.12*nose**2
                z=lip-.089+(end-lip+.089)*t-.055*a*a*t
                verts.append((a*width*(1-.042*t*t),y,z))
                j=len(verts)-1
                if row and col:faces.append((j-66,j-1,j,j-65))
        raw(paint,verts,faces)

with out.open('wb') as stream:
    stream.write(struct.pack('<i',len(pieces)))
    for (group,paint),(v,f) in pieces.items():
        stream.write(struct.pack('<4i',group,paint,len(v),len(f)))
        for p in v:stream.write(struct.pack('<6f',*p))
        stream.write(struct.pack('<%di'%len(f),*f))
print('Port set',len(pieces),sum(len(f)//3 for v,f in pieces.values()),'triangles')
