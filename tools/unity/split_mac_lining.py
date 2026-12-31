"""Separate the existing MAC interior at the scanned stock seam, in Blender.

blender --background --factory-startup --python-exit-code 1 --python tools/unity/split_mac_lining.py
Optional -- /path/to/ScanArms /path/to/MacLining.fbx for a staging export.

Only the local, project-authored Linings.fbx and its matching mac10.fbx
supply geometry. Use the actual shared cut of the two outside parts.
The original scan, other linings, UV islands and wire end plates are untouched.
"""
from pathlib import Path
import sys
import bpy
from mathutils.geometry import area_tri


def load(path):
    bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.wm.fbx_import(filepath=str(path))
    return {obj.name: obj for obj in bpy.context.selected_objects if obj.type == "MESH"}


def shape(obj):
    matrix = obj.matrix_world
    return [matrix @ v.co for v in obj.data.vertices]


def corners(obj):
    mesh = obj.data
    if mesh.uv_layers or mesh.color_attributes or len(mesh.materials) > 1:
        raise ValueError("Unexpected lining face data. Preserve the new layers before splitting.")
    xyz = shape(obj)
    normal_matrix = obj.matrix_world.to_3x3().inverted().transposed()
    normals = [(normal_matrix @ entry.vector).normalized() for entry in mesh.corner_normals]
    for poly in mesh.polygons:
        if poly.loop_total != 3:
            raise ValueError("Triangulate the reference lining first.")
        yield [(xyz[mesh.loops[i].vertex_index], normals[i]) for i in poly.loop_indices]


def clip(face, seam, sign):
    """Clip a triangle in Blender world space, keeping original corner winding."""
    ring = []
    for (a, na), (b, nb) in zip(face[-1:] + face[:-1], face):
        inside_a = sign * (a.y - seam) >= 0
        inside_b = sign * (b.y - seam) >= 0
        if inside_a != inside_b:
            t = (seam - a.y) / (b.y - a.y)
            point = a.lerp(b, t)
            point.y = seam
            ring.append((point, na.lerp(nb, t).normalized()))
        if inside_b:
            ring.append((b, nb))
    for i in range(2, len(ring)):
        tri = [ring[0], ring[i - 1], ring[i]]
        if area_tri(*(v for v, _ in tri)) > 1.e-15:
            yield tri


def create(name, faces):
    # Use separate corners for imported split normals, even at a shared
    # position. The supplemental meshes share the existing Relief material.
    verts, normals, indices = [], [], []
    for tri in faces:
        i = len(verts)
        for v, n in tri:
            verts.append(v)
            normals.append(n)
        indices.append((i, i + 1, i + 2))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], indices)
    mesh.update()
    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.normals_split_custom_set(normals)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.select_set(True)


def area(faces):
    return sum(area_tri(*(v for v, _ in tri)) for tri in faces)


def verify(path, groups):
    # Reimport the actual exchange file. Match corners by triangle and winding.
    bpy.ops.wm.read_factory_settings(use_empty=True)
    result = load(path)
    if set(result) != set(groups):
        raise ValueError("Unexpected FBX object names")
    for label, reference in groups.items():
        tests = list(corners(result[label]))
        if len(tests) != len(reference):
            raise ValueError(f"{label}: face count changed")
        max_shift = min_dot = None
        for tri, check in zip(reference, tests):
            for (p, n), (q, m) in zip(tri, check):
                max_shift = max(max_shift or 0., (p - q).length)
                min_dot = min(1. if min_dot is None else min_dot, n.dot(m))
        print(f"{label} faces={len(tests)} maxShiftMm={max_shift*1000:.7f} minNormalDot={min_dot:.7f}", flush=True)
        if max_shift > 2.e-6 or min_dot < .9999:
            raise ValueError(f"{label}: coordinates, normals or winding changed")


def prepare(folder, prefix):
    if not bpy.app.background:
        raise RuntimeError("Run in a dedicated Blender background process.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    exterior = load(folder / "mac10.fbx")
    body = max(p.y for p in shape(exterior["Shell"]))
    wire = min(p.y for p in shape(exterior["WireStock"]))
    seam = (body + wire) * .5
    if abs(body - wire) > 1.e-6 or not .14 < seam < .15:
        raise ValueError(f"Inconsistent seam {body}, {wire}")
    source = load(folder / "Linings.fbx")["mac10_Shell"]
    if source.data.materials:
        raise ValueError("Linings should use the existing in-game Relief material")
    faces = list(corners(source))
    groups = {
        prefix + label: [part for tri in faces for part in clip(tri, seam, sign)]
        for label, sign in (("MacLiningBody", -1), ("MacLiningWire", 1))
    }
    error = abs(sum(area(parts) for parts in groups.values()) - area(faces))
    print(f"MAC INTERIOR seamMm={seam*1000:.6f} input={len(faces)} areaErrorMm2={error*1.e6:.8f}", flush=True)
    if error > 1.e-9 or not all(groups.values()):
        raise ValueError("The cut lost or duplicated surface area")
    return groups


def main(folder, output):
    if output.name != "MacLining.fbx":
        raise ValueError("Only MacLining.fbx is a permitted output.")
    groups = prepare(folder, "")
    groups.update(prepare(folder / "Close", "Close"))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for label, parts in groups.items():
        create(label, parts)
    bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             use_metadata=False, add_leaf_bones=False, bake_anim=False)
    verify(output, groups)


if __name__ == "__main__":
    if "--" in sys.argv:
        args = [Path(s).resolve() for s in sys.argv[sys.argv.index("--") + 1:]]
    else:
        root = Path(__file__).resolve().parents[2] / "unity/Assets/Valley/Resources/ScanArms"
        args = [root, root / "MacLining.fbx"]
    main(*args)
