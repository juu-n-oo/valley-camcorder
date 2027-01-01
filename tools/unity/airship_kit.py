"""ZULY 00 airship workshop. Coordinates in metres, deck at Y=0, bow +Z.
Blender -b --factory-startup --python airship_kit.py -- <output-folder>
See airship_loft.py to refit the profiles to the supplied FBX files.
"""
import sys
from pathlib import Path
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here))
from block_geometry import Part, pigment, shade, tr, Vector, bpy, gzip, struct, np, math, random
from math import sin,cos,pi,sqrt,atan2
from collections import defaultdict
import json
TAU=pi*2
V=Vector
# Patterns are in the surface UV frame. Metal, varnished wood, fabric,
# jacquard, light, rope, porthole glass, heat, waterline and lens coatings.
MET,WOOD,CLOTH,QUILT,LIT,LINE,GLASS,FIRE,WAVE,OPTIC,TREAD,SCREEN=range(1,13)
bronze=(MET,"965623")
brass=(MET,"ecab45")
gold=(MET,"f2a422")
bolt=(MET,"ede1bf")
iron=(MET,"584d41")
dark=(MET,"35281d")
teal=(MET,"147979")
red=(MET,"c6311c")
bulb=(LIT,"ffe284")
wood=(WOOD,"a5693c")
plank=(WOOD,"8c502d")
rope=(LINE,"bf6a24")
rubber="211d1a"
def unit(i,n):return TAU*i/n
def ease(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)))
 return t*t*(3-2*t)
def clamp(x,a,b):return min(b,max(x,a))
def val(c):
 return c if isinstance(c,tuple) and len(c)==2 else (0,c)
def colours(c,v):
 k,h=val(c)
 return (k,shade(h,v))
def signs():return (-1,1)
def curve(knots,x):
 i=max(0,min(len(knots)-2,sum(1 for t,_ in knots if x>=t)-1))
 a,A=knots[i];b,B=knots[i+1]
 l,L=knots[max(0,i-1)];r,R=knots[min(len(knots)-1,i+2)]
 s=clamp((x-a)/(b-a),0,1);u=1-s
 return A+((B-A)*(1+2*u)*s+(b-a)*((B-L)/(b-l)*u*u-(R-A)/(r-a)*u*s))*s
class Surface(Part):
 def __init__(self,name,lod):
  super().__init__(name)
  self.lod=lod
  self.near=not lod
  self.seams=[]
  self.details=[]
 def uvFor(self,k,u,v):return (4*k+.5+2*u,v)
 def face(self,pts,color,uv=None):
  tag,p=val(color)
  super().face(pts,p,[self.uvFor(tag,u,v) for u,v in (uv or [(0,0),(1,0),(1,1),(0,1)][:len(pts)])])
 def grid(self,c,w,h,fn,flip=False,wrap=False,wrapV=False):
  # out = dP/du x dP/dv. Wrapped edges retain distinct UVs,
  # with a common surface normal even along the rear of the head.
  start=len(self.p)
  for j in range(h+1):
   for i in range(w+1):
    u=i/w;v=j/h
    x,y,z=tr(fn(u,v),self.basis,self.yaw)
    self.p.append((x,-z,y))
    k,paint=val(c(u,v) if callable(c) else c)
    self.c.append(pigment(paint));self.uv.append(self.uvFor(k,u,v))
  if wrap:
   for j in range(h+1):
    a=start+j*(w+1);self.seams.append((a,a+w))
  if wrapV:
   for i in range(w+1):
    a=start+i;self.seams.append((a,a+h*(w+1)))
  for j in range(h):
   for i in range(w):
    q=start+j*(w+1)+i
    face=(q,q+1,q+w+2,q+w+1)
    self.f.append(face[::-1] if flip else face)
 def rod(self,c,a,b,start,end=None,n=8,cap=True):
  if self.lod==1:n=max(4,min(16,int(n*.58)))
  super().rod(c,a,b,start,end,n,cap)
 def ball(self,c,p,sc,n=12,h=8,t=0,yaw=0,uv=None):
  if self.lod==1:n,h=max(6,n//2),max(4,h//2)
  if isinstance(sc,(float,int)):sc=(sc,sc,sc)
  def shape(u,v):
   a=TAU*u;d=(v-.5)*(pi-.001)
   x=sc[0]*sin(a)*cos(d);y=sc[1]*sin(d);z=sc[2]*cos(a)*cos(d)
   return tr((x*cos(t)-y*sin(t),x*sin(t)+y*cos(t),z),p,yaw)
  self.grid(c,n,h,shape,wrap=True)
 def ring(self,c,p,axis,r,wire,n=32,t=6):
  if self.lod==1:n,t=max(10,n//2),4
  # Plane normal along axis. The minor arc follows +axis.
  a=V(axis).normalized();b=a.orthogonal().normalized();d=a.cross(b);p=V(p)
  def shape(u,v):
   k=TAU*v
   return p+(b*cos(TAU*u)+d*sin(TAU*u))*(r+wire*cos(k))+a*(wire*sin(k))
  self.grid(c,n,t,shape,wrap=True,wrapV=True)
 def cable(self,c,ps,r,n=6,close=False):
  if self.lod==1:
   n=4
   if len(ps)>27:ps=ps[::2]
  ps=[V(q) for q in ps]
  if close:ps.append(ps[0])
  vectors=[];t=None
  for i,p in enumerate(ps):
   axis=(ps[min(i+1,len(ps)-1)]-ps[max(i-1,0)]).normalized()
   h=axis.orthogonal() if t==None else t-axis*axis.dot(t)
   h.normalize();t=h
   vectors.append((p,h,axis.cross(h)))
  def at(u,v):
   p,h,k=vectors[round(v*(len(ps)-1))]
   return p+(h*cos(TAU*u)+k*sin(TAU*u))*(r(v) if callable(r) else r)
  self.grid(c,n,len(ps)-1,at,wrap=True,wrapV=close)
 def mesh(self):
  data=bpy.data.meshes.new(self.name)
  data.from_pydata(self.p,[],self.f)
  data.update()
  obj=bpy.data.objects.new(self.name,data)
  bpy.context.collection.objects.link(obj)
  col=data.color_attributes.new(name="Pigment",type='BYTE_COLOR',domain='POINT')
  rgb=np.array(self.c,dtype='f')/255
  col.data.foreach_set('color_srgb',np.column_stack((rgb,np.ones(len(rgb),dtype='f'))).ravel())
  idx=np.empty(len(data.loops),np.int32)
  data.loops.foreach_get("vertex_index",idx)
  uv=data.uv_layers.new(name='Surface')
  uv.data.foreach_set("uv",np.array(self.uv,dtype='f')[idx].ravel())
  data.polygons.foreach_set("use_smooth",np.ones(len(self.f),np.bool_))
  data.calc_loop_triangles()
  return data
 def write(self,g,idx):
  m=self.mesh();size=len(m.vertices)
  blob=np.empty(size,dtype=[('p','<f4',3),('n','<i2',3),('t','<f4',2),('rgb','3u1')])
  f=np.empty((size,3),np.float32)
  m.vertices.foreach_get('co',f.ravel());blob['p']=f[:,[0,2,1]]
  m.vertices.foreach_get('normal',f.ravel())
  for a,b in self.seams:
   q=f[a]+f[b]
   f[a]=f[b]=q/max(.0001,np.linalg.norm(q))
  blob['n']=np.rint(32760*f[:,[0,2,1]])
  blob['t']=self.uv
  blob['rgb']=np.clip(np.rint(np.array(self.c)*(180/255)),1,180)
  tris=np.empty((len(m.loop_triangles),3),np.int32)
  m.loop_triangles.foreach_get('vertices',tris.ravel())
  # Avoid coincident cap triangles when a fitted curve closes.
  pts=blob['p'][tris]
  normal=np.cross(pts[:,1]-pts[:,0],pts[:,2]-pts[:,0])
  tris=tris[np.square(normal).sum(1)>1e-17]
  assert np.isfinite(f).all() and np.isfinite(pts).all()
  w=2 if size<65536 else 4
  g.write(struct.pack('<iiiii',idx,0,size,tris.size,w))
  g.write(blob.tobytes());g.write(tris[:,[0,2,1]].astype('<u2' if w==2 else '<i4').tobytes())
  print('%3d %-18s %6d verts %6d tris'%(idx,self.name,size,len(tris)),flush=True)
  return blob['p']*np.array([1,1,-1]),tris,np.array(self.c,dtype='u1')
