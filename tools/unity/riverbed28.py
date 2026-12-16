"""Blender 5.3 · submerged rock groups and gravel (slides 67-71)."""
import sys, random
from pathlib import Path
from math import sin,cos,tau
sys.path.insert(0,str(Path(__file__).parent))
from heritage_mesh import begin,face,beam,finish,bundle,repo,gzip,V,bpy
rng=random.Random(2867)
R=rng.uniform
def shade(c,k):
    return tuple(min(235,round(a*k)) for a in c)
def slab(x,y,z,w,d,h,c,angular=False):
    large=w>.5
    n=23 if large else 9
    a=R(0,tau)
    outline=[]
    for i in range(n):
        t=a+i*tau/n
        k=1+.095*sin(t*3+a)+.077*cos(5*t-a)+R(-.028,.028)
        outline.append((cos(t)*w*k,sin(t)*d*k,R(-.041,.041)))
    last=[]
    profile=[(.67,-.64),(.92,-.31),(1,-.066),(.981,.096),(.914,.22),
             (.776,.343),(.594,.41),(.403,.464),(.213,.485),(.082,.49)]
    for scale,v in (profile if large else [(.73,-.61),(1,-.044),(.84,.26),(.49,.413),(.18,.467)]):
        ring=[(x+u*scale+v*w*.24,y+b*scale,z+(v+e*scale)*h+.127*u*scale+.036*b) for u,b,e in outline]
        if last:
            for j in range(n):
                face((last[j-1],last[j],ring[j],ring[j-1]),shade(c,R(.965,1.034)))
        else:face(ring[::-1],c)
        last=ring
    face(last,c)
# Separate random streams preserve the original footprints of all bed groups.
def sediment(k):
    state=rng.getstate()
    rng.seed(9130+k)
    for j in range(3):
        angle=2.094*j+R(-.43,.43)
        radius=R(.69,.94) if k<4 else R(.32,.81)
        cx,cy=cos(angle)*radius,.76*sin(angle)*radius
        c=rng.choice([(146,128,93),(149,138,116),(120,109,78)])
        # Low, tapered lenses of trapped sand. The bottom intersects the bed.
        last=[]
        for radius,height in [(1.0,-.079),(.81,.017),(.48,.034)]:
            ring=[]
            for t in range(15):
                a=t*tau/15
                r=radius*(1+.13*sin(a*3+angle)+.06*cos(a*5))
                dx,dy=.381*r*cos(a),.273*r*sin(a)
                ring.append((cx+dx,cy+dy,height+.021*dx+.016*dy+.003*sin(a*5)))
            if last:
                for t in range(15):face((last[t-1],last[t],ring[t],ring[t-1]),c)
            else:face(ring[::-1],c)
            last=ring
        face(last,c)
        for i in range(8):
            a=i*2.4
            r=.22*((i+1)/8)**.5
            w=R(.014,.049)
            # Tiny stones only need a bevel and crown. Bury the skirt in the sand.
            dx,dy=r*cos(a),r*sin(a)*.69
            x,y=cx+dx,cy+dy
            top=.036+.021*dx+.016*dy-.012*(r/.22)**2
            depth=w*R(.63,.98)
            rise=w*R(.43,.75)
            color=rng.choice([c,(96,90,81),(172,161,139),(109,105,90)])
            lower=[]
            upper=[]
            for t in range(6):
                phi=a+tau*t/6
                u,v=w*cos(phi),depth*sin(phi)
                lower.append((x+u,y+v,top-.023))
                upper.append((x+u*.72,y+v*.76,top+rise*.6+.11*u))
            for t in range(6):
                face((lower[t-1],lower[t],upper[t],upper[t-1]),color)
                face((upper[t-1],upper[t],(x+w*.13,y,top+rise)),shade(color,1.04))
            face(lower[::-1],color)
    rng.setstate(state)


def spillway(side):
    # y is distance from the lip after accounting for the skew of the weir.
    def level(y):
        return -1.38*max(0,min(1,y/2.8))
    def rock(x,y,w,d,h,emerge):
        slab(x,y+skew*x,level(y)+emerge-.48*h,w,d,h,
             rng.choice([(100,97,82),(115,109,96),(94,92,89),(121,117,105)]),True)
    skew=.19856171334
    for i,(x,y,w,d,h,out) in enumerate([
        (-2.57,.24,1.38,1.07,1.64,.77),(-1.93,1.48,.91,.85,1.62,.56),
        (-2.56,2.95,1.31,.86,1.24,.59),(-.35,.56,.66,.59,1.11,.39),
        (.09,2.37,.82,.65,1.36,.43),(1.66,1.33,.96,.83,1.58,.61),
        (2.45,.06,1.11,.79,1.27,.52),(2.23,2.84,.88,.61,1.18,.51),
        (-1.41,3.66,.56,.43,.71,.21),(.85,3.59,.53,.41,.86,.27)]):
        x*=side
        rock(x,y,w,d,h,out)
        for j in range(3):
            t=R(0,tau)
            rock(x+w*cos(t)*.91,y+d*sin(t)*.75,R(.18,.43),R(.16,.41),.74,R(.08,.24))
    finish(8 if side==1 else 10,'Weathered spillway rock '+str(side))
    # Braided surface strips. Breaks in the slope form a lip and a short plunge.
    for branch,(start,end,span) in enumerate([(-1.15,-.85,.53),(.62,1.16,.46),(-.94,-1.73,.29),(1.11,.64,.25)]):
        last=None
        for j in range(61):
            t=j/60
            y=-.22+t*4.83
            center=side*(start+(end-start)*t+.13*sin(8*t+branch))
            width=span*(.93+.22*cos(11*t+branch)+.35*t)
            ring=[]
            for i in range(13):
                u=i/6-1
                x=center+u*width
                z=level(y)
                for lip in (.82+branch*.14,2.21+branch*.11):
                    q=(y-lip+.07*sin(12*x))/.56
                    if 0<q<1:z+=.23*sin(q*3.141593)**1.4
                z+=.083-.139*u**4+.027*sin(27*x+1.53*y)+.021*cos(14*y+3*x)
                z-=.2*(max(0,abs(t-.5)-.39)/.11)**2
                ring.append((x,y+skew*x,z))
            if last:
                for i in range(12):
                    face((last[i],last[i+1],ring[i+1],ring[i]),(185,201,193))
            last=ring
    finish(9 if side==1 else 11,'Split cascade '+str(side))

begin(16)
for k in range(8):
    # Embed the skirt below the local tangent plane. Keep the large and
    # pebble clusters separate to avoid collision on loose gravel.
    large=k<4
    if large:
        slab(0,0,.015,.86,.65,.96,(114,109,96),k%2==0)
    for j in range(18 if large else 26):
        a=j*2.399
        r=R(.64,1.17) if large else R(.06,1.05)
        w=R(.14,.31) if large else R(.036,.167)
        c=rng.choice([(139,125,99),(98,99,92),(89,102,61),(123,119,92),(137,135,122),(97,82,70)])
        slab(r*cos(a),.79*r*sin(a),-.008,w,w*R(.52,.94),w*R(.89,1.57),c,j%5==0)
    sediment(k)
    finish(k,'Submerged granite %02d'%k)
spillway(1)
spillway(-1)
# A narrow anabranch downstream of the left lip, with two open ends.
# Local Y points downstream and the water plane is at local Z zero.
def thalweg(t):
    return -.28*t+.29*sin(t*5.1)-.16*sin(t*9.2)
def half_width(t):
    return .57+.21*cos(7*t)+.14*sin(11*t)
for side in (-1,1):
    for j in range(12):
        t=(j+.5)/12
        w=R(.43,.78)
        x=thalweg(t)+side*(half_width(t)+w*.89)
        y=7*t+R(-.11,.11)
        h=R(1.31,1.86)
        slab(x,y,-.44+R(-.12,.13),w,R(.61,.91),h,rng.choice([(94,97,81),(109,108,99),(116,108,93)]))
        for n in range(3):
            slab(x+R(-.34,.34),y+R(-.49,.49),-.14,R(.16,.36),R(.18,.44),R(.36,.72),(98,95,79))
finish(12,'Left bank side channel and rock bar')
last=[]
for j in range(85):
    t=j/84
    ring=[]
    for i in range(15):
        u=i/7-1
        x=thalweg(t)+u*(half_width(t)+.14)
        # Short, skewed crests break at different times across the stream.
        crest=.027*sin(t*29+x*5+1.7*sin(7*u+15*t))+.016*cos(t*73+u*6)
        crest+=.013*sin(31*u+8*t)*cos(147*t-3*u)
        h=.023+crest-.061*u**4-.14*max(0,1-min(t,1-t)*12)
        ring.append((x,t*7,h))
    if last:
        for i in range(14):
            face((last[i],last[i+1],ring[i+1],ring[i]),(163,185,178))
    last=ring
finish(13,'Side channel standing waves')
# Cross section sampled along +X at world Z=-10, from the right shoreline up to the spring.
profile=[-.030,.065,.186,.245,.368,.512,.660,.832,1.034,1.248,1.500,1.816,2.159,2.514,2.866]
def stream(s):
    a=max(0,14-s)
    i=min(13,int(a))
    bed=profile[i]+(profile[i+1]-profile[i])*(a-i)
    head=.22+.10*sin(s*1.47)+.055*cos(s*2.63)
    level=bed+head if s<=14 else .22*max(0,1-(s-14)/1.8)**2
    return .27*sin(s*.96)+.12*sin(s*2.24), .51+.1*cos(2*s)+s*.017,level
for sign in [-1,1]:
    for j in range(26):
        s=j*.585
        x,w,z=stream(s)
        a=R(.29,.76)
        slab(x+sign*(w+a*.86+R(-.12,.18)),s,z-.42,a,R(.36,.81),R(.73,1.61),(96,98,90))
        for k in range(4):
            slab(x+sign*(w+R(-.09,.83)),s+R(-.31,.31),z-.155,R(.10,.28),R(.14,.34),R(.27,.65),(111,103,89))
slab(0,-.36,3.02,1.21,.73,1.67,(96,94,84))
finish(14,'Spring and tributary banks')
last=[]
for j in range(161):
    s=j*.1
    x,w,z=stream(s)
    ring=[]
    for i in range(17):
        u=(i-8)/8
        ripple=.023*sin(s*19+6*u)+.017*cos(s*8-14*u)
        ring.append((x+u*w,s,z+(ripple-.041*u**4)*min(1,max(0,15.85-s))))
    if last:
        for i in range(16):
            face((last[i],last[i+1],ring[i+1],ring[i]),(96,119,109))
    last=ring
finish(15,'Tributary water')
out=repo/'unity/Assets/Valley/Resources/ValleyMap/Riverbed28.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
if '--' in sys.argv:bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()))
