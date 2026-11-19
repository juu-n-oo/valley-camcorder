from pathlib import Path
import json
import bpy,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

root=Path(__file__).resolve().parents[1]
def point(p):
    return Vector((p[0],-p[2],p[1]))
def world_vertices(obj):
    origin=point(obj.get("part_origin",(0,0,0)))
    return [v.co+origin for v in obj.data.vertices]

def audit(path):
    bpy.ops.wm.open_mainfile(filepath=str(path))
    source=[o for o in bpy.data.objects if o.type=="MESH" and o.parent is None and o.get("game_asset","").startswith("sedan_")]
    vertices=[];faces=[]
    for obj in source:
        slot=obj.get("material_slot")
        if slot not in ("carPaint","carGlass") and not obj.name.startswith("Black B-pillar cover"):
            continue
        if obj.get("game_asset")=="sedan_engine_and_boot":
            continue
        offset=len(vertices);vertices.extend(world_vertices(obj))
        obj.data.calc_loop_triangles()
        faces.extend(tuple(offset+i for i in t.vertices) for t in obj.data.loop_triangles)
    exterior=BVHTree.FromPolygons(vertices,faces,all_triangles=True)
    groups={}
    checks=(
        ("Interior B-pillar trim","B-pillar lining"),
        ("Seat belt height-adjustment plate","B-pillar adjustment plate"),
        ("Adjustable upper seatbelt guide","Front shoulder belt guide"),
        ("Padded inner A-pillar molding","A-pillar lining"),
        ("Molded rear quarter pillar liner","C-pillar lining"),
        ("Rear shoulder belt guide on pillar","Rear shoulder belt guide"),
    )
    for prefix,label in checks:
        gaps=[];missing=0
        for obj in source:
            if not obj.name.startswith(prefix):
                continue
            for p in world_vertices(obj):
                if p.z<.985:
                    continue
                side=1 if p.x>0 else -1
                hit,normal,_,_=exterior.ray_cast(Vector((side*1.65,p.y,p.z)),Vector((-side,0,0)),2.0)
                if hit is None:
                    missing+=1
                else:
                    gaps.append(side*(hit.x-p.x))
        groups[label]={"vertices":len(gaps),"uncovered":missing,
                       "minimum_gap_mm":min(gaps,default=0)*1000,
                       "protrusions":sum(v<-.001 for v in gaps),
                       "under_8mm":sum(v<.008 for v in gaps)}
    gaps=[];missing=0
    for obj in source:
        if obj.get("game_asset")!="sedan_engine_and_boot":
            continue
        for p in world_vertices(obj):
            if p.y<1.95 or not .59<p.z<.75 or abs(p.x)>.64:
                continue
            hit,normal,_,_=exterior.ray_cast(Vector((p.x,3.2,p.z)),Vector((0,-1,0)),2.5)
            if hit is None:
                missing+=1
            else:
                gaps.append(hit.y-p.y)
    groups["Boot threshold and garnish"]={"vertices":len(gaps),"uncovered":missing,
        "minimum_gap_mm":min(gaps,default=0)*1000,"protrusions":sum(v<-.001 for v in gaps),
        "under_8mm":sum(v<.008 for v in gaps)}
    top_vertices=[];top_faces=[]
    for obj in source:
        if not (obj.name.startswith("Crowned outer panel") or
                obj.name.startswith("Pressed fender shoulder")):
            continue
        offset=len(top_vertices);top_vertices.extend(world_vertices(obj))
        obj.data.calc_loop_triangles()
        top_faces.extend(tuple(offset+i for i in t.vertices) for t in obj.data.loop_triangles)
    top=BVHTree.FromPolygons(top_vertices,top_faces,all_triangles=True)
    hidden=("Pressed inner shell","Molded underside insulation","Stamped reinforcement rib",
            "Pressed bonnet hinge","Moving bonnet hinge","Bonnet hinge landing",
            "Pressed curved trunk hinge","Stamped hinge landing","Bolt through trunk hinge landing",
            "Fabric-wrapped trunk lid wiring","Bonnet latch staple")
    for front in (True,False):
        gaps=[];missing=0;bad={}
        for obj in source:
            key=obj.get("game_asset")
            if key!="sedan_engine_and_boot" and not (
                    key==("sedan_hood" if front else "sedan_trunk_lid") and obj.name.startswith(hidden)):
                continue
            for p in world_vertices(obj):
                forward=-p.y
                inside=forward>0 if front else forward<0
                if not inside or abs(p.x)>.64 or p.z<.70:
                    continue
                hit,normal,_,_=top.ray_cast(Vector((p.x,p.y,2.1)),Vector((0,0,-1)),2)
                if hit is None:
                    missing+=1
                else:
                    gap=hit.z-p.z;gaps.append(gap)
                    if gap<-.001:
                        bad[obj.name]=min(bad.get(obj.name,0),gap*1000)
        groups["Closed hood hardware" if front else "Closed trunk hardware"]={
            "vertices":len(gaps),"uncovered":missing,"minimum_gap_mm":min(gaps,default=0)*1000,
            "protrusions":sum(v<-.001 for v in gaps),"under_8mm":sum(v<.008 for v in gaps),
            "parts_above_cover":bad}

    hood=next(o for o in source if o.get("game_asset")=="sedan_hood" and o.name.startswith("Crowned outer panel"))
    p=np.array([tuple(p) for p in world_vertices(hood)]).reshape(27,25,3)[:,12]
    tangents=np.diff(p,axis=0)
    angles=np.unwrap(np.arctan2(tangents[:,2],-tangents[:,1]))
    spectrum=np.fft.rfft(angles-np.polynomial.polynomial.polyval(np.linspace(-1,1,len(angles)),
        np.polynomial.polynomial.polyfit(np.linspace(-1,1,len(angles)),angles,3)))
    spectrum[:7]=0
    ripple=np.fft.irfft(spectrum,n=len(angles))
    return {"clearance":groups,"hood_normal_ripple_degrees":float(np.rad2deg(np.sqrt(np.mean(ripple*ripple)))),
            "body_source_objects":len(source)}
import argparse,sys
args=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
parser=argparse.ArgumentParser(description="Inspect actual closed Sonata source geometry")
parser.add_argument("--blend",default=str(root/"blender/valley-assets.blend"))
parser.add_argument("--report")
options=parser.parse_args(args)
report=audit(Path(options.blend))
for name,check in report["clearance"].items():
    if check["protrusions"] or check["vertices"]<20 or check["minimum_gap_mm"]<8:
        raise AssertionError(f"{name}: {check}")
    if "pillar" in name or "shoulder" in name:
        assert check["uncovered"]==0,(name,check)
assert report["hood_normal_ripple_degrees"]<.03,report
if options.report:
    Path(options.report).write_text(json.dumps(report,indent=2),encoding="utf8")
print("SONATA_GEOMETRY_PASS "+json.dumps(report),flush=True)
