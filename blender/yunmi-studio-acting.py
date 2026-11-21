"""Authored poses and smooth anticipation/settling for the editable Yunmi rig."""
from mathutils import Quaternion,Euler

def game_rotation(angles):
 rotation=Euler(tuple(math.radians(v) for v in angles),"XYZ").to_matrix().to_4x4()
 return B@rotation@B.inverted()

def acting_ease(v):
 t=max(0,min(1,v))
 return t*t*t*(10+t*(-15+6*t))

def acting_curve(t,keys):
 for (a,x),(b,y) in zip(keys,keys[1:]):
  if a<=t<=b:return mix(x,y,acting_ease((t-a)/(b-a)))
 return keys[0][1] if t<keys[0][0] else keys[-1][1]

def set_pose(kind="Idle",phase=0,frame=None):
 if frame is not None:scene.frame_set(frame)
 lengths=ASSETS["yunmi_shirt"]["anchors"]["skeleton"]
 hip_height=lengths["hipHeight"];upper=lengths["upperArm"];forearm=lengths["forearm"]
 thigh=lengths["thigh"];shin=lengths["shin"];ankle_offset=lengths["ankleOffset"]
 reference=ASSETS["yunmi_shirt"]["anchors"]["acting"]["referenceHipHeight"]
 name=ACTING_ACTIONS.get(kind);preset=ACTING_BY_NAME.get(name)
 acting=kind in ACTING_ACTIONS and kind!="Idle"
 t=max(0,min(1,phase/math.tau))
 amount=acting_ease(t/.22)*(1-acting_ease((t-.78)/.22)) if frame is not None and acting else 1
 base=ACTING_BY_NAME["idle"]
 def authored(key):
  neutral=base[key]
  target=preset[key] if preset else neutral
  return [mix(neutral[i],target[i],amount) for i in range(3)]
 offset=authored("hip") if preset else [0,0,0]
 hip=Vector((offset[0],hip_height+offset[1],offset[2]))
 walking=kind in ("Walk","Run")
 jump=0
 if kind=="Jump":
  jump=acting_curve(t,[(0,0),(.16,-.065),(.38,.19),(.52,.235),(.75,-.05),(1,0)])
  hip.y+=jump
 if kind=="Fall":
  fall=acting_ease(t);hip+=Vector((.025*fall,-.30*fall,-.08*fall))
 if kind=="Cycle":hip=Vector((0,.89,.245))
 torso_angles=authored("torso") if preset else [0,0,0]
 head_angles=authored("head") if preset else [0,0,0]
 if walking:
  torso_angles=[-6.5 if kind=="Run" else -2.3,math.sin(phase)*(3.5 if kind=="Run" else 1.8),math.sin(phase)*1.4]
  head_angles=[3 if kind=="Run" else .8,-torso_angles[1]*.55,-torso_angles[2]*.45]
 if kind=="Jump":
  torso_angles=[acting_curve(t,[(0,0),(.16,-9),(.40,5),(.72,-5),(1,0)]),0,0]
  head_angles=[-torso_angles[0]*.6,0,0]
 if kind=="Fall":
  torso_angles=[-34*acting_ease(t),8*acting_ease(t),16*acting_ease(t)]
  head_angles=[14*acting_ease(t),-8*acting_ease(t),-10*acting_ease(t)]
 if kind=="Cycle":torso_angles=[-8,0,0]
 if kind=="Laugh":torso_angles[0]-=1.4*math.sin(phase*2)*amount
 torso=tr(hip)@game_rotation(torso_angles)
 head=torso@tr(Vector(RIG[2][1])-Vector(RIG[0][1]))@game_rotation(head_angles)
 mats=[None]*len(RIG);mats[0]=tr(hip)@game_rotation([0,-math.sin(phase)*1.6 if walking else 0,0])
 mats[1]=torso@tr(Vector(RIG[1][1])-Vector(RIG[0][1]));mats[2]=head
 for i in (15,16):mats[i]=torso@tr(Vector(RIG[i][1])-Vector(RIG[0][1]))
 attachments=[]
 for side,u,l,tidx,sidx,footidx,clav,twist,shin_twist in [(-1,3,4,7,8,19,17,23,25),(1,5,6,9,10,20,18,24,26)]:
  stride=math.sin(phase+(math.pi if side>0 else 0))
  travel=.26 if kind=="Run" else .18
  foot=Vector((side*.077,.003+max(0,stride)*(.095 if kind=="Run" else .065) if walking else .003,
              -.026+side*.009+(travel*math.cos(phase+(math.pi if side>0 else 0)) if walking else 0)))
  if preset:foot.z+=side*preset["stance"]*(amount if acting else 1)
  if kind=="Jump":
   foot.y+=max(0,jump)+.035*math.sin(math.pi*t)**4
   foot.z+=side*.035*math.sin(math.pi*t)**2
  if kind=="Fall":
   foot.y+=max(0,side)*.10*acting_ease(t);foot.z-=side*.10*acting_ease(t)
  if kind=="Cycle":foot=Vector((side*.114,.301-side*.125*math.cos(phase),.105+side*.125*math.sin(phase)))
  ankle=foot+Vector((0,ankle_offset,0))
  h=hip+Vector(RIG[tidx][1])-Vector(RIG[0][1])
  middle=knee(h,ankle,thigh,shin,(side*.12,0,-1))
  mats[tidx]=basis(h,middle-h);mats[sidx]=basis(middle,ankle-middle)
  pitch=max(0,-stride)*5.7 if walking else 0
  shoe_turn=game_rotation([pitch,-side*2.0 if preset else 0,0])
  mats[footidx]=tr(ankle)@shoe_turn
  mats[21 if side<0 else 22]=tr(foot)@shoe_turn@tr((0,.040,-.12))
  mats[shin_twist]=mats[sidx]@tr((0,-shin*.5,0))
  attachments.extend((obj,tr(foot)@shoe_turn) for obj in controls["shoe"+str(side)])
  shoulder=Vector(game_point(torso@Vector(blender_point(Vector(RIG[u][1])-Vector(RIG[0][1])))))
  wrist=hip+Vector((side*.163,lengths["wristHeight"]-hip_height+side*.006,-.011+(.15*stride if walking else 0)))
  hand_pose=preset["left" if side<0 else "right"] if preset else None
  if hand_pose:
   target=Vector(hand_pose["wrist"])+hip-Vector((0,reference,0))
   if kind=="Wave" and side>0:target.x+=.012*math.sin(phase*2.0)
   wrist=wrist.lerp(target,amount if acting else 1)
  if kind=="Cycle":wrist=Vector((side*.239,1.015,-.278))
  if kind=="Jump":wrist=hip+Vector((side*.21,.13*math.sin(math.pi*t),-.17*math.sin(math.pi*t)))
  if kind=="Fall":wrist=wrist.lerp(hip+Vector((side*.28,.15,-.26)),acting_ease(t))
  reach=wrist-shoulder;limit=upper+forearm-.006
  if reach.length>limit:wrist=shoulder+reach.normalized()*limit
  pole=hand_pose["pole"] if hand_pose else (side*.20,-.08,.90)
  if kind in ("Jump","Fall"):pole=(side*.55,-.75,.15)
  elbow=knee(shoulder,wrist,upper,forearm,pole)
  shared_x=bend_axis(shoulder,elbow,wrist)
  mats[u]=basis(shoulder,elbow-shoulder,shared_x);mats[l]=basis(elbow,wrist-elbow,shared_x)
  mats[clav]=torso@tr(Vector(RIG[clav][1])-Vector(RIG[0][1]))
  mats[twist]=mats[l]@tr((0,-forearm*.5,0))
  hand=controls["hand"+str(side)];relax_hand(hand)
  f=(wrist-elbow).normalized();up=Vector((-side,.08,-.18))
  if hand_pose and hand_pose["forward"]:f=f.lerp(Vector(hand_pose["forward"]).normalized(),amount if acting else 1).normalized()
  if hand_pose and hand_pose["up"]:up=up.lerp(Vector(hand_pose["up"]).normalized(),amount if acting else 1)
  up=(up-f*up.dot(f)).normalized();right=up.cross(f)
  gm=Matrix(((f.x,-up.x,-side*right.x,0),(f.y,-up.y,-side*right.y,0),(f.z,-up.z,-side*right.z,0),(0,0,0,1)))
  hm=B@gm@B.inverted()
  hm.translation=Vector(blender_point(wrist))-hm.to_3x3()@Vector(blender_point(ASSETS["yunmi_hand"]["anchors"]["wrist"]))
  attachments.append((hand,hm))
  if hand_pose and "acting_hand" in globals():acting_hand(hand,hand_pose["hand"],amount if acting else 1)
 for i in range(4):
  delta=Vector(RIG[11+i][1])-Vector(RIG[2][1])
  mats[11+i]=head@tr(delta)@game_rotation([math.sin(phase-i*.38)*1.7,0,math.sin(phase*.6-i*.25)*.6])
 desired=[mats[i]@tr(tuple(-v for v in at))@arm.bones[name].matrix_local for i,(name,at) in enumerate(RIG)]
 for i,(name,at) in enumerate(RIG):
  bone=arm.bones[name];pose=bodyrig.pose.bones[name];parent=RIG_PARENTS[i]
  pose.matrix_basis=bone.matrix_local.inverted()@(bone.parent.matrix_local@desired[parent].inverted() if parent is not None else Matrix.Identity(4))@desired[i]
  if frame is not None:
   for channel in ("location","rotation_quaternion","scale"):pose.keyframe_insert(channel,frame=frame,group=name)
 bpy.context.view_layer.update()
 # With the body evaluated first, wrist/foot world matrices convert correctly into
 # each animated bone parent's local frame rather than recording stale offsets.
 for obj,world in attachments:
  obj.rotation_mode="QUATERNION";obj.matrix_world=world
  if frame is not None:
   for channel in ("location","rotation_quaternion","scale"):obj.keyframe_insert(channel,frame=frame)
 for side in (-1,1):
  if frame is not None:
   for finger in controls["hand"+str(side)].pose.bones:finger.keyframe_insert("rotation_quaternion",frame=frame,group=finger.name)
 expression=preset["expression"] if preset else "surprised" if kind in ("Jump","Fall") else "focused" if walking or kind=="Cycle" else "neutral"
 for face in controls["face_neutral"]:
  keys=face.data.shape_keys
  if not keys:continue
  for block in keys.key_blocks:
   if block.name=="Basis":continue
   block.value=(amount if acting else 1) if block.name==expression+"_Open" else 0
   if frame is not None:block.keyframe_insert("value",frame=frame,group=expression)
 bpy.context.view_layer.update()



def install_acting_playlist():
 """One synchronized NLA strip per pose and owner; the hand/face slots follow the body."""
 for index,(name,(action,bindings)) in enumerate(ACTING_LIBRARY.items()):
  start=1+index*72
  scene.timeline_markers.new(name,frame=start)
  if name not in ("Walk","Run","Idle","Fall"):scene.timeline_markers.new(name+" peak",frame=start+24)
  for owner,slot in bindings:
   animation=owner.animation_data;animation.action=None
   if not animation.nla_tracks:track=animation.nla_tracks.new();track.name="Yunmi acting - body face hands feet"
   else:track=animation.nla_tracks[0]
   strip=track.strips.new(name,start,action);strip.action_slot=slot
   strip.action_frame_start=1;strip.action_frame_end=49;strip.extrapolation="NOTHING"
 scene.frame_start=1;scene.frame_end=(len(ACTING_LIBRARY)-1)*72+49
 scene.frame_set(1)
