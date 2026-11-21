"""Clean swept fringe fitted over the retained FBX scalp; continuous rounded boundaries."""
n="yunmi_hair";rows=[]
def hair_edge(a):
 f=max(0,-math.sin(a+.22))
 if math.sin(a+.09)>0:return -.125+.060*abs(math.cos(a+.09))**4
 d=math.acos(max(0,min(1,f)))
 return .153-.151*d**.78-.205*math.exp(-((d-1.12)/.18)**2)+.013*math.cos(a)*f
for j in range(65):
 row=[];t=j/64
 for i in range(176):
  a=math.tau*i/176;q=math.acos(max(-1,min(1,hair_edge(a)/.267)))*t
  y=.267*math.cos(q);radius=math.sqrt(max(0,1-(max(-.130,y)/.267)**2))
  row.append((-.244*.71*radius*math.copysign(abs(math.cos(a))**(2/2.8),math.cos(a)),y*.67,.0124+.204*.72*radius*math.copysign(abs(math.sin(a))**(2/2.8),math.sin(a))))
 rows.append(row)
crown=rows_mesh(n,"toon","Clean side-parted crown fitted to the supplied scalp",rows,HAIR,caps=False)
mod=crown.modifiers.new("Rounded hairline thickness","SOLIDIFY");mod.thickness=.003;mod.offset=-1
bpy.context.view_layer.objects.active=crown;bpy.ops.object.modifier_apply(modifier=mod.name)
def hairfront(x,y,extra=0):
 yy=y/.67;r=math.sqrt(max(.001,1-(max(-.130,yy)/.267)**2))
 return .0124-.204*.72*r*max(.001,1-(abs(x)/(.244*.71*r))**2.8)**(1/2.8)-extra
def bez(a,b,c,d,t):
 return tuple((1-t)**3*a[k]+3*(1-t)**2*t*b[k]+3*(1-t)*t*t*c[k]+t**3*d[k] for k in (0,1))
points=[]
for i in range(41):
 x,y=bez((-.019,.174),(-.036,.145),(-.006,.115),(-.015,.095),i/40)
 points.append((-x,y,hairfront(-x,y,.001)))
pipe(n,"Fine warm off-centre part",points,.00045,rgb(0x30281f),"toon",density=1)
# Two broad tapered curved lights describe the sweep without noisy individual strands.
for a,b,c,d,width in [
 ((-.124,.092),(-.091,.132),(-.051,.144),(-.024,.135),.0048),
 ((.000,.139),(.045,.143),(.089,.120),(.128,.085),.0052)]:
 vv=[];ff=[]
 for i in range(49):
  t=i/48;x,y=bez(a,b,c,d,t);r=width*math.sin(math.pi*t)**.8
  for delta in (-r,r):
   yy=y+delta;vv.append((-x,yy,hairfront(-x,yy,.0016)))
  if i:ff.extend([(2*i-2,2*i-1,2*i),(2*i-1,2*i+1,2*i)])
 mesh(n,"toon","Soft swept chestnut sheen",vv,ff,rgb(0x867259),consistent=False)
ASSETS[n]["source"]["repairedFringe"]="Continuous reference-drawn side part over retained FBX rear scalp"
