"""Converts the "model" items of a convert-list.ps1 list inside Blender. Run by convert-list.ps1:

    blender --background --factory-startup --disable-autoexec --python models.py -- <list.json> <source> <media>

Each item is {"kind": "model", "in": <file under source>, "out": <.b3d under media>, "prefix": <texture folder written
into the model, e.g. media/character/>, "height": <metres, optional>, "scale": <factor, optional>, "turn": <degrees about the up axis, optional>, "image": <texture
file name, optional>, "actions": [<names>, optional]}.

The input is a .blend (opened without its scripts) or an .fbx, .obj, .glb, .gltf or .dae (imported). The model is one
mesh object, or one skinned mesh and its armature. A model with "actions" is written by export_b3d_anim.py (bones,
weights, one timeline of all the actions); one without by export_b3d.py (a static mesh, as it stands). "height" scales the model
to that height in its first pose; "image" renames the texture the model is painted with (the name written into the
file). A model with actions stands on y = 0. Prints one "B3D {...}" line per model.
"""

import json
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import export_b3d  # noqa: E402
import export_b3d_anim  # noqa: E402


def open_model(path):
    ext = os.path.splitext(path)[1].lower()
    if ext == ".blend":
        bpy.ops.wm.open_mainfile(filepath=path, load_ui=False, use_scripts=False)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=path)
    elif ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    elif ext == ".dae":
        bpy.ops.wm.collada_import(filepath=path)
    else:
        raise ValueError("cannot import " + path)


def convert(item, source, media):
    open_model(os.path.join(source, item["in"]))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    armatures = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    if len(meshes) != 1:
        raise ValueError("%s: expected one mesh, found %d" % (item["in"], len(meshes)))
    mesh = meshes[0]
    if item.get("image"):
        for material in mesh.data.materials:
            for node in (material.node_tree.nodes if material and material.node_tree else []):
                if node.type == "TEX_IMAGE" and node.image:
                    node.image.name = item["image"]
    out = os.path.join(media, item["out"])
    prefix = item.get("prefix", "")
    if "actions" in item:
        if len(armatures) != 1:
            raise ValueError("%s: expected one armature, found %d" % (item["in"], len(armatures)))
        arm = armatures[0]
        scale = float(item.get("scale", 1.0))
        summary = export_b3d_anim.export_animated(out, mesh, arm, item["actions"], prefix, scale, turn=float(item.get("turn", 0)),
                                                   height=item.get("height"))
    else:
        if armatures:
            raise ValueError(item["in"] + " has an armature but no actions were asked for")
        summary = export_b3d.export(out, [mesh], prefix)
    print("B3D", summary)


def main(argv):
    list_file, source, media = argv
    with open(list_file, encoding="utf-8") as f:
        items = json.load(f)["items"]
    for item in items:
        if item["kind"] == "model":
            convert(item, source, media)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
