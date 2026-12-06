Turns an entity so that its front, the Z axis, faces another entity.

## Parameters

- `entity`: the entity to turn. Only its turn changes, not its position.
- `target`: the entity to face. Its position in the world is used.
- `roll#`: a roll about the new facing direction, in degrees. Leave it out for 0.

## Things to know

- The turn is made once, when the command runs. To keep facing something that moves, call `PointEntity` every frame.
- The result replaces the entity's earlier turn, including its roll. The old roll is not kept.
- If the entity and the target are at the same place, the entity faces along positive Z.
- Under a turned parent, the entity still ends up facing the target in the world: the command works out the entity's own turn so that it cancels the parent's.
- `DeltaYaw` and `DeltaPitch` give the angles to the target without turning.
- A bad handle, or one that was freed, in either argument stops the program with `Entity does not exist`.

## See also

- `AlignToVector`
- `DeltaYaw`
- `DeltaPitch`
- `RotateEntity`
- `EntityDistance`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 8, -10
RotateEntity cam, 40, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

arrow = CreateCube()
ScaleEntity arrow, 0.3, 0.3, 1.5
EntityColor arrow, 220, 120, 40
ball = CreateSphere(12)
ScaleEntity ball, 0.5, 0.5, 0.5
EntityColor ball, 60, 160, 230

a# = 0
While Not KeyHit(1)
	a = a + 2
	PositionEntity ball, Cos(a) * 5, 0, Sin(a) * 5
	PointEntity arrow, ball
	RenderWorld
	Text 10, 10, "The arrow follows the ball with PointEntity"
	Flip
Wend
End
```
