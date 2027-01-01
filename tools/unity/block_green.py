"""Common space at the end of the upper lane.
Based on the 12:48–14:19 street recording. Court lines, the closed
neighbourhood hall, and the gables are scenery from the period.
The roof shown in the newer survey is not part of this time setting.
"""
from block_shell import *
from block_paving import game_y
from block_yard import cast
from block_lettering import sign_ko

def gable(p,x,y,z,w,h,reach,c,soffit):
    # Fold a pair of graded panels and cap the accessible ends.
    for t in (z,z+reach):
        tri=[(x-w*.5,y,t),(x+w*.5,y,t),(x,y+h,t)]
        p.face(tri if t>z else tri[::-1],soffit)
    for s in (-1,1):
        end=x+s*w*.5
        a=[(x,y+h,z),(x,y+h,z+reach),(end,y,z+reach),(end,y,z)]
        if s<0:a.reverse()
        p.face(a,c)
        p.face([(u,v-.103,t) for u,v,t in a[::-1]],soffit)
        for t in (z,z+reach):
            p.rod((6,'545b56'),(x,y+h-.06,t),(end,y-.06,t),.073,n=6)
        p.rod((6,'59615d'),(end,y-.047,z),(end,y-.047,z+reach),.074,n=8)
        count=max(4,int(reach/.273))
        for j in range(count):
            t=z+(j+.5)*reach/count
            p.rod((6,'82887a'),(x,y+h+.008,t),(end,y+.008,t),.013,n=4,cap=False)

def civic():
    # Low red stone building with coarse reveals, bright recessed balcony
    # slabs, corner drains and a ventilated upper screen. Private rooms stay shut.
    p=Painted('Neighbour hall')
    x,z=-105,219
    y=game_y(x,z)
    place(p.name,(x,y,z),90,style=95,kind='Annex')
    W,D=18.7,12.1
    def mass(c,x1,y1,z1,w,h,d):
        p.box(c,x1,y1,z1,w,h,d)
        solid(tr((x1,y1,z1),(x,y,z),90),(w,h,d),'outdoorStone',90,kind='Wing')
    mass((9,'814e42'),0,3.324,0,W,7.782,D)
    p.box((7,'b3aa98'),0,7.304,0,W+.718,.228,D+.75)
    p.box((7,'999991'),0,7.53,0,W-.153,.279,D-.13)
    # Collision reaches the surface of both visible roof slabs. Keep
    # the masonry box below them so the eaves do not block the footpath.
    solid((x,y+7.304,z),(W+.718,.228,D+.75),'outdoorStone',90,kind='Roof')
    solid((x,y+7.53,z),(W-.153,.279,D-.13),'outdoorStone',90,kind='Roof')
    for turn in (0,90,180,270):
        side=turn%180!=0
        edge=(W if side else D)*.5
        half=(D if side else W)*.5
        p.frame((0,0,0),turn)
        p.box((9,'804842'),0,7.723,edge-.087,half*2,.823,.263)
        p.box((6,'693f33'),0,8.174,edge-.07,half*2+.13,.091,.351)
        p.box((7,'696861'),0,.265,edge+.024,2*half,1.36,.115)
        for j in (-1,1):
            t=j*(half-.468)
            p.rod(RAIL,(t,-.206,edge+.213),(t,7.36,edge+.213),.075,n=8)
            for k in range(5):
                p.box((6,'b3aca5'),t,.364+1.54*k,edge+.176,.203,.065,.236)
        count=4 if side else 6
        for k in range(count):
            t=(k-(count-1)*.5)*(2*half-1.73)/count
            for lvl in (0,1):
                if turn==0 and k in (2,3) and lvl==0:continue
                cy=1.871+lvl*3.196
                p.box((7,'634a40'),t,cy,edge+.034,2.286,1.847,.194,59)
                p.plate((2 if (k+turn+lvl)%3==0 else 1,'617877'),t,cy,edge+.137,2.112,1.647)
                for s in (-1,0,1):
                    p.box(FRAME,t+s*1.085,cy,edge+.18,.064,1.655,.052,59)
                p.box(FRAME,t,cy+.467,edge+.181,2.211,.063,.075,59)
                for s in (-1,1):
                    p.box((7,'ded7ca'),t,cy+s*.849,edge+.178,2.261,.128,.331,59)
        if turn==0:
            for a in (-1,1):
                t=a*5.22
                p.box('d4d4c7',t,3.46,edge+.478,5.84,.312,1.171)
                p.box('d0ccbf',t,3.948,edge+1.023,5.832,.775,.118)
                p.rod(FRAME,(t-2.91,4.47,edge+1.02),(t+2.91,4.47,edge+1.02),.041)
            p.box((6,'4b403b'),0,1.412,edge+.084,4.39,2.864,.275)
            for s in (-1,1):
                tx=s*.851
                p.box(FRAME,tx,1.307,edge+.222,1.677,2.625,.154)
                p.plate(GLASS,tx,1.624,edge+.311,1.531,1.872)
                p.rod(RAIL,(s*.123,.784,edge+.352),(s*.123,1.661,edge+.352),.029)
            gable(p,0,2.853,edge,5.31,.628,1.94,(6,'465c4c'),'b9b6ac')
            sign_ko(p,'마을 사랑방',(6,'eee9cc'),0,7.769,edge+.091,.573,1.39)
            for h in (6.87,7.083,7.281):
                p.box((7,'a28a6f'),0,h,edge+.093,12.264,.051,.127,59)
            for t in (-6.52,6.52):
                p.box((6,'545a51'),t,6.996,edge+.099,.828,.718,.216,59)
                for j in range(7):
                    p.box(RAIL,t,6.739+j*.083,edge+.213,.724,.033,.08,11)
    p.frame()

def court():
    # Low-saturation paint on the actual two metre road mesh. Match
    # collision grade rather than floating a flat rectangle on top.
    p=Painted('Playing surface')
    place(p.name,style=95,kind='Paint',limit=286)
    def paint(x,z,w,d,tone,h):
        a,b=x-w*.5,z-d*.5
        nw,nd=math.ceil(w/1.14),math.ceil(d/1.14)
        for j in range(nw):
            for k in range(nd):p.surface(tone,a+j*w/nw,b+k*d/nd,a+(j+1)*w/nw,b+(k+1)*d/nd,game_y,h)
    for i in range(3):
        x,z=-150,219+i*18
        paint(x,z,34,17.84,(0,'677665'),.025)
        paint(x,z,23.77,10.97,(0,'607977'),.043)
        for s in (-1,1):
            paint(x+s*11.88,z,.085,11.02,'ddd8c7',.074)
            paint(x,z+s*5.48,23.81,.069,'e2ddce',.074)
            paint(x,z+s*4.115,23.81,.069,'e2ddce',.074)
            paint(x+s*6.40,z,.075,8.23,'e2ddce',.074)
            paint(x+s*11.77,z,.225,.079,'e2ddce',.074)
        paint(x,z,12.81,.062,'e2ddce',.074)
    # Breakable court nets with a sagging headline and tubular side posts.
    # A low mesh screen should never act as a full-width solid wall.
    p=Painted('Club net')
    for s in (-1,1):
        t=s*6.318
        p.rod((6,'456758'),(t,-.18,0),(t,1.089,0),.054,n=8)
        p.rod((6,'949d96'),(t,1.074,0),(t,1.124,0),.067,.043,n=8)
        p.rod((7,'777471'),(t,-.189,0),(t,.119,0),.166,.142,n=8)
    def height(v):return .912+.156*(v/6.318)**2
    for i in range(14):
        a=-6.318+i*.90257;b=a+.90257
        for k in range(9):
            y0=.073+(height(a)-.091)*(k/8)
            y1=.073+(height(b)-.091)*(k/8)
            p.rod('484b42',(a,y0,0),(b,y1,0),.005,n=3,cap=False)
        p.rod('e5e3cb',(a,height(a),0),(b,height(b),0),.023,n=5,cap=False)
        for k in range(8):
            v=a+.11282*k
            p.rod('474844',(v,.069,0),(v,height(v),0),.005,n=3,cap=False)
    for z in (219,237,255):
        cast('Club net','Banner',-150,z,90,[(s*6.318,.489,0,.117,1.123,.117) for s in (-1,1)],'metal',eyes=153)
    for x in (-168.5,-131.5):
        for z in (211,229,247):
            for j in range(7):
                cast('rail','Fence',x,z+1.11+j*2.2,90,[(0,.557,0,2.196,1.092,.083)],eyes=166)
