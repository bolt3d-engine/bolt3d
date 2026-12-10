Switches dithering of the 3D picture in Blitz3D; in Bolt it is kept so that old programs compile, and it does nothing.

## Parameters

- `enable`: 1 or 0. Bolt ignores the value.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- It changes nothing in the picture, and Bolt's window always has full colour.
- In debug mode the first call in a run writes `Dither has no effect in Bolt` to the debug log, which is standard error when the program runs with `bolt run`.

## See also

- `WBuffer`
- `HWMultiTex`
- `Graphics3D`
- `AntiAlias`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -4
light = CreateLight()
cube = CreateCube()

dither = 1
While Not KeyHit(1)
	If KeyHit(57) Then dither = 1 - dither
	Dither dither
	TurnEntity cube, 0.4, 0.7, 0
	RenderWorld
	Text 10, 10, "Dither " + dither + ": the picture does not change."
	Text 10, 30, "Space: switch it.  Esc: quit"
	Flip
Wend
End
```
