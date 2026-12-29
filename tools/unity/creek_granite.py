"""Blender authoring pass for secondary granite cover on the two gravel bars.

Run after riffles.py: blender -b -t 2 -P creek_granite.py -- <pbr input folder>
Read the 3 riffle solids as immutable control cages. Do not reseed or redistribute
the game placements. The pebbles use the light cages directly at distance.
"""
from pathlib import Path
from math import sin, exp, cos
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree
import sys, gzip, io, struct, shutil

import bmesh
import bpy
import numpy as np

bpy.ops.wm.read_factory_settings(use_empty=True)
root = Path(__file__).resolve().parents[2] / 'unity/Assets/Valley/Resources'
dest = root / 'ValleyMap'
write = struct.pack
out = bytearray(write('<4si', b'VCM1', 3))
noise.seed_set(673)


def masters():
    with io.BytesIO(gzip.decompress((dest/'Riffles.valleymesh').read_bytes())) as f:
        sig, count = struct.unpack('<4si', f.read(8))
        assert sig == b'VCM1' and count == 10
        for _ in range(count):
            key, _, n, m, stride = struct.unpack('<5i', f.read(20))
            xyz = list(struct.iter_unpack('<3f17x', f.read(n * 29)))
            fmt = 'H' if stride == 2 else 'I'
            faces = list(struct.iter_unpack('<3' + fmt, f.read(m * stride)))
            if key >= 7:
                yield key - 7, [(x,-y,z) for x,z,y in xyz], faces


def carve(idx, coords, faces):
    mesh = bpy.data.meshes.new('Gneiss %d' % idx)
    mesh.from_pydata(coords, [], faces)
    solid = bpy.data.objects.new(mesh.name, mesh)
    bpy.context.collection.objects.link(solid)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.00001)
    bm.normal_update()
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    initial = BVHTree.FromBMesh(bm)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=2, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.normal_update()
    # A shallow weathering radius preserves the broad river-polished beds
    # and the projecting corners of the authored cover. Smooth across the
    # original polygon boundaries without imposing a spherical profile.
    for amount in (.28, .22, .11):
        bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=amount,
                              use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    offset = Vector((.824 + idx*5.3, 7.21, -2.1))
    for v in bm.verts:
        p = v.co
        x,y,z = p
        bedding = z + (.14,-.055,.08)[idx] * x + .067*y + .014*sin(7*x + 4*y)
        shear = (idx-1)*.036 + .09
        crack = exp(-620 * (bedding-shear)**2)
        coarse = noise.noise(p*3.1 + offset, noise_basis='PERLIN_NEW')
        short = noise.noise(Vector((x*5, y*6, bedding*15))-offset, noise_basis='PERLIN_NEW')
        cut = .047*coarse + .015*short - .034*crack
        proposed = p + cut*v.normal
        on, _, _, dep = initial.find_nearest(proposed)
        v.co = proposed if dep <= .05 else on + (proposed-on).normalized()*.05
    bm.normal_update()
    assert min(t.calc_area() for t in bm.faces) > 1e-7
    # Check both local orientation and nonadjacent triangle crossings.
    tree = BVHTree.FromBMesh(bm)
    bm.faces.ensure_lookup_table()
    for a,b in tree.overlap(tree):
        if a >= b:
            continue
        assert set(bm.faces[a].verts).intersection(bm.faces[b].verts), (a,b)
    bm.to_mesh(mesh)
    bm.free()
    assert not mesh.validate()
    mesh.update()
    assert len(mesh.vertices) < 630
    out.extend(write('<5i', idx, 0, len(mesh.vertices), 3*len(mesh.polygons), 2))
    for v in mesh.vertices:
        x,y,z = v.co
        a,b,c = [int(round(t*32767)) for t in v.normal]
        # Vertex pigment carries local occlusion at the silt line only.
        damp = .54 + .46*min(1,max(0,(z+.105)*3.9))
        rgb = [(102,98,92), (98,97,95), (107,101,94)][idx]
        out.extend(write('<3f3h2f3B',x,z,-y,a,c,-b,x,y,*(round(k*damp) for k in rgb)))
    for face in mesh.polygons:
        assert len(face.vertices) == 3
        out.extend(write('<3H', *face.vertices))
    print('PROFILE', idx, len(mesh.vertices),len(mesh.polygons),
          max(initial.find_nearest(v.co)[3] for v in mesh.vertices))


def pack_material(source, key, label):
    # CC0, Poly Haven. Tileable maps, +Y tangent normals. The input is
    # data, no display/view transform. XY normal, AO and roughness in BC7.
    folder = root / 'ValleyYunmi'
    color = source / (key+'_diff_2k.jpg')
    shutil.copyfile(color, folder/(label+'_color.jpg'))
    side = 1024
    data = np.empty((side, side, 4), dtype=np.float32)
    for channel, mapping in [('nor_gl',slice(0,2)), ('arm',slice(2,4))]:
        layer = bpy.data.images.load(str(source / (key+'_'+channel+'_2k.jpg')))
        layer.colorspace_settings.name='Non-Color'
        assert layer.size[:] == (2*side, 2*side)
        pixels = np.empty(16*side**2, dtype=np.float32)
        layer.pixels.foreach_get(pixels)
        data[:,:,mapping] = pixels.reshape(side,2,side,2,4)[:,:,:,:,:2].mean(axis=(1,3))
        bpy.data.images.remove(layer)
    data[:,:,2:] = np.clip(data[:,:,2:],.001,1)
    print(label, data.mean(axis=(0,1)), data.std(axis=(0,1)))
    atlas = bpy.data.images.new(label, width=side,height=side,alpha=True, float_buffer=False)
    atlas.alpha_mode='CHANNEL_PACKED'
    atlas.colorspace_settings.name='Non-Color'
    atlas.pixels.foreach_set(data.ravel())
    atlas.update()
    atlas.file_format='PNG'
    atlas.filepath_raw=str(folder/(label+'_surface.png'))
    atlas.save()
    read=bpy.data.images.load(atlas.filepath_raw,check_existing=False)
    read.alpha_mode='CHANNEL_PACKED'
    read.colorspace_settings.name='Non-Color'
    decoded = np.empty(4*side**2,dtype=np.float32)
    read.pixels.foreach_get(decoded)
    assert np.max(np.abs(data.ravel()-decoded)) < .007


for profile in masters():
    carve(*profile)
(dest/'CreekGranite.valleymesh').write_bytes(gzip.compress(out,mtime=0))
if '--' in sys.argv:
    pbr = Path(sys.argv[sys.argv.index('--')+1])
    pack_material(pbr, 'mossy_rock','Granite')
    pack_material(pbr, 'river_small_rocks','Alluvium')
