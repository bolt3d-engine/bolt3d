Sets how much detail a terrain is drawn with. Bolt keeps the numbers and draws every terrain at full detail, so it changes nothing you can see.

## Parameters

- `terrain`: the terrain.
- `detail_level`: the level of detail asked for. It is stored and not used.
- `morph`: 1 asks for the terrain to blend between levels of detail. Leave it out for 0. It is stored and not used.

## Things to know

- Bolt draws every square of a terrain, in chunks, and skips chunks outside the view. Heights, collisions and picks are the same as always, and there is no popping.
- In debug mode, the first call writes the warning `TerrainDetail has no effect in Bolt`.
- In Blitz3D this command sets how many triangles the terrain uses, fewer far away.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a terrain stops it with `Entity is not a terrain`.
- A program written for Blitz3D can keep the call. Leave it out of a new program.

## See also

- `CreateTerrain`
- `LoadTerrain`
- `TerrainShading`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80

centre = CreatePivot()
PositionEntity centre, 32, 0, 32
cam = CreateCamera()
PositionEntity cam, 32, 25, -25
PointEntity cam, centre
light = CreateLight()
RotateEntity light, 50, 30, 0

terrain = CreateTerrain(64)
For x = 0 To 63
	For z = 0 To 63
		ModifyTerrain terrain, x, z, Sin(x * 8) * Cos(z * 8) * 0.5 + 0.5
	Next
Next
ScaleEntity terrain, 1, 8, 1
EntityColor terrain, 110, 170, 100
; kept for programs written for Blitz3D; the picture does not change
TerrainDetail terrain, 2000, True

While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
