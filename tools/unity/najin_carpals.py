"""Blender -t 2 -b --python tools/unity/najin_carpals.py [-- path/HandCarpals.bytes]
Diffuse web and metacarpal skin weights over the actual manifold, with locked
terminal digits. Keep fitted positions, bone pivots and vertex order intact.
"""
from pathlib import Path
import base64, bpy, bmesh, json, struct, sys
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from najin_hand_tone import read_hand

base, n, p, tri, normal, bones = read_hand()
skin = next(s for s in json.loads((base/'Character.json').read_bytes())['skins'] if s['mesh']==6)
J = np.frombuffer(base64.b64decode(skin['joints']),dtype='<u2').reshape(n,4)
W = np.frombuffer(base64.b64decode(skin['weights']),dtype='<f4').reshape(n,4)
A = np.zeros((n,16))
np.add.at(A,(np.arange(n)[:,None],J),W)

mesh = bpy.data.meshes.new('NajinHand_Carpals')
mesh.from_pydata(p.tolist(),[],tri.tolist())
mesh.update()
obj = bpy.data.objects.new(mesh.name,mesh)
bpy.context.collection.objects.link(obj)
for bone in bones:
    obj.vertex_groups.new(name=bone['name'])
e = np.empty((len(mesh.edges),2),dtype=np.int32)
mesh.edges.foreach_get('vertices',e.ravel())
assert len(e)==56100
signature = 2166136261
for q in np.rint((p*np.array([1,1,-1],dtype=np.float32))*100000).astype("i4").ravel():
    signature = ((signature ^ int(q))*16777619) & 0xffffffff
assert signature == struct.unpack_from("<I",(base/"HandTone.bytes").read_bytes(),8)[0]
p *= 1000  # mm
locked = [2,3,5,6,8,9,11,12,15]
def ramp(x):
    x=np.clip(x,0,1)
    return x*x*(3-2*x)
def relax(rounds=14):
    x,y,z=p.T
    # Limit changes to the web and central metacarpals, not the flexion hinges.
    hold=np.isin(J[:,0],locked)|(x>112)|(x<10)|np.any((A[:,locked]>.20),axis=1)
    w=np.maximum(ramp((x-9)/8)*ramp((91-x)/11)*ramp((z+1)/12),
                                                        ramp((x-52)/16)*ramp((112-x)/12))
    w[hold]=0
    cols=[0,1,4,7,10,13,14]
    U=A[:,cols].copy()
    S=U.copy()
    go=np.flatnonzero(w)
    # Only diffuse actual skin neighbours, never across a finger gap.
    D=np.vstack([e,e[:,::-1]])
    D=D[w[D[:,0]]>0]
    D=D[np.argsort(D[:,0],kind='stable')]
    a,c=D.T
    weight=1/np.maximum(.5,np.linalg.norm(p[a]-p[c],axis=1))
    offsets=np.r_[0,np.where(a[1:]!=a[:-1])[0]+1]
    weight/=np.bincount(a,weights=weight)[a]
    for _ in range(rounds):
        avg=np.add.reduceat(U[c]*weight[:,None],offsets,axis=0)
        U[go]=S[go]+w[go,None]*(avg-S[go])
    # Fit the four-influence skin budget.
    U/=np.maximum(1e-10,U.sum(axis=1,keepdims=True))
    fixed=A.copy();fixed[:,cols]=0
    budget=4-(fixed>0).sum(axis=1)
    order=np.argsort(-U,axis=1,kind="stable")
    rank=np.argsort(order,axis=1)
    # Fade the last retained influence near a crossing, putting the residual on Wrist.
    cutoff=np.take_along_axis(U,order[np.arange(n),budget][:,None],axis=1)
    U[:,1:]=np.maximum(0,U[:,1:]-cutoff)
    U[rank>=budget[:,None]]=0
    keep=rank[:,0]<budget
    U[keep,0]+=1-U[keep].sum(1)
    B=A.copy(); B[np.ix_(go,cols)]=U[go]/U[go].sum(axis=1,keepdims=True)*(1-fixed.sum(axis=1,keepdims=True)[go])
    return B

B = relax(30)
changed = np.flatnonzero(np.max(np.abs(B-A),axis=1)>1e-5)
assert not np.isin(J[changed,0],locked).any()
assert np.array_equal(A[:,locked],B[:,locked])
B[np.max(np.abs(B-A),axis=1)<=1e-5]=A[np.max(np.abs(B-A),axis=1)<=1e-5]
assert np.isfinite(B).all() and np.allclose(B.sum(axis=1),1) and (B>=0).all()
bm = bmesh.new()
bm.from_mesh(mesh)
assert all(edge.is_manifold for edge in bm.edges)
layer = bm.verts.layers.deform.verify()
for v in bm.verts:
    for k in np.flatnonzero(B[v.index]):
        v[layer][int(k)] = float(B[v.index,k])
bm.to_mesh(mesh)
bm.free()
result = bytearray(struct.pack("<4sIII",b'CAR1',n,signature,len(changed)))
for i in changed:
    entry = mesh.vertices[int(i)]
    assert np.linalg.norm(np.array(entry.co)*1000-p[i]) < .0001
    weights = sorted([(g.weight,g.group) for g in entry.groups], reverse=True)
    assert 0 < len(weights)<=4 and abs(sum(w for w,k in weights)-1)<1e-6
    weights.extend([(0.,0)]*(4-len(weights)))
    wt, joint = zip(*weights)
    result.extend(struct.pack("<H4B4f",i,*joint,*wt))
target = Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else base/'HandCarpals.bytes'
target.write_bytes(result)
print('CAR1',len(changed),'of',n,'registered on',hex(signature),target)
