# Installing Bolt3D

The install script gets everything needed, builds Bolt3D on your computer and installs it as an application, for you
alone and without administrator rights. `install.sh` is for macOS and Linux, `install.ps1` for Windows (Windows
PowerShell 5.1 or later).

## Installing

macOS and Linux, in a terminal:

```bash
curl -fsSL https://raw.githubusercontent.com/bolt3d-engine/bolt3d/main/install.sh | bash
```

Windows, in PowerShell:

```powershell
irm https://raw.githubusercontent.com/bolt3d-engine/bolt3d/main/install.ps1 | iex
```

Or download the script, read it, and run the file:

```bash
bash install.sh
```

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

It says where things will go and asks before it starts. It needs an internet connection, about 3 GB of free space while
it works, and a few minutes. Afterwards Bolt3D takes about 220 MB.

**Linux** also needs the ICU library (`libicu-dev` on Debian and Ubuntu, `libicu` on Fedora, `icu` on Arch), which most
desktops have. Alpine and other systems built on musl are not supported.

## What it does

1. **Source.** With git when it is there, otherwise as an archive from GitHub. You can choose.
2. **.NET.** Building needs the .NET SDK. If you have the right version it is used; if not, Microsoft's own install script
   puts one in a folder of the installer. Your computer's .NET is never changed.
3. **Build.** In a clean folder. The result carries its own .NET, so Bolt3D does not depend on any other.
4. **Check, then install.** The new build must start before anything that is installed is replaced. If a step fails, what
   you had stays.
5. **Clean up.** The SDK, the packages and the source are deleted, unless you use `--keep-tools`.

## Where things go

| | macOS | Linux | Windows |
|---|---|---|---|
| Application | `~/Applications/Bolt3D.app` | `~/.local/share/bolt3d/app` | `%LOCALAPPDATA%\Programs\Bolt3D\app` |
| Found through | Spotlight, Finder | the applications menu | the Start menu |
| `bolt` command | `~/.local/bin/bolt` | `~/.local/bin/bolt` | `%LOCALAPPDATA%\Programs\Bolt3D\bin` |
| Records | `~/Library/Application Support/Bolt3D` | `~/.local/share/bolt3d` | `%LOCALAPPDATA%\Programs\Bolt3D` |

- **PATH.** If the folder of `bolt` is not on your PATH, the script adds it: one marked line in `.zshrc`, `.bash_profile`
  or `.bashrc`, or your user PATH on Windows. It works in terminals opened after that. `--no-path` leaves PATH alone.
- **For coding agents.** `help/` (the help pages, which `bolt help <Command>` prints) and `agent/` (`AGENTS.md`,
  `bolt-cli.md`, `blitz-differences.md` and the skill `skills/bolt3d/SKILL.md`) are in the application folder, beside
  `Bolt.Cli`. See "The agent skill" in [bolt-cli.md](bolt-cli.md).
- **`.bb` files.** Bolt3D is offered under "Open with". It does not take over from a program that opens them already.

## Options

| `install.sh` | `install.ps1` | |
|---|---|---|
| `--git`, `--zip` | `-Git`, `-Zip` | get the source with git, or as an archive |
| `--branch <name>` | `-Branch <name>` | the branch to install (`main`) |
| `--source <folder>` | `-Source <folder>` | build a copy of the source you have |
| `--samples`, `--no-samples` | `-Samples`, `-NoSamples` | get Blitz3D's own samples, or do not ask |
| `--own-dotnet` | `-OwnDotnet` | download .NET even when a suitable one is there |
| `--keep-tools` | `-KeepTools` | keep the SDK, packages and source (about 1.5 GB) for quicker updates |
| `--no-path` | `-NoPath` | do not change PATH |
| `--prefix <folder>` | `-Prefix <folder>` | install below another folder (on Windows: and write nothing to the registry) |
| `--yes` | `-Yes` | ask nothing |
| `--uninstall` | `-Uninstall` | remove Bolt3D |

With the one-line form, options go at the end:

```bash
curl -fsSL https://raw.githubusercontent.com/bolt3d-engine/bolt3d/main/install.sh | bash -s -- --samples
```

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/bolt3d-engine/bolt3d/main/install.ps1))) -Samples
```

## Updating

Close Bolt3D and run the script again. Your settings and projects are somewhere else and are not touched. Some of the
example games save beside themselves, inside the application; an update keeps those files.

## Uninstalling

Close Bolt3D first.

- **macOS:** `bash ~/Library/"Application Support"/Bolt3D/install.sh --uninstall`
- **Linux:** `bash ~/.local/share/bolt3d/install.sh --uninstall`
- **Windows:** Settings > Apps > Bolt3D, or `install.ps1 -Uninstall`

It removes what the script installed and the line it added to your PATH. These stay:

- the editor's settings (`Bolt/ide.json` in your application data folder) and your projects;
- what the example games saved, in `saved-games` in the records folder. Installing again puts it back.

If you installed with `--prefix`, give the same `--prefix` again.

## Blitz3D's own samples

The script can also get the samples, tutorials, games and media that came with Blitz3D. They are not part of Bolt3D, so
they are downloaded only if you say yes, from Blitz Research's own release
(<https://github.com/blitz-research/blitz3d>), and go to `Blitz3D samples` in your Documents folder.

Blitz Research released Blitz3D under the zlib/libpng licence, and its text is put beside the samples. Some of the samples
are by other people and have a readme with their author's own terms: read it before you use their work in yours. Two
Windows programs (`.exe`) among the samples are left out; everything else is unchanged.

Uninstalling removes these files too, except those you changed or added.

## When something goes wrong

- **"The build failed"**: the message names a log file. Please attach it to an
  [issue](https://github.com/bolt3d-engine/bolt3d/issues).
- **A failed first try keeps its downloads**, and says where, so that the next try is quicker.
- **macOS asks whether Terminal may access your Documents folder**: that is for Blitz3D's samples. Without them the script
  does not go there.
