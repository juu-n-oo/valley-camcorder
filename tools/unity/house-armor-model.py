from gbb_art import *
from math import sin,cos,pi
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/HouseArmor'
dest.mkdir(exist_ok=True)
# Local Y up, front +Z. Suffix is paint channel.
def orb(k,x,y,z,w,h,d):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=18,location=(-x,-z,y))
 bpy.context.object.scale=(w/2,d/2,h/2)
 bpy.ops.object.shade_smooth()
 finish(k)
def cone(k,x,y,z,r,t,h):
 bpy.ops.mesh.primitive_cone_add(vertices=36,radius1=r,radius2=t,depth=h,location=(-x,-z,y))
 finish(k,.016)
def ring(k,x,y,z,r,n=32,side=False,lobe=0):
 pts=[]
 for j in range(n+1):
  a=j*2*pi/n;b=r*(1+lobe*cos(5*a));u=b*cos(a)
  pts.append((x if side else x+u,y+b*sin(a),z+u if side else z))
 cord(k,pts,.036)
for i,(nose,tail) in enumerate([(670,810),(880,880),(435,890),(910,730),(570,745)],1):
 k='H'+str(i)
 outline(k+'Body',[(-1720,340),(-1820,510),(-1700,tail),(-1020,830),(665,830),(1550,nose+70),(1880,nose),(1910,370),(1710,300)],1.74,edge=.082)
 box(k+'Trim',0,.37,1.85,1.83,.125,.17,.05)
 box(k+'Trim',0,.41,-1.785,1.79,.13,.115,.045)
 box(k+'Dark',0,.575 if i!=3 else .415,1.902,.875,.205 if i!=3 else .103,.065,.032)
 if i==4:
  box(k+'Chrome',0,.675,1.91,.54,.69,.15,.07)
  for j in range(-4,5): box(k+'Dark',j*.051,.68,1.99,.028,.58,.02,.009)
 if i==2:
  for j in range(2):box(k+'Chrome',0,.565+j*.085,1.939,.78,.014,.014)
 if i==3:box(k+'Body',0,.925,-1.63,1.8,.1,.29,.042)
 for a in [-1,1]:
  if i!=3: box(k+'Dark',a*.644,nose*.001-.087,1.879,.411,.205,.102,.043)
  for z in [-1.2,1.19]:
   cord(k+('Body' if i!=2 else 'Trim'),[(a*.868,.388+.446*sin(j*pi/18),z+.48*cos(j*pi/18)) for j in range(19)],.082 if i!=4 else .124)
  if i==4:
   orb(k+'Body',a*.678,.64,1.24,.63,.65,1.12)
   for j in range(7):box(k+'Trim',a*.873,.862,1.03+j*.057,.02,.121,.02)
# Cab floor, posts, open front, working left door (hinge at -1.1)
box('BaseDark',0,.83,-.32,1.65,.085,2.04,.035)
box('BaseWall',0,1.495,-1.32,1.67,1.31,.096,.045)
box('BaseWall',.8,1.49,-.784,.081,1.3,1.025,.035)
box('BaseWall',-.8,1.49,-1.212,.081,1.3,.228,.03)
for a in [-1,1]:
 for z in [-1.28,-.248,.625]:
  box('BaseWall',a*.79,1.502,z,.128,1.33,.116,.035)
  for y in [.928,1.987]:
   box('BaseTrim',a*.79,y,z,.176,.126,.15,.017,.13)
 for y,h in [(1.027,.343),(2.015,.271)]:
  box('BaseWall',a*.792,y,.19,.109,h,.88,.02)
 box('BaseChrome',a*.894,.588,-.446,.212,.063,1.026,.02)
box('BaseWall',0,2.097,.624,1.52,.146,.118,.035)
box('DoorDoor',0,.637,.393,.096,1.265,.778,.047)
orb('DoorGold',-.073,.56,.678,.134,.108,.111)
for j in range(1,6):
 k='C'+str(j)
 for a in [-1,1]:
  if j==1:
   for m in [-1,1]:box(k+'Frame',a*.872,1.53,.19+m*.391,.054,.714,.154,.026)
   for m in range(6):box(k+'Wall',a*.837,1+m*.2,-1.21,.039,.174,.182,.012)
  if j!=3:ring(k+'Frame',a*.861,1.535,.19,.355,4 if j==1 else 8 if j==5 else 32,True,.14 if j==4 else 0)
  if j==3:
   for z in [-1.28,.62]:
    cone(k+'Wall',a*.745,2.14,z,.174,.208,.324)
    cone(k+'Roof',a*.745,2.465,z,.278,.027,.39)
    orb(k+'Gold',a*.745,2.69,z,.125,.125,.125)
   for m in range(5):box(k+'Wall',a*.783,2.262,-.97+m*.338,.168,.232,.176,.022)
  if j==4:
   for m in range(3):
    z=-.084+.274*m
    orb(k+'Green',a*.858,.99,z,.11,.184,.235)
    for b in range(5):orb(k+'Gold',a*.922,1.044+.046*sin(b*1.257),z+.046*cos(b*1.257),.058,.063,.063)
 if j!=5:
  ring(k+'Frame',0,1.59,-1.396,.265,32 if j!=1 else 4,False,.15 if j==4 else 0)
  pin(k+'Dark',0,1.59,-1.38,.253,.028)
 if j<=2:
  def arch(x):return 2.53-(abs(x)*.47 if j==1 else .474*x*x)
  pts=[(x,arch(x)) for x in [m*.09 for m in range(-10,11)]]
  outline(k+'Wall',[(int(x*915),int(y*990)) for x,y in pts]+[(738,2040),(-738,2040)],2,-.329,.012,True)
  outline(k+'Roof',[(int(x*1000),int(y*1000)) for x,y in pts]+[(int(x*1000),int(y*1000-95)) for x,y in reversed(pts)],2.32,-.329,.018,True)
  for m in range(9):cord(k+'Roof',[(x,y,-1.456+m*.282) for x,y in pts],.021)
  if j==2:
   pin(k+'Gold',0,2.268,.712,.112,.052)
   for m in range(8):orb(k+'Gold',.158*cos(m*.785),2.268+.158*sin(m*.785),.708,.059,.062,.062)
 if j==3:
  box(k+'Wall',0,2.125,-.33,1.72,.17,2.13,.038)
  for a in [-1,1]:
   for m in range(-1,2):box(k+'Wall',m*.324,2.262,a*.98-.33,.178,.225,.151,.024)
  outline(k+'Gold',[(-155,2110),(-203,2280),(-85,2210),(0,2330),(85,2210),(203,2280),(155,2110)],.084,.771,.014,True)
 if j==4:
  orb(k+'Roof',0,2.158,-.337,2.178,.969,2.769)
  orb(k+'Ivory',0,2.02,-.337,2.09,.41,2.665)
  for m in range(10):
   a=m*pi/5
   orb(k+'Ivory',.865*sin(a),2.428,-.337+1.101*cos(a),.324,.168,.337)
 if j==5:
  orb(k+'Roof',0,2.146,-.33,2.12,.39,2.662)
  orb(k+'Frame',0,2.27,-.33,1.127,.668,1.43)
  cord(k+'Trim',[(.55,2.22,-1),(.55,2.52,-1.17)],.021)
  orb(k+'Red',.55,2.52,-1.17,.121,.121,.121)
  for m in range(3):
   a=m*pi/3
   cord(k+'Gold',[(.392*cos(t)*cos(a)-.135*sin(t)*sin(a),1.535+.392*cos(t)*sin(a)+.135*sin(t)*cos(a),-1.398) for t in [u*pi/20 for u in range(41)]],.019)
for j in range(1,6):
 k='W'+str(j)
 pin(k+'Tire',0,0,0,.366,.271,True)
 pin(k+'Rim',.137,0,0,.217,.041,True)
 ring(k+('Ivory' if j==4 else 'Tire'),.129,0,0,.271,32,True)
 orb(k+'Chrome',.165,0,0,.123,.201,.201)
 for m in range(5 if j!=5 else 12):
  a=m*2*pi/(5 if j!=5 else 12)
  if j in [3,5]:box(k+'Chrome',.167,.131*cos(a),.131*sin(a),.035,.18,.05,.012,a)
  else:pin(k+'Trim',.161,.147*cos(a),.147*sin(a),.023,.016,True)
 if j in [2,5]:
  for m in range(20):box(k+'Tire',0,.359*cos(m*pi/10),.359*sin(m*pi/10),.29,.037,.076,.012,m*pi/10)
box('TrackTire',0,0,0,.314,.082,.149,.016)
box('TrackTrim',0,-.044,0,.252,.022,.09,.009)
box('SeatDark',-.409,1.227,-.511,.553,.764,.149,.056)
box('SeatDark',-.409,1.015,-.233,.57,.14,.58,.051)
ring('HelmTrim',0,0,0,.209)
box('HelmTrim',0,0,0,.423,.043,.046,.012)
pin('HelmChrome',0,0,.103,.041,.257)
pin('CannonTrim',0,0,.65,.096,1.3)
pin('CannonChrome',0,0,1.284,.112,.067)
pin('CannonDark',0,0,1.319,.087,.014)
pin('FlameTrim',0,0,.43,.078,.86)
cone('BellChrome',0,0,0,.081,.202,.545)
pin('FlameDark',0,0,1.408,.176,.01)
pin('GunTrim',0,0,.537,.04,1.074)
pin('GunGold',0,0,1.078,.046,.077)
pin('PowderRed',0,0,.287,.057,.575)
pin('RocketIvory',0,0,.46,.069,.92)
pin('RocketFrame',0,0,.91,.07,.143)
orb('RocketDark',0,0,1,.136,.136,.381)
box('RackChrome',0,-.085,.563,.662,.031,1.124,.015)
orb('BallIvory',0,0,0,.176,.176,.176)
pin('BallDark',0,0,.078,.042,.016)
box('PopupBody',0,0,0,.394,.235,.272,.039)
box('LensIvory',0,0,0,.291,.148,.062,.026)
pin('RoundIvory',0,0,0,.11,.057)
box('MarkerGold',0,0,0,.129,.058,.049,.015)
# Coachwork, door inlays and window surrounds
for j in range(1,6):
 k='D'+str(j)
 for m in range(1,5):box(k+'Door',-.048,.625,.158*m,.018,1.18,.133,.009)
 for y in [.238,.968]:box(k+'Chrome',-.057,y,.042,.036,.086,.149,.014)
 if j==1:
  for y in [.718,.969]:
   for z in [.251,.523]:box(k+'Dark',-.067,y,z,.029,.206,.218,.014)
 elif j==5:
  pin(k+'Dark',-.059,.95,.39,.153,.032,True)
  ring(k+'Chrome',-.078,.95,.39,.153,32,True)
  ring(k+'Gold',-.081,.423,.393,.136,32,True)
  for m in range(3):box(k+'Gold',-.08,.423,.393,.03,.29,.029,.01,m*pi/3)
 else:
  if j==2:shape=[(.4+.173*(1 if m%2==0 else .5)*sin(m*pi/5),.91+.173*(1 if m%2==0 else .5)*cos(m*pi/5)) for m in range(10)]
  elif j==3:shape=[(.39+.011*sin(t)**3*16,.93+.011*(13*cos(t)-5*cos(2*t)-2*cos(3*t)-cos(4*t))) for t in [m*pi/20 for m in range(40)]]
  else:shape=[(.397+u,.89+v) for u,v in [(-.17,.1),(-.04,.039),(0,-.078),(.045,.076),(.185,.151),(.148,0),(0,-.124),(-.143,-.04)]]
  outline(k+'Dark',[(x*1000,y*1000) for x,y in shape],.024,-.066,.004)
 for a in [-1,1]:
  if j==3:
   for m in range(7):
    for z in [-1.2,-.244,.62]:box('C3Wall',a*.851,.94+m*.169,z,.057,.148,.178,.014)
   cord('C3Frame',[(a*.881,1.214,.532),(a*.881,1.214,-.152),(a*.881,1.587,-.152),(a*.881,1.916,.19),(a*.881,1.587,.532),(a*.881,1.214,.532)],.034)
  if j in [1,2]:
   for m in range(10):
    if j==1:box('C1Wall',a*.841,.926+.124*m,-.779,.028,.109,.927,.009)
    else:box('C2Wall',a*.841,1.471,-1.207+.094*m,.027,1.22,.08,.009)
  if j==5:
   for m in range(5):box('C5Trim',a*.857,1.352+m*.09,-.757,.041,.032,.484,.012)
  cord('H'+str(j)+'Chrome',[(a*.88,.46,-.81),(a*.88,.46,.79)],.017)
  for z in [-.24,.628]:
   box('BaseTrim',a*.863,.833,z,.064,.27,.13,.012,.126)
   pin('BaseChrome',a*.897,.836,z,.024,.024,True)
  for m in range(3):
   box('H'+str(j)+'Trim',a*.88,.568,.522+m*.08,.022,.116,.028,.008,.226)
# Lens sockets and dashboard
box('BaseDark',0,.954,.554,1.49,.202,.225,.046)
for x in [-.51,-.305]:
 pin('BaseChrome',x,1.054,.433,.094,.021)
 pin('BaseDark',x,1.054,.418,.083,.021)

export(dest/'HouseArmor.fbx')
foley(dest,173,{'Slam':[(0,.22,123,1,2),(.06,.18,430,.45,0)],'Boom':[(0,.39,79,1.65,2),(.027,.36,126,.73,3)],'Jet':[(0,.36,300,1,3)],'Pop':[(0,.13,308,1,0)]})
t=np.arange(44100)/44100
for name,freq in [('Motor',[96,192,487,768])]:
 a=sum(np.sin(t*2*pi*f)/(1+i*.48) for i,f in enumerate(freq))
 with wave.open(str(dest/(name+'.wav')),'wb') as f:
  f.setparams((1,2,44100,0,'NONE','NONE'));f.writeframes((a*9800).astype('<i2').tobytes())
