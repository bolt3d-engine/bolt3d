Removes a joint between 2D bodies, so that they move freely again.

## Parameters

- `joint`: the handle of a joint made by `CreateBodyPin`, `CreateBodyWeld` or `CreateBodySpring`.

## Things to know

- The two bodies stay, and wake up.
- The handle stops being valid. Using it again stops the program with `Body joint does not exist`, so set your variable to 0 afterwards.
- Joints that belonged to a body removed with `FreeBody` are already gone: do not free their handles again.

## See also

- `CreateBodyPin`
- `CreateBodyWeld`
- `CreateBodySpring`
- `FreeBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

bar = CreateBoxBody(160,12,1)
PositionBody bar,320,200
pin = CreateBodyPin(bar,0,240,200)

While Not KeyHit(1)
	If KeyHit(57) And pin <> 0
		FreeBodyJoint pin
		pin = 0
	EndIf
	UpdateBodies
	Cls
	Color 255,255,255
	If pin <> 0 Then Oval 236,196,8,8,True
	a# = BodyAngle(bar)
	Color 255,200,0
	Line BodyX(bar) - Cos(a) * 80,BodyY(bar) - Sin(a) * 80,BodyX(bar) + Cos(a) * 80,BodyY(bar) + Sin(a) * 80
	Text 10,10,"Space: free the pin   Esc: quit"
	Flip
Wend
End
```
