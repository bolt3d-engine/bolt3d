Chooses the graphics driver that the mode commands then ask about.

## Parameters

- `driver`: the driver number, counted from 1 up to `CountGfxDrivers()`.

## Things to know

- Bolt has one driver, number 1. Any other number stops the program with "Illegal graphics driver index".
- Choosing a driver empties the list of modes that `CountGfxModes` made, so `GfxModeWidth` and the other mode commands stop with "Illegal graphics mode index" until `CountGfxModes` is called again.
- It does not open a window. `Graphics` does that.
- It works without `Graphics`.

## See also

- `CountGfxDrivers`
- `GfxDriverName`
- `CountGfxModes`
- `Graphics`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

SetGfxDriver 1
n = CountGfxModes()
While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,"Driver 1: " + GfxDriverName(1)
	Text 10,60,"It lists " + n + " modes"
	Flip
Wend
End
```
