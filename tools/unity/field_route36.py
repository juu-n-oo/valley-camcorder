import bpy, json, math, sys
from mathutils import Vector
from pathlib import Path
r=Path(__file__).resolve().parents[2]
m=json.loads((r/'unity/Assets/Valley/Source/World.json').read_text('utf-8-sig'))
bpy.ops.wm.read_factory_settings(use_empty=True)
def link(label,p):
    obj=bpy.data.objects.new(label,None)
    bpy.context.collection.objects.link(obj)
    obj.location=p.x,-p.z,p.y
    return [round(n,5) for n in (obj.location.x,obj.location.z,-obj.location.y)]
layout={'steps':[],'bags':[],'posts':[]}
stairs=[Vector(b['at'])+Vector((0,b['size'][1]/2,0)) for b in m['boxes'] if b['stair'] and b['bank']=='outdoorWood' and b['at'][0]<200]
while stairs:
    start=min(stairs,key=lambda p:p.y)
    run=[start]
    stairs.remove(start)
    while True:
        nxt=[p for p in stairs if .12<p.y-run[-1].y<.18 and (p-run[-1]).length<.4]
        if not nxt:break
        run.append(nxt[0])
        stairs.remove(nxt[0])
    if len(run)<14:continue
    for p in run:
        layout['steps']+=link('Tread',p)
print('stairs',len(layout['steps'])/54)
for b in m['boxes']:
    w,h,l=b['size']
    if b['bank'] not in ('indoorWood','indoorStone') or h>.32 or min(w,l)<2 or b['at'][0]>200:continue
    p=Vector(b['at'])+Vector((0,h/2,0))
    if p.y<1 or p.y>22 or max(w,l)>12:continue
    layout['bags']+=link('Interior supply candidate',p)
for a in m['landmarks']:
    if a['id'] in ('toilet','monument','shrine','amseojae'):continue
    p=Vector(a['at'])
    for k in range(12):
        angle=k*math.pi/6
        offset=Vector((math.cos(angle),0,math.sin(angle)))

        if k%3==0:layout['bags']+=link('Field supply '+a['id'],p+offset*11)
strategic=json.loads((r/'unity/Assets/Valley/Resources/HwayangStrategic.json').read_text('utf-8-sig'))
def xy(v):return Vector((v['pixel']['x'],v['pixel']['y']))
a,b=strategic['anchors']
def land(a):return Vector(next(q['at'] for q in m['landmarks'] if q['id']==a['landmark']))
start=land(a)
dx,dy=xy(b)-xy(a)
x,y,z=land(b)-start
east=Vector((dx*x+dy*z,0,dx*z-dy*x)).normalized()
south=Vector((-east.z,0,east.x))
for pt in strategic['points']:
    if not pt['available'] or len(pt['id'])!=1:continue
    dx,dy=(xy(pt)-xy(a))*strategic['metresPerPixel']
    base=start+east*dx+south*dy
    print(pt['id'],base)
    for k in range(24):
        angle=math.pi*k/6
        layout['posts']+=link('Base '+pt['id'],base+Vector((math.cos(angle),0,math.sin(angle)))*(5 if k<12 else 10))
print({k:len(v)//3 for k,v in layout.items()})
assert len(layout['steps'])%54==0 and layout['steps']
(r/'unity/Assets/Valley/Resources/FieldRoute.json').write_text(json.dumps(layout)+'\n')
bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-1])
