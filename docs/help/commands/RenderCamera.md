Draws what a camera sees into a texture, now. Use it for a monitor that shows another room, a mirror, or water.

## Parameters

- `camera`: the camera to draw with. It may be hidden. `HideEntity` keeps a helper camera out of `RenderWorld`.
- `texture`: the texture to draw into.
- `frame`: which frame of the texture. The default is 0.

## Things to know

- The camera's viewport is in pixels of the texture and is clipped to it. A camera whose viewport was never set fills the whole texture.
- In the default compatibility mode `CreateTexture` rounds sizes up to powers of two, so `CreateTexture(800, 600)` is 1024 by 1024. Give the camera `CameraViewport eye, 0, 0, 800, 600`, and show the texture with `ScaleTexture tex, TextureWidth(tex) / 800.0, TextureHeight(tex) / 600.0`. The rest of the texture stays black. `bolt run --no-compat-3d` makes textures their asked size.
- The surfaces that show that frame of the texture are left out of the picture, and so are `CreateMirror` mirrors. The camera's own effects run.
- Pending 2D drawing and drawing into texture buffers reach the textures first, as for `RenderWorld`. Afterwards the texture's buffer reads the picture. Nothing on the display changes.
- Errors: `Entity is not a camera`, `Texture does not exist`, `The scene texture cannot be drawn into`, `Texture is a cube map` (use `RenderCubeMap` for those) and `Texture frame out of range`.

## See also

- `RenderCubeMap`
- `MirrorEntity`
- `CameraClipPlane`
- `SceneTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -9
CameraClsColor cam, 110, 150, 200
light = CreateLight()
RotateEntity light, 50, 30, 0
ball = CreateSphere(16)
EntityColor ball, 60, 180, 80
spy = CreateCamera()
HideEntity spy                    ; RenderWorld leaves it out; RenderCamera does not
CameraViewport spy, 0, 0, 256, 256
PositionEntity spy, 4, 3, -3
screen = CreateTexture(256, 256)
monitor = CreateCube()
ScaleEntity monitor, 2.5, 1.9, 0.05
PositionEntity monitor, -2.5, 2.5, 2
EntityTexture monitor, screen
EntityFX monitor, 1
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	PositionEntity ball, 2 * Sin(t * 180), 0.6 + Abs(Sin(t * 360)), -1
	PointEntity spy, ball
	RenderCamera spy, screen        ; what spy sees, drawn into the texture now
	RenderWorld
	Text 10, 10, "The monitor shows a second camera.  Esc: quit"
	Flip
Wend
End
```
