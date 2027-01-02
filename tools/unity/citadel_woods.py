"""The summit meadow, boulders, waymarked trails and wooded folds."""
from citadel_studio import (Random,cos,sin,pi,hypot,atan2,math,radians,degrees,
                            shade,xyz,tr,P,Counter)
from citadel_masonry import segments,shift,unit,outward,SLABS

def crag(p,rng,x,y,z,w,h,d,twist,base):
    # Three chipped strata plus an angled crown. The lower terrace is
    # wider and embedded in the slope. Surfaces vary in tone and bedding.
    p.frame((x,y,z),twist)
    n=rng.randint(7,11)
    color=rng.choice(SLABS)
    bias=rng.uniform(-.18,.18)
    shear=rng.uniform(-.18,.18)
    ring=[(i+rng.uniform(-.18,.18))*2*pi/n for i in range(n)]
    hold=None
    for size,rise in ((1.1,-base),(.99,h*.29),(.84,h*.73),(.54,h)):
        course=[]
        for angle in ring:
            a=size*rng.uniform(.875,1.12)
            u=sin(angle)*w*a;v=cos(angle)*d*a
            course.append((u+bias*w*rise/max(.5,h),rise+h*rng.uniform(-.114,.092)+u*.067,
                           v+shear*d*rise/max(.5,h)))
        if hold:
            for i in range(n):
                tone=shade(color,rng.uniform(.69,.92)+.096*rise/h)
                p.face((hold[i-1],hold[i],course[i],course[i-1]),tone)
        hold=course
    p.face(course,shade(color,1.066))

def geology(s,rng):
    count=0
    # Leave the worn paths and supply bays clear. Raised cover flanks
    # the crossing lanes. Some outcrops break long sight lines between posts.
    for i in range(2200):
        if i<250:
            label,_,u,v,_,radius,_=rng.choice(P.POSTS[:7])
            a=rng.uniform(0,2*pi)
            factor=rng.uniform(.79,1.93)*radius
            x=u+cos(a)*factor;z=v+sin(a)*factor
        else:
            x=rng.uniform(-95,121);z=rng.uniform(-178,269)
        w=rng.uniform(.42,1.74)
        d=w*rng.uniform(.52,1.07)
        radius=max(w,d)*1.24
        high=rng.uniform(.49,1.66)*(w*.32+.64)
        if not s.clear(x,z,radius+.58) or not s.gap(x,z,radius+2.1):continue
        if s.get(s.steep,x,z)>.724:continue
        distance=s.get(s.wall,x,z)
        if distance<7.5:continue
        base=.4+radius*max(.4,s.get(s.steep,x,z))
        p=s.cell('outcrop',x,z,'outdoorStone',70)
        yaw=rng.randrange(360)
        crag(p,rng,x,s.y(x,z),z,w,high,d,yaw,base)
        s.reserve(x,z,radius+.4)
        s.sites.append([x,z,w*2.21,d*2.21,yaw,'rock'])
        count+=1
        if count>=185:break
    # Scree patches at the foot of the ramparts and low loose flakes
    # beside the steps. Too shallow to arrest a foot or catch a track.
    for idx,a,b,_,__,l,r in segments():
        length=math.dist(a,b)
        u=unit(a,b);q=outward(u)
        for j in range(int(length*.72)):
            x,z=shift(shift(a,u,rng.random()*length),q,rng.uniform(2.48,6.38))
            if not s.gap(x,z,1.02) or s.get(s.wear,x,z)<.38:continue
            p=s.cell('talus',x,z,span=58,limit=96)
            w=rng.uniform(.07,.41)
            crag(p,rng,x,s.y(x,z)-.013,z,w,w*.52,w*rng.uniform(.4,1.3),rng.randrange(360),w*1.1)
    print('OUTCROPS',count,flush=True)
    s.flush()

def fittings(s,rng):
    # Timber safety runs inside the parapet follow the profile of the
    # bank. Each short run can come down independently during the round.
    def locate(a,u,q,t):
        x,z=shift(shift(a,u,t),q,-3.15)
        return (x,s.y(x,z),z)
    serial=0
    for idx,a,b,_,__,l,r in segments():
        length=math.dist(a,b)
        u=unit(a,b);q=outward(u)
        if length<8 or idx in (3,5,7,9,11,15,26,30,36,38,43):continue
        start=4 if l else 1.83
        while start+4.2<length-(3 if r else .87):
            m=min(3,int((length-.9-start)/2.15))
            if m<2:break
            xyzs=[locate(a,u,q,start+j*2.15) for j in range(m+1)]
            points=[locate(a,u,q,start+j*.5375) for j in range(m*4+1)]
            start+=m*2.15+rng.choice((.21,.23,3.05,4.6))
            if any(s.get(s.wear,x,z)<.68 or not s.gap(x,z,.134)
                   or s.get(s.wall,x,z)<2 for x,y,z in points):continue
            if max(abs(b[1]-a[1]) for a,b in zip(xyzs,xyzs[1:]))>.59:continue
            x,_,z=points[len(points)//2]
            tag='Rail %03d'%serial
            p=s.cell('timber',x,z,'outdoorWood',tag=tag)
            for X,Y,Z in xyzs:
                c=rng.choice(('65402b','69472d','6c432c','654228'))
                p.rod(c,(X,Y-.264,Z),(X,Y+1.04,Z),.084,.073,10)
                p.rod('8d674c',(X,Y+1.032,Z),(X,Y+1.072,Z),.074,.053,10)
                p.rod('42352c',(X,Y-.056,Z),(X,Y+.108,Z),.088,.089,9,False)
            for j,((X,Y,Z),(V,T,W)) in enumerate(zip(xyzs,xyzs[1:])):
                for n,rise in enumerate((.308,.616,.91)):
                    c=shade('835738',rng.uniform(.83,1.155))
                    radius=.044 if n==2 else .038
                    p.rod(c,(X,Y+rise,Z),(V,T+rise,W),radius,radius*.96,8,False)
                    for side in (-1,1):
                        def pin(m):return (X+q[0]*m*side,Y+rise,Z+q[1]*m*side)
                        p.rod('514638',pin(.066),pin(.083),.019,n=6)
            for v,_,w in points:s.reserve(v,w,.39)
            s.sites.append([x,z,2.15*m+.22,.31,-degrees(atan2(u[1],u[0])),'rail'])
            serial+=1
    # Avoid double booking with the safety fence, tree trunks and routes.
    seats=0
    for step in range(290):
        course,w=rng.choice(P.PATHS)
        a,b=rng.choice(list(zip(course,course[1:])))
        u=unit(a,b);q=outward(u)
        x,z=shift(shift(a,u,math.dist(a,b)*rng.uniform(.18,.82)),q,
                  rng.choice((-1,1))*(w+1.96))
        if not s.clear(x,z,1.43) or s.get(s.wall,x,z)<6:continue
        if s.get(s.steep,x,z)>.166:continue
        p=s.cell('bench',x,z,'outdoorWood',tag='Seat %02d'%seats)
        yaw=-degrees(atan2(u[1],u[0]))
        y=s.y(x,z)+.427
        p.frame((x,y,z),yaw)
        for i in range(4):
            p.box(shade('875338',rng.uniform(.88,1.14)),0,0,(i-1.5)*.133,1.87,.072,.12)
        for a in (-.68,.68):
            p.box('49352c',a,-.092,0,.11,.127,.54)
            for b in (-.176,.176):
                p.rod('5a3b2a',(a,-.728,b),(a,-.112,b),.077,.068,9)
                p.rod('473f30',(a,.03,b),(a,.041,b),.012,n=7)
        s.reserve(x,z,1.6)
        s.sites.append([x,z,1.96,.65,yaw,'bench'])
        seats+=1
        if seats>=13:break
    print('TRAIL',serial,'barriers',seats,'benches',flush=True)
    s.flush()

def planting(s,rng):
    def shoot(x,z,kind,size,back,drop):
        s.plants.append(dict(model=kind,at=xyz(x,s.y(x,z)-drop,z),turn=rng.randrange(360),
                             size=round(size,3),background=back))
    # The cultivated lawn beside the south gate gradually gives way
    # to the continuous wooded ridge visible across the centre.
    grow=[]
    for g in P.GROVES:
        for j in range(rng.randint(15,33)):
            x=rng.gauss(g[0],9.6);z=rng.gauss(g[1],10.2)
            grow.append((x,z))
    for j in range(1650):
        x=rng.uniform(-80,99);z=rng.uniform(-150,249)
        if z<-64 and rng.random()<.83:continue
        grow.append((x,z))
    rng.shuffle(grow)
    interior=0
    for x,z in grow:
        size=rng.uniform(.66,1.279)
        if s.get(s.wall,x,z)<5.8 or s.get(s.wear,x,z)<1.46 or not s.gap(x,z,size*2.44):continue
        slope=s.get(s.steep,x,z)
        if slope>.63:continue
        tree=rng.choices((0,1,2,3,4),(32,29,15,18,6))[0]
        shoot(x,z,tree,size,False,.11+.21*slope)
        s.reserve(x,z,size*1.76)
        s.sites.append([x,z,.63*size,.63*size,0,'tree'])
        interior+=1
    # Descending forest. Solid stems over the entire battle rectangle,
    # cosmetic only beyond the outer safety margin. No tree over a gate.
    outer=0
    for j in range(35760):
        x=rng.uniform(-135,151);z=rng.uniform(-211,303)
        outside=-s.get(s.wall,x,z)
        if outside<5.46 or s.get(s.wear,x,z)<1.28:continue
        scale=rng.uniform(.98,1.69)*min(1,.57+outside*.033)
        if not s.gap(x,z,1.77*scale):continue
        slope=s.get(s.steep,x,z)
        if slope>1.61 or any(hypot(x-u,z-v)<radius+4.4 for _,u,v,radius in P.GATES):continue
        back=x<P.BOUNDS[0]-7 or x>P.BOUNDS[1]+7 or z<P.BOUNDS[2]-7 or z>P.BOUNDS[3]+7
        tree=rng.choices((0,1,2,3,4),(30,20,24,23,3))[0]
        shoot(x,z,tree,scale,back,.149+.3*slope)
        s.reserve(x,z,1.43*scale)
        if not back:s.sites.append([x,z,.65*scale,.65*scale,0,'tree'])
        outer+=1
        if outer>=3950:break
    # Soft ferns, tufts and low thickets at the rough lawn boundary.
    for tree in s.plants:
        x,_,z=tree['at']
        s.reserve(x,z,.284)
    bushes=grass=0
    for j in range(25600):
        x=rng.uniform(-92,108);z=rng.uniform(-174,268)
        wall=s.get(s.wall,x,z)
        if wall<-23 or -4.22<wall<2.24:continue
        slope=s.get(s.steep,x,z)
        if slope>.65:continue
        path=s.get(s.wear,x,z)
        tall=path>1.8 and rng.random()<.235 and bushes<1030
        if path<-.12 or not s.gap(x,z,.71 if tall else .125):continue
        # Feather the margin of the maintained tracks with grasses.
        if not tall and path>1.62 and rng.random()<.54:continue
        if tall:
            scale=rng.uniform(.46,1.06)
            shoot(x,z,rng.choices((5,6,7),(65,22,13))[0],scale,True,.093+slope*.148)
            bushes+=1
            s.reserve(x,z,scale*.56)
        else:
            if grass>=5610:continue
            for k in range(rng.randrange(1,5)):
                u=rng.gauss(x,.29);v=rng.gauss(z,.29)
                if s.get(s.wear,u,v)<-.18 or not s.gap(u,v,.08):continue
                shoot(u,v,8,rng.uniform(.44,1.21),True,.03+slope*.079)
                grass+=1
                s.reserve(u,v,.19)
        if bushes>=1030 and grass>=5610:break
    print('GROVE',interior,'inside',outer,'forest',bushes,'shrubs',grass,'grass',
          Counter(r['model'] for r in s.plants),flush=True)

def keep_lookouts(plants,models,elevation):
    # Small natural breaks in the high canopy from walkable spots on
    # all four ramparts. Keep each trunk in place, and keep the original
    # conservative path clearance. Lower trees still cover the slope.
    lookouts=[
        (23,-134,-713,-1234,-56,.112),
        (84,91,1811,-485,-69,.105),
        (84,89,2057,551,-70,.079),
        (-55,40,-3869,1037,-313,.079),
        (-21,219,-470,1753,-105,.093),
    ]
    changed=set()
    for x,z,u,v,w,spread in lookouts:
        eye=round(elevation(x,z),2)+1.49
        distance=hypot(u-x,v-z)
        dx=(u-x)/distance
        dz=(v-z)/distance
        for i,tree in enumerate(plants):
            if tree['model']>=5:continue
            m=models[tree['model']]
            tx,base,tz=tree['at']
            along=(tx-x)*dx+(tz-z)*dz
            if along<0 or along>193:continue
            side=abs((tx-x)*dz-(tz-z)*dx)
            if side>.6+spread*along+tree['size']*m['reach']:continue
            ceiling=eye+(w-eye)*along/distance
            old=tree['size']
            limit=ceiling-base-.76
            if old*m['height']<=limit:continue
            # Vary the new crown tops to avoid a level cut in silhouette.
            size=max(.48,(limit-.39-.081*((i*43)%19))/m['height'])
            if size<old:
                tree['size']=round(size,3)
                changed.add(i)
    print('RAMPART LOOKOUTS',len(lookouts),'shorter trees',len(changed),flush=True)

def woodlands(s):
    rng=Random(209018)
    fittings(s,rng)
    geology(s,rng)
    planting(s,rng)
