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
Idle, Walk, Run and Jump on one timeline. Particles are 256 x 256 PNG with alpha. Textures are 512 px JPG. The height map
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

- Games group: Games group stays empty for now; T1 allows empty groups. Ruling: keep the "## Games" heading out of examples.md until a game exists (an empty heading would show an empty group) — cost: none
- Writable folder rule: SystemProperty("tempdir") exists but returns backslashes on Linux/macOS (reference report fault). Ruling: examples write in tempdir anyway; on Linux the backslash path is a fault already reported — cost: files.bb fails on Linux until fixed; Task 8 run will show it
- Media size and games: Ruling: Task 3 fetches only the topic-example sets (sounds, character, particles, textures, terrain), not the games' sets — owner paused games
- Task 1: implementer DONE 11d2448. Ruling: programs run from their own folder (as bolt run) — plan's 'another folder' dropped; cost: a cwd-dependence bug in an example is not caught. Ruling: media source links must be real https links (owner asked for links); EveryLinkResolves accepts https External — fix sent to implementer.
- Task 3 step 1 done: docs/reports/examples-media.md (uncommitted). Ruling: height map made for Bolt (script) rather than the CC-BY one — keeps media CC0-only where possible; cost: a plainer terrain. Ruling: no MD2 model found -> md2 intro says 'There is no example for this category.' as the plan allows. Ruling: only topic sets fetched (games paused). Task 3 steps 2-5 dispatched in parallel with Task 2 (disjoint files: media/ subfolders, CREDITS.md, tools/BlenderExport/convert-list.ps1, the report).
- Task 3: implementer DONE 9152e96 (1.88 MB). Ruling: accept its change to CreditsLinksTheIslandsCredits (media/ no longer a blanket 'Made for Bolt'; files listed one by one) — closes a hole; reviewer to confirm. fire.ogg mono accepted (3D needs mono).
