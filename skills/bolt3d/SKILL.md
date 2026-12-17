---
name: bolt3d
description: Write, run and check Blitz BASIC (.bb) programs and games on Bolt3D. Use when a task involves a .bb file, Blitz3D or Blitz Basic commands, or making a game with Bolt; covers compiling with bolt check, unattended runs with screenshots, scripted input and scene dumps, and looking up commands with bolt help.
---

# Bolt3D: write a program, then check it yourself

Bolt runs Blitz3D programs (`.bb`) on .NET, with Blitz3D's 2D and 3D commands plus Bolt's own (physics, shadows,
camera effects). You cannot watch the window, so every check below runs unattended and leaves text or images you can read.

`bolt` is the installed command. In a clone of the repository, build once (`dotnet build`) and use
`tools/Bolt.Cli/bin/Debug/net10.0/Bolt.Cli` instead.

## The loop

1. **Look commands up before you use them.** `bolt help EntityBody` prints the signature and the page;
   `bolt help physics-3d` lists a category's commands; `bolt help topics` lists the rest. `bolt help agents` is the
   full guide (facts about physics, sound, text and 3D that save time).
2. **Compile.** `bolt check main.bb` prints `ok`, or `file(line,col): error` with a `hint:` line when the cause is
   a common one. Read every `warning:` line (no `WorldGravity`, no `UpdateWorld`, music that plays only once...)
   and fix it or know why it does not apply. `missing:` lines name commands Bolt does not have.
3. **Run a fixed number of frames, with fixed time, without taking the screen:**

   ```bash
   bolt run main.bb --headless --mute --fixed-time --frames 300 --shot 1,120,300 --timeout 60 < /dev/null
   ```

   - `--fixed-time`: `MilliSecs` and timers advance 1/60 s per `Flip`, so runs repeat exactly and finish fast.
   - `--shot` saves `frame-000120.png` (in the program's folder, or `--shot-dir`). **Open every shot and look at it**:
     menus, HUD, each level. A black or empty picture is a bug.
   - `--input script.txt` presses keys and moves the mouse at chosen frames (`60 key space press`,
     `+30 mouse 320,240 click`, `90 type hello`); WaitKey and Input are answered from it.
   - `--dump-scene 300` prints every entity's position, rotation, body and velocity at frame 300.
   - `--timeout` ends a run that hangs and prints where it was. Exit codes: 0 ended, 1 compile error,
     2 runtime error (`file.bb(line): message` and the call stack on stderr), 69 no display, 124 timeout.
   - `--json` gives one JSON object (exit, errors with stack, warnings, frames, shots, scenes, output) for scripts.
4. **Make results assertable.** `Print` the numbers that matter ("level 2 at frame 812", "score 40"); stdout gets a
   copy. End a test run with `ExitCode 3 : End` to report a failure through the exit code.
5. **Fix, then repeat 2 to 4.** Debug mode is the default: keep it while writing, read stderr.

## Things that cost time when you get them wrong

- No gravity until `WorldGravity`; call `UpdateWorld` every frame before `RenderWorld`.
- A dynamic body is never a source in Blitz `Collisions`: give a character a body or Blitz collisions, not both.
- Music plays once: call `PlayMusic` again when `ChannelPlaying` gives 0.
- `RenderWorld` draws into the back buffer; draw the HUD after it, then `Flip`.
- The working directory is the `.bb` file's folder: load media by paths relative to it.
- Keep settings with `SetPref "volume", 0.8` and read them with `Pref$`, `PrefInt` or `PrefFloat`: no file code, saved for the next run.
- Menus and HUDs: the `Gui…` commands (`GuiBegin` ... `GuiEnd` before `Flip`, every frame), with `SetPref`/`Pref$` for settings; `bolt run --input` drives the GUI (`key` navigates, `type` types into a focused field). Guide: `bolt help menus-and-settings`; every theme key: `bolt help theme-keys`.
- `Clamp`, `Lerp`, `InvLerp`, `Remap`, `Wrap`, `SmoothStep`, `Approach`, `Damp`, `AngleDiff`, `Dist`, `Dist3`, `Ease` and `Noise` are built in: do not write them again (a program's own function of the same name still wins); recipes (frame time, camera shake, smooth follow, easing) are under `bolt help topics`, "Cookbook".
- Tune numbers with `Tweak("player/jump", 7.5, 2, 15)`: try values with `bolt run ... --tweak player/jump=9`, keep them in `tweaks.cfg`; `bolt check --tweaks` lists them.
- Tweaks have a panel: F1 in a run opens it, to change them while the game runs (not in `--release`).
- Programs with Bolt's own commands do not run on real Blitz3D. That is fine for new work.

Start a game from the template: `bolt new game <name>` (a GUI menu, settings kept as preferences, credits, an autotest mode).
To give it to players without Bolt: `bolt export main.bb` makes an app (macOS, Windows and Linux; `bolt help export`).
