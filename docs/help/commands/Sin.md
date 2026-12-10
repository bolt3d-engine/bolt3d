Gives the sine of an angle in degrees, a number from -1 to 1 that rises and falls smoothly as the angle turns.

## Parameters

- `degrees#`: the angle in degrees. A full turn is 360. Negative angles and angles above 360 work.

## Returns

The sine, a float from -1 to 1. `Sin(0)` is 0, `Sin(90)` is 1 and `Sin(270)` is -1.

## Things to know

- The angle is in degrees, not radians, so there is no need to convert it.
- Together with `Cos` it places a point on a circle: `x = centre + Cos(angle) * radius` and `y = centre + Sin(angle) * radius`.
- The answer is a single-precision float, so a result that should be 0 is a tiny number instead: `Sin(180)` prints as -8.74228e-008. Compare with a margin, not with `=`.

## See also

- `Cos`
- `Tan`
- `ASin`
- `ATan2`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

angle# = 0
While Not KeyHit(1)
	Cls
	Color 80,80,80
	Oval 220,140,200,200,False
	x# = 320 + Cos(angle) * 100
	y# = 240 + Sin(angle) * 100
	Color 255,200,0
	Oval x - 6, y - 6, 12, 12, True
	Color 255,255,255
	Text 10,10,"Sin(" + Int(angle) + ") = " + Sin(angle)
	Text 10,30,"Esc: quit"
	angle = (angle + 1) Mod 360
	Flip
Wend
End
```
