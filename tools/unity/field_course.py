"""Blender export for the destructible valley walls, overlooks and benches.

Preserve every board of the original walkable floor. Regenerate only the
fittings catalogued in valley_bays.py. Coordinates inside one apron use
Unity X across the wall, Y up, Z along the run. Units are metres.
"""
from block_geometry import *
import valley_bays as baked
from collections import Counter
from math import ceil
from random import Random
target=U.parent/'FieldCourse'
target.mkdir(parents=True,exist_ok=True)
rng=Random(43161)
between=rng.uniform
# The authoring format retains the original style and names of every tile
# from which the old fittings were removed. No runtime spatial guessing.
ribbons=[]
signs={}
with (target/'Retired.bytes').open('wb') as file:
    for idx,style,v,f,selected,scans in baked.profile():
        file.write(struct.pack('<iii',idx,style,len(selected)))
        file.write(np.packbits(selected,bitorder='little').tobytes())
        if style==23:
            for j,mask in scans:
                signs[j]=v[f[mask]]
    file.write(struct.pack('<iii',-1,0,0))

items=[]
def asset(p):
    i=len(items)
    items.append(p)
    return i
# A thin, wavy fired rim. Every curve and broken edge has a return face.
def arc(p,c,start,end,r,lip,zc,y,thick=.016,n=7,bowl=False,bite=0.):
    tilt=lambda x:lip*(x-start)/(end-start)
    def section(x):
        q=[]
        for l in (0,1):
            row=[]
            for k in range(n+1):
                a=-1.36+2.72*k/n;radius=r-thick*l
                edge=(between(-bite,bite) if bite else 0)
                row.append((x+edge,y+tilt(x)+(1 if not bowl else -1)*radius*cos(a),zc+radius*sin(a)))
            q.append(row)
        return q
    A,B=section(start),section(end)
    def quad(points,col):
        p.face(points[::-1] if bowl else points,col)
    # z runs from -r to +r, cross(+z,+x) points up.
    for i in range(n):
        j=i+1
        quad([A[0][i],A[0][j],B[0][j],B[0][i]],shade(c,1-.035*abs(i-n*.5)))
        quad([A[1][j],A[1][i],B[1][i],B[1][j]],shade(c,.66))
        quad([B[0][i],B[0][j],B[1][j],B[1][i]],shade(c,1.22))
        quad([A[0][j],A[0][i],A[1][i],A[1][j]],shade(c,1.11))
    quad([A[0][0],B[0][0],B[1][0],A[1][0]],c)
    quad([A[1][n],B[1][n],B[0][n],A[0][n]],c)

def stone(p,col,x,y,z,w,h,d,breakage=False):
    # Irregular cross-sections cut in XZ, four small bevels at each end.
    x0=x-w*.5;x1=x+w*.5;z0=z-d*.5;z1=z+d*.5
    e=min(w,h,d)*.27
    poly=[(x0,z0+e),(x0,z1-e),(x0+e,z1),(x1-e,z1),(x1,z1-e),(x1,z0+e),(x1-e,z0),(x0+e,z0)]
    def ring(t,f):
        q=[]
        for a,b in poly:
            jag=.21 if breakage else .063
            q.append((x+f*(a-x)+between(-jag,jag)*min(w,h),y+t*h+between(-.04,.04)*h,z+f*(b-z)+between(-jag,jag)*min(d,h)))
        return q
    one,two,three,four=ring(-.5,.84),ring(-.31,1),ring(.32,.99),ring(.5,.82)
    def cap(q,c):
        for i in range(1,len(q)-1):p.face([q[0],q[i],q[i+1]],shade(c,between(.91,1.04)))
    cap(four,col);cap(one[::-1],shade(col,.59))
    for lo,hi,shade0 in ((one,two,.68),(two,three,1),(three,four,1.08)):
        for i in range(8):
            k=(i+1)%8
            p.face([lo[i],lo[k],hi[k],hi[i]],shade(col,between(.9,1.045)*shade0))
def wall(p,w,h):
    # Reveal both sides of the coursed granite at an opening. Mortar stays
    # tucked behind the fractured stone. Nothing spans two collider bays.
    rows=round(h/.208)
    p.box('8a7761',0,h*.5,0,.338,h-.035,w-.032)
    for row in range(rows):
        zd=-w*.5
        while zd<w*.5-.06:
            step=min(w*.5-zd,between(.265,.565))
            if w*.5-zd-step<.166:step=w*.5-zd
            v=rng.choice(('ac9f83','ad916c','b79b78','a59579','b09c7b','baa78c','947e62'))
            col=shade(v,between(.89,1.075)*(1 if row else .76))
            stone(p,col,0,(row+.5)*h/rows,zd+.5*step,between(.41,.456),h/rows-.012,step-.009)
            zd+=step
    p.box('8d816a',0,h+.017,0,.468,.072,w-.004)
    p.box('423f3a',0,h+.055,0,.529,.034,w-.002)
    count=max(1,round(w/.24));step=w/count
    for i in range(count):
        z=-w*.5+step*(i+.5)
        tone=shade(rng.choice(('4d5155','3e4346','45494c','454a4e')),between(.91,1.06))
        for side in (-1,1):
            a=min(0,side*.316);b=max(0,side*.316)
            arc(p,tone,a,b,.5*step+.004,-side*.074,z,h+.176+(0 if side==1 else -.074),n=6,bowl=True)
            arc(p,shade(tone,1.1),a,b,.054,-side*.074,z-.5*step,h+.169+(0 if side==1 else -.074),n=5)
        arc(p,shade(tone,.92),-.085,.085,.07,0,z-.5*step,h+.175,n=5)
def timber(p,x,y,z,w,h,d,c,weather=1.):
    # A bevel on every long corner, dark oxidised end grain.
    e=min(w,h,d,.065)*.13
    pts=[(-w*.5+e,-h*.5),(w*.5-e,-h*.5),(w*.5,-h*.5+e),(w*.5,h*.5-e),
        (w*.5-e,h*.5),(-w*.5+e,h*.5),(-w*.5,h*.5-e),(-w*.5,-h*.5+e)]
    front=[(x+a,y+b,z+d/2)for a,b in pts]
    back=[(x+a,y+b,z-d/2)for a,b in pts]
    for i in range(8):
        j=(i+1)%8
        p.face([back[i],back[j],front[j],front[i]],shade(c,weather*(1.13 if i%2 else 1)))
    for seq in (front,back[::-1]):
        for j in range(1,7):p.face([seq[0],seq[j],seq[j+1]],shade(c,.69))
def seat(p,back):
    for k,c in enumerate(('805b37','805734','86613a','785334')):
        x=(k-1.5)*.113
        timber(p,x,.409,0,.106,.057,1.678,c)
        for s in (-.632,.632):
            p.rod('574939',(x,.437,s),(x,.442,s),.007,n=6)
    for s in (-.632,.632):
        for a in (-1,1):
            p.rod('413d34',(a*.153,.023,s),(a*.129,.36,s),.022,n=7)
            p.box('3b3732',a*.153,.015,s,.09,.028,.097)
        p.box('3b3934',0,.359,s,.425,.045,.054)
        if back:
            p.rod('423d34',(.12,.3,s),(.267,.881,s),.024,n=7)
    if back:
        for y in (.622,.765):
            timber(p,.181+.213*(y-.6),y,0,.051,.126,1.69,'805a39')
    p.rod('554633',(0,.326,-.627),(0,.326,.627),.019,n=6)
def guard(p,w,last=False):
    for y in (.38,1.01):
        p.rod('383833',(0,y,-w*.5),(0,y,w*.5),.039,n=10)
    for z in ((-w*.5,w*.5) if last else (-w*.5,)):
        timber(p,0,.548,z,.102,1.096,.102,'48413b')
        p.box('343331',0,1.108,z,.116,.026,.116)
        p.box('343331',0,.027,z,.159,.054,.159)
        for y in (.38,1.01):
            p.rod('706354',(-.059,y,z),(.059,y,z),.015,n=7)

def tag(p,code,b):
    for z in (-.677,.677):
        p.box('423f36',.009,.141,z,.045,.505,.042)
    p.box('405445',0,.399,0,.058,.562,1.72)
    for y in (.12,.675):
        p.box('867859',-.006,y,0,.074,.024,1.74)
    for z in (-.852,.852):
        p.box('887b57',-.007,.4,z,.071,.54,.019)
    note=Part('Enamel lettering')
    for tri in signs[code]:
        t=tri[::-1]
        local=baked.local(t['p'],b)
        coords=[(-.031,y-.058-.871,-z) for x,y,z in local]
        # Original sign faces back towards the approach, local -X.
        uv=list(t['uv'])
        if np.cross(np.subtract(coords[1],coords[0]),np.subtract(coords[2],coords[0]))[0]>0:
            coords.reverse();uv.reverse()
        note.face(coords,'ffffff',uv=uv)
    return asset(note)
def site(which,b):
    group=dict(proxy=which,clear=[],parts=[])
    ribbons.append(group)
    return group
def portion(group,title,x,y,z,w,h,d,yaw=0,offset=0):
    s=Part(title)
    info=dict(id=asset(s),kind=title,at=xyz(x,y,z),size=xyz(w,h,d),yaw=yaw,lift=offset,sign=-1)
    group['parts'].append(info)
    return s,info

for i,b in baked.walls:
    q=site(i,b)
    q['clear'].append(i)
    _,h,d=b['size']
    cnt=max(1,round(d/1.38));w=d/cnt
    for j in range(cnt):
        # The stair cheeks kept the former terrain datum. Follow the raised
        # upper terrace with a 0.94 m parapet and a buried retaining course.
        # Sink the two downhill footings through their lowest edge.
        grade={1684:1.00,1690:1.00,1615:-.17,1823:-.05}.get(i,0)
        # The buried masonry cannot be hit from a basement or throw
        # fragments from below the ground. Mesh remains continuous.
        buried=1.008 if i in (1684,1690) else 0
        p,n=portion(q,'course',0,-h*.5+grade,-d*.5+w*(j+.5),.493,h+.198-buried,w,offset=buried)
        wall(p,w,h)
for i,b in baked.decks:
    q=site(i,b)
    _,h,d=b['size']
    for j,c in enumerate(baked.proxies):
        if c['owner']!=-1 or b==c or c['size'][:2] not in ([.105,1.16],[.42,.09]):continue
        xyz0=baked.local(np.array([c['at']]),b)[0]
        if abs(xyz0[0])<1.35 and abs(xyz0[2])<d*.5+.18 and -.2<xyz0[1]<1.95:q['clear'].append(j)
    cnt=round((d-.16)/1.47);step=(d-.16)/cnt
    for j in range(cnt):
        p,n=portion(q,'bar',1.162,.058,-d*.5+.08+step*(j+.5),.109,1.13,step)
        guard(p,step,j==cnt-1)
    for side in (-1,1):
        p,n=portion(q,'end',.1,.058,side*(d*.5-.068),.102,1.03,1.9,90)
        guard(p,1.9,True)
    # On the twin-seat overlook keep a clear aisle from the backed bench.
    p,n=portion(q,'seat',.15,.058,(-1 if i==1042 else 1)*d*.22,.464,.438,1.686)
    seat(p,False)
    p,n=portion(q,'sign',1.121,.929,0,.082,.705,1.72)
    n['sign']=tag(p,i,b)
for i,b in baked.benches:
    q=site(i,b);q['clear'].append(i)
    p,n=portion(q,'backrest',0,-.44,0,.478,.451,1.69)
    seat(p,True)
from lodge_sittings import install
install(baked,asset,site,timber)

# High-energy and impact chips are deliberately small enough that the
# boardwalk remains navigable. Shards have a different interior pigment.
pieces=[]
for family,count in (('stone',5),('clay',6),('splinter',5),('bolt',3),('plaque',1),('plaster',5),('brick',4)):
    for j in range(count):
        p=Part(family)
        pieces.append(dict(kind=family,id=asset(p)))
        if family=='stone':
            stone(p,shade('ae9b80',between(.72,1.07)),0,0,0,between(.145,.285),between(.088,.207),between(.115,.314),True)
        if family=='clay':
            half=between(.05,.124)
            arc(p,shade('484a4c',between(.75,1.2)),-half,half,.057 if j%2 else .085,.018,0,-.012,n=6,bowl=bool(j%2),bite=.022)
        if family=='splinter':
            w=between(.018,.064);h=between(.008,.036);d=between(.094,.46)
            # Saw-toothed ends and long, darkened fibres.
            pts=[(w*.5,h*.5),(-w*.5,h*.5),(-w*.5,-h*.5),(w*.5,-h*.5)]
            a=[(x,y,between(-.64,-.32)*d) for x,y in pts]
            b=[(x,y,between(.21,.69)*d) for x,y in pts]
            for k in range(4):p.face([a[k],a[(k+1)%4],b[(k+1)%4],b[k]],shade('82522f',between(.74,1.1)))
            p.face(b,'b1895b');p.face(a[::-1],'cc9668')
        if family=='bolt':
            s=between(.105,.25)
            p.rod('39372d',(0,0,-s),(.032,.047,.015),.014,n=6)
            p.rod('454336',(.032,.047,.015),(.032,.047,s),.014,n=6)
        if family=='plaque':
            timber(p,0,0,0,.032,.23,.528,'586345')
        if family=='plaster':
            stone(p,shade('c6bba5',between(.84,1.09)),0,0,0,between(.033,.12),between(.011,.044),between(.069,.17),True)
        if family=='brick':
            stone(p,shade('935740',between(.84,1.09)),0,0,0,between(.10,.18),between(.055,.09),between(.084,.22),True)

with (target/'Banks.valleymesh').open('wb') as sink,gzip.GzipFile(fileobj=sink,mode='wb',mtime=0,filename='',compresslevel=3) as g:
    g.write(struct.pack('<4si',b'VCM1',len(items)))
    totals=Counter()
    for i,p in enumerate(items):totals[p.name]+=p.write(g,i)
(target/'Roster.json').write_text(json.dumps(dict(ribbons=ribbons,debris=pieces),separators=(',',':')),'utf8')
print('courses and deck hardware',len(ribbons),'groups',len(items),'pieces',sum(totals.values()),'triangles')
print('profile',totals)
