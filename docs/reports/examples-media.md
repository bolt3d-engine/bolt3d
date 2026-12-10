# Example media: candidates from OpenGameArt

Date: 2026-12-10. The first part (candidates) was research only. The section "What was fetched" at the end records the downloads the owner approved and what was kept.

## What this is for

Bolt3D ships example programs with media. This list proposes the media for the sounds, character, particles, textures and terrain sets. Games are not covered.

## Rules (from the owner)

- Source is opengameart.org only.
- Any licence that allows commercial use. Accepted: CC0; CC-BY 3.0/4.0; OGA-BY 3.0/4.0; CC-BY-SA 3.0/4.0 only when nothing comparable exists under the others.
- Never NC, ND, GPL-only, LGPL-only or unclear.
- CC0 preferred.
- Author, licence and source-page link are credited at every use. A separate media notice is shipped.
- All new media together at most 15 MB after conversion: textures at most 1024 px, sounds OGG, models .b3d (Blender 5.3 and ffmpeg; FBX, OBJ, glTF/GLB, DAE and BLEND sources are fine).

## How the data was read

Licence, author, files and sizes were read from each art page itself. "Size" is the download size the page shows (often a whole pack; only a few files are kept after conversion). File contents were not opened, so the exact files named below are taken from the page text and previews and must be confirmed at download time. Kenney asks for credit "Kenney.nl" but says it is not mandatory; we credit anyway.

## 1. Sounds (media/sounds/)

Needed: click or beep, pickup, hit or explosion, jump or whoosh, footstep; one music loop of at most about 90 s; one looping sound for 3D sound.

### Effects

| Title | URL | Author | Licence | Format, size | Why |
|---|---|---|---|---|---|
| Interface Sounds | https://opengameart.org/content/interface-sounds | Kenney | CC0 | OGG, kenney_interfaceSounds.zip 834.5 Kb | 100 OGG clicks and confirmations; click and beep. |
| 50 RPG sound effects | https://opengameart.org/content/50-rpg-sound-effects | Kenney | CC0 | OGG, RPGsounds_Kenney.zip 691 Kb | 50 OGG effects (footsteps, hits, items); footstep, hit, pickup. Pick, with Interface Sounds. |
| 63 Digital sound effects (lasers, phasers, space etc.) | https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc | Kenney | CC0 | WAV, Digital_SFX_Set.zip 1.1 Mb | Power-ups and zaps; fallback for pickup and jump. |
| SFX: The Ultimate 2017 16 bit Mini pack | https://opengameart.org/content/sfx-the-ultimate-2017-16-bit-mini-pack | phoenix1291 | CC0 | OGG and WAV, 11.8 Mb | Has explicit Footstep, Jump, Pickup, Explosion, Menu types; one pack for all five. Retro style. |
| 100 CC0 SFX | https://opengameart.org/content/100-cc0-sfx | rubberduck | CC0 | 100-CC0-SFX.zip 2.9 Mb | Real recordings: explosion, hits, slams; fallback for hit. |

Pick: Kenney Interface Sounds plus Kenney 50 RPG sound effects (one author, all CC0). If no clean jump or whoosh is found there, take one from SFX: The Ultimate 2017 16 bit Mini pack.

### Music loop

| Title | URL | Author | Licence | Format, size | Why |
|---|---|---|---|---|---|
| Crystal Cave (song18) | https://opengameart.org/content/crystal-cave-song18 | cynicmusic | CC0 | MP3, 534.9 Kb | Page says "easy for perfect loop"; small. Length to check; trim to 90 s if longer. |
| Loading screen loop | https://opengameart.org/content/loading-screen-loop | Brandon Morris (submitted by HaelDB) | CC0 | WAV, 4 Mb and 3.6 Mb | Written as a loop; short. |
| Menu Music | https://opengameart.org/content/menu-music | mrpoly | CC0 | WAV, 8.4 Mb | Page says it is loopable. Length unknown. |

Pick: Crystal Cave (song18).

### Looping sound for 3D sound

| Title | URL | Author | Licence | Format, size | Why |
|---|---|---|---|---|---|
| Fireplace Sound loop | https://opengameart.org/content/fireplace-sound-loop | PagDev | CC0 | WAV, 10.3 Mb | Fire crackle loop with a clear source; compresses to a small OGG. Pick. |
| racing car engine sound loops | https://opengameart.org/content/racing-car-engine-sound-loops | domasx2 | CC0 | WAV, six files of 55 to 76 Kb | Engine loops; tiny. Made from a public-domain recording. |
| Sci-Fi Drone Loop | https://opengameart.org/content/sci-fi-drone-loop | jdagenet | CC-BY 3.0 | WAV, 1.4 Mb | A hum that loops seamlessly; needs credit. |

Pick: Fireplace Sound loop.

Note: "Sound Effects Pack" by OwlishMedia (CC0) is 142.4 Mb; too large to fetch, so not listed as a candidate.

## 2. Character (media/character/)

Needed: one animated low-poly character with at least walk and idle, baked.

| Title | URL | Author | Licence | Format, size | Why |
|---|---|---|---|---|---|
| Animated Human Low Poly | https://opengameart.org/content/animated-human-low-poly | quaternius | CC0 | zip 5 Mb (FBX/Blend per author's habit; confirm) | Page lists idle, jump, punch, run, walk, work and death. Pick. |
| LowPoly Animated Knight | https://opengameart.org/content/lowpoly-animated-knight | quaternius | CC0 | zip 2.5 Mb | Idle, walk, run, roll, death and more; smaller. |
| Animated Low Poly Hero with Sword and Shield | https://opengameart.org/content/animated-low-poly-hero-with-sword-and-shield | Robin | CC0 | .blend and glTF, zip 271.2 Kb | Walk, attack, defend, death, hurt, idle; very small. Author line: "Robin Lamb". |
| Lowpoly_Kid | https://opengameart.org/content/lowpolykid | malekith97 | CC-BY 4.0 | zip 1.3 Mb | Idle, walk, run; needs credit. |

Pick: Animated Human Low Poly (Quaternius, CC0). Animations are separate clips in the source; they must be baked into one B3D sequence set during conversion.

### MD2 model

No MD2 character with an accepted licence was found. Searches for "md2" return only UFO:AI skin packs (GPL 2.0, rejected), "Medieval house" by marmiglioriini (GPL 2.0, rejected) and "Free Palm Plant" by Yughues (https://opengameart.org/content/free-palm-plant; CC-BY 4.0 and CC-BY 3.0; 2.6 Mb and 1.1 Mb 7z; tagged md2, static plant, not a character; contents not checked). If an MD2 sample is wanted, the palm plant is the only possible one and needs checking after download.

## 3. Particles (media/particles/)

Needed: two or three small sprite textures with alpha (smoke puff, spark, glow).

| Title | URL | Author | Licence | Format, size | Why |
|---|---|---|---|---|---|
| Particle Pack (80+ sprites) | https://opengameart.org/content/particle-pack-80-sprites | Kenney | CC0 | PNG, kenney_particlePack.zip 9.8 Mb | 80 sprites for particles (smoke, spark, magic, light). Pick; keep three. |
| Smoke particle assets | https://opengameart.org/content/smoke-particle-assets | Kenney | CC0 | PNG, 13.2 Mb | 77 smoke sprites including white puff; fallback for smoke. |
| Lens-Flares and Particles | https://opengameart.org/content/lens-flares-and-particles | hc | CC-BY 3.0 and CC0 | zips 244.7 Kb, 372.2 Kb, 614 Kb | Grey-scale alpha flares; page lists CC0, so usable as CC0. |
| Smoke Vapor Particles | https://opengameart.org/content/smoke-vapor-particles | Fupi | CC0 | PNG, four files of 113 to 167 Kb | Four soft smoke textures. |

Pick: Kenney Particle Pack (smoke puff, spark, glow from one pack).

## 4. Textures (media/textures/)

Needed: four tiling textures (brick, wood, metal, grass) and one detail or overlay texture.

| Title | URL | Author | Licence | Format, size | Why |
|---|---|---|---|---|---|
| Wall, grass, rock, stone, wood and dirt (480) | https://opengameart.org/content/wall-grass-rock-stone-wood-and-dirt-480 | West (submitted by qubodup) | CC0 | PNG, wests_textures.zip 21.2 Mb | Previews show grass1, grass2, planks, paneling, rock 1 to 6, stone wall 1 to 11, paving, dirt; mostly 480 px. Pick for grass, wood and brick-like wall. |
| Nekkrobox world textures | https://opengameart.org/content/nekkrobox-world-textures | mutantleg | CC0 | PNG, nekkrotexture.zip 2.3 Mb | Small pack of low-resolution world tiles (tile01 to tile32); good for the Blitz look. Contents unconfirmed. |
| PieTextureset | https://opengameart.org/content/pietextureset | Spiney | CC0 | JPG, pie.tar.gz 1.9 Mb | Three rusted metal, three stone and three concrete tiles at 512 px. Pick for metal. |
| Seamless Brick Textures | https://opengameart.org/content/seamless-brick-textures-0 | GGBotNet | CC0 | PNG, four files of 129 to 563 Kb | Real brick, 512 px, if the stone wall is not brick enough. |
| Tileable Bricks Ground Textures - Set 1 | https://opengameart.org/content/tileable-bricks-ground-textures-set-1 | Cethiel | CC0 | zip 3.8 Mb | Four 512 px tileable brick textures, with normal maps. |
| Seamless 2 | https://opengameart.org/content/seamless-2 | arikel | CC0 | JPG, zip 6.4 Mb | 20 seamless 1024 px JPEGs (rock, grass, urban); alternative for rock and metal-like surfaces. |
| 700+ Noise Textures | https://opengameart.org/content/700-noise-textures | Screaming Brain | CC0 | PNG, 128 px zip 8.6 Mb (larger sizes exist) | Noise suits a second layer. Pick for the detail texture, 128 px version. |
| Details for damaged and dirty textures | https://opengameart.org/content/details-for-damaged-and-dirty-textures | rubberduck | CC0 | GIMP file and example, zip 4.9 Mb | Scratches, dirt, cracks as layers; needs GIMP export. Alternative. |

Pick: West (grass, planks, stone wall), Spiney PieTextureset (rusted metal), GGBotNet brick if a true brick is wanted, and one Screaming Brain noise tile as the detail layer. Nothing is above 1024 px, so no resizing is needed beyond conversion.

## 5. Terrain (media/terrain/)

Needed: two ground textures (grass, rock); optionally a height map.

| Title | URL | Author | Licence | Format, size | Why |
|---|---|---|---|---|---|
| Wall, grass, rock, stone, wood and dirt (480) | https://opengameart.org/content/wall-grass-rock-stone-wood-and-dirt-480 | West (submitted by qubodup) | CC0 | PNG, 21.2 Mb | Same pack as above: grass1 and rock 1 give both ground textures from one author. Pick. |
| Seamless 2 | https://opengameart.org/content/seamless-2 | arikel | CC0 | JPG, 6.4 Mb | Has grass1 and rock01 to rock03 at 1024 px. |
| Seamless Grass Texture | https://opengameart.org/content/seamless-grass-texture | athile | CC0 | PNG, 529 Kb | One 512 px grass; fallback. |
| 512 by 512 terrain elevation map with layers. | https://opengameart.org/content/512-by-512-terrain-elevation-map-with-layers | Blindman67 | CC-BY 3.0 | PNG layers, RiverTerrainMap.zip 3.9 Mb | The only height map found; contains a grey-scale 512 px height map. Optional pick. |

Pick: West grass and rock, plus Blindman67's grey-scale height map (optional; CC-BY 3.0, needs credit).
No CC0 height map was found. The search "heightmap" mostly returns unrelated art.

## Summary of picks

| Set | Pick | Licence |
|---|---|---|
| Sounds | Kenney Interface Sounds and 50 RPG sound effects (jump from the 16 bit Mini pack if needed) | CC0 |
| Music loop | Crystal Cave (song18), cynicmusic | CC0 |
| 3D sound loop | Fireplace Sound loop, PagDev | CC0 |
| Character | Animated Human Low Poly, quaternius | CC0 |
| MD2 | none found | n/a |
| Particles | Particle Pack (80+ sprites), Kenney | CC0 |
| Textures | West 480 pack, PieTextureset (Spiney), Seamless Brick Textures (GGBotNet), Screaming Brain noise | CC0 |
| Terrain | West grass and rock; height map by Blindman67 | CC0; CC-BY 3.0 for the height map |

Estimated size after conversion: sounds about 2 MB (a dozen short OGGs, one music loop, one fire loop); character about 1 to 2 MB; particles under 0.5 MB; textures about 3 MB; terrain about 1.5 MB. Total about 8 to 9 MB, within the 15 MB limit.

Download size before conversion is much larger: the West pack is 21.2 Mb, the Particle Pack 9.8 Mb, the fire loop 10.3 Mb, the noise pack 8.6 Mb, the character 5 Mb, and the rest under 5 Mb each. Total about 70 Mb to fetch, from which only a few files are kept.

Open points for the owner:

- Only the Blindman67 height map needs CC-BY credit; everything else is CC0.
- Music length (Crystal Cave) and the exact files in each pack must be confirmed at download time.
- No accepted-licence MD2 character exists on the site as far as the search shows.

## What was fetched (2026-12-10)

The owner approved exactly the eleven packs of the picks, minus the 16 bit mini pack, which was not needed: the Kenney
packs have a whoosh (Interface Sounds, maximize_004). Each page was re-read before its file was fetched: all ten pages
fetched show the licence CC0 and the authors below. Downloads were made with curl into one folder per work (about 55 MB
together) and unpacked with Windows' tar; no tool was installed (7-Zip was not needed: zip and tar.gz only).

| Work (page) | Author as the page shows it | Licence | File fetched | Download size |
|---|---|---|---|---|
| Interface Sounds (/content/interface-sounds) | Kenney | CC0 | kenney_interfaceSounds.zip | 834,536 B |
| 50 RPG sound effects (/content/50-rpg-sound-effects) | Kenney | CC0 | RPGsounds_Kenney.zip | 690,952 B |
| Crystal Cave (song18) (/content/crystal-cave-song18) | cynicmusic | CC0 | song18_0.mp3 (49.6 s, 32 kHz stereo) | 534,852 B |
| Fireplace Sound loop (/content/fireplace-sound-loop) | PagDev | CC0 | fire.wav (29.3 s stereo) | 10,324,410 B |
| Animated Human Low Poly (/content/animated-human-low-poly) | quaternius | CC0 | Animated Human by @Quaternius_0.zip | 5,010,069 B |
| Particle Pack (80+ sprites) (/content/particle-pack-80-sprites) | Kenney | CC0 | kenney_particlePack.zip | 9,760,286 B |
| Wall, grass, rock, stone, wood and dirt (480) (/content/wall-grass-rock-stone-wood-and-dirt-480) | West (submitted by qubodup) | CC0 | wests_textures.zip | 21,217,388 B |
| PieTextureset (/content/pietextureset) | Spiney | CC0 | pie.tar.gz (not the hires one) | 1,885,459 B |
| Seamless Brick Textures (/content/seamless-brick-textures-0) | GGBotNet | CC0 | Bricks_001.png to Bricks_004.png | 1,644,745 B |
| 700+ Noise Textures (/content/700-noise-textures) | Screaming Brain Studios | CC0 | sbs_-_noise_texture_pack_-_128x128.zip | 3,403,776 B |

Not fetched: SFX: The Ultimate 2017 16 bit Mini pack (a whoosh was found in the Kenney pack).
The 128 x 128 noise zip has one file Windows' tar cannot unpack (Streak 7); it was not needed.

Kept (converted by `tools/BlenderExport/convert-list.ps1` from `tools/BlenderExport/examples-media.json`), 1.9 MB
in the repository (the limit is 15 MB):

- sounds (mono OGG): click (Interface Sounds click_001), pickup (confirmation_001), whoosh (maximize_004), hit (RPG chop), footstep (footstep00), coins (handleCoins); crystal_cave.ogg (stereo, 49.6 s, whole track); fire.ogg (mono loop, 29.3 s, mono so that it can be placed in 3D).
- character: human.b3d (Idle, Walk, Run and Jump of the Quaternius human on one timeline of 304 frames at 24 fps, 41 bones, 1.8 m, facing +Z, standing on y = 0 in the first Idle pose; frames Idle 0-239, Walk 240-264, Run 265-279, Jump 280-303, so ExtractAnimSeq(m, 240, 264, 0) cuts the walk and (m, 265, 279, 0) the run; both end frames are included) and human.png (its 32 x 32 colour palette).
- particles: smoke (smoke_04), spark (star_01), glow (circle_05), 256 x 256 PNG with alpha.
- textures: brick (Bricks_001), wood (planks), grass (grass1), metal (rustytiles01_diff, 512 x 512), detail.png (Perlin 7, 128 x 128).
- terrain: grass (grass2), rock (rock 1), and heightmap.png, made for Bolt by `media/terrain/make-terrain.py`.

The height map of Blindman67 (CC-BY 3.0) was not used: the project's own height map needs no credit.
Picks changed from the list above: none, except that no 16 bit pack and no MD2 model were fetched.
