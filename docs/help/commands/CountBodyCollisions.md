Counts how many other 2D bodies a body touched during the last update of the world.

## Parameters

- `body`: the handle of the body.

## Returns

The number of touching bodies, 0 when it touched none. Read each one with `BodyCollisionBody`, `BodyCollisionX` and `BodyCollisionY`, using an index from 1 up to this count.

## Things to know

- The count is from the last `UpdateBodies` that took a step, so ask for it after `UpdateBodies`. An `UpdateBodies` with 0 changes nothing.
- A pair counts once for each body: if a ball touches a crate, the ball reports the crate and the crate reports the ball.
- A body that is asleep reports nothing, even where it rests on the ground. A pair that is asleep at rest reports nothing.
- A bad handle stops the program with `Body does not exist`.

## See also

- `BodyCollisionBody`
- `BodyCollisionX`
- `BodyCollisionY`
- `BodyAsleep`
- `UpdateBodies`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

floor = CreateLineBody(0,440,640,440)
ball = CreateCircleBody(20,1)
PositionBody ball,320,60
BodyBounce ball,0.6

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-20,BodyY(ball)-20,40,40,False
	n = CountBodyCollisions(ball)
	Color 255,255,255
	Text 10,10,"Touching: " + n
	If n > 0 Then Text 10,30,"At " + Int(BodyCollisionX(ball,1)) + "," + Int(BodyCollisionY(ball,1))
	Text 10,50,"Esc: quit"
	Flip
Wend
End
```
