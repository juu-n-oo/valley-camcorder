"""Surviving foundations, wells, beacon terrace and excavated water basin."""
from citadel_studio import (Random,cos,sin,pi,math,xyz,tr,radians,degrees,atan2,
                            hypot,P,shade)
from citadel_masonry import block,SLABS

def arch(s,rng,x,z,rise,width,depth,yaw,key):
    # Broken foundation runs, stepped by two or three stones with the
    # contour. Door and collapse gaps stay clear all the way to earth.
    p=s.cell('foundation',x,z,'outdoorStone',span=56)
    n=0
    def grade(u,v):
        a,_,b=tr((u,0,v),(x,0,z),yaw)
        return s.y(a,b)
    for side in (-1,1):
        for end in (False,True):
            length=depth if end else width
            runs=max(1,round(length/2.8))
            for i in range(runs):
                if side<0 and i==runs//2 or rng.random()<.16 and runs>2:continue
                start=(i/runs-.5)*length
                stop=((i+1)/runs-.5)*length
                if not end:
                    if i==0:start+=.37
                    if i==runs-1:stop-=.37
                def pos(t):return (side*width*.5,t) if end else (t,side*depth*.5)
                levels=[grade(*pos(a)) for a in (start,(start+stop)*.5,stop)]
                lip=max(levels)+rise*rng.uniform(.52,1.11)
                rows=math.ceil((lip-min(levels))/.236)
                elevation=lip-.236*rows
                for j in range(rows):
                    span=stop-start
                    columns=max(1,round(span/rng.uniform(.48,.89)))
                    knots=[start]+[start+span*(u+rng.uniform(-.19,.19))/columns for u in range(1,columns)]+[stop]
                    for h,t in zip(knots,knots[1:]):
                        u,v=pos((h+t)*.5)
                        if j>=rows-1 and rng.random()<.203 or elevation+.26<grade(u,v):continue
                        a,_,b=tr((u,0,v),(x,0,z),yaw)
                        p.frame((a,0,b),yaw+(90 if end else 0)+rng.uniform(-3,3))
                        block(p,rng,rng.choice(SLABS),0,elevation-.015,0,t-h-.004,
                              rng.uniform(.224,.283),rng.uniform(.58,.78),.23)
                        n+=1
                    elevation+=.236
    # Individually dressed footings mark the spacing of former columns.
    bays=max(3,round(width/3))
    for j in range(bays):
        u=(j/(bays-1)-.5)*(width-3)
        for side in (-1,1):
            if rng.random()<.25:continue
            v=side*(depth/2-1.19)
            a,_,b=tr((u,0,v),(x,0,z),yaw)
            p.frame((a,0,b),yaw+rng.uniform(-8,8))
            h=grade(u,v)
            block(p,rng,'91897c',0,h-.21,0,.93,.43,.82,.46)
            block(p,rng,'b0a08c',0,h+.17,0,.56,.153,.56,.27)
    s.sites.append([x,z,width+.83,depth+.83,yaw,'ruin'])
    return n

def beacon(s,rng):
    x,z,r=P.BEACON
    p=s.cell('foundation',x,z,'outdoorStone',span=56)
    high=s.y(x,z)+.83
    for layer in range(10):
        radius=r-.105*layer
        n=round(2*pi*radius/.63)
        y=high-2.16+.227*layer
        for i in range(n):
            theta=2*pi*(i+(layer%2)*.47)/n
            if abs(math.atan2(math.sin(theta+1.1),math.cos(theta+1.1)))<.177:continue
            a=x+radius*cos(theta);b=z+radius*sin(theta)
            if s.y(a,b)>y+.32 or (layer==9 and rng.random()<.26):continue
            p.frame((a,0,b),90-degrees(theta)+rng.uniform(-2.3,2.3))
            block(p,rng,rng.choice(SLABS),0,y-.015,0,radius*pi*2/n+.014,
                  rng.uniform(.22,.26),rng.uniform(.87,1.13),.226)
    # Worn-out central pad with a low inner course. No tower or flag
    # appears on this terrace. The beacon is a surviving stone circle.
    for i in range(21):
        theta=2*pi*i/21
        a=x+cos(theta)*2.14;b=z+sin(theta)*2.14
        p.frame((a,0,b),90-degrees(theta))
        block(p,rng,'71695e',0,s.y(a,b)-.22,0,.67,rng.uniform(.42,.62),.58,.27)
    s.sites.append([x,z,r*2+1,r*2+1,0,'beacon'])

def cistern(s,rng):
    x,z,w,d,yaw=P.BASIN
    sink=s.pond
    # Keep a level bottom and four continuous stair strips. Even the
    # west margin can be traversed from the shallow water to the lip.
    p=s.cell('basin',x,z,'outdoorStone')
    p.frame((x,sink,z),yaw)
    for side in (-1,1):
        for j in range(12):
            height=.096-j*.214
            inward=.22*j
            # Square overlap is avoided at the corners. End walls
            # abut the long flights on the same step, not one above.
            for end in (False,True):
                length=(w-.43 if end else d+.22)-2*inward
                edge=side*((d if end else w)*.5-inward)
                n=round(length/rng.uniform(.59,.86))
                for k in range(n):
                    width=length/n
                    v=width*(k+.5)-length*.5
                    block(p,rng,shade(rng.choice(SLABS),1-.027*j),v if end else edge,
                         height-.781,edge if end else v,width if end else .384,.776,
                         .384 if end else width,.146)
    # A worn shallow stone ramp at the west end gives the controller
    # a continuous retreat from the sunken pool, below the footpath.
    v=1.38
    u=-w*.5
    for j in range(17):
        a=4.47*j/17
        b=4.47*(j+1)/17
        h=.138-a*.561
        k=.138-b*.561
        for i in range(3):
            # Keep the plan centre for the water and the route exclusion.
            side_a=-v+2*v*i/3
            side_b=side_a+2*v/3
            p.face([(u+a,h,side_a),(u+a,h,side_b),(u+b,k,side_b),(u+b,k,side_a)],rng.choice(SLABS))
        p.face([(u+a,-2.55,-v),(u+a,h,-v),(u+b,k,-v),(u+b,-2.55,-v)],'696254')
        p.face([(u+a,-2.55,v),(u+b,-2.55,v),(u+b,k,v),(u+a,h,v)],'7c725d')
    p.face([(u+4.47,-2.55,-v),(u+4.47,.138-4.47*.561,-v),(u+4.47,.138-4.47*.561,v),
            (u+4.47,-2.55,v)],'837861')
    p.box('5a5744',0,-2.59,0,w-4.63,.32,d-4.63,61)
    p=s.cell('mirror',x,z);p.frame((x,sink,z),yaw)
    p.surface('4b665b',-w*.5+2.036,-d*.5+2.036,w*.5-2.036,d*.5-2.036,lambda a,b:-2.174)
    s.sites.append([x,z,w+.81,d+.81,yaw,'basin'])

def well(s,rng,x,z):
    p=s.cell('well',x,z,'outdoorStone')
    deck=s.y(x,z)
    for j in range(5):
        for i in range(12):
            a=(i+.5*(j%2))*pi/6
            u=x+cos(a)*1.06;v=z+sin(a)*1.06
            p.frame((u,0,v),90-degrees(a))
            block(p,rng,rng.choice(SLABS),0,deck-.57+j*.223,0,.562,.246,.486,.196)
    p.frame((x,deck,z))
    p.rod('30352b',(0,-.24,0),(0,.137,0),.91,n=14)
    s.sites.append([x,z,2.8,2.8,0,'well'])

def dress(s):
    rng=Random(997122)
    stones=0
    for i,(x,z,w,d,yaw,side) in enumerate(P.PADS):
        stones+=arch(s,rng,x,z,rng.uniform(.49,.91),w,d,yaw,i)
    beacon(s,rng)
    cistern(s,rng)
    for x,z in P.WELLS:well(s,rng,x,z)
    print('REMAINS',len(P.PADS),'terraces',stones,'blocks',len(P.WELLS),'wells',flush=True)
    s.flush()
