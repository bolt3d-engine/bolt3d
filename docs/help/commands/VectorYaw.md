Gives the yaw in degrees that points an entity along a direction, from the numbers of the direction alone.

## Parameters

- `x#`: the X part of the direction.
- `y#`: the Y part of the direction. It does not change the yaw.
- `z#`: the Z part of the direction.

## Returns

The yaw in degrees, from -180 to 180. A direction along positive Z gives 0, along negative X gives 90, along positive X gives -90, and along negative Z gives -180. Close to negative Z the answer jumps between -180 and 180. A direction of (0, 0, 0) gives 0.

## Things to know

- It uses no entity, and works without a `Graphics3D` window. Only the direction counts, not its length.
- A direction that points straight up or down has no left or right: the yaw is not meaningful then.
- Pass the result to `RotateEntity` with `VectorPitch` to point an entity along any direction, as the example does. `PointEntity` does the same towards another entity.

## See also

- `VectorPitch`
- `RotateEntity`
- `PointEntity`
- `EntityYaw`
- `DeltaYaw`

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

