Makes a 2D body shaped like a circle and returns its handle. The body is not drawn; you draw it yourself from its place.

## Parameters

- `radius#`: the radius of the circle, in pixels. It must be more than 0.
- `mass#`: how heavy the body is. 0 makes a static body that gravity and pushes never move. A value above 0 makes a body that they move.

## Returns

The handle of the new body.

## Things to know

- The circle starts at 0,0, with its origin at its centre. Use `PositionBody` to put it where you want it.
- Nothing falls until you call `BodyGravity`, and nothing moves until you call `UpdateBodies`.
- A body made this way has no image, so `DrawBody` refuses it with `DrawBody: this body has no image; make it with CreateBody`. Draw it yourself with `Oval` from `BodyX` and `BodyY`.
- A radius of 0 or less stops the program with `CreateCircleBody: radius must be more than 0`. A mass below 0 stops it with `CreateCircleBody: mass must be 0 or more`.
- A number that is not finite stops the program with `CreateCircleBody: every number must be finite`.
- Free the body with `FreeBody` when you no longer need it.

## See also

- `CreateBoxBody`
- `CreateBody`
- `CreateLineBody`
- `BodyBounce`
- `FreeBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,440,640,440)
ball = CreateCircleBody(25,1)
PositionBody ball,320,60
BodyBounce ball,0.7

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-25,BodyY(ball)-25,50,50,False
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
