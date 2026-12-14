Moves a value towards a target, fast when far and slower when close, the same at any frame rate.

## Parameters

- `current#`: the value now.
- `target#`: the value to move towards.
- `halfLife#`: the time in seconds to cover half of the distance left.
- `seconds#`: how much time has passed since the last call, usually one frame.

## Returns

The new value. After `halfLife#` seconds half the distance is left, after twice that a quarter, and so on. `target#` when `halfLife#` is 0 or less; `current#` when `seconds#` is 0 or less.

## Things to know

- Use it for a camera following a player, a needle on a gauge, a menu sliding in.
- It is `x = x + (target - x) * 0.1` done properly: two frames of 1/60 second end where one of 1/30 second does, so a slow computer does not change how it feels.
- Pass the real time of the frame, or 1.0 / 60 in a program that runs at 60 frames a second. The cookbook page "Frame time" shows how to measure it.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Approach`
- `Lerp`
- `SmoothStep`

## Example

```bb run
x# = 0
For frame = 1 To 6
	x# = Damp(x#, 100, 0.05, 1.0 / 60)
	Print "Frame " + frame + ": " + x#
Next
```
