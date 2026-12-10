Gives the tangent of an angle in degrees: the sine divided by the cosine, the slope of a line at that angle.

## Parameters

- `degrees#`: the angle in degrees. A full turn is 360.

## Returns

The tangent as a float. `Tan(0)` is 0 and `Tan(45)` is 1. It grows without limit near 90 and 270 degrees: `Tan(90)` is about -22877300, not an error.

## Things to know

- The angle is in degrees, not radians.
- The tangent is not limited to -1 to 1. Near 90 degrees the result is very large, and it changes sign across 90, so do not divide by it without a check.
- To find an angle from a slope, use `ATan`. `ATan2` is better when you have both sides of the triangle.

## See also

- `Sin`
- `Cos`
- `ATan`
- `ATan2`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

angle# = 0
While Not KeyHit(1)
	Cls
	; A line leaves the corner at the given angle and the ramp's height is Tan.
	Color 80,80,80
	Line 40,440,440,440
	Line 440,440,440,40
	Color 255,200,0
	h# = Tan(angle) * 400
	Line 40,440,440,440 - h
	Color 255,255,255
	Text 10,10,"Tan(" + Int(angle) + ") = " + Tan(angle)
	Text 10,30,"Esc: quit"
	angle = angle + 0.25
	If angle > 45 Then angle = 0
	Flip
Wend
End
```
