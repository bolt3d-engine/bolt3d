"""Exports the exporter's test files (tests/Bolt.Tests/Scene/Loading/Exported): Blender's default cube and a
two-material box. Run without a .blend so the factory scene (with its default cube) is loaded:

    blender --background --factory-startup --disable-autoexec --python test_fixtures.py -- <out folder>
"""

import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import export_b3d  # noqa: E402


def two_material_box():
    """A 4 x 2 x 1 box spanning x 1..5, y 0..2, z 0..1 through its object transform (location and non-uniform
    scale); its top face is "red" with UVs (x - 1) / 4, y / 2 of each corner, the rest "checker" with an image
    named fixture_checker.png (the .b3d export writes only its name; export_obj saves it as a file for the .obj export)."""
    mesh = bpy.data.meshes.new("box")
    corners = [(x, y, z) for z in (-0.5, 0.5) for y in (-0.5, 0.5) for x in (-0.5, 0.5)]
    faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
    mesh.from_pydata(corners, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("box", mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = (3, 1, 0.5)
    obj.scale = (4, 2, 1)

    red = bpy.data.materials.new("red")
    red.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (1, 0, 0, 1)
    checker = bpy.data.materials.new("checker")
    image = bpy.data.images.new("fixture_checker.png", 4, 4)
    node = checker.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = image
    checker.node_tree.links.new(node.outputs["Color"], checker.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    mesh.materials.append(checker)
    mesh.materials.append(red)

    uv = mesh.uv_layers.new(name="UVMap")
    bpy.context.view_layer.update()
    world = obj.matrix_world
    for poly in mesh.polygons:
        top = poly.normal.z > 0.5
        poly.material_index = 1 if top else 0
        for loop in poly.loop_indices:
            p = world @ mesh.vertices[mesh.loops[loop].vertex_index].co
            uv.uv[loop].vector = ((p.x - 1) / 4, p.y / 2) if top else (0.0, 0.0)
    return obj


def mirrored_box():
    """The 4 x 2 x 1 box mirrored by its object's scale (-4, 2, 1) at (-3, 1, 0.5): it spans x -5..-1, y 0..2,
    z 0..1, and its faces must still face out (the exporter keeps the corner order for a mirroring matrix)."""
    mesh = bpy.data.meshes.new("mirrored")
    corners = [(x, y, z) for z in (-0.5, 0.5) for y in (-0.5, 0.5) for x in (-0.5, 0.5)]
    faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
    mesh.from_pydata(corners, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("mirrored", mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = (-3, 1, 0.5)
    obj.scale = (-4, 2, 1)
    return obj


def square_with_sliver():
    """A 1 x 1 square (two triangles) and a triangle whose corners lie on one line (no area): only the square's
    two triangles are exported."""
    mesh = bpy.data.meshes.new("sliver")
    mesh.from_pydata([(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0), (2, 0, 0)], [], [(0, 1, 2, 3), (0, 4, 1)])
    mesh.update()
    obj = bpy.data.objects.new("sliver", mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def main(out):
    cube = bpy.data.objects["Cube"]
    print("B3D", export_b3d.export(os.path.join(out, "cube.b3d"), [cube]))
    box = two_material_box()
    print("B3D", export_b3d.export(os.path.join(out, "two_materials.b3d"), [box]))
    print("B3D", export_b3d.export(os.path.join(out, "mirrored.b3d"), [mirrored_box()]))
    print("B3D", export_b3d.export(os.path.join(out, "degenerate.b3d"), [square_with_sliver()]))
    export_obj(out, box)


def export_obj(out, box):
    """Exports the two-material box a second time through Blender's own Wavefront exporter (default axes) with its
    checker image saved as a file, so the loader's .obj route can be compared with the .b3d one. Run last: it
    changes the selection and gives the image a file."""
    folder = os.path.join(out, "obj")
    os.makedirs(folder, exist_ok=True)
    image = bpy.data.images["fixture_checker.png"]
    image.pixels = [1.0 if (i // 4 + i % 4) % 2 == 0 else 0.2 for i in range(16) for _ in range(4)]
    image.filepath_raw = os.path.join(folder, "fixture_checker.png")
    image.file_format = "PNG"
    image.save()
    bpy.ops.object.select_all(action="DESELECT")
    box.select_set(True)
    bpy.context.view_layer.objects.active = box
    bpy.ops.wm.obj_export(filepath=os.path.join(folder, "two_materials.obj"), export_selected_objects=True)
    print("OBJ", folder)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1])
