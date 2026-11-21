"""Fixed-topology facial animation. All eyes, lips and brows move continuously; no nose."""
EXPRESSIONS=["neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried",
 "side_eye","disgust","embarrassed","exasperated","wink","proud","delighted"]
FACE_MODELS={};FACE_POSITIONS={};FACE_RANGES={}
def cubic(a,b,c,d,t):
 return tuple((1-t)**3*a[k]+3*(1-t)**2*t*b[k]+3*(1-t)*t*t*c[k]+t**3*d[k] for k in (0,1))
def path(a,b,c,d,steps=32):return [cubic(a,b,c,d,i/steps) for i in range(steps+1)]
def facial_geometry(expression,blink):
 verts=[];faces=[];colours=[];material_ids=[];ranges={};features=[]
 def feature(label,points,triangles,color):
  start=len(verts);first=len(faces);offset=.0020 if label.endswith("_white") or label=="mouth_inside" else .0032
  verts.extend((x,y,front(x,y,offset)) for x,y in points)
  colours.extend([color]*len(points));faces.extend(tuple(start+i for i in t) for t in triangles)
  material_ids.extend([len(features)]*len(triangles));features.append((label,color,first,len(faces)));ranges[label]=[start,len(verts)]
 def ribbon(label,points,width,color):
  vv=[];tt=[]
  for i,p in enumerate(points):
   a=points[max(0,i-1)];b=points[min(len(points)-1,i+1)]
   dx=b[0]-a[0];dy=b[1]-a[1];length=max(.00001,math.hypot(dx,dy));nx=-dy/length;ny=dx/length
   taper=.66+.34*math.sin(math.pi*i/(len(points)-1))
   vv.extend([(p[0]-nx*width*taper,p[1]-ny*width*taper),(p[0]+nx*width*taper,p[1]+ny*width*taper)])
   if i:tt.extend([(2*i-2,2*i,2*i-1),(2*i-1,2*i,2*i+1)])
  feature(label,vv,tt,color)
 def fill_between(label,upper,lower,color,rows=6):
  vv=[];tt=[];cols=len(upper)
  for j in range(rows+1):
   t=j/rows
   for a,b in zip(upper,lower):vv.append((mix(a[0],b[0],t),mix(a[1],b[1],t)))
  for j in range(rows):
   for i in range(cols-1):
    a=j*cols+i;tt.extend([(a,a+cols,a+1),(a+1,a+cols,a+cols+1)])
  feature(label,vv,tt,color)
 happy=expression in ("laugh","delighted")
 tired=expression in ("tired","side_eye","disgust")
 angry=expression in ("angry","focused","hurt")
 worried=expression in ("worried","embarrassed")
 for side in (-1,1):
  tag="left" if side<0 else "right";cx=side*.066;rx=.045
  forced=expression in ("blink","laugh","delighted","exasperated") or expression in ("wink","hurt") and side<0
  close=1 if forced else blink
  top=.026 if not tired else .014;bottom=-.009 if not tired else -.010
  slope=side*(.11 if angry else -.06 if worried else .018)
  if expression=="surprised":top=.048;bottom=-.030;rx=.034
  if expression=="smirk" and side>0:top+=.005
  upper=[];lower=[];closed=[]
  for i in range(33):
   t=i/32;u=2*t-1
   # Rounded corners and a soft rectangular sclera, matching the drawing sheets.
   up=(cx+rx*u,top+slope*rx*u+.0018*math.sin(math.pi*t))
   lo=(cx+rx*u,bottom-.0015*math.sin(math.pi*t)+.008*(abs(u)**8))
   if expression=="surprised":
    arc=math.sqrt(max(0,1-u*u));up=(cx+rx*u,.010+.040*arc);lo=(cx+rx*u,.010-.040*arc)
   arch=.020 if happy or expression=="wink" and side<0 else .003
   shut=(cx+rx*u,bottom+.003+arch*math.sin(math.pi*t))
   upper.append((mix(up[0],shut[0],close),mix(up[1],shut[1],close)))
   lower.append((mix(lo[0],shut[0],close),mix(lo[1],shut[1]+.000001,close)))
   closed.append(shut)
  fill_between("eye_"+tag+"_white",upper,lower,WHITE,8)
  ribbon("eye_"+tag+"_upper",upper,.00085,rgb(0x514338))
  ribbon("eye_"+tag+"_lower",lower,.00048,rgb(0x8b7459))
  px=cx+(-.012 if expression=="side_eye" else 0)
  pupil=[];pupil_width=(.0025 if expression=="surprised" else .011)*(1-close)+.000001
  for i in range(33):
   t=i/32
   xx=px-pupil_width+2*pupil_width*t
   yy=(.013-.004*math.sin(math.pi*t) if expression=="surprised" else top-.001-.018*(math.sin(math.pi*t)**.75))*(1-close)+close*(bottom+.003)
   yy=mix(yy,bottom+.003,close)
   pupil.append((xx,yy))
  ribbon("pupil_"+tag,pupil,.00053*(1-close)+.000001,rgb(0x9b8e78))
  brow=.054+(.014 if expression=="surprised" else 0)
  tilt=side*(-.016 if angry else .015 if worried else .002)
  if expression in ("smirk","proud") and side>0:brow+=.009
  ribbon("brow_"+tag,path((cx-rx*.80,brow+tilt),(cx-.014,brow+.008),(cx+.016,brow+.006),(cx+rx*.8,brow-tilt)),.00062,rgb(0x7a6044))
  # These remain single warm creases, never dark filled corner patches.
  crease=path((cx+side*.031,-.014),(cx+side*.0315,-.018),(cx+side*.032,-.023),(cx+side*.032,-.026),8)
  ribbon("crease_"+tag,crease,.00022,rgb(0xbfa079))
  for k in range(3):
   xx=cx+side*(.020+k*.007);visible=expression=="embarrassed"
   p0=(xx,-.031);p1=(xx-side*.003,-.038)
   if not visible:p1=(p0[0]+.000001,p0[1]+.000001)
   ribbon("blush_"+tag+"_"+str(k),[p0,p1],.00050 if visible else .000001,rgb(0xd8a18b))
 # A mouth whose topology and colour layers remain identical in every expression.
 w=.028;cy=-.076;op=.000002;asym=0
 if expression in ("smile","wink","proud","embarrassed"):w=.032
 if happy:w=.043;op=.052;cy=-.066
 if expression=="smirk":w=.035;op=.019;asym=.012
 if expression in ("surprised","worried","tired","exasperated","disgust"):op=.027 if expression=="surprised" else .010;w=.014 if expression=="surprised" else .022
 if expression in ("angry","hurt"):w=.034;op=.018
 upper=[];lower=[]
 for i in range(49):
  t=i/48;u=2*t-1;arch=math.sin(math.pi*t)
  bend=.012 if expression in ("angry","hurt") else .005 if expression=="worried" else .003 if expression in ("tired","exasperated") else -.002 if expression=="neutral" else .002 if expression=="focused" else -.008
  yy=cy+bend*arch+asym*u
  if expression=="disgust":yy+=.005*math.sin(t*math.pi*3)
  if expression=="surprised":
   arc=math.sqrt(max(0,1-u*u));upper.append((w*u,cy+.009*arc));lower.append((w*u,cy-.027*arc))
  else:
   upper.append((w*u,yy));lower.append((w*u,yy-op*arch))
 fill_between("mouth_inside",upper,lower,rgb(0x7e433b),10)
 ribbon("mouth_upper",upper,.00069,rgb(0x76513d))
 ribbon("mouth_lower",lower,.00069,rgb(0x76513d))
 tooth=expression in ("angry","hurt")
 teeth_up=[];teeth_low=[];tongue_up=[];tongue_low=[]
 for i in range(33):
  t=i/32;u=2*t-1;arch=math.sin(math.pi*t)
  xx=w*.88*u
  yy=cy+.009*arch-.0015
  teeth_up.append((xx if tooth else .000001*u,yy if tooth else cy))
  teeth_low.append((xx if tooth else .000001*u,cy-.003*arch-.0015 if tooth else cy-.000001*arch))
  visible=happy or expression=="smirk"
  tw=w*.48 if visible else .000001;tx=tw*u;ty=cy-op*.69
  tongue_up.append((tx,ty-.002*arch if visible else cy))
  tongue_low.append((tx,ty-.012*arch if visible else cy-.000001*arch))
 fill_between("teeth",teeth_up,teeth_low,WHITE,4)
 fill_between("tongue",tongue_up,tongue_low,rgb(0xbe7c70),4)
 # Later colour layers sit in front; keep this ordering stable for morph interpolation.
 for label in ("teeth","tongue"):
  for i in range(*ranges[label]):
   x,y,z=verts[i];verts[i]=(x,y,z-.00035)
 return verts,[(a,c,b) for a,b,c in faces],colours,material_ids,features,ranges
def manual_face(key,verts,faces,colours,expression,amount,ranges):
 interleaved=[]
 for i,(p,col) in enumerate(zip(verts,colours)):interleaved.extend((*p,0,0,-1,(i+.5)/len(verts),.5,*col))
 FACE_MODELS["yunmi_"+key]={"parts":[{"slot":"face","vertices":lib["encode"]("f",interleaved),
  "indices":lib["encode"]("I",[i for tri in faces for i in tri])}],
  "source":{"revision":5,"expression":expression,"blink":amount,"nose":False,"topology":"fixed; continuous morph targets"},
  "anchors":{"ranges":ranges}}
 FACE_POSITIONS[key]=verts
neutral=None
for expression in EXPRESSIONS:
 opened=facial_geometry(expression,0);closed=facial_geometry(expression,1)
 if expression=="neutral":neutral=opened;FACE_RANGES=opened[-1]
 for frame,amount in enumerate((0,1/3,2/3,1)):
  vv=[tuple(mix(a[k],b[k],amount) for k in range(3)) for a,b in zip(opened[0],closed[0])]
  key="face_"+expression+("_blink"+str(frame) if frame else "")
  manual_face(key,vv,opened[1],opened[2],expression,amount,opened[-1])
# One editable face object with true shape keys; only its neutral geometry is exported as a draw mesh.
n=new("face_neutral");vv,ff,cc,mi,features,ranges=neutral
o=mesh(n,"face","Yunmi facial rig - eyes lips brows, no nose",vv,ff,WHITE,consistent=False)
o.data.materials.clear()
for label,col,first,last in features:o.data.materials.append(lib["material"]("face",col))
for polygon,idx in zip(o.data.polygons,mi):polygon.material_index=idx
o.shape_key_add(name="Basis",from_mix=False)
for expression in EXPRESSIONS:
 for suffix,label in [("","Open"),("_blink3","Blink")]:
  key=o.shape_key_add(name=expression+"_"+label,from_mix=False);key.value=0
  for v,p in zip(key.data,FACE_POSITIONS["face_"+expression+suffix]):v.co=blender_point(p)
for label,axis,amount in [("Gaze_X",0,.008),("Gaze_Y",1,.0035)]:
 key=o.shape_key_add(name=label,from_mix=False);key.value=0
 for tag in ("left","right"):
  for i in range(*ranges["pupil_"+tag]):key.data[i].co[axis if axis==0 else 2]+=amount
for label,tag in [("Blink_L","left"),("Blink_R","right")]:
 key=o.shape_key_add(name=label);closed=FACE_POSITIONS["face_neutral_blink3"]
 for feature in ("eye_"+tag+"_white","eye_"+tag+"_upper","eye_"+tag+"_lower","pupil_"+tag):
  for i in range(*ranges[feature]):key.data[i].co=blender_point(closed[i])
ASSETS[n]["source_only"]=True
ASSETS["yunmi_shirt"]["anchors"].update({"expressions":EXPRESSIONS,"blink":{"close":.065,"hold":.035,"open":.105,"interval":[2.9,5.1],"frames":4},
 "face":{"landmarks":META["face"],"vertices":len(vv),"ranges":ranges,"interpolation":"continuous fixed-topology eye/lip/brow morphs"},
 "voice":json.loads((ROOT/"assets/audio/yunmi/Manifest.json").read_text(encoding="utf8"))})
