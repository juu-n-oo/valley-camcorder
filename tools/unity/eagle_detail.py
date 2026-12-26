"""Rebuild readable raised/recessed detail on the supplied Eagle scan.
Dimensions are mm in the Blender scan coordinate frame. No serial numbers.
"""
import bpy
from pathlib import Path
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
output=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/ScanArms/EagleDetail.fbx'
def surface(side,x0,x1):
    # Chamfer the small pad into the metal flank. Do not span the ejection port.
    points=[];faces=[]
    for offset,bevel in [(17.42,.45),(17.93,0)]:
        for z,y in [(x0+bevel,47+bevel),(x1-bevel,47+bevel),(x1-bevel,58.9-bevel),(x0+bevel,58.9-bevel)]:
            points.append((side*offset*.001,z*.001,y*.001))
    for i in range(4):
        j=(i+1)%4
        faces.append([i,j,j+4,i+4])
    faces.append([4,5,6,7])
    mesh=bpy.data.meshes.new('Bed')
    mesh.from_pydata(points,[],[f[::side] for f in faces]);mesh.update()
    # Reuse an unlettered strip of the slide in the original scan atlas.
    uv=mesh.uv_layers.new(name='UVMap')
    for loop in mesh.loops:
        v=mesh.vertices[loop.vertex_index].co
        u=(v.y*1000-x0)/(x1-x0)
        t=(v.z*1000-47)/11.9
        uv.data[loop.index].uv=((181.3+1.65*t)/510,1-(248+36*u)/510)
    obj=bpy.data.objects.new('Bed',mesh);bpy.context.collection.objects.link(obj)
    return obj
def letters(side,text,z,y,width,height):
    curve=bpy.data.curves.new('Legend','FONT')
    curve.body=text;curve.resolution_u=3
    obj=bpy.data.objects.new('Legend',curve);bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True)
    bpy.context.view_layer.objects.active=obj;bpy.ops.object.convert(target='MESH')
    c=sum((Vector(v) for v in obj.bound_box),Vector())/8
    w,h,d=obj.dimensions
    for vert in obj.data.vertices:
        a,b,_=vert.co-c
        vert.co=Vector((side*18.025,z+side*a*width/w,y+b*height/h))*.001
    obj.data.update();return obj
def merge(objects,name):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join()
    objects[0].name=name
merge([surface(1,-117,-50),surface(-1,-109,-45)],'Bed')
merge([letters(1,'DESERT EAGLE PISTOL',-83.5,55.2,52,2.92),
       letters(1,'MADE IN USA',-83.5,50.6,31,2.86),
       letters(-1,'MAGNUM RESEARCH INC.',-77,55.2,53,2.94),
       letters(-1,'PILLAGER, MN USA',-77,50.6,40,2.81)],'Legend')
bpy.ops.export_scene.fbx(filepath=str(output),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
