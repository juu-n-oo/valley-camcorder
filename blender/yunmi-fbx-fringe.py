"""Clean reference-fitted side-part cap and tapered collarbone locks; source ponytail retained."""
n="yunmi_hair"
# Rebuild the converted jagged scalp cleanly while keeping the source ponytail and packed FBX.
for old,_,_,_ in ASSETS[n]["records"]:bpy.data.objects.remove(old,do_unlink=True)
ASSETS[n]["records"]=[]
rows=[]
for j in range(65):
 t=j/64;row=[]
 for i in range(160):
  a=math.tau*i/160
  end=-.125 if math.sin(a)>0 else .088-.126*abs(math.cos(a))**1.7+.013*math.cos(a)
  q=math.acos(max(-1,min(1,end/.180)))*t;rr=math.sin(q);yy=.180*math.cos(q)
  nape=mix(.36,1,smooth(-.125,-.055,yy))
  row.append((.149*rr*math.cos(a)*nape,yy,.012+.165*rr*math.sin(a)))
 rows.append(row)
rows_mesh(n,"toon","Clean continuous chestnut crown",rows,HAIR,caps=False)
def bez3(a,b,c,d,t):return tuple((1-t)**3*a[k]+3*(1-t)**2*t*b[k]+3*(1-t)*t*t*c[k]+t**3*d[k] for k in range(len(a)))
def hairfront(x,y):
 r=math.sqrt(max(.01,1-(max(-.135,y)/.185)**2))
 return .007-.169*r*math.sqrt(max(.05,1-(x/(.154*r))**2))
for label,outer,inner in [
 ("Broad swept left fringe",[(.032,.155),(-.072,.175),(-.158,.068),(-.140,-.085)],[(.032,.155),(.025,.060),(-.112,.038),(-.123,-.085)]),
 ("Soft right parted fringe",[(.032,.155),(.103,.166),(.154,.059),(.142,-.085)],[(.032,.155),(.092,.140),(.124,.050),(.124,-.085)])]:
 surface=[]
 for j in range(55):
  t=j/54;a=bez3(*outer,t);b=bez3(*inner,t);row=[]
  for i in range(17):
   u=i/16;x=mix(a[0],b[0],u);y=mix(a[1],b[1],u)
   row.append((x,y,hairfront(x,y)-.004-.003*math.sin(math.pi*u)*math.sin(math.pi*t)))
  surface.append(row)
 strand=rows_mesh(n,"toon",label,surface,HAIR,caps=False,ring=False)
 m=strand.modifiers.new("Fine rounded fringe thickness","SOLIDIFY");m.thickness=.002;m.offset=-1
 bpy.context.view_layer.objects.active=strand;bpy.ops.object.modifier_apply(modifier=m.name)
 pathline=[(p[0],p[1],hairfront(*p)-.0047) for p in [bez3(*inner,j/54) for j in range(55)]]
 pipe(n,"Swept fringe contour",pathline,.00040,rgb(0x332b24),density=1)
for side in (-1,1):
 controls=((side*.129,.061,-.085),(side*.149,-.067,-.110),(side*.132,-.250,-.123),(side*.106,-.322,-.107))
 sections=[]
 for j in range(81):
  t=j/80;center=bez3(*controls,t)
  grow=smooth(0,.24,t);width=(.002+.016*grow)*(1-t**5)+.0004
  thick=(.0025+.001*grow)*(1-t)+.0005
  sections.append([(center[0]+width*math.cos(math.tau*i/20),center[1],center[2]+thick*math.sin(math.tau*i/20)) for i in range(20)])
 rows_mesh(n,"toon","Continuous tapered collarbone framing lock",sections,HAIR,caps=True)
 line=[]
 for j in range(65):
  t=.14+.86*j/64;p=bez3(*controls,t)
  line.append((p[0]+side*.006*(1-t),p[1],p[2]-.004*(1-t)))
 pipe(n,"Quiet chestnut lock sheen",line,.00055,rgb(0x66543e),density=1)
 ellipsoid(n,"Small silver ear stud",(side*.126,-.053,-.006),(.0045,.0045,.0035),rgb(0xc5c7bc),rings=8,sides=16)
for a,b,c,d in [((-.125,.092),(-.103,.122),(-.052,.139),(.009,.137)),((.030,.138),(.067,.143),(.105,.118),(.131,.086))]:
 pts=[]
 for j in range(49):
  x,y=bez3(a,b,c,d,j/48);pts.append((x,y,hairfront(x,y)-.006))
 pipe(n,"Restrained warm swept highlight",pts,.0013,rgb(0x736048),density=1)
ASSETS[n]["source"].update({"revision":6,"retainedFbxSurface":False,
 "repairedFringe":"Primary3 side part and continuous long tapered collarbone locks",
 "method":"Clean reference-fitted cap/fringe retopology; unmodified source preserved separately"})
