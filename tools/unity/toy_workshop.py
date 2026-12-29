"""Hand-applied paper badges and mould details on the three toy shells.
Called by toy_sight_marks.py in Blender. Measurements are in the unscaled
shell space of the original model. The mesh shares the shell's lit material
and joins its sight pieces in one draw. No timing or interaction landmarks.
"""
from math import cos, sin, tau, hypot
from heritage_mesh import face

PAPER = (164, 155, 128)
EDGE = (126, 109, 85)
PRINT = (27, 27, 44)
YELLOW = (206, 147, 38)
HEAT = (183, 63, 29)
CYAN = (62, 149, 158)
WHITE = (175, 170, 152)


def rect(x, y, w, h, clip=0):
    a, b, l, r = y - h/2, y + h/2, x - w/2, x + w/2
    if not clip:
        return [(l, a), (r, a), (r, b), (l, b)]
    return [(l+clip, a), (r-clip, a), (r, a+clip), (r, b-clip),
            (r-clip, b), (l+clip, b), (l, b-clip), (l, a+clip)]


def disk(x, y, r, n=14):
    return [(x+r*cos(i*tau/n), y+r*sin(i*tau/n)) for i in range(n)]


def pairs(poly):
    return zip(poly, poly[1:] + poly[:1])


def strip(a, b, size, tip=None):
    ux, uy = b[0]-a[0], b[1]-a[1]
    k = .5 / hypot(ux, uy)
    nx, ny = -uy*k, ux*k
    end = size if tip is None else tip
    return [(a[0]-nx*size, a[1]-ny*size), (b[0]-nx*end, b[1]-ny*end),
            (b[0]+nx*end, b[1]+ny*end), (a[0]+nx*size, a[1]+ny*size)]


def area(poly):
    return sum(x*b-y*a for (x, y), (a, b) in pairs(poly))*.5


def publish(vertices, color):
    face([tuple(v*.001 for v in p) for p in vertices], color)


class Surface:
    def __init__(self, x, depth, up, side=False, skew=0):
        self.x, self.depth, self.up = x, depth, up
        self.hand = (-1 if x < 0 else 1) if side else 0
        self.c, self.s = cos(skew), sin(skew)

    def point(self, x, y, h):
        u, v = x*self.c-y*self.s, y*self.c+x*self.s
        if self.hand:
            return self.x+self.hand*h, self.depth+self.hand*u, self.up+v
        return self.x+u, self.depth+v, self.up+h

    def plane(self, poly, pigment, height):
        if area(poly) < 0:
            poly = poly[::-1]
        publish([self.point(x, y, height) for x, y in poly], pigment)

    def foot(self, poly, color, height, bottom=-.45):
        if area(poly) < 0:
            poly = poly[::-1]
        self.plane(poly, color, height)
        for a, b in pairs(poly):
            publish([self.point(*a, bottom), self.point(*b, bottom),
                     self.point(*b, height), self.point(*a, height)], color)


class Paper:
    """Split the card and its ink on the same crease. Show the dull back of
    the lifted corner, a narrow yellowed edge, and the patch of old glue."""
    def __init__(self, mount, w, h, lift, base=PAPER, card=2.8):
        self.mount = mount
        self.cut = (w+h)/2-lift
        self.slope = .315 if lift else 0
        outline = rect(0, 0, w, h, card)
        mount.foot(outline, (60, 49, 41), .32)
        self.draw(outline, base, .92)
        for part in self.split(outline):
            publish([self.point(p, .26) for p in reversed(part)], EDGE)
            for a, b in pairs(part):
                if abs(sum(a)-self.cut)+abs(sum(b)-self.cut) < .001:
                    continue
                publish([self.point(a, .26), self.point(b, .26),
                         self.point(b, .92), self.point(a, .92)], EDGE)

    def split(self, poly):
        if max(sum(p) for p in poly) <= self.cut+.0001:
            yield poly
            return
        for direction in (-1, 1):
            out = []
            for a, b in pairs(poly):
                v, w = (sum(a)-self.cut)*direction, (sum(b)-self.cut)*direction
                if v >= 0:
                    out.append(a)
                if v*w < 0:
                    t = v/(v-w)
                    out.append((a[0]+(b[0]-a[0])*t, a[1]+(b[1]-a[1])*t))
            if len(out) > 2 and abs(area(out)) > .02:
                yield out

    def point(self, p, h):
        lift = max(0, sum(p)-self.cut)*self.slope
        return self.mount.point(*p, h+lift)

    def draw(self, poly, color, h=1.14):
        if area(poly) < 0:
            poly = poly[::-1]
        for part in self.split(poly):
            publish([self.point(p, h) for p in part], color)


def fastener(mount, radius, rim, insert, slot):
    # Ring, seat, chamfered stamped disc. The cross is low contrast even in sun.
    rings = [(-.56, 1), (.63, .99), (1.17, .81), (.57, .68), (1.43, .57)]
    faces = [rim, rim, (30, 28, 30), (67, 64, 61)]
    def roundel(z, r):
        return [mount.point(x, y, z) for x,y in disk(0, 0, r*radius, 12)]
    for a, b, ink in zip(rings, rings[1:], faces):
        lo, hi = roundel(*a), roundel(*b)
        for (p, q), (r, s) in zip(pairs(lo), pairs(hi)):
            publish([p, q, s, r], ink)
    publish(roundel(*rings[-1]), insert)
    if slot:
        r, n = .42*radius, .103*radius
        cross = [(n,r),(-n,r),(-n,n),(-r,n),(-r,-n),(-n,-n),(-n,-r),
                 (n,-r),(n,-n),(r,-n),(r,n),(n,n)]
        mount.plane(cross, (31, 31, 31), 1.65)


def scratch(mount, a, b, shade, shine, size=1.7):
    mount.plane(strip(a, b, size, .25), shade, .19)
    shift = .69*size
    mount.plane(strip((a[0],a[1]+shift), (b[0]-1,b[1]+shift), .5*size, .19), shine, .38)


def arrow(x, y, w, h):
    return [(x-w/2,y-h/2), (x+w*.09,y-h/2), (x+w/2,y),
            (x+w*.09,y+h/2), (x-w/2,y+h/2), (x-w*.09,y)]


def racing():
    # A race bib on the near flat. Ink breaks just before the crooked crease.
    sheet = Paper(Surface(-68, 142, 15, True, -.018), 228, 64, 23, YELLOW, 5)
    sheet.draw([(-108,-26), (25,-26), (44,26), (-89,26)], PRINT)
    for x in (-51, -14):
        outer = [(u+.235*v,v) for u,v in rect(x,0,31,43,7)]
        inner = [(u+.235*v,v) for u,v in rect(x,0,11,25,3)]
        sheet.draw(outer, WHITE, 1.34)
        sheet.draw(inner, PRINT, 1.56)
    for i, tint in enumerate((HEAT, PRINT, PRINT)):
        # From this face the rails point left.
        sheet.draw([(-u,v) for u,v in arrow(-49-21*i,0,23,43)], tint)
    sheet.draw(strip((-95,-24),(-87,-18),1.6,.4), EDGE, 1.55)
    sheet.draw(strip((-90,-24),(-83,-20),1.1,.38), PAPER, 1.57)
    sheet.draw(strip((78,-16),(86,8),1.35,.28), PAPER, 1.72)
    # A worn length of checked tape running over the lid, with two open ends.
    cap = Paper(Surface(-5, 178, 79, False, .012), 69, 201, 18, (158, 133, 72), 2)
    cap.draw(rect(-23,0,11,193), HEAT)
    cap.draw(rect(6,0,39,193), PRINT)
    for row in range(3):
        for column in range(3):
            if (row+column)%2 == 0:
                cap.draw(rect(-6+12*column,64+12*row,12,12), WHITE, 1.38)
    for i in range(3):
        cap.draw([(-y+6,x) for x,y in arrow(-27+22*i,0,24,32)], YELLOW, 1.38)
    cap.draw(rect(6,-78,32,6), WHITE, 1.38)
    cap.draw(rect(6,-66,32,4), HEAT, 1.38)
    cap.draw(strip((7,-75),(17,-60),2.1,.43), (127,113,91), 1.62)
    cap.draw(strip((11,-73),(18,-62),1,.32), (158,134,97), 1.81)
    # Opposite side leaves the round moving control clear.
    other = Surface(68, 68, 19, True, .006)
    for i in range(3):
        other.foot(arrow(-33+31*i,0,34,40), (146,103,42) if i else (134,63,35), .73)
    for x in (-68,68):
        for z, angle in ((-77,.22),(446,-.61)):
            fastener(Surface(x,z,36,True,angle), 10.3, (61,54,74), (91,83,72), True)
        # Injection join broken by a slightly proud narrow bead.
        seam = Surface(x, 382, 12, True)
        seam.foot(rect(0,0,2.6,96), (58,48,63), .34)
        seam.foot(rect(2.1,0,1.5,96), (94,83,111), .61)
    fastener(Surface(42, 433, 79), 9, (72,65,85), (81,72,94), False)
    scratch(Surface(0, 380, 79), (-42,-14), (-13,6), (71,64,82), (116,106,127))
    scratch(Surface(0, 380, 79), (-44,-11), (-26,1), (72,65,85), (107,95,117), 1.12)


def motor():
    # A newer shell. A two-colour flash and small dashed race track below
    # the switch, deliberately clear of both the transparent tray and hinge.
    red = (178, 64, 27)
    base = (42, 87, 35)
    rear = (61, 110, 41)
    sheet = Paper(Surface(-74.5, 539, 11, True, .016), 154, 40, 9, (163,162,121), 3)
    sheet.draw(rect(2,-5,136,4), base)
    sheet.draw(rect(2,5,136,4), red)
    sheet.draw(disk(-17,0,17), base, 1.34)
    sheet.draw(disk(-17,0,15), (182,154,57), 1.51)
    bolt = [(-19,13),(-10,13),(-17,3),(-8,3),(-23,-14),(-18,-3),(-25,-3)]
    sheet.draw(bolt, red, 1.73)
    for col in range(4):
        sheet.draw(rect(18+12*col,-5,5,4.4), PAPER, 1.33)
    # A moulded switch arrow and two recessed speed marks.
    for x in (-74.5, 74.5):
        for z, a in ((455,.67),(612,-.11)):
            fastener(Surface(x,z,81,True,a), 7.5, rear, (107,101,76), True)
        m = Surface(x,530,80,True)
        for i in range(2):
            chevron = [(u*m.hand, v) for u, v in arrow(-14+29*i,0,24,16)]
            m.foot(chevron, (92,137,58) if i else (62,106,40), .78)
    m = Surface(74.5,516,10,True)
    for i in range(4):
        m.foot(rect(i*17,0,6,28,1.5), rear if i==3 else (96,140,58), .85)
    # A palm-sized strip on top sits under the sight tangent.
    top = Paper(Surface(-40,586,109.5,False,.013), 27,56,0,(178,148,73),2)
    top.draw(rect(0,-7,19,32), base)
    top.draw([(-y,x) for x,y in arrow(-7,0,24,14)], WHITE, 1.36)
    fastener(Surface(43,604,109.5), 7.2, rear, (72,119,43), False)


def sky():
    # A dark sticker resembles the school stationery sold alongside marbles.
    # The three beads have offset warm, green and blue silk-screen highlights.
    navy = (27,34,55)
    mint = (87,151,140)
    dusk = (43,64,93)
    badge = Paper(Surface(-68.5,785,67,True,-.011), 239,58,20, (107,149,157),5)
    badge.draw(rect(0,0,232,50,4), navy)
    for i, tone in enumerate(((92,121,178), HEAT, mint)):
        x, y, r = [(-56,-2,16.7),(-10,5,11),(28,-3,7.1)][i]
        badge.draw(disk(x,y,r), tone, 1.34)
        badge.draw(disk(x-r*.24,y+r*.29,r*.56), YELLOW if i==1 else CYAN, 1.53)
        badge.draw(disk(x-r*.33,y+r*.44,r*.21,8), WHITE, 1.73)
    badge.draw(strip((-89,-17),(-26,12),3.1,.89), WHITE, 1.91)
    badge.draw(strip((47,-1),(99,5),2.3,.37), mint, 1.36)
    for x,y,r in ((-100,13,6),(67,-13,5.2),(92,12,5.3),(7,-13,3)):
        badge.draw([(x-r,y),(x-r*.2,y-r*.2),(x,y-r*1.45),(x+r*.2,y-r*.2),
                    (x+r,y),(x+r*.2,y+r*.2),(x,y+r*1.45),(x-r*.2,y+r*.2)], WHITE, 1.44)
    # Top badge: hand-cut corners and a crooked orbit, outside the rear dots.
    lid = Paper(Surface(-5,150,119,False,-.039), 77,70,16, (145,158,151),9)
    lid.draw(rect(0,0,70,63,7), dusk)
    lid.draw(disk(-2,1,20,20), CYAN, 1.33)
    lid.draw(disk(-8,7,11,16), mint, 1.53)
    lid.draw(disk(-11,10,4,10), WHITE, 1.73)
    lid.draw(strip((-31,-11),(31,13),4.8,1.4), YELLOW, 1.95)
    lid.draw(disk(20,-19,4,8), PAPER, 1.36)
    for x in (-68.5,68.5):
        for z,a in ((625,.55),(944,.14)):
            fastener(Surface(x,z,78,True,a), 10, (32,36,43), (82,82,78), True)
    for x in (-69,69):
        m = Surface(x,412,65,True)
        for i in range(3):
            m.foot(rect(-28+i*28,0,7,38,2), (38,41,53) if i else (62,65,76), .57)
    m = Surface(68.5,800,66,True)
    for i in range(3):
        m.foot(arrow(-40+i*39,0,36,39), (59,87,105), .72)
    for x in (-48,48):
        fastener(Surface(x,37,104), 8.7, (39,42,50), (50,54,67), False)
    scratch(Surface(0,54,104), (-17,-6), (11,8), (39,41,48), (72,74,84), 1.38)
    scratch(Surface(0,54,104), (-4,-3), (4,5), (39,41,48), (67,69,81), 1.12)


def trim(model):
    {1:racing, 2:motor, 3:sky}[model]()

