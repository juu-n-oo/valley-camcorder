"""Build the field rig from the original Najin bind package in Blender.
1. node tools/unity/najin-export.cjs --current
2. blender -b -P tools/unity/najin_look21.py
3. python tools/unity/field_portrait.py <output> <meshoptimizer.dll> <unity/Assets/Valley/Resources/NajinPlayer>
4. Check Source.blend, copy Character.json, Meshes.valleymesh and Look21.bytes
   into the existing Resources folder together. The original head, skin,
   source vertices and full rig are still in the JS bind package.
Use bpy 5.3, NumPy and the simplifyWithAttributes interface from meshoptimizer.
This is a vertex selection on the fitted surface. Each retained vertex
inherits the exact base UV, skinning, normal and all original shape deltas.
"""
from pathlib import Path
import sys,os,ctypes as ct,gzip,json,struct,base64
out=Path(sys.argv[1]).resolve()
out.mkdir(exist_ok=True,parents=True)
libfile=Path(sys.argv[2]).resolve()
src=Path(sys.argv[3]).resolve() if len(sys.argv)>3 else out/'bind'
sys.path.insert(0,str(libfile.parents[1]))
import bpy,numpy as np
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
lib=ct.CDLL(str(libfile))
P,S=ct.c_void_p,ct.c_size_t
opt=lib.meshopt_simplifyWithAttributes
opt.restype=S
opt.argtypes=[P,P,S,P,S,S,P,S,P,S,P,S,ct.c_float,ct.c_uint,P]
buf=gzip.decompress((src/'Meshes.valleymesh').read_bytes())
recipe=json.loads((src/'Character.json').read_bytes())
bind={v['mesh']:v for v in recipe['skins']}
fits=(src/'Look21.bytes').read_bytes()
keys={}
off=4
while off<len(fits):
 k,n,c=struct.unpack_from('<3i',fits,off)
 stride=44 if k==14 else 20
 keys[k]=(n,c,fits[off+12:off+12+c*stride])
 off+=12+c*stride

def smooth(a,b,p):
 t=np.clip((p-a)/(b-a),0,1)
 return t*t*(3-2*t)

def portrait(v,c):
 # The reference bust has a shallow jaw and the hanging locks end in a
 # single long taper. Work below the lower lid and leave ear roots alone.
 p=v.copy()
 x,y,z=v.T
 ax=abs(x)
 jaw=(c[:,0]>127)*smooth(1.457,1.345,y)*smooth(.03,.143,z)
 p[:,1]+=(.006+.009*smooth(.119,.012,ax))*jaw
 p[:,0]*=1+.034*jaw
 p[:,2]+=.006*jaw*smooth(.155,.035,ax)
 strand=(c[:,0]<128)*smooth(1.40,1.203,y)*smooth(.080,.127,ax)*smooth(.025,.064,z)
 p[:,0]+=np.sign(x)*strand*(.004-.026*smooth(1.262,1.185,y))
 p[:,1]-=.019*strand
 p[:,2]+=.013*strand
 # Shift the bulk of the hair forward just above the tie to soften
 # the seam between the side panels and the crown.
 brim=(c[:,0]<128)*smooth(1.51,1.635,y)*smooth(.082,.175,z)
 p[:,1]+=.006*brim*smooth(.0,.044,ax)*(1-smooth(.05,.163,ax))
 return p

def simplify(k,p,t,attr,constrain):
 v=np.ascontiguousarray(p,'f')
 faces=np.ascontiguousarray(t,'I')
 a=np.ascontiguousarray(attr,'f')
 w=np.array([.072,.072,.018,.018,.018,.10,.093,.093,.093,.093,.093,.093,.093,.093,.093,.093],'f')[:a.shape[1]].copy()
 assert len(w)==a.shape[1]
 locks=np.ascontiguousarray(constrain,'u1')
 dest=np.empty_like(faces)
 err=ct.c_float()
 target=(114000 if k==14 else 39000)*3
 n=opt(dest.ctypes.data,faces.ctypes.data,faces.size,v.ctypes.data,len(v),12,a.ctypes.data,a.strides[0],
       w.ctypes.data,len(w),locks.ctypes.data,target,.004,0,ct.addressof(err))
 keep,labels=np.unique(dest.ravel()[:n],return_inverse=True)
 print('PART',k,len(p),'vertices',len(t),'faces ->',len(keep),n//3,'preserved',sum(map(int,locks)),'err',err.value,flush=True)
 return keep,labels.reshape(-1,3)

def verify(k,v,f,keep,t):
 # Measure both directions. A hole and a bridge cannot both hide in a
 # one-sided distance check. Sample vertices and face centres separately.
 redo=[]
 for a,i,b,j in ((v,f,v[keep],t),(v[keep],t,v,f)):
  bvh=BVHTree.FromPolygons(b.tolist(),j.tolist(),all_triangles=True)
  # The retopology package retains unused neck and tie swatches.
  # Compare rendered vertices only, and audit removed faces separately.
  supports=np.unique(i)
  print('UNREFERENCED',len(a)-len(supports),flush=True)
  test=np.concatenate([a[supports],a[i].mean(1)])
  errors=1e3*np.array([bvh.find_nearest(v)[3] for v in test])
  print('SURFACE',k,len(i),'samples',len(errors),'mm p95/p99.9/max',np.round(np.percentile(errors,[95,99.9,100]),4),'over1',sum(errors>1),flush=True)
  if errors.max()>.91:
   redo.extend(test[errors>.91])
 return np.array(redo)

def make_mesh(k,v,t,fit,keep):
 mesh=bpy.data.meshes.new('Najin field '+str(k))
 mesh.from_pydata(v[keep][:,[0,2,1]].tolist(),[],t.tolist())
 mesh.update()
 obj=bpy.data.objects.new(mesh.name,mesh)
 bpy.context.collection.objects.link(obj)
 obj.shape_key_add(name='Basis')
 shape=obj.shape_key_add(name='Silhouette')
 shape.data.foreach_set('co',fit[keep][:,[0,2,1]].copy().ravel())
 shape.value=1
 return obj

target=bytearray(buf[:8]);delta=bytearray(fits[:4])
o=8
for j in range(struct.unpack_from('<I',buf,4)[0]):
 k,m,n,l,w=struct.unpack_from('<5I',buf,o)
 o+=20
 data=np.frombuffer(buf,'u1',n*29,o).reshape(n,29)
 t=np.frombuffer(buf,'u%d'%w,l,o+n*29).reshape(-1,3)
 end=o+n*29+l*w
 if k not in (0,14):
  target+=buf[o-20:end]
  o=end
  continue
 p=np.ndarray((n,3),'f',buf,o,(29,4)).copy()
 zflip=np.array([1,1,-1],'f')
 normal=np.ndarray((n,3),'i2',buf,o+12,(29,2)).astype('f')/32767
 uv=np.ndarray((n,2),'f',buf,o+18,(29,4)).copy()
 c=data[:,26:]
 nn,nc,d=keys[k]
 assert nn==n
 records=np.frombuffer(d,'u1').reshape(nc,-1)
 pos=np.ndarray((nc,),'I',d,0,(records.shape[1],))
 form=np.ndarray((nc,4),'f',d,4,(records.shape[1],4))
 pin=np.full(n,-1,'f');pin[pos]=form[:,3]
 fit=p.copy()
 fit[pos]=form[:,:3]*zflip
 signed=fit*zflip
 if k==14:fit=portrait(signed,c)*zflip
 joints=np.frombuffer(base64.b64decode(bind[k]['joints']),'u2').reshape(-1,4)
 weights=np.frombuffer(base64.b64decode(bind[k]['weights']),'f').reshape(-1,4)
 palette=np.unique(joints[weights>0])
 attr=np.column_stack([uv,normal,c[:,0]/255,*(np.sum(weights*(joints==i),axis=1) for i in palette)])
 if k==14:
  # Preserve the small fold where the ear meets the swept temple.
  assert n==294546, 'Rebuild the full-resolution bind package before simplifying'
  fixed=(abs(signed[:,2]-.032)<.022)&(abs(signed[:,1]-1.45)<.043)&(abs(signed[:,0])>.119)
  fixed|=(c[:,0]>127)&(signed[:,2]>.14)&(signed[:,1]>1.437)&(signed[:,1]<1.53)&(abs(signed[:,0])>.12)
 else:
  assert n==91006
  fixed=(abs(p[:,1]-.61)<.002)|(abs(p[:,1]-.389)<.008)
 # Protect local folds as they appear at the new tessellation.
 for pass_id in range(5):
  keep,labels=simplify(k,fit,t,attr,fixed)
  redo=verify(k,fit,t,keep,labels)
  if not len(redo):break
  for point in redo:
   fixed|=(np.square(fit-point).sum(1)<.004**2)
 else:raise ValueError('The 0.91 mm fit bound did not converge')
 obj=make_mesh(k,p,labels,fit,keep)
 # Serialize the evaluated Blender correction, keeping the bind key separate.
 original=np.empty((len(keep),3),'f')
 obj.data.shape_keys.key_blocks['Silhouette'].data.foreach_get('co',original.ravel())
 fit[keep]=original[:,[0,2,1]]
 for tag,arr in [('joints',joints),('weights',weights)]:
  bind[k][tag]=base64.b64encode(arr[keep].tobytes()).decode()
 target+=struct.pack('<5I',k,m,len(keep),labels.size,w)+data[keep].tobytes()+labels.astype(t.dtype).tobytes()
 inv=np.full(n,-1,'i');inv[keep]=np.arange(len(keep))
 extra=np.zeros((n,6),'f')
 if k==14:
  extra[pos]=np.ndarray((nc,6),'f',d,20,(44,4))
  for label,move in [('Trailing',extra[:,:3]),('Crosswind',extra[:,3:])]:
   s=obj.shape_key_add(name=label)
   s.relative_key=obj.data.shape_keys.key_blocks['Silhouette']
   s.data.foreach_set('co',(fit+move*zflip)[keep][:,[0,2,1]].copy().ravel())
 use=keep[np.any(p[keep]!=fit[keep],axis=1)|(pin[keep]>=0)|np.any(extra[keep]!=0,axis=1)]
 changed=np.column_stack([inv[use].view('f'),fit[use]*zflip,pin[use],extra[use,:6 if k==14 else 0]])
 keys[k]=(len(keep),len(use),changed.astype('f').tobytes())
 print('KEY',k,len(use),len(changed[0]),flush=True)
 o=end
for k,(n,c,d) in keys.items():
 delta+=struct.pack('<3I',k,n,c)+d
assert o==len(buf)
(out/'Meshes.valleymesh').write_bytes(gzip.compress(target,mtime=0,compresslevel=6))
(out/'Character.json').write_text(json.dumps(recipe,ensure_ascii=False,separators=(',',':')),encoding='utf8')
(out/'Look21.bytes').write_bytes(delta)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Source.blend'),compress=True)

