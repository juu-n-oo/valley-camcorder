"""Rebuild from tools/unity with the project's bpy and gbb_art helpers."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from gbb_art import bpy,groups,box,pin,outline,cord,export,math,Path
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/FieldArms'
dest.mkdir(exist_ok=True)
import fal_furniture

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
 if name=='AUG':
  from aug_visual import model
  return model(dest/'AUG.fbx')
 tube=name=='M4'
 mp=name=='MP5'
 # Visual profiles in the prop rig's side plane. Preserve hand and muzzle anchors.
 receivers={
 'M16':[(-68,32),(-59,73),(-40,82),(136,82),(156,75),(152,23),(75,13),(55,27),(0,23)],
 'MP5':[(-67,32),(-62,70),(-47,77),(147,77),(171,58),(130,44),(121,14),(84,15),(69,28),(8,18)],
 'FAL':[(-69,35),(-45,78),(157,78),(157,33),(129,19),(62,26),(4,17)],
 'AKM':[(-63,42),(-51,71),(152,72),(165,52),(140,22),(71,27),(14,21)],
 'AK74U':[(-65,28),(-56,74),(145,74),(162,50),(142,23),(64,25),(16,21)],
 'Barrett':[(-72,24),(-72,74),(-58,85),(165,85),(170,33),(121,14),(85,14),(61,26),(0,21)],
 'ACR':[(-65,28),(-65,76),(-57,85),(163,85),(163,38),(132,15),(85,12),(66,26),(5,22)],
 'M4':[(-65,32),(-37,77),(-24,84),(161,84),(158,30),(56,25),(9,18)],
 'AWM':[(-77,38),(-50,73),(152,73),(165,47),(132,13),(75,15),(50,22),(-7,17)],
 'Kar98':[(-66,32),(-43,68),(-10,75),(142,75),(161,53),(118,27),(49,17),(-1,18)],
 'CheyTac':[(-73,24),(-65,79),(-37,84),(153,84),(159,51),(141,21),(89,12),(55,26),(12,24)]}
 outline('Frame',receivers[name],.044,edge=.002 if ak or name=='Barrett' else .004)
 pin('Chamber',0,.068,.05,.018 if not bolt else .020,.211)
 length={'MP5':.064,'M16':.081,'M4':.093,'Kar98':.108,'Barrett':.142,'CheyTac':.132}.get(name,.099)
 if name!='FAL':
  box('Bore',.022,.061,.061,.002,.027,length+.006,.001)
  box('Slide',.023,.061,.061,.002,.022,length,.0008)
 if tube or name=='Barrett':
  pin('Slide',.034,.062,.096,.005,.025,True)
  pin('Slide',.047,.062,.096,.008,.014,True)
 if ak:
  outline('Selector',[(-18,47),(-9,50),(68,48),(79,44),(79,39),(43,37),(13,40),(-15,38)],.003,.027)
  box('Selector',.03,.043,.073,.008,.007,.017,.001)
  for i in range(3):
   for side in (-1,1):pin('Bore',side*.022,.04,.116+i*.011,.0025,.002,True)
 if name=='M16':
  cord('Frame',[(.026,.066,.012),(.029,.078,.019),(.029,.078,.111),(.025,.066,.116)],.003)
  pin('Frame',.027,.044,.068,.004,.089)
  box('Cover',.027,.058,.068,.0025,.027,.086,.001)
  box('Cover',.029,.064,.069,.003,.009,.016,.001)
  for k in range(3):pin('Cover',.027,.044,.035+k*.032,.0044,.012)
 if name=='MP5':
  for side in (-1,1):
   box('Grip',side*.022,.046,.043,.003,.005,.147,.001)
   pin('Bore',side*.023,.037,.115,.003,.002,True)
 if name=='FAL':
  fal_furniture.fittings()
 else:
  for side in (-1,1):
   for z in (-.037,.018,.079,.141):
    pin('Chamber',side*.022,.036,z,.004,.003,True)
    pin('Bore',side*.024,.036,z,.002,.001,True)
   pin('Frame',side*.024,.044,-.012,.008,.006,True)
   if not optic and not tube and not ak:box('Selector',side*.028,.044,-.023,.005,.006,.028,.002)
   if not optic and not tube and not ak:
    for i in range(3):pin('SideRed' if i==0 else 'Dots',side*.022,.05+i*.006,-.029,.0014,.001,True)
  outline('Grip',[(-34,37),(18,23),(1,-29),(-5,-76),(-37,-80),(-46,-71),(-24,1)],.036,edge=.005)
  for i in range(8):box('Rubber',0,-.008-i*.008,-.014-i*.0019,.037,.003,.036)
  cord('Frame',[(0,.024,.01),(0,-.004,.023),(0,-.006,.051),(0,.025,.066)],.004)
  cord('Trigger',[(0,.028,.026),(0,.014,.024),(0,.004,.031)],.003)
 # Separate rear silhouettes, keeping the rear plane used by ShoulderEnd.
 if name=='FAL':
  fal_furniture.shoulder()
 elif mp:
  for x in (-.016,.016):box('Stock',x,.055,-.155,.009,.014,.226,.003)
  outline('Stock',[(-273,70),(-243,70),(-230,54),(-255,18),(-263,-33),(-274,-33)],.039,edge=.004)
 elif name=='AK74U':
  for a,b in [(.071,.058),(-.035,.03)]:
   cord('Stock',[(0,a,-.283),(0,b,-.08),(0,.046,-.055)],.0085)
  box('Stock',0,.016,-.282,.032,.113,.013,.004)
  box('Stock',0,.046,-.062,.04,.058,.028,.003)
 elif name=='CheyTac':
  for y in (.061,.029):pin('Stock',0,y,-.164,.009,.214)
  box('Stock',0,.019,-.254,.04,.089,.039,.006)
  outline('Stock',[(-242,92),(-131,92),(-116,73),(-150,55),(-232,55)],.046,edge=.008)
  pin('Grip',0,-.039,-.242,.011,.038,True)
 elif name=='AWM':
  outline('Stock',[(-275,76),(-137,76),(-63,55),(-36,56),(-26,25),(-60,5),(-120,33),(-218,16),(-265,-32),(-275,-32)],.045,edge=.006)
  outline('Stock',[(-211,31),(-173,30),(-93,-35),(-34,-38),(-30,-62),(-103,-58)],.033,edge=.005)
  box('Stock',0,.082,-.194,.043,.025,.119,.009)
 elif name=='ACR':
  outline('Stock',[(-286,75),(-149,75),(-91,63),(-53,65),(-53,24),(-154,21),(-192,39),(-246,6),(-267,-38),(-286,-39)],.044,edge=.005)
  box('Stock',0,.08,-.184,.048,.017,.122,.006)
  box('Grip',0,.045,-.074,.049,.052,.024,.004)
 elif name=='Barrett':
  outline('Stock',[(-273,83),(-65,83),(-61,23),(-155,23),(-198,-8),(-246,-12),(-262,-39),(-273,-39)],.044,edge=.003)
  box('Stock',0,.087,-.177,.047,.013,.149,.004)
  for side in (-1,1):
   for j in range(5):box('Bore',side*.022,.048,-.24+j*.029,.002,.013,.019,.001)
 else:
  profiles={
  'AKM':[(-287,49),(-187,58),(-91,47),(-50,63),(-37,26),(-149,6),(-285,-43)],
  'M16':[(-287,79),(-75,79),(-54,68),(-45,36),(-94,31),(-287,-39)],
  'M4':[(-287,59),(-221,65),(-131,50),(-67,58),(-47,53),(-32,24),(-115,13),(-218,-7),(-287,-42)],
  'Kar98':[(-273,57),(-162,63),(-92,44),(-50,49),(-10,18),(-44,-4),(-100,4),(-234,-29),(-273,-44)]}
  outline('Stock',profiles[name],.046,edge=.006)
  if wood:
   for side in (-1,1):
    for j in range(4):cord('Grain',[(side*.023,.016+j*.005+.002*math.sin(i+j),-.26+i*.011) for i in range(14)],.00042)
  if name=='Kar98':
   for side in (-1,1):pin('Chamber',side*.023,.018,-.19,.012,.002,True)
 if name!='FAL':
  rear=-.279 if mp or optic and name!='Kar98' else -.29
  box('Stock',0,.015,rear,.047,.109,.012,.004)
  for i in range(10):box('Stock',0,-.03+i*.01,rear-.0056,.039,.002,.0014,.00035)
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
  if name!='FAL':
   for side in (-1,1):
    for z in (-.014,0,.014):
     cord('Ports',[(side*.014,.032-i*h/10000,edge(i)/1000+z) for i in range(2,11)],.0016)
  box('Mag',0,.032-h/1000,edge(10)/1000,.032,.007,d*.0022)
 # Fore-end, heat shield, vents, top rail and barrel
 def moving(key):return 'Recoil'+key if name=='Barrett' else key
 pin(moving('Bore'),0,.068,(L+.14)/2,.011,L-.14)
 end=fore*1000
 if name=='M16':
  # Triangular taper with recessed vents and a narrow front collar.
  outline('Pump',[(146,83),(end-14,78),(end,73),(end,45),(end-12,39),(162,27),(146,30)],.052,edge=.009)
  for k in range(12):
   z=.17+k*.023
   for side in (-1,1):box('Bore',side*.026,.065,z,.002,.007,.014,.0008)
  pin('Grip',0,.059,fore,.029,.015)
 elif name=='Kar98':
  outline('Pump',[(146,71),(210,68),(247,76),(end,75),(end+174,57),(end+170,42),(253,31),(146,29)],.051,edge=.009)
  for z in (.235,.437,.61):box('Frame',0,.054,z,.054,.05,.015,.007)
 elif ak:
  outline('Pump',[(146,59),(end,61),(end-7,35),(end-38,27),(185,28),(157,36)],.053,edge=.008)
  box('Pump',0,.079,(fore+.156)/2,.042,.029,fore-.171,.009)
  for side in (-1,1):
   for k in range(3 if name=='AK74U' else 5):
    box('Bore',side*.021,.065,.186+k*.036,.004,.009,.018,.0015)
  for z in (.154,fore-.01):box('Frame',0,.06,z,.055,.066,.012,.005)
 elif mp:
  outline('Pump',[(151,77),(end,80),(end,28),(end-18,21),(168,38)],.052,edge=.01)
  for side in (-1,1):pin('Frame',side*.026,.048,fore-.014,.004,.002,True)
 elif name=='CheyTac':
  pin('Pump',0,.059,(fore+.146)/2,.033,fore-.146)
  for z in (.169,.32,fore-.017):ring('Frame',.059,z,.034,.003)
  for side in (-1,1):
   for i in range(6):
    box('Bore',side*.033,.059,.19+i*.047,.002,.012,.032,.0009)
 elif name=='Barrett':
  outline('Pump',[(146,84),(end,84),(end,33),(168,26)],.054,edge=.003)
  for side in (-1,1):
   for k in range(9):outline('Bore',[(181+k*35,71),(199+k*35,71),(187+k*35,42),(169+k*35,42)],.0015,side*.027,.0004)
  for z in (.555,.706,.858):ring('Chamber',.068,z,.012,.0015)
 elif name=='AWM':
  outline('Pump',[(145,68),(end,71),(end,35),(end-27,29),(154,25)],.054,edge=.006)
  for side in (-1,1):
   for k in range(4):box('Grip',side*.027,.045,.185+k*.075,.002,.011,.041,.001)
  box('Bore',0,.028,.32,.022,.005,.256,.001)
 elif name=='FAL':
  fal_furniture.forearm()
 else:
  box('Pump',0,.057,(fore+.146)/2,.053,.055,fore-.146,.01)
  if tube:
   for k in range(14):box('Ribs',0,.05,.169+k*.012,.055,.044,.003,.001)
  else:
   for k in range(13):
    box('Inset',0,.086,.17+k*.019,.024,.008,.01,.001)
    for side in (-1,1):box('Bore',side*.026,.055,.174+k*.019,.002,.014,.011,.0008)
 if ak:
  for i in range(11):box('Grip',0,.086,-.033+i*.011,.026,.004,.006,.001)
 if mp:pin('Frame',0,.084,(fore+.113)/2,.01,fore-.113)
 if name in ('AWM','Barrett','CheyTac','M4','ACR'):
  for i in range(21):box('Inset',0,.09,-.044+i*.009,.023,.008,.005)
 for z in (fore,L-.066,L-.042,L-.01):pin(moving('Chamber'),0,.068,z,.015,.009)
 pin(moving('Frame'),0,.068,L-.024,.016,.048)
 for i in range(4):box(moving('Bore'),0,.068,L-.01-i*.009,.033,.011,.005)
 ring(moving('Steel'),.068,L,.012,.002)
 pin(moving('Bore'),0,.068,L,.009,.001)
 if name=='FAL':
  # Same high-chroma toy finish as the scan set. Recessed two-step
  # sleeve with a clear centre. Keep the projectile anchor at the lip.
  shell('Orange',.068,[(L-.028,.0158),(L-.0275,.0169),(L-.025,.0174),
        (L-.023,.01695),(L-.004,.01695),(L-.002,.0174),(L,.0168),
        (L+.0006,.0158),(L+.0006,.0102),(L,.0099),(L-.0005,.01025),
        (L-.0005,.0158),(L-.028,.0158)])
 if name in ('Barrett','CheyTac'):
  box(moving('Frame'),0,.068,L-.03,.071,.042,.07,.005)
  for i in range(3):box(moving('Bore'),0,.068,L-.012-i*.019,.072,.029,.009)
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
 elif name=='M16':
  box('Handle',0,.081,-.053,.012,.007,.071,.001)
  box('Handle',0,.081,-.088,.055,.009,.011,.002)
  for side in [-1,1]:
   box('Handle',side*.024,.081,-.083,.008,.01,.013,.0018)
   for i in range(4):box('Handle',side*(.012+.003*i),.081,-.094,.001,.007,.001,.00025)
 elif name=='Barrett':
  # The exposed knob is part of the travelling action.
  pass
 elif not tube and name!='FAL':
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
  # Cosmetic ocular trim belongs to the glass, never to the cartridge mesh.
  ring('Ocular',y,-.11,.024,.00045)
  for axis in range(2):
   box('Reticle',0,y,-.108,.00019 if axis else .048,.048 if axis else .00019,.0001,.00002)
  if name!='Kar98':
   for j in range(1,8):box('Reticle',0,y-.0021*j,-.108,.002+.001*j,.00021,.00012,.00002)
   for j in (-3,-2,-1,1,2,3):box('Reticle',j*.004,y,-.108,.00023,.0016,.00012,.00002)
 elif name=='FAL':
  fal_furniture.sights()
  fal_furniture.walnut(dest)
 else:
  z=fore if not mp else fore+.024
  if name=='M16':
   outline('Grip',[(-53,81),(-35,115),(75,115),(102,79),(90,79),(69,103),(-30,103),(-42,81)],.023)
  if ak:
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
    if name=='ACR':box('Grip',side*.01,.119,z,.003,.024,.012)
  cord('Frame',[(0,.075,z-.025),(0,.112,z),(0,.073,z+.012)],.004)
  box('Frame',0,.116,z,.003,.018,.004)
  if mp:ring('Frame',.125,z,.014,.0026)
  if tube:pin('SideRed',0,.125,z,.002,.003)
 export(dest/(name+'.fbx'),fal_furniture.unwrap if name=='FAL' else None)

for model in [["FAL",0.79,0.106,0.48],["Kar98",0.83,0.04,0.46],["M16",0.71,0.105,0.46],["MP5",0.356,0.104,0.29],["ACR",0.63,0.105,0.422],["AK74U",0.415,0.11,0.31],["AKM",0.66,0.11,0.39],["AUG",0.32,-0.132,0.22],["AWM",0.92,0.107,0.47],["Barrett",1.04,0.11,0.51],["M4",0.722,0.11,0.355],["CheyTac",1.02,0.104,0.48]]:
 if "--only" in sys.argv and model[0] not in sys.argv[sys.argv.index("--only")+1:]:continue
 print(model,flush=True)
 build(*model)
