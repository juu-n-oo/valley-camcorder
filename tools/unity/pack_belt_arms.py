"""Build the two animated belt props for ScanArms, without touching earlier models.

Blender --background --factory-startup --python prepare_belt_arms.py -- CACHE [ZIP_DIR]
Blender --background --factory-startup --python pack_belt_arms.py -- CACHE STAGING/ScanArms

The field and close FBX files contain the same named, origin-aligned renderers.
Archive coordinates below are in thousandths of one source span. Art coordinates
are Unity-local millimetres, converted to Blender at export. The visible details
under the covers, the enamel and the segmented belts are game artwork.
"""
from pathlib import Path
import os
import runpy
import sys
import bpy
import numpy as np
from math import sin,cos,tau

def cut(data,name,bounds,source='Shell'):
    """UV-preserving plane cuts through fused scan triangles, as in pack_scan_arms."""
    verts,tris,tags=data
    planes=[(i//2,n,1 if i%2==0 else -1) for i,n in enumerate(bounds) if n is not None]
    inside=possible=(tags==source)
    for axis,val,sign in planes:
        ok=(verts[:,axis]-val)*sign>=0
        v=ok[tris]
        inside=inside&v.all(axis=1)
        possible=possible&v.any(axis=1)
    tags[inside]=name
    hit=possible&~inside
    if not np.any(hit):return
    cache={}
    new=list(verts)
    faces=[]
    names=[]
    def emit(tag,poly):
        for j in range(1,len(poly)-1):
            faces.append((poly[0],poly[j],poly[j+1]))
            names.append(tag)
    for face in tris[hit]:
        poly=face.tolist()
        for axis,val,sgn in planes:
            if len(poly)<3:break
            left=[];right=[]
            for a,b in zip(poly[-1:]+poly[:-1],poly):
                da=(new[a][axis]-val)*sgn;db=(new[b][axis]-val)*sgn
                if da*db<0:
                    key=(min(a,b),max(a,b),axis,val)
                    if key not in cache:
                        point=new[a]+(new[b]-new[a])*(da/(da-db))
                        point[axis]=val
                        cache[key]=len(new)
                        new.append(point)
                    left.append(cache[key]);right.append(cache[key])
                if db>=0:left.append(b)
                if db<=0:right.append(b)
            if len(right)>=3 and any((new[j][axis]-val)*sgn<0 for j in poly):
                emit(source,right)
            poly=left
        emit(name,poly)
    data[0]=np.asarray(new)
    data[1]=np.vstack((tris[~hit],np.asarray(faces,dtype='i').reshape(-1,3)))
    data[2]=np.concatenate((tags[~hit],np.asarray(names,dtype=tags.dtype)))

def export_mesh(name,v,f,uv=None,smooth=False):
    # Source windings are already Blender-native. New art uses Unity axes.
    points=v[:,(0,2,1)]*np.array([-.001,-.001,.001])
    if uv is None:f=f[:,::-1]
    a,b,c=points[f].transpose(1,0,2)
    f=f[np.linalg.norm(np.cross(b-a,c-a),axis=1)>1.e-13]
    assert len(f) and np.isfinite(points).all(),name
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(points.tolist(),[],f.tolist())
    if uv is not None:
        u=mesh.uv_layers.new()
        u.data.foreach_set('uv',np.ascontiguousarray(uv[f],dtype='f').ravel())
    if smooth:mesh.polygons.foreach_set('use_smooth',np.ones(len(f),bool))
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    assert name==obj.name
    return len(f)

def rings(name,pos,coords,axis=2,twist=0,seal=True):
    """Axial loft. Rings are consistently counter-clockwise from the front."""
    vertices,faces=objects.setdefault(name,([],[]))
    start=len(vertices)
    n=len(coords[0]);rows=len(coords)
    for ring in coords:
        for x,y,z in ring:
            if twist:x,y=cos(twist)*x-sin(twist)*y,sin(twist)*x+cos(twist)*y
            xyz=(x,y,z) if axis==2 else (z,x,y) if axis==0 else (y,z,x)
            vertices.append(tuple(a+b for a,b in zip(pos,xyz)))
    for i in range(1,rows):
        for j in range(n):
            a=start+(i-1)*n+j;b=start+(i-1)*n+(j+1)%n
            faces.extend(((a,b,b+n),(a,b+n,a+n)))
    if seal:
        end=start+(rows-1)*n
        for j in range(1,n-1):
            faces.extend(((start,start+j+1,start+j),(end,end+j,end+j+1)))

def spin(name,pos,profile,axis=2,n=None,seal=True):
    n=n or round(14*detail)
    dirs=[(cos(i*tau/n),sin(i*tau/n)) for i in range(n)]
    rings(name,pos,[[(x*r,y*r,d) for x,y in dirs] for d,r in profile],axis=axis,seal=seal)

def stud(name,pos,r,length,axis=2):
    b=min(.45,.2*length,.2*r)
    spin(name,pos,[(-length/2,r-b),(-length/2+b,r),(length/2-b,r),(length/2,r-b)],axis)

def plate(name,pos,size,b=.5,twist=0):
    x,y,z=[s/2 for s in size]
    e=min(b,x*.75,y*.75,z*.65)
    def layer(h,inset):
        a=x-inset;c=y-inset;d=min(e,a*.75,c*.75)
        return [(-a+d,-c,h),(a-d,-c,h),(a,-c+d,h),(a,c-d,h),
                (a-d,c,h),(-a+d,c,h),(-a,c-d,h),(-a,-c+d,h)]
    rings(name,pos,[layer(-z,e*.55),layer(-z+e,0),layer(z-e,0),layer(z,e*.55)],twist=twist)

def pad(name,pos,size,twist=0):
    x,y,z=[s/2 for s in size]
    rings(name,pos,[[(x*a,y*b,h) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]
                    for h in (-z,z)],twist=twist)

def trim_scan(key,data):
    if key=='m60':
        cut(data,'Rear',(None,None,300,None,None,None))
        cut(data,'Shoe',(-47,-32,175,190.3,51.8,71))
        cut(data,'BoltFace',(None,-62.2,109,139,97,121))
        cut(data,'Omit',(-59,-20,91.7,111,203.3,None))
        cut(data,'Omit',(-53,-28,-407,-369,207.4,None))
        cut(data,'Cover',(-66,-5.8,113,245,154.4,None))
        cut(data,'Shell',(-24.2,-20.7,113,113.5,169.8,173.3),'Cover')
        # Original belt and border of the cloth bag are fused together.
        cut(data,'Omit',(-55,14,126,211.3,138.9,154.4))
        cut(data,'Omit',(-24,14,117,211,138.9,154.4))
        cut(data,'Clip',(-14.3,None,108,223,None,140.7))
        cut(data,'Clip',(-21,-14.3,111,217.1,None,100))
    else:
        cut(data,'Rear',(None,None,265,None,None,None))
        cut(data,'Shoe',(29.5,41.7,152.8,161.7,122.5,145))
        cut(data,'Cover',(-18,-8,63,92,191.3,202))
        cut(data,'BoltFace',(None,7.62,65,94,163,191.3))
        cut(data,'Omit',(18,53,101.5,128,250.3,None))
        cut(data,'Omit',(22,50,-451,-433,251.3,None))
        # The original right flap crosses all three fused surfaces. Finish
        # the cut before assigning the cover so no fragments float in mid-air.
        cut(data,'Omit',(-49,-12.9,-39.5,50.5,200.4,237.9))
        cut(data,'Cover',(-43.5,67.4,-33,245,201.9,None))
        cut(data,'Cover',(-13,-8.5,-39.9,-33,201.9,228))
        cut(data,'Omit',(-39,-17.8,-26,40,110.7,201.9))
        cut(data,'Clip',(None,None,-47.6,64,None,137.8))
        cut(data,'Clip',(-100,-23.5,-46,64,137.8,152))
    raw,f,tags=data
    x,y,h=raw[:,:3].T
    xyz=(np.stack((-40-x,h-122,214-y),1)*1.08 if key=='m60'
         else np.stack((35.5-x,h-195,204-y),1)*1.10)
    xyz[:,1]+=68
    count=0
    for tag in np.unique(tags):
        if tag=='Omit':continue
        ids,tri=np.unique(f[tags==tag],return_inverse=True)
        count+=export_mesh(str(tag),xyz[ids],tri.reshape(-1,3),raw[ids,3:],True)
    return count

def sights(m60):
    # A clear sight line. Raised enamel is integral to each pair of meshes.
    rear,front,height=(121,657,171) if m60 else (99,711,139)
    # The visible centre of the front paint sits slightly below the
    # blade datum. Match both rear studs in the actual player camera.
    if m60:
        plate('Sight',(0,158.4,rear),(23.1,7.8,9.8),.73)
        for side in (-1,1):
            plate('Sight',(side*8.25,170.1,rear),(4.1,21.7,6.8),.6)
            stud('Sight',(side*11.7,157.1,rear),3.6,2.4,0)
            stud('Dots',(side*8.15,height-.48,rear-3.48),.84,.46)
        plate('Sight',(0,180.65,rear),(20.48,2.8,6.8),.69)
        plate('Sight',(0,162.18,rear),(14.6,2.4,7.2),.35)
        for i in range(4):
            pad('Sight',(10.49,167.8+2*i,rear),(1.05,.7,4))
        plate('Front',(0,161.8,front),(10.8,4.7,20.2),.77)
        plate('Front',(0,164.4,front),(5.6,3.6,8.5),.45)
    else:
        # Tall shoulders surround the small opening seen in the player's video.
        plate('Sight',(0,130.65,rear),(29.4,4.3,13.1),.57)
        for side in (-1,1):
            plate('Sight',(side*8.5,136.48,rear),(10.46,10.1,8.9),.95)
            plate('Sight',(side*11.8,132.55,rear+4.5),(7.5,6.4,8.6),.82)
            stud('Sight',(side*15.59,131.6,rear+2),2.65,3.5,0)
            stud('Dots',(side*5.74,height-.48,rear-4.44),.72,.42)
        plate('Front',(0,130.2,front),(6.4,3.7,11.2),.54)
        plate('Front',(0,132.23,front),(4.8,3.6,7.3),.39)
    y=height-.28
    # Front blade, tapered crown and a small off-white inlay on the rear face.
    rings('Front',(0,y,front),[[(a*z,b*x,h) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]
            for h,x,z in [(-6.8,2.12,3.15),(-1.5,2,2.5),(0,1.9,1.33)]],1)
    plate('FrontDot',(0,y-1.38,front-2.51),(1.13,2.03,.42),.12)
    end=771.12 if m60 else 774.4
    radius=12.15 if m60 else 16.7
    # Conspicuous continuous orange shell and dark, recessed toy face.
    spin('Safety',(0,68,end),[(-6.9,radius-.8),(-6.5,radius),(-5.7,radius),
        (-5.45,radius-.35),(-4.75,radius-.35),(-4.6,radius),(3.98,radius),
        (4.96,radius-.95),(4.96,7.2),(4.54,6.8),(.5,6.8),(.5,7.4),(-6.9,radius-.8)],
        n=round(28*detail),seal=False)
    spin('Bore',(0,68,end),[(.1,7),(.86,7)],n=round(28*detail))

def belt(m60):
    # Slot 00 is the nearest to the opening. Common origins let the runtime
    # move the brass, link and coloured end of each item together.
    path=([(-13.8,95.1),(-27.59,95.43),(-40.84,92.12),(-52.47,84.94),(-62.25,75.46)]
          if m60 else [(53.61,90.58),(64.95,80.25),(68.51,65.36),(68.67,49.84),
                       (68.72,34.34),(68.76,18.84),(68.83,3.33),(68.85,-12.14)])
    station=52 if m60 else 215
    for j,(x,y) in enumerate(path):
        pos=(x,y,station)
        tone='BeltBrass%02d'%j;band='BeltLink%02d'%j;tip='BeltTip%02d'%j
        r=5.58 if m60 else 6.14
        n=round(detail*12)
        spin(tone,pos,[(-36.3,r-.38),(-35.94,r),(-34.66,r),(-34.43,r-.72),
            (-33.12,r-.72),(-32.8,r),(-27.5,r),(-25,r-.24),(3.5,r-.54),
            (7,r-1.78),(11.3,r-1.83)],n=n)
        spin(tip,pos,[(10.92,3.67),(15,3.59),(20.3,3.04),(25.6,1.81),
                      (29.2,.52),(29.48,.27)],n=n)
        spin(band,pos,[(-36.51,1.83),(-36.08,1.99)],n=10)
        for d,w in ((-26.8,4),(-16.3,8.4),(-3.6,5.8)):
            spin(band,pos,[(d-w*.5,r-.31),(d-w*.5+.38,r+.57),
                          (d+w*.5-.48,r+.54),(d+w*.5,r-.39)],n=n)
        if j+1<len(path):
            xa,ya=path[j+1]
            # Narrow linked tabs allow each joint to move with the scan.
            for d in (-25.7,-6.3):
                plate(band,((x+xa)*.5,(y+ya)*.5,station+d),
                      (9.3,3.52,4.33),.45,np.arctan2(ya-y,xa-x))
        pad(band,(x+r-.37,y,station-15.25),(1.39,3.42,24.5))

def lining(m60):
    # Material breaks in these plates remain visible as the lids tilt away.
    # The insides are relief artwork. No black, unbacked cut edges.
    if m60:
        plate('CoverInside',(-7.19,105.92,36.91),(52.66,5.1,142.68),1.15)
        plate('CoverInside',(-1.61,110.15,-32.76),(41.42,16.1,2.11),.72)
        plate('CoverInside',(0,110.18,108.1),(43.4,16,1.5),.49)
        plate('CoverRail',(-5.26,102.62,32.34),(12.15,1.61,121.35),.68)
        for i in range(13):
            stud('CoverInside',(-5.26,101.72,-22.45+9.17*i),3.02,.64,1)
        for x in (-27,15):
            plate('CoverInside',(x,103.21,41.78),(3.69,2.76,116.18),.78)
            for z in (-13,13,66,84):
                stud('CoverRail',(x,101.63,z),1.54,.79,1)
        for z in (73,81,95):
            plate('CoverRail',(-3.21,101.64,z),(33.1,3.22,4.32),.8)
        plate('Liner',(-.04,86.65,48.35),(45.07,5.18,96.11),1.18)
        plate('Liner',(-21.06,86.91,52.03),(30.04,4.68,93.87),.72)
        plate('Liner',(-.02,98.46,-17.49),(43.69,9.98,37.93),1.02)
        plate('Liner',(-.02,98.46,101.35),(43.69,9.98,17.96),.97)
        plate('Liner',(15.19,94.31,46.96),(6.15,17.98,93.63),1.02)
        for x in (-15.3,0,15.3):
            plate('FeedRail',(x,89.21,47.85),(3.13,1.21,83.45),.52)
        for z in (5.78,89.78):
            plate('FeedRail',(-11.6,93.28,z),(45.02,10.46,4.29),.86)
            for x in (-29.55,6.83):stud('Liner',(x,98.58,z),1.72,.65,1)
        for i in range(5):
            pad('FeedRail',(-2.87,89.64,22.8+10.8*i),(17.52,.74,2.12))
        for side in (-1,1):
            plate('FeedRail',(side*15.52,103.2,-12.48),(3.94,1.26,26.7),.51)
            stud('Liner',(side*15.52,103.94,-22.36),1.25,.61,1)
        plate('Liner',(-25.1,58.81,54.37),(4.57,56.11,99.49),1.25)
        for z in (12.76,95.32):
            plate('Liner',(-27.51,59.24,z),(2.36,53.62,10.95),1.04)
            for h in (40.22,78.82):
                stud('FeedRail',(-28.67,h,z),3.16,1.02,0)
                stud('Liner',(-29.2,h,z),1.75,.38,0)
        for h in (42.23,62.73,77.48):
            plate('Liner',(-27.61,h,54.71),(1.74,3.75,68.05),.73)
        plate('FeedRail',(-27.54,58.84,54.71),(.92,.98,54.34),.28)
        plate('Liner',(22.74,52.81,94.46),(2.12,17.82,18.79),.71)
        plate('ClipInside',(-30.44,58.04,53.82),(6.47,57.14,92.97),1.8)
        plate('ClipInside',(-42,84.15,53.15),(28.22,4.41,88.77),.98)
        for z in (12.45,94.12):
            plate('ClipInside',(-44.69,85.71,z),(31.91,4.82,4.94),1.11)
        for x in (-30.8,-35.26):
            plate('ClipInside',(x,85.93,52.48),(2.16,3.24,72.86),.4)
    else:
        plate('CoverInside',(1.87,78.14,107.7),(56.94,5.18,305),1.42)
        plate('CoverInside',(4.85,86.12,-44.26),(44.72,22.38,2.12),.74)
        plate('CoverInside',(1.59,87.93,260.4),(51.28,24.71,1.41),.48)
        for x in (-20.24,22.3):
            plate('CoverInside',(x,74.59,109.94),(4.73,4.42,272.51),.97)
            plate('CoverRail',(x,72.43,99.51),(1.34,.79,234.94),.28)
            for z in (-20,110,196,243):
                stud('CoverRail',(x,72.08,z),1.87,.9,1)
        plate('CoverInside',(1.61,74.93,100.37),(14.64,3.43,261.34),1.39)
        plate('CoverRail',(1.61,73.05,106.21),(6.32,.54,244.17),.21)
        for z in (194,226,249):
            plate('CoverInside',(3.89,72.73,z),(43.29,2.56,5.99),.73)
        plate('CoverInside',(42.34,90.8,215.3),(26.47,32.7,86.9),1.32)
        plate('CoverInside',(67.91,93.95,215.4),(39.79,3.66,84.5),.76,-.681)
        for z in (180.9,249.9):
            plate('CoverInside',(68.53,95.05,z),(30.64,2.71,5.5),.65,-.681)
            stud('CoverRail',(74.21,92.37,z),1.83,2.23,1)
        plate('CoverInside',(50.5,105.82,214.3),(8.82,4.13,77.11),.65)
        stud('CoverInside',(84.63,80.95,215.4),5.49,89.2)
        for z in (170.4,260.4):
            stud('CoverRail',(84.63,80.95,z),2.38,1.05)
        plate('Liner',(1.28,70.7,108.76),(54.47,9.14,305.9),1.37)
        plate('Liner',(27.67,69.33,216.21),(27.47,10.39,91.67),1.04)
        plate('Liner',(43.57,66.89,215.77),(24.32,6.45,82.63),.94)
        for x in (-15.28,17.86):
            plate('FeedRail',(x,75.5,107.8),(4.24,.95,288.3),.39)
            for z in (-29.42,64.84,160.1,245.41):
                stud('Liner',(x,76.15,z),1.65,.74,1)
        for z in (177.3,252.48):
            plate('FeedRail',(34.33,72.56,z),(37.81,5.64,3.02),.74)
        for i in range(7):
            pad('FeedRail',(2.58,75.38,203.14+i*5.21),(20.64,.8,2.07))
        plate('Liner',(29.53,50.44,136.32),(2.23,30.82,32.04),.86)
        plate('Liner',(5.28,8.53,214.64),(44.53,9.6,111.98),1.12)
        plate('ClipInside',(5.21,2.39,214.87),(47.16,5.82,115.08),1.2)
        plate('ClipInside',(66.88,-23.64,214.58),(27.35,6.96,80.35),1.04)
        plate('ClipInside',(82.29,-1.75,215.21),(5.56,36,85.31),1.07,-.52)
        for z in (191.7,235.9):
            plate('ClipInside',(84.36,-.83,z),(5.35,26.42,4.13),.6,-.52)
        for z in (176.6,253.35):
            plate('ClipInside',(68.9,-12.67,z),(24.75,22.93,3.76),.86)
    # Hinge trim belongs to the fixed casting.
    y,z=(114,102) if m60 else (94,261)
    for side in (-1,1):
        stud('Liner',(side*22.9,y,z),4.81,11.76,0)
        stud('FeedRail',(side*28.79,y,z),3.62,1.15,0)

def bake(k,level,out):
    global objects,detail
    objects={}
    detail=1.5 if level=='Close' else 1
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with np.load(k+'-'+level+'.npz') as d:
        src=np.column_stack((d['v'].astype('d')*1000,d['uv']))
        f=d['f']
    data=[src,f,np.full(len(f),'Shell',dtype='<U15')]
    count=trim_scan(k,data)
    sights(k=='m60')
    lining(k=='m60')
    belt(k=='m60')
    for key,(v,t) in objects.items():
        count+=export_mesh(key,np.asarray(v),np.asarray(t))
    print('PACK',k,level,count,sorted(o.name for o in bpy.context.scene.objects),flush=True)
    assert count<164000
    file=out/(k+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(file),object_types={'MESH'},axis_forward='-Z',
        axis_up='Y',bake_space_transform=True,use_metadata=False,add_leaf_bones=False,bake_anim=False)
    return {o.name for o in bpy.context.scene.objects}

def build(work,out):
    os.chdir(work)
    close=out/'Close'
    close.mkdir(exist_ok=True,parents=True)
    keys=('m60','pecheneg')
    for key in keys:
        a=bake(key,'Field',out)
        b=bake(key,'Close',close)
        assert a==b,(key,a^b)
        bpy.context.scene.render.image_settings.quality=94
        image=bpy.data.images.load(str(work/(key+'.jpg')))
        image.scale(1024,1024)
        image.filepath_raw=str(out/(key+'_albedo.jpg'))
        image.file_format='JPEG'
        image.save()
        bpy.data.images.remove(image)
    render=Path(__file__).resolve().with_name('bake_arm_surfaces.py')
    saved=sys.argv
    try:
        sys.argv=[str(render),'--',str(close),*keys]
        runpy.run_path(str(render),run_name='__main__')
    finally:
        sys.argv=saved

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    build(Path(args[0]).resolve(),Path(args[1]).resolve())
