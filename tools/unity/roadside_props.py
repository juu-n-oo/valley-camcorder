"""Roadside utility pole and lamp assets for the Hwayang scene."""
from gbb_art import bpy, box, cord, pin, groups, export, finish, Path, math

def mast(part,y,r1,r2,h,x=0,z=0):
 bpy.ops.mesh.primitive_cone_add(vertices=32,radius1=r1,radius2=r2,depth=h,location=(-x,-z,y))
 finish(part,min(.007,h*.12))

def build(lamp):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 groups.clear()
 if lamp:
  mast('Zinc',2.8,.10,.067,5.6)
  mast('Iron',.33,.164,.131,.74)
  for y in (.08,.69,.75,5.38,5.56):mast('Iron',y,.144 if y<1 else .082,.144 if y<1 else .082,.042)
  cord('Zinc',[(.96*(1-math.cos(i*math.pi/32)),5.55+.93*math.sin(i*math.pi/32),0) for i in range(17)]+[(1.54,6.48,0)],.053)
  box('Iron',1.69,6.48,0,.82,.16,.38,.07)
  box('Glass',1.74,6.391,0,.60,.099,.315,.047)
  for i in range(6):box('Zinc',1.40+i*.043,6.558,0,.021,.022,.27)
 else:
  mast('Cement',4.44,.181,.105,9.08)
  for i in range(10):
   mast('Ink' if i%2 else 'Yellow',.43+i*.115,.185,.184,.115)
  for y in (1.66,5.65,6.75,7.65,8.23,8.53):mast('Iron',y,.19-y*.008,.19-y*.008,.057)
  box('Zinc',0,8.46,0,2.16,.113,.132,.012)
  for side in [-1,1]:
   cord('Zinc',[(0,7.66,.03),(side*.84,8.44,.03)],.031)
  for x in (-.88,0,.88):
   mast('Iron',8.86,.037,.037,.58,x)
   for i in range(4):mast('Glass',8.994+i*.05,.088,.045,.05,x)
  box('Zinc',0,2.46,.178,.253,.42,.15,.021)
  box('Ink',0,2.55,.26,.15,.074,.014)
  for i in range(12):pin('Iron',(-1)**i*.219,3+i*.381,0,.013,.18,True)
 dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Street'
 dest.mkdir(exist_ok=True)
 export(dest/('Lamp.fbx' if lamp else 'Pole.fbx'))
for lamp in [True,False]:build(lamp)
