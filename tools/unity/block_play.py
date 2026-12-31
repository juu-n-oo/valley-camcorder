"""Field equipment, two painted slide complexes and free-standing toys.
Summer interpretation of 05:12-06:02, 06:53 and the western court.
"""
from block_yard import *
RED=(0,'bb3333')
BLUE=(0,'245496')
LEMON=(0,'f4ab32')
FERN=(0,'23805a')
ROPE=(6,'898a84')
def dome(p,c,x,y,z,w,h,n=8):
    for j in range(n):
        def node(k,height):
            a=(k+.5)*pi*2/n
            r=w*(1-height*.983)
            return (x+r*cos(a),y+h*height,z+r*sin(a))
        p.face([node(j,0),node(j,1),node(j+1,1),node(j+1,0)],c)
        p.face([node(j,0),node(j+1,0),node(j+1,1),node(j,1)],c)
        pole(p,c,node(j,0),node(j+1,0),.037)
        pole(p,c,node(j,0),node(j,1),.022)
    pole(p,c,(x,y+h-.019,z),(x,y+h+.098,z),.073,9)
def runway(p,c,x,y,z,w,h,L,wide=False):
    # Continuous double-sided bed, raised rounded lips at the outside and
    # low rolled ridge between the two lanes of the yellow slide.
    def course(t):
        return -h*(t-(.672/(2*pi))*sin(t*2*pi))
    seq=[(-1,.11),(-1,.19),(-.925,.232),(-.855,.172),(-.817,.024),(-.729,0)]
    if wide:seq.extend([(-.18,0),(-.081,.033),(0,.074),(.081,.033),(.18,0)])
    seq.extend([(-a,b) for a,b in reversed(seq[:6])])
    for i in range(17):
        def ring_at(t):
            a=t/17
            return [(x+s*w,y+course(a)+v,z+L*a) for s,v in seq]
        a=ring_at(i);b=ring_at(i+1)
        for j in range(len(a)-1):
            p.face([a[j],b[j],b[j+1],a[j+1]],c)
        # Return underside and finish the exposed flared edges.
        for j in (0,-1):
            side=-1 if j==0 else 1
            under=(x+side*w*.96,y+course(i/17)-.064,z+L*i/17)
            end=(x+side*w*.96,y+course((i+1)/17)-.064,z+L*(i+1)/17)
            face=[under,end,b[j],a[j]]
            p.face(face if j==0 else face[::-1],c)
        def flat(k,s):return (x+s*w*.96,y+course(k/17)-.064,z+L*k/17)
        p.face([flat(i,-1),flat(i,1),flat(i+1,1),flat(i+1,-1)],c)
    for j in range(len(b)-1):
        p.face([(b[j][0],y-h-.062,z+L),(b[j+1][0],y-h-.062,z+L),b[j+1],b[j]],c)
    for v in [-1,1]:pole(p,RAIL,(x+v*w*.768,-.14,z+L-.329),(x+v*w*.768,y-h,z+L-.329),.036)
def gym(key,colour,height):
    p=Painted(key)
    shapeset=[]
    for j,x in enumerate([-1.776,1.776]):
        for s in (-1,1):
            for u in (-1,1):
                start=(x+.709*s,-.246,.671*u)
                pole(p,BLUE if j else RED,start,(start[0],height+1.789,start[2]),.053,9)
                shapeset.append((start[0],(height+1.75)*.5,start[2],.104,height+1.9,.106))
                pole(p,BLACK,(start[0],.039,start[2]),(start[0],.188,start[2]),.069)
        dome(p,RED if j else colour,x,height+1.675,0,1.271,.832,4 if j else 8)
        p.box((6,'535251'),x,height-.061,0,1.462,.122,1.363)
        shapeset.append((x,height-.057,0,1.452,.112,1.37))
        for i in range(10):p.box((0,'76604d'),x,height+.009,i*.128-.57,1.342,.017,.107,1)
        side=-1 if not j else 1
        for h in [.139,.891]:
            pole(p,colour,(x+.684*side,height+h,-.676),(x+.684*side,height+h,.676),.032)
        for k in range(7):
            pole(p,colour,(x+.684*side,height+.159,-.504+k*.165),
                        (x+.684*side,height+.883,-.504+k*.165),.016,5)
        shapeset.append((x+.684*side,height+.478,0,.029,.771,1.313))
        for u in (-1,1):
            pole(p,RAIL,(x-.65,height+1.296,u*.672),(x+.65,height+1.296,u*.672),.026)
    runway(p,LEMON,-1.776,height,.66,.708,height-.218,3.29,True)
    runway(p,FERN,1.776,height,.66,.524,height-.204,2.747)
    for j in range(8):
        f=(j+1)/8
        p.box(BLACK,-1.776,f*height-.065,-2.856+2*f,1.147,.134,.269)
        shapeset.append((-1.776,f*height-.107,-2.856+2*f,1.15,.216,.26))
    for v in [-1,1]:
        for h in [.024,.417,.768]:
            pole(p,RAIL,(-1.776+v*.572,h+.055,-2.779),(-1.776+v*.572,height+h,-.72),.024,n=6)
        for a in [.051,.51,.94]:
            pole(p,RAIL,(-1.776+v*.573,a*height,-2.779+a*2.059),(-1.776+v*.573,a*height+.81,-2.779+a*2.059),.022)
    for i in range(8):
        x=-1.12+i*.28
        tint=[BLUE,LEMON,RED][i//3]
        p.rod(tint,(x,height+.539,0),(x+.28,height+.539,0),.552,n=14,cap=False)
        p.rod((0,'534a44'),(x+.28,height+.539,0),(x,height+.539,0),.526,n=14,cap=False)
        if i in [0,3,6,7]:
            ring(p,WHITE,x,height+.539,0,.554,.032,n=14,ax=1)
    ring(p,WHITE,1.113,height+.539,0,.554,.032,n=14,ax=1)
    for i in range(8):
        a=pi*i/4
        pos=(0,height+.539+.537*cos(a),.537*sin(a))
        shapeset.append((*pos,2.19,.073,.391)) if i%4==0 else shapeset.append((*pos,2.19,.373,.066)) if i%2==0 else shapeset.append((*pos,2.19,.185,.185))
    return shapeset
def play_cast():
    for x,z,a,h,col,key in [(54,64,182,1.406,RED,'twoSlides'),(-105,243,157,1.257,LEMON,'slidesSmall')]:
        shapes=gym(key,col,h)
        cast(key,'Climber',x,z,a,shapes,'metal',eyes=217)
        for w,xc,L,foot in [(.708,-1.776,3.29,.218),(.524,1.776,2.747,.204)]:
            for i in range(5):
                def curve(t):return h-(h-foot)*(t-.672*sin(t*2*pi)/(2*pi))
                y0=curve(i/5);y1=curve((i+1)/5)
                at=tr((xc,(y0+y1)*.5-.088,.66+(i+.5)*L*.2),(x,game_y(x,z),z),a)
                solid(at,(w*1.98,.188,math.hypot(L*.2,y0-y1)+.026),'plastic',a,
                      pieces[-1]['group'],'Climber',math.degrees(math.atan2(y0-y1,.2*L)))

    p=Painted("swing")
    boxes=[]
    for s in [-1,1]:
        for t in [-1,1]:
            pole(p,BLUE,(s*1.969,-.16,t*.929),(s*1.969,2.551,.0),.056)
        boxes.append((s*1.969,1.268,0,.12,2.581,1.522))
        pole(p,BLUE,(s*1.969,1.015,-.55),(s*1.969,1.015,.55),.034)
    pole(p,RED,(-2.128,2.53,0),(2.128,2.53,0),.067)
    for s in [-.921,.921]:
        p.box(RUBBER,s,.453,0,.546,.066,.22)
        boxes.append((s,.457,0,.547,.083,.221))
        for u in [-.237,.237]:
            pole(p,ROPE,(s+u,.453,0),(s+u*1.41,2.508,0),.009,5)
            nut(p,ROPE,s+u,.454,.116)
            for k in [1,2,3,4,5]:ring(p,ROPE,s+u*(1+.41*k/42),.473+.047*k,0,.022,.005,6,ax=k%2)
            pole(p,BLACK,(s+u*1.41-.051,2.53,0),(s+u*1.41+.051,2.53,0),.081)
    for x,z,yaw in [(59,71,97),(-108,254,86),(-169,84,202)]:
        cast("swing","Swing",x,z,yaw,boxes,eyes=146)
    p=Painted("see")
    for u in [-.153,.153]:
        p.box(BLUE,0,.321,u,.219,.833,.085)
        nut(p,RAIL,0,.656,u+.069,.087)
    pole(p,RED,(-1.687,.251,0),(1.687,1.04,0),.082,n=9)
    for s in [-1,1]:
        a=.647+s*.331
        p.box(LEMON,1.434*s,a+.09,0,.492,.064,.373)
        t=1.129*s
        pole(p,BLUE,(t,.644+s*.253,0),(t,.976+s*.253,0),.027)
        pole(p,BLUE,(t,.976+s*.253,-.172),(t,.976+s*.253,.172),.021)
        ring(p,BLACK,1.464*s,.016,0,.205,.066,n=14)
    cast("see","Seesaw",55,73,12,[(s*1.081,.62+s*.249,0,1.077,.391,.34) for s in [-1,0,1]])
    cast("see","Seesaw",-166,85,100,[(s*1.081,.62+s*.249,0,1.077,.391,.34) for s in [-1,0,1]])
    p=Painted('monkey')
    for s in [-1,1]:
        pole(p,BLUE,(1.41*s,-.144,0),(1.41*s,1.846,0),.047)
        pole(p,BLUE,(1.41*s,-.144,.93),(1.41*s,1.846,.93),.047)
        for k in range(6):
            pole(p,RED,(1.41*s,.27+.306*k,0),(1.41*s,.27+.306*k,.93),.02)
    for j in range(9):
        pole(p,LEMON,(-1.086+j*.271,1.8,0),(-1.086+j*.271,1.8,.93),.02)
    for j in [0,.93]:pole(p,BLUE,(-1.41,1.8,j),(1.41,1.8,j),.032)
    cast('monkey','Bars',54,76,-11,[(-1.41,.837,.47,.11,1.966,.975),
        (1.41,.837,.47,.11,1.966,.975),(0,1.805,.47,2.86,.082,.97)])
    p=Painted('parallel')
    for s in [-1,0,1]:
        pole(p,BLUE,(s*1.41,-.138,0),(s*1.41,1.835-.579*max(0,s),0),.044)
        if s<1:pole(p,RAIL,(s*1.41,1.21-s*.553,0),((s+1)*1.41,1.21-s*.553,0),.018)
    cast('parallel','Bars',-97,248,79,[(s*1.41,.86,0,.095,1.85,.1) for s in [-1,0,1]])
    p=Painted("goal")
    p.box(BLUE,0,1.619,0,.132,3.59,.153)
    p.box(BLUE,0,.177,0,.237,.67,.241)
    pole(p,BLUE,(0,2.739,0),(0,3.249,.973),.052)
    p.box(BLUE,0,3.378,.56,.106,.126,1.31)
    p.box(WHITE,0,3.377,1.254,1.892,1.168,.067)
    for x,y,w,h in [(0,3.442,.61,.037),(0,3.011,.61,.035),(-.29,3.221,.034,.425),(.29,3.221,.034,.425)]:
        p.plate(RED,x,y,1.292,w,h)
    p.box(RED,0,3.007,1.389,.17,.068,.24)
    ring(p,RED,0,3.028,1.713,.234,.017,n=20,ax=2)
    for j in range(12):
        def q(r,a,y):return (r*cos(a),y,1.713+r*sin(a))
        a=pi*j/6
        for s in [-1,1]:pole(p,WHITE,q(.234,a,3.029),q(.139,a+s*.81,2.684),.004,4)
    for x,z,az in [(-78,220,270),(-78,248,270)]:
        cast("goal","Basketball",x,z,az,[(0,1.702,0,.161,3.466,.184),(0,3.377,1.254,1.891,1.168,.076)])

def round_body(p,c,x,y,z,d,n=10):
    for i in range(n):
        for j in range(6):
            def v(u,t):
                a=2*pi*u/n;b=pi*t/6-pi/2
                return (x+d*cos(a)*cos(b),y+d*sin(b),z+d*sin(a)*cos(b))
            f=[v(i,j),v(i,j+1)]
            if j<5:f.append(v(i+1,j+1))
            if j>0:f.append(v(i+1,j))
            p.face(f,c)
def personal():
    for k in range(3):
        p=Painted('spare'+str(k))
        col=[BLUE,RED,FERN][k]
        # Parked riders' short wheelbases and swept frames differ from adult road bicycles.
        for x in (-.396,.396):
            ring(p,RUBBER,x,.226,0,.203,.027,n=20)
            ring(p,LEMON,x,.226,0,.182,.009,n=18)
            for j in range(8):
                a=j*pi/4
                pole(p,RAIL,(x,.226,-.009),(x+.179*sin(a),.226+.179*cos(a),0),.002,4)
            pole(p,BLACK,(x,.226,-.053),(x,.226,.053),.029)
        for u in [-.031,.031]:
            pole(p,col,(-.396,.226,u),(-.071,.192,u))
            pole(p,col,(-.396,.226,u),(-.137,.437,u),.011)
            ribbon(p,col,[(.396,.226,u),(.307,.427,u),(.22,.68,u)])
            pole(p,col,(-.396,.226,u),(-.419,.735,u),.009)
        ribbon(p,col,[(-.119,.348,0),(.008,.328,0),(.167,.391,0),(.26,.511,0)],.023)
        pole(p,col,(-.071,.192,0),(-.172,.582,0))
        p.box(RED if k!=1 else BLUE,-.221,.576,0,.334,.086,.136)
        p.box(RUBBER,-.221,.617,0,.323,.028,.133)
        p.box(LEMON,-.215,.621,0,.052,.031,.137)
        p.box(LEMON,-.237,.239,.066,.409,.139,.027)
        for u in [-1,1]:
            ribbon(p,col,[(.22,.654,0),(.202,.703,u*.119),(.133,.76,u*.211)])
            pole(p,BLACK,(.131,.76,u*.214),(.07,.76,u*.213),.017)
            pole(p,BLACK,(-.076,.206,u*.071),(-.06,.206+.108*u,u*.071),.008)
            p.box(BLACK,-.06,.206+.108*u,u*.106,.054,.021,.062)
        p.box([BLUE,FERN,RED][k],.351,.558,0,.14,.141,.257)
        p.plate('f6e7bf',.358,.564,.131,.079,.038)
    p=Painted("trike")
    ring(p,RUBBER,.273,.137,0,.111,.029)
    pole(p,RED,(.273,.137,0),(.196,.475,0))
    pole(p,BLACK,(.196,.472,-.147),(.196,.472,.147),.018)
    pole(p,BLUE,(-.155,.101,0),(.209,.328,0),.031)
    pole(p,RED,(-.155,.103,-.16),(-.155,.103,.16),.021)
    for u in [-1,1]:
        pole(p,RUBBER,(-.155,.1,u*.093),(-.155,.1,u*.14),.092,10)
        pole(p,RED,(-.155,.1,u*.132),(-.155,.1,u*.157),.065,10)
    p.box(LEMON,-.09,.221,0,.185,.058,.196)
    p.box(LEMON,-.187,.283,0,.039,.176,.189)
    p=Painted("skate")
    p.box(FERN,-.018,.102,0,.182,.091,.098)
    p.box(WHITE,-.078,.146,0,.117,.167,.091)
    p.box(RED,-.076,.212,0,.126,.038,.108)
    for i in range(4):pole(p,BLUE,(i*.062-.111,.033,-.021),(i*.062-.111,.033,.021),.031)
    for i in range(3):pole(p,WHITE,(i*.028-.002,.15,-.045),(i*.028-.002,.15,.045),.004)
    p=Painted('ball')
    round_body(p,(0,'bd6428'),0,.115,0,.113,16)
    for a in range(3):ring(p,RUBBER,0,.115,0,.113,.0033,n=22,ax=a)
    p=Painted('cart')
    p.box(RED,0,.071,0,.256,.087,.146)
    p.box(LEMON,-.073,.154,0,.08,.098,.131)
    for s in [-1,1]:
        for t in [-1,1]:pole(p,RUBBER,(s*.088,.039,t*.061),(s*.088,.039,t*.092),.041,9)
    for i,(x,z,t) in enumerate([(15,151,80),(-100.6,56,83),(-145.042,93.81,87),(36.3,203,145),
              (52,78,-10),(14,175,97),(-166,105,176),(-98,245,70),(12,173,-83)]):
        cast('spare'+str(i%3),'Stored',x,z,t,[(0,.309,0,1.026,.536,.113)],eyes=101)
    for x,z,t,key,w,h,d in [(58,77,33,'trike',.516,.299,.29),(56,68,131,'cart',.23,.153,.146),
                             (57,76,-30,'skate',.198,.182,.114),(57.29,76.13,-24,'skate',.198,.182,.114),
                             (59,66,0,'ball',.173,.178,.171),(-172,83,0,'ball',.173,.178,.171)]:
        cast(key,'Toy',x,z,t,[(0,h*.5+.026,0,w,h,d)],'plastic',eyes=69)
