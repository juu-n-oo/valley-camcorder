"""Polish the existing grip with key-frame skin captures in receiver millimetres.

Use Python with NumPy, scipy and bpy. The scan_motion_mesh archive and
--skin-samples --pose-components run must describe the same source FBXs.
Only links are rotated, so the palm frame and authored link lengths survive.
Always measure a second, independently skinned Unity run after an update.
"""
import argparse,os,sys,struct,re,collections
from pathlib import Path
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import numpy as np
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.spatial import cKDTree
from scipy.optimize import minimize
args=argparse.ArgumentParser()
for key in ['capture','mesh','previous','output']:args.add_argument(key,type=Path)
args.add_argument('--slot',nargs='+',type=int)
args.add_argument('--rounds',type=int,default=12)
opt=args.parse_args()
root=opt.capture
log=(root/'player.log').read_text('utf8',errors='replace')
poses={}
for s,q,n,raw in re.findall(r'^PARTPOSE slot=(\d+) phase=(\d+) mesh=(\S+) (.*)$',log,re.M):
    if int(q)==8:poses.setdefault(int(s),{})[n]=np.array([float(v) for v in re.findall(r'-?[0-9.]+',raw)]).reshape(4,4).T
hands={}
for s,h,d,raw in re.findall(r'^JOINTS Grip-00-(\d+) hand=(\d) digit=(\d) (.*)$',log,re.M):
    hands[int(s),int(h),int(d)]=[float(v) for v in re.findall(r'-?[0-9.]+',raw)]
def assemble(chunks,transforms):
    verts,faces,names=[],[],[]
    for name,pts,tris in chunks:
        if transforms is not None:
            if name not in transforms:continue
            m=transforms[name]
            pts=pts@m[:3,:3].T+m[:3,3]
        faces.extend((tris+len(verts)).tolist())
        verts.extend(pts.tolist())
        names.extend([name]*len(tris))
    if not verts:raise ValueError("No mesh names match recorded transforms: "+str(list(transforms)))
    return BVHTree.FromPolygons(verts,faces,all_triangles=True),names

def inside(bvh,p):
    signs=0
    for direction in ((1,.013,.01),(-1,.021,.04),(.01,.022,1),(-.02,-.11,-1),(-.092,1,.07)):
        d=Vector(direction).normalized()
        cur=p.copy()
        c=0
        for _ in range(60):
            q,n,i,t=bvh.ray_cast(cur,d,1700.)
            if q is None:break
            c+=1
            cur=q+d*.001
        signs+=c%2
    return signs>=3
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


def norm(x):return np.sqrt(np.sum(x*x,axis=-1,keepdims=True)+1.e-12)
def unit(x):return x/norm(x)
sample=np.stack([np.interp(np.linspace(0,3,12),np.arange(4),row) for row in np.eye(4)],1)
distances=np.interp(np.linspace(0,3,12),[0,.25,1.,2.,2.7,3.],[8.5,8.4,7.4,6.9,5.8,4.5])
rad=np.vstack([distances]*3+[distances*.91,distances*1.36])
adjI,adjJ=np.triu_indices(rad.size,k=1)
choose=adjI//12!=adjJ//12
adjI,adjJ=adjI[choose],adjJ[choose]
margins=(rad.ravel()[adjI]+rad.ravel()[adjJ])*.81
def samples(p):return (sample@p).reshape(-1,3)
def fwd(p,bones):
    # Minimal swing rotates each patch around its own dominant phalanx.
    src,xyz,joint=bones
    now=p.reshape(-1,3)
    i=joint
    a=src[i+1]-src[i];b=now[i+1]-now[i]
    w=np.cross(unit(a),unit(b));dot=np.sum(unit(a)*unit(b),axis=1,keepdims=True)
    delta=xyz-src[i]
    v=delta+np.cross(w,delta)+np.cross(w,np.cross(w,delta))/np.maximum(.025,1+dot)
    out=now[i]+v
    out[i<0]=xyz[i<0]+now[0]-src[0]
    return out
def cloud(k,h,reference):
    letters=('Index','Middle','Ring','Little','Thumb')
    points=[];joints=[]
    for label,p in mesh(k,8,h).items():
        if label=='Wrist':index=-1
        else:
            n,b=label.split('.');d=letters.index(n)
            index=4*d+(('MCP','PIP','DIP') if d!=4 else ('CMC','MCP','IP')).index(b)
        xyz=np.unique(np.array(p).round(3),axis=0)
        joints.extend([index]*len(xyz))
        points.append(xyz)
    return reference.reshape(-1,3),np.vstack(points),np.array(joints)
def iteration(start,source,current,body,other,bvh,final):
    xyz=fwd(current,body)
    joints=body[2]
    # All fingertip vertices participate, including the curved end of the thumb.
    close=[];axes=[];values=[];pull=[]; minimum=20.
    gaps=[]
    for link in range(-1,19):
        if link%4==3:continue
        sel=np.flatnonzero(joints==link)
        if not len(sel):raise ValueError(link)
        local=xyz[sel]
        # Keep the nearest sample from each square millimetre of skin.
        _,keep=np.unique(np.rint(local/.9),axis=0,return_index=True)
        local=local[keep]
        sel=sel[keep]
        nearest=np.array([list(bvh.find_nearest(Vector(pt))[0]) for pt in local])
        dist=norm(local-nearest).ravel()
        if other is not None:
            d,ind=other[0].query(local)
            use=d<dist
            nearest[use]=other[0].data[ind[use]]
            dist[use]=d[use]
        else:use=np.zeros(len(local),bool)
        order=np.argsort(dist)
        tip=link%4==2
        best=dist[order[0]]
        if tip:gaps.append(round(best,2))
        if final:
            for j in order[:20]:
                if dist[j]>=2:break
                if not use[j] and inside(bvh,Vector(local[j])):
                    minimum=min(minimum,-dist[j])
            continue
        candidates=order[(dist[order]<max(4,best+.36 if tip else 0.))][:50]
        for j in candidates:
            vec=local[j]-nearest[j]
            r=dist[j]
            if r<1.e-6:continue
            sign=-1 if not use[j] and r<3 and inside(bvh,Vector(local[j])) else 1
            close.append(sel[j]);values.append(r*sign);axes.append(vec*(sign/r))
            pull.append(tip and j==order[0] and r>.24)
    if final:return np.asarray(gaps),minimum
    close=np.asarray(close);i=joints[close];axes=np.asarray(axes)
    values=np.asarray(values);pull=np.asarray(pull)
    d=current.reshape(-1,3)
    q=d[i+1]-d[i];u=xyz[close]-d[i]
    tangent=(np.sum(u*q,axis=1,keepdims=True)*axes-np.sum(axes*q,axis=1,keepdims=True)*u)/np.sum(q*q,axis=1,keepdims=True)
    tangent[i<0]=0
    i=i.clip(min=0)
    A=np.zeros((len(i),20,3))
    A[np.arange(len(i)),i]=axes-tangent
    A[np.arange(len(i)),i+1]=tangent
    A=A.reshape(len(i),60)
    b=values-A@current.ravel()
    startLen=norm(np.diff(start,axis=1))
    static=np.linalg.norm(samples(start)[adjI]-samples(start)[adjJ],axis=1)
    minSame=np.minimum(margins,np.maximum(static-.025,12.1))
    def unpack(x):
        diff=x[3:].reshape(5,3,3)
        axis=unit(diff)
        loc=np.empty_like(start);loc[:,0]=start[:,0]+x[:3]
        loc[:,1:]=loc[:,:1]+np.cumsum(axis*startLen,axis=1)
        return loc,axis,norm(diff)
    def energy(x):
        p,axis,length=unpack(x)
        t=p-start
        correction=p-current
        value=np.sum(.020*t*t+.012*correction*correction)
        dp=.040*t+.024*correction
        depth=A@p.ravel()+b
        cost=np.minimum(0,depth-.39)
        toward=np.where(pull,np.maximum(0,depth-.45),0)
        value+=24*(cost@cost)+32*(toward@toward)
        dp+=(A.T@(48*cost+64*toward)).reshape(5,4,3)
        # Avoid excursions of the pad through an adjacent curled finger.
        joints=samples(p);dj=np.zeros_like(joints)
        v=joints[adjI]-joints[adjJ];lengths=norm(v).ravel()
        overlap=np.minimum(0,lengths-minSame)
        forces=(6*overlap/lengths)[:,None]*v
        value+=3*overlap@overlap
        np.add.at(dj,adjI,forces)
        np.add.at(dj,adjJ,-forces)
        if other is not None:
            v=joints[:,None,:]-other[1][None,:,:]
            lengths=norm(v)[:,:,0]
            margin=(rad.ravel()[:,None]+rad.ravel()[None,:])*.93
            overlap=np.minimum(lengths-margin,0)
            value+=4.5*np.sum(overlap*overlap)
            dj+=np.sum((9*overlap/lengths)[:,:,None]*v,axis=1)
        dp+=sample.T@dj.reshape(5,-1,3)
        # Conservative trust region while normals are held fixed.
        move=norm(correction)
        err=np.maximum(0,move-3.2)
        value+=4*np.sum(err*err)
        dp+=8*err*correction/move
        angle=axis[:,1:]-axis[:,:-1]
        bend=norm(angle)
        # Couple the two fold axes. A pure nearest-point solve can turn
        # the distal joint backwards while the middle joint still bends.
        cuts=np.array([[1.42,1.19]]*4+[[1.23,1.06]])
        bad=np.maximum(0,bend-cuts[...,None])
        value+=1600*np.sum(bad*bad)
        grad=np.cumsum(dp[:,::-1],axis=1)[:,2::-1]*startLen
        grad[:,:-1]-=3200*bad*angle/bend
        grad[:,1:]+=3200*bad*angle/bend
        c=np.cross(axis[:,:-1],axis[:,1:])
        u,v=c[:,0],c[:,1]
        w=np.array([33,37,37,37,16])[:,None]
        ratio=np.array([.7,.72,.72,.72,.44])[:,None]
        corr=v-ratio*u
        crosscut=np.array([.32,.48,.48,.48,-.025])[:,None]
        error=np.minimum(0,np.sum(u*v,axis=-1,keepdims=True)-crosscut*norm(u)*norm(v))
        value+=np.sum(w*corr*corr)+200*np.sum(error**2)
        du=-2*w*ratio*corr+400*error*(v-crosscut*norm(v)*unit(u))
        dv=2*w*corr+400*error*(u-crosscut*norm(u)*unit(v))
        grad[:,0]+=np.cross(axis[:,1],du)
        grad[:,1]+=np.cross(du,axis[:,0])+np.cross(axis[:,2],dv)
        grad[:,2]+=np.cross(dv,axis[:,1])
        pair=axis[1:3]-axis[2:4]
        value+=3*np.sum(pair*pair)
        grad[1:3]+=6*pair
        grad[2:4]-=6*pair
        grad=(grad-axis*np.sum(grad*axis,axis=-1,keepdims=True))/length
        grad+=.035*(length-startLen)*axis
        value+=.0175*np.sum((length-startLen)**2)
        penalty=.31 if other else .73
        value+=penalty*(x[:3]@x[:3])
        return value,np.r_[dp.sum((0,1))+2*penalty*x[:3],grad.ravel()]
    x=np.r_[current[0,0]-start[0,0],np.diff(current,axis=1).ravel()]
    fit=minimize(energy,x,jac=True,method='L-BFGS-B',options={'maxiter':72,'maxls':15,'ftol':1.e-8})
    result=unpack(fit.x)[0]
    # Damp changes in the tangent plane as the nearest patch moves
    # from one edge to the next, then restore the authored link lengths.
    result=result*.72+current*.28
    result[:,1:]=result[:,:1]+np.cumsum(unit(np.diff(result,axis=1))*startLen,axis=1)
    return result
def solve(k,previous):
    a=np.load(opt.mesh/f'{k}.npz')
    parts=[(name[:-2],a[name],a[name[:-2]+'_f']) for name in a if name.endswith('_v')]
    tree,groups=assemble(parts,poses[k])
    other=None
    for h in range(2):
        old=previous[2*k+h]
        ref=np.array([hands[k,h,i] for i in range(5)]).reshape(5,4,3)
        src=old[3:].reshape(5,4,3).astype(float)
        data=cloud(k,h,ref)
        pose=src.copy()
        begin,base_min=iteration(src,ref,pose,data,other,tree,True)
        for _ in range(opt.rounds):
            pose=iteration(src,ref,pose,data,other,tree,False)
        end,post_min=iteration(src,ref,pose,data,other,tree,True)
        print('LIMIT',k,h,round(base_min,3),round(post_min,3))
        if k<=10 and h==0:other=cKDTree(fwd(pose,data)),samples(pose)
        print('PAD',k,h,*begin,'=>',*end,'shift',round(norm(pose-src).max(),2),'length',round(np.max(np.abs(norm(np.diff(src,axis=1))-norm(np.diff(pose,axis=1)))),6),flush=True)
        print('TRANSLATE',k,h,(pose[0,0]-src[0,0]).round(3).tolist())
        old[:3]+=pose[0,0]-src[0,0]
        old[3:]=pose.ravel()
def run():
    raw=opt.previous.read_bytes()
    version,count=struct.unpack('<ii',raw[:8])
    assert version==1 and count==44
    entries=np.frombuffer(raw[8:],dtype=[('index','<i4'),('values','<f4',63)]).copy()
    previous={int(item['index']):item['values'] for item in entries}
    for k in opt.slot or sorted({i//2 for i in previous}):solve(k,previous)
    opt.output.write_bytes(raw[:8]+entries.tobytes())
if __name__=='__main__':run()
