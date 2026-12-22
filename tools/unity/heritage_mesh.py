"""Blender geometry and VCM1 writer for Hwayang buildings."""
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
bundle = bytearray()


def begin(count):
    bundle[:] = struct.pack('<4si', b'VCM1', count)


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


def finish(index, name, soften=0, indexed=False):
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
    header=len(bundle)
    shared={} if indexed else None
    remap=[0]*len(vertices) if indexed else None
    bundle.extend(struct.pack('<5i', index, 0, len(vertices), 3*len(mesh.loop_triangles), 4))
    # VCM duplicates corners for colour seams. Join their shading normals
    # by position, retaining hard caps and deep folds.
    if soften:
        normals={}
        keys=[tuple(v.co) for v in mesh.vertices]
        for poly in mesh.polygons:
            for i in poly.vertices:
                normals.setdefault(keys[i],[]).append(poly.normal.copy())
    for poly, rgb in zip(mesh.polygons, colors):
        poly.material_index = palette[rgb]
        a,b,c = (round(n*32767) for n in poly.normal)
        assert a or b or c
        for i in poly.vertices:
            if soften:
                normal=poly.normal
                avg=sum((v for v in normals[keys[i]] if normal.dot(v)>.31),V((0,0,0)))
                a,b,c=(round(v*32767) for v in normal.lerp(avg.normalized(),soften).normalized())
            x,y,z = mesh.vertices[i].co
            record=struct.pack('<3f3h2f3B', x,z,-y,a,c,-b,x,y,*rgb)
            if indexed:
                # Weld only identical packed attributes. Keep sharp edges and colour seams.
                if record in shared:
                    remap[i]=shared[record]
                    continue
                remap[i]=shared[record]=len(shared)
            bundle.extend(record)
    if indexed:
        struct.pack_into('<i',bundle,header+8,len(shared))
    for tri in mesh.loop_triangles:
        corners=[remap[i] for i in tri.vertices] if indexed else tri.vertices
        bundle.extend(struct.pack('<3i', *corners))
    vertices.clear()
    faces.clear()
    colors.clear()


def tablet(text,y,z,w,h):
    dark,bronze=(62,39,29),(99,58,25)
    font=bpy.data.fonts.load('C:/Windows/Fonts/batang.ttc')
    box(0,y,z,w,.105,h,dark)
    box(0,y-.058,z,w-.06,.025,h-.058,(32,36,31))
    for side in (-1,1):
        box(0,y-.08,z+side*(h/2-.032),w-.045,.036,.019,bronze)
    for i,char in enumerate(text):
        curve=bpy.data.curves.new('Character','FONT')
        curve.body=char
        curve.font=font
        curve.resolution_u=4
        obj=bpy.data.objects.new('Calligraphy',curve)
        bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.update()
        mesh=obj.to_mesh()
        mesh.calc_loop_triangles()
        points=[v.co.copy() for v in mesh.vertices]
        assert len(points)>12,char
        mid=[(min(p[k] for p in points)+max(p[k] for p in points))*.5 for k in (0,1)]
        size=h*.708/(max(p.y for p in points)-min(p.y for p in points))
        for tri in mesh.loop_triangles:
            if tri.normal.z<.5:continue
            pts=[((1-i)*w*.298+(points[v].x-mid[0])*size,y-.082,z+(points[v].y-mid[1])*size) for v in tri.vertices]
            if (V(pts[1])-V(pts[0])).cross(V(pts[2])-V(pts[0])).length>1e-9:face(pts,(178,165,123))
        obj.to_mesh_clear()
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.curves.remove(curve)
