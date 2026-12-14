Gives the shortest turn, in degrees, from one angle to another.

## Parameters

- `from#`: the angle now.
- `to#`: the angle to turn to.

## Returns

The turn from -180 up to, but not including, 180: positive one way, negative the other. `AngleDiff(350, 10)` is 20, not -340.

## Things to know

- Use it so that a turret or a character turns the short way round: `yaw# = yaw# + Clamp(AngleDiff(yaw#, wanted#), -3, 3)` turns at most 3 degrees a frame.
- The angles may be any size: 765 counts as 45.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `LerpAngle`
- `Wrap`

## Example

```bb run
Print AngleDiff(350, 10)
Print AngleDiff(10, 350)
Print AngleDiff(0, 90)
```
