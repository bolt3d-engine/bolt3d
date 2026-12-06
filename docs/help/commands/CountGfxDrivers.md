Returns how many graphics drivers the computer has, for programs that let the player choose one.

## Returns

The number of drivers. Bolt always returns 1: the driver is named "Primary Display Driver".

## Things to know

- The drivers are numbered from 1. `GfxDriverName` gives a name, `GfxDriver3D` says whether it can draw 3D, and `SetGfxDriver` picks one.
- Bolt has one driver on every machine, so a loop from 1 to `CountGfxDrivers()` runs once.
- It works without `Graphics`.

## See also

- `GfxDriverName`
- `GfxDriver3D`
- `SetGfxDriver`
- `CountGfxModes`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Graphics drivers: " + CountGfxDrivers()
	For d = 1 To CountGfxDrivers()
		Text 10,10 + d * 20,d + ": " + GfxDriverName(d)
	Next
	Text 10,100,"Esc: quit"
	Flip
Wend
End
```
