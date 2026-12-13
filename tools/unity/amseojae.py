"""Run with Blender --background --factory-startup --python tools/unity/amseojae.py."""
from pathlib import Path
from math import tau, sin, cos
import gzip
import struct
import bpy
from mathutils import Vector as V

repo = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
wood, trim, dark = (102, 64, 43), (131, 90, 58), (71, 44, 32)
slate, ridge, lime = (50, 56, 62), (71, 78, 83), (171, 160, 135)
vertices, faces, colors = [], [], []
bundle = bytearray(struct.pack('<4si', b'VCM1', 4))


def face(points, color):
    faces.append(tuple(range(len(vertices), len(vertices) + len(points))))
    vertices.extend(points)
    colors.append(color)


def beam(a, b, radius, color, sides=8):
    a, b = V(a), V(b)
    axis = (b-a).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    ring = [(cos(i*tau/sides)*u + sin(i*tau/sides)*v)*radius for i in range(sides)]
    face([a+p for p in reversed(ring)], color)
    face([b+p for p in ring], color)
    for p, q in zip(ring, ring[1:] + ring[:1]):
        face([a+p, a+q, b+q, b+p], color)


def box(x, y, z, w, d, h, color):
    base = [(x+i*w/2, y+j*d/2) for i, j in ((-1,-1),(1,-1),(1,1),(-1,1))]
    face([(i,j,z+h/2) for i,j in base], color)
    face([(i,j,z-h/2) for i,j in reversed(base)], color)
    for p, q in zip(base, base[1:]+base[:1]):
        face([(*p,z-h/2),(*q,z-h/2),(*q,z+h/2),(*p,z+h/2)], color)


def finish(index, name):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    assert not mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for color in sorted(set(colors)):
        mat = bpy.data.materials.new(str(color))
        mat.diffuse_color = (*[(c/180)**2.2 for c in color],1)
        mesh.materials.append(mat)
    palette = {rgb: i for i, rgb in enumerate(sorted(set(colors)))}
    mesh.calc_loop_triangles()
    bundle.extend(struct.pack('<5i', index, 0, len(vertices), 3*len(mesh.loop_triangles), 4))
    for poly, rgb in zip(mesh.polygons, colors):
        poly.material_index = palette[rgb]
        a,b,c = (round(n*32767) for n in poly.normal)
        assert a or b or c
        for i in poly.vertices:
            x,y,z = mesh.vertices[i].co
            bundle.extend(struct.pack('<3f3h2f3B', x,z,-y,a,c,-b,x,y,*rgb))
    for tri in mesh.loop_triangles:
        bundle.extend(struct.pack('<3i', *tri.vertices))
    vertices.clear()
    faces.clear()
    colors.clear()


# Preserve the central stair, door swing and existing rooms. Floor level is z=0.
posts = [-5, -2.75, -.89, .89, 2.75]
for x in posts:
    for y in (-3, 2.22):
        box(x,y,-.94,.43,.44,1.83,(102,98,90))
        box(x,y,.07,.34,.34,.16,(133,127,113))
        beam((x,y,.14),(x,y,2.66),.104,wood,12)
for x, w in ((-2.96,4.42),(1.84,2.18)):
    box(x,-2.69,-.11,w,1.14,.19,dark)
box(-3.94,.16,-.11,2.46,4.58,.19,dark)
for x in (-5,-2.75):
    box(x,-.4,-.26,.18,5.65,.22,wood)
for y in (-1.9, .06, 2.08):
    box(-3.96,y,-.25,2.37,.19,.23,wood)
box(-5,-.39,.7,.105,5.22,.09,trim)
box(-5,-.39,.22,.09,5.22,.07,wood)
for i in range(24):
    box(-5,-.39+(i-11.5)*.215,.46,.044,.044,.48,wood)
box(-3.88,2.22,.7,2.24,.1,.1,trim)
for i in range(10):
    box(-4.89+i*.22,2.22,.33,.05,.05,.66,wood)
finish(0, 'Maru and columns')

for i in range(21):
    box(-3.95,-2.01+i*.217,-.008,2.39,.211,.016,(115+i*7%19,79+i*7%17,52))
for x, w in ((-2.96,4.42),(1.84,2.18)):
    for i in range(6):
        box(x,-3.16+i*.185,-.008,w,.18,.016,(125+i*7%16,86+i*7%16,56))
    box(x,-3.22,-.22,w,.14,.23,wood)
cx, cy = -1.125, -.39
for y in (-3,2.22):
    box(cx,y,2.61,8.27,.22,.21,wood)
    box(cx,y,2.76,8.48,.25,.095,trim)
    for x in posts:
        for i in range(3):
            box(x,y,2.34+i*.08,.28+i*.14,.3+i*.12,.074,trim if i==1 else dark)
    for a,b in zip(posts,posts[1:]):
        for j in range(1,4):
            box(a+(b-a)*j/4,y,2.83,.18,.35,.12,dark)
for x in posts:
    box(x,cy,2.84,.2,5.95,.18,wood)
for x in (-1.79,1.79):
    for z in (.69,2.15):
        box(x,-2.21,z,1.79,.1,.09,wood)
    for i in (-1,1):
        box(x+i*.65,-2.21,1.41,.075,.09,1.4,trim)
# Gabled upper roof and four flared lower pitches share a continuous break line.
def roof(x,y):
    t = max(abs(y),2+max(0,abs(x)-4.15)*1.62/.97 if abs(x)>4.150001 else 0)/3.62
    return V((cx+x,cy+y,2.94+1.92*(1-t)**1.65+.4*(abs(x)/5.12)**4*(.38+.62*t)))


def pitch(a,b,c,d,n):
    def point(i,j):
        u, v = i/n, j/6
        x,y = [(1-v)*(p+(q-p)*u)+v*(r+(s-r)*u) for p,q,r,s in zip(a,b,c,d)]
        return roof(x, y) if a[0]!=b[0] or j!=6 else V((cx+x,cy+y,roof(x,2).z))
    for i in range(n):
        for j in range(6):
            p,q,r,s = point(i,j),point(i+1,j),point(i+1,j+1),point(i,j+1)
            face([p,q,r,s],slate)
            face([v-V((0,0,.052)) for v in (s,r,q,p)],dark)
            beam(p,s,.042,ridge,6)
            if j==0 and abs(a[1])>3:
                for h, rad, col in ((.07,.081,dark),(.17,.052,trim)):
                    beam(p-V((0,0,h)),q-V((0,0,h)),rad,col)
            if i%2==0 and j<4:
                beam(p-V((0,0,.17)),s-V((0,0,.17)),.068,wood)
            if i==0:
                beam(p,s,.107,ridge)


for k in (-1,1):
    pitch((-5.12*k,-3.62*k),(5.12*k,-3.62*k),(-4.15*k,-2*k),(4.15*k,-2*k),54)
    pitch((5.12*k,-3.62*k),(5.12*k,3.62*k),(4.15*k,-2*k),(4.15*k,2*k),36)
    pitch((-4.15*k,-2*k),(4.15*k,-2*k),(-4.15*k,0),(4.15*k,0),54)
    for i in range(-10,10):
        p,q = roof(4.15*k,i*.2),roof(4.15*k,(i+1)*.2)
        wall = [p,q,V((q.x,q.y,3.28)),V((p.x,p.y,3.28))]
        face(wall if k<0 else wall[::-1],lime)
        beam(p,q,.097,dark)
    beam(roof(4.15*k,0),V((cx+4.15*k,cy,3.28)),.076,wood)
for i in range(-18,18):
    def crest(j):
        return roof(max(-4.15,min(4.15,j*4.15/18)),0)+V((0,0,.08+.16*(j/18)**8))
    beam(crest(i),crest(i+1),.148,ridge)
finish(1, 'Paljak roof and joinery')
# Exterior lattice screens slide clear of the fixed inner shutters.
box(0, 0, 1.065, .68, .025, 2.02, (160, 146, 116))
for x in (-.322, .322):
    box(x, 0, 1.065, .055, .061, 2.04, wood)
for z in (.082, .58, 1.04, 1.99, 2.06):
    box(0, 0, z, .69, .058, .048, wood)
for i in range(-3, 4):
    box(i*.082, 0, 1.31, .016, .041, 1.44, trim)
for i in range(10):
    box(0, 0, .655+i*.139, .61, .042, .015, trim)
box(0, 0, .332, .585, .04, .423, trim)
for side in (-1, 1):
    for i in range(12):
        def handle(j):
            return (.051*cos(tau*j/12), side*.051, 1.005+.058*sin(tau*j/12))
        beam(handle(i), handle(i+1), .007, (50, 43, 36))
    beam((0, 0, 1.06), (0, side*.055, 1.06), .017, dark)
finish(2, 'Lattice screen')
# Recessed storage bay with built-in papered panels beside the existing shelf.
for x in (1.03, 1.8, 2.57):
    box(x, 1.5, 1.31, .083, .1, 2.62, wood)
for z in (.08, 1.96, 2.56):
    box(1.8, 1.5, z, 1.6, .1, .097, wood)
for x in (1.415, 2.185):
    for z, h in ((1.02, 1.82), (2.26, .53)):
        box(x, 1.51, z, .74, .05, h, (152, 131, 98))
        for side in (-1, 1):
            box(x+side*.305, 1.472, z, .023, .028, h-.09, trim)
            box(x, 1.472, z+side*(h/2-.055), .626, .028, .025, trim)
    box(x, 1.46, .52, .68, .04, .065, wood)
    for i in range(6):
        box(x-.25+i*.1, 1.463, 2.26, .018, .04, .42, wood)
    beam((x,1.46,1), (x,1.4,1), .039, dark)
box(1.02, 1.78, 1.3, .08, .55, 2.6, trim)
for x in (-2.58, -.98, .92):
    box(x, 2.023, 1.32, .093, .077, 2.64, wood)
for z in (.12, 2.24):
    box(-.86, 2.012, z, 3.61, .083, .085, wood)
# Bound volumes, inkstone and brush rest on the existing low desk.
for i in range(4):
    box(-.88+.012*i, .68, .383+i*.043, .347, .23, .039, lime)
    box(-.88+.012*i, .68, .405+i*.043, .352, .234, .007, (57,76,71))
    box(-1.04+.012*i, .68, .389+i*.043, .02, .235, .044, dark)
box(.19, .66, .39, .161, .253, .055, (40,39,37))
beam((-.44,.59,.377),(-.11,.52,.377),.009,trim)
beam((-.11,.52,.377),(-.066,.511,.377),.011,dark)
finish(3, 'Study and storage')
out = repo/'unity/Assets/Valley/Resources/Amseojae.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
