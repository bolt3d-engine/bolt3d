Makes a model sway in the wind, for plants, with no animation data.

## Parameters

- `entity`: a mesh, skinned mesh or MD2 model.
- `amount#`: how far a vertex one unit above the entity's origin moves at most. It starts at 0, which means no sway.
- `speed#`: how fast, in radians per second of the program's time (`MilliSecs` at `RenderWorld`).

## Things to know

- Each vertex moves sideways (along world X and Z) in proportion to its height above the entity's origin. Nothing below the origin moves, so put the origin at the foot of the plant.
- Neighbouring parts sway out of step.
- The swaying is only drawn. Collisions, picks, `VertexX` and the rest see the unmoved mesh, and culling uses the unmoved bounds, so a strongly swaying plant at the very edge of the view can vanish a moment early.
- A swaying surface is lit per pixel (see `LightingMode`).
- On a sprite, plane, terrain or BSP level it has no effect. In debug mode a warning says so: `EntitySway has no effect on a sprite, plane, terrain or BSP level`.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a model stops it with `Entity is not a model`. Values that are not numbers stop it with `EntitySway: amount and speed must be numbers`. Values outside -1000000 to 1000000 stop it with `EntitySway: amount and speed must be between -1000000 and 1000000`.
- To keep a picture still, for a screenshot, set the speed to 0.

## See also

- `CopyEntityInstance`
- `LightingMode`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -8
CameraClsColor cam, 150, 190, 230
light = CreateLight()
RotateEntity light, 40, 20, 0
ground = CreatePlane()
EntityColor ground, 90, 150, 70
For i = -2 To 2
	stalk = CreateCylinder(8)
	ScaleEntity stalk, 0.15, 1.5, 0.15
	PositionMesh stalk, 0, 1, 0   ; the origin is at the foot, so nothing below it moves
	PositionEntity stalk, i * 1.5, 0, 2
	EntityColor stalk, 40, 140, 40
	EntitySway stalk, 0.15, 2 + i * 0.3   ; sways more the higher the vertex
Next
While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "Plants swaying in the wind.  Esc: quit"
	Flip
Wend
End
```
