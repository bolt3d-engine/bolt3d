Chooses which of a cube map's six faces its texture buffer draws into.

## Parameters

- `texture`: a cube map, made with `CreateTexture` or `LoadTexture` and flag 128.
- `face`: 0 left, 1 forward, 2 right, 3 backward, 4 up, 5 down.

## Things to know

- From now on `TextureBuffer(texture)` addresses that face of frame 0. The buffer handle stays the same, and its origin and viewport stay as they were, so a handle you already hold draws into the new face.
- The usual way to fill a cube map is to render the scene from the model six times, once for each direction, and copy each picture into its face with `CopyRect`.
- Frames above 0 of an animated cube map always address the forward face (1), and `SetCubeFace` acts on frame 0 only.
- A texture that is not a cube map stops the program with `Texture is not a cube map`. A face outside 0 to 5 stops it with `Illegal cube face`.
- The texture from `SceneTexture()` cannot be drawn into: the program stops with `The scene texture cannot be drawn into`.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `SetCubeMode`
- `TextureBuffer`
- `CreateTexture`
- `CopyRect`
- `RenderCubeMap`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
CameraClsColor cam, 20, 20, 30
ball = CreateSphere(24)
EntityFX ball, 1

env = CreateTexture(64, 64, 1 + 128)   ; a cube map
For face = 0 To 5
	SetCubeFace env, face
	SetBuffer TextureBuffer(env)
	Select face
		Case 0 : ClsColor 220, 40, 40      ; left
		Case 1 : ClsColor 40, 200, 40      ; forward
		Case 2 : ClsColor 40, 40, 220      ; right
		Case 3 : ClsColor 220, 220, 40     ; backward
		Case 4 : ClsColor 240, 240, 240    ; up
		Case 5 : ClsColor 90, 90, 90       ; down
	End Select
	Cls
Next
SetBuffer BackBuffer()
EntityTexture ball, env

While Not KeyHit(1)
	TurnEntity ball, 0.3, 0.5, 0
	RenderWorld
	Text 10, 10, "A sphere reflecting a cube map with six coloured faces.  Esc: quit"
	Flip
Wend
End
```
