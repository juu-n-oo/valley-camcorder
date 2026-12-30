"""The school-zone rail, concrete line supports and aproned south avenue.
The recording at 11:26-11:42 shows timber-coloured steel posts, four narrow
pipes with a bronze collar, curved corner, school sign, old pole and cables.
No streetscape image, address or real utility specification is embedded.
"""
from block_shell import *
from block_paving import game_y
from block_lettering import sign_ko

GUNMETAL=(6,'464440')
SILVER=(6,'babcb2')
PINE=(6,'4d5347')
DARK=(6,'343b37')

def rail():
    # Local runs consist of individually destructible sections, each
    # owning both end sockets. Do not block pedestrians or weld spans
    # together with a solid invisible panel.
    z=-5.574
    for i,(start,count) in enumerate([(-116.4,5),(-100.5,4),(-48.7,2),(-41.4,6),(-27.1,3),
                                      (-18.4,3),(23.1,5),(33.6,4),(88.4,6)]):
        for j in range(count):
            x=start+1.914*j
            o=Vector((x,game_y(x,z),z))
            tag=f'Kerb/{i}/{j}'
            p=Painted(f'SouthRail_{i}_{j}')
            def pt(u,h):
                return Vector((u,game_y(x+u,z)-o.y+h,0))
            def pipe(u,h,v,t,r,c):
                a=pt(u,h);b=pt(v,t);d=b-a
                p.rod(c,a,b,r,n=8)
                pitch=-math.degrees(math.atan2(d.y,abs(d.x)))
                solid(o+(a+b)*.5,(r*2,r*2,d.length),'metal',90,tag,'Guide',pitch)
            for u in ([0,1.914] if j==count-1 else [0]):
                pipe(u,-.046,u,.944,.047,GUNMETAL)
                for h,t,r,c in [(0,.068,.092,GUNMETAL),(.786,.822,.061,(6,'b59052')),
                                (.931,.997,.054,GUNMETAL),(.99,1.016,.032,(6,'d4be84'))]:
                    p.rod(c,pt(u,h),pt(u,t),r,n=10)
            for h in (.194,.422,.651,.906):
                pipe(0,h,1.914,h,.023 if h>.8 else .016,SILVER)
            place(p.name,o,style=95,kind='Guide',group=tag,limit=158)

def crossing():
    p=Painted('SchoolPath')
    # The low sign faces the approaching driver on the carriageway.
    p.rod(SILVER,(0,-.182,0),(0,4.09,0),.065,n=10)
    p.rod(GUNMETAL,(0,-.16,0),(0,.332,0),.108,n=10)
    for y in (3.022,3.706):
        p.rod(SILVER,(0,y,0),(2.849,y,0),.038,n=8)
        p.rod(GUNMETAL,(0,y-.052,0),(0,y+.052,0),.088,n=10)
    p.box((6,'766e57'),1.83,3.37,.079,2.454,1.006,.098)
    p.plate((6,'d89543'),1.83,3.37,.134,2.386,.94)
    ink=(6,'493627')
    sign_ko(p,'어린이보호구역',ink,1.564,3.54,.14,.224,1.119)
    p.face([(2.498,3.124,.142),(2.942,3.124,.142),(2.722,3.634,.142)],(6,'2f5481'))
    for u,k in [(2.659,.91),(2.782,.714)]:
        def stroke(a,b,c,d,w=.016):
            p.rod((6,'f5e6bc'),(u+a*k,3.162+b*k,.155),(u+c*k,3.162+d*k,.155),w*k,n=6)
        stroke(0,.164,0,.082,.021)
        stroke(0,.164,0,.192,.023)
        for s in (-1,1):
            stroke(0,.096,s*.062,0)
            stroke(0,.14,s*.051,.089)
    for y in (3.138,3.268):
        for x,w in [(1.17,.567),(1.912,.748)]:
            p.plate(ink,x,y,.142,w,.026)
    for i,(x,z,a) in enumerate([(-70,-4.89,90),(118,-4.772,90)]):
        o=(x,game_y(x,z),z)
        tag=f'School/{i}'
        place(p.name,o,a,95,kind='Board',group=tag,limit=182)
        solid(tr((0,1.925,0),o,a),(.132,4.35,.132),'metal',a,tag,'Board')
        solid(tr((1.83,3.37,.08),o,a),(2.45,1,.101),'metal',a,tag,'Board')

def overhead():
    # Decorative services by the reading passage. Four-wire catenary
    # terminates at both supports. No wire is part of foot collision.
    p=Painted("RoadMast")
    for i in range(7):
        a=i*1.393-.273;b=a+1.393
        p.rod((7,'969587'),(0,a,0),(0,b,0),.198-.007*a,.198-.007*b,12)
    for h in (1.995,3.64,6.624,7.744,8.414,8.92):
        p.rod((6,'79786c'),(0,h,0),(0,h+.06,0),.212-.007*h,n=12)
    for side in (-1,1):
        for i in range(5):
            h=4.21+i*.73+side*.17
            p.rod((6,'625c55'),(0,h,.115*side),(0,h,.32*side),.016,n=5)
        # Dark ceramic rim, painted metal can and rounded cap.
        z=.451*side
        p.box(PINE,0,7.083,.336*side,.204,.128,.51)
        p.rod((6,'8d9484'),(0,7.14,z),(0,7.862,z),.217,n=12)
        p.rod(PINE,(0,7.14,z),(0,7.188,z),.221,n=12)
        p.rod((6,'b0a994'),(0,7.867,z),(0,7.93,z),.238,.188,12)
        for n in range(4):
            p.rod(DARK,(0,7.924+.042*n,z),(0,7.971+.042*n,z),.079,.047,9)
    for h,r in [(8.904,.778),(6.624,.363)]:
        p.box(GUNMETAL,0,h,0,.09,.087,r*2+.148)
        for s in (-1,1):
            p.rod(GUNMETAL,(0,h-.461,0),(0,h,s*r*.88),.02,n=6)
            for i in range(3):
                y=h+.04+i*.046
                p.rod((6,'918571'),(0,y,r*s),(0,y+.046,r*s),.074,.042,8)
    p.box(SILVER,.184,2.191,0,.082,.461,.273)
    p.plate((6,'c29844'),.183,2.194,.14,.084,.326)
    # Keep collectors and the canopy off the curb and well clear of the
    # upper landings. Wires run in a narrow band on the road side.
    z=-4.751
    ends=[]
    for i,x in enumerate((-119.35,-73.51,-42.97,-20.107,15.6,53.488,92.549,124.133,157.082)):
        tag=f'Pole/{i}'
        o=Vector((x,game_y(x,z),z))
        place(p.name,o,style=95,group=tag,kind='Utility',limit=289)
        for k in range(3):
            d=.38-.036*k
            solid(o+Vector((0,1.541+k*3.16,0)),(d,3.16,d),'outdoorStone',0,tag,'Utility')
        ends.append((o,tag))
    for i,((a,first),(b,last)) in enumerate(zip(ends,ends[1:])):
        m=(a+b)*.5
        span=Painted(f'SouthFeed_{i}')
        for h,r,k in [(9.071,.778,.056),(6.792,.363,.036)]:
            for s in (-1,1):
                for j in range(13):
                    t=j/12
                    deflect=(b.x-a.x)*k*t*(1-t)
                    v=a.lerp(b,t)-m+Vector((0,h-deflect,r*s))
                    if j>0:span.rod(DARK,prev,v,.011 if h>8 else .019,n=5,cap=False)
                    prev=v
        place(span.name,m,style=95,kind="CableRun",group=first+'|'+last,limit=196)

def school_surface():
    # At 11:35 the driver sees two elongated thirties, warning script and
    # a worn anti-skid strip. Project each stroke separately on the road
    # crown. The two outer lines and lane divider still belong to boulevard.
    from block_walk import deckface
    p=Painted('SlowApproach')
    place(p.name,style=95,kind='Paint',limit=137)
    dye=(0,'dedacb')
    r=random.Random(695)
    # -X traffic has its right shoulder along +Z.
    for m in range(7):
        for j in range(6):
            x=-99.74+m*.82
            z=-13.68+j*1.216
            deckface(p,[(x,z),(x+.82,z),(x+.82,z+1.216),(x,z+1.216)],
                     (17,shade('865758',r.uniform(.968,1.035))),.014)
    def squircle(cx,cz,r,width,straight,height):
        # Draw a stadium with parallel sides. All caps stay under one
        # painted strip and the road lane retains its original width.
        t=[(j*pi/12,straight) for j in range(13)]
        t+=[(pi+j*pi/12,-straight) for j in range(13)]
        for j,(angle,off) in enumerate(t):
            b,d=t[(j+1)%len(t)]
            def vertex(a,y,t):return cx-(y+t*sin(a))*height,cz+t*cos(a)
            if abs(off-d)<.01:
                deckface(p,[vertex(angle,off,r),vertex(b,d,r),
                            vertex(b,d,r-width),vertex(angle,off,r-width)],dye,.035)
            else:
                z=cz+r*cos(angle)
                for n in range(4):
                    x=cx+straight*height*(n*.5-1)
                    x2=x+.5*straight*height
                    z2=z-width*cos(angle)
                    deckface(p,[(x,z),(x,z2),(x2,z2),(x2,z)],dye,.035)
    for middle in (-11.962,-8.036):
        squircle(-91.09,middle,1.349,.101,.622,1.207)
        squircle(-91.09,middle+.461,.396,.171,.217,2.713)
        # Rounded, condensed numeral three with a flat top and open side.
        for side in (-1,1):
            def at(j,rad):
                t=pi*(.97-1.492*j/19)
                return -91.09-side*(.779+rad*sin(t)*1.735),middle-.527+rad*cos(t)
            for j in range(19):
                deckface(p,[at(j,.465),at(j+1,.465),at(j+1,.278),at(j,.278)],dye,.035)
        class Paint:
            @staticmethod
            def face(points,tone):
                deckface(p,[(-96.012-y*2.15,middle-x) for x,y,_ in points],tone,.037)
        sign_ko(Paint(),'천천히',dye,0,0,0,1.012,1.068)
    class Sign:
        @staticmethod
        def face(points,tone):
            deckface(p,[(-98.704-y*2.01,-10-x) for x,y,_ in points],tone,.035)
    sign_ko(Sign(),'어린이보호구역',dye,0,0,0,.951,1.061)

def frontage():
    school_surface()
    rail()
    crossing()
    overhead()
