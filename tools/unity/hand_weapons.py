"""Import supplied Tripo FBX files. Preserve UVs and full face density.
Usage: python hand_weapons.py path/to/handWeapons path/to/output
"""
from pathlib import Path
import bpy,sys,shutil,numpy as np
src,out=map(Path,sys.argv[-2:])
out.mkdir(parents=True,exist_ok=True)
def wood(coords,indices,original=None):
    # One longitudinal projection in object space for both halves, including
    # the overlap. Use the unpainted atlas island. Keep the painted red band.
    q=np.asarray(coords)[indices]
    result=np.stack((.607+q[:,:,0]*1.55+q[:,:,2]*1.33,
                     .147+(.093-q[:,:,1])*.382),axis=2)
    if original is not None:
        bitmap=bpy.data.images.load(str(src/'Club'/'basecolor.jpg'))
        bitmap.colorspace_settings.name='Non-Color'
        width,height=bitmap.size
        pixels=np.empty(width*height*4,np.float32)
        bitmap.pixels.foreach_get(pixels)
        atlas=pixels.reshape(height,width,4)
        xi,yi=(original.mean(axis=1)*[width,height]).astype(int).T
        rgb=atlas[yi%height,xi%width,:3]
        keep=(rgb[:,0]>rgb[:,1]*1.25)&(-q[:,:,1].mean(axis=1)>.205)
        result[keep]=original[keep]
        print('Original band faces',keep.sum())
        assert keep.sum()>500
    return result
def part(name,coords,faces,uv):
    mesh=bpy.data.meshes.new(name)
    mesh.vertices.add(len(coords))
    mesh.vertices.foreach_set("co",np.ascontiguousarray(coords,dtype=np.float32).ravel())
    mesh.loops.add(faces.size)
    mesh.loops.foreach_set("vertex_index",np.ascontiguousarray(faces,dtype=np.int32).ravel())
    mesh.polygons.add(len(faces))
    mesh.polygons.foreach_set("loop_start",np.arange(0,faces.size,3,dtype=np.int32))
    mesh.update()
    mesh.polygons.foreach_set("use_smooth",np.ones(len(faces),bool))
    mesh.uv_layers.new().data.foreach_set("uv",np.ascontiguousarray(uv,dtype=np.float32).ravel())
    o=bpy.data.objects.new(name,mesh)
    bpy.context.scene.collection.objects.link(o)
    print(name,len(coords),len(faces),flush=True)
for name in (('Club',) if '--club' in sys.argv else ('Club','Yedo')):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(src/name/(name+'.fbx')),use_image_search=False)
    obj=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    m=obj.data
    xyz=np.empty((len(m.vertices),3),np.float32)
    m.vertices.foreach_get('co',xyz.ravel())
    print(name,xyz.min(0),xyz.max(0),flush=True)
    m.calc_loop_triangles()
    t=np.empty((len(m.loop_triangles),3),np.int32)
    m.loop_triangles.foreach_get('loops',t.ravel())
    vi=np.empty(len(m.loops),np.int32)
    m.loops.foreach_get('vertex_index',vi)
    uv=np.empty((len(vi),2),np.float32)
    m.uv_layers.active.data.foreach_get('uv',uv.ravel())
    faces=vi[t]
    bpy.data.objects.remove(obj,do_unlink=True)
    def selected(label,mask,pivot,scale):
        indices,local=np.unique(faces[mask].ravel(),return_inverse=True)
        q=(xyz[indices]-pivot)*scale
        if label=='Barrel':
            # Shorten from the ferrule, preserving tang diameter and original UVs.
            q[:,0]=.098+(q[:,0]-.112)*.415
            q[:,1:]*=(1-.315*np.clip((q[:,0]-.098)/.063,0,1))[:,None]
            # Register the scan to the turned grip axis without rotating UVs.
            # Section extrema are insensitive to uneven vertex density on the stripe.
            z=q[:,0].copy()
            knots=np.linspace(.1,.298,100)
            samples=np.argsort(z)
            bounds=np.searchsorted(z[samples],np.stack((knots-.0011,knots+.0011),axis=1))
            def centres():
                out=[]
                for lo,hi in bounds:
                    pts=q[samples[lo:hi],1:3]
                    out.append((pts.min(axis=0)+pts.max(axis=0))*.5)
                return np.array(out)
            def report(label):
                c=centres()[knots>=.235]
                print(label,'head drift mm',np.round(np.linalg.norm(c,axis=1).max()*1000,4),
                      'middle mm',np.round(c[len(c)//2]*1000,3))
            report('original')
            # Remove slow lateral drift, preserving the original rounded tip and surface detail.
            for n in range(2):
                offsets=centres()
                for i in range(2):
                    line=np.convolve(np.pad(offsets[:,i],2,mode='edge'),[.08,.24,.36,.24,.08],mode='valid')
                    q[:,i+1]-=np.interp(z,knots,line)
            report('aligned')
            # Ease the scan into the straight grip, avoiding a raised collar.
            band=q[(q[:,0]>=.096)&(q[:,0]<.106),1:3]
            centre=(band.min(axis=0)+band.max(axis=0))*.5
            radial=q[:,1:3]-centre
            radius=np.linalg.norm(radial,axis=1)
            print('Neck before',centre,np.percentile(radius[q[:,0]<.106],[0,25,50,75,100]))
            w=np.clip((q[:,0]-.102)/.045,0,1)
            w=(w*w*(3-2*w))[:,None]
            join=radial/np.maximum(radius[:,None],1.e-7)*.01595
            q[:,1:3]=join*(1-w)+q[:,1:3]*w
            print('Neck radius',np.percentile(np.linalg.norm(q[q[:,0]<.102,1:3],axis=1),[0,50,100]))
            print('Club metres',q.min(axis=0),q.max(axis=0))
        coords=np.stack((q[:,1],-q[:,0],q[:,2]),axis=1)
        faces_local=local.reshape(-1,3)
        tex=uv[t[mask]]
        if label=='Barrel':tex=wood(coords,faces_local,tex)
        part(label,coords,faces_local,tex)
    if name=='Club':
        # The scan includes a human forearm. Keep the barrel, match a turned wooden tang at its cut.
        selected('Barrel',xyz[faces,0].max(axis=1)>-.036,[-.155,.003,.566],[.91,.58,.58])
        from math import pi,cos,sin
        rings=[(-.113,.010),(-.111,.021),(-.106,.026),(-.099,.026),(-.095,.021),(-.089,.016),(-.075,.015),(0,.0155),(.063,.01565),(.083,.01575),(.102,.0159),(.113,.01594),(.117,.01584),(.124,.01395)]
        v=[];f=[]
        for k,(z,r) in enumerate(rings):
            for i in range(64):
                a=2*pi*i/64
                v.append((cos(a)*r,-z*(.81 if z<0 else .875),sin(a)*r))
                if not k: continue
                j=(k-1)*64+i;h=(k-1)*64+(i+1)%64
                f.extend([(j,h,j+64),(h,h+64,j+64)])
        for j in range(1,63):
            a=(len(rings)-1)*64
            f.extend([(0,j+1,j),(a,a+j,a+j+1)])
        part('TurnedGrip',v,np.array(f),wood(v,np.array(f)))
    else:
        blade=xyz[faces,2].mean(axis=1)>.108
        selected('Blade',blade,[-.398,0,.216],[.90,.90,.90])
        selected('Sheath',~blade,[-.347,0,.035],[.90,.90,.90])
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),object_types={'MESH'},add_leaf_bones=False,bake_anim=False,use_tspace=False,axis_forward='-Z',axis_up='Y',apply_unit_scale=True)
    for key in ['basecolor','normal','rm']:
        shutil.copyfile(src/name/(key+'.jpg'),out/(name+'_'+key+'.jpg'))
