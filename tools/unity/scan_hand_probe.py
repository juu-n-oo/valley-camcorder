"""Count skeleton incursions in assembled FBXs and bake small grip fields.

Under Blender with NumPy, run
  blender -b --factory-startup -P tools/unity/scan_hand_probe.py -- grid TEMP/grids
  blender -b --factory-startup -P tools/unity/scan_hand_probe.py -- test TEMP/results --log TEMP/player.log [--dressed]
TEMP is a working directory outside the repo. The neutral reach trace in
scan_hand_seed.txt defines 3 fixed link lengths and MCP placement per digit in
FBX-local millimetres. To regenerate it, save the JOINTS Grip-00 records from
an --arms-review run without GripSurfaces.bytes. Test *with* the asset in game.
The default test checks bone centres on the closed mesh. With --action
--skin --lining, it also tests the skinned surfaces at eight reload samples
and rest. Use --timeline to test intermediate --trace-skin-step snapshots.
Ray parity at open seams is an estimate and needs visual inspection.
"""
import argparse
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np
from pathlib import Path
import sys, json, re, csv

root=Path(__file__).resolve().parents[2]
args=argparse.ArgumentParser(description=__doc__)
args.add_argument('task',choices=['grid','test'])
args.add_argument('output',type=Path)
args.add_argument('--log',type=Path,default=Path(__file__).with_name('scan_hand_seed.txt'))
args.add_argument('--assets',type=Path,default=root/'unity/Assets/Valley/Resources')
capture=args.add_mutually_exclusive_group()
capture.add_argument('--dressed',action='store_true')
capture.add_argument('--action',action='store_true',
                     help='Read moving FBX parts and joints from --action-parts --pose-components')
args.add_argument('--timeline',action='store_true',
                  help='Use full action samples in Grip-*-path.txt from --link-sweep.')
args.add_argument('--skin',action='store_true',help='Read Unity --skin-samples with --action')
args.add_argument('--stride',type=int,default=1)
args.add_argument('--close',action='store_true',help='Review --close-all meshes against a matching capture')
args.add_argument('--lining',action='store_true',help='Include recessed caps in the moving local coordinates')
args.add_argument('--slots',nargs='+',type=int,help='Restrict a contact pass to these slot numbers')
opts=args.parse_args(sys.argv[sys.argv.index('--')+1:])
assets,summary=opts.assets,opts.output
keys={int(k):v for k,v in {"6":"deagle","7":"glock18","8":"revolver","9":"m9","10":"mac10","11":"uzi","12":"spas12","13":"m1887","14":"m1897","15":"m30drill","18":"FAL","19":"kar98k","20":"m16","21":"mp5","22":"acr","23":"ak74u","24":"akm","25":"auga3","26":"awm","27":"barrett","28":"benellim4","29":"cheytac"}.items()}
log=opts.log.read_text('utf-8',errors='replace')
loaded=log
if opts.timeline:
    if not opts.action:raise ValueError("Timeline requires --action")
    series=sorted(opts.log.parent.glob("Grip-00-*-path.txt"))
    if not series:raise FileNotFoundError("No --link-sweep paths in "+str(opts.log.parent))
    log='\n'.join(p.read_text('ascii') for p in series)
pats=re.findall(('^LOADLINK' if opts.action else '^DRESSED' if opts.dressed else '^JOINTS')+r' Grip-(\d+)-(\d+) hand=(\d) digit=(\d) (.*)$',log,re.M)
hands={tuple(map(int,item[:4])):np.array([float(d) for d in re.findall(r'-?[0-9.]+',item[-1])]).reshape(-1,3) for item in pats}

if not hands: raise ValueError("No hand samples in "+str(opts.log))
summary.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
def geometry(folder,name):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    bpy.ops.wm.fbx_import(filepath=str(folder/(name+'.fbx')))
    chunks=[]
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH' or ob.name=='BB':continue
        mesh=ob.data
        mesh.calc_loop_triangles()
        m=np.asarray(ob.matrix_world)
        pts=np.zeros((len(mesh.vertices),3),'f')
        mesh.vertices.foreach_get("co",pts.ravel())
        pts=1000*(pts@m[:3,:3].T+m[:3,3])
        tris=np.empty((len(mesh.loop_triangles),3),'i')
        mesh.loop_triangles.foreach_get("vertices",tris.ravel())
        # Unity has a different handedness: reverse winding on the mirror.
        chunks.append((ob.name,pts[:,[0,2,1]]*[-1,1,-1],tris[:,::-1]))
    return chunks

poses={}
if opts.action:
    for s,q,n,raw in re.findall(r'^PARTPOSE slot=(\d+) phase=(\d+) mesh=(\S+) (.*)$',log,re.M):
        m=np.array([float(v) for v in re.findall(r'-?[0-9.]+',raw)]).reshape(4,4).T
        poses.setdefault((int(s),int(q)),{})[n]=m
    if not poses:raise ValueError("No moving FBX poses in this capture")
    for p,s,h,d,raw in re.findall(r'^JOINTS Grip-(00)-(\d+) hand=(\d) digit=(\d) (.*)$',log,re.M):
        hands[(8,int(s),int(h),int(d))]=np.array([float(v) for v in re.findall(r'-?[0-9.]+',raw)]).reshape(-1,3)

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
def closest(bvh,point):
    p,n,i,d=bvh.find_nearest(point)
    return (-d if inside(bvh,point) else d),i,list(p),list(n)
def details(bvh,groups,positions):
    positions=[Vector(p) for p in positions]
    probes=[a.lerp(b,u/7) for a,b in zip(positions[:-1],positions[1:]) for u in range(7)]+positions[-1:]
    checks=[closest(bvh,p) for p in probes]
    i=min(range(len(probes)),key=lambda i:checks[i][0])
    return round(checks[i][0],3),i,groups[checks[i][1]],round(checks[-1][0],3),checks


def surfaces(bvh, groups, sample, slot, hand):
    import struct
    src=opts.log.parent/f'Skin-{slot:02}-{sample:02}-{hand}.bin'
    if not src.exists():raise FileNotFoundError(src)
    vertices=[]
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
            data=np.fromfile(f,dtype=[('p','<f4',(3,)),('bone','<i2')],count=num())
            for name_id in np.unique(data['bone']):
                points=data['p'][data['bone']==name_id]
                joint=names[name_id] if name_id>=0 else 'other'
                # Examine unique seam vertices only once. Preserve narrow
                # knuckles and fingernails when sampling a dense mesh.
                points=np.unique(points.round(3),axis=0)
                if opts.stride>1:points=points[::opts.stride]
                bad=deep=0
                offset=1.e6
                nearest=1.e6
                part='-'
                point=None
                for p in points:
                    v=Vector(p)
                    q,n,i,d=bvh.find_nearest(v)
                    if q is None:continue
                    depth=-d if d<42 and inside(bvh,v) else d
                    bad+=int(depth<-.5)
                    deep+=int(depth<-2.)
                    if abs(d)<nearest:nearest=abs(d)
                    if depth<offset:part,offset,point=groups[i],depth,p
                if point is not None:
                    vertices.append([sample,slot,hand,joint,len(points),bad,deep,round(offset,3),round(nearest,3),
                                     part,*[round(float(x),3) for x in point]])
    return vertices

if opts.skin and (not opts.action or opts.stride<1):raise ValueError("Skin scans require --action and a stride of at least one.")
if opts.task=='grid':
    # Store the solid of the assembled mesh in a box around each grip. Sweep along
    # the width of the grip, retaining through-holes rather than a convex envelope.
    for slot,model in keys.items():
        if (0,slot,0,0) not in hands: continue
        bvh,groups=assemble(geometry(assets/('FieldArms' if slot==18 else 'ScanArms'),model),None)
        for hand in range(2):
            body=np.stack([hands[(0,slot,hand,d)] for d in range(5)])
            span=body.reshape(-1,3)
            pad=np.array([39,52,60])
            step=1.35
            lo=np.floor(span.min(0)-pad)
            hi=np.ceil(span.max(0)+pad)
            x,y,z=[np.arange(a,b,step) for a,b in zip(lo,hi)]
            volume=np.zeros((len(x),len(y),len(z)),np.uint8)
            odd=0
            for j,py in enumerate(y):
                for k,pz in enumerate(z):
                    cur=Vector((-245,py,pz))
                    inside=False
                    for attempt in range(60):
                        q,n,idx,t=bvh.ray_cast(cur,(1,0,0),250.-cur.x)
                        if q is None:break
                        cell=max(0,int(np.ceil((q.x-lo[0])/step)))
                        if inside:volume[start:cell,j,k]=1
                        else:start=cell
                        inside=not inside
                        cur.x=q.x+.0008
                    if inside: odd+=1
            print('GRID',model,hand,volume.shape,odd,volume.sum(),flush=True)
            np.savez(summary/f'{slot}-{hand}.npz',solid=volume,pos=body,lo=lo,step=step)
else:
    rows=[]
    skin=[]
    hand_index={}
    for k,points in hands.items():
        hand_index.setdefault((k[1],k[0] if opts.action else 0),[]).append((k,points))
    scans=assets/'ScanArms'
    if opts.close:scans=scans/'Close'
    linings=geometry(scans,'Linings') if opts.lining else []
    for slot,model in keys.items():
        if opts.slots and slot not in opts.slots:continue
        if not any(k[1]==slot for k in hands):continue
        if opts.close and slot!=18 and 'CLOSE FIT '+model+' ' not in loaded:
            raise ValueError('Close detail missing from game for slot '+str(slot))
        chunks=geometry(assets/'FieldArms' if slot==18 else scans, model)
        for name,pts,tris in linings:
            if name.startswith(model+'_'):chunks.append((name[len(model)+1:],pts,tris))
        samples=sorted(q for s,q in hand_index if s==slot) if opts.timeline else range(9 if opts.action else 1)
        for phase in samples:
            if opts.timeline and opts.skin and not (opts.log.parent/f'Skin-{slot:02}-{phase:02}-0.bin').exists():
                continue
            if opts.action and (slot,phase) not in poses:
                raise ValueError(f"Missing slot {slot} phase {phase}")
            pose=poses.get((slot,phase)) if opts.action else None
            if opts.action and slot==18:
                # The FAL keeps its separate Unity-authored mounts.
                untracked={name for name,*_ in chunks}-set(pose)
                if untracked: print("Untracked FAL parts:",sorted(untracked))
                if not any(n in pose for n,*_ in chunks):continue
            bvh,groups=assemble(chunks,pose)
            if opts.skin:
                for h in range(2):skin.extend(surfaces(bvh,groups,phase,slot,h))
            for k,positions in hand_index.get((slot,phase),()):
                value,sample,name,tip,checks=details(bvh,groups,positions)
                if opts.timeline:checks=[checks[sample],checks[-1]]
                rows.append([*k,model,value,sample,name,tip,json.dumps(positions.tolist()),json.dumps(checks)])
        if opts.timeline:
            sub=[r for r in rows if r[1]==slot]
            if not sub:raise ValueError(f'No sweep samples in slot {slot}. Use --trace-skin-step in a skin run.')
            observed=len(set(r[0] for r in sub))
            a=[f'n={len(sub)}',f'phases={observed}/{len(samples)}',f'min={min(r[5] for r in sub)}',f'incursions={sum(r[5]<0 for r in sub)}']
        else:a=[str(round(r[5],1)) for r in rows if r[0]==0 and r[1]==slot]
        print('DEPTH',slot,model,' '.join(a),flush=True)
    with open(summary/'segments.csv','w',newline='') as fh:
        wr=csv.writer(fh)
        wr.writerow(['dress','id','hand','digit','model','gap','sample','part','pad','points','nearest'])
        wr.writerows(rows)
    if opts.skin:
        with open(summary/'surface.csv','w',newline='') as fh:
            wr=csv.writer(fh)
            wr.writerow(['phase','id','hand','bone','n','cuts','deep','gap','closest','part','x','y','z'])
            wr.writerows(skin)
        if not skin:raise ValueError("No visible skin vertices were captured")
    assert len(rows)>0
