Returns the height of one grid point of a terrain, as a number from 0 to 1.

## Parameters

- `terrain`: the terrain.
- `terrain_x`: the point's number along x, from 0 up.
- `terrain_z`: the point's number along z, from 0 up.

## Returns

The height stored at that point, between 0 (flat ground) and 1. It is not multiplied by the terrain's scale. A point beyond the size of the terrain gives 0.

## Things to know

- Heights are kept as one byte each, so a value comes in steps of 1/255: after `ModifyTerrain` with 0.5 this returns 0.498039.
- A point number equal to the terrain's size reads the same as 0. A negative number, or one above the size, gives 0.
- It reads one grid point. For the height of the ground at a place between the points, use `TerrainY`, which blends the four points around it.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a terrain stops it with `Entity is not a terrain`.

## See also

- `ModifyTerrain`
- `TerrainY`
- `TerrainSize`
- `LoadTerrain`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

terrain = CreateTerrain(8)
ModifyTerrain terrain, 3, 2, 0.5
ModifyTerrain terrain, 4, 2, 1

While Not KeyHit(1)
	Cls
	For x = 0 To 5
		Text 10, 10 + x * 20, "Height at " + x + ",2: " + TerrainHeight(terrain, x, 2)
	Next
	Text 10, 150, "Esc: quit"
	Flip
Wend
End
```
