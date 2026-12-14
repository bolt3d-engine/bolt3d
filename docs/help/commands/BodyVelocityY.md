Gives how fast a 2D body moves up or down the screen, in pixels per second.

## Parameters

- `body`: the handle of a body.

## Returns

The speed down the screen in pixels per second. A body moving up gives a negative number. A static body or a line gives 0.

## Things to know

- It is the speed the last `UpdateBodies` left, or what `BodyVelocity` or `PushBody` set since. `BodyVelocityX` gives the sideways speed.
- A body falling under `BodyGravity` gives a growing positive number.
- A bad handle stops the program with `Body does not exist`.

## See also

- `BodyVelocityX`
- `BodyVelocity`
- `PushBody`
- `BodyY`
- `BodySpin`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,440,640,440)
left = CreateLineBody(0,0,0,440)
right = CreateLineBody(639,0,639,440)
ball = CreateCircleBody(14,1)
PositionBody ball,60,420
BodyBounce ball,0.8
BodyVelocity ball,220,-420

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 255,255,255
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-14,BodyY(ball)-14,28,28,True
	Color 255,255,255
	Text 10,10,"Sideways: " + BodyVelocityX(ball)
	Text 10,30,"Up and down: " + BodyVelocityY(ball)
	Flip
Wend
End
```
