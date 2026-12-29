"""Safety caps for the Unity scan assemblies.

The centres follow the visible front contours of the supplied game meshes.
The virtual shot socket is the centre of each orange rim, computed on load.
Run with Blender in background mode. Key order is import-independent.
"""
from pathlib import Path
from math import pi,cos,sin
import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
out=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/ScanArms/Tips.fbx'

# x/y/front in the game's local frame, trim width, opening and overlap.
# The two cartridges above the lower one have separate, mirrored sockets.
rims={
 'deagle':[(0,70.85,199,8.4,5.75,2.4)],
 'glock18':[(.4,72.7,151,6.75,3.7,3)],
 'revolver':[(0,69,225,9.3,5.6,4)],
 'm9':[(.84,73.8,171,7.55,5.12,5)],
 'mac10':[(-1.44,57.3,178,7.2,3.65,8)],
 'uzi':[(-5.04,52.62,251,9.25,5.42,8)],
 'spas12':[(-.55,80.5,722,12.2,8.52,10)],
 'm1887':[(.1,68.2,571,9.75,7.6,8)],
 'm1897':[(.15,86.8,683,12.7,8.88,17)],
 'm30drill':[(-17.6,70.7,765,15.08,11.8,5),(17.62,70.7,765,15.08,11.8,5),(.55,45.2,765,9.32,6.7,4)],
 'kar98k':[(-9.65,66.28,830,10.42,5.6,8)],
 'm16':[(-2.36,66.66,710,13.1,9.5,6)],
 'mp5':[(8.6,62.14,356,7.62,4.22,8)],
 'acr':[(2.53,66.8,630,8.33,5.72,9)],
 'ak74u':[(-9.1,65.6,415,12.2,8.5,6)],
 'akm':[(2.08,75.2,660,15.2,11.3,6)],
 'auga3':[(13.14,66.1,320,14.85,9.65,6)],
 'awm':[(-5.9,63.43,920,13.34,8.64,6)],
 'barrett':[(4.2,68.0,1040,13.85,9,7)],
 'benellim4':[(-2.45,72.37,717,15.4,11.85,17)],
 'cheytac':[(.45,64.78,1020,16.9,9.0,7)]
}

def spin(name,x,y,z,profile):
    # A moulded lip and a return chamfer cast a real shadow on the recess.
    n=48
    vs=[]
    for radius,axial in profile:
        for k in range(n):
            a=k*2*pi/n
            vs.append((-(x+cos(a)*radius)*.001,-(z+axial)*.001,(y+sin(a)*radius)*.001))
    fs=[]
    for i in range(len(profile)-1):
        for j in range(n):
            a,b=i*n+j,i*n+(j+1)%n
            fs.append((a,a+n,b+n,b))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vs,[],fs)
    mesh.update()
    for i,p in enumerate(mesh.polygons):
        p.use_smooth=profile[i//n][1]!=profile[i//n+1][1]
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.scene.collection.objects.link(obj)
for model,group in rims.items():
    for j,(x,y,z,r,h,tail) in enumerate(group):
        name=model+'_'+str(j)
        spin('Ring_'+name,x,y,z,[(r-.6,-tail),(r,-tail+.65),(r,1.4),(r-.31,1.71),(r-.31,2.17),
            (r,2.48),(r,4.1),(r-.28,4.65),(r-.83,4.96),(h+.48,4.96),(h,4.43),(h,3.64),
            (h-.3,3.3),(h-.3,-tail),(r-.6,-tail)])
        spin('Well_'+name,x,y,z,[(h+.06,3.75),(h-.17,3.45),(h-.35,1.4),(h-.61,.94),
                                  (.001,.94),(.001,.1),(h+.06,.1),(h+.06,3.75)])
bpy.ops.export_scene.fbx(filepath=str(out),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
                         bake_space_transform=True,use_metadata=False,add_leaf_bones=False)
