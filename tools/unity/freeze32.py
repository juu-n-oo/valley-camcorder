"""Bake non-contact mascot freeze and answering wave deltas for the patrol skeleton."""
from pathlib import Path
import bpy
import sys
import struct

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.frame_end = 41
scene.render.fps = 30
tracks = []
for label, values in [
    ('Chest pitch', [0, -4, 8, 5, 0]),
    ('Head nod', [0, 8, -12, -4, 0]),
    ('Arm lift', [0, 15, 82, 74, 0]),
    ('Wave', [0, 0, 15, -15, 0]),
    ('Elbow response', [0, 27, 63, 48, 0]),
    ('Palm roll', [0, -11, 24, -17, 0]),
    ('Open fingers', [0, 9, 27, 24, 0]),
    ('Answer shoulder', [0, 32, 62, 48, 0]),
    ('Answer elbow', [0, 48, 72, 57, 0]),
    ('Answer nod', [0, -9, 12, 3, 0]),
    ('Show shoulder', [0, 8, 28, 22, 0]),
    ('Show elbow', [0, 21, 64, 71, 0]),
    ('Show wrist', [0, -4, 10, 6, 0]),
    ('Show gaze', [0, 8, 16, 10, 0]),
    ('Refill reach', [0, 9, 33, 24, 0]),
    ('Refill elbow', [0, 24, 70, 64, 0]),
    ('Refill tilt', [0, -5, 12, 3, 0]),
    ('Refill fingers', [0, 16, 35, 32, 0]),
    ('Refill glance', [0, 8, 18, 12, 0]),
]:
    obj = bpy.data.objects.new(label, None)
    scene.collection.objects.link(obj)
    tracks.append(obj)
    for frame, value in zip((1, 9, 17, 31, 41), values):
        obj['degrees'] = float(value)
        obj.keyframe_insert(data_path='["degrees"]', frame=frame)
# Middle and ring fingers clear the roof before the car becomes visible.
for label, values in [
    ('Middle finger flexion', (30, 19, 17, 10, 8, 18, 30)),
    ('Ring finger flexion', (33, 19, 18, 12, 10, 19, 33)),
]:
    obj = bpy.data.objects.new(label, None)
    scene.collection.objects.link(obj)
    tracks.append(obj)
    for frame, value in zip((1, 4, 9, 17, 31, 38, 41), values):
        obj['degrees'] = float(value)
        obj.keyframe_insert(data_path='["degrees"]', frame=frame)
out = Path(__file__).resolve().parents[2] / 'unity/Assets/Valley/Resources/ValleyDemo/Freeze32.bytes'
with out.open('wb') as stream:
    for frame in range(1, 42):
        scene.frame_set(frame)
        stream.write(struct.pack('<21f', *(obj['degrees'] for obj in tracks)))
scene.frame_set(17)
bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[-1]).resolve()))
