"""Reconstruct the hidden knuckles of the supplied scan in the hinge frame.

Use from build_flip_phone.py, after decimation. The two inserts are part of
the original shells. They share the existing texture and pivot. Dimensions
along the cut are in 1/1000 of the scan's local unit. Between sections the
occluded parts are inferred from the exposed end collars.
"""
import bpy, bmesh, numpy as np, struct
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

def add_joint(group):
    # Lofts are closed across the parting plane, so both the open and
    # folded positions present an outside, even through the crease.
    bm=bmesh.new()
    def loft(profile,stations,side=1):
        rings=[]
        for x,sy,sz,by,bz in stations:
            rings.append([bm.verts.new((side*x*.001,(by+y*sy)*.001,(bz+z*sz)*.001)) for y,z in profile])
        for lo,hi in zip(rings,rings[1:]):
            for i in range(len(lo)):
                bm.faces.new([lo[i-1],lo[i],hi[i],hi[i-1]])
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1][::-1])
    if group==1:
        # Back of the moving barrel. Recess it just behind the original
        # front face and join the shell below the earpiece, clear of the LCD.
        arc=[(24,19),(26,46),(24,62),(18,65),(13,65),(9,64),
             (5,62.9),(1,60.1),(-3,56),(-6.1,51.5),(-10.6,44.2),
             (-15.3,38.6),(-20.1,33.8),(-22.2,29.4),(-21,19),(-13,9),(4,9)]
        loft(arc,[(-77,.86,.92,2,2),(-75,.96,.98,1,.4),(-72,1,1,0,0),
                  (0,1,1,0,.33),(72,1,1,0,0),(75,.96,.98,1,.4),(77,.86,.92,2,2)])
        # The small shoulder above each stationary hinge ear is part of
        # the cover, not the chassis. Its sloping edge follows the hinge.
        for s in [-1,1]:
            loft([(26,29),(38,29),(38,59),(28,64),(17,64),(14,62),
                  (12.7,58),(12.7,47),(14,42),(18,36),(23,33)],
                 [(73,1,1,0,0),(101,1,1,0,0),(116,.97,.96,1,1.1),
                  (121,.94,.92,2,2),(124,.89,.83,3,5)],s)
    else:
        # Hinge pin behind the rotating middle, held by stationary end
        # collars. Keep the front half of the scan fully exposed.
        pin=[(-49,6),(-34,6),(-24,6),(-18,7),(-9,4),(1,4),(9,9),(12,19),(11,29),
             (7,37),(-3,43),(-21,45),(-37,42),(-48,34),(-51,16)]
        loft(pin,[(-99,.94,.95,-1,1),(-85,1,1,0,0),(85,1,1,0,0),(99,.94,.95,-1,1)])
        for s in [-1,1]:
            loft([(-33,1),(-16,-4),(-5,-7),(3,-7),(12,-3),(17,3),
                  (21,11),(22.5,19),(21.7,24),(19,30),(14,36),(7,40),
                  (0,43),(-11,45),(-22,47),(-37,46)],
                 [(78,.96,.98,0,0),(80,1,1,0,0),(106,1,1,0,0),
                  (117,.96,.96,0,.4),(121,.90,.88,-.25,2),
                  (124,.8,.76,-1,3.2)],s)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.verts.index_update()
    assert all(e.is_manifold for e in bm.edges) and bm.calc_volume(signed=True)>0
    coords=np.array([v.co[:] for v in bm.verts],dtype='<f4')
    faces=np.array([[v.index for v in f.verts] for f in bm.faces],dtype='<i4')
    assert all(f.calc_area()>1e-10 for f in bm.faces)
    bm.free()
    # Small swatch from the unprinted silver-grey shoulder of this same atlas.
    uv=np.column_stack((.78932+.012*coords[:,0],.34391+.04*coords[:,1]))
    return np.column_stack((coords,uv)).astype('<f4'),faces

def join_shells(payload,verify=False):
    parts=[]
    stream=memoryview(payload)
    for k in range(3):
        n,m=struct.unpack_from('<ii',stream,0)
        verts=np.frombuffer(stream[8:8+20*n],'<f4').reshape(-1,5)
        tris=np.frombuffer(stream[8+20*n:8+20*n+4*m],'<i4').reshape(-1,3)
        stream=stream[8+20*n+4*m:]
        if k!=2:
            extra,faces=add_joint(k)
            verts=np.concatenate((verts,extra))
            tris=np.concatenate((tris,faces+n))
        parts.append((verts,tris))
    assert len(stream)==0
    if verify:
        check(parts)
    return b''.join(struct.pack('<ii',len(v),t.size)+v.tobytes()+t.tobytes() for v,t in parts)

def check(parts):
    for shut in [0,30,60,90,120,135,150]:
        import math
        count=0
        pts=[];idx=[]
        for k,(verts,tris) in enumerate(parts[:2]):
            rot=Matrix.Rotation(math.radians(-shut if k else 0),3,'X')
            idx.extend((tris+len(pts)).tolist())
            pts.extend([rot@Vector(tuple(p[:3])) for p in verts])
        shell=BVHTree.FromPolygons(pts,idx,all_triangles=True)
        # Sight lines at the joint; ignore the part outside the housing.
        worst=[]
        for pitch in [0,18,34]:
            cam=Matrix.Rotation(math.radians(pitch),3,'X')
            direction=cam@Vector((0,0,1))
            upper=cam@Vector((0,1,0))
            for x in range(-112,113,2):
                for y in range(-25,18):
                    ray=Vector((x*.001,0,0))+upper*y*.001
                    eye=ray-direction*.43
                    for _ in range(24):
                        hit=shell.ray_cast(eye,direction,.86)
                        if hit[0] is None or hit[1].dot(direction)<0:break
                        eye=hit[0]+direction*.00002
                    if hit[0] is None:
                        count+=1
                        if len(worst)<3:worst.append((pitch,x,y))
        print("fold",shut,"exposed rays",count,"of",3*113*43,worst)
        if count:raise ValueError(f"Open joint at {shut} degrees, uncovered rays {worst}")
