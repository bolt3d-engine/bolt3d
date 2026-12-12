"""Builds the island demo's models (samples/blitz/island/media) from the downloaded assets, inside Blender.
Run by convert.ps1:

    blender --background --factory-startup --disable-autoexec --python island_assets.py -- \
        <source folder> <media folder> [--preview <folder>]

<source folder> is samples/blitz/island/source with its archives unpacked into unpacked/<name> (convert.ps1 does
that). Writes media/<work>/*.b3d (island-folders.json says which folder), the generated gold textures, and the boat's texture (packed in
its .blend) into <source>/unpacked/boat for convert.ps1 to scale. With --preview, a picture of each model is
rendered there (Workbench) for checking by eye. Prints one "B3D {...}" line per model.

Units: one Blitz3D unit is one metre. Each model stands on y = 0; palms, plants and weeds keep their own origin at
the foot of the stem, the others are centred on it. Texture names are written as media/<work>/<file>, which the
demo finds from its own folder.
"""

import json
import math
import os
import sys
import xml.etree.ElementTree as ElementTree

import bpy
import bmesh
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import export_b3d  # noqa: E402

with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "island-folders.json"), encoding="utf-8") as f:
    FOLDERS = {file: folder for folder, files in json.load(f).items() if folder != "_comment" for file in files}


def placed(file):
    """The file's path as the demo names it: media/<the folder of its work>/<file>."""
    return f"media/{FOLDERS[file]}/{file}"


class Build:
    def __init__(self, source, media, preview):
        self.source = source
        self.unpacked = os.path.join(source, "unpacked")
        self.media = media
        self.preview = preview

    def path(self, file):
        """Where the file goes, its folder made."""
        folder = os.path.join(self.media, FOLDERS[file])
        os.makedirs(folder, exist_ok=True)
        return os.path.join(folder, file)

    # ------------------------------------------------------------ helpers

    @staticmethod
    def reset():
        bpy.ops.wm.read_factory_settings(use_empty=True)

    @staticmethod
    def open_blend(path):
        bpy.ops.wm.open_mainfile(filepath=path, load_ui=False, use_scripts=False)
        if bpy.context.mode != "OBJECT":
            # barrel_5thgen.blend was saved with its second barrel in edit mode: its mesh lives in the edit data
            bpy.ops.object.mode_set(mode="OBJECT")

    @staticmethod
    def import_obj(path, up="Y", forward="NEGATIVE_Z"):
        before = set(bpy.data.objects)
        bpy.ops.wm.obj_import(filepath=path, up_axis=up, forward_axis=forward)
        return [o for o in bpy.data.objects if o not in before and o.type == "MESH"]

    @staticmethod
    def material(image_name, cut_out=False, tint=None):
        """A material whose Base Color is an image named image_name (the texture's file); a
        cut-out one also takes the image's alpha; a tint becomes the brush colour (b3d_rgb)."""
        mat = bpy.data.materials.new(os.path.splitext(image_name)[0])
        if tint is not None:
            mat["b3d_rgb"] = tint
        nodes = mat.node_tree.nodes
        bsdf = nodes["Principled BSDF"]
        image = bpy.data.images.get(image_name) or bpy.data.images.new(image_name, 1, 1)
        node = nodes.new("ShaderNodeTexImage")
        node.image = image
        mat.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        if cut_out:
            mat.node_tree.links.new(node.outputs["Alpha"], bsdf.inputs["Alpha"])
        return mat

    @staticmethod
    def paint(objects, mat):
        for o in objects:
            o.data.materials.clear()
            o.data.materials.append(mat)

    @staticmethod
    def bake_transform(objects, scale=1.0):
        """Applies each object's modifiers, shape keys and transform (and a scale about the origin) to a mesh of
        its own."""
        extra = Matrix.Scale(scale, 4)
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        for o in objects:
            mesh = bpy.data.meshes.new_from_object(o.evaluated_get(depsgraph))
            old = o.data
            o.shape_key_clear()
            o.modifiers.clear()
            o.data = mesh
            if old.users == 0:
                bpy.data.meshes.remove(old)
        for o in objects:
            o.data.transform(extra @ o.matrix_world)
            o.matrix_world = Matrix.Identity(4)
            o.data.update()

    @staticmethod
    def bounds(objects):
        points = [v.co for o in objects for v in o.data.vertices]
        lo = Vector((min(p.x for p in points), min(p.y for p in points), min(p.z for p in points)))
        hi = Vector((max(p.x for p in points), max(p.y for p in points), max(p.z for p in points)))
        return lo, hi

    def place(self, objects, centre):
        """Stands the objects on z = 0; centred on the origin in x and y when centre is set."""
        lo, hi = self.bounds(objects)
        shift = Vector((-(lo.x + hi.x) / 2 if centre else 0, -(lo.y + hi.y) / 2 if centre else 0, -lo.z))
        for o in objects:
            o.data.transform(Matrix.Translation(shift))
            o.data.update()

    def export(self, name, objects, scale=1.0, centre=True):
        self.bake_transform(objects, scale)
        self.place(objects, centre)
        if self.preview:
            self.render(name, objects)
        summary = export_b3d.export(self.path(name + ".b3d"), objects, placed)
        print("B3D", summary)
        return summary

    def render(self, name, objects):
        scene = bpy.context.scene
        for o in list(scene.objects):
            o.hide_render = o not in objects
        scene.render.engine = "BLENDER_WORKBENCH"
        scene.display.shading.light = "STUDIO"
        scene.display.shading.color_type = "TEXTURE"
        scene.render.resolution_x, scene.render.resolution_y = 480, 360
        scene.render.resolution_percentage = 100
        lo, hi = self.bounds(objects)
        middle = (lo + hi) / 2
        size = max((hi - lo).length, 0.01)
        cam = bpy.data.objects.new("preview camera", bpy.data.cameras.new("preview camera"))
        scene.collection.objects.link(cam)
        cam.location = middle + Vector((1.0, -1.3, 0.7)).normalized() * size * 1.6
        cam.rotation_euler = (middle - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.camera = cam
        scene.render.filepath = os.path.join(self.preview, name + ".png")
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(cam)

    # ------------------------------------------------------------ palms, plants, weeds (keep their origin)

    def palms_v3(self):
        folder = os.path.join(self.unpacked, "palm_v3")
        for kind in ("bend", "straight", "dual", "dual_bend", "trio"):
            self.reset()
            objs = self.import_obj(os.path.join(folder, "palm_%s.obj" % kind))
            self.paint(objs, self.material("palm_v3.png", cut_out=True))
            self.export("palm_v3_" + kind, objs, scale=0.04, centre=False)

    def palm_v2(self):
        self.reset()
        objs = self.import_obj(os.path.join(self.unpacked, "palm_v2_low", "palm_tree_lowpoly.obj"))
        self.paint(objs, self.material("palm_v2.png", cut_out=True))
        self.export("palm_v2", objs, scale=0.02, centre=False)

    def palms_kenney(self):
        folder = os.path.join(self.unpacked, "pirate_kit", "Models", "OBJ format")
        for kind in ("bend", "straight", "detailed-bend", "detailed-straight"):
            self.reset()
            objs = self.import_obj(os.path.join(folder, "palm-%s.obj" % kind))
            self.paint(objs, self.material("pirate_colormap.png"))
            self.export("palm_kenney_" + kind.replace("-", "_"), objs, scale=2.0, centre=False)

    def plants(self):
        self.reset()
        objs = self.import_obj(os.path.join(self.unpacked, "tropical_plant", "tropical_plant.obj"))
        self.paint(objs, self.material("tropical_plant.png", cut_out=True))
        self.export("tropical_plant", objs, scale=0.016, centre=False)
        for n in range(1, 6):
            self.reset()
            objs = self.import_obj(os.path.join(self.unpacked, "tropical_shrubs", "%02d" % n, "trop_shrub_%02d.obj" % n))
            self.paint(objs, self.material("shrub_%d.png" % n, cut_out=True))
            self.export("shrub_%d" % n, objs, scale=0.008, centre=False)

    def weeds(self):
        folder = os.path.join(self.unpacked, "tiny_weeds")
        files = [("01", "thistle", "thistle"), ("02", "tiny_weed_01", "weed_1"), ("03", "tiny_weed_2", "weed_2"),
                 ("04", "tiny_weed_03", "weed_3"), ("05", "tiny_weed_04", "weed_4")]
        for sub, obj_name, name in files:
            self.reset()
            objs = self.import_obj(os.path.join(folder, sub, obj_name + ".obj"))
            self.paint(objs, self.material(name + ".png", cut_out=True))
            self.export(name, objs, scale=0.004, centre=False)

    # ------------------------------------------------------------ props (centred)

    @staticmethod
    def read_collada_triangles(path):
        """The one <triangles> block of a simple COLLADA file (positions, normals ignored, one UV set), as Blender
        2.9 writes it: [(x, y, z)], [(a, b, c)], [uv per corner]. Refuses files with a DTD (entities)."""
        with open(path, "rb") as f:
            text = f.read()
        if b"<!DOCTYPE" in text or b"<!ENTITY" in text:
            raise ValueError(path + ": a DTD is not expected in this file")
        ns = {"c": "http://www.collada.org/2005/11/COLLADASchema"}
        root = ElementTree.fromstring(text)
        mesh = root.find(".//c:geometry/c:mesh", ns)
        arrays = {}
        for source in mesh.findall("c:source", ns):
            arrays["#" + source.get("id")] = [float(x) for x in source.find("c:float_array", ns).text.split()]
        position_source = mesh.find("c:vertices/c:input[@semantic='POSITION']", ns).get("source")
        tris = mesh.find("c:triangles", ns)
        inputs = {i.get("semantic"): (int(i.get("offset")), i.get("source")) for i in tris.findall("c:input", ns)}
        stride = max(o for o, _ in inputs.values()) + 1
        p = [int(x) for x in tris.find("c:p", ns).text.split()]
        pos = arrays[position_source]
        points = [tuple(pos[i:i + 3]) for i in range(0, len(pos), 3)]
        uv_offset, uv_source = inputs["TEXCOORD"]
        uvs = arrays[uv_source]
        faces, corner_uvs = [], []
        vertex_offset = inputs["VERTEX"][0]
        for t in range(0, len(p), stride * 3):
            corners = [p[t + k * stride:t + (k + 1) * stride] for k in range(3)]
            faces.append(tuple(c[vertex_offset] for c in corners))
            corner_uvs.extend((uvs[2 * c[uv_offset]], uvs[2 * c[uv_offset] + 1]) for c in corners)
        return points, faces, corner_uvs

    def log(self):
        self.reset()
        points, faces, corner_uvs = self.read_collada_triangles(os.path.join(self.unpacked, "dry_log", "dry_log.dae"))
        mesh = bpy.data.meshes.new("log")
        mesh.from_pydata(points, [], faces)
        uv = mesh.uv_layers.new(name="UVMap")
        for loop, value in enumerate(corner_uvs):
            uv.uv[loop].vector = value
        for poly in mesh.polygons:
            poly.use_smooth = True
        mesh.update()
        obj = bpy.data.objects.new("log", mesh)
        bpy.context.scene.collection.objects.link(obj)
        self.paint([obj], self.material("log.jpg"))
        lo, hi = self.bounds([obj])
        length = max(hi - lo)
        self.export("log", [obj], scale=2.2 / length)

    def torch(self):
        """A wooden torch made here: the downloaded "Torch" (torch.zip) turned out to be an electric torch (a
        flashlight), so it is not used. A tapered 8-sided handle and a wider head over its top, 0.62 m in all,
        both with the driftwood texture, the head darkened by its brush colour (charred)."""
        self.reset()
        bm = bmesh.new()
        uv = bm.loops.layers.uv.new("UVMap")
        self.ring_stack(bm, uv, [(0.0, 0.018), (0.45, 0.026)], 8, v_scale=2.0)
        head = self.ring_stack(bm, uv, [(0.43, 0.03), (0.47, 0.05), (0.58, 0.052), (0.62, 0.035)], 8, v_scale=2.0,
                               cap=True)
        mesh = bpy.data.meshes.new("torch")
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new("torch", mesh)
        bpy.context.scene.collection.objects.link(obj)
        mesh.materials.append(self.material("log.jpg"))
        mesh.materials.append(self.material("log.jpg", tint=(0.3, 0.22, 0.16)))
        for poly in mesh.polygons:
            poly.material_index = 1 if poly.index in head else 0
            poly.use_smooth = abs(poly.normal.z) < 0.9   # flat ends
        self.export("torch", [obj])

    @staticmethod
    def ring_stack(bm, uv, rings, sides, v_scale=1.0, cap=False):
        """Rings of (height, radius) around the z axis joined by quads, the first ring closed (and the last when
        cap is set), faces outward; returns the indices its faces get in the mesh."""
        first_face = len(bm.faces)
        loops = []
        for z, r in rings:
            loops.append([bm.verts.new((r * math.cos(2 * math.pi * k / sides), r * math.sin(2 * math.pi * k / sides), z))
                          for k in range(sides)])
        for a in range(len(rings) - 1):
            lower, upper = loops[a], loops[a + 1]
            for k in range(sides):
                k1 = (k + 1) % sides
                face = bm.faces.new((lower[k], lower[k1], upper[k1], upper[k]))
                for loop, u in zip(face.loops, (k, k + 1, k + 1, k)):
                    loop[uv].uv = (u / sides, loop.vert.co.z * v_scale)
        ends = [list(reversed(loops[0]))] + ([loops[-1]] if cap else [])
        for ring in ends:
            face = bm.faces.new(ring)
            for loop in face.loops:
                loop[uv].uv = (0.5 + loop.vert.co.x * 4, 0.5 + loop.vert.co.y * 4)
        return set(range(first_face, len(bm.faces)))

    def barrels(self):
        for obj_name, name in (("Cylinder.001", "barrel"), ("Cylinder.003", "barrel_2")):
            self.open_blend(os.path.join(self.source, "barrel_5thgen.blend"))
            keep = bpy.data.objects[obj_name]
            for o in list(bpy.data.objects):
                if o != keep:
                    bpy.data.objects.remove(o)
            self.paint([keep], self.material("barrel.jpg"))
            self.bake_transform([keep])
            lo, hi = self.bounds([keep])
            self.export(name, [keep], scale=0.9 / (hi.z - lo.z))

    def boat(self):
        """The Medieval Boat broken: a hole stove into one side and a seat plank gone; its oar as its own model."""
        self.open_blend(os.path.join(self.source, "medievalboatexport.blend"))
        image = bpy.data.images["WoodPlanksOld.jpg"]
        folder = os.path.join(self.unpacked, "boat")
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, "woodplanksold.jpg"), "wb") as f:
            f.write(image.packed_file.data)
        mat = self.material("boat_planks.jpg")
        body, division, paddle = bpy.data.objects["body"], bpy.data.objects["division"], bpy.data.objects["Paddle"]
        for o in list(bpy.data.objects):
            if o not in (body, division, paddle):
                bpy.data.objects.remove(o)
        self.paint([body, division, paddle], mat)
        self.bake_transform([body, division, paddle], scale=0.45)
        lo, hi = self.bounds([body])
        removed = self.break_hull(body, lo, hi)
        print("BOAT removed %d faces of the hull" % removed)
        self.export("boat_broken", [body, division], scale=1.0)
        bpy.data.objects.remove(body)
        bpy.data.objects.remove(division)
        self.keep_one_part(paddle)   # the boat's Paddle object holds both oars: one lies beside the wreck
        self.export("oar", [paddle], scale=1.0)

    @staticmethod
    def break_hull(obj, lo, hi):
        """Breaks planks out of the hull's +x side. The side is a row of full-height panels, each modelled twice
        (outside and inside, facing apart). The three panels nearest the middle are cut into three planks by two
        horizontal planes; then the lower two planks of the middle panel and the middle plank of its neighbours
        are deleted, both skins. Returns the number of faces deleted."""
        size = hi - lo
        mid_x = (lo.x + hi.x) / 2
        cuts = [lo.z + size.z * 0.36, lo.z + size.z * 0.64]
        bm = bmesh.new()
        bm.from_mesh(obj.data)

        def panels():   # +x side faces as tall as the hull, by their place along it
            found = {}
            for f in bm.faces:
                c = f.calc_center_median()
                zs = [v.co.z for v in f.verts]
                if c.x > mid_x and abs(f.normal.x) > 0.8 and max(zs) - min(zs) > size.z * 0.3:
                    found.setdefault(round(c.y, 3), []).append(f)
            return found

        rows = panels()
        middle = min(rows, key=lambda y: abs(y - (lo.y + size.y * 0.45)))
        order = sorted(rows)
        at = order.index(middle)
        chosen = order[at - 1:at + 2]
        faces = [f for y in chosen for f in rows[y]]
        for z in cuts:
            geom = list({v for f in faces for v in f.verts}) + list({e for f in faces for e in f.edges}) + faces
            result = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, z), plane_no=(0, 0, 1))
            faces = [g for g in result["geom"] if isinstance(g, bmesh.types.BMFace)]
        doomed = []
        for f in faces:
            c = f.calc_center_median()
            plank = 0 if c.z < cuts[0] else 1 if c.z < cuts[1] else 2
            panel = min(chosen, key=lambda y: abs(y - c.y))
            if plank == 1 or (panel == middle and plank == 0):
                doomed.append(f)
        bmesh.ops.delete(bm, geom=doomed, context="FACES")
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()
        return len(doomed)

    @staticmethod
    def keep_one_part(obj):
        """Keeps the connected part of the mesh lying furthest along +x; deletes the others."""
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        parts, seen = [], set()
        for start in bm.verts:
            if start.index in seen:
                continue
            part, stack = [], [start]
            seen.add(start.index)
            while stack:
                v = stack.pop()
                part.append(v)
                for e in v.link_edges:
                    w = e.other_vert(v)
                    if w.index not in seen:
                        seen.add(w.index)
                        stack.append(w)
            parts.append(part)
        keep = max(parts, key=lambda p: sum(v.co.x for v in p) / len(p))
        bmesh.ops.delete(bm, geom=[v for p in parts if p is not keep for v in p], context="VERTS")
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()

    def gold(self):
        """The coin pile's shape (its 2.5-era procedural coin textures did not survive into Blender 5: the texture
        slots are empty), mapped from above onto a gold coin texture generated here."""
        self.open_blend(os.path.join(self.source, "treasurepile.blend"))
        plane = bpy.data.objects["Plane"]
        for o in list(bpy.data.objects):
            if o != plane:
                bpy.data.objects.remove(o)
        self.bake_transform([plane])   # its subdivision surface applied
        mesh = plane.data
        for poly in mesh.polygons:
            poly.use_smooth = True
        lo, hi = self.bounds([plane])
        uv = mesh.uv_layers.new(name="UVMap")
        for loop in mesh.loops:
            co = mesh.vertices[loop.vertex_index].co
            uv.uv[loop.index].vector = ((co.x - lo.x) / (hi.x - lo.x) * 2, (co.y - lo.y) / (hi.y - lo.y) * 2)
        self.paint([plane], self.material("gold_coins.png"))
        self.coin_texture(self.path("gold_coins.png"), self.path("gold_coins_n.png"))
        self.export("gold_pile", [plane], scale=0.8 / max(hi.x - lo.x, hi.y - lo.y))

    @staticmethod
    def coin_texture(colour_path, normal_path, size=512, coins=900, seed=11):
        """A tiling 512 x 512 picture of a heap of overlapping gold coins (each a tilted disc with a raised rim
        and a raised middle, later ones on top) and its normal map (x right, y up)."""
        import numpy as np
        rng = np.random.default_rng(seed)
        height = np.zeros((size, size), np.float32)
        shade = np.full((size, size), 0.45, np.float32)
        for k in range(coins):
            cx, cy = rng.uniform(0, size, 2)
            radius = rng.uniform(12, 22)
            tilt = rng.uniform(0.5, 1.0)
            angle = rng.uniform(0, math.pi)
            reach = int(radius) + 1
            rows = (np.arange(int(cy) - reach, int(cy) + reach + 1)) % size   # a window around the coin, wrapped
            cols = (np.arange(int(cx) - reach, int(cx) + reach + 1)) % size
            dy = (np.arange(int(cy) - reach, int(cy) + reach + 1) - cy)[:, None]
            dx = (np.arange(int(cx) - reach, int(cx) + reach + 1) - cx)[None, :]
            u = dx * math.cos(angle) + dy * math.sin(angle)
            v = (-dx * math.sin(angle) + dy * math.cos(angle)) / tilt
            r = np.sqrt(u * u + v * v) / radius
            inside = r < 1.0
            profile = np.where(r > 0.82, 1.0, np.where(r < 0.35, 0.92, 0.85))
            window = np.ix_(rows, cols)
            height[window] = np.where(inside, 1.0 + k * 0.002 + 0.06 * profile, height[window])
            shade[window] = np.where(inside, rng.uniform(0.8, 1.05) * (0.85 + 0.15 * profile), shade[window])
        gold = np.array([0.93, 0.70, 0.22], np.float32)
        colour = np.clip(shade[..., None] * gold[None, None, :], 0, 1)
        gy, gx = np.gradient(height * 10.0)
        normal = np.dstack([-gx, gy, np.ones_like(gx)])   # rows run down the picture, y up: dy flips
        normal /= np.linalg.norm(normal, axis=2, keepdims=True)

        def save(path, rgb):
            image = bpy.data.images.new(os.path.basename(path) + ".out", size, size, alpha=False)
            rgba = np.dstack([rgb, np.ones((size, size), np.float32)])[::-1]   # Blender's rows run up
            image.pixels.foreach_set(rgba.astype(np.float32).ravel())
            image.filepath_raw = path
            image.file_format = "PNG"
            image.save()
            bpy.data.images.remove(image)

        save(colour_path, colour)
        save(normal_path, normal * 0.5 + 0.5)

    # ------------------------------------------------------------ rocks made here

    def rocks(self):
        """Five rocks: noise-displaced ico-spheres, squashed differently, decimated under 600 triangles, box-mapped
        for the rock texture (one repeat per 2 m)."""
        shapes = [(1.2, 1.0, 0.8), (1.6, 1.1, 0.6), (0.8, 0.7, 1.3), (1.0, 1.0, 1.0), (2.2, 1.4, 0.9)]
        for n, scale in enumerate(shapes, start=1):
            self.reset()
            obj = self.make_rock("rock_%d" % n, n, Vector(scale))
            self.paint([obj], self.material("rock_boulder.jpg"))
            self.export("rock_%d" % n, [obj])

    @staticmethod
    def make_rock(name, seed, scale):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
        offset = Vector((seed * 13.17, seed * 7.31, seed * 3.53))
        for v in bm.verts:
            d = v.co.normalized()
            r = 1.0 + 0.32 * noise.fractal(d * 1.4 + offset, 0.7, 2.0, 4) + 0.06 * noise.noise(d * 5.0 + offset)
            p = d * r
            v.co = Vector((p.x * scale.x, p.y * scale.y, max(p.z, -0.45) * scale.z))   # a flat-ish underside
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        decimate = obj.modifiers.new("decimate", "DECIMATE")
        decimate.ratio = 560 / len(mesh.polygons)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        reduced = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph))
        obj.modifiers.clear()
        obj.data = reduced
        bm = bmesh.new()
        bm.from_mesh(reduced)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        uv = bm.loops.layers.uv.new("UVMap")
        for face in bm.faces:
            axis = max(range(3), key=lambda i: abs(face.normal[i]))
            for loop in face.loops:
                co = loop.vert.co
                pair = (co.y, co.z) if axis == 0 else (co.x, co.z) if axis == 1 else (co.x, co.y)
                loop[uv].uv = (pair[0] * 0.5, pair[1] * 0.5)
            face.smooth = True
        bm.to_mesh(reduced)
        bm.free()
        reduced.update()
        return obj

    def all(self):
        self.palms_v3()
        self.palm_v2()
        self.palms_kenney()
        self.plants()
        self.weeds()
        self.log()
        self.torch()
        self.barrels()
        self.boat()
        self.gold()
        self.rocks()


def main(argv):
    import argparse
    parser = argparse.ArgumentParser(prog="island_assets.py")
    parser.add_argument("source")
    parser.add_argument("media")
    parser.add_argument("--preview", default="")
    parser.add_argument("--only", default="", help="one recipe, e.g. rocks")
    args = parser.parse_args(argv)
    build = Build(os.path.abspath(args.source), os.path.abspath(args.media), args.preview)
    if args.preview:
        os.makedirs(args.preview, exist_ok=True)
    if args.only:
        getattr(build, args.only)()
    else:
        build.all()


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
