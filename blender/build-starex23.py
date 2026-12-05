
import bpy,json,math,sys,numpy as np,hashlib,shutil
from pathlib import Path
from mathutils import Vector,Matrix
from base64 import b64encode
from array import array
R=Path(sys.argv[sys.argv.index("--work-dir")+1]);G=Path(__file__).resolve().parents[1];O=R/"02_WORK/EXPORT";O.mkdir(exist_ok=True)
T=O/"textures";T.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(R/"02_WORK/source-partition23.blend"))
scan=list(bpy.context.scene.objects)
lib={"__name__":"starex_lib","__file__":str(R/"00_INPUTS/LIB/build-assets.py")}
for f in ("build-assets.py","vehicle-exterior.py","starex-exterior.py","starex-cabin.py"):
    exec(compile((R/"00_INPUTS/LIB"/f).read_text(encoding="utf8"),f,"exec"),lib)
lib["fit_starex_scan"]=lambda:None
exec(compile((R/"00_INPUTS/LIB/starex-refine18.py").read_text(encoding="utf8"),"starex-refine18.py","exec"),lib)
assets=lib["ASSETS"];bp=lib["blender_point"];gp=lib["game_point"]
meta=json.loads((R/"02_WORK/baseline-meta23.json").read_text())
partition=json.loads((R/"03_REVIEW/partition23.json").read_text())
partition["wheelStations"]=[[.81,.338,1.435],[.81,.338,-1.315]]
partition["wheelStationMethod"]="Measured on the original calibrated tyre circles before panel seam subdivision"
# Photographic component atlas, sampled only for markings and material grain.
N=2048;atlas=np.ones((N,N,4),np.float32);atlas[:,:,:3]=.12
spec=[
("selector",26,(380,400,837,766)),("cluster",22,(183,279,1095,584)),("climate",24,(300,286,855,616)),
("switches",24,(290,135,864,293)),("radio",23,(437,432,833,577)),
("clock",25,(561,287,785,663)),("doorswitch",18,(528,407,970,658)),
("underdash",19,(406,439,787,606)),("seatlabel",15,(721,705,903,939)),
("battery",34,(945,366,1055,420)),("coolant",34,(1100,296,1177,314)),
("wood",24,(206,455,218,590)),("release",19,(387,628,544,700))]
tiles={}
for k,(label,no,(x0,y0,x1,y1)) in enumerate(spec):
    im=bpy.data.images.load(str(R/f"00_INPUTS/PHOTOS/43906_{no}_img.jpg"),check_existing=True)
    pix=np.empty(im.size[0]*im.size[1]*4,np.float32);im.pixels.foreach_get(pix);pix=pix.reshape(im.size[1],im.size[0],4)[::-1]
    crop=pix[y0:y1,x0:x1]
    # 4x4 atlas, inset 4 pixels prevents neighbouring tile mip bleed.
    col=k%4;row=k//4;xx=col*512+4;yy=N-(row+1)*512+4;size=504
    yi=np.minimum((np.arange(size)*len(crop)/size).astype(int),len(crop)-1)
    xi=np.minimum((np.arange(size)*crop.shape[1]/size).astype(int),crop.shape[1]-1)
    atlas[yy:yy+size,xx:xx+size]=crop[yi[:,None],xi[None,:]][::-1]
    # Extend colour across the gutter.
    atlas[yy-4:yy,xx:xx+size]=atlas[yy:yy+1,xx:xx+size]
    atlas[yy+size:yy+size+4,xx:xx+size]=atlas[yy+size-1:yy+size,xx:xx+size]
    tiles[label]=[(xx+1)/N,(yy+1)/N,(xx+size-1)/N,(yy+size-1)/N]
im=bpy.data.images.new("Starex photo component atlas23",width=N,height=N)
im.pixels.foreach_set(atlas.ravel());im.filepath_raw=str(T/"starex-cabin23.png");im.file_format="PNG";im.save()
lib["ATLAS_TILES"]=tiles;lib["Matrix"]=Matrix
exec(compile((G/"blender/starex-detail23.py").read_text(encoding="utf8"),"detail23.py","exec"),lib)
# Establish the same semantic part names consumed by the existing interaction system.
for key,value in meta.items():
    name=lib["vp"](key.replace("starex_",""),tuple(value["origin"]),anchors=value.get("anchors"))
    assets[name]["source"]={"kind":"supplied FBX geometry and original UV" if key not in ("starex_dashboard","starex_seats","starex_engine") else "photograph-detailed Blender geometry","sourceSHA256":"9137f78c12ede2d062a0d2a3aa980ac55002027b6af7d5ab1cd09867caaa7ae4","model":"first-generation facelift Starex SVX","references":"43906_1_img.jpg through 43906_41_img.jpg"}
# Cabin functions allocate their own editable collections.
for key in list(assets):
    if key in ("starex_seats","starex_floor","starex_center_tray","starex_dashboard","starex_glove_box","starex_ceiling_fittings","starex_rearview_glass","starex_engine") or "jump_seat" in key:
        bpy.data.collections.remove(assets[key]["collection"]);del assets[key]
lib["seats_and_trim"]();lib["dashboard"]();lib["roof_fittings"]()
lib["detail_cabin23"]();lib["fascia23"]();lib["door_cards23"]();lib["engine23"]()
assets["starex_body"]["dimensions"]={"length":4.710,"bodyWidth":1.82,"height":1.985,"wheelbase":partition["wheelStations"][0][2]-partition["wheelStations"][1][2]}
assets["starex_body"]["scan23"]={k:partition[k]for k in ("method","rawTriangles","triangles","scale","wheelStations")}
assets["starex_seats"]["layout18"]={"capacity":12,"rows":[3,3,3,3],"aisleJumpSeats":2}
# Glass remains a separate breakable transparent shell. Its source triangles are not left in paint.
base=next(i for i in bpy.data.images if "basecolor" in i.name.lower())
basepix=np.empty(base.size[0]*base.size[1]*4,np.float32);base.pixels.foreach_get(basepix);basepix=basepix.reshape(base.size[1],base.size[0],4)
for obj in scan:
    key=obj.get("scan23_part")
    if not key:continue
    if key.startswith("wheel_"):

        center=np.array(partition["wheelStations"][0 if "front"in key else 1])
        center[0]*=1 if key.endswith("left")else -1
        allp=np.array([gp(v.co)for v in obj.data.vertices]);centroid=np.array([allp[list(face.vertices)].mean(axis=0)for face in obj.data.polygons])
        wheelRadius=np.hypot(centroid[:,1]-center[1],centroid[:,2]-center[2])
        def subset23(source,faces,label):
            data=source.data;vi=sorted(set(v for face in faces for v in face.vertices));look={v:i for i,v in enumerate(vi)}
            me=bpy.data.meshes.new(label);me.from_pydata([tuple(data.vertices[v].co)for v in vi],[],[[look[v]for v in face.vertices]for face in faces]);me.update()
            me.uv_layers.new(name="UVMap").data.foreach_set("uv",[q for face in faces for li in face.loop_indices for q in data.uv_layers.active.data[li].uv])
            me.normals_split_custom_set([tuple(data.corner_normals[li].vector)for face in faces for li in face.loop_indices])
            for face in me.polygons:face.use_smooth=True
            return me
        stationary=[face for face,radius in zip(obj.data.polygons,wheelRadius)if radius>.350]
        moving=[face for face,radius in zip(obj.data.polygons,wheelRadius)if radius<=.350]
        if stationary:
            me=subset23(obj,stationary,"Retained original FBX arch");ob=bpy.data.objects.new("Retained original FBX arch "+key,me);assets["starex_body"]["collection"].objects.link(ob)
            assets["starex_body"]["records"].append((ob,"carScan23",(1,0,0),None));ob["native_uv23"]=True
        if key!="wheel_front_left":bpy.data.objects.remove(obj,do_unlink=True);continue
        obj.data=subset23(obj,moving,"Original tyre without fender")

        center=np.array(partition["wheelStations"][0]);verts=np.array([gp(v.co)for v in obj.data.vertices])
        cent=np.array([verts[list(p.vertices)].mean(axis=0)for p in obj.data.polygons])
        rad=np.hypot(cent[:,1]-center[1],cent[:,2]-center[2])
        for target,select in (("tire",rad>.235),("hub",rad<=.235)):
            ids=np.flatnonzero(select);polys=[obj.data.polygons[int(i)]for i in ids]
            vi=sorted(set(v for poly in polys for v in poly.vertices));lookup={v:i for i,v in enumerate(vi)}
            vs=verts[vi]-center
            me=bpy.data.meshes.new("Actual FBX "+target);me.from_pydata([bp(v)for v in vs],[],[[lookup[v]for v in poly.vertices]for poly in polys]);me.update()
            uv=me.uv_layers.new(name="UVMap");uv.data.foreach_set("uv",[q for p in polys for li in p.loop_indices for q in obj.data.uv_layers.active.data[li].uv])
            ob=bpy.data.objects.new("Original FBX five spoke "+target,me);assets["starex_"+target]["collection"].objects.link(ob)
            for poly in me.polygons:poly.use_smooth=True
            assets["starex_"+target]["records"].append((ob,"carScan23",(0,0,0),None));ob["native_uv23"]=True;ob["local23"]=True
        bpy.data.objects.remove(obj,do_unlink=True);continue
    name="starex_"+key
    if name not in assets:lib["vp"](key)
    for co in list(obj.users_collection):co.objects.unlink(obj)
    assets[name]["collection"].objects.link(obj)
    glass=(key=="windshield" or (key.startswith("glass_")and "tail_outer"not in key and"tail_inner"not in key))
    slot="carGlass" if glass else ("carMetal" if key.startswith("mirror_glass") else"carScan23")
    color=lib["GLASS"] if glass else ((.7,.77,.74)if slot=="carMetal"else(1,0,0))
    assets[name]["records"].append((obj,slot,color,None))
    obj["native_uv23"]=not glass

# Smooth physical rubber seals cover the exact aperture cut, each on its correct parent.
from mathutils.kdtree import KDTree
def hull2(points):
    q=sorted(set(tuple(map(float,p))for p in points))
    cross=lambda o,a,b:(a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0])
    lo=[];hi=[]
    for pt in q:
        while len(lo)>1 and cross(lo[-2],lo[-1],pt)<=0:lo.pop()
        lo.append(pt)
    for pt in reversed(q):
        while len(hi)>1 and cross(hi[-2],hi[-1],pt)<=0:hi.pop()
        hi.append(pt)
    return lo[:-1]+hi[:-1]
for key,points in json.loads((R/"02_WORK/glass-guides23.json").read_text()).items():
    if "tail_outer"in key or"tail_inner"in key:continue
    source=assets[key]["records"][0][0];coords=[gp(v.co)for v in source.data.vertices]
    axis=[0,1]if key in("starex_windshield","starex_glass_tailgate")else[2,1]
    kd=KDTree(len(coords))
    for i,point in enumerate(coords):kd.insert((point[axis[0]],point[axis[1]],0),i)
    kd.balance();loop=hull2([(p[axis[0]],p[axis[1]])for p in points]);seal=[]
    for pp in loop:
        _,idx,_=kd.find((pp[0],pp[1],0));nearest=list(coords[idx])
        nearest[axis[0]]=pp[0];nearest[axis[1]]=pp[1]
        if axis==[2,1]:nearest[0]+= .002*(1 if"left"in key else-1)
        else:nearest[2]+=.002*(1 if key=="starex_windshield"else-1)
        seal.append(tuple(nearest))
    parent="starex_windscreen_frame"
    for suffix in("front_left","front_right","sliding_right"):
        if key=="starex_glass_"+suffix:parent="starex_door_"+suffix
    if key=="starex_glass_tailgate":parent="starex_tailgate"
    lib["_cord"](parent,"plain","Continuous rounded aperture weatherstrip "+key,seal,.006,lib["BLACK"],closed=True,sides=7)
# Real opaque lamp back cups preserve existing breakable-lens fixture identities.

for side,ss in((1,"left"),(-1,"right")):
    for prefix,lens in(
      ("lamp_socket_front_","lamp_front_"),("fog_socket_","fog_glass_"),
      ("socket_tail_outer_","glass_tail_outer_"),("socket_tail_inner_","glass_tail_inner_")):
        source=assets["starex_"+lens+ss]["records"][0][0]
        me=source.data.copy()
        center=sum((v.co for v in me.vertices),Vector())/len(me.vertices)
        inward=Vector(bp((0,0,-.008 if prefix in("lamp_socket_front_","fog_socket_")else .008)))
        for vertex in me.vertices:vertex.co=center+(vertex.co-center)*.985+inward
        ob=bpy.data.objects.new("Recessed original FBX lamp backing",me)
        assets["starex_"+prefix+ss]["collection"].objects.link(ob)
        assets["starex_"+prefix+ss]["records"].append((ob,"plain",lib["BLACK"],None))
# Fit the photographed internal assemblies below this FBX's lower bonnet profile.
for ob,*_ in assets["starex_engine"]["records"]:
    ob.data.transform(Matrix.Diagonal((-.90,1,1,1)))
    ob.data.flip_normals()
    if ob.get("photograph") and ob.data.uv_layers.active:
        u0,v0,u1,v1=tiles[ob["photograph"]]
        for loop in ob.data.uv_layers.active.data:loop.uv.x=u0+u1-loop.uv.x
    ob.data.transform(Matrix.Translation(bp((0,-.125,0))))
for ob,slot,*_ in assets["starex_hood"]["records"]:
    if slot!="carScan23":ob.data.transform(Matrix.Translation(bp((0,-.110,0))))


# The scanned moving sheet has a real silver inner skin and closed cut edges.
for key in("hood","tailgate","door_front_left","door_front_right","door_sliding_right"):
    source=next(r[0]for r in assets["starex_"+key]["records"]if r[1]=="carScan23")
    data=source.data;data.update()
    coords=[v.co.copy()for v in data.vertices];inset=[v.co-v.normal*.005 for v in data.vertices];n=len(coords)
    uses={};edgePairs={}
    for face in data.polygons:
        for a,b in zip(face.vertices,tuple(face.vertices[1:])+(face.vertices[0],)):
            edge=tuple(sorted((a,b)));uses[edge]=uses.get(edge,0)+1;edgePairs[edge]=(a,b)
    faces=[tuple(n+i for i in reversed(face.vertices))for face in data.polygons]
    faces.extend((a,b,b+n,a+n)for edge,(a,b)in edgePairs.items()if uses[edge]==1)
    me=bpy.data.meshes.new("Closed inner panel "+key);me.from_pydata([tuple(v)for v in coords+inset],[],faces);me.update()
    for face in me.polygons:face.use_smooth=True
    ob=bpy.data.objects.new("Pressed silver inner panel and clean folded seam "+key,me);assets["starex_"+key]["collection"].objects.link(ob)
    assets["starex_"+key]["records"].append((ob,"carBay",lib["rgb"](0x89938d),None))

# Use actual measured source wheel positions in both runtime and native assembly.
assets["starex_body"]["anchors"].update({"wheel_front_left":partition["wheelStations"][0],"wheel_rear_left":partition["wheelStations"][1]})
# One shared green plate design: same size and lettering as Sonata.
assets["starex_body"]["anchors"]["plate_front"]=[0,.455,2.357]
assets["starex_tailgate"]["anchors"]["plate"]=[0,.690-assets["starex_tailgate"]["vehicle"]["at"][1],-2.365-assets["starex_tailgate"]["vehicle"]["at"][2]]
# Minimal operating lock tabs preserve the existing pane access interaction.
lib["_pill"]("starex_lock","plain","Black window sill operating lock",(0,.016,0),.016,.047,.016,lib["BLACK"],"y",.4)
assets["starex_lock"]["anchors"]={"touch":[0,.024,0],"normal":[0,1,0]}
# Continuous native texture mapping for curved real wood panels.
for name,group in assets.items():
    for i,(ob,slot,color,uvfunc) in enumerate(group["records"]):
        if ob.name.startswith("Cabin rubber floor mat"):slot="plain"
        if ob.name.startswith("Sculpted perforated front door liner"):uvfunc=lambda p:(16+p[1],p[2])
        if slot=="carWood":slot="carWood23";color=(1,1,1)
        if slot=="carWood23":
            u0,v0,u1,v1=tiles["wood"]
            uvfunc=lambda p,a=u0,b=v0,c=u1,d=v1:(a+(c-a)*(.5+.49*math.sin(p[0]*4+p[2]*3)),b+(d-b)*(.5+.49*math.sin(p[1]*3)))
            color=(1,1,1)
        group["records"][i]=(ob,slot,color,uvfunc)
# Export image maps without changing the original 4k base colour.
fbm=next((R/"00_INPUTS/FBX").glob("*.fbm"))
shutil.copyfile(fbm/"스타렉스_basecolor.jpg",T/"starex-source23-base.jpg")
for kind in ("normal","roughness","metallic"):
    image=bpy.data.images.load(str(fbm/f"스타렉스_{kind}.jpg"),check_existing=True)
    image.scale(2048,2048)
    if kind=="normal":
        image.filepath_raw=str(T/"starex-source23-normal.png");image.file_format="PNG";image.save()
    else:
        a=np.empty(2048*2048*4,np.float32);image.pixels.foreach_get(a)
        if kind=="roughness":rough=a.reshape(2048,2048,4)[:,:,0].copy()
        else:metal=a.reshape(2048,2048,4)[:,:,0].copy()
rm=np.ones((2048,2048,4),np.float32);rm[:,:,0]=rough;rm[:,:,1]=metal;rm[:,:,2]=0
rmi=bpy.data.images.new("Starex roughness and metallic23",width=2048,height=2048);rmi.colorspace_settings.name="Non-Color";rmi.pixels.foreach_set(rm.ravel());rmi.filepath_raw=str(T/"starex-source23-rm.png");rmi.file_format="PNG";rmi.save()
# Native Principled materials and per-corner UV/colour are also the source of runtime data.
mats={}
def finish(slot):
    if slot in mats:return mats[slot]
    mat=bpy.data.materials.new("Starex23 "+slot);mat.use_nodes=True;n=mat.node_tree.nodes;links=mat.node_tree.links;p=n.get("Principled BSDF")
    p.inputs["Roughness"].default_value={"carScan23":.32,"carMetal":.24,"carGlass":.12,"carWood23":.27,"carLeather":.46,"carTire":.87}.get(slot,.65)
    if slot=="carScan23":
        tex=n.new("ShaderNodeTexImage");tex.image=base;links.new(tex.outputs["Color"],p.inputs["Base Color"])
        normal=n.new("ShaderNodeTexImage");normal.image=bpy.data.images.load(str(fbm/"스타렉스_normal.jpg"),check_existing=True);normal.image.colorspace_settings.name="Non-Color"
        bump=n.new("ShaderNodeNormalMap");bump.inputs["Strength"].default_value=.22;links.new(normal.outputs["Color"],bump.inputs["Color"]);links.new(bump.outputs["Normal"],p.inputs["Normal"])
        for kind,socket in (("roughness","Roughness"),("metallic","Metallic")):
            tx=n.new("ShaderNodeTexImage");tx.image=bpy.data.images.load(str(fbm/f"스타렉스_{kind}.jpg"),check_existing=True);tx.image.colorspace_settings.name="Non-Color";links.new(tx.outputs["Color"],p.inputs[socket])
    elif slot in ("carPhoto23","carWood23"):
        tx=n.new("ShaderNodeTexImage");tx.image=im;links.new(tx.outputs["Color"],p.inputs["Base Color"])
    else:
        at=n.new("ShaderNodeVertexColor");at.layer_name="Starex23 finish";links.new(at.outputs["Color"],p.inputs["Base Color"])
        if slot=="carMetal":p.inputs["Metallic"].default_value=.7
        if slot=="carGlass":
            p.inputs["Alpha"].default_value=.22;p.inputs["Transmission Weight"].default_value=.60
            mat.surface_render_method="DITHERED"
    mats[slot]=mat;return mat
def linear(c):return c/12.92 if c<=.04045 else((c+.055)/1.055)**2.4
for name,group in assets.items():
    origin=Vector(group["vehicle"]["at"])
    for ob,slot,color,uvfunc in group["records"]:
        data=ob.data
        if not ob.get("local23"):
            data.transform(Matrix.Translation(bp(-origin)))
        data.materials.clear();data.materials.append(finish(slot))
        ob["game_asset"]=name;ob["material_slot"]=slot;ob["part_origin"]=list(origin)
        attr=data.color_attributes.new(name="Starex23 finish",type="FLOAT_COLOR",domain="POINT")
        vals=[]
        for vertex in data.vertices:
            pp=tuple(Vector(gp(vertex.co))+origin);c=color(pp)if callable(color)else color
            if slot=="carScan23":c=(1,1,1)
            vals.extend((*map(linear,c),1))
        attr.data.foreach_set("color",vals)
        if uvfunc:
            if not data.uv_layers.active:data.uv_layers.new(name="UVMap")
            values=[]
            for loop in data.loops:values.extend(uvfunc(tuple(Vector(gp(data.vertices[loop.vertex_index].co))+origin)))
            data.uv_layers.active.data.foreach_set("uv",values)
        ob.parent=None;ob.location=bp(origin)
# Export indexed runtime geometry; UVs are read from authored loops, never reconstructed on source FBX.
definitions={};deps=bpy.context.evaluated_depsgraph_get()
for name,group in assets.items():
    merged={};surfaces=[];origin=Vector(group["vehicle"]["at"])
    for ob,slot,color,uvfunc in group["records"]:
        data=ob.data;data.calc_loop_triangles();uv=data.uv_layers.active
        target=merged.setdefault(slot,{"v":[],"i":[]});lookup={};first=len(target["i"])
        for tr in data.loop_triangles:
            for li in tr.loops:
                loop=data.loops[li];pp=gp(data.vertices[loop.vertex_index].co);normal=gp(data.corner_normals[li].vector)
                tex=tuple(uv.data[li].uv)if uv else(pp[0]*3+.5,pp[2]*3+.5)
                c=color(tuple(Vector(pp)+origin))if callable(color)else color
                if slot=="carScan23":
                    u,v=tex;ij=(int(u*base.size[0])%base.size[0],int(v*base.size[1])%base.size[1]);bc=basepix[ij[1],ij[0],:3]
                    paint=float(bc.min()>.36 and bc.max()-bc.min()<.16 and pp[1]+origin[1]>.73)
                    c=(paint,0,0)
                values=tuple(round(float(v),6)for v in(*pp,*normal,*tex,*c))
                if values not in lookup:lookup[values]=len(target["v"])//11;target["v"].extend(values)
                target["i"].append(lookup[values])
        surfaces.append({"name":ob.name,"slot":slot,"first":first,"count":len(target["i"])-first})
    parts=[]
    for slot,buf in merged.items():parts.append({"slot":slot,"vertices":b64encode(array("f",buf["v"]).tobytes()).decode(),"indices":b64encode(array("I",buf["i"]).tobytes()).decode()})
    d={"origin":list(origin),"parts":parts,"surfaces":surfaces,"source":group["source"]}
    for field in ("anchors","dimensions","layout18","scan23"):
        if field in group:d[field]=group[field]
    definitions[name]=d
(O/"starex-models.js").write_text('"use strict";\n// Actual supplied FBX + photograph-detailed Blender components. build-starex23.py\nObject.assign(globalThis.ValleyBlenderModels,'+json.dumps(definitions,separators=(",",":"))+');\n',encoding="utf8")
(O/"starex-surface23.json").write_text(json.dumps({"version":23,"atlas":tiles,"source":definitions["starex_body"]["source"],"scan":partition,"nativeComponents":{k:[r[0].name for r in v["records"]]for k,v in assets.items()}},indent=2),encoding="utf8")
print("RUNTIME_EXPORTED",len(definitions),flush=True)
# Native source remains editable, with a real hierarchy and opening animation.
root=bpy.data.objects.new("Starex23 supplied FBX assembly",None);bpy.context.scene.collection.objects.link(root);nodes={}
parents={"starex_glass_front_left":"starex_door_front_left","starex_glass_front_right":"starex_door_front_right","starex_glass_sliding_right":"starex_door_sliding_right","starex_glass_tailgate":"starex_tailgate"}
for ss in("left","right"):
    for prefix in("mirror_front_","mirror_glass_front_"):parents["starex_"+prefix+ss]="starex_door_front_"+ss
    for prefix in("socket_tail_inner_","glass_tail_inner_"):parents["starex_"+prefix+ss]="starex_tailgate"
for row in(1,2):
    for suffix in("_back","_leg"):parents["starex_jump_seat_"+str(row)+suffix]="starex_jump_seat_"+str(row)
for name,group in assets.items():
    if name in("starex_tire","starex_hub","starex_lock"):continue
    node=bpy.data.objects.new(name,None);group["collection"].objects.link(node);nodes[name]=node
for name,node in nodes.items():
    group=assets[name];parent=parents.get(name);node.parent=nodes.get(parent,root)
    o=Vector(group["vehicle"]["at"]);po=Vector(assets[parent]["vehicle"]["at"])if parent else Vector((0,0,0))
    node.location=bp(o-po)
    for ob,_,_,_ in group["records"]:ob.parent=node;ob.location=(0,0,0)
for side in(-1,1):
    for station in partition["wheelStations"]:
        node=bpy.data.objects.new("Actual FBX wheel",None);bpy.context.scene.collection.objects.link(node);node.parent=root
        node.location=bp((side*.81,station[1],station[2]));node.rotation_euler.z=math.pi if side<0 else 0
        for key in("tire","hub"):
            for ob,*_ in assets["starex_"+key]["records"]:
                copy=ob.copy();copy.data=ob.data.copy();copy.parent=node;copy.location=(0,0,0);bpy.context.scene.collection.objects.link(copy)
for key in("tire","hub","lock"):
    for ob,*_ in assets["starex_"+key]["records"]:ob.hide_render=True;ob.hide_set(True)
# Native green registration: same Sonata dimensions, colours and text.
font=bpy.data.fonts.load("C:/Windows/Fonts/malgun.ttf",check_existing=True)
for front in(True,False):
    parent=nodes["starex_body"]if front else nodes["starex_tailgate"];coord=assets["starex_body"]["anchors"]["plate_front"]if front else tuple(Vector(assets["starex_tailgate"]["anchors"]["plate"])+Vector(assets["starex_tailgate"]["vehicle"]["at"]))
    name=lib["vp"]("registration23_"+str(front),tuple(assets["starex_body"if front else"starex_tailgate"]["vehicle"]["at"]))
    lib["_pill"](name,"plain","Sonata green registration backing",coord,.342,.171,.005,lib["rgb"](0x467651),"z",.2)
    for text,dy,size in(("대전00",.027,.032),("가 0000",-.046,.055)):
        lib["_letter"](name,"carLens",text,(coord[0],coord[1]+dy,coord[2]+(.006 if front else-.006)),size,lib["rgb"](0xf0edd6),right=(1 if front else-1,0,0),font=font,rise=0)
    for ob,slot,color,uv in assets[name]["records"]:
        mat=bpy.data.materials.new("Sonata green registration finish");mat.use_nodes=True;mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value=(*map(linear,color),1);mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value=.45;ob.data.materials.clear();ob.data.materials.append(mat)
        ob.parent=parent;ob.location=bp(-Vector(assets[name]["vehicle"]["at"]))
        # Helper geometry is authored globally, relative offset above makes it fit the same parent.
for key,axis,value in(("door_front_left",2,-1.22),("door_front_right",2,1.22),("hood",0,-1.75),("tailgate",0,1.42),("glove_box",0,-1.02),("center_tray",0,-1.2)):
    node=nodes["starex_"+key];node.keyframe_insert(data_path="rotation_euler",index=axis,frame=1);node.rotation_euler[axis]=value;node.keyframe_insert(data_path="rotation_euler",index=axis,frame=70)
sl=nodes["starex_door_sliding_right"];sl.keyframe_insert(data_path="location",frame=1);sl.location+=Vector(bp((-.10,0,-.95)));sl.keyframe_insert(data_path="location",frame=70)
for row in(1,2):
    key="starex_jump_seat_"+str(row);node=nodes[key]
    for fr,a in((1,0),(30,0),(70,math.pi/2)):node.rotation_euler.y=a;node.keyframe_insert(data_path="rotation_euler",index=1,frame=fr)
    for suffix in("_back","_leg"):
        node=nodes[key+suffix]
        for fr,a in((1,0),(30,math.pi/2),(70,math.pi/2)):node.rotation_euler.x=a;node.keyframe_insert(data_path="rotation_euler",index=0,frame=fr)
scene=bpy.context.scene;scene.frame_set(1);scene.unit_settings.system="METRIC"
scene.timeline_markers.new("Closed",frame=1);scene.timeline_markers.new("Open and aisle seats folded",frame=70)
for unused in list(bpy.data.images):
    if unused.users==0:bpy.data.images.remove(unused)
bpy.ops.file.pack_all();bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(O/"starex.blend"),compress=True)
# Exclude helper library wheel meshes and cameras from the interchange assembly.
bpy.ops.object.select_all(action="DESELECT")
for ob in scene.objects:
    p=ob
    while p and p!=root:p=p.parent
    if p==root:ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(O/"starex.fbx"),use_selection=True,bake_anim=False,axis_forward="-Z",axis_up="Y",add_leaf_bones=False,path_mode="COPY",embed_textures=True)
print("BUILD23_COMPLETE",flush=True)
