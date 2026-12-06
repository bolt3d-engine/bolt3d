Gives the handle of the other body in one of a body's collisions from the last `UpdateBodies`.

## Parameters

- `body`: the handle of a body.
- `index`: which collision, from 1 up to `CountBodyCollisions` of the same body.

## Returns

The handle of the other body. A line or a static body has a handle like any other, so it can be told apart by comparing it with the handle you got from its `Create` command.

## Things to know

- Call `CountBodyCollisions` first: an `index` below 1 or above the count stops the program with `Collision index out of range`.
- There is one record for each other body touched in any step of the last `UpdateBodies` that took a step. The other body has a record for this body too.
- A body that is asleep reports nothing, also where it rests on the ground.
- `FreeBody` removes every record that names the freed body at once.
- A bad `body` handle stops the program with `Body does not exist`.

## See also

- `CountBodyCollisions`
- `BodyCollisionX`
- `BodyCollisionY`
- `UpdateBodies`
- `BodyAsleep`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,440,640,440)
block = CreateBoxBody(80,40,0)
PositionBody block,320,400
ball = CreateCircleBody(16,1)
PositionBody ball,320,60
BodyBounce ball,0.7

touching$ = "nothing"
While Not KeyHit(1)
	UpdateBodies
	For i = 1 To CountBodyCollisions(ball)
		other = BodyCollisionBody(ball,i)
		If other = block Then touching$ = "the block"
		If other = ground Then touching$ = "the ground"
	Next
	Cls
	Color 255,255,255
	Line 0,440,640,440
	Rect BodyX(block)-40,BodyY(block)-20,80,40,True
	Color 255,200,0
	Oval BodyX(ball)-16,BodyY(ball)-16,32,32,True
	Color 255,255,255
	Text 10,10,"Last touched: " + touching$
	Flip
Wend
End
```
