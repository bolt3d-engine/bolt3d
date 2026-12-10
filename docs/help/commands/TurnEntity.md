Turns an entity by the given angles, adding them to the way it already faces.

## Parameters

- `entity`: the entity to turn.
- `pitch#`: the turn about the sideways (x) axis, in degrees. It tips the front up or down: a positive number tips it down, a negative one up.
- `yaw#`: the turn about the upright (y) axis, in degrees. It swings the entity left or right: a positive number swings the front to the left, a negative one to the right.
- `roll#`: the turn about the front-to-back (z) axis, in degrees. It rolls the entity over.
- `global`: 0 turns about the entity's own axes. 1 turns about the axes of the world. Leave it out for 0.

## Things to know

- A bad handle, or one that was freed, stops the program with `Entity does not exist`.
- Call it every frame with small numbers to make something spin, as the cube in the first 3D tutorial does. It is the turn that is added, not set: `RotateEntity` sets the whole turn.
- With `global` set the turn is about the world's axes, even when the entity's parent is turned.
- `EntityPitch`, `EntityYaw` and `EntityRoll` read the turn back.

## See also

- `RotateEntity`
- `MoveEntity`
- `PointEntity`
- `EntityYaw`
- `PositionEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -5
light = CreateLight()
cube = CreateCube()
EntityColor cube, 255, 200, 90

While Not KeyHit(1)
	If KeyDown(200) Then TurnEntity cube, -2, 0, 0
	If KeyDown(208) Then TurnEntity cube, 2, 0, 0
	If KeyDown(203) Then TurnEntity cube, 0, 2, 0
	If KeyDown(205) Then TurnEntity cube, 0, -2, 0
	RenderWorld
	Text 10, 10, "Arrow keys: turn the cube.  Esc: quit"
	Flip
Wend
End
```
