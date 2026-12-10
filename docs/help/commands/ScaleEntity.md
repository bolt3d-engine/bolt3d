Sets how large an entity is along each of its axes, as a factor of its natural size.

## Parameters

- `entity`: the entity to scale.
- `x_scale#`: the factor along the entity's X axis. 1 is the natural size, 2 is twice as wide, 0.5 is half as wide.
- `y_scale#`: the factor along the Y axis.
- `z_scale#`: the factor along the Z axis.
- `global`: 0 sets the scale relative to the entity's parent (or the world when it has none). Any other value sets the size the entity has in the world, so a scaled parent is allowed for. Leave it out for 0.

## Things to know

- The factors are the new scale, not an amount to multiply by. Running `ScaleEntity cube, 2, 2, 2` twice leaves the cube at twice its size.
- A child is scaled by its parent as well: a child of scale 1 under a parent of scale 2 is drawn twice its natural size, and so are the distances in its position.
- `CreateCube` makes a cube 2 units wide, so its scale of 1 means 2 units, and `CreateSphere` makes a ball 2 units across.
- A scale of 0 on an axis flattens the entity to nothing along that axis. Values that depend on it can come out as NaN (not a number), and in debug mode a warning says so once.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `PositionEntity`
- `RotateEntity`
- `GetMatElement`
- `FitMesh`
- `ScaleMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -10
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
EntityColor box, 220, 120, 40
pivot = CreatePivot()
PositionEntity pivot, 4, 0, 0
ball = CreateSphere(12, pivot)
EntityColor ball, 60, 160, 230

angle = 0
While Not KeyHit(1)
	angle = (angle + 3) Mod 360
	s# = 1.2 + 0.8 * Sin(angle)
	ScaleEntity box, s, 2.4 - s, 1
	ScaleEntity pivot, s, s, s
	RenderWorld
	Text 10, 10, "Left box: stretched in X and squeezed in Y"
	Text 10, 30, "Right ball: scaled through its pivot"
	Flip
Wend
End
```
