Switches the lighting of a terrain between following its slopes and treating all of it as flat ground.

## Parameters

- `terrain`: the terrain.
- `enable`: 1 lights each point by the slope of the ground there, so hills have light and shaded sides. 0 lights every point as if the ground faced straight up, so the shape of the hills is not shown by the light. Any other non-zero value counts as 1.

## Things to know

- A new terrain has shading off. With shading off the terrain is still lit: it is not full bright.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a terrain stops it with `Entity is not a terrain`.

## See also

- `CreateTerrain`
- `LoadTerrain`
- `CreateLight`
- `EntityColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 40,40,40

centre = CreatePivot()
PositionEntity centre, 16, 0, 16
cam = CreateCamera()
PositionEntity cam, 16, 16, -12
PointEntity cam, centre
light = CreateLight()
RotateEntity light, 30, 70, 0

terrain = CreateTerrain(32)
For x = 0 To 31
	For z = 0 To 31
		ModifyTerrain terrain, x, z, Sin(x * 11) * Sin(z * 11) * 0.5 + 0.5
	Next
Next
ScaleEntity terrain, 1, 8, 1
EntityColor terrain, 200, 200, 200

shading = True
n = 0
While Not KeyHit(1)
	n = n + 1
	If n Mod 60 = 0 Then shading = Not shading
	TerrainShading terrain, shading
	RenderWorld
	Text 10, 10, "Shading: " + shading + " (changes every second).  Esc: quit"
	Flip
Wend
End
```
