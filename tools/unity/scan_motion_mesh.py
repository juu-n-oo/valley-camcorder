import bpy,sys,re
import numpy as np
from pathlib import Path
out,assets=map(Path,sys.argv[sys.argv.index('--')+1:]);out.mkdir(parents=True,exist_ok=True)
keys={int(k):v for k,v in {"6":"deagle","7":"glock18","8":"revolver","9":"m9","10":"mac10","11":"uzi","12":"spas12","13":"m1887","14":"m1897","15":"m30drill","18":"FAL","19":"kar98k","20":"m16","21":"mp5","22":"acr","23":"ak74u","24":"akm","25":"auga3","26":"awm","27":"barrett","28":"benellim4","29":"cheytac"}.items()}
bpy.ops.wm.read_factory_settings(use_empty=True)
def geometry(folder,name):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    bpy.ops.wm.fbx_import(filepath=str(folder/(name+'.fbx')))
    chunks=[]
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH' or ob.name=='BB':continue
        mesh=ob.data
        mesh.calc_loop_triangles()
        m=np.asarray(ob.matrix_world)
        pts=np.zeros((len(mesh.vertices),3),'f')
        mesh.vertices.foreach_get("co",pts.ravel())
        pts=1000*(pts@m[:3,:3].T+m[:3,3])
        tris=np.empty((len(mesh.loop_triangles),3),'i')
        mesh.loop_triangles.foreach_get("vertices",tris.ravel())
        # Unity has a different handedness: reverse winding on the mirror.
        chunks.append((ob.name,pts[:,[0,2,1]]*[-1,1,-1],tris[:,::-1]))
    return chunks

for slot,name in keys.items():
    items=geometry(assets/("FieldArms" if slot==18 else "ScanArms"),name)
    a={}
    for lab,p,f in items:
        a[lab+"_v"]=p.astype("f");a[lab+"_f"]=f
    np.savez(out/(str(slot)+'.npz'),**a)
    print(slot,name," ".join(l for l,_,_ in items))
