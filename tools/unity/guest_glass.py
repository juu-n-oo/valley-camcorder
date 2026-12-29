"""Recessed guest-room glass panes. Dimensions follow roadview-suites.js."""
import math
import sys
import bpy
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)

def mirror(name,a,b,r):
    points=[]
    for sx,sz,base in [(1,1,0),(-1,1,90),(-1,-1,180),(1,-1,270)]:
        for i in range(5):
            theta=math.radians(base+22.5*i)
            points.append((sx*(a-r)+r*math.cos(theta),0.,sz*(b-r)+r*math.sin(theta)))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(points,[],[list(range(len(points)))[::-1]])
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    mesh.update()

mirror("Lavatory",.304,.309,.008)
bpy.ops.export_scene.fbx(filepath=str(Path(sys.argv[-1])),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
