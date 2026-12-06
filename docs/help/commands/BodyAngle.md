Gives how far a 2D body is turned, in degrees clockwise on screen.

## Parameters

- `body`: the handle of a body made by `CreateBody`, `CreateBoxBody`, `CreateCircleBody` or `CreateLineBody`.

## Returns

The angle in degrees, from -180 up to but not including 180. A body turned to 270 reads -90, and one turned to 180 reads -180. Positive is clockwise on the screen, because y counts down.

## Things to know

- A new body starts at 0. `RotateBody` sets the angle, `SpinBody` makes it turn, and collisions change it.
- On a static body or a line, `RotateBody` shows in `BodyAngle` at once; the world moves the body there at the next `UpdateBodies`.
- A bad handle, or one whose body was freed, stops the program with `Body does not exist`.
- `DrawBody` draws the body turned by this angle.

## See also

- `RotateBody`
- `SpinBody`
- `BodySpin`
- `BodyX`
- `DrawBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

img = CreateImage(80,30)
SetBuffer ImageBuffer(img)
Color 220,150,60 : Rect 0,0,80,30,True
Color 255,255,255 : Rect 70,0,10,30,True
MidHandle img
SetBuffer BackBuffer()

bar = CreateBody(img,1)
PositionBody bar,320,240
SpinBody bar,90

While Not KeyHit(1)
	UpdateBodies
	Cls
	DrawBody bar
	Color 255,255,255
	Text 10,10,"Angle: " + BodyAngle(bar)
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
