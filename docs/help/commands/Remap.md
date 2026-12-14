Moves a value from one range to another.

## Parameters

- `value#`: the value to move.
- `fromLow#`: the start of the range the value is in.
- `fromHigh#`: the end of the range the value is in.
- `toLow#`: what `fromLow#` becomes.
- `toHigh#`: what `fromHigh#` becomes.

## Returns

The value at the same place in the new range: `fromLow#` gives `toLow#`, `fromHigh#` gives `toHigh#`.

## Things to know

- The result is not held in the new range: wrap it in `Clamp` when it must stay there.
- The new range can run backwards: `Remap(height, 0, 100, 255, 0)` makes higher things darker.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Lerp`
- `InvLerp`
- `Clamp`

## Example

```bb run
For speed = 0 To 40 Step 10
	Print "Speed " + speed + ": engine pitch " + Int(Remap(speed, 0, 40, 11025, 44100))
Next
```
