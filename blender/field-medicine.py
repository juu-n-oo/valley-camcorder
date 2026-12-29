"""Single moulded field case for the existing 0.60 m ZULY aid prop.
Run in Blender 5.x. Front +Y in Blender is -Z in Unity. Colours and cross,
lid, grip and twin clasp positions follow ValleyResupply's original item.
"""
from pathlib import Path
import math
import struct
import gzip
import sys

import bpy
import bmesh
from mathutils import Vector
import numpy as np

TARGET = Path(__file__).resolve().parents[1]/'unity/Assets/Valley/Resources/FieldMedic.valleymesh'
if '--' in sys.argv:
    TARGET = Path(sys.argv[sys.argv.index('--')+1])
bpy.ops.wm.read_factory_settings(use_empty=True)
vertex = []
polygons = []
GREEN, LID, IVORY, EDGE = '12865f', '188c64', 'f8f6e0', '0e7252'
BASE, DARK, PAD, METAL = '154734', '1c2e32', '273735', 'a2acab'


def mould(name, color, size, center, radius=.002, steps=2, tag=120, pivot=None):
    # Bevel topology and corner normals are frozen in Blender. Hull seams,
    # the rubber feet and the metal pins all share one draw in the game.
    data = bpy.data.meshes.new(name)
    solid = bmesh.new()
    bmesh.ops.create_cube(solid, size=1)
    for v in solid.verts:
        v.co.x *= size[0]
        v.co.y *= size[1]
        v.co.z *= size[2]
    bmesh.ops.bevel(solid, geom=list(solid.edges), offset=min(min(size)*.46,radius),
                    segments=steps, profile=.5, affect='EDGES')
    solid.normal_update()
    solid.to_mesh(data)
    solid.free()
    emit(name, data, color, center, pivot, tag)


def stud(name, color, center, radius, length, group=122):
    solid=bmesh.new()
    bmesh.ops.create_cone(solid, cap_ends=True, cap_tris=False, segments=14,
                          radius1=radius,radius2=radius,depth=length)
    data=bpy.data.meshes.new(name)
    solid.to_mesh(data)
    solid.free()
    emit(name,data,color,center,lambda a:(a[0],a[2],-a[1]),group)


def emit(name, data, color, center, pivot, tag):
    if data.validate(verbose=True):
        raise ValueError('Invalid component '+name)
    obj=bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(obj)
    obj.location=center
    if pivot:
        for v in data.vertices:
            v.co=pivot(v.co.copy())
    data.update()
    data.calc_loop_triangles()
    # Area-weighted corner normals. The broad injection moulded faces stay
    # optically flat. Sharp creases on the cross and pins stay separate.
    linked=[[] for _ in data.vertices]
    for p in data.polygons:
        for number in p.vertices:
            linked[number].append(p)
    tint=tuple(round(int(color[i:i+2],16)*(180/255)) for i in (0,2,4))
    if color not in bpy.data.materials:
        mat=bpy.data.materials.new(color)
        mat.diffuse_color=tuple((v/180.)**2.2 for v in tint)+(1,)
    obj.data.materials.append(bpy.data.materials[color])
    keys={}
    for tri in data.loop_triangles:
        face=[]
        for j in tri.vertices:
            q=data.vertices[j].co+obj.location
            n=sum((f.normal*math.sqrt(f.area) for f in linked[j] if f.normal.dot(tri.normal)>.23),Vector()).normalized()
            norm=tuple(int(round(z*32760)) for z in (n.x,n.z,n.y))
            k=(j,norm)
            if k not in keys:
                keys[k]=len(vertex)
                vertex.append((q.x,q.z,q.y,*norm,tag*2+.5,.5,*tint))
            face.append(keys[k])
        polygons.append((face[0],face[2],face[1]))


def cross(center,turn,scale):
    # A continuous moulded white inlay with no overlapping bars.
    def border():
        return [(-1,3),(-1,1),(-3,1),(-3,-1),(-1,-1),(-1,-3),(1,-3),(1,-1),(3,-1),(3,1),(1,1),(1,3)]
    edge=border()
    coords=[(x*scale,z*scale,d) for d in (-.0008,.0008) for x,z in edge]
    n=len(edge)
    faces=[list(range(n))[::-1],list(range(n,n*2))]
    faces.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    data=bpy.data.meshes.new('Inlay')
    data.from_pydata(coords,[],faces)
    emit('Inlay',data,IVORY,center,turn,123)


# Fluted shell with the original footprint and hardware clearances.
mould('Bucket', GREEN, (.580,.340,.291),(0,0,.1545), .027,5)
mould('Undercut', EDGE, (.578,.338,.033),(0,0,.023),.012,3)
mould('BucketLip', LID, (.594,.35,.021),(0,0,.288), .009,3)
mould('Gasket', DARK, (.588,.346,.014),(0,0,.303),.004,2,121)
mould('Lid', LID, (.6,.36,.079),(0,0,.3485),.022,5)
mould('LidBand', GREEN, (.599,.359,.013),(0,0,.3155),.006,3)
for s in (-1,1):
    for t in (-1,1):
        mould('Foot', PAD,(.083,.044,.019),(s*.226,t*.121,.0095),.005,2,121)
        for x in (.155,.246):
            mould('Stiffener',GREEN,(.011,.016,.199),(s*x,t*.167,.139),.005,2)
    mould('Shoulder',LID,(.014,.179,.011),(s*.256,.005,.388),.005,2)
    cross((0,s*.17,.149),lambda a:(a.x,s*a.z,-s*a.y),.0316)
    cross((s*.29,0,.154),lambda a:(s*a.z,a.x,s*a.y),.0266)
    mould('Hinge',BASE,(.115,.043,.033),(s*.174,-.170,.304),.012,3)
    mould('Foot of grip',DARK,(.043,.05,.016),(s*.105,-.112,.391),.007,2,121)
    mould('GripBracket',DARK,(.027,.035,.082),(s*.105,-.112,.423),.009,3,121)
    mould('Strike',BASE,(.079,.016,.115),(s*.2,.171,.302),.007,2)
    mould('Clip',IVORY,(.064,.015,.097),(s*.2,.183,.303),.006,3,123)
    mould('ClipTooth',DARK,(.046,.015,.044),(s*.2,.194,.282),.006,2,121)
    for j in range(4):
        mould('ClipRib',PAD,(.033,.003,.002),(s*.2,.202,.273+.006*j),.0005,1,121)
    for j in (-1,1):
        stud('ClipPin',METAL,(s*.2+j*.019,.191,.335),.0046,.003)
    for j in range(3):
        mould('LidStiffener',GREEN,(.124,.012,.009),(s*.18,.107-j*.033,.388),.004,2)
cross((0,.035,.388),None,.0317)
mould('Grip',DARK,(.24,.042,.035),(0,-.112,.458),.016,4,121)
for j in range(-7,8):
    mould('GripRib',PAD,(.006,.041,.036),(j*.0107,-.112,.458),.002,2,121)

assert len(vertex)<65535 and len(polygons)<15000
p=np.array([v[:3] for v in vertex])
assert abs(p[:,1].min())<.00001
record=struct.Struct('<3f3h2f3B')
TARGET.parent.mkdir(parents=True,exist_ok=True)
with TARGET.open('wb') as f, gzip.GzipFile(fileobj=f,mode='wb',filename='',mtime=0) as g:
    g.write(struct.pack('<4siiiiii',b'VCM1',1,0,0,len(vertex),len(polygons)*3,2))
    for v in vertex:
        g.write(record.pack(*v))
    g.write(np.array(polygons,dtype='<u2').tobytes())
print('AID',len(bpy.data.objects),'parts',len(vertex),'vertices',len(polygons),'tris',p.min(axis=0),p.max(axis=0))
