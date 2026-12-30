"""Public access to the common car park. DJI 21:44 through 22:04.
Fit the switchback to the game's existing grade and slab clearance.
The landing, each walking plane and its route share one set of levels.
"""
from block_shell import *

A,B=2.38,6.93
MIDDLE=1.49
RAILING=(6,'a8afa9')
BEAD=(6,'48534f')
PLASTER=(0,'e0ddca')
SKIRT=(6,'657069')
CURB=(7,'c4bcad')
METAL=(6,'696e6d')
DARK=(6,'3b423e')

class Well:
    def __init__(self,i):
        a,b,c,d=OPENINGS[i]
        self.x=(a+b)*.5
        self.start=d if i==2 else c
        self.j=-1 if i==2 else 1
        self.yaw=180 if self.j<0 else 0
        self.h=grade_at(self.x,self.start)+.044
        self.low=park_at(self.x,self.z(A))
        self.mid=self.h-MIDDLE
        self.club='DeckWalk%d'%i
        # The lower approach also passes UNDER the first flight and return.
        assert self.mid-.158>max(park_at(self.x-.94*self.j,self.z(t)) for t in range(2,11))+2.01
    def z(self,t):return self.start+self.j*t
    def at(self,u,y,t):return (self.x+self.j*u,y,self.z(t))
    def base(self,u,t):
        x,_,z=self.at(u,0,t)
        return self.at(u,park_at(x,z),t)
    def flight(self,upper):
        return (-.94,self.h,self.mid,10) if upper else (.94,self.low,self.mid,14)
    def point(self,upper,d):
        u,h0,h1,n=self.flight(upper)
        return self.at(u,h0+(h1-h0)*d,A+(B-A)*d)
    def route(self):
        yield from (self.base(-.94,t) for t in (9.35,7.82,6.59,4.87,2.43,1.16))
        yield self.base(.94,1.16)
        for j in range(6):yield self.point(False,j/5)
        for u in (.94,-.94):yield self.at(u,self.mid,B+.98)
        for j in reversed(range(6)):yield self.point(True,j/5)
        for t in (1.23,.14):yield self.at(-.94,self.h,t)
    def structure(self):
        p=Painted(self.club)
        p.frame((self.x,0,self.start),self.yaw)
        self.p=p
        h=self.h
        # Closed entry wall below the outside pavement. Clear exit at t=10.
        def slab(x,y,t,w,H,d,kind='',c=PLASTER,bank='indoorStone'):
            p.box(c,x,y,t,w,H,d)
            solid(self.at(x,y,t),(w,H,d),bank,self.yaw,kind=kind)
        slab(0,h-1.938,.02,3.96,3.867,.18)
        slab(0,h-.086,A*.5,3.928,.172,A,'StairRest',CURB)
        slab(0,self.mid-.079,(B+10)*.5,3.918,.158,10-B,'StairRest',CURB)
        # Protect the exposed end of the turning landing, not the exit below.
        top=h+1.084
        slab(0,(top+self.mid)*.5,9.961,3.991,top-self.mid,.162)
        p.box(SKIRT,0,self.mid+.066,9.862,3.826,.135,.039)
        p.box(SKIRT,0,self.low+.063,.117,3.816,.161,.035)
        # The two runs differ in rise so that the exit has standing clearance.
        # Close the low void under the lower run and its end with real supports.
        slab(.941,(self.low+self.mid)*.5-.087,B+.09,1.843,self.mid-self.low+.13,.18)
        for s in (-1,1):
            slab(1.968*s,h-1.485,4.991,.161,5.138,10.071)
            p.box(SKIRT,1.877*s,h+.068,A*.5,.022,.138,A)
            p.box(SKIRT,1.877*s,self.mid+.064,(B+9.88)*.5,.022,.128,9.88-B)
            p.box(SKIRT,1.877*s,self.low+.041,4.994,.022,.236,9.988)
            p.box(METAL,1.968*s,h+1.084,4.994,.194,.047,10.084)
            p.box((7,'928576'),2.055*s,h+.092,4.987,.021,.303,10.035)
        for high in (False,True):self.run(high)
        # The median separates the two inclines. Beneath it the return
        # passage runs on the left up to the far garage opening.
        for k in range(10):
            # A stepped central stringer behind the rail.
            crest=h-(k+.5)*MIDDLE/10
            slab(0,(self.low+crest)*.5-.096,A+(k+.5)*(B-A)/10,.089,crest-self.low+.132,(B-A)/10,'',SKIRT)
        tilt=math.degrees(math.atan2(MIDDLE,B-A))
        solid(self.at(-.071,(h+self.mid)*.5+.446,(A+B)*.5),(.068,1.029,math.hypot(B-A,MIDDLE)),
              'metal',self.yaw,kind='StairGuard',tilt=tilt)
        p.box(CURB,-.055,self.mid-.134,B+.068,.078,.27,.316)
        # Fall protection beyond the upper landing and at the turn below.
        solid(self.at(.946,h+.475,A-.042),(1.832,.979,.067),'metal',self.yaw,kind='StairGuard')
        self.banister(.034,A-.042,1.83,A-.042,h,h,5)
        for v in [A,B]:p.box(DARK,-.94,h+.003 if v==A else self.mid+.003,v-.31 if v==A else v+.31,1.78,.006,.031,1)
        # Emergency box, conduit, wall light and catch basin at the entrance.
        p.box((6,'9c3626'),-2.102,h+.635,2.046,.129,.478,.34)
        p.box((6,'672d25'),-2.181,h+.651,2.04,.043,.451,.293)
        p.box(BEAD,-2.057,h+.247,2.046,.036,.333,.026)
        p.box((6,'394854'),1.737,self.mid+1.425,9.764,.194,.41,.104)
        p.box((6,'b04833'),1.732,self.mid+1.418,9.699,.045,.211,.07)
        p.rod(BEAD,(1.728,self.mid+.023,9.751),(1.728,h+.952,9.751),.014,n=6)
        p.box(RAIL,1.681,h+.424,9.795,.292,.113,.137)
        p.box((13,'fff4d5'),1.681,h+.434,9.709,.237,.075,.065)
        p.box((13,'f8f0ce'),0,h-.217,1.147,1.065,.092,.229)
        p.box(BLACK,0,h+.004,.133,3.792,.017,.198)
        for k in range(47):p.box(METAL,(k-23)*.08,h+.016,.137,.042,.012,.197,1)
        # Flush, high-contrast aggregate strips on the upper and lower landings.
        for u,y,t in [(-.94,h,A-.271),(.94,self.mid,B+.278)]:
            p.box((7,'c3aa55'),u,y+.005,t,1.472,.012,.26)
            for v in range(23):
                for j in (-1,0,1):p.box((7,'dfc982'),u+(v-11)*.062,y+.013,t+j*.069,.028,.007,.036,1)
        place(self.club,style=95,kind='WalkWell')
        self.roof()

    def run(self,upper):
        p=self.p
        u,start,stop,count=self.flight(upper)
        ds=(B-A)/count
        dh=(stop-start)/count
        # A thin stair surface rather than a solid ramp filling the basement.
        # Its top face, including the first and last edges, fits the endpoints.
        pitch=math.atan2(start-stop,B-A)
        thick=.158
        solid(self.at(u,(start+stop)*.5-thick*.5/math.cos(pitch),(A+B)*.5),
              (1.796,thick,math.hypot(B-A,start-stop)+.043),'indoorStone',self.yaw,
              kind='StairRun',tilt=math.degrees(pitch))
        for j in range(18):
            f=(17.5-j if upper else j+.5)/18
            stairs.extend(xyz(*self.point(upper,f)))
        for j in range(count):
            t=A+(j+.5)*ds
            y=start+dh*(j+.5)
            # A slight undercut exposes aggregate below the leading edge.
            p.box(CURB,u,y-.116,t,1.806,.232,ds+.002)
            edge=1 if upper else -1
            p.box(SKIRT,u,y-.029,t+edge*(ds/2+.008),1.803,.064,.03)
            for k in (.036,.073):
                p.box((7,'7d796c'),u,y+.002,t+edge*(ds/2-k),1.732,.004,.016,1)
            p.box(SKIRT,edge*-1.842,y+.055,t,.071,.193,ds+.003)
        # Formed soffit follows the incline continuously beneath the steps.
        p.face([(u+du,h-.252,t) for du,h,t in
                [(-.91,start,A),(.91,start,A),(.91,stop,B),(-.91,stop,B)]],PLASTER)
        for dx in (-.894,.894):
            p.box(METAL,u+dx,stop-.157,B,.061,.178,.079)
            for k in (0,.052):
                p.rod(SKIRT,(u+dx,start+.091+k,A),(u+dx,stop+.091+k,B),.034,n=6)
        if upper:self.banister(-.101,A,-.101,B,start,stop,12)
        else:self.banister(.105,A,.105,B,start,stop,12)

    def banister(self,x0,z0,x1,z1,y0,y1,n):
        # Oval returns and separate centre uprights seen at 21:46 and 21:54.
        p=self.p
        def pin(k,h):
            f=k/n
            return (x0+(x1-x0)*f,y0+(y1-y0)*f+h,z0+(z1-z0)*f)
        for h,r in [(.945,.033),(.8,.012)]:
            p.rod(RAILING,pin(0,h),pin(n,h),r,n=9)
        for j in range(n+1):
            p.rod(RAILING,pin(j,-.067),pin(j,.941),.014,n=6,cap=False)
            p.rod(BEAD,pin(j,-.011),pin(j,.026),.036,n=8)
            if j==n:break
            contour=[pin(j+.5+.338*cos(i*pi/5),.63+.14*sin(i*pi/5)) for i in range(6)]
            contour+=[pin(j+.5+.338*cos(i*pi/5),.202+.136*sin(i*pi/5)) for i in range(5,11)]
            for a,b in zip(contour,contour[1:]+contour[:1]):
                p.rod(RAILING,a,b,.009,n=5,cap=False)
    def roof(self):
        key=self.club+'Arch'
        arch=Painted(key)
        arch.frame((self.x,self.h,self.start),self.yaw)
        j=self.j
        if 'WellWindow' not in shapes:
            glazing=Painted('WellWindow')
            glazing.box((2,'75b197'),0,0,0,1,1,.022)
        for s in (-1,1):
            for k in range(7):
                t=k*1.667
                arch.box(BEAD,1.973*s,1.823,t,.086,1.489,.074)
                arch.box(RAILING,2.017*s,1.823,t,.018,1.418,.034)
                if k<6:
                    place('WellWindow',self.at(1.968*s,self.h+1.805,t+.8335),self.yaw+90*s,
                          style=106,kind='Pane',limit=143,scale=(1.605,1.406,1))
            for y in [1.119,2.493]:
                arch.box(BEAD,1.968*s,y,5,.103,.051,10.098)
            arch.box(BEAD,1.968*s,.526,0,.141,1.102,.136)
        for k in range(4):
            arch.box(BEAD,(k-1.5)*1.31,1.802,9.956,.069,1.424,.103)
            if k<3:
                place('WellWindow',self.at((k-1)*1.31,self.h+1.805,9.961),self.yaw,
                      style=106,kind='Pane',limit=143,scale=(1.254,1.405,1))
        def rib(i,t):
            q=i/7-1
            return (2.055*q,2.495+.791*(1-q*q),t)
        for t in (-.379,0,1.667,3.334,5.001,6.668,8.335,10.002,10.16):
            for k in range(14):arch.rod(BEAD,rib(k,t),rib(k+1,t),.039,n=6,cap=False)
        glass=Painted(key+'Glass')
        glass.frame(arch.basis,arch.yaw)
        for k in range(14):
            a,b,c,d=rib(k,-.39),rib(k,10.16),rib(k+1,10.16),rib(k+1,-.39)
            glass.face((a,b,c,d),(15,'63aa88'))
            glass.face((d,c,b,a),(15,'659b79'))
            if k%2==0:arch.rod(BEAD,a,b,.026,n=5,cap=False)
            for t in [0,9.98]:
                e=rib(k,t);f=rib(k+1,t)
                quad=[(e[0],2.477,t),(f[0],2.477,t),f,e]
                glass.face(quad,(15,'659f81'))
                glass.face(quad[::-1],(15,'659f81'))
                if k%2==1:arch.rod(BEAD,quad[0],e,.026,n=5)
        for t in [0,9.974]:
            arch.box(BEAD,0,2.463,t,4.126,.096,.091)
        place(key,style=95,kind='WellFrame',limit=196)
        place(key+'Glass',style=95,kind='Roof',bank='metal')

def pedestrian_well(index):
    Well(index).structure()
