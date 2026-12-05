# Third-party packages

The NuGet packages the shipped assemblies (`src/`) reference, with the licence each package declares in its nuspec
(read from the local NuGet cache after restore). Test-only packages (xUnit, the test SDK, coverlet) are not shipped and
are not listed.

| Package | Version | Licence | Used by | What for |
|---|---|---|---|---|
| Silk.NET.OpenGL | 2.23.0 | MIT | `Bolt` | OpenGL binding: all drawing |
| Silk.NET.Windowing | 2.23.0 | MIT | `Bolt` | the window and its loop (brings Silk.NET.Windowing.Glfw, Silk.NET.GLFW: MIT) |
| Silk.NET.Input | 2.23.0 | MIT | `Bolt` | keyboard, mouse and joystick input |
| Ultz.Native.GLFW (via Silk.NET.GLFW) | 3.4.0 | Zlib | `Bolt` | the native GLFW library |
| StbImageSharp | 2.30.16 | Unlicense OR MIT | `Bolt` | decoding images for textures |
| StbTrueTypeSharp | 1.26.13 | Unlicense OR MIT | `Bolt` | rasterising TrueType fonts |
| Sprache | 2.3.1 | nuspec gives a licence URL only (`github.com/sprache/Sprache/blob/master/licence.txt`) | `Bolt.Blitz` | parser combinators |
| Silk.NET.OpenAL | 2.23.0 | MIT | `Bolt.Audio` | OpenAL binding: sound output (brings Silk.NET.Core: MIT) |
| Silk.NET.OpenAL.Soft.Native | 1.23.1 | LGPL-2.0-or-later | `Bolt.Audio` | the native OpenAL Soft library (`soft_oal.dll`, `libopenal.so`, `libopenal.dylib`) |
| NLayer | 3.0.1 | MIT | `Bolt.Audio` | decoding MP3 (and MP2) files, fully managed |
| NVorbis | 0.10.5 | MIT (licence file in the package; the nuspec points to it) | `Bolt.Audio` | decoding Ogg Vorbis files, fully managed |
| BepuPhysics | 2.5.0-beta.33 | Apache-2.0 | `Bolt.Physics` | rigid-body physics in 3D, fully managed; prerelease, pinned exactly |
| BepuUtilities (via BepuPhysics) | 2.5.0-beta.33 | Apache-2.0 | `Bolt.Physics` | rigid-body physics in 3D, fully managed; prerelease, pinned exactly |
| Aether.Physics2D | 2.2.0 | MS-PL | `Bolt.Physics` | rigid-body physics in 2D, fully managed |

## Aether.Physics2D and the MS-PL

The Microsoft Public License allows the library's binary to be used freely, in any program, commercial or not. What
it asks covers the binary too: whoever distributes any part of the library keeps its copyright, patent, trademark and
attribution notices (3(C)); source, whole or in part, may be redistributed only under the MS-PL, and a compiled form
only under a licence that complies with the MS-PL (3(D)). Bolt does not redistribute Aether's source; it references
the NuGet package, and a program built on Bolt ships `Aether.Physics2D.dll` as it is. This is a note on the reasoning,
not legal advice.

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
