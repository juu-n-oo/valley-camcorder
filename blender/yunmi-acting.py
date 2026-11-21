"""Reference-sheet acting poses shared by Blender, browser and Unity.

Coordinates are model metres (+Y up, -Z front). Euler values are degrees in that
same frame. The supplied skeleton remains the anatomical datum; gestures never
move the shoulder socket to compensate for an unreachable hand target.
"""
def acting_arm(wrist,pole,forward=None,up=None,curl=.24,extension=0,hand="relaxed"):
 return {"wrist":wrist,"pole":pole,"forward":forward,"up":up,"curl":curl,
         "extension":extension,"hand":hand}
def acting_pose(name,expression,hip,torso,head,left=None,right=None,stance=.012):
 return {"name":name,"expression":expression,"hip":hip,"torso":torso,"head":head,
  "left":left or acting_arm([-.163,.838,-.016],[-.20,-.08,.90]),
  "right":right or acting_arm([.163,.850,-.008],[.20,-.08,.90]),"stance":stance}

ACTING=[
 acting_pose("idle","neutral",[-.009,-.003,.002],[-.4,1.2,-1.3],[.6,-1.5,1.5]),
 acting_pose("wave","smile",[-.014,-.004,.004],[-1.5,-4,-3.5],[0,6,5],
  right=acting_arm([.305,1.432,-.115],[.75,-.65,.20],[.08,.995,-.035],[0,0,-1],.07,.2,"wave")),
 acting_pose("think","side_eye",[.012,-.005,.006],[-2,4,2],[4,-7,-5],
  left=acting_arm([-.057,1.321,-.175],[-.42,-.90,.15],[.20,.80,.48],[.8,0,-.4],.72,1,"think"),
  right=acting_arm([-.005,1.000,-.128],[.7,-.5,.2],[.80,.20,-.5],[0,0,-1],.28)),
 acting_pose("surprise","surprised",[-.004,-.016,.024],[6,-2,-2],[-4,2,2],
  acting_arm([-.197,1.349,-.204],[-.65,-.8,.28],[-.13,.97,-.12],[0,0,-1],.03,.30,"splayed"),
  acting_arm([.182,1.365,-.196],[.72,-.8,.28],[.14,.97,-.12],[0,0,-1],.04,.30,"splayed"),.018),
 acting_pose("laugh","laugh",[-.012,-.012,-.004],[-5,5,-4],[4,-3,8],
  acting_arm([.027,1.016,-.129],[-.65,-.65,.28],[.80,.20,-.3],[0,0,-1],.30),
  acting_arm([.057,1.355,-.198],[.55,-.9,.16],[-.10,.96,.18],[0,0,1],.15,.1,"cover_mouth"),.016),
 acting_pose("shrug","worried",[.012,-.014,.008],[1,-5,4],[-2,8,-7],
  acting_arm([-.274,1.156,-.142],[-.80,-.4,.20],[-.70,.25,-.65],[0,1,0],.16,.2,"open_palm"),
  acting_arm([.271,1.187,-.148],[.80,-.5,.20],[.70,.25,-.65],[0,1,0],.15,.2,"open_palm"),.018),
 acting_pose("finger_gun","wink",[-.017,-.008,.005],[-1,-8,-4],[0,10,5],
  acting_arm([-.128,.952,-.046],[-.40,-.3,.80],None,None,.24),
  acting_arm([.268,1.152,-.221],[.65,-.85,.1],[.81,.14,-.56],[0,1,0],.84,1,"finger_gun"),.022),
 acting_pose("cheer","delighted",[-.003,-.018,-.006],[-4,2,-2],[-3,-2,3],
  acting_arm([-.210,1.234,-.172],[-.75,-.65,.20],[.12,.97,-.12],[0,0,-1],.93,0,"fist"),
  acting_arm([.226,1.264,-.167],[.75,-.65,.20],[-.12,.97,-.12],[0,0,-1],.94,0,"fist"),.022),
 acting_pose("shy","embarrassed",[.016,-.008,.006],[-1,5,3],[3,-8,-6],
  acting_arm([.015,1.163,-.184],[-.5,-.85,.15],[.12,.97,.20],[0,0,1],.40,.1,"clasp"),
  acting_arm([.055,1.159,-.212],[.5,-.85,.15],[-.18,.96,.22],[0,0,-1],.37,.1,"clasp"),.010),
 acting_pose("angry","angry",[.017,-.006,.007],[0,6,3],[2,-9,-5],
  acting_arm([.028,1.112,-.123],[-.75,-.28,.1],[.94,.1,.32],[0,0,1],.44,0,"clasp"),
  acting_arm([-.092,1.148,-.161],[.75,-.28,.1],[-.12,.97,.20],[0,0,1],.45,0,"clasp"),.016),
]
ACTING_BY_NAME={pose["name"]:pose for pose in ACTING}
ACTING_ACTIONS={"Idle":"idle","Wave":"wave","Think":"think","Surprise":"surprise",
 "Laugh":"laugh","Shrug":"shrug","FingerGun":"finger_gun","Cheer":"cheer","Shy":"shy","Angry":"angry"}
ASSETS["yunmi_shirt"].setdefault("anchors",{})["acting"]={
 "revision":1,"frame":"model metres, +Y up, -Z front; Euler degrees",
 "referenceHipHeight":.906,"transition":{"frequency":12,"wristFollow":14},
 "poses":ACTING}
