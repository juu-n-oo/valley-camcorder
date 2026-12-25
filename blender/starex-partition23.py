
import bpy,json,numpy as np,math,sys
from pathlib import Path
R=Path(sys.argv[sys.argv.index("--work-dir")+1])
bpy.ops.wm.open_mainfile(filepath=str(R/"02_WORK/source23.blend"))
obj=next(o for o in bpy.context.scene.objects if o.type=="MESH")
bpy.context.view_layer.objects.active=obj
p=np.empty(len(obj.data.vertices)*3,np.float32);obj.data.vertices.foreach_get("co",p);p=p.reshape(-1,3)
center=(p[:,1].min()+p[:,1].max())/2
sy=4.710/np.ptp(p[:,1]);sz=1.985/p[:,2].max()
p[:,1]=(p[:,1]-center)*sy;p[:,2]*=sz
mask=(abs(p[:,1])<.8)&(p[:,2]>.70)&(p[:,2]<1.20)
sx=.910/np.quantile(abs(p[mask,0]),.96);p[:,0]*=sx
obj.data.vertices.foreach_set("co",p.ravel());obj.data.update()
mod=obj.modifiers.new("Preserve original FBX silhouette and UV / runtime reduction","DECIMATE")
# Protect the hood, grille, lamp and bumper detail during distant body reduction.
front=obj.vertex_groups.new(name="Preserve fascia")
front.add(np.flatnonzero((p[:,1]<-1.56)&(p[:,2]>.31)).tolist(),1.0,'REPLACE')
mod.vertex_group=front.name;mod.invert_vertex_group=True;mod.vertex_group_factor=35
mod.ratio=.155;mod.use_collapse_triangulate=True
bpy.ops.object.modifier_apply(modifier=mod.name)
me=obj.data;me.calc_loop_triangles()
p=np.empty(len(me.vertices)*3,np.float32);me.vertices.foreach_get("co",p);p=p.reshape(-1,3)
g=p[:,[0,2,1]].copy();g[:,2]*=-1
tris=np.array([t.vertices[:] for t in me.loop_triangles],np.int32)
c=g[tris].mean(axis=1);x,y,z=c.T;ax=abs(x)
uv=np.empty(len(me.loops)*2,np.float32);me.uv_layers.active.data.foreach_get("uv",uv);uv=uv.reshape(-1,2)
loops=np.array([t.loops[:] for t in me.loop_triangles],np.int32);tuv=uv[loops]
im=next(i for i in bpy.data.images if "basecolor" in i.name.lower());rgba=np.empty(im.size[0]*im.size[1]*4,np.float32);im.pixels.foreach_get(rgba);rgba=rgba.reshape(im.size[1],im.size[0],4)

# Cut triangles at the aperture boundary, interpolating their original UV and normals.
# This avoids a saw-tooth edge from centroid-only extraction.
guides=json.loads((R/"02_WORK/glass-guides23.json").read_text())
def hull23(points):
    q=sorted(set(tuple(map(float,p))for p in points))
    def cross(o,a,b):return(a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    low=[];high=[]
    for pt in q:
        while len(low)>1 and cross(low[-2],low[-1],pt)<=0:low.pop()
        low.append(pt)
    for pt in reversed(q):
        while len(high)>1 and cross(high[-2],high[-1],pt)<=0:high.pop()
        high.append(pt)
    return np.array(low[:-1]+high[:-1])
norm=np.array([me.corner_normals[int(li)].vector[:]for li in loops.ravel()]).reshape(-1,3,3)
triData=np.concatenate((p[tris],tuv,norm),axis=2)

# Exact panel seam cuts preserve the source surface and interpolate its original UV.
planes=[(0,1,.80),(0,1,-.80),(0,1,.56),(0,1,-.56),(0,1,.69),(0,1,-.69)]
planes +=[(1,1,v)for v in(.48,.53,.61,.84,1.12,1.14,1.855)]
planes +=[(2,1,v)for v in(-2.155,-.99,.225,.26,1.20,1.415,1.43,1.98,2.17)]
# game Y + .42 Z = 1.8524, and tapered bonnet side seams.
special=[(np.array([0,1,.42]),1.8524),(np.array([1,0,.28]),1.2004),(np.array([-1,0,.28]),1.2004)]
special=[(np.eye(3)[axis]*sign,value)for axis,sign,value in planes]+special
for normal,offset in special:
    world=triData[:,:,:3][:,:,[0,2,1]].copy();world[:,:,2]*=-1
    distances=world@normal-offset
    ids=np.flatnonzero((distances.min(axis=1)<-1e-8)&(distances.max(axis=1)>1e-8))
    if not len(ids):continue
    out=[]
    for ti in ids:
        polygon=triData[ti];ds=distances[ti]
        halves=[[],[]]
        for k in range(3):
            v,w=polygon[k],polygon[(k+1)%3];dv,dw=ds[k],ds[(k+1)%3]
            halves[0 if dv>=0 else 1].append(v)
            if(dv>=0)!=(dw>=0):
                vv=v+(w-v)*(dv/(dv-dw));halves[0].append(vv);halves[1].append(vv)
        for half in halves:
            for j in range(1,len(half)-1):out.append([half[0],half[j],half[j+1]])
    keep=np.ones(len(triData),bool);keep[ids]=False;triData=np.concatenate((triData[keep],np.array(out,dtype=np.float32)))
print("PANEL_SEAMS_CUT",len(triData),flush=True)

for key,pts in guides.items():
    if "tail_inner"in key or"tail_outer"in key:continue
    a=np.array(pts);projection=[0,1]if key in("starex_windshield","starex_glass_tailgate")else[2,1]
    poly=hull23(a[:,projection]);mid=poly.mean(axis=0);poly=(poly-mid)*1.006+mid
    gp3=triData[:,:,:3][:,:,[0,2,1]].copy();gp3[:,:,2]*=-1
    centers=gp3.mean(axis=1);pr=gp3[:,:,projection]
    lo=poly.min(axis=0);hi=poly.max(axis=0)
    cand=(pr.max(axis=1)>=lo).all(axis=1)&(pr.min(axis=1)<=hi).all(axis=1)
    if key=="starex_windshield":cand&=(centers[:,2]>.65)&(centers[:,2]<1.55)&(centers[:,1]>1.2)
    elif key=="starex_glass_tailgate":cand&=(centers[:,2]<-2.03)&(centers[:,1]>1.19)
    else:cand&=centers[:,0]*(1 if"left"in key else-1)>.67
    ids=np.flatnonzero(cand);out=[];replace=[]
    edges=list(zip(poly,np.roll(poly,-1,axis=0)))
    for ti in ids:
        points=pr[ti]
        dist=np.array([((b[0]-aa[0])*(points[:,1]-aa[1])-(b[1]-aa[1])*(points[:,0]-aa[0]))for aa,b in edges])
        if (dist.min(axis=1)>=-1e-7).all()or(dist.max(axis=1)<-1e-7).any():continue
        polygon=[v.copy()for v in triData[ti]];outside=[]
        for aa,b in edges:
            if len(polygon)<3:break
            inner=[];outer=[]
            def distance(v):
                gg=np.array([v[0],v[2],-v[1]])[projection]
                return(b[0]-aa[0])*(gg[1]-aa[1])-(b[1]-aa[1])*(gg[0]-aa[0])
            for v,w in zip(polygon,polygon[1:]+polygon[:1]):
                dv,dw=distance(v),distance(w);iv=dv>=-1e-9;iw=dw>=-1e-9
                (inner if iv else outer).append(v)
                if iv!=iw:
                    t=dv/(dv-dw);cut=v+(w-v)*t;inner.append(cut);outer.append(cut)
            if len(outer)>=3:
                for j in range(1,len(outer)-1):outside.append([outer[0],outer[j],outer[j+1]])
            polygon=inner
        if len(polygon)>=3:
            for j in range(1,len(polygon)-1):outside.append([polygon[0],polygon[j],polygon[j+1]])
        if outside:replace.append(ti);out.extend(outside)
    if replace:
        keep=np.ones(len(triData),bool);keep[replace]=False
        triData=np.concatenate((triData[keep],np.array(out,dtype=np.float32)))
    print("APERTURE_CLIPPED",key,len(replace),len(triData),flush=True)
positions=np.round(triData[:,:,:3],7)
area=np.linalg.norm(np.cross(positions[:,1]-positions[:,0],positions[:,2]-positions[:,0]),axis=1)
triData=triData[area>1e-10]
p=triData[:,:,:3].reshape(-1,3);tuv=triData[:,:,3:5];sourceNormals=triData[:,:,5:8]
tris=np.arange(len(p),dtype=np.int32).reshape(-1,3)
g=p[:,[0,2,1]].copy();g[:,2]*=-1;c=g[tris].mean(axis=1);x,y,z=c.T;ax=abs(x)

sampleUV=tuv.mean(axis=1);ij=(sampleUV*np.array(im.size)).astype(int)%np.array(im.size)
rgb=rgba[ij[:,1],ij[:,0],:3]
guides=json.loads((R/"02_WORK/glass-guides23.json").read_text())
meta=json.loads((R/"02_WORK/baseline-meta23.json").read_text())
def hull(points):
    q=sorted(set(tuple(map(float,p)) for p in points))
    def cross(o,a,b):return (a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    lo=[];hi=[]
    for p in q:
        while len(lo)>1 and cross(lo[-2],lo[-1],p)<=0:lo.pop()
        lo.append(p)
    for p in reversed(q):
        while len(hi)>1 and cross(hi[-2],hi[-1],p)<=0:hi.pop()
        hi.append(p)
    return np.array(lo[:-1]+hi[:-1])
def inside(points,polygon,expand=1.0):
    poly=polygon.copy();mid=poly.mean(axis=0);poly=(poly-mid)*expand+mid
    hit=np.ones(len(points),bool)
    for a,b in zip(poly,np.roll(poly,-1,axis=0)):
        hit&=((b[0]-a[0])*(points[:,1]-a[1])-(b[1]-a[1])*(points[:,0]-a[0]))>=-1e-6
    return hit
names=np.full(len(tris),"body",dtype=object)
def mark(key,hit):names[hit]=key
# The source model's tyres are part of its single textured shell.
wheels=[]
for zz in (1.345,-1.465):
    cand=(ax>.70)&(y<.73)&(abs(z-zz)<.55)&(rgb.max(axis=1)<.30)
    best=(0,zz,.338)
    for wz in np.arange(zz-.20,zz+.201,.01):
        for wy in np.arange(.31,.381,.01):
            rr=np.hypot(z-wz,y-wy);score=np.count_nonzero(cand&(abs(rr-.338)<.025))
            if score>best[0]:best=(score,float(wz),float(wy))
    wheels.append([.81,best[2],best[1]])
for station in wheels:
    rr=np.hypot(z-station[2],y-station[1])
    hit=(ax>.68)&(rr<.365)&(y<.74)
    # Separate all four wheel islands, then reuse the actual left front island.
    side=np.where(x>0,"left","right")
    row="front" if station[2]>0 else "rear"
    for ss in ("left","right"):
        mark("wheel_"+row+"_"+ss,hit&(side==ss))
# Opaque source window triangles are removed from the paint mesh.
for key,pts in guides.items():
    if "tail_inner" in key or "tail_outer" in key:continue
    a=np.array(pts);short=key.replace("starex_","")
    if key=="starex_windshield":
        hit=inside(c[:,[0,1]],hull(a[:,[0,1]]),1.006)&(z>.65)&(z<1.55)&(y>1.20)
    elif key=="starex_glass_tailgate":
        hit=inside(c[:,[0,1]],hull(a[:,[0,1]]),1.006)&(z<-2.03)&(y>1.19)
    else:
        side=1 if "left" in key else -1
        hit=inside(c[:,[2,1]],hull(a[:,[2,1]]),1.006)&(x*side>.67)&(y>1.20)
    mark(short,hit)
# Panels share original vertices and therefore close with no repositioning/deformation.
free=names=="body"
mark("roof",free&(y>1.855)&(z<.72)&(z>-2.22))
free=names=="body"
hood=(z>1.43)&(y>1.00-.42*(z-1.72))&(ax<.80)&(y>1.13-.42*(z-1.72))
grille=(z>2.17)&(y>.84)&(y<1.12)&(ax<.56)
hood&=(ax+.28*z<1.2004)
mark("hood",free&(hood|grille))
free=names=="body"
mark("tailgate",free&(z<-2.155)&(ax<.74)&(y>.48))
for side,key in ((1,"front_left"),(-1,"front_right")):
    free=names=="body"
    # Door closes behind the front wheel arch, including its triangular quarter-light frame.
    hit=(x*side>.69)&(z>.26)&(z<1.415)&(y>.61)&(y<1.86)
    hit&=((z<1.20)|(y>1.14))
    mark("door_"+key,free&hit)
free=names=="body"
mark("door_sliding_right",free&(x<-.71)&(z>-.99)&(z<.225)&(y>.53)&(y<1.87))
for side,ss in ((1,"left"),(-1,"right")):
    # Mirrors include the original stems and separate reflecting faces.
    hit=(x*side>.90)&(z>.65)&(z<1.35)&(y>1.13)&(y<1.60)
    mark("mirror_front_"+ss,hit)
    gn=sourceNormals.mean(axis=1)[:,[0,2,1]];gn[:,2]*=-1
    mark("mirror_glass_front_"+ss,hit&(gn[:,2]<-.55)&(z<1.22))
    free=np.isin(names,["body","hood"])
    lamp=(x*side>.50)&(ax<.89)&(y>.88)&(y<1.15)&(z>1.98)
    mark("lamp_front_"+ss,free&lamp)
    fog=((x-side*.62)**2/.105**2+(y-.61)**2/.115**2<1)&(z>2.10)
    mark("fog_glass_"+ss,(names=="body")&fog)
    tail=(z<-2.10)&(y>.87)&(y<1.18)&(ax>.45)
    mark("glass_tail_outer_"+ss,tail&(x*side>.74))
    mark("glass_tail_inner_"+ss,tail&(x*side>.44)&(x*side<=.74))
# Front and rear original wiper triangles: retain texture, parent rear to tailgate.
dark=rgb.max(axis=1)<.20
mark("wipers",(names=="windshield")&dark&(y<1.39)&(z>1.23))
mark("tailgate",(names=="glass_tailgate")&dark&(y<1.57)&(y>1.32))
out={}
for key in sorted(set(names)):
    ids=np.flatnonzero(names==key);t=tris[ids]
    vi,ix=np.unique(t,return_inverse=True)
    mesh=bpy.data.meshes.new("Original FBX / "+key)
    pv,iv=np.unique(np.round(p[vi],7),axis=0,return_inverse=True)
    mesh.from_pydata(pv.tolist(),[],iv[ix].reshape(-1,3).tolist());mesh.update()
    layer=mesh.uv_layers.new(name="UVMap")
    layer.data.foreach_set("uv",tuv[ids].ravel())
    for poly in mesh.polygons:poly.use_smooth=True
    mesh.normals_split_custom_set(sourceNormals[ids].reshape(-1,3).tolist())
    ob=bpy.data.objects.new("scan23_"+key,mesh);bpy.context.scene.collection.objects.link(ob)
    ob["scan23_part"]=key;ob["original_fbx_uv"]=True
    ob.data.materials.append(obj.data.materials[0])
    out[key]={"triangles":len(ids),"min":c[ids].min(axis=0).tolist(),"max":c[ids].max(axis=0).tolist()}
bpy.data.objects.remove(obj,do_unlink=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(R/"02_WORK/source-partition23.blend"),compress=True)
report={"method":"Actual supplied FBX triangles and original UV; affine metre calibration, Blender collapse decimation, semantic part separation","rawTriangles":1888151,"triangles":len(tris),"scale":[float(sx),float(sy),float(sz)],"wheelStations":wheels,"parts":out}
(R/"03_REVIEW/partition23.json").write_text(json.dumps(report,indent=2))
print("PARTITION23",json.dumps(report),flush=True)
