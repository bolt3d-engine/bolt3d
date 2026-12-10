Sets the shape of the cone of a spot light: the angle where it is at full strength and the angle where it fades to nothing.

## Parameters

- `light`: the light. It should be a spot light, made with `CreateLight 3`.
- `inner_angle#`: the angle of the bright centre, in degrees, measured across the whole cone (not from the middle line to one side). 0 to 180. A spot light starts with 0.
- `outer_angle#`: the angle where the light ends, in degrees across the whole cone. It cannot be less than `inner_angle`. 180 at most. A spot light starts with 90.

## Things to know

- The light fades between the two angles. Equal angles give a hard edge.
- A value outside the range is moved to it without an error: an `inner_angle` below 0 becomes 0, above 180 becomes 180; an `outer_angle` below `inner_angle` becomes `inner_angle` and above 180 becomes 180.
- The cone points along the light's own forward direction. Turn the light with `RotateEntity` or `PointEntity`.
- Only the shape changes here. Use `LightRange` for how far it reaches.
- Lighting is worked out at the corners of each triangle by default, so a small cone on a large flat surface can look uneven. `LightingMode 1` makes it round.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`.

## See also

- `CreateLight`
- `LightRange`
- `LightColor`
- `LightingMode`
- `PointEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 15,15,15
LightingMode 1
cam = CreateCamera()
PositionEntity cam, 0, 6, -8
RotateEntity cam, 40, 0, 0
CameraClsColor cam, 5,5,15
spot = CreateLight(3)
PositionEntity spot, 0, 6, 0
RotateEntity spot, 90, 0, 0
LightRange spot, 20
ground = CreatePlane()
EntityColor ground, 220,220,220

inner# = 20
outer# = 45
While Not KeyHit(1)
	If KeyDown(203) Then outer = outer - 0.5
	If KeyDown(205) Then outer = outer + 0.5
	If KeyDown(200) Then inner = inner + 0.5
	If KeyDown(208) Then inner = inner - 0.5
	LightConeAngles spot, inner, outer
	RenderWorld
	Text 10, 10, "Up/Down: inner angle, Left/Right: outer angle (" + inner + ", " + outer + ").  Esc: quit"
	Flip
Wend
End
```
