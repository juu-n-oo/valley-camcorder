"""Reproject the approved model-specific Blender legends on the segmented scans.

blender --background --factory-startup --python scan_legend.py -- RESOURCES OUTPUT
The two parameters are the Valley Resources directory and an output FBX.
Units below are in the Blender mesh space in mm. There are no per-item serials.
The previously authored Inscription source retains the text, outlines and fonts.
"""
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import bpy
import numpy as np
import sys

args = sys.argv[sys.argv.index("--")+1:]
assets = Path(args[0]).resolve()
target = Path(args[1]).resolve()
scans = assets / 'ScanArms'
# FAL has no replacement FBX, Eagle has its own material/relief.
MODELS = {
    "M9":"m9", "M9Frame":"m9", "G18":"glock18", "Revolver":"revolver",
    "MAC":"mac10", "UZI":"uzi", "SPAS":"spas12", "W87":"m1887",
    "W97":"m1897", "W97Gauge":"m1897", "Drill":"m30drill",
    "Kar98":"kar98k", "MP5":"mp5", "ACR":"acr", "AK74U":"ak74u",
    "AKM":"akm", "M16":"m16", "AUG":"auga3", "AWM":"awm",
    "Barrett":"barrett", "M4":"benellim4", "CheyTac":"cheytac"
}
# Choose the fixed/moving panel first. Do not bake letters across moving seams.
PARENT = {"G18":"Moving", "M9":"Moving", "Drill":"Moving", "W97":"PumpGrip"}
bpy.ops.wm.read_factory_settings(use_empty=True)

def read(path):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    bpy.ops.wm.fbx_import(filepath=str(path))
    info = {}
    for ob in bpy.context.scene.objects:
        if ob.type != 'MESH':
            continue
        geo = ob.data
        geo.calc_loop_triangles()
        points = np.empty((len(geo.vertices), 3), np.float32)
        geo.vertices.foreach_get('co',points.ravel())
        faces = np.empty((len(geo.loop_triangles),3), np.int32)
        geo.loop_triangles.foreach_get('vertices',faces.ravel())
        mat = np.array(ob.matrix_world, np.float64)
        points = (points @ mat[:3,:3].T + mat[:3,3])*1000
        info[ob.name] = (points, faces)
    return info

def outer_tree(info, allowed):
    start=0
    verts, polys, groups = [], [], []
    for key, (p,f) in info.items():
        if key not in allowed:
            continue
        verts.extend(p.tolist())
        polys.extend((f+start).tolist())
        groups.extend([key]*len(f))
        start+=len(p)
    if not verts:
        raise ValueError('no support '+str(allowed)+' '+str(list(info)))
    return BVHTree.FromPolygons(verts,polys,all_triangles=True),groups

def lookup(tree, side, y, z):
    hit, normal, index, dist=tree.ray_cast((side*220,y,z),(-side,0,0),230)
    if hit is None or side*hit[0]<2:
        return 0
    return side*hit[0]

def fallback(x):
    return np.array((x.min(0)+x.max(0))/2)
def fit(key, side, yz, surface, exterior):
    center = fallback(yz)
    height, width = np.ptp(yz,axis=0)
    # In the Blender axes, text baseline follows Y and its height follows Z.
    sample_y = np.linspace(-.5,.5,np.clip(1+int(height/4),8,22))
    sample_z = np.linspace(-.5,.5,np.clip(1+int(width/3),3,8))
    dy,dz=np.meshgrid(sample_y*height,sample_z*width)
    # Prefer the original panel, proportions and line length.
    best = float('inf')
    result = None
    for size in (1.,.91,.8,.69,.57):
        for lift in (0, 3, -3, 7, -7, 12, -12, 18, -18, 24, -24, 31, -31):
            for shift in (0, 7, -7, 16, -16, 27, -27, 39, -39, 54, -54, 67, -67, 82, -82, 96, -96):
                cost=abs(shift)*.016+abs(lift)*.052+6*(1-size)
                if cost>=best:
                    continue
                preferred={'W97': (-366.,41.), 'AKM': (-39.,59.)}.get(key,center)
                point=np.asarray(preferred)+(shift,lift)
                grid=np.empty(dy.shape)
                failed=False
                for ind in np.ndindex(dy.shape):
                    y=point[0]+dy[ind]*size
                    z=point[1]+dz[ind]*size
                    x=lookup(surface,side,y,z)
                    if x<3 or lookup(exterior,side,y,z)>x+.34:
                        failed=True
                        break
                    grid[ind]=x
                if failed:
                    continue
                # Penalize glyphs crossing an edge, even if it is static.
                gradients=max(np.abs(np.diff(grid, axis=0)).max(), np.abs(np.diff(grid, axis=1)).max())
                if gradients>3.8:
                    continue
                cost+=.88*gradients+.19*grid.std()
                if cost<best:
                    transformed=point+(yz-center)*size
                    values=np.array([lookup(surface,side,*p) for p in transformed])
                    if values.min()<=0:
                        continue
                    if np.ptp(values)>max(5,np.ptp(grid)+.95):
                        continue
                    result=(values,transformed,point,size)
                    best=cost
            if best<.075:
                break
    if result is None:
        raise ValueError(f'no location for {key} side {side} center={center}')
    return result

lettering=read(assets/'FieldArms/Inscription.fbx')
processed={}
required=set(MODELS)
for scan in sorted(set(MODELS.values())):
    info=read(scans/(scan+'.fbx'))
    exterior=outer_tree(info,info)[0]
    for key,model in MODELS.items():
        if model!=scan:
            continue
        allowed=[PARENT[key]] if key in PARENT else ['Shell','Rear']
        surface=outer_tree(info,allowed)[0]
        original,faces=lettering[key]
        baked=original.copy()
        for side in (-1,1):
            mask=side*original[:,0]>0
            if not any(mask):
                continue
            x,yz,point,scale = fit(key,side,original[mask,1:],surface,exterior)
            # Thin raised metal rim, following the actual scanned surface.
            relief=side*original[mask,0]
            relief-=np.min(relief)
            baked[mask,0]=side*(x+.126+np.clip(relief,0,.15)*.45)
            baked[mask,1:]=yz
            print('STAMP',scan,key,side,point.round(2),scale,len(x),flush=True)
        processed[key]=(baked,faces)
        required.remove(key)
assert not required
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
for key,(pts,faces) in processed.items():
    mesh=bpy.data.meshes.new(key)
    mesh.from_pydata((pts*.001).tolist(),[],faces.tolist())
    mesh.update()
    obj=bpy.data.objects.new(key,mesh)
    bpy.context.collection.objects.link(obj)
bpy.ops.export_scene.fbx(filepath=str(target),object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
print('LEGENDS',len(processed),target,flush=True)
