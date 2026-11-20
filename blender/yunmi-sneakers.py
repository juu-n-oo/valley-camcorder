"""Soft low-top sneakers with a real ankle opening and the reference's three bands."""
n=new("shoe")
rows=[]
for z,w in catmull([(-.166,.012),(-.153,.054),(-.125,.071),(-.030,.075),
                    (.052,.065),(.086,.049),(.096,.010)],6):
 rows.append([(w*math.cos(math.tau*i/56),
  .022+.015*math.copysign(abs(math.sin(math.tau*i/56))**.38,math.sin(math.tau*i/56)),z) for i in range(56)])
rows_mesh(n,"toon","Clean softly rounded cream outsole",rows,SOLE)
sections=catmull([(-.161,.011,.045),(-.150,.046,.067),(-.125,.064,.083),
                  (-.065,.070,.104),(0,.065,.131),(.055,.056,.128),
                  (.086,.042,.107),(.093,.011,.075)],6)
def vamp(x,z):
 for a,b in zip(sections,sections[1:]):
  if a[0]<=z<=b[0]:
   t=(z-a[0])/(b[0]-a[0]);w=mix(a[1],b[1],t);h=mix(a[2],b[2],t)
   return .040+(h-.040)*math.sqrt(max(0,1-(x/w)**2))+.001
 return .075
rows=[]
for z,w,h in sections:
 arch=[(w*math.cos(math.pi*i/40),.040+(h-.040)*math.sin(math.pi*i/40),z) for i in range(41)]
 rows.append(arch+[(-w,.031,z),(w,.031,z)])
upper=rows_mesh(n,"toon","Rounded green canvas upper with heel counter",rows,GREEN)
bpy.ops.mesh.primitive_cylinder_add(vertices=72,radius=1,depth=1,location=blender_point((0,.145,0)))
cut=bpy.context.object;cut.scale=(.033,.038,.17)
bpy.context.view_layer.objects.active=cut;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
mod=upper.modifiers.new("Open padded ankle entry","BOOLEAN");mod.operation="DIFFERENCE";mod.object=cut
bpy.context.view_layer.objects.active=upper;bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.data.objects.remove(cut,do_unlink=True)
# A small continuous collar rests on the canvas surface, without a floating ankle ring.
rows=[]
for j in range(17):
 a=math.tau*j/16;row=[]
 for i in range(72):
  angle=math.tau*i/72;x=(.033+.003*math.cos(a))*math.cos(angle);z=(.038+.003*math.cos(a))*math.sin(angle)
  row.append((x,vamp(.034*math.cos(angle),.039*math.sin(angle))+.003*math.sin(a),z))
 rows.append(row)
rows_mesh(n,"toon","Soft integrated green ankle collar",rows,rgb(0x657960),caps=False)
for i in range(3):
 z=-.044-i*.025;points=[];faces=[]
 for j in range(41):
  x=-.061+.122*j/40
  for edge in [-1,1]:
   q=z+edge*.0045;points.append((x,vamp(x,q)+.0008,q))
  if j:faces.append((j*2-2,j*2-1,j*2+1,j*2))
 mesh(n,"toon","One of three flat cream sneaker bands",points,faces,SOLE)
# The foxing line follows the sole, never crossing the toe like a mechanical seam.
pipe(n,"Fine canvas and sole seam",[(.073*math.cos(math.tau*i/96),.039,
     (.129 if math.sin(math.tau*i/96)<0 else .089)*math.sin(math.tau*i/96)-.026) for i in range(97)],
     .00075,rgb(0x5b6c59))
ASSETS[n]["source"]={"revision":3,"reference":"2.png / yunmisoft.png",
                    "design":"green low-top canvas, cream outsole, three flat cream bands, soft ankle collar"}
