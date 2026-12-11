"""Export the nonfunctional flag-case game prop and its movable visual parts."""
import sys
import bpy

bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)

def box(name, center, size, bevel=.012):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    edge = obj.modifiers.new("Rounded molded edges", "BEVEL")
    edge.width = bevel
    edge.segments = 4
    obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    return obj

# The body and lid are separate meshes so each can follow its animation.
case = box("Case", (0,0,0), (.225, .91, .207), .028)
# Blind recesses make the molded exterior read clearly from either game camera.
for center, size in [((0,-.445,0),(.173,.19,.152)), ((.115,.349,0),(.084,.13,.112))]:
    cutter = box("Recess cutter", center, size, .02)
    bpy.ops.object.modifier_apply(modifier=cutter.modifiers[0].name)
    bpy.context.view_layer.objects.active = case
    cut = case.modifiers.new("Blind decorative recess", "BOOLEAN")
    cut.operation = "DIFFERENCE"
    cut.object = cutter
    bpy.ops.object.modifier_apply(modifier=cut.name)
    bpy.data.objects.remove(cutter, do_unlink=True)
box("Lid", (0,0,0), (.228, .205, .211), .022)
box("Label", (0,0,0), (.08, .29, .002), .001)
box("Console", (0,0,0), (.103, .235, .051), .014)
box("GripPlate", (0,0,0), (.12, .14, .017), .008)
bpy.ops.mesh.primitive_torus_add(major_radius=.035, minor_radius=.006, major_segments=32, minor_segments=10)
bpy.context.object.name = "GripRim"
bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=.039, depth=.156)
bpy.context.object.name = "Grip"
bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=.044, depth=.34)
bpy.context.object.name = "Capsule"
bpy.ops.mesh.primitive_cone_add(vertices=32, radius1=.044, depth=.095)
bpy.context.object.name = "Nose"
bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=.021)
bpy.context.object.name = "Lamp"
bpy.ops.export_scene.fbx(filepath=sys.argv[-1], object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                         bake_space_transform=True, use_metadata=False, add_leaf_bones=False)
