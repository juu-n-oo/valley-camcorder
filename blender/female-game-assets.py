"""Publish the approved female hand skin without altering its editable source.

The runtime hand uses a stable sixteen-joint palette. Metacarpals and the
wrist retain their approved rest shape; the fifteen phalange joints deform
the continuous original skin and five original nail meshes.
"""


def build_female_hands():
    import json
    from pathlib import Path
    from mathutils import Matrix
    source=ROOT/"blender/female-first-person-hands.blend"
    names=["Hand rig.R","Continuous hand skin.R"]+[digit+" nail.R" for digit in ("Index","Middle","Ring","Little","Thumb")]
    with bpy.data.libraries.load(str(source),link=False) as (available,loaded):
        loaded.objects=[n for n in names if n in available.objects]
    imported={o.name:o for o in loaded.objects if o}
    rig=imported["Hand rig.R"]
    original=bpy.data.collections.new("Female weapon hand - derived from approved source")
    bpy.context.scene.collection.children.link(original)
    for obj in imported.values():
        original.objects.link(obj)
    rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.rotation_mode="XYZ";bone.rotation_euler=(0,0,0);bone.location=(0,0,0);bone.scale=(1,1,1)
    for obj in imported.values():
        if obj.type=="MESH" and obj.data.shape_keys:
            obj.data.shape_keys.animation_data_clear()
            for key in obj.data.shape_keys.key_blocks:key.value=0
    # Preserve the approved palm, fingers, nails and corrective keys. Shorten
    # only the forearm end that otherwise protrudes beyond the game sleeve.
    import bmesh
    skin=imported["Continuous hand skin.R"]
    source_vertices=sum(len(o.data.vertices) for o in imported.values() if o.type=="MESH")
    bpy.ops.object.select_all(action="DESELECT");skin.select_set(True);bpy.context.view_layer.objects.active=skin
    skin.active_shape_key_index=0
    bpy.ops.object.mode_set(mode="EDIT")
    bm=bmesh.from_edit_mesh(skin.data)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.y<-.018],context="VERTS")
    boundary=[e for e in bm.edges if e.is_boundary and all(v.co.y<-.010 for v in e.verts)]
    if boundary:bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
    bmesh.update_edit_mesh(skin.data);bpy.ops.object.mode_set(mode="OBJECT")
    rig.location=-rig.data.bones["Wrist"].head_local;rig.rotation_euler=(0,0,0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT");rig.select_set(True)
    for obj in imported.values():
        if obj.type=="MESH":obj.select_set(True)
    native=ROOT/"tmp/weapon-refinement/candidate/female-weapon-hand-right.fbx"
    native.parent.mkdir(parents=True,exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(native),use_selection=True,object_types={"ARMATURE","MESH"},
                             add_leaf_bones=False,use_mesh_modifiers=False,bake_anim=False,path_mode="STRIP")
    bpy.ops.object.select_all(action="DESELECT")
    original.hide_render=True;original.hide_viewport=True
    bpy.context.view_layer.update()
    labels=("Index","Middle","Ring","Little","Thumb")
    joints=["Wrist"]+[f"{d}.{j}" for d in labels for j in (("CMC","MCP","IP") if d=="Thumb" else ("MCP","PIP","DIP"))]
    source_objects=[o.name for o in imported.values()]
    mapping={name:i for i,name in enumerate(joints)}
    def convert(p):return (p[1]-.119,p[2]-.012,-p[0]+.032)
    def key(p):return tuple(round(float(v),7) for v in p)
    name=asset("female_support_hand","Approved female first-person hands")
    group=ASSETS[name];weights={};colors={};digits=[]
    for d in labels:
        names=[f"{d}.{j}" for j in (("CMC","MCP","IP") if d=="Thumb" else ("MCP","PIP","DIP"))]
        points=[convert(rig.data.bones[n].head_local) for n in names]+[convert(rig.data.bones[names[-1]].tail_local)]
        digits.append({"name":d,"root":points[0],"joints":points,"tip":points[-1],"length":sum((Vector(a)-Vector(b)).length for a,b in zip(points,points[1:]))})
    for obj in imported.values():
        if obj.type!="MESH":continue
        data=obj.data
        local=rig.matrix_world.inverted() @ obj.matrix_world
        points=[convert(local @ v.co) for v in data.vertices]
        skin=obj.name.startswith("Continuous")
        attr=next((a for a in data.color_attributes if a.domain=="POINT"),None)
        for v,p in zip(data.vertices,points):
            influence={}
            for g in v.groups:
                label=obj.vertex_groups[g.group].name
                index=mapping.get(label,13 if label=="Thumb.Web" else 0)
                influence[index]=influence.get(index,0)+g.weight
            rows=sorted(influence.items(),key=lambda a:a[1],reverse=True)[:4]
            total=sum(w for _,w in rows)
            weights[key(p)]=tuple((j,w/total) for j,w in rows) if total>0 else ((0,1),)
            col=attr.data[v.index].color if attr else ((.66,.43,.34,1) if skin else (.63,.40,.36,1))
            # Blender vertex colours are linear; the shared game surface expects display RGB.
            colors[key(p)]=tuple(12.92*c if c<=.0031308 else 1.055*c**(1/2.4)-.055 for c in col[:3])
        created=mesh(name,"skin" if skin else "gloss",obj.name.replace(".R"," - approved female skin"),
                     points,[tuple(reversed(face.vertices)) for face in data.polygons],
                     lambda p:colors[key(p)],soft=True,consistent=True)
        created["source_object"]=obj.name
    from mathutils.kdtree import KDTree
    tree=KDTree(len(weights));keys=list(weights)
    for i,p in enumerate(keys):tree.insert(p,i)
    tree.balance()
    def nearby(p):
        at=key(p)
        if at in weights:return at
        _,i,distance=tree.find(p)
        if distance>.000002:raise ValueError("Female skin landmark lost: "+str(p))
        return keys[i]
    group["skin"]={"count":16,"weights":lambda p:weights[nearby(p)]}
    for i,(obj,slot,_,uv) in enumerate(group["records"]):group["records"][i]=(obj,slot,lambda p:colors[nearby(p)],uv)
    group["anchors"]={"palm":[-.05920,-.02270,.03299],"wrist":convert(rig.data.bones["Wrist"].head_local),"digits":digits}
    group["source"]={"file":"blender/female-first-person-hands.blend","objects":source_objects,
                     "native":"blender/female-weapon-hand-right.fbx","approvedRig":"blender/female-first-person-hands.blend","forearmTrim":-.018,"runtimeJoints":joints,
                     "preserved":"Original palm, fingers, skin tint and five natural nails; forearm end fitted to sleeve"}
    group["dimensions"]={"wristToMiddleTip":.175,"sourceVertices":source_vertices,"runtimeVertices":sum(len(o.data.vertices) for o in imported.values() if o.type=="MESH")}


    # Separate upper/lower profiles meet at the elbow. The old generic sleeve
    # had an oversized opening when reused as a forearm and hid the loading port.
    for sleeve_key,profile in [
        ("female_upper_sleeve",[(0,.055,.048),(.32,.052,.046),(.74,.042,.037),(1,.038,.033)]),
        ("female_forearm_sleeve",[(0,.038,.033),(.35,.035,.030),(.72,.028,.024),(.92,.021,.019),(1,.0205,.018)]),
        ("female_whole_sleeve",[(0,.055,.048),(.32,.045,.039),(.55,.038,.033),(.78,.029,.025),(.93,.021,.019),(1,.0205,.018)])]:
        sleeve_name=asset(sleeve_key,"Female weapon sleeves")
        rows=[]
        for t,w,d in catmull(profile,4):
            rows.append([(w*cos(tau*j/40)*(1+.026*sin(t*42+j)),d*sin(tau*j/40)*(1+.026*cos(t*32-j)),t) for j in range(40)])
        rows_mesh(sleeve_name,"sleeve","Continuous tailored jacket",rows,
                  lambda p:tone(rgb(0x516875),.97+.045*sin(p[2]*27+p[0]*32)),caps=False,
                  uv=lambda p:((.5+p[0]*6)%1,p[2]))
        ASSETS[sleeve_name]["source"]={"purpose":"Fitted sleeve matching the approved female wrist; original hand anatomy unchanged"}
