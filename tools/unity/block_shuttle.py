"""The parked shuttle by the ramp in the two estates.
Original period body. Shape and seam layout are in the car's +Z forward frame.
Every opening shares the existing parking kit's visibility & damage channels.
"""
from block_motorpool import (BASE,BLACK,OIL,BAND,SILVER,ALLOY,PAINT,CHROME,RUBBER,
                            GLASS,LENS,CLOTH,INSIDE,coach,tyres,license_plate,width,height)

def cabin(p,m):
    # Long bonded glass with narrow paired sliders, intake above the driver,
    # rolled cantrail, and a return lip over the side glazing.
    sill=m.sill
    cap=m.h-.103
    def at(s,t,z,d=0):
        return s*(m.waist*(1-t)+m.top*t+d),sill+t*(cap-sill),z
    def side(s,t,u,d=0):
        z0=m.a+(m.b-m.a)*t
        z1=m.d+(m.c-m.d)*t
        return at(s,t,z0+(z1-z0)*u,d)
    for s in (-1,1):
        quads=[side(s,0,0),side(s,1,0),side(s,1,1),side(s,0,1)]
        p.set(GLASS,3+(s>0))
        p.patch(quads,'47555a',(s,0,0))
        p.set(PAINT)
        for t0,t1 in ((0,.067),(.917,1)):
            p.patch([side(s,t0,0,.003),side(s,t1,0,.003),
                     side(s,t1,1,.003),side(s,t0,1,.003)],BASE,(s,0,0))
        # Vertical buses have tall rounded pillars at the glass corners,
        # but their lower skin still has the common rolled wheel arches.
        p.set(RUBBER)
        for t in (.074,.898):
            p.rail(OIL,side(s,t,0,.007),side(s,t,1,.007),.024,5)
        p.set(PAINT)
        for u in (0,1):
            p.rail(BASE,side(s,0,u),side(s,1,u),.064,8 if not p.level else 5)
        p.rail('deded8',side(s,.96,0,.007),side(s,.96,1,.007),.026,5)
        p.set(RUBBER)
        # Passenger door is on the right, the driver's window is on the left.
        # Carry the rubber seams across the belt to the sill only for doors.
        frames=[-3.206,-2.06,-.85,.31,1.43,2.66] if s<0 else [-3.206,-2.06,-.85,.31,1.37,2.66]
        for i,z in enumerate(frames):
            p.rail(BLACK,at(s,.073,z,.005),at(s,.907,z,.005),.029,5)
            if i==len(frames)-1 or p.level==2:continue
            end=frames[i+1]
            if i==3 and s>0:
                p.rail(OIL,at(s,.049,.84,.007),at(s,.919,.84,.007),.027)
            else:
                p.rail(OIL,at(s,.707,z,.01),at(s,.707,end,.01),.013,5)
                if p.level==0:
                    p.rail(BAND,at(s,.707,z+.39,.009),at(s,.906,z+.39,.009),.012,5)
        if p.level==0:
            # Raised silver gasket, staggered round route stickers.
            for j,(z,c) in enumerate(((-2.72,'a4c968'),(-2.37,'ffd05a'),
                                     (-1.59,'f3ce46'),(-.22,'e4e2ca'),(.124,'88c783'))):
                p.set(CLOTH)
                p.rod(c,at(s,.212,z,.002),at(s,.212,z,.006),.061,n=12)
            p.set(RUBBER)
            for h in (1.26,.918):
                p.rail(BAND,(s*1.01,h,-3.217),(s*1.01,h,3.165),.016,5)
        # Roof rolls over the gutter, the rounded ends and crown meet at a ridge.
        p.set(PAINT)
        line=[(m.top,cap,0),(m.top-.052,cap+.067,.017),
              (.799,m.h-.016,.071),(0,m.h,.077)]
        if p.level==2:line.pop(1)
        for (x0,y0,d0),(x1,y1,d1) in zip(line,line[1:]):
            p.patch([(s*x0,y0,m.b+d0),(s*x0,y0,m.c-d0),(s*x1,y1,m.c-d1),
                     (s*x1,y1,m.b+d1)],'f7f4e6',(s*(y1-y0),x0-x1,0))
            for face,z in ((1,m.c),(-1,m.b)):
                a=(s*x0,y0,z-face*d0)
                b=(s*x1,y1,z-face*d1)
                verts=[a,b,(s*x1,cap,z),(s*x0,cap,z)]
                if y0==cap:verts.pop()
                p.patch(verts,BASE,(0,0,face))
    # Two separate glued windscreens. A free line of sight remains when broken.
    for f in (-1,1):
        def edge(t,s,d=0):
            x,y,z=side(s,t,int(f>0))
            return x,y,z+f*d
        p.set(GLASS,1 if f>0 else 2)
        p.patch([edge(0,-1),edge(1,-1),edge(1,1),edge(0,1)],'758b97',(0,0,f))
        p.set(PAINT)
        for a,b in ((.886,1),(0,.071 if f<0 else .023)):
            p.patch([edge(a,-1,.005),edge(b,-1,.005),edge(b,1,.005),edge(a,1,.005)],BASE,(0,0,f))
        p.set(RUBBER)
        for t in (.886,.071 if f<0 else .023):
            p.rail(BLACK,edge(t,-1,.009),edge(t,1,.009),.024)
        if p.level==0 and f>0:
            for x in (-.58,.31):
                p.rail(OIL,(x,1.293,3.472),(x+.16,1.519,3.391),.017)
                p.rail(BLACK,(x-.181,1.476,3.414),(x+.507,1.563,3.376),.013)

def aprons(p,m):
    # Bridge the two open end loops of the coach, including the lower
    # cowl. Cut a bevel at each corner rather than laying on a flat cube.
    for f in (-1,1):
        z=m.l*f
        top=height(m,z)
        w=width(m,z)
        edge=m.d if f==1 else m.a
        p.set(PAINT)
        for s in (-1,1):
            e=[(s*(w-.057),m.k,z),(s*w,m.k+.54*(top-m.k),z),
               (s*w,m.k+.871*(top-m.k),z),(s*(w+m.waist-m.w),top,z)]
            if p.level:e.pop(1)
            for a,b in zip(e,e[1:]):
                p.patch([a,b,(0,b[1],z),(0,a[1],z)],'eeeeeb',(0,0,f))
            outer=(s*m.waist,m.sill,edge)
            half=(0,m.sill,edge)
            p.patch([e[-1],outer,half,(0,top,z)],BASE,(0,1,f))
            p.patch([e[-1],outer,(s*(width(m,edge)+m.waist-m.w),m.sill,edge)],
                    'eaddad',(s,.09,0))
        # Pressed wraparound bumper with a bead, raised end caps and
        # a sunk central number-plate landing.
        p.set(PAINT)
        h=.583
        prev=None
        for x,d in ((-.985,-.294),(-.97,-.134),(-.912,-.045),(-.819,.013),
                    (-.29,.027),(.29,.027),(.819,.013),(.912,-.045),(.97,-.134),(.985,-.294)):
            points=[(x,.34,z+f*(d-.047)),(x,.397,z+f*d),
                    (x,h,z+f*d),(x,h+.058,z+f*(d-.057))]
            if prev:
                for i in range(3):
                    p.patch([prev[i],points[i],points[i+1],prev[i+1]],('b0b0b0',BASE,'eeeeee')[i],
                             (0,(i-1)*.91,f))
                if p.level<2:
                    p.set(RUBBER)
                    p.rail(BAND,points[2],prev[2],.021,5)
                    p.set(PAINT)
            prev=points
        if f==1:
            p.set(RUBBER)
            p.box(BLACK,0,.966,z+.004,.963,.263,.013,8)
            p.box(OIL,0,.475,z+.031,1.175,.129,.02,8)
            if p.level<2:
                p.set(CHROME)
                for i in range(4):
                    p.box('9d9c91',0,.869+i*.067,z+.01,.955,.025,.019)
                p.box('86888c',0,1.135,z+.004,1.081,.028,.026)
                p.set(RUBBER)
                for i in range(-4,5):
                    p.box(BAND,i*.122,.47,z+.048,.025,.122,.023)
        else:
            p.set(RUBBER)
            p.outline([(-.63,.684,z),(-.63,1.176,z),(.63,1.176,z),(.63,.684,z)],OIL,.009)
            if p.level<2:
                p.box(BAND,0,1.103,z-.016,.376,.047,.047)
        if not p.level:
            p.set(PAINT)
            y=.708 if f>0 else .889
            p.box('c9c6c3',0,y,z+f*.025,.382,.198,.062)
            license_plate(p,f,z,y,m.i)
        for i,s in enumerate((-1,1)):
            zone=(7 if f>0 else 9)+i
            x=s*(m.w-(.271 if f>0 else .225))
            y=m.sill+(-.209 if f>0 else .096)
            p.set(RUBBER)
            if f>0:
                p.box(BLACK,x,y,z+.003,.323,.187,.025)
                p.set(LENS,zone)
                p.box('cbd3d0',x,y,z+.019,.297,.159,.026)
                p.box('eca033',x+s*.122,y,z+.029,.057,.155,.021)
                if p.level==0:
                    p.rod('eff6ea',(x-s*.044,y,z+.031),(x-s*.044,y,z+.038),.055,n=12)
                    for j in range(-5,5):
                        p.rail('e7ece3',(x+j*.023,y-.063,z+.035),(x+j*.023,y+.063,z+.035),.003,4)
            else:
                # Upper stop lamp return follows the rake of the rear glass.
                p.set(PAINT)
                p.patch([(x-s*.114,y-.278,z),(x+s*.114,y-.278,z),
                    (x+s*.114,y+.303,z+.007),(x-s*.114,y+.303,z+.007)],BASE,(0,0,-1))
                for k in (-1,1):
                    a=x+k*.111
                    p.patch([(a,y-.283,z),(a,y+.307,z),(a,y+.307,z+.211),
                             (a,y-.283,z+.18)],BASE,(k,0,0))
                p.patch([(x-.114,y+.303,z),(x+.114,y+.303,z),
                         (x+.114,y+.303,z+.213),(x-.114,y+.303,z+.213)],BASE,(0,1,0))
                p.set(RUBBER)
                p.box(OIL,x,y,z-.009,.191,.541,.032)
                p.set(LENS,zone)
                for h,t,c in ((.168,.153,'b12822'),(.017,.119,'f29f24'),
                              (-.086,.067,'c5cac7'),(-.186,.109,'b82628')):
                    p.box(c,x,y+h,z-.029,.169,t,.023,4 if p.level else 63)
            if p.level<2:
                p.set(LENS)
                p.box('e2a23b',s*.79,m.h-.163,(m.c if f>0 else m.b)+.012*f,
                       .1,.041,.065)

def trim(p,m):
    for j,s in enumerate((-1,1)):
        # Short, double-supported door mirrors. Each side can break away.
        x=s*(m.w+.076)
        y=m.sill+.147
        z=m.d-.207
        p.set(RUBBER,5+j)
        p.rail(BLACK,(s*.944,y-.157,z-.112),(x,y-.119,z),.023)
        p.rail(BLACK,(x,y-.126,z),(x,y+.037,z),.019)
        p.box(BLACK,x,y,z,.159,.151,.089)
        p.set(CHROME,5+j)
        p.box('94abb7',x,y,z-.045,.147,.142,.009)
        if p.level==2:continue
        p.set(RUBBER)
        for at in (-3.131,-.607,3.035):
            p.box(OIL,s*1.013,.617,at,.03,.08,.183)
            p.set(LENS)
            p.box('f29926',s*1.031,.617,at,.012,.066,.142)
            p.set(RUBBER)
        if s>0:
            p.outline([(1.014,.409,.31),(1.014,1.425,.31),
                       (1.014,1.425,1.37),(1.014,.409,1.37)],BLACK,.016)
            for z0 in (.596,1.094):
                p.box(OIL,1.017,.952,z0,.022,.737,.36)
                p.set(INSIDE)
                p.box('33444b',1.032,.952,z0,.012,.701,.333)
                p.set(RUBBER)
            p.rail(BLACK,(1.019,.409,.84),(1.019,1.475,.84),.014)
            p.box(OIL,.986,.389,.84,.137,.053,1.084)
            p.set(CHROME)
            p.box('b2b3a8',1.041,.398,.84,.044,.023,1.048)
        if p.level:continue
        p.set(RUBBER)
        for z0,z1 in ((-3.222,-2.389),(-1.261,-.611),(-.586,.236)):
            p.outline([(s*1.019,.63,z0),(s*1.019,.898,z0),
                       (s*1.019,.898,z1),(s*1.019,.63,z1)],BAND,.005)
            p.box(BAND,s*1.025,.84,(z0+z1)*.5,.015,.036,.114)
        for k in range(7):
            p.box(BAND,s*1.018,1.008+k*.031,-2.85,.017,.013,.46)
        p.box(OIL,s*1.021,1.077,1.547,.023,.079,.191)
        p.set(CHROME)
        p.box(ALLOY,s*1.035,1.084,1.547,.014,.021,.156)
        if s<0:
            p.set(RUBBER)
            p.outline([(-1.012,.381,.308),(-1.012,1.332,.308),
                       (-1.012,1.332,1.431),(-1.012,.397,1.431)],BAND,.008)
    # Light grey curved air conditioning cowl and its shaded side vents.
    p.set(INSIDE)
    for s in (-1,1):
        last=None
        for t,y,h in ((.038,2.584,.06),(.17,2.692,.485),(.318,2.754,.623),
                      (1.84,2.754,.623),(1.993,2.704,.513),(2.093,2.611,.111)):
            row=[(0,2.575,t),(s*h,2.575,t),(s*h,y-.044,t),
                 (s*h*.896,y,t),(0,y+.015,t)]
            if last:
                for k in (1,2,3):
                    p.patch([last[k],row[k],row[k+1],last[k+1]],('979c9a','cdd2ce','dbded9')[k-1],
                            ((3-k)*s,k-1,0))
            last=row
        if not p.level:
            for k in range(10):
                p.box('676d6c',s*.623,2.688,.503+.121*k,.019,.049,.034)
    if p.level==2:return
    p.set(INSIDE)
    p.box('5b5042',0,.749,-.04,1.913,.128,6.749)
    p.box('46413a',0,1.203,3.105,1.852,.272,.515)
    for row in range(7):
        for x in (-.58,.557):
            if x>0 and row in (0,2):continue
            z=2.034-row*.814
            p.set(CLOTH)
            a='4f5353' if row==0 else '545660' if row%2 else '595764'
            p.box(a,x,1.516,z,.578,.816,.129)
            if p.level:continue
            p.box('777461',x,1.901,z-.026,.439,.134,.147)
            p.box('716953',x,1.186,z+.203,.569,.135,.481)
            p.set(INSIDE)
            p.box('3d3f40',x,.971,z+.142,.263,.398,.277)
            p.rail('ada895',(x-.155,1.987,z),(x+.156,1.987,z),.022)
            for h in (-1,1):
                p.rail('ada895',(x+h*.155,1.986,z),(x+h*.155,1.939,z),.016)
    if p.level==0:
        p.set(INSIDE)
        p.rail('dfb84c',(.537,.816,.248),(.537,2.594,.248),.023)
        p.rail('dfb84c',(.537,.816,1.398),(.537,2.594,1.398),.023)
        p.rail('dfb84c',(.537,2.233,.248),(.537,2.233,1.398),.022)
        p.rail('535761',(-.57,1.205,2.99),(-.57,1.471,2.753),.077)
        ring=[]
        from math import sin,cos,pi
        for k in range(16):
            a=k*pi/8
            ring.append((-.57+.219*cos(a),1.471+.108*sin(a),2.753+.183*sin(a)))
        p.outline(ring,BLACK,.014)
        for a in (1,7,12):
            p.rail(BLACK,(-.57,1.471,2.753),ring[a],.025)

def minibus(p,m):
    for stage in coach,cabin,aprons,tyres,trim:
        stage(p,m)
    if p.level==0:
        assert {int(region) for kind,region in p.uv+p.glass.uv}==set(range(15))
