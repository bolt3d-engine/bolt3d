Joins two bodies at a point in the world so that they can only turn about one axis, like a door on its hinge.

## Parameters

- `entity1`: the first body.
- `entity2`: the second body, or 0 to join the first to the world.
- `x#`: the x of the hinge point, in world coordinates.
- `y#`: the y of the hinge point.
- `z#`: the z of the hinge point.
- `ax#`: the x of the hinge axis, a direction in the world.
- `ay#`: the y of the hinge axis.
- `az#`: the z of the hinge axis. The axis cannot be 0,0,0.

## Returns

A joint handle, for `JointLimits` and `FreeJoint`.

## Things to know

- Both entities need bodies from `EntityBody`, and at least one needs a mass above 0. The world counts as static.
- The angle of the hinge is right-handed about the axis as given. About 0,1,0 it is a negative yaw, so to open a door the way `TurnEntity` turns it with a positive yaw, give the axis 0,-1,0.
- `JointLimits` limits how far it turns. Without it the hinge turns all the way round.
- Two joined bodies never collide with each other.
- Freeing an entity or its body removes its joints. `Graphics3D` again forgets every joint handle.
- A zero axis stops the program with `CreateHingeJoint: the axis must not be 0,0,0`. The other errors are those of `CreateBallJoint`, with this command's name: no body, joined to itself, two static bodies, a point too far from the entity.

## See also

- `JointLimits`
- `CreateBallJoint`
- `CreateFixedJoint`
- `FreeJoint`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -14
light = CreateLight()
RotateEntity light, 50, 20, 0
WorldGravity 0, -10, 0

post = CreateCube()
ScaleEntity post, 0.2, 2, 0.2
PositionEntity post, -1.5, 2, 0
EntityBody post, 0

door = CreateCube()
ScaleEntity door, 1.5, 1.8, 0.1
PositionEntity door, 0, 2, 0
EntityColor door, 160, 100, 50
EntityBody door, 3

; the hinge is at the post, turning about the vertical axis
hinge = CreateHingeJoint(door, post, -1.5, 2, 0, 0, -1, 0)
JointLimits hinge, 0, 100

While Not KeyHit(1)
	If KeyHit(57) Then PushEntity door, 0, 0, 12, 1.4, 2, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: knock the door.  Esc: quit"
	Flip
Wend
End
```
