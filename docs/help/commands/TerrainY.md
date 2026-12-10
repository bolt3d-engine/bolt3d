Returns the height of the ground of a terrain at a place, in world units, so something can stand on it.

## Parameters

- `terrain`: the terrain.
- `world_x#`: the x of the place, in world units.
- `world_y#`: the y of the place. A terrain that is level and not turned gives the same answer for any y.
- `world_z#`: the z of the place, in world units.

## Returns

The y of the point of the terrain's surface that lies above or below the place. It counts the terrain's position and its scale, so a terrain at y = 5 with a y scale of 10 and a height of 1 gives 15.

## Things to know

- It blends between the four grid points around the place, so it follows slopes smoothly, which `TerrainHeight` does not: that reads one point.
- Outside the terrain the ground counts as height 0, so the answer is the terrain's own base level.
- If the terrain is scaled to 0 on an axis, or a coordinate is not a number, the answer is not a number, and in debug mode the first time the warning `TerrainY produced NaN: the terrain is scaled to 0 on an axis, or a coordinate is not a number` is written.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a terrain stops it with `Entity is not a terrain`.

## See also

- `TerrainHeight`
- `TerrainX`
- `TerrainZ`
- `ModifyTerrain`
- `PositionEntity`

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
For gx = 0 To 32
	For gz = 0 To 32
		ModifyTerrain terrain, gx, gz, Sin(gx * 12) * 0.5 + 0.5
	Next
Next
ScaleEntity terrain, 1, 6, 1
EntityColor terrain, 90, 170, 90

ball = CreateSphere(12)
EntityColor ball, 255, 90, 60

x# = 2
While Not KeyHit(1)
	x = x + 0.1
	If x > 30 Then x = 2
	; stand the ball on the ground at this x and z
	PositionEntity ball, x, TerrainY(terrain, x, 0, 16) + 1, 16
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
