"""Rebuild from tools/unity with the project's bpy and gbb_art helpers."""
from gbb_art import bpy,groups,box,pin,outline,cord,export,math,Path
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/FieldArms'
dest.mkdir(exist_ok=True)
def ring(k,y,z,r,w):
 cord(k,[(r*math.cos(i*math.pi/24),y+r*math.sin(i*math.pi/24),z) for i in range(49)],w)
def shell(part,y,sections):
 # Continuous annular scope barrel with bevelled lens seats.
 from gbb_art import finish
 import bmesh
 n=64
 v=[(-r*math.cos(2*math.pi*i/n),-z,y+r*math.sin(2*math.pi*i/n)) for z,r in sections for i in range(n)]
 f=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(sections)-1) for i in range(n)]
 data=bpy.data.meshes.new(part);data.from_pydata(v,[],f)
 bm=bmesh.new();bm.from_mesh(data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 bm.to_mesh(data);bm.free()
 o=bpy.data.objects.new(part,data);bpy.context.collection.objects.link(o)
 bpy.context.view_layer.objects.active=o;o.select_set(True)
 finish(part)
def build(name,L,mag,fore):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 groups.clear()
 ak=name in ('AKM','AK74U')
 bolt=name in ('Kar98','AWM','CheyTac')
 optic=bolt or name=='Barrett'
 wood=name in ('AKM','FAL','Kar98')
 bull=name=='AUG'
 tube=name=='M4'
 mp=name=='MP5'
 # Cast upper, recessed ejection window and pinned lower
 outline('Frame',[(-69,31),(-53,67),(-35,80),(139,80),(164,61),(148,28),(84,18),(62,26),(6,20)],.044,edge=.004)
 pin('Chamber',0,.068,.05,.018,.211)
 box('Bore',.022,.061,.061,.002,.027,.135)
 box('Slide',.023,.061,.078,.002,.022,.097)
 pin('Slide',.034,.062,.096,.005,.025,True)
 box('Slide',.045,.062,.096,.009,.012,.021,.003)
 for side in (-1,1):
  for z in (-.037,.018,.079,.141):
   pin('Chamber',side*.022,.036,z,.004,.003,True)
   pin('Bore',side*.024,.036,z,.002,.001,True)
  pin('Frame',side*.024,.044,-.012,.008,.006,True)
  box('Selector',side*.028,.044,-.023,.005,.006,.028,.002)
  for i in range(3):pin('SideRed' if i==0 else 'Dots',side*.022,.05+i*.006,-.029,.0014,.001,True)
 outline('Grip',[(-34,37),(18,23),(1,-29),(-5,-76),(-37,-80),(-46,-71),(-24,1)],.036,edge=.005)
 for i in range(8):box('Rubber',0,-.008-i*.008,-.014-i*.0019,.037,.003,.036)
 cord('Frame',[(0,.024,.01),(0,-.004,.023),(0,-.006,.051),(0,.025,.066)],.004)
 cord('Trigger',[(0,.028,.026),(0,.014,.024),(0,.004,.031)],.003)
 if bull:
  outline('Stock',[(-301,69),(-290,80),(35,80),(102,47),(35,21),(-54,0),(-202,2),(-278,-53),(-301,-49)],.054,edge=.007)
  cord('Olive',[(0,.04,.116),(0,-.058,.06),(0,-.069,-.012)],.014)
  pin('Olive',0,-.006,.222,.016,.06)
  box('Olive',0,-.006,.222,.033,.115,.036,.009)
 elif mp or name in ('CheyTac','AWM','ACR'):
  for x in (-.016,.016):pin('Frame',x,.05,-.153,.007,.238)
  outline('Stock',[(-273,76),(-158,76),(-120,52),(-168,31),(-222,22),(-254,-34),(-273,-33)],.04,edge=.005)
  if optic:box('Stock',0,.078,-.206,.047,.022,.136,.008)
 else:
  outline('Stock',[(-288,65),(-265,74),(-128,74),(-76,54),(-32,58),(-22,22),(-94,14),(-264,-42),(-288,-42)],.046,edge=.006)
  if wood:
   for j in range(5):cord('Grain',[(.023,.026+j*.008+.003*math.sin(i+j),-.267+i*.012) for i in range(14)],.00065)
 box('Stock',0,.015,-.279 if mp or optic and name!='Kar98' else -.29,.047,.109,.012,.004)
 if tube:
  box('Gate',0,.021,.117,.019,.004,.077)
  pin('Hull',0,0,.007,.01,.051)
  pin('Brass',0,0,-.026,.0102,.016)
  pin('Brass',0,0,-.034,.011,.002)
  pin('Primer',0,0,-.035,.003,.001)
  pin('Bore',0,.039,.412,.012,.53)
 elif name=='Kar98':
  pin('Mag',0,.061,.044,.006,.046)
  pin('Brass',0,.061,.02,.007,.005)
  outline('Walnut',[(-55,42),(460,50),(423,31),(101,15),(-52,21)],.05,edge=.006)
 else:
  # Curved magazine edges, stamped channels and base plate
  h=80 if optic else 153 if ak or mp else 108 if name=='FAL' else 131
  curve=49 if ak else 28 if mp else 11
  d=21 if mp else 33
  def edge(i):return mag*1000+curve*(i/10)**2
  outline('Mag',[(edge(i)+sign*d,32-i*h/10) for sign in (1,-1) for i in (range(11) if sign==1 else range(10,-1,-1))],.028,edge=.002)
  for side in (-1,1):
   for z in (-.014,0,.014):
    cord('Ports',[(side*.014,.032-i*h/10000,edge(i)/1000+z) for i in range(2,11)],.0016)
  box('Mag',0,.032-h/1000,edge(10)/1000,.032,.007,d*.0022)
 # Fore-end, heat shield, vents, top rail and barrel
 pin('Bore',0,.068,(L+.14)/2,.011,L-.14)
 if not bull:
  box('Pump',0,.057,(fore+.146)/2,.053,.055,fore-.146,.01)
  for i in range(int((fore-.16)/.014)):
   z=.162+i*.014
   if name=='M16':pin('Grip',0,.059,z,.034,.007)
   elif not wood:box('Ribs',0,.057,z,.056,.055,.005,.002)
   for side in (-1,1):
    if i%2==0:pin('Bore',side*.027,.069,z,.004,.002,True)
 if bull:
  box('Olive',0,.061,.222,.049,.048,.169,.009)
  for i in range(14):box('Grip',0,.09,.118+i*.01,.027,.009,.006)
 if ak:
  for i in range(11):box('Grip',0,.086,-.033+i*.011,.026,.004,.006,.001)
 if ak or mp:pin('Frame',0,.084,(fore+.113)/2,.01,fore-.113)
 if optic or name in ('M4','ACR'):
  for i in range(21):box('Inset',0,.09,-.044+i*.009,.023,.008,.005)
 for z in (fore,L-.066,L-.042,L-.01):pin('Chamber',0,.068,z,.015,.009)
 pin('Frame',0,.068,L-.024,.016,.048)
 for i in range(4):box('Bore',0,.068,L-.01-i*.009,.033,.011,.005)
 ring('Steel',.068,L,.012,.002)
 pin('Bore',0,.068,L,.009,.001)
 if name in ('Barrett','CheyTac'):
  box('Frame',0,.068,L-.03,.071,.042,.07,.005)
  for i in range(3):box('Bore',0,.068,L-.012-i*.019,.072,.029,.009)
  for sign in (-1,1):cord('Grip',[(sign*.017,.04,fore-.04),(sign*.033,.009,fore-.03),(sign*.034,.007,fore+.156)],.008)
 if tube:
  for i in range(6):
   z=.012+i*.022
   box('SideRed',-.037,.058,z,.019,.066,.019,.008)
   box('SideGold',-.037,.028,z,.02,.013,.02,.005)
   box('Rubber',-.037,.05,z,.022,.015,.021,.003)
  for side in (-1,1):pin('SideRed',side*.01,.125,-.034,.002,.002)
 if name=='Barrett':
  for side in (-1,1):cord('Grip',[(side*.019,.086,.158),(side*.019,.111,.173),(side*.019,.111,.262),(side*.019,.086,.282)],.005)
 if bolt:
  cord('Handle',[(0,.069,.014),(.041,.076,.014),(.063,.034,-.011)],.006)
  pin('Handle',.062,.034,-.011,.012,.024,True)
 elif not tube:
  z=.21 if mp else -.048 if name in ('ACR','M16') else .09
  pin('Handle',.031 if ak else -.031,.073,z,.006,.039,True)
  box('Handle',.05 if ak else -.05,.074,z,.012,.014,.026,.003)
 if optic:
  y=.135
  for z in (.018,.135):
   box('Grip',0,.101,z,.031,.034,.025)
   ring('Optic',y,z,.021,.004)
   for side in (-1,1):pin('Optic',side*.023,y,z,.004,.009,True)
  flare=.029 if name=='Kar98' else .039
  shell('Optic',y,[(-.101,.026),(-.099,.029),(-.05,.029),(-.026,.019),(.139,.019),(.195,flare),(.244,flare),(.248,flare-.002),(.248,flare-.005),(.196,flare-.005),(.14,.017),(-.03,.017),(-.067,.023),(-.101,.023),(-.101,.026)])
  for i in range(8):ring('Optic',y,-.096+i*.004,.029,.0013)
  for z in (-.04,.04,.096,.204,.23):ring('Optic',y,z,flare if z>.18 else .02,.0014)
  pin('Optic',.025,y,.067,.015,.026,True)
  for i in range(6):box('Optic',0,.154+i*.003,.067,.029,.0026,.029,.001)
  for i in range(7):box('Dots',-.012+i*.004,.167,.052,.00085,.002,.0008,.0001)
  shell('Ocular',y,[(-.111,.024),(-.111,.029),(-.108,.031),(-.1,.031),(-.1,.024),(-.111,.024)])
  ring('Brass',y,-.11,.024,.00045)
  for axis in range(2):
   box('Reticle',0,y,-.108,.00019 if axis else .048,.048 if axis else .00019,.0001,.00002)
  if name!='Kar98':
   for j in range(1,8):box('Reticle',0,y-.0021*j,-.108,.002+.001*j,.00021,.00012,.00002)
   for j in (-3,-2,-1,1,2,3):box('Reticle',j*.004,y,-.108,.00023,.0016,.00012,.00002)
 else:
  z=fore if not mp else fore+.024
  if name=='M16':
   outline('Grip',[(-53,81),(-35,115),(75,115),(102,79),(90,79),(69,103),(-30,103),(-42,81)],.023)
  if ak or bull:
   box('Frame',0,.096,.092,.032,.023,.098,.003)
   for i in range(6):box('Chamber',0,.109,.066+i*.012,.022,.004,.006)
   for side in (-1,1):
    box('Frame',side*.009,.117,.046,.011,.021,.009)
    box('Grip',side*.01,.117,z,.004,.022,.009,.001)
  else:
   ring('Frame',.125,-.032,.009 if not tube else .006,.0023)
   box('Frame',0,.097,-.032,.016,.038,.017)
   for side in (-1,1):
    box('Frame',side*.016,.112,-.032,.004,.036,.022,.002)
    pin('Chamber',side*.02,.111,-.032,.008,.006,True)
    if name in ('FAL','ACR'):box('Grip',side*.01,.119,z,.003,.024,.012)
  cord('Frame',[(0,.075,z-.025),(0,.112,z),(0,.073,z+.012)],.004)
  box('Frame',0,.116,z,.003,.018,.004)
  if mp:ring('Frame',.125,z,.014,.0026)
  if tube:pin('SideRed',0,.125,z,.002,.003)
 export(dest/(name+'.fbx'))

for model in [["FAL",0.79,0.106,0.48],["Kar98",0.83,0.04,0.46],["M16",0.71,0.105,0.46],["MP5",0.356,0.104,0.29],["ACR",0.63,0.105,0.422],["AK74U",0.415,0.11,0.31],["AKM",0.66,0.11,0.39],["AUG",0.55,-0.132,0.29],["AWM",0.92,0.107,0.47],["Barrett",1.04,0.11,0.51],["M4",0.722,0.11,0.355],["CheyTac",1.02,0.104,0.48]]:
 print(model,flush=True)
 build(*model)
