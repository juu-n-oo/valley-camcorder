"""Street approaches and courtyard furniture from the May street panoramas.
Crosswalks, trees and paint align to the same road edges as player physics.
The glazing and light colours are illustrative. There is no live road traffic.
"""
from block_yard import *
from block_walk import deckface
from block_paving import PARK_ROW, BAYS

def boulevard(stripe,section):
    white='e2dfd4'
    yellow='e5b64d'
    lanes=(-218,-174,-126,-82,-64,-6,66,108,165,216)
    def openline(x,r):
        return x+r<210 and x-r>-212 and all(abs(x-z)>r+4.11 for z in lanes) and all(abs(x-u)>3.15+r for u in (-207.24,-160,-74.52,-53.66,51,115.67,201))
    for i in range(-226,222):
        x=i+.5
        if not openline(x,.52):continue
        for side in (-1,1):
            stripe(x,-14+.166*side,1.0,.124,yellow,.027)
            if side==1 or not any(a<x<b for a,b in BAYS):
                stripe(x,-14+7.659*side,1.0,.106,yellow,.023)
            if i%8<3 and (side<0 or not -100<x<-94):stripe(x,-14+3.96*side,1.0,.129,white,.023)
    for a,b in BAYS:
        for u in range(a,b,6):
            stripe(u+3,-22.065,5.72,.069,white,.023)
            stripe(u+3,-23.767,5.73,.079,white,.023)
            stripe(u+.139,-22.943,.071,1.827,white,.023)
        stripe(b-.139,-22.943,.071,1.827,white,.023)
    for centre in (-218,-64):
        for i in range(-52,-30):
            for s in (-1,1):
                stripe(centre+s*.158,i+.5,.118,1.,yellow,.027)
                if i%7<3:stripe(centre+s*2.98,i+.5,.123,1.,white,.027)
    def arrow(x,z,direction,turn):
        p=section(x,z,'Paint',195)
        def panel(v):
            deckface(p,[(x+u*direction,z-s*direction) for u,s in v],(0,white),.028)
        for i in range(-2,1):
            panel([(i,-.087),(i+.999,-.087),(i+.999,.087),(i,.087)])
        panel([(.794,-.459),(2.265,0),(.794,.459),(1.001,0)])
        if turn:
            panel([(-.796,0),(-.336,.657),(-.177,.541),(-.54,0)])
            panel([(-.61,.595),(.021,1.123),(.041,.279),(-.274,.532)])
    for x in (-196,-143,-102,-39,25,89,140,186):
        for s in (-1,1):
            if not openline(x,2.47):continue
            arrow(x,-14-2.14*s,s,True)
            arrow(x,-14-5.91*s,s,False)

def signal(cross=False):
    p=Painted('ArmCross' if cross else 'ArmStop')
    paint=(6,'656d67'); iron=(6,'3d4649')
    pole(p,paint,(0,-.26,0),(0,6.48,0),.101,12)
    for y,d,r in [(.13,.43,.174),(.45,.064,.147),(2.19,.124,.117),(5.73,.17,.123),(6.18,.19,.12)]:
        pole(p,iron,(0,y-d/2,0),(0,y+d/2,0),r,12)
    p.box(iron,0,1.16,0,.235,.5,.258)
    p.box((6,'babdab'),0,1.15,.131,.182,.41,.014)
    for k in range(4):p.box(iron,0,1.251+.024*k,.14,.109,.012,.009)
    pole(p,paint,(0,5.83,0),(6.23,5.83,0),.067,9)
    pole(p,paint,(0,6.31,0),(3.84,5.834,0),.026,7)
    for x in (4.03,5.167):
        p.box(iron,x,5.618,0,.089,.374,.152)
    p.box(iron,4.598,5.239,0,1.673,.49,.208)
    for k in range(4):
        x=3.994+k*.405
        p.box((6,'262a29'),x,5.243,.103,.395,.41,.067)
        pole(p,(6,'151619'),(x,5.242,.127),(x,5.242,.169),.172,16)
        colours=[(13,'fa4a36') if cross else (1,'622927'),(1,'7b552d'),(1,'234839'),
                 (1,'18372a') if cross else (13,'58d994')]
        pole(p,colours[k],
             (x,5.242,.168),(x,5.242,.18),.143,18)
        for i in range(12):
            a=pi*(i-1)/10;b=pi*i/10
            def visor(a,r):return x+.181*cos(a),5.243+.181*sin(a),.128+r*(.196+.084*sin(a))
            v=[visor(a,0),visor(b,0),visor(b,1),visor(a,1)]
            p.face(v,iron);p.face(v[::-1],iron)
    for z in (-1,1):
        p.box(iron,0,2.684,.17*z,.427,.819,.22)
        for j in (-1,1):
            pole(p,(1,'96352a' if j==1 else '102d28'),(0,2.68+.196*j,.28*z),(0,2.68+.196*j,.293*z),.14,10)

def exhaust():
    # Vented utility well, low hip cap and slatted, recessed openings
    # on all sides (04:50), beside the public deck rather than the ramp.
    p=Painted('VentedPlinth')
    p.box((7,'978780'),0,.052,0,2.45,.536,1.93)
    p.box((7,'ab9386'),0,.369,0,2.307,.139,1.823)
    p.box((6,'363b37'),0,.743,0,2.202,.633,1.702)
    for x in (-1,1):
        for z in (-1,1):
            p.box((7,'ae978d'),x*1.052,.741,z*.788,.199,.734,.225)
    for k in range(4):
        p.frame((0,0,0),90*k)
        z=.879 if k%2==0 else 1.124
        w=1.89 if k%2==0 else 1.34
        p.box((6,'65615b'),0,.751,z,.043,.661,.057)
        for n in range(12):
            y=.439+.054*n
            f=[(-w/2,y,z+.031),(w/2,y,z+.031),(w/2,y+.048,z-.022),(-w/2,y+.048,z-.022)]
            p.face(f,(6,'655f58'));p.face(f[::-1],(6,'35322c'))
    p.frame()
    p.box((7,'b59f90'),0,1.165,0,2.537,.232,2.064)
    p.box((6,'706558'),0,1.3,0,2.577,.057,2.111)
    outer=[(-1.283,-1.047),(-1.283,1.047),(1.283,1.047),(1.283,-1.047)]
    for i,(a,b) in enumerate(outer):
        u,v=outer[(i+1)%4]
        p.face([(a,1.327,b),(u,1.327,v),(u*.153,1.624,v*.063),(a*.153,1.624,b*.063)],(7,'787264'))
        pole(p,(6,'5c5855'),(a,1.331,b),(a*.153,1.633,b*.063),.024)
    p.box((6,'645e56'),0,1.62,0,.425,.032,.154)

def cones():
    # Rubber feet, scuffed orange collars and slack linked safety cord.
    p=Painted('ConePair')
    for x in (-.895,.895):
        p.box((0,'af4822'),x,.038,0,.327,.076,.323)
        for y,h,r in [(.071,.116,.158),(.148,.141,.105),(.273,.315,.068),(.58,.172,.064)]:
            p.rod((0,'db571f'),(x,y,0),(x,y+h,0),r,max(.047,r*.629),n=14)
        for h in (.33,.385,.612,.657):
            pole(p,(6,'e4ddc3'),(x,h,0),(x,h+.039,0),.067 if h<.4 else .065,13)
        ring(p,(6,'c3b285'),x,.771,0,.037,.006,10,2)
    def knot(i):
        t=i/24
        return (1.79*(t-.5),.787-.704*t*(1-t),.022*sin(pi*t))
    for i in range(24):
        pole(p,(0,('352d24' if i%3==0 else 'ecb940')),knot(i),knot(i+1),.012,6)
def roadside():
    signal();signal(True);exhaust();cones()
    avoid=vacancy()
    def available(x,z,yaw,w,d,margin=.18):
        shape=footprint(x,z,w,d,yaw)
        if any(collision(shape,q,margin) for q in avoid):return False
        if road(x,z,max(w,d)*.5) or protected(x,z,2.1):return False
        if any(abs(x-a)<4.1 and l-1<z<u+1 for a,l,u in PARK_ROW):return False
        if any(abs(x-q['at'][0])<w*.5+1.7 and abs(z-q['at'][2])<d*.5+1.7 for q in decor):return False
        return True
    for x,z,a in [(-155,-23.07,270),(46,-4.91,90),(-165,-4.88,90),(56,-23.15,270),
                  (-77.14,-4.94,90),(-55.88,-23.14,270),(100.58,-4.85,90),(116.67,-23.11,270),
                  (-71.26,-25.11,0),(-56.67,-4.82,180),
                  (-225.18,-25.52,0),(-210.82,-4.93,180),(-207.62,-23.28,270),(-225.91,-5.12,90),
                  (206.57,-23.24,270),(207.7,7.92,0),(209.24,83.994,0),(209.24,172.02,0),
                  (-210.98,6.41,180),(-211.14,66.1,180),(-211.13,189.94,180),(-210.96,261.09,180)]:
        if not available(x,z,a,.61,.61):continue
        # West and east branches hold a red phase while the through
        # traffic heads are green. Both are static background fixtures.
        cast('ArmCross' if a in (0,180) and z<0 and min(abs(x+64),abs(x+218))<8 else 'ArmStop','Signal',x,z,a,[(0,3.13,0,.204,6.596,.204),(3.14,5.831,0,6.25,.148,.148),
             (4.59,5.22,0,1.685,.52,.307)],eyes=219)
        avoid.append(footprint(x,z,.74,.74))
    # A compact set of services, along the real paving boundary.
    for x,z,a in [(-17,97,90),(-34,117,90),(11,148,270),(-18,158,90),
                  (17,170,270),(-32,160,0),(10,131,270),(11,108,270)]:
        for step in range(27):
            dx,dz=step%3-1,((step//3)+1)//2*(1 if step//3%2 else -1)
            xx=x+dx;zz=z+dz
            if not available(xx,zz,a,2.67,2.237,.33):continue
            if any(abs(game_y(xx+s,zz+t)-game_y(xx,zz))>.171 for s in (-1,1) for t in (-1,1)):continue
            cast('VentedPlinth','Vent',xx,zz,a,[(0,.544,0,2.3,1.495,1.79),(0,1.22,0,2.59,.237,2.101)],'outdoorStone',eyes=119)
            avoid.append(footprint(xx,zz,2.71,2.296,a));break
    for x,z,a in [(69,37,90),(139,80,0),(-21,109,90),(10,159,90),(-132,93,90),(-75,65,90),
                  (4,184,90),(44,7,0),(-106,70,90),(-122,57,90),(117,230,0),(33,3,90)]:
        for step in range(9):
            xx=x+(.62*(step//3-1));zz=z+1.11*(step%3-1)
            if not available(xx,zz,a,2.11,.379):continue
            if abs(game_y(xx+(a==0)*.895,zz+(a!=0)*.895)-game_y(xx-(a==0)*.895,zz-(a!=0)*.895))>.042:continue
            cast('ConePair','Divider',xx,zz,a,[(s*.895,.358,0,.163,.783,.163) for s in (-1,1)]+
                 [(0,.615,0,1.65,.05,.033)],'plastic',eyes=99)
            avoid.append(footprint(xx,zz,2.114,.382,a));break
    print("CURBSIDE",[(k,sum(e['kind']==k for e in pieces)) for k in ('Signal','Vent','Divider','Guide')])

def fringe(plots):
    # Opposite the estate on the west side, beyond the playable
    # perimeter. The row of shops is limited to short clusters at the
    # corners. Leave room for the western gable ends and shade trees.
    from block_finish import canopy_fold
    names=('분식','손세탁','동네문구','한솔슈퍼','비디오','우리서점','제과점','자전거','만화방',
           '새마을마트','열린약국','한마을안경','명성사진','고기마당')
    upstairs=('보습학원','피아노','주산학원','미술교실','우리체육','태권도','바른영어',
              '이발소','음악교실','독서실','작은치과','노래교실','튼튼소아과')
    palette=('345381','b34530','598571','186779','cb7739','853544','325573','588343','375a69')
    materials=('b5836d','ccbdab','cdc9b9','b6b9ac','a0876e','c5b198')
    locals_=[(-197,23,3),(-174,21,3),(-43,18,2),(184,22,3),(204,15,2)]
    rng=random.Random(1357)
    waryong=[(12,17,2),(34,21,3),(56,19,4),(79,22,4),(117,19,3),(138,17,2),
             (161,18,3),(182,20,4),(211,19,3),(232,17,2),(253,19,3)]
    # Across Songgang-ro the small lots come to the pavement edge.
    # The gaps at alleys line up with the schools and the market.
    songgang=[(8,19,3),(28,18,3),(59,24,3),(83,21,2),(104,19,4),
              (137,19,2),(158,20,3),(181,22,4),(213,18,3),(235,23,2),
              (259,21,3),(284,18,3)]
    for j,(x,w,n) in enumerate(locals_+waryong+songgang):
        turn=90 if j>=len(locals_)+len(waryong) else -90 if j>=len(locals_) else 0
        front=-36.54-rng.uniform(0,1.38)
        d=11.68+rng.uniform(-.94,.78)
        if turn==90:
            front=-230.07-rng.uniform(.12,1.18)
            plots.append((front-d,front+.48,x-w*.5,x+w*.5))
            y=game_y(front,x);pivot=(front,y,x)
        elif turn:
            front=230.62+rng.uniform(-1.14,1.03)
            plots.append((front-.48,front+d,x-w*.5,x+w*.5))
            y=game_y(front,x);pivot=(front,y,x)
        else:
            plots.append((x-w*.5,x+w*.5,front-d,front))
            y=game_y(x,front);pivot=(x,y,front)
        h=n*3.284
        shade0=rng.choice(materials)
        c=(9 if j%3==0 else 7,shade0)
        key=f'RetailBank{j}'
        p=Painted(key);place(key,pivot,turn,style=95,kind='Streetfront')
        trim=Painted(key+'Joinery')
        place(trim.name,pivot,turn,style=95,kind='Streetfront',limit=141)
        p.box(c,0,h*.5-1,-d*.5,w,h+2,d)
        solid(tr((0,h*.5-1,-d*.5),pivot,turn),(w,h+2,d),'outdoorStone',turn,kind='Streetfront')
        if turn==-90 and n==4:
            from block_perimeter import skylight
            skylight(p,trim,h,5.273 if w>20 else 6.72)
        p.box((7,'928774'),0,.251,0,w+.3,.62,.52)
        p.box((7,'d7d6c9'),0,h+.054,-d*.5,w+.211,.166,d+.341)
        p.box((0,'5e736d'),0,h+.147,-d*.5,w-.204,.032,d-.22)
        p.box((7,'aaa69b'),.261*w,h+.98,-d*.61,4.16,2.079,3.57)
        p.box((6,'7c776d'),.261*w,h+2.035,-d*.61,4.54,.123,3.88)
        for side in (-1,1):
            p.box((7,'998774'),side*(w*.5-.149),h*.5,-.116,.585,h+.638,.714)
            p.box(c,side*(w*.5-.122),h+.315,-d*.5,.245,.453,d)
            p.box(c,0,h+.323,-d*.5+side*(d*.5-.11),w,.493,.229)
            pipe=side*(w*.5-.609)
            p.rod((6,'948e83'),(pipe,.044,.188),(pipe,h+.41,.188),.063,n=9)
            for k in range(7):
                trim.box((6,'716a58'),pipe,(k+.45)*h/7,.188,.159,.041,.142)
        count=3 if w<18 else 4
        pitch=(w-1.311)/count
        for f in range(n):
            y0=3.284*f
            p.box((7,'dfd4be'),0,y0+3.099,.086,w+.17,.189,.69)
            for k in range(count):
                tx=(k-(count-1)*.5)*pitch
                p.box(c,tx+pitch*.5-.072,y0+1.494,.074,.147,3.11,.214)
                # A recess with anodised framing, individual curtains and
                # split casements, distinguishable in the oblique views.
                glass=(2,rng.choice(('6d8680','72858a','4b616b','799594','a39e8e','817d72')))
                p.box(glass,tx,y0+1.304,.057,pitch-.33,1.761,.081,11)
                trim.box((7,'ac9f89'),tx,y0+.409,.156,pitch-.142,.096,.316)
                for k0 in range(-2,3):
                    trim.box((6,'524d43'),tx+k0*(pitch-.34)*.25,y0+1.306,.12,.039,1.801,.051,11)
                trim.box((6,'514e46'),tx,y0+1.87,.118,pitch-.324,.041,.058,11)
                span=rng.uniform(.2,.83)
                trim.box((10,rng.choice(('c3b196','a89b85','a5ac9e'))),tx,y0+2.188-.5*span,.105,pitch-.342,span,.012,8)
                if f==0:
                    label=names[(3*j+k)%len(names)]
                else:label=upstairs[(5*j+2*f+k)%len(upstairs)]
                enamel=palette[(11*j+k+f*4)%len(palette)]
                light=(f+j+k)%3==1
                tone=(6,'edead9' if light else enamel)
                pigment_=(6,enamel if light else 'fff2cb')
                p.box((6,'747064'),tx,y0+2.664,.234,pitch-.113,.862,.322)
                p.plate(tone,tx,y0+2.665,.404,pitch-.165,.785)
                sign_ko(trim,label,pigment_,tx,y0+2.67,.414,.545,1.13)
                if not f and pitch>4.46 and k==(j%count):
                    trim.frame((tx,0,-5.91))
                    canopy_fold(trim,0,(6,enamel),1.25,True)
                    trim.frame()
        # Double sided enamel box signs on short brackets.
        if j%3!=2:
            y0=h-1.716
            x0=-w*.5+.34
            for k in (-1,1):trim.box(RAIL,x0,y0+1.01*k,.926,.144,.099,1.66)
            trim.box((6,'6f685a'),x0,y0,1.498,.237,2.825,1.212)
            for s in (-1,1):
                trim.frame((x0,y0,1.498),s*90)
                trim.plate((6,palette[j%9]),0,0,.126,1.151,2.763)
                for k,m in enumerate(names[(3*j)%len(names)]):
                    sign_ko(trim,m,(6,'fff4d8'),0,.94-.611*k,.134,.493)
                trim.frame()
