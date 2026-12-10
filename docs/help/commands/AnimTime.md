Gives the frame an entity's animation is at, as a number with a fraction.

## Parameters

- `entity`: the entity to ask about.

## Returns

The time in frames, counted from the start of the sequence: 0 at the first frame, up to the sequence's length. It is -1 for an entity that has no animation, and for an MD2 model (use `MD2AnimTime` for that).

## Things to know

- The time moves at `UpdateWorld`, by the speed given to `Animate` times the elapsed time given to `UpdateWorld`.
- A time inside a transition blend stays at the first frame until the blend is over.
- A sequence of 0 frames played in a looping mode gives NaN (not a number). In debug mode a warning is written once.
- Only the entity that owns the animation answers. The children of an animated model give -1.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `AnimLength`
- `Animate`
- `SetAnimTime`
- `Animating`
- `MD2AnimTime`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
EntityColor box, 200, 120, 255
PositionEntity box, -4, 0, 0 : SetAnimKey box, 0
PositionEntity box, 4, 0, 0 : SetAnimKey box, 90
AddAnimSeq box, 90
Animate box, 2

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Esc: quit"
	Text 10, 30, "Frame " + AnimTime(box) + " of " + AnimLength(box)
	Rect 10, 60, 6 * AnimTime(box), 12, True
	Flip
Wend
End
```
