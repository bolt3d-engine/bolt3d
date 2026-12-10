Creates a terrain from an image, using the brightness of each pixel as the height, and returns its handle.

## Parameters

- `heightmap_file$`: the name of the image. It must be square, with a side that is a power of two from 1 to 16384 pixels.
- `parent`: an entity to attach the terrain to, or 0 for none. Leave it out for none.

## Returns

The handle of the new terrain. The terrain has as many squares along each side as the image has pixels.

## Things to know

- The height of a point is the largest of the pixel's red, green and blue values divided by 255, so white is 1 and black is 0. A grey picture gives smooth ground.
- The image's bottom row becomes the row of points at z = 0, and its top row the one at the highest z.
- A file that is missing or cannot be read stops the program with `Unable to load heightmap image`; it does not return 0. An image that is not square stops it with `Terrain must be square`, and a side that is not a power of two with `Illegal terrain size`.
- After loading, `ScaleEntity` sets the size and the height scale, as for `CreateTerrain`.
- In Blitz3D a size above 16384 is accepted and fails later. In Bolt it stops with `Illegal terrain size`.
- Run-length compressed BMP files are not read. Save them uncompressed.

## See also

- `CreateTerrain`
- `TerrainSize`
- `ModifyTerrain`
- `TerrainHeight`
- `EntityTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80

centre = CreatePivot()
PositionEntity centre, 32, 0, 32
cam = CreateCamera()
PositionEntity cam, 32, 40, -25
PointEntity cam, centre
light = CreateLight()
RotateEntity light, 50, 30, 0

; sand.png is an ordinary picture, used here as a rough height map
terrain = LoadTerrain("../media/sand.png")
ScaleEntity terrain, 1, 15, 1
EntityColor terrain, 220, 190, 120

While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "Terrain of " + TerrainSize(terrain) + " squares.  Esc: quit"
	Flip
Wend
End
```
