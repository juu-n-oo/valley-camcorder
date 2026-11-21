"""Clean reference-fitted camisole and wide trousers with continuous cloth surfaces."""
def clear_outfit(key):
 name="yunmi_"+key
 for obj,_,_,_ in ASSETS[name]["records"]:bpy.data.objects.remove(obj,do_unlink=True)
 ASSETS[name]["records"]=[]
 return name
def join_cloth(name,label):
 records=ASSETS[name]["records"];objs=[v[0] for v in records]
 bpy.ops.object.select_all(action="DESELECT")
 for obj in objs:obj.select_set(True)
 bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join()
 objs[0].name=label
 for poly in objs[0].data.polygons:poly.use_smooth=True
 ASSETS[name]["records"]=[(objs[0],"toon",records[0][2],None)]
 return objs[0]
CAMI_ROWS=[(.891,.112,.100,.083),(.925,.114,.115,.081),(.975,.109,.123,.078),
 (1.03,.108,.130,.074),(1.08,.113,.140,.070),(1.14,.120,.143,.065),
 (1.20,.127,.134,.060),(1.25,.120,.103,.053)]
CAMI_CURVE=catmull(CAMI_ROWS,5)
def cami_section(yy):
 for a,b in zip(CAMI_CURVE,CAMI_CURVE[1:]):
  if a[0]<=yy<=b[0]:
   t=(yy-a[0])/(b[0]-a[0]);return [mix(a[i],b[i],t) for i in (1,2,3)]
 return CAMI_ROWS[0][1:] if yy<CAMI_ROWS[0][0] else CAMI_ROWS[-1][1:]
def neckline(a):
 u=abs(math.cos(a))
 return 1.182+.052*smooth(0,.80,u)-.077*smooth(.82,1,u) if math.sin(a)<0 else 1.210-.046*smooth(.74,1,u)
def cami_point(a,t):
 yy=mix(.896,neckline(a),t);rx,fd,bd=cami_section(yy)
 # A restrained diagonal pull around the waist; no fragmented source texture.
 fold=.0014*math.sin(a*5+yy*25)*math.sin(math.pi*t)**2
 return ((rx+fold)*math.cos(a),yy,((fd if math.sin(a)<0 else bd)+fold)*math.sin(a))
name=clear_outfit("shirt");rows=[]
for j in range(35):rows.append([cami_point(math.tau*i/96,j/34) for i in range(96)])
cami=rows_mesh(name,"toon","Continuous green V-neck camisole",rows,CLOTH,caps=False)
solid=cami.modifiers.new("Fine turned camisole thickness","SOLIDIFY");solid.thickness=.0014;solid.offset=-1
bpy.context.view_layer.objects.active=cami;bpy.ops.object.modifier_apply(modifier=solid.name)
for side in (-1,1):
 # The flat ribbons follow the front chest over the rounded shoulder into the back.
 path=catmull([(side*.097,1.225,-.080),(side*.104,1.251,-.041),
  (side*.109,1.273,-.022),(side*.111,1.276,.009),
  (side*.109,1.250,.035),(side*.106,1.188,.032)],9)
 verts=[];faces=[]
 for x,yy,zz in path:
  verts.extend([(x+dx,yy,zz) for dx in (-.0043,.0043)])
 for j in range(len(path)-1):faces.append((j*2,j*2+1,j*2+3,j*2+2))
 strap=mesh(name,"toon","Flat continuous camisole shoulder strap",verts,faces,CLOTH)
 solid=strap.modifiers.new("Strap fabric thickness","SOLIDIFY");solid.thickness=.0015;solid.offset=-.5
 bpy.context.view_layer.objects.active=strap;bpy.ops.object.modifier_apply(modifier=solid.name)
# Fine turned borders remain green; they do not make source-conversion cracks.
pipe(name,"Soft V-neck binding",[cami_point(math.tau*i/144,1) for i in range(145)],.0014,rgb(0x24392c))
pipe(name,"Soft camisole waist hem",[cami_point(math.tau*i/120,0) for i in range(121)],.0015,rgb(0x27392d))
join_cloth(name,"Yunmi - fitted green camisole")
def torso_weights(p):
 yy=p[1]
 if yy<.96:return [(0,1)]
 t=smooth(.98,1.19,yy)
 if yy>1.245:
  q=.35*smooth(.085,.12,abs(p[0]))
  return [(1,1-q),(17 if p[0]<0 else 18,q)]
 return [(15,1-t),(1,t)]
skin(name,torso_weights)
ASSETS[name]["source"].update({"retainedFbxSurface":False,"method":"clean reference-fitted V-neck camisole; continuous flat shoulder ribbons","revision":6})
ASSETS[name]["anchors"]["outfit"]="dark green camisole / charcoal wide trousers / black lace-up shoes"
ASSETS[name]["anchors"]["design"]={"revision":6,"neckOpening":"soft open V neckline","shoulders":"continuous flat camisole ribbons over rounded bare shoulders","trousers":"shared crotch seam and full-length open wide hems"}
name=clear_outfit("shorts")
# A branched quad surface shares the waist and crotch seam between both legs.
# This avoids the hard horizontal ledges of overlapping capped tube primitives.
pelvis=lathe(name,"toon","Tailored charcoal trouser waist",catmull([(.790,.140,.111),(.825,.135,.115),
 (.865,.127,.115),(.895,.121,.113),(.918,.119,.112)],4),PANTS,sides=96,caps=False)
for side in (-1,1):
 rows=[]
 top=[]
 for i in range(96):
  a=math.tau*i/96;outer=math.cos(a)>=0
  xx=.140*math.cos(a) if outer else 0
  yy=.790 if outer else .735+.055*abs(math.sin(a))
  top.append((side*xx,yy,.111*math.sin(a)))
 rows.append(top)
 leg_profile=[(.700,.070,.102),(.620,.068,.094),(.540,.066,.087),
  (.460,.067,.083),(.360,.069,.082),(.260,.071,.084),(.165,.074,.088),(.099,.075,.089)]
 for yy,rx,rz in catmull(leg_profile,6):
  row=[]
  for i in range(96):
   a=math.tau*i/96;fade=smooth(.72,.45,yy)
   fold=(.0013*math.sin(3*a+side*.4)+.0010*math.sin(5*a+yy*9))*fade
   row.append((side*(.070+(rx+fold)*math.cos(a)),yy,(rz+fold)*math.sin(a)))
  rows.append(row)
 rows_mesh(name,"toon","Branched wide trouser leg and shared crotch seam",rows,PANTS,caps=False)
trousers=join_cloth(name,"Yunmi - continuous wide trousers")
bm=bmesh.new();bm.from_mesh(trousers.data)
bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000005)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(trousers.data);bm.free()
mod=trousers.modifiers.new("Soft tailored hip transitions","SMOOTH");mod.factor=.60;mod.iterations=3
bpy.context.view_layer.objects.active=trousers;bpy.ops.object.modifier_apply(modifier=mod.name)
for poly in trousers.data.polygons:poly.use_smooth=True

for side in (-1,1):
 pipe(name,"Turned wide trouser hem",[(side*.070+.074*math.cos(math.tau*i/96),.099,.088*math.sin(math.tau*i/96)) for i in range(97)],.0020,rgb(0x24262a))
 pipe(name,"Restrained front pocket",[(side*.108,.891,-.052),(side*.100,.865,-.081),(side*.082,.841,-.102)],.00075,rgb(0x1c1e22))
pipe(name,"Quiet trouser fly",[(0,.903,-.113),(.004,.864,-.116),(0,.824,-.115)],.0007,rgb(0x1c1e22))
join_cloth(name,"Yunmi - tailored wide charcoal trousers")
def trouser_weights(p):
 xx,yy,zz=p
 if yy<.755:return limb_weight(p,7 if xx<0 else 9,8 if xx<0 else 10,.514,.080)
 t=1-smooth(.752,.890,yy);return [(0,1-t),(7 if xx<0 else 9,t)]
skin(name,trouser_weights)
ASSETS[name]["source"].update({"retainedFbxSurface":False,"method":"clean reference-fitted wide trousers, welded crotch and open turned hems","revision":6})
# The primary design's small silver accessories remain attached to their joints.
name="yunmi_shirt"
for side in (-1,1):
 lathe(name,"toon","Slim silver wrist cuff",[(.819,.0235,.024),(.824,.024,.0245),(.846,.024,.0245),(.850,.0235,.024)],rgb(0xb6b9b7),40,(side*.146,0,0),"y",caps=False)
lathe(name,"toon","Primary silver choker",[(1.303,.040,.036),(1.305,.0405,.0365),(1.329,.0405,.0365),(1.332,.040,.036)],rgb(0xb8bdba),64,axis="y",caps=False)
cami_weights=ASSETS[name]["skin"]["weights"]
def outfit_weights(p):
 if abs(p[0])>.12 and p[1]<.87:return [(4 if p[0]<0 else 6,1)]
 if p[1]>1.30:return [(16,1)]
 return cami_weights(p)
ASSETS[name]["skin"]["weights"]=outfit_weights
