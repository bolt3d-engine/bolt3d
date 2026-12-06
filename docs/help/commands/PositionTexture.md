Slides a texture's picture across the surfaces that show it.

## Parameters

- `texture`: the texture.
- `u_offset#`: how far to slide the picture sideways, as part of its width. 0.25 moves it a quarter of the way to the right.
- `v_offset#`: how far to slide it vertically, as part of its height. 0.25 moves it a quarter of the way down.

## Things to know

- The call sets the position; it does not add to the old one. To animate, change the offset each frame.
- Unless the texture is clamped, the picture repeats, so an offset of 1 looks the same as 0.
- The direction is the one seen on a cube's front face, with the texture's top at the top.
- The setting belongs to the texture, not to the handle: every brush and entity that shows it moves. Two `LoadTexture` calls of one file keep their own positions.
- `ScaleTexture` and `RotateTexture` apply as well.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `ScaleTexture`
- `RotateTexture`
- `TextureCoords`
- `TextureBlend`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

tex = LoadTexture("../media/sand.png")
If tex = 0 Then RuntimeError "sand.png not found"
EntityTexture cube, tex

While Not KeyHit(1)
	t# = MilliSecs() / 3000.0
	PositionTexture tex, t, 0
	TurnEntity cube, 0, 0.3, 0
	RenderWorld
	Text 10, 10, "The sand slides across the cube.  Esc: quit"
	Flip
Wend
End
```
