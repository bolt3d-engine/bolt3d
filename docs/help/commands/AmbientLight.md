Sets the dim light that reaches every surface in the world from no direction, so that parts no light shines on are not black.

## Parameters

- `red#`: the red part of the light, from 0 (none) to 255 (full).
- `green#`: the green part of the light, from 0 to 255.
- `blue#`: the blue part of the light, from 0 to 255.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- Without a call the world has an ambient light of half strength in each part, about 128, a mid grey. `AmbientLight 0,0,0` makes the sides that no light reaches black.
- Ambient light has no direction, so it lights every side of an entity the same and gives no sense of shape. Lights made with `CreateLight` add to it.
- The colour of an entity is multiplied by the light. An entity with `EntityColor 255,255,255` shows the ambient colour as it is, and a red ambient light of 255,0,0 shows it red.
- The setting stays until the next `AmbientLight`. `ClearWorld` does not reset it.
- In Blitz3D a part above 255 spills into the next one. In Bolt a value above 255 lights brighter than full, and a negative value takes light away.

## See also

- `CreateLight`
- `LightColor`
- `EntityColor`
- `EntityFX`
- `CameraClsColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -5
cube = CreateCube()
EntityColor cube, 255, 255, 255

level = 128
While Not KeyHit(1)
	If KeyDown(200) And level < 255 Then level = level + 1
	If KeyDown(208) And level > 0 Then level = level - 1
	AmbientLight level, level, level
	TurnEntity cube, 0.3, 0.6, 0
	RenderWorld
	Text 10, 10, "Ambient light: " + level
	Text 10, 30, "Up and down: change it.  Esc: quit"
	Flip
Wend
End
```
