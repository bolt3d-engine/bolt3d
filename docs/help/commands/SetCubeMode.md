Chooses how a cube map is looked up on the surfaces that show it.

## Parameters

- `texture`: a cube map, made with flag 128.
- `mode`: 1 reflection, the default: each pixel shows what the surface would mirror. 2 normal: each pixel shows the cube in the direction the surface faces. 3 the direction from the camera through the point (Blitz3D calls it refraction, but the direction is not bent).

## Things to know

- With 1 each pixel shows the part of the cube that the surface would mirror, so the cube map looks like the room around the model. With 3 a sphere seen from the front shows one face over most of its area.
- Drawing uses `mode And 3`, so 0 draws as reflection, and 4 to 7 draw as 0 to 3.
- The mode is kept as given, on any texture.
- The setting belongs to the texture, not to the handle.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `SetCubeFace`
- `CreateTexture`
- `EntityTexture`
- `TextureCoords`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
CameraClsColor cam, 20, 20, 30
ball = CreateSphere(24)
EntityFX ball, 1

env = CreateTexture(64, 64, 1 + 128)
For face = 0 To 5
	SetCubeFace env, face
	SetBuffer TextureBuffer(env)
	ClsColor 40 + face * 40, 255 - face * 40, 128 + (face Mod 2) * 100
	Cls
Next
SetBuffer BackBuffer()
EntityTexture ball, env

n = 0
While Not KeyHit(1)
	mode = 1 + (n / 120) Mod 3
	SetCubeMode env, mode
	TurnEntity ball, 0.3, 0.5, 0
	RenderWorld
	Text 10, 10, "SetCubeMode " + mode + ".  Esc: quit"
	Flip
	n = n + 1
Wend
End
```
