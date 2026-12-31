"""Upper & Lower, summer 2004. Original 3D kit for parked street vehicles.
Authored in Blender. Coordinates in metres, +Z toward the bonnet, +Y up.
UV.x = surface family, UV.y = removable or breakable zone, in object space.
The game varies finish and physical damage per instance. The number plates
deliberately spell Z0 and a fictitious four-digit fleet number.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import *
from block_paving import PARK_ROW, PARK_BACK, BAYS, game_y, tile, stall_open
from block_yard import footprint,collision
from mathutils import Vector as V
from math import sqrt,atan2,radians,degrees
from random import Random
from types import SimpleNamespace as Model

# Eight classes, each with its own body stations & suspension. Each describes
# length, width, height, axle coordinates, tyre radius, bonnet and boot ends,
# windscreen/glasshouse profile (z), belt height, skirt depth, hub design.
TABLE=[
 ('Rose',  4.695,1.81,1.414,-1.337,1.355,.307,-1.774,-.908,.523,1.299,.929,.204, 7),
 ('Pebble',4.435,1.705,1.38,-1.302,1.289,.288,-1.657,-.798,.506,1.231,.874,.186, 6),
 ('Nest',  3.567,1.612,1.44,-1.224,1.115,.265,-1.688,-1.443,.479,.975,.861,.197, 5),
 ('Ridge', 4.521,1.841,1.72,-1.307,1.332,.361,-2.125,-1.833,.555,1.321,1.105,.242,5),
 ('Travel',4.876,1.879,1.806,-1.473,1.426,.339,-2.291,-2.076,.659,1.615,1.065,.206,8),
 ('Metro', 4.743,1.823,1.947,-1.332,1.506,.344,-2.281,-2.08,1.122,1.917,1.106,.241,6),
 ('Dock',  4.898,1.702,1.912,-1.361,1.353,.314,.594,.657,2.052,2.324,1.137,.249,6),
 ('Shuttle',7.085,2.035,2.64,-1.844,2.241,.381,-3.417,-3.297,3.061,3.426,1.325,.304,6)]
def model(i):
    name,l,w,h,back,front,r,a,b,c,d,sill,k,stud=TABLE[i]
    w*=.5
    flat=i in (2,5,6,7)
    return Model(i=i,name=name,l=l*.5,w=w,h=h,back=back,front=front,r=r,
          a=a,b=b,c=c,d=d,sill=sill,k=k,stud=stud,waist=w*(.955 if i in (0,1,3) else .978),
          top=w*(.94 if i==7 else .793 if not flat else .884),box=flat,van=i>2,truck=i==6,
          track=.892 if i==7 else w-(.123 if i in (3,4) else .106),skin=.105 if i not in (1,2) else .092)
PAINT=1;CHROME=2;RUBBER=3;CLEAR=4;LENS=5;INSIDE=6;PLATE=7;GLASS=8;CLOTH=9;VARNISH=10
# index 0 metal, 1 front, 2 rear, 3/4 left/right glass, 5/6 wing mirrors,
# 7/8 low beams, 9/10 tail clusters, 11..14 rubber & alloy
OIL='25282d';BLACK='16191c';BAND='393940';SILVER='bcbcb6';ALLOY='ccc9c1';BASE='f7f7f7'
class Shell(Part):
    def __init__(self,key,level):
        super().__init__(key);self.level=level
        self.set(PAINT,0)
        self.glass=Part(key+'_Tint') if level<2 else None
        self.fragments=[Part(key+'_Port'),Part(key+'_Starboard')] if level==0 else None
    def set(self,k,zone=0):
        self.tag=(k,zone)
    def face(self,pts,color,uv=None):
        target=self.glass if self.glass and self.tag[0]==GLASS else self
        Part.face(target,pts,color,[self.tag]*len(pts))
        if self.fragments and self.tag[1] in (5,6):
            Part.face(self.fragments[self.tag[1]-5],pts,color,[(self.tag[0],0)]*len(pts))
    def fan(self,v,c):
        for j in range(1,len(v)-1):self.face((v[0],v[j],v[j+1]),c)
    def patch(self,v,c,normal):
        a,b,d=map(V,v[:3])
        if (b-a).cross(d-b).dot(V(normal))<0:v=v[::-1]
        self.face(v,c)
    def rail(self,c,a,b,w,n=6):
        self.rod(c,a,b,w,n=n,cap=False)
    def outline(self,pts,c,w):
        for a,b in zip(pts[-1:]+pts[:-1],pts):self.rail(c,a,b,w,5)

def tyres(p,m):
    n=[28,16,12][p.level]
    r=m.r
    for k,zc in enumerate((m.front,m.back)):
        for j,s in enumerate((-1,1)):
            zone=11+k*2+j
            tp=m.track
            def pt(x,a,f):
                return (s*(tp+x),max(.0,r+r*f*sin(a)),zc+r*f*cos(a))
            def disk(c,f,x,l=n):
                for i in range(l):
                    a=2*pi*i/l;b=2*pi*(i+1)/l
                    p.patch([pt(x,a,f),pt(x,b,f),pt(x,a,0)],c,(s,0,0))
            p.set(RUBBER,zone)
            h=m.skin
            edge=[(-h,.84),(-.8*h,1),(.76*h,1),(h,.9),(h,.648)] if p.level==0 else [(-h,1),(h,1),(h,.63)]
            for i in range(n):
                a=2*pi*i/n;b=2*pi*(i+1)/n
                for u,v in zip(edge,edge[1:]):
                    p.patch([pt(u[0],a,u[1]),pt(u[0],b,u[1]),pt(v[0],b,v[1]),pt(v[0],a,v[1])],
                        OIL if u[1]!=1 else BAND,(s*(u[1]-v[1]),sin(a)*(v[0]-u[0]),cos(a)*(v[0]-u[0])))
            if p.level<2:disk(BLACK,.864,-h)
            p.set(CHROME,zone)
            disk(SILVER,.652,h+.001)
            if p.level<2:
                disk(OIL,.561,h+.002,14)
                disk('a5a6a2',.277,h+.005,10)
                for i in range(m.stud):
                    a=2*pi*i/m.stud
                    p.patch([pt(h+.003,a-.17,.22),pt(h+.003,a-.173,.576),
                             pt(h+.003,a+.103,.578),pt(h+.003,a+.16,.22)],ALLOY,(s,0,0))
                    if not p.level:
                        # Edge returns, inset bolt seats and cast central boss.
                        p.patch([pt(h+.003,a+.10,.578),pt(h+.003,a+.16,.22),
                                 pt(h+.008,a+.19,.22),pt(h+.006,a+.14,.58)],'71726f',(s,0,0))
                        p.rod('606264',pt(h+.004,a,.17),pt(h+.009,a,.17),.010,n=6)
                if not p.level:disk('d7d7d3',.10,h+.016,12)
def stations(m,level):
    # Polygonal wheel lips share the outer sill vertices, leaving an actual
    # arch at either end. There is a wheel well behind the opening.
    z0=m.a-.063 if m.truck else -m.l+.13
    t=5 if level==1 else 9 if not level else 4
    for z in (-m.l,-m.l+.078,z0):
        if z>=z0 or not m.truck:yield z,m.k,False
    for z in ([m.front] if m.truck else [m.back,m.front]):
        R=m.r+.042
        yield z-R-.035,m.k,False
        for k in range(t+1):
            a=pi*(1-k/t)
            yield z+R*cos(a),m.r+R*sin(a),True
        yield z+R+.035,m.k,False
    for z in (m.l-.13,m.l-.078,m.l):yield z,m.k,False
def width(m,z):
    inset=(max(0,abs(z)-m.l+.42)/.42)**2
    return m.w-inset*(.093 if m.box else .162)
def height(m,z):
    taper=max(0,(z-m.d)/(m.l-m.d))**1.25
    rear=max(0,(-z+m.a)/(m.l+m.a)) if not m.truck else 0
    return m.sill-taper*(.10 if m.van else .177)-rear*.016

def coach(p,m):
    p.set(PAINT)
    for s in (-1,1):
        last=None;lip=False
        for z,y,arch in stations(m,p.level):
            w=width(m,z);h=height(m,z)
            side=[(s*(w-.057),y,z),(s*w,.54*h+.46*y,z),(s*w,.871*h+.129*y,z),
                  (s*(w+m.waist-m.w),h,z),(s*(w+m.waist-m.w-.097),h+.034,z),(0,h+.063,z)]
            if arch:side[0]=(s*(w+.005),y,z)
            if p.level>=1:side=side[:1]+side[2:4]+side[-1:]
            if last:
                for j,(a,b) in enumerate(zip(last,last[1:])):
                    if j>=len(side)-2 and m.a<z<m.d and j==len(side)-2:continue
                    surf=[a,side[j],side[j+1],b]
                    key=BASE if j else 'd2d2d2'
                    norm=(s,0,0) if j<len(side)-2 else (0,1,0)
                    p.patch(surf,key,norm)
                if arch and lip and p.level<2:
                    a,b=last[0],side[0]
                    p.rail('e4e5e7',a,b,.015)
                    p.set(RUBBER)
                    p.patch([a,b,(s*(w-.23),b[1]-.012,b[2]),(s*(w-.23),a[1]-.012,a[2])],BLACK,(0,-1,0))
                    p.set(PAINT)
            last=side;lip=arch
    p.set(RUBBER)
    p.box(BLACK,0,m.k+.055,(m.a+m.l)*.5 if m.truck else 0,2*m.w-.567,.14,m.l-m.a-.15 if m.truck else m.l*2-.28)
    # Shadow in wheel wells; axle positions are independent for each car.
    for z in [m.front] if m.truck else (m.back,m.front):
        p.box(BLACK,0,m.r+.116,z,2*m.w-.479,.439,m.r*2+.155)
    if m.truck:return
    # Interior door lowers, return to the sill; keep sightlines open.
    for s in [-1,1]:
        p.set(INSIDE)
        p.box(BAND,s*(m.waist-.046),.62*m.sill,(m.a+m.d)*.5,.075,.74*m.sill,m.d-m.a)
        if p.level>=2:continue
        p.set(RUBBER)
        p.rail(OIL,(s*m.w,m.sill*.59,m.back+.394),(s*m.w,m.sill*.59,m.front-.402),.019 if m.van else .011,5)

def roof(p,m):
    p.set(PAINT)
    rim=m.h-.062
    belt=m.sill+.006
    def corner(s,f,top):
        return (s*(m.top if top else m.waist),rim if top else belt,
                (m.c if f else m.b) if top else (m.d if f else m.a))
    for s in (-1,1):
        a,b,c,d=corner(s,False,False),corner(s,False,True),corner(s,True,True),corner(s,True,False)
        # Glazing and roof use exactly the same corner positions.
        p.set(GLASS,3+(s==1))
        p.patch([a,b,c,d],'718896',(s,0,0))
        p.set(PAINT)
        p.patch([b,c,(0,m.h,m.c),(0,m.h,m.b)],BASE,(0,1,0))
        for e,f,rad in ((a,b,.075 if m.i in (3,5) else .051),(b,c,.052),(c,d,.042),(d,a,.023)):
            p.rail(BASE,e,f,rad,5 if p.level else 8)
        if not p.level:
            p.set(RUBBER)
            p.outline([tuple(map(sum,zip(x,(s*.016,0,0)))) for x in (a,b,c,d)],OIL,.022)
        if m.truck:continue
        count=3 if m.van else 2
        z1=m.c-.451
        z2=max(m.b+.145,z1-1.087)
        z3=m.a+.18 if m.i==2 else z2
        for i,z in enumerate([z1,z2][:count-1]):
            p.set(RUBBER)
            p.rail(OIL,(s*m.waist,belt,z+.054),(s*m.top,rim,z),.056 if not i else .037)
        if p.level>=2:continue
        if m.i in (3,4):
            for z in [m.b+.38,m.c-.33]:
                p.rail(OIL,(s*m.top*.774,rim+.015,z),(s*m.top*.774,rim+.103,z),.038)
            p.rail(OIL,(s*m.top*.774,rim+.103,m.b+.38),(s*m.top*.774,rim+.103,m.c-.33),.03,7)
        for j,z in enumerate([z1,z3]):
            zs=max(z+.182,m.back+.121)
            x=s*(m.w-.003)
            p.set(RUBBER)
            p.box(BLACK,x,belt-.116,zs,.023,.039,.176)
            if not p.level:
                p.set(PAINT)
                p.box(BASE,x+.009*s,belt-.106,zs,.023,.025,.152)
                p.set(RUBBER)
                p.rail(BLACK,(s*m.waist,belt,z+.054),(x,belt-.134,z+.056),.005,4)
                p.rail(BLACK,(x,belt-.134,z+.056),(x,m.k+.164,max(z+.06,m.back+.392)),.005,4)
    for f in (True,False):
        q=1 if f else -1
        a,b,c,d=corner(-1,f,False),corner(-1,f,True),corner(1,f,True),corner(1,f,False)
        v,w=(0,belt+.057,a[2]),(0,m.h,b[2])
        p.set(GLASS,1 if f else 2)
        p.patch([a,b,w,v],'89a0ab',(0,0,q))
        p.patch([v,w,c,d],'89a0ab',(0,0,q))
        if p.level>=2:continue
        p.set(RUBBER)
        p.outline([a,b,w,c,d,v],BLACK,.023)
        if not p.level:
            # Parked blades have rubber edges, a metal spine and short pivot stems.
            for side in (-1,1) if f else ([1] if m.van else []):
                x=m.top*(side*.489+.18)
                z=a[2]
                def windshield(t,h,offset=.012):
                    return (t,belt+h*(rim-belt)+.06*(1-abs(t)/m.waist),z+h*(b[2]-z)+q*offset)
                stem=windshield(x,.026)
                blade=windshield(x-.242,.116)
                p.rail(BLACK,stem,blade,.009)
                p.rail(OIL,windshield(x-.505,.135),windshield(x+.045,.094),.013)
                p.rod(BLACK,stem,windshield(x,.027,.052),.018,n=7)
            if f:
                p.set(INSIDE)
                p.patch([windshield(t,y,.009) for t,y in ((.248,.058),(.395,.058),(.395,.194),(.248,.194))],
                        'cee58b',(0,0,1))
                p.rail('357762',windshield(.264,.136,.014),windshield(.384,.136,.014),.012)
    if p.level==0:
        p.set(CHROME)
        p.rail(BAND,(-m.top*.74,m.h-.038,m.b+.064),(-m.top*.72,m.h+.274,m.b-.188),.005)
def rear_view(p,m):
    if p.level>=2:return
    for j,s in enumerate((-1,1)):
        z=m.d-(.207 if m.van else .269)
        y=m.sill+.125
        x=m.w+.076
        p.set(RUBBER,5+j)
        p.rail(OIL,(s*(m.waist-.02),y-.031,z),(s*x,y,z),.029)
        p.set(PAINT,5+j)
        p.box(BASE,s*x,y+.021,z,.17,.095 if not m.van else .16,.103)
        p.set(CHROME,5+j)
        p.box('859399',s*x,y+.021,z-.053,.156,.078 if not m.van else .142,.009,4)
    if p.level==0:
        p.set(INSIDE)
        z=m.c+.103
        p.rail(BAND,(0,m.h-.009,m.c-.021),(0,m.h-.16,z),.009)
        p.box(OIL,0,m.h-.161,z,.249,.082,.035)
        p.set(CHROME)
        p.box(SILVER,0,m.h-.161,z-.018,.227,.068,.004,4)

def ends(p,m):
    for s in (-1,1):
        if s<0 and m.truck:continue
        w=width(m,m.l);z=s*m.l
        y=height(m,z)
        # Crown follows bonnet and waist and the bumper wraps the ends.
        p.set(PAINT)
        for h in (-1,1):
            e=h*(w+m.waist-m.w)
            p.patch([(0,m.k,z),(h*(w-.054),m.k,z),(h*w,.62*y,z),
                     (0,.62*y,z)],'dadada',(0,0,s))
            p.patch([(0,.62*y,z),(h*w,.62*y,z),(e,y,z),(0,y+.063,z)],BASE,(0,0,s))
            p.patch([(0,y+.063,z),(e,y,z),(e-.097*h,y+.034,z)],BASE,(0,0,s))
        H=(.339*m.sill+.105) if not m.van else (.41*m.sill+.088)
        two=m.i in (3,4,5)
        p.set(RUBBER if two or m.i in (2,6) else PAINT)
        p.box('858784' if two else OIL if m.box else 'c2c3c2',0,H,z,2*w+.045,.189,.111)
        for h in (-1,1):
            p.rail('505357' if two else OIL,(h*w,H+.016,z+.036*s),(h*(m.w-.014),H+.003,z-s*.316),.059,6)
        if s>0:
            # A chrome surround and inset dark grille. Taller commercial
            # noses, short slit on the small hatch, a split oval on the saloons.
            a=.312 if m.i in (0,1,4) else .377
            g=y-.064 if not m.box else y-.166
            hei=[.122,.085,.089,.14,.165,.132,.105][m.i]
            p.set(CHROME)
            p.box(SILVER,0,g,z+.013,a*2+.049,hei+.033,.028)
            p.set(RUBBER)
            p.box(BLACK,0,g,z+.033,a*2,hei,.029)
            if p.level==0:
                p.set(CHROME)
                slats=[3,2,2,4,5,3,2][m.i]
                for i in range(slats):
                    p.box('979b99',0,g+hei*((i+.48)/slats-.5),z+.049,2*a-.004,.009,.006)
                p.rod(SILVER,(0,g,z+.05),(0,g,z+.057),.032,n=10)
            if p.level<2:
                p.set(RUBBER)
                p.box(BLACK,0,H-.026,z+.058,1.054,.066,.014)
        else:
            p.set(CHROME if not m.box else RUBBER)
            p.box(SILVER if not m.box else OIL,0,y-.028,z-.012,1.02,.024,.028)
        for j,h in enumerate((-1,1)):
            beam=(7 if s>0 else 9)+j
            p.set(LENS,beam)
            tall=m.i in (2,3,5)
            low=m.i in (2,6)
            t=(.211 if low else .178) if s>0 else .191
            bottom=y-t-(.051 if low else .007)
            if s<0 and tall:
                bottom=m.sill-.226;t=(m.h-.193-bottom)*.82
                # Molded return sweeps up to the rear quarter glass.
                p.set(PAINT)
                z0=m.a+(m.b-m.a)*(bottom+t-m.sill)/(m.h-.062-m.sill)
                wt=m.waist+(m.top-m.waist)*.81
                p.patch([(h*(w-.149),bottom+.008,z),(h*w,bottom+.008,z),
                         (h*wt,bottom+t,z0),(h*(wt-.118),bottom+t,z0)],BASE,(0,0,-1))
                for x in (w-.127,w):
                    p.patch([(h*x,bottom,z),(h*x,bottom+t,z),(h*wt,bottom+t,z0),
                        (h*w,bottom,m.a)],'c3c3c3',(h if x==w else -h,0,0))
                p.patch([(h*(w-.127),bottom+t,z),(h*w,bottom+t,z),(h*wt,bottom+t,z0),
                        (h*(wt-.118),bottom+t,z0)],'dedede',(0,1,0))
                p.set(LENS,beam)
            x0=h*((.351 if not low else .439) if s>0 else w-(.127 if tall else .271))
            x1=h*(w+.001)
            c0=bottom+(.048 if m.i in (0,1,4) and s>0 else .002)
            def face(t0,t1,offset,c):
                a=z+offset*s
                p.patch([(x0,c0+t*t0,a),(x1,bottom+t*t0,a),(x1,bottom+t*t1,a),
                         (x0,bottom+t*t1+.022,a)],c,(0,0,s))
            face(0,.98,.026,'dce4df' if s>0 else 'bc3136')
            if p.level<2:
                if s<0:face(.27,.52,.031,'f9ae51')
                else:
                    p.patch([(x1-h*.061,bottom,z+.027),(x1,bottom,z+.027),
                             (x1,bottom+t*.92,z+.027),(x1-h*.062,bottom+t*.94,z+.027)],
                            'e89633',(0,0,1))
                # Wrap-around lenses, with separate ridged reverse rows.
                x2=h*(width(m,m.l-.237)+.013)
                p.patch([(x1,bottom,z+.027*s),(x2,bottom,z-.237*s),
                         (x2,bottom+t*.669,z-.237*s),(x1,bottom+t*.98,z+.027*s)],
                        'de9738' if s>0 else 'b82e33',(h,0,0))
                if not p.level:
                    if s>0:
                        p.rod('acd1db',(x0+h*.101,bottom+t*.53,z+.024),
                              (x0+h*.101,bottom+t*.53,z+.03),t*.36,n=12)
                        p.rod('eef2e7',(x0+h*.101,bottom+t*.53,z+.03),
                              (x0+h*.101,bottom+t*.53,z+.032),t*.23,n=10)
                    else:face(.56,.692,.032,'edddd3')
                    p.rail(OIL,(x1,bottom+t,z+s*.03),(x0,bottom+t+.02,z+s*.03),.01)
        if not p.level:
            license_plate(p,s,z,H+.172 if s<0 else H+.008,m.i)
def license_plate(p,s,z,y,kind):
    # Fictional two-level green plate. Neither the prefix nor the format
    # can be mistaken for a readable private registration in the film.
    p.set(RUBBER)
    p.box(OIL,0,y,z+s*.066,.358,.175,.02)
    p.set(PLATE)
    p.box('225642',0,y,z+s*.079,.337,.162,.011)
    for t in (-1,1):
        p.box('c9cdbf',0,y+t*.075,z+s*.086,.329,.005,.003)
        p.box('c9cdbf',t*.164,y,z+s*.086,.005,.149,.003)
    for row,word in enumerate(['Z0',str(3187+kind*287)]):
        for j,c in enumerate(word):
            size=.014 if not row else .023
            x=s*(j-(len(word)-1)*.5)*size*3.11
            v=y+(.041 if not row else -.026)
            for k in ['012456','25','02346','02356','1235','01356','013456','025','0123456','012356','02346'][int(c) if c!='Z' else 10]:
                i=int(k);h=i in (0,3,6)
                px=x+(0 if h else .77*size*s*(-1 if i in (1,4) else 1))
                py=v+size*([1.4,.7,.7,0,-.7,-.7,-1.4][i])
                p.box('e2e3d6',px,py,z+s*.087,size*(1.73 if h else .38),size*(.38 if h else 1.56),.003,8 if s>0 else 4)

def fitout(p,m):
    if p.level==2:return
    p.set(INSIDE)
    # Shelf, scuttle and console connect to the sides of the unibody.
    p.box(BAND,0,m.sill-.131,m.d-.205,m.waist*1.986,.231,.498)
    if m.i<3:p.box(BAND,0,m.sill-.058,m.a+.172,m.waist*1.986,.103,.392)
    front=(m.c-.04 if m.i<3 else m.d-.82)
    if m.truck:front=m.a+.409
    for j in range(1 if m.truck else 3 if m.i in (4,5) else 2):
        z=front-j*(.96 if m.van else .879)
        t=m.h-.258
        for s in (-1,1):
            x=s*m.waist*.493
            p.set(CLOTH)
            # A raked cushion profile, inset cloth bolsters, and headrest posts.
            from_y=m.sill-.373
            p.box('a09b8b',x,(from_y+t-.166)/2,z,.518,t-.166-from_y,.191)
            p.box('ada48e',x,t-.041,z-.063,.252,.157,.143)
            if p.level:continue
            p.box('756b63',x,from_y-.079,z+.133,.549,.17,.531)
            for q in (-1,1):
                p.rail('b4ae9a',(x+q*.222,from_y,z+.058),(x+q*.217,t-.238,z+.045),.06)
                p.set(CHROME)
                p.rail(ALLOY,(x+q*.063,t-.252,z-.059),(x+q*.063,t-.081,z-.059),.012)
                p.set(CLOTH)
    if not p.level:
        x=-.493*m.waist;y=m.sill+.027;z=m.d-.551
        p.set(INSIDE)
        p.rod(BAND,(x,y-.157,z+.173),(x,y,z),.069,.048)
        rim=[(x+.169*cos(i*pi/8),y+.146*sin(i*pi/8),z+.084*sin(i*pi/8)) for i in range(16)]
        p.outline(rim,OIL,.016)
        for i in (0,8,12):p.rail(OIL,(x,y,z),rim[i],.022)
        p.box(BAND,x,y,z,.126,.091,.047)
        p.box(BLACK,x,m.sill+.005,m.d-.343,.423,.125,.22)
        p.box('171b1e',0,m.sill-.091,m.d-.457,.263,.163,.051)
        p.set(CHROME)
        for q in [-1,1]:p.rod('585c60',(q*.094,m.sill-.044,m.d-.463),
                                (q*.094,m.sill-.044,m.d-.502),.021,n=7)
def flatbed(p,m):
    if not m.truck:return
    # Fold-down pressed metal gates with hinges, raised ribs and stops.
    p.set(PAINT)
    p.box('b2b3b8',0,.558,m.a-.041,m.w*1.96,1.064,.085)
    front=m.a-.182;length=front+m.l
    zc=(front-m.l)*.5
    p.box('aeacab',0,.82,zc,2*m.w,.108,length)
    p.set(RUBBER)
    p.box('635c55',0,.882,zc,2*m.w-.058,.035,length-.022)
    for s in (-1,1):
        p.box(OIL,s*.489,.69,zc,.116,.229,length-.056)
        p.set(PAINT)
        p.box(BASE,s*(m.w-.022),1.037,zc,.044,.359,length)
        p.box(BASE,0,1.031,zc+s*(length*.5-.024),2*m.w,.349,.048)
        if not p.level:
            for y in (.925,1.071,1.181):
                p.box('dfdede',s*m.w,y,zc,.023,.023,length)
                p.box('dedddd',0,y,zc+s*length*.5,2*m.w,.025,.019)
            for k in range(5):
                z=front-.157-(length-.314)*k/4
                p.box('c2c2c2',s*m.w,.864,z,.061,.089,.092)
        p.set(RUBBER)
        p.box(BLACK,s*(m.w-.12),.364,m.back-.381,.232,.447,.033)
        p.set(LENS,9+(s>0))
        p.box('b3232a',s*.605,.672,-m.l,.283,.121,.077)
        p.box('e69031',s*.684,.672,-m.l-.041,.085,.108,.01)
    p.set(CHROME)
    p.box('adb0b2',0,.461,-m.l+.013,1.608,.094,.095)
    if not p.level:license_plate(p,-1,-m.l,.631,m.i)
def tyre_plane(m,X,Z,yaw,lower=False):
    def height(u,v):
        a,_,b=tr((u,0,v),(X,0,Z),yaw)
        return game_y(a,b)-(3.84 if lower else 0)
    a,b,c,d=[height(h,k) for k in (m.front,m.back) for h in (-m.track,m.track)]
    rho=((b-a)+(d-c))/(4*m.track)
    eta=((a+b)-(c+d))/(2*(m.front-m.back))
    y=(a+b+c+d)*.25-eta*.5*(m.front+m.back)
    error=max(abs(height(h,k)-y-h*rho-k*eta) for h in (-m.track,m.track) for k in (m.front,m.back))
    if error>.007 or abs(rho)>.095 or abs(eta)>.065:return None
    return dict(at=xyz(X,y-.002,Z),turn=xyz(-degrees(math.atan(eta)),yaw,degrees(math.atan(rho))),error=round(error,5))

def vary_stalls(vehicles,blocked,stalls):
    """The tour at 07:53 and 13:15 passes tight pairs, a short hatch
    pulled well back, and unequal bumper gaps. Vary seating *after* the
    fleet is chosen so bumping one car cannot reroll the whole street.
    """
    jitter=Random(37819)
    varied=0
    for i,(x,z,index,stops) in enumerate(stalls):
        if jitter.random()<.28:continue
        row=vehicles[i]
        m=model(row['model'])
        side=PARK_BACK[x]
        front=row['turn'][1]*side>0
        yaw0=90*side*(1 if front else -1)
        for k in range(5):
            yaw=yaw0+jitter.uniform(-4.55,4.55)
            c,s=abs(cos(radians(yaw))),abs(sin(radians(yaw)))
            # Keep the wing mirrors inside the 2.48 m bay. Long vans
            # cannot be angled as much as compact cars.
            lateral=1.196-m.l*c-(m.w+.098)*s
            if lateral<.005:continue
            Z=z+jitter.uniform(-1,1)*min(.178,lateral)
            # An axle pointing towards the rubber stop must leave room
            # for the tyre chord at the height of the curb, even on a grade.
            rear=(m.front if front else -m.back)*s+(m.track+m.skin)*c
            chord=sqrt(2*m.r*.143-.143**2)
            depth=m.l*s+m.w*c
            gap=max(-.174,depth-2.504,rear+chord-1.696 if stops else -.174)
            limit=min(.343,2.84-depth)
            if gap>=limit:continue
            X=x-side*jitter.uniform(gap,limit)
            box=footprint(X,Z,2*m.w+.229,2*m.l+.105,yaw)
            if any(collision(box,b,.084) for j,b in enumerate(blocked) if j!=index):continue
            pose=tyre_plane(m,X,Z,yaw)
            if not pose:continue
            blocked[index]=box
            row.update(pose)
            varied+=1
            break
    print('STALLS resettled',varied,'of',len(stalls))
def slots(data,garden):
    """Use the same stalls as block_paving.py. Preserve lane sight lines,
    ramp landings, wheel stops and the four soft shoulders at the gates.
    Reject ground under tyres with >7 mm departure from a common plane.
    """
    parked=[];blocked=[];r=Random(490876)
    for t in data['towers']:
        x,_,z=tr(t['gate'],t['at'],t['yaw'])
        blocked.append(footprint(x,z,3.26,4.5,t['yaw']))
    for key in data["volumes"]:
        x,y,z=key["at"];w,h,d=key["size"]
        if y+h*.5<grade_at(x,z)+.17 or y-h*.5>grade_at(x,z)+2.2:continue
        blocked.append(footprint(x,z,w,d,key["yaw"]))
    for t,x,z,*more in STOPS:
        if t not in (1370,1741):blocked.append(footprint(x,z,.76,.76))
    for t in garden['plants']:
        if t['model']>4:continue
        x,_,z=t['at']
        blocked.append(footprint(x,z,.75,.75))
    stalls=[]
    for x,z1,z2 in PARK_ROW:
        for j in range(int((z2-z1)/2.48)):
            z=z1+j*2.48
            if not stall_open(x,z):continue
            # Maintain the busy parking rows after reserving tree pits.
            if r.random()<.058:continue
            kind=r.choices(range(7),weights=(29,25,10,12,10,9,5))[0];m=model(kind)
            side=PARK_BACK[x]
            yaw=90*side*(1 if r.random()<.39 else -1)+r.uniform(-2.45,2.45)
            # Wheel stops at +/-1.793, vehicle centres are shifted outward.
            X=x-r.uniform(.164,.21)*side;Z=z+r.uniform(-.029,.029)
            rect0=footprint(X,Z,2*m.w+.229,2*m.l+.105,yaw)
            if any(collision(rect0,b,.084) for b in blocked):continue
            pose=tyre_plane(m,X,Z,yaw)
            if not pose:continue
            shade=r.choices(range(7),weights=(32,27,16,7,8,6,4))[0] if kind!=6 else r.choice((0,0,1,4))
            stalls.append((x,z,len(blocked),j%5))
            blocked.append(rect0)
            parked.append(dict(model=kind,**pose,finish=shade,wear=round(r.uniform(.02,.95),3),glass=round(r.uniform(.21,.63),3)))
    vary_stalls(parked,blocked,stalls)
    # Keep the side-street mix independent of the covered deck.
    pick=Random(37491)
    for l,u in BAYS:
        for x in range(l+3,u,6):
            if pick.random()<.19:continue
            kind=pick.choice([0,1,1,2,3,4,5])
            m=model(kind)
            X=x+pick.uniform(-.227,.247);Z=-23.005
            yaw=90+pick.uniform(-.89,.89)
            if m.w+.018*m.l>.995:continue
            box=footprint(X,Z,2*m.w+.146,2*m.l+.147,yaw)
            if any(collision(box,b,.095) for b in blocked):continue
            pose=tyre_plane(m,X,Z,yaw)
            if not pose:continue
            blocked.append(box)
            parked.append(dict(model=kind,**pose,finish=pick.choice([0,0,1,1,2,3,5]),wear=round(pick.random(),3),glass=.431))
    from block_perimeter import kerb_cars
    kerb_cars(model,tyre_plane,parked,blocked)
    # Floor -1: only the middle bay between yellow posts can hold a tall
    # van on the two main aisles. Keep four lateral routes across the deck,
    # leaving the lower thresholds free for wheelchairs and the bike ramp.
    lower=[]
    for key in data["volumes"]:
        x,y,z=key["at"];w,h,d=key["size"]
        if y+h*.5<park_at(x,z)+.154 or y-h*.5>park_at(x,z)+2.27:continue
        lower.append(footprint(x,z,w,d,key["yaw"]))
    for x in range(-33,33,10):
        for block in range(94,176,8):
            if block in (94,126,142,174):continue
            for z in (block+1.583,block+4.015,block+6.417):
                if r.random()<.17:continue
                if any(inside(x,z,(a-5,b+5,c-8,d+8)) for a,b,c,d in RAMPS):continue
                if any((x-u)**2+(z-v)**2<15 for t,u,v,*_ in STOPS if t in (1370,1741)):continue
                kind=r.choices(range(7),weights=(28,26,12,13,9,8,4))[0]
                m=model(kind)
                yaw=r.choice((-90,90))+r.uniform(-1.05,1.05)
                rect0=footprint(x,z,2*m.w+.19,2*m.l+.135,yaw)
                if any(collision(rect0,b,.04) for b in lower):continue
                pose=tyre_plane(m,x,z,yaw,True)
                if not pose:continue
                lower.append(rect0)
                parked.append(dict(model=kind,**pose,
                    finish=r.choices(range(7),weights=(34,28,16,6,8,6,2))[0],wear=round(r.uniform(.03,.78),3),
                    glass=round(r.uniform(.26,.64),3),lower=True))
    # Dedicated apron on the far edge of the access road, away from the ramp.
    parked.append(dict(model=7,**tyre_plane(model(7),14.28,115.77,-90),finish=7,wear=.16,glass=.45))
    return parked

def motor_pool(output=U,tree_root=U):
    output.mkdir(parents=True,exist_ok=True)
    data=json.loads((U/'Plans.json').read_text('utf8'))
    garden=json.loads((tree_root/'Grove.json').read_text('utf8'))
    listing=slots(data,garden)
    families=[];total=0
    with open(output/'SummerLot.valleymesh','wb') as file,gzip.GzipFile(fileobj=file,mode='wb',mtime=0,compresslevel=5,filename='') as g:
        g.write(struct.pack('<4si',b'VCM1',len(TABLE)*7))
        for i in range(len(TABLE)):
            m=model(i);counts=[]
            for j in range(3):
                p=Shell(f'{m.name}_{j}',j)
                if i==7:
                    from block_shuttle import minibus
                    minibus(p,m)
                else:
                    for make in (coach,roof,ends,flatbed,tyres,fitout,rear_view):make(p,m)
                strips=(p,p.glass) if j<2 else (p,)
                if not j:fragments=p.fragments
                if j==2:strips+=tuple(fragments)
                for layer in strips:
                    counts.append(layer.write(g,7*i+len(counts)));total+=counts[-1]
                assert min(q[2] for q in p.p)>-.002
            families.append(dict(label=m.name,size=xyz(m.w*2,m.h,m.l*2),
               profile=[m.a,m.b,m.c,m.d,m.sill,m.k,m.waist,m.top],
               tyres=[m.front,m.back,m.r,m.track,m.skin],counts=counts))
            print('LOT',m.name,counts,sum(x['model']==i for x in listing))
    from block_deck import bake
    bake(output,data,listing,families)
    print('MOTOR POOL',total,'triangles',len(listing),'cars')
    (output/'Parking.json').write_text(json.dumps(dict(models=families,cars=listing),separators=(',',':')),'utf8')
if __name__=='__main__':motor_pool()
