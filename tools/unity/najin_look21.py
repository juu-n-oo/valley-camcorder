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
    if k not in (0,1,2,3,4,5,6,7,8,9,10,13,14,15): continue
    points=[scene(*struct.unpack_from('<3f',b,o+i*29)) for i in range(n)]
    idx=struct.iter_unpack('<3'+('I' if w==4 else 'H'),b[o+29*n:off])
    mesh=bpy.data.meshes.new('Bind %02d'%k)
    mesh.from_pydata(points,[],list(idx))
    obj=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.collection.objects.link(obj)
    if k in (8,9):
        obj.hide_render=True
        obj.hide_set(True)
        continue
    if k==13:continue
    obj.shape_key_add(name='Basis')
    fit=obj.shape_key_add(name='LookLock fit')
    fit.value=1
    if k==14:
        fly=obj.shape_key_add(name='Sidelocks trailing')
        drift=obj.shape_key_add(name='Sidelocks crosswind')
        fly.relative_key=drift.relative_key=fit
    if k==7:
        panel=[obj.vertex_groups.new(name=rig[i]['name']) for i in (3,5,17,18)]
    if k in (1,15):
        throat=[obj.vertex_groups.new(name=rig[i]['name']) for i in (2,16)]
    if k in (2,3):
        upper,collar=(3,17) if k==2 else (5,18)
        groups=[obj.vertex_groups.new(name=rig[i]['name']) for i in (upper,collar)]
    if k in (0,10):
        cuffs=[obj.vertex_groups.new(name=rig[i]['name']) for i in (7,9,0)]
    edits=bytearray()
    for i,(x,z,y) in enumerate(points):
        side=-1 if x<0 else 1
        ax=abs(x)
        pin=-1.
        # Bind overlapping collar surfaces to one head/neck transition.
        if k==7 and y>1.02:
            # Stabilise the chest panel while letting the armhole follow the sleeve.
            # Tuck the old sleeve cut behind the new cap along the armhole.
            seam=ramp(.079,.114,ax)*ramp(1.057,1.117,y)*(1-ramp(1.215,1.279,y))
            x-=side*.017*seam
            z+=(-.027-z)*.47*seam
            # The original armhole returns sit proud of the narrower shirt.
            # Ease the edge into the torso without crossing the inner lining.
            tuck=ramp(1.075,1.111,y)*(1-ramp(1.205,1.259,y))
            x-=side*.018*ramp(.064,.103,abs(x))*tuck
            pin=.09*ramp(.103,.143,ax)*(1-ramp(1.147,1.249,y))*ramp(1.09,1.145,y)
            panel[0 if side<0 else 1].add([i],pin,'REPLACE')
            panel[2 if side<0 else 3].add([i],1-pin,'REPLACE')
        if k==15 or (k==1 and y>1.256):
            pin=ramp(1.267,1.327,y)
            throat[0].add([i],pin,'REPLACE')
            throat[1].add([i],1-pin,'REPLACE')
        if k in (2,3):
            pin=1.0  # Shoulder skin and the cap rotate about the same pivot.
            groups[0].add([i],pin,'REPLACE')
            groups[1].add([i],1-pin,'REPLACE')
        if k in (2,3,4,5):
            # Taper the hidden deltoid into the cuff rather than deleting the arm.
            t=ramp(1.084,1.155,y)
            center=.119-.18*(y-1.12)
            x=side*(ax+(.006+(.72*(center-ax)))*t)
            z+=(-.024-z)*.74*t
            upper=3 if k in (2,4) else 5
            shoulder=Vector(scene(*rig[upper]['at']))
            elbow=Vector(scene(*rig[upper+1]['at']))
            axis=(elbow-shoulder).normalized()
            v=Vector(scene(x,y,z))
            h=(v-shoulder).dot(axis)
            if -.066<h<.118:
                # Keep the hidden arm in the sleeve even when the clavicle turns.
                radial=v-shoulder-h*axis
                limit=.038-.019*ramp(-.035,-.062,h)
                if radial.length>limit:
                    v-=radial.normalized()*(radial.length-limit)*(1-ramp(.097,.118,h))
                if k in (4,5) and h<.104:
                    pin=1.
            if k in (4,5):
                wrist=2*Vector(scene(*rig[23 if k==4 else 24]['at']))-elbow
                # Round the outer elbow and ease the transition toward the
                # forearm belly without changing the wrist or hinge centre.
                hinge=(axis+(wrist-elbow).normalized()).normalized()
                along=(v-elbow).dot(hinge)
                radial=v-elbow-hinge*along
                if abs(along)<.078 and radial.length>.012:
                    roundness=.0014*(1-ramp(.0,.036,abs(along+.005)))
                    taper=.0011*(1-ramp(0,.036,abs(along-.041)))
                    v+=radial.normalized()*(roundness-taper)*ramp(.012,.022,radial.length)
                axis=(wrist-elbow).normalized()
                h=(v-wrist).dot(axis)
                if h>-.055:
                    radial=v-wrist-axis*h
                    blend=ramp(-.055,-.008,h)
                    # Round the wrist return without extending the arm into the palm.
                    if radial.length>.0165:
                        v-=radial.normalized()*(radial.length-.0165)*blend
                    if h>.002:
                        v-=axis*(h-.002)*.92
            x,z,y=v
        elif k==6:
            # Match the palm heel to the forearm neck. Preserve finger pivots.
            heel=1-ramp(.004,.040,x)
            radial=math.hypot(y,z)
            if radial>.016:
                factor=1-heel*(1-.016/radial)
                y*=factor
                z*=factor
            if x<0:
                x*=.44
        elif k==1:
            x*=1-.32*ramp(.065,.112,ax)*ramp(1.064,1.142,y)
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
                # Keep the hidden cap within the independent leg of the shorts.
                y+=.039*t
                x+=(side*.076-x)*.12*t
                z+=(-.054-z)*.14*t
                if y>.61:
                    pin=1-ramp(.703,.794,y)
                    cuffs[0 if side<0 else 1].add([i],pin,'REPLACE')
                    cuffs[2].add([i],1-pin,'REPLACE')
            elif .72<=y<.79:
                # Waist stays on the pelvic joint as the thigh swings up.
                pin=0.
                x*=.9
                z+=(-.054-z)*.16
        elif k==10:
            t=ramp(.79,.68,y)
            # Separate hem loops. Keep only the continuous gusset blended.
            if y<.681 or ax>.031:
                pin=1-ramp(.703,.794,y)
                cuffs[0 if side<0 else 1].add([i],pin,'REPLACE')
                cuffs[2].add([i],1-pin,'REPLACE')
            x-=(x-side*.076)*.045*t*ramp(.005,.042,ax)
            z-=(z+.054)*.10*t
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
# A continuous tailored cap and folded cuff, bound along the upper arm.
# Use the source sleeve colour and a darker thread band around the return.
sleeves=bytearray(struct.pack('<4si',b'VCM1',4))
for part,upper in [(8,3),(9,5)]:
    base=Vector(scene(*rig[upper]['at']))
    axis=(Vector(scene(*rig[upper+1]['at']))-base).normalized()
    across=axis.cross(Vector((0,1,0))).normalized()
    depth=axis.cross(across)
    profile=[(-.068,.004),(-.064,.026),(-.054,.044),(-.034,.056),
             (-.014,.059),(0,.059),(.023,.053),(.049,.052),(.072,.053),
             (.085,.054),(.087,.055),(.089,.054),(.096,.054),(.098,.053),
             (.099,.051),(.098,.049),(.089,.048),(.065,.046),(.062,.044),(.061,.043)]
    # VCM1 importer negates source Z. Unlike the direct Look21 stream,
    # export the original (lateral, vertical, rearward) axes here.
    verts,faces=[],[]
    steps=40
    for j,(along,radius) in enumerate(profile):
        for i in range(steps):
            t=math.tau*i/steps
            drape=ramp(.015,.085,along)
            r=radius*(1+drape*(.027*math.cos(5*t)+.016*math.sin(8*t)))
            verts.append(base+axis*(along+.002*drape*math.sin(3*t))+
                         r*(math.cos(t)*across+math.sin(t)*depth))
            if j:
                a=(j-1)*steps+i
                b0=(j-1)*steps+(i+1)%steps
                faces.append((a,b0,b0+steps,a+steps))
    faces.append(tuple(reversed(range(steps))))
    mesh=bpy.data.meshes.new('Tailored sleeve %d'%part)
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    obj=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.collection.objects.link(obj)
    group=obj.vertex_groups.new(name=rig[upper]['name'])
    group.add(list(range(len(verts))),1,'REPLACE')
    for poly in mesh.polygons:
        poly.use_smooth=True
    mesh.calc_loop_triangles()
    for row in (5,14):
        centre=sum((mesh.vertices[row*steps+j].co for j in range(steps)),Vector())/steps
        assert (centre-base-axis*profile[row][0]).length < .0002
    sleeves.extend(struct.pack('<5i',part,52,len(verts),3*len(mesh.loop_triangles),4))
    for i,v in enumerate(mesh.vertices):
        row=i//steps
        col=(136,128,133) if row in (10,15,16,17) else (160,155,158)
        sleeves.extend(struct.pack('<3f3h2f3B',v.co.x,v.co.z,v.co.y,*(round(c*32767) for c in (v.normal.x,v.normal.z,v.normal.y)),
                                   i%steps/steps,row/(len(profile)-1),*col))
    for tri in mesh.loop_triangles:
        sleeves.extend(struct.pack('<3i',*reversed(tri.vertices)))
# Inner return of the shorts hem. Close the cut edge during high hip flexion.
for side,part in [(-1,32),(1,33)]:
    profile=[(.735,.049),(.698,.060),(.663,.063),(.636,.065),(.627,.066),
             (.623,.067),(.618,.066),(.616,.062),(.618,.055),(.623,.040),(.63,.026)]
    steps=48
    verts=[]; faces=[]
    for row,(height,radius) in enumerate(profile):
        for j in range(steps):
            a=math.tau*j/steps
            fold=1+.027*math.sin(7*a+.22*row)+.015*math.cos(11*a)
            verts.append((side*.076+radius*math.cos(a)*fold,-.054+radius*math.sin(a)*1.15*fold,
                          height+.004*math.cos(2*a)))
            if row:
                v=row*steps+j;w=row*steps+(j+1)%steps
                faces.append((v-steps,v,w,w-steps))
    mesh=bpy.data.meshes.new('Shorts return '+str(side))
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    ob=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.collection.objects.link(ob)
    ob.vertex_groups.new(name=rig[7 if side<0 else 9]['name']).add(list(range(len(verts))),1,'REPLACE')
    mesh.calc_loop_triangles()
    sleeves.extend(struct.pack('<5i',part,52,len(verts),3*len(mesh.loop_triangles),4))
    for i,v in enumerate(mesh.vertices):
        col=(31,31,54) if i//steps<7 else (17,16,32)
        sleeves.extend(struct.pack('<3f3h2f3B',v.co.x,v.co.z,v.co.y,*(round(c*32767) for c in (v.normal.x,v.normal.z,v.normal.y)),0,0,*col))
    for tri in mesh.loop_triangles:
        sleeves.extend(struct.pack('<3i',*reversed(tri.vertices)))
from runpy import run_path
sleeves=run_path(str(Path(__file__).with_name('najin_gussets.py')))['add_gussets'](sleeves)
(res/'Sleeves21.valleymesh').write_bytes(gzip.compress(sleeves,mtime=0))
if '--' in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[sys.argv.index('--')+1]).resolve()),compress=True)
(res/'Look21.bytes').write_bytes(blob)
