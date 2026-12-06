Gives the angle in degrees whose cosine is the given number: the reverse of `Cos`.

## Parameters

- `float#`: a cosine, from -1 to 1.

## Returns

An angle in degrees from 0 to 180. `ACos(1)` is 0, `ACos(0)` is 90 and `ACos(-1)` is 180.

## Things to know

- A value below -1 or above 1 has no angle. The result is NaN ("not a number"), which prints as `NaN`, and the program goes on.
- It returns only angles from 0 to 180, so it cannot tell an angle above the horizontal from the mirror angle below it.

## See also

- `Cos`
- `ASin`
- `ATan`
- `ATan2`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	; The horizontal distance from the centre gives a cosine from -1 to 1.
	c# = (MouseX() - 320) / 200.0
	If c > 1 Then c = 1
	If c < -1 Then c = -1
	a# = ACos(c)
	Color 80,80,80
	Line 320,0,320,480
	Color 255,200,0
	Line 320,300,320 + Cos(a) * 150, 300 - Sin(a) * 150
	Color 255,255,255
	Text 10,10,"Cosine " + c + " is the angle " + a + " degrees"
	Text 10,30,"Move the mouse left and right. Esc: quit"
	Flip
Wend
End
```
