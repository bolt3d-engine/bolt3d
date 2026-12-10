# Examples report

Date: 2026-12-10. Branch claude/bolt-ide-b6d852, base 0c0c557. This covers Tasks 1 to 4 of the examples plan, the Audio
command pages and this report. The games (Tasks 5 to 7) are paused by the owner. The run on Mac and Fedora is not part of
this step. The design is `docs/superpowers/specs/2026-12-06-examples-design.md`.

## What was built

### Task 1: plumbing (0c0c557..8cb49ba)

- The examples pane has four groups in a fixed order: Tutorials, Examples, Games, Demos. Any entry with `(help: id)` shows its
  page (before, only tutorials did). The Games group stays empty and has no heading in `docs/help/examples.md`.
- `samples/blitz/CREDITS.md` (one row per outside work), `samples/blitz/MEDIA-LICENCE.md` (the media notice), a section in
  `docs/ide.md` and a line in `docs/third-party.md`.
- The island demo got a help page, `docs/help/examples/island.md`, with its 25 works.
- Tests: `ExampleMediaTests` (every media file is credited or listed as made for Bolt, links are real https links, licences
  are on the allowed list, with a self-test that builds a rule-breaking tree), `ExampleRunTests` (runs each program in a
  window for a few frames, silent), and tests for the groups.

### Task 2: twelve topic examples (8cb49ba..481719e)

Each program is 800 x 600, quits with Esc, shows its keys, passes `bolt check` and has a help page in
`docs/help/examples/`. Seven review minors were fixed.

- input.bb: a lit keyboard, the keys hit, the mouse position, speed, buttons and wheel.
- text.bb: fonts, measuring text, centring and a column of string commands.
- pixels.bb: a picture filled, inverted and blurred pixel by pixel, painted on, with a magnifier.
- timing.bb: three balls (per frame, by the clock, fixed step), timers and `Delay`.
- files.bb: a high-score table written to a file, read back, listed with its folder.
- banks.bb: a 16 x 16 grid of bytes: poke, peek, copy, resize, save and load.
- entities.bb: pivots and children, a small solar system.
- mesh.bb: a pyramid and a rippling flag built vertex by vertex.
- camera.bb: fog, zoom, range, a corner camera and a projected point.
- lights.bb: a sun, a bulb and a spot light.
- collisions.bb: walking in a room with sliding collisions.
- picking.bb: picking objects with the mouse and a line of sight from a turret.

### Task 3: media (481719e..9152e96)

Ten OpenGameArt works fetched (about 55 MB of downloads, owner's approval 2026-12-10) and converted by
`tools/BlenderExport/convert-list.ps1` to 1.9 MB. Sounds are mono OGG, except the music. The character is one B3D with
Idle, Walk, Run and Jump on one timeline. Particles are 256 x 256 PNG with alpha. Textures are JPG: the West textures 480 px, brick and metal 512 px; detail.png is a 128 px PNG. The height map
was made for Bolt by `samples/blitz/media/terrain/make-terrain.py`.

### Task 4: six topic examples (9152e96..21eb211)

- sound.bb: six sound effects, a looping fire and music with volume, pan and pitch.
- sound3d.bb: a listener on the camera, a looping fire and a ball that sound from their own places.
- animation.bb: one model cut into Idle, Walk, Run and Jump; modes, speed and blending.
- particles.bb: a fountain of up to 400 sprites that fall, bounce, shrink and fade.
- textures.bb: a second texture layer with blend modes, a sliding texture and a sphere dressed by a brush.
- terrain.bb: a height-map terrain with two textures, walked on and dug.

The MD2 category introduction says "There is no example for this category."

### Audio command pages (e7955c0)

19 pages in `docs/help/commands/`, reviewed (four fixes from the review). All 650 commands now have a page.

## Media by licence

All media from outside are CC0. Every work is on opengameart.org; the pages are in `samples/blitz/CREDITS.md`.

| Author | Work | Used for |
|---|---|---|
| Kenney | Interface Sounds | click, pickup, whoosh |
| Kenney | 50 RPG sound effects | hit, footstep, coins |
| Kenney | Particle Pack (80+ sprites) | smoke, spark, glow |
| cynicmusic | Crystal Cave (song18) | music loop |
| PagDev | Fireplace Sound loop | fire loop |
| quaternius | Animated Human Low Poly | character |
| West (submitted by qubodup) | Wall, grass, rock, stone, wood and dirt (480) | wood, grass, terrain grass and rock |
| Spiney | PieTextureset | metal |
| GGBotNet | Seamless Brick Textures | brick |
| Screaming Brain Studios | 700+ Noise Textures | detail texture |

Made for Bolt: `media/checker.png`, `ripples-normal.png`, `sand.png`, `stones-normal.png`, `stones.png`,
`terrain/heightmap.png` and `sprites/`. The island has its own credits (`samples/blitz/island/CREDITS.md`: 18 CC0,
6 CC-BY 3.0, 1 CC-BY 4.0).

## Package growth

New files under `samples/blitz` since 0c0c557: 42 files, 2,071,657 bytes, 1.98 MB (22 of them media, the rest programs,
credits and the notice). The limit was 15 MB.

## Dropped or changed, and why

- joystick.bb became input.bb. Bolt's joystick commands are stubs (they give 0), so the example shows the keyboard and the
  mouse.
- MD2: no model with an accepted licence was found (only GPL ones and a palm plant tagged md2). No example.
- The games (Tasks 5 to 7) are paused by the owner. Their media sets were not fetched.
- The height map was made for Bolt, not taken from Blindman67 (CC-BY 3.0). Media stay CC0 only; the terrain is plainer.
- The 16 bit mini sound pack was not fetched: the Kenney packs had a whoosh.
- Programs run from their own folder (as `bolt run` does), not from another folder as the plan had it.

## Not checked

- The sounds were never heard. Every run was muted. Whether the fire loop joins without a click, the volumes and the pan
  are unchecked.
- Nothing was run on Mac or Linux.
- `SystemProperty$("tempdir")` returns backslashes on Linux and macOS (reported in `docs/reports/command-reference.md`).
  files.bb and banks.bb write in the temporary folder and will fail there until it is fixed.
- The help viewer shows web links as text. A click does not open them. This is a follow-up for the owner.
- Layout was checked on Windows only, from saved frames.
- Sound statements on the Audio pages that come from code comments (roll-off, doppler, pan on stereo, limits) were not
  confirmed by a run.

## Rulings

Each item says what was decided, why, and what it costs if it was the wrong call.

- No Games group yet. `examples.md` has no "## Games" heading until a game exists, because an empty heading would show an empty group. Cost if wrong: none.
- Examples that write files write them in the temporary folder, as the guide says. `SystemProperty$("tempdir")` returns backslashes on Linux and macOS (a known fault), so files.bb and banks.bb fail there until it is fixed.
- Only the topic examples got downloaded media (sounds, the character, particles, textures, terrain). Media for games was left out because the owner paused games. Cost if wrong: games will need their own fetch later.
- Programs run from their own folder, as `bolt run` does, so media is found by relative paths. Cost if wrong: a bug that depends on the current folder is not caught.
- Media source links are real https links, and the help-page check accepts them as external links, because the owner asked for links.
- The height map is made for Bolt by a script, not taken from the CC-BY work, which keeps the downloaded media CC0 where possible. Cost: a plainer terrain.
- MD2 has no example. Its category page says "There is no example for this category.", as the plan allows, because no suitable MD2 model was found.
- Media is listed one file at a time in `CREDITS.md`; only `sprites/` is listed as a folder under "Made for Bolt". This closes the hole that a blanket `media/` entry would leave for uncredited files.
- fire.ogg is mono, because 3D sound needs a mono file. Cost: no stereo fire in the plain sound example.
- The walk and the run are cut with `ExtractAnimSeq(human, 240, 264, 0)` and `ExtractAnimSeq(human, 265, 279, 0)`. Both end frames belong to a sequence and Bolt keeps the key at the last frame, so cutting 240 to 265 would end the walk on the first pose of the run. Cost if wrong: a small jump when a sequence loops.
