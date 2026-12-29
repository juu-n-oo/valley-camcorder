"""H5 Blender postpass after build_tripo_fleet.py and bake_fleet_fairings.py.
Run Blender -b -P h5_door.py -- <untrimmed Fleet directory> <output directory>.
Use an independent output directory so the original donor bakes remain intact.
"""
import io
import struct
import sys
from pathlib import Path

import bmesh
import numpy as np

src, dst = map(Path, sys.argv[-2:])
assert src.resolve() != dst.resolve()
dst.mkdir(parents=True, exist_ok=True)
shell = (src/'H5.bytes').read_bytes()
raw = io.BytesIO(shell)
raw.seek(struct.unpack('<i', raw.read(4))[0]+44)
header = shell[:raw.tell()]

def read_piece():
    n, count = struct.unpack('<ii', raw.read(8))
    data = np.frombuffer(raw.read(n*20), '<f4').reshape(-1, 5)
    faces = np.frombuffer(raw.read(count*4), '<i4').reshape(-1, 3)
    return data, faces

body, bf = read_piece()
door, df = read_piece()
other = raw.read()
data = np.vstack((body, door))
tri = np.vstack((bf, df+len(body)))

# Map the existing H5 finish patches onto the split faces. Other vehicle
# records, wheel geometry, lights and the embedded JPEG remain byte-identical.
fair = (src/'Fairings.bytes').read_bytes()
reader = io.BytesIO(fair)
for i in range(9):
    start = reader.tell()
    n, count, moves, patches = struct.unpack('<4i', reader.read(16))
    motion = reader.read(moves*16)
    paint = reader.read(patches*8)
assert (n,count)==(len(body),bf.size)
assert door[:,1].min()<.79, 'Use the original untrimmed H5 donor bake'

# The original centroid mask picked up part of the octagonal window, the
# bottom sill and the tops of two wheel arches. Cut across triangles instead.
planes = [(2,-1.307,1),(2,-.475,-1),(1,.974,1),(1,1.922,-1),(0,-.55,-1)]
points = data[tri,:3]
near = np.ones(len(tri),bool)
for axis,cut,sign in planes:
    near &= ((points[:,:,axis]-cut)*sign>=0).any(1)
bm = bmesh.new()
uv = bm.loops.layers.uv.new()
source = bm.faces.layers.int.new('source')
verts = {}
for i in np.flatnonzero(near):
    corners = []
    for j in tri[i]:
        if j not in verts:
            verts[j] = bm.verts.new(data[j,:3])
        corners.append(verts[j])
    try:
        face = bm.faces.new(corners)
    except ValueError:
        # Coincident triangles in the scan can have distinct UV charts.
        face = bm.faces.new([bm.verts.new(v.co) for v in corners])
    face[source] = int(i)
    for loop,j in zip(face.loops,tri[i]):
        loop[uv].uv = data[j,3:]
for axis,cut,sign in planes:
    normal = np.eye(3)[axis]
    bmesh.ops.bisect_plane(bm, geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                           dist=1e-7,plane_co=normal*cut,plane_no=normal)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts)>3])
out = io.BytesIO()
out.write(header)
ids = np.flatnonzero(~near)
extra = np.asarray([[(*l.vert.co,*l[uv].uv) for l in f.loops] for f in bm.faces],dtype='<f4')
indices = np.array([f[source] for f in bm.faces])
bm.free()
center = extra[:,:,:3].mean(1)
moving = np.ones(len(center),bool)
for axis,cut,sign in planes:
    moving &= (center[:,axis]-cut)*sign>0
fixed = np.concatenate((data[tri[ids]],extra[~moving]))
origins = np.concatenate((ids,indices[~moving]))
def write_piece(faces):
    v,rev = np.unique(faces.reshape(-1,5),axis=0,return_inverse=True)
    assert np.isfinite(v).all()
    out.write(struct.pack('<ii',len(v),rev.size))
    out.write(v.astype('<f4').tobytes())
    out.write(rev.astype('<i4').tobytes())
    return v
base = write_piece(fixed)
panel = write_piece(extra[moving])
out.write(other)
def area(a):
    return np.linalg.norm(np.cross(a[:,1,:3]-a[:,0,:3],a[:,2,:3]-a[:,0,:3]),axis=1).sum()*.5
assert np.isclose(area(points),area(fixed)+area(extra[moving]),rtol=1e-5)
for axis,cut,sign in planes:
    assert ((panel[:,axis]-cut)*sign>=-1e-5).all()
print('H5 door',len(panel),panel[:,:3].min(0),panel[:,:3].max(0),flush=True)

# Keep the enamel pass but suppress geometry relaxation at the cut and
# around wheel arches. There the neighbouring vertices follow a moving part.
lookup = {tuple(row):i for i,row in enumerate(base)}
mapped = [lookup.get(tuple(row)) for row in body]
deltas = []
for i,x,y,z in struct.iter_unpack('<i3f',motion):
    j = mapped[i]
    if j is None: continue
    a,b,c = body[i,:3]
    if (a<-.5 and -1.41<c<-.37 and b>.855) or b<.86: continue
    deltas.append((j,x,y,z))
samples = {i//3:mapped[j] for i,j in struct.iter_unpack('<ii',paint)}
patch = [(i*3,samples[o]) for i,o in enumerate(origins) if samples.get(o) is not None]
finish = io.BytesIO()
finish.write(fair[:start])
finish.write(struct.pack('<4i',len(base),len(fixed)*3,len(deltas),len(patch)))
for item in deltas: finish.write(struct.pack('<i3f',*item))
for item in patch: finish.write(struct.pack('<ii',*item))
finish.write(fair[reader.tell():])
(dst/'H5.bytes').write_bytes(out.getvalue())
(dst/'Fairings.bytes').write_bytes(finish.getvalue())
print('H5 finish',len(deltas),len(patch),flush=True)
