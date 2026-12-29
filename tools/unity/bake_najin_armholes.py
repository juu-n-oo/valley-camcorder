"""Blender armhole correction for Najin's sleeveless shirt.
blender -b -t 2 --factory-startup --python-exit-code 1 -P tools/unity/bake_najin_armholes.py -- REPO OUTPUT
Retain source vertex order, rig and UVs. Export a sparse offset table only.
"""
import sys
from pathlib import Path
import gzip
import struct

import bmesh
import bpy
import numpy as np

repo, output = map(Path, sys.argv[sys.argv.index('--') + 1:])
assets = repo / 'unity/Assets/Valley/Resources/NajinPlayer'
data = gzip.decompress((assets / 'Meshes.valleymesh').read_bytes())
assert data[:4] == b'VCM1'
offset = 8
for _ in range(struct.unpack_from('<i', data, 4)[0]):
    mesh_id, material, size, elements, width = struct.unpack_from('<5i', data, offset)
    offset += 20
    if mesh_id == 7:
        source = np.ndarray((size, 3), '<f4', data, offset, (29, 4)) * [1, 1, -1]
        triangles = np.frombuffer(data, '<u' + str(width), elements, offset+size*29).reshape(-1, 3)
        break
    offset += size*29 + elements*width
else:
    raise ValueError('Missing shirt')

# Compose the existing bind-time adjustments, before Unity's lower hem drape.
data = (assets/'Look21.bytes').read_bytes()
offset = 4
while offset < len(data):
    part, size, changed = struct.unpack_from('<3i',data,offset)
    offset += 12
    stride = 44 if part == 14 else 20
    if part == 7:
        rows = np.ndarray((changed,), '<i4', data, offset, (stride,))
        source[rows] = np.ndarray((changed,3), '<f4', data, offset+4, (stride,4))
    offset += changed * stride
data = (assets/'Armhole.bytes').read_bytes()
offset = 0
while offset < len(data):
    part,size = struct.unpack_from('<2i',data,offset)
    offset += 8
    if part == 7:
        source += np.frombuffer(data, '<f4', size*3, offset).reshape(-1,3)
    offset += size*12

# UV splits are coincident. Keep the fabric and lining as separate layers.
points, order = np.unique(np.round(source,6), axis=0, return_inverse=True)
order = order.reshape(-1)
pairs = np.concatenate([triangles[:,[a,b]] for a,b in [(0,1),(1,2),(2,0)]])
edges, counts = np.unique(np.sort(order[pairs],axis=1),axis=0,return_counts=True)
boundary = edges[counts==1]
assert len(boundary)==272 and np.max(counts)==2

# Work in Blender's Z-up basis. Smooth only along each cut edge. Preserve
# transverse thickness so that the facing cannot pop through its lining.
seams = bmesh.new()
vertices = {}
for a,b in boundary:
    for index in (a,b):
        if index not in vertices:
            x,y,z = points[index]
            vertices[index] = seams.verts.new((x,-z,y))
    seams.edges.new((vertices[a],vertices[b]))
assert all(len(v.link_edges)==2 for v in vertices.values())
bmesh.ops.smooth_vert(seams,verts=list(vertices.values()),factor=.475,
                      use_axis_x=False,use_axis_y=True,use_axis_z=True)
deltas = np.zeros_like(points)
for k,v in vertices.items():
    x,y,z = points[k]
    u = np.clip((y-1.205)/.035,0.,1.)
    deltas[k] = (np.array([x,v.co.z,-v.co.y])-points[k]) * u*u*(3-2*u)
seams.free()

changes = deltas[order]
keep = np.where(np.linalg.norm(changes,axis=1)>1e-6)[0]
changes[np.linalg.norm(changes,axis=1)<=1e-6] = 0
def normals(coords):
    a,b,c = coords[triangles].transpose(1,0,2)
    return np.cross(b-a,c-a)
before = normals(source)
after = normals(source+changes)
flip = np.sum((before*after).sum(1)<0)
print('Armhole vertices',len(keep),'worst mm',np.linalg.norm(changes,axis=1).max()*1000,'flips',flip)
assert len(keep)>0 and flip==0 and np.linalg.norm(changes,axis=1).max()<.008
mesh = bpy.data.meshes.new('Sleeveless shirt, eased facing')
mesh.from_pydata((source+changes)[:,[0,2,1]]*[1,-1,1],[],triangles[:,[0,2,1]].tolist())
mesh.update()
assert len(mesh.polygons)==len(triangles)
bpy.context.collection.objects.link(bpy.data.objects.new(mesh.name,mesh))
with output.open('wb') as fp:
    fp.write(struct.pack('<ii',len(source),len(keep)))
    for row in keep:
        fp.write(struct.pack('<iff',row,changes[row,1],changes[row,2]))
