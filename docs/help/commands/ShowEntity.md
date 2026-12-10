Makes a hidden entity visible again, together with its children.

## Parameters

- `entity`: the entity to show.

## Things to know

- Every entity is shown when it is made. `ShowEntity` is only needed after `HideEntity`.
- Showing an entity that is already shown changes nothing you can see.
- The entity comes back where it was, with the same colour and children. It is drawn, can be picked and takes part in collisions again.
- An entity stays out of sight while any of its parents is hidden. `ShowEntity` on a child does not show it inside a hidden parent; show the parent as well.
- Showing an entity restarts how its movement is measured, so it does not count the move it made while it was hidden as its speed.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `HideEntity`
- `FreeEntity`
- `EntityAlpha`
- `CopyEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -9
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

lamp = CreateSphere(12)
PositionEntity lamp, -3, 0, 0
EntityColor lamp, 250, 200, 40
box = CreateCube()
PositionEntity box, 3, 0, 0
EntityColor box, 70, 120, 230

frame = 0
While Not KeyHit(1)
	frame = frame + 1
	TurnEntity box, 1, 2, 0
	If frame Mod 90 = 0 Then HideEntity lamp
	If frame Mod 90 = 45 Then ShowEntity lamp
	RenderWorld
	Text 10, 10, "The lamp is hidden for 45 frames, then shown again"
	Flip
Wend
End
```
