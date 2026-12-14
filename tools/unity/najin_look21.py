"""Blender background pass on the canonical indexed bind mesh, preserving UV seams.
Run blender -b -t 3 -P tools/unity/najin_look21.py -- <review.blend>
"""
from pathlib import Path
import bpy, gzip, struct, sys, json, math
from mathutils import Vector
res=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/NajinPlayer'
b=gzip.decompress((res/'Meshes.valleymesh').read_bytes())
rig=json.loads((res/'Character.json').read_text())['rig']
bpy.ops.wm.read_factory_settings(use_empty=True)
def ramp(a,b,x):
    u=max(0,min(1,(x-a)/(b-a)))
    return u*u*(3-2*u)

# Signed axes in source space: x lateral, y vertical, z rearward.
def scene(x,y,z):
    return (x,z,y)
def game(v):
    return (v.x,v.z,-v.y)
blob=bytearray(b'NJ21')
off=8
for _ in range(struct.unpack_from('<I',b,4)[0]):
    k,mat,n,l,w=struct.unpack_from('<5I',b,off)
    o=off+20
    off=o+29*n+l*w
    if k not in (0,1,2,3,4,5,7,8,9,10,13,14): continue
    points=[scene(*struct.unpack_from('<3f',b,o+i*29)) for i in range(n)]
    idx=struct.iter_unpack('<3'+('I' if w==4 else 'H'),b[o+29*n:off])
    mesh=bpy.data.meshes.new('Bind %02d'%k)
    mesh.from_pydata(points,[],list(idx))
    obj=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.collection.objects.link(obj)
    if k in (7,13):continue
    obj.shape_key_add(name='Basis')
    fit=obj.shape_key_add(name='LookLock fit')
    fit.value=1
    if k==14:
        fly=obj.shape_key_add(name='Sidelocks trailing')
        drift=obj.shape_key_add(name='Sidelocks crosswind')
        fly.relative_key=drift.relative_key=fit
    if k in (8,9):
        upper,collar=(3,17) if k==8 else (5,18)
        groups=[obj.vertex_groups.new(name=rig[i]['name']) for i in (upper,collar)]
    if k in (0,10):
        cuffs=[obj.vertex_groups.new(name=rig[i]['name']) for i in (7,9,0)]
    edits=bytearray()
    for i,(x,z,y) in enumerate(points):
        side=-1 if x<0 else 1
        ax=abs(x)
        pin=-1.
        if k in (2,3,4,5):
            # Taper the hidden deltoid into the cuff rather than deleting the arm.
            t=ramp(1.084,1.155,y)
            center=.119-.18*(y-1.12)
            x=side*(ax+(.006+(.72*(center-ax)))*t)
            z+=(-.024-z)*.74*t
        elif k in (8,9):
            # Roll the inner seam into the shirt, keep the hem on the upper arm.
            x=side*(ax-.017*ramp(.148,.106,ax)+.004*ramp(.145,.17,ax))
            z+=(z+.023)*.10
            pin=1-ramp(1.145,1.241,y)
            groups[0].add([i],pin,'REPLACE')
            groups[1].add([i],1-pin,'REPLACE')
        elif k==1:
            x*=1-.23*ramp(.065,.112,ax)*ramp(1.10,1.165,y)
            if y<.83:
                t=ramp(.83,.76,y)
                x+=(side*.06-x)*.25*t
                z+=(-.054-z)*.54*t
        elif k==0:
            # The visible leg originally stops just inside the hem. Extend its
            # last rows along the femur, keeping the knee and ankle unchanged.
            if .55<y<.72:
                t=ramp(.558,.657,y)
                x+=(side*.077-x)*.035*t
                z+=(-.052-z)*.095*t
                y+=.067*t
                if y>.61:
                    pin=1-ramp(.703,.794,y)
                    cuffs[0 if side<0 else 1].add([i],pin,'REPLACE')
                    cuffs[2].add([i],1-pin,'REPLACE')
        elif k==10:
            t=ramp(.79,.68,y)
            # Separate hem loops. Keep only the continuous gusset blended.
            if y<.681 or ax>.031:
                pin=1-ramp(.703,.794,y)
                cuffs[0 if side<0 else 1].add([i],pin,'REPLACE')
                cuffs[2].add([i],1-pin,'REPLACE')
            x-=(x-side*.076)*.13*t*ramp(.005,.042,ax)
            z-=(z+.054)*.23*t
        elif k==14:
            # Slightly fuller lower cheek with a short taper to the chin.
            skin=b[o+29*i+26]>b[o+29*i+27]
            if skin:
                f=ramp(1.48,1.375,y)*ramp(-.015,-.094,z)
                x*=1+.035*f
                y-=.006*f*ramp(.126,0,ax)
            lock=0 if skin or z>-.025 else ramp(1.398,1.184,y)*ramp(.077,.118,ax)
            if lock:
                x+=side*.009*lock
            fly.data[i].co=scene(x+side*.033*lock,y+.024*lock,z+.072*lock)
            drift.data[i].co=scene(x+.024*lock,y+.003*lock*side,z)
        fit.data[i].co=scene(x,y,z)
        v=fit.data[i].co
        if pin<0 and tuple(v)==points[i] and (k!=14 or not lock):continue
        edits+=struct.pack('<I4f',i,*game(v),pin)
        if k==14:
            edits+=struct.pack('<6f',*game(fly.data[i].co-v),*game(drift.data[i].co-v))
    count=len(edits)//(44 if k==14 else 20)
    print(k,n,count)
    blob+=struct.pack('<III',k,n,count)+edits
if '--' in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()),compress=True)
(res/'Look21.bytes').write_bytes(blob)
