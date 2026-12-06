Joins two bodies at a point in the world, so that they can turn freely about that point but cannot move apart.

## Parameters

- `entity1`: the first body.
- `entity2`: the second body, or 0 to join the first to the world.
- `x#`: the x of the joint point, in world coordinates.
- `y#`: the y of the joint point.
- `z#`: the z of the joint point.

## Returns

A joint handle, for `FreeJoint`.

## Things to know

- `entity1` and `entity2` need bodies from `EntityBody`. At least one of them must have a mass above 0; the world counts as static. A body joined to a static body or the world cannot be given mass 0 until the joint is freed.
- The point is a point in the world, not in an entity. It may be at most 100000 units from the centre of each body.
- Two joined bodies never collide with each other.
- While any joint exists, the whole world is solved in more substeps, which makes each step cost about twice as much.
- Freeing an entity or its body removes its joints. `Graphics3D` again forgets every joint handle.
- Errors stop the program with these messages: `CreateBallJoint: this entity has no body; call EntityBody first`, `CreateBallJoint: an entity cannot be joined to itself`, `CreateBallJoint: two static bodies (mass 0) cannot be joined; the world (0) counts as static` and `CreateBallJoint: the point is too far from the entity`.

## See also

- `CreateHingeJoint`
- `CreateFixedJoint`
- `CreateSpringJoint`
- `FreeJoint`
- `EntityBody`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -14
light = CreateLight()
RotateEntity light, 50, 20, 0
WorldGravity 0, -10, 0

weight = CreateSphere(16)
PositionEntity weight, -4, 4, 0
EntityColor weight, 220, 60, 60
EntityBody weight, 2

; the pendulum hangs from the world point 0,4,0
joint = CreateBallJoint(weight, 0, 0, 4, 0)

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "A ball swings from a point.  Esc: quit"
	Flip
Wend
End
```
