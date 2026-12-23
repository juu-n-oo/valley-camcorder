'''Revolver rendering meshes, separate animated groups and original foley.'''
from gbb_art import bpy,math,box,pin,outline,cord,export,foley,groups,finish,Path,sys
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Revolver'
dest.mkdir(exist_ok=True)
# Upper assembly and vented rib
pin('Steel',0,.069,.144,.0128,.141)
pin('Steel',0,.056,.149,.0076,.128)
box('Steel',0,.062,.15,.014,.017,.127,.002)
for y in (.080,.085):box('Steel',0,y,.145,.012,.002,.139,.00045)
for z in (.084,.121,.158,.199):box('Steel',0,.082,z,.012,.005,.016,.0007)
outline('Sight',[(193,86),(211,92),(215,92),(215,86)],.0045)
box('Orange',0,.089,.202,.0047,.001,.014,.0003,-.30)
pin('Orange',0,.069,.218,.010,.012)
pin('Bore',0,.069,.224,.0071,.0006)
outline('Steel',[(70,85),(88,85),(89,52),(80,30),(72,26),(70,30)],.03,edge=.002)
outline('Steel',[(-31,35),(-13,47),(-3,68),(9,84),(19,84),(19,32),(8,25),(-12,16)],.027,edge=.002)
box('Steel',0,.083,.045,.017,.006,.081,.0015)
box('Inset',0,.086,.033,.006,.001,.066)
for s in (-1,1):
 box('Sight',.008*s,.088,.009,.008,.008,.009,.0008)
 box('Dots',s*.005,.089,.004,.001,.004,.001,.0002)
 pin('Steel',s*.014,.034,.015,.0027,.002,True)
 pin('Inset',s*.014,.033,.061,.0028,.002,True)
pin('Dot',0,.089,.197,.0016,.001)
pin('Inset',-.016,.053,.006,.007,.006,True)
for i in range(6):box('Ribs',-.019,.048+.002*i,.006,.001,.0009,.011)
outline('Hammer',[(-6,53),(6,60),(7,77),(-1,73),(-20,79),(-22,76),(-11,70)],.009)
for i in range(6):box('Hammer',0,.079-i*.00055,-.020+i*.002,.009,.001,.001)
outline('Steel',[(-9,36),(72,36),(77,29),(67,22),(52,25),(28,25),(17,14),(1,14)],.025,edge=.0018)
outline('Steel',[(65,27),(64,12),(59,4),(50,0),(30,0),(20,5),(15,15),(22,16),(24,8),(32,4),(49,4),(57,8),(60,15),(58,26)],.011)
outline('Trigger',[(32,27),(38,27),(40,22),(40,17),(43,12),(49,7),(45,7),(39,11),(35,16),(34,22)],.007)
# Curved grip with inlaid medallions and diamond texture
outline('Rubber',[(-27,41),(-10,31),(12,24),(17,8),(6,6),(-2,-2),(-8,-17),(-10,-50),(-16,-56),(-57,-45),(-55,-25),(-47,-4),(-31,21)],.036,edge=.004)
for side in (-1,1):
 outline('Grip',[(-25,16),(-6,10),(-17,-44),(-49,-38),(-44,-18)],.002,side*.018,.0007)
 pin('Steel',side*.019,.001,-.022,.006,.002,True)
 pin('Ribs',side*.020,.001,-.022,.0045,.001,True)
 verts=[];faces=[]
 for row in range(26):
  for col in range(11):
   y=.007-row*.0018
   z=-.011-col*.00168-row*.00054
   if (z+.022)**2+(y-.001)**2<.00005:continue
   i=len(verts)
   for a,b,c in [(0,.001,0),(.0009,0,0),(0,-.001,0),(-.0009,0,0),(0,0,.0005)]:
    verts.append((-side*(.01897+c),-z-a,y+b))
   for j in range(4):
    t=(i+j,i+(j+1)%4,i+4);faces.append(t if side<0 else t[::-1])
 data=bpy.data.meshes.new('Checkering');data.from_pydata(verts,[],faces)
 o=bpy.data.objects.new('Checkering',data);bpy.context.collection.objects.link(o);groups['Grip'].append(o)
# Drum local origin. Cut through all six openings and flute the outer rim.
bpy.ops.mesh.primitive_cylinder_add(vertices=96,radius=.0225,depth=.046,rotation=(math.pi/2,0,0))
drum=bpy.context.object
for i in range(12):
 a=math.pi*i/6
 r=.013 if i%2==0 else .026
 bpy.ops.mesh.primitive_cylinder_add(vertices=24,radius=.00595 if i%2==0 else .006,depth=.062,location=(-r*math.sin(a),0 if i%2==0 else -.017,r*math.cos(a)),rotation=(math.pi/2,0,0))
 tool=bpy.context.object
 mod=drum.modifiers.new('open','BOOLEAN');mod.object=tool;mod.operation='DIFFERENCE'
 bpy.context.view_layer.objects.active=drum
 bpy.ops.object.modifier_apply(modifier=mod.name)
 bpy.data.objects.remove(tool,do_unlink=True)
finish('Drum',.00035)
pin('Drum',0,0,-.024,.005,.003)
pin('Yoke',0,0,.045,.004,.046)
box('Yoke',0,-.013,.026,.008,.027,.006,.001)
# Cartridge origin, dark open cup and metallic rim
pin('Brass',0,0,0,.0051,.043)
pin('Brass',0,0,-.022,.00575,.002)
pin('Brass',0,0,.018,.0053,.0012)
pin('Cup',0,0,.0215,.0039,.0006)
pin('Cup',0,0,-.023,.0022,.0006)
pin('Loader',0,0,0,.020,.008)
pin('Loader',0,0,-.011,.008,.017)
export(dest/'Revolver.fbx')
if '--mesh-only' not in sys.argv:foley(dest,6606,{
 'Vent':[(0,.032,960,.59,0),(.002,.089,201,.84,2),(.004,.122,1650,.93,1),(.026,.057,720,.42,0),(.075,.123,290,.23,1)],
 'Draw':[(0,.18,690,.53,3),(.083,.066,510,.51,2),(.16,.05,1790,.4,0)],
 'Latch':[(0,.047,740,.55,2),(.033,.074,1750,.39,0),(.068,.059,580,.49,1)],
 'Fabric':[(0,.21,450,.52,3),(.105,.16,665,.42,3),(.17,.09,1340,.28,0),(.202,.08,1850,.21,1)],
 'Rack':[(0,.052,355,.61,2),(.009,.048,1620,.52,0),(.049,.09,815,.44,0)],
 'Seat':[(i*.009,.061,1160+125*i,.31,0) for i in range(6)]+[(.048,.089,406,.56,2)],
 'Spill':[(0,.068,705,.45,1)]+[(t,.102,2000+173*i,.35,0) for i,t in enumerate([.032,.068,.083,.111,.137,.184,.197,.228,.256])],
 'Index':[(0,.056,568,.46,2),(.031,.065,1230,.35,0),(.055,.033,1890,.29,1)]})
