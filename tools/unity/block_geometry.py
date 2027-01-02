"""Block kit. Blender geometry to Unity's existing ValleyMeshImporter.
Single-sided structural surfaces have genuine outward normals and retain
winding in the game. No prims or mesh construction required at runtime.
"""
from pathlib import Path
import struct,json,gzip,math,random
from collections import defaultdict
import bpy, numpy as np
from mathutils import Vector
from math import sin,cos,pi
from block_plan import *
U=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Block'
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(731)
def pigment(code):
    if isinstance(code,str):
        return tuple(int(code[l:l+2],16) for l in (0,2,4))
    return code
def shade(code,n):
    return tuple(max(7,min(255,round(a*n))) for a in pigment(code))
def tr(p,origin,yaw):
    f=math.radians(yaw);c=cos(f);s=sin(f)
    x,y,z=p
    return origin[0]+x*c+z*s,origin[1]+y,origin[2]+z*c-x*s
def xyz(x,y,z):return [round(x,5),round(y,5),round(z,5)]
class Part:
    def __init__(self,key):
        self.name=key
        self.p=[];self.f=[];self.c=[];self.uv=[];self.modules=[]
        self.basis=(0,0,0)
        self.yaw=0
    def frame(self,p=(0,0,0),yaw=0):self.basis=p;self.yaw=yaw
    def face(self,pts,color,uv=None):
        k=len(self.p)
        for p in pts:
            x,y,z=tr(p,self.basis,self.yaw)
            self.p.append((x,-z,y))
        self.f.append(tuple(range(k,len(self.p))))
        c=pigment(color)
        self.c.extend([c]*len(pts))
        self.uv.extend(uv if uv else [(0,0),(1,0),(1,1),(0,1)][:len(pts)])
    def box(self,c,x,y,z,w,h,d,faces=63):
        start_face=len(self.f)
        assert min(w,h,d)>0
        ax=x-w*.5;bx=x+w*.5;ay=y-h*.5;by=y+h*.5;az=z-d*.5;bz=z+d*.5
        p=[(ax,ay,az),(bx,ay,az),(bx,ay,bz),(ax,ay,bz),
           (ax,by,az),(bx,by,az),(bx,by,bz),(ax,by,bz)]
        for j,seq in enumerate(((4,7,6,5),(0,1,2,3),(0,4,5,1),(2,6,7,3),(3,7,4,0),(1,5,6,2))):
            if (1<<j)&faces:self.face([p[i] for i in seq],c)
        self.modules.append((start_face,len(self.f)))
    def rod(self,c,a,b,start,end=None,n=8,cap=True):
        start_face=len(self.f)
        a=Vector(a);b=Vector(b);axis=(b-a).normalized()
        h=axis.orthogonal().normalized();q=axis.cross(h)
        pts=[]
        for i in range(n):
            v=h*cos(2*pi*i/n)+q*sin(2*pi*i/n)
            pts.append((a+v*start,b+v*(end if end!=None else start)))
        for i in range(n):
            j=(i+1)%n
            self.face([pts[i][0],pts[j][0],pts[j][1],pts[i][1]],c)
            if cap and i>0 and i<n-1:
                self.face([pts[0][0],pts[j][0],pts[i][0]],c)
                self.face([pts[0][1],pts[i][1],pts[j][1]],c)
        self.modules.append((start_face,len(self.f)))
    def surface(self,c,x0,z0,x1,z1,f=grade_at,lift=.0,flip=False):
        q=[(x,f(x,z)+lift,z) for x,z in ((x0,z0),(x0,z1),(x1,z1),(x1,z0))]
        self.face(q[::-1] if flip else q,c)
    def panel(self,c,a,b,h,depth=0):
        x,y,z=a;u,v,w=b
        self.face([(x,y,z),(u,v,w),(u,v+h,w),(x,y+h,z)],c)
        if depth:
            self.panel(c,(u,v,w),(x,y,z),h)
    def mesh(self):
        data=bpy.data.meshes.new(self.name)
        data.from_pydata(self.p,[],self.f)
        data.update()
        obj=bpy.data.objects.new(self.name,data)
        bpy.context.collection.objects.link(obj)
        cols=data.color_attributes.new(name="Pigment",type='BYTE_COLOR',domain='POINT')
        rgb=np.array(self.c,dtype=np.float32)/255
        cols.data.foreach_set('color_srgb',np.column_stack((rgb,np.ones(len(rgb),dtype='f'))).ravel())
        uv=data.uv_layers.new(name="Surface")
        uv.data.foreach_set("uv",np.asarray(self.uv,dtype='f').ravel())
        data.calc_loop_triangles()
        return data
    def write(self,g,idx):
        m=self.mesh();n=len(m.vertices)
        dt=np.dtype([('p','<f4',3),('n','<i2',3),('t','<f4',2),('rgb','3u1')])
        blob=np.empty(n,dtype=dt)
        f=np.empty((n,3),dtype='f')
        m.vertices.foreach_get("co",f.ravel())
        blob['p']=f[:,[0,2,1]]
        # A tiled height field can supply the continuous normals of
        # its unsplit Blender landscape at shared boundary vertices.
        specified=getattr(self,'smooth_normals',None)
        if specified is None:m.vertices.foreach_get("normal",f.ravel())
        else:
            if specified.shape!=f.shape or not np.isfinite(specified).all():
                raise ValueError("Bad custom normals on "+self.name)
            f[:]=specified
        blob['n']=np.rint(32760*f[:,[0,2,1]])
        blob['t']=np.asarray(self.uv,dtype='f')
        a=np.empty((n,4),dtype='f')
        # VCM1 pigments are display values. The surface shader decodes sRGB.
        m.color_attributes['Pigment'].data.foreach_get("color_srgb",a.ravel())
        blob['rgb']=np.clip(np.rint(a[:,:3]*180),1,180)
        tris=np.empty((len(m.loop_triangles),3),dtype='i')
        m.loop_triangles.foreach_get('vertices',tris.ravel())
        w=2 if n<65536 else 4
        g.write(struct.pack('<iiiii',idx,0,n,tris.size,w))
        g.write(blob.tobytes());g.write(tris[:,[0,2,1]].astype('<u2' if w==2 else '<i4').tobytes())
        return len(tris)

shapes={};pieces=[];volumes=[];stairs=[];lane=[];decor=[];storeys=[]
def part(key):
    if key not in shapes:shapes[key]=Part(key)
    return shapes[key]
def place(asset,pos=(0,0,0),yaw=0,style=0,bank='',kind='',group='',limit=0,scale=(1,1,1)):
    pieces.append(dict(model=asset,at=xyz(*pos),yaw=yaw,style=style,bank=bank,kind=kind,group=group,limit=limit,size=xyz(*scale)))
def solid(at,size,bank='outdoorStone',yaw=0,group='',kind='',tilt=0):
    volumes.append(dict(at=xyz(*at),size=xyz(*size),yaw=yaw,bank=bank,group=group,kind=kind,tilt=tilt))
def export():
    U.mkdir(parents=True,exist_ok=True)
    ids={}
    count=0
    with open(U/'Quarter.valleymesh','wb') as target, gzip.GzipFile(fileobj=target,mode='wb',mtime=0,compresslevel=3,filename='') as g:
        g.write(struct.pack('<4si',b'VCM1',len(shapes)))
        for i,(key,p) in enumerate(shapes.items()):
            ids[key]=i;count+=p.write(g,i)
    for i in pieces:i['id']=ids[i.pop('model')]
    sites=[dict(key=k,code=n,title=h,x=x,z=z,permit=mask,time=t) for k,n,h,x,z,w,d,y,mask,sec,link,t in SITES]
    views=[dict(time=t,at=xyz(x,(gallery_level() if t==2581 else park_at(x,z) if t in (1370,1741) else grade_at(x,z))+.041,z),yaw=turn,label=lab,confidence=cl) for t,x,z,turn,lab,cl in STOPS]
    data=dict(version=1,offset=ORIGIN,bounds=DOMAIN,geometry=pieces,volumes=volumes,
              sites=sites,shots=views,steps=stairs,roads=lane,towers=storeys,extras=decor)
    for label,what in [('Plans',data),('Posts',strategic())]:
        (U/(label+'.json')).write_text(json.dumps(what,separators=(',',':'),ensure_ascii=False),'utf-8')
    print("UPPER LOWER",len(shapes),"models",len(pieces),"pieces",count,"triangles",len(volumes),"colliders")
