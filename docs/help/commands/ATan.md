Gives the angle in degrees whose tangent is the given number: the reverse of `Tan`.

## Parameters

- `float#`: a tangent, that is a slope. Any number works.

## Returns

An angle in degrees from -90 to 90. `ATan(1)` is 45 and `ATan(0)` is 0.

## Things to know

- A slope cannot tell a line going right and up from the one going left and down, so only angles from -90 to 90 come back. When you have the two sides of the triangle as separate numbers, use `ATan2`, which also gives the right half of the circle.
- A very large slope gives an angle close to 90 or -90.

## See also

- `Tan`
- `ATan2`
- `ASin`
- `ACos`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	; A line from the left-hand corner to the mouse rises by a slope.
	dx# = MouseX() - 40
	dy# = 440 - MouseY()
	Color 80,80,80
	Line 40,440,600,440
	Color 255,200,0
	Line 40,440,MouseX(),MouseY()
	Color 255,255,255
	If dx > 0
		Text 10,10,"Slope " + (dy / dx) + " is the angle " + ATan(dy / dx) + " degrees"
	EndIf
	Text 10,30,"Move the mouse to the right of the corner. Esc: quit"
	Flip
Wend
End
```
