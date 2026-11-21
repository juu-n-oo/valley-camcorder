"""Rounded black lace-up trainers beneath the wide dark trousers in primary 4.png.

The ankle, sole and toe datums are retained for the existing walking/bicycle IK.
"""
n=new("shoe");rows=[]
RUBBER=rgb(0x171c1b);UPPER=rgb(0x242b28);PADDING=rgb(0x1d2421);STITCH=rgb(0x3b433e)
for z,w in catmull([(-.183,.004),(-.178,.032),(-.162,.063),(-.130,.076),
 (-.052,.078),(.033,.069),(.082,.056),(.106,.031),(.111,.004)],7):
 rows.append([(w*math.cos(math.tau*i/64),
  .021+.018*math.copysign(abs(math.sin(math.tau*i/64))**.32,math.sin(math.tau*i/64)),z) for i in range(64)])
rows_mesh(n,"toon","Rounded black rubber outsole and heel",rows,RUBBER)
sections=catmull([(-.179,.004,.048),(-.173,.030,.064),(-.155,.060,.079),
 (-.126,.071,.092),(-.071,.073,.115),(-.002,.067,.145),
 (.057,.058,.142),(.094,.040,.116),(.106,.019,.079),(.109,.003,.052)],7)
def vamp(x,z):
 for a,b in zip(sections,sections[1:]):
  if a[0]<=z<=b[0]:
   t=(z-a[0])/(b[0]-a[0]);w=mix(a[1],b[1],t);h=mix(a[2],b[2],t)
   return .040+(h-.040)*max(0,1-abs(x/max(.001,w))**2.8)**(1/2.8)+.001
 return .070
rows=[]
for z,w,h in sections:
 arch=[(w*math.cos(math.pi*i/48),.040+(h-.040)*abs(math.sin(math.pi*i/48))**.77,z) for i in range(49)]
 rows.append(arch+[(-w,.034,z),(w,.034,z)])
upper=rows_mesh(n,"toon","Soft black trainer upper and rounded toe box",rows,UPPER)
bpy.ops.mesh.primitive_cylinder_add(vertices=80,radius=1,depth=1,location=blender_point((0,.151,.006)))
cut=bpy.context.object;cut.scale=(.034,.041,.18)
bpy.context.view_layer.objects.active=cut;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
mod=upper.modifiers.new("Actual padded ankle opening","BOOLEAN");mod.operation="DIFFERENCE";mod.object=cut
bpy.context.view_layer.objects.active=upper;bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.data.objects.remove(cut,do_unlink=True)
rows=[]
for j in range(17):
 a=math.tau*j/16
 rows.append([((.034+.0025*math.cos(a))*math.cos(t),
  vamp(.035*math.cos(t),.006+.042*math.sin(t))+.0025*math.sin(a),.006+(.041+.0025*math.cos(a))*math.sin(t))
  for t in [math.tau*i/80 for i in range(80)]])
rows_mesh(n,"toon","Integrated dark padded ankle collar",rows,PADDING,caps=False)
# A low rounded tongue and four pairs of real crossed laces replace the three flat straps.
tongue=[]
for z in [mix(-.105,.008,j/18) for j in range(19)]:
 tongue.append([(x,vamp(x,z)+.0015,z) for x in [mix(-.027,.027,k/14) for k in range(15)]])
rows_mesh(n,"toon","Soft lace-up tongue",tongue,PADDING,caps=False,ring=False)
for i,z in enumerate((-.091,-.067,-.043,-.019)):
 w=.042-i*.002
 for side in (-1,1):
  x=side*w
  pipe(n,"Dark stitched lace eyelet",[(x+.003*math.cos(t),vamp(x+.003*math.cos(t),z+.003*math.sin(t))+.0020,z+.003*math.sin(t))
   for t in [math.tau*j/12 for j in range(13)]],.0008,STITCH,density=1)
 if i<3:
  next_z=z+.024;next_w=w-.002
  for side in (-1,1):
   points=[]
   for j in range(19):
    t=j/18;x=mix(side*w,-side*next_w,t);zz=mix(z,next_z,t)
    points.append((x,vamp(x,zz)+.0035+.0015*math.sin(math.pi*t),zz))
   pipe(n,"Crossed black woven shoelace",points,.0015,rgb(0x4b524b),density=1)
# The seam curves remain on the vamp instead of forming floating rectangular patches.
for side in (-1,1):
 pipe(n,"Curved quarter-panel stitch",[(side*x,vamp(side*x,z)+.0012,z) for x,z in
  ((.041,-.114),(.052,-.080),(.050,-.040),(.044,.010),(.044,.049))],.00065,STITCH)
pipe(n,"Rounded toe-cap stitching",[(x,vamp(x,-.135)+.0012,-.135)
 for x in [mix(-.059,.059,j/44) for j in range(45)]],.00065,STITCH)
for side in (-1,1):
 pipe(n,"Low outsole welt",[(side*w,.036,z) for z,w in catmull(
  [(-.171,.035),(-.148,.066),(-.080,.077),(.030,.068),(.080,.055),(.103,.030)],5)],
  .0012,rgb(0x303732),density=1)
ASSETS[n]["source"]={"revision":6,"reference":"primary 4.png",
 "design":"rounded black lace-up trainers, broad toe box, dark rubber sole and actual padded ankle opening"}
ASSETS[n]["dimensions"]={"heelToToe":.294,"forefootWidth":.156,"ankleDatum":[0,.114,0],"toeDatum":[0,.040,-.12]}
