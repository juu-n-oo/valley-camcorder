"""Blender 5.3. Joint-local garments for the two slide 28 mascots."""
from pathlib import Path
from math import sin, cos, pi, tau, sqrt
import sys
import struct
import bpy
sys.path.insert(0,str(Path(__file__).resolve().parent))
from heritage_mesh import begin, beam, box, face, finish as export, repo, bundle, gzip, vertices, faces

def finish(index, name):
    # The patrol rig faces Unity +Z, mapped to Blender +Y by the importer.
    vertices[:]=[(x,-y,z) for x,y,z in vertices]
    faces[:]=[f[::-1] for f in faces]
    # Keep ink boundaries and the other outfit parts intact. Only the two
    # textile hoods share smooth normals and identical packed corners.
    cap=index in (5,18)
    header=len(bundle)
    export(index,name,soften=1.0 if cap else 0,indexed=cap)
    if not cap:
        # With unindexed faces, the writer enumerates reversed corners
        # while retaining pre-reflection vertex ids. Restore the front
        # side of each triangle without re-triangulating surface panels.
        count,width=struct.unpack_from('<2i',bundle,header+12)
        assert width==4
        for offset in range(len(bundle)-count*width,len(bundle),12):
            b,c=struct.unpack_from('<2i',bundle,offset+4)
            struct.pack_into('<2i',bundle,offset+4,c,b)


ivory=(187,179,167)
skin=(183,141,112)
blue=(46,71,105)
ink=(21,21,28)
rubber=(40,40,47)
stud=(127,130,131)
gold=(212,166,42)
cover=(29,48,113)
paper=(171,150,114)
begin(25)

def loft(profile,color,x=0,y=0,n=28,*,bottom=True,top=True):
    last=None
    for h,a,b,dx,dy in profile:
        ring=[(x+dx+a*cos(tau*i/n),y+dy+b*sin(tau*i/n),h) for i in range(n)]
        if last is None:
            if bottom:face(ring[::-1],color)
        else:
            for i in range(n):
                face([last[i-1],last[i],ring[i],ring[i-1]],color)
        last=ring
    if top:face(last,color)

def oval(x,y,z,a,b,c,color,n=16):
    loft([(z+c*sin(i*pi/12),a*cos(i*pi/12),b*cos(i*pi/12),0,0)
          for i in range(-5,6)],color,x,y,n)

def seam(path,r,color):
    for a,b in zip(path,path[1:]):
        beam(a,b,r,color,6)

def band(x,y,z,a,b,h,color):
    loft([(z-h*.5,a,b,0,0),(z+h*.5,a,b,0,0)],color,x,y,20)

# Cotton shirt, tucked waistband.
oval(0,0,.004,.208,.142,.117,blue)
band(0,0,.045,.213,.15,.052,(32,47,69))
finish(1,"Denim waistband")

loft([(-.46,.191,.123,0,0),(-.33,.17,.12,0,0),(-.07,.21,.137,0,0),
      (.045,.259,.129,0,0),(.108,.194,.102,0,0),(.129,.109,.094,0,0)],ivory)
band(0,0,.131,.111,.097,.017,(153,149,140))
# Two bound directories. Brass clasps, paper signatures, navy spine.
for side in [-1,1]:
    y=side*.182
    box(0,y,-.161,.409,.087,.49,paper)
    for i in range(16):
        box(0,y-.039+i*.005,-.161,.412,.0016,.492,(146+i%3*7,131,106))
    for sign in [-1,1]:
        box(0,y+sign*.046,-.161,.425,.007,.505,cover)
    box(-side*.209,y,-.161,.009,.096,.505,(26,39,85))
    for h in [.046,-.355]:
        box(-side*.214,y,h,.003,.073,.009,gold)
    # Inside back cover, night-to-dawn gradient and floating yellow volumes (slide 29).
    for i in range(32):
        v=i/31
        box(0,side*.131,-.405+i*.0156,.415,.002,.0158,
            (int(162-127*v),int(164-131*v),int(145-60*v)))
    for i in range(11):
        x=.15*sin(i*2.17)
        z=-.19+.136*cos(i*1.21)
        box(x,side*.128,z,.015,.002,.002,ivory)
        box(x,side*.128,z,.002,.002,.015,ivory)
    for i in range(3):
        box(.089-i*.08,side*.128,-.26+i*.117,.074,.003,.041,gold)
    # The sheet shows the same blue front cover facing outward on both books.
    outer=side*.233
    for i in range(3):
        box(side*.164,outer,-.338-i*.02,.078,.003,.016,[gold,ivory,(161,81,66)][i])
    for i in range(42):
        a=i*tau/42
        b=(i+1)*tau/42
        beam((.14*cos(a),outer,-.188+.115*sin(a)),(.14*cos(b),outer,-.188+.115*sin(b)),.0017,(89,111,146),5)
    for a,b in [((-.077,-.196),(.049,-.196)),((.049,-.196),(.09,-.137)),((-.068,-.264),(-.027,-.196)),((-.027,-.196),(.034,-.26))]:
        beam((a[0],outer,a[1]),(b[0],outer,b[1]),.0026,ivory)
    for h in [-.116,-.266]:
        box(0,side*.245,h,.446,.02,.057,ink)
        box(0,side*.257,h,.099,.012,.07,rubber)
        box(0,side*.265,h,.067,.006,.05,ink)
        for dx in [-.043,.043]:
            box(dx,side*.265,h,.005,.006,.052,stud)
        box(side*.223,0,h,.012,.49,.057,ink)

# Vector lettering and fictional print, no scans or contact details in the build.
font=bpy.data.fonts.load('C:/Windows/Fonts/malgunbd.ttf')
def label(text,x,z,width,color):
    curve=bpy.data.curves.new('Print','FONT')
    curve.font=font
    curve.body=text
    curve.resolution_u=2
    obj=bpy.data.objects.new('Print',curve)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.update()
    mesh=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    scale=width/obj.dimensions.x
    for sign in (-1,1):
        for poly in mesh.polygons:
            corners=[mesh.vertices[i].co for i in poly.vertices]
            if poly.area<1e-8:continue
            face([(sign*(x+v.x*scale),sign*.234,z+v.y*scale) for v in reversed(corners)],color)
    bpy.data.objects.remove(obj,do_unlink=True)

label('2000-2001',-.174,.05,.122,ivory)
label('전화번호부',-.052,-.051,.229,gold)
label('한국통신   /   상호편',-.038,.008,.186,ivory)
finish(3,'Shirt and twin directory harness')
def mask_profile(tucked=False):
    hood=[(-.147,.119,.119,0,0),(-.112,.126,.120,0,0),(-.097,.126,.119,0,0),
          (-.07,.131,.122,0,0),(-.035,.142,.131,0,0),(.016,.193,.17,0,0),
          (.08,.213,.196,0,0),(.15,.204,.194,0,0),(.223,.187,.178,0,0),
          (.289,.149,.145,.01,0),(.331,.102,.103,.04,0),(.367,.041,.057,.107,0),
          (.359,.019,.037,.152,.014)]
    if tucked:
        # Only the final two fabric rings are folded inward under an
        # additional hood / helmet. Keep the outline, print and neck
        # below the cover line and the loose standalone cap unchanged.
        hood[-2:]=[(.352,.041,.057,.058,0),(.367,.019,.037,.078,.014)]
    return hood

def mask(rabbit,tucked=False):
    hood=mask_profile(tucked)
    loft(hood,ivory,n=48)
    # The continuous rolled hem is the neck seam. Straight cords across
    # the neck taper used to separate in profile and poke out at the nape.
    # Curved screen print across the front of the hood.
    def wrap(u,v,layer):
        for low,high in zip(hood,hood[1:]):
            if low[0]<=v<=high[0]:
                t=(v-low[0])/(high[0]-low[0])
                a,b,dx=[low[k]+t*(high[k]-low[k]) for k in [1,2,3]]
                return (u,-b*sqrt(max(.001,1-((u-dx)/a)**2))-.0012-layer*.25,v)
        raise ValueError(v)
    def patch(x,z,w,h,tilt,depth,color):
        last=None
        for i in range(1,17):
            ring=[]
            for j in range(36):
                a=tau*j/36
                v=h*sin(a)*i/16
                ring.append(wrap(x+w*cos(a)*i/16+tilt*v,z+v,depth))
            for j in range(36):
                face(([last[j-1],ring[j-1],ring[j],last[j]] if last else
                      [wrap(x,z,depth),ring[j-1],ring[j]]),color)
            last=ring
    pigment=gold if rabbit else (62,79,151)
    for sign in [-1,1]:
        patch(sign*.082,.204 if rabbit else .192,.034 if rabbit else .054,
              .093 if rabbit else .05,sign*.27 if rabbit else 0,.011,pigment)
    patch(0,.112,.144,.098,0,.014,pigment)
    for sign in [-1,1]:
        patch(.061*sign,.111,.009,.022,0,.018,ink)
        seam([wrap(sign*.013*(1-cos(i*pi/8)),.082-.014*sin(i*pi/8),.019)
              for i in range(9)],.004,ink)
    if not rabbit:patch(0,.091,.014,.008,0,.02,ink)

for rabbit in [False,True]:
    mask(rabbit)
    finish(18 if rabbit else 5,'Rabbit hood' if rabbit else 'Bear hood')

for side,base in [(-1,6),(1,12)]:
    def pad(x,y,z,w,d,h):
        oval(x,y,z,w,d,h,ink)
        oval(x,y-.009,z,w*.91,d,h*.89,rubber)
        for i in [-1,1]:
            for j in [-1,1]:
                oval(x+i*w*.52,y-d*.78-.009,z+j*h*.45,.009,.006,.009,stud,8)
    loft([(-.355,.059,.058,0,.014),(-.224,.063,.066,0,.008),(-.158,.064,.063,0,.002),
          (-.145,.061,.061,.005*side,0),(-.129,.051,.052,.009*side,0)],skin)
    loft([(-.153,.096,.095,.031*side,0),(-.142,.099,.098,.031*side,0),
          (-.113,.092,.092,.025*side,0),(.016,.087,.074,0,0),(.067,.056,.048,-.009*side,0)],ivory)
    # Double folded hem and two rows of topstitching cover the skin termination.
    loft([(-.155,.097,.096,.031*side,0),(-.152,.099,.098,.031*side,0),
          (-.144,.100,.099,.031*side,0),(-.141,.098,.097,.031*side,0)],(163,154,142))
    for level in (-.151,-.146):
        seam([(.031*side+.100*cos(i*tau/36),.099*sin(i*tau/36),level)
              for i in range(37)],.00065,ivory)
    band(0,.012,-.272,.069,.068,.044,ink)
    finish(base,'Short sleeve')
    loft([(-.28,.022,.021,0,-.015),(-.267,.029,.026,0,-.015),
          (-.246,.037,.034,0,-.014),(-.213,.049,.047,0,-.012),
          (-.083,.063,.06,0,0),(.026,.058,.057,0,0)],skin)
    oval(0,-.015,-.294,.029,.026,.028,skin,24)
    band(0,0,-.057,.069,.069,.041,ink)
    pad(.042*side,-.025,.0,.066,.067,.089)
    finish(base+1,'Elbow guard')
    loft([(-.088,.034,.016,0,0),(-.075,.042,.021,0,0),(-.043,.043,.025,0,0),
          (-.018,.034,.024,0,0),(.013,.029,.023,0,0)],skin)
    # Thumb has its own path outside the four flexion planes.
    beam((-.031*side,0,-.034),(-.053*side,-.016,-.063),.012,skin,12)
    beam((-.053*side,-.016,-.063),(-.054*side,-.027,-.084),.010,skin,12)
    oval(-.054*side,-.027,-.084,.009,.010,.011,skin)
    finish(base+2,'Hand')
    # A 20 mm pitch keeps the lateral envelopes disjoint through the curl.
    for i,length in enumerate((.064,.071,.066,.053)):
        x=(i-1.5)*.020*side
        radius=(.009,.0092,.0088,.0077)[i]
        loft([(-length*t,radius*k,radius*k,0,-bend) for t,k,bend in [
            (1,.22,.018),(.97,.68,.017),(.91,.86,.015),(.76,.88,.011),
            (.7,.81,.009),(.63,.96,.007),(.49,.92,.004),(.41,1,.002),
            (.33,.91,.001),(.12,.98,0),(0,.97,0),(-.07,.69,0)]],skin,x,0,12)
        oval(x,-.008,-length*.81,.0048,.0022,.0048,(197,154,130),10)
        finish(20+(4 if side>0 else 0)+i,'Patrol digit')

    loft([(-.454,.093,.087,0,-.026),(-.347,.095,.092,0,-.021),
          (-.101,.103,.106,0,0),(.063,.101,.091,0,0)],blue)
    band(0,-.021,-.353,.099,.098,.046,ink)
    box(0,.098,-.071,.116,.016,.119,(41,63,93))
    seam([(.105*side,0,-.106),(.098*side,-.021,-.322)],.003,(82,96,112))
    finish(base+3,'Jeans and back pocket')
    loft([(-.382,.111,.113,0,.03),(-.353,.121,.118,.003,.03),(-.336,.111,.112,0,.027),
          (-.31,.113,.106,.009*side,.027),(-.264,.101,.098,0,.024),
          (-.094,.088,.088,0,.008),(.034,.091,.088,0,0)],blue)
    band(0,.005,-.052,.098,.094,.047,ink)
    pad(0,-.079,.003,.098,.054,.106)
    finish(base+4,'Folded hem and knee guard')
    loft([(-.088,.108,.171,0,-.053),(-.065,.109,.174,0,-.053),(-.031,.113,.169,0,-.054)],ivory)
    band(0,-.054,-.032,.114,.17,.01,ink)
    oval(0,-.042,-.012,.106,.166,.081,rubber)
    # Wrap the canvas toe around the upper rather than burying it under
    # the rubber dome. Keep the same forward reach as the old toe box.
    oval(0,-.165,-.010,.090,.058,.060,ivory)
    for i in range(4):
        v=-.14+i*.025
        # A flattened braid follows the same ellipsoid as the vamp. Bury
        # only the two very ends where they pass through the eyelets.
        prev=None
        for x in (-.048,-.04,-.02,0,.02,.04,.048):
            crown=-.012+.081*sqrt(1-(x/.106)**2-((v+.042)/.166)**2)
            center=crown+(-.008 if abs(x)>.044 else .0008)
            loop=[(x,v+.006*cos(tau*j/6),center+.0037*sin(tau*j/6)) for j in range(6)]
            if prev is None:
                face(loop[::-1],ivory)
            else:
                for j in range(6):
                    face([prev[j-1],prev[j],loop[j],loop[j-1]],ivory)
            prev=loop
        face(prev,ivory)
    finish(base+5,'Canvas sneaker')
# Open two-row glass case, local origin on the centre of the palm support.
# Axes here are lateral, depth, height. Export without the costume reflection.
box(0,.001,0,.174,.002,.037,blue)
for side in (-1,1):
    beam((-.087,.009,side*.018),(.087,.009,side*.018),.0014,gold,12)
    box(0,.005,side*.018,.174,.008,.002,cover)
    box(side*.086,.006,0,.002,.012,.037,ink)
    for z in (-.013,.013):
        oval(side*.086,.012,z,.0014,.0012,.0014,stud,10)
for i in range(11):
    box((i-5)*.017,.003,0,.0008,.002,.034,ivory)
box(0,.003,0,.17,.002,.0008,ivory)
export(28,'Patrol glass case')
if __name__=='__main__':
    (repo/'unity/Assets/Valley/Resources/ValleyDemo/Mascots.valleymesh').write_bytes(gzip.compress(bundle,mtime=0))
