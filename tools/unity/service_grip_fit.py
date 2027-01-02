"""Fit hand poses to the supplied models. Usage:
  python service_grip_fit.py <Blender packing cache> <ScanArms folder> <ValleyServiceContact.cs> [--series]
Requires numpy and scipy. The source landmarks are the original character's
measured joint centres. All calculations use millimetres in receiver space.
"""
from pathlib import Path
import sys,struct
import numpy as np
from scipy.optimize import minimize
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation as Rot
folder=Path(sys.argv[1])
res=Path(sys.argv[2])
frames={
    'fn2000': (-3.59, 16., 254., .690),
    'scar': (-5.10, 146., 203.55, .940),
    'mp7': (-.72, -73., 337.35, .638),
    'tec9': (-4.09, 292., 670.65, .3175),
}
series='--series' in sys.argv[4:]
if series:
    frames={
        'g11': (-6.17, 73., 246.7, .75),
        'ffar': (.05, 63., 240.6, .764),
        'remington': (4.58, 263., 112.7, 1.118),
    }
def triangles(k,level):
    with np.load(folder/(k+'-'+level+'.npz')) as scan:
        v=scan['v'].astype(float)*1000
        f=scan['f'].astype(int)
        x0,y0,h0,a=frames[k]
        xyz=(v[:,[0,2,1]]-np.array([x0,h0,y0]))*np.array([-a,a,-a])+np.array([0.,68.,0.])
    return xyz[f.reshape(-1,3)]

def read():
  poses={}
  with open(res/'GripSurfaces.bytes','rb') as f:
    rev,n=struct.unpack('<ii',f.read(8))
    for i in range(n):
      slot=int.from_bytes(f.read(4),'little')
      raw=np.frombuffer(f.read(252),'<f4').astype(float)
      poses[slot]=raw[:3],raw[3:].reshape(5,4,3)
  return poses
def motion():
  poses={}
  with open(res/'HandMotions.bytes','rb') as f:
    rev,n=struct.unpack('<ii',f.read(8))
    for i in range(n):
      slot,keys=struct.unpack('<ii',f.read(8))
      a=np.frombuffer(f.read(keys*260),'<f4').astype(float).reshape(keys,65)
      poses[slot]=a[:,:2],a[:,2:5],a[:,5:].reshape(keys,5,4,3)
  return poses
poses=read()
clips=motion()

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
# palm centre, then finger targets from the reference meshes, index to thumb
profile=[
 ([23,-4,-17],[-26,-5,134],[-34,-75,-121],[0,17,35]),
 ([25,-37,-33],[-31,42,306],[-43,-74,127],[0,-10,37]),
 ([21,2,-14],[-22,-12,177],[-32,-101,7],[0,31,40]),
 ([21,-6,-16],[-21,43,151],[-29,-89,98.266],[0,22,38])]
support=[[[18,-4,157],[17,-7,143],[15,-10,129],[13,-12,115],[-29,25,157]],[[12,36,329],[11,35,315],[11,35,301],[10,35,287],[-37,66,329]],[[13,10,197],[14,-4,194],[14,-18,194],[14,-32,193],[-18,14,167]],[[11,49,174],[10,48,160],[10,38,146],[9,35,132],[-21,64,174]]]
magazine=[[[3,-54,-94],[2,-68,-90],[1,-82,-87],[0,-94,-89],[-12,-56,-147]],[[1,-53,172],[0,-67,172],[-1,-81,171],[-2,-93,169],[-17,-55,85]],[[5,-80,32],[4,-94,35],[3,-108,39],[2,-122,44],[-15,-82,-16]],[[8,-68,118],[7,-82,118],[6,-96,118],[5,-110,118],[-14,-70,83]]]
if series:
    profile=[
      ([25,-34,-10],[-33,15,212],[24,142,212],[1,3,49]),
      ([26,-25,-22],[-39,23,162],[-40,-43,-169],[1,16,44]),
      ([31,-8,-24],[-32,20,260],[46,87,117],[1,9,44])]
    support=[
      [[23,14,235],[22,13,221],[20,13,207],[18,12,193],[-38,49,232]],
      [[22,24,184],[20,22,170],[19,20,156],[17,18,142],[-38,64,185]],
      [[19,19,283],[18,18,269],[16,16,255],[14,14,241],[-31,54,280]]]
    magazine=[
      [[-13,120,194],[-13,120,208],[-13,120,222],[-12,120,236],[17,122,197]],
      [[5,-23,-126],[4,-37,-125],[3,-51,-125],[2,-65,-128],[-16,-29,-210]],
        [[1.4,68,154],[6.8,69,135],[15,67,118],[21,64,103],[.5,91,141]]]
def reference(which,k):
    if series and k==2 and which==2:
        # Rotate the right hand to pinch an individual round. Keep
        # the pinky curled and the index above the cartridge.
        ref=reference(0,k)
        return ref@Rot.from_euler('x',65,degrees=True).as_matrix().T
    if series and k==0 and which==2:
        # Right hand curls over the horizontal top carrier.
        return reference(0,k)@Rot.from_euler('xz',[-90,90],degrees=True).as_matrix().T
    if which==0:
        offset,p=poses[20]
        return p-np.array([17,-10,-43])-offset
    if which==1 and (series or k!=2):
        offset,p=poses[41]
        return p-np.array([-23,22,245])-offset
    # The 10-3 clip is a fully clasped lower hand on the unloaded arc.
    meta,b,p=clips[63]
    n=np.argmin(abs(meta[:,0]-.16584))
    u=np.clip((meta[n,0]-.161)/(.35-.161),0,1)
    anchor=np.array([-41,-100-150*u*u*(3-2*u),-5])+b[n]
    return p[n]-anchor

def targets(which,k):
    if which==3:
        palm,tips=targets(2,k)
        palm[0]-=4.
        tips[:4,0]+=10.
        tips[4,0]-=14.
        return palm,tips
    palm=np.array(profile[k][which],float)
    if which==1: return palm,np.asarray(support[k],float)
    if which==2: return palm,np.asarray(magazine[k],float)
    tips=palm+np.array([[-22,20,48],[-30,6,32],[-28,-9,28],[-26,-24,24],[-39,20,4]],float)
    tips[0]=profile[k][3]
    if series:
        tips[1:]=[
          [[-5,-27,31],[-4,-41,25],[-3,-55,20],[-24,-12,-35]],
          [[-6,-18,18],[-5,-32,11],[-4,-46,8],[-24,2,-45]],
          [[-3,-9,10],[-2,-23,7],[-1,-37,1],[29,18,-7]]][k]
        return palm,tips
    if k==1: tips[1:3,2]+=7
    if k==2: tips[3,2]+=7
    if k==3: tips[2:4,2]-=3
    if k==0: tips[3,2]+=4
    return palm,tips

def cloud(tri):
    # Deterministic subdivision for distance queries. Keep long thin edges.
    keep=[]
    for _ in range(13):
        d=np.sum((tri-np.roll(tri,-1,axis=1))**2,axis=-1)
        small=d.max(1)<2.6**2
        keep.append(tri[small].mean(1))
        if small.all():break
        rem=tri[~small]
        i=d[~small].argmax(1)
        a,b,c=rem[np.arange(len(i))[:,None],(i[:,None]+np.arange(3))%3].transpose(1,0,2)
        mid=.5*(a+b)
        tri=np.concatenate((np.stack([a,mid,c],1),np.stack([mid,b,c],1)))
    points=np.vstack(keep)
    return cKDTree(points)
def norm(x):return np.sqrt(np.sum(x*x,axis=-1,keepdims=True)+1.e-10)

def fit(tri,k,which):
    palm,tips=targets(which,k)
    ref=reference(which,k)
    lengths=norm(np.diff(ref,axis=1))
    # Restrict to the local half of the prop. The moving carrier is below the collar.
    near=(np.maximum(tri.min(1)-palm, palm-tri.max(1))<110).all(1)
    if which==2 and not (series and k==0): near&=(tri.min(1)[:,1]<=-22)&(np.abs(tri.mean(1)[:,2]-palm[2])<=(60 if k==1 else 42))
    if series and k==2 and which==2:
        # Sample the actual profile of the cartridge independently
        # of the receiver. This grip follows the loose round.
        z=np.arange(-34,34,.9)
        r=np.interp(z,[-34,-33,-32,-31,-30,7,11,15.21,15.51,19.7,24,29,35.9],
                   [5.96,5.96,5.04,5.04,5.9,5.71,4.34,4.34,3.99,3.91,3.49,2.58,.61])
        a=np.arange(32)*np.pi/16
        tree=cKDTree(np.stack(np.broadcast_arrays(r[:,None]*np.cos(a),
                    r[:,None]*np.sin(a)+78,z[:,None]+142),axis=-1).reshape(-1,3))
    elif which==3:
        near&=(tri.min(1)[:,1]<=-22)&(np.abs(tri.mean(1)[:,2]-palm[2])<=42)
        shift=np.array([14.,0.,0.])
        tree=cloud(np.concatenate([tri[near]-shift,tri[near]+shift]))
    else:tree=cloud(tri[near])
    link0=np.diff(ref,axis=1)
    def calc(x):
        angles=x[3:6]/48
        matrix=Rot.from_rotvec(angles).as_matrix()
        roots=ref[:,0]@matrix.T
        v=x[6:].reshape(5,3,3)
        a=norm(v)
        axis=v/a
        p=np.empty_like(ref)
        p[:,0]=palm+x[:3]+roots
        p[:,1:]=p[:,0:1]+np.cumsum(lengths*axis,axis=1)
        return p,roots,v,axis,a,matrix
    def loss(x):
        p,roots,v,axis,a,matrix=calc(x)
        # Retain a regular grip early in the solve and gently prefer the captured links.
        span=axis*lengths
        aligned=link0@matrix.T
        off=span-aligned
        delta=p[:,-1]-tips
        bias=np.array([6.2,6.2,6,5.2,3.1])[:,None] if which>=2 else np.array([6.,2,1.7,1.7,.8])[:,None]
        if series and k==2 and which==2:
            bias=np.array([10,5,3,2,12])[:,None]
        cost=np.sum(delta**2*bias)+.038*np.sum(off**2)+.19*x[:3]@x[:3]+.033*x[3:6]@x[3:6]
        grad=np.zeros_like(p)
        grad[:,-1]=2*delta*bias
        if series and which==0:
            # Route the thumb behind the grip, or along the ambidextrous
            # shelf on the solid stock. A thin pad cannot tunnel through.
            thumb_path=np.array([
                [[15,-12,-55],[-12,-11,-52],[-24,-12,-35]],
                [[15,4,-70],[-12,4,-66],[-24,2,-45]],
                [[49,21,-51],[37,31,-27],[29,18,-7]]])[k]
            error=p[4,1:]-thumb_path
            cost+=np.sum(error*error)*4.5
            grad[4,1:]+=9*error
        gt=.076*off*lengths
        curve=axis[:,1:]-axis[:,:-1]
        curl=norm(curve)
        violation=np.maximum(0,curl-1.29)
        cost+=np.sum(violation**2)*130.
        bend=260*violation*curve/curl
        gt[:,:-1]-=bend
        gt[:,1:]+=bend
        # Keep the joints clear of the mesh and of one another.
        pts=B@p
        distance,where=tree.query(pts)
        miss=np.minimum(0,distance-radius*.91)
        force=np.ones_like(miss)*(6.8 if series else 2.55)
        cost+=np.sum(force*miss**2)
        grad+=B.T@((2*force*miss/np.maximum(.001,distance))[...,None]*(pts-tree.data[where]))
        pts=(check@p).reshape(-1,3)
        joint=pts[adjX]-pts[adjY]
        size=norm(joint).ravel()
        error=np.minimum(0,size-gaps)
        cost+=6*(error@error)
        acc=np.zeros_like(pts)
        f=(12*error/size)[:,None]*joint
        np.add.at(acc,adjX,f)
        np.add.at(acc,adjY,-f)
        grad+=check.T@acc.reshape(5,-1,3)
        gt+=np.cumsum(grad[:,::-1],axis=1)[:,2::-1]*lengths
        gt=(gt-axis*(gt*axis).sum(-1,keepdims=True))/a
        cost+=np.sum((a-lengths)**2)*.014
        gt+=.028*(a-lengths)*axis
        torque=np.cross(roots,grad.sum(1)).sum(0)-np.cross(aligned,.076*off).sum((0,1))
        w=x[3:6]/48
        theta=np.linalg.norm(w)
        jacobian=np.eye(3)
        if theta>1e-7:
            cross=np.cross(w,np.eye(3)).T
            jacobian+=(1-np.cos(theta))/theta**2*cross+(theta-np.sin(theta))/theta**3*cross@cross
        return cost,np.r_[grad.sum((0,1))+.38*x[:3],(torque@jacobian)/48+.066*x[3:6],gt.ravel()]
    x0=np.r_[np.zeros(6),link0.ravel()]
    best=minimize(loss,x0,jac=True,method='L-BFGS-B',bounds=[(-17,17)]*3+[(-34,34)]*3+[(None,None)]*45,
        options=dict(maxiter=320,maxcor=18,ftol=1.e-11))
    if series:
        # Corners around the sling and trigger guard create local minima.
        # Repeat from the outside to keep the starting links on the skin side.
        for off in ((12,2,10),(5,-12,5),(9,-3,-10)):
            seed=x0.copy()
            seed[:3]=np.array(off)*([-1,1,1] if which==1 else [1,1,1])
            trial=minimize(loss,seed,jac=True,method='L-BFGS-B',
                bounds=[(-17,17)]*3+[(-34,34)]*3+[(None,None)]*45,
                options=dict(maxiter=290,maxcor=18,ftol=1.e-11))
            if trial.fun<best.fun: best=trial
    p=calc(best.x)[0]
    if which==3: best.x[0]-=4.  # correction is relative to the single carrier centre
    print(k+(41 if series else 37),which,'move',best.x[:3].round(1),'angle',(best.x[3:6]*180/(np.pi*48)).round(1),
          'err',norm(p[:,-1]-tips).ravel().round(1),'skin',tree.query(B@p)[0].min(1).round(1),flush=True)
    return np.vstack([best.x[:3],p.reshape(-1,3)])
def export():
    lines=['// Generated by tools/unity/service_grip_fit.py. Receiver-relative mm.',
           'namespace ValleyCamcorder {','    internal static class ValleyServiceContact {',
           '        // Per model: firing hand, support hand, moving carrier. TEC-9 also has a two-box grip.',
           '        // Each row contains a palm correction and five chains of four points.',
           '        internal static readonly float[][] Row={']
    if series:
        lines[2]=lines[2].replace('ValleyServiceContact','ValleySeriesContact')
        lines[3]='        // Firing hand, support hand, then the moving carrier where present.'
    for k,name in enumerate(frames):
        tri=triangles(name,'Close')
        for which in range(4 if name=='tec9' else 3):
            result=fit(tri,k,which)
            lines.append('            new float[]{ // '+name+' '+['right','left','carrier','paired'][which])
            for i in [0,1,5,9,13,17]:
                values=result[i:(i+4 if i else 1)].ravel()
                lines.append('                '+','.join(f'{v:.3f}f' for v in values)+',')
            lines.append('            },')
    lines+=['        };','    }','}']
    Path(sys.argv[3]).write_text('\n'.join(lines)+'\n',encoding='utf8',newline='\n')
if __name__=='__main__':export()
