"""Blender understorey for Hwayang, authored at the live tree and terrain anchors.

blender -b --factory-startup --python-exit-code 1 -P blender/woodland.py
Optional after -- are the site bundle, output path and canopy library override.
Coordinates in the authoring helpers are game metres (Y up). UV.x below zero
is a separate surface region for bark, litter and the rachis in mixed batches.
"""
import gzip
import math
from pathlib import Path
from random import Random
import runpy
import struct
import sys
import bpy
from mathutils import Vector
from mathutils.kdtree import KDTree

root = Path(__file__).resolve().parent
assets = root.parent / "unity/Assets/Valley/Resources"
args = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
sites = Path(args[0]) if args else assets / "HwayangSites.valleymesh"
output = Path(args[1]) if len(args)>1 else assets / "HwayangWoodland.valleymesh"
kit = runpy.run_path(args[2] if len(args)>2 else str(root / "hwayang-near-canopy.py"))
up = kit['UP']
tau = math.tau


def radial(a):
    return Vector((math.cos(a), 0, math.sin(a)))


class Sprig(kit["Geometry"]):
    def shaft(self, path, radii, pigment=(.48, .366, .21)):
        start = len(self.uv)
        self.twig(path, radii, pigment)
        for i in range(start, len(self.uv)):
            u, v = self.uv[i]
            self.uv[i] = (-2 + .6 * u, v)

    def lance(self, base, blade, span, colour, curl=.08):
        # Four triangles fold away from the vein. The tip and the petiole
        # stay pinned even on the abbreviated tier.
        across = blade.cross(up).normalized() * span
        shoulder = base + blade * .46 + up * (blade.length * curl)
        tip = base + blade
        vertices = [(base, (.5, 0)), (shoulder - across, (0, .46)),
                    (shoulder, (.5, .46)), (shoulder + across, (1, .46)), (tip, (.5, 1))]
        first, left, mid, right, last = [self.vertex(p, uv, colour) for p, uv in vertices]
        self.faces.extend([(first, left, mid), (first, mid, right),
                           (mid, left, last), (mid, last, right)])


def coppice(variant, coarse):
    g = Sprig(transition=True)
    r = Random(6018 + variant * 149)
    count = [7, 6, 8][variant]
    # Local y = -.5 is ground. Continue the stems below the collar on grades.
    for i in range(count):
        az = i * 2.399963 + r.uniform(-.32, .32)
        h = r.uniform(.46, .94)
        reach = r.uniform(.12, .43) * (1.20 - h * .46)
        axis = radial(az)
        side = radial(az + .5 * math.pi)
        bow = r.uniform(-.087, .087)
        collar = axis * .048 - up * .52
        def cane(t):
            return collar + axis * (reach * t ** .76) + up * (h * t) + side * (math.sin(4*t)*bow)
        spine = [cane(j/5) for j in range(6)]
        g.shaft(spine, (.014, .011, .008, .005, .003, .0012))
        # End the occasional naturally snapped leader at a fork without a fan.
        for j in range(2, 6):
            sign = 1 if j%2==0 else -1
            branch = axis * r.uniform(.04, .13) + side * sign * r.uniform(.066, .187) + up * r.uniform(.024, .12)
            p = spine[j]
            tip = p + branch
            dead = (i*9+j*5+variant)%19 == 0
            g.shaft([p,tip], (.0044,.00085), (.56,.49,.25) if not dead else (.64,.44,.31))
            if dead:
                continue
            for k in range(4):
                root = p.lerp(tip, (k+1)/4)
                aim = (branch.normalized() * .68 + radial(az + (1 if k%2 else -1)*1.53) * r.uniform(.4,1)
                       + up * r.uniform(-.71,.31)).normalized()
                stem = root + aim*.015
                length = r.uniform(.068, .138) * (1 if variant!=2 else .80)
                span = length*r.uniform(.46,.76)
                phase, roll = r.random()*tau, r.uniform(-.93,.98)
                t = r.uniform(.87,1.24) * (.85+.035*j)
                colour = ((t*.87,t*1.04,t*.63), (t*1.08,t,t*.78), (t*.87,t,t*1.06))[variant]
                if coarse:
                    if k in (1,3):
                        g.lance(root, aim*(length*1.38+.015), span*.72, colour)
                    continue
                g.shaft([root,stem],(.00118,.00064), (.52,.58,.25))
                g.leaf(stem,aim,roll,length,span,colour,phase)
    return g


def feather():
    g=Sprig(transition=True)
    r=Random(8127)
    for blade in range(9):
        az=blade*2.39996+r.uniform(-.24,.24)
        direction, side=radial(az),radial(az+math.pi/2)
        length=r.uniform(.235,.49)
        rise=r.uniform(.28,.61)
        curl=r.uniform(.20,.53)
        def rachis(t):
            return direction * (length*t**1.52) + up * (rise*(t-curl*t*t)-.045)
        points=[rachis(j/8) for j in range(9)]
        g.shaft(points, [.0051 - .00056*k for k in range(9)],(.58,.68,.28))
        for j in range(3,23):
            t=j/23
            k=int(8*t)
            root=points[k].lerp(points[k+1],t*8-k)
            v=(direction*(.31+t*.39)+up*(.43-t*.38)+side*(1 if j%2 else -1)).normalized()
            size=(.024+.089*math.sin(t*math.pi)**.83)*(1.2-.59*t)
            shade=(.86+.25*t)*r.uniform(.8,1.09)
            g.lance(root,v*size,.005+size*.079,(shade*.89,shade*1.12,shade*.67))
    return g


def turf():
    g=Sprig(transition=True)
    r=Random(8555)
    for group in range(7):
        origin=radial(group*2.43)*r.uniform(.03,.31)-up*.045
        for i in range(8):
            heading=radial(r.random()*tau)*r.uniform(.38,1.43)+up
            g.leaf(origin, heading, r.uniform(-1.18,1.18),r.uniform(.115,.34),
                   r.uniform(.009,.021),(.98,1.03,.51),r.random()*tau)
    # Branch fall and curled, browning leaves. They follow the terrain basis.
    for j in range(4):
        p=radial(r.random()*tau)*r.uniform(.10,.22)+up*.009
        d=radial(r.random()*tau)*r.uniform(.095,.21)
        q=p+d+up*.006
        g.shaft([p,q,q+d*.84+radial(j)*.071],(.009,.007,.002))
        g.shaft([q,q+radial(j*2.4)*.112],(.0038,.0016))
    for i in range(16):
        p=radial(r.random()*tau)*r.uniform(.06,.37) + up*.015
        start=len(g.uv)
        g.leaf(p,radial(i*2.4), r.uniform(-.31,.31),r.uniform(.073,.152),
               r.uniform(.035,.063),r.choice([(.68,.51,.32),(.74,.64,.38),(.38,.25,.16)]),r.random()*tau)
        for j in range(start,len(g.uv)):
            x,y=g.uv[j]
            g.uv[j]=(-4+x,y)
    return g


def arching_fern():
    """A loose shuttlecock silhouette; no horizontal leaf cards.
    Keep the thin rhachis under the actual leaflets on every bend."""
    g=Sprig(transition=True)
    r=Random(90072)
    for blade in range(11):
        angle=blade*2.39996+r.uniform(-.3,.3)
        axis=radial(angle)
        across=radial(angle+math.pi/2)
        # Old outer fronds bow down. Two shorter, less divided fresh fronds
        # stand through the centre. Width and length are correlated.
        adult=blade<9
        length=r.uniform(.41,.71) if adult else r.uniform(.09,.19)
        rise=r.uniform(.35,.59) if adult else r.uniform(.51,.76)
        root=axis*r.uniform(.007,.048)-up*.035
        curl=r.uniform(.51,1.23) if adult else .2
        twist=r.uniform(-1,1)
        def station(t):
            y=rise*(t*1.85-(.46+.62*curl)*t*t)
            return root+axis*(length*t**1.51)+up*y+across*(.058*t*t*twist)
        path=[station(j/10) for j in range(11)]
        g.shaft(path,[.0069-.000621*k for k in range(11)],(.57,.62,.26))
        pairs=14 if adult else 9
        for row in range(pairs):
            for side in (-1,1):
                t=.213+(row+(.38 if side>0 else 0))*(.775/pairs)
                a=int(t*10)
                at=path[a].lerp(path[a+1],t*10-a)
                width=math.sin(math.pi*t)**.76*(1.51-.92*t)
                span=(.027+.113*width)*(.99 if adult else .64)
                direction=across*side+axis*(.23+.58*t)+up*(.25-.21*t+twist*side*.12)
                value=(.73+.39*t)*r.uniform(.81,1.07)
                g.lance(at,direction.normalized()*span,.0068+.0134*width,
                        (.68*value,1.027*value,.462*value),curl=.164)
        g.lance(path[-2],path[-1]-path[-2],.012,(.81,1.11,.431))
    return g


def wood_floor(wet):
    """Clusters of fallen blades, a sedge skirt and broad blades underneath.
    Surface triangles are fitted to the instance's local terrain frame."""
    g=Sprig(transition=True)
    r=Random(673 if wet else 29173)
    for n in range(11 if wet else 8):
        anchor=radial(n*2.3999)*r.uniform(.071,.539)-up*.027
        heading=r.random()*tau
        h=r.uniform(.14,.34) if wet else r.uniform(.082,.203)
        tint=r.uniform(.8,1.14)
        for i in range(5 if wet else 4):
            spin=heading+i*2.38+r.random()*.15
            ax=radial(spin)
            cross=radial(spin+math.pi*.5)
            height=h*r.uniform(.77,1.2)
            sep=r.uniform(.041,.188)
            tilt=r.uniform(.25,.56)
            leaf=(.89*tint,1.02*tint,.42*tint) if wet else (1.22*tint,.94*tint,.41*tint)
            # Four facets following a bent midline and pitched edges.
            start=g.vertex(anchor,(.5,0),tuple(x*.53 for x in leaf))
            prev=None
            for t in (.41,.74):
                center=anchor+ax*sep*t**1.45+up*height*t*(1.33-tilt*t)
                spread=(.033 if wet else .013)*(1.42-t)
                a=g.vertex(center-cross*spread,(0,t),leaf)
                b=g.vertex(center+cross*spread+up*.009,(1,t),leaf)
                if prev is None:g.faces.append((start,a,b))
                else:
                    l,m=prev
                    g.faces.extend(((l,a,m),(m,a,b)))
                prev=(a,b)
            tip=g.vertex(anchor+ax*sep+up*height*(1.33-tilt),(.5,1),tuple(x*1.16 for x in leaf))
            g.faces.append((*prev,tip))
    for i in range(24):
        p=radial(i*2.399)*r.uniform(.036,.57)+up*r.uniform(.008,.027)
        start=len(g.uv)
        v=r.uniform(.09,.158)
        g.lance(p,radial(r.random()*tau)*v,v*.353,r.choice([(.77,.56,.33),(.82,.67,.41),(.52,.32,.174),(.64,.56,.27)]),
                curl=r.uniform(.06,.18))
        for j in range(start,len(g.uv)):
            u,t=g.uv[j]
            g.uv[j]=(u-4,t)
    for j in range(4):
        spin=r.random()*tau
        p=radial(r.random()*tau)*.26+up*.009
        axis=radial(spin)
        tip=p+axis*r.uniform(.136,.245)
        g.shaft([p,tip,tip+radial(spin+.33)*.137],(.013,.009,.005),(.55,.38,.24))
        g.shaft([tip,tip+radial(spin-.69)*.089],(.006,.002),(.46,.34,.16))
    return g


def forest_anchors(path):
    # Position reconstruction uses only our own exported Blender mesh. The
    # first corner of each old quad was the exact branch terminus. Preserve
    # the aim/cover envelope and attachment of each of the nine habits.
    with gzip.open(path,"rb") as file:
        magic, count = struct.unpack("<4si",file.read(8))
        assert magic==b"VCM1" and count>=95
        wood, tips={},{}
        for _ in range(count):
            key, mat, n, indices, size=struct.unpack("<5i",file.read(20))
            data=file.read(n*29)
            faces=file.read(indices*size)
            if not 77<=key<=94:
                continue
            vertices=[Vector(struct.unpack_from("<3f",data,k*29)) for k in range(n)]
            if key<86:
                kd=KDTree(n)
                for i,p in enumerate(vertices):
                    kd.insert(p,i)
                kd.balance()
                wood[key-77]=kd
            else:
                # Ignore colour/normal seams. A branch tip is the only point
                # shared by a whole rosette, even when triangulation differs.
                shared={}
                for idx, in struct.iter_unpack("<I" if size==4 else "<H",faces):
                    p=tuple(vertices[idx])
                    shared[p]=shared.get(p,0)+1
                tips[key-86]=[Vector(p) for p,c in shared.items() if c>=7]
                assert 6<=len(tips[key-86])<=60, (key,len(tips[key-86]))
        return wood,tips


def boughs(variant, kd, tips):
    g=Sprig(transition=True)
    r=Random(78171+variant*197)
    # Join every fork from the near crown to the actual exported trunk.
    # In older sets the outer shoots could start well clear of the wood.
    for fork,tip in kit["anchor_forks"](variant%3):
        at,_,dist=kd.find(fork)
        if dist>.0002:
            elbow=at.lerp(fork,.54)+up*.015
            g.shaft([at,elbow,fork],(.0058,.0043,.0027))
        g.shaft([fork,tip],(.0035,.00065))
    gap=0.
    for i,root in enumerate(tips):
        base,_,d=kd.find(root)
        gap=max(d,gap)
        if d>.00015:
            g.shaft([base,root],(.00112,.00051))
        az=r.random()*tau
        axis=radial(az)
        # Four folded sprays on each of the old flat fans. Alternate the
        # phyllotaxy, allowing an occasional dead terminal branch.
        for j in range(3):
            v=radial(az+j*2.369+r.uniform(-.31,.31))
            side=v.cross(up).normalized()
            pos=root+v*r.uniform(.018,.032)+up*r.uniform(-.016,.032)
            g.shaft([root,pos],(.00091,.00021))
            if j==2 and (i+variant)%6==0:
                continue
            for k in range(4):
                centre=root.lerp(pos,.37+.21*k)
                direction=(v*.76+side*(1 if k%2==1 else -1)+up*r.uniform(-.86,.61)).normalized()
                tone=r.uniform(.79,1.12)
                size=r.uniform(.0082,.0175)
                palette=(tone*.97,tone*1.07,tone*.81)
                if k==3:
                    g.leaf(centre,direction,r.uniform(-.76,.87),size,size*.68,palette,az+j)
                else:
                    g.lance(centre,direction*size,size*r.uniform(.23,.31),palette)
    print("TERMINALS",variant,len(tips),round(gap,6))
    assert gap<.012
    return g


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wood,tips=forest_anchors(sites)
    models=[(i,0,coppice(i%3,i>=3)) for i in range(6)]
    models.extend([(6,0,feather()),(7,0,turf())])
    models.extend([(8+i,0,boughs(i,wood[i],tips[i])) for i in range(9)])
    # Preserve slots 0..16 for the existing woodland importer and branch anchors.
    models.extend([(17,0,arching_fern()),(18,0,wood_floor(False)),(19,0,wood_floor(True))])
    for i,_,g in models:
        assert all(len(set(f))==3 for f in g.faces)
        assert len(g.vertices)==len(g.uv)==len(g.colors)
        for f in g.faces:
            a,b,c=(Vector(g.vertices[k]) for k in f)
            assert (b-a).cross(c-a).length>1e-12, (i,f)
    kit["export_groups"](output,models)


if __name__=="__main__":
    main()
