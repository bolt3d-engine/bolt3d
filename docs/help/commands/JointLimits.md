Limits how far a hinge joint may turn.

## Parameters

- `joint`: a handle from `CreateHingeJoint`.
- `min#`: the smallest angle, in degrees from -180 to 180.
- `max#`: the largest angle, in degrees from -180 to 180. It must not be below `min#`.

## Things to know

- Angles are counted from where the hinge was when it was made, and right-handed about the axis given to `CreateHingeJoint`.
- Calling it again replaces the limits.
- A door struck once bounces off its limit and swings back, unless something slows it or keeps pushing it.
- Only a hinge has limits. Other joints stop the program with `JointLimits: only a hinge joint has limits`.
- A joint removed with one of its bodies stops it with `JointLimits: the joint was removed with one of its bodies`. A value outside -180 to 180 stops it with `JointLimits: min and max must be between -180 and 180`, and a `min#` above `max#` with `JointLimits: min must not be above max`.
- A bad or freed handle stops the program with `Joint does not exist`.

## See also

- `CreateHingeJoint`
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

hinge = CreateHingeJoint(door, post, -1.5, 2, 0, 0, -1, 0)
JointLimits hinge, 0, 60

n = 0
While Not KeyHit(1)
	n = n + 1
	If n Mod 180 = 1 Then PushEntity door, 0, 0, 12, 1.4, 2, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "The door opens at most 60 degrees.  Esc: quit"
	Flip
Wend
End
```
