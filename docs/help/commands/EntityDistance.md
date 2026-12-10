Returns the distance between two entities, in world units.

## Parameters

- `source_entity`: the first entity.
- `destination_entity`: the second entity.

## Returns

The straight-line distance between the two entities' positions in the world, never below 0. The order of the two does not matter.

## Things to know

- It measures between the entities' origins, as `EntityX`, `EntityY` and `EntityZ` give them with `global` set. The size of a model does not count, so two touching spheres of radius 1 are 2 units apart, not 0.
- Parents are taken into account: the world position of a child is where its parent carries it.
- Hidden entities have positions too, so hiding does not change the result.
- A bad handle stops the program with `Entity does not exist`.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `EntityDistance produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `DeltaYaw`
- `EntityX`
- `PointEntity`
- `EntityInView`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
sun = CreateLight()

core = CreateSphere(16)
ScaleEntity core, 0.7, 0.7, 0.7
EntityColor core, 80, 200, 120
probe = CreateSphere(12)
ScaleEntity probe, 0.4, 0.4, 0.4

While Not KeyHit(1)
	a# = MilliSecs() * 0.05
	PositionEntity probe, Cos(a) * 4, Sin(a * 1.3) * 3, 0
	If EntityDistance(core, probe) < 3 Then
		EntityColor probe, 240, 70, 60
	Else
		EntityColor probe, 240, 240, 240
	EndIf
	RenderWorld
	Text 10, 10, "Distance: " + EntityDistance(core, probe)
	Text 10, 30, "The probe turns red inside 3 units.  Esc: quit"
	Flip
Wend
End
```
