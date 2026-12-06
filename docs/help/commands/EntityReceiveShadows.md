Says whether an entity is darkened by the shadows of the lights that cast them (see `LightShadows`).

## Parameters

- `entity`: the entity.
- `on`: 0 switches receiving off. Any other value switches it on. It is on by default.

## Things to know

- Meshes, models, terrain and planes receive.
- Sprites and full-bright surfaces (`EntityFX 1`) never receive.
- The setting belongs to the entity alone. Children keep their own. `CopyEntity` copies the setting to an independent entity, but instances made with `CopyEntityInstance` share it with their original and with each other.
- A surface that receives shadows is lit per pixel while a shadow-casting light reaches it, whatever `LightingMode` says.
- On a camera, light, pivot, mirror, listener or sprite it has no effect. Nothing changes, and in debug mode one warning says so, such as `EntityReceiveShadows has no effect on a sprite`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityCastShadows`
- `LightShadows`
- `CopyEntityInstance`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 60, 60, 70
cam = CreateCamera()
CameraClsColor cam, 110, 150, 200
PositionEntity cam, 0, 6, -9
RotateEntity cam, 30, 0, 0
sun = CreateLight()
RotateEntity sun, 50, -30, 0
LightShadows sun, 1
ground = CreatePlane()
EntityColor ground, 150, 170, 140
slab = CreateCube()
ScaleEntity slab, 1.2, 0.05, 1.2
PositionEntity slab, -3, 0.05, 2.5   ; in the tower's shadow
EntityColor slab, 240, 230, 180
tower = CreateCylinder(16)
ScaleEntity tower, 0.5, 2, 0.5
PositionEntity tower, -2, 2, 1
EntityColor tower, 220, 60, 50
receive = 1
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) Then receive = 1 - receive : EntityReceiveShadows slab, receive
	RenderWorld
	Text 10, 10, "Space: the slab takes shadows or not (now " + receive + ").  Esc: quit"
	Flip
Wend
End
```
