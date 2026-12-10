Sets the pull that every 2D body feels, in pixels per second squared.

## Parameters

- `x#`: the sideways pull. Positive pulls to the right and negative to the left.
- `y#`: the downward pull. Positive pulls down the screen. A value near 600 looks natural at the default scale.

## Things to know

- A world has no gravity until you call this: without it nothing falls.
- It acts on every body with mass, and a change wakes every sleeping body.
- It is the only place the pull is set; `ForceBody` adds a push to one body for one update instead.
- Only the 2D bodies feel it. The 3D bodies of `EntityBody` have their own world.
- A `Graphics` or `Graphics3D` call frees every body, and the next body starts a world with no gravity again. Call `BodyGravity` after it.

## See also

- `UpdateBodies`
- `ForceBody`
- `PushBody`
- `PixelsPerUnit`
- `BodyAsleep`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

floor = CreateLineBody(0,460,640,460)
left = CreateLineBody(0,0,0,460)
right = CreateLineBody(639,0,639,460)
ball = CreateCircleBody(14,1)
PositionBody ball,320,200
BodyBounce ball,0.5

While Not KeyHit(1)
	gx = 0
	If KeyDown(203) Then gx = -600
	If KeyDown(205) Then gx = 600
	BodyGravity gx,600
	UpdateBodies
	Cls
	Color 255,200,0
	Oval BodyX(ball)-14,BodyY(ball)-14,28,28,True
	Color 255,255,255
	Line 0,460,640,460
	Text 10,10,"Left and right: pull sideways   Esc: quit"
	Flip
Wend
End
```
