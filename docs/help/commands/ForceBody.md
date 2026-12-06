Pushes a 2D body with a steady force during the next `UpdateBodies`, such as a thruster or a wind.

## Parameters

- `body`: the handle of the body.
- `x#`: the force along x, to the right when positive, in mass times pixels per second squared.
- `y#`: the force along y, down the screen when positive, in the same unit.
- `px#`: the x of the point where the force acts, in pixels. Leave it out, with `py#`, to act on the body's centre.
- `py#`: the y of the point where the force acts, in pixels.

## Things to know

- The force acts for the next `UpdateBodies` only and is then forgotten. To keep pushing, call `ForceBody` again before every `UpdateBodies`.
- A force of `f#` on a body of mass `m#` speeds it up by `f#` divided by `m#` pixels per second, every second. The body gains 100 pixels a second each second from `ForceBody b,200,0` when its mass is 2.
- With a point, the force acts at that point instead of at the centre of the body.
- Give both `px#` and `py#`, or neither. One alone stops the program with `ForceBody: give both px and py or none`.
- A force on a static body (mass 0, or a line) stops the program with `ForceBody: a static body (mass 0) cannot be moved this way`.
- A bad handle stops the program with `Body does not exist`. A number that is not finite stops it with `ForceBody: every number must be finite`.

## See also

- `PushBody`
- `UpdateBodies`
- `BodyGravity`
- `BodyVelocity`
- `SpinBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

box = CreateBoxBody(60,30,1)
PositionBody box,320,240

While Not KeyHit(1)
	If KeyDown(205) Then ForceBody box,300,0
	If KeyDown(203) Then ForceBody box,-300,0
	If KeyDown(200) Then ForceBody box,0,-300
	If KeyDown(208) Then ForceBody box,0,300
	UpdateBodies
	Cls
	Color 255,200,0
	Rect BodyX(box)-30,BodyY(box)-15,60,30,False
	Color 255,255,255
	Text 10,10,"Arrow keys: thrust   Esc: quit"
	Text 10,30,"Speed: " + Int(BodyVelocityX(box)) + ", " + Int(BodyVelocityY(box))
	Flip
Wend
End
```
