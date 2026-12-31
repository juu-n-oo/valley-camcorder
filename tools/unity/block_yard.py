"""Common-space props in the two yards, based on the field footage.
All addresses, names and logotypes are invented. Each assembly uses a
stable semantic key so a hit affects only this object, not all instances.
"""
from block_shell import *
from block_lettering import sign_ko
from block_paving import game_y
from block_spatial import footprint, collision, ground_box
MINT=(6,'448174')
RUBBER=(0,'32383b')
WHITE=(6,'d9d9d0')
LAMP=(13,'fce9ba')
INK=(0,'1d3455')
PINE=(0,'96643e')
prototypes={}
# Preserve the original hit group keys when the number of road sectors
# ahead of the furniture changes. Both render and collision use these.
first_item=None
def cast(key,family,x,z,yaw=0,solids=(),bank='metal',up=0,eyes=134,scale=1):
    a=(x,game_y(x,z)+up,z)
    global first_item
    if first_item is None:first_item=len(pieces)
    tag=f'{family}/{395+len(pieces)-first_item}'
    place(key,a,yaw,style=95,kind=family,group=tag,limit=eyes,scale=(scale,scale,scale))
    for box in solids:
        cx,cy,cz,w,h,d=box[:6]
        angles=box[6] if len(box)>6 else 0
        at=tr((cx*scale,cy*scale,cz*scale),a,yaw)
        solid(at,(w*scale,h*scale,d*scale),bank,yaw+angles,tag,family)
def pole(p,c,start,end,r=.018,n=7):
    p.rod(c,start,end,r,n=n)
def ribbon(p,c,seq,r=.018,n=7):
    for a,b in zip(seq[:-1],seq[1:]):p.rod(c,a,b,r,n=n,cap=False)
def nut(p,c,x,y,z,diameter=.012):
    p.rod(c,(x,y,z-.016),(x,y,z),diameter,n=6)
def ring(p,c,x,y,z,r,bar,n=18,ax=0):
    pts=[]
    for j in range(n+1):
        a=j*2*pi/n
        u=r*cos(a);v=r*sin(a)
        pts.append([(x+u,y+v,z),(x,y+u,z+v),(x+u,y,z+v)][ax])
    ribbon(p,c,pts,bar,n=5)
def poster(p,u,v,z,w,h,tone='ece6ce'):
    p.plate(tone,u,v,z,w,h)
    p.plate('923d29',u-w*.059,v+h*.32,z+.002,w*.668,h*.127)
    for j in range(4):p.plate('343633',u,v+h*(.104-.112*j),z+.003,w*(.565+.17*(j%3)),h*.042)
def kiosk(key,cap,red):
    p=Painted(key)
    brick=(9,'94513f') if red else (11,'a9a596')
    # Keep the threshold level at +94 mm. A deeper continuous plinth,
    # rather than a cuboid floating on its uphill corner, closes the slope.
    p.box((0,'787567'),0,-.148,0,4.15,.484,3.38)
    p.box(brick,0,.576,0,3.86,1.018,3.1)
    # Open the room at sill height. No second solid cuboid behind the
    # glass. A shadowed ceiling, desk, service hatch and stool stay inside.
    p.box((0,'cfcabc'),0,2.469,0,3.795,.095,3.044)
    p.box((0,'9a8266'),.262,1.212,.931,2.01,.069,.655)
    p.box((6,'b0aa99'),.946,1.142,.914,.612,.192,.602)
    p.box((6,'464846'),.231,1.472,1.059,.412,.415,.372)
    p.box((0,'152325'),.231,1.496,.866,.373,.292,.022)
    p.box((0,'89664b'),.849,1.215,-1.121,1.44,.241,.648)
    p.box((10,'d2c9b0'),.876,1.347,-1.091,.28,.027,.358)
    p.box((0,'46554e'),-.651,1.332,.02,.591,.113,.595)
    for x in (-.88,-.42):
        for z in (-.187,.224):p.box((6,'686967'),x,1.173,z,.048,.274,.048)
    p.box((0,'a39c8b'),0,1.106,0,4,.088,3.194)
    for side,span,depth in [(0,3.86,1.55),(1,3.1,1.93),(2,3.86,1.55),(3,3.1,1.93)]:
        p.frame((0,0,0),side*90)
        for c in [-1,1]:p.box(brick,c*(span*.5-.11),1.832,depth-.105,.21,1.482,.21)
        w=(span-.385)/4
        for k in range(4):
            x=w*(k-1.5)
            if side==0 and k==0:
                p.box((6,'ced4cb'),x,1.229,depth+.084,w,2.306,.183)
                p.plate((3,'638487'),x,1.707,depth+.179,w-.105,1.116)
                p.plate((6,'77837f'),x,.609,depth+.178,w-.109,.911)
                pole(p,RAIL,(x+.329,.94,depth+.223),(x+.329,1.269,depth+.223))
                p.box((7,'c4c0af'),x,.056,depth+.39,1.11,.207,.567)
            else:
                p.box((6,'747771'),x,2.406,depth+.009,w,.04,.065)
                p.box(WHITE,x-w*.5,1.799,depth+.011,.047,1.35,.064)
                p.box(WHITE,x,2.15,depth+.018,w,.039,.063)
                if side==0 and k in (2,3):poster(p,x,1.554,depth+.021,.255,.387)
            p.box(RAIL,x,1.162,depth+.033,w,.059,.109)
        p.box((6,'71807b'),0,2.442,depth+.029,span,.072,.083)
    p.frame()
    p.box((0,'ddd5bf'),0,2.594,0,4.298,.263,3.566)
    p.box(MINT,0,2.74,0,4.556,.061,3.832)
    p.box((0,'263b4e'),0,2.594,1.791,1.952,.245,.049)
    sign_ko(p,'경 비 실',PALE,0,2.587,1.82,.177)
    for s in (-1,1):
        for k in range(8):
            f=(k+.5)/8
            p.box((6,cap),0,2.746+f*.657,s*1.87*(1-f),4.543-f*1.78,.104,.267)
        p.box(WHITE,2.159*s,2.53,0,.113,.14,3.731)
    p.rod(WHITE,(-1.386,3.428,0),(1.386,3.428,0),.071,n=9)
    p.rod(RAIL,(1.655,2.84,-1.455),(1.655,4.275,-1.455),.018,n=6)
    p.box((5,'acaea1'),1.037,.584,1.817,.926,.643,.399)
    p.box(BLACK,1.037,.22,1.812,.937,.096,.406)
    p.box((5,'a1a59b'),1.037,.582,2.021,.83,.602,.029,8)
    p.box(LAMP,-1.284,2.309,1.816,.32,.07,.096)
    p.box((6,'913736'),1.59,.736,1.684,.244,.429,.227)
def benches():
    for k,tone in enumerate(['875c3c','744734','ad8457']):
        p=Painted('seat'+str(k))
        iron=[(6,'25574d'),(6,'2c363f'),(6,'585850')][k]
        for x in [-.703,.703]:
            for z in [-.179,.179]:
                p.box(iron,x,-.042,z,.097,.298,.134)
                pole(p,iron,(x,.042,z),(x,.409,z*.93),.026)
            p.box(iron,x,.39,0,.096,.065,.548)
            if k<2:
                pole(p,iron,(x,.33,-.185),(x,.883,-.329),.034)
                ribbon(p,iron,[(x,.78,-.29),(x,.639,-.18),(x,.639,.17),(x,.595,.221),(x,.394,.224)],.023)
        for j in range(5):
            p.box((0,shade(tone,.92+.07*(j%3))),0,.449,j*.094-.181,1.871,.05,.083)
        if k<2:
            for j in range(3):
                z=-.193-j*.031;y=.572+j*.119
                p.box((0,shade(tone,.943+j*.033)),0,y,z,1.872,.108,.052)
                for s in (-1,1):nut(p,BLACK,s*.702,y,z+.033)
    p=Painted("table")
    for x in (-.716,.716):
        for s in (-1,1):pole(p,PINE,(x,-.055,s*.65),(x,.687,-s*.302),.058)
        p.box(PINE,x,.358,0,.118,.122,1.724)
    for j in range(6):
        p.box((0,shade('845c41',.913+.048*(j%4))),0,.745,j*.125-.312,1.91,.071,.114)
    for s in (-1,1):
        for j in [-1,1]:p.box(PINE,0,.45,s*.738+j*.069,1.91,.063,.123)
    p=Painted("platform")
    for x in (-1,1):
        for z in (-1,1):p.box(PINE,x,.171,z*.822,.138,.52,.158)
        p.box(PINE,x,.346,0,.166,.126,2.08)
    for i in range(15):p.box((0,shade('906749',.91+i%4*.058)),0,.442,.135*i-.945,2.37,.067,.126)

def furniture():
    benches()
    kiosk("guard1",'367868',True)
    kiosk("guard2",'394d63',False)
    p=Painted('lamp')
    pole(p,BLACK,(0,-.14,0),(0,.22,0),.127,10)
    pole(p,RAIL,(0,.177,0),(0,.93,0),.087,9)
    p.rod(RAIL,(0,.77,0),(0,5.81,0),.071,.048,n=8)
    for h in (.09,.31,.872,2.333,5.638):pole(p,BLACK,(0,h,0),(0,h+.067,0),.091 if h<1 else .068)
    p.box(BLACK,0,.58,.076,.072,.284,.049)
    for u in [-1,1]:nut(p,RAIL,0,.58+u*.11,.117)
    ribbon(p,RAIL,[(0,5.23,0),(0,5.74,.052),(0,5.99,.14),(0,6.148,.31),(0,6.236,.64),(0,6.236,1.21)],.053,n=8)
    pole(p,RAIL,(0,5.442,0),(0,6.21,.983),.021)
    p.box((6,'9daba7'),0,6.205,1.383,.414,.135,.785)
    p.box((6,'484f51'),0,6.142,1.409,.411,.056,.584)
    p.box((3,'d3dacb'),0,6.097,1.431,.348,.076,.503)
    p=Painted('lock')
    for s in (-1,1):
        pole(p,RAIL,(s*.51,-.075,0),(s*.51,.71,0),.032)
        pole(p,BLACK,(s*.51,.074,0),(s*.51,.151,0),.047)
    ribbon(p,RAIL,[(-.51,.703,0),(-.476,.77,0),(-.396,.815,0),(.411,.815,0),(.49,.769,0),(.51,.699,0)],.032)
    for s in (-1,1):pole(p,(6,'e4ae30'),(s*.51,.56,0),(s*.51,.644,0),.037,8)
    p=Painted('post')
    pole(p,BLACK,(0,-.196,0),(0,.7,0),.077,10)
    for y in [.38,.52]:pole(p,(6,'ffbe28'),(0,y,0),(0,y+.089,0),.078,10)
    p.rod(RAIL,(0,.695,0),(0,.746,0),.079,.056,n=10)
    p=Painted('rail')
    for x in [-1.1,1.1]:
        pole(p,BLACK,(x,-.24,0),(x,.057,0),.056)
        pole(p,MINT,(x,0,0),(x,1.108,0),.041)
        pole(p,RAIL,(x,1.107,0),(x,1.163,0),.048)
    for y in [.209,.841]:
        pole(p,MINT,(-1.1,y,0),(1.1,y,0),.021)
    for i in range(1,11):
        x=-1.1+i*.2
        pole(p,RAIL,(x,.21,0),(x,.833,0),.011,5)
    ribbon(p,MINT,[(x*.215,.919+.135*cos(x*.27),0) for x in range(-5,6)],.027)
    p=Painted('dome')
    pole(p,(6,'c56528'),(0,-.119,0),(0,2.343,0),.049,10)
    pole(p,BLACK,(0,0,0),(0,.355,0),.071,10)
    pole(p,RAIL,(0,2.232,-.035),(0,2.336,.129),.037)
    p.rod((6,'c44c24'),(0,2.386,.063),(0,2.386,.187),.296,.428,n=24)
    ring(p,(6,'dd6729'),0,2.386,.198,.401,.028,n=24)
    for j in range(4):
        r=j*.093;s=(j+1)*.093
        for m in range(24):
            def bulb(rad,idx):
                a=idx*pi/12
                return (rad*cos(a),2.386+rad*sin(a),.32-.829*rad*rad)
            face=[bulb(r,m),bulb(s,m),bulb(s,m+1)]
            if j>0:face.append(bulb(r,m+1))
            p.face(face,(50,'9da9af'))
    p=Painted('notice')
    for s in (-1,1):pole(p,MINT,(s*.93,-.1,0),(s*.93,2.1,0),.041)
    p.box(MINT,0,1.302,0,1.917,1.431,.113)
    p.plate('dcd7ba',0,1.27,.06,1.785,1.232)
    for i in range(6):
        poster(p,-.731+i*.286,1.57-.06*(i%2),.062,.256,.401)
        if i not in [2,3]:poster(p,-.731+i*.286,.973,.062,.256,.372,'c5cbb5')
    p.box(MINT,0,2.16,0,2.116,.054,.519)
    p.plate(INK,0,2.018,.093,1.31,.213)
    sign_ko(p,'주민 게시판',PALE,0,2.026,.098,.15)
    p=Painted('estatePlan')
    for s in (-1,1):p.box((9,'91543b'),s*1.209,1.14,0,.211,2.453,.246)
    p.box(INK,0,1.393,0,2.314,1.676,.13)
    p.plate('d1d0b0',0,1.252,.068,2.184,1.303)
    sign_ko(p,'단지 안내도',PALE,0,2.065,.075,.166)
    for i,(x,z,w,d,h,yaw,*rest) in enumerate(HOUSES):
        a=(x+45)*.0057;b=1.213+(z-111)*.00391
        p.plate('94754e' if i<12 else '82635a',a,b,.071,w*.0046 if yaw%180==0 else .045,.038 if yaw%180==0 else w*.00229)
    p=Painted('vending')
    p.box((6,'b9382a'),0,.946,0,.966,1.768,.728)
    p.plate((1,'4e6366'),0,1.317,.366,.871,.842)
    for j in range(3):
        h=1.625-j*.275
        p.box(WHITE,0,h-.122,.378,.882,.047,.046)
        for i in range(8):
            x=(i-3.5)*.1018
            col=(6,['a92b2e','c29236','e0b650','397059','c8b596','438e9b'][(i+j)%6])
            pole(p,col,(x,h-.098,.402),(x,h+.079,.402),.039,7)
            nut(p,LAMP,x,h-.123,.42,.014)
    p.box(BLACK,.287,.645,.373,.221,.344,.062)
    p.box(RAIL,.287,.731,.411,.137,.039,.033)
    p.box(BLACK,-.061,.274,.37,.753,.228,.028)
    sign_ko(p,'음료',PALE,-.187,.674,.367,.154)
    for s in (-1,1):p.box(BLACK,s*.353,.047,0,.128,.141,.594)
    p=Painted('phone')
    p.box((7,'87827a'),0,.039,0,.94,.189,.926)
    for s in (-1,1):
        for t in (-1,1):p.box(MINT,s*.429,1.173,t*.403,.056,2.277,.062)
        p.box((1,'708381'),s*.43,1.154,0,.028,1.855,.764)
    p.box((2,'526f71'),0,1.154,-.412,.8,1.855,.033)
    p.box(MINT,0,2.264,0,1.01,.253,.99)
    sign_ko(p,'공중전화',PALE,0,2.272,.497,.161)
    p.box(RAIL,0,1.438,-.255,.388,.523,.247)
    p.box(BLACK,0,1.512,-.129,.212,.117,.016)
    for i in range(12):p.box(WHITE,.03+i%3*.042,1.432-i//3*.042,-.123,.031,.027,.034)
    ribbon(p,INK,[(-.133,1.254,-.044),(-.133,1.31,-.083),(-.133,1.562,-.083),(-.133,1.61,-.051)],.033)
    ribbon(p,BLACK,[(-.124,1.265,-.03),(-.144,1.133,-.017),(-.11,.855,.011),(-.073,.803,.002),(-.035,1.217,-.139)],.008,n=5)
    p.box(RAIL,0,1.089,-.217,.731,.042,.313)

def vestibules():
    # Storage lockers, parcels and tied recyclables sit in the recess,
    # away from the plane of the passage and the turnabout.
    for i in range(3):
        p=Painted('bin'+str(i))
        hull=['3d7f5f','4f7761','467682'][i]
        skirt='34493f'
        for x in [-.257,.257]:
            for z in [-.223,.223]:p.rod(RUBBER,(x-.039,.084,z),(x+.039,.084,z),.08,n=10)
        p.box(hull,0,.536,0,.65,.769,.644)
        p.box(skirt,0,.934,0,.68,.053,.681)
        cover='e0873e' if i!=0 else shade(hull,1.14)
        p.box((6,cover),0,.977,0,.709,.065,.711)
        for s in (-1,1):
            pole(p,BLACK,(.126*s,1.014,-.089),(.126*s,1.076,-.089),.021)
            p.box(skirt,s*.254,.848,-.351,.035,.113,.108)
        pole(p,(6,skirt),(-.126,1.081,-.089),(.126,1.081,-.089),.024)
        p.box(hull,0,1.018,-.084,.29,.042,.248)
        pole(p,BLACK,(-.272,.87,-.383),(.272,.87,-.383))
        p.plate((0,'d9dcd1'),0,.613,.325,.536,.192)
        sign_ko(p,['종이','유리','재활용'][i],INK,0,.616,.329,.125)
        for j in (-1,1):p.box(shade(hull,.82),j*.315,.572,.317,.031,.641,.038)
    p=Painted("sort")
    for x in [-1.84,0,1.84]:
        for z in [-.701,.71]:pole(p,MINT,(x,-.201,z),(x,2.209,z),.038)
    p.box((6,'367859'),0,1.011,-.742,3.736,1.934,.076)
    def curve(t,u):
        return (u,2.047+.49*sin(pi*t/12),-.94*cos(pi*t/12))
    for j in range(12):
        outer=[curve(j,-1.965),curve(j+1,-1.965),curve(j+1,1.965),curve(j,1.965)]
        p.face(outer,(6,shade('509573',1-.11*cos(pi*j/12))))
        p.face(outer[::-1],(6,'306e56'))
    for i in range(-2,3):
        u=.966*i
        ribbon(p,RAIL,[curve(t,u) for t in range(13)],.023,6)
        p.box(RAIL,u,1.024,-.765,.046,2.12,.054)
        if abs(i)==2:
            p.box((6,'418264'),u,1.444,0,.029,1.168,1.554)
            for t in range(12):
                a=[(u,2.03,0),curve(t,u),curve(t+1,u)]
                p.face(a,(6,'509073'))
                p.face(a[::-1],(6,'377552'))
            p.box(RAIL,u,2.047,0,.042,.045,1.873)
            p.box(RAIL,u,2.296,0,.04,.51,.038)
    for t in (0,6,12):pole(p,RAIL,curve(t,-1.96),curve(t,1.96),.026)
    p.box(WHITE,0,1.859,.779,3.729,.333,.059)
    sign_ko(p,'분리수거장',MINT,0,1.856,.813,.207)
    for u in (-1.768,1.768):nut(p,RAIL,u,1.855,.827,.023)
    for j in range(4):
        p.box((0,shade('938160',.86+j*.045)),1.326,.151+.226*j,-.106,.582,.221,.533)
        p.box((0,'d2b686'),1.326,.151+.226*j,.159,.057,.225,.013)
    p=Painted("shed")
    p.box((12,'97a19a'),0,1.101,0,3.454,2.479,2.34)
    p.box((6,'2f584f'),0,2.389,0,3.735,.142,2.617)
    for s in [-1,1]:
        p.box((12,'42625f'),s*.613,1.068,1.192,1.195,2.112,.041)
        pole(p,RAIL,(s*.092,.863,1.253),(s*.092,1.06,1.253),.019)
        p.plate((3,'529197'),s*1.443,1.49,1.176,.302,.61)
    p.plate(WHITE,0,2.179,1.251,1.246,.242)
    sign_ko(p,'관리사무소',INK,0,2.177,1.259,.167)
    from block_cyclepark import covers
    covers()
    p=Painted('shade')
    for a in (-1,1):
        for b in (-1,1):p.box(PINE,a*1.489,1.203,b*1.365,.153,2.863,.157)
    for s in (-1,1):
        p.box((0,'653d2d'),s*1.474,2.442,0,.211,.232,3.672)
        p.box((0,'764a32'),0,2.645,s*1.36,3.686,.189,.196)
        for j in range(7):
            p.box((6,'456857'),0,2.629+j*.095,s*(1.852-j*.269),4.164,.136,.315)
        p.box(PINE,s*1.23,.453,0,.229,.106,2.437)
        for c in (-1,1):p.box(PINE,s*1.23,.199,c*.926,.092,.438,.091)
    pole(p,MINT,(-2.127,3.312,0),(2.127,3.312,0),.101,n=8)
    from block_planter import plant_bowl
    plant_bowl()
    p=Painted('cloth')
    for x in [-2.47,2.47]:pole(p,RAIL,(x,-.12,0),(x,3.681,0),.041)
    for s in (-1,1):
        p.frame((0,0,0),0 if s==1 else 180)
        p.plate((0,'e5dcbf'),0,3.05,.033,4.97,.731)
        p.plate((0,'2c6149'),0,2.745,.034,4.93,.063)
        sign_ko(p,'어린이 보호  서행',(0,'27456d'),0,3.098,.043,.354)

def arrange():
    furniture()
    vestibules()
    # Leave the stop from unlit pedestrian path to the hall open.
    for i,(x,z,a) in enumerate([(-105,10,5),(-165,123,170),(16,175,200),(118,18,263),
                                (-22,241,279),(-22,134,181),(-94,213,180)]):
        hut(x,z,a,i)
    for i,(x,z,turn) in enumerate([(17,163,69),(14,139,176),(-14,170,104),(61,60,270),
                    (54,81,187),(56,81,187),(45,205,123),(79,241,93),(-112,258,85),(-97,259,169),
                    (-44,119,152),(-42,119,156),(-38,110,315),(-32,102,37),(-58,236,39),
                    (-185,88,151),(-189,88,181),(-119,110,296),(-119,63,121),
                    (-109,66,89),(-165,76,90),(-110,243,43)]):
        cast('seat'+str(i%3),'Bench',x,z,turn,[(0,.328,0,1.866,.37,.522)]+
             ([] if i%3==2 else [(0,.667,-.245,1.857,.46,.092)]),'wood')
    for x,z,a in [(-189,84,26),(-193,81,104),(58,8,93)]:
        cast('table','Picnic',x,z,a,[(0,.393,0,1.8,.719,.78),(0,.371,.747,1.87,.155,.266),
                                     (0,.371,-.747,1.87,.155,.266)],'wood')
    cast('platform','Platform',60,79,0,[(0,.258,0,2.36,.438,2.03)],'wood')
    for x,z,a in [(56,85,0),(-111,246,0),(-168,78,180),(-39,105,2)]:
        boxes=[(1.475*s,1.3,1.36*t,.162,2.647,.171) for t in [-1,1] for s in [-1,1]]
        boxes.extend([(s*1.225,.297,0,.248,.398,2.438) for s in (-1,1)])
        boxes.append((0,2.722,0,4.162,.288,3.91))
        cast('shade','Rest',x,z,a,boxes,'wood',eyes=210)
    for x,z,a in [(12,132,-90),(16,196,180),(12,69,90),(81,197,110),
            (102,133,90),(-119,238,90),(-103,70,-89),(-140,119,0),(-160,133,180),(-31,35,193)]:
        recycling(x,z,a)
    cast("shed","Office",-113,116,180,[(0,1.134,0,3.47,2.431,2.36)],'outdoorStone')
    for j,(x,z,a) in enumerate([(-114.79,55.23,270),(-146,91,-164),(-87,231,0),(33,204,155),(78,110,92),
                        (16,151,270),(48,74,0),(74,244,175)]):
        sockets=[(0,.442,-.499,4.316,.656,.646),(0,2.263,0,4.528,.31,1.964)]
        sockets.extend((s*2.153,1.109,t,.066,1.997,.066) for s in (-1,1) for t in (-.807,.854))
        sockets.append((0,1.106,-.851,.066,1.997,.066))
        cast('coveredRack' if j in (0,2) else 'rack','CycleRack',x,z,a,sockets)
    for x,z,a in [(44,9,190),(-190,87,187),(-166,95,84)]:
        cast('vending','Drinks',x,z,a,[(0,.949,0,.973,1.788,.755)])
        u=tr((1.296,0,.027),(x,0,z),a)
        cast('phone','Call',u[0],u[2],a,[(0,1.149,0,.911,2.376,.886)])
    for key,x,z,az in [('estatePlan',13,173,168),('estatePlan',-101,11,-11),('notice',29,125,207),
                      ('notice',85,55,143),('notice',-177,127,200),('notice',-35,236,-11),('notice',68,207,14)]:
        cast(key,'Board',x,z,az,[(0,1.321,0,2.54 if key=='estatePlan' else 1.928,1.911,.183)])
    for x,z,a in [(15,23,0),(-105,28,180),(-32,177,0),(-189,111,113)]:
        cast('cloth','Banner',x,z,a,[(s*2.47,1.749,0,.086,3.78,.087) for s in [-1,1]])
    for x,z in [(-155,105),(-157,105),(-171,103),(-171,101),(44,12),(62,10),(64,10),(68,11),
                (16,73),(17,79),(38,79),(39,65),(15,142),(14,141),(-103,142),(-90,229)]:
        # Four crossing chords follow the circular lip, leaving the square
        # corners clear. The stems do not stop a shot or a walking soldier.
        cast('tub','Planter',x,z,0,[(0,.19,0,1.07,.442,.43,t) for t in range(0,180,45)],
             'outdoorStone',eyes=83)
    # Keep the face on the bisector of two approach lanes. Recover the
    # actual curb centre from the same two-metre cell as the paving.
    from block_paving import corner
    for cx,cz,a in [(-78,26,-135),(-68,116,45),(-130,206,135),(-68,230,135),(8,108,-45),
                    (62,40,45),(70,160,-45),(210,182,45),(52,114,-135),(-178,198,45)]:
        sx=-1 if a>0 else 1
        sz=-1 if abs(a)<90 else 1
        if corner(cx+sx,cz+sz)!=(cx+2*sx,cz+2*sz,sx,sz):
            raise ValueError(('missing curb for mirror',cx,cz))
        x,z=cx+sx*1.17,cz+sz*1.17
        # Preserve the curved silhouette even for shots by the rim.
        cap=[(0,1.129,0,.102,2.398,.102)]
        for j in range(-3,4):
            y=j*.118
            depth=.32-.829*y*y
            radius=(.424**2-y*y)**.5
            cap.append((0,2.386+y,(depth+.073)*.5,radius*2,.118,depth-.073))
        cast('dome','Mirror',x,z,a,cap)
    for sx,sz,count,dx,dz,yaw in [(-93,46,5,0,2.2,90),(-59,74,5,0,2.2,90),(-152,88,6,-2.2,0,0),
                       (-57,143,8,0,2.2,90),(116.48,236,2,2.34,0,0),(123.93,236,2,2.34,0,0),(51.7,57,5,2.2,0,0),(51,174,6,2.2,0,0)]:
        for j in range(count):
            cast('rail','Fence',sx+j*dx,sz+j*dz,yaw,[(0,.557,0,2.196,1.092,.083)])
    for x,z,a in [(13,139,0),(-21,173,90),(-125,112,180),(-122,112,180),(76,241,0)]:
        cast('lock','Bollard',x,z,a,[(0,.41,0,1.047,.803,.084)])
    for x,z in [(42,11),(48,11),(54,11),(59,10),(-44,117),(-48,116),(-199,88),(-196,88),(-119,80),(-117,80)]:
        cast('post','Bollard',x,z,0,[(0,.385,0,.157,.768,.157)])
    for x,z,a in [(-202,4,90),(-192,58,-68),(-199,120,-80),(-201,193,255),
                   (-142,15,0),(-138,75,-90),(-155,171,77),(-157,193,166),
                   (-92,33,248),(-106,114,-97),(-91,145,272),(-88,194,222),(-93,249,135),
                   (-71,19,28),(-58,65,-94),(-69,109,94),(-59,146,265),(-70,188,120),(-58,226,276),
                   (-35,251,0),(31,255,2),(85,236,88),(100,201,262),(89,159,79),(86,102,85),
                   (98,57,267),(100,5,281),(65,50,0),(62,97,-9),(45,117,0),(45,175,172),
                   (48,208,2),(4,232,247),(12,180,276),(12,147,263),(10,105,267),
                   (16,81,271),(15,42,277),(21,19,183),(-31,55,15),(-30,119,0),(-38,140,-1),
                   *((x,z,k) for x,k in ((96,88),(120,268),(153,91),(177,268),(204,90)) for z in (21,58,95,140,168,211,246))]:
        if x==120 and z==246:x=113.29
        cast('lamp','Streetlight',x,z,a,[(0,2.828,0,.166,5.993,.166)],eyes=226)

# Move whole assemblies together, including their low-detail shells and all
# gameplay colliders. The footprints also reserve space for the trees and cars.
def hut(x,z,a,i):
    blockers=[(0,.56,0,3.89,1.168,3.135),(0,2.581,0,4.296,.346,3.561),
              (-1.294,1.744,1.622,.869,1.363,.216)]
    blockers.extend((u*1.824,1.811,v*1.436,.214,1.417,.218) for u in (-1,1) for v in (-1,1))
    cast('guard1' if i%3!=2 else 'guard2','Booth',x,z,a,blockers,'outdoorStone',eyes=285)

def recycling(x,z,a):
    cast('sort','Sorting',x,z,a,[(0,1,-.73,3.738,2,.087),(0,1.856,.777,3.729,.339,.064),
                                  (0,2.089,0,3.927,.203,1.88),
                                  (0,2.314,0,3.927,.262,1.421),(0,2.488,0,3.927,.132,.719),
                                  (-1.932,1.446,0,.057,1.159,1.561),(1.932,1.446,0,.057,1.159,1.561),
                                (1.3,.49,-.116,.595,.926,.573)])
    for j in range(3):
        v=tr((-1.35+j*.86,0,.017+.124*(j%2)),(x,0,z),a)
        cast('bin'+str(j),'Bin',v[0],v[2],a+3*j,[(0,.56,0,.674,.901,.683)],'plastic',eyes=109)

def service_pads():
    # Append these groups last, retaining the existing furniture IDs.
    hut(-70.91,174,90,0)
    recycling(-70,166,90)

def park_benches():
    for i,x in enumerate([-149,-117,-98,-55.35,-28,-7,21,54,78,105,132,155,182,203]):
        z=walk_bend(x)-1.91
        turn=-math.degrees(math.atan2(walk_bend(x+1)-walk_bend(x-1),2))
        cast('seat'+str(i%2),'Bench',x,z,turn,[(0,.328,0,1.866,.37,.522),
             (0,.667,-.245,1.857,.46,.092)],'wood')

def vacancy():
    lots=[footprint(x,z,w+.45,d+.45,yaw) for x,z,w,d,n,yaw,*_ in HOUSES]
    lots.extend(footprint((l+r)*.5,(a+b)*.5,r-l+1.4,b-a+1.1) for l,r,a,b in OPENINGS)
    lots.extend(footprint((l+r)*.5,(a+b)*.5,r-l,b-a) for l,r,a,b in ROADS+DOOR_WALKS)
    lots.extend(footprint(x,z,3.6,3.6) for _,_,_,x,z,*_ in SITES)
    lots.extend(footprint(x,z,1.04,1.04) for t,x,z,*_ in STOPS if t not in (1370,1741))
    for t in storeys:
        x,_,z=t['at']
        gx,_,gz=tr(t['gate'],t['at'],t['yaw'])
        lots.append(footprint(gx,gz,3.41,4.4,t['yaw']))
    for item in volumes:
        x,y,z=item['at']
        base,half=ground_box(item)
        # Projecting porches, annexes and arcade columns extend past HOUSES.
        if item['kind']=='Bump' or y+half<grade_at(x,z)+.19 or y-half>grade_at(x,z)+2.52:continue
        lots.append(base)
    return lots
def group_box(item):
    return ground_box(item)[0]
def yard_pass(build=arrange):
    avoid=vacancy()
    start=len(pieces);index=len(volumes)
    build()
    rows=[]
    related={'Sorting':'Bin','Drinks':'Call'}
    for e in pieces[start:]:
        if not rows or e['kind']!=related.get(rows[-1][0]['kind']):rows.append([])
        rows[-1].append(e)
    colliders=defaultdict(list)
    for v in volumes[index:]:
        if v['group']:colliders[v['group']].append(v)
    moved=0
    for row in rows:
        root=row[0]
        boxes=[v for e in row for v in colliders[e['group']]]
        spots=[group_box(v) for v in boxes]
        x,y,z=root['at']
        # Test every oriented solid, including the outer barrels of a
        # recycling station. A clear pivot alone leaves lanes blocked.
        if root['kind']=='Banner':spots.append(footprint(x,z,5.02,.1,root['yaw']))
        margin=.06 if root['kind']=='Fence' else .125
        neighbourhood=[k for k in avoid if abs(k[0]-x)<k[2]+k[3]+27 and abs(k[1]-z)<k[2]+k[3]+27]
        dx=dz=0
        for i in range(1530):
            s=math.sqrt(i)*.521
            dx=s*cos(i*2.399963);dz=s*sin(i*2.399963)
            if root['kind'] in ('Booth','Bin','Sorting','CycleRack','Office','Drinks'):
                half={'Booth':2.07,'Bin':.37,'Sorting':1.94,
                      'CycleRack':2.31,'Office':1.79,'Drinks':.51}[root['kind']]
                origin=game_y(x+dx,z+dz)
                # Wider bases have a buried box footing. Do not require
                # a 4m slab to be as level as a 0.7m mobile refuse bin.
                clearance={'Booth':.237,'Office':.152,'Sorting':.206,
                           'CycleRack':.087}.get(root['kind'],.069)
                if any(abs(game_y(x+dx+u*half,z+dz+v*half)-origin)>clearance
                       for u,v in ((1,1),(1,-1),(-1,1),(-1,-1))):continue
            if any(collision((l+dx,h+dz,*k),a,margin) for l,h,*k in spots for a in neighbourhood):continue
            break
        else:raise ValueError(('no room',root['model'],x,z))
        if i and root['kind']=='Mirror':
            raise ValueError(('corner reserved for mirror',x,z))
        if i:moved+=1
        # Each child shape must follow its mesh by a rigid translation.
        # Sampling grade separately at opposite ends skews the collision.
        for model in row:
            x0,_,z0=model['at']
            shift=game_y(x0+dx,z0+dz)-game_y(x0,z0)
            for item in [model,*colliders[model['group']]]:
                xx,yy,zz=item['at']
                item['at']=xyz(xx+dx,yy+shift,zz+dz)
        avoid.extend(group_box(a) for a in boxes)
    print('Court',len(rows),'assemblies, adjusted',moved,'to preserve access')
