'''Glock 18 visual game prop and dedicated short effects. Run with Blender Python.'''
from gbb_art import box, pin, cord, outline, groups, export, foley, bpy, math, sys, Path
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Glock'
if '--stage' in sys.argv:dest=Path(sys.argv[sys.argv.index('--stage')+1])
dest.mkdir(exist_ok=True)
# Slide with a recessed breech, backplate and selector on the left.
box('Slide',0,.057,.042,.029,.017,.191,.0017)
box('Slide',0,.068,.087,.029,.013,.101,.0016)
box('Slide',0,.068,-.032,.029,.013,.043,.0016)
box('Slide',-.012,.069,.013,.005,.011,.051,.0009)
box('Hood',.001,.068,.013,.025,.011,.046,.0011)
box('Ribs',.0146,.063,-.001,.001,.003,.024,.00032)
box('PortShadow',0,.075,.098,.012,.001,.042,.00042)
for i in range(4):box('PortEdge',0,.0756,.083+i*.009,.012,.001,.003,.00035)
for side in (-1,1):
 box('Bore',side*.0162,.038,.108,.0007,.003,.057,.0003)
 pin('Ribs',side*.016,.041,.027,.0018,.0015,True)
pin('Barrel',0,.064,.091,.0088,.10)
pin('Orange',0,.064,.144,.008,.012)
pin('MuzzleDark',0,.064,.150,.0057,.0008)
pin('Frame',0,.046,.136,.006,.006)
pin('Bore',0,.046,.139,.003,.001)
box('Backplate',0,.062,-.054,.020,.018,.002,.0009)
for i in range(6):box('Ribs',0,.056+i*.002,-.055,.017,.0007,.001,.0002)
for s in (-1,1):
 for i in range(7):box('Ribs',s*.01455,.061,-.045+i*.004,.001,.022,.0015,.00032)
 box('Sight',s*.008,.077,-.041,.008,.007,.009,.0008)
 box('Dots',s*.005,.077,-.0457,.0012,.0045,.0007,.0002)
 pin('Frame',s*.015,.038,.024,.002,.001,True)
 box('Inset',s*.015,.041,.045,.002,.009,.005,.0004,.29)
 box('Bore',s*.014,.038,.107,.002,.004,.058)
box('Sight',0,.074,-.041,.024,.003,.01)
box('Dots',0,.075,-.046,.011,.0012,.0007,.0002)
box('Sight',0,.077,.128,.004,.007,.007,.0006)
pin('Dot',0,.077,.124,.00145,.001)
# The fitted slide replaces Ribs on the scanned prop. Carry both flanges
# with the selector; leave the rotating centre on the existing local axle.
pin('Selector',-.0135,.061,-.037,.0039,.0095,True)
pin('Selector',-.01755,.061,-.037,.0081,.002,True)
box('Selector',-.019,.061,-.037,.004,.022,.005,.001,.55)
# Molded lower frame, dished backstrap, three finger grooves.
outline('Frame',[(-56,48),(137,48),(137,31),(75,31),(64,28),(23,28),(21,20),(25,10),(23,2),(20,-3),(17,-9),(17,-15),(19,-19),(14,-25),(12,-34),(14,-38),(9,-45),(8,-53),(11,-60),(-44,-51),(-44,-44),(-41,-28),(-33,-10),(-30,10),(-32,21),(-40,30),(-53,33),(-57,38)],.031,edge=.002)
box('Frame',0,.042,.108,.032,.013,.055,.002)
box('Inset',0,.034,.108,.026,.004,.053,.001)
outline('Frame',[(76,33),(69,22),(69,6),(72,0),(30,0),(22,-3),(18,4),(24,9),(30,5),(59,5),(63,8),(64,17),(59,26),(53,31)],.012,edge=.0012)
outline('Trigger',[(32,29),(33,20),(39,12),(46,8),(47,10),(42,15),(39,22),(40,30)],.009)
box('Trigger',0,.018,.041,.002,.016,.004,.0007,-.44)
for i in range(7):box('Inset',0,.007+i*.0024,.069,.011,.0008,.001,.0002)
box('Frame',0,-.020,-.008,.020,.079,.054,.003,math.radians(11))
for i in range(3):
 for j in range(4):box('Rubber',0,-.008-i*.019-j*.002,.018-i*.0045,.023,.001,.002,.00035)
box('Ribs',-.016,.033,.002,.003,.006,.018)
for i in range(3):box('Bore',-.018,.031+i*.002,.002,.001,.001,.014,.0003)
box('Inset',-.017,.009,.016,.004,.008,.006,.0006,.32)
for s in (-1,1):
 outline('Rubber',[(11,9),(-23,14),(-39,-42),(-1,-48)],.001,s*.0156,.00035)
 verts=[];faces=[]
 for i in range(33):
  for j in range(16):
   y=.007-i*.00155
   z=-.020+j*.0017-i*.00039
   start=len(verts)
   for u,v,h in [(0,.00075,0),(.0008,0,0),(0,-.00075,0),(-.0008,0,0),(0,0,.00039)]:
    verts.append((-s*(.016+h),-z-u,y+v))
   for k in range(4):
    tri=(start+k,start+(k+1)%4,start+4)
    faces.append(tri if s<0 else tri[::-1])
 data=bpy.data.meshes.new('Texture')
 data.from_pydata(verts,[],faces)
 o=bpy.data.objects.new('Texture',data);bpy.context.collection.objects.link(o)
 groups['Rubber'].append(o)
 box('Bore',s*.0166,-.034,-.017,.001,.009,.014,.0004,.19)
# Extended magazine with exposed channel and feed lips.
box('Mag',0,-.034,0,.022,.17,.032,.002)
for s in (-1,1):
 box('Mag',s*.0075,-.034,.019,.007,.17,.006,.001)
 box('Mag',s*.008,.052,.01,.004,.009,.02,.001)
 box('Ports',s*.011,.021,.011,.001,.007,.009,.0004)
 for i in range(7):pin('Ports',s*.011,.043-i*.023,-.007,.0015,.001,True)
box('Mag',0,-.120,0,.028,.009,.047,.002)
box('Ports',0,-.034,.016,.008,.168,.001,.0002)
box('Follower',0,0,0,.008,.003,.006,.0004)
cord('Spring',[(.0028*math.cos(t*.59),t*.00049,.0028*math.sin(t*.59)) for t in range(201)],.00038)
export(dest/'Glock.fbx')
if '--mesh-only' not in sys.argv:foley(dest,1818,{
 'Vent':[(0,.027,865,.79,0),(.001,.049,245,.95,2),(.003,.082,1850,.88,1),(.014,.05,1140,.63,0),(.045,.042,622,.54,2),(.052,.036,1870,.32,1)],
 'Draw':[(0,.133,485,.39,3),(.064,.047,720,.55,0),(.128,.038,1270,.47,1)],
 'Fabric':[(0,.145,320,.62,3),(.071,.192,770,.47,3),(.148,.031,880,.26,0),(.19,.061,395,.22,2)],
 'Latch':[(0,.031,2010,.55,0),(.012,.072,590,.43,2),(.035,.083,1060,.23,1)],
 'Rack':[(0,.052,950,.45,1),(.021,.063,440,.63,2),(.069,.042,2320,.45,0),(.08,.065,680,.6,2)],
 'Seat':[(0,.083,600,.44,3),(.049,.064,265,.72,2),(.058,.036,1690,.58,0),(.079,.04,970,.32,1)]})
