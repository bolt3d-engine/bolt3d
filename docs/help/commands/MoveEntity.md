Moves an entity by a distance measured along its own axes, so it travels the way it faces.

## Parameters

- `entity`: the entity to move.
- `x#`: the distance to the entity's right, along its own X axis. A negative number moves it left.
- `y#`: the distance up, along its own Y axis.
- `z#`: the distance forward, along its own Z axis. This is how a ship or a character moves ahead.
- `origin`: leave it out, or give 0 or the entity itself, for the ordinary move. Give another entity to place `entity` at the point (`x#`, `y#`, `z#`) measured from that entity's position along that entity's axes instead.

## Things to know

- The distances are in the units of the entity's parent, or of the world when it has none. The entity's own scale does not change them.
- The turn of the entity decides the direction. At a yaw of 90 degrees `MoveEntity entity, 0, 0, 1` moves one unit towards negative X.
- `TranslateEntity` moves along the parent's axes, or the world's, and ignores the entity's turn.
- With an `origin`, the numbers are not added to where the entity is: it is placed at that point, measured from the origin entity. The entity's own turn is left as it is, and the origin's scale is ignored.
- In Blitz3D the command has no `origin` parameter.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `TranslateEntity`
- `PositionEntity`
- `TurnEntity`
- `EntityX`
- `PointEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 12, -2
RotateEntity cam, 80, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

ship = CreateCube()
ScaleEntity ship, 0.4, 0.2, 0.8
EntityColor ship, 220, 120, 40
ahead = CreateSphere(8)
ScaleEntity ahead, 0.25, 0.25, 0.25
EntityColor ahead, 250, 230, 80

While Not KeyHit(1)
	TurnEntity ship, 0, 2, 0
	MoveEntity ship, 0, 0, 0.15
	MoveEntity ahead, 0, 0, 2, ship
	RenderWorld
	Text 10, 10, "The ship turns and moves forward; the ball stays 2 units ahead"
	Flip
Wend
End
```
