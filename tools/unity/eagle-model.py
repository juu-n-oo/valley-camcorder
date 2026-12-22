"""Blender visual meshes + original synthesized foley for ZULY 00. Run with bpy, numpy."""
import bpy,math,sys,wave
import numpy as np
from pathlib import Path
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Eagle'
dest.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
groups={}
def finish(part,r=0):
 o=bpy.context.object
 if r:
  m=o.modifiers.new('Edge','BEVEL');m.width=r;m.segments=3
  o.modifiers.new('Normals','WEIGHTED_NORMAL')
 groups.setdefault(part,[]).append(o)
def box(part,x,y,z,w,h,d,r=.001,tilt=0):
 bpy.ops.mesh.primitive_cube_add(size=1,location=(-x,-z,y))
 o=bpy.context.object;o.dimensions=(w,d,h)
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 o.rotation_euler.x=tilt
 finish(part,r)
def pin(part,x,y,z,r,d,side=False):
 bpy.ops.mesh.primitive_cylinder_add(vertices=40,radius=r,depth=d,location=(-x,-z,y),rotation=(0,math.pi/2,0) if side else (math.pi/2,0,0))
 finish(part,.00045)
def cord(part,points,r):
 data=bpy.data.curves.new(part,'CURVE');data.dimensions='3D';data.bevel_depth=r;data.bevel_resolution=2
 a=data.splines.new('POLY');a.points.add(len(points)-1)
 for p,(x,y,z) in zip(a.points,points):p.co=(-x,-z,y,1)
 o=bpy.data.objects.new(part,data);bpy.context.collection.objects.link(o)
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.object.convert(target='MESH');finish(part)
# Fixed hood, stepped sides, top ridge and sight blade
box('Frame',0,.035,.058,.034,.019,.184,.004)
box('Barrel',0,.065,.123,.031,.037,.129,.007)
box('Barrel',0,.082,.12,.015,.006,.13,.002)
pin('Chamber',0,.064,.034,.014,.065)
for s in [-1,1]:
 box('Frame',s*.015,.05,.113,.004,.011,.135,.001)
 box('Inset',s*.0154,.061,.13,.001,.009,.09,.00045)
 box('Slide',s*.015,.059,-.005,.005,.029,.113,.002)
 for i in range(11):box('Ribs',s*.0178,.061,-.046+i*.004,.0016,.026,.0018,.0006)
 pin('Slide',s*.019,.071,-.038,.008,.004,True)
 box('Ribs',s*.021,.067,-.032,.004,.01,.02,.002,.43)
 pin('Ribs',s*.022,.071,-.038,.003,.002,True)
 pin('Frame',s*.017,.029,.024,.004,.003,True)
 box('Rubber',s*.016,-.018,-.007,.006,.088,.047,.003,-.2)
 pin('Ribs',s*.019,-.022,-.008,.009,.0016,True)
 for i in range(21):box('Rubber',s*.019,-.05+i*.003,-.014+i*.0006,.0009,.001,.038,.0003)
 box('Sight',s*.009,.088,-.043,.01,.009,.014,.001)
 pin('Dots',s*.0068,.089,-.0502,.00155,.001)
box('Slide',0,.064,-.027,.031,.038,.065,.006)
box('Slide',0,.046,.058,.036,.009,.231,.002)
box('Sight',0,.084,-.044,.028,.004,.016)
box('Barrel',0,.088,.173,.004,.009,.012,.001)
pin('Dot',0,.089,.166,.00145,.002)
box('Frame',0,.039,-.039,.028,.017,.061,.004,.11)
box('Hammer',0,.062,-.063,.013,.021,.018,.003,-.46)
box('Frame',0,-.015,-.006,.032,.103,.053,.006,-.2)
box('Frame',-.019,.036,.001,.006,.006,.038,.001)
cord('Frame',[(0,.03,.064),(0,.024,.064),(0,.001,.061),(0,-.003,.057),(0,-.004,.022),(0,0,.015)],.004)
cord('Trigger',[(0,.026,.036),(0,.016,.034),(0,.01,.036),(0,.006,.042)],.0035)
pin('Orange',0,.064,.192,.012,.012)
pin('Bore',0,.064,.198,.008,.001)
# Magazine in a separate local space with an open witness channel
box('Mag',0,0,0,.022,.102,.032,.002)
box('Mag',0,-.052,0,.031,.007,.047,.002)
for s in (-1,1):
 box('Mag',s*.006,0,.019,.004,.10,.006)
 box('Mag',s*.0108,0,.012,.002,.096,.003)
 for i in range(5):pin('Ports',s*.011,.031-.014*i,-.007,.0018,.001,True)
box('Ports',0,0,.016,.008,.101,.001,.0002)
box('Follower',0,0,0,.008,.003,.006,.0004)
cord('Spring',[(.0028*math.cos(t*.42),t*.00049,.0028*math.sin(t*.42)) for t in range(201)],.00046)
bpy.ops.mesh.primitive_uv_sphere_add(segments=20,ring_count=12,radius=.003)
bpy.ops.object.shade_smooth();finish('BB')
for key,group in groups.items():
 bpy.ops.object.select_all(action='DESELECT')
 for obj in group:obj.select_set(True)
 bpy.context.view_layer.objects.active=group[0]
 bpy.ops.object.convert(target='MESH')
 bpy.ops.object.join()
 bpy.context.object.name=key
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bpy.ops.export_scene.fbx(filepath=str(dest/'Eagle.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
# Layered short mechanical transients, filtered cloth and expanding gas.
rng=np.random.default_rng(608)
for name,events in {
 'Vent':[(0,.06,230,.85,2),(.002,.086,1600,.68,1),(.026,.034,920,.55,0),(.079,.052,580,.48,0)],
 'Fabric':[(0,.19,420,.38,3),(.066,.18,850,.29,3),(.174,.046,430,.27,0)],
 'Latch':[(0,.039,1450,.52,0),(.032,.086,460,.37,1)],
 'Seat':[(0,.11,380,.32,3),(.09,.061,310,.6,2),(.104,.068,990,.54,0)],
 'Rack':[(0,.095,730,.44,1),(.052,.064,1580,.36,0),(.14,.052,530,.53,0),(.149,.045,1080,.42,1)],
 'Draw':[(0,.21,570,.36,3),(.115,.055,820,.41,0),(.176,.056,1220,.23,0)]
}.items():
 a=np.zeros(17500)
 for start,dur,hz,amp,kind in events:
  t=np.arange(int(44100*dur))/44100;x=t/dur
  n=rng.normal(size=len(t))
  tone=np.sin(t*6.283*hz*(1-.16*x))
  if kind==3:
   n=np.convolve(n,np.ones(17)/6,'same');env=np.sin(np.pi*x)**1.7*(.8+.17*np.cos(110*t))
  else:env=np.exp(-x*5)*np.minimum(t*5000,1)
  p=([.37,.065,.59,0][kind]*tone+n*[.32,.52,.29,.37][kind])*amp*env
  i=int(44100*start);a[i:i+len(p)]+=p
 with wave.open(str(dest/(name+'.wav')),'wb') as f:
  f.setparams((1,2,44100,0,'NONE','NONE'));f.writeframes((np.tanh(a*1.7)*30000).astype('<i2').tobytes())
