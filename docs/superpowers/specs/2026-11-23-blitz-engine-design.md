# A Blitz3D-compatible .NET engine: overall architecture and Milestone 0

Date: 2026-11-23
Status: draft, awaiting approval
Supersedes: the earlier "brutal-raylib" design of the same date (Raylib
clone on BRUTAL), which was dropped when the real goal came out.

Items marked **(decided)** were chosen by the project owner. Items marked
**(my call)** were filled in by the design author and are open to
correction.

## Intent and why

The owner's goal is to compile and run Blitz3D programs on .NET, using a
compiler that turns Blitz BASIC source into expression trees compiled just
in time. That needs a stable engine underneath. Raylib was tried as that
base and was awkward: for 3D it keeps pushing the caller down to low level.

So this project is one engine with two faces:

- a .NET library a C# developer can use directly, as easy as Raylib is for
  2D but with an equally easy 3D world on top;
- a Blitz3D compiler whose programs run on the same engine, with a few
  language additions (notably for shaders) to come later.

## Definition of done **(decided, scoped by my call)**

The programs that ship with Blitz3D compile and run on this engine.

The Blitz3D source release (https://github.com/blitz-research/blitz3d,
zlib licence) carries them under `_release/`: 21 runnable programs in
`samples/mak` (Mark Sibly's own), about 65 more from other authors under
`samples/`, 33 tutorial programs, and three small games. **(my call)** The
primary finish line is the 21 `samples/mak` programs running correctly; the
remaining samples, tutorials and games are the second finish line. "Runs
correctly" means: compiles without source changes, does not crash, and
looks and behaves like the original to a person comparing them side by
side. Pixel-identical output is not required.

## Goals

- Blitz3D source compatibility for the language and the command set the
  bundled programs use. **(decided)**
- Easy to use from C#, idiomatic C#, user owns the game loop. **(decided)**
- The user can skip any abstraction and do it their own way: every layer
  is public and supported. **(decided)**
- Two built-in looks: a default that imitates DirectX 7, and a modern
  "ubershader" in the style of 2010 to 2015 games. **(decided)**
- Work proceeds in parallel tracks wherever tracks are independent.
  **(decided)**

## Non-goals

- Raylib API compatibility, in names or structure.
- More than one graphics API. OpenGL only until the finish line is
  reached. **(my call)** The thin drawing layer keeps a later backend
  possible.
- For the first finish line **(my call)**: Blitz networking (DirectPlay
  commands), calling external DLLs (userlibs / `.decls`), the Blitz IDE, a
  graphical debugger, BlitzPlus GUI commands. If a `samples/mak` program turns out to
  need one of these, that is raised with the owner.
- Android and iOS. The owner asked whether they are possible; they are
  not planned. Two facts are recorded so the door stays open **(my
  call)**: Silk.NET 2.x does target both, through SDL windowing and OpenGL
  ES; and iOS forbids just-in-time compilation, so compiled expression
  trees would fall back to .NET's much slower interpreter there, which
  affects the Blitz face but not the C# face. To keep a mobile port cheap,
  the built-in shaders and the Draw layer stay within what OpenGL ES 3.0
  can also express. Not verified by building anything.
- Binary compatibility with Blitz3D executables or its runtime DLL.
- An editor.

## Anti-goals

- A C# API that reads like transliterated BASIC. Blitz command names live
  only in the compiler's command table.
- Private shortcuts between layers. If the world layer can do something,
  a user of the layer below can do it too.
- Blitz programs that need editing to run.
- Ceremony before the first pixel.

## Constraints

- Bindings: Silk.NET 2.x (2.23 at time of writing) for OpenGL, GLFW
  windowing and input, OpenAL, and Assimp (Assimp dropped on 2026-11-27: see
  Packages). **(decided)** Its 2.x line is in
  low-maintenance mode while a 3.0 with a different API is developed, so
  all Silk.NET use stays behind internal seams (drawing layer, window and
  input, audio device, model import) to keep a future port contained.
- One platform at a time: Windows, then Linux, then macOS. **(decided)**
  Every milestone is built and proven on Windows only. The other platforms
  are later passes. Avoid needless Windows-only assumptions meanwhile.
- When a dependency is missing or broken for something needed, stop that
  piece, notify the owner with the options, and wait for the decision. No
  workaround first. Unrelated work carries on. **(decided)**
- .NET 10. **(my call)**
- OpenGL 3.3 core profile. **(my call)** Enough for both built-in looks
  and cheap for the later Linux and macOS passes.
- Public API is safe C#: no pointers in public signatures. **(my call)**
- Blitz3D's source is the reference for exact behaviour. It is zlib
  licensed; reading it and porting logic from it is allowed with
  attribution. The licence of the bundled sample media (models, textures,
  sounds by various authors) is unclear, so samples are fetched from the
  Blitz3D repository for testing and are not copied into this repository
  until the owner says otherwise. **(my call)**

## Approaches

Three questions were settled in conversation.

**What to build on the way to the goal.**

1. *A Raylib clone first, Blitz later.* The original request. Dropped:
   Raylib's 3D stops at "draw this mesh", which is the very gap the owner
   hit, and the finish line is defined by Blitz3D's command set, not
   Raylib's.
2. *One engine shaped by Blitz3D's model, with a C# face and a Blitz face
   (chosen).* The immediate-mode part of the old design survives as the 2D
   and low-level layers. Milestones are ordered by which sample programs
   they make run.
3. *A Blitz runtime only, no public C# API.* Smallest, but the owner wants
   the engine usable directly from .NET.

**How graphics reach the GPU.** A narrow internal drawing layer in the
style of Raylib's `rlgl` (chosen earlier, still stands) rather than a full
portable GPU abstraction. With one backend its job is now to isolate
Silk.NET, not to serve two APIs.

**Which bindings.** Silk.NET (chosen) over BRUTAL. Silk.NET brings Assimp,
which reads the model formats the samples use (`.x`, `.3ds`, `.md2`,
`.b3d`); it is MIT with no conditions, where BRUTAL requires its logo at
the start of every program, including every compiled Blitz program; and
what is needed from it is old, stable technology. The cost is the 2.x
maintenance situation noted under Constraints.

## Architecture

Working name `Bolt` for packages and namespaces; the real name is the
owner's to choose. **(my call)**

### The layers **(decided in outline; details my call)**

```csharp
using var window = new Window(1280, 720, "Hello");
var world = new World();
var cube = world.CreateCube();
cube.Position = new(0, 0, 5);
var camera = world.CreateCamera();

while (window.IsOpen)
{
    cube.Turn(0, 60 * window.DeltaTime, 0);
    using var frame = window.BeginFrame(Color.Black);

    world.Render(frame);                            // top: the world
    frame.DrawMesh(mesh, material, transform);      // middle: no world
    frame.Draw(vertices, indices, shader, uniforms);// bottom: your shader
    frame.DrawText(font, "hi", new(10, 10), Color.White); // 2D
}
```

| Layer | What it is | Built on |
|---|---|---|
| World | Blitz3D's model: entities in a hierarchy (pivots, meshes with surfaces, cameras, lights, sprites, terrain, later animated and loaded models), brushes and textures, collisions and picking, `Update` and `Render` | Mesh layer |
| Mesh | Meshes, materials, a camera and lights passed explicitly; immediate 3D drawing | Draw layer |
| 2D | Shapes, images, text, pixel access to images and the screen | Draw layer |
| Draw | Vertex and index data, textures, render targets, shaders with uniforms, blend, depth and cull state, batching | internal GPU seam over Silk.NET OpenGL |

Each layer is public. Each is implemented only with the public API of the
layer below it.

Shared conventions, carried over from the earlier design **(my call)**:

- Resources (`Texture`, `Font`, `Mesh`, `Shader`, `Sound`, ...) are
  disposable objects made by static `Load`/`Create` methods.
- Drawing happens on a `Frame` from `window.BeginFrame`; disposing it
  presents. Drawing outside a frame cannot be written.
- One process-wide graphics device, created with the first window. Resource
  calls before a window exists throw with a clear message. The device owns
  its own hidden OpenGL context and lives until the process ends or an
  explicit shutdown; each window's context shares with it. Resources
  therefore survive a window being disposed and another created, which
  Blitz's `Graphics` being called more than once needs. Two windows open
  at the same time is allowed for by this shape but only one is required
  to work until a milestone says otherwise.
- Input is polled from the window (`window.Keyboard`, `window.Mouse`,
  `window.Gamepads`).
- Colours are 8-bit, written as given with no gamma conversion in the
  Classic look and in 2D; alpha is straight.
- Failures the user can cause throw exceptions that say what to do.
  Forgotten resources are freed safely on the window thread; they are
  reported only when diagnostics are on (debugger attached, or a switch).
- Vector and matrix types are `System.Numerics`. **(my call)** Silk.NET
  interoperates with them and they are what C# developers already know.
- Coordinate conventions follow Blitz3D: left-handed, Y up, Z into the
  screen, angles in degrees at the World layer. **(my call)** The compiler
  then needs no conversion and C# users get the same documented behaviour
  as the Blitz manual.

### The two looks

- **Classic** (default): one shader imitating Blitz3D on DirectX 7.
  Per-vertex lighting with ambient, directional, point and spot lights;
  fog; vertex colours; multiple texture layers with Blitz's blend modes
  (alpha, multiply, add, and so on); the texture flags (colour, alpha,
  masked, mipmapped, clamp, sphere map, cube map); entity effects
  (full-bright, vertex colour, flat shading, no fog, no backface culling);
  entity blend modes and alpha. Blitz programs always get Classic unless
  they opt out through a future language addition.
- **Modern**: one shader in the 2010 to 2015 style. **(my call on the
  list)** Per-pixel lighting, normal and specular maps, shadow maps for
  directional and spot lights, HDR rendering with bloom and tone mapping.
  Detailed in its own design when its milestone comes.
- **Custom**: user shaders through the Draw layer. One shader language,
  GLSL, since there is one backend.

A material names its look, so a scene can mix them.

### The Blitz face

- **Compiler**: turns Blitz3D source into `System.Linq.Expressions` trees
  that are compiled and run in process. **(decided)** A command-line host
  runs a `.bb` file: `bolt run game.bb`. **(my call)**
- **Parsing with Sprache (decided).** The grammar is written with the
  Sprache parser-combinator library, directly over characters; there is no
  separate lexer stage. The parsers produce expression trees without a
  hand-written intermediate tree to walk afterwards.
- **The context (decided in outline; the shape below is my call).** A
  `Context` object is what lets a parser result become an expression. It
  owns the variables of one scope and answers "give me the variable called
  `x#`": it returns the existing one or creates it, with the type taken
  from the suffix, which is exactly Blitz's rule that a variable exists
  from its first use. There is one global context per program and one per
  function, chained so a function sees `Global`s; it also resolves
  functions, `Dim` arrays, types, labels and commands by name.
  Blitz allows a function to be called, and a label jumped to, before its
  definition appears, so a name cannot always be resolved at the moment it
  is parsed. Each Sprache parser therefore returns a small deferred
  builder, in effect a `Func<Context, Expression>` that also carries its
  source position. Parsing the file yields the builders; declarations
  (functions, types, `Dim`, labels, `Data`, constants) are registered in
  the context first; then the builders are run against the context to
  produce the trees. This keeps the owner's "expression trees straight
  from the parser" while making forward references work.
- **Known trade-offs of Sprache**, accepted with the choice: its error
  messages are terse and need wrapping to give useful file, line and
  column; and it backtracks, so parse speed is measured in Milestone 0.
  If either turns out unworkable on the real corpus, that goes to the
  owner as a decision, not a silent swap.
- **`Stop`, `DebugLog` and a minimal debugger (owner's suggestion; scope my
  call).** Blitz3D's keywords for this are `Stop`, which halts into the
  debugger, and `DebugLog`, which writes a debug message. Both are
  implemented. Programs run in one of two modes, as in Blitz3D. In debug
  mode `Stop` pauses the program and opens a console prompt showing the
  current file and line and the variables of the current context, with
  commands to inspect a variable, continue, step to the next statement,
  and quit; a key can also break into a running program. In release mode
  `Stop` does nothing and no checks are compiled in. This works because
  every builder carries its source position and the context knows every
  variable. The prompt arrives with code generation in Milestone 1.
  A graphical debugger and the Blitz IDE remain out of scope.
- **Language coverage**: everything the bundled programs use. Typed
  variables with `%`, `#`, `$` and `.Type` suffixes; `Global`, `Local`,
  `Const`, `Dim` arrays and Blitz arrays; `Type` definitions with the
  per-type object list (`New`, `Delete`, `First`, `Last`, `After`,
  `Before`, `Each`, `Insert`); functions; `If`, `Select`, `For`, `While`,
  `Repeat`; `Goto`, `Gosub`, `Return`; `Data`, `Read`, `Restore`;
  `Include`; the implicit conversions between integer, float and string.
- **Command table**: each Blitz command is a small static method that
  calls the engine's public C# API. Blitz hands out integers for entities,
  images, sounds and so on; a handle table in the Blitz runtime maps those
  integers to engine objects. The engine itself knows nothing about
  handles.
- **Blitz runtime behaviours** that are not engine features live here too:
  `Graphics`/`Graphics3D` creating the window mid-program, `Flip`,
  front and back buffer selection, `MilliSecs`, timers, `Delay`, the
  DirectInput key scancodes Blitz programs use, file and bank commands,
  string and maths commands.
- The compiler and command table are a separate package from the engine.
  The engine has no dependency on them.

**Shaders from Blitz code (decided).** Blitz programs must be able to load
and set shaders. This is done with new commands in the command table, not
new syntax, so the language itself stays Blitz3D's. **(my call on the
form)** The intended set, detailed in Milestone 5's design: load a shader
from GLSL files, free it, apply it to an entity, surface or brush, set its
parameters by name (float, vector, colour, matrix, texture), and switch an
entity or the whole world between the Classic and Modern looks. New
command names must not collide with any existing Blitz3D command or with
identifiers used in the bundled programs; the command inventory from
Milestone 0 is used to check that. Because these commands are thin calls
onto the public C# API like every other command, nothing about them needs
deciding before Milestone 5.

Expression trees cannot define new .NET types and have no direct `Gosub`.
The intended shapes are a generic runtime object for `Type` instances, a
return-address stack with a dispatch switch for `Gosub`, and delegates
resolved through a table so functions can call each other in any order.
Whether these hold up is tested by a throwaway spike in Milestone 0. If
they do not, the fallback (emitting IL directly) goes to the owner as a
decision, since expression trees were their choice.

### Packages **(my call)**

| Package | Contents |
|---|---|
| `Bolt` | Window, input, Draw layer, 2D, Mesh layer, World, both looks |
| `Bolt.Audio` | Sound and music over OpenAL. No graphics dependency |
| (dropped) `Bolt.Import` | Decided 2026-11-27: no Assimp. Blitz3D's own formats (`.x`, `.3ds`, `.b3d`, `.md2`) are loaded by our own loaders in the scene layer; modern formats, when wanted, come through a managed glTF library |
| `Bolt.Blitz` | Compiler, command table, Blitz runtime |
| `bolt` (tool) | Command-line host for `.bb` files |

## Roadmap

Ordered by which programs run at the end of each milestone. Tracks in the
same milestone are independent of each other.

| Milestone | Engine track(s) | Compiler track | Runs at the end |
|---|---|---|---|
| 0 (done) | Window, input, Draw layer, 2D shapes, images, text | Front end parses every bundled `.bb` file; expression tree spike | A C# 2D sample; nothing in Blitz yet |
| 1 (done) | 2D completeness: image buffers, pixel access, masks, fonts | Code generation; core, maths, string, 2D and input commands | Text-only and 2D programs from the tutorials |
| 2 (done) | Mesh layer, World basics (primitives, camera, lights, textures), Classic look | 3D commands as the engine gains them | `mak/primitives`, `mak/lights`, similar: seven `mak` programs |
| 3 (done) | Parallel: our own model loaders (`.x`, `.3ds`, `.b3d`, `.md2`; no Assimp); animation (bones and MD2 frames in the shader); Blitz3D's collisions and picking, ported; terrain, sprites, planes, mirrors; real cube maps; audio (`Bolt.Audio` over OpenAL) | Commands for each: 3D all but the BSP commands, audio 17 of 17 | **First finish line: all 21 `samples/mak`** (reached) |
| 4 | Taken into Milestone 3: the first finish line moved there (2026-11-27) | | |
| 5 | Water parts, normal maps, shadows and post effects in the standard look (owner, 2026-12-03; design `2026-12-03-m5-effects-design.md`) | New commands for each | The island demo |
| 6 | Remaining samples, tutorials, games | Same | **Second finish line** |
| later | Linux pass, then macOS pass | | |
| later | The HDR "Modern look" and custom shaders on meshes (were Milestone 5 until 2026-12-03) | Commands to load and set mesh shaders | |
| desired later | A physics library (Jolt, Bullet or similar) for the engine, beside Blitz3D's own collisions (owner, 2026-11-27) | New commands if Blitz code should reach it | Real physics for new games |
| desired later | Modern model formats through a managed glTF library (owner, 2026-11-27) | `LoadMesh` could accept them | |
| future | | `--strict` compile mode rejecting undocumented-but-tolerated syntax; warnings in lenient mode | Stricter checking for new code |
| possible later | | Export step: print the finished expression trees as C# and compile with Roslyn | Compiled games as `.dll`/`.exe` files; IDE debugging of `.bb` source |

**Known work for the Linux and macOS passes (noted at the end of Milestone 2, 2026-11-26; not built).** The
renderer targets OpenGL 3.3 core within GL ES 3.0, but these points still assume desktop OpenGL on Windows:
- The shaders say `#version 330 core`; an OpenGL ES variant needs `#version 300 es` and precision qualifiers.
- The context request is hard-coded to desktop OpenGL 3.3 core.
- `Frame.Blit`'s OpenGL ES limits (a multisampled side needs equal rectangles; a multisampled target cannot be the
  destination) are documented but surface as GL errors rather than clear exceptions.
- Antialiased `World.Render` into the window resolves a multisampled target straight into the window, which on
  OpenGL ES needs identical formats on both sides.
- `TextureLoader` lower-cases full paths for its cache key (as Blitz3D does on Windows), so two files differing only in
  case collide on a case-sensitive file system.

**Possible later export through Roslyn (noted 2026-11-23, owner's request).**
Expression trees stay the compiler and the thing that runs programs
**(decided: they are the point of the project, not only a means)**. They
cannot be saved to a file or carry debug information on .NET 10. A later,
optional add-on could walk the same finished trees, print them as C#, and
compile that with Roslyn when a game is exported or debugged in an IDE.
This looks feasible because code generation is already flat (loops are
labels and jumps, every variable sits at the top of its function), which
is the shape C# accepts with plain `goto`. Unverified: it needs a spike
before it is planned, and the conformance tests would have to show both
paths behave identically.

**Compatibility policy and a future `--strict` mode (decided by the owner,
2026-11-24).** Documented Blitz behaviour is matched exactly. The compiler
is lenient by default: syntax that real Blitz3D's compiler accepts with a
well-defined result is accepted with the same result even where the manual
does not document it (first case: `Field name = value`, accepted and
ignored). Runtime memory accidents (code that only works on real Blitz3D
because an invalid access happens not to crash) are not imitated: they are
Blitz runtime errors. Each tolerated construct is marked in the grammar with
the phrase `lenient: accepted as in Blitz3D` and listed in
`docs/blitz-differences.md`. A `--strict` option (and
`BlitzRunOptions.Strict`) that rejects the tolerated constructs, and
warnings for them in lenient mode, are for a future version; nothing of
that is built yet.

Each milestone after 0 gets its own short design before it is built. The
first task of Milestone 2 onward is a survey: which commands each target
program uses, so work is ordered by what unlocks the most programs.

## Milestone 0 in detail

Two tracks with no dependency on each other. They can be built at the same
time by different people or sessions.

### Track A: engine foundations

At the end there is:

- `Window`: size, title, `IsOpen`, `Close()`, `DeltaTime`, `Time`, `Fps`,
  vsync and target frame rate, resize, `Dispose`.
- Input, polled: keyboard (`IsDown`, `WasPressed`, `WasReleased`), mouse
  (position, delta, buttons, wheel), gamepad (buttons, axes, connected).
- The internal GPU seam over Silk.NET OpenGL, and the public Draw layer:
  textures (create from pixels, update a region, filter and wrap),
  render targets, shaders from GLSL source with uniforms, vertex and
  index submission, blend modes, scissor, depth test and write, culling,
  viewport, clear. **(my call)** Sized for the Mesh layer that comes next,
  not just for 2D, so Milestone 0 also includes: caller-defined vertex
  layouts (the Mesh layer needs normals and two texture coordinate sets),
  several textures bound per draw, mipmaps, depth attachments on render
  targets, depth state and culling. Each needs only a unit test or a
  minimal sample here. Cube maps wait for Milestone 2. The seam is
  internal and may grow by addition later; what must not happen is a
  restructuring of it.
- A batcher inside the Draw layer for 2D: one vertex format (position,
  texture coordinate, colour), a 1x1 white texture so shapes and images
  share batches, a new draw command when texture, shader, blend or
  scissor changes, no per-frame managed allocation.
- 2D on `Frame`: rectangle, line, triangle, circle/oval, filled and
  outlined; `DrawTexture` with source rectangle, destination, rotation,
  origin and tint; `DrawText`.
- **(my call)** This 2D layer is the one Blitz's 2D commands will call in
  Milestone 1, so its pixel rules are fixed now. The API takes floats, but
  whole-number coordinates land on exact pixels: a rectangle at (10, 10)
  sized 5 by 5 fills exactly those 25 pixels, and lines and outlines are
  one pixel wide with both end points drawn. No antialiasing. 2D texture
  drawing defaults to nearest filtering. Window size and all coordinates
  are physical pixels, whatever the display scaling. `BeginFrame()` with
  no colour begins a frame without clearing. Whether what was drawn
  survives a present (Blitz's `Flip` without `Cls`) is settled in
  Milestone 1's design.
- `Texture.Load(path)` and `Texture.Create(width, height, pixels)`.
  Image decoding and font rasterisation use a pure .NET library.
  **(my call)** StbImageSharp and StbTrueTypeSharp are the intended ones
  (public domain ports, no native payload); the builder confirms they
  cover BMP, PNG, JPG and TrueType.
- `Font.Load(path, size)` and a built-in default font, so text works with
  no asset.
- `Color`, `Rect`.
- `samples/`: hello window, shapes, a sprite moved with the keyboard, text.

### Track B: compiler front end

At the end there is:

- A Sprache grammar for the whole Blitz3D language whose parsers return
  deferred builders as described under "The Blitz face", with error
  messages that carry file, line and column. Every builder keeps its
  source position, for runtime errors and the debugger later.
- The `Context` type with declaration registration and name resolution:
  declared functions, `Dim` arrays, types, labels and constants, so that
  `name(...)` is known to be an array access, a user function or a
  command call, and jumps to missing labels are reported. In Milestone 0
  the builders are run far enough to prove every name in the corpus
  resolves; commands are resolved against a table generated from
  Blitz3D's own runtime symbol list (the `rtSym("...")` entries in its
  `bbruntime/*.cpp` files, which give each command's name, return type
  and parameters). **(my call)** Producing the
  final typed expression trees, with implicit conversions, belongs to
  Milestone 1.
- Parse time for the whole corpus and for the largest single file is
  measured and reported.
- The parser must accept the corpus. Matching Blitz3D's rejections exactly
  is not required; a small set of negative tests covers obvious errors
  (unclosed blocks, unknown labels, malformed expressions).
- `Include` resolution.
- A test that fetches the Blitz3D repository at a pinned commit and parses
  every `.bb` file under `_release/` (347 files), with zero failures as the
  target. Any file that fails because of something outside the language
  (for example a BlitzPlus-only construct) is listed and raised.
- A command inventory generated from that corpus: every command called by
  each program, and counts across all programs. This drives the order of
  work in later milestones and is checked in as a report.
- The expression tree spike (throwaway): a hand-built tree for a small
  program that exercises `Gosub`/`Return`, a `Type` with `New`, `Each` and
  `Delete`, two functions that call each other, a `Dim` array and a
  `Goto` out of a loop. The result is a yes or no on the intended shapes,
  with notes. **(my call)** "Yes" requires all four: the program gives the
  right output; a runtime error (for example a null object access) can be
  reported with its Blitz source line; a generated main program of about
  5,000 statements in one lambda compiles in under two seconds; and a
  tight arithmetic loop and a loop of calls between functions each run
  within three times the speed of the same thing written in C#. The
  numbers are measured and reported either way, and any "no" goes to the
  owner.

Blitz3D's own parser (`compiler/` in its repository) is the reference for
grammar questions.

### Testing

- Unit tests for everything with no GPU: batcher output against a fake
  GPU seam, input state transitions, colour and rectangle maths, lexer and
  parser cases.
- The corpus parse test above.
- One smoke test that opens a real window, draws a known frame, reads
  pixels back and checks a few points within a small tolerance. Runs
  locally on Windows.

### Out of Milestone 0

Code generation, any Blitz command, 3D, either look, audio, model import,
NuGet publishing, Linux and macOS.

## Left to the builder

- Member list of the internal GPU seam and of the public Draw layer,
  within what is listed above.
- Batcher internals and buffer sizes.
- The exact shape of the deferred builders and of `Context`, and how the
  Sprache grammar is organised, within what "The Blitz face" describes.
- Solution and folder layout, test framework, build scripts.
- How the corpus is fetched and cached for tests.
- Overloads of the 2D draw methods beyond those named.

## To verify early in the plan

Each is a gate that ends in "works" or "notify the owner and wait".

- Silk.NET 2.23 on .NET 10 on this Windows machine: a GLFW window with an
  OpenGL 3.3 core context, keyboard, mouse and gamepad input.
- StbImageSharp and StbTrueTypeSharp cover the needed formats.
- Sprache's current release runs on .NET 10, reports positions, and parses
  a few of the larger bundled programs in acceptable time.
- The Blitz3D repository's `_release/` tree is fetchable at a pinned
  commit and contains the sample sources as described.
