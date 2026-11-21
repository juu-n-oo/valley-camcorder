"""Reference-authored facial contours. Fixed topology, independently shaped emotions; no nose."""
EXPRESSIONS=["neutral","focused","tired","hurt","surprised","smile","angry","blink","smirk","laugh","worried",
 "side_eye","disgust","embarrassed","exasperated","wink","proud","delighted","horrified","sad","rage","grin"]
FACE_MODELS={};FACE_POSITIONS={};FACE_RANGES={}
def cubic(a,b,c,d,t):
 return tuple((1-t)**3*a[k]+3*(1-t)**2*t*b[k]+3*(1-t)*t*t*c[k]+t**3*d[k] for k in (0,1))
def path(a,b,c,d,steps=32):return [cubic(a,b,c,d,i/steps) for i in range(steps+1)]
def facial_geometry(expression,blink):
 verts=[];faces=[];colours=[];material_ids=[];ranges={};features=[]
 def feature(label,points,triangles,color):
  start=len(verts);first=len(faces);offset=.0020 if label.endswith("_white") or label=="mouth_inside" else .0028 if label.startswith("pupil_") else .0032
  verts.extend((x,y,front(x,y,offset)) for x,y in points)
  colours.extend([color]*len(points));faces.extend(tuple(start+i for i in t) for t in triangles)
  material_ids.extend([len(features)]*len(triangles));features.append((label,color,first,len(faces)));ranges[label]=[start,len(verts)]
 def ribbon(label,points,width,color):
  vv=[];tt=[]
  for i,p in enumerate(points):
   a=points[max(0,i-1)];b=points[min(len(points)-1,i+1)]
   dx=b[0]-a[0];dy=b[1]-a[1];length=max(.00001,math.hypot(dx,dy));nx=-dy/length;ny=dx/length
   taper=.60+.40*math.sin(math.pi*i/(len(points)-1))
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
 def hidden_curve(cx,cy,count=33):return [(cx+.0000001*i,cy) for i in range(count)]
 happy=expression in ("laugh","delighted")
 startled=expression in ("surprised","horrified")
 angry=expression in ("angry","focused","hurt","rage")
 worried=expression in ("worried","embarrassed","sad","horrified")
 eye_y=-.030
 for side in (-1,1):
  tag="left" if side<0 else "right";cx=side*.064;rx=.035
  forced=expression in ("blink","laugh","delighted","exasperated") or expression in ("wink","hurt") and side<0
  close=1 if forced else blink
  top=.019;bottom=-.007;slope=side*.018
  if expression in ("tired","side_eye"):top=.006;bottom=-.010
  if expression in ("disgust","exasperated"):top=.008;bottom=-.009
  if angry:slope=side*(.43 if expression!="focused" else .24);top=.013
  if expression=="sad":top=.009;bottom=-.010;slope=-side*.16
  if expression in ("worried","embarrassed"):slope=-side*.10;top=.016
  if expression=="smirk":
   slope=side*.08
   if side>0:top+=.006
  if expression=="grin":top=.021;slope=side*.08
  if startled:rx=.030 if expression=="surprised" else .033
  upper=[];lower=[]
  for i in range(33):
   t=i/32;u=2*t-1;arch=math.sin(math.pi*t)
   up=(cx+rx*u,eye_y+top+slope*rx*u+.0014*arch)
   lo=(cx+rx*u,eye_y+bottom-.0014*arch+(top+slope*rx*u-bottom)*(abs(u)**8))
   if startled:
    arc=math.sqrt(max(0,1-u*u));ry=.032 if expression=="surprised" else .037
    up=(cx+rx*u,eye_y+.010+ry*arc);lo=(cx+rx*u,eye_y+.010-ry*arc)
   if expression=="rage":
    # Sharp outer points and a steep inner edge, as in the drawn explosive reaction.
    topv=.002+side*.55*rx*u
    up=(cx+rx*u,eye_y+topv+.002*arch)
    lo=(cx+rx*u,eye_y+topv+.002*arch-.028*arch)
   archheight=.018 if happy or expression=="wink" and side<0 else .003
   shut=(cx+rx*u,eye_y+bottom+.004+archheight*arch)
   upper.append((mix(up[0],shut[0],close),mix(up[1],shut[1],close)))
   lower.append((mix(lo[0],shut[0],close),mix(lo[1],shut[1]+.0000001,close)))
  fill_between("eye_"+tag+"_white",upper,lower,WHITE,8)
  ribbon("eye_"+tag+"_upper",upper,.00125,rgb(0x39312a))
  ribbon("eye_"+tag+"_lower",lower,.0000001 if close==1 else .00037,rgb(0x8f8271))
  outer=upper[0 if side<0 else -1];wing=.0014 if happy else .0038
  feature("eyelash_"+tag,[(outer[0]-side*.001,outer[1]-.0003),(outer[0]+side*wing,outer[1]+.0011),(outer[0]-side*.001,outer[1]+.0012)],[(0,1,2)],rgb(0x39312a))
  px=cx+(-.010 if expression=="side_eye" else .003*side if expression=="smirk" else 0)
  pupil=[]
  if startled:
   # Tiny near-round mark; it must not read as the ordinary grey outlined iris.
   for i in range(33):
    a=math.tau*i/32;pupil.append((px+.00105*(1-close)*math.cos(a),eye_y+.010+.0014*(1-close)*math.sin(a)))
   pupil_color=rgb(0x393a35);pw=.00050*(1-close)+.0000001
  else:
   iris_r=.0135*(1-close)+.0000001
   for i in range(33):
    a=math.pi+math.pi*i/32
    xx=px+iris_r*math.cos(a)
    # A shallow circular lower arc, cropped by the upper lid at the two endpoints.
    yy=eye_y+top-.001+iris_r*math.sin(a)
    yy=mix(yy,eye_y+bottom+.004,close)
    if close<.999:
     uidx=max(0,min(31.999,(xx-cx+rx)/(2*rx)*32));idx=int(uidx);f=uidx-idx
     uy=mix(upper[idx][1],upper[idx+1][1],f);ly=mix(lower[idx][1],lower[idx+1][1],f)
     yy=max(ly+.0009,min(uy-.0009,yy))
    pupil.append((xx,yy))
   pupil_color=rgb(0x8c928d);pw=.00063*(1-close)+.0000001
  if expression=="rage":pupil=hidden_curve(cx,eye_y);pw=.0000001
  ribbon("pupil_"+tag,pupil,pw,pupil_color)
  dot_y=(upper[16][1]+lower[16][1])*.5
  dot_r=.00115*(1-close) if startled else .00000005
  dot_points=[(px,dot_y)]+[(px+dot_r*math.cos(math.tau*i/32),dot_y+dot_r*math.sin(math.tau*i/32)) for i in range(33)]
  feature("pupil_dot_"+tag,dot_points,[(0,i+1,i+2) for i in range(32)],rgb(0x34372f))
  ranges["pupil_"+tag][1]=ranges["pupil_dot_"+tag][1]
  brow=.054-.028;tilt=side*.002
  if startled:brow+=.003;tilt=side*(.005 if expression=="surprised" else .019)
  elif angry:brow-=.026;tilt=-side*(.022 if expression!="focused" else .013)
  elif worried:tilt=side*(.019 if expression=="sad" else .014);brow-=.020
  elif happy:brow-=.032
  elif expression=="tired":brow-=.020;tilt=side*.004
  elif expression=="wink" and side<0:brow-=.025
  else:brow-=.012
  if expression in ("smirk","proud") and side>0:brow+=.010
  ribbon("brow_"+tag,path((cx-rx*.80,brow+tilt),(cx-.014,brow+.009+tilt*.45),(cx+.016,brow+.007-tilt*.45),(cx+rx*.80,brow-tilt)),.00072,rgb(0x584733))
  crease=path((cx+side*.031,eye_y-.014),(cx+side*.0315,eye_y-.018),(cx+side*.032,eye_y-.022),(cx+side*.032,eye_y-.024),8)
  ribbon("crease_"+tag,crease,.00018,rgb(0xbfa079))
  for k in range(4):
   xx=cx+side*(.010+k*.006);visible=expression=="embarrassed"
   p0=(xx,eye_y-.024);p1=(xx-side*.004,eye_y-.033) if visible else (xx+.0000001,eye_y-.024)
   ribbon("blush_"+tag+"_"+str(k),[p0,p1],.00040 if visible else .0000001,rgb(0xd8a18b))
  for k in range(4):
   xx=cx+(-.020+k*.012);visible=expression=="horrified"
   p0=(xx,eye_y-.025);p1=(xx,eye_y-.047-(k%2)*.005) if visible else (xx+.0000001,eye_y-.025)
   ribbon("stress_"+tag+"_"+str(k),[p0,p1],.00024 if visible else .0000001,rgb(0xaa8b75))
  visible=expression in ("horrified","worried","hurt")
  sx=side*.102;sy=eye_y-.024
  tearup=[];tearbot=[]
  for i in range(17):
   t=i/16;u=2*t-1;arc=math.sin(math.pi*t)
   tearup.append((sx+.0035*u if visible else sx+.0000001*u,sy+.004*arc if visible else sy))
   tearbot.append((sx+.0035*u if visible else sx+.0000001*u,sy-.008*arc if visible else sy-.0000001))
  fill_between("sweat_"+tag,tearup,tearbot,rgb(0xc5d7d9),4)
 # Each mouth uses its own upper and lower silhouette; all share a sample layout.
 w=.026;cy=-.096
 if expression in ("smile","wink","proud","embarrassed"):w=.028
 if expression=="smirk":w=.031;cy=-.092
 if happy:w=.036;cy=-.078
 if expression=="grin":w=.041;cy=-.090
 if expression=="surprised":w=.0125;cy=-.093
 if expression=="horrified":w=.043;cy=-.070
 if expression=="rage":w=.044;cy=-.081
 if expression in ("angry","hurt"):w=.039;cy=-.093
 if expression in ("worried","sad","tired","focused"):w=.020
 if expression in ("disgust","exasperated"):w=.030;cy=-.089
 def mouth(t):
  u=2*t-1;arc=math.sqrt(max(0,1-u*u));s=math.sin(math.pi*t)
  if expression=="surprised":return (.012*arc,-.014*arc)
  if expression=="horrified":return (.017*arc-.002*math.cos(3*math.pi*t)*s,-.070*arc)
  if expression=="rage":
   zig=(abs((t*6)%2-1)-.5)*.015
   return (.011*s+zig*s,-.054*s-zig*s)
  if happy:return (-.006*s+.002*u,-.046*arc+.002*u)
  if expression=="smirk":return (.009*u-.001*s,.009*u-.019*s)
  if expression=="grin":return (.012*s+.004*u,-.012*s+.004*u)
  if expression in ("angry","hurt"):return (.012*(1-abs(u)**6)+.002*u,-.012*(1-abs(u)**6)+.002*u)
  if expression=="disgust":return (.006*math.sin(3*math.pi*t)*s,-.017*s+.005*math.sin(3*math.pi*t)*s)
  if expression=="exasperated":return (.005*s,-.014*s)
  if expression=="worried":return (.007*s+.002*math.sin(3*math.pi*t)*s,.003*s-.003*s)
  if expression=="sad":return (.005*s,.005*s-.000001)
  if expression=="tired":return (.002*s,.002*s-.001*s)
  if expression in ("smile","wink","proud","embarrassed"):return (-.006*s,-.006*s-.000001)
  if expression=="focused":return (.001*s,.001*s-.000001)
  return (-.0018*s,-.0018*s-.000001)
 upper=[];lower=[]
 for i in range(49):
  t=i/48;a,b=mouth(t);upper.append((w*(2*t-1),cy+a));lower.append((w*(2*t-1),cy+b))
 fill_between("mouth_inside",upper,lower,rgb(0x71342f),10)
 ribbon("mouth_upper",upper,.00064,rgb(0x684c3a))
 ribbon("mouth_lower",lower,.00053,rgb(0x684c3a))
 tooth=expression in ("angry","hurt","grin")
 teeth_up=[];teeth_low=[];tongue_up=[];tongue_low=[]
 for i in range(33):
  t=i/32;u=2*t-1;s=math.sin(math.pi*t)
  xx=w*.94*u;a,b=mouth(.03+.94*t)
  teeth_up.append((xx if tooth else .0000001*u,cy+a-.001 if tooth else cy))
  teeth_low.append((xx if tooth else .0000001*u,cy+b+.001 if tooth else cy-.0000001*s))
  visible=happy or expression in ("smirk","horrified","disgust","rage")
  tw=w*.48 if visible else .0000001;tx=tw*u
  ty=cy+(-.054 if expression=="horrified" else -.032 if expression!="smirk" else -.012)
  tongue_up.append((tx,ty-.002*s if visible else cy))
  tongue_low.append((tx,ty-.010*s if visible else cy-.0000001*s))
 fill_between("teeth",teeth_up,teeth_low,WHITE,4)
 fill_between("tongue",tongue_up,tongue_low,rgb(0xb77970),4)
 for k in range(5):
  x=w*(-.64+.32*k);t=(x/w+1)/2;a,b=mouth(t);on=expression in ("angry","hurt")
  ribbon("tooth_line_"+str(k),[(x,cy+a-.002),(x,cy+b+.002)] if on else [(0,cy),(0.0000001,cy)],.00019 if on else .0000001,rgb(0xaaa799))
 for side in (-1,1):
  on=expression=="rage";x=side*w*.55
  # Two sharp white teeth are authored only for the explosive drawn rage variant.
  pts=[(x-.008,cy+.006),(x+.008,cy+.006),(x,cy-.015)] if on else [(0,cy),(.0000001,cy),(0,cy-.0000001)]
  feature("rage_fang_"+str(side),pts,[(0,1,2)],WHITE)
 # Later colour layers sit in front; keep ordering stable for morph interpolation.
 for label in ["teeth","tongue"]+["tooth_line_"+str(k) for k in range(5)]+["rage_fang_"+str(s) for s in (-1,1)]:
  for i in range(*ranges[label]):
   x,y,z=verts[i];verts[i]=(x,y,z-(.00080 if label.startswith("tooth_line") else .00035))
 return verts,[(a,c,b) for a,b,c in faces],colours,material_ids,features,ranges
def manual_face(key,verts,faces,colours,expression,amount,ranges):
 interleaved=[]
 for i,(p,col) in enumerate(zip(verts,colours)):interleaved.extend((*p,0,0,-1,(i+.5)/len(verts),.5,*col))
 FACE_MODELS["yunmi_"+key]={"parts":[{"slot":"face","vertices":lib["encode"]("f",interleaved),
  "indices":lib["encode"]("I",[i for tri in faces for i in tri])}],
  "source":{"revision":6,"expression":expression,"blink":amount,"nose":False,"topology":"fixed; reference-authored eye/mouth silhouettes"},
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
n=new("face_neutral");vv,ff,cc,mi,features,ranges=neutral
o=mesh(n,"face","Yunmi reference-authored face - no nose",vv,ff,WHITE,consistent=False)
o.data.materials.clear()
for label,col,first,last in features:o.data.materials.append(lib["material"]("face",col))
for polygon,idx in zip(o.data.polygons,mi):polygon.material_index=idx
o.shape_key_add(name="Basis",from_mix=False)
for expression in EXPRESSIONS:
 for suffix,label in [("","Open"),("_blink3","Blink")]:
  key=o.shape_key_add(name=expression+"_"+label,from_mix=False);key.value=0
  for v,p in zip(key.data,FACE_POSITIONS["face_"+expression+suffix]):v.co=blender_point(p)
for label,axis,amount in [("Gaze_X",0,.006),("Gaze_Y",1,.003)]:
 key=o.shape_key_add(name=label,from_mix=False);key.value=0
 for tag in ("left","right"):
  for i in range(*ranges["pupil_"+tag]):key.data[i].co[axis if axis==0 else 2]+=amount
for label,tag in [("Blink_L","left"),("Blink_R","right")]:
 key=o.shape_key_add(name=label);closed=FACE_POSITIONS["face_neutral_blink3"]
 for feature in ("eye_"+tag+"_white","eye_"+tag+"_upper","eye_"+tag+"_lower","eyelash_"+tag,"pupil_"+tag):
  for i in range(*ranges[feature]):key.data[i].co=blender_point(closed[i])
ASSETS[n]["source_only"]=True
ASSETS["yunmi_shirt"]["anchors"].update({"expressions":EXPRESSIONS,"blink":{"close":.065,"hold":.035,"open":.105,"interval":[2.9,5.1],"frames":4},
 "face":{"landmarks":META["face"],"vertices":len(vv),"ranges":ranges,"interpolation":"continuous fixed-topology reference-authored morphs"},
 "voice":json.loads((ROOT/"assets/audio/yunmi/Manifest.json").read_text(encoding="utf8"))})
