"""Build segmented Unity models using the cached Blender FBX mesh samples.
Run from the bake cache with the destination directory as the only argument.
Set SCAN_ARMS_ONLY='revolver uzi' to bake only those two models.
Coordinates are authored in the source side elevation; x runs muzzle to butt,
h runs downward from the highest point, both relative to object length.
"""
import bpy,sys,os,zipfile
import numpy as np
from pathlib import Path
out=Path(sys.argv[-1]).resolve()
out.mkdir(exist_ok=True,parents=True)
# muzzle distance, bore height, trigger station, bore drop, rear overhang
profiles={
'deagle':(.199,.065,.57,.098,.080),'glock18':(.151,.064,.515,.116,.072),
'm9':(.171,.064,.546,.106,.073),'revolver':(.225,.069,.64,.086,.091),
'mac10':(.178,.055,.354,.138,.273),'uzi':(.251,.055,.53,.145,.166),
'm1897':(.686,.068,.638,.045,.31),'m1887':(.571,.068,.807,.037,.126),
'm30drill':(.765,.06,.693,.03,.308),'spas12':(.722,.068,.847,.084,.12),
'benellim4':(.722,.068,.60,.042,.313),
'mp5':(.356,.068,.67,.111,.177),
'akm':(.66,.068,.614,.068,.299),'ak74u':(.415,.068,.548,.084,.266),
'm16':(.71,.068,.65,.073,.302),'acr':(.63,.068,.636,.085,.291),
'auga3':(.32,.068,.358,.107,.307),'kar98k':(.83,.068,.65,.066,.319),
'awm':(.92,.068,.674,.098,.302),'cheytac':(1.02,.068,.728,.086,.313),
'barrett':(1.04,.068,.69,.10,.323),
}
def section(pos,f,uv,regions,planes,label,sources):
 # Clip fused triangles at mechanical seams. Preserve both sides of each
 # source UV split and interpolate the hit on a shared, undirected edge.
 take=np.isin(regions,sources)
 for axis,value,sign in planes:
  signal=pos[:,axis] if axis<3 else uv[:,axis-3]
  take&=((signal[f]-value)*sign>=-1e-9).any(1)
 if not take.any():return pos,f,uv,regions
 data=list(np.column_stack((pos,uv)).astype('d'))
 faces=[];labels=[];cuts={}
 def emit(name,loop):
  for j in range(1,len(loop)-1):
   t=loop[0],loop[j],loop[j+1]
   if len(set(t))==3:faces.append(t);labels.append(name)
 for i in np.flatnonzero(take):
  loop=f[i].tolist()
  for axis,value,sign in planes:
   inside=[];outside=[]
   for a,b in zip(loop[-1:]+loop[:-1],loop):
    da,db=(data[a][axis]-value)*sign,(data[b][axis]-value)*sign
    if abs(da)<1e-9:da=0
    if abs(db)<1e-9:db=0
    if da*db<0:
     key=(min(a,b),max(a,b),axis,value)
     if key not in cuts:
      v=data[a]+(data[b]-data[a])*(da/(da-db))
      v[axis]=value
      cuts[key]=len(data);data.append(v)
     inside.append(cuts[key]);outside.append(cuts[key])
    if db>=0:inside.append(b)
    if db<=0:outside.append(b)
   if any((data[k][axis]-value)*sign < -1e-9 for k in loop):emit(regions[i],outside)
   loop=inside
   if len(loop)<3:break
  if len(loop)>=3:emit(label,loop)
 data=np.asarray(data,dtype='f')
 if not faces:return pos,f,uv,regions
 return data[:,:3],np.vstack((f[~take],faces)),data[:,3:],np.concatenate((regions[~take],np.array(labels,dtype=regions.dtype)))

def split_reload(k,pos,f,u,regions):
 # The scans are fused across moving parts. Clip the actual triangles, keeping
 # the source UV seams. In Blender space -Y is forward and Z is up.
 wheel=k=='revolver'
 # Leave clearance around the six-hole Drum from revolver-model.py, centred
 # at (-45,56) mm in side view. The Unity Drum already has the correct pivot.
 planes=[(1,-.0695,1),(1,-.018,-1),(2,.0325,1),(2,.0795,-1)] if wheel else [
         (1,-.030,1),(2,.055+(.145-.506)*(.251-.03)/.53,-1)]
 vertices=list(np.column_stack((pos,u)).astype(float))
 triangles=[]; names=[]; cuts={}
 def emit(label,poly):
  for j in range(1,len(poly)-1):
   tri=(poly[0],poly[j],poly[j+1])
   if len(set(tri))==3:
    triangles.append(tri);names.append(label)
 def split(poly,axis,value,sign):
  inside=[];outside=[]
  for a,b in zip(poly[-1:]+poly[:-1],poly):
   va,vb=vertices[a],vertices[b]
   da,db=(va[axis]-value)*sign,(vb[axis]-value)*sign
   if da*db<0:
    key=(min(a,b),max(a,b),axis,value)
    if key not in cuts:
     p=va+(vb-va)*(da/(da-db));p[axis]=value
     cuts[key]=len(vertices);vertices.append(p)
    inside.append(cuts[key]);outside.append(cuts[key])
   if db>=0:inside.append(b)
   if db<=0:outside.append(b)
  return inside,outside
 # Only process triangles touching the aperture or magazine. Keep the UZI
 # foregrip (also below the grip heel) entirely on the receiver.
 near=np.ones(len(f),bool)
 for axis,value,sign in planes:
  near&=((pos[f,axis]-value)*sign>=0).any(1)
 for i in np.flatnonzero(near):
  poly=f[i].tolist()
  for axis,value,sign in planes:
   poly,rest=split(poly,axis,value,sign)
   emit(regions[i],rest)
   if len(poly)<3:break
  if len(poly)<3:continue
  if not wheel:emit('Clip',poly)
  # Close exposed cuts. Project each side of the window to the mid-plane.
  # Cap both UZI halves separately so their normals stay sharp at the lip.
  for a,b in zip(poly[-1:]+poly[:-1],poly):
   va,vb=vertices[a],vertices[b]
   if not any(va[axis]==vb[axis]==value for axis,value,_ in planes):continue
   j=len(vertices)
   if wheel:
    vertices.extend((va.copy(),vb.copy(),vb.copy(),va.copy()))
    vertices[j+2][0]=vertices[j+3][0]=0
    emit('Shell',[j,j+1,j+2,j+3])
   else:
    middle=np.array([.004,.006,va[2],*va[3:]])
    vertices.extend((va.copy(),vb.copy(),middle,vb.copy(),va.copy(),middle.copy()))
    emit('Shell',[j,j+1,j+2]);emit('Clip',[j+3,j+4,j+5])
 data=np.asarray(vertices,dtype='f')
 return data[:,:3],np.vstack((f[~near],triangles)),data[:,3:],np.concatenate((regions[~near],names))


def uzi_marker(points,faces,uv):
 # The supplied clip at 346.51s shows a narrow upright post. The two
 # scan LODs stop at the flat saddle. Keep the silhouette just under
 # the existing centred ray, without adding an extra draw or material.
 sections=((85.86,4.1),(87.2,4.1),(87.6,3.8),(88.1,2.95),
           (89.9,2.48),(90.4,2.18),(91.1,1.47),(92.3,1.16),
           (105.95,.96),(106.25,.88))
 sides=16
 angle=np.arange(sides)*2*np.pi/sides
 c,s=np.cos(angle),np.sin(angle)
 rows=[];tex=[];tris=[]
 offset=len(points)
 for j,(h,r) in enumerate(sections):
  rows.extend(zip(.0052+c*(r*.001),-.149+s*(r*.001),np.full(sides,h*.001)))
  # Sample a small patch of existing dark receiver coating.
  tex.extend(zip(.847+.0017*c,.876+(h-96)*.00024+.00021*s))
  if j==0:continue
  for i in range(sides):
   a=offset+(j-1)*sides+i
   b=offset+(j-1)*sides+(i+1)%sides
   tris.extend(((a,b,b+sides),(a,b+sides,a+sides)))
 last=offset+sides*(len(sections)-1)
 for i in range(1,sides-1):
  tris.extend(((offset,offset+i+1,offset+i),(last,last+i,last+i+1)))
 return (np.concatenate((points,np.asarray(rows,dtype=points.dtype))),
         np.concatenate((faces,np.asarray(tris,dtype=faces.dtype))),
         np.concatenate((uv,np.asarray(tex,dtype=uv.dtype))))

def mac_rail_caps(points,faces,tex,cut,rear):
 # The original scan joins the wire stock, hinge and receiver. Divide the
 # two narrow rails before the hinge, retaining UV continuity. Each cut
 # is a small convex ring. Duplicate cap rims to keep side normals intact.
 ids=np.flatnonzero(np.abs(points[:,1]-cut)<.0000001)
 for side in (-1,1):
  ring=ids[points[ids,0]*side>0]
  _,unique=np.unique(np.rint(points[ring]*1e7),axis=0,return_index=True)
  ring=ring[unique]
  if len(ring)<8:raise ValueError('Incomplete MAC rail')
  centre=points[ring].mean(axis=0)
  d=points[ring]-centre
  ring=ring[np.argsort(np.arctan2(d[:,2],d[:,0]))]
  if not rear:ring=ring[::-1]
  n=len(points);j=np.arange(n,n+len(ring))
  cap=np.stack((j,np.roll(j,-1),np.full(len(j),n+len(j))),axis=1)
  points=np.vstack((points,points[ring],centre))
  # The UV seam crosses unrelated atlas islands. Sample a tiny patch
  # beside one edge of this same rail, never across the atlas.
  uv=tex[ring[0]]+(points[n:][:,[0,2]]-centre[[0,2]])*.24
  tex=np.vstack((tex,uv))
  faces=np.vstack((faces,cap))
 return points,faces,tex

def shape_peep(mesh):
 # The compressed scan's rear ring has long chords across the opening.
 # Refine just this patch, including UV seams, before easing the inner
 # edge outward. The outer rim, pivot, face paint and front stay put.
 import bmesh
 from mathutils import Vector
 back=Vector((.0023,.005,.1385))
 axis=(Vector((.0022,-.513,.14135))-back).normalized()
 def offset(v):
  d=v.co-back
  along=d.dot(axis)
  return d-axis*along if -.0065<along<.0022 else None
 bm=bmesh.new()
 try:
  bm.from_mesh(mesh)
  for _ in range(3):
   edges=set()
   for v in bm.verts:
    if abs(v.co.z-back.z)>.0055:continue
    r=offset(v)
    if r is None or r.length>.0051:continue
    for e in v.link_edges:
     q=offset(e.other_vert(v))
     if q is not None and (r-q).length>.00152:edges.add(e)
   if not edges:break
   bmesh.ops.subdivide_edges(bm,edges=sorted(edges,key=lambda e:e.index),cuts=1,use_grid_fill=True)
   rings=[f for f in bm.faces if len(f.verts)>3]
   if rings:bmesh.ops.triangulate(bm,faces=rings)
   bm.edges.index_update()
  touched=0
  for v in bm.verts:
   d=offset(v)
   if d is None or d.length>=.0051:continue
   assert d.length>.0004
   v.co+=d.normalized()*(.0051-d.length)*.56
   touched+=1
  assert touched
  bm.normal_update()
  bm.to_mesh(mesh)
  mesh.update()
  print('SHAPED peep',touched,flush=True)
 finally:bm.free()

def export(k):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 tip,bore,trig,drop,rear=profiles[k]
 data=np.load(k+'.npz');v,f,u=data['v'],data['f'],data['uv']
 x=v[:,1]+.5;h=v[:,2].max()-v[:,2]
 length=(tip-.03)/trig
 # Preserve the front sight line and align the stock end to the original shoulder socket.
 # Work in normalized source side elevation until the last step. Cut
 # mechanical joints through triangles instead of taking their centroids.
 # Mid-edge interpolation preserves the UVs of decals across all the cuts.
 plane=np.stack((v[:,0],x,h),axis=1)
 regions=np.full(len(f),'Shell',dtype='<U15')
 def panel(name,limits,base=('Shell',),slope=0):
  nonlocal plane,f,u,regions
  # Extra plane for the diagonal between the lever return and wood grip.
  if slope:u=np.column_stack((u,plane[:,1]-slope*plane[:,2]))
  plane,f,u,regions=section(plane,f,u,regions,limits,name,base)
  if slope:u=u[:,:2]
 def rectangle(name,x0,x1,h0,h1=2.0,base=('Shell',)):
  panel(name,[(1,x0,1),(1,x1,-1),(2,h0,1),(2,h1,-1)],base)
 # Match the three different swept knobs in the FBX instead of laying
 # another handle across the fused surface. The game frame has mirrored X
 # and Z. Do this before grouping the action and the rear of the stock.
 def partbox(name,x0,x1,y0,y1,z0,z1):
  def station(z):
   return trig*(tip-z)/(tip-.03) if z>=.03 else trig+(1-trig)*(.03-z)/(.03+rear)
  panel(name,[(0,-x1/length,1),(0,-x0/length,-1),
              (1,station(z1),1),(1,station(z0),-1),
              (2,drop+(bore-y1)/length,1),(2,drop+(bore-y0)/length,-1)])
 stems={'kar98k':(.0214,.053,.002,.073,.012,.044),
        'awm':(.0226,.063,.013,.059,.019,.069),
        'cheytac':(.0366,.096,-.006,.057,-.026,.012)}
 if k in stems:partbox('GripHandle',*stems[k])
 # The optic body includes the underside of the bell and the attached
 # accessory lead. Keep the iron rail down when the eye reaches the lens.
 glass={'kar98k':(.098,-.05,.326),'awm':(.096,-.055,.43),
        'cheytac':(.105,-.073,.48),'barrett':(.104,-.043,.395)}
 if k in glass:
  y,a,b=glass[k]
  partbox('Glass',-.12,.12,y,.245,a,b)
  if k=='cheytac':
   partbox('Glass',.033,.105,.033,.122,.042,.13)
   partbox('Glass',.026,.105,.091,.122,.13,.33)
  if k=='kar98k':partbox('Glass',-.042,.020,.094,.105,-.05,.017)
 # The back of the AUG magazine curves under the stock. Both of its sides
 # must leave the receiver together. Keep the rectangular CheyTac shell
 # intact up to its actual shoulder, clear of the guard and the bipod.
 if k=='auga3':partbox('Clip',-.075,.075,-.22,-.0605,-.19,-.081)
 if k=='cheytac':partbox('Clip',-.043,.045,-.123,.0005,.064,.196)
 if k in ('deagle','glock18','m9'):
  # The grip ends at the heel. Do not carry the lower grip or its
  # emblem along with the exposed magazine base.
  panel('Clip',[(2,{'deagle':.541,'m9':.584,'glock18':.565}[k],1)])
  if k!='deagle':
   panel('Moving',[(2,.149 if k=='glock18' else .158,-1),
                   (1,.022 if k=='glock18' else .061,1)])
 if k=='m30drill':
  # Break exactly at the hinge and let the muzzle share the same parent.
  panel('Moving',[(1,(tip-.136)/length,-1)])
 if k=='m1897':rectangle('PumpGrip',.223,.397,.0365)
 if k=='m1887':
  rectangle('Shoe',.793,.820,.150,.192)
  panel('Linkage',[(1,.744,1),(1,.948,-1),(2,.143,1),(5,.819-1.54*.156,-1)],slope=1.54)
  # The narrow raised tang behind the port curves back under the grip.
  panel('Linkage',[(1,.908,1),(2,.211,1),(5,.929-1.18*.222,-1),(1,.941,-1)],slope=1.18)
 if k in ('mac10','uzi'):
  if k=='mac10':
   rectangle('Clip',.338,.54,.430)
   panel('WireStock',[(1,.73,1)])
  rectangle('Top',.255,.60,-1,drop-.08)
 if k=='cheytac':rectangle('Omit',-.01,.39,.11)
 mags={
    'akm':(.365,.557,.108),'ak74u':(.263,.471,.141),
    'mp5':(.29,.527,.237),'m16':(.54,.629,.123),'auga3':(.592,.707,.253),
    'acr':(.434,.579,.179),'awm':(.548,.638,.153),'cheytac':(.598,.701,.149),
    'barrett':(.55,.67,.163)}
 if k in mags and k not in ('auga3','cheytac'):rectangle('Clip',*mags[k])
 # The old diagonal selection pulled shapes from the receiver or dropped
 # isolated triangles from the middle of inscriptions when the breech moved.
 # Recess the outer wall only. Interior faces are capped on the moving parent.
 ports={
    'spas12':(.714,.82,.068,.103),'m1897':(.513,.618,.011,.042),
    'm1887':(.679,.787,.008,.050),'benellim4':(.484,.587,.025,.058),
    'mac10':(.254,.341,.112,.153),'uzi':(.399,.507,.117,.161),
    'akm':(.49,.599,.05,.085),'ak74u':(.415,.533,.062,.102),
    'mp5':(.538,.638,.094,.133),'m16':(.522,.641,.061,.091),
    'auga3':(.590,.703,.092,.126),'acr':(.52,.624,.068,.103),
    'kar98k':(.52,.645,.051,.080),'barrett':(.55,.674,.083,.117),
    'awm':(.55,.663,.079,.116),'cheytac':(.607,.714,.066,.1)}
 if k in ports:
  a0,a1,b0,b1=ports[k]
  cut=[(1,a0,1),(1,a1,-1),(2,b0,1),(2,b1,-1)]
  if k=='m1887':cut.append((0,.019,-1));cut.append((0,-.019,1))
  else:cut.append((0,-.008/length,-1))
  panel('BoltFace',cut)
 if k=='barrett':panel('Tube',[(1,.35,-1)],('Shell','Glass'))
 if k in ('akm','ak74u','mp5','m16','acr','kar98k','barrett','awm','cheytac','spas12','m30drill','benellim4','m1897'):
  panel('Rear',[(1,trig+.086,1)])
 # Isolate the trigger inside, leaving the guard attached. Source h ranges
 # are deliberately different across stocks. Nothing from the action or mag
 # is moved a second time. The M1887 cut comes before the loop cut above.
 shoe={
   'deagle':(.548,.610,.226,.298),'m9':(.531,.618,.228,.296),
   'glock18':(.464,.519,.201,.277),'revolver':(.626,.688,.258,.315),
   'mac10':(.330,.369,.207,.265),'uzi':(.50,.562,.24,.31),
   'spas12':(.845,.877,.135,.164),'m1897':(.625,.649,.083,.099),
   'm30drill':(.676,.702,.071,.095),'benellim4':(.591,.623,.091,.110),
   'kar98k':(.662,.685,.118,.140),'m16':(.639,.666,.130,.153),
   'mp5':(.625,.68,.258,.309),'acr':(.617,.644,.151,.178),
   'ak74u':(.531,.565,.13,.162),'akm':(.602,.627,.097,.124),
   'auga3':(.333,.389,.167,.207),'awm':(.660,.685,.148,.172),
   'barrett':(.682,.705,.147,.161),'cheytac':(.725,.749,.136,.154)}
 if k in shoe:rectangle('Shoe',*shoe[k])
 if k!='deagle':panel('Safety',[(1,.016/length,-1),(2,drop-.029/length,1),(2,drop+.029/length,-1)],
                        ('Shell','Moving','Tube','Glass'))
 x=plane[:,1];h=plane[:,2]
 pos=np.stack((plane[:,0]*length,np.interp(x,[0,trig,1],[-tip,-.03,rear]),bore+(drop-h)*length),axis=1).astype('f')
 # These two decorative top fittings were fused into the sight picture.
 # Lower only their crown about the local base; retained UVs, movement
 # groups and attachment footprints are identical in the two Blender LODs.
 if k in ('spas12','uzi'):
  centre,radius,shoulder,lo,hi,base,squash=(
    (0,.010,.0142,.191,.311,.104,.705) if k=='spas12' else
    (.00525,.016,.019,.031,.086,.090,.558))
  a=np.clip((shoulder-np.abs(pos[:,0]-centre))/(shoulder-radius),0,1)
  b=np.clip(np.minimum(-pos[:,1]-lo,hi+pos[:,1])/.009,0,1)
  pos[:,2]-=np.maximum(0,pos[:,2]-base)*squash*a*b
 if k=='glock18':pos[:,2]=np.where(pos[:,2]<-.074,-.074+(pos[:,2]+.074)*.26,pos[:,2])
 if k=='deagle':
  # The fixed top rib and orange tip stay with the barrel. Cut the
  # long return of the slide along the scanned rail, including the
  # triangles straddling the shoulder of the calibre marking.
  pos,f,u,regions=section(pos,f,u,regions,[(2,.04408,1),(1,-.1744,1)],'Moving',['Shell'])
  pos,f,u,regions=section(pos,f,u,regions,[(2,.0601,1),(1,-.075,-1)],'Shell',['Moving'])
  pos,f,u,regions=section(pos,f,u,regions,[(1,-.183,-1),(2,.036,1)],'Safety',['Shell'])
 if k in ('revolver','uzi'):pos,f,u,regions=split_reload(k,pos,f,u,regions)
 for name in np.unique(regions):
  if name=='Omit':continue
  ids,tris=np.unique(f[regions==name],return_inverse=True)
  faces=tris.reshape(-1,3)
  mesh=bpy.data.meshes.new(name)
  points,tex=pos[ids],u[ids]
  if k=='uzi' and name=='Shell':points,faces,tex=uzi_marker(points,faces,tex)
  if k=='mac10' and name in ('Shell','WireStock'):
   cut=np.interp(.73,[0,trig,1],[-tip,-.03,rear])
   points,faces,tex=mac_rail_caps(points,faces,tex,cut,name=='WireStock')
  mesh.from_pydata(points.tolist(),[],faces.tolist())
  mesh.uv_layers.new().data.foreach_set('uv',np.ascontiguousarray(tex[faces],dtype='f').ravel())
  mesh.polygons.foreach_set("use_smooth",np.ones(len(faces),bool))
  mesh.update()
  if k=='m16' and name=='Shell':shape_peep(mesh)
  obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj)
 bpy.ops.export_scene.fbx(filepath=str(out/(k+'.fbx')),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
 image=bpy.data.images.load(str(Path(k+'.jpg').resolve()))
 image.scale(1024,1024)
 image.filepath_raw=str(out/(k+'_albedo.jpg'));image.file_format='JPEG';image.save()
 print('EXPORTED',k,len(f),np.unique(regions),flush=True)
for k in (os.getenv('SCAN_ARMS_ONLY','').split() or profiles):export(k)
