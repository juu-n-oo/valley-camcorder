"""ZULY 00 M1897. Local +Z points down the bore."""
from gbb_art import bpy,finish,math,box,pin,outline,cord,export,foley,Path
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/M1897'
dest.mkdir(exist_ok=True)
outline('Stock',[(-342,18),(-105,42),(-90,34),(-75,34),(-74,-25),(-103,-16),(-341,-98)],.044,edge=.007)
outline('Walnut',[(-95,34),(-72,34),(-12,53),(6,49),(4,14),(-40,3),(-65,-12),(-76,-27),(-97,-20)],.037,edge=.005)
outline('Stock',[(-348,17),(-338,18),(-337,-97),(-344,-98)],.042,edge=.002)
outline('Frame',[(-14,52),(19,68),(37,83),(169,83),(172,19),(51,16),(-8,10)],.038,edge=.003)
box('Bore',.019,.061,.109,.002,.031,.099)
box('Slide',.0205,.066,.109,.002,.019,.094)
box('Slide',.022,.062,.108,.002,.002,.09)
box('Gate',0,.018,.112,.024,.005,.084)
outline('Hammer',[(3,56),(5,68),(-10,81),(-16,81),(-16,78),(-8,73),(-6,56)],.009)
outline('Trigger',[(13,17),(20,17),(19,3),(13,-7),(8,-9),(13,1)],.006)
cord('Frame',[(0,.014,-.003),(0,-.006,-.003),(0,-.014,.007),(0,-.016,.026),(0,-.012,.038),(0,.015,.046)],.003)
pin('Barrel',0,.068,.416,.013,.52)
pin('Orange',0,.068,.674,.0145,.022)
pin('Bore',0,.068,.6851,.010,.001)
pin('Frame',0,.034,.378,.012,.431)
pin('Inset',0,.034,.593,.0125,.01)
pin('Pump',0,.034,.327,.019,.186)
for i in range(19):pin('Pump',0,.034,.246+i*.009,.021,.0081)
for z in [.232,.422]:pin('Pump',0,.034,z,.0195,.005)
for side in [-1,1]:
 for z,y in [(.008,.043),(.022,.028),(.072,.029),(.164,.024),(.59,.055),(.625,.055),(.657,.055)]:
  pin('Inset',side*(.019 if z<.2 else .014),y,z,.004,.003,True)
# Wrap a perforated sheet around the barrel, joining neighbouring cell boundaries.
verts=[];faces=[]
for row in range(6):
 for col in range(32):
  start=len(verts)
  for j in range(16):
   a=j*math.pi/8
   u,v=math.cos(a),math.sin(a)
   for r in (.34,.5/max(abs(u),abs(v))):
    angle=(row-2.5+u*r)*.61
    verts.append((.017*math.sin(angle),-.242-.011*(col+v*r),.068+.017*math.cos(angle)))
   k=start+j*2;l=start+(j+1)%16*2
   faces.append((k,k+1,l+1,l))
mesh=bpy.data.meshes.new('Shroud')
mesh.from_pydata(verts,[],faces)
obj=bpy.data.objects.new('Shroud',mesh)
bpy.context.collection.objects.link(obj)
bpy.context.view_layer.objects.active=obj
obj.select_set(True)
bpy.ops.object.editmode_toggle()
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=.00001)
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.editmode_toggle()
solid=obj.modifiers.new('Lip','SOLIDIFY');solid.thickness=.0008
bpy.ops.object.modifier_apply(modifier=solid.name)
finish('Frame')
pin('Frame',0,.068,.578,.017,.025)
box('Frame',0,.055,.621,.028,.014,.087,.003)
box('Frame',0,.044,.59,.026,.041,.014,.002)
cord('Inset',[(-.013,.036,.584),(-.013,.008,.584),(.013,.008,.584),(.013,.036,.584)],.002)
box('Sight',0,.085,.648,.003,.009,.006)
pin('SideGold',0,.089,.645,.0018,.003)
pin('Hull',0,0,.004,.01,.057)
pin('Brass',0,0,-.029,.0102,.009)
pin('Brass',0,0,-.034,.011,.002)
pin('Primer',0,0,-.035,.005,.001)
pin('Primer',0,0,.0326,.006,.0006)

export(dest/'M1897.fbx')
foley(dest,1897211,{
 'Vent':[(0,.017,2540,.49,0),(.002,.088,163,.83,2),(.006,.138,3320,.97,1),(.019,.19,91,.53,2),(.047,.226,1050,.45,1)],
 'Draw':[(0,.29,270,.66,3),(.071,.14,185,.44,2),(.19,.058,620,.38,0),(.205,.079,310,.46,2)],
 'Fabric':[(0,.32,360,.61,3),(.17,.214,785,.56,3),(.24,.08,1460,.34,0),(.28,.053,2190,.22,0)],
 'Latch':[(0,.055,728,.52,0),(.012,.18,410,.68,1),(.089,.085,205,.71,2),(.096,.135,1730,.43,0)],
 'Rack':[(0,.136,540,.52,1),(.066,.118,182,.79,2),(.082,.096,1340,.59,0),(.107,.044,863,.43,0)],
 'Seat':[(0,.14,590,.44,1),(.083,.062,971,.54,0),(.11,.086,278,.62,2)]})
