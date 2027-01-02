"""Shape a continuous summit from SRTM and measured site characteristics.
The playable surfaces and offline navigation queries use the same grid.
"""
from pathlib import Path
from math import sin, cos, radians, hypot
import sys
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from citadel_plan import (WALL, PATHS, POSTS, PADS, GATES, APRON, BEACON, BASIN, WELLS,
                          ESCORT, DATUM, CREST, LOW, CENTRE, BOUNDS)

# 1 m collision grid. All points outside this margin are visual only.
X0,X1,Z0,Z1=-136,152,-212,304
NX,NZ=X1-X0+1,Z1-Z0+1

def fade(lo,hi,t):
    s=np.clip((t-lo)/(hi-lo),0,1)
    return s*s*(3-2*s)

def line(a,b,x,z):
    u,v=a
    dx,dz=b[0]-u,b[1]-v
    t=np.clip(((x-u)*dx+(z-v)*dz)/(dx*dx+dz*dz),0,1)
    return np.hypot((x-u)-dx*t,(z-v)-dz*t),t

def surface(a,x,z):
    # Same fixed SW-NE triangle split as the ground meshes.
    x=np.asarray(x,dtype=float)-X0
    z=np.asarray(z,dtype=float)-Z0
    i=np.clip(np.int32(x),0,NX-2)
    j=np.clip(np.int32(z),0,NZ-2)
    u=np.clip(x-i,0,1)
    v=np.clip(z-j,0,1)
    t=np.minimum(u,v)
    return a[i,j]*(1-np.maximum(u,v))+a[i+1,j]*(u-t)+a[i,j+1]*(v-t)+a[i+1,j+1]*t

def distance(x,z,pt):
    return np.hypot(x-pt[0],z-pt[1])

def oriented(x,z,p):
    x0,z0,w,d,yaw=p[:5]
    c=cos(radians(yaw));s=sin(radians(yaw))
    u=(x-x0)*c-(z-z0)*s
    v=(x-x0)*s+(z-z0)*c
    a,b=np.abs(u)-w/2,np.abs(v)-d/2
    return np.maximum(a,b)

def wall_range(x,z):
    dist=np.full((NX,NZ),1.e3)
    inner=np.zeros_like(dist,dtype=bool)
    edge=np.zeros_like(dist)
    face=[9.2,8.5,7.8,6.7,5.4,4.8,4.8,4.6,5.2,4.6,5.2,5.8,5.7,5.3,4.8,
          5.5,5.4,6.5,7.8,8,7.6,6,4,3.8,3.7,5,6.7,7.3,7.8,6.2,6.7,6.3,
          6.5,7.4,6,5.4,6.5,6.6,6.7,6.6,7.3,7.8,8.1,8.8,9.4,9.1,9.3]
    assert len(face)==len(WALL)
    for i,p in enumerate(WALL):
        next=(i+1)%len(WALL)
        q=WALL[next]
        d,t=line(p,q,x,z)
        edge=np.where(d<dist,face[i]+t*(face[next]-face[i]),edge)
        dist=np.minimum(dist,d)
        if p[1]!=q[1]:
            inner^=((p[1]>z)!=(q[1]>z))&(x<p[0]+(z-p[1])*(q[0]-p[0])/(q[1]-p[1]))
    return np.where(inner,dist,-dist),edge

def route_range(x,z):
    wear=np.full((NX,NZ),100.)
    for points,width in PATHS:
        for a,b in zip(points,points[1:]):
            d,t=line(a,b,x,z)
            wear=np.minimum(wear,d-width)
    return wear

def fair_grade(a,limit,reach=68):
    # Bidirectional slope envelopes preserve the middle of a valley and
    # the crest equally. Propagate along both cardinal and diagonal axes.
    lo=a.copy();hi=a.copy()
    for i in range(reach):
        for layer,op,delta in ((lo,np.minimum,limit),(hi,np.maximum,-limit)):
            u=layer[1:-1,1:-1]
            for p,q,cost in ((layer[2:,1:-1],layer[:-2,1:-1],delta),
                             (layer[1:-1,2:],layer[1:-1,:-2],delta),
                             (layer[2:,2:],layer[:-2,:-2],1.41421*delta),
                             (layer[:-2,2:],layer[2:,:-2],1.41421*delta)):
                op(u,op(p,q)+cost,out=u)
    return gaussian_filter((lo+hi)*.5,1.9)

def grade(root):
    x=np.arange(X0,X1+1,dtype='f')[:,None]
    z=np.arange(Z0,Z1+1,dtype='f')[None,:]
    raw=np.load(root/'ridge.npz')['near'].astype('f')*.1
    dem=map_coordinates(raw,np.broadcast_arrays(x/2+240,z/2+240),order=3)
    wall,drop=wall_range(x,z)
    wear=route_range(x,z)
    # Terrain data averages over treetops and terrace edges. Recover the
    # two clear crests and reduce crossfall just on the playable summit.
    t=gaussian_filter(dem,7)
    top=408+(t-405)*.68+3.3
    top+=6.8*np.exp(-((x-37)**2+(z+121)**2)/2500)
    top+=3.45*np.exp(-((x+43)**2+(z-186)**2)/1800)
    top-=2.6*np.exp(-((x-51)**2+(z-52)**2)/2700)
    # Make small, staggered horizontal benches for reinforcement pads
    # and the low walls. Avoid hard edges that can trap track shoes.
    def terrace(cx,cz,d,span,ramp,amount):
        delta=(float(surface(top,cx,cz))-top)*(1-fade(span,span+ramp,d))
        top[:]+=amount*delta
    for k,name,u,v,zone,radius,links in POSTS:
        home=' HQ' in k
        terrace(u,v,distance(x,z,(u,v)),12 if home else 4.5,18 if home else 12,.88 if home else .68)
    terrace(*BEACON[:2],distance(x,z,BEACON),8,8,.94)
    terrace(*BASIN[:2],oriented(x,z,BASIN),2.5,11,.97)
    for p in PADS:
        terrace(*p[:2],oriented(x,z,p),.8,6,.75)
    top=gaussian_filter(top,3.1)
    # The bank behind the masonry follows a gentle grade along the wall.
    # No cliff triangle steps up into the flat part of the crest lane.
    plateau=top.copy()
    sx,sz=np.gradient(gaussian_filter(wall,2.3))
    dd=np.minimum(6,np.maximum(0,4-wall))
    inside=map_coordinates(top,np.broadcast_arrays(x-X0+dd*sx,z-Z0+dd*sz),
                           order=1,mode='nearest')
    plateau+=(inside-plateau)*.85*(1-fade(1,7,wall))
    plateau=fair_grade(plateau,.231)
    weather=(.18*np.sin(.27*x+.17*z)+.17*np.sin(.25*z-.16*x)+
             .085*np.cos(.5*x-.22*z)+.064*np.sin(.37*x+.44*z))
    weather*=fade(-.78,4,wear)*fade(0,5,np.abs(wall))
    road=.064*(1-fade(-.9,.65,wear))
    level=plateau+weather-road
    # Level the apron BEFORE placing the wall and cutting the bank. Its
    # eastern edge overlaps the back of the curtain by the cistern.
    inner=oriented(x,z,BASIN)
    pond=float(surface(level,*BASIN[:2]))+.16
    level+=(pond-level)*(1-fade(.53,12.8,inner))
    # Honour the level coping rim. Clamp the adjoining walks to the
    # gradient of their nearest point on the stone apron.
    level=fair_grade(level,.32)
    limit=np.maximum(0,inner-.63)*.304
    level+=(np.clip(level,pond-limit,pond+limit)-level)*(1-fade(5,17,inner))
    # Spread the return to the surveyed slope beyond the buttresses;
    # a tight band here creates a second cliff under the toe of the wall.
    outside=fade(-58,-3.6,wall)
    field=dem+(level-dem)*outside
    # Transition down on the EXTERIOR only. Keep the three gate cuts
    # graded through the masonry so no invisible barrier spans a gate.
    # The 1 m grid was covering the stone courses from outside. The
    # steep part must fall INSIDE the 1.88 m bank below its walk, with
    # a little extra overlap to allow for the diagonal of the triangles.
    cut=drop*fade(-46,-2.75,wall)*(1-fade(-.075,.866,wall))
    h=field-cut
    for key,u,v,breadth in GATES:
        # A walkable, continuous descent through each opening. A radial
        # falloff here used to leave a steep step just outside the gate.
        out=APRON[key]
        forward=(x-u)*out[0]+(z-v)*out[1]
        side=np.abs((x-u)*out[1]-(z-v)*out[0])
        ramp=1-fade(breadth*.5,breadth*.5+np.clip(1+forward*.78,1,9),side)
        # Start inside so even diagonal triangles stay on the ramp at
        # the entrance to each gate. The broad end eases into the hillside.
        ramp*=fade(-6.21,-3.66,forward)*(1-fade(19,37,forward))
        lip=float(surface(level,u,v))
        runway=level+(.74*lip+.26*level-.2*np.maximum(0,forward)-level)*fade(-.94,4,forward)
        h+=(runway-h)*ramp
    # An apron of rock around the basin descends to actual stone steps.
    # Sink the actual grade below the interlocking stair strips,
    # including the coarse triangles that cross their corners.
    h-=np.clip(.208-inner*1.038,0,2.52)
    # Local benches under the round well mouths, including the two
    # outside the curtain wall on the much steeper flank.
    for u,v in WELLS:
        seat=distance(x,z,(u,v))
        h+=(float(surface(h,u,v))-h)*(1-fade(1.74,5.4,seat))
    assert np.isfinite(h).all()
    return dict(h=h.astype('f'),level=level.astype('f'),wall=wall.astype('f'),
                drop=drop.astype('f'),wear=wear.astype('f'),pond=round(pond,4))

def route_samples(path,step=.48):
    for a,b in zip(path,path[1:]):
        dx,dz=b[0]-a[0],b[1]-a[1]
        count=int(hypot(dx,dz)/step)+1
        for i in range(count):
            yield a[0]+dx*i/count,a[1]+dz*i/count
    yield path[-1]

def inspect(data):
    h=data['h']
    print('POSTS',[(p[0],round(float(surface(h,*p[2:4])),1)) for p in POSTS])
    for i,path in enumerate([CREST,LOW,CENTRE,ESCORT]+[p for p,w in PATHS[3:8]]):
        x,z=np.array(list(route_samples(path))).T
        y=surface(h,x,z)
        grade=np.abs(np.diff(y))/np.hypot(np.diff(x),np.diff(z))
        j=grade.argmax()
        print('ROUTE %d %.1fm peak grade %.3f at %.1f, %.1f  95%% %.3f, wall %.1f, ruin %.1f'%(i,
              np.sum(np.hypot(np.hypot(np.diff(x),np.diff(z)),np.diff(y))),grade[j],x[j],z[j],np.quantile(grade,.95),
              np.min(surface(data['wall'],x,z)),min(np.min(oriented(x,z,p)) for p in PADS)))
    x,z=np.array(list(route_samples(WALL+[WALL[0]],.85))).T
    a=surface(data['level'],x,z)
    print('WALL length %.2f heights %.1f .. %.1f'%(np.sum(np.hypot(np.hypot(np.diff(x),np.diff(z)),np.diff(a))),min(a),max(a)))
    print('BASIN rim %.2f, relief %.2f .. %.2f'%(data['pond'],h.min(),h.max()))

if __name__=='__main__':
    root=Path(sys.argv[1]).resolve()
    data=grade(root)
    inspect(data)
    np.savez_compressed(root/'grade.npz',**data)
