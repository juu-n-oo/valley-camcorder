"""Bridge the torn sight silhouettes on three of the existing game scans.

This is cosmetic art in the original receiver coordinates. The aperture
and white enamel move with the moulded shell. No screen-space overlay.
Run from Blender using the project VCM1 exporter. An optional output file
after -- puts the bundle in staging.
"""
import gzip
from math import cos, sin, tau
from pathlib import Path
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import V, begin, bundle, face, finish, repo

# Rear and front landmarks measured in the source mesh coordinate system.
casts = {
    10: (-1.2, 95.75, 73, -1.37, 94.25, 117),
    21: (6.6, 118.85, -43, 5.1, 125.9, 302),
    22: (2.4, 151.3, -32, 2.5, 141.5, 395),
}
steel, ivory = (54, 58, 59), (213, 213, 165)


def shell(index, sights):
    back = V(sights[:3])
    front = V(sights[3:])
    direction = (front-back).normalized()
    lateral = V((0, 1, 0)).cross(direction).normalized()
    vertical = direction.cross(lateral).normalized()

    def at(origin, x, y, z):
        p = (origin + lateral*x + vertical*y + direction*z)*.001
        return p.x, p.z, p.y

    def wall(rings, color):
        for a, b in zip(rings, rings[1:]):
            for i in range(len(a)):
                j = (i+1) % len(a)
                face([a[i], b[i], b[j], a[j]], color)

    def trim(origin, x, y0, y1, z, width, taper, depth, color=steel, bevel=.38):
        rings = []
        for offset, inset in ((0, bevel), (bevel, 0), (depth, 0)):
            a, b = width*.5-inset, taper*.5-inset
            low, high = y0+inset, y1-inset
            k = min(.92, a*.56, b*.56, (high-low)*.29)
            shape = [(-a+k, low), (a-k, low), (a, low+k), (b, high-k),
                     (b-k, high), (-b+k, high), (-b, high-k), (-a, low+k)]
            rings.append([at(origin, x+u, h, z+offset) for u, h in shape])
        face(rings[0], color)
        wall(rings, color)
        face(rings[-1][::-1], color)

    def rim():
        layers = []
        for z, radius in ((-4, 6.9), (-3.4, 7.5), (2.6, 7.5), (3, 7.1),
                          (3, 5.46), (2.46, 4.92), (-3.32, 4.92), (-4, 5.6)):
            layers.append([at(back, radius*cos(i*tau/32), radius*sin(i*tau/32), z)
                           for i in range(32)])
        wall(layers + layers[:1], steel)

    def save(key, label):
        start = len(bundle)
        finish(key, label, soften=.37, indexed=True)
        struct.pack_into('<i', bundle, start + 4, 12)

    # Each base runs down inside the existing jagged scan. Preserve its
    # external texture and let the old edge support the back of the shoe.
    if index == 10:
        trim(back, 0, -13.4, -3.5, -8.4, 16.6, 15.3, 11.2)
        for side in (-1, 1):
            trim(back, 5.52*side, -5.4, .7, -8.2, 5.55, 4.72, 9.7)
        trim(front, 0, -11, -4.8, -4, 7.5, 6.2, 8)
        trim(front, 0, -5.5, -.61, -2.35, 3.95, 3.65, 5, bevel=.25)
    elif index == 21:
        trim(back, 0, -16, -5.22, -5.2, 19.3, 13.3, 12.2)
        rim()
        trim(front, 0, -17, -4.5, -4.35, 23, 22.5, 8.9)
        trim(front, 0, -8.5, -3.51, -4.88, 10.2, 8.8, 9.4)
        trim(front, 0, -6.8, -.72, -2.6, 4.5, 3.12, 6.8, bevel=.25)
    else:
        trim(back, 0, -18.4, -4.2, -5.1, 24, 23.5, 12.6)
        trim(back, 0, -9.2, -3.68, -5.6, 14.6, 14.2, 10)
        for side in (-1, 1):
            trim(back, 7.45*side, -7.5, .53, -5.4, 8.5, 7.5, 10.5)
            trim(front, 9.1*side, -13, 3.46, -7.18, 7.5, 4.95, 12.2)
        trim(front, 0, -20, -4.17, -6.7, 19.8, 18.4, 10.2)
        trim(front, 0, -10, -4.44, -7.44, 15.5, 9.3, 6.5)
        trim(front, 0, -7.4, -.87, -7.7, 5.2, 3.84, 7, bevel=.29)
    save(index, f'Pressed collar {index}')

    # Painted, physically occluded surfaces slightly inside the edge.
    if index == 10:
        trim(front, 0, -3.86, -1.07, -2.50, 1.84, 1.74, .49, ivory, .09)
        for side in (-1, 1):
            trim(back, 5.55*side, -1.37, -.29, -8.35, 1.75, 1.78, .38, ivory, .085)
    elif index == 21:
        trim(front, 0, -5.24, -1.21, -2.81, 1.70, 1.76, .48, ivory, .085)
    else:
        trim(front, 0, -4.51, -1.37, -7.84, 2.23, 2.20, .38, ivory, .085)
        for side in (-1, 1):
            trim(back, 5.6*side, -2.9, -.52, -5.56, .88, .92, .47, ivory, .075)
    save(100+index, f'Inlaid contrast {index}')


begin(2*len(casts))
for slot, geometry in casts.items():
    shell(slot, geometry)

target = repo / 'unity/Assets/Valley/Resources/ValleyGear/OpticRims.valleymesh'
if '--' in sys.argv:
    target = Path(sys.argv[sys.argv.index('--') + 1])
target.write_bytes(gzip.compress(bundle, mtime=0))
print('Pressed collar and enamel', target, len(bundle))
