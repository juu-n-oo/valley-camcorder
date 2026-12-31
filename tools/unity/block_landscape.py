"""Blender source for summer plantings in Upper Block and Lower Block.
All stems and leaves exist in 3D. Coarser levels use the same branch seeds
so a stand cannot rotate when its draw distance changes. +Y is vertical in
the Unity file. Planting coordinates do not contain GPS data.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from block_geometry import *
from block_paving import BEDS, YARDS, PARK_ROW, game_y, tile, MEDIANS, SHOULDERS, PARK_PITS
from block_yard import footprint, collision
from mathutils import Vector as V
from math import pi, sin, cos, sqrt
from random import Random
UP=V((0,1,0))
TAU=pi*2
GOLD=pi*(3-sqrt(5))
def ahead(a):
    return V((cos(a),0,sin(a)))
def blend(a,b,t):
    return tuple(round(x+(y-x)*t) for x,y in zip(pigment(a),pigment(b)))
def stem(p,line,radii,c,segments=7,strand=0,cap=True):
    """An uneven tapered sweep with a stable frame through the crotches."""
    last=None;u=None;distance=0
    for i,(root,r) in enumerate(zip(line,radii)):
        axis=(line[min(i+1,len(line)-1)]-line[max(i-1,0)]).normalized()
        if u is None:u=axis.orthogonal().normalized()
        else:u=(u-u.dot(axis)*axis).normalized()
        v=axis.cross(u)
        ring=[]
        for j in range(segments):
            t=TAU*j/segments
            f=1+.081*cos(3*t+strand)+.041*sin(5*t+i*.45+strand)
            ring.append(root+(u*cos(t)+v*sin(t))*r*f)
        if last:
            end=distance+(line[i]-line[i-1]).length
            for j in range(segments):
                k=(j+1)%segments
                tint=shade(c,.94+.085*cos(j*5.674+strand))
                p.face([last[j],last[k],ring[k],ring[j]],tint,
                       [(j/segments,distance),((j+1)/segments,distance),
                        ((j+1)/segments,end),(j/segments,end)])
            distance=end
        elif cap:
            for j in range(1,segments-1):p.face([ring[0],ring[j+1],ring[j]],c,[(0,0)]*3)
        last=ring
    if cap:
        for j in range(1,segments-1):p.face([last[0],last[j],last[j+1]],c,[(0,0)]*3)
def blade(p,a,axis,span,bend,mode,pig):
    # Fold each blade. Midrib, blade tip, shoot and underside respond
    # differently to light and gusts, even when seen from behind.
    b=a+axis
    e=a+axis*.46
    f=e+span+bend;g=e-span+bend
    k=mode*2.
    p.face([a,b,f],pig,[(k+.5,0),(k+.5,1),(k+.99,.46)])
    p.face([g,b,a],pig,[(k+.01,.46),(k+.5,1),(k+.5,0)])
def fan(p,a,axis,span,bend,mode,pig):
    # Spreading maidenhair blade with a notch in the outer edge.
    k=mode*2.
    h=None
    for s,t in [(-1,.79),(-.73,.935),(-.19,1),(0,.875),(.18,1),(.67,.945),(1,.8)]:
        q=a+axis*t+span*s+bend*(s*s)
        if h is not None:p.face([a,h,q],pig,[(k+.5,0),(k+.5+.493*prev,t0),(k+.5+.493*s,t)])
        h=q;prev=s;t0=t
COLORS={
    'elm':('385729','81a346','685b4d'),
    'pine':('283e25','608843','864d34'),
    'fan':('3d6230','a0b348','5e5649'),
    'hedge':('214025','69863a','68573d'),
    'azalea':('264429','73984a','6b553e'),
    'sedge':('496237','8ea941','7f6e49')
}
def wood(p,kind,seed,level):
    rng=Random(seed)
    dark,sun,bark=COLORS[kind]
    pine=kind=='pine'; maiden=kind=='fan'
    height=9.47 if pine else 8.678 if maiden else 8.035
    width=2.377 if pine else 2.112 if maiden else 3.619
    lean=rng.uniform(.33,.718) if pine else rng.uniform(.133,.354)
    tilt=ahead(rng.uniform(0,TAU))
    def axis(t):
        wiggle=tilt*(lean*t+sin(11*t)*lean*.196)+ahead(seed+t*8)*(.13*t)
        return UP*(height*t)+wiggle
    trunk=[-.031,0,.043,.122,.278,.41,.51,.66,.744,.823,.921]
    if not pine and not maiden:trunk=trunk[:7]
    if level>=2:trunk=trunk[::2]
    d=.195 if pine else .151 if maiden else .221
    radii=[d*(max(.083,1.044-max(t,0)*1.018)+.441*max(0,1-abs(t)/.068)) for t in trunk]
    p.links=[axis(t) for t in (0,.122,.278,.51)]
    stem(p,[axis(t) for t in trunk],radii,bark,(13,9,6,5)[level],seed)
    if level==0:
        for k in range(8):
            to=ahead(k*GOLD+seed)
            scale=1+.28*sin(3*k)
            start=UP*d*.97
            stem(p,[start,to*d*.93+UP*.084,to*d*1.75+UP*.026,to*(d*3.58*scale)-UP*.087],
                 [d*.818,d*.63,d*.36,d*.162],shade(bark,.772),6,k)
    # Seeds for larger branches are independent of the twig level.
    points=[]
    heads=20 if pine else 19 if maiden else 13
    for k in range(heads):
        r=Random(seed*142+k)
        h=k/(heads-1)
        phi=k*GOLD+seed+r.uniform(-.32,.37)
        direction=ahead(phi);cross=ahead(phi+pi/2)
        base=.371+.509*h if pine else .281+.535*h if maiden else .236+.229*h
        a=axis(base)
        r0=d*(.38-.162*h if maiden or pine else .5-.218*h)
        out=width*r.uniform(.78,1.11)*((1-h*.79)**.645 if pine or maiden else (1-.72*h**2.74))
        length=out*.895
        rise=height*((.147-.047*h if pine else .234-.109*h if maiden else .317+.218*h)+r.uniform(-.048,.054))
        b=a+direction*length*.233+UP*rise*(.143 if pine else .36)+cross*r.uniform(-.16,.16)
        c=a+direction*length*.662+UP*rise*(.349 if pine else .729)+cross*r.uniform(-.26,.26)
        tip=a+direction*length+UP*rise
        if level==3:
            if k%3==0:stem(p,[a,c],[r0*.93,.037],bark,3,k,False)
            # Retain the exact branch centreline. Stagger folded clusters in
            # depth instead of rotating an image towards the observer.
            for j in range(3):
                t=.29+j*.337
                base=b.lerp(c,t/.46) if t<.46 else c.lerp(tip,(t-.46)/.54)
                for m in range(3 if pine or maiden else 4):
                    v=ahead(phi+GOLD*m+1.19*j)
                    line=(direction*.44+v+UP*(r.uniform(-.13,.55) if pine else r.uniform(-.32,.93))).normalized()
                    s=r.uniform(.86,1.38)*(.858 if maiden or pine else 1)
                    wing=(UP.cross(line)+UP*r.uniform(-.72,.72)).normalized()
                    col=blend(dark,sun,min(1,max(0,.244+(base.y/height-.46)*.87+r.uniform(-.23,.29))))
                    blade(p,base-line*.11,line*s,wing*s*(.283 if pine else .393),-UP*s*.194,
                          3 if pine else 1,col)
            continue
        if level<2:
            stem(p,[a,b,c,tip],[r0,r0*.783,r0*.474,r0*.142],shade(bark,.931),(7,5)[level],k,False)
        else:stem(p,[a,c,tip],[r0,r0*.572,.018],bark,4,k,False)
        tips=5 if pine else 6 if maiden else 9
        for j in range(tips):
            t=(j+.68)/tips
            start=c.lerp(tip,(t-.393)/.607) if t>.393 else b.lerp(c,t/.393)
            side=(-1 if j%2 else 1)
            length=r.uniform(.43,.911)*(.77 if maiden else 1)
            arc=direction*.327+cross*(side*(1-t*.367)*length)+UP*(r.uniform(.099,.473) if pine else r.uniform(.26,.94))
            end=start+arc
            elbow=start+arc*.583+cross*.06-UP*.084
            if level==0:stem(p,[start,elbow,end],[r0*.307,.017,.004],bark,4,j,False)
            elif level==1 and j%2==0:stem(p,[start,end],[r0*.29,.008],bark,3,j,False)
            points.append((end,direction+cross*side*.717,seed*10027+97*k+j))
        points.append((tip,direction,seed*10231+271*k))
    for end,direction,id in points:
        radius=.657 if pine else .555 if maiden else .86
        pairs=(8,5,3)[level]
        for k in range(pairs):
            r=Random(id+k*613)
            cosine=cos(k*GOLD+seed)
            axis=direction*.275+ahead(k*GOLD+seed)*.79+UP*r.uniform(-.33,.37 if pine else .89)
            axis.normalize()
            scale=radius*r.uniform(.49,.918)
            if pine:axis.y*=.428
            a=end+axis*scale
            bend=end.lerp(a,.456)+UP*(.093 if pine else -.041)
            col=blend(dark,sun,min(1.,max(0,.241+(a.y/height-.45)*.918+r.uniform(-.363,.345))))
            if level==0:stem(p,[end,bend,a],[.011,.007,.002],shade(bark,.793),3,id,False)
            # From the tip of each shoot new leaves grow alternately around
            # the stem. Pine needles form tufts rather than a broad rosette.
            count=(17,6,2)[level] if pine else (8,4,2)[level] if maiden else (15,5,2)[level]
            for j in range(count):
                t=(j+.56)/count
                phi=GOLD*j+cosine*4
                src=end.lerp(bend,t/.456) if t<=.456 else bend.lerp(a,(t-.456)/.544)
                if level==2:src=end.lerp(a,t*.8)
                if pine and not level:src=src.lerp(a,.181)
                length=r.uniform(.161,.303)*(1,1.821,2.797)[level]
                line=(axis*.784+ahead(phi)*.939+UP*r.uniform(-.24 if pine else -.58,.949 if pine else .34)).normalized()
                transverse=UP.cross(line).normalized()
                transverse=(transverse+UP*r.uniform(-.612,.562)).normalized()
                clr=shade(col,r.uniform(.788,1.229)*(.786+.31*t))
                if maiden and level==0:
                    fan(p,src,line*length*.82,transverse*length*.403,-UP*.035,2,clr)
                elif pine:
                    # Needle trusses turn up at the ends of horizontal boughs.
                    blade(p,src,(line+UP*.368)*length,transverse*length*(.142,.19,.247)[level],
                          -UP*(.025+.013*level),3,clr)
                else:
                    blade(p,src,line*length,transverse*length*(.309,.292,.327)[level],
                          -UP*length*.147,1,clr)
    return d,height,width

def shrub_foil(p,joint,direction,size,pig,roll,hedge,level):
    # Keep the spine attached at the node. An off-centre pair of curved
    # edges and a bowed midrib give both the face and the rim a silhouette.
    a=direction.normalized()
    tangent=UP.cross(a).normalized()
    normal=a.cross(tangent).normalized()
    edge=tangent*cos(roll)+normal*sin(roll)
    up=normal*cos(roll)-tangent*sin(roll)
    broad=.235 if hedge else .281
    tip=joint+a*size-up*(size*.049)
    if level==2:
        blade(p,joint,tip-joint,edge*(size*.34),-up*(size*.123),4,pig)
        return
    profile=((.275,.76),(.636,1),(.86,.696)) if hedge else ((.255,.54),(.67,1),(.89,.784))
    if level==1:profile=((.34,.87),(.735,.94))
    for sign in (-1,1):
        last=joint;uv=(8.5,0.)
        for t,w in profile:
            reach=broad*size*w*(1+.046*sign)
            off=up*size*(t*(1-t)*.19-.074*w-.049*t+sign*.096*(t-.52))
            nxt=joint+a*(t*size)+edge*reach*sign+off
            tex=(8.5+sign*.482*w,t)
            if sign>0:p.face([last,tip,nxt],pig,[uv,(8.5,1.),tex])
            else:p.face([last,nxt,tip],pig,[uv,tex,(8.5,1.)])
            last=nxt;uv=tex

def blossom(p,at,axis,roll,diameter,pig,level):
    # Cup, throat and five flared lobes on an actual shoot. Successively
    # coarser flowers retain the projected area of neighbouring blooms.
    a=axis.normalized()
    t=UP.cross(a).normalized()
    b=a.cross(t)
    def petal(j):
        phi=roll+j*TAU/10
        return t*cos(phi)+b*sin(phi)
    r=diameter*.5
    heart=at+a*(r*.64)
    outer=shade(pig,1.081)
    uv=(12.5,0.)
    if level:
        count=5 if level==1 else 3
        for k in range(count):
            def rim(j):
                angle=roll+TAU*j/count
                return heart+(t*cos(angle)+b*sin(angle))*r+a*(r*.325)
            p.face([at,rim(k),rim(k+1)],outer,[uv,(12.15,1),(12.85,1)])
        return
    for j in range(10):
        u=petal(j)
        v=petal(j+1)
        left=heart+u*(r*.309)
        right=heart+v*(r*.309)
        e=heart+u*(r*(1 if j%2 else .756))+a*(r*(.397 if j%2 else .509))
        f=heart+v*(r*(.756 if j%2 else 1))+a*(r*(.509 if j%2 else .397))
        p.face([at,left,right],shade(pig,.743),[uv,(12.37,.38),(12.63,.38)])
        p.face([left,e,f,right],shade(outer,1 if j%3 else .902),
               [(12.37,.38),(12.028,1.),(12.972,1.),(12.63,.38)])
    p.face([heart-t*(r*.067),heart+t*(r*.067),heart+a*(r*.665)+t*(.115*r)],
           'eddc97',[(12.48,.42),(12.52,.42),(12.5,.93)])

def privet(p,kind,seed,level):
    # The same stems and forks survive all three levels. Decimate at the
    # nodes, then distribute equivalent visible leaf area to the survivors.
    dark,sun,bark=COLORS[kind]
    hedge=kind=='hedge'
    count=18 if hedge else 15
    for j in range(count):
        r=Random(seed*619+43*j)
        a=j*GOLD+seed
        k=sqrt((j+.5)/count)
        sw=ahead(a)*.465*k
        if hedge:sw.x*=1.39
        h=.678-.155*k*k if hedge else .641-.247*k*k
        tip=sw+UP*(h+r.uniform(-.092,.081))
        knee=sw*.497+UP*h*.293
        toe=sw*.095-UP*.087
        if level==0:stem(p,[toe,knee,tip],[.019,.012,.004],bark,5,j)
        elif level==1 and j%2==0:stem(p,[toe,tip],[.018,.005],bark,4,j)
        for n in ((0,1,2,3,4,5,6),(0,1,3,5),(1,5))[level]:
            rng=Random(seed*1123+673*j+17*n)
            v=ahead(n*GOLD+j)
            end=tip+v*rng.uniform(.144,.226)+UP*rng.uniform(-.07,.077)
            begin=knee.lerp(tip,.102+.114*n)
            if level==0:stem(p,[begin,end],[.006,.0022],bark,3,n,False)
            if not hedge and n in (1,3,5) and (j+n+seed)%4!=2:
                color='eba0c1' if seed==207 and j%5==0 else 'dc5496' if seed==207 else 'f2dedf'
                if level==0:
                    axis=UP*.941+v*.868+tip*.55
                    blossom(p,end,axis,a,.076,color,0)
                    blossom(p,end,axis*.41+ahead(a+2*n),a+.54,.061,color,0)
                elif level==1:blossom(p,end,UP*.961+v*.832,a,.113,color,1)
                elif j%2:blossom(p,end,UP*.812+v*.756,a,.187,color,2)
            if hedge:
                # Opposite pairs rotate around the shoot at successive nodes.
                nodes=((0,1,2,3,4,5,6),(1,3,5,6),(3,5))[level]
            else:
                # Shorter internodes towards the terminal rosette.
                nodes=((0,1,2,3,4),(1,3,4),(2,4))[level]
            for s in nodes:
                t=(.314+s*.114) if hedge else (.317,.524,.721,.911,.987)[s]
                q=begin.lerp(end,t)
                for i in range((2 if hedge else 3) if level<2 else (1 if s==3 or s==2 else 2)):
                    r=Random(seed+1811*j+251*n+37*s+i)
                    turn=a+n*.437+s*(pi*.5 if hedge else GOLD)+(pi if hedge else TAU/3)*i
                    length=r.uniform(.044,.068)*(1 if hedge else .936)*(1,1.72,3.63)[level]
                    aim=ahead(turn+r.uniform(-.184,.184))+.34*v+UP*(.27*(2*t-1)+r.uniform(-.39,.49))
                    light=max(0,min(1,(q.y-.18)*1.61+r.uniform(-.214,.326)))
                    pigment=shade(blend(dark,sun,light),r.uniform(.828,1.109))
                    shrub_foil(p,q,aim,length,pigment,r.uniform(-.45,.45),hedge,level)
    return .0,.78,.665
def sprouts(p,kind,seed,level):
    r=Random(seed)
    # Grass and ground cover grow in uneven groups around the root zone.
    for j in range((32,12,5)[level]):
        a=j*GOLD
        toe=ahead(a)*r.uniform(.03,.54)-UP*.048
        height=r.uniform(.132,.376)
        for k in range((9,6,3)[level]):
            f=ahead(k*GOLD+a)
            size=height*r.uniform(.61,1.26)
            b=blend('40542b','9baf55',r.uniform(.16,.87))
            base=toe+f*.034
            if level==0:
                m=base+UP*size*.668+f*size*.121
                w=UP.cross(f)*.014
                p.face([base-w,base+w,m+.71*w,m-.71*w],shade(b,.7),[(10,0),(11,0),(11,.62),(10,.62)])
                p.face([m-.71*w,m+.71*w,m+f*.135+UP*size*.366],b,[(10,.62),(11,.62),(10.5,1)])
            else:blade(p,base,f*.196+UP*size,UP.cross(f)*.031*level,UP*.037,5,b)
    return 0,.39,.64

VARIANTS=[('elm',167),('elm',1449),('pine',807),('pine',932),('fan',821),
          ('hedge',489),('azalea',207),('azalea',614),('sedge',506)]
def layout(data):
    """Trees are outside asphalt and crossing lanes and clear the entrance
    footprints at their expected crown diameter. No shrubs in driving lanes.
    The two climbing courts and the parking portals must remain accessible.
    """
    r=Random(6711)
    planted=[]
    trunks=[]
    shrubs=[]
    limits=defaultdict(list)
    def cell(x):return math.floor(x/10)
    def obstacle(x,z,w,d,a=0):
        rect=footprint(x,z,w,d,a)
        ext=(w+d)*.5
        for i in range(cell(x-ext),cell(x+ext)+1):
            for j in range(cell(z-ext),cell(z+ext)+1):
                limits[(i,j)].append(rect)
    for x,z,w,d,n,yaw,*_ in HOUSES:obstacle(x,z,w+1.2,d+1.5,yaw)
    obstacle(-51.8,5.02,12.94,18.87)  # covered walkway under the reading room
    for l,u,s,n in OPENINGS:obstacle((l+u)*.5,(s+n)*.5,u-l+2,n-s+3.7)
    for l,u,s,n in DOOR_WALKS:obstacle((l+u)*.5,(s+n)*.5,u-l,n-s)
    for tower in data['towers']:
        x,_,z=tr(tower['gate'],tower['at'],tower['yaw'])
        obstacle(x,z,3.71,4.61,tower['yaw'])
    for item in data['volumes']:
        x,y,z=item['at'];w,h,d=item['size']
        if item['kind']=='Bump' or y+h*.5<grade_at(x,z)+.16 or y-h*.5>grade_at(x,z)+6:continue
        obstacle(x,z,w+.41,d+.41,item['yaw'])
    for x in range(-208,212):obstacle(x,walk_bend(x),1.1,2.58)
    for z in range(144,164):obstacle(green_bend(z),z,2.65,1.1)
    for _,_,_,x,z,*_ in SITES:obstacle(x,z,6.8,6.8)
    for t,x,z,*_ in STOPS:
        if t not in (1370,1741):obstacle(x,z,1.18,1.18)
    # Preserve the old E-W crossing gaps for both patrols and players.
    for x1,z1,x2,z2 in GAME_LINKS:obstacle((x1+x2)*.5,z1,x2-x1,7)
    def grade_ok(x,z,d):
        if not (DOMAIN[0]+.3+d<x<DOMAIN[1]-.3-d and -32.7+d<z<300.7-d):return False
        pit=(x,z) in PARK_PITS
        if not pit and any(abs(x-a)<2.75+d and l-1<z<u+1 for a,l,u in PARK_ROW):return False
        if tile(x,z)!=96 or road(x,z,d+.14):return False
        if tile(math.floor(x/2)*2+1,math.floor(z/2)*2+1)!=96:return False
        b=footprint(x,z,d*2,d*2)
        for i in range(cell(x-d-.2),cell(x+d+.2)+1):
            for j in range(cell(z-d-.2),cell(z+d+.2)+1):
                if any(collision(b,q) for q in limits.get((i,j),())):return False
        return True
    def add(idx,x,z,s,yaw):
        at=xyz(x,game_y(x,z),z)
        planted.append(dict(model=idx,at=at,size=round(s,4),turn=round(yaw,2)))
    def tree(x,z,style,clearance=1.08,stock=0.):
        s=stock or (r.uniform(.69,.99) if style=='fan' else r.uniform(.72,1.12))
        diam=(4.38 if style=='elm' else 2.98 if style=='fan' else 3.34)*s
        if not grade_ok(x,z,clearance) or protected(x,z,.15):return False
        if any((x-a)**2+(z-b)**2<((c+diam)*.68)**2 for a,b,c in trunks):return False
        if any(inside(x,z,rect(h,diam+.94)) for h in HOUSES):return False
        if any(inside(x,z,(l-diam,u+diam,d-diam,n+diam)) for l,u,d,n in OPENINGS):return False
        pad=footprint(x,z,diam*1.57,diam*1.57)
        if any(collision(pad,q) for q in tall):return False
        idx=4 if style=='fan' else r.randrange(2)+(2 if style=='pine' else 0)
        add(idx,x,z,s,r.uniform(0,360))
        trunks.append((x,z,diam))
        return True
    tall=[footprint(*[v['at'][j] for j in (0,2)],v['size'][0],v['size'][2],v['yaw'])
          for v in data['volumes'] if v['kind'] in ('Shop','Rest','Booth','Office','Climber','Mirror','Banner','Board','Basketball','Streetlight','Signal','Annex','Utility','Transit')]
    # Mature staggered rows along the three axes of the street recording.
    # Give first choice to spreading branches. Test smaller stock in
    # narrow parts of the planting strip, leaving the driveways free.
    initial=r.getstate()
    r.seed(7291)
    def verge(x,z,dx,dz,space):
        # The street photographs show rows with overlapping crowns.
        # Use the broad-canopy stock first on the open edge, then fill
        # narrow gaps with ginkgo. The planting pit, door, turn, sign
        # and frontage exclusion tests run with the actual specimen size.
        for a,b in ((0,0),(.49,.93),(-.38,-.78),(.04,-1.63),(-.75,1.94),(.37,-1.77)):
            if tree(x+a*dx+b*dz,z+a*dz+b*dx,'elm',space,r.uniform(1.097,1.345)):
                return
        for a,b in ((0,0),(.36,-.61),(-.28,1.21),(.54,1.95),(-.23,-1.29)):
            if tree(x+a*dx+b*dz,z+a*dz+b*dx,'fan',space,r.uniform(1.055,1.237)):
                return
    for z in range(4,267,6):
        verge(205.09+r.uniform(-.23,.24),z+r.uniform(-.12,.42),1.,0.,.94)
        verge(-208.61+r.uniform(-.21,.22),z+r.uniform(-.13,.38),1.,0.,.96)
    for a,b in SHOULDERS:
        for x in range(a+2,b-1,6):
            verge(x+r.uniform(-.31,.63),-3.11+r.uniform(-.37,.17),0.,1.,.88)
    # A second staggered row in wide set-backs only. This also checks
    # utility arms and sign panels above the clearance used for shrubs.
    for z in range(7,265,6):
        verge(202.78,z+r.uniform(-1.,.82),1.,0.,.81)
        verge(-205.61,z+r.uniform(-1.,.91),1.,0.,.81)
    for a,b in SHOULDERS:
        for x in range(a+4,b,5):
            verge(x+r.uniform(-.21,.21),-1.37,0.,1.,.75)
    print("STREET STOCK",len(planted))
    r.setstate(initial)
    # Deliberate avenues: the northern sound barrier, west perimeter, and
    # the high walk. Space irregular gaps for camera views and vehicles.
    for i in range(65):
        tree(-207+i*6.47+r.uniform(-.22,.22),285.07+r.uniform(-.49,.41),'fan')
    for i in range(42):
        tree(-206.55+r.uniform(-1.28,1.04),2+i*6.13,'pine' if i%7==0 else 'elm')
    for z in range(207,261,6):tree(204,z,'fan')
    # Extras carry the measured street elevation even beyond the playable
    # height grid. Insert these before shrubs so ViewCost can short-circuit.
    extras=data.get("extras",[])
    for q in extras:
        x,_,z=q["at"]
        if 5<=q["model"]<8:
            # Low hedging is allowed between mature trees. Do not reserve
            # a second canopy, trunk or navigational obstacle at each bush.
            if any((x-a)**2+(z-b)**2<.661**2 for a,b,_ in trunks):continue
            if any((x-a)**2+(z-b)**2<.55**2 for a,b in shrubs):continue
            planted.append(q);shrubs.append((x,z));continue
        if any((x-a)**2+(z-b)**2<4.25**2 for a,b,_ in trunks):continue
        planted.append(q)
        if not q.get('background'):trunks.append((x,z,3.42*q['size']))
    print('OUTER ROW',len(extras))
    for i in range(4600):
        j=i%len(BEDS)
        l,u,s,n=BEDS[j];x=r.uniform(l,u);z=r.uniform(s,n)
        if z>280 and i>1780 or j==0 and i>410:continue
        if j in (12,15,16,17) or -58<x<-49 and 137<z<202:
            kind='pine' if r.random()<.82 else 'elm'
        elif j==1:kind='pine' if r.random()<.8 else 'fan'
        else:kind='elm' if r.random()<.62 else r.choice(('pine','fan'))
        tree(x,z,kind)
    # Leave a clear sightline through the small garden beside the library.
    previous=r.getstate()
    for x,z,k in [(-40.6,2.53,"pine"),(-40.53,7.92,"fan"),(-40.62,13.38,"elm")]:tree(x,z,k)
    # Tree pits have actual 2 m wide planting beds between lanes. The
    # narrower test is only for trunk clearance here, not the crown.
    before=len(trunks)
    for s,n in MEDIANS:
        for z in range(s+2,n-1,6):
            tree(-1+r.uniform(-.063,.063),z+r.uniform(-.31,.31),'fan',.69)
    for a,b in SHOULDERS:
        for x in range(a+2,b-1,5):
            tree(x+r.uniform(-.17,.34),-2.06+r.uniform(-.42,.34),'fan' if x%3 else 'elm')
    print('KERBSIDE',len(trunks)-before,'trunks')
    bay=0
    for x,z in sorted(PARK_PITS):
        if tree(x,z,'fan',.719):bay+=1
    print('PIT TREES',bay,'/',len(PARK_PITS))
    r.setstate(previous)
    def bush(x,z,index,s,a):
        if not grade_ok(x,z,.489*s):return
        if any((x-m)**2+(z-n)**2<.5 for m,n,_ in trunks):return
        if any((x-m)**2+(z-n)**2<.45 for m,n in shrubs):return
        add(index,x,z,s,a)
        shrubs.append((x,z))
    for k in range(18):
        if k in (7,8,9,10):continue
        bush(-43.34,1+k*.816,5,.924,90)
    # Short flowering stock where mature crowns would meet a wall.
    for x,z in sorted(PARK_PITS):bush(x,z,7,1.025,90)
    # Closely clipped median privet, interrupted at the crosswalks,
    # with loose flowering drifts under the avenue trees.
    for s,n in MEDIANS:
        for j in range(n-s):
            bush(-1,s+.5+j,5,.94,90)
    for l,u in SHOULDERS:
        for j in range(u-l):
            if 12<=j%17<15:continue
            bush(l+.48+j,-3.45+.07*sin(j*.44),6 if j%9>6 else 5,.93,0)
    # Above the broken stone curb along the screened recreation court.
    for i in range(35):
        x=-168.23+i*1.014
        bush(x,268.736+.128*sin(i*8),5,.95+.134*sin(6.61*i),2.6*sin(i*1.63))
    for j,(l,u,s,n) in enumerate(BEDS):
        axis=u-l>n-s
        if j in (1,15,17):continue
        length=(u-l if axis else n-s)
        for i in range(int(length/1.05)):
            if i%21 in (19,20):continue
            x,z=(l+.45+i*1.05,s+.57) if axis else (u-.58,s+.46+i*1.05)
            bush(x,z,5,r.uniform(.896,1.044),r.uniform(-3,3)+(0 if axis else 90))
    for i in range(350):
        l,u,s,n=r.choice(BEDS)
        x,z=r.uniform(l,u),r.uniform(s,n)
        for j in range(r.randrange(2,6)):
            a=j*GOLD+i
            bush(x+cos(a)*.95,z+sin(a)*.95,r.choice((6,7)),r.uniform(.728,1.04),r.uniform(0,360))
    for m,n,_ in trunks:
        for j in range(r.randint(3,8)):
            a=j*GOLD+m
            dist=r.uniform(.617,1.863)
            x=m+dist*cos(a);z=n+dist*sin(a)
            if grade_ok(x,z,.372):add(8,x,z,r.uniform(.568,1.32),r.uniform(0,360))
    # Match the elliptical granite rim in block_paving. Keep the ends clear
    # of vents, reserved vehicle paths, the streetlamp and underground steps.
    first=len(shrubs)
    for row in range(7):
        for col in range(3):
            x=10.08+(col-1)*.831+.119*(row%2)
            z=98.57+row*.766+.074*cos(2.19*col+row)
            if ((x-10.074)/1.28)**2+((z-100.87)/2.38)**2>1.04:continue
            bush(x,z,7 if (row+2*col)%6==0 else 6,.906+.173*sin(13*row+4*col),row*104+col*77)
    print('GARDEN ISLAND',len(shrubs)-first)
    assert len(trunks)>120 and len(shrubs)>220
    print("PLANTING",len(trunks),"trunks",len(shrubs),"shrubs",sum(p['model']==8 for p in planted),"sedges",
          {k:sum(p['model']==k for p in planted) for k in range(len(VARIANTS))})
    return planted
def garden(output=U):
    output.mkdir(exist_ok=True,parents=True)
    data=json.loads((U/'Plans.json').read_text('utf8'))
    planted=layout(data)
    models=[];total=0
    with open(output/'Canopy.valleymesh','wb') as file, gzip.GzipFile(fileobj=file,mode='wb',mtime=0,compresslevel=5,filename='') as g:
        g.write(struct.pack('<4si',b'VCM1',len(VARIANTS)*3+5))
        for i,(kind,seed) in enumerate(VARIANTS):
            tris=[]
            for lod in range(3):
                p=Part(f'{kind}_{i}_{lod}')
                d,h,w=(wood if i<5 else privet if i<8 else sprouts)(p,kind,seed,lod)
                tris.append(p.write(g,3*i+lod));total+=tris[-1]
                if lod==0:
                    a=np.asarray(p.p)
                    lo=a.min(axis=0);hi=a.max(axis=0)
                    rad=max(hi[0],-lo[0],hi[1],-lo[1])
                    # Collision follows the bend in this actual trunk, including
                    # the lateral drift on a young pine. No invisible canopy.
                    bends=[]
                    if d>0:
                        for ring in p.links:bends.extend(xyz(*ring))
            print('TREE',kind,seed,tris,round(rad,2))
            models.append(dict(label=kind,radius=d,height=round(hi[2],4),reach=round(rad,4),links=bends,counts=tris))
        # Existing near, mid and far IDs and shrub indices remain stable.
        for i,(kind,seed) in enumerate(VARIANTS[:5]):
            p=Part(f'{kind}_{i}_horizon')
            wood(p,kind,seed,3)
            n=p.write(g,len(VARIANTS)*3+i);total+=n
            models[i]['counts'].append(n)
            print('HORIZON',i,n)
    roster=dict(models=models,plants=planted)
    (output/'Grove.json').write_text(json.dumps(roster,separators=(',',':')),'utf8')
    print('CANOPY',total,'triangles',len(planted),'instances')
if __name__=='__main__':garden()
