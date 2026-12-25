"""Blender side-face lettering. Coordinates follow gbb_art, in millimetres.
Source transcriptions in the validation report. Omit individual serial numbers.
"""
import bpy
from pathlib import Path
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
out=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/FieldArms/Inscription.fbx'
groups={}
def line(key,text,x,y,z,width,height):
    curve=bpy.data.curves.new(key,'FONT')
    if not text.isascii():
        curve.font=bpy.data.fonts.load("C:/Windows/Fonts/arial.ttf",check_existing=True)
    curve.body=text
    curve.resolution_u=4
    curve.extrude=.014
    ob=bpy.data.objects.new(key,curve)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active=ob
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    b=ob.bound_box
    center=sum((Vector(v) for v in b),Vector())/8
    w,h,d=ob.dimensions
    side=1 if x>0 else -1
    for v in ob.data.vertices:
        a,b,c=v.co-center
        v.co=Vector(( -x-side*c*.15/d,-z-side*a*width/w,y+b*height/h))*.001
    ob.data.update()
    ob.select_set(False)
    groups.setdefault(key,[]).append(ob)
line('G18','GLOCK   18',-14.59,59,74,29,4)
line('G18','AUSTRIA',-14.59,59,41,22,3.3)
line('G18','9x19',-14.59,59,7,14,3.6)
line('M9','U.S. 9mm M9-BERETTA U.S.A.-65490',-15.09,55,72,88,3.5)
line('M9Frame','U.S. 9mm M9 BERETTA U.S.A.65490',14.09,41,82,81,3.1)
line('M9','PB',-15.09,55,19,6,3.5)
line('M9','ASSY 9346442-65490   PM',15.09,55,65,69,3.5)
line('UZI','SMG UZI',-21.09,69,-84,27,4.5)
line('UZI','9mm',-21.09,52,-84,12,3.1)
line('UZI','IMI-ISRAEL',-21.09,38,-84,29,3.5)
# Colt military receiver layout. No specimen-specific serials.
for i,(label,width) in enumerate([('PROPERTY',22),('OF U.S. GOVT',29),('M-16A1',19),('CAL 5.56 MM',28)]):
    line('M16',label,-22.12,55-5*i,108,width,3.3)
for i,label in enumerate(("COLT'S FIREARMS DIVISION","COLT INDUSTRIES","HARTFORD, CONN.","U.S.A.")):
    line('M16',label,-22.12,55-4*i,48,len(label)*1.88,2.65)
for text,y,z in [('SAFE',44,-38),('SEMI',60,-12),('AUTO',44,10)]:
    line('M16',text,-22.27,y,z,11,3)
# Compact labels for the reference variants listed in the validation log.
# Side measurements are specific to these Blender shells, not the original items.
line('Eagle','DESERT EAGLE',-18.22,52,86,55,4.3)
line('Revolver','.357 MAGNUM',-12.98,69,151,48,3.2)
line('Revolver','.357 MAGNUM',12.98,69,151,48,3.2)
line('Eagle','MAGNUM RESEARCH INC. PILLAGER, MN USA',18.22,52,76,104,3.3)
line('MAC','INGRAM   M10',22.13,44,68,28,3)
line('MAC','MILITARY ARMAMENT CORP.',22.13,38,68,51,3)
line('MAC','POWDER SPRINGS, GA.',22.13,32,68,43,3)
line('SPAS','FRANCHI   SPAS-12',-20.64,53,62,74,5)
line('W87','WRA',-20.14,47,51,22,7)
from math import sin,cos,tau
verts=[(.02014,-.051+cos(tau*i/64)*rx,.047+sin(tau*i/64)*ry) for i in range(64) for rx,ry in ((.017,.009),(.0164,.0084))]
rim=bpy.data.meshes.new('Border')
rim.from_pydata(verts,[],[(i,i+1,(i+3)%128,(i+2)%128) for i in range(0,128,2)])
badge=bpy.data.objects.new('Border',rim)
bpy.context.collection.objects.link(badge)
groups['W87'].append(badge)
# Separate the engraved travelling bar from the fixed barrel markings.
# The in-game pump moves into the receiver, so the bar fits inside its wall.
bpy.ops.mesh.primitive_cube_add(size=1,location=(.0146,-.206,.034))
bar=bpy.context.object
bar.name='W97Bar'
bar.dimensions=(.003,.096,.015)
bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
bevel=bar.modifiers.new('Rounded edges','BEVEL')
bevel.width=.00065
bevel.segments=3
bpy.ops.object.modifier_apply(modifier=bevel.name)
bar.select_set(False)
groups['W97Bar']=[bar]
line('W97','MODEL 1897',-16.21,38,201,27,3)
line('W97','-WINCHESTER-',-16.21,34,201,41,3.5)
line('W97','TRADE MARK REG. IN U.S.',-16.21,30,201,52,2.6)
line('W97Gauge','12 GA.   CYL',-13.12,68,203,41,3.1)
# Wrap both barrel legends around the existing twin barrel meshes.
for sign in (-1,1):
    for text,z,width in [('J.P.SAUER & SOHN, SUHL',146,92),('KRUPP-LAUFSTAHL',236,68)]:
        line('Drill',text,sign*27.64,67,z,width,3.2)
        mesh=groups['Drill'][-1].data
        for v in mesh.vertices:
            angle=(v.co.z-.067)/.0135
            r=abs(v.co.x)-.014
            v.co.x=-sign*(.014+r*cos(angle))
            v.co.z=.067+r*sin(angle)
        mesh.update()
line('Drill','9,3 x 74. R.',-5.62,78,143,43,2.4)
line('FAL','F.A.L. cal. 7,62',-22.15,59,65,48,4.1)
line('FAL','FABRIQUE NATIONALE D’ARMES DE GUERRE',22.15,42,77,92,2.6)
line('FAL','HERSTAL BELGIQUE',22.15,33,82,41,2.6)
line('Kar98','Mod.98',-22.15,60,58,28,5)
line('MP5','HK MP 5',-22.15,63,34,28,4.4)
line('MP5','Kal. 9 mm x 19',-22.15,63,82,44,3.8)
line('ACR','BUSHMASTER',-22.15,62,62,50,4.2)
line('ACR','ACR',-22.15,54,62,16,4.5)
for key in ('AK74U','AKM'):
    line(key,'АВ',22.15,44,96,10,4)
    line(key,'ОД',22.15,33,96,10,4)
line('AUG','STEYR-MANNLICHER GES.M.B.H. AUSTRIA',30.32,40,-162,96,3.6)
line('AWM','ACCURACY INTERNATIONAL ENGLAND',-22.15,57,66,97,3.8)
line('Barrett','BARRETT',-22.15,62,64,40,4.7)
line('Barrett','M82A1   .50 BMG',-22.15,54,64,53,3.7)
line('M4','M4',22.15,56,-28,12,5)
line('M4','BENELLI',22.15,65,-13,37,4.3)
line('CheyTac','CHEYTAC',-22.15,61,62,43,5.4)
line('CheyTac','M200',-22.15,53,62,22,3.8)

for name,parts in groups.items():
    for ob in parts:ob.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    bpy.context.object.name=name
    bpy.ops.object.select_all(action='DESELECT')
bpy.ops.export_scene.fbx(filepath=str(out),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
