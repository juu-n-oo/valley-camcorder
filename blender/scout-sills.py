"""Blender bake for the curved upper crash pads on S3, S4, S5 and S7.

Reads donor stations from the game. The windscreen matches ValleyCoachwork
DoorTrim / front.Glass. Does not rewrite the original UV atlas or vehicle.
Run blender -b --factory-startup -P blender/scout-sills.py [-- output].
"""
import bpy
import bmesh
import math
import runpy
import struct
import sys
from pathlib import Path
from mathutils import Vector


root = Path(__file__).resolve().parent
fleet = root.parent / "unity/Assets/Valley/Resources/Fleet"
output = Path(sys.argv[sys.argv.index("--")+1]) if "--" in sys.argv else fleet / "Cowls.valleymesh"
kit = runpy.run_path(str(root / "hwayang-near-canopy.py"))


class Group(kit["Geometry"]):
    def rail(self, span, shape, close=True):
        n = len(shape)
        first = len(self.vertices)
        for j, frame in enumerate(span):
            for i, (y,z) in enumerate(shape):
                x1,y1,z1 = frame(y,z)
                idx = self.vertex(Vector((x1, y1, -z1)), (i/n,j/max(1,len(span)-1)), (1,1,1))
                if j:
                    k = idx + (1 if i<n-1 else 1-n)
                    self.faces.append((idx-n,k-n,k,idx))
        if close:
            end = first+(len(span)-1)*n
            self.faces.append(tuple(range(first,first+n))[::-1])
            self.faces.append(tuple(range(end,end+n)))

    def tube(self,path,radius,n=9,flatten=1.0):
        def turn(i,p):
            tangent = (path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
            seed = Vector((0,1,0)) if abs(tangent.y)<.91 else Vector((1,0,0))
            one=tangent.cross(seed).normalized()
            two=one.cross(tangent)
            r=radius[i] if isinstance(radius,list) else radius
            return lambda u,v: p + one*(u*r) + two*(r*v*flatten)
        a=[i*math.tau/n for i in range(n)]
        self.rail([turn(i,p) for i,p in enumerate(path)],[(math.cos(t),math.sin(t)) for t in a])

    def finish(self):
        bm=bmesh.new()
        pts=[bm.verts.new(v) for v in self.vertices]
        for f in self.faces:
            bm.faces.new([pts[i] for i in f])
        bm.verts.index_update()
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        assert all(e.is_manifold for e in bm.edges)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        assert all(f.calc_area()>1e-10 for f in bm.faces)
        self.faces=[tuple(v.index for v in f.verts) for f in bm.faces]
        bm.free()


def kick_panel(stations, beam, deck, rubber, vinyl):
    """Follow S3's hinge return down to the threshold on each side.

    All distances here are in the unscaled shell. The reveal stops on
    the fixed side of the hinge. Its lip is inset beyond the crank path.
    The three forms are folded into existing cowl parts and materials.
    """
    jamb = stations[6]
    flank = stations[3] - .042
    for side in (-1, 1):
        # Follow the sill and tucked-in upper corner of the dashboard.
        # The concave edge leaves the moving door's lower pull clear.
        def section(h, inset, drift):
            return lambda x,z: (side*(flank + x - inset), h, jamb+z+drift)
        shell = [(-.015,.000),(-.013,-.016),(-.008,-.025),
                 (.001,-.029),(.008,-.024),(.012,-.012),
                 (.012,beam-jamb+.075),(-.063,beam-jamb+.075),
                 (-.063,beam-jamb-.064),(-.056,.130),(-.039,.087),
                 (-.025,.050)]
        vinyl.rail([section(.365,.012,.033), section(.392,.006,.020),
                    section(.458,0,0), section(.533,0,0),
                    section(deck-.121,0,0), section(deck-.042,.004,.003),
                    section(deck+.018,.016,.026)], shell)
        lip = [Vector((side*(flank-.011-u),h,jamb-.020+w))
               for h,u,w in [(.411,.003,.013),(.445,.001,.003),
                              (.472,0,0),(.846,0,0),
                              (deck-.042,.004,.003),
                              (deck+.012,.016,.025)]]
        rubber.tube(lip,.0046,8,.84)


def cowl(design):
    with (fleet/f"S{design}.bytes").open("rb") as f:
        f.seek(4+struct.unpack("<i",f.read(4))[0])
        stations=struct.unpack("<10f",f.read(40))
    sill,base,roof=stations[5],stations[4],stations[9]
    top={3:.082,4:.316,5:.167,7:.203}[design]
    deck=max(1,min(1.155,sill-.087))
    beam=max(.696,min(.82,base-.014))
    rubber,vinyl,brushed=Group(),Group(),Group()
    def glass(x,v,offset=0):
        y=sill-.045+v*(roof+.022-(sill-.045))
        z=(base-.042)*(1-v)+top*v-.107*(2*x/(1.625-.122*v))**2
        return Vector((x,y,z+offset))
    def support(x):
        d=glass(x,0).z
        front=min(beam-.092,d-.038)
        # Bottom face laps the moulded dash, the top lip follows the curved seal.
        # Fraction along the section is kept independent of model height.
        return lambda u,v:(x,deck+.018+(sill+.008-deck-.018)*u,front+(d+.059-front)*v)
    xgrid=[i*.785/30 for i in range(-30,31)]
    vinyl.rail([support(x) for x in xgrid],[(0,.074),(.08,.00),(.17,.00),
        (.63,.22),(.90,.40),(.988,.52),(1,.76),(.97,.95),(.88,1),(.05,1),(0,.93)])
    rubber.tube([glass(x,.080 if design!=4 else .069,-.004) for x in xgrid],
        [.008 if abs(x)>.78 else .016 for x in xgrid],12,.81)
    # Seated pivot boots, folded stems and flexible blade with two spring clips.
    for side in [-1,1]:
        def point(x,t,d):
            return glass(x*side,t,d)
        rubber.tube([point(.592,u,d) for u,d in [(.015,.075),(.074,.058),(.106,.031),(.11,.023)]],
                    [.033,.036,.032,.026],14)
        brushed.tube([point(.592,.11,.031),point(.592,.112,.015)],[.019,.016],8)
        rubber.tube([point(x,t,d) for x,t,d in [
            (.59,.118,.031),(.565,.126,.037),(.42,.142,.042),(.33,.153,.032)]],
            [.018,.014,.0105,.0105],10,.62)
        def blade(x,offset):
            return point(x,.167-.038*x,offset)
        rubber.tube([blade(x*.58/14+.037,.012) for x in range(15)],.010,10,.78)
        rubber.tube([blade(x*.58/14+.037,.003) for x in range(15)],.0048,6,.62)
        rubber.tube([blade(.185,.012),blade(.218,.026),blade(.328,.033),
                     blade(.436,.026),blade(.47,.012)],[.006,.007,.008,.007,.006],8,.83)
        for x in [.185,.47]:
            brushed.tube([blade(x-.009,.014),blade(x+.009,.014)],.011,8,.85)
        # Ribbed defroster inlet, curved to the local lip rather than a flat strip.
        for i in range(7):
            x=side*(.157+i*.031)
            p1,p2=Vector(support(x)(.39,.098)),Vector(support(x)(.68,.23))
            rubber.tube([p1,p2],.005,6)
    if design == 3:
        kick_panel(stations, beam, deck, rubber, vinyl)
    for g in [rubber,vinyl,brushed]:
        g.finish()
    print("SCOUT COWL",design,"deck",round(deck,3),"sill",round(sill,3))
    return [(design*10+i,0,g) for i,g in enumerate([rubber,vinyl,brushed])]


bpy.ops.wm.read_factory_settings(use_empty=True)
kit["export_groups"](output,[pair for d in [3,4,5,7] for pair in cowl(d)])
