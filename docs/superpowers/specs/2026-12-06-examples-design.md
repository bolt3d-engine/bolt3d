# Bolt3D's own examples: topic examples and three small games

Date: 2026-12-06. Status: waiting for the owner's approval.

## Intent and why

The owner wants "a separate set of examples for the app", with media "from opengameart, with attribution of course",
so that a new user opens Bolt3D and finds ready programs with real art for each area of the language, and a few
finished games that show what a whole program looks like. Blitz3D's own samples are not part of the package; they
stay an optional download for later.

## Where things stand

`samples/blitz` is copied beside the application as `examples/` and listed by `docs/help/examples.md` in three
groups: 6 tutorials, 10 examples (`bounce`, `sprites`, `monitor`, `mirror`, `lake`, `bumps`, `shadows`, `effects`,
`physics2d`, `physics3d`) and the island demo. The island already uses OpenGameArt media under CC0 and CC-BY with
`samples/blitz/island/CREDITS.md`. The other examples use pictures made for Bolt by scripts. A listed program must
exist and compile (tests check both). An entry ending `(help: <page id>)` shows that help page when selected.

## Goals

1. Every category of implemented commands is shown by at least one example.
2. Three complete small games, original in name, design, levels and look.
3. Every third-party media file is credited: author, licence, link to its page, in the example's own page, in the
   program's header and in one credits file.
4. A separate media notice in the package says the media belongs to its authors and is used on their terms.
5. Everything ships inside the package; no example needs the network.

## Non-goals

- Blitz3D's samples and their in-IDE download (the installers project).
- New engine features. An example that needs one is dropped or changed.
- Tutorials beyond the six that exist.
- Sending anything to media authors. A draft list is written; sending is the owner's act.

## Anti-goals

- A recreation of an existing game: its name, characters, levels, art, music or look.
- Media without a clear licence that allows commercial use, or with a non-commercial or no-derivatives term.
- An example that works only from one folder or only on Windows (paths are relative, lower case, forward slashes).
- A package that grows by hundreds of megabytes.

## Approaches considered

- **A. About 20 topic examples and 3 small games (chosen by the owner, 2026-12-06).**
- B. Games only: shows the engine off, but too long to learn one command from.
- C. Topic examples only: cheapest, but nothing shows a finished program.

## Topic examples

The ten existing examples stay. New ones, one file each in `samples/blitz/`, 60 to 200 lines, commented for a
beginner, a window of 800 x 600, Esc quits, keys printed on screen:

| File | Shows | Categories |
|---|---|---|
| `sound.bb` | loading and playing sounds, volume, pan, pitch, looping music | Audio |
| `sound3d.bb` | a listener and sounds that move around it | Audio, Entity |
| `files.bb` | a high-score table written and read back, a folder listing | File, Stream |
| `banks.bb` | a bank as a byte buffer: fill, peek, poke, save | Bank |
| `input.bb` | a live picture of the keyboard and the mouse: keys down, keys hit, buttons, wheel | Input |
| `text.bb` | fonts, measuring text, the string commands | Text, String |
| `pixels.bb` | reading and writing pixels in a locked buffer | Pixel, Graphics |
| `timing.bb` | timers, `MilliSecs`, movement that keeps its speed at any frame rate | System, Maths |
| `entities.bb` | parents and children: a small solar system | Entity, 3D world |
| `mesh.bb` | a mesh built by hand: vertices, triangles, normals, colours | Mesh |
| `textures.bb` | blend modes, two texture layers, a scrolling texture, brushes | Texture, Brush |
| `camera.bb` | fog, zoom, two viewports, a point projected to the screen | Camera |
| `lights.bb` | the three kinds of light, range and cone | Light |
| `animation.bb` | an animated model: sequences, speed, blending | Animation, Loading |
| `collisions.bb` | walking in a room with sliding collisions | Collision |
| `picking.bb` | choosing objects with the mouse | Pick |
| `particles.bb` | a fountain of 3D sprites | Sprite |
| `terrain.bb` | a height-map terrain you walk on | Terrain |

Notes on coverage:

- The category names in the table are the catalog's titles (`CommandCatalog.Default.Categories`); where the table is
  loose, the catalog decides.
- Bolt's joystick commands are stubs today (they return 0 or stop with "No joystick"), so no example shows a game
  pad. The Input category's introduction says so. (My call; a working joystick is engine work, outside this design.)
- `Md2` gets an example only if a suitable MD2 model with a fitting licence is found; otherwise its category
  introduction says there is none. The coverage test accepts a category whose introduction contains the sentence
  "There is no example for this category."; only Md2 may use it.
- Console and Draw are covered by the tutorials and `bounce.bb`; their category introductions link to those.

Media: an example uses third-party media where real art makes it better (sounds, the animated model, sprites,
textures, the height map); otherwise it draws what it needs.

## Games

Each in its own folder `samples/blitz/games/<name>/` with its media in `media/`. Each has a title screen, a score,
sound and music, a way to win or lose and to start again; Esc leaves. 300 to 700 lines in one or two files,
commented. Working names (mine; the owner may rename):

1. **Star Sweep** (2D): you fly a ship at the bottom of the screen against waves of enemies that come in set
   patterns; power-ups, three lives, a high-score file. Uses images, collisions between images, sound, files.
2. **Lantern Hill** (2D): a side-view platform game of three short levels held in `Data` lines; you collect
   lanterns and avoid walkers. Uses a tile map, animation frames, scrolling, sound.
3. **Marble Garden** (3D): you tilt and roll a marble through a short course with ramps and moving bridges,
   collecting gems against the clock. Uses Bolt's 3D physics, shadows and a camera effect, so it does not run on
   real Blitz3D; its page says so. Whether a body moved by the program can carry the marble is not known: the
   builder tries it first, and if it cannot, the bridges become see-saws and swinging gates on joints.

`examples.md` gets a fourth group, `## Games`, shown after Examples and before Demos. Changes this needs:

- `ExamplesPane` (`KnownGroups`) learns the group and its place.
- `ExamplesPane` shows an entry's help page for every entry that has `(help: …)`, not only for tutorials.
- The tests that count entries and groups (`ExamplesListTests`, `ExamplesTests`, `TutorialTests`) follow.
- The island gets a help page too (`docs/help/examples/island.md`), with its media section pointing to its own
  credits file.

## Media rules

- **Source:** opengameart.org only. Each file's page, author, licence and size are recorded before it is fetched.
- **Licences accepted:** CC0; CC-BY 3.0 and 4.0; OGA-BY 3.0 and 4.0; CC-BY-SA 3.0 and 4.0 only when nothing
  comparable exists under the first three. Not accepted: any NC or ND term, GPL-only or LGPL-only art, anything
  whose page is unclear. (My reading of "if authors allow commercial use".) Where a page offers several licences,
  the most permissive accepted one is recorded.
- **Preference:** CC0 first, to keep the credits short.
- **Changes:** media may be converted (models to `.b3d`, sounds to OGG, textures scaled to 1024 pixels or less)
  with Blender and ffmpeg as the island's were. Blender 5.3 is already at `%LOCALAPPDATA%\Bolt\tools`, ffmpeg is
  on the PATH. The island's `convert.ps1` is tied to the island's file list, so this work adds a general script
  beside it that reads a list of sources. Archives are fetched as zip where the page offers one; 7-Zip is installed
  only if a chosen work needs it, and is then reported. A changed file is marked "changed"
  in the credits, as CC-BY and CC-BY-SA ask. A CC-BY-SA file keeps its licence and stays a separate file.
- **Size:** all new media together at most 15 MB in the repository; `samples/blitz` is 32 MB today, 31 MB of it
  the island. (My call.)
- **Downloads** are unpacked outside the repository; only the files used are copied in.

## Credits and the media notice

- `samples/blitz/MEDIA-LICENCE.md`: the separate notice. The media in these folders belongs to its authors; it is
  not covered by the code's licence; each file may be used on the terms its author gave, listed in `CREDITS.md`;
  files made for Bolt are named and carry the project's terms.
- `samples/blitz/CREDITS.md`: one table for everything outside the island: file, title of the work, author,
  licence, link to the work's page, "changed" or not. The island keeps its own `CREDITS.md`, linked from here.
- **In each program** that uses third-party media: a header comment with the same lines.
- **In the help:** each such example, and each game, has a page `docs/help/examples/<name>.md` named by its
  `(help: …)` entry: what it shows, the keys, the commands worth reading about (links), and a `## Media` section
  with author, licence and link for each work. This is what the examples pane shows when the entry is selected.
- `docs/reports/media-authors.md`: for the owner. One entry per author: the works used, where, the page, and a
  short draft note. Nothing is sent.
- `docs/third-party.md` gets a line pointing to the two files.

## Links from the command reference

Each category's introduction (`docs/help/categories/<Title>.md`, from the reference design) names the example or
examples of its category with `example:` links. If the reference work has not reached a category yet, the examples
work writes the introduction file with that one line; the reference work extends it.

## Tests

- Existing: every listed program exists and compiles; every help link resolves.
- New: every media file under `samples/blitz` outside `island/` is either in `CREDITS.md` or in its list "Made
  for Bolt"; every row of `CREDITS.md` names a file that exists, a licence from the accepted list and an
  `https://opengameart.org/` link.
- New: a program that loads a credited file has a help page with a `## Media` section naming that work's author.
- New: every category of implemented commands is named by at least one example page or category introduction.
- New: no path in a new program contains a backslash or a drive letter, and every new media file's name is lower
  case (`CREDITS.md` and `MEDIA-LICENCE.md` are not media).
- These tests live in `tests/Bolt.Ide.Tests`, which already reads `samples/blitz` and `docs/help`.
- On-screen: one short muted run per new program in `tests/Bolt.Blitz.SmokeTests`, after the pattern of
  `DemoTests.RunDemo` with the silent audio back end, so no run makes a sound (opt-out by
  `BOLT_NO_WINDOW_TESTS=1` as today): it starts, draws some frames, and Esc ends it without an error. For the three
  games also: the title screen leads to play. No picture baselines for the new programs.
- The whole set is run once on the `mac` and `fedora` nodes through daleq before the work is called done.

## Order of work

1. Plumbing: the `Games` group, the credits files and their tests.
2. Topic examples that need no third-party media.
3. Media search: a list of candidate works (page, author, licence, size) per example and game, written to
   `docs/reports/examples-media.md` before anything is fetched. The owner may look at it; the work does not wait.
4. Topic examples with media.
5. The games, one at a time: Star Sweep, Lantern Hill, Marble Garden.
6. Report `docs/reports/examples.md` with pictures, what was not checked, and the author list.

The allowance is read before each step; at 80% the work stops and the owner is asked.

## Left to the builder

- Each example's exact content and layout, within the table above.
- Which works are chosen, within the media rules.
- Level design, scoring and difficulty of the games.
- Whether two small topics merge into one file when one would be too thin (the category coverage test still holds).

## Done means

- The new programs are listed, compile, pass their short runs on Windows, Mac and Fedora.
- Credits, media notice, help pages and the author list are complete; the tests above are green.
- Nothing pushed, nothing sent; merging is the owner's decision.
