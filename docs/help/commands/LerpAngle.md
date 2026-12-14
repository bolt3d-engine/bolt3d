Gives the angle part of the way from one angle to another, turning the short way round.

## Parameters

- `from#`: the angle at the start.
- `to#`: the angle at the end.
- `t#`: how far along: 0 gives `from#`, 1 the same direction as `to#`.

## Returns

`from#` plus `t#` times the shortest turn to `to#`. The result is not wrapped: `LerpAngle(350, 10, 0.5)` is 360. Use `Wrap` on it when it must stay in 0 to 360.

## Things to know

- A plain `Lerp` from 350 to 10 goes the long way, through 180; this goes through 0.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `AngleDiff`
- `Lerp`
- `Wrap`

## Example

```bb run
For i = 0 To 4
	Print Wrap(LerpAngle(330, 30, i / 4.0), 0, 360)
Next
```
