"""Sample Blender wrist and ankle paths at 32 phases. Coordinates are metres
from the shoulder / hip for the existing Najin rig (slides 38, 39)."""
from pathlib import Path
import sys, bpy, json
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.frame_start=1
sc.frame_end=33
# Lateral distance, forward reach and elevation. Mirror lateral only.
tracks={
'Surface wrist':[(.045,.35,.02),(.065,.23,-.20),(.08,.02,-.31),(.05,-.20,-.20),
                 (.055,-.33,-.025),(.17,-.17,.10),(.19,.045,.15),(.12,.255,.09)],
'Surface ankle':[(.015,-.57,.03),(.02,-.53,.096),(.02,-.57,-.06),(.01,-.56,-.10),
                 (.015,-.57,-.03),(.02,-.55,.09),(.02,-.57,.005),(.01,-.56,-.10)],
'Dive wrist':[(-.068,.35,0),(.075,.33,-.02),(.235,.185,-.085),(.20,.015,-.115),
              (-.04,.04,-.145),(-.079,.225,-.056),(-.068,.35,0),(-.068,.35,0)],
'Dive ankle':[(-.043,-.582,0),(-.042,-.575,0),(.012,-.52,.053),(.063,-.34,.125),
              (.18,-.32,.13),(.26,-.435,.015),(.107,-.56,-.04),(-.037,-.582,0)]}
objects=[]
for name,track in tracks.items():
    obj=bpy.data.objects.new(name,None)
    objects.append(obj)
    sc.collection.objects.link(obj)
    for i,p in enumerate(track+track[:1]):
        obj.location=p
        obj.keyframe_insert(data_path='location',frame=1+i*4)
    for fc in obj.animation_data.action.layers[0].strips[0].channelbags[0].fcurves:
        fc.modifiers.new('CYCLES')
values=[]
for i in range(32):
    sc.frame_set(i+1)
    for obj in objects:
        x,y,z=obj.location
        values.extend(round(v,6) for v in (x,z,y))
out=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/NajinPlayer/Swim25.json'
out.write_text(json.dumps(dict(samples=values),separators=(',',':'))+'\n')
if '--' in sys.argv:bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()))
