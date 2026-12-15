Gives a number you are still tuning, such as a jump height or a speed, so that it can be changed without editing the code.

## Parameters

- `name$`: the tweak's name, such as `"player/jump"`. A `/` groups tweaks.
- `value#`: the value the code gives, used unless something else sets one.
- `low#`: the smallest value it should take, for the overlay's slider and the warnings.
- `high#`: the largest value it should take.

## Returns

The tweak's value: from `bolt run --tweak`, else from a file given with `--tweaks`, else from `tweaks.cfg` beside the program, else `value#`.

## Things to know

- Call it where the value is used, even every frame: it costs about as much as reading an array. A value changed while the program runs is used at the next call.
- `tweaks.cfg` has one `name = value` line per tweak. A game made with `bolt export` takes it along, so the tuned values ship with the game.
- `bolt run game.bb --tweak player/jump=9` tries a value without editing anything; with `--fixed-time` and a test mode, a few runs compare values exactly. After the run, Bolt names any `--tweak` the program never asked for, which is usually a typing mistake.
- `bolt check game.bb --tweaks` lists every tweak in the program, with its default, range and line.
- In a debug run, F1 opens a panel of the program's tweaks as sliders; Ctrl+S there saves `tweaks.cfg`. See the cookbook page "Tuning with tweaks".
- In debug mode, Bolt warns once in the debug log about a value outside `low#` to `high#` (it is still used), text that is not a number, and the same name asked for with another default or range (the first is used).
- Names are matched in any letter case and cannot be empty or contain `=` or a line break.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `TweakInt`
- `TweakOn`
- `Watch`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
y# = 400 : speed# = 0
While Not KeyHit(1)
	gravity# = Tweak("ball/gravity", 0.5, 0.1, 2)
	bounce# = Tweak("ball/bounce", 0.8, 0, 1)
	speed# = speed# + gravity#
	y# = y# + speed#
	If y# > 440 Then y# = 440 : speed# = -speed# * bounce#
	If KeyHit(57) Then speed# = -14
	Cls
	Oval 300, y#, 40, 40
	Text 10, 10, "Space: throw. Try: bolt run main.bb --tweak ball/bounce=0.95"
	Flip
Wend
```
