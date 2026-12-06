Moves the world on by one step: it plays entity animations, finds collisions and lets physics bodies move.

## Parameters

- `elapsed_time#`: how many steps the world moves on, where 1 is one frame. A program that updates once for each frame can leave it out. A value of 2 plays animations and physics twice as far as 1; collisions are found the same way.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- It does not draw. Call `RenderWorld` afterwards.
- Collisions happen here only. `PositionEntity` and `MoveEntity` set where an entity is at once; the entity is pushed back out of what it hit when `UpdateWorld` runs. Without the call, entities pass through each other. Set them up with `EntityType` and `Collisions`.
- Entities hidden with `HideEntity` take no part in the update.
- `PhysicsRate` decides how long a step of 1 is for physics bodies.

## See also

- `RenderWorld`
- `CaptureWorld`
- `Collisions`
- `EntityType`
- `PhysicsRate`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 2, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

floor = CreateCube()
ScaleEntity floor, 5, 0.5, 3
PositionEntity floor, 0, -2, 0
EntityColor floor, 90, 120, 200
EntityType floor, 2

ball = CreateSphere(16)
PositionEntity ball, 0, 4, 0
EntityColor ball, 240, 120, 60
EntityRadius ball, 1
EntityType ball, 1
Collisions 1, 2, 2, 1

While Not KeyHit(1)
	TranslateEntity ball, 0, -0.05, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Ball height: " + EntityY(ball)
	Text 10, 30, "The floor stops it.  Esc: quit"
	Flip
Wend
End
```
