import bpy,math,sys,wave
import numpy as np
from pathlib import Path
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
# Bevel the outline as one continuous piece so the silhouette survives close views.
def outline(part,points,width,x=0,edge=.00065,axial=False):
 import bmesh
 n=len(points)
 verts=[(-a,-u*.001,v*.001) if not axial else (-u*.001,-a,v*.001)
        for a in (x-width/2,x+width/2) for u,v in points]
 faces=[tuple(range(n)),tuple(range(n,2*n))]+[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]
 data=bpy.data.meshes.new(part)
 data.from_pydata(verts,[],faces)
 bm=bmesh.new();bm.from_mesh(data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 bm.to_mesh(data);bm.free()
 o=bpy.data.objects.new(part,data);bpy.context.collection.objects.link(o)
 bpy.context.view_layer.objects.active=o
 finish(part,edge)

def export(path,detail=None):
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
  if detail:detail(key,bpy.context.object)
 bpy.ops.export_scene.fbx(filepath=str(path),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
def foley(dest,seed,events_by_name):
 rng=np.random.default_rng(seed)
 for name,events in events_by_name.items():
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
