"""Blender-authored summer broadleaf trees and worn path ends from the user's May 2026 footage.
Run Blender --background --python blender/reference-forest.py.
Source clips remain on the user's drive; packed source stills and UV materials are kept in reference-forest.blend.
For a portable rebuild, add -- --packed-references to read the bundled stills.
"""
import json,math,struct,zlib,hashlib,sys
from pathlib import Path
from base64 import b64encode
import bpy,numpy as np
ROOT=Path(__file__).resolve().parents[1]
ns={"__name__":"forest_library","__file__":str(ROOT/"blender/build-assets.py")}
exec(compile((ROOT/"blender/build-assets.py").read_text(encoding="utf8"),ns["__file__"],"exec"),ns)
globals().update({key:ns[key] for key in ["ASSETS","asset","mesh","tube","rows_mesh","rgb","game_point","material","export_models","tau","sin","cos","Random"]})
OUT=ROOT/"assets/reference-terrain";OUT.mkdir(parents=True,exist_ok=True)
SOURCE=ROOT/"tmp/terrain-reference"
bpy.ops.wm.read_factory_settings(use_empty=True)
def image_array(path,oriented=False):
    if path.is_file() and "--packed-references" not in sys.argv:
        image=bpy.data.images.load(str(path),check_existing=True)
    else:
        with bpy.data.libraries.load(str(ROOT/"blender/reference-forest.blend"),link=False) as (available,loaded):
            loaded.images=[name for name in available.images if name==path.name]
        if not loaded.images:raise FileNotFoundError(f"Missing photographed source: {path}")
        image=loaded.images[0]
    image.use_fake_user=True;image.pack()
    pixels=np.empty(image.size[0]*image.size[1]*4,dtype=np.float32);image.pixels.foreach_get(pixels)
    pixels=pixels.reshape(image.size[1],image.size[0],4)[::-1].copy()
    if oriented:pixels=np.rot90(pixels,-1)
    return pixels
def sample(a,quad,w=512,h=512):
    grid=np.linspace(0,1,w,dtype=np.float32);v=np.linspace(0,1,h,dtype=np.float32)[:,None]
    top=np.array(quad[0])[None,:]*(1-grid[:,None])+np.array(quad[1])[None,:]*grid[:,None]
    bottom=np.array(quad[3])[None,:]*(1-grid[:,None])+np.array(quad[2])[None,:]*grid[:,None]
    p=top[None,:,:]*(1-v[:,:,None])+bottom[None,:,:]*v[:,:,None]
    x=np.clip(p[:,:,0],0,a.shape[1]-2);y=np.clip(p[:,:,1],0,a.shape[0]-2)
    ix=x.astype(int);iy=y.astype(int);u=(x-ix)[:,:,None];t=(y-iy)[:,:,None]
    return (a[iy,ix]*(1-u)+a[iy,ix+1]*u)*(1-t)+(a[iy+1,ix]*(1-u)+a[iy+1,ix+1]*u)*t
def crop(a,rect,w=512,h=512):
    x0,y0,x1,y1=rect
    return sample(a,[(x0,y0),(x1,y0),(x1,y1),(x0,y1)],w,h)
def repeatable(a):
    # Preserve photographed detail while making only a narrow wrap strip periodic.
    a=a.copy();n=28
    for axis in [0,1]:
        a=np.swapaxes(a,axis,0)
        for i in range(n):
            t=(1-i/n)*.5;front=a[i].copy();back=a[-1-i].copy()
            a[i]=front*(1-t)+back*t;a[-1-i]=back*(1-t)+front*t
        a=np.swapaxes(a,axis,0)
    a[:,:,-1]=1
    return a
def png(path,a):
    h,w=a.shape[:2];data=np.clip(np.rint(a*255),0,255).astype(np.uint8)
    channels=data.shape[2]
    def chunk(t,b):return struct.pack(">I",len(b))+t+b+struct.pack(">I",zlib.crc32(t+b))
    rows=b"".join(b"\0"+row.tobytes() for row in data)
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",w,h,8,6 if channels==4 else 2,0,0,0))+chunk(b"IDAT",zlib.compress(rows,9))+chunk(b"IEND",b""))
photo=image_array(Path("C:/Users/jupit/AppData/Local/Temp/codex-clipboard-5b44b0ce-e8a6-4e55-9681-959f8668b3a1.jpg"),True)
trail=image_array(SOURCE/"171306-44.0s.png");bark_source=image_array(SOURCE/"170942-71.9s.png")
ph,pw=photo.shape[:2]
gravel=repeatable(sample(trail,[(1000,850),(1400,835),(1550,1075),(960,1075)]))
granite=repeatable(crop(photo,(pw*.55,ph*.91,pw*.60,ph*.94)))
floor=repeatable(crop(image_array(SOURCE/"170942-27.7s.png"),(1430,700,1870,990)))
bark=repeatable(np.tile(sample(bark_source,[(985,180),(1055,175),(1200,1040),(1145,1045)],128,512),(1,4,1)))
tiles=[gravel,granite,floor,bark]
for name,a in zip(["Gravel","Granite","ForestFloor","Bark"],tiles):png(OUT/(name+".png"),a)
atlas=np.concatenate([np.concatenate(tiles[:2],axis=1),np.concatenate(tiles[2:],axis=1)])
png(OUT/"GroundAtlas.png",atlas)
leaf=crop(photo,(pw*.73,ph*.035,pw*.995,ph*.40),1024,512)
yy,xx=np.mgrid[:512,:1024];u=(xx/1023-.5)*2;v=(yy/511-.5)*2
radius=np.sqrt((u*.92)**2+(v*.84)**2)
edge=np.clip((1.02+.07*np.sin(xx*.045+np.sin(yy*.031)*1.7)-radius)*18,0,1)
green=(leaf[:,:,1]>leaf[:,:,0]*1.02)&(leaf[:,:,1]>leaf[:,:,2]*1.045)&(leaf[:,:,:3].mean(axis=2)<.88)
leaf[:,:,3]=green.astype(float)*edge
png(OUT/"Leaves.png",leaf)
materials={}
for slot,name in [("bark","Bark"),("leaves","Leaves")]:
    mat=bpy.data.materials.new("Footage "+name);mat.use_nodes=True
    tex=mat.node_tree.nodes.new("ShaderNodeTexImage");tex.image=bpy.data.images.load(str(OUT/(name+".png")));tex.image.pack()
    bsdf=mat.node_tree.nodes.get("Principled BSDF");bsdf.inputs["Roughness"].default_value=.88
    mat.node_tree.links.new(tex.outputs["Color"],bsdf.inputs["Base Color"])
    if slot=="leaves":mat.node_tree.links.new(tex.outputs["Alpha"],bsdf.inputs["Alpha"])
    materials[slot]=mat
def uv_material(obj,slot,uv):
    obj.data.materials[0]=materials[slot];layer=obj.data.uv_layers.new(name="Photographed surface UV")
    for loop in obj.data.loops:layer.data[loop.index].uv=uv(game_point(obj.data.vertices[loop.vertex_index].co))
def bark_uv(p):return (math.atan2(p[2],p[0])/tau+.5,p[1]*5)
def branch(name,label,points,radii):
    obj=tube(name,"bark",label,[(p,r,r*.94) for p,r in zip(points,radii)],(.94,.95,.92),sides=7,density=2,uv=bark_uv)
    uv_material(obj,"bark",bark_uv)
def crown(name,at,width,height,angle,tilt):
    across=np.array([math.cos(angle),0,math.sin(angle)])
    up=np.array([-math.sin(angle)*math.sin(tilt),math.cos(tilt),math.cos(angle)*math.sin(tilt)])
    normal=np.cross(across,up);origin=np.array(at);points=[];faces=[]
    if detailed:
        rng=Random(int(abs(sum(at))*100000)+int(angle*1000))
        for leaf in range(72):
            u=rng.uniform(-.48,.48);v=rng.uniform(-.45,.45)
            center=origin+across*u*width+up*v*height+normal*rng.uniform(-.045,.045)
            a=angle+rng.uniform(-2.5,2.5);length=rng.uniform(.021,.038);w=length*rng.uniform(.28,.45)
            axis=np.array([math.cos(a),rng.uniform(-.5,.5),math.sin(a)]);axis/=np.linalg.norm(axis)
            sideways=np.cross(axis,np.array([0,1,0]));sideways/=np.linalg.norm(sideways)
            lift=np.cross(sideways,axis)
            p=[tuple(center-axis*length*.5),tuple(center+sideways*w*.5-axis*length*.18),tuple(center+sideways*w*.46+axis*length*.23),tuple(center+axis*length*.5),tuple(center-sideways*w*.46+axis*length*.23),tuple(center-sideways*w*.5-axis*length*.18),tuple(center+lift*length*.075)]
            fs=[(6,k,(k+1)%6) for k in range(6)]
            mesh(name,"leaves","Individual folded photographed broadleaf",p,fs,(.86+rng.random()*.18,.88+rng.random()*.15,.81+rng.random()*.18),uv=lambda p:(.15+(p[0]*31)% .72,.15+(p[2]*31)% .72),soft=True,consistent=False)
        return
    for j in range(3):
        for i in range(3):
            u=i/2-.5;v=j/2-.5
            p=origin+across*u*width+up*v*height+normal*(.025*(1-4*u*u)+.015*math.sin(v*4))
            points.append(tuple(p))
    for j in range(2):
        for i in range(2):
            k=j*3+i;faces.append((k,k+1,k+4,k+3))
    def uv(p):
        q=np.array(p)-origin
        return (float(np.dot(q,across)/width+.5),float(np.dot(q,up)/height+.5))
    obj=mesh(name,"leaves","Folded photographed broadleaf crown",points,faces,(.96,.98,.94),uv=uv,consistent=False)
    uv_material(obj,"leaves",uv)
for index in range(6):
    detailed=index>=3;variant=index%3
    rng=Random(20260516+variant);name=asset("reference_broadleaf_"+str(variant)+("_near" if detailed else ""),"May 2026 filmed woodland")
    ASSETS[name]["source"]={"references":["20260516_170942.mp4","20260516_171306.mp4","20260516_171754.mp4","20260516_172043.mp4"],"scale":"height one metre; summer broadleaf, forked leaning trunk"}
    lean=(-.09+variant*.085,.04-variant*.03)
    branch(name,"Buttressed leaning broadleaf trunk",[(0,-.025,0),(.008,.035,-.006),(lean[0]*.3,.28,lean[1]*.3),(lean[0],.58,lean[1]),(lean[0]+.045,.91,lean[1]-.035)],[.031,.024,.018,.014,.004])
    for j in range(4):
        a=j*tau/4+variant
        branch(name,"Grounded root flare",[(math.cos(a)*.085,-.018,math.sin(a)*.085),(math.cos(a)*.032,.018,math.sin(a)*.032),(0,.11,0)],[.005,.013,.016])
    anchors=[]
    for j in range(5):
        a=j*2.39+variant*.77;side=.20+rng.random()*.08;y=.52+rng.random()*.33
        tip=(lean[0]+math.cos(a)*side,y,lean[1]+math.sin(a)*side);anchors.append(tip)
        branch(name,"Crooked fork and secondary branch",[(lean[0]*.6,.36+j*.032,lean[1]*.6),(tip[0]*.65,y*.90,tip[2]*.7),tip],[.012-j*.0007,.006,.0018])
    anchors.append((lean[0]+.04,.97,lean[1]-.03))
    for j,at in enumerate(anchors):
        for plane in range(2):
            crown(name,at,.44+rng.random()*.10,.25+rng.random()*.12,j*1.83+plane*1.42,rng.uniform(-.65,.85))
for variant in range(4):
    name=asset("reference_paver_"+str(variant),"Worn buried path finishes")
    rng=Random(860+variant)
    outline=[(-.12,-.065),(-.10,-.09),(.075,-.09),(.12,-.058),(.12,.052),(.083,.09),(-.09,.084),(-.123,.045)]
    outline=[(x+rng.uniform(-.008,.008),z+rng.uniform(-.007,.007)) for x,z in outline]
    rows=[[(x*.95,-.035,z*.95) for x,z in outline],[(x,.022+rng.uniform(-.004,.004),z) for x,z in outline]]
    rows_mesh(name,"paving","Chipped irregular paver with softened rim",rows,(.70,.68,.60),soft=False,uv=lambda p:(p[0],p[2]))
    ASSETS[name]["source"]={"reference":"Photographed walking-path margins; discontinuous blocks bedded into soil"}
actual_root=ns["ROOT"];scratch=ROOT/"tmp/terrain-reference/model-export";scratch.mkdir(exist_ok=True)
ns["ROOT"]=scratch;ns["export_models"]()
data=(scratch/"blender-models.js").read_text(encoding="utf8")
payload=data.split("globalThis.ValleyBlenderModels = ",1)[1].rsplit(";",1)[0]
(ROOT/"reference-forest-models.js").write_text('// Generated by Blender from blender/reference-forest.py.\n"use strict";\nObject.assign(globalThis.ValleyBlenderModels,'+payload+');\n',encoding="utf8")
atlas64=b64encode((OUT/"GroundAtlas.png").read_bytes()).decode()
leaf64=b64encode((OUT/"Leaves.png").read_bytes()).decode()
(ROOT/"reference-terrain-textures.js").write_text('// Photographed surfaces from the user\'s original May 2026 clips and forest photograph. Prepared in Blender.\n"use strict";\nValleyTextures.location="data:image/png;base64,'+atlas64+'";\nValleyTextures.foliage="data:image/png;base64,'+leaf64+'";\n',encoding="utf8")
for i,(name,group) in enumerate(ASSETS.items()):
    origin=bpy.data.objects.new(name,None);group["collection"].objects.link(origin);origin.location=(i%3*2,-(i//3)*2,0)
    for obj in group["collection"].objects:
        if obj!=origin:obj.parent=origin
bpy.context.scene.unit_settings.system="METRIC";bpy.context.preferences.filepaths.save_version=0
for library in list(bpy.data.libraries):
    if Path(bpy.path.abspath(library.filepath)).resolve()==(ROOT/"blender/reference-forest.blend").resolve():
        bpy.data.libraries.remove(library)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"blender/reference-forest.blend"),compress=True)
previous=json.loads((OUT/"provenance.json").read_text(encoding="utf8")) if (OUT/"provenance.json").exists() else {}
clip_hashes={clip["file"]:clip["sha256"] for clip in previous.get("referenceClips",[])}
def clip_hash(v):
    name=f"20260516_{v}.mp4";path=Path("E:/사진영상/사진, 영상/2026년")/name
    return hashlib.sha256(path.read_bytes()).hexdigest() if path.exists() else clip_hashes[name]
manifest={"referenceClips":[{"file":f"20260516_{v}.mp4","sha256":clip_hash(v)} for v in ["172043","170942","171306","171754"]],"referencePhoto":"codex-clipboard-5b44b0ce-e8a6-4e55-9681-959f8668b3a1.jpg","sourceFrames":{"Bark":"170942 71.9s","Gravel":"171306 44.0s","Granite":"EXIF-oriented forest photograph","ForestFloor":"170942 27.7s","Leaves":"EXIF-oriented forest photograph"},"assets":list(ASSETS),"materials":[p.name for p in OUT.glob("*.png")]}
(OUT/"provenance.json").write_text(json.dumps(manifest,indent=2),encoding="utf8")
print("REFERENCE_FOREST_EXPORTED",len(ASSETS),flush=True)
