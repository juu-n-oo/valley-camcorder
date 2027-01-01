"""Gondola, gallery, holds and moving hardware."""
from airship_kit import *
# Each character keeps the dimensions fitted to its own source, including
# the slight flattening of the panel cross-section in the direction of flight.
SOURCE=json.loads((here/'airship_curves.json').read_text(encoding='utf8'))
def cloth_head(s,bear):
 data=SOURCE['Bear' if bear else 'Rabbit']
 rows=data['loft']
 # Redistribute height near the crown so the pole has a round tangent.
 scale=21.48 if bear else 23.85
 y0=8.21
 ht=8.43 if bear else 6.76
 rx=[(t,x*scale) for t,x,z in rows]
 rz=[(t,z*scale) for t,x,z in rows]
 body='a75aa8' if bear else 'ffab14'
 blush='ec2942'
 face='eedbdd' if bear else 'ffe1c0'
 iris=(MET,'29181a' if bear else '41201a')
 earskin='e7c3d3' if bear else 'ef4241'
 def panel(a,t,lift=.0):
  seam=(.024*cos(20*a)+.006*cos(40*a))*ease(.0,.2,t)
  k=ease(0,.18,t)
  return (((curve(rx,t)-seam*(1-t))*k+4.45*(1-k)+lift)*sin(a),y0+ht*t,((curve(rz,t)-seam*(1-t))*k+4.45*(1-k)+lift)*cos(a))
 def shell(u,v):return panel(TAU*u-pi,sin(v*pi*.5))
 s.grid(lambda u,v:(CLOTH,shade(body,.95+.05*v+.023*cos(TAU*20*u))),160 if s.near else 60,54 if s.near else 18,shell,wrap=True)
 # Distinct gores are drawn by the cloth material. Five service
 # patches sit on the curvature, each with rolled edges and brass studs.
 for a,t in [(.02,.865),(1.18,.69),(-1.08,.207),(-2.2,.72),(2.37,.34)]:
  def patch(u,v):
   return panel(a+(u-.5)*.204,t+(v-.5)*.076,.025)
  s.grid((QUILT,'c9915b'),5,4,patch)
  if s.near:
   corners=[patch(.045,.05),patch(.955,.05),patch(.955,.95),patch(.045,.95)]
   for q in corners:s.ball(brass,q,.037,7,5)
   s.cable(bronze,[patch(u,v) for u,v in ((0,0),(.5,0),(1,0),(1,.5),(1,1),(.5,1),(0,1),(0,.5))],.012,5,True)
 for sign in signs():
  # Ears are closed, stuffed rear panels; the coloured centre is
  # inset on the forward face and never duplicated on the back.
  p=(sign*(3.47 if bear else 2.28),16.21 if bear else 15.67,-.14)
  size=(1.88,2.04,.97) if bear else (1.69,3.21,1.41)
  angle=-sign*(.59 if bear else .377)
  s.ball((QUILT,body),p,size,42 if s.near else 18,28 if s.near else 12,t=angle)
  def inner(u,v):
   a=TAU*u;d=.001+.998*v
   x=sin(a)*d*(.707 if bear else .59)
   y=cos(a)*d*(.703 if bear else .859)
   z=sqrt(max(.001,1-x*x-y*y))
   x*=size[0];y*=size[1];z=z*size[2]+.019
   return p[0]+cos(angle)*x-sin(angle)*y,p[1]+sin(angle)*x+cos(angle)*y,p[2]+z
  s.grid((QUILT,earskin),32 if s.near else 16,10 if s.near else 5,inner,wrap=True)
  if s.near:s.cable((QUILT,shade(body,.92)),[inner(i/44,1) for i in range(44)],.05,7,True)
  eye=panel(sign*(.361 if bear else .416),.601 if bear else .606,.04)
  if bear:
   s.cable(iris,[(eye[0],eye[1]+j,eye[2]-.15*j) for j in (-.65,.65)],.296,24)
   for j in (-.65,.65):s.ball(iris,(eye[0],eye[1]+j,eye[2]-.15*j),(.292,.31,.298),20,10)
  else:
   s.ball(iris,eye,(.475,.65,.238),24,12,t=sign*.17,yaw=sign*24)
   def cheek(u,v):
    a=TAU*u;d=.001+v*.998
    return panel(sign*.802+.259*d*sin(a),.369+.171*d*cos(a),.033)
   s.grid((QUILT,blush),34 if s.near else 18,7 if s.near else 4,cheek,wrap=True)
 # One shared centre line. Double cheeks and two separate FBX noses
 # are replaced by one projection. There is no mirrored rear decal.
 y=10.59 if bear else 9.91
 z=4.62 if bear else 4.485
 width=2.07 if bear else 2.485
 s.ball((QUILT,face),(0,y,z),(width,1.45 if bear else 1.62,1.13),48 if s.near else 22,28 if s.near else 12)
 if bear:
  s.ball(iris,(0,y+.798,z+.915),(.922,.57,.51),30,16)
 else:
  s.ball(iris,(0,y+.94,z+.96),(.479,.269,.281),26,12)
  def mouth(x,v):
   return (x,y+v,z+1.13*sqrt(max(.001,1-(v/1.62)**2-(x/width)**2))+.066)
  s.cable(iris,[mouth(0,.83),mouth(0,.548)],.092,10)
  for sign in signs():
   line=[mouth(sign*.557*(1-cos(i*pi*.974/18)),.548-.442*sin(i*pi*.974/18)) for i in range(19)]
   s.cable(iris,line,.093,10);s.ball(iris,line[-1],.093,10,6)
 # Closed annular skirt with an open throat. A second inner surface
 # lines the balloon, and the apex is far above the tip of the flame.
 def skirt(u,v):
  a=TAU*u
  r=1.29+(1-(1-v)**1.4)*(4.45-1.29)
  return (r*sin(a),6.77+1.46*(v**1.78),r*cos(a))
 s.grid(lambda u,v:(QUILT,shade('744124',.92+.09*cos(20*TAU*u))),100 if s.near else 40,12 if s.near else 5,skirt,wrap=True)
 s.grid((QUILT,'7f4324'),64,8,lambda u,v:tuple(q*.935 if i!=1 else q+.048 for i,q in enumerate(skirt(u,v))),flip=True,wrap=True)
 s.grid((QUILT,shade(body,.52)),48,16,lambda u,v:tuple(q*.935 if i!=1 else q for i,q in enumerate(shell(u,v))),flip=True,wrap=True)
 s.ring(brass,(0,6.784,0),(0,1,0),1.25,.109,52,8)
 s.ring(bronze,(0,8.15,0),(0,1,0),4.458,.185,80,9)
 s.ring(gold,(0,8.29,0),(0,1,0),4.475,.069,80,7)
 if s.near:
  for j in range(20):
   s.cable(bronze,[skirt(j/20,k/10) for k in range(11)],.04)
   a=unit(j,20);s.ball(brass,(4.62*sin(a),8.16,4.62*cos(a)),.059,8,5)

LOFT=[((v[0]-.07)/.141,(v[1]+w[1])*.5*20.1) for v,w in zip(SOURCE["Bear"]["hull"],SOURCE["Rabbit"]["hull"])]
def edge(z):
 return 3.25*max(.000002,1-abs(z/8.98)**3.36)**.455
def curl(z):return 1.47*clamp((abs(z)-6.61)/2.37,0,1)**3.14
def sweep(u,v):
 a=TAU*u-pi
 x=sin(a);z=cos(a)
 d=(8.98-2.13*(1-v)**2)
 r=curve(LOFT,v)
 z*=d
 return (math.copysign(r*(1-abs(z/d)**3.36)**.455,x),
         -3.525+v*3.515+curl(z)*v*v,z)
def shell_plates(s,hit=False):
 s.grid((WAVE,'c92721'),144 if s.near else 64,24 if s.near else 12,sweep,wrap=True)
 s.grid(bronze,60,3,lambda u,v:(sweep(u,0)[0]*(1-v*.9998),-3.525-v*.045,sweep(u,0)[2]*(1-v*.9998)),flip=True,wrap=True)
 if hit:return
 for y,rad,c in [(0,.158,gold),(-.156,.075,bronze),(-.26,.042,gold)]:
  n=144 if s.near else 72
  path=[(sweep(i/n,1)[0],sweep(i/n,1)[1]+y,sweep(i/n,1)[2]) for i in range(n)]
  s.cable(c,path,rad,9 if s.near else 5,True)
 for d in signs():
  # Curl and gilt fore/aft calipers. Seen end-on, the two lobes
  # meet above one blue eye. The stern intentionally has no lens.
  for k in signs():
   path=[]
   for j in range(43):
    u=j/42;a=TAU*1.31*u+.14;r=.499-.43*u
    path.append((k*(.53+.042*cos(a)),1.382+r*sin(a),d*(8.886+r*cos(a))))
   s.cable(gold,path,lambda u:.139-.057*u,10)
   s.ball(brass,path[-1],.091,10,6)
   s.cable(gold,[(k*.56,1.46,8.86*d),(k*.79,1.06,8.78*d),(k*1.18,.64,8.507*d)],.156,10)
  s.rod(gold,(-.54,1.386,8.886*d),(.54,1.386,8.886*d),.421,n=24)
  if s.near:
   for x in [-.344,-.1,.10,.344]:
    s.ring(brass,(x,1.386,8.886*d),(1,0,0),.425,.031,28)
   for j in range(62):
    z=8.773*(j/61*2-1)
    x=edge(z)*1.023
    s.ball(bulb,(x*d,curl(z)+.007,z),.069,8,5)
  # Raised medallions on either flank, fitted to the waterline.
  for i,z in enumerate((1.27,2.75,4.19)):
   sy=-1.026+.03*i
   x=(edge(z)-.025)*d
   yaw=d*(90-2.55*i*i)
   s.frame((x,sy,z),yaw)
   s.rod(bronze,(0,0,-.206),(0,0,.09),.679,.665,36)
   s.ball(red if i==1 else teal,(0,0,.083),(.631,.631,.227),28,12)
   s.ring(gold,(0,0,.113),(0,0,1),.634,.054,36)
   s.ball(brass,(0,0,.305),(.235,.235,.125),18,10)
   for b in range(8):
    a=unit(b,8)
    s.cable(gold,[(r*sin(a),r*cos(a),.095+.226*sqrt(1-(r/.64)**2)) for r in [.21,.39,.5,.548,.59,.626]],.036,6)
   s.frame()
 # Flanged seat of the camera and turret bearing.
 for r,z,col in [(.518,8.566,iron),(.477,8.694,bronze),(.423,8.765,brass)]:
  s.rod(col,(0,-.81,z-.137),(0,-.81,z),r,n=36)
 s.ring(iron,(0,-.81,8.75),(0,0,1),.367,.066,40)
 s.ball((LIT,'ef280e'),(0,-1.436,8.692),.075)
 s.rod(iron,(0,-3.391,0),(0,-3.645,0),1.772,n=48)
 s.ring(bronze,(0,-3.575,0),(0,1,0),1.744,.082,52)
 if s.near:
  for j in range(28):
   a=unit(j,28)
   s.ball(brass,(1.755*sin(a),-3.584,1.755*cos(a)),.054,6,4)
  for j in range(10):
   a=unit(j,10)
   s.ball(brass,(.46*sin(a),-.81+.46*cos(a),8.707),.034,6,4)
def rail(s,hit=False):
 for j in signs():
  def at(z,h,dx=0):
   return (j*(edge(z)-.065+dx),h+curl(z),z)
  for y,r,c in [(.865,.056,bolt),(.476,.036,iron),(.183,.036,iron)]:
   s.cable(c,[at(z,y) for z in np.linspace(-8.13,8.13,41 if s.near else 19)],r,9 if s.near else 6)
  for z in [-8.1,-7.08,-5.98,-4.55,-3.04,-1.47,0,1.47,3.04,4.55,5.98,7.08,8.1]:
   s.rod(iron,at(z,.029),at(z,.875),.058,n=7)
   if not hit and s.near:
    for y in [.118,.812]:s.rod(brass,at(z,y-.034),at(z,y+.032),.075,n=9)
    s.rod(bronze,at(z,-.05),at(z,.195),.095,.075,10)
  # End returns. The fronts of the curls are solid.
  for k in signs():
   for y in [.414,.836]:
    start=at(k*8.125,y)
    s.cable(iron,[start,(j*1.17,y+.409,k*8.245),(j*.39,y+.485,k*8.58)],.059)
    if not hit and s.near:
     s.rod(bronze,(j*1.17,.241,k*8.245),(j*1.17,1.24,k*8.245),.058)

HOLD=-2.38
SILL=3.12
RUN=3.36
def joinery(s,hit=False):
 if s.lod==1 and not hit:
  for a in [-1,1]:
   s.grid(wood,18,4,lambda u,v:(a*edge(16*u-8)*v,0,16*u-8),flip=a<0)
   for dx in [-.81,.81]:
    s.rod(iron,(dx,.704,3.12*a),(dx,.704,6.48*a),.054,n=5)
    for z in [3.12,6.48]:s.rod(iron,(dx,.025,z*a),(dx,.704,z*a),.044,n=5)
  return
 # Longitudinal planks stepped across each opening, thickness below
 # the finished deck. The same cut-outs are used for collision.
 rng=random.Random(300)
 end=8.19
 breaks=[0,.78,1.08,1.38,1.68,1.98,2.28,2.58,2.88,3.18,3.45]
 for j in signs():
  for i,(a,b) in enumerate(zip(breaks,breaks[1:])):
   if i==0:
    spans=[(-SILL,SILL),(SILL+RUN,end),(-end,-SILL-RUN)]
   else:spans=[(-end,end)]
   if not hit and s.near:
    if i==0:cells=np.linspace(0,.78,4)
    else:cells=[a,b]
   else: cells=[a,b]
   for q,v in zip(cells,cells[1:]):
    for lo,hi in spans:
     marks=[lo,hi]
     if s.near and not hit:
      marks.extend(np.arange(lo+rng.uniform(2.17,3.48),hi-.51,3.418))
     marks.sort()
     for za,zb in zip(marks,marks[1:]):
      limit=edge(max(abs(za),abs(zb)))+.049
      # Curve smaller strips around the sheer, without extending the
      # boards beyond the decorative outside of the launch.
      slices=max(1,math.ceil((zb-za)/.21)) if i>=3 else 1
      c=colours((WOOD,'b07748'),rng.uniform(.8,1.17))
      gap=.002 if s.near and not hit else 0
      for z in np.linspace(za,zb,slices+1)[:-1]:
       depth=(zb-za)/slices;mid=z+.5*depth
       edge1=edge(mid)+.015
       if q+.004>edge1:continue
       span=min(v,edge1)-q
       s.box(c,j*(q+span*.5),-.092,mid,span-gap*2,.184,depth-gap*.9,63 if slices==1 else 3)
      if s.near and not hit and v<limit-.07 and slices<=20:
       for z in [za+.066,zb-.066]:
        for tx in [q+.059,v-.059]:
         s.rod(iron,(j*tx,-.002,z),(j*tx,.004,z),.014,n=6)
 for d in signs():
  # Separate two full flights with a common landing and clear side exits.
  for i in range(14):
   z=(SILL+(i+.5)*RUN/14)*d;h=HOLD*(1-(i+1)/14)
   s.box(colours(wood,.9+i%2*.15),0,h-.091,z,1.554,.182,.24)
   if not hit:
    s.box(brass,0,h-.008,z-.105*d,1.534,.022,.034)
    if s.near:
     for u in [-.036,.019,.074]:
      s.box((TREAD,'3b3126'),0,h+.001,z+u*d,1.33,.009,.023)
  for j in signs():
   x=.791*j
   for k in [0,3,6,9,12,14]:
    z=(SILL+k*.24)*d
    s.rod(iron,(x,-.076,z),(x,.717,z),.032,n=7)
    if not hit:s.ball(brass,(x,.705,z),.047,9,6)
   for h in [.715,.372]:
    s.rod(bronze,(x,h,SILL*d),(x,h,(SILL+RUN)*d),.045,n=9)
   if not hit:
    s.box(plank,x,HOLD*.5,(SILL+RUN*.5)*d,.073,-HOLD,RUN)
    # Integrated descending handrail follows the tread line.
    s.rod(brass,(x*.81,HOLD+.75,SILL*d),(x*.81,.75,(SILL+RUN)*d),.036,n=9)
    for q in range(5):
     t=q*.25;z=(SILL+t*RUN)*d;h=HOLD*(1-t)
     s.rod(bronze,(x*.97,h+.15,z),(x*.81,h+.731,z),.027,n=7)
  s.rod(bronze,(-.794,.715,SILL*d),(.794,.715,SILL*d),.045,n=9)
  s.rod(iron,(-.794,.372,SILL*d),(.794,.372,SILL*d),.033,n=8)
  s.box(plank,0,-.226,SILL*d,1.63,.157,.122)
  # Close the exposed deck ends, beyond the stair landings.
  def cap(u,v):
   z=8.154+.82597*v
   return ((2*u-1)*edge(z)*1.01,curl(z)-.015,z*d)
  s.grid((WOOD,'9b532f'),10,24,cap,d>0)
  s.box(plank,0,.137,8.162*d,edge(8.162)*1.97,.62,.092)
  s.rod(bronze,(-1.79,.475,8.135*d),(1.79,.475,8.135*d),.036,n=8)
 # Common gangway. The shell itself is single-sided to outside, so
 # line the cabin with ribbed planks independently.
 s.box(wood,0,HOLD-.105,0,4.532,.21,6.68)
 if hit:return
 for i in range(-6,7):
  if abs(i)==6:
   for j in signs():s.box(plank,j*1.489,-1.268,i*.55,1.395,2.195,.09)
  s.box((TREAD,'442718'),0,HOLD+.004,i*.50,4.51,.012,.009)
  s.box(plank,0,-.24,i*.51,4.54,.12,.154)
 for j in signs():
  x=2.21*j
  for i in range(12):
   s.box(colours(wood,.55+.15*rng.random()),x,-.264-.186*i,0,.109,.182,6.62)
  for z in np.arange(-3.02,3.1,1.514):
   s.box(plank,j*2.084,-1.26,z,.17,2.31,.21)
   s.rod(wood,(j*1.971,-.97,z),(j*1.372,-.263,z),.121,n=7)
   s.box(iron,j*2.084,-2.25,z,.22,.166,.238)
   s.box((LIT,'ffc77b'),j*1.244,-.181,z,.023,.024,.491)
  for i in range(3):
   s.cable([rubber,(MET,'753519'),iron][i],[(j*(1.846+.048*i),-.405-.135*abs(sin(k*pi/8))-.065*i,-3.12+.195*k) for k in range(33)],.023)
  for z in [-2.514,2.514]:
   x=j*2.085
   s.rod(dark,(x,-1.13,z),(x,-.638,z),.139,n=8)
   s.rod((LIT,'ffb154'),(x,-1.091,z),(x,-.691,z),.147,n=10)
   for y in [-.742,-.89,-1.041]:s.ring(iron,(x,y,z),(0,1,0),.155,.014,14,5)
def helm(s):
 # One seat and an open passage on each side of it.
 s.rod(iron,(0,HOLD,0),(0,HOLD+.44,0),.085,n=12)
 s.box(dark,0,-1.97,0,.707,.137,.644)
 s.ball((QUILT,'5c3121'),(0,-1.898,0),(.393,.092,.37),20,12)
 s.box((WOOD,'643619'),0,-1.522,-.301,.718,.886,.128)
 s.ball((QUILT,'633d2b'),(0,-1.503,-.223),(.338,.453,.082),20,16)
 for j in signs():
  x=.328*j
  s.rod(iron,(x,-1.937,-.01),(x,-1.593,-.01),.039)
  s.box((QUILT,'603b2b'),x,-1.55,-.025,.124,.101,.544)
 s.box(wood,0,-1.949,.87,1.51,.88,.481)
 s.box(bronze,0,-1.494,.824,1.64,.074,.611)
 s.box(iron,0,-1.126,.965,.967,.728,.457)
 s.box(dark,0,-1.113,.725,.863,.661,.053)
 s.box((SCREEN,'498d93'),0,-1.084,.684,.746,.521,.034)
 for j in range(25):
  s.box((MET,'1e2521'),0,-.813+j*.012,1.195,.712,.005,.012)
 for j in signs():
  x=.61*j
  s.rod(iron,(x,-1.486,.719),(x,-1.217,.591),.027,n=12)
  s.ball(red if j<0 else dark,(x,-1.217,.591),.072)
  for k in range(4):
   x=(.414+.098*k)*j
   s.rod(bronze,(x,-1.518,.58),(x,-1.436,.58),.039,n=9)
   s.ball((LIT,'f85124' if k%3==1 else '67ce93'),(x,-1.431,.58),.026,8,6)
  for z in [.786,.841,.896]:
   s.box(rubber,j*.639,-1.457,z,.204,.025,.029)
  s.cable(rubber,[(j*.347,-.918,1.181),(j*.423,-1.587,1.244),(j*.694,-2.192,1.246),(j*1.776,-2.247,1.618),(j*2.071,-1.517,1.618)],.035)
 for k in range(3):
  x=.284*(k-1)
  s.box((MET,'435148'),x,-1.456,.567,.225,.041,.085)
  for i in range(4):
   s.box((LIT,'79b17f'),x-.065+i*.042,-1.434,.567,.028,.005,.051)

ARMY=(MET,'515032')
GUARD=(MET,'ad967a')
def outriggers(s):
 for d in signs():
  s.frame((0,0,0),90*d)
  s.box(iron,0,.035,3.678,1.094,.211,1.703)
  s.box(bronze,0,.152,3.728,1.009,.056,1.655)
  s.box(iron,0,-.816,3.292,.913,1.764,.147)
  for j in signs():
   x=.394*j
   s.rod(bronze,(x,-1.434,3.298),(x,-.031,4.452),.134,.11,8)
   s.rod(iron,(x,-.083,4.171),(x,-.104,3.335),.087,n=7)
   if s.near:
    for h in [-.238,-.735,-1.207]:
     s.rod(brass,(x*.67,h,3.347),(x*.67,h,3.392),.048,n=6)
  x=4.207
  for y,r,c in [(.202,.442,ARMY),(.282,.401,brass),(.366,.34,ARMY),(.47,.28,iron)]:
   s.rod(c,(0,y-.058,x),(0,y+.062,x),r,n=24)
  s.frame()
def cage(s):
 # Entire yoke rotates for steering; guard and motor stay fixed on
 # that yoke while the teal blades turn inside the guard.
 for j in signs():
  z=.298*j
  s.cable(ARMY,[(0,-1.307,0),(0,-1.052,z),(0,-.757,z*2.02),(0,-.308,z*2.22),(0,-.027,z*2.2)],.115,10)
  if s.near:
   for a in range(12):
    k=unit(a,12)
    s.rod(GUARD,(.131*cos(k),.131*sin(k),j*.444),(.83*cos(k),.83*sin(k),j*.29),.017,n=5)
    s.rod(GUARD,(.83*cos(k),.83*sin(k),j*.29),(1.213*cos(k),1.213*sin(k),.188*j),.018,n=5)
   for r in [.308,.437,.56,.675,.782,.884,.986,1.079,1.163]:
    s.ring(GUARD,(0,0,(.459-.219*r)*j),(0,0,1),r,.019,36,5)
  s.ring(brass,(0,0,.182*j),(0,0,1),1.2,.038,40,7)
  s.ring(iron,(0,0,.127*j),(0,0,1),1.225,.032,40,7)
  s.rod(iron,(0,0,j*.157),(0,0,j*.413),.17,.23,16)
  s.ball(brass,(0,0,j*.451),(.231,.231,.11),18,8)
 for a in range(12):
  k=unit(a,12)
  s.rod(bronze,(1.207*cos(k),1.207*sin(k),-.186),(1.207*cos(k),1.207*sin(k),.186),.03,n=6)
 s.rod(ARMY,(0,0,.342),(0,0,1.012),.586,.558,30)
 for z,r,c in [(.374,.563,iron),(.447,.58,brass),(.826,.577,brass),(.95,.565,iron),(1.021,.508,bronze)]:
  s.ring(c,(0,0,z),(0,0,1),r,.035,30,6)
 s.rod(dark,(0,0,1.003),(0,0,1.059),.468,n=26)
 for y in range(-3,4):s.box(ARMY,0,y*.108,1.078,.89*sqrt(1-(y/4.4)**2),.062,.064)
 if s.near:
  for a in range(12):
   k=unit(a,12)
   s.rod(brass,(.477*cos(k),.477*sin(k),1.026),(.477*cos(k),.477*sin(k),1.064),.029,n=6)
  s.cable(rubber,[(.21,-.4,.66),(.32,-.877,.719),(.181,-1.148,.62),(0,-1.261,.228),(0,-1.298,.142)],.048,8)
 s.rod(ARMY,(0,-1.470,0),(0,-1.214,0),.239,n=18)
def blade(s):
 for i in range(6):
  def vane(u,v):
   a=unit(i,6)+.446*v+.712*(u-.5)
   r=.139+v*(.994-.085*(2*u-1)**4)
   return (r*cos(a),r*sin(a),.318*(u-.5)*(.32+.68*v)+.023*sin(v*pi))
  s.grid(lambda u,v:(MET,shade('237877',.8+.2*smooth(u))),6,7,vane)
  s.grid((MET,'245c5f'),6,7,lambda u,v:(*vane(u,v)[:2],vane(u,v)[2]-.035),True)
  s.cable(teal,[vane(i/9,1) for i in range(10)],.023,5)
 s.rod(bronze,(0,0,-.21),(0,0,.214),.19,n=18)
def smooth(x):return x*x*(3-2*x)
def tether(s,hit=False):
 # Two open side paths per flank, between the fan pedestal and the
 # next stanchion. Rope eyes stay outboard of the moving deck.
 for d in signs():
  for pos in [.0,1,2,3,4,5]:
   angle=(pos+.5)*pi/6
   up=(d*4.375*sin(angle),8.017,4.375*cos(angle))
   z=[7.44,4.55,1.0,-1.,-4.55,-7.44][int(pos)]
   lo=(d*(edge(z)+.034),.286+curl(z),z)
   s.rod(rope,lo,up,.059,n=8 if s.near else 5)
   if hit:continue
   for u,v in [(up,lo),(lo,up)]:
    axis=(V(v)-V(u)).normalized()
    s.rod(bronze,V(u)-.087*axis,V(u)+.303*axis,.116,.081,9)
    s.ring(brass,V(u)+axis*.305,axis,.082,.015,12,4)
    if s.near:s.ring(brass,u,(d,0,0),.137,.035,16,6)
   s.rod(bronze,lo,(lo[0],-.01+curl(z),z),.102,n=7)
 # 4 shorter web stays supporting the burner cradle.
 for i in range(4):
  a=unit(i+.5,4)
  lo=(1.108*sin(a),4.312,1.108*cos(a))
  up=(2.535*sin(a),7.004,2.535*cos(a))
  s.rod(rope,lo,up,.043,n=7)
  if not hit:s.ball(brass,lo,.114,10,5)

def burner(s):
 s.ball(iron,(0,4.363,0),(1.088,.513,1.088),32,13)
 for y,r,c in [(4.01,.815,bronze),(4.096,.973,brass),(4.305,1.103,bronze),(4.646,.915,brass),(4.745,.894,iron)]:
  s.ring(c,(0,y,0),(0,1,0),r,.052,36,7)
 s.rod(iron,(0,4.712,0),(0,5.651,0),.533,.472,22)
 for y in [4.95,5.082,5.252,5.484,5.617]:
  s.ring(bronze,(0,y,0),(0,1,0),.511,.064,26,7)
 for y,r in [(4.87,.847),(5.22,.939),(5.59,1.023)]:
  s.ring(bronze,(0,y,0),(0,1,0),r,.044,24,6)
 for i in range(12):
  a=unit(i,12)
  def here(y,r):return (r*sin(a),y,r*cos(a))
  s.cable(bronze,[here(*p) for p in [(3.959,.557),(4.086,.925),(4.365,1.095),(4.59,.98),(4.816,.848),(5.568,1.023)]],.048,6)
  if s.near:
   s.ball(brass,here(4.303,1.108),.079,9,5)
   s.rod((LIT,'ff940f'),here(5.645,.401),here(5.675,.401),.067,n=8)
 s.rod((LIT,'ff9e38'),(0,5.65,0),(0,5.678,0),.436,n=30)
def flame(s):
 # Local Y=0 is always inside the nozzle. Never a baked flame.
 for k in range(3):
  def shape(u,v):
   a=TAU*u
   r=(.23+.081*k)*(.88+.18*sin(v*4.7)+.086*cos(5*a+v*11))*(1-.996*v**4)
   return (sin(a)*r+.102*v*sin(12*v+k),v*(1.93+.38*k+.22*sin(a*5+k)),cos(a)*r+.068*v*cos(15*v+k))
  s.grid((FIRE,['fff5a7','ffca16','fa5a13'][k]),24,9,shape,wrap=True)
def lens(s):
 s.ball(iron,(0,0,0),.382,28,16)
 for z,r,c in [(.207,.317,bronze),(.256,.306,brass),(.306,.27,dark),(.343,.249,iron)]:
  s.rod(c,(0,0,z-.053),(0,0,z+.045),r,n=32)
 s.ball((OPTIC,'0b558b'),(0,0,.38),(.219,.219,.126),32,16)
 s.ring((MET,'313540'),(0,0,.386),(0,0,1),.233,.023,36)
def turret(s):
 def surface(u,v):
  a=TAU*u;d=v*pi*.496
  return (1.607*sin(a)*cos(d),-1.456*sin(d),1.607*cos(a)*cos(d))
 s.grid((MET,'865937'),44,14,surface,flip=True,wrap=True)
 for k in range(4):
  y=.111+.33*k
  s.ring(bronze,(0,-y,0),(0,1,0),1.61*sqrt(1-(y/1.456)**2),.049,38,6)
 for i in range(12):
  if i in (0,):continue
  s.cable(iron,[surface(i/12,j/18) for j in range(18)],.038,6)
  if s.near:
   for h in [.127,.28,.437,.595]:
    s.ball(brass,surface(i/12,h),.057,7,5)
 s.ball(iron,(0,-1.416,0),(.356,.105,.356),18,7)
def bore(s):
 # Muzzle is open. Finish the return and inner dark baffle rather than
 # closing the muzzle with a metal-coloured cap.
 for z,r,end,nr,c in [(.439,.448,1.846,.405,iron),(1.394,.492,1.761,.45,bronze),(1.627,.411,2.762,.38,(MET,'a8693b')),(2.694,.451,2.873,.443,bronze)]:
  s.rod(c,(0,0,z),(0,0,end),r,nr,30,False)
 for z,r,c in [(1.683,.438,brass),(1.842,.409,bronze),(2.712,.416,brass),(2.865,.388,brass)]:
  s.ring(c,(0,0,z),(0,0,1),r,.056,32,7)
 s.rod('20170e',(0,0,2.166),(0,0,2.163),.333,n=28)
 s.grid('261a12',32,4,lambda u,v:(.331*sin(TAU*u),.331*cos(TAU*u),2.856-v*.69),True,True)
