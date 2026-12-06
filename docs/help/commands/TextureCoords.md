Chooses where the surfaces that show a texture take the texture's coordinates from.

## Parameters

- `texture`: the texture.
- `coords`: 0 the first set of texture coordinates in the vertices, which is where every texture starts. 1 the second set. 2 the screen position: the texture is laid over the whole picture being drawn, its top left at the top left of the window. 3 the world position seen from above: the texture stays fixed in the world, one repeat for each world unit.

## Things to know

- Values 2 and 3 are Bolt's own. Blitz3D has only 0 and 1. Any other number behaves as in Blitz3D: its lowest bit picks the coordinate set.
- With 2, a surface works like a window onto the picture. A texture drawn by `RenderCamera` from a camera with the same view and size lines up with the screen pixel for pixel, which is how to make reflections and glass. A texture with `TextureRole` 3 moves these layers.
- With 3 the texture does not move with the model: a model that slides over it seems to move through it. U is the world x and V is minus the world z, so a picture seen from above, with +z away from the viewer, reads upright. It is made for floors, caustics and cloud shadows.
- `ScaleTexture`, `PositionTexture` and `RotateTexture` work with every source.
- Sphere-mapped and cube-map textures ignore the setting.
- Surfaces with a texture placed by 2 or 3 are lit per pixel.
- The setting belongs to the texture, not to the handle.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `ScaleTexture`
- `PositionTexture`
- `TextureRole`
- `RenderCamera`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 6, 0
RotateEntity cam, 90, 0, 0           ; looks straight down
lamp = CreateLight()

moving = LoadTexture("../media/stones.png")
fixed = LoadTexture("../media/stones.png")
If moving = 0 Or fixed = 0 Then RuntimeError "stones.png not found"
TextureCoords fixed, 3             ; follows the world, not the model

a = CreateCube()
ScaleEntity a, 1.5, 0.1, 1.5
EntityTexture a, moving
b = CreateCube()
ScaleEntity b, 1.5, 0.1, 1.5
EntityTexture b, fixed

While Not KeyHit(1)
	x# = 1.5 * Sin(MilliSecs() / 15.0)
	PositionEntity a, x, 0, 1.8
	PositionEntity b, x, 0, -1.8
	RenderWorld
	Text 10, 10, "Upper slab: the texture moves with it.  Lower slab: it stays in the world.  Esc: quit"
	Flip
Wend
End
```
