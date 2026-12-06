Returns the name of a graphics driver as text.

## Parameters

- `driver`: the driver number, counted from 1 up to `CountGfxDrivers()`.

## Returns

The driver's name. Bolt has one driver, number 1, named "Primary Display Driver".

## Things to know

- Any number other than 1 stops the program with "Illegal graphics driver index".
- It works without `Graphics`.

## See also

- `CountGfxDrivers`
- `GfxDriver3D`
- `SetGfxDriver`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	For d = 1 To CountGfxDrivers()
		Text 10,10 + d * 20,"Driver " + d + ": " + GfxDriverName(d)
	Next
	Text 10,100,"Esc: quit"
	Flip
Wend
End
```
