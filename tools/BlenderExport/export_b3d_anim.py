"""Write one skinned mesh and its Blender actions to a Blitz3D .b3d file (bones, weights, keys).

Runs inside Blender (5.x); a module for convert-list.ps1's models.py, which calls export_animated().

What is written, on top of export_b3d.py's static file (what Bolt's LoaderB3d and Blitz3D's loader_b3d.cpp read):
  NODE  the mesh, at the origin, with its MESH, an ANIM chunk (flags 0, the number of frames, the frame rate) and
        one NODE per bone as its children, parents before children
    NODE  a bone: its rest transform relative to its parent bone; a BONE chunk (vertex index and weight pairs);
          a KEYS chunk (a key for every frame; rotation always, position and scale only when they change); the
          bone's children as NODE chunks

The actions are laid one after the other on one timeline (Blitz3D has no named sequences in a file: a program cuts
them out with ExtractAnimSeq). Frame numbers start at 0. An action whose last pose equals its first (a loop) leaves the
last pose out, so a loop runs without a doubled frame; each action is sampled evenly over its length in frames.

Axes and units as export_b3d.py: Blender (x, y, z) is Blitz3D's (x, z, y). A transform M of Blender becomes
S M S, S the swap of y and z (a reflection, so a rotation stays a rotation). Blitz3D's quaternion q is the rotation
matrix of the standard quaternion conj(q) (its matrix is the transpose of the usual one), so the file gets
(w, -x, -y, -z) of the standard quaternion of the converted matrix. The model stands on y = 0 in its rest pose
(its object is moved up) in the first action's first pose, which is also the pose the file's nodes and mesh are in, is scaled by `scale` (and then to `height` metres if that is given) and turned by `turn` degrees about the up axis (a Blender model
faces -Y, which is -Z in Blitz3D: turn 180 makes it face +Z, the way MoveEntity goes).
"""

import math
import os

import bpy
from mathutils import Matrix, Vector

import export_b3d
from export_b3d import _Chunks

SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
SAME = 1e-4   # a position (metres), a scale or a quaternion component that moves less than this is constant


def blitz_matrix(m):
    return SWAP @ m @ SWAP


def parts(m):
    """(position, scale, (w, x, y, z)) of a Blender matrix as Blitz3D's node values."""
    b = blitz_matrix(m)
    loc, rot, scale = b.decompose()
    return tuple(loc), tuple(scale), (rot.w, -rot.x, -rot.y, -rot.z)


def pick_actions(names):
    chosen = []
    for name in names:
        action = bpy.data.actions.get(name)
        if action is None:
            raise ValueError("no action " + name)
        chosen.append(action)
    return chosen


def extent(mesh_obj):
    """The lowest and highest z of the evaluated mesh in the world."""
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    evaluated = mesh_obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    try:
        zs = [(evaluated.matrix_world @ v.co).z for v in mesh.vertices]
    finally:
        evaluated.to_mesh_clear()
    return min(zs), max(zs)


def bone_order(armature):
    """Bones parents first, each followed by its own children (the order the loader numbers them in)."""
    order = []

    def visit(bone):
        order.append(bone)
        for child in bone.children:
            visit(child)

    for bone in armature.data.bones:
        if bone.parent is None:
            visit(bone)
    return order


def sample_action(armature, action, bones, scene):
    """The world matrix of every bone, per sampled frame: [frame][bone name]; and the number of frames."""
    animation = armature.animation_data_create()
    animation.action = action
    if hasattr(animation, "action_slot") and action.slots:
        animation.action_slot = action.slots[0]
    end = float(action.frame_range[1])
    start = float(action.frame_range[0])
    length = end - start

    def pose_at(t):
        whole = math.floor(t)
        scene.frame_set(whole, subframe=t - whole)
        bpy.context.view_layer.update()
        evaluated = armature.evaluated_get(bpy.context.evaluated_depsgraph_get())
        return {b.name: evaluated.matrix_world @ evaluated.pose.bones[b.name].matrix for b in bones}

    first, last = pose_at(start), pose_at(end)
    loops = all(
        (first[n].translation - last[n].translation).length < 1e-3
        and all(abs(first[n][r][c] - last[n][r][c]) < 1e-3 for r in range(3) for c in range(3))
        for n in first)
    count = max(1, round(length)) if loops else max(2, round(length) + 1)
    step = length / count if loops else length / (count - 1)
    return [pose_at(start + i * step) for i in range(count)], loops


def export_animated(path, mesh_obj, armature, action_names, prefix, scale=1.0, fps=24.0, turn=0.0, height=None):
    """Exports mesh_obj (skinned to armature) with the named actions. Returns a summary dict including
    "sequences": [(action name, first frame, last frame, looped)]."""
    scene = bpy.context.scene
    actions = pick_actions(action_names)
    # the bind pose is the first action's first frame, so the model loaded without Animate already stands in it
    # (a rest pose made for rigging is often a T pose, and may face another way)
    armature.data.pose_position = "POSE"
    animation = armature.animation_data_create()
    animation.action = actions[0]
    if hasattr(animation, "action_slot") and actions[0].slots:
        animation.action_slot = actions[0].slots[0]
    armature.scale = tuple(c * scale for c in armature.scale)
    armature.rotation_euler.z += math.radians(turn)   # about the up axis, so a model made to face -Y faces +Z
    scene.frame_set(int(actions[0].frame_range[0]))
    bpy.context.view_layer.update()
    if height is not None:   # the height of the model in that pose, in metres
        low, high = extent(mesh_obj)
        armature.scale = tuple(c * height / (high - low) for c in armature.scale)
        bpy.context.view_layer.update()
    armature.location.z -= extent(mesh_obj)[0]   # after the scale: the shift is in metres
    bpy.context.view_layer.update()

    sources = []
    data = export_b3d.collect([mesh_obj], prefix, sources)
    vertices = data["vertices"]
    if len(sources) != len(vertices):
        raise ValueError("vertex sources")

    bones = bone_order(armature)
    names = {b.name: i for i, b in enumerate(bones)}
    group_bone = {g.index: names[g.name] for g in mesh_obj.vertex_groups if g.name in names}
    weights = [[] for _ in bones]
    for exported, source in enumerate(sources):
        for g in mesh_obj.data.vertices[source].groups:
            if g.group in group_bone and g.weight > 0:
                weights[group_bone[g.group]].append((exported, g.weight))

    # bind transforms (world, then relative to the parent bone)
    posed = armature.evaluated_get(bpy.context.evaluated_depsgraph_get())
    rest_world = {b.name: posed.matrix_world @ posed.pose.bones[b.name].matrix for b in bones}
    rest_local = {}
    for b in bones:
        w = rest_world[b.name]
        rest_local[b.name] = rest_world[b.parent.name].inverted() @ w if b.parent else w

    # the actions, laid one after the other
    timeline = []   # per frame: {bone name: world matrix}
    sequences = []
    for action in actions:
        poses, loops = sample_action(armature, action, bones, scene)
        sequences.append((action.name, len(timeline), len(timeline) + len(poses) - 1, loops))
        timeline.extend(poses)
    armature.animation_data.action = None

    keys = {}
    for b in bones:
        frames = []
        for poses in timeline:
            w = poses[b.name]
            local = poses[b.parent.name].inverted() @ w if b.parent else w
            frames.append(parts(local))
        moves_p = any((Vector(f[0]) - Vector(frames[0][0])).length > SAME for f in frames)
        moves_s = any((Vector(f[1]) - Vector(frames[0][1])).length > SAME for f in frames)
        keys[b.name] = (frames, moves_p, moves_s)

    w = _Chunks()
    w.begin("BB3D")
    w.ints(1)
    if data["textures"]:
        w.begin("TEXS")
        for name, flags in data["textures"]:
            w.string(name)
            w.ints(flags, 2)
            w.floats(0, 0, 1, 1, 0)
        w.end()
    if data["brushes"]:
        w.begin("BRUS")
        w.ints(1)
        for name, rgba, texture, fx in data["brushes"]:
            w.string(name)
            w.floats(*rgba)
            w.floats(0.0)
            w.ints(1, fx, texture)
        w.end()
    w.begin("NODE")
    w.string(os.path.splitext(os.path.basename(path))[0])
    w.floats(0, 0, 0, 1, 1, 1, 1, 0, 0, 0)
    w.begin("MESH")
    w.ints(-1)
    w.begin("VRTS")
    w.ints(1, 1, 2)
    for pos, normal, uv in vertices:
        w.floats(*pos, *normal, *uv)
    w.end()
    for brush in sorted(data["triangles"]):
        w.begin("TRIS")
        w.ints(brush)
        for face in data["triangles"][brush]:
            w.ints(*face)
        w.end()
    w.end()   # MESH
    w.begin("ANIM")
    w.ints(0, len(timeline))
    w.floats(float(fps))
    w.end()

    def write_bone(bone):
        pos, scl, rot = parts(rest_local[bone.name])
        w.begin("NODE")
        w.string(bone.name)
        w.floats(*pos, *scl, *rot)
        w.begin("BONE")
        for vertex, weight in weights[names[bone.name]]:
            w.ints(vertex)
            w.floats(weight)
        w.end()
        frames, moves_p, moves_s = keys[bone.name]
        w.begin("KEYS")
        w.ints((1 if moves_p else 0) | (2 if moves_s else 0) | 4)
        for frame, (p, s, r) in enumerate(frames):
            w.ints(frame)
            if moves_p:
                w.floats(*p)
            if moves_s:
                w.floats(*s)
            w.floats(*r)
        w.end()
        for child in bone.children:
            write_bone(child)
        w.end()

    for bone in bones:
        if bone.parent is None:
            write_bone(bone)
    w.end()   # NODE
    w.end()   # BB3D
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as f:
        f.write(w.data)
    ys = [v[0][1] for v in vertices]
    return {
        "file": os.path.basename(path),
        "vertices": len(vertices),
        "triangles": sum(len(t) for t in data["triangles"].values()),
        "bones": len(bones),
        "frames": len(timeline),
        "height": max(ys) - min(ys),
        "min_y": min(ys),
        "sequences": sequences,
        "textures": [t[0] for t in data["textures"]],
        "bytes": os.path.getsize(path),
    }
