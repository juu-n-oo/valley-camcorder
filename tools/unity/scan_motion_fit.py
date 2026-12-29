"""Bake animated finger/palm trajectories from the *unmodified* --link-sweep
and --empty-swap game captures. Geometry is saved with scan_motion_mesh.py.
Use Python with NumPy, SciPy and bpy, writing the temporary cache outside Unity.
"""
from pathlib import Path
import argparse,os,re,struct
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import numpy as np
from scipy import ndimage as nd
from scipy.optimize import minimize
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

def numbers(raw):
    return np.asarray([float(l) for l in re.findall(r'-?[\d.]+',raw)])
def palm_surfaces(path,slot):
    """Get the real palm support surface in the neutral MCP frame. Only
    downsample the optimizer. In-engine skin verification stays independent."""
    palms=[]
    for h in range(2):
        src=path.parent/f'Skin-{slot:02}-08-{h}.bin'
        if not src.exists():return None
        xyz=[]
        with src.open('rb') as f:
            def num():return struct.unpack('<i',f.read(4))[0]
            def label():
                n=k=0
                while True:
                    b=f.read(1)[0];n|=(b&127)<<k
                    if b<128:break
                    k+=7
                return f.read(n).decode('utf8')
            for _ in range(num()):
                names=[label() for _ in range(num())]
                for x,y,z,b in struct.iter_unpack('<fffh',f.read(num()*14)):
                    if names[b]=='Wrist':xyz.append((x,y,z))
        if not xyz:return None
        pts=np.unique(xyz,axis=0)
        dist=np.inf
        i=pts[:,1].argmin()
        indices=[]
        for j in range(96):
            indices.append(i)
            dist=np.minimum(dist,np.sum((pts-pts[i])**2,1))
            i=dist.argmax()
            if dist[i]<12.25:break
        palms.append(pts[indices])
    return palms

def mounted_palms(path,slot,joints):
    palms=palm_surfaces(path,slot)
    if palms is None:return [None,None]
    # These are the resting positions, not the offsets along the trigger
    # or the magazine. Keep the thumb's independently rotating CMC out.
    log=(path.parent/'player.log').read_text('utf-8',errors='replace')
    neutral=np.full((2,4,3),np.nan)
    expr=rf'^JOINTS Grip-00-{slot:02} hand=(\d) digit=([0-3]) (.*)$'
    for h,d,raw in re.findall(expr,log,re.M):
        neutral[int(h),int(d)]=numbers(raw)[:3]
    if not np.isfinite(neutral).all():raise ValueError('Missing palm frame '+str(slot))
    out=[]
    for h in range(2):
        origin=neutral[h].mean(0)
        to=joints[:,h,:4,0]
        pivot=to.mean(1,keepdims=True)
        u,_,vh=np.linalg.svd((neutral[h]-origin).T@(to-pivot))
        u[:,:,2]*=np.linalg.det(u@vh)[:,None]
        out.append((palms[h]-origin)@(u@vh)+pivot)
    return out

def path_trace(path):
    lines=path.read_text('ascii')
    track=np.asarray([numbers(row) for row in re.findall('^TRACK (.*)$',lines,re.M)])
    if track.size==0: raise ValueError(str(path))
    slot=int(track[0,0])
    idx={int(s):i for i,s in enumerate(track[:,1])}
    joints=np.full((len(track),2,5,4,3),np.nan)
    palm=np.full((len(track),2,3),np.nan)
    anchor={}
    parts={}
    for s,h,d,raw in re.findall(r'^LOADLINK Grip-(\d+)-\d+ hand=(\d) digit=(\d) (.*)$',lines,re.M):
        joints[idx[int(s)],int(h),int(d)]=numbers(raw).reshape(4,3)
    for s,h,raw in re.findall(r'^PALM (\d+) (\d) (.*)$',lines,re.M):
        palm[idx[int(s)],int(h)]=numbers(raw)
    for dest,pat in [(anchor,r'^ANCHOR (\d+) (\S+) (.*)$'),(parts,r'^PARTPOSE slot=\d+ phase=(\d+) mesh=(\S+) (.*)$')]:
        for s,n,raw in re.findall(pat,lines,re.M):
            dest.setdefault(n,np.full((len(track),4,4),np.nan))[idx[int(s)]]=numbers(raw).reshape(4,4).T
    if not np.isfinite(joints).all() or not np.isfinite(palm).all():raise ValueError('Incomplete hand capture '+str(slot))
    return slot,track,joints,palm,parts,anchor

def sweep(vertices,faces,res,pad=17):
    # A solid field and a narrow two-sided skin for open details. Do the
    # parity test per component so nested pieces don't punch holes in a grip.
    tree=BVHTree.FromPolygons(vertices.tolist(),faces.tolist(),all_triangles=True)
    lo=np.floor(vertices.min(0)-pad)
    hi=np.ceil(vertices.max(0)+pad)
    x,y,z=[np.arange(a,b,res) for a,b in zip(lo,hi)]
    out=np.zeros((len(x),len(y),len(z)),bool)
    for j,py in enumerate(y):
        for k,pz in enumerate(z):
            cur=Vector((lo[0],py,pz))
            start=-1
            for attempt in range(96):
                hit,_,_,_=tree.ray_cast(cur,(1.,0.,0.),float(hi[0]-cur.x))
                if hit is None:break
                cell=round((hit.x-lo[0])/res)
                out[cell,j,k]=True
                if start>=0:
                    out[start:cell,j,k]=True
                    start=-1
                else:start=cell
                cur.x=hit.x+.0008
    return lo,out

class Solid:
    def __init__(self,mesh,names,moves,points,res=1.7):
        self.res=res
        self.enabled=np.isfinite(moves[:,0,0])
        self.R=moves[:,:3,:3].copy()
        self.T=moves[:,:3,3].copy()
        self.R[~self.enabled]=np.eye(3)
        self.T[~self.enabled]=0.
        self.inv=np.linalg.inv(self.R)
        local=np.einsum('nij,nkj->nki',self.inv,points-self.T[:,None,:])[self.enabled]
        # Limit the grid to the reachable part of the object.
        low,high=local.min((0,1))-48.,local.max((0,1))+48.
        verts=[];faces=[];size=0
        for n in names:
            v=mesh[n+'_v']; f=mesh[n+'_f']
            sub=v[f]
            f=f[np.all((sub.min(1)<high)&(sub.max(1)>low),-1)]
            if not len(f):continue
            valid,rev=np.unique(f.ravel(),return_inverse=True)
            verts.append(v[valid]);faces.append(rev.reshape(-1,3)+size)
            size+=len(valid)
        self.ok=bool(size)
        if not self.ok:return
        self.lo,b=sweep(np.vstack(verts),np.vstack(faces),res)
        b=nd.binary_closing(b)
        field=(nd.distance_transform_edt(~b)-nd.distance_transform_edt(b))
        field=nd.gaussian_filter((field-np.sign(field)*.48)*res,.59).astype('f')
        self.max=np.array(field.shape)-1.001
        self.grid=[field,*np.gradient(field,res)]

    def query(self,points,out,grad):
        p=(np.einsum('nij,nkj->nki',self.inv,points-self.T[:,None,:])-self.lo)/self.res
        a,b=np.where(np.all((p>=0)&(p<self.max),axis=2)&self.enabled[:,None])
        if not len(a):return
        t=p[a,b].T
        d=nd.map_coordinates(self.grid[0],t,order=1,prefilter=False)
        m=d<out[a,b]
        if not np.any(m):return
        i,j=a[m],b[m]
        t=t[:,m]
        out[i,j]=d[m]
        g=np.stack([nd.map_coordinates(grid,t,order=1,prefilter=False) for grid in self.grid[1:]],1)
        grad[i,j]=np.einsum('nji,nj->ni',self.inv[i],g)

def make_fields(mesh,parts,joints):
    keys={}
    for key,M in parts.items():
        if key+'_v' not in mesh:continue
        tag=np.nan_to_num(np.round(M,4),nan=-9340.).tobytes()
        keys.setdefault(tag,[]).append(key)
    fields=[]
    points=joints.reshape(len(joints),-1,3)
    for names in keys.values():
        item=Solid(mesh,names,parts[names[0]],points)
        if item.ok:fields.append(item)
    return fields

B=np.stack([np.interp(np.linspace(0,3,16),np.arange(4),row) for row in np.eye(4)],1)
check=B[[0,2,5,7,10,12,15]]
# Candidate correspondences are bone centres, so they remain a skin thickness off the shell.
# Allow for the full surface of the soft pad along each of the three
# links. The thumb is wider and the tip socket lies within the pad.
arc=np.linspace(0,3,len(B))
main=np.interp(arc,[0,.25,1,2,2.58,3],[11.,9.75,8.4,7.5,6.35,4.05])
small=np.interp(arc,[0,.25,1,2,2.58,3],[9.2,8.3,7.2,6.05,5.15,3.6])
thumb=np.interp(arc,[0,.8,1,2,2.58,3],[13.8,12.4,11.6,10.1,9.9,8.75])
radius=np.stack([main,main,main,small,thumb])
adjX,adjY=np.triu_indices(len(check)*5,k=1)
keep=adjX//len(check)!=adjY//len(check)
adjX,adjY=adjX[keep],adjY[keep]
gap=np.array([13.,13.,13.,12.5,12.4,12.,11.9]*5)
gaps=(gap[adjX]+gap[adjY])*.5

def unit_length(x):
    return np.sqrt(np.sum(x*x,axis=-1,keepdims=True)+1.e-8)

def optimize(fields,joints,palm,samples,hand,weight,slot,cloud):
    wrists=None if cloud is None else cloud[samples]
    base=joints[samples,hand].copy()
    other=(check@joints[samples,1-hand]).reshape(len(base),-1,3)
    initial=np.diff(base,axis=2)
    lengths=unit_length(initial)
    mask=weight>.0001
    # Combine the moving slide/lever/feed with the fixed receiver. This is
    # only evaluated in the tool, never on a player's CPU during the action.
    filtered=[]
    for item in fields:
        f=Solid.__new__(Solid)
        f.__dict__.update(vars(item))
        for k in ('inv','T','enabled'):
            setattr(f,k,getattr(f,k)[samples])
        if np.any(f.enabled):filtered.append(f)

    def sample(p):
        points=(B@p).reshape(len(base),-1,3)
        out=np.full(points.shape[:2],24.)
        grad=np.zeros_like(points)
        for f in filtered:f.query(points,out,grad)
        return out.reshape(len(base),5,-1),grad.reshape(len(base),5,-1,3)

    def wrist_samples(offset):
        if wrists is None:return np.full((len(base),1),24.),np.zeros_like(offset)
        points=wrists+offset[:,None]
        out=np.full(points.shape[:2],24.)
        g=np.zeros_like(points)
        for f in filtered:f.query(points,out,g)
        miss=np.minimum(out-.65,0.)
        return out,np.einsum('ij,ijk->ik',miss,g)
    def build(x):
        x=x.reshape(len(base),48)
        offset=x[:,:3]
        d=x[:,3:].reshape(-1,5,3,3)
        magnitude=unit_length(d)
        axis=d/magnitude
        p=np.empty_like(base)
        p[:,:,0]=base[:,:,0]+offset[:,None,:]
        p[:,:,1:]=p[:,:,:1]+np.cumsum(axis*lengths,axis=2)
        return p,offset,axis,magnitude
    origin_dist=sample(base)[0]
    tips=origin_dist[:,:,-1]-radius[None,:,-1]
    # Service hand in free space must not be pulled back to a random
    # surface. Bias fingers toward contact when a pad already has support.
    contact=(tips<5.)&(weight[:,None]>.65)
    total=len(base)
    density=np.array([.003,.018,.020,.020])[None,None,:,None]
    # The low-order motion of the knuckles comes from the original body.
    # Regularise changes in correction and bend across the whole gesture.
    local0=initial/lengths
    def loss(x):
        p,offset,axis,d=build(x)
        delta=p-base
        rootweight=.085+1.9*(1-weight[:,None])**2
        cost=np.sum(delta*delta*density)+np.sum(rootweight*offset**2)
        grad=2*delta*density
        gt=np.zeros_like(axis)
        du=axis-local0
        cost+=np.sum(du**2)*3.1
        gt+=6.2*du
        curve=axis[:,:,1:]-axis[:,:,:-1]
        curl=unit_length(curve)
        v=np.maximum(0,curl-1.34)
        cost+=np.sum(v*v)*130.
        bend=260.*v*curve/curl
        gt[:,:,:-1]-=bend;gt[:,:,1:]+=bend
        distance,g=sample(p)
        miss=np.minimum(distance-radius,0.)
        gap=np.maximum(0.,distance[:,:,-1]-radius[:,-1])*.53
        miss[:,:,-1]+=contact*gap
        scale=weight[:,None,None]*3.
        cost+=np.sum(scale*miss**2)
        dm=2*scale*miss
        dm[:,:,-1]*=np.where(gap>0,.53,1)
        grad+=B.T@(dm[...,None]*g)
        pts=(check@p).reshape(total,-1,3)
        acc=np.zeros_like(pts)
        for a,b,spacing,penalty in [(adjX,adjY,gaps,3.),(None,None,14.6,2.2)]:
            if a is None:
                vec=pts[:,:,None]-other[:,None,:]
                i,a,b=np.where(np.sum(vec*vec,-1)<spacing*spacing)
                if not len(i):continue
                diff=vec[i,a,b]
            else:
                diff=pts[:,a]-pts[:,b]
                i=np.arange(total)[:,None]
            size=unit_length(diff)[...,0]
            gap=np.minimum(0,size-spacing)
            cost+=penalty*np.sum(gap**2)
            force=(2*penalty*gap/size)[...,None]*diff
            np.add.at(acc,(i,a),force)
            if diff.ndim==3:np.add.at(acc,(i,b),-force)
        grad+=check.T@acc.reshape(total,5,-1,3)
        # Penalise correction velocity, and acceleration of the actual
        # fingers relative to the palm to filter discontinuous IK flips.
        v=np.diff(delta,axis=0)
        cost+=np.sum(v*v)*.043
        grad[:-1]-=.086*v;grad[1:]+=.086*v
        local=p-p[:,:,:1]
        change=np.diff(local,2,axis=0)
        cost+=np.sum(change**2)*.19
        motion=np.zeros_like(grad)
        motion[:-2]+=.38*change;motion[1:-1]-=.76*change;motion[2:]+=.38*change
        motion[:,:,0]-=motion.sum(axis=2)
        grad+=motion
        dw,gw=wrist_samples(offset)
        scalar=weight[:,None]*1.3
        cost+=np.sum(scalar*np.minimum(dw-.65,0.)**2)
        roots=grad.sum(axis=(1,2))+2*rootweight*offset+2*scalar*gw
        gt+=np.cumsum(grad[:,:,::-1],axis=2)[:,:,2::-1]*lengths
        gt=(gt-axis*(gt*axis).sum(-1,keepdims=True))/d
        cost+=np.sum((d-lengths)**2)*.025
        gt+=.05*(d-lengths)*axis
        g=np.concatenate((roots,gt.reshape(total,45)),1)
        g[~mask]=0.
        return cost,g.ravel()

    # A closed magazine or a guard can separate two nearby local minima.
    # Select the path of least obstruction over the entire gesture before
    # fitting individual joints. Endpoints with weight zero stay at rest.
    def start():
        P=base[:,:,1:].reshape(total,-1,3)
        rad=np.tile(radius[:,[5,10,15]].flatten(),1)
        if wrists is not None:
            P=np.concatenate([P,wrists[:,::8]],1)
            rad=np.append(rad,np.full(wrists[:,::8].shape[1],.5))
        directions=np.vstack([np.eye(3),-np.eye(3)])
        offsets=np.vstack([np.zeros((1,3)),directions*13,directions*27,directions*41])
        first=len(offsets)
        points=(P[:,None]+offsets[None,:,None]).reshape(total,-1,3)
        d=np.full(points.shape[:2],24.)
        g=np.zeros_like(points)
        for f in filtered:f.query(points,d,g)
        d=d.reshape(total,first,-1)-rad
        energy=np.sum(np.minimum(d,0)**2,2)*weight[:,None]
        energy+=.20*np.sum(offsets**2,1)[None,:]
        energy[~mask,1:]=1.e12
        penalty=.61*np.sum((offsets[:,None]-offsets[None,:])**2,2)
        prev=np.zeros((total,first),int)
        for t in range(1,total):
            cost=energy[t-1,:,None]+penalty
            prev[t]=cost.argmin(0)
            energy[t]+=cost.min(0)
        out=np.zeros(total,int)
        out[-1]=energy[-1].argmin()
        for t in range(total-1,0,-1):out[t-1]=prev[t,out[t]]
        return nd.gaussian_filter1d(offsets[out],1.35,axis=0)*weight[:,None]
    seed=np.concatenate([start(),initial.reshape(total,45)],1)
    opt=minimize(loss,seed.ravel(),method='L-BFGS-B',jac=True,options=dict(maxiter=105,ftol=1e-8,maxls=15,maxcor=8))
    p,offset,axis,_=build(opt.x)
    final_dist=sample(p)[0]
    before=origin_dist[mask]-radius
    after=final_dist[mask]-radius
    print('POSE',slot,hand,np.count_nonzero(mask),'inside',np.sum(origin_dist[mask]<0),np.sum(final_dist[mask]<0),
          'wrist',round(float(wrist_samples(offset)[0][mask].min()),2),'gaps',before.min().round(2),after.min().round(2),'maxShift',np.linalg.norm(offset,axis=1).max().round(1),'iter',opt.nit,flush=True)
    joints[samples,hand]=p
    return p,palm[samples,hand]+offset

def run_one(path,meshdir,temp,empty):
    slot,t,j,palm,parts,anchors=path_trace(path)
    clouds=mounted_palms(path,slot,j)
    def get_parts():
        with np.load(meshdir/(str(slot)+'.npz')) as src:
            return make_fields(src,parts,j)
    cache={}
    prefix='empty' if empty else 'base'
    for mode,mask in [(0,(t[:,2]<=0.)&(t[:,7]<=0.)),(2 if empty else 1,t[:,7]>0.)]:
        if empty and mode==0:continue
        i=np.flatnonzero(mask)
        if len(i)<3:continue
        if mode==0:
            i=i[i<=np.argmax(t[:,7]>.0001)] if (t[:,7]>.0001).any() else i
            times=np.roll(t[i,8],1)
            times[:2]=0
            times[-1]=1
        else:times=t[i,7].copy()
        # A repeating feed creates a new pass at t=0. Keep a complete pass.
        drops=np.flatnonzero(np.diff(times)<-.12)
        if len(drops):
            k=np.argmax([len(x) for x in np.split(times,drops+1)])
            i=np.split(i,drops+1)[k];times=np.split(times,drops+1)[k]
        times,unique=np.unique(times,return_index=True)
        i=i[unique]
        if len(i)<3:continue
        for h in range(2):
            activity=1-t[i,4+h]
            act=np.where(activity>.0001)[0]
            if len(act)<2:continue
            a=max(0,act[0]-1);b=min(len(i),act[-1]+2)
            sub=i[a:b]
            weight=np.minimum(1.,4.*activity[a:b])
            if 'fields' not in cache:cache['fields']=get_parts()
            if not cache['fields']:raise ValueError('Missing receiver '+str(slot))
            p,centre=optimize(cache['fields'],j,palm,sub,h,weight,slot,clouds[h])
            # The outer samples are exact rest anchors. Capture only the
            # additive palm shift, the rest pose already has a grip offset.
            record=np.column_stack([times[a:b],weight,centre-palm[sub,h],p.reshape(len(sub),-1)])
            np.save(temp/f'{slot:02}-{mode}-{h}.npy',record)
    print('TRACKS',slot,prefix,len(t),'max reload',t[:,7].max(),flush=True)

def encode(temp,out):
    files=sorted(temp.glob('??-?-?.npy'))
    with out.open('wb') as stream:
        stream.write(struct.pack('<ii',1,len(files)))
        for src in files:
            slot,kind,hand=map(int,src.stem.split('-'))
            row=np.load(src)
            assert row.shape[1]==65 and np.all(np.diff(row[:,0])>0) and np.isfinite(row).all()
            stream.write(struct.pack('<ii',slot*6+kind*2+hand,len(row)))
            stream.write(row.astype('<f').tobytes())
    print('CLIPS',len(files),'bytes',out.stat().st_size)

def main():
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('mesh',type=Path)
    p.add_argument('output',type=Path)
    p.add_argument('--slot',nargs='*',type=int)
    p.add_argument('--empty',action='store_true')
    p.add_argument('--pack',type=Path)
    args=p.parse_args()
    args.output.mkdir(exist_ok=True,parents=True)
    for path in sorted(args.folder.glob('Grip-00-??-path.txt')):
        if args.slot and int(path.stem.split('-')[2]) not in args.slot:continue
        run_one(path,args.mesh,args.output,args.empty)
    if args.pack:encode(args.output,args.pack)

if __name__=='__main__':main()
