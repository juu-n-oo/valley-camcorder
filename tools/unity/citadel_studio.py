"""Shared Blender/VCM1 helpers for the Gyejoksanseong landscape.
Run in background Blender. See docs/GYEJOKSANSEONG_209.md.
"""
from pathlib import Path
from math import sin, cos, pi, floor, atan2, hypot, radians, degrees, sqrt
import json, math, gzip, struct, os, sys, gc
from random import Random
from collections import defaultdict, Counter
from contextlib import contextmanager
import bpy
import numpy as np
from block_geometry import Part,shade,pigment,xyz,tr
import citadel_plan as P

class Sculpt(Part):
    def face(self,pts,color,uv=None):
        if uv is None and len(pts)>4:
            # Stone courses include splayed octagonal caps.
            uv=[(.5+.5*sin(i*2*pi/len(pts)),.5+.5*cos(i*2*pi/len(pts))) for i in range(len(pts))]
        super().face(pts,color,uv)

class IndexedPart(Part):
    smooth_normals=None
    def soften(self,vectors):
        vectors=np.asarray(vectors,dtype=np.float32)
        self.smooth_normals=vectors/np.linalg.norm(vectors,axis=1,keepdims=True)

    def mesh(self):
        # Blender's UVs live on face corners. VCM1 stores one UV per
        # vertex, so expand only for the DCC-side mesh, keeping the
        # smooth shared normals and compact channel in the game file.
        per_vertex=self.uv
        try:
            self.uv=[per_vertex[i] for face in self.f for i in face]
            data=super().mesh()
            if self.smooth_normals is not None:
                data.polygons.foreach_set("use_smooth",np.ones(len(data.polygons),dtype=bool))
                data.normals_split_custom_set_from_vertices(self.smooth_normals.tolist())
            return data
        finally:
            self.uv=per_vertex

# VCM1 uses Unity's Y-up coordinate convention with the Z component
# reflected at the file boundary. All authored coordinates below are
# local metres east, above datum, north.
class Studio:
    def __init__(self,root,out):
        self.root,self.out=root,out
        self.out.mkdir(exist_ok=True,parents=True)
        with np.load(root/'grade.npz') as data:
            for k in data.files:setattr(self,k,data[k])
        self.pond=float(self.pond)-P.DATUM
        self.h-=P.DATUM;self.level-=P.DATUM
        self.x0,self.z0=-136,-212
        assert self.h.shape==(289,517)
        self.dx,self.dz=np.gradient(self.h)
        self.steep=np.hypot(self.dx,self.dz)
        self.chunks=[]; self.cells={}
        self.plants=[];self.sites=[]
        self.lines=[];self.blocks=[]
        self.counts=Counter()
        self.lots=defaultdict(list)

    def get(self,grid,x,z):
        x=max(0,min(288.,x-self.x0))
        z=max(0,min(516.,z-self.z0))
        i,j=min(287,int(x)),min(515,int(z))
        x-=i; z-=j
        return float(grid[i,j]*(1-max(x,z))+grid[i+1,j]*max(0,x-z)
                +grid[i,j+1]*max(0,z-x)+grid[i+1,j+1]*min(x,z))

    def normal(self,x,z):
        # Coordinates in Blender are (east, -north, altitude).
        i,j=int(x-self.x0),int(z-self.z0)
        return -self.dx[i,j],self.dz[i,j],1

    def y(self,x,z):
        return self.get(self.h,x,z)

    def top(self,x,z):
        return self.get(self.level,x,z)

    def cell(self,kind,x,z,bank='',span=60,limit=0,tag=''):
        key=(kind,bank,span,limit,floor(x/span),floor(z/span),tag)
        if key not in self.cells:self.cells[key]=Sculpt('Fortress '+str(key))
        p=self.cells[key];p.frame()
        return p

    def clear(self,x,z,r,walk=True):
        if walk and self.get(self.wear,x,z)<r+.29:return False
        if self.get(self.wall,x,z)<r+2.4:return False
        return self.gap(x,z,r)

    def gap(self,x,z,r):
        for i in range(floor((x-r)/8),floor((x+r)/8)+1):
            for j in range(floor((z-r)/8),floor((z+r)/8)+1):
                for u,v,s in self.lots[(i,j)]:
                    if (u-x)**2+(v-z)**2<(s+r)**2:return False
        return True

    def reserve(self,x,z,r):
        for i in range(floor((x-r)/8),floor((x+r)/8)+1):
            for j in range(floor((z-r)/8),floor((z+r)/8)+1):
                self.lots[(i,j)].append((x,z,r))

    def protect(self):
        for k,name,x,z,zone,r,links in P.POSTS:
            self.reserve(x,z,12 if k.endswith(' HQ') else 6.1 if k in ('A','F') else 3.54)
        for x,z,w,d,yaw in [row[:5] for row in P.PADS]+[P.BASIN]:
            m=max(2,int(max(w,d)/2))
            for i in range(m+1):
                axis=(i/m-.5)
                u,_,v=tr((axis*w if w>d else 0,0,axis*d if d>=w else 0),(x,0,z),yaw)
                self.reserve(u,v,min(w,d)*.55+1.39)
        for x,z in P.WELLS:self.reserve(x,z,2.5)
        self.reserve(*P.BEACON[:2],P.BEACON[2]+1.12)
        for label,x,z,w in P.GATES:self.reserve(x,z,w*.87+2)

    @contextmanager
    def bundle(self,name):
        # Flush completed groups incrementally. The high-detail stone
        # layer never has to be retained alongside all the range data.
        path=self.out/(name+'.valleymesh')
        import shutil,tempfile
        n=len(self.chunks)
        with tempfile.SpooledTemporaryFile(max_size=14*1024**2,dir=self.root) as stage:
            self.pipe=stage
            yield
            self.flush()
            self.pipe=None
            stage.seek(0)
            with path.open('wb') as raw,gzip.GzipFile(fileobj=raw,mode='wb',mtime=0,filename='',compresslevel=5) as g:
                g.write(struct.pack('<4si',b'VCM1',len(self.chunks)-n))
                shutil.copyfileobj(stage,g,1024*1024)
        print(name,len(self.chunks)-n,'meshes',round(path.stat().st_size/1048576,2),'MiB',flush=True)

    def emit(self,p,kind,bank='',limit=0,tag=''):
        assert p.f and len(p.p)==len(p.c)==len(p.uv)
        idx=len(self.chunks)
        n=p.write(self.pipe,idx)
        self.counts[kind]+=n
        self.chunks.append(dict(id=idx,kind=kind,bank=bank,limit=limit,tag=tag))
        # Only discard the temporary Blender mesh we just exported.
        obj=bpy.context.collection.objects[-1];mesh=obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)

    def flush(self):
        for key in sorted(self.cells):
            p=self.cells.pop(key)
            if p.f:self.emit(p,key[0],key[1],key[3],key[6])
        gc.collect()

    def finish(self):
        P.save(P.posts(),self.out/'Posts.json')
        P.save(dict(offset=P.OFFSET,bounds=P.BOUNDS,chunks=self.chunks,
                    labels=[dict(key=p[0],title=p[1],at=xyz(p[2],self.y(p[2],p[3]),p[3])) for p in P.POSTS],
                    wall=[dict(x=p[0],y=p[1]) for p in P.WALL],
                    lines=self.lines,blocks=self.blocks),self.out/'Layout.json')
        # Copy only the nine species descriptors at bake time. The summit
        # never needs to read thousands of apartment planting records.
        trees=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Block/Grove.json'
        models=json.loads(trees.read_text(encoding='utf8'))['models']
        assert len(models)==9 and all(0<=p['model']<len(models) for p in self.plants)
        from citadel_woods import keep_lookouts
        keep_lookouts(self.plants,models,self.y)
        P.save(dict(models=models,plants=self.plants),self.out/'Grove.json')
        P.save(self.sites,self.root/'keepout.json')
        print('COUNT',dict(self.counts),sum(self.counts.values()),'faces',len(self.chunks),'meshes',flush=True)

def landscape(s):
    # Shared indexed vertices on a fixed south-west/north-east split.
    # Write the sampled height into the same mesh used for collision.
    nx,nz=s.h.shape
    for a in range(0,nx-1,72):
        for b in range(0,nz-1,86):
            u,v=min(nx-1,a+72),min(nz-1,b+86)
            p=IndexedPart('Contour %03d %03d'%(a,b))
            for i in range(a,u+1):
                x=i+s.x0
                for j in range(b,v+1):
                    z=j+s.z0
                    y=float(s.h[i,j])
                    slope=float(s.steep[i,j])
                    wall=float(s.wall[i,j])
                    path=float(s.wear[i,j])
                    rock=min(1,max(0,(slope-.36)*2.3))
                    warp=.5+.16*sin(.26*x+z*.16)+.17*cos(.32*z-.067*x)+.11*sin(x*.53+z*.11)
                    shade_tree=min(1,max(0,(-wall-3)/16))
                    color=[113+30*warp,135+24*warp,62+19*warp]
                    for k in range(3):
                        base=color[k]*(1-rock)+(126,116,98)[k]*rock
                        color[k]=base+((64,89,51)[k]-base)*shade_tree
                    p.p.append((x,-z,y))
                    p.c.append(shade(color,.954+.093*warp))
                    p.uv.append((max(-6,min(path,7)),-shade_tree if shade_tree>0 else float(rock)))
                    if i>a and j>b:
                        n=len(p.p)-1;prev=n-(v-b+1)
                        p.f.extend(((prev-1,prev,n),(prev-1,n,n-1)))
            p.soften([s.normal(x,-z) for x,z,_ in p.p])
            s.emit(p,'soil','terrain')
    print('GROUND',nx,nz,s.h.min(),s.h.max(),flush=True)
