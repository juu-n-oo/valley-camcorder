"""Author the FN2000, SCAR, MP7 and TEC-9 game props from the supplied scans.

Blender --background --factory-startup --python prepare_belt_arms.py -- CACHE ZIP_DIR MESHOPT_DLL fn2000 scar mp7 tec9
Blender --background --factory-startup --python pack_service_arms.py -- CACHE STAGING/ScanArms

The FBX Geometry records are fused, with one shared UV atlas per prop. Work in
thousandths of each imported span until all cuts are complete. All extra art
uses the Valley receiver-local convention of pack_belt_arms (millimetres).
The optical references, wrist contacts, magazine collars and closed action
poses are registered in that same frame at both detail levels.
"""
import os
from pathlib import Path
import runpy
import sys

import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
no_bytecode = sys.dont_write_bytecode
try:
    sys.dont_write_bytecode = True
    import pack_belt_arms as mesh
    from pack_belt_arms import cut, export_mesh, rings, plate, spin, stud
finally:
    sys.path.pop(0)
    sys.dont_write_bytecode = no_bytecode

# Centreline X, longitudinal hand datum, elevation of the orange tip, scale.
FRAME = {
    'fn2000': (-3.59, 16., 254., .690),
    'scar': (-5.10, 146., 203.55, .940),
    'mp7': (-.72, -73., 337.35, .638),
    'tec9': (-4.09, 292., 670.65, .3175),
}
# The lower edges of the mouldings slope in different directions.
# y min, y max, longitudinal skew, well centre, h intercept, h gradient,
# part width, part length, hidden overlap and inclination of the insert.
SEAT = {
    'fn2000': (160., 255., .19, 207., 86.2, .131, 17.5, 62., 25., -.147),
    'scar': (-40., 63., 0., 13.6, 113.66, -.176, 29.2, 87.4, 33., 0.),
    'mp7': (-161., -21.5, 0., -67.5, 141.22, -.0333, 23.3, 54., 47., -.178),
    'tec9': (-82., 44., 0., -17.5, 417., 0., 20.5, 33.3, 43., 0.),
}
MARK = {
    'fn2000': (-76., 180., 129.2),
    'scar': (-10., 393., 154.),
    'mp7': (-108., 144., 130.5),
    'tec9': (-30.2, 207., 94.55),
}

def local(k, x, y, h):
    x0, y0, h0, scale = FRAME[k]
    return ((x0-x)*scale, 68+(h-h0)*scale, (y0-y)*scale)


def collar_cut(k, data):
    high, low, skew, center, intercept, slope, *_ = SEAT[k]
    # Shear with the underside of the grip first. A second shear clears
    # the thumb opening of the FN moulding by less than two source units.
    v = data[0]
    v[:, 2] -= intercept+slope*v[:, 1]
    v[:, 1] -= skew*v[:, 2]
    cut(data, 'Clip', (None, None, high, low, None, 0.))
    if k == 'fn2000':
        # The rear widens below the magazine well and the front curves
        # towards the muzzle below the thumb loop. Check both edge bands.
        cut(data, 'Clip', (None, None, 160., 258.4, None, -8.))
        cut(data, 'Clip', (None, None, 141., 262., None, -25.))
        outer = data[0][data[1][data[2]=='Shell'], :3].mean(axis=1)
        assert not np.any((outer[:,2]<-29)&(abs(outer[:,1]-center)<53)), k
    v = data[0]
    v[:, 1] += skew*v[:, 2]
    v[:, 2] += intercept+slope*v[:, 1]
    # No receiver triangles are allowed below the cut in this interior.
    near = v[data[1][data[2]=='Shell'], :3].mean(axis=1)
    assert not np.any((abs(near[:,1]-center)<29) &
                      (near[:,2]<intercept+slope*near[:,1]-.2)), k


def separate(k, data):
    collar_cut(k, data)
    if k == 'fn2000':
        cut(data, 'Rear', (None, None, 372, None, None, None))
        # Left charging paddle and the short tab that comes out of the
        # slot. Keep the recessed, ribbed guide on the body.
        cut(data, 'Handle', (22.5, None, -187, -112, 259.4, 295.5))
        cut(data, 'Handle', (17., 22.5, -166, -117, 266, 284))
        cut(data, 'Omit', (None, None, -275, -217, 324, None))
        cut(data, 'Omit', (None, None, 112, 150, 331., None))
        cut(data, 'Shoe', (-14, 6, -41, -16, 164.7, 201.6))
        cut(data, 'Selector', (16.35, None, -68, -12, 155.1, 166.))
        cut(data, 'Selector', (None, -23.45, -68, -12, 155.1, 166.))
    elif k == 'scar':
        cut(data, 'Rear', (None, None, 325, None, None, None))
        # Slide the face under the right-hand lip. The short projecting
        # pin on the *left* of this particular scan travels with it.
        cut(data, 'BoltFace', (12.5, None, -104.2, -85.6, 225.6, 243.7))
        cut(data, 'BoltFace', (None, -28.9, -99.4, -89.3, 225.4, 244))
        cut(data, 'BoltFace', (-25.5, -22.5, -34.8, 63.2, 199.1, 213.1))
        cut(data, 'Shoe', (-10, 6, 94, 120, 106.4, 137.3))
        cut(data, 'Selector', (15.4, None, 122, 147, 145, 182.6))
        cut(data, 'Selector', (None, -25.8, 122, 147, 145, 182.6))
        cut(data, 'Omit', (None, None, -300, -250, 271., None))
        cut(data, 'Omit', (None, None, 139, 175, 277., None))
    elif k == 'tec9':
        # Keep the photographed rear cap, sling loop and perforated shroud.
        cut(data, 'Rear', (None, None, 445., None, 591., None))
        # The knob comes out at an angle on this scan. Isolate its shaft
        # in the tangent plane so that no crescent of tube slides with it.
        v = data[0]
        v[:, 2] += .855*(v[:, 0]+4.09)
        cut(data, 'Handle', (7., None, 102., 157., 747.45, None))
        v = data[0]
        v[:, 2] -= .855*(v[:, 0]+4.09)
        cut(data, 'Shoe', (-17., 9., 135., 189., 487., 566.))
        cut(data, 'Omit', (None, None, -392., -338., 731.8, None))
        cut(data, 'Omit', (None, None, 341., 407., 730.1, None))
        cut(data, 'BoltFace', (-47., -21., -79., 48., 681., 713.))
    else:
        # Scanning fused webs across the two stock rails. Keep the textured
        # rods at their actual distance and remove only the webs between them.
        cut(data, 'Omit', (-15.8, 14.4, 177, 440.4, 340, 371.5))
        cut(data, 'Rear', (None, None, 425, None, None, None))
        cut(data, 'Handle', (None, None, 164.2, 184., 375., 410.))
        cut(data, 'BoltFace', (-20.5, -17.5, -96.2, 7.3, 330.4, 348.7))
        cut(data, 'Shoe', (-11.2, 9.8, -155, -118.2, 264., 304.5))
        cut(data, 'Shell', (None, None, -128., None, None, 278.), 'Shoe')
        cut(data, 'Omit', (None, None, -325, -279, 428., None))
        cut(data, 'Omit', (None, None, 62, 128, 428., None))
        # Two thumb tabs have different reliefs on the source grip.
        for x0, x1, end, slope in ((25.86,None,-40.,.51),(None,-27.25,-47.,.21)):
            data[0][:,2] -= slope*(data[0][:,1]+99.)
            cut(data, 'Selector', (x0, x1, -110., end, 299.9, 321.))
            data[0][:,2] += slope*(data[0][:,1]+99.)
    v, faces, tags = data
    points = np.stack(local(k, *v[:, :3].T), axis=1)
    count = 0
    for tag in np.unique(tags):
        if tag == 'Omit':
            continue
        ids, tri = np.unique(faces[tags==tag], return_inverse=True)
        count += export_mesh(str(tag), points[ids], tri.reshape(-1,3), v[ids,3:], True)
        print('PART', k, tag, len(tri.ravel())//3, points[ids].min(0).round(2),
              points[ids].max(0).round(2), flush=True)
    return count


def insert(k):
    # A sloping top face on the detached scan and a dark, matching recess
    # on the receiver. The insert has no separate world transform.
    _, _, _, center, intercept, slope, width, length, rise, lean = SEAT[k]
    h = intercept+slope*center
    _, y, z = local(k, 0, center, h)
    a, b = width*.5, length*.5

    def rim(depth, inset):
        u = a-inset
        v = b-inset
        # Follow the sloping edge at the mouth. The top of the insert
        # becomes level inside. Taper through the throat of the MP7 grip.
        t = min(1.,max(0.,(depth-1.4)/(rise-11.)))
        if k == 'mp7':
            v -= t*4.95
            u -= t*.9
        r = 1.45
        return [(j+lean*depth,i,depth-slope*j*(1-t)) for i,j in
                ((-u,-v+r),(-u+r,-v),(u-r,-v),(u,-v+r),
                 (u,v-r),(u-r,v),(-u+r,v),(-u,v-r))]
    # Reverse perimeter order when substituting Z,X for X,Z.
    def loft(name, pairs):
        rings(name,(0,y,z),[rim(d,s)[::-1] for d,s in pairs],1)
    rings('Liner',(0,y,z),[rim(d,s)[::-1] for d,s in
          ((5.3,.4),(.43,.24),(-.28,-.42),(.15,-1.05),(4.8,-.8))],1,seal=False)
    loft('Well', [(4.9,-.39),(5.36,-.35)])
    loft('ClipInside', [(-2.85,.45),(-1.8,0),(.1,0),(.45,.4),
                        (rise-5,.46),(rise-1,1.55),(rise,2.15)])
    for side in (-1,1):
        for u in (-.46,0,.46):
            x = side*(a-(1.1 if k=='mp7' else .44))
            off = b*u
            top = rise-7.4
            bottom = 1.82-slope*off
            rings('ClipSpine',(x,y,z+off),[
                [(i+lean*depth,j,depth) for i,j in
                 ((-1.7,-.52),(1.7,-.52),(1.96,0),(1.42,.52),(-1.42,.52),(-1.96,0))]
                for depth in (bottom, top)],1)
        plate('ClipSpine',(side*(a-2.95),y+rise+.23,z+rise*lean-6),
              (2.8,3.6,length*.44),.55)
    plate('ClipInside',(0,y+rise-.6,z+rise*lean),(width-5.2,2.9,length*.82),.82)
    print('COLLAR', k, round(y,3), round(z,3), 'depth', rise)


def glassless(k):
    rear, front, h = MARK[k]
    n = round(28*mesh.detail)
    # Form a real annulus, with rolled edges and a void throughout.
    def bezel(name, pos, outer, inner, depth):
        e = min((outer-inner)*.25,.38)
        spin(name,pos,[(-depth,outer-e),(-depth+e,outer),(depth-e,outer),
             (depth,outer-e),(depth,inner+e),(depth-e,inner),(-depth+e,inner),
             (-depth,inner+e),(-depth,outer-e)],n=n,seal=False)
    # Keep the foot of each original scan. Rebuild the very thin aperture
    # and blade that photogrammetry had filled in or flattened.
    if k == 'scar':
        plate('Sight',(0,139.1,rear),(12.1,8.4,13.8),1.2)
        for side in (-1,1):
            plate('Sight',(side*5.83,144.2,rear),(3.8,11.6,8.7),.6)
            stud('Sight',(side*7.5,140.5,rear),2.5,1.4,0)
        bezel('Sight',(0,h,rear),8.22,6.49,2.32)
        plate('Front',(0,131.5,front),(13.6,7.1,11.5),1.1)
        plate('Front',(0,137.6,front),(9.3,8.2,10.6),1.2)
        bezel('Front',(0,h,front),15.2,13.45,5.1)
        root = -14.2
    elif k == 'fn2000':
        plate('Sight',(0,119.1,rear),(20.4,6.3,8.2),.85)
        bezel('Sight',(0,h,rear),7.97,6.22,1.23)
        for side in (-1,1):
            stud('Sight',(side*10.18,120.25,rear),2.95,2.8,0)
            plate('Sight',(side*10.53,121.4,rear),(2.76,5.3,6.4),.64)
            # Outward-swept guards with an open top.
            rings('Front',(0,h,front),[
                [(a*l,side*x+b*w,d) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]
                for d,x,w,l in [(-11,6.75,2.6,7.),(-5,7.8,1.65,6.6),
                                (1.5,9.1,1.,5.3),(2.,9.2,.71,4.9)]],1)
        plate('Front',(0,117.35,front),(18.3,5.2,14.4),.9)
        root = -9.95
    elif k == 'tec9':
        # Two pale side dots and the short, open rear notch, no peep ring.
        plate('Sight',(0,87.55,rear),(18.31,3.92,11.9),.64)
        for side in (-1,1):
            rings('Sight',(0,h,rear),[
                [(a*l,side*x+b*w,d) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]
                for d,x,w,l in ((-6.45,6.45,2.77,6.12),(-4.,6.31,2.4,5.8),
                                (1.17,5.89,1.91,5.09),(1.53,5.89,1.65,4.77))],1)
        plate('Front',(0,87.22,front),(5.53,1.77,14.),.45)
        root = -7.25
    else:
        # Low folded sights, as captured from immediately behind the MP7.
        plate('Sight',(0,124.5,rear),(23.4,4.3,15.1),.78)
        for side in (-1,1):
            plate('Sight',(side*8.13,h-.77,rear),(5.67,8.58,8.81),1.)
            stud('Sight',(side*11.4,h-3,rear),2.36,1.95,0)
            plate('Front',(side*7.49,126.12,front),(2.6,9.91,7.7),.65,side*-.15)
        plate('Front',(0,124.7,front),(17.5,4.8,11.7),.86)
        root = -4.9
    for side in (-1,1):
        if k=='tec9':
            stud('Dots',(side*5.97,h-.86,rear-5.38),.73,.54)
        elif k=='mp7':
            stud('Dots',(side*7.72,h-.64,rear-4.49),.82,.38)
        else:
            stud('Dots',(side*(7.3 if k=='scar' else 7.04),h-.51,rear-(2.4 if k=='scar' else 1.32)),.56,.36)
    rings('Front',(0,h,front),[
        [(i*a,j*b,d) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
        for d,a,b in ((root,3.1,2.06),(root*.5,2.66,1.68),(-.35,1.8,1.23),(0.,1.74,1.04))],1)
    plate('FrontDot',(0,h-1.56,front-2.26),(1.34,2.35,1.01),.2)
    print('SIGHTS', k, rear, front, h)


def detail(k):
    # Edge returns under the moving scan islands. Frame and action surfaces
    # are separate renderers, so no old silhouette remains in the open pose.
    rear, front, h = MARK[k]
    if k=='fn2000':
        plate('Liner',(-13.33,83.7,112.84),(3.46,18.3,51.2),.8)
        for i in range(10):
            plate('Rail',(-15.21,83.6,92.45+i*4.35),(.94,10.74,1.6),.4,.14)
        plate('HandleInner',(-17.52,83.55,112.8),(9.1,12.2,43.12),1.1)
        plate('BoltMetal',(-9.26,83.39,103),(5.34,10.1,46.3),1.8)
        # The small flap at the forward right edge is articulated separately.
        pin = (17.35,96.8,163.)
        stud('Liner',pin,1.66,25.5)
        plate('Door',(17.0,88.98,163.),(2.24,14.85,23.91),1.04)
        plate('DoorLip',(18.22,83.44,163.),(.98,1.98,16.2),.35)
        for s in (-1,1):
            stud('DoorLip',(17.32,96.6,163.+s*8.3),2.18,5.13)
        # Interrupted finger bow on the underside of the scan.
        plate('Pull',(-.1,29.2,30.72),(6.2,9.9,4.83),1.65)
        stud('SelectorBack',(0,3.43,37.33),13.52,2.61,1)
        stud('Liner',(0,2.67,37.33),13.9,1.88,1)
        tip, radius = 356.1, 11.92
    elif k=='scar':
        plate('Liner',(17.67,70.57,123.9),(1.65,15.4,94.1),.6)
        plate('BoltMetal',(17.32,70.58,119.83),(1.98,14.02,101.2),.7)
        plate('Liner',(-14.42,96.55,164.1),(2.86,6.14,139.7),.79)
        plate('Rail',(-15.17,96.55,164.1),(1.8,3.6,137.6),.38)
        plate('BoltMetal',(-15.9,96.55,205.8),(4.22,5.8,52.8),1.2)
        stud('BoltMetal',(0,96.55,226.6),4.,44.57,0)
        # Retain the dark side of the release when the scan is turned.
        plate('Liner',(21.2,96.5,166.),(2.8,6.2,131.8),.9)
        for side in (-1,1):
            stud('Liner',(side*18.53,33.63,10.72),9.3,2.1,0)
            stud('SelectorBack',(side*19.72,33.63,10.72),7.63,2.1,0)
        tip, radius = 607.24, 13.97
    elif k=='tec9':
        # Inner returns for the diagonal cut and the small right window.
        plate('Liner',(-11.32,81.9,58.72),(5.18,4.1,68.4),.86)
        plate('HandleInner',(-12.76,82.2,51.3),(6.15,5.2,8.25),1.43)
        plate('Liner',(8.18,77.1,93.42),(1.54,11.54,58.56),.46)
        plate('BoltMetal',(9.39,76.9,87.38),(2.15,10.63,60.9),.72)
        tip, radius = 250.36, 9.07
    else:
        plate('Liner',(11.04,68.9,-18.3),(1.42,14.4,70.6),.61)
        plate('BoltMetal',(10.36,68.84,-26.7),(2.6,12.4,76.9),.6)
        plate('HandleInner',(0,102.72,-123.6),(15.7,6.2,60.),1.26)
        plate('HandleInner',(0,102.9,-151.4),(32.1,13.23,3.51),1.22)
        for side in (-1,1):
            # Longitudinal highlights and the embossed adjustment slots on
            # the *inside* surfaces of the now-separated stock rails.
            plate('Liner',(side*9.94,80.45,-244.),(1.12,13.85,168.1),.36)
            for j in range(4):
                plate('Rail',(side*9.33,80.18,-179.6-29*j),(.74,5.66,7.4),.26)
        for side in (-1,1):
            stud('Liner',(side*16.06,51.18,16.1),5.54,1.9,0)
            stud('SelectorBack',(side*17.38,51.18,16.1),4.64,1.69,0)
        tip, radius = 272.426, 9.58
    # Preserve the orange identification band used by the game.
    n = round(28*mesh.detail)
    spin('Safety',(0,68,tip),[(-5.86,radius-.7),(-5.43,radius),(-4.65,radius),
        (-4.38,radius-.38),(-3.73,radius-.38),(-3.51,radius),(3.2,radius),
        (4.14,radius-.84),(4.14,5.58),(3.48,5.12),(-.35,5.12),
        (-.35,5.64),(-5.86,radius-.7)],n=n,seal=False)
    spin('Bore',(0,68,tip),[(-.51,5.71),(.51,5.71)],n=n)
    print('TIP', k, round(tip+4.14,3))
    insert(k)
    glassless(k)


def bake(k, level, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh.objects = {}
    mesh.detail = 1.5 if level=='Close' else 1.
    with np.load(k+'-'+level+'.npz') as scan:
        source = np.column_stack((scan['v'].astype('d')*1000,scan['uv']))
        faces = scan['f']
    count = separate(k,[source,faces,np.full(len(faces),'Shell',dtype='<U15')])
    detail(k)
    for key,(v,f) in mesh.objects.items():
        count += export_mesh(key, np.asarray(v), np.asarray(f))
    objects = {o.name for o in bpy.context.scene.objects}
    assert {'Rear','Shell','Clip','Shoe','Front','Sight','Liner','BoltMetal',
            'ClipSpine','ClipInside','Dots','FrontDot','Safety','Bore'} <= objects
    assert ('Selector' in objects) == (k!='tec9')
    assert ('BoltFace' if k=='scar' else 'Handle') in objects
    assert count < 142000
    print('PACK', k, level, count, sorted(objects), flush=True)
    bpy.ops.export_scene.fbx(filepath=str(out/(k+'.fbx')),object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_space_transform=True,
        use_metadata=False,add_leaf_bones=False,bake_anim=False)
    return objects


def ejected_props(out):
    """Cosmetic brass for the world-space mesh particles, centred for spin."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh.objects = {}
    for name, span, width in [('fn2000',36,4.8),('scar',42,5.9),('mp7',25,4.1),('tec9',17,4.7)]:
        profile = [(-.5,.92),(-.47,1),(-.44,1),(-.43,.84),(-.4,.84),
                   (-.375,1),(.21,.94),(.32,.72),(.49,.72),(.5,.69),
                   (.5,.57),(.28,.57),(.25,.39),(.25,.005),(-.5,.005),(-.5,.92)]
        if name=='tec9':
            profile = profile[:6]+[(.45,.97),(.5,.93),(.5,.77),(.28,.77)]+profile[-4:]
        spin(name,(0,0,0),[(z*span,r*width) for z,r in profile],n=16,seal=False)
        v, f = mesh.objects[name]
        export_mesh(name,np.asarray(v),np.asarray(f))
    bpy.ops.export_scene.fbx(filepath=str(out/'Casings.fbx'),object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_space_transform=True,
        use_metadata=False,add_leaf_bones=False,bake_anim=False)


def build(work, out):
    os.chdir(work)
    close = out/'Close'
    close.mkdir(exist_ok=True, parents=True)
    for key in FRAME:
        field = bake(key, 'Field', out)
        near = bake(key, 'Close', close)
        assert field==near, (key,field^near)
        bpy.context.scene.render.image_settings.quality = 94
        image = bpy.data.images.load(str(work/(key+'.jpg')))
        image.scale(1024,1024)
        image.filepath_raw = str(out/(key+'_albedo.jpg'))
        image.file_format = 'JPEG'
        image.save()
        bpy.data.images.remove(image)
    ejected_props(out)
    render = Path(__file__).resolve().with_name('bake_arm_surfaces.py')
    saved = sys.argv
    try:
        sys.argv = [str(render),'--',str(close),*FRAME]
        runpy.run_path(str(render),run_name='__main__')
    finally:
        sys.argv = saved


if __name__=='__main__':
    args = sys.argv[sys.argv.index('--')+1:]
    build(Path(args[0]).resolve(), Path(args[1]).resolve())
