# Blender export (.b3d) and the island assets

Scripts that run inside [Blender](https://www.blender.org/) to write Blitz3D `.b3d` models, and the script that
turns the island demo's downloaded assets into `samples/blitz/island/media`. Blender, ffmpeg and 7-Zip are not
part of the repository; the scripts were written against Blender 5.3.0 (portable Windows x64 zip).

| File | What it does |
|---|---|
| `export_b3d.py` | The exporter: Blender meshes to one static `.b3d` (a command or a module). |
| `island_assets.py` | Builds the island's models from the downloads (imports, scales, the broken boat, the torch, the gold texture) and exports them with `export_b3d.py`. |
| `test_fixtures.py` | Exports the exporter's test files: Blender's default cube and a two-material box. |
| `gltf_fixtures.py` | Makes the glTF loader's independent test files with Blender's own glTF exporter (a box with an F on its front, a small tree, a skinned strip with two actions), renders Blender's pictures of them and prints the facts the tests assert. Written against Blender 5.0. |
| `convert.ps1` | The whole conversion: unpack, Blender, textures, sky, sounds. |
| `convert-list.ps1`, `examples-media.json` | A general form of it: converts a list of unpacked sources (sounds, pictures, models) into the media folders of the examples. |
| `island-folders.json` | Which folder of `samples/blitz/island/media` each file of the island goes into, one for each work. |
| `models.py`, `export_b3d_anim.py` | The list's models inside Blender; the second writes a skinned mesh with its bones, weights and keys (all actions of the armature on one timeline) for `convert-list.ps1`. |

Always run Blender headless, with factory settings and without the Python a `.blend` file may carry:

```
blender --background --factory-startup --disable-autoexec [file.blend] --python <script> -- <arguments>
```

## The exporter

```
blender --background --factory-startup --disable-autoexec scene.blend --python export_b3d.py -- out.b3d --prefix media/wood/
```

exports every mesh object of the scene as one mesh (`--objects A,B` picks some). The file holds `BB3D` (version
1), `TEXS`, `BRUS`, one `NODE` at the origin, its `MESH` (master brush -1), `VRTS` (normals, one set of two texture
coordinates) and one `TRIS` per material; this is what Bolt's `LoaderB3d` and Blitz3D's `loader_b3d.cpp` read.
Each object's modifiers and transform are applied to its vertices.

- **Axes.** Blender is right-handed with Z up; Blitz3D left-handed with Y up. Blender (x, y, z) is written as
  (x, z, y), and each triangle's corners in the opposite order, so faces keep facing out ((v1-v0) x (v2-v0) points
  away from the solid, as Blitz3D's `CreateCube`). Texture v is flipped (v -> 1 - v).
- **Materials.** The texture is the Image Texture node feeding the Principled BSDF's Base Color; its name in the
  file is `--prefix` plus the image's name, in lower case with spaces as underscores. Colour: Base Color when nothing feeds it, else white.
  An image whose Alpha output feeds the BSDF's Alpha is a cut-out: texture flags 1+4+8 (colour, masked, mipmap)
  and brush effects 16 (both sides drawn); otherwise flags 1+8. Material custom properties `b3d_texture_flags`,
  `b3d_fx` and `b3d_rgb` override these.
- No animation, bones, vertex colours or second UV set.

Tests: `tests/Bolt.Tests/Scene/Loading/BlenderExportTests.cs` loads the committed test files in `Exported/`
(remake them with `convert.ps1 -Fixtures`) and every model in `samples/blitz/island/media`.

## The glTF test files

```
blender --background --factory-startup --disable-autoexec --python gltf_fixtures.py -- <out folder>
```

writes `box_f.glb`, `tree.glb`, `strip.glb` and `renders/*.png` into the folder. Copy the `.glb` files to
`tests/Bolt.Tests/Scene/Loading/Exported/`, the lines the script prints after `FACT` to `gltf_fixtures.txt` there
(the expected numbers of `GltfBlenderExportTests.cs` are those, converted), and the renders to
`docs/reports/pictures/gltf/`. Two runs give the same files byte for byte. The pictures of
`tests/Bolt.SmokeTests/Scene/GltfSmokeTests.cs` are taken from where the script puts Blender's camera.

## The island conversion

The downloads (see `docs/reports/m5-island-assets.md`) go into `samples/blitz/island/source/`, which git ignores.
Then:

```
powershell -File tools/BlenderExport/convert.ps1 -Blender <path to blender.exe> [-Preview <folder>]
```

It unpacks each archive into `source/unpacked/<name>`, writes every file into the folder of its work (`media/<work>`,
from `island-folders.json`), replacing only the files it writes, and prints the sizes. The textures and height map that
`tools/IslandMedia/make_island_media.py` draws have folders of their own; run that script only to remake them. `-Preview` renders a picture of each model in Blender for checking by eye.
What was taken from where, and what was changed, is in `samples/blitz/island/CREDITS.md`.

Conventions of the result: one Blitz3D unit is one metre; each model stands on y = 0 (palms and plants keep the
foot of their stem at the origin, other models are centred); texture names in the models are
`media/<work>/<file>`, found from the demo's own folder; normal maps end in `_n`; cut-out (foliage) textures are
PNG with black colour wherever alpha is below one half, so either the masked flag (4) or the alpha flag (2) works.

If the portable Blender refuses to start with "side-by-side configuration is incorrect" (Windows could not find
its private `blender.crt` assembly), a copy of the whole Blender folder elsewhere started normally on the machine
this was made on.
