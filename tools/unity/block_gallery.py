"""Fictional through-gallery. Local metres, +z faces the open forecourt.

The wall profile and covered gallery refer to the user's walk at 42:52-44:22.
No unit layout or personal marks. The two cross passages and dimensional
registration are gameplay decisions. Stairs use continuous contact planes.
"""
from block_geometry import *
from math import atan2, degrees, hypot

PAINT=(7,'dadcd7')
SKIRT=(7,'aeb7b6')
DADO=(7,'717772')
CEIL=(7,'d6d8d3')
METAL=(6,'878983')
STEEL=(6,'b3b5b2')
MILK=(6,'eaece7')
DARK=(6,'464948')
BRASS=(6,'a0925c')
GRATE=(12,'454d49')

def arcade(body,join,detail,offset,yaw,d,bw,ground,lintel):
    # Two straight soldier lanes align with the three metre nav sampling.
    # Keep the upper floors closed. Limit collision to structural profiles.
    left=2.5*bw
    right=1.5*bw-.545
    depth=d*.5-.264
    back=3.35
    floor=gallery_level()
    base=floor-offset[1]
    under=base+2.72
    slab=.185
    assert under+slab<lintel and d>12.6
    def limit(u,y,v,w,h,l,pitch=0,name='Gallery'):
        solid(tr((u,y,v),offset,yaw),(w,h,l),'indoorStone',yaw,kind=name,tilt=pitch)
    def volume(color,u,y,v,w,h,l,role='Gallery'):
        body.box(color,u,y,v,w,h,l)
        limit(u,y,v,w,h,l,name=role)
    # Air under the lintel is real. Neither the old foundation nor the
    # long elevation collision covers the new footprint.
    volume(CEIL,0,(lintel+under)*.5,0,left*2,lintel-under,2*depth,'GallerySoffit')
    volume(PAINT,0,(base+under)*.5,(back-depth)*.5,right*2,under-base,back+depth)
    volume((7,'9b9790'),0,(base-2.28)*.5,0,left*2,base+2.28,depth*2,'GalleryFloor')
    # One reveal band and shadow gap beneath each floor slab.
    for sign in (-1,1):
        body.box((7,'a0aaa9'),0,under+.168,sign*(depth+.018),left*2,.285,.055)
        join.box(METAL,0,under+.019,sign*(depth+.036),left*2,.046,.052)
        # Return walls against both end piers.
        body.box(PAINT,sign*(left-.037),base+1.36,0,.083,2.72,2*depth)
        join.box(SKIRT,sign*(left-.083),base+.442,0,.014,.884,2*depth-.01)
        join.box(DADO,sign*(left-.091),base+.062,0,.024,.124,2*depth-.01)
        join.box(SKIRT,sign*(right+.011),base+.446,(back-depth)*.5,.032,.892,back+depth)
        join.box(DADO,sign*(right+.032),base+.063,(back-depth)*.5,.028,.126,back+depth)
        # Guard wall along the open corridor. Cast coping and separate base.
        if sign==1:
            volume(SKIRT,0,base+.531,depth-.137,2*right,1.062,.25)
            join.box((7,'dfdfd8'),0,base+1.084,depth-.137,2*right+.042,.053,.314)
            join.box((7,'646962'),0,base+.099,depth-.276,2*right,.19,.033)
            join.box((6,'8d938e'),0,base+1.035,depth+.001,2*right,.021,.03)
        # Household doors and metal frames remain sealed on the rear.
        else:
            join.box((7,'b2b7b4'),0,base+.48,sign*depth,2*right,.935,.033,61)
    join.box(SKIRT,0,base+.44,back+.014,2*right,.88,.032)
    join.box(DADO,0,base+.06,back+.038,2*right,.12,.022)
    # Mineral mix terrazzo, irregular tile tones, recessed dark joints.
    # Common slab underneath joins the two exits without a void.
    for zone,(a,b,v0,v1) in enumerate(((-left+.085,-right-.034,-depth,depth),
            (right+.034,left-.085,-depth,depth),(-right-.033,right+.033,back+.042,depth-.259))):
        nu=max(1,round((b-a)/1.08));nv=max(1,round((v1-v0)/1.04))
        w=(b-a)/nu;l=(v1-v0)/nv
        for i in range(nu):
            for j in range(nv):
                u=a+(i+.5)*w;v=v0+(j+.5)*l
                tint=('c2bcb0','c7c1b4','bebbb2','c5bfb6','bcb6aa')[(i*7+j*3+i*j)%5]
                join.box((7,tint),u,base+.004,v,w-.009,.009,l-.009,1)
        for sign in (-1,1):
            line=a+.193 if sign<0 else b-.193
            if zone<2:join.box((7,'958977'),line,base+.011,0,.034,.005,v1-v0,1)
    bays(body,join,detail,base,under,back,bw,depth)
    for side in (-1,1):
        u=side*(2*bw-.2725)
        # Keep the visible step nosings within half a rise of capsule soles.
        for sign in (-1,1):
            run=1.62
            edge=(depth+run)*sign
            low=min(ground(u+off,edge) for off in (-bw*.49,0,bw*.49))-.014
            height=base-low
            assert .03<height<.91
            stair=sign>0
            approach(body,join,detail,limit,u,base,low,depth,run,side,sign,bw+.425,stair)
        for v in (-depth+.15,back-.113):
            pipe=side*(left-.174)
            join.rod(MILK,(pipe,base,v),(pipe,under,v),.066,n=10)
            for h in (.17,.92,2.26):
                detail.rod(METAL,(pipe,base+h,v),(pipe,base+h+.04,v),.077,n=10)
        for v in (-4.28,0,4.29):fixture(join,detail,u,under,v)

def fixture(join,bits,u,top,v):
    # Ribbed frosted cover and a short mounting chase, no per-light cost.
    join.box((6,'999e9d'),u,top-.026,v,.658,.055,.194)
    join.box((6,'e7e5d4'),u,top-.077,v,.598,.063,.146)
    for j in range(7):
        bits.box(MILK,u+(j-3)*.077,top-.108,v,.008,.011,.14)

def bays(body,join,bits,base,under,v,bw,depth):
    for i in (-1,0,1):
        x=i*(bw-.27)
        # Painted steel door. No legible identifying marks.
        a=x+1.016
        face=v+.072
        join.box((6,'646f6a'),a,base+1.062,face,1.105,2.154,.128)
        join.box((6,('bfc3bc','a6afa8','b9b9ae')[i+1]),a,base+1.025,face+.064,.984,2.044,.055)
        bits.box((6,'555850'),a,base+.025,face+.101,1.03,.049,.117)
        bits.rod(BRASS,(a-.374,base+.964,face+.083),(a-.374,base+.964,face+.143),.036,n=8)
        bits.box(BRASS,a-.30,base+.963,face+.147,.189,.028,.038)
        bits.box((6,'88867d'),a,base+1.938,face+.112,.187,.093,.064)
        # Recessed two-light window. Fine wire bars and external drip lip.
        a=x-.669
        join.box(STEEL,a,base+1.566,v+.04,1.696,1.147,.138)
        join.plate((1,'47605f'),a,base+1.56,v+.12,1.572,1.028)
        join.box(METAL,a,base+1.549,v+.129,.048,1.076,.042)
        join.box(MILK,a,base+.979,v+.145,1.817,.055,.292)
        for j in range(-5,6):
            bits.box((6,'909892'),a+j*.14,base+1.564,v+.186,.016,1.098,.022)
        for level in [1.046,2.089]:
            bits.box(METAL,a,base+level,v+.179,1.646,.033,.037)
        fixture(join,bits,x-.898,under,4.716)
        join.box((7,'e1e2d8'),x,under-.096,4.649,.187,.209,2.59)
        # Only the utility grilles face the north service lane.
        join.box(STEEL,x,base+1.278,-depth-.054,1.691,.571,.133)
        join.box(GRATE,x,base+1.279,-depth-.137,1.58,.474,.053)
        for j in range(-2,3):
            bits.box((6,'656c6d'),x,base+1.278+j*.082,-depth-.177,1.58,.017,.073)
    for side in (-1,1):
        a=side*(1.5*bw-.545)
        join.box((7,'ccd0cd'),a,base+1.366,v+.15,.29,2.72,.36)
        join.box(SKIRT,a,base+.438,v+.17,.312,.885,.374)

def approach(body,join,detail,limit,u,top,low,depth,run,side,sign,w,stair):
    height=top-low
    # Unity's pitch rotates +z downward. Align the top of the box
    # (not its centre) to the ramp's contact chord.
    pitch=sign*degrees(atan2(height,run))
    thick=.145
    length=hypot(height,run)
    du=height/length
    dy=run/length
    center=sign*(depth+run*.5)
    limit(u,(top+low-thick*dy)*.5,center-sign*thick*du*.5,w,thick,length,pitch,'GalleryEntry')
    a=u-w*.5
    b=u+w*.5
    c=depth*sign
    f=(depth+run)*sign
    if stair:
        count=max(1,math.ceil(height/.16))
        rise=height/count
        for k in range(count):
            h=top-(k+.5)*rise
            z=c+sign*(k+.5)*run/count
            body.box((7,'b4b0a7'),u,(h+low-.16)*.5,z,w,h-low+.16,run/count+.001)
            join.box((7,'6f7269'),u,h+.003,z+sign*(run/count*.5-.053),w-.05,.007,.057,1)
    else:
        body.face([(a,top,c),(b,top,c),(b,low,f),(a,low,f)],(7,'bfb9ab'))
        for x in (a,b):
            pts=[(x,top,c),(x,low,f),(x,low-.21,f),(x,low-.21,c)]
            body.face(pts if x==b else pts[::-1],(7,'7c807a'))
        for i in range(1,7):
            q=i/7
            detail.box((7,'89887c'),u,top-height*q+.003,c+sign*run*q,w-.08,.007,.022,1)
    if not side:return  # The shared landing has its own two cheek walls.
    # A side handrail returns into the pier. Keep the whole clear width
    # against the two transit lanes, including a player carrying a prop.
    x=u+side*(w*.5-.055)
    rail=[]
    for t in (.06,.915):
        v=c+sign*t*run
        y=top-t*height
        join.rod(METAL,(x,y-.06,v),(x,y+.861,v),.026,n=8)
        detail.rod(DARK,(x,y-.035,v),(x,y+.034,v),.053,n=8)
        rail.append((x,y+.86,v))
    join.rod(STEEL,*rail,.037,n=10)
    limit(x,top+.403-height*.47,center,.1,.91,run*.934,pitch,'GalleryRail')
