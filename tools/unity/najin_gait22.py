"""Blender key poses in contact-cycle space. Run with -b -P, optionally -- review.blend."""
import bpy, json, sys
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.frame_start=1
sc.frame_end=33
# x is shoulder counter-rotation, y load transfer, z vertical settling.
# Pose references: 86 walk, 87-89 sprint, 90-91 low crawl, official Najin sheet 3.
tracks={
'Walk':[(1,-.12,.1),(.67,-.9,-1),(0,-1,.38),(-.7,-.58,1)],
'Run':[(1,-.3,-.35),(.6,-.9,-1),(-.14,-.8,.3),(-.86,-.4,1)],
'Crawl':[(1,-.25,.1),(.84,-.89,-.72),(.05,-1,-.9),(-.65,-.6,.44)],
'Rest':[(0,0,-1),(.45,.38,-.6),(.85,.7,.12),(1,.9,.78)]}
objects=[]
for name,keys in tracks.items():
    node=bpy.data.objects.new(name,None)
    sc.collection.objects.link(node)
    objects.append(node)
    for i in range(9):
        x,y,z=keys[i%4]
        if name=='Rest' and i>=4:
            x,y,z=[(0,.84,1),(-.6,.58,.78),(-.89,.29,.12),(-.55,.11,-.6),keys[0]][i-4]
        elif 4<=i<8:
            x,y=-x,-y
        node.location=(x,y,z)
        node.keyframe_insert(data_path='location',frame=1+i*4)
    for fc in node.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
        fc.modifiers.new('CYCLES')
# Delayed pitch, yaw and roll (degrees) at contact, load, passing and push-off.
from math import radians, degrees
carry=bpy.data.objects.new('Carry31',None)
sc.collection.objects.link(carry)
for i,(pitch,yaw,roll) in enumerate([(.26,-.38,.8),(-.47,-.32,.62),
        (-.18,-.09,.21),(.36,.21,-.46),(.26,.38,-.8),(-.47,.32,-.62),
        (-.18,.09,-.21),(.36,-.21,.46),(.26,-.38,.8)]):
    carry.rotation_euler=tuple(map(radians,(pitch,yaw,roll)))
    carry.keyframe_insert(data_path='rotation_euler',frame=1+i*4)
for fc in carry.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
    fc.modifiers.new('CYCLES')
# One-shot lowering curve, sampled with both endpoints for reversible transitions.
lower=bpy.data.objects.new('Carry31 settle into crawl',None)
sc.collection.objects.link(lower)
for frame,amount in [(1,0),(7,.095),(17,.58),(26,.92),(33,1)]:
    lower.location.z=amount
    lower.keyframe_insert(data_path='location',index=2,frame=frame)
settle=[]
for frame in range(1,34):
    sc.frame_set(frame)
    settle.append(round(lower.location.z,6))
assert all(a<=b for a,b in zip(settle,settle[1:]))
# Chest pitch, delayed shoulder travel and arm drive at the two foot contacts.
# Author the lead and recovery separately to avoid a mirrored sine wave.
effort=bpy.data.objects.new('Stride load and arm recovery',None)
sc.collection.objects.link(effort)
for i,p in enumerate([(5.5, .75, .91),(8.2,.98,.68),(6.1,.42,-.02),(3.2,-.18,-.79),
                      (5.5,-.75,-.91),(8.2,-.98,-.68),(6.1,-.42,.02),(3.2,.18,.79),(5.5,.75,.91)]):
    effort.location=p
    effort.keyframe_insert(data_path='location',frame=1+i*4)
for fc in effort.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
    fc.modifiers.new('CYCLES')
# Normalized unsupported foot interval: heel height (m), toe pitch (deg), reach.
flight=bpy.data.objects.new('Sprint toe off to landing',None)
sc.collection.objects.link(flight)
for frame,key in [(1,(0,29,-1)),(6,(.164,52,-.97)),(12,(.255,61,-.56)),
                  (18,(.222,33,.19)),(24,(.141,6,.82)),(29,(.054,-9,1.02)),(33,(0,-12,1))]:
    flight.location=key
    flight.keyframe_insert(data_path='location',frame=frame)
air=[]
for frame in range(1,34):
    sc.frame_set(frame)
    air.extend(round(x,6) for x in flight.location)
assert min(air[::3])>=0 and air[0]==air[-3]==0
# Foot travel, toe clearance and load transfer for one bent-knee step.
low=bpy.data.objects.new('Low step and weight transfer',None)
sc.collection.objects.link(low)
for i,key in enumerate([(1,0,.2),(.54,0,-.85),(.06,0,-.2),(-.47,0,.56),
                        (-1,0,.2),(-.82,.034,-.85),(-.11,.057,-.2),(.7,.032,.56),(1,0,.2)]):
    low.location=key
    low.keyframe_insert(data_path='location',frame=1+4*i)
for fc in low.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
    fc.modifiers.new('CYCLES')
duck=[]
# Vertical speed is mapped to time between takeoff and descent.
# Tuck height, split reach and arm lift are in metres.
jump=bpy.data.objects.new('Jump rise apex and descent',None)
sc.collection.objects.link(jump)
for f,key in [(1,(0,0,0)),(6,(.053,.071,.079)),(14,(.132,.147,.176)),
              (19,(.124,.151,.19)),(27,(.044,.102,.112)),(33,(0,0,0))]:
    jump.location=key
    jump.keyframe_insert(data_path='location',frame=f)
leap=[]
for f in range(1,34):
    sc.frame_set(f)
    leap.extend(round(v,6) for v in jump.location)
assert leap[:3]==leap[-3:]==[0,0,0]
# Combined sagittal tilt from the hip, settle after the support foot loads.
load=bpy.data.objects.new("Straight back | contact passing and recovery",None)
sc.collection.objects.link(load)
for i,key in enumerate([(.039,13,3.5),(.056,14.5,4.5),(.042,14,2),(.029,12,-2),
                        (.039,13,-3.5),(.056,14.5,-4.5),(.042,14,-2),(.029,12,2),(.039,13,3.5)]):
    load.location=key
    load.keyframe_insert(data_path='location',frame=1+i*4)
for fc in load.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
    fc.modifiers.new('CYCLES')
# Independent acceleration and release envelopes for pelvis, chest and neck.
shift=bpy.data.objects.new("Weight shoulder and head lag",None)
sc.collection.objects.link(shift)
for frame,key in [(1,(0,0,0)),(7,(.22,.12,.06)),(17,(.75,.59,.47)),(26,(.97,.93,.86)),(33,(1,1,1))]:
    shift.location=key
    shift.keyframe_insert(data_path='location',frame=frame)
transfer=[]
for frame in range(1,34):
    sc.frame_set(frame)
    transfer.extend(round(x,6) for x in shift.location)
# Carry across the torso. Yaw (degrees), inward reach and support compression (m).
guard=bpy.data.objects.new("Diagonal carry and contact compression",None)
sc.collection.objects.link(guard)
for i,key in enumerate([(-24,.021,.011),(-27,.026,.017),(-25,.019,.009),(-21,.013,.004),
                        (-19,.011,.011),(-18,.012,.017),(-19,.015,.009),(-22,.018,.004),(-24,.021,.011)]):
    guard.location=(key[0]*.24,key[1]*.5,key[2])
    guard.keyframe_insert(data_path='location',frame=1+4*i)
for fc in guard.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
    fc.modifiers.new('CYCLES')
# Non-looping transition: push angle (deg), braking hip sink, shoe separation.
stop=bpy.data.objects.new("Sprint impulse and skid recovery",None)
sc.collection.objects.link(stop)
for frame,key in [(1,(0,0,0)),(5,(2,.069,.18)),(10,(5,.162,.377)),(14,(5.6,.177,.385)),(21,(3.2,.115,.29)),(28,(.8,.03,.11)),(33,(0,0,0))]:
    stop.location=key
    stop.keyframe_insert(data_path="location",frame=frame)
# The left fingertips pass the ridge on the rifle during the first push.
# Model space lateral offset (metres), sampled with the non-looping start.
release=bpy.data.objects.new("Rifle support hand - lateral clearance",None)
sc.collection.objects.link(release)
for frame,x in [(1,0),(2,0),(4,0),(6,-.024),(7,-.034),(8,-.032),(10,-.012),(13,0),(33,0)]:
    release.location.x=x
    # Keep the supporting thumb clear during the initial forward pitch.
    release.location.y={1:0,2:.024,4:.024,6:.022,7:.019,8:.005}.get(frame,0)
    release.keyframe_insert(data_path="location",frame=frame)
for fc in release.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
    for k in fc.keyframe_points:
        k.handle_left_type=k.handle_right_type="AUTO_CLAMPED"
# Independent corrections at the finger targets. X: rifle little,
# Y: SMG thumb (toward wrist), Z: pistol palm (outer edge).
fit=bpy.data.objects.new("Grip targets - little, thumb, ring",None)
sc.collection.objects.link(fit)
for frame,w in [(1,0),(4,0),(6,1),(8,1),(12,0),(33,0)]:
    fit.location=(-.010*w,-.013*w,.011)
    fit.keyframe_insert(data_path="location",frame=frame)
for fc in fit.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
    for k in fc.keyframe_points:
        k.handle_left_type=k.handle_right_type="AUTO_CLAMPED"
contact=[]
support=[]
lead=[]
impulse=[]
for frame in range(1,34):
    sc.frame_set(frame)
    contact.extend(round(v,6) for v in fit.location)
    support.append(round(release.location.x,6))
    lead.append(round(release.location.y,6))
    impulse.extend(round(v,6) for v in stop.location)
carryPose=[]
loaded=[]
drive=[]
turns=[]
samples=[]
for i in range(32):
    sc.frame_set(i+1)
    duck.extend(round(x,6) for x in low.location)
    carryPose.extend(round(v,6) for v in guard.location)
    loaded.extend(round(v,6) for v in load.location)
    drive.extend(round(x,6) for x in effort.location)
    turns.extend(round(degrees(x),6) for x in carry.rotation_euler)
    for node in objects:
        samples.extend(round(x,6) for x in node.location)
# Corrections measured against posed skin in weapon-local axes.
# Pivot (mm), palm translation (mm), local Euler rotation, thumb target shift (mm).
from math import radians
grips=[]
for label,pivot,delta,rotation,thumb in [
    ("Rifle",(3,-44.4,5.8),(21,-13,8),(-7,-4,3),(33,-6,-49)),
    ("Pistol",(11,-54.7,6.1),(15,-4,2),(0,-7,-2),(25,-5,-48)),
    ("SMG",(2.3,-46.1,7.1),(22,-5,1),(-12,-1,-5),(25,-5,-48)),
    ("Case",(48.6,-114.9,-11.1),(11,-5,3),(-10,-3,0),(0,0,0)),
    ("Case switch",(-14.8,154.5,-194),(.5,10,-.6),(-6,-.5,3),(0,0,0))
]:
    centre=bpy.data.objects.new(label+" pivot",None)
    sc.collection.objects.link(centre)
    centre.location=[v*.001 for v in pivot]
    pose=bpy.data.objects.new(label+" palm",None)
    sc.collection.objects.link(pose)
    pose.parent=centre
    pose.location=[v*.001 for v in delta]
    pose.rotation_euler=[radians(v) for v in rotation]
    q=pose.rotation_euler.to_quaternion()
    grips.extend(round(v,7) for v in (*centre.location,*pose.location,q.x,q.y,q.z,q.w))
    grips.extend(v*.001 for v in thumb)
path=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/NajinPlayer/Gait22.json'
path.write_text(json.dumps(dict(lead=lead,grips=grips,contact=contact,support=support,impulse=impulse,samples=samples,turns=turns,settle=settle,drive=drive,air=air,duck=duck,leap=leap,loaded=loaded,transfer=transfer,carryPose=carryPose),separators=(',',':'))+'\n')
if '--' in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()))
