"""Build the near Hwayang broadleaf meshes with Blender.

Run blender -b --python blender/hwayang-near-canopy.py -- OUTPUT.valleymesh.
Append --transition to export the 6 in-between mesh parts for the walking camera.
Append --shade for the three shadow-only casts with the same wind anchors.
The three variants follow the trunk forks in reference-forest.py.
"""
import gzip
import math
import struct
import sys
from pathlib import Path
from random import Random

import bpy
from mathutils import Vector


UP = Vector((0, 1, 0))


class Geometry:
    def __init__(self, transition=False):
        self.transition = transition
        self.vertices = []
        self.faces = []
        self.uv = []
        self.colors = []

    def vertex(self, point, uv, color):
        self.vertices.append((point.x, -point.z, point.y))
        self.uv.append(uv)
        self.colors.append(color)
        return len(self.vertices) - 1

    def leaf(self, base, heading, roll, length, width, color, phase, detail=0):
        along = heading.normalized()
        across = along.cross(UP).normalized()
        normal = across.cross(along).normalized()
        across = across * math.cos(roll) + normal * math.sin(roll)
        normal = across.cross(along)
        rows = [(0, 0), (.14, .3), (.31, .49), (.51, .5), (.69, .40), (.85, .24), (1, 0)]

        row_phase = 1
        if self.transition:
            # Preserve each leaf's attachment, tip, fold, light and placement.
            # Integrate the transverse profile so that the shorter mesh keeps
            # the same planar area rather than turning the canopy transparent.
            def area(order):
                total = 0
                last_t = last_w = 0
                for j in order:
                    t, e = rows[j]
                    bias = 1 + .13 * math.sin(j * 3 + phase)
                    w = e * (bias + 1 / bias)
                    total += .5 * (t - last_t) * (w + last_w)
                    last_t, last_w = t, w
                return total

            # The shadow texel is much coarser than a screen pixel. Keep
            # every leaf, fold, tip and mean area; remove cross-sections.
            row_phase = 3 if self.transition=='shade' else 2
            width *= area(range(7)) / area(range(0, 7, row_phase))
            rows = rows[::row_phase]
        elif detail==1:
            rows = rows[::2]
        elif detail==2:
            rows = (rows[0], rows[2], rows[4], rows[-1])
        elif detail==3:
            rows = (rows[0], rows[3], rows[-1])

        def point(t, offset):
            arch = math.sin(t * math.pi)
            bend = arch * .09 - t * t * .10
            bend -= abs(offset) * .15
            return base + (along * t + normal * bend) * length + across * (offset * width)

        previous = None
        for i, (t, edge) in enumerate(rows):
            middle = self.vertex(point(t, 0), (.5, t), color)
            if edge:
                bias = 1 + .13 * math.sin(i * row_phase * 3 + phase)
                left = self.vertex(point(t, -edge * bias), (.5 - edge, t), color)
                right = self.vertex(point(t, edge / bias), (.5 + edge, t), color)
            else:
                left = right = middle
            current = left, middle, right
            if previous:
                for j in range(2):
                    a, b = previous[j:j + 2]
                    c, d = current[j:j + 2]
                    if a != b:
                        self.faces.append((a, c, b))
                    if c != d:
                        self.faces.append((b, c, d))
            previous = current

    def twig(self, path, radii, color):
        # Thin stems retain the original centre line and each petiole. Keep
        # the mean projected diameter when going from five to three sides.
        # Twig tips smaller than one shadow texel do not need an
        # independent shadow. Full colour and depth are unchanged.
        if self.transition=='shade' and radii[0] < .0004:
            return
        sides = 3 if self.transition else 5
        width = (5 * math.sin(math.pi / 5) / (3 * math.sin(math.pi / 3))
                 if self.transition else 1.)
        rings = []
        for i, at in enumerate(path):
            axis = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            across = axis.cross(UP).normalized()
            if across.length_squared < 1e-8:
                across = axis.orthogonal().normalized()
            normal = axis.cross(across)
            ring = []
            for j in range(sides):
                angle = math.tau * j / sides
                radial = across * math.cos(angle) + normal * math.sin(angle)
                u = -1 if self.transition=='shade' else j/sides
                ring.append(self.vertex(at + radial * (radii[i] * width), (u, at.y), color))
            if rings:
                previous = rings[-1]
                for j in range(sides):
                    k = (j + 1) % sides
                    self.faces.extend(((previous[j], previous[k], ring[k]), (previous[j], ring[k], ring[j])))
            rings.append(ring)


def anchor_forks(variant):
    anchor_rng = Random(20260516 + variant)
    lean = Vector((-.09 + variant * .085, 0, .04 - variant * .03))
    branches = []
    for j in range(5):
        angle = j * 2.39 + variant * .77
        reach = .20 + anchor_rng.random() * .08
        y = .52 + anchor_rng.random() * .33
        tip = lean + Vector((math.cos(angle) * reach, y, math.sin(angle) * reach))
        branches.append((Vector((tip.x * .65, y * .90, tip.z * .7)), tip))
    branches.append((lean + Vector((.01, .82, -.015)), lean + Vector((.04, .97, -.03))))
    return branches


def build(variant, transition=False):
    leaves, twigs = Geometry(transition), Geometry(transition)
    middle, far = Geometry(), Geometry()
    branches = anchor_forks(variant)
    rng = Random(171754 + variant)
    for branch, (fork, tip) in enumerate(branches):
        forward = (tip - fork).normalized()
        for spray in range(16):
            angle = spray * 2.39996 + branch * 1.71 + variant
            origin = fork.lerp(tip, .44 + rng.random() * .54)
            radial = Vector((math.cos(angle), 0, math.sin(angle)))
            aim = (radial * .88 + forward * .36 + UP * rng.uniform(-.24, .38)).normalized()
            reach = rng.uniform(.088, .174)
            bend = origin + aim * reach * .52 + UP * .008
            end = origin + aim * reach + UP * rng.uniform(-.013, .012)
            color = (.79, .80, .68)
            twigs.twig((origin, bend, end), (.0022, .0013, .00023), color)
            for node in range(2, 8):
                t = (node - 1) / 7
                at = origin.lerp(bend, t * 2) if t < .5 else bend.lerp(end, t * 2 - 1)
                cross = aim.cross(UP).normalized() * (-1 if node % 2 else 1)
                growth = (aim * .44 + cross * .76 + UP * rng.uniform(-.28, .29)).normalized()
                stem = at + growth * rng.uniform(.022, .051) + UP * rng.uniform(-.003, .006)
                twig_tip = stem + growth * rng.uniform(.019, .043)
                twigs.twig((at, stem, twig_tip), (.00092, .00053, .00014), color)
                for n in range(4):
                    base = at.lerp(stem, .68 + n * .16) if n < 2 else stem.lerp(twig_tip, .48 + (n - 2) * .52)
                    side = growth.cross(UP).normalized() * (-1 if n % 2 else 1)
                    heading = growth * .85 + side * rng.uniform(.34, .82) + UP * rng.uniform(-.38, .20)
                    if n < 3:
                        petiole = base + heading.normalized() * .0031
                        twigs.twig((base, petiole), (.00027, .00014), color)
                        base = petiole
                    length = rng.uniform(.014, .025)
                    tone = rng.uniform(.79, 1.13)
                    tint = (tone, tone * rng.uniform(.91, 1.1), tone * rng.uniform(.71, .98))
                    roll = rng.uniform(-.65, .65)
                    width = length * rng.uniform(.46, .73)
                    phase = rng.random() * math.tau
                    leaves.leaf(base, heading, roll, length, width, tint, phase)
                    if transition:
                        continue
                    # Keep an interleaved subset of the same leaves at each
                    # distance so gaps and silhouettes follow the near crown.
                    sample = (node * 5 + spray * 3 + branch * 7 + n) % 8
                    if sample < 6:
                        middle.leaf(base, heading, roll, length * 1.10, width * 1.12,
                                    tint, phase, detail=1)
                    if sample < 4:
                        far.leaf(base, heading, roll, length * 1.32, width * 1.35,
                                 tint, phase, detail=3)
    return (leaves, twigs) if transition else (leaves, twigs, middle, far)


def build_groundcover():
    geometry = Geometry()
    rng = Random(82612)
    for clump in range(7):
        angle = rng.random() * math.tau
        base = Vector((math.cos(angle), 0, math.sin(angle))) * rng.uniform(.02, .38)
        for blade in range(10):
            azimuth = rng.random() * math.tau
            radial = Vector((math.cos(azimuth), 0, math.sin(azimuth)))
            heading = radial * rng.uniform(.20, .95) + UP
            length = rng.uniform(.16, .48)
            geometry.leaf(base, heading, rng.uniform(-.6,.6), length,
                          rng.uniform(.013,.033), (.82,1.08,.66), azimuth, detail=1)
    return geometry


def build_shrub():
    geometry = Geometry()
    rng = Random(240611)
    for shoot in range(10):
        angle = shoot * 2.39996
        radial = Vector((math.cos(angle), 0, math.sin(angle)))
        tangent = Vector((-radial.z, 0, radial.x))
        tip = radial * rng.uniform(.19, .38) + UP * rng.uniform(.10, .38)
        base = Vector((0, -.43, 0))
        for node in range(1, 9):
            t = node / 9
            center = base.lerp(tip, t) + tangent * rng.uniform(-.08, .08)
            side = tangent * (-1 if node % 2 else 1)
            for blade in range(1 if node % 2 else 2):
                heading = (radial * .55 + side * (.7 - blade * 1.1) + UP * rng.uniform(-.07, .62))
                length = rng.uniform(.067, .144)
                tint = rng.uniform(.69, 1.10)
                geometry.leaf(center, heading, rng.uniform(-.85, .85), length, length * .55,
                              (tint, tint * 1.06, tint * .84), rng.random() * math.tau, detail=1)
    return geometry


def export(path, transition=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    models = [(variant + kind * 3, (52, 54, 52, 52)[kind], geometry)
              for variant in range(3) for kind, geometry in enumerate(build(variant, transition))]
    if not transition:
        models.append((12, 52, build_shrub()))
        models.append((13, 52, build_groundcover()))
    export_groups(path, models)


def shade_crowns(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    models=[]
    for variant in range(3):
        leaf,wood=build(variant,'shade')
        assert len(leaf.vertices)==2304*5
        assert len(leaf.faces)==2304*4
        # Check the integrated surface before combining the two surfaces.
        def area(g):
            def triangle(f):
                a,b,c=(Vector(g.vertices[k]) for k in f)
                return (b-a).cross(c-a).length*.5
            return sum(map(triangle,g.faces))
        natural=build(variant)[0]
        ratio=area(leaf)/area(natural)
        print('Leaf area ratio',variant,ratio)
        assert .93<=ratio<=1.07
        n=len(leaf.vertices)
        leaf.faces.extend(tuple(n+i for i in f) for f in wood.faces)
        leaf.vertices.extend(wood.vertices)
        leaf.colors.extend(wood.colors)
        leaf.uv.extend(wood.uv)
        models.append((variant,52,leaf))
    export_groups(path,models)


def export_groups(path, models):
    entries = []
    for index, style, geometry in models:
        mesh = bpy.data.meshes.new(f"Hwayang foliage {index}")
        mesh.from_pydata(geometry.vertices, [], geometry.faces)
        mesh.update()
        for face in mesh.polygons:
            face.use_smooth = True
        obj = bpy.data.objects.new(mesh.name, mesh)
        bpy.context.collection.objects.link(obj)
        mesh.calc_loop_triangles()
        entries.append((index, style, mesh, geometry))
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("wb") as file, gzip.GzipFile(filename="", fileobj=file, mode="wb", mtime=0) as out:
        out.write(struct.pack("<4si", b"VCM1", len(entries)))
        for index, style, mesh, geometry in entries:
            width = 2 if len(mesh.vertices) <= 65535 else 4
            triangles = [vertex for face in mesh.loop_triangles for vertex in face.vertices]
            out.write(struct.pack("<5i", index, style, len(mesh.vertices), len(triangles), width))
            for vertex, uv, color in zip(mesh.vertices, geometry.uv, geometry.colors):
                at = vertex.co
                nx, ny, nz = vertex.normal
                normal = [round(max(-1, min(1, c)) * 32767) for c in (nx, nz, -ny)]
                out.write(struct.pack("<3f3h2f3B", at.x, at.z, -at.y, *normal, *uv,
                                      *(round(min(255, c * 180)) for c in color)))
            out.write(struct.pack(f"<{len(triangles)}{'H' if width == 2 else 'I'}", *triangles))
            print(mesh.name, len(mesh.vertices), len(triangles) // 3)


if __name__ == "__main__":
    path=Path(sys.argv[sys.argv.index("--")+1])
    if "--shade" in sys.argv:
        shade_crowns(path)
    else:
        export(path, "--transition" in sys.argv)
