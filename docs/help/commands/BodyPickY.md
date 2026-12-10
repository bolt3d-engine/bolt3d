Gives the y of the point where the last `BodyPick` hit a body, in pixels.

## Returns

The y of the hit, counted from the top of the screen (y grows downwards). It is 0 after a `BodyPick` that missed, and 0 before any `BodyPick` has been made.

## Things to know

- It changes only when `BodyPick` is called. Moving the body afterwards does not change it.
- `BodyPickX` gives the other coordinate. Read both after the same `BodyPick`.
- A pick from inside a body passes through that body, so the point is where the line met the next one.

## See also

- `BodyPick`
- `BodyPickX`
- `CreateLineBody`
- `BodyX`
- `BodyY`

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
