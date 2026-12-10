Sets the speed and direction of a 2D body, in pixels per second.

## Parameters

- `body`: the handle of a body with mass.
- `x#`: the speed to the right in pixels per second. Negative moves left.
- `y#`: the speed down the screen in pixels per second. Negative moves up.

## Things to know

- It replaces the velocity the body has. To add to it, use `PushBody`.
- It wakes the body.
- A static body (mass 0) and a line cannot be given a velocity: the program stops with `BodyVelocity: a static body (mass 0) cannot be moved this way`. Move those with `PositionBody`.
- The top speed is 2 physics units in one step, which is 3840 pixels per second at the default scale (see `PixelsPerUnit`). A number the physics cannot take stops the program with `BodyVelocity: a number is too large or too small for the physics`.
- A bad handle stops the program with `Body does not exist`.

## See also

- `BodyVelocityX`
- `BodyVelocityY`
- `PushBody`
- `SpinBody`
- `PositionBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

img = CreateImage(40,40)
SetBuffer ImageBuffer(img)
Color 220,150,60 : Rect 0,0,40,40,True
MidHandle img
SetBuffer BackBuffer()

ground = CreateLineBody(0,440,640,440)
crate = CreateBody(img,1)
PositionBody crate,320,400

While Not KeyHit(1)
	vx = 0
	If KeyDown(203) Then vx = -200
	If KeyDown(205) Then vx = 200
	vy = BodyVelocityY(crate)
	If KeyHit(200) Then vy = -450
	If vx <> 0 Or vy <> BodyVelocityY(crate) Then BodyVelocity crate,vx,vy
	UpdateBodies
	Cls
	Color 255,255,255
	Line 0,440,640,440
	DrawBody crate
	Text 10,10,"Left, right: walk   Up: jump   Esc: quit"
	Flip
Wend
End
```
