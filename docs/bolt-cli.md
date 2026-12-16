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
| `--tweak <name>=<value>` | Sets the tweak `name` (see `Tweak`) for this run, before every file. Give it as often as needed; a later value for the same name wins. After the run, each name the program never asked for is named on standard error. | `bolt run game.bb --tweak player/jump=9` |
| `--tweaks <file>` | Reads tweak values from a file of `name = value` lines, after `--tweak` and before `tweaks.cfg` beside the program. Give it as often as needed; a later file wins. A missing file is a usage error (64). | `bolt run game.bb --tweaks hard.cfg` |
| `-- <words>` | Everything after `--` becomes the program's `CommandLine()`, joined by single spaces. | `bolt run game.bb -- level 2` makes `CommandLine()` return `level 2` |

The options for unattended runs (`--frames`, `--fixed-time`, `--shot`, `--shot-dir`, `--input`, `--headless`,
`--dump-scene`, `--timeout`) are described in [Unattended runs](#unattended-runs) below.

Options may come before or after the file name. `--refresh` takes 0 to 1000. A file whose name starts with `-` must be given
with a path, for example `bolt run ./-x.bb`, because a bare `-x.bb` reads as an option. `help` is the help command only as
the first argument: `bolt run help` runs a file called `help`.

### Unattended runs

These options let a test, a script or a coding agent run a program and check it without watching the window or
changing the program. Each implies `--no-wait`. A **frame** is one `Flip`: frame 1 is the picture the first `Flip`
shows. A program that never calls `Flip` has no frames, so `--frames`, `--shot` and frame-numbered input do not
apply to it (use `--timeout`).

| Option | What it does | Example |
| --- | --- | --- |
| `--frames <n>` | Ends the program right after frame `n` (its shot and scene dump included), as if its window were closed: exit code 0, and `bolt: ended after frame n (--frames n)` on standard error. | `bolt run game.bb --frames 600` |
| `--fixed-time` | A virtual clock instead of the real one: `MilliSecs` starts at 0, each frame advances it to the next 1/60 s tick (`Flip`, `Flip False` and `VWait` alike), `Delay n` advances it by `n` ms, and `CreateTimer`/`WaitTimer` follow it. Nothing waits in real time, so the program runs as fast as the machine allows and two runs give the same results. See below for what it does not cover. | `bolt run game.bb --fixed-time --frames 3600` |
| `--shot <frames>` | Saves the picture of these frames as PNG, named `frame-000060.png`. A list of frames, ranges and steps: `60,300`, `10-20`, `0-600/60` (frames 60, 120... 600; frame 0 does not exist and is skipped). Each saved file is named on standard error. The picture is what the window shows: the back buffer as `Flip` presented it, at the program's own size. | `bolt run game.bb --shot 60,300,900` |
| `--shot-dir <folder>` | Where shots are saved (made if missing). The default is the program's folder. Give each run its own folder so that an old picture is never mistaken for a new one. | `bolt run game.bb --shot 60 --shot-dir out/run1` |
| `--input <script>` | Plays keyboard and mouse input from a text file into the program, by frame (format below). | `bolt run game.bb --input play.txt` |
| `--headless` | The window is never shown: drawing happens off screen as usual, and shots show it. It never covers the screen (`--fullscreen` cannot be used with it), and the real mouse does not reach the program. See [Headless runs](#headless-runs) for what each system needs. | `bolt run game.bb --headless --frames 300 --shot 300` |
| `--dump-scene <frames>` | After these frames (a list as for `--shot`), prints every 3D entity on standard output (see below). With `--json` the dumps go into the JSON's `scenes`. | `bolt run game.bb --dump-scene 1,600` |
| `--timeout <seconds>` | Stops the program after that much real time: exit code 124, and on standard error where it was and its Blitz call stack (debug mode; a program waiting in `WaitKey` or `Delay` is closed without one). | `bolt run game.bb --timeout 60` |

Warnings come on standard error as `bolt: ...` lines. One of them says when the program waits for a key or a click
(`WaitKey`, `WaitMouse`, `Input`) that nothing in the run will give it.

A typical check of a game, with no change to its code:

```
bolt run game.bb --headless --fixed-time --mute --input play.txt --frames 1800 --shot 60,900,1800 --shot-dir out --timeout 120 < /dev/null
```

#### The scene dump

`--dump-scene` describes the 3D world right after a frame, so a program's 3D state can be checked without a picture
and without printing code in the program. Entities come parents first, then their children; children of loaded
models are included.

```
scene at frame 30: 4 entities
  #5 Camera "eye" pos 0,5,-10 rot 0,0,0
  #6 Mesh pos 0,0,0 rot 0,0,0 body mass 0 vel 0,0,0
  #7 Mesh "ball" pos 0,3.7153,0 rot 0,0,0 body mass 1 vel 0,-4.9609,0
  #8 Pivot pos 0,3.7153,0 rot 0,0,0 hidden parent #7
```

Each line: the handle the program holds (`#0` for an entity it never got a handle for, such as a child of a loaded
model; the dump gives none, so later handles do not change), the class as `EntityClass` names it, the name
(`NameEntity`, or the name in a model file), the global position and the global pitch, yaw and roll, the body's mass
and velocity when it has one (`asleep` when it sleeps), `hidden` when it or a parent is hidden, and the parent's
handle. Numbers have at most four decimals. Without `Graphics3D` the dump says there is no 3D world.

With `--json`, each dump is an object in the `scenes` array of the JSON: `{"scene":"dump","frame":30,"world":true,
"entities":[{"handle":7,"name":"ball","class":"Mesh","position":[0,3.7153,0],"rotation":[0,0,0],"mass":1,
"velocity":[0,-4.9609,0],"asleep":false,"visible":true,"parent":0}, ...]}` (`mass`, `velocity` and `asleep` only for
entities with a body, `parent` only for children).

#### The input script

One event per line; `#` starts a comment. Each line starts with a frame number, or `+n` for n frames after the
previous line. Lines must come in frame order.

```
0    key space press          # down now, up one frame later
120  key right down           # keys by name...
180  key 205 up               # ...or by DirectInput scancode (205 is Right)
+10  key esc press            # 10 frames after the previous line (frame 190)
300  mouse 320,240            # the pointer moves to (320, 240) in the program's pixels
300  mouse 320,240 click      # moves there, button 1 down now and up one frame later
310  mouse click 2            # right button; mouse down [b] / mouse up [b] hold and let go
320  wheel -2                 # wheel notches, positive away from the user
400  type hello world         # each character pressed and let go (US layout, printable ASCII)
500  close                    # closes the window
```

Key names: `a`-`z`, `key0`-`key9`, `f1`-`f12`, `esc`, `enter`, `space`, `tab`, `backspace`, `up`, `down`,
`left`, `right`, `shift`/`lshift`, `rshift`, `ctrl`/`lctrl`, `rctrl`, `alt`/`lalt`, `ralt`, `home`, `end`,
`pageup`, `pagedown`, `insert`, `delete`, `minus`, `equals`, `comma`, `period`, `slash`, `semicolon`, `kpenter`,
`capslock`; anything else by its scancode (1 to 255, the numbers `KeyDown` takes).

An event for frame `n` reaches the program right after the `n`-th `Flip` (frame 0: before its first statement), so
`KeyHit`, `KeyDown`, `MouseHit` and the rest see it while the program makes frame `n + 1`. While the program waits for
input (`WaitKey`, `WaitMouse`, `Input`), the next line is delivered at once, whatever its frame number, so a script can
answer prompts in programs that do not flip while they wait. Scripted mouse input replaces the real mouse for the run.
The `Gui…` commands read the same input: `key` lines move the focus and press controls, `type` lines type into the
text field that has the keys (so does a `key` line of a letter, digit, space or other printable key, as `GetKey` reads
it), and `mouse` lines click.

#### What `--fixed-time` does not change

`CurrentTime$`, `CurrentDate$`, sound and music (they play in real time, and may end early or late compared with the
virtual clock), movies, and the real time the program takes. A busy wait such as `Repeat : Until MilliSecs() > t`
still ends: after 1000 reads of `MilliSecs` within one frame, each further read moves the clock on by 1 ms.
`SeedRnd MilliSecs()` gives the same seed on every run.

#### Headless runs

`--headless` keeps the window hidden for the whole run. Drawing still goes through OpenGL into the program's display
surface, exactly as in a window, so shots, `ReadPixel` and `SaveBuffer` see the same pictures. What each system needs:

| System | What `--headless` needs |
| --- | --- |
| macOS | A logged-in desktop session. It works with the screen locked or the display asleep. It does not work from an SSH session with nobody logged in at the Mac, or from a launch daemon. |
| Windows | A desktop session (any logged-in user, including a remote desktop). Not a Windows service (session 0 has no graphics driver for OpenGL). |
| Linux | A display server. With `DISPLAY` or `WAYLAND_DISPLAY` set, Bolt uses it. Without one (a server, a container, CI), Bolt starts itself again under `xvfb-run -a` (Xvfb: a display server that draws into memory) when it is on the `PATH`, for example `apt install xvfb`. Xvfb draws with Mesa's software OpenGL, which is slower than a graphics card but gives the same pictures. Without `xvfb-run` the run stops with exit code 69 and says what to install. |

Exit code 69 also comes from any run whose first window cannot be opened because there is no display (an SSH session
on Linux without `--headless`), with the same advice, instead of an internal error.

### `bolt check <file.bb> [--release] [--tweaks] [--json]`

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

After `ok` and the missing commands, `check` prints **warnings** about mistakes that compile and run but rarely do what
was meant, one line each, `warning: file(line,col): text [code]`. They are never errors: the exit code stays 0, and a
program may mean what it says (a space game with no gravity). They look at every included file.

| Code | Warning |
| --- | --- |
| `BOLT101` | `EntityBody` is used but `WorldGravity` never is: 3D bodies float. |
| `BOLT102` | `EntityBody` is used but `UpdateWorld` never is: physics never moves. |
| `BOLT103` | 2D bodies (`CreateBody`, `CreateBoxBody`, `CreateCircleBody`) but no `UpdateBodies`. |
| `BOLT104` | 2D bodies but no `BodyGravity`. |
| `BOLT105` | One entity gets a dynamic body (`EntityBody` with mass) and an `EntityType`: a body is never a source of Blitz's `Collisions`. |
| `BOLT106` | `PlayMusic` of an OGG, MP3 or WAV file in a program that never asks `ChannelPlaying`: music plays once. |
| `BOLT107` | `If x <> Null And x\field ...`: `And` evaluates both sides, so the field of `Null` is read. |
| `BOLT108` | A `Tweak`, `TweakInt` or `TweakOn` whose name is not text in quotes: `--tweaks` cannot list it. |
| `BOLT109` | A tweak whose default, written as a number, is outside its range written as numbers. |
| `BOLT110` | The same tweak name asked for with another kind, default or range somewhere else. |

```
$ bolt check game.bb
ok
warning: game.bb(12,2): EntityBody is used but WorldGravity never is: bodies have no gravity and float. Call WorldGravity 0,-10,0 (about 5 times the player's height, downwards) after Graphics3D, unless floating is meant. [BOLT101]
```

None of them fires on Blitz3D's own samples and tutorials or on the games in `samples/blitz/games` (a test checks both).

With `--tweaks`, `check` also lists every `Tweak`, `TweakInt` and `TweakOn` call in the program and its includes, one
line each: the name (`?` when it is not text in quotes), the default and the range as written, and where it is:

```
$ bolt check main.bb --tweaks
ok
tweak: player/jump = 7.5 (2 to 15) main.bb(12,9)
tweak: fx/fog = True (on or off) src/fx.bb(3,7)
```

A compile error whose message does not say what is wrong is followed by a **hint** on the next line of standard error,
for the mistakes seen most: `Not` right after `And` or `Or` (`a And Not b` is not Blitz: `a And (Not b)` is), a
reserved word used as a name (`last`, `first`, `before`, `object`, `field`...), an array used before its `Dim` ("Function
'x' not found"), exponent notation (`1e9`), and a function called as a statement with its arguments in parentheses.

```
$ bolt check bad.bb
/home/me/bad.bb(2,10): Expecting expression
hint: Blitz does not allow Not right after And: write a And (Not b).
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

### JSON output: `--json`

`bolt check --json` and `bolt run --json` print one JSON object on standard output, on one line, instead of text, for
scripts and coding agents. Nothing else is printed: what the program prints goes into `output`, and every line that
would have gone to standard error (compile and runtime errors, `DebugLog`, Bolt's warnings, `bolt:` notes) into `log`.
The exit code is the same as without it. `--json` implies `--no-wait` for `run`.

```
$ bolt run game.bb --json --headless --frames 120 --shot 60
{"command":"run","file":"/home/me/game/game.bb","exit":2,"result":"runtime-error",
 "errors":[{"file":"game.bb","line":12,"column":0,"code":"runtime","message":"Array index out of bounds",
            "stack":[{"function":"update","file":"game.bb","line":12},{"function":"","file":"game.bb","line":40}]}],
 "warnings":[],"missing":[],"frames":61,"shots":["/home/me/game/frame-000060.png"],"scenes":[],"output":"level 1\n",
 "log":["bolt: frame 60: shot saved to /home/me/game/frame-000060.png","/home/me/game/game.bb(12): Array index out of bounds", "..."]}
```

(Shown on several lines here; it is one line.) The fields:

| Field | What it holds |
| --- | --- |
| `command` | `run` or `check`. |
| `file` | The program's full path. |
| `exit` | The exit code. |
| `result` | `ok` (check passed), `ended`, `frame-limit`, `timeout`, `interrupted`, `compile-error`, `runtime-error`, `usage-error`, `no-display` or `internal-error`. |
| `errors` | Each error: `file` (relative to the program's folder when inside it), `line`, `column` (0 for runtime errors), `code` (`compile`, `runtime`, `file-not-found`), `message`, and `hint` (compile errors, when there is one) or `stack` (runtime errors in debug mode: innermost first, `function` `""` for the main program). |
| `warnings` | The warnings of `check` (see above): `file`, `line`, `column`, `code` (`BOLT101`...), `message`. `run --json` includes them too. |
| `missing` | (`check`) The commands Bolt does not implement that the program calls; always empty for `run`. |
| `frames`, `shots` | (`run`) How many `Flip`s the program made, and the files `--shot` saved. |
| `scenes` | (`run`) The dumps of `--dump-scene` (see [The scene dump](#the-scene-dump)). |
| `output` | (`run`) What the program printed with `Print`, `Write` and `Input`. |
| `tweaks` | (`run`) The tweaks the program asked for: `name`, `kind` (`float`, `int`, `switch`), `value`, `default`, `low`, `high`, `source` (`code`, `file`, `command-line`, `overlay`) and, from a file, `file`. (`check --tweaks`) The calls in the source: `name` (null when not text in quotes), `kind`, `default`, `low` and `high` as written, `file`, `line`, `column`. |
| `watches` | (`run`) The last value given to `Watch` for each name: `name`, `value`. |
| `log` | The lines that would have gone to standard error. |

### `bolt new game <folder> [--title <text>]`

Makes a new game from Bolt's template, in a folder that does not exist yet (or is empty): a small 3D game (roll a ball
and collect coins against the clock) inside everything a finished game needs, in the layout of `samples/blitz/games`.

| | |
|---|---|
| `main.bb` | One state machine: logo, loading (a progress bar, one step per frame), menu, settings, credits, play, pause, won, lost. |
| `src/*.bb` | `globals.bb`, `settings.bb` (settings and best time as preferences, in `.prefs`), `world.bb` (built from code, no media; a few tweaks and the maths helpers), `screens.bb` (the menus, settings, pause and HUD in the GUI commands). |
| `theme.txt` | The look of the menus, loaded with `GuiTheme`: the dark theme with a navy ground and a gold accent. |
| `-- autotest` | A bot plays: it prints `coin taken at frame N` and `won at frame N` and ends with exit code 0, or 3 when it loses (`ExitCode`). |
| `tests/menu.txt` | A script for `--input` that walks through the menus and changes a setting. |
| `README.md`, `CREDITS.md`, `AGENTS.md`, `.gitignore` | How to run and check it; the credits table; notes for coding agents; `.prefs` and shots for git to leave out. |
| `.claude/skills/bolt3d/SKILL.md` | The agent skill (below). |

The title is made from the folder's name (`star-hopper` → "Star Hopper") unless `--title` gives it. A folder with files
in it is never written to: exit code 64.

```bash
bolt new game star-hopper
bolt run star-hopper/main.bb --headless --mute --fixed-time --frames 3000 --timeout 60 -- autotest
```

### `bolt help <topic>`

The help pages on the console, for agents and anyone at a terminal:

| | Prints |
|---|---|
| `bolt help EntityBody` | The command's signature (`EntityBody entity,mass#[,shape=0]`), whether it is Blitz3D's, Bolt's own or not implemented, and its page from `docs/help/commands`. Any case. |
| `bolt help physics-3d` | The category's page and the signature of each of its commands. Four categories share a command's name (graphics, input, string, text): `bolt help category graphics`. |
| `bolt help arrays`, `bolt help first-window` | A language page or a tutorial. |
| `bolt help agents`, `cli`, `differences`, `export`, `menus-and-settings` | `AGENTS.md`, this page, `docs/blitz-differences.md`, the export guide (`docs/help/guides/export.md`), or the GUI guide (`docs/help/guides/menus-and-settings.md`). |
| `bolt help topics` | Every category, language page, tutorial and guide. |

A word that matches nothing exits 64 and suggests close command names (`bolt help EntityBdy` → `did you mean: EntityBody, EntityBox, EntityY`).
The pages are read from the folder the variable `BOLT_HELP` names when it is set, else from `help/` beside the program
(the installed application), else from `docs/help` in a folder above it (a build in the repository). The export guide and
the GUI guide (`menus-and-settings`) are in `guides/` of that folder; the `agents`, `cli` and `differences` guides are in `agent/` beside `help/` in the
application, with the agent skill (below).

### `bolt export <file.bb> [options]`

Turns the program into an app for the computer it runs on, for players who do not have Bolt. Plain `bolt export` makes
a native app; `--dotnet-inside` makes an app with .NET inside, which needs nothing else installed.
In the IDE, File > Export… runs this command (`docs/ide.md`, "Exporting").

```
$ bolt export game/main.bb
Checking      ok
Packing       52 files, 8.5 MB of media
Tools         .NET SDK 10.0.300
Compiling     Cargo Hill 1.0, native, macOS (Apple silicon)
              dotnet publish, native, osx-arm64
              making Cargo Hill.app and signing it
Done          game/export/macos-arm64/Cargo Hill.app (23.1 MB)
Not signed: other Macs will warn before opening it. See "Signing" in the export guide.
```

On Windows the same export ends with:

```
Compiling     Cargo Hill 1.0, native, Windows (x64)
              dotnet publish, native, win-x64
              making Cargo Hill
Done          game\export\windows-x64\Cargo Hill (23.8 MB)
Not signed: Windows may show a SmartScreen warning before it opens. See "Signing" in the export guide.
```

**Apps are made on macOS, Windows and Linux**, each for the system it runs on. On a Mac the result is
`<out>/macos-arm64/<Name>.app` (or `macos-x64` with `--processor x64`, untested). On Windows it is the folder
`<out>/windows-x64/<Name>` (or `windows-arm64` with `--dotnet-inside --processor arm64`, untested). On Linux it is the
folder `<out>/linux-x64/<Name>` (or `linux-arm64` with `--dotnet-inside --processor arm64`, untested): the program,
named after the game in lower-case letters, digits and `-` (`cargo-hill`), `libglfw.so.3` and `libopenal.so` beside it,
`game/` with the media, an icon, a `.desktop` file that starts the program from wherever the folder is, and
`LICENSES.txt`. A native Linux app runs on the Linux version it was made on and newer ones, so make releases on the
oldest system you want to support; the export says so.

Options:

| Option | What it does |
| --- | --- |
| `--dotnet-inside` | Makes the app with .NET inside. |
| `--processor x64` or `arm64` | The other processor of the same system; the default is this computer's. For native apps only on macOS. |
| `--out <folder>` | Where the result goes. The default is `export` in the program's folder. |
| `--list` | Checks the program and lists every file that would be packed, with its size; builds nothing and writes nothing. Cannot be used with `--out`, `--sign`, `--keep-code` or `--get-tools`. |
| `--sign <identity>` | macOS: signs the app with this certificate (as `security find-identity -v -p codesigning` names it). Without it the app is signed ad hoc, and other Macs warn before opening it. |
| `--get-tools` | Downloads what the chosen kind of app needs, and builds nothing. Giving this option is the yes. It works with or without a file. |
| `--allow-large` | Packs more than 1 GB or 20,000 files. |
| `--keep-code` | Keeps the C# project in `code` in the result folder (also when the export fails after writing it). |
| `--help`, `-h` | Prints the usage and options of `export`. |

#### What goes into the app

Everything in the program's folder and below, except `.bb` files, hidden files (names starting with `.`),
`export.json`, the `export` folder (and the `--out` folder) and what `exclude` in `export.json` names. The number of
files and their size are always shown.

- Files that look private or like your own saves are named in a warning, and so are files git ignores: names such as
  `save*`, `*.sav`, `progress*`, `settings*`, `*score*`, `*.key` and `*.pem`. They are packed unless `exclude` names them. `.prefs` (Bolt's preferences) is a hidden file, so it is never packed; an
  exported game starts with no saved settings and keeps them in the player's save folder.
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
  "exclude": ["shots"],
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

`export-tools` is in Bolt's data folder (`~/Library/Application Support/Bolt3D` on macOS, `$XDG_DATA_HOME/bolt3d` or
`~/.local/share/bolt3d` on Linux, `%LOCALAPPDATA%\Programs\Bolt3D` on Windows), or where the environment variable `BOLT_EXPORT_TOOLS` says.

Nothing is downloaded without a yes. In a terminal `bolt export` says what is missing and asks once. With nobody to
answer (standard input redirected, as in a script), it stops with code 3 and names `--get-tools`.

Native apps also need the system's linker, which Bolt cannot install: Xcode's command line tools on macOS
(`xcode-select --install`), Visual Studio Build Tools with "Desktop development with C++" on Windows, `clang` and the
zlib development package on Linux (`clang`, or `gcc` when there is no `clang`: `sudo apt install clang zlib1g-dev`
on Debian and Ubuntu, `sudo dnf install clang zlib-devel` on Fedora). If it is missing, the export says how to get it and mentions `--dotnet-inside`; it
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

#### The Mac app

| Part | What it is |
| --- | --- |
| `Contents/MacOS/<Name>` | The game. Native: the compiled program. With .NET inside: one file holding the program, Bolt, .NET (with unused parts removed) and Aether.Physics2D as its package ships it. |
| `Contents/MacOS/libglfw.3.dylib`, `libopenal.dylib` | The window library and OpenAL Soft, each a file of its own that can be replaced. |
| `Contents/Resources/game/` | The packed media. |
| `Contents/Resources/icon.icns`, `LICENSES.txt`, `made-with-bolt.txt` | The icon, the licences, and the marker that says Bolt made the app. |
| `Contents/Info.plist` | `bolt3d.<id>`, the name, the version, the icon. |

The app is signed ad hoc (Apple silicon runs nothing unsigned), or with `--sign <identity>` under the hardened runtime
with a secure timestamp. Exporting again replaces the app only if it has the marker; the new one is built in a hidden
folder beside it and swapped in when finished, so a failed export leaves the old one.

#### The Windows app

A folder, `<out>/windows-x64/<Name>`, to zip and give away as it is. The name is the game's, with the characters Windows
does not take in a file name (`< > : " / \ | ? *`) made `-`.

| Part | What it is |
| --- | --- |
| `<Name>.exe` | The game. Native: the compiled program. With .NET inside: one file holding the program, Bolt, .NET (with unused parts removed) and Aether.Physics2D as its package ships it. A Windows program: no console window opens beside the game. It carries the icon (all sizes from 16 to 256 pixels, made from the PNG) and the name and version that Explorer's Properties show. |
| `glfw3.dll`, `soft_oal.dll` | The window library and OpenAL Soft, each a file of its own that can be replaced. |
| `game/` | The packed media. |
| `LICENSES.txt`, `made-with-bolt.txt` | The licences, and the marker that says Bolt made the app. |

Native apps need Visual Studio's C++ tools (Visual Studio or its Build Tools with "Desktop development with C++");
apps with .NET inside need nothing more. The app is not signed (see "Signing" in the export guide). Exporting again
replaces the folder only if it has the marker, as on macOS.

#### How an exported game runs

- As `bolt run --release --no-wait` runs it, with the settings of `export.json`: no debugger, and the window closes when
  the program ends. The words after the app's name are its `CommandLine()`, without `--`:
  `"Cargo Hill.app/Contents/MacOS/Cargo Hill" autotest`. `Print` also goes to standard output.
- It reads its media from `Contents/Resources/game` (on Windows, `game` beside the `.exe`; on Linux, `game` beside the
  program; from whatever folder it is started) and saves in the player's save folder,
  `~/Library/Application Support/<id>` (`%APPDATA%\<id>` on Windows, `$XDG_DATA_HOME/<id>` or `~/.local/share/<id>` on
  Linux): reading looks
  there first, then in the app; writing always goes there. A full path elsewhere is left as it is.
- A runtime error shows "The game stopped" in the window with the message, file and line until a key is pressed, is
  written to `last-error.txt` in the save folder, and ends the game with exit code 2.
- Started where no window can open (Linux with no display server, an SSH session), it says "no display to open a window
  on" on standard error and ends with exit code 69, as `bolt run` does.
- Otherwise the game ends with the code the program set with `ExitCode`, or 0, as `bolt run` does: an autotest that
  fails with `ExitCode 3` exits 3 as an app too.
- For tests: `BOLT_MUTE=1` (no sound), `BOLT_WINDOWED=1` (never fullscreen, and an error does not wait for a key) and
  `BOLT_SAVES=<folder>` (another save folder).

```bash
BOLT_MUTE=1 BOLT_WINDOWED=1 BOLT_SAVES=/tmp/saves "game/export/macos-arm64/Cargo Hill.app/Contents/MacOS/Cargo Hill" autotest
```

On Windows the game is a Windows program, so its `Print` lines reach a pipe or a file but not the console window it
was started from; send them to a file, and start it so that the shell waits for it:

```powershell
$env:BOLT_MUTE = "1"; $env:BOLT_WINDOWED = "1"
Start-Process "game\export\windows-x64\Cargo Hill\Cargo Hill.exe" autotest -Wait -NoNewWindow -RedirectStandardOutput out.txt
```

### `bolt --help`

Prints the usage (`-h` and `help` with no topic do the same).

### The agent skill

`skills/bolt3d/SKILL.md` is a skill for coding agents that load `SKILL.md` files (Claude Code and others): the loop of
`bolt help`, `bolt check` and unattended runs, and the mistakes that cost the most time. The application has a copy in
`agent/skills/bolt3d/`. To use it in a project, copy the `bolt3d` folder into the project's skills folder (for Claude
Code `.claude/skills/`); `bolt new game` does that for you. It needs no server: it tells the agent which `bolt` commands
to run, and the agent reads their output and the screenshots as it reads any file.

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | The program ended (by itself, with `End`, by closing its window, or by `q` in the debugger); `check` succeeded. A program can ask for another code with Bolt's own `ExitCode` command (for automated tests). |
| 1 | Compile error, or the file was not found; for `bolt export` also a wrong `export.json`, or a folder it will not pack. A compile error is printed to standard error as `file(line,col): text`. |
| 2 | Runtime error, printed to standard error as `file.bb(line): text`. In debug mode the Blitz call stack follows, innermost first, one `  at Function (file.bb(line))` per call and `  at main program` last. |
| 3 | `bolt export`: a tool is missing or failed (the export tools, the system's linker, or packaging). The message says what to do. |
| 64 | Bad usage: unknown command or option, missing file name, a bad `--refresh`. The usage is printed to standard error. |
| 70 | An internal error in the tool or the engine. See "Internal errors" below. |
| 69 | No display to open a window on (see [Headless runs](#headless-runs)). |
| 124 | The run was stopped by `--timeout`. |
| 130 | The program was ended with Ctrl+C (see "Ctrl+C and Ctrl+Break"). |

### Internal errors

If something in `bolt` or the engine itself fails (not your program), `bolt` prints one line,
`bolt: internal error: <ExceptionType>: <message>`, a hint, and exits with 70. To see the full .NET stack trace, set the
environment variable `BOLT_TRACE=1` and run again (in PowerShell `$env:BOLT_TRACE = "1"`). Please report these.

## Debug and release

Debug mode is the default: the program is compiled with its checks (array bounds, call stack, line tracking), runtime errors
come with the Blitz call stack, and `Stop`, Ctrl+C and Ctrl+Break pause the program at a debugger prompt; it also waits for a
key at its end so that you can read what is on the screen. `--release` compiles without the checks and without the
debugger, so it is faster, `Stop` does nothing, and the program closes its window when it ends. In debug mode, a program
that uses `Tweak` or `Watch` also has the F1 panel for changing its tweaks while it runs (the help's "Tuning with tweaks");
it is drawn over the window only, so `--shot` pictures never show it, and `--input` can press F1 (`5 key f1 press`).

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
