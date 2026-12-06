Gives the pitch in degrees that points an entity along a direction, from the numbers of the direction alone.

## Parameters

- `x#`: the X part of the direction.
- `y#`: the Y part of the direction.
- `z#`: the Z part of the direction.

## Returns

The pitch in degrees, from -90 to 90. A direction that runs level gives 0, straight down gives 90 and straight up gives -90, so a positive pitch tips the front of an entity down. A direction of (0, 0, 0) gives 0.

## Things to know

- It uses no entity, and works without a `Graphics3D` window. Only the direction counts, not its length.
- Pitch is measured from the level plane, however the direction turns round: `VectorPitch(3, -3, 0)` and `VectorPitch(0, -3, 3)` are both 45.
- Pass the result to `RotateEntity` with `VectorYaw` to point an entity along any direction, as the example does. `PointEntity` does the same towards another entity.

## See also

- `VectorYaw`
- `RotateEntity`
- `PointEntity`
- `EntityPitch`
- `DeltaPitch`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 4, -14
RotateEntity cam, 15, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

arrow = CreateCube()
ScaleEntity arrow, 0.3, 0.3, 1.5
EntityColor arrow, 220, 120, 40
PositionEntity arrow, 0, -2, 0
ball = CreateSphere(12)
ScaleEntity ball, 0.5, 0.5, 0.5
EntityColor ball, 60, 160, 230

angle = 0
While Not KeyHit(1)
	angle = (angle + 2) Mod 360
	PositionEntity ball, Cos(angle) * 6, 2 + Sin(angle * 2) * 2, Sin(angle) * 6
	dx# = EntityX(ball) - EntityX(arrow)
	dy# = EntityY(ball) - EntityY(arrow)
	dz# = EntityZ(ball) - EntityZ(arrow)
	RotateEntity arrow, VectorPitch(dx, dy, dz), VectorYaw(dx, dy, dz), 0
	RenderWorld
	Text 10, 10, "Pitch " + VectorPitch(dx, dy, dz) + "  Yaw " + VectorYaw(dx, dy, dz)
	Flip
Wend
End
```

