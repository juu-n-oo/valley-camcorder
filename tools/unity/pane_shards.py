"""Export the six building-window chips used by ValleyMapInteractions.

The asymmetric radial split follows the float-glass photograph on slide 14
of Y. Bao, Mechanical properties and Robustness evaluation of glass
materials in building (Lehigh University archive). The profiles are original.
Run Blender with --background --factory-startup --python tools/unity/pane_shards.py
or add -- path/to/PaneShards.valleymesh to stage the export.
"""
from pathlib import Path
import gzip
import math
import struct
import sys

import bpy
import bmesh

dest = Path(__file__).resolve().parents[2] / 'unity/Assets/Valley/Resources/FieldCourse/PaneShards.valleymesh'
if '--' in sys.argv:
    dest = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.threads_mode = 'FIXED'
bpy.context.scene.render.threads = 1

# One metre is the particle system's unit length. These outlines produce
# both long radial splinters and the shorter side pieces between fractures.
edges = (
    ((-.49,-.09),(-.18,-.13),(.25,-.08),(.43,-.035),(.54,.018),(.05,.08),
     (-.11,.115),(-.16,.09),(-.24,.117),(-.39,.18),(-.44,.06)),
    ((-.41,-.16),(-.32,-.23),(-.18,-.26),(.16,-.17),(.37,-.13),(.29,.12),
     (.14,.17),(.10,.145),(-.11,.235),(-.30,.245),(-.34,.06)),
    ((-.26,-.31),(-.10,-.39),(.08,-.22),(.19,-.16),(.22,.12),(.15,.19),
     (.155,.227),(.03,.28),(-.15,.30),(-.26,.085),(-.21,.013)),
    ((-.55,.18),(-.32,-.07),(-.05,-.24),(.18,-.22),(.33,-.16),(.46,-.145),
     (.33,-.02),(.30,.125),(.06,.20),(-.19,.128),(-.245,.135)),
    ((-.38,-.14),(-.30,-.155),(-.23,-.125),(.06,-.13),(.31,-.07),(.45,.09),
     (.27,.105),(.20,.088),(.11,.145),(-.17,.12),(-.33,.033)),
    ((-.44,-.09),(-.34,-.185),(-.25,-.146),(-.23,-.17),(.16,-.265),(.27,-.11),
     (.40,.017),(.33,.135),(.205,.206),(-.014,.247),(-.135,.27),(-.34,.105)),
)

def build(index, profile):
    points, faces, shades = [], [], []
    n = len(profile)
    assert all(profile[i-1][0]*p[1] > profile[i-1][1]*p[0] for i, p in enumerate(profile))
    # Flat faces are offset at the fracture. The thickness of the two
    # chipped lips and the flat milky band between them varies along it.
    half = (.023, .029, .026, .025, .021, .030)[index]
    for layer in range(4):
        for i,(x,y) in enumerate(profile):
            k = math.sin((i+1)*17.23 + index*3.2)
            v = math.cos(i*13.17 - index*2.1)
            scale = (.938 + .033*k, 1, .988 + .011*v, .963 + .030*v)[layer]
            z = half * (-1, -.61 + k*.24, .34 + .26*v, 1)[layer]
            points.append((x*scale, y*scale, z))
    for layer in range(3):
        for i in range(n):
            j = (i+1) % n
            faces.append((n*layer+i,n*layer+j,n*(layer+1)+j,n*(layer+1)+i))
            if layer == 1:
                shades.append(((69,132,128),(120,169,166),(94,151,148))[(i+index)%3])
            else:
                shades.append(((205,226,226),(151,197,200),(236,245,244))[(i+index+layer)%3])
    faces.extend((tuple(reversed(range(n))), tuple(range(3*n,4*n))))
    shades.extend(((171,198,201),(190,216,223)))
    mesh = bpy.data.meshes.new('Window chip %d' % (index+1))
    mesh.from_pydata(points, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = ((index % 3)*1.18, (index // 3)*1.02, 0)
    shell = bmesh.new()
    shell.from_mesh(mesh)
    assert all(e.is_manifold and e.is_contiguous for e in shell.edges)
    assert all(v.is_manifold for v in shell.verts)
    assert min(f.calc_area() for f in shell.faces) > 1e-7
    assert shell.calc_volume(signed=True) > 1e-5
    shell.free()
    uv = mesh.uv_layers.new(name='Reflection')
    color = mesh.color_attributes.new(name='Pane', type='BYTE_COLOR', domain='CORNER')
    for face in mesh.polygons:
        for i in face.loop_indices:
            x,y,z = points[mesh.loops[i].vertex_index]
            uv.data[i].uv = (.5+x, .5+y)
            color.data[i].color_srgb = (*[c/255 for c in shades[face.index]], 1)
    mesh.calc_loop_triangles()
    assert len(mesh.loop_triangles)==8*n-4
    stream = bytearray()
    for loop in mesh.loops:
        x,y,z = points[loop.vertex_index]
        nx,ny,nz = loop.normal
        assert loop.normal.length > .999
        col = tuple(round(c*255) for c in color.data[loop.index].color_srgb[:3])
        stream.extend(struct.pack('<3f3h2f3B', x,z,y, round(nx*32760),round(nz*32760),
                                  round(ny*32760), *uv.data[loop.index].uv, *col))
    for t in mesh.loop_triangles:
        a,b,c = t.loops
        assert t.area > 1e-7
        stream.extend(struct.pack('<3H', a,c,b))
    assert len(stream)==29*len(mesh.loops)+6*len(mesh.loop_triangles)
    print('PANE', index, len(mesh.loops), len(mesh.loop_triangles), 'closed')
    return struct.pack('<5i', index, 6, len(mesh.loops), len(mesh.loop_triangles)*3, 2) + stream

export = [build(i, profile) for i,profile in enumerate(edges)]
with dest.open('wb') as f, gzip.GzipFile(filename='',fileobj=f,mode='wb',mtime=0,compresslevel=5) as stream:
    stream.write(struct.pack('<4si', b'VCM1', len(export)))
    for chunk in export:
        stream.write(chunk)
print(dest, dest.stat().st_size, 'bytes')
