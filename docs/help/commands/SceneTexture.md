Gives you a texture that always shows the picture behind the surface being drawn. Use it for the refraction under water or behind glass.

## Returns

The handle of the texture. It is the same handle every time, until the 3D mode closes.

## Things to know

- Put it on an entity or a brush like any texture, usually with `TextureCoords tex, 2` so that it lines up with the screen.
- Surfaces that show it are drawn after the rest of their camera's picture, from far to near, from one copy of the picture taken at that point. Two of them do not see each other.
- A transparent entity behind such a surface (the line from the camera to the entity's position passes through the surface's box) is in the copy and seen through it. A transparent entity in front of it, and an entity with an `EntityOrder` below 0, is drawn over it.
- The program does not own it: `FreeTexture` and `ClearWorld` leave it alone.
- `TextureWidth` and `TextureHeight` give the display's size.
- `TextureBuffer`, `RenderCamera` and `SetCubeFace` on it stop the program with `The scene texture cannot be drawn into`.
- A lit surface that shows it darkens the picture again, because the picture behind is already lit. Draw such a surface full bright (`EntityFX 1`), and add highlights with a second, additive copy of the mesh.

## See also

- `RenderCamera`
- `TextureRole`
- `TextureDistortion`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -5
CameraClsColor cam, 110, 150, 200
light = CreateLight()
RotateEntity light, 45, 30, 0
ground = CreatePlane()
floorTex = LoadTexture("../media/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex
ball = CreateSphere(16)
PositionEntity ball, 0, 1, 3
EntityColor ball, 230, 200, 40
glass = CreateCube()
ScaleEntity glass, 1.5, 1.2, 0.05
behind = SceneTexture()
TextureCoords behind, 2         ; placed by screen position
EntityTexture glass, behind
EntityFX glass, 1               ; the picture behind is lit already
EntityColor glass, 150, 200, 255
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	PositionEntity glass, 2 * Sin(t * 60), 1.5, 0
	RenderWorld
	Text 10, 10, "A pane of blue glass shows what is behind it.  Esc: quit"
	Flip
Wend
End
```
