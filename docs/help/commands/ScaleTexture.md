Sets how large a texture's picture is on the surfaces that show it.

## Parameters

- `texture`: the texture.
- `u_scale#`: the size across. 1 is normal, 2 makes the picture twice as wide, and 0.5 fits it twice across the surface.
- `v_scale#`: the size down, in the same way.

## Things to know

- The call sets the scale; it does not multiply the old one. `ScaleTexture t, 2, 2` twice is the same as once, and `ScaleTexture t, 1, 1` puts it back.
- Unless the texture is clamped (flags 16 and 32 of `CreateTexture`), a picture smaller than the surface repeats to fill it.
- The picture grows from its top left corner, so a larger scale pushes the rest of it out of view to the right and down. Move it with `PositionTexture` and turn it with `RotateTexture`.
- The setting belongs to the texture, not to the handle: every brush and entity that shows it changes. Two `LoadTexture` calls of one file keep their own scales. To scale a texture on one entity only, load it twice.
- `LoadBrush` takes the same two numbers.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `PositionTexture`
- `RotateTexture`
- `LoadBrush`
- `TextureCoords`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

tex = LoadTexture("../media/checker.png")
If tex = 0 Then RuntimeError "checker.png not found"
EntityTexture cube, tex

While Not KeyHit(1)
	s# = 1.5 + Sin(MilliSecs() / 10.0)
	ScaleTexture tex, s, s
	TurnEntity cube, 0.3, 0.5, 0
	RenderWorld
	Text 10, 10, "ScaleTexture " + s + ".  Esc: quit"
	Flip
Wend
End
```
