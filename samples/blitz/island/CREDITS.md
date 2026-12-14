# Credits: the island demo's media

Everything in `media/` comes from [OpenGameArt.org](https://opengameart.org/) or [Poly Pizza](https://poly.pizza/)
under CC0 or CC-BY, or was made for Bolt (the torch, the gold coin texture; the terrain and a few textures, see "Made
for Bolt" below). The first downloads were converted by `tools/BlenderExport/convert.ps1`: models to `.b3d` in metres
standing on y = 0, textures scaled to 1024 pixels or less (JPG, or PNG where there is alpha), sounds to OGG. The later
ones (the animals, the pirate home, the bat, the disco's shark and music, and the ambient sounds) are loaded as they
came or nearly (glTF `.glb`, OBJ, MP3, OGG); each work's `AUTHOR.txt` says what was changed, and the program scales
and places them.

## Attribution (CC-BY)

These works are used under Creative Commons Attribution licences, which ask for this credit:

- Sand, rock, water and bark textures by Keith333 (benkyoustudio.com), CC-BY 3.0.
- Stream Sounds by kurt, CC-BY 3.0.
- Wind Loop by AntumDeluge, from "Created by Jonathan Shaw (InspectorJ): https://freesound.org/people/InspectorJ/sounds/376415/", CC-BY 3.0.
- 3-channel perlin noise by CorgiCabal, CC-BY 4.0.
- dance music 1 by dogchicken, CC-BY 3.0.
- Flying seagull by Poly by Google, via Poly Pizza, CC-BY 3.0.
- Lobster by jeremy, via Poly Pizza, CC-BY 3.0.

Licences: CC-BY 3.0 <https://creativecommons.org/licenses/by/3.0/>, CC-BY 4.0
<https://creativecommons.org/licenses/by/4.0/>, CC0 <https://creativecommons.org/publicdomain/zero/1.0/>.
What was changed is in the tables below.

## Models

| Files in `media/` | Title, page | Author | Licence | Changes |
|---|---|---|---|---|
| `shark/shark.obj`, `shark.mtl`, `shark.jpg` (the disco's dancing shark) | Shark low poly, https://opengameart.org/content/shark-low-poly | Phelippeau Rudy (STKudy85), posted by DezrasDragons | CC0 | `.blend` to OBJ (the mesh only, triangulated, y up); texture renamed |
| `bat/bat.glb` (the bat that breaks the bottle) | Bat, https://poly.pizza/m/hNO9XvjlKa | Quaternius, via Poly Pizza | CC0 | Re-exported through Blender (glTF in and out, animations sampled) so that its rest pose is the bind pose; geometry, materials and animations unchanged |
| `crab/crab.glb` (the crabs on the sand, by the brook, on the sea bed and dancing at the disco) | Crab Enemy, https://poly.pizza/m/Gs3yfsV5lB | Quaternius, via Poly Pizza | CC0 | Six vertices' broken (NaN) skin weights set to joint 0; re-exported through Blender as the bat; animations unchanged |
| `deer/deer.glb`, `stag/stag.glb` (the deer in the clearing) | Deer, https://poly.pizza/m/T6Cs7tmMHJ; Stag, https://poly.pizza/m/tQdzbZ1Cmw | Quaternius, via Poly Pizza | CC0 | Re-exported through Blender as the bat; geometry, materials and animations unchanged |
| `seagull/seagull.glb` (the gulls over the beach) | Flying seagull, https://poly.pizza/m/6Tpj_vcWP3f | Poly by Google, via Poly Pizza | CC-BY 3.0 | Unchanged; the program bends its wings by moving its vertices |
| `lobster/lobster.glb` (the lobsters on the beach) | Lobster, https://poly.pizza/m/30x21FMhpdn | jeremy, via Poly Pizza | CC-BY 3.0 | Unchanged; the program flexes its tail by moving its vertices |
| `cup/cup.glb` (the cups on the pirate home's table and the one on the barrel) | Cup Tea, https://poly.pizza/m/M2sVC8jbmi | Kenney, via Poly Pizza | CC0 | Unchanged |
| `pirate-kit-2/chest.glb`, `crate.glb`, `crate-bottles.glb`, `barrel.glb`, `bottle.glb`, `bottle-large.glb`, `flag-pirate.glb`, `flag-pirate-pennant.glb`, `flag.glb`, `colormap.png` (the pirate home) | Pirate Kit (2.1), https://opengameart.org/content/pirate-kit | Kenney (www.kenney.nl) | CC0 | A few pieces of the GLB folder with their colour map, the files pointing at the picture beside them; otherwise unchanged |
| `survival-kit/bedroll.glb`, `bedroll-frame.glb`, `colormap.png` (the pirate home's bed) | Survival Kit (2.0), https://opengameart.org/content/survival-kit | Kenney (www.kenney.nl) | CC0 | Two pieces of the GLB folder with their colour map, the files pointing at the picture beside them; otherwise unchanged |
| `pirate-props/broken-flag.glb` (the broken flagpole in the cave) | LowPoly Pirate Props, https://opengameart.org/content/lowpoly-pirate-props | zisongbr | CC0 | Only the broken flag, exported from the `.blend` to glTF (modifiers applied, textures embedded), its pole moved to the origin |
| `furniture-kit/radio.obj` (the disco's radio) and the table and stools of the pirate home, with their `.mtl` | Furniture Kit, https://opengameart.org/content/furniture-kit | Kenney (www.kenney.nl) | CC0 | A few pieces only, as OBJ; unchanged |
| `palm-trees-v3/palm_v3_bend.b3d`, `palm_v3_straight.b3d`, `palm_v3_dual.b3d`, `palm_v3_dual_bend.b3d`, `palm_v3_trio.b3d`; `palm-trees-v3/palm_v3.png`, `palm_v3_n.jpg` | Free palm treeZ v3, https://opengameart.org/content/free-palm-treez-v3 | Yughues (Nobiax) | CC0 | OBJ to `.b3d`, scaled 0.04 (the straight palm 8.6 m); texture 2048 to 1024, cut-out (black where transparent); specular and translucency maps left out |
| `palm-tree-v2/palm_v2.b3d`; `palm-tree-v2/palm_v2.png`, `palm_v2_n.jpg` | Palm tree v2 low poly edition, https://opengameart.org/content/palm-tree-v2-low-poly-edition | Julius, with Yughues (Nobiax) | CC0 | OBJ to `.b3d`, scaled 0.02 (8.8 m); TGA to PNG (cut-out) and JPG; specular map left out |
| `pirate-kit/palm_kenney_bend.b3d`, `palm_kenney_straight.b3d`, `palm_kenney_detailed_bend.b3d`, `palm_kenney_detailed_straight.b3d`; `pirate-kit/pirate_colormap.png` | Pirate Kit, https://opengameart.org/content/pirate-kit | Kenney (www.kenney.nl) | CC0 | Only the four palms: OBJ to `.b3d`, scaled 2 (8.4 m) |
| `tropical-plant/tropical_plant.b3d`; `tropical-plant/tropical_plant.png`, `tropical_plant_n.jpg` | Tropical plant 02, https://opengameart.org/content/tropical-plant-02-0 | Yughues (Nobiax) | CC0 | OBJ to `.b3d`, scaled 0.016 (1.4 m); cut-out PNG; specular and translucency maps left out |
| `tropical-shrubs/shrub_1.b3d` to `shrub_5.b3d`; `tropical-shrubs/shrub_1.png` to `shrub_5.png`, `shrub_1_n.jpg` to `shrub_5_n.jpg` | Tropical shrubs, https://opengameart.org/content/tropical-shrubs | Yughues (Nobiax) | CC0 | OBJ to `.b3d`, scaled 0.008 (0.7 to 1.6 m); cut-out PNG |
| `tiny-weeds/thistle.b3d`, `weed_1.b3d` to `weed_4.b3d`; `tiny-weeds/thistle.png`, `weed_1.png` to `weed_4.png` and their `_n.jpg` | Tiny weeds, https://opengameart.org/content/tiny-weeds | Yughues (Nobiax) | CC0 | OBJ to `.b3d`, scaled 0.004 (0.08 to 0.93 m); cut-out PNG; the thistle's translucency map left out |
| `dry-log/log.b3d`; `dry-log/log.jpg`, `log_n.jpg` | Dry log, https://opengameart.org/content/dry-log | carlosjorgereis | CC0 | COLLADA to `.b3d`, scaled to 2.2 m long; textures PNG to JPG; ambient occlusion map left out |
| `barrel/barrel.b3d`, `barrel_2.b3d`; `barrel/barrel.jpg`, `barrel_n.jpg` | CC0 lower poly barrel, https://opengameart.org/content/cc0-lower-poly-barrel | Starry Skydancer (notice: "Starry Skydancer") | CC0 | Both barrels of the `.blend` (the second has fewer sides), scaled to 0.9 m high; textures PNG to JPG |
| `medieval-boat/boat_broken.b3d`, `oar.b3d`; `medieval-boat/boat_planks.jpg` | Medieval Boat, https://opengameart.org/content/medieval-boat (derived from Simple Wood Boat by mikeask, CC0, https://opengameart.org/content/simple-wood-boat) | AnyRPG | CC0 | Broken: planks taken out of one side (the lower two of one panel, the middle one of each neighbour); scaled 0.45 (3.6 m long); one of its two oars kept as its own model; its packed texture (1128 x 1100) scaled to 1024 x 1024 |
| `coin-pile/gold_pile.b3d`; `coin-pile/gold_coins.png`, `gold_coins_n.png` | Pile of coins w/ procedural node material (Blender 2.5), https://opengameart.org/content/pile-coins-w-procedural-node-material-blender-25 | bart | CC0 | Only the heap's shape (subdivision applied, scaled to 0.8 m across, mapped from above). Its procedural coin textures did not survive in Blender 5 (the texture slots are empty), so nothing could be baked: the coin texture and its normal map were generated for Bolt instead |

Made for Bolt (no outside source): `torch/torch.b3d` (a wooden torch from two turned shapes, with the dry log
texture). The island's stones are not files: `src/world.bb` builds them from spheres (MakeRoundStone).

Made for Bolt as well: drawn by `tools/IslandMedia/make_island_media.py` (numbers and noise only, no outside
source): `terrain/height.png` (the island's heights, 193 x 193, red the high byte and green the low byte of a
16-bit height) and `terrain/layers.png` (red where grass grows, green where rock shows, blue where plants may
stand); `grass/grass.png` and `grass_n.png`; `wet-stone/wet_spec.png` (the specular map of the wet stones and
cave walls); `emblem/emblem.png` and `emblem_n.png` (the Bolt emblem on the great coin, and its normal map);
`seaweed/seaweed.png`; `glow/glow.png` (flames and falling drops). The rum bottle, the seaweed's panes, the
emblem's coin, the cave, the ground, the brook and the sea are built by the program itself (`src/world.bb`).

## Textures

| Files in `media/` | Title, page | Author | Licence | Changes |
|---|---|---|---|---|
| `rock-textures/rock_cliff.jpg`, `rock_cliff_n.jpg`, `rock_boulder.jpg`, `rock_boulder_n.jpg`, `rock_dark.jpg`, `rock_dark_n.jpg` | Seamless terrain and concrete textures (`rock.zip`), https://opengameart.org/content/seamless-terrain-and-concrete-textures | Calinou | CC0 | Pictures 0/1, 2/3 and 8/9 of `rock.zip`, PNG to JPG (the height kept in alpha is left out) |
| `gravel/plain_rocks.jpg`, `plain_rocks_n.jpg` | Gravel and Small Rocks - Batch of 13 seamless textures with normalmaps, https://opengameart.org/content/gravel-and-small-rocks-batch-of-13-seamless-textures-with-normalmaps | Keith333 | CC-BY 3.0 | `PlainRocks_S`/`_N`, 2280 and 2048 pixels scaled to 1024 x 1024 |
| `sand/sand.jpg`, `sand_n.jpg` | Sand Texture - Sand - Seamless Texture with normalmap, https://opengameart.org/content/sand-texture-sand-seamless-texture-with-normalmap-0 | Keith333 | CC-BY 3.0 | `Sand4_S`/`_N`, 2048 x 1449 scaled to 1024 x 1024 |
| `water/green_calm.jpg`, `green_calm_n.jpg`, `sea_waves.jpg`, `sea_waves_n.jpg` | Water - Batch of 15 Seamless Textures with normalmaps, https://opengameart.org/content/water-batch-of-15-seamless-textures-with-normalmaps | Keith333 | CC-BY 3.0 | `GreenCalm` and `SeaWaves` `_S`/`_N`, 2048 x 1365 scaled to 1024 x 1024 |
| `tree-bark/hairy_bark.jpg`, `hairy_bark_n.jpg` | Tree Bark - Batch of textures, https://opengameart.org/content/tree-bark-batch-of-textures-seamless-textures-with-normalmap | Keith333 | CC-BY 3.0 | `HairyBark_S`/`_N`, 1090 x 3072 scaled to 512 x 1024 |
| `wooden-floor/wood_floor.jpg`, `wood_floor_n.jpg` | 2048² wooden texture, https://opengameart.org/content/2048%C2%B2-wooden-texture | The Iron Gummy, submitted by Calinou | CC0 | 2048 scaled to 1024; normal map PNG to JPG; specular map left out |
| `caustics/caustics.png` | Caustics with color split, https://opengameart.org/content/caustics-with-color-split | mads | CC0 | Renamed only |
| `bubble/bubble.png` | Bubble Particle, https://opengameart.org/content/bubble-particle | davididev | CC0 | Renamed only |
| `noise/noise.png` | 3-channel perlin noise 512x512, https://opengameart.org/content/3-channel-perlin-noise-512x512 | CorgiCabal | CC-BY 4.0 | Renamed only |

## Sky

| Files in `media/` | Title, page | Author | Licence | Changes |
|---|---|---|---|---|
| `sky/clouds_up.jpg`, `clouds_down.jpg`, `clouds_north.jpg`, `clouds_south.jpg`, `clouds_east.jpg`, `clouds_west.jpg` | clouds skybox 1, https://opengameart.org/content/clouds-skybox-1 | Luke.RUSTLTD | CC0 | BMP to JPG, 1024 x 1024, face names as in the pack |

## Sounds

| Files in `media/` | Title, page | Author | Licence | Changes |
|---|---|---|---|---|
| `cave-drips/cave_drips.ogg` | Loopable Dungeon Ambience, https://opengameart.org/content/loopable-dungeon-ambience | JaggedStone | CC0 | Renamed only (a loop) |
| `brook/brook.ogg` | Stream Sounds, https://opengameart.org/content/stream-sounds | kurt | CC-BY 3.0 | `stream1.ogg` made into a loop (its first 2 s crossfaded into its end), mono, 44.1 kHz |
| `beach-waves/wave_1.ogg` to `wave_4.ogg` | Beach Ocean Waves, https://opengameart.org/content/beach-ocean-waves | jasinski, submitted by qubodup | CC0 | FLAC to OGG, mono |
| `wind/wind.ogg` | Wind Loop, https://opengameart.org/content/wind-loop | AntumDeluge, from a recording by Jonathan Shaw (InspectorJ) | CC-BY 3.0 | Renamed only (a loop) |
| `bubble-sounds/bubbles_1.ogg`, `bubbles_2.ogg` | Bubble Sound Effects, https://opengameart.org/content/bubble-sound-effects | BMacZero (Brian MacIntosh) | CC0 | WAV to OGG (loops) |
| `birdsong/birds.ogg` | Ambient Bird Sounds, https://opengameart.org/content/ambient-bird-sounds | isaiah658 | CC0 | `birds-isaiah658_0.ogg` to OGG Vorbis, mono |
| `seagull-sounds/seagull-ambient-1.ogg`, `-3`, `-5`, `-7` | Solo Seagull Sound Effects, https://opengameart.org/content/solo-seagull-sound-effects | Rango Mango | CC0 | WAV to OGG Vorbis, mono, silence trimmed |
| `wings-flap/wings-flap-1.ogg`, `wings-flap-3.ogg` | Large Wings Flap, https://opengameart.org/content/large-wings-flap | AntumDeluge, from "fast simple chop 5" by dave.des (freesound.org/s/127197) | CC0 | To OGG Vorbis, mono, silence trimmed |
| `bat-screeches/bat-01.ogg`, `bat-03.ogg` | Bat Screeches, https://opengameart.org/content/bat-screeches | AntumDeluge, from a recording by polymorpheva (freesound.org/s/104205) | CC0 | To OGG Vorbis, mono, silence trimmed |
| `hit-sounds/hit-07.ogg`, `hit-08.ogg` | 75 CC0 breaking / falling / hit sfx, https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx | rubberduck | CC0 | `bfh1_hit_07` and `_08` to OGG Vorbis, mono, silence trimmed |
| `glass-break/glass-break.ogg` | Glass Break, https://opengameart.org/content/glass-break | TinyWorlds | CC0 | `glass_breaking.wav` to OGG Vorbis, mono, silence trimmed |
| `dance-music-1/dance.mp3` (the disco's music) | dance music 1, https://opengameart.org/content/dance-music-1 | dogchicken | CC-BY 3.0 | Renamed only (`s6.mp3`); muffled under water as it plays, by the program |

Optional credit asked for by CC0 authors: Kenney ("Kenney.nl"), Starry Skydancer, BMacZero (Brian MacIntosh) and
Yughues / Nobiax (nobiax.deviantart.com).
