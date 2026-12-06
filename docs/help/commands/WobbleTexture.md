Gives a wobble effect a picture of your own to say how each part of the screen shifts, in place of its own waves.

## Parameters

- `wobble`: a wobble effect made by `CreateWobble`.
- `texture`: a texture whose red and green say how far each pixel looks across and down. 128 means no shift, 255 means the whole strength to the right or down, and 0 means to the left or up. Use 0 to go back to the wobble's own waves.

## Things to know

- The texture is stretched once over the camera's viewport, and it drifts with time.
- If you free the texture, the wobble goes back to its own waves.
- A bad texture handle stops the program with `Texture does not exist`. A cube map stops it with `Texture is a cube map`. `SceneTexture` stops it with `The scene texture cannot be used here`.
- An effect of another kind stops the program with `Camera effect is not a wobble`.

## See also

- `CreateWobble`
- `WobbleStrength`
- `WobbleSpeed`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1.5, -6
CameraClsColor cam, 20,25,50
ground = CreatePlane()
EntityColor ground, 90, 120, 90
For i = 0 To 9
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 255,220,140
	EntityFX lamp, 1
Next
wobble = CreateWobble()
pattern = CreateTexture(64, 64)   ; red and green say how far each pixel looks across and down
SetBuffer TextureBuffer(pattern)
Color 128, 128, 128 : Rect 0, 0, 64, 64
Color 255, 128, 128 : Rect 0, 20, 64, 8   ; a band that pushes the picture to the right
SetBuffer BackBuffer()
WobbleTexture wobble, pattern
AddCameraEffect cam, wobble
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	RenderWorld
	Text 10, 10, "A wobble that follows a picture of our own.  Esc: quit"
	Flip
Wend
End
```
