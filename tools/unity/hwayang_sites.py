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
        if c>.83:
            a*=.94
            b-=.105*(c-.83)
            c+=.065*b*min(1,(c-.83)*15)+.055*(c-.83)
        return (x+a*scale,1.985+b*scale,.79+c*scale)
    def orb(a,b,c,w,d,h,col,n=10):
        oval(*pos(a,b,c),w*scale,d*scale,h*scale,col,n)
    def line(coords,r,col):
        stroke([pos(*p) for p in coords],r*scale,col)
    def lathe(profile,col):
        turned(*pos(0,0,0),[(a*scale,b*scale,c*scale) for a,b,c in profile],col,48)
    lathe([(0,.46,.299),(.03,.46,.299),(.064,.39,.246),(.143,.382,.246),
           (.179,.409,.272),(.211,.411,.266),(.226,.37,.23)],bronze)
    lathe([(.2,.32,.2),(.35,.274,.19),(.53,.225,.165),(.72,.278,.155),
           (.78,.235,.136),(.802,.156,.124),(.813,.11,.108),(.9,.1,.09)],honey)
    orb(0,-.025,.347,.43,.23,.122,gold,18)
    for s in (-1,1):
        orb(s*.212,-.145,.322,.217,.123,.093,honey)
        orb(s*.099,-.218,.38,.135,.071,.046,gold)
        orb(s*.252,0,.592,.095,.143,.193,honey,20)
        orb(s*.254,-.123,.485,.092,.145,.087,honey,18)
        for j in range(3):
            u=.253+j*.026
            line([(s*u,-.088,.746),(s*(u-.04),-.162,.56),(s*(u-.12),-.184,.412)],.012,gold)
        orb(s*.16,-.008,.963,.024,.035,.091,gold,16)
        for j in range(12):
            t=j/11
            orb(s*(.161+.019*sin(t*pi)),-.037,.893+.14*t,.008,.009,.012,honey)
        orb(s*.163,-.025,.879,.017,.021,.033,gold,16)
    for j in range(3):
        h=.8+j*.019
        lathe([(h,.122,.115),(h+.006,.124,.117),(h+.014,.119,.111)],gold)
    # Draped shoulder mantles with narrowing, uneven folds.
    for side in (-1,1):
        last=None
        for k in range(29):
            t=k/28
            row=[]
            for j in range(26):
                f=j/25
                q=.129+.184*f+.023*sin(t*pi)-.044*t
                pleat=.017*sin(27*f+3*t+side*.5+1.8*sin(t*4+side))+.006*cos(51*f-4*t)
                row.append(pos(side*q,-.134-.037*sin(t*pi)-.07*t+pleat,
                            .807-.075*f*f-.369*t+.02*sin(5*f)*t))
            if last:
                for j in range(25):
                    face([last[j],row[j],row[j+1],last[j+1]][::side],honey if j%6==1 else gold)
            last=row
    # Layered kasaya. The cowl overlaps the chest and gathers above the lap.
    for side in (-1,1):
        for j in range(5):
            curve=[]
            for k in range(21):
                t=k/20
                u=.13+.024*j+.027*sin(pi*t)-(.045+.013*j)*t
                curve.append((side*u,-.135-.067*sin(t*pi)+.018*(u/.24)**2,
                              .804-.351*t-.034*sin(t*pi+j*.15)))
            line(curve,.009 if j%2 else .015,gold if j%2 else honey)
    def lapel(i,j):
        t=i/36
        f=j/24
        return pos((t-.5)*.31,-.153-(.039+.027*f)*sin(t*pi)-.008*cos(28*f+t*4)-.003*sin(47*f+6*t),
                .634-.135*f-(.028+.059*f)*sin(pi*t)+(.011+.038*f)*(t-.5))
    for i in range(36):
        for j in range(24):
            face([lapel(i,j),lapel(i,j+1),lapel(i+1,j+1),lapel(i+1,j)][::-1],gold if j%8 else honey)
    for side in (-1,1):
        for j in range(4):
            line([(side*(.047+.332*k/16),-.277+.089*(k/16)**3,
                   .284+j*.019+.032*sin(k*pi/16)-.016*k/16) for k in range(17)],.006,honey if j%2 else gold)
    # Knotted sash and hanging ends beneath the robe opening.
    for i in range(2):
        side=2*i-1
        line([(0,-.23,.524),(side*.052,-.227,.538),(side*.066,-.22,.52),(0,-.23,.516)],.008,honey)
        line([(0,-.225,.514),(side*.026,-.221,.482),(side*.035,-.243,.43)],.011,gold)
    orb(0,-.232,.521,.019,.014,.018,gold,12)
    # Robe hem hanging over the crossed shins.
    def drape(i,j):
        u=i/54*2-1
        t=j/24
        fold=.011*cos(22*u+4*t)+.006*cos(43*u+t)
        return pos(.206*u*(.6+.4*t),-.268-.035*sin(pi*t)+fold-.014*t,
                   .426-.182*t+.046*u*u+.014*sin(12*u+t)*t)
    for i in range(54):
        for j in range(24):
            face([drape(i,j),drape(i,j+1),drape(i+1,j+1),drape(i+1,j)],honey if j>21 else gold)
    # Sculpted cheek and brow planes.
    profile=[(.831,.042,.063),(.852,.091,.117),(.885,.126,.14),(.917,.137,.146),
             (.949,.145,.15),(.983,.146,.149),(1.016,.147,.15),(1.064,.146,.147),(1.113,.133,.138)]
    from math import exp
    def skin(u,h):
        for (a,r,d),(b,s,e) in zip(profile,profile[1:]):
            if h<=b:
                t=(h-a)/(b-a)
                rx=r+(s-r)*t
                depth=d+(e-d)*t
                break
        def bump(x,z,w,l):
            return exp(-((abs(u)-x)/w)**2-((h-z)/l)**2)
        return -depth*sqrt(max(0,1-(u/rx)**2))-.012*bump(.074,.943,.042,.041)-.008*bump(0,.867,.044,.02)+.009*bump(.061,.983,.036,.021)-.004*bump(.055,1.011,.052,.022)-.038*bump(0,.955,.021,.048)-.014*bump(0,.941,.029,.012)-.013*bump(0,.902,.046,.016)-.005*bump(.014,.918,.008,.013)
    prev=None
    for (a,r,d),(b,s,e) in zip(profile,profile[1:]):
        for j in range(9):
            h=a+(b-a)*j/9
            edge=[]
            for k in range(88):
                t=tau*k/88
                u=cos(t)*(r+(s-r)*j/9)
                edge.append(pos(u,skin(u,h) if k>=44 else sin(t)*(d+(e-d)*j/9),h))
            if prev:connect(prev,edge,gold)
            prev=edge
    for side in (-1,1):
        # Upper lid rises from the inner corner, with a recessed lower rim.
        for layer in range(3):
            prev=None
            for j in range(29):
                t=j/28
                u=side*(.019+.085*t)
                h=.967+.004*t-.005*sin(pi*t)
                width=.08+.92*sin(pi*t)**.62
                row=[]
                for l in range(5):
                    f=l/4
                    v=h+(.012*f*width if layer==0 else (.012+.009*f)*width if layer==1 else .039+.011*sin(pi*t)-.009*t+.003*f*width)
                    offset=.0015+.001*width+(.005*sin(f*pi)*width if layer==1 else 0)
                    row.append(pos(u,skin(u,v)-offset,v))
                if prev:
                    for l in range(4):
                        face([prev[l],row[l],row[l+1],prev[l+1]][::side],
                             (((39,27,18) if l==3 or abs(t-.43)<.105 else (203,178,145)),gold,(72,44,24))[layer])
                prev=row
        orb(side*.017,-.174,.941,.011,.012,.007,honey)
        orb(side*.016,-.184,.938,.004,.002,.0018,bronze)
        orb(side*.147,-.017,.949,.02,.021,.061,honey)
    for upper in (-1,1):
        prev=None
        for i in range(33):
            u=(i-16)/16
            xlip=.041*u
            h=.9-.001*u*u-.0015*cos(u*8)
            row=[]
            for j in range(7):
                f=j/6
                v=h+upper*(1-.97*u*u)*f*(.008 if upper<0 else .006)
                row.append(pos(xlip,skin(xlip,v)-.002-.005*(1-u*u)*sin(f*pi),v))
            if prev:
                for j in range(6):
                    face([prev[j],row[j],row[j+1],prev[j+1]][::upper],(86,38,21) if j==0 else (138,58,40))
            prev=row
    orb(0,-.155,1.022,.009,.007,.009,(238,221,193),14)
    for z in (.046,.158,.207):
        line([(.429*cos(t*pi/38),-.301*sin(t*pi/38),z) for t in range(39)],.006,bronze)
    for side in (-1,1):
        for j in range(4):
            line([(side*(.094+.022*j),-.057,.815),(side*(.208+.019*j),-.115,.762),
                  (side*(.24+.021*j),-.129,.67)],.009,gold)
    hair=black if central else honey
    lathe([(1.067,.169,.156),(1.135,.158,.153),(1.192,.104,.1),(1.224,.057,.057)],hair)
    for j in range(0 if central else 3):
        for i in range(19):
            a=tau*(i+j*.5)/19
            r=.164-.016*j
            orb(r*cos(a),r*sin(a),1.092+j*.034,.021,.021,.025 if central else .05,hair,6)
    orb(0,0,1.219,.062,.058,.038,hair)
    orb(0,0,1.264,.022,.022,.025,gold)
    if not central:
        # Pierced, tiered gilt crown with an inset stone on each crest.
        for j in range(11):
            a=pi*(j+.5)/11
            u,v=.171*cos(a),-.164*sin(a)
            top=1.195+.051*cos(4*a)+.045*sin(a)
            line([(u-.035,v,1.115),(u,v-.019,top),(u+.035,v,1.115)],.009,gold)
            orb(u,v-.016,top,.014,.012,.018,gold,7)
            orb(u,v-.022,1.151,.011,.012,.015,coral if j%2 else jade,7)
        for side in (-1,1):
            for j in range(9):
                orb(side*(.172+.023*sin(j*.43)),-.083,1.114-.031*j,.012,.011,.016,gold,7)
        for row in range(2):
            for j in range(33):
                t=j*pi/32
                orb(.226*cos(t),-.156-.055*sin(t),.738-(.151+.049*row)*sin(t),
                    .011,.012,.012,gold if j%4 else jade,7)
        for side in (-1,1):
            for k in range(3):
                line([(side*(.14+.016*k),-.128,.841),(side*(.23+.019*k),-.15,.738),
                      (side*(.257+.022*k),-.185,.574),(side*(.19+.018*k),-.261,.437)],.012,honey if k==1 else gold)
            orb(side*.187,-.117,.884,.022,.013,.043,jade)
        for j in range(10):
            t=j*tau/10
            orb(.046*cos(t),-.224,.556+.046*sin(t),.016,.013,.019,gold,7)
        orb(0,-.225,.556,.031,.017,.033,coral)
    if central:
        for row in range(5):
            count=32-row*3
            for j in range(count):
                a=tau*(j+.5*(row%2))/count
                rr=.153-.006*row-.0028*row*row
                orb(rr*cos(a),rr*sin(a),1.063+row*.030,.016,.016,.016,(37,36,45),9)
    # Three overlapping tiers of pointed lotus petals above the lacquered plinth.
    for row in range(2):
        for j in range(17):
            a=pi*(j+.5*(row%2))/17
            def petal(t,span):
                angle=a+span*.089*sin(pi*t)**.61
                height=.044+.066*row+.113*t
                bulge=.021*sin(pi*t)+.004*(1-abs(span))
                return pos((.423+bulge)*cos(angle),-(.302+bulge)*sin(angle),height)
            for k in range(5):
                for side in (-1,1):
                    tri=[petal(k/5,0),petal((k+1)/5,0)]
                    if k<4:tri.append(petal((k+1)/5,side))
                    if k>0:tri.append(petal(k/5,side))
                    face(tri[::side],gold if side==1 else honey)
    # Continuous tapered forearm and finger sections with domed tips.
    def digit(start,bend,end,r):
        prior=None
        a,b,c=map(V,(start,bend,end))
        for j in range(11):
            t=j/10
            point=a*(1-t)**2+b*(2*t*(1-t))+c*t*t
            axis=((b-a)*(1-t)+(c-b)*t).normalized()
            if j==0:side=axis.orthogonal().normalized()
            cross=axis.cross(side).normalized()
            side=cross.cross(axis).normalized()
            radius=r*(1-.23*t)*sqrt(max(.01,1-max(0,(t-.84)/.16)**2))
            ring=[pos(*(point+radius*(cos(q*tau/12)*side+sin(q*tau/12)*cross))) for q in range(12)]
            if prior:connect(prior,ring,gold)
            prior=ring
    digit((-.268,-.164,.472),(-.24,-.267,.533),(-.22,-.256,.701),.052)
    orb(-.22,-.255,.68,.055,.032,.061,gold,24)
    for j in range(4):
        u=-.255+.022*j
        h=(.785,.808,.82,.806)[j]
        digit((u,-.252,.69),(u-.008,-.247,.755),(u-.006,-.259,h),.012)
    digit((-.189,-.266,.665),(-.151,-.262,.699),(-.16,-.256,.742),.015)
    digit((.276,-.146,.515),(.282,-.194,.471),(.309,-.216,.431),.048)
    orb(.317,-.218,.444,.058,.048,.032,gold,20)
    for j in range(4):
        u=.29+.022*j
        digit((u,-.218,.453),(u+.023,-.264,.443),(u+.032,-.261,.372+.008*j),.012)
    digit((.287,-.213,.446),(.261,-.262,.443),(.266,-.27,.405),.015)


begin(98)
ribs=[]
for x in (-.94,0,.94):
    icon(x,1 if x==0 else .78,x==0)
for x in (-.53,.53):
    turned(x,1.59,.77,[(0,.082,.082),(.044,.08,.08),(.07,.024,.024),
                       (.21,.036,.036),(.235,.078,.078)],gold)
    beam((x,1.59,1.005),(x,1.59,1.271),.032,ivory)
    turned(x,1.59,1.269,[(0,.007,.006),(.016,.012,.009),(.053,.002,.002)],(254,183,65))
    for h in (.81,.834,.976,.997):
        turned(x,1.59,h,[(0,.071,.071),(.009,.076,.076),(.018,.065,.065)],honey,24)
for x in (-.94,0,.94):
    h=1.81 if not x else 1.565
    r=.326 if not x else .254
    for i in range(28):
        def rim(j):
            return (x+r*cos(j*tau/28),2.35,h+r*sin(j*tau/28))
        beam(rim(i),rim(i+1),.016,gold)
    beam((x,2.36,h),(x,2.405,h),r,pine,48)
    for j in range(48):
        t=j*tau/48
        beam((x+.80*r*cos(t),2.35,h+.80*r*sin(t)),
             (x+.95*r*cos(t),2.35,h+.95*r*sin(t)),.004,honey,5)
        oval(x+.936*r*cos(t),2.346,h+.936*r*sin(t),.009,.006,.009,gold,6)
# Hanging lotus lamps beyond the two outer statues.
for s in (-1,1):
    x=s*1.517
    beam((x,1.412,2.136),(x,1.412,2.76),.012,bronze)
    for j in range(10):
        a=tau*j/10
        oval(x+.129*cos(a),1.412+.129*sin(a),2.067,.067,.067,.114,(173,64,54),8)
    beam((x,1.412,1.978),(x,1.412,2.153),.087,gold,12)
    beam((x,1.412,1.853),(x,1.412,1.978),.017,honey)
# Rear three bays and side two bays around the existing 9.4 x 5.8 m hall.
for s in (-1,1):
    for y in (-2.91,0,2.91):
        beam((s*4.72,y,.01),(s*4.72,y,2.55),.152,coral,14)
        box(s*4.72,y,.093,.367,.364,.199,ivory)
        for i,c in enumerate((pine,coral,jade)):
            box(s*(4.82+.112*i),y,2.25+i*.132,.49,.375+.165*i,.132,c)
    for z,c in ((.252,wood),(.59,coral),(2.211,pine),(2.31,ivory),(2.39,coral),(2.48,jade)):
        box(s*4.814,0,z,.102,5.88,.107 if c!=ivory else .039,c)
    for k in range(25):
        y=(k-12)*.236
        beam((s*4.82,y,2.64),(s*5.47,y,2.53),.073,pine,10)
        beam((s*5.47,y,2.53),(s*5.49,y,2.53),.059,ivory,10)
    for x in (s*1.55,s*4.65):
        beam((x,3.024,.01),(x,3.024,2.55),.138,coral,14)
        for i,c in enumerate((jade,pine,coral)):
            box(x,3.06+.131*i,2.23+i*.14,.42+i*.19,.45,.139,c)
    # Frame the pair of rear openings without covering the centre panel.
    x=2.63*s
    for k in (-1,1):
        box(x+k*.699,3.031,1.53,.084,.097,1.448,coral)
        box(x,3.031,1.53+k*.694,1.483,.091,.08,wood)
    for k in range(-5,6):
        box(x+k*.116,3.061,1.53,.024,.04,1.324,pine)
    for j in (-.49,-.38,0,.38,.49):
        box(x,3.075,1.53+j,1.327,.03,.027,pine)
for z,c in ((.252,wood),(.59,coral),(2.23,pine),(2.328,ivory),(2.416,coral)):
    box(0,3.013,z,9.49,.098,.087,c)
for k in range(-21,22):
    x=k*.215
    beam((x,2.96,2.71),(x,3.71,2.585),.073,jade,10)
    beam((x,3.71,2.585),(x,3.731,2.585),.055,ivory,10)
finish(0,'Chaeun altar triad',.92)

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
# Open central bay, solid side bays and rear wall.
for s in (-1,1):
    box(s*2.855,0,1.19,.14,3.68,2.38,coral)
    box(s*1.92,-1.775,1.19,2.01,.13,2.38,coral)
    box(s*.881,-1.8,1.02,.113,.15,2.04,wood)
    # folded leaves along the reveals
    box(s*.874,-1.401,1.01,.078,.748,1.87,jade)
    for k in range(7):
        box(s*.826,-1.69+.094*k,1.19,.024,.032,1.25,ivory)
box(0,1.77,1.19,5.85,.14,2.38,coral)
box(0,-1.78,2.16,2.04,.14,.44,wood)
box(0,0,2.36,5.85,3.68,.11,wood)
for i in range(21):
    box((i-10)*.268,0,.032,.265,3.68,.064,(116+i%3*5,77,48))
for i in range(7):
    box((i-3)*.81,0,2.24,.107,3.54,.14,pine)
box(0,1.19,.353,4.96,.79,.6,coral)
box(0,1.19,.674,5.03,.89,.083,wood)
for i in range(9):
    x=(i-4)*.522
    box(x,.781,.374,.469,.032,.368,pine)
    for j in range(12):
        t=tau*j/12
        for side in (-1,1):
            def petal(radius,phi):
                return (x+radius*cos(phi),.743,.374+radius*sin(phi)*.88)
            stroke([petal(.03,t),petal(.09,t+side*.19),petal(.141,t)],.008,honey)
    oval(x,.735,.374,.041,.019,.041,gold,12)
    for side in (-1,1):
        box(x+side*.213,.757,.374,.01,.012,.34,honey)
        box(x,.757,.374+side*.166,.43,.012,.011,honey)
# Stylised landscape panels with gold borders, three different motifs.
for i in (-1,0,1):
    x=i*1.61
    box(x,1.64,1.49,1.49,.073,1.45,honey)
    # Painted silk is separate from the gilded rails and collision backing.
    for side in (-1,1):
        box(x+side*.719,1.562,1.49,.026,.065,1.424,bronze)
        beam((x-.784,1.557,1.49+side*.703),(x+.784,1.557,1.49+side*.703),.024,dark,12)
        for end in (-1,1):
            beam((x+.742*end,1.557,1.49+side*.703),(x+.78*end,1.557,1.49+side*.703),.026,gold,12)
        for k in range(14):
            oval(x+side*.719,1.528,.849+.097*k,.007,.005,.012,honey,6)
    turned(x,.951,.715,[(0,.09,.09),(.047,.066,.066),(.137,.134,.134)],gold)
    for s in (-1,1):
        u=x+s*.51
        beam((u,.98,.715),(u,.98,.818),.057,bronze)
        beam((u,.98,.818),(u,.98,1.069),.029,ivory)
        oval(u,.98,1.104,.024,.024,.049,(255,184,55),8)
for x in (-1.57,0,1.57):
    box(x,-.021,.091,.84,.63,.052,(120,55,49))

for x in (-2.88,-.96,.96,2.88):
    beam((x,-1.91,.07),(x,-1.91,2.32),.116,coral,16)
    box(x,-1.91,.106,.3,.32,.21,ivory)
    for j in range(4):
        box(x,-2.03-j*.062,2.015+j*.112,.32+.16*j,.42+.13*j,.108,(jade,pine,coral,pine)[j])
for x in (-1.92,1.92):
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
            ribs.append((p,t))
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
    shoulder=2.68 if 2<=i<=4 else 2.12
    row=[(x-dy*r/length,y+dx*r/length,h) for r,h in
         ((-8.8,-.1),(-shoulder,z-.14),(-1.86,z),(1.86,z),(shoulder,z-.14),(8.8,-.1))]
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
def guest_tv(x,back,silver):
    # Front is -Y. The back shell narrows around the neck of the tube.
    frame=(151,153,149) if silver else (56,55,52)
    timber=(109,74,46) if silver else (88,49,29)
    y=back-.75
    def part(dx,dy,z,w,d,h,c):
        box(x+dx,y+dy,z,w,d,h,c)
    for z in (.269,.61):
        part(0,.299,z,1.06,.584,.044,timber)
        part(0,.001,z,1.062,.014,.018,honey)
    for sign in (-1,1):
        for pos in (.095,.49):
            turned(x+sign*.431,y+pos,.193,[(0,.032,.032),(.054,.04,.04)],black)
        part(sign*.504,.293,.44,.04,.545,.30,timber)
        part(sign*.325,.30,.44,.027,.51,.30,timber)
        part(sign*.416,.035,.44,.144,.035,.26,wood)
        part(sign*.386,.009,.445,.018,.024,.067,bronze)
    part(0,.55,.44,.985,.019,.30,dark)
    part(0,.256,.422,.65,.49,.026,timber)
    # VHS deck, tape slot, LED and eject key
    part(0,.192,.48,.446,.312,.088,black)
    part(-.057,.032,.491,.198,.012,.028,tile)
    part(.103,.031,.474,.086,.014,.02,(16,39,40))
    for i in range(5):
        part(.077+i*.013,.022,.475,.006,.004,.009,(91,160,130))
    part(.19,.032,.487,.027,.015,.015,frame)
    for i in range(8):
        part(-.24+i*.034,.17,.354,.031,.204,.12,(tile,black,coral,ivory)[i%4])
        part(-.24+i*.034,.065,.357,.022,.006,.085,(178,160,133))
    part(0,.244,.649,.62,.454,.034,black)
    def rim27(w,h,dy,r,z):
        points=[]
        for i in range(4):
            a=i*pi/2
            for j in range(5):
                angle=a+j*pi/8
                points.append((x+(w-r)*(1 if i in (0,3) else -1)+r*cos(angle),y+dy,
                               z+(h-r)*(1 if i<2 else -1)+r*sin(angle)))
        return points
    prev=None
    for w,h,dy,r,z,col in [
        (.161,.121,.521,.032,.898,black),(.18,.142,.481,.034,.898,tile),
        (.336,.222,.208,.032,.888,tile),(.338,.222,.166,.032,.888,black),
        (.338,.222,.042,.032,.888,frame),(.324,.21,.025,.03,.888,frame),
        (.259,.193,.024,.029,.906,frame),(.251,.184,.037,.028,.906,black),
        (.246,.179,.046,.03,.906,tile)]:
        ring=rim27(w,h,dy,r,z)
        if prev:connect(prev,ring,col)
        else:face(ring[::-1],col)
        prev=ring
    for f in (.9,.8,.68,.53,.36,.18):
        ring=rim27(.246*f,.179*f,.018+.028*f*f,.03*f,.906)
        connect(prev,ring,(38,53,59))
        prev=ring
    face(prev,(38,53,59))
    for sign in (-1,1):
        part(sign*.291,.021,.9,.044,.007,.31,tile)
        for k in range(29):
            part(sign*.291,.016,.76+k*.01,.043,.004,.005,frame)
        for k in range(8):
            part(sign*.338,.063+.012*k,.954,.004,.006,.132,black)
    for i in range(6):
        part(-.05+i*.021,.019,.693,.015,.009,.008,black)
    for i,col in enumerate([(173,139,45),ivory,coral]):
        oval(x-.215+i*.019,y+.019,.693,.007,.004,.007,col,8)
    oval(x+.209,y+.02,.693,.014,.006,.012,tile)
    part(.18,.019,.693,.005,.005,.005,(221,39,23))
    stroke([(x+.13,y+.5,.86),(x+.3,y+.57,.56),(x+.49,y+.603,.265),
            (x+.64,y+.607,.20),(x+.73,y+.606,.37)],.006,black)
    part(.73,.61,.395,.087,.034,.125,ivory)
    part(.73,.584,.372,.04,.036,.041,black)
    # Remote on low table
    box(x+1.951,-.849,.585,.054,.174,.02,black)
    for j in range(5):
        for k in range(3):
            box(x+1.935+k*.016,-.902+j*.025,.598,.01,.014,.006,coral if j==4 and k==0 else tile)


def lodge(x,w,d,h,roof):
    plaster=(175,161,133)
    panel=(109,76,52)
    white=(191,189,175)
    box(x,0,.088,w,d,.176,panel)
    box(x,0,h-.056,w,d,.112,plaster)
    for k in range(24):
        box(x,(k-11.5)*d/24,.184,w,d/24-.004,.018,(154+k%4*4,118+k%4*3,82))
    for side in (-1,1):
        box(x+side*(w/2-.074),0,h/2,.148,d,h,plaster)
        # Sliding front windows open toward the veranda.
        center=x+side*w*.301
        fy=-d/2+.063
        for left,right in ((.85,w*.301-1.08),(w*.301+1.08,w*.5)):
            box(x+side*(left+right)/2,fy,h/2,right-left,.126,h,plaster)
        box(center,fy,.399,2.16,.126,.798,plaster)
        box(center,fy,(h+2.22)/2,2.16,.126,h-2.22,plaster)
        for z in (.818,2.195):
            box(center,fy,z,2.24,.24,.083,panel)
        for offset in (-1.04,0,1.04):
            box(center+offset,fy,1.505,.074,.21,1.438,panel)
        box(center+side*.52,fy,1.505,.986,.077,1.297,(80,111,123))
        for k in range(6):
            box(center+side*(.832+k*.073),fy+.165+.026*(k%2),1.54,.087,.078,1.62,
                (156+k%2*14,132,93))
        box(center,fy+.143,2.37,2.51,.098,.08,panel)
        box(x+side*.837,-d/2+.05,1.24,.085,.21,2.48,wood)
        # Papered sleeping nook and inner trim
        if side>0:box(x+side*2.46,1.99,h/2,.15,2.83,h,plaster)
        if side>0:box(x+side*2.46,.575,1.28,.18,.15,2.56,panel)
    box(x,-d/2+.063,(h+2.48)/2,1.7,.126,h-2.48,panel)
    box(x,d/2-.068,h/2,w,.136,h,plaster)
    # Open kitchenette, steel sink, cooktop, refrigerator and upper cupboards.
    for k in range(5):
        cx=x-4.61+k*.726
        box(cx,d/2-.512,.614,.712,.714,.84,panel)
        box(cx,d/2-.88,.626,.679,.027,.757,white)
        box(cx,d/2-.906,.876,.234,.045,.037,dark)
        box(cx,d/2-.364,2.241,.709,.421,.68,white)
        box(cx,d/2-.591,2.023,.133,.034,.029,dark)
    box(x-3.16,d/2-.52,1.067,3.7,.78,.082,(125,125,116))
    box(x-3.6,d/2-.56,1.113,.754,.48,.018,(74,92,99))
    beam((x-3.6,d/2-.268,1.1),(x-3.6,d/2-.268,1.45),.029,white)
    beam((x-3.6,d/2-.268,1.45),(x-3.6,d/2-.51,1.45),.029,white)
    box(x-2.18,d/2-.55,1.112,.84,.53,.015,black)
    for side in (-1,1):
        beam((x-2.18+.209*side,d/2-.55,1.12),(x-2.18+.209*side,d/2-.55,1.133),.161,(62,63,64),16)
    box(x-4.584,.816,1.127,.854,.844,1.881,white)
    box(x-4.584,.383,1.48,.86,.034,.042,black)
    box(x-4.89,.352,1.272,.046,.071,.845,dark)
    # Backsplash with staggered grout, drainboard, counter appliances and drawer pulls.
    for row in range(4):
        for i in range(13):
            box(x-4.87+i*.284,d/2-.156,1.216+row*.193,.279,.033,.187,
                (162+3*((row+i)%3),166,153))
    for i in range(7):
        box(x-3.14+i*.047,d/2-.56,1.119,.023,.443,.018,white)
    turned(x-4.385,d/2-.51,1.11,[(0,.106,.106),(.032,.131,.131),(.219,.112,.112),(.26,.081,.081)],white)
    beam((x-4.39,d/2-.51,1.37),(x-4.39,d/2-.51,1.403),.085,dark)
    for k in range(3):
        beam((x-4.295,d/2-.51,1.15+.086*k),(x-4.197,d/2-.51,1.15+.086*k),.014,dark)
    beam((x-4.197,d/2-.51,1.15),(x-4.197,d/2-.51,1.322),.014,dark)
    for side in (-1,1):
        box(x+side*(w/2-.162),0,.251,.048,d-.28,.127,panel)
        box(x+side*(w/2-.17),0,h-.202,.068,d-.29,.133,panel)
        for k in range(5):
            box(x+2.27+(k-2)*.125,-.762+side*.836,.287,.014,.585,.008,ivory)
    # Floor seating, television, folded bedding, wall air conditioner
    box(x+2.27,-.762,.533,1.42,.873,.084,panel)
    for side in (-1,1):
        box(x+2.27+side*.594,-.762,.34,.078,.685,.298,panel)
        box(x+2.27,-.762+side*.836,.239,.654,.598,.089,jade if roof[0]<100 else coral)
        box(x+3.705+side*.553,1.955,.26,.946,1.894,.133,ivory)
        box(x+3.705+side*.553,2.57,.401,.64,.421,.15,white)
        box(x+3.705+side*.553,1.574,.37,.958,1.12,.107,(69,109,124))
    guest_tv(x+.32,d/2,roof[0]<100)
    box(x+.32,d/2-.369,h-.401,1.26,.331,.365,white)
    box(x+.32,d/2-.542,h-.501,1.13,.034,.072,dark)
    for u in (-3.38,0,3.38):
        box(x+u,0,h-.138,1.19,.592,.058,(239,228,186))
    for s in (-1,1):
        for i in range(3):
            if s<0:continue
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
        if i==2:continue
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
    # Blend below the road at the nose and both lateral seams.
    edge=[(x,-7.26,-.28),(x,-13.66,-.28),(x,-13.66,-.09),
          (x,-12.5,.018),(x,-11.55,.081),(x,-7.26,.002)]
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
# Edge boards and low open rails on the river-facing end of the maru.
for i in range(14):
    box(-4.91+i*.156,.12,-.009,.15,4.48,.026,(117+i%4*5,78,47))
for i in range(5):
    y=-1.98+i*.991
    box(-5.015,y,.252,.088,.088,.548,wood)
    box(-5.015,y,.547,.115,.115,.062,honey)
for z in (.155,.471):
    box(-5.015,0,z,.092,4.04,.076,wood)
# Column feet and pegged rail tenons on the open maru.
for x in (-5,-2.75,-.89,.89,2.75):
    for y in (-3,2.22):
        turned(x,y,.122,[(0,.176,.176),(.067,.167,.167),(.09,.129,.129)],(123,119,104),12)
for y in (-1.98,-.99,0,.99,1.98):
    beam((-5.092,y,.466),(-4.939,y,.466),.019,ink,10)
for i in range(16):
    y=-1.93+i*.257
    box(-5.014,y,.312,.046,.045,.293,wood)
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
# Keep narrow decorative ridges and foliage out of walkable collision meshes.
for p,t in ribs:
    beam(p,t,.041,(68,71,75),6)
finish(6,'Roof tile ribs')

# Groundcover rooted in sloping triangle faces, away from the traffic lane.
leaves=Random(508)
for j in range(3,len(rows)):
    for edge,outer in ((1,0),(4,5)):
        if j<=5 and edge==1:continue
        a,b,c,d=[V(p) for p in (rows[j-1][edge],rows[j][edge],rows[j][outer],rows[j-1][outer])]
        for k in range(int((b-a).length*5)):
            t=leaves.random()
            depth=leaves.uniform(.035,.62)
            p=(a.lerp(b,t).lerp(d.lerp(c,t),depth))
            h=leaves.uniform(.16,.68)
            for m in range(9):
                u=tau*m/9
                base=p-V((0,0,.12))
                tip=p+V((cos(u)*.54,sin(u)*.54,leaves.uniform(.4,1.13)))*h
                mid=p.lerp(tip,.59)+V((0,0,h*.25))
                side=V((-sin(u),cos(u),0))*h*.123
                color=leaves.choice(((54,79,36),(81,94,41),(48,73,39),(96,107,57)))
                blade=(base,mid-side,tip,mid+side)
                face(blade,color)
                face(blade[::-1],color)
# Vine clusters descend from the guardrail toe over the bank.
for j in range(5,len(rows)):
    for outer,edge in ((5,4),(0,1)):
        a,b,c,d=[V(p) for p in (rows[j-1][edge],rows[j][edge],rows[j][outer],rows[j-1][outer])]
        for i in range(int((b-a).length*.42)):
            t=leaves.random()
            size=leaves.uniform(.09,.185)
            for m in range(leaves.randint(6,18)):
                u=t+.014*sin(m*.65)
                p=a.lerp(b,u).lerp(d.lerp(c,u),m*.016)+V((0,0,.075))
                if m:beam(last,p,.016,(52,64,25),5)
                last=p
                for side in (-1,1):
                    dst=p+(b-a).normalized()*side*size+V((0,0,-size*.32))
                    oval(*dst,size,size*.86,size*.65,leaves.choice(((44,74,29),(57,88,38),(82,103,44))),5)
finish(7,'Bank foliage')
# Geumseong shared wash counter. Local -Y is the uphill rear of the inn.
steel, enamel, green = (138,149,150), (168,166,149), (53,100,89)
box(0,0,-.32,5.1,2.35,.66,(109,105,96))
for i in range(10):
    for j in range(4):
        box((i-4.5)*.5,(j-1.5)*.56,.018,.493,.553,.024,(142-3*(i%3),137,122))
for x in (-2.36,2.36):
    for y in (-.95,.95):
        box(x,y,1.17,.075,.075,2.34,green)
        beam((x,y,1.94),(x,y*.55,2.3),.035,green)
    box(x,0,2.32,.09,2.4,.1,green)
for y in (-1.16,0,1.16):
    box(0,y,2.38,5.3,.085,.12,green)
# Folded sheet metal with a slight pitch, drip edge and a downpipe.
for i in range(27):
    x=(i-13)*.2
    for j in range(2):
        a=x-.1+j*.1
        b=a+.1
        z=2.46+.044*j
        end=2.46+.044*(1-j)
        face([(a,-1.3,z),(b,-1.3,end),(b,1.3,end+.16),(a,1.3,z+.16)],(42,88+16*j,90))
box(0,0,2.434,5.37,2.56,.042,(93,115,111))
box(0,-1.29,2.41,5.44,.095,.13,steel)
beam((2.37,-1.29,.05),(2.37,-1.29,2.43),.047,steel)
box(0,.95,1.17,4.74,.075,2.29,(131,134,126))
for i in range(15):
    for j in range(4):
        box((i-7)*.193,.902,.96+j*.19,.188,.024,.186,enamel if j!=2 else (115,145,136))
# Refrigerator, separate doors and recessed seals.
box(-1.79,.48,.934,.81,.79,1.8,tile)
for z,h in ((.66,1.22),(1.56,.538)):
    box(-1.79,.067,z,.795,.093,h,enamel)
    box(-1.5,.004,z,.044,.05,h*.56,steel)
box(-1.95,.014,1.685,.26,.02,.045,green)
box(0,.536,.448,2.62,.711,.823,dark)
for i in range(6):
    x=(i-2.5)*.433
    box(x,.169,.455,.425,.06,.77,green)
    box(x,.123,.73,.165,.037,.024,steel)
box(0,.52,.87,2.72,.78,.052,steel)
for x in (-.59,.59):
    box(x,.498,.9,.87,.56,.02,(88,99,103))
    box(x,.498,.914,.76,.48,.016,(58,70,74))
    beam((x,.5,.923),(x,.5,.93),.055,steel,12)
    beam((x,.822,.89),(x,.822,1.21),.024,steel)
    beam((x,.822,1.21),(x,.525,1.21),.023,steel)
    beam((x,.525,1.21),(x,.525,1.14),.022,steel)
    for sign in (-1,1):
        beam((x+.09*sign,.817,.89),(x+.09*sign,.817,.963),.03,coral if sign<0 else (39,75,117))
box(1.847,.52,.45,.8,.7,.84,wood)
box(1.847,.52,.89,.86,.72,.055,steel)
box(1.847,.47,1.105,.66,.48,.37,enamel)
box(1.784,.222,1.105,.48,.024,.288,ink)
box(1.784,.205,1.105,.40,.023,.217,(52,61,62))
for z in (1.04,1.19):
    beam((2.102,.18,z),(2.102,.239,z),.043,tile,12)
box(0,.82,1.834,1.24,.18,.063,tile)
box(0,.82,1.79,1.1,.15,.045,(179,176,159))
finish(8,'Geumseong shared pantry')

# Mandongmyo upper stair gate. The three openings share the existing stair axis.
redwood=(124,44,31)
ash=(115,111,102)
for x in (-3.62,-1.13,1.13,3.62):
    for y in (-.51,.51):
        box(x,y,-.47,.46,.44,1.43 if abs(x)>3 else 1.27,ash)
        beam((x,y,.12),(x,y,2.65),.139,redwood,12)
        for z,w,h,c in ((2.19,.33,.09,pine),(2.34,.42,.16,jade),(2.49,.55,.10,coral)):
            box(x,y,z,w,w,h,c)
    box(x,0,2.59,.21,2.12,.18,pine)
    box(x,0,2.94,.18,.18,.64,redwood)
for y in (-.55,.55):
    box(0,y,2.27,7.64,.17,.18,redwood)
    box(0,y,2.47,7.75,.16,.17,pine)
    for i in range(-20,21):
        box(i*.182,y,2.465,.086,.18,.046,ivory if i%2 else jade)
for side in (-1,1):
    # Studded side doors with split leaves, exposed iron cross straps and ring pulls.
    for i in range(12):
        x=side*(1.27+(i+.5)*.184)
        box(x,0,1.135,.179,.12,2.09,(111+i%4*5,38,26))
        for z in (.38,1.11,1.86):
            beam((x,-.068,z),(x,-.102,z),.021,bronze)
    for j in (0,1):
        x=side*(1.82+1.104*j)
        for z in (.38,1.11,1.86):
            box(x,0,z,1.084,.148,.063,black)
        x=side*(2.25+j*.25)
        beam((x,-.08,1.14),(x,-.138,1.14),.068,bronze,12)
        stroke([(x+.066*cos(tau*k/12),-.149,1.078+.078*sin(tau*k/12)) for k in range(13)],.012,black)
    for i in range(9):
        x=side*(3.86+(i+.5)*.47)
        box(x,0,-.39,.47,.41,3.54,(156,141,116))
        box(x,0,-.72,.473,.48,2.74,ash)
        box(x,0,1.405,.475,.59,.11,dark)
        for j in range(3):
            u=x+(j-1)*.156
            beam((u,-.36,1.46),(u,0,1.622),.083,tile)
            beam((u,.36,1.46),(u,0,1.622),.083,tile)
    box(side*5.975,0,1.647,4.3,.16,.12,tile)

def roof_point(x,y):
    return (x,y,2.69+.82*(1-abs(y)/1.51)**1.55+.21*(abs(x)/4.32)**4)

for side in (-1,1):
    for i in range(48):
        x=-4.32+i*.18
        for j in range(5):
            y=side*j*.302
            yn=side*(j+1)*.302
            corners=[roof_point(x,y),roof_point(x+.18,y),roof_point(x+.18,yn),roof_point(x,yn)]
            face(corners if side>0 else corners[::-1],tile)
            face([(a,b,c-.075) for a,b,c in (corners[::-1] if side>0 else corners)],pine)
            beam(corners[0],corners[3],.048,(65,68,70),7)
        if i%2==0:
            beam((x,0,3.23),(x,1.47*side,roof_point(x,1.47)[2]-.12),.078,redwood)
            beam((x,side*1.46,roof_point(x,1.47)[2]-.12),(x,side*1.49,roof_point(x,1.47)[2]-.12),.079,ivory)
    for j in range(16):
        x=side*j*.27
        beam(roof_point(x,0),roof_point(x+side*.27,0),.136,tile)
finish(9,'Mandongmyo inner gate')

# Separate shops and covered dining area on the unparked side of each forecourt.
def shelter(accent):
    box(0,0,-.81,5.64,4.4,1.6,ash)
    for i in range(22):
        box(0,(i-10.5)*.199,.013,5.61,.194,.046,(115+i%3*4,80,48))
    for x in (-2.6,2.6):
        for y in (-1.99,1.99):
            box(x,y,1.29,.145,.145,2.59,dark)
            box(x,y,.135,.23,.23,.27,ash)
            beam((x,y,2),(x*.81,y,2.45),.073,wood)
        box(x,0,2.52,.15,4.47,.17,wood)
    for side in (-1,1):
        box(0,side*2.17,2.51,6.08,.14,.2,accent)
        for i in range(36):
            x=(i-18)*.17
            q=[(x,0,3.31),(x+.17,0,3.31),(x+.17,side*2.38,2.53),(x,side*2.38,2.53)]
            face(q if side>0 else q[::-1],accent)
            face([(a,b,c-.055) for a,b,c in (q[::-1] if side>0 else q)],wood)
            beam(q[0],q[3],.026,accent,6)
        box(0,side*2.38,2.47,6.14,.075,.16,enamel)
        for x in (-3.02,-1.5,0,1.5,3.02):
            beam((x,0,3.22),(x,side*2.39,2.43),.076,dark)
    beam((-3.1,0,3.31),(3.1,0,3.31),.083,accent)
    for x in (-1.35,1.35):
        beam((x,0,3.18),(x,0,2.56),.017,black)
        box(x,0,2.55,.75,.2,.058,enamel)

shelter((40,99,95))
box(0,1.99,1.23,5.21,.13,2.43,enamel)
for side in (-1,1):
    box(side*2.6,.52,1.23,.12,2.93,2.41,enamel)
    box(side*2.6,-1.44,.49,.11,1.04,.91,green)
    box(side*2.02,-.66,.48,1.08,.66,.91,green)
    box(side*2.02,-.66,.963,1.13,.7,.066,ivory)
for k in range(3):
    x=(k-1)*1.57
    box(x,1.84,1.15,1.51,.1,2.21,dark)
    for j in range(5):
        z=.33+j*.36
        box(x,1.58,z,1.53,.48,.049,ivory)
        for i in range(8):
            u=x+(i-3.5)*.173
            c=(coral,green,honey,ivory,(64,86,133))[(i//3+j+2*k)%5]
            if j%2:
                beam((u,1.48,z+.03),(u,1.48,z+.24),.063,c)
                beam((u,1.48,z+.24),(u,1.48,z+.27),.045,enamel)
            else:
                box(u,1.49,z+.145,.148,.19,.242,c)
                box(u,1.39,z+.16,.105,.015,.074,enamel)
for i in range(24):
    box((i-11.5)*.248,-2.4,2.33,.246,.078,.21,green if i%2 else enamel)
finish(10,'Muljon shop')

shelter((138,57,42))
for x in (-1.48,1.48):
    for y in (-.82,0,.82):
        top=.81 if y==0 else .465
        for j in (-1,1):
            box(x,y+j*.102,top,1.78,.198,.067,wood)
            box(x+j*.65,y,top/2,.11,.25,top,dark)
    for y in (-.32,.32):
        box(x,y,.81,1.78,.22,.067,wood)
    box(x,0,.853,.56,.47,.032,black)
    for i in range(13):
        box(x+(i-6)*.04,0,.877,.016,.48,.018,steel)
    for support in (-1,1):
        u=x+support*.65
        box(u,0,.244,.092,2.027,.086,dark)
        for side in (-1,1):
            beam((u,side*.17,.328),(u,side*.589,.761),.041,wood,8)
            for y,z in ((side*.82,.244),(side*.082,.727)):
                beam((u+.047*support,y,z),(u+.073*support,y,z),.019,steel,6)
        box(x+support*.296,0,.871,.026,.526,.027,steel)
        box(x,support*.25,.871,.612,.025,.027,steel)
for side in (-1,1):
    for j in range(4):
        box(2.6*side,0,.24+.216*j,.09,4,.125,wood)
finish(11,'Geumsadam barbecue shelter')

# Slide 17 gives regional construction details, not surveyed elevations.
def guest_front(w, shop):
    trim=(32,91,91) if shop else (135,58,38)
    plaster=(169,157,132) if shop else (159,137,102)
    jamb=(94,68,44) if shop else (69,45,34)
    half=w/2
    wing=half-3.96
    # Glass veranda, raised stone skirt and a shallow double fascia.
    for side in (-1,1):
        for i in range(17):
            dx=(half-1.27)/17
            x=side*(1.27+dx*(i+.5))
            box(x,-9.19,-.175,dx-.011,.135,.31,(105+i%4*6,98+i%4*6,82+i%4*6))
        for x in (1.29,half*.46,half*.76,half-.05):
            box(x*side,-9.194,1.17,.094,.10,2.34,jamb)
            box(x*side,-9.203,.092,.157,.135,.185,ash)
        # Downspout on the corner with offsets and retaining bands.
        x=side*(half-.21)
        stroke([(x,-9.58,2.35),(x,-9.58,2.17),(x,-9.35,1.99),(x,-9.35,.015),
                (x,-9.55,-.16)],.054,steel)
        for z in (.26,1.85):
            box(x,-9.305,z,.148,.205,.044,black)
        for y in (-6.96,6.96):
            box(side*(half+.035),y,4.12,.15,.29,8.21,plaster)
        for i in range(15):
            box(side*(half+.096),(i-7)*.92,.117,.15,.906,.69,(107+i%3*6,102+i%3*6,91))
    for z,d,c in ((2.25,.11,jamb),(2.38,.18,plaster),(2.502,.073,trim)):
        box(0,-9.48,z,w+.57,.255,d,c)
    for z in (5.46,8.163):
        box(0,-7.23,z,w+.4,.25,.15,plaster)
        box(0,-7.33,z-.105,w+.42,.137,.072,trim)
    # Respect the existing stair, bedroom and bathroom opening centres.
    windows=[(s*(half-1.98),2.13,.92,2.16) for s in (-1,1)]
    for left in (-wing,0):
        windows.extend([(left+.535,.68,1.482,2.142),(left+(wing-.91)/2,1.45,.946,2.06),
                        (left+wing-1.43,1.55,.946,2.06)])
    for base in (2.76,5.52):
        for x,width,lo,hi in windows:
            for side in (-1,1):
                box(x+side*(width/2+.076),-7.20,base+(lo+hi)/2,.099,.129,hi-lo+.17,plaster)
            box(x,-7.24,base+lo-.076,width+.289,.274,.088,plaster)
            box(x,-7.26,base+hi+.1,width+.34,.35,.108,trim)
            if width<1:continue
            if shop:
                for j in range(3):
                    box(x,-7.29-j*.109,base+hi+.109-j*.043,width+.37,.124,.065,trim)
                box(x,-7.58,base+hi-.033,width+.38,.045,.09,plaster)
            else:
                # Shallow window guards, with no walkable balcony behind them.
                for side in (-1,1):
                    box(x+side*width*.48,-7.324,base+lo,.054,.413,.077,jamb)
                for j in range(9):
                    box(x+width*(j-4)*.12,-7.51,base+lo+.174,.037,.041,.425,jamb)
                for z in (-.04,.39):
                    box(x,-7.51,base+lo+z,width+.05,.066,.06,jamb)
    for i in range(24):
        box((i-11.5)*w/24,-7.28,8.022,.077,.34,.117,jamb)
    # Framed sign and exterior lamps, leaving the existing lettering exposed.
    for side in (-1,1):
        box(side*2.55,-7.39,3.29,.31,.22,.121,black)
        box(side*2.55,-7.39,3.20,.258,.193,.071,enamel)
        box(side*2.55,-7.25,3.29,.079,.32,.07,steel)

guest_front(22.4,True)
finish(12,'Muljon street elevation')
guest_front(22,False)
finish(13,'Geumsadam street elevation')

# Equipment grouping at the side of the shop, facing the approach.
for side in (-1,1):
    x=side*.48
    c=(46,81,121) if side<0 else (149,144,124)
    box(x,0,.81,.928,.77,1.87,c)
    box(x,-.396,1.257,.81,.048,.843,black)
    for j in range(3):
        for k in range(6):
            u=x+(k-2.5)*.125
            z=1.01+j*.258
            beam((u,-.443,z-.065),(u,-.443,z+.071),.046,(coral,green,ivory,honey)[(k+j)%4])
            box(u,-.45,z-.104,.071,.04,.032,enamel)
    box(x,-.401,.374,.635,.06,.191,black)
    box(x,-.441,.418,.58,.03,.065,steel)
    box(x+.28,-.406,.668,.178,.065,.206,tile)
    box(x+.28,-.446,.695,.125,.038,.031,black)
    for j in range(5):
        box(x,-.395,.056+j*.026,.74,.035,.014,tile)
    # Recessed fascia, aluminium glazing beads, cash return and pickup flap.
    for edge in (-1,1):
        box(x+edge*.413,-.441,1.257,.024,.094,.891,steel)
        box(x,-.441,1.257+edge*.434,.835,.095,.024,steel)
        box(x+edge*.333,-.433,.373,.034,.068,.231,steel)
        box(x,-.433,.373+edge*.107,.661,.068,.022,steel)
    for j in range(3):
        z=1.01+j*.258
        box(x,-.448,z-.106,.789,.085,.056,tile)
        for k in range(6):
            u=x+(k-2.5)*.125
            for level in (-.061,.067):
                beam((u,-.443,z+level),(u,-.443,z+level+.005),.048,steel,12)
            box(u,-.488,z+.011,.054,.008,.043,enamel)
            box(u,-.497,z-.105,.082,.024,.03,ivory)
            beam((u+.027,-.51,z-.105),(u+.027,-.517,z-.105),.006,green,8)
    box(x+.279,-.463,.697,.101,.026,.01,ink)
    beam((x+.235,-.444,.629),(x+.235,-.476,.629),.036,steel,16)
    box(x+.235,-.48,.629,.006,.008,.048,ink)
    beam((x+.294,-.456,.642),(x+.335,-.486,.627),.009,coral)
    box(x-.263,-.426,.638,.161,.068,.118,steel)
    box(x-.263,-.464,.633,.132,.021,.074,ink)
    box(x-.263,-.488,.595,.139,.059,.016,steel)
    box(x,-.464,.428,.464,.035,.018,enamel)
box(0,0,-.182,2.12,1.06,.31,ash)
finish(14,'Muljon drinks')

# Gate plaques use outlines triangulated in Blender, read from right to left.
def tablet(text,y,z,w,h):
    import bpy
    font=bpy.data.fonts.load('C:/Windows/Fonts/batang.ttc')
    box(0,y,z,w,.105,h,dark)
    box(0,y-.058,z,w-.06,.025,h-.058,(32,36,31))
    for side in (-1,1):
        box(0,y-.08,z+side*(h/2-.032),w-.045,.036,.019,bronze)
    for i,char in enumerate(text):
        curve=bpy.data.curves.new('Character','FONT')
        curve.body=char
        curve.font=font
        curve.resolution_u=4
        obj=bpy.data.objects.new('Calligraphy',curve)
        bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.update()
        mesh=obj.to_mesh()
        mesh.calc_loop_triangles()
        points=[v.co.copy() for v in mesh.vertices]
        assert len(points)>12,char
        mid=[(min(p[k] for p in points)+max(p[k] for p in points))*.5 for k in (0,1)]
        size=h*.708/(max(p.y for p in points)-min(p.y for p in points))
        for tri in mesh.loop_triangles:
            if tri.normal.z<.5:continue
            pts=[((1-i)*w*.298+(points[v].x-mid[0])*size,y-.082,z+(points[v].y-mid[1])*size) for v in tri.vertices]
            if (V(pts[1])-V(pts[0])).cross(V(pts[2])-V(pts[0])).length>1e-9:face(pts,(178,165,123))
        obj.to_mesh_clear()
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.curves.remove(curve)

tablet('星拱門',-.945,2.421,1.77,.452)
for x in (-.62,.62):
    box(x,-.752,2.42,.08,.42,.292,dark)
finish(15,'Seonggongmun')
tablet('陽秋門',-2.16,2.385,2.98,.521)
for x in (-.82,.82):
    box(x,-1.881,2.43,.115,.56,.297,dark)
for side in (-1,1):
    for z in (.323,1.127,1.953):
        box(side*2.57,-1.652,z,2.071,.092,.078,black)
        for j in range(9):
            x=side*(1.624+j*.235)
            beam((x,-1.69,z),(x,-1.732,z),.029,bronze)
    for x in (1.47,3.67):
        box(side*x,-1.475,2.291,.36,.424,.147,pine)
        box(side*x,-1.475,2.434,.48,.52,.116,coral)
        box(side*x,-1.475,2.562,.59,.711,.137,jade)
for j in range(25):
    x=(j-12)*.318
    beam((x,-1.33,2.837),(x,-2.292,2.675),.078,redwood)
    beam((x,-2.293,2.676),(x,-2.317,2.673),.077,ivory)
finish(16,'Yangchumun')
# Roof crown from starex-refine24, closed underneath for cabin clearance.
def crown(i,j,below=0):
    u,y=i/8,-.685+2.865*j/12
    edge=1.866-.020*((.65-y)/1.85)**2
    peak=1.985-.035*((.65-y)/1.95)**2
    t=edge-1.12
    k=min(1,max(0,(y-1.65)/.59))
    return (u*(.902-.105*t-.18*t*t-.018*k*k*(3-2*k)),y,
            edge+(peak-edge)*(1-u*u)**.63-.046*below)

for i in range(-8,8):
    for j in range(12):
        cell=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)]
        face([crown(*p) for p in cell],black)
        face([crown(*p,1) for p in reversed(cell)],black)
        for a,b,border in zip(cell,cell[1:]+cell[:1],(j==0,i==7,j==11,i==-8)):
            if border:face([crown(*b),crown(*a),crown(*a,1),crown(*b,1)],black)
finish(17,'VanRoofContact')

alloy,light,seal=(120,126,129),(172,175,176),(16,18,21)
# Existing alloy already includes the openings, cap and fasteners. Roll the
# rim in section and align paired ridges with its five bolt radii (photo 40).
alloy,bright,seal=(123,128,131),(170,172,174),(12,15,17)
def rim(angle,radius,depth):
    return (depth,radius*sin(angle),radius*cos(angle))

profile=[(.210,.108),(.218,.118),(.222,.121),(.226,.12),(.231,.115)]
for i in range(72):
    a,b=tau*i/72,tau*(i+1)/72
    for j,(inner,outer) in enumerate(zip(profile,profile[1:])):
        face([rim(a,*inner),rim(b,*inner),rim(b,*outer),rim(a,*outer)],
             (alloy,bright,bright,alloy)[j])
for i in range(5):
    a=tau*i/5
    for side in (-1,1):
        stroke([rim(a+side*.228,.119,.117),rim(a+side*.178,.16,.113),
                rim(a+side*.142,.213,.105)],.0027,bright)
finish(18,'SVXRim')

# Section through the rounded intake lip. End sections return into the hood.
def inlet(u,v):
    y=-.528+.407*v
    z=-.184+.159*v-.048*v*v+.045*(1-v*v)
    return (.211+u*(.208-.045*v),y,z-.055*abs(u)**6-.016*u*u)

for i in range(32):
    a,b=i/16-1,(i+1)/16-1
    for j in range(10):
        v,w=j/10,(j+1)/10
        face([inlet(a,v),inlet(b,v),inlet(b,w),inlet(a,w)],alloy)
    left,right=inlet(a,0),inlet(b,0)
    face([left,(left[0],-.528,-.224),(right[0],-.528,-.224),right],seal)
stroke([inlet(i/16,0) for i in range(-16,17)],.005,bright)
stroke([(.211+.17*u,-.53,-.167-.009*u*u) for u in (i/12 for i in range(-12,13))],.003,alloy)
finish(19,'SVXIntake')

# Rear visor and high stop lamp travel with the liftgate (photos 4-6).
# The hinge is 1.894 m above ground and 2.143 m behind the origin.
def visor(u,j):
    y,z=[(-.087,.039),(.063,.055),(.164,.041),(.178,.031),
         (.17,.006),(.042,-.012),(-.087,-.035)][j]
    return (.683*u,y-.069*u*u,z-.082*u*u-.012*u**6)

for i in range(40):
    a,b=i/20-1,(i+1)/20-1
    for j in range(6):
        face([visor(a,j),visor(b,j),visor(b,j+1),visor(a,j+1)],alloy if j<4 else seal)
for u in (-1,1):
    face([visor(u,j) for j in range(7)][::int(-u)],alloy)
for j in range(28):
    x=(j-13.5)*.018
    box(x,.178-.147*x*x,.024-.18*x*x,.018,.012,.029,(136+6*(j%2),16,15))
finish(20,'SVXLiftgateVisor')
# PPT 21 and 22: painted leaves flank a working central door.
mint,deep,hanji=(78,155,124),(44,108,86),(175,173,157)
granite=(121,119,109)
for side in (-1,1):
    for bay in (2.26,4.52):
        for leaf in range(4):
            x=side*(bay+(leaf-1.5)*.468)
            box(x,-3.481,1.184,.463,.087,2.011,mint)
            for z in (.802,1.633):
                box(x,-3.53,z,.373,.025,.672,hanji)
                for i in range(-2,3):
                    box(x+.066*i,-3.552,z,.014,.022,.675,deep)
                for i in range(-3,4):
                    box(x,-3.555,z+.086*i,.378,.019,.014,mint)
            for z in (.382,1.216,2.04):
                box(x,-3.548,z,.451,.051,.056,deep)
            for z in (.299,2.115):
                box(x,-3.535,z,.341,.023,.079,jade)
            if leaf in (1,2):
                beam((x,-3.555,1.212),(x,-3.592,1.212),.031,bronze,12)
    for base in (1.13,3.39,5.53):
        x=side*base
        beam((x,-3.48,.076),(x,-3.48,2.458),.131,redwood,24)
        beam((x,-3.48,-.09),(x,-3.48,.122),.183,granite,16)
        for k,col in enumerate((coral,pine,jade,redwood)):
            box(x,-3.51-.071*k,2.253+.095*k,.277+.087*k,.411+.151*k,.097,col)
    for bay in (2.26,4.52):
        x=side*bay
        box(x,-3.45,.064,2.09,.256,.179,ivory)
        box(x,-3.55,2.303,1.99,.166,.18,pine)
        for k in range(-4,5):
            u=x+.206*k
            beam((u,-3.641,2.307),(u,-3.659,2.307),.069,coral,8)
            beam((u,-3.66,2.307),(u,-3.67,2.307),.036,gold,8)
    # Square stone standards with flared capitals on the upper landing.
    x=side*1.96
    rings=[(-.66,.259),(-.345,.256),(-.29,.204),(-.242,.166),
           (.341,.125),(.397,.167),(.443,.202),(.502,.246),(.559,.247)]
    def course(z,radius):
        return [(x+radius*a,-4.42+radius*b,z) for a,b in
                ((-.77,-1),(.77,-1),(1,-.77),(1,.77),(.77,1),(-.77,1),(-1,.77),(-1,-.77))]
    for k,(lo,hi) in enumerate(zip(rings,rings[1:])):
        bottom,top=course(*lo),course(*hi)
        for j in range(8):
            face([bottom[j-1],bottom[j],top[j],top[j-1]],(granite,ash,(99,98,93))[k%3])
    face(top,granite)
    face(course(*rings[0])[::-1],granite)
for i in range(-24,25):
    x=.236*i
    beam((x,-3.36,2.701),(x,-4.01,2.607),.077,pine,12)
    beam((x,-4.011,2.607),(x,-4.038,2.603),.075,ivory,12)
    beam((x,-4.039,2.603),(x,-4.045,2.602),.037,coral,8)
# Photo 58 reads right to left. Backing conceals the baked Korean sign.
box(0,-3.704,2.494,3.32,.089,.461,redwood)
for side in (-1,1):
    box(side*1.299,-3.764,2.492,.731,.06,.316,pine)
    for k in range(3):
        x=side*(1.051+.235*k)
        beam((x,-3.798,2.486),(x,-3.829,2.486),.093,jade,8)
        beam((x,-3.829,2.486),(x,-3.841,2.486),.041,gold,8)
tablet('萬東廟',-3.891,2.487,1.838,.471)
# Weathered course below the outer bays with paired ventilation openings.
for side in (-1,1):
    for bay in (2.26,4.52):
        for dx in (-.614,.614):
            x=side*(bay+dx)
            beam((x,-3.578,.06),(x,-3.603,.06),.044,black,12)
finish(21,'Mandongmyo painted frontage')

# White infill sits between timber posts. Leave existing windows and doors clear.
def hall_frame(width,depth):
    front=-depth/2
    for side in (-1,1):
        for y in (front-.085,-front+.085):
            x=side*(width/2-.074)
            box(x,y,1.244,.192,.21,2.526,dark)
            box(x,y,.022,.302,.316,.228,granite)
        for z in (.32,2.329):
            box(side*(width/2+.084),0,z,.126,depth+.25,.116,dark)
        for z in (.19,.379,2.31):
            box(side*(width/4+.501),front-.129,z,width/2-1,.11,.121,wood)
        for j in range(5):
            length=(width/2-1.04)/5
            box(side*(1.04+(j+.5)*length),front-.155,-.175,length-.012,.38,.336,
                (110+4*j,106+4*j,96+4*j))
    for j in range(-12,13):
        x=j*(width+.55)/25
        beam((x,front+.026,2.65),(x,front-.661,2.547),.062,dark,10)
        beam((x,front-.662,2.547),(x,front-.689,2.543),.06,ivory,10)
# Small extinguisher on the edge of the wooden floor.
def floor_canister(x,y):
    for z0,z1,radius,col in ((.012,.052,.086,black),(.052,.37,.081,coral),
                             (.37,.394,.074,coral),(.394,.411,.058,coral),
                             (.411,.43,.035,coral),(.43,.468,.017,bronze)):
        beam((x,y,z0),(x,y,z1),radius,col,16)
    box(x,y-.08,.223,.092,.009,.14,ivory)
    for j in range(4):
        box(x,y-.086,.205+.019*j,.069,.004,.006,ink)
    for z in (.46,.488):
        beam((x-.023,y,z),(x+.112,y,z-.023),.009,black)
    stroke([(x-.021,y,.448),(x-.097,y,.431),(x-.116,y,.369),(x-.107,y,.182)],.011,black)
    beam((x-.107,y,.197),(x-.095,y,.128),.019,black)
floor_canister(2.21,-2.208)
for idx,width,depth,label in ((22,6.3,5.2,'East hall'),(23,5.9,5,'West hall'),(24,9.1,6,'Lecture hall')):
    hall_frame(width,depth)
    finish(idx,label)

# Slide 17 regional canopy framing. Keep the full centre opening usable.
def canopy(width,shop):
    accent=(43,97,88) if shop else (131,61,39)
    for side in (-1,1):
        for x in (1.29,width*.23,width*.38,width/2-.05):
            u=side*x
            box(u,-8.24,2.185,.103,2.195,.14,dark)
            beam((u,-9.18,1.75),(u,-8.69,2.19),.047,wood,10)
            box(u,-9.184,1.812,.134,.132,.08,accent)
            for z in (.108,.236,.364,.492):
                box(u,-9.194,z,.212,.204,.121,(106,103,92))
            box(u,-9.194,.581,.249,.245,.062,granite)
        for j in range(10):
            x=side*(1.41+(width/2-1.53)*j/9)
            box(x,-8.34,2.318,.057,2.39,.085,accent)
        for x in (3.06,7.12):
            u=side*x
            for z in (2.205,2.137):
                beam((u,-8.49,z),(u,-8.49,z-.072),.037,seal)
            beam((u,-8.49,2.07),(u,-8.49,2.004),.154,accent,18)
            beam((u,-8.49,2.004),(u,-8.49,1.978),.124,ivory,18)
    # Half-round zinc gutter with a rolled edge feeding the existing outlets.
    for i in range(10):
        def channel(k,x):
            return (x,-9.56+.087*cos(k*pi/10),2.363-.087*sin(k*pi/10))
        a,b=width/2+.24,-width/2-.24
        quad=[channel(i,a),channel(i,b),channel(i+1,b),channel(i+1,a)]
        face(quad,steel)
        face(quad[::-1],dark)
    beam((a,-9.647,2.36),(b,-9.647,2.36),.013,steel)
    for j in range(-8,9):
        x=j*width/17
        stroke([(x,-9.46,2.315),(x,-9.571,2.259),(x,-9.643,2.298),(x,-9.65,2.369)],.012,dark)
canopy(22.4,True)
finish(25,'Muljon covered walk')
canopy(22,False)
finish(26,'Geumsadam covered walk')
# Slide 24. Eroded stream granite with closed skirts extending into the bed.
# The footprint and section depths are estimates from the photographs.
from math import exp, atan2
pools=[(-1.21,-.43,.56,.37,.244,.22),(-.34,.39,.41,.29,.18,-.38),
       (.57,.69,.32,.21,.143,.41),(1.17,-.41,.68,.432,.302,-.24),
       (.19,-.84,.23,.21,.115,.63),(-1.72,.57,.254,.18,.131,-.56)]

def basin(x,y,pool):
    cx,cy,rx,ry,depth,angle=pool
    u,v=x-cx,y-cy
    a=(u*cos(angle)+v*sin(angle))/rx
    b=(v*cos(angle)-u*sin(angle))/ry
    t=atan2(b,a)
    return sqrt(a*a+b*b)*(1+.064*sin(3*t+angle)+.04*cos(5*t))

def slab(x,y):
    u=x+.24*sin(y*1.8)+.12*y
    v=y+.15*cos(1.67*x)+.07*x
    r=(abs(u/3.27)**2.65+abs(v/2.14)**2.65)**(1/2.65)
    r+=.023*sin(4*y+2*x)+.036*cos(3*x-y)+.026*sin(x-6*y)
    height=.688-.054*x+.035*y+.021*sin(x*3.4+y)+.014*cos(y*4.6-x)
    margin=max(0,(r-.74)/.44)
    height-=2.35*margin**2
    height-=.09*exp(-((r-.904-.013*sin(5*x))/.027)**2)
    height+=.06*sin(6*x-3*y)*min(1,margin)
    split=abs(y+1.46-.134*x-.036*sin(8*x))
    height-=.062*exp(-split*split/.0031)
    for pool in pools:
        distance=basin(x,y,pool)
        if distance<1:
            height-=pool[4]*(1-distance**3)**2
    return max(-2.91,height)

def point(i,j):
    x,y=i*.055,j*.055
    x+=.013*sin(i*9.6+j*3.8)
    y+=.013*cos(i*3.7-j*9.1)
    return x,y,slab(x,y)

rows=[[point(i,j) for i in range(-76,77)] for j in range(-50,51)]
for row,next_row in zip(rows,rows[1:]):
    for i in range(len(row)-1):
        a,b,c,e=row[i],row[i+1],next_row[i+1],next_row[i]
        x,y,z=a
        wet=min(basin(x,y,hole) for hole in pools)
        grain=4*sin(17*x+3*y)+3*sin(21*y)+rng.uniform(-5,5)
        shade=min(154,142+grain+min(0,z-.315)*74)
        if wet<1.04:shade-=34*(1-min(1,max(0,wet-.73)*3))
        shade=max(53,int(shade))
        color=(shade,shade-2,shade-8)
        face([a,b,c],color)
        face([a,c,e],color)
finish(27,'Eupgungam granite')
# A level fill intersects the depression walls; trim it to the basin footprint.
for hole in pools:
    cx,cy,rx,ry,depth,angle=hole
    level=slab(cx,cy)+depth*.56
    def shoreline(t):
        lo,hi=0,1.16
        for step in range(12):
            radius=(lo+hi)/2
            u,v=radius*rx*cos(t),radius*ry*sin(t)
            x,y=cx+u*cos(angle)-v*sin(angle),cy+u*sin(angle)+v*cos(angle)
            if slab(x,y)<level:lo=radius
            else:hi=radius
        return (x,y,level)
    edge=[shoreline(i*tau/48) for i in range(48)]
    for i in range(48):
        face([(cx,cy,level),edge[i-1],edge[i]],(60,74,70))
finish(28,'Eupgungam rainwater')
# Slide 26. Interlocking granite buttresses in world space. Each run retains
# its own joint inclination and a continuous, slightly undercut waterline.
rng=Random(26018)
def buttress(start,end,front,peak,breaks):
    lean=rng.uniform(-.039,.043)
    twist=rng.uniform(-.063,.052)
    bevel=min(.45,(end-start)*.15)
    levels=[-3,.31]+[peak*f for f in breaks]+[peak]
    for index,(lo,hi) in enumerate(zip(levels,levels[1:])):
        inset=rng.uniform(-.35,.24)
        value=rng.randint(134,167) if index else 86
        # Fault planes slant across each block. Match the two cut edges.
        def ring(z,cut):
            x=front+.047*z+inset+cut
            y=start+z*lean+cut*.4
            b=end+z*lean-cut*.4
            top=twist*z
            rim=[(x+bevel,y),(x+4.5,y+.16),(x+7,b-.17),
                 (x+bevel+.39,b),(x+.14,b-bevel),(x-.21+top,y+.55*(b-y)),(x-.14,y+bevel)]
            return [(u+.21*sin(v*3+z*.72)+.25*cos(z*.88+front),
                     v+.18*cos(z*.91+v*1.9), z+.122*(v-y)*sin(front*2)+.128*sin(v*1.6+front))
                    for u,v in rim]
        bevel_height=rng.uniform(.07,.23)
        bottom=ring(lo,.17)
        mid=ring(lo+bevel_height,0)
        upper=ring(hi-.16,0)
        cap=ring(hi,.12)
        face(bottom[::-1],(74,74,72))
        connect(bottom,mid,(94,92,91))
        for j in range(len(mid)):
            if j<4 and j!=0:
                face([mid[j-1],mid[j],upper[j],upper[j-1]],(value-12,value-12,value-14))
                continue
            # Fractured front facets with independent quartz seams and runoff stains.
            rows=max(3,int((hi-lo)*2))
            last=None
            for k in range(rows+1):
                t=k/rows
                row=[]
                for i in range(7):
                    s=i/6
                    def at(a):
                        return (1-t)*((1-s)*mid[j-1][a]+s*mid[j][a])+t*((1-s)*upper[j-1][a]+s*upper[j][a])
                    u,v,h=map(at, range(3))
                    relief=sin(pi*s)*sin(pi*t)
                    row.append((u+relief*(.125*sin(4*v+h)+rng.uniform(-.086,.086)),v,h+.14*relief*cos(v*3)))
                if last:
                    for i in range(6):
                        _,v,h=row[i]
                        stain=sin(7*v+h*.26)+.56*cos(12*v-h*.48)
                        c=int(value+min(0,stain)*24+8*sin(h*1.5+v)+rng.randrange(-5,5))
                        if h<1:c-=17
                        oxide=max(0,sin(v*1.54+h*.26)+.54*cos(v*5.82+h*.67)-.54)
                        tint=(c+6+int(28*oxide),c-2-int(9*oxide),c-7-int(36*oxide)) if h>1 else (c-4,c,c-12)
                        face([last[i],last[i+1],row[i+1],row[i]],tint)
                last=row
        connect(upper,cap,(119,117,112))
        face(cap,(109,111,102))
# Three foreground masses, seen from the float line looking east (+X).
# Rear spurs overlap the hillside. The open joints recede behind the caps.
for a,b,x,h,breaks in [
    (13,22,28.2,6.4,[.36,.71]), (20,26.7,25.4,8.6,[.31,.48,.81]),
    (24,32,24,13.6,[.35,.58]),(30,39,25,14.5,[.3,.76]),
    (37,45,23.1,12.8,[.41,.79]),(43,52,23,9.1,[.41,.67]),
    (49,57.7,20,6.2,[.41,.62]),(54,59,18,4,[.54]),
    # High, broad face on the right, weathered shelf at the water.
    (24.5,28.7,21.9,12.7,[.29,.49,.54,.72,.86]),
    (27.8,33.5,19.8,18.4,[.086,.21,.43,.486,.585,.68,.812]),
    (26.1,29.8,20.2,17.5,[.22,.59,.77,.86]),
    (28.5,33.25,18.82,2.16,[.56]),
    (32.83,35.06,21.12,14.22,[.26,.53,.81]),
    (34.45,38.17,22.78,11.8,[.33,.63,.75]),
    # Recessed long vertical cleft, central pillar and thin capstone.
    (37.32,42.68,18.94,15.7,[.16,.28,.435,.51,.62,.66,.921]),
    (36.58,39.18,18.23,6.75,[.22,.74]),
    (41.87,44.57,19.31,9.11,[.42,.56]),
    (43.81,47.42,21.47,7.65,[.18,.71]),
    # Narrow western spur.
    (46.3,49.56,16.72,9.04,[.142,.24,.396,.51,.68,.811]),
    (48.72,51.1,17.35,6.17,[.27,.72]),(50.8,55,17.02,4.72,[.56,.78])]:
    buttress(a,b,x,h,breaks)
finish(29,'Unyeongdam jointed granite')

# A continuous line and white moulded floats share a pivot at the pool surface.
def float_line(y):
    return (.66*sin(y*.16),y,.058+.013*cos(y*pi/2))
stroke([float_line(i*.5) for i in range(-36,37)],.017,(105,99,78))
for i in range(-4,5):
    x,y,z=float_line(4*i)
    turned(x,y,z,[(h,r,r) for h,r in [(-.168,.064),(-.126,.132),(-.063,.173),
        (0,.184),(.051,.176),(.113,.143),(.151,.081),(.155,.042)]],(178,177,167),16)
    beam((x,y,z+.15),(x,y,z+.166),.035,(143,144,133),12)
    for side in (-1,1):
        beam((x,y+.163*side,z),(x,y+.21*side,z),.042,ivory,10)
finish(30,'Unyeongdam buoy line')
# Slide 25. Terrain sample grid from the playable scene, one metre spacing.
heights=[[float(h) for h in row.split()] for row in
         Path(__file__).with_name('farm_heights.txt').read_text().splitlines()]
def field(x,y):
    u,v=x+76,y+98
    i,j=int(u),int(v)
    def line(row):
        return row[i]+(u-i)*(row[i+1]-row[i])
    return line(heights[j])*(1-v+j)+line(heights[j+1])*(v-j)

def strip(x0,x1,y0,y1,hue):
    for y in range(y0,y1):
        for x in range(x0,x1):
            points=[(u,v,field(u,v)+.061) for u,v in [(x,y),(x+1,y),(x+1,y+1),(x,y+1)]]
            shade=rng.randrange(-2,3)
            face(points,tuple(t+shade for t in hue))
strip(-63,-40,-81,-68,(99,73,48))
strip(-63,-40,-94,-85,(91,66,44))
strip(-67,-33,-85,-81,(141,120,92))
strip(-64,-63,-94,-85,(132,111,86))
strip(-64,-63,-81,-68,(132,111,86))
for y in (-84,-82):
    for x in range(-66,-33):
        stroke([(u,y,field(u,y)+.035) for u in (x,x+1)],.073,(121,104,83))
for start,end in ((-80,-69),(-93,-86)):
    for row in range(20):
        x=-61.6+row*1.073
        for y in range(start,end):
            def ridge(v):
                return [(x+u,v,field(x+u,v)+h) for u,h in
                        [(-.44,.045),(-.29,.187),(.29,.187),(.44,.045)]]
            a,b=ridge(y),ridge(y+1)
            for j in range(3):
                face([a[j],a[j+1],b[j+1],b[j]],(109,82,57) if j==1 else (78,58,41))
            if row%7==2:continue
            for n in range(2):
                v=y+.24+n*.5
                u=x+rng.uniform(-.081,.081)
                z=field(u,v)+.176
                for k in range(6):
                    angle=tau*k/6+rng.uniform(-.24,.24)
                    size=rng.uniform(.18,.31)
                    rise=size*(1.44 if start==-80 else .86)
                    dx,dy=size*cos(angle),size*sin(angle)
                    tip=(u+dx,v+dy,z+rise*.82)
                    left=(u+.52*dx-.32*dy,v+.52*dy+.32*dx,z+rise)
                    right=(u+.52*dx+.32*dy,v+.52*dy-.32*dx,z+rise)
                    col=rng.choice([(67,104,39),(91,123,51),(55,89,43),(108,132,61)])
                    face([(u,v,z),right,tip,left],col)
                    face([left,tip,right,(u,v,z)],(48,74,38))
for y in (-80.62,-68.46,-93.51,-85.44):
    posts=[]
    for x in range(-62,-40,3):
        h=field(x,y)
        beam((x,y,h-.09),(x,y,h+.8),.037,wood)
        posts.append((x,y,h+.66))
    stroke(posts,.012,(137,122,83))
finish(31,'C vegetable plots')

# Raised storage building and a ventilated equipment lean-to facing the lane.
def farmhouse(x,y,z,half,roof,open_sides):
    for side in (-1,1):
        box(x+side*2.31,y,z-1.35,.34,half*2,2.66,granite)
        for dy in (-half+.12,0,half-.12):
            if side==1 and dy==0:continue  # Leave the front opening clear.
            box(x+side*2.31,y+dy,z+1.19,.145,.145,2.46,wood)
        if not open_sides:
            box(x,y+side*(half-.08),z+1.17,4.69,.146,2.4,(153,143,117))
            for j in range(3):
                box(x,y+side*half,z+.31+j*.127,4.72,.045,.105,dark)
        else:
            for j in range(4):
                box(x,y+side*half,z+.264+j*.199,4.72,.062,.119,wood)
        box(x+2.346,y+side*(half+.47)*.5,z+1.15,.127,half-.56,2.32,ivory)
        for j in range(4):
            box(x+2.418,y+side*(.71+j*.31),z+1.23,.049,.044,2.22,wood)
        box(x+2.44,y+side*.574,z+1.158,.12,.106,2.354,dark)
        if side==1:
            steps=7 if open_sides else 5
            run=.29
            rise=(z-field(x+2.46+steps*run,y))/steps
            for j in range(steps):
                u=x+2.46+run*(j+.5)
                top=z-rise*(j+1)
                base=field(u,y)-.19
                box(u,y,(top+base)/2,run+.004,1.42,top-base,(94,88,78))
                box(u,y,top-.021,run+.039,1.46,.042,(142,136,126))
            for sign in (-1,1):
                # Vertical siding, joint battens, glazed upper panels and door hardware.
                for j in range(9):
                    v=y+sign*(.592+(half-.63)*(j+.5)/9)
                    shade=rng.randrange(-8,8)
                    box(x+2.426,v,z+1.12,.057,(half-.63)/9-.012,2.17,
                        (141+shade,121+shade,91+shade) if open_sides else (113+shade,129+shade,117+shade))
                for h in (.16,.97,2.11):
                    box(x+2.468,y+sign*(half+.52)*.5,z+h,.08,half-.53,.096,wood)
                v=y+sign*(half*.53+.21)
                box(x+2.49,v,z+1.56,.064,1.34,.93,dark)
                for a in (-1,1):
                    for b in (-1,1):
                        box(x+2.53,v+.313*a,z+1.56+.21*b,.04,.58,.382,(68,82,82))
                box(x+2.55,v,z+1.055,.22,1.51,.08,wood)
                box(x+2.535,y+.59*sign,z+1.18,.064,.095,2.31,wood)
                beam((x+2.575,y+.59*sign,z+1.01),(x+2.575,y+.59*sign,z+1.27),.021,(108,106,99))
        # Fascia, metal gutter, brackets and downpipe along the eaves.
        eave=x+side*2.94
        box(eave,y,z+2.25,.085,2*half+.86,.136,dark)
        beam((eave+.08*side,y-half-.4,z+2.22),(eave+.08*side,y+half+.4,z+2.18),.068,(97,103,99),10)
        stroke([(eave+.08*side,y+half+.17,z+2.18),(eave,y+half+.17,z+1.97),
                (x+2.4*side,y+half+.17,z+1.76),(x+2.4*side,y+half+.17,field(x+2.4*side,y+half+.17)+.18)],.055,(107,113,109))
        for j in range(7):
            v=y+(j-3)*half/3
            beam((x+2.32*side,v,z+2.17),(eave,v,z+2.28),.053,wood,5)
        for end in (-1,1):
            beam((x+side*2.44,y+end*half,z+2.34),(x,y+end*half,z+3.28),.086,wood)
        for j in range(24):
            v=y+(half+.43)*(j/12-1)
            length=(half+.43)/12
            a,b=x,x+side*2.98
            quad=[(a,v,z+3.33),(b,v,z+2.286),(b,v+length,z+2.286),(a,v+length,z+3.33)]
            face(quad[::side],roof)
            face(quad[::-side],dark)
            beam(quad[0],quad[1],.026,roof,6)
    box(x,y,z-.104,4.86,half*2,.208,wood)
    box(x-2.35,y,z+1.17,.127,2*half,2.36,(133,122,99))
    box(x+2.315,y,z+2.33,.182,2*half+.15,.182,dark)
    beam((x,y-half-.5,z+3.33),(x,y+half+.5,z+3.33),.091,roof,12)
    for j in range(3):
        box(x-1.49,y-1.04+j*.57,z+.319,.75,.54,.63,wood)
        box(x-1.49,y-1.04+j*.57,z+.56,.784,.56,.086,dark)
farmhouse(-67,-77,6.26,3.46,(53,95,96),False)
farmhouse(-67,-89,5.14,3.12,(132,59,40),True)
finish(32,'C hillside sheds')
# Wind-shaped pines rooted into individual joints. Render separately from stone collision.
needle_rng=Random(1801)
def needle_fan(x,y,z,r):
    # Ragged overlapping sprays. Keep open space between lateral shoots.
    for j in range(24):
        a=j*2.4
        w=r*needle_rng.uniform(.34,1.08)
        tip=V((x+w*cos(a),y+w*sin(a),z+r*needle_rng.uniform(-.24,.35)))
        side=V((-sin(a),cos(a),.08))*r*needle_rng.uniform(.09,.22)
        base=V((x,y,z))
        mid=base.lerp(tip,.62)+V((0,0,r*.08))
        col=needle_rng.choice([(37,61,30),(52,75,35),(46,65,33),(60,78,39)])
        face([base,mid-side,tip,mid+side],col)
        face([mid+side,tip,mid-side,base],(26,42,22))
        face([mid-side,tip+V((0,0,.21*r)),mid+side],col)
def ledge_pine(x,y,z,size):
    bark=(64,45,34)
    skew=needle_rng.uniform(-.5,.5)
    def point(h):
        return (x-size*(1.2*h+.33*sin(h*4.5)),y+skew*h*size,z+size*(h*h+.51*h))
    for i in range(8):
        a,b=point(i/8),point((i+1)/8)
        beam(a,b,size*(.047-i*.0046),bark,7)
        if i<2:continue
        for j in range(3):
            phi=i*2.38+j*2.094
            span=(1.05-.063*i)*size*needle_rng.uniform(.69,1.14)
            dx,dy=span*cos(phi),span*sin(phi)
            elbow=(b[0]+dx*.54,b[1]+dy*.54,b[2]-.08*span)
            tip=(b[0]+dx,b[1]+dy,b[2]+.17*span)
            beam(b,elbow,.024*size,bark,5)
            beam(elbow,tip,.014*size,bark,5)
            for k in (-1,0,1):
                needle_fan(tip[0]+k*.21*dy,tip[1]-k*.21*dx,tip[2]-.058*abs(k)*size,
                           needle_rng.uniform(.18,.36)*size)
for root in [(29,18,4,3),(27,23,5,3),(25,26,9,2.8),(22,30,16.4,2.4),
             (24,33,10,3.3),(23.6,36,6.1,3.2),(22,39,14,2.7),(21,42,6,2.2),
             (24,45,7,3),(19,48,8,2.75),(19,51,3,2.8),(20,54,4,3.4)]:
    ledge_pine(*root)
finish(33,'Unyeongdam ledge pines')
# Issue 27: local coordinates follow the street elevation. The front is -Y.
import bpy
from functools import lru_cache
cream=(196,187,157)
paper27=(210,202,181)
iron=(77,81,79)
steel27=(146,158,155)
rose=(186,133,117)
sky27=(95,139,150)
red27=(163,47,30)
font27=bpy.data.fonts.load('C:/Windows/Fonts/malgunbd.ttf')

@lru_cache(None)
def type27(char):
    curve=bpy.data.curves.new('Letter','FONT')
    curve.body=char
    curve.font=font27
    curve.resolution_u=3
    obj=bpy.data.objects.new('Sign',curve)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.update()
    mesh=obj.to_mesh()
    mesh.calc_loop_triangles()
    pts=[v.co.copy() for v in mesh.vertices]
    assert pts,char
    bounds=[(min(p[k] for p in pts),max(p[k] for p in pts)) for k in (0,1)]
    pts=[tuple((p[k]-sum(bounds[k])*.5)/(bounds[k][1]-bounds[k][0]) for k in (0,1)) for p in pts]
    result=[[pts[v] for v in t.vertices] for t in mesh.loop_triangles if t.normal.z>.5]
    obj.to_mesh_clear()
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.curves.remove(curve)
    return result


def print27(x,y,z,text,size,c,vertical=False):
    for i,char in enumerate(text):
        if char==' ':continue
        off=(i-(len(text)-1)/2)*size*1.21
        for tri in type27(char):
            pts=[(x+(0 if vertical else off)+a*size*(.66 if char.isdigit() else 1),y,
                  z-(off if vertical else 0)+b*size) for a,b in tri]
            if (V(pts[1])-V(pts[0])).cross(V(pts[2])-V(pts[0])).length>2e-9:
                face(pts,c)


def panel27(x,y,z,w,h,c):
    box(x,y,z,w,.084,h,iron)
    box(x,y-.048,z,w-.044,.024,h-.042,c)
    for s in (-1,1):
        box(x,y-.06,z+s*(h/2-.014),w,.028,.021,steel27)
        for t in (-1,1):
            beam((x+s*(w/2-.045),y-.06,z+t*(h/2-.045)),(x+s*(w/2-.045),y-.068,z+t*(h/2-.045)),.009,bronze,6)


def signs27(front,kind):
    x=-4.06
    y=-front-2.58
    c=[pine,red27,(37,67,108)][kind]
    name=['물존식당','금성식당','금사담식당'][kind]
    panel27(x,y,2.37,4.24,.536,c)
    print27(x,y-.065,2.37,name,.356,paper27)
    for i in range(3):
        u=x+(i-1)*1.77
        box(u,y+.192,2.34,.044,.36,.054,iron)
        stroke([(u,y,2.61),(u,y,2.77),(u,y-.265,2.77),(u,y-.265,2.72)],.012,iron)
        turned(u,y-.265,2.65,[(0,.078,.078),(.057,.045,.045),(.077,.021,.021)],iron)
        oval(u,y-.265,2.648,.055,.055,.018,cream)
    for i in range(17):
        box(x-1.96+i*.244,y-.065,2.136+.004*(i%3),.03+.011*(i%6),.004,.008,bronze)
    # Scalloped striped canvas, projecting from the fascia, stays above the doors.
    for j in range(24):
        u=x+(j-11.5)*.179
        tint=c if j%4<2 else (182,168,130)
        edge=y-.53
        face([(u-.09,y,2.157),(u-.09,edge,2.087),(u+.09,edge,2.087),(u+.09,y,2.157)],tint)
        face([(u-.09,y,2.149),(u+.09,y,2.149),(u+.09,edge,2.079),(u-.09,edge,2.079)],tint)
        for m in range(6):
            def hem(q):
                return (u-.09+.03*q,edge,2.021-.038*sin(q*pi/6))
            face([hem(m),hem(m+1),(u-.06+.03*m,edge,2.087),(u-.09+.03*m,edge,2.087)],tint)
    for dx in (-2,0,2):
        beam((x+dx,y+.16,2.022),(x+dx,y-.528,2.079),.014,iron)
    for dx in (-4.08,-8.62):
        v=-front-1.67
        turned(dx,v,.005,[(0,.136,.136),(.282,.201,.201),(.303,.209,.209),(.331,.203,.203)],wood)
        turned(dx,v,.335,[(0,.177,.177),(.009,.177,.177)],dark)
        for i in range(17):
            a=i*2.399
            h=.47+(i%7)*.037
            tip=(dx+.193*cos(a),v+.193*sin(a),h)
            beam((dx,v,.332),tip,.005,pine,5)
            oval(*tip,.058,.038,.028,(57+i%3*11,95,42),6)
            if i%3==1:oval(tip[0],tip[1],tip[2]+.034,.042,.04,.023,coral,7)
    x=8.75
    panel27(x,y,2.94,.51,1.57,cream)
    print27(x,y-.068,2.94,'민박',.36,c,True)
    for z in (2.33,2.49):
        box(x,y+.25,z,.075,.51,.064,iron)
    # Projecting price board behind the serving hatch, facing the dining room.
    x=-3.84
    y=front-1.55
    for dx in (-1.15,1.15):
        beam((x+dx,y,2.35),(x+dx,y,2.67),.009,iron)
    panel27(x,y,2.21,2.63,.44,cream)
    for j,line in enumerate([['산채비빔밥 5000','도토리묵 4000'],['된장찌개 4000','감자전 5000'],['버섯전골 9000','백반 4000']][kind]):
        print27(x,y-.068,2.303-.187*j,line,.131,ink if not j else red27)


def phone27(x,y,z):
    box(x,y,z+.038,.204,.196,.076,cream)
    for i in range(12):
        box(x+.03+(i%3-1)*.026,y-.055+.026*(i//3),z+.082,.021,.019,.012,iron if i<9 else red27)
    for s in (-1,1):
        oval(x-.067,y+s*.074,z+.107,.032,.038,.025,paper27)
    beam((x-.067,y-.072,z+.118),(x-.067,y+.072,z+.118),.019,paper27,10)
    stroke([(x-.08-.009*cos(i*.88),y-.07-i*.0017,z+.092+.009*sin(i*.88)) for i in range(49)],.0035,tile)
    stroke([(x-.08,y-.15,z+.092),(x-.115,y-.134,z+.033),(x-.09,y-.04,z+.021)],.0035,tile)


def console27(x,y):
    # Single printer workstation next to the existing front desk.
    box(x,y,.745,1.45,.745,.05,wood)
    for sign in (-1,1):
        box(x+sign*.67,y,.373,.048,.675,.742,dark)
    box(x,y+.303,.52,1.338,.055,.395,wood)
    box(x+.48,y,.346,.217,.46,.666,cream)
    for i in range(3):
        box(x+.48,y-.234,.596-i*.066,.173,.018,.049,ivory)
        box(x+.48,y-.247,.603-i*.066,.145,.006,.006,ink)
    for i in range(8):
        box(x+.48,y-.232,.092+i*.014,.137,.007,.006,tile)
    beam((x+.48,y-.232,.345),(x+.48,y-.25,.345),.024,iron,12)
    # A file shelf keep the binders clear of the floor.
    box(x-.29,y,.033,.667,.341,.055,dark)
    # Second beige CRT and recessed bezel.
    turned(x,y+.102,.77,[(0,.156,.13),(.022,.155,.13),(.057,.102,.09)],ivory)
    for dy,w,h,col in [(.226,.253,.245,ivory),(.119,.343,.31,cream),(.003,.399,.348,cream),(-.068,.36,.282,ivory),(-.08,.326,.249,black),(-.09,.309,.234,(55,73,73))]:
        box(x,y+dy,1.009,w,.111 if dy>=0 else .022,h,col)
    for i in range(6):
        box(x+.052+i*.018,y-.06,.849,.011,.012,.009,iron)
    for i in range(10):
        box(x+.171,y+.082+i*.009,1.091,.008,.005,.08,tile)
    box(x,y-.227,.784,.431,.162,.028,ivory)
    for j in range(5):
        for i in range(18):
            if not j and 4<=i<10:continue
            box(x+(i-8.5)*.023,y-.286+j*.03,.804,.019,.024,.013,cream if i<14 else steel27)
    box(x-.058,y-.286,.803,.131,.022,.013,cream)
    oval(x+.294,y-.21,.79,.036,.052,.021,cream)
    stroke([(x+.294,y-.161,.784),(x+.316,y,.779),(x+.199,y+.253,.781),(x+.22,y+.39,.723),(x+.46,y+.38,.49),(x+.46,y+.231,.388)],.0045,black)
    # One printer on the right of the CRT.
    u=x+.466
    box(u,y+.097,.865,.399,.285,.189,cream)
    box(u,y-.053,.865,.344,.021,.051,tile)
    box(u,y-.147,.829,.268,.21,.019,iron)
    box(u,y-.118,.845,.21,.18,.009,paper27)
    box(u,y+.199,1.028,.222,.016,.205,paper27)
    for j in range(5):
        box(u,y+.188,1.103-.018*j,.16,.005,.004,iron)
    for i in range(9):
        u=x-.529+i*.053
        box(u,y,.236,.05,.27,.349,(pine,sky27,coral)[i%3])
        box(u,y-.14,.258,.035,.01,.134,paper27)
        beam((u,y-.142,.138),(u,y-.15,.138),.012,black,8)
def suite27(x,y,z,kind):
    # Door on the right, continuous water stop across the inner wet bay.
    c=(rose,sky27,ivory)[kind]
    u=x+.528
    v=y-.64
    # Mortar bed below the grout joints, continuous to the curb.
    box(x+.506,y-1.159,z+.033,.84,2.166,.019,(98,100,98))
    for i in range(10):
        start=y-.081-i*.216
        for j in range(4):
            left=x+.091+.209*j
            def tile_corner(b,d):
                h=.044+.015*abs(d-v)+.012*abs(b-u)
                return (b,d,z+h)
            face([tile_corner(left,start),tile_corner(left,start-.214),
                  tile_corner(left+.207,start-.214),tile_corner(left+.207,start)],(143+i%3*3,155+j*2,156))
    box(x+.964,y-1.166,z+.068,.084,2.215,.098,c)
    box(x+.964,y-1.166,z+.119,.092,2.215,.012,paper27)
    for side in (-1,1):
        box(x+.964+.043*side,y-1.166,z+.088,.003,2.21,.008,steel27)
    box(u-.014,v,z+.044,.149,.146,.018,steel27)
    for j in range(-3,4):
        box(u-.014+j*.016,v,z+.054,.007,.112,.003,iron)
    for i in (-1,1):
        beam((u+i*.116,y-.11,z+.714),(u+i*.116,y-.126,z+.714),.049,steel27,20)
        beam((u+i*.116,y-.185,z+.714),(u+i*.116,y-.207,z+.714),.035,iron,20)
    # Handset cradle and shower mixer.
    stroke([(u-.116,y-.176,z+.714),(u+.116,y-.176,z+.714)],.021,steel27)
    stroke([(u,y-.177,z+.708),(u-.235,y-.177,z+.73),(u-.254,y-.15,z+.904)],.009,steel27)
    # Aged ivory shower switch with recessed rocker and screws.
    box(x+.823,y-.107,z+1.328,.096,.017,.151,paper27)
    box(x+.823,y-.118,z+1.328,.062,.014,.083,cream)
    for height in (1.269,1.387):
        beam((x+.823,y-.114,z+height),(x+.823,y-.12,z+height),.004,iron,8)
    for j in range(1,8):
        box(x+.0705+.219*j,y-.092,z+.785,.003,.004,1.5,(134,129,115))
    for j in range(1,7):
        box(x+.946,y-.092,z+.035+j*.216,1.75,.004,.003,(134,129,115))
    for i in range(8):
        for j in range(7):
            box(x+.18+i*.219,y-.083,z+.143+j*.216,.214,.019,.211,c if j==4 else cream)
    for i in (-1,1):
        beam((u+.116*i,y-.104,z+.714),(u+.116*i,y-.206,z+.714),.026,steel27)
        beam((u+.116*i,y-.207,z+.714),(u+.116*i,y-.223,z+.714),.019,red27 if i<0 else sky27)
    stroke([(u,y-.094,z+.708),(u,y-.27,z+.708),(u,y-.27,z+.656)],.018,steel27)
    # Dry return wall next to the basin. Keep the door swing clear.
    for i in (-1,1):
        beam((x+1.894,y-2.066+i*.172,z+1.49),(x+1.8,y-2.066+i*.172,z+1.49),.019,steel27)
    beam((x+1.8,y-1.866,z+1.49),(x+1.8,y-2.266,z+1.49),.013,steel27)
    for side in (-1,1):
        def hem(i,j):
            t=i/32
            h=(0,.019,.075,.404,.429,.456,.49)[j]
            return (x+1.8+side*min(.024,h*1.3)+h*.017*sin(t*33+h),y-2.216+.30*t,
                    z+1.512-h*(1+.01*sin(t*19)+.16*side))
        for i in range(32):
            for j in range(6):
                face([hem(i,j),hem(i+1,j),hem(i+1,j+1),hem(i,j+1)][::-side],c if j==4 else paper27)


def vanity27(x,z,c):
    y=-1.809
    box(x,y,z+.702,1.034,.507,.052,wood)
    for sign in (-1,1):
        box(x+sign*.466,y,z+.342,.045,.451,.676,dark)
    for i in (-1,1):
        box(x+.241*i,y-.219,z+.595,.457,.05,.149,wood)
        beam((x+.241*i,y-.24,z+.594),(x+.241*i,y-.279,z+.594),.021,bronze)
    # Rounded bezel, stepped brass lip and inset glass.
    for dy,a,b,col in [(.215,.405,.492,dark),(.196,.385,.467,bronze),(.182,.367,.452,(125,153,160))]:
        front=[(x+a*cos(i*tau/48),y+dy-.012,z+1.24+b*sin(i*tau/48)) for i in range(48)]
        back=[(xx,yy+.021,zz) for xx,yy,zz in front]
        connect(front,back,col)
        face(front,col)
        face(back[::-1],col)
    for side in (-1,1):
        sx=x+.412*side
        beam((sx,y+.232,z+1.41),(sx,y+.139,z+1.41),.022,bronze,12)
        turned(sx,y+.139,z+1.33,[(0,.049,.049),(.018,.052,.052),(.16,.036,.036),(.17,.033,.033)],cream,20)
        for h,r in [(1.332,.052),(1.484,.038)]:
            turned(sx,y+.139,z+h,[(0,r,r),(.008,r,r)],bronze)
    # Soft stool tucked under the drawers.
    for dx in (-.119,.119):
        for dy in (-.095,.095):
            beam((x+dx*1.19,y-.32+dy*1.18,z+.025),(x+dx,y-.32+dy,z+.326),.019,dark)
    turned(x,y-.32,z+.315,[(0,.19,.166),(.025,.201,.179),(.066,.205,.185),(.079,.184,.165)],c,28)
    turned(x,y-.32,z+.359,[(0,.206,.186),(.007,.206,.186)],cream,28)
    phone27(x-.32,y+.038,z+.728)
    for i in range(3):
        turned(x+.24+i*.079,y,z+.728,[(0,.026,.026),(.126,.029,.029),(.133,.013,.013),(.166,.014,.014)],(cream,c,sky27)[i])
    # Wall rail and wire hangers.
    beam((x-.46,y+.254,z+1.996),(x+.45,y+.254,z+1.996),.021,iron)
    for dx in (-.194,.124):
        u=x+dx
        stroke([(u-.032,y+.254,z+1.976),(u-.017,y+.254,z+2.024),(u+.025,y+.254,z+2.017),
                (u,y+.254,z+1.932),(u-.195,y+.254,z+1.838),(u+.187,y+.254,z+1.838),(u,y+.254,z+1.932)],.006,bronze)


def diner27(front,wing,kind):
    # Stainless rice cooker on a low workstand.
    x=-3.071
    y=front-.476
    turned(x,y,.913,[(0,.136,.136),(.035,.164,.164),(.226,.17,.17),(.255,.151,.151)],steel27)
    turned(x,y,1.16,[(0,.176,.176),(.022,.175,.175),(.051,.107,.107)],cream)
    stroke([(x-.063,y,1.20),(x-.063,y,1.247),(x+.063,y,1.247),(x+.063,y,1.20)],.017,black)
    box(x,y-.162,1.037,.109,.034,.083,tile)
    box(x,y-.181,1.055,.036,.012,.023,red27)
    for i in range(4):
        turned(-1.94,y,.913+i*.045,[(0,.05,.05),(.064,.095,.095),(.07,.087,.087),(.021,.046,.046)],paper27)
    # Wall clock above the sink.
    u=-2.16
    v=front-.208
    for j,(rad,col) in enumerate([(.205,wood),(.184,cream)]):
        beam((u,v-j*.025,2.17),(u,v-.026-j*.025,2.17),rad,col,32)
    for i in range(12):
        beam((u+.138*sin(i*pi/6),v-.061,2.17+.138*cos(i*pi/6)),(u+.17*sin(i*pi/6),v-.061,2.17+.17*cos(i*pi/6)),.006,ink)
    for angle,length in [(1.8,.118),(-.52,.145)]:
        beam((u,v-.072,2.17),(u+length*sin(angle),v-.072,2.17+length*cos(angle)),.008,black)
    # Floor water cooler at the kitchen return.
    x=-1.91
    y=front-1.39
    box(x,y,.475,.354,.36,.9,cream)
    box(x,y-.195,.693,.274,.038,.274,iron)
    box(x,y-.23,.552,.29,.158,.033,steel27)
    for i in (-1,1):
        beam((x+.076*i,y-.258,.76),(x+.076*i,y-.258,.695),.016,red27 if i<0 else sky27)
        box(x+.076*i,y-.218,.771,.047,.111,.041,cream)
    turned(x,y,.924,[(0,.054,.054),(.073,.061,.061),(.129,.139,.139),(.39,.139,.139),(.42,.126,.126)],sky27)
    for h in (1.119,1.244):
        turned(x,y,h,[(0,.146,.146),(.018,.146,.146)],(125,163,174))
    for u in (-wing+1.1,-2.75):
        box(u,1.21,2.554,1.23,.25,.072,iron)
        for dy in (-.074,.074):
            beam((u-.539,1.21+dy,2.502),(u+.539,1.21+dy,2.502),.024,(222,220,193),10)


for k,(tag,wing,front) in enumerate([('Muljon',7.24,7.1),('Geumseong',7.64,7.4),('Geumsadam',7.04,7.1)]):
    signs27(front,k)
    diner27(front,wing,k)
    console27(3.49,front-.711)
    finish(34+k,tag+' period furnishings')

# Separate local meshes so each setting follows its own portable table.
def table_service(kind):
    rim=(dark, (41,79,69), (138,49,35))[kind]
    body=((153,91,50), (118,157,131), (191,110,64))[kind]
    # Shallow divided case, runners and a lid slid back to expose the spoons.
    box(0,0,.006,.284,.138,.012,rim)
    for side in (-1,1):
        box(0,.064*side,.032,.284,.009,.054,body)
        box(.137*side,0,.032,.010,.122,.054,body)
        box(0,.059*side,.057,.284,.006,.006,rim)
    box(0,.009,.025,.266,.005,.036,body)
    for i in range(5):
        y=.017+i*.008
        beam((-.107,y,.017),(.115,y,.018),.0028,steel27,8)
    for i in range(3):
        z=.018+i*.008
        beam((-.106,-.026,z),(.063,-.026,z+.004),.004,steel27,8)
        oval(.088,-.026,z+.005,.034,.022,.004,steel27,12)
    box(-.124,0,.064,.275,.115,.009,rim)
    box(-.124,0,.069,.26,.101,.004,body)
    box(-.225,0,.075,.011,.052,.01,rim)
    if kind==0:
        # Folded paper in a square tabletop dispenser.
        box(.229,0,.061,.14,.124,.122,wood)
        box(.229,0,.124,.146,.129,.009,dark)
        box(.229,0,.129,.093,.018,.003,ink)
        for j in range(3):
            face([(.19,0,.131),(.27,0,.131),(.274,.016*j-.02,.175+j*.008),(.193,.012*j-.024,.182)],paper27)
    elif kind==1:
        for y in (-.058,.058):
            turned(.226,y,0,[(0,.031,.031),(.009,.034,.034),(.094,.037,.037),(.098,.035,.035),(.098,.032,.032),(.011,.029,.029)],steel27,20)
            turned(.226,y,.096,[(0,.038,.038),(.003,.038,.038)],paper27,20)
    else:
        for y,c in [(-.052,coral),(.052,wood)]:
            turned(.229,y,0,[(0,.032,.032),(.012,.04,.04),(.102,.038,.038),(.135,.021,.021),(.146,.022,.022)],c)
            turned(.229,y,.145,[(0,.023,.023),(.022,.023,.023),(.025,.009,.009),(.049,.004,.004)],cream)
            turned(.229,y,.034,[(0,.041,.041),(.044,.04,.04)],paper27)
            turned(.229,y,.041,[(0,.042,.042),(.006,.042,.042)],rim)
    finish(37+kind,'Table service '+str(kind))


for kind in range(3):
    table_service(kind)

def pad27(z,w,d,h,r,c,edge):
    rings=[]
    for dz,extra in [(0,-.009),(.008,0),(h*.65,.002),(h-.004,-.004),(h,-.014)]:
        row=[]
        for i,(sx,sy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
            for j in range(5):
                t=(i+j/4)*pi/2
                row.append((sx*(w/2-r)+(r+extra)*cos(t),sy*(d/2-r)+(r+extra)*sin(t),z+dz))
        if rings:
            connect(rings[-1],row,edge if len(rings)==3 else c)
        rings.append(row)
    face(rings[0][::-1],edge)
    face(rings[-1],c)


def chair27(k):
    frame=[(116,66,35),(68,76,83),(143,41,29)][k]
    seat=[(81,45,30),(47,77,69),(169,52,39)][k]
    for sx in (-1,1):
        for sy in (-1,1):
            x,y=sx*.18,sy*.175
            if k==0:
                box(x,y,.204,.041,.041,.404,frame)
                box(x,y,.012,.043,.043,.024,dark)
            else:
                beam((x*1.12,y*1.12,.012),(x*.9,y*.9,.405),.017 if k==1 else .024,frame,12)
                if k==1:
                    beam((x*1.092,y*1.092,.062),(x*1.087,y*1.087,.071),.0185,steel27,12)
                beam((x*1.12,y*1.12,.002),(x*1.107,y*1.107,.036),.019 if k==1 else .025,black,12)
        if k==0:
            box(sx*.18,0,.312,.028,.352,.04,frame)
            box(sx*.18,-.195,.629,.043,.046,.475,frame)
        else:
            stroke([(sx*.165,.16,.39),(sx*.165,-.164,.39),(sx*.175,-.208,.796)],.017 if k==1 else .021,frame)
    pad27(.384,.445,.405,.058,.044,seat,dark if k!=2 else coral)
    # Bent backs with recessed faces. Local +Y faces the table.
    def slat(low,high,width,c):
        prev=None
        for i in range(17):
            t=i/8-1
            x=width*t
            y=-.207+.037*t*t
            h=high-.017*t*t
            row=[(x,y-.014,low),(x,y+.014,low),(x,y+.014,h),(x,y-.014,h)]
            if prev:connect(prev,row,c)
            if i==0:face(row[::-1],c)
            prev=row
        face(prev,c)
    if k==0:
        for h in (.54,.657,.798):slat(h,h+.068,.199,frame)
    elif k==1:
        slat(.634,.861,.201,seat)
        slat(.659,.671,.204,frame)
    else:
        slat(.775,.865,.2,seat)
        slat(.477,.55,.2,seat)
        for j in range(-3,4):
            x=.046*j
            box(x,-.205+x*x,.664,.03,.019,.245,frame)
    finish(40+k,'Dining chair '+str(k))
    pad27(.001,.418,.418,.066,.04,[rose,(61,99,85),(146,72,43)][k],cream)
    for a in range(4):
        for j in range(2):
            for i in range(7):
                t=-.145+.047*i
                u=.155+.014*j
                x,y=[(t,u),(-u,t),(-t,-u),(u,-t)][a]
                oval(x,y,.067,.006,.006,.0017,cream,6)
    finish(43+k,'Dining cushion '+str(k))


for kind in range(3):
    chair27(kind)

# A room is shared by both storeys and the opposite wing uses a half turn.
for k,(wing,front) in enumerate([(7.24,7.1),(7.64,7.4),(7.04,7.1)]):
    suite27(0,-front+2.33,0,k)
    vanity27(wing-2.18,0,(rose,ivory,sky27)[k])
    finish(46+k,'Guest suite '+str(k),.94)

def bedding27(wing,front,kind,style):
    # Room-space reference points are measured from the existing platform.
    x,y=wing-.81,1.34-front
    hem,quilt,border=[
        ((124,55,51),(176,143,126),(165,108,87)),
        ((67,88,90),(151,166,148),(88,127,116)),
        ((121,69,80),(184,157,149),(157,106,108)),
    ][(kind+style)%3]
    linen=(184,177,161)
    def cloth(cx,cy,rx,ry,bottom,top,n,m,c,pillow=False):
        # Sample quilt relief on the fabric surface, then turn down all four edges.
        grid=[]
        for j in range(m+1):
            row=[]
            v=j/m
            for i in range(n+1):
                u=i/n
                dx,dy=2*u-1,2*v-1
                edge=max(abs(dx),abs(dy))
                taper=.048*max(0,(edge-.84)/.16)**2
                xx=cx+dx*rx*(1-.07*abs(dy)**10)+.004*sin(17*v)*dx
                yy=cy+dy*ry*(1-.06*abs(dx)**10)+.005*sin(11*u)*dy
                if pillow:
                    h=top-.059*(dx**4+dy**4)+.005*cos(11*dx+3*dy)
                else:
                    ribs=abs(sin(pi*6*u)*sin(pi*7*v))**.62
                    h=top+.021*ribs+.005*sin(17*u+9*v)-taper
                row.append((xx,yy,h))
            grid.append(row)
        for j in range(m):
            for i in range(n):
                tint=c
                if not pillow:
                    if j>=m-4:tint=linen
                    elif j==m-5 or min(i,n-1-i,j)==1:tint=border
                face([grid[j][i],grid[j][i+1],grid[j+1][i+1],grid[j+1][i]],tint)
        loop=grid[0][:-1]+[r[-1] for r in grid[:-1]]+grid[-1][:0:-1]+[r[0] for r in grid[:0:-1]]
        low=[(px,py,bottom) for px,py,h in loop]
        mid=[(px,py,bottom+.012) for px,py,h in loop]
        connect(low,mid,hem)
        connect(mid,loop,c)
    cloth(x,y+.194,.679,.805,.156,.336,30,35,quilt)
    for side in (-1,1):
        cloth(x+side*.302,y-.647,.312,.241,.209,.439,16,12,linen,True)
    # Pleats drawn to the sides of the existing sliding window.
    rail=wing-1.43
    for side in (-1,1):
        edge=rail+side*.804
        beam((edge, .115-front,2.16),(edge,.265-front,2.16),.014,bronze)
        oval(edge,.26-front,2.16,.034,.03,.03,bronze)
        def fold(u,v):
            ripple=sin(tau*5*u+.45*v)
            return (edge+side*(u-.58)*(.271+.057*v)+side*.023*sin(v*pi),
                    .239-front+.031*ripple+.013*v,2.15-v*(1.421+.011*cos(tau*5*u)))
        for i in range(40):
            for j in range(12):
                tint=border if j in (0,11) else hem
                face([fold(i/40,j/12),fold((i+1)/40,j/12),
                      fold((i+1)/40,(j+1)/12),fold(i/40,(j+1)/12)],tint)
    beam((rail-.94,.26-front,2.16),(rail+.94,.26-front,2.16),.012,bronze)
    # Soft rectangular folds, with a shadow seam and a rolled selvedge.
    for j,c in enumerate((border,linen,quilt,linen)):
        cx=wing-2.44+.012*sin(j*4)
        cy=.36-front+.007*cos(j*3)
        last=None
        for h,w,tint in [(0,.94,c),(.012,1,c),(.038,1.012,c),(.043,1.014,border),
                         (.047,1.01,c),(.069,.98,c),(.079,.91,c)]:
            ring=[]
            for i in range(48):
                a=tau*i/48
                u,v=cos(a),sin(a)
                ring.append((cx+.35*w*u/(abs(u)+1e-8)**.69,
                             cy+.202*w*v/(abs(v)+1e-8)**.69,
                             .203+j*.074+h+.004*sin(5*a+j)))
            if last:connect(last,ring,tint)
            else:face(ring[::-1],c)
            last=ring
        face(last,c)


for k,(wing,front) in enumerate([(7.24,7.1),(7.64,7.4),(7.04,7.1)]):
    for style in range(2):
        bedding27(wing,front,k,style)
        finish(49+k*2+style,'Quilt and drapes %d-%d'%(k,style))

def room_plate27(number):
    # Corridor wall is the local XZ plane. Positive Y faces the viewer.
    brass=(180,139,77)
    glint=(207,174,110)
    aged=(109,74,37)
    stain=(52,42,34)
    def rim(y,w,h):
        return [(w*cos(tau*i/64),y,-h*sin(tau*i/64)) for i in range(64)]
    back=rim(-.004,.168,.082)
    face(back[::-1],stain)
    for depth,w,h,tint in [
        (.008,.168,.082,aged),(.012,.165,.079,brass),(.013,.162,.076,glint),
        (.013,.155,.069,brass),(.011,.153,.067,aged),(.011,.15,.064,stain),
        (.012,.148,.062,glint),(.012,.144,.058,brass),(.011,.142,.056,aged)]:
        front=rim(depth,w,h)
        connect(back,front,tint)
        back=front
    face(back,stain)
    for j,digit in enumerate(str(number)):
        for tri in type27(digit):
            # The viewer looks down local -Z, so screen right is local -X.
            face([((1-j)*.052-a*.043,.0125,b*.065) for a,b in tri],glint)
    for side in (-1,1):
        x=side*.126
        oval(x,.012,0,.008,.0038,.008,brass,16)
        beam((x-.004,.0156,-.002*side),(x+.004,.0156,.002*side),.0009,stain,6)


for floor in (2,3):
    for unit in range(1,5):
        number=floor*100+unit
        room_plate27(number)
        finish(55+(floor-2)*4+unit-1,'Brass room plate %d'%number)


def sashes27(wing,front):
    alloy=(131,126,112)
    bright=(173,168,152)
    rubber=(38,36,32)
    patina=(84,79,70)
    for cx,cz,width,height in [(.535,1.812,.68,.66),(wing*.5-.455,1.50,1.45,1.10),
                               (wing-1.43,1.50,1.55,1.10)]:
        y=-front
        low=cz-height/2
        # Room-facing sill with a rolled nose and two shallow sliding tracks.
        box(cx,y+.117,low-.022,width+.105,.113,.042,patina)
        box(cx,y+.12,low+.001,width+.11,.116,.009,alloy)
        beam((cx-width/2-.055,y+.176,low),(cx+width/2+.055,y+.176,low),.006,bright,10)
        for dy in (.108,.134):
            box(cx,y+dy,low+.009,width,.008,.013,bright)
        for sign in (-1,1):
            a=cx+sign*(width/2-.022)
            box(a,y+.112,cz,.031,.014,height,alloy)
            box(a-sign*.018,y+.116,cz,.006,.012,height,rubber)
            box(cx+sign*.017,y+.12,cz,.012,.014,height,alloy)
            box(cx+sign*.026,y+.114,cz,.006,.013,height,rubber)
            box(cx,y+.108,cz+sign*(height*.5-.021),width,.018,.021,alloy)
            box(cx,y+.113,cz+sign*(height*.5-.034),width,.009,.005,rubber)
        # Keeper, escutcheon, rivets and curved thumb lever.
        box(cx-.016,y+.14,cz,.038,.024,.131,rubber)
        box(cx+.023,y+.142,cz,.035,.024,.066,alloy)
        for sign in (-1,1):
            oval(cx-.016,y+.154,cz+sign*.05,.005,.003,.005,bright,10)
        beam((cx-.016,y+.15,cz),(cx-.016,y+.172,cz),.019,patina,16)
        for i in range(12):
            def point(t):
                return (cx+.008+.034*cos(t),y+.16,cz+.026*sin(t))
            beam(point(i*pi/12),point((i+1)*pi/12),.006,bright,8)
        stroke([(cx-.016,y+.169,cz),(cx-.023,y+.19,cz-.025),
                (cx-.032,y+.197,cz-.085),(cx-.028,y+.201,cz-.099)],.012,rubber)
        oval(cx-.028,y+.201,cz-.098,.013,.013,.015,rubber,10)


for k,(wing,front) in enumerate([(7.24,7.1),(7.64,7.4),(7.04,7.1)]):
    sashes27(wing,front)
    finish(63+k,'Guest sliding window fittings %d'%k)


def reception27(front,kind):
    x=4.61
    y=front-.105
    z=1.947
    trim=[(103,61,41),(92,96,93),(98,57,37)][kind]
    def disk(r,d,thick,color):
        beam((x,y-d,z),(x,y-d-thick,z),r,color,64)
    disk(.195,0,.039,trim)
    disk(.187,.039,.006,bronze)
    disk(.18,.045,.005,ink)
    disk(.17,.05,.003,(190,182,158))
    for i in range(60):
        a=tau*i/60
        def tick(r):return (x+sin(a)*r,y-.054,z+cos(a)*r)
        beam(tick(.161),tick(.147 if i%5==0 else .155),.002 if i%5==0 else .001,ink,6)
        if i%5==0:
            px,_,pz=tick(.126)
            text=str(i//5 or 12)
            for j,ch in enumerate(text):
                for tri in type27(ch):
                    face([(px+.016*(j-(len(text)-1)*.5)+a*.014,y-.054,pz+b*.025) for a,b in tri],ink)
    for t,length,r,col,d in [(10.17/12,.089,.006,ink,.059),(10/60,.136,.004,ink,.066),
                              (37/60,.14,.0018,red27,.072)]:
        a=t*tau
        beam((x-.021*sin(a),y-d,z-.021*cos(a)),(x+length*sin(a),y-d,z+length*cos(a)),r,col)
    disk(.011,.071,.008,bronze)
    # Wall notices.
    for j in range(2):
        u=x+.455+j*.346
        box(u,y,1.933,.316,.048,.252,trim)
        box(u,y-.026,1.933,.289,.008,.229,bronze)
        box(u,y-.032,1.933,.274,.007,.212,paper27)
        print27(u,y-.036,1.999,['이용 안내','객실 안내'][j],.025,ink)
        for n in range(6):
            box(u-.009,y-.036,1.956-n*.016,.207-.019*(n%3),.001,.0025,patina27)
        box(u+.086,y-.037,1.862,.023,.002,.023,red27)

    # Calculator on the free corner of the printer desk.
    x=3.49-.66
    y=front-.711-.232
    base=.77
    def key(dx,dy,h,w,l,t,color):
        box(x+dx,y+dy,base+h,w,l,t,color)
    key(0,0,.008,.116,.157,.016,iron)
    key(0,0,.016,.113,.153,.006,patina27)
    key(0,.047,.023,.114,.058,.016,iron)
    key(0,.042,.032,.096,.024,.003,(98,116,92))
    for i in range(4):
        key(.016+i*.009,.066,.032,.008,.009,.002,(64,44,37))
    for dx in (-.003,.003):key(.041+dx,.042,.034,.001,.015,.001,black)
    for dy in (-.007,.007):key(.041,.042+dy,.034,.006,.001,.001,black)
    for j,row in enumerate(['C0.0=','M123+','M456-','C789x','M%M+/']):
        for i,ch in enumerate(row):
            u=(i-2)*.021
            v=-.063+j*.0176
            tint=red27 if i==0 and j==0 else tile if i==0 or j==4 else cream
            key(u,v,.023,.018,.014,.009,tint)
            if ch=='.':
                key(u,v,.028,.001,.001,.001,ink)
            else:
                for tri in type27(ch):
                    face([(x+u+a*.0045,y+v+b*.006,base+.028) for a,b in tri],paper27 if tint!=cream else ink)


patina27=(86,77,69)
for k,front in enumerate((7.1,7.4,7.1)):
    reception27(front,k)
    finish(66+k,'Front office time and paperwork %d'%k)


# Irregular buried stones and a compact forest floor cluster. Local Z is height.
scatter=Random(41818)
for k in range(3):
    n=32+2*k
    rim=[]
    for i in range(n):
        t=tau*i/n
        radius=1+.082*sin(4*t+k)+.062*cos(3*t-k)+scatter.uniform(-.033,.033)
        rim.append((cos(t)*radius,sin(t)*radius))
    last=None
    for level,(h,w) in enumerate([(-1,.69),(-.16,1.02),(.07,1.04),(.31,.99),(.51,.94),(.68,.86),(.81,.73),(.94,.55),(1,.21)]):
        row=[((x*w+.14*h*sin(k+1))*1.18+scatter.uniform(-.041,.041),y*w*.91+.066*sin(5*x+h*4),h+.092*x+.055*y*cos(k*2)+scatter.uniform(-.041,.041)) for x,y in rim]
        if last:
            for i in range(n):
                v=scatter.randint(105,117) if level>1 else 80
                face([last[i-1],last[i],row[i],row[i-1]],(v+7,v+2,v-7))
        else: face(row[::-1],(62,55,51))
        last=row
    face(last,(136,137,123))
    finish(69+k,'Forest cover granite '+str(k),.87)

for j in range(7):
    a=tau*j/7+scatter.uniform(-.29,.29)
    def root(t):
        turn=a+.21*sin(t*4+j)
        return V(((.1+t*.91)*cos(turn),(.1+t*.91)*sin(turn),.21*(1-t)**3-.275*t*t))
    for step in range(6):
        t=step/6
        beam(root(t),root(t+1/6),.087*(1-.92*t),(49+2*j,39,27),7)
        if step==3:
            beam(root(t),root(t)+V((.4*sin(a),-.4*cos(a),-.15)),.032,(69,51,35),5)
finish(72,'Flared lateral roots',.94)

for j in range(8):
    a=tau*j/8
    length=scatter.uniform(.25,.61)
    def stem(t):
        return V((cos(a)*length*t,sin(a)*length*t,-.052+length*(1.84*t-1.59*t*t)))
    for h in range(9):
        t=h/9
        mid=stem(t)
        beam(mid,stem(t+1/9),.005,(93,118,53),4)
        if h<2: continue
        for side in (-1,1):
            end=mid+V((-sin(a)*side,cos(a)*side,.13))*(1-t)*.117
            face([mid,stem(t+.065),end+stem(t+.08)-mid],(61+6*h,85+7*h,34+2*h))
for j in range(37):
    a=scatter.random()*tau
    p=V((scatter.uniform(-.71,.71),scatter.uniform(-.69,.69),scatter.uniform(.005,.029)))
    if j%5==0:
        beam(p+V((0,0,-.04)),p+V((.3*cos(a),.3*sin(a),.019)),.009,(90,67,42),4)
    elif j%4==0:
        oval(*p,.047,.035,.041,(119,104,87),5)
    else:
        u=V((cos(a),sin(a),.14))*.083
        v=V((-sin(a),cos(a),-.18))*.035
        for sign in (-1,1):
            face([p-u,p+sign*v,p+u],scatter.choice([(144,93,43),(105,67,33),(169,121,65),(87,73,35)]))
finish(73,'Fern and broken litter')

if '--' in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()),compress=True)

# Near field blades bend along curved arcs and narrow toward the tip.
botany=Random(48021)
for blade in range(26):
    angle=blade*2.4
    along=V((cos(angle),sin(angle),0))
    root=along*botany.uniform(0,.14)
    side=V((-along.y,along.x,0))
    h=botany.uniform(.095,.36)
    droop=botany.uniform(.18,.92)
    width=botany.uniform(.003,.009)
    tint=botany.choice([(69,92,34),(92,108,42),(64,85,38),(118,102,55)])
    for k in range(6):
        t=k/5
        mid=root+along*h*(t*.19+droop*t*t)+side*h*.11*sin(t*3+blade)+V((0,0,h*t*(1-.75*droop*t*t)))
        edge=side*width*(1-.97*t*t)
        if k:
            col=tuple(int(v*(.45+.55*t)) for v in tint)
            face([left,right,mid+edge,mid-edge],col)
        left,right=mid-edge,mid+edge
finish(74,'Bent understory grasses',.93)

# Fine secondary branches in world metres. The near renderer sizes them to each tree.
def branch_fan(seed):
    rand=Random(3349+seed*409)
    pick=rand.uniform
    angle=pick(0,tau)
    for j in range([6,8,5,7][seed]):
        angle+=pick(1.36,3.55)
        d=V((cos(angle),sin(angle),0))
        side=V((-d.y,d.x,0))
        start=V((0,0,pick(2.25,2.76)+.36*j))
        reach=pick(1.04,2.39)
        lift=pick(.34,1.57)
        sag=pick(-.23,.33)
        def limb(t):
            return start+d*reach*t+side*(.21*sin(5*t)+.06*sin(9*t))+V((0,0,lift*t+sag*sin(pi*t)))
        for i in range(6):
            beam(limb(i/6),limb((i+1)/6),.038-.006*i,(68,51,36),5)
        for k in range(rand.randint(5,9)):
            t=pick(.27,1)
            base=limb(t)
            tip=base+side*pick(.26,.79)*(-1 if k%2 else 1)+d*pick(.14,.52)+V((0,0,pick(-.13,.65)))
            elbow=base.lerp(tip,.54)+d*pick(-.14,.15)
            beam(base,elbow,.013,(65,46,29),4)
            for m in range(2):
                end=tip if not m else elbow+d*pick(.13,.47)+V((0,0,pick(.05,.33)))
                beam(elbow,end,.006,(67,48,34),3)
                az=pick(0,tau)
                for l in range(rand.randint(6,11)):
                    az+=pick(1.9,3.3)
                    origin=elbow.lerp(end,pick(.03,1))
                    blade=V((cos(az),sin(az),pick(-.6,.68)))*pick(.102,.219)
                    w=V((-blade.y,blade.x,blade.length*pick(-.79,.79)))*pick(.215,.37)
                    middle=origin+blade*.57+V((0,0,pick(.009,.046)))
                    tone=rand.choice([(44,73,27),(63,91,29),(86,111,36),(70,102,40),(109,123,47)])
                    face([origin,middle-w,origin+blade,middle+w],tone)
branch_fan(0)
finish(75,'Intermediate branch fans',.9,indexed=True)
# Thin hanging fabrics with a small sag, rolled edges and irregular tension.
for panel in (-1,0,1):
    def silk(j,k):
        u=j/40
        v=k/16
        ripple=.0038*sin(34*u+panel+.33*v)+.0022*sin(57*u+.6*v)
        return (panel*1.61+(u-.5)*1.421,1.551+.013*(2*u-1)**6+ripple*sin(pi*v),
                1.49+(v-.5)*1.386-.003*sin(u*pi))
    for j in range(40):
        for k in range(16):
            face([silk(j,k),silk(j+1,k),silk(j+1,k+1),silk(j,k+1)],(255,255,255))
finish(76,'Samseonggak silk paintings',1)
# Nine branching habits, in the normalized frame of the leaf clusters.
sprays=[]
for variant in range(9):
    tips=[]
    tree_rng=Random(90511+variant*947)
    pick=tree_rng.uniform
    def branch_ring(points,radii,sides):
        old=None
        for i,p in enumerate(points):
            axis=(points[min(i+1,len(points)-1)]-points[max(i-1,0)]).normalized()
            if i==0: lateral=axis.orthogonal().normalized()
            cross=axis.cross(lateral).normalized()
            lateral=cross.cross(axis).normalized()
            edge=[p+(cos(tau*j/sides)*lateral+sin(tau*j/sides)*cross)*radii[i]*pick(.94,1.06) for j in range(sides)]
            if old:connect(old,edge,(168,155,136))
            old=edge
        face(old,(115,101,83))
    offset=V((pick(-.052,.052),pick(-.046,.046),0))
    def core(t):
        return V((.013*sin(9*t)*t,.012*sin(14*t)*t,t))+offset*t*t
    stem=[-.04,0,.064,.208,.32,.42,.52,.64,.77,.89]
    branch_ring([core(t) for t in stem],[.031,.028,.021,.017,.015,.013,.011,.008,.004,.001],9)
    count=[6,8,5,7,9,6,8,5,7][variant]
    low=[.295,.38,.43,.28,.405,.345,.36,.435,.32][variant]
    az=pick(0,tau)
    for j in range(count):
        az+=pick(1.21,3.93)
        h=low+(.748-low)*(j+pick(.02,.87))/count
        start=core(h)
        vec=V((cos(az),sin(az),0))
        side=V((-vec.y,vec.x,0))
        span=pick(.141,.33)*(.97-.43*h)
        lift=pick(.16,.31)*(1.18-.62*h)
        drift=pick(-.058,.058)
        sag=pick(-.042,.034)
        pts=[start]
        for k in range(1,6):
            t=k/5
            pts.append(start+vec*(span*t**.82)+side*(drift*sin(t*4)+pick(-.009,.009))+V((0,0,lift*t+sag*sin(5*t)+pick(-.011,.011))))
        r=pick(.0068,.0113)*(1.18-.66*h)
        branch_ring(pts,[r,r*.85,r*.67,r*.48,r*.28,.00065],6)
        tips.append(pts[-1])
        for k in range(2,tree_rng.randint(3,5)):
            turn=side*pick(.045,.111)*(-1 if k%2 else 1)
            end=pts[k]+turn+vec*pick(.01,.066)+V((0,0,pick(.024,.117)))
            tips.append(end)
            branch_ring([pts[k],pts[k].lerp(end,.49)+vec*.017,end],[r*.41,r*.25,.0005],4)
    sprays.append(tips)
    finish(77+variant,'Summer branching habit '+str(variant),1,indexed=True)
# Each terminal fan shares the trunk instance matrix and bends with it.
for variant,tips in enumerate(sprays):
    fan=Random(7049+variant)
    for tip in tips:
        angle=fan.uniform(0,tau)
        for j in range(fan.randint(8,14)):
            angle+=fan.uniform(1.7,3)
            axis=V((cos(angle),sin(angle),fan.uniform(-.66,.89)))*fan.uniform(.022,.049)
            width=V((-axis.y,axis.x,axis.length*fan.uniform(-.68,.68)))*.26
            mid=tip+axis*.57+V((0,0,fan.uniform(.002,.009)))
            tint=fan.randint(107,155)
            face([tip,mid-width,tip+axis,mid+width],(tint,tint+26,tint-39))
    finish(86+variant,'Terminal leaves '+str(variant),1,indexed=True)
for j in range(1,4):
    branch_fan(j)
    finish(94+j,'Forked oak spray '+str(j),.9,indexed=True)
out=repo/'unity/Assets/Valley/Resources/HwayangSites.valleymesh'
out.write_bytes(gzip.compress(bundle,mtime=0))
