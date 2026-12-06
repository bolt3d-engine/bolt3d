Switches hardware multitexturing in Blitz3D; in Bolt it is kept so that old programs compile, and it does nothing.

## Parameters

- `enable`: 1 or 0. Bolt ignores the value.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- Bolt always draws every texture layer of a surface in one pass, so the picture is the same with the switch on or off.
- In debug mode the first call in a run writes `HWMultiTex has no effect in Bolt` to the debug log, which is standard error when the program runs with `bolt run`.
- `HWTexUnits` tells how many texture layers the world has.

## See also

- `HWTexUnits`
- `Dither`
- `WBuffer`
- `EntityTexture`
- `TextureBlend`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -4
light = CreateLight()
cube = CreateCube()
tex = LoadTexture("../media/checker.png")
EntityTexture cube, tex

multi = 1
While Not KeyHit(1)
	If KeyHit(57) Then multi = 1 - multi
	HWMultiTex multi
	TurnEntity cube, 0.4, 0.7, 0
	RenderWorld
	Text 10, 10, "HWMultiTex " + multi + ": the picture does not change."
	Text 10, 30, "Space: switch it.  Esc: quit"
	Flip
Wend
End
```
