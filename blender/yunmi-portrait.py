"""Reference portrait: clean warm line art, sculpted fringe and expression-preserving eyelids."""
n=new("hair");rows=[]
def hair_edge(a):
 f=max(0,-math.sin(a+.22))
 if math.sin(a+.09)>0:return -.125+.060*abs(math.cos(a+.09))**4
 d=math.acos(max(0,min(1,f)))
 return .153-.151*d**.78-.205*math.exp(-((d-1.12)/.18)**2)+.013*math.cos(a)*f
for j in range(81):
 row=[];t=j/80
 for i in range(224):
  a=math.tau*i/224;end=hair_edge(a);q=math.acos(max(-1,min(1,end/.267)))*t
  y=.267*math.cos(q);radius=math.sqrt(max(0,1-(max(-.130,y)/.267)**2))
  # Full crown narrows at the temples; pointed cheek locks belong to the same shell.
  row.append((.244*radius*math.cos(a),y,.021+.204*radius*math.sin(a)))
 rows.append(row)
crown=rows_mesh(n,"toon","Continuous side-parted crown with swept cheek locks",rows,HAIR,caps=False)
solid=crown.modifiers.new("Rounded continuous inner fringe","SOLIDIFY");solid.thickness=.007;solid.offset=-1
bpy.context.view_layer.objects.active=crown;bpy.ops.object.modifier_apply(modifier=solid.name)
for f in crown.data.polygons:f.use_smooth=True
def hairfront(x,y,o=0):
 r=math.sqrt(max(.001,1-(max(-.130,y)/.267)**2))
 return .021-.204*r*math.sqrt(max(.001,1-(x/(.244*r))**2))-o
edge=[]
for i in range(225):
 a=math.pi+math.pi*i/224;y=hair_edge(a);r=math.sqrt(max(.001,1-(max(-.130,y)/.267)**2))
 edge.append((.244*r*math.cos(a),y,.021+.204*r*math.sin(a)-.001))
pipe(n,"Tapered fringe drawing contour",edge,.00070,rgb(0x342c24),"face",density=1)
stroke(n,"Fine off-centre hair part",curve((-.029,.260),(-.056,.217),(-.008,.172),(-.023,.141)),.00065,rgb(0x352c24),.002,hairfront)
for points in [
 bezier([((-.197,.136),(-.152,.186),(-.078,.211),(-.043,.201)),
          ((-.043,.201),(-.083,.183),(-.144,.169),(-.197,.136))]),
 bezier([((-.008,.206),(.065,.218),(.155,.188),(.200,.139)),
          ((.200,.139),(.134,.170),(.059,.179),(-.008,.206))])]:
 patch(n,"Swept warm chestnut highlight",points,rgb(0x8a7557),.0026,hairfront,"face")
# One broad low ponytail, visible beside the shoulder and curling upward at the end.
n=new("ponytail");rows=[]
for y,x,z,r,d in catmull([
 (1.327,.010,.156,.040,.039),(1.285,.041,.185,.064,.052),
 (1.225,.082,.213,.097,.065),(1.137,.119,.235,.107,.066),
 (1.048,.142,.244,.090,.059),(.989,.166,.227,.058,.044),
 (.980,.216,.204,.028,.027),(1.014,.256,.185,.0015,.0015)],7):
 rows.append([(x+r*math.cos(math.tau*i/64),y,z+d*math.sin(math.tau*i/64)) for i in range(64)])
rows_mesh(n,"toon","Continuous low ponytail with one lifted curl",rows,HAIR)
def tailweights(p):
 y=p[1]
 if y>=1.25:return [(11,1)]
 if y>=1.105:
  t=smooth(1.105,1.25,y);return [(11,t),(12,1-t)]
 if y>=.98:
  t=smooth(.98,1.105,y);return [(12,t),(13,1-t)]
 t=smooth(.90,.98,y);return [(13,t),(14,1-t)]
skin(n,tailweights)
pipe(n,"Soft low ponytail tie",[(.010+.045*math.cos(math.tau*i/64),1.313,.156+.041*math.sin(math.tau*i/64)) for i in range(65)],.0038,rgb(0x322b25))
expressions=["neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried",
 "side_eye","disgust","embarrassed","exasperated","wink","proud","delighted"]
def mouth(n,e):
 if e in ("laugh","delighted"):
  w=.060 if e=="laugh" else .055;top=-.080;bottom=-.171
  points=bezier([((-w,top),(-w*.40,top-.014),(w*.43,top-.017),(w,top+.004)),
   ((w,top+.004),(w*.88,bottom+.017),(w*.28,bottom),(0,bottom)),
   ((0,bottom),(-w*.59,bottom),(-w*.97,bottom+.025),(-w,top))])
  patch(n,"Open cheerful mouth",points,rgb(0x773e34),.0028)
  tongue=bezier([((-.024,-.141),(-.016,-.124),(.016,-.125),(.026,-.143)),
   ((.026,-.143),(.009,-.158),(-.015,-.158),(-.024,-.141))])
  patch(n,"Warm laugh tongue",tongue,rgb(0xb97868),.0035)
  stroke(n,"Fine smiling mouth line",points+[points[0]],.0010,rgb(0x5a3e30),.0042)
 elif e in ("surprised","worried","tired","exasperated","disgust"):
  if e=="surprised":w=.021;h=.030
  elif e=="disgust":w=.044;h=.024
  elif e=="exasperated":w=.036;h=.024
  else:w=.027;h=.011
  points=[]
  for j in range(72):
   a=math.tau*j/72;xx=w*math.cos(a);yy=-.108+h*math.sin(a)
   if e=="disgust":yy+=.008*math.sin(a*3)
   points.append((xx,yy))
  patch(n,"Expressive open mouth",points,rgb(0x773e34),.0028)
  stroke(n,"Fine open mouth contour",points+[points[0]],.0010,rgb(0x694735),.0041)
 elif e in ("angry","hurt"):
  points=bezier([((-.046,-.111),(-.018,-.095),(.021,-.098),(.046,-.113)),
   ((.046,-.113),(.025,-.139),(-.025,-.135),(-.046,-.111))])
  patch(n,"Clenched cartoon teeth",points,WHITE,.0029)
  stroke(n,"Fine clenched mouth contour",points+[points[0]],.0010,rgb(0x6d4d38),.0042)
  for x in (-.023,0,.023):
   stroke(n,"Light tooth division",[(x,-.104),(x+.001,-.129)],.00055,rgb(0xbfae94),.0038)
 elif e=="smirk":
  points=bezier([((-.033,-.111),(-.009,-.124),(.021,-.109),(.046,-.089)),
    ((.046,-.089),(.041,-.134),(.002,-.146),(-.033,-.111))])
  patch(n,"Asymmetric knowing smile",points,rgb(0x773e34),.0028)
  stroke(n,"Fine asymmetric smile contour",points+[points[0]],.0010,rgb(0x624231),.0042)
 else:
  amount=.012 if e in ("smile","wink","proud","embarrassed") else .005
  points=curve((-.035,-.105),(-.016,-.105-amount),(.015,-.107-amount),(.039,-.102))
  stroke(n,"Soft closed smile",points,.00095,rgb(0x75503b),.0036)
def eyebrows_and_details(n,e):
 for side in (-1,1):
  x=side*.094;brow=.063
  angry=e in ("angry","focused","hurt");worried=e in ("worried","embarrassed")
  tilt=side*(.021 if angry else -.020 if worried else .004)
  if e in ("proud","smirk") and side>0:brow+=.012
  if e=="surprised":brow+=.023
  stroke(n,"Fine expressive eyebrow",curve((x-.049,brow+tilt),(x-.021,brow+.014),
    (x+.025,brow+.010),(x+.049,brow-tilt)),.00090,rgb(0x71583c),.0035)
  # A warm tapered single line, with no filled dark eye-corner polygons.
  if e not in ("laugh","delighted","blink","exasperated"):
   stroke(n,"Warm single eye crease",curve((x+side*.047,-.047),(x+side*.048,-.051),
    (x+side*.048,-.057),(x+side*.049,-.061)),.00032,rgb(0xb9916c),.0036)
  if e=="embarrassed":
   for k in range(3):
    xx=side*(.126+k*.010)
    stroke(n,"Soft cheek blush",[(xx,-.064),(xx-side*.006,-.078)],.0009,rgb(0xd7a18b),.0037)
 stroke(n,"Tiny warm drawn nose",curve((-.003,-.075),(.001,-.077),(.005,-.077),(.007,-.076)),.0005,rgb(0xb9936b),.0033)
def eyes(n,e,blink):
 for side in (-1,1):
  x=side*.094;rx=.073
  closed=e in ("laugh","delighted","blink","exasperated") or (e in ("hurt","wink") and side<0) or blink>.95
  if closed:
   base=(-.032 if e in ("tired","disgust","side_eye") else -.041) if blink>.95 and e not in ("laugh","delighted","exasperated") else -.011
   if e=="blink":base=-.041
   arch=.023 if e in ("laugh","delighted","wink") and blink<.95 else base+.008
   stroke(n,"Clean curved closed eyelid",curve((x-rx,base),(x-.030,arch),(x+.032,arch),(x+rx,base)),.00125,rgb(0x44372c),.0043)
   continue
  if e=="surprised":
   ry=.050*(1-blink);top=-.001+ry;low=-.001-ry
   loop=[(x+.048*math.cos(math.tau*j/72),-.001+ry*math.sin(math.tau*j/72)) for j in range(72)]
   patch(n,"Startled white eye",loop,WHITE,.0027)
   stroke(n,"Fine startled eye contour",loop+[loop[0]],.00115,rgb(0x4f4133),.0042)
   pupil=[(x+.005*math.cos(math.tau*j/40),-.003+.007*(1-blink)*math.sin(math.tau*j/40)) for j in range(41)]
   stroke(n,"Tiny startled pupil outline",pupil,.00085,rgb(0x817567),.0048)
   continue
  top=.019;low=-.041
  if e in ("tired","disgust","side_eye"):top=.002;low=-.032
  slope=side*(.17 if e in ("angry","focused","hurt") else -.09 if e in ("worried","embarrassed") else .028)
  if e in ("smirk","proud") and side>0:top+=.007
  # Close the upper lid onto the lower margin; the mouth and brows are unchanged.
  top=mix(top,low+.002,blink)
  upper=curve((x-rx,top-rx*slope*(1-blink)),(x-.030,top+.004),
   (x+.031,top+.004),(x+rx,top+rx*slope*(1-blink)))
  bottom=curve(upper[-1],(x+rx-.001,mix(top,low,.58)),(x+rx-.006,low+.003),(x+rx-.018,low))
  bottom+=curve(bottom[-1],(x+.019,low-.003),(x-.028,low-.001),(x-rx+.014,low+.001))[1:]
  bottom+=curve(bottom[-1],(x-rx-.001,low+.004),(x-rx-.001,mix(low,top,.70)),upper[0])[1:]
  patch(n,"Soft rectangular white eye",upper+bottom[1:],WHITE,.0027)
  stroke(n,"Clear fine upper eyelid",upper,.0013,rgb(0x41362d),.0042)
  stroke(n,"Rounded lower eye contour",bottom,.0009,rgb(0x6e5943),.0040)
  px=x+(-.021 if e=="side_eye" else side*.010 if e in ("focused","angry") else -.003)
  depth=min(.026,max(.002,(top-low)*.63))
  pupil=curve((px-.016,top-.001),(px-.018,top-depth*.94),(px+.018,top-depth*.98),(px+.016,top-.001),steps=34)
  stroke(n,"Pale U-shaped outlined pupil",pupil,.00080,rgb(0x8e8270),.0049)
for expression in expressions:
 for frame,amount in enumerate((0,.35,.69,1)):
  name="face_"+expression+("_blink"+str(frame) if frame else "")
  n=new(name)
  eyes(n,expression,amount);eyebrows_and_details(n,expression);mouth(n,expression)
  ASSETS[n]["source"]={"revision":4,"reference":"supplied Yunmi expression sheets",
   "expression":expression,"blink":amount,"lineArt":"surface ribbons; no filled black eye-corner patches"}
ASSETS["yunmi_shirt"]["anchors"]["expressions"]=expressions
ASSETS["yunmi_shirt"]["anchors"]["blink"]={"close":.065,"hold":.035,"open":.105,"interval":[2.9,5.1],"frames":4}
