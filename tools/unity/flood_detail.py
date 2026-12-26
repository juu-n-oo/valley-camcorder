"""Single shared tiled flood surface and irregular ceramic and masonry debris."""
import bpy,sys,random
from pathlib import Path
dest=Path(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(129)
bpy.ops.mesh.primitive_grid_add(x_subdivisions=20,y_subdivisions=20,size=1)
bpy.context.object.name="Ripples"
for n in range(6):
 bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=.5)
 ob=bpy.context.object;ob.name="Shard"+str(n)
 for v in ob.data.vertices:
  v.co*=random.uniform(.66,1.26)
  v.co.z*=.18+n*.044
  v.co.x+=v.co.y*random.uniform(.12,.5)
 ob.data.update()
bpy.ops.export_scene.fbx(filepath=str(dest/'FloodDetail.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
