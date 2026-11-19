"""Low frequency, symmetric alignment to the supplied Sonata reference cage.

The editable photograph-traced stampings retain their own smooth curvature.
A single analytic field aligns their overall envelope; no nearest-point lattice
is applied to the finished panels. Nested structural layers use this same map.
"""
import numpy as np
from mathutils.bvhtree import BVHTree


def _fit_to_sonata_scan():
    # Accessory datums are authored beside their actual socket and tray surfaces.
    ASSETS["sedan_console_lid"]["anchors"]={"pull":(0,.059,.243)}
    ASSETS["sedan_ashtray_drawer"]["anchors"]={"pull":(0,.014,-.035),"ashtray":(0,-.014,.058)}
    path=ROOT/"blender"/"sonata-scan.blend"
    with bpy.data.libraries.load(str(path),link=False) as (source,target):
        target.objects=[name for name in source.objects if "supplied FBX reference" in name]
    scan=target.objects[0]
    data=scan.data
    surface=BVHTree.FromPolygons([v.co for v in data.vertices],
                                [p.vertices for p in data.polygons],all_triangles=True)
    samples={}
    exterior=("sedan_body_shell","sedan_hood","sedan_trunk_lid","sedan_roof")
    for key,group in ASSETS.items():
        if key not in exterior and not key.startswith(("sedan_door_","sedan_side_glass_")) and key not in ("sedan_windshield","sedan_back_glass"):
            continue
        for obj,slot,_,_ in group["records"]:
            if slot not in ("carPaint","carGlass"):
                continue
            for v in obj.data.vertices:
                p,n=v.co,v.normal
                if not ((p.z>.77 and n.z>.18) or (abs(p.x)>.72 and n.x*p.x>.20)
                        or (abs(p.y)>1.85 and n.y*p.y>.20)):
                    continue
                cell=tuple(round(c/.035) for c in p)
                if cell in samples:
                    continue
                hit,normal,_,distance=surface.find_nearest(p)
                if hit is None or distance>.19 or abs(normal.dot(n))<.30:
                    continue
                delta=hit-p
                if delta.length>.105:
                    delta*=.105/delta.length
                samples[cell]=(game_point(p),game_point(delta*.85))
    if len(samples)<700:
        raise ValueError("Insufficient reference envelope samples")
    points=np.array([p for p,d in samples.values()],dtype=float)
    targets=np.array([d for p,d in samples.values()],dtype=float)

    def basis(points,odd):
        x=points[:,0]/1.07
        y=(points[:,1]-.75)/.75
        z=points[:,2]/2.40
        longitudinal=np.polynomial.chebyshev.chebvander(z,4)
        powers=(1,3) if odd else (0,2)
        return np.column_stack([x**a*y**b*longitudinal[:,c]
                                for a in powers for b in range(2) for c in range(5)])

    # Axles are physical datums. Wheel meshes remain circular and their centers
    # do not shift relative to the game's suspension and collision points.
    anchors=np.array([(.783,.321,z) for z in SEDAN_WHEELS],dtype=float)
    coefficients=[]
    for axis in range(3):
        odd=axis==0
        a=basis(points,odd)
        c=basis(anchors,odd)
        degrees=[a+b+d for a in ((1,3) if odd else (0,2))
                 for b in range(2) for d in range(5)]
        regularization=np.diag([.003*(1+d**4) for d in degrees])
        weights=np.ones(len(points))
        for iteration in range(4):
            system=(a.T@(weights[:,None]*a))/len(a)+regularization
            rhs=a.T@(weights*targets[:,axis])/len(a)
            kkt=np.block([[system,c.T],[c,np.zeros((len(c),len(c)))]])
            values=np.linalg.lstsq(kkt,np.r_[rhs,np.zeros(len(c))],rcond=1e-12)[0][:a.shape[1]]
            error=np.abs(a@values-targets[:,axis])
            weights=np.minimum(1,.018/np.maximum(error,1e-8))
        coefficients.append(values)
    amplitude=1.0

    def displacement(points):
        return amplitude*np.column_stack([basis(points,i==0)@coefficients[i] for i in range(3)])

    def jacobians(points):
        result=np.broadcast_to(np.eye(3),(len(points),3,3)).copy()
        for axis in range(3):
            step=np.zeros(3);step[axis]=.0001
            result[:,:,axis]+=(displacement(points+step)-displacement(points-step))/.0002
        return result

    grid=np.array([(x,y,z) for x in np.linspace(0,1.16,8)
                   for y in np.linspace(.23,1.48,9) for z in np.linspace(-2.5,2.4,21)])
    for iteration in range(20):
        singular=np.linalg.svd(jacobians(grid),compute_uv=False)
        max_delta=float(np.linalg.norm(displacement(grid),axis=1).max())
        if singular.min()>.82 and singular.max()<1.18 and max_delta<.110:
            break
        amplitude*=.82
    else:
        raise ValueError("Reference alignment does not preserve nested panel clearance")
    if np.max(np.abs(displacement(anchors)))>1e-7:
        raise ValueError("Reference alignment moved an axle datum")

    def fitted(point):
        p=np.array([point],dtype=float)
        return tuple((p+displacement(p))[0])

    changed=0
    loose={"sedan_tire","sedan_hub","sedan_door_lock","sedan_lighter","sedan_ashtray"}
    for key,group in ASSETS.items():
        if "sedan" not in group or key in loose:
            continue
        old=group["sedan"]["at"]
        new=fitted(old) if any(old) else old
        for obj,slot,color,uv in group["records"]:
            mesh_data=obj.data
            vertices=np.empty(len(mesh_data.vertices)*3,dtype=np.float64)
            mesh_data.vertices.foreach_get("co",vertices)
            vertices=vertices.reshape(-1,3)
            game=vertices[:,[0,2,1]].copy();game[:,2]*=-1
            custom=None
            if mesh_data.has_custom_normals:
                normals=np.empty(len(mesh_data.loops)*3,dtype=float)
                mesh_data.corner_normals.foreach_get("vector",normals)
                normals=normals.reshape(-1,3)[:,[0,2,1]].copy();normals[:,2]*=-1
                normal_matrix=np.linalg.inv(jacobians(game.mean(axis=0,keepdims=True))[0])
                normals=normals@normal_matrix
                normals/=np.maximum(np.linalg.norm(normals,axis=1,keepdims=True),1e-12)
                custom=normals[:,[0,2,1]].copy();custom[:,1]*=-1
            game+=displacement(game)
            vertices=game[:,[0,2,1]].copy();vertices[:,1]*=-1
            mesh_data.vertices.foreach_set("co",vertices.ravel())
            mesh_data.update()
            if custom is not None:
                mesh_data.normals_split_custom_set(custom.tolist())
            obj["surface_reference"]="Supplied EF Sonata 2001 FBX; analytic envelope alignment"
            changed+=len(mesh_data.vertices)
        for label,p in list(group.get("anchors",{}).items()):
            group["anchors"][label]=new if label=="hinge" else _add(fitted(_add(p,old)),_scale(new,-1))
        group["sedan"]["at"]=new
        group["source"]={"fbx":"1430e179-cb3c-4812-a49c-823c99d9116d",
                         "method":"symmetric analytic envelope alignment",
                         "referenceTriangles":len(data.polygons),
                         "minimumLocalScale":float(singular.min()),
                         "maximumLocalScale":float(singular.max())}
    ASSETS["sedan_body_shell"].setdefault("anchors",{}).update({
        "plate_front":fitted((0,.477,2.233)),
        "plate_rear":fitted((0,.438,-2.385)),
        "front_wing_upper":fitted((.89,.746,1.909)),
        "front_wing_opening":fitted((.89,.695,1.909)),
    })
    reference=bpy.data.collections.new("Supplied FBX reference")
    bpy.context.scene.collection.children.link(reference)
    reference.objects.link(scan);reference.hide_render=True;reference.hide_viewport=True
    print(f"Analytic FBX alignment: {len(samples)} samples, {changed} vertices, "
          f"scale {singular.min():.4f}..{singular.max():.4f}, displacement {max_delta:.4f} m",flush=True)


def _normalize_sonata_dimensions():
    """Keep the photographed trim, scan alignment and all moving datums in one frame."""
    body_keys=("sedan_body_shell","sedan_hood","sedan_trunk_lid","sedan_roof")
    points=np.array([game_point(v.co) for key in body_keys
                     for obj,slot,_,_ in ASSETS[key]["records"] if slot=="carPaint"
                     for v in obj.data.vertices])
    low,high=points.min(axis=0),points.max(axis=0)
    width=1.820/(high[0]-low[0])
    height=(1.420+.002-.321)/(high[1]-.321)
    # One odd cubic keeps both axle stations exact while restoring the two
    # overhangs; its positive derivative preserves every nested panel layer.
    z0,z1=low[2],high[2];axle=1.405
    a,b=np.linalg.solve([[axle,axle**3],[z1-z0,z1**3-z0**3]],
                        [1.350-axle,4.710-(z1-z0)])
    def mapped(p):
        p=np.array(p,dtype=float,copy=True)
        p[...,0]*=width
        p[...,1]=.321+(p[...,1]-.321)*height
        z=p[...,2].copy();p[...,2]=z+a*z+b*z**3
        return p
    def datum(p):
        return tuple(mapped(np.array(p)))
    loose={"sedan_tire","sedan_hub","sedan_door_lock","sedan_lighter","sedan_ashtray"}
    for key,group in ASSETS.items():
        if "sedan" not in group or key in loose:
            continue
        old=group["sedan"]["at"];new=datum(old)
        for obj,_,_,_ in group["records"]:
            data=obj.data
            vertices=np.empty(len(data.vertices)*3,dtype=float)
            data.vertices.foreach_get("co",vertices)
            raw=vertices.reshape(-1,3)[:,[0,2,1]].copy();raw[:,2]*=-1
            custom=None
            if data.has_custom_normals:
                normals=np.array([tuple(n.vector) for n in data.corner_normals])[:,[0,2,1]]
                normals[:,2]*=-1
                normals/=np.array([width,height,1+a+3*b*raw[:,2].mean()**2])
                normals/=np.maximum(np.linalg.norm(normals,axis=1,keepdims=True),1e-12)
                custom=normals[:,[0,2,1]].copy();custom[:,1]*=-1
            raw=mapped(raw)
            vertices=raw[:,[0,2,1]].copy();vertices[:,1]*=-1
            data.vertices.foreach_set("co",vertices.ravel());data.update()
            if custom is not None:data.normals_split_custom_set(custom.tolist())
        for label,p in list(group.get("anchors",{}).items()):
            group["anchors"][label]=new if label=="hinge" else _add(datum(_add(p,old)),_scale(new,-1))
        group["sedan"]["at"]=new
    body=ASSETS["sedan_body_shell"]
    body["anchors"].update(wheel_front_left=datum((.783,.321,1.405)),
                           wheel_rear_left=datum((.783,.321,-1.405)))
    body["dimensions"]={"length":4.710,"width":1.820,"height":1.420,"wheelbase":2.700,
                        "source":"https://www.hyundai.com/kr/ko/brand/brandstory/model/sonata-history/1998-sonata-ef"}
    # The hidden normalized scan follows the same physical frame. The supplied
    # FBX and photographs on disk are never changed.
    reference=bpy.data.collections.get("Supplied FBX reference")
    for obj in reference.objects if reference else []:
        if obj.type=="MESH":
            for vertex in obj.data.vertices:vertex.co=blender_point(datum(game_point(vertex.co)))
            obj.data.update()
    assert min(1+a+3*b*z*z for z in np.linspace(z0,z1,100))>.85
    print("SONATA_MANUFACTURER_DATUMS "+str(body["dimensions"]),flush=True)
