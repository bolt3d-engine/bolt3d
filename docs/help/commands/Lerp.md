Gives the value part of the way from one value to another.

## Parameters

- `a#`: where the way starts.
- `b#`: where the way ends.
- `t#`: how far along: 0 gives `a#`, 1 gives `b#`, 0.5 the middle.

## Returns

`a# + (b# - a#) * t#`.

## Things to know

- `t#` is not held between 0 and 1: 1.5 goes on past `b#`. Use `Clamp` on `t#` when that matters.
- With `Ease` on `t#`, the way starts or ends gently: `Lerp(a, b, Ease(t, "out-cubic"))`.
- For angles, `LerpAngle` turns the short way round.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `InvLerp`
- `Remap`
- `Ease`
- `LerpAngle`

## Example

```bb run
For i = 0 To 4
	t# = i / 4.0
	Print "t = " + t# + ": x = " + Lerp(100, 300, t#)
Next
```
