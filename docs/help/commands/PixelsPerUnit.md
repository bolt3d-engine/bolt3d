Sets how many screen pixels make one unit of the 2D physics. Most programs never need it; the default is 32.

## Parameters

- `pixels#`: how many pixels one unit is. It must be more than 0.

## Things to know

- All your numbers stay in pixels. The scale only changes how the physics treats them. A body moves at most 2 units in one step, which at the default scale is 3840 pixels a second, and an arrival slower than 1 unit a second (32 pixels a second) does not bounce.
- A larger value makes those limits faster; a smaller one makes them slower.
- Call it before you make any body. With a body in the world, it stops the program with `PixelsPerUnit: it can only be changed while no body exists`. Free every body with `FreeBody` first if you must change it.
- A value of 0 or less stops the program with `PixelsPerUnit: pixels must be more than 0`.
- The scale goes back to 32 when the program calls `Graphics` again.

## See also

- `BodyBounce`
- `BodyGravity`
- `UpdateBodies`
- `CreateBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
scale = 32
ball = 0

While Not KeyHit(1)
	If KeyHit(2) Then scale = 8
	If KeyHit(3) Then scale = 32
	If KeyHit(4) Then scale = 128
	If KeyHit(57) Or ball = 0
		If ball <> 0 Then FreeBody ball
		PixelsPerUnit scale
		BodyGravity 0,0
		ball = CreateCircleBody(10,1)
		PositionBody ball,20,240
		BodyVelocity ball,0,0
		PushBody ball,2400,0
		UpdateBodies
		fast# = BodyVelocityX(ball)
	EndIf
	UpdateBodies
	Cls
	Color 255,200,0
	Oval BodyX(ball)-10,BodyY(ball)-10,20,20,False
	Color 255,255,255
	Text 10,10,"Scale " + scale + "   1: 8   2: 32   3: 128   Space: fire again   Esc: quit"
	Text 10,30,"Push of 2400 pixels a second, speed after one step: " + Int(fast#)
	Flip
Wend
End
```
