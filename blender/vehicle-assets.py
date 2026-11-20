"""Assemble the editable Sonata, with the same part origins as the game."""

SEDAN_TINT = "Sonata finish"


def _linear(value):
    return value/12.92 if value<=.04045 else ((value+.055)/1.055)**2.4


def _finish(slot,paint=None,optic=None,override=None):
    title="Sonata | "+(paint or override or (optic+" optical cover" if optic else slot))
    if title in bpy.data.materials:
        return bpy.data.materials[title]
    mat=bpy.data.materials.new(title)
    mat.use_nodes=True
    nodes,links=mat.node_tree.nodes,mat.node_tree.links
    principled=nodes.get("Principled BSDF")
    output=nodes.get("Material Output")
    attribute=nodes.new("ShaderNodeVertexColor")
    attribute.layer_name=SEDAN_TINT
    links.new(attribute.outputs["Color"],principled.inputs["Base Color"])
    rough,metallic={
        "carPaint":(.19,.18),"carGlass":(.070,0),"carLens":(.165,.08),"carMetal":(.235,.81),
        "carWood":(.23,0),"carLeather":(.47,0),"carTire":(.79,0),"fabric":(.91,0),
        "gloss":(.38,.08),"plain":(.64,0)
    }.get(slot,(.53,0))
    principled.inputs["Roughness"].default_value=rough
    principled.inputs["Metallic"].default_value=metallic
    if slot=="carLens":
        principled.inputs["Specular IOR Level"].default_value=.43
    if override=="Engine wiring jacket":
        principled.inputs["Roughness"].default_value=.76
        principled.inputs["Metallic"].default_value=0
        principled.inputs["Specular IOR Level"].default_value=.22
    if override=="Grille plastic":
        principled.inputs["Roughness"].default_value=.42
        principled.inputs["Specular IOR Level"].default_value=.13
    elif override in ("Red reflector","Amber reflector"):
        principled.inputs["Roughness"].default_value=.24
        principled.inputs["Metallic"].default_value=.36 if override=="Red reflector" else .49
        principled.inputs["Coat Weight"].default_value=.44
    elif override=="Polished emblem":
        principled.inputs["Roughness"].default_value=.217
        principled.inputs["Metallic"].default_value=.77
    elif override=="Embossed emblem":
        principled.inputs["Roughness"].default_value=.44
        principled.inputs["Specular IOR Level"].default_value=.32
    elif override=="Mirror glass":
        principled.inputs["Roughness"].default_value=.037
        principled.inputs["Metallic"].default_value=1
        principled.inputs["Coat Weight"].default_value=.29
    elif override=="Mirror lettering":
        principled.inputs["Roughness"].default_value=.68
        principled.inputs["Metallic"].default_value=.02
    elif override=="Painted bay steel":
        principled.inputs["Roughness"].default_value=.33
        principled.inputs["Metallic"].default_value=.08
        principled.inputs["Specular IOR Level"].default_value=.25
        principled.inputs["Coat Weight"].default_value=.21
        principled.inputs["Coat Roughness"].default_value=.23
    elif override in ("Cast aluminum","Pressed heat shield"):
        shield=override=="Pressed heat shield"
        principled.inputs["Roughness"].default_value=.53 if shield else .47
        principled.inputs["Metallic"].default_value=.69 if shield else .58
        texture=nodes.new("ShaderNodeTexNoise")
        coords=nodes.new("ShaderNodeTexCoord")
        texture.inputs["Scale"].default_value=610
        texture.inputs["Detail"].default_value=2
        links.new(coords.outputs["Object"],texture.inputs["Vector"])
        grain=nodes.new("ShaderNodeBump")
        grain.inputs["Strength"].default_value=.19
        grain.inputs["Distance"].default_value=.00021
        links.new(texture.outputs["Fac"],grain.inputs["Height"])
        links.new(grain.outputs["Normal"],principled.inputs["Normal"])
        if shield:
            oxidation=nodes.new("ShaderNodeTexNoise")
            oxidation.inputs["Scale"].default_value=61
            oxidation.inputs["Detail"].default_value=4
            links.new(coords.outputs["Object"],oxidation.inputs["Vector"])
            ramp=nodes.new("ShaderNodeValToRGB")
            ramp.color_ramp.elements[0].position=.31
            ramp.color_ramp.elements[0].color=(.43,.35,.28,1)
            ramp.color_ramp.elements[1].position=.62
            ramp.color_ramp.elements[1].color=(.98,.96,.91,1)
            links.new(oxidation.outputs["Fac"],ramp.inputs[0])
            residue=nodes.new("ShaderNodeMixRGB")
            residue.blend_type="MULTIPLY"
            residue.inputs[0].default_value=.60
            links.new(attribute.outputs["Color"],residue.inputs[1])
            links.new(ramp.outputs["Color"],residue.inputs[2])
            links.new(residue.outputs[0],principled.inputs["Base Color"])
    elif override=="Flecked luggage carpet":
        coord=nodes.new("ShaderNodeTexCoord")
        fibers=nodes.new("ShaderNodeTexVoronoi")
        fibers.inputs["Scale"].default_value=355
        links.new(coord.outputs["Object"],fibers.inputs["Vector"])
        flecks=nodes.new("ShaderNodeValToRGB")
        flecks.color_ramp.elements[0].position=.22
        flecks.color_ramp.elements[0].color=(1.21,1.24,1.28,1)
        flecks.color_ramp.elements[1].position=.60
        flecks.color_ramp.elements[1].color=(.22,.22,.22,1)
        links.new(fibers.outputs["Distance"],flecks.inputs[0])
        color=nodes.new("ShaderNodeMixRGB")
        color.blend_type="MULTIPLY"
        color.inputs[0].default_value=.76
        links.new(attribute.outputs["Color"],color.inputs[1])
        links.new(flecks.outputs["Color"],color.inputs[2])
        links.new(color.outputs[0],principled.inputs["Base Color"])
    elif override=="Matte meter face":
        principled.inputs["Roughness"].default_value=.70
        principled.inputs["Specular IOR Level"].default_value=.14
    elif override=="Grained shift knob":
        principled.inputs["Roughness"].default_value=.50
        principled.inputs["Specular IOR Level"].default_value=.18
    elif override=="Sooted exhaust":
        principled.inputs["Roughness"].default_value=.94
        principled.inputs["Specular IOR Level"].default_value=.035
    elif override=="Rear demister print":
        principled.inputs["Roughness"].default_value=.46
        principled.inputs["Metallic"].default_value=.18
    if slot in ("carPaint","carWood","carLens","carGlass"):
        principled.inputs["Coat Weight"].default_value=.92 if slot=="carPaint" else .35
        principled.inputs["Coat Roughness"].default_value=.067 if slot=="carPaint" else .13
    if slot=="carPaint":
        variant=SEDAN_PAINTS[paint or "Obsidian black"]
        mat.diffuse_color=(*map(_linear,variant),1)
        tint=nodes.new("ShaderNodeMixRGB")
        tint.blend_type="MULTIPLY"
        tint.inputs[0].default_value=1
        tint.inputs[2].default_value=mat.diffuse_color
        links.new(attribute.outputs["Color"],tint.inputs[1])
        links.new(tint.outputs[0],principled.inputs["Base Color"])
    if slot=="carGlass" and override!="Rear demister print":
        transparent=nodes.new("ShaderNodeBsdfTransparent")
        transparent.inputs["Color"].default_value=(.48,.58,.60,1)
        if override=="Laminated windscreen":
            coordinate=nodes.new("ShaderNodeTexCoord")
            vertical=nodes.new("ShaderNodeSeparateXYZ")
            links.new(coordinate.outputs["Object"],vertical.inputs[0])
            band=nodes.new("ShaderNodeMapRange")
            band.interpolation_type="SMOOTHERSTEP"
            band.inputs["From Min"].default_value=1.269
            band.inputs["From Max"].default_value=1.348
            links.new(vertical.outputs["Z"],band.inputs["Value"])
            transmitted=nodes.new("ShaderNodeMixRGB")
            transmitted.inputs[1].default_value=(.89,.93,.92,1)
            transmitted.inputs[2].default_value=(.39,.61,.91,1)
            links.new(band.outputs["Result"],transmitted.inputs[0])
            links.new(transmitted.outputs[0],transparent.inputs["Color"])
        # A single sheet represents both sides of the glass. Reflect grazing
        # light on each face without treating the cabin as the glass interior.
        geometry=nodes.new("ShaderNodeNewGeometry")
        facing=nodes.new("ShaderNodeVectorMath")
        facing.operation="DOT_PRODUCT"
        links.new(geometry.outputs["Normal"],facing.inputs[0])
        links.new(geometry.outputs["Incoming"],facing.inputs[1])
        magnitude=nodes.new("ShaderNodeMath")
        magnitude.operation="ABSOLUTE"
        links.new(facing.outputs["Value"],magnitude.inputs[0])
        incident=nodes.new("ShaderNodeMath")
        incident.operation="SUBTRACT"
        incident.inputs[0].default_value=1
        incident.use_clamp=True
        links.new(magnitude.outputs[0],incident.inputs[1])
        grazing=nodes.new("ShaderNodeMath")
        grazing.operation="POWER"
        grazing.inputs[1].default_value=2.6
        links.new(incident.outputs[0],grazing.inputs[0])
        reflection=nodes.new("ShaderNodeMath")
        reflection.operation="MULTIPLY_ADD"
        reflection.inputs[1].default_value=.73
        reflection.inputs[2].default_value=.13 if override=="Laminated windscreen" else .21
        links.new(grazing.outputs[0],reflection.inputs[0])
        mix=nodes.new("ShaderNodeMixShader")
        links.new(reflection.outputs[0],mix.inputs[0])
        links.new(transparent.outputs[0],mix.inputs[1])
        links.new(principled.outputs[0],mix.inputs[2])
        links.new(mix.outputs[0],output.inputs["Surface"])
        mat.surface_render_method='DITHERED'
        mat.diffuse_color=(.10,.17,.17,.48)
    if optic:
        # The molded cover passes light to the shaped reflector underneath.
        # Fresnel reflection leaves the perimeter and convex shoulder readable.
        transmission={
            "Clear":(.94,.975,.994,1),"Amber":(1,.67,.126,1),"Red":(1,.23,.146,1),
        }[optic]
        clear=nodes.new("ShaderNodeBsdfTransparent")
        clear.inputs["Color"].default_value=transmission
        principled.inputs["Roughness"].default_value=.074 if optic=="Clear" else .093
        principled.inputs["Metallic"].default_value=0
        principled.inputs["Coat Weight"].default_value=.70
        principled.inputs["Coat Roughness"].default_value=.069
        fresnel=nodes.new("ShaderNodeFresnel")
        fresnel.inputs["IOR"].default_value=1.49
        reflect=nodes.new("ShaderNodeMath")
        reflect.operation="MULTIPLY_ADD"
        reflect.inputs[1].default_value=.86
        reflect.inputs[2].default_value=.095 if optic=="Clear" else .155
        links.new(fresnel.outputs[0],reflect.inputs[0])
        mix=nodes.new("ShaderNodeMixShader")
        links.new(reflect.outputs[0],mix.inputs[0])
        links.new(clear.outputs[0],mix.inputs[1])
        links.new(principled.outputs[0],mix.inputs[2])
        links.new(mix.outputs[0],output.inputs["Surface"])
        mat.surface_render_method='DITHERED'
    if slot in ("carPaint","carWood","carLeather","carTire","fabric","carLens"):
        coord=nodes.new("ShaderNodeTexCoord")
        noise=nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value={"carPaint":910,"carWood":42,"carLeather":615,
            "carTire":540,"fabric":370,"carLens":370}.get(slot,120)
        noise.inputs["Detail"].default_value=2
        links.new(coord.outputs["Object"],noise.inputs["Vector"])
        if slot=="carWood":
            roots=nodes.new("ShaderNodeTexNoise")
            roots.inputs["Scale"].default_value=34
            roots.inputs["Detail"].default_value=5.0
            roots.inputs["Roughness"].default_value=.69
            roots.inputs["Distortion"].default_value=1.8
            links.new(coord.outputs["Object"],roots.inputs["Vector"])
            warp=nodes.new("ShaderNodeVectorMath")
            warp.operation="SCALE"
            warp.inputs["Scale"].default_value=.057
            links.new(roots.outputs["Color"],warp.inputs[0])
            position=nodes.new("ShaderNodeVectorMath")
            position.operation="ADD"
            links.new(coord.outputs["Object"],position.inputs[0])
            links.new(warp.outputs[0],position.inputs[1])
            burl=nodes.new("ShaderNodeTexNoise")
            burl.inputs["Scale"].default_value=76
            burl.inputs["Detail"].default_value=4
            burl.inputs["Roughness"].default_value=.68
            burl.inputs["Distortion"].default_value=.81
            links.new(position.outputs[0],burl.inputs["Vector"])
            grain=nodes.new("ShaderNodeValToRGB")
            grain.color_ramp.elements[0].position=.34
            grain.color_ramp.elements[0].color=(.21,.12,.08,1)
            grain.color_ramp.elements[1].position=.70
            grain.color_ramp.elements[1].color=(1.30,.99,.68,1)
            grain.color_ramp.elements.new(.56).color=(.70,.48,.34,1)
            layers=nodes.new("ShaderNodeMixRGB")
            layers.inputs[0].default_value=.37
            links.new(burl.outputs["Fac"],layers.inputs[1])
            links.new(roots.outputs["Fac"],layers.inputs[2])
            links.new(layers.outputs[0],grain.inputs["Fac"])
            tint=nodes.new("ShaderNodeMixRGB")
            tint.blend_type="MULTIPLY"
            tint.inputs[0].default_value=.84
            links.new(attribute.outputs["Color"],tint.inputs[1])
            links.new(grain.outputs["Color"],tint.inputs[2])
            links.new(tint.outputs[0],principled.inputs["Base Color"])
        bump=nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value={"carPaint":.08,"carWood":.11,"carLens":.10}.get(slot,.22)
        bump.inputs["Distance"].default_value=.0012 if slot=="fabric" else .00035
        links.new(noise.outputs["Fac"],bump.inputs["Height"])
        links.new(bump.outputs["Normal"],principled.inputs["Normal"])
    if override in ("Perforated cushion","Perforated backrest","Speaker mesh","Grained shift knob"):
        coordinates=nodes.new("ShaderNodeTexCoord")
        separate=nodes.new("ShaderNodeSeparateXYZ")
        links.new(coordinates.outputs["Object"],separate.inputs[0])
        plane=nodes.new("ShaderNodeCombineXYZ")
        u,v=("Y","Z") if override=="Speaker mesh" else ("X","Y" if override=="Perforated cushion" else "Z")
        links.new(separate.outputs[u],plane.inputs["X"])
        links.new(separate.outputs[v],plane.inputs["Y"])
        cells=nodes.new("ShaderNodeTexVoronoi")
        cells.voronoi_dimensions="2D"
        cells.inputs["Randomness"].default_value=0
        cells.inputs["Scale"].default_value=309 if override!="Speaker mesh" else 431
        links.new(plane.outputs[0],cells.inputs["Vector"])
        pits=nodes.new("ShaderNodeValToRGB")
        pits.color_ramp.elements[0].position=.082
        pits.color_ramp.elements[0].color=(.44,.41,.37,1)
        pits.color_ramp.elements[1].position=.216
        links.new(cells.outputs["Distance"],pits.inputs["Fac"])
        tint=nodes.new("ShaderNodeMixRGB")
        tint.blend_type="MULTIPLY"
        tint.inputs[0].default_value=.85
        links.new(attribute.outputs["Color"],tint.inputs[1])
        links.new(pits.outputs["Color"],tint.inputs[2])
        links.new(tint.outputs[0],principled.inputs["Base Color"])
        dots=nodes.new("ShaderNodeBump")
        dots.inputs["Strength"].default_value=.30
        dots.inputs["Distance"].default_value=.00023
        links.new(pits.outputs["Color"],dots.inputs["Height"])
        if slot=="carLeather":
            links.new(bump.outputs["Normal"],dots.inputs["Normal"])
        links.new(dots.outputs["Normal"],principled.inputs["Normal"])
    return mat


def _original_plates():
    """Include the existing green registration in the editable Blender preview."""
    name=_sedan_asset("registration_preview")
    ASSETS[name]["source_only"]=True
    ink=rgb(0xf0edd6)
    font_path=Path("C:/Windows/Fonts/malgun.ttf")
    font=bpy.data.fonts.load(str(font_path),check_existing=True) if font_path.exists() else None
    for front,y,z in SEDAN_PLATES:
        f=1 if front else -1
        _pill(name,"gloss","Existing green registration plate",(0,y,z),.342,.171,.005,rgb(0x467651),"z",.29)
        _cord(name,"gloss","Original ivory registration border",
              [(x,y+h,z+f*.003) for x,h in _elliptic(.320,.151,.25,34)],
              .0012,rgb(0xc4c3a5),closed=True,sides=4)
        if font:
            _letter(name,"gloss","대전00",(0,y+.023,z+f*.0034),.040,ink,right=(f,0,0),font=font)
            _letter(name,"gloss","가 0000",(0,y-.051,z+f*.0034),.074,ink,right=(f,0,0),font=font)


def _finalize_parts():
    for model in ASSETS.values():
        if "sedan" not in model:
            continue
        at=model["sedan"]["at"]
        for i,(obj,slot,paint,uv) in enumerate(model["records"]):
            data=obj.data
            attribute=data.color_attributes.new(name=SEDAN_TINT,type='FLOAT_COLOR',domain='POINT')
            colors=[]
            for v in data.vertices:
                c=paint(game_point(v.co)) if callable(paint) else paint
                colors.extend((*map(_linear,c),1))
            attribute.data.foreach_set("color",colors)
            obj.data.materials[0]=_finish(slot,optic=obj.get("optical_cover"),
                                         override=obj.get("finish_override"))
            if not callable(paint):
                obj.color=(*map(_linear,paint),1)
            if any(at):
                data.transform(Matrix.Translation(blender_point(_scale(at,-1))))
                # Color and UV recipes are authored in the complete assembly's space.
                world_color=(lambda p,paint=paint,at=at:paint(_add(p,at))) if callable(paint) else paint
                world_uv=(lambda p,uv=uv,at=at:uv(_add(p,at))) if uv else None
                model["records"][i]=(obj,slot,world_color,world_uv)
            obj["part_origin"]=at


def _assemble():
    scene=bpy.context.scene
    library=bpy.data.collections.new("Sonata assembly")
    scene.collection.children.link(library)
    models={name:model for name,model in ASSETS.items() if "sedan" in model}
    loose={"sedan_tire","sedan_hub","sedan_door_lock","sedan_lighter","sedan_ashtray"}
    def empty(group,label,parent,at):
        node=bpy.data.objects.new(label,None)
        group.objects.link(node)
        node.parent=parent
        node.location=blender_point(at)
        node.empty_display_size=.078
        return node
    def parts(group,model,parent,finish):
        for source,slot,_,_ in model["records"]:
            obj=source.copy()
            group.objects.link(obj)
            obj.parent=parent
            if slot=="carPaint":
                obj.material_slots[0].link='OBJECT'
                obj.material_slots[0].material=_finish(slot,finish)
    for i,finish in enumerate(SEDAN_PAINTS):
        group=bpy.data.collections.new(f"EF Sonata | {finish}")
        library.children.link(group)
        root=empty(group,finish,None,(-4.10-i*2.97,0,0))
        anchors={}
        for name,model in models.items():
            if name in loose:
                continue
            pose=model["sedan"]
            parent=pose["parent"]
            offset=pose["at"]
            if parent:
                offset=_add(offset,_scale(models[parent]["sedan"]["at"],-1))
            anchor=empty(group,name.removeprefix("sedan_").replace("_"," ").title(),anchors.get(parent,root),offset)
            anchors[name]=anchor
            parts(group,model,anchor,finish)
        for side in (-1,1):
            datums=models["sedan_body_shell"]["anchors"]
            for label in ("wheel_rear_left","wheel_front_left"):
                wx,wy,wz=datums[label]
                axle=empty(group,"Wheel",root,(side*wx,wy,wz))
                if side<0:
                    axle.rotation_euler.z=pi
                for name in ("sedan_tire","sedan_hub"):
                    parts(group,models[name],axle,finish)
            for front in (False,True):
                lo,_=SEDAN_DOORS[front]
                door=anchors["sedan_door_"+_side_suffix(side,front)]
                at=models["sedan_door_"+_side_suffix(side,front)]["anchors"]["lock"]
                lock=empty(group,"Handle-mounted door lock rocker",door,at)
                lock.rotation_euler.z=pi if side>0 else 0
                if i==0:
                    lock.keyframe_insert(data_path="rotation_euler",index=2,frame=1)
                    lock.rotation_euler.z-=side*.26
                    lock.keyframe_insert(data_path="rotation_euler",index=2,frame=65)
                    lock.rotation_euler.z=pi if side>0 else 0
                parts(group,models["sedan_door_lock"],lock,finish)
        ash=empty(group,"Removable tray",anchors["sedan_ashtray_drawer"],models["sedan_ashtray_drawer"]["anchors"]["ashtray"])
        parts(group,models["sedan_ashtray"],ash,finish)
        lighter=empty(group,"Removable lighter",root,models["sedan_dashboard"]["anchors"]["lighter"])
        parts(group,models["sedan_lighter"],lighter,finish)
        if i==0:
            joints=[("sedan_hood",0,-1.02),("sedan_trunk_lid",0,1.07),
                    ("sedan_glove_box",0,-1.05),("sedan_console_lid",0,-1.16)]
            joints.extend(("sedan_door_"+_side_suffix(side,front),2,-side*1.25)
                          for side in (-1,1) for front in (False,True))
            for label,axis,angle in joints:
                node=anchors[label]
                node.keyframe_insert(data_path="rotation_euler",index=axis,frame=1)
                node.rotation_euler[axis]=angle
                node.keyframe_insert(data_path="rotation_euler",index=axis,frame=65)
            drawer=anchors["sedan_ashtray_drawer"]
            drawer.keyframe_insert(data_path="location",index=1,frame=1)
            drawer.location.y+=.173
            drawer.keyframe_insert(data_path="location",index=1,frame=65)
    scene.timeline_markers.new("Sonata closed",frame=1)
    scene.timeline_markers.new("Sonata doors, bonnet, boot and storage open",frame=65)
    scene.frame_set(1)
    return library


def build_vehicles():
    for file in ("vehicle-exterior.py","vehicle-cabin.py","vehicle-instruments.py",
                 "vehicle-tire-lettering.py","vehicle-mechanical.py","vehicle-scan-fit.py"):
        source=ROOT/"blender"/file
        exec(compile(source.read_text(encoding="utf-8"),str(source),"exec"),globals())
    _body_shell()
    _lids()
    _roof_and_glazing()
    _doors_and_mirrors()
    _lamps()
    _inside_mirror()
    _upholstery()
    _dashboard()
    _footwells()
    _glove_box()
    _cabin_storage()
    _wheel_models()
    _engine_and_boot()
    _original_plates()
    _fit_to_sonata_scan()
    _normalize_sonata_dimensions()
    _finalize_parts()
    _assemble()
