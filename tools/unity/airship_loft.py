"""Fit meridians to both original Tripo meshes without baking the paired
noses, two lenses, two bores or solid flame into the game copy. Ship length
comes from the Blender estates, not from the unreliably scaled FBX header.
blender -b --factory-startup --python airship_loft.py -- input_folder
input_folder holds unmodified Bear and Rabbit FBX folders. Only the fitted
dimensionless profile goes into Git, beside the source of the new rig.
"""
from pathlib import Path
import sys, json
import numpy as np
def profile(v,name):
 bear=name=='Bear'
 base=.559 if bear else .546
 centre=-.044 if bear else -.0455
 x,y,z=v.T
 crown=float(z[abs(x)<.015].max())
 # Project rear quarter panels to fix the front/back symmetry hallucination.
 # Blend X and Z radii at the top where the base of each ear overlaps.
 cut=(z>base-.013)&(y>centre-.023)
 x=np.abs(x[cut]);y=y[cut]-centre;z=z[cut]
 rows=[]
 for t in np.linspace(0,.975,28):
  h=base+(crown-base)*t
  band=np.abs(z-h)<.007
  width=np.quantile(x[band],.996)
  depth=np.quantile(y[band],.996)
  weight=np.clip((t-(.61 if bear else .68))/.10,0,1)
  width=(1-weight)*width+weight*depth*(1.075 if bear else 1.042)
  if t>.88:
   depth=min(depth,rows[-1][2]*np.sqrt((1-t)/(1-rows[-1][0])))
   width=min(width,depth*1.07)
  rows.append((round(float(t),6),round(float(width),6),round(float(depth),6)))
 rows.append((1,.00004,.00004))
 # Keep the original silhouette of the hull, except for flash, lenses,
 # fins and turret. Average both ships onto a single port/starboard loft.
 x,y,z=v.T
 hull=[]
 for t in np.linspace(.070,.211,16):
  band=(abs(z-t)<.004)&(abs(y)<.038)
  hull.append([round(float(t),5),round(float(np.quantile(abs(x[band]),.96)),5)])
 return dict(base=base,crown=round(crown,6),loft=rows,hull=hull)
def extract(p,name):
 import bpy
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(next((p/name).glob("*.fbx"))),use_anim=False)
 o=max((q for q in bpy.context.scene.objects if q.type=='MESH'),key=lambda o:len(o.data.vertices))
 m=o.data
 m.transform(o.matrix_world)
 v=np.empty((len(m.vertices),3),np.float32)
 m.vertices.foreach_get("co",v.ravel())
 assert abs(v[:,2].max()-1)<.001
 return v
if __name__=='__main__':
 a=sys.argv[sys.argv.index('--')+1:]
 p=Path(a[0])
 profiles={}
 for name in ['Bear','Rabbit']:
  data=np.load(p/(name+'.npz'))['xyz'] if '--survey' in a else extract(p,name)
  profiles[name]=profile(data,name)
 out=Path(__file__).with_name('airship_curves.json')
 out.write_text(json.dumps(profiles,indent=1)+'\n',encoding='utf8')
