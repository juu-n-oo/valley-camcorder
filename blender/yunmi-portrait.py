"""Reference-drawn portrait, executed in yunmi-player.py's Blender context."""
# One continuous scalp surface carries both the parted fringe and pointed cheek strands.
n=new("hair");rows=[]
def hair_edge(a):
 f=max(0,-math.sin(a+.11))
 if math.sin(a+.11)>0:return -.135+.075*abs(math.cos(a+.11))**4
 d=math.acos(max(0,min(1,f)))
 return .145-.160*d**.70-.215*math.exp(-((d-1.10)/.20)**2)+.014*math.cos(a)*f
for j in range(73):
 row=[];t=j/72
 for i in range(192):
  a=math.tau*i/192;end=hair_edge(a)
  q=math.acos(max(-1,min(1,end/.260)))*t;y=.260*math.cos(q)
  radius=math.sqrt(max(0,1-(max(-.130,y)/.260)**2))
  row.append((.236*radius*math.cos(a),y,.022+.200*radius*math.sin(a)))
 rows.append(row)
crown=rows_mesh(n,"toon","One continuous parted scalp and tapered cheek strands",rows,HAIR,caps=False)
solid=crown.modifiers.new("Soft inner scalp shell","SOLIDIFY");solid.thickness=.009;solid.offset=-1
bpy.context.view_layer.objects.active=crown;bpy.ops.object.modifier_apply(modifier=solid.name)
for face in crown.data.polygons:face.use_smooth=True
def hairfront(x,y,o=0):
 radius=math.sqrt(max(.001,1-(max(-.130,y)/.260)**2))
 return .022-.200*radius*math.sqrt(max(.001,1-(x/(.236*radius))**2))-o
# Only the face-facing fringe border is inked; there are no overlapping front plates.
edge=[]
for i in range(193):
 a=math.pi+math.pi*i/192;y=hair_edge(a)
 radius=math.sqrt(max(.001,1-(max(-.130,y)/.260)**2))
 edge.append((.236*radius*math.cos(a),y,.022+.200*radius*math.sin(a)-.0008))
pipe(n,"Fine continuous fringe border",edge,.00065,rgb(0x362c22),"face",density=1)
stroke(n,"Natural off-centre hair part",curve((-.025,.250),(-.050,.214),(-.009,.172),(-.023,.140)),
       .00075,rgb(0x332b21),.0016,hairfront)
for pts in [
 bezier([((-.183,.130),(-.148,.181),(-.083,.206),(-.039,.201)),
         ((-.039,.201),(-.078,.182),(-.140,.169),(-.183,.130))]),
 bezier([((-.009,.204),(.065,.214),(.147,.184),(.190,.132)),
         ((.190,.132),(.128,.165),(.059,.176),(-.009,.204))])]:
 patch(n,"Broad warm brown hair highlight",pts,rgb(0x837159),.0022,hairfront,"face")
# The long single ponytail has a broad middle and one lightly upturned tip.
n=new("ponytail");rows=[]
for y,x,z,r,d in catmull([
 (1.325,0,.155,.040,.039),(1.287,.008,.180,.062,.053),
 (1.215,.021,.199,.078,.059),(1.115,.024,.212,.076,.056),
 (1.012,.012,.219,.061,.046),(.941,-.012,.208,.043,.033),
 (.911,-.049,.186,.019,.020),(.926,-.075,.168,.0015,.0015)],6):
 rows.append([(x+r*math.cos(math.tau*i/56),y,z+d*math.sin(math.tau*i/56)) for i in range(56)])
rows_mesh(n,"toon","One continuous low ponytail with swept curl",rows,HAIR)
def tailweights(p):
 y=p[1]
 if y>=1.25:return [(11,1)]
 if y>=1.105:
  t=smooth(1.105,1.25,y);return [(11,t),(12,1-t)]
 if y>=.98:
  t=smooth(.98,1.105,y);return [(12,t),(13,1-t)]
 t=smooth(.90,.98,y);return [(13,t),(14,1-t)]
skin(n,tailweights)
pipe(n,"Soft dark ponytail tie",[(.044*math.cos(math.tau*i/64),1.313,
     .155+.040*math.sin(math.tau*i/64)) for i in range(65)],.004,rgb(0x302b25))
# Eyes remain the character's pale, half-lidded outlined eyes, never realistic black irises.
expressions=["neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried"]
for expression in expressions:
 n=new("face_"+expression)
 for side in [-1,1]:
  x=side*.087;rx=.067
  closed=expression in ["smile","laugh","blink"] or expression=="hurt" and side<0
  if closed:
   rise=.022 if expression in ["smile","laugh"] else -.001
   stroke(n,"Fine curved closed eyelid",curve((x-rx,-.008),(x-.030,rise),
          (x+.028,rise),(x+rx,-.006)),.00125)
  else:
   wide=expression=="surprised"
   if wide:
    pts=[(x+.046*math.cos(math.tau*j/72),-.003+.047*math.sin(math.tau*j/72)) for j in range(72)]
    patch(n,"Round startled white eye",pts,WHITE,.0013)
    stroke(n,"Startled eye fine outline",pts+[pts[0]],.00115)
    pupil=[(x+.005*math.cos(math.tau*j/40),-.004+.006*math.sin(math.tau*j/40)) for j in range(41)]
    stroke(n,"Small outlined startled pupil",pupil,.00085,rgb(0x686152),.00195)
   else:
    top=.012 if expression!="tired" else -.002
    low=-.039 if expression not in ["tired","angry"] else -.027
    slope=side*(.17 if expression in ["angry","focused","hurt"] else -.08 if expression=="worried" else .037)
    if expression=="smirk" and side>0:top+=.006
    upper=curve((x-rx,top-rx*slope),(x-.026,top+.005-rx*slope*.5),
                (x+.029,top+.004+rx*slope*.5),(x+rx,top+rx*slope))
    bottom=curve(upper[-1],(x+rx-.001,top-.024),(x+rx-.004,low+.003),(x+rx-.017,low))
    bottom+=curve(bottom[-1],(x+.018,low-.004),(x-.027,low-.002),(x-rx+.012,low+.001))[1:]
    bottom+=curve(bottom[-1],(x-rx-.001,low+.004),(x-rx-.001,top-.015),upper[0])[1:]
    patch(n,"Soft trapezoid white eye",upper+bottom[1:],WHITE,.00135)
    stroke(n,"Upper eyelid ink",upper,.00135)
    stroke(n,"Soft lower eye contour",bottom,.00085)
    px=x+(-.005 if expression not in ["focused","angry"] else side*.011)
    cy=top+.001
    pupil=[(px+.0155*math.cos(t),cy-.023*math.sin(t)) for t in [math.pi*j/40 for j in range(41)]]
    stroke(n,"Pale outlined open pupil",pupil,.0008,rgb(0x6c6458),.002)
  brow=.060
  tilt=side*(.018 if expression in ["angry","focused","hurt"] else -.017 if expression=="worried" else .004)
  if expression=="smirk" and side>0:brow+=.012
  if expression=="surprised":brow+=.021
  stroke(n,"Expressive fine eyebrow",curve((x-.046,brow+tilt),(x-.019,brow+.012),
         (x+.022,brow+.010),(x+.046,brow-tilt)),.00085,rgb(0x6d573d))
  if expression not in ["smile","laugh","blink","surprised"]:
   # A short warm crease reproduces the drawing without dark blocks near the eyes.
   stroke(n,"Single delicate under-eye crease",curve((x+side*.046,-.044),
          (x+side*.046,-.049),(x+side*.047,-.054),(x+side*.048,-.059)),
          .00036,rgb(0xb18a63))
 stroke(n,"Tiny drawn nose",curve((-.003,-.075),(.001,-.077),(.005,-.077),(.007,-.076)),
        .00055,rgb(0xb58c63))
 if expression in ["laugh","surprised","smile","tired","worried","smirk"]:
  w=.044 if expression=="laugh" else .032 if expression in ["smile","smirk"] else .016 if expression=="surprised" else .024
  h=.035 if expression=="laugh" else .024 if expression=="surprised" else .021 if expression in ["smile","smirk"] else .010
  pts=[(w*math.cos(math.tau*j/64),-.108+h*math.sin(math.tau*j/64)) for j in range(64)]
  if expression in ["smile","laugh"]:
   w=.048 if expression=="smile" else .057
   top=-.087 if expression=="smile" else -.078;bottom=-.151 if expression=="smile" else -.167
   pts=bezier([((-w,top),(-w*.45,top-.019),(w*.43,top-.022),(w,top+.003)),
               ((w,top+.003),(w*.87,bottom+.015),(w*.28,bottom),(0,bottom)),
               ((0,bottom),(-w*.59,bottom),(-w*.97,bottom+.028),(-w,top))])
  elif expression=="smirk":
   pts=bezier([((-.030,-.108),(-.008,-.121),(.018,-.109),(.040,-.088)),
               ((.040,-.088),(.034,-.128),(.002,-.142),(-.030,-.108))])
  patch(n,"Warm expressive mouth interior",pts,rgb(0x773f35),.0011)
  if expression in ["laugh","smile"]:
   tongue=bezier([((-.022,-.128),(-.016,-.112),(.015,-.111),(.025,-.127)),
                   ((.025,-.127),(.009,-.143),(-.013,-.140),(-.022,-.128))])
   if expression=="laugh":patch(n,"Soft tongue inside laugh",tongue,rgb(0xb77466),.0018)
  stroke(n,"Fine expressive mouth contour",pts+[pts[0]],.00085,rgb(0x694631),.0022)
 elif expression in ["hurt","angry"]:
  pts=bezier([((-.036,-.112),(-.016,-.101),(.017,-.102),(.036,-.113)),
              ((.036,-.113),(.017,-.130),(-.017,-.127),(-.036,-.112))])
  patch(n,"Clenched white cartoon teeth",pts,WHITE,.0012)
  stroke(n,"Clenched teeth fine contour",pts,.0009,rgb(0x765b42),.0019)
  for x in [-.018,0,.018]:
   stroke(n,"Restrained tooth division",[(x,-.108),(x+.001,-.122)],.0005,rgb(0xb7a58a),.002)
 else:
  smile=.003 if expression=="neutral" else -.003 if expression=="focused" else 0
  stroke(n,"Small restrained original mouth",curve((-.021,-.108),(-.009,-.108-smile),
         (.010,-.108-smile),(.024,-.107)),.0008,rgb(0x896447))
 ASSETS[n]["source"]={"reference":"supplied Yunmi expression sheets","revision":3,
                     "drawing":"thin warm ink, outlined pale pupils, no eye shadow blocks"}
