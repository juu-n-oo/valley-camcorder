"""Public sidewalk and exposed facing of the east boundary.

Street-side sequence about 67:20-71:05. These are inferred spans, not a
survey. The weathered precast panels face the artery. The planted side
keeps its original baffles. The walk follows the rendered height tiles.
"""
from block_shell import *
from block_paving import game_y

def clip(points,a,b):
    m=(a[0]+b[0])*.5,(a[1]+b[1])*.5
    def sep(pt):return (pt[0]-m[0])*(b[0]-a[0])+(pt[1]-m[1])*(b[1]-a[1])
    out=[]
    for p,q in zip(points,points[1:]+points[:1]):
        v=sep(p);w=sep(q)
        if v<=0:out.append(p)
        if (v<0 and w>0) or (v>0 and w<0):
            t=v/(v-w)
            out.append((p[0]+(q[0]-p[0])*t,p[1]+(q[1]-p[1])*t))
    return out

def facing(p,far,x,z,y,v):
    r=random.Random(3351+x)
    def pt(u,h,d):return x+u,y+(v-y)*u/3+h,z+d
    def panel(a,b,c,d,depth,color):
        far.face([pt(a,c,depth),pt(b,c,depth),pt(b,d,depth),pt(a,d,depth)],color)
    panel(0,3,-.18,3.389,.201,(7,'938f84'))
    # Horizontal breaks between lifts and narrow vertical control joints.
    for level in range(4):
        h=level*.841
        panel(.012,2.987,h+.008,h+.83,.205,(7,'aaa99e'))
        centres=[(.6*(j+r.uniform(.27,.73)),h+.421*(k+r.uniform(.29,.71)))
                   for j in range(5) for k in (0,1)]
        for a in centres:
            cell=[(.017,h+.013),(2.982,h+.013),(2.982,h+.827),(.017,h+.827)]
            for b in centres:
                if a!=b:cell=clip(cell,a,b)
            # Splay the face of each cast stone and roll the corners. The
            # joints remain real recesses at oblique walking angles.
            corners=[]
            for j,q in enumerate(cell):
                for k in (j-1,(j+1)%len(cell)):
                    end=cell[k]
                    t=min(.15,.042/max(.001,math.dist(q,end)))
                    corners.append(tuple(q[l]+t*(end[l]-q[l]) for l in (0,1)))
            def course(f,depth):
                return [pt(a[0]+(u-a[0])*f,a[1]+(w-a[1])*f,depth) for u,w in corners]
            outer=course(.987,.207)
            inner=course(.936,r.uniform(.224,.234))
            color=shade('c7c6b9',r.uniform(.91,1.067)*(1-.093*(level==0)))
            # Triangles instead of a non-planar ngon, preserving the surface channels.
            for i in range(len(inner)):
                p.face([outer[i-1],outer[i],inner[i],inner[i-1]],(7,shade(color,.81)))
                if 1<i:p.face([inner[0],inner[i-1],inner[i]],(7,color))
        if level in (0,2):
            u=1.594 if (x//3)%2 else .787
            w=h+.43
            p.rod((6,'6f7066'),pt(u,w,.207),pt(u,w,.254),.057,.048,11)
            p.rod((0,'272923'),pt(u,w,.254),pt(u,w,.256),.034,n=11)
            for m in range(3):
                l=u+r.uniform(-.035,.014)
                p.face([pt(l,w-.039,.235),pt(l-.013,w-r.uniform(.13,.31),.235),
                        pt(l+.019,w-.039,.235)],(7,'928e7d'))
    # Close the return so the front cannot be seen as a floating card.
    far.face([pt(0,3.383,.246),pt(3,3.383,.246),pt(3,3.383,-.028),pt(0,3.383,-.028)],(7,'96958e'))
    for u,b in ((0,0),(3,1)):
        q=[pt(u,-.171,-.013),pt(u,-.171,.215),pt(u,3.384,.215),pt(u,3.384,-.013)]
        far.face(q[::-1] if b else q,(7,'918d84'))

def trees():
    from block_rim import street
    near=[v['at'] for v in volumes if v['kind'] in ('Transit','Signal','Streetlight','Utility')]
    sites=[]
    # Skip both boarding aprons, crossings and the ends of each parapet.
    for i in range(51):
        x=-200+i*8
        z=302.37
        if any(abs(x-v)<7.4 for v in (-100.85,-64,78.26)) or street(x,z,.65):continue
        if any((x-a)**2+(z-b)**2<3.76**2 for a,_,b in near):continue
        if any((x-f['at'][0])**2+(z-f['at'][2])**2<4.36**2 for f in decor):continue
        r=random.Random(7808+i)
        decor.append(dict(model=r.choice([0,1,4,4]),at=xyz(x,game_y(x,z)-.039,z),
                     turn=round(360*r.random(),2),size=round(r.uniform(.965,1.258),4),background=False))
        sites.append(x)
    return sites

def sidewalk():
    from block_walk import deckface
    pits=trees()
    r=random.Random(4165)
    for i in range(14):
        start=-208+30*i
        p=Painted('BoulevardWalk'+str(i))
        def patch(x,z,w,d,c,lift=.025):
            deckface(p,[(x,z),(x,z+d),(x+w,z+d),(x+w,z)],c,lift)
        # Banded grey blocks, staggered repairs, aggregate at the wall and
        # a wider continuous strip left open in front of each shelter.
        for j in range(75):
            x=start+j*.4
            if x>=210 or -70<=x< -58:continue
            pit=any(abs(u-x-.2)<.71 for u in pits)
            patch(x,297.63,.4,.351,(7,'7b786a'),.019)
            for k in range(15):
                z=297.981+.387*k
                if pit and k in (10,11,12):
                    patch(x,z,.401,.388,(0,'675544'),.025);continue
                mid=3 if x<98 else 1
                dark=k in (mid,mid+6,13) or (j+3*k)%17==0
                tone=shade('817f79' if dark else 'afada6',r.uniform(.88,1.098))
                patch(x+.004,z,.392,.378,(7,tone),r.uniform(.031,.034))
            patch(x,303.79,.4,.197,(7,'a19e94'),.048)
        for u in pits:
            if not start<=u<start+30:continue
            for x in (u-.8,u+.718):patch(x,301.836,.082,1.185,(7,'66655e'),.049)
            for z in (301.826,302.962):patch(u-.8,z,1.6,.063,(7,'69675e'),.049)
        place(p.name,style=95,kind='Walk',limit=92)
    print('BOULEVARD PITS',len(pits))
