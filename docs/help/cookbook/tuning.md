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

## Finding the best value

With a test mode that plays by itself (see [Frame time](frame-time.md) and `bolt new game`), a few runs with `--fixed-time` compare values exactly. From a shell:

```
for j in 10 12 14 16; do
  bolt run main.bb --headless --fixed-time --frames 1800 --tweak player/jump=$j -- autotest
done
```

Have the test mode `Print` what matters ("level done at frame 1210"), or read the `watches` of `bolt run --json`.

## Things to know

- `bolt check main.bb --tweaks` lists every tweak with its default, range and line, so you know what there is to change.
- After a run, Bolt names any `--tweak` the program never asked for: usually a name typed wrongly.
- In debug mode, a value outside the tweak's range is used but warned about in the debug log.
