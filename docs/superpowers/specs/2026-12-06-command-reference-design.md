# Command reference: a written page for every command

Date: 2026-12-06. Status: waiting for the owner's approval.

## Intent and why

The owner wants Bolt3D's help "on par with blitz3d" and said "documentation should contain samples for usage of
functions". Today F1 on most commands opens a page that shows only a signature and a list of neighbours. A beginner
learns nothing from it. After this work, F1 on any command opens a page that says what the command does, what each
parameter means, what to watch for, and shows a small program that uses it.

## Where things stand

The catalog (`CommandCatalog.Default`) has 650 commands:

| Group | Count | Page today |
|---|---|---|
| Bolt's own, marked as such (camera effects, shadows, placement, platform, render, surface) | 53 | written, with example |
| Bolt's physics (`BodyCommands` 38, `PhysicsCommands` 16, `JointCommands` 6) | 60 | generated only; wrongly marked "Same as Blitz3D" |
| Blitz3D commands Bolt implements | 489 | generated only |
| Blitz3D commands Bolt does not implement | 48 | generated only ("Not implemented yet.") |

A written page is `docs/help/commands/<Name>.md`; `HelpLibrary` adds title, signature, category and origin mark.
`HelpContentTests` checks the 53 pages (sections, parameter names, links, runnable blocks compile).

## Goals

1. Every one of the 650 commands has a written page: 597 new files.
2. Every page of an implemented command has at least one example, and every example compiles (a test proves it).
3. Pages are right about Bolt: each statement can be traced to the implementation, its tests or
   `docs/blitz-differences.md`.
4. A reader can browse commands by category from the help index.
5. The physics commands carry the "Bolt" mark.

## Non-goals

- Full-text search of the help. Search stays on titles.
- A web site or PDF of the reference.
- New language pages or tutorials.
- The topic examples and games (see `2026-12-06-examples-design.md`). This work does not wait for them.
- Changing what any command does. A page that would have to describe a fault records the fault in the report instead
  (see "Faults found while writing").

## Anti-goals

- Text taken from Blitz3D's help, manual or samples. The writers do not open the help files or samples under
  `Original/` at all, and nothing is fetched from the web for this work.
- Pages that describe what real Blitz3D does where Bolt does something else.
- An example that does not compile, plays sound in a test, or leaves files behind.
- Hollow pages: a page that only restates the signature in words has failed.

## Approaches considered

- **A. A full page per command (chosen by the owner, 2026-12-06).** Uniform; F1 always lands on the right page;
  matches Blitz3D's one page per command.
- B. Full pages for about 250 common commands and short pages for the rest. Half the cost, uneven.
- C. One page per family of commands. Fewer files, but F1 lands in the middle of a long page.

## The page

The shape is the one the 53 pages already use (`docs/ide.md`, "A command page"): an opening paragraph, then
`## Parameters`, `## Returns`, `## Things to know`, `## See also`, `## Example`, each only when it has something to
say, in that order. No level-1 heading, no signature. Plain short sentences, British spelling, written for a beginner.

Rules added by this work:

- **Opening paragraph.** The first sentence says what the command does and stands alone: the completion list shows
  it. It does not start with the command's name.
- **Parameters.** One item per parameter, named exactly as the signature shows it (the existing test). Each says the
  unit and range where there is one (pixels, degrees, 0 to 1, milliseconds) and what the default does when the
  parameter is optional.
- **Returns.** Present exactly when the command returns a value. It says what the value is and what comes back on
  failure (for example 0 from a `Load` command).
- **Things to know.** What a reader would otherwise find out the hard way: needed mode (`Graphics` or `Graphics3D`
  first), the error message a bad handle or bad value stops the program with, order effects, what must be freed.
  Where `docs/blitz-differences.md` lists a difference from Blitz3D for this command, one item says so, starting
  "In Blitz3D".
- **See also.** Required. Two to six command names as code spans, each an existing command.
- **Example.** Required for every implemented command. A short complete program, usually under 30 lines, that shows this
  command doing its job. It uses only what the program draws itself or the files already in `samples/blitz/media`
  and `samples/blitz/sprites`, loaded as `../media/…` and `../sprites/…` (the Run button runs a block from a `help`
  folder beside copies of those two folders). A window is at most 640 x 480. A loop ends on Esc. An example that
  writes a file writes it in the system temporary folder and deletes it.
  - Marked `bb run` (it gets the Run button) unless it plays sound, in which case it is marked `bb`.
  - Close relatives may share one example text (for example `PeekByte` and `PokeByte`), repeated on each page.
  - A command that cannot be shown safely or by itself still gets a program that compiles, marked `bb` without
    `run`, with a line under it saying why there is no Run button: starting other programs (`ExecFile`), the
    network commands, full-screen modes, and anything that changes files outside the temporary folder.
  - An example never calls a command Bolt does not implement.
- **The 53 existing pages follow the same rules.** Their examples today are fragments of one to eight lines with no
  window and no Run button, and three pages have none. They are rewritten as complete programs. (My call: one rule
  for all 650.)

Typical length: 80 to 250 words plus the example.

### A page for a command that is not implemented

One or two sentences on what the command is for, then: "Bolt does not have this command. A program that calls it
stops at that line with the error "Command '<Name>' is not implemented yet", and the editor marks the call." (Corrected during the build: such a call compiles and fails when it runs.) Then, when there is one, what to use instead. Sections allowed: `## Parameters` (optional here),
`## See also` (optional here). No example.

## Where the facts come from

In this order:

1. The implementing method and its XML comments in `src/Bolt.Blitz/Runtime/Commands/` and the engine code it calls.
2. The tests of that command.
3. `docs/blitz-differences.md` and `docs/reports/command-coverage.md`.
4. For a doubt about behaviour, a small program run on Bolt (`tools/Bolt.Cli`, with `--mute`), and, where the
   question is what valid Blitz code should do, the same program on the real Blitz3D through `tools/BlitzOracle`
   (run outside `Original/`, as the project already does).

## Changes to the program

1. **Physics commands are Bolt's.** `CommandCatalog` gives a command the origin Bolt when its name is not in
   Blitz3D's command table (`CommandTable.Blitz3D`), instead of reading the `Extension` flag of its class. The
   engine and its attribute are not touched: the flag also drives engine tests with their own rules, and the
   physics classes were left without it. The 60 names then get the "Bolt" mark on their pages, and with it the
   colour and completion kind of Bolt's commands in the editor.
2. **Category titles.** `BodyCommands` shows as "Physics 2D". `PhysicsCommands` and `JointCommands` both show as
   "Physics 3D". (My call.)
3. **Category pages.** `HelpLibrary` generates a page for each category: an optional written introduction, then
   every command of the category as a link followed by its page's first sentence. The page id and the introduction's
   file name use a form of the title without spaces (for example `category:3d-world` and
   `docs/help/categories/3d-world.md`). Links to `category:` targets resolve; the introduction files are not help
   pages of their own (not in search, not in the page list). "Not implemented" is a category like the others; its
   pages carry no origin mark. The generated page of today ("Other commands of the category") is no longer needed once
   every command has a written page; the code path stays for a command added later without a page, and links to the
   category page instead of listing neighbours.
4. **Index.** `docs/help/index.md` replaces the hand-written list of Bolt's commands with "Commands by category":
   one link per category with a line of description, Bolt's own categories marked. The category line above a
   command page's title becomes a link to the category page.
5. **Guide.** `docs/ide.md` ("A command page", "Where a command's page comes from") and the README are brought up to
   date.

## Tests

`HelpContentTests` changes from "Bolt's commands" to "all commands":

- Every command has a page, and no page exists for a name that is not a command (650 files).
- Opening paragraph, no level-1 heading, section names and order, parameter names: for every page.
- `Returns` present exactly when the command returns a value: for implemented commands.
- Every implemented command's page has at least one `bb` block; a not-implemented page has none and contains the
  sentence "Bolt does not have this command."
- **Every `bb` block on a command page compiles as a program**, marked `run` or not. Existing pages whose fragments
  do not compile are completed.
- Every `../media/…` and `../sprites/…` path in a command page's block names a file that exists.
- Runnable blocks: window at most 640 x 480 on command pages (tutorials keep 800 x 600), no sound commands. `Graphics3D` is allowed on command
  pages (today it is allowed only in two tutorials). (My call: 3D commands need runnable examples; the test only
  compiles them.)
- Every `See also` item is an existing command; a page does not list itself.
- The count of Bolt's commands is 113 (`HelpContentTests`, `CommandCatalogTests`); the origin of every command
  equals "its name is not in Blitz3D's table".
- The tests of the index's list of Bolt commands and of the generated page's neighbour list (`HelpLibraryTests`)
  are replaced by the category tests below.
- The index links every category; every category page lists every command of its category.
- A first sentence does not start with the command's own name, ends with a full stop and has no abbreviation with
  a full stop inside it (`FirstSentence` cuts at the first full stop followed by a space).

No test runs the examples in a window. Whether an example does what its page says is checked by the reviewer of each
batch, who runs a sample of them with `--mute` (see below).

## How the writing is done

By category, one batch per category (large ones split at about 25 pages), in this order: Graphics, Draw, Image,
Text, Pixel, Input, Console, Maths, String, System, Bank, File, Stream, Audio; then Entity, Mesh, Camera, Light,
Brush, Texture, 3D world, Animation, Md2, Loading, Collision, Pick, Sprite, Terrain; then Physics 2D, Physics 3D;
then the 48 not implemented.

For each batch a writer reads the sources above and writes the pages; a reviewer who did not write them checks each
page's statements against the implementation, reads for copied or hollow text, and runs at least one example in
five on Bolt with `--mute`. The tests run after every batch.

**Allowance.** The weekly allowance stood at 35% used on 2026-12-06, resetting 2026-12-11. It is read before each
batch. At 80% the work stops after the current batch and the owner is asked.

**Faults found while writing.** A command that does not do what its code comments, its tests or valid Blitz
behaviour say goes into `docs/reports/command-reference.md` under "Faults found", with a program that shows it. The
page describes what Bolt does today. Fixing is a separate decision.

## Left to the builder

- The wording of every page and the choice of example.
- How batches are cut inside a category.
- The exact text of category introductions.
- Whether the compile test runs per page or per category (it must name the page and block that fails).

## Done means

- 650 pages, all tests green, build without warnings.
- `docs/reports/command-reference.md`: counts per category, faults found, what was not checked.
- Nothing pushed; merging is the owner's decision.
