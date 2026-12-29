"""Original exposed root plates. Run in Blender in background mode.

Root axes use metres in the game (Unity Y up), origin is the original soil
line. Roots and clods are watertight geometry, including both torn ends.
USDA Forest Service, PNW-GTR-244, fig. 2.6 for pit/mound morphology.
"""
from pathlib import Path
import sys, math
from math import pi,sin,cos
from random import Random
from mathutils import Vector
import bpy
sys.path.insert(0,str(Path(__file__).resolve().parent))
from gbb_art import groups, export

# Uneven buttresses, a mineral plate with torn edges and forked rootlets.
def build(seed, dest):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    groups.clear()
    rng=Random(seed+19403)
    u=rng.uniform
    cache={}
    def tube(m,points,radii,N,crimp,ell=1):
        P,F=cache.setdefault(m,([],[]))
        b=len(P)
        path=[Vector(p) for p in points]
        basis=None
        for i,(p,r) in enumerate(zip(path,radii)):
            axis=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
            if basis is None:basis=axis.orthogonal().normalized()
            tangent=axis.cross(basis).normalized()
            basis=tangent.cross(axis).normalized()
            for j in range(N):
                f=j*2*pi/N
                x=p+(basis*cos(f)+ell*tangent*sin(f))*r*(1+crimp*u(-1,1))
                P.append(x)
                if i:
                    h=b+(i-1)*N
                    k=(j+1)%N
                    F.append((h+j,h+k,h+k+N,h+j+N))
        F.append(tuple(range(b+N-1,b-1,-1)))
        F.append(tuple(range(len(P)-N,len(P))))
    def knot(p,r,vs=6,coarse=.18,m='Loam'):
        v,h,w=r
        tube(m,[p+Vector((h*.04*sin(i*4.1),h*t,0)) for i,t in enumerate([-.97,-.58,.15,.72,1])],
             [v*x for x in [.18,.81,1,.70,.16]],vs,coarse,w/v)
    up=Vector((0,1,0))
    # Actual raised soil bed. Different seed for broad, oval and kidney outlines.
    scale=u(.92,1.09)
    def polar(a):return Vector((cos(a),0,sin(a)))
    def edge(a):return scale*(.72+.108*sin(2*a+seed)+.083*sin(3*a+1.72)+.072*cos(7*a)+.047*sin(15*a+1))
    P,F=cache['Loam']=([],[])
    N=54
    for i,(r,h) in enumerate([(.055,-.36),(.43,-.32),(.72,-.246),(.96,-.158),(1,-.072),(.88,-.006),(.34,.012),(.04,.025)]):
        for j in range(N):
            a=j*2*pi/N
            p=polar(a)*(r*edge(a)*u(.963,1.072))
            P.append(p+up*(h+min(.044,r*.12)*u(-1,1)))
            if i:
                k=(j+1)%N
                t=(i-1)*N
                F.append((t+j,t+N+j,t+N+k,t+k))
    F.extend([tuple(range(N)),tuple(range(N*8-1,N*7-1,-1))])
    tube('Bark',[(0,-.27,0),(0,-.08,0),(0,.06,0),(.002,.16,.008),(.014,.29,.009)],
        [.19,.269,.245,.207,.139],19,.074)
    # Exposed ends radiate from the root flare; bunch some roots together.
    for n in range(11):
        a=2*pi*n/11+u(-.21,.21)
        bias=u(-.38,.38)
        length=edge(a)*u(.93,1.63)
        radius=u(.031,.081)
        if n%3==0:radius*=1.26
        points=[];thick=[]
        for f in (0,.13,.23,.35,.54,.71,.82,.93,1):
            p=polar(a+bias*f+.035*sin(f*10))*((.128+f*(length-.128))*u(.96,1.04))
            p+=up*(.265*max(0,1-f*5)-.022-.225*f+u(-.05,.04)-.122*sin(3.32*f))
            points.append(p);thick.append(radius*(1.58*(1-f)**1.42+.153))
        tube('Bark',points,thick,10,.155,.84)
        for side in [-1,1]:
            j=rng.randint(3,6)
            root=points[j]
            d=polar(a+side*u(.44,1.4))*u(.22,.55)-up*u(.09,.31)
            fork=[root+d*f+polar(a+f*18)*.029 for f in (0,.23,.38,.61,.77,1)]
            fork[0]=root
            r=thick[j]*.51
            tube('Bark',fork,[r*x for x in (1,.68,.63,.46,.36,.27)],7,.14)
            for l in range(rng.randint(2,4)):
                s=fork[l+2]
                w=polar(a+side*u(-.35,1.97))*u(.045,.265)-up*u(.018,.12)
                tube('Straw',[s,s+w*.39+up*.016,s+w*.67+polar(a+1)*.025,s+w],
                     [.008,.006,.003,.001],4,.22)
            if n%3==0:
                tip=(points[-1]-points[-2]).normalized()
                tube('Straw',[points[-1]-tip*.004,points[-1]+tip*.021,
                    points[-1]+tip*.059+up*.008],[radius*.115,radius*.1,.001],6,.19)
    for i in range(135):
        a=u(0,pi*2);f=u(.04,.982)**.45;r=u(.018,.104)*(1.3 if i<18 else 1)
        p=polar(a)*(f*edge(a))+up*(-.34+f*f*.197)
        knot(p,(r*u(.6,1.29),r*u(.72,1.03),r),rng.randint(5,8),.29,'Clay' if i%5==0 else 'Loam')
    for m,(p,f) in cache.items():
        mesh=bpy.data.meshes.new(m)
        mesh.from_pydata([(-x,-z,y) for x,y,z in p],[],f)
        mesh.update()
        import bmesh
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh);bm.free()
        if m=='Bark':
            for face in mesh.polygons:face.use_smooth=len(face.vertices)==4
        uv=mesh.uv_layers.new(name='Bark')
        for i,loop in enumerate(mesh.loops):
            x,y,z=p[loop.vertex_index]
            uv.data[i].uv=((x+z*.76)*2.3,y+z)
        o=bpy.data.objects.new(m,mesh)
        bpy.context.collection.objects.link(o)
        groups[m]=[o]
    export(dest/('Root%d.fbx'%seed))
    print('windthrow',seed,sum(len(v[0]) for v in cache.values()),'vertices')
if __name__=='__main__':
    dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Street'
    dest.mkdir(exist_ok=True)
    for seed in range(3):build(seed,dest)
