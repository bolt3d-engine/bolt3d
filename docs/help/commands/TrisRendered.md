Gives the number of triangles that the last `RenderWorld` drew.

## Returns

The count of triangles drawn by the last `RenderWorld`, as a whole number. It is 0 before the first `RenderWorld`.

## Things to know

- Only what a camera sees counts: an entity behind the camera or far to its side adds nothing. Two cameras that see the same entity count its triangles twice.
- A cube has 12 triangles, so a world with one cube and one camera gives 12.
- A hidden entity adds nothing.
- The number stays the same until the next `RenderWorld`. Calling `Graphics3D` again does not reset it.
- The command works before `Graphics3D` too, and gives 0 there.
- Use it to see what a scene costs: fewer triangles draw faster.

## See also

- `RenderWorld`
- `CreateCube`
- `CreateSphere`
- `ActiveTextures`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -12
light = CreateLight()

segments = 4
ball = CreateSphere(segments)
EntityColor ball, 230, 150, 70
EntityFX ball, 4

While Not KeyHit(1)
	If KeyHit(200) And segments < 40 Then
		segments = segments + 2
		FreeEntity ball
		ball = CreateSphere(segments)
		EntityColor ball, 230, 150, 70
		EntityFX ball, 4
	EndIf
	TurnEntity ball, 0, 1, 0
	RenderWorld
	Text 10, 10, "Sphere with " + segments + " segments: " + TrisRendered() + " triangles"
	Text 10, 30, "Up: more segments.  Esc: quit"
	Flip
Wend
End
```
