# Milestone 5: free assets for the tropical island demo

Status: approved by the owner 2026-12-04 (rocks made in Blender, CC-BY items credited, rum bottle from primitives so `glasses.blend` was not fetched). 38 files downloaded to `samples/blitz/island/source/` (git-ignored); Blender 5.3.0 unpacked outside the repository, checksum matched.
Researched 2026-12-04 by reading the asset pages on opengameart.org (OGA) in a browser. Sizes are exactly as each page shows them (OGA writes "Mb" and "Kb").

## Summary

- **First choices: 39 files from 27 OGA pages, about 101 MB to download** (budget: about 150 MB). After cutting textures down to 1024 pixels or less and dropping unused pieces from the packs, about 40 MB should be reachable, but that is not checked: nothing was downloaded.
- **Licences involved:** CC0 (most items), CC-BY 3.0 (Keith333 textures, Wind Loop, Stream Sounds) and CC-BY 4.0 (CorgiCabal noise). No GPL, CC-BY-SA or OGA-BY item is listed. Where a page offers several licences, the table says which allowed one we would use.
- **CC-BY items need a credits line in the demo** (see "Credits we would owe" at the end).
- **Formats:** many Yughues packs are `.7z` archives and their pages do not say which model formats are inside. Each table marks this as "formats not stated". Several sounds are FLAC, which we would convert to OGG or WAV.
- **What I could not find (details in "Not found / gaps"):**
  - No usable 3D seaweed. Make it in the demo from alpha-textured quads (strips), using a leaf texture from the palm or plant packs.
  - No *broken* rowboat. Use an intact low-poly rowboat and break it in Blender: delete some planks and tilt it in the sand.
  - No *wet* rock texture under an allowed licence at a reasonable size. Use the ordinary rock texture and make it look wet in the shader (darker, more specular), or take the CC-BY stone wall fallback (25 MB).
  - No seamless *surf loop*. Use single wave recordings (CC0) played at random intervals over a quiet bed.
  - No true *underwater ambience* sound effect. Use the CC0 bubble loops. The only long seamless underwater loop is music (32.2 MB).
- **Owner decisions:**
  1. Art style. The Yughues plants and palms are textured and realistic-looking. The Kenney kits (rocks, spare boats, barrels) are flat-coloured and cartoonish. Realistic Yughues rocks cost 77.7 MB, which breaks the budget. Choose between Kenney rocks, or rocks made in Blender from the rock texture.
  2. Whether the CC-BY items are acceptable (attribution in the demo's credits). Every CC-BY item has a CC0 fallback except the Keith333 sand, bark and water textures.
  3. Rum bottle. The CC0 pack has wine and whiskey bottles with labels (`.blend`, 4.6 MB). Accept it, or take the CC-BY wine bottle, or model the bottle from primitives in the demo.
- **Blender:** current stable is 5.3.0 (10 Nov 2026). The portable Windows x64 zip is 425,299,259 bytes (about 406 MB), from download.blender.org.
- **Access notes:** opengameart.org blocks plain automated fetching (HTTP 403), but it opened normally in the browser, so every OGA licence and size below was read from the page itself. The www.blender.org pages showed a Cloudflare "Just a moment" check, which I did not try to get past. The Blender facts come from Blender's own download index, download.blender.org.

---

## 1. Cave

| Need | Choice | Title and page | Author (attribution text asked for) | Licence shown → we use | File(s) to download, size as shown | Formats | Notes |
|---|---|---|---|---|---|---|---|
| Rock walls | First | Seamless terrain and concrete textures — https://opengameart.org/content/seamless-terrain-and-concrete-textures | Calinou (none asked) | CC0 → CC0 | `rock.zip` 12.8 Mb (the page also has ground.zip 34.6 Mb and concrete-and-dirt.zip 33.8 Mb, which we skip) | PNG | Normal maps included, with a parallax map in the normal map's alpha. Page does not say how many textures or what sizes are in rock.zip. |
| Rock walls | Fallback | Gravel and Small Rocks Batch of 13 — https://opengameart.org/content/gravel-and-small-rocks-batch-of-13-seamless-textures-with-normalmaps | Keith333 (no text given; credit Keith333) | CC-BY 3.0 → CC-BY 3.0 | `GreyRocks_S.jpg` 590.9 Kb, `GreyRocks_N.jpg` 630.4 Kb | JPG | Photo-based, seamless, with a generated normal map (_S colour, _N normal). |
| Wet rock / wet stones | First | Same Keith333 page as above | Keith333 | CC-BY 3.0 → CC-BY 3.0 | `PlainRocks_S.jpg` 859.4 Kb, `PlainRocks_N.jpg` 821.8 Kb | JPG | For the wet stones on the cave floor. Not labelled "wet": the wet look comes from the shader. |
| Wet rock | Fallback | Stone wall — https://opengameart.org/content/stone-wall-1 | wovado (none asked) | CC-BY 4.0, CC-BY 3.0, CC-BY-SA 4.0, CC-BY-SA 3.0, GPL 3.0, GPL 2.0 → CC-BY 4.0 | `stone_wall02 - diffuse_map.png` 7.8 Mb, `stone_wall02 - normal_map.png` 9.9 Mb (also specularity 4.1 Mb and height 2.8 Mb, optional) | PNG | Tagged "wet" and "dungeon". Large: 17.7 Mb for colour and normal alone. Hand-made wall, not natural rock. |
| Dark water | First | Water - Batch of 15 Seamless Textures with normalmaps — https://opengameart.org/content/water-batch-of-15-seamless-textures-with-normalmaps | Keith333 (credit Keith333) | CC-BY 3.0 → CC-BY 3.0 | `GreenCalm_S.jpg` 299.7 Kb, `GreenCalm_N.jpg` 695.8 Kb | JPG | Calm water surface for the cave pool. Same page also serves the sea water (section 6). |
| Wooden torch | First | Torch — https://opengameart.org/content/torch | jpsweber (none asked) | CC0 → CC0 | `torch.zip` 88 Kb | not stated | "Low-Poly torch". No triangle count or texture info on the page. The flame is ours (sprite). **After download (task K2): it turned out to be an electric torch (a flashlight), so it is not used; a wooden torch was made in Blender instead (`tools/BlenderExport/island_assets.py`, `media/models/torch.b3d`).** |
| Wooden torch | Fallback | 3D torch — https://opengameart.org/content/3d-torch | inog (credit appreciated, not required) | CC0 → CC0 | `torch.zip` 139.2 Kb | .blend and .fbx inside the zip (page says so) | Separate wood and coal materials; author says the materials are unfinished, so we texture it ourselves. |
| Gold coins / treasure | First | Pile of coins w/ procedural node material (Blender 2.5) — https://opengameart.org/content/pile-coins-w-procedural-node-material-blender-25 | bart (none asked) | CC0 → CC0 | `treasurepile.blend` 673 Kb | .blend | The look is a Blender procedural material, so the colour must be baked to a texture in Blender. Author says it is not perfect close up. Triangle count not shown. |
| Gold coins / treasure | Fallback | Treasure Pack — https://opengameart.org/content/treasure-pack | mehrasaur (none asked) | CC0 → CC0 | `treasure_pack.zip` 7.7 Mb | .blend, .obj (+.mtl), .fbx (page says so) | 6 chests, 11 coins, gems, crown, gold brick, 5 ruin stones. "Clay models (no mat/uv)": we would add materials. Pile has to be assembled from single coins. |
| Wooden barrel | First | CC0 lower poly barrel — https://opengameart.org/content/cc0-lower-poly-barrel | Starry Skydancer (notice: "Starry Skydancer") | CC0 → CC0 | `barrel_5thgen.blend` 926.4 Kb, `barrel_diffuse.png` 932 Kb, `barrel_normal.png` 827.6 Kb | .blend, PNG | Has a normal map. PS1/N64-style low poly. The page says the texture comes from the OGA page "LowPoly Barrel", which I did not open. |
| Wooden barrel | Fallback | Barrel 3D - Hand Painted Low Poly — https://opengameart.org/content/barrel-3d-hand-painted-low-poly | SandmanZA (notice: "Created by 858Games.com"; link back appreciated, not needed) | CC0 → CC0 | `barrel.zip` 5.9 Mb | .blend, PNG, GIMP .xcf (page says so) | Hand-painted diffuse only, no normal map. The text also says "not for reselling", which goes beyond CC0. Harmless for a free demo. |
| Glass (rum) bottle | First | Cups and bottles little pack — https://opengameart.org/content/cups-and-bottles-little-pack | DREAM_SEARCH_REPEAT (none asked) | CC0 → CC0 | `glasses.blend` 4.6 Mb | .blend (Blender 3.3.1) | Wine, whiskey and champagne bottles plus glasses. Bottle colours are shaders (re-colour to dark rum brown and bake). Labels come from public-domain pictures. |
| Glass (rum) bottle | Fallback | Dinnerware — https://opengameart.org/content/dinnerware | Clint Bellanger (no text given; credit Clint Bellanger) | CC-BY 3.0 → CC-BY 3.0 | `dinnerware.zip` 269.4 Kb | format not stated | Includes a wine bottle with procedural dark-glass and cork materials (needs a texture from us). 256x256 textures for the other items. |

## 2. Palm forest along the brook

| Need | Choice | Title and page | Author (attribution text) | Licence shown → we use | File(s), size as shown | Formats | Notes |
|---|---|---|---|---|---|---|---|
| Palm trees (kind 1) | First | Free palm treeZ v3 — https://opengameart.org/content/free-palm-treez-v3 | Yughues (none asked) | CC0 → CC0 | `PACK V3.7z` 19.7 Mb | formats not stated (.7z archive) | 5 palm trees (one model, bent and duplicated) with one texture. Author says the texture is much better than his v2. Triangle count and texture size not shown. Part of the OGA collection "Lost Tropical Island". |
| Palm trees (kind 2) | First | Palm tree v2 low poly edition — https://opengameart.org/content/palm-tree-v2-low-poly-edition | Julius, with Yughues (none asked) | CC0 → CC0 | `palm_tree_v2_lowpolyedition.zip` 1.4 Mb | not stated | 451 polygons (down from 1032). Textures scaled to 512x512. |
| Palm trees (kind 3) | First | Pirate Kit — https://opengameart.org/content/pirate-kit | Kenney (credit "Kenney.nl", not mandatory) | CC0 → CC0 | `kenney_pirate-kit_2.1.zip` 3.2 Mb | separate FBX, OBJ and glTF (page says so) | Preview shows 4 stylised palms, rocks, sand patches, 2 small rowboats, barrels, cannons, docks, ships and a wrecked ship. Flat-coloured cartoon style. Also listed as first choice for rocks (below). |
| Palm trees | Fallback | Palm tree v2 — https://opengameart.org/content/palm-tree-v2 | Yughues (none asked) | CC0 → CC0 | `palm_tree_v2.7z` 3 Mb | not stated | The full version of kind 2: 1032 polygons, 1024 textures. |
| Tropical weeds / ferns / grass clumps | First | Tropical shrubs — https://opengameart.org/content/tropical-shrubs | Yughues (none asked) | CC0 → CC0 | `tropical shrubs.7z` 4.6 Mb | not stated | Tagged plants, flower, tropical, shrubs. Contents only shown in a YouTube video (not opened). |
| Tropical weeds / ferns | First | Tropical plant 02 — https://opengameart.org/content/tropical-plant-02-0 | Yughues (none asked) | CC0 → CC0 | `tropical plant.7z` 5.1 Mb | not stated | Tagged exotic, tropical, plant. In the "Lost Tropical Island" collection. |
| Grass clumps / small weeds | First | Tiny weeds — https://opengameart.org/content/tiny-weeds | Yughues (none asked) | CC0 → CC0 | `tiny weeds.7z` 3.7 Mb | not stated | Tagged weed, thistle, plant. |
| Weeds / ferns | Fallback | Tiny weeds 2 — https://opengameart.org/content/tiny-weeds-2 | Yughues (none asked) | CC0 → CC0 | `tiny weeds 2.7z` 5.6 Mb | not stated | — |
| Weeds / ferns | Fallback | Free Palm Plant — https://opengameart.org/content/free-palm-plant | Yughues ("CC-BY but it's not a big deal if you forget to credit me") | CC-BY 4.0, CC-BY 3.0 → CC-BY 4.0 | `palm_plant.7z` 1.1 Mb (also `free_palm_plant.7z` 2.6 Mb, "complete redux") | not stated | Banana-like palm plant. |
| Rocks | First | Pirate Kit (same file as palm kind 3, no extra download) | Kenney | CC0 → CC0 | (already counted) | FBX / OBJ / glTF | Stylised rocks; see owner decision 1. |
| Rocks | Fallback | Nature Kit — https://opengameart.org/content/nature-kit | Kenney (credit "Kenney.nl", not mandatory) | CC0 → CC0 | `Nature Kit (2.1).zip` 10.5 Mb | formats not stated on the page | 330+ low-poly objects: trees, rocks, stones, plants, a canoe. Tagged "palm". Same cartoon style. |
| Rocks (realistic) | Not recommended (size) | Rocks — https://opengameart.org/content/rocks-0 | Yughues (none asked) | CC0 → CC0 | `rocks.7z` 77.7 Mb | not stated | Would match the Yughues plants, but alone it is half the budget. |
| Driftwood | First | Dry log — https://opengameart.org/content/dry-log | carlosjorgereis (none asked) | CC0 → CC0 | `dry_log.7z` 2.8 Mb | not stated | "Wood log". Bleach the texture for a driftwood look. |
| Driftwood | Fallback | Low poly wood log — https://opengameart.org/content/low-poly-wood-log | 8tibGames / Nicat Quliyev (notice "CC-0") | CC0 → CC0 | `Low Poly Wood Log.7z` 291.8 Kb | not stated | Low poly, UV-textured. |

## 3. Beach and shallows

| Need | Choice | Title and page | Author (attribution text) | Licence shown → we use | File(s), size as shown | Formats | Notes |
|---|---|---|---|---|---|---|---|
| Sand | First | Sand Texture - Sand - Seamless Texture with normalmap — https://opengameart.org/content/sand-texture-sand-seamless-texture-with-normalmap-0 | Keith333 (credit Keith333) | CC-BY 3.0 → CC-BY 3.0 | `Sand4_S.jpg` 392.1 Kb, `Sand4_N.jpg` 787.2 Kb | JPG | Photo of real sand, seamless, generated normal map. Tags: sand, beach, ocean. Also used for the sea floor. |
| Sand | Fallback | Seamless terrain and concrete textures (Calinou) | Calinou | CC0 → CC0 | `ground.zip` 34.6 Mb | PNG | Page does not say whether sand is inside; large. Only if CC-BY is not acceptable. |
| Broken wooden rowing boat | First | Medieval Boat — https://opengameart.org/content/medieval-boat | AnyRPG (none asked) | CC0 → CC0 | `medievalboatexport.blend` 1.4 Mb | .blend | Rowboat with oars, 188 vertices, 356 triangles. Derived from "Simple Wood Boat" by mikeask, which is also CC0 (checked: https://opengameart.org/content/simple-wood-boat). Not broken: we break it in Blender. |
| Rowing boat | Fallback | Watercraft Kit — https://opengameart.org/content/watercraft-kit | Kenney (credit "Kenney.nl", not mandatory) | CC0 → CC0 | `kenney_watercraft_kit.zip` 1.9 Mb | formats not stated on the page | 45+ low-poly boats and ships, cartoon style. (The Pirate Kit preview also shows 2 small rowboats.) |
| Rowing boat | Fallback 2 | Tiny boat — https://opengameart.org/content/tiny-boat | cemkalyoncu (credit cemkalyoncu) | CC-BY 3.0 → CC-BY 3.0 | `small boat.blend` 5.7 Mb | .blend | 530 triangles before subdivision. Author says the wood material is basic and it needs proper planks. |
| Stones | — | Same as rocks and wet stones above | — | — | (no extra download) | — | — |
| Seaweed | **None found** | see gaps | — | — | — | — | The only 3D seaweed found (p0ss "10 Seaweed variations") is GPL 2.0 and about 20,000 polygons each, so it is excluded. |

## 4. Underwater

| Need | Choice | Title and page | Author (attribution text) | Licence shown → we use | File(s), size as shown | Formats | Notes |
|---|---|---|---|---|---|---|---|
| Sea floor sand | — | Sand4 (section 3) | — | — | (no extra download) | — | — |
| Weeds, stones | — | Same as sections 2 and 3 | — | — | — | — | See the seaweed gap. |
| Caustics texture | First | Caustics with color split — https://opengameart.org/content/caustics-with-color-split | mads (none asked) | CC0 → CC0 | `caustics.png` 606.8 Kb | PNG | Tileable, 1024x1024, blurred; the red channel is offset (a colour-split look). Not animated: we scroll two copies against each other. |
| Caustics texture | Fallback | Caustic Lighting — https://opengameart.org/content/caustic-lighting | Davis3D (none asked) | CC0 → CC0 | `Caustic_Free.jpg` 79 Kb | JPG | "Great for underwater scenes". Size and tiling not stated. |
| Caustics (animated) | **Excluded** | Water Caustics Effect (Small) — https://opengameart.org/content/water-caustics-effect-small | leeor_net | Main page says CC0, but the single-frame pages (for example https://opengameart.org/node/12994) say CC-BY-SA 3.0 | `Caustics.zip` 2.5 Mb | PNG | 16-frame animation, 256x256 frames. Left out because the licence is contradictory. The owner could ask the author. |
| Bubbles sprite | First | Bubble Particle — https://opengameart.org/content/bubble-particle | davididev (none asked) | CC0 → CC0 | `Bubble.png` 128.8 Kb | PNG | Partly transparent bubble; the page talks of an animation set to "ping pong", so it is probably a small sprite sheet. |
| Bubbles sprite | Fallback | Particle Pack (80+ sprites) — https://opengameart.org/content/particle-pack-80-sprites | Kenney (credit "Kenney.nl", not mandatory) | CC0 → CC0 | `kenney_particlePack.zip` 9.8 Mb | 80 separate PNGs plus sheets | Page does not name a bubble sprite; it has circles and light cookies we could use. Also useful for the torch flame and smoke. |

## 5. Sky

| Need | Choice | Title and page | Author (attribution text) | Licence shown → we use | File(s), size as shown | Formats | Notes |
|---|---|---|---|---|---|---|---|
| Sky box | First | clouds skybox 1 — https://opengameart.org/content/clouds-skybox-1 | Luke.RUSTLTD (none asked) | CC0 → CC0 | `clouds1.zip` 8.7 Mb | 6 BMP, each 1024x1024 | White clouds over a blue sky, made in Terragen 2. In the "Lost Tropical Island" collection. Not tropical as such, but a clear blue day sky. |
| Sky box | Fallback | Miramar skybox — https://opengameart.org/content/miramar-skybox | Jockum Skoglund (hipshot), submitted by arikel (no text given; credit hipshot) | CC-BY 3.0 → CC-BY 3.0 | `envmap_miramar.zip` 4.2 Mb | 6 TGA, each 1024x1024 | Classic warm-sun sky with clouds over sea. Also in "Lost Tropical Island". |
| Sky box | Not recommended (size) | Planet Surface Skyboxes — https://opengameart.org/content/planet-surface-skyboxes | Screaming Brain Studios (credit optional) | CC0 → CC0 | `sbs_-_planet_surface_skyboxes_-_cubemap.zip` 52.6 Mb | PNG cubemaps 2048x1536 | Has 4 "Tropical Planet" skies, but the download is one 52.6 Mb pack of 32 skies. |

## 6. Textures (with normal maps where offered)

| Need | Choice | Title and page | Author (attribution text) | Licence shown → we use | File(s), size as shown | Formats | Notes |
|---|---|---|---|---|---|---|---|
| Sand | — | Sand4 (section 3) | Keith333 | CC-BY 3.0 | (counted) | JPG | Has a normal map. |
| Rock, wet rock | — | Calinou rock.zip and Keith333 PlainRocks (section 1) | — | — | (counted) | — | Both have normal maps. |
| Bark (palm trunk) | First | Tree Bark - Batch of textures — https://opengameart.org/content/tree-bark-batch-of-textures-seamless-textures-with-normalmap | Keith333 (credit Keith333) | CC-BY 3.0 → CC-BY 3.0 | `HairyBark_S.jpg` 617.9 Kb, `HairyBark_N.jpg` 1.3 Mb | JPG | Made to wrap around a cylinder (trunk). Hairy bark is the nearest to a palm trunk by name; I did not see the image itself. The palm packs bring their own bark too. |
| Bark | Fallback | Same page | Keith333 | CC-BY 3.0 | `FragmentalBarkLong_S.jpg` 373 Kb, `FragmentalBarkLong_N.jpg` 778.4 Kb | JPG | Other choices on that page: Bamboo, Cracked, Mossy, FlakyBark and more. |
| Palm leaves (with alpha) | First | Included in Free palm treeZ v3 (section 2) | Yughues | CC0 | (counted) | not stated | The page does not say whether the leaf texture has alpha; palm cards normally do. To be checked after download. |
| Palm leaves (with alpha) | Fallback | 60 CC0 Vegetation textures — https://opengameart.org/content/60-cc0-vegetation-textures | rubberduck (none asked) | CC0 → CC0 | `60 free plants.zip` 51.6 Mb | not stated | Tagged "palm leaf", "fern", "tropical". About half have the background removed (alpha). Large; also a source for seaweed cards. |
| Wood planks | First | 2048² wooden texture — https://opengameart.org/content/2048%C2%B2-wooden-texture | The Iron Gummy, submitted by Calinou (none asked) | CC0 → CC0 | `wooden-floor.zip` 11.1 Mb | not stated | 2048x2048 wood floor with normal and specular maps. For the boat and barrel retexture. |
| Wood planks | Fallback | Barrel textures (section 1) or the Pirate Kit wood | — | CC0 | (counted) | — | No separate plank pack checked beyond this one. |
| Water normal map (tiling, scrolling) | First | Water - Batch of 15 (section 1 page) | Keith333 (credit Keith333) | CC-BY 3.0 → CC-BY 3.0 | `SeaWaves_S.jpg` 471.8 Kb, `SeaWaves_N.jpg` 921.1 Kb | JPG | Seamless photo with a generated normal map. A generated normal map may be less clean than a synthetic water normal map; test it while scrolling. |
| Water normal map | Fallback | Same page | Keith333 | CC-BY 3.0 | `SeaDistant_N.jpg` 679.5 Kb (+ `SeaDistant_S.jpg` 280.2 Kb) | JPG | Or make a normal map from the noise texture below. |
| Noise / distortion | First | 3-channel perlin noise 512x512 — https://opengameart.org/content/3-channel-perlin-noise-512x512 | CorgiCabal (no text given; credit CorgiCabal) | CC-BY 4.0 → CC-BY 4.0 | `noise512.png` 382.4 Kb | PNG 512x512 | Seamless; R, G and B each hold Perlin noise at a slightly different scale, made for shaders. |
| Noise / distortion | Fallback | 700+ Noise Textures — https://opengameart.org/content/700-noise-textures | Screaming Brain Studios (credit optional) | CC0 → CC0 | `sbs_-_noise_texture_pack_-_128x128.zip` 8.6 Mb (256x256 pack 29 Mb, 512x512 pack 99.2 Mb) | PNG | Greyscale. "Most" are seamless on both axes. |

## 7. Ambient sound loops

| Need | Choice | Title and page | Author (attribution text) | Licence shown → we use | File(s), size as shown | Formats | Notes |
|---|---|---|---|---|---|---|---|
| Cave water drips | First | Loopable Dungeon Ambience — https://opengameart.org/content/loopable-dungeon-ambience | JaggedStone (none asked) | CC0 → CC0 | `dungeon_ambient_1.ogg` 1.6 Mb | OGG | Loopable; low wind plus water drips. |
| Cave water drips | Fallback | Dripping water loop — https://opengameart.org/content/dripping-water-loop | Independent.nu, submitted by qubodup (none asked) | CC0 → CC0 | `atmosbasement.mp3_.flac` 1.3 Mb | FLAC (made from an MP3, going by the name) | Basement or cave drips. Convert to OGG. |
| Brook | First | Stream Sounds — https://opengameart.org/content/stream-sounds | kurt (no text given; credit kurt) | CC-BY 3.0 → CC-BY 3.0 | `stream-waterfall.zip` 4.8 Mb | not stated | Field recordings of a stream and a waterfall. The author says they are unedited, so we make the loop ourselves. |
| Brook | Fallback | Nature Sounds Pack — https://opengameart.org/content/nature-sounds-pack | Antoinemax (credit appreciated) | CC-BY 4.0 → CC-BY 4.0 | `nature_sounds_pack.7z` 8 Mb | not stated | Includes "Stream (3 sounds)" and 5 ambient sounds. |
| Sea surf | First | Beach Ocean Waves — https://opengameart.org/content/beach-ocean-waves | jasinski, submitted by qubodup (none asked) | CC0 → CC0 | `wave_01_…alkaibeach.flac` 626.2 Kb, `wave_02_…` 404.5 Kb, `wave_03_…` 367.6 Kb, `wave_04_…` 591.8 Kb (full names start `wave_0N_cc0-18363__jasinski__alkaibeach.flac`) | FLAC | Four single waves on a beach, not a loop. Play them at random over a quiet bed. Convert to OGG. |
| Sea surf | Fallback | Water Waves — https://opengameart.org/content/water-waves | transitking, submitted by qubodup (none asked) | CC0 → CC0 | `wave_01_cc0-11505__transitking__wavesound.flac` 265.3 Kb, `wave_02_…` 583.2 Kb, `wave_03_…` 402 Kb, `wave_04_…` 339 Kb | FLAC | Same idea: single waves. |
| Wind in palms | First | Wind Loop — https://opengameart.org/content/wind-loop | AntumDeluge, from a recording by Jonathan Shaw (InspectorJ). Notice: "Created by Jonathan Shaw (InspectorJ): https://freesound.org/people/InspectorJ/sounds/376415/" | CC-BY 3.0 → CC-BY 3.0 | `wind-01.ogg` 570.2 Kb | OGG (a FLAC is also on the page, 4.4 Mb) | Made into a loop by AntumDeluge. Wind only, no leaf rustle. |
| Wind in palms | Fallback | Birds and Wind - Ambient, Birds, Wind and Synth — https://opengameart.org/content/birds-and-wind-ambient-birds-wind-and-synth | Spring Spring; notice names the bird sounds by isaiah658, syncopika, pauliuw | CC0 → CC0 | `Birds and Wind - Ambient.ogg` 1.9 Mb | OGG | Listed by OGA as music, not a sound effect. The page does not say it loops. |
| Underwater ambience | First | Bubble Sound Effects — https://opengameart.org/content/bubble-sound-effects | BMacZero (optionally credit Brian MacIntosh) | CC0 → CC0 | `bubbles-loop1-amp.wav` 428.1 Kb, `bubbles-loop2-amp.wav` 596 Kb | WAV | Bubbling loops. Muffle them with a low-pass filter in the demo for an underwater feel. |
| Underwater ambience | Fallback | Underwater Theme II — https://opengameart.org/content/underwater-theme-ii | CleytonKauffman (notice: "Music by Cleyton Kauffman - https://soundcloud.com/cleytonkauffman") | CC0 → CC0 | `underwater_theme_ii.zip` 32.2 Mb | WAV, MP3, OGG, FLAC (page says so) | Music, not ambience: 1:45, loops seamlessly. Large because it holds all four formats. |

---

## Download total (first choices only)

| Section | Files | Size (as shown) |
|---|---|---|
| 1 Cave: rock.zip, torch.zip, treasurepile.blend, 3 barrel files, glasses.blend, PlainRocks S+N, GreenCalm S+N | 11 | about 23.5 Mb |
| 2 Forest: PACK V3.7z, palm v2 low poly, Pirate Kit, tropical shrubs, tropical plant, tiny weeds, dry log | 7 | about 40.5 Mb |
| 3 Beach: Sand4 S+N, medieval boat | 3 | about 2.6 Mb |
| 4 Underwater: caustics.png, Bubble.png | 2 | about 0.7 Mb |
| 5 Sky: clouds1.zip | 1 | 8.7 Mb |
| 6 Textures: HairyBark S+N, wooden-floor.zip, SeaWaves S+N, noise512.png | 6 | about 14.8 Mb |
| 7 Sound: dungeon ambience, stream-waterfall.zip, 4 beach waves, wind-01.ogg, 2 bubble loops | 9 | about 10.0 Mb |
| **Total** | **39** | **about 101 Mb** |

The fallbacks are not counted. Most of them are small; the big ones are the CC-BY stone wall (+17.7 Mb), the CC0 Screaming Brain noise pack (+8.6 Mb) and the CC0 vegetation textures (+51.6 Mb).

## Blender

- Current stable release: **Blender 5.3.0**, dated 10 Nov 2026 in Blender's download index.
- Windows x64 portable zip: https://download.blender.org/release/Blender5.3/blender-5.3.0-windows-x64.zip, **425,299,259 bytes (about 406 MB)**.
- Installer instead: `blender-5.3.0-windows-x64.msi`, 383,557,632 bytes, same folder. Checksums: `blender-5.3.0.sha256` in the same folder.
- The 5.2 series has a newer point release, 5.2.5 (24 Nov 2026; zip 405,726,688 bytes). I could not confirm from www.blender.org whether 5.2 is the LTS line, because that site showed a Cloudflare check.

## Not found / gaps

1. **Seaweed (3D):** nothing under CC0 or CC-BY. p0ss "10 Seaweed variations" is GPL 2.0 and about 20,000 polygons each, so it is excluded. The 3TD Tropical Environment Pack v2.0 (https://opengameart.org/content/3td-tropical-environment-pack-v20, CC0, Ron Kapaun) has "4 x Reef Environment Plants" in DAE, but it is one 135.8 Mb zip. **Instead:** build seaweed in the demo from a few crossed alpha quads or strips, swayed by EntitySway. Use a leaf texture from the palm or plant packs, tinted green-brown.
2. **Broken rowing boat:** none. **Instead:** Medieval Boat (CC0) broken in Blender: remove a few planks, lower one side into the sand, drop an oar nearby.
3. **Wet rock texture:** no allowed, reasonably sized "wet rock". **Instead:** wetness in the shader (darker albedo, higher specular, slight normal flattening) on the Calinou or Keith333 rock. Or take the CC-BY wovado stone wall (17.7 Mb for colour and normal).
4. **Seamless surf loop:** none in OGG or WAV under an allowed licence. "Sea and river wave sounds" (CC0) is a river, the short version is `VistulaShort.mp3` at 12 Mb (MP3, which gaps when looped), and the full version is 180.2 Mb. **Instead:** random single waves (CC0) over a quiet bed, such as the wind loop.
5. **Underwater ambience effect:** no non-music ambience found. **Instead:** low-pass-filtered bubble loops; optionally Underwater Theme II as music.
6. **Animated caustics:** the 16-frame pack has a contradictory licence (CC0 on the main page, CC-BY-SA 3.0 on the frame pages), so it is excluded. **Instead:** scroll two copies of the tiling caustics texture in different directions.
7. **Rum bottle as such:** none. The CC0 pack has wine and whiskey bottles, re-coloured in Blender. A plain bottle from primitives in the demo is also easy.
8. **Formats inside the Yughues `.7z` packs, the Kenney Nature and Watercraft kits, and the Keith333 texture resolutions** are not stated on their pages. They are checked only after download.
9. **JC Sounds - Nature Ambient Pack Vol 1** (CC-BY 4.0) has good ocean, stream and wind loops, but on OGA only as a 78.5 Mb MP3 archive or about 188 Mb of FLAC, so it is over budget and left out.

## Credits we would owe (CC-BY items among the first choices)

- Sand, rock, water and bark textures by Keith333 (benkyoustudio.com), CC-BY 3.0.
- Stream Sounds by kurt, CC-BY 3.0.
- Wind Loop by AntumDeluge, from "Created by Jonathan Shaw (InspectorJ): https://freesound.org/people/InspectorJ/sounds/376415/", CC-BY 3.0.
- 3-channel perlin noise by CorgiCabal, CC-BY 4.0.

CC0 authors who ask for optional credit: Kenney ("Kenney.nl"), Starry Skydancer, Screaming Brain Studios, BMacZero (Brian MacIntosh), Ron Kapaun / 3TD Studios (only if that pack is used), and Yughues.
