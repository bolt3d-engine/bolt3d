Finds the first 2D body that a straight line crosses, and returns its handle.

## Parameters

- `x1#`: where the line starts, x in pixels.
- `y1#`: where the line starts, y in pixels.
- `x2#`: where the line ends, x in pixels.
- `y2#`: where the line ends, y in pixels.

## Returns

The handle of the body nearest to the start of the line that the line touches, or 0 when it touches none.

## Things to know

- Static bodies and lines count, and a static one is seen where it was put even before the next `UpdateBodies`.
- A body that the line starts inside is passed through, so a pick from inside a body finds what lies beyond it.
- `BodyPickX` and `BodyPickY` then give where the line hit. After a miss they read 0 and 0.
- Without any body in the world the answer is 0.
- A number that is not finite stops the program with `BodyPick: every number must be finite`.

## See also

- `BodyPickX`
- `BodyPickY`
- `CreateLineBody`
- `CreateBoxBody`
- `BodyX`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

a = CreateBoxBody(100,100,0)
PositionBody a,160,300
b = CreateCircleBody(60,0)
PositionBody b,420,300

x = 0
While Not KeyHit(1)
	x = (x + 3) Mod 640
	hit = BodyPick(x,20,x,460)
	Cls
	Color 255,255,255
	Rect 110,250,100,100,False
	Oval 360,240,120,120,False
	Color 80,80,80
	Line x,20,x,460
	Color 255,200,0
	If hit <> 0
		Oval BodyPickX()-4,BodyPickY()-4,8,8,True
		If hit = a Then Text 10,10,"Hits the box"
		If hit = b Then Text 10,10,"Hits the circle"
	Else
		Text 10,10,"Hits nothing"
	EndIf
	Flip
Wend
End
```
