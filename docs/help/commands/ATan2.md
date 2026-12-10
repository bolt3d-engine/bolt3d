Gives the angle in degrees of the direction to a point, from -180 to 180, using both sides of the triangle so it knows which quarter of the circle the point is in.

## Parameters

- `floata#`: the height of the point: the vertical distance from the starting point (the "y" side).
- `floatb#`: the width of the point: how far it is across from the starting point (the "x" side).

## Returns

An angle in degrees from -180 to 180, counted from the direction `floatb#` points along, towards `floata#`. `ATan2(1,1)` is 45, `ATan2(1,0)` is 90, `ATan2(0,-1)` is 180 and `ATan2(-1,0)` is -90.

## Things to know

- The height comes first and the width second. This is the reverse of the order in which most programs write coordinates.
- On screen `y` grows downwards. Passing `targetY - y` as the height therefore gives a positive angle for a point below the start, and angles run clockwise from the right.
- With both numbers 0, the result is 0.
- It is the way to aim at something: `ATan2(targetY - y, targetX - x)` is the angle that `Cos` and `Sin` turn back into a direction, as the example shows.

## See also

- `ATan`
- `Sin`
- `Cos`
- `Sqr`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	; An arrow from the centre aims at the mouse.
	a# = ATan2(MouseY() - 240, MouseX() - 320)
	Color 80,80,80
	Oval 220,140,200,200,False
	Color 255,200,0
	Line 320,240,320 + Cos(a) * 100, 240 + Sin(a) * 100
	Color 255,255,255
	Text 10,10,"Angle to the mouse: " + a + " degrees"
	Text 10,30,"Move the mouse around the centre. Esc: quit"
	Flip
Wend
End
```
