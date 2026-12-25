"""Blender visual meshes + original synthesized foley for ZULY 00. Run with bpy, numpy."""
from gbb_art import box, pin, cord, outline, groups, export, foley, bpy, math, sys, Path
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Eagle'
dest.mkdir(exist_ok=True)
# Faceted nose, shallow spine and scalloped side channel.
outline('Barrel',[(-17,43),(-17,59),(-9,79),(-6,82),(6,82),(9,79),(17,59),(17,43),(10,40),(-10,40)],.131,.122, .0014,True)
box('Barrel',0,.081,.122,.017,.004,.13,.001)
for i in range(12):
 box('Barrel',0,.0835,.065+i*.009,.017,.0025,.006,.0004)
outline('Frame',[(66,43),(178,43),(178,32),(69,32)],.024)
for i in range(11):
 box('Inset',0,.031,.075+i*.0098,.026,.004,.0055,.0005)
pin('Chamber',0,.065,.032,.015,.06)
for s in (-1,1):
 for i in range(4):
  box('Bore',s*.0117,.073,.162+i*.006,.001,.012,.0035,.00045)
  # Follow the sloped shoulder.
  bpy.context.object.rotation_euler.y=-s*.38
 outline('Slide',[(-61,40),(-61,65),(-57,75),(-51,81),(4,81),(5,68),(7,63),(10,61),(155,61),(155,40)],.0038,s*.0162,.00085)
 box('Slide',s*.016,.060,.082,.0045,.002,.144,.00065)
 for i in range(13):
  box('Ribs',s*.0181,.054,-.054+i*.0044,.0007,.027,.0011,.00022,-.085)
 pin('Ribs',s*.019,.069,-.047,.0075,.0035,True)
 outline('Ribs',[(-48,62),(-31,62),(-27,57),(-24,57),(-22,68),(-24,73),(-46,76)],.004,s*.021,.001)
 pin('Slide',s*.023,.069,-.047,.0038,.0016,True)
 box('Bore',s*.024,.069,-.047,.0008,.001,.006,.0002,.67)
 for i in range(7):box('Slide',s*.0235,.06+i*.00175,-.027,.0014,.0008,.006,.0002,-.08)
 pin('Frame',s*.016,.026,.062,.0043,.002,True)
 pin('Frame',s*.016,.034,.062,.0046,.002,True)
 pin('Frame',s*.018,.004,.018,.003,.002,True)
 outline('Rubber',[(-13,23),(19,23),(4,-56),(-40,-49),(-28,31),(-15,31)],.005,s*.016,.0018)
 pin('Frame',s*.019,-.017,-.009,.007,.0016,True)
 pin('Frame',s*.019,-.035,-.029,.0023,.001,True)
 box('Bore',s*.0196,-.035,-.029,.0005,.0006,.003,.0001,.72)
 # Fine crossed checkering, with clearance around the inset medallion.
 verts=[];faces=[]
 for row in range(-17,18):
  for col in range(-8,9):
   z=col*.0018+(row%2)*.0009
   y=row*.0019
   if z*z+y*y<.000066:continue
   start=len(verts)
   for dz,dy,h in [(0,.001,0),(.001,0,0),(0,-.001,0),(-.001,0,0),(0,0,.00036)]:
    verts.append((-s*(.01845+h),.009-z-.194*y-dz,-.017+y+dy))
   for k in range(4):
    tri=(start+k,start+(k+1)%4,start+4)
    faces.append(tri if s<0 else tri[::-1])
 data=bpy.data.meshes.new('Checkering')
 data.from_pydata(verts,[],faces)
 o=bpy.data.objects.new('Checkering',data);bpy.context.collection.objects.link(o)
 groups['Rubber'].append(o)
 outline('Sight',[(-51,82),(-51,92),(-46,92),(-37,84),(-37,82)],.009,s*.0085)
 pin('Dots',s*.0068,.089,-.0512,.00115,.0008)
box('Slide',0,.062,-.028,.032,.04,.067,.005)
box('Slide',0,.046,.05,.031,.009,.205,.002)
box('Sight',0,.083,-.044,.028,.004,.016)
outline('Barrel',[(166,84),(174,93),(178,93),(179,84)],.0045)
pin('Dot',0,.089,.170,.00145,.0018)
outline('Frame',[(-89,31),(-87,34),(-68,39),(-58,44),(69,44),(69,29),(28,29),(23,25),(19,22),(-30,15),(-37,24),(-43,29),(-51,31)],.031,edge=.0016)
outline('Hammer',[(-77,69),(-71,63),(-63,49),(-57,46),(-57,70),(-74,72)],.012)
for i in range(6):box('Hammer',0,.071+i*.00032,-.074+i*.002,.012,.0015,.001,.0003)
# Grip and heel are parallel to the removable magazine.
outline('Frame',[(31,31),(26,17),(12,-47),(13,-56),(-43,-46),(-39,-32),(-33,16),(-42,34)],.032,edge=.002)
# A flared heel covers the magazine channel until the magazine comes free.
box('Frame',0,-.055,-.0148,.035,.019,.054,.002,math.radians(11))
box('Frame',0,-.063,-.0163,.039,.006,.056,.0015,math.radians(11))
box('Frame',0,-.016,-.0065,.030,.093,.055,.003,math.radians(11))
outline('Frame',[(24,34),(20,27),(-12,27),(-15,33)],.005,-.018)
for i in range(3):box('Frame',-.021,.028+i*.0018,.002,.001,.001,.024,.0002)
pin('Slide',-.021,.031,.02,.0036,.002,True)
outline('Frame',[(73,32),(66,22),(64,16),(64,5),(66,1),(66,-1),(27,-1),(20,-5),(17,-10),(14,-10),(16,5),(21,5),(28,2),(59,2),(61,5),(61,17),(57,23),(50,30)],.012,edge=.00085)
outline('Trigger',[(36,30),(30,22),(31,17),(33,12),(37,8),(42,6),(43,7),(39,12),(37,17),(37,22),(41,30)],.009,edge=.0009)
pin('Orange',0,.065,.192,.011,.012)
pin('Bore',0,.065,.198,.0078,.001)
# Magazine in a separate local space with an open witness channel
box('Mag',0,0,0,.022,.102,.032,.002)
box('Mag',0,-.054,0,.039,.006,.055,.0014)
for s in (-1,1):
 box('Mag',s*.006,0,.019,.004,.10,.006)
 box('Mag',s*.0108,0,.012,.002,.096,.003)
 for i in range(5):pin('Ports',s*.011,.031-.014*i,-.007,.0018,.001,True)
box('Ports',0,0,.016,.008,.101,.001,.0002)
box('Follower',0,0,0,.008,.003,.006,.0004)
cord('Spring',[(.0028*math.cos(t*.42),t*.00049,.0028*math.sin(t*.42)) for t in range(201)],.00046)
export(dest/'Eagle.fbx')
if '--mesh-only' not in sys.argv:foley(dest,608,{
 'Vent':[(0,.06,230,.85,2),(.002,.086,1600,.68,1),(.026,.034,920,.55,0),(.079,.052,580,.48,0)],
 'Fabric':[(0,.19,420,.38,3),(.066,.18,850,.29,3),(.174,.046,430,.27,0)],
 'Latch':[(0,.039,1450,.52,0),(.032,.086,460,.37,1)],
 'Seat':[(0,.11,380,.32,3),(.09,.061,310,.6,2),(.104,.068,990,.54,0)],
 'Rack':[(0,.095,730,.44,1),(.052,.064,1580,.36,0),(.14,.052,530,.53,0),(.149,.045,1080,.42,1)],
 'Draw':[(0,.21,570,.36,3),(.115,.055,820,.41,0),(.176,.056,1220,.23,0)]
})
