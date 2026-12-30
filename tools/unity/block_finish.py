"""Shop house leisure arcade, below-grade entrances and slab detail."""
from block_shell import *
from block_lettering import sign_ko

def canopy_fold(body,bx,swatch,reach,drawn):
    # 05:36, 05:43: short alternating bands between two jointed arms.
    # The front valance hangs independently from the curved fabric.
    reach=reach if drawn else .16
    tone=swatch[1]
    hem=2.486-.188*reach
    beam=6.431+reach
    body.box((6,'73766d'),bx,2.437,6.495,4.424,.09,.11)
    for side in (-1,1):
        x=bx+2.135*side
        elbow=(x-.3*side,2.353-.121*reach,6.51+reach*.48)
        body.rod(RAIL,(x,2.436,6.412),elbow,.021,n=7)
        body.rod(RAIL,elbow,(x,hem-.023,beam-.054),.018,n=7)
        body.box((6,'9d9b88'),*elbow,.078,.049,.065)
    body.rod((6,'b5b2ac'),(bx-2.222,hem-.022,beam-.047),(bx+2.222,hem-.022,beam-.047),.028,n=9)
    pitch=4.458/32
    for k in range(32):
        left=bx-2.229+pitch*k
        col=tone if k%2 else 'f4eed6'
        def sheet(a,h,z,w):
            return (left+a*pitch,h,6.431+z*reach+w)
        for m in range(3):
            t=m/3;u=(m+1)/3
            def edge(q,t):return sheet(q,2.464-.188*reach*t+.022*t-.025*sin(t*pi),t,0)
            seq=[edge(0,u),edge(1,u),edge(1,t),edge(0,t)]
            body.face(seq,(10,shade(col,.94+.05*m)))
            body.face(seq[::-1],(10,shade(col,.559)))
        for j in range(2):
            def fold(q,lower):
                wave=sin((k+q)*pi*.5)
                return sheet(q,hem-(.124+.046*wave if lower else 0),1,(.016*wave-.014) if lower else 0)
            l=j*.5;r=l+.5
            seq=[fold(l,True),fold(r,True),fold(r,False),fold(l,False)]
            body.face(seq,(10,col))
            body.face(seq[::-1],(10,shade(col,.55)))

def commons(body,x,z,name,yaw,height):
    from block_shops import TENANTS
    from block_shopfront import caption, stands
    offset=(x,height,z)
    def block(a,b,c,w,h,d,bank='indoorStone'):
        solid(tr((a,b,c),offset,yaw),(w,h,d),bank,yaw,kind="Shop")
    names=TENANTS[name=='west']
    stands(offset,yaw,name=='west')
    # Designed shopfronts, no brand names, addresses or people.
    colors=['ab2c29','296c6d','25619b','ea983e','1964a5','ad393e','278277','bc6043']
    # Both floor spandrels close at the head of each entrance.
    for rot in (0,180):
        front=0 if rot==0 else 1
        body.frame((0,0,0),rot)
        body.box((9,'945f4f'),0,4.861,6,3.43,3.477,.276)
        block(0,4.861,6*(1-2*front),3.45,3.477,.279)
        body.box((7,'857d73'),0,3.143,6.288,22.32,.26,1.434)
        body.box((7,'d9cebc'),0,6.657,6.05,22.584,.275,1.02)
        body.box((6,'9f9a89'),0,6.87,6.39,22.681,.146,.285)
        body.box((6,'606961'),0,2.695,6.279,3.56,.339,.437)
        body.plate((13,'f4da90'),0,2.683,6.503,2.568,.266)
        sign_ko(body,'상가',(6,'334948'),0,2.68,6.511,.2,1.25)
        for level in (0,1):
            for j in range(4):
                y=3.33*level
                bx=(-1 if j<2 else 1)*(3.952+4.521*(j in (0,3)))
                idx=level*4+front*2+int((j>=2)!=bool(front))
                canopy=(6,colors[(idx+front*2)%len(colors)])
                for k in range(4):
                    dx=(k-1.5)*1.052
                    # The breakable display panes expose the shop and occupants.
                    body.box((6,'747e77'),bx+dx-.512,y+1.446,6.242,.04,1.836,.09)
                    body.box((6,'666e67'),bx+dx,y+1.856,6.234,1.032,.043,.054,11)
                    if not level and (k+j)%2==0:
                        # Pale vertical striping behind the panes, one shaded
                        # storefront awning has been rolled away for the summer.
                        if k!=0:
                            for m in range(3):
                                body.plate((6,colors[(m+j+k+1)%8]),bx+dx,y+.68+m*.213,6.218,.892,.169)
                            body.plate((10,'ddd9bc'),bx+dx,y+.852,6.227,.594,.367)
                            sign_ko(body,('세일' if j%2 else '할인'),(6,'b12323'),bx+dx,y+.862,6.231,.183,.98)
                        else:
                            body.box((6,'d6ccb1'),bx+dx,1.634,6.246,.505,.065,.062)
                            body.rod(RAIL,(bx+dx+.31,.79,6.303),(bx+dx+.31,1.489,6.303),.029)
                body.box((7,'aea594'),bx,y+.409,6.159,4.494,.165,.304)
                caption(body,bx,y,idx+8*int(name=='west'),j,names[idx],canopy)
                if not level:
                    canopy_fold(body,bx,canopy,1.338 if front else 1.617,(j+front)%4!=0)
    body.frame()
    # Public walkway. White enamel rail flanking an open stair void.
    for s in (-1,1):
        u=-9+s*1.677
        a=(u,1.029,3.86)
        b=(u,4.311,-3.252)
        body.rod(RAIL,a,b,.056,n=12)
        for j in range(18):
            h=(j+1)*.185;tz=3.76-j*.392
            body.rod(RAIL,(u,h-.095,tz),(u,h+.914,tz),.022,n=6)
    for j in range(18):
        if j%2==1:
            h=(j+1)*.185-.098
            body.plate((10,colors[(j//2)%8]),-9,h,3.961-j*.392,2.844,.163)
            sign_ko(body,names[(j//2)%8],(10,'ece3cf'),-9,h,3.971-j*.392,.139,1.77)
    # Guard rail for the upper hall, kept away from the clear landing.
    body.rod(RAIL,(-7.025,4.33,5.77),(-7.025,4.33,-3.04),.053)
    block(-7.025,3.808,1.36,.094,1.011,8.77,'metal')
    for j in range(42):
        body.rod(RAIL,(-7.025,3.255,5.742-j*.212),(-7.025,4.33,5.742-j*.212),.021,n=6)
    for base_level in (0,3.33):
        for s in [-1,1]:
            body.box((6,'59695d'),2.408,base_level+2.969,s*5.728,4.275,.123,.264)
        for u in [-4,-.05,4]:
            body.box((6,'a1a098'),u,base_level+2.94,0,1.831,.183,.351)
            body.box((13,'ffffe1'),u,base_level+2.842,0,1.791,.039,.328)

def parking_arch():
    # Continuous arched teal polycarbonate roof with aluminium ribs.
    for i,(left,right,lo,hi) in enumerate(OPENINGS[:2]):
        key='Crown_%d'%i
        shell=Painted(key)
        truss=Painted(key+'Rail')
        start=hi if i==0 else lo
        sign=-1 if i==0 else 1
        center=(left+right)/2
        half=(right-left)/2
        span=hi-lo
        def line(q,t):
            x=center+q*(half+.215)
            z=start+t*sign
            return x,grade_at(x,z)+2.809+1.12*(1-q*q),z
        for a in range(0,span,3):
            for strip in range(14):
                a0=strip/7-1;b0=(strip+1)/7-1
                pts=[line(q,t) for q,t in [(a0,a),(a0,a+3),(b0,a+3),(b0,a)]]
                if sign<0:pts.reverse()
                shell.face(pts,(15,'459c77'))
                shell.face(pts[::-1],(15,'427a62'))
        place(key,style=95,kind='Roof')
        for j in range(0,span+1,3):
            for a in range(14):
                pts=[Vector(line(-1+k/7,j)) for k in (a,a+1)]
                truss.rod((6,'305849'),*pts,.073,n=6,cap=False)
            z=start+sign*j
            for side in (left,right):
                y=grade_at(side,z)
                truss.box((6,'2c5b4a'),side,y+1.641,z,.145,2.89,.154)
                truss.box((6,'343d3a'),side,y+.561,z,.21,.426,.247)
                truss.rod((6,'275949'),(side,y+2.006,z),(side+.984*(1 if side==left else -1),y+3.174,z),.05,n=6)
                if j%6==0:
                    truss.box((6,'f4dfae'),side,y+1.754,z,.176,.113,.16)
        for k in range(-6,7,2):
            for j in range(0,span,3):
                p,q=[Vector(line(k/7,t))-Vector((0,.045,0)) for t in (j,j+3)]
                truss.rod((6,'34745c'),p,q,.036,n=5,cap=False)
        truss.frame((center,grade_at(center,start),start),180*i)
        truss.box((6,'264e40'),0,3.426,.098,3.851,.532,.18)
        truss.plate((6,'f4d582'),0,3.419,.195,3.75,.434)
        sign_ko(truss,'지하 주차장',(6,'2c433e'),0,3.409,.215,.337,1.26)
        for s in (-1,1):
            truss.box(BLACK,s*2.168,3.214,.04,.271,.581,.136)
            truss.rod((13,'e5644c' if s==-1 else '63e591'),(s*2.168,3.253,.106),(s*2.168,3.253,.165),.106,n=10)
        place(key+'Rail',style=95,kind='CanopyFrame',limit=211)
        # Closure on both verges, direction arrows and broken centre line.
        walls=Painted(key+'Stripe')
        for j in range(span):
            z=start+sign*(j+.5)
            for s in (-1,1):
                x=center+s*half
                y=grade_at(x,z)
                walls.box('6d9a78',x,y+.643,z,.228,.66,1.019)
                walls.box(RAIL,x,y+.989,z,.253,.046,1.03)
                if j%3==0:walls.box((6,'f0e0a2'),x-s*.128,y+.661,z,.04,.144,.16)
                solid((x,y+.733,z),(.218,.491,.997),'metal')
            def pave(x,z):
                return grade_at(x,z)-(z-start)*sign*3.84/(RAMPS[i][3]-RAMPS[i][2])
            if j%4!=0:walls.surface((10,'efda79'),center-.073,z-.5,center+.073,z+.5,pave,.032)
        nz=start-sign*1.316
        for j in range(8):
            x=center-4+j
            walls.surface((10,'eee7d4' if j%2 else 'e1ac46'),x,nz-.527,x+1,nz+.527,grade_at,.065)
        for side in (-1,1):
            pts=[]
            for u,t in [(-.16,-1.57),(-.16,.167),(-.78,-.38),(0,1.577),(.78,-.38),(.16,.167),(.16,-1.57)]:
                x=center+1.981*side-u*side
                z=start-sign*(3.812+t*side)
                pts.append((x,grade_at(x,z)+.066,z))
            for a,b,c in [(0,1,5),(0,5,6),(2,3,1),(1,3,5),(5,3,4)]:
                tri=[pts[k] for k in (a,b,c)]
                if (Vector(tri[1])-Vector(tri[0])).cross(Vector(tri[2])-Vector(tri[0])).y<0:tri.reverse()
                walls.face((tri),(10,'e7e1cc'))
        place(key+'Stripe',style=95,kind='Kerb')

def garage_trim():
    # Yellow pillar banding, flexible corner guards, expansion joints,
    # overhead trunking and just enough dropped hardware over each light.
    p=Painted('DeckTrim')
    # Film 22:30 / 28:00 / 29:10. Ochre plinth, white walls, dark kickboard.
    for x0,z0,count,ang in [(-38,90,36,0),(34,180,36,180),(-38,180,45,90),(34,90,45,-90)]:
        for j in range(count):
            x,_,z=tr((1+2*j,0,0),(x0,0,z0),ang)
            p.frame((x,park_at(x,z),z),ang)
            p.box((0,'d49c3d'),0,.693,.127,2.001,1.259,.051)
            p.box((6,'393932'),0,.063,.136,2.001,.195,.065)
            p.box((6,'aea899'),0,1.332,.152,2.001,.019,.023)
            if j%8==1:
                p.box((6,'666960'),-.256,.894,.166,.026,1.637,.032)
                p.box((6,'a9aaa2'),-.271,1.671,.262,.396,.593,.216)
                p.box((6,'434641'),-.139,1.601,.377,.022,.113,.028)
    p.frame()
    marks=Painted('DeckSigns')
    for a in range(-33,33,10):
        for j,z in enumerate(range(94,176,8)):
            if any(inside(a,z,(x1-1,x2+1,z1-1,z2+1)) for x1,x2,z1,z2 in RAMPS):continue
            y=park_at(a,z)
            for sign in (-1,1):
                for q in (-1,1):
                    p.box((6,'383b38'),a+.349*q,y+.688,z+.349*sign,.079,1.363,.081)
                    p.box((10,'f6d44a'),a+.349*q,y+1.16,z+.349*sign,.088,.135,.092)
                p.frame((a,y,z),0 if sign>0 else 180)
                p.plate((0,'bf7036'),0,1.894,.368,.691,3.728)
                p.plate((10,'db873d'),0,2.014,.373,.689,.968)
                p.sign(0,2.057,.382,str(j+1).zfill(2),.357,(10,'f4efe4'))
                p.frame()
            for k in range(3):
                z1=z+.39+k*2.428
                if z1>=178 or any(inside(a,z1,(x1-4,x2+4,z1_-1,z2+1)) for x1,x2,z1_,z2 in RAMPS):continue
                for x in [a-2,a,a+2]:
                    marks.surface((10,'ddd8c8'),x-1,z1-.057,x+1,z1+.057,park_at,.038)
    for x in range(-35,34,10):
        for z in range(91,180,2):
            if not bay_service(x,z):continue
            y=park_at(x,z)
            marks.box((0,'928c7e'),x,y+3.374,z,.395,.56,2.046)
            for k in range(3):
                p.rod((6,['8e4736','bbac8f','656458'][k]),(x+.611+k*.206,y+3.218,z-1.024),
                      (x+.611+k*.206,y+3.218,z+1.023),.046+.015*k,n=6,cap=False)
            if z%6==1:
                p.box(RAIL,x-1.55,y+3.169,z,1.549,.098,.341)
                p.box((6,'e4e4d6'),x-1.55,y+3.121,z,1.551,.013,.354)
                for side in (-1,1):
                    p.rod((13,'edfcff'),(x-2.268,y+3.112,z+.078*side),(x-.823,y+3.112,z+.078*side),.033,n=7)
                    p.rod(BLACK,(x-1.55+.573*side,y+3.177,z),(x-1.55+.573*side,y+3.67,z),.015,n=5)
            if z%6==3:
                p.box((6,'ded7bf'),x+.815,y+3.225,z,.742,.227,.039)
    place('DeckTrim',style=105,kind='Basement',limit=92)
    place('DeckSigns',style=105,kind='Basement',limit=152)
def decorate():
    parking_arch();garage_trim()
