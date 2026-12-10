"""Makes the glTF loader's independent test files (tests/Bolt.Tests/Scene/Loading/Exported) with Blender's own
glTF exporter, and Blender's pictures of them (docs/reports/pictures/gltf). Written against Blender 5.0.

    blender --background --factory-startup --disable-autoexec --python gltf_fixtures.py -- <out folder>

writes box_f.glb, tree.glb, strip.glb and renders/box_f.png, renders/strip_bend_f30.png,
renders/strip_twist_f20.png into <out folder>. Everything is made here: no .blend, no image file, no add-on beyond
the exporter Blender ships. The script prints the facts the tests assert (GltfBlenderExportTests.cs), all in
Blender's own space (right-handed, Z up): the expected numbers of the tests are these, converted by the rules
stated there.
"""

import json
import math
import os
import struct
import sys

import bpy
from mathutils import Matrix, Vector

FPS = 60
RENDER_SIZE = (320, 240)
BACKGROUND = (0.02, 0.02, 0.05)

# The camera of every picture has a horizontal field of view of 90 degrees (Blitz3D's CameraZoom 1) and looks
# along Blender +Y from in front of the model; the picture tests put Bolt's camera at the same place.
CAMERA_FOV_DEGREES = 90.0
BOX_CAMERA = (0.0, -3.0, 0.0)
STRIP_CAMERA = (0.0, -4.0, 1.5)

# The letter F on the box's front, in pixels of a 128 x 64 image counted from the top left corner
# (left, top, right, bottom): the stem, the top bar, the middle bar.
F_IMAGE_SIZE = (128, 64)
F_RECTANGLES = ((40, 8, 52, 56), (40, 8, 88, 18), (40, 28, 76, 38))
RED = (1.0, 0.0, 0.0, 1.0)
WHITE = (1.0, 1.0, 1.0, 1.0)
BLUE = (0.0, 0.0, 1.0, 1.0)

STRIP_WIDTH = 0.5
STRIP_HEIGHT = 3.0
STRIP_ROWS = 12
BEND_DEGREES = 60.0
BEND_FRAME = 30
TWIST_DEGREES = 90.0
TWIST_FRAME = 20
# The rows whose vertices are printed deformed (row 0 is the foot, row 12 the top), and the frame of each action
# at which they are printed besides its last.
PRINTED_ROWS = (6, 9, 12)
MIDDLE_FRAMES = {"bend": 10, "twist": 5}


def say(text):
    print("FACT " + text, flush=True)


def fmt(v):
    return "(" + ", ".join(f"{c:.6f}" for c in v) + ")"


def new_scene():
    """An empty scene with everything the files and pictures depend on set here, not left to defaults."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    scene.frame_start = 0
    scene.frame_end = BEND_FRAME
    scene.frame_set(0)
    return scene


def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def image_from_rows(name, width, height, pixel):
    """An image made in memory; pixel(x, y_from_top) gives RGBA. Packed, so the exporter embeds it."""
    image = bpy.data.images.new(name, width, height, alpha=False)
    values = []
    for row in range(height):            # Blender stores rows bottom first
        y = height - 1 - row
        for x in range(width):
            values.extend(pixel(x, y))
    image.pixels.foreach_set(values)
    image.pack()
    return image


def textured_material(name, image):
    """Principled BSDF with the image as base colour; both sides drawn (glTF doubleSided)."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    material.use_backface_culling = False
    nodes = material.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    texture = nodes.new('ShaderNodeTexImage')
    texture.image = image
    texture.interpolation = 'Closest'
    material.node_tree.links.new(texture.outputs['Color'], bsdf.inputs['Base Color'])
    nodes.active = texture               # the Workbench engine draws the active image node
    return material


def cube_mesh(name, size):
    """A box of the given (x, y, z) size about the origin, with a UV layer."""
    hx, hy, hz = (s / 2 for s in size)
    verts = [(x, y, z) for x in (-hx, hx) for y in (-hy, hy) for z in (-hz, hz)]
    # corners counter-clockwise seen from outside
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.uv_layers.new(name="UVMap")
    mesh.update()
    mesh.validate()
    return mesh


# ---------------------------------------------------------------------------------------------- box_f

def make_box():
    new_scene()

    def pixel(x, y):
        return RED if any(l <= x < r and t <= y < b for l, t, r, b in F_RECTANGLES) else WHITE

    image = image_from_rows("f", *F_IMAGE_SIZE, pixel)
    mesh = cube_mesh("box", (2.0, 1.0, 1.0))
    mesh.materials.append(textured_material("f", image))
    uvs = mesh.uv_layers.active.data
    front = None
    for poly in mesh.polygons:
        is_front = poly.normal.y < -0.5
        if is_front:
            front = poly
        for loop in poly.loop_indices:
            co = mesh.vertices[mesh.loops[loop].vertex_index].co
            if is_front:
                # Seen from outside (from -Y, Z up) +X is to the right: u grows with x, v (Blender's, upwards)
                # with z, so the whole image is on the face the right way round.
                uvs[loop].uv = ((co.x + 1.0) / 2.0, co.z + 0.5)
            else:
                # every other face shows the image's top left texel, which is white
                uvs[loop].uv = (0.5 / F_IMAGE_SIZE[0], 1.0 - 0.5 / F_IMAGE_SIZE[1])
    obj = link(bpy.data.objects.new("box", mesh))

    lo = [min(v.co[i] for v in mesh.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in mesh.vertices) for i in range(3)]
    say(f"box_f bounds min {fmt(lo)} max {fmt(hi)}")
    say(f"box_f front face normal {fmt(front.normal)}")
    for loop in front.loop_indices:
        co = mesh.vertices[mesh.loops[loop].vertex_index].co
        say(f"box_f front corner {fmt(co)} uv {fmt(uvs[loop].uv)} (v upwards, Blender's)")
    say(f"box_f image {F_IMAGE_SIZE[0]}x{F_IMAGE_SIZE[1]}, red F on white, rectangles (left, top, right, bottom) "
        f"from the top left: {F_RECTANGLES}")
    return obj


# ---------------------------------------------------------------------------------------------- tree

def make_tree():
    new_scene()
    base = link(bpy.data.objects.new("base", cube_mesh("base", (1.0, 1.0, 1.0))))
    arm = link(bpy.data.objects.new("arm", None))
    arm.parent = base
    arm.location = (1.0, 0.0, 2.0)
    arm.rotation_mode = 'XYZ'
    arm.rotation_euler = (0.0, 0.0, math.radians(30.0))
    hand = link(bpy.data.objects.new("hand", cube_mesh("hand", (1.0, 1.0, 1.0))))
    hand.parent = arm
    hand.scale = (0.5, 0.5, 0.5)
    lamp = link(bpy.data.objects.new("lamp", None))
    bpy.context.view_layer.update()
    for obj in (base, arm, hand, lamp):
        parent = obj.parent.name if obj.parent else "-"
        kind = "mesh" if obj.type == 'MESH' else "empty"
        say(f"tree {obj.name} ({kind}) parent {parent} location {fmt(obj.location)} "
            f"rotation_euler XYZ degrees {fmt([math.degrees(a) for a in obj.rotation_euler])} scale {fmt(obj.scale)}")
    say(f"tree arm local +X axis turned to {fmt(arm.matrix_basis.to_3x3() @ Vector((1, 0, 0)))}")
    say(f"tree hand world position {fmt(hand.matrix_world.translation)}")


# ---------------------------------------------------------------------------------------------- strip

def make_strip():
    """The strip, its armature and the two actions. Returns (armature, strip, {name: (action, last frame)})."""
    scene = new_scene()

    # The strip stands in the XZ plane facing -Y: x from -0.25 to 0.25, z from 0 to 3, 13 rows of two vertices.
    half = STRIP_WIDTH / 2
    verts, faces = [], []
    for row in range(STRIP_ROWS + 1):
        z = STRIP_HEIGHT * row / STRIP_ROWS
        verts += [(-half, 0.0, z), (half, 0.0, z)]
    for row in range(STRIP_ROWS):
        a = row * 2
        faces.append((a, a + 1, a + 3, a + 2))      # counter-clockwise seen from -Y
    mesh = bpy.data.meshes.new("strip")
    mesh.from_pydata(verts, [], faces)
    mesh.uv_layers.new(name="UVMap")
    uvs = mesh.uv_layers.active.data
    for loop in mesh.loops:
        co = mesh.vertices[loop.vertex_index].co
        uvs[loop.index].uv = ((co.x + half) / STRIP_WIDTH, co.z / STRIP_HEIGHT)
    mesh.update()
    # left half (-X) red, right half (+X) blue: which side is which shows in the pictures
    image = image_from_rows("halves", 16, 16, lambda x, y: RED if x < 8 else BLUE)
    mesh.materials.append(textured_material("halves", image))
    strip = link(bpy.data.objects.new("strip", mesh))
    say(f"strip face normal {fmt(mesh.polygons[0].normal)}")

    # Three connected bones up the strip: bone1 0..1, bone2 1..2, bone3 2..3.
    armature = link(bpy.data.objects.new("rig", bpy.data.armatures.new("rig")))
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.mode_set(mode='EDIT')
    previous = None
    for i in range(3):
        bone = armature.data.edit_bones.new(f"bone{i + 1}")
        bone.head = (0.0, 0.0, float(i))
        bone.tail = (0.0, 0.0, float(i + 1))
        bone.roll = 0.0
        if previous is not None:
            bone.parent = previous
            bone.use_connect = True
        previous = bone
    bpy.ops.object.mode_set(mode='OBJECT')
    for bone in armature.data.bones:
        m = bone.matrix_local
        say(f"strip {bone.name} head {fmt(bone.head_local)} tail {fmt(bone.tail_local)} "
            f"local axes in armature space x {fmt(m.col[0].xyz)} y {fmt(m.col[1].xyz)} z {fmt(m.col[2].xyz)}")

    # Automatic weights (bone heat), the mesh parented to the armature.
    bpy.ops.object.select_all(action='DESELECT')
    strip.select_set(True)
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    modifier = next(m for m in strip.modifiers if m.type == 'ARMATURE')
    modifier.use_deform_preserve_volume = False     # plain linear blend skinning, as glTF's
    groups = {g.index: g.name for g in strip.vertex_groups}
    if any(not v.groups for v in mesh.vertices):
        raise RuntimeError("automatic weights left a vertex without weights")
    for row in PRINTED_ROWS:
        v = mesh.vertices[row * 2]
        weights = ", ".join(f"{groups[g.group]} {g.weight:.4f}" for g in v.groups)
        say(f"strip row {row} left vertex weights: {weights}")

    # Two actions. Rotations are about the bone's own axes: its x is Blender X, its y runs along the bone.
    armature.animation_data_create()
    actions = {}
    for name, bone_name, axis, degrees, last in (("bend", "bone2", 0, BEND_DEGREES, BEND_FRAME),
                                                  ("twist", "bone3", 1, TWIST_DEGREES, TWIST_FRAME)):
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        armature.animation_data.action = action
        bone = armature.pose.bones[bone_name]
        bone.rotation_mode = 'XYZ'
        bone.rotation_euler = (0.0, 0.0, 0.0)
        bone.keyframe_insert("rotation_euler", frame=0)
        euler = [0.0, 0.0, 0.0]
        euler[axis] = math.radians(degrees)
        bone.rotation_euler = euler
        bone.keyframe_insert("rotation_euler", frame=last)
        bone.rotation_euler = (0.0, 0.0, 0.0)
        # The angle grows evenly from the first key to the last.
        curves = action.layers[0].strips[0].channelbag(action.slots[0]).fcurves
        if len(curves) != 3:
            raise RuntimeError(f"action {name} has {len(curves)} curves, expected the bone's three")
        for curve in curves:
            for key in curve.keyframe_points:
                key.interpolation = 'LINEAR'
            curve.update()
        actions[name] = (action, last)
        say(f"strip action {name}: {bone_name} rotation_euler[{axis}] 0 at frame 0, {degrees:g} degrees at frame "
            f"{last}; frame range {fmt(action.frame_range)}; {scene.render.fps} frames a second")
    return armature, strip, actions


def pose(armature, action, frame):
    """The armature in `action` at `frame`, with nothing left over from another action."""
    for bone in armature.pose.bones:
        bone.rotation_euler = (0.0, 0.0, 0.0)
        bone.location = (0.0, 0.0, 0.0)
        bone.scale = (1.0, 1.0, 1.0)
    armature.animation_data.action = action
    if action is not None and action.slots:
        armature.animation_data.action_slot = action.slots[0]
    bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()


def say_deformed(armature, strip, actions):
    """Where Blender itself puts some vertices: at rest and in each action's last frame (evaluated depsgraph)."""
    def positions():
        depsgraph = bpy.context.evaluated_depsgraph_get()
        evaluated = strip.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        world = [evaluated.matrix_world @ v.co for v in mesh.vertices]
        evaluated.to_mesh_clear()
        return world

    pose(armature, None, 0)
    rest = positions()
    for i, p in enumerate(rest):
        if (p - Vector(strip.data.vertices[i].co)).length > 1e-6:
            raise RuntimeError("the strip is deformed at rest")
    for name, (action, last) in actions.items():
        for frame in (MIDDLE_FRAMES[name], last):
            pose(armature, action, frame)
            deformed = positions()
            for bone in armature.pose.bones:
                say(f"strip {name} frame {frame} {bone.name} head {fmt(armature.matrix_world @ bone.head)} "
                    f"tail {fmt(armature.matrix_world @ bone.tail)}")
            for row in PRINTED_ROWS:
                for side, index in (("left", row * 2), ("right", row * 2 + 1)):
                    say(f"strip {name} frame {frame} row {row} {side} rest {fmt(rest[index])} "
                        f"deformed {fmt(deformed[index])}")
    pose(armature, None, 0)


def stash_actions(armature, actions):
    """Each action on its own NLA track, none active: the exporter writes one glTF animation per action."""
    armature.animation_data.action = None
    for name, (action, _) in actions.items():
        track = armature.animation_data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 0, action)
        strip.name = name
        track.mute = True       # the tracks do not pose the rig; the exporter and pose() use the actions


# ---------------------------------------------------------------------------------------------- export and render

def export(path):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format='GLB',
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=False,
        export_materials='EXPORT',
        export_image_format='AUTO',
        export_cameras=False,
        export_lights=False,
        export_extras=False,
        use_selection=False,
        export_skins=True,
        export_all_influences=False,
        export_morph=False,
        export_animations=True,
        export_animation_mode='ACTIONS',
        export_frame_range=False,
        export_force_sampling=True,
        export_anim_slide_to_zero=False,
        export_reset_pose_bones=True,
        export_current_frame=False,
        export_draco_mesh_compression_enable=False,
    )
    with open(path, "rb") as f:
        data = f.read()
    magic, version, length = struct.unpack_from("<4sII", data, 0)
    chunk_length, chunk_type = struct.unpack_from("<I4s", data, 12)
    if magic != b"glTF" or chunk_type != b"JSON" or length != len(data):
        raise RuntimeError(path + " is not a GLB file")
    gltf = json.loads(data[20:20 + chunk_length])
    name = os.path.basename(path)
    say(f"{name}: {len(data)} bytes, generator {gltf['asset'].get('generator')}")
    say(f"{name}: nodes {[n.get('name') for n in gltf.get('nodes', [])]}")
    scene = gltf["scenes"][gltf.get("scene", 0)]
    say(f"{name}: scene roots {[gltf['nodes'][i].get('name') for i in scene['nodes']]}")
    for skin in gltf.get("skins", []):
        say(f"{name}: skin joints {[gltf['nodes'][i].get('name') for i in skin['joints']]}")
    for animation in gltf.get("animations", []):
        last = max(gltf["accessors"][s["input"]]["max"][0] for s in animation["samplers"])
        say(f"{name}: animation {animation.get('name')} last key at {last:.6f} s = frame {last * FPS:.3f}")


def render(path, camera_location):
    """A Workbench picture: unlit, textured, from a camera looking along +Y."""
    scene = bpy.context.scene
    camera = link(bpy.data.objects.new("render camera", bpy.data.cameras.new("render camera")))
    camera.data.sensor_fit = 'HORIZONTAL'
    camera.data.angle = math.radians(CAMERA_FOV_DEGREES)
    camera.data.clip_start = 0.1
    camera.data.clip_end = 100.0
    camera.location = camera_location
    camera.rotation_mode = 'XYZ'
    camera.rotation_euler = (math.radians(90.0), 0.0, 0.0)   # from looking down -Z to looking along +Y, Z up
    scene.camera = camera
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x, scene.render.resolution_y = RENDER_SIZE
    scene.render.resolution_percentage = 100
    scene.render.pixel_aspect_x = scene.render.pixel_aspect_y = 1.0
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    shading = scene.display.shading
    shading.light = 'FLAT'
    shading.color_type = 'TEXTURE'
    shading.show_backface_culling = False
    shading.show_shadows = False
    shading.show_cavity = False
    shading.show_object_outline = False
    shading.background_type = 'VIEWPORT'
    shading.background_color = BACKGROUND
    scene.display.render_aa = '8'
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    say(f"render {os.path.basename(path)}: camera at {fmt(camera_location)} looking along +Y, "
        f"{CAMERA_FOV_DEGREES:g} degrees across, {RENDER_SIZE[0]}x{RENDER_SIZE[1]}, frame {scene.frame_current}")
    bpy.data.objects.remove(camera)


def main(out):
    renders = os.path.join(out, "renders")
    os.makedirs(renders, exist_ok=True)
    say(f"Blender {bpy.app.version_string}")

    make_box()
    export(os.path.join(out, "box_f.glb"))
    render(os.path.join(renders, "box_f.png"), BOX_CAMERA)

    make_tree()
    export(os.path.join(out, "tree.glb"))

    armature, strip, actions = make_strip()
    say_deformed(armature, strip, actions)
    stash_actions(armature, actions)
    export(os.path.join(out, "strip.glb"))
    for name, (action, last) in actions.items():
        pose(armature, action, last)
        render(os.path.join(renders, f"strip_{name}_f{last}.png"), STRIP_CAMERA)


if __name__ == "__main__":
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if len(arguments) != 1:
        raise SystemExit("usage: blender --background --factory-startup --python gltf_fixtures.py -- <out folder>")
    main(os.path.abspath(arguments[0]))
