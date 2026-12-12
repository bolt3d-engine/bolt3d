"""Write Blender meshes to a Blitz3D .b3d file (static meshes only).

Runs inside Blender (5.x). As a command:

    blender --background --factory-startup --disable-autoexec scene.blend \
        --python export_b3d.py -- out.b3d [--prefix media/wood/] [--objects A,B]

exports the mesh objects of the scene (or the ones named) as one mesh. As a module, call export().

What is written (what Bolt's LoaderB3d and Blitz3D's loader_b3d.cpp read):
  BB3D version 1
    TEXS  one entry per image used: name, flags, blend 2 (multiply), position 0,0, scale 1,1, rotation 0
    BRUS  one texture slot; one brush per material: name, colour, alpha, shininess 0, blend 1, effects
    NODE  one node named after the file, at the origin, scale 1, no rotation: every object's world transform is
          applied to its vertices
      MESH  master brush -1
        VRTS  flags 1 (normals), one set of 2 texture coordinates
        TRIS  one chunk per material (brush id, or -1 for faces without a material)

Axes: Blender is right-handed with Z up, Blitz3D left-handed with Y up. A Blender point (x, y, z) becomes
(x, z, y): x stays to the right, Blender's up becomes Blitz's up and Blender's +Y (away from the front view) becomes
Blitz's +Z (into the screen). Swapping two axes mirrors the mesh, so each triangle's corners are written in the
opposite order: a face whose corners run counter-clockwise seen from outside in Blender runs clockwise seen from
outside in Blitz3D, which is Blitz3D's front side ((v1-v0) x (v2-v0) points out, as CreateCube's faces).
Texture coordinates: Blender's v runs up from the bottom of the picture, Blitz3D's down from the top: v -> 1 - v.

Triangles without area (|(b-a) x (c-a)| under 1e-10 after the object's transform) are left out.

Materials: the texture is the Image Texture node feeding the Principled BSDF's Base Color (else the first Image
Texture node). The colour is the Base Color when nothing feeds it, else white; the alpha is the Principled
Alpha value. When the image's Alpha output feeds the Principled Alpha, the texture is a cut-out: texture flags
1+4+8 (colour, masked, mipmap) and brush effects 16 (both sides drawn); otherwise flags 1+8 and effects 0. The
custom properties b3d_texture_flags, b3d_fx and b3d_rgb (a colour that tints the texture) on a material override
these. A texture's name in the file is
the prefix followed by the image's name in lower case with spaces turned into underscores.
"""

import os
import struct
import sys

import bpy

TEX_COLOR, TEX_ALPHA, TEX_MASKED, TEX_MIPMAP = 1, 2, 4, 8
FX_TWO_SIDED = 16
DEGENERATE = 1e-10   # |(b-a) x (c-a)| (twice the area, in squared units) below which a triangle is left out


def to_blitz(v):
    """A Blender point or direction in Blitz3D's axes."""
    return (v[0], v[2], v[1])


class _Chunks:
    """Builds nested chunks: a four-letter tag and a little-endian size before the contents."""

    def __init__(self):
        self.data = bytearray()
        self._open = []

    def begin(self, tag):
        self.data += tag.encode("ascii")
        self._open.append(len(self.data))
        self.data += b"\0\0\0\0"

    def end(self):
        at = self._open.pop()
        struct.pack_into("<i", self.data, at, len(self.data) - at - 4)

    def ints(self, *values):
        self.data += struct.pack("<%di" % len(values), *values)

    def floats(self, *values):
        self.data += struct.pack("<%df" % len(values), *values)

    def string(self, s):
        self.data += s.encode("latin-1", "replace") + b"\0"


def texture_file_name(image, prefix=""):
    """The name written for an image: prefix + the image's name, lower case, spaces as underscores. The prefix may be
    a function that gives the whole name."""
    name = image.name.lower().replace(" ", "_")
    return prefix(name) if callable(prefix) else prefix + name


def _principled(material):
    if not material or not material.node_tree:
        return None
    for n in material.node_tree.nodes:
        if n.type == "BSDF_PRINCIPLED":
            return n
    return None


def _image_node(material):
    """The Image Texture node feeding Base Color, else the first one with an image."""
    if not material or not material.node_tree:
        return None
    bsdf = _principled(material)
    if bsdf is not None:
        base = bsdf.inputs["Base Color"]
        if base.is_linked and base.links[0].from_node.type == "TEX_IMAGE" and base.links[0].from_node.image:
            return base.links[0].from_node
    for n in material.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image:
            return n
    return None


def _alpha_from_texture(material, node):
    bsdf = _principled(material)
    if bsdf is None or node is None:
        return False
    alpha = bsdf.inputs["Alpha"]
    return alpha.is_linked and alpha.links[0].from_node == node


def _brush_of(material, prefix):
    """(name, (r, g, b, a), texture (name, flags) or None, effects) for one material slot."""
    if material is None:
        return None
    bsdf = _principled(material)
    node = _image_node(material)
    cut_out = _alpha_from_texture(material, node)
    if bsdf is not None:
        base = bsdf.inputs["Base Color"]
        rgb = (1.0, 1.0, 1.0) if base.is_linked else tuple(base.default_value[:3])
        alpha = 1.0 if bsdf.inputs["Alpha"].is_linked else float(bsdf.inputs["Alpha"].default_value)
    else:
        rgb, alpha = tuple(material.diffuse_color[:3]), float(material.diffuse_color[3])
    flags = TEX_COLOR | TEX_MIPMAP | (TEX_MASKED if cut_out else 0)
    fx = FX_TWO_SIDED if cut_out else 0
    flags = int(material.get("b3d_texture_flags", flags))
    fx = int(material.get("b3d_fx", fx))
    if "b3d_rgb" in material:
        rgb = tuple(float(c) for c in material["b3d_rgb"])
    texture = (texture_file_name(node.image, prefix), flags) if node is not None else None
    return (material.name, (rgb[0], rgb[1], rgb[2], alpha), texture, fx)


def collect(objects, prefix="", sources=None):
    """The vertices, triangles per brush, brushes and textures of the objects' evaluated meshes, in Blitz3D's
    axes. Returns a dict with vertices [(pos, normal, uv)], brushes [(name, rgba, texture index, fx)],
    textures [(name, flags)], triangles {brush index or -1: [(a, b, c)]}. When sources is a list, a corner is
    never shared by vertices of the mesh that differ in their index, and the mesh vertex index of each exported
    vertex is appended to it (export_b3d_anim.py needs it for the bone weights)."""
    for obj in objects:
        if obj.mode == "EDIT":
            obj.update_from_editmode()   # a file saved in edit mode: its mesh is in the edit data until then
    bpy.context.view_layer.update()   # meshes changed by a script since the last evaluation
    depsgraph = bpy.context.evaluated_depsgraph_get()
    vertices, index_of = [], {}
    textures, texture_index = [], {}
    brushes, brush_index = [], {}
    triangles = {}
    for obj in objects:
        if obj.type != "MESH":
            continue
        evaluated = obj.evaluated_get(depsgraph)   # modifiers and shape keys applied
        mesh = evaluated.to_mesh()
        try:
            matrix = obj.matrix_world.copy()
            normal_matrix = matrix.to_3x3().inverted_safe().transposed()
            mirrored = matrix.to_3x3().determinant() < 0
            mesh.calc_loop_triangles()
            corner_normals = mesh.corner_normals
            uv_layer = mesh.uv_layers.active
            slot_brush = []
            for slot in range(max(1, len(obj.material_slots))):
                material = obj.material_slots[slot].material if slot < len(obj.material_slots) else None
                brush = _brush_of(material, prefix)
                if brush is None:
                    slot_brush.append(-1)
                    continue
                key = (brush[0], brush[1], brush[2], brush[3])
                if key not in brush_index:
                    t = -1
                    if brush[2] is not None:
                        if brush[2] not in texture_index:
                            texture_index[brush[2]] = len(textures)
                            textures.append(brush[2])
                        t = texture_index[brush[2]]
                    brush_index[key] = len(brushes)
                    brushes.append((brush[0], brush[1], t, brush[3]))
                slot_brush.append(brush_index[key])
            for tri in mesh.loop_triangles:
                p0, p1, p2 = (matrix @ mesh.vertices[mesh.loops[loop].vertex_index].co for loop in tri.loops)
                if (p1 - p0).cross(p2 - p0).length < DEGENERATE:
                    continue   # no area: nothing to draw, and no facing
                corners = []
                for loop in tri.loops:
                    co = matrix @ mesh.vertices[mesh.loops[loop].vertex_index].co
                    n = (normal_matrix @ corner_normals[loop].vector).normalized()
                    uv = uv_layer.uv[loop].vector if uv_layer is not None else (0.0, 0.0)
                    key = (to_blitz(co), to_blitz(n), (uv[0], 1.0 - uv[1]))
                    key = tuple(tuple(float(c) for c in part) for part in key)
                    source = mesh.loops[loop].vertex_index
                    unique = key if sources is None else (key, source)
                    if unique not in index_of:
                        index_of[unique] = len(vertices)
                        vertices.append(key)
                        if sources is not None:
                            sources.append(source)
                    key = unique
                    corners.append(index_of[key])
                a, b, c = corners
                face = (a, b, c) if mirrored else (a, c, b)   # see the module notes on winding
                brush = slot_brush[tri.material_index] if tri.material_index < len(slot_brush) else -1
                triangles.setdefault(brush, []).append(face)
        finally:
            evaluated.to_mesh_clear()
    return {"vertices": vertices, "brushes": brushes, "textures": textures, "triangles": triangles}


def write(path, data, node_name):
    """Writes collect()'s result as a .b3d file."""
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
    w.string(node_name)
    w.floats(0, 0, 0, 1, 1, 1, 1, 0, 0, 0)
    w.begin("MESH")
    w.ints(-1)
    w.begin("VRTS")
    w.ints(1, 1, 2)
    for pos, normal, uv in data["vertices"]:
        w.floats(*pos, *normal, *uv)
    w.end()
    for brush in sorted(data["triangles"]):
        w.begin("TRIS")
        w.ints(brush)
        for face in data["triangles"][brush]:
            w.ints(*face)
        w.end()
    w.end()   # MESH
    w.end()   # NODE
    w.end()   # BB3D
    folder = os.path.dirname(os.path.abspath(path))
    os.makedirs(folder, exist_ok=True)
    with open(path, "wb") as f:
        f.write(w.data)


def export(path, objects=None, prefix=""):
    """Exports the objects (default: every mesh object of the scene) to path; returns a summary dict."""
    if objects is None:
        objects = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    data = collect(objects, prefix)
    if not data["vertices"]:
        raise ValueError("nothing to export to " + path)
    write(path, data, os.path.splitext(os.path.basename(path))[0])
    xs = [v[0][0] for v in data["vertices"]]
    ys = [v[0][1] for v in data["vertices"]]
    zs = [v[0][2] for v in data["vertices"]]
    return {
        "file": os.path.basename(path),
        "vertices": len(data["vertices"]),
        "triangles": sum(len(t) for t in data["triangles"].values()),
        "min": (min(xs), min(ys), min(zs)),
        "max": (max(xs), max(ys), max(zs)),
        "textures": [t[0] for t in data["textures"]],
        "bytes": os.path.getsize(path),
    }


def _main(argv):
    import argparse
    parser = argparse.ArgumentParser(prog="export_b3d.py", description="Export mesh objects to a .b3d file.")
    parser.add_argument("out")
    parser.add_argument("--prefix", default="", help="put before each texture name, e.g. media/wood/")
    parser.add_argument("--objects", default="", help="comma-separated object names (default: all meshes)")
    args = parser.parse_args(argv)
    objects = None
    if args.objects:
        objects = [bpy.data.objects[n] for n in args.objects.split(",")]
    summary = export(args.out, objects, args.prefix)
    print("B3D", summary)


if __name__ == "__main__":
    _main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
