Draws the world around an entity into the six faces of a cube-map texture, once, now. Use the cube map afterwards for reflections.

## Parameters

- `entity`: the entity to look out from. Each face is a 90-degree view from the entity's world position.
- `texture`: a cube-map texture, made with `CreateTexture` and the flag 128. Frame 0 is drawn.

## Things to know

- The entity and its children are left out of their own map, hidden or not. So is whatever shows the cube, and so are mirrors.
- If the entity is a camera, its range, fog, clear colour and clear mode are used. Any other entity sees from 1 to 1000 without fog, cleared to black.
- Camera effects do not run.
- Nothing on the display changes. Pending 2D drawing and drawing into texture buffers reach the textures first, as for `RenderWorld`.
- Drawing into a cube map every frame is costly. The island draws its pool and brook once, while it is built.
- A bad handle stops the program with `Entity does not exist` or `Texture does not exist`. A texture that is not a cube map stops it with `Texture is not a cube map`.

## See also

- `RenderCamera`
- `MirrorEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -5
RotateEntity cam, 20, 0, 0
CameraClsColor cam, 120, 160, 220
light = CreateLight()
RotateEntity light, 45, 30, 0
ground = CreatePlane()
floorTex = LoadTexture("../media/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex
box = CreateCube()
PositionEntity box, -2.5, 1, 1
EntityColor box, 220, 40, 40
chrome = CreateSphere(32)
PositionEntity chrome, 0, 1.2, 1
EntityFX chrome, 1
cube = CreateTexture(128, 128, 1 + 128)   ; 128 makes it a cube map
EntityTexture chrome, cube
helper = CreateCamera(chrome)             ; a hidden camera at the ball's centre gives the map its sky colour
HideEntity helper
CameraClsColor helper, 120, 160, 220
RenderCubeMap helper, cube                ; once; the helper and the ball are left out of the map
While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "The ball shows the room around it.  Esc: quit"
	Flip
Wend
End
```
