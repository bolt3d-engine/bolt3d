Turns a texture's picture on the surfaces that show it.

## Parameters

- `texture`: the texture.
- `angle#`: the turn in degrees. A positive angle turns the picture anticlockwise as you see it on the surface.

## Things to know

- The call sets the angle; it does not add to the old one. `RotateTexture t, 0` puts it back, and 360 looks the same as 0. To spin the picture, give a larger angle each frame.
- The picture turns about its centre.
- The setting belongs to the texture, not to the handle: every brush and entity that shows it turns. Two `LoadTexture` calls of one file keep their own angles.
- `ScaleTexture` and `PositionTexture` apply as well.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `ScaleTexture`
- `PositionTexture`
- `TextureCoords`
- `TurnEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

tex = CreateTexture(64, 64)
SetBuffer TextureBuffer(tex)
Color 240, 240, 240 : Rect 0, 0, 64, 64
Color 220, 40, 40 : Rect 0, 0, 32, 32
Color 40, 160, 40 : Rect 32, 0, 32, 32
Color 40, 40, 220 : Rect 0, 32, 32, 32
SetBuffer BackBuffer()
Color 255, 255, 255
EntityTexture cube, tex

angle# = 0
While Not KeyHit(1)
	angle = angle + 0.5
	RotateTexture tex, angle
	RenderWorld
	Text 10, 10, "RotateTexture " + (Int(angle) Mod 360) + ".  Esc: quit"
	Flip
Wend
End
```
