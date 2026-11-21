# Tailored shorts: a welded crotch, two open turned hems, pockets, centre fly and subtle topstitching.
n=new("shorts")
pelvis=profile(n,"Blue denim waist",[(.704,.136,.086),(.75,.144,.093),(.817,.139,.091),(.858,.132,.084)],PANTS)
for side in [-1,1]:
 rows=[]
 for y,r,d in catmull([(.795,.076,.094),(.75,.078,.094),(.69,.076,.089),(.62,.073,.082),(.592,.073,.081)],4):
  rows.append([(side*.078+r*math.cos(math.tau*i/48),y,d*math.sin(math.tau*i/48)) for i in range(48)])
 rows_mesh(n,"toon","Shorts open leg",rows,PANTS,caps=True)
objs=[r[0] for r in ASSETS[n]["records"]]
bpy.ops.object.select_all(action="DESELECT")
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=pelvis;bpy.ops.object.join()
rem=pelvis.modifiers.new("Continuous shorts crotch","REMESH");rem.mode="VOXEL";rem.voxel_size=.0037
bpy.ops.object.modifier_apply(modifier=rem.name)
sm=pelvis.modifiers.new("Relaxed denim outline","SMOOTH");sm.factor=.65;sm.iterations=3;bpy.ops.object.modifier_apply(modifier=sm.name)
for f in pelvis.data.polygons:f.use_smooth=True
dec=pelvis.modifiers.new("Game topology","DECIMATE");dec.ratio=.22;bpy.ops.object.modifier_apply(modifier=dec.name)
ASSETS[n]["records"]=[(pelvis,"toon",PANTS,None)]
for side in [-1,1]:
 pipe(n,"Shorts turned hem",[(side*.078+.073*math.cos(math.tau*i/64),.601,.082*math.sin(math.tau*i/64)) for i in range(65)],.0030,rgb(0x52799e))
 pipe(n,"Hem topstitch",[(side*.078+.0735*math.cos(math.tau*i/64),.610,.0827*math.sin(math.tau*i/64)) for i in range(65)],.0007,rgb(0x91a9b5))
 pipe(n,"Front curved pocket",[(side*.109,.821,-.060),(side*.101,.795,-.078),(side*.073,.778,-.091)],.0013,rgb(0x2c4c6b))
 pipe(n,"Back pocket",[(side*.043,.808,.089),(side*.112,.801,.061),(side*.113,.749,.059),(side*.078,.730,.085),(side*.041,.756,.091)],.0011,rgb(0x314f70))
pipe(n,"Shorts fly",[(0,.828,-.093),(.008,.773,-.096),(0,.744,-.092)],.0012,rgb(0x2e4d6b))
def shorts_weights(p):
 y=p[1];t=1-smooth(.71,.82,y)
 return [(0,1-t),(7 if p[0]<0 else 9,t)]
skin(n,shorts_weights)
