Creates a mirror in a horizontal plane, in which every camera sees the scene reflected, and returns its handle.

## Parameters

- `parent`: an entity to attach the mirror to, or 0 for none. Leave it out for none.

## Returns

The handle of the new mirror.

## Things to know

- The mirror is the XZ plane through its position, at height 0 at first. Move it with `PositionEntity` and turn it with `RotateEntity`.
- The mirror itself is not drawn: the reflection appears where nothing else covers it. Put a floor, such as a `CreatePlane` with `EntityAlpha` below 1, at the same height, so the reflection shows through it.
- Nothing is cut away at the mirror: whatever is below it appears in the reflection, so build the scene above the mirror.
- In Blitz3D the reflection is drawn at full size. In Bolt it is drawn at half the width and height of the view and stretched, so it is softer than the rest of the picture.
- A plane is not seen in the reflection unless it is two-sided (`EntityFX 16`).
- A `parent` that is not an entity stops the program with `Parent entity does not exist`.

## See also

- `CreatePlane`
- `MirrorEntity`
- `EntityAlpha`
- `CreateCamera`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 90,90,90

cam = CreateCamera()
PositionEntity cam, 0, 3, -10
RotateEntity cam, 15, 0, 0
light = CreateLight()
RotateEntity light, 50, 30, 0

mirror = CreateMirror()
floor = CreatePlane()
EntityColor floor, 40, 60, 110
EntityAlpha floor, 0.6

ball = CreateSphere(24)
EntityColor ball, 255, 120, 60
PositionEntity ball, 0, 2, 0

t# = 0
While Not KeyHit(1)
	t = t + 3
	PositionEntity ball, Cos(t) * 3, 2 + Sin(t * 2), 0
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
