"""Cut a hinged headlamp pocket in both H3 bonnets without touching seats,
boarding apertures, collision or the donor UV atlas. Run from Blender.
Positions are in the same pre-scaled metres as the FBX. X east, Z forward.
The closed top is tangent to the local bonnet at ~24 degrees. Design notes
and a link to the headlamp reference are in HWAYANG_REFERENCE_ASSETS.md.
"""
from block_geometry import *
import io
dest=U.parent/'Fleet'

def split(poly,normal,bias):
    out=[];inside=[]
    a=poly[-1];t=np.dot(a[:3],normal)+bias
    for b in poly:
        g=np.dot(b[:3],normal)+bias
        if (t<0)!=(g<0):
            q=a+(b-a)*t/(t-g)
            inside.append(q);out.append(q)
        (out if g<0 else inside).append(b)
        t=g;a=b
    return inside,out

def reline(key,edge):
    with (dest/(key+'.bytes')).open('rb') as stream:
        stream.seek(int.from_bytes(stream.read(4),'little')+40,1)
        for k in range(28):
            n,m=struct.unpack('<ii',stream.read(8))
            v=np.frombuffer(stream.read(n*20),'<f4').reshape(n,5).astype(float)
            ix=np.frombuffer(stream.read(m*4),'<u4').reshape(-1,3)[:,(0,2,1)]
            if k not in [0,24,25,26,27]:continue
            if k==0:mask=bytearray((len(ix)+7)//8)
            # Keep small triangles outside the aperture, even on the old
            # moving group. Large triangles crossing an edge get interpolated
            # UVs on the new edge rather than a hole or a floating flap.
            tri=v[ix,:3];lo=tri.min(1);hi=tri.max(1)
            process=range(len(ix)) if k else np.nonzero((hi[:,1]>.478)&(hi[:,2]>1.182)&(lo[:,2]<1.66)&
                ((hi[:,0]>.515)|(lo[:,0]<-.515)))[0]
            def patch(piece):
                if len(piece)<3:return
                for j in range(1,len(piece)-1):
                    t=[piece[i] for i in (0,j,j+1)]
                    if np.linalg.norm(np.cross(t[1][:3]-t[0][:3],t[2][:3]-t[0][:3]))<1e-8:continue
                    edge.face([p[:3] for p in t],'ffffff',[p[3:] for p in t])
            for i in process:
                tri=v[ix[i]];side=1 if tri[:,0].mean()>0 else -1
                whole=tri;bins=[]
                for normal,bias in [([side,0,0],-.515),([-side,0,0],1.012),([0,0,1],-1.182),
                                    ([0,0,-1],1.66),([0,1,.441],-1.238+(.039 if key=='H3T' else 0))]:
                    whole,rem=split(whole,normal,bias)
                    if len(whole)<3:break
                    if len(rem)>2:bins.append(rem)
                if len(whole)<3:
                    if k:patch(tri)
                    continue
                if k==0:mask[i//8]|=1<<(i%8)
                for part in bins:patch(part)
    return mask

def loop(w,d,r,n=5):
    out=[]
    for j,(a,b) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
        for i in range(n+1):
            ang=(j+i/n)*math.pi/2
            out.append((a*(w/2-r)+r*cos(ang),b*(d/2-r)+r*sin(ang)))
    return out

def bridge(p,a,b,c):
    for j in range(len(a)):p.face([a[j-1],a[j],b[j],b[j-1]],c)
def fill(p,v,c):
    for j in range(2,len(v)):p.face([v[0],v[j-1],v[j]],c)

def shoulder(skirt,h,lacquer):
    # Cleared throat, a rolled return, rubber rain gasket and a dark well
    # below the lamp. The bowl and its flanges never move with the lid.
    for side in (-1,1):
        skirt.frame((side*.754,h,1.18))
        alpha=math.radians(24.3)
        def loops(w,d,r,y):
            return [(x,y-(.212+z)*sin(alpha),(.212+z)*cos(alpha)) for x,z in loop(w,d,r)]
        rows=[(.608,.688,.105,-.128,'131550'),(.602,.674,.103,-.054,'2128a4'),(.563,.629,.094,-.009,lacquer),
              (.503,.525,.063,.008,shade(lacquer,1.046)),(.452,.463,.042,.011,lacquer),(.437,.45,.038,.002,'17172b'),
              (.435,.45,.038,-.018,'14162b'),(.435,.45,.035,-.328,'101224')]
        prev=None
        for w,d,r,y,c in rows:
            v=loops(w,d,r,y)
            if prev:bridge(skirt,v,prev,c)
            prev=v
        fill(skirt,prev[::-1],'0b1020')
        for x in (-.206,.206):
            skirt.rod('302f4c',(x,-.032,.018),(x,-.21,.26),.014,.024)
            skirt.rod('666674',(x,-.182,.222),(x,-.094,.072),.009)
            skirt.rod('191d31',(x,-.16,.35),(x,-.24,.35),.017)
        skirt.rod('31364b',(-.233,-.052,.014),(.233,-.052,.014),.019,n=16)

def moving(body,lens,paint):
    # Around X, modelled in the neutral frame. In the raised pose the
    # reflector points straight along +Z, independent of bonnet rake.
    def lid(w,d,r,v):
        return [(x,v-.019*(x/.224)**2*.14,z+.212) for x,z in loop(w,d,r)]
    top=[(.405,.41,.028,-.026,'101224'),(.42,.425,.032,-.014,'191b49'),
         (.42,.425,.032,-.006,paint),(.414,.419,.032,.006,paint),
         (.405,.408,.032,.012,shade(paint,1.14)),(.359,.358,.029,.015,paint)]
    prev=None
    for w,d,r,y,c in top:
        v=lid(w,d,r,y)
        if prev:bridge(body,v,prev,c)
        else:fill(body,v,'0b1022')
        prev=v
    fill(body,prev[::-1],paint)
    tilt=math.radians(9.4)
    def to_local(x,y,z):
        return (x,y*cos(tilt)-z*sin(tilt),z*cos(tilt)+y*sin(tilt))
    def rim(w,h,r,z):
        return [to_local(x,y-.073,z) for x,y in loop(w,h,r)]
    rows=[(.361,.182,.049,.199,'131723'),(.403,.23,.048,.369,'151928'),(.406,.236,.042,.395,shade(paint,.82)),
          (.407,.234,.043,.408,paint),(.396,.22,.039,.416,shade(paint,1.3)),
          (.38,.202,.032,.415,'0c0f1b'),(.361,.192,.032,.424,'252833'),
          (.35,.181,.029,.422,'656774'),(.338,.168,.023,.413,'bac6ce'),(.332,.157,.019,.424,'151e2d')]
    old=None
    for w,d,r,z,c in rows:
        v=rim(w,d,r,z)
        if old:bridge(body,old,v,c)
        else:fill(body,v[::-1],c)
        old=v
    fill(body,old,'282b3a')
    for side in [-1,1]:
        a=side*.198
        # Cheek plates conceal the rear of the reflector through the swing.
        sidepoly=[(a,-.019,.026),(a,-.023,.376),(a,-.237,.355),(a,-.153,.149)]
        body.face(sidepoly if side<0 else sidepoly[::-1],'191c28')
        for s in (1,-1):
            body.rod('98a0aa',to_local(.179*side,-.073+s*.064,.415),to_local(.179*side,-.073+s*.064,.429),.006,n=10)
        body.rod('555f6e',(a,-.008,.029),(a*1.04,-.008,.029),.018,n=12)
    # Curved, fluted sealed-beam glass. Use alternating flutes, a central
    # broad beam and fan-shaped facets to catch highlights at grazing angles.
    for j in range(24):
        def glass(a,b):
            x=a/24*2-1;y=b/6*2-1
            v=.0735-(max(0,abs(x)-.88)**2*.89)
            z=.431+.017*(1-x*x)+.0032*(1-y*y)+.0013*(a%2)
            return to_local(.161*x,-.073+y*v,z)
        for k in range(6):
            x=abs(j+.5-12)/12
            brightness=.68+.135*(j%2)-.15*x+.23*(k in (2,3))+.065*sin(j*.77+k*.48)
            lens.face([glass(j,k),glass(j+1,k),glass(j+1,k+1),glass(j,k+1)],shade('d5d6d8',brightness))

for code in ('H3','H3T'):
    edge=Part('Apron '+code);surround=Part('Wing '+code);lid=Part('Cup '+code);glass=Part('Beam '+code)
    mask=reline(code,edge)
    color=('3235c8' if code=='H3' else '3133c2')
    shoulder(surround,.891 if code=='H3' else .852,color)
    moving(lid,glass,color)
    with (dest/(code+'Trim.bytes')).open('wb') as file:file.write(bytes(mask))
    with open(dest/(code+'Lift.valleymesh'),'wb') as file,gzip.GzipFile(fileobj=file,mode='wb',mtime=0,filename='') as target:
        target.write(struct.pack('<4si',b'VCM1',4))
        for i,part in enumerate((edge,surround,lid,glass)):
            print(code,part.name,part.write(target,i),'triangles')
