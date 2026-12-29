"""Sight marks and the hand-fitted paper trim for the three existing toys.
Run through Blender in background mode. An optional path after -- writes
a review bundle instead of the game asset. Uses the same VCM1 exporter
as toys34.py. Dimensions follow the unscaled moulded covers in Equipment.json.
"""
import gzip
from pathlib import Path
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import begin, face, finish, bundle, repo
from toy_workshop import trim


def tab(x, floor, top, width, rim, z, depth, cut, pigment):
    """Tapered keycap with chamfered corners and a bevel on the painted face."""
    a, b = width / 2, rim / 2
    bevel = min(depth * .26, cut * .48)
    layers = []
    for dz, inset in ((0, bevel), (bevel, 0), (depth, 0)):
        points = [
            (-a + cut, floor + inset), (a - cut, floor + inset),
            (a - inset, floor + cut), (b - inset, top - cut),
            (b - cut, top - inset), (-b + cut, top - inset),
            (-b + inset, top - cut), (-a + inset, floor + cut),
        ]
        layers.append([((x + u) * .001, (z + dz) * .001, h * .001) for u, h in points])
    face(layers[0], pigment)
    face(layers[-1][::-1], pigment)
    for near, far in zip(layers, layers[1:]):
        for i in range(8):
            face([near[i - 1], far[i - 1], far[i], near[i]], pigment)


def marks(green):
    # The green cover carries the switch on one side. Its centre clears
    # the moving part at +522. The blue roller ends before the open track.
    rear, rear_z, front, front_z = (98, -94, 129, 550) if green else (152, 209, 152, 545)
    main = (17, 41, 23) if green else (27, 29, 43)
    ink = (12, 21, 17) if green else (15, 17, 30)
    light = (171, 164, 104) if green else (97, 169, 173)
    orange = (214, 75, 14)
    seat, half = (92.5, 13.5) if green else (134, 18)
    tab(0, 88 if green else 117, seat, 47 if green else 77, 41 if green else 61,
        rear_z - 5, 22 if green else 37, 1.5 if green else 4, main)
    for side in (-1, 1):
        x = side * half
        tab(x, seat - 1, rear - .35, 15 if green else 24, 11 if green else 16,
            rear_z, 14 if green else 24, 1.6 if green else 3, ink)
        dot = 3 if green else 5
        high = rear - (1.3 if green else 2.4)
        tab(x, high - dot, high, dot, dot, rear_z - .48, 1.4, dot * .36, light)
    foot = 114 if green else 144
    tab(0, 108 if green else 138, foot, 28 if green else 37, 22 if green else 27,
        front_z - 3, 23 if green else 22, 2, main)
    tab(0, foot - 1, front - .65, 17 if green else 20, 9 if green else 12,
        front_z, 14 if green else 15, 1.8, ink)
    tab(0, 119 if green else 145, front - 1.3, 6 if green else 8, 5 if green else 7,
        front_z - .48, 1.4, 1, orange)
    package(2 if green else 3, 'Ivory ticks' if green else 'Frost ticks')


def package(index, name):
    trim(index)
    start = len(bundle)
    finish(index, name, soften=.42, indexed=True)
    struct.pack_into('<i', bundle, start + 4, 12)


begin(3)
package(1, 'Race bib')
marks(True)
marks(False)
target = repo / 'unity/Assets/Valley/Resources/ValleyGear/SightMarks.valleymesh'
if '--' in sys.argv:
    target = Path(sys.argv[sys.argv.index('--') + 1])
target.write_bytes(gzip.compress(bundle, mtime=0))
print('Toy sights', target, len(bundle))

