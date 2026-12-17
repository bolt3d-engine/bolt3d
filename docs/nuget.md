# NuGet packages

Bolt3D builds six NuGet packages: five of the engine's libraries and the `bolt` command as a .NET tool. The name
"Bolt" is taken on nuget.org, so the packages are called Bolt3D; the assemblies and namespaces keep their names
(`Bolt`, `Bolt.Audio`, and so on).

| Package | Project | Depends on |
|---|---|---|
| `Bolt3D` | `src/Bolt` | Silk.NET (OpenGL, windowing, input), SharpGLTF, StbImageSharp, StbTrueTypeSharp |
| `Bolt3D.Audio` | `src/Bolt.Audio` | Silk.NET.OpenAL with OpenAL Soft, NLayer, NVorbis |
| `Bolt3D.Physics` | `src/Bolt.Physics` | `Bolt3D`, BepuPhysics, Aether.Physics2D |
| `Bolt3D.Video` | `src/Bolt.Video` | nothing |
| `Bolt3D.Blitz` | `src/Bolt.Blitz` | `Bolt3D`, `Bolt3D.Audio`, `Bolt3D.Physics`, `Bolt3D.Video`, Sprache |
| `Bolt3D.Cli` | `tools/Bolt.Cli` | a .NET tool: everything it needs is inside |

The native libraries (GLFW, OpenAL Soft) come for Windows, macOS and Linux, x64 and Arm64, from Silk.NET's own
packages. The tool package carries them itself.

## Building them

From the repository root:

```bash
dotnet pack Bolt.sln -c Release -o artifacts/nupkg
```

That writes a `.nupkg` and a symbol package (`.snupkg`) for each one. Every other project in the solution has
`IsPackable` off: the default in `Directory.Build.props`, which each packed project overrides. The package readme on
nuget.org is `docs/nuget/README.md`; the shared metadata (authors, licence, repository, tags) is in
`Directory.Build.props`.

## Versions

Bolt3D's version is `1.0.0` (`VersionPrefix` in `Directory.Build.props`). The packages are given a prerelease
suffix when they are packed:

```bash
dotnet pack Bolt.sln -c Release -o artifacts/nupkg -p:VersionSuffix=preview
```

That makes `1.0.0-preview`; `-p:Version=1.0.1-preview` gives another version altogether.

**Packages must be prereleases for now.** `Bolt.Physics` depends on a beta of BepuPhysics (`2.5.0-beta.33`), and
NuGet refuses a stable package that depends on a prerelease (error NU5104), so a pack without a suffix fails. Stable
packages wait for a stable BepuPhysics 2.5. The editor and the `bolt` command are not affected: they are 1.0.0.

All six share one version and should be published together: each one depends on the exact versions of the others
that it was built with.

## Trying them before publishing

Point a test project at the folder, and use a NuGet cache of its own: once a version is in your normal cache, packing
the same version again does not replace it.

```bash
export NUGET_PACKAGES=/tmp/bolt-nuget-cache
dotnet tool install Bolt3D.Cli --tool-path /tmp/bolt-tool --add-source artifacts/nupkg --prerelease
/tmp/bolt-tool/bolt run samples/blitz/physics3d/main.bb --windowed
```

For the libraries, add the folder as a source in the test project's `nuget.config`, then
`dotnet add package Bolt3D --prerelease`.

## Publishing

With an API key from nuget.org (ask for one that may push only `Bolt3D*` packages):

```bash
dotnet nuget push "artifacts/nupkg/*.nupkg" --source https://api.nuget.org/v3/index.json --api-key <key>
```

`dotnet nuget push` sends the `.snupkg` next to each package to the symbol server by itself. A version that has been
pushed can be unlisted but never replaced, so try it first as above.

The `bolt` tool needs the .NET 10 runtime on the user's computer, and does not install the editor. For people who
are not .NET developers, the install script (`docs/install.md`) stays the way to get Bolt3D.
