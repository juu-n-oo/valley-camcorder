"""Inset returns for the four original toy scout bodies.

Run Blender -b --factory-startup -t 2 -P tools/unity/scout_inner_trim.py
Optional -- <staging output path>. Read the exact moving-panel stations
in the existing Fleet bake, without writing to or replacing the source FBX.
All positions below are in the local coordinate space of that artwork.
"""
from pathlib import Path
from math import cos, pi, sin, tau
import gzip
import struct
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import V, begin, bundle, face, finish, repo

fleet = repo / 'unity/Assets/Valley/Resources/Fleet'
# Measured at the lower painted edge and eave of the assembled enamel.
# The glass follows its original camera clearance arc. Socket depths and
# the unobserved inner side of the lining are artistic estimates.
#        base   eave   top z   tail floor  tail crown  tail base   tail top
curves = {
    3: (.752, .518, .082, -1.652, -1.487, .708, .504),
    4: (.806, .658, .316, -1.696, -1.592, .731, .608),
    5: (.774, .532, .167, -1.631, -1.298, .691, .487),
    7: (.761, .570, .203, -1.074, -1.036, .672, .561),
}
tone = (120, 120, 120)
count = 0


def emit(points, outward):
    a, b, c = points[:3]
    if (b-a).cross(c-a).dot(outward) > 0:
        points = points[::-1]
    face([(p.x, p.z, p.y) for p in points], tone)


def patch(f, us, vs, normal):
    grid = [[f(u/us, v/vs) for u in range(us+1)] for v in range(vs+1)]
    for a, b in zip(grid, grid[1:]):
        for i in range(us):
            emit([a[i], a[i+1], b[i+1], b[i]], normal)


def solid(f, us, vs, axis):
    # Smooth, rolled edge with a small step behind the visible face.
    delta = axis.normalized()
    patch(f, us, vs, -delta)
    patch(lambda u, v: f(u, v)+axis, us, vs, delta)
    for edge, segments in (
            (lambda t: f(t, 0), us), (lambda t: f(1, t), vs),
            (lambda t: f(1-t, 1), us), (lambda t: f(0, 1-t), vs)):
        c = f(.5, .5)
        for j in range(segments):
            p, q = edge(j/segments), edge((j+1)/segments)
            emit([p, q, q+axis, p+axis], (p+q)*.5-c)


def bead(f, steps, normal, wide=.008, deep=.006):
    # Elliptical compression strip. Preserve the curved front and rear
    # corners instead of joining a set of straight primitive cylinders.
    samples = [f(i/steps) for i in range(steps+1)]
    rows = []
    for j, p in enumerate(samples):
        tangent = (samples[min(steps,j+1)]-samples[max(0,j-1)]).normalized()
        u = tangent.cross(normal).normalized()
        v = u.cross(tangent).normalized()
        assert u.length > .99
        rows.append([p+wide*cos(i*tau/12)*u+deep*sin(i*tau/12)*v for i in range(12)])
    for j, (a, b) in enumerate(zip(rows, rows[1:])):
        for i in range(12):
            h = (i+1)%12
            emit([a[i], a[h], b[h], b[i]], a[i]-samples[j])
    emit(rows[0],samples[0]-samples[1])
    emit(rows[-1],samples[-1]-samples[-2])


def line(p, q, normal, wide=.008, deep=.006):
    bead(lambda t: p.lerp(q,t), 1, normal, wide, deep)


def build(slot):
    data=(fleet/f'S{slot}.bytes').read_bytes()
    size,=struct.unpack_from('<i',data)
    stations=struct.unpack_from('<10f',data,4+size)
    width, wall, sill, a, b, c, roof = stations[3:]
    low, high, nose, tail, rear, low_tail, high_tail = curves[slot]
    arch = {3:.017,4:.044,5:.012,7:.061}[slot]
    roof += arch
    lateral, up, fore = V((1,0,0)), V((0,1,0)), V((0,0,1))
    def save(i, label):
        global count
        finish(slot*100+i, f'S{slot} {label}', soften=.32, indexed=True)
        count+=1

    # The actual roof on the S3/S5 narrows considerably above the doors.
    # Keep the recessed cloth under the eaves and behind the central hatch.
    def edge(t):
        return high-.008-.014*(2*t-1)**2
    def panel(u, v, rearward=False):
        k=2*u-1
        if rearward:
            z=-1.005+(rear+(.011 if slot==7 else .063)*k*k+1.005)*v
            r=edge(0)+(high_tail-.014-edge(0))*v
        else:
            z=-.377+(nose+.377-.069*k*k)*v
            r=edge(1)-.018*v
        return V((k*r, roof-.019+.009*(1-k*k), z))
    for aft in (False, True):
        solid(lambda u,v:panel(u,v,aft),16,4,up*.010)
    for sign in (-1,1):
        solid(lambda u,v:V((sign*(.365+u*(edge(v)-.365)),roof-.019+.005*(1-u),-1.005+v*.628)),4,10,up*.010)
    save(0,'headlining')

    def rail(t):
        return low+(high-low)*(.63*t+.37*t*t)
    def flank(v):
        return low_tail+(high_tail-low_tail)*(.36*v+.64*v*v)
    def hatch(t):
        return rear+(tail-rear)*(1-t)
    def stern(side,v):
        crown=hatch(v)+.057*side*side
        return V((side*flank(v),sill-.028+v*(roof-sill+.016),crown))
    for side in (-1,1):
        line(V((side*.359,roof-.024,-1.005)),V((side*.359,roof-.024,-.377)),up,.011,.009)
        bead(lambda t: V((side*(edge(t)-.007),roof-.025,-1.005+t*.628)),12,lateral*side,.011,.009)
        # The brushed grab hoop stays on the dry side of the padded rail.
        rail_x=.36+(high-.36)*.53
        bead(lambda t: V((side*rail_x,roof-.028-.028*sin(pi*t)**.46,-.808+t*.215)),
             20,lateral*side,.011,.008)
        if slot!=7:
            bead(lambda t:stern(side,t),18,lateral*side,.016,.009)
        bead(lambda t:V((side*(rail(t)-.014),sill+(roof-sill-.021)*t,b)),18,lateral*side,.013,.008)
    for z in (-1.002,-.380):
        line(V((-.357,roof-.024,z)),V((.357,roof-.024,z)),up,.012,.008)
    save(1,'hatch binding')

    # Match the existing GlassAt() equation where hands pass the windscreen.
    def wind(k,t):
        x=k*(rail(t)-.004)
        y=sill-.045+(roof-sill+.034)*t
        h=min(1,(y-sill+.045)/(roof-arch-sill+.067))
        z=wall-.042+(nose-wall+.042)*h-.107*(x/(.8125-.061*h))**2
        return V((x,y,z))
    for side in (-1,1):
        bead(lambda t:wind(side,t),22,lateral*side,.012,.007)
    bead(lambda t:wind(2*t-1,.978),28,fore,.009,.008)
    save(2,'front seal')
    patch(lambda u,v:wind(2*u-1,v),24,20,fore)
    save(3,'windscreen')
    patch(lambda u,v:stern(2*u-1,v),24,14,-fore)
    save(4,'tailgate glass')
    # The small rear quarter is inside the original coloured pillar.
    if slot!=7:
        for sign in (-1,1):
            def quarter(u,t):
                p=stern(sign,t)
                q=V((sign*(rail(t)-.013),p.y,c+.008))
                return p.lerp(q,u)
            patch(quarter,8,16,lateral*sign)
        save(5,'fixed glass')

    # Pair of telescoping inner shutters on each side. The halves overlap
    # when open and never need to pass through the outside of the roof.
    solid(lambda u,v: V(((u-.5)*.186,-.005,(v-.5)*.614)),2,4,up*.010)
    save(6,'sliding shade')
    bead(lambda t:V((.066*cos(t*tau),-.008,.158+.027*sin(t*tau))),24,up,.007,.006)
    save(7,'recess pull')

    for seat in range(4):
        sign=1 if seat%2 else -1
        normal=lateral*sign
        start,end=(a,b) if seat<2 else (b,c)
        pivot=V((sign*(width+.026),0,start))
        def pane(u,t):
            leading=start-.011
            if seat<2:
                leading=min(leading,wind(1,t).z-.012)
            return V((sign*(rail(t)+.009*sin(pi*u)*sin(pi*t)),
                      sill-.026+t*(roof-sill+.008),
                      leading+(end+.012-leading)*u))-pivot
        for rearward in (0,1):
            bead(lambda t:pane(rearward,t),24,normal,.011,.008)
        bead(lambda u:pane(u,1),12,normal,.011,.008)
        bead(lambda u:pane(u,0),12,normal,.011,.010)
        save(20+seat*3,f'sash {seat}')
        # A recessed card below the shelf closes the inner gap without
        # placing a second handle or a black bar on the textured door skin.
        def card(u,v):
            return V((sign*(width-.031+.005*sin(pi*u)),1.008+(sill-1.036)*v,
                     start-.021-(start-end-.041)*u))-pivot
        if slot in (3,4) and seat>=2:
            # The short rear door wraps around a wheel housing. A full
            # rectangular pad hangs down into the tyre on the S3 and S4.
            axle, radius=stations[1], stations[2]
            def lower(z):
                inset=radius+.062
                arch=radius+max(0.,inset*inset-(z-axle)**2)**.5
                return .5*(.477+arch+((arch-.477)**2+.021**2)**.5)
            def trim(u,v,soft=False):
                s=.071+.858*u if soft else u
                z=start-.021-(start-end-.041)*s
                x=width-(.039 if slot==3 else .023)
                if soft:
                    x-=.012+.005*sin(pi*u)*sin(pi*v)
                    y0,y1=max(.627,lower(z)+.032),min(1.051,sill-.054)
                else:
                    x+=.004*sin(pi*u)*sin(pi*v)
                    y0,y1=lower(z),sill-.028
                return V((sign*x,y0+(y1-y0)*v,z))-pivot
            solid(lambda u,v:trim(u,v,True),40,7,normal*.023)
            save(6+seat,f'arch cushion {seat}')
            solid(trim,48,7,normal*.027)
            bead(lambda u:trim(u,0),48,normal,.008,.008)
            bead(lambda u:trim(u,1),16,normal,.011,.010)
        else:
            solid(card,12,3,normal*.018)
            bead(lambda u:card(u,1),12,normal,.011,.010)
        save(21+seat*3,f'weatherstrip {seat}')
        patch(pane,16,20,normal)
        save(22+seat*3,f'glass {seat}')


begin(0)
for model in curves:
    build(model)
struct.pack_into('<i',bundle,4,count)
target=fleet/'ScoutSeals.valleymesh'
if '--' in sys.argv:
    target=Path(sys.argv[sys.argv.index('--')+1])
target.write_bytes(gzip.compress(bundle,mtime=0))
print('Scout lining',count,'groups',len(bundle),target)
