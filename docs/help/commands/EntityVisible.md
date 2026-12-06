Tells whether one entity can see another: whether no obscuring entity lies on the straight line between their positions.

## Parameters

- `src_entity`: the entity the line starts from.
- `dest_entity`: the entity the line goes to.

## Returns

1 when nothing blocks the line, otherwise 0.

## Things to know

- Only entities with a pick mode above 0 (see `EntityPickMode`) and with the obscurer flag on (the default) block the line. The two entities themselves never do.
- The line runs between the positions of the two entities, not their edges.
- The direction counts. A triangle blocks only from its front, and a blocker that surrounds the starting entity does not block it, so `EntityVisible(a, b)` and `EntityVisible(b, a)` can differ.
- It does not change the `Picked` values.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityPickMode`
- `LinePick`
- `EntityPick`
- `EntityDistance`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 0, -12
light = CreateLight()
RotateEntity light, 40, 30, 0

watcher = CreateSphere(16)
PositionEntity watcher, -4, 0, 0
EntityColor watcher, 80, 130, 200

target = CreateSphere(16)
PositionEntity target, 4, 0, 0
EntityColor target, 230, 80, 60

wall = CreateCube()
ScaleEntity wall, 0.3, 1.5, 1
EntityColor wall, 80, 130, 80
obscures = 1
EntityPickMode wall, 2, obscures

y# = 0
While Not KeyHit(1)
	If KeyDown(200) Then y = y + 0.05
	If KeyDown(208) Then y = y - 0.05
	If KeyHit(57) Then
		obscures = 1 - obscures
		EntityPickMode wall, 2, obscures
	EndIf
	PositionEntity wall, 0, y, 0

	RenderWorld
	If EntityVisible(watcher, target) Then Text 10, 10, "The target can be seen" Else Text 10, 10, "The wall is in the way"
	Text 10, 30, "The wall blocks the view: " + obscures
	Text 10, 50, "Up, down: move the wall.  Space: let it block or not.  Esc: quit"
	Flip
Wend
End
```
