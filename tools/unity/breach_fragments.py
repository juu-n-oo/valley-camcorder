"""Blender authoring for FieldCourse/Breaks, in metres except the unit grit.

Reviewed Hwayang slides 16-17, 25, 56-66 and the supplied deck and Muljon
office photos 12/21/22. The dark rails, banded wood sill, tile and joinery
stay as supplied. The freshly exposed veneer, tube wall gauge, chipped
paint and fragment lengths are inferred, not site measurements.
https://www.woodmagazine.com/woodworking-tips/techniques/skills/fixing-ragged-edges
  cross-grain defects on the finish edge of veneered sheet goods.
https://www.woodworks.org/wp-content/uploads/presentation_slides_Kalayil_Nuttall_Optimizing_Size_Framing_Efficiency_05.2024.pdf#page=10
  overlapping grain directions within a laminated section.
Run Blender --background --factory-startup --python tools/unity/breach_fragments.py
"""
import sys, os
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import Part, U, shade, bpy
import gzip, struct, math, random
from math import cos,sin,tau

rng=random.Random(90978)
u=rng.uniform
bpy.context.scene.render.threads_mode='FIXED'
bpy.context.scene.render.threads=2
# The short splinters buckle in the grain direction and tear across a
# staggered end. Each veneer is one closed strip with a visible end grain.
def join(p,q,c):
    p.face(q[:3],c)
    p.face([q[0],q[2],q[3]],c)
def veneer(p,wide):
    n=11 if wide else 8
    w=u(.109,.20) if wide else u(.031,.074)
    h=u(.014,.027) if wide else u(.007,.019)
    length=u(.29,.56) if wide else u(.131,.388)
    face=rng.choice(['4e634e','4a5f53','5c755d']) if wide else rng.choice(['734831','694635','83634a','936038'])
    broken=rng.choice(['c49967','b2855e','cb9e69'])
    heights=[-.50,-.29,.14,.36,.50] if wide else [-.5,.32,.5]
    layers=[]
    for j in range(n+1):
        t=j/n
        z=w*(t-.5)
        clip=.13 if j in (0,n) else 0
        # A missing fibre or two leaves long narrow tips, never a cuboid cap.
        a=length*(-.5+clip+u(.01,.19)-(.069 if j%3==1 else 0))
        b=length*( .5-clip-u(.02,.21)+(.061 if j%2==1 else 0))
        layer=[]
        for k,y in enumerate(heights):
            yo=(y+.156*sin(t*3.5)+u(-.04,.04))*h
            layer.append(((a+u(-.044,.031)*length,yo+z*.122,z),
                          (b+u(-.035,.042)*length,yo-z*.065,z+.11*w)))
        layers.append(layer)
    for j in range(n):
        a,b=layers[j:j+2]
        for k in range(len(heights)-1):
            c=shade(broken,(.68 if k%2 else 1.1)*u(.81,1.06))
            join(p,[a[k][0],b[k][0],b[k+1][0],a[k+1][0]],c)
            join(p,[b[k][1],a[k][1],a[k+1][1],b[k+1][1]],shade(c,.93))
            if j==0:join(p,[a[k][1],a[k][0],a[k+1][0],a[k+1][1]],c)
            if j==n-1:join(p,[b[k][0],b[k][1],b[k+1][1],b[k+1][0]],c)
        join(p,[a[-1][0],b[-1][0],b[-1][1],a[-1][1]],shade(face,u(.81,1.1)))
        join(p,[b[0][0],a[0][0],a[0][1],b[0][1]],shade(broken,u(.68,.88)))
def tube(p):
    # Oval dent, stepped tear and a dark open bore.
    n=10
    r=u(.023,.039);l=u(.148,.35)
    finish=rng.choice(['3b3731','4b483f','504b43'])
    row=[]
    for j in range(n):
        t=tau*j/n
        start=-l*.4+u(-.012,.021);end=l*.46+u(-.026,.024)
        oval=u(.74,.99)
        def section(scale):
            return [(x,offset+r*scale*sy*cos(t),r*scale*sz*sin(t)) for x,offset,sy,sz in
                    [(start,.003,1,1),(-.21*l,0,1,1),(.14*l,.003,oval,1.08),(end,.024,oval*.69,1.18)]]
        row.append((section(1),section(.89)))
    for j in range(n):
        a,b=row[j],row[(j+1)%n]
        for k in range(3):
            join(p,[a[0][k],b[0][k],b[0][k+1],a[0][k+1]],shade(finish,u(.86,1.2)))
            join(p,[b[1][k],a[1][k],a[1][k+1],b[1][k+1]],'24221f')
        join(p,[b[0][0],a[0][0],a[1][0],b[1][0]],'817967')
        join(p,[a[0][3],b[0][3],b[1][3],a[1][3]],'99907f')
def aggregate(p,kind):
    n=rng.randint(8,12)
    base,size,flat={'grit':('f4ede2',1,.52),'brick':('a46a4c',u(.12,.235),.37),
                    'plaster':('cebea5',u(.082,.181),.23)}[kind]
    tint=shade(base,u(.82,1.04))
    rings=[[],[],[]]
    for j in range(n):
        t=-tau*(j+u(-.18,.18))/n
        r=u(.27,.54)
        for k,(y,scale) in enumerate([(-.5,.76),(.14,1),(.47,.83)]):
            z=r*scale*size*math.sin(t)*.83
            x=r*scale*size*math.cos(t)
            rings[k].append((x,size*flat*(y+u(-.10,.11)),z))
    for j in range(n):
        k=(j+1)%n
        for a,b in zip(rings,rings[1:]):
            join(p,[a[j],a[k],b[k],b[j]],shade(tint,u(.67,1.08)))
        p.face([rings[-1][j],rings[-1][k],(0,.57*flat*size,0)],shade(tint,u(.93,1.12)))
        p.face([rings[0][k],rings[0][j],(0,-.56*flat*size,0)],shade(tint,u(.65,.92)))
def build():
    out=Path(os.environ.get('VALLEY_BREAK_DIR',str(U.parent/'FieldCourse')))
    out.mkdir(exist_ok=True,parents=True)
    variants=['splinter','plaque','bolt','brick','plaster','grit']
    faces=0
    with (out/'Breaks.valleymesh').open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',mtime=0,compresslevel=5) as stream:
        stream.write(struct.pack('<4si',b'VCM1',len(variants)*6))
        for family,kind in enumerate(variants):
            for index in range(6):
                p=Part(kind+str(index))
                if family<2:veneer(p,family==1)
                elif family==2:tube(p)
                else:aggregate(p,kind)
                faces+=p.write(stream,10*family+index)
    print('Breach fragments',out,36,'pieces',faces,'triangles')
build()
