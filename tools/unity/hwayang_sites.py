"""Blender authoring for the Chaeun altar, upper terrace and valley buildings."""
from pathlib import Path
import sys
from math import tau, cos, sin, pi, sqrt
from random import Random
sys.path.insert(0, str(Path(__file__).resolve().parent))
from heritage_mesh import begin, box, beam, face, finish, repo, bundle, gzip, V

rng = Random(914)
gold, honey, bronze = (179,143,62), (152,99,31), (99,58,25)
ink, black, coral = (39,25,22), (27,30,39), (134,46,37)
ivory, pine, jade = (169,157,127), (29,76,62), (49,125,99)
wood, dark, tile = (107,61,39), (62,39,29), (54,59,65)


def connect(lower, upper, color):
    for i in range(len(lower)):
        face([lower[i-1],lower[i],upper[i],upper[i-1]], color)


def turned(x,y,z, profile, color, n=16):
    rings=[]
    for h,rx,ry in profile:
        ring=[(x+rx*cos(tau*i/n), y+ry*sin(tau*i/n), z+h) for i in range(n)]
        if rings:
            connect(rings[-1],ring,color)
        rings.append(ring)
    face(rings[0][::-1],color)
    face(rings[-1],color)


def oval(x,y,z,a,b,c,color,n=10):
    turned(x,y,z,[(c*h,a*r,b*r) for h,r in
           ((-.98,.2),(-.7,.715),(-.35,.94),(0,1),(.35,.94),(.7,.715),(.98,.2))],color,n)


def stroke(points,r,color):
    for p,q in zip(points,points[1:]):
        beam(p,q,r,color,7)


def icon(x,scale,central):
    # Seated figure, facing local -Y. Flanking figures have gilt crowns.
    def pos(a,b,c):
        return (x+a*scale,1.985+b*scale,.79+c*scale)
    def orb(a,b,c,w,d,h,col,n=10):
        oval(*pos(a,b,c),w*scale,d*scale,h*scale,col,n)
    def line(coords,r,col):
        stroke([pos(*p) for p in coords],r*scale,col)
    def lathe(profile,col):
        turned(*pos(0,0,0),[(a*scale,b*scale,c*scale) for a,b,c in profile],col,20)
    for i,(w,z,c) in enumerate(((.47,.034,bronze),(.44,.093,coral),(.42,.155,gold),(.45,.194,honey))):
        box(*pos(0,0,z),2*w*scale,.57*scale,.065*scale,c)
    for j in range(13):
        orb(.395*cos(j*pi/12),-.275*sin(j*pi/12),.19,.047,.039,.065,gold)
    lathe([(.2,.32,.2),(.35,.274,.19),(.53,.246,.16),(.72,.31,.155),
           (.78,.267,.136),(.813,.11,.108),(.9,.1,.09)],honey)
    orb(0,-.025,.347,.43,.23,.122,gold,18)
    for s in (-1,1):
        orb(s*.212,-.145,.322,.217,.123,.093,honey)
        orb(s*.099,-.218,.38,.135,.071,.046,gold)
        orb(s*.275,0,.592,.094,.143,.199,gold)
        orb(s*.272,-.123,.485,.092,.145,.087,honey)
        for j in range(3):
            u=.253+j*.026
            line([(s*u,-.088,.746),(s*(u-.04),-.162,.56),(s*(u-.12),-.184,.412)],.012,gold)
        orb(s*.16,-.008,.986,.029,.046,.083,gold)
    for j in range(5):
        line([(.19*t,-.169+.055*t*t,.444+j*.05+.105*t*t) for t in [i/5 for i in range(-5,6)]],.009,gold)
    lathe([(.842,.066,.072),(.879,.124,.125),(.94,.155,.153),(1.035,.166,.159),
           (1.098,.155,.151),(1.137,.126,.12)],gold)
    for s in (-1,1):
        line([(s*.022,-.158,1.025),(s*.069,-.15,1.04),(s*.113,-.118,1.028)],.006,bronze)
        line([(s*.031,-.158,.995),(s*.064,-.149,.99),(s*.102,-.129,.998)],.004,ink)
    orb(0,-.155,.978,.019,.024,.036,gold)
    line([(-.036,-.149,.934),(0,-.154,.929),(.036,-.149,.934)],.005,bronze)
    orb(0,-.16,1.045,.008,.006,.008,ivory)
    hair=black if central else honey
    lathe([(1.067,.169,.156),(1.135,.158,.153),(1.192,.104,.1),(1.224,.057,.057)],hair)
    for j in range(3):
        for i in range(19):
            a=tau*(i+j*.5)/19
            r=.164-.016*j
            orb(r*cos(a),r*sin(a),1.092+j*.034,.021,.021,.025 if central else .05,hair,6)
    orb(0,0,1.22,.065,.061,.04,hair)
    orb(0,0,1.264,.022,.022,.025,gold)
    # Raised right hand, left resting on the crossed legs.
    line([(-.28,-.15,.49),(-.252,-.225,.563),(-.233,-.215,.69)],.046,gold)
    orb(-.233,-.215,.713,.048,.028,.061,gold)
    orb(.134,-.215,.465,.092,.058,.035,gold)
    for i in range(4):
        u=-.267+i*.021
        line([(u,-.214,.741),(u,-.218,.803-abs(2-i)*.01),(u,-.239,.772 if i==2 else .81-abs(2-i)*.01)],.009,gold)
        line([(.134,-.188-i*.015,.479),(.068,-.195-i*.015,.488)],.008,gold)
    line([(-.192,-.219,.706),(-.205,-.249,.752),(-.224,-.244,.77)],.013,gold)


begin(6)
for x in (-.94,0,.94):
    icon(x,1 if x==0 else .78,x==0)
for x in (-.53,.53):
    turned(x,1.59,.77,[(0,.082,.082),(.044,.08,.08),(.07,.024,.024),
                       (.21,.036,.036),(.235,.078,.078)],gold)
    beam((x,1.59,1.005),(x,1.59,1.271),.032,ivory)
for x in (-.94,0,.94):
    h=1.81 if not x else 1.565
    r=.326 if not x else .254
    for i in range(28):
        def rim(j):
            return (x+r*cos(j*tau/28),2.35,h+r*sin(j*tau/28))
        beam(rim(i),rim(i+1),.016,gold)
    beam((x,2.36,h),(x,2.405,h),r,pine,28)
finish(0,'Chaeun altar triad')

def masonry(x,y,z,w,d,h):
    # Chamfered faces, varied joints and a recessed upper course.
    for j in range(3):
        a=w*(.44 if j!=1 else .5)
        b=d*(.43 if j!=1 else .5)
        ring=[(x+a*u,y+b*v,z+h*(.03,.35,.975)[j]) for u,v in
              ((-.82,-1),(.77,-1),(1,-.69),(1,.79),(.83,1),(-.88,1),(-1,.68),(-1,-.73))]
        if j:
            connect(prev,ring,col)
        else:
            q=rng.randint(81,126)
            col=(q,q-3,q-12)
            face(ring[::-1],col)
        prev=ring
    face(prev,col)


def wall(x1,x2,y,z,n):
    for layer in range(n):
        x=x1
        while x<x2-.01:
            w=rng.uniform(.49,1.08)
            if x+w>x2-.35:w=x2-x
            masonry(x+w/2,y+rng.uniform(-.047,.047)+layer*.018,z+layer*.32,w,.56,.329)
            x+=w


# Raised precinct, three paired lattice doors, a double eave with raised corners.
box(0,0,-1.69,8.55,6.5,3.23,(78,72,59))
box(0,0,-.092,8.68,6.57,.18,(131,124,107))
for s in (-1,1):
    wall(*sorted([s*.96,s*4.35]),-3.35,-2.9,9)
    for j in range(13):
        masonry(s*4.18,-3+j*.49,-.38,.49,.51,.44)
for i in range(14):
    top=-2.08+i*.16
    box(0,-7.12+i*.29,top-.46,1.91,.307,.92,(124+i%3*5,119+i%3*5,108))
    for s in (-1,1):
        masonry(s*1.03,-7.12+i*.29,top-.55,.25,.31,.69)
box(0,-3.39,-.36,1.96,.4,.72,(127,122,106))
box(0,0,1.19,5.85,3.68,2.38,(113,48,36))
for x in (-2.88,-.96,.96,2.88):
    beam((x,-1.91,.07),(x,-1.91,2.32),.116,coral,16)
    box(x,-1.91,.106,.3,.32,.21,ivory)
    for j in range(4):
        box(x,-2.03-j*.062,2.015+j*.112,.32+.16*j,.42+.13*j,.108,(jade,pine,coral,pine)[j])
for x in (-1.92,0,1.92):
    for s in (-1,1):
        a=x+.396*s
        box(a,-1.871,1.055,.779,.067,1.81,jade)
        box(a,-1.912,1.228,.68,.023,1.217,ivory)
        for sign in (-1,1):
            for i in range(-8,9):
                intercept=i*.11
                lo=max(-.34,-.6-intercept)
                hi=min(.34,.6-intercept)
                if hi-lo>.01:
                    beam((a+lo,-1.937,1.23+sign*(lo+intercept)),
                         (a+hi,-1.937,1.23+sign*(hi+intercept)),.013,pine,5)
        box(a,-1.919,.386,.655,.026,.3,pine)
        for j in range(7):
            oval(a+.16*cos(j*tau/7),-1.947,.395+.07*sin(j*tau/7),.065,.014,.035,ivory,6)
        oval(a,-1.95,.386,.069,.02,.071,coral)
        beam((a-s*.326,-1.93,1),(a-s*.326,-2,1),.035,bronze)
for i in range(5):
    box(0,-2.08,2.011+i*.095,6.19,.22,.091,(jade,coral,pine,ivory,pine)[i])
for s in (-1,1):
    for i in range(39):
        x=(i-19)*.19
        z=2.48+.28*(x/3.61)**4
        beam((x,1.9*s,z+.14),(x,2.67*s,z),.079,pine)
        beam((x,2.67*s,z),(x,2.7*s,z),.052,ivory)
        beam((x,2.7*s,z),(x,2.723*s,z),.027,coral)
    for i in range(41):
        for j in range(7):
            def roof(u,v):
                f=v/7
                a=(u/41*2-1)*s
                return V((a*(3.95-1.39*f),s*(f-1)*2.78,2.56+1.37*f**1.64+.322*a**4*(1-.55*f)))
            p,q,r,t=roof(i,j),roof(i+1,j),roof(i+1,j+1),roof(i,j+1)
            face((p,q,r,t),tile)
            face([v-V((0,0,.061)) for v in (t,r,q,p)],dark)
            beam(p,t,.041,(68,71,75),6)
            if j==0:beam(p,q,.073,dark)
            if i==0:beam(p,t,.108,tile)
    for j in range(7):
        p,t=roof(0,j),roof(0,j+1)
        a,b=V((p.x,0,p.z)),V((t.x,0,t.z))
        if j==6:face((p,t,a),tile)
        else:face((p,t,b,a),tile)
        for u,v in ((p,t),(a,b)):
            beam(u,v,.073,tile)
    for j in range(7):
        p,t=roof(41,j),roof(41,j+1)
        a,b=V((p.x,0,p.z)),V((t.x,0,t.z))
        face((a,t,p) if j==6 else (a,b,t,p),tile)
        beam(p,t,.107,tile)
beam((-2.67,0,4.08),(2.67,0,4.08),.127,tile)
finish(1,'Upper Samseonggak terrace')

# Bend between the existing road stub and the south crossing.
route=[(-373.32,-539.88,8.39),(-378,-541.57,8.18),(-381,-541.7,7.95),
       (-384,-540.3,7.76),(-386,-537,7.57),(-387,-531,7.28),
       (-388,-517,6.76),(-388,-505,6.16),(-387,-497,5.86),(-385,-486.7,5.57)]
rows=[]
for i,(x,y,z) in enumerate(route):
    prev=route[max(0,i-1)]
    nxt=route[min(len(route)-1,i+1)]
    dx,dy=nxt[0]-prev[0],nxt[1]-prev[1]
    length=sqrt(dx*dx+dy*dy)
    # positive offset is on the left of the path
    row=[(x-dy*r/length,y+dx*r/length,h) for r,h in
         ((-8.8,-.1),(-2.12,z-.14),(-1.86,z),(1.86,z),(2.12,z-.14),(8.8,-.1))]
    if rows:
        for j,color in enumerate(((87,83,60),(115,105,82),(137,130,114),(115,105,82),(87,83,60))):
            face((rows[-1][j],row[j],row[j+1],rows[-1][j+1]),color)
        for j in (1,4):
            a,b=V(rows[-1][j]),V(row[j])
            if i>=4:
                beam(a+V((0,0,.76)),b+V((0,0,.76)),.067,(132,131,121))
                count=max(1,round((a-b).length/2.7))
                for k in range(count):
                    p=a.lerp(b,k/count)
                    box(*p,.097,.113,1.71,(98,94,84))
                    box(*(p+V((0,0,.845))),.115,.122,.059,(172,117,33))
    rows.append(row)

def granite(x,y,z,w,d,h):
    # Broken faces, shallow ledges and weathered seams.
    tilt=rng.uniform(-.11,.11)
    phase=rng.random()*.47
    outline=[]
    for i in range(9):
        angle=i*tau/9+phase
        outline.append((cos(angle)*rng.uniform(.88,1.09),sin(angle)*rng.uniform(.87,1.07)))
    q=rng.randint(93,128)
    for j,(t,r) in enumerate(((-.14,.87),(.18,1),(.71,.93),(.94,.79),(1,.56))):
        ring=[(x+w*(u*r+tilt*t),y+d*v*r,z+h*(t+tilt*u+.043*v)) for u,v in outline]
        if j:
            connect(prev,ring,(q,q-5,q-12))
        else:
            face(ring[::-1],dark)
        prev=ring
    face(ring,(q+6,q+3,q-5))


# Fractured granite shoulders on the outside of the raised curve.
for j in range(1,len(route)):
    a,b=V(route[j-1]),V(route[j])
    for i in range(8):
        p=a.lerp(b,(i+.5)/8)
        for s in (-1,1):
            if j<=3 and s>0:continue
            delta=V((a.y-b.y,b.x-a.x,0)).normalized()
            center=p+delta*s*rng.uniform(3.9,4.7)
            if j<=2 and s<0:continue
            if j in (3,4,5) and s<0:continue
            size=rng.uniform(.51,1.28)
            granite(center.x,center.y,.36,size,size,p.z*rng.uniform(.51,.81))
# Expose staggered rock shelves below the guardrail, outside the walking strip.
for j in range(4,len(route)):
    a,b=V(route[j-1]),V(route[j])
    normal=V((a.y-b.y,b.x-a.x,0)).normalized()
    for side in (1,-1):
        if side<0 and j<6:continue
        count=max(3,round((b-a).length/1.74))
        for band in range(2):
            for k in range(count):
                p=a.lerp(b,(k+rng.random())/count)
                center=p+normal*side*(4.22+band*2.58+rng.uniform(-.24,.24))
                r=rng.uniform(1.02,1.39)+band*.46
                granite(center.x,center.y,-.28,r,r*1.07,p.z*rng.uniform(.78,.91)-band*2.54)
finish(2,'Hwayangdong 2 gil bend')

# Riverside lodging. Local -Y faces the road. The courtyard is level with the approach.
def lodge(x,w,d,h,roof):
    box(x,0,h/2,w,d,h,(160,149,124))
    box(x,0,.18,w+.09,d+.09,.36,(99,94,83))
    for s in (-1,1):
        for i in range(3):
            cx=x+(i-1)*w*.301
            y=s*(d/2+.042)
            box(cx,y,1.51,2.16,.093,1.43,dark)
            for j in (-1,1):
                box(cx+j*.495,y+s*.059,1.5,.944,.034,1.26,(59,80,86))
                box(cx+j*.495,y+s*.09,1.94,.95,.028,.055,ivory)
            box(cx,y,.791,2.23,.27,.094,ivory)
        box(x+s*w/2,0,1.19,.11,1.19,2.38,dark)
        box(x+s*(w/2+.07),0,1.67,.039,.98,1.19,(67,87,93))
        for j in (-1,1):
            box(x+s*w/2,j*d*.5,1.45,.158,.158,2.9,wood)
        a=x-s*(w*.5+.56)
        b=x+s*(w*.5+.56)
        e=-s*(d*.5+.62)
        face(((a,e,h),(b,e,h),(b,0,h+1.63),(a,0,h+1.63)),roof)
        face(((b,e,h),(a,e,h),(a,0,h+1.63),(b,0,h+1.63)),dark)
        for k in range(42):
            t=a+(b-a)*k/41
            beam((t,e,h),(t,0,h+1.63),.043,roof,6)
        face(((b,e,h),(b,-e,h),(b,0,h+1.63)),ivory)
        box(x,e,h-.08,w+1.15,.18,.18,dark)
        beam((b,e,h),(b,0,h+1.63),.105,roof)
    beam((x-w*.5-.6,0,h+1.63),(x+w*.5+.6,0,h+1.63),.126,roof)
    box(x,-d*.5-1,.07,w+.36,2,.18,wood)
    for i in range(5):
        box(x+(i-2)*w*.23,-d*.5-1.83,1.4,.119,2.0*.06,2.68,wood)
    box(x,-d*.5-1,2.69,w+.37,2.3,.116,roof)


box(0,0,-3.54,28.6,14.6,7.08,(99,94,78))
box(0,0,-.067,28.8,14.76,.14,(134,122,101))
lodge(-7,10.3,7.1,2.92,(36,98,73))
lodge(6.6,10.8,7.8,3.04,(160,69,28))
for i in range(3):
    wall(-14.29,14.29,-7.34,-2.88+i*.96,3)
# Connect the yard to the inside of the bend.
# Sloped forecourt meets the existing higher approach.
for x in (1.6,8.4):
    edge=[(x,-7.26,-.28),(x,-13.66,-.28),(x,-13.66,.21),(x,-7.26,.002)]
    if x==1.6:
        first=edge
        face(edge,(99,94,78))
    else:
        face(edge[::-1],(99,94,78))
        connect(edge,first,(139,133,116))
box(5,-10.26,-2.72,6.7,6.15,5,(90,85,66))
finish(3,'Neungundae courtyard and two wings')

# Raised stone supports on either side of the Amseojae steps.
wall(-5.16,-1.02,-2.94,-1.27,3)
wall(1.02,2.91,-2.94,-1.27,3)
for i in range(7):
    for j in range(3):
        masonry(-4.85,-2.43+i*.678,-1.17+j*.32,.49,.69,.32)
finish(4,'Amseojae dry laid plinth')
# Prominent bank outcrop above the existing channel and surrounding talus.
for x,y,w,d,h in [(0,0,4.3,4.7,10.8),(1,4,3.7,3.4,7.2),(-1,-4,3.9,3.7,6.1),
                  (-3,.5,3.6,3.5,5.9),(3.5,-1,2,3.9,4.8)]:
    granite(x,y,-.3,w,d,h)
for i in range(65):
    a=rng.uniform(0,tau)
    r=rng.uniform(4.6,8)
    size=rng.uniform(.29,1.39)
    granite(cos(a)*r,sin(a)*r,-.18,size,size*.88,1.19+size)
finish(5,'Neungundae granite ledge')
out=repo/'unity/Assets/Valley/Resources/HwayangSites.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
