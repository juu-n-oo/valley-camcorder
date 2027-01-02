"""Blender panorama around Gyejoksanseong. Shares grade and edge vertices
with the walkable landscape. Supply the land data via citadel_survey.py.
"""
from citadel_studio import (P,shade,pigment,xyz,tr,cos,sin,pi,hypot,atan2,
                            floor,math,Random,Counter,defaultdict,np,bpy,json,
                            IndexedPart)
from functools import lru_cache
from math import ceil,degrees
X0,X1,Z0,Z1=-136,152,-212,304

def fade(a,b,x):
    t=min(1,max(0,(x-a)/(b-a)))
    return t*t*(3-2*t)

def edge(x,z):
    return max(X0-x,x-X1,Z0-z,z-Z1)

def bilinear(field,u,v):
    i=floor(u);j=floor(v)
    a=u-i;b=v-j
    return float((field[i,j]*(1-a)+field[i+1,j]*a)*(1-b)+
                 (field[i,j+1]*(1-a)+field[i+1,j+1]*a)*b)

palette={10:'405938',20:'64784d',30:'889453',40:'9e9e6c',50:'97988e',
         60:'988969',70:'a9b6b5',80:'315c64',90:'5b7658',95:'304b37',100:'758458'}

def land(x,z):
    if max(abs(x),abs(z))<8188:
        return int(tiles[1024+round(x/8),1024+round(z/8)])
    if max(abs(x),abs(z))<14330:
        return int(broad[448+round(x/32),448+round(z/32)])
    return 10

@lru_cache(170000)
def slope(x,z):
    seam=edge(x,z)
    if seam<=.001:return studio.y(x,z)
    d=hypot(x,z)
    if d>34000:
        scale=33995/d
        lip=slope(x*scale,z*scale)
        return (lip+P.DATUM)*(1-fade(34000,43100,d))-P.DATUM-(d-34000)*.072
    a=max(abs(x),abs(z))
    y=bilinear(ground,1152+x/30,1152+z/30)-P.DATUM
    if a<476:
        ridge=bilinear(near,240+x/2,240+z/2)-P.DATUM
        y+=(ridge-y)*(1-fade(370,476,a))
    if d>4000:y-=fade(4000,13000,d)*d*d/12742000
    if seam<37:
        q=fade(0,37,seam)
        # The edge is SRTM, except a few short sloping aprons.
        u=min(X1,max(X0,x));v=min(Z1,max(Z0,z))
        correction=studio.y(u,v)-(bilinear(near,240+u/2,240+v/2)-P.DATUM)
        y+=correction*(1-q)
    return y

def grid(a,b,c,d,s):
    assert a<=b and c<=d
    for i in range(floor(a/s),floor(b/s)+1):
        for j in range(floor(c/s),floor(d/s)+1):
            yield i,j

def survey(pts):
    a,b,c=pts
    xs,zs=zip(*pts)
    x,z=a
    y=slope(x,z)
    dx=b[0]-x;dz=b[1]-z;du=c[0]-x;dv=c[1]-z
    inv=1/(dx*dv-dz*du)
    plane=(x,z,y,dv*inv,-du*inv,-dz*inv,dx*inv,slope(*b)-y,slope(*c)-y)
    for k in grid(min(xs),max(xs),min(zs),max(zs),54):surfaces[k].append(plane)

def floor_at(x,z):
    if edge(x,z)<=0:return studio.y(x,z)
    for a,b,c,s,t,l,m,p,q in surfaces.get((floor(x/54),floor(z/54)),()):
        u=(x-a)*s+(z-b)*t
        if u< -1e-7 or u>1.0000001:continue
        v=(x-a)*l+(z-b)*m
        if v>=-1e-7 and u+v<=1.0000001:return c+u*p+v*q
    summary['grade fallbacks']+=1
    return slope(x,z)

def terrain():
    sx=list(range(X0,X1+1));sz=list(range(Z0,Z1+1))
    base=[[(x,Z0) for x in sx],[(X1,z) for z in sz],[(x,Z1) for x in sx[::-1]],[(X0,z) for z in sz[::-1]]]
    # Each adjacent strip owns exactly one incidence of the shared
    # boundary edge, even when the next strip has fewer vertices.
    batches={}
    normal=defaultdict(lambda:[0.,0.,0.])
    def tri(a,b,c):
        x=(a[0]+b[0]+c[0])/3;z=(a[1]+b[1]+c[1])/3
        d=max(abs(x),abs(z))
        pitch=1460 if d<3451 else 7230 if d<12000 else 38000
        # The 135 m flight buffer extends beyond the foot boundary.
        # A leading strip continues collision under the entire envelope.
        rim=edge(x,z)<161
        key=(pitch,floor(x/pitch),floor(z/pitch),rim)
        if key not in batches:batches[key]=(IndexedPart('Summit mountains '+str(key)),{})
        p,shared=batches[key]
        assert (b[1]-a[1])*(c[0]-a[0])-(b[0]-a[0])*(c[1]-a[1])>0
        abc=[a,b,c]
        if d<10500:survey(abc)
        x0,z0=a
        x1,z1=b[0]-x0,z0-b[1]
        x2,z2=c[0]-x0,z0-c[1]
        y0=slope(*a)
        y1=slope(*b)-y0;y2=slope(*c)-y0
        up=x1*z2-x2*z1
        for corner in abc:
            v=normal[corner]
            v[0]+=z1*y2-y1*z2
            v[1]+=y1*x2-x1*y2
            v[2]+=up
        cells=[]
        for u,v in abc:
            if (u,v) not in shared:
                shared[(u,v)]=len(p.p)
                p.p.append((u,-v,slope(u,v)))
                k=land(u,v)
                tone=palette.get(k,'597045') if edge(u,v)>11 else '405933'
                p.c.append(shade(tone,1+.046*sin(.019*u+.024*v)+.059*cos(.013*v-.018*u)))
                p.uv.append((-32+u/16384+.5,v/16384+.5))
            cells.append(shared[(u,v)])
        p.f.append(tuple(cells))
        summary['terrain faces']+=1
    def band(inner,outer):
        i=j=0
        n=len(inner)-1;m=len(outer)-1
        u=0 if inner[0][0]!=inner[-1][0] else 1
        def phase(row,j):
            return (row[j][u]-row[0][u])/(row[-1][u]-row[0][u])
        while i<n or j<m:
            if j==m or i<n and phase(inner,i+1)<=phase(outer,j+1):
                tri(inner[i],inner[i+1],outer[j]);i+=1
            else:
                tri(inner[i],outer[j+1],outer[j]);j+=1
    r=0.
    while r<51000:
        step=min(634,max(13,r*.048)) if r>135 else max(3.5,r*.132)
        # Preserve the inlets and peninsulas along Daecheong. Far
        # uplands can be coarser than the densely surveyed shores.
        # Avoid a fourfold step in spacing at the previous 8 km ring.
        if r>580:step=min(step,40+r*.0026+max(0,r-6990)**1.5*.00018)
        if r>26400:step=1190
        if r>34800:step=3820
        r+=step
        step=max(step,6.8)
        x1=X0-r;x2=X1+r;z1=Z0-r;z2=Z1+r
        xs=np.linspace(x1,x2,1+round((x2-x1)/step)).tolist()
        zs=np.linspace(z1,z2,1+round((z2-z1)/step)).tolist()
        ring=[[(x,z1) for x in xs],[(x2,z) for z in zs],[(x,z2) for x in xs[::-1]],[(x1,z) for z in zs[::-1]]]
        for a,b in zip(base,ring):band(a,b)
        base=ring
    for key in sorted(batches):
        p,_=batches.pop(key)
        p.soften([studio.normal(u,-v) if edge(u,-v)==0 else normal[u,-v] for u,v,_ in p.p])
        studio.emit(p,'relief','terrain' if key[-1] else '')
    print('RANGE',len(sx),len(sz),round(r),summary['terrain faces'],flush=True)

def strata():
    # Game-authored regional vegetation colours with survey-derived
    # coverage. Paint broad roads into this sheet only at landscape scale.
    bank=np.zeros((256,3),'f')
    for key,col in palette.items():bank[key]=pigment(col)
    arr=bank[tiles[:2048,:2048].T]
    random=np.random.default_rng(88177)
    samples=np.arange(-1024,1024,dtype='f')*8+4
    for i in range(0,2048,64):
        x=samples[None,:];z=samples[i:i+64,None]
        row=arr[i:i+64]
        patch=np.sin(x*.137+np.cos(z*.12))*np.cos(z*.21)+np.cos(x*.089+z*.31)
        allotment=(np.floor(x/47)*2+np.floor(z/38))%5
        classes=tiles[:2048,i:i+64].T
        noise=1+random.normal(0,.069,row.shape[:2])+.044*patch
        noise+=np.where(classes==40,.029*(allotment-2),0)
        noise+=np.where(classes==50,.054*np.sin(np.floor(x/29)+np.floor(z/36)*28),0)
        row*=noise[:,:,None]
    lanes=np.zeros((2048,2048),np.float32)
    def stroke(a,b,width,color):
        x,z=a;dx,dz=b[0]-x,b[1]-z
        r=width*.5
        left=max(0,floor((min(a[0],b[0])-r-6)/8)+1024)
        right=min(2048,ceil((max(a[0],b[0])+r+6)/8)+1024)
        low=max(0,floor((min(a[1],b[1])-r-6)/8)+1024)
        high=min(2048,ceil((max(a[1],b[1])+r+6)/8)+1024)
        if right<=left or high<=low:return
        u=samples[None,left:right]-x;v=samples[low:high,None]-z
        t=np.clip((dx*u+dz*v)/max(.01,dx*dx+dz*dz),0.,1.)
        gap=np.hypot(u-t*dx,v-t*dz)
        amt=np.clip((r+4.2-gap)/7.74,0.,1.)
        op=arr[low:high,left:right]
        op+=(color-op)*amt[:,:,None]
        lane=lanes[low:high,left:right]
        np.maximum(lane,amt,out=lane)
    source=json.loads((studio.root/'range_routes.json').read_text(encoding='utf8'))['elements']
    for way in source:
        tags=way.get('tags',{})
        if tags.get('tunnel','no') not in ('no','false'):continue
        road=tags.get('highway','').split('_')[0]
        if road:color=(108,108,103);width=dict(motorway=18,trunk=20,primary=17,secondary=13).get(road,11)
        elif tags.get('railway'):color=(106,94,81);width=7.2
        else:color=(47,87,86);width=23.
        if tags.get('bridge','no')!='no':color=(152,147,132)
        chain=[((pt['lon']-127.45416)*89675,(pt['lat']-36.39396)*110980) for pt in way.get('geometry',[])]
        for a,b in zip(chain,chain[1:]):
            if math.dist(a,b)>.06:stroke(a,b,width,color)
        summary['routes']+=1
    surf=bpy.data.images.new('Daejeon basin and Daecheong reservoir',width=2048,height=2048,alpha=False)
    surf.colorspace_settings.name='sRGB'
    result=np.ones((2048,2048,4),'f')
    np.clip(arr/255,0,1,out=result[:,:,:3])
    surf.pixels.foreach_set(result.ravel());surf.update()
    surf.filepath_raw=str(studio.out/'Range.png')
    surf.file_format='PNG';surf.save()
    bpy.data.images.remove(surf)
    return lanes

def covered(x,z):
    i=1024+floor(x/8);j=1024+floor(z/8)
    return 0<=i<2048 and 0<=j<2048 and transport[j,i]>.129

def suburbs():
    # Residential slab groups and the industrial plain have different
    # roof lines. Only the extent and actual roads are sampled. Roof
    # colours, building heights and footprints are visual estimates.
    field=defaultdict(list)
    def block(x,z,w,d,h,yaw,large):
        r=hypot(w,d)*.5
        around=list(grid(x-r,x+r,z-r,z+r,93))
        for key in around:
            for a,b,p in field[key]:
                dx=x-a; dz=z-b; reach=p+r
                if dx*dx+dz*dz<reach*reach:return False
        if covered(x,z) or land(x,z)!=50:return False
        corners=[tr((u,0,v),(x,0,z),yaw) for u,v in ((w*.5,d*.5),(w*.5,-d*.5),(-w*.5,-d*.5),(-w*.5,d*.5))]
        for i,_,k in corners:
            if covered(i,k) or land(i,k)==80:return False
        heights=[floor_at(i,k) for i,_,k in corners]
        if max(heights)-min(heights)>h*.47:return False
        for key in around:field[key].append((x,z,r))
        p=studio.cell('town',x,z,span=1740)
        y=min(heights)-2
        h=max(heights)+h-y
        p.frame((x,y,z),yaw)
        base=shade(rng.choice(('bcbdb5','b4ab9c','dbd5c2','a8aba6','aaadb1','c1b6a6')),rng.uniform(.88,1.07))
        roof=rng.choice(('9e9a8b','91a492','a4a9ab','8c8882') if large
                        else ('717c80','8d989e','526982','91736b','838987','978573','a0a493','5a746d'))
        # The long slab returns into its stair core rather than ending
        # in a blank rectangle. Keep these steps inside the sampled lot.
        # Work in x,z; clockwise outlines face up after the axis swap.
        def loft(u,v,width,depth,rise,skin,shadow,offset=0):
            x0=u-width*.5
            x1=u+width*.5
            z0=v-depth*.5
            z1=v+depth*.5
            start=[(x1,z1),(x1,z0),(x0,z0),(x0,z1)]
            p.face([(a,rise,b) for a,b in start],roof)
            for j,((a,b),(q,t)) in enumerate(zip(start,start[1:]+start[:1])):
                dist=depth if j%2==0 else width
                bays=round(dist/(3.54 if large else 4.21))
                # Preserve the floor alignment either side of a stairwell.
                uv=None
                if bays>1 and rise-offset>6:
                    label=(4+bays,round((rise-offset)/3.19))
                    uv=[(4,0),(label[0],0),label,(4,label[1])]
                p.face(((a,offset,b),(q,offset,t),(q,rise,t),(a,rise,b)),
                       shade(skin,1 if j%2 else shadow),uv)
        if large and max(abs(x),abs(z))<6300:
            bays=3 if w>58 else 2
            length=w/bays
            for i in range(bays):
                a=(i-(bays-1)*.5)*length
                cap=h-(3.19 if (i==0 and z%3>1.9) else 0)
                t=.056 if i%2 else -.056
                loft(a,d*t,length,d*.86,cap,base,.78)
                # The stair projections at the back interrupt the
                # roof silhouette, and are visible even in the air camera.
                core=length*.26
                loft(a+length*.16,d*.36,core,d*.28,cap+2.93,
                     shade(base,.81),.79)
                if max(abs(x),abs(z))<3890:
                    p.box('acb0a6',a-length*.19,cap+.74,-d*.11,length*.27,1.55,d*.32,61)
        else:
            loft(0,0,w,d,h,base,.79)
            if large:
                p.box('bdbba9',w*.19,h+1.52,0,w*.23,3.1,d*.56,61)
            elif w>28 and d>16 and max(abs(x),abs(z))<5250:
                # Narrow clerestory strip on the broad workshop roofs.
                p.box('99a4a3',0,h+.82,0,w*.71,1.7,d*.22,61)
        summary['blocks']+=1
        if summary['blocks']%2000==0:print('SHAPES',summary['blocks'],len(field),flush=True)
        return True
    # Sample occupied 8 m cells directly. No skyline over a forest or
    # reservoir. Shared headings suggest the orientation of each district.
    x,z=np.where(tiles==50)
    for k in rng.sample(range(len(x)),min(47000,len(x))):
        u=(int(x[k])-1024)*8+rng.uniform(-4,4);v=(int(z[k])-1024)*8+rng.uniform(-4,4)
        dist=hypot(u,v)
        if dist<633 or dist>8530:continue
        if rng.random()<fade(3700,9820,dist)*.66:continue
        a=rng.uniform(-3,3)+round((17*sin(floor(u/509))+.29*floor(v/548))/12)*12
        # Tall clusters occupy continuous town blocks, not isolated
        # farmsteads in a wooded valley or the reservoir shoreline.
        neighborhood=(sin(floor(u/257)*7.55+floor(v/288)*.74)*.5+.5)
        chance=.114+.25*neighborhood
        large=(rng.random()<chance and v<3490 and
               sum(land(u+i,v+j)==50 for i,j in ((64,0),(-64,0),(0,64),(0,-64)))>=2)
        if large:
            w,d=rng.uniform(31,78),rng.uniform(12,20)
            h=3.19*round(rng.uniform(9,17)+neighborhood*10)
        elif rng.random()<.33:w,d,h=rng.uniform(28,51),rng.uniform(17,47),rng.uniform(9,17)
        else:w,d,h=rng.uniform(9,24),rng.uniform(8,21),rng.uniform(8,22)
        block(u,v,w,d,h,a,large)
        if summary['blocks']>=8900:break
    studio.flush()
    print('BASIN',dict(summary),flush=True)

def coppice(x,z,r,y,h,close):
    p=studio.cell('woods',x,z,span=563 if max(abs(x),abs(z))<1210 else 1650)
    base=rng.choice(('355433','375339','29482e','536842','46603a','344f35','3e5b3b','53643e','325239'))
    k=rng.uniform(.63,1.23)
    a=rng.random()*6.28
    def crown(cx,cz,rx,rz,top,count):
        # Irregular faceted masses continue up the wooded ridges. Keep
        # a skirt into the slope so that silhouettes have no air gaps.
        cap=(cx+rng.uniform(-.29,.29)*rx,top,cz+rng.uniform(-.29,.29)*rz)
        ring=[]
        for i in range(count):
            angle=a-i*2*pi/count
            u=cx+rx*cos(angle)*rng.uniform(.81,1.22)
            v=cz+rz*sin(angle)*rng.uniform(.81,1.22)
            q=floor_at(u,v)
            shelf=min(top-.1,q+h*rng.uniform(.31,.77))
            # On a steep uphill shoulder the surveyed ground may already
            # lie above the down-slope crown. Never fold its edge inside-out.
            ring.append((u,shelf,v,min(q,shelf+1.77)))
        # Use a continuous radial normal across the whole crown in the
        # regional shader. The crown lobes have geometry at the skyline.
        rim=[(-4+(pt[0]-cx)/rx,(pt[2]-cz)/rz) for pt in ring]
        for i,b in enumerate(ring):
            j=(i+1)%count
            c=ring[j]
            p.face([cap,b[:3],c[:3]],shade(base,rng.uniform(.99,1.078)),
                   [(-4,0),rim[i],rim[j]])
            p.face([b[:3],(b[0],b[3]-2,b[2]),(c[0],c[3]-2,c[2]),c[:3]],
                   shade(base,.86),[rim[i],rim[i],rim[j],rim[j]])
    crown(x,z,r,r*k,y+h,6 if close else 5)
    if close and rng.random()>.36:
        crown(x+r*.61*cos(a),z+r*.7*sin(a),r*.63,r*.52,y+h*rng.uniform(.77,1.15),4)
    summary['groves']+=1


def ecotone(x,z):
    # Overlap near and middle-distance forest along an irregular contour.
    return edge(x,z)+21*sin(x*.036+z*.014)+11*cos(z*.081-x*.013)+7*sin(x*.197+z*.143)

def transition_forest():
    grove=Random(209047)
    pitch=6.52
    m=ceil(268/pitch)
    for i in range(floor(X0/pitch)-m,ceil(X1/pitch)+m):
        for j in range(floor(Z0/pitch)-m,ceil(Z1/pitch)+m):
            x=(i+grove.uniform(-.41,.41))*pitch;z=(j+grove.uniform(-.41,.41))*pitch
            margin=edge(x,z)
            if margin<=0 or margin>266:continue
            if land(x,z)!=10 and (margin>65 or land(x,z) not in (20,30)):continue
            if covered(x,z):continue
            fadeout=fade(61,218,ecotone(x,z))
            if grove.random()<.048+.952*fadeout:continue
            size=grove.uniform(.99,1.64)+fadeout*.34
            if not studio.gap(x,z,1.44*size):continue
            model=grove.choices((0,1,2,3,4),(30,21,25,21,3))[0]
            studio.plants.append(dict(model=model,at=xyz(x,floor_at(x,z)-.31,z),
                turn=grove.randrange(360),size=round(size,3),background=True))
            studio.reserve(x,z,1.24*size)
            summary['transition trees']+=1


def woods():
    # Jittered cascades overlap rather than forming a straight line of
    # trees at the nominal distance of a ring.
    for start,end,pitch in ((0,494,8.4),(475,932,15.5),(901,1496,24),(1464,2510,39),(2419,4983,66)):
        m=ceil(end/pitch)
        for i in range(-m,m+1):
            for j in range(-m,m+1):
                x=(i+rng.uniform(-.55,.55))*pitch;z=(j+rng.uniform(-.55,.55))*pitch
                dist=hypot(x,z)
                if dist<start or dist>end or edge(x,z)<19:continue
                fill=fade(54,182,ecotone(x,z)) if dist<615 else 1.
                if fill<1 and rng.random()>fill:continue
                code=land(x,z)
                if code!=10 and not (dist<1180 and code in (20,30,50) and rng.random()<.31):continue
                if covered(x,z):continue
                if rng.random()<.15+.79*fade(2300,4500,dist):continue
                r=pitch*(rng.uniform(.47,.91) if code==10 else .31)
                if dist>1470 and rng.random()<.31:continue
                r*=.65+.35*fill
                h=(rng.uniform(5.4,11.9)+r*.25)*(.51+.49*fill)
                coppice(x,z,r,floor_at(x,z),h,dist<522)
        studio.flush()
    print('CROWNS',dict(summary),flush=True)


def panorama(s):
    global studio,ground,near,tiles,broad,surfaces,summary,rng,transport
    studio=s
    slope.cache_clear()
    surfaces=defaultdict(list)
    summary=Counter()
    rng=Random(71842)
    with np.load(s.root/'ridge.npz') as data:
        near=data['near'].astype('f')*.1
        ground=data['height'].astype('f')*.1
        tiles=data['cover']
        broad=data['belt']
    transport=strata()
    terrain()
    suburbs()
    transition_forest()
    woods()
    assert summary['grade fallbacks']==0
    surfaces.clear();slope.cache_clear()
