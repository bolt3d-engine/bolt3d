Makes a 2D body shaped like a box and returns its handle. The body is not drawn; you draw it yourself from its place.

## Parameters

- `width#`: how wide the box is, in pixels. It must be more than 0.
- `height#`: how high the box is, in pixels. It must be more than 0.
- `mass#`: how heavy the body is. 0 makes a static body that gravity and pushes never move. A value above 0 makes a body that they move.

## Returns

The handle of the new body.

## Things to know

- The box starts at 0,0, with its origin at its centre. `BodyX` and `BodyY` give the centre, and `RotateBody` turns the box about it. Use `PositionBody` to put it where you want it.
- Nothing falls until you call `BodyGravity`, and nothing moves until you call `UpdateBodies`.
- A body made this way has no image, so `DrawBody` refuses it with `DrawBody: this body has no image; make it with CreateBody`. Draw it yourself with `Rect` or `Line` from `BodyX`, `BodyY` and `BodyAngle`.
- A width or height of 0 or less stops the program with `CreateBoxBody: width and height must be more than 0`. A mass below 0 stops it with `CreateBoxBody: mass must be 0 or more`.
- A number that is not finite stops the program with `CreateBoxBody: every number must be finite`.
- Free the body with `FreeBody` when you no longer need it.

## See also

- `CreateBody`
- `CreateCircleBody`
- `CreateLineBody`
- `PositionBody`
- `FreeBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateBoxBody(600,20,0)
PositionBody ground,320,450
crate = CreateBoxBody(60,40,1)
PositionBody crate,320,100

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 120,120,120
	Rect 20,440,600,20,True
	Color 255,200,0
	Rect BodyX(crate)-30,BodyY(crate)-20,60,40,False
	Color 255,255,255
	Text 10,10,"y " + Int(BodyY(crate)) + "   Esc: quit"
	Flip
Wend
End
```
