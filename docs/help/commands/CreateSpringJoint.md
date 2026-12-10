Joins the centres of two bodies with a spring that pulls them towards a set distance apart.

## Parameters

- `entity1`: the first body.
- `entity2`: the second body, or 0 to hang the first from the world point 0,0,0.
- `length#`: the distance the spring tries to keep between the two centres. 0 up to 100000.
- `frequency#`: how many swings a second the spring makes. It must be more than 0. A value below 0.001 is treated as 0.001 and one above 120 as 120.
- `damping#`: how quickly the swinging dies away. 0 or more. 1 gives no overshoot; smaller values bob for longer.

## Returns

A joint handle, for `FreeJoint`.

## Things to know

- Both entities need bodies from `EntityBody`, and at least one needs a mass above 0. The world counts as static.
- Two joined bodies never collide with each other.
- Freeing an entity or its body removes its joints. `Graphics3D` again forgets every joint handle.
- Errors stop the program with `CreateSpringJoint: length must be 0 or more`, `CreateSpringJoint: length must be 100000 or less`, `CreateSpringJoint: frequency must be more than 0` and `CreateSpringJoint: damping must be 0 or more`. The body and static-body errors are those of `CreateBallJoint`, with this command's name.

## See also

- `CreateBallJoint`
- `CreateHingeJoint`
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

beam = CreateCube()
ScaleEntity beam, 2, 0.3, 0.5
PositionEntity beam, 0, 7, 0
EntityBody beam, 0

weight = CreateCube()
ScaleEntity weight, 0.7, 0.7, 0.7
PositionEntity weight, 0, 2, 0
EntityColor weight, 220, 150, 50
EntityBody weight, 2

; 3 units long, 1.5 swings a second, bobs for a while
spring = CreateSpringJoint(weight, beam, 3, 1.5, 0.2)

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "A weight bobs on a spring.  Esc: quit"
	Flip
Wend
End
```
