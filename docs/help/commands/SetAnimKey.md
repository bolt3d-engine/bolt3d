Records a key frame for an entity: its position, rotation and scale as they are now, filed under a frame number, for an animation you build yourself.

## Parameters

- `entity`: the entity to record. Its local position, rotation and scale are used, so for a child they are relative to its parent.
- `frame`: the frame number the key is filed under. A key set again at the same frame replaces the earlier one.
- `pos_key`: 1 records the position and 0 leaves it out. Any other value records it too. Leave it out to record it.
- `rot_key`: the same for the rotation. Leave it out to record it.
- `scale_key`: the same for the scale. Leave it out to record it.

## Things to know

- Nothing moves and nothing plays. The keys wait until `AddAnimSeq` turns them into a sequence, and `Animate` plays it.
- Set the entity to the pose you want (with `PositionEntity`, `RotateEntity` and `ScaleEntity`), then call `SetAnimKey`, once for each frame you want a pose at. Between two keys the entity blends from one pose to the next.
- The keys of the entity, and of its children if you key them too, are collected together. `AddAnimSeq` on the entity, or on an ancestor that is making its first animation, takes all of them.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `AddAnimSeq`
- `Animate`
- `ExtractAnimSeq`
- `PositionEntity`
- `RotateEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
EntityColor box, 255, 160, 40
; Three poses: left, right and spun, left again.
PositionEntity box, -4, 0, 0 : RotateEntity box, 0, 0, 0 : SetAnimKey box, 0
PositionEntity box, 4, 0, 0 : RotateEntity box, 0, 180, 0 : SetAnimKey box, 30
PositionEntity box, -4, 0, 0 : RotateEntity box, 0, 0, 0 : SetAnimKey box, 60
AddAnimSeq box, 60
Animate box, 1, 1

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Frame " + AnimTime(box) + " of " + AnimLength(box) + ".  Esc: quit"
	Flip
Wend
End
```
