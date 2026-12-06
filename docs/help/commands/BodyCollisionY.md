Gives the y of the point where a body touched another body, in pixels.

## Parameters

- `body`: the handle of a body.
- `index`: which collision, from 1 up to `CountBodyCollisions` of the same body.

## Returns

The y of the contact point in pixels, counted from the top of the screen (y grows downwards). The point lies midway between the surfaces of the two shapes.

## Things to know

- The collisions are those of the last `UpdateBodies` that took a step. An `UpdateBodies` that takes no step leaves them as they were.
- An `index` below 1 or above `CountBodyCollisions` stops the program with `Collision index out of range`. A bad handle stops it with `Body does not exist`.
- A body that is asleep has no collisions to report.
- `BodyCollisionX` gives the matching x, and `BodyCollisionBody` says which body was touched.

## See also

- `BodyCollisionX`
- `BodyCollisionBody`
- `CountBodyCollisions`
- `UpdateBodies`
- `BodyBounce`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,440,640,440)
ball = CreateCircleBody(16,1)
PositionBody ball,100,60
BodyBounce ball,0.7
BodyVelocity ball,120,0

hx = -1
hy = -1
While Not KeyHit(1)
	UpdateBodies
	If CountBodyCollisions(ball) > 0
		hx = BodyCollisionX(ball,1)
		hy = BodyCollisionY(ball,1)
	EndIf
	Cls
	Color 255,255,255
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-16,BodyY(ball)-16,32,32,True
	Color 255,60,60
	Rect hx-3,hy-3,7,7,True
	Color 255,255,255
	Text 10,10,"Red: the last contact point. Esc: quit"
	Flip
Wend
End
```
