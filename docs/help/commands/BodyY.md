Gives the y of a 2D body's origin, in pixels from the top of the screen.

## Parameters

- `body`: the handle of a body.

## Returns

The y of the body's origin in pixels. It grows down the screen. For a body made from an image the origin is the image's handle (read once when the body was made), for a box or circle body it is the centre, and for a line it is the middle of the line.

## Things to know

- It is a decimal number, not rounded. `DrawBody` rounds it to whole pixels when it draws.
- `PositionBody` sets it. A body falling under `BodyGravity` has a growing y. On a static body the new value shows at once, though the world moves the body there at the next `UpdateBodies`.
- A bad handle stops the program with `Body does not exist`.

## See also

- `BodyX`
- `PositionBody`
- `BodyAngle`
- `DrawBody`
- `BodyVelocityY`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,440,640,440)
ball = CreateCircleBody(14,1)
PositionBody ball,60,100
BodyBounce ball,0.8
BodyVelocity ball,150,0

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 255,255,255
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-14,BodyY(ball)-14,28,28,True
	Color 255,255,255
	Text 10,10,"x: " + BodyX(ball)
	Text 10,30,"y: " + BodyY(ball)
	Flip
Wend
End
```
