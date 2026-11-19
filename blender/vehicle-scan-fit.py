"""Fit editable, separately interactive Sonata panels to the supplied FBX scan.

The normalized scan is a reference cage, never a photographed opaque car in game.
A shared smooth displacement field keeps neighboring panels, their seals and
their inner returns together, while retaining holes, pivots and optical layers.
"""
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from functools import lru_cache
from math import floor, exp


def _fit_to_sonata_scan():
    path=ROOT/"blender"/"sonata-scan.blend"
    with bpy.data.libraries.load(str(path),link=False) as (source,target):
        target.objects=[name for name in source.objects if "supplied FBX reference" in name]
    scan=target.objects[0]
    data=scan.data
    target_tree=BVHTree.FromPolygons([v.co for v in data.vertices],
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
                p=v.co
                # Reject inward folded returns and hidden panel undersides.
                n=v.normal
                if not ((p.z>.77 and n.z>.18) or (abs(p.x)>.72 and n.x*p.x>.20)
                        or (abs(p.y)>1.85 and n.y*p.y>.20)):
                    continue
                cell=tuple(round(c/.032) for c in p)
                if cell in samples:
                    continue
                hit,normal,_,distance=target_tree.find_nearest(p)
                if hit is None or distance>.245:
                    continue
                delta=hit-p
                # Scan noise and photographed recesses cannot collapse a panel.
                if delta.length>.145:
                    delta*=.145/delta.length
                samples[cell]=(p.copy(),delta*.88)
    values=list(samples.values())
    if len(values)<700:
        raise ValueError("Insufficient FBX fitting samples")
    tree=KDTree(len(values))
    for i,(p,delta) in enumerate(values):
        tree.insert(p,i)
    tree.balance()

    @lru_cache(maxsize=None)
    def displacement(cell):
        p=Vector(cell)*.14
        weighted=Vector();total=0
        for at,index,distance in tree.find_n(p,48):
            # Regularization removes scan chatter across shared panel boundaries.
            weight=exp(-distance*distance/.042)
            weighted+=values[index][1]*weight
            total+=weight
        result=weighted/total
        nearest=tree.find(p)[2]
        # Interior parts keep their structural offset below the fitted surface.
        result*=1-smooth(.25,.65,nearest)
        return result

    def fitted(point):
        p=Vector(blender_point(point))
        base=tuple(floor(c/.14) for c in p)
        fraction=[p[i]/.14-base[i] for i in range(3)]
        delta=Vector()
        for x in (0,1):
            for y in (0,1):
                for z in (0,1):
                    bits=(x,y,z)
                    weight=1
                    for i in range(3):
                        t=fraction[i]*fraction[i]*(3-2*fraction[i])
                        weight*=t if bits[i] else 1-t
                    delta+=displacement(tuple(base[i]+bits[i] for i in range(3)))*weight
        return tuple(game_point(p+delta))

    changed=0
    fixed=("sedan_upholstery","sedan_dashboard","sedan_engine_and_boot","sedan_footwells",
           "sedan_glove_box","sedan_console_lid","sedan_ashtray_drawer","sedan_rearview_housing","sedan_rearview_glass")
    for key,group in ASSETS.items():
        if "sedan" not in group or key in fixed or key in ("sedan_tire","sedan_hub","sedan_door_lock","sedan_lighter","sedan_ashtray"):
            continue
        old=group["sedan"]["at"]
        new=fitted(old) if any(old) else old
        for obj,slot,color,uv in group["records"]:
            for v in obj.data.vertices:
                v.co=blender_point(fitted(game_point(v.co)))
            obj.data.update()
            obj["surface_reference"]="Supplied EF Sonata 2001 FBX"
            changed+=len(obj.data.vertices)
        anchors=group.get("anchors",{})
        for label,p in list(anchors.items()):
            if label=="hinge":
                anchors[label]=new
            else:
                anchors[label]=_add(fitted(_add(p,old)),_scale(new,-1))
        group["sedan"]["at"]=new
        group["source"]={"fbx":"1430e179-cb3c-4812-a49c-823c99d9116d",
                         "method":"regularized panel retopology",
                         "referenceTriangles":len(data.polygons)}
    body=ASSETS["sedan_body_shell"]
    body.setdefault("anchors",{}).update({
        "plate_front":fitted((0,.477,2.233)),
        "plate_rear":fitted((0,.438,-2.385)),
        "front_wing_upper":fitted((.89,.746,1.909)),
        "front_wing_opening":fitted((.89,.695,1.909)),
    })
    # Keep the reference in its own hidden collection in the editable source.
    reference=bpy.data.collections.new("Supplied FBX reference")
    bpy.context.scene.collection.children.link(reference)
    reference.objects.link(scan)
    reference.hide_render=True
    reference.hide_viewport=True
    _seat_rear_liners_inside_body()
    print(f"FBX surface fit: {len(values)} cage samples, {changed} editable vertices",flush=True)

def _seat_rear_liners_inside_body():
    """Place the padded C-pillar liners behind the fitted steel, not outside it."""
    panels=[obj for obj,slot,_,_ in ASSETS["sedan_roof"]["records"]
            if slot=="carPaint" and "Quarter panel between" in obj.name]
    vertices=[];triangles=[]
    for obj in panels:
        offset=len(vertices);vertices.extend(v.co.copy() for v in obj.data.vertices)
        obj.data.calc_loop_triangles()
        triangles.extend(tuple(offset+i for i in tri.vertices) for tri in obj.data.loop_triangles)
    shell=BVHTree.FromPolygons(vertices,triangles,all_triangles=True)
    for obj,slot,_,_ in ASSETS["sedan_upholstery"]["records"]:
        if "Molded rear quarter pillar liner" in obj.name:
            for v in obj.data.vertices:
                hit,normal,_,_=shell.find_nearest(v.co)
                if normal.x*hit.x<0:normal=-normal
                v.co=hit-normal*.027
            obj.data.update()
        elif "Rear shoulder belt guide on pillar" in obj.name:
            center=sum((v.co for v in obj.data.vertices),Vector())/len(obj.data.vertices)
            hit,normal,_,_=shell.find_nearest(center)
            if normal.x*hit.x<0:normal=-normal
            delta=hit-normal*.056-center
            for v in obj.data.vertices:v.co+=delta
            obj.data.update()
