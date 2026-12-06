Removes a 2D body, and the joints that were fixed to it, from the world.

## Parameters

- `body`: the handle of the body to remove.

## Things to know

- The handle of the body, and the handles of its joints, stop being valid. Using one afterwards stops the program with `Body does not exist` or `Body joint does not exist`.
- Bodies that touched it wake up, so what rested on it falls.
- The image the body was made from is not freed. Free it with `FreeImage` if you no longer need it.
- Every body is removed by itself when the program ends or when `Graphics` is called again.
- A bad handle stops the program with `Body does not exist`.

## See also

- `CreateBody`
- `FreeBodyJoint`
- `CreateBoxBody`
- `WakeBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,440,640,440)
Dim ball(4)
For i = 0 To 4
	ball(i) = CreateCircleBody(20,1)
	PositionBody ball(i),120 + i * 100,200
Next

While Not KeyHit(1)
	If KeyHit(57) And count < 5
		FreeBody ball(count)
		count = count + 1
	EndIf
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Color 255,200,0
	For i = count To 4
		Oval BodyX(ball(i))-20,BodyY(ball(i))-20,40,40,False
	Next
	Color 255,255,255
	Text 10,10,"Space: remove a ball   Esc: quit"
	Flip
Wend
End
```
