"""Songgang horizon for Blender.

Run after block_geodata.py, in background Blender. This file builds the
non-playable landscape and keeps the playable district, buildings and
navigation meshes unchanged. See docs/SONGGANG_HORIZON_208.md.
"""
import json, gzip, struct, sys, os, math
from pathlib import Path
from math import floor, ceil, sin, cos, pi, hypot
from random import Random
from collections import defaultdict, Counter
from functools import lru_cache

import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

args=sys.argv[sys.argv.index('--')+1:]
root=Path(args[0]).resolve()
dest=Path(args[1]).resolve()
dest.mkdir(parents=True,exist_ok=True)
sys.path.insert(0,args[2] if len(args)>2 else str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
import block_beyond as town
import block_rim as rim
from block_geometry import Part, pigment, shade, fade

# Keep the existing city blocks within the five by six District sector
# rectangle. Their last ground vertices are on these survey lines, not
# the 200 m batch coordinates. Join each to its counterpart exactly.
X0,X1,Z0,Z1=-610,590,-392,598
CX,CZ=-10,103
tag=208000
rng=Random(713082)
areas={}
summary=Counter()
aerial=json.loads((root/'parcels.json').read_text(encoding='utf-8'))
with np.load(root/'land.npz') as d:
    ground=d['height'].astype(np.float32)*.1
    tiles=d['cover']
    broad=d['belt']

def edge(x,z):
    return max(X0-x,x-X1,Z0-z,z-Z1)

def land(x,z):
    if max(abs(x),abs(z-128))<8188:
        return int(tiles[1024+round(x/8),1024+round((z-128)/8)])
    if max(abs(x),abs(z-128))<14330:
        return int(broad[448+round(x/32),448+round((z-128)/32)])
    return 10


def section(x,z,kind):
    cell=(700 if max(abs(x),abs(z-128))<2100 else
          2100 if max(abs(x),abs(z-128))<6300 else 8400)
    if kind==0:cell=2400 if cell<8400 else 14000
    k=(kind,cell,floor(x/cell),floor((z-128)/cell))
    if k not in areas:areas[k]=Part('Songgang view '+str(k))
    p=areas[k];p.frame()
    return p


@lru_cache(160000)
def slope(x,z):
    border=edge(x,z)
    if border<.001:return rim.height(x,z)
    d=hypot(x,z-128)
    if d>34000:
        # Continue below the geometric horizon, instead of ending on a
        # straight visible line or raising a wall in front of the sky.
        a=33992/d
        return slope(x*a,128+(z-128)*a) * (1-fade(34000,42000,d)) - (d-34000)*.057
    xx=1152+x/30
    zz=1152+(z-128)/30
    i=floor(xx);j=floor(zz)
    tx=xx-i;tz=zz-j
    g=float(((1-tx)*ground[i,j]+tx*ground[i+1,j])*(1-tz)+
            ((1-tx)*ground[i,j+1]+tx*ground[i+1,j+1])*tz)
    if d>4500:g-=fade(4500,12000,d)*d*d/12742000
    if border>=125:return g
    # Keep the grade of the existing apron on all sides. Sampling
    # across its edge would re-introduce the old ring of artificial hills.
    x0=max(X0,min(X1,x))
    z0=max(Z0,min(Z1,z))
    u=fade(0,125,border)
    return rim.height(x0,z0)*(1-u)+g*u


palette={10:'43583c',20:'6c7c52',30:'7e8c59',40:'879364',50:'948e81',
         60:'9b916d',70:'a9b6b5',80:'385b58',90:'607a50',95:'304b37',100:'718054'}
# Colours of the original district terrain adjacent to each edge.
def original(x,z):
    if rim.street(x,z):tone='666865'
    elif rim.street(x,z,4):tone='979283'
    elif x<-518 or min(z+317,565-z,480-x)<0:tone='425536'
    elif x<-250 and -120<z<327:tone='aaa28e'
    elif (x>251 and -104<z<348) or z<-60 and x>-170:tone='a49e8e'
    else:tone='788458'
    return pigment(tone)


def strata():
    # A unique local material surface laid out in Blender. Values are
    # derived from land classes and approach geometry; no map tiles,
    # aerial screenshots, lettering or map icons are used as textures.
    bank=np.zeros((256,3),'f')
    for key,col in palette.items():bank[key]=pigment(col)
    # 4 m texels. Both channels in Unity use the same X / Z convention.
    arr=bank[np.repeat(np.repeat(tiles[512:1536,512:1536].T,2,axis=0),2,axis=1)]
    random=np.random.default_rng(1001)
    samples=np.arange(-1024,1024,dtype='f')*4+2
    for row in range(0,2048,96):
        x=samples[None,:];z=samples[row:row+96,None]+128
        n=arr[row:row+96]
        patch=np.sin(x*.134+np.cos(z*.106))*np.cos(z*.27)+np.cos(x*.098+z*.31)
        # Stagger rice fields, garden allotments and banks of deciduous canopy.
        allotment=(np.floor(x/47)*2+np.floor(z/38))%5
        classes=tiles[np.rint(x/8).astype(int)+1024,np.rint((z-128)/8).astype(int)+1024]
        noise=1+random.normal(0,.061,n.shape[:2])+.039*patch
        noise+=np.where(classes==40,.029*(allotment-2),0)
        noise+=np.where(classes==50,.036*np.sin(np.floor(x/25)+np.floor(z/32)*23),0)
        n*=noise[:,:,None]
    lanes=np.zeros((2048,2048),np.float32)
    def stroke(a,b,r,c,bright=0):
        x,z=a;dx,dz=b[0]-x,b[1]-z
        r=r*.5
        left=max(0,floor((min(a[0],b[0])-r-4)/4)+1024)
        right=min(2048,ceil((max(a[0],b[0])+r+4)/4)+1024)
        low=max(0,floor((min(a[1],b[1])-128-r-4)/4)+1024)
        high=min(2048,ceil((max(a[1],b[1])-128+r+4)/4)+1024)
        if right<=left or high<=low:return
        u=samples[None,left:right]-x;v=samples[low:high,None]+128-z
        f=np.clip((u*dx+v*dz)/max(.001,dx*dx+dz*dz),0,1)
        d=np.hypot(u-f*dx,v-f*dz)
        a1=np.clip((r+2-d)*.25,0,1)
        layer=arr[low:high,left:right]
        if bright:layer+=np.maximum(0,1-abs(d-r-1)*.37)[:,:,None]*bright
        layer[:]=layer*(1-a1[:,:,None])+a1[:,:,None]*c
        stamp=lanes[low:high,left:right]
        np.maximum(stamp,np.clip(r+5-d,0,1),out=stamp)
    for water in (True,False):
        for kind,width,bridge,path in aerial['roads']:
            if water!=(kind in ('river','canal')):continue
            path=np.array(path)*.1
            col=(59,88,82) if water else (85,82,77) if kind=='rail' else (111,113,110) if bridge else (83,86,84)
            for a,b in zip(path,path[1:]):stroke(a,b,width,col,0 if water else 19)
    # Hand-surveyed exit lanes from the original neighbourhood. Join to
    # the arterial alignments even where the street width was exaggerated.
    for horizontal,links in ((False,rim.VERTICAL),(True,rim.HORIZONTAL)):
        for m,w,a,b in links:
            for direction in (-1,1):
                pos=(X0 if direction<0 else X1) if horizontal else (Z0 if direction<0 else Z1)
                if not a-35<pos<b+62:continue
                p=(pos,m) if horizontal else (m,pos)
                q=(pos+direction*104,m) if horizontal else (m,pos+direction*104)
                stroke(p,q,2*w,(102,104,101),11)
    surf=bpy.data.images.new('Songgang / suburbs and waterways',width=2048,height=2048,alpha=False)
    surf.colorspace_settings.name='sRGB'
    samples4=np.ones((2048,2048,4),'f')
    np.clip(arr/255,0,1,out=samples4[:,:,:3])
    # Non-float byte images store RGB in the selected (sRGB) space.
    surf.pixels.foreach_set(samples4.ravel());surf.update()
    surf.filepath_raw=str(dest/'Hinterland.png')
    surf.file_format='PNG';surf.save()
    bpy.data.images.remove(surf)
    return lanes


def terrain():
    sx=[u for u in town.xs if X0<=u<=X1]
    sz=[u for u in town.zs if Z0<=u<=Z1]
    assert len(sx)==349 and len(sz)==287
    base=[[(x,Z0) for x in sx],[(X1,z) for z in sz],[(x,Z1) for x in sx[::-1]],[(X0,z) for z in sz[::-1]]]
    # Zipper successive contours; a single boundary edge per pair of
    # shared vertices. There are no overlapping flat terrain cards.
    def tri(a,b,c):
        x=(a[0]+b[0]+c[0])/3;z=(a[1]+b[1]+c[1])/3
        p=section(x,z,0)
        kind=land(x,z)
        col=shade(palette.get(kind,'667050'),1+.044*sin(.019*x+.024*z)+.05*cos(.013*z-.018*x))
        if edge(x,z)<13:col=original(x,z)
        abc=[a,b,c]
        assert (b[1]-a[1])*(c[0]-a[0])-(b[0]-a[0])*(c[1]-a[1])>0
        if max(abs(x),abs(z-128))<13500:survey(abc)
        p.face([(u,slope(u,v),v) for u,v in abc],col,[(-32+u/8192+.5,(v-128)/8192+.5) for u,v in abc])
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
    r=0
    while r<49000:
        step=min(590,max(15,r*.064))
        if r>26000:step=1080
        if r>34800:step=4500
        r+=step
        step=max(step,19)
        x1=X0-r;x2=X1+r;z1=Z0-r;z2=Z1+r
        xs=np.linspace(x1,x2,1+round((x2-x1)/step)).tolist()
        zs=np.linspace(z1,z2,1+round((z2-z1)/step)).tolist()
        ring=[[(x,z1) for x in xs],[(x2,z) for z in zs],[(x,z2) for x in xs[::-1]],[(x1,z) for z in zs[::-1]]]
        for a,b in zip(base,ring):band(a,b)
        base=ring
    print('CONTOURS',len(sx),len(sz),round(r),summary['terrain faces'],flush=True)


# Heights read back from the triangles rendered at each distance.
# Even a good raster elevation sample is not necessarily on a triangle
# when the side of that triangle is several hundred metres long.
surfaces=defaultdict(list)
occupied=defaultdict(list)

def grid(a,b,c,d,s):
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
    for k in grid(min(xs),max(xs),min(zs),max(zs),88):surfaces[k].append(plane)


def floor_at(x,z):
    for a,b,c,s,t,l,m,p,q in surfaces.get((floor(x/88),floor(z/88)),()):
        u=(x-a)*s+(z-b)*t
        if u< -1e-7 or u>1.0000001:continue
        v=(x-a)*l+(z-b)*m
        if v>=-1e-7 and u+v<=1.0000001:return c+u*p+v*q
    if edge(x,z)>0:summary['grade fallbacks']+=1
    return slope(x,z)


def reserve(box):
    for k in grid(*box,64):occupied[k].append(box)


def busy(x,z,w=0,d=0):
    for k in grid(x-w,x+w,z-d,z+d,64):
        for a,b,c,e in occupied.get(k,()):
            if x+w>a and x-w<b and z+d>c and z-d<e:return True
    return False


def asphalt(x,z):
    i=1024+floor(x/4);j=1024+floor((z-128)/4)
    return 0<=i<2048 and 0<=j<2048 and lanes[j,i]>.25


def simplify(points):
    # Collapse consecutive short and nearly straight segments. Preserve
    # stepped plans, shaped courtyards, long wings and changes in bearing.
    pts=[]
    for i,j in points:
        p=(i*.1,j*.1)
        if not pts or math.dist(pts[-1],p)>.55:pts.append(p)
    if len(pts)>1 and math.dist(pts[-1],pts[0])<.55:pts.pop()
    k=0
    while k<len(pts) and len(pts)>3:
        a=pts[k-1];b=pts[k];c=pts[(k+1)%len(pts)]
        if abs((c[0]-a[0])*(b[1]-a[1])-(c[1]-a[1])*(b[0]-a[0]))<.23*math.dist(a,c):
            del pts[k]
        else:k+=1
    return pts


def footprint(kind,n,pts,inner=False):
    if len(pts)<3:return
    xs,zs=zip(*pts)
    l,r,b,t=min(xs),max(xs),min(zs),max(zs)
    x=(l+r)*.5;z=(b+t)*.5
    if (edge(x,z)<0 and not inner) or min(r-l,t-b)<3:return
    if edge(x,z)<95 and busy(x,z,(r-l)/2,(t-b)/2):return
    area=sum(a[0]*c[1]-c[0]*a[1] for a,c in zip(pts,pts[1:]+pts[:1]))*.5
    if abs(area)<17:return
    if area>0:pts.reverse()
    edges=list(zip(pts,pts[1:]+pts[:1]))
    # The VCM writer reverses Z; all top loops are clockwise in XZ.
    top=[Vector((u,v,0)) for u,v in pts]
    tris=tessellate_polygon([top])
    if not tris:return
    reserve((l-2,r+2,b-2,t+2))
    apartment=kind in ('apartments','dormitory')
    plant=kind in ('industrial','roof','greenhouse')
    school=kind in ('school','university','kindergarten')
    retail=kind in ('commercial','retail','hotel')
    if not n:
        if apartment:
            n=rng.choice([11,12,14,15,15,15,16,17,19]) if abs(area)>200 else rng.choice([3,4,5,6])
        elif plant:n=rng.choice([1,1,1,1,2])
        elif school:n=rng.choice([3,4,4,5])
        elif retail:n=rng.choice([3,4,4,5,5,6,7,8,9,12])
        elif abs(area)>820:n=rng.choice([2,3,4,5,6,7,10])
        else:n=rng.choice([1,2,2,2,3,3,4])
    grades=[floor_at(u,v) for u,v in pts]+[floor_at(x,z)]
    high=max(grades)+n*(2.86 if apartment else 3.44)+(.9 if not plant else rng.uniform(3.15,6.65))
    bottom=min(grades)-max(1,min(11,(r-l+t-b)*.057))
    tone=rng.choice(('e5e2d8','d9d6ce','cdc6b9','dadccd','dad4be','c8d2d4') if apartment else
                    ('bcc8c7','ccc7b6','a1afab','cfd0c6','acb2af') if plant else
                    ('c2846b','b78c76','cebda5') if school else
                    ('c9c1b0','a19d91','b8b7b0','d3c6b7','b7afa5','cecfc8','b5a095','aab4b6'))
    roof=rng.choice(('5d8196','7b928a','b2baba','667c85','61939f','4e6a85','9caca8','91a6ae') if plant else
                    ('689479','6e9880','82a88a','97a795','a6a89e','7a9e84') if apartment else
                    ('7f9385','76978b','848b87','7c8788','89a27d','b69682','939488'))
    p=section(x,z,1)
    for i,j,k in tris:
        face=[pts[q] for q in (i,j,k)]
        a,c,e=face
        if (c[0]-a[0])*(e[1]-a[1])>(c[1]-a[1])*(e[0]-a[0]):face.reverse()
        p.face([(u,high,v) for u,v in face],roof)
    # Facades, not floating billboards. Only the long apartment faces
    # and inhabited room elevations get repeated panes.
    for a,c in edges:
        length=math.dist(a,c)
        if length<.01:continue
        u,v=a;g,h=c
        face=[(g,bottom,h),(g,high,h),(u,high,v),(u,bottom,v)]
        if not plant and length>(11 if apartment else 4):
            end=3+max(1,round(length/(2.82 if apartment else 3.5)))
            low=-(max(grades)-bottom)/3
            p.face(face,tone,[(3,low),(3,n),(end,n),(end,low)])
        else:p.face(face,shade(tone,.84 if not plant else .95))
    a,c=max(edges,key=lambda e:math.dist(*e))
    w=math.dist(a,c)
    if w>10:
        # Move rooftop additions in from a real edge. A long dividing
        # wall on these buildings normally carries the entrance stair.
        ux=(c[0]-a[0])/w;uz=(c[1]-a[1])/w
        yaw=-math.degrees(math.atan2(uz,ux))
        p.frame(((a[0]+c[0])/2,high,(a[1]+c[1])/2),yaw)
        def within(u,d):
            q=(a[0]+c[0])/2+u*ux-d*uz;s=(a[1]+c[1])/2+u*uz+d*ux
            check=False
            for (i,j),(k,h) in edges:
                if (j>s)!=(h>s) and q<i+(k-i)*(s-j)/(h-j):check=not check
            return check
        def service(u,d,bw,bd,hue,dh):
            if not all(within(u+i*bw*.5,d+j*bd*.5) for i in (-1,1) for j in (-1,1)):return
            p.box(hue,u,dh*.5,d,bw,dh,bd,61)
        if apartment or n>=9:
            for u in ([-w*.24,w*.24] if w>35 else [0]):
                service(u,-5.7,6.6,5.48,shade(tone,.89),3.19)
                if edge(x,z)<680:
                    p.box('809398',u,(bottom-high)*.47,.08,2.7,(high-bottom)*.953,.33,61)
            if w>24:p.box('bdbeb3',0,-.28,.03,w,.62,.24,61)
        elif plant and w>27 and edge(x,z)<1520:
            for d in (-5,-13,-21)[:rng.choice([1,2,3])]:
                service(0,d,min(w*.68,44),1.91,shade(roof,1.32),.94)
            p.face([(-w*.42,-3.2,.03),(w*.42,-3.2,.03),(w*.42,-1.6,.03),(-w*.42,-1.6,.03)],'5d717a')
        elif edge(x,z)<640:
            service(w*.23,-3.6,3.4,3.2,shade(tone,.88),1.95)
            if school:p.box('e1dbc9',0,-.52,.04,w,.59,.42,61)
    summary['surveyed outlines']+=1
    if apartment:summary['apartment blocks']+=1
    if plant:summary['industrial']+=1


def neighbours():
    s=town.NeighbourSurvey()
    s.blocks()
    summary['mill fronts']=town.warehouses(s)
    for plot in s.plots:reserve(plot)
    # Retain all of the individually surveyed and dressed streets before
    # picking up the surrounding OSM footprints, including the east mills.
    for kind,n,points in aerial['buildings']:footprint(kind,n,simplify(points))
    print('CITY',dict(summary),flush=True)


def densify():
    # Where footprints are missing, populate only the built-up class.
    # Individual neighbourhoods share a heading and an age range.
    for radius,pitch,limit in [(0,31,2020),(2020,53,3550),(3550,87,6250),
                               (6250,145,9310),(9310,243,12880)]:
        m=ceil(limit/pitch)
        for i in range(-m,m+1):
            for j in range(-m,m+1):
                x=(i+rng.uniform(-.33,.33))*pitch;z=128+(j+rng.uniform(-.39,.39))*pitch
                dist=hypot(x,z-128)
                if not radius<=dist<limit or edge(x,z)<-5:continue
                if land(x,z)!=50 or asphalt(x,z):continue
                if rng.random()<.11+.8*fade(8900,12900,dist):continue
                pattern=sin(floor(x/325)*56+floor(z/295)*4)
                turn=floor(pattern*6)+(90 if pattern>.18 else 0)+(20 if pattern<-.6 else 0)
                high=pattern>.662 and dist>2100 and rng.random()>.18
                # The built-up colour helps to maintain city density
                # beyond the last resolvable window in the panorama.
                d=rng.uniform(.29,.49)*min(109,pitch)
                w=rng.uniform(.51,.88)*min(146,pitch)
                if high:d=min(19,d);w=min(67,w)
                if abs(turn)>45:span,depth=d*.56,w*.56
                else:span,depth=w*.56,d*.56
                if busy(x,z,span+1,depth+1):continue
                if dist<4000:
                    if any(asphalt(x+u*span,z+v*depth) for u,v in ((-1,0),(1,0),(0,1),(0,-1))):continue
                if dist<7100 and any(land(x+u*span,z+v*depth)==80 for u,v in ((-1,1),(1,-1))):continue
                g=[floor_at(x+u*span,z+v*depth) for u in (-1,1) for v in (-1,1)]
                if max(g)-min(g)>max(w/2,10):continue
                reserve((x-span,x+span,z-depth,z+depth))
                n=(rng.choice((9,12,12,15,17,19,22,25)) if high else
                   rng.choice((2,3,4,4,5,6,7,8,10,12)) if pattern<-.58 else
                   rng.choice((1,2,2,3,3,4,5,5)))
                low=min(g)-min(15,1.8+w*.1);top=max(g)+n*(2.89 if high else 3.32)+1.45
                p=section(x,z,1)
                p.frame((x,low,z),turn)
                wall=rng.choice(('e0dbcb','deded7','d1d5cd','d0c5b8','c9caca') if high else
                                ('b9c2c4','cdcabe','c1bcb5','a6a69b','abaa94','abaeb3','b4a59b'))
                roof=rng.choice(('668976','94a694','98af98','8a8f8c') if high else
                                ('738e83','5f8598','94a197','7e8388','8f9896','9a927c','7f8b7e'))
                h=top-low
                p.box(wall,0,h/2,0,w,h,d,48)
                p.face([(-w/2,h,-d/2),(-w/2,h,d/2),(w/2,h,d/2),(w/2,h,-d/2)],roof)
                for sign in (-1,1):
                    f=sign*d*.5;k=w*.5
                    u=3+round(w/3.3);v=-(max(g)-low)/3
                    p.face([(-k,0,f),(-k,h,f),(k,h,f),(k,0,f)][::-sign],wall,[(3,v),(3,n),(u,n),(u,v)][::-sign])
                if high and dist<4800 or dist<1020 and n>1:
                    p.box(shade(wall,.92),-w*.21,h+1.37,-.157*d,min(8,w/3),2.74,min(7,d/2),61)
                summary['infill']+=1


def crossings():
    for kind,width,bridge,path in aerial['roads']:
        if not bridge or len(path)<2:continue
        points=[(i*.1,j*.1) for i,j in path]
        if min(edge(x,z) for x,z in points)<7 or min(hypot(x,z-128) for x,z in points)>4110:continue
        length=sum(math.dist(a,b) for a,b in zip(points,points[1:]))
        if length<31:continue
        # Ease the road surface up only over a depression. Bridge seats
        # and piers use the same terrain samples as the embankment.
        ds=[0]
        for a,c in zip(points,points[1:]):ds.append(ds[-1]+math.dist(a,c))
        heights=[floor_at(*q) for q in points]
        left=heights[0];right=heights[-1]
        if abs(left-right)>length*.19:continue
        p=section(*points[0],2)
        old=None;last=0
        for idx,(a,c) in enumerate(zip(points,points[1:])):
            m=math.dist(a,c)
            if m<.02:continue
            sx=(c[1]-a[1])/m;sz=-(c[0]-a[0])/m
            count=ceil(m/23)
            for j in range(0 if not old else 1,count+1):
                f=j/count;alpha=(ds[idx]+f*m)/length
                x=a[0]*(1-f)+c[0]*f;z=a[1]*(1-f)+c[1]*f
                y=floor_at(x,z)
                top=max(y+.4,left*(1-alpha)+right*alpha+min(6.2,length*.046)*sin(alpha*pi)+.24)
                v=(x+sx*width*.5,top,z+sz*width*.5)
                u=(x-sx*width*.5,top,z-sz*width*.5)
                if old:
                    l,r=old
                    p.face([l,u,v,r],'696966' if kind!='rail' else '675b50')
                    p.panel('c2c1af',(l[0],l[1]-1.09,l[2]),(u[0],u[1]-1.09,u[2]),1.45,1)
                    p.panel('b9b9ad',(v[0],v[1]-1.09,v[2]),(r[0],r[1]-1.09,r[2]),1.45,1)
                if top>y+1.15 and alpha*length-last>27 and alpha<.975:
                    p.box('a2a197',x,(y+top)*.5-.8,z,2.4,top-y+1,2.7,60)
                    last=alpha*length
                old=u,v
        summary['bridge runs']+=1


def coppice(x,z,r,y,h,close):
    p=section(x,z,3)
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
            ring.append((u,min(top-.1,q+h*rng.uniform(.31,.77)),v,q))
        for b,c in zip(ring,ring[1:]+ring[:1]):
            p.face([cap,b[:3],c[:3]],shade(base,rng.uniform(.95,1.23)))
            p.face([b[:3],(b[0],b[3]-2,b[2]),(c[0],c[3]-2,c[2]),c[:3]],shade(base,.77))
    crown(x,z,r,r*k,y+h,6 if close else 5)
    if close and rng.random()>.36:
        crown(x+r*.61*cos(a),z+r*.7*sin(a),r*.63,r*.52,y+h*rng.uniform(.77,1.15),4)
    summary['groves']+=1


def woods():
    # Jittered cascades overlap rather than forming a straight line of
    # trees at the nominal distance of a ring.
    for start,end,pitch in ((0,1000,13),(962,1670,22),(1590,2630,32),(2430,4510,54)):
        m=ceil(end/pitch)
        for i in range(-m,m+1):
            for j in range(-m,m+1):
                x=(i+rng.uniform(-.55,.55))*pitch;z=128+(j+rng.uniform(-.55,.55))*pitch
                dist=hypot(x,z-128)
                if dist<start or dist>end or edge(x,z)<2:continue
                code=land(x,z)
                if code!=10 and not (dist<1180 and code in (20,30,50) and rng.random()<.31):continue
                if asphalt(x,z):continue
                if rng.random()<.15+.79*fade(2300,4500,dist):continue
                r=pitch*(rng.uniform(.47,.91) if code==10 else .31)
                if busy(x,z,r*.79,r*.79):continue
                h=rng.uniform(6,13.4)+r*.29
                coppice(x,z,r,floor_at(x,z),h,dist<970)
    print('SUBURBS',dict(summary),flush=True)


def stitch_district():
    # Outside the playable quarter, just *inside* the legacy terrain.
    # That area already had its ground, but the tree rows stopped at
    # X=519 and the warehouse runs at X=357. Flight sees all four
    # uncovered corners, even when the distant landscape is complete.
    from bisect import bisect_right

    def ground_at(x,z):
        i=bisect_right(town.xs,x)
        j=bisect_right(town.zs,z)
        a,b=town.xs[i-1:i+1];c,d=town.zs[j-1:j+1]
        u=(x-a)/(b-a);v=(z-c)/(d-c)
        return ((1-v)*((1-u)*rim.height(a,c)+u*rim.height(b,c))+
                v*((1-u)*rim.height(a,d)+u*rim.height(b,d)))

    def town_lot(x,z):
        return (z>418 and (x>386 or x<-225) or
                x<-415 and -302<z<-166 or
                x<-525 and z< -309 or
                x>445 and -110<z<318 or
                x>220 and -264<z<-136 and x<421)

    def vacant(x,z,a,b):
        return (not busy(x,z,a+1,b+1) and edge(x,z)<=-1 and
                not any(rim.street(x+i*a,z+j*b,.84) for i in (-1,0,1) for j in (-1,0,1)))

    # Fill missing parcels only outside the authored estates. Keep the
    # historic street alignment and protect the already dressed plots.
    for kind,n,outline in aerial['buildings']:
        pts=simplify(outline)
        if len(pts)<3:continue
        xs,zs=zip(*pts)
        x,z=(min(xs)+max(xs))*.5,(min(zs)+max(zs))*.5
        a,b=(max(xs)-min(xs))*.5,(max(zs)-min(zs))*.5
        if not town_lot(x,z) or not vacant(x,z,a,b):continue
        if max(abs(x)+a,abs(z-103)+b)>610:continue
        if min(a,b)<1.5 or max(a,b)>60:continue
        if max(ground_at(i,j) for i,j in pts)-min(ground_at(i,j) for i,j in pts)>5:continue
        footprint(kind,n,pts,True)
    # The industrial lots have broad, low, pitched roofs. Subdivide
    # residential parcels along the established roads on the northwest.
    for i in range(48):
        for j in range(45):
            x=-595+i*25+rng.uniform(-5,5)
            z=-384+j*22+rng.uniform(-3,3)
            if not town_lot(x,z) or land(x,z)!=50 or asphalt(x,z):continue
            if rng.random()<.12:continue
            industrial=z>400
            a=rng.uniform(8,14) if industrial else rng.uniform(5.5,9)
            b=rng.uniform(5,8.2) if industrial else rng.uniform(4.1,6.3)
            if not vacant(x,z,a+1.6,b+1.6):continue
            g=[ground_at(x+u*a,z+v*b) for u in (-1,1) for v in (-1,1)]
            if max(g)-min(g)>3.85:continue
            reserve((x-a-1.8,x+a+1.8,z-b-1.8,z+b+1.8))
            low=min(g)-1.74
            n=rng.choice((1,1,2,3) if industrial else (2,3,3,4,5,7))
            h=max(g)+n*3.15+(3.3 if industrial else .56)-low
            tone=rng.choice(('c2bfaa','c1c4bf','b7bfbe','c7c2b7','acb5b2'))
            p=section(x,z,1);p.frame((x,low,z))
            p.box(tone,0,h*.5,0,a*2,h,b*2,48)
            roof=rng.choice(('698290','879496','537e85','72978e','6a9895'))
            for t in (-1,1):
                uv=[(3,-.5),(3,n),(3+round(a*.68),n),(3+round(a*.68),-.5)]
                p.face([(-a,0,b*t),(-a,h,b*t),(a,h,b*t),(a,0,b*t)][::-t],tone,uv[::-t])
                p.box('59665f',0,h-.14,b*t,a*2+.46,.27,.32,61)
                if industrial:
                    p.face([(-a-.32,h,t*(b+.3)),(-a-.32,h+1.2,0),
                            (a+.32,h+1.2,0),(a+.32,h,t*(b+.3))][::-t],shade(roof,1+t*.1))
                    p.face([(a*t,h,-b),(a*t,h+1.2,0),(a*t,h,b)][::t],tone)
                    p.box('6f8485',t*a*.4,2.26,t*(b+.18),a*.61,4.59,.46,61)
                else:
                    p.box('dad5bf',t*a*.36,h*.46,t*(b+.31),.5,h*1.08,.75,61)
            if not industrial:
                p.box(roof,0,h+.04,0,2*a+.42,.23,2*b+.37,61)
                p.box('cfcabb',a*.29,h+1.24,0,3.9,2.55,3.4,61)
            summary['inner parcels']+=1

    # The four near folds of the terrain need individual tiered crowns
    # and a trunk. Avoid the abrupt, dark V-shaped gap visible from
    # above either end of the north-south road.
    surveyor=rim.Sectors()
    surveyor.random=Random(91307)
    for i in range(130):
        for j in range(108):
            x=X0+i*9.3+rng.uniform(-4.35,4.35)
            z=Z0+j*9.25+rng.uniform(-4.1,4.1)
            if edge(x,z)>-.65:continue
            west=z<-133 and (x>213 or x<-287)
            corner=z>390 and (x>319 or x<-218)
            fringe=x>460 and z<390
            if not (west or corner or fringe):continue
            dense=west and (x>505 or land(x,z)==10 or z<-246 and x>401)
            if x<-515 and z< -290:dense=land(x,z)!=50 or not busy(x,z,12,12)
            if z<-320 and -502<x<505:continue
            if not dense and rng.random()>(.56 if west or land(x,z)==10 else .23):continue
            r=rng.uniform(4.6,7.7) if dense else rng.uniform(2.4,4.56)
            if rim.street(x,z,.7+r*.41) or busy(x,z,r*.71,r*.71):continue
            h=rng.uniform(9,15.75) if dense else rng.uniform(7,12)
            y=ground_at(x,z)
            p=section(x,z,3)
            p.rod('4a4236',(x,y-2.6,z),(x+.12,y+h*.76,z-.1),.32,.12,n=4,cap=False)
            ang=rng.uniform(0,2*pi)
            for k in range(3 if dense else 2):
                a=ang+2.24*k
                lobe=r*rng.uniform(.63,.98)
                surveyor.foliage(p,x+lobe*.56*cos(a),y+h*(.47+.124*k),z+lobe*.48*sin(a),
                                 lobe,h*rng.uniform(.47,.64),False)
            summary['inner trees']+=1
    assert summary['inner trees']>345 and summary['inner parcels']>22
    print('SEAMS',dict(summary),flush=True)


def build():
    global lanes
    lanes=strata()
    terrain()
    neighbours()
    crossings()
    densify()
    woods()
    stitch_district()
    sectors=len(town.pieces)+len(areas)
    faces=0
    totals=Counter()
    with open(dest/'Beyond.valleymesh','wb') as out,gzip.GzipFile(fileobj=out,mode='wb',mtime=0,filename='',compresslevel=5) as g:
        g.write(struct.pack('<4si',b'VCM1',sectors))
        for first,group in ((0,town.pieces),(tag,areas)):
            for i,key in enumerate(sorted(group)):
                p=group.pop(key)
                assert p.f and len(p.p)==len(p.c)==len(p.uv)
                count=p.write(g,first+i)
                totals[(first,key[0])]+=count;faces+=count
                obj=bpy.context.collection.objects[-1];mesh=obj.data
                bpy.data.objects.remove(obj,do_unlink=True)
                bpy.data.meshes.remove(mesh)
    print('HORIZON',sectors,faces,'triangles',dict(totals),flush=True)
    assert summary['surveyed outlines']>2100 and summary['apartment blocks']>=215
    assert summary['bridge runs']>=7 and summary['groves']>1000 and summary['infill']>950
    assert faces<710000 and sectors<375 and summary['grade fallbacks']==0


if __name__=='__main__':
    build()
