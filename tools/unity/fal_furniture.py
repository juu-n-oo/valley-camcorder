"""Visual furniture for slot 18 in the field-arm art export.
Profile follows the supplied FAL clip. No source photography is embedded.
The existing palm, control and shoulder placements stay in game coordinates.
"""
from gbb_art import bpy, groups, pin, cord, finish, outline, box, math
import bmesh
from math import sin,cos,pi

def close_section(part,verts,faces,smooth=True):
    me=bpy.data.meshes.new(part)
    me.from_pydata([(-x,-z,y) for x,y,z in verts],[],faces)
    bm=bmesh.new();bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(me);bm.free()
    o=bpy.data.objects.new(part,me)
    bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=o;o.select_set(True)
    if smooth:
        for p in me.polygons:p.use_smooth=len(p.vertices)==4
    finish(part)
    return o

def shaped(part,profile,power=.72,sides=48):
    vertices=[];faces=[]
    def q(x):return math.copysign(abs(x)**power,x)
    for j,(z,bottom,top,width) in enumerate(profile):
        for i in range(sides):
            u=i*2*pi/sides
            vertices.append((width*.001*q(cos(u)),.0005*(bottom+top+(top-bottom)*q(sin(u))),z*.001))
            a=j*sides+i;b=j*sides+(i+1)%sides
            if j:faces.append((a-sides,b-sides,b,a))
    faces.append(tuple(range(sides)))
    faces.append(tuple(range(len(vertices)-sides,len(vertices))))
    return close_section(part,vertices,faces)

def forearm():
    # Tangent sections include the contact patch under the support glove.
    block=shaped('Pump',[
        (146,34,77,19),(148,30,80,24),(153,27,81,26),
        (200,28.7,80.4,26),(244,30.2,79.8,26),
        (293,32,79.4,25.6),(340,33.5,78.8,25.1),
        (409,36,78,24.4),(451,37.5,77,23.2),(460,39,76,22),
        (466,42,74,20.7),(470,46,70,19.7),(473,53,65,17.9),
        (473.8,54,64,17.5)],.56)

    # Cut real openings. A recessed dark liner lies beyond the rounded lips.
    for z in (.342,.381,.420):
        bpy.ops.mesh.primitive_cube_add(size=1,location=(0,-z,.063))
        c=bpy.context.object;c.dimensions=(.088,.030,.0113)
        bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
        bevel=c.modifiers.new('Pill','BEVEL')
        bevel.width=.00555;bevel.segments=6
        bpy.ops.object.modifier_apply(modifier=bevel.name)
        bpy.context.view_layer.objects.active=block
        cut=block.modifiers.new('Cut','BOOLEAN')
        cut.operation='DIFFERENCE';cut.object=c;cut.solver='EXACT'
        bpy.ops.object.modifier_apply(modifier=cut.name)
        bpy.data.objects.remove(c,do_unlink=True)
        for s in [-1,1]:
            box('Bore',s*.017,.063,z,.0018,.018,.037,.0006)
            pin('Inset',s*.018,.063,z,.002,.027)
    bpy.context.view_layer.objects.active=block
    b=block.modifiers.new('Rolled lip','BEVEL');b.width=.00057;b.segments=3
    b.limit_method='ANGLE';b.angle_limit=.68
    n=block.modifiers.new('Fairing normals','WEIGHTED_NORMAL')
    n.keep_sharp=True
    for z,depth,w in [(.150,.010,26.8),(.465,.009,21.4)]:
        a=z*1000-depth*500;d=1000*depth
        low=26 if z<.2 else 39;top=82 if z<.2 else 77
        shaped('Frame',[(a,low+1,top-1,w-1),(a+1,low,top,w),
            (a+d-1,low,top,w),(a+d,low+1,top-1,w-1)],.56)
    pin('Frame',0,.085,.320,.006,.358)
    for z in (.183,.455):
        for s in (-1,1):
            w=.026 if z<.23 else .0226
            pin('Bore',s*(w-.00065),.053,z,.0048,.003,True)
            pin('Chamber',s*(w+.0008),.053,z,.00345,.0016,True)
            box('Bore',s*(w+.0016),.053,z,.00045,.00085,.0052,.00012)
    # The loop below the front cap is visible throughout the supplied clip.
    pin('Frame',0,.068,.494,.015,.014)
    pin('Frame',0,.041,.494,.004,.032,True)
    box('Frame',0,.049,.494,.014,.026,.012,.002)
    cord('Inset',[(-.015,.041,.494),(-.019,.039,.494),(-.020,.026,.494),
        (-.017,.024,.494),(.017,.024,.494),(.020,.026,.494),
        (.019,.039,.494),(.015,.041,.494)],.0017)
    # Outer collar, two fine bands and ribs.
    for j in range(8):
        pin('Ribs',0,.085,.447+j*.0031,.0089,.0017)
    for z in (.444,.473):pin('Chamber',0,.085,z,.009,.0024)

def shoulder():
    shaped('Stock',[(-288,-40,62,20),(-284,-42,64,23.5),(-272,-43,66.2,24),
         (-259,-40,67,24),(-218,-26.5,65.9,23.2),(-162,-7.2,62.3,22.1),
         (-129,4.3,58.6,20),(-108,10.5,54.5,19.2),(-99,13.4,47,17.6),
         (-81,17,46.4,16.9),(-71,19.9,50,17.8),(-50,23.1,59,20),
         (-42,25.3,58.5,20.8),(-34,29,55.5,19)],.77)
    # Do not move the authored butt plane, used by the existing shoulder IK.
    shaped('Stock',[(-296,-37,61,18),(-295,-39,64,21),(-293,-41,65,22),
          (-288,-41,65,23),(-285,-40,64,23)],.73)
    for j in range(10):
        box('Stock',0,-.028+.009*j,-.296,.031,.0023,.0016,.00062)
    shaped('Inset',[(-62,21,57,21.5),(-60,20,58,22),(-48,22,61,22),(-47,22,60,21)],.58)
    for s in (-1,1):
        pin('Chamber',s*.022,.034,-.055,.005,.003,True)
        box('Bore',s*.0233,.034,-.055,.0006,.001,.008,.0002)

def fittings():
    outline('Grip',[(-34,35),(-19,32),(10,26),(14,19),(6,12),(3,2),
          (1,-9),(-3,-32),(-5,-67),(-2,-74),(-5,-77),(-20,-79),
          (-37,-80),(-44,-77),(-46,-71),(-37,-47),(-30,-21),
          (-24,-2),(-24,9),(-28,17)],.036,edge=.006)
    for s in (-1,1):
        pin('Inset',s*.018,.007,-.012,.005,.0011,True)
        pin('Frame',s*.01845,.007,-.012,.00355,.0018,True)
        box('Bore',s*.01936,.007,-.012,.00045,.001,.0048,.0001)
    # Gently flattened trigger guard and curved finger pad.
    outline('Frame',[(8,24),(18,-3),(21,-6),(32,-7),(49,-7),(54,-5),
          (59,4),(61,10),(64,23),(61,23),(58,10),(55,4),(52,-2),(49,-4),
          (31,-4),(24,-3),(21,-1),(11,24)],.012,edge=.0008)
    outline('Trigger',[(22,29),(21,19),(21,13),(22,9),(25,5),(30,3),(33,4),
          (30,6),(27,8),(26,12),(27,19),(31,27),(30,29)],.007,edge=.001)
    # A shallow side pocket and separate travelling surface.
    outline('Bore',[(17,51),(15,53),(15,68),(18,73),(81,73),(91,68),
         (92,55),(87,50),(20,50)],.002,.0227,.0007)
    outline('Slide',[(18,52),(16,56),(16,69),(19,72),(78,72),(86,67),
         (86,55),(82,51),(20,51)],.0022,.0238,.0008)
    for z in (.071,.074,.077):
        box('Slide',.025,.061,z,.0009,.014,.001,.00031)
    box('Slide',.0252,.060,.024,.0011,.007,.011,.00039)
    # Charging handle (the grip centre matches handleAnchor on the game rig).
    box('Frame',-.0224,.074,.051,.004,.014,.166,.0013)
    box('Bore',-.0247,.074,.048,.0009,.008,.159,.0004)
    box('Handle',-.026,.074,.064,.0048,.011,.080,.0015)
    pin('Handle',-.031,.074,.09,.0075,.012,True)
    pin('Handle',-.042,.074,.09,.009,.015,True)
    pin('Handle',-.0495,.074,.09,.012,.012,True)
    pin('Handle',-.0554,.074,.09,.008,.003,True)
    for i in range(3):pin('Handle',-.046-.003*i,.074,.09,.01245,.0014,True)
    # Soft top cover silhouette. Keep the flat engraving lands uninterrupted.
    shaped('Frame',[(-54,57,74,14),(-49,59,81,17.8),(-41,60,86,19),
         (96,60,86.5,19.1),(104,59,86,19),(111,58,82,18),
         (116,58,80,17)],.88)
    for s in (-1,1):
        pin('Chamber',s*.0225,.040,.139,.005,.0024,True)
        pin('Frame',s*.0236,.040,.139,.0032,.0018,True)
        box('Bore',s*.0246,.04,.139,.00037,.00083,.005,.00015)
        # Lower the centre pin clear of the second line of the legend.
        for z,y in ((-.037,.036),(.018,.036),(.112,.031)):
            pin('Chamber',s*.0219,y,z,.0039,.003,True)
            pin('Bore',s*.0235,y,z,.0018,.00075,True)
        pin('Frame',s*.024,.044,-.012,.008,.006,True)
        pin('Inset',s*.0269,.044,-.012,.0054,.0016,True)
        for i in range(3):
            pin('SideRed' if i==0 else 'Dots',s*.022,.05+i*.006,-.029,.0011,.001,True)
    outline('Selector',[(-14,47),(-25,50),(-32,50),(-36,49),(-36,43),
           (-30,42),(-21,43),(-14,42),(-10,43),(-10,47)],.005,-.027,.0012)
    for j in range(5):
        box('Selector',-.030,.046,-.034+.0019*j,.0014,.005,.001,.00037)
    # Lower stamped magazine contours replace long raised rails.
    for s in (-1,1):
        for j in range(2):
            z=.096+.024*j
            line=[(s*.014,.013-i*.009,z+.011*((2+i)/10)**2) for i in range(9)]
            cord('Ports',line,.00064)
        for i in range(2):
            box('Mag',s*.014,-.067+i*.002,.116,.0014,.001,.055,.00052)
    for z in (.147,.156):
        pin('Bore',0,.074,z,.019,.002)

def sights():
    # A stepped, bevelled peep with a lower bridge under its clear aperture.
    steps=[(-.036,.0083),(-.0356,.0089),(-.0349,.009),
        (-.031,.009),(-.030,.0085),(-.030,.0069),(-.031,.00655),
        (-.035,.00655),(-.036,.0070)]
    n=56
    verts=[(r*cos(2*pi*i/n),.125+r*sin(2*pi*i/n),z) for z,r in steps for i in range(n)]
    f=[]
    for j in range(len(steps)):
        a=j*n;b=((j+1)%len(steps))*n
        for i in range(n):f.append((a+i,b+i,b+(i+1)%n,a+(i+1)%n))
    close_section('Frame',verts,f)
    shaped('Frame',[(-59,64,84,10),(-57,64,87,13),(-22,67,91,14),
           (-11,77,92,13),(-7,79,92,11)],.55)
    outline('Frame',[(-43,83),(-41,95),(-37,103),(-36,117),
           (-32,119),(-30,118),(-28,106),(-19,94),(-18,85)],.012,edge=.001)
    for s in (-1,1):
        outline('Frame',[(-53,81),(-48,92),(-42,100),(-36,104),
               (-29,104),(-21,96),(-17,89),(-17,83)],.005,s*.011,.0015)
        pin('Chamber',s*.014,.091,-.032,.0055,.006,True)
        pin('Inset',s*.017,.091,-.032,.004,.0014,True)
        box('Bore',s*.0177,.091,-.032,.00042,.001,.006,.0001)
        outline('Frame',[(467,88),(468,119),(471,124),(478,127),
               (484,127),(491,118),(493,83)],.0034,s*.0107,.001)
    box('Frame',0,.090,.48,.022,.025,.026,.003)
    pin('Bore',0,.09,.491,.007,.010)
    pin('Chamber',0,.09,.497,.0055,.006)
    box('Frame',0,.112,.48,.0027,.026,.005,.00049)
    box('Inset',0,.104,.48,.010,.006,.008,.001)

def unwrap(part,obj):
    if part not in ('Stock','Pump'):return
    # Object projection shared by both sides of each shaped piece. The pads use
    # a reserved graphite island. No extra rear renderer is needed in first person.
    me=obj.data
    uvs=me.uv_layers.active or me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        pad=part=='Stock' and max(me.vertices[i].co.y for i in p.vertices)>.2845
        for li in p.loop_indices:
            x,d,y=me.vertices[me.loops[li].vertex_index].co
            if pad:
                uv=(.029+1.0*x,.026+.28*(y+.042))
            elif part=='Stock':
                uv=(.12+2.52*(.30-d),.49+3.83*(y-.012+.17*x+.26*(d-.18)))
            else:
                uv=(.085+2.63*(-d-.14),.53+8.90*(y-.058+.31*x+.03*(d+.20)))
            uvs.data[li].uv=uv

def walnut(dest):
    """Generate the long grain and pore flecks in Blender. The two-dimensional
    warp is continuous across UV islands and follows the rail at grazing angles."""
    import numpy as np
    import zlib,struct
    rng=np.random.default_rng(1831)
    h,w=512,1024
    V,U=np.mgrid[0:h,0:w]/np.array([h,w])[:,None,None]
    def noise(nx,ny,u=U,v=V):
        q=rng.normal(size=(ny,nx))
        x=u*nx;y=v*ny
        ix=np.floor(x).astype(int);iy=np.floor(y).astype(int)
        fx=x-ix;fy=y-iy
        fx*=fx*(3-2*fx);fy*=fy*(3-2*fy)
        def pair(j):
            return q[j%ny,ix%nx]*(1-fx)+q[j%ny,(ix+1)%nx]*fx
        return pair(iy)*(1-fy)+pair(iy+1)*fy
    f=V+.028*noise(3,5)+.012*noise(7,10)+.0027*noise(14,21)+.0011*noise(32,48)
    p=f+.0016*noise(50,160,U,f)
    ray=2*pi*(p*17+.28*noise(2,9,U,p))
    late=np.maximum(0,np.cos(ray))**5
    pores=np.maximum(0,noise(128,382,U,p)-1.07)
    figure=.112*noise(4,7,U,f)+.069*noise(4,51,U,f)-.113*late
    fine=.067*noise(11,183,U,p)+.045*noise(34,511,U,p)+.022*noise(602,411)-.169*pores
    warmth=noise(5,12,U,p)*.046
    col=np.dstack([(106*(1+figure+fine+warmth)),59*(1+figure*1.08+fine),
                     32*(1+figure*1.23+fine-warmth)])
    col[(U<.067)&(V<.11)]=np.array([28,26,27])
    a=np.clip(col[::-1]+.5,0,255).astype('uint8')
    def block(name,data):
        return struct.pack('>I',len(data))+name+data+struct.pack('>I',zlib.crc32(name+data))
    raw=b''.join(bytes(1)+row.tobytes() for row in a)
    (dest/'FAL_grain.png').write_bytes(b'\x89PNG\r\n\x1a\n'+
        block(b'IHDR',struct.pack('>2I5B',w,h,8,2,0,0,0))+
        block(b'IDAT',zlib.compress(raw,8))+block(b'IEND',b''))
