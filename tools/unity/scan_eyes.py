"""Bridge the torn sight silhouettes on the existing game scans.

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
    6: (-0.45, 93.2, -27, 0, 93.7, 188),
    7: (0, 90.6, -24, 0, 89.4, 137),
    8: (0, 93.7, 7, 0, 95.7, 220),
    9: (0.8, 92.5, -27, 0.8, 91.3, 148),
    11: (-5.3, 105.8, -117, -5.2, 106.8, 149),
    12: (-0.3, 120.6, 111, 0, 117.2, 665),
    13: (0.1, 92.3, 166, 0.1, 93, 559),
    14: (-0.1, 118.7, 52, 0, 113.2, 594),
    15: (0, 95.7, 145, 0.2, 93.7, 717),
    18: (0, 125, -33, 0, 125.7, 480),
    20: (-2.3, 138.5, -5, -2.2, 141.35, 513),
    23: (-9.1, 123.13, 111, -9.35, 119.68, 325),
    24: (2, 133.55, 183, 2.1, 132.68, 468),
    25: (12.8, 147.3, -54, 12.9, 148.4, 218),
    28: (-3.4, 108.8, 16, -2.6, 111.48, 665),
}

# A section is located by a socket in the original mesh, not a pose in
# the view camera. These are the measured extents of the visible scan
# islands, with extra material only over their chipped edges.
notches = {
    # projected half span, opening, crown, floor, foot, face, back, slope
    6: (13.8, 2.23, 1.26, -3.34, -7.4, -4.17, 2.4, 1.8),
    7: (9.8, 2.75, 1.00, -3.68, -5.3, -2.80, 1.7, 2.35),
    8: (8.65, 3.1, -.17, -3.90, -6.1, -4.97, 2.4, .8),
    9: (6.82, 1.67, .12, -2.32, -4.6, -3.50, 1.2, .75),
    13: (8.7, 2.80, .27, -2.00, -4.8, -7.41, .80, 1.6),
    14: (6.5, 2.20, 0., -3.15, -8.6, -.73, 4.2, 1.0),
    15: (5.6, 2.27, 0., -3.14, -8.3, -3.28, 3.73, 1.1),
    23: (6.42, 1.84, 1.15, -1.78, -4.9, -2.33, 3.9, .94),
    24: (11.85, 2.75, .67, -2.57, -5.8, -5.74, 2.0, 1.8),
    25: (9.6, 3.8, .52, -2.54, -6., -10.74, -3.46, .82),
}
ports = {
    # round the distorted islands, keeping the original window open
    11: (2.57, 6.22, -5.50, .5),
    12: (5.63, 11.83, -1.47, 3.37),
    20: (2.94, 5.0, -7.7, .64),
    28: (2.17, 6.55, -5.43, .11),
}
tips = {
    # depth of visible front face, foot, base and top widths, return
    6: (-1.78, -5.53, 4.59, 4.02, 4.1),
    7: (-1.52, -5.19, 5.13, 4.46, 3.0),
    8: (-6.45, -4.46, 3.14, 2.62, 6.95),
    9: (-2.20, -3.77, 3.68, 3.25, 5.24),
    11: (-2.04, -7.50, 3.21, 2.54, 3.75),
    12: (-10.26, -7.2, 2.98, 1.94, 8.67),
    13: (-1.80, -3.73, 3.16, 2.22, 2.76),
    14: (-2.35, -8.4, 4.3, 2.65, 8.65),
    15: (-9.55, -8.9, 3.96, 2.57, 8.43),
    20: (-2.22, -5.6, 3.81, 2.68, 4.0),
    23: (-2.74, -6.63, 3.74, 2.19, 4.74),
    24: (-1.21, -6.48, 3.14, 1.84, 4.38),
    25: (-2.07, -4.92, 3.51, 2.86, 3.66),
    28: (-2.19, -5.67, 3.75, 3.17, 4.),
}
split = (6, 7)  # The two scan islands belong to different animated parents.
assert set(tips) == set(notches) | set(ports)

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

    def bead(z):
        # Rounded face seated in the new rib, visible over both scan LODs.
        # Keep its upper edge just beneath the eye axis, like the flat posts.
        layers = ((-.76, .44), (-.65, 1.01), (-.42, 1.48),
                  (-.12, 1.66), (1.12, 1.66), (1.48, 1.42), (1.65, .91))
        rings = [[at(front, radius*cos(i*tau/24), radius*sin(i*tau/24)-1.8, z+h)
                  for i in range(24)] for h, radius in layers]
        face(rings[0], ivory)
        wall(rings, ivory)
        face(rings[-1][::-1], ivory)

    def rim():
        layers = []
        for z, radius in ((-4, 6.9), (-3.4, 7.5), (2.6, 7.5), (3, 7.1),
                          (3, 5.46), (2.46, 4.92), (-3.32, 4.92), (-4, 5.6)):
            layers.append([at(back, radius*cos(i*tau/32), radius*sin(i*tau/32), z)
                           for i in range(32)])
        wall(layers + layers[:1], steel)

    def save(key, label):
        start = len(bundle)
        finish(key, label, soften=.19 if index in notches else .37, indexed=True)
        struct.pack_into('<i', bundle, start + 4, 12)


    def stepped_frame(section=None, offset=0.):
        half, gap, top, cut, bottom, z0, z1, ramp = section or notches[index]
        rings = []
        bevel = .24
        for z, inset in ((z0, bevel), (z0+bevel, 0), (z1-bevel, 0), (z1, bevel)):
            w, v = half-inset, gap+inset
            lo, hi = bottom+inset, top-inset
            floor = cut-inset
            # The two sides are mirror images of one continuous rounded
            # profile. Chamfer both inner edges, including the narrow floor.
            run = min(.52, (hi-floor)*.29)
            turn = (w-ramp-v)*.2
            side = [(w-.54, lo), (w, lo+.54), (w-ramp*.20, hi-1.47),
                    (w-ramp, hi-.35), (w-ramp-turn, hi),
                    (v+.32, hi), (v, hi-.32), (v, floor+run)]
            side += [(v-run+run*cos(-tau*i/24), floor+run+run*sin(-tau*i/24))
                     for i in range(1, 7)]
            shape = side + [(-x, y) for x, y in reversed(side)]
            rings.append([at(back, x+offset, y, z) for x, y in shape])
        face(rings[0], steel)
        wall(rings, steel)
        face(rings[-1][::-1], steel)

    def turned_frame():
        low, high, z, stop = ports[index]
        # A narrow polished shoulder and a recessed flat take specular
        # highlights from the actual scene, even at reduced render scales.
        width = high-low
        profile = [(z, high-.48), (z+.11, high-.19), (z+.39, high),
                   (stop-.31, high), (stop, high-.31),
                   (stop, low+.34), (stop-.34, low), (z+.48, low),
                   (z+.16, low+.14), (z, low+.45), (z, low+.51*width),
                   (z+.16, low+.56*width), (z+.16, low+.64*width),
                   (z, low+.69*width)]
        n = 56
        loops = [[at(back, r*cos(i*tau/n), r*sin(i*tau/n), h)
                  for i in range(n)] for h, r in profile]
        wall(loops + loops[:1], steel)


    def capped(rings):
        face(rings[0], steel)
        wall(rings, steel)
        face(rings[-1][::-1], steel)

    def cheeks(rows):
        # The sister panels taper both across the sight and along its depth.
        # Rows are measured in the segmented scan's own rear-socket frame.
        # Keep the original crown and rolled corners, separate from the ring.
        for sign in (-1, 1):
            rings = []
            for z, x, width, bottom, top in rows:
                h = width*.5
                f = min(.71, h*.54, (top-bottom)*.24)
                k = f*.33
                contour = [(-h+f, bottom), (h-f, bottom),
                           (h-k, bottom+k), (h, bottom+f),
                           (h, top-f), (h-k, top-k),
                           (h-f, top), (-h+f, top),
                           (-h+k, top-k), (-h, top-f),
                           (-h, bottom+f), (-h+k, bottom+k)]
                rings.append([at(back, sign*x+u, v, z) for u, v in contour])
            capped(rings)

    def shoulder():
        fixed = back - V((0, 3.5, 0))  # Match the original stationary shell.
        # The rounded transfer from the upper island to the stationary shell
        # slopes down toward the eye. A flat overlay cuts through the crown.
        cross = [(-115., 4.8, -18.2, .5), (-110., 7., -16.2, .6),
                 (-102., 9.6, -13.85, .7), (-94., 13.1, -11.78, 1.),
                 (-86., 15., -9.38, 1.3), (-80., 16.8, -7.64, 1.66),
                 (-75., 19.4, -6.34, 2.04), (-71., 20.3, -5.69, 2.55),
                 (-67., 21.1, -5.13, 1.12), (-63., 21.24, -4.74, .88),
                 (-59., 21.25, -4.82, .91), (-55., 21.15, -5.08, 1.13),
                 (-51., 20.6, -5.74, 1.21)]
        loops = []
        for z, h, y, arc in cross:
            arch = [(u*h/10., y-arc*(u/10.)**2) for u in range(10, -11, -1)]
            b = y-arc-3.66
            edge = [(h+.34, b+.51), (h+.38, y-arc-.44),
                    (h+.24, y-arc-.16)]
            ring = [(-h, b), (h, b)] + edge + arch
            ring.extend([(-x, v) for x, v in reversed(edge)])
            loops.append([at(fixed, x, v, z) for x, v in ring])
        capped(loops)

    def scallops():
        # Keep the spacing of all sixteen raised scan islands. Removing the
        # ripple in the broad faces makes their highlight lines continuous.
        groups = [(-198., -185.5), (-181.25, -175.25), (-170.5, -165.),
                  (-160.25, -154.75), (-149.5, -142.75), (-137.25, -130.5),
                  (-124.75, -118.), (-112.75, -105.75), (-100., -93.5),
                  (-88., -80.75), (-75.25, -68.25), (-63., -56.),
                  (-50.5, -43.75), (-38., -31.), (-25.5, -18.5), (-13.25, -4.)]
        for a, b in groups:
            loops = []
            for z, e in ((a-.74, .34), (a-.40, 0), (b+.40, 0), (b+.74, .34)):
                w = 11.24-e
                y = -6.27+.00305*z-e
                crest = [(w-.41, -11.73+e), (w, -11.27+e),
                         (w, y-2.17), (9.1-e, y-.21), (8.76-e, y),
                         (5.34+e, y), (4.86+e, y-.16), (2.05+e, y-2.47),
                         (1.60, y-2.64)]
                row = crest + [(-x, v) for x, v in reversed(crest)]
                loops.append([at(back, x, v, z) for x, v in row])
            capped(loops)

        # The centre of the donor is one shallow, continuous flute. At
        # grazing angles the separate bevels above it form a staircase.
        # Dress only the narrow floor. The sixteen shoulder cuts keep their
        # original spacing and open ends on both sides.
        bridge = []
        for z, height, span in ((-205.2, -4.65, 2.98), (-203.8, -3.44, 3.18),
                                (-202., -2.62, 3.37), (-200.8, -2.33, 3.42),
                                (-5.95, -2.33, 3.42), (-4.54, -2.60, 3.26),
                                (-3.34, -3.45, 2.92)):
            level = -6.27 + .00305*z + height
            side = [(span-.22, level-2.43), (span, level-2.14),
                    (span, level+.91), (span-.09, level+1.04),
                    (span-.25, level+1.03), (2.28, level+.39),
                    (1.94, level+.17), (1.55, level+.04), (1.23, level)]
            border = side + [(-x, y) for x, y in reversed(side)]
            bridge.append([at(back, x, y, z) for x, y in border])
        capped(bridge)

    # A second ridge nearer the eye can obscure an otherwise sharp collar.
    # Follow each existing shoulder; do not bridge the centre with a plate.
    if index == 10:
        stepped_frame((10.46, 2.50, -7.62, -12.28, -19., -173.84, -171., 2.27), -.77)
    elif index == 11:
        cheeks([(-24.65, 13.51, 3.41, -16., -5.03), (-24., 13.5, 4.36, -16., -2.98),
                (-21., 13.23, 5.36, -15., .64), (-16., 13.02, 5.88, -14., 5.31),
                (-10., 12.91, 6.27, -13.1, 7.96), (-5., 12.90, 6.42, -12., 9.36),
                (-.4, 12.89, 6.46, -12., 10.12), (3., 12.98, 6.46, -12., 9.78),
                (7.4, 13.14, 5.52, -12., 7.56)])
        trim(back, 0, -13.38, -5.72, -7.34, 12.28, 8.45, 6.27)
    elif index == 12:
        cheeks([(-19.76, 19.25, 3.63, -16.2, 10.66), (-19.07, 19.16, 4.79, -16.7, 11.60),
                (-14., 18.44, 4.96, -16.4, 13.26), (-8., 17.47, 4.79, -16., 14.74),
                (-1., 16.47, 4.21, -15.8, 15.86), (7., 15.75, 4.08, -15., 16.46),
                (12., 15.65, 3.92, -14.06, 16.57), (18., 15.91, 3.56, -13., 15.80),
                (23., 16.11, 2.65, -12., 12.19)])
    elif index == 13:
        stepped_frame((8.58, 2.57, -.97, -3.26, -12.96, -45.71, -39.34, 1.51), -.42)
    elif index == 15:
        # The stationary shoulder is independent of the travelling insert.
        shoulder()
        save(index+400, 'Socket shoulder')
    elif index == 20:
        cheeks([(-15.97, 9.62, 2.72, -13.87, -3.26), (-15.36, 9.62, 3.64, -14., -1.53),
                (-12., 9.6, 4.11, -14., .46), (-8., 9.54, 4.24, -14., 3.25),
                (-3.2, 9.55, 4.26, -13., 4.72), (.38, 9.57, 4.18, -12.8, 4.79),
                (5., 9.66, 3.72, -12.16, 3.24)])
        trim(back, 0, -13.94, -4.26, -6.31, 15.14, 9.67, 6.08)
    elif index == 23:
        cheeks([(-14.96, 8.33, 1.43, -12.48, -9.25), (-14., 8.18, 2.27, -12.13, -7.36),
                (-11., 8.03, 2.68, -11.94, -3.72), (-7., 8.04, 2.69, -11.32, .71),
                (-4., 8.04, 2.82, -9.82, 2.95), (-.4, 8.05, 2.86, -9.11, 4.01),
                (4., 8.05, 2.84, -9., 4.17), (8.14, 8.05, 2.48, -9., 3.4)])
        trim(back, 0, -9.63, -4.22, -3.58, 13.96, 11.72, 5.17)
    elif index == 24:
        scallops()
    elif index == 25:
        cheeks([(-20.86, 14.37, 4.78, -16.86, -10.92), (-20.19, 14.47, 6.58, -16.88, -8.51),
                (-17., 14.46, 7.8, -16.2, -4.97), (-11., 14.34, 8.62, -15.7, 2.62),
                (-6., 14.32, 8.23, -15., 4.93), (-2., 14.46, 7.46, -15., 4.84)])
    elif index == 28:
        trim(back, 0, -11.68, -5.86, -9.31, 28.98, 26.16, 7.42)
        cheeks([(-10.42, 15.65, 2.81, -11.83, -6.71), (-9.8, 15.57, 3.72, -11.84, -5.05),
                (-7., 15.78, 4.06, -11., .17), (-3., 15.97, 4.07, -10.5, 5.72),
                (.32, 16.11, 4.2, -9.97, 8.37), (2.06, 16.11, 4.2, -9.96, 8.25),
                (6.11, 16.19, 3.47, -9.83, 5.72)])

    if index == 18:
        # The existing FAL ring and its bridge already share the correct
        # aperture. Only cap the centre post between its two taller ears.
        trim(front, 0, -9.45, -.14, -2.78, 3.1, 2.91, 5.54, bevel=.12)
        save(index, 'Front blade')
        trim(front, 0, -5.86, -.57, -2.97, 1.64, 1.61, .41, ivory, .065)
        save(index+100, 'Front blade inlay')
        return

    if index in tips:
        if index in notches:
            stepped_frame()
        else:
            turned_frame()
        if index in split:
            save(index, f'Back frame {index}')
        z, foot, base, top, length = tips[index]
        trim(front, 0, foot, -1.7 if index in (14, 15) else -.14, z,
             base, top, length, bevel=.16)
        save(index+200 if index in split else index, f'Pressed collar {index}')
        if index in notches and index not in (13, 14, 15, 25):
            _, gap, crown, cut, _, surface, _, _ = notches[index]
            width = 1.15 if index in (6, 7, 8) else .73
            for side in (-1, 1):
                trim(back, side*(gap+1.21), max(cut+.33, crown-2.04), crown-.71,
                     surface-.12, width, width, .36, ivory, .07)
        if index in split:
            save(index+100, f'Back inlay {index}')
        if index in (14, 15):
            bead(z)
        else:
            stripe = max(1.38, top*.48)
            trim(front, 0, max(foot+.52, -3.64), -.52, z-.18,
                 stripe, stripe*.97, .35, ivory, .065)
        save(index+300 if index in split else index+100, f'Inlaid contrast {index}')
        return

    # Each base runs down inside the existing jagged scan. Preserve its
    # external texture and let the old edge support the back of the shoe.
    if index == 10:
        trim(back, 0, -13.4, -3.5, -8.4, 16.6, 15.3, 11.2)
        for side in (-1, 1):
            trim(back, 5.52*side, -5.4, .7, -8.2, 5.55, 4.72, 9.7)
        trim(front, 0, -11, -4.8, -4, 7.5, 6.2, 8)
        trim(front, 0, -5.5, -.14, -2.35, 3.95, 3.65, 5, bevel=.25)
    elif index == 21:
        trim(back, 0, -16, -5.22, -5.2, 19.3, 13.3, 12.2)
        rim()
        trim(front, 0, -17, -4.5, -4.35, 23, 22.5, 8.9)
        trim(front, 0, -8.5, -3.51, -4.88, 10.2, 8.8, 9.4)
        trim(front, 0, -6.8, -.14, -2.6, 4.5, 3.12, 6.8, bevel=.25)
    else:
        trim(back, 0, -18.4, -4.2, -5.1, 24, 23.5, 12.6)
        trim(back, 0, -9.2, -3.68, -5.6, 14.6, 14.2, 10)
        for side in (-1, 1):
            trim(back, 7.45*side, -7.5, .53, -5.4, 8.5, 7.5, 10.5)
            trim(front, 9.1*side, -13, 3.46, -7.18, 7.5, 4.95, 12.2)
        trim(front, 0, -20, -4.17, -6.7, 19.8, 18.4, 10.2)
        trim(front, 0, -10, -4.44, -7.44, 15.5, 9.3, 6.5)
        trim(front, 0, -7.4, -.14, -7.7, 5.2, 3.84, 7, bevel=.29)
    save(index, f'Pressed collar {index}')

    # Painted, physically occluded surfaces slightly inside the edge.
    if index == 10:
        trim(front, 0, -3.86, -.52, -2.56, 1.84, 1.74, .49, ivory, .09)
        for side in (-1, 1):
            trim(back, 5.55*side, -1.37, -.29, -8.35, 1.75, 1.78, .38, ivory, .085)
    elif index == 21:
        trim(front, 0, -5.24, -.53, -2.81, 1.70, 1.76, .48, ivory, .085)
    else:
        trim(front, 0, -4.51, -.54, -7.89, 2.23, 2.20, .38, ivory, .085)
        for side in (-1, 1):
            trim(back, 5.6*side, -2.9, -.52, -5.56, .88, .92, .47, ivory, .075)
    save(100+index, f'Inlaid contrast {index}')


begin(2*len(casts) + 2*len(split) + 1)
for slot, geometry in casts.items():
    shell(slot, geometry)
    # Emit the datum used by ValleySightRegistration. For a notch the
    # eye belongs on the level of the two shoulders, not at its floor.
    datum = list(geometry)
    datum[1] = round(datum[1] + (notches[slot][2] if slot in notches
                          else {10: .7, 22: .53}.get(slot, 0.)), 3)
    print('SightPair', slot, *datum)

target = repo / 'unity/Assets/Valley/Resources/ValleyGear/OpticRims.valleymesh'
if '--' in sys.argv:
    target = Path(sys.argv[sys.argv.index('--') + 1])
target.write_bytes(gzip.compress(bundle, mtime=0))
print('Pressed collar and enamel', target, len(bundle))
