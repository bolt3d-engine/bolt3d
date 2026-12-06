# Command reference

What was built: a page for each command in `docs/help/commands/`, an introduction for each category in
`docs/help/categories/`, generated category pages, and the index's "Commands by category". The design is
`docs/superpowers/specs/2026-12-06-command-reference-design.md`. The rules the pages follow are in
`docs/superpowers/plans/2026-12-06-command-reference-writing-brief.md`, and the guide is `docs/ide.md`.

## Counts

The catalog has 650 commands in 37 categories. Of them 114 are Bolt's own (Blitz3D's command table does not have their
name), and 536 are Blitz3D's. 631 have a page. The 19 of Audio have none yet.

An example is a `bb run` block (it has a Run button) or a `bb` block (it does not). 584 pages have an example: 516 with
a Run button and 68 without. The 47 pages of commands that Bolt does not have show no example. Close relatives share one
example text in places, so the number of different programs is smaller than 584.

| Category | Commands | Pages | Run | No Run | Bolt's own |
|---|---|---|---|---|---|
| 3D world | 21 | 21 | 21 | 0 | 0 |
| Animation | 9 | 9 | 9 | 0 | 0 |
| Audio | 19 | 0 | 0 | 0 | 0 |
| Bank | 13 | 13 | 13 | 0 | 0 |
| Brush | 11 | 11 | 11 | 0 | 0 |
| Camera | 13 | 13 | 13 | 0 | 0 |
| Camera effects | 33 | 33 | 28 | 5 | 33 |
| Collision | 20 | 20 | 20 | 0 | 1 |
| Console | 4 | 4 | 4 | 0 | 0 |
| Draw | 6 | 6 | 6 | 0 | 0 |
| Entity | 47 | 47 | 47 | 0 | 0 |
| File | 17 | 17 | 6 | 11 | 0 |
| Graphics | 41 | 41 | 41 | 0 | 0 |
| Image | 32 | 32 | 31 | 1 | 0 |
| Input | 41 | 41 | 20 | 21 | 0 |
| Light | 3 | 3 | 3 | 0 | 0 |
| Loading | 4 | 4 | 0 | 4 | 0 |
| Maths | 17 | 17 | 17 | 0 | 0 |
| MD2 | 5 | 5 | 0 | 5 | 0 |
| Mesh | 46 | 46 | 46 | 0 | 0 |
| Not implemented | 47 | 47 | 0 | 0 | 0 |
| Physics 2D | 38 | 38 | 38 | 0 | 38 |
| Physics 3D | 22 | 22 | 22 | 0 | 22 |
| Pick | 15 | 15 | 15 | 0 | 0 |
| Pixel | 12 | 12 | 11 | 1 | 0 |
| Placement | 3 | 3 | 3 | 0 | 3 |
| Platform | 3 | 3 | 3 | 0 | 3 |
| Render | 4 | 4 | 4 | 0 | 4 |
| Shadow | 6 | 6 | 6 | 0 | 6 |
| Sprite | 8 | 8 | 8 | 0 | 0 |
| Stream | 17 | 17 | 0 | 17 | 0 |
| String | 18 | 18 | 18 | 0 | 0 |
| Surface | 4 | 4 | 4 | 0 | 4 |
| System | 14 | 14 | 11 | 3 | 0 |
| Terrain | 10 | 10 | 10 | 0 | 0 |
| Text | 9 | 9 | 9 | 0 | 0 |
| Texture | 18 | 18 | 18 | 0 | 0 |
| Total | 650 | 631 | 516 | 68 | 114 |

Why 68 pages have no Run button:

- File (11) and Stream (17), Image `SaveImage` and Pixel `SaveBuffer`: the program writes or deletes a file. Writing into
  the temporary folder was not enough, because of the `tempdir` fault below, so every example that writes a file has no
  Run button. This costs Run buttons on the File and Stream pages.
- Input (21): the joystick commands, because Bolt does not read game pads yet (they always give 0).
- Camera effects (5): `EffectColor`, `EffectFloat`, `EffectTexture` and `EffectVector` write a shader file and delete it;
  `LoadEffect` needs a shader file that Bolt does not ship.
- Loading (4) and MD2 (5): the examples have no model files yet. These programs read the model's name from the command line.
- System (3): `ExecFile` would start another program, `RuntimeError` ends by stopping with an error, and `Stop` does not
  pause when run from Bolt3D.

The 47 pages for commands that Bolt does not have are short. Stop is not one of them: the catalog counts it as
implemented, because the compiler builds it.

## Faults found

Each fault is one a writer or reviewer saw, with the program that shows it. None was fixed here: the pages describe what
Bolt does today.

- `SystemProperty$("tempdir")` replaces `/` with `\` (`src/Bolt.Blitz/Runtime/Commands/SystemCommands.cs:104`), so on Linux
  and macOS it returns "\tmp\" rather than `/tmp/`. The other folder names of `SystemProperty` use backslashes on every
  system too. Probe: `Print SystemProperty$("tempdir")` on Linux or macOS. Not seen on a Mac or Linux: it follows from the
  code.
- `SystemProperty$("os")` returns an empty string on Windows 10 and 11, because the table stops at Windows 7. Program:
  `Print SystemProperty$("os")` prints an empty line on this machine (Windows 11).
- `docs/blitz-differences.md:758` says a `LoadFont` height above 200 is drawn at 200 and `FontHeight` is then 200. Bolt gives
  198, also for `LoadFont("Arial",200)`. Program: `Graphics 200,100,0,2 : f=LoadFont("Arial",300) : SetFont f : Print FontHeight()`
  prints 198. Either the document or the font cell is off.
- `CopyStream` into a fresh `WriteFile` stream, or into an empty file opened with `OpenFile`, copies nothing. The code
  comment and a test say this follows `bbstream.cpp` (the end of a write-only file counts as reached). Program:
  `o = WriteFile(a$) : WriteLine o,"one" : CloseFile o`, then `i = ReadFile(a$) : d = WriteFile(b$) : CopyStream i,d :
  CloseFile i : CloseFile d : Print FileSize(b$)` prints 0. It is not in `docs/blitz-differences.md`. See the questions.
- `a And Not b` does not compile. `If a<2 And Not KeyHit(1) Then Print "x"` stops with `p.bb(2,12): Expecting expression`,
  and `While fr<2 And Not KeyHit(1)` the same. Real Blitz3D may accept it. See the questions.
- `Not` binds looser than `And`: `Print Not 0 And 0` prints 1, and `While Not KeyHit(1) And n < 8` never ends. See the
  questions.
- The Blitz string escape `~q` is not an escape in Bolt: `Print "~qq~q"` after `Graphics3D 640,480,0,2` prints `~qq~q`.
  The batch 5.17 reviewer treated it as settled; it is in no document I read. It may be a documented difference or a fault.
- A program that ends by itself still waits at its end for the window to close when it printed something, unless it is run
  with `--no-wait` (probe `k1.bb` of batch 5.7). The IDE guide says this is the same as Blitz3D, so it is probably by design.
- `ReadAvail` is always 0 for files, even with bytes left, because Bolt has no network streams. `ReadString` with a length
  larger than the bytes left returns a string of the full length padded with zero bytes (up to 64 MB beyond the file).
  Both are by design in the code comments; the pages say so.
- `GammaRed`, `GammaGreen` and `GammaBlue` before any `SetGamma` return index/257 (`GammaRed(255)` gives 0.992), because the
  ramp starts as k and is read as k/257. A test asserts this on purpose, so the page documents it.
- A loose comment: `Camera.IsInView` says "any corner of the box is in the view volume", but a wall of 100 by 100 with no
  corner in view gives 1. The behaviour is sensible; the comment is not.
- The `Stop` command is in the catalog as "Not implemented" (`CommandCatalog` has a special case), but `CodeGen/CommandCall.cs`
  builds it, and it compiles and runs. The catalog now counts it as implemented in System.

## Questions for the owner

1. Should `CopyStream` into a fresh `WriteFile` copy something? It copies nothing now, said to follow `bbstream.cpp`. I did
   not check it against real Blitz3D. A program that opens a new file with `WriteFile` and copies into it would expect a copy.
2. `Not` has the lowest precedence, and `a And Not b` does not compile. This was ruled deliberate: `BlitzGrammar.Expressions.cs:213-218`
   accepts `Not` only at the start of an expression and takes the whole `And`/`Or` chain as its operand, to match Blitz3D's
   parser. It was not checked against real Blitz3D. If real Blitz3D accepts `a And Not b`, this is a compiler fault, and
   valid programs fail to compile. The pages and examples keep clear of the form and say so.
3. Keep the special case that counts `Stop` as implemented? The catalog says it is implemented only because the compiler
   builds it; it does nothing in a program run from Bolt3D (stdin is closed) and pauses only under a debugger in debug mode.
4. Should the `tempdir` fault be fixed? Until then every example that writes a file has no Run button.
5. Should `~q` be an escape for a quote, as in Blitz3D?

## Not done

- **Audio.** Its 19 pages are not written. A sound example needs a real sound file, the media test refuses names of files
  that do not exist, and the examples have no sound files yet. The pages wait for the sounds that the examples project adds
  under `samples/blitz/media/sounds`. Audio is the only name on `PendingCategoryList`. When the pages are written, the
  category leaves the list (check them first with `BOLT_HELP_CHECK="Audio"`).
- **43 commands being implemented on other branches** (sockets and network streams, multiplayer, movies, BSP). Their pages
  are the short "Bolt does not have this command" pages. When a branch merges, the page tests demand a full page (an example is
  required as soon as the command is implemented), so those pages must be rewritten then. Loading of obj and glTF models is
  also in progress elsewhere; the Loading and MD2 pages describe the formats Bolt has today.
- **Nothing was seen on Mac or Linux.** All probes ran on Windows 11. Statements about other systems come from the code
  (the `tempdir` fault, empty `windowsdir` and `systemdir` elsewhere).
- **Examples are compiled by the tests but run only by sample.** Every `bb` block is compiled as a whole program by
  `HelpContentTests`. The writers and reviewers ran the examples from copies (with a frame limit, `--mute --no-wait`), at
  least one in five and all that touch files, and the reviewers ran many more. No test runs the examples.
- Examples that read or draw were looked at as pictures only in some batches (Entity, Mesh, Brush, Texture, Pixel).
  Input examples could not be fed key or mouse input, so what they show live rests on the code.
- Page text is checked by tests for form (sections, parameter names, see-also names, first sentences, media paths), not for
  truth. Truth was checked by writers and reviewers against the code and probes.
- Nothing from Blitz3D's own help, manual or samples was read, and the Original folder was not opened. Where Bolt differs
  from Blitz3D, a page says so only where `docs/blitz-differences.md` says so.

## Statements left unconfirmed by a program

These rest on code comments, `docs/blitz-differences.md` or a test name, not on a program. Writers removed every statement
they could not trace at all.

- Console: the whole key list of `Input`; `Print` scrolling; `Locate` clamping; that `Print` and `Input` ignore `Origin`
  and `Viewport` (the `Origin` part was seen).
- Text: Arial 24 giving `FontWidth` 21 here and 56 in Blitz3D; the 200 pixel cap (see the faults).
- Graphics: `Illegal Graphics3D mode` and `Unable to set graphics mode`; that `SetBuffer` resets `Origin`, `Viewport` and the
  cursor; that `Graphics` frees images and fonts.
- Image: the clockwise direction of `RotateImage`.
- Pixel: lock counting ("locked twice needs two unlocks").
- Input: the direction of `MouseZ`; that `MouseXSpeed` gives the position on its first call; `MoveMouse` keeping a moving
  pointer inside. The joystick pages say only what the code gives (0, 0.0, "No joystick").
- System: the 24 day wrap of `MilliSecs`; empty `windowsdir` and `systemdir` on other systems.
- Bank: "Out of memory" for a huge `CreateBank`.
- Entity: `EntityFX` bits 4, 8 and 16 (except a tube's inside); `EntityOrder` on a camera; the direction of a positive roll;
  negative scale.
- Camera and Light: `LightColor` negative values; `LightConeAngles` defaults and clamps; `LightRange` ignored by directional
  lights; `CameraViewport` of zero height; the out-of-range parts of `CameraClsColor`.
- Mesh: the direction of `v` in `AddVertex`; whether `MeshCullBox` turns and scales with the entity; the front side of
  `UpdateNormals`.
- Brush and Texture: `BrushFX` bits 2, 8, 16 and 32; `TextureBlend` 1 on a texture with alpha and 4; `TextureCoords` 2;
  `TextureFilter` matching the name as written; the frame order of `LoadAnimTexture`.
- 3D world: `AntiAlias` (four samples); `CreateLight` limits of 8 and 32 lights; physics under `UpdateWorld`; the units of
  `PositionEntity`.
- Loading and animation: the `.3ds` axis swap and the `.3ds` and `.b3d` claims (no `.3ds` file was loaded; the `.b3d` files
  have no animation).
- Collision: that the ellipsoid normal is not scaled back; the `CollisionTriangle` tie note.
- Sprite and Terrain: `SpriteViewMode` 3 and 4; `RotateSprite` keeping the facing; `LoadSprite` flag 4 and the relative name;
  memory of `CreateTerrain`; `TerrainDetail`.
- Physics 2D: the top speed of `BodyVelocity`; what wakes a sleeping body; picking from inside a body.
- Physics 2D joints and bodies: a joint ends when `FreeBody` removes a body; the spring limits; `DrawBody` at angle 0.
- Physics 3D: the bounce limit; the hull of at most 64 points; the joint reach; the spring clamp; the error texts of
  `ForceEntity` and `TwistEntity`; that a hit wakes a sleeping body (the pages say only that a push or `WakeEntity` does).
- Not implemented: what the network, multiplayer, movie and BSP commands are for comes from their names and signatures.
- Category introductions: a few behaviours come from XML comments (`UpdateBodies` steps 2D; 3D bodies move as the world
  updates).

## How the work was done

- Tasks 1 to 4 and 6 changed the catalog and the viewer (origin rule, categories, category pages, the page rules and their
  tests), wrote the 37 introductions, and brought the 53 older pages of Bolt's own commands up to the rules. Task 6 wrote the
  48 short pages for commands that Bolt does not have. Task 7 is this report and the guide.
- Task 5 was 27 batches of pages, run three at a time in the same tree. Each had one writer, who read the code
  and the tests, ran probe programs and examples with `bolt run --mute`, and checked the pages with `BOLT_HELP_CHECK`.
  Writers did not build, commit or edit the tests or this report. The batches are numbered 5.1 to 5.30; 5.15 (Audio) is
  deferred.
- Each batch had a reviewer who had not written the pages. The reviewers traced each statement to code, quoted the line,
  ran examples and probes, and fixed what was wrong. All 27 reviews ended in "Approved", after a fix round in one case
  (batch 5.19, whose Vertex pages were hollow) and after the reviewers' own fixes. The ledger records roughly 55 fixes
  made by reviewers or the controller, such as a false claim that a command "needs a window" on 14 Input pages, four false
  statements on Brush and Texture pages, and seven on Sprite and Terrain pages.
- The controller ran the tests and committed after each reviewed batch, and un-pended the category from
  `PendingCategoryList`.
- The model was Sonnet for implementers, writers and reviewers, Haiku for small single-file fixes, and Opus for the controller.
  The final whole-branch review was still to come when this was written.
