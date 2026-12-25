"""Blender side-face lettering. Coordinates follow gbb_art, in millimetres.
Source transcriptions in the validation report. Omit individual serial numbers.
"""
import bpy
from pathlib import Path
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
out=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/FieldArms/Inscription.fbx'
groups={}
def line(key,text,x,y,z,width,height):
    curve=bpy.data.curves.new(key,'FONT')
    curve.body=text
    curve.resolution_u=4
    curve.extrude=.014
    ob=bpy.data.objects.new(key,curve)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active=ob
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    b=ob.bound_box
    center=sum((Vector(v) for v in b),Vector())/8
    w,h,d=ob.dimensions
    side=1 if x>0 else -1
    for v in ob.data.vertices:
        a,b,c=v.co-center
        v.co=Vector(( -x-side*c*.15/d,-z-side*a*width/w,y+b*height/h))*.001
    ob.data.update()
    ob.select_set(False)
    groups.setdefault(key,[]).append(ob)
line('G18','GLOCK   18',-14.59,59,74,29,4)
line('G18','AUSTRIA',-14.59,59,41,22,3.3)
line('G18','9x19',-14.59,59,7,14,3.6)
line('M9','U.S. 9mm M9-BERETTA U.S.A.-65490',-15.09,55,72,88,3.5)
line('M9','PB',-15.09,55,19,6,3.5)
line('M9','ASSY 9346442-65490   PM',15.09,55,65,69,3.5)
line('UZI','SMG UZI',-21.09,69,-84,27,4.5)
line('UZI','9mm',-21.09,52,-84,12,3.1)
line('UZI','IMI-ISRAEL',-21.09,38,-84,29,3.5)
for i,(label,width) in enumerate([('COLT',14),('M16A1',19),('CAL. 5.56 MM.',34)]):
    line('M16',label,-22.09,51-6*i,108,width,3.6)
for name,parts in groups.items():
    for ob in parts:ob.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    bpy.context.object.name=name
    bpy.ops.object.select_all(action='DESELECT')
bpy.ops.export_scene.fbx(filepath=str(out),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
