"""Prepare the supplied G11, FFAR and Model 700 scans for ZULY 00.

Run prepare_belt_arms.py with g11 ffar remington, then in Blender use
--python pack_burst_arms.py -- CACHE STAGING/ScanArms [TOOLS_DIR]
The source textures are shared by articulated scan islands. All sockets
and the generated trim stay in receiver space at both detail levels.
"""
import os
from pathlib import Path
import runpy
import sys
import bpy
import numpy as np

args = sys.argv[sys.argv.index('--')+1:]
tools = Path(args[2]).resolve() if len(args)>2 else Path(__file__).resolve().parent
sys.path.insert(0, str(tools))
try:
    sys.dont_write_bytecode = True
    import pack_belt_arms as mesh
    from pack_belt_arms import cut, export_mesh, rings, plate, spin, stud
finally:
    sys.path.pop(0)

# All cuts are expressed in the normalized scan space. Only the final
# vertex set is transformed to the same hand datum as the game props.
FRAME = {
    'g11': (-6.17, 73., 246.7, .75),
    'ffar': (.05, 63., 240.6, .764),
    'remington': (4.58, 263., 112.7, 1.118),
}


def local(k, x, y, h):
    x0, y0, h0, scale = FRAME[k]
    return ((x0-x)*scale, 68+(h-h0)*scale, (y0-y)*scale)


def separate(k, data):
    if k == 'g11':
        # Cut the black strip down inside the existing central channel.
        # Keep both raised shoulders and the two unused storage recesses.
        cut(data, 'Clip', (-16.16, 3.91, -409.1, -81., 298.9, 318.))
        cut(data, 'Handle', (34.63, None, 204., 293., 185., 263.))
        cut(data, 'Shoe', (-16., 4., -8., 20., 136.8, 181.8))
        cut(data, 'Optic', (None, None, None, None, 372., None))
        cut(data, 'Rear', (None, None, 300, None, None, None))
    elif k == 'ffar':
        # Split the well on the lower lip, rising diagonal and upper lip.
        # The hanging loop and the visible rounds in the window travel
        # with the magazine. The tab behind it stays on the receiver.
        cut(data, 'Clip', (None, None, 228, 353., None, 135.))
        cut(data, 'Clip', (-29., 29., 231., 334., None, 151.9))
        data[0][:, 2] -= .71*(data[0][:, 1]-237)
        cut(data, 'Clip', (-27.45, 27.6, 237., 285., 114.5, 151.9))
        data[0][:, 2] += .71*(data[0][:, 1]-237)
        cut(data, 'Clip', (-27.45, 27.6, 285., 331., 151.89, 185.98))
        cut(data, 'Shoe', (-9.5, 9.5, -8., 17.5, 156., 188.7))
        cut(data, 'Rear', (None, None, 359., None, None, None))
        cut(data, 'Handle', (32., None, -119., -74., 276., 312.))
        cut(data, 'Selector', (28.5, None, -30., -2., 210., 235.))
        # The narrow sight apertures are fused in the generated mesh.
        # Keep their mounting feet but rebuild open rings in both LODs.
        cut(data, 'Omit', (None, None, -105, -78, 337.1, None))
        cut(data, 'Omit', (None, None, 73., 112., 337.1, None))
    else:
        cut(data, 'Handle', (None, -13.8, 186., 221., 74., 118.))
        cut(data, 'Handle', (None, -8.2, 194., 207., 99., 121.))
        cut(data, 'BoltFace', (-12.3, 15., 200.5, 248., 101.3, 123.))
        cut(data, 'BoltFace', (-14.9, 9., 106.1, 160.2, 105.3, 125.))
        cut(data, 'Shoe', (-2., 11., 212., 232., 46.8, 64.7))
        cut(data, 'Optic', (None, None, -83., 295., 135., None))
        cut(data, 'Rear', (None, None, 322., None, None, None))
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

def rim(name, at, outer, inner, depth):
    # Rolled edge with an open centre and a return on the inside.
    e=min((outer-inner)*.25,.44)
    spin(name, at, [(-depth,outer-e),(-depth+e,outer),(depth-e,outer),
         (depth,outer-e),(depth,inner+e),(depth-e,inner),(-depth+e,inner),
         (-depth,inner+e),(-depth,outer-e)], n=round(32*mesh.detail),seal=False)


def safety(tip, radius):
    # Continue the orange game-identity ring and recessed dark backing.
    n = round(28*mesh.detail)
    spin('Safety',(0,68,tip),[(-5.86,radius-.7),(-5.43,radius),(-4.65,radius),
        (-4.38,radius-.38),(-3.73,radius-.38),(-3.51,radius),(3.2,radius),
        (4.14,radius-.84),(4.14,5.58),(3.48,5.12),(-.35,5.12),
        (-.35,5.64),(-5.86,radius-.7)],n=n,seal=False)
    spin('Bore',(0,68,tip),[(-.52,5.68),(.12,5.68)],n=n)


def detail(k):
    if k=='g11':
        safety(429.75-4.14,9.48)
        # The top part slides out towards the muzzle. The smooth lower
        # surface, end cap and follower must also exist in the field LOD.
        plate('ClipSpine',(0,108.07,228.35),(14.97,2.31,268.6),.67)
        plate('ClipSpine',(0,113.2,105.5),(14.76,11.3,29.2),.72)
        for side in (-1,1):
            plate('ClipSpine',(side*6.68,110.6,230.1),(1.68,4.56,263.57),.43)
        for z in (96.,100.2,104.4,108.6):
            plate('ClipInside',(0,113,z),(10.8,9.,3.64),.81)
        plate('Liner',(0,105.52,232.13),(15.84,2.76,268.92),.43)
        plate('Liner',(0,113,116.39),(15.65,12.8,1.07),.35)
        stud('BoltMetal',(-25.15,49.47,-132.),16.24,8.38,0)
        for z in (-126.1,-138.2):
            stud('BoltMetal',(-31.23,49.47,z),2.8,10.2,0)
        rim('GlassEdge',(0,196.5,-94),16.75,12.93,1.8)
    elif k=='ffar':
        safety(430.132-4.14,12.4)
        # Narrow stepped head hidden under the angled lip of the well.
        plate('ClipSpine',(0,4.33,-167.4),(38.92,23.88,73.36),1.12)
        plate('ClipSpine',(0,16.1,-167.4),(39.62,4.,73.8),.77)
        plate('ClipSpine',(0,21.5,-167.4),(34.82,8.14,70.22),1.)
        for x in (-7.3,7.3):
            spin('ClipInside',(x,24.8,-167.4),[(-29.1,4.61),(-28.,5.18),
                (-26.9,5.18),(-26.,4.36),(-24.,4.36),(-23.2,5.2),
                (5.,4.85),(9.,3.67),(14.,3.67),(19.,3.01),(27.,.55)])
        plate('Liner',(0,4.43,-167.18),(41.6,3.48,76.1),.96)
        for side in (-1,1):
            plate('Liner',(20.25*side,7.1,-166.),(1.6,13.81,74.),.57)
        plate('BoltMetal',(-24.26,106.,125.4),(3.7,6.8,29.7),.85)
        rear,front,h = -18.,118.,154.
        plate('Sight',(0,142.8,rear),(18.6,6.67,13.9),.91)
        plate('Sight',(0,146.4,rear),(9.21,4.77,6.8),.7)
        rim('Sight',(0,h,rear),8.73,6.14,1.72)
        plate('Front',(0,142.6,front),(13.3,5.2,10.5),.7)
        rim('Front',(0,h,front),10.73,9.09,1.74)
        spin('Front',(0,h,front),[(-10.,2.45),(-7.2,2.),(-6.12,1.68),
             (-5.83,.95),(-1.14,.95),(-.58,.64)],1)
        stud('FrontDot',(0,h-.71,front-.52),.75,1.05)
        for side in (-1,1):
            stud('Dots',(side*7.36,h-.3,rear-1.85),.66,.44)
    else:
        safety(853.03-4.14,11.82)
        spin('BoltMetal',(0,68.,0.),[(14.,8.74),(15.,10.35),(27.,10.35),
             (29.,9.61),(161.,9.61),(163.,8.7),(164.,7.1)])
        stud('Liner',(0,61.,121.),8.51,93.)
        rim('GlassEdge',(0,120.8,-24.92),18.25,15.47,2.11)
        # Single loose cartridge, carried by the right-hand contact.
        spin('Round',(0,78.,142.),[(-35.,5.61),(-34.5,5.96),(-33.,5.96),
             (-32.1,5.04),(-30.8,5.04),(-29.9,5.9),(7.,5.71),
             (11.,4.34),(15.21,4.34),(15.51,3.99)])
        spin('Point',(0,78.,142.),[(15.14,3.96),(19.7,3.91),
             (24.,3.49),(29.,2.58),(35.9,.61)])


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
    common = {'Rear','Shell','Shoe','Liner','BoltMetal','Handle','Safety','Bore'}
    common.update({'Clip','ClipSpine','ClipInside'} if k!='remington' else
                  {'BoltFace','Round','Point'})
    common.update({'Selector','Sight','Front','Dots','FrontDot'} if k=='ffar'
                  else {'Optic','GlassEdge'})
    assert common <= objects, (k,level,common-objects)
    assert count < 142000
    print('PACK', k, level, count, sorted(objects), flush=True)
    bpy.ops.export_scene.fbx(filepath=str(out/(k+'.fbx')),object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_space_transform=True,
        use_metadata=False,add_leaf_bones=False,bake_anim=False)
    return objects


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
    render = tools/'bake_arm_surfaces.py'
    saved = sys.argv
    try:
        sys.argv = [str(render),'--',str(close),*FRAME]
        runpy.run_path(str(render),run_name='__main__')
    finally:
        sys.argv = saved


if __name__=='__main__':
    args = sys.argv[sys.argv.index('--')+1:]
    build(Path(args[0]).resolve(), Path(args[1]).resolve())
