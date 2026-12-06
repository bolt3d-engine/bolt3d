Creates an endless flat plane at height 0, facing up, and returns its handle. It is the quickest way to make ground or water.

## Parameters

- `segments`: a whole number from 1 to 20. Leave it out for 1. Bolt keeps the number and draws the plane the same way for every value.
- `parent`: an entity to attach the plane to, or 0 for none. Leave it out for none.

## Returns

The handle of the new plane.

## Things to know

- The plane lies in the XZ plane through its position, and its top is the visible side and its underside is not drawn. `PositionEntity` moves it up or down, and `RotateEntity` tilts it. It has no edges, so it reaches the horizon.
- A plane is a model: `EntityColor`, `EntityTexture`, `EntityAlpha` and the other entity commands work on it. Mesh commands stop the program with `Entity is not a mesh`.
- A `segments` outside 1 to 20 stops the program with `Illegal number of segments`. A `parent` that is not an entity stops it with `Parent entity does not exist`.
- Bolt draws the plane as one polygon, so a point light or spotlight near it lights it as a flat colour, not as a pool of light. Directional and ambient light look as they should.
- In Blitz3D the plane is drawn as a grid, so the segment count changes how smooth point lighting is.
- A plane is not seen in a `CreateMirror` mirror unless it is two-sided (`EntityFX 16`).

## See also

- `CreateMirror`
- `CreateSprite`
- `EntityTexture`
- `EntityColor`
- `PositionEntity`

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

ground = CreatePlane()
tex = LoadTexture("../media/sand.png")
ScaleTexture tex, 4, 4
EntityTexture ground, tex

cube = CreateCube()
PositionEntity cube, 0, 1, 0

While Not KeyHit(1)
	TurnEntity cube, 0, 1, 0
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
