"""Blender 5.3. Modular attachments in the existing patrol bind frame."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from mascots import (begin,loft,band,oval,beam,face,box,seam,vertices,faces,export,ink,
                     skin,ivory,rubber,stud,gold,paper,font,bpy,tau,cos,sin,pi,repo,bundle,gzip)
from math import sqrt
import struct
begin(0)
ids=set()
def emit(i,title):
    assert i not in ids
    ids.add(i)
    if 16<=i<=23 or i==28 or 30<=i<=37:
        vertices[:]=[(-x,y,z) for x,y,z in vertices]
        faces[:]=[f[::-1] for f in faces]
    vertices[:]=[(x,-y,z) for x,y,z in vertices]
    faces[:]=[f[::-1] for f in faces]
    export(i,title,1.0 if i==5 else .75,indexed=True)

cloth=(180,0,180)
white=(180,178,174)
def panel(x,y,z,w,h,c):
    face([(x-w/2,y,z-h/2),(x+w/2,y,z-h/2),(x+w/2,y,z+h/2),(x-w/2,y,z+h/2)],c)

def printline(text,x,y,z,w,c):
    curve=bpy.data.curves.new('Cover','FONT')
    curve.font=font
    curve.body=text
    curve.resolution_u=1
    obj=bpy.data.objects.new('Type',curve)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.update()
    use=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh=use.to_mesh()
    scale=w/max(obj.dimensions.x,.001)
    for poly in mesh.polygons:
        if poly.area<.000001:continue
        face([(x+mesh.vertices[i].co.x*scale,y,z+mesh.vertices[i].co.y*scale) for i in poly.vertices],c)
    use.to_mesh_clear()
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.curves.remove(curve)

for hood in (0,1):
    loft([(-.483,.226,.152,0,0),(-.431,.222,.147,0,0),(-.32,.195,.132,0,0),
          (-.16,.221,.148,0,0),(.034,.259,.148,0,0),(.088,.21,.126,0,0),(.134,.105,.102,0,0)],cloth)
    band(0,0,-.467,.218,.143,.038,cloth)
    band(0,0,-.49,.225,.16,.026,ivory if hood else cloth)
    band(0,0,.124,.117,.113,.023,cloth)
    if hood:
        for s in (-1,1):
            seam([(.074*s,-.128,.101),(.084*s,-.166,.01),(.076*s,-.167,-.116)],.005,white)
            beam((.076*s,-.167,-.12),(.076*s,-.167,-.143),.006,stud)
            seam([(.086*s,-.147,-.258),(.15*s,-.12,-.37),(.15*s,-.119,-.419),(0,-.156,-.419)],.003,ink)
    emit(hood,'Cotton body')
    loft([(-.400,.006,.006,0,0),(-.39,.038,.038,0,0),(-.366,.065,.065,0,0),(-.327,.079,.078,0,0),(-.25,.089,.084,0,0),(-.1,.1,.092,0,0),(.025,.094,.084,0,0),(.071,.067,.061,0,0)] if hood else
         [(-.172,.098,.098,0,0),(-.14,.102,.102,0,0),(.031,.089,.089,0,0),(.07,.065,.052,0,0)],cloth)
    if not hood:
        # Round both ends at the shared elbow pivot. Flat caps show up
        # in profile when the player raises a long gun.
        loft([(-.388,.004,.004,0,0),(-.384,.022,.022,0,0),
              (-.372,.041,.041,0,0),(-.353,.055,.054,0,0),
              (-.327,.061,.060,0,0),(-.289,.061,.060,0,0),
              (-.226,.065,.064,0,0),(-.143,.061,.060,0,0)],skin)
    emit(2+hood,'Upper sleeve')
    # Turn the ribbed hem back into the same sleeve: a second capped
    # cylinder previously crossed the forearm just above the wrist.
    loft([(-.299,.035,.037,0,-.013),(-.295,.048,.051,0,-.013),
          (-.247,.052,.055,0,-.014),(-.241,.051,.054,0,-.014),
          (-.228,.064,.062,0,-.009),(-.194,.075,.068,0,0),(-.081,.087,.084,0,0),(0,.079,.078,0,0),(.035,.07,.069,0,0),(.059,.049,.049,0,0),(.074,.022,.022,0,0),(.077,.004,.004,0,0)] if hood else
         [(-.294,.03,.034,0,-.014),(-.246,.036,.04,0,-.014),(-.09,.062,.063,0,0),(-.04,.061,.061,0,0),(0,.061,.060,0,0),(.026,.055,.054,0,0),(.045,.041,.041,0,0),(.057,.022,.022,0,0),(.061,.004,.004,0,0)],cloth if hood else skin,n=24 if hood else 28)
    emit(4+hood,'Cuff')
for wide in [0,1]:
    w=1+.13*wide
    loft([(-.456,.093*w,.092*w,0,-.026),(-.348,.099*w,.095*w,0,-.021),
          (-.1,.107*w,.112*w,0,0),(.069,.102,.101,0,0)],cloth)
    emit(6+wide,'Denim thigh')
    loft([(-.394,.111*w,.112*w,0,.03),(-.364,.12*w,.119*w,0,.03),(-.342,.111*w,.112*w,0,.027),
          (-.305,.117*w,.108*w,0,.027),(-.253,.1*w,.1*w,0,.024),(-.093,.096*w,.097*w,0,.008),(.038,.097*w,.092*w,0,0)],cloth)
    band(0,.03,-.38,.12*w,.121*w,.023,cloth)
    emit(8+wide,'Folded denim')
oval(0,0,.004,.208,.142,.117,cloth)
emit(10,'Waist')
for i,s in enumerate([-1,1]):
    box(s*.109,.014,-.224,.048,.153,.158,cloth)
    box(s*.125,.014,-.172,.036,.158,.047,cloth)
    oval(s*.144,.014,-.18,.004,.012,.011,ink,8)
    emit(11+i,'Cargo pocket')
# Hollow hood. The mask is never a second animal head.
for i,(h,w,d,opening) in enumerate([(-.126,.19,.169,.7),(-.06,.233,.19,.81),(.058,.263,.222,1.03),
        (.204,.256,.227,.96),(.309,.214,.218,.76),(.376,.132,.167,.2),(.419,.05,.084,0),(.43,.012,.025,0)]):
    row=[]
    for k in range(39):
        t=opening+(tau-2*opening)*k/38
        row.append((w*sin(t),-d*cos(t)+.023,h))
    if i:
        for k in range(38):face([last[k],last[k+1],row[k+1],row[k]],cloth)
        for k in [0,-1]:
            beam(last[k],row[k],.016,(23,34,53))
            beam((last[k][0],last[k][1]-.012,last[k][2]),(row[k][0],row[k][1]-.012,row[k][2]),.009,cloth)
    last=row
emit(13,'Raised hood')
# Helmet shell. The harness and vent trim are outside the defensive mesh.
loft([(.192,.231,.218,0,.011),(.209,.238,.229,0,0),(.27,.219,.212,0,0),
 (.335,.162,.176,0,0),(.386,.099,.125,0,0),(.41,.039,.071,0,0)],cloth,n=36)
emit(14,'Inline shell')
for s in [-1,1]:
    for j in range(2):
        seam([(s*.215,-.084+j*.193,.19),(s*.193,-.057,.02),(s*.12,-.105,-.077),(0,-.141,-.111)],.012,ink)
    for j in range(3):
        x=s*(.095+.041*j)
        y=-.209*sqrt(1-(x/.22)**2)
        oval(x,y-.004,.277,.015,.013,.03,ink,10)
band(0,0,.195,.233,.22,.02,rubber)
box(0,-.147,-.1,.05,.026,.028,ink)
emit(15,'Chin harness')
for i in range(8):
    for y,r,c in [(-.226,.061,ink),(-.23,.052,white)]:
        beam((0,y,.276),(0,y-.005,.276),r,c,32)
    printline(str(i+1),-.023,-.237,.244,.046,ink)
    emit(16+i,'Inline number')
for k in range(2):
    w,h=[(.078,.094),(.105,.113)][k]
    oval(0,0,0,w,.049,h,ink)
    oval(0,-.012,0,w*.88,.048,h*.86,rubber)
    for s in [-1,1]:
        for v in [-1,1]:oval(w*.59*s,-.047,h*.51*v,.008,.007,.008,stud,8)
    emit(24+k,'Hard cap')
    band(0,0,-.053,.092 if not k else .12,.091 if not k else .121,.045,ink)
    emit(26+k,'Elastic')
box(0,0,0,.402,.081,.477,paper)
for j in range(9):box(0,-.035+j*.008,0,.406,.001,.479,(150,133,110))
box(-.2,0,0,.016,.091,.493,(24,43,86))
box(0,.043,0,.417,.005,.488,(29,49,104))
emit(28,'Directory pages')
for h in (-.272,-.109):
    for s in (-1,1):
        box(0,s*.254,h,.449,.019,.055,ink)
        box(s*.22,0,h,.012,.515,.055,ink)
        box(0,s*.266,h,.09,.01,.063,stud)
        box(0,s*.273,h,.067,.008,.044,ink)
emit(29,'Two straps')
for i in range(4):
    navy=(18,43,93)
    yellow=(196,166,32)
    panel(0,-.044,0,.418,.493,[(21,55,113),navy,(29,83,151),(16,55,123)][i])
    if i==0:
        for j,c in enumerate([(166,39,29),(37,108,147),yellow,(25,133,126)]):
            seam([(-.202+k*.04,-.046,.129-j*.009-.023*sin(k*.39)) for k in range(11)],.006,c)
        for k in range(11):
            panel((k-5)*.036,-.046,.006+.021*cos(k*.9),.035,.086,(57,92+k*3,118))
        for k in range(30):
            panel(-.19+.013*k,-.047,-.023+.019*sin(k*7),.013,.044,(155,48,41) if k%3 else white)
    if i==1:
        seam([(.132*cos(k*tau/40),-.047,-.046+.096*sin(k*tau/40)) for k in range(41)],.002,stud)
        seam([(-.068,-.048,-.1),(-.03,-.048,-.029),(.036,-.048,-.095)],.004,ivory)
    if i==2:
        oval(-.022,-.048,.126,.18,.005,.104,yellow,28)
        seam([(-.17,-.056,.118),(.067,-.056,.212),(.184,-.056,.216)],.008,(22,146,128))
    if i==3:
        for k in range(16):
            panel(0,-.046,.148-.018*k,.414,.019,(23,104-k*4,155-k*3))
    printline(['2002-2003  KT 대전','2000-2001  한국통신 대전','1998 충북 음성군','1999-2000 충북 괴산군'][i],-.18,-.058,.192,.284,white)
    printline('전화번호부',-.153,-.059,.132 if i!=2 else .075,.305,[white,yellow,navy,white][i])
    emit(30+i,'Directory edition '+str(i))
    for j in range(1 if i==1 else 4):
        x=.15-j*.1
        panel(x,-.048,-.194,.095,.083,[white,yellow,(62,137,122),yellow][(i+j)%4])
        printline(['별빛','푸른','늘봄','산들'][j],x-.034,-.05,-.192,.068,(119,32,26))
        for k in range(3):panel(x,-.05,-.203-k*.009,.068-k*.008,.003,navy)
    emit(34+i,'Fictional advertising')
loft([(-.425,.144,.083,0,.22),(-.39,.194,.117,0,.217),(-.04,.187,.112,0,.21),(.03,.153,.093,0,.205),(.07,.081,.049,0,.2)],ink)
box(0,.312,-.277,.28,.072,.172,rubber)
for s in (-1,1):
    seam([(s*.136,.18,.01),(s*.155,.024,.116),(s*.16,-.131,.039),(s*.144,-.124,-.32),(s*.17,.15,-.356)],.023,ink)
    seam([(s*.13,.344,-.33),(s*.13,.344,-.204),(0,.344,-.204)],.004,stud)
box(0,-.151,-.131,.33,.017,.038,ink)
seam([(-.05,.211,.044),(0,.212,.116),(.05,.211,.044)],.012,ink)
emit(38,'Student backpack')
loft([(.192,.231,.218,0,.011),(.209,.238,.229,0,0),(.27,.219,.212,0,0),
 (.335,.162,.176,0,0),(.386,.099,.125,0,0),(.41,.039,.071,0,0)],cloth,n=18)
emit(39,'Helmet hull')
assert ids==set(range(40))
struct.pack_into('<i',bundle,4,len(ids))
(repo/'unity/Assets/Valley/Resources/SchoolKit.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
