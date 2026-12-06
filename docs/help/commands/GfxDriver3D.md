Tells whether a graphics driver can draw 3D.

## Parameters

- `driver`: the driver number, counted from 1 up to `CountGfxDrivers()`.

## Returns

1 when the driver can draw 3D, 0 when it cannot. Bolt's only driver, number 1, always returns 1.

## Things to know

- Any driver number other than 1 stops the program with "Illegal graphics driver index".
- It works without `Graphics`.

## See also

- `CountGfxDrivers`
- `GfxDriverName`
- `Graphics3D`
- `GfxMode3D`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	For d = 1 To CountGfxDrivers()
		If GfxDriver3D(d) Then
			Text 10,10 + d * 20,GfxDriverName(d) + " can draw 3D"
		Else
			Text 10,10 + d * 20,GfxDriverName(d) + " cannot draw 3D"
		EndIf
	Next
	Text 10,100,"Esc: quit"
	Flip
Wend
End
```
