"""Blender placement pass for the woods around the practice clearing.
Run blender -b --factory-startup --python tools/unity/range_woods.py
"""
from pathlib import Path
import gzip
import json
from math import tau, hypot, cos, sin
from random import Random
from struct import unpack_from
import bpy
from mathutils.bvhtree import BVHTree

assets = Path(__file__).resolve().parents[2] / "unity/Assets/Valley"
source = assets / "Source"
world = json.loads((source / "World.json").read_text(encoding="utf8"))
xmin, xmax, ymin, ymax = world["rangeBounds"]
cx, cy = (xmin+xmax)/2, (ymin+ymax)/2


def clearing():
    # Game writes x, elevation, map northing. Blender Z is elevation.
    for path in sorted((source/"Meshes").glob("*.valleymesh"), reverse=True):
        data = gzip.decompress(path.read_bytes())
        magic, count = unpack_from("<4si", data)
        assert magic == b"VCM1"
        pos = 8
        for _ in range(count):
            key, style, nv, ni, width = unpack_from("<5i", data, pos)
            pos += 20
            if style == 1 and key in world["solids"] and nv == 57**2:
                verts = []
                for i in range(nv):
                    x, elevation, y = unpack_from("<3f", data, pos+i*29)
                    verts.append((x,y,elevation))
                if abs(verts[nv//2][0]-cx)<.1 and abs(verts[nv//2][1]-cy)<.1:
                    fmt = "<3H" if width == 2 else "<3I"
                    triangles = [unpack_from(fmt, data, pos+29*nv+i*width)[::-1]
                                 for i in range(0,ni,3)]
                    return verts, triangles
            pos += nv*29 + ni*width
    raise ValueError("Practice terrain missing")


bpy.ops.wm.read_factory_settings(use_empty=True)
verts, triangles = clearing()
mesh = bpy.data.meshes.new("Practice terrain reference")
mesh.from_pydata(verts, [], triangles)
scene = bpy.context.scene.collection
scene.objects.link(bpy.data.objects.new(mesh.name, mesh))
floor = BVHTree.FromPolygons(verts,triangles,all_triangles=True)
rng = Random(2719)
stems = [(t["x"],t["z"]) for t in world["forestTrees"]
         if abs(t["x"]-cx)<86 and abs(t["z"]-cy)<86]
recipe = []
for j in range(3500):
    x = round(cx+rng.uniform(-82,82),3)
    y = round(cy+rng.uniform(-82,82),3)
    margin = max(xmin-x,x-xmax,ymin-y,y-ymax)
    if margin < 4.5:
        continue
    patch = sin(.17*x+.065*y)+cos(.22*y-.042*x)
    spacing = 3.12 + .39*patch
    if any(hypot(x-u,y-v)<spacing for u,v in stems):
        continue
    hit, normal, _, _ = floor.ray_cast((x,y,90),(0,0,-1),150)
    if hit is None or normal.z < .69:
        continue
    height = round(rng.uniform(5.1,10.9)+min(1,margin/30)*2.4+patch*.75,3)
    stems.append((x,y))
    recipe.append(dict(x=x, y=round(hit.z,4), z=y, height=height,
                       width=round(rng.uniform(.78,1.17),3), variant=rng.randrange(3),
                       angle=round(rng.uniform(0,tau),4)))
# Editable point layer. The renderer instances the project's three tree variants.
layer = bpy.data.meshes.new("Secondary woodland")
layer.from_pydata([(t["x"],t["z"],t["y"]) for t in recipe],[],[])
scene.objects.link(bpy.data.objects.new(layer.name,layer))
for name in ("height","angle","variant","width"):
    attr = layer.attributes.new(name,"FLOAT","POINT")
    attr.data.foreach_set("value",[float(t[name]) for t in recipe])
assert len(recipe)>600
out = assets/"Resources/RangeWoods.json"
out.write_text('{"forestTrees":[\n'+',\n'.join(json.dumps(t,separators=(",",":")) for t in recipe)+'\n]}\n',encoding="utf8")
print(f"{len(recipe)} additional trees grounded on the imported terrain")
