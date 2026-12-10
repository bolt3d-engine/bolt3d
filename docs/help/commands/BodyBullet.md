Keeps a fast 2D body from passing through thin bodies that can move.

## Parameters

- `body`: the handle of a body.
- `enable`: 0 switches it off, any other value on. A body starts with it off.

## Things to know

- Every body is already kept from passing through static bodies and lines. A bullet is also kept from passing through thin bodies with mass, moving or not.
- It costs some time in each step, so use it only for small, fast bodies.
- It does nothing on a static body.
- A bad handle stops the program with `Body does not exist`.

## See also

- `CreateCircleBody`
- `BodyVelocity`
- `PushBody`
- `CreateBoxBody`
- `PixelsPerUnit`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stop = CreateLineBody(600,0,600,480)
wall = CreateBoxBody(3.2,200,1)
PositionBody wall,400,240
shot = CreateCircleBody(3.2,1)
PositionBody shot,100,240
BodyBullet shot,True
BodyVelocity shot,3200,0

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 255,255,255
	Rect BodyX(wall)-2,BodyY(wall)-100,3,200,True
	Color 255,200,0
	Oval BodyX(shot)-3,BodyY(shot)-3,7,7,True
	Color 255,255,255
	Text 10,10,"The shot stays on the left of the wall. Without BodyBullet it goes through. Esc: quit"
	Flip
Wend
End
```
