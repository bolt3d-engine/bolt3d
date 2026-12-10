Says whether an entity casts shadows from the lights that cast them (see `LightShadows`).

## Parameters

- `entity`: the entity.
- `on`: 0 switches casting off. Any other value switches it on.

## Things to know

- Meshes, skinned and MD2 models in their current pose, and terrain cast by default. A masked texture casts with its holes.
- Switching it on also makes a sprite cast, and the entity's blended surfaces (alpha, `EntityBlend`).
- Planes, mirrors and entities with an `EntityOrder` other than 0 (a sky, say) never cast.
- The setting belongs to the entity alone. Children keep their own, as with `EntityFX`. `CopyEntity` copies the setting to an independent entity, but instances made with `CopyEntityInstance` share it with their original and with each other.
- On a camera, light, pivot, mirror, listener or plane it has no effect. Nothing changes, and in debug mode one warning says so, such as `EntityCastShadows has no effect on a camera`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityReceiveShadows`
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
tower = CreateCylinder(16)
ScaleEntity tower, 0.5, 2, 0.5
PositionEntity tower, -2, 2, 1
EntityColor tower, 220, 60, 50
ball = CreateSphere(16)
PositionEntity ball, 2, 1, 1
EntityColor ball, 230, 200, 40
cast = 1
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) Then cast = 1 - cast : EntityCastShadows ball, cast
	RenderWorld
	Text 10, 10, "Space: the ball casts a shadow or not (now " + cast + ").  Esc: quit"
	Flip
Wend
End
```
