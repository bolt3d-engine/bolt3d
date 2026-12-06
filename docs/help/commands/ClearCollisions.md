Removes every collision rule that `Collisions` has set, so that no entity collides with anything until new rules are set.

## Things to know

- Only the rules go. Entity types, radii and boxes stay, and so do the collision records an entity already holds until its next turn in `UpdateWorld`.
- An entity that was blocked falls through or passes what it hit before from the next `UpdateWorld` on.
- Call `Collisions` again to set rules.

## See also

- `Collisions`
- `EntityType`
- `UpdateWorld`
- `ResetEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 5, -10
RotateEntity cam, 25, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

floor = CreateCube()
ScaleEntity floor, 6, 0.5, 6
PositionEntity floor, 0, -0.5, 0
EntityColor floor, 80, 130, 80
EntityType floor, 2

ball = CreateSphere(16)
EntityColor ball, 230, 80, 60
PositionEntity ball, 0, 4, 0
EntityType ball, 1

Collisions 1, 2, 2, 2

While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	If KeyHit(46) Then ClearCollisions
	If KeyHit(19) Then
		Collisions 1, 2, 2, 2
		PositionEntity ball, 0, 4, 0
		ResetEntity ball
	EndIf
	UpdateWorld
	RenderWorld
	Text 10, 10, "Height of the ball: " + EntityY(ball)
	Text 10, 30, "C: clear the rules.  R: set them again and drop the ball."
	Text 10, 50, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
