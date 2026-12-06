Turns a 2D body to an angle, in degrees clockwise on the screen, about its origin.

## Parameters

- `body`: the handle of the body.
- `angle#`: the new angle in degrees. 0 is the angle a body is made with, and a positive angle turns it clockwise on the screen.

## Things to know

- This sets the angle; it does not add to it. `BodyAngle` reads it back, as a number from -180 up to 180, so 190 reads as -170.
- The body turns about its origin: the middle of a box, circle or line, and the image's handle for `CreateBody`.
- A static body reads the new angle at once, and is swept there by the next `UpdateBodies`, carrying and pushing what touches it.
- To make a body keep turning, use `SpinBody`.
- A bad handle stops the program with `Body does not exist`. A number that is not finite stops it with `RotateBody: every number must be finite`.

## See also

- `BodyAngle`
- `SpinBody`
- `PositionBody`
- `DrawBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

img = CreateImage(120,20)
SetBuffer ImageBuffer(img)
Color 200,120,60 : Rect 0,0,120,20,True
Color 255,255,255 : Rect 0,0,120,20,False
MidHandle img
SetBuffer BackBuffer()

bar = CreateBody(img,0)
PositionBody bar,320,240
a = 0

While Not KeyHit(1)
	a = a + 1
	RotateBody bar,a
	UpdateBodies
	Cls
	DrawBody bar
	Color 255,255,255
	Text 10,10,"Angle: " + Int(BodyAngle(bar)) + "   Esc: quit"
	Flip
Wend
End
```
