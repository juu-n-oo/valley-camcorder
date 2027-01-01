"""Rig the existing FlipPhone scan without replacing its geometry, UVs or artwork.

Blender 5.3: blender -b --factory-startup --python tools/unity/phone_contacts.py
Optional -- path/to/Shell.bytes path/to/Contacts.bytes
The local abscissas below are in thousandths of one scan unit, pre-scale.
The pitch/handset frame is the same as in build_flip_phone.py. Matched to
the supplied keypad, in particular its slanted 1/3/7/9 rows. An alternative
contemporary reference for the layout of the soft keys and four-way rocker:
https://images.samsung.com/is/content/samsung/p5/de/aboutsamsung/2002_E.pdf#page=27
The key pitch and panel normals are sampled on this handset. Elastic rim
width and 0.38 mm stroke are inferred. No external image data is embedded.
"""
import bpy, math, struct, sys
from pathlib import Path
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

folder=Path(__file__).resolve().parents[2]/'unity/Assets/Valley/Resources/FlipPhone'
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
file=Path(args[0]) if args else folder/'Shell.bytes'
dest=Path(args[1]).resolve() if len(args)>1 else folder/'Contacts.bytes'
bpy.ops.wm.read_factory_settings(use_empty=True)
payload=file.read_bytes()
offset=4+struct.unpack_from('<i',payload)[0]
group=[]
for i in range(3):
    count,length=struct.unpack_from('<ii',payload,offset)
    xyz=np.frombuffer(payload,'<f4',count*5,offset+8).reshape(-1,5)[:,:3].copy()
    faces=np.frombuffer(payload,'<i4',length,offset+8+count*20).reshape(-1,3)[:,::-1].copy()
    offset+=8+20*count+4*length
    mesh=bpy.data.meshes.new(('Keypad','Hinge','Scroll')[i])
    mesh.from_pydata(xyz.tolist(),[],faces.tolist())
    mesh.update()
    group.append((mesh,BVHTree.FromPolygons(xyz.tolist(),faces.tolist(),all_triangles=True),xyz))
assert offset==len(payload)
along=Vector((0,-.865,-.502)).normalized()
press=Vector((0,-.502,.865)).normalized()
right=Vector((1,0,0))
centre=Vector((0,0,.015))

def surface(x,t,part=0):
    start=centre+right*(x*.001)+along*(t*.001)-press*.09
    p,n,f,r=group[part][1].ray_cast(start,press,.22)
    if p is None:return None
    return p,(n if n.dot(press)<0 else -n),f

# Coordinates on the head-on 524 x 960 inspection plate. Rows are triangular
# towards the edges; keep the sloped bevel fixed, with a short elastic skirt.
digits={}
for row in range(4):
    y=98*row
    for side in [-1,0,1]:
        if side==0:
            centre_px=(284+row,486+y)
            outline=[(210,448),(287,451),(358,450),(355,505),(340,521),
                     (289,526),(232,521),(220,511)]
        elif side==-1:
            centre_px=(125+3*row,460+y)
            outline=[(53,405),(78,408),(145,429),(175,447),(192,476),
                     (199,510),(179,510),(92,483),(68,471),(55,440)]
        else:
            centre_px=(444-row,464+y)
            outline=[(373,511),(383,461),(410,439),(486,417),(512,414),
                     (511,452),(495,482),(472,490),(397,515)]
        index=3*row+2+side
        if index==11:index=0
        elif index==12:index=11
        digits[index]=(centre_px,[(x+row*(3 if side<0 else -1 if side>0 else 1),t+y)
                                  for x,t in outline])
# The moving centre is shared between the two scan chunks. The four outer
# quadrants respond as a rocker by ramping displacement from the inside.
digits.update({
 12:((271,179),[(220,127),(325,127),(326,216),(309,232),(240,232),(222,218)]),
 13:((268,101),[(148,74),(393,74),(329,136),(222,136)]),
 14:((276,265),[(150,291),(399,294),(321,226),(223,226)]),
 15:((184,178),[(150,78),(226,141),(226,218),(158,283)]),
 16:((359,179),[(396,77),(323,140),(323,220),(395,289)]),
 17:((92,154),[(50,110),(62,83),(127,71),(131,226),(50,228)]),
 18:((458,156),[(411,73),(479,88),(499,140),(501,232),(425,232)]),
 19:((114,292),[(50,229),(135,230),(152,296),(176,314),(195,397),(92,355),(62,305)]),
 20:((282,366),[(202,322),(355,323),(351,405),(220,405)]),
 21:((438,300),[(424,231),(500,230),(494,311),(454,363),(376,398),(390,312)]),
})
plane=np.asarray([right,along,press])
record=bytearray(struct.pack('<II',0x31444B50,len(digits)))
touch=[]
for code in range(22):
    (cx,cy),outline=digits[code]
    x,t=cx*.5-131,cy*.5+34
    # Locate the actual first surface, not the centre of the part bounds.
    hits=[surface(x,t,p) for p in (0,2)]
    hits=[hit for hit in hits if hit]
    p,n,_=min(hits,key=lambda item:item[0].dot(press))
    normals=[]
    for dx in (-3,0,3):
        for dy in (-3,0,3):
            candidates=[surface(x+dx,t+dy,p) for p in (0,2)]
            sample=min([i for i in candidates if i],key=lambda hit:hit[0].dot(press))
            normals.append(sample[1])
    n=sum(normals,Vector()).normalized()
    assert n.dot(press)<-.65,(code,n)
    travel=.00184 if code not in (12,13,14,15,16) else .00165
    record+=struct.pack('<7f',*p,*n,travel)
    touch.append((p,n))
    print("key",code,tuple(round(v*1000,2) for v in p),tuple(round(v,3) for v in n))

# The scan has both a deep, concave confirmation well and an overlaid
# rocker. Fit the crown inside the same artwork. Do not stretch the four
# surrounding keys. Both copies of a shared edge receive the same fit.
profiles=bytearray()
def fields(part):
    mesh,bvh,xyz=group[part]
    points=(xyz-np.array(centre))@plane.T*1000
    x=2*(points[:,0]+131)
    y=2*(points[:,1]-34)
    depth=points[:,2]
    tags=np.zeros(len(x),np.uint8)
    weights=np.zeros(len(x))
    for code in range(22):
        ctr,outline=digits[code]
        shape=np.array(outline)
        margin=np.full(len(x),100.)
        for (u,v),(s,t) in zip(shape,np.roll(shape,-1,axis=0)):
            length=math.hypot(s-u,t-v)
            signed=((s-u)*(y-v)-(t-v)*(x-u))/length
            if (s-u)*(ctr[1]-v)-(t-v)*(ctr[0]-u)<0:signed=-signed
            margin=np.minimum(margin,signed)
        # A narrow transition on the original unbroken bezel prevents holes
        # and duplicated cap faces. Labels and the touch pads stay rigid.
        fade=np.clip((margin+2.5)/11,0,1)
        if 13<=code<=16:
            fade*=np.clip((margin+3)/17,0,1)
        fade=fade**2*(3-2*fade)
        mask=(depth<4)&(fade>weights)
        weights[mask]=fade[mask]
        tags[mask]=code+1
    # The decimator sometimes spans an engraved icon with a long edge.
    # Include all vertices of the touched face in the rigid key island.
    for k,(p,n) in enumerate(touch):
        pt,normal,face,dist=bvh.find_nearest(p)
        if dist>1.e-5:continue
        for v in mesh.polygons[face].vertices:
            assert tags[v] in (0,k+1),(part,k,v,tags[v])
            tags[v]=k+1
            weights[v]=1
    indices=np.where(weights>=.5/255)[0].astype('<u2')
    # At each marked hit the full 3D triangle must belong to its key.
    for k,(p,n) in enumerate(touch):
        pt,normal,face,dist=bvh.find_nearest(p)
        if dist>1.e-5:continue
        vs=mesh.polygons[face].vertices[:]
        vals=[round(weights[v],3) if tags[v]==k+1 else 0 for v in vs]
        assert min(vals)>.97,(part,k,vs,vals)
    assert len(x)<65536
    out=np.empty((len(indices),4),np.uint8)
    out[:,0]=indices&255
    out[:,1]=indices>>8
    out[:,2]=tags[indices]
    out[:,3]=np.rint(weights[indices]*255)
    print("panel",part,"weighted",len(indices),"of",len(x))
    p,n=touch[12]
    seat=p+n*(.00138/.204)
    raised=[]
    for v in indices[tags[indices]==13]:
        q=mesh.vertices[int(v)].co
        reach=(seat-q).dot(n)
        if reach<=0:continue
        q+=n*(min(.00152/.204,reach)*round(weights[v]*255)/255)
        raised.append(struct.pack('<H3f',v,*q))
    mesh.update()
    bvh=BVHTree.FromPolygons([v.co for v in mesh.vertices],
             [tuple(f.vertices) for f in mesh.polygons],all_triangles=True)
    pt,normal,face,dist=bvh.find_nearest(seat)
    print("panel",part,"crown",len(raised),"gap mm",dist*204)
    assert dist*204<.015
    profiles.extend(struct.pack('<I',len(raised))+b''.join(raised))
    return struct.pack('<ii',len(x),len(indices))+out.tobytes()
record+=fields(0)+fields(2)
p,n=touch[12]
record+=struct.pack('<3f',*(p+n*(.00138/.204)))+profiles
dest.write_bytes(record)
print("wrote",dest,len(record),"bytes")
