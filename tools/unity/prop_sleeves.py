"""Continue each moving Scan Clip above its cut line. The texture, relief and
exposed base stay on the existing scan. 18 already has a complete prop.

Run in Blender background mode. An optional path after -- puts the VCM1
in staging. These are local coordinates on the game's skinned props, before
the first/third-person presentation transforms, in the scan's mm grid.
"""
import gzip
from pathlib import Path
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import begin, face, finish, bundle, repo

# Centre at the cut, width, depth, rise and forward drift per vertical unit.
profiles = {
    6: (0, -66.35, -24, 21, 35, 79, 0.23),
    7: (0, -41.49, -22, 13, 24, 55, 0.28),
    9: (0.8, -59.44, -42, 16, 31, 69, 0.24),
    10: (-1.35, -67.08, -6.2, 15, 27, 74, 0),
    11: (-4.6, -95.53, -24.5, 19, 28, 96, 0),
    20: (-1.6, 15.69, 91.9, 23, 48, 24, 0),
    21: (9.2, 6.69, 117, 16, 21, 23, 0),
    22: (2.9, -20.68, 130, 24, 55, 32, 0),
    23: (-9.45, 27.95, 117, 18, 43, 22, 0),
    24: (1.85, 26.96, 125.3, 19, 45, 23, 0),
    25: (12.5, -60.5, -122, 24, 29, 38, 0),
    26: (-6.3, -4.63, 136.9, 31, 81, 30, 0),
    27: (4.8, -24.22, 146, 31, 97, 38, 0),
    29: (-0.2, 0.5, 127.6, 23, 70, 30, 0),
}

dark, glint, shadow = (47, 50, 53), (60, 62, 66), (29, 28, 28)


def join(a, b, tint):
    for i in range(len(a)):
        j = (i + 1) % len(a)
        face([a[i], a[j], b[j], b[i]], tint)


def sleeve(index, x, y, z, width, depth, rise, slope):
    def ring(level, inset, w=width, d=depth, dx=0, dz=0):
        a, b = w * .5 - inset, d * .5 - inset
        cut = min(a * .45, b * .45, 2.25)
        points = [
            (-a + cut, -b), (a - cut, -b), (a, -b + cut), (a, b - cut),
            (a - cut, b), (-a + cut, b), (-a, b - cut), (-a, -b + cut),
        ]
        return [((x + dx + u) * .001, (z + dz + v + slope * level) * .001,
                 (y + level) * .001) for u, v in points]

    # Overlap the original cut to avoid a hairline flash at oblique angles.
    # The upper moulding has a softened rim and a recessed floor.
    bands = [(-2, .65), (-1.1, -.28), (.88, -.28), (1.52, .08),
             (rise - 4, .08), (rise - 3.46, -.16), (rise - .92, -.16),
             (rise, .64), (rise, 1.68), (rise - .57, 2.22), (rise - 7.6, 2.22)]
    loops = [ring(level, inset) for level, inset in bands]
    face(loops[0][::-1], dark)
    for i, (a, b) in enumerate(zip(loops, loops[1:])):
        join(a, b, shadow if i == 9 else glint if i in (2, 4, 6, 7) else dark)
    face(loops[-1], shadow)

    # Shallow longitudinal moulding. Both sides remain inside the shell
    # silhouette throughout insertion, including on the narrow blue cover.
    marks = (-.31, .31) if depth < 45 else (-.34, -.17, .17, .34)
    for side in (-1, 1):
        for at in marks:
            def bead(level, edge):
                return ring(level, edge, 1.05, 1.87, side * (width * .5 - .31), depth * at)
            rails = [bead(3.5, .22), bead(4, 0), bead(rise - 6.5, 0), bead(rise - 6, .22)]
            face(rails[0][::-1], dark)
            for a, b in zip(rails, rails[1:]):
                join(a, b, glint)
            face(rails[-1], glint)

    start = len(bundle)
    finish(index, f'Clip collar {index}', soften=.26, indexed=True)
    struct.pack_into('<i', bundle, start + 4, 12)


begin(len(profiles))
for key, data in profiles.items():
    sleeve(key, *data)

target = repo / 'unity/Assets/Valley/Resources/ValleyGear/CartridgeLiners.valleymesh'
if '--' in sys.argv:
    target = Path(sys.argv[sys.argv.index('--') + 1])
target.write_bytes(gzip.compress(bundle, mtime=0))
print('Moving scan collars', target, len(bundle))
