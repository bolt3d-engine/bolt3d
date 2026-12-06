Gives a number that says which 3D operations the graphics driver can do.

## Returns

Always 110, which stands for all the standard operations and cubic environment maps.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The number is the same on every computer.
- A program that tests the number and falls back to something simpler never takes the simpler way in Bolt.

## See also

- `HWTexUnits`
- `CountGfxDrivers`
- `Graphics3D`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

caps = GfxDriverCaps3D()
While Not KeyHit(1)
	Cls
	Text 10, 10, "Driver capabilities: " + caps
	Text 10, 30, "Esc: quit"
	Flip
Wend
End
```
