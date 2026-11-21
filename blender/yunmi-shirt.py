"""Sewn cotton T-shirt with genuine neckline, sleeve cuffs and bottom opening."""
from mathutils.geometry import delaunay_2d_cdt
n=new("shirt")
outline=[(-.149,.838),(-.146,.944),(-.132,1.036),(-.219,1.036),
 (-.214,1.120),(-.193,1.151),(-.151,1.169),
 (-.059,1.151),(-.043,1.141),(-.022,1.136),(0,1.134),(.022,1.136),(.043,1.141),(.059,1.151),
 (.151,1.169),(.193,1.151),(.214,1.120),(.219,1.036),(.132,1.036),
 (.146,.944),(.149,.838),(.106,.833),(0,.831),(-.106,.833)]
def inside(p):
 x,y=p;yes=False;a=outline[-1]
 for b in outline:
  if (a[1]>y)!=(b[1]>y) and x<a[0]+(b[0]-a[0])*(y-a[1])/(b[1]-a[1]):yes=not yes
  a=b
 return yes
boundary=[];segments=[]
for i,(a,b) in enumerate(zip(outline,outline[1:]+outline[:1])):
 count=max(1,math.ceil((Vector(a)-Vector(b)).length/.009))
 for j in range(count):
  t=j/count;boundary.append((mix(a[0],b[0],t),mix(a[1],b[1],t)));segments.append(i)
def clearance(p):
 result=1
 for aa,bb in zip(outline,outline[1:]+outline[:1]):
  a=Vector(aa);b=Vector(bb);axis=b-a;t=max(0,min(1,(p-a).dot(axis)/axis.length_squared))
  result=min(result,(p-a-axis*t).length)
 return result
edges=[(i,(i+1)%len(boundary)) for i in range(len(boundary))]
samples=[Vector((x*.007,y*.007)) for x in range(-31,32) for y in range(118,169)
 if inside((x*.007,y*.007)) and clearance(Vector((x*.007,y*.007)))>.003]
pts,_,triangles,*_=delaunay_2d_cdt([Vector(p) for p in boundary]+samples,edges,[],0,1e-7,False)
triangles=[tuple(t) for t in triangles if inside(tuple(sum(pts[k][j] for k in t)/3 for j in (0,1)))]
def cloth(x,y,front=True):
 t=abs(x);depth=.096-.034*smooth(.116,.206,t)
 fold=.0011*math.exp(-((y-.87)/.09)**2)*math.sin(53*x+8*y)
 fold+=.0016*math.exp(-((t-.123)/.027)**2)*math.sin((y-.88)*30)
 yy=y+(.021*smooth(1.135,1.153,y)*(1-smooth(.050,.068,t)) if not front else 0)
 return (x,yy,(-1 if front else 1)*(depth+fold))
points=[cloth(p.x,p.y,front) for front in (True,False) for p in pts];size=len(pts);faces=[]
for tri in triangles:
 a,b,c=[pts[i] for i in tri]
 if (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x)<0:tri=tuple(reversed(tri))
 faces.append(tuple(reversed(tri)));faces.append(tuple(i+size for i in tri))
# Roll the closed shoulder and side seams across a smooth cross-section.
# Shared seam vertices prevent the striped shading of long, flat bridge quads.
boundary_ids=[min(range(size),key=lambda k:(pts[k].x-p[0])**2+(pts[k].y-p[1])**2) for p in boundary]
seams={}
def seam(i,j):
 idx=boundary_ids[i%len(boundary)]
 if j==0:return idx
 if j==12:return idx+size
 key=(i%len(boundary),j)
 if key not in seams:
  before=Vector(boundary[(i-1)%len(boundary)]);after=Vector(boundary[(i+1)%len(boundary)])
  tangent=(after-before).normalized();normal=Vector((-tangent.y,tangent.x))
  front=Vector(points[idx]);back=Vector(points[idx+size]);angle=math.pi*j/12
  v=front.lerp(back,(1-math.cos(angle))/2)
  v.x+=normal.x*.009*math.sin(angle);v.y+=normal.y*.009*math.sin(angle)
  seams[key]=len(points);points.append(tuple(v))
 return seams[key]
for i in range(len(boundary)):
 edge=segments[i]
 if edge in (2,17) or 7<=edge<=12 or edge>=20:continue
 for j in range(12):faces.append((seam(i+1,j),seam(i,j),seam(i,j+1),seam(i+1,j+1)))
obj=mesh(n,"toon","Sewn white cotton with clean neckline and open cuffs",points,faces,CLOTH,consistent=False)
solid=obj.modifiers.new("Turned cotton thickness","SOLIDIFY");solid.thickness=.0022;solid.offset=-1
bpy.context.view_layer.objects.active=obj;bpy.ops.object.modifier_apply(modifier=solid.name)
for front in (True,False):
 pipe(n,"Soft crew-neck rib",catmull([cloth(*outline[i],front) for i in range(7,14)],6),.0022,rgb(0xe8e8df))
 for lo,hi in ((2,3),(17,18)):
  a=outline[lo];b=outline[hi]
  pipe(n,"Turned short-sleeve edge",[cloth(mix(a[0],b[0],t),mix(a[1],b[1],t),front) for t in [j/20 for j in range(21)]],.0014,rgb(0xe3e4dc))
 pipe(n,"Subtle turned cotton hem",[cloth(mix(-.145,.145,t),.840-.008*math.sin(math.pi*t),front) for t in [j/40 for j in range(41)]],.0010,rgb(0xdfdfd7))
def shirt_weights(p):
 x,y,z=p
 sleeve=max(smooth(.127,.203,abs(x)),(1-smooth(1.046,1.106,y))*smooth(.119,.133,abs(x)))*smooth(1.018,1.035,y)
 return [(1,1-sleeve),(3 if x<0 else 5,sleeve)]
skin(n,shirt_weights)
ASSETS[n]["anchors"]={"rig":[{"name":name,"at":at} for name,at in RIG],
 "outfit":"white short sleeve T-shirt / blue shorts / sneakers",
 "design":{"revision":4,"neckOpening":"sewn open crew neck","shoulders":"soft continuous cloth panels"}}
