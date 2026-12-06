Returns the x of the point of a terrain's surface that lies above or below a world point.

## Parameters

- `terrain`: the terrain.
- `world_x#`: the x of the world point.
- `world_y#`: the y of the world point.
- `world_z#`: the z of the world point.

## Returns

The x, in world units, of the surface point. For a terrain that is not turned this is `world_x#`. For a turned terrain the surface point lies in the terrain's own space straight above or below the world point, so its x can differ.

## Things to know

- The three values `TerrainX`, `TerrainY` and `TerrainZ` give one point. `TerrainY` is the one most programs need, to keep something standing on the ground.
- If the terrain is scaled to 0 on an axis, or a coordinate is not a number, the answer is not a number, and in debug mode the first time the warning `TerrainX produced NaN: the terrain is scaled to 0 on an axis, or a coordinate is not a number` is written.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a terrain stops it with `Entity is not a terrain`.

## See also

- `TerrainY`
- `TerrainZ`
- `TerrainHeight`
- `EntityX`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

terrain = CreateTerrain(8)
ModifyTerrain terrain, 2, 2, 1

n = 0
While Not KeyHit(1)
	n = n + 1
	; every second, roll the terrain by 45 degrees or put it back
	If n Mod 60 = 0 Then
		If EntityRoll(terrain) = 0 Then RotateEntity terrain, 0, 0, 45 Else RotateEntity terrain, 0, 0, 0
	EndIf
	Cls
	Text 10, 10, "Terrain roll: " + EntityRoll(terrain)
	Text 10, 30, "World point 2, 5, 2"
	Text 10, 50, "Surface x: " + TerrainX(terrain, 2, 5, 2)
	Text 10, 70, "Surface y: " + TerrainY(terrain, 2, 5, 2)
	Text 10, 90, "Surface z: " + TerrainZ(terrain, 2, 5, 2)
	Text 10, 120, "Esc: quit"
	Flip
Wend
End
```
