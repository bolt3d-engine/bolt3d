Sets how fast a 2D body turns, in degrees per second, and wakes it.

## Parameters

- `body`: the handle of the body.
- `degrees_per_second#`: the turning speed in degrees per second. Positive turns clockwise on the screen, negative anticlockwise, 0 stops the turning.

## Things to know

- This sets the speed; it does not add to it. `BodySpin` reads it back.
- The body turns about its origin, so a body made from an image should have `MidHandle` called on the image first if it should turn about its middle.
- The body slows a little by itself: its spin, like its speed, loses about 3 percent each second.
- A hit away from the body's centre, such as `PushBody` with a point, also changes its spin.
- To turn a body to an exact angle, use `RotateBody`.
- A static body (mass 0, or a line) stops the program with `SpinBody: a static body (mass 0) cannot be moved this way`.
- A bad handle stops the program with `Body does not exist`. A number that is not finite stops it with `SpinBody: every number must be finite`.

## See also

- `BodySpin`
- `RotateBody`
- `BodyAngle`
- `PushBody`
- `BodyFriction`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

img = CreateImage(100,20)
SetBuffer ImageBuffer(img)
Color 200,120,60 : Rect 0,0,100,20,True
Color 255,255,255 : Rect 0,0,100,20,False
MidHandle img
SetBuffer BackBuffer()

bar = CreateBody(img,1)
PositionBody bar,320,240
SpinBody bar,90

While Not KeyHit(1)
	If KeyHit(200) Then SpinBody bar,BodySpin(bar) + 45
	If KeyHit(208) Then SpinBody bar,BodySpin(bar) - 45
	UpdateBodies
	Cls
	DrawBody bar
	Color 255,255,255
	Text 10,10,"Up, down: spin faster or slower   Esc: quit"
	Text 10,30,"Spin: " + Int(BodySpin(bar)) + " degrees a second"
	Flip
Wend
End
```
