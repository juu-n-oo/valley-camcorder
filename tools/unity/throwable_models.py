import sys,zipfile as z
from pathlib import Path
import bpy
folder=Path(sys.argv[1])
for key,name in [('Remote','samsung remote control'),('Bread','yellow container'),('Wand','magical wand'),('Pig','red pig')]:
 dest=folder/key
 dest.mkdir(exist_ok=True)
 with z.ZipFile(Path(sys.argv[2])/(name+' 3d model.zip')) as ar:
  for entry in ar.namelist():
   if Path(entry).name==entry and entry.endswith('.fbx'):ar.extract(entry,dest)
   if entry.endswith('_basecolor.jpg'): (dest/(key+'.jpg')).write_bytes(ar.read(entry))
 if not (dest/(key+'.fbx')).exists():
  import bpy,numpy as np
  bpy.ops.wm.read_factory_settings(use_empty=True)
  bpy.ops.import_scene.fbx(filepath=str(next(dest.glob('*.fbx'))),use_custom_normals=False)
  meshes=[ob for ob in bpy.context.scene.objects if ob.type=='MESH']
  for ob in meshes:print(ob.name,len(ob.data.vertices),tuple(ob.dimensions),ob.matrix_world,flush=True)
  o=meshes[0]
  bpy.ops.object.select_all(action='DESELECT')
  o.select_set(True);bpy.context.view_layer.objects.active=o
  o.data.materials.clear()
  mod=o.modifiers.new('Game detail','DECIMATE');mod.ratio=.022
  bpy.ops.object.modifier_apply(modifier=mod.name)
  print("remaining",len(o.data.vertices),flush=True)
  o.name=key
  bpy.ops.export_scene.fbx(filepath=str(dest/(key+'.fbx')),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
