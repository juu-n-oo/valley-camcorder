"""Blender masonry, rampart walks and gate cuts for Gyejoksanseong."""
from citadel_studio import (shade,tr,xyz,Random,pi,cos,sin,math,hypot,sqrt,
                            radians,degrees,atan2,P)

SLABS=('867b67','a39985','9d9a8c','b7ad98','a7a493','9a907c','938878',
       '837f70','a79984','8d8d83','a09a87','948e86','aa9988','958f74',
       '877f71','7e8277','766f64','b2ac9b','877e72','97877a','8d8576')

def unit(a,b):
    x,z=b[0]-a[0],b[1]-a[1]
    m=hypot(x,z)
    return x/m,z/m

def shift(a,u,w):
    return a[0]+u[0]*w,a[1]+u[1]*w

def outward(u):
    return -u[1],u[0]

def joint(a,b):
    base=max(.61,1+a[0]*b[0]+a[1]*b[1])
    return -(a[1]+b[1])/base,(a[0]+b[0])/base

def segments():
    # Mitres align foundation, cap and rear edge through every bend.
    # A gate splits its segment completely, including the solid bank.
    wall=P.WALL; openings={}
    for label,x,z,width in P.GATES:
        best=(1e6,)
        for i,a in enumerate(wall):
            b=wall[(i+1)%len(wall)]
            dx,dz=unit(a,b)
            w=(x-a[0])*dx+(z-a[1])*dz
            if w<=0 or w>=math.dist(a,b):continue
            best=min(best,(math.dist((x,z),shift(a,(dx,dz),w)),i,w))
        gap,i,w=best
        assert gap<1.25 and i not in openings
        openings[i]=(w-width*.5,w+width*.5,label)
    for i,a in enumerate(wall):
        b=wall[(i+1)%len(wall)]
        m=math.dist(a,b)
        u=unit(a,b)
        q=outward(u)
        l=joint(unit(wall[i-1],a),u)
        r=joint(u,unit(b,wall[(i+2)%len(wall)]))
        if i in openings:
            w,v,label=openings[i]
            assert w>.35 and m-v>.35
            yield i,a,shift(a,u,w),l,q,None,label
            yield i,shift(a,u,v),b,q,r,label,None
        else:
            yield i,a,b,l,r,None,None

# Horizontal outline is clockwise as viewed from above. The dimensions
# describe the actual supporting footprint, with clipped uneven corners.
def block(p,rng,col,x,y,z,w,h,d,rough=.105,base=False):
    w*=.5;d*=.5
    def corners():
        return min(w,d)*rng.uniform(.5,1.5)*rough
    a,b,c,e=(corners() for i in range(4))
    loop=[(-w,-d+a),(-w,d-b),(-w+b,d),(w-c,d),(w,d-c),(w,-d+e),(w-e,-d),(-w+a,-d)]
    rise=min(.029,h*.18)
    lo=[(x+u,y,z+v) for u,v in loop]
    hi=[(x+u*.955,y+h-rise+rng.uniform(-.017,.006),z+v*.958) for u,v in loop]
    cap=[(x+u*.894,y+h+rng.uniform(-.009,.009),z+v*.898) for u,v in loop]
    p.face(cap,shade(col,1.033))
    if base:p.face(lo[::-1],shade(col,.55))
    for i,j in enumerate((1,2,3,4,5,6,7,0)):
        p.face((lo[i],lo[j],hi[j],hi[i]),shade(col,rng.uniform(.86,1)))
        p.face((hi[i],hi[j],cap[j],cap[i]),shade(col,rng.uniform(.89,1.06)))

def dress(p,take,lo,hi,h1,h2,d,rng,c):
    # The visible face of a fitted stone and a short splayed return
    # around its edges. The shared bed behind it seals all the joints.
    w=hi-lo
    r=min((h2-h1)*.31,w*.26)*rng.uniform(.34,.94)
    a=rng.uniform(.04,.084)
    b=a+rng.uniform(-.024,.035)
    shear=rng.uniform(-.018,.018)
    face=[(lo+r,h1),(hi-r*.8,h1+shear),(hi,h1+r),
          (hi-r*.2,h2-r*.68),(hi-r*1.1,h2),(lo+r*.58,h2+shear),(lo,h2-r),(lo,h1+r*.48)]
    front=[];rear=[]
    for u,v in face:
        t=(v-h1)/(h2-h1)
        front.append(take(u,v,d+(b-a)*t+a+rng.uniform(-.01,.01)))
        rear.append(take((u-(lo+w*.5))*1.021+lo+w*.5,v,d-.026))
    p.face(front,c)
    for i,j in enumerate((1,2,3,4,5,6,7,0)):
        p.face((rear[i],rear[j],front[j],front[i]),shade(c,.72 if i<3 else .88))

def ramparts(s):
    rng=Random(872992)
    total=length=walls=0
    for number,(idx,a,b,l,r,leftGate,rightGate) in enumerate(segments()):
        long=math.dist(a,b)
        u=unit(a,b);nx,nz=outward(u)
        mid=shift(a,u,long/2)
        # Smooth walk across the bank. Follow the ridge rather than the
        # bottom of a cliff just outside it. The rear edge is embedded.
        n=math.ceil(long/1.33)
        elevations=[];relief=[]
        for j in range(n+1):
            X,Z=shift(a,u,j*long/n)
            elevations.append(s.top(X,Z)+.115)
            relief.append(s.get(s.drop,X,Z)+.95)
        def point(t,y,out):
            f=t/long
            X=a[0]+u[0]*t+out*(l[0]+f*(r[0]-l[0]))
            Z=a[1]+u[1]*t+out*(l[1]+f*(r[1]-l[1]))
            at=max(0,min(n-.00001,n*f))
            k=int(at)
            high=elevations[k]+(elevations[k+1]-elevations[k])*(at-k)
            return X,high+y,Z
        def take(t,y,out=0.0):
            return point(t,y,out-y*.096)
        p=s.cell('rampart',*mid,bank='outdoorStone',span=85)
        face=s.cell('courses',*mid,span=53,limit=141)
        top=s.cell('coping',*mid,span=57,limit=156)
        # Face normals point outwards. The cross section is filled in at
        # each doorway. No hidden grid or box runs through the opening.
        for j in range(n):
            x=long*j/n;q=long*(j+1)/n
            e,f=relief[j:j+2]
            p.face([take(x,-e),take(q,-f),take(q,0),take(x,0)],'665f54',
                   [(x,-e-8),(q,-f-8),(q,-8),(x,-8)])
            # V < -7 identifies the exposed face for the distant course treatment.
            back=-1.88
            p.face([point(x,-.165,back),take(x,0),take(q,0),point(q,-.165,back)],'8b826d')
            p.face([point(x,-1.5,back),point(x,-.165,back),point(q,-.165,back),point(q,-1.5,back)],'695f51')
            if j==0 and leftGate or j==n-1 and rightGate:
                for off in ([-1] if j==0 and leftGate else [])+([1] if j==n-1 and rightGate else []):
                    z=0 if off<0 else long
                    h=e if off<0 else f
                    p.face([point(z,-h,-1.88),point(z,-.165,-1.88),take(z,0),take(z,-h)][::off],'958979')
            if j%3==0:s.lines.append(dict(x=a[0]+u[0]*x,z=a[1]+u[1]*x,kind=1))
        # Stepped horizontal courses. Each lifts independently with the
        # local talus. Offset widths and height changes avoid tile seams.
        end=-max(relief);y0=0;row=0
        while y0>end:
            row+=1
            height=rng.uniform(.23,.391) if row>1 else .215
            y1=y0-height
            t=0
            while t<long-.046:
                width=rng.uniform(.51,1.18) if row>1 else rng.uniform(.49,.93)
                if rng.random()<.12:width*=.68
                q=min(long,t+width)
                if long-q<.29:q=long
                c=shade(rng.choice(SLABS),.84+.16*max(0,1+y0/7)+rng.uniform(-.04,.111))
                h=relief[min(n,int(n*(q+t)*.5/long))]
                if y0>-h+.25:
                    dress(face,take,t+.01,q-.01,y1+.008,y0-.008,0.,rng,c)
                    total+=1
                t=q
            y0=y1
        t=0
        while t<long-.055:
            q=min(long,t+rng.uniform(.38,.85))
            if long-q<.19:q=long
            low,high=t+.013,q-.01
            front=.04+rng.uniform(-.035,.046)
            back=-rng.uniform(.29,.56)
            cap=rng.uniform(.024,.057)
            c=shade(rng.choice(SLABS),1.04)
            points=[point(low,cap,back),point(low,cap,front),point(high,cap,front),
                    point(high,cap*.96,back+.047)]
            top.face(points,c)
            for k,h in ((1,2),(2,3),(0,1),(3,0)):
                def fall(v):return v[0],v[1]-.127,v[2]
                top.face([fall(points[k]),fall(points[h]),points[h],points[k]],shade(c,.86))
            t=q
        length+=sum(hypot(long/n,b-a) for a,b in zip(elevations,elevations[1:]))
        walls+=1
        if number%7==6:s.flush()
    s.flush()
    print('STONE',walls,'runs',total,'facing stones',round(length,2),'clear of doors',flush=True)
    assert total>18000 and 1012<length<1030
