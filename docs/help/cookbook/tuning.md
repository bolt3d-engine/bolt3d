# Tuning with tweaks

How high a jump goes, how fast an enemy turns, how bouncy a ball is: these numbers decide how a game feels, and they are found by trying. A tweak is such a number with a name: the code gives its default, and the value can be changed without editing the code, so trying ten values takes ten runs, not ten edits.

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
y# = 440 : speed# = 0 : jumps = 0
While Not KeyHit(1)
	gravity# = Tweak("player/gravity", 0.6, 0.1, 2)
	jump# = Tweak("player/jump", 12, 4, 20)
	If KeyHit(57) And y# >= 440 Then speed# = -jump# : jumps = jumps + 1
	speed# = speed# + gravity#
	y# = Clamp(y# + speed#, 0, 440)
	If y# = 440 Then speed# = 0
	Watch "player/height", Int(440 - y#)
	Cls
	Rect 300, y#, 40, 40
	Text 10, 10, "Space: jump (" + jumps + ")"
	Flip
Wend
```

## Three ways to change a value

- **For one run**: `bolt run main.bb --tweak player/jump=15 --tweak player/gravity=0.4`.
- **For good**: put it in `tweaks.cfg` beside the program, one `name = value` line each. `bolt export` packs the file, so the players get the tuned values. The code's default stays as the value to fall back on.
- **For a set of runs**: keep values in files, such as `easy.cfg` and `hard.cfg`, and pick one with `bolt run main.bb --tweaks hard.cfg`.

A `--tweak` beats a `--tweaks` file, which beats `tweaks.cfg`, which beats the code.

## Tuning while it runs: F1

In a debug run (the default of `bolt run` and the editor's Run), press **F1** once the program has used a tweak or `Watch`. A panel opens at the right of the picture: each tweak as a slider, or a check box for a `TweakOn`, in sections by the part of the name before its last `/` (`player/jump` is under PLAYER), and the `Watch` values below them, updated every frame. A • after a name marks a value that is not the code's default.

- **Up** and **Down** (or Tab) choose a value; **Left** and **Right** change it by a twentieth of its range (a `TweakInt` by at least 1). The mouse drags sliders and ticks check boxes.
- **R** puts the chosen value (or the one under the pointer) back to the code's default.
- **Ctrl+S** (on a Mac, Ctrl+S or Command+S) writes `tweaks.cfg` beside the program: a line for each value that is not its default, so the next run starts with what you found. A value that came from `--tweak` or a `--tweaks` file is written too.
- **F1** or **Esc** closes it.

While it is open the game keeps running and drawing, but gets no keys, mouse buttons or wheel (a key you let go of still reaches it), its mouse does not move (a game that steers with the mouse stays still, and the pointer is shown), and its own `Gui…` sees nothing. The program sees a new value at its next `Tweak` call, which is why the example above reads its tweaks every frame: a value read once into a variable at the start does not change.

The panel is drawn over the window, not into the program's picture: `--shot` pictures, `ReadPixel` and `SaveBuffer` never show it. It closes by itself when the program waits for the player (`WaitKey`, `Input`, `WaitMouse`), and there is no F1 panel in `--release` runs or in a game made with `bolt export`. Before the program uses a tweak or `Watch`, F1 is an ordinary key.

## Finding the best value

With a test mode that plays by itself (see [Frame time](frame-time.md) and `bolt new game`), a few runs with `--fixed-time` compare values exactly. From a shell:

```
for j in 10 12 14 16; do
  bolt run main.bb --headless --fixed-time --frames 1800 --tweak player/jump=$j -- autotest
done
```

Have the test mode `Print` what matters ("level done at frame 1210"), or read the `watches` of `bolt run --json`.

The games [Nimbus Roll](example:games/nimbus-roll/main.bb), [TENSILE](example:games/tensile/main.bb), [Cargo Hill](example:games/cargo-hill/main.bb), [Emberwall](example:games/emberwall/main.bb) and [Dustline](example:games/dustline/main.bb) have their numbers as tweaks with a test mode (`autotest`, `balance`) that tells what a changed value does; each README's "Tuning" section has the commands.

## Things to know

- `bolt check main.bb --tweaks` lists every tweak with its default, range and line, so you know what there is to change.
- After a run, Bolt names any `--tweak` the program never asked for: usually a name typed wrongly.
- In debug mode, a value outside the tweak's range is used but warned about in the debug log. Its slider shows it at the nearer end, and moves it only when you do.
