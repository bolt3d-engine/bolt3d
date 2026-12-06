Sets how bouncy a 2D body is: 0 does not bounce at all, 1 keeps bouncing.

## Parameters

- `body`: the handle of a body.
- `bounce#`: from 0 to 1. A body starts with 0. A body with 0.8 leaves a hit with about 0.8 times the speed it arrived with.

## Things to know

- Where two bodies touch, the larger of their two bounces is used, so a bouncy ball bounces off a ground whose own bounce is 0.
- An arrival slower than `PixelsPerUnit` pixels per second (32 at the default scale) does not bounce, so things come to rest instead of trembling.
- The change applies at once, also to bodies already touching, and wakes the body and what touches it.
- A value below 0 or above 1 stops the program with `BodyBounce: bounce must be between 0 and 1`. A bad handle stops it with `Body does not exist`.
- A bounce of 1 may send a body off very slightly faster than it came.

## See also

- `BodyFriction`
- `BodyGravity`
- `PixelsPerUnit`
- `CreateCircleBody`
- `PositionBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,440,640,440)
dead = CreateCircleBody(20,1)
lively = CreateCircleBody(20,1)
PositionBody dead,200,60
PositionBody lively,440,60
BodyBounce lively,0.8

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 255,255,255
	Line 0,440,640,440
	Color 120,120,120
	Oval BodyX(dead)-20,BodyY(dead)-20,40,40,True
	Color 255,200,0
	Oval BodyX(lively)-20,BodyY(lively)-20,40,40,True
	Color 255,255,255
	Text 10,10,"Grey: bounce 0   Yellow: bounce 0.8   Esc: quit"
	Flip
Wend
End
```
