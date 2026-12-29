"""Blender 5.3. Modular attachments in the existing patrol bind frame."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from mascots import (mask_profile,mask,begin,loft,band,oval,beam,face,box,seam,vertices,faces,export,ink,
                     skin,ivory,rubber,stud,gold,paper,font,bpy,tau,cos,sin,pi,repo,bundle,gzip)
from math import asin, sqrt
from mathutils import Vector as V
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
    export(i,title,1.0 if i in (5,40,41) else .75,indexed=True)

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
    # Fold the fabric inward at the bottom opening. The previous
    # three overlapping cap disks cut through both legs. Match the
    # waist ring on the two differently dyed pieces exactly.
    hem=(-.477,.226,.154,0,0)
    loft([(-.488,.219,.151,0,0),(-.503,.222,.153,0,0),
          (-.503,.226,.16,0,0),hem],ivory if hood else cloth,n=28,bottom=False,top=False)
    loft([hem,(-.431,.222,.147,0,0),(-.377,.208,.139,0,0),
          (-.32,.195,.132,0,0),(-.244,.208,.14,0,0),(-.16,.221,.148,0,0),
          (.034,.259,.148,0,0),(.088,.21,.126,0,0),(.134,.105,.102,0,0)],cloth,bottom=False)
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
# The edge is one swept binding per lip. Avoid end caps on every
# segment, which expose little wedges at the curved opening.
def bound_edge(path,radius,colour,closed_tip):
    last=None
    for i,p in enumerate(path):
        axis=(path[min(len(path)-1,i+1)]-path[max(0,i-1)]).normalized()
        if last is None:u=axis.orthogonal().normalized()
        else:u=previous.rotation_difference(axis)@u
        v=axis.cross(u)
        ring=[p+radius*(cos(k*tau/8)*u+sin(k*tau/8)*v) for k in range(8)]
        if last is None:face(ring[::-1],colour)
        else:
            for k in range(8):face([last[k-1],last[k],ring[k],ring[k-1]],colour)
        last=ring
        previous=axis
    if closed_tip:face(last,colour)
lips=[[],[]]
# Hollow hood. The mask is never a second animal head.
for i,(h,w,d,opening) in enumerate([(-.126,.19,.169,.7),(-.06,.233,.19,.81),(.058,.263,.222,1.03),
        (.204,.256,.227,.96),(.309,.214,.218,.76),(.376,.132,.167,.2),(.419,.05,.084,0),(.43,.012,.025,0)]):
    row=[]
    for k in range(39):
        t=opening+(tau-2*opening)*k/38
        row.append((w*sin(t),-d*cos(t)+.023,h))
    if i:
        for k in range(38):face([last[k],last[k+1],row[k+1],row[k]],cloth)
    # Once both rows close around the crown, they share one rail.
    lips[0].append(V(row[0]))
    if not i or opening!=0 or previous_opening!=0:lips[1].append(V(row[-1]))
    last=row
    previous_opening=opening
# The two lips coincide on the closed rows. The final row's first and
# last points coincide as well. Close the crown with a single perimeter.
face(last[:-1],cloth)
for i,path in enumerate(lips):
    bound_edge(path,.016,(23,34,53),i==0)
    bound_edge([p-V((0,.012,0)) for p in path],.009,cloth,i==0)
emit(13,'Raised hood')
# Helmet shell. The harness and vent trim are outside the defensive mesh.
shell=[(.192,.231,.218,0,.011),(.209,.238,.229,0,0),(.27,.219,.212,0,0),
 (.335,.162,.176,0,0),(.386,.099,.125,0,0),(.41,.039,.071,0,0)]
# A visible shell has an open underside. Keep the solid, independently
# authored physics hull in part 39.
loft(shell,cloth,n=36,bottom=False)
emit(14,'Inline shell')
def helmet_radii(z):
    for low,high in zip(shell,shell[1:]):
        if low[0]<=z<=high[0]:
            t=(z-low[0])/(high[0]-low[0])
            return [low[i]+t*(high[i]-low[i]) for i in (1,2,3,4)]
    raise ValueError(z)

def helmet_surface(x,z,raise_mm):
    a,b,dx,dy=helmet_radii(z)
    return x,dy-b*sqrt(1-((x-dx)/a)**2)-.001*raise_mm,z

def vent_at(angle,offset,z,raise_mm):
    # Use arc length around the shell. Screen-space width would
    # stretch the outer vents over the temple near the silhouette.
    a,b,dx,dy=helmet_radii(z)
    # Retain the front drawing's vertical ovals as the radius narrows.
    upright=asin(sin(angle)*helmet_radii(.277)[0]/a)
    width=(1+.24*sin(angle)**2)/sqrt((a*cos(angle))**2+(b*sin(angle))**2)
    phi=.69*angle+.31*upright+offset*width
    lift=raise_mm*.001
    return dx+(a+lift)*sin(phi),dy-(b+lift)*cos(phi),z

# The jaw and ear straps are flattened tapes. Follow the mask profile
# at its neck and temple samples instead of joining the two anchors by
# a straight chord, which cuts back through the face on both sides.
def strap(path):
    last=None
    corners=[(1,-1),(1,1),(-1,1),(-1,-1)]
    for k,(p,outward) in enumerate(path):
        direction=(path[min(k+1,len(path)-1)][0]-path[max(k-1,0)][0]).normalized()
        width=outward.cross(direction).normalized()
        normal=direction.cross(width)
        ring=[p+width*x*.0118+normal*y*.0038 for x,y in corners]
        if last is None:face(ring[::-1],ink)
        else:
            for j in range(len(ring)):face([last[j-1],last[j],ring[j],ring[j-1]],ink)
        last=ring
    face(last,ink)

rings=mask_profile(tucked=True)
def at_mask(side,z,angle,extra=0):
    for low,high in zip(rings,rings[1:]):
        if low[0]<=z<=high[0]:
            t=(z-low[0])/(high[0]-low[0])
            a,b=[low[i]+t*(high[i]-low[i]) for i in [1,2]]
            ca,sa=cos(angle),sin(angle)
            n=V((side*ca,-sa,0))
            return V((side*a*ca,-b*sa,z))+n*(.0115+extra),n
    raise ValueError(z)
for s in [-1,1]:
    for rear in (False,True):
        start=-.505 if rear else .376
        branch=[]
        for z in (.192,.15,.112,.08,.044,.02):
            t=(.192-z)/.172
            theta=start+(.34-start)*t
            branch.append(at_mask(s,z,theta,.013*(1-t)))
        strap(branch)
    jaw=[]
    for z in (.02,.003,-.018,-.035,-.062,-.079,-.094,-.105,-.111):
        t=(.02-z)/.131
        theta=.34+(pi/2-.34)*t**1.8
        jaw.append(at_mask(s,z,theta,.009*t**4+.006*sin(pi*t)))
    strap(jaw)
    # The vents have a shallow folded lip, like the front badge.
    for j in range(3):
        angle=asin(s*(.095+.041*j)/helmet_radii(.277)[0])
        last=None
        for scale,lift in ((.38,3.2),(.72,3.2),(1,3.6),(1,-1.6)):
            p=[]
            for k in range(16):
                t=tau*k/16
                p.append(vent_at(angle,.015*scale*cos(t),.277+.03*scale*sin(t),lift))
            for k in range(16):
                face([vent_at(angle,0,.277,3.2),p[k-1],p[k]] if last is None else
                     [last[k-1],p[k-1],p[k],last[k]],ink)
            last=p
# An open turned hem replaces the old closed disk across the forehead.
loft([(.192,.217,.207,0,.009),(.184,.217,.207,0,.009),
      (.184,.228,.216,0,.010),shell[0]],rubber,n=36,bottom=False,top=False)
box(0,-.147,-.106,.05,.026,.034,ink)
emit(15,'Chin harness')
for i in range(8):
    # The circular print and rim follow the helmet shell. Keep each
    # digit centred in its white disk, including the tall narrow 1.
    last=None
    for r,lift,c in ((.021,3,white),(.041,3,white),(.052,3,white),(.061,3,ink),(.061,-.5,ink)):
        ring=[helmet_surface(r*cos(j*tau/32),.276+r*sin(j*tau/32),lift) for j in range(32)]
        for j in range(32):
            if last is None:face([helmet_surface(0,.276,3),ring[j-1],ring[j]],c)
            else:face([last[j-1],ring[j-1],ring[j],last[j]],c)
        last=ring
    start=len(vertices)
    printline(str(i+1),0,0,0,.046,ink)
    xx,yy,zz=zip(*vertices[start:])
    dx,dz=(max(xx)+min(xx))/2,(max(zz)+min(zz))/2
    scale=min(1,.069/(max(zz)-min(zz)))
    vertices[start:]=[helmet_surface((x-dx)*scale,.276+(z-dz)*scale,8.5) for x,y,z in vertices[start:]]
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
# Shared tucked variants for both player and patrol rigs. One mask is
# drawn in either outfit. No extra layer, material or collision hull.
for rabbit in (False,True):
    mask(rabbit,tucked=True)
    emit(41 if rabbit else 40,'Tucked rabbit hood' if rabbit else 'Tucked bear hood')
assert ids==set(range(42))
struct.pack_into('<i',bundle,4,len(ids))
(repo/'unity/Assets/Valley/Resources/SchoolKit.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
