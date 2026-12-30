"""Bake static diffuse sky access into the existing ground response field.

Model the horizon of each yard point as a union of angular intervals cast
by permanent roofs. For a horizontal surface the fraction of irradiance
blocked between the horizon and elevation b is sin(b)**2. Where building
silhouettes overlap only the highest angle in each direction counts.
This is independent of the sun. Do not include destructible props, foliage,
movable vehicles or people. No additional in-game lights or texture reads.
"""
import math
import numpy as np
from block_plan import grade_at

def envelopes(plan):
    for v in plan["towers"]:
        x,y,z=v["at"]
        w,d=v["width"],v["depth"]
        if v["yaw"]%180:w,d=d,w
        yield x,z,w,d,y+v["rise"]*v["top"]+.56
    for v in plan["volumes"]:
        k=v["kind"]
        if v.get("group") or k not in ("Streetfront","Shop","Annex","Shield"):continue
        w,h,d=v["size"]
        # Shops use the canopy / roof slab, not the 92 door and frame parts.
        if k=="Shop" and (min(w,d)<9.9 or h>.3):continue
        if k=="Annex" and min(w,d)<1:continue
        x,y,z=v["at"]
        if v["yaw"]%90:raise ValueError("non-cardinal skyline at "+repr((x,z)))
        if v["yaw"]%180:w,d=d,w
        yield x,z,w,d,y+h*.5

def bilinear(line,n,axis):
    a=np.moveaxis(line,axis,0)
    pos=np.clip((np.arange(n,dtype='f')+.5)*(len(a)/n)-.5,0.,len(a)-1.)
    i=pos.astype(np.int32)
    f=(pos-i).astype('f')[:,None]
    return np.moveaxis(a[i]*(1.-f)+a[np.minimum(i+1,len(a)-1)]*f,0,axis)

def obstruction(plan,west,south,span,total,res=512,rays=64):
    step=span/res
    def extent(l,r,ref):
        return slice(max(0,math.floor((l-ref)/step)),max(0,math.ceil((r-ref)/step)))
    axis=(np.arange(res,dtype='f')+.5)*step
    xs=axis+west
    zs=axis+south
    floor=np.fromiter((grade_at(float(x),float(z)) for z in zs for x in xs),
                      'f',count=res*res).reshape((res,res))
    bins=np.zeros((rays,res,res),dtype='f')
    # Centred rays avoid the parallel case. Test each slab using the true
    # width rather than rounding slim sound barriers to a full grid cell.
    fractions=[(1/math.sin(t),1/math.cos(t)) for t in
               ((j+.5)*math.tau/rays for j in range(rays))]
    count=0
    for x,z,w,d,y in envelopes(plan):
        count+=1
        radius=max(12,min(158,(y-grade_at(x,z)+1.9)*3.24))
        sx=extent(x-w*.5-radius,x+w*.5+radius,west)
        sz=extent(z-d*.5-radius,z+d*.5+radius,south)
        ht=np.maximum(.0,y-floor[sz,sx])
        if ht.size==0:continue
        top=ht*ht
        u=x-xs[None,sx]
        v=z-zs[sz,None]
        patch=bins[:,sz,sx]
        for i,(ix,iz) in enumerate(fractions):
            dx=w*abs(ix)*.5
            dz=d*abs(iz)*.5
            a=u*ix
            b=v*iz
            dist=np.maximum(.0,np.maximum(a-dx,b-dz))
            inside=np.minimum(a+dx,b+dz)>dist
            # Fade out the tail before the finite query radius.
            weight=np.clip((radius-dist)*(4./radius),0.,1.)
            solid=weight*top/(top+dist*dist+.016)
            np.maximum(patch[i],np.where(inside,solid,0.),out=patch[i])
    low=bins.mean(axis=0)
    del bins
    # One compact tent smooths discrete sector transitions at roof edges.
    for axis in (0,1):
        pad=np.pad(low,((1,1),(1,1)),mode="edge")
        a,b=pad[:-2,1:-1],pad[2:,1:-1]
        if axis:a,b=pad[1:-1,:-2],pad[1:-1,2:]
        low=.54*low+.23*(a+b)
    print("HORIZON",count,"envelopes",rays,"rays",res,"samples per axis",
          "open/mean/enclosed",float(low.min()),float(low.mean()),float(low.max()))
    return bilinear(bilinear(low,total,1),total,0)
