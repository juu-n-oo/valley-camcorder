"""Pre-2005 apartment facade and entrance kit. Run through upper_lower.py.
Dimensions are game-space observations; all numbers on buildings are fictional.
The door and the glazing are closed surfaces. No occupied home is mapped.
"""
from block_geometry import *

# Each face carries a flat surface treatment and a local decal frame.
# Exposed reveals, railings, drip edges and recessed openings remain geometry.
class Painted(Part):
    def __init__(self,key):
        assert key not in shapes
        super().__init__(key)
        shapes[key]=self
    def face(self,pts,color,uv=None):
        if len(color)==2 and isinstance(color[0],int):
            mode,color=color
            uv=[(mode*2+u,v) for u,v in [(0,0),(1,0),(1,1),(0,1)][:len(pts)]]
        super().face(pts,color,uv)
    def plate(self,c,x,y,z,w,h):
        a=x-w/2;b=x+w/2;l=y-h/2;k=y+h/2
        self.face([(a,l,z),(b,l,z),(b,k,z),(a,k,z)],c)
    def sign(self,x,y,z,message,h,c):
        # Seven broad nail-on bars per digit, with a half-gap on the arris.
        codes=('abcdef','bc','abged','abgcd','fgbc','afgcd','afgecd','abc','abcdefg','afgbcd')
        chars=str(message)
        for i,d in enumerate(chars):
            cx=x-h*(i-(len(chars)-1)*.5)*.707
            for segment in codes[int(d)]:
                u,v=[(0,.46),(.246,.23),(.246,-.23),(0,-.46),(-.246,-.23),(-.246,.23),(0,0)][ord(segment)-97]
                self.box(c,cx-h*u,y+h*v,z,.103*h if u else .474*h,.429*h if u else .092*h,.024,59)
    def side(self,sign,x):
        self.frame((x,0,0),90*sign)

FRAME=(6,'d2d5cb')
RAIL=(6,'858782')
GLASS=(1,'4c7575')
SLATE=(7,'645d56')
BLACK=(6,'3c4241')
PALE='efeee5'
VENT=(12,'403e38')
H=2.81

def joinery(core,sash,detail,x,y,z,w,h,rng,gallery,balcony,level):
    # House-to-house differences in afternoon reflections, nets and curtains.
    tint=rng.choice(('739698','557975','416c71','407a74','5d8d91') if gallery else
                    ('568780','548179','457274','456e6f','50877f','5a8081'))
    selection=rng.random()
    mode=1 if selection<.53 else 2 if selection<.73 else 3 if selection<.85 else 4
    if mode in (2,3):tint=rng.choice(['a79c85','99aaa1','899b9f','a49288','a39c91','78999b'])
    color=(mode,shade(tint,rng.uniform(.86,1.12)))
    # A box with actual reveals and a separate sunken glazing face.
    core.box((0,'c8ccbe' if gallery else 'd8d5c8'),x,y,z-.064,w+.163,h+.156,.275,51)
    # Keep dark recesses and the primary sliding division visible in the distance.
    core.plate((6,'4d5a55'),x,y,z+.078,w+.052,h+.05)
    core.plate(color,x,y,z+.096,w,h)
    if balcony:
        core.box((6,'b7bdb4'),x,y+.015,z+.15,w+.19,.069,.13,11)
        n=max(3,round(w/1.17))
    else:n=2
    sash.box(FRAME,x,y+h*.5+.04,z+.132,w+.211,.092,.23,59)
    sash.box((7,'b7b8ac'),x,y-h*.5-.05,z+.146,w+.22,.105,.27,59)
    for j in range(n+1):
        u=x-w*.5+w*j/n
        sash.box(FRAME,u,y,z+.112,.068 if j in (0,n) else .049,h+.007,.114,56)
    if level<3 and detail:
        full=w/n;u=x+rng.choice([-1,1])*(w-full)/2
        if rng.random()<.66:
            detail.plate((4,tint),u,y,z+.12,full-.086,h-.015)
        for side in (-1,1):
            detail.box(BLACK,x+side*(w*.5-.051),y,z+.139,.015,h,.034,8)
        detail.box((6,'89918c'),x,y-h*.5+.032,z+.17,w+.114,.042,.071,11)
        if balcony:
            # The protective rail has a real shadow gap ahead of the window.
            for bar in (0,1):
                detail.box(RAIL,x,y-h*.5+.07+bar*.902,z+.375,w+.046,.038,.052,59)
            for a in range(1+int(w/.145)):
                u=x-w*.5+w*a/int(w/.145)
                detail.box(RAIL,u,y-h*.5+.51,z+.375,.022,.872,.029,60)
            for side in (-1,1):
                detail.box(RAIL,x+side*w*.5,y-h*.5+.972,z+.26,.044,.038,.24)
        if balcony and rng.random()<.22:
            pot=x+rng.uniform(-.28,.28)*w
            bot=y-h*.5+.056
            detail.rod((7,'a76245'),(pot,bot,z+.281),(pot,bot+.21,z+.281),.083,.129,n=7)
            for j in range(7):
                a=j*2.4
                detail.rod((14,rng.choice(['4e6430','6e8348','465e2f'])),(pot,bot+.21,z+.28),
                           (pot+.16*cos(a),bot+rng.uniform(.32,.52),z+.28+.098*sin(a)),.034,.005,n=4)
    if balcony:
        sash.box(RAIL,x,y-h*.5+.986,z+.332,w+.08,.043,.055,11)
        if level>=3:
            for j in range(n+1):
                sash.plate(RAIL,x+w*(j/n-.5),y-h*.5+.467,z+.329,.037,.953)
        if level>0 and rng.random()<.122:
            side=rng.choice([-1,1])
            sash.box((6,'c2c3b7'),x+side*(w/2-.52),y-h/2+.304,z+.439,.849,.541,.451,59)
            sash.plate((5,'b8b9af'),x+side*(w/2-.52),y-h/2+.304,z+.667,.794,.469)
        elif level>0 and rng.random()<.059:
            for j in range(rng.randint(1,3)):
                a=x-w*.19+.64*j
                fabric=rng.choice(['f4eddd','d68876','8aa6bf','d8cd83'])
                length=rng.uniform(.51,.82)
                sash.face([(a-.214,y+.02-length,z+.418),(a+.231,y+.02-length-.052,z+.425),
                           (a+.246,y+.02,z+.361),(a-.257,y+.02,z+.361)],(2,fabric))

def entry(core,trim,bits,rng,bx,by,edge,unit,gallery):
    # Localised at the actual threshold. Recessed glass, lift directory,
    # mailbox bank and two lights under a cast concrete entrance canopy.
    wall='888f92' if gallery else '8d6c59'
    core.box((7,wall),bx,by+1.28,edge+.26,5.19,3.52,.74,57)
    core.box((7,'525a59'),bx,by+2.976,edge+1.654,5.96,.344,3.51)
    trim.box((6,'bcb9a6'),bx,by+3.126,edge+1.673,6.041,.105,3.58)
    trim.box((11,'ddd9ca'),bx,by+2.817,edge+1.698,5.53,.052,3.095,2)
    for side in (-1,1):
        u=bx+side*2.546
        core.box((7,wall),u,by+1.119,edge+2.825,.481,3.483,.497)
        trim.box((7,'555452'),u,by+.024,edge+2.825,.548,.409,.561)
        bits.box((6,'605f56'),bx+side*1.16,by+2.732,edge+2.13,.668,.076,.192)
        bits.box((13,'ffffdc'),bx+side*1.16,by+2.692,edge+2.133,.625,.028,.156)
    core.plate((8,'263f42'),bx,by+1.236,edge+.638,3.032,2.537)
    for dx in [-1.54,-.92,0,.92,1.54]:
        trim.box((6,'a7a496'),bx+dx,by+1.233,edge+.668,.06,2.538,.091)
    trim.box((6,'92938e'),bx,by+2.169,edge+.676,3.086,.072,.113)
    trim.box((7,'adaeb0'),bx,by+.045,edge+.691,3.19,.132,.245)
    for dx in [-.112,.112]:
        bits.rod(FRAME,(bx+dx,by+.866,edge+.771),(bx+dx,by+1.366,edge+.771),.021)
        for dy in [.882,1.35]:
            bits.rod(FRAME,(bx+dx,by+dy,edge+.664),(bx+dx,by+dy,edge+.771),.019)
    trim.box((6,'24433f'),bx,by+2.934,edge+3.431,1.634,.298,.074,59)
    trim.sign(bx,by+2.934,edge+3.481,unit,.192,(6,'f8e7b8'))
    for row in range(5):
        for j in range(3):
            px=bx-1.929-(j-1)*.245
            py=by+.857+row*.172
            bits.box((6,rng.choice(('bbc0be','bdbeb5','acaeab'))),px,py,edge+.715,.236,.161,.193,59)
            bits.plate(BLACK,px,py+.032,edge+.816,.178,.025)
            bits.plate(FRAME,px+.068,py-.033,edge+.817,.036,.036)
    bits.box((6,'5a666a'),bx+1.927,by+1.254,edge+.702,.317,.432,.149)
    bits.plate((6,'28302d'),bx+1.927,by+1.317,edge+.785,.25,.23)
    # No codes, names or personal information.
    bits.plate((6,'a0a58c'),bx+1.927,by+1.167,edge+.786,.193,.048)

def tower(index,house):
    x,z,w,d,flights,yaw,category,_=house
    rand=random.Random(5860+index*97)
    no=301+index
    g=category=='gallery'
    uid='Court%02d'%index
    base=grade_at(x,z)
    offset=(x,base,z)
    def ground(u,v):
        gx,_,gz=tr((u,0,v),offset,yaw)
        return grade_at(gx,gz)-base
    def box(a,b,c,wid,h,dep,bank='outdoorStone'):
        solid(tr((a,b,c),offset,yaw),(wid,h,dep),bank,yaw,kind='Wing')
    high=max(ground(u,v) for u in [-w*.5,0,w*.5] for v in [-d*.5,d*.5])
    first=high+.678
    top=first+flights*H
    face=d*.5-.56
    depth=face-.584
    plaster=rand.choice(['d9ddda','d9dedb','d6dadb','e3e0d8'] if g else ['e5ddce','e3daca','ebe1d0','dcd8cc'])
    skirt=rand.choice(['9da6a6','889ba0','9ca8ac'] if g else ['bf9886','c99d8c','ba8c78'])
    tint=rand.choice(['bbc9cd','8eaabb','99b2bf'] if g else ['ddbda4','dbb89d','cbb096'])
    body=Painted(uid)
    join=Painted(uid+'J')
    bits=Painted(uid+'D')
    place(uid,offset,yaw,style=95,kind='Block',group=uid)
    place(uid+'J',offset,yaw,style=95,kind='Balcony',group=uid,limit=225)
    place(uid+'D',offset,yaw,style=95,kind='Porch',group=uid,limit=72)
    # Only one structural shell per building. Deepen the footing on the hill.
    body.box(plaster,0,(top+first)*.5,0,w,top-first,d-2.28,61)
    body.box((7,'796f68'),0,(first-2.22)*.5,0,w+.082,first+2.24,d-.533,61)
    body.box((11,skirt),0,first+H*1.41,0,w+.035,H*2.84,d-2.25,60)
    body.box(tint,0,first+H*3.02,0,w+.049,H*.38,d-2.238,60)
    body.box((7,'92968b'),0,top-.14,0,w+.51,.39,d+.34,63)
    body.box('6d8978',0,top+.067,0,w-.115,.067,d-.011,1)
    for s in (-1,1):
        body.box(plaster,s*w*.5,top+.413,0,.24,.891,d+.297,61)
        body.box(plaster,0,top+.422,s*face*1.065,w-.168,.912,.248,61)
        join.box((6,'89897e'),0,top+.904,s*face*1.065,w-.12,.08,.312,61)
    # The collision envelope is aligned with the near guard rails. Keep a
    # foot recess at each entry, preserving the subway garage below lot 2.
    box(0,(top-2.28)*.5,0,w+.038,top+2.28,d-.53)
    for s in (-1,1):
        body.side(s,s*(w*.5+.028))
        join.side(s,s*(w*.5+.028))
        body.sign(0,top-H*2.61,0,no,1.49,(6,'435367' if g else '79524b'))
        body.plate(tint,0,first+2.979*H,.006,d-2.281,.718)
        for sign in (-1,1):
            body.box(tint,sign*(d*.5-1.27),(first+top)*.5,.014,.315,top-first,.17,57)
            join.rod((6,'999688'),(sign*3.26,first-.2,.084),(sign*3.26,top-.1,.084),.068,n=7)
    for p in [body,join]:p.frame()
    portals=2 if w>=40 else 1
    bay_count=max(5,round(w/4.49))
    if portals==1 and bay_count%2==0:bay_count-=1
    n=bay_count
    lobby=[n//2] if portals==1 else [int(n*.24),n-1-int(n*.24)]
    bw=(w-.78)/n
    for rot in (0,180):
        rear=rot>0
        for p in (body,join,bits):p.frame((0,0,0),rot)
        for j in range(n):
            bx=(j-(n-1)*.5)*bw
            stair=j in lobby
            edge=face-(.147 if stair else .021 if rear else 0)
            longway=not rear and not stair
            if not rear and stair:
                # Shaft breaks the skyline; covered entry faces the courtyard.
                t=ground(bx,d*.5+1.83)
                edge=d*.5-.27
                body.box(plaster,bx,top+1.404,.17,bw+.56,2.891,6.29,61)
                body.box((7,'7b776d'),bx,top+2.91,.17,bw+.802,.189,6.51)
                body.plate(VENT,bx,top+1.66,3.321,2.13,.79)
                join.box((6,'929593'),bx+1.02,top+3.306,.55,.917,.83,1.11,61)
                join.rod(RAIL,(bx,top+3.02,.94),(bx,top+5.32,.94),.041,n=6)
                join.rod(RAIL,(bx-1.12,top+4.8,.94),(bx+1.12,top+4.8,.94),.023,n=5)
                body.box(tint,bx,(top+first)*.5,edge-.338,bw-.077,top-first,.67,61)
                entry(body,join,bits,rand,bx,t,edge,no,g)
                box(bx,t+1.356,edge+.369,5.168,3.47,.561,'indoorStone')
                box(bx,t+2.984,edge+1.659,6,.358,3.51,'indoorStone')
                for s in (-1,1):
                    box(bx+s*2.546,t+1.119,edge+2.825,.509,3.483,.519)
            elif rear and stair:
                body.box(plaster,bx,(top+first)*.5,edge-.198,bw-.52,top-first,.556,61)
            else:
                body.box(skirt,bx,first+H*1.52,edge-.505,bw-.02,H*3.04,1.01,59)
                body.box(plaster,bx,(top+first+H*3.04)*.5,edge-.502,bw-.02,top-first-H*3.04,1.01,59)
            if not stair or rear:
                y=ground(bx*(-1 if rear else 1),(d*.5)*(-1 if rear else 1))
                if first>y+.46:
                    join.box((7,'99938b'),bx,y+.203,d*.5-.251,1.24,.379,.114,59)
                    join.plate(VENT,bx,y+.204,d*.5-.189,1.10,.263)
                    for k in (-.08,0,.08):
                        bits.box(RAIL,bx,y+.2+k,d*.5-.176,1.119,.013,.046,11)
            if longway or stair:
                core=tint if stair else plaster
                body.box(core,bx-bw*.5+.021,(first+top)*.5,edge-.212,.218,top-first,.786,57)
            if j%2==0:
                u=bx-bw*.5+.11
                join.rod((6,'a5a59d'),(u,first,edge+.247),(u,top,edge+.247),.065,n=7)
                for level in range(flights):
                    join.box((6,'72736c'),u,first+level*H+.29,edge+.247,.158,.07,.143,60)
                gp=ground(u*(-1 if rear else 1),(edge+.245)*(-1 if rear else 1))
                bits.rod((6,'96918b'),(u,gp+.074,edge+.396),(u,first+.146,edge+.247),.067,n=7)
            for level in range(flights):
                by=first+H*level
                if stair and not rear and level==0:continue
                if g and rear and not stair:
                    body.plate((8,'455358'),bx,by+H*.52,edge+.019,bw-.159,2.093)
                    body.box('d2d7d4' if level>2 else skirt,bx,by+.508,edge+.147,bw-.026,.992,.489,59)
                    join.box(RAIL,bx,by+1.129,edge+.332,bw,.045,.048,11)
                    join.box((6,'9a9991'),bx-bw*.46,by+1.17,edge+.092,.083,2.345,.251,56)
                    continue
                b=longway and (g or (j+index)%5!=2)
                winw=min(2.09,bw*.46) if stair else bw-(.39 if b else 1.12)
                winh=2.2 if b else 1.608 if stair else 1.42 if rear else 1.713
                zin=edge+(.079 if stair and rear else 0)
                joinery(body,join,bits,bx,by+(1.394 if b else 1.499),zin,winw,winh,rand,g,b,level)
                if rear and not stair:
                    body.plate((1,'647d7f'),bx+bw*.41,by+1.73,zin+.025,.494,.78)
                if b:
                    body.box(shade(skirt if level<3 else plaster,.959),bx,by+.078,edge+.119,bw+.012,.26,.498,11)
        if rear:
            for l in range(1,flights):
                body.box('c1c5be' if l>2 else skirt,0,first+H*l,face+.031,w-.582,.189,.611,59)
    for p in (body,join,bits):p.frame()
    # Keep projections in the same object space. Avoid colliders on thin
    # individual details that would catch vehicles and helmets.

def towers():
    for index,h in enumerate(HOUSES):tower(index,h)
