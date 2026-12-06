Gives an entity a physics body, so that it falls, collides and is pushed once `UpdateWorld` runs.

## Parameters

- `entity`: the entity that gets the body. The body is sized from the entity itself, after its scale.
- `mass#`: the weight of the body. 0 makes it static: it never moves by itself and other bodies cannot push it. Above 0 it is a moving body. It cannot be negative.
- `shape`: the form of the body, from 0 to 5: 0 chosen for you, 1 sphere, 2 the entity's own triangles, 3 box, 4 capsule standing along the entity's up axis, 5 convex hull of the mesh. Leave it out for 0.

## Things to know

- Nothing falls until you call `WorldGravity`. Bodies move only when `UpdateWorld` runs.
- With shape 0, a `CreateSphere` gets a sphere and a `CreateCube` a box. Any other static mesh uses its own triangles, and any other moving body is a box.
- Shape 2 (triangles) is for static bodies only, so it needs mass 0. Shapes 2 and 5 need an entity with a mesh. A hull uses at most 64 of the mesh's points.
- Calling it again on the same entity replaces the body. The new body keeps the old friction and bounce, and its velocity and spin when both bodies move.
- After `UpdateWorld`, `EntityX`, `EntityPitch` and the rest read where the body is. `PositionEntity` and `RotateEntity` on a moving body teleport it at the next `UpdateWorld`; it keeps its velocity.
- A body can be given to an entity under a parent only when no parent above it has a moving body. Otherwise the program stops with `EntityBody: a parent of this entity already has a body`.
- A negative mass stops the program with `EntityBody: mass must be 0 or more`, and a shape outside 0 to 5 with `EntityBody: shape must be 0 to 5`. An entity with no size stops it with `EntityBody: the entity has no size`.
- `FreeEntity` removes the body too. `CopyEntity` does not copy it.

## See also

- `FreeEntityBody`
- `WorldGravity`
- `EntityFriction`
- `EntityBounce`
- `UpdateWorld`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -12
light = CreateLight()
RotateEntity light, 50, 20, 0
WorldGravity 0, -10, 0

ground = CreateCube()
ScaleEntity ground, 10, 0.5, 10
PositionEntity ground, 0, -0.5, 0
EntityBody ground, 0

crate = CreateCube()
PositionEntity crate, 0, 6, 0
RotateEntity crate, 20, 30, 10
EntityColor crate, 220, 150, 50
EntityBody crate, 5

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Height: " + Int(EntityY(crate) * 10) / 10.0 + "   Esc: quit"
	Flip
Wend
End
```
