"""Author reduced opaque canopy silhouettes using the existing leaf stations.
Use Blender 5 with --background --factory-startup -P blender/hwayang-reach.py.
Pass -- OUTPUT.valleymesh [SOURCE] to stage separately. No new randomness,
leaf cards, impostors or baked lighting. Shared input with hwayang-near-canopy.
"""
from pathlib import Path
import sys, math, runpy
import bpy
from mathutils import Vector

args=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
here=Path(__file__).resolve()
out=Path(args[0]) if args else here.parents[1]/"unity/Assets/Valley/Resources/HwayangReach.valleymesh"
kit=runpy.run_path(args[1] if len(args)>1 else str(here.with_name("hwayang-near-canopy.py")))
Geo=kit['Geometry']


def folded(source, stations, leaves):
    g=Geo()
    # Integrated side area after thinning, separately fitted to each of
    # the three distinct fold cross-sections. The ends remain unchanged.
    bend=1.65 if stations==2 else 1.535 if leaves==1152 else 1.34
    width=2+3*stations
    assert len(source.vertices)==leaves*width
    def copy(k,at=None):
        index=len(g.vertices)
        g.vertices.append(source.vertices[k] if at is None else at)
        g.colors.append(source.colors[k])
        g.uv.append(source.uv[k])
        return index

    # A longitudinal split is subpixel in the middle tier. Move only the
    # two outer points past the average rib in the fold direction.
    # Preserve width, vein UV, tip, area projected onto the leaf plane.
    for start in range(0,len(source.vertices),width):
        base=copy(start)
        left=right=base
        for n in range(stations):
            mid=start+1+n*3
            a=Vector(source.vertices[mid+1]);b=Vector(source.vertices[mid+2])
            center=Vector(source.vertices[mid])
            t=max(0,min(1,(center-a).dot(b-a)/(b-a).length_squared))
            lift=(center-a.lerp(b,t))*bend
            l=copy(mid+1,tuple(a+lift));r=copy(mid+2,tuple(b+lift))
            if left==right:g.faces.append((left,l,r))
            else:g.faces.extend(((left,l,right),(right,l,r)))
            left,right=l,r
        g.faces.append((left,copy(start+width-1),right))
    assert len(g.faces)*2==len(source.faces)
    return g


def profile(g):
    # Projected area, weighted by the magnitude of the triangle normal.
    axes=[Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1)),Vector((.41,.23,.86)).normalized()]
    axes.extend(Vector((math.sin(k),math.cos(k),.19)).normalized() for k in range(4))
    area=[0.]*len(axes)
    for f in g.faces:
        a,b,c=(Vector(g.vertices[i]) for i in f)
        n=(b-a).cross(c-a)
        assert n.length>1e-14
        for i,direction in enumerate(axes):area[i]+=abs(n.dot(direction))
    return area


def audit(source,g,slot):
    ratios=[b/a for a,b in zip(profile(source),profile(g))]
    print('BASELINE',slot,len(source.faces),len(g.faces),'projection',*(round(x,4) for x in ratios))
    assert all(.95<=q<=1.05 for q in ratios)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    models=[]
    for species in range(3):
        _,_,middle,far=kit["build"](species)
        leaf,twig=kit["build"](species,'shade')
        for k,(shape,steps,leaves) in enumerate(((middle,2,1728),(far,1,1152),(leaf,1,2304))):
            g=folded(shape,steps,leaves)
            slot=species+k*3
            audit(shape,g,slot)
            if k==2:
                count=len(g.vertices)
                g.faces.extend(tuple(count+i for i in f) for f in twig.faces)
                g.vertices.extend(twig.vertices)
                g.colors.extend(twig.colors)
                g.uv.extend(twig.uv)
            models.append((slot,52,g))
    kit['export_groups'](out,models)


if __name__=="__main__":
    main()
