Gives the cosine of an angle in degrees, a number from -1 to 1. It is the sine shifted a quarter turn.

## Parameters

- `degrees#`: the angle in degrees. A full turn is 360. Negative angles and angles above 360 work.

## Returns

The cosine, a float from -1 to 1. `Cos(0)` is 1, `Cos(90)` is 0 apart from rounding and `Cos(180)` is -1.

## Things to know

- The angle is in degrees, not radians.
- With `Sin` it places a point on a circle: `x = centre + Cos(angle) * radius` and `y = centre + Sin(angle) * radius`. Angles then run clockwise on screen, because screen `y` grows downwards.
- The answer is a single-precision float, so a result that should be 0, such as `Cos(90)`, comes back as a tiny number (-4.37114e-008 for `Cos(90)`). Compare with a margin, not with `=`.

## See also

- `Sin`
- `Tan`
- `ACos`
- `ATan2`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

angle# = 0
While Not KeyHit(1)
	Cls
	Color 80,80,80
	Line 40,440,600,440
	; The dot swings left and right with the cosine.
	x# = 320 + Cos(angle) * 250
	Color 255,200,0
	Oval x - 8, 432, 16, 16, True
	Color 255,255,255
	Text 10,10,"Cos(" + Int(angle) + ") = " + Cos(angle)
	Text 10,30,"Esc: quit"
	angle = (angle + 2) Mod 360
	Flip
Wend
End
```
