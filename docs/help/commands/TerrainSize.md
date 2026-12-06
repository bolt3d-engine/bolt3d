Returns how many squares a terrain has along each side.

## Parameters

- `terrain`: the terrain.

## Returns

The grid size the terrain was made with: the `grid_size` of `CreateTerrain`, or the side of the image given to `LoadTerrain` in pixels.

## Things to know

- A terrain of size 64 has height points numbered 0 to 64 along each side, so the size is also the highest point number.
- It does not depend on `ScaleEntity`: a terrain scaled to 4 times the width still has the same size.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a terrain stops it with `Entity is not a terrain`.

## See also

- `CreateTerrain`
- `LoadTerrain`
- `TerrainHeight`
- `ModifyTerrain`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

flat = CreateTerrain(16)
loaded = LoadTerrain("../media/checker.png")
ScaleEntity flat, 5, 1, 5

While Not KeyHit(1)
	Cls
	Text 10, 10, "CreateTerrain(16): " + TerrainSize(flat)
	Text 10, 30, "LoadTerrain of checker.png: " + TerrainSize(loaded)
	Text 10, 50, "Esc: quit"
	Flip
Wend
End
```
