Gives a 2D body a single kick, which changes its velocity once. With a point given, the kick also turns the body.

## Parameters

- `body`: the handle of the body.
- `x#`: the impulse along x, to the right when positive. The body's velocity changes by `x#` divided by its mass, in pixels per second.
- `y#`: the impulse along y, down the screen when positive. The velocity changes by `y#` divided by the mass.
- `px#`: the x of the point where the kick hits, in pixels. Leave it out, with `py#`, to push the body's centre.
- `py#`: the y of the point where the kick hits, in pixels.

## Things to know

- The kick happens at once and is added to the velocity the body already has. A heavy body needs a bigger impulse: with a mass of 2, `PushBody ball,1800,0` adds 900 pixels a second.
- With a point away from the centre of the body, the body also spins.
- Give both `px#` and `py#`, or neither. One alone stops the program with `PushBody: give both px and py or none`.
- A push on a static body (mass 0, or a line) stops the program with `PushBody: a static body (mass 0) cannot be moved this way`.
- For a push that goes on for a while, call `ForceBody` in every frame instead.
- A bad handle stops the program with `Body does not exist`. A number that is not finite stops it with `PushBody: every number must be finite`.

## See also

- `ForceBody`
- `BodyVelocity`
- `SpinBody`
- `BodyVelocityX`
- `BodyBounce`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

floor = CreateLineBody(0,440,640,440)
wallL = CreateLineBody(0,0,0,440)
wallR = CreateLineBody(639,0,639,440)
roof = CreateLineBody(0,0,640,0)
ball = CreateCircleBody(20,2)
PositionBody ball,100,420
BodyBounce ball,0.6

While Not KeyHit(1)
	If KeyHit(205) Then PushBody ball,300,0
	If KeyHit(203) Then PushBody ball,-300,0
	If KeyHit(57) Then PushBody ball,0,-900
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-20,BodyY(ball)-20,40,40,False
	Color 255,255,255
	Text 10,10,"Left, right, Space: push   Esc: quit"
	Text 10,30,"Speed x: " + Int(BodyVelocityX(ball))
	Flip
Wend
End
```
