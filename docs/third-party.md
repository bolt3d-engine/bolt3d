# Third-party packages

The NuGet packages the shipped assemblies (`src/`) reference, with the licence each package declares in its nuspec
(read from the local NuGet cache after restore). Test-only packages (xUnit, the test SDK, coverlet) are not shipped and
are not listed.

| Package | Version | Licence | Used by | What for |
|---|---|---|---|---|
| Silk.NET.OpenGL | 2.23.0 | MIT | `Bolt` | OpenGL binding: all drawing |
| Silk.NET.Windowing | 2.23.0 | MIT | `Bolt` | the window and its loop (brings Silk.NET.GLFW: MIT) |
| Silk.NET.Windowing.Glfw | 2.23.0 | MIT | `Bolt` | the GLFW back end of the window, registered by hand (`Window`) |
| Silk.NET.Input | 2.23.0 | MIT | `Bolt` | keyboard, mouse and joystick input |
| Silk.NET.Input.Glfw | 2.23.0 | MIT | `Bolt` | the GLFW back end of input, registered by hand (`Window`) |
| Ultz.Native.GLFW (via Silk.NET.GLFW) | 3.4.0 | Zlib | `Bolt` | the native GLFW library |
| StbImageSharp | 2.30.16 | Unlicense OR MIT | `Bolt` | decoding images for textures |
| StbTrueTypeSharp | 1.26.13 | Unlicense OR MIT | `Bolt` | rasterising TrueType fonts |
| SharpGLTF.Core | 1.0.7 | MIT | `Bolt` | reading glTF 2.0 models (`.gltf`, `.glb`), fully managed |
| Sprache | 2.3.1 | nuspec gives a licence URL only (`github.com/sprache/Sprache/blob/master/licence.txt`) | `Bolt.Blitz` | parser combinators |
| Silk.NET.OpenAL | 2.23.0 | MIT | `Bolt.Audio` | OpenAL binding: sound output (brings Silk.NET.Core: MIT) |
| Silk.NET.OpenAL.Extensions.Creative | 2.23.0 | MIT | `Bolt.Audio` | OpenAL's effects extension (EFX): muffling and reverb, with OpenAL Soft's reverb presets |
| Silk.NET.OpenAL.Soft.Native | 1.23.1 | LGPL-2.0-or-later | `Bolt.Audio` | the native OpenAL Soft library (`soft_oal.dll`, `libopenal.so`, `libopenal.dylib`) |
| NLayer | 3.0.1 | MIT | `Bolt.Audio` | decoding MP3 (and MP2) files, fully managed |
| NVorbis | 0.10.5 | MIT (licence file in the package; the nuspec points to it) | `Bolt.Audio` | decoding Ogg Vorbis files, fully managed |
| BepuPhysics | 2.5.0-beta.33 | Apache-2.0 | `Bolt.Physics` | rigid-body physics in 3D, fully managed; prerelease, pinned exactly |
| BepuUtilities (via BepuPhysics) | 2.5.0-beta.33 | Apache-2.0 | `Bolt.Physics` | rigid-body physics in 3D, fully managed; prerelease, pinned exactly |
| Aether.Physics2D | 2.2.0 | MS-PL | `Bolt.Physics` | rigid-body physics in 2D, fully managed |

The media of the example programs (pictures, sounds, models) are not packages and not covered here: they belong to their authors and are listed with their licences in `samples/blitz/CREDITS.md` (and the `CREDITS.md` of the island, the level, the shark and each game), and each work's folder has its `AUTHOR.txt` and `LICENSE.txt`; the notice is `samples/blitz/MEDIA-LICENCE.md`.

## Aether.Physics2D and the MS-PL

The Microsoft Public License allows the library's binary to be used freely, in any program, commercial or not. What
it asks covers the binary too: whoever distributes any part of the library keeps its copyright, patent, trademark and
attribution notices (3(C)); source, whole or in part, may be redistributed only under the MS-PL, and a compiled form
only under a licence that complies with the MS-PL (3(D)). Bolt does not redistribute Aether's source; it references
the NuGet package, and a program built on Bolt ships `Aether.Physics2D.dll` as it is. This is a note on the reasoning,
not legal advice.

Exported games (`bolt export`) carry it in two ways. In the app with .NET inside it is inside the single-file
executable, unchanged: the trimmer is told to leave it whole and copy it as the package ships it, and a test checks that
the package's file is in the app byte for byte. A native app has it compiled in, with the rest of the program, so it no
longer ships as `Aether.Physics2D.dll`. **The review of what the MS-PL asks in that case is open**: it has to be done,
and this page revised, before native export is released. Every exported app has `LICENSES.txt`, which includes
Aether.Physics2D's notice and licence.

## OpenAL Soft and the LGPL

OpenAL Soft is the one package under a copyleft licence (the nuspec sets `requireLicenseAcceptance`). It is accepted
on these grounds:

- The package holds only prebuilt native libraries, one per platform (`runtimes/<rid>/native/`); no LGPL source or
  managed code is compiled into any Bolt assembly.
- Bolt does not link against it: Silk.NET loads the library by name at run time (`AL.GetApi(soft: true)`), so it ships
  as a separate file next to the program, which a user can replace with their own build of OpenAL Soft, as the LGPL
  requires of a dynamically linked library.
- If the library is missing or fails to load, `Bolt.Audio` runs silently (`AudioDevice.IsAvailable` is false), so
  replacing or removing it never breaks a program.

Anyone distributing a program built on Bolt with sound ships `soft_oal.dll` (or the platform's equivalent) as that
separate, replaceable file, with the LGPL text and where its source is to be had (OpenAL Soft 1.23.1,
`github.com/kcat/openal-soft`). This is a note on the reasoning, not legal advice.

## Fonts

Two fonts are embedded in `Bolt.dll` as they were downloaded, unchanged, so every program built on Bolt and every
exported game carries them.

| Font | Version | Licence | Copyright | Files | What for |
|---|---|---|---|---|---|
| Inter, `github.com/rsms/inter` (release v4.1, `Inter-4.1.zip`, `extras/ttf/`) | 4.1 | SIL Open Font License 1.1 | The Inter Project Authors, 2016 | `src/Bolt/Text/Assets/Inter-Regular.ttf`, `Inter-SemiBold.ttf` | the GUI's font (`Font.LoadGui`; the theme font names `gui`, `gui-semibold`, `Inter` and `Inter SemiBold`) |
| ProggyClean, `github.com/bluescan/proggyfonts` | - | MIT | Tristan Grimmer, 2004, 2005 | `src/Bolt/Text/Assets/ProggyClean.ttf` | the built-in font (`Font.Default`, the theme font name `builtin`) |

The licence texts are beside the files: `src/Bolt/Text/Assets/Inter.LICENSE.txt` (Inter's copyright line and the full
OFL, as the release ships it) and `src/Bolt/Text/Assets/ProggyClean.LICENSE.txt`. The OFL lets the font be embedded
in and sold with any software, provided the copyright notice and the licence go with it and the font is not sold by
itself; it ships unchanged, so no reserved font name is touched. Inter's own name records carry its notice too
("Copyright 2016 The Inter Project Authors" and the OFL line). Every exported app's `LICENSES.txt` has both fonts'
notices and licence texts (made from `src/Bolt.Export/Licences/packages.txt`; tests in `ExportCommandTests` check
them). Every other build of a program on Bolt (a C# program's `dotnet build` or `dotnet publish`, the IDE, the Bolt3D
package's content files) gets both licence files in its output folder as `licenses/Inter.LICENSE.txt` and
`licenses/ProggyClean.LICENSE.txt` (`src/Bolt/Bolt.csproj`; `GuiFontTests` checks them). This is a note on the
reasoning, not legal advice.

## Ported source code

Two parts of Bolt are ports of someone else's source, not packages.

| Source | Licence | Copyright | Ported into |
|---|---|---|---|
| pl_mpeg, `github.com/phoboslab/pl_mpeg` | MIT | Dominic Szablewski | `src/Bolt.Video` |
| Blitz3D, `github.com/blitz-research/blitz3d`, commit `6beb288cb5962393684a59a4a44ac11524894939` | zlib/libpng | Blitz Research Ltd, 2013 | parts of `src/Bolt` and `src/Bolt.Blitz` |

### pl_mpeg

What was ported: the bit buffer, the demuxer, the MPEG-1 video decoder and the colour conversion. What was not: the
MP2 audio decoder (NLayer decodes the sound) and seeking. The port is bounds-checked C# with no `unsafe` code. The
notice and the MIT permission text are at the head of each ported file. The owner approved the port on 2026-12-06.

### Blitz3D

Bolt runs Blitz3D programs the way Blitz3D does, so parts of it follow Blitz3D's C++ source closely, rewritten in C#.
Among them:

- in `src/Bolt/Scene`: the model loaders (`.x`, `.3ds`, `.b3d`, `.md2`) and the Quake 3 level reader, animation,
  collisions and picking, terrain, mesh operations, and the table of MD2 normals;
- in `src/Bolt.Blitz`: the pixel rules of the 2D drawing commands, image transforms and image collisions, the random
  number generator, and the rules of the language itself (reading, types and evaluation order).

The comments in a file name the Blitz3D source file it follows (`loader_b3d.cpp`, `gxcanvas.cpp` and so on); a name can
also mean only that the behaviour was checked there. These parts are altered versions and must not be taken for the
original software. The zlib/libpng licence allows this and asks that its notice stays with the source: it is at the end
of [`NOTICE`](../NOTICE), which also ships beside the IDE.

### Test clips

The clips used by the tests and the sample are generated with FFmpeg's test sources (`tools/MovieClips/make-clips.sh`)
and contain no third-party content.

## Sample media

The IDE's build copies `samples/blitz` beside the application as `examples/` (`tools/Bolt.Ide/Bolt.Ide.csproj`), so
all the example media made by others ship with it, each work with its `AUTHOR.txt` and `LICENSE.txt` and listed in the
credits named above. Two folders have a notice of their own:

| Folder | What | Licence | Notice |
|---|---|---|---|
| `samples/blitz/island/media/` | models, textures, sky and sounds of the island demo, from OpenGameArt.org | CC0 and CC-BY (3.0, 4.0) | `samples/blitz/island/CREDITS.md` |
| `samples/blitz/level/media/oa_dm1/` | OpenArena's Quake 3 level `oa_dm1.bsp` and its 25 textures, from Debian's `openarena-maps`, `openarena-textures` and `openarena-data` 0.8.5split-14 | GPL-2.0-or-later | `samples/blitz/level/CREDITS.md` and the GPL text in `samples/blitz/level/media/oa_dm1/LICENSE.txt` |

The level is data that the example `level` reads with `LoadBSP`; no Bolt assembly contains or links any of it. Whoever passes
the folder on keeps `LICENSE.txt` and `AUTHOR.txt` with it; the example's `CREDITS.md` says where the level's source (`oa_dm1.map`) is to be
had. This is a note on the reasoning, not legal advice.

## The IDE (`tools/Bolt.Ide`)

The packages of the `net10.0` target in `tools/Bolt.Ide/obj/project.assets.json` that the engine's table above does not
already list, direct and transitive, with the licence each nuspec declares (read from the local NuGet cache). The
packages the engine's table lists, and the engine's own projects, are not repeated. Test-only packages
(`Avalonia.Headless.XUnit` and the test SDK) are not shipped and are not listed.

The five directly referenced packages are Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter
(all 11.3.23) and Avalonia.AvaloniaEdit 11.4.1. The rest come with them.

| Package | Version | Licence | What for |
|---|---|---|---|
| Avalonia | 11.3.23 | MIT | the UI toolkit (direct) |
| Avalonia.Desktop | 11.3.23 | MIT | the Windows, macOS and Linux back ends (direct) |
| Avalonia.Themes.Fluent | 11.3.23 | MIT | the control theme (direct) |
| Avalonia.Fonts.Inter | 11.3.23 | MIT (the package); the Inter typeface it carries: SIL Open Font License 1.1 (see below) | the UI font (direct) |
| Avalonia.AvaloniaEdit | 11.4.1 | MIT | the text editor control (direct) |
| Avalonia.Skia | 11.3.23 | MIT | drawing through Skia |
| Avalonia.Win32 | 11.3.23 | MIT | the Windows back end |
| Avalonia.X11 | 11.3.23 | MIT | the Linux back end |
| Avalonia.Native | 11.3.23 | MIT | the macOS back end |
| Avalonia.FreeDesktop | 11.3.23 | MIT | Linux desktop services |
| Avalonia.Remote.Protocol | 11.3.23 | MIT | the protocol of Avalonia's design-time tools |
| Avalonia.BuildServices | 11.3.2 | MIT | build-time telemetry, switched off in this repository (see below) |
| Avalonia.Angle.Windows.Natives | 2.1.25547.20250602 | the nuspec names a licence file in the package (`LICENSE`, the ANGLE project's notice) | native ANGLE libraries (OpenGL ES over Direct3D on Windows) |
| MicroCom.Runtime | 0.11.0 | MIT | COM interop used by the Windows back end |
| Tmds.DBus.Protocol | 0.21.3 | MIT | D-Bus, for Linux desktop services |
| SkiaSharp | 2.88.9 | MIT | the Skia binding |
| SkiaSharp.NativeAssets.Win32 | 2.88.9 | MIT | native Skia for Windows |
| SkiaSharp.NativeAssets.Linux | 2.88.9 | MIT | native Skia for Linux |
| SkiaSharp.NativeAssets.macOS | 2.88.9 | MIT | native Skia for macOS |
| SkiaSharp.NativeAssets.WebAssembly | 2.88.9 | MIT | native Skia for WebAssembly (not used by the IDE) |
| HarfBuzzSharp | 8.3.1.1 | MIT | the HarfBuzz text shaping binding |
| HarfBuzzSharp.NativeAssets.Win32 | 8.3.1.1 | MIT | native HarfBuzz for Windows |
| HarfBuzzSharp.NativeAssets.Linux | 8.3.1.1 | MIT | native HarfBuzz for Linux |
| HarfBuzzSharp.NativeAssets.macOS | 8.3.1.1 | MIT | native HarfBuzz for macOS |
| HarfBuzzSharp.NativeAssets.WebAssembly | 8.3.1.1 | MIT | native HarfBuzz for WebAssembly (not used by the IDE) |
| Microsoft.Extensions.DependencyModel | 9.0.9 | MIT | the engine's own dependency (through Silk.NET.Core), not named in its table above |
| Microsoft.DotNet.PlatformAbstractions | 3.1.6 | the nuspec names a licence file in the package (`LICENSE.TXT`, the MIT licence) | the engine's own dependency (through Silk.NET.Core), not named in its table above |
| Silk.NET.Core | 2.23.0 | MIT | the engine's own dependency, not named in its table above |
| Silk.NET.GLFW | 2.23.0 | MIT | the engine's own dependency, named in its table above only in a note |
| Silk.NET.Input.Common | 2.23.0 | MIT | the engine's own dependency, not named in its table above |
| Silk.NET.Maths | 2.23.0 | MIT | the engine's own dependency, not named in its table above |
| Silk.NET.Windowing.Common | 2.23.0 | MIT | the engine's own dependency, not named in its table above |

The `WebAssembly` native packages come with SkiaSharp and HarfBuzzSharp whatever the platform; the IDE does not use
them. The two licence files named in the table were opened: the ANGLE one is a "redistribution and use" notice of the
ANGLE Project Authors, and the other is the MIT licence of the .NET Foundation.

`Avalonia.Fonts.Inter` declares MIT and holds no licence file or notice of its own: its nuspec, its `lib` folders
(the assembly and its XML file) and an icon are all it has. The Inter font files are embedded in the assembly, and
their own name records carry the font's notice: "Copyright 2020 The Inter Project Authors
(https://github.com/rsms/inter)" and "This Font Software is licensed under the SIL Open Font License, Version 1.1."
So the typeface is under the SIL Open Font License 1.1, not the package's MIT licence.

### Build telemetry is off

`Avalonia.BuildServices` sends usage statistics from the build (its target `AvaloniaStats`). That is not wanted
here: nothing is sent to any outside service. The target runs only when the property `UsedAvaloniaProducts` is not
empty, so both project files that use Avalonia (`tools/Bolt.Ide/Bolt.Ide.csproj` and
`tests/Bolt.Ide.Tests/Bolt.Ide.Tests.csproj`) set it to nothing, and the build skips the target with no environment
variable set. The test `BuildTelemetryTests` guards this: it fails if either project file stops emptying it. The
package's own documented switch is the environment variable `AVALONIA_TELEMETRY_OPTOUT=1`; it is not needed here, but
setting it does no harm.
