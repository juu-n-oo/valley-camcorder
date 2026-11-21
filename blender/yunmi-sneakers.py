"""Rounded, substantial green canvas sneakers with cream soles and three flat bands."""
n=new("shoe");rows=[]
for z,w in catmull([(-.178,.025),(-.174,.058),(-.149,.075),(-.056,.078),
 (.035,.070),(.086,.054),(.107,.028)],7):
 rows.append([(w*math.cos(math.tau*i/64),.022+.020*math.copysign(abs(math.sin(math.tau*i/64))**.28,math.sin(math.tau*i/64)),z) for i in range(64)])
rows_mesh(n,"toon","Rounded substantial cream rubber outsole",rows,SOLE)
sections=catmull([(-.174,.025,.064),(-.166,.055,.076),(-.139,.069,.088),
 (-.073,.073,.114),(-.003,.067,.145),(.058,.058,.140),(.094,.040,.114),(.104,.024,.086)],7)
def vamp(x,z):
 for a,b in zip(sections,sections[1:]):
  if a[0]<=z<=b[0]:
   t=(z-a[0])/(b[0]-a[0]);w=mix(a[1],b[1],t);h=mix(a[2],b[2],t)
   return .043+(h-.043)*max(0,1-abs(x/w)**2.8)**(1/2.8)+.001
 return .080
rows=[]
for z,w,h in sections:
 arch=[(w*math.cos(math.pi*i/48),.043+(h-.043)*abs(math.sin(math.pi*i/48))**.72,z) for i in range(49)]
 rows.append(arch+[(-w,.036,z),(w,.036,z)])
upper=rows_mesh(n,"toon","Soft green canvas and rounded blunt toe",rows,GREEN)
bpy.ops.mesh.primitive_cylinder_add(vertices=80,radius=1,depth=1,location=blender_point((0,.151,.006)))
cut=bpy.context.object;cut.scale=(.034,.041,.18)
bpy.context.view_layer.objects.active=cut;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
mod=upper.modifiers.new("Real padded ankle entry","BOOLEAN");mod.operation="DIFFERENCE";mod.object=cut
bpy.context.view_layer.objects.active=upper;bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.data.objects.remove(cut,do_unlink=True)
rows=[]
for j in range(17):
 a=math.tau*j/16
 rows.append([((.034+.0028*math.cos(a))*math.cos(t),
  vamp(.035*math.cos(t),.006+.042*math.sin(t))+.0025*math.sin(a),.006+(.041+.0028*math.cos(a))*math.sin(t))
  for t in [math.tau*i/80 for i in range(80)]])
rows_mesh(n,"toon","Soft integrated canvas ankle collar",rows,rgb(0x687c66),caps=False)
for i in range(3):
 z=-.054-i*.025;points=[];faces=[]
 for j in range(49):
  x=-.063+.126*j/48
  for edge in (-1,1):
   q=z+edge*.0048;points.append((x,vamp(x,q)+.0013,q))
  if j:faces.append((2*j-2,2*j-1,2*j+1,2*j))
 mesh(n,"toon","Flat cream sneaker band "+str(i+1),points,faces,SOLE)
pipe(n,"Fine toe-cap stitching",[(x,vamp(x,-.139)+.0011,-.139) for x in [mix(-.058,.058,j/40) for j in range(41)]],
 .00065,rgb(0x566d5b))
ASSETS[n]["source"]={"revision":4,"reference":"2.png / yunmisoft.png",
 "design":"soft blunt green canvas toe, thick cream sole, exactly three flat bands, open padded collar"}
