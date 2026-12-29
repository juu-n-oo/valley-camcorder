"""Generated, non-colliding wall returns and fired ceramic remnants for Valley.

blender -b --factory-startup --python wall_scars.py -- /path/to/Resources

Source/World.json gives nine panels. Six sit on a skirting (the collision
box starts 145 mm above the supporting floor), three have seven collision
boxes and a window. Bake 4 variants in relative space for the joint extents.
References and inferred details are in HWAYANG_REFERENCE_ASSETS.md.
"""
import bpy,bmesh,math,sys,random
from math import sin,cos,pi,exp
from pathlib import Path
from mathutils import Vector

out=Path(sys.argv[-1])
rng=random.Random(256541)
U=rng.uniform
plaster=(.74,.706,.645)
shell=(.88,.88,.825)
bisque=(.63,.585,.477)
core=(.419,.391,.338)
ash=(.345,.302,.247)
def tone(c,t):return tuple(min(1,x*t) for x in c)

def begin():
    global points,polys,colors
    points,polys,colors=[],[],[]

def vertex(x,y,z):
    points.append((x/W,z/D,y/H))
    return len(points)-1
def face(ids,c,variation=.035):
    polys.append(tuple(ids))
    colors.append((*tone(c,U(1-variation,1+variation)),1.))
def strip(a,b,tone):
    # Split the quad close to its shortest diagonal to avoid sliver triangles
    # when the cross section rolls on the side of a block.
    for k,col in enumerate(tone):
        j=(k+1)%len(a)
        a0,a1,b1,b0=a[k],a[j],b[j],b[k]
        if (Vector(points[a0])-Vector(points[b1])).length_squared>(Vector(points[a1])-Vector(points[b0])).length_squared:
            a0,a1,b1,b0=a1,b1,b0,a0
        face((a0,a1,b1),col)
        face((a0,b1,b0),col)
def finish(name):
    m=bpy.data.meshes.new(name)
    m.from_pydata(points,[],polys)
    assert not m.validate(clean_customdata=True),name
    col=m.color_attributes.new(name='Chalk',type='BYTE_COLOR',domain='CORNER')
    for p,c in zip(m.polygons,colors):
        for v in p.loop_indices:col.data[v].color_srgb=c
    bm=bmesh.new();bm.from_mesh(m)
    assert all(e.is_manifold for e in bm.edges),name
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges),name
    assert all(f.calc_area()>1e-12 for f in bm.faces),name
    bm.to_mesh(m)
    bm.free()
    m.update()
    obj=bpy.data.objects.new(name,m)
    bpy.context.collection.objects.link(obj)
    print(name,'triangles',len(m.polygons),'box',tuple(round(s,3) for s in obj.dimensions))

def section(side,t,q,z):
    if side<2:return vertex((.5*W-q)*(1 if side==0 else -1),t*H,z)
    return vertex(t*W,(H*.5-q)*(1 if side==2 else -1),z)
def return_edge(side,courses,variant):
    count=math.ceil((H if side<2 else W)/courses)
    shift=U(0,2*pi)
    saddle=U(-.35,.35)
    strength=U(.67,.96)
    top=side==2
    bottom=side==3
    for block in range(count):
        centre=(block+.5)/count-.5
        base=abs(2*centre)**4
        lobe=max(0,1-abs(centre-saddle)/.33)**1.28
        if top:
            radial=.049+base*.263+lobe*.26+sin(17*centre+shift)*.038
        elif bottom:
            radial=.012+base*.092+.014*lobe
        else:
            radial=.107+base*.184+lobe*.234+.089*sin(11*centre+shift)
        radial=max(.028 if not bottom else .009,radial*U(.71,1.22))
        # Aggregate blocks separated by recessed bed joints, with two thin
        # continuous paint skins. The fracture front climbs across the courses.
        steps=rng.randrange(4,8)
        warm=rng.random()
        body=tone((.502,.371,.293) if warm<.21 else core,U(.76,1.16))
        inner=tone(plaster,U(.81,1.10))
        paints=[inner,tone(inner,.71),tone(body,1.21),tone(body,.94),tone(body,.86),
                tone(body,1.075),tone(inner,.8),inner,ash]
        offset=.065*U(-1,1)
        for j in range(steps+1):
            local=(j+(U(-.31,.31) if j not in (0,steps) else 0))/steps
            t=(block+.006+.988*local)/count-.5
            edge=radial*(.87 if j in (0,steps) else U(.91,1.08))
            edge+=offset*(local-.5)*(.15 if bottom else 1)
            edge=max(.007,edge)
            skim=max(.004,edge*strength)
            mid=U(.96,1.18)
            ring=[section(side,t,a,b*D) for a,b in
                [(-.003,-.496),(skim*U(.87,.99),-.496),(skim*1.01,-.429),
                 (edge*U(.88,1.06),-.347),(edge*mid,U(-.23,-.04)),
                 (edge*U(.85,1.06),.313),(skim*U(.85,1.085),.422),
                 (skim*U(.78,.88),.496),(-.003,.496)]]
            if j==0:face(ring,ash)
            else:strip(last,ring,paints)
            if j==steps:face(ring[::-1],ash)
            last=ring
        if bottom or radial<.044:continue
        for _ in range(rng.randrange(5,10)):
            t=(block+U(.03,.97))/count-.5
            z=U(-.348,.348)
            length=U(.005,.031)
            dist=radial*U(.79,.984)
            grit=tone(rng.choice((core,plaster,ash)),U(.73,1.11))
            a=section(side,t,dist-length*1.6,z*D)
            b=section(side,t,dist+length*.92,z*D)
            outer=[section(side,t+cos(2*j*pi/5)*length/(H if side<2 else W),
                    dist+U(-.3,.3)*length,z*D+sin(2*j*pi/5)*length*.86) for j in range(5)]
            for p,q in zip(outer,outer[1:]+outer[:1]):
                face((p,q,a),tone(grit,.79))
                face((q,p,b),grit,.12)
def shard(x,z,y,unit,glazed):
    # Irregular bevel, rough inner thickness and a bowed, glazed lip.
    turn=U(0,pi);n=rng.randrange(5,10)
    height=unit*(U(.048,.131) if glazed else U(.19,.65))
    wide=unit*U(.29,.85)
    bow=unit*(U(.04,.38) if glazed else U(.05,.21))
    ink=U(.77,.98)
    base=tone(shell if glazed else rng.choice((ash,plaster,core)),ink)
    rim=tone(bisque if glazed else base,1.025)
    silhouette=[]
    for j in range(n):
        a=(j+U(-.28,.28))*2*pi/n
        u=cos(a)*U(.64,1)
        v=sin(a)*U(.68,1)
        right=unit*u*cos(turn)-wide*v*sin(turn)
        along=unit*u*sin(turn)+wide*v*cos(turn)
        silhouette.append((right,bow*u*u+height*U(0,.42),along))
    for k,(scale,rise) in enumerate([(.902,0),(1.,.36),(.958,.891),(.895,1.)]):
        row=[vertex(x+u*scale,y+rise*height+q,z+v*scale) for u,q,v in silhouette]
        if not k:face(row,tone(base,.43))
        else:strip(prev,row,[tone(rim,[0,.57,.83,1.17][k])]*n)
        prev=row
    c=vertex(x,y+height,z)
    for a,b in zip(row,row[1:]+row[:1]):face((a,b,c),base)

bpy.ops.wm.read_factory_settings(use_empty=True)
D=.166
for variant,(W,H) in enumerate([(6.50,2.549),(4.55,2.69),(3.69,2.549),(4.64,2.549)]):
    begin()
    for side in range(4):
        return_edge(side,.186 if side<2 else .33,variant)
    for k in range(169):
        x=U(-.493,.493)*W
        z=(U(-1,1)**3)*.409
        bulk=U(.01,.069)*max(.25,1.28-abs(z)*1.62)*(.65+1.17*abs(2*x/W)**3)
        shard(x,z,.0115-H*.5+max(0,.022-.123*abs(z)),bulk,False)
    finish('Tear'+str(variant))
# Anchored to the local floor, behind the falling chips. Keep the central
# footprint empty so the base, outlet and leaking pipes remain visible.
W=D=H=1.
for variant in range(2):
    begin()
    # Guest room ceramic fixtures face their local -Z in the game.
    for i in range(64):
        t=U(-1.74,1.74)
        r=U(.178,.491)
        x=sin(t)*r*.83
        z=cos(t)*r-.018
        cap=.109 if variant else .131
        size=U(cap*.46,cap) if i<6 else U(.005,.043)*(.57+.47*rng.random())
        shard(x,z,.0012,size,True)
    finish('China'+str(variant))
path=str(out/'WallScars.fbx')
bpy.ops.export_scene.fbx(filepath=path,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,use_metadata=False,add_leaf_bones=False,colors_type='SRGB')
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
assert len(bpy.context.scene.objects)==6
for ob in bpy.context.scene.objects:
    bm=bmesh.new();bm.from_mesh(ob.data)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    assert bm.calc_volume(signed=True)>0
    print(ob.name, len(bm.faces),round(bm.calc_volume(signed=True),6),'closed')
    bm.free()
