Creates a flat terrain, a square grid of height points that you can raise into hills, and returns its handle.

## Parameters

- `grid_size`: how many squares the grid has along each side. It must be a power of two from 1 to 16384 (1, 2, 4, 8 and so on). The terrain has `grid_size + 1` height points along each side.
- `parent`: an entity to attach the terrain to, or 0 for none. Leave it out for none.

## Returns

The handle of the new terrain.

## Things to know

- A new terrain is flat at height 0. Raise points with `ModifyTerrain`. Heights run from 0 to 1, and `ScaleEntity` stretches them: with a y scale of 20 a height of 1 is 20 units tall.
- The terrain starts at its position and reaches `grid_size` units along x and along z. Each square is 1 unit wide at scale 1, so use `ScaleEntity` to make it larger.
- A `grid_size` that is not a power of two, or is above 16384, stops the program with `Illegal terrain size`. A `parent` that is not an entity stops it with `Parent entity does not exist`.
- Bolt draws every square of a terrain at full detail, so a big terrain costs memory: about 5 bytes for each square, plus the graphics card's memory for the part in view.
- In Blitz3D a size above 16384 is accepted and fails later. In Bolt it stops with `Illegal terrain size`.
- `CopyEntity` of a terrain gives a pivot that draws nothing, not a second terrain.

## See also

- `LoadTerrain`
- `ModifyTerrain`
- `TerrainSize`
- `TerrainHeight`
- `TerrainY`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80

centre = CreatePivot()
PositionEntity centre, 32, 0, 32
cam = CreateCamera()
PositionEntity cam, 32, 30, -20
PointEntity cam, centre
light = CreateLight()
RotateEntity light, 50, 30, 0

; a 64 by 64 terrain with two hills, made of heights between 0 and 1
terrain = CreateTerrain(64)
For x = 0 To 63
	For z = 0 To 63
		h# = Sin(x * 6) * Sin(z * 6) * 0.5 + 0.5
		ModifyTerrain terrain, x, z, h
	Next
Next
ScaleEntity terrain, 1, 10, 1
EntityColor terrain, 90, 170, 90

While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "Terrain of " + TerrainSize(terrain) + " squares.  Esc: quit"
	Flip
Wend
End
```
