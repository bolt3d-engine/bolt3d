# The `bolt` command-line tool

`bolt` runs Blitz BASIC programs (`.bb` files) on the Bolt engine, in a real window, checks them without running them, and
exports them as apps.
It also has a small debugger that works at the console.

```
bolt run game.bb
```

## Building it

You need the .NET 10 SDK. From the repository root:

```
dotnet build tools/Bolt.Cli
```

The tool ends up in `tools/Bolt.Cli/bin/Debug/net10.0/` (or `Release` with `-c Release`). That folder holds `bolt.exe`
(`bolt` on Linux and macOS), and the same program as `Bolt.Cli.exe` and `Bolt.Cli.dll`. Put the folder on your `PATH`, or
call the file by its path.

Without installing anything, you can also let `dotnet run` build and start it. Everything after the `--` that follows the
project goes to `bolt`:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/bounce/main.bb
```

## Commands

### `bolt run <file.bb> [options] [-- <words>]`

Compiles the program and runs it in a window, or on the full screen if it asks for that (mode 1 of `Graphics`).

```
bolt run samples/blitz/bounce/main.bb
```

The program's working directory is the folder of the `.bb` file, so `LoadImage "ball.png"` finds files next to the
program wherever you start `bolt` from. `Include` files are found as Blitz3D finds them. What the program `Print`s, `Write`s and
asks for with `Input` appears in its window and is also copied to standard output. `DebugLog` goes to standard error.

Options:

| Option | What it does | Example |
| --- | --- | --- |
| `--release` | Compiles without debug-mode checks and without the debugger. See "Debug and release" below. | `bolt run game.bb --release` |
| `--no-wait` | When the program runs to its end, close the window at once instead of showing "Program has ended" and waiting for a key. | `bolt run game.bb --no-wait` |
| `--refresh <hz>` | The rate `Flip` and `VWait` run at. The default is 60; `0` follows the monitor. | `bolt run game.bb --refresh 30` |
| `--no-compat-3d` | 3D without Blitz3D's two limits: textures keep their own size instead of being stretched up to powers of two (so a texture made for `RenderCamera` is the size asked for), and up to 32 lights count (and may cast shadows) instead of the first 8. | `bolt run game.bb --no-compat-3d` |
| `--pixel-lighting` | 3D lighting computed per pixel instead of per vertex (smoother highlights and spot lights; Blitz3D lights per vertex). It sets how each `Graphics3D` starts; the program's own `LightingMode` command changes it from the next render on. | `bolt run game.bb --pixel-lighting` |
| `--mute` | No sound: sounds and music play silently, and still end when they would have, so the program behaves the same (`ChannelPlaying` answers as with sound). Without a sound device Bolt is silent anyway. Tracker music, MIDI and CD tracks are always silent (see `docs/blitz-differences.md`). | `bolt run game.bb --mute` |
| `--fullscreen` | Every `Graphics` covers the screen, whatever mode the program asks for. Alt+Enter (Option+Return on a Mac) switches to a window and back. Cannot be used with `--windowed`. | `bolt run game.bb --fullscreen` |
| `--windowed` | Every `Graphics` opens a window, also mode 1, which asks for the full screen. Alt+Enter is then an ordinary key. Use it for tests that run unattended. | `bolt run game.bb --windowed` |
| `--net-host` | `StartNetGame` hosts a game at once instead of searching the network for one. Cannot be used with `--net-join`. See "Multiplayer" in `docs/blitz-differences.md`. | `bolt run samples/blitz/netgame/main.bb --net-host` |
| `--net-join <address>` | `StartNetGame` joins the game at that address (an IP or a host name, with an optional `:port`) instead of searching. Cannot be used with `--net-host`. | `bolt run samples/blitz/netgame/main.bb --net-join 192.168.1.20` |
| `--net-port <n>` | The first port the net game commands use (1 to 65535). The default is 47700; a host takes the first free one of eight ports from there. | `bolt run game.bb --net-port 48000` |
| `-- <words>` | Everything after `--` becomes the program's `CommandLine()`, joined by single spaces. | `bolt run game.bb -- level 2` makes `CommandLine()` return `level 2` |

Options may come before or after the file name. `--refresh` takes 0 to 1000. A file whose name starts with `-` must be given
with a path, for example `bolt run ./-x.bb`, because a bare `-x.bb` reads as an option. `help` is the help command only as
the first argument: `bolt run help` runs a file called `help`.

### `bolt check <file.bb> [--release]`

Compiles the program, including its `Include` files, and does not run it. It prints `ok`, then one line
`missing: <name>` for each command the program calls that Bolt does not implement yet, named as Blitz3D's command table
writes it and sorted by name (ignoring case). A missing command is not an error (the program may never reach the call);
calling it while the program runs is a runtime error.

```
$ bolt check samples/blitz/bounce/main.bb
ok
```

A program that calls `CallDLL` and `RuntimeStats` (among the few commands Bolt does not have) compiles, and lists them:

```
$ bolt check old.bb
ok
missing: CallDLL
missing: RuntimeStats
```

`--release` on `check` compiles the program the way `run --release` would. The result (`ok`, compile errors, missing
commands) is the same as without it; the option exists so that you can check the exact build you will run.

Bolt's own commands (`RenderCamera`, `LightShadows`, `CreateGlow` and the rest, see
[Commands Blitz3D does not have](blitz-differences.md#commands-blitz3d-does-not-have)) are never listed as missing:
they are implemented. `check` does not warn that a program uses them, so remember that such a program does not run
on real Blitz3D.

### Bolt's own commands: the samples

Milestone 5's samples are in `samples/blitz`; each shows a few of Bolt's own commands and runs until Esc:

```
bolt run samples/blitz/monitor/main.bb     # RenderCamera: a camera drawn into a texture
bolt run samples/blitz/mirror/main.bb      # MirrorEntity, CameraClipPlane: a wall mirror
bolt run samples/blitz/lake/main.bb        # SceneTexture, fresnel, normal map and distortion: water
bolt run samples/blitz/bumps/main.bb       # LightingMode, TextureRole 1: a normal map
bolt run samples/blitz/shadows/main.bb     # LightShadows, EntityCastShadows, EntityReceiveShadows, CopyEntityInstance
bolt run samples/blitz/effects/main.bb     # the seven built-in camera effects, keys 1 to 7 (0 none)
```

One more sample uses only Blitz3D's own commands: a glide through a real Quake 3 level, OpenArena's `oa_dm1` (GPL-2+,
credited in `samples/blitz/level/CREDITS.md`). Space switches the lightmaps, Esc quits:

```
bolt run samples/blitz/level/main.bb       # LoadBSP, BSPLighting, BSPAmbientLight: a Quake 3 level
```

The island, `samples/blitz/island/main.bb`, puts them together: a 99-second tour through seven stops, with free
flight and sound. The island plays sound (cave drips, the brook, wind, bubbles, surf, birdsong, gulls, the story's sounds and the disco's music); add `--mute` for silence.
Words after `--` choose how it runs (the program reads them with `CommandLine()`; they may be combined, for example
`-- still small`):

| Command | What it does |
| --- | --- |
| `bolt run samples/blitz/island/main.bb` | The tour: 99 seconds through the seven stops, then the program ends. 1280 x 720. **Space**: free flight from where the tour is (move the mouse to look; W A S D to move, Q and E down and up, Shift faster); Space again: back to the tour where it left off. **Esc** ends. |
| `bolt run samples/blitz/island/main.bb --mute` | The same without sound. |
| `bolt run samples/blitz/island/main.bb -- small` | The same in a 640 x 360 window. |
| `bolt run samples/blitz/island/main.bb -- still` | The tour with the island's clock standing still: no water, flame or plant moves, only the camera and the story (the bat, the shards, which run on the tour's time; how the tests draw it). |
| `bolt run samples/blitz/island/main.bb -- shots` | Saves a picture of each stop (`shots/stop-1.bmp` .. `stop-7.bmp`, beside the program) on the still clock, then ends. Seconds after the word add pictures of those moments: `-- shots 31.5 70` also saves `shots/at-31.5.bmp` and `shots/at-70.bmp`. |
| `bolt run samples/blitz/island/main.bb -- sweep` | 2 x 191 still frames walking from the cave's hall into the passage, once looking out and once looking back, then the program ends (a test checks that the light changes hands without a jump). |
| `bolt run samples/blitz/island/main.bb -- path` | Draws nothing: prints the tour's camera every 0.1 s (time, yaw, pitch and `islandWet`, how far under the sea's surface the camera is), then ends (a test bounds how fast the camera turns and finds where it goes through the surface). |
| `bolt run samples/blitz/island/main.bb --mute --release --no-wait -- bench` | Prints the frame time along the tour (the mean and the worst second of each 10 seconds) and at each of the seven stops, then ends. Use `--release`; leave `--refresh` alone (the program draws with `Flip False`, so the 60 Hz clock does not hold it back). |

In debug mode (without `--release`) a program that ends by itself waits for a key at "Program has ended"; add
`--no-wait` to close the window at once. Free flight recentres the mouse pointer on the window every frame and does
not check whether the window has the focus, so leave free flight (Space) before you switch to another window.

Warnings about Bolt's own commands (a setting that has no effect, a light that cannot cast because too many already
do, an effect file that does not load and why) go to standard error in debug mode, as `DebugLog` does. Run a program
in debug mode while you write it, and read them.

### `bolt export <file.bb> [options]`

Turns the program into an app for the computer it runs on, for players who do not have Bolt. Plain `bolt export` makes
a native app; `--dotnet-inside` makes an app with .NET inside, which needs nothing else installed.

```
$ bolt export game/main.bb --dotnet-inside
Checking      ok
Packing       52 files, 8.5 MB of media
Tools         .NET SDK 10.0.300
Compiling     Cargo Hill 1.0, with .NET inside, macOS (Apple silicon)
Done          game/export/macos-arm64/Cargo Hill.app (40 MB)
```

**Packaging is not built yet for any system.** The export checks the program, packs its media, makes sure of the tools
and writes the C# project, then stops with code 3 and "Packaging for this system is not built yet". `--keep-code`
keeps that project, to look at.

Options:

| Option | What it does |
| --- | --- |
| `--dotnet-inside` | Makes the app with .NET inside. |
| `--processor x64` or `arm64` | The other processor of the same system; the default is this computer's. For native apps only on macOS. |
| `--out <folder>` | Where the result goes. The default is `export` in the program's folder. |
| `--list` | Checks the program and lists every file that would be packed, with its size; builds nothing and writes nothing. |
| `--sign <identity>` | macOS: signs the app with this certificate (as `security find-identity -v -p codesigning` names it). Without it the app is signed ad hoc, and other Macs warn before opening it. |
| `--get-tools` | Downloads what the chosen kind of app needs, and builds nothing. Giving this option is the yes. It works with or without a file. |
| `--allow-large` | Packs more than 1 GB or 20,000 files. |
| `--keep-code` | Keeps the C# project in `code` in the result folder (also when the export fails after writing it). |

#### What goes into the app

Everything in the program's folder and below, except `.bb` files, hidden files (names starting with `.`),
`export.json`, the `export` folder (and the `--out` folder) and what `exclude` in `export.json` names. The number of
files and their size are always shown.

- Files that look private or like your own saves are named in a warning, and so are files git ignores: names such as
  `save*`, `*.sav`, `progress*`, `settings*`, `*score*`, `*.key` and `*.pem`. They are packed unless `exclude` names them.
- Links are packed only if they lead to somewhere inside the folder; others are named in a warning and left out.
- Above 1 GB or 20,000 files the export stops, unless `--allow-large` is given. It refuses a home folder, a folder
  above it, and the root of a disk.
- Media outside the program's folder are not packed. A string in the program that names a fixed path starting with
  `../`, `/`, `\` or a drive (`C:\`) is warned about, with file and line.
- Commands the program calls that Bolt does not have are listed as `missing: <name>`, as `bolt check` lists them.

#### `export.json`

The settings file beside the program. The first export writes it if it is missing, and says so; every later one
checks it, and an unknown or wrong entry stops the export and is named (exit code 1).

```json
{
  "program": "main.bb",
  "id": "cargo-hill-7f3a",
  "name": "Cargo Hill",
  "version": "1.0",
  "icon": "icon.png",
  "exclude": ["shots", "progress.cfg", "settings.cfg"],
  "compat3d": true,
  "pixelLighting": false,
  "fullscreen": "program",
  "refresh": 60
}
```

| Entry | What it is |
| --- | --- |
| `program` | The `.bb` file in this folder the settings belong to. One folder holds one game: exporting another program from it is refused. |
| `id` | Letters, digits and `-`. Names the game's save folder and, as `bolt3d.<id>`, the Mac bundle. The first export makes it from the name and four random characters. **Changing it after the game is given to anyone makes players' saves disappear from the game.** |
| `name` | The app's name. The first export takes the folder's name for `main.bb`, the file's name otherwise. |
| `version` | Numbers with dots: `1.0`, `2.1.3`. |
| `icon` | A PNG in the program's folder or below. Without it the app has Bolt's icon. |
| `exclude` | Names of files and folders relative to the program, with `*` for any characters within a name: `"shots"`, `"*.cfg"`, `"media/draft-*"`. A folder's name leaves out everything in it. Names match in any case. |
| `compat3d`, `pixelLighting`, `fullscreen`, `refresh` | What `--no-compat-3d` (as `false`), `--pixel-lighting`, `--fullscreen`/`--windowed` and `--refresh` do for `bolt run`. `fullscreen` is `program`, `always` or `never`; `refresh` 0 to 1000. |

The five games in `samples/blitz/games` each have one that leaves their saves, settings and screenshots out.

#### The export tools

Exporting needs a .NET 10.0 SDK and, the first time, the packages for the chosen kind of app from nuget.org (the
native compiler, or the .NET runtime and its trimmer). `bolt export` uses the newest 10.0 SDK on the computer, looking
in Bolt's own `export-tools` folder, `DOTNET_ROOT`, the `dotnet` on the `PATH`, the system's usual places and
`~/.dotnet`. If there is none, it downloads Microsoft's SDK with Microsoft's install script into `export-tools`; the
computer's own .NET is not changed. Packages go into `export-tools/packages`, so later exports work offline.

`export-tools` is in Bolt's data folder (`~/Library/Application Support/Bolt3D` on macOS, `~/.local/share/bolt3d` on
Linux, `%LOCALAPPDATA%\Programs\Bolt3D` on Windows), or where the environment variable `BOLT_EXPORT_TOOLS` says.

Nothing is downloaded without a yes. In a terminal `bolt export` says what is missing and asks once. With nobody to
answer (standard input redirected, as in a script), it stops with code 3 and names `--get-tools`.

Native apps also need the system's linker, which Bolt cannot install: Xcode's command line tools on macOS
(`xcode-select --install`), Visual Studio Build Tools with "Desktop development with C++" on Windows, `clang` and the
zlib development package on Linux. If it is missing, the export says how to get it and mentions `--dotnet-inside`; it
never switches to the other kind by itself.

#### The C# project

The export writes an ordinary C# project into a working folder, then hands it to the packager for the system:

| File | What it is |
| --- | --- |
| `Game.csproj` | A net10.0 console app referencing the installed Bolt libraries. No publish settings: the packager gives those. |
| `Game.cs` | The printed program. Source files are named relative to the program, so no path of your computer is in it. |
| `Program.cs` | Runs the program as an exported game, with the settings of `export.json`. |
| `game/` | The packed media. |
| `LICENSES.txt` | Bolt's licence and notice, .NET's and each package's. Your game's own `CREDITS.md` is packed like any file. |
| `icon.png` | Your icon, or Bolt's. |

### `bolt --help`

Prints the usage (`-h` and `help` do the same).

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | The program ended (by itself, with `End`, by closing its window, or by `q` in the debugger); `check` succeeded. |
| 1 | Compile error, or the file was not found; for `bolt export` also a wrong `export.json`, or a folder it will not pack. A compile error is printed to standard error as `file(line,col): text`. |
| 2 | Runtime error, printed to standard error as `file.bb(line): text`. In debug mode the Blitz call stack follows, innermost first, one `  at Function (file.bb(line))` per call and `  at main program` last. |
| 3 | `bolt export`: a tool is missing or failed (the export tools, the system's linker, or packaging). The message says what to do. |
| 64 | Bad usage: unknown command or option, missing file name, a bad `--refresh`. The usage is printed to standard error. |
| 70 | An internal error in the tool or the engine. See "Internal errors" below. |
| 130 | The program was ended with Ctrl+C (see "Ctrl+C and Ctrl+Break"). |

### Internal errors

If something in `bolt` or the engine itself fails (not your program), `bolt` prints one line,
`bolt: internal error: <ExceptionType>: <message>`, a hint, and exits with 70. To see the full .NET stack trace, set the
environment variable `BOLT_TRACE=1` and run again (in PowerShell `$env:BOLT_TRACE = "1"`). Please report these.

## Debug and release

Debug mode is the default: the program is compiled with its checks (array bounds, call stack, line tracking), runtime errors
come with the Blitz call stack, and `Stop`, Ctrl+C and Ctrl+Break pause the program at a debugger prompt; it also waits for a
key at its end so that you can read what is on the screen. `--release` compiles without the checks and without the
debugger, so it is faster, `Stop` does nothing, and the program closes its window when it ends.

## The debugger

The debugger is on in debug mode and talks over the console you started `bolt` from. The program pauses:

* at a `Stop` statement,
* when you press Ctrl+C or Ctrl+Break in the console (the program pauses before its next statement),
* after the `s` and `o` commands below.

A program that covers the screen goes back to its window when it pauses, so that the console can be seen, and stays in
the window when it continues; Alt+Enter covers the screen again.

A pause prints the file and line, the source line, and a `> ` prompt. Commands (letters are not case-sensitive):

| Command | What it does |
| --- | --- |
| `c` | Continue until the next `Stop` or pause request. |
| `s` | Step: pause at the next statement, going into called functions. |
| `o` | Step over: pause at the next statement of the same function or a shallower one; a called function runs through. |
| `bt` | Show the call stack, innermost first. |
| `p <name>` | Print a variable: the locals of the current function first, then the globals. The name is not case-sensitive and may carry its type tag (`p score`, `p score%`, `p name$`, `p o.T`). Strings are shown in quotes; an object is shown as `Str` shows it (its fields in brackets, `Null` for no object); an array shows its number of elements and the first 16 of them. |
| `l` | List the locals, then the globals, each with its type tag and value. |
| `q` | Quit: ends the program as `End` does. |
| `h` | Show the commands. |
| (empty line) | Repeat the last `s` or `o`. |

Anything else prints the help line. If the input ends (Ctrl+Z, or standard input closed) while the program is paused, the
program continues.

### Ctrl+C and Ctrl+Break

* Debug mode, first press: the program pauses before its next statement and the prompt appears.
* A program that is not at a statement (it waits in `WaitKey`, `Delay`, `Input` or at "Program has ended") cannot pause. Press
  Ctrl+C a second time within 2 seconds and `bolt` closes the window as if you had closed it, ends the program, and exits with
  code 130. If the program has not ended 3 seconds later, `bolt` leaves anyway.
* At the debugger prompt Ctrl+C ends `bolt` at once with code 130 (the prompt cannot be interrupted any other way); the
  program's files are not closed properly then.
* Release mode: the first Ctrl+C ends the program the same way (closing the window, exit code 130); a second one leaves at once.

A session on a program with `If n = 2 Then Stop` in a function `AddPoints` (user input after the `> `):

```
$ bolt run demo.bb
demo.bb(9)
  If n = 2 Then Stop
> bt
#0 addpoints (demo.bb(9))
#1 main program (demo.bb(3))
> p bonus
bonus% = 20
> p Score
score% = 10
> l
locals:
  n% = 2
  bonus% = 20
globals:
  score% = 10
> s
demo.bb(10)
  score = score + bonus
> o
demo.bb(4)
  Next
> c
```

### Known limits

* While the program is paused its window does not repaint or respond, and it may look frozen or be marked "not responding" by
  Windows. It comes back when you continue.
* There are no breakpoints by line yet: put a `Stop` in the program where you want to look. A conditional `If x > 100 Then Stop`
  works as a conditional breakpoint.
* `p` shows variables only, not expressions or fields (`p o\x`): print the object to see all its fields.
* Arrays print flattened: the engine hands the debugger an array as one list of elements (for a `Dim` array with several
  dimensions the first subscript varies fastest) without its sizes, so `p` shows the total number of elements and the first
  16 of them.
* Values are made safe to print: control characters in strings are shown as `\n`, `\r`, `\t` or `\xNN` (a program cannot send
  escape sequences to your terminal), a string longer than 200 characters is cut with a note of its full length, and no
  printed value is longer than 2000 characters.
* Source files are shown as they are on disk when the debugger reads them; if you edit the file while the program runs,
  the lines shown may not match.
