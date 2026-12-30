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

# Local enamel directions. Screen-right is local -X on a +Z-facing plate.
# Use the same stroke draught as the apartment numbers to avoid thin text
# floating in front of the sign or disappearing when read from an angle.
def deck_type(p,word,x,y,z,h,tone):
    from block_mural import draw,bezier
    bowl=[(0,1),(0,0),(.32,0)]+bezier((.32,0),(.82,0),(.82,.49),(.32,.49))[1:]+[(0,.49)]
    glyphs={
        'B':[bowl,[(.32,.49)]+bezier((.32,.49),(.85,.49),(.85,1),(.32,1))[1:]+[(0,1)]],
        'P':[bowl], 'A':[[(0,1),(.31,0),(.384,0),(.708,1)],[(.104,.696),(.583,.696)]],
        'R':[bowl,[(.326,.498),(.668,1)]], 'K':[[(0,0),(0,1)],[(.677,0),(0,.631)],[(.263,.412),(.714,1)]],
        'I':[[[.337,0],[.337,1]]], 'N':[[(0,1),(0,0),(.639,1),(.639,0)]],
        'G':[[[.349+.371*cos(i*pi/14),.501+.49*sin(i*pi/14)] for i in range(25,2,-1)]+[(.691,.503),(.397,.503)]],
        'O':[[(.342+.358*cos(i*pi/9),.5+.486*sin(i*pi/9)) for i in range(19)]],
        'U':[[(0,0),(0,.681)]+bezier((0,.681),(0,1.084),(.692,1.084),(.692,.681))[1:]+[(.692,0)]],
        'T':[[(0,0),(.75,0)],[(.374,0),(.374,1)]]}
    for k,c in enumerate(word):
        u=x-h*.961*(k-(len(word)-1)*.5)
        if c.isdigit():p.sign(u,y,z,c,h,tone)
        elif c!=' ':
            for path in glyphs[c]:draw(p,[(u+(.34-a)*h,y+(.5-b)*h) for a,b in path],z,.116*h,tone)

def overhead(p,i):
    # 21:00. Independent lanes, restrained clearance strip and two
    # circular direction discs hung off the crown, no filled side panels.
    warm=(6,'f6e9ca')
    p.box((6,'283933'),0,3.291,.042,3.515,.611,.093)
    deck_type(p,'PARKING '+('2' if i==0 else '1'),0,3.37,.097,.289,warm)
    sign_ko(p,'지하 주차장',warm,0,3.099,.097,.113,1.19)
    for side in (-1,1):
        x=side*2.308
        p.rod(RAIL,(side*1.28,3.538,.04),(side*1.28,3.805,.04),.019,n=7)
        p.box(RAIL,x,3.435,.056,1.136,.056,.052)
        p.box(RAIL,x,3.099,.056,1.136,.056,.052)
        p.rod((6,'27342f'),(x,3.268,-.061),(x,3.268,.149),.313,n=26)
        p.rod((6,'2b5094' if side<0 else 'b5443d'),(x,3.268,.148),(x,3.268,.169),.285,n=26)
        deck_type(p,'IN' if side<0 else 'OUT',x,3.268,.177,.178 if side<0 else .135,warm)

def parking_numbers(p,a,z,y,j):
    # Column B08 (23:32) and B32 (29:42): orange faces, black rubber
    # shoes, white returns. Index the actual game bays in walking order.
    label='B'+str(1+j+11*((a+33)//10)).zfill(2)
    for s in (-1,1):
        p.frame((a,y,z),90*s)
        p.plate((0,'cd7935'),0,1.853,.375,.716,3.664)
        deck_type(p,label,0,1.584,.381,.207,(0,'2c2620'))
        p.plate((6,'3d3932'),0,.079,.379,.718,.148)
        p.frame((a,y,z),0 if s>0 else 180)
        p.plate((0,'dcdad3'),0,1.862,.367,.702,3.682)
        p.plate((6,'3d3932'),0,.078,.371,.723,.156)
        deck_type(p,label,0,1.584,.376,.206,(0,'302d24'))
        for q in (-1,1):
            p.box((6,'30332f'),.348*q,.663,.352,.072,1.331,.083)
            p.box((6,'47443e'),.348*q,1.33,.352,.072,.023,.084)
            for m in [.111,1.205]:
                p.rod(RAIL,(.348*q,m,.393),(.348*q,m,.398),.011,n=6)
    p.frame()
    if j%4==2:
        # Wall-mounted cabinet and flex hose, kept inside the tyre buffer.
        p.frame((a,y,z),90 if a<0 else -90)
        p.box((6,'a23829'),0,1.107,.428,.313,.455,.104)
        p.box((6,'6b2a20'),0,1.108,.491,.277,.406,.035)
        p.box((6,'e5d4bb'),0,1.209,.52,.211,.082,.026)
        p.rod((6,'b73727'),(.022,.433,.481),(.022,.911,.481),.089,n=12)
        p.rod((6,'c64431'),(.022,.911,.481),(.022,.96,.481),.089,.034,n=12)
        p.box(BLACK,.033,.992,.487,.133,.039,.06)
        p.rod(BLACK,(.105,.624,.503),(.105,.96,.503),.018,n=6)
        p.frame()

def bay_stripes(p,x,z):
    # Same aisle gaps and stall centres as the parked car allocator.
    if z in (94,126,142,174):return
    for v in (z+1.584,z+4,z+6.416):
        if any(inside(x,v,(a-5,b+5,c-8,d+8)) for a,b,c,d in RAMPS):continue
        for edge in (-1,1):
            dz=v+edge*1.208
            if edge==-1 and v-z>2:continue
            for k in range(-2,2):
                p.surface((10,'e3ded1'),x+1.21*k,dz-.049,x+1.21*(k+1),dz+.049,park_at,.021)
        p.surface((10,'e1dbce'),x+2.342,v-1.152,x+2.43,v+1.152,park_at,.021)
        u=x-1.933
        y=park_at(u,v)
        p.box((6,'373934'),u,y+.043,v,.161,.092,1.185)
        p.box((6,'4b4b44'),u,y+.096,v,.112,.032,1.143)
        for s in (-1,1):
            p.box((10,'e6bc49'),u,y+.113,v+.443*s,.071,.007,.092,1)
            p.rod(RAIL,(u,y+.092,v+.324*s),(u,y+.116,v+.324*s),.019,n=6)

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
        overhead(truss,i)
        place(key+'Rail',style=95,kind='CanopyFrame',limit=211)
        # Closure on both verges, direction arrows and broken centre line.
        walls=Painted(key+'Stripe')
        for j in range(span):
            z=start+sign*(j+.5)
            for s in (-1,1):
                x=center+s*half
                y=grade_at(x,z)
                walls.box((0,'99b99f'),x,y+.643,z,.228,.66,1.019)
                walls.box(RAIL,x,y+.989,z,.253,.046,1.03)
                # Pale wash continues from the parapet down the ramp.
                inner=x-s*.117
                height=(j+.5)*3.84/(RAMPS[i][3]-RAMPS[i][2])
                walls.box((0,'a1bba0'),inner,y+.45-height*.5,z,.013,height+1.048,1.006)
                walls.box((6,'456757'),inner-s*.01,y+.627,z,.015,.115,1.002)
                if j%3==0:
                    walls.box((6,'393b35'),inner-s*.024,y+.321-height,z,.038,.48,.227)
                    walls.box((6,'e4be56'),inner-s*.045,y+.443-height,z,.018,.153,.228)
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
            parking_numbers(p,a,z,y,j)
            bay_stripes(marks,a,z)
    for x in range(-35,34,10):
        for z in range(91,180,2):
            if not bay_service(x,z):continue
            y=park_at(x,z)
            marks.box((0,'928c7e'),x,y+3.374,z,.395,.56,2.046)
            for k in range(3):
                p.rod((6,['aa3928','9e9486','656458'][k]),(x+.611+k*.206,y+3.218,z-1.024),
                      (x+.611+k*.206,y+3.218,z+1.023),.046+.015*k,n=6,cap=False)
            if z%6==1:
                p.box(RAIL,x-1.55,y+3.169,z,1.549,.098,.341)
                p.box((6,'e4e4d6'),x-1.55,y+3.121,z,1.551,.013,.354)
                for side in (-1,1):
                    p.rod((13,'edfcff'),(x-2.268,y+3.112,z+.078*side),(x-.823,y+3.112,z+.078*side),.033,n=7)
                    p.rod(BLACK,(x-1.55+.573*side,y+3.177,z),(x-1.55+.573*side,y+3.67,z),.015,n=5)
            if z%6==3:
                p.box((6,'48534f'),x+.815,y+3.116,z,.747,.038,.064)
                for side in (-1,1):
                    p.rod(RAIL,(x+.815+side*.339,y+3.111,z),
                          (x+.815+side*.339,y+3.653,z),.012,n=6)
                for k in range(3):
                    t=x+.611+k*.206
                    p.rod((6,'753527' if k==0 else '747468'),(t,y+3.218,z-.052),(t,y+3.218,z+.052),.058+.015*k,n=8)
    place('DeckTrim',style=105,kind='Basement',limit=92)
    place('DeckSigns',style=105,kind='Basement',limit=152)
def decorate():
    parking_arch();garage_trim()
