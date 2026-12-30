"""Pre-2005 apartment facade and entrance kit. Run through upper_lower.py.
Dimensions are game-space observations; all numbers on buildings are fictional.
Occupied units have closed doors. Public areas remain traversable. No occupied home is mapped.
"""
from block_geometry import *
from block_mural import mural,number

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
        number(self,x,y,z,message,h,c)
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
    # Give only ordinary apartment glass a deep reveal. Leave shop panes,
    # stair cores and elevators on their existing optical materials.
    color=(mode+(30 if balcony else 40),shade(tint,rng.uniform(.85,1.12)))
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
    # Half-open sashes shadow the insect screen in the second channel.
    # Use the bay coordinates, not a new draw from the building RNG.
    folded=abs(int(x*97+y*53+z*17))%29
    if folded<6 and n>=2:
        step=w/n
        direction=1 if folded%2 else -1
        corner=x-direction*(w*.5-.036)
        gap=(.271+.068*folded)*step
        sill=y-h*.5
        sash.plate((4,'293737'),corner+direction*gap*.5,y,z+.111,gap,h-.082)
        u=corner+direction*gap
        sash.box(FRAME,u,y,z+.184,.052,h-.065,.067,60)
        sash.box((6,'636867'),u,y-.058,z+.222,.018,.199,.038,59)
        if folded in (2,3):
            sash.plate((2,'b9b5aa'),u+direction*(step-gap)*.492,y,z+.134,step-gap-.093,h-.126)
    if level<3 and detail:
        full=w/n;u=x+rng.choice([-1,1])*(w-full)/2
        if rng.random()<.66 and folded>=6:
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
            bot=y-h*.5+.024
            detail.box((6,'656d61'),pot,bot-.035,z+.243,.485,.071,.204)
            detail.rod((7,'a76245'),(pot,bot,z+.239),(pot,bot+.184,z+.239),.064,.087,n=9)
            detail.rod((7,'b96a47'),(pot,bot+.178,z+.239),(pot,bot+.209,z+.239),.097,.097,n=9)
            for j in range(7):
                a=j*2.4
                detail.rod((14,rng.choice(['4e6430','6e8348','465e2f'])),(pot,bot+.207,z+.239),
                           (pot+.154*cos(a),bot+rng.uniform(.32,.52),z+.247+.076*sin(a)),.034,.005,n=4)
    if balcony:
        sash.box(RAIL,x,y-h*.5+.986,z+.332,w+.08,.043,.055,11)
        if level>=3:
            # Upper balustrades seen from other flats, not just pavement.
            # Thin pilasters on one plane avoid thousands of little tubes.
            bands=max(4,round(w/.174))
            guard=y-h*.5
            for k in range(1,bands):
                sash.plate(RAIL,x+w*(k/bands-.5),guard+.513,z+.34,.021,.866)
            sash.plate(RAIL,x,guard+.085,z+.344,w,.044)
            sash.plate((6,'babebc'),x,guard+.906,z+.344,w,.025)
            for j in range(n+1):
                sash.plate(RAIL,x+w*(j/n-.5),y-h*.5+.467,z+.329,.037,.953)
        if level>0 and rng.random()<.122:
            side=rng.choice([-1,1])
            # Mount the condenser outside the rails and carry both loads
            # back to the slab with a pair of steel angle brackets.
            u=x+side*(w*.5-.541)
            sill=y-h*.5
            sash.box((6,'c2c3b7'),u,sill+.308,z+.656,.849,.541,.451)
            sash.plate((5,'b8b9af'),u,sill+.308,z+.884,.794,.469)
            for sign in (-1,1):
                sx=u+sign*.293
                sash.box((6,'737975'),sx,sill+.012,z+.545,.061,.051,.689)
                sash.rod((6,'6d7575'),(sx,sill-.144,z+.255),(sx,sill,z+.704),.023,n=5)
            if level<4:
                sx=u-side*.373
                detail.rod((6,'cfc8ae'),(sx,sill+.314,z+.431),(sx,sill+.506,z+.21),.024,n=6)
                detail.rod((6,'d6d0ba'),(sx,sill+.508,z+.21),(sx,sill+.506,z+.065),.024,n=6)
        elif level>0 and rng.random()<.059:
            for j in range(rng.randint(1,3)):
                a=x-w*.19+.64*j
                fabric=rng.choice(['f4eddd','d68876','8aa6bf','d8cd83'])
                length=rng.uniform(.51,.82)
                # Fold both ends over the rail, with the far end shorter.
                # Use the textile finish rather than a reflective window.
                top=y-.5*h+1.018
                start=z+.302
                for k in range(6):
                    def wrap(m,t):
                        v=m/6
                        X=a+(v-.5)*(.454+.055*t)
                        wave=.014*cos(v*4*pi)
                        if t==0:return X,top-length-.041*v,z+.441+wave
                        if t==1:return X,top+.005*sin(6*v),z+.416+wave*.36
                        if t==2:return X,top-.003,start
                        return X,top-.28-.02*v,start-.035+wave*.38
                    for t in range(3):
                        q=[wrap(k,t),wrap(k+1,t),wrap(k+1,t+1),wrap(k,t+1)]
                        sash.face(q,(0,shade(fabric,.954+.035*sin(k*2))))
                        sash.face(q[::-1],(0,shade(fabric,.728)))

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
    from block_storeys import assembly,flight_level
    first=flight_level(index,house)-base
    top=first+flights*H
    face=d*.5-.56
    depth=face-.584
    # White concrete and continuous edges from the 10:41 / 13:25 upward
    # views. Alternating lift return colour identifies each courtyard.
    plaster=rand.choice(['e4e3dd','eaddd5','e4e6e2','dfdad7'] if g else ['eae7df','e4dfd9','ece9e1','e5e2de'])
    skirt=rand.choice(['caafac','ccb1ae','afaeb2'] if g else ['dac0b9','cda9a6','cfb5b5','cfbdaf'])
    tint=rand.choice(['ad8282','819caa','a88787'] if g else ['e5c8bc','9daec3','c99697','ccc8a2'])
    body=Painted(uid)
    join=Painted(uid+'J')
    bits=Painted(uid+'D')
    place(uid,offset,yaw,style=95,kind='Block',group=uid)
    place(uid+'J',offset,yaw,style=95,kind='Balcony',group=uid,limit=225)
    place(uid+'D',offset,yaw,style=95,kind='Porch',group=uid,limit=72)
    portals=2 if w>=40 else 1
    bay_count=max(5,round(w/4.49))
    if portals==1 and bay_count%2==0:bay_count-=1
    n=bay_count
    lobby=[n//2] if portals==1 else [int(n*.24),n-1-int(n*.24)]
    bw=(w-.78)/n
    walking=index==GALLERY_WING
    assembly(index,house,body,join,bits,offset,first,bw,n,ground,plaster,skirt,tint)
    if not g:
        notch=bw*(1.5 if n%2 else 1)
        for s in (-1,1):
            x0,x1=sorted((s*3.48,s*notch))
            body.box(tint,(x0+x1)*.5,(first+top)*.5,d*.5-.543,x1-x0,top-first,.928)
            join.rod(RAIL,((x0+x1)*.5,first,d*.5-.028),((x0+x1)*.5,top,d*.5-.028),.059,n=8)
    body.box((7,'92968b'),0,top-.14,0,w+.51,.39,d+.34,63)
    body.box('75966c' if g else 'dadbcb',0,top+.067,0,w-.115,.067,d-.011,1)
    for s in (-1,1):
        body.box(plaster,s*w*.5,top+.413,0,.24,.891,d+.297,61)
        body.box(plaster,0,top+.422,s*face*1.065,w-.168,.912,.248,61)
        join.box((6,'89897e'),0,top+.904,s*face*1.065,w-.12,.08,.312,61)
    for s in (-1,1):
        body.side(s,s*(w*.5+.028))
        join.side(s,s*(w*.5+.028))
        mural(body,join,index,no,first,top,H,d,g,plaster)
        for u in (-1,1):
            for i in range(5):
                t=u*(d*.5-.673-.164*i)
                join.box(shade(plaster,.858),t,first+H*1.412,.023,.048,H*2.72,.057,57)
        for sign in (-1,1):
            body.box(tint,sign*(d*.5-1.27),(first+top)*.5,.014,.315,top-first,.17,57)
            join.rod((6,'999688'),(sign*3.26,first-.2,.084),(sign*3.26,top-.1,.084),.068,n=7)
    for p in [body,join]:p.frame()
    for rot in (0,180):
        rear=rot>0
        for p in (body,join,bits):p.frame((0,0,0),rot)
        for j in range(n):
            bx=(j-(n-1)*.5)*bw
            if (g and not rear) or abs(bx)<3.48+bw*.5-.001:continue
            stair=rear and j in lobby
            opened=walking and abs(j-n//2)<=2
            sill=first+H if opened else first
            edge=face-(.147 if stair else .021 if rear else 0)
            longway=not rear and not stair
            if rear and stair:
                body.box(plaster,bx,(top+sill)*.5,edge-.198,bw-.52,top-sill,.556,61)
            else:
                band=first+H*3.04
                body.box(skirt,bx,(sill+band)*.5,edge-.505,bw-.02,band-sill,1.01,59)
                body.box(plaster,bx,(top+first+H*3.04)*.5,edge-.502,bw-.02,top-first-H*3.04,1.01,59)
            if (not stair or rear) and not opened:
                y=ground(bx*(-1 if rear else 1),(d*.5)*(-1 if rear else 1))
                if first>y+.46:
                    join.box((7,'99938b'),bx,y+.203,d*.5-.251,1.24,.379,.114,59)
                    join.plate(VENT,bx,y+.204,d*.5-.189,1.10,.263)
                    for k in (-.08,0,.08):
                        bits.box(RAIL,bx,y+.2+k,d*.5-.176,1.119,.013,.046,11)
            if longway or stair or g and rear:
                core=tint if stair else plaster
                u=bx-bw*.5+.021
                body.box(core,u,(sill+top)*.5,edge-.203,.244,top-sill,.799,57)
                # Ribbed reveals, projecting tie caps, drip seams and drain clips.
                if not stair and j%2==0:
                    for dx in (-.069,0,.069):
                        join.box(shade(plaster,.87),u+dx,(sill+top)*.5,edge+.204,.028,top-sill,.027,57)
                    for floor in range(int(opened),min(5,flights)):
                        bits.box(RAIL,u,first+H*floor+.296,edge+.223,.203,.069,.044,57)
            if j%2==0:
                u=bx-bw*.5+.11
                join.rod((6,'a5a59d'),(u,sill,edge+.247),(u,top,edge+.247),.065,n=7)
                for level in range(int(opened),flights):
                    join.box((6,'72736c'),u,first+level*H+.29,edge+.247,.158,.07,.143,60)
                gp=ground(u*(-1 if rear else 1),(edge+.245)*(-1 if rear else 1))
                if opened:
                    bits.rod((6,'96918b'),(u,sill-.12,edge+.247),(u,sill+.06,edge+.247),.087,n=7)
                else:
                    bits.rod((6,'96918b'),(u,gp+.074,edge+.396),(u,first+.146,edge+.247),.067,n=7)
            for level in range(flights):
                by=first+H*level
                if level==0 and (opened or stair and not rear):continue
                # Gallery wings have open access galleries on one face
                # and proper glazed balconies on the reverse elevation.
                b=(longway and (j+index)%5!=2) or (rear and g and not stair)
                winw=min(2.09,bw*.46) if stair else bw-(.39 if b else 1.12)
                winh=2.2 if b else 1.608 if stair else 1.42 if rear else 1.713
                zin=edge+(.079 if stair and rear else 0)
                joinery(body,join,bits,bx,by+(1.394 if b else 1.499),zin,winw,winh,rand,g,b,level)
                if rear and not stair and not b:
                    body.plate((1,'647d7f'),bx+bw*.41,by+1.73,zin+.025,.494,.78)
                if b:
                    body.box(shade(skirt if level<3 else plaster,.959),bx,by+.078,edge+.119,bw+.012,.26,.498,11)
        if rear:
            for l in range(1,flights):
                for side in (-1,1):
                    body.box('c1c5be' if l>2 else skirt,side*(w*.25+1.704),first+H*l,face+.031,w*.5-3.599,.189,.611,59)
    for p in (body,join,bits):p.frame()
    # Keep projections in the same object space. Avoid colliders on thin
    # individual details that would catch vehicles and helmets.

def towers():
    for index,h in enumerate(HOUSES):tower(index,h)
