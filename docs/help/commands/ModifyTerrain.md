Sets the height of one grid point of a terrain.

## Parameters

- `terrain`: the terrain.
- `terrain_x`: the point's number along x, from 0 to the terrain's size.
- `terrain_z`: the point's number along z, from 0 to the terrain's size.
- `height#`: the new height, from 0 to 1. `ScaleEntity` turns it into world units.
- `realtime`: 1 brings the data used for collisions up to date at once. Leave it out, or use 0, to update it when the next collision needs it.

## Things to know

- A terrain of size 64 has points 0 to 63 and 64. The point at the size wraps round to the one at 0, so setting x = 64 sets x = 0. A point outside 0 to the size is ignored without an error.
- A height is stored as one byte, so `TerrainHeight` gives back the nearest step of 1/255 below: 0.5 reads back as 0.498039. A value above 1 wraps: 2 reads back as 0.996078, and a negative height wraps to a high one (-0.5 reads back as 0.505882).
- Use `realtime` only when you check collisions on the same frame that you change the terrain.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a terrain stops it with `Entity is not a terrain`.

## See also

- `TerrainHeight`
- `CreateTerrain`
- `LoadTerrain`
- `TerrainSize`
- `TerrainY`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80

centre = CreatePivot()
PositionEntity centre, 16, 0, 16
cam = CreateCamera()
PositionEntity cam, 16, 18, -14
PointEntity cam, centre
light = CreateLight()
RotateEntity light, 50, 30, 0

terrain = CreateTerrain(32)
ScaleEntity terrain, 1, 6, 1
EntityColor terrain, 150, 130, 90

t# = 0
While Not KeyHit(1)
	t = t + 4
	; a ridge that moves along the terrain
	For x = 0 To 31
		For z = 0 To 31
			h# = Sin(x * 12 + t) * 0.5 + 0.5
			ModifyTerrain terrain, x, z, h
		Next
	Next
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
