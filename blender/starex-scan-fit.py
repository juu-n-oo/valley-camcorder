"""Smooth, symmetric FBX envelope alignment, following the Sonata fitting workflow.

The 66k-triangle reference is never shipped as the playable exterior. Every
photo-built panel, liner, fitting and pivot uses one bounded analytic field.
"""
import numpy as np
from mathutils.bvhtree import BVHTree


def fit_starex_scan():
    path=ROOT/"blender/starex-scan.blend"
    with bpy.data.libraries.load(str(path),link=False) as (source,target):
        target.objects=[n for n in source.objects if "supplied FBX reference" in n]
    scan=target.objects[0];data=scan.data
    tree=BVHTree.FromPolygons([v.co for v in data.vertices],
                             [p.vertices for p in data.polygons],all_triangles=True)
    samples={}
    for key,group in ASSETS.items():
        if key not in ("starex_body","starex_roof","starex_hood","starex_tailgate",
                       "starex_windshield") and not key.startswith(("starex_door_","starex_glass_")):
            continue
        for obj,slot,_,_ in group["records"]:
            if slot not in ("carPaint","carGlass"):continue
            for v in obj.data.vertices:
                p,n=v.co,v.normal
                if not ((p.z>1.15 and n.z>.15) or (abs(p.x)>.68 and n.x*p.x>.15)
                        or (abs(p.y)>2.05 and abs(n.y)>.3)):continue
                cell=tuple(round(c/.045) for c in p)
                if cell in samples:continue
                hit,normal,_,distance=tree.find_nearest(p)
                if hit is None or distance>.22 or abs(normal.dot(n))<.35:continue
                delta=hit-p
                if delta.length>.13:delta*=.13/delta.length
                samples[cell]=(game_point(p),game_point(delta*.9))
    if len(samples)<700:raise ValueError("Insufficient Starex FBX samples")
    points=np.array([p for p,d in samples.values()])
    targets=np.array([d for p,d in samples.values()])

    def basis(p,odd):
        x=p[:,0]/1.12;y=(p[:,1]-1.0)/1.0;z=p[:,2]/2.45
        longitudinal=np.polynomial.chebyshev.chebvander(z,5)
        return np.column_stack([x**a*y**b*longitudinal[:,c]
            for a in ((1,3) if odd else (0,2)) for b in range(3) for c in range(6)])

    axles=np.array([(.81,.338,z) for z in (-1.465,1.345)])
    coefficients=[]
    for axis in range(3):
        odd=axis==0;a=basis(points,odd);c=basis(axles,odd)
        degrees=[a+b+d for a in ((1,3) if odd else (0,2))
                 for b in range(3) for d in range(6)]
        penalty=np.diag([.0012*(1+d**4) for d in degrees])
        weights=np.ones(len(points))
        for iteration in range(4):
            system=a.T@(weights[:,None]*a)/len(a)+penalty
            rhs=a.T@(weights*targets[:,axis])/len(a)
            kkt=np.block([[system,c.T],[c,np.zeros((len(c),len(c)))]])
            values=np.linalg.lstsq(kkt,np.r_[rhs,np.zeros(len(c))],rcond=1e-12)[0][:a.shape[1]]
            weights=np.minimum(1,.020/np.maximum(abs(a@values-targets[:,axis]),1e-9))
        coefficients.append(values)
    amplitude=1.0
    def delta(p):
        return amplitude*np.column_stack([basis(p,i==0)@coefficients[i] for i in range(3)])
    def jacobians(p):
        result=np.broadcast_to(np.eye(3),(len(p),3,3)).copy()
        for axis in range(3):
            step=np.zeros(3);step[axis]=.0001
            result[:,:,axis]+=(delta(p+step)-delta(p-step))/.0002
        return result
    grid=np.array([(x,y,z) for x in np.linspace(0,1.22,8)
                   for y in np.linspace(.20,2.04,13) for z in np.linspace(-2.45,2.45,25)])
    for iteration in range(24):
        singular=np.linalg.svd(jacobians(grid),compute_uv=False)
        maximum=float(np.linalg.norm(delta(grid),axis=1).max())
        if singular.min()>.82 and singular.max()<1.18 and maximum<.110:break
        amplitude*=.82
    else:raise ValueError("Starex fitting folded a nested panel")
    if np.abs(delta(axles)).max()>1e-7:raise ValueError("Wheel datum moved")
    def fitted(p):
        v=np.array([p],dtype=float)
        return tuple((v+delta(v))[0])

    changed=0
    loose={"starex_tire","starex_hub","starex_lock"}
    fit={"normalization":[1.12,1.,1.,2.45],"zDegree":5,"yDegree":2,
         "coefficients":[(amplitude*c).tolist() for c in coefficients]}
    before=[];after=[]
    for p in points:
        original=Vector(blender_point(p));mapped=Vector(blender_point(fitted(p)))
        before.append(tree.find_nearest(original)[3]);after.append(tree.find_nearest(mapped)[3])
    inspection=json.loads((ROOT/"blender/starex-inspection.json").read_text())
    provenance={"kind":"FBX-guided photograph-built Blender mesh",
        "references":"43906_1_img.jpg through 43906_41_img.jpg",
        "model":"first-generation facelift Starex SVX",
        "fbx":inspection["fbx"],"sourceSHA256":inspection["sourceSHA256"],
        "method":"symmetric analytic envelope alignment",
        "referenceTriangles":len(data.polygons),"sampleCount":len(samples),
        "minimumLocalScale":float(singular.min()),"maximumLocalScale":float(singular.max()),
        "maximumDisplacement":maximum,
        "medianDistanceBefore":float(np.median(before)),"medianDistanceAfter":float(np.median(after))}
    for key,group in ASSETS.items():
        if key in loose:continue
        old=group["vehicle"]["at"];new=fitted(old) if any(old) else old
        for obj,slot,color,uv in group["records"]:
            mesh=obj.data
            vertices=np.empty(len(mesh.vertices)*3);mesh.vertices.foreach_get("co",vertices)
            vertices=vertices.reshape(-1,3)
            game=vertices[:,[0,2,1]].copy();game[:,2]*=-1
            custom=None
            if mesh.has_custom_normals:
                normal=np.array([tuple(n.vector) for n in mesh.corner_normals])[:,[0,2,1]]
                normal[:,2]*=-1
                normal=normal@np.linalg.inv(jacobians(game.mean(axis=0,keepdims=True))[0])
                normal/=np.maximum(np.linalg.norm(normal,axis=1,keepdims=True),1e-12)
                custom=normal[:,[0,2,1]].copy();custom[:,1]*=-1
            game+=delta(game)
            vertices=game[:,[0,2,1]].copy();vertices[:,1]*=-1
            mesh.vertices.foreach_set("co",vertices.ravel());mesh.update()
            if custom is not None:mesh.normals_split_custom_set(custom.tolist())
            obj["surface_reference"]="Supplied Starex FBX; bounded analytic envelope alignment"
            changed+=len(mesh.vertices)
        for label,p in list(group.get("anchors",{}).items()):
            group["anchors"][label]=new if label=="hinge" else _add(fitted(_add(p,old)),_scale(new,-1))
        group["vehicle"]["at"]=new;group["source"]=provenance.copy()
    ASSETS["starex_body"]["fitting"]=fit
    # Registration plates are rigid planes seated on the new convex stampings.
    ASSETS["starex_body"]["anchors"]["plate_front"]=fitted(van_front(0,.455,.014))
    ASSETS["starex_tailgate"]["anchors"]["plate"]=_add(fitted(van_rear(0,.694,.020)),
        _scale(ASSETS["starex_tailgate"]["vehicle"]["at"],-1))
    reference=bpy.data.collections.new("Supplied Starex FBX reference")
    bpy.context.scene.collection.children.link(reference);reference.objects.link(scan)
    reference.hide_render=True;reference.hide_viewport=True
    report={**provenance,"fitting":fit,"verticesAligned":changed}
    (ROOT/"tmp/starex-review/scan-fit.json").write_text(json.dumps(report,indent=2)+"\n")
    print("STAREX_SCAN_FIT",json.dumps(provenance),flush=True)
