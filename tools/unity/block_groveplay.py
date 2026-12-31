"""Two play islands beside the east pine walk.
Derived from the public equipment visible at 08:55, 09:05, and 09:45.
Paving follows grade. The slide stays in a single movable damage group.
"""
from block_play import *

OCHRE=(0,'ec9352')
MAROON=(6,'922e3a')
CREAM=(6,'e0d9c7')

def pads():
    from block_walk import deckface
    p=Painted('TwinsMat')
    for j,x in enumerate((117.54,125.23)):
        def at(k,d):
            phi=pi*2*k/64
            return x+3.308*d*cos(phi),246.4+6.976*d*sin(phi)
        def petal(k):
            return .419+.105*cos(pi*12*k/64+.35)
        for k in range(64):
            for t in range(12):
                def row(u,n):
                    a=petal(u)
                    if n<=3:return n*.063
                    if n<=6:return .189+(a-.189)*(n-3)/3
                    return a+(1-a)*(n-6)/6
                q=[at(k,row(k,t)),at(k,row(k,t+1)),at(k+1,row(k+1,t+1))]
                if t:q.append(at(k+1,row(k+1,t)))
                c='c49565' if j and t<3 else 'ab5550' if j and t<6 else '548370'
                deckface(p,q,(17,c),.038)
            deckface(p,[at(k,1),at(k,1.016),at(k+1,1.016),at(k+1,1)],(7,'d1c8a9'),.056)
    # Between the rubber pads the footpath pinches to one metre.
    # Lead the paving through the break in the fence, then flare out
    # again towards the shade. Do not leave the bench across the gate.
    def side(z,d):
        a=max(0,1-((z-246.4)/7.11)**2)**.5
        w=min(1.08,3.845-3.364*a)
        return 121.385+d*w,z
    for j in range(56):
        z=232.66+j*.413
        for u,w,c,h in [(-1,-.91,(7,'b8a996'),.044),(-.91,.91,(16,'b59681'),.034),(.91,1,(7,'b8a996'),.044)]:
            deckface(p,[side(z,u),side(z+.413,u),side(z+.413,w),side(z,w)],c,h)
    place(p.name,style=95,kind='PlayMat',limit=149)

def chute():
    p=Painted('CurlTower')
    contacts=[]
    top=1.679
    for s in (-1,1):
        for t in (-1,1):
            x=.681*s;z=.699*t
            pole(p,CREAM,(x,-.13,z),(x,top+1.723,z),.055,10)
            pole(p,BLUE,(x,.09,z),(x,top-.092,z),.06,10)
            contacts.append((x,1.673,z,.114,3.538,.112))
    p.box((6,'463e3f'),0,top-.07,0,1.429,.147,1.49)
    contacts.append((0,top-.059,0,1.419,.143,1.474))
    dome(p,LEMON,0,top+1.662,0,1.238,.897,4)
    for s in (-1,1):
        x=s*.663
        for z in (-.527,.527):
            p.box(RED,x,top+.463,z,.076,.796,.237)
        for y in (.086,.849):
            pole(p,RED,(x,top+y,-.649),(x,top+y,.652),.04,8)
        for i in range(6):pole(p,MAROON,(x,top+.064,i*.152-.38),(x,top+.873,i*.152-.38),.019)
        contacts.append((x,top+.428,0,.062,.861,1.283))
    for j in range(9):
        z=2.833-.241*j
        y=(j+1)*top/9
        p.box((0,'594b42'),0,y-.057,z,.928,.114,.286)
        p.box(LEMON,0,y+.001,z+.114,.89,.006,.022)
        contacts.append((0,y-.089,z,.933,.193,.246))
    for s in (-1,1):
        for h in (0,.761):
            pole(p,BLUE if not h else MAROON,(s*.488,h+.056,2.978),(s*.488,h+top,.711),.034)
        for k in range(5):
            y=.056+(top-.056)*k/4;z=2.978-2.267*k/4
            pole(p,MAROON,(s*.488,y,z),(s*.488,y+.776,z),.022)
    def track(i,u=0,v=0,segments=32):
        t=i/segments
        a=3.641*t
        r=.896+u
        return .896-r*cos(a),top-.754*(1-cos(pi*t))+v,-.735-r*sin(a)
    # Swept, banked chute, lips, closed underside and both end returns.
    profile=[(-.428,.253),(-.372,.268),(-.331,.219),(-.28,.054),(-.2,.003),
             (.209,.003),(.285,.046),(.348,.224),(.377,.266),(.424,.26),
             (.381,.056),(.292,-.029),(.213,-.047),(-.211,-.047),(-.364,.046)]
    for i in range(32):
        a=Vector(track(i));b=Vector(track(i+1))
        for k in range(len(profile)):
            q=[track(i,*profile[k-1]),track(i,*profile[k]),
               track(i+1,*profile[k]),track(i+1,*profile[k-1])]
            p.face(q[::-1],OCHRE if k<10 else (0,'c9753a'))
        if i%2==0:
            d=Vector(track(i+2))-a
            c=a+d*.5
            turn=math.degrees(math.atan2(d.x,d.z))
            tilt=-math.degrees(math.atan2(d.y,math.hypot(d.x,d.z)))
            contacts.append((c.x,c.y-.056,c.z,.763,.101,d.length+.021,turn,tilt))
    for i in (0,32):
        for k in range(len(profile)):
            v=[track(i,0,-.022),track(i,*profile[k]),track(i,*profile[k-1])]
            p.face(v if i==0 else v[::-1],OCHRE)
    for t in (8,21,29):
        x,y,z=track(t)
        pole(p,ROPE,(x,-.16,z),(x,y-.028,z),.055,8)
        contacts.append((x,y*.5-.079,z,.109,y+.09,.11))
    # Bowed red ladder, with separate rungs instead of a continuous shield.
    for s in (-1,1):
        for j in range(10):
            def arc(k,t):
                a=k*pi/20
                return -.687-1.692*sin(a),1.742*cos(a)-.067,s*.367*t
            pole(p,MAROON,arc(j,1),arc(j+1,1),.029)
            if s>0 and j:
                pole(p,MAROON,arc(j,1),arc(j,-1),.023)
                x,y,_=arc(j,1);contacts.append((x,y,0,.052,.049,.774))
    cast(p.name,'Climber',117.535,247.837,0,[],eyes=176)
    at=pieces[-1]['at'];tag=pieces[-1]['group']
    for x,y,z,w,h,d,*rotation in contacts:
        yaw,slope=rotation if rotation else (0,0)
        solid(tr((x,y,z),at,0),(w,h,d),'plastic',yaw,tag,'Climber',slope)

def rocker():
    p=Painted('SpringHorse')
    for k in range(56):
        def spring(n):
            a=n*pi/6
            return .093*cos(a),.032+.369*(n/56),.093*sin(a)
        pole(p,FERN,spring(k),spring(k+1),.021,6)
    pole(p,ROPE,(0,-.113,0),(0,.062,0),.141,9)
    pole(p,BLUE,(0,.396,-.322),(0,.442,.182),.114,9)
    pole(p,CREAM,(0,.431,.141),(0,.736,.208),.122,10)
    pole(p,CREAM,(0,.71,.134),(0,.663,.421),.139,10)
    pole(p,RED,(-.19,.639,.157),(.19,.639,.157),.023)
    pole(p,BLACK,(-.189,.335,.106),(.189,.335,.106),.018)
    for s in (-1,1):
        pole(p,CREAM,(s*.072,.794,.209),(s*.115,.889,.208),.028)
        pole(p,BLACK,(s*.107,.721,.298),(s*.142,.721,.298),.022)
    p.box((0,'dfae55'),0,.563,-.067,.248,.051,.353)
    cast(p.name,'Toy',125.44,250.44,-24,[(0,.413,.018,.253,.866,.679)],'plastic',eyes=93)

def islands():
    pads();chute();rocker()
    cast('swing','Swing',125.253,244.637,-7,[(s*1.969,1.268,0,.12,2.581,1.522) for s in (-1,1)]
        +[(s*.921,.457,0,.547,.083,.221) for s in (-1,1)],eyes=146)
    cast('see','Seesaw',117.494,242.148,61,[(s*1.081,.62+s*.249,0,1.077,.391,.34) for s in (-1,0,1)])
    cast('shade','Rest',121.403,257.415,181,
        [(1.475*s,1.3,1.36*t,.162,2.647,.171) for t in [-1,1] for s in [-1,1]]
        +[(s*1.225,.297,0,.248,.398,2.438) for s in (-1,1)]+[(0,2.722,0,4.162,.288,3.91)],'wood',eyes=210)
    for x,z,a in [(116.53,255.35,184),(126.53,255.32,183),(117.69,238.1,0)]:
        cast('seat0','Bench',x,z,a,[(0,.328,0,1.866,.37,.522),(0,.667,-.245,1.857,.46,.092)],'wood')
