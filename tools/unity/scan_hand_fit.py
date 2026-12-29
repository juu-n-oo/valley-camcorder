"""Fit fixed-length phalange chains to the imported scan samples in millimetres.

Run after scan_hand_probe.py grid. Python 3 with NumPy and SciPy.
    python tools/unity/scan_hand_fit.py TEMP/grids TEMP/poses
The optional third argument is the output GripSurfaces.bytes path.
Pass a --skin-samples capture directory as the fourth argument for the skin pass.
"""
import os,sys,re
from pathlib import Path
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import numpy as np
from scipy import ndimage as nd
from scipy.optimize import minimize
import json,struct
folder=Path(sys.argv[1])
dest=Path(sys.argv[2]);dest.mkdir(parents=True,exist_ok=True)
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
skin_dir=sys.argv[4] if len(sys.argv)>4 else ''
if skin_dir:
    import collections
    root=Path(skin_dir)
    log=(root/'player.log').read_text('utf8',errors='replace')
else:log=''
lookup={}
for label,p,s,h,d,raw in re.findall(r'^(LOADLINK|JOINTS) Grip-(\d+)-(\d+) hand=(\d) digit=(\d) (.*)$',log,re.M):
 if label=='JOINTS' and int(p)!=0:continue
 pts=[float(v) for v in re.findall(r'-?[0-9.]+',raw)]
 lookup[8 if label=='JOINTS' else int(p),int(s),int(h),int(d)]=[pts[3*x:3*x+3] for x in range(4)]
def mesh(slot,sample,hand):
    src=root/f'Skin-{slot:02}-{sample:02}-{hand}.bin'
    points=collections.defaultdict(list)
    with src.open('rb') as f:
        def num():return struct.unpack('<i',f.read(4))[0]
        def label():
            k,n=0,0
            while True:
                v=f.read(1)[0];n|=(v&127)<<k
                if v<128:break
                k+=7
            return f.read(n).decode('utf8')
        for _ in range(num()):
            names=[label() for _ in range(num())]
            for x,y,z,b in struct.iter_unpack('<fffh',f.read(num()*14)):
                points[names[b]].append([x,y,z])
    return points

class Palm:
    """Linearized skin around a measured rest pose. Palm vertices translate
    together. Digit vertices follow both the joint translation and first-order
    rotation about their dominant joint. Verify blended skin with a recapture."""
    def __init__(self,idx,hand,sample):
        self.ref=None
        if not skin_dir:return
        ref=np.array([lookup[8,idx,hand,d] for d in range(5)])
        xyz=[];joints=[];frames=[]
        for key,pts in mesh(idx,8,hand).items():
            verts=np.array(pts)
            values=sample(verts)[0]
            order=np.argsort(values)
            order=order[values[order]<10.]
            if not len(order):continue
            _,use=np.unique(np.round(verts[order]/2.9),axis=0,return_index=True)
            points=verts[order[use]]
            if key=='Wrist':
                i,d=0,0
                jac=np.zeros((len(points),3,3))
            else:
                finger,bone=key.split('.')
                i=('Index','Middle','Ring','Little','Thumb').index(finger)
                d=(('MCP','PIP','DIP') if i!=4 else ('CMC','MCP','IP')).index(bone)
                v=ref[i,d+1]-ref[i,d]
                x=points-ref[i,d]
                jac=((x@v)[:,None,None]*np.eye(3)-v[None,:,None]*x[:,None,:])/(v@v)
            xyz.append(points)
            joints.extend([i*4+d]*len(points))
            frames.append(jac)
        if not xyz:return
        self.ref=ref
        self.xyz=np.vstack(xyz)
        self.frames=np.concatenate(frames)
        self.joints=np.array(joints)
    def loss(self,p,grad,sample):
        if self.ref is None:return 0.
        change=(p-self.ref).reshape(-1,3)
        i=self.joints
        xyz=self.xyz+change[i]+np.einsum('nij,nj->ni',self.frames,change[i+1]-change[i])
        sdf=sample(xyz)
        miss=np.minimum(sdf[0]-.53,0.)
        cost=1.35*miss@miss
        if cost:
            force=(2.7*miss)[:,None]*sdf[1:].T
            tangent=np.einsum('nji,nj->ni',self.frames,force)
            np.add.at(grad.reshape(-1,3),i,force-tangent)
            np.add.at(grad.reshape(-1,3),i+1,tangent)
        return cost


# Calibrated on the skinned wrist and thumb base in ScanArms display
# coordinates (mm). Move the five MCP origins as a rigid palm; fit all
# three fixed-length links back to the original contact patch.
def refine_support(idx,hand,p):
    drift={(22,1):(.31,.42,2.29),(8,0):(1.26,.54,-.56)}.get((idx,hand))
    origin=p[:,0].copy()
    if not drift:return p,np.zeros(3)
    lengths=np.linalg.norm(np.diff(p,axis=1),axis=2,keepdims=True)
    point=p[:,3].copy()
    p=p+drift
    def unit(d):return d/np.maximum(1e-12,np.linalg.norm(d,axis=1,keepdims=True))
    for _ in range(34):
        p[:,3]=point
        for j in (2,1,0):
            p[:,j]=p[:,j+1]+lengths[:,j]*unit(p[:,j]-p[:,j+1])
        p[:,0]=origin+drift
        for j in range(3):
            p[:,j+1]=p[:,j]+lengths[:,j]*unit(p[:,j+1]-p[:,j])
    return p,np.array(drift)

def fit(idx,hand):
    cache=folder/f'{idx}-{hand}.npz'
    a=np.load(cache)
    v=a['solid'].astype(bool);base=a['pos'];origin=a['lo'];step=float(a['step'])
    v=nd.binary_closing(v,iterations=1)
    distances=nd.distance_transform_edt(~v)-nd.distance_transform_edt(v)
    raw=nd.gaussian_filter((distances-np.sign(distances)*.48)*step,.55).astype('f')
    probe=[raw,*np.gradient(raw,step)]
    def skin_at(coords):
        pts=(coords-origin)/step
        return np.array([nd.map_coordinates(g,pts.T,order=1,mode='constant',
                              cval=(24 if j==0 else 0),prefilter=False) for j,g in enumerate(probe)])
    skin=Palm(idx,hand,skin_at)
    v=nd.median_filter(v,size=2,origin=-1)
    field=nd.distance_transform_edt(~v)-nd.distance_transform_edt(v)
    field=nd.gaussian_filter((field-np.sign(field)*.48)*step,.77).astype('f')
    grads=np.array(np.gradient(field,step))
    # The support index rests outside and below the guard. Fit from
    # beneath it so a local minimum cannot put two fingers on the shoe.
    support=bool(hand and idx in (6,7,8,9,10))
    pre=np.array([0.,-20.,-6.]) if support else np.zeros(3)
    if idx==8 and not hand:pre+=np.array([1.,-2.,-13.])
    if idx==9 and not hand:pre+=np.array([0.,0.,-7.])
    base=base+pre
    lengths=np.linalg.norm(np.diff(base,axis=1),axis=-1,keepdims=True)
    def sample(coords):
        pts=(coords-origin)/step
        return np.array([nd.map_coordinates(g,pts.reshape(-1,3).T,order=1,mode='nearest',prefilter=False) for g in [field,*grads]]).reshape(4,5,-1)
    def norm(x):return np.sqrt(np.sum(x*x,axis=-1,keepdims=True)+1.e-10)
    def pose(x):
        prv=x[:3]
        deltas=x[3:].reshape(5,3,3)
        d=norm(deltas)
        axis=deltas/d
        p=np.empty_like(base)
        p[:,0]=base[:,0]+prv
        p[:,1:]=p[:,0:1]+np.cumsum(axis*lengths,axis=1)
        return p,d,axis
    def loss(x,other=None):
        p,d,axis=pose(x)
        off=p-base
        density=np.array([.015,.020,.022,.020])[None,:,None]
        cost=np.sum(off*off*density)+.145*x[:3]@x[:3]
        grad=2*off*density
        # Avoid a nail-first latch on the isolated face farthest from its joint.
        delta=off[:,-1]
        cost+=np.sum(delta*delta)*.014
        grad[:,-1]+=delta*.028
        # Penalise excessive flex and hyperextension, preserving the authored
        # opposition and bias of the two principal folds of each digit.
        curve=axis[:,1:]-axis[:,:-1]
        curl=norm(curve)
        violation=np.maximum(0,curl-1.25)
        cost+=np.sum(violation**2)*95.
        bend=2*95*violation*curve/curl
        gt=np.zeros_like(axis)
        gt[:,:-1]-=bend;gt[:,1:]+=bend
        sdf=sample(B@p)
        distance=sdf[0]
        miss=np.minimum(distance-radius,0.)
        miss[:,-1]=distance[:,-1]-radius[:,-1]
        # Let the auxiliary hand on a pistol contact the gripping hand.
        if hand and idx<=10:miss[:,-1]=np.minimum(miss[:,-1],0.)
        if support:
            high=np.maximum(p[0,:,1]+9.,0.)
            cost+=4.*high@high
            grad[0,:,1]+=8.*high
        force=np.ones((5,len(B)))*2.45
        force[:,-1]=2.75
        if idx==18 and not hand: force*=3.3
        cost+=np.sum(force*miss**2)
        grad+=B.T@((2*force*miss)[...,None]*sdf[1:].transpose(1,2,0))
        pts=(check@p).reshape(-1,3)
        joint=pts[adjX]-pts[adjY]
        size=norm(joint).ravel()
        error=np.minimum(0,size-gaps)
        cost+=7*(error@error)
        f=(14*error/size)[:,None]*joint
        acc=np.zeros_like(pts)
        np.add.at(acc,adjX,f)
        np.add.at(acc,adjY,-f)
        if other is not None:
            v=pts[:,None,:]-other[None,:,:]
            d2=(v*v).sum(-1)
            ix,iy=np.where(d2<14.6**2)
            if len(ix):
                ll=np.sqrt(d2[ix,iy]+1e-9)
                cost+=np.sum((ll-14.6)**2)*2
                np.add.at(acc,ix,(4*(ll-14.6)/ll)[:,None]*v[ix,iy])
        grad+=check.T@acc.reshape(5,-1,3)
        cost+=skin.loss(p,grad,skin_at)
        roots=grad.sum(axis=(0,1))+.29*x[:3]
        gt+=np.cumsum(grad[:,::-1],axis=1)[:,2::-1]*lengths
        gt=(gt-axis*(gt*axis).sum(-1,keepdims=True))/d
        cost+=np.sum((d-lengths)**2)*.013
        gt+=.026*(d-lengths)*axis
        return cost,np.r_[roots,gt.ravel()]
    other=None
    if hand and idx<=10:
        prior=json.loads((dest/f'{idx}-0.json').read_text('utf8'))
        other=(check@np.array(prior['bones'])).reshape(-1,3)
    seed=np.r_[np.zeros(3),np.diff(base,axis=1).ravel()]
    init=sample(B@base)[0]
    if skin.ref is not None:
        seed=np.r_[np.mean(skin.ref[:,0]-base[:,0],0),np.diff(skin.ref,axis=1).ravel()]
    best=None
    for attempt in range(23 if idx==18 and not hand else 3):
        x=seed.copy()
        if attempt:
            x[:3]=[(-1 if hand else 1)*(9 if attempt==1 else 4),-8*attempt, -2 if hand else 6]
            x[3:]+=np.random.default_rng(120+attempt+idx*8+hand).normal(size=45)*4.25
        if attempt>=3:
            x[:3]=np.random.default_rng(attempt+191).normal(size=3)*11+np.array([5.,-6.,-7.])
        r=minimize(loss,x,args=(other,),method='L-BFGS-B',jac=True,options={'maxiter':128,'ftol':1e-10,'maxls':15})
        if not best or r.fun<best.fun:best=r
        if (sample(B@pose(best.x)[0])[0]-radius).min()>-1.4 and best.fun<190:break
    p=pose(best.x)[0]
    p,drift=refine_support(idx,hand,p)
    final=sample(B@p)[0]
    row=dict(id=idx,hand=hand,translate=(best.x[:3]+pre+drift).round(4).tolist(),bones=p.round(4).tolist(),start=(base-pre).tolist(),
             initial=round(float(init.min()),2),gap=round(float(final.min()),2),tips=final[:,-1].round(2).tolist(),cost=round(float(best.fun),2))
    print('FIT',idx,hand,row['initial'],row['gap'],'offset',best.x[:3].round(1),'tips',final[:,-1].round(1),'cost',row['cost'],flush=True)
    (dest/f'{idx}-{hand}.json').write_text(json.dumps(row),'utf8')
for path in sorted(folder.glob('*.npz'),key=lambda p:tuple(map(int,p.stem.split('-')))):
    fit(*map(int,path.stem.split('-')))

output=Path(sys.argv[3]) if len(sys.argv)>3 else Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/ScanArms/GripSurfaces.bytes'
files=list(dest.glob('*.json'))
if len(files)!=44: raise ValueError('Expected both hands for 22 scans')
with output.open('wb') as f:
    f.write(struct.pack('<ii',1,len(files)))
    for name in sorted(files):
        d=json.loads(name.read_text())
        f.write(struct.pack('<i3f',2*d['id']+d['hand'],*d['translate']))
        for finger in d['bones']:
            for v in finger: f.write(struct.pack('<3f',*v))
