"""Scout fleet. Blender model coordinates use metres, +Z forward in Unity."""
from gbb_art import *
from math import pi,sin,cos
dest=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/Scout'
dest.mkdir(exist_ok=True)
def oval(k,x,y,z,w,h,d):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=28,ring_count=16,location=(-x,-z,y))
 bpy.context.object.scale=(w/2,d/2,h/2)
 bpy.ops.object.shade_smooth()
 finish(k)
def disc(k,x,y,z,r,h):
 bpy.ops.mesh.primitive_cylinder_add(vertices=40,radius=r,depth=h,location=(-x,-z,y))
 finish(k,.008)
def star(k,x,y,z,r):
 outline(k,[(1000*(z+sin(t*pi/5)*r*(.53 if t%2 else 1)),1000*(y+cos(t*pi/5)*r*(.53 if t%2 else 1))) for t in range(10)],.026,x,.009)
def grille(x,z,r,classic):
 disc('BonnetTrim',x,1.072,z,r,.059)
 disc('BonnetDark',x,1.107,z,r*.89,.023)
 for j in range(-4,5):
  box('BonnetTrim',x+j*r*.17,1.126,z,.023,.018,r*1.54*cos(j*.2),.006)
 for j in range(5):
  a=j*2*pi/5
  box('BonnetTape',x+r*cos(a),1.125,z+r*sin(a),.164,.025,.089,.009)
  bpy.context.object.rotation_euler.z=a+.08
# Moving panels authored relative to each hinge and mirrored on assembly.
box('PanelBody',0,.816,-.451,.085,.692,.892,.04)
box('PanelTrim',.054,1.126,-.701,.034,.053,.175,.016)
box('PanelDark',-.052,.872,-.438,.044,.432,.812,.037)
box('PanelTrim',-.092,1.008,-.555,.072,.057,.328,.014)
box('PanelRoof',0,1.777,-.451,.092,.059,.896,.022)
for z in [-.025,-.877]:box('PanelRoof',0,1.46,z,.072,.655,.047,.017)
box('SlideGlass',0,1.46,-.451,.018,.588,.815,.008)
pin('WinderChrome',0,0,0,.046,.046,True)
box('WinderChrome',-.021,-.056,0,.032,.132,.034,.014)
pin('WinderGold',-.052,-.121,0,.035,.081,True)
pin('ShieldTrim',.066,.824,-.45,.308,.054,True)
pin('ShieldDark',.098,.824,-.45,.273,.021,True)
box('VentDark',.066,.824,-.45,.058,.373,.55,.026)
for j in range(-3,4):
 box('VentTrim',.105,.824+j*.048,-.45,.029,.021,.52,.007)
 box('ShieldTrim',.12,.824+j*.057,-.45,.022,.023,.443,.009,.5)
for a in [-1,1]:
 for b in [-1,1]:
  box('ShieldTape',.122,.824+.207*a,-.45+.202*b,.03,.14,.09,.009,-a*b*.55)
  box('VentTape',.128,.824+.169*a,-.45+.25*b,.03,.072,.181,.008,-a*b*.46)
# Four bucket seats, rear-view mirror, instrument cluster and taped firing box.
box('ChairTrim',0,.676,0,.632,.151,.614,.066)
box('ChairDark',0,.996,-.278,.607,.684,.125,.058,-.09)
box('ChairTrim',0,1.413,-.317,.391,.261,.146,.059)
for a in [-1,1]:box('ChairTrim',a*.237,1.034,-.214,.091,.53,.101,.042)
box('CabDark',0,.411,-.169,1.768,.151,2.271,.063)
box('CabTrim',0,1.037,.777,1.7,.232,.254,.055)
box('CabTrim',0,1.654,.682,.332,.11,.065,.031)
box('CabChrome',0,1.654,.641,.294,.081,.012,.006)
box('CabDark',0,1.731,.686,.025,.126,.025)
for x in [-.499,-.314]:
 pin('CabChrome',x,1.13,.643,.084,.04)
 pin('CabDark',x,1.13,.619,.077,.016)
 cord('CabRed',[(x,1.13,.606),(x+.031,1.169,.606)],.006)
box('CabDark',0,1.209,.75,.254,.123,.218,.023)
for a in [-1,1]:
 box('CabTape',a*.091,1.275,.746,.036,.009,.245,.003)
 box('CabTape',a*.091,1.202,.631,.036,.156,.011,.004,-.082)
 cord('CabRed',[(.12*a,1.23,.729),(.24*a,1.25,.748),(.53*a,1.18,.79),(.716*a,1.207,.835),(.832*a,1.31,.884),(.938*a,1.266,1.026),(.883*a,1.143,1.18)],.016)
disc('SwitchRed',0,0,0,.063,.049)
box('ScreenGlass',0,1.468,.806,1.668,.653,.018,.007,-.31)
# Bonnet rocket local origin at tail.
pin('DartIvory',0,0,.396,.044,.793)
pin('DartTrim',0,0,.021,.056,.079)
oval('DartRed',0,0,.802,.092,.092,.277)
for a in [-1,1]:
 outline('DartRed',[(30,0),(30,108*a),(208,0)],.014)
 box('CabTrim',a*.874,1.081,1.39,.099,.13,.075,.018)
# Coachwork families with six different front/rear profiles.
for i in range(2,8):
 k='S'+str(i)
 rear={2:-1.71,3:-1.587,4:-1.66,5:-1.482,6:-1.116,7:-1.095}[i]
 nose=[0,0,.838,.798,.985,.697,.653,.839][i]
 edge=.035 if i in [2,4] else .089
 outline(k+'Body',[(795,390),(795,1060),(1240,1055),(1710,int(nose*1000)+73),(1900,int(nose*1000)),(1910,395)],1.79,edge=edge)
 box(k+'Body',0,.742,-1.492,1.77,.701,.779,edge)
 box(k+'Body',0,.597,-1.01,1.73,.37,.269,.046)
 box(k+'Accent',0,.444,1.86,1.867,.226,.258,.074)
 box(k+'Accent',0,.451,-1.827,1.884,.253,.263,.072)
 box(k+'Trim',0,.575,-1.943,.477,.141,.042,.018)
 if i==7:
  box(k+'Accent',0,1.031,-1.533,1.602,.15,.563,.042)
  box(k+'Dark',0,1.111,-1.533,1.472,.016,.452,.008)
 if i==6:
  box(k+'Accent',0,1.183,-1.803,1.668,.095,.174,.043)
  for a in [-1,1]:box(k+'Accent',a*.657,1.11,-1.803,.119,.144,.117,.023)
 if i in [2,3,6,7]:
  box(k+'Trim',0,.655,1.918,.784,.146,.058,.025)
  for j in range(3):box(k+'Dark',0,.614+j*.042,1.953,.719,.023,.025,.008)
 elif i==4:
  for j in range(-2,3):box(k+'Dark',j*.127,.743,1.914,.078,.269,.045,.022)
 else:pin(k+'Dark',0,.642,1.918,.108,.047)
 box(k+'Roof',0,1.842,.192,1.79,.113,1.105,.052)
 box(k+'Roof',0,1.841,(rear-.966)/2,1.77,.109,-rear-.966,.043)
 box(k+'Glass',0,1.454,rear,1.687,.668,.03,.011)
 box(k+'Body',0,1.124,rear,1.728,.135,.102,.041)
 for a in [-1,1]:
  box(k+'Roof',a*.689,1.842,-.663,.422,.111,.735,.048)
  box(k+'Trim',a*.493,1.894,-.658,.049,.049,.663,.021)
  box(k+'Trim',0,1.894,-.658+.318*a,.989,.049,.048,.019)
  box(k+'Roof',a*.864,1.45,.808,.099,.749,.095,.032,-.31)
  box(k+'Roof',a*.851,1.448,rear,.121,.801,.13,.055)
  box(k+'Glass',a*.856,1.472,(rear-1.046)/2,.026,.6,-rear-1.046,.012)
  box(k+'Accent',a*.88,.403,-.14,.122,.15,1.898,.04)
  box(k+'Trim',a*.989,1.241,.735,.204,.156,.115,.049)
  for z in [-1.34,1.34]:
   cord(k+('Accent' if i in [4,7] else 'Body'),[(a*.861,.38+.456*sin(t*pi/24),z+.434*cos(t*pi/24)) for t in range(25)],.073)
  if i!=2:
   star(k+'Gold',a*.891,.948,-1.441,.106)
   star(k+'Red',a*.891,.911,-1.652,.055)
  if i==5:
   cord(k+'Body',[(a*.872,1.12,-1.823),(a*.872,1.478,-1.71),(a*.872,1.744,-1.481),(a*.872,1.811,-1.203)],.112)
  if i==6:cord(k+'Body',[(a*.843,1.803,-1.061),(a*.843,1.042,-1.699)],.069)
  if i==2:box(k+'Chrome',a*.805,1.801,-.462,.049,.094,2.119,.023)
star('BadgeAccent',.171,0,0,.195)
grille(0,1.397,.353,False)
export(dest/'Scout.fbx')
