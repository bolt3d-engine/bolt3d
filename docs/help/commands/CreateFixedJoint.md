Welds two bodies together as they stand, so that they keep their places relative to each other.

## Parameters

- `entity1`: the first body.
- `entity2`: the second body, or 0 to weld the first to the world.

## Returns

A joint handle, for `FreeJoint`.

## Things to know

- Both entities need bodies from `EntityBody`, and at least one needs a mass above 0. The world counts as static.
- The bodies are held in the positions and turns they have when the joint is made, so place them before you call it.
- Two joined bodies never collide with each other.
- Freeing an entity or its body removes its joints. `Graphics3D` again forgets every joint handle.
- Errors stop the program with `CreateFixedJoint: this entity has no body; call EntityBody first`, `CreateFixedJoint: an entity cannot be joined to itself` or `CreateFixedJoint: two static bodies (mass 0) cannot be joined; the world (0) counts as static`.

## See also

- `CreateBallJoint`
- `CreateHingeJoint`
- `CreateSpringJoint`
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

ground = CreateCube()
ScaleEntity ground, 10, 0.5, 10
PositionEntity ground, 0, -0.5, 0
EntityBody ground, 0

base = CreateCube()
PositionEntity base, -2, 1, 0
EntityColor base, 220, 150, 50
EntityBody base, 3

top = CreateSphere(16)
PositionEntity top, -2, 3, 0
EntityColor top, 220, 60, 60
EntityBody top, 1

; the ball now rides on the cube
joint = CreateFixedJoint(top, base)

n = 0
While Not KeyHit(1)
	n = n + 1
	If n = 60 Then PushEntity base, 20, 0, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "The ball is welded to the cube.  Esc: quit"
	Flip
Wend
End
```
